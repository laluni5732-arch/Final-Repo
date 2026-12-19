using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace Districts
{
    /// <summary>
    /// The casino screen: slots, roulette or blackjack (tabs to switch). Bets are casino chips
    /// (<see cref="CasinoChips"/>, kept on the hunter's account): buy them here or at the cashier's desk with your
    /// own money or on your HSC tab (added to your HSC debt), and cash them out with the host at the desk (to the
    /// bank, or to HSC against the debt). A round that's still running when you leave is finished on the spot.
    /// </summary>
    public class CasinoWindow : OverlayWindow
    {
        public const long MinBet = 100, MaxBet = 250000;
        static readonly long[] Chips = { 100, 1000, 5000, 25000, 100000 };
        /// <summary>Chip purchases offered in the BUY CHIPS panel.</summary>
        static readonly long[] BuyAmounts = { 1000, 5000, 25000, 100000, 250000 };

        static (CasinoGame game, string place, Color accent, bool buy) _next;

        public static void Show(CasinoGame game, string place, Color accent) => Show(game, place, accent, false);

        /// <summary>Opens the table; <paramref name="buyChips"/> opens the BUY CHIPS panel on top straight away.</summary>
        public static void Show(CasinoGame game, string place, Color accent, bool buyChips)
        {
            if (NetAccounts.Current == null) return;
            _next = (game, place, accent, buyChips);
            Open<CasinoWindow>();
        }

        protected override bool InteractCloses => true;

        const float PW = 1320f, PH = 820f, Pad = 30f;
        NetAccount _acc;
        string _place;
        Color _accent;
        long _net, _bet = 500;
        bool _settled;
        Game _game;
        RectTransform _panel, _area, _buy;
        Text _title, _balance, _session, _betText, _result;
        float _resultT;
        readonly List<(CasinoGame game, Button button, Text label)> _tabs = new List<(CasinoGame, Button, Text)>();
        readonly List<Button> _chipButtons = new List<Button>();
        // BUY CHIPS panel state.
        bool _buyOnTab;
        long _buyAmount = 5000;
        string _buyMsg;

        /// <summary>What the hunter can still bet: the chips they hold.</summary>
        long Available => CasinoChips.Chips(_acc);

        protected override void Build(RectTransform screen)
        {
            var (game, place, accent, buy) = _next;
            _next = default;
            _acc = NetAccounts.Current;
            _place = string.IsNullOrEmpty(place) ? "Casino" : place;
            _accent = accent.a > 0f ? accent : new Color(1f, 0.8f, 0.3f);

            DeviceUI.Img(screen, new Color(0.01f, 0.005f, 0.01f, 0.86f), null, "Dim", raycast: true).rectTransform.FillParent();
            _panel = HUDTheme.Img("Casino", screen, HUDTheme.Panel, new Color(0.035f, 0.02f, 0.03f, 1f), raycast: true).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(PW, PH));
            HUDTheme.Img("Frame", _panel, HUDTheme.Frame, _accent.WithAlpha(0.5f)).rectTransform.Fill();
            HUDTheme.Img("Accent", _panel, null, _accent).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -1f), new Vector2(200f, 3f));

            var kicker = DeviceUI.Text(_panel, DeviceUI.Track(_place.ToUpperInvariant()), DeviceFonts.Display, 11, _accent, TextAnchor.UpperLeft);
            kicker.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -20f), new Vector2(600f, 18f));
            _title = DeviceUI.Text(_panel, "", DeviceFonts.Heavy, 34, HUDTheme.TextMain, TextAnchor.UpperLeft);
            _title.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -40f), new Vector2(520f, 46f));
            DeviceUI.AddGlow(_title, _accent, 0.5f);

            // Game tabs.
            var names = new[] { (CasinoGame.Slots, "SLOTS"), (CasinoGame.Roulette, "ROULETTE"), (CasinoGame.Blackjack, "BLACKJACK") };
            for (int i = 0; i < names.Length; i++)
            {
                var g = names[i].Item1;
                var b = DeviceUI.Button(_panel, DeviceUI.Track(names[i].Item2), ButtonLook.Outline(_accent, new Color(0.05f, 0.03f, 0.04f)), () => Switch(g), DeviceFonts.Display, 13);
                ((RectTransform)b.transform).Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-150f + i * 150f, -30f), new Vector2(140f, 40f));
                _tabs.Add((g, b, b.GetComponentInChildren<Text>()));
            }

            _balance = DeviceUI.Text(_panel, "", DeviceFonts.Heavy, 28, _accent, TextAnchor.UpperRight);
            _balance.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-Pad, -22f), new Vector2(380f, 36f));
            _session = DeviceUI.Text(_panel, "", DeviceFonts.Display, 12, HUDTheme.TextDim, TextAnchor.UpperRight);
            _session.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-Pad, -62f), new Vector2(620f, 20f));

            _area = DeviceUI.Rect(_panel, "Game").Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(PW - Pad * 2f, 560f));

            _result = DeviceUI.Text(_panel, "", DeviceFonts.Heavy, 30, Color.white, TextAnchor.MiddleCenter);
            _result.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(PW - Pad * 2f, 44f));
            DeviceUI.AddGlow(_result, _accent, 0.5f);

            // Bet bar.
            var bl = DeviceUI.Text(_panel, DeviceUI.Track("BET"), DeviceFonts.Display, 12, HUDTheme.TextDim, TextAnchor.MiddleLeft);
            bl.rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(Pad, 62f), new Vector2(60f, 40f));
            _betText = DeviceUI.Text(_panel, "", DeviceFonts.Heavy, 26, HUDTheme.TextMain, TextAnchor.MiddleLeft);
            _betText.rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(Pad + 64f, 62f), new Vector2(200f, 40f));
            for (int i = 0; i < Chips.Length; i++)
            {
                long v = Chips[i];
                var b = DeviceUI.Button(_panel, "+" + Short(v), ButtonLook.Outline(ChipColor(i), new Color(0.05f, 0.03f, 0.04f)), () => AddBet(v), DeviceFonts.Display, 13);
                ((RectTransform)b.transform).Anchor(Vector2.zero, Vector2.zero, new Vector2(Pad + 280f + i * 100f, 62f), new Vector2(90f, 40f));
                _chipButtons.Add(b);
            }
            var clear = DeviceUI.Button(_panel, DeviceUI.Track("CLEAR"), ButtonLook.Outline(HUDTheme.TextDim, new Color(0.05f, 0.03f, 0.04f)), () => SetBet(MinBet), DeviceFonts.Display, 12);
            ((RectTransform)clear.transform).Anchor(Vector2.zero, Vector2.zero, new Vector2(Pad + 790f, 62f), new Vector2(90f, 40f));
            _chipButtons.Add(clear);
            var half = DeviceUI.Button(_panel, "/2", ButtonLook.Outline(HUDTheme.TextDim, new Color(0.05f, 0.03f, 0.04f)), () => SetBet(_bet / 2), DeviceFonts.Display, 14);
            ((RectTransform)half.transform).Anchor(Vector2.zero, Vector2.zero, new Vector2(Pad + 890f, 62f), new Vector2(50f, 40f));
            _chipButtons.Add(half);
            var dbl = DeviceUI.Button(_panel, "2×", ButtonLook.Outline(HUDTheme.TextDim, new Color(0.05f, 0.03f, 0.04f)), () => SetBet(_bet * 2), DeviceFonts.Display, 14);
            ((RectTransform)dbl.transform).Anchor(Vector2.zero, Vector2.zero, new Vector2(Pad + 950f, 62f), new Vector2(50f, 40f));
            _chipButtons.Add(dbl);
            // Buy more chips (own money or the HSC tab).
            var buyBtn = DeviceUI.Button(_panel, DeviceUI.Track("BUY CHIPS"), ButtonLook.Solid(_accent, new Color(0.04f, 0.02f, 0.03f)), () => ShowBuy(true), DeviceFonts.Heavy, 15);
            ((RectTransform)buyBtn.transform).Anchor(Vector2.zero, Vector2.zero, new Vector2(Pad + 1040f, 62f), new Vector2(220f, 40f));
            _chipButtons.Add(buyBtn);

            var k = HUDTheme.Hex(_accent);
            var foot = DeviceUI.Text(_panel,
                $"Limits {Bank.Format(MinBet)} – {Bank.Format(MaxBet)}  ·  cash out your chips with the host at the cashier's desk  ·  <color=#{k}>{Keybinds.Name(GameAction.Interact)}</color> / <color=#{k}>ESC</color>  leave the table",
                DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.MiddleLeft);
            foot.rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(Pad, 14f), new Vector2(PW - Pad * 2f, 30f));

            SetBet(Math.Min(_bet, Math.Max(MinBet, Available)));
            Switch(game);
            // No chips (or asked to buy at the desk): the BUY CHIPS panel comes up first.
            if (buy || Available < MinBet) ShowBuy(true);
        }

        // ------------------------------------------------------------------ BUY CHIPS

        /// <summary>Shows (or hides) the BUY CHIPS panel: pick an amount and pay with your own money or your HSC tab.</summary>
        void ShowBuy(bool on)
        {
            if (on && _game != null && _game.Busy) return;
            if (_buy != null) { Destroy(_buy.gameObject); _buy = null; }
            if (!on) { Refresh(); return; }
            _buy = DeviceUI.Img(_panel, new Color(0.01f, 0.005f, 0.01f, 0.82f), null, "Buy Chips", raycast: true).rectTransform;
            _buy.FillParent();
            var box = HUDTheme.Img("Box", _buy, HUDTheme.Panel, new Color(0.05f, 0.025f, 0.04f, 1f), raycast: true).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(860f, 600f));
            HUDTheme.Img("Frame", box, HUDTheme.Frame, _accent.WithAlpha(0.8f)).rectTransform.Fill();
            HUDTheme.Img("Accent", box, null, _accent).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -1f), new Vector2(160f, 3f));

            var title = DeviceUI.Text(box, "BUY CHIPS", DeviceFonts.Heavy, 34, HUDTheme.TextMain, TextAnchor.UpperLeft);
            title.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -22f), new Vector2(500f, 44f));
            DeviceUI.AddGlow(title, _accent, 0.5f);
            var held = DeviceUI.Text(box, "You hold " + Bank.Format(Available) + " in chips", DeviceFonts.BodyBold, 19, _accent, TextAnchor.UpperRight);
            held.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-34f, -32f), new Vector2(400f, 28f));

            // 1. How to pay: your money, or the HSC tab.
            var pay = DeviceUI.Text(box, DeviceUI.Track("1  //  PAY WITH"), DeviceFonts.Display, 13, HUDTheme.TextDim, TextAnchor.UpperLeft);
            pay.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -84f), new Vector2(400f, 22f));
            long owed = HscDebt.Owed(_acc);
            SourceButton(box, new Vector2(34f, -112f), false, "MY MONEY", "From your " + Bank.BankName + " account  ·  " + Bank.Format(_acc != null ? _acc.balance : 0));
            SourceButton(box, new Vector2(438f, -112f), true, "MY HSC TAB", "Added to your HSC debt  ·  " + Bank.Format(owed) + " owed");

            // 2. How much.
            var much = DeviceUI.Text(box, DeviceUI.Track("2  //  AMOUNT"), DeviceFonts.Display, 13, HUDTheme.TextDim, TextAnchor.UpperLeft);
            much.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -238f), new Vector2(400f, 22f));
            for (int i = 0; i < BuyAmounts.Length; i++)
            {
                long v = BuyAmounts[i];
                bool sel = v == _buyAmount;
                var b = DeviceUI.Button(box, Bank.Format(v), sel ? ButtonLook.Solid(ChipColor(i), new Color(0.04f, 0.02f, 0.03f)) : ButtonLook.Outline(ChipColor(i), new Color(0.05f, 0.03f, 0.04f)),
                    () => { _buyAmount = v; _buyMsg = null; ShowBuy(true); }, DeviceFonts.Heavy, 18);
                ((RectTransform)b.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f + i * 160f, -266f), new Vector2(148f, 54f));
            }

            // The house rule for tab chips, and any error.
            string rule = _buyOnTab
                ? "Chips on your HSC tab add " + Bank.Format(_buyAmount) + " to your HSC debt now. When you cash out, tab chips go back to HSC first; anything you win above them can go to your bank."
                : Bank.Format(_buyAmount) + " comes out of your " + Bank.BankName + " account now. Cash out any time at the cashier's desk: to your bank, or to HSC against your debt.";
            var info = DeviceUI.Text(box, rule, DeviceFonts.Body, 18, HUDTheme.TextMain, TextAnchor.UpperLeft, true);
            info.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -340f), new Vector2(792f, 76f));
            if (!string.IsNullOrEmpty(_buyMsg))
            {
                var err = DeviceUI.Text(box, _buyMsg, DeviceFonts.BodyBold, 19, HUDTheme.Hot, TextAnchor.UpperLeft, true);
                err.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -420f), new Vector2(792f, 56f));
            }

            var buyLabel = "BUY " + Bank.Format(_buyAmount) + (_buyOnTab ? " ON MY TAB" : "");
            var buy = DeviceUI.Button(box, DeviceUI.Track(buyLabel), ButtonLook.Solid(_accent, new Color(0.04f, 0.02f, 0.03f)), Buy, DeviceFonts.Heavy, 19);
            ((RectTransform)buy.transform).Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(34f, 30f), new Vector2(440f, 60f));
            var done = DeviceUI.Button(box, DeviceUI.Track(Available >= MinBet ? "BACK TO THE TABLE" : "NOT NOW"), ButtonLook.Outline(HUDTheme.TextDim, new Color(0.05f, 0.03f, 0.04f)),
                () => { _buyMsg = null; ShowBuy(false); }, DeviceFonts.Display, 14);
            ((RectTransform)done.transform).Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-34f, 30f), new Vector2(300f, 60f));
            Refresh();
        }

        void SourceButton(RectTransform box, Vector2 pos, bool tab, string label, string sub)
        {
            bool sel = _buyOnTab == tab;
            var c = tab ? HscDebt.Cyan : HUDTheme.Heal;
            var b = DeviceUI.Button(box, "", sel ? ButtonLook.Solid(c.WithAlpha(0.32f), Color.white) : ButtonLook.Outline(c.WithAlpha(0.7f), new Color(0.05f, 0.03f, 0.04f)),
                () => { _buyOnTab = tab; _buyMsg = null; ShowBuy(true); }, DeviceFonts.Heavy, 18);
            ((RectTransform)b.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), pos, new Vector2(388f, 104f));
            if (sel) HUDTheme.Img("Selected", b.transform, HUDTheme.Frame, c).rectTransform.Fill(-3f);
            var t = DeviceUI.Text(b.transform, (sel ? "●  " : "○  ") + label, DeviceFonts.Heavy, 24, sel ? Color.white : c, TextAnchor.UpperLeft);
            t.rectTransform.FillParent(22f, 16f, 12f, 0f);
            var s = DeviceUI.Text(b.transform, sub, DeviceFonts.Body, 17, sel ? Color.white : HUDTheme.TextDim, TextAnchor.UpperLeft, true);
            s.rectTransform.FillParent(22f, 56f, 12f, 0f);
        }

        void Buy()
        {
            string err;
            bool ok = _buyOnTab ? CasinoChips.BuyOnTab(_acc, _buyAmount, _place, out err) : CasinoChips.BuyWithBank(_acc, _buyAmount, _place, out err);
            if (!ok)
            {
                DeviceSounds.Deny();
                _buyMsg = err;
                ShowBuy(true);
                return;
            }
            DeviceSounds.Cash();
            _buyMsg = null;
            ShowResult("+" + Bank.Format(_buyAmount) + " IN CHIPS" + (_buyOnTab ? "  //  ON YOUR HSC TAB" : ""), _buyOnTab ? HscDebt.Cyan : HUDTheme.Heal);
            ShowBuy(false);
            SetBet(_bet);
        }

        static Color ChipColor(int i) => i switch
        {
            0 => new Color(0.85f, 0.88f, 0.92f),
            1 => new Color(1f, 0.3f, 0.35f),
            2 => new Color(0.35f, 0.75f, 1f),
            3 => new Color(0.4f, 1f, 0.55f),
            _ => new Color(1f, 0.8f, 0.3f),
        };

        static string Short(long v) => v >= 1000 ? (v / 1000) + "K" : v.ToString();

        void Switch(CasinoGame g)
        {
            if (_game != null && _game.Busy) return;
            if (_game != null && _game.Kind == g) return;
            for (int i = _area.childCount - 1; i >= 0; i--) Destroy(_area.GetChild(i).gameObject);
            _game = g switch
            {
                CasinoGame.Slots => new SlotsGame(),
                CasinoGame.Roulette => new RouletteGame(),
                _ => new BlackjackGame(),
            };
            _game.W = this;
            _game.Build(_area);
            _title.text = _game.Title;
            Refresh();
        }

        void AddBet(long v) => SetBet(_bet + v);

        void SetBet(long v)
        {
            if (_game != null && _game.Busy) return;
            _bet = Math.Max(MinBet, Math.Min(Math.Min(MaxBet, Math.Max(MinBet, Available)), v));
            Refresh();
        }

        public long Bet => _bet;

        /// <summary>Takes a stake from the hunter's chips (false + the BUY CHIPS panel if they can't cover it).</summary>
        bool Stake(long amount)
        {
            if (_buy != null) return false;
            if (!CasinoChips.Stake(_acc, amount))
            {
                DeviceSounds.Deny();
                ShowResult("Not enough chips for that bet. Buy more, or lower the bet.", HUDTheme.Hot);
                _buyMsg = "You need " + Bank.Format(amount) + " in chips for that bet; you hold " + Bank.Format(Available) + ".";
                ShowBuy(true);
                return false;
            }
            _net -= amount;
            Refresh();
            return true;
        }

        /// <summary>A round ended: <paramref name="returned"/> (stake included) goes back to the hunter.</summary>
        void Payout(long returned, long staked, string what)
        {
            CasinoChips.Win(_acc, returned);
            CasinoChips.Commit(_acc);
            _net += returned;
            long gain = returned - staked;
            if (gain > 0)
            {
                DeviceSounds.Cash();
                ShowResult($"{what}  //  WIN {Bank.FormatSigned(gain)}", HUDTheme.Heal);
                Progression.PlayerProgress.AddStat("casino_wins", 1);
            }
            else if (gain == 0) ShowResult($"{what}  //  PUSH (bet returned)", HUDTheme.TextMain);
            else if (returned > 0) ShowResult($"{what}  //  {Bank.FormatSigned(gain)}", HUDTheme.Warn);
            else ShowResult($"{what}  //  LOSE {Bank.Format(staked)}", HUDTheme.Hot);
            Refresh();
        }

        void ShowResult(string text, Color c)
        {
            _result.text = text;
            _result.color = c;
            _resultT = Time.unscaledTime + 6f;
        }

        void Refresh()
        {
            if (_balance == null) return;
            _balance.text = "CHIPS  " + Bank.Format(Available);
            long tab = CasinoChips.TabHeld(_acc);
            _session.text = DeviceUI.Track("SESSION  " + Bank.FormatSigned(_net)) + (tab > 0 ? "   ·   " + DeviceUI.Track(Bank.Format(tab) + " ON HSC TAB") : "");
            _session.color = _net > 0 ? HUDTheme.Heal : _net < 0 ? HUDTheme.Hot : HUDTheme.TextDim;
            _betText.text = Bank.Format(_bet);
            bool busy = (_game != null && _game.Busy) || _buy != null;
            foreach (var b in _chipButtons) b.interactable = !busy;
            foreach (var (g, b, label) in _tabs)
            {
                bool on = _game != null && _game.Kind == g;
                b.interactable = !busy || on;
                if (label != null) label.color = on ? Color.white : HUDTheme.TextDim;
                var img = b.GetComponent<Image>();
                if (img != null) b.colors = DeviceUI.Tints(on ? _accent.WithAlpha(0.35f) : new Color(0.05f, 0.03f, 0.04f), Color.Lerp(new Color(0.05f, 0.03f, 0.04f), _accent, 0.25f), _accent.WithAlpha(0.5f));
            }
            _game?.Refresh();
        }

        protected override void Update()
        {
            base.Update();
            if (Closing) return;
            _game?.Tick(Time.unscaledDeltaTime);
            if (_resultT > 0f && Time.unscaledTime > _resultT) { _resultT = 0f; _result.text = ""; }
        }

        protected override void OnClosing()
        {
            try { _game?.Finish(); }
            catch (Exception e) { Debug.LogException(e); }
            Settle();
        }

        /// <summary>Leaving the table: the chips stay on the hunter's account (cash them out at the cashier's desk).</summary>
        void Settle()
        {
            if (_settled) return;
            _settled = true;
            if (_acc == null) return;
            CasinoChips.Commit(_acc, notify: true);
            if (_net != 0) Progression.PlayerProgress.AddStat("casino_net", _net);
            long chips = Available;
            if (_net == 0 && chips <= 0) return;
            HUDMessages.Show("Casino: " + Bank.FormatSigned(_net) + " this session  —  you hold " + Bank.Format(chips) + " in chips" +
                             (chips > 0 ? ". Cash out with the host at the cashier's desk." : "."),
                _net > 0 ? HUDTheme.Heal : _net < 0 ? HUDTheme.Warn : HUDTheme.TextMain);
        }

        // ================================================================== games

        abstract class Game
        {
            public CasinoWindow W;
            public abstract CasinoGame Kind { get; }
            public abstract string Title { get; }
            /// <summary>A round is running: no changing the bet or the game.</summary>
            public abstract bool Busy { get; }
            public abstract void Build(RectTransform area);
            public abstract void Tick(float dt);
            /// <summary>The window is closing: finish any round now and pay it.</summary>
            public abstract void Finish();
            public virtual void Refresh() { }

            protected Button BigButton(RectTransform parent, string label, Color c, Action act, Vector2 pos, Vector2 size)
            {
                var b = DeviceUI.Button(parent, DeviceUI.Track(label), ButtonLook.Solid(c, new Color(0.04f, 0.02f, 0.03f)), act, DeviceFonts.Heavy, 18);
                ((RectTransform)b.transform).Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
                return b;
            }

            protected bool Stake(long amount) => W.Stake(amount);
            protected void Payout(long returned, long staked, string what) => W.Payout(returned, staked, what);
        }

        // ------------------------------------------------------------------ slots

        sealed class SlotsGame : Game
        {
            enum Sym { Cherry, Lemon, Bell, Bar, Gem, Seven }
            static readonly int[] Weights = { 6, 5, 4, 4, 2, 1 };
            static readonly float[] Triple = { 5f, 8f, 12f, 15f, 50f, 150f };
            const float CellH = 130f, ReelW = 170f;

            sealed class Cell { public RectTransform rt; public Image shape, stem; public Text label; }
            sealed class Reel
            {
                public RectTransform root;
                public readonly Cell[] cells = new Cell[4];
                public readonly Sym[] syms = new Sym[4];
                public float offset, speed, stopAt, bounce;
                public bool spinning;
            }

            readonly Reel[] _reels = new Reel[3];
            Sym[] _result;
            long _stake, _return;
            string _what;
            bool _spinning;
            float _t;
            Button _spin;
            Image _line;

            public override CasinoGame Kind => CasinoGame.Slots;
            public override string Title => "NEON SEVENS";
            public override bool Busy => _spinning;

            static Sym Roll()
            {
                int total = 0;
                foreach (var w in Weights) total += w;
                int r = Random.Range(0, total);
                for (int i = 0; i < Weights.Length; i++) { if (r < Weights[i]) return (Sym)i; r -= Weights[i]; }
                return Sym.Cherry;
            }

            public override void Build(RectTransform area)
            {
                var machine = HUDTheme.Img("Machine", area, HUDTheme.Panel, new Color(0.08f, 0.03f, 0.06f, 1f)).rectTransform
                    .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-230f, 10f), new Vector2(3 * ReelW + 80f, 3 * CellH + 80f));
                HUDTheme.Img("Frame", machine, HUDTheme.Frame, W._accent.WithAlpha(0.8f)).rectTransform.Fill();
                for (int i = 0; i < 3; i++)
                {
                    var reel = new Reel();
                    var bg = DeviceUI.Img(machine, new Color(0.93f, 0.92f, 0.88f), null, "Reel " + i);
                    reel.root = bg.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((i - 1) * (ReelW + 10f), 0f), new Vector2(ReelW, 3 * CellH));
                    reel.root.gameObject.AddComponent<RectMask2D>();
                    for (int c = 0; c < 4; c++)
                    {
                        var cell = new Cell { rt = DeviceUI.Rect(reel.root, "Cell") };
                        cell.rt.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(ReelW, CellH));
                        cell.stem = DeviceUI.Img(cell.rt, new Color(0.15f, 0.55f, 0.2f), CasinoArt.CherryStem, "Stem");
                        cell.stem.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f));
                        cell.shape = DeviceUI.Img(cell.rt, Color.white, null, "Shape");
                        cell.shape.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f));
                        cell.label = DeviceUI.Text(cell.rt, "", DeviceFonts.Heavy, 64, Color.black, TextAnchor.MiddleCenter, false, "Label");
                        cell.label.rectTransform.FillParent();
                        reel.cells[c] = cell;
                        reel.syms[c] = Roll();
                        Show(cell, reel.syms[c]);
                    }
                    Layout(reel);
                    _reels[i] = reel;
                }
                _line = DeviceUI.Img(machine, W._accent.WithAlpha(0.7f), null, "Payline");
                _line.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3 * ReelW + 50f, 4f));

                _spin = BigButton(area, "SPIN", W._accent, Spin, new Vector2(-230f, -268f), new Vector2(260f, 56f));

                // Pay table.
                var table = HUDTheme.Img("Pays", area, HUDTheme.Panel, new Color(0.06f, 0.035f, 0.05f, 1f)).rectTransform
                    .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(370f, 10f), new Vector2(460f, 470f));
                HUDTheme.Img("Frame", table, HUDTheme.Frame, W._accent.WithAlpha(0.35f)).rectTransform.Fill();
                var h = DeviceUI.Text(table, DeviceUI.Track("PAYS  //  TIMES YOUR BET"), DeviceFonts.Display, 12, W._accent, TextAnchor.UpperLeft);
                h.rectTransform.FillParent(24f, 18f, 20f, 0f);
                var rows = new (Sym sym, string text)[]
                {
                    (Sym.Seven, "SEVEN  ×3  ·  150×"), (Sym.Gem, "GEM  ×3  ·  50×"), (Sym.Bar, "BAR  ×3  ·  15×"), (Sym.Bell, "BELL  ×3  ·  12×"),
                    (Sym.Lemon, "LEMON  ×3  ·  8×"), (Sym.Cherry, "CHERRY  ×3  ·  5×"), (Sym.Cherry, "ANY TWO CHERRIES  ·  2×"), (Sym.Cherry, "ANY CHERRY  ·  half back"),
                };
                for (int i = 0; i < rows.Length; i++)
                {
                    var row = DeviceUI.Rect(table, "Row").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -56f - i * 50f), new Vector2(420f, 44f));
                    var icon = new Cell { rt = DeviceUI.Rect(row, "Icon").Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(44f, 44f)) };
                    icon.stem = DeviceUI.Img(icon.rt, new Color(0.3f, 0.8f, 0.35f), CasinoArt.CherryStem, "Stem");
                    icon.stem.rectTransform.FillParent();
                    icon.shape = DeviceUI.Img(icon.rt, Color.white, null, "Shape");
                    icon.shape.rectTransform.FillParent();
                    icon.label = DeviceUI.Text(icon.rt, "", DeviceFonts.Heavy, 22, Color.white, TextAnchor.MiddleCenter, false, "Label");
                    icon.label.rectTransform.FillParent();
                    Show(icon, rows[i].sym, true);
                    var t = DeviceUI.Text(row, rows[i].text, DeviceFonts.BodyBold, 21, HUDTheme.TextMain, TextAnchor.MiddleLeft);
                    t.rectTransform.FillParent(60f, 0f, 0f, 0f);
                }
            }

            static Color SymColor(Sym s, bool dark) => s switch
            {
                Sym.Cherry => new Color(0.85f, 0.08f, 0.15f),
                Sym.Lemon => new Color(1f, 0.85f, 0.15f),
                Sym.Bell => new Color(0.95f, 0.7f, 0.2f),
                Sym.Bar => dark ? new Color(0.08f, 0.08f, 0.1f) : Color.white,
                Sym.Gem => new Color(0.2f, 0.75f, 1f),
                _ => new Color(0.9f, 0.05f, 0.1f),
            };

            static void Show(Cell c, Sym s, bool onDark = false)
            {
                c.stem.enabled = s == Sym.Cherry;
                Sprite sp = s switch { Sym.Cherry => CasinoArt.Cherries, Sym.Lemon => CasinoArt.Lemon, Sym.Bell => CasinoArt.Bell, Sym.Gem => CasinoArt.Gem, _ => null };
                c.shape.enabled = sp != null;
                c.shape.sprite = sp;
                c.shape.color = SymColor(s, !onDark);
                c.label.text = s == Sym.Seven ? "7" : s == Sym.Bar ? "BAR" : "";
                c.label.fontSize = s == Sym.Bar ? (onDark ? 14 : 40) : (onDark ? 30 : 84);
                c.label.color = SymColor(s, !onDark);
            }

            static void Layout(Reel r)
            {
                for (int k = 0; k < 4; k++)
                    r.cells[k].rt.anchoredPosition = new Vector2(0f, (2 - k) * CellH - CellH - r.offset + CellH);
            }

            void Spin()
            {
                if (_spinning) return;
                long bet = W.Bet;
                if (!Stake(bet)) return;
                _stake = bet;
                _result = new[] { Roll(), Roll(), Roll() };
                (_return, _what) = Evaluate(_result, bet);
                _spinning = true;
                _t = 0f;
                for (int i = 0; i < 3; i++)
                {
                    _reels[i].spinning = true;
                    _reels[i].speed = 1900f + i * 120f;
                    _reels[i].stopAt = 0.95f + i * 0.45f;
                }
                HUDAudio.Play(HUDAudio.Reload, 0.6f, 1.4f);
                W.Refresh();
            }

            static (long, string) Evaluate(Sym[] r, long bet)
            {
                int cherries = 0;
                foreach (var s in r) if (s == Sym.Cherry) cherries++;
                if (r[0] == r[1] && r[1] == r[2])
                    return ((long)Mathf.Round(bet * Triple[(int)r[0]]), r[0] == Sym.Seven ? "JACKPOT! TRIPLE SEVEN" : "THREE " + r[0].ToString().ToUpperInvariant() + "S");
                if (cherries == 2) return (bet * 2, "TWO CHERRIES");
                if (cherries == 1) return (bet / 2, "ONE CHERRY");
                return (0, "NO LUCK");
            }

            public override void Tick(float dt)
            {
                if (!_spinning) return;
                _t += dt;
                bool any = false;
                for (int i = 0; i < 3; i++)
                {
                    var r = _reels[i];
                    if (r.spinning)
                    {
                        any = true;
                        r.offset += r.speed * dt;
                        while (r.offset >= CellH)
                        {
                            r.offset -= CellH;
                            for (int k = 3; k > 0; k--) r.syms[k] = r.syms[k - 1];
                            r.syms[0] = Roll();
                            for (int k = 0; k < 4; k++) Show(r.cells[k], r.syms[k]);
                        }
                        if (_t >= r.stopAt)
                        {
                            r.spinning = false;
                            r.syms[0] = Roll();
                            r.syms[1] = Roll();
                            r.syms[2] = _result[i];
                            r.syms[3] = Roll();
                            for (int k = 0; k < 4; k++) Show(r.cells[k], r.syms[k]);
                            r.offset = 0f;
                            r.bounce = 1f;
                            HUDAudio.Play(HUDAudio.UIClick, 0.9f, 0.7f);
                        }
                        Layout(r);
                    }
                    else if (r.bounce > 0f)
                    {
                        any = true;
                        r.bounce = Mathf.Max(0f, r.bounce - dt * 4f);
                        r.offset = -Mathf.Sin(r.bounce * Mathf.PI) * 16f * r.bounce;
                        Layout(r);
                    }
                }
                if (!any) Done();
            }

            void Done()
            {
                if (!_spinning) return;
                _spinning = false;
                Payout(_return, _stake, _what);
                if (_return >= _stake * 10) HUDAudio.Play(HUDAudio.HealSound, 1f, 1.3f);
            }

            public override void Finish() => Done();

            public override void Refresh()
            {
                if (_spin != null) _spin.interactable = !_spinning;
            }
        }

        // ------------------------------------------------------------------ roulette

        sealed class RouletteGame : Game
        {
            enum BetKind { Red, Black, Odd, Even, Low, High, Dozen1, Dozen2, Dozen3, Number }
            const float R = 230f, Dur = 5.2f;

            RectTransform _wheel, _ball;
            BetKind _kind = BetKind.Red;
            int _number = 17;
            readonly List<(BetKind kind, Button b)> _betButtons = new List<(BetKind, Button)>();
            Text _numText, _betLabel;
            Button _spin;
            RectTransform _history;
            readonly List<int> _last = new List<int>();

            bool _spinning;
            float _t, _wheel0, _wheelSpin, _ballEnd;
            int _result;
            long _stake, _return;
            string _what;

            public override CasinoGame Kind => CasinoGame.Roulette;
            public override string Title => "ROULETTE";
            public override bool Busy => _spinning;

            public override void Build(RectTransform area)
            {
                var holder = DeviceUI.Rect(area, "Wheel Holder").Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-320f, 10f), new Vector2(2f * R, 2f * R));
                DeviceUI.Img(holder, new Color(0f, 0f, 0f, 0.5f), CasinoArt.Disc, "Shadow").rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(6f, -8f), new Vector2(2.2f * R, 2.2f * R));
                var wheel = DeviceUI.Img(holder, Color.white, CasinoArt.Wheel, "Wheel");
                _wheel = wheel.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f * R, 2f * R));
                float seg = 360f / 37f;
                for (int i = 0; i < 37; i++)
                {
                    float a = i * seg;
                    var t = DeviceUI.Text(_wheel, CasinoArt.WheelOrder[i].ToString(), DeviceFonts.BodyBold, 17, Color.white, TextAnchor.MiddleCenter, false, "N");
                    var rt = t.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 22f));
                    float rad = a * Mathf.Deg2Rad;
                    rt.anchoredPosition = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * (R * 0.85f);
                    rt.localEulerAngles = new Vector3(0f, 0f, -a);
                }
                var ball = DeviceUI.Img(holder, Color.white, CasinoArt.Disc, "Ball");
                _ball = ball.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, R * 0.88f), new Vector2(18f, 18f));
                _wheel0 = Random.Range(0f, 360f);
                _wheel.localEulerAngles = new Vector3(0f, 0f, _wheel0);

                // Betting board.
                var board = HUDTheme.Img("Board", area, HUDTheme.Panel, new Color(0.03f, 0.16f, 0.08f, 1f)).rectTransform
                    .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(300f, 30f), new Vector2(600f, 430f));
                HUDTheme.Img("Frame", board, HUDTheme.Frame, W._accent.WithAlpha(0.45f)).rectTransform.Fill();
                var h = DeviceUI.Text(board, DeviceUI.Track("YOUR BET"), DeviceFonts.Display, 12, W._accent, TextAnchor.UpperLeft);
                h.rectTransform.FillParent(24f, 18f, 20f, 0f);
                var defs = new (BetKind k, string label, Color c)[]
                {
                    (BetKind.Red, "RED  1:1", CasinoArt.RouletteRed), (BetKind.Black, "BLACK  1:1", new Color(0.2f, 0.2f, 0.22f)),
                    (BetKind.Odd, "ODD  1:1", new Color(0.3f, 0.45f, 0.35f)), (BetKind.Even, "EVEN  1:1", new Color(0.3f, 0.45f, 0.35f)),
                    (BetKind.Low, "1–18  1:1", new Color(0.3f, 0.45f, 0.35f)), (BetKind.High, "19–36  1:1", new Color(0.3f, 0.45f, 0.35f)),
                    (BetKind.Dozen1, "1ST 12  2:1", new Color(0.35f, 0.4f, 0.55f)), (BetKind.Dozen2, "2ND 12  2:1", new Color(0.35f, 0.4f, 0.55f)),
                    (BetKind.Dozen3, "3RD 12  2:1", new Color(0.35f, 0.4f, 0.55f)),
                };
                for (int i = 0; i < defs.Length; i++)
                {
                    var d = defs[i];
                    int col = i < 6 ? i % 2 : i - 6, row = i < 6 ? i / 2 : 3;
                    float w = i < 6 ? 270f : 176f;
                    float x = i < 6 ? 24f + col * 282f : 24f + col * 188f;
                    var b = DeviceUI.Button(board, d.label, ButtonLook.Solid(d.c, Color.white), () => Select(d.k), DeviceFonts.Display, 14);
                    ((RectTransform)b.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -52f - row * 58f), new Vector2(w, 48f));
                    _betButtons.Add((d.k, b));
                }
                // Straight number.
                var num = DeviceUI.Button(board, "NUMBER  35:1", ButtonLook.Solid(CasinoArt.RouletteGreen, Color.white), () => Select(BetKind.Number), DeviceFonts.Display, 14);
                ((RectTransform)num.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -52f - 4 * 58f), new Vector2(270f, 48f));
                _betButtons.Add((BetKind.Number, num));
                var minus = DeviceUI.Button(board, "–", ButtonLook.Outline(Color.white, new Color(0.02f, 0.1f, 0.05f)), () => StepNumber(-1), DeviceFonts.Heavy, 22);
                ((RectTransform)minus.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(306f, -52f - 4 * 58f), new Vector2(60f, 48f));
                _numText = DeviceUI.Text(board, "", DeviceFonts.Heavy, 30, Color.white, TextAnchor.MiddleCenter);
                _numText.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(370f, -52f - 4 * 58f), new Vector2(100f, 48f));
                var plus = DeviceUI.Button(board, "+", ButtonLook.Outline(Color.white, new Color(0.02f, 0.1f, 0.05f)), () => StepNumber(1), DeviceFonts.Heavy, 22);
                ((RectTransform)plus.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(474f, -52f - 4 * 58f), new Vector2(60f, 48f));
                _betLabel = DeviceUI.Text(board, "", DeviceFonts.BodyBold, 20, HUDTheme.TextMain, TextAnchor.UpperLeft);
                _betLabel.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 18f), new Vector2(560f, 30f));

                _spin = BigButton(area, "SPIN", W._accent, Spin, new Vector2(300f, -230f), new Vector2(260f, 56f));
                _history = DeviceUI.Rect(area, "History").Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-320f, -268f), new Vector2(460f, 34f));
                Refresh();
            }

            void Select(BetKind k)
            {
                if (_spinning) return;
                _kind = k;
                Refresh();
            }

            void StepNumber(int d)
            {
                if (_spinning) return;
                _number = (_number + d + 37) % 37;
                _kind = BetKind.Number;
                Refresh();
            }

            static string Describe(BetKind k, int n) => k switch
            {
                BetKind.Red => "RED", BetKind.Black => "BLACK", BetKind.Odd => "ODD", BetKind.Even => "EVEN",
                BetKind.Low => "1–18", BetKind.High => "19–36", BetKind.Dozen1 => "1ST DOZEN", BetKind.Dozen2 => "2ND DOZEN", BetKind.Dozen3 => "3RD DOZEN",
                _ => "NUMBER " + n,
            };

            static int Multiplier(BetKind k, int n, int result)
            {
                bool win = k switch
                {
                    BetKind.Red => result != 0 && CasinoArt.IsRed(result),
                    BetKind.Black => result != 0 && !CasinoArt.IsRed(result),
                    BetKind.Odd => result != 0 && result % 2 == 1,
                    BetKind.Even => result != 0 && result % 2 == 0,
                    BetKind.Low => result >= 1 && result <= 18,
                    BetKind.High => result >= 19,
                    BetKind.Dozen1 => result >= 1 && result <= 12,
                    BetKind.Dozen2 => result >= 13 && result <= 24,
                    BetKind.Dozen3 => result >= 25,
                    _ => result == n,
                };
                if (!win) return 0;
                return k == BetKind.Number ? 36 : k >= BetKind.Dozen1 ? 3 : 2;
            }

            void Spin()
            {
                if (_spinning) return;
                long bet = W.Bet;
                if (!Stake(bet)) return;
                _stake = bet;
                _result = Random.Range(0, 37);
                _return = bet * Multiplier(_kind, _number, _result);
                _what = Describe(_kind, _number) + "  //  " + _result + (_result == 0 ? " GREEN" : CasinoArt.IsRed(_result) ? " RED" : " BLACK");
                int idx = Array.IndexOf(CasinoArt.WheelOrder, _result);
                float seg = 360f / 37f;
                _wheel0 = _wheel.localEulerAngles.z;
                _wheelSpin = 540f + Random.Range(0f, 360f);
                float wheelEnd = _wheel0 + _wheelSpin;
                _ballEnd = idx * seg - wheelEnd;
                _t = 0f;
                _spinning = true;
                HUDAudio.Play(HUDAudio.Swing, 0.7f, 0.6f);
                W.Refresh();
            }

            public override void Tick(float dt)
            {
                if (!_spinning) return;
                _t = Mathf.Min(Dur, _t + dt);
                float u = _t / Dur;
                float e = 1f - Mathf.Pow(1f - u, 3f);
                _wheel.localEulerAngles = new Vector3(0f, 0f, _wheel0 + _wheelSpin * e);
                float eb = 1f - Mathf.Pow(1f - u, 2.2f);
                float beta = _ballEnd - (1f - eb) * 360f * 5f;
                float radius = Mathf.Lerp(R * 0.97f, R * 0.66f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 0.92f, u)));
                radius += Mathf.Sin(u * 50f) * 5f * Mathf.InverseLerp(0.98f, 0.75f, u) * Mathf.InverseLerp(0.6f, 0.75f, u);
                float rad = beta * Mathf.Deg2Rad;
                _ball.anchoredPosition = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * radius;
                if (_t >= Dur) Done();
            }

            void Done()
            {
                if (!_spinning) return;
                _spinning = false;
                _last.Insert(0, _result);
                if (_last.Count > 12) _last.RemoveAt(_last.Count - 1);
                Payout(_return, _stake, _what);
                RefreshHistory();
            }

            public override void Finish() => Done();

            void RefreshHistory()
            {
                for (int i = _history.childCount - 1; i >= 0; i--) Destroy(_history.GetChild(i).gameObject);
                for (int i = 0; i < _last.Count; i++)
                {
                    int n = _last[i];
                    var chip = DeviceUI.Img(_history, CasinoArt.NumberColor(n), CasinoArt.Disc, "Result");
                    chip.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(i * 38f, 0f), new Vector2(34f, 34f));
                    var t = DeviceUI.Text(chip.rectTransform, n.ToString(), DeviceFonts.BodyBold, 16, Color.white, TextAnchor.MiddleCenter);
                    t.rectTransform.FillParent();
                    if (i == 0) chip.rectTransform.localScale = Vector3.one * 1.15f;
                }
            }

            public override void Refresh()
            {
                foreach (var (k, b) in _betButtons)
                {
                    b.interactable = !_spinning;
                    var img = b.GetComponent<Image>();
                    var border = b.transform.Find("Selected");
                    bool on = k == _kind;
                    if (on && border == null)
                    {
                        var s = HUDTheme.Img("Selected", b.transform, HUDTheme.Frame, Color.white).rectTransform;
                        s.Fill(-3f);
                    }
                    else if (!on && border != null) Destroy(border.gameObject);
                }
                if (_numText != null) _numText.text = _number.ToString();
                if (_betLabel != null) _betLabel.text = $"{Bank.Format(W.Bet)} on {Describe(_kind, _number)}  ·  pays {Bank.Format(W.Bet * (_kind == BetKind.Number ? 36 : _kind >= BetKind.Dozen1 ? 3 : 2))}";
                if (_spin != null) _spin.interactable = !_spinning;
            }
        }

        // ------------------------------------------------------------------ blackjack

        sealed class BlackjackGame : Game
        {
            enum Phase { Idle, Dealing, Player, Dealer }
            const float CardW = 104f, CardH = 148f, Step = 0.38f;

            readonly List<int> _shoe = new List<int>();
            readonly List<int> _player = new List<int>(), _dealer = new List<int>();
            readonly List<(bool dealer, int index)> _queue = new List<(bool, int)>();
            readonly List<RectTransform> _playerCards = new List<RectTransform>(), _dealerCards = new List<RectTransform>();
            RectTransform _table, _hole;
            Text _playerLabel, _dealerLabel;
            Button _deal, _hit, _stand, _double;
            Phase _phase;
            float _wait;
            bool _revealHole, _holeShown, _settlePending;
            long _stake, _return;
            string _what;

            public override CasinoGame Kind => CasinoGame.Blackjack;
            public override string Title => "BLACKJACK";
            public override bool Busy => _phase != Phase.Idle || _settlePending;

            public override void Build(RectTransform area)
            {
                var felt = HUDTheme.Img("Felt", area, HUDTheme.Panel, new Color(0.03f, 0.25f, 0.12f, 1f)).rectTransform
                    .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(1180f, 470f));
                HUDTheme.Img("Frame", felt, HUDTheme.Frame, W._accent.WithAlpha(0.6f)).rectTransform.Fill();
                var rules = DeviceUI.Text(felt, DeviceUI.Track("BLACKJACK PAYS 3 TO 2  //  DEALER STANDS ON ALL 17S"), DeviceFonts.Display, 12, W._accent.WithAlpha(0.8f), TextAnchor.MiddleCenter);
                rules.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(900f, 24f));
                _table = felt;
                _dealerLabel = DeviceUI.Text(felt, "DEALER", DeviceFonts.Display, 14, HUDTheme.TextMain, TextAnchor.UpperLeft);
                _dealerLabel.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -18f), new Vector2(300f, 22f));
                _playerLabel = DeviceUI.Text(felt, "YOU", DeviceFonts.Display, 14, HUDTheme.TextMain, TextAnchor.LowerLeft);
                _playerLabel.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 18f), new Vector2(300f, 22f));

                _deal = BigButton(area, "DEAL", W._accent, Deal, new Vector2(0f, -248f), new Vector2(220f, 52f));
                _hit = BigButton(area, "HIT", new Color(0.4f, 1f, 0.55f), Hit, new Vector2(-240f, -248f), new Vector2(200f, 52f));
                _stand = BigButton(area, "STAND", new Color(1f, 0.45f, 0.45f), Stand, new Vector2(0f, -248f), new Vector2(200f, 52f));
                _double = BigButton(area, "DOUBLE", new Color(0.45f, 0.75f, 1f), Double, new Vector2(240f, -248f), new Vector2(200f, 52f));
                Refresh();
            }

            // ---- rules

            int Draw()
            {
                if (_shoe.Count < 60)
                {
                    _shoe.Clear();
                    for (int d = 0; d < 6; d++) for (int c = 0; c < 52; c++) _shoe.Add(c);
                    for (int i = _shoe.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (_shoe[i], _shoe[j]) = (_shoe[j], _shoe[i]); }
                }
                int card = _shoe[_shoe.Count - 1];
                _shoe.RemoveAt(_shoe.Count - 1);
                return card;
            }

            static int Rank(int card) => card % 13;           // 0 = ace ... 12 = king
            static int Suit(int card) => card / 13;
            static string RankName(int r) => r switch { 0 => "A", 10 => "J", 11 => "Q", 12 => "K", _ => (r + 1).ToString() };

            static int Value(List<int> hand, int count, out bool soft)
            {
                int total = 0, aces = 0;
                for (int i = 0; i < count && i < hand.Count; i++)
                {
                    int r = Rank(hand[i]);
                    if (r == 0) { aces++; total += 11; }
                    else total += Mathf.Min(10, r + 1);
                }
                while (total > 21 && aces > 0) { total -= 10; aces--; }
                soft = aces > 0;
                return total;
            }

            static int Value(List<int> hand) => Value(hand, hand.Count, out _);
            static bool Natural(List<int> hand) => hand.Count == 2 && Value(hand) == 21;

            void Deal()
            {
                if (Busy) return;
                long bet = W.Bet;
                if (!Stake(bet)) return;
                _stake = bet;
                Clear();
                _player.Add(Draw()); _dealer.Add(Draw()); _player.Add(Draw()); _dealer.Add(Draw());
                _queue.Add((false, 0)); _queue.Add((true, 0)); _queue.Add((false, 1)); _queue.Add((true, 1));
                _phase = Phase.Dealing;
                _wait = 0.1f;
                HUDAudio.Play(HUDAudio.Swing, 0.5f, 1.6f);
                W.Refresh();
            }

            void Clear()
            {
                foreach (var c in _playerCards) if (c != null) Destroy(c.gameObject);
                foreach (var c in _dealerCards) if (c != null) Destroy(c.gameObject);
                _playerCards.Clear();
                _dealerCards.Clear();
                _player.Clear();
                _dealer.Clear();
                _queue.Clear();
                _hole = null;
                _revealHole = _holeShown = false;
            }

            /// <summary>After the deal: naturals end the hand at once; otherwise it's the player's turn.</summary>
            void AfterDeal()
            {
                bool pn = Natural(_player), dn = Natural(_dealer);
                if (pn || dn)
                {
                    _revealHole = true;
                    if (pn && dn) Resolve(_stake, "BOTH BLACKJACK");
                    else if (pn) Resolve(_stake + _stake * 3 / 2, "BLACKJACK!");
                    else Resolve(0, "DEALER BLACKJACK");
                    return;
                }
                _phase = Phase.Player;
                W.Refresh();
            }

            void Hit()
            {
                if (_phase != Phase.Player || _queue.Count > 0) return;
                _player.Add(Draw());
                _queue.Add((false, _player.Count - 1));
                W.Refresh();
            }

            void Double()
            {
                if (_phase != Phase.Player || _queue.Count > 0 || _player.Count != 2) return;
                if (!Stake(_stake)) return;
                _stake *= 2;
                _player.Add(Draw());
                _queue.Add((false, _player.Count - 1));
                if (Value(_player) > 21) { _revealHole = true; Resolve(0, "DOUBLED AND BUST"); return; }
                DealerPlays();
            }

            void Stand()
            {
                if (_phase != Phase.Player || _queue.Count > 0) return;
                DealerPlays();
            }

            /// <summary>The dealer's whole turn is decided now and shown card by card.</summary>
            void DealerPlays()
            {
                _phase = Phase.Dealer;
                _revealHole = true;
                while (Value(_dealer) < 17)
                {
                    _dealer.Add(Draw());
                    _queue.Add((true, _dealer.Count - 1));
                }
                int p = Value(_player), d = Value(_dealer);
                if (d > 21) Resolve(_stake * 2, $"DEALER BUSTS ({d})");
                else if (p > d) Resolve(_stake * 2, $"{p} BEATS {d}");
                else if (p == d) Resolve(_stake, $"PUSH AT {p}");
                else Resolve(0, $"DEALER {d} BEATS {p}");
            }

            void Resolve(long returned, string what)
            {
                _return = returned;
                _what = what;
                _settlePending = true;
                if (_phase == Phase.Player || _phase == Phase.Dealing) _phase = Phase.Dealer;
                W.Refresh();
            }

            void PlayerCheck()
            {
                // After each card the player gets: bust ends the hand, 21 stands automatically.
                if (_phase != Phase.Player || _queue.Count > 0) return;
                int v = Value(_player);
                if (v > 21) { _revealHole = true; Resolve(0, $"BUST ({v})"); }
                else if (v == 21) DealerPlays();
            }

            // ---- animation

            public override void Tick(float dt)
            {
                AnimateCards(dt);
                if (_phase == Phase.Idle) return;
                _wait -= dt;
                if (_wait > 0f) return;
                if (_queue.Count > 0)
                {
                    var (dealer, index) = _queue[0];
                    // The dealer's draws wait until the hole card has been turned over.
                    if (dealer && index >= 2 && _revealHole && !_holeShown) { RevealHole(); _wait = Step; return; }
                    _queue.RemoveAt(0);
                    Spawn(dealer, index);
                    _wait = Step;
                    if (_queue.Count == 0)
                    {
                        if (_phase == Phase.Dealing) { AfterDeal(); _wait = Step; }
                        else PlayerCheck();
                    }
                    Labels();
                    W.Refresh();
                    return;
                }
                if (_revealHole && !_holeShown) { RevealHole(); _wait = Step; return; }
                if (_settlePending) Settle();
            }

            void Settle()
            {
                if (!_settlePending) return;
                _settlePending = false;
                _phase = Phase.Idle;
                Labels();
                Payout(_return, _stake, _what);
            }

            public override void Finish()
            {
                if (_phase == Phase.Idle && !_settlePending) return;
                if (_phase == Phase.Dealing) { _queue.Clear(); AfterDeal(); }
                if (_phase == Phase.Player) DealerPlays();
                Settle();
            }

            void Spawn(bool dealer, int index)
            {
                var hand = dealer ? _dealer : _player;
                var list = dealer ? _dealerCards : _playerCards;
                bool faceDown = dealer && index == 1 && !_holeShown;
                var card = MakeCard(hand[index], faceDown);
                card.anchoredPosition = new Vector2(500f, 180f);
                card.localEulerAngles = new Vector3(0f, 0f, Random.Range(-14f, 14f));
                list.Add(card);
                if (faceDown) _hole = card;
                HUDAudio.Play(HUDAudio.UIClick, 0.8f, 1.3f);
            }

            void RevealHole()
            {
                _holeShown = true;
                if (_hole != null && _dealer.Count > 1)
                {
                    var pos = _hole.anchoredPosition;
                    int i = _dealerCards.IndexOf(_hole);
                    Destroy(_hole.gameObject);
                    var c = MakeCard(_dealer[1], false);
                    c.anchoredPosition = pos;
                    if (i >= 0) _dealerCards[i] = c;
                    _hole = null;
                }
                HUDAudio.Play(HUDAudio.UIClick, 0.8f, 1.1f);
                Labels();
            }

            void AnimateCards(float dt)
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    var list = pass == 0 ? _playerCards : _dealerCards;
                    float y = pass == 0 ? -90f : 100f;
                    float start = -(list.Count - 1) * (CardW * 0.62f) * 0.5f;
                    for (int i = 0; i < list.Count; i++)
                    {
                        var c = list[i];
                        if (c == null) continue;
                        var target = new Vector2(start + i * CardW * 0.62f, y);
                        c.anchoredPosition = Vector2.Lerp(c.anchoredPosition, target, 1f - Mathf.Exp(-dt * 14f));
                        c.localEulerAngles = new Vector3(0f, 0f, Mathf.LerpAngle(c.localEulerAngles.z, 0f, 1f - Mathf.Exp(-dt * 10f)));
                    }
                }
            }

            RectTransform MakeCard(int card, bool faceDown)
            {
                var img = HUDTheme.Img("Card", _table, HUDTheme.Panel, faceDown ? new Color(0.55f, 0.08f, 0.15f) : new Color(0.97f, 0.96f, 0.93f));
                var rt = img.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(CardW, CardH));
                HUDTheme.Img("Edge", rt, HUDTheme.Frame, faceDown ? W._accent : new Color(0.7f, 0.68f, 0.62f)).rectTransform.Fill();
                if (faceDown)
                {
                    var d = DeviceUI.Img(rt, W._accent.WithAlpha(0.6f), CasinoArt.Diamonds, "Back");
                    d.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 90f));
                    return rt;
                }
                int suit = Suit(card);
                var color = CasinoArt.SuitIsRed(suit) ? new Color(0.8f, 0.08f, 0.15f) : new Color(0.08f, 0.08f, 0.1f);
                var rank = DeviceUI.Text(rt, RankName(Rank(card)), DeviceFonts.Heavy, 26, color, TextAnchor.UpperLeft);
                rank.rectTransform.FillParent(10f, 6f, 0f, 0f);
                var small = DeviceUI.Img(rt, color, CasinoArt.Suit(suit), "Small Suit");
                small.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -40f), new Vector2(24f, 24f));
                var big = DeviceUI.Img(rt, color, CasinoArt.Suit(suit), "Suit");
                big.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(6f, -12f), new Vector2(62f, 62f));
                return rt;
            }

            void Labels()
            {
                int shownP = _playerCards.Count;
                int pv = Value(_player, shownP, out bool psoft);
                _playerLabel.text = shownP == 0 ? "YOU" : $"YOU  //  {(psoft && pv < 21 ? "SOFT " : "")}{pv}";
                int shownD = _dealerCards.Count;
                if (shownD == 0) _dealerLabel.text = "DEALER";
                else if (!_holeShown) _dealerLabel.text = $"DEALER  //  {Value(_dealer, 1, out _)} + ?";
                else _dealerLabel.text = $"DEALER  //  {Value(_dealer, shownD, out _)}";
            }

            public override void Refresh()
            {
                if (_deal == null) return;
                bool idle = _phase == Phase.Idle && !_settlePending;
                bool turn = _phase == Phase.Player && _queue.Count == 0;
                _deal.gameObject.SetActive(idle);
                _hit.gameObject.SetActive(!idle);
                _stand.gameObject.SetActive(!idle);
                _double.gameObject.SetActive(!idle);
                _hit.interactable = turn;
                _stand.interactable = turn;
                _double.interactable = turn && _player.Count == 2 && W.Available >= _stake;
            }
        }
    }
}
