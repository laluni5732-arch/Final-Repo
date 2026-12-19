using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity;

public class CityMeshBuilder
{
	private readonly List<Vector3> _verts = new List<Vector3>(1024);

	private readonly List<Vector3> _normals = new List<Vector3>(1024);

	private readonly List<Vector2> _uvs = new List<Vector2>(1024);

	private readonly Dictionary<Material, List<int>> _tris = new Dictionary<Material, List<int>>();

	private readonly List<Material> _order = new List<Material>();

	public int VertexCount => _verts.Count;

	public bool IsEmpty => _verts.Count == 0;

	public void Clear()
	{
		_verts.Clear();
		_normals.Clear();
		_uvs.Clear();
		_tris.Clear();
		_order.Clear();
	}

	private List<int> TrisFor(Material m)
	{
		if (!_tris.TryGetValue(m, out var value))
		{
			value = new List<int>(256);
			_tris.Add(m, value);
			_order.Add(m);
		}
		return value;
	}

	public void AddQuad(Material mat, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 uvA, Vector2 uvB, Vector2 uvC, Vector2 uvD)
	{
		if (!(mat == null))
		{
			Vector3 normalized = Vector3.Cross(d - a, b - a).normalized;
			int count = _verts.Count;
			_verts.Add(a);
			_verts.Add(b);
			_verts.Add(c);
			_verts.Add(d);
			_normals.Add(normalized);
			_normals.Add(normalized);
			_normals.Add(normalized);
			_normals.Add(normalized);
			_uvs.Add(uvA);
			_uvs.Add(uvB);
			_uvs.Add(uvC);
			_uvs.Add(uvD);
			List<int> list = TrisFor(mat);
			list.Add(count);
			list.Add(count + 2);
			list.Add(count + 1);
			list.Add(count);
			list.Add(count + 3);
			list.Add(count + 2);
		}
	}

	public void AddQuad(Material mat, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
	{
		AddQuad(mat, a, b, c, d, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f));
	}

	public void AddTriangle(Material mat, Vector3 a, Vector3 b, Vector3 c, Vector2 uvA, Vector2 uvB, Vector2 uvC)
	{
		if (!(mat == null))
		{
			Vector3 normalized = Vector3.Cross(c - a, b - a).normalized;
			int count = _verts.Count;
			_verts.Add(a);
			_verts.Add(b);
			_verts.Add(c);
			_normals.Add(normalized);
			_normals.Add(normalized);
			_normals.Add(normalized);
			_uvs.Add(uvA);
			_uvs.Add(uvB);
			_uvs.Add(uvC);
			List<int> list = TrisFor(mat);
			list.Add(count);
			list.Add(count + 2);
			list.Add(count + 1);
		}
	}

	public void AddMesh(Material mat, List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<int> tris, Matrix4x4 xf)
	{
		if (!(mat == null) && verts != null && verts.Count != 0)
		{
			int count = _verts.Count;
			for (int i = 0; i < verts.Count; i++)
			{
				_verts.Add(xf.MultiplyPoint3x4(verts[i]));
				_normals.Add(xf.MultiplyVector(normals[i]).normalized);
				_uvs.Add(uvs[i]);
			}
			List<int> list = TrisFor(mat);
			for (int j = 0; j < tris.Count; j++)
			{
				list.Add(count + tris[j]);
			}
		}
	}

	public void AddBox(Vector3 center, Vector3 size, float yRotation, Material side, Material top, Material bottom, Vector2 uvScale, Vector2 uvOffset)
	{
		Quaternion rot = Quaternion.Euler(0f, yRotation, 0f);
		Vector3 vector = size * 0.5f;
		Vector3[] array = new Vector3[4]
		{
			P(0f - vector.x, 0f - vector.y, 0f - vector.z),
			P(vector.x, 0f - vector.y, 0f - vector.z),
			P(vector.x, 0f - vector.y, vector.z),
			P(0f - vector.x, 0f - vector.y, vector.z)
		};
		Vector3[] array2 = new Vector3[4]
		{
			P(0f - vector.x, vector.y, 0f - vector.z),
			P(vector.x, vector.y, 0f - vector.z),
			P(vector.x, vector.y, vector.z),
			P(0f - vector.x, vector.y, vector.z)
		};
		float[] array3 = new float[4] { size.x, size.z, size.x, size.z };
		if (side != null)
		{
			float num = uvOffset.x;
			float y = uvOffset.y;
			float y2 = uvOffset.y + size.y / Mathf.Max(0.0001f, uvScale.y);
			for (int i = 0; i < 4; i++)
			{
				int num2 = (i + 1) % 4;
				float num3 = array3[i] / Mathf.Max(0.0001f, uvScale.x);
				AddQuad(side, array[i], array[num2], array2[num2], array2[i], new Vector2(num, y), new Vector2(num + num3, y), new Vector2(num + num3, y2), new Vector2(num, y2));
				num += num3;
			}
		}
		if (top != null)
		{
			AddQuad(top, array2[0], array2[1], array2[2], array2[3], T(array2[0]), T(array2[1]), T(array2[2]), T(array2[3]));
		}
		if (bottom != null)
		{
			AddQuad(bottom, array[0], array[3], array[2], array[1]);
		}
		Vector3 P(float x, float y3, float z)
		{
			return center + rot * new Vector3(x, y3, z);
		}
		Vector2 T(Vector3 p)
		{
			return new Vector2(p.x / Mathf.Max(0.0001f, uvScale.x), p.z / Mathf.Max(0.0001f, uvScale.x));
		}
	}

