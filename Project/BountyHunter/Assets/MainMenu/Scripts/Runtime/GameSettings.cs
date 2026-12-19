using System;
using System.Collections.Generic;
using System.IO;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace GameMenu
{
    /// <summary>Every value on the Options screen. Saved as JSON (see <see cref="GameSettings.FilePath"/>).</summary>
    [Serializable]
    public class SettingsData
    {
        public int version = GameSettings.CurrentVersion;

        [Header("Display")]
        [Tooltip("Index into GameSettings.WindowModeNames. -1 = leave the window as it is.")]
        public int windowMode = -1;
        [Tooltip("0 = leave the resolution as it is.")]
        public int resolutionWidth;
        public int resolutionHeight;
        public bool vSync = true;
        [Tooltip("Frames per second when V-Sync is off. 0 = unlimited.")]
        public int frameRateLimit;

        [Header("Graphics")]
        [Tooltip("Legacy: index into the project's Quality levels. -1 = the project default (the graphics options below replace it).")]
        public int qualityLevel = -1;
        [Tooltip("Index into GameSettings.GraphicsPresetNames (Low, Medium, High, Ultra, Custom).")]
        public int graphicsPreset = 2;
        [Tooltip("0 Off, 1 FXAA, 2 SMAA, 3 TAA")]
        public int antiAliasing = 3;
        [Tooltip("3D resolution as a fraction of the screen's (0.5 - 1). The interface stays sharp.")]
        public float renderScale = 1f;
        [Tooltip("How a reduced Render Scale is stretched back up: 0 Bilinear, 1 FSR 1.0 (sharper).")]
        public int upscaler = 1;
        [Tooltip("0 Off, 1 Low, 2 Medium, 3 High, 4 Ultra")]
        public int shadowQuality = 3;
        [Tooltip("City lights on at once: 0 Low, 1 Medium, 2 High, 3 Ultra")]
        public int lightQuality = 2;
        [Tooltip("Live reflections: 0 Off, 1 Low, 2 High")]
        public int reflectionQuality = 1;
        public bool ambientOcclusion = true;
        [Tooltip("0 Near, 1 Medium, 2 Far, 3 Maximum")]
        public int drawDistance = 2;
        [Tooltip("Tiny far-away details skipped: 0 Off, 1 Low, 2 High")]
        public int detailCulling = 1;
        [Tooltip("0 Full, 1 Half, 2 Quarter")]
        public int textureQuality;
        [Tooltip("0 Off, 1 On, 2 Forced")]
        public int anisotropic = 1;
        [Tooltip("0 Off, 1 Light, 2 Medium, 3 Heavy")]
        public int rainDensity = 2;
        [Tooltip("Rooms behind building windows: 0 Flat, 1 Near, 2 Everywhere")]
        public int windowDetail = 1;
        [Tooltip("0 Low, 1 Medium, 2 High")]
        public int crowdDensity = 2;
        public float fieldOfView = 70f;
        [Tooltip("0-100, 50 = the scene's own exposure.")]
        public float brightness = 50f;
        public bool bloom = true;

        [Header("Accessibility")]
        [Tooltip("Colour blindness the screen filter corrects for: 0 Off, 1 Protanopia, 2 Deuteranopia, 3 Tritanopia.")]
        public int colorBlindMode;
        [Tooltip("Strength of the colour-blind screen filter, 0-100.")]
        public float colorFilterStrength = 80f;
        [Tooltip("Interface colours by role (Options > Colors). Empty = the default palette; missing roles keep theirs.")]
        public List<HudColorEntry> hudColors = new List<HudColorEntry>();

        [Header("Audio (0-100)")]
        public float masterVolume = 100f;
        public float effectsVolume = 80f;
        [Tooltip("Main menu background music (the track is Assets/MainMenu/Resources/Music/MainMenuMusic).")]
        public float musicVolume = 70f;
        [Tooltip("Characters talking: NPCs, calls on the armband, the narrator.")]
        public float voiceVolume = 90f;
        [Tooltip("Characters speak their lines out loud (off = text only).")]
        public bool voices = true;
        [Tooltip("The HSC Neural OS talks you through each tutorial step out loud.")]
        public bool tutorialVoice = true;
        public bool muteInBackground = true;

        [Header("Controls")]
        public float mouseSensitivity = 1f;
        public bool invertY;
        [Tooltip("Rebound keys (Options ▸ Controls). Empty = the defaults; actions missing from the list keep theirs.")]
        public List<KeyBindingEntry> keyBindings = new List<KeyBindingEntry>();
        [Tooltip("Controller: right stick camera speed (1 = default).")]
        public float padLookSensitivity = 1f;
        [Tooltip("Controller: right stick up looks down.")]
        public bool padInvertY;
        [Tooltip("Controller rumble on shots and hits.")]
        public bool padVibration = true;
        [Tooltip("Controller: the camera slows a little while the crosshair is on an enemy.")]
        public bool padAimAssist = true;
        [Tooltip("Controller: speed of the menu pointer the left stick moves (1 = default).")]
        public float padCursorSpeed = 1f;

        [Header("Interface")]
        public bool showMinimap = true;
        public bool showFps;
        [Tooltip("Size of every on-screen interface (HUD, menus, windows), 0.8-1.25.")]
        public float uiScale = 1f;
        [Tooltip("Text size: 0 Normal, 1 Large, 2 Extra Large (small labels grow the most).")]
        public int textSize;
        [Tooltip("Plain, easier-to-read letters instead of the wide techno font on labels and headings.")]
        public bool readableFont;
        [Tooltip("Text gets a dark outline and panels behind text are more solid.")]
        public bool highContrastText;

        [Header("Gameplay")]
        [Tooltip("Cars can roll over above this speed (mph): turning too hard, or sliding sideways into a kerb. 130 or more = never.")]
        public float rolloverSpeedMph = 45f;
        [Tooltip("Right mouse toggles aiming down sights instead of holding it.")]
        public bool aimToggle;
        [Tooltip("Mouse speed while zoomed in (1 = matches the hip-fire speed on screen).")]
        public float aimSensitivity = 1f;
        [Tooltip("Opens the pause menu when you switch to another window (solo only: a co-op world keeps going). Off = the game keeps running and stays on screen.")]
        public bool pauseWhenUnfocused;
    }

    /// <summary>One interface colour (role name from <see cref="HudColor"/>, hex RGB).</summary>
    [Serializable]
    public class HudColorEntry
    {
        public string role;
        public string hex;
    }

    /// <summary>
    /// Loads, applies and saves the player's settings. They are read once at startup (before the first scene loads)
    /// and written back a moment after every change, so they survive restarting the game.
    /// Change a value on <see cref="Current"/>, then call <see cref="NotifyChanged"/>.
    /// </summary>
    public static class GameSettings
    {
        public static readonly string[] WindowModeNames = { "Fullscreen", "Exclusive Fullscreen", "Windowed" };
        static readonly FullScreenMode[] WindowModes = { FullScreenMode.FullScreenWindow, FullScreenMode.ExclusiveFullScreen, FullScreenMode.Windowed };
        public static readonly int[] FrameRateLimits = { 0, 30, 60, 90, 120, 144, 165, 240 };
        public static readonly string[] AntiAliasingNames = { "Off", "FXAA", "SMAA", "TAA" };
        /// <summary>Rollover Speed at or above this (mph) means cars never tip over.</summary>
        public const float RolloverNever = 130f;

        /// <summary>Settings file format. 2 = graphics presets + colour options (older files start on High); 3 = rollover speed default 45 mph.</summary>
        public const int CurrentVersion = 3;

        // ---- graphics option lists (index = the value saved in SettingsData) ----
        public static readonly string[] GraphicsPresetNames = { "Low", "Medium", "High", "Ultra", "Custom" };
        public const int PresetCustom = 4;
        public static readonly string[] UpscalerNames = { "Bilinear", "FSR 1.0" };
        public static readonly string[] ShadowQualityNames = { "Off", "Low", "Medium", "High", "Ultra" };
        public static readonly string[] LightQualityNames = { "Low", "Medium", "High", "Ultra" };
        public static readonly string[] ReflectionQualityNames = { "Off", "Low", "High" };
        public static readonly string[] DrawDistanceNames = { "Near", "Medium", "Far", "Maximum" };
        public static readonly string[] DetailCullingNames = { "Off", "Low", "High" };
        public static readonly string[] TextureQualityNames = { "Full", "Half", "Quarter" };
        public static readonly string[] AnisotropicNames = { "Off", "On", "Forced" };
        public static readonly string[] RainDensityNames = { "Off", "Light", "Medium", "Heavy" };
        public static readonly string[] WindowDetailNames = { "Flat", "Nearby", "Everywhere" };
        public static readonly string[] CrowdDensityNames = { "Low", "Medium", "High" };

        // What each level means.
        public static readonly float[] DrawDistances = { 900f, 1250f, 1700f, 3500f };
        public static readonly int[] LightCounts = { 24, 48, 96, 192 };
        public static readonly float[] LightDistances = { 60f, 100f, 160f, 260f };
        public static readonly float[] RainDensities = { 0f, 0.35f, 0.7f, 1f };
        public static readonly float[] WindowDetailDistances = { 0.01f, 220f, 0f };   // 0 = no limit
        public static readonly float[] CrowdDensities = { 0.4f, 0.7f, 1f };
        public static readonly float[] DetailCullingPercent = { 0f, 0.6f, 1.5f };

        /// <summary>Sets every graphics option to a preset (0 Low .. 3 Ultra).</summary>
        public static void ApplyGraphicsPreset(SettingsData s, int preset)
        {
            preset = Mathf.Clamp(preset, 0, 3);
            s.graphicsPreset = preset;
            s.antiAliasing = new[] { 1, 2, 3, 3 }[preset];
            s.renderScale = new[] { 0.75f, 0.9f, 1f, 1f }[preset];
            s.upscaler = 1;
            s.shadowQuality = new[] { 1, 2, 3, 4 }[preset];
            s.lightQuality = preset;
            s.reflectionQuality = new[] { 0, 1, 1, 2 }[preset];
            s.ambientOcclusion = preset >= 2;
            s.drawDistance = preset;
            s.detailCulling = new[] { 2, 2, 1, 0 }[preset];
            s.textureQuality = preset == 0 ? 1 : 0;
            s.anisotropic = new[] { 0, 1, 1, 2 }[preset];
            s.rainDensity = new[] { 1, 2, 2, 3 }[preset];
            s.windowDetail = new[] { 0, 1, 1, 2 }[preset];
            s.crowdDensity = new[] { 0, 1, 2, 2 }[preset];
        }

        /// <summary>The preset these graphics options match exactly, or <see cref="PresetCustom"/>.</summary>
        public static int MatchGraphicsPreset(SettingsData s)
        {
            var probe = new SettingsData();
            for (int p = 0; p < 4; p++)
            {
                ApplyGraphicsPreset(probe, p);
                if (probe.antiAliasing == s.antiAliasing && Mathf.Abs(probe.renderScale - s.renderScale) < 0.001f && probe.upscaler == s.upscaler
                    && probe.shadowQuality == s.shadowQuality && probe.lightQuality == s.lightQuality && probe.reflectionQuality == s.reflectionQuality
                    && probe.ambientOcclusion == s.ambientOcclusion && probe.drawDistance == s.drawDistance && probe.detailCulling == s.detailCulling
                    && probe.textureQuality == s.textureQuality && probe.anisotropic == s.anisotropic && probe.rainDensity == s.rainDensity
                    && probe.windowDetail == s.windowDetail && probe.crowdDensity == s.crowdDensity)
                    return p;
            }
            return PresetCustom;
        }

        /// <summary>The interface palette saved in the settings (missing roles = the default palette).</summary>
        public static Color[] HudPalette(SettingsData s)
        {
            var colors = GameColors.Preset(0);
            if (s.hudColors == null) return colors;
            foreach (var e in s.hudColors)
            {
                if (e == null || string.IsNullOrEmpty(e.role) || !Enum.TryParse(e.role, out HudColor role)) continue;
                int i = (int)role;
                if (i >= 0 && i < colors.Length) colors[i] = GameColors.FromHex(e.hex, colors[i]);
            }
            return colors;
        }

        /// <summary>Stores a whole palette (only roles that differ from the default are written).</summary>
        public static void SetHudPalette(SettingsData s, Color[] colors)
        {
            var list = new List<HudColorEntry>();
            var def = GameColors.Preset(0);
            for (int i = 0; i < GameColors.RoleCount && i < colors.Length; i++)
                if (!GameColors.Same(colors[i], def[i]))
                    list.Add(new HudColorEntry { role = ((HudColor)i).ToString(), hex = GameColors.ToHex(colors[i]) });
            s.hudColors = list;
        }

        /// <summary>Optional: keep settings somewhere else (tests).</summary>
        public static string PathOverride;

        public static string FilePath => !string.IsNullOrEmpty(PathOverride) ? PathOverride
            : Path.Combine(Application.persistentDataPath, "settings.json");

        static SettingsData _current;
        static bool _dirty, _displayPending, _focusMuted;
        static float _lastChange;

        /// <summary>Bumped on every change, so runtime objects can tell they need to re-apply.</summary>
        public static int Version { get; private set; }

        /// <summary>A setting changed (already applied).</summary>
        public static event Action Changed;

        public static SettingsData Current
        {
            get
            {
                if (_current == null) Load();
                return _current;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            // Domain reload is off in this project: re-read the file every play session.
            _current = null;
            _dirty = _displayPending = _focusMuted = false;
            Changed = null;
            Version++;
        }

        // ================================================================== load / save

        public static void Load()
        {
            _current = null;
            try
            {
                if (File.Exists(FilePath)) _current = JsonUtility.FromJson<SettingsData>(File.ReadAllText(FilePath));
            }
            catch (Exception e) { Debug.LogWarning("[GameMenu] Could not read settings, using defaults: " + e.Message); }
            if (_current == null) _current = new SettingsData();
            Sanitize(_current);
            Version++;
        }

        public static void Save()
        {
            if (_current == null) return;
            _dirty = false;
            try
            {
                var dir = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(FilePath, JsonUtility.ToJson(_current, true));
            }
            catch (Exception e) { Debug.LogWarning("[GameMenu] Could not save settings: " + e.Message); }
        }

        public static void SaveIfDirty()
        {
            if (_dirty) Save();
        }

        static void Sanitize(SettingsData s)
        {
            s.windowMode = Mathf.Clamp(s.windowMode, -1, WindowModes.Length - 1);
            s.antiAliasing = Mathf.Clamp(s.antiAliasing, 0, AntiAliasingNames.Length - 1);
            s.fieldOfView = Mathf.Clamp(s.fieldOfView, 50f, 120f);
            s.brightness = Mathf.Clamp(s.brightness, 0f, 100f);
            s.masterVolume = Mathf.Clamp(s.masterVolume, 0f, 100f);
            s.effectsVolume = Mathf.Clamp(s.effectsVolume, 0f, 100f);
            s.voiceVolume = Mathf.Clamp(s.voiceVolume, 0f, 100f);
            s.musicVolume = Mathf.Clamp(s.musicVolume, 0f, 100f);
            s.mouseSensitivity = Mathf.Clamp(s.mouseSensitivity, 0.05f, 5f);
            // Files from before the controller options read 0 here: start them on the defaults.
            s.padLookSensitivity = s.padLookSensitivity <= 0f ? 1f : Mathf.Clamp(s.padLookSensitivity, 0.2f, 3f);
            s.padCursorSpeed = s.padCursorSpeed <= 0f ? 1f : Mathf.Clamp(s.padCursorSpeed, 0.25f, 3f);
            s.rolloverSpeedMph = Mathf.Clamp(s.rolloverSpeedMph, 20f, RolloverNever);
            s.aimSensitivity = Mathf.Clamp(s.aimSensitivity, 0.2f, 2f);
            if (s.version < 2)
            {
                // Before the graphics options existed everything ran at the maximum; start older saves on High
                // (and on the project's own quality level: the options below now set what it used to).
                ApplyGraphicsPreset(s, 2);
                s.qualityLevel = -1;
                s.colorFilterStrength = 80f;
            }
            // The rollover speed's default went from 60 to 45 mph (real rollovers): files still on the old default move
            // with it, once (a 60 picked after this is the player's choice and stays).
            if (s.version < 3 && Mathf.Approximately(s.rolloverSpeedMph, 60f)) s.rolloverSpeedMph = 45f;
            s.version = CurrentVersion;
            if (s.qualityLevel >= QualitySettings.names.Length) s.qualityLevel = -1;
            s.graphicsPreset = Mathf.Clamp(s.graphicsPreset, 0, PresetCustom);
            s.renderScale = Mathf.Clamp(s.renderScale, 0.5f, 1f);
            s.upscaler = Mathf.Clamp(s.upscaler, 0, UpscalerNames.Length - 1);
            s.shadowQuality = Mathf.Clamp(s.shadowQuality, 0, ShadowQualityNames.Length - 1);
            s.lightQuality = Mathf.Clamp(s.lightQuality, 0, LightQualityNames.Length - 1);
            s.reflectionQuality = Mathf.Clamp(s.reflectionQuality, 0, ReflectionQualityNames.Length - 1);
            s.drawDistance = Mathf.Clamp(s.drawDistance, 0, DrawDistanceNames.Length - 1);
            s.detailCulling = Mathf.Clamp(s.detailCulling, 0, DetailCullingNames.Length - 1);
            s.textureQuality = Mathf.Clamp(s.textureQuality, 0, TextureQualityNames.Length - 1);
            s.anisotropic = Mathf.Clamp(s.anisotropic, 0, AnisotropicNames.Length - 1);
            s.rainDensity = Mathf.Clamp(s.rainDensity, 0, RainDensityNames.Length - 1);
            s.windowDetail = Mathf.Clamp(s.windowDetail, 0, WindowDetailNames.Length - 1);
            s.crowdDensity = Mathf.Clamp(s.crowdDensity, 0, CrowdDensityNames.Length - 1);
            s.colorBlindMode = Mathf.Clamp(s.colorBlindMode, 0, GameColors.FilterNames.Length - 1);
            s.colorFilterStrength = Mathf.Clamp(s.colorFilterStrength, 0f, 100f);
            if (s.hudColors == null) s.hudColors = new List<HudColorEntry>();
            if (s.frameRateLimit < 0) s.frameRateLimit = 0;
            if (s.keyBindings == null) s.keyBindings = new List<KeyBindingEntry>();
        }

        /// <summary>Puts everything back to the defaults (and saves).</summary>
        public static void ResetToDefaults()
        {
            _current = new SettingsData();
            NotifyChanged(display: true);
        }

        // ================================================================== applying

        /// <summary>
        /// Call after changing a value on <see cref="Current"/>: applies it right away and saves the file shortly
        /// after. Pass <paramref name="display"/> for resolution / window mode (applied after a short pause, so
        /// clicking through resolutions doesn't resize the window on every click).
        /// </summary>
        public static void NotifyChanged(bool display = false)
        {
            _dirty = true;
            _lastChange = Time.unscaledTime;
            if (display) _displayPending = true;
            Version++;
            ApplyRuntime();
            Changed?.Invoke();
        }

        /// <summary>Applies everything (called once at startup).</summary>
        public static void ApplyAll()
        {
            ApplyDisplay();
            ApplyRuntime();
        }

        /// <summary>Driven every frame by <see cref="SettingsRuntime"/>: deferred display changes and saving.</summary>
        internal static void Tick()
        {
            float since = Time.unscaledTime - _lastChange;
            if (_displayPending && since > 0.6f) { _displayPending = false; ApplyDisplay(); }
            if (_dirty && since > 0.4f) Save();
        }

        internal static void SetFocusMuted(bool muted)
        {
            if (_focusMuted == muted) return;
            _focusMuted = muted;
            ApplyAudio();
        }

        static void ApplyRuntime()
        {
            var s = Current;
#if UNITY_EDITOR
            RememberEditorState();
#endif
            // Quality first: switching levels resets V-Sync to the level's own value.
            if (s.qualityLevel >= 0 && s.qualityLevel < QualitySettings.names.Length && QualitySettings.GetQualityLevel() != s.qualityLevel)
                QualitySettings.SetQualityLevel(s.qualityLevel, true);
            QualitySettings.vSyncCount = s.vSync ? 1 : 0;
            Application.targetFrameRate = s.vSync || s.frameRateLimit <= 0 ? -1 : s.frameRateLimit;

            ApplyAudio();

            GraphicsQuality.Apply(s);
            GameColors.Apply(HudPalette(s));

            Keybinds.Load(s.keyBindings);
            CityPlayerController.LookSensitivityScale = s.mouseSensitivity;
            CityPlayerController.InvertLookY = s.invertY;
            Keybinds.PadLookSensitivity = s.padLookSensitivity;
            Keybinds.PadInvertY = s.padInvertY;
            Keybinds.PadVibration = s.padVibration;
            Keybinds.PadAimAssist = s.padAimAssist;
            Keybinds.PadCursorSpeed = s.padCursorSpeed;
            if (!s.padVibration) Keybinds.TickRumble(true);
            Minimap.HiddenBySettings = !s.showMinimap;
            UIAccess.Apply(s.uiScale, s.textSize, s.readableFont, s.highContrastText);
            CityCarPhysics.RolloverSpeedMph = s.rolloverSpeedMph >= RolloverNever ? float.PositiveInfinity : s.rolloverSpeedMph;
            HeldItemController.AimToggle = s.aimToggle;
            HeldItemController.AimSensitivity = s.aimSensitivity;
        }

        static void ApplyAudio()
        {
            var s = Current;
            AudioListener.volume = _focusMuted ? 0f : s.masterVolume / 100f;
            HUDAudio.Volume = s.effectsVolume / 100f;
            Voices.Voice.Volume = s.voiceVolume / 100f;
            Voices.Voice.Muted = !s.voices;
        }

        static void ApplyDisplay()
        {
            // The editor's Game view decides its own size; this only does something in a built game.
            if (Application.isEditor) return;
            var s = Current;
            var mode = s.windowMode >= 0 ? WindowModes[s.windowMode] : Screen.fullScreenMode;
            int w = s.resolutionWidth > 0 ? s.resolutionWidth : Screen.width;
            int h = s.resolutionHeight > 0 ? s.resolutionHeight : Screen.height;
            if (w == Screen.width && h == Screen.height && mode == Screen.fullScreenMode) return;
            Screen.SetResolution(w, h, mode);
        }

#if UNITY_EDITOR
        // Quality level and V-Sync are project settings in the editor: put them back when play mode ends.
        static int _editorQuality = -1, _editorVSync;

        static void RememberEditorState()
        {
            if (_editorQuality >= 0) return;
            _editorQuality = QualitySettings.GetQualityLevel();
            _editorVSync = QualitySettings.vSyncCount;
            Application.quitting += RestoreEditorState;
        }

        static void RestoreEditorState()
        {
            Application.quitting -= RestoreEditorState;
            if (_editorQuality < 0) return;
            if (QualitySettings.GetQualityLevel() != _editorQuality) QualitySettings.SetQualityLevel(_editorQuality, true);
            QualitySettings.vSyncCount = _editorVSync;
            Application.targetFrameRate = -1;
            _editorQuality = -1;
        }
#endif

        // ================================================================== option lists for the UI

        public static int WindowModeIndex
        {
            get
            {
                if (Current.windowMode >= 0) return Current.windowMode;
                switch (Screen.fullScreenMode)
                {
                    case FullScreenMode.ExclusiveFullScreen: return 1;
                    case FullScreenMode.Windowed: return 2;
                    default: return 0;
                }
            }
        }

        /// <summary>Distinct resolutions the monitor supports, smallest first (always includes the current one).</summary>
        public static List<Vector2Int> Resolutions()
        {
            var list = new List<Vector2Int>();
            foreach (var r in Screen.resolutions)
            {
                var v = new Vector2Int(r.width, r.height);
                if (!list.Contains(v)) list.Add(v);
            }
            var cur = CurrentResolution;
            if (!list.Contains(cur)) list.Add(cur);
            list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return list;
        }

        public static Vector2Int CurrentResolution => Current.resolutionWidth > 0
            ? new Vector2Int(Current.resolutionWidth, Current.resolutionHeight)
            : new Vector2Int(Screen.width, Screen.height);

        public static int FrameRateIndex
        {
            get
            {
                int i = Array.IndexOf(FrameRateLimits, Current.frameRateLimit);
                return i >= 0 ? i : 0;
            }
        }

        public static int QualityIndex => Current.qualityLevel >= 0 ? Current.qualityLevel : QualitySettings.GetQualityLevel();
    }
}
