using System.Collections.Generic;
using Districts;
using UnityEngine;

namespace CyberpunkCity
{
    public partial class CyberpunkCityGenerator
    {
        // =====================================================================================
        //  Architecture (the Realistic look)
        //  The details that make a box with a window texture read as a real building, all lined up with the
        //  facade's 3.5 m window grid: a granite plinth, corner piers, a band over the shop floor, sill lines,
        //  a cornice and a stone parapet with coping; fins on glass towers; fire escapes, balconies and window
        //  AC units on older and residential blocks; stair bulkheads and water towers on the roofs.
        //  Uses its own random numbers per building (the city layout is unchanged).
        // =====================================================================================

        System.Random _arng;
        float AR() => (float)_arng.NextDouble();
        float AR(float a, float b) => a + (b - a) * (float)_arng.NextDouble();

        Material _graniteMat, _ironMat, _tankWood;

        Material GraniteMat => _graniteMat != null ? _graniteMat
            : (_graniteMat = Props != null && Props.concreteDark != null ? Props.concreteDark : DistrictMaterials.Lit(new Color(0.17f, 0.17f, 0.18f), 0f, 0.5f));
        Material IronMat => _ironMat != null ? _ironMat : (_ironMat = DistrictMaterials.Lit(new Color(0.11f, 0.11f, 0.12f), 0.7f, 0.35f));
        Material TankWood => _tankWood != null ? _tankWood
            : (_tankWood = ResidentialMaterials.Get(ResidentialMaterials.Kind.FenceBoards, new Color(0.46f, 0.36f, 0.27f), 0.1f));

        /// <summary>0 punched windows, 1 ribbon windows, 2 slit windows, 3 curtain wall (see the facade textures).</summary>
        int FacadeStyle(Material facade) => Mathf.Max(0, System.Array.IndexOf(_lib.facades, facade)) / 2;

        void Architecture(CityMeshBuilder b, List<Tier> tiers, Material facade, float baseY, bool detailed, bool[] street, Room room, float height)
        {
            if (!Realistic || _houseStyle) return;
            var c0 = tiers[0].c;
            _arng = new System.Random(seed * 977 + Mathf.RoundToInt(c0.x * 7.3f) * 7919 + Mathf.RoundToInt(c0.y * 3.1f) * 104729);
            int style = FacadeStyle(facade);
            bool glass = style == 1 || style == 3;
            var zone = ZoneOfBlock(_currentBlock.x, _currentBlock.y);
            var stone = ConcreteMat;
            var pierMat = glass ? DarkMetal : stone;

            for (int k = 0; k < tiers.Count; k++)
            {
                var t = tiers[k];
                if (t.round) continue;
                float h = t.y1 - t.y0;

                // Corner piers (0.45 m each way, clear of the first window column).
                float pierY0 = t.y0;
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        var corner = new Vector3(t.c.x + sx * t.size.x * 0.5f, 0f, t.c.y + sz * t.size.y * 0.5f);
                        var cc = corner + new Vector3(-sx * 0.175f, (pierY0 + t.y1) * 0.5f, -sz * 0.175f);
                        b.AddBox(cc, new Vector3(0.55f, t.y1 - pierY0, 0.55f), pierMat);
                    }

                // Cornice: a deep moulding just under the roof line, a thin band under it.
                if (glass)
                    Ring(b, t, t.y1 - 0.35f, t.y1, 0.18f, DarkMetal);
                else
                {
                    Ring(b, t, t.y1 - 0.55f, t.y1, 0.38f, stone);
                    Ring(b, t, t.y1 - 0.8f, t.y1 - 0.55f, 0.16f, stone);
                }

                // Fins on glass facades: one on every window-cell line.
                if (glass) GlassFins(b, t, k == 0 ? Mathf.Min(t.y1 - 1f, baseY + 7f) : t.y0);
                else if (detailed && h < 64f)
                {
                    // Sill lines under every row of windows (above the shop floor), on the street faces.
                    float sill = style == 2 ? 0.35f : 0.58f;
                    int f0 = k == 0 ? 2 : Mathf.CeilToInt((t.y0 - baseY) / Cell);
                    for (int d = 0; d < 4; d++)
                    {
                        if (k == 0 && !street[d]) continue;
                        Face(t, d, out var fc, out var n, out var right, out var w);
                        for (int f = f0; ; f++)
                        {
                            float y = baseY + f * Cell + sill - 0.05f;
                            if (y > t.y1 - 1.2f) break;
                            if (y < t.y0 + 0.2f) continue;
                            b.AddBox(fc + n * 0.035f + Vector3.up * y, AxisSize(right, n, w - 0.9f, 0.09f, 0.07f), stone, 0f);
                        }
                    }
                }

                if (k != 0) continue;

                // Granite plinth along the street (not across a doorway).
                for (int d = 0; d < 4; d++)
                {
                    if (!street[d] || (room != null && d == room.dir)) continue;
                    Face(t, d, out var fc, out var n, out var right, out var w);
                    b.AddBox(fc + n * 0.04f + Vector3.up * (t.y0 + 0.15f), AxisSize(right, n, w - 0.9f, 0.3f, 0.08f), GraniteMat, 0f);
                }
                // A band over the shop floor.
                if (h > 10.5f)
                    Ring(b, t, baseY + 7.0f, baseY + 7.32f, glass ? 0.1f : 0.14f, glass ? DarkMetal : stone);

                if (!detailed) continue;
                bool older = !glass && (zone == ZoneId.Slums || zone == ZoneId.Downtown || zone == ZoneId.Subs);
                if (older && h > 13f && h < 48f && AR() < 0.5f) FireEscape(b, t, baseY, street, room);
                if (!glass && (zone == ZoneId.Rich || zone == ZoneId.Downtown) && h > 13f && h < 75f && AR() < 0.35f) Balconies(b, t, baseY, street, room);
                if (older && style == 0 && AR() < 0.45f) WindowUnits(b, t, baseY, street);
            }

