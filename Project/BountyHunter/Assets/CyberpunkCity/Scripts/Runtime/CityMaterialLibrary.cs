using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity
{
    /// <summary>
    /// Every material the city uses. Created procedurally; the editor tooling saves it (plus its textures
    /// as PNGs and materials as .mat files) under Assets/CyberpunkCity/Generated so the scene is self-contained.
    /// </summary>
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

        public static readonly Color DefaultHorizon = new Color(0.20f, 0.09f, 0.26f);
        public static readonly Color DefaultZenith = new Color(0.01f, 0.012f, 0.03f);
        // Realistic night: smoggy grey-brown haze, sodium light pollution near the horizon, dark navy zenith.
        public static readonly Color RealHorizon = new Color(0.105f, 0.098f, 0.1f);
        public static readonly Color RealZenith = new Color(0.008f, 0.012f, 0.026f);
        public static readonly Color RealGlow = new Color(0.36f, 0.21f, 0.11f);
        public static readonly Color[] RealWallTints =
        {
            new Color(0.72f, 0.70f, 0.66f), new Color(0.56f, 0.53f, 0.50f), new Color(0.48f, 0.50f, 0.53f), new Color(0.80f, 0.78f, 0.74f),
        };

        public bool HasInteriors =>
            interiorFloor != null && interiorWall != null && interiorCeiling != null && wood != null &&
            fabrics != null && fabrics.Length > 0 && fabrics[0] != null;

        public bool IsValid =>
            facades != null && facades.Length > 0 && facades[0] != null && road != null && neon != null &&
            neon.Length > 0 && signs != null && signs.Length > 0 && billboards != null && billboards.Length > 0;

        /// <summary>
        /// Builds a fresh library. <paramref name="textureSink"/> lets the editor persist each texture and return
        /// the saved asset; <paramref name="materialSink"/> does the same for materials. At runtime both are identity.
        /// </summary>
        public static CityMaterialLibrary Create(int seed, Func<Texture2D, Texture2D> textureSink = null,
                                                 Func<Material, Material> materialSink = null)
        {
            textureSink ??= t => t;
            materialSink ??= m => m;
            var lib = CreateInstance<CityMaterialLibrary>();
            lib.name = "CityMaterialLibrary";

            Shader lit = Shader.Find(LitShader), unlit = Shader.Find(UnlitShader);
            Shader particle = Shader.Find(ParticleShader), sky = Shader.Find(SkyShader);
            if (lit == null || unlit == null)
                throw new InvalidOperationException("Cyberpunk City needs the Universal Render Pipeline (URP Lit/Unlit shaders not found).");

            // ---- Facades: 4 window styles x 2 wall tints ----
            Color[] tints =
            {
                new Color(0.62f, 0.66f, 0.78f), new Color(0.78f, 0.66f, 0.58f),
                new Color(0.42f, 0.48f, 0.62f), new Color(0.88f, 0.88f, 0.92f),
            };
            lib.facades = new Material[8];
            for (int style = 0; style < 4; style++)
            {
                CityTextures.Facade(style, new Color(0.32f, 0.32f, 0.34f), seed + style * 17, out var alb, out var emi);
                alb = textureSink(alb); emi = textureSink(emi);
                for (int v = 0; v < 2; v++)
                {
                    int i = style * 2 + v;
                    var m = Lit(lit, $"Facade_{style}_{v}", tints[(style + v * 2) % tints.Length], 0f, 1f, alb, true);
                    SetEmission(m, emi, Color.white * (1.4f + 0.3f * v));
                    lib.facades[i] = materialSink(m);
                }
            }

            var panels = textureSink(CityTextures.Panels(seed + 3));
            var roofTex = textureSink(CityTextures.Roof(seed + 4));
            lib.roof = materialSink(Lit(lit, "Roof", Color.white, 0f, 0.35f, roofTex, false));
            lib.concrete = materialSink(Lit(lit, "Concrete", new Color(0.26f, 0.26f, 0.29f), 0f, 0.4f, panels, false));
            lib.darkMetal = materialSink(Lit(lit, "DarkMetal", new Color(0.11f, 0.11f, 0.13f), 0.7f, 0.65f, panels, false));
            lib.darkGlass = materialSink(Lit(lit, "DarkGlass", new Color(0.02f, 0.03f, 0.05f), 0.9f, 0.95f, null, false));

            // ---- Streets (smoothness lives in the albedo alpha = puddles) ----
            lib.road = materialSink(Lit(lit, "Road", Color.white, 0f, 1f, textureSink(CityTextures.Road(seed + 5)), true));
            lib.asphalt = materialSink(Lit(lit, "Asphalt", Color.white, 0f, 1f, textureSink(CityTextures.AsphaltPlain(seed + 6)), true));
            lib.sidewalk = materialSink(Lit(lit, "Sidewalk", Color.white, 0f, 1f, textureSink(CityTextures.Sidewalk(seed + 7)), true));
            lib.paint = materialSink(Lit(lit, "RoadPaint", new Color(0.55f, 0.55f, 0.55f), 0f, 0.6f, null, false));

            // ---- Neon ----
            var neonColors = CityTextures.NeonColors;
            lib.neon = new Material[neonColors.Length];
            for (int i = 0; i < neonColors.Length; i++)
                lib.neon[i] = materialSink(Unlit(unlit, $"Neon_{i}", neonColors[i] * 6f, null));
            lib.neonFlicker = new Material[4];
            for (int i = 0; i < lib.neonFlicker.Length; i++)
                lib.neonFlicker[i] = materialSink(Unlit(unlit, $"NeonFlicker_{i}", neonColors[(i * 3) % neonColors.Length] * 6f, null));
            lib.blinkRed = new Material[3];
            for (int i = 0; i < lib.blinkRed.Length; i++)
                lib.blinkRed[i] = materialSink(Unlit(unlit, $"BlinkRed_{i}", new Color(1f, 0.05f, 0.05f) * 10f, null));
            lib.lampWarm = materialSink(Unlit(unlit, "LampWarm", new Color(1f, 0.68f, 0.38f) * 7f, null));
            lib.lampCool = materialSink(Unlit(unlit, "LampCool", new Color(0.55f, 0.8f, 1f) * 7f, null));
            lib.headlight = materialSink(Unlit(unlit, "Headlight", new Color(1f, 0.95f, 0.85f) * 10f, null));
            lib.taillight = materialSink(Unlit(unlit, "Taillight", new Color(1f, 0.04f, 0.08f) * 8f, null));

            // ---- Signage ----
            var glyphsRaw = CityTextures.Glyphs(seed + 8);
            var adsTex = textureSink(CityTextures.Ads(seed + 9, glyphsRaw));
            var glyphs = textureSink(glyphsRaw);
            lib.signs = new Material[neonColors.Length];
            for (int i = 0; i < neonColors.Length; i++)
            {
                var m = Lit(lit, $"Sign_{i}", new Color(0.02f, 0.02f, 0.025f), 0.2f, 0.8f, null, false);
                m.SetTexture("_BaseMap", glyphs); // shares UVs with the emission map (URP uses _BaseMap_ST for both)
                m.SetColor("_BaseColor", new Color(0.03f, 0.03f, 0.035f));
                SetEmission(m, glyphs, neonColors[i] * 5f);
                lib.signs[i] = materialSink(m);
            }
            lib.billboards = new Material[3];
            for (int i = 0; i < lib.billboards.Length; i++)
            {
                var m = Lit(lit, $"Billboard_{i}", new Color(0.02f, 0.02f, 0.02f), 0f, 0.9f, adsTex, false);
                SetEmission(m, adsTex, Color.white * 3.2f);
                lib.billboards[i] = materialSink(m);
            }
            lib.tickers = new Material[3];
            for (int i = 0; i < lib.tickers.Length; i++)
                lib.tickers[i] = materialSink(Unlit(unlit, $"Ticker_{i}", neonColors[(i * 2 + 1) % neonColors.Length] * 4f, glyphs));

            var holoTex = textureSink(CityTextures.Hologram());
            lib.holograms = new Material[2];
            lib.holograms[0] = materialSink(Transparent(Unlit(unlit, "Hologram_Cyan", Hdr(new Color(0.1f, 0.85f, 1f), 2.5f, 0.8f), holoTex), true, true));
            lib.holograms[1] = materialSink(Transparent(Unlit(unlit, "Hologram_Pink", Hdr(new Color(1f, 0.15f, 0.7f), 2.5f, 0.8f), holoTex), true, true));
            lib.beam = materialSink(Transparent(Unlit(unlit, "SearchlightBeam", new Color(0.55f, 0.65f, 1f, 0.16f), textureSink(CityTextures.BeamGradient())), true, true));

            // ---- Vehicles ----
            Color[] bodies = { new Color(0.06f, 0.06f, 0.07f), new Color(0.5f, 0.52f, 0.55f), new Color(0.35f, 0.04f, 0.08f), new Color(0.05f, 0.12f, 0.2f) };
            lib.vehicleBodies = new Material[bodies.Length];
            for (int i = 0; i < bodies.Length; i++)
                lib.vehicleBodies[i] = materialSink(Lit(lit, $"VehicleBody_{i}", bodies[i], 0.8f, 0.8f, panels, false));

            // ---- FX ----
            var rainTex = textureSink(CityTextures.RainStreak());
            var rainMat = new Material(particle != null ? particle : unlit) { name = "Rain" };
            rainMat.SetTexture("_BaseMap", rainTex);
            rainMat.SetColor("_BaseColor", new Color(0.65f, 0.75f, 1f, 0.6f));
            lib.rain = materialSink(Transparent(rainMat, true, true));

            AddInteriors(lib, seed, textureSink, materialSink);

            lib.reflection = CityTextures.ReflectionCubemap(DefaultHorizon, DefaultZenith, new Color(0.35f, 0.08f, 0.3f), seed + 10);

            if (sky != null)
            {
                var skyTex = textureSink(CityTextures.Sky(DefaultHorizon, DefaultZenith, new Color(0.35f, 0.08f, 0.3f)));
                var s = new Material(sky) { name = "CitySkybox" };
                s.SetTexture("_MainTex", skyTex);
                s.SetFloat("_Mapping", 1f);
                s.SetFloat("_Exposure", 1f);
                s.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f));
                lib.skybox = materialSink(s);
            }
            return lib;
        }

        /// <summary>Adds the interior materials (floor, walls, ceiling, wood, fabrics) to a library.</summary>
        public static void AddInteriors(CityMaterialLibrary lib, int seed, Func<Texture2D, Texture2D> textureSink = null,
                                        Func<Material, Material> materialSink = null)
        {
            textureSink ??= t => t;
            materialSink ??= m => m;
            Shader lit = Shader.Find(LitShader);
            if (lit == null) throw new InvalidOperationException("URP Lit shader not found.");
            lib.interiorFloor = materialSink(Lit(lit, "InteriorFloor", Color.white, 0f, 1f, textureSink(CityTextures.InteriorFloor(seed + 11)), true));
            lib.interiorWall = materialSink(Lit(lit, "InteriorWall", Color.white, 0f, 1f, textureSink(CityTextures.InteriorWall(seed + 12)), true));
            lib.interiorCeiling = materialSink(Lit(lit, "InteriorCeiling", Color.white, 0f, 0.3f, textureSink(CityTextures.InteriorCeiling(seed + 13)), false));
            var panels = lib.darkMetal != null ? lib.darkMetal.GetTexture("_BaseMap") as Texture2D : null;
            lib.wood = materialSink(Lit(lit, "Wood", new Color(0.3f, 0.16f, 0.08f), 0f, 0.45f, panels, false));
            Color[] fabricColors =
            {
                new Color(0.32f, 0.03f, 0.08f), new Color(0.02f, 0.2f, 0.24f),
                new Color(0.16f, 0.05f, 0.28f), new Color(0.05f, 0.05f, 0.06f),
            };
            lib.fabrics = new Material[fabricColors.Length];
            for (int i = 0; i < fabricColors.Length; i++)
                lib.fabrics[i] = materialSink(Lit(lit, $"Fabric_{i}", fabricColors[i], 0f, i == 3 ? 0.7f : 0.25f, null, false));
        }

        /// <summary>Destroys a library created at runtime (not saved as assets), including its textures.</summary>
        public static void DestroyRuntime(CityMaterialLibrary lib)
        {
            if (lib == null) return;
            var textures = new System.Collections.Generic.HashSet<Texture>();
            var mats = new System.Collections.Generic.HashSet<Material>();
            void Add(Material m) { if (m != null) mats.Add(m); }
            void AddAll(Material[] arr) { if (arr != null) foreach (var m in arr) Add(m); }
            AddAll(lib.facades); AddAll(lib.neon); AddAll(lib.neonFlicker); AddAll(lib.blinkRed); AddAll(lib.signs);
            AddAll(lib.billboards); AddAll(lib.tickers); AddAll(lib.holograms); AddAll(lib.vehicleBodies); AddAll(lib.fabrics);
            Add(lib.interiorFloor); Add(lib.interiorWall); Add(lib.interiorCeiling); Add(lib.wood);
            foreach (var m in new[] { lib.roof, lib.concrete, lib.darkMetal, lib.darkGlass, lib.road, lib.asphalt, lib.sidewalk,
                                      lib.paint, lib.lampWarm, lib.lampCool, lib.headlight, lib.taillight, lib.beam, lib.rain, lib.skybox }) Add(m);
            foreach (var m in mats)
                foreach (var id in m.GetTexturePropertyNameIDs())
                {
                    var t = m.GetTexture(id);
                    if (t != null) textures.Add(t);
                }
            if (lib.reflection != null) textures.Add(lib.reflection);
            void Kill(UnityEngine.Object o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
            foreach (var t in textures) Kill(t);
            foreach (var m in mats) Kill(m);
            Kill(lib);
        }

        // ---------- material helpers ----------

        static Color Hdr(Color c, float intensity, float alpha) => new Color(c.r * intensity, c.g * intensity, c.b * intensity, alpha);

        static Material Lit(Shader shader, string name, Color color, float metallic, float smoothness, Texture2D baseMap, bool smoothnessFromAlbedoAlpha)
        {
            var m = new Material(shader) { name = name };
            m.SetColor("_BaseColor", color);
            if (baseMap != null) m.SetTexture("_BaseMap", baseMap);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            if (smoothnessFromAlbedoAlpha)
            {
                m.SetFloat("_SmoothnessTextureChannel", 1f);
                m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            }
            m.enableInstancing = true;
            return m;
        }

        static void SetEmission(Material m, Texture2D map, Color hdr)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            if (map != null) m.SetTexture("_EmissionMap", map);
            m.SetColor("_EmissionColor", hdr);
        }

        static Material Unlit(Shader shader, string name, Color hdr, Texture2D map)
        {
            var m = new Material(shader) { name = name };
            m.SetColor("_BaseColor", hdr);
            if (map != null) m.SetTexture("_BaseMap", map);
            m.enableInstancing = true;
            return m;
        }

        public static Material Transparent(Material m, bool additive, bool twoSided)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", twoSided ? 0f : 2f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("ShadowCaster", false);
            return m;
        }
    }
}
