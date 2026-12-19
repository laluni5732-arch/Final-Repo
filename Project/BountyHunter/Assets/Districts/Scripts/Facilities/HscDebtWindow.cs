using System;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Districts
{
    /// <summary>
    /// The HSC debt tracker the front-desk clerk at HSC Headquarters shows you: what's left of the reconstruction
    /// bill, how much is paid off (and from what: bounties, missions and gigs, the casino, payments here), what the
    /// casino tab added, the latest activity, and buttons to pay toward it from your bank.
    /// </summary>
    public class HscDebtWindow : OverlayWindow
    {
        public static void Show() { if (NetAccounts.EnsureSignedIn() != null) Open<HscDebtWindow>(); }

        protected override bool InteractCloses => true;

        static readonly Color Cyan = HscDebt.Cyan, Red = new Color(1f, 0.36f, 0.42f), Green = new Color(0.33f, 0.92f, 0.6f);
        static readonly long[] PayAmounts = { 1000, 10000, 100000 };
        const float PW = 1440f, PH = 860f, Pad = 34f;

        NetAccount _acc;
        RectTransform _panel, _body;
        string _msg;
        Color _msgColor;

        protected override void Build(RectTransform screen)
        {
            _acc = NetAccounts.EnsureSignedIn();
            DeviceUI.Img(screen, new Color(0.005f, 0.01f, 0.02f, 0.88f), null, "Dim", raycast: true).rectTransform.FillParent();
            _panel = HUDTheme.Img("HSC Debt", screen, HUDTheme.Panel, new Color(0.02f, 0.035f, 0.055f, 1f), raycast: true).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(PW, PH));
            HUDTheme.Img("Frame", _panel, HUDTheme.Frame, Cyan.WithAlpha(0.55f)).rectTransform.Fill();
            HUDTheme.Img("Accent", _panel, null, Cyan).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -1f), new Vector2(220f, 3f));

            var kicker = DeviceUI.Text(_panel, DeviceUI.Track("HUMAN SYSTEMS CHECK  //  RECONSTRUCTION ACCOUNT HSC-MED-0001"), DeviceFonts.Display, 12, Cyan, TextAnchor.UpperLeft);
            kicker.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -22f), new Vector2(900f, 20f));
            var title = DeviceUI.Text(_panel, "YOUR HSC DEBT", DeviceFonts.Heavy, 40, HUDTheme.TextMain, TextAnchor.UpperLeft);
            title.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -44f), new Vector2(700f, 52f));
            DeviceUI.AddGlow(title, Cyan, 0.5f);
            if (_acc != null)
            {
                var who = DeviceUI.Text(_panel, _acc.displayName + "\n<color=#" + HUDTheme.Hex(HUDTheme.TextDim) + ">HSC ID " + _acc.username + "</color>",
                    DeviceFonts.BodyBold, 19, HUDTheme.TextMain, TextAnchor.UpperRight);
                who.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-Pad, -26f), new Vector2(600f, 56f));
            }

            _body = DeviceUI.Rect(_panel, "Body").FillParent(0f, 110f, 0f, 0f);
            var k = HUDTheme.Hex(Cyan);
            var foot = DeviceUI.Text(_panel, $"Every bounty and every mission or HSC gig you complete pays the same amount off this debt.  ·  <color=#{k}>{Keybinds.Name(GameAction.Interact)}</color> / <color=#{k}>ESC</color>  close",
                DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.MiddleLeft);
            foot.rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(Pad, 12f), new Vector2(PW - Pad * 2f, 28f));
            Rebuild();
        }

        void Rebuild()
        {
            if (_body == null) return;
            for (int i = _body.childCount - 1; i >= 0; i--) Destroy(_body.GetChild(i).gameObject);
            if (_acc == null) return;
            var l = HscDebt.Ledger(_acc);
            float colW = 700f;

            // ---- left: what's left, progress, breakdown
            var left = DeviceUI.Rect(_body, "Left").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, 0f), new Vector2(colW, 640f));
            Label(left, "DEBT LEFT", 0f, 0f);
            bool clear = l.IsCleared;
            var owed = DeviceUI.Text(left, clear ? "CLEARED" : Bank.Format(l.owed), DeviceFonts.Heavy, 66, clear ? Green : Red, TextAnchor.UpperLeft);
            owed.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -20f), new Vector2(colW, 80f));
            DeviceUI.AddGlow(owed, clear ? Green : Red, 0.6f);

            // Progress bar.
            var bar = DeviceUI.Img(left, new Color(0.06f, 0.1f, 0.14f, 1f), null, "Bar").rectTransform
                .Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -112f), new Vector2(colW, 30f));
            HUDTheme.Img("Frame", bar, HUDTheme.Frame, Cyan.WithAlpha(0.5f)).rectTransform.Fill();
            float p = l.Progress;
            var fill = DeviceUI.Img(bar, Cyan, null, "Fill").rectTransform;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(p > 0f ? Mathf.Max(p, 16f / colW) : 0f, 1f);   // a sliver (16 px) shows any progress at all
            fill.offsetMin = new Vector2(2f, 2f);
            fill.offsetMax = new Vector2(-2f, -2f);
            var pct = DeviceUI.Text(left, "PAID OFF  " + Bank.Format(l.PaidTotal) + "   ·   " + HscDebt.Percent(p), DeviceFonts.Heavy, 26, Cyan, TextAnchor.UpperLeft);
            pct.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -152f), new Vector2(colW, 34f));
            var of = DeviceUI.Text(left, "of " + Bank.Format(l.TotalOwedEver) + " owed in all:  the " + Bank.Format(l.original) + " reconstruction bill" +
                                         (l.addedCasinoTab > 0 ? " + " + Bank.Format(l.addedCasinoTab) + " on your casino tab" : ""),
                DeviceFonts.Body, 18, HUDTheme.TextDim, TextAnchor.UpperLeft, true);
            of.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -188f), new Vector2(colW, 50f));

            // Breakdown tiles (2 × 2) and the casino tab.
            Label(left, "HOW YOU'VE PAID IT", 0f, 246f);
            Tile(left, 0, 0, "BOUNTIES", l.paidBounties, l.bountiesCounted + (l.bountiesCounted == 1 ? " bounty" : " bounties") + " turned in");
            Tile(left, 1, 0, "MISSIONS & GIGS", l.paidMissions, l.missionsCounted + (l.missionsCounted == 1 ? " job" : " jobs") + " done");
            Tile(left, 0, 1, "CASINO", l.paidCasino, "chips cashed out to HSC");
            Tile(left, 1, 1, "DIRECT PAYMENTS", l.paidDirect, "paid here at the desk");
            var tab = DeviceUI.Text(left, "ADDED ON YOUR CASINO TAB   " + (l.addedCasinoTab > 0 ? "+" + Bank.Format(l.addedCasinoTab) : "$0") +
                                          "      ·      CHIPS HELD  " + Bank.Format(CasinoChips.Chips(_acc)),
                DeviceFonts.BodyBold, 18, l.addedCasinoTab > 0 ? HUDTheme.Warn : HUDTheme.TextDim, TextAnchor.UpperLeft);
            tab.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -522f), new Vector2(colW, 28f));

            // ---- right: recent activity
            float rx = Pad + colW + 36f, rw = PW - rx - Pad;
            var right = HUDTheme.Img("Activity", _body, HUDTheme.Panel, new Color(0.03f, 0.05f, 0.075f, 1f)).rectTransform
                .Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(rx, 0f), new Vector2(rw, 470f));
            HUDTheme.Img("Frame", right, HUDTheme.Frame, Cyan.WithAlpha(0.25f)).rectTransform.Fill();
            Label(right, "RECENT ACTIVITY", 22f, 18f);
            var sr = DeviceUI.Scroll(right, out var content, 0f, new RectOffset(0, 0, 0, 8), Cyan.WithAlpha(0.6f));
            ((RectTransform)sr.transform).FillParent(10f, 48f, 8f, 10f);
            if (l.history.Count == 0)
            {
                var none = DeviceUI.Text(content, "Nothing yet. Turn in a bounty or finish a mission and it shows up here.", DeviceFonts.Body, 18, HUDTheme.TextDim, TextAnchor.MiddleLeft, true);
                none.Layout(60f);
            }
            for (int i = l.history.Count - 1, n = 0; i >= 0 && n < 30; i--, n++)
            {
                var e = l.history[i];
                var row = DeviceUI.Rect(content, "Row");
                row.Layout(56f);
                if (n % 2 == 0) DeviceUI.Img(row, new Color(0.05f, 0.08f, 0.11f, 1f), null, "Stripe").rectTransform.FillParent();
                var date = DeviceUI.Text(row, new DateTime(e.time).ToString("dd MMM\nHH:mm"), DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.MiddleLeft);
                date.rectTransform.FillParent(12f, 0f, 0f, 0f);
                var memo = DeviceUI.Text(row, e.memo, DeviceFonts.BodyBold, 17, HUDTheme.TextMain, TextAnchor.MiddleLeft, true);
                memo.rectTransform.FillParent(84f, 0f, 170f, 0f);
                bool paid = e.amount >= 0;
                var amt = DeviceUI.Text(row, (paid ? "-" : "+") + Bank.Format(Math.Abs(e.amount)), DeviceFonts.Display, 15, paid ? Green : Red, TextAnchor.MiddleRight);
                amt.rectTransform.FillParent(0f, 0f, 14f, 0f);
            }

            // ---- bottom right: pay toward it
            var pay = HUDTheme.Img("Pay", _body, HUDTheme.Panel, new Color(0.03f, 0.05f, 0.075f, 1f)).rectTransform
                .Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(rx, -486f), new Vector2(rw, 214f));
            HUDTheme.Img("Frame", pay, HUDTheme.Frame, Cyan.WithAlpha(0.25f)).rectTransform.Fill();
            Label(pay, "PAY TOWARD MY DEBT  //  FROM " + Bank.BankName + "  " + Bank.Format(_acc.balance), 22f, 18f);
            float bx = 22f, bw = (rw - 44f - 3 * 10f) / 4f;
            for (int i = 0; i < PayAmounts.Length; i++)
            {
                long v = PayAmounts[i];
                var b = DeviceUI.Button(pay, Bank.Format(v), ButtonLook.Outline(Cyan, new Color(0.02f, 0.035f, 0.055f)), () => Pay(v), DeviceFonts.Heavy, 18);
                ((RectTransform)b.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(bx + i * (bw + 10f), -54f), new Vector2(bw, 52f));
                b.interactable = !clear;
            }
            long all = Math.Min(_acc.balance, l.owed);
            var allB = DeviceUI.Button(pay, "ALL  " + Bank.Format(Math.Max(0, all)), ButtonLook.Solid(Cyan, new Color(0.02f, 0.035f, 0.055f)), () => Pay(all), DeviceFonts.Heavy, 18);
            ((RectTransform)allB.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(bx + 3 * (bw + 10f), -54f), new Vector2(bw, 52f));
            allB.interactable = !clear && all > 0;
            string msg = !string.IsNullOrEmpty(_msg) ? _msg
                : clear ? "Your reconstruction account is paid in full."
                : "Payments here count as direct payments. Your bank balance stays yours otherwise: bounty and mission pay already comes off the debt.";
            var m = DeviceUI.Text(pay, msg, DeviceFonts.Body, 17, !string.IsNullOrEmpty(_msg) ? _msgColor : HUDTheme.TextDim, TextAnchor.UpperLeft, true);
            m.rectTransform.FillParent(22f, 120f, 22f, 10f);
        }

        void Tile(RectTransform parent, int col, int row, string label, long value, string sub)
        {
            float w = 340f, h = 118f;
            var t = HUDTheme.Img(label, parent, HUDTheme.Panel, new Color(0.03f, 0.05f, 0.075f, 1f)).rectTransform
                .Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(col * (w + 20f), -274f - row * (h + 12f)), new Vector2(w, h));
            HUDTheme.Img("Frame", t, HUDTheme.Frame, Cyan.WithAlpha(0.25f)).rectTransform.Fill();
            var l = DeviceUI.Text(t, DeviceUI.Track(label), DeviceFonts.Display, 12, Cyan, TextAnchor.UpperLeft);
            l.rectTransform.FillParent(20f, 14f, 10f, 0f);
            var v = DeviceUI.Text(t, Bank.Format(value), DeviceFonts.Heavy, 32, value > 0 ? Green : HUDTheme.TextMain, TextAnchor.UpperLeft);
            v.rectTransform.FillParent(20f, 38f, 10f, 0f);
            var s = DeviceUI.Text(t, sub, DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.UpperLeft);
            s.rectTransform.FillParent(20f, 82f, 10f, 0f);
        }

        static void Label(RectTransform parent, string text, float x, float y)
        {
            var t = DeviceUI.Text(parent, DeviceUI.Track(text), DeviceFonts.Display, 13, HUDTheme.TextDim, TextAnchor.UpperLeft);
            t.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(900f, 22f));
        }

        void Pay(long amount)
        {
            long due = Math.Min(amount, HscDebt.Owed(_acc));
            if (HscDebt.TryPay(_acc, amount, out var err))
            {
                DeviceSounds.Cash();
                _msg = "Paid " + Bank.Format(due) + " toward your debt. Thank you for your service.";
                _msgColor = Green;
            }
            else
            {
                DeviceSounds.Deny();
                _msg = err == "Insufficient funds." ? "Not enough in your " + Bank.BankName + " account for that." : err;
                _msgColor = Red;
            }
            Rebuild();
        }
    }
}