            // On the roof: a stair bulkhead, sometimes a water tower.
            var top = tiers[tiers.Count - 1];
            if (!top.round && top.size.x >= 10f && top.size.y >= 10f && height > 12f)
            {
                var corner = new Vector3(top.c.x + (AR() < 0.5f ? -1f : 1f) * (top.size.x * 0.5f - 3.2f), top.y1, top.c.y + (AR() < 0.5f ? -1f : 1f) * (top.size.y * 0.5f - 3f));
                b.AddBox(corner + Vector3.up * 1.45f, new Vector3(3.6f, 2.9f, 3.0f), 0f, stone, DarkMetal, null, new Vector2(2f, 2f), Vector2.zero);
                b.AddBox(corner + Vector3.up * 2.95f, new Vector3(3.9f, 0.12f, 3.3f), DarkMetal);
                _solid.AddBox(corner + Vector3.up * 1.45f, new Vector3(3.6f, 2.9f, 3.0f));
                if (!glass && height > 16f && height < 70f && AR() < 0.4f)
                {
                    var wt = new Vector3(top.c.x + AR(-1f, 1f) * (top.size.x * 0.5f - 4f), top.y1, top.c.y + AR(-1f, 1f) * (top.size.y * 0.5f - 4f));
                    if (Vector3.Distance(new Vector3(wt.x, 0f, wt.z), new Vector3(corner.x, 0f, corner.z)) > 5f) WaterTower(b, wt);
                }
            }
        }

        /// <summary>Vertical mullion fins on every window-cell line of a glass tier, from <paramref name="fy0"/> up.</summary>
        void GlassFins(CityMeshBuilder b, Tier t, float fy0)
        {
            float fy1 = t.y1 - 0.35f;
            if (fy1 - fy0 < 1f) return;
            for (int d = 0; d < 4; d++)
            {
                Face(t, d, out var fc, out var n, out var right, out var w);
                int cells = Mathf.RoundToInt(w / Cell);
                for (int i = 1; i < cells; i++)
                {
                    float s = -w * 0.5f + i * Cell;
                    b.AddBox(fc + right * s + n * 0.11f + Vector3.up * ((fy0 + fy1) * 0.5f), AxisSize(right, n, 0.1f, fy1 - fy0, 0.22f), DarkMetal, 0f);
                }
            }
        }

