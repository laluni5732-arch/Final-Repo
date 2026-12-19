using System;
using UnityEngine;
using UnityEngine.UI;

namespace Devices
{
    /// <summary>
    /// VaultLine bank: balance, transaction history and transfers between accounts. No login: the account is the
    /// player's HSC ID (their Steam ID), signed in automatically, the same one the HSC app uses.
    /// </summary>
    public class BankApp : DeviceApp
    {
        public override string Name => "Bank";
        public override AppGlyph Glyph => AppGlyph.Bank;
        public override Color AccentColor => Mint;
        public override int Order => 20;
        public override Color BackgroundColor => Bg;

        static readonly Color Mint = DeviceUI.Hex("#3df2b4"), Bg = DeviceUI.Hex("#040c0b"), PanelBg = DeviceUI.Hex("#081614"), Border = DeviceUI.Hex("#1b4238");
        static readonly Color TextMain = DeviceUI.Hex("#d6f3ea"), TextDim = DeviceUI.Hex("#6d978b"), Red = DeviceUI.Hex("#ff5a6e");

        enum View { Overview, Transfer }

        View _view;
        RectTransform _body, _who;
        Text _transferMsg;
        InputField _toUser, _amount, _memo;

        public override void OnOpen()
        {
            // Header
            var header = DeviceUI.Img(Root, DeviceUI.Hex("#030908"), null, "Header");
            header.rectTransform.TopStrip(0f, 92f);
            var logo = DeviceUI.Text(header.transform, "VAULTLINE", DeviceFonts.Heavy, 34, Mint, TextAnchor.MiddleLeft);
            logo.rectTransform.FillParent(48f, 0f, 0f, 14f);
            DeviceUI.AddGlow(logo, Mint, 0.5f);
            var tag = DeviceUI.Text(header.transform, DeviceUI.Track("PRIVATE BANKING // CITY NETWORK"), DeviceFonts.Display, 10, TextDim, TextAnchor.LowerLeft);
            tag.rectTransform.FillParent(50f, 0f, 0f, 14f);
            var line = DeviceUI.Img(header.transform, Mint.Alpha(0.5f), DeviceUI.GradientH, "Line");
            line.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1500f, 1f));

