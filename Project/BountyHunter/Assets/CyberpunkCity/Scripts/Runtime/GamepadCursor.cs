using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
#endif

namespace CyberpunkCity
{
    /// <summary>
    /// Makes every menu and window work on a controller without touching them: while something has the mouse
    /// cursor (main menu, pause, Options, the armband hologram, shops, the map...), the left stick moves an
    /// on-screen pointer, A clicks, X right-clicks, the right stick scrolls and B goes back (it presses Esc).
    /// MENU / OPTIONS presses Esc too (pause). The pointer is a virtual mouse the UI and every script that reads
    /// <c>Mouse.current</c> see; the real cursor is warped along so the two never disagree. Also reads the
    /// controller once per frame for <see cref="Keybinds"/>, rumbles on shots and hits, and recaptures the cursor
    /// when a controller player is back in the game with nothing open. Starts itself; nothing to set up.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GamepadCursor : MonoBehaviour
    {
        static GamepadCursor _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (_instance != null) return;
            var go = new GameObject("[Gamepad]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<GamepadCursor>();
        }

        /// <summary>The menu pointer is being driven by the controller right now.</summary>
        public static bool Active => _instance != null && _instance._driving;

        /// <summary>Where the controller pointer is (screen pixels).</summary>
        public static Vector2 Position => _instance != null ? _instance._pos : Vector2.zero;

#if ENABLE_INPUT_SYSTEM
        Mouse _pointer;               // the virtual mouse the pad drives
        Keyboard _padKeys;            // only made when the PC has no keyboard at all
        InputSystemUIInputModule _module;
        InputActionReference _modMove, _modSubmit, _modCancel;
        bool _modStripped;
#endif
        bool _driving, _left, _right, _escStart, _escB, _escSent;
        Vector2 _pos;
        float _scrollAcc;
        int _freeFrames;

        Canvas _canvas;
        RectTransform _ring;
        Image _ringImg;

        // rumble hooks
        CityPlayerController _hookedPc;
        GameHUD.PlayerHealth _health;
        GameHUD.HeldItemController _held;

        void OnDestroy()
        {
            Unhook();
            Keybinds.TickRumble(true);
#if ENABLE_INPUT_SYSTEM
            StripUi(false);
            if (_pointer != null && _pointer.added) { try { InputSystem.RemoveDevice(_pointer); } catch { } }
            if (_padKeys != null && _padKeys.added) { try { InputSystem.RemoveDevice(_padKeys); } catch { } }
#endif
            if (_instance == this) _instance = null;
        }

        void OnApplicationFocus(bool focus)
        {
            if (!focus) Keybinds.TickRumble(true);
        }

        void Update()
        {
            Keybinds.TickPad();
            Keybinds.TickRumble(Time.timeScale <= 0f);
            HookPlayer();
#if ENABLE_INPUT_SYSTEM
            var g = Gamepad.current;
            if (g == null)
            {
                if (_driving) StopDriving();
                if (_escSent) SendEsc(false);
                ShowRing(false);
                return;
            }

            bool mode = Keybinds.PadCursorMode && Application.isFocused;

            // Back / pause: MENU always presses Esc; B does in a menu (in the game it's Reload).
            if (Keybinds.PadDown(PadButton.Start)) _escStart = true;
            if (!Keybinds.PadHeld(PadButton.Start)) _escStart = false;
            if (Keybinds.PadDown(PadButton.B) && mode) _escB = true;
            if (!Keybinds.PadHeld(PadButton.B)) _escB = false;
            bool esc = _escStart || _escB;
            if (esc != _escSent) SendEsc(esc);

            if (mode) Drive(g);
            else if (_driving) StopDriving();
            ShowRing(_driving);

            RecaptureInGame();
#endif
        }

#if ENABLE_INPUT_SYSTEM
        // ================================================================== the pointer

        void Drive(Gamepad g)
        {
            var real = RealMouse();
            var pointer = EnsurePointer(real);
            if (pointer == null) return;
            if (!_driving)
            {
                _driving = true;
                _pos = real != null ? real.position.ReadValue() : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                _scrollAcc = 0f;
            }
            StripUi(true);

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float scale = Mathf.Max(0.5f, Screen.height / 1080f);

            // Left stick: a curve so small pushes are precise and a full push crosses the screen in about a second.
            var stick = Keybinds.PadLeftStickRaw;
            float mag = stick.magnitude;
            Vector2 delta = Vector2.zero;
            if (mag > 0.14f)
            {
                float t = Mathf.Clamp01((mag - 0.14f) / 0.82f);
                float speed = (90f + 1650f * Mathf.Pow(t, 2.2f)) * scale * Mathf.Clamp(Keybinds.PadCursorSpeed, 0.25f, 3f);
                if (OverUi()) speed *= 0.55f;   // a little stickiness over buttons
                delta = stick / mag * speed * dt;
            }
            var before = _pos;
            _pos += delta;
            _pos.x = Mathf.Clamp(_pos.x, 0f, Mathf.Max(1f, Screen.width - 1f));
            _pos.y = Mathf.Clamp(_pos.y, 0f, Mathf.Max(1f, Screen.height - 1f));
            delta = _pos - before;

            // Buttons: A = left click, X = right click (not while Options waits for a key to bind).
            bool capture = Keybinds.CaptureBusy;
            _left = !capture && Keybinds.PadHeld(PadButton.A);
            _right = !capture && Keybinds.PadHeld(PadButton.X);

            // Right stick: wheel notches, faster the further it's pushed.
            float scroll = 0f;
            float ry = Keybinds.PadRightStickRaw.y;
            if (Mathf.Abs(ry) > 0.25f)
            {
                float k = Mathf.Clamp01((Mathf.Abs(ry) - 0.25f) / 0.7f);
                _scrollAcc += Mathf.Lerp(3f, 16f, k * k) * dt;
                if (_scrollAcc >= 1f)
                {
                    _scrollAcc -= 1f;
                    scroll = Mathf.Sign(ry) * ScrollTick();
                }
            }
            else _scrollAcc = 0.999f;   // the first push scrolls at once

            var state = new MouseState { position = _pos, delta = delta, scroll = new Vector2(0f, scroll) };
            state = state.WithButton(MouseButton.Left, _left).WithButton(MouseButton.Right, _right);
            InputSystem.QueueStateEvent(pointer, state);
            pointer.MakeCurrent();

            // The real cursor follows, so nothing is left hovering where the mouse was.
            if (real != null && delta.sqrMagnitude > 0.0001f)
            {
                try { real.WarpCursorPosition(_pos); } catch { }
                Keybinds.MarkInjected();
            }
        }

        void StopDriving()
        {
            _driving = false;
            var pointer = _pointer;
            if (pointer != null && pointer.added && (_left || _right))
                InputSystem.QueueStateEvent(pointer, new MouseState { position = _pos });
            _left = _right = false;
            StripUi(false);
            var real = RealMouse();
            if (real != null) real.MakeCurrent();
        }

        Mouse RealMouse()
        {
            foreach (var d in InputSystem.devices)
                if (d is Mouse m && m.added && !Keybinds.IsPointerMouse(m)) return m;
            return null;
        }

        Mouse EnsurePointer(Mouse real)
        {
            if (_pointer != null && _pointer.added) return _pointer;
            _pointer = null;
            foreach (var d in InputSystem.devices)
                if (d is Mouse m && Keybinds.IsPointerMouse(m)) { _pointer = m; break; }
            if (_pointer == null)
            {
                try { _pointer = InputSystem.AddDevice<Mouse>(Keybinds.GamepadCursorMouseName); }
                catch (Exception e) { Debug.LogException(e); return null; }
                if (real != null) real.MakeCurrent();   // adding a device makes it "current"
            }
            return _pointer;
        }

        bool OverUi()
        {
            var es = EventSystem.current;
            return es != null && es.IsPointerOverGameObject();
        }

        /// <summary>
        /// The UI's own controller navigation (stick moves the selection, A submits) would fight the pointer and
        /// press buttons twice, so it's switched off while the pointer is in use and given back after.
        /// </summary>
        void StripUi(bool strip)
        {
            var es = EventSystem.current;
            InputSystemUIInputModule mod = null;
            if (es != null)
            {
                mod = es.currentInputModule as InputSystemUIInputModule;
                if (mod == null) mod = es.GetComponent<InputSystemUIInputModule>();
            }
            if (mod != _module)
            {
                if (_module != null && _modStripped) RestoreUi(_module);
                _module = mod;
                _modStripped = false;
            }
            if (_module == null) return;
            if (strip && !_modStripped)
            {
                _modMove = _module.move;
                _modSubmit = _module.submit;
                _modCancel = _module.cancel;
                _module.move = null;
                _module.submit = null;
                _module.cancel = null;
                _modStripped = true;
            }
            else if (!strip && _modStripped) RestoreUi(_module);
        }

        void RestoreUi(InputSystemUIInputModule mod)
        {
            if (mod != null)
            {
                mod.move = _modMove;
                mod.submit = _modSubmit;
                mod.cancel = _modCancel;
            }
            _modStripped = false;
        }

        static float _tick = -1f;

        /// <summary>One mouse-wheel notch in the Input System's units (120 on some platforms, 1 on others).</summary>
        static float ScrollTick()
        {
            if (_tick > 0f) return _tick;
            float v = 0f;
            try
            {
                const BindingFlags F = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
                var t = typeof(InputSystem);
                var p = t.GetProperty("scrollWheelDeltaPerTick", F);
                if (p != null) v = Convert.ToSingle(p.GetValue(null));
                else
                {
                    var f = t.GetField("scrollWheelDeltaPerTick", F);
                    if (f != null) v = Convert.ToSingle(f.GetValue(null));
                }
            }
            catch { }
            _tick = v > 0f ? v : 1f;
            return _tick;
        }

        // ================================================================== Esc (B in menus, MENU anywhere)

        void SendEsc(bool down)
        {
            _escSent = down;
            var kb = Keyboard.current;
            if (kb == null)
            {
                if (!down) return;
                try { _padKeys = InputSystem.AddDevice<Keyboard>("GamepadKeys"); } catch (Exception e) { Debug.LogException(e); return; }
                kb = _padKeys;
            }
            var st = new KeyboardState();
            foreach (var k in kb.allKeys)
                if (k != null && k.keyCode != Key.Escape && k.isPressed) st.Set(k.keyCode, true);   // keep keys already held
            if (down) st.Set(Key.Escape, true);
            InputSystem.QueueStateEvent(kb, st);
            Keybinds.MarkInjected();
        }

        // ================================================================== back in the game

        /// <summary>
        /// A window closed with B (Esc) leaves the cursor free with nothing open: on a controller there's no
        /// mouse click to take it back, so the game does it after a couple of frames.
        /// </summary>
        void RecaptureInGame()
        {
            bool free = Keybinds.UsingGamepad && CityPlayerController.Active != null && Cursor.lockState != CursorLockMode.Locked
                        && !CityPlayerController.UIWantsCursor && !CityPlayerController.UIWantsKeyboard
                        && Time.timeScale > 0f && Application.isFocused && !Keybinds.CaptureBusy;
            _freeFrames = free ? _freeFrames + 1 : 0;
            if (_freeFrames < 3) return;
            _freeFrames = 0;
            if (_driving) StopDriving();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
#endif

        // ================================================================== the pointer graphic

        void ShowRing(bool on)
        {
            if (!on)
            {
                if (_canvas != null && _canvas.enabled) _canvas.enabled = false;
                return;
            }
            if (_canvas == null) BuildRing();
            if (!_canvas.enabled) _canvas.enabled = true;
            float size = 34f * Mathf.Max(0.6f, Screen.height / 1080f);
            _ring.sizeDelta = new Vector2(size, size);
            _ring.anchoredPosition = _pos;
            _ring.localScale = Vector3.one * (_left || _right ? 0.8f : 1f);
            _ringImg.color = GameHUD.HUDTheme.Accent;
        }

        void BuildRing()
        {
            var go = new GameObject("Gamepad Pointer", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 32767;
            _canvas.pixelPerfect = false;
            var rgo = new GameObject("Ring", typeof(RectTransform));
            _ring = (RectTransform)rgo.transform;
            _ring.SetParent(go.transform, false);
            _ring.anchorMin = _ring.anchorMax = Vector2.zero;
            _ring.pivot = new Vector2(0.5f, 0.5f);
            _ringImg = rgo.AddComponent<Image>();
            _ringImg.sprite = RingSprite();
            _ringImg.raycastTarget = false;
        }

        static Sprite _ringSprite;

        /// <summary>A bright ring with a dark edge and a centre dot (readable on any background).</summary>
        static Sprite RingSprite()
        {
            if (_ringSprite != null) return _ringSprite;
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Gamepad Pointer" };
            var px = new Color32[N * N];
            float c = (N - 1) * 0.5f;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 24f) / 3.2f);       // bright ring
                    float edge = Mathf.Clamp01(1f - Mathf.Abs(d - 24f) / 6.5f);       // dark halo around it
                    float dot = Mathf.Clamp01(5f - d);                                  // centre dot (hot spot)
                    float dotEdge = Mathf.Clamp01(7.5f - d);
                    float bright = Mathf.Max(ring, dot);
                    float a = Mathf.Max(bright, Mathf.Max(edge, dotEdge) * 0.75f);
                    float v = a > 0f ? bright / a : 0f;   // white where bright, black in the halo
                    px[y * N + x] = new Color32((byte)(v * 255), (byte)(v * 255), (byte)(v * 255), (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _ringSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
            return _ringSprite;
        }

        // ================================================================== rumble

        void HookPlayer()
        {
            var pc = CityPlayerController.Active;
            if (pc == _hookedPc) return;
            Unhook();
            _hookedPc = pc;
            if (pc == null) return;
            _health = pc.GetComponentInChildren<GameHUD.PlayerHealth>();
            _held = pc.GetComponentInChildren<GameHUD.HeldItemController>();
            if (_health != null) _health.Damaged += OnDamaged;
            if (_held != null) _held.Fired += OnFired;
        }

        void Unhook()
        {
            if (_health != null) _health.Damaged -= OnDamaged;
            if (_held != null) _held.Fired -= OnFired;
            _health = null;
            _held = null;
            _hookedPc = null;
        }

        static void OnDamaged(float amount)
        {
            float k = Mathf.Clamp01(amount / 40f);
            Keybinds.Rumble(0.25f + 0.55f * k, 0.15f + 0.5f * k, 0.12f + 0.2f * k);
        }

        static void OnFired() => Keybinds.Rumble(0.12f, 0.32f, 0.07f);
    }
}