        /// <summary>Four boxes round a tier from <paramref name="y0"/> to <paramref name="y1"/>, sticking out <paramref name="depth"/>.</summary>
        void Ring(CityMeshBuilder b, Tier t, float y0, float y1, float depth, Material m)
        {
            float h = y1 - y0, y = (y0 + y1) * 0.5f;
            float hx = t.size.x * 0.5f, hz = t.size.y * 0.5f;
            b.AddBox(new Vector3(t.c.x, y, t.c.y - hz - depth * 0.5f), new Vector3(t.size.x + depth * 2f, h, depth), m);
            b.AddBox(new Vector3(t.c.x, y, t.c.y + hz + depth * 0.5f), new Vector3(t.size.x + depth * 2f, h, depth), m);
            b.AddBox(new Vector3(t.c.x - hx - depth * 0.5f, y, t.c.y), new Vector3(depth, h, t.size.y), m);
            b.AddBox(new Vector3(t.c.x + hx + depth * 0.5f, y, t.c.y), new Vector3(depth, h, t.size.y), m);
        }

        /// <summary>A steel fire escape: landings at every floor from the second up, stairs zig-zagging between them, a drop ladder.</summary>
        void FireEscape(CityMeshBuilder b, Tier t, float baseY, bool[] street, Room room)
        {
            // A street face that isn't the shop entrance; prefer the narrower one.
            int dir = -1;
            for (int d = 0; d < 4; d++)
                if (street[d] && (room == null || d != room.dir) && (dir < 0 || AR() < 0.4f)) dir = d;
            if (dir < 0) return;
            Face(t, dir, out var fc, out var n, out var right, out var w);
            int cells = Mathf.RoundToInt(w / Cell);
            if (cells < 3) return;
            int col = AR() < 0.5f ? 1 : cells - 3;                 // spans two cells, next to a corner
            float s0 = -w * 0.5f + col * Cell + 0.25f, s1 = s0 + 2f * Cell - 0.5f;
            float sm = (s0 + s1) * 0.5f, len = s1 - s0;
            const float D = 1.25f;
            var steel = IronMat;
            int top = Mathf.FloorToInt((t.y1 - 1.5f - baseY) / Cell);
            int flip = 0;
            for (int f = 2; f <= top; f++)
            {
                float y = baseY + f * Cell + 0.02f;
                var lc = fc + right * sm + n * (D * 0.5f) + Vector3.up * y;
                b.AddBox(lc, AxisSize(right, n, len, 0.06f, D), steel, 0f);                                     // grating
                b.AddBox(lc + n * (D * 0.5f) + Vector3.up * 0.98f, AxisSize(right, n, len, 0.05f, 0.05f), steel, 0f);   // top rail
                b.AddBox(lc + n * (D * 0.5f) + Vector3.up * 0.5f, AxisSize(right, n, len, 0.03f, 0.03f), steel, 0f);    // mid rail
                for (int e = -1; e <= 1; e += 2)
                    b.AddBox(fc + right * (sm + e * len * 0.5f) + n * (D * 0.5f) + Vector3.up * (y + 0.5f), AxisSize(right, n, 0.04f, 1.0f, D), steel, 0f);
                for (int p = 0; p <= 4; p++)
                    b.AddBox(fc + right * (s0 + len * p / 4f) + n * D + Vector3.up * (y + 0.5f), new Vector3(0.04f, 1.0f, 0.04f), steel);
                // Brackets under the landing.
                for (int e = -1; e <= 1; e += 2)
                    OrientedBox(b, fc + right * (sm + e * len * 0.4f) + n * (D * 0.45f) + Vector3.up * (y - 0.45f), right, (n + Vector3.up).normalized, new Vector3(0.05f, 0.05f, 1.25f), steel);
                // Stairs up to the next landing.
                if (f < top)
                {
                    float a = flip == 0 ? s0 + 0.3f : s1 - 0.3f, z = flip == 0 ? a + Cell : a - Cell;
                    var lo = fc + right * a + n * (D * 0.62f) + Vector3.up * y;
                    var hi = fc + right * z + n * (D * 0.62f) + Vector3.up * (y + Cell);
                    var along = (hi - lo).normalized;
                    OrientedBox(b, (lo + hi) * 0.5f, along, Vector3.Cross(along, n).normalized * (Vector3.Dot(Vector3.Cross(along, n), Vector3.up) < 0f ? -1f : 1f), new Vector3(Vector3.Distance(lo, hi), 0.06f, 0.7f), steel);
                    OrientedBox(b, (lo + hi) * 0.5f + n * 0.35f + Vector3.up * 0.9f, along, Vector3.up, new Vector3(Vector3.Distance(lo, hi), 0.04f, 0.04f), steel);
                    flip ^= 1;
                }
            }
            // Drop ladder below the first landing.
            if (top >= 2)
            {
                float y = baseY + 2 * Cell;
                var foot = fc + right * (s0 + 0.5f) + n * (D - 0.3f);
                for (int e = -1; e <= 1; e += 2)
                    b.AddBox(foot + right * (e * 0.22f) + Vector3.up * (y - 1.4f), new Vector3(0.04f, 2.8f, 0.04f), steel);
                for (int r = 0; r < 9; r++)
                    b.AddBox(foot + Vector3.up * (y - 2.7f + r * 0.3f), AxisSize(right, n, 0.44f, 0.03f, 0.03f), steel, 0f);
            }
        }