            _body = DeviceUI.Rect(Root, "Body").FillParent(0f, 92f, 0f, 0f);
            NetAccounts.EnsureSignedIn();
            NetAccounts.SessionChanged += Rebuild;
            NetAccounts.DataChanged += OnData;
            Rebuild();
        }

        public override void OnClose()
        {
            NetAccounts.SessionChanged -= Rebuild;
            NetAccounts.DataChanged -= OnData;
        }

        public override bool OnBack()
        {
            if (_view == View.Transfer && NetAccounts.LoggedIn) { _view = View.Overview; Rebuild(); return true; }
            return false;
        }

        void OnData()
        {
            if (_view == View.Overview) Rebuild();
        }

        void Rebuild()
        {
            if (Root == null) return;
            DeviceUI.Clear(_body);
            // Header right side: who is signed in
            if (_who != null)
            {
                _who.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(_who.gameObject);
                _who = null;
            }
            var header = Root.Find("Header");
            var acc = NetAccounts.Current;
            if (acc == null) _view = View.Overview;
            if (acc != null && header != null)
            {
                var who = _who = DeviceUI.Rect(header, "Who").Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-40f, 0f), new Vector2(560f, 50f));
                var t = DeviceUI.Text(who, $"{acc.displayName}  <color=#{ColorUtility.ToHtmlStringRGB(TextDim)}>HSC ID {acc.username}</color>", DeviceFonts.BodyBold, 19, TextMain, TextAnchor.MiddleRight);
                t.rectTransform.FillParent();
            }

            if (acc == null) BuildSignIn();
            else if (_view == View.Transfer) BuildTransfer(acc);
            else BuildOverview(acc);
        }

        // ------------------------------------------------------------------ not signed in (outside a game)

        void BuildSignIn()
        {
            var card = DeviceUI.Panel(_body, PanelBg, Border, "No Account");
            card.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(620f, 220f));
            var title = DeviceUI.Text(card.transform, "Connecting...", DeviceFonts.Display, 30, TextMain, TextAnchor.UpperLeft);
            title.rectTransform.FillParent(44f, 36f, 0f, 0f);
            var sub = DeviceUI.Text(card.transform, "Your account is your HSC ID (your Steam ID). It signs in by itself when you're in the city.", DeviceFonts.Body, 18, TextDim, TextAnchor.UpperLeft, true);
            sub.rectTransform.FillParent(44f, 84f, 44f, 0f);
        }

        // ------------------------------------------------------------------ overview

        void BuildOverview(NetAccount acc)
        {
            // Balance card (left)
            var card = DeviceUI.Panel(_body, PanelBg, Border, "Balance");
            card.rectTransform.anchorMin = new Vector2(0f, 1f);
            card.rectTransform.anchorMax = new Vector2(0f, 1f);
            card.rectTransform.pivot = new Vector2(0f, 1f);
            card.rectTransform.anchoredPosition = new Vector2(48f, -28f);
            card.rectTransform.sizeDelta = new Vector2(620f, 262f);
            var glow = DeviceUI.Img(card.transform, Mint.Alpha(0.07f), DeviceUI.GradientV, "Glow");
            glow.rectTransform.FillParent();
            Label(card.transform, "AVAILABLE BALANCE", 36f, 26f);
            var bal = DeviceUI.Text(card.transform, Bank.Format(acc.balance), DeviceFonts.Heavy, 58, Mint, TextAnchor.UpperLeft);
            bal.rectTransform.FillParent(36f, 50f, 0f, 0f);
            DeviceUI.AddGlow(bal, Mint, 0.6f);
            Label(card.transform, "ACCOUNT", 36f, 132f);
            Value(card.transform, acc.accountNumber, 36f, 152f);
            Label(card.transform, "HOLDER", 330f, 132f);
            Value(card.transform, acc.displayName, 330f, 152f);
            var tr = DeviceUI.Button(card.transform, DeviceUI.Track("TRANSFER FUNDS"), ButtonLook.Solid(DeviceUI.Hex("#1f8f6c"), Color.white),
                () => { _view = View.Transfer; Rebuild(); }, DeviceFonts.Display, 13);
            ((RectTransform)tr.transform).Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(36f, 20f), new Vector2(260f, 46f));

            // Stats (left, under the card)
            var stats = DeviceUI.Panel(_body, PanelBg, Border, "Stats");
            stats.rectTransform.anchorMin = new Vector2(0f, 1f);
            stats.rectTransform.anchorMax = new Vector2(0f, 1f);
            stats.rectTransform.pivot = new Vector2(0f, 1f);
            stats.rectTransform.anchoredPosition = new Vector2(48f, -306f);
            stats.rectTransform.sizeDelta = new Vector2(620f, 104f);
            Label(stats.transform, "LIFETIME BOUNTY EARNINGS", 36f, 22f);
            Value(stats.transform, Bank.Format(acc.totalEarned), 36f, 44f, 26);
            Label(stats.transform, "BOUNTIES PAID", 270f, 22f);
            Value(stats.transform, acc.bountiesClaimed.ToString(), 270f, 44f, 26);
            Label(stats.transform, "HSC DEBT LEFT", 396f, 22f);
            Value(stats.transform, HscDebt.IsCleared(acc) ? "CLEARED" : Bank.Format(HscDebt.Owed(acc)), 396f, 44f, 26);

            BuildLoan(acc);

            // Transactions (right)
            var listPanel = DeviceUI.Panel(_body, PanelBg, Border, "Transactions");
            listPanel.rectTransform.FillParent(700f, 28f, 48f, 24f);
            Label(listPanel.transform, "TRANSACTIONS", 30f, 26f);
            var sr = DeviceUI.Scroll(listPanel.transform, out var content, 0f, new RectOffset(0, 0, 0, 10), Mint.Alpha(0.6f));
            ((RectTransform)sr.transform).FillParent(20f, 62f, 12f, 16f);
            if (acc.transactions.Count == 0)
            {
                var none = DeviceUI.Text(content, "No transactions yet.", DeviceFonts.Body, 19, TextDim, TextAnchor.MiddleLeft);
                none.Layout(50f);
            }
            for (int i = acc.transactions.Count - 1; i >= 0; i--)
            {
                var tx = acc.transactions[i];
                var row = DeviceUI.Rect(content, "Row");
                row.Layout(58f);
                if ((acc.transactions.Count - 1 - i) % 2 == 0) DeviceUI.Img(row, DeviceUI.Hex("#0b1d1a"), null, "Stripe").rectTransform.FillParent();
                var date = DeviceUI.Text(row, new DateTime(tx.time).ToString("dd MMM  HH:mm"), DeviceFonts.Display, 11, TextDim, TextAnchor.MiddleLeft);
                date.rectTransform.FillParent(14f, 0f, 0f, 0f);
                var memo = DeviceUI.Text(row, tx.memo, DeviceFonts.BodyBold, 18, TextMain, TextAnchor.MiddleLeft);
                memo.rectTransform.FillParent(150f, 0f, 330f, 0f);
                memo.horizontalOverflow = HorizontalWrapMode.Wrap;
                var amt = DeviceUI.Text(row, Bank.FormatSigned(tx.amount), DeviceFonts.Display, 16, tx.amount >= 0 ? Mint : Red, TextAnchor.MiddleRight);
                amt.rectTransform.FillParent(0f, 0f, 170f, 0f);
                var after = DeviceUI.Text(row, Bank.Format(tx.balance), DeviceFonts.Body, 17, TextDim, TextAnchor.MiddleRight);
                after.rectTransform.FillParent(0f, 0f, 16f, 0f);
            }
        }

        // ------------------------------------------------------------------ loan

        /// <summary>The VaultLine loan card (left, under the stats): the open loan and repay buttons, or an offer when running low.</summary>
        void BuildLoan(NetAccount acc)
        {
            var loan = Loans.Of(acc);
            bool can = Loans.CanBorrow(acc, out _);
            var card = DeviceUI.Panel(_body, can ? DeviceUI.Hex("#0b201b") : PanelBg, can ? Mint.Alpha(0.8f) : Border, "Loan");
            card.rectTransform.anchorMin = new Vector2(0f, 1f);
            card.rectTransform.anchorMax = new Vector2(0f, 1f);
            card.rectTransform.pivot = new Vector2(0f, 1f);
            card.rectTransform.anchoredPosition = new Vector2(48f, -426f);
            card.rectTransform.sizeDelta = new Vector2(620f, 292f);
            var t = card.transform;
            Label(t, Bank.BankName + " LOAN", 36f, 22f);
            int pctFee = Mathf.RoundToInt(Loans.FeeRate * 100f), pctAuto = Mathf.RoundToInt(Loans.AutoShare * 100f);

            if (loan.Active)
            {
                var owed = DeviceUI.Text(t, "OWED  " + Bank.Format(loan.owed), DeviceFonts.Heavy, 36, Red, TextAnchor.UpperLeft);
                owed.rectTransform.FillParent(36f, 44f, 0f, 0f);
                var sub = DeviceUI.Text(t, "of " + Bank.Format(loan.Total) + "  ·  borrowed " + Bank.Format(loan.principal) + " + " + pctFee + "% fee  ·  repaid " + Bank.Format(loan.repaid),
                    DeviceFonts.Body, 17, TextDim, TextAnchor.UpperLeft);
                sub.rectTransform.FillParent(36f, 92f, 20f, 0f);
                var bar = DeviceUI.Img(t, DeviceUI.Hex("#13302a"), null, "Bar");
                bar.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -126f), new Vector2(548f, 14f));
                var fill = DeviceUI.Img(bar.transform, Mint, null, "Fill");
                fill.rectTransform.anchorMin = Vector2.zero;
                fill.rectTransform.anchorMax = new Vector2(loan.Total > 0 ? Mathf.Clamp01((float)loan.repaid / loan.Total) : 0f, 1f);
                fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
                var auto = DeviceUI.Text(t, pctAuto + "% of every bounty and mission payout goes to it automatically until it's paid.",
                    DeviceFonts.Body, 17, TextMain, TextAnchor.UpperLeft, true);
                auto.rectTransform.FillParent(36f, 152f, 36f, 0f);
                long all = Math.Min(loan.owed, acc.balance);
                LoanButton(t, 0, "REPAY " + Bank.Format(Math.Min(1000, loan.owed)), false, () => Repay(Math.Min(1000, loan.owed)), acc.balance > 0);
                LoanButton(t, 1, "REPAY " + Bank.Format(Math.Min(10000, loan.owed)), false, () => Repay(Math.Min(10000, loan.owed)), acc.balance > 0);
                LoanButton(t, 2, "REPAY ALL " + Bank.Format(all), true, () => Repay(all), all > 0);
                return;
            }

            long max = Loans.MaxLoan();
            if (can)
            {
                var head = DeviceUI.Text(t, "Running on empty?", DeviceFonts.Heavy, 32, Mint, TextAnchor.UpperLeft);
                head.rectTransform.FillParent(36f, 44f, 0f, 0f);
                var body = DeviceUI.Text(t, Bank.BankName + " can front you up to " + Bank.Format(max) + " at your level. Flat " + pctFee + "% fee. " + pctAuto +
                                            "% of each bounty and mission payout pays it back automatically, or repay here any time.",
                    DeviceFonts.Body, 18, TextMain, TextAnchor.UpperLeft, true);
                body.rectTransform.FillParent(36f, 88f, 36f, 0f);
                var offers = Loans.Offers();
                for (int i = 0; i < offers.Length; i++)
                {
                    long v = offers[i];
                    LoanButton(t, i, "BORROW " + Bank.Format(v), i == offers.Length - 1, () => Borrow(v), true);
                }
                var fine = DeviceUI.Text(t, "You pay back the amount + " + pctFee + "%  (" + Bank.Format(offers[0] + Loans.FeeFor(offers[0])) + " / " +
                                            Bank.Format(offers[1] + Loans.FeeFor(offers[1])) + " / " + Bank.Format(offers[2] + Loans.FeeFor(offers[2])) + ")",
                    DeviceFonts.Body, 16, TextDim, TextAnchor.UpperLeft);
                fine.rectTransform.FillParent(36f, 168f, 20f, 0f);
                return;
            }

            var none = DeviceUI.Text(t, "No loan", DeviceFonts.Heavy, 30, TextMain, TextAnchor.UpperLeft);
            none.rectTransform.FillParent(36f, 44f, 0f, 0f);
            var why = DeviceUI.Text(t, "Loans open up if your balance drops under " + Bank.Format(Loans.EligibleBelow) + ". At your level " + Bank.BankName +
                                       " would lend up to " + Bank.Format(max) + " (" + pctFee + "% fee, " + pctAuto + "% of each bounty and mission payout repays it)." +
                                       (loan.loansTaken > 0 ? "\nLoans taken so far: " + loan.loansTaken + ", all paid off." : ""),
                DeviceFonts.Body, 18, TextDim, TextAnchor.UpperLeft, true);
            why.rectTransform.FillParent(36f, 88f, 36f, 0f);
        }

        void LoanButton(Transform parent, int i, string label, bool main, Action act, bool on)
        {
            var b = DeviceUI.Button(parent, label, main ? ButtonLook.Solid(DeviceUI.Hex("#1f8f6c"), Color.white) : ButtonLook.Outline(Mint, PanelBg), () => act(), DeviceFonts.BodyBold, 17);
            ((RectTransform)b.transform).Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(36f + i * 186f, 22f), new Vector2(176f, 48f));
            b.interactable = on;
        }

        void Borrow(long amount)
        {
            if (Loans.TryTake(NetAccounts.Current, amount, out var err))
            {
                DeviceSounds.Cash();
                Device.Toast("Loan approved: " + Bank.Format(amount) + " deposited. Pay back " + Bank.Format(Loans.Of(NetAccounts.Current).owed) + ".", Mint);
            }
            else { DeviceSounds.Deny(); Device.Toast(err, Red); }
            Rebuild();
        }

        void Repay(long amount)
        {
            if (Loans.TryRepay(NetAccounts.Current, amount, out var err))
            {
                DeviceSounds.Cash();
                var l = Loans.Of(NetAccounts.Current);
                Device.Toast(l.Active ? "Repaid " + Bank.Format(amount) + ". " + Bank.Format(l.owed) + " left." : "Loan paid off. Thank you for banking with " + Bank.BankName + ".", Mint);
            }
            else { DeviceSounds.Deny(); Device.Toast(err, Red); }
            Rebuild();
        }

        // ------------------------------------------------------------------ transfer

        void BuildTransfer(NetAccount acc)
        {
            var card = DeviceUI.Panel(_body, PanelBg, Border, "Transfer");
            card.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(640f, 600f));
            var title = DeviceUI.Text(card.transform, "Transfer funds", DeviceFonts.Display, 28, TextMain, TextAnchor.UpperLeft);
            title.rectTransform.FillParent(44f, 34f, 0f, 0f);
            var sub = DeviceUI.Text(card.transform, "Available " + Bank.Format(acc.balance), DeviceFonts.BodyBold, 19, Mint, TextAnchor.UpperLeft);
            sub.rectTransform.FillParent(44f, 80f, 0f, 0f);

            var look = new InputLook { bg = DeviceUI.Hex("#050f0d"), bgFocus = DeviceUI.Hex("#0a1d19"), border = Border, text = TextMain, placeholder = DeviceUI.Hex("#3f6359"), caret = Mint };
            _toUser = TransferField(card.transform, "TO HSC ID", "their HSC ID", look, 130f);
            _amount = TransferField(card.transform, "AMOUNT ($)", "0", look, 220f);
            _amount.contentType = InputField.ContentType.IntegerNumber;
            _memo = TransferField(card.transform, "MEMO (OPTIONAL)", "What's it for?", look, 310f);

            _transferMsg = DeviceUI.Text(card.transform, "", DeviceFonts.BodyBold, 18, Red, TextAnchor.UpperLeft, true);
            _transferMsg.rectTransform.FillParent(44f, 400f, 44f, 0f);

            var send = DeviceUI.Button(card.transform, DeviceUI.Track("SEND"), ButtonLook.Solid(DeviceUI.Hex("#1f8f6c"), Color.white), Send, DeviceFonts.Display, 14);
            ((RectTransform)send.transform).Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(44f, 40f), new Vector2(250f, 52f));
            var back = DeviceUI.Button(card.transform, DeviceUI.Track("BACK"), ButtonLook.Outline(TextDim, PanelBg), () => { _view = View.Overview; Rebuild(); }, DeviceFonts.Display, 12);
            ((RectTransform)back.transform).Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-44f, 40f), new Vector2(160f, 52f));
            DeviceUI.Focus(_toUser);
        }

        InputField TransferField(Transform parent, string label, string placeholder, InputLook look, float y)
        {
            Label(parent, label, 44f, y);
            var f = DeviceUI.Input(parent, placeholder, look, false, 21, 40);
            ((RectTransform)f.transform).TopStrip(y + 24f, 50f, 44f, 44f);
            return f;
        }

        void Send()
        {
            long.TryParse(_amount.text, out long amount);
            if (Bank.TryTransfer(NetAccounts.Current, _toUser.text, amount, _memo.text, out var err))
            {
                DeviceSounds.Cash();
                Device.Toast("Sent " + Bank.Format(amount) + " to HSC ID " + _toUser.text.Trim(), Mint);
                _view = View.Overview;
                Rebuild();
            }
            else
            {
                DeviceSounds.Deny();
                _transferMsg.text = err;
            }
        }

        // ------------------------------------------------------------------ helpers

        static void Label(Transform parent, string text, float x, float y)
        {
            var t = DeviceUI.Text(parent, DeviceUI.Track(text), DeviceFonts.Display, 10, TextDim, TextAnchor.UpperLeft);
            t.rectTransform.FillParent(x, y, 0f, 0f);
        }

        static void Value(Transform parent, string text, float x, float y, int size = 21)
        {
            var t = DeviceUI.Text(parent, text, DeviceFonts.BodyBold, size, TextMain, TextAnchor.UpperLeft);
            t.rectTransform.FillParent(x, y, 0f, 0f);
        }
    }
}
