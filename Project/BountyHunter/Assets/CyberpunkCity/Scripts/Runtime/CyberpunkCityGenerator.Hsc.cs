using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// HSC headquarters: the downtown mega tower closest to the centre is the bounty organisation's tower. It gets a
    /// crown section on top (so it's the tallest thing in the skyline) with "HSC" lit on every side, and a glass-fronted
    /// lobby on the ground floor with the contracts desk. Everything here draws from its own random numbers, so the rest
    /// of the city is laid out exactly as before.
    /// </summary>
    public partial class CyberpunkCityGenerator
    {
        static readonly Color HscCyan = new Color(0.25f, 0.85f, 1f);

        Vector2Int _hscBlock = new Vector2Int(-1, -1);
        /// <summary>Signage: this face's random street signs are drawn (same random numbers) but left out.</summary>
        int _hideSignsDir = -1;
        /// <summary>While set, queued point lights still draw their random priority but aren't kept.</summary>
        bool _dropLights;

        /// <summary>Plans the HSC lobby on the podium's ground floor, its doors on the side facing <paramref name="toward"/>.</summary>
        Room PlanHscLobby(Tier podium, Vector2 toward)
        {
            var c = podium.c;
            var to = new Vector3(toward.x - c.x, 0f, toward.y - c.y);
            if (to.sqrMagnitude < 1f) to = new Vector3(-c.x, 0f, -c.y);
            int best = 0;
            float bestDot = float.MinValue;
            for (int d = 0; d < 4; d++)
            {
                float dot = Vector3.Dot(Normals[d], to.normalized);
                if (dot > bestDot) { bestDot = dot; best = d; }
            }
            var r = new Room { kind = RoomKind.Hsc, dir = best };
            Face(podium, best, out r.faceCenter, out r.n, out r.right, out r.faceWidth);
            r.fwd = -r.n;
            r.depth = best % 2 == 0 ? podium.size.y : podium.size.x;
            r.y0 = podium.y0;
            r.yC = podium.y0 + Mathf.Clamp(podium.y1 - podium.y0 - 7f, RoomHeight, 8f);
            float innerW = r.faceWidth - 2f * WallT;
            float W = Mathf.Min(innerW, 30f);
            float D = Mathf.Min(r.depth - 2f * WallT, 20f);
            r.x0 = -W * 0.5f;
            r.x1 = W * 0.5f;
            r.z1 = WallT + D;
            r.doorX = 0f;
            r.doorW = 3.3f;
            r.doorH = 3.4f;
            return r;
        }

        /// <summary>The lobby: reception desk, the HSC letters on the back wall, columns, benches, elevators, the canopy outside.</summary>
        void FurnishHsc(CityMeshBuilder b, Room r)
        {
            float W = r.W, D = r.D, H = r.yC - r.y0;
            var cyan = Gl(HscCyan, 5f);
            var white = Gl(new Color(0.85f, 0.93f, 1f), 3f);
            var dark = Mt(new Color(0.05f, 0.06f, 0.08f), 0.6f, 0.75f);
            var panel = Mt(new Color(0.8f, 0.83f, 0.86f), 0.1f, 0.65f);
            var steel = SteelMat;

            // White corporate cladding on the walls, a lit seam at the floor.
            RBox(b, r, 0f, D - 0.05f, 0f, W - 0.2f, H - 0.05f, 0.06f, panel, false);
            for (int s = -1; s <= 1; s += 2)
            {
                RBox(b, r, s * (W * 0.5f - 0.05f), D * 0.5f, 0f, 0.06f, H - 0.05f, D - 0.2f, panel, false);
                RBox(b, r, s * (W * 0.5f - 0.1f), D * 0.5f, 0.08f, 0.03f, 0.04f, D - 0.3f, cyan, false);
            }
            RBox(b, r, 0f, D - 0.1f, 0.08f, W - 0.4f, 0.04f, 0.03f, cyan, false);

            // A lit line in the floor from the doors to the desk.
            float deskZ = D * 0.6f, deskW = Mathf.Min(9f, W * 0.4f);
            RBox(b, r, 0f, (deskZ - 0.6f) * 0.5f, 0f, 0.14f, 0.016f, deskZ - 0.8f, cyan, false);

            // Reception desk with a glowing front, wings either side, terminals on top.
            RBox(b, r, 0f, deskZ, 0f, deskW, 1.08f, 0.9f, dark);
            RBox(b, r, 0f, deskZ - 0.05f, 1.08f, deskW + 0.2f, 0.06f, 1.15f, panel, false);
            RBox(b, r, 0f, deskZ - 0.47f, 0.55f, deskW - 0.4f, 0.05f, 0.02f, cyan, false);
            RBox(b, r, 0f, deskZ - 0.47f, 0.12f, deskW - 0.4f, 0.03f, 0.02f, cyan, false);
            for (int s = -1; s <= 1; s += 2)
            {
                RBox(b, r, s * (deskW * 0.5f - 0.45f), deskZ + 1.25f, 0f, 0.9f, 1.08f, 1.6f, dark);
                RBox(b, r, s * (deskW * 0.5f - 0.45f), deskZ + 1.25f, 1.08f, 1.0f, 0.05f, 1.7f, panel, false);
                // terminal: dark back towards the doors, the lit screen towards the clerk
                RBox(b, r, s * 1.4f, deskZ + 0.12f, 1.14f, 0.7f, 0.42f, 0.05f, dark, false);
                RBox(b, r, s * 1.4f, deskZ + 0.15f, 1.18f, 0.64f, 0.34f, 0.01f, Gl(HscCyan, 1.4f), false);
            }

            // The back wall: big "HSC" letters, two elevators (staff only), the security gate either side.
            float letterH = Mathf.Min(2.4f, H * 0.3f);
            HscLetters(b, cyan, r.P(0f, D - 0.14f, H - letterH * 0.5f - 0.9f), r.n, r.right, letterH, 0.14f);
            for (int s = -1; s <= 1; s += 2)
            {
                float ex = s * Mathf.Min(W * 0.5f - 2.4f, deskW * 0.5f + 4f);
                RBox(b, r, ex, D - 0.12f, 0f, 1.9f, 2.8f, 0.08f, steel, false);
                RBox(b, r, ex, D - 0.15f, 0f, 0.02f, 2.8f, 0.04f, dark, false);
                RBox(b, r, ex, D - 0.13f, 2.8f, 2.3f, 0.12f, 0.1f, cyan, false);
                for (int k = -1; k <= 1; k += 2) RBox(b, r, ex + k * 1.05f, D - 0.13f, 0f, 0.12f, 2.8f, 0.1f, dark, false);
                RBox(b, r, ex + s * 1.5f, D - 0.13f, 1.3f, 0.18f, 0.3f, 0.05f, Gl(new Color(1f, 0.25f, 0.2f), 4f), false);
                // turnstile row in front of the elevators
                for (int k = 0; k < 3; k++)
                    RBox(b, r, ex - 1.2f + k * 1.2f, D - 2.6f, 0f, 0.2f, 1.0f, 1.0f, steel);
                RBox(b, r, ex, D - 2.6f, 1.0f, 2.6f, 0.03f, 0.04f, cyan, false);
            }

            // Columns down both sides, benches between them.
            for (int s = -1; s <= 1; s += 2)
            {
                foreach (float cz in new[] { D * 0.24f, D * 0.7f })
                {
                    RBox(b, r, s * W * 0.32f, cz, 0f, 0.9f, H, 0.9f, panel);
                    RBox(b, r, s * W * 0.32f, cz - 0.46f, 0f, 0.1f, H, 0.02f, cyan, false);
                }
                RBox(b, r, s * W * 0.32f, D * 0.47f, 0f, 0.7f, 0.42f, 3.6f, dark);
                RBox(b, r, s * W * 0.32f, D * 0.47f, 0.42f, 0.6f, 0.06f, 3.4f, Fabric(3));
                // planters by the doors
                RBox(b, r, s * (W * 0.5f - 1.1f), 1.2f, 0f, 1.2f, 0.9f, 1.2f, dark);
                RBox(b, r, s * (W * 0.5f - 1.1f), 1.2f, 0.9f, 1.0f, 0.05f, 1.0f, Mt(new Color(0.08f, 0.25f, 0.1f), 0f, 0.2f), false);
            }

            // Ceiling: long light coves and a cyan ring over the desk.
            for (int k = 0; k < 4; k++)
                RBox(b, r, 0f, D * (k + 0.5f) / 4f, H - 0.06f, W - 2.4f, 0.04f, 0.35f, white, false);
            RBox(b, r, 0f, deskZ - 0.2f, H - 0.1f, deskW + 1.6f, 0.05f, 0.12f, cyan, false);
            RBox(b, r, 0f, deskZ + 2.2f, H - 0.1f, deskW + 1.6f, 0.05f, 0.12f, cyan, false);

            RLight(r, 0f, D * 0.3f, H - 0.6f, new Color(0.85f, 0.92f, 1f), 2.4f, Mathf.Max(W, D) * 0.7f);
            RLight(r, 0f, deskZ + 0.4f, 3.4f, HscCyan, 1.6f, 8f);
            for (int s = -1; s <= 1; s += 2) RLight(r, s * W * 0.3f, D * 0.55f, H - 0.8f, new Color(0.9f, 0.95f, 1f), 1.4f, 11f);

            // Outside: a canopy over the doors with a lit edge.
            var door = r.faceCenter + r.right * r.doorX + Vector3.up * r.y0;
            float cw = r.doorW + 5f;
            b.AddBox(door + r.n * 1.7f + Vector3.up * (r.doorH + 0.65f), AxisSize(r.right, r.n, cw, 0.3f, 3.4f), DarkMetal, 0f);
            b.AddBox(door + r.n * 3.42f + Vector3.up * (r.doorH + 0.65f), AxisSize(r.right, r.n, cw, 0.1f, 0.06f), cyan, 0f);
            b.AddBox(door + r.n * 1.7f + Vector3.up * (r.doorH + 0.49f), AxisSize(r.right, r.n, cw - 0.4f, 0.02f, 3.0f), white, 0f);
            AddPointLight(door + r.n * 1.6f + Vector3.up * r.doorH, new Color(0.8f, 0.95f, 1f), 4f, 10f, "HSC Canopy Light", 10f);

            r.spots.Add(("clerk", r.P(0f, deskZ + 1.15f, 0f), FacingDoor(r)));
            r.spots.Add(("backwall", r.P(0f, D - 0.12f, 0f), FacingDoor(r)));
            r.spots.Add(("board", r.P(W * 0.5f - 0.12f, D * 0.47f, 0f), Quaternion.LookRotation(-r.right, Vector3.up)));
        }

        /// <summary>The runtime side: the clerk, screens, map marker (<see cref="Districts.HscHeadquarters"/>).</summary>
        void FinishHsc(GameObject tower, Room r, Vector2 c, float top)
        {
            Vector3 Spot(string what)
            {
                foreach (var s in r.spots) if (s.what == what) return s.pos;
                return r.P(0f, r.D * 0.5f, 0f);
            }
            var door = r.faceCenter + r.right * r.doorX + Vector3.up * r.y0;
            Districts.HscHeadquarters.Furnish(tower.transform, new Vector3(c.x, Curb, c.y), top, door, r.n, r.right,
                r.W, r.D, r.yC - r.y0, Spot("clerk"), Spot("backwall"), Spot("board"));
        }

        /// <summary>
        /// "HSC" in lit box letters, centred on <paramref name="center"/>, on a wall facing <paramref name="n"/>
        /// (<paramref name="right"/> = the reader's right). Letters stand <paramref name="depth"/> off the wall.
        /// </summary>
        static void HscLetters(CityMeshBuilder b, Material m, Vector3 center, Vector3 n, Vector3 right, float height, float depth)
        {
            float lw = height * 0.68f, gap = height * 0.24f;
            float st = lw * 0.24f;                   // stroke width
            float sh = st / height;                  // stroke height, as a fraction of the letter height
            float sw = st / lw;
            float total = lw * 3f + gap * 2f;
            // Segments per letter in unit space: (x0, y0, x1, y1).
            var letters = new[]
            {
                new[] { new Vector4(0f, 0f, sw, 1f), new Vector4(1f - sw, 0f, 1f, 1f), new Vector4(sw, 0.5f - sh * 0.5f, 1f - sw, 0.5f + sh * 0.5f) },
                new[]
                {
                    new Vector4(0f, 1f - sh, 1f, 1f), new Vector4(0f, 0.5f, sw, 1f - sh), new Vector4(0f, 0.5f - sh * 0.5f, 1f, 0.5f + sh * 0.5f),
                    new Vector4(1f - sw, sh, 1f, 0.5f), new Vector4(0f, 0f, 1f, sh),
                },
                new[] { new Vector4(0f, 1f - sh, 1f, 1f), new Vector4(0f, sh, sw, 1f - sh), new Vector4(0f, 0f, 1f, sh) },
            };
            var origin = center - right * (total * 0.5f) - Vector3.up * (height * 0.5f) + n * (depth * 0.5f);
            for (int i = 0; i < letters.Length; i++)
            {
                float lx = i * (lw + gap);
                foreach (var s in letters[i])
                {
                    float x0 = lx + s.x * lw, x1 = lx + s.z * lw, y0 = s.y * height, y1 = s.w * height;
                    var p = origin + right * ((x0 + x1) * 0.5f) + Vector3.up * ((y0 + y1) * 0.5f);
                    b.AddBox(p, AxisSize(right, n, x1 - x0, y1 - y0, depth), m, 0f);
                }
            }
        }

        /// <summary>The crown section that makes the HSC tower the tallest in the city, lettered on all four sides.</summary>
        Tier HscCrown(CityMeshBuilder b, List<Tier> tiers, Vector2 c, float baseY, float H, Material facade, Vector2 uvOff, Material neon)
        {
            var last = tiers[tiers.Count - 1];
            b.AddBox(new Vector3(c.x, last.y1 + 0.6f, c.y), new Vector3(last.size.x - 1.2f, 1.0f, last.size.y - 1.2f), _lib.lampCool);
            b.AddBox(new Vector3(c.x, last.y1 + 2.4f, c.y), new Vector3(last.size.x + 0.6f, 2.6f, last.size.y + 0.6f), DarkMetal);
            float extH = Mathf.Max(40f, (H) * 0.35f);
            var size = Vector2.Max(new Vector2(SnapDown(last.size.x * 0.86f), SnapDown(last.size.y * 0.86f)), new Vector2(10.5f, 10.5f));
            var ext = new Tier { c = c, size = size, y0 = last.y1 + 3.7f, y1 = last.y1 + 3.7f + extH };
            tiers.Add(ext);
            AddTier(b, ext, facade, uvOff, baseY, false);
            if (Realistic) GlassFins(b, ext, ext.y0);
            else CornerStrips(b, ext, neon);

            // Lit band and the letters on every face, near the top.
            var cyan = Gl(HscCyan, 6f);
            NeonBand(b, ext, ext.y1 - 0.6f, cyan);
            NeonBand(b, ext, ext.y0 + 0.6f, cyan);
            for (int d = 0; d < 4; d++)
            {
                Face(ext, d, out var fc, out var n, out var right, out var w);
                // Letters about three-quarters of the face wide, so they never reach round the corners.
                float h = Mathf.Min(w * 0.3f, extH * 0.3f, 16f);
                var at = fc + Vector3.up * (ext.y1 - h * 0.5f - 4f);
                // dark plate behind the letters so they read in daylight too
                b.AddBox(at + n * 0.1f, AxisSize(right, n, Mathf.Min(h * 2.75f, w - 1f), h * 1.3f, 0.2f), DarkMetal, 0f);
                HscLetters(b, cyan, at + n * 0.2f, n, right, h, 0.5f);
                AddPointLight(at + n * 6f, HscCyan, 10f, h * 3f, "HSC Crown Light", 10f);
            }
            return ext;
        }

        /// <summary>Where the player's apartment block is, for the HSC doors to face (x, z).</summary>
        Vector2 HscLookToward() => _spawnBlock.x >= 0
            ? new Vector2((RoadX(_spawnBlock.x) + RoadX(_spawnBlock.x + 1)) * 0.5f, (RoadZ(_spawnBlock.y) + RoadZ(_spawnBlock.y + 1)) * 0.5f)
            : Vector2.zero;
    }
}
