using System;
using System.Reflection;
using UnityEngine;

namespace CyberpunkCity;

public static class CitySurfaceTextures
{
	public enum Kind
	{
		BrushedMetal,
		Polished,
		Ceramic,
		Paint,
		RoadPaint,
		Glass,
		Weave,
		Linen,
		Plastic,
		Rubber
	}

	public struct Set
	{
		public Texture2D albedo;

		public Texture2D normal;

		public Texture2D smooth;
	}

	private static float Hash(int x, int y, int seed)
	{
		int num = x * 374761393 + y * 668265263 + seed * 1442695041;
		int num2 = (num ^ (num >>> 13)) * 1274126177;
		return (float)(uint)((num2 ^ (num2 >>> 16)) & 0xFFFFFF) / 16777215f;
	}

	private static float Noise(float u, float v, int pu, int pv, int seed)
	{
		float num = u * (float)pu;
		float num2 = v * (float)pv;
		int num3 = Mathf.FloorToInt(num);
		int num4 = Mathf.FloorToInt(num2);
		float num5 = num - (float)num3;
		float num6 = num2 - (float)num4;
		num5 = num5 * num5 * (3f - 2f * num5);
		num6 = num6 * num6 * (3f - 2f * num6);
		float a = Hash(Wu(num3), Wv(num4), seed);
		float b = Hash(Wu(num3 + 1), Wv(num4), seed);
		float a2 = Hash(Wu(num3), Wv(num4 + 1), seed);
		return Mathf.Lerp(b: Mathf.Lerp(a2, Hash(Wu(num3 + 1), Wv(num4 + 1), seed), num5), a: Mathf.Lerp(a, b, num5), t: num6);
		int Wu(int i)
		{
			return (i % pu + pu) % pu;
		}
		int Wv(int i)
		{
			return (i % pv + pv) % pv;
		}
	}

	private static float Fbm(float u, float v, int period, int seed, int octaves = 4)
	{
		return Fbm(u, v, period, period, seed, octaves);
	}

	private static float Fbm(float u, float v, int pu, int pv, int seed, int octaves)
	{
		float num = 0f;
		float num2 = 0.5f;
		float num3 = 0f;
		for (int i = 0; i < octaves; i++)
		{
			num += Noise(u, v, pu << i, pv << i, seed + i * 31) * num2;
			num3 += num2;
			num2 *= 0.5f;
		}
		return num / num3;
	}

	public static Set Make(Kind kind, int size = 512, int seed = 1)
	{
		float[] array = new float[size * size];
		float[] array2 = new float[size * size];
		float[] array3 = new float[size * size];
		float strength = 1f;
		for (int i = 0; i < size; i++)
		{
			for (int j = 0; j < size; j++)
			{
				float u = ((float)j + 0.5f) / (float)size;
				float v = ((float)i + 0.5f) / (float)size;
				int num = i * size + j;
				Sample(kind, u, v, size, seed, out array[num], out array2[num], out array3[num]);
			}
		}
		switch (kind)
		{
		case Kind.BrushedMetal:
			strength = 0.5f;
			break;
		case Kind.Polished:
			strength = 0.35f;
			break;
		case Kind.Ceramic:
			strength = 0.6f;
			break;
		case Kind.Paint:
			strength = 0.3f;
			break;
		case Kind.RoadPaint:
			strength = 2.2f;
			break;
		case Kind.Glass:
			strength = 0.25f;
			break;
		case Kind.Weave:
			strength = 1.4f;
			break;
		case Kind.Linen:
			strength = 1.1f;
			break;
		case Kind.Plastic:
			strength = 1.4f;
			break;
		case Kind.Rubber:
			strength = 2.4f;
			break;
		}
		string text = "Surf_" + kind;
		return new Set
		{
			albedo = Gray(text + "_Albedo", array2, size, linear: false),
			normal = NormalFrom(text + "_Normal", array, size, strength),
			smooth = Gray(text + "_Smooth", array3, size, linear: true)
		};
	}

