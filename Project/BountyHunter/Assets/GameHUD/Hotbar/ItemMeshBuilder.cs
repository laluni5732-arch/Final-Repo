using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameHUD
{
    /// <summary>
    /// Small hard-surface modelling kit used to build the item models in code: bevelled profile extrusions (gun
    /// frames, slides, grips), bevelled boxes, cylinders, lathed shapes and arbitrary flat faces, with one submesh per
    /// material slot. Faces get their own vertices (crisp edges) except round surfaces, which are smooth.
    /// </summary>
    public sealed class ItemMeshBuilder
    {
        readonly List<Vector3> _v = new List<Vector3>(2048), _n = new List<Vector3>(2048);
        readonly List<Vector2> _uv = new List<Vector2>(2048);
        readonly Dictionary<int, List<int>> _tris = new Dictionary<int, List<int>>();
        readonly List<int> _order = new List<int>();
        readonly Stack<Matrix4x4> _stack = new Stack<Matrix4x4>();
        Matrix4x4 _m = Matrix4x4.identity, _nm = Matrix4x4.identity;

        public int VertexCount => _v.Count;

        // ------------------------------------------------------------------ transform stack

        /// <summary>Everything added until <see cref="Pop"/> is moved / rotated / scaled by this.</summary>
        public void Push(Vector3 pos, Quaternion rot, Vector3 scale)
        {
            _stack.Push(_m);
            _m = _m * Matrix4x4.TRS(pos, rot, scale);
            _nm = _m.inverse.transpose;
        }

        public void Push(Vector3 pos, Quaternion rot) => Push(pos, rot, Vector3.one);

        public void Pop()
        {
            _m = _stack.Count > 0 ? _stack.Pop() : Matrix4x4.identity;
            _nm = _m.inverse.transpose;
        }

        // ------------------------------------------------------------------ primitives

        int V(Vector3 p, Vector3 n)
        {
            var wp = _m.MultiplyPoint3x4(p);
            var wn = _nm.MultiplyVector(n).normalized;
            _v.Add(wp);
            _n.Add(wn);
            // Box projection along the dominant normal axis.
            float ax = Mathf.Abs(wn.x), ay = Mathf.Abs(wn.y), az = Mathf.Abs(wn.z);
            _uv.Add(ax >= ay && ax >= az ? new Vector2(wp.z, wp.y) * 12f : ay >= az ? new Vector2(wp.x, wp.z) * 12f : new Vector2(wp.x, wp.y) * 12f);
            return _v.Count - 1;
        }

        List<int> T(int slot)
        {
            if (!_tris.TryGetValue(slot, out var l)) { l = new List<int>(256); _tris[slot] = l; _order.Add(slot); }
            return l;
        }

        /// <summary>Adds a triangle facing along <paramref name="outward"/> (world space of the mesh).</summary>
        void Tri(int slot, int a, int b, int c, Vector3 outward)
        {
            var pa = _v[a];
            var cr = Vector3.Cross(_v[b] - pa, _v[c] - pa);
            if (cr.sqrMagnitude < 1e-16f) return;
            var t = T(slot);
            if (Vector3.Dot(cr, outward) >= 0f) { t.Add(a); t.Add(b); t.Add(c); }
            else { t.Add(a); t.Add(c); t.Add(b); }
        }

        /// <summary>A flat polygon (convex or not) facing <paramref name="normal"/>.</summary>
        public void Face(int slot, IList<Vector3> poly, Vector3 normal)
        {
            int n = poly.Count;
            if (n < 3) return;
            var ids = new int[n];
            for (int i = 0; i < n; i++) ids[i] = V(poly[i], normal);
            var wn = _nm.MultiplyVector(normal).normalized;
            if (n == 3) { Tri(slot, ids[0], ids[1], ids[2], wn); return; }
            if (n == 4) { Tri(slot, ids[0], ids[1], ids[2], wn); Tri(slot, ids[0], ids[2], ids[3], wn); return; }

            // Ear clipping in the plane of the face.
            var u = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var w = Vector3.Cross(normal, u);
            var p2 = new Vector2[n];
            for (int i = 0; i < n; i++) p2[i] = new Vector2(Vector3.Dot(poly[i], u), Vector3.Dot(poly[i], w));
            var idx = new List<int>(n);
            for (int i = 0; i < n; i++) idx.Add(i);
            if (Area(p2) < 0f) idx.Reverse();
            int guard = n * n;
            while (idx.Count > 3 && guard-- > 0)
            {
                bool clipped = false;
                for (int k = 0; k < idx.Count; k++)
                {
                    int ia = idx[(k + idx.Count - 1) % idx.Count], ib = idx[k], ic = idx[(k + 1) % idx.Count];
                    Vector2 a = p2[ia], b = p2[ib], c = p2[ic];
                    if (Cross(b - a, c - b) <= 1e-12f) continue;   // reflex
                    bool inside = false;
                    foreach (int o in idx)
                    {
                        if (o == ia || o == ib || o == ic) continue;
                        if (InTri(p2[o], a, b, c)) { inside = true; break; }
                    }
                    if (inside) continue;
                    Tri(slot, ids[ia], ids[ib], ids[ic], wn);
                    idx.RemoveAt(k);
                    clipped = true;
                    break;
                }
                if (!clipped) break;
            }
            for (int k = 1; k + 1 < idx.Count; k++) Tri(slot, ids[idx[0]], ids[idx[k]], ids[idx[k + 1]], wn);
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(b - a, p - a), d2 = Cross(c - b, p - b), d3 = Cross(a - c, p - c);
            return d1 > 0f && d2 > 0f && d3 > 0f;
        }

        static float Area(IList<Vector2> p)
        {
            float a = 0f;
            for (int i = 0; i < p.Count; i++) { var q = p[i]; var r = p[(i + 1) % p.Count]; a += q.x * r.y - r.x * q.y; }
            return a * 0.5f;
        }

        /// <summary>
        /// A side profile (points as (z, y)) extruded across X from <paramref name="x0"/> to <paramref name="x1"/>,
        /// with a chamfer of <paramref name="bevel"/> round both side faces.
        /// </summary>
        public void Extrude(int slot, IList<Vector2> zy, float x0, float x1, float bevel, int capSlot = -1)
        {
            if (capSlot < 0) capSlot = slot;
            var P = new List<Vector2>(zy);
            for (int i = P.Count - 1; i > 0; i--) if ((P[i] - P[i - 1]).sqrMagnitude < 1e-12f) P.RemoveAt(i);
            if (P.Count < 3) return;
            if (Area(P) < 0f) P.Reverse();
            int n = P.Count;
            float b = Mathf.Clamp(bevel, 0f, (x1 - x0) * 0.45f);
            var Q = b > 0f ? Inset(P, b) : P;
            float xa = x0 + b, xb = x1 - b;
            Vector3 Pt(float x, Vector2 p) => new Vector3(x, p.y, p.x);
            var quad = new Vector3[4];
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                var d = P[j] - P[i];
                if (d.sqrMagnitude < 1e-12f) continue;
                var nrm = new Vector3(0f, -d.x, d.y).normalized;
                quad[0] = Pt(xa, P[i]); quad[1] = Pt(xb, P[i]); quad[2] = Pt(xb, P[j]); quad[3] = Pt(xa, P[j]);
                Face(slot, quad, nrm);
                if (b > 0f)
                {
                    quad[0] = Pt(xb, P[i]); quad[1] = Pt(x1, Q[i]); quad[2] = Pt(x1, Q[j]); quad[3] = Pt(xb, P[j]);
                    Face(slot, quad, (nrm + Vector3.right).normalized);
                    quad[0] = Pt(xa, P[i]); quad[1] = Pt(x0, Q[i]); quad[2] = Pt(x0, Q[j]); quad[3] = Pt(xa, P[j]);
                    Face(slot, quad, (nrm + Vector3.left).normalized);
                }
            }
            var cap = new Vector3[n];
            for (int i = 0; i < n; i++) cap[i] = Pt(x1, Q[i]);
            Face(capSlot, cap, Vector3.right);
            for (int i = 0; i < n; i++) cap[i] = Pt(x0, Q[i]);
            Face(capSlot, cap, Vector3.left);
        }

        /// <summary>Polygon offset inwards by <paramref name="d"/> (mitred, clamped at sharp corners). Expects CCW.</summary>
        static List<Vector2> Inset(List<Vector2> P, float d)
        {
            int n = P.Count;
            var q = new List<Vector2>(n);
            for (int i = 0; i < n; i++)
            {
                var prev = P[(i + n - 1) % n];
                var cur = P[i];
                var next = P[(i + 1) % n];
                var e1 = (cur - prev).normalized;
                var e2 = (next - cur).normalized;
                var n1 = new Vector2(-e1.y, e1.x);
                var n2 = new Vector2(-e2.y, e2.x);
                float denom = 1f + Vector2.Dot(n1, n2);
                Vector2 off = denom < 0.08f ? n1 * d : (n1 + n2) / denom * d;
                if (off.magnitude > d * 2.5f) off = off.normalized * d * 2.5f;
                q.Add(cur + off);
            }
            return q;
        }

        /// <summary>Box with chamfered edges, centred at <paramref name="c"/> (optionally rotated about its centre).</summary>
        public void Box(int slot, Vector3 c, Vector3 size, float bevel = 0f, Quaternion? rot = null)
        {
            var h = size * 0.5f;
            float b = Mathf.Clamp(bevel, 0f, Mathf.Min(h.y, h.z) * 0.9f);
            Push(c, rot ?? Quaternion.identity);
            if (b <= 0f)
                Extrude(slot, new[] { new Vector2(-h.z, -h.y), new Vector2(h.z, -h.y), new Vector2(h.z, h.y), new Vector2(-h.z, h.y) }, -h.x, h.x, Mathf.Min(bevel, h.x));
            else
                Extrude(slot, new[]
                {
                    new Vector2(-h.z + b, -h.y), new Vector2(h.z - b, -h.y), new Vector2(h.z, -h.y + b), new Vector2(h.z, h.y - b),
                    new Vector2(h.z - b, h.y), new Vector2(-h.z + b, h.y), new Vector2(-h.z, h.y - b), new Vector2(-h.z, -h.y + b),
                }, -h.x, h.x, Mathf.Min(b, h.x * 0.9f));
            Pop();
        }

        static void Basis(Vector3 axis, out Vector3 u, out Vector3 w)
        {
            u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
            w = Vector3.Cross(axis, u).normalized;
        }

        /// <summary>
        /// Cylinder (or cone when <paramref name="rB"/> differs) from <paramref name="a"/> to <paramref name="b"/>,
        /// smooth round the side, optionally capped and chamfered at the caps.
        /// </summary>
        public void Cyl(int slot, Vector3 a, Vector3 b, float r, int sides = 16, bool capA = true, bool capB = true, float bevel = 0f, float rB = -1f, int capSlot = -1)
        {
            if (rB < 0f) rB = r;
            if (capSlot < 0) capSlot = slot;
            var axis = b - a;
            float len = axis.magnitude;
            if (len < 1e-6f) return;
            axis /= len;
            Basis(axis, out var u, out var w);
            float bv = Mathf.Min(bevel, len * 0.3f, Mathf.Min(r, rB) * 0.5f);
            float bA = capA ? bv : 0f, bB = capB ? bv : 0f;
            var A = a + axis * bA;
            var B = b - axis * bB;
            float slope = (r - rB) / len;   // cone normal tilt
            var ringA = new int[sides + 1];
            var ringB = new int[sides + 1];
            for (int k = 0; k <= sides; k++)
            {
                float t = k / (float)sides * Mathf.PI * 2f;
                var dir = u * Mathf.Cos(t) + w * Mathf.Sin(t);
                var nrm = (dir + axis * slope).normalized;
                ringA[k] = V(A + dir * r, nrm);
                ringB[k] = V(B + dir * rB, nrm);
            }
            var wn = Vector3.zero;
            for (int k = 0; k < sides; k++)
            {
                float t = (k + 0.5f) / sides * Mathf.PI * 2f;
                wn = _nm.MultiplyVector(u * Mathf.Cos(t) + w * Mathf.Sin(t));
                Tri(slot, ringA[k], ringB[k], ringB[k + 1], wn);
                Tri(slot, ringA[k], ringB[k + 1], ringA[k + 1], wn);
            }
            if (capA) CapRing(capSlot, a, A, -axis, u, w, r, r - bA, sides, bA > 0f);
            if (capB) CapRing(capSlot, b, B, axis, u, w, rB, rB - bB, sides, bB > 0f);
        }

        void CapRing(int slot, Vector3 capCentre, Vector3 ringCentre, Vector3 outward, Vector3 u, Vector3 w, float r, float rIn, int sides, bool chamfer)
        {
            var ring = new int[sides + 1];
            var inner = new int[sides + 1];
            for (int k = 0; k <= sides; k++)
            {
                float t = k / (float)sides * Mathf.PI * 2f;
                var dir = u * Mathf.Cos(t) + w * Mathf.Sin(t);
                if (chamfer)
                {
                    var n = (dir + outward).normalized;
                    ring[k] = V(ringCentre + dir * r, n);
                    inner[k] = V(capCentre + dir * rIn, n);
                }
            }
            var won = _nm.MultiplyVector(outward);
            if (chamfer)
                for (int k = 0; k < sides; k++)
                {
                    float t = (k + 0.5f) / sides * Mathf.PI * 2f;
                    var wn = _nm.MultiplyVector((u * Mathf.Cos(t) + w * Mathf.Sin(t) + outward).normalized);
                    Tri(slot, ring[k], inner[k], inner[k + 1], wn);
                    Tri(slot, ring[k], inner[k + 1], ring[k + 1], wn);
                }
            var poly = new Vector3[sides];
            for (int k = 0; k < sides; k++)
            {
                float t = k / (float)sides * Mathf.PI * 2f;
                poly[k] = capCentre + (u * Mathf.Cos(t) + w * Mathf.Sin(t)) * (chamfer ? rIn : r);
            }
            // Fan from the centre (convex).
            int c = V(capCentre, outward);
            var ids = new int[sides];
            for (int k = 0; k < sides; k++) ids[k] = V(poly[k], outward);
            for (int k = 0; k < sides; k++) Tri(slot, c, ids[k], ids[(k + 1) % sides], won);
        }

        /// <summary>Hollow tube (barrel end): outer wall, front ring and a dark bore going in.</summary>
        public void Tube(int slot, int boreSlot, Vector3 a, Vector3 b, float rOut, float rIn, int sides = 18, float boreDepth = 0.02f)
        {
            Cyl(slot, a, b, rOut, sides, true, false, 0f);
            var axis = (b - a).normalized;
            Basis(axis, out var u, out var w);
            var wn = _nm.MultiplyVector(axis);
            var outer = new int[sides + 1];
            var inner = new int[sides + 1];
            for (int k = 0; k <= sides; k++)
            {
                float t = k / (float)sides * Mathf.PI * 2f;
                var dir = u * Mathf.Cos(t) + w * Mathf.Sin(t);
                outer[k] = V(b + dir * rOut, axis);
                inner[k] = V(b + dir * rIn, axis);
            }
            for (int k = 0; k < sides; k++)
            {
                Tri(slot, outer[k], inner[k], inner[k + 1], wn);
                Tri(slot, outer[k], inner[k + 1], outer[k + 1], wn);
            }
            // Bore: inner wall facing inwards, closed at the bottom.
            var back = b - axis * boreDepth;
            var r0 = new int[sides + 1];
            var r1 = new int[sides + 1];
            for (int k = 0; k <= sides; k++)
            {
                float t = k / (float)sides * Mathf.PI * 2f;
                var dir = u * Mathf.Cos(t) + w * Mathf.Sin(t);
                r0[k] = V(b + dir * rIn, -dir);
                r1[k] = V(back + dir * rIn, -dir);
            }
            for (int k = 0; k < sides; k++)
            {
                float t = (k + 0.5f) / sides * Mathf.PI * 2f;
                var inward = _nm.MultiplyVector(-(u * Mathf.Cos(t) + w * Mathf.Sin(t)));
                Tri(boreSlot, r0[k], r1[k], r1[k + 1], inward);
                Tri(boreSlot, r0[k], r1[k + 1], r0[k + 1], inward);
            }
            var disc = new Vector3[sides];
            for (int k = 0; k < sides; k++)
            {
                float t = k / (float)sides * Mathf.PI * 2f;
                disc[k] = back + (u * Mathf.Cos(t) + w * Mathf.Sin(t)) * rIn;
            }
            Face(boreSlot, disc, axis);
        }

        /// <summary>
        /// Surface of revolution round the line a→b. <paramref name="profile"/> points are (distance along the
        /// axis from a, radius). Smooth round the axis, faceted along it.
        /// </summary>
        public void Lathe(int slot, Vector3 a, Vector3 b, IList<Vector2> profile, int sides = 16, bool capStart = true, bool capEnd = true)
        {
            var axis = (b - a).normalized;
            Basis(axis, out var u, out var w);
            for (int s = 0; s < profile.Count - 1; s++)
            {
                var p0 = profile[s];
                var p1 = profile[s + 1];
                var d = p1 - p0;
                if (d.sqrMagnitude < 1e-12f) continue;
                // normal in (along, radial): perpendicular to the segment, pointing outwards
                var pn = new Vector2(-d.y, d.x).normalized;
                if (pn.y < 0f) pn = -pn;
                var r0 = new int[sides + 1];
                var r1 = new int[sides + 1];
                for (int k = 0; k <= sides; k++)
                {
                    float t = k / (float)sides * Mathf.PI * 2f;
                    var dir = u * Mathf.Cos(t) + w * Mathf.Sin(t);
                    var n = (dir * pn.y + axis * pn.x).normalized;
                    r0[k] = V(a + axis * p0.x + dir * p0.y, n);
                    r1[k] = V(a + axis * p1.x + dir * p1.y, n);
                }
                for (int k = 0; k < sides; k++)
                {
                    float t = (k + 0.5f) / sides * Mathf.PI * 2f;
                    var dir = u * Mathf.Cos(t) + w * Mathf.Sin(t);
                    var wn = _nm.MultiplyVector((dir * pn.y + axis * pn.x).normalized);
                    Tri(slot, r0[k], r1[k], r1[k + 1], wn);
                    Tri(slot, r0[k], r1[k + 1], r0[k + 1], wn);
                }
            }
            if (capStart && profile[0].y > 1e-4f) Disc(slot, a + axis * profile[0].x, -axis, u, w, profile[0].y, sides);
            var last = profile[profile.Count - 1];
            if (capEnd && last.y > 1e-4f) Disc(slot, a + axis * last.x, axis, u, w, last.y, sides);
        }

        void Disc(int slot, Vector3 c, Vector3 n, Vector3 u, Vector3 w, float r, int sides)
        {
            var poly = new Vector3[sides];
            for (int k = 0; k < sides; k++)
            {
                float t = k / (float)sides * Mathf.PI * 2f;
                poly[k] = c + (u * Mathf.Cos(t) + w * Mathf.Sin(t)) * r;
            }
            Face(slot, poly, n);
        }

        /// <summary>Ring (torus) round <paramref name="axis"/> through <paramref name="c"/>.</summary>
        public void Torus(int slot, Vector3 c, Vector3 axis, float radius, float tube, int seg = 28, int sides = 8, float arcDeg = 360f, float startDeg = 0f)
        {
            axis.Normalize();
            Basis(axis, out var u, out var w);
            var ids = new int[seg + 1, sides + 1];
            for (int i = 0; i <= seg; i++)
            {
                float a = (startDeg + arcDeg * i / seg) * Mathf.Deg2Rad;
                var dir = u * Mathf.Cos(a) + w * Mathf.Sin(a);
                var centre = c + dir * radius;
                for (int k = 0; k <= sides; k++)
                {
                    float t = k / (float)sides * Mathf.PI * 2f;
                    var n = dir * Mathf.Cos(t) + axis * Mathf.Sin(t);
                    ids[i, k] = V(centre + n * tube, n);
                }
            }
            for (int i = 0; i < seg; i++)
                for (int k = 0; k < sides; k++)
                {
                    float a = (startDeg + arcDeg * (i + 0.5f) / seg) * Mathf.Deg2Rad;
                    float t = (k + 0.5f) / sides * Mathf.PI * 2f;
                    var dir = u * Mathf.Cos(a) + w * Mathf.Sin(a);
                    var wn = _nm.MultiplyVector(dir * Mathf.Cos(t) + axis * Mathf.Sin(t));
                    Tri(slot, ids[i, k], ids[i + 1, k], ids[i + 1, k + 1], wn);
                    Tri(slot, ids[i, k], ids[i + 1, k + 1], ids[i, k + 1], wn);
                }
        }

        // ------------------------------------------------------------------ output

        /// <summary>Builds the mesh; <paramref name="slots"/> gets the slot of each submesh.</summary>
        public Mesh ToMesh(string name, out int[] slots)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            if (_v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(_v);
            mesh.SetNormals(_n);
            mesh.SetUVs(0, _uv);
            mesh.subMeshCount = _order.Count;
            slots = new int[_order.Count];
            for (int i = 0; i < _order.Count; i++) { mesh.SetTriangles(_tris[_order[i]], i, false); slots[i] = _order[i]; }
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        public bool IsEmpty => _v.Count == 0;
    }
}
