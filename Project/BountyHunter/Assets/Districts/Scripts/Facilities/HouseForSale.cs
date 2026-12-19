using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Districts
{
    /// <summary>
    /// The FOR SALE sign on a house's front lawn. Look at it and press Interact for the listing: price, what comes
    /// with it (private garage, gun locker, storage chest, a bed that saves), and a Buy button paid from your bank.
    /// Once bought it reads SOLD and the house, its storage and its garage open only for you.
    /// </summary>
    public class HouseForSale : CityInteractable
    {
        public string facilityId;
        Text _title, _price, _line;
        bool _shownOwned, _first = true;

        public Facility House => CityFacilities.Find(facilityId);

        public static HouseForSale Create(Transform parent, Vector3 ground, Vector3 outward, Facility f)
        {
            outward.y = 0f;
            if (outward.sqrMagnitude < 1e-4f) outward = Vector3.forward;
            var go = new GameObject("For Sale Sign - " + f.name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(ground, Quaternion.LookRotation(outward.normalized, Vector3.up));
            var s = go.AddComponent<HouseForSale>();
            s.facilityId = f.id;

            var wood = DistrictMaterials.Lit(new Color(0.85f, 0.85f, 0.82f), 0f, 0.3f);
            var zc = CityZones.Get(f.zone).color;
            Part(go.transform, "Post", new Vector3(-0.75f, 0.9f, 0f), new Vector3(0.09f, 1.8f, 0.09f), wood);
            Part(go.transform, "Post", new Vector3(0.75f, 0.9f, 0f), new Vector3(0.09f, 1.8f, 0.09f), wood);
            Part(go.transform, "Board", new Vector3(0f, 1.35f, 0f), new Vector3(1.7f, 0.95f, 0.06f), DistrictMaterials.Lit(new Color(0.06f, 0.07f, 0.1f), 0.2f, 0.6f));
            Part(go.transform, "Trim", new Vector3(0f, 1.85f, 0f), new Vector3(1.75f, 0.06f, 0.08f), DistrictMaterials.Glow(zc, 3f));

            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, 1.2f, 0f);
            col.size = new Vector3(1.9f, 1.4f, 0.5f);

            // The text, on both faces of the board.
            for (int side = 0; side < 2; side++)
            {
                var lgo = new GameObject(side == 0 ? "Front" : "Back", typeof(RectTransform));
                lgo.transform.SetParent(go.transform, false);
                lgo.transform.localPosition = new Vector3(0f, 1.35f, side == 0 ? 0.035f : -0.035f);
                lgo.transform.localRotation = side == 0 ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
                var rt = (RectTransform)lgo.transform;
                rt.sizeDelta = new Vector2(820f, 460f);
                rt.localScale = Vector3.one * 0.002f;
                var canvas = lgo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                lgo.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
                var board = DeviceUI.Img(rt, zc.Alpha(0.16f), null, "Tint");
                board.rectTransform.FillParent(10f, 10f, 10f, 10f);
                var title = DeviceUI.Text(rt, "FOR SALE", DeviceFonts.Heavy, 120, Color.white, TextAnchor.UpperCenter, false, "Title");
                title.rectTransform.FillParent(10f, 24f, 10f, 0f);
                var price = DeviceUI.Text(rt, "", DeviceFonts.Heavy, 84, zc, TextAnchor.MiddleCenter, false, "Price");
                price.rectTransform.FillParent(10f, 150f, 10f, 140f);
                var line = DeviceUI.Text(rt, "", DeviceFonts.BodyBold, 40, HUDTheme.TextMain, TextAnchor.LowerCenter, true, "Line");
                line.rectTransform.FillParent(30f, 0f, 30f, 36f);
                if (side == 0) { s._title = title; s._price = price; s._line = line; }
                else
                {
                    // The back mirrors the front's text every refresh.
                    s._backTitle = title; s._backPrice = price; s._backLine = line;
                }
            }
            return s;
        }

        Text _backTitle, _backPrice, _backLine;

        static void Part(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            p.name = name;
            Object.DestroyImmediate(p.GetComponent<Collider>());
            p.transform.SetParent(parent, false);
            p.transform.localPosition = pos;
            p.transform.localScale = size;
            var r = p.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void Update()
        {
            bool owned = DistrictState.OwnsHouse(facilityId);
            if (!_first && owned == _shownOwned) return;
            var f = House;
            if (f == null) return;
            _first = false;
            _shownOwned = owned;
            var zone = CityZones.Get(f.zone);
            string title = owned ? "SOLD" : "FOR SALE";
            string price = owned ? "HOME" : Bank.Format(f.price);
            string line = owned ? f.name + "  ·  yours" : f.name + "  ·  " + zone.displayName + "  ·  garage included";
            foreach (var t in new[] { _title, _backTitle }) if (t != null) { t.text = title; t.color = owned ? HUDTheme.Heal : Color.white; }
            foreach (var t in new[] { _price, _backPrice }) if (t != null) t.text = price;
            foreach (var t in new[] { _line, _backLine }) if (t != null) t.text = line;

            // The map marker: for sale, or your home.
            if (f.root != null)
                foreach (var m in f.root.GetComponentsInChildren<MinimapMarker>(true))
                {
                    if (m.category != MapCategory.Property && m.category != MapCategory.Home) continue;
                    m.category = owned ? MapCategory.Home : MapCategory.Property;
                    m.label = owned ? "Your house: " + f.name : f.name + " (for sale, " + Bank.Format(f.price) + ")";
                    m.color = owned ? new Color(0.37f, 0.83f, 1f) : new Color(0.6f, 1f, 0.6f);
                }
        }

        public override string Prompt
        {
            get
            {
                var f = House;
                if (f == null) return "House listing";
                return DistrictState.OwnsHouse(facilityId) ? "Your house: " + f.name : $"View listing: {f.name} ({Bank.Format(f.price)})";
            }
        }

        public override void Interact()
        {
            if (OverlayWindow.IsOpen || Time.frameCount - OverlayWindow.LastClosedFrame <= 1) return;
            var f = House;
            if (f != null) PropertyWindow.Show(f);
        }
    }

    /// <summary>A house listing: what it is, what comes with it, and Buy (or, once it's yours, make it home).</summary>
    public class PropertyWindow : OverlayWindow
    {
        static Facility _pending;
        Facility _house;
        Color _accent;
        Text _balance, _account, _status, _buyLabel, _price;
        Button _buy, _home;
        bool _confirm;
        float _confirmT, _statusT;

        protected override bool InteractCloses => true;

        const float W = 980f, H = 600f, Pad = 30f;

        public static void Show(Facility house)
        {
            if (house == null) return;
            _pending = house;
            Open<PropertyWindow>();
        }

        protected override void Build(RectTransform screen)
        {
            _house = _pending;
            _pending = null;
            var zone = CityZones.Get(_house.zone);
            _accent = zone.color;

            DeviceUI.Img(screen, new Color(0.01f, 0.015f, 0.03f, 0.84f), null, "Dim", raycast: true).rectTransform.FillParent();
            var panel = HUDTheme.Img("Listing", screen, HUDTheme.Panel, HUDTheme.PanelBg, raycast: true).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W, H));
            HUDTheme.Img("Frame", panel, HUDTheme.Frame, _accent.WithAlpha(0.45f)).rectTransform.Fill();
            HUDTheme.Img("Accent", panel, null, _accent).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -1f), new Vector2(180f, 3f));

            var kicker = DeviceUI.Text(panel, DeviceUI.Track("REAL ESTATE  //  " + zone.UpperName + "  //  LEVEL " + zone.requiredLevel + "+"), DeviceFonts.Display, 11, _accent, TextAnchor.UpperLeft);
            kicker.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -22f), new Vector2(600f, 18f));
            var title = DeviceUI.Text(panel, _house.name.ToUpperInvariant(), DeviceFonts.Heavy, 34, HUDTheme.TextMain, TextAnchor.UpperLeft);
            title.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -44f), new Vector2(620f, 44f));
            DeviceUI.AddGlow(title, _accent, 0.4f);

            _account = DeviceUI.Text(panel, "", DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperRight);
            _account.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-Pad, -22f), new Vector2(320f, 18f));
            _balance = DeviceUI.Text(panel, "", DeviceFonts.Heavy, 28, _accent, TextAnchor.UpperRight);
            _balance.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-Pad, -44f), new Vector2(320f, 36f));

            var desc = DeviceUI.Text(panel, Description(_house, zone), DeviceFonts.Body, 19, HUDTheme.TextDim, TextAnchor.UpperLeft, true);
            desc.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -110f), new Vector2(W - Pad * 2f, 70f));

            string[,] features =
            {
                { "PRIVATE GARAGE", "Car lift for your own cars. Only you can open the door or use the terminal." },
                { "GUN LOCKER", "24 slots for weapons and ammo, saved with your game." },
                { "STORAGE CHEST", "40 slots for anything else." },
                { "BED", "Sleep to heal fully and save. Makes the house your home." },
            };
            for (int i = 0; i < features.GetLength(0); i++)
            {
                float y = -196f - i * 58f;
                var row = HUDTheme.Img("Feature", panel, HUDTheme.Panel, new Color(0.06f, 0.075f, 0.1f, 1f)).rectTransform
                    .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, y), new Vector2(W * 0.58f, 50f));
                HUDTheme.Img("Bar", row, null, _accent).rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(3f, 34f));
                var n = DeviceUI.Text(row, features[i, 0], DeviceFonts.Display, 13, HUDTheme.TextMain, TextAnchor.UpperLeft);
                n.rectTransform.FillParent(16f, 6f, 10f, 0f);
                var d = DeviceUI.Text(row, features[i, 1], DeviceFonts.Body, 15, HUDTheme.TextDim, TextAnchor.LowerLeft);
                d.rectTransform.FillParent(16f, 0f, 10f, 6f);
            }

            // Price and buttons, on the right.
            float rx = W * 0.58f + Pad * 2f, rw = W - rx - Pad;
            var pl = DeviceUI.Text(panel, DeviceUI.Track("ASKING PRICE"), DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperLeft);
            pl.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(rx, -200f), new Vector2(rw, 18f));
            _price = DeviceUI.Text(panel, Bank.Format(_house.price), DeviceFonts.Heavy, 44, HUDTheme.TextMain, TextAnchor.UpperLeft);
            _price.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(rx, -222f), new Vector2(rw, 56f));
            _buy = DeviceUI.Button(panel, "", ButtonLook.Solid(_accent, HUDTheme.PanelBg), OnBuy, DeviceFonts.Heavy, 20);
            ((RectTransform)_buy.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(rx, -296f), new Vector2(rw, 58f));
            _buyLabel = _buy.GetComponentInChildren<Text>();
            _home = DeviceUI.Button(panel, DeviceUI.Track("MAKE IT HOME"), ButtonLook.Outline(_accent, HUDTheme.PanelBg), () =>
            {
                DistrictState.SetHome(_house.id);
                Status("Home set: " + _house.name + ". Sleep in the bed to save there.", HUDTheme.Heal);
                Refresh();
            }, DeviceFonts.Display, 14);
            ((RectTransform)_home.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(rx, -366f), new Vector2(rw, 44f));
            var route = DeviceUI.Button(panel, DeviceUI.Track("SET WAYPOINT"), ButtonLook.Outline(HUDTheme.TextDim, HUDTheme.PanelBg), () =>
            {
                MapWaypoint.Set(_house.door, _house.name.ToUpperInvariant());
                Status("Waypoint set on your map.", HUDTheme.Accent);
            }, DeviceFonts.Display, 14);
            ((RectTransform)route.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(rx, -418f), new Vector2(rw, 44f));
            _status = DeviceUI.Text(panel, "", DeviceFonts.BodyBold, 17, HUDTheme.TextMain, TextAnchor.UpperLeft, true);
            _status.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(rx, -472f), new Vector2(rw, 70f));

            var k = HUDTheme.Hex(_accent);
            var foot = DeviceUI.Text(panel, $"Paid from your {Bank.BankName} account  ·  <color=#{k}>{Keybinds.Name(GameAction.Interact)}</color> / <color=#{k}>ESC</color>  close",
                DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.MiddleLeft);
            foot.rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(Pad, 10f), new Vector2(W - Pad * 2f, 30f));

            NetAccounts.DataChanged += Refresh;
            NetAccounts.SessionChanged += Refresh;
            DistrictState.Changed += Refresh;
            Refresh();
        }

        static string Description(Facility f, ZoneDefinition zone) => f.zone switch
        {
            ZoneId.Subs => "A quiet suburban place in the Subs: picket fence, a lawn somebody else mows, and neighbours who swear they saw lights in the sky. Cheap, safe and close to the starter warrants.",
            ZoneId.Slums => "A fortified Slums townhouse: steel shutters, a garage that locks like a vault, and a view of the burn barrels. Nobody asks questions here, which is the point.",
            ZoneId.Rich => "A Rich district residence: marble, gold trim and private security on the corner. The garage holds your best car; the neighbours hold grudges.",
            _ => zone.description,
        };

        void OnBuy()
        {
            if (DistrictState.OwnsHouse(_house.id))
            {
                Close();
                return;
            }
            var acc = NetAccounts.Current;
            if (acc == null)
            {
                Close();
                Armband.Open("Bank");
                return;
            }
            if (acc.balance < _house.price)
            {
                DeviceSounds.Deny();
                Status($"Not enough in your account: you need {Bank.Format(_house.price - acc.balance)} more.", HUDTheme.Hot);
                return;
            }
            if (!_confirm)
            {
                _confirm = true;
                _confirmT = Time.unscaledTime + 4f;
                Refresh();
                return;
            }
            if (!Bank.TryWithdraw(acc, _house.price, "House purchase: " + _house.name, out var err))
            {
                DeviceSounds.Deny();
                Status(string.IsNullOrEmpty(err) ? "The bank declined the payment." : err, HUDTheme.Hot);
                return;
            }
            NetAccounts.MarkChanged();
            DeviceSounds.Cash();
            DistrictState.AddHouse(_house.id);
            if (string.IsNullOrEmpty(DistrictState.Home)) DistrictState.SetHome(_house.id);
            Progression.PlayerProgress.AddStat("houses_bought", 1);
            GameMenu.GameFlow.Save(false);
            _confirm = false;
            Status("SOLD. The keys are yours: the front door, the garage and the storage now open for you.", HUDTheme.Heal);
            HUDMessages.Show("You bought " + _house.name + "!", HUDTheme.Heal);
            Refresh();
        }

        void Status(string text, Color c)
        {
            if (_status == null) return;
            _status.text = text;
            _status.color = c;
            _statusT = Time.unscaledTime + 6f;
        }

        void Refresh()
        {
            if (Closing || _house == null) return;
            var acc = NetAccounts.Current;
            _account.text = acc != null ? DeviceUI.Track(Bank.BankName.ToUpperInvariant() + "  //  " + acc.username.ToUpperInvariant()) : DeviceUI.Track("NOT SIGNED IN");
            _balance.text = acc != null ? Bank.Format(acc.balance) : "—";
            bool owned = DistrictState.OwnsHouse(_house.id);
            _price.text = owned ? "OWNED" : Bank.Format(_house.price);
            _price.color = owned ? HUDTheme.Heal : HUDTheme.TextMain;
            if (_buyLabel != null)
                _buyLabel.text = owned ? DeviceUI.Track("CLOSE")
                    : acc == null ? DeviceUI.Track("SIGN IN TO BUY")
                    : _confirm ? DeviceUI.Track("CONFIRM: " + Bank.Format(_house.price))
                    : DeviceUI.Track("BUY HOUSE");
            _home.gameObject.SetActive(owned);
            _home.interactable = DistrictState.Home != _house.id;
            var hl = _home.GetComponentInChildren<Text>();
            if (hl != null) hl.text = DistrictState.Home == _house.id ? DeviceUI.Track("THIS IS HOME") : DeviceUI.Track("MAKE IT HOME");
        }

        protected override void Update()
        {
            base.Update();
            if (Closing) return;
            if (_confirm && Time.unscaledTime > _confirmT) { _confirm = false; Refresh(); }
            if (_statusT > 0f && Time.unscaledTime > _statusT) { _statusT = 0f; _status.text = ""; }
        }

        protected override void OnClosing()
        {
            NetAccounts.DataChanged -= Refresh;
            NetAccounts.SessionChanged -= Refresh;
            DistrictState.Changed -= Refresh;
        }
    }
}
