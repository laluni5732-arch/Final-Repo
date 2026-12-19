using System.Collections.Generic;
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
    /// Drop this on the player. It adds PlayerHealth, PlayerInventory and HeldItemController, and builds the HUD:
    /// the quarter-segment health bar (bottom-left) sitting right above the hotbar, the inventory window with its
    /// backpack section (Tab / I), toasts and hit markers.
    /// Controls: 1-9 / mouse wheel select, LMB use, R reload, Q drop, Tab or I inventory.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerHealth), typeof(PlayerInventory), typeof(HeldItemController))]
    public class PlayerHUD : MonoBehaviour
    {
        [Header("Layout (pixels at 1920x1080)")]
        public float margin = 28f;
        public float slotSize = 60f;
        public float slotGap = 6f;
        [Tooltip("Space between the top of the hotbar and the health bar.")]
        public float healthBarGap = 16f;

        [Header("Misc")]
        public int canvasSortingOrder = 50;

        public static PlayerHUD Active { get; private set; }
        public bool InventoryOpen { get; private set; }

        PlayerHealth _health;
        PlayerInventory _inv;
        HeldItemController _held;
        CityPlayerController _pc;
        Canvas _canvas;
        RectTransform _screen;
        InventoryUIContext _ctx;
        InventoryUI _inventoryUI;
        HotbarUI _hotbar;
        CanvasGroup _hotbarGroup;
        HealthBarUI _healthUI;
        CompassHUD _compass;
        InfoHUD _info;
        QuestTrackerHUD _quests;
        float _driveBlend;

        readonly List<(Text text, float born)> _toasts = new List<(Text, float)>();
        RectTransform _toastRoot;
        Image[] _hitLines;
        float _hitT;
        Color _hitColor;

        void Awake()
        {
            _health = GetComponent<PlayerHealth>();
            _inv = GetComponent<PlayerInventory>();
            _held = GetComponent<HeldItemController>();
            _pc = GetComponent<CityPlayerController>();
        }

        void Start()
        {
            BuildUI();
            HUDMessages.Posted += OnToast;
            _held.HitConfirmed += OnHit;
            _health.Died += OnDied;
        }

        void OnEnable()
        {
            Active = this;
            if (_canvas != null) _canvas.gameObject.SetActive(true);
        }

        void OnDisable()
        {
            if (InventoryOpen) SetInventoryOpen(false, relockCursor: false);
            CityPlayerController.UIWantsCursor = false;
            if (_canvas != null) _canvas.gameObject.SetActive(false);   // e.g. hidden while the player is switched off
            if (Active == this) Active = null;
        }

        void OnDestroy()
        {
            HUDMessages.Posted -= OnToast;
            if (_held != null) _held.HitConfirmed -= OnHit;
            if (_health != null) _health.Died -= OnDied;
            if (_canvas != null) Destroy(_canvas.gameObject);
        }

        // ------------------------------------------------------------------ building

        void BuildUI()
        {
            EnsureEventSystem();

            var go = new GameObject("Game HUD", typeof(RectTransform)) { layer = 5 };
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = canvasSortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            GameHUD.UIAccess.MarkHud(scaler);   // HUD Size scales it
            go.AddComponent<GraphicRaycaster>();
            _screen = (RectTransform)go.transform;

            _ctx = new InventoryUIContext(_inv, _screen);

            // Bottom-left cluster: hotbar on the bottom, health bar right above it.
            var cluster = HUDTheme.Rect("Bottom Left", _screen).Place(Vector2.zero, Vector2.zero, new Vector2(margin, margin), new Vector2(10f, 10f));
            var hotbar = HotbarUI.Build(cluster, _ctx, _inv, _held, slotSize, slotGap);
            var health = HealthBarUI.Build(cluster, _screen, _health, new Vector2(0f, slotSize + healthBarGap), hotbar.Width);
            _hotbar = hotbar;
            _hotbarGroup = hotbar.gameObject.AddComponent<CanvasGroup>();
            _healthUI = health;

            _inventoryUI = InventoryUI.Build(_screen, _ctx, _inv, slotSize, slotGap);

            // Car dashboard (bottom-right) and the aiming overlays (crosshair, scope view).
            VehicleHUD.Build(_screen);
            var aim = AimHUD.Build(_screen, _held, _health);

            BuildToasts();
            BuildHitMarker();

            // Heading strip (top middle), wallet + event feed (right column), hit-direction arcs (round the crosshair).
            _compass = CompassHUD.Build(_screen, _pc);
            _info = InfoHUD.Build(_screen);
            _quests = QuestTrackerHUD.Build(_screen);
            DamageIndicatorHUD.Build(_screen, _health, _pc);

            // Draw order: vignette < scope view < inventory dim < HUD cluster < inventory window < overlays < death screen.
            _inventoryUI.Dim.SetAsFirstSibling();
            aim.ScopeRoot.SetAsFirstSibling();
            health.Vignette.SetAsFirstSibling();
            health.DeathScreen.SetAsLastSibling();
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

        void BuildToasts()
        {
            _toastRoot = HUDTheme.Rect("Toasts", _screen).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(700f, 200f));
        }

        void BuildHitMarker()
        {
            var root = HUDTheme.Rect("Hit Marker", _screen).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
            _hitLines = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                float a = 45f + i * 90f;
                var img = HUDTheme.Img("Line", root, null, Color.clear);
                var dir = Quaternion.Euler(0f, 0f, a) * Vector3.right;
                img.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), (Vector2)(dir * 13f), new Vector2(10f, 2.5f));
                img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, a);
                _hitLines[i] = img;
            }
        }

        // ------------------------------------------------------------------ input

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            // The laptop / armband hologram (or any other UI with text input) has the keyboard and mouse wheel.
            var kb = CityPlayerController.UIWantsKeyboard ? null : Keyboard.current;
            var mouse = CityPlayerController.UIWantsKeyboard ? null : Mouse.current;
            if (kb != null)
            {
                if (Keybinds.Down(GameAction.Inventory) && _health.IsAlive)
                    SetInventoryOpen(!InventoryOpen);
                else if (InventoryOpen && kb.escapeKey.wasPressedThisFrame)
                    SetInventoryOpen(false, relockCursor: false);   // Esc also frees the cursor, like the player controller
            }

            if (!InventoryOpen && _health.IsAlive)
            {
                if (kb != null)
                    for (int i = 0; i < _inv.Hotbar.Size; i++)
                    {
                        var key = i == 9 ? Key.Digit0 : Key.Digit1 + i;
                        if (kb[key].wasPressedThisFrame) _inv.Select(i);
                    }
                if (mouse != null)
                {
                    float wheel = mouse.scroll.ReadValue().y;
                    if (wheel > 0.01f) _inv.SelectPrevious();
                    else if (wheel < -0.01f) _inv.SelectNext();
                }
                // Controller: LB / RB step through the hotbar (not at the wheel, where RB is the handbrake).
                var pcNow = CityPlayerController.Active;
                if (!CityPlayerController.UIWantsKeyboard && (pcNow == null || !pcNow.IsDriving))
                {
                    if (Keybinds.PadPressed(PadButton.LB)) _inv.SelectPrevious();
                    else if (Keybinds.PadPressed(PadButton.RB)) _inv.SelectNext();
                }
            }
