using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity
{
    /// <summary>
    /// Collects simple solid shapes (boxes, rotated boxes, prisms) in world space and turns them into one static
    /// <see cref="MeshCollider"/>. Street furniture, poles, pillars and rooftop gear are merged into a single
    /// visual mesh per block, so their collision is merged the same way: one collider per block instead of
    /// hundreds of tiny ones.
    /// </summary>
    public class CityCollisionBuilder
    {
        readonly List<Vector3> _v = new List<Vector3>(512);
        readonly List<int> _t = new List<int>(1024);

        public bool IsEmpty => _v.Count == 0;

        public void Clear() { _v.Clear(); _t.Clear(); }

        /// <summary>A box, optionally rotated about Y (degrees).</summary>
        public void AddBox(Vector3 center, Vector3 size, float yRotation = 0f)
        {
            if (size.x <= 0f || size.y <= 0f || size.z <= 0f) return;
            var rot = Quaternion.Euler(0f, yRotation, 0f);
            var h = size * 0.5f;
            int i = _v.Count;
            for (int k = 0; k < 8; k++)
            {
                var p = new Vector3((k & 1) == 0 ? -h.x : h.x, (k & 2) == 0 ? -h.y : h.y, (k & 4) == 0 ? -h.z : h.z);
                _v.Add(center + rot * p);
            }
            // 12 triangles, outward winding (Unity: clockwise seen from outside).
            Quad(i + 0, i + 2, i + 3, i + 1); // -z
            Quad(i + 4, i + 5, i + 7, i + 6); // +z
            Quad(i + 0, i + 4, i + 6, i + 2); // -x
            Quad(i + 1, i + 3, i + 7, i + 5); // +x
            Quad(i + 0, i + 1, i + 5, i + 4); // -y
            Quad(i + 2, i + 6, i + 7, i + 3); // +y
        }

        /// <summary>A box spanning two points (e.g. a pole from foot to top), with a square cross-section.</summary>
        public void AddPole(Vector3 foot, float height, float thickness)
        {
            AddBox(foot + Vector3.up * (height * 0.5f), new Vector3(thickness, height, thickness));
        }

        /// <summary>Vertical n-sided prism.</summary>
        public void AddPrism(Vector3 baseCenter, float radius, float height, int sides = 8)
        {
            sides = Mathf.Clamp(sides, 3, 24);
            int i0 = _v.Count;
            for (int k = 0; k < sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides;
                var o = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                _v.Add(baseCenter + o);
                _v.Add(baseCenter + o + Vector3.up * height);
            }
            for (int k = 0; k < sides; k++)
            {
                int a = i0 + k * 2, b = i0 + ((k + 1) % sides) * 2;
                Quad(a, a + 1, b + 1, b);
            }
            int cb = _v.Count; _v.Add(baseCenter);
            int ct = _v.Count; _v.Add(baseCenter + Vector3.up * height);
            for (int k = 0; k < sides; k++)
            {
                int a = i0 + k * 2, b = i0 + ((k + 1) % sides) * 2;
                _t.Add(cb); _t.Add(a); _t.Add(b);
                _t.Add(ct); _t.Add(b + 1); _t.Add(a + 1);
            }
        }

        /// <summary>
        /// A convex polygon <paramref name="section"/> swept by <paramref name="along"/> (e.g. a gable roof: the
        /// triangle eave-front / eave-back / ridge swept along the ridge). Faces are wound outward.
        /// </summary>
        public void AddExtrusion(Vector3[] section, Vector3 along)
        {
            int n = section.Length;
            if (n < 3) return;
            int i0 = _v.Count;
            var centroid = Vector3.zero;
            for (int k = 0; k < n; k++) { _v.Add(section[k]); centroid += section[k]; }
            for (int k = 0; k < n; k++) _v.Add(section[k] + along);
            centroid = centroid / n + along * 0.5f;
            for (int k = 0; k < n; k++)
            {
                int a = i0 + k, b = i0 + (k + 1) % n;
                Tri(a, b, b + n, centroid);
                Tri(a, b + n, a + n, centroid);
            }
            for (int k = 1; k < n - 1; k++)
            {
                Tri(i0, i0 + k, i0 + k + 1, centroid);
                Tri(i0 + n, i0 + n + k, i0 + n + k + 1, centroid);
            }
        }

        /// <summary>A triangle wound so its normal points away from <paramref name="inside"/>.</summary>
        void Tri(int a, int b, int c, Vector3 inside)
        {
            Vector3 pa = _v[a], pb = _v[b], pc = _v[c];
            if (Vector3.Dot(Vector3.Cross(pb - pa, pc - pa), (pa + pb + pc) / 3f - inside) >= 0f) { _t.Add(a); _t.Add(b); _t.Add(c); }
            else { _t.Add(a); _t.Add(c); _t.Add(b); }
        }

        void Quad(int a, int b, int c, int d)
        {
            _t.Add(a); _t.Add(b); _t.Add(c);
            _t.Add(a); _t.Add(c); _t.Add(d);
        }

        /// <summary>
        /// Adds a MeshCollider with everything collected (geometry re-centred on <paramref name="pivot"/>, the
        /// GameObject's world position) and clears the builder. Returns the mesh (so the caller can free it later).
        /// </summary>
        public Mesh Apply(GameObject go, Vector3 pivot, string name)
        {
            if (go == null || IsEmpty) { Clear(); return null; }
            var verts = new Vector3[_v.Count];
            for (int i = 0; i < verts.Length; i++) verts[i] = _v[i] - pivot;
            var mesh = new Mesh { name = name + " Collision" };
            if (verts.Length > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.SetTriangles(_t, 0, true);
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            Clear();
            return mesh;
        }
    }
}
