using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity;

public static class CityHoverCarFactory
{
	public enum Kind
	{
		Sedan,
		Sports,
		Suv,
		Hover
	}

	public struct Materials
	{
		public Material paint;

		public Material glass;

		public Material trim;

		public Material tire;

		public Material headlight;

		public Material taillight;

		public Material glow;
	}

	private class Spec
	{
		public float L;

		public float W;

		public float bottom;

		public float clearanceEnds;

		public float beltFront;

		public float belt;

		public float beltRear;

		public float roof;

		public float gStart;

		public float gWindTop;

		public float gRoofEnd;

		public float gEnd;

		public float sideN;

		public float glassTaper;

		public bool wheels = true;

		public float wheelR = 0.34f;

		public float wheelW = 0.24f;

		public float yOffset;
	}

	private class SmoothBuilder
	{
		public readonly List<Vector3> v = new List<Vector3>();

		public readonly List<Vector2> uv = new List<Vector2>();

		public readonly Dictionary<Material, List<int>> tris = new Dictionary<Material, List<int>>();

		public readonly List<Material> order = new List<Material>();

		public List<int> T(Material m)
		{
			if (!tris.TryGetValue(m, out var value))
			{
				value = new List<int>();
				tris[m] = value;
				order.Add(m);
			}
			return value;
		}

		public int Add(Vector3 p, Vector2 u)
		{
			v.Add(p);
			uv.Add(u);
			return v.Count - 1;
		}

		public void Quad(Material m, int a, int b, int c, int d)
		{
			List<int> list = T(m);
			list.Add(a);
			list.Add(c);
			list.Add(b);
			list.Add(a);
			list.Add(d);
			list.Add(c);
		}

		public void Tri(Material m, int a, int b, int c)
		{
			List<int> list = T(m);
			list.Add(a);
			list.Add(c);
			list.Add(b);
		}
	}

	private static Spec SpecFor(Kind k)
	{
		return k switch
		{
			Kind.Sports => new Spec
			{
				L = 4.5f,
				W = 1.94f,
				bottom = 0.15f,
				clearanceEnds = 0.08f,
				beltFront = 0.52f,
				belt = 0.78f,
				beltRear = 0.82f,
				roof = 1.2f,
				gStart = 0.34f,
				gWindTop = 0.52f,
				gRoofEnd = 0.6f,
				gEnd = 0.86f,
				sideN = 4.5f,
				glassTaper = 0.68f,
				wheelR = 0.34f
			}, 
			Kind.Suv => new Spec
			{
				L = 4.9f,
				W = 1.98f,
				bottom = 0.3f,
				clearanceEnds = 0.12f,
				beltFront = 0.9f,
				belt = 1.08f,
				beltRear = 1.08f,
				roof = 1.85f,
				gStart = 0.22f,
				gWindTop = 0.33f,
				gRoofEnd = 0.9f,
				gEnd = 0.955f,
				sideN = 7f,
				glassTaper = 0.86f,
				wheelR = 0.38f,
				wheelW = 0.27f
			}, 
			Kind.Hover => new Spec
			{
				L = 4.8f,
				W = 2f,
				bottom = -0.34f,
				clearanceEnds = 0.1f,
				beltFront = -0.02f,
				belt = 0.12f,
				beltRear = 0.16f,
				roof = 0.62f,
				gStart = 0.3f,
				gWindTop = 0.48f,
				gRoofEnd = 0.62f,
				gEnd = 0.8f,
				sideN = 4f,
				glassTaper = 0.62f,
				wheels = false
			}, 
			_ => new Spec
			{
				L = 4.7f,
				W = 1.86f,
				bottom = 0.22f,
				clearanceEnds = 0.12f,
				beltFront = 0.68f,
				belt = 0.92f,
				beltRear = 0.9f,
				roof = 1.43f,
				gStart = 0.3f,
				gWindTop = 0.45f,
				gRoofEnd = 0.65f,
				gEnd = 0.8f,
				sideN = 5f,
				glassTaper = 0.74f
			}, 
		};
	}

	private static float Sgn(float x)
	{
		if (!(x < 0f))
		{
			return 1f;
		}
		return -1f;
	}

	private static float Pow(float x, float e)
	{
		return Mathf.Pow(Mathf.Abs(x), e);
	}

	private static float HalfWidth(Spec s, float t)
	{
		float num = Mathf.Abs(2f * t - 1f);
		if (num < 0.8f)
		{
			return s.W * 0.5f;
		}
		float num2 = (num - 0.8f) / 0.2f;
		return s.W * 0.5f * Mathf.Sqrt(Mathf.Max(0.02f, 1f - num2 * num2 * 0.92f));
	}

