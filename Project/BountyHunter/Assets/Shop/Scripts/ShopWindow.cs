using System;
using System.Collections.Generic;
using System.Text;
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
using Tab = Shop.ShopCatalog.ShopTab;

namespace Shop
{
    /// <summary>
    /// The shop screen: tabs (All / Ammo / Health / Weapons / Gear), the item list, and a details panel with a
    /// quantity picker and a BUY button. The header shows the player's VaultLine balance. Buying takes the money
    /// from the bank and puts the items straight into the inventory (see <see cref="ShopService"/>).
    /// While it is open the cursor is free and the player can't move. E or Esc closes it.
    /// Open it from anywhere: <c>ShopWindow.Open(myCatalog)</c> (null = the default catalog).
    /// </summary>
    public class ShopWindow : MonoBehaviour
    {
        public static ShopWindow Current { get; private set; }
        public static bool IsOpen => Current != null;
        /// <summary>Frame the last shop window closed on (so the E press that closed it doesn't reopen it).</summary>
        public static int LastClosedFrame { get; private set; } = -1;

        /// <summary>A shop window closed (its catalog). Shopkeepers react to what you did.</summary>
        public static event Action<ShopCatalog> Closed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Current = null;
            LastClosedFrame = -1;
            Closed = null;
        }

        const float W = 1240f, H = 740f, Pad = 28f, HeaderH = 96f, TabsY = 106f, TabsH = 40f, BodyY = 162f, FooterH = 50f;
        const float ListW = 720f, Gap = 24f, DetailW = W - Pad * 2f - ListW - Gap, BodyH = H - BodyY - FooterH;
        const int MaxQuantity = 99;

        static readonly Vector2 TL = new Vector2(0f, 1f), TR = new Vector2(1f, 1f), BL = Vector2.zero, Mid = new Vector2(0.5f, 0.5f);
        static readonly Color Ink = new Color(0.03f, 0.035f, 0.05f, 1f);
        static readonly Color DetailBg = new Color(0.045f, 0.058f, 0.085f, 1f);

        ShopCatalog _catalog;
        PlayerInventory _inv;
        PlayerHealth _health;
        Color _accent;
        int _openedFrame;
        bool _closing;
        float _fade, _punch, _statusT;

        RectTransform _panel, _listContent, _detail;
        CanvasGroup _group;
        ScrollRect _scroll;
        Text _account, _balance, _status;
        Button _signIn;

        sealed class TabView { public Tab tab; public Text label; public Image underline; }
        sealed class RowView { public ShopCatalog.Entry entry; public Image frame, icon, lockIcon; public Text name, sub, price, lockText; }
        readonly List<TabView> _tabs = new List<TabView>();
        readonly List<RowView> _rows = new List<RowView>();
        Tab _tab;
        ShopCatalog.Entry _selected;
        int _qty = 1;

        // Details panel
        GameObject _detailBody;
        Text _detailEmpty, _dName, _dRarity, _dOwned, _dDesc, _dStats, _dQty, _dUnits, _dTotal, _buyLabel;
        Image _dIcon, _dGlow, _dIconFrame, _dLock;

        static Sprite _lockSprite;

