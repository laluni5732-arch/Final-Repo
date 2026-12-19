using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameHUD;

public sealed class ItemMeshBuilder
{
	private readonly List<Vector3> _v = new List<Vector3>(2048);

	private readonly List<Vector3> _n = new List<Vector3>(2048);

	private readonly List<Vector2> _uv = new List<Vector2>(2048);

	private readonly Dictionary<int, List<int>> _tris = new Dictionary<int, List<int>>();

	private readonly List<int> _order = new List<int>();

	private readonly Stack<Matrix4x4> _stack = new Stack<Matrix4x4>();

	private Matrix4x4 _m = Matrix4x4.identity;

	private Matrix4x4 _nm = Matrix4x4.identity;

	public int VertexCount => _v.Count;

	public bool IsEmpty => _v.Count == 0;

	public void Push(Vector3 pos, Quaternion rot, Vector3 scale)
	{
		_stack.Push(_m);
		_m *= Matrix4x4.TRS(pos, rot, scale);
		_nm = _m.inverse.transpose;
	}

	public void Push(Vector3 pos, Quaternion rot)
	{
		Push(pos, rot, Vector3.one);
	}

	public void Pop()
	{
		_m = ((_stack.Count > 0) ? _stack.Pop() : Matrix4x4.identity);
		_nm = _m.inverse.transpose;
	}

	private int V(Vector3 p, Vector3 n)
	{
		Vector3 item = _m.MultiplyPoint3x4(p);
		Vector3 normalized = _nm.MultiplyVector(n).normalized;
		_v.Add(item);
		_n.Add(normalized);
		float num = Mathf.Abs(normalized.x);
		float num2 = Mathf.Abs(normalized.y);
		float num3 = Mathf.Abs(normalized.z);
		_uv.Add((num >= num2 && num >= num3) ? (new Vector2(item.z, item.y) * 12f) : ((num2 >= num3) ? (new Vector2(item.x, item.z) * 12f) : (new Vector2(item.x, item.y) * 12f)));
		return _v.Count - 1;
	}

	private List<int> T(int slot)
	{
		if (!_tris.TryGetValue(slot, out var value))
		{
			value = new List<int>(256);
			_tris[slot] = value;
			_order.Add(slot);
		}
		return value;
	}

	private void Tri(int slot, int a, int b, int c, Vector3 outward)
	{
		Vector3 vector = _v[a];
		Vector3 lhs = Vector3.Cross(_v[b] - vector, _v[c] - vector);
		if (!(lhs.sqrMagnitude < 1E-16f))
		{
			List<int> list = T(slot);
			if (Vector3.Dot(lhs, outward) >= 0f)
			{
				list.Add(a);
				list.Add(b);
				list.Add(c);
			}
			else
			{
				list.Add(a);
				list.Add(c);
				list.Add(b);
			}
		}
	}

	public void Face(int slot, IList<Vector3> poly, Vector3 normal)
	{
		int count = poly.Count;
		if (count < 3)
		{
			return;
		}
		int[] array = new int[count];
		for (int i = 0; i < count; i++)
		{
			array[i] = V(poly[i], normal);
		}
		Vector3 normalized = _nm.MultiplyVector(normal).normalized;
		switch (count)
		{
		case 3:
			Tri(slot, array[0], array[1], array[2], normalized);
			return;
		case 4:
			Tri(slot, array[0], array[1], array[2], normalized);
			Tri(slot, array[0], array[2], array[3], normalized);
			return;
		}
		Vector3 normalized2 = Vector3.Cross(normal, (Mathf.Abs(normal.y) < 0.9f) ? Vector3.up : Vector3.right).normalized;
		Vector3 rhs = Vector3.Cross(normal, normalized2);
		Vector2[] array2 = new Vector2[count];
		for (int j = 0; j < count; j++)
		{
			array2[j] = new Vector2(Vector3.Dot(poly[j], normalized2), Vector3.Dot(poly[j], rhs));
		}
		List<int> list = new List<int>(count);
		for (int k = 0; k < count; k++)
		{
			list.Add(k);
		}
		if (Area(array2) < 0f)
		{
			list.Reverse();
		}
		int num = count * count;
		while (list.Count > 3 && num-- > 0)
		{
			bool flag = false;
			for (int l = 0; l < list.Count; l++)
			{
				int num2 = list[(l + list.Count - 1) % list.Count];
				int num3 = list[l];
				int num4 = list[(l + 1) % list.Count];
				Vector2 vector = array2[num2];
				Vector2 vector2 = array2[num3];
				Vector2 vector3 = array2[num4];
				if (Cross(vector2 - vector, vector3 - vector2) <= 1E-12f)
				{
					continue;
				}
				bool flag2 = false;
				foreach (int item in list)
				{
					if (item != num2 && item != num3 && item != num4 && InTri(array2[item], vector, vector2, vector3))
					{
						flag2 = true;
						break;
					}
				}
				if (!flag2)
				{
					Tri(slot, array[num2], array[num3], array[num4], normalized);
					list.RemoveAt(l);
					flag = true;
					break;
				}
			}
			if (!flag)
			{
				break;
			}
		}
		for (int m = 1; m + 1 < list.Count; m++)
		{
			Tri(slot, array[list[0]], array[list[m]], array[list[m + 1]], normalized);
		}
	}

