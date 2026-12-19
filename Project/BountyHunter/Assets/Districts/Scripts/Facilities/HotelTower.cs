using System.Collections.Generic;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Districts
{
    /// <summary>
    /// A hotel's guest floors (CyberpunkCityGenerator.Hotel.cs builds the elevator, corridors and numbered doors).
    /// This fits out the room the local player booked (bed to sleep and save in, the room stash, a wardrobe, TV,
    /// window) and marks its door green; only that door opens for you. Everything else stays an empty shell, so a
    /// hotel costs no more than the corridors you can see. Bookings are per player (<see cref="DistrictState"/>):
    /// in co-op each hunter's own room is the one fitted out in their world.
    /// Room numbers: floor then door, e.g. 1003 = floor 10 (the elevator button), third door.
    /// </summary>
    public class HotelTower : MonoBehaviour
    {
        public static readonly List<HotelTower> All = new List<HotelTower>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRegistry() => All.Clear();

        public static HotelTower For(string facilityId)
        {
            if (string.IsNullOrEmpty(facilityId)) return null;
            foreach (var t in All) if (t != null && t.facilityId == facilityId) return t;
            return null;
        }

        // ------------------------------------------------------------------ filled in by the city generator
        public string facilityId = "", hotelName = "";
        public Color accent = new Color(1f, 0.72f, 0.35f);
        /// <summary>Room frame: origin on the lobby floor at the middle of the entrance wall's inside; right across the
        /// face, fwd into the building (both axis-aligned).</summary>
        public Vector3 origin, right = Vector3.right, fwd = Vector3.forward;
        public float roomW, depth;
        public int floors, roomsPerFloor;
        /// <summary>Each room's span across (lx) and its door's centre.</summary>
        public float[] slotX0, slotX1, doorX;
        /// <summary>The rooms run from lz 0 (the street side) to roomBack; the corridor from corridorFront to corridorBack.</summary>
        public float roomBack, corridorFront, corridorBack;
        /// <summary>World y of each guest floor (index 0 = floor 2).</summary>
        public float[] floorY;
        public float corridorHeight = 2.9f;
        /// <summary>Every room door, floor by floor (index = floorIndex * roomsPerFloor + slot).</summary>
        public CitySlidingDoor[] doors;
        public CityElevator elevator;
        public Material wood, floorMat, wallMat, ceilingMat, linen, fabric, blanket, curtain, leather, rug, dark, screen, lamp, glow, trim;

        public const float RoomCeiling = 3.0f;
        const float PartT = 0.12f, Tick = 0.25f;

        // ------------------------------------------------------------------ numbers

        /// <summary>The number on a door: the floor (2 for the first guest floor), then the door (1-4): 1003.</summary>
        public static int RoomNumber(int floorIndex, int slot) => (floorIndex + 2) * 100 + slot + 1;
        /// <summary>The floor a room is on (the elevator button to press).</summary>
        public static int FloorOf(int room) => room / 100;

        public bool Parse(int room, out int floorIndex, out int slot)
        {
            floorIndex = room / 100 - 2;
            slot = room % 100 - 1;
            return room > 0 && floorIndex >= 0 && floorIndex < floors && slot >= 0 && slot < roomsPerFloor;
        }

        /// <summary>A room to give a new guest (upper floors first: the view, and a reason to take the elevator).</summary>
        public int RandomRoom()
        {
            int lo = floors > 2 ? floors / 2 : 0;
            return RoomNumber(Random.Range(lo, Mathf.Max(lo + 1, floors)), Random.Range(0, Mathf.Max(1, roomsPerFloor)));
        }

        /// <summary>The local player's room here (0 = none).</summary>
        public int MyRoom
        {
            get
            {
                if (!DistrictState.HasHotelRoom(facilityId)) return 0;
                int r = DistrictState.HotelRoom;
                return Parse(r, out _, out _) ? r : 0;
            }
        }

        /// <summary>A point on the corridor floor just outside a room's door.</summary>
        public Vector3 DoorPosition(int room)
        {
            if (!Parse(room, out int fi, out int s)) return transform.position;
            return W(doorX[s], corridorFront + 0.6f, floorY[fi]);
        }

        public CitySlidingDoor DoorOf(int room) =>
            Parse(room, out int fi, out int s) && doors != null && fi * roomsPerFloor + s < doors.Length ? doors[fi * roomsPerFloor + s] : null;

        /// <summary>World point from room-frame lx / lz and a world height.</summary>
        Vector3 W(float lx, float lz, float y) => new Vector3(origin.x, y, origin.z) + right * lx + fwd * lz;

        // ------------------------------------------------------------------ lifetime

        int _built;
        GameObject _suite;
        readonly List<Object> _owned = new List<Object>();
        GameObject[] _floorLights;
        Light _roomLight;
        int _band = -2, _announced = -1;
        float _next;
        bool[] _doorsOn;

        void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
            DistrictState.Changed += Reconcile;
        }

        void OnDisable()
        {
            All.Remove(this);
            DistrictState.Changed -= Reconcile;
        }

        void OnDestroy()
        {
            foreach (var o in _owned) if (o != null) Destroy(o);
            _owned.Clear();
        }

        void Start()
        {
            if (doors != null)
                for (int i = 0; i < doors.Length; i++)
                {
                    var d = doors[i];
                    if (d == null) continue;
                    int room = RoomNumber(i / Mathf.Max(1, roomsPerFloor), i % Mathf.Max(1, roomsPerFloor));
                    d.allowOpen = () => MyRoom == room || InsideRoom(room);
                    var p = d.gameObject.AddComponent<HotelRoomDoor>();
                    p.tower = this;
                    p.room = room;
                }
            _doorsOn = new bool[Mathf.Max(0, floors)];
            for (int i = 0; i < _doorsOn.Length; i++) _doorsOn[i] = true;
            BuildFloorLights();
            LobbySign();
            Reconcile();
        }

        /// <summary>Builds or clears the fitted-out room to match the booking.</summary>
        public void Reconcile()
        {
            if (this == null || floorY == null) return;
            int want = 0;
            if (DistrictState.HasHotelRoom(facilityId))
            {
                int room = DistrictState.HotelRoom;
                if (!Parse(room, out _, out _))
                {
                    // An older save (or a hotel with fewer floors than the number says): hand out a room here.
                    DistrictState.SetHotelRoom(RandomRoom());   // (calls back in here)
                    return;
                }
                want = room;
            }
            if (want == _built && (want == 0 || _suite != null)) return;
            ClearSuite();
            if (want != 0) BuildSuite(want);
            _built = want;
            _announced = -1;
        }

        void ClearSuite()
        {
            if (_suite != null) Destroy(_suite);
            _suite = null;
            _roomLight = null;
            foreach (var o in _owned) if (o != null && !(o is Material)) Destroy(o);
            _owned.RemoveAll(o => o == null || !(o is Material));
        }

        /// <summary>Is the local player standing in that room (so its door always lets them out)?</summary>
        bool InsideRoom(int room)
        {
            var pc = CityPlayerController.Active;
            if (pc == null || !Parse(room, out int fi, out int s)) return false;
            var p = pc.transform.position;
            var d = p - origin;
            float lx = Vector3.Dot(d, right), lz = Vector3.Dot(d, fwd);
            return lx > slotX0[s] && lx < slotX1[s] && lz > -0.2f && lz < roomBack + 0.05f && p.y > floorY[fi] - 0.3f && p.y < floorY[fi] + RoomCeiling;
        }

        // ------------------------------------------------------------------ per frame (cheap)

        void Update()
        {
            if (Time.unscaledTime < _next || floorY == null) return;
            _next = Time.unscaledTime + Tick;
            var cam = Camera.main;
            if (cam == null) return;
            var c = cam.transform.position;
            var d = c - origin;
            float lx = Vector3.Dot(d, right), lz = Vector3.Dot(d, fwd);
            bool near = Mathf.Abs(lx) < roomW * 0.5f + 30f && lz > -30f && lz < depth + 30f;
            bool inCore = Mathf.Abs(lx) < roomW * 0.5f + 0.2f && lz > -0.4f && lz < depth + 0.4f;
            int band = -1;
            if (inCore)
                for (int i = 0; i < floors; i++)
                    if (c.y > floorY[i] - 0.4f && c.y < floorY[i] + 3.2f) { band = i; break; }

            // Corridor lights (and your room's) only on the floor you're on: no light leaks through the slabs, and
            // nothing to rank while you're elsewhere.
            if (band != _band)
            {
                _band = band;
                if (_floorLights != null)
                    for (int i = 0; i < _floorLights.Length; i++)
                        if (_floorLights[i] != null) _floorLights[i].SetActive(i == band);
                if (_roomLight != null && Parse(_built, out int rfi, out _)) _roomLight.gameObject.SetActive(rfi == band);
            }

            // Doors only run near you (a tall hotel has dozens).
            if (doors != null && _doorsOn != null)
                for (int fi = 0; fi < floors; fi++)
                {
                    bool on = near && Mathf.Abs(c.y - (floorY[fi] + 1.5f)) < 8f;
                    if (on == _doorsOn[fi]) continue;
                    bool settled = true;
                    for (int s = 0; s < roomsPerFloor; s++)
                    {
                        var door = doors[fi * roomsPerFloor + s];
                        if (door == null) continue;
                        if (!on && door.OpenAmount > 0f) { settled = false; continue; }
                        door.enabled = on;
                    }
                    if (settled) _doorsOn[fi] = on;
                }

            // Stepping out of the elevator on your floor: point at the door.
            int mine = MyRoom;
            if (mine != 0 && elevator != null && Parse(mine, out int mfi, out int ms))
            {
                int stop = mfi + 1;
                if (elevator.CurrentState == CityElevator.State.Moving) _announced = -1;
                else if (_announced != stop && elevator.CurrentStop == stop && elevator.CurrentState == CityElevator.State.Open && elevator.LocalRiderInside())
                {
                    _announced = stop;
                    string side = doorX[ms] < -0.3f ? "left" : doorX[ms] > 0.3f ? "right" : "ahead";
                    // The car faces back toward the street: its left is the room frame's +lx.
                    side = side == "left" ? "right" : side == "right" ? "left" : side;
                    HUDMessages.Show($"YOUR FLOOR // ROOM {mine}: the green door, to your {side}", accent);
                }
            }
        }

        // ------------------------------------------------------------------ static extras

        void BuildFloorLights()
        {
            _floorLights = new GameObject[floors];
            for (int i = 0; i < floors; i++)
            {
                var g = new GameObject($"Floor {i + 2} Lights");
                g.transform.SetParent(transform, false);
                g.SetActive(false);
                float z = (corridorFront + corridorBack) * 0.5f;
                for (int s = -1; s <= 1; s += 2)
                {
                    var lg = new GameObject("Corridor Light");
                    lg.transform.SetParent(g.transform, false);
                    lg.transform.position = W(s * roomW * 0.25f, z, floorY[i] + corridorHeight - 0.3f);
                    var l = lg.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = new Color(1f, 0.86f, 0.7f);
                    l.intensity = 2.2f;
                    l.range = Mathf.Max(5.5f, roomW * 0.32f);
                    l.shadows = LightShadows.None;
                }
                _floorLights[i] = g;
            }
        }

        /// <summary>A sign over the lobby elevator: where the rooms are.</summary>
        void LobbySign()
        {
            if (floors <= 0) return;
            var pos = W(0f, corridorBack - 0.05f, origin.y + 3.45f);
            var t = Story.CineKit.Text3D(transform, transform.InverseTransformPoint(pos), transform.InverseTransformDirection(fwd),
                $"GUEST ROOMS  //  FLOORS 2-{floors + 1}", 0.24f, accent, null, 3.4f);
            t.gameObject.name = "Guest Rooms Sign";
        }

        // ------------------------------------------------------------------ your room

        void BuildSuite(int room)
        {
            if (!Parse(room, out int fi, out int s)) return;
            float fy = floorY[fi], x0 = slotX0[s], x1 = slotX1[s], dx = doorX[s], zb = roomBack;
            float sw = x1 - x0, top = fy + RoomCeiling;
            _suite = new GameObject($"Hotel Room {room}");
            _suite.transform.SetParent(transform, false);
            var b = new CityMeshBuilder();
            var cols = new List<Bounds>();

            Vector3 Size(float sx, float sy, float sz) => new Vector3(Mathf.Abs(right.x) * sx + Mathf.Abs(fwd.x) * sz, sy, Mathf.Abs(right.z) * sx + Mathf.Abs(fwd.z) * sz);
            void Box(float lx0, float lz0, float y0, float lx1, float lz1, float y1, Material m, bool collide = true)
            {
                if (m == null || lx1 - lx0 < 0.004f || lz1 - lz0 < 0.004f || y1 - y0 < 0.004f) return;
                var c = W((lx0 + lx1) * 0.5f, (lz0 + lz1) * 0.5f, (y0 + y1) * 0.5f);
                var size = Size(lx1 - lx0, y1 - y0, lz1 - lz0);
                b.AddBox(c, size, m, 0f);
                if (collide) cols.Add(new Bounds(c, size));
            }
            void Quad(float lx0, float lz0, float lx1, float lz1, float y, Material m, bool down)
            {
                var a = W(lx0, lz0, y); var e = W(lx1, lz1, y);
                float ax = Mathf.Min(a.x, e.x), bx = Mathf.Max(a.x, e.x), az = Mathf.Min(a.z, e.z), bz = Mathf.Max(a.z, e.z);
                const float tile = 2f;
                if (!down)   // (the generator's FloorQuad winding: faces up)
                    b.AddQuad(m, new Vector3(ax, y, az), new Vector3(bx, y, az), new Vector3(bx, y, bz), new Vector3(ax, y, bz),
                        new Vector2(ax, az) / tile, new Vector2(bx, az) / tile, new Vector2(bx, bz) / tile, new Vector2(ax, bz) / tile);
                else
                    b.AddQuad(m, new Vector3(ax, y, az), new Vector3(ax, y, bz), new Vector3(bx, y, bz), new Vector3(bx, y, az),
                        new Vector2(ax, az) / tile, new Vector2(ax, bz) / tile, new Vector2(bx, bz) / tile, new Vector2(bx, az) / tile);
            }

            // ---- shell: side walls, the street-side wall with a window, floor, ceiling ----
            float wx0 = x0 + PartT, wx1 = x1 - PartT;
            Box(x0, -0.05f, fy, wx0, zb, top + 0.2f, wallMat);
            Box(wx1, -0.05f, fy, x1, zb, top + 0.2f, wallMat);
            float win0 = wx0 + 0.55f, win1 = wx1 - 0.55f, sill = fy + 0.85f, head = fy + 2.45f;
            Box(wx0, -0.12f, fy, win0, 0f, top, wallMat);
            Box(win1, -0.12f, fy, wx1, 0f, top, wallMat);
            Box(win0, -0.12f, fy, win1, 0f, sill, wallMat);
            Box(win0, -0.12f, head, win1, 0f, top, wallMat);
            Box(win0 - 0.04f, -0.02f, sill - 0.04f, win1 + 0.04f, 0.18f, sill, wood, false);   // window board
            CityRuntimeMaterials.Ensure();
            if (CityRuntimeMaterials.GlassClear != null) Box(win0, -0.09f, sill, win1, -0.07f, head, CityRuntimeMaterials.GlassClear, false);
            // Curtains either side, a warm strip over the window.
            Box(win0 - 0.45f, 0.06f, fy + 0.05f, win0 + 0.12f, 0.16f, head + 0.3f, curtain, false);
            Box(win1 - 0.12f, 0.06f, fy + 0.05f, win1 + 0.45f, 0.16f, head + 0.3f, curtain, false);
            Box(win0 - 0.5f, 0.02f, head + 0.3f, win1 + 0.5f, 0.2f, head + 0.38f, trim, false);
            Quad(wx0, 0f, wx1, zb, fy + 0.004f, floorMat, false);
            Quad(wx0, 0f, wx1, zb, top, ceilingMat, true);
            Box(wx0, zb - 0.02f, fy, wx1, zb, fy + 0.09f, dark, false);   // skirting by the door wall
            // The door's casing on the inside.
            for (int k = -1; k <= 1; k += 2)
                Box(dx + k * 0.53f - 0.03f, zb - 0.025f, fy, dx + k * 0.53f + 0.03f, zb, fy + 2.26f, wood, false);
            Box(dx - 0.56f, zb - 0.025f, fy + 2.2f, dx + 0.56f, zb, fy + 2.26f, wood, false);

            // ---- the bed: head against the left wall, foot toward the room ----
            float bz = Mathf.Clamp(zb * 0.5f, 1.9f, zb - 2.2f), bl = 2.15f, bw = 1.6f;
            float hx = wx0, fx = wx0 + bl;
            Box(hx, bz - bw * 0.5f, fy, fx, bz + bw * 0.5f, fy + 0.42f, wood);
            Box(hx + 0.04f, bz - bw * 0.5f + 0.03f, fy + 0.42f, fx - 0.03f, bz + bw * 0.5f - 0.03f, fy + 0.62f, linen, false);
            Box(hx + 0.1f, bz - 0.68f, fy + 0.62f, hx + 0.48f, bz + 0.68f, fy + 0.74f, linen, false);       // pillows
            Box(hx + 0.75f, bz - bw * 0.5f, fy + 0.6f, fx + 0.02f, bz + bw * 0.5f, fy + 0.67f, blanket, false);
            Box(hx, bz - bw * 0.5f - 0.05f, fy, hx + 0.09f, bz + bw * 0.5f + 0.05f, fy + 1.25f, leather, false);   // headboard
            for (int k = -1; k <= 1; k += 2)
            {
                float nz = bz + k * (bw * 0.5f + 0.32f);
                Box(hx, nz - 0.23f, fy, hx + 0.46f, nz + 0.23f, fy + 0.56f, wood);
                Box(hx + 0.17f, nz - 0.06f, fy + 0.56f, hx + 0.29f, nz + 0.06f, fy + 0.86f, lamp, false);
            }
            // Sleep here (heal + save). The spot is over the bed's foot half; the trigger covers the bed.
            var bedRot = Quaternion.LookRotation(right, Vector3.up);
            var mattress = W((hx + fx) * 0.5f + 0.45f, bz, fy + 0.62f);
            RestBed.Create(_suite.transform, mattress, bedRot, facilityId, hotelName, new Vector3(0f, 0f, -0.45f));

            // ---- the room stash (a chest by the window, left), a wardrobe by the door (right) ----
            float cz0 = 0.35f, cz1 = Mathf.Min(1.55f, bz - bw * 0.5f - 0.7f);
            if (cz1 - cz0 > 0.8f)
            {
                Box(wx0, cz0, fy, wx0 + 0.55f, cz1, fy + 0.55f, leather);
                Box(wx0 + 0.54f, (cz0 + cz1) * 0.5f - 0.1f, fy + 0.4f, wx0 + 0.56f, (cz0 + cz1) * 0.5f + 0.1f, fy + 0.46f, trim, false);
                StorageBox.Create(_suite.transform, W(wx0 + 0.28f, (cz0 + cz1) * 0.5f, fy + 0.3f), new Vector3(cz1 - cz0, 0.6f, 0.6f),
                    Quaternion.LookRotation(right, Vector3.up), facilityId + "-stash", "Room Stash", hotelName, 30, accent, facilityId);
            }
            else
            {
                // A narrow room: the stash goes at the bed's foot instead.
                Box(fx + 0.05f, bz - 0.6f, fy, fx + 0.6f, bz + 0.6f, fy + 0.5f, leather);
                StorageBox.Create(_suite.transform, W(fx + 0.33f, bz, fy + 0.3f), new Vector3(1.2f, 0.6f, 0.6f),
                    Quaternion.LookRotation(right, Vector3.up), facilityId + "-stash", "Room Stash", hotelName, 30, accent, facilityId);
            }
            float wz1 = zb - 0.05f, wz0 = Mathf.Max(wz1 - 1.3f, bz + 0.2f);
            if (dx + 0.56f < wx1 - 0.6f)
            {
                Box(wx1 - 0.6f, wz0, fy, wx1, wz1, fy + 2.2f, wood);
                Box(wx1 - 0.61f, (wz0 + wz1) * 0.5f - 0.005f, fy + 0.2f, wx1 - 0.6f, (wz0 + wz1) * 0.5f + 0.005f, fy + 2.0f, dark, false);
                StorageBox.Create(_suite.transform, W(wx1 - 0.3f, (wz0 + wz1) * 0.5f, fy + 1.1f), new Vector3(wz1 - wz0, 2.2f, 0.6f),
                    Quaternion.LookRotation(-right, Vector3.up), facilityId + "-wardrobe", "Wardrobe", hotelName, 20, accent, facilityId);
            }

            // ---- TV over a low console on the right wall (facing the bed), an armchair by the window ----
            float tz = bz;
            Box(wx1 - 0.4f, tz - 0.65f, fy, wx1, tz + 0.65f, fy + 0.5f, wood);
            Box(wx1 - 0.06f, tz - 0.62f, fy + 1.05f, wx1, tz + 0.62f, fy + 1.75f, dark, false);
            Box(wx1 - 0.075f, tz - 0.58f, fy + 1.08f, wx1 - 0.06f, tz + 0.58f, fy + 1.72f, screen, false);
            Box(wx1 - 0.85f, 0.45f, fy, wx1 - 0.1f, 1.2f, fy + 0.45f, fabric);
            Box(wx1 - 0.85f, 0.45f, fy + 0.45f, wx1 - 0.1f, 0.6f, fy + 0.95f, fabric, false);
            Box(wx1 - 0.85f, 0.45f, fy + 0.45f, wx1 - 0.7f, 1.2f, fy + 0.65f, fabric, false);
            Box(wx1 - 0.25f, 0.45f, fy + 0.45f, wx1 - 0.1f, 1.2f, fy + 0.65f, fabric, false);
            Quad(wx0 + 0.9f, bz - 1.3f, Mathf.Min(wx1 - 0.6f, wx0 + 3.4f), bz + 1.3f, fy + 0.012f, rug, false);
            // Ceiling light.
            Box((wx0 + wx1) * 0.5f - 0.3f, zb * 0.5f - 0.3f, top - 0.04f, (wx0 + wx1) * 0.5f + 0.3f, zb * 0.5f + 0.3f, top, lamp, false);

            // ---- the door outside: a green frame and "YOUR ROOM", so it's easy to find down the corridor ----
            float zc = corridorFront;
            for (int k = -1; k <= 1; k += 2)
                Box(dx + k * 0.62f - 0.035f, zc + 0.025f, fy + 0.02f, dx + k * 0.62f + 0.035f, zc + 0.05f, fy + 2.36f, glow, false);
            Box(dx - 0.655f, zc + 0.025f, fy + 2.29f, dx + 0.655f, zc + 0.05f, fy + 2.36f, glow, false);

            var go = b.Build("Room " + room, _suite.transform, W((x0 + x1) * 0.5f, zb * 0.5f, fy));
            if (go != null)
            {
                go.transform.rotation = Quaternion.identity;
                var mf = go.GetComponent<MeshFilter>();
                if (mf != null) _owned.Add(mf.sharedMesh);
                go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var colGo = new GameObject("Colliders");
            colGo.transform.SetParent(_suite.transform, false);
            colGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var cb in cols)
            {
                var bc = colGo.AddComponent<BoxCollider>();
                bc.center = colGo.transform.InverseTransformPoint(cb.center);
                bc.size = cb.size;
            }

            var label = Story.CineKit.Text3D(_suite.transform, _suite.transform.InverseTransformPoint(W(dx, zc + 0.07f, fy + 2.62f)),
                _suite.transform.InverseTransformDirection(-fwd), $"YOUR ROOM  {room}", 0.2f, new Color(0.35f, 1f, 0.55f), null, 2.2f);
            label.gameObject.name = "Your Room Sign";
            // On the map / minimap too.
            var pin = new GameObject("Your Hotel Room");
            pin.transform.SetParent(_suite.transform, false);
            pin.transform.position = W(dx, zc + 0.5f, fy + 1f);
            var m = MinimapMarker.Add(pin, MinimapIcon.Diamond, new Color(0.35f, 1f, 0.55f), "", $"Your room {room} (floor {FloorOf(room)}, {hotelName})", false, 15f, 6);
            m.category = MapCategory.Home;

            // The room's light (on while you're on its floor).
            var lg = new GameObject("Room Light");
            lg.transform.SetParent(_suite.transform, false);
            lg.transform.position = W((wx0 + wx1) * 0.5f, zb * 0.5f, top - 0.35f);
            _roomLight = lg.AddComponent<Light>();
            _roomLight.type = LightType.Point;
            _roomLight.color = new Color(1f, 0.82f, 0.6f);
            _roomLight.intensity = 2.4f;
            _roomLight.range = Mathf.Max(6f, zb + 1f);
            _roomLight.shadows = LightShadows.None;
            lg.SetActive(fi == _band);
        }
    }

    /// <summary>A hotel room door: says whose it is (it only opens for the guest who booked it).</summary>
    public class HotelRoomDoor : CityInteractable
    {
        public HotelTower tower;
        public int room;

        bool Mine => tower != null && tower.MyRoom == room;

        public override string Prompt
        {
            get
            {
                if (tower == null) return "Locked";
                if (Mine) return $"Room {room}: your room (walk up to open)";
                int mine = tower.MyRoom;
                if (mine != 0) return $"Room {room}: not yours (you're in {mine}, floor {HotelTower.FloorOf(mine)})";
                return $"Room {room}: guests only (book at the front desk)";
            }
        }

        public override void Interact()
        {
            if (tower == null || Mine) return;
            HUDAudio.Play(HUDAudio.Deny);
            int mine = tower.MyRoom;
            HUDMessages.Show(mine != 0
                ? $"Wrong door. Your room is {mine}, on floor {HotelTower.FloorOf(mine)}: its door is lit green."
                : "Locked. Book a room with the front desk clerk.", HUDTheme.Hot);
        }
    }
}
