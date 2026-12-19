using System;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Story
{
    /// <summary>
    /// Asked once, right after the opening film: play the tutorial, or skip it and go straight to the story missions
    /// (your gear comes back from the locker and chest, the bear goes in your pocket and the first mission calls).
    /// Mouse, keyboard (Enter / Backspace) or controller (A / X).
    /// </summary>
    public class TutorialChoice : MonoBehaviour
    {
        public const string AskedFlag = "tutorial-choice";

        public static TutorialChoice Current { get; private set; }
        public static bool Open => Current != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Current = null;

        Action<bool> _done;
        bool _chosen;
        float _shownAt;
        CanvasGroup _group;
        Text _hint;

        static readonly Color Accent = new Color(0.3f, 0.88f, 1f);

        /// <summary>Shows the question; <paramref name="done"/> gets true for "play the tutorial", false for "skip".</summary>
        public static void Ask(Action<bool> done)
        {
            if (Current != null) { Current._done += done; return; }
            var go = new GameObject("Tutorial Choice");   // in the game scene: leaving the game ends it
            Current = go.AddComponent<TutorialChoice>();
            Current._done = done;
        }

        void Start()
        {
            _shownAt = Time.unscaledTime;
            GameMenu.MenuTheme.EnsureEventSystem();
            Build();
            Capture(true);
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        void Capture(bool on)
        {
            CityPlayerController.UIWantsCursor = on;
            CityPlayerController.UIWantsKeyboard = on;
            Cursor.lockState = on ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = on;
            if (!on && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 95;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            var root = (RectTransform)transform;

            DeviceUI.Img(root, new Color(0.01f, 0.015f, 0.03f, 0.82f), null, "Dim", true).rectTransform.FillParent();
            var panel = DeviceUI.Panel(root, HUDTheme.PanelBg, Accent.WithAlpha(0.7f), "Panel", DeviceUI.Chamfer);
            panel.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 470f));
            var p = panel.rectTransform;

            var kicker = DeviceUI.Text(p, DeviceUI.Track("HSC NEURAL OS  //  FIRST BOOT"), DeviceFonts.Display, 15, Accent, TextAnchor.UpperCenter);
            kicker.rectTransform.TopStrip(34f, 26f, 40f, 40f);
            var title = DeviceUI.Text(p, "PLAY THE TUTORIAL?", DeviceFonts.Heavy, 46, Color.white, TextAnchor.UpperCenter);
            title.rectTransform.TopStrip(70f, 60f, 40f, 40f);
            DeviceUI.AddGlow(title, Accent, 0.5f);
            var body = DeviceUI.Text(p,
                "The tutorial walks you through moving, gearing up, fighting, taking your first bounty and finding your way around, with a voice guide for every step.\n\n" +
                "New to the game? Play it. Know the ropes? Skip it: you get your gear back and go straight to the story missions.",
                DeviceFonts.Body, 23, HUDTheme.TextMain, TextAnchor.UpperCenter, true);
            body.rectTransform.TopStrip(146f, 170f, 70f, 70f);
            body.lineSpacing = 1.1f;

            var row = DeviceUI.Rect(p, "Buttons").Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 74f), new Vector2(760f, 74f));
            var play = DeviceUI.Button(row, DeviceUI.Track("PLAY TUTORIAL"), ButtonLook.Solid(Accent, new Color(0.02f, 0.04f, 0.08f, 1f)), () => Choose(true), DeviceFonts.Heavy, 24);
            ((RectTransform)play.transform).Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(370f, 74f));
            var skip = DeviceUI.Button(row, DeviceUI.Track("SKIP TUTORIAL"), ButtonLook.Outline(HUDTheme.Warn, HUDTheme.PanelBg), () => Choose(false), DeviceFonts.Heavy, 24);
            ((RectTransform)skip.transform).Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(370f, 74f));

            _hint = DeviceUI.Text(p, "", DeviceFonts.BodyBold, 18, HUDTheme.TextDim, TextAnchor.LowerCenter);
            _hint.rectTransform.FillParent(30f, 0f, 30f, 22f);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(play.gameObject);
        }

        bool _pad;

        void Update()
        {
            if (_chosen) return;
            _group.alpha = Mathf.MoveTowards(_group.alpha, 1f, Time.unscaledDeltaTime * 4f);
            // Keep the cursor free while asking (a click elsewhere mustn't lock it).
            CityPlayerController.UIWantsCursor = true;
            CityPlayerController.UIWantsKeyboard = true;
            if (Cursor.lockState != CursorLockMode.None) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }

            var pad = Gamepad.current;
            var kb = Keyboard.current;
            bool usePad = Keybinds.UsingGamepad && Keybinds.GamepadConnected;
            if (usePad != _pad || _hint.text.Length == 0)
            {
                _pad = usePad;
                _hint.text = _pad
                    ? Keybinds.PadButtonName(PadButton.A) + "  Play the tutorial      " + Keybinds.PadButtonName(PadButton.X) + "  Skip it"
                    : "ENTER  Play the tutorial      BACKSPACE  Skip it";
            }

            if (Time.unscaledTime - _shownAt < 0.6f) return;   // a key still held from the film doesn't answer for you
            if (kb != null)
            {
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) { Choose(true); return; }
                if (kb.backspaceKey.wasPressedThisFrame) { Choose(false); return; }
            }
            if (pad != null)
            {
                if (pad.buttonSouth.wasPressedThisFrame) { Choose(true); return; }
                if (pad.buttonWest.wasPressedThisFrame) { Choose(false); return; }
            }
        }

        void Choose(bool play)
        {
            if (_chosen) return;
            _chosen = true;
            StoryState.SetFlag(AskedFlag);
            DeviceSounds.Click();
            Capture(false);
            var done = _done;
            _done = null;
            try { done?.Invoke(play); }
            catch (Exception e) { Debug.LogException(e); }
            Destroy(gameObject);
        }
    }
}
