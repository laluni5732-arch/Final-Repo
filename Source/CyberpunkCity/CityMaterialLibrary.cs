using System;
using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity;

[CreateAssetMenu(menuName = "Cyberpunk City/Material Library", fileName = "CityMaterialLibrary")]
public class CityMaterialLibrary : ScriptableObject
{
	[Header("Buildings")]
	public Material[] facades;

	public Material roof;

	public Material concrete;

	public Material darkMetal;

	public Material darkGlass;

	[Header("Streets")]
	public Material road;

	public Material asphalt;

	public Material sidewalk;

	public Material paint;

	[Header("Light & neon (HDR, unlit)")]
	public Material[] neon;

	public Material[] neonFlicker;

	public Material[] blinkRed;

	public Material lampWarm;

	public Material lampCool;

	public Material headlight;

	public Material taillight;

	[Header("Signage")]
	public Material[] signs;

	public Material[] billboards;

	public Material[] tickers;

	public Material[] holograms;

	public Material beam;

	[Header("HD city (Tools ▸ Cyberpunk City ▸ Build HD City Look)")]
	[Tooltip("Signs use the lettered word atlas (CitySignAtlas) and wide/square ads instead of random glyphs.")]
	public bool wordSigns;

	[Tooltip("Lit shop windows with a store interior behind the glass (facade shader, shop mode).")]
	public Material shopfront;

	[Tooltip("Shop windows of closed shops (mostly dark).")]
	public Material shopfrontClosed;

	[Tooltip("Warm white LED strip (awning downlights, architectural accents) instead of neon.")]
	public Material ledWarm;

	[Tooltip("The HD sky is baked: use its fog colour and the brighter night ambient.")]
	public bool hdLook;

	[Tooltip("Fog colour matching the HD sky's horizon haze.")]
	public Color hdFog = new Color(0.25f, 0.21f, 0.18f);

	[Tooltip("Wet asphalt with puddles and rain ripples (CyberpunkCity/Ground).")]
	public Material roadHD;

	[Tooltip("Wet concrete sidewalk slabs (CyberpunkCity/Ground).")]
	public Material sidewalkHD;

	[Tooltip("Tree bark (procedural trees).")]
	public Material treeBark;

	[Tooltip("Alpha-cut leaf clusters (procedural trees), double sided.")]
	public Material treeLeaves;

	[Tooltip("Dense clipped foliage for hedges and topiary.")]
	public Material hedge;

	[Header("Realistic assets (optional, filled by Import Realistic Assets)")]
	public CityPropLibrary props;

	[Header("Interiors")]
	public Material interiorFloor;

	public Material interiorWall;

	public Material interiorCeiling;

	public Material wood;

	public Material[] fabrics;

	[Header("Vehicles & FX")]
	public Material[] vehicleBodies;

	public Material rain;

	public Material skybox;

	public Cubemap reflection;

	public const string LitShader = "Universal Render Pipeline/Lit";

	public const string UnlitShader = "Universal Render Pipeline/Unlit";

	public const string ParticleShader = "Universal Render Pipeline/Particles/Unlit";

	public const string SkyShader = "Skybox/Panoramic";

	public static readonly Color DefaultHorizon = new Color(0.2f, 0.09f, 0.26f);

	public static readonly Color DefaultZenith = new Color(0.01f, 0.012f, 0.03f);

	public static readonly Color RealHorizon = new Color(0.105f, 0.098f, 0.1f);

	public static readonly Color RealZenith = new Color(0.008f, 0.012f, 0.026f);

	public static readonly Color RealGlow = new Color(0.36f, 0.21f, 0.11f);

	public static readonly Color[] RealWallTints = new Color[4]
	{
		new Color(0.72f, 0.7f, 0.66f),
		new Color(0.56f, 0.53f, 0.5f),
		new Color(0.48f, 0.5f, 0.53f),
		new Color(0.8f, 0.78f, 0.74f)
	};

	public bool HasInteriors
	{
		get
		{
			if (interiorFloor != null && interiorWall != null && interiorCeiling != null && wood != null && fabrics != null && fabrics.Length != 0)
			{
				return fabrics[0] != null;
			}
			return false;
		}
	}

	public bool IsValid
	{
		get
		{
			if (facades != null && facades.Length != 0 && facades[0] != null && road != null && neon != null && neon.Length != 0 && signs != null && signs.Length != 0 && billboards != null)
			{
				return billboards.Length != 0;
			}
			return false;
		}
	}

