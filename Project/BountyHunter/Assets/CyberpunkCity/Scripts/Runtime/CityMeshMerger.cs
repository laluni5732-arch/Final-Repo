using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity
{
    /// <summary>
    /// Merges the city's static generated geometry (building shells, towers, houses, street blocks) into a few big
    /// meshes per area and material. Every building is its own mesh with several materials, so a view across the city
    /// meant thousands of separate draws, several times a frame (depth, shadows, colour), which is what made wide
    /// views slow. The GPU drawer can only batch copies of the same mesh, so these are merged instead.
    /// Only rendering changes: colliders, interiors and everything that moves stay on the original objects (whose
    /// renderers are switched off), and the layout is untouched, so co-op worlds still match.
    /// </summary>
    public static class CityMeshMerger
    {
        /// <summary>Side of one merged area, metres. Bigger = fewer draws, coarser culling.</summary>
        public const float ChunkSize = 300f;

        struct Key
        {
            public int cx, cz, layer;
            public Material mat;
            public ShadowCastingMode shadows;
            public bool receive;
        }

        sealed class KeyComparer : IEqualityComparer<Key>
        {
            public bool Equals(Key a, Key b) => a.cx == b.cx && a.cz == b.cz && a.layer == b.layer && a.mat == b.mat &&
                                                a.shadows == b.shadows && a.receive == b.receive;
            public int GetHashCode(Key k)
            {
                unchecked
                {
                    int h = k.cx * 73856093 ^ k.cz * 19349663 ^ k.layer * 83492791;
                    h = h * 31 + (k.mat != null ? k.mat.GetHashCode() : 0);
                    return h * 31 + (int)k.shadows * 2 + (k.receive ? 1 : 0);
                }
            }
        }

        /// <summary>
        /// Merges the renderers on the direct children of <paramref name="sources"/> whose mesh is one of
        /// <paramref name="generated"/>. New meshes are added to <paramref name="owned"/> (freed with the city);
        /// the originals' meshes are freed. Returns how many objects were merged.
        /// </summary>
        public static int Merge(Transform parent, IList<Transform> sources, ICollection<Object> generated, List<Object> owned)
        {
            var generatedSet = new HashSet<Object>(generated);
            var groups = new Dictionary<Key, List<CombineInstance>>(new KeyComparer());
            var merged = new List<(MeshRenderer mr, MeshFilter mf)>();
            var mats = new List<Material>();

            foreach (var src in sources)
            {
                if (src == null) continue;
                foreach (Transform child in src)
                {
                    var go = child.gameObject;
                    if (!go.activeInHierarchy || !go.TryGetComponent<MeshRenderer>(out var mr) || !mr.enabled) continue;
                    if (!go.TryGetComponent<MeshFilter>(out var mf)) continue;
                    var mesh = mf.sharedMesh;
                    if (mesh == null || !mesh.isReadable || !generatedSet.Contains(mesh) || !IsPlain(go)) continue;

                    var c = mr.bounds.center;
                    int cx = Mathf.FloorToInt(c.x / ChunkSize), cz = Mathf.FloorToInt(c.z / ChunkSize);
                    var toChunk = Matrix4x4.Translate(-ChunkOrigin(cx, cz)) * child.localToWorldMatrix;
                    mr.GetSharedMaterials(mats);
                    for (int sm = 0; sm < mesh.subMeshCount; sm++)
                    {
                        var mat = mats.Count > 0 ? mats[Mathf.Min(sm, mats.Count - 1)] : null;
                        if (mat == null || mesh.GetIndexCount(sm) == 0) continue;
                        var key = new Key { cx = cx, cz = cz, layer = go.layer, mat = mat, shadows = mr.shadowCastingMode, receive = mr.receiveShadows };
                        if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<CombineInstance>();
                        list.Add(new CombineInstance { mesh = mesh, subMeshIndex = sm, transform = toChunk });
                    }
                    merged.Add((mr, mf));
                }
            }
            if (merged.Count == 0) return 0;

            var root = new GameObject("Merged Geometry").transform;
            root.SetParent(parent, false);
            var chunks = new Dictionary<(int, int), Transform>();
            foreach (var kv in groups)
            {
                var k = kv.Key;
                if (!chunks.TryGetValue((k.cx, k.cz), out var chunk))
                {
                    chunk = new GameObject($"Area {k.cx},{k.cz}").transform;
                    chunk.SetParent(root, false);
                    chunk.position = ChunkOrigin(k.cx, k.cz);
                    chunks[(k.cx, k.cz)] = chunk;
                }
                var mesh = new Mesh { name = $"Merged {k.mat.name} {k.cx},{k.cz}", indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
                mesh.CombineMeshes(kv.Value.ToArray(), true, true, false);
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);   // GPU copy only: nothing reads it back
                owned.Add(mesh);

                var go = new GameObject(k.mat.name) { layer = k.layer };
                go.transform.SetParent(chunk, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = k.mat;
                r.shadowCastingMode = k.shadows;
                r.receiveShadows = k.receive;
                r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            }

            // The originals stop drawing; their meshes are freed (colliders use their own collision meshes).
            foreach (var (mr, mf) in merged)
            {
                mr.enabled = false;
                var mesh = mf.sharedMesh;
                bool usedByCollider = false;
                foreach (var mc in mf.GetComponents<MeshCollider>()) if (mc.sharedMesh == mesh) usedByCollider = true;
                if (usedByCollider) continue;
                mf.sharedMesh = null;
                owned.Remove(mesh);
                Object.Destroy(mesh);
            }
            return merged.Count;
        }

        static Vector3 ChunkOrigin(int cx, int cz) => new Vector3((cx + 0.5f) * ChunkSize, 0f, (cz + 0.5f) * ChunkSize);

        /// <summary>Only plain static geometry: nothing on the object that could move it or change how it draws.</summary>
        static bool IsPlain(GameObject go)
        {
            foreach (var c in go.GetComponents<Component>())
            {
                if (c == null) return false;
                if (c is Transform || c is MeshFilter || c is MeshRenderer || c is Collider || c is CityInteriorVolume) continue;
                return false;
            }
            return true;
        }
    }
}
