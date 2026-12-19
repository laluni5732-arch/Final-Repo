using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity;

public static class CityRuntimeMaterials
{
	private static bool _built;

	private static Shader _lit;

	private static Shader _unlit;

	private static readonly Dictionary<CitySurfaceTextures.Kind, CitySurfaceTextures.Set> Surfaces = new Dictionary<CitySurfaceTextures.Kind, CitySurfaceTextures.Set>();

	private static readonly Dictionary<string, Material> CustomPaints = new Dictionary<string, Material>();

	private static readonly Dictionary<int, Material> TintedGlasses = new Dictionary<int, Material>();

	public static Material[] Paints { get; private set; }

	public static Material TaxiPaint { get; private set; }

	public static Material Glass { get; private set; }

	public static Material GlassClear { get; private set; }

	public static Material CabinPlastic { get; private set; }

	public static Material SeatFabric { get; private set; }

	public static Material DashScreen { get; private set; }

	public static Material Chrome { get; private set; }

	public static Material TrimBlack { get; private set; }

	public static Material Grille { get; private set; }

	public static Material Tire { get; private set; }

	public static Material Rim { get; private set; }

	public static Material RimDark { get; private set; }

	public static Material BrakeDisc { get; private set; }

	public static Material Underbody { get; private set; }

	public static Material Plate { get; private set; }

	public static Material HeadlightOn { get; private set; }

	public static Material HeadlightOff { get; private set; }

	public static Material TailOn { get; private set; }

	public static Material TailBrake { get; private set; }

	public static Material TailOff { get; private set; }

	public static Material Indicator { get; private set; }

	public static Material TaxiSign { get; private set; }

	public static Material ContactShadow { get; private set; }

	public static Material HeadlightPool { get; private set; }

	public static Material SignalRedOn { get; private set; }

	public static Material SignalRedOff { get; private set; }

	public static Material SignalYellowOn { get; private set; }

	public static Material SignalYellowOff { get; private set; }

	public static Material SignalGreenOn { get; private set; }

	public static Material SignalGreenOff { get; private set; }

	public static Material WalkOn { get; private set; }

	public static Material WalkOff { get; private set; }

	public static Material DontWalkOn { get; private set; }

	public static Material DontWalkOff { get; private set; }

	public static Material SignalHousing { get; private set; }

