using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity
{
    /// <summary>
    /// Materials made in code for things the saved material library doesn't cover: realistic car paints and
    /// car parts (glass, chrome, rubber, alloy rims, lenses), traffic-signal lamps and soft contact shadows.
    /// Created once per session (not saved), shared by every car and signal.
    /// </summary>
    public static class CityRuntimeMaterials
    {
        static bool _built;
        static Shader _lit, _unlit;

        // ---- cars ----
        /// <summary>Real-world car colours, roughly in proportion to how common they are on the street.</summary>
        public static Material[] Paints { get; private set; }
        public static Material TaxiPaint { get; private set; }
        /// <summary>Tinted, opaque car glass (far LOD).</summary>
        public static Material Glass { get; private set; }
        /// <summary>See-through tinted car glass (you can see who's inside).</summary>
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

        // ---- traffic signals ----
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
            if (_built && Glass != null) return;
            _built = true;
            _lit = Shader.Find(CityMaterialLibrary.LitShader);
            _unlit = Shader.Find(CityMaterialLibrary.UnlitShader);

            // Weighted: white, black, greys and silvers dominate real traffic.
            Paints = new[]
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
                Paint("Paint Black 3", new Color(0.02f, 0.02f, 0.024f), 0.3f, 0.92f),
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
            // Lathed parts have real UVs (around / across): tread grooves on the tyres, machined rims and discs.
            Surface(Tire, CitySurfaceTextures.Kind.Rubber, new Vector2(2f, 2f), 1.2f);
            Surface(Rim, CitySurfaceTextures.Kind.BrushedMetal, Vector2.one, 0.8f);
            Surface(RimDark, CitySurfaceTextures.Kind.BrushedMetal, Vector2.one, 0.8f);
            Surface(BrakeDisc, CitySurfaceTextures.Kind.BrushedMetal, new Vector2(1f, 3f), 1f);
            Surface(Chrome, CitySurfaceTextures.Kind.Polished, new Vector2(2f, 2f), 0.5f);   // faint smudges on the trim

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

        static readonly System.Collections.Generic.Dictionary<CitySurfaceTextures.Kind, CitySurfaceTextures.Set> Surfaces =
            new System.Collections.Generic.Dictionary<CitySurfaceTextures.Kind, CitySurfaceTextures.Set>();

        /// <summary>Small (256 px) surface textures made once per session.</summary>
        static void Surface(Material m, CitySurfaceTextures.Kind kind, Vector2 tiling, float bump)
        {
            if (m == null) return;
            if (!Surfaces.TryGetValue(kind, out var set) || set.albedo == null)
            {
                set = CitySurfaceTextures.Make(kind, 256, 11 + (int)kind);
                set.albedo.hideFlags = set.normal.hideFlags = set.smooth.hideFlags = HideFlags.DontSave;
                Surfaces[kind] = set;
            }
            var mask = CitySurfaceTextures.MetallicSmoothness(m.name + " Mask", set.smooth, m.GetFloat("_Metallic"), 1f);
            mask.hideFlags = HideFlags.DontSave;
            CitySurfaceTextures.Apply(m, set.albedo, set.normal, mask, tiling, bump);
        }

        /// <summary>A paint for a car, picked by a stable per-car number.</summary>
        public static Material PaintFor(int n)
        {
            Ensure();
            return Paints[(n & 0x7fffffff) % Paints.Length];
        }

        static readonly System.Collections.Generic.Dictionary<string, Material> CustomPaints =
            new System.Collections.Generic.Dictionary<string, Material>();

        /// <summary>A car paint in any colour (made once per name and reused), e.g. for cars bought at a dealership.</summary>
        public static Material CustomPaint(string name, Color color, float metallic = 0.45f, float smoothness = 0.88f)
        {
            Ensure();
            if (CustomPaints.TryGetValue(name, out var m) && m != null) return m;
            m = Paint("Paint " + name, color, metallic, smoothness);
            CustomPaints[name] = m;
            return m;
        }

        static readonly System.Collections.Generic.Dictionary<int, Material> TintedGlasses =
            new System.Collections.Generic.Dictionary<int, Material>();

        /// <summary>
        /// See-through car glass with a darker tint (window tint at a mechanic): <paramref name="opacity"/> 0.5 is the
        /// factory glass, ~0.95 a limo tint. Made once per level and shared.
        /// </summary>
        public static Material TintedGlass(float opacity)
        {
            Ensure();
            int k = Mathf.Clamp(Mathf.RoundToInt(opacity * 100f), 50, 99);
            if (k <= 50) return GlassClear;
            if (TintedGlasses.TryGetValue(k, out var m) && m != null) return m;
            m = ClearGlass();
            m.name = "Car Glass Tint " + k;
            m.SetColor("_BaseColor", new Color(0.01f, 0.012f, 0.015f, k / 100f));
            TintedGlasses[k] = m;
            return m;
        }

        static Material Lit(string name, Color c, float metallic, float smooth)
        {
            var m = new Material(_lit) { name = name, hideFlags = HideFlags.DontSave };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smooth);
            m.enableInstancing = true;
            return m;
        }

        /// <summary>Premultiplied transparent glass: dark tint, keeps its reflections.</summary>
        static Material ClearGlass()
        {
            var m = Lit("Car Glass Clear", new Color(0.02f, 0.025f, 0.03f, 0.5f), 0f, 0.97f);
            CityMaterialLibrary.Transparent(m, false, false);
            m.SetFloat("_Blend", 1f);
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetFloat("_EnvironmentReflections", 1f);
            m.SetFloat("_SpecularHighlights", 1f);
            m.enableInstancing = false;
            return m;
        }

        static Material Paint(string name, Color c, float metallic, float smooth)
        {
            var m = Lit(name, c, metallic, smooth);
            m.SetFloat("_SpecularHighlights", 1f);
            m.SetFloat("_EnvironmentReflections", 1f);
            return m;
        }

        static Material Emissive(string name, Color baseColor, Color emission)
        {
            var m = Lit(name, baseColor, 0f, 0.92f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return m;
        }

        static Material Unlit(string name, Color hdr)
        {
            var m = new Material(_unlit) { name = name, hideFlags = HideFlags.DontSave };
            m.SetColor("_BaseColor", hdr);
            m.enableInstancing = true;
            return m;
        }

        static Texture2D Radial(string name, int size, float power)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
            {
                name = name, hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    // Rounded-rectangle falloff (cars are longer than wide; the quad is stretched).
                    float d = Mathf.Pow(Mathf.Pow(Mathf.Abs(u), 4f) + Mathf.Pow(Mathf.Abs(v), 4f), 0.25f);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - d), power);
                    byte b = (byte)Mathf.RoundToInt(a * 255f);
                    px[y * size + x] = new Color32(255, 255, 255, b);
                }
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        static Material Shadow()
        {
            var m = new Material(_unlit) { name = "Car Contact Shadow", hideFlags = HideFlags.DontSave };
            m.SetTexture("_BaseMap", Radial("Contact Shadow", 64, 0.8f));
            m.SetColor("_BaseColor", new Color(0f, 0f, 0f, 0.82f));
            CityMaterialLibrary.Transparent(m, false, false);
            m.renderQueue = (int)RenderQueue.Transparent - 50;
            return m;
        }

        static Material Pool()
        {
            var m = new Material(_unlit) { name = "Headlight Pool", hideFlags = HideFlags.DontSave };
            m.SetTexture("_BaseMap", Radial("Headlight Pool", 64, 2.2f));
            m.SetColor("_BaseColor", new Color(1f, 0.88f, 0.66f, 0.13f));
            CityMaterialLibrary.Transparent(m, true, false);
            m.renderQueue = (int)RenderQueue.Transparent - 40;
            return m;
        }
    }
}
