using System;
using System.Collections.Generic;
using System.Globalization;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using UnityEngine.UI;

namespace GameMenu
{
    /// <summary>
    /// The Options screen, shared by the main menu and the pause menu. Every change is applied immediately and saved
    /// to disk (see <see cref="GameSettings"/>), so it is still set the next time the game starts.
    /// To add a setting: add a field to <see cref="SettingsData"/>, apply it in GameSettings / SettingsRuntime, and
    /// add a row in one of the Build* methods below.
    /// </summary>
    public class OptionsPanel : MonoBehaviour, IMenuPanel
    {
        static readonly string[] TabNames = { "DISPLAY", "GRAPHICS", "AUDIO", "CONTROLS", "GAMEPLAY", "INTERFACE", "COLORS" };

        Action _onClose;
        CanvasGroup _group;
        RectTransform _panel, _content;
        ScrollRect _scroll;
        Text _desc;
        readonly List<(Text label, Image underline)> _tabs = new List<(Text, Image)>();
        readonly List<Action> _refreshers = new List<Action>();
        int _tab;
        float _fade;

        // Key capture (Controls tab): waiting for the new key of one action's slot.
        RectTransform _capOverlay;
        Text _capTitle;
        bool _capturing;
        GameAction _capAction;
        int _capSlot, _capStartFrame;

        public bool IsOpen { get; private set; }

        static SettingsData S => GameSettings.Current;

        public static OptionsPanel Create(Transform parent, Action onClose)
        {
            var rt = DeviceUI.Rect(parent, "Options").FillParent();
            var p = rt.gameObject.AddComponent<OptionsPanel>();
            p._onClose = onClose;
            p.Build();
            rt.gameObject.SetActive(false);
            return p;
        }

        public void Open()
        {
            IsOpen = true;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            _fade = 0f;
            _group.alpha = 0f;
            ShowTab(_tab);
        }

        public void Close()
        {
            if (!IsOpen) return;
            if (_capturing) EndCapture();
            IsOpen = false;
            GameSettings.SaveIfDirty();
            gameObject.SetActive(false);
            _onClose?.Invoke();
        }

        void OnDisable()
        {
            if (_capturing) EndCapture();
        }

        void Update()
        {
            _fade = Mathf.MoveTowards(_fade, 1f, Time.unscaledDeltaTime * 8f);
            _group.alpha = _fade;
            float e = 1f - (1f - _fade) * (1f - _fade);
            _panel.localScale = Vector3.one * Mathf.Lerp(0.975f, 1f, e);
            if (_capturing) UpdateCapture();
        }

        // ================================================================== layout

        void Build()
        {
            _group = gameObject.AddComponent<CanvasGroup>();
            var dim = DeviceUI.Img(transform, new Color(0f, 0.005f, 0.015f, 0.72f), null, "Dim", raycast: true);
            dim.rectTransform.FillParent();

            _panel = DeviceUI.Panel(transform, MenuTheme.PanelBg, MenuTheme.Accent.Alpha(0.35f), "Panel", DeviceUI.Chamfer).rectTransform;
            _panel.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1180f, 820f));
            _panel.GetComponent<Image>().raycastTarget = true;

            var kicker = DeviceUI.Text(_panel, DeviceUI.Track("SYSTEM // CONFIG"), MenuTheme.BodyBold, 16, MenuTheme.Accent, TextAnchor.UpperLeft);
            kicker.rectTransform.TopStrip(34f, 22f, 56f, 56f);
            var title = DeviceUI.Text(_panel, "OPTIONS", MenuTheme.Title, 40, MenuTheme.Text, TextAnchor.UpperLeft);
            title.rectTransform.TopStrip(56f, 50f, 56f, 56f);
            DeviceUI.AddGlow(title, MenuTheme.Accent, 0.5f);

            var saved = DeviceUI.Text(_panel, "Changes apply instantly and are saved automatically", MenuTheme.Body, 18, MenuTheme.Dim, TextAnchor.UpperRight);
            saved.rectTransform.TopStrip(74f, 24f, 56f, 56f);

            // Tabs
            var tabRow = DeviceUI.Rect(_panel, "Tabs").TopStrip(126f, 46f, 56f, 56f);
            DeviceUI.HStack(tabRow, 8f);
            for (int i = 0; i < TabNames.Length; i++)
            {
                int index = i;
                var tab = DeviceUI.Rect(tabRow, "Tab " + TabNames[i]);
                tab.Layout(-1f, -1f, 1f);
                var label = DeviceUI.Text(tab, DeviceUI.Track(TabNames[i]), MenuTheme.Display, 15, MenuTheme.Dim, TextAnchor.MiddleCenter);
                label.rectTransform.FillParent();
                var underline = DeviceUI.Img(tab, MenuTheme.Accent, null, "Underline");
                underline.rectTransform.anchorMin = new Vector2(0f, 0f);
                underline.rectTransform.anchorMax = new Vector2(1f, 0f);
                underline.rectTransform.pivot = new Vector2(0.5f, 0f);
                underline.rectTransform.sizeDelta = new Vector2(0f, 3f);
                var bg = DeviceUI.Img(tab, MenuTheme.Accent.Alpha(0f), null, "Hover");
                bg.rectTransform.FillParent();
                bg.transform.SetAsFirstSibling();
                DeviceUI.Clickable(tab, () => ShowTab(index), bg, MenuTheme.Accent.Alpha(0f), MenuTheme.Accent.Alpha(0.08f));
                _tabs.Add((label, underline));
            }
            var tabLine = DeviceUI.Img(_panel, MenuTheme.Accent.Alpha(0.18f), null, "Tab Line");
            tabLine.rectTransform.TopStrip(172f, 1f, 56f, 56f);

            // Rows
            _scroll = DeviceUI.Scroll(_panel, out _content, 6f, new RectOffset(0, 8, 14, 14), MenuTheme.Accent.Alpha(0.6f), "Rows");
            _scroll.GetComponent<RectTransform>().FillParent(56f, 178f, 44f, 150f);

            // Description + footer
            var descLine = DeviceUI.Img(_panel, MenuTheme.Accent.Alpha(0.18f), null, "Footer Line");
            descLine.rectTransform.anchorMin = new Vector2(0f, 0f);
            descLine.rectTransform.anchorMax = new Vector2(1f, 0f);
            descLine.rectTransform.pivot = new Vector2(0.5f, 0f);
            descLine.rectTransform.offsetMin = new Vector2(56f, 140f);
            descLine.rectTransform.offsetMax = new Vector2(-56f, 141f);

            _desc = DeviceUI.Text(_panel, "", MenuTheme.Body, 20, MenuTheme.Dim, TextAnchor.UpperLeft, true, "Description");
            _desc.rectTransform.anchorMin = new Vector2(0f, 0f);
            _desc.rectTransform.anchorMax = new Vector2(1f, 0f);
            _desc.rectTransform.pivot = new Vector2(0f, 1f);
            _desc.rectTransform.offsetMin = new Vector2(56f, 86f);
            _desc.rectTransform.offsetMax = new Vector2(-56f, 128f);

            var footer = DeviceUI.Rect(_panel, "Footer");
            footer.anchorMin = new Vector2(0f, 0f);
            footer.anchorMax = new Vector2(1f, 0f);
            footer.pivot = new Vector2(0.5f, 0f);
            footer.offsetMin = new Vector2(56f, 30f);
            footer.offsetMax = new Vector2(-56f, 78f);
            DeviceUI.HStack(footer, 16f);
            var reset = DeviceUI.Button(footer, DeviceUI.Track("RESET TO DEFAULTS"), ButtonLook.Outline(MenuTheme.Hot, new Color(0.06f, 0.03f, 0.05f)), () =>
            {
                GameSettings.ResetToDefaults();
                ShowTab(_tab);
                SetDescription("Every setting is back to its default.");
            }, MenuTheme.Display, 14);
            reset.Layout(-1f, 300f);
            var spacer = DeviceUI.Rect(footer, "Spacer");
            spacer.Layout(-1f, -1f, 1f);
            var hint = DeviceUI.Text(footer, "ESC  BACK", MenuTheme.Body, 18, MenuTheme.Faint, TextAnchor.MiddleRight);
            hint.Layout(-1f, 120f);
            var back = DeviceUI.Button(footer, DeviceUI.Track("BACK"), ButtonLook.Solid(MenuTheme.Accent, new Color(0.02f, 0.05f, 0.06f)), Close, MenuTheme.Display, 15);
            back.Layout(-1f, 220f);

