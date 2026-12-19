using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity;

public class CityCollisionBuilder
{
	private readonly List<Vector3> _v = new List<Vector3>(512);

	private readonly List<int> _t = new List<int>(1024);

	public bool IsEmpty => _v.Count == 0;

	public void Clear()
	{
		_v.Clear();
		_t.Clear();
	}

	public void AddBox(Vector3 center, Vector3 size, float yRotation = 0f)
	{
		if (!(size.x <= 0f) && !(size.y <= 0f) && !(size.z <= 0f))
		{
			Quaternion quaternion = Quaternion.Euler(0f, yRotation, 0f);
			Vector3 vector = size * 0.5f;
			int count = _v.Count;
			for (int i = 0; i < 8; i++)
			{
				Vector3 vector2 = new Vector3(((i & 1) == 0) ? (0f - vector.x) : vector.x, ((i & 2) == 0) ? (0f - vector.y) : vector.y, ((i & 4) == 0) ? (0f - vector.z) : vector.z);
				_v.Add(center + quaternion * vector2);
			}
			Quad(count, count + 2, count + 3, count + 1);
			Quad(count + 4, count + 5, count + 7, count + 6);
			Quad(count, count + 4, count + 6, count + 2);
			Quad(count + 1, count + 3, count + 7, count + 5);
			Quad(count, count + 1, count + 5, count + 4);
			Quad(count + 2, count + 6, count + 7, count + 3);
		}
	}

	public void AddPole(Vector3 foot, float height, float thickness)
	{
		AddBox(foot + Vector3.up * (height * 0.5f), new Vector3(thickness, height, thickness));
	}

	public void AddPrism(Vector3 baseCenter, float radius, float height, int sides = 8)
	{
		sides = Mathf.Clamp(sides, 3, 24);
		int count = _v.Count;
		for (int i = 0; i < sides; i++)
		{
			float f = (float)i * MathF.PI * 2f / (float)sides;
			Vector3 vector = new Vector3(Mathf.Cos(f) * radius, 0f, Mathf.Sin(f) * radius);
			_v.Add(baseCenter + vector);
			_v.Add(baseCenter + vector + Vector3.up * height);
		}
		for (int j = 0; j < sides; j++)
		{
			int num = count + j * 2;
			int num2 = count + (j + 1) % sides * 2;
			Quad(num, num + 1, num2 + 1, num2);
		}
		int count2 = _v.Count;
		_v.Add(baseCenter);
		int count3 = _v.Count;
		_v.Add(baseCenter + Vector3.up * height);
		for (int k = 0; k < sides; k++)
		{
			int num3 = count + k * 2;
			int num4 = count + (k + 1) % sides * 2;
			_t.Add(count2);
			_t.Add(num3);
			_t.Add(num4);
			_t.Add(count3);
			_t.Add(num4 + 1);
			_t.Add(num3 + 1);
		}
	}

	public void AddExtrusion(Vector3[] section, Vector3 along)
	{
		int num = section.Length;
		if (num >= 3)
		{
			int count = _v.Count;
			Vector3 zero = Vector3.zero;
			for (int i = 0; i < num; i++)
			{
				_v.Add(section[i]);
				zero += section[i];
			}
			for (int j = 0; j < num; j++)
			{
				_v.Add(section[j] + along);
			}
			zero = zero / num + along * 0.5f;
			for (int k = 0; k < num; k++)
			{
				int num2 = count + k;
				int num3 = count + (k + 1) % num;
				Tri(num2, num3, num3 + num, zero);
				Tri(num2, num3 + num, num2 + num, zero);
			}
			for (int l = 1; l < num - 1; l++)
			{
				Tri(count, count + l, count + l + 1, zero);
				Tri(count + num, count + num + l, count + num + l + 1, zero);
			}
		}
	}

	private void Tri(int a, int b, int c, Vector3 inside)
	{
		Vector3 vector = _v[a];
		Vector3 vector2 = _v[b];
		Vector3 vector3 = _v[c];
		if (Vector3.Dot(Vector3.Cross(vector2 - vector, vector3 - vector), (vector + vector2 + vector3) / 3f - inside) >= 0f)
		{
			_t.Add(a);
			_t.Add(b);
			_t.Add(c);
		}
		else
		{
			_t.Add(a);
			_t.Add(c);
			_t.Add(b);
		}
	}

	private void Quad(int a, int b, int c, int d)
	{
		_t.Add(a);
		_t.Add(b);
		_t.Add(c);
		_t.Add(a);
		_t.Add(c);
		_t.Add(d);
	}

	public Mesh Apply(GameObject go, Vector3 pivot, string name)
	{
		if (go == null || IsEmpty)
		{
			Clear();
			return null;
		}
		Vector3[] array = new Vector3[_v.Count];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = _v[i] - pivot;
		}
		Mesh mesh = new Mesh
		{
			name = name + " Collision"
		};
		if (array.Length > 65000)
		{
			mesh.indexFormat = IndexFormat.UInt32;
		}
		mesh.vertices = array;
		mesh.SetTriangles(_t, 0, calculateBounds: true);
		go.AddComponent<MeshCollider>().sharedMesh = mesh;
		Clear();
		return mesh;
	}
}
