using System;
using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity;

public static class CityTrees
{
	public enum Species
	{
		Street,
		Yard,
		Ornamental
	}

	public sealed class Part
	{
		public readonly List<Vector3> v = new List<Vector3>();

		public readonly List<Vector3> n = new List<Vector3>();

		public readonly List<Vector2> uv = new List<Vector2>();

		public readonly List<int> t = new List<int>();
	}

	private sealed class Template
	{
		public readonly Part bark = new Part();

		public readonly Part leaves = new Part();
	}

	private struct Shape
	{
		public float trunkH;

		public float trunkR;

		public float lean;

		public int mainBranches;

		public float branchLen;

		public float branchElev;

		public float subLen;

		public int subsPerBranch;

		public float cluster;

		public float clusterJitter;

		public Vector3 canopyCenter;

		public float leaderLen;
	}

	public const int Variants = 4;

	private static readonly Dictionary<int, Template> Cache = new Dictionary<int, Template>();

	public static void Add(CityMeshBuilder b, Species species, int variant, Vector3 foot, float yaw, float scale, Material bark, Material leaves)
	{
		Template template = Get(species, (variant % 4 + 4) % 4);
		Matrix4x4 xf = Matrix4x4.TRS(foot, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale);
		b.AddMesh(bark, template.bark.v, template.bark.n, template.bark.uv, template.bark.t, xf);
		b.AddMesh(leaves, template.leaves.v, template.leaves.n, template.leaves.uv, template.leaves.t, xf);
	}

	private static Template Get(Species species, int variant)
	{
		int key = (int)species * 16 + variant;
		if (!Cache.TryGetValue(key, out var value))
		{
			value = Build(species, variant);
			Cache[key] = value;
		}
		return value;
	}

	private static Shape ShapeFor(Species s, System.Random r)
	{
		return s switch
		{
			Species.Yard => new Shape
			{
				trunkH = 2.2f + 0.6f * R(),
				trunkR = 0.2f,
				lean = 0.06f,
				mainBranches = 6 + (int)(R() * 2.99f),
				branchLen = 2.7f + 0.7f * R(),
				branchElev = 30f,
				subLen = 1.5f,
				subsPerBranch = 3,
				cluster = 1.5f,
				clusterJitter = 0.35f,
				canopyCenter = new Vector3(0f, 4.6f, 0f),
				leaderLen = 2.6f
			}, 
			Species.Ornamental => new Shape
			{
				trunkH = 1.25f,
				trunkR = 0.06f,
				lean = 0.02f,
				mainBranches = 5,
				branchLen = 0.45f,
				branchElev = 40f,
				subLen = 0.3f,
				subsPerBranch = 2,
				cluster = 0.62f,
				clusterJitter = 0.15f,
				canopyCenter = new Vector3(0f, 1.75f, 0f),
				leaderLen = 0.7f
			}, 
			_ => new Shape
			{
				trunkH = 2.5f + 0.5f * R(),
				trunkR = 0.13f,
				lean = 0.05f,
				mainBranches = 5 + (int)(R() * 2.99f),
				branchLen = 1.8f + 0.5f * R(),
				branchElev = 48f,
				subLen = 1.1f,
				subsPerBranch = 2,
				cluster = 1.2f,
				clusterJitter = 0.3f,
				canopyCenter = new Vector3(0f, 4.3f, 0f),
				leaderLen = 2.3f
			}, 
		};
		float R()
		{
			return (float)r.NextDouble();
		}
	}