            BuildCaptureOverlay();
        }

        /// <summary>Covers the panel while waiting for a key, so the click that picks a mouse button can't hit anything.</summary>
        void BuildCaptureOverlay()
        {
            _capOverlay = DeviceUI.Rect(_panel, "Key Capture").FillParent();
            var dim = DeviceUI.Img(_capOverlay, new Color(0f, 0.005f, 0.015f, 0.78f), null, "Dim", raycast: true);
            dim.rectTransform.FillParent();
            var box = DeviceUI.Panel(_capOverlay, MenuTheme.PanelBg, MenuTheme.Accent.Alpha(0.6f), "Box", DeviceUI.Chamfer).rectTransform;
            box.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 230f));
            var kicker = DeviceUI.Text(box, DeviceUI.Track("PRESS A KEY"), MenuTheme.Display, 15, MenuTheme.Accent, TextAnchor.UpperCenter, false, "Kicker");
            kicker.rectTransform.TopStrip(34f, 22f);
            _capTitle = DeviceUI.Text(box, "", MenuTheme.Title, 30, MenuTheme.Text, TextAnchor.UpperCenter, false, "Action");
            _capTitle.rectTransform.TopStrip(70f, 44f, 20f, 20f);
            DeviceUI.AddGlow(_capTitle, MenuTheme.Accent, 0.4f);
            string accent = ColorUtility.ToHtmlStringRGB(MenuTheme.Accent);
            var help = DeviceUI.Text(box, "Press the new key or mouse button.\n<color=#" + accent + ">ESC</color>  cancel        <color=#" + accent + ">BACKSPACE</color>  clear",
                                     MenuTheme.Body, 21, MenuTheme.Dim, TextAnchor.UpperCenter, false, "Help");
            help.rectTransform.TopStrip(130f, 70f, 20f, 20f);
            help.lineSpacing = 1.15f;
            _capOverlay.gameObject.SetActive(false);
        }

        void SetDescription(string text) => _desc.text = text ?? "";

        void ShowTab(int index)
        {
            _tab = index;
            for (int i = 0; i < _tabs.Count; i++)
            {
                bool on = i == index;
                _tabs[i].label.color = on ? MenuTheme.Accent : MenuTheme.Dim;
                _tabs[i].underline.enabled = on;
            }
            DeviceUI.Clear(_content);
            _refreshers.Clear();
            ReleaseGradients();
            SetDescription("Hover a setting to see what it does.");
            switch (index)
            {
                case 0: BuildDisplay(); break;
                case 1: BuildGraphics(); break;
                case 2: BuildAudio(); break;
                case 3: BuildControls(); break;
                case 4: BuildGameplay(); break;
                case 5: BuildInterface(); break;
                default: BuildColors(); break;
            }
            _scroll.verticalNormalizedPosition = 1f;
        }

        void RefreshAll()
        {
            foreach (var r in _refreshers) r();
        }

        // ================================================================== tabs

        void BuildDisplay()
        {
            string editorNote = Application.isEditor ? " (In the Unity editor the Game view sets its own size; this applies in the built game.)" : "";
            Selector("Window Mode", "Fullscreen fills the screen in a borderless window; Exclusive takes over the display; Windowed runs in a movable window." + editorNote,
                () => GameSettings.WindowModeNames, () => GameSettings.WindowModeIndex,
                i => { S.windowMode = i; GameSettings.NotifyChanged(display: true); });

            var resolutions = GameSettings.Resolutions();
            Selector("Resolution", "Screen resolution." + editorNote,
                () => resolutions.ConvertAll(r => r.x + " x " + r.y).ToArray(),
                () => Mathf.Max(0, resolutions.IndexOf(GameSettings.CurrentResolution)),
                i => { S.resolutionWidth = resolutions[i].x; S.resolutionHeight = resolutions[i].y; GameSettings.NotifyChanged(display: true); });

            Toggle("V-Sync", "Locks the frame rate to your monitor's refresh rate to stop screen tearing.",
                () => S.vSync, v => { S.vSync = v; GameSettings.NotifyChanged(); RefreshAll(); });

            Selector("Frame Rate Limit", "Maximum frames per second. Only used while V-Sync is off.",
                () => Array.ConvertAll(GameSettings.FrameRateLimits, f => f == 0 ? "Unlimited" : f + " FPS"), () => GameSettings.FrameRateIndex,
                i => { S.frameRateLimit = GameSettings.FrameRateLimits[i]; GameSettings.NotifyChanged(); });
        }

        void BuildGraphics()
        {
            Header("QUALITY");
            Selector("Graphics Preset", "Sets every option below at once. Low and Medium run much faster on older or laptop graphics cards; Ultra is the most detailed. Changing any single option makes it Custom.",
                () => GameSettings.GraphicsPresetNames, () => S.graphicsPreset,
                i =>
                {
                    if (i == GameSettings.PresetCustom) { S.graphicsPreset = i; GameSettings.NotifyChanged(); return; }
                    GameSettings.ApplyGraphicsPreset(S, i);
                    GameSettings.NotifyChanged();
                    RefreshAll();
                    SetDescription("All graphics options set to " + GameSettings.GraphicsPresetNames[i] + ".");
                });

            Slider("Render Scale", "Resolution of the 3D world compared to your screen. Lower is much faster (the interface stays sharp). 100% = full resolution.", 50f, 100f, 5f,
                () => S.renderScale * 100f, v => { S.renderScale = v / 100f; GraphicsChanged(); }, v => v.ToString("0", CultureInfo.InvariantCulture) + "%");

            Selector("Upscaling", "How a Render Scale below 100% is stretched to the screen. FSR 1.0 keeps edges sharper; Bilinear is softer.",
                () => GameSettings.UpscalerNames, () => S.upscaler, i => { S.upscaler = i; GraphicsChanged(); });

            Selector("Anti-Aliasing", "Smooths jagged edges. TAA is smoothest, SMAA is a good middle ground, FXAA is fastest.",
                () => GameSettings.AntiAliasingNames, () => S.antiAliasing, i => { S.antiAliasing = i; GraphicsChanged(); });

            Selector("Texture Quality", "Sharpness of surface textures. Half or Quarter uses less video memory on cards with little of it.",
                () => GameSettings.TextureQualityNames, () => S.textureQuality, i => { S.textureQuality = i; GraphicsChanged(); });

            Selector("Texture Filtering", "Keeps roads and walls sharp at a glancing angle (anisotropic filtering). Very cheap on most cards.",
                () => GameSettings.AnisotropicNames, () => S.anisotropic, i => { S.anisotropic = i; GraphicsChanged(); });

            Header("LIGHTING");
            Selector("Shadow Quality", "Moonlight shadows: how far they reach and how sharp they are. One of the bigger costs; Off is fastest.",
                () => GameSettings.ShadowQualityNames, () => S.shadowQuality, i => { S.shadowQuality = i; GraphicsChanged(); });

            Selector("Dynamic Lights", "How many street lamps, signs and room lights shine at once (the nearest ones). Far lamps still glow; they just stop lighting the street. Lower is faster in busy areas.",
                () => GameSettings.LightQualityNames, () => S.lightQuality, i => { S.lightQuality = i; GraphicsChanged(); });

            Selector("Reflections", "Live reflections of the surroundings in wet streets, glass and cars. Off uses a fixed night-sky reflection. High refreshes often while you move, which costs the most.",
                () => GameSettings.ReflectionQualityNames, () => S.reflectionQuality, i => { S.reflectionQuality = i; GraphicsChanged(); });

            Toggle("Ambient Occlusion", "Soft contact shadows in corners and under objects (SSAO). Ultra draws it at full resolution.",
                () => S.ambientOcclusion, v => { S.ambientOcclusion = v; GraphicsChanged(); });

            Toggle("Bloom", "The glow around neon signs and bright lights.",
                () => S.bloom, v => { S.bloom = v; GameSettings.NotifyChanged(); });

            Header("WORLD DETAIL");
            Selector("Draw Distance", "How far away the city is drawn. Shorter distances fade the far skyline into the fog. Big effect when looking across the city.",
                () => GameSettings.DrawDistanceNames, () => S.drawDistance, i => { S.drawDistance = i; GraphicsChanged(); });

            Selector("Detail Culling", "Skips objects too small on screen to notice (distant props, signs, cars) and switches detailed props (vents, bins, hydrants) to simpler models sooner. High is faster in wide views.",
                () => GameSettings.DetailCullingNames, () => S.detailCulling, i => { S.detailCulling = i; GraphicsChanged(); });

            Selector("Window Interiors", "The rooms you see through building windows. Nearby draws them only on close buildings; Flat shows lit panes everywhere (fastest).",
                () => GameSettings.WindowDetailNames, () => S.windowDetail, i => { S.windowDetail = i; GraphicsChanged(); });

            Selector("Rain", "How heavy the rain is. Lots of rain drops cost time when the view is full of them.",
                () => GameSettings.RainDensityNames, () => S.rainDensity, i => { S.rainDensity = i; GraphicsChanged(); });

            Selector("Crowds", "How many people walk the streets. Lower helps slower processors.",
                () => GameSettings.CrowdDensityNames, () => S.crowdDensity, i => { S.crowdDensity = i; GraphicsChanged(); });

            Header("VIEW");
            Slider("Field of View", "How wide the first-person camera sees, in degrees.", 60f, 110f, 1f,
                () => S.fieldOfView, v => { S.fieldOfView = v; GameSettings.NotifyChanged(); }, v => v.ToString("0", CultureInfo.InvariantCulture));

            Slider("Brightness", "Overall image brightness. 50 is the city's normal exposure.", 0f, 100f, 1f,
                () => S.brightness, v => { S.brightness = v; GameSettings.NotifyChanged(); }, v => v.ToString("0", CultureInfo.InvariantCulture));
        }

        /// <summary>A single graphics option changed: the preset becomes whatever it now matches (usually Custom).</summary>
        void GraphicsChanged()
        {
            S.graphicsPreset = GameSettings.MatchGraphicsPreset(S);
            GameSettings.NotifyChanged();
            RefreshAll();
        }

        void BuildAudio()
        {
            Slider("Master Volume", "Volume of everything.", 0f, 100f, 1f,
                () => S.masterVolume, v => { S.masterVolume = v; GameSettings.NotifyChanged(); }, v => v.ToString("0", CultureInfo.InvariantCulture) + "%");

            Slider("Music Volume", "The main menu's background music.", 0f, 100f, 1f,
                () => S.musicVolume, v => { S.musicVolume = v; GameSettings.NotifyChanged(); }, v => v.ToString("0", CultureInfo.InvariantCulture) + "%");

            Slider("Effects Volume", "Weapons, pickups and interface sounds.", 0f, 100f, 1f,
                () => S.effectsVolume, v => { S.effectsVolume = v; GameSettings.NotifyChanged(); }, v => v.ToString("0", CultureInfo.InvariantCulture) + "%");

            Slider("Voice Volume", "Characters talking: people you meet, calls on your armband, the narrator.", 0f, 100f, 1f,
                () => S.voiceVolume, v => { S.voiceVolume = v; GameSettings.NotifyChanged(); }, v => v.ToString("0", CultureInfo.InvariantCulture) + "%");

            Toggle("Spoken Dialogue", "Characters speak their lines out loud. Off = read the text only.",
                () => S.voices, v => { S.voices = v; GameSettings.NotifyChanged(); });

            Toggle("Tutorial Voice Guide", "Your HSC Neural OS talks you through every step of the tutorial out loud (it needs Spoken Dialogue on).",
                () => S.tutorialVoice, v => { S.tutorialVoice = v; GameSettings.NotifyChanged(); });

            Toggle("Mute When Unfocused", "Silences the game while you're in another window.",
                () => S.muteInBackground, v => { S.muteInBackground = v; GameSettings.NotifyChanged(); });
        }

        void BuildControls()
        {
            Slider("Mouse Sensitivity", "How fast the camera turns when you move the mouse.", 0.1f, 3f, 0.05f,
                () => S.mouseSensitivity, v => { S.mouseSensitivity = v; GameSettings.NotifyChanged(); }, v => v.ToString("0.00", CultureInfo.InvariantCulture));

            Toggle("Invert Mouse Y", "Moving the mouse up looks down.",
                () => S.invertY, v => { S.invertY = v; GameSettings.NotifyChanged(); });

            string group = null;
            foreach (var info in Keybinds.Actions)
            {
                if (info.group != group)
                {
                    group = info.group;
                    KeyColumnsHeader(group);
                }
                KeyRow(info);
            }

            Header("FIXED KEYS");
            Binding("Select hotbar slot", "1 - 0  /  Mouse Wheel");
            Binding("Drop the whole stack", "Ctrl + " + Keybinds.KeyName(GameAction.DropItem));
            Binding("Pause menu / Back", "Esc");

            var row = DeviceUI.Rect(_content, "Reset Keys");
            row.Layout(76f);
            var reset = DeviceUI.Button(row, DeviceUI.Track("RESET KEY BINDINGS"), ButtonLook.Outline(MenuTheme.Accent, new Color(0.02f, 0.05f, 0.06f)), () =>
            {
                S.keyBindings = new List<KeyBindingEntry>();
                GameSettings.NotifyChanged();
                ShowTab(_tab);
                SetDescription("Every key is back to its default.");
            }, MenuTheme.Display, 14);
            ((RectTransform)reset.transform).Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, -4f), new Vector2(330f, 46f));

            BuildGamepad();
        }

        /// <summary>Controller settings and the (fixed) controller layout, at the end of the Controls tab.</summary>
        void BuildGamepad()
        {
            Header("GAMEPAD");
            Slider("Stick Look Speed", "How fast the camera turns with the right stick.", 0.2f, 3f, 0.05f,
                () => S.padLookSensitivity, v => { S.padLookSensitivity = v; GameSettings.NotifyChanged(); }, v => v.ToString("0.00", CultureInfo.InvariantCulture));
            Toggle("Invert Stick Y", "Pushing the right stick up looks down.",
                () => S.padInvertY, v => { S.padInvertY = v; GameSettings.NotifyChanged(); });
            Toggle("Aim Help", "The camera slows down a little while your crosshair is on an enemy (controller only).",
                () => S.padAimAssist, v => { S.padAimAssist = v; GameSettings.NotifyChanged(); });
            Toggle("Vibration", "The controller rumbles when you shoot and when you're hit.",
                () => S.padVibration, v => { S.padVibration = v; GameSettings.NotifyChanged(); });
            Slider("Menu Pointer Speed", "How fast the left stick moves the pointer in menus (A clicks, B goes back, right stick scrolls).", 0.25f, 3f, 0.05f,
                () => S.padCursorSpeed, v => { S.padCursorSpeed = v; GameSettings.NotifyChanged(); }, v => v.ToString("0.00", CultureInfo.InvariantCulture));

            Header("GAMEPAD LAYOUT");
            string P(PadButton b) => Keybinds.PadButtonName(b);
            Binding("Move / Look", "L STICK  /  R STICK");
            Binding("Sprint (click, keeps running)", P(PadButton.LS));
            Binding("Jump  ·  Interact  ·  Reload", P(PadButton.A) + "  ·  " + P(PadButton.X) + "  ·  " + P(PadButton.B));
            Binding("Aim  ·  Fire", P(PadButton.LT) + "  ·  " + P(PadButton.RT));
            Binding("Ability  ·  Switch Ability", P(PadButton.Y) + "  ·  " + P(PadButton.RS));
            Binding("Hotbar previous / next", P(PadButton.LB) + "  /  " + P(PadButton.RB));
            Binding("Flashlight  ·  Drop Item", P(PadButton.DUp) + "  ·  " + P(PadButton.DDown));
            Binding("Armband  ·  Inventory", P(PadButton.DLeft) + "  ·  " + P(PadButton.DRight));
            Binding("City Map (tap)", P(PadButton.View));
            Binding("Skills  ·  Minimap zoom", P(PadButton.ViewRight) + "  ·  " + P(PadButton.View) + " + D-PAD UP / DOWN");
            Binding("Pause", P(PadButton.Start));
            Binding("Drive: throttle / brake & reverse", P(PadButton.RT) + "  /  " + P(PadButton.LT));
            Binding("Drive: steer  ·  handbrake", "L STICK  ·  " + P(PadButton.A) + " / " + P(PadButton.RB));
            Binding("Drive: get out  ·  camera  ·  horn", P(PadButton.Y) + "  ·  " + P(PadButton.RS) + "  ·  " + P(PadButton.LS));
            Binding("Drive: lights  ·  flip car", P(PadButton.DUp) + "  ·  " + P(PadButton.B));
            Binding("Menus: pointer  ·  click  ·  back", "L STICK  ·  " + P(PadButton.A) + "  ·  " + P(PadButton.B));
            Binding("Menus: right click  ·  scroll", P(PadButton.X) + "  ·  R STICK");
        }

        const string KeyHelp = "  Click a key, then press the new key or mouse button (Esc cancels, Backspace clears).";
        const float KeyBoxW = 200f, KeyGap = 14f;

        /// <summary>Section header with PRIMARY / SECONDARY over the two key columns.</summary>
        void KeyColumnsHeader(string text)
        {
            var rt = DeviceUI.Rect(_content, "Header " + text);
            rt.Layout(58f);
            var t = DeviceUI.Text(rt, DeviceUI.Track(text), MenuTheme.Display, 14, MenuTheme.Accent, TextAnchor.LowerLeft);
            t.rectTransform.FillParent(22f, 0f, 22f, 10f);
            for (int slot = 0; slot < 2; slot++)
            {
                var c = DeviceUI.Text(rt, DeviceUI.Track(slot == 0 ? "PRIMARY" : "SECONDARY"), MenuTheme.Display, 11, MenuTheme.Faint, TextAnchor.LowerCenter);
                c.rectTransform.anchorMin = c.rectTransform.anchorMax = new Vector2(1f, 0f);
                c.rectTransform.pivot = new Vector2(1f, 0f);
                c.rectTransform.sizeDelta = new Vector2(KeyBoxW, 20f);
                c.rectTransform.anchoredPosition = new Vector2(-22f - (slot == 0 ? KeyBoxW + KeyGap : 0f), 10f);
            }
        }

        /// <summary>One rebindable action: its name and two key boxes (primary, secondary).</summary>
        void KeyRow(Keybinds.Info info)
        {
            var row = Row(info.label, info.description + KeyHelp, 56f);
            var label = row.Find("Label")?.GetComponent<Text>();
            for (int slot = 0; slot < 2; slot++)
            {
                int s = slot;
                var box = DeviceUI.Rect(row, slot == 0 ? "Primary" : "Secondary");
                box.anchorMin = box.anchorMax = new Vector2(1f, 0.5f);
                box.pivot = new Vector2(1f, 0.5f);
                box.sizeDelta = new Vector2(KeyBoxW, 40f);
                box.anchoredPosition = new Vector2(-22f - (slot == 0 ? KeyBoxW + KeyGap : 0f), 0f);
                var bg = DeviceUI.Img(box, MenuTheme.Track.Alpha(0.75f), DeviceUI.Chamfer, "Bg");
                bg.rectTransform.FillParent();
                var hover = DeviceUI.Img(box, MenuTheme.Accent.Alpha(0f), DeviceUI.Chamfer, "Hover");
                hover.rectTransform.FillParent();
                var frame = DeviceUI.Img(box, MenuTheme.Accent.Alpha(0.3f), DeviceUI.ChamferBorder, "Frame");
                frame.rectTransform.FillParent();
                var key = DeviceUI.Text(box, "", MenuTheme.Display, 15, MenuTheme.Text, TextAnchor.MiddleCenter, false, "Key");
                key.rectTransform.FillParent(6f, 0f, 6f, 0f);
                DeviceUI.Clickable(box, () => BeginCapture(info.action, s), hover, MenuTheme.Accent.Alpha(0f), MenuTheme.Accent.Alpha(0.14f));

                void Refresh()
                {
                    bool waiting = _capturing && _capAction == info.action && _capSlot == s;
                    int code = Keybinds.Get(info.action, s);
                    bool unbound = Keybinds.Get(info.action, 0) == Keybinds.None && Keybinds.Get(info.action, 1) == Keybinds.None;
                    if (waiting) { key.text = DeviceUI.Track("..."); key.color = MenuTheme.Accent; }
                    else if (code == Keybinds.None)
                    {
                        key.text = s == 0 && unbound ? DeviceUI.Track("UNBOUND") : "-";
                        key.color = s == 0 && unbound ? MenuTheme.Hot : MenuTheme.Faint;
                    }
                    else { key.text = Keybinds.CodeName(code); key.color = MenuTheme.Text; }
                    frame.color = waiting ? MenuTheme.Accent : unbound && s == 0 ? MenuTheme.Hot.Alpha(0.6f) : MenuTheme.Accent.Alpha(s == 0 ? 0.32f : 0.18f);
                    if (label != null) label.color = unbound ? MenuTheme.Hot : MenuTheme.Text;
                }
                _refreshers.Add(Refresh);
                Refresh();
            }
        }

        void BeginCapture(GameAction action, int slot)
        {
            _capturing = true;
            _capAction = action;
            _capSlot = slot;
            _capStartFrame = Time.frameCount;
            Keybinds.Capturing = true;
            _capTitle.text = Keybinds.InfoOf(action).label.ToUpperInvariant() + (slot == 1 ? "  (SECONDARY)" : "");
            _capOverlay.gameObject.SetActive(true);
            _capOverlay.SetAsLastSibling();
            RefreshAll();
        }

        void EndCapture()
        {
            _capturing = false;
            Keybinds.Capturing = false;
            Keybinds.CaptureFrame = Time.frameCount;
            if (_capOverlay != null) _capOverlay.gameObject.SetActive(false);
            RefreshAll();
        }

        /// <summary>For scripts / tests: binds a key exactly as if it had been pressed in the capture box.</summary>
        public void Rebind(GameAction action, int slot, int code)
        {
            BeginCapture(action, slot);
            Apply(code);
        }

        void UpdateCapture()
        {
            if (Time.frameCount <= _capStartFrame) return;   // the click that opened it
            int code = -1;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame) { EndCapture(); return; }
                if (kb.backspaceKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame) code = Keybinds.None;
                else
                    foreach (var k in kb.allKeys)
                        if (k != null && k.wasPressedThisFrame) { code = (int)k.keyCode; break; }
            }
            if (code < 0 && mouse != null)
            {
                if (mouse.leftButton.wasPressedThisFrame) code = Keybinds.MouseLeft;
                else if (mouse.rightButton.wasPressedThisFrame) code = Keybinds.MouseRight;
                else if (mouse.middleButton.wasPressedThisFrame) code = Keybinds.MouseMiddle;
                else if (mouse.forwardButton.wasPressedThisFrame) code = Keybinds.MouseForward;
                else if (mouse.backButton.wasPressedThisFrame) code = Keybinds.MouseBack;
            }
