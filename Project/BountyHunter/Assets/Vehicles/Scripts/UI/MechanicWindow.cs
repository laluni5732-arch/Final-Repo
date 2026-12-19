using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Vehicles
{
    /// <summary>
    /// The mechanic's screen: pick one of your cars, try paint, rims, window tint and underglow on a live 3D preview
    /// (drag to turn it), then pay for the changes; or install engine, turbo, tyre and brake upgrades. Paid from your
    /// bank account. Cars out in the city must be parked at the shop; stored cars are towed over.
    /// </summary>
    public class MechanicWindow : OverlayWindow
    {
        public static MechanicWindow Showing => OverlayWindow.Current as MechanicWindow;

        protected override bool InteractCloses => true;
        protected override int SortingOrder => 61;

        const float W = 1440f, H = 820f, Pad = 28f, HeaderH = 100f, BodyY = 116f, FooterH = 46f;
        const float ListW = 380f, Gap = 22f, PreviewW = 560f, SideW = W - Pad * 2f - ListW - PreviewW - Gap * 2f;
        static readonly Color Ink = new Color(0.03f, 0.035f, 0.05f, 1f);
        static readonly Color CardBg = new Color(0.045f, 0.058f, 0.085f, 1f);
        static readonly string[] Tabs = { "PAINT", "RIMS", "TINT", "GLOW", "PERF", "REPAIR" };
        const int PerfTab = 4, RepairTab = 5;

        static MechanicShop _pending;
        MechanicShop _shop;
        Color _accent;
        OwnedCarData _car;
        CarPaint _paint;
        RimStyle _rims;
        int _tint;
        GlowKit _glow;
        int _tab;
        bool _confirm;
        int _confirmUpgrade = -1;
        float _confirmT, _statusT, _punch;
        CarPreview _preview;
        bool _dragging;
        Vector2 _lastMouse;

        RectTransform _panel, _listContent, _tabBody;
        RawImage _previewImage;
        Text _account, _balance, _name, _where, _summary, _price, _priceNote, _applyLabel, _status, _empty;
        Button _signIn, _apply;
        readonly List<(OwnedCarData car, Image frame, Text sub)> _rows = new List<(OwnedCarData, Image, Text)>();
        readonly List<(Button b, Text t)> _tabButtons = new List<(Button, Text)>();
        readonly List<(RectTransform fill, RectTransform boost, Text value)> _bars = new List<(RectTransform, RectTransform, Text)>();
        readonly List<System.Action> _tabRefresh = new List<System.Action>();

        public static void Open(MechanicShop shop)
        {
            _pending = shop;
            OverlayWindow.Open<MechanicWindow>();
        }

        protected override void Build(RectTransform screen)
        {
            _shop = _pending;
            _pending = null;
            _accent = _shop != null ? _shop.Accent : HUDTheme.Accent;
            _preview = new CarPreview(1100, 640);

            DeviceUI.Img(screen, new Color(0.01f, 0.015f, 0.03f, 0.84f), null, "Dim", raycast: true).rectTransform.FillParent();
            _panel = HUDTheme.Img("Mechanic", screen, HUDTheme.Panel, HUDTheme.PanelBg, raycast: true).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(W, H));
            HUDTheme.Img("Frame", _panel, HUDTheme.Frame, _accent.WithAlpha(0.4f)).rectTransform.Fill();
            HUDTheme.Img("Top Accent", _panel, null, _accent).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -1f), new Vector2(180f, 3f));

            BuildHeader();
            BuildList();
            BuildPreview();
            BuildSide();
            var k = HUDTheme.Hex(_accent);
            var foot = DeviceUI.Text(_panel,
                $"<color=#{k}>CLICK</color>  select     <color=#{k}>DRAG</color>  turn the car     <color=#{k}>{Keybinds.Name(GameAction.Interact)}</color> / <color=#{k}>ESC</color>  close",
                DeviceFonts.Body, 17, HUDTheme.TextDim, TextAnchor.MiddleLeft);
            foot.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(Pad, 6f), new Vector2(800f, FooterH - 10f));
            var note = DeviceUI.Text(_panel, "Cars out in the city: park them here  //  stored cars: towed over from the garage",
                DeviceFonts.Body, 16, HUDTheme.TextDim.WithAlpha(0.8f), TextAnchor.MiddleRight);
            note.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-Pad, 6f), new Vector2(760f, FooterH - 10f));

            NetAccounts.DataChanged += OnAccountChanged;
            NetAccounts.SessionChanged += OnAccountChanged;
            var start = _shop != null ? _shop.CarInBay() : null;
            if (start == null && OwnedCars.Count > 0) start = OwnedCars.All[0];
            SelectCar(start);
            // A damaged car: straight to the repair.
            SelectTab(start != null && RepairPrice(start) > 0 ? RepairTab : 0);
            RefreshHeader();
        }

        protected override void OnClosing()
        {
            NetAccounts.DataChanged -= OnAccountChanged;
            NetAccounts.SessionChanged -= OnAccountChanged;
            _preview?.Dispose();
            _preview = null;
        }

        void OnAccountChanged()
        {
            if (Closing) return;
            RefreshHeader();
            RefreshAll();
        }

        // ================================================================== building

        void BuildHeader()
        {
            var badge = HUDTheme.Img("Badge", _panel, HUDTheme.Panel, _accent.WithAlpha(0.14f));
            badge.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -20f), new Vector2(58f, 58f));
            HUDTheme.Img("Badge Frame", badge.transform, HUDTheme.Frame, _accent.WithAlpha(0.85f)).rectTransform.Fill();
            HUDTheme.Img("Car", badge.transform, Minimap.IconSprite(MinimapIcon.Car), _accent).rectTransform.Fill(9f);

            var title = DeviceUI.Text(_panel, (_shop != null ? _shop.DisplayName : "Mechanic").ToUpperInvariant(), DeviceFonts.Heavy, 30, HUDTheme.TextMain, TextAnchor.UpperLeft);
            title.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad + 76f, -16f), new Vector2(820f, 40f));
            DeviceUI.AddGlow(title, _accent, 0.45f);
            string who = _shop != null ? _shop.MechanicName : "Mechanic";
            var tag = DeviceUI.Text(_panel, "<color=#" + HUDTheme.Hex(_accent) + ">" + who + "</color>  //  " + (_shop != null ? _shop.Tagline : ""),
                DeviceFonts.Body, 18, HUDTheme.TextDim, TextAnchor.UpperLeft);
            tag.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad + 78f, -58f), new Vector2(920f, 26f));

            _account = DeviceUI.Text(_panel, "", DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperRight);
            _account.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-Pad, -22f), new Vector2(440f, 18f));
            _balance = DeviceUI.Text(_panel, "", DeviceFonts.Heavy, 30, _accent, TextAnchor.UpperRight);
            _balance.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-Pad, -62f), new Vector2(440f, 40f));
            _signIn = DeviceUI.Button(_panel, DeviceUI.Track("SIGN IN"), ButtonLook.Outline(_accent, HUDTheme.PanelBg), () =>
            {
                Close();
                Armband.Open("Bank");
            }, DeviceFonts.Display, 12);
            ((RectTransform)_signIn.transform).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-Pad, -46f), new Vector2(150f, 34f));
            HUDTheme.Img("Divider", _panel, null, new Color(1f, 1f, 1f, 0.08f)).rectTransform
                .Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -HeaderH), new Vector2(W - Pad * 2f, 1f));
        }

        void BuildList()
        {
            float h = H - BodyY - FooterH;
            var area = DeviceUI.Rect(_panel, "Cars").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -BodyY), new Vector2(ListW, h));
            var head = DeviceUI.Text(area, DeviceUI.Track("YOUR CARS"), DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperLeft);
            head.rectTransform.TopStrip(0f, 18f);
            var listArea = DeviceUI.Rect(area, "List").FillParent(0f, 26f, 0f, 0f);
            var scroll = DeviceUI.Scroll(listArea, out _listContent, 8f, new RectOffset(0, 6, 0, 8), _accent.WithAlpha(0.6f));
            ((RectTransform)scroll.transform).FillParent();
            scroll.scrollSensitivity = 28f;
            foreach (var c in OwnedCars.All)
            {
                var rt = DeviceUI.Rect(_listContent, "Row " + c.plate);
                rt.Layout(74f);
                var bg = HUDTheme.Img("Bg", rt, HUDTheme.Panel, HUDTheme.SlotBg);
                bg.rectTransform.Fill();
                var frame = HUDTheme.Img("Selected", rt, HUDTheme.Frame, _accent);
                frame.rectTransform.Fill();
                frame.enabled = false;
                var chip = DeviceUI.Img(rt, c.Paint.Swatch, DeviceUI.Circle, "Paint");
                chip.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(26f, 26f));
                var name = DeviceUI.Text(rt, c.DisplayName, DeviceFonts.BodyBold, 21, HUDTheme.TextMain, TextAnchor.UpperLeft);
                name.rectTransform.FillParent(58f, 9f, 12f, 0f);
                var sub = DeviceUI.Text(rt, "", DeviceFonts.Body, 15, HUDTheme.TextDim, TextAnchor.UpperLeft);
                sub.rectTransform.FillParent(58f, 40f, 12f, 0f);
                var car = c;
                DeviceUI.Clickable(rt, () => SelectCar(car), bg, HUDTheme.SlotBg, HUDTheme.SlotBgHover);
                _rows.Add((c, frame, sub));
            }
            _empty = DeviceUI.Text(area, "You don't own a car yet.\nBuy one at a car dealership (on your map), then bring it here.",
                DeviceFonts.Body, 18, HUDTheme.TextDim, TextAnchor.UpperLeft, wrap: true);
            _empty.rectTransform.TopStrip(40f, 80f);
            _empty.gameObject.SetActive(OwnedCars.Count == 0);
        }

        void BuildPreview()
        {
            float x = Pad + ListW + Gap;
            var frame = HUDTheme.Img("Preview", _panel, HUDTheme.Panel, new Color(0.02f, 0.03f, 0.05f, 1f)).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -BodyY), new Vector2(PreviewW, 326f));
            _previewImage = HUDTheme.Rect("Render", frame).Fill(2f).gameObject.AddComponent<RawImage>();
            _previewImage.texture = _preview.Texture;
            _previewImage.raycastTarget = true;
            HUDTheme.Img("Frame", frame, HUDTheme.Frame, _accent.WithAlpha(0.35f)).rectTransform.Fill();

            _name = DeviceUI.Text(_panel, "", DeviceFonts.Heavy, 26, Color.white, TextAnchor.UpperLeft);
            _name.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -BodyY - 338f), new Vector2(PreviewW, 36f));
            DeviceUI.AddGlow(_name, _accent, 0.4f);
            _where = DeviceUI.Text(_panel, "", DeviceFonts.Display, 11, _accent, TextAnchor.UpperLeft);
            _where.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -BodyY - 376f), new Vector2(PreviewW, 18f));

            string[] labels = { "TOP SPEED", "ACCELERATION", "GRIP", "BRAKING" };
            for (int i = 0; i < labels.Length; i++)
            {
                float y = -BodyY - 412f - i * 30f;
                var l = DeviceUI.Text(_panel, DeviceUI.Track(labels[i]), DeviceFonts.Display, 10, HUDTheme.TextDim, TextAnchor.MiddleLeft);
                l.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(170f, 20f));
                var track = DeviceUI.Img(_panel, HUDTheme.TrackBg, null, "Track");
                track.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x + 170f, y - 6f), new Vector2(PreviewW - 260f, 8f));
                var boost = DeviceUI.Img(track.rectTransform, HUDTheme.Heal, null, "Upgrade").rectTransform;
                boost.anchorMin = Vector2.zero;
                boost.anchorMax = new Vector2(0f, 1f);
                boost.offsetMin = boost.offsetMax = Vector2.zero;
                var fill = DeviceUI.Img(track.rectTransform, _accent, null, "Fill").rectTransform;
                fill.anchorMin = Vector2.zero;
                fill.anchorMax = new Vector2(0f, 1f);
                fill.offsetMin = fill.offsetMax = Vector2.zero;
                var v = DeviceUI.Text(_panel, "", DeviceFonts.BodyBold, 16, HUDTheme.TextMain, TextAnchor.MiddleRight);
                v.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x + PreviewW - 80f, y), new Vector2(80f, 20f));
                _bars.Add((fill, boost, v));
            }
            _summary = DeviceUI.Text(_panel, "", DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.UpperLeft, wrap: true);
            _summary.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -BodyY - 536f), new Vector2(PreviewW, 46f));
        }

        void BuildSide()
        {
            float x = Pad + ListW + Gap + PreviewW + Gap, h = H - BodyY - FooterH;
            var side = HUDTheme.Img("Work", _panel, HUDTheme.Panel, CardBg).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -BodyY), new Vector2(SideW, h));
            HUDTheme.Img("Frame", side, HUDTheme.Frame, Color.white.WithAlpha(0.07f)).rectTransform.Fill();

            float tw = (SideW - 36f - (Tabs.Length - 1) * 5f) / Tabs.Length;
            for (int i = 0; i < Tabs.Length; i++)
            {
                int index = i;
                var b = DeviceUI.Button(side, DeviceUI.Track(Tabs[i]), ButtonLook.Outline(_accent, CardBg), () => SelectTab(index), DeviceFonts.Display, 9);
                ((RectTransform)b.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f + i * (tw + 5f), -16f), new Vector2(tw, 32f));
                var bt = b.GetComponentInChildren<Text>();
                if (bt != null) bt.horizontalOverflow = HorizontalWrapMode.Overflow;   // six tabs: narrow buttons
                _tabButtons.Add((b, bt));
            }
            _tabBody = DeviceUI.Rect(side, "Tab").FillParent(18f, 62f, 18f, 222f);

            HUDTheme.Img("Divider", side, null, new Color(1f, 1f, 1f, 0.07f)).rectTransform
                .Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 210f), new Vector2(SideW - 36f, 1f));
            var tl = DeviceUI.Text(side, DeviceUI.Track("COST"), DeviceFonts.Display, 12, HUDTheme.TextDim, TextAnchor.MiddleLeft);
            tl.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(18f, 160f), new Vector2(140f, 40f));
            _price = DeviceUI.Text(side, "", DeviceFonts.Heavy, 28, _accent, TextAnchor.MiddleRight);
            _price.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 160f), new Vector2(SideW - 120f, 40f));
            _priceNote = DeviceUI.Text(side, "", DeviceFonts.Body, 15, HUDTheme.TextDim, TextAnchor.MiddleRight);
            _priceNote.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 134f), new Vector2(SideW - 36f, 24f));
            _apply = DeviceUI.Button(side, "", ButtonLook.Solid(_accent, Ink), OnApply, DeviceFonts.Display, 15, "Apply");
            ((RectTransform)_apply.transform).Place(Vector2.zero, Vector2.zero, new Vector2(18f, 72f), new Vector2(SideW - 36f, 54f));
            _applyLabel = _apply.GetComponentInChildren<Text>();
            _status = DeviceUI.Text(side, "", DeviceFonts.Body, 16, HUDTheme.Heal, TextAnchor.MiddleCenter, wrap: true);
            _status.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(18f, 8f), new Vector2(SideW - 36f, 60f));
        }

        // ================================================================== tabs

        void SelectTab(int i)
        {
            _tab = Mathf.Clamp(i, 0, Tabs.Length - 1);
            _confirm = false;
            _confirmUpgrade = -1;
            for (int k = _tabBody.childCount - 1; k >= 0; k--) Destroy(_tabBody.GetChild(k).gameObject);
            _tabRefresh.Clear();
            switch (_tab)
            {
                case 0: BuildPaintTab(); break;
                case 1: BuildRimsTab(); break;
                case 2: BuildTintTab(); break;
                case 3: BuildGlowTab(); break;
                case PerfTab: BuildPerfTab(); break;
                default: BuildRepairTab(); break;
            }
            RefreshAll();
        }

        /// <summary>What fixing one of your cars costs here (0 = nothing to fix).</summary>
        static long RepairPrice(OwnedCarData c)
        {
            if (c == null) return 0;
            float dmg = OwnedCars.DamageOf(c);
            if (dmg < 0.5f) return 0;
            var info = c.Info ?? CarCatalog.Models[0];
            return Shop.ShopService.Discounted(CarDamage.RepairCost(CarDamage.Max - dmg, info.price));
        }

        void BuildRepairTab()
        {
            Caption("CONDITION", 0f);
            var track = DeviceUI.Img(_tabBody, HUDTheme.TrackBg, null, "Health Track");
            track.rectTransform.TopStrip(24f, 14f);
            var fill = DeviceUI.Img(track.rectTransform, HUDTheme.Heal, null, "Health").rectTransform;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(1f, 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            var fillImg = fill.GetComponent<Image>();
            var state = Line(48f, 20);
            var what = DeviceUI.Text(_tabBody, "", DeviceFonts.Body, 15, HUDTheme.TextDim, TextAnchor.UpperLeft, wrap: true);
            what.rectTransform.TopStrip(80f, 64f);
            var price = Line(156f, 17);
            _tabRefresh.Add(() =>
            {
                if (_car == null) { state.text = ""; what.text = ""; price.text = ""; fill.anchorMax = new Vector2(0f, 1f); return; }
                float health = CarDamage.Max - OwnedCars.DamageOf(_car);
                var cond = CarDamage.Classify(health);
                var col = cond == CarDamage.Condition.Fine ? HUDTheme.Heal : cond == CarDamage.Condition.Damaged ? HUDTheme.Warn : HUDTheme.Hot;
                fill.anchorMax = new Vector2(Mathf.Clamp01(health / CarDamage.Max), 1f);
                if (fillImg != null) fillImg.color = col;
                state.text = Mathf.CeilToInt(health) + "%  //  " + (cond == CarDamage.Condition.Broken ? "BROKEN DOWN" : cond.ToString().ToUpperInvariant());
                state.color = col;
                what.text = cond switch
                {
                    CarDamage.Condition.Fine => health >= CarDamage.Max - 0.5f ? "Not a scratch on it." : "A few scuffs. Runs perfectly.",
                    CarDamage.Condition.Damaged => "Dented and smoking a little: down on power and top speed.",
                    CarDamage.Condition.Critical => "Engine failing: half power, coughing, and it gets worse the more you drive it.",
                    _ => "Broken down: it won't drive until it's fixed.",
                };
                long rp = RepairPrice(_car);
                price.text = rp > 0 ? "Full repair: bodywork, engine and all  //  " + Bank.Format(rp) : "Nothing to fix.";
            });
        }

        void OnRepair()
        {
            if (_car == null) return;
            if (NetAccounts.EnsureSignedIn() == null) { Close(); Armband.Open("Bank"); return; }
            long cost = RepairPrice(_car);
            if (cost <= 0) { SetStatus("Nothing to fix: it runs like new.", HUDTheme.TextDim); return; }
            if (!WorkOk(out var why)) { SetStatus(why, HUDTheme.Hot); DeviceSounds.Deny(); return; }
            if (!_confirm) { _confirm = true; _confirmT = 4f; RefreshAll(); return; }
            _confirm = false;
            if (!Pay(cost, (_shop != null ? _shop.DisplayName : "Mechanic") + ": " + _car.DisplayName + " repair")) { RefreshAll(); return; }
            OwnedCars.SetDamage(_car, 0f);
            SetStatus($"Fixed. Your {_car.DisplayName} runs like new.", HUDTheme.Heal);
            HUDMessages.Show("CAR REPAIRED  " + _car.DisplayName.ToUpperInvariant(), HUDTheme.Heal);
            RefreshHeader();
            RefreshAll();
        }

        void Caption(string text, float y)
        {
            var t = DeviceUI.Text(_tabBody, DeviceUI.Track(text), DeviceFonts.Display, 10, HUDTheme.TextDim, TextAnchor.UpperLeft);
            t.rectTransform.TopStrip(y, 16f);
        }

        /// <summary>A grid of colour chips; <paramref name="pick"/> chooses, <paramref name="isOn"/> rings the chosen one.</summary>
        void Chips(float y, int count, System.Func<int, Color> color, System.Func<int, string> label, System.Action<int> pick, System.Func<int, bool> isOn)
        {
            int cols = 4;
            float sw = (SideW - 36f - (cols - 1) * 8f) / cols;
            var rings = new List<Image>();
            for (int i = 0; i < count; i++)
            {
                int index = i;
                var rt = DeviceUI.Rect(_tabBody, "Chip " + i).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2((i % cols) * (sw + 8f), -y - (i / cols) * 48f), new Vector2(sw, 40f));
                var chip = DeviceUI.Img(rt, color(i), DeviceUI.Chamfer, "Chip");
                chip.rectTransform.FillParent(3f, 3f, 3f, 3f);
                var l = label?.Invoke(i);
                if (!string.IsNullOrEmpty(l))
                {
                    var t = DeviceUI.Text(rt, l, DeviceFonts.Display, 9, Color.white, TextAnchor.MiddleCenter);
                    t.rectTransform.FillParent();
                }
                var ring = DeviceUI.Img(rt, Color.white, DeviceUI.ChamferBorder, "Ring");
                ring.rectTransform.FillParent();
                rings.Add(ring);
                DeviceUI.Clickable(rt, () => pick(index));
            }
            _tabRefresh.Add(() => { for (int i = 0; i < rings.Count; i++) rings[i].color = isOn(i) ? Color.white : new Color(1f, 1f, 1f, 0.12f); });
        }

        Text Line(float y, int size = 18, Color? color = null)
        {
            var t = DeviceUI.Text(_tabBody, "", DeviceFonts.BodyBold, size, color ?? HUDTheme.TextMain, TextAnchor.UpperLeft, wrap: true);
            t.rectTransform.TopStrip(y, size + 10f);
            return t;
        }

        void BuildPaintTab()
        {
            Caption("RESPRAY  //  " + Bank.Format(Shop.ShopService.Discounted(CarMods.PaintPrice)), 0f);
            Chips(22f, CarCatalog.Paints.Length, i => CarCatalog.Paints[i].Swatch, null, i => { _paint = CarCatalog.Paints[i]; Changed(); }, i => CarCatalog.Paints[i] == _paint);
            var name = Line(22f + ((CarCatalog.Paints.Length + 3) / 4) * 48f + 6f);
            _tabRefresh.Add(() => name.text = _paint != null ? _paint.name : "");
        }

        void BuildRimsTab()
        {
            Caption("RIMS", 0f);
            Chips(22f, CarMods.Rims.Length, i => CarMods.Rims[i].Swatch, null, i => { _rims = CarMods.Rims[i]; Changed(); }, i => CarMods.Rims[i] == _rims);
            var name = Line(22f + ((CarMods.Rims.Length + 3) / 4) * 48f + 6f);
            _tabRefresh.Add(() => name.text = _rims != null ? _rims.name + (_rims.price > 0 ? "  //  " + Bank.Format(Shop.ShopService.Discounted(_rims.price)) : "") : "");
        }

        void BuildTintTab()
        {
            Caption("WINDOW TINT", 0f);
            var buttons = new List<(Button b, int i)>();
            for (int i = 0; i < CarMods.Tints.Length; i++)
            {
                int index = i;
                var t = CarMods.Tints[i];
                string label = DeviceUI.Track(t.name.ToUpperInvariant()) + (t.price > 0 ? "   " + Bank.Format(Shop.ShopService.Discounted(t.price)) : "");
                var b = DeviceUI.Button(_tabBody, label, ButtonLook.Outline(_accent, CardBg), () => { _tint = index; Changed(); }, DeviceFonts.Display, 11);
                ((RectTransform)b.transform).TopStrip(24f + i * 42f, 34f);
                buttons.Add((b, i));
            }
            _tabRefresh.Add(() =>
            {
                foreach (var (b, i) in buttons) Style(b, i == _tint ? ButtonLook.Solid(_accent, Ink) : ButtonLook.Outline(_accent, CardBg));
            });
        }

        void BuildGlowTab()
        {
            Caption("UNDERGLOW  //  " + Bank.Format(Shop.ShopService.Discounted(CarMods.Glows[1].price)), 0f);
            Chips(22f, CarMods.Glows.Length, i => i == 0 ? new Color(0.08f, 0.09f, 0.11f) : CarMods.Glows[i].color, i => i == 0 ? "NONE" : null,
                i => { _glow = CarMods.Glows[i]; Changed(); }, i => CarMods.Glows[i] == _glow);
            var name = Line(22f + ((CarMods.Glows.Length + 3) / 4) * 48f + 6f);
            _tabRefresh.Add(() => name.text = _glow != null ? _glow.name : "");
        }

        void BuildPerfTab()
        {
            for (int i = 0; i < CarMods.Upgrades.Length; i++)
            {
                int index = i;
                var u = CarMods.Upgrades[i];
                float y = i * 66f;
                var head = DeviceUI.Text(_tabBody, DeviceUI.Track(u.name), DeviceFonts.Display, 11, _accent, TextAnchor.UpperLeft);
                head.rectTransform.TopStrip(y, 16f);
                var cur = DeviceUI.Text(_tabBody, "", DeviceFonts.BodyBold, 17, HUDTheme.TextMain, TextAnchor.UpperLeft);
                cur.rectTransform.TopStrip(y + 18f, 22f, 0f, 160f);
                var what = DeviceUI.Text(_tabBody, u.what, DeviceFonts.Body, 14, HUDTheme.TextDim, TextAnchor.UpperLeft);
                what.rectTransform.TopStrip(y + 40f, 20f, 0f, 160f);
                var b = DeviceUI.Button(_tabBody, "", ButtonLook.Outline(_accent, CardBg), () => OnUpgrade(index), DeviceFonts.Display, 10);
                ((RectTransform)b.transform).Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -y - 16f), new Vector2(150f, 40f));
                var bl = b.GetComponentInChildren<Text>();
                bl.horizontalOverflow = HorizontalWrapMode.Wrap;
                _tabRefresh.Add(() =>
                {
                    int lvl = CarMods.Level(_car, (CarUpgrade)index);
                    cur.text = _car == null ? "" : u.parts[lvl] + "  <color=#" + HUDTheme.Hex(HUDTheme.TextDim) + ">(" + lvl + "/" + CarMods.MaxLevel + ")</color>";
                    bool maxed = lvl >= CarMods.MaxLevel;
                    long price = maxed ? 0 : Shop.ShopService.Discounted(u.prices[lvl + 1]);
                    var acc = NetAccounts.Current;
                    bool can = _car != null && !maxed && WorkOk(out _) && (acc == null || acc.balance >= price);
                    if (maxed) bl.text = DeviceUI.Track("MAXED");
                    else if (_confirmUpgrade == index) bl.text = DeviceUI.Track("CONFIRM") + "\n" + Bank.Format(price);
                    else bl.text = DeviceUI.Track(u.parts[lvl + 1].ToUpperInvariant()) + "\n" + Bank.Format(price);
                    Style(b, maxed ? ButtonLook.Outline(HUDTheme.TextDim, CardBg) : _confirmUpgrade == index ? ButtonLook.Solid(HUDTheme.Heal, Ink)
                        : can ? ButtonLook.Solid(_accent, Ink) : ButtonLook.Outline(HUDTheme.Hot, CardBg));
                    b.interactable = !maxed && _car != null;
                });
            }
        }

        // ================================================================== interaction

        void SelectCar(OwnedCarData c)
        {
            _car = c;
            _confirm = false;
            _confirmUpgrade = -1;
            if (c != null)
            {
                _paint = c.Paint;
                _rims = CarMods.Rim(c.rims);
                _tint = CarMods.TintIndex(c.tint);
                _glow = CarMods.Glow(c.underglow);
            }
            if (_status != null) _status.text = "";
            Changed();
        }

        void Changed()
        {
            _confirm = false;
            if (_car != null)
            {
                var info = _car.Info ?? CarCatalog.Models[0];
                _preview?.Show(info.kind, _paint.Material, _rims.Material, CityRuntimeMaterials.TintedGlass(CarMods.Tints[_tint].opacity), _glow);
            }
            RefreshAll();
        }

        /// <summary>What the pending look changes cost (with the haggler discount).</summary>
        long PendingCost(out int changes)
        {
            changes = 0;
            if (_car == null) return 0;
            long cost = 0;
            if (_paint != null && _paint.id != _car.paint) { cost += CarMods.PaintPrice; changes++; }
            if (_rims != null && _rims != CarMods.Rim(_car.rims)) { cost += _rims.price; changes++; }
            if (_tint != CarMods.TintIndex(_car.tint)) { cost += CarMods.Tints[_tint].price; changes++; }
            if (_glow != null && _glow != CarMods.Glow(_car.underglow)) { cost += _glow.price; changes++; }
            return Shop.ShopService.Discounted(cost);
        }

        bool WorkOk(out string why)
        {
            why = null;
            if (_car == null) { why = "Pick a car."; return false; }
            return _shop == null || _shop.CanWorkOn(_car, out why);
        }

        bool Pay(long amount, string memo)
        {
            var acc = NetAccounts.Current;
            if (acc == null) { Close(); Armband.Open("Bank"); return false; }
            if (amount <= 0) return true;
            if (acc.balance < amount) { SetStatus("Insufficient funds: you need " + Bank.Format(amount - acc.balance) + " more.", HUDTheme.Hot); DeviceSounds.Deny(); return false; }
            if (!Bank.TryWithdraw(acc, amount, memo, out var err)) { SetStatus(string.IsNullOrEmpty(err) ? "Card declined." : err, HUDTheme.Hot); DeviceSounds.Deny(); return false; }
            NetAccounts.MarkChanged();
            DeviceSounds.Cash();
            _punch = 1f;
            return true;
        }

        void OnApply()
        {
            if (_car == null) return;
            if (_tab == RepairTab) { OnRepair(); return; }
            if (NetAccounts.EnsureSignedIn() == null) { Close(); Armband.Open("Bank"); return; }
            long cost = PendingCost(out int changes);
            if (changes == 0) { SetStatus("Nothing to change: pick a new paint, rims, tint or glow.", HUDTheme.TextDim); return; }
            if (!WorkOk(out var why)) { SetStatus(why, HUDTheme.Hot); DeviceSounds.Deny(); return; }
            if (!_confirm) { _confirm = true; _confirmT = 4f; RefreshAll(); return; }
            _confirm = false;
            if (!Pay(cost, (_shop != null ? _shop.DisplayName : "Mechanic") + ": " + _car.DisplayName + " restyle")) { RefreshAll(); return; }
            _car.paint = _paint.id;
            _car.rims = _rims.id == "stock" ? "" : _rims.id;
            _car.tint = _tint;
            _car.underglow = _glow.id ?? "";
            OwnedCars.Refit(_car);
            SetStatus($"Done. Your {_car.DisplayName} looks the part.", HUDTheme.Heal);
            HUDMessages.Show("CAR RESTYLED  " + _car.DisplayName.ToUpperInvariant(), HUDTheme.Heal);
            RefreshHeader();
            RefreshAll();
        }

        void OnUpgrade(int index)
        {
            if (_car == null) return;
            if (NetAccounts.EnsureSignedIn() == null) { Close(); Armband.Open("Bank"); return; }
            var u = CarMods.Upgrades[index];
            int lvl = CarMods.Level(_car, (CarUpgrade)index);
            if (lvl >= CarMods.MaxLevel) return;
            if (!WorkOk(out var why)) { SetStatus(why, HUDTheme.Hot); DeviceSounds.Deny(); return; }
            if (_confirmUpgrade != index) { _confirmUpgrade = index; _confirmT = 4f; RefreshAll(); return; }
            _confirmUpgrade = -1;
            long price = Shop.ShopService.Discounted(u.prices[lvl + 1]);
            if (!Pay(price, (_shop != null ? _shop.DisplayName : "Mechanic") + ": " + u.parts[lvl + 1] + " (" + _car.DisplayName + ")")) { RefreshAll(); return; }
            CarMods.SetLevel(_car, (CarUpgrade)index, lvl + 1);
            OwnedCars.Refit(_car);
            SetStatus(u.parts[lvl + 1] + " installed.", HUDTheme.Heal);
            HUDMessages.Show(u.name + " UPGRADED  " + u.parts[lvl + 1].ToUpperInvariant(), HUDTheme.Heal);
            RefreshHeader();
            RefreshAll();
        }

        void SetStatus(string msg, Color c)
        {
            if (_status == null) return;
            _status.text = msg;
            _status.color = c;
            _statusT = 7f;
        }

        protected override void Update()
        {
            base.Update();
            if (Closing) return;
            float dt = Time.unscaledDeltaTime;
            _panel.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, Fade);
            float drag = 0f;
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse != null)
            {
                var pos = mouse.position.ReadValue();
                if (mouse.leftButton.wasPressedThisFrame && RectTransformUtility.RectangleContainsScreenPoint(_previewImage.rectTransform, pos, null)) { _dragging = true; _lastMouse = pos; }
                if (!mouse.leftButton.isPressed) _dragging = false;
                if (_dragging) { drag = (pos.x - _lastMouse.x) * -0.35f; _lastMouse = pos; }
            }