	private static void Sample(Kind kind, float u, float v, int n, int seed, out float h, out float a, out float s)
	{
		switch (kind)
		{
		case Kind.BrushedMetal:
		{
			float num32 = Fbm(u, v, 2, 160, seed, 3);
			float num33 = Noise(u, v, 4, 512, seed + 7);
			float num34 = Mathf.Pow(Noise(u, v, 3, 1024, seed + 11), 18f);
			float num35 = Fbm(u, v, 5, seed + 23);
			h = num32 * 0.6f + num33 * 0.4f - num34 * 0.6f;
			a = 0.93f + 0.045f * num32 + 0.025f * num33 - 0.05f * num34 - 0.03f * Mathf.Clamp01(num35 * 2f - 1f);
			s = 0.88f + 0.07f * num32 - 0.12f * Mathf.Clamp01(num35 * 2.2f - 1.1f) - 0.1f * num34;
			break;
		}
		case Kind.Polished:
		{
			float num27 = Fbm(u, v, 4, seed + 3, 5);
			float num28 = Mathf.Clamp01(num27 * 2.4f - 1.3f);
			float num29 = 0f;
			for (int i = 0; i < 3; i++)
			{
				float f = Hash(i, 1, seed) * MathF.PI;
				float num30 = Mathf.Cos(f);
				float num31 = Mathf.Sin(f);
				float u2 = u * num30 + v * num31;
				num29 = Mathf.Max(num29, Mathf.Pow(Noise(u2, u * num31 - v * num30, 1, 700, seed + 50 + i), 30f));
			}
			h = (0f - num29) * 0.5f + num27 * 0.1f;
			a = 0.97f + 0.03f * (1f - num28) - 0.05f * num29;
			s = 0.97f - 0.3f * num28 - 0.25f * num29;
			break;
		}
		case Kind.Ceramic:
		{
			float num36 = Fbm(u, v, 3, seed);
			float num37 = Hash((int)(u * (float)n), (int)(v * (float)n), seed + 9);
			float num38 = ((num37 > 0.996f) ? 1f : 0f);
			h = num36 * 0.5f - num38 * 0.4f;
			a = 0.95f + 0.05f * Fbm(u, v, 6, seed + 4, 3) - ((num37 > 0.985f) ? 0.12f : 0f);
			s = 0.93f + 0.07f * num36 - num38 * 0.5f;
			break;
		}
		case Kind.Paint:
		{
			float num39 = Fbm(u, v, 160, seed, 2);
			float num40 = Fbm(u, v, 3, 12, seed + 5, 2);
			h = num39;
			a = 0.96f + 0.025f * num40 + 0.015f * num39;
			s = 0.85f + 0.15f * num39;
			break;
		}
		case Kind.RoadPaint:
		{
			float num24 = Fbm(u, v, 6, seed, 5);
			float num25 = Hash((int)(u * (float)n), (int)(v * (float)n), seed + 2);
			float num26 = Fbm(u, v, 40, seed + 8, 2);
			float value = Mathf.Clamp01((num24 - 0.58f) * 6f) + ((num26 > 0.72f) ? 0.6f : 0f);
			value = Mathf.Clamp01(value);
			h = (1f - value) * 0.6f + num25 * 0.4f;
			a = Mathf.Lerp(0.98f, 0.22f, value) * (0.9f + 0.1f * num25);
			s = Mathf.Lerp(1f, 0.55f, value) * (0.8f + 0.2f * num25);
			break;
		}
		case Kind.Glass:
		{
			float num21 = Fbm(u, v, 5, seed, 5);
			float num22 = Fbm(u, v, 24, 3, seed + 3, 2);
			float num23 = Mathf.Clamp01((Noise(u, v, 48, 48, seed + 9) - 0.82f) * 8f);
			h = num22 * 0.3f + num23 * 0.2f;
			a = 0.5f + 0.35f * Mathf.Clamp01(num21 * 1.6f - 0.4f) + 0.1f * num22 + 0.15f * num23;
			s = 0.95f - 0.35f * Mathf.Clamp01(num21 * 2f - 1.1f) - 0.2f * num23;
			break;
		}
		case Kind.Weave:
		case Kind.Linen:
		{
			bool num5 = kind == Kind.Linen;
			int num6 = (num5 ? 96 : 48);
			int num7 = (num5 ? 1 : 2);
			float num8 = u * (float)num6;
			float num9 = v * (float)num6;
			int num10 = Mathf.FloorToInt(num8);
			int num11 = Mathf.FloorToInt(num9);
			float num12 = num8 - (float)num10;
			float num13 = num9 - (float)num11;
			bool flag = (num10 / num7 + num11 / num7) % 2 == 0;
			float num14 = (flag ? num12 : num13);
			float num15 = (flag ? num13 : num12);
			float num16 = Mathf.Sin(num14 * MathF.PI);
			float num17 = 0.5f + 0.5f * Mathf.Sin((num15 + (float)(flag ? num10 : num11) * 0.37f) * MathF.PI * 2f);
			float num18 = Hash(flag ? num10 : num11, flag ? 1 : 2, seed);
			float num19 = Noise(u, v, flag ? num6 : 6, flag ? 6 : num6, seed + 3);
			float num20 = (num5 ? Fbm(u, v, 3, seed + 13, 3) : 0f);
			h = num16 * (0.75f + 0.25f * num17) + (flag ? 0.15f : 0f) + num20 * 0.6f;
			a = 0.8f + 0.12f * num16 + 0.06f * num18 + 0.04f * num19 - (flag ? 0f : 0.03f);
			s = 0.6f + 0.4f * num16 * num17;
			break;
		}
		case Kind.Plastic:
		{
			float num3 = Fbm(u, v, 96, seed, 2);
			float num4 = Noise(u, v, 180, 180, seed + 4);
			h = num3 * 0.6f + num4 * 0.4f;
			a = 0.94f + 0.06f * num3;
			s = 0.7f + 0.3f * num4;
			break;
		}
		default:
		{
			float num = Fbm(u, v, 64, seed, 3);
			float num2 = 0.5f + 0.5f * Mathf.Sin(v * MathF.PI * 2f * 40f);
			h = num * 0.7f + num2 * 0.3f;
			a = 0.9f + 0.1f * num;
			s = 0.6f + 0.4f * num;
			break;
		}
		}
		a = Mathf.Clamp01(a);
		s = Mathf.Clamp01(s);
	}

