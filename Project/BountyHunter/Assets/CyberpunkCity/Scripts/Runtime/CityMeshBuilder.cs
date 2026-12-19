using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity
{
    /// <summary>
    /// Accumulates geometry into a single mesh with one submesh per material slot.
    /// Used to merge each building / street block into as few draw calls as possible.
    /// </summary>
    public class CityMeshBuilder
    {
        readonly List<Vector3> _verts = new List<Vector3>(1024);
        readonly List<Vector3> _normals = new List<Vector3>(1024);
        readonly List<Vector2> _uvs = new List<Vector2>(1024);
        readonly Dictionary<Material, List<int>> _tris = new Dictionary<Material, List<int>>();
        readonly List<Material> _order = new List<Material>();

        public int VertexCount => _verts.Count;
        public bool IsEmpty => _verts.Count == 0;

        public void Clear()
        {
            _verts.Clear(); _normals.Clear(); _uvs.Clear(); _tris.Clear(); _order.Clear();
        }

        List<int> TrisFor(Material m)
        {
            if (!_tris.TryGetValue(m, out var list))
            {
                list = new List<int>(256);
                _tris.Add(m, list);
                _order.Add(m);
            }
            return list;
        }

        /// <summary>Adds a quad. Corners in order: bottom-left, bottom-right, top-right, top-left (counter-clockwise seen from the front).</summary>
        public void AddQuad(Material mat, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
                            Vector2 uvA, Vector2 uvB, Vector2 uvC, Vector2 uvD)
        {
            if (mat == null) return;
            var n = Vector3.Cross(d - a, b - a).normalized;
            int i = _verts.Count;
            _verts.Add(a); _verts.Add(b); _verts.Add(c); _verts.Add(d);
            _normals.Add(n); _normals.Add(n); _normals.Add(n); _normals.Add(n);
            _uvs.Add(uvA); _uvs.Add(uvB); _uvs.Add(uvC); _uvs.Add(uvD);
            var t = TrisFor(mat);
            t.Add(i); t.Add(i + 2); t.Add(i + 1);
            t.Add(i); t.Add(i + 3); t.Add(i + 2);
        }

        public void AddQuad(Material mat, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            AddQuad(mat, a, b, c, d, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
        }

        /// <summary>Adds a triangle whose corners are counter-clockwise as seen from the front.</summary>
        public void AddTriangle(Material mat, Vector3 a, Vector3 b, Vector3 c, Vector2 uvA, Vector2 uvB, Vector2 uvC)
        {
            if (mat == null) return;
            var n = Vector3.Cross(c - a, b - a).normalized;
            int i = _verts.Count;
            _verts.Add(a); _verts.Add(b); _verts.Add(c);
            _normals.Add(n); _normals.Add(n); _normals.Add(n);
            _uvs.Add(uvA); _uvs.Add(uvB); _uvs.Add(uvC);
            var t = TrisFor(mat);
            t.Add(i); t.Add(i + 2); t.Add(i + 1);
        }

        /// <summary>
        /// Adds a ready-made mesh part with its own (e.g. smooth) normals, transformed by <paramref name="xf"/>
        /// (positions and normals). Used for foliage and other organic shapes the face-normal helpers can't make.
        /// </summary>
        public void AddMesh(Material mat, List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<int> tris, Matrix4x4 xf)
        {
            if (mat == null || verts == null || verts.Count == 0) return;
            int i0 = _verts.Count;
            for (int k = 0; k < verts.Count; k++)
            {
                _verts.Add(xf.MultiplyPoint3x4(verts[k]));
                _normals.Add(xf.MultiplyVector(normals[k]).normalized);
                _uvs.Add(uvs[k]);
            }
            var t = TrisFor(mat);
            for (int k = 0; k < tris.Count; k++) t.Add(i0 + tris[k]);
        }

        /// <summary>
        /// Axis aligned (optionally Y-rotated) box. Side faces get world-scaled UVs (u = metres along the
        /// perimeter / uvScale.x, v = metres up / uvScale.y) so facade textures tile consistently.
        /// </summary>
        public void AddBox(Vector3 center, Vector3 size, float yRotation,
                           Material side, Material top, Material bottom,
                           Vector2 uvScale, Vector2 uvOffset)
        {
            var rot = Quaternion.Euler(0, yRotation, 0);
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => center + rot * new Vector3(x, y, z);

            // Corners of bottom (y-) and top (y+) rings, counter clockwise when seen from above.
            Vector3[] lo = { P(-h.x, -h.y, -h.z), P(h.x, -h.y, -h.z), P(h.x, -h.y, h.z), P(-h.x, -h.y, h.z) };
            Vector3[] hi = { P(-h.x, h.y, -h.z), P(h.x, h.y, -h.z), P(h.x, h.y, h.z), P(-h.x, h.y, h.z) };
            float[] len = { size.x, size.z, size.x, size.z };

            if (side != null)
            {
                float u = uvOffset.x;
                float v0 = uvOffset.y;
                float v1 = uvOffset.y + size.y / Mathf.Max(0.0001f, uvScale.y);
                for (int s = 0; s < 4; s++)
                {
                    int n = (s + 1) % 4;
                    float du = len[s] / Mathf.Max(0.0001f, uvScale.x);
                    // Walking the ring CCW (seen from above) the outside is on the right, so lo[s] is bottom-left.
                    AddQuad(side, lo[s], lo[n], hi[n], hi[s],
                        new Vector2(u, v0), new Vector2(u + du, v0), new Vector2(u + du, v1), new Vector2(u, v1));
                    u += du;
                }
            }
            if (top != null)
            {
                Vector2 T(Vector3 p) => new Vector2(p.x / Mathf.Max(0.0001f, uvScale.x), p.z / Mathf.Max(0.0001f, uvScale.x));
                AddQuad(top, hi[0], hi[1], hi[2], hi[3], T(hi[0]), T(hi[1]), T(hi[2]), T(hi[3]));
            }
            if (bottom != null)
            {
                AddQuad(bottom, lo[0], lo[3], lo[2], lo[1]);
            }
        }

        /// <summary>Box with real-world UVs (1 texture tile = 2 m), so PBR materials keep a consistent scale.</summary>
        public void AddBox(Vector3 center, Vector3 size, Material mat, float yRotation = 0f)
        {
            AddBox(center, size, yRotation, mat, mat, null, new Vector2(2f, 2f), Vector2.zero);
        }

        /// <summary>Vertical n-sided prism (cylinders, round towers, tanks). Side UVs are world scaled.</summary>
        public void AddPrism(Vector3 baseCenter, float radius, float height, int sides,
                             Material side, Material top, Vector2 uvScale, Vector2 uvOffset, float startAngle = 0f)
        {
            sides = Mathf.Max(3, sides);
            float edge = 2f * radius * Mathf.Sin(Mathf.PI / sides);
            float u = uvOffset.x;
            float v0 = uvOffset.y, v1 = uvOffset.y + height / Mathf.Max(0.0001f, uvScale.y);
            Vector3 up = Vector3.up * height;
            for (int i = 0; i < sides; i++)
            {
                float a0 = startAngle + i * Mathf.PI * 2f / sides;
                float a1 = startAngle + (i + 1) * Mathf.PI * 2f / sides;
                var p0 = baseCenter + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * radius;
                var p1 = baseCenter + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * radius;
                float du = edge / Mathf.Max(0.0001f, uvScale.x);
                if (side != null)
                    AddQuad(side, p0, p1, p1 + up, p0 + up,
                        new Vector2(u, v0), new Vector2(u + du, v0), new Vector2(u + du, v1), new Vector2(u, v1));
                u += du;
                if (top != null)
                {
                    var c = baseCenter + up;
                    AddTriangle(top, c, p0 + up, p1 + up, new Vector2(0.5f, 0.5f),
                        new Vector2(0.5f + Mathf.Cos(a0) * 0.5f, 0.5f + Mathf.Sin(a0) * 0.5f),
                        new Vector2(0.5f + Mathf.Cos(a1) * 0.5f, 0.5f + Mathf.Sin(a1) * 0.5f));
                }
            }
        }

        /// <summary>Open cone (tip at origin pointing along +Y in local space), used for searchlight beams.</summary>
        public void AddCone(Material mat, float length, float radius, int sides)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                var p0 = new Vector3(Mathf.Cos(a0) * radius, length, Mathf.Sin(a0) * radius);
                var p1 = new Vector3(Mathf.Cos(a1) * radius, length, Mathf.Sin(a1) * radius);
                float u0 = (float)i / sides, u1 = (float)(i + 1) / sides;
                AddTriangle(mat, Vector3.zero, p1, p0, new Vector2((u0 + u1) * 0.5f, 0), new Vector2(u1, 1), new Vector2(u0, 1));
            }
        }

        public Mesh ToMesh(string name, out Material[] materials)
        {
            var mesh = new Mesh { name = name };
            if (_verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(_verts);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uvs);
            mesh.subMeshCount = _order.Count;
            materials = new Material[_order.Count];
            for (int i = 0; i < _order.Count; i++)
            {
                mesh.SetTriangles(_tris[_order[i]], i, false);
                materials[i] = _order[i];
            }
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        /// <summary>Creates a GameObject with the accumulated mesh, then clears the builder.</summary>
        public GameObject Build(string name, Transform parent, Vector3 worldPosition)
        {
            if (IsEmpty) return null;
            // Geometry is in world space; re-centre it on worldPosition.
            for (int i = 0; i < _verts.Count; i++) _verts[i] -= worldPosition;
            var mesh = ToMesh(name, out var mats);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPosition;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            Clear();
            return go;
        }
    }
}
