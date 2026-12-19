using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity
{
    /// <summary>
    /// Flying (hover) car meshes, built procedurally (ground cars come from CityCarFactory): a lofted super-ellipse body, a tapered glass greenhouse with
    /// painted roof and pillars, wrap-around light strips, and tyres with chrome rims. Local space: +Z forward,
    /// origin on the ground under the car centre (hover cars: origin at the body centre).
    /// </summary>
    public static class CityHoverCarFactory
    {
        public enum Kind { Sedan, Sports, Suv, Hover }

        public struct Materials
        {
            public Material paint, glass, trim, tire, headlight, taillight, glow;
        }

        class Spec
        {
            public float L, W, bottom, clearanceEnds, beltFront, belt, beltRear, roof, gStart, gWindTop, gRoofEnd, gEnd, sideN, glassTaper;
            public bool wheels = true;
            public float wheelR = 0.34f, wheelW = 0.24f, yOffset;
        }

        static Spec SpecFor(Kind k)
        {
            switch (k)
            {
                case Kind.Sports: return new Spec { L = 4.5f, W = 1.94f, bottom = 0.15f, clearanceEnds = 0.08f, beltFront = 0.52f, belt = 0.78f, beltRear = 0.82f, roof = 1.2f, gStart = 0.34f, gWindTop = 0.52f, gRoofEnd = 0.6f, gEnd = 0.86f, sideN = 4.5f, glassTaper = 0.68f, wheelR = 0.34f };
                case Kind.Suv: return new Spec { L = 4.9f, W = 1.98f, bottom = 0.3f, clearanceEnds = 0.12f, beltFront = 0.9f, belt = 1.08f, beltRear = 1.08f, roof = 1.85f, gStart = 0.22f, gWindTop = 0.33f, gRoofEnd = 0.9f, gEnd = 0.955f, sideN = 7f, glassTaper = 0.86f, wheelR = 0.38f, wheelW = 0.27f };
                case Kind.Hover: return new Spec { L = 4.8f, W = 2.0f, bottom = -0.34f, clearanceEnds = 0.1f, beltFront = -0.02f, belt = 0.12f, beltRear = 0.16f, roof = 0.62f, gStart = 0.3f, gWindTop = 0.48f, gRoofEnd = 0.62f, gEnd = 0.8f, sideN = 4f, glassTaper = 0.62f, wheels = false };
                default: return new Spec { L = 4.7f, W = 1.86f, bottom = 0.22f, clearanceEnds = 0.12f, beltFront = 0.68f, belt = 0.92f, beltRear = 0.9f, roof = 1.43f, gStart = 0.3f, gWindTop = 0.45f, gRoofEnd = 0.65f, gEnd = 0.8f, sideN = 5f, glassTaper = 0.74f };
            }
        }

        // ---- mesh accumulation with shared vertices (smooth normals) ----
        class SmoothBuilder
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly Dictionary<Material, List<int>> tris = new Dictionary<Material, List<int>>();
            public readonly List<Material> order = new List<Material>();
            public List<int> T(Material m)
            {
                if (!tris.TryGetValue(m, out var l)) { l = new List<int>(); tris[m] = l; order.Add(m); }
                return l;
            }
            public int Add(Vector3 p, Vector2 u) { v.Add(p); uv.Add(u); return v.Count - 1; }
            /// <summary>Quad a-b-c-d counter-clockwise seen from outside.</summary>
            public void Quad(Material m, int a, int b, int c, int d)
            {
                var t = T(m);
                t.Add(a); t.Add(c); t.Add(b);
                t.Add(a); t.Add(d); t.Add(c);
            }
            public void Tri(Material m, int a, int b, int c) { var t = T(m); t.Add(a); t.Add(c); t.Add(b); }
        }

        static float Sgn(float x) => x < 0f ? -1f : 1f;
        static float Pow(float x, float e) => Mathf.Pow(Mathf.Abs(x), e);

        /// <summary>Plan-view half width: flat sides with rounded nose/tail.</summary>
        static float HalfWidth(Spec s, float t)
        {
            float e = Mathf.Abs(2f * t - 1f);
            if (e < 0.8f) return s.W * 0.5f;
            float k = (e - 0.8f) / 0.2f;
            return s.W * 0.5f * Mathf.Sqrt(Mathf.Max(0.02f, 1f - k * k * 0.92f));
        }

        static float Bottom(Spec s, float t) => s.bottom + s.clearanceEnds * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1f, Mathf.Abs(2f * t - 1f)));

        static float Belt(Spec s, float t)
        {
            if (t < s.gStart) return Mathf.Lerp(s.beltFront, s.belt, Mathf.SmoothStep(0f, 1f, t / s.gStart));
            if (t > s.gEnd) return Mathf.Lerp(s.belt, s.beltRear, Mathf.SmoothStep(0f, 1f, (t - s.gEnd) / (1f - s.gEnd)));
            return s.belt;
        }

        static float Roof(Spec s, float t)
        {
            float b = Belt(s, t);
            if (t <= s.gStart || t >= s.gEnd) return b;
            if (t < s.gWindTop) return Mathf.Lerp(b, s.roof, Mathf.SmoothStep(0f, 1f, (t - s.gStart) / (s.gWindTop - s.gStart)));
            if (t < s.gRoofEnd) return s.roof;
            return Mathf.Lerp(s.roof, b, Mathf.SmoothStep(0f, 1f, (t - s.gRoofEnd) / (s.gEnd - s.gRoofEnd)));
        }

        /// <summary>Lower body surface point (super-ellipse cross-section).</summary>
        static Vector3 Body(Spec s, float t, float phi)
        {
            float hw = HalfWidth(s, t), b0 = Bottom(s, t), b1 = Belt(s, t);
            float yc = (b0 + b1) * 0.5f, hh = (b1 - b0) * 0.5f;
            float c = Mathf.Cos(phi), sn = Mathf.Sin(phi), e = 2f / s.sideN;
            return new Vector3(hw * Sgn(c) * Pow(c, e), yc + hh * Sgn(sn) * Pow(sn, e), s.L * 0.5f - t * s.L);
        }

        /// <summary>Greenhouse surface point; phi in [0, π] (0 = right base, π/2 = roof centre, π = left base).</summary>
        static Vector3 Cabin(Spec s, float t, float phi)
        {
            float b = Belt(s, t) - 0.04f, r = Mathf.Max(Roof(s, t), b + 0.005f);
            float hw = HalfWidth(s, t) * 0.92f;
            float c = Mathf.Cos(phi), sn = Mathf.Sin(phi);
            float y = b + (r - b) * Pow(sn, 0.5f);
            float k = Mathf.InverseLerp(b, s.roof, y);
            float w = hw * Mathf.Lerp(1f, s.glassTaper, k);
            return new Vector3(w * Sgn(c) * Pow(c, 0.5f), y, s.L * 0.5f - t * s.L);
        }

        public static Mesh Build(Kind kind, Materials m, out Material[] materials)
        {
            var s = SpecFor(kind);
            var sb = new SmoothBuilder();
            const int N = 36, M = 40;           // slices, ring points
            float t0 = 0.004f, t1 = 0.996f;

            // ---- lower body tube ----
            int[,] idx = new int[N + 1, M];
            for (int i = 0; i <= N; i++)
            {
                float t = Mathf.Lerp(t0, t1, i / (float)N);
                for (int j = 0; j < M; j++)
                {
                    float phi = j * Mathf.PI * 2f / M;
                    idx[i, j] = sb.Add(Body(s, t, phi), new Vector2(j / (float)M, t));
                }
            }
            for (int i = 0; i < N; i++)
                for (int j = 0; j < M; j++)
                {
                    int jn = (j + 1) % M;
                    // Ring goes CCW seen from the front (+z); slices run front→rear, so outward winding is:
                    sb.Quad(m.paint, idx[i, j], idx[i, jn], idx[i + 1, jn], idx[i + 1, j]);
                }
            // End caps (separate vertices → crisp edge)
            for (int end = 0; end < 2; end++)
            {
                float t = end == 0 ? t0 : t1;
                var center = Body(s, t, 0f); center.x = 0f; center.y = (Bottom(s, t) + Belt(s, t)) * 0.5f;
                int ci = sb.Add(center, new Vector2(0.5f, 0.5f));
                var ring = new int[M];
                for (int j = 0; j < M; j++) ring[j] = sb.Add(Body(s, t, j * Mathf.PI * 2f / M), Vector2.zero);
                for (int j = 0; j < M; j++)
                {
                    int jn = (j + 1) % M;
                    if (end == 0) sb.Tri(m.paint, ci, ring[jn], ring[j]);
                    else sb.Tri(m.paint, ci, ring[j], ring[jn]);
                }
            }

            // ---- greenhouse ----
            const int GN = 28, GM = 16;
            var g = new int[GN + 1, GM + 1];
            for (int i = 0; i <= GN; i++)
            {
                float t = Mathf.Lerp(s.gStart, s.gEnd, i / (float)GN);
                for (int j = 0; j <= GM; j++) g[i, j] = sb.Add(Cabin(s, t, j * Mathf.PI / GM), new Vector2(j / (float)GM, t));
            }
            float pillarT = (s.gWindTop + s.gRoofEnd) * 0.5f;
            for (int i = 0; i < GN; i++)
            {
                float tm = Mathf.Lerp(s.gStart, s.gEnd, (i + 0.5f) / GN);
                for (int j = 0; j < GM; j++)
                {
                    float phim = (j + 0.5f) * Mathf.PI / GM;
                    bool top = Mathf.Abs(phim - Mathf.PI * 0.5f) < 0.62f;
                    bool roofPanel = top && tm > s.gWindTop + 0.02f && tm < s.gRoofEnd - 0.01f;
                    bool pillar = !top && (Mathf.Abs(tm - pillarT) < 0.012f || tm < s.gStart + 0.02f || tm > s.gEnd - 0.03f);
                    var mat = roofPanel || pillar ? m.paint : m.glass;
                    // Ring runs right→top→left (CCW seen from the front)
                    sb.Quad(mat, g[i, j], g[i, j + 1], g[i + 1, j + 1], g[i + 1, j]);
                }
            }

            // ---- light strips that follow the body surface ----
            void Band(Material mat, float ta, float tb, float pa, float pb, float lift)
            {
                const int bn = 6, bm = 4;
                var bi = new int[bn + 1, bm + 1];
                for (int i = 0; i <= bn; i++)
                    for (int j = 0; j <= bm; j++)
                    {
                        float t = Mathf.Lerp(ta, tb, i / (float)bn), phi = Mathf.Lerp(pa, pb, j / (float)bm);
                        var p = Body(s, t, phi);
                        var c = new Vector3(0, (Bottom(s, t) + Belt(s, t)) * 0.5f, p.z);
                        bi[i, j] = sb.Add(p + (p - c).normalized * lift, Vector2.zero);
                    }
                for (int i = 0; i < bn; i++)
                    for (int j = 0; j < bm; j++)
                        sb.Quad(mat, bi[i, j], bi[i, j + 1], bi[i + 1, j + 1], bi[i + 1, j]);
            }
            // headlights wrap around the front corners, tail lights around the rear corners
            Band(m.headlight, 0.006f, 0.075f, 0.22f, 0.42f, 0.006f);
            Band(m.headlight, 0.006f, 0.075f, Mathf.PI - 0.42f, Mathf.PI - 0.22f, 0.006f);
            Band(m.taillight, 0.93f, 0.994f, 0.18f, 0.4f, 0.006f);
            Band(m.taillight, 0.93f, 0.994f, Mathf.PI - 0.4f, Mathf.PI - 0.18f, 0.006f);
            // full-width tail bar on the rear cap
            {
                float t = t1;
                var a = Body(s, t, 0.3f); var b = Body(s, t, Mathf.PI - 0.3f);
                float y = a.y, z = a.z - 0.012f, half = Mathf.Abs(a.x) + 0.02f;
                int p0 = sb.Add(new Vector3(half, y - 0.025f, z), Vector2.zero), p1 = sb.Add(new Vector3(-half, y - 0.025f, z), Vector2.zero);
                int p2 = sb.Add(new Vector3(-half, y + 0.025f, z), Vector2.zero), p3 = sb.Add(new Vector3(half, y + 0.025f, z), Vector2.zero);
                sb.Quad(m.taillight, p1, p0, p3, p2);
            }
            // trim line along the sides
            Band(m.trim, 0.12f, 0.9f, 0.06f, 0.1f, 0.004f);
            Band(m.trim, 0.12f, 0.9f, Mathf.PI - 0.1f, Mathf.PI - 0.06f, 0.004f);

            // ---- wheels ----
            if (s.wheels)
            {
                float zf = s.L * 0.5f - s.L * 0.18f, zr = s.L * 0.5f - s.L * 0.8f;
                float xw = s.W * 0.5f - s.wheelW * 0.5f - 0.02f;
                foreach (float z in new[] { zf, zr })
                    for (int side = -1; side <= 1; side += 2)
                        Wheel(sb, new Vector3(side * xw, s.wheelR, z), side, s.wheelR, s.wheelW, m.tire, m.trim);
            }
            else if (m.glow != null)
            {
                // Hover car: thruster pods with glowing nozzles + underglow plate
                for (int side = -1; side <= 1; side += 2)
                {
                    Pod(sb, new Vector3(side * (s.W * 0.5f + 0.12f), -0.05f, -0.6f), 0.24f, 2.2f, m.trim, m.glow);
                }
                int a = sb.Add(new Vector3(-0.7f, s.bottom - 0.01f, 1.6f), Vector2.zero), b = sb.Add(new Vector3(0.7f, s.bottom - 0.01f, 1.6f), Vector2.zero);
                int c = sb.Add(new Vector3(0.7f, s.bottom - 0.01f, -1.6f), Vector2.zero), d = sb.Add(new Vector3(-0.7f, s.bottom - 0.01f, -1.6f), Vector2.zero);
                sb.Quad(m.glow, a, b, c, d);
            }

            var mesh = new Mesh { name = "Car_" + kind };
            if (sb.v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(sb.v);
            mesh.SetUVs(0, sb.uv);
            mesh.subMeshCount = sb.order.Count;
            materials = new Material[sb.order.Count];
            for (int i = 0; i < sb.order.Count; i++) { mesh.SetTriangles(sb.tris[sb.order[i]], i); materials[i] = sb.order[i]; }
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Tyre (cylinder along X) with a chrome rim and spokes on the outer face.</summary>
        static void Wheel(SmoothBuilder sb, Vector3 c, int side, float r, float w, Material tire, Material rim)
        {
            const int seg = 24;
            float xo = c.x + side * w * 0.5f, xi = c.x - side * w * 0.5f;
            int[] outerA = new int[seg], outerB = new int[seg];
            for (int k = 0; k < seg; k++)
            {
                float a = k * Mathf.PI * 2f / seg;
                var off = new Vector3(0, Mathf.Sin(a) * r, Mathf.Cos(a) * r);
                outerA[k] = sb.Add(new Vector3(xi, c.y, c.z) + off, Vector2.zero);
                outerB[k] = sb.Add(new Vector3(xo, c.y, c.z) + off, Vector2.zero);
            }
            for (int k = 0; k < seg; k++)
            {
                int kn = (k + 1) % seg;
                if (side > 0) sb.Quad(tire, outerA[kn], outerB[kn], outerB[k], outerA[k]);
                else sb.Quad(tire, outerA[k], outerB[k], outerB[kn], outerA[kn]);
            }
            // Sidewall ring (tyre) + rim disc (chrome) on the outer face, slightly recessed
            float rr = r * 0.66f, xr = xo - side * 0.03f;
            int[] sideRing = new int[seg], rimRing = new int[seg];
            for (int k = 0; k < seg; k++)
            {
                float a = k * Mathf.PI * 2f / seg;
                sideRing[k] = sb.Add(new Vector3(xo, c.y + Mathf.Sin(a) * r, c.z + Mathf.Cos(a) * r), Vector2.zero);
                rimRing[k] = sb.Add(new Vector3(xr, c.y + Mathf.Sin(a) * rr, c.z + Mathf.Cos(a) * rr), Vector2.zero);
            }
            int hub = sb.Add(new Vector3(xr + side * 0.02f, c.y, c.z), Vector2.zero);
            for (int k = 0; k < seg; k++)
            {
                int kn = (k + 1) % seg;
                if (side > 0) { sb.Quad(tire, sideRing[k], sideRing[kn], rimRing[kn], rimRing[k]); sb.Tri(k % 4 < 2 ? rim : tire, hub, rimRing[k], rimRing[kn]); }
                else { sb.Quad(tire, sideRing[kn], sideRing[k], rimRing[k], rimRing[kn]); sb.Tri(k % 4 < 2 ? rim : tire, hub, rimRing[kn], rimRing[k]); }
            }
        }

        /// <summary>Cylindrical thruster pod along Z with a glowing rear nozzle.</summary>
        static void Pod(SmoothBuilder sb, Vector3 c, float r, float len, Material shell, Material glow)
        {
            const int seg = 16, rings = 8;
            var ids = new int[rings + 1, seg];
            for (int i = 0; i <= rings; i++)
            {
                float t = i / (float)rings;
                float rad = r * Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow(Mathf.Max(0f, (0.5f - t) * 2f), 4f))) * (0.75f + 0.25f * (1f - t));
                float z = c.z + len * 0.5f - t * len;
                for (int k = 0; k < seg; k++)
                {
                    float a = k * Mathf.PI * 2f / seg;
                    ids[i, k] = sb.Add(new Vector3(c.x + Mathf.Cos(a) * rad, c.y + Mathf.Sin(a) * rad, z), Vector2.zero);
                }
            }
            for (int i = 0; i < rings; i++)
                for (int k = 0; k < seg; k++)
                {
                    int kn = (k + 1) % seg;
                    sb.Quad(shell, ids[i, k], ids[i, kn], ids[i + 1, kn], ids[i + 1, k]);
                }
            int center = sb.Add(new Vector3(c.x, c.y, c.z - len * 0.5f - 0.01f), Vector2.zero);
            for (int k = 0; k < seg; k++) sb.Tri(glow, center, ids[rings, k], ids[rings, (k + 1) % seg]);
        }
    }
}
