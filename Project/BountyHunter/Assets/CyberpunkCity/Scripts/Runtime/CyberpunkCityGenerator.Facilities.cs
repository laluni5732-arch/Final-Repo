using System.Collections.Generic;
using Districts;
using GameHUD;
using UnityEngine;

namespace CyberpunkCity
{
    public partial class CyberpunkCityGenerator
    {
        // =====================================================================================
        //  District facilities: police stations (bounty payouts, holding cells), jails, hospitals (where downed
        //  hunters wake up), hotels (a room with a bed and a stash), the casino, and houses for sale (with a
        //  private garage, a bed and storage). Each is the ground floor of its own building.
        // =====================================================================================

        static readonly Color PoliceBlue = new Color(0.25f, 0.5f, 1f), HospitalRed = new Color(1f, 0.22f, 0.25f),
            HotelAmber = new Color(1f, 0.72f, 0.35f), JailGrey = new Color(0.75f, 0.8f, 0.85f), CasinoGold = new Color(1f, 0.8f, 0.3f),
            HouseGreen = new Color(0.45f, 1f, 0.6f);

        static Color FacilityColor(FacilityKind k) => k switch
        {
            FacilityKind.Police => PoliceBlue,
            FacilityKind.Hospital => HospitalRed,
            FacilityKind.Hotel => HotelAmber,
            FacilityKind.Jail => JailGrey,
            FacilityKind.Casino => CasinoGold,
            _ => HouseGreen,
        };

        static Material Mt(Color c, float metallic = 0f, float smooth = 0.35f) => DistrictMaterials.Lit(c, metallic, smooth);
        static Material Gl(Color c, float intensity = 4f) => DistrictMaterials.Glow(c, intensity);
        Material SteelMat => Props != null && Props.brushedSteel != null ? Props.brushedSteel : DarkMetal;
        Material LinenMat => Props != null && Props.linen != null ? Props.linen : Mt(new Color(0.9f, 0.9f, 0.88f));
        Material GlassMat { get { CityRuntimeMaterials.Ensure(); return CityRuntimeMaterials.GlassClear; } }

        // ================================================================== planning

        Room PlanFacility(Tier t, bool[] street, FacilityPlan fp)
        {
            if (fp.made) return null;
            var kind = fp.kind switch
            {
                FacilityKind.Police => RoomKind.Police,
                FacilityKind.Hospital => RoomKind.Hospital,
                FacilityKind.Hotel => RoomKind.Hotel,
                FacilityKind.Jail => RoomKind.Jail,
                FacilityKind.Casino => RoomKind.Casino,
                _ => RoomKind.House,
            };
            var (maxW, maxD, minW, minD) = kind switch
            {
                RoomKind.Casino => (26f, 19f, 18f, 14f),
                RoomKind.Hospital => (18f, 14f, 14f, 11f),
                RoomKind.Hotel => (17f, 14f, 13f, 11.5f),
                RoomKind.Jail => (18f, 14f, 14f, 11f),
                RoomKind.Police => (17f, 13f, 13f, 11f),
                _ => (16f, 12.5f, 15f, 11.6f),
            };
            int bi = _currentBlock.x, bj = _currentBlock.y;
            int best = -1;
            float bestW = 0f;
            for (int d = 0; d < 4; d++)
            {
                if (!street[d] || (kind == RoomKind.House && MonorailFace(bi, bj, d))) continue;
                float w = d % 2 == 0 ? t.size.x : t.size.y;
                if (w > bestW + 0.01f) { best = d; bestW = w; }
            }
            if (best < 0) return null;
            var r = new Room { kind = kind, dir = best, plan = fp };
            Face(t, best, out r.faceCenter, out r.n, out r.right, out r.faceWidth);
            r.fwd = -r.n;
            r.depth = best % 2 == 0 ? t.size.y : t.size.x;
            float innerW = r.faceWidth - 2f * WallT, innerD = r.depth - 2f * WallT;
            if (innerW < minW || innerD < minD) return null;
            float W = Mathf.Min(innerW, maxW), D = Mathf.Min(innerD, maxD);
            r.x0 = -W * 0.5f;
            r.x1 = W * 0.5f;
            r.z1 = WallT + D;
            r.doorX = 0f;
            r.y0 = t.y0;
            r.yC = t.y0 + RoomHeight;
            r.tierTop = t.y1;   // hotels: how many guest floors fit above the lobby
            if (kind == RoomKind.House)
            {
                const float bay = 5.6f;
                float gx0 = W * 0.5f - bay;
                r.doorX = r.Cx + (-W * 0.5f + gx0) * 0.5f;
                r.door2X = r.Cx + (gx0 + W * 0.5f) * 0.5f;
                r.door2W = 4.4f;
                r.door2H = 3.3f;
                r.liftSize = new Vector2(3.2f, 6.0f);
                r.lift = new Vector2((gx0 + W * 0.5f) * 0.5f, 1.1f + r.liftSize.y * 0.5f);
                r.terminal = new Vector2(gx0 + 0.5f, 2.4f);
                var door = r.faceCenter + r.right * r.door2X;
                r.curb = CurbOutside(door, best);
            }
            fp.made = true;
            _blockHasInterior = true;
            _shopSignDir = best;
            return r;
        }

        /// <summary>The road edge straight out from a point on a building face of the current block.</summary>
        Vector3 CurbOutside(Vector3 p, int dir)
        {
            int bi = _currentBlock.x, bj = _currentBlock.y;
            float hw = roadWidth * 0.5f;
            var block = Rect.MinMaxRect(RoadX(bi) + hw, RoadZ(bj) + hw, RoadX(bi + 1) - hw, RoadZ(bj + 1) - hw);
            float dist = dir switch
            {
                0 => p.z - block.yMin,
                1 => block.xMax - p.x,
                2 => block.yMax - p.z,
                _ => p.x - block.xMin,
            };
            var c = p + Normals[dir] * dist;
            c.y = 0f;
            return c;
        }

        // ================================================================== furnishing

        void FurnishFacility(CityMeshBuilder b, Room r)
        {
            switch (r.kind)
            {
                case RoomKind.Police: FurnishPolice(b, r, false); break;
                case RoomKind.Jail: FurnishPolice(b, r, true); break;
                case RoomKind.Hospital: FurnishHospital(b, r); break;
                case RoomKind.Hotel: FurnishHotel(b, r); break;
                case RoomKind.Casino: FurnishCasino(b, r); break;
                default: FurnishHouse(b, r); break;
            }
        }

        Quaternion FacingDoor(Room r) => Quaternion.LookRotation(r.n, Vector3.up);