	private static Texture2D Gray(string name, float[] values, int n, bool linear)
	{
		Texture2D texture2D = new Texture2D(n, n, TextureFormat.RGBA32, mipChain: true, linear)
		{
			name = name,
			wrapMode = TextureWrapMode.Repeat,
			filterMode = FilterMode.Trilinear,
			anisoLevel = 4
		};
		Color32[] array = new Color32[n * n];
		for (int i = 0; i < array.Length; i++)
		{
			byte b = (byte)Mathf.RoundToInt(Mathf.Clamp01(values[i]) * 255f);
			array[i] = new Color32(b, b, b, byte.MaxValue);
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true);
		return texture2D;
	}

	private static Texture2D NormalFrom(string name, float[] h, int n, float strength)
	{
		Texture2D texture2D = new Texture2D(n, n, TextureFormat.RGBA32, mipChain: true, linear: true)
		{
			name = name,
			wrapMode = TextureWrapMode.Repeat,
			filterMode = FilterMode.Trilinear,
			anisoLevel = 4
		};
		Color32[] array = new Color32[n * n];
		float num = strength * (float)n / 512f;
		for (int i = 0; i < n; i++)
		{
			for (int j = 0; j < n; j++)
			{
				float num2 = H(j + 1, i - 1) + 2f * H(j + 1, i) + H(j + 1, i + 1) - (H(j - 1, i - 1) + 2f * H(j - 1, i) + H(j - 1, i + 1));
				float num3 = H(j - 1, i + 1) + 2f * H(j, i + 1) + H(j + 1, i + 1) - (H(j - 1, i - 1) + 2f * H(j, i - 1) + H(j + 1, i - 1));
				Vector3 normalized = new Vector3((0f - num2) * num * 0.25f, (0f - num3) * num * 0.25f, 1f).normalized;
				array[i * n + j] = new Color32((byte)Mathf.RoundToInt((normalized.x * 0.5f + 0.5f) * 255f), (byte)Mathf.RoundToInt((normalized.y * 0.5f + 0.5f) * 255f), (byte)Mathf.RoundToInt((normalized.z * 0.5f + 0.5f) * 255f), byte.MaxValue);
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true);
		return texture2D;
		float H(int x, int y)
		{
			return h[(y + n) % n * n + (x + n) % n];
		}
	}

	public static Texture2D MetallicSmoothness(string name, Texture2D smoothVariation, float metallic, float smoothness)
	{
		int width = smoothVariation.width;
		Color32[] pixels = smoothVariation.GetPixels32();
		Color32[] array = new Color32[pixels.Length];
		byte r = (byte)Mathf.RoundToInt(Mathf.Clamp01(metallic) * 255f);
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = new Color32(r, byte.MaxValue, byte.MaxValue, (byte)Mathf.RoundToInt(Mathf.Clamp01((float)(int)pixels[i].r / 255f * smoothness) * 255f));
		}
		Texture2D texture2D = new Texture2D(width, width, TextureFormat.RGBA32, mipChain: true, linear: true);
		texture2D.name = name;
		texture2D.wrapMode = TextureWrapMode.Repeat;
		texture2D.filterMode = FilterMode.Trilinear;
		texture2D.anisoLevel = 4;
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true);
		return texture2D;
	}

	public static void EnsureKeywords(CityMaterialLibrary lib)
	{
		if (lib == null)
		{
			return;
		}
		Fix(lib.darkGlass, emissive: true);
		Fix(lib.paint, emissive: false);
		if (lib.fabrics != null)
		{
			Material[] fabrics = lib.fabrics;
			for (int i = 0; i < fabrics.Length; i++)
			{
				Fix(fabrics[i], emissive: false);
			}
		}
		CityPropLibrary props = lib.props;
		if (props == null)
		{
			return;
		}
		FieldInfo[] fields = typeof(CityPropLibrary).GetFields();
		foreach (FieldInfo fieldInfo in fields)
		{
			if (fieldInfo.FieldType == typeof(Material))
			{
				Fix(fieldInfo.GetValue(props) as Material, emissive: false);
			}
			else
			{
				if (!(fieldInfo.FieldType == typeof(GameObject)) || !(fieldInfo.GetValue(props) is GameObject gameObject))
				{
					continue;
				}
				Renderer[] componentsInChildren = gameObject.GetComponentsInChildren<Renderer>(includeInactive: true);
				for (int j = 0; j < componentsInChildren.Length; j++)
				{
					Material[] fabrics = componentsInChildren[j].sharedMaterials;
					foreach (Material material in fabrics)
					{
						if (material != null && material.name == "LampGlass")
						{
							Fix(material, emissive: true);
						}
					}
				}
			}
		}
	}

	private static void Fix(Material m, bool emissive)
	{
		if (!(m == null))
		{
			if (m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null && !m.IsKeywordEnabled("_NORMALMAP"))
			{
				m.EnableKeyword("_NORMALMAP");
			}
			if (m.HasProperty("_MetallicGlossMap") && m.GetTexture("_MetallicGlossMap") != null && !m.IsKeywordEnabled("_METALLICSPECGLOSSMAP"))
			{
				m.EnableKeyword("_METALLICSPECGLOSSMAP");
			}
			if (emissive && m.HasProperty("_EmissionColor") && m.GetColor("_EmissionColor").maxColorComponent > 0.001f && !m.IsKeywordEnabled("_EMISSION"))
			{
				m.EnableKeyword("_EMISSION");
				m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
			}
		}
	}

	public static void Apply(Material m, Texture2D albedo, Texture2D normal, Texture2D mask, Vector2 tiling, float bumpScale = 1f)
	{
		if (m == null)
		{
			return;
		}
		if (albedo != null)
		{
			m.SetTexture("_BaseMap", albedo);
			if (m.HasProperty("_MainTex"))
			{
				m.SetTexture("_MainTex", albedo);
			}
		}
		m.SetTextureScale("_BaseMap", tiling);
		if (m.HasProperty("_MainTex"))
		{
			m.SetTextureScale("_MainTex", tiling);
		}
		if (normal != null)
		{
			m.SetTexture("_BumpMap", normal);
			m.SetFloat("_BumpScale", bumpScale);
			m.EnableKeyword("_NORMALMAP");
		}
		if (mask != null)
		{
			m.SetTexture("_MetallicGlossMap", mask);
			m.EnableKeyword("_METALLICSPECGLOSSMAP");
			m.SetFloat("_SmoothnessTextureChannel", 0f);
		}
	}
}
