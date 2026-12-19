using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity;

public static class CityMeshMerger
{
	private struct Key
	{
		public int cx;

		public int cz;

		public int layer;

		public Material mat;

		public ShadowCastingMode shadows;

		public bool receive;
	}

	private sealed class KeyComparer : IEqualityComparer<Key>
	{
		public bool Equals(Key a, Key b)
		{
			if (a.cx == b.cx && a.cz == b.cz && a.layer == b.layer && a.mat == b.mat && a.shadows == b.shadows)
			{
				return a.receive == b.receive;
			}
			return false;
		}

		public int GetHashCode(Key k)
		{
			return (((k.cx * 73856093) ^ (k.cz * 19349663) ^ (k.layer * 83492791)) * 31 + ((k.mat != null) ? k.mat.GetHashCode() : 0)) * 31 + (int)k.shadows * 2 + (k.receive ? 1 : 0);
		}
	}

	public const float ChunkSize = 300f;

	public static int Merge(Transform parent, IList<Transform> sources, ICollection<Object> generated, List<Object> owned)
	{
		HashSet<Object> hashSet = new HashSet<Object>(generated);
		Dictionary<Key, List<CombineInstance>> dictionary = new Dictionary<Key, List<CombineInstance>>(new KeyComparer());
		List<(MeshRenderer, MeshFilter)> list = new List<(MeshRenderer, MeshFilter)>();
		List<Material> list2 = new List<Material>();
		foreach (Transform source in sources)
		{
			if (source == null)
			{
				continue;
			}
			foreach (Transform item3 in source)
			{
				GameObject gameObject = item3.gameObject;
				if (!gameObject.activeInHierarchy || !gameObject.TryGetComponent<MeshRenderer>(out var component) || !component.enabled || !gameObject.TryGetComponent<MeshFilter>(out var component2))
				{
					continue;
				}
				Mesh sharedMesh = component2.sharedMesh;
				if (sharedMesh == null || !sharedMesh.isReadable || !hashSet.Contains(sharedMesh) || !IsPlain(gameObject))
				{
					continue;
				}
				Vector3 center = component.bounds.center;
				int cx = Mathf.FloorToInt(center.x / 300f);
				int cz = Mathf.FloorToInt(center.z / 300f);
				Matrix4x4 transform2 = Matrix4x4.Translate(-ChunkOrigin(cx, cz)) * item3.localToWorldMatrix;
				component.GetSharedMaterials(list2);
				for (int i = 0; i < sharedMesh.subMeshCount; i++)
				{
					Material material = ((list2.Count > 0) ? list2[Mathf.Min(i, list2.Count - 1)] : null);
					if (!(material == null) && sharedMesh.GetIndexCount(i) != 0)
					{
						Key key = new Key
						{
							cx = cx,
							cz = cz,
							layer = gameObject.layer,
							mat = material,
							shadows = component.shadowCastingMode,
							receive = component.receiveShadows
						};
						if (!dictionary.TryGetValue(key, out var value))
						{
							value = (dictionary[key] = new List<CombineInstance>());
						}
						value.Add(new CombineInstance
						{
							mesh = sharedMesh,
							subMeshIndex = i,
							transform = transform2
						});
					}
				}
				list.Add((component, component2));
			}
		}
		if (list.Count == 0)
		{
			return 0;
		}
		Transform transform3 = new GameObject("Merged Geometry").transform;
		transform3.SetParent(parent, worldPositionStays: false);
		Dictionary<(int, int), Transform> dictionary2 = new Dictionary<(int, int), Transform>();
		foreach (KeyValuePair<Key, List<CombineInstance>> item4 in dictionary)
		{
			Key key2 = item4.Key;
			if (!dictionary2.TryGetValue((key2.cx, key2.cz), out var value2))
			{
				value2 = new GameObject($"Area {key2.cx},{key2.cz}").transform;
				value2.SetParent(transform3, worldPositionStays: false);
				value2.position = ChunkOrigin(key2.cx, key2.cz);
				dictionary2[(key2.cx, key2.cz)] = value2;
			}
			Mesh mesh = new Mesh
			{
				name = $"Merged {key2.mat.name} {key2.cx},{key2.cz}",
				indexFormat = IndexFormat.UInt32,
				hideFlags = HideFlags.DontSave
			};
			mesh.CombineMeshes(item4.Value.ToArray(), mergeSubMeshes: true, useMatrices: true, hasLightmapData: false);
			mesh.RecalculateBounds();
			mesh.UploadMeshData(markNoLongerReadable: true);
			owned.Add(mesh);
			GameObject gameObject2 = new GameObject(key2.mat.name);
			gameObject2.layer = key2.layer;
			gameObject2.transform.SetParent(value2, worldPositionStays: false);
			gameObject2.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer meshRenderer = gameObject2.AddComponent<MeshRenderer>();
			meshRenderer.sharedMaterial = key2.mat;
			meshRenderer.shadowCastingMode = key2.shadows;
			meshRenderer.receiveShadows = key2.receive;
			meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
		}
		foreach (var item5 in list)
		{
			MeshRenderer item = item5.Item1;
			MeshFilter item2 = item5.Item2;
			item.enabled = false;
			Mesh sharedMesh2 = item2.sharedMesh;
			bool flag = false;
			MeshCollider[] components = item2.GetComponents<MeshCollider>();
			for (int j = 0; j < components.Length; j++)
			{
				if (components[j].sharedMesh == sharedMesh2)
				{
					flag = true;
				}
			}
			if (!flag)
			{
				item2.sharedMesh = null;
				owned.Remove(sharedMesh2);
				Object.Destroy(sharedMesh2);
			}
		}
		return list.Count;
	}

	private static Vector3 ChunkOrigin(int cx, int cz)
	{
		return new Vector3(((float)cx + 0.5f) * 300f, 0f, ((float)cz + 0.5f) * 300f);
	}

	private static bool IsPlain(GameObject go)
	{
		Component[] components = go.GetComponents<Component>();
		foreach (Component component in components)
		{
			if (component == null)
			{
				return false;
			}
			if (!(component is Transform) && !(component is MeshFilter) && !(component is MeshRenderer) && !(component is Collider) && !(component is CityInteriorVolume))
			{
				return false;
			}
		}
		return true;
	}
}
