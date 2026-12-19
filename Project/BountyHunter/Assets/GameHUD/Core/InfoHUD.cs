using System.Collections.Generic;
using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace GameHUD
{
    /// <summary>
    /// The right-hand column under the minimap and zone chip: the wallet (balance counting up or down to its new
    /// value, with "+$500 BOUNTY" style changes floating off to its left) and the event feed (kills, targets down,
    /// bounties paid, cars taken) that slides in under it and fades after a few seconds.
    /// Built by <see cref="PlayerHUD"/>; fed by <see cref="HUDWallet"/> and <see cref="HUDFeed"/>.
    /// </summary>
    public class InfoHUD : MonoBehaviour
    {
        const float Right = -28f, WalletY = -392f, ChipW = 250f, ChipH = 40f, FeedW = 300f, FeedH = 38f, FeedGap = 5f;
        const float FeedLife = 6f, DeltaLife = 2.6f;
        const int MaxFeed = 5, MaxDeltas = 4;

        CanvasGroup _group, _walletGroup;
        RectTransform _root, _wallet, _feed;
        Text _amount, _label;
        Image _bar, _flash;
        double _shown;
        long _target;
        bool _known;
        float _flashT;
        Color _flashColor;

        sealed class Entry
        {
            public RectTransform rt;
            public CanvasGroup group;
            public float age;
        }

        readonly List<Entry> _entries = new List<Entry>();
        readonly List<(Text text, float age)> _deltas = new List<(Text, float)>();

        public float Alpha { get => _group.alpha; set => _group.alpha = value; }

        public static InfoHUD Build(RectTransform screen)
        {
            var rt = HUDTheme.Rect("Info Column", screen).Fill();
            var hud = rt.gameObject.AddComponent<InfoHUD>();
            hud._root = rt;
            hud._group = rt.gameObject.AddComponent<CanvasGroup>();
            hud._group.blocksRaycasts = false;
            hud._group.interactable = false;
            hud.BuildWallet();
            hud._feed = HUDTheme.Rect("Feed", rt).Place(Vector2.one, Vector2.one, new Vector2(Right, WalletY - ChipH - 14f), new Vector2(FeedW, 300f));
            HUDWallet.Changed += hud.OnMoney;
            HUDFeed.Posted += hud.OnFeed;
            return hud;
        }

        void OnDestroy()
        {
            HUDWallet.Changed -= OnMoney;
            HUDFeed.Posted -= OnFeed;
        }

        void BuildWallet()
        {
            _wallet = HUDTheme.Rect("Wallet", _root).Place(Vector2.one, Vector2.one, new Vector2(Right, WalletY), new Vector2(ChipW, ChipH));
            _walletGroup = _wallet.gameObject.AddComponent<CanvasGroup>();
            // Near-opaque: in linear colour space a see-through dark panel washes out over bright signs.
            HUDTheme.Img("Bg", _wallet, HUDTheme.Panel, HUDTheme.PanelBg.WithAlpha(0.94f)).rectTransform.Fill();
            _flash = HUDTheme.Img("Flash", _wallet, HUDTheme.Panel, Color.clear);
            _flash.rectTransform.Fill();
            _bar = HUDTheme.Img("Bar", _wallet, null, HUDTheme.Heal);
            _bar.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(4f, ChipH));
            _label = DeviceUI.Text(_wallet, DeviceUI.Track("BALANCE"), DeviceFonts.Display, 10, Color.Lerp(HUDTheme.TextDim, HUDTheme.TextMain, 0.35f), TextAnchor.MiddleLeft, false, "Label");
            _label.rectTransform.FillParent(14f, 0f, 0f, 0f);
            _amount = DeviceUI.Text(_wallet, "$0", DeviceFonts.Heavy, 20, Color.white, TextAnchor.MiddleRight, false, "Amount");
            _amount.rectTransform.FillParent(90f, 0f, 12f, 0f);
            DeviceUI.Shadow(_amount, 1.5f);
        }

        // ================================================================== events

        void OnMoney(long delta, string memo)
        {
            if (delta == 0) return;
            bool gain = delta > 0;
            var color = gain ? HUDTheme.Heal : HUDTheme.Hot;
            string text = HUDWallet.Format(delta);
            if (gain) text = "+" + text;
            if (!string.IsNullOrEmpty(memo))
            {
                string m = memo.Trim().ToUpperInvariant();
                if (m.Length > 22) m = m.Substring(0, 21) + "…";
                text += "   <color=#" + HUDTheme.Hex(HUDTheme.TextMain) + ">" + m + "</color>";
            }
            var t = DeviceUI.Text(_wallet, text, DeviceFonts.BodyBold, 17, color, TextAnchor.MiddleRight, false, "Delta");
            t.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(420f, 22f));
            DeviceUI.Shadow(t, 1.5f);
            _deltas.Insert(0, (t, 0f));
            while (_deltas.Count > MaxDeltas)
            {
                Destroy(_deltas[_deltas.Count - 1].text.gameObject);
                _deltas.RemoveAt(_deltas.Count - 1);
            }
            _flashT = 1f;
            _flashColor = color;
            HUDAudio.Play(HUDAudio.UIClick, 0.35f, gain ? 1.5f : 0.8f);
        }

        void OnFeed(string title, string detail, Color color)
        {
            var rt = HUDTheme.Rect("Entry", _feed).Place(Vector2.one, Vector2.one, new Vector2(FeedW + 40f, 0f), new Vector2(FeedW, FeedH));
            var e = new Entry { rt = rt, group = rt.gameObject.AddComponent<CanvasGroup>() };
            HUDTheme.Img("Bg", rt, HUDTheme.Panel, HUDTheme.PanelBg.WithAlpha(0.94f)).rectTransform.Fill();
            var bar = HUDTheme.Img("Bar", rt, null, color);
            bar.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(3f, FeedH));
            var head = DeviceUI.Text(rt, DeviceUI.Track((title ?? "").ToUpperInvariant()), DeviceFonts.Display, 11, Color.Lerp(color, Color.white, 0.2f), TextAnchor.UpperRight, false, "Title");
            head.rectTransform.FillParent(10f, 4f, 12f, 0f);
            var body = DeviceUI.Text(rt, detail ?? "", DeviceFonts.BodyBold, 15, HUDTheme.TextMain, TextAnchor.LowerRight, false, "Detail");
            body.rectTransform.FillParent(10f, 0f, 12f, 3f);
            _entries.Insert(0, e);
            while (_entries.Count > MaxFeed)
            {
                Destroy(_entries[_entries.Count - 1].rt.gameObject);
                _entries.RemoveAt(_entries.Count - 1);
            }
        }

        // ================================================================== update

        void Update()
        {
            float dt = Time.unscaledDeltaTime;

            // Wallet: count to the balance; hidden with no account.
            long? bal = null;
            try { bal = HUDWallet.Balance?.Invoke(); }
            catch (System.Exception) { bal = null; }
            _walletGroup.alpha = Mathf.MoveTowards(_walletGroup.alpha, bal.HasValue ? 1f : 0f, dt * 4f);
            if (bal.HasValue)
            {
                if (!_known) { _shown = bal.Value; _known = true; }
                _target = bal.Value;
                double diff = _target - _shown;
                // Roll the digits over about two thirds of a second, however big the change.
                _shown = System.Math.Abs(diff) < 1.0 ? _target : _shown + diff * Mathf.Clamp01(dt * 6f);
                _amount.text = HUDWallet.Format((long)System.Math.Round(_shown));
            }
            _flashT = Mathf.MoveTowards(_flashT, 0f, dt * 1.6f);
            _flash.color = _flashColor.WithAlpha(_flashT * 0.07f);
            _amount.color = Color.Lerp(Color.white, _flashColor, _flashT * 0.8f);
            _bar.color = Color.Lerp(HUDTheme.Heal, _flashColor, _flashT);

            for (int i = _deltas.Count - 1; i >= 0; i--)
            {
                var (t, age) = _deltas[i];
                age += dt;
                if (age > DeltaLife || t == null) { if (t != null) Destroy(t.gameObject); _deltas.RemoveAt(i); continue; }
                _deltas[i] = (t, age);
                float drift = Mathf.SmoothStep(0f, 1f, age / DeltaLife) * 26f;
                var target = new Vector2(-10f - drift, -i * 22f);
                t.rectTransform.anchoredPosition = Vector2.Lerp(t.rectTransform.anchoredPosition, target, dt * 12f);
                var c = t.color;
                c.a = Mathf.Clamp01(age / 0.12f) * Mathf.Clamp01((DeltaLife - age) / 0.6f);
                t.color = c;
            }

            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                var e = _entries[i];
                e.age += dt;
                if (e.age > FeedLife || e.rt == null) { if (e.rt != null) Destroy(e.rt.gameObject); _entries.RemoveAt(i); continue; }
                var target = new Vector2(0f, -i * (FeedH + FeedGap));
                var p = e.rt.anchoredPosition;
                e.rt.anchoredPosition = new Vector2(Mathf.Lerp(p.x, target.x, dt * 14f), Mathf.Lerp(p.y, target.y, dt * 10f));
                e.group.alpha = Mathf.Clamp01(e.age / 0.15f) * Mathf.Clamp01((FeedLife - e.age) / 0.7f);
            }
        }
    }
}