        /// <summary>Police station (front desk, wanted posters, holding cells) or a jail (guard booth, visitor booths, a long cell row).</summary>
        void FurnishPolice(CityMeshBuilder b, Room r, bool jail)
        {
            float W = r.W, D = r.D, H = RoomHeight;
            var navy = Mt(new Color(0.07f, 0.1f, 0.2f), 0.1f, 0.4f);
            var desk = Props != null && Props.lightWood != null ? Props.lightWood : IWood;
            var steel = SteelMat;
            var bars = Mt(new Color(0.22f, 0.23f, 0.25f), 0.9f, 0.55f);
            var blue = Gl(new Color(0.2f, 0.45f, 1f), 5f);
            var red = Gl(new Color(1f, 0.1f, 0.12f), 5f);
            var floor = Props != null && Props.tilesDark != null ? Props.tilesDark : null;
            if (floor != null) RBox(b, r, 0f, D * 0.5f, 0f, W - 0.1f, 0.012f, D - 0.1f, floor, false);
            for (int s = -1; s <= 1; s += 2)
                RBox(b, r, s * (W * 0.5f - 0.03f), D * 0.5f, 0f, 0.05f, 1.2f, D - 0.2f, jail ? Mt(new Color(0.35f, 0.36f, 0.38f)) : navy, false);
            CeilingNeon(b, r, jail ? Gl(new Color(0.9f, 0.95f, 1f), 2.5f) : blue);

            // Holding cells along the back wall.
            float cellD = 3.2f;
            int n = Mathf.Clamp(Mathf.FloorToInt((W - 0.4f) / (jail ? 3.0f : 3.4f)), 2, jail ? 6 : 4);
            float cw = (W - 0.4f) / n, barZ = D - cellD;
            RBox(b, r, 0f, barZ, 3.0f, W - 0.1f, H - 3.0f, 0.3f, IWall);
            for (int i = 0; i < n; i++)
            {
                float cx = -W * 0.5f + 0.2f + cw * (i + 0.5f);
                if (i > 0) RBox(b, r, cx - cw * 0.5f, barZ + cellD * 0.5f, 0f, 0.2f, 3.0f, cellD, IWall);
                for (float x = -cw * 0.5f + 0.18f; x < cw * 0.5f - 0.1f; x += 0.19f)
                    RBox(b, r, cx + x, barZ, 0f, 0.045f, 3.0f, 0.045f, bars, false);
                RBox(b, r, cx, barZ, 1.05f, cw - 0.1f, 0.06f, 0.07f, bars, false);
                RBox(b, r, cx, barZ, 2.9f, cw - 0.1f, 0.1f, 0.09f, bars, false);
                RCollider(r, cx, barZ, 0f, cw, 3.0f, 0.12f);
                RBox(b, r, cx - cw * 0.18f, D - 0.32f, 0f, cw * 0.55f, 0.45f, 0.5f, steel);
                RBox(b, r, cx + cw * 0.32f, D - 0.4f, 0f, 0.45f, 0.42f, 0.55f, Mt(new Color(0.85f, 0.85f, 0.85f), 0.2f, 0.8f));
                r.spots.Add(("cell", r.P(cx - 0.2f, barZ + cellD * 0.5f, 0f), FacingDoor(r)));
                RLight(r, cx, barZ + 1.6f, 2.75f, new Color(0.85f, 0.92f, 1f), 0.55f, 4.5f);
                // A number over each cell.
                RBox(b, r, cx, barZ - 0.16f, 3.25f, 0.5f, 0.3f, 0.02f, jail ? Gl(new Color(1f, 0.75f, 0.2f), 3f) : blue, false);
            }

            if (!jail)
            {
                // Front desk on the left behind glass, the sergeant behind it.
                float deskZ = 4.0f, x0 = -W * 0.5f + 0.3f, x1 = -0.9f, cx = (x0 + x1) * 0.5f;
                RBox(b, r, cx, deskZ, 0f, x1 - x0, 1.1f, 0.75f, navy);
                RBox(b, r, cx, deskZ, 1.1f, x1 - x0 + 0.1f, 0.06f, 0.85f, desk, false);
                RBox(b, r, cx, deskZ - 0.3f, 1.16f, x1 - x0, 0.85f, 0.03f, GlassMat, false);
                RBox(b, r, cx - 1f, deskZ + 0.2f, 1.16f, 0.55f, 0.35f, 0.05f, Gl(new Color(0.3f, 0.7f, 1f), 1.5f), false);
                RBox(b, r, x0 + 0.1f, deskZ + 0.9f, 0f, 0.2f, 1.1f, 1.6f, navy);   // side of the desk pen
                r.spots.Add(("officer", r.P(cx + 0.4f, deskZ + 0.95f, 0f), FacingDoor(r)));
                // Badge on the wall behind (a blue / gold star plate), red-and-blue lights.
                RBox(b, r, cx, barZ - 0.2f, 3.35f, 1.2f, 1.2f, 0.06f, Mt(new Color(0.85f, 0.68f, 0.25f), 0.9f, 0.7f), false);
                RBox(b, r, cx - 1.2f, barZ - 0.2f, 3.6f, 0.4f, 0.1f, 0.05f, red, false);
                RBox(b, r, cx + 1.2f, barZ - 0.2f, 3.6f, 0.4f, 0.1f, 0.05f, blue, false);
                // Benches by the right wall, wanted posters on the left.
                RBox(b, r, W * 0.5f - 0.45f, 2.8f, 0f, 0.55f, 0.45f, 3.4f, steel);
                for (int k = 0; k < 3; k++) Poster(b, r, -W * 0.5f + 0.07f, 5.6f + k * 1.5f, 2.2f, r.right, 1.1f, 1.4f);
                RLight(r, cx, deskZ + 1.2f, H - 0.9f, new Color(0.35f, 0.5f, 1f), 1.4f, 6f);
                RLight(r, W * 0.25f, deskZ, H - 0.8f, new Color(1f, 0.25f, 0.25f), 0.8f, 5f);
            }
            else
            {
                // Guard booth on the right (glass front), visitor booths on the left.
                float bz = 3.6f, x0 = W * 0.5f - 4.8f, x1 = W * 0.5f - 0.3f, cx = (x0 + x1) * 0.5f;
                RBox(b, r, cx, bz, 0f, x1 - x0, 1.05f, 0.7f, Mt(new Color(0.3f, 0.32f, 0.34f), 0.6f, 0.4f));
                RBox(b, r, cx, bz, 1.05f, x1 - x0, 1.6f, 0.04f, GlassMat, false);
                RBox(b, r, x0, bz + 1.2f, 0f, 0.15f, H, 2.4f, IWall);
                r.spots.Add(("guard", r.P(cx, bz + 0.9f, 0f), FacingDoor(r)));
                for (int k = 0; k < 3; k++)
                {
                    float vz = 2.4f + k * 1.6f, vx = -W * 0.5f + 0.9f;
                    RBox(b, r, vx, vz, 0f, 1.0f, 0.8f, 0.05f, IWall);              // divider
                    RBox(b, r, vx + 0.5f, vz + 0.8f, 0.75f, 0.04f, 1.2f, 1.5f, GlassMat, false);
                    RBox(b, r, vx + 0.3f, vz + 0.8f, 0f, 0.4f, 0.75f, 1.4f, steel);  // counter
                    RBox(b, r, vx + 0.4f, vz + 0.4f, 1.0f, 0.06f, 0.25f, 0.08f, Mt(new Color(0.05f, 0.05f, 0.05f)), false);   // phone
                }
                RLight(r, cx, bz + 1f, H - 0.9f, new Color(1f, 0.85f, 0.55f), 1.2f, 6f);
                RLight(r, -W * 0.3f, D * 0.35f, H - 0.8f, new Color(0.9f, 0.95f, 1f), 1.6f, 8f);
            }
        }

