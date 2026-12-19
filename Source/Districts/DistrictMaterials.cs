using System.Collections.Generic;
using CyberpunkCity;
using UnityEngine;

namespace Districts;

public static class DistrictMaterials
{
	private static readonly Dictionary<long, Material> Cache = new Dictionary<long, Material>();

	private static Shader _lit;

	private static Shader _unlit;

	private static Texture2D _stripes;

	public static Texture2D Stripes
	{
		get
		{
			if (_stripes != null)
			{
				return _stripes;
			}
			_stripes = new Texture2D(128, 128, TextureFormat.RGBA32, mipChain: true)
			{
				name = "Barrier Stripes",
				hideFlags = HideFlags.DontSave,
				wrapMode = TextureWrapMode.Repeat
			};
			Color32[] array = new Color32[16384];
			for (int i = 0; i < 128; i++)
			{
				for (int j = 0; j < 128; j++)
				{
					float value = (float)i / 127f;
					float a = (((j + i) / 16 % 2 == 0) ? 0.55f : 0.12f) * (0.75f + 0.25f * Mathf.Sin((float)i * 0.8f));
					float b = Mathf.Max(Mathf.InverseLerp(0.1f, 0f, value), Mathf.InverseLerp(0.9f, 1f, value));
					byte a2 = (byte)(Mathf.Clamp01(Mathf.Max(a, b) * Mathf.Lerp(1f, 0.55f, Mathf.InverseLerp(0.15f, 0.85f, value))) * 255f);
					array[i * 128 + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, a2);
				}
			}
			_stripes.SetPixels32(array);
			_stripes.Apply(updateMipmaps: true, makeNoLongerReadable: false);
			return _stripes;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Cache.Clear();
		_lit = (_unlit = null);
		_stripes = null;
	}

	private static int Q(float v)
	{
		return Mathf.Clamp(Mathf.RoundToInt(v * 31f), 0, 255);
	}

	private static long Key(int kind, Color c, float a, float b)
	{
		return ((long)kind << 56) | ((long)Q(c.r) << 40) | ((long)Q(c.g) << 32) | ((long)Q(c.b) << 24) | ((long)Q(a) << 16) | ((long)Q(b) << 8) | Q(c.a);
	}

	public static Material Lit(Color c, float metallic = 0f, float smoothness = 0.35f)
	{
		long key = Key(1, c, metallic, smoothness);
		if (Cache.TryGetValue(key, out var value) && value != null)
		{
			return value;
		}
		if ((object)_lit == null)
		{
			_lit = Shader.Find("Universal Render Pipeline/Lit");
		}
		value = new Material(_lit)
		{
			name = "District " + ColorUtility.ToHtmlStringRGB(c),
			hideFlags = HideFlags.DontSave,
			enableInstancing = true
		};
		value.SetColor("_BaseColor", c);
		value.SetFloat("_Metallic", metallic);
		value.SetFloat("_Smoothness", smoothness);
		Cache[key] = value;
		return value;
	}

	public static Material Glow(Color c, float intensity = 4f)
	{
		long key = Key(2, c, intensity / 16f, 0f);
		if (Cache.TryGetValue(key, out var value) && value != null)
		{
			return value;
		}
		if ((object)_unlit == null)
		{
			_unlit = Shader.Find("Universal Render Pipeline/Unlit");
		}
		value = new Material(_unlit)
		{
			name = "District Glow " + ColorUtility.ToHtmlStringRGB(c),
			hideFlags = HideFlags.DontSave,
			enableInstancing = true
		};
		value.SetColor("_BaseColor", new Color(c.r * intensity, c.g * intensity, c.b * intensity, 1f));
		Cache[key] = value;
		return value;
	}

	public static Material Hologram(Color c, float intensity = 1.6f)
	{
		long key = Key(3, c, intensity / 16f, 0f);
		if (Cache.TryGetValue(key, out var value) && value != null)
		{
			return value;
		}
		if ((object)_unlit == null)
		{
			_unlit = Shader.Find("Universal Render Pipeline/Unlit");
		}
		value = new Material(_unlit)
		{
			name = "District Hologram " + ColorUtility.ToHtmlStringRGB(c),
			hideFlags = HideFlags.DontSave
		};
		value.SetColor("_BaseColor", new Color(c.r * intensity, c.g * intensity, c.b * intensity, 0.55f));
		value.SetTexture("_BaseMap", Stripes);
		CityMaterialLibrary.Transparent(value, additive: true, twoSided: true);
		Cache[key] = value;
		return value;
	}
}