        /// <summary>Stacks of balconies (slab and railing) on one or two window columns of a street face.</summary>
        void Balconies(CityMeshBuilder b, Tier t, float baseY, bool[] street, Room room)
        {
            int dir = -1;
            for (int d = 0; d < 4; d++)
                if (street[d] && (room == null || d != room.dir) && (dir < 0 || AR() < 0.5f)) dir = d;
            if (dir < 0) return;
            Face(t, dir, out var fc, out var n, out var right, out var w);
            int cells = Mathf.RoundToInt(w / Cell);
            if (cells < 3) return;
            var slab = ConcreteMat;
            bool glassRail = AR() < 0.5f;
            var rail = glassRail ? _lib.darkGlass : IronMat;
            int cols = cells >= 6 && AR() < 0.6f ? 2 : 1;
            for (int c = 0; c < cols; c++)
            {
                int col = cols == 1 ? cells / 2 : (c == 0 ? 1 : cells - 2);
                float s = -w * 0.5f + (col + 0.5f) * Cell;
                int top = Mathf.FloorToInt((t.y1 - 2f - baseY) / Cell);
                for (int f = 2; f <= top; f++)
                {
                    float y = baseY + f * Cell;
                    var bc = fc + right * s + n * 0.65f + Vector3.up * (y - 0.07f);
                    b.AddBox(bc, AxisSize(right, n, Cell - 0.3f, 0.16f, 1.3f), slab, 0f);
                    if (glassRail)
                    {
                        b.AddBox(bc + n * 0.62f + Vector3.up * 0.55f, AxisSize(right, n, Cell - 0.32f, 0.95f, 0.03f), rail, 0f);
                        for (int e = -1; e <= 1; e += 2)
                            b.AddBox(bc + right * (e * (Cell * 0.5f - 0.17f)) + n * 0.02f + Vector3.up * 0.55f, AxisSize(right, n, 0.03f, 0.95f, 1.22f), rail, 0f);
                        b.AddBox(bc + n * 0.62f + Vector3.up * 1.04f, AxisSize(right, n, Cell - 0.3f, 0.04f, 0.06f), IronMat, 0f);
                    }
                    else
                    {
                        b.AddBox(bc + n * 0.62f + Vector3.up * 1.02f, AxisSize(right, n, Cell - 0.3f, 0.05f, 0.05f), rail, 0f);
                        for (int p = 0; p <= 8; p++)
                            b.AddBox(bc + right * (-(Cell - 0.4f) * 0.5f + (Cell - 0.4f) * p / 8f) + n * 0.62f + Vector3.up * 0.55f, new Vector3(0.03f, 0.95f, 0.03f), rail);
                    }
                }
            }
        }