        /// <summary>Hospital ward: reception, waiting chairs, a row of curtained beds with monitors and drips.</summary>
        void FurnishHospital(CityMeshBuilder b, Room r)
        {
            float W = r.W, D = r.D, H = RoomHeight;
            var white = Mt(new Color(0.93f, 0.94f, 0.95f), 0.1f, 0.5f);
            var steel = SteelMat;
            var curtain = Props != null && Props.curtain != null ? Props.curtain : Mt(new Color(0.55f, 0.75f, 0.78f));
            var blanket = Mt(new Color(0.35f, 0.55f, 0.75f));
            var screen = Gl(new Color(0.25f, 1f, 0.55f), 1.8f);
            var red = Gl(HospitalRed, 5f);
            var floor = Props != null && Props.tilesWhite != null ? Props.tilesWhite : white;
            RBox(b, r, 0f, D * 0.5f, 0f, W - 0.1f, 0.012f, D - 0.1f, floor, false);
            CeilingNeon(b, r, Gl(new Color(0.85f, 0.95f, 1f), 3f));

            // Reception on the right, front.
            float deskZ = 3.2f, x0 = W * 0.5f - 5.2f, x1 = W * 0.5f - 0.3f, cx = (x0 + x1) * 0.5f;
            RBox(b, r, cx, deskZ, 0f, x1 - x0, 1.05f, 0.7f, white);
            RBox(b, r, cx, deskZ - 0.36f, 0.4f, x1 - x0, 0.06f, 0.02f, red, false);
            RBox(b, r, x0, deskZ + 0.8f, 0f, 0.15f, 1.05f, 1.6f, white);
            RBox(b, r, cx + 0.8f, deskZ + 0.1f, 1.05f, 0.5f, 0.35f, 0.05f, screen, false);
            r.spots.Add(("reception", r.P(cx - 0.4f, deskZ + 0.95f, 0f), FacingDoor(r)));
            // The red cross on the wall behind it.
            RBox(b, r, cx, deskZ + 3.2f, 3.2f, 1.2f, 0.36f, 0.05f, red, false);
            RBox(b, r, cx, deskZ + 3.2f, 2.78f, 0.36f, 1.2f, 0.05f, red, false);

            // Waiting chairs, left front.
            for (int row = 0; row < 2; row++)
                for (int k = 0; k < 4; k++)
                {
                    float px = -W * 0.5f + 1.1f + k * 0.75f, pz = 2.2f + row * 1.6f;
                    RBox(b, r, px, pz, 0f, 0.6f, 0.45f, 0.55f, Mt(new Color(0.2f, 0.45f, 0.6f), 0.1f, 0.4f), row == 0 && k == 0);
                    RBox(b, r, px, pz + 0.26f, 0.45f, 0.6f, 0.45f, 0.06f, Mt(new Color(0.2f, 0.45f, 0.6f), 0.1f, 0.4f), false);
                }
            RCollider(r, -W * 0.5f + 2.2f, 3f, 0f, 3.2f, 0.9f, 2.4f);

            // Beds along the back wall: head at the wall, feet towards the door.
            int n = Mathf.Clamp(Mathf.FloorToInt((W - 1f) / 2.9f), 3, 6);
            float bw = (W - 1f) / n;
            for (int i = 0; i < n; i++)
            {
                float bx = -W * 0.5f + 0.5f + bw * (i + 0.5f);
                float bz = D - 1.25f;
                RBox(b, r, bx, bz, 0f, 1.0f, 0.5f, 2.1f, white);
                RBox(b, r, bx, bz, 0.5f, 0.94f, 0.14f, 2.0f, LinenMat, false);
                RBox(b, r, bx, D - 0.45f, 0.64f, 0.62f, 0.1f, 0.34f, LinenMat, false);
                RBox(b, r, bx, bz - 0.35f, 0.64f, 0.97f, 0.05f, 1.25f, blanket, false);
                RBox(b, r, bx, D - 0.2f, 0f, 1.0f, 1.1f, 0.08f, steel);
                // Monitor on a stand, a drip.
                RBox(b, r, bx + 0.72f, D - 0.5f, 0f, 0.05f, 1.35f, 0.05f, steel, false);
                RBox(b, r, bx + 0.72f, D - 0.5f, 1.35f, 0.42f, 0.32f, 0.08f, Mt(new Color(0.05f, 0.05f, 0.06f)), false);
                RBox(b, r, bx + 0.72f, D - 0.55f, 1.4f, 0.36f, 0.24f, 0.02f, screen, false);
                RBox(b, r, bx - 0.68f, D - 0.6f, 0f, 0.04f, 1.9f, 0.04f, steel, false);
                RBox(b, r, bx - 0.68f, D - 0.6f, 1.6f, 0.16f, 0.26f, 0.06f, Mt(new Color(0.8f, 0.9f, 1f), 0f, 0.9f), false);
                if (i < n - 1) RBox(b, r, bx + bw * 0.5f, D - 1.35f, 0f, 0.04f, 2.3f, 2.5f, curtain);
                r.spots.Add(("bed", r.P(bx, bz - 0.95f, 0.66f), FacingDoor(r)));
                r.spots.Add(("stand", r.P(bx + bw * 0.3f, bz - 1.75f, 0f), FacingDoor(r)));
                RLight(r, bx, bz, H - 0.6f, new Color(0.95f, 0.97f, 1f), 0.7f, 4f);
            }
            r.spots.Add(("doctor", r.P(-W * 0.15f, D - 4.1f, 0f), FacingDoor(r)));
            RLight(r, 0f, D * 0.4f, H - 0.5f, new Color(0.95f, 0.98f, 1f), 2.6f, Mathf.Max(W, D));
        }

        /// <summary>A hotel's accent colour (desk trim, elevator frame, room numbers) by its zone.</summary>
        static Color HotelAccent(ZoneId zone) => zone switch
        {
            ZoneId.Rich => RichGold,
            ZoneId.Slums => new Color(1f, 0.45f, 0.15f),
            ZoneId.Subs => new Color(0.5f, 0.9f, 0.6f),
            _ => HotelAmber,
        };