	private static Template Build(Species species, int variant)
	{
		System.Random r = new System.Random(9173 + (int)species * 101 + variant * 17);
		Template template = new Template();
		Shape shape = ShapeFor(species, r);
		List<(Vector3, float)> list = new List<(Vector3, float)>();
		Vector3 vector = Quaternion.Euler(0f, R() * 360f, 0f) * Vector3.forward;
		Vector3 normalized = (Vector3.up + vector * shape.lean).normalized;
		float vEnd;
		Vector3 vector2 = Limb(template.bark, Vector3.zero, normalized, shape.trunkH, shape.trunkR, shape.trunkR * 0.72f, 6, 3, 0f, r, out vEnd);
		Limb(template.bark, vector2, (normalized + vector * 0.05f).normalized, shape.leaderLen, shape.trunkR * 0.72f, shape.trunkR * 0.2f, 4, 2, vEnd, r, out var vEnd2);
		Vector3 vector3 = vector2 + normalized * shape.leaderLen;
		list.Add((vector3 + Vector3.up * shape.cluster * 0.2f, shape.cluster * 1.1f));
		list.Add((Vector3.Lerp(vector2, vector3, 0.6f), shape.cluster));
		float num = R() * 360f;
		for (int i = 0; i < shape.mainBranches; i++)
		{
			float y = num + (float)i * 360f / (float)shape.mainBranches + (R() - 0.5f) * 30f;
			Vector3 vector4 = Quaternion.Euler(0f - (shape.branchElev + (R() - 0.5f) * 20f), y, 0f) * Vector3.forward;
			Vector3 vector5 = vector2 - normalized * (shape.trunkH * 0.18f * R());
			float num2 = shape.branchLen * (0.8f + 0.4f * R());
			float num3 = shape.trunkR * (0.45f + 0.1f * R());
			Vector3 vector6 = Limb(template.bark, vector5, vector4, num2, num3, num3 * 0.35f, 4, 2, 0f, r, out vEnd2);
			list.Add((vector6 + Vector3.up * shape.cluster * 0.15f, shape.cluster * (0.9f + 0.3f * R())));
			for (int j = 0; j < shape.subsPerBranch; j++)
			{
				float num4 = 0.4f + 0.5f * ((float)j + R() * 0.5f) / (float)shape.subsPerBranch;
				Vector3 vector7 = vector5 + vector4 * num2 * num4 + Vector3.up * num2 * num4 * 0.08f;
				Vector3 normalized2 = (Quaternion.AngleAxis(((j % 2 == 0) ? 1f : (-1f)) * (35f + 25f * R()), Vector3.up) * vector4 + Vector3.up * (0.3f + 0.3f * R())).normalized;
				float len = shape.subLen * (0.75f + 0.5f * R());
				Vector3 vector8 = Limb(template.bark, vector7, normalized2, len, num3 * 0.55f, num3 * 0.15f, 3, 2, 0f, r, out vEnd2);
				list.Add((vector8, shape.cluster * (0.85f + 0.3f * R())));
				list.Add((Vector3.Lerp(vector7, vector8, 0.5f) + Vector3.up * shape.cluster * 0.2f, shape.cluster * (0.75f + 0.25f * R())));
			}
		}
		Vector3 canopyCenter = shape.canopyCenter;
		float num5 = 0f;
		foreach (var item in list)
		{
			num5 = Mathf.Max(num5, Vector3.Distance(new Vector3(item.Item1.x, canopyCenter.y, item.Item1.z), canopyCenter));
		}
		int num6 = Mathf.Max(4, list.Count / 3);
		for (int k = 0; k < num6; k++)
		{
			Vector3 vector9 = Random3(r);
			vector9.y *= 0.6f;
			list.Add((canopyCenter + vector9 * num5 * 0.65f, shape.cluster * (0.9f + 0.3f * R())));
		}
		foreach (var item2 in list)
		{
			Vector3 c = item2.Item1 + Random3(r) * shape.clusterJitter;
			LeafCluster(template.leaves, c, item2.Item2, canopyCenter, r);
		}
		return template;
		float R()
		{
			return (float)r.NextDouble();
		}
	}

	private static Vector3 Random3(System.Random r)
	{
		for (int i = 0; i < 16; i++)
		{
			Vector3 result = new Vector3((float)r.NextDouble() * 2f - 1f, (float)r.NextDouble() * 2f - 1f, (float)r.NextDouble() * 2f - 1f);
			if (result.sqrMagnitude <= 1f && result.sqrMagnitude > 0.01f)
			{
				return result;
			}
		}
		return Vector3.up * 0.5f;
	}