	private static float Cross(Vector2 a, Vector2 b)
	{
		return a.x * b.y - a.y * b.x;
	}

	private static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
	{
		float num = Cross(b - a, p - a);
		float num2 = Cross(c - b, p - b);
		float num3 = Cross(a - c, p - c);
		if (num > 0f && num2 > 0f)
		{
			return num3 > 0f;
		}
		return false;
	}

	private static float Area(IList<Vector2> p)
	{
		float num = 0f;
		for (int i = 0; i < p.Count; i++)
		{
			Vector2 vector = p[i];
			Vector2 vector2 = p[(i + 1) % p.Count];
			num += vector.x * vector2.y - vector2.x * vector.y;
		}
		return num * 0.5f;
	}

	public void Extrude(int slot, IList<Vector2> zy, float x0, float x1, float bevel, int capSlot = -1)
	{
		if (capSlot < 0)
		{
			capSlot = slot;
		}
		List<Vector2> list = new List<Vector2>(zy);
		for (int num = list.Count - 1; num > 0; num--)
		{
			if ((list[num] - list[num - 1]).sqrMagnitude < 1E-12f)
			{
				list.RemoveAt(num);
			}
		}
		if (list.Count < 3)
		{
			return;
		}
		if (Area(list) < 0f)
		{
			list.Reverse();
		}
		int count = list.Count;
		float num2 = Mathf.Clamp(bevel, 0f, (x1 - x0) * 0.45f);
		List<Vector2> list2 = ((num2 > 0f) ? Inset(list, num2) : list);
		float x2 = x0 + num2;
		float x3 = x1 - num2;
		Vector3[] array = new Vector3[4];
		for (int i = 0; i < count; i++)
		{
			int index = (i + 1) % count;
			Vector2 vector = list[index] - list[i];
			if (!(vector.sqrMagnitude < 1E-12f))
			{
				Vector3 normalized = new Vector3(0f, 0f - vector.x, vector.y).normalized;
				array[0] = Pt(x2, list[i]);
				array[1] = Pt(x3, list[i]);
				array[2] = Pt(x3, list[index]);
				array[3] = Pt(x2, list[index]);
				Face(slot, array, normalized);
				if (num2 > 0f)
				{
					array[0] = Pt(x3, list[i]);
					array[1] = Pt(x1, list2[i]);
					array[2] = Pt(x1, list2[index]);
					array[3] = Pt(x3, list[index]);
					Face(slot, array, (normalized + Vector3.right).normalized);
					array[0] = Pt(x2, list[i]);
					array[1] = Pt(x0, list2[i]);
					array[2] = Pt(x0, list2[index]);
					array[3] = Pt(x2, list[index]);
					Face(slot, array, (normalized + Vector3.left).normalized);
				}
			}
		}
		Vector3[] array2 = new Vector3[count];
		for (int j = 0; j < count; j++)
		{
			array2[j] = Pt(x1, list2[j]);
		}
		Face(capSlot, array2, Vector3.right);
		for (int k = 0; k < count; k++)
		{
			array2[k] = Pt(x0, list2[k]);
		}
		Face(capSlot, array2, Vector3.left);
		static Vector3 Pt(float x4, Vector2 p)
		{
			return new Vector3(x4, p.y, p.x);
		}
	}

	private static List<Vector2> Inset(List<Vector2> P, float d)
	{
		int count = P.Count;
		List<Vector2> list = new List<Vector2>(count);
		for (int i = 0; i < count; i++)
		{
			Vector2 vector = P[(i + count - 1) % count];
			Vector2 vector2 = P[i];
			Vector2 vector3 = P[(i + 1) % count];
			Vector2 normalized = (vector2 - vector).normalized;
			Vector2 normalized2 = (vector3 - vector2).normalized;
			Vector2 vector4 = new Vector2(0f - normalized.y, normalized.x);
			Vector2 vector5 = new Vector2(0f - normalized2.y, normalized2.x);
			float num = 1f + Vector2.Dot(vector4, vector5);
			Vector2 vector6 = ((num < 0.08f) ? (vector4 * d) : ((vector4 + vector5) / num * d));
			if (vector6.magnitude > d * 2.5f)
			{
				vector6 = vector6.normalized * d * 2.5f;
			}
			list.Add(vector2 + vector6);
		}
		return list;
	}