        /// <summary>Window air conditioners hanging under some windows of an older block.</summary>
        void WindowUnits(CityMeshBuilder b, Tier t, float baseY, bool[] street)
        {
            var body = DistrictMaterials.Lit(new Color(0.72f, 0.72f, 0.68f), 0.2f, 0.3f);
            var grille = DistrictMaterials.Lit(new Color(0.2f, 0.2f, 0.2f), 0.4f, 0.3f);
            for (int d = 0; d < 4; d++)
            {
                if (!street[d]) continue;
                Face(t, d, out var fc, out var n, out var right, out var w);
                int cells = Mathf.RoundToInt(w / Cell);
                int top = Mathf.Min(12, Mathf.FloorToInt((t.y1 - 1.5f - baseY) / Cell));
                for (int f = 2; f <= top; f++)
                    for (int i = 0; i < cells; i++)
                    {
                        if (AR() > 0.18f) continue;
                        float s = -w * 0.5f + (i + 0.5f) * Cell + AR(-0.4f, 0.4f);
                        var at = fc + right * s + n * 0.24f + Vector3.up * (baseY + f * Cell + 0.58f + 0.22f);
                        b.AddBox(at, AxisSize(right, n, 0.68f, 0.42f, 0.48f), body, 0f);
                        b.AddBox(at + n * 0.245f, AxisSize(right, n, 0.56f, 0.3f, 0.01f), grille, 0f);
                    }
            }
        }

        /// <summary>A wooden water tank on a steel stand with a conical roof (pre-war rooftops).</summary>
        void WaterTower(CityMeshBuilder b, Vector3 at)
        {
            float legH = AR(2.6f, 3.6f), r = AR(1.5f, 2.0f), th = AR(3.2f, 4.2f);
            var steel = IronMat;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    var leg = at + new Vector3(sx * r * 0.62f, legH * 0.5f, sz * r * 0.62f);
                    b.AddBox(leg, new Vector3(0.18f, legH, 0.18f), steel);
                    _solid.AddBox(leg, new Vector3(0.2f, legH, 0.2f));
                }
            b.AddBox(at + Vector3.up * (legH - 0.1f), new Vector3(r * 1.9f, 0.2f, r * 1.9f), steel);
            b.AddPrism(at + Vector3.up * legH, r, th, 16, TankWood, TankWood, new Vector2(ResidentialMaterials.Tile(ResidentialMaterials.Kind.FenceBoards), ResidentialMaterials.Tile(ResidentialMaterials.Kind.FenceBoards)), Vector2.zero);
            _solid.AddPrism(at + Vector3.up * legH, r, th, 10);
            for (int hoop = 0; hoop < 4; hoop++)
                b.AddPrism(at + Vector3.up * (legH + 0.4f + hoop * (th - 0.8f) / 3f), r + 0.03f, 0.06f, 16, steel, null, Vector2.one, Vector2.zero);
            // Conical roof: stacked rings shrinking to a finial.
            float y = legH + th;
            for (int i = 0; i < 5; i++)
            {
                float rr = Mathf.Lerp(r + 0.12f, 0.15f, i / 4f);
                b.AddPrism(at + Vector3.up * (y + i * 0.22f), rr, 0.22f, 16, DarkMetal, DarkMetal, Vector2.one, Vector2.zero);
            }
            b.AddBox(at + Vector3.up * (y + 1.25f), new Vector3(0.08f, 0.4f, 0.08f), steel);
        }

        /// <summary>A box along any three axes (<paramref name="ax"/> × <paramref name="ay"/>; the third is their cross product).</summary>
        static void OrientedBox(CityMeshBuilder b, Vector3 c, Vector3 ax, Vector3 ay, Vector3 size, Material m)
        {
            ax = ax.normalized;
            ay = (ay - Vector3.Dot(ay, ax) * ax).normalized;
            var az = Vector3.Cross(ax, ay);
            var h = size * 0.5f;
            void F(Vector3 nrm, float hn, Vector3 u, float hu, Vector3 v, float hv)
            {
                var fc = c + nrm * hn;
                var p0 = fc - u * hu - v * hv; var p1 = fc + u * hu - v * hv;
                var p2 = fc + u * hu + v * hv; var p3 = fc - u * hu + v * hv;
                float uu = hu, vv = hv;
                b.AddQuad(m, p0, p1, p2, p3, Vector2.zero, new Vector2(uu, 0f), new Vector2(uu, vv), new Vector2(0f, vv));
            }
            // Each face: Cross(v, u) = its normal.
            F(ax, h.x, az, h.z, ay, h.y);
            F(-ax, h.x, -az, h.z, ay, h.y);
            F(ay, h.y, ax, h.x, az, h.z);
            F(-ay, h.y, -ax, h.x, az, h.z);
            F(az, h.z, ay, h.y, ax, h.x);
            F(-az, h.z, -ay, h.y, ax, h.x);
        }
    }
}
