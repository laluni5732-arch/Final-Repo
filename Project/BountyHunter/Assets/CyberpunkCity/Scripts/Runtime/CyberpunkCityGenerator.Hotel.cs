using System.Collections.Generic;
using Districts;
using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// Hotels work like the apartment tower: the lobby (front desk and clerk) has an elevator at the back, and above it
    /// are guest floors (3.5 m apart, in step with the facade's windows), each a corridor of numbered room doors.
    /// The clerk books you a room on one of them and tells you its number and floor; <see cref="HotelTower"/> fits
    /// out that room (bed, stash, wardrobe) and only its door opens for you.
    /// Room-local frame (<see cref="Room.P"/>): lx across the entrance face (−W/2..W/2), lz from the inside of the
    /// entrance wall (0..D), y above the lobby floor. The elevator shaft sits at the back in the middle; on each guest
    /// floor the corridor runs across in front of it and the rooms are between the corridor and the street.
    /// No random numbers are drawn here (the rest of the city stays exactly as it was).
    /// </summary>
    public partial class CyberpunkCityGenerator
    {
        const float HotelLobbyH = RoomHeight, HotelFloorH = 3.5f, HotelCorridorH = 2.9f, HotelCorridorD = 2.1f, HotelWallT = 0.15f;
        /// <summary>Guest floors at most (floors 2..10: the clerk's room lines are baked for these).</summary>
        public const int HotelMaxFloors = 9;
        const float HotelDoorW = 1.0f, HotelDoorH = 2.2f;

        class HotelLayout
        {
            public int floors, rooms;
            /// <summary>Car centre (lz); the landing wall face (shaft front) and the corridor's room-side face.</summary>
            public float zCar, zShaft, zCorr;
            public float[] slotX0, slotX1, doorX;
            /// <summary>Top of the hotel core above the lobby floor (solid building again above it).</summary>
            public float topRel;
            public float FloorRel(int k) => HotelLobbyH + (k - 1) * HotelFloorH;   // k = 1..floors
            public float RoomBack => zCorr - HotelWallT;
        }

        HotelLayout PlanHotel(Room r)
        {
            var h = new HotelLayout();
            float W = r.W, D = r.D;
            h.zCar = D - 1.45f;                     // shaft: interior back 0.25 m inside the room's back wall
            h.zShaft = h.zCar - 1.55f;              // the landing wall face (the kit's 1.55 m)
            h.zCorr = h.zShaft - HotelCorridorD;
            float h0 = (r.tierTop > r.y0 + 1f ? r.tierTop : r.yC + 12f) - r.y0;
            h.floors = Mathf.Clamp(Mathf.FloorToInt((h0 - HotelLobbyH - 0.4f) / HotelFloorH), 1, HotelMaxFloors);
            h.topRel = h.FloorRel(h.floors) + HotelFloorH;
            h.rooms = W >= 15.5f ? 4 : 3;
            h.slotX0 = new float[h.rooms]; h.slotX1 = new float[h.rooms]; h.doorX = new float[h.rooms];
            float sw = W / h.rooms;
            for (int j = 0; j < h.rooms; j++)
            {
                h.slotX0[j] = -W * 0.5f + j * sw;
                h.slotX1[j] = h.slotX0[j] + sw;
                h.doorX[j] = (h.slotX0[j] + h.slotX1[j]) * 0.5f;
            }
            return h;
        }

        /// <summary>World-space axis-aligned rectangle of a room-local one (the faces are axis-aligned).</summary>
        void HRect(Room r, float lx0, float lz0, float lx1, float lz1, out float x0, out float z0, out float x1, out float z1)
        {
            var a = r.P(lx0, lz0, 0f); var c = r.P(lx1, lz1, 0f);
            x0 = Mathf.Min(a.x, c.x); x1 = Mathf.Max(a.x, c.x);
            z0 = Mathf.Min(a.z, c.z); z1 = Mathf.Max(a.z, c.z);
        }

        void HFloor(CityMeshBuilder b, Room r, Material m, float lx0, float lz0, float lx1, float lz1, float y, float tile)
        {
            HRect(r, lx0, lz0, lx1, lz1, out var x0, out var z0, out var x1, out var z1);
            FloorQuad(b, m, x0, z0, x1, z1, r.y0 + y, tile);
        }

        /// <summary>A ceiling (faces down) over a room-local rectangle at height <paramref name="y"/> above the lobby floor.</summary>
        void HCeiling(CityMeshBuilder b, Room r, Material m, float lx0, float lz0, float lx1, float lz1, float y, float tile)
        {
            HRect(r, lx0, lz0, lx1, lz1, out var x0, out var z0, out var x1, out var z1);
            float yc = r.y0 + y;
            b.AddQuad(m, new Vector3(x0, yc, z0), new Vector3(x0, yc, z1), new Vector3(x1, yc, z1), new Vector3(x1, yc, z0),
                new Vector2(x0, z0) / tile, new Vector2(x0, z1) / tile, new Vector2(x1, z1) / tile, new Vector2(x1, z0) / tile);
        }

        /// <summary>A box by its room-local extents (y above the lobby floor).</summary>
        void HBox(CityMeshBuilder b, Room r, float lx0, float lz0, float y0, float lx1, float lz1, float y1, Material m, bool collide = true)
        {
            if (lx1 - lx0 < 0.005f || lz1 - lz0 < 0.005f || y1 - y0 < 0.005f) return;
            RBox(b, r, (lx0 + lx1) * 0.5f, (lz0 + lz1) * 0.5f, y0, lx1 - lx0, y1 - y0, lz1 - lz0, m, collide);
        }

        void HCol(Room r, float lx0, float lz0, float y0, float lx1, float lz1, float y1)
        {
            if (lx1 - lx0 < 0.005f || lz1 - lz0 < 0.005f || y1 - y0 < 0.005f) return;
            RCollider(r, (lx0 + lx1) * 0.5f, (lz0 + lz1) * 0.5f, y0, lx1 - lx0, y1 - y0, lz1 - lz0);
        }

        /// <summary>The static part of the hotel above (and through) the lobby: the elevator shaft, every guest floor's
        /// corridor, its walls with the room doorways, room number plates, floor numbers, lights.</summary>
        void BuildHotelCore(CityMeshBuilder b, Room r, HotelLayout h, Color accentC, Material lobbyMat)
        {
            float W = r.W, D = r.D, hx = W * 0.5f;
            var p = Props;
            var plaster = Pbr(p?.plasterOld, IWall);
            var paint = Pbr(p?.plasterWhite, IWall);
            var ceiling = Pbr(p?.ceilingPaint, ICeil);
            var carpet = p != null && p.carpet != null ? p.carpet : Mt(new Color(0.3f, 0.08f, 0.1f));
            var steel = SteelMat;
            var wood = Pbr(p?.woodFloor, IWood);
            var plate = Pbr(p?.blackMetal, DarkMetal);
            var glow = Gl(accentC, 3.2f);
            var strip = _lib.lampWarm != null ? _lib.lampWarm : Gl(new Color(1f, 0.85f, 0.65f), 2f);
            float zf = h.zShaft, zr = h.zCorr, zb = D;
            float shaftTop = h.FloorRel(h.floors) + 3.25f;

            // ---------- the shaft: side and back walls, the front wall with a doorway at every stop, a cap ----------
            // In the lobby its front is clad (marble / panels); above, the corridors hide it.
            for (int s = -1; s <= 1; s += 2)
            {
                HBox(b, r, s < 0 ? -1.5f : 1.25f, zf, 0f, s < 0 ? -1.25f : 1.5f, zb, HotelLobbyH, lobbyMat);
                HBox(b, r, s < 0 ? -1.5f : 1.25f, zf, HotelLobbyH, s < 0 ? -1.25f : 1.5f, zb, shaftTop, plaster);
                HBox(b, r, s < 0 ? -1.5f : 0.6f, zf, 0f, s < 0 ? -0.6f : 1.5f, zf + 0.25f, HotelLobbyH, lobbyMat);
                HBox(b, r, s < 0 ? -1.5f : 0.6f, zf, HotelLobbyH, s < 0 ? -0.6f : 1.5f, zf + 0.25f, shaftTop, plaster);
            }
            HBox(b, r, -1.25f, zb - 0.25f, 0f, 1.25f, zb, shaftTop, plaster);
            // Over each doorway, up to the next stop's doorway (the lobby's part clad like the lobby).
            for (int s = 0; s <= h.floors; s++)
            {
                float holeTop = (s == 0 ? 0f : h.FloorRel(s)) + CarDoorH;
                float next = s < h.floors ? h.FloorRel(s + 1) : shaftTop;
                if (s == 0)
                {
                    HBox(b, r, -0.6f, zf, holeTop, 0.6f, zf + 0.25f, HotelLobbyH, lobbyMat);
                    HBox(b, r, -0.6f, zf, HotelLobbyH, 0.6f, zf + 0.25f, next, plaster);
                }
                else HBox(b, r, -0.6f, zf, holeTop, 0.6f, zf + 0.25f, next, plaster);
            }
            HBox(b, r, -1.5f, zf, shaftTop, 1.5f, zb, shaftTop + 0.25f, plaster);
            // The lobby: an accent frame round the elevator and a glowing "L" on the shaft's face.
            HBox(b, r, -0.8f, zf - 0.04f, CarDoorH + 0.62f, 0.8f, zf, CarDoorH + 0.68f, glow, false);
            for (int s = -1; s <= 1; s += 2) HBox(b, r, s * 0.8f - 0.025f, zf - 0.04f, 0.02f, s * 0.8f + 0.025f, zf, CarDoorH + 0.68f, glow, false);
            CitySegmentText.Build(b, glow, r.P(-1.32f, zf - 0.006f, 1.0f), r.right, Vector3.up, 0.5f, "L");

            // ---------- guest floors ----------
            for (int k = 1; k <= h.floors; k++)
            {
                float fy = h.FloorRel(k), cy = fy + HotelCorridorH;
                // The room side of the corridor goes up to the next floor's slab (the rooms' ceilings are higher
                // than the corridor's: no gap above the wall from inside a room).
                float wallTop = fy + HotelFloorH - 0.3f;
                string floorName = (k + 1).ToString();
                // Floor: carpet along the corridor; the slab under the whole floor (but the shaft) is solid.
                HFloor(b, r, carpet, -hx, zr, hx, zf, fy + 0.002f, 2f);
                HCol(r, -hx, 0f, fy - 0.3f, hx, zf, fy);
                HCol(r, -hx, zf, fy - 0.3f, -1.5f, zb, fy);
                HCol(r, 1.5f, zf, fy - 0.3f, hx, zb, fy);
                HCeiling(b, r, ceiling, -hx, zr, hx, zf, cy, 2f);
                // Shaft side of the corridor (beside the elevator), the far ends, the room side with its doorways.
                HBox(b, r, -hx, zf, fy, -1.5f, zf + HotelWallT, cy, paint);
                HBox(b, r, 1.5f, zf, fy, hx, zf + HotelWallT, cy, paint);
                HBox(b, r, -hx, zr, fy, -hx + 0.12f, zf, cy, paint);
                HBox(b, r, hx - 0.12f, zr, fy, hx, zf, cy, paint);
                float at = -hx;
                for (int j = 0; j < h.rooms; j++)
                {
                    float d0 = h.doorX[j] - HotelDoorW * 0.5f, d1 = h.doorX[j] + HotelDoorW * 0.5f;
                    HBox(b, r, at, zr - HotelWallT, fy, d0, zr, wallTop, paint);
                    HBox(b, r, d0, zr - HotelWallT, fy + HotelDoorH, d1, zr, wallTop, paint);
                    // Door casing (dark wood) and the room's number on a plate beside it.
                    for (int s = -1; s <= 1; s += 2)
                        HBox(b, r, h.doorX[j] + s * (HotelDoorW * 0.5f + 0.03f) - 0.03f, zr - 0.01f, fy, h.doorX[j] + s * (HotelDoorW * 0.5f + 0.03f) + 0.03f, zr + 0.025f, fy + HotelDoorH + 0.06f, wood, false);
                    HBox(b, r, d0 - 0.06f, zr - 0.01f, fy + HotelDoorH, d1 + 0.06f, zr + 0.025f, fy + HotelDoorH + 0.06f, wood, false);
                    string num = Districts.HotelTower.RoomNumber(k - 1, j).ToString();
                    float nh = 0.11f, nw = CitySegmentText.Width(num, nh);
                    // Plate on the +lx side of the door (the panel slides the other way). Seen from the corridor
                    // (looking toward -fwd) the viewer's right is -r.right: the text starts at the plate's +lx end.
                    float pw = nw + 0.12f, pcx = d1 + 0.16f + pw * 0.5f;
                    HBox(b, r, pcx - pw * 0.5f, zr, fy + 1.42f, pcx + pw * 0.5f, zr + 0.02f, fy + 1.42f + nh + 0.1f, plate, false);
                    CitySegmentText.Build(b, glow, r.P(pcx + nw * 0.5f, zr + 0.022f, fy + 1.47f), -r.right, Vector3.up, nh, num);
                    at = d1;
                }
                HBox(b, r, at, zr - HotelWallT, fy, hx, zr, wallTop, paint);
                // Big floor number by the elevator (glowing, like the tower's landings but readable from the car).
                float th = 0.55f, tw = CitySegmentText.Width(floorName, th);
                CitySegmentText.Build(b, glow, r.P(-1.65f - tw, zf - 0.006f, fy + 1.0f), r.right, Vector3.up, th, floorName);
                // Ceiling light strip down the corridor, a skirting line.
                HBox(b, r, -hx + 0.4f, (zr + zf) * 0.5f - 0.09f, cy - 0.03f, hx - 0.4f, (zr + zf) * 0.5f + 0.09f, cy, strip, false);
                HBox(b, r, -hx + 0.12f, zr, fy, hx - 0.12f, zr + 0.015f, fy + 0.09f, plate, false);
                HBox(b, r, -hx + 0.12f, zf - 0.015f, fy, -1.5f, zf, fy + 0.09f, plate, false);
                HBox(b, r, 1.5f, zf - 0.015f, fy, hx - 0.12f, zf, fy + 0.09f, plate, false);
            }
        }

        /// <summary>
        /// Objects for the hotel core: the elevator (lobby + every guest floor), the room doors (only yours opens),
        /// the corridors' indoor volumes, and the <see cref="HotelTower"/> that fits out the room you book.
        /// </summary>
        void FinishHotel(Transform parent, Room r, Facility f, Color accentC)
        {
            var h = r.hotel;
            if (h == null) return;
            int n = h.floors + 1;
            var ys = new float[n];
            var names = new string[n];
            // The lobby stop sits 1.2 cm above the lobby floor (no z-fighting with it); guest floors like the tower's.
            ys[0] = r.y0 + 0.022f; names[0] = "L";
            for (int k = 1; k <= h.floors; k++) { ys[k] = r.y0 + h.FloorRel(k); names[k] = (k + 1).ToString(); }
            HRect(r, -1.5f, h.zShaft - 0.4f, 1.5f, r.D, out var sx0, out var sz0, out var sx1, out var sz1);
            var shaft = new Bounds(new Vector3(sx0, r.y0 - 0.5f, sz0), Vector3.zero);
            shaft.Encapsulate(new Vector3(sx1, r.y0 + h.FloorRel(h.floors) + CarH + 0.6f, sz1));
            var elevator = BuildElevatorKit(parent, "Hotel Elevator", r.P(0f, h.zCar, 0f), Quaternion.LookRotation(r.fwd, Vector3.up), r.y0, ys, names, 0,
                h.floors >= 5 ? 4.5f : 3f, shaft);

            // Doors: one sliding panel each, wood, a key-card light. Only your room's opens (and only for you).
            var doorMesh = HotelDoorMesh(out var doorMats);
            var doors = new CitySlidingDoor[h.floors * h.rooms];
            for (int k = 1; k <= h.floors; k++)
            {
                float fy = h.FloorRel(k);
                for (int j = 0; j < h.rooms; j++)
                {
                    var pos = r.P(h.doorX[j], h.zCorr - HotelWallT * 0.5f, fy);
                    var go = new GameObject($"Room {HotelTower.RoomNumber(k - 1, j)} Door");
                    go.transform.SetParent(parent, false);
                    go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(r.fwd, Vector3.up));
                    var panel = new GameObject("Panel");
                    panel.transform.SetParent(go.transform, false);
                    panel.AddComponent<MeshFilter>().sharedMesh = doorMesh;
                    panel.AddComponent<MeshRenderer>().sharedMaterials = doorMats;
                    var bc = panel.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, HotelDoorH * 0.5f, 0f);
                    bc.size = new Vector3(HotelDoorW, HotelDoorH, 0.08f);
                    var sd = go.AddComponent<CitySlidingDoor>();
                    sd.leftPanel = panel.transform;   // slides along the wall, into it
                    sd.slideDistance = HotelDoorW + 0.04f;
                    sd.triggerRadius = 1.7f;
                    sd.speed = 1.8f;
                    doors[(k - 1) * h.rooms + j] = sd;
                }
                // Indoors (no rain) on the whole floor.
                HRect(r, -r.W * 0.5f, 0f, r.W * 0.5f, r.D, out var fx0, out var fz0, out var fx1, out var fz1);
                var vg = new GameObject($"Interior (Hotel floor {k + 1})");
                vg.transform.SetParent(parent, false);
                var vol = vg.AddComponent<CityInteriorVolume>();
                vol.roomType = "Hotel Floor";
                vol.bounds = new Bounds(new Vector3((fx0 + fx1) * 0.5f, r.y0 + fy + 1.5f, (fz0 + fz1) * 0.5f), new Vector3(fx1 - fx0, 3.2f, fz1 - fz0));
                vol.doorPosition = r.faceCenter + r.right * r.doorX + Vector3.up * r.y0;
                vol.doorOutward = r.n;
            }

            var p = Props;
            var tower = parent.gameObject.AddComponent<HotelTower>();
            tower.facilityId = f.id;
            tower.hotelName = f.name;
            tower.accent = accentC;
            tower.origin = r.P(0f, 0f, 0f);
            tower.right = r.right;
            tower.fwd = r.fwd;
            tower.roomW = r.W;
            tower.depth = r.D;
            tower.floors = h.floors;
            tower.roomsPerFloor = h.rooms;
            tower.slotX0 = h.slotX0;
            tower.slotX1 = h.slotX1;
            tower.doorX = h.doorX;
            tower.roomBack = h.RoomBack;
            tower.corridorFront = h.zCorr;
            tower.corridorBack = h.zShaft;
            tower.floorY = new float[h.floors];
            for (int k = 1; k <= h.floors; k++) tower.floorY[k - 1] = r.y0 + h.FloorRel(k);
            tower.corridorHeight = HotelCorridorH;
            tower.doors = doors;
            tower.elevator = elevator;
            tower.wood = IWood;
            tower.floorMat = p != null && p.carpet != null ? p.carpet : Mt(new Color(0.3f, 0.08f, 0.1f));
            tower.wallMat = Pbr(p?.plasterWhite, IWall);
            tower.ceilingMat = Pbr(p?.ceilingPaint, ICeil);
            tower.linen = LinenMat;
            tower.fabric = p != null && p.upholstery != null ? p.upholstery : Fabric(2);
            tower.blanket = Fabric(1);
            tower.curtain = p != null && p.curtain != null ? p.curtain : Fabric(3);
            tower.leather = p != null && p.leather != null ? p.leather : IWood;
            tower.rug = p != null && p.rug != null ? p.rug : Fabric(4);
            tower.dark = Mt(new Color(0.02f, 0.02f, 0.03f), 0.4f, 0.9f);
            tower.screen = Gl(new Color(0.25f, 0.4f, 0.8f), 0.9f);
            tower.lamp = Gl(new Color(1f, 0.72f, 0.35f), 3f);
            tower.glow = Gl(new Color(0.3f, 1f, 0.55f), 4f);
            tower.trim = Gl(accentC, 3f);
            f.number = h.floors * h.rooms;
        }

        Mesh _hotelDoorMesh;
        Material[] _hotelDoorMats;

        /// <summary>A hotel room door: a wood slab (origin bottom centre) with a steel lever and a key-card reader.</summary>
        Mesh HotelDoorMesh(out Material[] mats)
        {
            if (_hotelDoorMesh != null) { mats = _hotelDoorMats; return _hotelDoorMesh; }
            var b = new CityMeshBuilder();
            var wood = Props != null && Props.lightWood != null ? Props.lightWood : IWood;
            var steel = SteelMat;
            b.AddBox(new Vector3(0f, HotelDoorH * 0.5f, 0f), new Vector3(HotelDoorW - 0.01f, HotelDoorH - 0.01f, 0.05f), 0f, wood, wood, wood, Vector2.one * 2f, Vector2.zero);
            for (int s = -1; s <= 1; s += 2)
            {
                // Lever and reader on both faces (the corridor is the -fwd side).
                b.AddBox(new Vector3(HotelDoorW * 0.36f, 1.02f, s * 0.04f), new Vector3(0.14f, 0.025f, 0.03f), steel);
                b.AddBox(new Vector3(HotelDoorW * 0.36f, 1.22f, s * 0.032f), new Vector3(0.06f, 0.1f, 0.014f), DarkMetal);
                b.AddBox(new Vector3(HotelDoorW * 0.36f, 1.255f, s * 0.04f), new Vector3(0.03f, 0.012f, 0.004f), Gl(new Color(1f, 0.25f, 0.2f), 3f));
            }
            _hotelDoorMesh = b.ToMesh("HotelRoomDoor", out _hotelDoorMats);
            if (!saveGeneratedObjects) _hotelDoorMesh.hideFlags = HideFlags.DontSave;
            _generatedAssets.Add(_hotelDoorMesh);
            mats = _hotelDoorMats;
            return _hotelDoorMesh;
        }

        /// <summary>
        /// The building's colliders when it is a hotel: solid as usual, except the hotel core above the lobby (the room's
        /// footprint, up to the top of the core) is left open; the core's own walls and floors collide instead.
        /// </summary>
        void AddHotelColliders(GameObject go, List<Tier> tiers, Vector3 pivot, Room r)
        {
            var h = r.hotel;
            var rest = new List<Tier>(tiers);
            var t = rest[0];
            rest.RemoveAt(0);
            AddColliders(go, rest, pivot);
            float coreTop = Mathf.Min(t.y1, r.y0 + h.topRel);
            float tx0 = t.c.x - t.size.x * 0.5f, tx1 = t.c.x + t.size.x * 0.5f, tz0 = t.c.y - t.size.y * 0.5f, tz1 = t.c.y + t.size.y * 0.5f;
            HRect(r, -r.W * 0.5f, 0f, r.W * 0.5f, r.D, out var hx0, out var hz0, out var hx1, out var hz1);
            hx0 = Mathf.Max(hx0, tx0); hx1 = Mathf.Min(hx1, tx1); hz0 = Mathf.Max(hz0, tz0); hz1 = Mathf.Min(hz1, tz1);
            void Box(float x0, float z0, float y0, float x1, float z1, float y1)
            {
                if (x1 - x0 < 0.01f || z1 - z0 < 0.01f || y1 - y0 < 0.01f) return;
                var bc = go.AddComponent<BoxCollider>();
                bc.center = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f) - pivot;
                bc.size = new Vector3(x1 - x0, y1 - y0, z1 - z0);
            }
            // Around the core (left, right, in front, behind), then everything above it.
            Box(tx0, tz0, t.y0, hx0, tz1, coreTop);
            Box(hx1, tz0, t.y0, tx1, tz1, coreTop);
            Box(hx0, tz0, t.y0, hx1, hz0, coreTop);
            Box(hx0, hz1, t.y0, hx1, tz1, coreTop);
            Box(tx0, tz0, coreTop, tx1, tz1, t.y1);
        }
    }
}
