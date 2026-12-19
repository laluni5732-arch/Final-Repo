using System;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Story
{
    /// <summary>
    /// The window that opens once a memory chip is slotted into the wristband: WATCH the memory (a film) or LISTEN
    /// to it (voices and subtitles while you keep playing). Styled like the armband's hologram.
    /// Keys: 1 / W watch, 2 / L listen, Esc close.
    /// </summary>
    public class MemoryChooser : MonoBehaviour
    {
        static MemoryChooser _open;
        public static bool IsOpen => _open != null;

        /// <summary>Tests: what the last chooser picked ("watch", "listen", "cancel").</summary>
        public static string LastChoice { get; private set; } = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _open = null; LastChoice = ""; }

        MemoryRecord _rec;
        CanvasGroup _group;
        RectTransform _panel;
        float _opened;
        bool _closing;
        CursorLockMode _lock;
        bool _visible;

        public static MemoryChooser Open(MemoryRecord rec)
        {
            if (rec == null) return null;
            if (_open != null) _open.Close("cancel");
            var go = new GameObject("Memory Chooser");
            var c = go.AddComponent<MemoryChooser>();
            c._rec = rec;
            c.Build();
            _open = c;
            return c;
        }

        /// <summary>Picks for the player (tests, or a key press).</summary>
        public static void Choose(string choice)
        {
            if (_open != null) _open.Close(choice);
        }

        void Build()
        {
            var accent = _rec.accent;
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 85;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            var root = (RectTransform)transform;

            var dim = DeviceUI.Img(root, new Color(0f, 0.02f, 0.04f, 0.45f), null, "Dim", true);
            dim.rectTransform.FillParent();

            _panel = HUDTheme.Rect("Hologram", root);
            _panel.anchorMin = _panel.anchorMax = new Vector2(0.5f, 0.5f);
            _panel.sizeDelta = new Vector2(760f, 430f);
            var bg = DeviceUI.Panel(_panel, new Color(accent.r * 0.08f, accent.g * 0.1f, accent.b * 0.14f, 0.82f), accent.WithAlpha(0.9f), "Frame");
            bg.rectTransform.FillParent();
            var glow = DeviceUI.Img(_panel, accent.WithAlpha(0.16f), HUDTheme.Glow, "Glow");
            glow.rectTransform.FillParent(-140f, -140f, -140f, -140f);
            glow.transform.SetAsFirstSibling();
            // Scanlines, the way the armband's hologram has them.
            for (int i = 0; i < 26; i++)
            {
                var s = DeviceUI.Img(_panel, accent.WithAlpha(0.05f), null, "Scan");
                s.rectTransform.anchorMin = new Vector2(0f, 1f);
                s.rectTransform.anchorMax = new Vector2(1f, 1f);
                s.rectTransform.pivot = new Vector2(0.5f, 1f);
                s.rectTransform.sizeDelta = new Vector2(-4f, 2f);
                s.rectTransform.anchoredPosition = new Vector2(0f, -8f - i * 16.4f);
            }

            var kicker = DeviceUI.Text(_panel, DeviceUI.Track("MEMORY CHIP INSERTED  //  " + _rec.label), DeviceFonts.Display, 14, accent, TextAnchor.UpperLeft, false, "Kicker");
            kicker.rectTransform.FillParent(36f, 30f, 36f, 0f);
            var title = DeviceUI.Text(_panel, _rec.title, DeviceFonts.Heavy, 46, Color.white, TextAnchor.UpperLeft, false, "Title");
            title.rectTransform.FillParent(36f, 58f, 36f, 0f);
            DeviceUI.Shadow(title, 2f);
            var blurb = DeviceUI.Text(_panel, _rec.blurb, DeviceFonts.Body, 21, new Color(0.82f, 0.9f, 0.96f), TextAnchor.UpperLeft, true, "Blurb");
            blurb.rectTransform.FillParent(36f, 126f, 36f, 0f);
            string seen = StoryState.HasMemory(_rec.id) ? "PLAYED BEFORE" : "NEW MEMORY";
            var tag = DeviceUI.Text(_panel, DeviceUI.Track(seen), DeviceFonts.Display, 12, StoryState.HasMemory(_rec.id) ? HUDTheme.TextDim : new Color(1f, 0.85f, 0.4f), TextAnchor.UpperRight, false, "Seen");
            tag.rectTransform.FillParent(36f, 30f, 36f, 0f);

            var look = ButtonLook.Outline(accent, new Color(0.02f, 0.05f, 0.08f, 0.9f));
            var watch = DeviceUI.Button(_panel, "WATCH THE MEMORY   [1]", look, () => Close("watch"), DeviceFonts.Display, 20, "Watch");
            Place(watch, new Vector2(36f, -250f), new Vector2(330f, 74f));
            var watchHint = DeviceUI.Text(_panel, "Play it as a film.", DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.UpperCenter, false, "Watch Hint");
            watchHint.rectTransform.anchorMin = watchHint.rectTransform.anchorMax = watchHint.rectTransform.pivot = new Vector2(0f, 1f);
            watchHint.rectTransform.anchoredPosition = new Vector2(36f, -330f);
            watchHint.rectTransform.sizeDelta = new Vector2(330f, 24f);
            var listen = DeviceUI.Button(_panel, "LISTEN TO IT   [2]", look, () => Close("listen"), DeviceFonts.Display, 20, "Listen");
            Place(listen, new Vector2(394f, -250f), new Vector2(330f, 74f));
            var listenHint = DeviceUI.Text(_panel, "Hear it while you keep playing.", DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.UpperCenter, false, "Listen Hint");
            listenHint.rectTransform.anchorMin = listenHint.rectTransform.anchorMax = listenHint.rectTransform.pivot = new Vector2(0f, 1f);
            listenHint.rectTransform.anchoredPosition = new Vector2(394f, -330f);
            listenHint.rectTransform.sizeDelta = new Vector2(330f, 24f);
            var cancel = DeviceUI.Button(_panel, "EJECT  [ESC]", ButtonLook.Outline(HUDTheme.TextDim, new Color(0.02f, 0.04f, 0.06f, 0.8f)), () => Close("cancel"), DeviceFonts.Display, 13, "Eject");
            cancel.GetComponent<RectTransform>().anchorMin = cancel.GetComponent<RectTransform>().anchorMax = cancel.GetComponent<RectTransform>().pivot = new Vector2(1f, 0f);
            cancel.GetComponent<RectTransform>().anchoredPosition = new Vector2(-24f, 18f);
            cancel.GetComponent<RectTransform>().sizeDelta = new Vector2(150f, 36f);

            _lock = Cursor.lockState;
            _visible = Cursor.visible;
            CityPlayerController.UIWantsKeyboard = true;
            CityPlayerController.UIWantsCursor = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _opened = Time.unscaledTime;
        }

        static void Place(Button b, Vector2 topLeft, Vector2 size)
        {
            var rt = b.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeft;
            rt.sizeDelta = size;
        }

        void Update()
        {
            if (_closing) return;
            float t = Time.unscaledTime - _opened;
            _group.alpha = Mathf.Clamp01(t * 5f);
            float s = Mathf.Lerp(0.92f, 1f, Mathf.Clamp01(t * 6f));
            _panel.localScale = new Vector3(s, Mathf.Lerp(0.2f, 1f, Mathf.Clamp01(t * 6f)), 1f);
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            CityPlayerController.UIWantsKeyboard = true;
            CityPlayerController.UIWantsCursor = true;
            var kb = Keyboard.current;
            if (kb == null || t < 0.25f) return;
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) Close("watch");
            else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame || kb.lKey.wasPressedThisFrame) Close("listen");
            else if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) Close("cancel");
        }

        void Close(string choice)
        {
            if (_closing) return;
            _closing = true;
            LastChoice = choice;
            if (_open == this) _open = null;
            CityPlayerController.UIWantsKeyboard = false;
            CityPlayerController.UIWantsCursor = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            var rec = _rec;
            Destroy(gameObject);
            if (choice == "cancel") return;
            DeviceSounds.Click();
            StoryState.AddMemory(rec.id);
            try
            {
                if (choice == "watch") IntroCinematic.PlayMemory(rec, null);
                else StoryRadio.Play(rec);
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        void OnDestroy()
        {
            if (_open == this)
            {
                _open = null;
                CityPlayerController.UIWantsKeyboard = false;
                CityPlayerController.UIWantsCursor = false;
            }
        }
    }
}
