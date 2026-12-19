using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Vehicles
{
    /// <summary>
    /// The parking terminal in a public garage: every car you own with where it is. Store the one parked on the
    /// lift, bring up any stored car, tow one in from the city (paid) or set a waypoint to it.
    /// </summary>
    public class GarageWindow : OverlayWindow
    {
        protected override bool InteractCloses => true;
        protected override int SortingOrder => 61;

        const float W = 1080f, H = 720f, Pad = 28f, HeaderH = 100f, BodyY = 150f, FooterH = 46f;
        static readonly Color Ink = new Color(0.03f, 0.035f, 0.05f, 1f);
        static readonly Color Accent = PublicGarage.Accent;

        static PublicGarage _pending;
        PublicGarage _garage;
        RectTransform _panel, _list;
        Text _bay, _status, _balance;
        float _statusT, _refreshT;
        string _lastKey;

        public static void Open(PublicGarage g)
        {
            if (g == null) return;
            _pending = g;
            OverlayWindow.Open<GarageWindow>();
        }

        protected override void Build(RectTransform screen)
        {
            _garage = _pending;
            _pending = null;
            DeviceUI.Img(screen, new Color(0.01f, 0.015f, 0.03f, 0.84f), null, "Dim", raycast: true).rectTransform.FillParent();
            _panel = HUDTheme.Img("Garage", screen, HUDTheme.Panel, HUDTheme.PanelBg, raycast: true).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(W, H));
            HUDTheme.Img("Frame", _panel, HUDTheme.Frame, Accent.WithAlpha(0.45f)).rectTransform.Fill();
            HUDTheme.Img("Top Accent", _panel, null, Accent).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -1f), new Vector2(180f, 3f));

            var badge = HUDTheme.Img("Badge", _panel, HUDTheme.Panel, new Color(0.06f, 0.18f, 0.55f));
            badge.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -20f), new Vector2(58f, 58f));
            HUDTheme.Img("Badge Frame", badge.transform, HUDTheme.Frame, Color.white.WithAlpha(0.85f)).rectTransform.Fill();
            DeviceUI.Text(badge.transform, "P", DeviceFonts.Heavy, 32, Color.white, TextAnchor.MiddleCenter).rectTransform.FillParent();
            var title = DeviceUI.Text(_panel, (_garage != null ? _garage.DisplayName : "Public Garage").ToUpperInvariant(), DeviceFonts.Heavy, 30, HUDTheme.TextMain, TextAnchor.UpperLeft);
            title.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad + 76f, -16f), new Vector2(700f, 40f));
            DeviceUI.AddGlow(title, Accent, 0.45f);
            var tag = DeviceUI.Text(_panel, "Automated parking  ·  your cars are stored safely and can be collected at any public garage", DeviceFonts.Body, 18, HUDTheme.TextDim, TextAnchor.UpperLeft);
            tag.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad + 78f, -58f), new Vector2(820f, 26f));
            _balance = DeviceUI.Text(_panel, "", DeviceFonts.Display, 12, HUDTheme.TextDim, TextAnchor.UpperRight);
            _balance.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-Pad, -24f), new Vector2(360f, 20f));
            HUDTheme.Img("Divider", _panel, null, new Color(1f, 1f, 1f, 0.08f)).rectTransform
                .Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -HeaderH), new Vector2(W - Pad * 2f, 1f));

            _bay = DeviceUI.Text(_panel, "", DeviceFonts.Display, 12, Accent, TextAnchor.MiddleLeft);
            _bay.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -HeaderH - 10f), new Vector2(W - Pad * 2f, 30f));

            var area = DeviceUI.Rect(_panel, "Cars").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -BodyY), new Vector2(W - Pad * 2f, H - BodyY - FooterH - 40f));
            var scroll = DeviceUI.Scroll(area, out _list, 8f, new RectOffset(0, 6, 0, 8), Accent.WithAlpha(0.6f));
            ((RectTransform)scroll.transform).FillParent();

            _status = DeviceUI.Text(_panel, "", DeviceFonts.BodyBold, 17, HUDTheme.Heal, TextAnchor.MiddleCenter, wrap: true);
            _status.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, FooterH), new Vector2(W - Pad * 2f, 40f));
            var k = HUDTheme.Hex(Accent);
            var foot = DeviceUI.Text(_panel, $"Drive onto the lift, get out, then STORE.  <color=#{k}>{Keybinds.Name(GameAction.Interact)}</color> / <color=#{k}>ESC</color>  close",
                DeviceFonts.Body, 17, HUDTheme.TextDim, TextAnchor.MiddleLeft);
            foot.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(Pad, 6f), new Vector2(W - Pad * 2f, FooterH - 10f));

            OwnedCars.Changed += Rebuild;
            Rebuild();
        }

        protected override void OnClosing() => OwnedCars.Changed -= Rebuild;

        protected override void Update()
        {
            base.Update();
            if (Closing) return;
            float dt = Time.unscaledDeltaTime;
            _panel.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, Fade);
            if (_statusT > 0f)
            {
                _statusT -= dt;
                var c = _status.color;
                c.a = Mathf.Clamp01(_statusT / 0.6f);
                _status.color = c;
            }
            // Distances and the lift change while it's open: refresh a few times a second.
            if ((_refreshT -= dt) <= 0f)
            {
                _refreshT = 0.25f;
                string key = StateKey();
                if (key != _lastKey) Rebuild();
            }
        }

        string StateKey()
        {
            var sb = new System.Text.StringBuilder();
            var lifted = _garage != null ? _garage.CarOnLift() : null;
            sb.Append(_garage != null && _garage.Busy).Append(lifted != null ? lifted.name : "-").Append(NetAccounts.Current?.balance ?? -1);
            var me = CityPlayerController.Active != null ? CityPlayerController.Active.transform.position : Vector3.zero;
            foreach (var c in OwnedCars.All)
            {
                var v = OwnedCars.VehicleOf(c);
                sb.Append(c.id).Append(c.stored);
                if (v != null) sb.Append(Mathf.RoundToInt(Vector3.Distance(v.transform.position, me) / 10f)).Append(v.Driven);
            }
            return sb.ToString();
        }

        void SetStatus(string msg, Color c)
        {
            _status.text = msg;
            _status.color = c;
            _statusT = 6f;
        }

        void Rebuild()
        {
            if (Closing || _list == null) return;
            _lastKey = StateKey();
            DeviceUI.Clear(_list);
            var acc = NetAccounts.Current;
            _balance.text = DeviceUI.Track(acc != null ? Bank.BankName.ToUpperInvariant() + "  " + Bank.Format(acc.balance) : Bank.BankName.ToUpperInvariant() + "  //  NOT SIGNED IN");

            var onLift = _garage != null ? _garage.CarOnLift() : null;
            if (_garage != null && _garage.Busy) _bay.text = DeviceUI.Track("LIFT  ·  " + (_garage.BusyText ?? "WORKING...").ToUpperInvariant());
            else if (onLift != null) _bay.text = DeviceUI.Track("LIFT  ·  " + (OwnedCars.IsMine(onLift) ? "YOUR " + OwnedCars.DataOf(onLift).DisplayName.ToUpperInvariant() + " IS ON THE LIFT" : "A CAR THAT ISN'T YOURS IS ON THE LIFT"));
            else _bay.text = DeviceUI.Track("LIFT  ·  CLEAR");

            if (OwnedCars.Count == 0)
            {
                var none = DeviceUI.Text(_list, "You don't own any cars yet.\nBuy one at a car dealership (the car icons on your map) and it can be stored here.",
                    DeviceFonts.Body, 20, HUDTheme.TextDim, TextAnchor.MiddleCenter, wrap: true);
                none.Layout(140f);
                return;
            }
            var me = CityPlayerController.Active != null ? CityPlayerController.Active.transform.position : Vector3.zero;
            // Cars on this lift first, then stored, then out in the city.
            var cars = new List<OwnedCarData>(OwnedCars.All);
            cars.Sort((a, b) => Rank(a).CompareTo(Rank(b)));
            int Rank(OwnedCarData c)
            {
                var v = OwnedCars.VehicleOf(c);
                return v != null && v == onLift ? 0 : c.stored ? 1 : 2;
            }
            foreach (var c in cars) Row(c, onLift, me);
        }

        void Row(OwnedCarData c, CityVehicle onLift, Vector3 me)
        {
            var info = c.Info;
            var v = OwnedCars.VehicleOf(c);
            var rt = DeviceUI.Rect(_list, "Car " + c.plate);
            rt.Layout(86f);
            HUDTheme.Img("Bg", rt, HUDTheme.Panel, HUDTheme.SlotBg).rectTransform.Fill();
            var chip = DeviceUI.Img(rt, c.Paint.Swatch, DeviceUI.Chamfer, "Paint");
            chip.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(52f, 52f));
            HUDTheme.Img("Car", chip.transform, Minimap.IconSprite(MinimapIcon.Car), new Color(0f, 0f, 0f, 0.55f)).rectTransform.Fill(8f);
            var name = DeviceUI.Text(rt, c.DisplayName + "   <color=#" + HUDTheme.Hex(HUDTheme.TextDim) + ">" + c.Paint.name + "  ·  " + c.plate + "</color>",
                DeviceFonts.BodyBold, 22, HUDTheme.TextMain, TextAnchor.UpperLeft);
            name.rectTransform.FillParent(84f, 12f, 330f, 0f);
            string where;
            Color wc;
            if (v != null && v == onLift) { where = "On this garage's lift"; wc = Accent; }
            else if (c.stored) { where = "In storage" + (string.IsNullOrEmpty(c.garage) ? "" : "  ·  last parked at " + c.garage); wc = HUDTheme.Heal; }
            else if (v != null)
            {
                float d = Vector3.Distance(v.transform.position, me);
                where = (v.Driven ? "Being driven" : "Parked in the city") + "  ·  " + (d >= 1000f ? (d / 1000f).ToString("0.0") + " km" : Mathf.RoundToInt(d) + " m") + " away";
                wc = HUDTheme.Warn;
            }
            else { where = "Unknown"; wc = HUDTheme.TextDim; }
            var w = DeviceUI.Text(rt, where, DeviceFonts.Body, 17, wc, TextAnchor.UpperLeft);
            w.rectTransform.FillParent(84f, 46f, 330f, 0f);

            // Buttons on the right.
            float bx = -16f;
            Button Btn(string label, ButtonLook look, System.Action act, bool enabled, float width = 150f)
            {
                var b = DeviceUI.Button(rt, DeviceUI.Track(label), look, act, DeviceFonts.Display, 12);
                ((RectTransform)b.transform).Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(bx, 0f), new Vector2(width, 40f));
                bx -= width + 10f;
                b.interactable = enabled;
                return b;
            }
            var solid = ButtonLook.Solid(Accent, Ink);
            var outline = ButtonLook.Outline(Accent, HUDTheme.SlotBg);
            var dim = ButtonLook.Outline(new Color(1f, 1f, 1f, 0.25f), HUDTheme.SlotBg);
            if (_garage == null) return;
            if (v != null && v == onLift)
            {
                string why = _garage.CheckStore(c);
                Btn(why == null ? "STORE" : "STORE", why == null ? solid : dim, () => Act(_garage.Store(c, out var m), m), why == null);
                if (why != null) w.text = where + "  ·  " + why;
            }
            else if (c.stored)
            {
                string why = _garage.CheckRetrieve(c);
                Btn("TAKE OUT", why == null ? solid : dim, () => Act(_garage.Retrieve(c, out var m), m), why == null);
                if (why != null) w.text = where + "  ·  " + why;
            }
            else if (v != null)
            {
                string why = _garage.CheckTow(c);
                long fee = Shop.ShopService.Discounted(PublicGarage.TowFee);
                Btn("TOW IN  " + Bank.Format(fee), why == null ? outline : dim, () => Act(_garage.Tow(c, out var m), m), why == null, 190f);
                Btn("WAYPOINT", outline, () =>
                {
                    var car = OwnedCars.VehicleOf(c);
                    if (car == null) return;
                    MapWaypoint.Set(car.transform.position, "Your " + c.DisplayName);
                    SetStatus("Waypoint set to your " + c.DisplayName + ".", Accent);
                }, true, 130f);
            }
        }

        void Act(bool ok, string message)
        {
            SetStatus(message, ok ? HUDTheme.Heal : HUDTheme.Hot);
            if (!ok) DeviceSounds.Deny();
            Rebuild();
        }
    }
}