        /// <summary>
        /// Hotel: the lobby with the front desk, and the elevator at the back that goes up to the guest floors
        /// (CyberpunkCityGenerator.Hotel.cs builds those; the clerk books you a numbered room on one of them).
        /// </summary>
        void FurnishHotel(CityMeshBuilder b, Room r)
        {
            float W = r.W, D = r.D, H = RoomHeight;
            var zone = r.plan != null ? r.plan.zone : ZoneId.Downtown;
            Color accentC = HotelAccent(zone);
            var accent = Gl(accentC, 4f);
            var wood = Props != null && Props.woodFloor != null ? Props.woodFloor : IWood;
            var desk = zone == ZoneId.Rich && Props != null && Props.marble != null ? Props.marble : IWood;
            var fabric = Props != null && Props.upholstery != null ? Props.upholstery : Fabric(2);
            var carpet = Props != null && Props.carpet != null ? Props.carpet : Mt(new Color(0.3f, 0.08f, 0.1f));
            r.hotel = PlanHotel(r);
            float zf = r.hotel.zShaft;                     // the elevator wall at the back of the lobby
            var lobbyMat = (zone == ZoneId.Rich || zone == ZoneId.Downtown) && Props != null && Props.marble != null ? Props.marble : Pbr(Props?.plasterOld, IWall);

            // Lobby floor (up to the elevator wall).
            RBox(b, r, 0f, zf * 0.5f, 0f, W - 0.1f, 0.012f, zf - 0.1f, zone == ZoneId.Rich && Props != null && Props.marble != null ? Props.marble : wood, false);
            float deskZ = 3.3f, x0 = -W * 0.5f + 0.3f, x1 = -W * 0.5f + 5.0f, cx = (x0 + x1) * 0.5f;
            RBox(b, r, cx, deskZ, 0f, x1 - x0, 1.08f, 0.75f, desk);
            RBox(b, r, cx, deskZ - 0.38f, 0.85f, x1 - x0, 0.05f, 0.02f, accent, false);
            RBox(b, r, x1, deskZ + 0.8f, 0f, 0.15f, 1.08f, 1.6f, desk);
            r.spots.Add(("clerk", r.P(cx, deskZ + 0.95f, 0f), FacingDoor(r)));
            // A free-standing wall behind the clerk with the key board on it (the old lobby/room wall is gone: the
            // rooms are upstairs now, the elevator is at the back of the lobby).
            float kz = deskZ + 1.9f;
            RBox(b, r, cx, kz, 0f, x1 - x0, 2.8f, 0.15f, lobbyMat);
            RBox(b, r, cx, kz - 0.09f, 2.62f, x1 - x0, 0.05f, 0.03f, accent, false);
            RBox(b, r, cx, kz - 0.1f, 1.3f, 2.4f, 1.2f, 0.06f, IWood, false);
            for (int k = 0; k < 12; k++) RBox(b, r, cx - 1f + (k % 6) * 0.4f, kz - 0.15f, 1.5f + (k / 6) * 0.5f, 0.08f, 0.14f, 0.03f, Mt(RichGold, 1f, 0.8f), false);
            // Sofas and a plant on the right.
            RBox(b, r, W * 0.5f - 0.6f, 2.6f, 0f, 0.9f, 0.45f, 2.4f, fabric);
            RBox(b, r, W * 0.5f - 0.15f, 2.6f, 0.45f, 0.2f, 0.5f, 2.4f, fabric, false);
            RBox(b, r, W * 0.5f - 2.0f, 2.6f, 0f, 0.9f, 0.42f, 1.2f, IWood);
            float plantZ = Mathf.Min(D * 0.5f - 0.8f, zf - 1.2f);
            RBox(b, r, W * 0.5f - 0.7f, plantZ, 0f, 0.6f, 0.6f, 0.6f, Mt(new Color(0.2f, 0.18f, 0.16f)));
            RBox(b, r, W * 0.5f - 0.7f, plantZ, 0.6f, 0.9f, 1.1f, 0.9f, Mt(new Color(0.1f, 0.3f, 0.1f)), false);
            // Rugs: by the door, and a runner from there to the elevator.
            RBox(b, r, 0f, 2.2f, 0f, 3.6f, 0.015f, 2.4f, carpet, false);
            RBox(b, r, 0f, (3.4f + zf - 0.3f) * 0.5f, 0f, 1.6f, 0.015f, zf - 0.3f - 3.4f, carpet, false);
            RLight(r, cx, deskZ, H - 0.8f, accentC, 1.2f, 6f);

            // The elevator, guest corridors and room doors above (no random numbers: the city stays as it was).
            BuildHotelCore(b, r, r.hotel, accentC, lobbyMat);
            r.spots.Add(("hotelcore", r.P(0f, 0f, 0f), FacingDoor(r)));
            RLight(r, 0f, zf - 2.2f, H - 0.8f, new Color(1f, 0.82f, 0.6f), 1.3f, 7f);
        }