        /// <summary>A small white padlock (tinted where it's used) for level-locked items.</summary>
        static Sprite LockSprite
        {
            get
            {
                if (_lockSprite != null) return _lockSprite;
                const int W = 40, H = 44;
                var px = new Color[W * H];
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float fx = x + 0.5f, fy = y + 0.5f, a = 0f;
                        // Body: rounded rectangle, a keyhole cut in it.
                        float bx = Mathf.Max(Mathf.Abs(fx - 20f) - 13f, 0f), by = Mathf.Max(Mathf.Abs(fy - 13f) - 9f, 0f);
                        float body = Mathf.Sqrt(bx * bx + by * by) - 4f;
                        float hole = Mathf.Min(new Vector2(fx - 20f, fy - 15.5f).magnitude - 3.2f, Mathf.Max(Mathf.Abs(fx - 20f) - 1.4f, Mathf.Abs(fy - 10f) - 4f));
                        a = Mathf.Max(a, Mathf.Clamp01(0.5f - body) * Mathf.Clamp01(hole + 0.5f));
                        // Shackle: half ring above the body, legs down into it.
                        float r = new Vector2(fx - 20f, Mathf.Max(fy - 29f, 0f)).magnitude;
                        float ring = Mathf.Abs(r - 9f) - 2.6f;
                        if (fy > 20f) a = Mathf.Max(a, Mathf.Clamp01(0.5f - ring));
                        px[y * W + x] = new Color(1f, 1f, 1f, a);
                    }
                var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "Shop Lock", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                tex.SetPixels(px);
                tex.Apply(false, true);
                _lockSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
                _lockSprite.hideFlags = HideFlags.DontSave;
                return _lockSprite;
            }
        }
        Button _buy;

        // ================================================================== open / close

        /// <summary>Opens the shop for <paramref name="catalog"/> (null = <see cref="ShopCatalog.Default"/>).</summary>
        public static ShopWindow Open(ShopCatalog catalog = null, PlayerInventory inventory = null)
        {
            if (catalog == null) catalog = ShopCatalog.Default;
            if (inventory == null) inventory = PlayerInventory.Local;
            if (catalog == null || inventory == null) return null;
            if (DeviceScreen.IsOpen) DeviceScreen.CloseCurrent();
            if (Current != null) Current.Close();

            var go = new GameObject("Shop Window", typeof(RectTransform)) { layer = 5 };
            var w = go.AddComponent<ShopWindow>();
            w._catalog = catalog;
            w._inv = inventory;
            w._health = inventory.GetComponent<PlayerHealth>();
            w._accent = catalog.accent.WithAlpha(1f);
            w._openedFrame = Time.frameCount;
            Current = w;
            w.Build();
            w.CaptureInput(true);
            NetAccounts.DataChanged += w.OnAccountChanged;
            NetAccounts.SessionChanged += w.OnAccountChanged;
            DeviceScreen.Opened += w.OnDeviceOpened;
            if (w._health != null) w._health.Died += w.Close;
            return w;
        }

        public static void CloseCurrent()
        {
            if (Current != null) Current.Close();
        }

        public void Close()
        {
            if (_closing) return;
            _closing = true;
            Cleanup();
            LastClosedFrame = Time.frameCount;
            Destroy(gameObject);
            Closed?.Invoke(_catalog);
        }

        void OnDestroy()
        {
            if (_closing) return;
            _closing = true;
            Cleanup();
        }

        void Cleanup()
        {
            NetAccounts.DataChanged -= OnAccountChanged;
            NetAccounts.SessionChanged -= OnAccountChanged;
            DeviceScreen.Opened -= OnDeviceOpened;
            if (_health != null) _health.Died -= Close;
            CaptureInput(false);
            if (Current == this) Current = null;
        }

        void CaptureInput(bool on)
        {
            if (on)
            {
                var hud = PlayerHUD.Active;
                if (hud != null && hud.InventoryOpen) hud.SetInventoryOpen(false, relockCursor: false);
                CityPlayerController.UIWantsCursor = true;
                CityPlayerController.UIWantsKeyboard = true;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                return;
            }
            if (DeviceScreen.IsOpen) return;   // handing over to the armband / laptop: it owns the input now
            CityPlayerController.UIWantsCursor = false;
            CityPlayerController.UIWantsKeyboard = false;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (CityPlayerController.Active != null)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        void OnDeviceOpened(DeviceScreen _) => Close();

        void OnAccountChanged()
        {
            if (_closing) return;
            RefreshHeader();
            RefreshRows();
            RefreshDetail();
        }

        /// <summary>Not signed in: hand over to the armband's bank app, where the player can log in or sign up.</summary>
        void OpenBankApp()
        {
            Close();
            Armband.Open("Bank");
        }

        // ================================================================== update

        void Update()
        {
            if (_closing) return;
            if (_inv == null || (_health != null && !_health.IsAlive)) { Close(); return; }
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && Time.frameCount != _openedFrame && (kb.escapeKey.wasPressedThisFrame || Keybinds.Down(GameAction.Interact, allowMouse: false)))
            {
                Close();
                return;
            }
#endif
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.None;   // something else re-locked it
                Cursor.visible = true;
            }

            float dt = Time.unscaledDeltaTime;
            _fade = Mathf.MoveTowards(_fade, 1f, dt * 8f);
            _group.alpha = _fade;
            _panel.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, _fade);
            _punch = Mathf.MoveTowards(_punch, 0f, dt * 4f);
            _balance.rectTransform.localScale = Vector3.one * (1f + 0.12f * _punch);
            if (_statusT > 0f)
            {
                _statusT -= dt;
                var c = _status.color;
                c.a = Mathf.Clamp01(_statusT / 0.6f);
                _status.color = c;
            }
        }

        // ================================================================== building

        void Build()
        {
            EnsureEventSystem();
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;   // above the HUD (50), below the laptop / armband (300)
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            var screen = (RectTransform)transform;

            DeviceUI.Img(screen, new Color(0.01f, 0.015f, 0.03f, 0.82f), null, "Dim", raycast: true).rectTransform.FillParent();

            _panel = HUDTheme.Img("Shop Window", screen, HUDTheme.Panel, HUDTheme.PanelBg, raycast: true).rectTransform
                .Place(Mid, Mid, new Vector2(0f, 20f), new Vector2(W, H));
            _group = _panel.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            HUDTheme.Img("Frame", _panel, HUDTheme.Frame, _accent.WithAlpha(0.4f)).rectTransform.Fill();
            HUDTheme.Img("Top Accent", _panel, null, _accent).rectTransform.Place(TL, TL, new Vector2(Pad, -1f), new Vector2(160f, 3f));

            BuildHeader();
            BuildTabs();
            BuildList();
            BuildDetail();
            BuildFooter();

            SelectTab(Tab.All);
            RefreshHeader();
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

        void BuildHeader()
        {
            var badge = HUDTheme.Img("Badge", _panel, HUDTheme.Panel, _accent.WithAlpha(0.14f));
            badge.rectTransform.Place(TL, TL, new Vector2(Pad, -20f), new Vector2(58f, 58f));
            HUDTheme.Img("Badge Frame", badge.transform, HUDTheme.Frame, _accent.WithAlpha(0.85f)).rectTransform.Fill();
            DeviceUI.Text(badge.transform, "$", DeviceFonts.Heavy, 30, _accent, TextAnchor.MiddleCenter).rectTransform.FillParent();

            var title = DeviceUI.Text(_panel, (_catalog.shopName ?? "SHOP").ToUpperInvariant(), DeviceFonts.Heavy, 30, HUDTheme.TextMain, TextAnchor.UpperLeft);
            title.rectTransform.Place(TL, TL, new Vector2(Pad + 76f, -18f), new Vector2(720f, 40f));
            DeviceUI.AddGlow(title, _accent, 0.45f);
            var tag = DeviceUI.Text(_panel, _catalog.tagline, DeviceFonts.Body, 18, HUDTheme.TextDim, TextAnchor.UpperLeft);
            tag.rectTransform.Place(TL, TL, new Vector2(Pad + 78f, -58f), new Vector2(720f, 26f));

            _account = DeviceUI.Text(_panel, "", DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperRight);
            _account.rectTransform.Place(TR, TR, new Vector2(-Pad, -22f), new Vector2(440f, 18f));
            _balance = DeviceUI.Text(_panel, "", DeviceFonts.Heavy, 30, _accent, TextAnchor.UpperRight);
            _balance.rectTransform.Place(TR, new Vector2(1f, 0.5f), new Vector2(-Pad, -62f), new Vector2(440f, 40f));
            _signIn = DeviceUI.Button(_panel, DeviceUI.Track("SIGN IN"), ButtonLook.Outline(_accent, HUDTheme.PanelBg), OpenBankApp, DeviceFonts.Display, 12);
            ((RectTransform)_signIn.transform).Place(TR, TR, new Vector2(-Pad, -46f), new Vector2(150f, 34f));

            HUDTheme.Img("Divider", _panel, null, new Color(1f, 1f, 1f, 0.08f)).rectTransform
                .Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -HeaderH), new Vector2(W - Pad * 2f, 1f));
        }

        void BuildTabs()
        {
            var row = DeviceUI.Rect(_panel, "Tabs").TopStrip(TabsY, TabsH, Pad, Pad);
            DeviceUI.HStack(row, 6f);
            foreach (Tab t in Enum.GetValues(typeof(Tab)))
            {
                if (!_catalog.HasTab(t)) continue;
                var rt = DeviceUI.Rect(row, "Tab " + t);
                rt.Layout(-1f, 128f);
                var bg = DeviceUI.Img(rt, new Color(1f, 1f, 1f, 0f), null, "Bg");
                bg.rectTransform.FillParent();
                var label = DeviceUI.Text(rt, DeviceUI.Track(t.ToString().ToUpperInvariant()), DeviceFonts.Display, 13, HUDTheme.TextDim, TextAnchor.MiddleCenter);
                label.rectTransform.FillParent(0f, 0f, 0f, 4f);
                var underline = DeviceUI.Img(rt, _accent, null, "Underline");
                underline.rectTransform.anchorMin = Vector2.zero;
                underline.rectTransform.anchorMax = new Vector2(1f, 0f);
                underline.rectTransform.pivot = new Vector2(0.5f, 0f);
                underline.rectTransform.offsetMin = new Vector2(10f, 0f);
                underline.rectTransform.offsetMax = new Vector2(-10f, 3f);
                var tab = t;
                DeviceUI.Clickable(rt, () => SelectTab(tab), bg, new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0.05f));
                _tabs.Add(new TabView { tab = t, label = label, underline = underline });
            }
        }

        void BuildList()
        {
            var area = DeviceUI.Rect(_panel, "Item List").Anchor(TL, TL, new Vector2(Pad, -BodyY), new Vector2(ListW, BodyH));
            _scroll = DeviceUI.Scroll(area, out _listContent, 8f, new RectOffset(0, 6, 0, 8), _accent.WithAlpha(0.6f));
            ((RectTransform)_scroll.transform).FillParent();
            _scroll.scrollSensitivity = 28f;
        }

        RowView MakeRow(ShopCatalog.Entry e)
        {
            var rt = DeviceUI.Rect(_listContent, "Row " + e.Title);
            rt.Layout(76f);
            var bg = HUDTheme.Img("Bg", rt, HUDTheme.Panel, HUDTheme.SlotBg);
            bg.rectTransform.Fill();
            var frame = HUDTheme.Img("Selected", rt, HUDTheme.Frame, _accent);
            frame.rectTransform.Fill();
            frame.enabled = false;
            HUDTheme.Img("Rarity", rt, null, HUDTheme.RarityColor(e.item.rarity)).rectTransform
                .Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(7f, 0f), new Vector2(3f, 46f));
            var box = HUDTheme.Img("Icon Box", rt, HUDTheme.Panel, new Color(0.035f, 0.045f, 0.068f));
            box.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(58f, 58f));
            var icon = HUDTheme.Img("Icon", box.transform, e.item.Icon, Color.white);
            icon.preserveAspect = true;
            icon.rectTransform.Fill(6f);

            var name = DeviceUI.Text(rt, e.Title, DeviceFonts.BodyBold, 22, HUDTheme.TextMain, TextAnchor.UpperLeft);
            name.rectTransform.FillParent(92f, 9f, 170f, 36f);
            var sub = DeviceUI.Text(rt, "", DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.UpperLeft);
            sub.rectTransform.FillParent(92f, 41f, 170f, 4f);
            var price = DeviceUI.Text(rt, Bank.Format(ShopService.PriceOf(e)), DeviceFonts.Display, 18, _accent, TextAnchor.MiddleRight);
            price.rectTransform.FillParent(0f, 0f, 22f, 0f);
            // Level lock: a padlock and the level, above the price.
            var lockText = DeviceUI.Text(rt, "", DeviceFonts.Display, 12, HUDTheme.TextDim, TextAnchor.UpperRight);
            lockText.rectTransform.FillParent(0f, 8f, 22f, 44f);
            var lockIcon = HUDTheme.Img("Lock", box.transform, LockSprite, Color.white);
            lockIcon.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-3f, 3f), new Vector2(20f, 22f));
            lockIcon.raycastTarget = false;

            var view = new RowView { entry = e, frame = frame, icon = icon, lockIcon = lockIcon, name = name, sub = sub, price = price, lockText = lockText };
            DeviceUI.Clickable(rt, () => OnRowClicked(view), bg, HUDTheme.SlotBg, HUDTheme.SlotBgHover);
            return view;
        }

        void BuildDetail()
        {
            _detail = HUDTheme.Img("Details", _panel, HUDTheme.Panel, DetailBg).rectTransform
                .Place(TL, TL, new Vector2(Pad + ListW + Gap, -BodyY), new Vector2(DetailW, BodyH));
            HUDTheme.Img("Frame", _detail, HUDTheme.Frame, Color.white.WithAlpha(0.07f)).rectTransform.Fill();

            _detailEmpty = DeviceUI.Text(_detail, "Select an item", DeviceFonts.Body, 18, HUDTheme.TextDim, TextAnchor.MiddleCenter);
            _detailEmpty.rectTransform.FillParent();

            _detailBody = DeviceUI.Rect(_detail, "Body").FillParent().gameObject;
            var body = _detailBody.transform;
            float textX = 20f + 104f + 18f, textW = DetailW - textX - 20f;

            _dGlow = HUDTheme.Img("Glow", body, HUDTheme.Glow, Color.white.WithAlpha(0.18f));
            _dGlow.rectTransform.Place(TL, Mid, new Vector2(72f, -72f), new Vector2(180f, 180f));
            var box = HUDTheme.Img("Icon Box", body, HUDTheme.Panel, new Color(0.03f, 0.04f, 0.06f));
            box.rectTransform.Place(TL, TL, new Vector2(20f, -20f), new Vector2(104f, 104f));
            _dIconFrame = HUDTheme.Img("Icon Frame", box.transform, HUDTheme.Frame, Color.white);
            _dIconFrame.rectTransform.Fill();
            _dIcon = HUDTheme.Img("Icon", box.transform, null, Color.white);
            _dIcon.preserveAspect = true;
            _dIcon.rectTransform.Fill(10f);
            _dLock = HUDTheme.Img("Lock", box.transform, LockSprite, HUDTheme.Hot);
            _dLock.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-6f, 6f), new Vector2(30f, 33f));
            _dLock.raycastTarget = false;

            _dName = DeviceUI.Text(body, "", DeviceFonts.Display, 19, HUDTheme.TextMain, TextAnchor.UpperLeft, wrap: true);
            _dName.rectTransform.Place(TL, TL, new Vector2(textX, -22f), new Vector2(textW, 52f));
            _dRarity = DeviceUI.Text(body, "", DeviceFonts.Display, 11, Color.white, TextAnchor.UpperLeft);
            _dRarity.rectTransform.Place(TL, TL, new Vector2(textX, -80f), new Vector2(textW, 18f));
            _dOwned = DeviceUI.Text(body, "", DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.UpperLeft, wrap: true);
            _dOwned.rectTransform.Place(TL, TL, new Vector2(textX, -100f), new Vector2(textW, 40f));

            _dDesc = DeviceUI.Text(body, "", DeviceFonts.Body, 18, new Color(0.84f, 0.89f, 0.94f), TextAnchor.UpperLeft, wrap: true);
            _dDesc.rectTransform.Place(TL, TL, new Vector2(20f, -144f), new Vector2(DetailW - 40f, 60f));
            _dStats = DeviceUI.Text(body, "", DeviceFonts.Body, 16, new Color(0.62f, 0.72f, 0.8f), TextAnchor.UpperLeft, wrap: true);
            _dStats.lineSpacing = 1.05f;
            _dStats.rectTransform.Place(TL, TL, new Vector2(20f, -206f), new Vector2(DetailW - 40f, 110f));

            // ---- bottom block: quantity, total, BUY, status
            var look = ButtonLook.Outline(_accent, DetailBg);
            var qLabel = DeviceUI.Text(body, DeviceUI.Track("QUANTITY"), DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.MiddleLeft);
            qLabel.rectTransform.Place(BL, BL, new Vector2(20f, 170f), new Vector2(140f, 40f));
            var minus = DeviceUI.Button(body, "-", look, () => ChangeQty(-1), DeviceFonts.Display, 20, "Minus");
            ((RectTransform)minus.transform).Place(BL, BL, new Vector2(150f, 170f), new Vector2(40f, 40f));
            _dQty = DeviceUI.Text(body, "1", DeviceFonts.Display, 20, HUDTheme.TextMain, TextAnchor.MiddleCenter);
            _dQty.rectTransform.Place(BL, BL, new Vector2(192f, 170f), new Vector2(56f, 40f));
            var plus = DeviceUI.Button(body, "+", look, () => ChangeQty(1), DeviceFonts.Display, 20, "Plus");
            ((RectTransform)plus.transform).Place(BL, BL, new Vector2(250f, 170f), new Vector2(40f, 40f));
            _dUnits = DeviceUI.Text(body, "", DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.MiddleRight);
            _dUnits.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 170f), new Vector2(130f, 40f));

            HUDTheme.Img("Divider", body, null, new Color(1f, 1f, 1f, 0.07f)).rectTransform
                .Place(BL, BL, new Vector2(20f, 160f), new Vector2(DetailW - 40f, 1f));
            var tLabel = DeviceUI.Text(body, DeviceUI.Track("TOTAL"), DeviceFonts.Display, 12, HUDTheme.TextDim, TextAnchor.MiddleLeft);
            tLabel.rectTransform.Place(BL, BL, new Vector2(20f, 118f), new Vector2(140f, 38f));
            _dTotal = DeviceUI.Text(body, "", DeviceFonts.Heavy, 26, _accent, TextAnchor.MiddleRight);
            _dTotal.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 118f), new Vector2(DetailW - 160f, 38f));

            _buy = DeviceUI.Button(body, "", ButtonLook.Solid(_accent, Ink), OnBuyClicked, DeviceFonts.Display, 16, "Buy");
            ((RectTransform)_buy.transform).Place(BL, BL, new Vector2(20f, 58f), new Vector2(DetailW - 40f, 52f));
            _buyLabel = _buy.GetComponentInChildren<Text>();

            _status = DeviceUI.Text(body, "", DeviceFonts.Body, 16, HUDTheme.Heal, TextAnchor.MiddleCenter, wrap: true);
            _status.rectTransform.Place(BL, BL, new Vector2(20f, 6f), new Vector2(DetailW - 40f, 48f));
        }

        void BuildFooter()
        {
            string k = HUDTheme.Hex(_accent);
            var hint = DeviceUI.Text(_panel,
                $"<color=#{k}>CLICK</color>  select     <color=#{k}>SHIFT + CLICK</color>  quick buy     <color=#{k}>E</color> / <color=#{k}>ESC</color>  close",
                DeviceFonts.Body, 17, HUDTheme.TextDim, TextAnchor.MiddleLeft);
            hint.rectTransform.Place(BL, BL, new Vector2(Pad, 6f), new Vector2(700f, FooterH - 10f));
            var note = DeviceUI.Text(_panel, "Paid from your " + Bank.BankName + " account  ·  items go straight to your inventory",
                DeviceFonts.Body, 16, HUDTheme.TextDim.WithAlpha(0.8f), TextAnchor.MiddleRight);
            note.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-Pad, 6f), new Vector2(520f, FooterH - 10f));
        }

        // ================================================================== interaction

        void SelectTab(Tab t)
        {
            _tab = t;
            foreach (var tv in _tabs)
            {
                bool on = tv.tab == t;
                tv.label.color = on ? _accent : HUDTheme.TextDim;
                tv.underline.enabled = on;
            }
            RebuildList();
        }

        void RebuildList()
        {
            DeviceUI.Clear(_listContent);
            _rows.Clear();
            ShopCatalog.Entry first = null;
            bool selectedVisible = false;
            foreach (var e in _catalog.entries)
            {
                if (e == null || e.item == null) continue;
                if (_tab != Tab.All && ShopCatalog.Tab(e.item) != _tab) continue;
                _rows.Add(MakeRow(e));
                first ??= e;
                if (e == _selected) selectedVisible = true;
            }
            if (!selectedVisible) Select(first);
            else RefreshRows();
            _scroll.verticalNormalizedPosition = 1f;
        }

        void OnRowClicked(RowView row)
        {
            if (_selected != row.entry) Select(row.entry);
            if (ShiftHeld()) Buy(row.entry, 1);
        }

        void Select(ShopCatalog.Entry e)
        {
            if (e != _selected)
            {
                _status.text = "";   // messages are about the item they were for
                _statusT = 0f;
            }
            _selected = e;
            _qty = 1;
            RefreshRows();
            RefreshDetail();
        }

        void ChangeQty(int dir)
        {
            if (_selected == null) return;
            _qty = Mathf.Clamp(_qty + dir * (ShiftHeld() ? 10 : 1), 1, MaxQuantity);
            RefreshDetail();
        }

        void OnBuyClicked()
        {
            if (_selected == null) return;
            if (NetAccounts.EnsureSignedIn() == null) { OpenBankApp(); return; }
            Buy(_selected, _qty);
        }

        void Buy(ShopCatalog.Entry e, int qty)
        {
            if (NetAccounts.EnsureSignedIn() == null)
            {
                SetStatus("Sign in to " + Bank.BankName + " to pay (SIGN IN, top right).", HUDTheme.Hot);
                DeviceSounds.Deny();
                return;
            }
            if (ShopService.TryBuy(_inv, _catalog, e, qty, out var msg))
            {
                SetStatus(msg, HUDTheme.Heal);
                DeviceSounds.Cash();
                HUDAudio.Play(HUDAudio.Pickup, 0.6f, 1.15f);
                _punch = 1f;
            }
            else
            {
                SetStatus(msg, HUDTheme.Hot);
                DeviceSounds.Deny();
            }
            RefreshHeader();
            RefreshRows();
            RefreshDetail();
        }

        void SetStatus(string msg, Color color)
        {
            _status.text = msg;
            _status.color = color;
            _statusT = 5f;
        }

        static bool ShiftHeld()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.shiftKey.isPressed;
