using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameMenu
{
    /// <summary>
    /// Esc in game: pauses (time stops, sounds pause) and shows Resume / Save / Options / Main Menu / Quit.
    /// Esc only opens it when nothing else (inventory, laptop, shop...) was using the keyboard, so Esc still closes
    /// those first. Added to the game scene automatically when the player spawns.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        public static PauseMenu Instance { get; private set; }
        public static bool IsPaused { get; private set; }

        /// <summary>
        /// Raised while the menu is being built, between SAVE GAME and OPTIONS: other modules add their own entries
        /// (<see cref="AddEntry"/>) and full-screen panels (<see cref="AddPanel"/>) here. Co-op uses it for
        /// INVITE FRIENDS / SOCIAL.
        /// </summary>
        public static event Action<PauseMenu> Building;

        /// <summary>When this returns true, pausing doesn't stop time or sound (e.g. while friends are in your world).</summary>
        public static Func<bool> KeepWorldRunning;

        /// <summary>Extra line for the status text under the menu (e.g. "3 hunters in your world").</summary>
        public static Func<string> StatusExtra;

        /// <summary>The pause menu's full-screen UI root (add panels under it).</summary>
        public RectTransform Root { get; private set; }

        readonly List<IMenuPanel> _panels = new List<IMenuPanel>();

        Canvas _canvas;
        CanvasGroup _group;
        RectTransform _column;
        MenuList _list;
        MenuEntry _menuItem;
        OptionsPanel _options;
        Text _status;
        float _fade, _prevTimeScale = 1f;
        bool _busyLastFrame, _froze;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            IsPaused = false;
            Building = null;
            KeepWorldRunning = null;
            StatusExtra = null;
        }

        public static void Ensure()
        {
            if (Instance == null) new GameObject("Pause Menu").AddComponent<PauseMenu>();
        }

        /// <summary>Unpauses without animation (scene changes).</summary>
        public static void ForceResume()
        {
            if (Instance != null && IsPaused) Instance.Resume();
            IsPaused = false;
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Build();
            _canvas.gameObject.SetActive(false);
            GameFlow.Saved += OnSaved;
        }

        void OnDestroy()
        {
            GameFlow.Saved -= OnSaved;
            if (Instance == this)
            {
                if (IsPaused) Unfreeze();
                Instance = null;
            }
            if (_canvas != null) Destroy(_canvas.gameObject);
        }

        // ================================================================== UI

        void Build()
        {
            MenuTheme.EnsureEventSystem();
            _canvas = MenuTheme.MakeCanvas("Pause Menu UI", 90);
            _canvas.transform.SetParent(transform, false);
            _group = _canvas.gameObject.AddComponent<CanvasGroup>();
            var root = (RectTransform)_canvas.transform;
            Root = root;

            var dim = DeviceUI.Img(root, new Color(0f, 0.008f, 0.02f, 0.72f), null, "Dim", raycast: true);
            dim.rectTransform.FillParent();
            var side = DeviceUI.Img(root, new Color(0f, 0.01f, 0.025f, 0.94f), MenuTheme.FadeRight, "Side");
            side.rectTransform.anchorMin = Vector2.zero;
            side.rectTransform.anchorMax = new Vector2(0f, 1f);
            side.rectTransform.pivot = new Vector2(0f, 0.5f);
            side.rectTransform.sizeDelta = new Vector2(1100f, 0f);

            _column = DeviceUI.Rect(root, "Column");
            _column.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(120f, 40f), new Vector2(640f, 780f));

            var kicker = DeviceUI.Text(_column, DeviceUI.Track("GAME PAUSED"), MenuTheme.BodyBold, 18, MenuTheme.Accent, TextAnchor.UpperLeft);
            kicker.rectTransform.TopStrip(0f, 24f);
            var title = DeviceUI.Text(_column, "PAUSED", MenuTheme.Title, 64, MenuTheme.Text, TextAnchor.UpperLeft);
            title.rectTransform.TopStrip(30f, 80f);
            DeviceUI.AddGlow(title, MenuTheme.Accent, 0.6f);
            var line = DeviceUI.Img(_column, MenuTheme.Accent.Alpha(0.6f), null, "Line");
            line.rectTransform.TopStrip(124f, 2f, 0f, 520f);

            _list = MenuList.Create(_column, "Pause Items");
            var lrt = (RectTransform)_list.transform;
            lrt.anchorMin = new Vector2(0f, 1f);
            lrt.anchorMax = new Vector2(0f, 1f);
            lrt.pivot = new Vector2(0f, 1f);
            lrt.anchoredPosition = new Vector2(-26f, -160f);
            lrt.sizeDelta = new Vector2(600f, 0f);
            _list.Add("RESUME", null, Resume, EntrySize);
            _list.Add("SAVE GAME", null, SaveGame, EntrySize);
            try { Building?.Invoke(this); }
            catch (Exception e) { Debug.LogException(e); }
            _list.Add("OPTIONS", null, OpenOptions, EntrySize);
            _menuItem = _list.Add("MAIN MENU", "Saves, then returns to the home screen", () => GameFlow.ReturnToMenu(), EntrySize);
            _list.Add("QUIT GAME", "Saves, then closes the game", GameFlow.Quit, EntrySize);

            _status = DeviceUI.Text(_column, "", MenuTheme.Body, 20, MenuTheme.Dim, TextAnchor.LowerLeft, false, "Status");
            _status.rectTransform.anchorMin = new Vector2(0f, 0f);
            _status.rectTransform.anchorMax = new Vector2(1f, 0f);
            _status.rectTransform.pivot = new Vector2(0f, 0f);
            _status.rectTransform.offsetMin = new Vector2(0f, 0f);
            _status.rectTransform.offsetMax = new Vector2(0f, 60f);

            var hint = DeviceUI.Text(root, "ESC  RESUME", MenuTheme.Body, 18, MenuTheme.Faint, TextAnchor.LowerRight, false, "Hint");
            hint.rectTransform.Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 30f), new Vector2(300f, 24f));

            _options = OptionsPanel.Create(root, () => _list.InputEnabled = true);
            _panels.Add(_options);
        }

        const int EntrySize = 30;

        /// <summary>Adds a menu entry (call from <see cref="Building"/>).</summary>
        public MenuEntry AddEntry(string label, string sub, Action onClick) => _list.Add(label, sub, onClick, EntrySize);

        /// <summary>Registers a full-screen panel so Esc closes it (call from <see cref="Building"/>). Pass a close
        /// callback to the panel that calls <see cref="PanelClosed"/>.</summary>
        public void AddPanel(IMenuPanel panel)
        {
            if (panel != null && !_panels.Contains(panel)) _panels.Add(panel);
        }

        /// <summary>Opens a registered panel over the pause menu.</summary>
        public void ShowPanel(IMenuPanel panel)
        {
            if (panel == null) return;
            _list.InputEnabled = false;
            panel.Open();
        }

        /// <summary>A panel closed: give the keyboard back to the pause menu.</summary>
        public void PanelClosed() => _list.InputEnabled = true;

        void OnSaved(bool manual) => RefreshStatus();

        void RefreshStatus()
        {
            if (_status == null) return;
            string saved = GameFlow.LastSaved == DateTime.MinValue ? "Not saved yet this session"
                : "Last saved " + Ago(DateTime.Now - GameFlow.LastSaved);
            string account = NetAccounts.Current != null ? "   //   HSC ID " + NetAccounts.Current.username : "";
            _status.text = saved + "   //   Play time " + GameFlow.FormatPlayTime(GameFlow.PlaySeconds) + account;
            string extra = null;
            try { extra = StatusExtra?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
            if (!string.IsNullOrEmpty(extra)) _status.text += "\n" + extra;
        }

        static string Ago(TimeSpan t)
        {
            if (t.TotalSeconds < 10) return "just now";
            if (t.TotalMinutes < 1) return (int)t.TotalSeconds + " seconds ago";
            if (t.TotalHours < 1) return (int)t.TotalMinutes + (t.TotalMinutes < 2 ? " minute ago" : " minutes ago");
            return GameFlow.LastSaved.ToString("HH:mm");
        }

        // ================================================================== actions

        public void Pause()
        {
            if (IsPaused) return;
            IsPaused = true;
            _prevTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            // Solo: stop the world. With friends connected the world keeps running (like any online game).
            _froze = !WorldMustKeepRunning();
            if (_froze)
            {
                Time.timeScale = 0f;
                AudioListener.pause = true;
            }
            CityPlayerController.UIWantsCursor = true;
            CityPlayerController.UIWantsKeyboard = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            _menuItem.Interactable = GameFlow.CanLoad(GameFlow.MenuScene);
            _canvas.gameObject.SetActive(true);
            _list.InputEnabled = true;
            _list.Select(0);
            _fade = 0f;
            _group.alpha = 0f;
            RefreshStatus();
            // Menus stay silent (no whoosh on pause).
        }

        public void Resume()
        {
            if (!IsPaused) return;
            foreach (var p in _panels) if (p.IsOpen) p.Close();
            Unfreeze();
            _canvas.gameObject.SetActive(false);
            if (CityPlayerController.Active != null)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            // (silent resume)
        }

        void Unfreeze()
        {
            IsPaused = false;
            if (_froze)
            {
                Time.timeScale = _prevTimeScale;
                AudioListener.pause = false;
                _froze = false;
            }
            CityPlayerController.UIWantsCursor = false;
            CityPlayerController.UIWantsKeyboard = false;
        }

        static bool WorldMustKeepRunning()
        {
            try { return KeepWorldRunning != null && KeepWorldRunning(); }
            catch (Exception e) { Debug.LogException(e); return false; }
        }

        void SaveGame()
        {
            if (GameFlow.Save(true))
            {
                SaveIndicator.Flash("GAME SAVED");
                DeviceSounds.Success();
            }
            else DeviceSounds.Deny();
            RefreshStatus();
        }

        void OpenOptions()
        {
            _list.InputEnabled = false;
            _options.Open();
        }

        // ================================================================== per frame

        void Update()
        {
            var kb = Keyboard.current;
            // Esc while Options waits for a new key cancels that, nothing else.
            bool esc = kb != null && kb.escapeKey.wasPressedThisFrame && !Keybinds.CaptureBusy;

            if (IsPaused)
            {
                // Keep the cursor free and gameplay input blocked, whatever else tries to grab them.
                CityPlayerController.UIWantsCursor = true;
                CityPlayerController.UIWantsKeyboard = true;
                if (Cursor.lockState != CursorLockMode.None) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }

                // A friend joined while we were paused: let the world run again.
                if (_froze && WorldMustKeepRunning())
                {
                    Time.timeScale = _prevTimeScale;
                    AudioListener.pause = false;
                    _froze = false;
                }
                // Back on our own (the session ended while we were paused): stop the world again, as solo pausing does.
                else if (!_froze && !WorldMustKeepRunning() && !GameFlow.IsLoading)
                {
                    _prevTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
                    Time.timeScale = 0f;
                    AudioListener.pause = true;
                    _froze = true;
                }

                if (esc && !GameFlow.IsLoading)
                {
                    var open = _panels.Find(p => p.IsOpen);
                    if (open != null) open.Close();
                    else Resume();
                }
                _fade = Mathf.MoveTowards(_fade, 1f, Time.unscaledDeltaTime * 7f);
                _group.alpha = _fade;
                float e = 1f - (1f - _fade) * (1f - _fade);
                _column.anchoredPosition = new Vector2(Mathf.Lerp(80f, 120f, e), 40f);
                return;
            }

            if (esc && !_busyLastFrame && !CityPlayerController.UIWantsCursor && !CityPlayerController.UIWantsKeyboard
                && !GameFlow.IsLoading && CityPlayerSpawner.Player != null)
                Pause();
        }

        // Options > Gameplay > Pause When Tabbed Out: switching to another window opens the pause menu (solo only;
        // the same rules as pressing Esc, so it never pauses over the laptop, a shop or a cutscene).
        void OnApplicationFocus(bool focused)
        {
            if (focused || IsPaused || !GameSettings.Current.pauseWhenUnfocused) return;
            if (GameFlow.IsLoading || CityPlayerSpawner.Player == null || WorldMustKeepRunning()) return;
            if (CityPlayerController.UIWantsCursor || CityPlayerController.UIWantsKeyboard) return;
            Pause();
        }

        void LateUpdate()
        {
            // Remember whether some other UI had input this frame, so the Esc that closes it doesn't also pause.
            _busyLastFrame = !IsPaused && (CityPlayerController.UIWantsCursor || CityPlayerController.UIWantsKeyboard);
        }
    }
}