        /// <summary>The casino: slot machines along the walls, roulette and blackjack tables, a bar, gold everywhere.</summary>
        void FurnishCasino(CityMeshBuilder b, Room r)
        {
            float W = r.W, D = r.D, H = RoomHeight;
            var gold = Mt(RichGold, 1f, 0.85f);
            var goldGlow = Gl(RichGold, 5f);
            var red = Gl(new Color(1f, 0.1f, 0.2f), 4f);
            var felt = Mt(new Color(0.05f, 0.35f, 0.15f), 0f, 0.1f);
            var carpet = Mt(new Color(0.32f, 0.04f, 0.08f), 0f, 0.1f);
            var black = Mt(new Color(0.03f, 0.03f, 0.035f), 0.3f, 0.6f);
            var wood = IWood;
            RBox(b, r, 0f, D * 0.5f, 0f, W - 0.1f, 0.012f, D - 0.1f, carpet, false);
            CeilingNeon(b, r, goldGlow);
            for (int s = -1; s <= 1; s += 2)
            {
                RBox(b, r, s * (W * 0.5f - 0.03f), D * 0.5f, 3.6f, 0.05f, 0.08f, D - 0.2f, red, false);
                RBox(b, r, s * (W * 0.5f - 0.03f), D * 0.5f, 0f, 0.05f, 0.9f, D - 0.2f, black, false);
            }

            // Slot machines along both side walls, facing in.
            for (int s = -1; s <= 1; s += 2)
                for (float z = 2.6f; z < D - 3.2f; z += 1.45f)
                {
                    float x = s * (W * 0.5f - 0.6f);
                    RBox(b, r, x, z, 0f, 0.85f, 1.75f, 0.9f, black);
                    var inward = s < 0 ? r.right : -r.right;
                    var face = r.P(x, z, 0f) + inward * 0.44f;
                    b.AddBox(face + Vector3.up * 1.15f, AxisSize(r.right, r.fwd, 0.03f, 0.5f, 0.6f), Gl(new Color(0.4f, 0.8f, 1f), 1.5f), 0f);
                    b.AddBox(face + Vector3.up * 1.62f, AxisSize(r.right, r.fwd, 0.03f, 0.12f, 0.75f), s < 0 ? goldGlow : red, 0f);
                    b.AddBox(r.P(x, z, 1.78f), new Vector3(0.6f, 0.05f, 0.6f), goldGlow, 0f);
                    r.spots.Add(("slot", r.P(x, z, 0f) + inward * 0.45f, Quaternion.LookRotation(inward, Vector3.up)));
                }

            // Roulette (left) and blackjack (right) tables, the staff behind them.
            float tz = D * 0.46f, rx = -W * 0.2f, bx = W * 0.2f;
            RBox(b, r, rx, tz, 0f, 3.2f, 0.82f, 1.5f, wood);
            RBox(b, r, rx, tz, 0.82f, 3.0f, 0.04f, 1.3f, felt, false);
            b.AddPrism(r.P(rx - 0.9f, tz, 0.86f), 0.55f, 0.12f, 24, wood, Mt(new Color(0.5f, 0.08f, 0.08f), 0.2f, 0.6f), Vector2.one, Vector2.zero);
            b.AddPrism(r.P(rx - 0.9f, tz, 0.98f), 0.12f, 0.12f, 12, gold, gold, Vector2.one, Vector2.zero);
            for (int k = 0; k < 12; k++) RBox(b, r, rx + 0.1f + (k % 6) * 0.22f, tz - 0.25f + (k / 6) * 0.3f, 0.865f, 0.2f, 0.005f, 0.26f, k % 2 == 0 ? Mt(new Color(0.7f, 0.05f, 0.05f)) : black, false);
            r.spots.Add(("roulette", r.P(rx, tz + 1.15f, 0f), FacingDoor(r)));
            RBox(b, r, bx, tz, 0f, 2.6f, 0.82f, 1.3f, wood);
            RBox(b, r, bx, tz, 0.82f, 2.4f, 0.04f, 1.1f, felt, false);
            RBox(b, r, bx, tz + 0.35f, 0.86f, 0.5f, 0.12f, 0.2f, black, false);   // card shoe
            r.spots.Add(("blackjack", r.P(bx, tz + 1.0f, 0f), FacingDoor(r)));
            RLight(r, rx, tz, H - 1.2f, new Color(1f, 0.85f, 0.5f), 2f, 6f);
            RLight(r, bx, tz, H - 1.2f, new Color(1f, 0.85f, 0.5f), 2f, 6f);

            // The cashier's bar at the back, the host behind it.
            RBox(b, r, 0f, D - 1.4f, 0f, W * 0.55f, 1.1f, 0.7f, wood);
            RBox(b, r, 0f, D - 1.4f, 1.1f, W * 0.55f + 0.1f, 0.06f, 0.8f, gold, false);
            RBox(b, r, 0f, D - 1.78f, 0.3f, W * 0.55f, 0.05f, 0.02f, goldGlow, false);
            RBox(b, r, 0f, D - 0.12f, 1.4f, W * 0.5f, 1.8f, 0.12f, Props != null && Props.mirror != null ? Props.mirror : black, false);
            r.spots.Add(("host", r.P(0f, D - 0.7f, 0f), FacingDoor(r)));
            // Gold pillars and chandeliers.
            for (int s = -1; s <= 1; s += 2)
            {
                RBox(b, r, s * W * 0.33f, D * 0.72f, 0f, 0.6f, H, 0.6f, gold);
                RBox(b, r, s * W * 0.33f, 2.2f, 0f, 0.6f, H, 0.6f, gold);
            }
            for (int k = 0; k < 3; k++)
            {
                float z = D * (0.25f + k * 0.25f);
                RBox(b, r, 0f, z, H - 0.9f, 1.4f, 0.5f, 1.4f, goldGlow, false);
                RBox(b, r, 0f, z, H - 0.4f, 0.05f, 0.4f, 0.05f, gold, false);
                RLight(r, 0f, z, H - 1.3f, new Color(1f, 0.82f, 0.5f), 1.8f, 9f);
            }
            r.spinLights.Add((r.P(-W * 0.3f, D * 0.5f, H - 0.3f), new Color(1f, 0.75f, 0.2f)));
            r.spinLights.Add((r.P(W * 0.3f, D * 0.5f, H - 0.3f), new Color(1f, 0.15f, 0.3f)));
        }

