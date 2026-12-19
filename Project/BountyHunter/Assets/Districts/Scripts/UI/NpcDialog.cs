using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using Shop;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace Districts
{
    /// <summary>One reply in a conversation.</summary>
    public sealed class DialogOption
    {
        public string text;
        public Action act;
        /// <summary>Greyed out (with the reason as the line when picked) unless null.</summary>
        public string disabledReason;
        public DialogOption(string text, Action act, string disabledReason = null)
        {
            this.text = text;
            this.act = act;
            this.disabledReason = disabledReason;
        }
    }

    /// <summary>
    /// Talking to staff (police desk, hospital, hotel, casino, jail): their line typed out at the bottom of the
    /// screen and up to six replies. Click a reply or press its number. Esc or Interact leaves.
    /// Same look as the shop conversations.
    /// </summary>
    public class NpcDialog : MonoBehaviour
    {
        public static NpcDialog Current { get; private set; }
        public static int LastClosedFrame { get; private set; } = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Current = null; LastClosedFrame = -1; }

        public StaffNpc Npc { get; private set; }

        const float W = 1040f, H = 360f;
        RectTransform _panel, _optionsRoot;
        CanvasGroup _group;
        Text _line;
        readonly List<(Button button, DialogOption option)> _options = new List<(Button, DialogOption)>();
        string _full = "";
        float _shown, _fade, _closeAt = -1f;
        int _openedFrame;
        bool _closing;
        Voices.VoiceLine _voice;

        public static NpcDialog Open(StaffNpc npc)
        {
            if (npc == null) return null;
            if (Current != null) Current.Close();
            var go = new GameObject("NPC Dialog", typeof(RectTransform)) { layer = 5 };
            var d = go.AddComponent<NpcDialog>();
            d.Npc = npc;
            d._openedFrame = Time.frameCount;
            Current = d;
            d.Build();
            d.Capture(true);
            var greeting = npc.GreetingLine();
            d.Say(greeting.text, greeting.spoken);
            d.SetOptions(npc.Options(d));
            return d;
        }

        public static bool Busy => Current != null || ShopDialog.Current != null || OverlayWindow.IsOpen || DeviceScreen.IsOpen;

        public void Close()
        {
            if (_closing) return;
            _closing = true;
            LastClosedFrame = Time.frameCount;
            Capture(false);
            if (Current == this) Current = null;
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (!_closing) Capture(false);
            WeaponViewmodel.Lowered = false;
        }

        /// <summary>
        /// Their next line (typed out). <paramref name="spoken"/> is read aloud instead of the line when it has a
        /// changing part (a name, an amount): a fixed line has a baked voice file, the changing one wouldn't.
        /// </summary>
        public void Say(string line, string spoken = null)
        {
            _full = line ?? "";
            _shown = 0f;
            if (_line != null) _line.text = "";
            // They say it out loud too (the line keeps playing if the conversation closes right after).
            _voice?.Stop();
            _voice = Npc != null ? Voices.Voice.Say(Npc.Voice, _full, Npc.Mouth, spoken) : null;
        }

        /// <summary>Says a line, then closes a moment later.</summary>
        public void SayAndClose(string line, float after = 1.6f, string spoken = null)
        {
            Say(line, spoken);
            foreach (var (b, _) in _options) b.interactable = false;
            _closeAt = Time.unscaledTime + after;
        }

        /// <summary>Replaces the replies (e.g. after a choice opens a sub-menu).</summary>
        public void SetOptions(List<DialogOption> options)
        {
            foreach (var (b, _) in _options) if (b != null) Destroy(b.gameObject);
            _options.Clear();
            if (options == null) return;
            var accent = Npc.Accent.WithAlpha(1f);
            int count = Mathf.Min(options.Count, 6);
            int rows = (count + 1) / 2;
            float bw = (W - 60f - 16f) * 0.5f, bh = 44f;
            for (int i = 0; i < count; i++)
            {
                var opt = options[i];
                int col = i % 2, row = i / 2;
                bool on = opt.disabledReason == null;
                var look = on ? ButtonLook.Outline(accent, new Color(0.02f, 0.03f, 0.05f)) : ButtonLook.Outline(new Color(0.4f, 0.42f, 0.46f), new Color(0.02f, 0.03f, 0.05f));
                var btn = DeviceUI.Button(_optionsRoot, (i + 1) + "    " + opt.text, look, () => Pick(opt), DeviceFonts.BodyBold, 20, "Reply " + (i + 1));
                var rt = (RectTransform)btn.transform;
                rt.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(col * (bw + 16f), (rows - 1 - row) * (bh + 10f)), new Vector2(bw, bh));
                var label = btn.GetComponentInChildren<Text>();
                if (label != null) label.alignment = TextAnchor.MiddleLeft;
                _options.Add((btn, opt));
            }
        }

        void Pick(DialogOption opt)
        {
            if (_closeAt > 0f) return;
            if (opt.disabledReason != null)
            {
                DeviceSounds.Deny();
                Say(opt.disabledReason);
                return;
            }
            try { opt.act?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
        }

        void Update()
        {
            if (_closing) return;
            var inv = PlayerInventory.Local;
            var health = inv != null ? inv.GetComponent<PlayerHealth>() : null;
            if (Npc == null || inv == null || (health != null && !health.IsAlive) || DeviceScreen.IsOpen || OverlayWindow.IsOpen)
            {
                if (OverlayWindow.IsOpen && Npc != null) { Close(); return; }   // a window it opened takes over
                Close();
                return;
            }
            float dt = Time.unscaledDeltaTime;
            _fade = Mathf.MoveTowards(_fade, 1f, dt * 7f);
            _group.alpha = _fade;
            _panel.anchoredPosition = new Vector2(0f, Mathf.Lerp(90f, 110f, 1f - (1f - _fade) * (1f - _fade)));

            if (_shown < _full.Length)
            {
                int before = (int)_shown;
                _shown = Mathf.Min(_full.Length, _shown + dt * 52f);
                if ((int)_shown != before) _line.text = _full.Substring(0, (int)_shown);
            }
            if (_closeAt > 0f && Time.unscaledTime >= _closeAt) { Close(); return; }
            if (Cursor.lockState == CursorLockMode.Locked) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null || Time.frameCount == _openedFrame || _closeAt > 0f) return;
            if (kb.escapeKey.wasPressedThisFrame || Keybinds.Down(GameAction.Interact, allowMouse: false)) { Close(); return; }
            if (kb.spaceKey.wasPressedThisFrame && _shown < _full.Length) { _shown = _full.Length; _line.text = _full; }
            for (int i = 0; i < _options.Count; i++)
            {
                var key = (Key)((int)Key.Digit1 + i);
                if (kb[key].wasPressedThisFrame || kb[(Key)((int)Key.Numpad1 + i)].wasPressedThisFrame) { Pick(_options[i].option); return; }
            }
#endif
        }

        void Capture(bool on)
        {
            if (on)
            {
                var hud = PlayerHUD.Active;
                if (hud != null && hud.InventoryOpen) hud.SetInventoryOpen(false, relockCursor: false);
                CityPlayerController.UIWantsCursor = true;
                CityPlayerController.UIWantsKeyboard = true;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                WeaponViewmodel.Lowered = true;
                return;
            }
            WeaponViewmodel.Lowered = false;
            if (OverlayWindow.IsOpen || DeviceScreen.IsOpen) return;
            CityPlayerController.UIWantsCursor = false;
            CityPlayerController.UIWantsKeyboard = false;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (CityPlayerController.Active != null) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }

        void Build()
        {
            if (EventSystem.current == null && FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
                es.AddComponent<InputSystemUIInputModule>();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 58;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            var screen = (RectTransform)transform;
            var accent = Npc.Accent.WithAlpha(1f);

            var shade = HUDTheme.Img("Shade", screen, DeviceUI.GradientV, new Color(0f, 0f, 0f, 0.75f), raycast: true);
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
            shade.rectTransform.localScale = new Vector3(1f, -1f, 1f);

            _panel = HUDTheme.Img("Dialog", screen, HUDTheme.Panel, HUDTheme.PanelBg.WithAlpha(0.94f), raycast: true).rectTransform
                .Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(W, H));
            _group = _panel.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            HUDTheme.Img("Frame", _panel, HUDTheme.Frame, accent.WithAlpha(0.45f)).rectTransform.Fill();
            HUDTheme.Img("Top Accent", _panel, null, accent).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -1f), new Vector2(180f, 3f));

            var badge = HUDTheme.Img("Badge", _panel, DeviceUI.Circle, accent.WithAlpha(0.9f)).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -22f), new Vector2(56f, 56f));
            string nm = string.IsNullOrEmpty(Npc.PersonName) ? "?" : Npc.PersonName;
            var initial = DeviceUI.Text(badge, nm.Substring(0, 1).ToUpperInvariant(), DeviceFonts.Heavy, 28, new Color(0.02f, 0.03f, 0.05f), TextAnchor.MiddleCenter);
            initial.rectTransform.FillParent();
            var name = DeviceUI.Text(_panel, nm.ToUpperInvariant(), DeviceFonts.Display, 26, Color.white, TextAnchor.UpperLeft, false, "Name");
            name.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(98f, -22f), new Vector2(600f, 32f));
            DeviceUI.AddGlow(name, accent, 0.4f);
            var role = DeviceUI.Text(_panel, DeviceUI.Track(Npc.Title.ToUpperInvariant()) + "   //   " + Npc.Place, DeviceFonts.BodyBold, 18, accent, TextAnchor.UpperLeft, false, "Role");
            role.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(98f, -56f), new Vector2(880f, 24f));

            _line = DeviceUI.Text(_panel, "", DeviceFonts.Body, 24, HUDTheme.TextMain, TextAnchor.UpperLeft, true, "Line");
            _line.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -94f), new Vector2(W - 60f, 90f));
            _line.lineSpacing = 1.05f;

            _optionsRoot = DeviceUI.Rect(_panel, "Options").Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 20f), new Vector2(W - 60f, 160f));
        }
    }
}
