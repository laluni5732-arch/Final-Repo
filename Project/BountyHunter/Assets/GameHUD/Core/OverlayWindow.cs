using CyberpunkCity;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace GameHUD
{
    /// <summary>
    /// Base for full-screen game windows (city map, skills, dealership, garage terminal): builds a 1080p-scaled
    /// overlay canvas, frees the cursor and stops the player moving while it's open, optionally pauses the world
    /// (single player only), and closes on Esc / its own key. Only one is open at a time.
    /// Subclasses build their UI in <see cref="Build"/> and open with <c>OverlayWindow.Open&lt;MyWindow&gt;()</c>.
    /// </summary>
    public abstract class OverlayWindow : MonoBehaviour
    {
        public static OverlayWindow Current { get; private set; }
        public static bool IsOpen => Current != null;
        /// <summary>Frame the last window closed on (so the key press that closed it doesn't reopen it).</summary>
        public static int LastClosedFrame { get; private set; } = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Current = null; LastClosedFrame = -1; }

        /// <summary>Stop time while open (only when playing alone; co-op worlds keep running).</summary>
        protected virtual bool PauseWorld => false;
        /// <summary>This key closes the window too (e.g. M for the map).</summary>
        protected virtual GameAction? ToggleKey => null;
        /// <summary>The Interact key closes it (windows opened by talking to someone / using a terminal).</summary>
        protected virtual bool InteractCloses => false;
        protected virtual int SortingOrder => 62;

        protected RectTransform Screen { get; private set; }
        protected CanvasGroup Group { get; private set; }
        protected int OpenedFrame { get; private set; }
        protected bool Closing { get; private set; }
        /// <summary>0 → 1 as the window fades in (unscaled time).</summary>
        protected float Fade { get; private set; }

        float _prevTimeScale = 1f;
        bool _paused;
        PlayerHealth _health;

        /// <summary>Opens a window of type <typeparamref name="T"/> (closing any other one).</summary>
        public static T Open<T>() where T : OverlayWindow
        {
            if (Current != null) Current.Close();
            var go = new GameObject(typeof(T).Name, typeof(RectTransform)) { layer = 5 };
            var w = go.AddComponent<T>();
            w.Init();
            return w;
        }

        public static void CloseCurrent()
        {
            if (Current != null) Current.Close();
        }

        /// <summary>Is the game in a state where a window may open from a key press?</summary>
        public static bool CanOpenFromKey()
        {
            if (CityPlayerController.Active == null || CityPlayerController.UIWantsKeyboard || Keybinds.CaptureBusy) return false;
            if (Time.frameCount - LastClosedFrame <= 1) return false;
            return Time.timeScale > 0f || IsOpen;   // the pause menu has time stopped
        }

        void Init()
        {
            Current = this;
            OpenedFrame = Time.frameCount;
            EnsureEventSystem();
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            Screen = (RectTransform)transform;
            Group = gameObject.AddComponent<CanvasGroup>();
            Group.alpha = 0f;

            var hud = PlayerHUD.Active;
            if (hud != null && hud.InventoryOpen) hud.SetInventoryOpen(false, relockCursor: false);
            CityPlayerController.UIWantsCursor = true;
            CityPlayerController.UIWantsKeyboard = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (PauseWorld && CityNet.Role == CityNet.NetRole.Offline)
            {
                _prevTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
                Time.timeScale = 0f;
                _paused = true;
            }
            _health = CityPlayerController.Active != null ? CityPlayerController.Active.GetComponent<PlayerHealth>() : null;
            if (_health != null) _health.Died += Close;
            Build(Screen);
        }

        protected abstract void Build(RectTransform screen);

        /// <summary>Called right before the window goes away.</summary>
        protected virtual void OnClosing() { }

        public void Close()
        {
            if (Closing) return;
            Closing = true;
            try { OnClosing(); } catch (System.Exception e) { Debug.LogException(e); }
            Release();
            LastClosedFrame = Time.frameCount;
            Destroy(gameObject);
        }

        protected virtual void OnDestroy()
        {
            if (!Closing)
            {
                Closing = true;
                try { OnClosing(); } catch (System.Exception e) { Debug.LogException(e); }
                Release();
            }
        }

        void Release()
        {
            if (_health != null) _health.Died -= Close;
            if (_paused)
            {
                if (Time.timeScale == 0f) Time.timeScale = _prevTimeScale;
                _paused = false;
            }
            if (Current == this) Current = null;
            CityPlayerController.UIWantsCursor = false;
            CityPlayerController.UIWantsKeyboard = false;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (CityPlayerController.Active != null)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        protected virtual void Update()
        {
            if (Closing) return;
            if (Time.frameCount != OpenedFrame && ClosePressed()) { Close(); return; }
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.None;   // something else re-locked it
                Cursor.visible = true;
            }
            CityPlayerController.UIWantsCursor = true;
            CityPlayerController.UIWantsKeyboard = true;
            Fade = Mathf.MoveTowards(Fade, 1f, Time.unscaledDeltaTime * 8f);
            Group.alpha = Fade;
        }

        bool ClosePressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null || Keybinds.CaptureBusy) return false;
            if (kb.escapeKey.wasPressedThisFrame) return true;
            if (ToggleKey.HasValue && Keybinds.Down(ToggleKey.Value, allowMouse: false)) return true;
            if (InteractCloses && Keybinds.Down(GameAction.Interact, allowMouse: false)) return true;
#endif
            return false;
        }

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
    }
}