        /// <summary>A house: a garage bay with a car lift on one side; living room, kitchen, bed and storage on the other.</summary>
        void FurnishHouse(CityMeshBuilder b, Room r)
        {
            float W = r.W, D = r.D, H = RoomHeight;
            var zone = r.plan != null ? r.plan.zone : ZoneId.Subs;
            const float bay = 5.6f;
            float gx0 = W * 0.5f - bay, lx0 = -W * 0.5f, lx1 = gx0 - 0.2f, lcx = (lx0 + lx1) * 0.5f;
            var wood = Props != null && Props.woodFloor != null ? Props.woodFloor : IWood;
            var fabric = Props != null && Props.upholstery != null ? Props.upholstery : Fabric(3);
            var counter = zone == ZoneId.Rich && Props != null && Props.marble != null ? Props.marble : Props != null && Props.tilesWhite != null ? Props.tilesWhite : IWood;
            var steel = SteelMat;
            var warm = new Color(1f, 0.8f, 0.58f);

            // Living side floor.
            RBox(b, r, lcx, D * 0.5f, 0f, lx1 - lx0 - 0.1f, 0.012f, D - 0.1f, zone == ZoneId.Slums && Props != null && Props.plasterOld != null ? Props.concreteDark ?? wood : wood, false);
            // Wall between the living room and the garage, with a doorway at the back.
            float gapA = D - 3.0f, gapB = D - 1.7f;
            RBox(b, r, gx0 - 0.1f, gapA * 0.5f, 0f, 0.2f, H, gapA, IWall);
            RBox(b, r, gx0 - 0.1f, (gapB + D) * 0.5f, 0f, 0.2f, H, D - gapB, IWall);
            RBox(b, r, gx0 - 0.1f, (gapA + gapB) * 0.5f, 2.4f, 0.2f, H - 2.4f, gapB - gapA, IWall);

            // Bed in the back-left corner (head against the back wall).
            float bedX = lx0 + 1.25f, bedZ = D - 1.2f;
            RBox(b, r, bedX, bedZ, 0f, 1.7f, 0.42f, 2.1f, IWood);
            RBox(b, r, bedX, bedZ, 0.42f, 1.64f, 0.18f, 2.0f, LinenMat, false);
            RBox(b, r, bedX, D - 0.42f, 0.6f, 1.3f, 0.12f, 0.34f, LinenMat, false);
            RBox(b, r, bedX, bedZ - 0.35f, 0.6f, 1.68f, 0.06f, 1.25f, Fabric(0), false);
            RBox(b, r, bedX + 1.2f, D - 0.35f, 0f, 0.5f, 0.55f, 0.45f, IWood);
            RBox(b, r, bedX + 1.2f, D - 0.35f, 0.55f, 0.16f, 0.3f, 0.16f, Gl(warm, 3f), false);
            r.spots.Add(("bed", r.P(bedX - 0.35f, bedZ - 0.95f, 0.62f), FacingDoor(r)));
            r.spots.Add(("stand", r.P(bedX + 1.1f, bedZ - 1.7f, 0f), FacingDoor(r)));
            r.spots.Add(("chest", r.P(bedX, bedZ - 1.45f, 0f), FacingDoor(r)));
            RBox(b, r, bedX, bedZ - 1.45f, 0f, 1.2f, 0.5f, 0.5f, IWood);

            // Kitchen along the left wall at the front.
            RBox(b, r, lx0 + 0.35f, 2.6f, 0f, 0.65f, 0.92f, 3.6f, IWood);
            RBox(b, r, lx0 + 0.35f, 2.6f, 0.92f, 0.7f, 0.05f, 3.7f, counter, false);
            RBox(b, r, lx0 + 0.1f, 2.6f, 1.5f, 0.3f, 0.7f, 3.4f, IWood, false);
            RBox(b, r, lx0 + 0.45f, 4.8f, 0f, 0.75f, 1.9f, 0.75f, steel);           // fridge
            RBox(b, r, lcx + 0.6f, 3.0f, 0f, 1.4f, 0.75f, 0.9f, IWood);             // table
            for (int s = -1; s <= 1; s += 2) RBox(b, r, lcx + 0.6f + s * 0.95f, 3.0f, 0f, 0.42f, 0.45f, 0.42f, IWood, false);

            // Couch facing the TV on the garage wall; a rug.
            float tvZ = D * 0.55f;
            RBox(b, r, lx1 - 0.08f, tvZ, 1.2f, 0.06f, 0.85f, 1.5f, Mt(new Color(0.02f, 0.02f, 0.03f), 0.4f, 0.9f), false);
            RBox(b, r, lx1 - 0.12f, tvZ, 1.25f, 0.02f, 0.75f, 1.4f, Gl(new Color(0.3f, 0.5f, 0.9f), 0.8f), false);
            RBox(b, r, lx1 - 3.1f, tvZ, 0f, 0.9f, 0.45f, 2.3f, fabric);
            RBox(b, r, lx1 - 3.5f, tvZ, 0.45f, 0.2f, 0.5f, 2.3f, fabric, false);
            RBox(b, r, lx1 - 1.8f, tvZ, 0f, 0.6f, 0.4f, 1.0f, IWood);
            RBox(b, r, lx1 - 2.2f, tvZ, 0f, 2.6f, 0.012f, 2.8f, Props != null && Props.rug != null ? Props.rug : Fabric(4), false);
            // The gun locker by the front wall.
            RBox(b, r, lx1 - 0.45f, 1.2f, 0f, 0.7f, 2.0f, 1.1f, steel);
            RBox(b, r, lx1 - 0.82f, 1.2f, 1.7f, 0.02f, 0.06f, 0.9f, Gl(new Color(0.3f, 0.9f, 1f), 3f), false);
            r.spots.Add(("locker", r.P(lx1 - 0.45f, 1.2f, 0f), Quaternion.LookRotation(-r.right, Vector3.up)));
            RLight(r, lcx, D * 0.45f, H - 0.7f, warm, 1.4f, 7f);
            RLight(r, bedX, bedZ - 1f, H - 0.8f, warm, 0.7f, 4f);

            // ---- the garage bay ----
            var stripes = PaintYellowMat;
            var concrete = Props != null && Props.concreteDark != null ? Props.concreteDark : ConcreteMat;
            var pit = LiftRect(r);
            float yTop = r.y0 - Curb, yBot = r.y0 - LiftPitDepth;
            var lo = new[] { new Vector3(pit.xMin, yBot, pit.yMin), new Vector3(pit.xMax, yBot, pit.yMin), new Vector3(pit.xMax, yBot, pit.yMax), new Vector3(pit.xMin, yBot, pit.yMax) };
            var hi = new[] { new Vector3(pit.xMin, yTop, pit.yMin), new Vector3(pit.xMax, yTop, pit.yMin), new Vector3(pit.xMax, yTop, pit.yMax), new Vector3(pit.xMin, yTop, pit.yMax) };
            for (int s = 0; s < 4; s++)
            {
                int nn = (s + 1) % 4;
                b.AddQuad(concrete, lo[nn], lo[s], hi[s], hi[nn]);
            }
            b.AddQuad(concrete, lo[0], lo[1], lo[2], lo[3]);
            float lw = r.liftSize.x, ll = r.liftSize.y;
            RBox(b, r, r.lift.x, r.lift.y - ll * 0.5f - 0.12f, 0f, lw + 0.48f, 0.012f, 0.24f, stripes, false);
            RBox(b, r, r.lift.x, r.lift.y + ll * 0.5f + 0.12f, 0f, lw + 0.48f, 0.012f, 0.24f, stripes, false);
            for (int s = -1; s <= 1; s += 2)
                RBox(b, r, r.lift.x + s * (lw * 0.5f + 0.12f), r.lift.y, 0f, 0.24f, 0.012f, ll, stripes, false);
            AddPointLight(r.P(r.lift.x, r.lift.y, 0f) + Vector3.down * (LiftPitDepth - 0.4f), new Color(1f, 0.75f, 0.4f), 1.4f, 4.5f, "Garage Pit Light", 10.5f);
            RBox(b, r, W * 0.5f - 0.03f, D * 0.5f, 0f, 0.04f, 2.2f, D - 0.2f, Props != null && Props.metalPanels != null ? Props.metalPanels : DarkMetal, false);
            var tp = r.terminal;
            RBox(b, r, tp.x, tp.y, 0f, 0.5f, 1.05f, 0.45f, steel);
            RBox(b, r, tp.x + 0.05f, tp.y, 1.05f, 0.5f, 0.42f, 0.5f, DarkMetal, false);
            RBox(b, r, tp.x + 0.3f, tp.y, 1.52f, 0.04f, 0.04f, 0.5f, _lib.neon[0], false);
            RBox(b, r, r.lift.x, D - 0.6f, 0f, 2.4f, 0.9f, 0.6f, steel);   // workbench
            RLight(r, r.lift.x, D * 0.45f, H - 0.7f, new Color(0.85f, 0.95f, 1f), 1.6f, 7f);

            // Driveway apron over the curb and the roll-up door housing, outside.
            var door2 = r.faceCenter + r.right * r.door2X;
            var apronEnd = r.curb + r.n * 1.3f;
            float aw = r.door2W * 0.5f + 0.5f;
            var q0 = apronEnd - r.right * aw; q0.y = 0.006f;
            var q1 = apronEnd + r.right * aw; q1.y = 0.006f;
            var q2 = r.curb + r.right * aw; q2.y = Curb + 0.006f;
            var q3 = r.curb - r.right * aw; q3.y = Curb + 0.006f;
            if (Vector3.Cross(q3 - q0, q1 - q0).y > 0f) b.AddQuad(concrete, q0, q1, q2, q3); else b.AddQuad(concrete, q0, q3, q2, q1);
            var housing = door2 + r.n * 0.25f + Vector3.up * (r.y0 + r.door2H + 0.45f);
            b.AddBox(housing, AxisSize(r.right, r.n, r.door2W + 0.6f, 0.5f, 0.5f), steel, 0f);
            // Porch light and house number by the front door.
            var door1 = r.faceCenter + r.right * r.doorX + Vector3.up * r.y0;
            b.AddBox(door1 + r.n * 0.12f + r.right * (DoorW * 0.5f + 0.45f) + Vector3.up * 2.4f, new Vector3(0.2f, 0.25f, 0.2f), Gl(warm, 3f), 0f);
            AddPointLight(door1 + r.n * 0.8f + Vector3.up * 2.6f, warm, 1.6f, 6f, "Porch Light", 10.2f);
        }

