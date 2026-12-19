using System;
using System.Collections.Generic;
using CyberpunkCity;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace Devices
{
    /// <summary>
    /// The laptop / armband "operating system": a device frame with a status bar, a home screen of app icons (every
    /// <see cref="DeviceApp"/> in the project) and the running app. The laptop is a full-screen laptop; the armband
    /// projects the same OS as a see-through hologram above the hunter's raised wrist (DeviceScreen.Holo.cs). While it
    /// is open the mouse cursor is free and the keyboard belongs to the device (the player can't move). Esc goes back,
    /// then home, then closes.
    ///
    /// Open it from anywhere: <c>Armband.Open()</c>, <c>DeviceScreen.Open(DeviceKind.Armband, "Police")</c> or
    /// <c>DeviceScreen.Open(DeviceKind.Laptop, "Bank")</c>.
    /// </summary>
    public partial class DeviceScreen : MonoBehaviour
    {
        public static DeviceScreen Current { get; private set; }
        public static bool IsOpen => Current != null;
        public static event Action<DeviceScreen> Opened;
        public static event Action<DeviceScreen> Closed;

        public DeviceKind Kind { get; private set; }
        public DeviceApp ActiveApp { get; private set; }
        public IReadOnlyList<DeviceApp> Apps => _apps;
        /// <summary>The armband hologram (as opposed to the laptop).</summary>
        public bool IsHologram => Kind == DeviceKind.Armband;
        /// <summary>Put away (playing its closing animation): it no longer takes input.</summary>
        public bool IsClosing => _closing;

        /// <summary>Size of the area apps draw in (canvas units, the canvas is 1920x1080).</summary>
        public Vector2 AppAreaSize => _appHost != null ? _appHost.rect.size : Vector2.zero;

        static readonly Color Bezel = DeviceUI.Hex("#0c0f14"), BezelEdge = DeviceUI.Hex("#2b3644"), StatusBg = DeviceUI.Hex("#03060a");
        static readonly Color ShellText = DeviceUI.Hex("#c2dcec"), ShellDim = DeviceUI.Hex("#5a7385"), ShellAccent = DeviceUI.Hex("#5fd4ff");

        Canvas _canvas;
        CanvasGroup _group;
        RectTransform _device, _screen, _home, _appHost, _toastRoot;
        Text _clock, _appTitle, _user, _homeClock, _homeDate, _homeWelcome;
        GameObject _homeButton;
        List<DeviceApp> _apps = new List<DeviceApp>();
        readonly List<(DeviceApp app, GameObject badge, Text count)> _badges = new List<(DeviceApp, GameObject, Text)>();
        float _nextBadge;
        readonly List<(RectTransform rt, CanvasGroup g, float born)> _toasts = new List<(RectTransform, CanvasGroup, float)>();
        float _openT;
        bool _closing, _hadPlayer;
        int _lastMinute = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Current = null;
            Opened = null;
            Closed = null;
        }

        // ================================================================== open / close

        /// <summary>Opens the laptop or the armband (or switches the open device to <paramref name="app"/>).</summary>
        /// <summary>
        /// The apps the apartment laptop runs. It's the terminal HSC issued for bounty work, locked to HSC's own app
        /// (everything else lives on the armband). With a single app it opens straight into it and closes instead
        /// of showing a home screen. Clear the set to give the laptop every app again.
        /// </summary>
        public static readonly HashSet<string> LaptopApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "HSC" };

        /// <summary>The laptop is a single-app HSC terminal (no home screen).</summary>
        public bool Dedicated => Kind == DeviceKind.Laptop && LaptopApps.Count > 0 && _apps.Count == 1;

        public static DeviceScreen Open(DeviceKind kind, string app = null, string argument = null)
        {
            if (kind != DeviceKind.Laptop && kind != DeviceKind.Armband) kind = DeviceKind.Laptop;
            if (Current != null)
            {
                if (Current.Kind == kind)
                {
                    if (!string.IsNullOrEmpty(app)) Current.Launch(app, argument);
                    return Current;
                }
                Current.Close();
            }
            var go = new GameObject(kind + " Screen", typeof(RectTransform));
            var ds = go.AddComponent<DeviceScreen>();
            ds.Kind = kind;
            Current = ds;
            ds._hadPlayer = CityPlayerController.Active != null;
            ds.Build();
            ds.CaptureInput(true);
            Opened?.Invoke(ds);
            if (!string.IsNullOrEmpty(app) && ds.Launch(app, argument)) return ds;
            if (ds.Dedicated) ds.Launch(ds._apps[0], argument);
            return ds;
        }

        public static void CloseCurrent()
        {
            if (Current != null) Current.Close();
        }

        public void Close()
        {
            if (_closing) return;
            _closing = true;
            CloseApp();
            CaptureInput(false);
            if (Current == this) Current = null;
            NetAccounts.SessionChanged -= RefreshShell;
            NetAccounts.DataChanged -= RefreshShell;
            Closed?.Invoke(this);
            // The hologram folds back into the armband; the laptop just goes.
            if (IsHologram && isActiveAndEnabled) StartHoloClose();
            else Destroy(gameObject);
        }

        void OnDestroy()
        {
            NetAccounts.SessionChanged -= RefreshShell;
            NetAccounts.DataChanged -= RefreshShell;
            if (_closing) return;
            _closing = true;
            CloseApp();
            CaptureInput(false);
            if (Current == this) Current = null;
        }

        void CaptureInput(bool on)
        {
            if (on)
            {
                var hud = GameHUD.PlayerHUD.Active;
                if (hud != null && hud.InventoryOpen) hud.SetInventoryOpen(false, relockCursor: false);
                CityPlayerController.UIWantsCursor = true;
                CityPlayerController.UIWantsKeyboard = true;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                CityPlayerController.UIWantsCursor = false;
                CityPlayerController.UIWantsKeyboard = false;
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                if (CityPlayerController.Active != null)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
        }

        // ================================================================== apps

        /// <summary>Opens an app on this device (closing the current one).</summary>
        public void Launch(DeviceApp app, string argument = null)
        {
            if (app == null) return;
            CloseApp();
            ActiveApp = app;
            app.Device = this;
            app.LaunchArgument = argument;
            var root = DeviceUI.Rect(_appHost, "App: " + app.Name).FillParent();
            var bg = root.gameObject.AddComponent<Image>();
            var bgColor = app.BackgroundColor;
            if (IsHologram) bgColor.a *= HoloAppOpacity;   // the world shows faintly through the hologram
            bg.color = bgColor;
            bg.raycastTarget = true;
            app.Root = root;
            _home.gameObject.SetActive(false);
            _appTitle.text = DeviceUI.Track(app.Name.ToUpperInvariant());
            _homeButton.SetActive(!Dedicated);
            try { app.OnOpen(); }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>Opens an app by its name (case-insensitive) or class name. Returns false if it isn't installed.</summary>
        public bool Launch(string appName, string argument = null)
        {
            foreach (var a in _apps)
                if (string.Equals(a.Name, appName, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a.GetType().Name, appName, StringComparison.OrdinalIgnoreCase))
                {
                    Launch(a, argument);
                    return true;
                }
            Debug.LogWarning($"[Devices] No app called \"{appName}\" on the {Kind}.");
            return false;
        }

        public void Launch<T>(string argument = null) where T : DeviceApp, new()
        {
            foreach (var a in _apps)
                if (a is T) { Launch(a, argument); return; }
            Launch(new T(), argument);
        }

        /// <summary>Closes the running app and shows the home screen.</summary>
        public void GoHome()
        {
            // The HSC terminal has no home screen: backing out of its app shuts the laptop.
            if (Dedicated) { Close(); return; }
            CloseApp();
            RefreshShell();
        }

        void CloseApp()
        {
            if (ActiveApp != null)
            {
                try { ActiveApp.OnClose(); }
                catch (Exception e) { Debug.LogException(e); }
                if (ActiveApp.Root != null) Destroy(ActiveApp.Root.gameObject);
                ActiveApp.Root = null;
                ActiveApp = null;
            }
            if (_home != null) _home.gameObject.SetActive(true);
            if (_appTitle != null) _appTitle.text = DeviceUI.Track("HOME");
            if (_homeButton != null) _homeButton.SetActive(false);
        }

        /// <summary>Esc: the app's own back first, then home, then close the device.</summary>
        public void Back()
        {
            if (ActiveApp != null)
            {
                bool handled = false;
                try { handled = ActiveApp.OnBack(); }
                catch (Exception e) { Debug.LogException(e); }
                if (!handled) GoHome();
            }
            else Close();
        }

        /// <summary>Small notification at the bottom of the screen.</summary>
        public void Toast(string message, Color? color = null)
        {
            if (_toastRoot == null) return;
            var c = color ?? ShellAccent;
            var rt = DeviceUI.Rect(_toastRoot, "Toast");
            rt.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(760f, 44f));
            var g = rt.gameObject.AddComponent<CanvasGroup>();
            g.blocksRaycasts = false;
            var bg = DeviceUI.Panel(rt, DeviceUI.Hex("#081018"), c, "Bg");
            bg.rectTransform.FillParent();
            var t = DeviceUI.Text(rt, message, DeviceFonts.BodyBold, 19, Color.Lerp(c, Color.white, 0.4f), TextAnchor.MiddleCenter);
            t.rectTransform.FillParent(14f, 0f, 14f, 0f);
            _toasts.Insert(0, (rt, g, Time.unscaledTime));
            while (_toasts.Count > 4)
            {
                Destroy(_toasts[_toasts.Count - 1].rt.gameObject);
                _toasts.RemoveAt(_toasts.Count - 1);
            }
        }

        // ================================================================== per frame

        void Update()
        {
            if (_closing) { if (IsHologram) HoloCloseTick(); return; }
            // The player died or left the world (cinematic): put the device away.
            if (_hadPlayer && CityPlayerController.Active == null) { Close(); return; }

            CityPlayerController.UIWantsCursor = true;
            CityPlayerController.UIWantsKeyboard = true;
            if (Cursor.lockState != CursorLockMode.None) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { Back(); if (_closing) return; }
#endif
            float dt = Time.unscaledDeltaTime;
            if (IsHologram) HoloTick(dt);
            else
            {
                _openT = Mathf.MoveTowards(_openT, 1f, dt * 7f);
                float e = 1f - Mathf.Pow(1f - _openT, 3f);
                _group.alpha = e;
                _device.localScale = Vector3.one * Mathf.Lerp(0.965f, 1f, e);
            }

            var now = DateTime.Now;
            if (now.Minute != _lastMinute)
            {
                _lastMinute = now.Minute;
                _clock.text = now.ToString("HH:mm");
                _homeClock.text = now.ToString("HH:mm");
                _homeDate.text = DeviceUI.Track(now.ToString("dddd  dd MMMM").ToUpperInvariant());
            }

            if (ActiveApp != null)
            {
                try { ActiveApp.OnUpdate(); }
                catch (Exception ex) { Debug.LogException(ex); }
            }
            else if (Time.unscaledTime >= _nextBadge) RefreshBadges();
            UpdateToasts();
        }

        void UpdateToasts()
        {
            float now = Time.unscaledTime;
            for (int i = _toasts.Count - 1; i >= 0; i--)
            {
                var (rt, g, born) = _toasts[i];
                float age = now - born;
                if (age > 3.2f) { Destroy(rt.gameObject); _toasts.RemoveAt(i); continue; }
                rt.anchoredPosition = Vector2.Lerp(rt.anchoredPosition, new Vector2(0f, i * 52f), Time.unscaledDeltaTime * 14f);
                g.alpha = Mathf.Clamp01((3.2f - age) / 0.5f) * Mathf.Clamp01(age / 0.1f);
            }
        }

        // ================================================================== building

        static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            es.AddComponent<InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }

        void Build()
        {
            EnsureEventSystem();
            gameObject.layer = 5;
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 300;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            var root = (RectTransform)transform;

            if (IsHologram) BuildHoloFrame(root);
            else BuildLaptopFrame(root);

            BuildStatusBar();
            var content = DeviceUI.Rect(_screen, "Content").FillParent(0f, 34f, 0f, 0f);
            _home = DeviceUI.Rect(content, "Home").FillParent();
            _appHost = DeviceUI.Rect(content, "App Host").FillParent();
            _toastRoot = DeviceUI.Rect(_screen, "Toasts").Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(800f, 240f));

            _apps = DeviceAppRegistry.CreateApps(Kind);
            if (Kind == DeviceKind.Laptop && LaptopApps.Count > 0) _apps.RemoveAll(a => !LaptopApps.Contains(a.Name));
            BuildHome(content);
            if (IsHologram) BuildHoloOverlay();
            NetAccounts.SessionChanged += RefreshShell;
            NetAccounts.DataChanged += RefreshShell;
            RefreshShell();
            Canvas.ForceUpdateCanvases();
        }

        void BuildLaptopFrame(RectTransform root)
        {
            DeviceUI.Img(root, new Color(0.004f, 0.006f, 0.01f, 0.975f), null, "Dim", true).rectTransform.FillParent();
            var halo = DeviceUI.Img(root, ShellAccent.Alpha(0.07f), DeviceUI.Glow, "Halo");
            halo.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(2300f, 1500f));

            var size = new Vector2(1784f, 994f);
            var center = new Vector2(0f, 24f);
            _device = DeviceUI.Rect(root, "Laptop").Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), center, size);

            var bezel = DeviceUI.Img(_device, Bezel, DeviceUI.Round, "Bezel");
            bezel.rectTransform.FillParent();
            var edge = DeviceUI.Img(_device, BezelEdge, DeviceUI.RoundBorder, "Edge");
            edge.rectTransform.FillParent();

            // Camera dot
            var cam = DeviceUI.Img(_device, DeviceUI.Hex("#1a2330"), DeviceUI.Circle, "Camera");
            cam.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -15f), new Vector2(8f, 8f));

            _screen = DeviceUI.Rect(_device, "Screen");
            _screen.FillParent(24f, 30f, 24f, 24f);
            DeviceUI.Img(_screen, Color.black, null, "Black").rectTransform.FillParent();
            _screen.gameObject.AddComponent<RectMask2D>();

            var deck = DeviceUI.Img(root, DeviceUI.Hex("#161b22"), DeviceUI.Round, "Keyboard Deck");
            deck.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, center.y - size.y * 0.5f + 2f), new Vector2(1890f, 30f));
            deck.pixelsPerUnitMultiplier = 2f;
            var lip = DeviceUI.Img(deck.transform, DeviceUI.Hex("#0a0d12"), DeviceUI.Round, "Lip");
            lip.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(300f, 10f));
            lip.pixelsPerUnitMultiplier = 3f;

            var hint = DeviceUI.Text(root, DeviceUI.Track("ESC  BACK / CLOSE"), DeviceFonts.Display, 11, ShellDim, TextAnchor.LowerCenter);
            hint.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(800f, 20f));
        }

        void BuildStatusBar()
        {
            var bar = DeviceUI.Img(_screen, IsHologram ? HoloStatusBg : StatusBg, null, "Status Bar");
            bar.rectTransform.TopStrip(0f, 34f);
            var line = DeviceUI.Img(bar.transform, ShellAccent.Alpha(0.35f), DeviceUI.GradientH, "Line");
            line.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1400f, 1f));

            var os = DeviceUI.Text(bar.transform, DeviceUI.Track("NEXUS//OS") + "   <color=#" + ColorUtility.ToHtmlStringRGB(ShellDim) + ">" +
                                   DeviceUI.Track(Kind == DeviceKind.Laptop ? (LaptopApps.Count > 0 ? "HSC BOUNTY TERMINAL // ISSUED HARDWARE" : "LAPTOP") : "HOLO ARMBAND") + "</color>",
                                   DeviceFonts.Display, 11, ShellAccent, TextAnchor.MiddleLeft);
            os.rectTransform.FillParent(16f, 0f, 0f, 0f);

            _appTitle = DeviceUI.Text(bar.transform, DeviceUI.Track("HOME"), DeviceFonts.Display, 12, ShellText, TextAnchor.MiddleCenter);
            _appTitle.rectTransform.FillParent();

            var close = DeviceUI.Button(bar.transform, "X", ButtonLook.Solid(DeviceUI.Hex("#3a0c14"), DeviceUI.Hex("#ff8a95")), Close, DeviceFonts.Display, 13, "Close");
            ((RectTransform)close.transform).Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(46f, 34f));

            _clock = DeviceUI.Text(bar.transform, "00:00", DeviceFonts.Display, 13, ShellText, TextAnchor.MiddleRight);
            _clock.rectTransform.Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-60f, 0f), new Vector2(80f, 34f));

            _user = DeviceUI.Text(bar.transform, "", DeviceFonts.BodyBold, 16, ShellDim, TextAnchor.MiddleRight);
            _user.rectTransform.Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-160f, 0f), new Vector2(520f, 34f));

            var home = DeviceUI.Button(bar.transform, DeviceUI.Track("HOME"), ButtonLook.Outline(ShellAccent, StatusBg), GoHome, DeviceFonts.Display, 10, "Home");
            var hrt = (RectTransform)home.transform;
            hrt.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(330f, 0f), new Vector2(110f, 24f));
            _homeButton = home.gameObject;
            _homeButton.SetActive(false);
        }

        void BuildHome(RectTransform content)
        {
            if (IsHologram) BuildHoloWallpaper(_home);
            else BuildLaptopWallpaper(_home);

            _homeClock = DeviceUI.Text(_home, "00:00", DeviceFonts.Heavy, 72, ShellText, TextAnchor.UpperLeft);
            _homeClock.rectTransform.FillParent(60f, 40f, 0f, 0f);
            DeviceUI.AddGlow(_homeClock, ShellAccent, 0.6f);
            _homeDate = DeviceUI.Text(_home, "", DeviceFonts.Display, 13, ShellAccent, TextAnchor.UpperLeft);
            _homeDate.rectTransform.FillParent(64f, 132f, 0f, 0f);
            _homeWelcome = DeviceUI.Text(_home, "", DeviceFonts.Body, 22, ShellText, TextAnchor.UpperLeft);
            _homeWelcome.rectTransform.FillParent(64f, 162f, 0f, 0f);

            BuildAppGrid();

            var foot = DeviceUI.Text(_home, DeviceUI.Track("NEXUS OS 4.2  //  SECURE CITY NETWORK  //  " + _apps.Count + " APPS"), DeviceFonts.Display, 10, ShellDim, TextAnchor.LowerLeft);
            foot.rectTransform.FillParent(64f, 0f, 0f, 22f);
        }

        void BuildLaptopWallpaper(RectTransform home)
        {
            DeviceUI.Img(home, DeviceUI.Hex("#050a10"), null, "Wallpaper").rectTransform.FillParent();
            var wash = DeviceUI.Img(home, ShellAccent.Alpha(0.05f), DeviceUI.GradientV, "Wash");
            wash.rectTransform.FillParent();
            // Faint grid
            for (int i = 1; i < 16; i++)
            {
                var v = DeviceUI.Img(home, ShellAccent.Alpha(0.025f), null, "Grid");
                v.rectTransform.anchorMin = new Vector2(i / 16f, 0f);
                v.rectTransform.anchorMax = new Vector2(i / 16f, 1f);
                v.rectTransform.sizeDelta = new Vector2(1f, 0f);
            }
            for (int i = 1; i < 9; i++)
            {
                var h = DeviceUI.Img(home, ShellAccent.Alpha(0.025f), null, "Grid");
                h.rectTransform.anchorMin = new Vector2(0f, i / 9f);
                h.rectTransform.anchorMax = new Vector2(1f, i / 9f);
                h.rectTransform.sizeDelta = new Vector2(0f, 1f);
            }
            var mark = DeviceUI.Text(home, "NEXUS", DeviceFonts.Heavy, 200, ShellAccent.Alpha(0.035f), TextAnchor.LowerRight);
            mark.rectTransform.FillParent(0f, 0f, 30f, 10f);
        }

        /// <summary>
        /// The app icons: a grid that fills the width and scrolls when there are more apps than fit (so any number of
        /// apps can be installed). Each icon has its name, the app's <see cref="DeviceApp.Description"/> (armband) and
        /// a <see cref="DeviceApp.Badge"/> count.
        /// </summary>
        void BuildAppGrid()
        {
            _badges.Clear();
            if (_apps.Count == 0)
            {
                var none = DeviceUI.Text(_home, "No apps installed.", DeviceFonts.Body, 22, ShellDim, TextAnchor.MiddleCenter);
                none.rectTransform.FillParent();
                return;
            }

            bool desc = false;
            if (IsHologram) foreach (var a in _apps) if (!string.IsNullOrEmpty(a.Description)) { desc = true; break; }
            var cell = new Vector2(190f, desc ? 238f : 190f);
            var gap = new Vector2(26f, 22f);

            var area = DeviceUI.Rect(_home, "Apps").FillParent(40f, 212f, 40f, 48f);
            var scroll = DeviceUI.Scroll(area, out var list, 0f, null, ShellAccent.Alpha(0.6f), "App Scroll");
            ((RectTransform)scroll.transform).FillParent();
            scroll.scrollSensitivity = 30f;

            float width = Mathf.Max(cell.x, area.rect.width - 12f);
            int cols = Mathf.Clamp(Mathf.FloorToInt((width + gap.x) / (cell.x + gap.x)), 1, 8);
            cols = Mathf.Min(cols, _apps.Count);
            int rows = (_apps.Count + cols - 1) / cols;
            float gridH = rows * cell.y + (rows - 1) * gap.y;
            // Few apps: sit a little above the middle of the space, like before; many: start at the top and scroll.
            float pad = Mathf.Max(0f, (area.rect.height - gridH) * 0.4f);

            var gridRt = DeviceUI.Rect(list, "Grid");
            gridRt.Layout(gridH + pad + 8f);
            var grid = gridRt.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = cell;
            grid.spacing = gap;
            grid.padding = new RectOffset(0, 0, Mathf.RoundToInt(pad), 8);
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = cols;

            foreach (var app in _apps)
            {
                var a = app;
                var c = DeviceUI.Rect(gridRt, "Icon " + app.Name);
                var hover = DeviceUI.Img(c, new Color(1f, 1f, 1f, 0f), DeviceUI.Round, "Hover");
                hover.rectTransform.FillParent();
                if (IsHologram)
                {
                    // A faint plate under each icon, like a projected button.
                    var plate = DeviceUI.Img(c, ShellAccent.Alpha(0.06f), DeviceUI.RoundBorder, "Plate");
                    plate.rectTransform.FillParent(6f, 4f, 6f, 4f);
                }
                var icon = DeviceUI.Img(c, Color.white, AppIcons.Get(app), "Icon");
                icon.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(112f, 112f));
                var label = DeviceUI.Text(c, DeviceUI.Track(app.Name.ToUpperInvariant()), DeviceFonts.Display, 12, ShellText, TextAnchor.UpperCenter);
                label.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -142f), new Vector2(cell.x, 30f));
                if (desc && !string.IsNullOrEmpty(app.Description))
                {
                    var d = DeviceUI.Text(c, app.Description, DeviceFonts.Body, 16, ShellDim, TextAnchor.UpperCenter, true);
                    d.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -166f), new Vector2(cell.x - 14f, 62f));
                    d.verticalOverflow = VerticalWrapMode.Truncate;
                    d.lineSpacing = 0.9f;
                }

                // Badge (unread / ready count) on the icon's corner.
                var badge = DeviceUI.Img(icon.transform, DeviceUI.Hex("#ff3b4e"), DeviceUI.Circle, "Badge");
                badge.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-8f, -8f), new Vector2(36f, 36f));
                var count = DeviceUI.Text(badge.transform, "", DeviceFonts.Display, 15, Color.white, TextAnchor.MiddleCenter);
                count.rectTransform.FillParent();
                badge.gameObject.SetActive(false);
                _badges.Add((app, badge.gameObject, count));

                DeviceUI.Clickable(c, () => Launch(a), hover, new Color(1f, 1f, 1f, 0f), new Color(0.6f, 0.85f, 1f, IsHologram ? 0.12f : 0.09f));
            }
            RefreshBadges();
        }

        void RefreshBadges()
        {
            _nextBadge = Time.unscaledTime + 1f;
            foreach (var (app, go, count) in _badges)
            {
                if (go == null) continue;
                int n = 0;
                try { n = app.Badge; }
                catch (Exception e) { Debug.LogException(e); }
                go.SetActive(n > 0);
                if (n > 0) count.text = n > 99 ? "99+" : n.ToString();
            }
        }

        void RefreshShell()
        {
            if (_user == null) return;
            if (ActiveApp == null) RefreshBadges();
            var acc = NetAccounts.Current;
            if (acc != null)
            {
                _user.text = $"<color=#{ColorUtility.ToHtmlStringRGB(ShellText)}>HSC {acc.username}</color>    {Bank.Format(acc.balance)}";
                _homeWelcome.text = $"Welcome back, <color=#{ColorUtility.ToHtmlStringRGB(ShellAccent)}>{acc.displayName}</color>.  Balance {Bank.Format(acc.balance)}";
            }
            else
            {
                _user.text = DeviceUI.Track("NOT SIGNED IN");
                _homeWelcome.text = "Connecting to the <color=#" + ColorUtility.ToHtmlStringRGB(ShellAccent) + ">HSC</color> network with your Steam ID...";
            }
        }
    }
}