#endif
            if (InventoryOpen && Cursor.lockState == CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.None;   // something else re-locked it
                Cursor.visible = true;
            }
            UpdateOverlays(Time.unscaledDeltaTime);
        }

        public void SetInventoryOpen(bool open, bool relockCursor = true)
        {
            if (_inventoryUI == null) return;
            InventoryOpen = open;
            _inventoryUI.SetOpen(open);
            CityPlayerController.UIWantsCursor = open;
            if (open)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (relockCursor)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        void OnDied()
        {
            if (InventoryOpen) SetInventoryOpen(false);
        }

        // ------------------------------------------------------------------ overlays

        void OnToast(string message, Color color)
        {
            if (_toastRoot == null) return;
            var t = HUDTheme.Label("Toast", _toastRoot, message, 18, color, TextAnchor.UpperCenter, FontStyle.Bold);
            t.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(700f, 26f));
            HUDTheme.AddShadow(t, 2f);
            _toasts.Insert(0, (t, Time.unscaledTime));
            while (_toasts.Count > 4)
            {
                Destroy(_toasts[_toasts.Count - 1].text.gameObject);
                _toasts.RemoveAt(_toasts.Count - 1);
            }
        }

        void OnHit(bool killed)
        {
            _hitT = 1f;
            _hitColor = killed ? HUDTheme.Hot : Color.white;
            HUDAudio.Play(HUDAudio.UIClick, killed ? 0.9f : 0.5f, killed ? 0.6f : 1.6f);
        }

        void UpdateOverlays(float dt)
        {
            float now = Time.unscaledTime;

            // At the wheel your hands are busy: the hotbar steps aside (the health bar drops into its place) so the
            // dashboard has the screen. Passengers keep it: they can use their weapons.
            if (_pc == null) _pc = GetComponent<CityPlayerController>();
            bool driving = _pc != null && _pc.IsDriving;
            _driveBlend = Mathf.MoveTowards(_driveBlend, driving ? 1f : 0f, dt * 5f);
            if (_hotbarGroup != null)
            {
                _hotbarGroup.alpha = 1f - _driveBlend;
                _hotbarGroup.blocksRaycasts = _driveBlend < 0.5f;
            }
            if (_healthUI != null)
                _healthUI.BasePosition = new Vector2(0f, Mathf.Lerp(slotSize + healthBarGap, 0f, Mathf.SmoothStep(0f, 1f, _driveBlend)));
            // Toasts sit just under the crosshair, or below the inventory window while it is open.
            float toastY = InventoryOpen && _inventoryUI != null
                ? _inventoryUI.Panel.anchoredPosition.y - _inventoryUI.Panel.sizeDelta.y * 0.5f - 14f
                : -70f;
            _toastRoot.anchoredPosition = new Vector2(0f, Mathf.Lerp(_toastRoot.anchoredPosition.y, toastY, dt * 12f));
            for (int i = _toasts.Count - 1; i >= 0; i--)
            {
                var (text, born) = _toasts[i];
                float age = now - born;
                if (age > 2.6f) { Destroy(text.gameObject); _toasts.RemoveAt(i); continue; }
                var target = new Vector2(0f, -i * 26f);
                var rt = text.rectTransform;
                rt.anchoredPosition = Vector2.Lerp(rt.anchoredPosition, target, dt * 14f);
                var c = text.color;
                c.a = Mathf.Clamp01((2.6f - age) / 0.5f) * Mathf.Clamp01(age / 0.08f);
                text.color = c;
            }

            // The compass and the info column step aside for full-screen windows, the inventory and the death screen.
            bool covered = OverlayWindow.IsOpen || CityPlayerController.UIWantsKeyboard || InventoryOpen || !_health.IsAlive;
            if (_compass != null) _compass.Alpha = Mathf.MoveTowards(_compass.Alpha, covered ? 0f : 1f, dt * 5f);
            if (_info != null) _info.Alpha = Mathf.MoveTowards(_info.Alpha, covered ? 0f : 1f, dt * 5f);
            if (_quests != null) _quests.Alpha = Mathf.MoveTowards(_quests.Alpha, covered ? 0f : 1f, dt * 5f);

            if (_hitLines != null)
            {
                _hitT = Mathf.MoveTowards(_hitT, 0f, dt * 5f);
                var c = _hitColor.WithAlpha(_hitT);
                foreach (var l in _hitLines) l.color = c;
            }

        }
    }
}