        // ================================================================== world objects

        /// <summary>Registers the facility and creates its people, interactive parts, sign and map marker.</summary>
        void FinishFacility(GameObject building, Room r)
        {
            var fp = r.plan;
            var parent = building.transform;
            var door = r.faceCenter + r.right * r.doorX + Vector3.up * r.y0;
            var color = FacilityColor(fp.kind);
            var f = new Facility
            {
                kind = fp.kind, zone = fp.zone, id = fp.id, name = fp.name, root = parent,
                door = door, outward = r.n, curb = CurbOutside(door, r.dir) + Vector3.up * Curb,
                number = fp.index,
            };
            var zdef = CityZones.Get(fp.zone);
            int seedBase = seed + fp.index * 101 + (int)fp.kind * 13 + (int)fp.zone * 7;
            int npc = 0;
            foreach (var (what, pos, rot) in r.spots)
            {
                var fwd = rot * Vector3.forward;
                switch (what)
                {
                    case "cell": f.cells.Add(new Pose(pos, rot)); break;
                    case "bed":
                        f.beds.Add(new Pose(pos, rot));
                        if (fp.kind != FacilityKind.Hospital)
                        {
                            // The spot is where you lie, 0.95 m toward the door from the middle of the bed (and a little to
                            // one side): the trigger goes over the bed, so it no longer covers the stash / chest at its foot.
                            float side = fp.kind == FacilityKind.Hotel ? 0.4f : fp.kind == FacilityKind.House ? 0.35f : 0f;
                            RestBed.Create(parent, pos, rot, fp.id, fp.name, Quaternion.Inverse(rot) * (-fwd * 0.95f + r.right * side));
                        }
                        break;
                    case "stand": f.standSpots.Add(new Pose(pos, rot)); break;
                    case "officer":
                        StaffNpc.Spawn<PoliceOfficer>(parent, pos, fwd, Outfit.Police, seedBase + npc++, "Desk Sergeant", fp.name, PoliceBlue, fp.id);
                        break;
                    case "guard":
                        StaffNpc.Spawn<JailGuard>(parent, pos, fwd, Outfit.Guard, seedBase + npc++, "Corrections Officer", fp.name, JailGrey, fp.id);
                        break;
                    case "reception":
                        StaffNpc.Spawn<HospitalReceptionist>(parent, pos, fwd, Outfit.Nurse, seedBase + npc++, "Admissions", fp.name, HospitalRed, fp.id);
                        break;
                    case "doctor":
                        StaffNpc.Spawn<HospitalDoctor>(parent, pos, fwd, Outfit.Doctor, seedBase + npc++, "Attending Physician", fp.name, HospitalRed, fp.id);
                        break;
                    case "clerk":
                        StaffNpc.Spawn<HotelClerk>(parent, pos, fwd, Outfit.Receptionist, seedBase + npc++, "Front Desk", fp.name, zdef.color, fp.id);
                        break;
                    case "roulette":
                        StaffNpc.Spawn<CasinoCroupier>(parent, pos, fwd, Outfit.Croupier, seedBase + npc++, "Roulette Croupier", fp.name, CasinoGold, fp.id).game = CasinoGame.Roulette;
                        break;
                    case "blackjack":
                        StaffNpc.Spawn<CasinoCroupier>(parent, pos, fwd, Outfit.Croupier, seedBase + npc++, "Blackjack Dealer", fp.name, CasinoGold, fp.id).game = CasinoGame.Blackjack;
                        break;
                    case "host":
                        StaffNpc.Spawn<CasinoHost>(parent, pos, fwd, Outfit.Suit, seedBase + npc++, "Casino Host", fp.name, CasinoGold, fp.id);
                        break;
                    case "slot":
                        SlotMachine.Create(parent, pos, rot, fp.id);
                        break;
                    case "hotelcore":
                        // Hotels: the elevator, room doors and the HotelTower that fits out your booked room.
                        FinishHotel(parent, r, f, HotelAccent(fp.zone));
                        break;
                    case "roomdoor":
                    {
                        var d = InnerDoor(parent, pos, r.n);
                        string id = fp.id;
                        d.allowOpen = () => DistrictState.HasHotelRoom(id);
                        LockedDoorPrompt.Add(d, id);
                        break;
                    }
                    case "stash":
                        StorageBox.Create(parent, pos + Vector3.up * 0.3f, new Vector3(1.2f, 0.6f, 0.6f), rot, fp.id + "-stash", "Room Stash", fp.name, 30, color, fp.id);
                        break;
                    case "chest":
                        StorageBox.Create(parent, pos + Vector3.up * 0.25f, new Vector3(1.2f, 0.5f, 0.5f), rot, fp.id + "-chest", "Bedroom Chest", fp.name, 40, color, fp.id);
                        break;
                    case "locker":
                        // (Its size in its own frame: it faces into the room, so the 1.1 m side runs across. It was turned 90 degrees.)
                        StorageBox.Create(parent, pos + Vector3.up * 1.0f, new Vector3(1.1f, 2.0f, 0.7f), rot, fp.id + "-locker", "Gun Locker", fp.name, 24, color, fp.id);
                        break;
                    case "wardrobe":
                        StorageBox.Create(parent, pos + Vector3.up * 1.1f, new Vector3(1.4f, 2.2f, 0.6f), rot, fp.id + "-wardrobe", "Wardrobe", fp.name, 20, color, fp.id);   // (was turned 90 degrees)
                        break;
                }
            }

            if (fp.kind == FacilityKind.Police) PoliceWantedScreens(parent, door, r.n, r.right, r.faceWidth);
            if (fp.kind == FacilityKind.Police || fp.kind == FacilityKind.Jail)
            {
                var jail = building.AddComponent<JailBlock>();
                jail.facilityId = fp.id;
                jail.zone = fp.zone;
            }

            if (fp.kind == FacilityKind.House)
            {
                f.price = zdef.housePrice + (fp.index * 7919 + seed) % 5 * (zdef.housePrice / 20);
                f.number = 12 + (fp.index * 37 + seed) % 80;
                FinishHouseGarage(building, r, f);
                if (r.slidingDoor != null)
                {
                    string id = fp.id;
                    r.slidingDoor.allowOpen = () => DistrictState.OwnsHouse(id);
                    LockedDoorPrompt.Add(r.slidingDoor, id);
                }
                HouseForSale.Create(parent, door + r.n * 1.6f + r.right * (-DoorW * 0.5f - 1.2f) + Vector3.up * Curb * 0f, r.n, f);
            }
            else
            {
                string line = fp.kind switch
                {
                    FacilityKind.Police => "POLICE  //  BOUNTY PAYOUTS",
                    FacilityKind.Hospital => "HOSPITAL  //  EMERGENCY",
                    FacilityKind.Hotel => "HOTEL  //  ROOMS " + Bank(zdef.hotelPrice) + " / STAY",
                    FacilityKind.Jail => "DETENTION CENTER",
                    _ => "CASINO  //  SLOTS  //  ROULETTE  //  BLACKJACK",
                };
                Vehicles.VehicleSigns.Sign(parent, door + Vector3.up * (DoorH + 1.35f), r.n, Mathf.Clamp(r.faceWidth - 3f, 4f, fp.kind == FacilityKind.Casino ? 12f : 8f), fp.name, line, color);
                if (fp.kind == FacilityKind.Hotel) f.price = zdef.hotelPrice;
                if (fp.kind == FacilityKind.Hospital)
                {
                    // A big red cross high up on the facade.
                    var cross = new CityMeshBuilder();
                    var c = door + r.n * 0.15f + Vector3.up * (RoomHeight + 2.8f);
                    cross.AddBox(c, AxisSize(r.right, r.n, 2.4f, 0.7f, 0.12f), Gl(HospitalRed, 6f), 0f);
                    cross.AddBox(c, AxisSize(r.right, r.n, 0.7f, 2.4f, 0.12f), Gl(HospitalRed, 6f), 0f);
                    Commit(cross, "Hospital Cross", parent, Vector3.zero, false);
                    AddPointLight(c + r.n * 1.5f, HospitalRed, 6f, 12f, "Cross Light", 10.3f);
                }
                if (fp.kind == FacilityKind.Casino)
                {
                    var arch = new CityMeshBuilder();
                    var gold = Gl(CasinoGold, 6f);
                    for (int s = -1; s <= 1; s += 2)
                        arch.AddBox(door + r.n * 0.6f + r.right * (s * 2.2f) + Vector3.up * 2.2f, new Vector3(0.25f, 4.4f, 0.25f), gold, YRot(r.n));
                    arch.AddBox(door + r.n * 0.6f + Vector3.up * 4.45f, AxisSize(r.right, r.n, 4.7f, 0.25f, 0.25f), gold, 0f);
                    var archGo = Commit(arch, "Casino Arch", parent, Vector3.zero, false);
                    if (archGo != null && addColliders)
                        for (int s = -1; s <= 1; s += 2)
                        {
                            var post = new GameObject("Arch Post");
                            post.transform.SetParent(archGo.transform, false);
                            post.transform.SetPositionAndRotation(door + r.n * 0.6f + r.right * (s * 2.2f) + Vector3.up * 2.2f, Quaternion.LookRotation(r.n, Vector3.up));
                            post.AddComponent<BoxCollider>().size = new Vector3(0.3f, 4.4f, 0.3f);
                        }
                    AddPointLight(door + r.n * 2f + Vector3.up * 3f, CasinoGold, 8f, 14f, "Casino Light", 10.4f);
                }
            }

            var markerGo = new GameObject(fp.name + " Marker");
            markerGo.transform.SetParent(parent, false);
            markerGo.transform.position = door;
            var (icon, glyph, cat) = fp.kind switch
            {
                FacilityKind.Police => (MinimapIcon.Square, "*", MapCategory.Police),
                FacilityKind.Hospital => (MinimapIcon.Square, "+", MapCategory.Hospital),
                FacilityKind.Hotel => (MinimapIcon.Square, "H", MapCategory.Hotel),
                FacilityKind.Jail => (MinimapIcon.Square, "J", MapCategory.Police),
                FacilityKind.Casino => (MinimapIcon.Diamond, "$", MapCategory.Casino),
                _ => (MinimapIcon.Square, "h", MapCategory.Property),
            };
            MinimapMarker.Add(markerGo, icon, color, glyph, fp.name, size: fp.kind == FacilityKind.Casino ? 24f : 20f, priority: 12).category = cat;
            CityFacilities.Register(f);
        }

