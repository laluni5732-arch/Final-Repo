using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity
{
    public partial class CyberpunkCityGenerator
    {
        const float Cell = 3.5f;                                          // window cell size in metres
        const float FacadeTile = CityTextures.FacadeCells * Cell;         // metres per facade texture tile

        struct Tier
        {
            public Vector2 c;       // centre (x,z)
            public Vector2 size;    // footprint (x,z); for round tiers = diameter
            public float y0, y1;
            public bool round;
            public int sides;
            public float Radius => Mathf.Min(size.x, size.y) * 0.5f;
        }

        // Face directions: 0 = -Z (south), 1 = +X (east), 2 = +Z (north), 3 = -X (west)
        static readonly Vector3[] Normals = { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };

        static float YRot(Vector3 n) => Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg;

        static void Face(Tier t, int dir, out Vector3 center, out Vector3 normal, out Vector3 right, out float width)
        {
            normal = Normals[dir];
            right = Vector3.Cross(normal, Vector3.up);
            float ex = dir % 2 == 0 ? t.size.y * 0.5f : t.size.x * 0.5f;
            width = dir % 2 == 0 ? t.size.x : t.size.y;
            center = new Vector3(t.c.x, 0, t.c.y) + normal * ex;
        }

        // =====================================================================================
        //  Standard buildings
        // =====================================================================================

        void BuildBuilding(Rect lot, Rect blockLots, float height, bool detailed)
        {
            bool[] street =
            {
                lot.yMin <= blockLots.yMin + 0.5f, lot.xMax >= blockLots.xMax - 0.5f,
                lot.yMax >= blockLots.yMax - 0.5f, lot.xMin <= blockLots.xMin + 0.5f
            };
            float iS = street[0] ? 0.2f : Rand(0.6f, 2.2f), iE = street[1] ? 0.2f : Rand(0.6f, 2.2f);
            float iN = street[2] ? 0.2f : Rand(0.6f, 2.2f), iW = street[3] ? 0.2f : Rand(0.6f, 2.2f);
            var fp = Rect.MinMaxRect(lot.xMin + iW, lot.yMin + iS, lot.xMax - iE, lot.yMax - iN);
            fp = SnapFootprint(fp, street);
            if (fp.width < 7f || fp.height < 7f) return;
            _lastFootprint = fp;

            // Slender lots shouldn't become needles.
            float minSide = Mathf.Min(fp.width, fp.height);
            height = Mathf.Min(height, minSide * 9f);

            var b = new CityMeshBuilder();
            var tiers = new List<Tier>();
            var facade = Pick(_lib.facades);
            if (_houseStyle) facade = _lib.facades[0];   // punched windows: the most house-like facade
            var uvOff = new Vector2(RandInt(0, 8) / 8f, RandInt(0, 8) / 8f);
            float baseY = Curb, top = baseY + height;

            if (detailed && height > 80f && minSide > 18f && Chance(0.3f))
            {
                // Round tower on a podium
                float podium = Rand(9f, 16f);
                tiers.Add(new Tier { c = fp.center, size = fp.size, y0 = baseY, y1 = baseY + podium });
                float dia = minSide * Rand(0.72f, 0.9f);
                tiers.Add(new Tier { c = fp.center, size = new Vector2(dia, dia), y0 = baseY + podium, y1 = top, round = true, sides = Pick(new[] { 6, 8, 8, 12, 16 }) });
            }
            else if (height > 40f && Chance(detailed ? 0.6f : 0.45f))
            {
                // Setback tower
                int n = height > 120f ? RandInt(3, 5) : RandInt(2, 4);
                var size = fp.size;
                var c = fp.center;
                float y = baseY;
                float firstShare = Rand(0.3f, 0.55f);
                for (int k = 0; k < n; k++)
                {
                    float h = k == 0 ? height * firstShare : (top - y) / (n - k);
                    if (k == n - 1) h = top - y;
                    tiers.Add(new Tier { c = c, size = size, y0 = y, y1 = y + h });
                    y += h;
                    var shrink = new Vector2(SnapDown(size.x * Rand(0.72f, 0.88f)), SnapDown(size.y * Rand(0.72f, 0.88f)));
                    shrink = Vector2.Max(shrink, new Vector2(7f, 7f));
                    // Offset the next tier a little for asymmetric silhouettes.
                    var slack = (size - shrink) * 0.5f;
                    c += new Vector2(Rand(-slack.x, slack.x), Rand(-slack.y, slack.y)) * 0.6f;
                    size = shrink;
                }
            }
            else
            {
                tiers.Add(new Tier { c = fp.center, size = fp.size, y0 = baseY, y1 = top });
            }

            // Some downtown buildings get an enterable ground floor (uses its own RNG; the rest of the city is unchanged).
            Room room = detailed ? PlanRoom(tiers[0], street) : null;

            // ---- geometry ----
            float trimChance = (detailed ? neonTrimChance : neonTrimChance * 0.6f) * (Realistic ? 0.25f : 1f);
            Material trim = Chance(trimChance) ? Pick(_lib.neon) : null;
            if (_zoneTrim != null) trim = Chance(_zoneTrimChance) ? _zoneTrim : trim != null && Chance(0.5f) ? trim : null;   // district colours
            bool cornerStrips = trim != null && Chance(0.5f);
            if (trim != null && Chance(0.15f)) trim = Pick(_lib.neonFlicker);
            if (_houseStyle) { trim = null; cornerStrips = false; }
            if (Realistic && trim != null)
            {
                // Real buildings rarely wear neon outlines: keep a few (decided by position, not the city's
                // random numbers), only along the roof line, never up the corners.
                float keep = trim == _zoneTrim ? 0.2f : 0.3f;
                if (Hash01(new Vector2Int(Mathf.RoundToInt(fp.center.x * 3f), Mathf.RoundToInt(fp.center.y * 3f))) > keep) trim = null;
                cornerStrips = false;
            }
            for (int k = 0; k < tiers.Count; k++)
            {
                var t = tiers[k];
                if (k == 0 && room != null) BuildShell(b, t, facade, uvOff, baseY, room);
                else AddTier(b, t, facade, uvOff, baseY, detailed);
                if (trim != null && (!Realistic || k == tiers.Count - 1))
                {
                    if (Realistic && _lib.ledWarm != null) trim = Hash01(new Vector2Int(Mathf.RoundToInt(fp.center.x), Mathf.RoundToInt(fp.center.y))) < 0.5f ? _lib.ledWarm : _lib.lampCool;
                    if (!t.round) NeonBand(b, t, t.y1 - 0.9f, trim);
                    else b.AddPrism(new Vector3(t.c.x, t.y1 - 1.2f, t.c.y), t.Radius + 0.15f, 0.35f, t.sides, trim, null, Vector2.one, Vector2.zero, StartAngle(t));
                    if (cornerStrips && !t.round) CornerStrips(b, t, trim);
                }
            }

            Architecture(b, tiers, facade, baseY, detailed, street, room, height);
            if (detailed) WallPosters(tiers[0], street, room);

            if (detailed)
            {
                if (!tiers[0].round)
                    for (int d = 0; d < 4; d++)
                        if (street[d] && (room == null || d != room.dir))
                        {
                            Face(tiers[0], d, out var ufc, out var un, out var ur, out var uw);
                            FacadeUnits(ufc, un, ur, uw, tiers[0].y0, tiers[0].y1);
                        }
                // A house gets no shop front or signs (drawn into a scratch builder so the random numbers stay in step).
                Signage(_houseStyle ? new CityMeshBuilder() : b, tiers[0], street, height, room != null ? room.dir : -1);
                if (height > 30f) FacadeBillboards(b, tiers, street);
                if (height > 70f && Chance(0.35f * signDensity) && !tiers[tiers.Count - 1].round) Ticker(b, tiers[tiers.Count - 1]);
            }
            Rooftop(_houseStyle ? new CityMeshBuilder() : b, tiers[tiers.Count - 1], detailed, height, street);
            if (_houseStyle && !tiers[tiers.Count - 1].round) HipRoof(b, tiers[tiers.Count - 1], tiers[tiers.Count - 1].y1 + (detailed ? 0.75f : -0.25f));
            if (room != null) FurnishRoom(b, room);

            var pivot = new Vector3(fp.center.x, baseY, fp.center.y);
            var go = Commit(b, room != null ? $"Building_{_buildingCount++:000} ({room.kind})" : $"Building_{_buildingCount++:000}", _buildings, pivot);
            if (go == null) return;
            if (room != null)
            {
                // The ground floor is hollow: collide with the walls/furniture instead of a solid block.
                var solid = new List<Tier>(tiers);
                var upper = solid[0];
                upper.y0 = room.yC;
                solid[0] = upper;
                // Hotels (CyberpunkCityGenerator.Hotel.cs): the guest floors above the lobby are left open too.
                if (addColliders) { if (room.hotel != null) AddHotelColliders(go, solid, pivot, room); else AddColliders(go, solid, pivot); }
                FinishRoom(go, room, pivot);
            }
            else if (addColliders) AddColliders(go, tiers, pivot);
        }

        static float SnapDown(float v) => Mathf.Max(Cell * 2, Mathf.Floor(v / Cell) * Cell);

        static Rect SnapFootprint(Rect fp, bool[] street)
        {
            float ex = fp.width - SnapDown(fp.width);
            if (ex > 0)
            {
                if (street[3] && !street[1]) fp.xMax -= ex;
                else if (street[1] && !street[3]) fp.xMin += ex;
                else { fp.xMin += ex * 0.5f; fp.xMax -= ex * 0.5f; }
            }
            float ez = fp.height - SnapDown(fp.height);
            if (ez > 0)
            {
                if (street[0] && !street[2]) fp.yMax -= ez;
                else if (street[2] && !street[0]) fp.yMin += ez;
                else { fp.yMin += ez * 0.5f; fp.yMax -= ez * 0.5f; }
            }
            return fp;
        }

        static float StartAngle(Tier t) => t.sides % 4 == 0 ? Mathf.PI / t.sides : 0f;

        void AddTier(CityMeshBuilder b, Tier t, Material facade, Vector2 uvOff, float baseY, bool parapet)
        {
            var uv = new Vector2(uvOff.x, uvOff.y + (t.y0 - baseY) / FacadeTile);
            if (t.round)
            {
                b.AddPrism(new Vector3(t.c.x, t.y0, t.c.y), t.Radius, t.y1 - t.y0, t.sides, facade, _lib.roof,
                    new Vector2(FacadeTile, FacadeTile), uv, StartAngle(t));
                return;
            }
            b.AddBox(new Vector3(t.c.x, (t.y0 + t.y1) * 0.5f, t.c.y), new Vector3(t.size.x, t.y1 - t.y0, t.size.y), 0f,
                facade, RoofMat != null ? null : _lib.roof, null, new Vector2(FacadeTile, FacadeTile), uv);
            if (RoofMat != null)   // gravel roof at real-world scale
                FloorQuad(b, RoofMat, t.c.x - t.size.x * 0.5f, t.c.y - t.size.y * 0.5f, t.c.x + t.size.x * 0.5f, t.c.y + t.size.y * 0.5f, t.y1, 3f);
            if (!parapet) return;
            // Parapet walls around the roof edge
            float ph = 1.0f, pt = 0.35f;
            float y = t.y1 + ph * 0.5f;
            var pm = Realistic ? ConcreteMat : DarkMetal;
            b.AddBox(new Vector3(t.c.x, y, t.c.y - t.size.y * 0.5f + pt * 0.5f), new Vector3(t.size.x, ph, pt), pm);
            b.AddBox(new Vector3(t.c.x, y, t.c.y + t.size.y * 0.5f - pt * 0.5f), new Vector3(t.size.x, ph, pt), pm);
            b.AddBox(new Vector3(t.c.x - t.size.x * 0.5f + pt * 0.5f, y, t.c.y), new Vector3(pt, ph, t.size.y - pt * 2), pm);
            b.AddBox(new Vector3(t.c.x + t.size.x * 0.5f - pt * 0.5f, y, t.c.y), new Vector3(pt, ph, t.size.y - pt * 2), pm);
            if (Realistic)
            {
                // Coping: a cap over the parapet, overhanging both faces a little.
                var cap = t;
                cap.size -= Vector2.one * (pt + 0.06f) * 2f;
                Ring(b, cap, t.y1 + ph, t.y1 + ph + 0.08f, pt + 0.12f, DarkMetal);
            }
        }

        void NeonBand(CityMeshBuilder b, Tier t, float y, Material m)
        {
            float o = 0.12f, th = 0.28f;
            b.AddBox(new Vector3(t.c.x, y, t.c.y - t.size.y * 0.5f - o), new Vector3(t.size.x + 2 * o + th, th, th), m);
            b.AddBox(new Vector3(t.c.x, y, t.c.y + t.size.y * 0.5f + o), new Vector3(t.size.x + 2 * o + th, th, th), m);
            b.AddBox(new Vector3(t.c.x - t.size.x * 0.5f - o, y, t.c.y), new Vector3(th, th, t.size.y + 2 * o), m);
            b.AddBox(new Vector3(t.c.x + t.size.x * 0.5f + o, y, t.c.y), new Vector3(th, th, t.size.y + 2 * o), m);
        }

        void CornerStrips(CityMeshBuilder b, Tier t, Material m)
        {
            float h = t.y1 - t.y0;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    b.AddBox(new Vector3(t.c.x + sx * (t.size.x * 0.5f + 0.05f), (t.y0 + t.y1) * 0.5f, t.c.y + sz * (t.size.y * 0.5f + 0.05f)),
                        new Vector3(0.3f, h, 0.3f), m);
        }

        void AddColliders(GameObject go, List<Tier> tiers, Vector3 pivot)
        {
            foreach (var t in tiers)
            {
                var bc = go.AddComponent<BoxCollider>();
                var size = t.round ? new Vector2(t.Radius * 1.6f, t.Radius * 1.6f) : t.size;
                bc.center = new Vector3(t.c.x - pivot.x, (t.y0 + t.y1) * 0.5f - pivot.y, t.c.y - pivot.z);
                bc.size = new Vector3(size.x, t.y1 - t.y0, size.y);
            }
        }

        // =====================================================================================
        //  Panels, frames and UV helpers
        // =====================================================================================

        /// <summary>A flat quad centred on <paramref name="center"/> facing <paramref name="normal"/> (horizontal).</summary>
        static void AddPanel(CityMeshBuilder b, Material m, Vector3 center, Vector3 normal, float w, float h, Vector2 uvMin, Vector2 uvMax)
        {
            var right = Vector3.Cross(normal, Vector3.up).normalized;
            var up = Vector3.up;
            b.AddQuad(m, center - right * w * 0.5f - up * h * 0.5f, center + right * w * 0.5f - up * h * 0.5f,
                center + right * w * 0.5f + up * h * 0.5f, center - right * w * 0.5f + up * h * 0.5f,
                new Vector2(uvMin.x, uvMin.y), new Vector2(uvMax.x, uvMin.y), new Vector2(uvMax.x, uvMax.y), new Vector2(uvMin.x, uvMax.y));
        }

        /// <summary>Rectangular outline of thin boxes around a panel.</summary>
        static void AddFrame(CityMeshBuilder b, Material m, Vector3 center, Vector3 normal, float w, float h, float t)
        {
            float rot = YRot(normal);
            var right = Vector3.Cross(normal, Vector3.up).normalized;
            b.AddBox(center + Vector3.up * (h * 0.5f), new Vector3(w + t, t, t), m, rot);
            b.AddBox(center - Vector3.up * (h * 0.5f), new Vector3(w + t, t, t), m, rot);
            b.AddBox(center + right * (w * 0.5f), new Vector3(t, h, t), m, rot);
            b.AddBox(center - right * (w * 0.5f), new Vector3(t, h, t), m, rot);
        }

        (Vector2 min, Vector2 max) GlyphRow(int n, System.Random rng = null)
        {
            rng ??= _rng;
            n = Mathf.Clamp(n, 1, CityTextures.GlyphCells);
            const float g = 1f / CityTextures.GlyphCells;
            int gy = rng.Next(0, CityTextures.GlyphCells), gx = rng.Next(0, CityTextures.GlyphCells - n + 1);
            if (WordSigns) return CitySignAtlas.Pick(n, false, gy * 17 + gx);   // same random numbers, a whole word
            return (new Vector2(gx * g, gy * g), new Vector2((gx + n) * g, (gy + 1) * g));
        }

        (Vector2 min, Vector2 max) GlyphColumn(int n, System.Random rng = null)
        {
            rng ??= _rng;
            n = Mathf.Clamp(n, 1, CityTextures.GlyphCells);
            const float g = 1f / CityTextures.GlyphCells;
            int gx = rng.Next(0, CityTextures.GlyphCells), gy = rng.Next(0, CityTextures.GlyphCells - n + 1);
            if (WordSigns) return CitySignAtlas.Pick(n, true, gx * 17 + gy);
            return (new Vector2(gx * g, gy * g), new Vector2((gx + 1) * g, (gy + n) * g));
        }

        (Vector2 min, Vector2 max) AdCell(System.Random rng = null)
        {
            rng ??= _rng;
            const float a = 1f / CityTextures.AdCells, e = 0.003f;
            int ax = rng.Next(0, CityTextures.AdCells), ay = rng.Next(0, CityTextures.AdCells);
            if (WordSigns) ay = 2 + ay % 2;   // HD ads: rows 2-3 hold the square ads (rows 0-1 the wide ones)
            return (new Vector2(ax * a + e, ay * a + e), new Vector2((ax + 1) * a - e, (ay + 1) * a - e));
        }

        /// <summary>HD city: signs and ads read as real words and brands (see <see cref="CitySignAtlas"/>).</summary>
        bool WordSigns => Realistic && _lib != null && _lib.wordSigns;

        /// <summary>A 2:1 ad for a wide panel, chosen by an <see cref="AdCell"/> result (no extra random numbers).</summary>
        (Vector2 min, Vector2 max) WideAd((Vector2 min, Vector2 max) ad)
        {
            if (!WordSigns) return ad;
            int i = (Mathf.FloorToInt(ad.min.x * 4f) + Mathf.FloorToInt(ad.min.y * 4f) * 4) % 4;
            const float e = 0.003f;
            float x0 = (i % 2) * 0.5f, y0 = (i / 2) * 0.25f;
            return (new Vector2(x0 + e, y0 + e), new Vector2(x0 + 0.5f - e, y0 + 0.25f - e));
        }

        /// <summary>Realistic look: neon trim becomes a dark sign cabinet edge, or (keep) a warm LED strip.</summary>
        Material Trim(Material neon, bool led = false)
        {
            if (!Realistic || neon == null) return neon;
            if (led) return _lib.ledWarm != null ? _lib.ledWarm : _lib.lampWarm;
            return DarkMetal;
        }

        /// <summary>UVs that make a shop-window panel <paramref name="w"/> x <paramref name="h"/> m into 3.5 m window bays.</summary>
        static (Vector2 min, Vector2 max) ShopUV(float w, float h) => (Vector2.zero, new Vector2(w / FacadeTile, h / FacadeTile));

        Color SignColor(Material m)
        {
            int i = System.Array.IndexOf(_lib.signs, m);
            if (i < 0) i = System.Array.IndexOf(_lib.neon, m);
            return i >= 0 ? CityTextures.NeonColors[i % CityTextures.NeonColors.Length] : new Color(0.6f, 0.8f, 1f);
        }

        // =====================================================================================
        //  Street-level signage
        // =====================================================================================

        void Signage(CityMeshBuilder into, Tier t, bool[] street, float height, int entranceDir = -1)
        {
            if (t.round) return;
            float tierH = t.y1 - t.y0;
            // A hidden face (the HSC lobby's) draws the same random numbers into a builder that's thrown away.
            var sink = _hideSignsDir >= 0 ? new CityMeshBuilder() : null;
            for (int dir = 0; dir < 4; dir++)
            {
                var b = dir == _hideSignsDir ? sink : into;
                _dropLights = dir == _hideSignsDir;
                if (!street[dir]) continue;
                Face(t, dir, out var fc, out var n, out var right, out var w);
                fc.y = t.y0;
                if (w < 6f) continue;

                // Storefront: shop window, awning with neon lip, sign above.
                if (tierH > 7f && Chance(0.85f))
                {
                    float sw = w - 1.2f;
                    bool hdShop = Realistic && _lib.shopfront != null;
                    var shopUV = ShopUV(sw, 2.8f);
                    if (Chance(0.5f))
                    {
                        var ad = AdCell();
                        var shopMat = Pick(_lib.billboards);
                        if (hdShop) { shopMat = _lib.shopfront; ad = shopUV; }      // a lit shop with its store behind the glass
                        if (dir != entranceDir && !Shutter(fc, n, sw)) AddPanel(b, shopMat, fc + n * 0.06f + Vector3.up * 1.7f, n, sw, 2.8f, ad.min, ad.max);
                    }
                    else if (dir != entranceDir && !Shutter(fc, n, sw))
                    {
                        if (hdShop) AddPanel(b, _lib.shopfrontClosed != null ? _lib.shopfrontClosed : _lib.shopfront, fc + n * 0.06f + Vector3.up * 1.7f, n, sw, 2.8f, shopUV.min, shopUV.max);
                        else AddPanel(b, _lib.darkGlass, fc + n * 0.06f + Vector3.up * 1.7f, n, sw, 2.8f, Vector2.zero, Vector2.one);
                    }
                    b.AddBox(fc + n * 0.9f + Vector3.up * 3.6f, new Vector3(sw + 0.4f, 0.22f, 1.8f), DarkMetal, YRot(n));
                    var lip = Pick(_lib.neon);
                    b.AddBox(fc + n * 1.82f + Vector3.up * 3.47f, new Vector3(sw + 0.4f, 0.12f, 0.12f), Trim(lip, true), YRot(n));
                    if (Chance(0.3f)) AddPointLight(fc + n * 3f + Vector3.up * 2.5f, Realistic ? new Color(1f, 0.82f, 0.62f) : SignColor(lip), 3f, 9f, "Shop Light");

                    if (Chance(0.75f * signDensity))
                    {
                        float gh = Rand(0.9f, 1.6f);
                        int glyphs = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(w - 2f, Rand(4f, 12f)) / gh), 2, 10);
                        float sWidth = glyphs * gh;
                        var sm = Pick(_lib.signs);
                        var c = fc + n * 0.2f + Vector3.up * (4.4f + gh * 0.5f) + right * Rand(-(w - sWidth) * 0.4f, (w - sWidth) * 0.4f);
                        // A staffed shop has its own name sign here: draw the same random numbers (so the rest of
                        // the city stays the same), but leave this sign out.
                        bool skip = dir == _shopSignDir && dir == entranceDir;
                        if (!skip) b.AddBox(c - n * 0.1f, new Vector3(sWidth + 0.4f, gh + 0.3f, 0.2f), DarkMetal, YRot(n));
                        var uv = GlyphRow(glyphs);
                        if (!skip) AddPanel(b, sm, c + n * 0.02f, n, sWidth, gh, uv.min, uv.max);
                        bool frame = Chance(0.5f);
                        var frameNeon = frame ? Pick(_lib.neon) : null;
                        if (frame && !skip) AddFrame(b, Trim(frameNeon), c + n * 0.05f, n, sWidth + 0.3f, gh + 0.2f, 0.07f);
                    }
                }

                // Vertical blade signs sticking out over the sidewalk.
                int blades = Mathf.RoundToInt(Rand(0f, 2.4f) * signDensity);
                for (int k = 0; k < blades && tierH > 9f; k++)
                {
                    float W = Rand(1.1f, 1.9f);
                    float glyph = W - 0.2f;
                    float maxH = Mathf.Min(16f, tierH - 6f);
                    if (maxH < glyph * 2) break;
                    int count = Mathf.Clamp(Mathf.FloorToInt(Rand(glyph * 2, maxH) / glyph), 2, 12);
                    float H = count * glyph;
                    float s = Rand(-w * 0.5f + 1.2f, w * 0.5f - 1.2f);
                    var c = fc + right * s + n * (0.35f + W * 0.5f) + Vector3.up * (Rand(4.8f, 7f) + H * 0.5f);
                    var sm = Pick(_lib.signs);
                    b.AddBox(c, new Vector3(0.36f, H + 0.3f, W + 0.2f), DarkMetal, YRot(n));
                    var uv = GlyphColumn(count);
                    AddPanel(b, sm, c + right * 0.19f, right, glyph, H, uv.min, uv.max);
                    AddPanel(b, sm, c - right * 0.19f, -right, glyph, H, uv.min, uv.max);
                    var neon = Chance(0.2f) ? Pick(_lib.neonFlicker) : Pick(_lib.neon);
                    // Realistic: most blade signs have a plain cabinet; a few keep a neon outline (picked by position).
                    if (Realistic && Hash01(new Vector2Int(Mathf.RoundToInt(c.x * 2f), Mathf.RoundToInt(c.z * 2f))) > 0.25f) neon = DarkMetal;
                    AddFrame(b, neon, c + right * 0.2f, right, W + 0.15f, H + 0.25f, 0.08f);
                    AddFrame(b, neon, c - right * 0.2f, -right, W + 0.15f, H + 0.25f, 0.08f);
                    // brackets
                    b.AddBox(fc + right * s + n * 0.2f + Vector3.up * (c.y - H * 0.5f), new Vector3(0.12f, 0.12f, 0.5f), DarkMetal, YRot(n));
                    b.AddBox(fc + right * s + n * 0.2f + Vector3.up * (c.y + H * 0.5f), new Vector3(0.12f, 0.12f, 0.5f), DarkMetal, YRot(n));
                    if (Chance(0.25f)) AddPointLight(c + n * 1.5f, SignColor(sm), 4f, 10f, "Sign Light");
                }

                // Big vertical lettering running up the facade.
                if (height > 35f && tierH > 25f && Chance(0.3f * signDensity))
                {
                    float g = Rand(2.2f, 3.6f);
                    int count = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(tierH - 12f, Rand(12f, 40f)) / g), 3, 14);
                    float H = count * g;
                    float s = Rand(-w * 0.5f + g, w * 0.5f - g);
                    var c = fc + right * s + n * 0.15f + Vector3.up * (Rand(9f, Mathf.Max(9.5f, tierH - H - 2f)) + H * 0.5f);
                    var uv = GlyphColumn(count);
                    var sm = Pick(_lib.signs);
                    b.AddBox(c - n * 0.08f, new Vector3(g + 0.5f, H + 0.5f, 0.15f), DarkMetal, YRot(n));
                    AddPanel(b, sm, c + n * 0.01f, n, g, H, uv.min, uv.max);
                }
            }
            _dropLights = false;
        }

        /// <summary>Sometimes closes a shop with a scanned roller shutter instead of a window (near the start only).</summary>
        bool Shutter(Vector3 faceCenter, Vector3 n, float width)
        {
            var pl = Props;
            if (pl == null || pl.rollerShutterDoor == null || !NearSpawn(faceCenter, 180f) || SR() > 0.3f) return false;
            var prefab = width > 4.5f && pl.rollerShutterWindow != null && SR() < 0.5f ? pl.rollerShutterWindow : pl.rollerShutterDoor;
            PlaceProp(prefab, PropRoot, faceCenter + n * 0.16f + Vector3.up * Curb, YRot(n), 0f, Mathf.Min(width, 5.2f), false);
            return true;
        }

        void FacadeBillboards(CityMeshBuilder b, List<Tier> tiers, bool[] street)
        {
            int placed = 0;
            for (int k = 0; k < tiers.Count && placed < 2; k++)
            {
                var t = tiers[k];
                if (t.round) continue;
                float tierH = t.y1 - t.y0;
                for (int dir = 0; dir < 4 && placed < 2; dir++)
                {
                    if (!street[dir] || !Chance(0.4f * signDensity)) continue;
                    Face(t, dir, out var fc, out var n, out var right, out var w);
                    float size = Mathf.Min(Rand(8f, 20f), w * 0.85f, tierH * 0.6f);
                    if (size < 6f) continue;
                    float yMin = t.y0 + (k == 0 ? 10f : 2f);
                    float yMax = t.y1 - size - 2f;
                    if (yMax < yMin) continue;
                    var c = fc + right * Rand(-(w - size) * 0.5f, (w - size) * 0.5f) + n * 0.55f + Vector3.up * (Rand(yMin, yMax) + size * 0.5f);
                    float aspect = Chance(0.5f) ? 1f : 0.5f;   // square or wide (stretched) panels
                    float pw = size, ph = size * aspect;
                    b.AddBox(c - n * 0.3f, new Vector3(pw + 0.8f, ph + 0.8f, 0.4f), DarkMetal, YRot(n));
                    var ad = AdCell();
                    if (aspect < 0.75f) ad = WideAd(ad);
                    var mat = Pick(_lib.billboards);
                    AddPanel(b, mat, c - n * 0.08f, n, pw, ph, ad.min, ad.max);
                    if (Chance(0.5f)) AddFrame(b, Trim(Pick(_lib.neon)), c - n * 0.05f, n, pw + 0.5f, ph + 0.5f, 0.12f);
                    if (Chance(0.3f)) AddPointLight(c + n * 4f, Realistic ? new Color(0.9f, 0.92f, 1f) : new Color(0.7f, 0.6f, 1f), 8f, 18f, "Billboard Light");
                    placed++;
                }
            }
        }

        /// <summary>Scrolling LED ticker wrapped around the tier.</summary>
        void Ticker(CityMeshBuilder b, Tier t)
        {
            float bandH = Rand(2.2f, 3.2f);
            float y = t.y1 - Rand(4f, Mathf.Min(14f, (t.y1 - t.y0) * 0.5f)) ;
            var mat = Pick(_lib.tickers);
            const float g = 1f / CityTextures.GlyphCells;
            int row = RandInt(0, CityTextures.GlyphCells);
            float u = 0f;
            for (int dir = 0; dir < 4; dir++)
            {
                Face(t, dir, out var fc, out var n, out var right, out var w);
                float du = w / bandH * g;
                AddPanel(b, mat, fc + n * 0.2f + Vector3.up * y, n, w, bandH, new Vector2(u, row * g), new Vector2(u + du, (row + 1) * g));
                b.AddBox(fc + n * 0.08f + Vector3.up * y, new Vector3(w, bandH + 0.4f, 0.2f), DarkMetal, YRot(n));
                u += du;
            }
        }

        // =====================================================================================
        //  Rooftops
        // =====================================================================================

        void Rooftop(CityMeshBuilder b, Tier t, bool detailed, float height, bool[] street)
        {
            float y = t.y1;
            var c = new Vector3(t.c.x, y, t.c.y);
            Vector2 half = t.round ? Vector2.one * t.Radius * 0.65f : t.size * 0.5f - Vector2.one * 1.8f;
            if (half.x < 1f || half.y < 1f) half = Vector2.one;
            Vector3 RandomSpot(float margin) =>
                c + new Vector3(Rand(-half.x + margin, half.x - margin), 0, Rand(-half.y + margin, half.y - margin));

            if (detailed)
            {
                int ac = RandInt(0, 5);
                for (int i = 0; i < ac; i++)
                {
                    var s = new Vector3(Rand(1.5f, 3.5f), Rand(1f, 2.2f), Rand(1.5f, 3.5f));
                    var p = RandomSpot(2f);
                    var acMat = Chance(0.5f) ? ConcreteMat : DarkMetal;
                    float acRot = RandInt(0, 2) * 90f;
                    b.AddBox(p + Vector3.up * s.y * 0.5f, s, acMat, acRot);
                    _solid.AddBox(p + Vector3.up * s.y * 0.5f, s, acRot);
                }
                if (height < 90f && Chance(0.3f))
                {
                    var p = RandomSpot(2.5f);
                    b.AddBox(p + Vector3.up * 0.75f, new Vector3(3.6f, 1.5f, 3.6f), DarkMetal);
                    float tankR = Rand(1.4f, 2f), tankH = Rand(2.5f, 4f);
                    b.AddPrism(p + Vector3.up * 1.5f, tankR, tankH, 10, DarkMetal, DarkMetal, new Vector2(4, 4), Vector2.zero);
                    _solid.AddBox(p + Vector3.up * 0.75f, new Vector3(3.6f, 1.5f, 3.6f));
                    _solid.AddPrism(p + Vector3.up * 1.5f, tankR, tankH, 10);
                }
                if (!t.round && t.size.x > 22f && t.size.y > 22f && height > 60f && Chance(0.3f))
                {
                    b.AddBox(c + Vector3.up * 0.2f, new Vector3(14f, 0.4f, 14f), ConcreteMat);
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i * Mathf.PI * 2f / 12f;
                        b.AddBox(c + new Vector3(Mathf.Cos(a) * 6.2f, 0.5f, Mathf.Sin(a) * 6.2f), new Vector3(0.3f, 0.15f, 0.3f), _lib.lampCool);
                    }
                }
                // Classic rooftop billboard facing a street.
                if (height < 60f && !t.round && Chance(0.35f * signDensity))
                {
                    int dir = -1;
                    for (int d = 0; d < 4; d++) if (street[d] && (dir < 0 || Chance(0.5f))) dir = d;
                    if (dir >= 0)
                    {
                        Face(t, dir, out var fc, out var n, out var right, out var w);
                        float size = Mathf.Min(w * 0.8f, Rand(8f, 14f));
                        float lift = Rand(1.5f, 3f);
                        var pc = new Vector3(fc.x, y + lift + size * 0.5f, fc.z) - n * 1.5f;
                        foreach (float s in new[] { -size * 0.35f, size * 0.35f })
                        {
                            b.AddBox(new Vector3(pc.x, y + (lift + size * 0.5f) * 0.5f, pc.z) + right * s - n * 0.6f, new Vector3(0.3f, lift + size * 0.5f, 0.3f), DarkMetal);
                            _solid.AddBox(new Vector3(pc.x, y + (lift + size * 0.5f) * 0.5f, pc.z) + right * s - n * 0.6f, new Vector3(0.32f, lift + size * 0.5f, 0.32f));
                        }
                        b.AddBox(pc - n * 0.25f, new Vector3(size + 0.6f, size + 0.6f, 0.35f), DarkMetal, YRot(n));
                        _solid.AddBox(pc - n * 0.25f, new Vector3(size + 0.6f, size + 0.6f, 0.6f), YRot(n));
                        var ad = AdCell();
                        AddPanel(b, Pick(_lib.billboards), pc, n, size, size, ad.min, ad.max);
                        AddPanel(b, Pick(_lib.billboards), pc - n * 0.5f, -n, size, size, ad.min, ad.max);
                        if (Chance(0.6f)) AddFrame(b, Trim(Pick(_lib.neon)), pc + n * 0.03f, n, size + 0.4f, size + 0.4f, 0.12f);
                    }
                }
            }

            // Antennas with aviation lights.
            int antennas = height > 50f ? RandInt(1, 4) : (Chance(0.3f) ? 1 : 0);
            if (!detailed) antennas = height > 80f && Chance(0.6f) ? 1 : 0;
            for (int i = 0; i < antennas; i++)
            {
                var p = RandomSpot(0.5f);
                float h = Rand(5f, 12f + height * 0.12f);
                b.AddBox(p + Vector3.up * h * 0.5f, new Vector3(0.25f, h, 0.25f), DarkMetal);
                _solid.AddBox(p + Vector3.up * h * 0.5f, new Vector3(0.27f, h, 0.27f));
                b.AddBox(p + Vector3.up * (h + 0.3f), new Vector3(0.6f, 0.6f, 0.6f), Pick(_lib.blinkRed));
            }

            if (height > 150f && Chance(0.6f))
            {
                float h1 = Rand(6f, 12f), h2 = Rand(8f, 16f), h3 = Rand(10f, 25f);
                b.AddBox(c + Vector3.up * (h1 * 0.5f), new Vector3(4f, h1, 4f), DarkMetal);
                b.AddBox(c + Vector3.up * (h1 + h2 * 0.5f), new Vector3(2f, h2, 2f), DarkMetal);
                b.AddBox(c + Vector3.up * (h1 + h2 + h3 * 0.5f), new Vector3(0.6f, h3, 0.6f), DarkMetal);
                b.AddBox(c + Vector3.up * (h1 + h2 + h3 + 0.4f), new Vector3(0.9f, 0.9f, 0.9f), Pick(_lib.blinkRed));
            }

            if (detailed && height > 110f) _rooftops.Add(new Vector4(c.x, y, c.z, height));
        }

        // =====================================================================================
        //  Mega towers
        // =====================================================================================

        void BuildMegaTower(Rect lot, Rect block, bool hsc = false)
        {
            var b = new CityMeshBuilder();
            var tiers = new List<Tier>();
            float baseY = Curb;
            float H = maxHeight * Rand(1.3f, 1.7f);
            var c = lot.center;
            int style = Pick(new[] { 3, 3, 1, 2 });                                           // mostly glass curtain wall
            var facade = _lib.facades[Mathf.Min(_lib.facades.Length - 1, style * 2 + RandInt(0, 2))];
            var podiumFacade = Pick(_lib.facades);
            var uvOff = new Vector2(RandInt(0, 8) / 8f, 0f);
            var neon = Pick(_lib.neon);
            var neon2 = Pick(_lib.neon);

            // Podium fills the lot
            float podiumH = Rand(16f, 24f);
            var podium = new Tier { c = c, size = new Vector2(SnapDown(lot.width - 1f), SnapDown(lot.height - 1f)), y0 = baseY, y1 = baseY + podiumH };
            tiers.Add(podium);
            // HSC headquarters: the podium's ground floor is the lobby (its own random numbers: the city stays the same).
            Room lobby = null;
            System.Random savedIrng = _irng;
            if (hsc)
            {
                _irng = new System.Random(seed * 4973 + 211);
                lobby = PlanHscLobby(podium, HscLookToward());
                BuildShell(b, podium, podiumFacade, uvOff, baseY, lobby);
                FurnishRoom(b, lobby);
                _irng = savedIrng;
            }
            else AddTier(b, podium, podiumFacade, uvOff, baseY, true);
            NeonBand(b, podium, podium.y1 - 1f, Trim(neon2, true));

            int n = RandInt(3, 5);
            var size = new Vector2(SnapDown(Mathf.Min(lot.width, lot.height) * 0.78f), SnapDown(Mathf.Min(lot.width, lot.height) * Rand(0.6f, 0.78f)));
            float y = podium.y1;
            for (int k = 0; k < n; k++)
            {
                float h = k == n - 1 ? baseY + H - y : (baseY + H - y) * Rand(0.35f, 0.5f);
                var t = new Tier { c = c, size = size, y0 = y, y1 = y + h };
                tiers.Add(t);
                AddTier(b, t, facade, uvOff, baseY, false);
                if (Realistic) GlassFins(b, t, t.y0);
                else CornerStrips(b, t, neon);
                NeonBand(b, t, t.y1 - 0.6f, Trim(neon2, true));
                // Sky-lobby glow band between tiers
                b.AddBox(new Vector3(c.x, t.y1 + 0.6f, c.y), new Vector3(size.x - 1.2f, 1.0f, size.y - 1.2f), _lib.lampCool);
                b.AddBox(new Vector3(c.x, t.y1 + 2.4f, c.y), new Vector3(size.x + 0.6f, 2.6f, size.y + 0.6f), DarkMetal);
                y = t.y1 + 3.7f;
                size = new Vector2(SnapDown(size.x * Rand(0.72f, 0.85f)), SnapDown(size.y * Rand(0.72f, 0.85f)));
                size = Vector2.Max(size, new Vector2(10.5f, 10.5f));
            }
            var topTier = tiers[tiers.Count - 1];
            Ticker(b, tiers[1]);
            Ticker(b, topTier);
            // HSC: a lettered crown section on top makes it the tallest tower in the city.
            var crownTier = hsc ? HscCrown(b, tiers, c, baseY, H, facade, uvOff, neon) : topTier;

            // Huge vertical billboards on the main shaft
            var shaft = tiers[1];
            for (int dir = 0; dir < 4; dir++)
            {
                if (!Chance(0.6f)) continue;
                Face(shaft, dir, out var fc, out var nn, out var right, out var w);
                float pw = w * 0.5f, ph = Mathf.Min(shaft.y1 - shaft.y0 - 10f, pw * 2f);
                if (ph < 10f) continue;
                var pc = fc + nn * 0.6f + Vector3.up * (shaft.y0 + 6f + ph * 0.5f);
                b.AddBox(pc - nn * 0.3f, new Vector3(pw + 1f, ph + 1f, 0.4f), DarkMetal, YRot(nn));
                var ad = AdCell();
                AddPanel(b, Pick(_lib.billboards), pc - nn * 0.08f, nn, pw, ph, ad.min, ad.max);
                AddFrame(b, Trim(neon), pc - nn * 0.04f, nn, pw + 0.6f, ph + 0.6f, 0.2f);
            }

            // Storefronts all around the podium (HSC: none on the lobby side)
            if (lobby != null) _hideSignsDir = lobby.dir;
            Signage(b, podium, new[] { true, true, true, true }, podiumH, lobby != null ? lobby.dir : -1);
            _hideSignsDir = -1;

            // Crown + spire
            float top = crownTier.y1;
            var tc = new Vector3(c.x, top, c.y);
            b.AddPrism(tc, Mathf.Min(crownTier.size.x, crownTier.size.y) * 0.3f, 8f, 8, DarkMetal, DarkMetal, new Vector2(8, 8), Vector2.zero);
            b.AddPrism(tc + Vector3.up * 8f, 1.8f, 30f, 6, DarkMetal, DarkMetal, new Vector2(8, 8), Vector2.zero);
            b.AddPrism(tc + Vector3.up * 38f, 0.6f, 25f, 6, DarkMetal, DarkMetal, new Vector2(8, 8), Vector2.zero);
            b.AddBox(tc + Vector3.up * 63.5f, new Vector3(1.2f, 1.2f, 1.2f), Pick(_lib.blinkRed));
            for (int i = 0; i < 4; i++)
                b.AddBox(tc + Vector3.up * (12f + i * 7f), new Vector3(4.5f, 0.3f, 4.5f), Trim(neon, true));

            var pivot = new Vector3(c.x, baseY, c.y);
            var go = Commit(b, hsc ? $"MegaTower_{_buildingCount++:000} (HSC Headquarters)" : $"MegaTower_{_buildingCount++:000}", _buildings, pivot);
            if (go != null && lobby != null)
            {
                // The ground floor is hollow: collide with the lobby walls and furniture instead of a solid podium.
                var solid = new List<Tier>(tiers);
                var upper = solid[0];
                upper.y0 = lobby.yC;
                solid[0] = upper;
                if (addColliders) AddColliders(go, solid, pivot);
                _irng = new System.Random(seed * 4973 + 223);
                FinishRoom(go, lobby, pivot);
                _irng = savedIrng;
                FinishHsc(go, lobby, c, top + 63.5f);
            }
            else if (go != null && addColliders) AddColliders(go, tiers, pivot);

            // Holographic rings orbiting the upper tiers
            for (int i = 0; i < 2; i++)
            {
                var t = tiers[Mathf.Clamp(tiers.Count - 1 - i, 1, tiers.Count - 1)];
                float r = Mathf.Max(t.size.x, t.size.y) * 0.75f + 6f + i * 4f;
                float ry = Mathf.Lerp(t.y0, t.y1, 0.55f);
                var rb = new CityMeshBuilder();
                rb.AddPrism(Vector3.zero, r, Rand(3f, 6f), 48, _lib.holograms[i % _lib.holograms.Length], null, new Vector2(r * 0.4f, 6f), Vector2.zero);
                var ring = Commit(rb, "HoloRing", _fx, Vector3.zero, false);
                ring.transform.position = new Vector3(c.x, ry, c.y);
                ring.transform.rotation = Quaternion.Euler(Rand(-6f, 6f), 0, Rand(-6f, 6f));
                var spin = ring.AddComponent<CitySpinner>();
                spin.spinSpeed = (i % 2 == 0 ? 1 : -1) * Rand(8f, 16f);
            }

            AddPointLight(new Vector3(c.x, podium.y1 + 4f, c.y - podium.size.y * 0.5f - 6f), Realistic ? new Color(1f, 0.85f, 0.7f) : SignColor(neon), 30f, 45f, "Tower Light");
            _rooftops.Add(new Vector4(c.x, top + 8f, c.y, H * 3f)); // high priority for searchlights
        }

        // =====================================================================================
        //  Plaza with holographic monument
        // =====================================================================================

        void BuildPlaza(CityMeshBuilder props, Rect lot)
        {
            var c = new Vector3(lot.center.x, Curb, lot.center.y);
            props.AddBox(c + Vector3.up * 0.2f, new Vector3(lot.width - 4f, 0.4f, lot.height - 4f), 0f, ConcreteMat, _lib.sidewalk, null, new Vector2(8, 8), Vector2.zero);
            _solid.AddBox(c + Vector3.up * 0.2f, new Vector3(lot.width - 4f, 0.4f, lot.height - 4f));
            float top = Curb + 0.4f;
            var pc = new Vector3(c.x, top, c.z);
            props.AddPrism(pc, 13f, 0.25f, 48, Trim(Pick(_lib.neon), true), _lib.darkGlass, Vector2.one, Vector2.zero);
            props.AddPrism(pc, 3f, 2f, 8, DarkMetal, DarkMetal, new Vector2(4, 4), Vector2.zero);
            props.AddPrism(pc + Vector3.up * 2f, 1.2f, 26f, 8, ConcreteMat, _lib.lampCool, new Vector2(4, 4), Vector2.zero);
            _solid.AddPrism(pc, 3f, 2f, 8);
            _solid.AddPrism(pc + Vector3.up * 2f, 1.2f, 26f, 8);

            // Planters / benches with neon underlights around the ring.
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8f + Mathf.PI / 8f;
                var p = pc + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 18f;
                float rot = -a * Mathf.Rad2Deg;
                props.AddBox(p + Vector3.up * 0.45f, new Vector3(5f, 0.9f, 1.6f), ConcreteMat, rot + 90f);
                _solid.AddBox(p + Vector3.up * 0.45f, new Vector3(5f, 0.9f, 1.6f), rot + 90f);
                props.AddBox(p + Vector3.up * 0.05f, new Vector3(5.2f, 0.08f, 1.8f), Trim(Pick(_lib.neon), true), rot + 90f);
            }

            // Hologram shells (separate objects so they can spin).
            for (int i = 0; i < 3; i++)
            {
                var rb = new CityMeshBuilder();
                float r = 4.5f + i * 2.5f, h = 6f - i;
                rb.AddPrism(Vector3.zero, r, h, 24, _lib.holograms[i % _lib.holograms.Length], null, new Vector2(r, h), Vector2.zero);
                var go = Commit(rb, "PlazaHologram", _fx, Vector3.zero, false);
                go.transform.position = pc + Vector3.up * (6f + i * 7f);
                go.transform.rotation = Quaternion.Euler(Rand(-10f, 10f), 0, Rand(-10f, 10f));
                go.AddComponent<CitySpinner>().spinSpeed = (i % 2 == 0 ? 25f : -18f);
            }
            AddPointLight(pc + new Vector3(0, 6f, 0), new Color(0.2f, 0.9f, 1f), 25f, 30f, "Plaza Light");
            AddPointLight(pc + new Vector3(10f, 3f, 10f), new Color(1f, 0.2f, 0.7f), 10f, 20f, "Plaza Light");
            AddPointLight(pc + new Vector3(-10f, 3f, -10f), new Color(0.6f, 0.3f, 1f), 10f, 20f, "Plaza Light");
            _rooftops.Add(new Vector4(pc.x, top, pc.z, 60f));
        }
    }
}