#else
            return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#endif
        }

        // ================================================================== refresh

        void RefreshHeader()
        {
            var acc = NetAccounts.EnsureSignedIn();
            bool on = acc != null;
            _account.text = DeviceUI.Track(Bank.BankName.ToUpperInvariant() + (on ? "  //  HSC ID " + acc.username.ToUpperInvariant() : "  //  CONNECTING..."));
            _account.color = on ? HUDTheme.TextDim : HUDTheme.Hot;
            _balance.gameObject.SetActive(on);
            _signIn.gameObject.SetActive(!on);
            if (on) _balance.text = Bank.Format(acc.balance);
        }

        void RefreshRows()
        {
            var acc = NetAccounts.Current;
            foreach (var r in _rows)
            {
                var e = r.entry;
                int owned = _inv.Count(e.item);
                string per = e.amount > 1 ? e.amount + " per purchase" : "Single";
                int level = e.RequiredLevel;
                bool locked = ShopService.Locked(e);
                r.sub.text = locked ? $"Reach level {level} to buy  ·  {per}  ·  You have {owned:N0}" : $"{TabName(e.item)}  ·  {per}  ·  You have {owned:N0}";
                r.price.color = locked ? HUDTheme.TextDim : acc != null && acc.balance < ShopService.PriceOf(e) ? HUDTheme.Hot : _accent;
                r.name.color = locked ? HUDTheme.TextDim : HUDTheme.TextMain;
                r.icon.color = locked ? new Color(1f, 1f, 1f, 0.38f) : Color.white;
                r.lockIcon.enabled = locked;
                r.lockIcon.color = HUDTheme.Hot;
                r.lockText.text = level > 1 ? DeviceUI.Track((locked ? "LOCKED  LV " : "LV ") + level) : "";
                r.lockText.color = locked ? HUDTheme.Hot : HUDTheme.TextDim;
                r.frame.enabled = e == _selected;
            }
        }

        void RefreshDetail()
        {
            var e = _selected;
            bool has = e != null && e.item != null;
            _detailBody.SetActive(has);
            _detailEmpty.gameObject.SetActive(!has);
            if (!has) return;

            var item = e.item;
            var rarity = HUDTheme.RarityColor(item.rarity);
            _dIcon.sprite = item.Icon;
            _dIconFrame.color = rarity.WithAlpha(0.8f);
            _dGlow.color = rarity.WithAlpha(0.22f);
            _dName.text = e.Title.ToUpperInvariant();
            _dRarity.text = DeviceUI.Track(item.rarity.ToString().ToUpperInvariant() + "  " + TabName(item).ToUpperInvariant());
            _dRarity.color = rarity;
            int owned = _inv.Count(item), room = ShopService.SpaceFor(_inv, item);
            int level = e.RequiredLevel;
            bool locked = ShopService.Locked(e);
            _dOwned.text = $"You have {owned:N0}  ·  room for {room:N0} more";
            if (level > 1)
                _dOwned.text += locked
                    ? $"\n<color=#{HUDTheme.Hex(HUDTheme.Hot)}>Locked: reach level {level} (you're {ShopService.PlayerLevel})</color>"
                    : $"\nUnlocked at level {level}";
            _dIcon.color = locked ? new Color(1f, 1f, 1f, 0.38f) : Color.white;
            _dLock.enabled = locked;

            _dDesc.text = string.IsNullOrEmpty(item.description) ? "" : item.description;
            float descH = string.IsNullOrEmpty(_dDesc.text) ? 0f : _dDesc.preferredHeight + 10f;
            var sb = new StringBuilder();
            item.AppendStats(sb);
            _dStats.text = sb.ToString().TrimEnd();
            _dStats.rectTransform.anchoredPosition = new Vector2(20f, -144f - descH);

            int units = e.amount * _qty;
            long total = ShopService.PriceOf(e) * _qty;
            _dQty.text = _qty.ToString();
            _dUnits.text = e.amount > 1 || _qty > 1 ? "= " + units.ToString("N0") + " items" : "";
            _dTotal.text = Bank.Format(total);

            string problem = NetAccounts.LoggedIn ? ShopService.CheckBuy(_inv, e, _qty) : null;
            bool ok = problem == null;
            _dTotal.color = ok ? _accent : HUDTheme.Hot;
            if (NetAccounts.EnsureSignedIn() == null) _buyLabel.text = DeviceUI.Track("SIGN IN TO BUY");
            else if (locked) _buyLabel.text = DeviceUI.Track("LOCKED  -  REACH LEVEL " + level);
            else if (!ok) _buyLabel.text = DeviceUI.Track(total > (NetAccounts.Current?.balance ?? 0) ? "CAN'T AFFORD" : "NO ROOM");
            else _buyLabel.text = DeviceUI.Track("BUY") + "   " + Bank.Format(total);
            var look = ok || NetAccounts.EnsureSignedIn() == null ? ButtonLook.Solid(_accent, Ink) : ButtonLook.Outline(HUDTheme.Hot, DetailBg);
            _buy.colors = DeviceUI.Tints(look.bg, look.bgHover, look.bgPressed);
            _buyLabel.color = look.text;
        }

        static string TabName(ItemDefinition d) => ShopCatalog.Tab(d) switch
        {
            Tab.Ammo => "Ammo",
            Tab.Health => "Health",
            Tab.Weapons => "Weapon",
            Tab.Gear => "Gear",
            Tab.Trinkets => "Trinket",
            _ => "Item",
        };
    }
}
