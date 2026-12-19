using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CyberpunkCity.EditorTools
{
    /// <summary>
    /// Builds the HD city look into the generated material library: real cladding (brick, board-formed and precast
    /// concrete, metal panels) on the facades with procedurally drawn, recessed windows and furnished rooms, a
    /// photographic night sky and matching reflections. Run from Tools ▸ Cyberpunk City ▸ Build HD City Look, or in
    /// batch mode with -executeMethod CyberpunkCity.EditorTools.CityHDLook.BuildBatch (imports the CC0 downloads in
    /// CITY_CC0_DIR first when that is set).
    /// </summary>
    public static class CityHDLook
    {
        // One look per facade material (index = window style * 2 + variant).
        struct Look
        {
            public Func<CityPropLibrary, Material> clad;
            public Color tint, frame, trim, glass;
            public float tileMeters, smooth, metal, normal;
            public bool trimOn;
        }

        static readonly Look[] Looks =
        {
            // 0: punched windows, red brick, white frames, stone sills and lintels
            new Look { clad = p => p.brickRed, tint = new Color(0.95f, 0.95f, 0.95f), tileMeters = 1.75f, smooth = 1.25f, metal = 0f, normal = 1f,
                       frame = new Color(0.78f, 0.77f, 0.74f, 0f), trim = new Color(0.62f, 0.6f, 0.56f), trimOn = true, glass = new Color(0.02f, 0.024f, 0.028f) },
            // 1: punched windows, pale brick, bronze frames
            new Look { clad = p => p.brickPale, tint = new Color(0.9f, 0.88f, 0.86f), tileMeters = 1.75f, smooth = 1.25f, metal = 0f, normal = 1f,
                       frame = new Color(0.09f, 0.075f, 0.06f, 0.7f), trim = new Color(0.7f, 0.68f, 0.64f), trimOn = true, glass = new Color(0.02f, 0.024f, 0.028f) },
            // 2: ribbon windows, board-formed concrete, dark aluminium
            new Look { clad = p => p.concreteBoard, tint = new Color(0.95f, 0.95f, 0.95f), tileMeters = 2.33f, smooth = 1.2f, metal = 0f, normal = 0.9f,
                       frame = new Color(0.06f, 0.065f, 0.07f, 0.85f), trim = Color.grey, trimOn = false, glass = new Color(0.018f, 0.022f, 0.027f) },
            // 3: ribbon windows, light precast concrete, silver frames
            new Look { clad = p => p.concretePrecast, tint = new Color(0.98f, 0.96f, 0.92f), tileMeters = 2.8f, smooth = 1.2f, metal = 0f, normal = 0.8f,
                       frame = new Color(0.55f, 0.56f, 0.58f, 0.9f), trim = Color.grey, trimOn = false, glass = new Color(0.02f, 0.025f, 0.03f) },
            // 4: slit windows, dark glazed brick, black steel, granite sills
            new Look { clad = p => p.brickDark, tint = Color.white, tileMeters = 1.75f, smooth = 1.3f, metal = 0f, normal = 1f,
                       frame = new Color(0.03f, 0.03f, 0.035f, 0.7f), trim = new Color(0.2f, 0.2f, 0.21f), trimOn = true, glass = new Color(0.016f, 0.02f, 0.025f) },
            // 5: slit windows, metal panel cladding
            new Look { clad = p => p.metalPanels, tint = new Color(0.55f, 0.57f, 0.6f), tileMeters = 2.8f, smooth = 1f, metal = 1f, normal = 1f,
                       frame = new Color(0.05f, 0.05f, 0.055f, 0.8f), trim = Color.grey, trimOn = false, glass = new Color(0.018f, 0.022f, 0.027f) },
            // 6: curtain wall, blue-grey glass, dark spandrels
            new Look { clad = p => p.blackMetal, tint = new Color(0.4f, 0.42f, 0.45f), tileMeters = 2f, smooth = 1f, metal = 1f, normal = 1f,
                       frame = new Color(0.05f, 0.055f, 0.06f, 0.9f), trim = Color.grey, trimOn = false, glass = new Color(0.012f, 0.02f, 0.03f) },
            // 7: curtain wall, green-grey glass, silver mullions
            new Look { clad = p => p.metalPanels, tint = new Color(0.62f, 0.64f, 0.66f), tileMeters = 2.8f, smooth = 1f, metal = 1f, normal = 1f,
                       frame = new Color(0.45f, 0.46f, 0.48f, 0.9f), trim = Color.grey, trimOn = false, glass = new Color(0.018f, 0.028f, 0.026f) },
        };

        [MenuItem("Tools/Cyberpunk City/Build HD City Look", priority = 23)]
        static void BuildMenu()
        {
            Build();
            foreach (var gen in Object.FindObjectsByType<CyberpunkCityGenerator>())
                if (gen.isActiveAndEnabled) gen.Generate();
        }

        /// <summary>Batch entry: optional CC0 import (CITY_CC0_DIR, CITY_IMPORT_ONLY), then the HD look; exits Unity.</summary>
        public static void BuildBatch()
        {
            int code = 0;
            try
            {
                string dir = Environment.GetEnvironmentVariable("CITY_CC0_DIR");
                if (!string.IsNullOrEmpty(dir) && System.IO.Directory.Exists(dir))
                {
                    string only = Environment.GetEnvironmentVariable("CITY_IMPORT_ONLY");
                    CityAssetImporter.Import(dir, string.IsNullOrEmpty(only) ? null : new HashSet<string>(only.Split(',')));   // applies the HD look too
                }
                else Build();
                Debug.Log("[HD] Build done");
            }
            catch (Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        public static void Build()
        {
            var lib = CyberpunkCityMenu.EnsureLibrary(2077);
            var props = AssetDatabase.LoadAssetAtPath<CityPropLibrary>(CityAssetImporter.PropLibraryPath);
            if (props == null) { Debug.LogWarning("[Cyberpunk City] Import the realistic assets first."); return; }
            Apply(lib, props);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Applies the HD look to the library (called by the importer and the material upgrade too).</summary>
        public static void Apply(CityMaterialLibrary lib, CityPropLibrary props)
        {
            if (lib == null || props == null) return;
            lib.props = props;
            Facades(lib, props);
            Shopfronts(lib, props);
            Signs(lib);
            Ground(lib, props);
            Foliage(lib);
            Sky(lib);
            EditorUtility.SetDirty(lib);
        }

        /// <summary>Wet asphalt and concrete sidewalk slabs (CyberpunkCity/Ground: puddles, ripples, anti-tiling).</summary>
        static void Ground(CityMaterialLibrary lib, CityPropLibrary props)
        {
            var shader = Shader.Find("CyberpunkCity/Ground");
            if (shader == null) { Debug.LogError("[HD] Ground shader missing"); return; }
            Material Make(string name, Material src, Color tint, float smooth, float wet, float puddles, float puddleSize, float darken)
            {
                if (src == null) return null;
                var m = new Material(shader) { name = name, enableInstancing = true };
                m.SetTexture("_BaseMap", src.GetTexture("_BaseMap"));
                m.SetTexture("_BumpMap", src.GetTexture("_BumpMap"));
                m.SetTexture("_MetallicGlossMap", src.HasProperty("_MetallicGlossMap") ? src.GetTexture("_MetallicGlossMap") : null);
                m.SetColor("_BaseColor", tint);
                m.SetFloat("_BumpScale", 1f);
                m.SetFloat("_Smoothness", smooth);
                m.SetFloat("_Wetness", wet);
                m.SetFloat("_PuddleAmount", puddles);
                m.SetFloat("_PuddleScale", puddleSize);
                m.SetFloat("_WetDarken", darken);
                m.SetFloat("_MacroScale", 0.23f);
                return CyberpunkCityMenu.SaveMaterial(m);
            }
            lib.roadHD = Make("RoadHD", props.asphalt, new Color(0.82f, 0.82f, 0.82f), 0.85f, 0.9f, 0.45f, 6f, 0.45f);
            lib.sidewalkHD = Make("SidewalkHD", props.paversSlab != null ? props.paversSlab : props.pavers,
                new Color(0.9f, 0.9f, 0.94f), 0.75f, 0.85f, 0.25f, 4f, 0.32f);
        }

        /// <summary>Bark, alpha-cut leaf clusters and clipped hedges for the procedural trees (CityTrees).</summary>
        static void Foliage(CityMaterialLibrary lib)
        {
            var lit = Shader.Find(CityMaterialLibrary.LitShader);
            SaveLeafAtlas(CityFoliageBaker.LeafAtlas(), out var leafTex);
            CityFoliageBaker.Bark(512, out var barkA, out var barkN);
            barkA = CyberpunkCityMenu.SaveTexture(barkA);
            barkN = CyberpunkCityMenu.SaveTexture(barkN);
            var hedgeTex = CyberpunkCityMenu.SaveTexture(CityFoliageBaker.Hedge());

            var bark = new Material(lit) { name = "TreeBark", enableInstancing = true };
            bark.SetTexture("_BaseMap", barkA);
            bark.SetTexture("_BumpMap", barkN);
            bark.SetFloat("_BumpScale", 1.2f);
            bark.EnableKeyword("_NORMALMAP");
            bark.SetColor("_BaseColor", Color.white);
            bark.SetFloat("_Smoothness", 0.3f);
            lib.treeBark = CyberpunkCityMenu.SaveMaterial(bark);

            var leaves = new Material(lit) { name = "TreeLeaves", enableInstancing = true };
            leaves.SetTexture("_BaseMap", leafTex);
            leaves.SetColor("_BaseColor", new Color(0.92f, 0.95f, 0.88f));
            leaves.SetFloat("_Smoothness", 0.42f);          // wet leaves catch the street lights
            leaves.SetFloat("_AlphaClip", 1f);
            leaves.SetFloat("_Cutoff", 0.5f);
            leaves.EnableKeyword("_ALPHATEST_ON");
            leaves.SetFloat("_Cull", 0f);                    // both sides of the cards
            leaves.SetOverrideTag("RenderType", "TransparentCutout");
            leaves.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            leaves.doubleSidedGI = true;
            lib.treeLeaves = CyberpunkCityMenu.SaveMaterial(leaves);

            var hedge = new Material(lit) { name = "HedgeLeaves", enableInstancing = true };
            hedge.SetTexture("_BaseMap", hedgeTex);
            hedge.SetTextureScale("_BaseMap", Vector2.one);
            hedge.SetColor("_BaseColor", Color.white);
            hedge.SetFloat("_Smoothness", 0.32f);
            lib.hedge = CyberpunkCityMenu.SaveMaterial(hedge);
        }

        /// <summary>Saves the leaf atlas with alpha kept for cut-out (coverage preserved down the mip chain).</summary>
        static void SaveLeafAtlas(Texture2D atlas, out Texture2D saved)
        {
            saved = CyberpunkCityMenu.SaveTexture(atlas);
            var path = AssetDatabase.GetAssetPath(saved);
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                ti.alphaIsTransparency = true;
                ti.mipMapsPreserveCoverage = true;
                ti.alphaTestReferenceValue = 0.5f;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.SaveAndReimport();
                saved = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
        }

        /// <summary>Overcast, light-polluted night sky (panorama) and matching reflections with a distant skyline.</summary>
        static void Sky(CityMaterialLibrary lib)
        {
            if (lib.skybox != null)
            {
                var sky = CyberpunkCityMenu.SaveTexture(CitySkyHD.Panorama());
                var path = AssetDatabase.GetAssetPath(sky);
                if (AssetImporter.GetAtPath(path) is TextureImporter ti)
                {
                    ti.maxTextureSize = 4096;
                    ti.mipmapEnabled = false;
                    ti.wrapModeU = TextureWrapMode.Repeat;
                    ti.wrapModeV = TextureWrapMode.Clamp;
                    ti.SaveAndReimport();
                    sky = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                }
                lib.skybox.SetTexture("_MainTex", sky);
                lib.skybox.SetFloat("_Mapping", 1f);
                lib.skybox.SetFloat("_Exposure", 1f);
                lib.skybox.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f));
                EditorUtility.SetDirty(lib.skybox);
            }
            var cube = CitySkyHD.Reflection(256);
            var existing = AssetDatabase.LoadAssetAtPath<Cubemap>(CyberpunkCityMenu.ReflectionPath);
            if (existing != null) { EditorUtility.CopySerialized(cube, existing); Object.DestroyImmediate(cube); EditorUtility.SetDirty(existing); lib.reflection = existing; }
            else { AssetDatabase.CreateAsset(cube, CyberpunkCityMenu.ReflectionPath); lib.reflection = cube; }
            lib.hdFog = CitySkyHD.FogColor;
            lib.hdLook = true;
        }

        /// <summary>Real lettering on signs and tickers, real-looking ads, warm LED strips instead of neon trim.</summary>
        static void Signs(CityMaterialLibrary lib)
        {
            var words = CyberpunkCityMenu.SaveTexture(CitySignBaker.SignAtlas());
            var ticker = CyberpunkCityMenu.SaveTexture(CitySignBaker.TickerAtlas());
            var ads = CyberpunkCityMenu.SaveTexture(CitySignBaker.Ads());
            if (lib.signs != null)
                foreach (var m in lib.signs)
                {
                    if (m == null) continue;
                    m.SetTexture("_BaseMap", words);
                    m.SetTexture("_EmissionMap", words);
                    EditorUtility.SetDirty(m);
                }
            if (lib.tickers != null)
                foreach (var m in lib.tickers)
                {
                    if (m == null) continue;
                    m.SetTexture("_BaseMap", ticker);
                    EditorUtility.SetDirty(m);
                }
            if (lib.billboards != null)
                foreach (var m in lib.billboards)
                {
                    if (m == null) continue;
                    m.SetTexture("_BaseMap", ads);
                    m.SetTexture("_EmissionMap", ads);
                    m.SetColor("_EmissionColor", Color.white * 1.5f);
                    EditorUtility.SetDirty(m);
                }
            var unlit = Shader.Find(CityMaterialLibrary.UnlitShader);
            var led = new Material(unlit) { name = "LedWarm", enableInstancing = true };
            led.SetColor("_BaseColor", new Color(1f, 0.78f, 0.55f) * 3.2f);
            lib.ledWarm = CyberpunkCityMenu.SaveMaterial(led);
            lib.wordSigns = true;
        }

        /// <summary>Shop windows: the facade shader in shop mode (3.5 m bays, a lit store behind the glass).</summary>
        static void Shopfronts(CityMaterialLibrary lib, CityPropLibrary props)
        {
            var shader = Shader.Find("CyberpunkCity/Facade");
            if (shader == null) return;
            Material Make(string name, float openShare)
            {
                var m = new Material(shader) { name = name, enableInstancing = true };
                var clad = props.blackMetal != null ? props.blackMetal : props.concreteDark;
                if (clad != null)
                {
                    m.SetTexture("_DetailAlbedoMap", clad.GetTexture("_BaseMap"));
                    m.SetTexture("_DetailNormalMap", clad.GetTexture("_BumpMap"));
                    m.SetTexture("_CladMask", clad.HasProperty("_MetallicGlossMap") ? clad.GetTexture("_MetallicGlossMap") : null);
                }
                float tiles = CityTextures.FacadeCells * CityFacadeHD.CellMeters / 2f;
                m.SetTextureScale("_DetailAlbedoMap", new Vector2(tiles, tiles));
                m.SetColor("_BaseColor", new Color(0.3f, 0.3f, 0.32f));
                m.SetFloat("_Smoothness", 1f);
                m.SetFloat("_Metallic", 1f);
                m.SetFloat("_DetailNormalMapScale", 0.6f);
                m.SetColor("_EmissionColor", Color.white * 1.1f);
                m.SetFloat("_Cells", CityTextures.FacadeCells);
                m.SetFloat("_CellMeters", CityFacadeHD.CellMeters);
                m.SetFloat("_RoomDepth", 1.6f);
                m.SetFloat("_InteriorStrength", 1.3f);
                m.SetVector("_WinRect", new Vector4(0.03f, 0.05f, 0.97f, 0.77f));
                m.SetVector("_WinShape", new Vector4(1, 0.08f, 1, 0f));
                m.SetVector("_Trim", Vector4.zero);
                m.SetColor("_FrameColor", new Color(0.04f, 0.04f, 0.045f, 0.85f));
                m.SetColor("_GlassColor", new Color(0.015f, 0.018f, 0.02f));
                m.SetVector("_LightMood", new Vector4(openShare, 0f, 1f, 0f));
                return CyberpunkCityMenu.SaveMaterial(m);
            }
            lib.shopfront = Make("Shopfront_Open", 0.9f);
            lib.shopfrontClosed = Make("Shopfront_Closed", 0.15f);
        }

        static void Facades(CityMaterialLibrary lib, CityPropLibrary props)
        {
            var shader = Shader.Find("CyberpunkCity/Facade");
            if (shader == null || lib.facades == null) { Debug.LogError("[HD] Facade shader or library missing"); return; }
            var weathering = new Texture2D[4];
            for (int style = 0; style < 4; style++)
                weathering[style] = CyberpunkCityMenu.SaveTexture(CityFacadeHD.Weathering(style, 2077 + style * 17));

            for (int i = 0; i < lib.facades.Length && i < Looks.Length; i++)
            {
                var m = lib.facades[i];
                if (m == null) continue;
                int style = i / 2;
                var look = Looks[i];
                var spec = CityFacadeHD.ForStyle(style);
                var clad = look.clad(props);
                if (clad == null) { Debug.LogWarning($"[HD] Cladding for facade {i} missing (import the CC0 materials)"); clad = props.concreteDark; }

                m.shader = shader;
                m.shaderKeywords = Array.Empty<string>();
                m.SetTexture("_BaseMap", weathering[style]);
                m.SetTextureScale("_BaseMap", Vector2.one);
                m.SetColor("_BaseColor", look.tint);
                if (clad != null)
                {
                    m.SetTexture("_DetailAlbedoMap", clad.GetTexture("_BaseMap"));
                    m.SetTexture("_DetailNormalMap", clad.GetTexture("_BumpMap"));
                    m.SetTexture("_CladMask", clad.HasProperty("_MetallicGlossMap") ? clad.GetTexture("_MetallicGlossMap") : null);
                }
                float tiles = CityTextures.FacadeCells * CityFacadeHD.CellMeters / look.tileMeters;
                m.SetTextureScale("_DetailAlbedoMap", new Vector2(tiles, tiles));
                m.SetTextureOffset("_DetailAlbedoMap", Vector2.zero);
                m.SetFloat("_DetailNormalMapScale", look.normal);
                m.SetFloat("_Smoothness", look.smooth);
                m.SetFloat("_Metallic", look.metal);
                m.SetColor("_EmissionColor", Color.white * 1.1f);
                m.SetFloat("_Cells", CityTextures.FacadeCells);
                m.SetFloat("_CellMeters", CityFacadeHD.CellMeters);
                m.SetFloat("_RoomDepth", 0.9f);
                m.SetFloat("_InteriorStrength", 1f);
                m.SetVector("_WinRect", spec.rect);
                m.SetVector("_WinShape", spec.shape);
                var trim = spec.trim;
                if (!look.trimOn) trim.w = 0f;
                m.SetVector("_Trim", trim);
                m.SetColor("_TrimColor", look.trim);
                m.SetColor("_FrameColor", look.frame);
                m.SetColor("_GlassColor", look.glass);
                m.SetVector("_LightMood", spec.mood);
                m.SetTexture("_EmissionMap", null);
                m.SetTexture("_BumpMap", null);
                m.SetTexture("_DetailMask", null);
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
            }
        }
    }
}