	public static CityMaterialLibrary Create(int seed, Func<Texture2D, Texture2D> textureSink = null, Func<Material, Material> materialSink = null)
	{
		if (textureSink == null)
		{
			textureSink = (Texture2D t) => t;
		}
		if (materialSink == null)
		{
			materialSink = (Material m) => m;
		}
		CityMaterialLibrary cityMaterialLibrary = ScriptableObject.CreateInstance<CityMaterialLibrary>();
		cityMaterialLibrary.name = "CityMaterialLibrary";
		Shader shader = Shader.Find("Universal Render Pipeline/Lit");
		Shader shader2 = Shader.Find("Universal Render Pipeline/Unlit");
		Shader shader3 = Shader.Find("Universal Render Pipeline/Particles/Unlit");
		Shader shader4 = Shader.Find("Skybox/Panoramic");
		if (shader == null || shader2 == null)
		{
			throw new InvalidOperationException("Cyberpunk City needs the Universal Render Pipeline (URP Lit/Unlit shaders not found).");
		}
		Color[] array = new Color[4]
		{
			new Color(0.62f, 0.66f, 0.78f),
			new Color(0.78f, 0.66f, 0.58f),
			new Color(0.42f, 0.48f, 0.62f),
			new Color(0.88f, 0.88f, 0.92f)
		};
		cityMaterialLibrary.facades = new Material[8];
		for (int num = 0; num < 4; num++)
		{
			CityTextures.Facade(num, new Color(0.32f, 0.32f, 0.34f), seed + num * 17, out var albedo, out var emission);
			albedo = textureSink(albedo);
			emission = textureSink(emission);
			for (int num2 = 0; num2 < 2; num2++)
			{
				int num3 = num * 2 + num2;
				Material material = Lit(shader, $"Facade_{num}_{num2}", array[(num + num2 * 2) % array.Length], 0f, 1f, albedo, smoothnessFromAlbedoAlpha: true);
				SetEmission(material, emission, Color.white * (1.4f + 0.3f * (float)num2));
				cityMaterialLibrary.facades[num3] = materialSink(material);
			}
		}
		Texture2D baseMap = textureSink(CityTextures.Panels(seed + 3));
		Texture2D baseMap2 = textureSink(CityTextures.Roof(seed + 4));
		cityMaterialLibrary.roof = materialSink(Lit(shader, "Roof", Color.white, 0f, 0.35f, baseMap2, smoothnessFromAlbedoAlpha: false));
		cityMaterialLibrary.concrete = materialSink(Lit(shader, "Concrete", new Color(0.26f, 0.26f, 0.29f), 0f, 0.4f, baseMap, smoothnessFromAlbedoAlpha: false));
		cityMaterialLibrary.darkMetal = materialSink(Lit(shader, "DarkMetal", new Color(0.11f, 0.11f, 0.13f), 0.7f, 0.65f, baseMap, smoothnessFromAlbedoAlpha: false));
		cityMaterialLibrary.darkGlass = materialSink(Lit(shader, "DarkGlass", new Color(0.02f, 0.03f, 0.05f), 0.9f, 0.95f, null, smoothnessFromAlbedoAlpha: false));
		cityMaterialLibrary.road = materialSink(Lit(shader, "Road", Color.white, 0f, 1f, textureSink(CityTextures.Road(seed + 5)), smoothnessFromAlbedoAlpha: true));
		cityMaterialLibrary.asphalt = materialSink(Lit(shader, "Asphalt", Color.white, 0f, 1f, textureSink(CityTextures.AsphaltPlain(seed + 6)), smoothnessFromAlbedoAlpha: true));
		cityMaterialLibrary.sidewalk = materialSink(Lit(shader, "Sidewalk", Color.white, 0f, 1f, textureSink(CityTextures.Sidewalk(seed + 7)), smoothnessFromAlbedoAlpha: true));
		cityMaterialLibrary.paint = materialSink(Lit(shader, "RoadPaint", new Color(0.55f, 0.55f, 0.55f), 0f, 0.6f, null, smoothnessFromAlbedoAlpha: false));
		Color[] neonColors = CityTextures.NeonColors;
		cityMaterialLibrary.neon = new Material[neonColors.Length];
		for (int num4 = 0; num4 < neonColors.Length; num4++)
		{
			cityMaterialLibrary.neon[num4] = materialSink(Unlit(shader2, $"Neon_{num4}", neonColors[num4] * 6f, null));
		}
		cityMaterialLibrary.neonFlicker = new Material[4];
		for (int num5 = 0; num5 < cityMaterialLibrary.neonFlicker.Length; num5++)
		{
			cityMaterialLibrary.neonFlicker[num5] = materialSink(Unlit(shader2, $"NeonFlicker_{num5}", neonColors[num5 * 3 % neonColors.Length] * 6f, null));
		}
		cityMaterialLibrary.blinkRed = new Material[3];
		for (int num6 = 0; num6 < cityMaterialLibrary.blinkRed.Length; num6++)
		{
			cityMaterialLibrary.blinkRed[num6] = materialSink(Unlit(shader2, $"BlinkRed_{num6}", new Color(1f, 0.05f, 0.05f) * 10f, null));
		}
		cityMaterialLibrary.lampWarm = materialSink(Unlit(shader2, "LampWarm", new Color(1f, 0.68f, 0.38f) * 7f, null));
		cityMaterialLibrary.lampCool = materialSink(Unlit(shader2, "LampCool", new Color(0.55f, 0.8f, 1f) * 7f, null));
		cityMaterialLibrary.headlight = materialSink(Unlit(shader2, "Headlight", new Color(1f, 0.95f, 0.85f) * 10f, null));
		cityMaterialLibrary.taillight = materialSink(Unlit(shader2, "Taillight", new Color(1f, 0.04f, 0.08f) * 8f, null));
		Texture2D texture2D = CityTextures.Glyphs(seed + 8);
		Texture2D texture2D2 = textureSink(CityTextures.Ads(seed + 9, texture2D));
		Texture2D texture2D3 = textureSink(texture2D);
		cityMaterialLibrary.signs = new Material[neonColors.Length];
		for (int num7 = 0; num7 < neonColors.Length; num7++)
		{
			Material material2 = Lit(shader, $"Sign_{num7}", new Color(0.02f, 0.02f, 0.025f), 0.2f, 0.8f, null, smoothnessFromAlbedoAlpha: false);
			material2.SetTexture("_BaseMap", texture2D3);
			material2.SetColor("_BaseColor", new Color(0.03f, 0.03f, 0.035f));
			SetEmission(material2, texture2D3, neonColors[num7] * 5f);
			cityMaterialLibrary.signs[num7] = materialSink(material2);
		}
		cityMaterialLibrary.billboards = new Material[3];
		for (int num8 = 0; num8 < cityMaterialLibrary.billboards.Length; num8++)
		{
			Material material3 = Lit(shader, $"Billboard_{num8}", new Color(0.02f, 0.02f, 0.02f), 0f, 0.9f, texture2D2, smoothnessFromAlbedoAlpha: false);
			SetEmission(material3, texture2D2, Color.white * 3.2f);
			cityMaterialLibrary.billboards[num8] = materialSink(material3);
		}
		cityMaterialLibrary.tickers = new Material[3];
		for (int num9 = 0; num9 < cityMaterialLibrary.tickers.Length; num9++)
		{
			cityMaterialLibrary.tickers[num9] = materialSink(Unlit(shader2, $"Ticker_{num9}", neonColors[(num9 * 2 + 1) % neonColors.Length] * 4f, texture2D3));
		}
		Texture2D map = textureSink(CityTextures.Hologram());
		cityMaterialLibrary.holograms = new Material[2];
		cityMaterialLibrary.holograms[0] = materialSink(Transparent(Unlit(shader2, "Hologram_Cyan", Hdr(new Color(0.1f, 0.85f, 1f), 2.5f, 0.8f), map), additive: true, twoSided: true));
		cityMaterialLibrary.holograms[1] = materialSink(Transparent(Unlit(shader2, "Hologram_Pink", Hdr(new Color(1f, 0.15f, 0.7f), 2.5f, 0.8f), map), additive: true, twoSided: true));
		cityMaterialLibrary.beam = materialSink(Transparent(Unlit(shader2, "SearchlightBeam", new Color(0.55f, 0.65f, 1f, 0.16f), textureSink(CityTextures.BeamGradient())), additive: true, twoSided: true));
		Color[] array2 = new Color[4]
		{
			new Color(0.06f, 0.06f, 0.07f),
			new Color(0.5f, 0.52f, 0.55f),
			new Color(0.35f, 0.04f, 0.08f),
			new Color(0.05f, 0.12f, 0.2f)
		};
		cityMaterialLibrary.vehicleBodies = new Material[array2.Length];
		for (int num10 = 0; num10 < array2.Length; num10++)
		{
			cityMaterialLibrary.vehicleBodies[num10] = materialSink(Lit(shader, $"VehicleBody_{num10}", array2[num10], 0.8f, 0.8f, baseMap, smoothnessFromAlbedoAlpha: false));
		}
		Texture2D value = textureSink(CityTextures.RainStreak());
		Material material4 = new Material((shader3 != null) ? shader3 : shader2)
		{
			name = "Rain"
		};
		material4.SetTexture("_BaseMap", value);
		material4.SetColor("_BaseColor", new Color(0.65f, 0.75f, 1f, 0.6f));
		cityMaterialLibrary.rain = materialSink(Transparent(material4, additive: true, twoSided: true));
		AddInteriors(cityMaterialLibrary, seed, textureSink, materialSink);
		cityMaterialLibrary.reflection = CityTextures.ReflectionCubemap(DefaultHorizon, DefaultZenith, new Color(0.35f, 0.08f, 0.3f), seed + 10);
		if (shader4 != null)
		{
			Texture2D value2 = textureSink(CityTextures.Sky(DefaultHorizon, DefaultZenith, new Color(0.35f, 0.08f, 0.3f)));
			Material material5 = new Material(shader4)
			{
				name = "CitySkybox"
			};
			material5.SetTexture("_MainTex", value2);
			material5.SetFloat("_Mapping", 1f);
			material5.SetFloat("_Exposure", 1f);
			material5.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f));
			cityMaterialLibrary.skybox = materialSink(material5);
		}
		return cityMaterialLibrary;
	}

	public static void AddInteriors(CityMaterialLibrary lib, int seed, Func<Texture2D, Texture2D> textureSink = null, Func<Material, Material> materialSink = null)
	{
		if (textureSink == null)
		{
			textureSink = (Texture2D t) => t;
		}
		if (materialSink == null)
		{
			materialSink = (Material m) => m;
		}
		Shader shader = Shader.Find("Universal Render Pipeline/Lit");
		if (shader == null)
		{
			throw new InvalidOperationException("URP Lit shader not found.");
		}
		lib.interiorFloor = materialSink(Lit(shader, "InteriorFloor", Color.white, 0f, 1f, textureSink(CityTextures.InteriorFloor(seed + 11)), smoothnessFromAlbedoAlpha: true));
		lib.interiorWall = materialSink(Lit(shader, "InteriorWall", Color.white, 0f, 1f, textureSink(CityTextures.InteriorWall(seed + 12)), smoothnessFromAlbedoAlpha: true));
		lib.interiorCeiling = materialSink(Lit(shader, "InteriorCeiling", Color.white, 0f, 0.3f, textureSink(CityTextures.InteriorCeiling(seed + 13)), smoothnessFromAlbedoAlpha: false));
		Texture2D baseMap = ((lib.darkMetal != null) ? (lib.darkMetal.GetTexture("_BaseMap") as Texture2D) : null);
		lib.wood = materialSink(Lit(shader, "Wood", new Color(0.3f, 0.16f, 0.08f), 0f, 0.45f, baseMap, smoothnessFromAlbedoAlpha: false));
		Color[] array = new Color[4]
		{
			new Color(0.32f, 0.03f, 0.08f),
			new Color(0.02f, 0.2f, 0.24f),
			new Color(0.16f, 0.05f, 0.28f),
			new Color(0.05f, 0.05f, 0.06f)
		};
		lib.fabrics = new Material[array.Length];
		for (int num = 0; num < array.Length; num++)
		{
			lib.fabrics[num] = materialSink(Lit(shader, $"Fabric_{num}", array[num], 0f, (num == 3) ? 0.7f : 0.25f, null, smoothnessFromAlbedoAlpha: false));
		}
	}

	public static void DestroyRuntime(CityMaterialLibrary lib)
	{
		if (lib == null)
		{
			return;
		}
		HashSet<Texture> hashSet = new HashSet<Texture>();
		HashSet<Material> mats = new HashSet<Material>();
		AddAll(lib.facades);
		AddAll(lib.neon);
		AddAll(lib.neonFlicker);
		AddAll(lib.blinkRed);
		AddAll(lib.signs);
		AddAll(lib.billboards);
		AddAll(lib.tickers);
		AddAll(lib.holograms);
		AddAll(lib.vehicleBodies);
		AddAll(lib.fabrics);
		Add(lib.interiorFloor);
		Add(lib.interiorWall);
		Add(lib.interiorCeiling);
		Add(lib.wood);
		Material[] array = new Material[15]
		{
			lib.roof, lib.concrete, lib.darkMetal, lib.darkGlass, lib.road, lib.asphalt, lib.sidewalk, lib.paint, lib.lampWarm, lib.lampCool,
			lib.headlight, lib.taillight, lib.beam, lib.rain, lib.skybox
		};
		for (int i = 0; i < array.Length; i++)
		{
			Add(array[i]);
		}
		foreach (Material item in mats)
		{
			int[] texturePropertyNameIDs = item.GetTexturePropertyNameIDs();
			foreach (int nameID in texturePropertyNameIDs)
			{
				Texture texture = item.GetTexture(nameID);
				if (texture != null)
				{
					hashSet.Add(texture);
				}
			}
		}
		if (lib.reflection != null)
		{
			hashSet.Add(lib.reflection);
		}
		foreach (Texture item2 in hashSet)
		{
			Kill(item2);
		}
		foreach (Material item3 in mats)
		{
			Kill(item3);
		}
		Kill(lib);
		void Add(Material m)
		{
			if (m != null)
			{
				mats.Add(m);
			}
		}
		void AddAll(Material[] arr)
		{
			if (arr != null)
			{
				for (int j = 0; j < arr.Length; j++)
				{
					Add(arr[j]);
				}
			}
		}
		static void Kill(UnityEngine.Object o)
		{
			if (Application.isPlaying)
			{
				UnityEngine.Object.Destroy(o);
			}
			else
			{
				UnityEngine.Object.DestroyImmediate(o);
			}
		}
	}

	private static Color Hdr(Color c, float intensity, float alpha)
	{
		return new Color(c.r * intensity, c.g * intensity, c.b * intensity, alpha);
	}

	private static Material Lit(Shader shader, string name, Color color, float metallic, float smoothness, Texture2D baseMap, bool smoothnessFromAlbedoAlpha)
	{
		Material material = new Material(shader)
		{
			name = name
		};
		material.SetColor("_BaseColor", color);
		if (baseMap != null)
		{
			material.SetTexture("_BaseMap", baseMap);
		}
		material.SetFloat("_Metallic", metallic);
		material.SetFloat("_Smoothness", smoothness);
		if (smoothnessFromAlbedoAlpha)
		{
			material.SetFloat("_SmoothnessTextureChannel", 1f);
			material.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
		}
		material.enableInstancing = true;
		return material;
	}

	private static void SetEmission(Material m, Texture2D map, Color hdr)
	{
		m.EnableKeyword("_EMISSION");
		m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
		if (map != null)
		{
			m.SetTexture("_EmissionMap", map);
		}
		m.SetColor("_EmissionColor", hdr);
	}

	private static Material Unlit(Shader shader, string name, Color hdr, Texture2D map)
	{
		Material material = new Material(shader)
		{
			name = name
		};
		material.SetColor("_BaseColor", hdr);
		if (map != null)
		{
			material.SetTexture("_BaseMap", map);
		}
		material.enableInstancing = true;
		return material;
	}

	public static Material Transparent(Material m, bool additive, bool twoSided)
	{
		m.SetFloat("_Surface", 1f);
		m.SetFloat("_Blend", additive ? 2f : 0f);
		m.SetFloat("_SrcBlend", 5f);
		m.SetFloat("_DstBlend", additive ? 1f : 10f);
		m.SetFloat("_SrcBlendAlpha", 1f);
		m.SetFloat("_DstBlendAlpha", additive ? 1f : 10f);
		m.SetFloat("_ZWrite", 0f);
		m.SetFloat("_Cull", twoSided ? 0f : 2f);
		m.SetOverrideTag("RenderType", "Transparent");
		m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
		m.renderQueue = 3000;
		m.SetShaderPassEnabled("DepthOnly", enabled: false);
		m.SetShaderPassEnabled("ShadowCaster", enabled: false);
		return m;
	}
}