	private static Vector3 Limb(Part part, Vector3 start, Vector3 dir, float len, float r0, float r1, int sides, int segs, float v0, System.Random r, out float vEnd)
	{
		Vector3 vector = new Vector3((float)r.NextDouble() - 0.5f, (float)r.NextDouble() * 0.3f, (float)r.NextDouble() - 0.5f) * 0.35f;
		Vector3 vector2 = start;
		Vector3 normalized = dir.normalized;
		int count = part.v.Count;
		float num = v0;
		for (int i = 0; i <= segs; i++)
		{
			float t = (float)i / (float)segs;
			float num2 = Mathf.Lerp(r0, r1, t);
			Vector3 vector3 = Vector3.Cross(normalized, (Mathf.Abs(normalized.y) < 0.95f) ? Vector3.up : Vector3.right).normalized;
			if (Vector3.Dot(vector3, Vector3.right) < 0f && Mathf.Abs(normalized.y) > 0.95f)
			{
				vector3 = -vector3;
			}
			Vector3 normalized2 = Vector3.Cross(vector3, normalized).normalized;
			for (int j = 0; j <= sides; j++)
			{
				float f = (float)j * MathF.PI * 2f / (float)sides;
				Vector3 vector4 = vector3 * Mathf.Cos(f) + normalized2 * Mathf.Sin(f);
				part.v.Add(vector2 + vector4 * num2);
				part.n.Add((vector4 + normalized * ((r0 - r1) / Mathf.Max(len, 0.01f))).normalized);
				part.uv.Add(new Vector2((float)j / (float)sides * Mathf.Max(1f, Mathf.Round(num2 * 12f)), num));
			}
			if (i < segs)
			{
				float num3 = len / (float)segs;
				vector2 += normalized * num3;
				num += num3 / 1.2f;
				normalized = (normalized + vector / segs).normalized;
			}
		}
		for (int k = 0; k < segs; k++)
		{
			for (int l = 0; l < sides; l++)
			{
				int num4 = count + k * (sides + 1) + l;
				int item = num4 + 1;
				int num5 = num4 + sides + 1;
				int item2 = num5 + 1;
				part.t.Add(num4);
				part.t.Add(num5);
				part.t.Add(item2);
				part.t.Add(num4);
				part.t.Add(item2);
				part.t.Add(item);
			}
		}
		vEnd = num;
		return vector2;
	}

	private static void LeafCluster(Part part, Vector3 c, float size, Vector3 crown, System.Random r)
	{
		Vector3 vector = c - crown;
		vector = ((vector.sqrMagnitude > 0.0001f) ? vector.normalized : Vector3.up);
		for (int i = 0; i < 3; i++)
		{
			Vector3 normalized = (Random3(r).normalized + vector * 0.7f).normalized;
			Vector3 normalized2 = Vector3.Cross(normalized, (Mathf.Abs(normalized.y) < 0.9f) ? Vector3.up : Vector3.forward).normalized;
			Vector3 normalized3 = Vector3.Cross(normalized2, normalized).normalized;
			float f = (float)r.NextDouble() * MathF.PI * 2f;
			Vector3 vector2 = normalized2 * Mathf.Cos(f) + normalized3 * Mathf.Sin(f);
			Vector3 normalized4 = Vector3.Cross(vector2, normalized).normalized;
			float num = size * (0.85f + 0.3f * (float)r.NextDouble()) * 0.5f;
			int num2 = r.Next(4);
			Vector2 vector3 = new Vector2((float)(num2 & 1) * 0.5f, (float)(num2 >> 1) * 0.5f);
			int count = part.v.Count;
			Vector3[] array = new Vector3[4]
			{
				c - vector2 * num - normalized4 * num,
				c + vector2 * num - normalized4 * num,
				c + vector2 * num + normalized4 * num,
				c - vector2 * num + normalized4 * num
			};
			Vector2[] array2 = new Vector2[4]
			{
				vector3,
				vector3 + new Vector2(0.5f, 0f),
				vector3 + new Vector2(0.5f, 0.5f),
				vector3 + new Vector2(0f, 0.5f)
			};
			for (int j = 0; j < 4; j++)
			{
				part.v.Add(array[j]);
				part.n.Add(((array[j] - crown).normalized + Vector3.up * 0.3f).normalized);
				part.uv.Add(array2[j]);
			}
			part.t.Add(count);
			part.t.Add(count + 2);
			part.t.Add(count + 1);
			part.t.Add(count);
			part.t.Add(count + 3);
			part.t.Add(count + 2);
		}
	}
}
