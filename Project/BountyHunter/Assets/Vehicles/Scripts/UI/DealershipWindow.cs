using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Vehicles
{
    /// <summary>
    /// The dealership screen (talk to the salesperson): pick a model (live 3D preview you can drag round), a paint
    /// colour and where it goes (the loading zone outside, or storage at any public garage), then buy it from your
    /// bank account. Bought cars are yours: they never go back into the traffic and only you can drive them.
    /// </summary>
    public class DealershipWindow : OverlayWindow
    {
        public static DealershipWindow Showing => OverlayWindow.Current as DealershipWindow;
        /// <summary>The salesperson you're talking to (they keep looking at you).</summary>
        public static CarDealer CurrentDealer => Showing != null && Showing._dealership != null ? Showing._dealership.Dealer : null;

        protected override bool InteractCloses => true;
        protected override int SortingOrder => 61;

        const float W = 1440f, H = 820f, Pad = 28f, HeaderH = 100f, BodyY = 116f, FooterH = 46f;
        const float ListW = 420f, Gap = 22f, PreviewW = 600f, SideW = W - Pad * 2f - ListW - PreviewW - Gap * 2f;
        static readonly Color Ink = new Color(0.03f, 0.035f, 0.05f, 1f);
        static readonly Color CardBg = new Color(0.045f, 0.058f, 0.085f, 1f);
        static readonly string[] Greetings =
        {
            "Looking for wheels? Everything on the floor is street legal and ready tonight.",
            "Stealing cars is so last year. Own one: nobody takes it, it's always where you left it.",
            "Pick a ride, pick a colour. I'll have it waiting outside before you reach the door.",
            "Hunters get the good deals here. Well, the same deals. But with a smile.",
        };

        static CarDealership _pending;
        CarDealership _dealership;
        Color _accent;
        CarModelInfo _model;
        CarPaint _paint;
        bool _toGarage, _confirm;
        float _confirmT, _statusT, _punch;
        CarPreview _preview;
        bool _dragging;
        Vector2 _lastMouse;

        RectTransform _panel, _listContent, _swatches;
        RawImage _previewImage;
        Text _account, _balance, _name, _style, _desc, _paintName, _price, _priceNote, _buyLabel, _status, _owned;
        Button _signIn, _buy, _outside, _garage;
        readonly List<(CarModelInfo model, Image frame, Text price)> _rows = new List<(CarModelInfo, Image, Text)>();
        readonly List<(CarPaint paint, Image ring)> _swatchViews = new List<(CarPaint, Image)>();
        readonly List<(RectTransform fill, Text value)> _bars = new List<(RectTransform, Text)>();

        public static void Open(CarDealership d)
        {
            if (d == null) return;
            _pending = d;
            OverlayWindow.Open<DealershipWindow>();
        }

        protected override void Build(RectTransform screen)
        {
            _dealership = _pending;
            _pending = null;
            _accent = _dealership != null ? _dealership.Accent : HUDTheme.Accent;
            _model = CarCatalog.Models[Mathf.Min(2, CarCatalog.Models.Length - 1)];
            _paint = CarCatalog.Paints[4];
            _preview = new CarPreview(1200, 660);

            DeviceUI.Img(screen, new Color(0.01f, 0.015f, 0.03f, 0.84f), null, "Dim", raycast: true).rectTransform.FillParent();
            _panel = HUDTheme.Img("Dealership", screen, HUDTheme.Panel, HUDTheme.PanelBg, raycast: true).rectTransform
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
            var note = DeviceUI.Text(_panel, "Paid from your " + Bank.BankName + " account  ·  store and take out your cars at any public garage (P on the map)",
                DeviceFonts.Body, 16, HUDTheme.TextDim.WithAlpha(0.8f), TextAnchor.MiddleRight);
            note.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-Pad, 6f), new Vector2(760f, FooterH - 10f));

            NetAccounts.DataChanged += OnAccountChanged;
            NetAccounts.SessionChanged += OnAccountChanged;
            Select(_model);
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
            RefreshRows();
            RefreshSide();
        }

        // ================================================================== building

        void BuildHeader()
        {
            var badge = HUDTheme.Img("Badge", _panel, HUDTheme.Panel, _accent.WithAlpha(0.14f));
            badge.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -20f), new Vector2(58f, 58f));
            HUDTheme.Img("Badge Frame", badge.transform, HUDTheme.Frame, _accent.WithAlpha(0.85f)).rectTransform.Fill();
            HUDTheme.Img("Car", badge.transform, Minimap.IconSprite(MinimapIcon.Car), _accent).rectTransform.Fill(9f);

            var title = DeviceUI.Text(_panel, (_dealership != null ? _dealership.DisplayName : "Car Dealership").ToUpperInvariant(), DeviceFonts.Heavy, 30, HUDTheme.TextMain, TextAnchor.UpperLeft);
            title.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad + 76f, -16f), new Vector2(820f, 40f));
            DeviceUI.AddGlow(title, _accent, 0.45f);
            string dealer = _dealership != null ? _dealership.DealerName : "Sales";
            string line = Greetings[Random.Range(0, Greetings.Length)];
            var who = _dealership != null ? _dealership.Dealer : null;
            // The greetings are fixed lines (baked by VoiceLines below), so the text itself is read aloud.
            if (who != null) Voices.Voice.Say(who.Voice, line, who.Mouth);
            var greet = DeviceUI.Text(_panel, "<color=#" + HUDTheme.Hex(_accent) + ">" + dealer + ":</color>  \"" + line + "\"",
                DeviceFonts.Body, 18, HUDTheme.TextDim, TextAnchor.UpperLeft);
            greet.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad + 78f, -58f), new Vector2(920f, 26f));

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
            var area = DeviceUI.Rect(_panel, "Models").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -BodyY), new Vector2(ListW, h));
            var scroll = DeviceUI.Scroll(area, out _listContent, 8f, new RectOffset(0, 6, 0, 8), _accent.WithAlpha(0.6f));
            ((RectTransform)scroll.transform).FillParent();
            scroll.scrollSensitivity = 28f;
            foreach (var m in CarCatalog.Models)
            {
                var rt = DeviceUI.Rect(_listContent, "Row " + m.name);
                rt.Layout(78f);
                var bg = HUDTheme.Img("Bg", rt, HUDTheme.Panel, HUDTheme.SlotBg);
                bg.rectTransform.Fill();
                var frame = HUDTheme.Img("Selected", rt, HUDTheme.Frame, _accent);
                frame.rectTransform.Fill();
                frame.enabled = false;
                HUDTheme.Img("Icon", rt, Minimap.IconSprite(MinimapIcon.Car), HUDTheme.TextDim).rectTransform
                    .Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(34f, 34f));
                var name = DeviceUI.Text(rt, m.name, DeviceFonts.BodyBold, 22, HUDTheme.TextMain, TextAnchor.UpperLeft);
                name.rectTransform.FillParent(62f, 10f, 140f, 0f);
                var sub = DeviceUI.Text(rt, m.bodyStyle + "  ·  " + m.Seats + " seats", DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.UpperLeft);
                sub.rectTransform.FillParent(62f, 42f, 140f, 0f);
                var price = DeviceUI.Text(rt, "", DeviceFonts.Display, 16, _accent, TextAnchor.MiddleRight);
                price.rectTransform.FillParent(0f, 0f, 18f, 0f);
                var model = m;
                DeviceUI.Clickable(rt, () => Select(model), bg, HUDTheme.SlotBg, HUDTheme.SlotBgHover);
                _rows.Add((m, frame, price));
            }
        }

        void BuildPreview()
        {
            float x = Pad + ListW + Gap;
            var frame = HUDTheme.Img("Preview", _panel, HUDTheme.Panel, new Color(0.02f, 0.03f, 0.05f, 1f)).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -BodyY), new Vector2(PreviewW, 330f));
            _previewImage = HUDTheme.Rect("Render", frame).Fill(2f).gameObject.AddComponent<RawImage>();
            _previewImage.texture = _preview.Texture;
            _previewImage.raycastTarget = true;
            HUDTheme.Img("Frame", frame, HUDTheme.Frame, _accent.WithAlpha(0.35f)).rectTransform.Fill();

            _name = DeviceUI.Text(_panel, "", DeviceFonts.Heavy, 28, Color.white, TextAnchor.UpperLeft);
            _name.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -BodyY - 344f), new Vector2(PreviewW, 38f));
            DeviceUI.AddGlow(_name, _accent, 0.4f);
            _style = DeviceUI.Text(_panel, "", DeviceFonts.Display, 11, _accent, TextAnchor.UpperLeft);
            _style.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -BodyY - 384f), new Vector2(PreviewW, 18f));
            _desc = DeviceUI.Text(_panel, "", DeviceFonts.Body, 18, new Color(0.84f, 0.89f, 0.94f), TextAnchor.UpperLeft, wrap: true);
            _desc.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -BodyY - 408f), new Vector2(PreviewW, 50f));

            string[] labels = { "TOP SPEED", "ACCELERATION", "HANDLING" };
            for (int i = 0; i < labels.Length; i++)
            {
                float y = -BodyY - 470f - i * 30f;
                var l = DeviceUI.Text(_panel, DeviceUI.Track(labels[i]), DeviceFonts.Display, 10, HUDTheme.TextDim, TextAnchor.MiddleLeft);
                l.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(170f, 20f));
                var track = DeviceUI.Img(_panel, HUDTheme.TrackBg, null, "Track");
                track.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x + 170f, y - 6f), new Vector2(PreviewW - 250f, 8f));
                var fill = DeviceUI.Img(track.rectTransform, _accent, null, "Fill").rectTransform;
                fill.anchorMin = Vector2.zero;
                fill.anchorMax = new Vector2(0f, 1f);
                fill.offsetMin = fill.offsetMax = Vector2.zero;
                var v = DeviceUI.Text(_panel, "", DeviceFonts.BodyBold, 16, HUDTheme.TextMain, TextAnchor.MiddleRight);
                v.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x + PreviewW - 70f, y), new Vector2(70f, 20f));
                _bars.Add((fill, v));
            }
            _owned = DeviceUI.Text(_panel, "", DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.UpperLeft);
            _owned.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -BodyY - 562f), new Vector2(PreviewW, 24f));
        }

        void BuildSide()
        {
            float x = Pad + ListW + Gap + PreviewW + Gap, h = H - BodyY - FooterH;
            var side = HUDTheme.Img("Order", _panel, HUDTheme.Panel, CardBg).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -BodyY), new Vector2(SideW, h));
            HUDTheme.Img("Frame", side, HUDTheme.Frame, Color.white.WithAlpha(0.07f)).rectTransform.Fill();

            var pl = DeviceUI.Text(side, DeviceUI.Track("PAINT"), DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperLeft);
            pl.rectTransform.TopStrip(18f, 18f, 18f, 18f);
            _swatches = DeviceUI.Rect(side, "Swatches").TopStrip(42f, 150f, 18f, 18f);
            int cols = 4;
            float sw = (SideW - 36f - (cols - 1) * 8f) / cols;
            for (int i = 0; i < CarCatalog.Paints.Length; i++)
            {
                var p = CarCatalog.Paints[i];
                var rt = DeviceUI.Rect(_swatches, "Paint " + p.id).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2((i % cols) * (sw + 8f), -(i / cols) * 48f), new Vector2(sw, 40f));
                var chip = DeviceUI.Img(rt, p.Swatch, DeviceUI.Chamfer, "Chip");
                chip.rectTransform.FillParent(3f, 3f, 3f, 3f);
                var ring = DeviceUI.Img(rt, Color.white, DeviceUI.ChamferBorder, "Ring");
                ring.rectTransform.FillParent();
                var paint = p;
                DeviceUI.Clickable(rt, () => SelectPaint(paint));
                _swatchViews.Add((p, ring));
            }
            _paintName = DeviceUI.Text(side, "", DeviceFonts.BodyBold, 18, HUDTheme.TextMain, TextAnchor.UpperLeft);
            _paintName.rectTransform.TopStrip(194f, 24f, 18f, 18f);

            var dl = DeviceUI.Text(side, DeviceUI.Track("DELIVERY"), DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperLeft);
            dl.rectTransform.TopStrip(236f, 18f, 18f, 18f);
            _outside = DeviceUI.Button(side, DeviceUI.Track("LOADING ZONE OUTSIDE"), ButtonLook.Outline(_accent, CardBg), () => SetDelivery(false), DeviceFonts.Display, 11);
            ((RectTransform)_outside.transform).TopStrip(260f, 34f, 18f, 18f);
            _garage = DeviceUI.Button(side, DeviceUI.Track("STORE AT A GARAGE"), ButtonLook.Outline(_accent, CardBg), () => SetDelivery(true), DeviceFonts.Display, 11);
            ((RectTransform)_garage.transform).TopStrip(300f, 34f, 18f, 18f);

            HUDTheme.Img("Divider", side, null, new Color(1f, 1f, 1f, 0.07f)).rectTransform
                .Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 210f), new Vector2(SideW - 36f, 1f));
            var tl = DeviceUI.Text(side, DeviceUI.Track("PRICE"), DeviceFonts.Display, 12, HUDTheme.TextDim, TextAnchor.MiddleLeft);
            tl.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(18f, 160f), new Vector2(140f, 40f));
            _price = DeviceUI.Text(side, "", DeviceFonts.Heavy, 28, _accent, TextAnchor.MiddleRight);
            _price.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 160f), new Vector2(SideW - 120f, 40f));
            _priceNote = DeviceUI.Text(side, "", DeviceFonts.Body, 15, HUDTheme.Heal, TextAnchor.MiddleRight);
            _priceNote.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 134f), new Vector2(SideW - 36f, 24f));
            _buy = DeviceUI.Button(side, "", ButtonLook.Solid(_accent, Ink), OnBuy, DeviceFonts.Display, 15, "Buy");
            ((RectTransform)_buy.transform).Place(Vector2.zero, Vector2.zero, new Vector2(18f, 72f), new Vector2(SideW - 36f, 54f));
            _buyLabel = _buy.GetComponentInChildren<Text>();
            _status = DeviceUI.Text(side, "", DeviceFonts.Body, 16, HUDTheme.Heal, TextAnchor.MiddleCenter, wrap: true);
            _status.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(18f, 8f), new Vector2(SideW - 36f, 60f));
        }

        // ================================================================== interaction

        void Select(CarModelInfo m)
        {
            _model = m;
            _confirm = false;
            _status.text = "";
            RefreshRows();
            RefreshSide();
            _preview?.Show(m.kind, _paint.Material);
        }

        void SelectPaint(CarPaint p)
        {
            _paint = p;
            _confirm = false;
            RefreshSide();
            _preview?.Show(_model.kind, p.Material);
        }

        void SetDelivery(bool garage)
        {
            _toGarage = garage;
            _confirm = false;
            RefreshSide();
        }

        void OnBuy()
        {
            if (NetAccounts.EnsureSignedIn() == null)
            {
                Close();
                Armband.Open("Bank");
                return;
            }
            if (!_confirm)
            {
                _confirm = true;
                _confirmT = 4f;
                RefreshSide();
                return;
            }
            _confirm = false;
            string msg;
            OwnedCarData car = null;
            if (_dealership != null) car = _dealership.Buy(_model, _paint, _toGarage, out msg);
            else msg = "This dealership is closed.";
            SetStatus(msg, car != null ? HUDTheme.Heal : HUDTheme.Hot);
            if (car != null)
            {
                _punch = 1f;
                if (!_toGarage)
                {
                    var v = OwnedCars.VehicleOf(car);
                    if (v != null) MapWaypoint.Set(v.transform.position, "Your new " + _model.name);
                }
            }
            else DeviceSounds.Deny();
            RefreshHeader();
            RefreshRows();
            RefreshSide();
        }

        void SetStatus(string msg, Color c)
        {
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
            if (_confirm && (_confirmT -= dt) <= 0f) { _confirm = false; RefreshSide(); }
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

        void RefreshRows()
        {
            var acc = NetAccounts.Current;
            foreach (var (model, frame, price) in _rows)
            {
                long p = Shop.ShopService.Discounted(model.price);
                price.text = Bank.Format(p);
                price.color = acc != null && acc.balance < p ? HUDTheme.Hot : _accent;
                frame.enabled = model == _model;
            }
        }

        void RefreshSide()
        {
            var m = _model;
            _name.text = m.name.ToUpperInvariant();
            _style.text = DeviceUI.Track(m.bodyStyle.ToUpperInvariant() + "  ·  " + m.Seats + " SEATS");
            _desc.text = m.blurb;
            float[] vals = { m.speedRating, m.accelRating, m.handlingRating };
            for (int i = 0; i < _bars.Count; i++)
            {
                _bars[i].fill.anchorMax = new Vector2(Mathf.Clamp01(vals[i]), 1f);
                _bars[i].value.text = Mathf.RoundToInt(vals[i] * 10f) + " / 10";
            }
            int owned = 0;
            foreach (var c in OwnedCars.All) if (c.model == m.id) owned++;
            _owned.text = OwnedCars.Count == 0 ? "You don't own any cars yet." : $"You own {OwnedCars.Count} car{(OwnedCars.Count == 1 ? "" : "s")}" + (owned > 0 ? $"  ·  {owned} of these" : "");

            foreach (var (paint, ring) in _swatchViews) ring.color = paint == _paint ? Color.white : new Color(1f, 1f, 1f, 0.12f);
            _paintName.text = _paint.name;

            var on = ButtonLook.Solid(_accent, Ink);
            var off = ButtonLook.Outline(_accent, CardBg);
            Style(_outside, _toGarage ? off : on);
            Style(_garage, _toGarage ? on : off);

            long list = m.price, price = Shop.ShopService.Discounted(m.price);
            _price.text = Bank.Format(price);
            _priceNote.text = price < list ? "Haggler discount: " + Bank.Format(list - price) + " off" : "";
            var acc = NetAccounts.Current;
            bool afford = acc != null && acc.balance >= price;
            _price.color = acc == null || afford ? _accent : HUDTheme.Hot;
            ButtonLook look;
            if (acc == null) { _buyLabel.text = DeviceUI.Track("SIGN IN TO BUY"); look = ButtonLook.Solid(_accent, Ink); }
            else if (!afford) { _buyLabel.text = DeviceUI.Track("CAN'T AFFORD"); look = ButtonLook.Outline(HUDTheme.Hot, CardBg); }
            else if (_confirm) { _buyLabel.text = DeviceUI.Track("CONFIRM  ·  " + Bank.Format(price)); look = ButtonLook.Solid(HUDTheme.Heal, Ink); }
            else { _buyLabel.text = DeviceUI.Track("BUY") + "   " + Bank.Format(price); look = ButtonLook.Solid(_accent, Ink); }
            _buy.colors = DeviceUI.Tints(look.bg, look.bgHover, look.bgPressed);
            _buyLabel.color = look.text;
            _buy.interactable = acc == null || afford;
        }

        static void Style(Button b, ButtonLook look)
        {
            b.colors = DeviceUI.Tints(look.bg, look.bgHover, look.bgPressed);
            var t = b.GetComponentInChildren<Text>();
            if (t != null) t.color = look.text;
        }

        // ================================================================== baked voice lines

        [Voices.VoiceScript]
        static IEnumerable<Voices.ScriptedLine> VoiceLines()
        {
            foreach (var v in CarDealership.DealerVoices())
                foreach (var g in Greetings) yield return new Voices.ScriptedLine(v, g, null, "City: car dealer");
        }
    }
}
