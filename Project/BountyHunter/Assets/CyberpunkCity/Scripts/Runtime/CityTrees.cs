using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// Procedural trees for the HD city: a tapered trunk, branches that fork and curve, and a canopy of alpha-cut leaf
    /// clusters (crossed cards) with canopy-shaped normals so the foliage shades softly. A few variants per species are
    /// built once (fixed seeds, so every machine and every co-op player gets the same trees) and copied into the block
    /// meshes, rotated and scaled.
    /// </summary>
    public static class CityTrees
    {
        public enum Species { Street = 0, Yard = 1, Ornamental = 2 }
        public const int Variants = 4;

        public sealed class Part
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> t = new List<int>();
        }

        sealed class Template { public readonly Part bark = new Part(), leaves = new Part(); }

        static readonly Dictionary<int, Template> Cache = new Dictionary<int, Template>();

        /// <summary>Adds a tree standing at <paramref name="foot"/> to the builder.</summary>
        public static void Add(CityMeshBuilder b, Species species, int variant, Vector3 foot, float yaw, float scale,
                               Material bark, Material leaves)
        {
            var tpl = Get(species, ((variant % Variants) + Variants) % Variants);
            var xf = Matrix4x4.TRS(foot, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale);
            b.AddMesh(bark, tpl.bark.v, tpl.bark.n, tpl.bark.uv, tpl.bark.t, xf);
            b.AddMesh(leaves, tpl.leaves.v, tpl.leaves.n, tpl.leaves.uv, tpl.leaves.t, xf);
        }

        static Template Get(Species species, int variant)
        {
            int key = (int)species * 16 + variant;
            if (!Cache.TryGetValue(key, out var tpl))
            {
                tpl = Build(species, variant);
                Cache[key] = tpl;
            }
            return tpl;
        }

        // ------------------------------------------------------------------ building one tree

        struct Shape
        {
            public float trunkH, trunkR, lean;
            public int mainBranches;
            public float branchLen, branchElev, subLen;
            public int subsPerBranch;
            public float cluster, clusterJitter;
            public Vector3 canopyCenter;
            public float leaderLen;
        }

        static Shape ShapeFor(Species s, System.Random r)
        {
            float R() => (float)r.NextDouble();
            switch (s)
            {
                case Species.Yard:
                    return new Shape
                    {
                        trunkH = 2.2f + 0.6f * R(), trunkR = 0.2f, lean = 0.06f, mainBranches = 6 + (int)(R() * 2.99f),
                        branchLen = 2.7f + 0.7f * R(), branchElev = 30f, subLen = 1.5f, subsPerBranch = 3,
                        cluster = 1.5f, clusterJitter = 0.35f, canopyCenter = new Vector3(0, 4.6f, 0), leaderLen = 2.6f,
                    };
                case Species.Ornamental:
                    return new Shape
                    {
                        trunkH = 1.25f, trunkR = 0.06f, lean = 0.02f, mainBranches = 5,
                        branchLen = 0.45f, branchElev = 40f, subLen = 0.3f, subsPerBranch = 2,
                        cluster = 0.62f, clusterJitter = 0.15f, canopyCenter = new Vector3(0, 1.75f, 0), leaderLen = 0.7f,
                    };
                default:
                    return new Shape
                    {
                        trunkH = 2.5f + 0.5f * R(), trunkR = 0.13f, lean = 0.05f, mainBranches = 5 + (int)(R() * 2.99f),
                        branchLen = 1.8f + 0.5f * R(), branchElev = 48f, subLen = 1.1f, subsPerBranch = 2,
                        cluster = 1.2f, clusterJitter = 0.3f, canopyCenter = new Vector3(0, 4.3f, 0), leaderLen = 2.3f,
                    };
            }
        }

        static Template Build(Species species, int variant)
        {
            var r = new System.Random(9173 + (int)species * 101 + variant * 17);
            float R() => (float)r.NextDouble();
            var tpl = new Template();
            var sh = ShapeFor(species, r);
            var clusters = new List<(Vector3 p, float size)>();

            // Trunk: a gently leaning, tapering column, continuing as a leader up into the crown.
            var leanDir = Quaternion.Euler(0f, R() * 360f, 0f) * Vector3.forward;
            var trunkDir = (Vector3.up + leanDir * sh.lean).normalized;
            var top = Limb(tpl.bark, Vector3.zero, trunkDir, sh.trunkH, sh.trunkR, sh.trunkR * 0.72f, 6, 3, 0f, r, out float vTop);
            Limb(tpl.bark, top, (trunkDir + leanDir * 0.05f).normalized, sh.leaderLen, sh.trunkR * 0.72f, sh.trunkR * 0.2f, 4, 2, vTop, r, out _);
            var leaderTip = top + trunkDir * sh.leaderLen;
            clusters.Add((leaderTip + Vector3.up * sh.cluster * 0.2f, sh.cluster * 1.1f));
            clusters.Add((Vector3.Lerp(top, leaderTip, 0.6f), sh.cluster));

            // Main branches from the top of the trunk, spread round it, each forking into sub-branches.
            float az0 = R() * 360f;
            for (int i = 0; i < sh.mainBranches; i++)
            {
                float az = az0 + i * 360f / sh.mainBranches + (R() - 0.5f) * 30f;
                float elev = sh.branchElev + (R() - 0.5f) * 20f;
                var dir = Quaternion.Euler(-elev, az, 0f) * Vector3.forward;
                var start = top - trunkDir * (sh.trunkH * 0.18f * R());
                float len = sh.branchLen * (0.8f + 0.4f * R());
                float br = sh.trunkR * (0.45f + 0.1f * R());
                var end = Limb(tpl.bark, start, dir, len, br, br * 0.35f, 4, 2, 0f, r, out _);
                clusters.Add((end + Vector3.up * sh.cluster * 0.15f, sh.cluster * (0.9f + 0.3f * R())));

                for (int k = 0; k < sh.subsPerBranch; k++)
                {
                    float along = 0.4f + 0.5f * (k + R() * 0.5f) / sh.subsPerBranch;
                    var from = start + dir * len * along + Vector3.up * len * along * 0.08f;
                    var sd = (Quaternion.AngleAxis((k % 2 == 0 ? 1f : -1f) * (35f + 25f * R()), Vector3.up) * dir + Vector3.up * (0.3f + 0.3f * R())).normalized;
                    float sl = sh.subLen * (0.75f + 0.5f * R());
                    var tip = Limb(tpl.bark, from, sd, sl, br * 0.55f, br * 0.15f, 3, 2, 0f, r, out _);
                    clusters.Add((tip, sh.cluster * (0.85f + 0.3f * R())));
                    clusters.Add((Vector3.Lerp(from, tip, 0.5f) + Vector3.up * sh.cluster * 0.2f, sh.cluster * (0.75f + 0.25f * R())));
                }
            }

            // Fill the crown so it reads as one mass from a distance.
            var c = sh.canopyCenter;
            float crownR = 0f;
            foreach (var cl in clusters) crownR = Mathf.Max(crownR, Vector3.Distance(new Vector3(cl.p.x, c.y, cl.p.z), c));
            int fill = Mathf.Max(4, clusters.Count / 3);
            for (int i = 0; i < fill; i++)
            {
                var d = Random3(r);
                d.y *= 0.6f;
                clusters.Add((c + d * crownR * 0.65f, sh.cluster * (0.9f + 0.3f * R())));
            }

            foreach (var cl in clusters)
            {
                var p = cl.p + Random3(r) * sh.clusterJitter;
                LeafCluster(tpl.leaves, p, cl.size, c, r);
            }
            return tpl;
        }

        static Vector3 Random3(System.Random r)
        {
            for (int i = 0; i < 16; i++)
            {
                var v = new Vector3((float)r.NextDouble() * 2f - 1f, (float)r.NextDouble() * 2f - 1f, (float)r.NextDouble() * 2f - 1f);
                if (v.sqrMagnitude <= 1f && v.sqrMagnitude > 0.01f) return v;
            }
            return Vector3.up * 0.5f;
        }

        /// <summary>A tapered, slightly curving limb of rings (smooth normals). Returns the tip.</summary>
        static Vector3 Limb(Part part, Vector3 start, Vector3 dir, float len, float r0, float r1, int sides, int segs,
                            float v0, System.Random r, out float vEnd)
        {
            var bend = new Vector3((float)r.NextDouble() - 0.5f, (float)r.NextDouble() * 0.3f, (float)r.NextDouble() - 0.5f) * 0.35f;
            var p = start;
            var d = dir.normalized;
            int ring0 = part.v.Count;
            float v = v0;
            for (int s = 0; s <= segs; s++)
            {
                float f = (float)s / segs;
                float rad = Mathf.Lerp(r0, r1, f);
                // Ring frame: u, w perpendicular to the limb, with (u, d, w) right-handed like (x, y, z).
                var u = Vector3.Cross(d, Mathf.Abs(d.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
                if (Vector3.Dot(u, Vector3.right) < 0f && Mathf.Abs(d.y) > 0.95f) u = -u;
                var w = Vector3.Cross(u, d).normalized;
                for (int k = 0; k <= sides; k++)
                {
                    float a = k * Mathf.PI * 2f / sides;
                    var radial = u * Mathf.Cos(a) + w * Mathf.Sin(a);
                    part.v.Add(p + radial * rad);
                    part.n.Add((radial + d * ((r0 - r1) / Mathf.Max(len, 0.01f))).normalized);
                    part.uv.Add(new Vector2((float)k / sides * Mathf.Max(1f, Mathf.Round(rad * 12f)), v));
                }
                if (s < segs)
                {
                    float step = len / segs;
                    p += d * step;
                    v += step / 1.2f;
                    d = (d + bend / segs).normalized;
                }
            }
            for (int s = 0; s < segs; s++)
                for (int k = 0; k < sides; k++)
                {
                    int b0 = ring0 + s * (sides + 1) + k, b1 = b0 + 1;
                    int t0 = b0 + sides + 1, t1 = t0 + 1;
                    part.t.Add(b0); part.t.Add(t0); part.t.Add(t1);
                    part.t.Add(b0); part.t.Add(t1); part.t.Add(b1);
                }
            vEnd = v;
            return p;
        }

        /// <summary>Three crossed leaf cards round a point, normals pointing out of the crown.</summary>
        static void LeafCluster(Part part, Vector3 c, float size, Vector3 crown, System.Random r)
        {
            var outward = (c - crown);
            outward = outward.sqrMagnitude > 1e-4f ? outward.normalized : Vector3.up;
            for (int q = 0; q < 3; q++)
            {
                var nrm = (Random3(r).normalized + outward * 0.7f).normalized;
                var right = Vector3.Cross(nrm, Mathf.Abs(nrm.y) < 0.9f ? Vector3.up : Vector3.forward).normalized;
                var up = Vector3.Cross(right, nrm).normalized;
                float spin = (float)r.NextDouble() * Mathf.PI * 2f;
                var ra = right * Mathf.Cos(spin) + up * Mathf.Sin(spin);
                var ua = Vector3.Cross(ra, nrm).normalized;
                float s = size * (0.85f + 0.3f * (float)r.NextDouble()) * 0.5f;
                int atlas = r.Next(4);
                var uv0 = new Vector2((atlas & 1) * 0.5f, (atlas >> 1) * 0.5f);
                int i0 = part.v.Count;
                Vector3[] corners = { c - ra * s - ua * s, c + ra * s - ua * s, c + ra * s + ua * s, c - ra * s + ua * s };
                Vector2[] uvs = { uv0, uv0 + new Vector2(0.5f, 0f), uv0 + new Vector2(0.5f, 0.5f), uv0 + new Vector2(0f, 0.5f) };
                for (int k = 0; k < 4; k++)
                {
                    part.v.Add(corners[k]);
                    // Canopy normals (soft, rounded shading), lifted a little towards the sky.
                    part.n.Add(((corners[k] - crown).normalized + Vector3.up * 0.3f).normalized);
                    part.uv.Add(uvs[k]);
                }
                part.t.Add(i0); part.t.Add(i0 + 2); part.t.Add(i0 + 1);
                part.t.Add(i0); part.t.Add(i0 + 3); part.t.Add(i0 + 2);
            }
        }
    }
}