#endif
            _preview?.Update(_dragging ? 0f : 14f, drag);
            if ((_confirm || _confirmUpgrade >= 0) && (_confirmT -= dt) <= 0f) { _confirm = false; _confirmUpgrade = -1; RefreshAll(); }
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

        // ================================================================== refresh

        void RefreshHeader()
        {
            var acc = NetAccounts.EnsureSignedIn();
            bool on = acc != null;
            _account.text = DeviceUI.Track(Bank.BankName.ToUpperInvariant() + (on ? "  //  HSC ID " + acc.username.ToUpperInvariant() : "  //  NOT SIGNED IN"));
            _account.color = on ? HUDTheme.TextDim : HUDTheme.Hot;
            _balance.gameObject.SetActive(on);
            _signIn.gameObject.SetActive(!on);
            if (on) _balance.text = Bank.Format(acc.balance);
        }

        void RefreshAll()
        {
            if (_name == null) return;
            foreach (var (car, frame, sub) in _rows)
            {
                frame.enabled = car == _car;
                var v = OwnedCars.VehicleOf(car);
                string where = car.stored || v == null ? "In storage" : _shop != null && (v.transform.position - _shop.BayCenter).sqrMagnitude < MechanicShop.WorkRadius * MechanicShop.WorkRadius ? "Here" : "Out in the city";
                int ups = car.engine + car.turbo + car.tires + car.brakes;
                float hp = CarDamage.Max - OwnedCars.DamageOf(car);
                string health = hp < CarDamage.Max - 0.5f ? "  //  <color=#" + HUDTheme.Hex(hp < CarDamage.CriticalBelow ? HUDTheme.Hot : HUDTheme.Warn) + ">" + Mathf.CeilToInt(hp) + "%</color>" : "";
                sub.text = car.plate + "  //  " + where + (ups > 0 ? "  //  +" + ups + " upgrades" : "") + health;
            }

            var c = _car;
            if (c == null)
            {
                _name.text = "NO CAR";
                _where.text = "";
                _summary.text = "";
                foreach (var bar in _bars) { bar.fill.anchorMax = new Vector2(0f, 1f); bar.boost.anchorMax = new Vector2(0f, 1f); bar.value.text = ""; }
            }
            else
            {
                var info = c.Info ?? CarCatalog.Models[0];
                _name.text = info.name.ToUpperInvariant();
                bool ok = WorkOk(out var why);
                _where.text = DeviceUI.Track(c.plate + "  //  " + (c.stored ? "TOWED FROM STORAGE" : ok ? "IN THE BAY" : "NOT HERE"));
                _where.color = ok ? _accent : HUDTheme.Hot;
                float[] baseV = { info.speedRating, info.accelRating, info.handlingRating, 0.5f };
                float[] mul = { CarMods.TopSpeedMul(c.turbo), CarMods.PowerMul(c.engine), CarMods.GripMul(c.tires), CarMods.BrakeMul(c.brakes) };
                for (int i = 0; i < _bars.Count; i++)
                {
                    float b = Mathf.Clamp01(baseV[i]), up = Mathf.Clamp01(baseV[i] * (1f + (mul[i] - 1f) * 2.2f));
                    _bars[i].fill.anchorMax = new Vector2(b, 1f);
                    _bars[i].boost.anchorMax = new Vector2(up, 1f);
                    _bars[i].value.text = mul[i] > 1.001f ? "+" + Mathf.RoundToInt((mul[i] - 1f) * 100f) + "%" : Mathf.RoundToInt(b * 10f) + " / 10";
                }
                _summary.text = ok ? $"{_paint.name}  //  {_rims.name} rims  //  {CarMods.Tints[_tint].name} tint  //  {(_glow == null || string.IsNullOrEmpty(_glow.id) ? "no underglow" : _glow.name + " glow")}"
                                   : why;
                _summary.color = ok ? HUDTheme.TextDim : HUDTheme.Hot;
            }

            for (int i = 0; i < _tabButtons.Count; i++)
                Style(_tabButtons[i].b, i == _tab ? ButtonLook.Solid(_accent, Ink) : ButtonLook.Outline(_accent, CardBg));
            foreach (var r in _tabRefresh) r();

            // Apply button (looks); performance parts have their own buttons.
            bool perf = _tab == PerfTab;
            _apply.gameObject.SetActive(!perf);
            var acc = NetAccounts.Current;
            if (_tab == RepairTab)
            {
                RefreshRepairButton(c, acc);
                return;
            }
            long cost = PendingCost(out int changes);
            _price.text = perf ? "" : changes == 0 ? "-" : Bank.Format(cost);
            _priceNote.text = perf ? "Upgrades are paid one at a time." : changes == 0 ? "Try something on: the preview shows it." : changes + " change" + (changes == 1 ? "" : "s");
            bool afford = acc != null && acc.balance >= cost;
            bool workOk = WorkOk(out _);
            _price.color = acc == null || afford ? _accent : HUDTheme.Hot;
            ButtonLook look;
            if (acc == null) { _applyLabel.text = DeviceUI.Track("SIGN IN TO PAY"); look = ButtonLook.Solid(_accent, Ink); }
            else if (c == null || changes == 0) { _applyLabel.text = DeviceUI.Track("NO CHANGES"); look = ButtonLook.Outline(HUDTheme.TextDim, CardBg); }
            else if (!workOk) { _applyLabel.text = DeviceUI.Track("BRING THE CAR HERE"); look = ButtonLook.Outline(HUDTheme.Hot, CardBg); }
            else if (!afford) { _applyLabel.text = DeviceUI.Track("CAN'T AFFORD"); look = ButtonLook.Outline(HUDTheme.Hot, CardBg); }
            else if (_confirm) { _applyLabel.text = DeviceUI.Track("CONFIRM  //  " + Bank.Format(cost)); look = ButtonLook.Solid(HUDTheme.Heal, Ink); }
            else { _applyLabel.text = DeviceUI.Track("APPLY") + "   " + Bank.Format(cost); look = ButtonLook.Solid(_accent, Ink); }
            _apply.colors = DeviceUI.Tints(look.bg, look.bgHover, look.bgPressed);
            _applyLabel.color = look.text;
        }

        void RefreshRepairButton(OwnedCarData c, NetAccount acc)
        {
            long cost = RepairPrice(c);
            bool need = cost > 0;
            bool afford = acc != null && acc.balance >= cost;
            _price.text = need ? Bank.Format(cost) : "-";
            _price.color = acc == null || afford || !need ? _accent : HUDTheme.Hot;
            _priceNote.text = need ? "Priced by the damage." : "Nothing to fix.";
            ButtonLook look;
            if (acc == null) { _applyLabel.text = DeviceUI.Track("SIGN IN TO PAY"); look = ButtonLook.Solid(_accent, Ink); }
            else if (c == null || !need) { _applyLabel.text = DeviceUI.Track("NOTHING TO FIX"); look = ButtonLook.Outline(HUDTheme.TextDim, CardBg); }
            else if (!WorkOk(out _)) { _applyLabel.text = DeviceUI.Track("BRING THE CAR HERE"); look = ButtonLook.Outline(HUDTheme.Hot, CardBg); }
            else if (!afford) { _applyLabel.text = DeviceUI.Track("CAN'T AFFORD"); look = ButtonLook.Outline(HUDTheme.Hot, CardBg); }
            else if (_confirm) { _applyLabel.text = DeviceUI.Track("CONFIRM  //  " + Bank.Format(cost)); look = ButtonLook.Solid(HUDTheme.Heal, Ink); }
            else { _applyLabel.text = DeviceUI.Track("REPAIR") + "   " + Bank.Format(cost); look = ButtonLook.Solid(_accent, Ink); }
            _apply.colors = DeviceUI.Tints(look.bg, look.bgHover, look.bgPressed);
            _applyLabel.color = look.text;
        }

        static void Style(Button b, ButtonLook look)
        {
            b.colors = DeviceUI.Tints(look.bg, look.bgHover, look.bgPressed);
            var t = b.GetComponentInChildren<Text>();
            if (t != null) t.color = look.text;
        }
    }
}