	public void Box(int slot, Vector3 c, Vector3 size, float bevel = 0f, Quaternion? rot = null)
	{
		Vector3 vector = size * 0.5f;
		float num = Mathf.Clamp(bevel, 0f, Mathf.Min(vector.y, vector.z) * 0.9f);
		Push(c, rot ?? Quaternion.identity);
		if (num <= 0f)
		{
			Extrude(slot, new Vector2[4]
			{
				new Vector2(0f - vector.z, 0f - vector.y),
				new Vector2(vector.z, 0f - vector.y),
				new Vector2(vector.z, vector.y),
				new Vector2(0f - vector.z, vector.y)
			}, 0f - vector.x, vector.x, Mathf.Min(bevel, vector.x));
		}
		else
		{
			Extrude(slot, new Vector2[8]
			{
				new Vector2(0f - vector.z + num, 0f - vector.y),
				new Vector2(vector.z - num, 0f - vector.y),
				new Vector2(vector.z, 0f - vector.y + num),
				new Vector2(vector.z, vector.y - num),
				new Vector2(vector.z - num, vector.y),
				new Vector2(0f - vector.z + num, vector.y),
				new Vector2(0f - vector.z, vector.y - num),
				new Vector2(0f - vector.z, 0f - vector.y + num)
			}, 0f - vector.x, vector.x, Mathf.Min(num, vector.x * 0.9f));
		}
		Pop();
	}

	private static void Basis(Vector3 axis, out Vector3 u, out Vector3 w)
	{
		u = Vector3.Cross(axis, (Mathf.Abs(axis.y) < 0.95f) ? Vector3.up : Vector3.right).normalized;
		w = Vector3.Cross(axis, u).normalized;
	}

	public void Cyl(int slot, Vector3 a, Vector3 b, float r, int sides = 16, bool capA = true, bool capB = true, float bevel = 0f, float rB = -1f, int capSlot = -1)
	{
		if (rB < 0f)
		{
			rB = r;
		}
		if (capSlot < 0)
		{
			capSlot = slot;
		}
		Vector3 vector = b - a;
		float magnitude = vector.magnitude;
		if (!(magnitude < 1E-06f))
		{
			vector /= magnitude;
			Basis(vector, out var u, out var w);
			float num = Mathf.Min(bevel, magnitude * 0.3f, Mathf.Min(r, rB) * 0.5f);
			float num2 = (capA ? num : 0f);
			float num3 = (capB ? num : 0f);
			Vector3 vector2 = a + vector * num2;
			Vector3 vector3 = b - vector * num3;
			float num4 = (r - rB) / magnitude;
			int[] array = new int[sides + 1];
			int[] array2 = new int[sides + 1];
			for (int i = 0; i <= sides; i++)
			{
				float f = (float)i / (float)sides * MathF.PI * 2f;
				Vector3 vector4 = u * Mathf.Cos(f) + w * Mathf.Sin(f);
				Vector3 normalized = (vector4 + vector * num4).normalized;
				array[i] = V(vector2 + vector4 * r, normalized);
				array2[i] = V(vector3 + vector4 * rB, normalized);
			}
			Vector3 zero = Vector3.zero;
			for (int j = 0; j < sides; j++)
			{
				float f2 = ((float)j + 0.5f) / (float)sides * MathF.PI * 2f;
				zero = _nm.MultiplyVector(u * Mathf.Cos(f2) + w * Mathf.Sin(f2));
				Tri(slot, array[j], array2[j], array2[j + 1], zero);
				Tri(slot, array[j], array2[j + 1], array[j + 1], zero);
			}
			if (capA)
			{
				CapRing(capSlot, a, vector2, -vector, u, w, r, r - num2, sides, num2 > 0f);
			}
			if (capB)
			{
				CapRing(capSlot, b, vector3, vector, u, w, rB, rB - num3, sides, num3 > 0f);
			}
		}
	}

