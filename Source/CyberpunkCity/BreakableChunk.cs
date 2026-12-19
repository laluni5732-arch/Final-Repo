using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity;

internal sealed class BreakableChunk : MonoBehaviour
{
	internal readonly List<StreetBreakables.Item> items = new List<StreetBreakables.Item>();

	private MeshFilter _mf;

	private MeshRenderer _mr;

	private bool _dirty;

	private bool _visible = true;

	internal Bounds Bounds { get; private set; }

	private void Awake()
	{
		_mf = base.gameObject.AddComponent<MeshFilter>();
		_mr = base.gameObject.AddComponent<MeshRenderer>();
		_mr.shadowCastingMode = ShadowCastingMode.On;
		Bounds = new Bounds(base.transform.position, Vector3.one * 200f);
	}

	internal void MarkDirty()
	{
		_dirty = true;
	}

	internal void SetVisible(bool on)
	{
		_visible = on;
		if (_mr != null && _mr.enabled != (on && _mf.sharedMesh != null))
		{
			_mr.enabled = on && _mf.sharedMesh != null;
		}
	}

	private void LateUpdate()
	{
		if (_dirty)
		{
			Rebuild();
		}
	}

	internal void Rebuild()
	{
		_dirty = false;
		if (_mf == null)
		{
			return;
		}
		Dictionary<Material, List<CombineInstance>> dictionary = new Dictionary<Material, List<CombineInstance>>();
		List<Material> list = new List<Material>();
		Matrix4x4 matrix4x = Matrix4x4.Translate(-base.transform.position);
		int num = 0;
		foreach (StreetBreakables.Item item in items)
		{
			if (item.down || item.tpl < 0 || !StreetBreakables.TemplateParts(item.tpl, out var parts, out var mats))
			{
				continue;
			}
			Matrix4x4 matrix4x2 = matrix4x * Matrix4x4.TRS(item.foot, item.rot, Vector3.one);
			for (int i = 0; i < mats.Length; i++)
			{
				if (!dictionary.TryGetValue(mats[i], out var value))
				{
					value = new List<CombineInstance>();
					dictionary[mats[i]] = value;
					list.Add(mats[i]);
				}
				value.Add(new CombineInstance
				{
					mesh = parts[i],
					subMeshIndex = 0,
					transform = matrix4x2
				});
				num += parts[i].vertexCount;
			}
		}
		Mesh sharedMesh = _mf.sharedMesh;
		if (list.Count == 0)
		{
			_mf.sharedMesh = null;
			_mr.enabled = false;
			if (sharedMesh != null)
			{
				Object.Destroy(sharedMesh);
			}
			return;
		}
		IndexFormat indexFormat = ((num > 65000) ? IndexFormat.UInt32 : IndexFormat.UInt16);
		CombineInstance[] array = new CombineInstance[list.Count];
		for (int j = 0; j < list.Count; j++)
		{
			Mesh mesh = new Mesh
			{
				indexFormat = indexFormat
			};
			mesh.CombineMeshes(dictionary[list[j]].ToArray(), mergeSubMeshes: true, useMatrices: true);
			array[j] = new CombineInstance
			{
				mesh = mesh,
				transform = Matrix4x4.identity
			};
		}
		Mesh mesh2 = new Mesh
		{
			name = base.name,
			hideFlags = HideFlags.DontSave,
			indexFormat = indexFormat
		};
		mesh2.CombineMeshes(array, mergeSubMeshes: false, useMatrices: false);
		CombineInstance[] array2 = array;
		foreach (CombineInstance combineInstance in array2)
		{
			Object.Destroy(combineInstance.mesh);
		}
		mesh2.RecalculateBounds();
		_mf.sharedMesh = mesh2;
		_mr.sharedMaterials = list.ToArray();
		_mr.enabled = _visible;
		Bounds bounds = mesh2.bounds;
		bounds.center += base.transform.position;
		Bounds = bounds;
		if (sharedMesh != null)
		{
			Object.Destroy(sharedMesh);
		}
	}

	private void OnDestroy()
	{
		if (_mf != null && _mf.sharedMesh != null)
		{
			Object.Destroy(_mf.sharedMesh);
		}
	}
}