	public void AddBox(Vector3 center, Vector3 size, Material mat, float yRotation = 0f)
	{
		AddBox(center, size, yRotation, mat, mat, null, new Vector2(2f, 2f), Vector2.zero);
	}

	public void AddPrism(Vector3 baseCenter, float radius, float height, int sides, Material side, Material top, Vector2 uvScale, Vector2 uvOffset, float startAngle = 0f)
	{
		sides = Mathf.Max(3, sides);
		float num = 2f * radius * Mathf.Sin(MathF.PI / (float)sides);
		float num2 = uvOffset.x;
		float y = uvOffset.y;
		float y2 = uvOffset.y + height / Mathf.Max(0.0001f, uvScale.y);
		Vector3 vector = Vector3.up * height;
		for (int i = 0; i < sides; i++)
		{
			float f = startAngle + (float)i * MathF.PI * 2f / (float)sides;
			float f2 = startAngle + (float)(i + 1) * MathF.PI * 2f / (float)sides;
			Vector3 vector2 = baseCenter + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * radius;
			Vector3 vector3 = baseCenter + new Vector3(Mathf.Cos(f2), 0f, Mathf.Sin(f2)) * radius;
			float num3 = num / Mathf.Max(0.0001f, uvScale.x);
			if (side != null)
			{
				AddQuad(side, vector2, vector3, vector3 + vector, vector2 + vector, new Vector2(num2, y), new Vector2(num2 + num3, y), new Vector2(num2 + num3, y2), new Vector2(num2, y2));
			}
			num2 += num3;
			if (top != null)
			{
				Vector3 a = baseCenter + vector;
				AddTriangle(top, a, vector2 + vector, vector3 + vector, new Vector2(0.5f, 0.5f), new Vector2(0.5f + Mathf.Cos(f) * 0.5f, 0.5f + Mathf.Sin(f) * 0.5f), new Vector2(0.5f + Mathf.Cos(f2) * 0.5f, 0.5f + Mathf.Sin(f2) * 0.5f));
			}
		}
	}

	public void AddCone(Material mat, float length, float radius, int sides)
	{
		for (int i = 0; i < sides; i++)
		{
			float f = (float)i * MathF.PI * 2f / (float)sides;
			float f2 = (float)(i + 1) * MathF.PI * 2f / (float)sides;
			Vector3 c = new Vector3(Mathf.Cos(f) * radius, length, Mathf.Sin(f) * radius);
			Vector3 b = new Vector3(Mathf.Cos(f2) * radius, length, Mathf.Sin(f2) * radius);
			float num = (float)i / (float)sides;
			float num2 = (float)(i + 1) / (float)sides;
			AddTriangle(mat, Vector3.zero, b, c, new Vector2((num + num2) * 0.5f, 0f), new Vector2(num2, 1f), new Vector2(num, 1f));
		}
	}

	public Mesh ToMesh(string name, out Material[] materials)
	{
		Mesh mesh = new Mesh
		{
			name = name
		};
		if (_verts.Count > 65000)
		{
			mesh.indexFormat = IndexFormat.UInt32;
		}
		mesh.SetVertices(_verts);
		mesh.SetNormals(_normals);
		mesh.SetUVs(0, _uvs);
		mesh.subMeshCount = _order.Count;
		materials = new Material[_order.Count];
		for (int i = 0; i < _order.Count; i++)
		{
			mesh.SetTriangles(_tris[_order[i]], i, calculateBounds: false);
			materials[i] = _order[i];
		}
		mesh.RecalculateBounds();
		mesh.RecalculateTangents();
		return mesh;
	}

	public GameObject Build(string name, Transform parent, Vector3 worldPosition)
	{
		if (IsEmpty)
		{
			return null;
		}
		for (int i = 0; i < _verts.Count; i++)
		{
			_verts[i] -= worldPosition;
		}
		Material[] materials;
		Mesh sharedMesh = ToMesh(name, out materials);
		GameObject gameObject = new GameObject(name);
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.position = worldPosition;
		gameObject.AddComponent<MeshFilter>().sharedMesh = sharedMesh;
		gameObject.AddComponent<MeshRenderer>().sharedMaterials = materials;
		Clear();
		return gameObject;
	}
}