	public static void Ensure()
	{
		if (!_built || !(Glass != null))
		{
			_built = true;
			_lit = Shader.Find("Universal Render Pipeline/Lit");
			_unlit = Shader.Find("Universal Render Pipeline/Unlit");
			Paints = new Material[16]
			{
				Paint("Paint White", new Color(0.83f, 0.84f, 0.85f), 0.05f, 0.86f),
				Paint("Paint Pearl", new Color(0.78f, 0.77f, 0.74f), 0.35f, 0.88f),
				Paint("Paint Black", new Color(0.018f, 0.019f, 0.022f), 0.4f, 0.9f),
				Paint("Paint Black 2", new Color(0.03f, 0.03f, 0.033f), 0.55f, 0.86f),
				Paint("Paint Silver", new Color(0.56f, 0.57f, 0.59f), 0.75f, 0.8f),
				Paint("Paint Gunmetal", new Color(0.22f, 0.23f, 0.245f), 0.7f, 0.8f),
				Paint("Paint Grey", new Color(0.36f, 0.37f, 0.38f), 0.45f, 0.82f),
				Paint("Paint Navy", new Color(0.03f, 0.06f, 0.15f), 0.6f, 0.86f),
				Paint("Paint Blue", new Color(0.06f, 0.16f, 0.42f), 0.55f, 0.86f),
				Paint("Paint Red", new Color(0.48f, 0.03f, 0.03f), 0.25f, 0.88f),
				Paint("Paint Maroon", new Color(0.2f, 0.025f, 0.035f), 0.5f, 0.86f),
				Paint("Paint Green", new Color(0.04f, 0.12f, 0.08f), 0.55f, 0.84f),
				Paint("Paint Beige", new Color(0.5f, 0.44f, 0.34f), 0.4f, 0.82f),
				Paint("Paint White 2", new Color(0.8f, 0.81f, 0.82f), 0.05f, 0.86f),
				Paint("Paint Silver 2", new Color(0.62f, 0.62f, 0.63f), 0.8f, 0.78f),
				Paint("Paint Black 3", new Color(0.02f, 0.02f, 0.024f), 0.3f, 0.92f)
			};
			TaxiPaint = Paint("Paint Taxi", new Color(0.85f, 0.6f, 0.05f), 0.1f, 0.85f);
			Glass = Lit("Car Glass", new Color(0.028f, 0.034f, 0.04f), 0f, 0.96f);
			GlassClear = ClearGlass();
			CabinPlastic = Lit("Car Cabin", new Color(0.03f, 0.031f, 0.034f), 0f, 0.3f);
			SeatFabric = Lit("Car Seat", new Color(0.045f, 0.045f, 0.05f), 0f, 0.12f);
			DashScreen = Emissive("Car Screen", new Color(0.01f, 0.015f, 0.02f), new Color(0.12f, 0.45f, 0.7f) * 0.9f);
			Chrome = Lit("Chrome", new Color(0.78f, 0.78f, 0.8f), 1f, 0.92f);
			TrimBlack = Lit("Car Trim", new Color(0.022f, 0.022f, 0.025f), 0f, 0.38f);
			Grille = Lit("Car Grille", new Color(0.012f, 0.012f, 0.014f), 0.4f, 0.55f);
			Tire = Lit("Tire", new Color(0.03f, 0.03f, 0.032f), 0f, 0.22f);
			Rim = Lit("Alloy Rim", new Color(0.62f, 0.63f, 0.65f), 0.9f, 0.72f);
			RimDark = Lit("Dark Rim", new Color(0.09f, 0.09f, 0.1f), 0.7f, 0.6f);
			BrakeDisc = Lit("Brake Disc", new Color(0.32f, 0.31f, 0.3f), 0.9f, 0.45f);
			Underbody = Lit("Underbody", new Color(0.015f, 0.015f, 0.016f), 0f, 0.15f);
			Plate = Lit("Plate", new Color(0.78f, 0.79f, 0.76f), 0f, 0.55f);
			HeadlightOn = Emissive("Headlight On", new Color(0.9f, 0.9f, 0.88f), new Color(1f, 0.94f, 0.84f) * 7f);
			HeadlightOff = Lit("Headlight Off", new Color(0.55f, 0.56f, 0.58f), 0.6f, 0.95f);
			TailOn = Emissive("Tail Light", new Color(0.35f, 0.01f, 0.01f), new Color(1f, 0.02f, 0.02f) * 2.6f);
			TailBrake = Emissive("Brake Light", new Color(0.5f, 0.02f, 0.02f), new Color(1f, 0.03f, 0.02f) * 9f);
			TailOff = Lit("Tail Light Off", new Color(0.22f, 0.01f, 0.012f), 0.2f, 0.92f);
			Indicator = Lit("Indicator", new Color(0.55f, 0.28f, 0.04f), 0.2f, 0.92f);
			TaxiSign = Emissive("Taxi Sign", new Color(0.9f, 0.8f, 0.5f), new Color(1f, 0.85f, 0.45f) * 2.5f);
			ContactShadow = Shadow();
			HeadlightPool = Pool();
			Surface(Tire, CitySurfaceTextures.Kind.Rubber, new Vector2(2f, 2f), 1.2f);
			Surface(Rim, CitySurfaceTextures.Kind.BrushedMetal, Vector2.one, 0.8f);
			Surface(RimDark, CitySurfaceTextures.Kind.BrushedMetal, Vector2.one, 0.8f);
			Surface(BrakeDisc, CitySurfaceTextures.Kind.BrushedMetal, new Vector2(1f, 3f), 1f);
			Surface(Chrome, CitySurfaceTextures.Kind.Polished, new Vector2(2f, 2f), 0.5f);
			SignalRedOn = Unlit("Signal Red", new Color(1f, 0.06f, 0.03f) * 9f);
			SignalRedOff = Lit("Signal Red Off", new Color(0.1f, 0.012f, 0.01f), 0f, 0.9f);
			SignalYellowOn = Unlit("Signal Yellow", new Color(1f, 0.55f, 0.04f) * 8f);
			SignalYellowOff = Lit("Signal Yellow Off", new Color(0.11f, 0.07f, 0.01f), 0f, 0.9f);
			SignalGreenOn = Unlit("Signal Green", new Color(0.1f, 1f, 0.55f) * 7f);
			SignalGreenOff = Lit("Signal Green Off", new Color(0.01f, 0.08f, 0.05f), 0f, 0.9f);
			WalkOn = Unlit("Walk", new Color(0.85f, 0.92f, 1f) * 4f);
			WalkOff = Lit("Walk Off", new Color(0.06f, 0.065f, 0.07f), 0f, 0.8f);
			DontWalkOn = Unlit("Dont Walk", new Color(1f, 0.4f, 0.06f) * 5f);
			DontWalkOff = Lit("Dont Walk Off", new Color(0.08f, 0.04f, 0.01f), 0f, 0.8f);
			SignalHousing = Lit("Signal Housing", new Color(0.03f, 0.032f, 0.035f), 0.3f, 0.45f);
		}
	}

	private static void Surface(Material m, CitySurfaceTextures.Kind kind, Vector2 tiling, float bump)
	{
		if (!(m == null))
		{
			if (!Surfaces.TryGetValue(kind, out var value) || value.albedo == null)
			{
				value = CitySurfaceTextures.Make(kind, 256, (int)(11 + kind));
				Texture2D albedo = value.albedo;
				Texture2D normal = value.normal;
				HideFlags hideFlags = (value.smooth.hideFlags = HideFlags.DontSave);
				HideFlags hideFlags3 = (normal.hideFlags = hideFlags);
				albedo.hideFlags = hideFlags3;
				Surfaces[kind] = value;
			}
			Texture2D texture2D = CitySurfaceTextures.MetallicSmoothness(m.name + " Mask", value.smooth, m.GetFloat("_Metallic"), 1f);
			texture2D.hideFlags = HideFlags.DontSave;
			CitySurfaceTextures.Apply(m, value.albedo, value.normal, texture2D, tiling, bump);
		}
	}