	private void CapRing(int slot, Vector3 capCentre, Vector3 ringCentre, Vector3 outward, Vector3 u, Vector3 w, float r, float rIn, int sides, bool chamfer)
	{
		int[] array = new int[sides + 1];
		int[] array2 = new int[sides + 1];
		for (int i = 0; i <= sides; i++)
		{
			float f = (float)i / (float)sides * MathF.PI * 2f;
			Vector3 vector = u * Mathf.Cos(f) + w * Mathf.Sin(f);
			if (chamfer)
			{
				Vector3 normalized = (vector + outward).normalized;
				array[i] = V(ringCentre + vector * r, normalized);
				array2[i] = V(capCentre + vector * rIn, normalized);
			}
		}
		Vector3 outward2 = _nm.MultiplyVector(outward);
		if (chamfer)
		{
			for (int j = 0; j < sides; j++)
			{
				float f2 = ((float)j + 0.5f) / (float)sides * MathF.PI * 2f;
				Vector3 outward3 = _nm.MultiplyVector((u * Mathf.Cos(f2) + w * Mathf.Sin(f2) + outward).normalized);
				Tri(slot, array[j], array2[j], array2[j + 1], outward3);
				Tri(slot, array[j], array2[j + 1], array[j + 1], outward3);
			}
		}
		Vector3[] array3 = new Vector3[sides];
		for (int k = 0; k < sides; k++)
		{
			float f3 = (float)k / (float)sides * MathF.PI * 2f;
			array3[k] = capCentre + (u * Mathf.Cos(f3) + w * Mathf.Sin(f3)) * (chamfer ? rIn : r);
		}
		int a = V(capCentre, outward);
		int[] array4 = new int[sides];
		for (int l = 0; l < sides; l++)
		{
			array4[l] = V(array3[l], outward);
		}
		for (int m = 0; m < sides; m++)
		{
			Tri(slot, a, array4[m], array4[(m + 1) % sides], outward2);
		}
	}

	public void Tube(int slot, int boreSlot, Vector3 a, Vector3 b, float rOut, float rIn, int sides = 18, float boreDepth = 0.02f)
	{
		Cyl(slot, a, b, rOut, sides, capA: true, capB: false);
		Vector3 normalized = (b - a).normalized;
		Basis(normalized, out var u, out var w);
		Vector3 outward = _nm.MultiplyVector(normalized);
		int[] array = new int[sides + 1];
		int[] array2 = new int[sides + 1];
		for (int i = 0; i <= sides; i++)
		{
			float f = (float)i / (float)sides * MathF.PI * 2f;
			Vector3 vector = u * Mathf.Cos(f) + w * Mathf.Sin(f);
			array[i] = V(b + vector * rOut, normalized);
			array2[i] = V(b + vector * rIn, normalized);
		}
		for (int j = 0; j < sides; j++)
		{
			Tri(slot, array[j], array2[j], array2[j + 1], outward);
			Tri(slot, array[j], array2[j + 1], array[j + 1], outward);
		}
		Vector3 vector2 = b - normalized * boreDepth;
		int[] array3 = new int[sides + 1];
		int[] array4 = new int[sides + 1];
		for (int k = 0; k <= sides; k++)
		{
			float f2 = (float)k / (float)sides * MathF.PI * 2f;
			Vector3 vector3 = u * Mathf.Cos(f2) + w * Mathf.Sin(f2);
			array3[k] = V(b + vector3 * rIn, -vector3);
			array4[k] = V(vector2 + vector3 * rIn, -vector3);
		}
		for (int l = 0; l < sides; l++)
		{
			float f3 = ((float)l + 0.5f) / (float)sides * MathF.PI * 2f;
			Vector3 outward2 = _nm.MultiplyVector(-(u * Mathf.Cos(f3) + w * Mathf.Sin(f3)));
			Tri(boreSlot, array3[l], array4[l], array4[l + 1], outward2);
			Tri(boreSlot, array3[l], array4[l + 1], array3[l + 1], outward2);
		}
		Vector3[] array5 = new Vector3[sides];
		for (int m = 0; m < sides; m++)
		{
			float f4 = (float)m / (float)sides * MathF.PI * 2f;
			array5[m] = vector2 + (u * Mathf.Cos(f4) + w * Mathf.Sin(f4)) * rIn;
		}
		Face(boreSlot, array5, normalized);
	}

