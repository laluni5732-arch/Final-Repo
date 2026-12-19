using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace Shop
{
    /// <summary>
    /// Talking to a <see cref="Shopkeeper"/>: their line at the bottom of the screen (typed out) and four replies:
    /// browse the stock (opens the <see cref="ShopWindow"/>), ask what's good, ask about work, or leave.
    /// Click a reply or press 1-4. Esc or the Interact key leaves. When you close the shop window they react
    /// to whether you bought anything.
    /// </summary>
    public class ShopDialog : MonoBehaviour
    {
        public static ShopDialog Current { get; private set; }
        public static int LastClosedFrame { get; private set; } = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Current = null;
            LastClosedFrame = -1;
            _watch = null;
        }

        public Shopkeeper Keeper { get; private set; }

        const float W = 1000f, H = 318f;
        RectTransform _panel;
        CanvasGroup _group;
        Text _line;
        readonly List<Button> _options = new List<Button>();
        string _full = "";
        float _shown, _fade, _closeAt = -1f;
        int _openedFrame;
        bool _closing;

        // The shop window opened from a conversation: who to thank when it closes.
        static (Shopkeeper keeper, ShopCatalog catalog, int bought)? _watch;

        public static ShopDialog Open(Shopkeeper keeper)
        {
            if (keeper == null || keeper.Profile == null) return null;
            if (Current != null) Current.Close();
            var go = new GameObject("Shop Dialog", typeof(RectTransform)) { layer = 5 };
            var d = go.AddComponent<ShopDialog>();
            d.Keeper = keeper;
            d._openedFrame = Time.frameCount;
            Current = d;
            d.Build();
            d.Capture(true);
            d.Say(keeper.NextGreeting());
            return d;
        }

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

        // ================================================================== replies

        void Browse()
        {
            var keeper = Keeper;
            var catalog = keeper.Profile.catalog;
            Close();
            if (ShopWindow.Open(catalog, PlayerInventory.Local) == null) return;
            _watch = (keeper, catalog, 0);
            ShopService.Purchased -= OnPurchased;
            ShopService.Purchased += OnPurchased;
            ShopWindow.Closed -= OnShopClosed;
            ShopWindow.Closed += OnShopClosed;
        }

        static void OnPurchased(ShopCatalog catalog, ShopCatalog.Entry entry, int quantity, long total)
        {
            if (_watch.HasValue && _watch.Value.catalog == catalog)
                _watch = (_watch.Value.keeper, catalog, _watch.Value.bought + quantity);
        }

        static void OnShopClosed(ShopCatalog catalog)
        {
            ShopService.Purchased -= OnPurchased;
            ShopWindow.Closed -= OnShopClosed;
            if (!_watch.HasValue) return;
            var (keeper, cat, bought) = _watch.Value;
            _watch = null;
            if (keeper == null || cat != catalog) return;
            string line = bought > 0 ? keeper.Pick(keeper.Profile.thanks) : ShopDirectory.NoSaleLine(Time.frameCount);
            HUDMessages.Show(keeper.Profile.keeperName + ": " + line, keeper.Profile.accent);
            Voices.Voice.Say(keeper.Voice, line, keeper.Mouth);
        }

        void WhatsGood()
        {
            // The pitch names an item and its price; the voice says the fixed line that goes with it.
            var (text, spoken) = Keeper.Profile.RandomPitch();
            Say(text, spoken);
        }

        void AskWork() => Say(Keeper.Pick(Keeper.Profile.work));

        void Leave()
        {
            Say(Keeper.Pick(Keeper.Profile.farewells));
            foreach (var b in _options) b.interactable = false;
            _closeAt = Time.unscaledTime + 1.3f;
        }

        Voices.VoiceLine _voice;

        /// <summary>Their next line (typed out). <paramref name="spoken"/> is read aloud instead when the line has a changing part.</summary>
        void Say(string line, string spoken = null)
        {
            _full = line ?? "";
            _shown = 0f;
            _line.text = "";
            _voice?.Stop();
            _voice = Keeper != null ? Voices.Voice.Say(Keeper.Voice, _full, Keeper.Mouth, spoken) : null;
        }

        // ================================================================== per frame

        void Update()
        {
            if (_closing) return;
            var inv = PlayerInventory.Local;
            var health = inv != null ? inv.GetComponent<PlayerHealth>() : null;
            if (Keeper == null || inv == null || (health != null && !health.IsAlive) || DeviceScreen.IsOpen || ShopWindow.IsOpen)
            {
                Close();
                return;
            }
            float dt = Time.unscaledDeltaTime;
            _fade = Mathf.MoveTowards(_fade, 1f, dt * 7f);
            _group.alpha = _fade;
            _panel.anchoredPosition = new Vector2(0f, Mathf.Lerp(110f, 130f, 1f - (1f - _fade) * (1f - _fade)));

            if (_shown < _full.Length)
            {
                int before = (int)_shown;
                _shown = Mathf.Min(_full.Length, _shown + dt * 48f);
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
                if (kb[key].wasPressedThisFrame || kb[(Key)((int)Key.Numpad1 + i)].wasPressedThisFrame) { _options[i].onClick.Invoke(); return; }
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
                WeaponViewmodel.Lowered = true;   // weapon down while you talk, so it doesn't hide them
                return;
            }
            WeaponViewmodel.Lowered = false;
            if (ShopWindow.IsOpen || DeviceScreen.IsOpen) return;   // they own the input now
            CityPlayerController.UIWantsCursor = false;
            CityPlayerController.UIWantsKeyboard = false;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (CityPlayerController.Active != null) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }

        // ================================================================== layout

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
            canvas.sortingOrder = 58;   // above the HUD, below the shop window
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            var screen = (RectTransform)transform;
            var p = Keeper.Profile;
            var accent = p.accent.WithAlpha(1f);

            // Soft vignette at the bottom so the text reads over the shop, the keeper stays visible.
            var shade = HUDTheme.Img("Shade", screen, DeviceUI.GradientV, new Color(0f, 0f, 0f, 0.75f), raycast: true);
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
            shade.rectTransform.localScale = new Vector3(1f, -1f, 1f);

            _panel = HUDTheme.Img("Dialog", screen, HUDTheme.Panel, HUDTheme.PanelBg.WithAlpha(0.94f), raycast: true).rectTransform
                .Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(W, H));
            _group = _panel.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            HUDTheme.Img("Frame", _panel, HUDTheme.Frame, accent.WithAlpha(0.45f)).rectTransform.Fill();
            HUDTheme.Img("Top Accent", _panel, null, accent).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -1f), new Vector2(180f, 3f));

            // Name plate: initial badge, name, role and shop.
            var badge = HUDTheme.Img("Badge", _panel, DeviceUI.Circle, accent.WithAlpha(0.9f)).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -22f), new Vector2(56f, 56f));
            var initial = DeviceUI.Text(badge, p.keeperName.Substring(0, 1).ToUpperInvariant(), DeviceFonts.Heavy, 28, new Color(0.02f, 0.03f, 0.05f), TextAnchor.MiddleCenter);
            initial.rectTransform.FillParent();
            var name = DeviceUI.Text(_panel, p.keeperName.ToUpperInvariant(), DeviceFonts.Display, 26, Color.white, TextAnchor.UpperLeft, false, "Name");
            name.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(98f, -22f), new Vector2(600f, 32f));
            DeviceUI.AddGlow(name, accent, 0.4f);
            var role = DeviceUI.Text(_panel, DeviceUI.Track(p.keeperTitle.ToUpperInvariant()) + "   //   " + p.shopName, DeviceFonts.BodyBold, 18, accent, TextAnchor.UpperLeft, false, "Role");
            role.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(98f, -56f), new Vector2(820f, 24f));

            // Their line.
            _line = DeviceUI.Text(_panel, "", DeviceFonts.Body, 25, HUDTheme.TextMain, TextAnchor.UpperLeft, true, "Line");
            _line.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -96f), new Vector2(W - 60f, 70f));
            _line.lineSpacing = 1.05f;

            // Replies: a 2 x 2 grid.
            var replies = new (string text, Action act)[]
            {
                ("Show me what you've got.", Browse),
                ("What's good today?", WhatsGood),
                ("Any work around here?", AskWork),
                ("See you around.", Leave),
            };
            float bw = (W - 60f - 16f) * 0.5f, bh = 46f;
            for (int i = 0; i < replies.Length; i++)
            {
                int col = i % 2, row = i / 2;
                var (text, act) = replies[i];
                var btn = DeviceUI.Button(_panel, (i + 1) + "    " + text, ButtonLook.Outline(accent, new Color(0.02f, 0.03f, 0.05f)), () => act(), DeviceFonts.BodyBold, 21, "Reply " + (i + 1));
                var rt = (RectTransform)btn.transform;
                rt.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f + col * (bw + 16f), 22f + (1 - row) * (bh + 12f)), new Vector2(bw, bh));
                var label = btn.GetComponentInChildren<Text>();
                if (label != null) label.alignment = TextAnchor.MiddleLeft;
                _options.Add(btn);
            }
        }
    }
}