	public static Material PaintFor(int n)
	{
		Ensure();
		return Paints[(n & 0x7FFFFFFF) % Paints.Length];
	}

	public static Material CustomPaint(string name, Color color, float metallic = 0.45f, float smoothness = 0.88f)
	{
		Ensure();
		if (CustomPaints.TryGetValue(name, out var value) && value != null)
		{
			return value;
		}
		value = Paint("Paint " + name, color, metallic, smoothness);
		CustomPaints[name] = value;
		return value;
	}

	public static Material TintedGlass(float opacity)
	{
		Ensure();
		int num = Mathf.Clamp(Mathf.RoundToInt(opacity * 100f), 50, 99);
		if (num <= 50)
		{
			return GlassClear;
		}
		if (TintedGlasses.TryGetValue(num, out var value) && value != null)
		{
			return value;
		}
		value = ClearGlass();
		value.name = "Car Glass Tint " + num;
		value.SetColor("_BaseColor", new Color(0.01f, 0.012f, 0.015f, (float)num / 100f));
		TintedGlasses[num] = value;
		return value;
	}

	private static Material Lit(string name, Color c, float metallic, float smooth)
	{
		Material material = new Material(_lit);
		material.name = name;
		material.hideFlags = HideFlags.DontSave;
		material.SetColor("_BaseColor", c);
		material.SetFloat("_Metallic", metallic);
		material.SetFloat("_Smoothness", smooth);
		material.enableInstancing = true;
		return material;
	}

	private static Material ClearGlass()
	{
		Material material = Lit("Car Glass Clear", new Color(0.02f, 0.025f, 0.03f, 0.5f), 0f, 0.97f);
		CityMaterialLibrary.Transparent(material, additive: false, twoSided: false);
		material.SetFloat("_Blend", 1f);
		material.SetFloat("_SrcBlend", 1f);
		material.SetFloat("_DstBlend", 10f);
		material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
		material.SetFloat("_EnvironmentReflections", 1f);
		material.SetFloat("_SpecularHighlights", 1f);
		material.enableInstancing = false;
		return material;
	}

	private static Material Paint(string name, Color c, float metallic, float smooth)
	{
		Material material = Lit(name, c, metallic, smooth);
		material.SetFloat("_SpecularHighlights", 1f);
		material.SetFloat("_EnvironmentReflections", 1f);
		return material;
	}

	private static Material Emissive(string name, Color baseColor, Color emission)
	{
		Material material = Lit(name, baseColor, 0f, 0.92f);
		material.EnableKeyword("_EMISSION");
		material.SetColor("_EmissionColor", emission);
		material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
		return material;
	}

	private static Material Unlit(string name, Color hdr)
	{
		Material material = new Material(_unlit);
		material.name = name;
		material.hideFlags = HideFlags.DontSave;
		material.SetColor("_BaseColor", hdr);
		material.enableInstancing = true;
		return material;
	}

	private static Texture2D Radial(string name, int size, float power)
	{
		Texture2D texture2D = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false, linear: true)
		{
			name = name,
			hideFlags = HideFlags.DontSave,
			wrapMode = TextureWrapMode.Clamp,
			filterMode = FilterMode.Bilinear
		};
		Color32[] array = new Color32[size * size];
		for (int i = 0; i < size; i++)
		{
			for (int j = 0; j < size; j++)
			{
				float f = ((float)j + 0.5f) / (float)size * 2f - 1f;
				float f2 = ((float)i + 0.5f) / (float)size * 2f - 1f;
				float num = Mathf.Pow(Mathf.Pow(Mathf.Abs(f), 4f) + Mathf.Pow(Mathf.Abs(f2), 4f), 0.25f);
				byte a = (byte)Mathf.RoundToInt(Mathf.Pow(Mathf.Clamp01(1f - num), power) * 255f);
				array[i * size + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, a);
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
		return texture2D;
	}

	private static Material Shadow()
	{
		Material material = new Material(_unlit);
		material.name = "Car Contact Shadow";
		material.hideFlags = HideFlags.DontSave;
		material.SetTexture("_BaseMap", Radial("Contact Shadow", 64, 0.8f));
		material.SetColor("_BaseColor", new Color(0f, 0f, 0f, 0.82f));
		CityMaterialLibrary.Transparent(material, additive: false, twoSided: false);
		material.renderQueue = 2950;
		return material;
	}

	private static Material Pool()
	{
		Material material = new Material(_unlit);
		material.name = "Headlight Pool";
		material.hideFlags = HideFlags.DontSave;
		material.SetTexture("_BaseMap", Radial("Headlight Pool", 64, 2.2f));
		material.SetColor("_BaseColor", new Color(1f, 0.88f, 0.66f, 0.13f));
		CityMaterialLibrary.Transparent(material, additive: true, twoSided: false);
		material.renderQueue = 2960;
		return material;
	}
}
