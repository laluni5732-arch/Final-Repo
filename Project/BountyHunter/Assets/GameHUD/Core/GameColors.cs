using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GameHUD
{
    /// <summary>The interface colours a player can change (Options ▸ Accessibility).</summary>
    public enum HudColor
    {
        Accent,     // menus, HUD frames and highlights
        Health,     // the health bar while healthy
        Danger,     // damage, low health, hostile warnings
        Warning,    // cautions (amber)
        Positive,   // healing, money gained, success
        Enemy,      // bounty targets on the minimap / map
        Ally,       // co-op players on the map
        Waypoint,   // your map waypoint
        Crosshair,  // hip-fire crosshair
        Reticle,    // scope / sight reticle
    }

    /// <summary>
    /// The player's interface palette: every HUD and menu colour that carries meaning comes from here, so it can be
    /// changed for colour blindness (presets per type of colour blindness, or any colour per role). Also builds the
    /// full-screen colour-correction ("daltonize") matrix used by the post-processing filter.
    /// </summary>
    public static class GameColors
    {
        public const int RoleCount = 10;

        public static readonly string[] RoleNames =
        {
            "Interface Accent", "Health Bar", "Danger & Damage", "Warnings", "Healing & Money",
            "Bounty Targets", "Co-op Allies", "Map Waypoint", "Crosshair", "Scope Reticle",
        };

        public static readonly string[] RoleDescriptions =
        {
            "Menus, HUD frames, highlights and selected items.",
            "The health bar while you're above half health (it turns to Warnings, then Danger, as you get hurt).",
            "Damage taken, low health, hostile and failed messages.",
            "Cautions such as half health, a target that dropped its proof, locked areas.",
            "Healing, money received and successful actions.",
            "The tracked bounty's diamond on the minimap, compass and city map.",
            "Other players in your co-op crew on the city map.",
            "The pin you place on the city map (and its compass marker).",
            "The small crosshair in the middle of the screen.",
            "The reticle in scopes and sights. Left at its default, each weapon keeps its own reticle colour.",
        };

        /// <summary>Palette presets (HUD Color Preset in Options). Custom = edited by hand.</summary>
        public static readonly string[] PaletteNames = { "Default", "Protanopia", "Deuteranopia", "Tritanopia", "High Contrast" };
        public const int PaletteCustom = -1;

        /// <summary>The kinds of colour blindness the screen filter corrects for (index 0 = filter off).</summary>
        public static readonly string[] FilterNames = { "Off", "Protanopia", "Deuteranopia", "Tritanopia" };

        static Color H(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

        // Order = HudColor. Colour-blind sets lean on the Okabe-Ito / IBM accessible palettes: hue pairs each type
        // can still tell apart, and a clear brightness difference between Health and Danger.
        static readonly Color[][] Palettes =
        {
            // Default (the game's original neon look)
            new[] { new Color(0.20f, 0.95f, 0.88f), new Color(0.20f, 0.95f, 0.88f), new Color(1f, 0.24f, 0.42f), new Color(1f, 0.74f, 0.22f),
                    new Color(0.45f, 1f, 0.55f), new Color(1f, 0.23f, 0.31f), new Color(0.35f, 0.75f, 1f), new Color(1f, 0.32f, 0.85f),
                    Color.white, new Color(1f, 0.12f, 0.08f) },
            // Protanopia (red-weak: reds look dark) -> blue vs bright orange / yellow
            new[] { H("#56B4E9"), H("#56B4E9"), H("#FF8C1A"), H("#F0E442"), H("#D6ECFF"), H("#FFB000"), H("#648FFF"), Color.white, Color.white, H("#FFD21F") },
            // Deuteranopia (green-weak) -> blue vs vermillion / gold
            new[] { H("#56B4E9"), H("#56B4E9"), H("#FE6100"), H("#FFB000"), H("#D6ECFF"), H("#FE6100"), H("#648FFF"), Color.white, Color.white, H("#FFD21F") },
            // Tritanopia (blue-weak: blue/green and yellow/violet blur) -> teal vs red / pink
            new[] { H("#2EE6D6"), H("#2EE6D6"), H("#FF2E4D"), H("#FF9EC4"), H("#B8FFE9"), H("#FF2E4D"), H("#9FFFF5"), H("#FF4FD8"), Color.white, H("#FF2E4D") },
            // High contrast: fully saturated, bright
            new[] { H("#00FFFF"), H("#00FF66"), H("#FF0033"), H("#FFFF00"), H("#66FF66"), H("#FF0033"), H("#3399FF"), H("#FF00FF"), H("#FFFF00"), H("#FFFF00") },
        };

        /// <summary>Swatches offered on every colour row (besides the role's own default).</summary>
        public static readonly Color[] Swatches =
        {
            Color.white, H("#56B4E9"), H("#648FFF"), H("#2EE6D6"), H("#33F2E0"), H("#66FF66"),
            H("#F0E442"), H("#FFB000"), H("#FE6100"), H("#FF2E4D"), H("#DC267F"), H("#B07CFF"),
        };

        static Color[] _current = (Color[])Palettes[0].Clone();

        /// <summary>Bumped whenever a colour changes.</summary>
        public static int Version { get; private set; }

        /// <summary>A colour changed (already applied to the UI).</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            // Domain reload is off in this project: GameSettings re-applies the saved palette every session.
            Changed = null;
            _current = (Color[])Palettes[0].Clone();
            Version++;
        }

        public static Color Get(HudColor role) => _current[(int)role];

        public static Color Accent => _current[(int)HudColor.Accent];
        public static Color Health => _current[(int)HudColor.Health];
        public static Color Danger => _current[(int)HudColor.Danger];
        public static Color Warning => _current[(int)HudColor.Warning];
        public static Color Positive => _current[(int)HudColor.Positive];
        public static Color Enemy => _current[(int)HudColor.Enemy];
        public static Color Ally => _current[(int)HudColor.Ally];
        public static Color Waypoint => _current[(int)HudColor.Waypoint];
        public static Color Crosshair => _current[(int)HudColor.Crosshair];

        /// <summary>The scope reticle colour, or <paramref name="weaponDefault"/> while the role is left at its default.</summary>
        public static Color Reticle(Color weaponDefault)
        {
            var c = _current[(int)HudColor.Reticle];
            return Same(c, Palettes[0][(int)HudColor.Reticle]) ? weaponDefault : c;
        }

        /// <summary>The colour of a role in a preset palette.</summary>
        public static Color PresetColor(int palette, HudColor role)
        {
            palette = Mathf.Clamp(palette, 0, Palettes.Length - 1);
            return Palettes[palette][(int)role];
        }

        /// <summary>Copy of a preset palette (order = <see cref="HudColor"/>).</summary>
        public static Color[] Preset(int palette) => (Color[])Palettes[Mathf.Clamp(palette, 0, Palettes.Length - 1)].Clone();

        /// <summary>Which preset these colours are exactly, or <see cref="PaletteCustom"/>.</summary>
        public static int MatchPreset(Color[] colors)
        {
            for (int p = 0; p < Palettes.Length; p++)
            {
                bool all = true;
                for (int i = 0; i < RoleCount && all; i++) all = Same(colors[i], Palettes[p][i]);
                if (all) return p;
            }
            return PaletteCustom;
        }

        /// <summary>
        /// Switches the palette. Interface pieces already on screen that were built with the old colours are
        /// recoloured in place (anything that picks its colour every frame follows by itself).
        /// </summary>
        public static void Apply(Color[] colors)
        {
            if (colors == null || colors.Length < RoleCount) return;
            bool changed = false;
            for (int i = 0; i < RoleCount && !changed; i++) changed = !Same(colors[i], _current[i]);
            if (!changed) return;
            var old = _current;
            _current = new Color[RoleCount];
            for (int i = 0; i < RoleCount; i++) { var c = colors[i]; c.a = 1f; _current[i] = c; }
            Version++;
            RecolorUI(old, _current);
            foreach (var m in MinimapMarker.All) if (m != null) m.RefreshRoleColor();
            Changed?.Invoke();
        }

        // Roles whose colour is baked into widgets when they are built (the rest are picked every frame).
        static readonly HudColor[] StaticRoles = { HudColor.Accent, HudColor.Danger, HudColor.Warning, HudColor.Positive };

        /// <summary>
        /// Finds UI showing an old role colour and gives it the new one: graphics, button tints and outline effects,
        /// including lighter / darker shades made from it (hover tints, label colours, borders).
        /// </summary>
        static void RecolorUI(Color[] old, Color[] now)
        {
            var map = new List<(Color from, Color to)>();
            foreach (var r in StaticRoles)
            {
                var a = old[(int)r];
                if (Same(a, now[(int)r])) continue;
                bool dup = false;
                foreach (var e in map) dup |= Same(e.from, a);
                if (!dup) map.Add((a, now[(int)r]));
            }
            if (map.Count == 0) return;

            bool Remap(Color c, out Color result)
            {
                foreach (var (from, to) in map)
                    if (TryRemap(c, from, to, out result)) return true;
                result = c;
                return false;
            }

            foreach (var g in Resources.FindObjectsOfTypeAll<Graphic>())
            {
                if (g == null || !g.gameObject.scene.IsValid() || g.GetComponent<FixedColor>() != null) continue;
                if (Remap(g.color, out var c)) g.color = c;
            }
            foreach (var sel in Resources.FindObjectsOfTypeAll<Selectable>())
            {
                if (sel == null || !sel.gameObject.scene.IsValid()) continue;
                if (sel.targetGraphic != null && sel.targetGraphic.GetComponent<FixedColor>() != null) continue;
                var cb = sel.colors;
                bool any = false;
                if (Remap(cb.normalColor, out var n)) { cb.normalColor = n; any = true; }
                if (Remap(cb.highlightedColor, out var h)) { cb.highlightedColor = h; any = true; }
                if (Remap(cb.pressedColor, out var pr)) { cb.pressedColor = pr; any = true; }
                if (Remap(cb.selectedColor, out var se)) { cb.selectedColor = se; any = true; }
                if (any) sel.colors = cb;
            }
            foreach (var fx in Resources.FindObjectsOfTypeAll<Shadow>())
            {
                if (fx == null || !fx.gameObject.scene.IsValid() || fx.GetComponent<FixedColor>() != null) continue;
                if (Remap(fx.effectColor, out var c)) fx.effectColor = c;
            }
        }

        /// <summary>
        /// <paramref name="c"/> is <paramref name="from"/>, or <paramref name="from"/> blended part way towards white
        /// or black (up to 70%): gives the same blend of <paramref name="to"/>, keeping the alpha.
        /// </summary>
        static bool TryRemap(Color c, Color from, Color to, out Color result)
        {
            result = c;
            if (Same(c, from)) { result = new Color(to.r, to.g, to.b, c.a); return true; }
            for (int dir = 0; dir < 2; dir++)
            {
                var target = dir == 0 ? Color.white : Color.black;
                // Estimate the blend amount from the channels that move the most, then check it reproduces c.
                float sum = 0f, weight = 0f;
                for (int i = 0; i < 3; i++)
                {
                    float span = target[i] - from[i];
                    if (Mathf.Abs(span) < 0.08f) continue;
                    float w = Mathf.Abs(span);
                    sum += (c[i] - from[i]) / span * w;
                    weight += w;
                }
                if (weight <= 0f) continue;
                float t = sum / weight;
                if (t < 0.02f || t > 0.7f) continue;
                var guess = Color.Lerp(from, target, t);
                if (Mathf.Abs(guess.r - c.r) > 0.012f || Mathf.Abs(guess.g - c.g) > 0.012f || Mathf.Abs(guess.b - c.b) > 0.012f) continue;
                var r = Color.Lerp(to, target, t);
                result = new Color(r.r, r.g, r.b, c.a);
                return true;
            }
            return false;
        }

        /// <summary>Same RGB (alpha ignored), allowing for 8-bit rounding.</summary>
        public static bool Same(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.006f && Mathf.Abs(a.g - b.g) < 0.006f && Mathf.Abs(a.b - b.b) < 0.006f;

        public static string ToHex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        public static Color FromHex(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex)) return fallback;
            if (!hex.StartsWith("#")) hex = "#" + hex;
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : fallback;
        }

        // ================================================================== colour-blind screen filter

        /// <summary>
        /// 3x3 RGB matrix (row-major) that "daltonizes" the image for a type of colour blindness: the colour
        /// information that type can't see is shifted into channels it can (Fidaner et al.), so things that differ
        /// only by red/green (or blue/yellow) become distinguishable. <paramref name="strength"/> 0..1 blends from
        /// the identity. Index 0 of <see cref="FilterNames"/> (off) returns the identity.
        /// </summary>
        public static float[] CorrectionMatrix(int type, float strength)
        {
            var I = new float[] { 1, 0, 0, 0, 1, 0, 0, 0, 1 };
            if (type <= 0 || type > 3 || strength <= 0f) return I;
            float[] rgb2lms = { 17.8824f, 43.5161f, 4.11935f, 3.45565f, 27.1554f, 3.86714f, 0.0299566f, 0.184309f, 1.46709f };
            float[] lms2rgb = { 0.0809444479f, -0.130504409f, 0.116721066f, -0.0102485335f, 0.0540193266f, -0.113614708f, -0.000365296938f, -0.00412161469f, 0.693511405f };
            float[] sim = type switch
            {
                1 => new[] { 0f, 2.02344f, -2.52581f, 0f, 1f, 0f, 0f, 0f, 1f },               // protanopia
                2 => new[] { 1f, 0f, 0f, 0.494207f, 0f, 1.24827f, 0f, 0f, 1f },                // deuteranopia
                _ => new[] { 1f, 0f, 0f, 0f, 1f, 0f, -0.395913f, 0.801109f, 0f },              // tritanopia
            };
            var simRgb = Mul(lms2rgb, Mul(sim, rgb2lms));
            // Error (what is lost) = I - simRgb; shift it into the visible channels.
            float[] shift = type == 3
                ? new[] { 1f, 0f, 0.7f, 0f, 1f, 0.7f, 0f, 0f, 0f }      // blue loss -> red / green
                : new[] { 0f, 0f, 0f, 0.7f, 1f, 0f, 0.7f, 0f, 1f };     // red loss -> green / blue
            var err = new float[9];
            for (int i = 0; i < 9; i++) err[i] = I[i] - simRgb[i];
            var corr = Mul(shift, err);
            var m = new float[9];
            strength = Mathf.Clamp01(strength);
            for (int i = 0; i < 9; i++) m[i] = I[i] + corr[i] * strength;
            return m;
        }

        static float[] Mul(float[] a, float[] b)
        {
            var r = new float[9];
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                    r[i * 3 + j] = a[i * 3] * b[j] + a[i * 3 + 1] * b[3 + j] + a[i * 3 + 2] * b[6 + j];
            return r;
        }
    }

    /// <summary>Marks a UI graphic that shows a fixed colour (e.g. a swatch) so palette changes don't recolour it.</summary>
    [DisallowMultipleComponent]
    public class FixedColor : MonoBehaviour { }
}