	private static float Bottom(Spec s, float t)
	{
		return s.bottom + s.clearanceEnds * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1f, Mathf.Abs(2f * t - 1f)));
	}

	private static float Belt(Spec s, float t)
	{
		if (t < s.gStart)
		{
			return Mathf.Lerp(s.beltFront, s.belt, Mathf.SmoothStep(0f, 1f, t / s.gStart));
		}
		if (t > s.gEnd)
		{
			return Mathf.Lerp(s.belt, s.beltRear, Mathf.SmoothStep(0f, 1f, (t - s.gEnd) / (1f - s.gEnd)));
		}
		return s.belt;
	}

	private static float Roof(Spec s, float t)
	{
		float num = Belt(s, t);
		if (t <= s.gStart || t >= s.gEnd)
		{
			return num;
		}
		if (t < s.gWindTop)
		{
			return Mathf.Lerp(num, s.roof, Mathf.SmoothStep(0f, 1f, (t - s.gStart) / (s.gWindTop - s.gStart)));
		}
		if (t < s.gRoofEnd)
		{
			return s.roof;
		}
		return Mathf.Lerp(s.roof, num, Mathf.SmoothStep(0f, 1f, (t - s.gRoofEnd) / (s.gEnd - s.gRoofEnd)));
	}

	private static Vector3 Body(Spec s, float t, float phi)
	{
		float num = HalfWidth(s, t);
		float num2 = Bottom(s, t);
		float num3 = Belt(s, t);
		float num4 = (num2 + num3) * 0.5f;
		float num5 = (num3 - num2) * 0.5f;
		float x = Mathf.Cos(phi);
		float x2 = Mathf.Sin(phi);
		float e = 2f / s.sideN;
		return new Vector3(num * Sgn(x) * Pow(x, e), num4 + num5 * Sgn(x2) * Pow(x2, e), s.L * 0.5f - t * s.L);
	}

	private static Vector3 Cabin(Spec s, float t, float phi)
	{
		float num = Belt(s, t) - 0.04f;
		float num2 = Mathf.Max(Roof(s, t), num + 0.005f);
		float num3 = HalfWidth(s, t) * 0.92f;
		float x = Mathf.Cos(phi);
		float x2 = Mathf.Sin(phi);
		float num4 = num + (num2 - num) * Pow(x2, 0.5f);
		return new Vector3(num3 * Mathf.Lerp(t: Mathf.InverseLerp(num, s.roof, num4), a: 1f, b: s.glassTaper) * Sgn(x) * Pow(x, 0.5f), num4, s.L * 0.5f - t * s.L);
	}

	public static Mesh Build(Kind kind, Materials m, out Material[] materials)
	{
		Spec s = SpecFor(kind);
		SmoothBuilder sb = new SmoothBuilder();
		float num = 0.004f;
		float num2 = 0.996f;
		int[,] array = new int[37, 40];
		for (int i = 0; i <= 36; i++)
		{
			float num3 = Mathf.Lerp(num, num2, (float)i / 36f);
			for (int j = 0; j < 40; j++)
			{
				float phi = (float)j * MathF.PI * 2f / 40f;
				array[i, j] = sb.Add(Body(s, num3, phi), new Vector2((float)j / 40f, num3));
			}
		}
		for (int k = 0; k < 36; k++)
		{
			for (int l = 0; l < 40; l++)
			{
				int num4 = (l + 1) % 40;
				sb.Quad(m.paint, array[k, l], array[k, num4], array[k + 1, num4], array[k + 1, l]);
			}
		}
		for (int n = 0; n < 2; n++)
		{
			float t = ((n == 0) ? num : num2);
			Vector3 p = Body(s, t, 0f);
			p.x = 0f;
			p.y = (Bottom(s, t) + Belt(s, t)) * 0.5f;
			int a = sb.Add(p, new Vector2(0.5f, 0.5f));
			int[] array2 = new int[40];
			for (int num5 = 0; num5 < 40; num5++)
			{
				array2[num5] = sb.Add(Body(s, t, (float)num5 * MathF.PI * 2f / 40f), Vector2.zero);
			}
			for (int num6 = 0; num6 < 40; num6++)
			{
				int num7 = (num6 + 1) % 40;
				if (n == 0)
				{
					sb.Tri(m.paint, a, array2[num7], array2[num6]);
				}
				else
				{
					sb.Tri(m.paint, a, array2[num6], array2[num7]);
				}
			}
		}
		int[,] array3 = new int[29, 17];
		for (int num8 = 0; num8 <= 28; num8++)
		{
			float num9 = Mathf.Lerp(s.gStart, s.gEnd, (float)num8 / 28f);
			for (int num10 = 0; num10 <= 16; num10++)
			{
				array3[num8, num10] = sb.Add(Cabin(s, num9, (float)num10 * MathF.PI / 16f), new Vector2((float)num10 / 16f, num9));
			}
		}
		float num11 = (s.gWindTop + s.gRoofEnd) * 0.5f;
		for (int num12 = 0; num12 < 28; num12++)
		{
			float num13 = Mathf.Lerp(s.gStart, s.gEnd, ((float)num12 + 0.5f) / 28f);
			for (int num14 = 0; num14 < 16; num14++)
			{
				bool num15 = Mathf.Abs(((float)num14 + 0.5f) * MathF.PI / 16f - MathF.PI / 2f) < 0.62f;
				bool flag = num15 && num13 > s.gWindTop + 0.02f && num13 < s.gRoofEnd - 0.01f;
				bool flag2 = !num15 && (Mathf.Abs(num13 - num11) < 0.012f || num13 < s.gStart + 0.02f || num13 > s.gEnd - 0.03f);
				Material m2 = ((flag || flag2) ? m.paint : m.glass);
				sb.Quad(m2, array3[num12, num14], array3[num12, num14 + 1], array3[num12 + 1, num14 + 1], array3[num12 + 1, num14]);
			}
		}
		Band(m.headlight, 0.006f, 0.075f, 0.22f, 0.42f, 0.006f);
		Band(m.headlight, 0.006f, 0.075f, 2.7215927f, 2.9215927f, 0.006f);
		Band(m.taillight, 0.93f, 0.994f, 0.18f, 0.4f, 0.006f);
		Band(m.taillight, 0.93f, 0.994f, 2.7415926f, 2.9615927f, 0.006f);
		float t2 = num2;
		Vector3 vector = Body(s, t2, 0.3f);
		Body(s, t2, 2.8415928f);
		float y = vector.y;
		float z = vector.z - 0.012f;
		float num16 = Mathf.Abs(vector.x) + 0.02f;
		int b = sb.Add(new Vector3(num16, y - 0.025f, z), Vector2.zero);
		int a2 = sb.Add(new Vector3(0f - num16, y - 0.025f, z), Vector2.zero);
		int d = sb.Add(new Vector3(0f - num16, y + 0.025f, z), Vector2.zero);
		int c = sb.Add(new Vector3(num16, y + 0.025f, z), Vector2.zero);
		sb.Quad(m.taillight, a2, b, c, d);
		Band(m.trim, 0.12f, 0.9f, 0.06f, 0.1f, 0.004f);
		Band(m.trim, 0.12f, 0.9f, 3.0415928f, 3.0815928f, 0.004f);
		if (s.wheels)
		{
			float num17 = s.L * 0.5f - s.L * 0.18f;
			float num18 = s.L * 0.5f - s.L * 0.8f;
			float num19 = s.W * 0.5f - s.wheelW * 0.5f - 0.02f;
			float[] array4 = new float[2] { num17, num18 };
			foreach (float z2 in array4)
			{
				for (int num21 = -1; num21 <= 1; num21 += 2)
				{
					Wheel(sb, new Vector3((float)num21 * num19, s.wheelR, z2), num21, s.wheelR, s.wheelW, m.tire, m.trim);
				}
			}
		}
		else if (m.glow != null)
		{
			for (int num22 = -1; num22 <= 1; num22 += 2)
			{
				Pod(sb, new Vector3((float)num22 * (s.W * 0.5f + 0.12f), -0.05f, -0.6f), 0.24f, 2.2f, m.trim, m.glow);
			}
			int a3 = sb.Add(new Vector3(-0.7f, s.bottom - 0.01f, 1.6f), Vector2.zero);
			int b2 = sb.Add(new Vector3(0.7f, s.bottom - 0.01f, 1.6f), Vector2.zero);
			int c2 = sb.Add(new Vector3(0.7f, s.bottom - 0.01f, -1.6f), Vector2.zero);
			int d2 = sb.Add(new Vector3(-0.7f, s.bottom - 0.01f, -1.6f), Vector2.zero);
			sb.Quad(m.glow, a3, b2, c2, d2);
		}
		Mesh mesh = new Mesh
		{
			name = "Car_" + kind
		};
		if (sb.v.Count > 65000)
		{
			mesh.indexFormat = IndexFormat.UInt32;
		}
		mesh.SetVertices(sb.v);
		mesh.SetUVs(0, sb.uv);
		mesh.subMeshCount = sb.order.Count;
		materials = new Material[sb.order.Count];
		for (int num23 = 0; num23 < sb.order.Count; num23++)
		{
			mesh.SetTriangles(sb.tris[sb.order[num23]], num23);
			materials[num23] = sb.order[num23];
		}
		mesh.RecalculateNormals();
		mesh.RecalculateTangents();
		mesh.RecalculateBounds();
		return mesh;
		void Band(Material mat, float ta, float tb, float pa, float pb, float lift)
		{
			int[,] array5 = new int[7, 5];
			for (int num24 = 0; num24 <= 6; num24++)
			{
				for (int num25 = 0; num25 <= 4; num25++)
				{
					float t3 = Mathf.Lerp(ta, tb, (float)num24 / 6f);
					float phi2 = Mathf.Lerp(pa, pb, (float)num25 / 4f);
					Vector3 vector2 = Body(s, t3, phi2);
					Vector3 vector3 = new Vector3(0f, (Bottom(s, t3) + Belt(s, t3)) * 0.5f, vector2.z);
					array5[num24, num25] = sb.Add(vector2 + (vector2 - vector3).normalized * lift, Vector2.zero);
				}
			}
			for (int num26 = 0; num26 < 6; num26++)
			{
				for (int num27 = 0; num27 < 4; num27++)
				{
					sb.Quad(mat, array5[num26, num27], array5[num26, num27 + 1], array5[num26 + 1, num27 + 1], array5[num26 + 1, num27]);
				}
			}
		}
	}

	private static void Wheel(SmoothBuilder sb, Vector3 c, int side, float r, float w, Material tire, Material rim)
	{
		float num = c.x + (float)side * w * 0.5f;
		float x = c.x - (float)side * w * 0.5f;
		int[] array = new int[24];
		int[] array2 = new int[24];
		for (int i = 0; i < 24; i++)
		{
			float f = (float)i * MathF.PI * 2f / 24f;
			Vector3 vector = new Vector3(0f, Mathf.Sin(f) * r, Mathf.Cos(f) * r);
			array[i] = sb.Add(new Vector3(x, c.y, c.z) + vector, Vector2.zero);
			array2[i] = sb.Add(new Vector3(num, c.y, c.z) + vector, Vector2.zero);
		}
		for (int j = 0; j < 24; j++)
		{
			int num2 = (j + 1) % 24;
			if (side > 0)
			{
				sb.Quad(tire, array[num2], array2[num2], array2[j], array[j]);
			}
			else
			{
				sb.Quad(tire, array[j], array2[j], array2[num2], array[num2]);
			}
		}
		float num3 = r * 0.66f;
		float num4 = num - (float)side * 0.03f;
		int[] array3 = new int[24];
		int[] array4 = new int[24];
		for (int k = 0; k < 24; k++)
		{
			float f2 = (float)k * MathF.PI * 2f / 24f;
			array3[k] = sb.Add(new Vector3(num, c.y + Mathf.Sin(f2) * r, c.z + Mathf.Cos(f2) * r), Vector2.zero);
			array4[k] = sb.Add(new Vector3(num4, c.y + Mathf.Sin(f2) * num3, c.z + Mathf.Cos(f2) * num3), Vector2.zero);
		}
		int a = sb.Add(new Vector3(num4 + (float)side * 0.02f, c.y, c.z), Vector2.zero);
		for (int l = 0; l < 24; l++)
		{
			int num5 = (l + 1) % 24;
			if (side > 0)
			{
				sb.Quad(tire, array3[l], array3[num5], array4[num5], array4[l]);
				sb.Tri((l % 4 < 2) ? rim : tire, a, array4[l], array4[num5]);
			}
			else
			{
				sb.Quad(tire, array3[num5], array3[l], array4[l], array4[num5]);
				sb.Tri((l % 4 < 2) ? rim : tire, a, array4[num5], array4[l]);
			}
		}
	}

	private static void Pod(SmoothBuilder sb, Vector3 c, float r, float len, Material shell, Material glow)
	{
		int[,] array = new int[9, 16];
		for (int i = 0; i <= 8; i++)
		{
			float num = (float)i / 8f;
			float num2 = r * Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow(Mathf.Max(0f, (0.5f - num) * 2f), 4f))) * (0.75f + 0.25f * (1f - num));
			float z = c.z + len * 0.5f - num * len;
			for (int j = 0; j < 16; j++)
			{
				float f = (float)j * MathF.PI * 2f / 16f;
				array[i, j] = sb.Add(new Vector3(c.x + Mathf.Cos(f) * num2, c.y + Mathf.Sin(f) * num2, z), Vector2.zero);
			}
		}
		for (int k = 0; k < 8; k++)
		{
			for (int l = 0; l < 16; l++)
			{
				int num3 = (l + 1) % 16;
				sb.Quad(shell, array[k, l], array[k, num3], array[k + 1, num3], array[k + 1, l]);
			}
		}
		int a = sb.Add(new Vector3(c.x, c.y, c.z - len * 0.5f - 0.01f), Vector2.zero);
		for (int m = 0; m < 16; m++)
		{
			sb.Tri(glow, a, array[8, m], array[8, (m + 1) % 16]);
		}
	}
}
