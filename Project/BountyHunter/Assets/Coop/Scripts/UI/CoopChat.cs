using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using GameMenu;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Coop
{
    /// <summary>
    /// Co-op text chat, left side of the screen. Enter opens the input, Enter sends, Esc cancels.
    /// Also shows who joined / left. Lines fade out after a while; they all come back while typing.
    /// </summary>
    public class CoopChat : MonoBehaviour
    {
        const int MaxLines = 8;
        const float LineSeconds = 14f;

        static CoopChat _instance;
        static readonly List<(string name, string text, Color color, float time)> History = new List<(string, string, Color, float)>();

        Canvas _canvas;
        RectTransform _feed;
        GameObject _inputRoot;
        InputField _input;
        Text _hint;
        readonly List<(Text text, float time)> _lines = new List<(Text, float)>();
        bool _open;
        int _openedFrame;

        public static bool IsOpen => _instance != null && _instance._open;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _instance = null;
            History.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            // Keep messages that arrive while the chat box doesn't exist yet (menus, loading).
            CoopSession.ChatReceived += (n, t, c) =>
            {
                History.Add((n, t, c, Time.unscaledTime));
                if (History.Count > MaxLines * 2) History.RemoveAt(0);
                if (_instance != null) _instance.AddLine(n, t, c, Time.unscaledTime);
            };
        }

        /// <summary>Creates the chat box in the current (game) scene if it isn't there.</summary>
        public static void Ensure()
        {
            if (_instance == null) new GameObject("Co-op Chat").AddComponent<CoopChat>();
        }

        void Awake()
        {
            _instance = this;
            MenuTheme.EnsureEventSystem();
            _canvas = MenuTheme.MakeCanvas("Co-op Chat UI", 52, transform);
            var root = (RectTransform)_canvas.transform;

            _feed = DeviceUI.Rect(root, "Feed");
            _feed.Anchor(Vector2.zero, Vector2.zero, new Vector2(28f, 262f), new Vector2(620f, 300f));
            var v = DeviceUI.VStack(_feed, 3f, null, TextAnchor.LowerLeft);
            v.childForceExpandWidth = true;

            _hint = DeviceUI.Text(root, "ENTER  CHAT", MenuTheme.BodyBold, 16, MenuTheme.Faint, TextAnchor.LowerLeft, false, "Hint");
            _hint.rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(30f, 236f), new Vector2(300f, 22f));
            DeviceUI.Shadow(_hint, 1.5f, 0.8f);

            _inputRoot = DeviceUI.Rect(root, "Input").gameObject;
            var irt = (RectTransform)_inputRoot.transform;
            irt.Anchor(Vector2.zero, Vector2.zero, new Vector2(28f, 226f), new Vector2(620f, 36f));
            _input = DeviceUI.Input(irt, "Say something to your crew...", InputLook.Default(MenuTheme.Accent), false, 20, 160);
            ((RectTransform)_input.transform).FillParent();
            _inputRoot.SetActive(false);

            float now = Time.unscaledTime;
            foreach (var h in History) AddLine(h.name, h.text, h.color, h.time);
        }

        void OnDestroy()
        {
            if (_open) Release();
            if (_instance == this) _instance = null;
        }

        void AddLine(string name, string text, Color color, float time)
        {
            var label = name == null
                ? "<color=#" + HUDTheme.Hex(color) + "><i>" + Escape(text) + "</i></color>"
                : "<color=#" + HUDTheme.Hex(color) + "><b>" + Escape(name) + "</b></color>  " + Escape(text);
            var t = DeviceUI.Text(_feed, label, MenuTheme.BodyBold, 21, MenuTheme.Text, TextAnchor.LowerLeft, true, "Line");
            t.Layout(-1f, 620f);
            DeviceUI.Shadow(t, 1.5f, 0.9f);
            _lines.Add((t, time));
            while (_lines.Count > MaxLines)
            {
                if (_lines[0].text != null) Destroy(_lines[0].text.gameObject);
                _lines.RemoveAt(0);
            }
        }

        static string Escape(string s) => (s ?? "").Replace("<", "‹").Replace(">", "›");

        void Update()
        {
            bool active = CoopSession.State == CoopState.Hosting || CoopSession.State == CoopState.Connected;
            var kb = Keyboard.current;
            float now = Time.unscaledTime;

            if (!_open)
            {
                bool free = !CityPlayerController.UIWantsKeyboard && !CityPlayerController.UIWantsCursor && !PauseMenu.IsPaused;
                if (active && CoopSession.IsMultiplayer && free && kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                    Open();
            }
            else
            {
                CityPlayerController.UIWantsKeyboard = true;
                CityPlayerController.UIWantsCursor = true;
                if (!active || PauseMenu.IsPaused) Close();
                else if (kb != null && Time.frameCount != _openedFrame)
                {
                    if (kb.escapeKey.wasPressedThisFrame) Close();
                    else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                    {
                        CoopSession.SendChat(_input.text);
                        Close();
                    }
                    else if (!_input.isFocused) DeviceUI.Focus(_input);
                }
            }

            _hint.enabled = active && CoopSession.IsMultiplayer && !_open;
            for (int i = 0; i < _lines.Count; i++)
            {
                var (text, time) = _lines[i];
                if (text == null) continue;
                float a = _open ? 1f : Mathf.Clamp01((LineSeconds - (now - time)) / 2f);
                var c = text.color;
                c.a = a;
                text.color = c;
            }
        }

        void Open()
        {
            _open = true;
            _openedFrame = Time.frameCount;
            _inputRoot.SetActive(true);
            _input.text = "";
            DeviceUI.Focus(_input);
            CityPlayerController.UIWantsKeyboard = true;
            CityPlayerController.UIWantsCursor = true;
        }

        void Close()
        {
            _open = false;
            _input.DeactivateInputField();
            _inputRoot.SetActive(false);
            Release();
        }

        static void Release()
        {
            if (PauseMenu.IsPaused) return;
            CityPlayerController.UIWantsKeyboard = false;
            CityPlayerController.UIWantsCursor = false;
        }
    }
}