	public void Lathe(int slot, Vector3 a, Vector3 b, IList<Vector2> profile, int sides = 16, bool capStart = true, bool capEnd = true)
	{
		Vector3 normalized = (b - a).normalized;
		Basis(normalized, out var u, out var w);
		for (int i = 0; i < profile.Count - 1; i++)
		{
			Vector2 vector = profile[i];
			Vector2 vector2 = profile[i + 1];
			Vector2 vector3 = vector2 - vector;
			if (!(vector3.sqrMagnitude < 1E-12f))
			{
				Vector2 vector4 = new Vector2(0f - vector3.y, vector3.x).normalized;
				if (vector4.y < 0f)
				{
					vector4 = -vector4;
				}
				int[] array = new int[sides + 1];
				int[] array2 = new int[sides + 1];
				for (int j = 0; j <= sides; j++)
				{
					float f = (float)j / (float)sides * MathF.PI * 2f;
					Vector3 vector5 = u * Mathf.Cos(f) + w * Mathf.Sin(f);
					Vector3 normalized2 = (vector5 * vector4.y + normalized * vector4.x).normalized;
					array[j] = V(a + normalized * vector.x + vector5 * vector.y, normalized2);
					array2[j] = V(a + normalized * vector2.x + vector5 * vector2.y, normalized2);
				}
				for (int k = 0; k < sides; k++)
				{
					float f2 = ((float)k + 0.5f) / (float)sides * MathF.PI * 2f;
					Vector3 vector6 = u * Mathf.Cos(f2) + w * Mathf.Sin(f2);
					Vector3 outward = _nm.MultiplyVector((vector6 * vector4.y + normalized * vector4.x).normalized);
					Tri(slot, array[k], array2[k], array2[k + 1], outward);
					Tri(slot, array[k], array2[k + 1], array[k + 1], outward);
				}
			}
		}
		if (capStart && profile[0].y > 0.0001f)
		{
			Disc(slot, a + normalized * profile[0].x, -normalized, u, w, profile[0].y, sides);
		}
		Vector2 vector7 = profile[profile.Count - 1];
		if (capEnd && vector7.y > 0.0001f)
		{
			Disc(slot, a + normalized * vector7.x, normalized, u, w, vector7.y, sides);
		}
	}

	private void Disc(int slot, Vector3 c, Vector3 n, Vector3 u, Vector3 w, float r, int sides)
	{
		Vector3[] array = new Vector3[sides];
		for (int i = 0; i < sides; i++)
		{
			float f = (float)i / (float)sides * MathF.PI * 2f;
			array[i] = c + (u * Mathf.Cos(f) + w * Mathf.Sin(f)) * r;
		}
		Face(slot, array, n);
	}

	public void Torus(int slot, Vector3 c, Vector3 axis, float radius, float tube, int seg = 28, int sides = 8, float arcDeg = 360f, float startDeg = 0f)
	{
		axis.Normalize();
		Basis(axis, out var u, out var w);
		int[,] array = new int[seg + 1, sides + 1];
		for (int i = 0; i <= seg; i++)
		{
			float f = (startDeg + arcDeg * (float)i / (float)seg) * (MathF.PI / 180f);
			Vector3 vector = u * Mathf.Cos(f) + w * Mathf.Sin(f);
			Vector3 vector2 = c + vector * radius;
			for (int j = 0; j <= sides; j++)
			{
				float f2 = (float)j / (float)sides * MathF.PI * 2f;
				Vector3 vector3 = vector * Mathf.Cos(f2) + axis * Mathf.Sin(f2);
				array[i, j] = V(vector2 + vector3 * tube, vector3);
			}
		}
		for (int k = 0; k < seg; k++)
		{
			for (int l = 0; l < sides; l++)
			{
				float f3 = (startDeg + arcDeg * ((float)k + 0.5f) / (float)seg) * (MathF.PI / 180f);
				float f4 = ((float)l + 0.5f) / (float)sides * MathF.PI * 2f;
				Vector3 vector4 = u * Mathf.Cos(f3) + w * Mathf.Sin(f3);
				Vector3 outward = _nm.MultiplyVector(vector4 * Mathf.Cos(f4) + axis * Mathf.Sin(f4));
				Tri(slot, array[k, l], array[k + 1, l], array[k + 1, l + 1], outward);
				Tri(slot, array[k, l], array[k + 1, l + 1], array[k, l + 1], outward);
			}
		}
	}

	public Mesh ToMesh(string name, out int[] slots)
	{
		Mesh mesh = new Mesh
		{
			name = name,
			hideFlags = HideFlags.DontSave
		};
		if (_v.Count > 65000)
		{
			mesh.indexFormat = IndexFormat.UInt32;
		}
		mesh.SetVertices(_v);
		mesh.SetNormals(_n);
		mesh.SetUVs(0, _uv);
		mesh.subMeshCount = _order.Count;
		slots = new int[_order.Count];
		for (int i = 0; i < _order.Count; i++)
		{
			mesh.SetTriangles(_tris[_order[i]], i, calculateBounds: false);
			slots[i] = _order[i];
		}
		mesh.RecalculateBounds();
		mesh.RecalculateTangents();
		return mesh;
	}
}
