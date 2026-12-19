using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CyberpunkCity.EditorTools
{
    /// <summary>
    /// Gives every flat-colour material of the city a real surface: brushed steel, chrome and mirror get streaks,
    /// smudges and hairline scratches, ceramic gets a glaze, ceiling paint an orange-peel finish, road paint wears
    /// through to the asphalt, glass gets dust and water spots, and the interior fabrics get a woven texture.
    /// Also creates the apartment's textiles (linen, curtain, blanket and a plain woven upholstery that replaces the
    /// large checked fabric). Textures come from <see cref="CitySurfaceTextures"/> and are saved as PNGs.
    /// Runs automatically after Import Realistic Assets / Rebuild Textures And Materials; run it by hand from
    /// Tools ▸ Cyberpunk City ▸ Add Surface Textures.
    /// </summary>
    public static class CitySurfaceUpgrade
    {
        const string SharedDir = CityAssetImporter.ThirdParty + "/Shared";

        [MenuItem("Tools/Cyberpunk City/Add Surface Textures", priority = 23)]
        public static void Menu()
        {
            Run();
            foreach (var gen in Object.FindObjectsByType<CyberpunkCityGenerator>())
                if (gen.isActiveAndEnabled) gen.Generate();
        }

        /// <summary>Batch entry point (Unity -executeMethod).</summary>
        public static void Run()
        {
            var lib = AssetDatabase.LoadAssetAtPath<CityMaterialLibrary>(CyberpunkCityMenu.LibraryPath);
            var props = AssetDatabase.LoadAssetAtPath<CityPropLibrary>(CityAssetImporter.PropLibraryPath);
            try
            {
                if (lib != null) ApplyToLibrary(lib);
                if (props != null) ApplyToProps(props);
            }
            finally { EditorUtility.ClearProgressBar(); }
            AssetDatabase.SaveAssets();
            Debug.Log("[Cyberpunk City] Surface textures applied.");
        }

        // ================================================================== texture sets

        sealed class Baked
        {
            public Texture2D albedo, normal;
            public Texture2D smoothSource;   // in memory, for the per-material masks
            public float albedoLinearMean;
        }

        static readonly Dictionary<CitySurfaceTextures.Kind, Baked> Cache = new Dictionary<CitySurfaceTextures.Kind, Baked>();

        static Baked Get(CitySurfaceTextures.Kind kind)
        {
            if (Cache.TryGetValue(kind, out var b) && b.albedo != null && b.smoothSource != null) return b;
            EditorUtility.DisplayProgressBar("Cyberpunk City", "Surface texture: " + kind, 0.5f);
            int size = kind == CitySurfaceTextures.Kind.Weave || kind == CitySurfaceTextures.Kind.Linen ? 1024 : 512;
            var set = CitySurfaceTextures.Make(kind, size, 7 + (int)kind * 13);
            // Mean linear albedo, so materials can keep their overall brightness.
            double sum = 0;
            var px = set.albedo.GetPixels32();
            foreach (var p in px) sum += Mathf.GammaToLinearSpace(p.r / 255f);
            b = new Baked
            {
                albedoLinearMean = (float)(sum / px.Length),
                smoothSource = set.smooth,
                albedo = CyberpunkCityMenu.SaveTexture(set.albedo),
                normal = CyberpunkCityMenu.SaveTexture(set.normal),
            };
            Cache[kind] = b;
            return b;
        }

        /// <summary>Textures one material. Its colour is brightened so it looks as bright overall as before.</summary>
        static void Texture(Material m, CitySurfaceTextures.Kind kind, float tiling, float bumpScale = 1f, bool useNormal = true, bool keepBrightness = true)
        {
            if (m == null) return;
            var b = Get(kind);
            // URP Lit reads metallic from the map's R and multiplies the map's A by the Smoothness slider,
            // so the material keeps its own metallic / smoothness values (and running this again changes nothing).
            float metallic = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
            var mask = CitySurfaceTextures.MetallicSmoothness("Surf_" + Safe(m.name) + "_Mask", b.smoothSource, metallic, 1f);
            mask = CyberpunkCityMenu.SaveTexture(mask);
            bool firstTime = m.GetTexture("_BaseMap") == null || !m.GetTexture("_BaseMap").name.StartsWith("Surf_");
            CitySurfaceTextures.Apply(m, b.albedo, useNormal ? b.normal : null, mask, new Vector2(tiling, tiling), bumpScale);
            if (keepBrightness && firstTime && m.HasProperty("_BaseColor"))
            {
                var c = m.GetColor("_BaseColor");
                float k = 1f / Mathf.Max(0.2f, b.albedoLinearMean);
                m.SetColor("_BaseColor", new Color(Mathf.Min(1f, c.r * k), Mathf.Min(1f, c.g * k), Mathf.Min(1f, c.b * k), c.a));
            }
            EditorUtility.SetDirty(m);
        }

        static string Safe(string s) => s.Replace(' ', '_');

        // ================================================================== targets

        public static void ApplyToLibrary(CityMaterialLibrary lib)
        {
            if (lib.fabrics != null)
                foreach (var f in lib.fabrics) Texture(f, CitySurfaceTextures.Kind.Weave, 6f, 1f);
            Texture(lib.paint, CitySurfaceTextures.Kind.RoadPaint, 0.5f, 1f);
            Texture(lib.darkGlass, CitySurfaceTextures.Kind.Glass, 0.5f, 0.6f, true, true);
            if (lib.darkGlass != null)
            {
                // A little light from inside the dark shop windows, so the glass (and its dust and streaks) reads
                // as glass at night instead of a flat black panel.
                lib.darkGlass.EnableKeyword("_EMISSION");
                lib.darkGlass.SetTexture("_EmissionMap", Get(CitySurfaceTextures.Kind.Glass).albedo);
                lib.darkGlass.SetColor("_EmissionColor", new Color(0.11f, 0.1f, 0.088f));
                lib.darkGlass.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                EditorUtility.SetDirty(lib.darkGlass);
            }
            EditorUtility.SetDirty(lib);
        }

        public static void ApplyToProps(CityPropLibrary props)
        {
            Texture(props.brushedSteel, CitySurfaceTextures.Kind.BrushedMetal, 2f, 1f);
            Texture(props.chrome, CitySurfaceTextures.Kind.Polished, 1.5f, 1f);
            Texture(props.mirror, CitySurfaceTextures.Kind.Polished, 1f, 0.2f, false);
            Texture(props.ceramic, CitySurfaceTextures.Kind.Ceramic, 1f, 1f);
            Texture(props.ceilingPaint, CitySurfaceTextures.Kind.Paint, 1f, 1f);
            Texture(props.paintWhite, CitySurfaceTextures.Kind.RoadPaint, 0.5f, 1f);
            Texture(props.paintYellow, CitySurfaceTextures.Kind.RoadPaint, 0.5f, 1f);

            // Textiles: new materials (the old checked upholstery read as a placeholder texture at this scale).
            props.upholstery = Textile("Upholstery", new Color(0.2f, 0.215f, 0.24f), 0.22f, CitySurfaceTextures.Kind.Weave, 8f);
            props.linen = Textile("Linen", new Color(0.93f, 0.92f, 0.89f), 0.18f, CitySurfaceTextures.Kind.Linen, 8f);
            props.curtain = Textile("Curtain", new Color(0.72f, 0.66f, 0.57f), 0.15f, CitySurfaceTextures.Kind.Linen, 7f);
            props.blanket = Textile("Blanket", new Color(0.3f, 0.36f, 0.45f), 0.2f, CitySurfaceTextures.Kind.Weave, 7f);
            EditorUtility.SetDirty(props);
        }

        static Material Textile(string name, Color color, float smoothness, CitySurfaceTextures.Kind kind, float tiling)
        {
            CyberpunkCityMenu.EnsureFolder(SharedDir);
            string path = $"{SharedDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find(CityMaterialLibrary.LitShader)) { name = name, enableInstancing = true };
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", smoothness);
            Texture(m, kind, tiling, 1f, true, false);
            return m;
        }
    }
}