#endif
            if (code >= 0) Apply(code);
        }

        void Apply(int code)
        {
            var info = Keybinds.InfoOf(_capAction);
            if (code != Keybinds.None && Keybinds.IsReserved(code))
            {
                DeviceSounds.Deny();
                SetDescription(Keybinds.CodeName(code) + " can't be changed: Esc pauses and 1-0 pick hotbar slots. Press another key.");
                return;
            }
            var cleared = new List<GameAction>();
            int slot = _capSlot;
            Keybinds.Set(_capAction, slot, code, cleared);
            S.keyBindings = Keybinds.Save();
            GameSettings.NotifyChanged();
            EndCapture();
            DeviceSounds.Click();
            string msg = code == Keybinds.None
                ? info.label + ": " + (slot == 0 ? "primary" : "secondary") + " key cleared."
                : info.label + " is now on " + Keybinds.CodeName(code) + ".";
            foreach (var other in cleared)
                msg += "  " + Keybinds.InfoOf(other).label + " was also on " + Keybinds.CodeName(code) + ", so it moved off it (now: " + Keybinds.Names(other) + ").";
            SetDescription(msg);
        }

        void BuildGameplay()
        {
            Header("AIMING");
            Selector("Aim Mode", "Hold: aim down sights while the right mouse button is held. Toggle: click it to raise the sights, click again to lower them.",
                () => new[] { "Hold", "Toggle" }, () => S.aimToggle ? 1 : 0,
                i => { S.aimToggle = i == 1; GameSettings.NotifyChanged(); });

            Slider("Aim Sensitivity", "Mouse speed while zoomed in through sights or a scope. 1.00 turns the view at the same speed on screen as from the hip; lower is steadier.", 0.2f, 2f, 0.05f,
                () => S.aimSensitivity, v => { S.aimSensitivity = v; GameSettings.NotifyChanged(); }, v => v.ToString("0.00", CultureInfo.InvariantCulture));

            Header("VEHICLES");
            Slider("Rollover Speed", "Above this speed a car can roll over: hold a hard turn and the inside wheels lift, then it goes over (straighten up or brake in time to save it), and a car sliding sideways into a kerb trips. Tall SUVs, pickups and vans tip sooner than sedans and sports cars. Below it cars stay on their wheels however sharply you turn. Slide all the way right and cars never roll. The red band on the speedometer starts here.",
                20f, GameSettings.RolloverNever, 5f,
                () => S.rolloverSpeedMph, v => { S.rolloverSpeedMph = v; GameSettings.NotifyChanged(); },
                v => v >= GameSettings.RolloverNever ? "NEVER" : v.ToString("0", CultureInfo.InvariantCulture) + " MPH");

            Header("WINDOW");
            Toggle("Pause When Tabbed Out", "Opens the pause menu when you switch to another window, so nothing happens while you're away. Off: the game keeps running and stays on screen behind other windows. Co-op games never pause.",
                () => S.pauseWhenUnfocused, v => { S.pauseWhenUnfocused = v; GameSettings.NotifyChanged(); });
        }

        static readonly float[] InterfaceSizes = { 0.8f, 0.9f, 1f, 1.1f, 1.2f, 1.25f };

        void BuildInterface()
        {
            Toggle("Show Minimap", "The round map in the top-right corner.",
                () => S.showMinimap, v => { S.showMinimap = v; GameSettings.NotifyChanged(); });

            Toggle("Show FPS Counter", "Frames per second in the top-right corner of the screen.",
                () => S.showFps, v => { S.showFps = v; GameSettings.NotifyChanged(); });

            Header("READABILITY");
            Selector("HUD Size", "Makes the in-game HUD bigger or smaller: health, hotbar, minimap, level, trackers and waypoints. Menus and windows already fill the screen: use Text Size for them.",
                () => Array.ConvertAll(InterfaceSizes, v => Mathf.RoundToInt(v * 100f) + "%"),
                () => { int best = 0; for (int i = 1; i < InterfaceSizes.Length; i++) if (Mathf.Abs(InterfaceSizes[i] - S.uiScale) < Mathf.Abs(InterfaceSizes[best] - S.uiScale)) best = i; return best; },
                i => { S.uiScale = InterfaceSizes[Mathf.Clamp(i, 0, InterfaceSizes.Length - 1)]; GameSettings.NotifyChanged(); });

            Selector("Text Size", "Bigger text everywhere on screen. Small labels grow the most. Large is a good start if text is hard to read on your screen.",
                () => UIAccess.TextSizeNames, () => S.textSize,
                i => { S.textSize = i; GameSettings.NotifyChanged(); ShowTab(_tab); });

            Toggle("Readable Font", "Swaps the wide techno lettering for plain letters and stops spacing out the letters of labels. Screens opened after the change use it.",
                () => S.readableFont, v => { S.readableFont = v; GameSettings.NotifyChanged(); ShowTab(_tab); });

            Toggle("High Contrast Text", "Puts a dark outline around text so it stands out over bright signs and the sky.",
                () => S.highContrastText, v => { S.highContrastText = v; GameSettings.NotifyChanged(); ShowTab(_tab); });
        }

        // ================================================================== colours (accessibility)

        void BuildColors()
        {
            Header("COLOR BLIND SUPPORT");
            Selector("Color Blind Mode", "Pick the kind of colour blindness you have. This turns on a screen filter that shifts the colours you can't tell apart into ones you can, and switches the HUD to a palette made for it. Protanopia = red-weak, Deuteranopia = green-weak, Tritanopia = blue-weak.",
                () => GameColors.FilterNames, () => S.colorBlindMode,
                i =>
                {
                    S.colorBlindMode = i;
                    GameSettings.SetHudPalette(S, GameColors.Preset(i));   // palette indices 1-3 match the filter types
                    GameSettings.NotifyChanged();
                    RefreshAll();
                    SetDescription(i == 0
                        ? "Screen filter off, HUD colours back to the default palette."
                        : "Screen filter set for " + GameColors.FilterNames[i] + " and the HUD switched to the " + GameColors.FilterNames[i] + " palette. You can still change any colour below.");
                });

            Slider("Filter Strength", "How strongly the screen filter shifts colours (only while a Color Blind Mode is on). The interface isn't filtered: it uses the HUD colours below.", 0f, 100f, 5f,
                () => S.colorFilterStrength, v => { S.colorFilterStrength = v; GameSettings.NotifyChanged(); }, v => v.ToString("0", CultureInfo.InvariantCulture) + "%");

            Header("HUD COLORS");
            var presetNames = new string[GameColors.PaletteNames.Length + 1];
            GameColors.PaletteNames.CopyTo(presetNames, 0);
            presetNames[presetNames.Length - 1] = "Custom";
            Selector("HUD Color Preset", "A ready-made set of interface colours. The colour-blind sets use colour pairs that stay easy to tell apart; High Contrast uses the brightest, most saturated colours.",
                () => presetNames,
                () => { int m = GameColors.MatchPreset(GameSettings.HudPalette(S)); return m < 0 ? presetNames.Length - 1 : m; },
                i =>
                {
                    if (i >= GameColors.PaletteNames.Length) return;   // "Custom" is whatever you've picked by hand
                    GameSettings.SetHudPalette(S, GameColors.Preset(i));
                    GameSettings.NotifyChanged();
                    RefreshAll();
                });

            ColorPreview();
            for (int i = 0; i < GameColors.RoleCount; i++) ColorRow((HudColor)i);

            var row = DeviceUI.Rect(_content, "Reset Colors");
            row.Layout(76f);
            var reset = DeviceUI.Button(row, DeviceUI.Track("RESET HUD COLORS"), ButtonLook.Outline(MenuTheme.Accent, new Color(0.02f, 0.05f, 0.06f)), () =>
            {
                S.hudColors = new List<HudColorEntry>();
                GameSettings.NotifyChanged();
                ShowTab(_tab);
                SetDescription("Every HUD colour is back to its default.");
            }, MenuTheme.Display, 14);
            ((RectTransform)reset.transform).Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, -4f), new Vector2(330f, 46f));
        }

        static Color RoleColor(HudColor role) => GameSettings.HudPalette(S)[(int)role];

        void SetRoleColor(HudColor role, Color c)
        {
            var pal = GameSettings.HudPalette(S);
            c.a = 1f;
            if (GameColors.Same(pal[(int)role], c)) return;
            pal[(int)role] = c;
            GameSettings.SetHudPalette(S, pal);
            GameSettings.NotifyChanged();
            RefreshAll();
        }

        /// <summary>A strip showing every HUD colour the way the game uses it, so pairs can be compared at a glance.</summary>
        void ColorPreview()
        {
            var rt = DeviceUI.Rect(_content, "Color Preview");
            rt.Layout(92f);
            var bg = DeviceUI.Img(rt, new Color(0.01f, 0.015f, 0.025f, 1f), null, "Bg");
            bg.rectTransform.FillParent(22f, 6f, 22f, 6f);
            var strip = DeviceUI.Rect(bg.rectTransform, "Items").FillParent(18f, 8f, 18f, 8f);
            DeviceUI.HStack(strip, 10f, null, TextAnchor.MiddleCenter);

            Image Item(string caption, Sprite icon, float w)
            {
                var cell = DeviceUI.Rect(strip, caption);
                cell.Layout(-1f, w);
                var img = DeviceUI.Img(cell, Color.white, icon, "Swatch");
                img.gameObject.AddComponent<FixedColor>();
                img.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(icon != null ? 30f : w - 16f, icon != null ? 30f : 12f));
                var t = DeviceUI.Text(cell, DeviceUI.Track(caption), MenuTheme.Display, 10, MenuTheme.Dim, TextAnchor.LowerCenter, false, "Caption");
                t.rectTransform.FillParent(0f, 40f, 0f, 2f);
                return img;
            }

            var health = Item("HEALTH", null, 120f);
            var danger = Item("DANGER", null, 100f);
            var warn = Item("WARNING", null, 100f);
            var good = Item("HEALING", null, 100f);
            var enemy = Item("BOUNTY", GameHUD.Minimap.IconSprite(GameHUD.MinimapIcon.Diamond), 80f);
            var ally = Item("ALLY", GameHUD.Minimap.IconSprite(GameHUD.MinimapIcon.Dot), 70f);
            var way = Item("WAYPOINT", GameHUD.Minimap.IconSprite(GameHUD.MinimapIcon.Pin), 90f);
            // A small copy of the in-game crosshair: four ticks around a dot.
            var cross = Item("CROSSHAIR", DeviceUI.Circle, 90f);
            cross.rectTransform.sizeDelta = new Vector2(4f, 4f);
            cross.rectTransform.anchoredPosition = new Vector2(0f, -17f);
            var crossParts = new List<Image> { cross };
            foreach (var (x, y, w, h) in new[] { (0f, -6f, 2f, 8f), (0f, -24f, 2f, 8f), (9f, -18f, 8f, 2f), (-9f, -18f, 8f, 2f) })
            {
                var tick = DeviceUI.Img(cross.rectTransform.parent, Color.white, null, "Tick");
                tick.gameObject.AddComponent<FixedColor>();
                tick.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(w, h));
                crossParts.Add(tick);
            }
            var reticle = Item("RETICLE", DeviceUI.Circle, 80f);
            reticle.rectTransform.sizeDelta = new Vector2(12f, 12f);
            reticle.rectTransform.anchoredPosition = new Vector2(0f, -13f);

            void Refresh()
            {
                var pal = GameSettings.HudPalette(S);
                health.color = pal[(int)HudColor.Health];
                danger.color = pal[(int)HudColor.Danger];
                warn.color = pal[(int)HudColor.Warning];
                good.color = pal[(int)HudColor.Positive];
                enemy.color = pal[(int)HudColor.Enemy];
                ally.color = pal[(int)HudColor.Ally];
                way.color = pal[(int)HudColor.Waypoint];
                foreach (var part in crossParts) part.color = pal[(int)HudColor.Crosshair];
                reticle.color = GameColors.Same(pal[(int)HudColor.Reticle], GameColors.PresetColor(0, HudColor.Reticle))
                    ? new Color(1f, 0.12f, 0.08f) : pal[(int)HudColor.Reticle];
            }
            _refreshers.Add(Refresh);
            Refresh();
        }

        const float SwatchSize = 26f, SwatchGap = 5f;

        /// <summary>
        /// One HUD colour: a row of ready-made swatches (the role's default first) and a box with the current colour;
        /// clicking the box opens hue / saturation / brightness sliders for any colour.
        /// </summary>
        void ColorRow(HudColor role)
        {
            int ri = (int)role;
            var row = Row(GameColors.RoleNames[ri], GameColors.RoleDescriptions[ri] + "  Pick a swatch, or click the colour box on the right to mix any colour.");
            var label = row.Find("Label") as RectTransform;
            if (label != null) label.offsetMax = new Vector2(-580f, 0f);
            var area = ControlArea(row, 560f);

            var swatches = new List<Color> { GameColors.PresetColor(0, role) };
            foreach (var c in GameColors.Swatches) if (!GameColors.Same(c, swatches[0])) swatches.Add(c);
            var rings = new List<Image>();
            for (int k = 0; k < swatches.Count; k++)
            {
                var col = swatches[k];
                bool isDefault = k == 0;
                var sw = DeviceUI.Rect(area, "Swatch");
                sw.anchorMin = sw.anchorMax = new Vector2(0f, 0.5f);
                sw.pivot = new Vector2(0f, 0.5f);
                sw.sizeDelta = new Vector2(SwatchSize, SwatchSize);
                sw.anchoredPosition = new Vector2(k * (SwatchSize + SwatchGap), 0f);
                var fill = DeviceUI.Img(sw, col, DeviceUI.Circle, "Fill");
                fill.gameObject.AddComponent<FixedColor>();
                fill.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(SwatchSize - 6f, SwatchSize - 6f));
                var ring = DeviceUI.Img(sw, Color.white, DeviceUI.Ring, "Ring");
                ring.rectTransform.FillParent(-3f, -3f, -3f, -3f);
                rings.Add(ring);
                if (isDefault)
                {
                    // The default gets a small mark under it.
                    var mark = DeviceUI.Img(sw, MenuTheme.Faint, null, "Default Mark");
                    mark.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(10f, 2f));
                }
                DeviceUI.Clickable(sw, () =>
                {
                    SetRoleColor(role, col);
                    SetDescription(GameColors.RoleNames[ri] + ": #" + GameColors.ToHex(col) + (isDefault ? " (default)." : "."));
                });
            }

            // Current colour box: opens the mixer.
            var box = DeviceUI.Rect(area, "Current");
            box.anchorMin = box.anchorMax = new Vector2(1f, 0.5f);
            box.pivot = new Vector2(1f, 0.5f);
            box.sizeDelta = new Vector2(92f, 40f);
            box.anchoredPosition = Vector2.zero;
            var boxFill = DeviceUI.Img(box, Color.white, DeviceUI.Chamfer, "Fill");
            boxFill.gameObject.AddComponent<FixedColor>();
            boxFill.rectTransform.FillParent(3f, 3f, 3f, 3f);
            var boxFrame = DeviceUI.Img(box, MenuTheme.Accent.Alpha(0.5f), DeviceUI.ChamferBorder, "Frame");
            boxFrame.rectTransform.FillParent();
            var boxText = DeviceUI.Text(box, "", MenuTheme.Display, 11, Color.black, TextAnchor.MiddleCenter, false, "Hex");
            boxText.rectTransform.FillParent();

            RectTransform mixer = null;
            DeviceUI.Clickable(box, () =>
            {
                if (mixer != null) { Destroy(mixer.gameObject); mixer = null; return; }
                mixer = ColorMixer(role, row.GetSiblingIndex() + 1);
            });

            void Refresh()
            {
                var cur = RoleColor(role);
                for (int k = 0; k < rings.Count; k++) rings[k].enabled = GameColors.Same(cur, swatches[k]);
                boxFill.color = cur;
                boxText.text = "#" + GameColors.ToHex(cur);
                boxText.color = cur.grayscale > 0.45f ? new Color(0.02f, 0.03f, 0.05f) : Color.white;
            }
            _refreshers.Add(Refresh);
            Refresh();
        }

        /// <summary>Hue / saturation / brightness sliders for one role, inserted under its row.</summary>
        RectTransform ColorMixer(HudColor role, int siblingIndex)
        {
            var rt = DeviceUI.Rect(_content, "Mixer " + role);
            rt.Layout(150f);
            rt.SetSiblingIndex(siblingIndex);
            var bg = DeviceUI.Img(rt, MenuTheme.Accent.Alpha(0.04f), null, "Bg");
            bg.rectTransform.FillParent(22f, 0f, 22f, 0f);

            Color.RGBToHSV(RoleColor(role), out float h, out float sat, out float val);
            var hueTex = GradientTexture(x => Color.HSVToRGB(x, 1f, 1f));
            var satTex = GradientTexture(x => Color.white);
            var valTex = GradientTexture(x => Color.white);
            bool silent = false;

            void Repaint()
            {
                Fill(satTex, x => Color.HSVToRGB(h, x, Mathf.Max(val, 0.25f)));
                Fill(valTex, x => Color.HSVToRGB(h, sat, x));
            }

            void Changed()
            {
                if (silent) return;
                Repaint();
                SetRoleColor(role, Color.HSVToRGB(h, sat, val));
            }

            var hs = MiniSlider(rt, "HUE", 16f, hueTex, () => h, v => { h = v; Changed(); });
            var ss = MiniSlider(rt, "SATURATION", 58f, satTex, () => sat, v => { sat = v; Changed(); });
            var vs = MiniSlider(rt, "BRIGHTNESS", 100f, valTex, () => val, v => { val = v; Changed(); });
            Repaint();

            // Keep the sliders on the colour when it changes some other way (swatch, preset).
            void Refresh()
            {
                if (rt == null) return;
                var cur = RoleColor(role);
                if (GameColors.Same(cur, Color.HSVToRGB(h, sat, val))) return;
                Color.RGBToHSV(cur, out h, out sat, out val);
                silent = true;
                hs(); ss(); vs();
                silent = false;
                Repaint();
            }
            _refreshers.Add(Refresh);
            return rt;
        }

        /// <summary>A slim slider over a gradient. Returns its refresher.</summary>
        Action MiniSlider(RectTransform parent, string caption, float top, Texture2D gradient, Func<float> get, Action<float> set)
        {
            var cap = DeviceUI.Text(parent, DeviceUI.Track(caption), MenuTheme.Display, 11, MenuTheme.Dim, TextAnchor.MiddleLeft, false, caption);
            cap.rectTransform.anchorMin = new Vector2(0f, 1f);
            cap.rectTransform.anchorMax = new Vector2(0f, 1f);
            cap.rectTransform.pivot = new Vector2(0f, 1f);
            cap.rectTransform.sizeDelta = new Vector2(200f, 30f);
            cap.rectTransform.anchoredPosition = new Vector2(48f, -top);

            var sRt = DeviceUI.Rect(parent, caption + " Slider");
            sRt.anchorMin = new Vector2(0f, 1f);
            sRt.anchorMax = new Vector2(1f, 1f);
            sRt.pivot = new Vector2(0.5f, 1f);
            sRt.offsetMin = new Vector2(260f, -top - 30f);
            sRt.offsetMax = new Vector2(-48f, -top);
            sRt.gameObject.SetActive(false);
            var hit = sRt.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            var track = DeviceUI.Rect(sRt, "Track");
            track.anchorMin = new Vector2(0f, 0.5f);
            track.anchorMax = new Vector2(1f, 0.5f);
            track.sizeDelta = new Vector2(0f, 14f);
            var raw = track.gameObject.AddComponent<RawImage>();
            raw.texture = gradient;
            raw.raycastTarget = false;
            var handleArea = DeviceUI.Rect(sRt, "Handle Area").FillParent();
            var handle = DeviceUI.Img(handleArea, Color.white, null, "Handle");
            handle.rectTransform.anchorMin = new Vector2(0f, 0f);
            handle.rectTransform.anchorMax = new Vector2(0f, 1f);
            handle.rectTransform.sizeDelta = new Vector2(6f, 0f);
            var outline = handle.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(1.5f, 1.5f);

            var slider = sRt.gameObject.AddComponent<UnityEngine.UI.Slider>();
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.minValue = 0f;
            slider.maxValue = 1f;
            sRt.gameObject.SetActive(true);
            bool quiet = false;
            slider.onValueChanged.AddListener(v => { if (!quiet) set(v); });
            void Refresh() { quiet = true; slider.value = get(); quiet = false; }
            Refresh();
            return Refresh;
        }

        readonly List<Texture2D> _gradients = new List<Texture2D>();

        Texture2D GradientTexture(Func<float, Color> f)
        {
            var t = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            Fill(t, f);
            _gradients.Add(t);
            return t;
        }

        void ReleaseGradients()
        {
            foreach (var t in _gradients) if (t != null) Destroy(t);
            _gradients.Clear();
        }

        static void Fill(Texture2D t, Func<float, Color> f)
        {
            var px = new Color[t.width];
            for (int i = 0; i < px.Length; i++) px[i] = f(i / (px.Length - 1f));
            t.SetPixels(px);
            t.Apply(false);
        }

        // ================================================================== rows

        RectTransform Row(string label, string description, float height = 64f)
        {
            var row = DeviceUI.Rect(_content, "Row " + label);
            row.Layout(height);
            var bg = DeviceUI.Img(row, MenuTheme.RowBg, null, "Bg", raycast: true);
            bg.rectTransform.FillParent();
            var hover = row.gameObject.AddComponent<UIHover>();
            hover.target = bg;
            hover.normal = MenuTheme.RowBg;
            hover.hover = MenuTheme.Accent.Alpha(0.07f);
            row.gameObject.AddComponent<PointerEnterCallback>().onEnter = () => SetDescription(description);

            var t = DeviceUI.Text(row, label, MenuTheme.BodyBold, 25, MenuTheme.Text, TextAnchor.MiddleLeft, false, "Label");
            t.rectTransform.FillParent(22f, 0f, 480f, 0f);
            return row;
        }

        static RectTransform ControlArea(RectTransform row, float width = 440f)
        {
            var area = DeviceUI.Rect(row, "Control");
            area.anchorMin = new Vector2(1f, 0f);
            area.anchorMax = new Vector2(1f, 1f);
            area.pivot = new Vector2(1f, 0.5f);
            area.sizeDelta = new Vector2(width, 0f);
            area.anchoredPosition = new Vector2(-22f, 0f);
            return area;
        }

        void Header(string text)
        {
            var rt = DeviceUI.Rect(_content, "Header " + text);
            rt.Layout(58f);
            var t = DeviceUI.Text(rt, DeviceUI.Track(text), MenuTheme.Display, 14, MenuTheme.Accent, TextAnchor.LowerLeft);
            t.rectTransform.FillParent(22f, 0f, 22f, 10f);
        }

        void Binding(string action, string keys)
        {
            var rt = DeviceUI.Rect(_content, "Binding " + action);
            rt.Layout(40f);
            var a = DeviceUI.Text(rt, action, MenuTheme.Body, 21, MenuTheme.Dim, TextAnchor.MiddleLeft);
            a.rectTransform.FillParent(22f, 0f, 480f, 0f);
            var k = DeviceUI.Text(rt, keys, MenuTheme.BodyBold, 21, MenuTheme.Text, TextAnchor.MiddleRight);
            k.rectTransform.FillParent(480f, 0f, 22f, 0f);
        }

        /// <summary>Choice row: &lt; value &gt; with a position indicator. Clicking the value also steps forward.</summary>
        void Selector(string label, string description, Func<string[]> options, Func<int> get, Action<int> set)
        {
            var row = Row(label, description);
            var area = ControlArea(row);
            var opts = options();
            int count = Mathf.Max(1, opts.Length);

            // Separate hit area: a Text can't share its GameObject with the Image a click target needs.
            var valueHit = DeviceUI.Rect(area, "Value Hit").FillParent(52f, 0f, 52f, 0f);
            var value = DeviceUI.Text(area, "", MenuTheme.BodyBold, 24, MenuTheme.Text, TextAnchor.MiddleCenter, false, "Value");
            value.rectTransform.FillParent(56f, 0f, 56f, 8f);

            var dots = DeviceUI.Rect(area, "Position");
            dots.anchorMin = new Vector2(0f, 0f);
            dots.anchorMax = new Vector2(1f, 0f);
            dots.pivot = new Vector2(0.5f, 0f);
            dots.offsetMin = new Vector2(70f, 10f);
            dots.offsetMax = new Vector2(-70f, 13f);
            DeviceUI.HStack(dots, 4f);
            var segs = new List<Image>();
            if (count <= 12)
                for (int i = 0; i < count; i++)
                {
                    var seg = DeviceUI.Img(dots, MenuTheme.Track, null, "Seg");
                    seg.Layout(-1f, -1f, 1f);
                    segs.Add(seg);
                }

            void Refresh()
            {
                int i = Mathf.Clamp(get(), 0, count - 1);
                value.text = opts.Length > 0 ? opts[i] : "-";
                for (int k = 0; k < segs.Count; k++) segs[k].color = k == i ? MenuTheme.Accent : MenuTheme.Track;
            }

            void Step(int dir)
            {
                if (opts.Length == 0) return;
                int i = ((Mathf.Clamp(get(), 0, count - 1) + dir) % count + count) % count;
                set(i);
                Refresh();
            }

            Arrow(area, true, () => Step(-1));
            Arrow(area, false, () => Step(1));
            DeviceUI.Clickable(valueHit, () => Step(1));
            _refreshers.Add(Refresh);
            Refresh();
        }

        static void Arrow(RectTransform area, bool left, Action onClick)
        {
            var rt = DeviceUI.Rect(area, left ? "Prev" : "Next");
            rt.anchorMin = rt.anchorMax = new Vector2(left ? 0f : 1f, 0.5f);
            rt.pivot = new Vector2(left ? 0f : 1f, 0.5f);
            rt.sizeDelta = new Vector2(44f, 44f);
            rt.anchoredPosition = Vector2.zero;
            var frame = DeviceUI.Img(rt, MenuTheme.Accent.Alpha(0.35f), DeviceUI.Border, "Frame");
            frame.rectTransform.FillParent();
            var icon = DeviceUI.Img(rt, MenuTheme.Accent, MenuTheme.Chevron, "Icon");
            icon.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));
            if (left) icon.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            var bg = DeviceUI.Img(rt, MenuTheme.Accent.Alpha(0f), null, "Hover");
            bg.rectTransform.FillParent();
            bg.transform.SetAsFirstSibling();
            DeviceUI.Clickable(rt, onClick, bg, MenuTheme.Accent.Alpha(0f), MenuTheme.Accent.Alpha(0.16f));
        }

        /// <summary>Slider row with the value shown on the right.</summary>
        void Slider(string label, string description, float min, float max, float step, Func<float> get, Action<float> set, Func<float, string> format)
        {
            var row = Row(label, description);
            var area = ControlArea(row);

            var value = DeviceUI.Text(area, "", MenuTheme.BodyBold, 24, MenuTheme.Text, TextAnchor.MiddleRight, false, "Value");
            value.rectTransform.anchorMin = new Vector2(1f, 0f);
            value.rectTransform.anchorMax = new Vector2(1f, 1f);
            value.rectTransform.pivot = new Vector2(1f, 0.5f);
            value.rectTransform.sizeDelta = new Vector2(80f, 0f);
            value.rectTransform.anchoredPosition = Vector2.zero;

            var sRt = DeviceUI.Rect(area, "Slider");
            sRt.anchorMin = new Vector2(0f, 0.5f);
            sRt.anchorMax = new Vector2(1f, 0.5f);
            sRt.pivot = new Vector2(0.5f, 0.5f);
            sRt.offsetMin = new Vector2(12f, -16f);
            sRt.offsetMax = new Vector2(-104f, 16f);
            sRt.gameObject.SetActive(false);

            var hit = sRt.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            var track = DeviceUI.Img(sRt, MenuTheme.Track, MenuTheme.Pill, "Track");
            track.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            track.rectTransform.sizeDelta = new Vector2(0f, 6f);
            track.pixelsPerUnitMultiplier = 5f;

            var fillArea = DeviceUI.Rect(sRt, "Fill Area");
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.sizeDelta = new Vector2(0f, 6f);
            var fill = DeviceUI.Img(fillArea, MenuTheme.Accent, MenuTheme.Pill, "Fill");
            fill.pixelsPerUnitMultiplier = 5f;
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(0f, 1f);
            fill.rectTransform.sizeDelta = Vector2.zero;

            var handleArea = DeviceUI.Rect(sRt, "Handle Area").FillParent();
            var handle = DeviceUI.Img(handleArea, Color.white, DeviceUI.Circle, "Handle");
            handle.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            handle.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            handle.rectTransform.sizeDelta = new Vector2(22f, 22f);
            var ring = DeviceUI.Img(handle.transform, MenuTheme.Accent, DeviceUI.Ring, "Ring");
            ring.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 34f));

            var slider = sRt.gameObject.AddComponent<UnityEngine.UI.Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.transition = Selectable.Transition.ColorTint;
            slider.colors = DeviceUI.Tints(Color.white, Color.Lerp(Color.white, MenuTheme.Accent, 0.4f), MenuTheme.Accent);
            int steps = Mathf.Max(1, Mathf.RoundToInt((max - min) / step));
            slider.wholeNumbers = true;          // slide in steps; value = min + index * step
            slider.minValue = 0;
            slider.maxValue = steps;
            sRt.gameObject.SetActive(true);

            bool silent = false;
            void Refresh()
            {
                float v = get();
                silent = true;
                slider.value = Mathf.Round((v - min) / step);
                silent = false;
                value.text = format(v);
            }
            slider.onValueChanged.AddListener(i =>
            {
                if (silent) return;
                float v = Mathf.Clamp(min + i * step, min, max);
                set(v);
                value.text = format(v);
            });
            _refreshers.Add(Refresh);
            Refresh();
        }

        /// <summary>On/off switch row.</summary>
        void Toggle(string label, string description, Func<bool> get, Action<bool> set)
        {
            var row = Row(label, description);
            var area = ControlArea(row);

            var sw = DeviceUI.Rect(area, "Switch");
            sw.anchorMin = sw.anchorMax = new Vector2(1f, 0.5f);
            sw.pivot = new Vector2(1f, 0.5f);
            sw.sizeDelta = new Vector2(68f, 32f);
            sw.anchoredPosition = Vector2.zero;
            var pill = DeviceUI.Img(sw, MenuTheme.Track, MenuTheme.Pill, "Pill");
            pill.rectTransform.FillParent();
            var knob = DeviceUI.Img(sw, Color.white, DeviceUI.Circle, "Knob");
            knob.rectTransform.anchorMin = knob.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            knob.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            knob.rectTransform.sizeDelta = new Vector2(24f, 24f);

            var state = DeviceUI.Text(area, "", MenuTheme.Display, 15, MenuTheme.Dim, TextAnchor.MiddleRight, false, "State");
            state.rectTransform.anchorMin = new Vector2(1f, 0f);
            state.rectTransform.anchorMax = new Vector2(1f, 1f);
            state.rectTransform.pivot = new Vector2(1f, 0.5f);
            state.rectTransform.sizeDelta = new Vector2(80f, 0f);
            state.rectTransform.anchoredPosition = new Vector2(-84f, 0f);

            void Refresh()
            {
                bool on = get();
                pill.color = on ? MenuTheme.Accent : MenuTheme.Track;
                knob.color = on ? new Color(0.02f, 0.05f, 0.06f) : MenuTheme.Dim;
                knob.rectTransform.anchoredPosition = new Vector2(on ? 52f : 16f, 0f);
                state.text = DeviceUI.Track(on ? "ON" : "OFF");
                state.color = on ? MenuTheme.Accent : MenuTheme.Faint;
            }

            // The whole control area is clickable, not just the small switch.
            DeviceUI.Clickable(area, () => { set(!get()); Refresh(); });
            _refreshers.Add(Refresh);
            Refresh();
        }
    }
}