        static string Bank(long amount) => Devices.Bank.Format(amount);

        /// <summary>The house's private garage: driveway ramp, car lift, roll-up door, owner-only terminal.</summary>
        void FinishHouseGarage(GameObject building, Room r, Facility f)
        {
            var parent = building.transform;
            var door2 = r.faceCenter + r.right * r.door2X + Vector3.up * r.y0;
            _doorways.Add(door2 + r.right * 1.7f);
            _doorways.Add(door2 - r.right * 1.7f);
            _driveways.Add(new Vector4(door2.x, door2.z, r.curb.x, r.curb.z));
            if (addColliders)
            {
                var low = r.curb + r.n * 1.3f;
                var high = r.curb + Vector3.up * Curb;
                var slope = (high - low).normalized;
                var ramp = new GameObject("Driveway Ramp");
                ramp.transform.SetParent(parent, true);
                var rot = Quaternion.LookRotation(slope, Vector3.up);
                ramp.transform.SetPositionAndRotation((low + high) * 0.5f - (rot * Vector3.up) * 0.15f, rot);
                var bc = ramp.AddComponent<BoxCollider>();
                bc.size = new Vector3(r.door2W + 1f, 0.3f, Vector3.Distance(low, high) + 0.02f);
            }
            var lift = BuildLift(parent, r, r.P(r.lift.x, r.lift.y, 0f));
            float dw = r.doorW, dh = r.doorH;
            r.doorW = r.door2W;
            r.doorH = r.door2H;
            var roll = BuildRollDoor(parent, r, door2);
            r.doorW = dw;
            r.doorH = dh;
            var g = Vehicles.PublicGarage.Create(parent, 100 + r.plan.index + (int)r.plan.zone * 10, seed, lift.transform, LiftPitDepth, r.liftSize,
                roll.transform, r.door2H, r.P(r.terminal.x, r.terminal.y, 0f), Quaternion.LookRotation(r.right, Vector3.up),
                door2, r.n, 5f, f.id, f.name + " Garage");
            f.garage = g;
        }

        /// <summary>A sliding door inside a room (a hotel room's), on the floor at <paramref name="pos"/>, panels across <paramref name="normal"/>.</summary>
        CitySlidingDoor InnerDoor(Transform parent, Vector3 pos, Vector3 normal)
        {
            var door = new GameObject("Room Door");
            door.transform.SetParent(parent, false);
            door.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(normal, Vector3.up));
            Transform MakePanel(string name, float x)
            {
                var p = new GameObject(name);
                p.transform.SetParent(door.transform, false);
                p.transform.localPosition = new Vector3(x, 0f, 0f);
                if (_doorMesh != null)
                {
                    p.AddComponent<MeshFilter>().sharedMesh = _doorMesh;
                    p.AddComponent<MeshRenderer>().sharedMaterials = _doorMats;
                }
                var bc = p.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, DoorH * 0.5f, 0f);
                bc.size = new Vector3(DoorW * 0.5f, DoorH, 0.14f);
                return p.transform;
            }
            var sd = door.AddComponent<CitySlidingDoor>();
            sd.leftPanel = MakePanel("Left Panel", -DoorW * 0.25f);
            sd.rightPanel = MakePanel("Right Panel", DoorW * 0.25f);
            sd.slideDistance = DoorW * 0.5f - 0.08f;
            sd.triggerRadius = 2.4f;
            return sd;
        }
    }
}
