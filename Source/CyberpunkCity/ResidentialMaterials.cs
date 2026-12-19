using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity;

public static class ResidentialMaterials
{
	public enum Kind
	{
		Siding,
		Shingles,
		FenceBoards,
		Brick
	}

	private const int Size = 256;

	private static readonly Dictionary<long, Material> Cache = new Dictionary<long, Material>();

	private static readonly Texture2D[] Albedo = new Texture2D[4];

	private static readonly Texture2D[] Normal = new Texture2D[4];

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Cache.Clear();
		for (int i = 0; i < Albedo.Length; i++)
		{
			Albedo[i] = (Normal[i] = null);
		}
	}

	public static float Tile(Kind k)
	{
		return k switch
		{
			Kind.Siding => 3.2f, 
			Kind.Shingles => 2.4f, 
			Kind.FenceBoards => 2.4f, 
			_ => 1.2f, 
		};
	}

	public static Material Get(Kind kind, Color tint, float smoothness = 0.25f)
	{
		long key = ((long)kind << 40) | ((long)Q(tint.r) << 32) | ((long)Q(tint.g) << 24) | ((long)Q(tint.b) << 16) | Q(smoothness);
		if (Cache.TryGetValue(key, out var value) && value != null)
		{
			return value;
		}
		Ensure(kind);
		value = new Material(Shader.Find("Universal Render Pipeline/Lit"))
		{
			name = $"Residential {kind} {ColorUtility.ToHtmlStringRGB(tint)}",
			hideFlags = HideFlags.DontSave,
			enableInstancing = true
		};
		value.SetColor("_BaseColor", tint);
		value.SetTexture("_BaseMap", Albedo[(int)kind]);
		value.SetTexture("_BumpMap", Normal[(int)kind]);
		value.SetFloat("_BumpScale", (kind == Kind.Shingles) ? 1.4f : 1f);
		value.EnableKeyword("_NORMALMAP");
		value.SetFloat("_Metallic", 0f);
		value.SetFloat("_Smoothness", smoothness);
		Cache[key] = value;
		return value;
		static int Q(float v)
		{
			return Mathf.Clamp(Mathf.RoundToInt(v * 63f), 0, 255);
		}
	}

	private static float Hash(int x, int y, int s)
	{
		int num = x * 374761393 + y * 668265263 + s * 1442695041;
		int num2 = (num ^ (num >>> 13)) * 1274126177;
		return (float)(uint)((num2 ^ (num2 >>> 16)) & 0xFFFFFF) / 16777215f;
	}

	private static float Noise(float u, float v, int pu, int pv, int s)
	{
		float num = u * (float)pu;
		float num2 = v * (float)pv;
		int num3 = Mathf.FloorToInt(num);
		int num4 = Mathf.FloorToInt(num2);
		float num5 = num - (float)num3;
		float num6 = num2 - (float)num4;
		num5 = num5 * num5 * (3f - 2f * num5);
		num6 = num6 * num6 * (3f - 2f * num6);
		float a = Hash(Wu(num3), Wv(num4), s);
		float b = Hash(Wu(num3 + 1), Wv(num4), s);
		float a2 = Hash(Wu(num3), Wv(num4 + 1), s);
		return Mathf.Lerp(b: Mathf.Lerp(a2, Hash(Wu(num3 + 1), Wv(num4 + 1), s), num5), a: Mathf.Lerp(a, b, num5), t: num6);
		int Wu(int i)
		{
			return (i % pu + pu) % pu;
		}
		int Wv(int i)
		{
			return (i % pv + pv) % pv;
		}
	}

	private static void Sample(Kind kind, float u, float v, out float height, out float tone)
	{
		switch (kind)
		{
		case Kind.Siding:
		{
			float num14 = 16f;
			float num15 = v * num14 - Mathf.Floor(v * num14);
			int x = Mathf.FloorToInt(v * num14);
			height = 0.25f + 0.75f * (1f - num15);
			float num16 = Noise(u, v, 6, 64, 11) * 0.5f + Noise(u, v, 24, 128, 12) * 0.5f;
			tone = 0.9f + 0.06f * num16 + 0.03f * (Hash(x, 0, 3) - 0.5f);
			if (num15 < 0.06f)
			{
				tone *= 0.72f;
			}
			break;
		}
		case Kind.Shingles:
		{
			float num17 = 16f;
			float num18 = 6f;
			int num19 = Mathf.FloorToInt(v * num17);
			float num20 = v * num17 - (float)num19;
			float num21 = u * num18 + (float)(num19 % 2) * 0.5f;
			int num22 = Mathf.FloorToInt(num21);
			float num23 = num21 - (float)num22;
			height = 0.3f + 0.7f * (1f - num20);
			float num24 = Mathf.Min(num23, 1f - num23);
			if (num24 < 0.025f && num20 < 0.75f)
			{
				height *= 0.2f;
			}
			float num25 = Hash(Mathf.FloorToInt(u * 256f * 1f), Mathf.FloorToInt(v * 256f * 1f), 7);
			tone = 0.62f + 0.22f * Hash(num22, num19, 9) + 0.16f * num25;
			if (num20 < 0.08f)
			{
				tone *= 0.55f;
			}
			if (num24 < 0.025f && num20 < 0.75f)
			{
				tone *= 0.35f;
			}
			break;
		}
		case Kind.FenceBoards:
		{
			float num9 = 16f;
			int num10 = Mathf.FloorToInt(u * num9);
			float num11 = u * num9 - (float)num10;
			float num12 = Mathf.Min(num11, 1f - num11);
			height = ((num12 < 0.05f) ? 0.05f : (0.75f + 0.25f * Mathf.SmoothStep(0.05f, 0.2f, num12)));
			float num13 = Noise(u + Hash(num10, 0, 4) * 0.3f, v, 64, 8, 21) * 0.6f + Noise(u, v, 128, 24, 22) * 0.4f;
			tone = 0.75f + 0.18f * num13 + 0.1f * (Hash(num10, 1, 5) - 0.5f);
			if (num12 < 0.05f)
			{
				tone *= 0.3f;
			}
			break;
		}
		default:
		{
			float num = 16f;
			float num2 = 5f;
			int num3 = Mathf.FloorToInt(v * num);
			float num4 = v * num - (float)num3;
			float num5 = u * num2 + (float)(num3 % 2) * 0.5f;
			int num6 = Mathf.FloorToInt(num5);
			float num7 = num5 - (float)num6;
			bool flag = num4 < 0.14f || num7 < 0.045f;
			float num8 = Noise(u, v, 32, 32, 31);
			height = (flag ? 0.1f : (0.85f + 0.15f * num8));
			tone = (flag ? 1.25f : (0.7f + 0.25f * Hash(num6, num3, 13) + 0.12f * num8));
			break;
		}
		}
	}

	private static void Ensure(Kind kind)
	{
		int num = (int)kind;
		if (Albedo[num] != null && Normal[num] != null)
		{
			return;
		}
		int num2 = 256;
		float[] array = new float[num2 * num2];
		Color32[] array2 = new Color32[num2 * num2];
		for (int i = 0; i < num2; i++)
		{
			for (int j = 0; j < num2; j++)
			{
				Sample(kind, ((float)j + 0.5f) / (float)num2, ((float)i + 0.5f) / (float)num2, out array[i * num2 + j], out var tone);
				byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(1f, tone) * 255f), 0, 255);
				array2[i * num2 + j] = new Color32(b, b, b, byte.MaxValue);
			}
		}
		Texture2D texture2D = new Texture2D(num2, num2, TextureFormat.RGBA32, mipChain: true)
		{
			name = "Residential " + kind,
			hideFlags = HideFlags.DontSave,
			wrapMode = TextureWrapMode.Repeat,
			anisoLevel = 4
		};
		texture2D.SetPixels32(array2);
		texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
		float num3 = kind switch
		{
			Kind.Shingles => 4f, 
			Kind.Siding => 5f, 
			_ => 3f, 
		};
		Color32[] array3 = new Color32[num2 * num2];
		for (int k = 0; k < num2; k++)
		{
			for (int l = 0; l < num2; l++)
			{
				float num4 = array[k * num2 + (l + 1) % num2] - array[k * num2 + (l - 1 + num2) % num2];
				float num5 = array[(k + 1) % num2 * num2 + l] - array[(k - 1 + num2) % num2 * num2 + l];
				Vector3 normalized = new Vector3((0f - num4) * num3, (0f - num5) * num3, 1f).normalized;
				array3[k * num2 + l] = new Color32((byte)((normalized.x * 0.5f + 0.5f) * 255f), (byte)((normalized.y * 0.5f + 0.5f) * 255f), (byte)((normalized.z * 0.5f + 0.5f) * 255f), byte.MaxValue);
			}
		}
		Texture2D texture2D2 = new Texture2D(num2, num2, TextureFormat.RGBA32, mipChain: true, linear: true)
		{
			name = "Residential " + kind.ToString() + " Normal",
			hideFlags = HideFlags.DontSave,
			wrapMode = TextureWrapMode.Repeat,
			anisoLevel = 4
		};
		texture2D2.SetPixels32(array3);
		texture2D2.Apply(updateMipmaps: true, makeNoLongerReadable: true);
		Albedo[num] = texture2D;
		Normal[num] = texture2D2;
	}
}
