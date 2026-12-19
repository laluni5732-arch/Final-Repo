using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Districts
{
    /// <summary>
    /// AUTOCAB on the armband (and laptop): pick where to go and a driverless cab comes to pick you up
    /// (see <see cref="TaxiService"/>). Paid rides go to your map waypoint, home, the nearest hospital, precinct or
    /// casino; the free ride always works but only goes to the Central Taxi Stand. While a cab is coming or driving
    /// you, the right side shows the ride with Cancel and Skip ride.
    /// </summary>
    public class TaxiApp : DeviceApp
    {
        public override string Name => "Taxi";
        public override string Description => "Call a cab, free ride to the stand";
        public override AppGlyph Glyph => AppGlyph.Car;
        public override Color AccentColor => Yellow;
        public override int Order => 11;
        public override Color BackgroundColor => Bg;

        static readonly Color Yellow = DeviceUI.Hex("#ffd02e"), Bg = DeviceUI.Hex("#0b0a05"), PanelBg = DeviceUI.Hex("#15130a"),
                              Border = DeviceUI.Hex("#3d3517"), TextMain = DeviceUI.Hex("#fff6d8"), TextDim = DeviceUI.Hex("#a39a78"),
                              Red = DeviceUI.Hex("#ff5d5d"), Green = DeviceUI.Hex("#53e39b");

        struct Row
        {
            public TaxiDestination dest;
            public string title;
            /// <summary>Why this one can't be called right now (null = it can).</summary>
            public string blocked;
        }

        RectTransform _left, _right, _list, _status, _buttons;
        Text _balance, _phase, _line1, _line2;
        Image _progress;
        readonly List<(Text detail, Row row)> _rowTexts = new List<(Text, Row)>();
        string _shownKey;
        TaxiPhase _shownPhase = (TaxiPhase)(-1);
        bool _shownSkip;
        float _nextRefresh, _pickupLength;

        public override void OnOpen()
        {
            var header = DeviceUI.Img(Root, DeviceUI.Hex("#070602"), null, "Header");
            header.rectTransform.TopStrip(0f, 92f);
            var badge = DeviceUI.Img(header.transform, Color.white, AppIcons.Get(AppGlyph.Car, Yellow), "Badge");
            badge.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(60f, 60f));
            var logo = DeviceUI.Text(header.transform, "AUTOCAB", DeviceFonts.Heavy, 32, TextMain, TextAnchor.MiddleLeft);
            logo.rectTransform.FillParent(118f, 0f, 0f, 16f);
            DeviceUI.AddGlow(logo, Yellow, 0.5f);
            var tag = DeviceUI.Text(header.transform, DeviceUI.Track("DRIVERLESS TAXIS // CITY NETWORK"), DeviceFonts.Display, 10, TextDim, TextAnchor.LowerLeft);
            tag.rectTransform.FillParent(120f, 0f, 0f, 14f);
            _balance = DeviceUI.Text(header.transform, "", DeviceFonts.BodyBold, 20, TextMain, TextAnchor.MiddleRight);
            _balance.rectTransform.FillParent(0f, 0f, 44f, 0f);
            var line = DeviceUI.Img(header.transform, Yellow.Alpha(0.5f), DeviceUI.GradientH, "Line");
            line.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1500f, 1f));

            var body = DeviceUI.Rect(Root, "Body").FillParent(0f, 92f, 0f, 0f);
            _left = DeviceUI.Rect(body, "Left");
            _left.anchorMin = Vector2.zero;
            _left.anchorMax = new Vector2(0.6f, 1f);
            _left.offsetMin = new Vector2(40f, 34f);
            _left.offsetMax = new Vector2(-12f, -26f);
            _right = DeviceUI.Rect(body, "Right");
            _right.anchorMin = new Vector2(0.6f, 0f);
            _right.anchorMax = Vector2.one;
            _right.offsetMin = new Vector2(12f, 34f);
            _right.offsetMax = new Vector2(-40f, -26f);

            var where = Card(_left, "WHERE TO?", Yellow);
            where.FillParent(0f, 0f, 0f, 0f);
            _list = DeviceUI.Rect(where, "Destinations");
            _list.FillParent(30f, 52f, 30f, 20f);

            var ride = Card(_right, "YOUR RIDE", Yellow);
            ride.TopStrip(0f, 300f);
            _status = DeviceUI.Rect(ride, "Status");
            _status.FillParent(30f, 52f, 30f, 24f);
            _phase = DeviceUI.Text(_status, "", DeviceFonts.Display, 12, TextDim, TextAnchor.UpperLeft);
            _phase.rectTransform.TopStrip(0f, 22f);
            _line1 = DeviceUI.Text(_status, "", DeviceFonts.BodyBold, 23, TextMain, TextAnchor.UpperLeft, true);
            _line1.rectTransform.TopStrip(26f, 60f);
            _line2 = DeviceUI.Text(_status, "", DeviceFonts.Body, 18, TextDim, TextAnchor.UpperLeft, true);
            _line2.rectTransform.TopStrip(90f, 50f);
            var track = DeviceUI.Img(_status, DeviceUI.Hex("#2a2510"), null, "Progress");
            track.rectTransform.TopStrip(146f, 6f);
            _progress = DeviceUI.Img(track.transform, Yellow, null, "Fill");
            _progress.rectTransform.anchorMin = Vector2.zero;
            _progress.rectTransform.anchorMax = new Vector2(0f, 1f);
            _progress.rectTransform.offsetMin = _progress.rectTransform.offsetMax = Vector2.zero;
            _buttons = DeviceUI.Rect(_status, "Buttons");
            _buttons.TopStrip(170f, 52f);

            var tips = Card(_right, "GOOD TO KNOW", TextDim);
            tips.FillParent(0f, 318f, 0f, 0f);
            var t = DeviceUI.Text(tips,
                "• Paid rides come out of your " + Bank.BankName + " account when you get in: " + Bank.Format(TaxiService.BaseFare) + " plus " + Bank.Format((long)TaxiService.FarePerKm) + " a kilometre.\n" +
                "• Out of money? The free ride always works, but it only goes to the " + TaxiService.StandName + " in Downtown.\n" +
                "• The cab pulls up on the street next to you. Get in the back and enjoy the drive, or skip the ride from here.\n" +
                "• Get out whenever you like: the cab drives off.",
                DeviceFonts.Body, 18, TextDim, TextAnchor.UpperLeft, true);
            t.rectTransform.FillParent(30f, 54f, 30f, 20f);
            t.lineSpacing = 1.1f;

            TaxiService.Changed += MarkDirty;
            Refresh(true);
        }

        public override void OnClose() => TaxiService.Changed -= MarkDirty;

        public override void OnUpdate()
        {
            if (Time.unscaledTime >= _nextRefresh) Refresh(false);
        }

        void MarkDirty() => _nextRefresh = 0f;

        RectTransform Card(RectTransform parent, string label, Color labelColor)
        {
            var panel = DeviceUI.Panel(parent, PanelBg, Border, label, DeviceUI.Chamfer);
            var l = DeviceUI.Text(panel.transform, DeviceUI.Track(label), DeviceFonts.Display, 11, labelColor, TextAnchor.UpperLeft);
            l.rectTransform.FillParent(30f, 24f, 0f, 0f);
            return panel.rectTransform;
        }

        // ================================================================== destinations

        static Vector3 PlayerPos
        {
            get
            {
                var pc = CityPlayerController.Active;
                return pc != null ? pc.transform.position : Vector3.zero;
            }
        }

        static Vector3 Street(Facility f) => f.curb.sqrMagnitude > 0.01f ? f.curb : f.door + f.outward * 2f;

        static float FlatDistance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        List<Row> Destinations()
        {
            var rows = new List<Row>();
            var from = PlayerPos;
            void Paid(string title, string name, Vector3 at)
            {
                var row = new Row { title = title, dest = new TaxiDestination { name = name, position = at } };
                long est = TaxiService.EstimateFare(at);
                if (FlatDistance(from, at) < 40f) row.blocked = "You're already there.";
                else if (NetAccounts.EnsureSignedIn() == null) row.blocked = "Sign in to " + Bank.BankName + " to pay.";
                else if (Bank.Balance < est) row.blocked = "Not enough money.";
                rows.Add(row);
            }

            if (MapWaypoint.Active)
            {
                string label = string.IsNullOrEmpty(MapWaypoint.Label) ? "Map waypoint" : MapWaypoint.Label;
                Paid("Map waypoint: " + label, label, MapWaypoint.Position);
            }

            // Home: the apartment, or the house / hotel room you made home.
            var home = CityFacilities.Find(DistrictState.Home);
            if (home != null) Paid("Home: " + home.name, home.name, Street(home));
            else
            {
                var city = Object.FindAnyObjectByType<CyberpunkCityGenerator>();
                if (city != null) Paid("Home: your apartment", "your apartment", city.SpawnPoint != null ? city.SpawnPoint.transform.position : city.FallbackSpawnPosition);
            }

            var hospital = CityFacilities.Nearest(FacilityKind.Hospital, from);
            if (hospital != null) Paid("Nearest hospital: " + hospital.name, hospital.name, Street(hospital));
            var police = CityFacilities.Nearest(FacilityKind.Police, from);
            if (police != null) Paid("Nearest precinct: " + police.name, police.name, Street(police));
            var casino = CityFacilities.Nearest(FacilityKind.Casino, from);
            if (casino != null) Paid("Casino: " + casino.name, casino.name, Street(casino));

            var free = new Row
            {
                title = "Free ride: " + TaxiService.StandName,
                dest = new TaxiDestination { name = TaxiService.StandName, free = true },
            };
            if (TaxiService.Stand is Vector3 stand)
            {
                free.dest.position = stand;
                if (FlatDistance(from, stand) < 40f) free.blocked = "You're at the stand.";
            }
            else free.blocked = "The stand isn't open yet.";
            rows.Add(free);
            return rows;
        }

        void BuildList(List<Row> rows)
        {
            DeviceUI.Clear(_list);
            _rowTexts.Clear();
            const float h = 92f;
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                bool free = row.dest.free;
                // The free ride sits at the bottom, set apart.
                float y = i * h + (free ? 14f : 0f);
                var bg = DeviceUI.Img(_list, free ? Yellow.Alpha(0.07f) : (i % 2 == 0 ? Color.white.Alpha(0.025f) : Color.clear), null, "Row");
                bg.rectTransform.TopStrip(y, h - 8f);
                if (free)
                {
                    var bar = DeviceUI.Img(bg.transform, Yellow, null, "Bar");
                    bar.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(4f, h - 8f));
                }
                var title = DeviceUI.Text(bg.transform, row.title, DeviceFonts.BodyBold, 21, free ? Yellow : TextMain, TextAnchor.UpperLeft);
                title.rectTransform.FillParent(18f, 14f, 250f, 0f);
                title.horizontalOverflow = HorizontalWrapMode.Wrap;
                title.verticalOverflow = VerticalWrapMode.Truncate;
                var detail = DeviceUI.Text(bg.transform, "", DeviceFonts.Body, 17, TextDim, TextAnchor.UpperLeft);
                detail.rectTransform.FillParent(18f, 48f, 250f, 0f);
                _rowTexts.Add((detail, row));

                bool can = row.blocked == null && !TaxiService.Busy;
                var look = can
                    ? (free ? ButtonLook.Solid(Yellow, DeviceUI.Hex("#1a1400")) : ButtonLook.Outline(Yellow, PanelBg))
                    : ButtonLook.Solid(DeviceUI.Hex("#221f12"), DeviceUI.Hex("#6f6852"));
                look.shape = DeviceUI.Chamfer;
                var dest = row.dest;
                var b = DeviceUI.Button(bg.transform, DeviceUI.Track(free ? "FREE RIDE" : "CALL CAB"), look, can ? () => Call(dest) : (System.Action)(() => Denied(row)), DeviceFonts.Display, 13, "Call");
                ((RectTransform)b.transform).Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(210f, 52f));
            }
        }

        void Call(TaxiDestination dest)
        {
            if (TaxiService.Call(dest, out var msg))
            {
                DeviceSounds.Success();
                HUDMessages.Show(msg, Yellow);
                Device?.Close();
            }
            else
            {
                DeviceSounds.Deny();
                Device?.Toast(msg, Red);
                Refresh(true);
            }
        }

        void Denied(Row row)
        {
            DeviceSounds.Deny();
            Device?.Toast(TaxiService.Busy ? "You've already got a cab." : row.blocked ?? "Can't call a cab right now.", Red);
        }

        // ================================================================== live data

        void Refresh(bool force)
        {
            _nextRefresh = Time.unscaledTime + 0.25f;
            _balance.text = NetAccounts.LoggedIn
                ? Bank.Format(Bank.Balance) + $"  <color=#{ColorUtility.ToHtmlStringRGB(TextDim)}>·  {Bank.BankName}</color>"
                : $"<color=#{ColorUtility.ToHtmlStringRGB(TextDim)}>Not signed in  ·  free rides only</color>";

            var rows = Destinations();
            var key = new System.Text.StringBuilder(TaxiService.Busy ? "busy|" : "idle|");
            foreach (var r in rows) key.Append(r.title).Append(r.blocked == null ? "+" : "-").Append('|');
            if (force || key.ToString() != _shownKey)
            {
                _shownKey = key.ToString();
                BuildList(rows);
            }
            var from = PlayerPos;
            for (int i = 0; i < _rowTexts.Count && i < rows.Count; i++)
            {
                var (detail, _) = _rowTexts[i];
                var r = rows[i];
                string dist = Distance(FlatDistance(from, r.dest.position));
                if (r.dest.free) detail.text = r.blocked ?? dist + "  ·  " + $"<color=#{ColorUtility.ToHtmlStringRGB(Green)}>no charge</color>";
                else
                {
                    string fare = "about " + Bank.Format(TaxiService.EstimateFare(r.dest.position));
                    detail.text = dist + "  ·  " + fare + (r.blocked != null ? $"  ·  <color=#{ColorUtility.ToHtmlStringRGB(Red)}>{r.blocked}</color>" : "");
                }
            }

            UpdateStatus(force);
        }

        static string Distance(float m) => m >= 1000f ? (m / 1000f).ToString("0.0") + " km" : Mathf.RoundToInt(m / 10f) * 10 + " m";

        void UpdateStatus(bool force)
        {
            var phase = TaxiService.Phase;
            bool skip = TaxiService.CanSkip;
            if (force || phase != _shownPhase || skip != _shownSkip)
            {
                if (phase != _shownPhase) _pickupLength = TaxiService.RemainingMetres;
                _shownPhase = phase;
                _shownSkip = skip;
                DeviceUI.Clear(_buttons);
                float x = 0f;
                void Btn(string label, Color accent, System.Action onClick)
                {
                    var look = ButtonLook.Outline(accent, PanelBg);
                    look.shape = DeviceUI.Chamfer;
                    var b = DeviceUI.Button(_buttons, DeviceUI.Track(label), look, onClick, DeviceFonts.Display, 13, label);
                    ((RectTransform)b.transform).Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(200f, 52f));
                    x += 216f;
                }
                if (phase == TaxiPhase.EnRoute || phase == TaxiPhase.Waiting)
                    Btn("CANCEL", Red, () => { TaxiService.Cancel(); Refresh(true); });
                if (phase == TaxiPhase.Riding)
                {
                    if (skip) Btn("SKIP RIDE", Yellow, () => { TaxiService.SkipRide(); Device?.Close(); });
                    Btn("PULL OVER", Red, () => { TaxiService.Cancel(); Refresh(true); });
                }
            }

            float m = TaxiService.RemainingMetres;
            string to = TaxiService.FreeRide ? TaxiService.StandName + " (free ride)" : TaxiService.DestinationName;
            float progress = _pickupLength > 1f ? 1f - Mathf.Clamp01(m / _pickupLength) : 0f;
            switch (phase)
            {
                case TaxiPhase.EnRoute:
                    _phase.text = DeviceUI.Track("ON ITS WAY");
                    _phase.color = Yellow;
                    _line1.text = "Your cab is " + Distance(m) + " away";
                    _line2.text = "Heading for " + to + ". Wait by the street.";
                    break;
                case TaxiPhase.Waiting:
                    _phase.text = DeviceUI.Track("WAITING FOR YOU");
                    _phase.color = Green;
                    _line1.text = "Your cab is here";
                    _line2.text = "Get in the back. Destination: " + to + ".";
                    progress = 1f;
                    break;
                case TaxiPhase.Riding:
                    _phase.text = DeviceUI.Track("ON THE ROAD");
                    _phase.color = Yellow;
                    _line1.text = to;
                    _line2.text = Distance(m) + " to go" + (TaxiService.FarePaid > 0 ? "  ·  fare paid " + Bank.Format(TaxiService.FarePaid) : "");
                    break;
                case TaxiPhase.Arrived:
                    _phase.text = DeviceUI.Track("ARRIVED");
                    _phase.color = Green;
                    _line1.text = to;
                    _line2.text = "Thanks for riding AUTOCAB.";
                    progress = 1f;
                    break;
                default:
                    _phase.text = DeviceUI.Track("NO RIDE BOOKED");
                    _phase.color = TextDim;
                    _line1.text = "Pick a destination";
                    _line2.text = "A cab is usually with you in well under a minute.";
                    progress = 0f;
                    break;
            }
            _progress.rectTransform.anchorMax = new Vector2(progress, 1f);
            _progress.color = _phase.color;
        }
    }
}
