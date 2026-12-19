using System;
using UnityEngine;
using UnityEngine.UI;

namespace Devices;

public class BankApp : DeviceApp
{
	private enum View
	{
		Overview,
		Transfer
	}

	private static readonly Color Mint = DeviceUI.Hex("#3df2b4");

	private static readonly Color Bg = DeviceUI.Hex("#040c0b");

	private static readonly Color PanelBg = DeviceUI.Hex("#081614");

	private static readonly Color Border = DeviceUI.Hex("#1b4238");

	private static readonly Color TextMain = DeviceUI.Hex("#d6f3ea");

	private static readonly Color TextDim = DeviceUI.Hex("#6d978b");

	private static readonly Color Red = DeviceUI.Hex("#ff5a6e");

	private View _view;

	private RectTransform _body;

	private RectTransform _who;

	private Text _transferMsg;

	private InputField _toUser;

	private InputField _amount;

	private InputField _memo;

	public override string Name => "Bank";

	public override AppGlyph Glyph => AppGlyph.Bank;

	public override Color AccentColor => Mint;

	public override int Order => 20;

	public override Color BackgroundColor => Bg;

	public override void OnOpen()
	{
		Image image = DeviceUI.Img(base.Root, DeviceUI.Hex("#030908"), null, "Header");
		image.rectTransform.TopStrip(0f, 92f);
		Text text = DeviceUI.Text(image.transform, "VAULTLINE", DeviceFonts.Heavy, 34, Mint);
		text.rectTransform.FillParent(48f, 0f, 0f, 14f);
		DeviceUI.AddGlow(text, Mint, 0.5f);
		DeviceUI.Text(image.transform, DeviceUI.Track("PRIVATE BANKING // CITY NETWORK"), DeviceFonts.Display, 10, TextDim, TextAnchor.LowerLeft).rectTransform.FillParent(50f, 0f, 0f, 14f);
		DeviceUI.Img(image.transform, Mint.Alpha(0.5f), DeviceUI.GradientH, "Line").rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1500f, 1f));
		_body = DeviceUI.Rect(base.Root, "Body").FillParent(0f, 92f);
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
		if (_view == View.Transfer && NetAccounts.LoggedIn)
		{
			_view = View.Overview;
			Rebuild();
			return true;
		}
		return false;
	}

	private void OnData()
	{
		if (_view == View.Overview)
		{
			Rebuild();
		}
	}

	private void Rebuild()
	{
		if (!(base.Root == null))
		{
			DeviceUI.Clear(_body);
			if (_who != null)
			{
				_who.gameObject.SetActive(value: false);
				UnityEngine.Object.Destroy(_who.gameObject);
				_who = null;
			}
			Transform transform = base.Root.Find("Header");
			NetAccount current = NetAccounts.Current;
			if (current == null)
			{
				_view = View.Overview;
			}
			if (current != null && transform != null)
			{
				DeviceUI.Text(_who = DeviceUI.Rect(transform, "Who").Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-40f, 0f), new Vector2(560f, 50f)), current.displayName + "  <color=#" + ColorUtility.ToHtmlStringRGB(TextDim) + ">HSC ID " + current.username + "</color>", DeviceFonts.BodyBold, 19, TextMain, TextAnchor.MiddleRight).rectTransform.FillParent();
			}
			if (current == null)
			{
				BuildSignIn();
			}
			else if (_view == View.Transfer)
			{
				BuildTransfer(current);
			}
			else
			{
				BuildOverview(current);
			}
		}
	}

	private void BuildSignIn()
	{
		Image image = DeviceUI.Panel(_body, PanelBg, Border, "No Account");
		image.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(620f, 220f));
		DeviceUI.Text(image.transform, "Connecting...", DeviceFonts.Display, 30, TextMain, TextAnchor.UpperLeft).rectTransform.FillParent(44f, 36f);
		DeviceUI.Text(image.transform, "Your account is your HSC ID (your Steam ID). It signs in by itself when you're in the city.", DeviceFonts.Body, 18, TextDim, TextAnchor.UpperLeft, wrap: true).rectTransform.FillParent(44f, 84f, 44f);
	}

	private void BuildOverview(NetAccount acc)
	{
		Image image = DeviceUI.Panel(_body, PanelBg, Border, "Balance");
		image.rectTransform.anchorMin = new Vector2(0f, 1f);
		image.rectTransform.anchorMax = new Vector2(0f, 1f);
		image.rectTransform.pivot = new Vector2(0f, 1f);
		image.rectTransform.anchoredPosition = new Vector2(48f, -28f);
		image.rectTransform.sizeDelta = new Vector2(620f, 262f);
		DeviceUI.Img(image.transform, Mint.Alpha(0.07f), DeviceUI.GradientV, "Glow").rectTransform.FillParent();
		Label(image.transform, "AVAILABLE BALANCE", 36f, 26f);
		Text text = DeviceUI.Text(image.transform, Bank.Format(acc.balance), DeviceFonts.Heavy, 58, Mint, TextAnchor.UpperLeft);
		text.rectTransform.FillParent(36f, 50f);
		DeviceUI.AddGlow(text, Mint, 0.6f);
		Label(image.transform, "ACCOUNT", 36f, 132f);
		Value(image.transform, acc.accountNumber, 36f, 152f);
		Label(image.transform, "HOLDER", 330f, 132f);
		Value(image.transform, acc.displayName, 330f, 152f);
		((RectTransform)DeviceUI.Button(image.transform, DeviceUI.Track("TRANSFER FUNDS"), ButtonLook.Solid(DeviceUI.Hex("#1f8f6c"), Color.white), delegate
		{
			_view = View.Transfer;
			Rebuild();
		}, DeviceFonts.Display, 13).transform).Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(36f, 20f), new Vector2(260f, 46f));
		Image image2 = DeviceUI.Panel(_body, PanelBg, Border, "Stats");
		image2.rectTransform.anchorMin = new Vector2(0f, 1f);
		image2.rectTransform.anchorMax = new Vector2(0f, 1f);
		image2.rectTransform.pivot = new Vector2(0f, 1f);
		image2.rectTransform.anchoredPosition = new Vector2(48f, -306f);
		image2.rectTransform.sizeDelta = new Vector2(620f, 104f);
		Label(image2.transform, "LIFETIME BOUNTY EARNINGS", 36f, 22f);
		Value(image2.transform, Bank.Format(acc.totalEarned), 36f, 44f, 26);
		Label(image2.transform, "BOUNTIES PAID", 270f, 22f);
		Value(image2.transform, acc.bountiesClaimed.ToString(), 270f, 44f, 26);
		Label(image2.transform, "HSC DEBT LEFT", 396f, 22f);
		Value(image2.transform, HscDebt.IsCleared(acc) ? "CLEARED" : Bank.Format(HscDebt.Owed(acc)), 396f, 44f, 26);
		BuildLoan(acc);
		Image image3 = DeviceUI.Panel(_body, PanelBg, Border, "Transactions");
		image3.rectTransform.FillParent(700f, 28f, 48f, 24f);
		Label(image3.transform, "TRANSACTIONS", 30f, 26f);
		((RectTransform)DeviceUI.Scroll(image3.transform, out var content, 0f, new RectOffset(0, 0, 0, 10), Mint.Alpha(0.6f)).transform).FillParent(20f, 62f, 12f, 16f);
		if (acc.transactions.Count == 0)
		{
			DeviceUI.Text(content, "No transactions yet.", DeviceFonts.Body, 19, TextDim).Layout(50f);
		}
		for (int num = acc.transactions.Count - 1; num >= 0; num--)
		{
			BankTransaction bankTransaction = acc.transactions[num];
			RectTransform rectTransform = DeviceUI.Rect(content, "Row");
			rectTransform.Layout(58f);
			if ((acc.transactions.Count - 1 - num) % 2 == 0)
			{
				DeviceUI.Img(rectTransform, DeviceUI.Hex("#0b1d1a"), null, "Stripe").rectTransform.FillParent();
			}
			DeviceUI.Text(rectTransform, new DateTime(bankTransaction.time).ToString("dd MMM  HH:mm"), DeviceFonts.Display, 11, TextDim).rectTransform.FillParent(14f);
			Text text2 = DeviceUI.Text(rectTransform, bankTransaction.memo, DeviceFonts.BodyBold, 18, TextMain);
			text2.rectTransform.FillParent(150f, 0f, 330f);
			text2.horizontalOverflow = HorizontalWrapMode.Wrap;
			DeviceUI.Text(rectTransform, Bank.FormatSigned(bankTransaction.amount), DeviceFonts.Display, 16, (bankTransaction.amount >= 0) ? Mint : Red, TextAnchor.MiddleRight).rectTransform.FillParent(0f, 0f, 170f);
			DeviceUI.Text(rectTransform, Bank.Format(bankTransaction.balance), DeviceFonts.Body, 17, TextDim, TextAnchor.MiddleRight).rectTransform.FillParent(0f, 0f, 16f);
		}
	}

	private void BuildLoan(NetAccount acc)
	{
		LoanRecord loan = Loans.Of(acc);
		string reason;
		bool flag = Loans.CanBorrow(acc, out reason);
		Image image = DeviceUI.Panel(_body, flag ? DeviceUI.Hex("#0b201b") : PanelBg, flag ? Mint.Alpha(0.8f) : Border, "Loan");
		image.rectTransform.anchorMin = new Vector2(0f, 1f);
		image.rectTransform.anchorMax = new Vector2(0f, 1f);
		image.rectTransform.pivot = new Vector2(0f, 1f);
		image.rectTransform.anchoredPosition = new Vector2(48f, -426f);
		image.rectTransform.sizeDelta = new Vector2(620f, 292f);
		Transform transform = image.transform;
		Label(transform, "VaultLine LOAN", 36f, 22f);
		int num = Mathf.RoundToInt(15.000001f);
		int num2 = Mathf.RoundToInt(25f);
		if (loan.Active)
		{
			DeviceUI.Text(transform, "OWED  " + Bank.Format(loan.owed), DeviceFonts.Heavy, 36, Red, TextAnchor.UpperLeft).rectTransform.FillParent(36f, 44f);
			DeviceUI.Text(transform, "of " + Bank.Format(loan.Total) + "  ·  borrowed " + Bank.Format(loan.principal) + " + " + num + "% fee  ·  repaid " + Bank.Format(loan.repaid), DeviceFonts.Body, 17, TextDim, TextAnchor.UpperLeft).rectTransform.FillParent(36f, 92f, 20f);
			Image image2 = DeviceUI.Img(transform, DeviceUI.Hex("#13302a"), null, "Bar");
			image2.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -126f), new Vector2(548f, 14f));
			Image image3 = DeviceUI.Img(image2.transform, Mint, null, "Fill");
			image3.rectTransform.anchorMin = Vector2.zero;
			image3.rectTransform.anchorMax = new Vector2((loan.Total > 0) ? Mathf.Clamp01((float)loan.repaid / (float)loan.Total) : 0f, 1f);
			RectTransform rectTransform = image3.rectTransform;
			Vector2 offsetMin = (image3.rectTransform.offsetMax = Vector2.zero);
			rectTransform.offsetMin = offsetMin;
			DeviceUI.Text(transform, num2 + "% of every bounty and mission payout goes to it automatically until it's paid.", DeviceFonts.Body, 17, TextMain, TextAnchor.UpperLeft, wrap: true).rectTransform.FillParent(36f, 152f, 36f);
			long all = Math.Min(loan.owed, acc.balance);
			LoanButton(transform, 0, "REPAY " + Bank.Format(Math.Min(1000L, loan.owed)), main: false, delegate
			{
				Repay(Math.Min(1000L, loan.owed));
			}, acc.balance > 0);
			LoanButton(transform, 1, "REPAY " + Bank.Format(Math.Min(10000L, loan.owed)), main: false, delegate
			{
				Repay(Math.Min(10000L, loan.owed));
			}, acc.balance > 0);
			LoanButton(transform, 2, "REPAY ALL " + Bank.Format(all), main: true, delegate
			{
				Repay(all);
			}, all > 0);
			return;
		}
		long amount = Loans.MaxLoan();
		if (flag)
		{
			DeviceUI.Text(transform, "Running on empty?", DeviceFonts.Heavy, 32, Mint, TextAnchor.UpperLeft).rectTransform.FillParent(36f, 44f);
			DeviceUI.Text(transform, "VaultLine can front you up to " + Bank.Format(amount) + " at your level. Flat " + num + "% fee. " + num2 + "% of each bounty and mission payout pays it back automatically, or repay here any time.", DeviceFonts.Body, 18, TextMain, TextAnchor.UpperLeft, wrap: true).rectTransform.FillParent(36f, 88f, 36f);
			long[] array = Loans.Offers();
			for (int num3 = 0; num3 < array.Length; num3++)
			{
				long v = array[num3];
				LoanButton(transform, num3, "BORROW " + Bank.Format(v), num3 == array.Length - 1, delegate
				{
					Borrow(v);
				}, on: true);
			}
			DeviceUI.Text(transform, "You pay back the amount + " + num + "%  (" + Bank.Format(array[0] + Loans.FeeFor(array[0])) + " / " + Bank.Format(array[1] + Loans.FeeFor(array[1])) + " / " + Bank.Format(array[2] + Loans.FeeFor(array[2])) + ")", DeviceFonts.Body, 16, TextDim, TextAnchor.UpperLeft).rectTransform.FillParent(36f, 168f, 20f);
		}
		else
		{
			DeviceUI.Text(transform, "No loan", DeviceFonts.Heavy, 30, TextMain, TextAnchor.UpperLeft).rectTransform.FillParent(36f, 44f);
			DeviceUI.Text(transform, "Loans open up if your balance drops under " + Bank.Format(1000L) + ". At your level VaultLine would lend up to " + Bank.Format(amount) + " (" + num + "% fee, " + num2 + "% of each bounty and mission payout repays it)." + ((loan.loansTaken > 0) ? ("\nLoans taken so far: " + loan.loansTaken + ", all paid off.") : ""), DeviceFonts.Body, 18, TextDim, TextAnchor.UpperLeft, wrap: true).rectTransform.FillParent(36f, 88f, 36f);
		}
	}

	private void LoanButton(Transform parent, int i, string label, bool main, Action act, bool on)
	{
		Button button = DeviceUI.Button(parent, label, main ? ButtonLook.Solid(DeviceUI.Hex("#1f8f6c"), Color.white) : ButtonLook.Outline(Mint, PanelBg), delegate
		{
			act();
		}, DeviceFonts.BodyBold, 17);
		((RectTransform)button.transform).Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(36f + (float)i * 186f, 22f), new Vector2(176f, 48f));
		button.interactable = on;
	}

	private void Borrow(long amount)
	{
		if (Loans.TryTake(NetAccounts.Current, amount, out var error))
		{
			DeviceSounds.Cash();
			base.Device.Toast("Loan approved: " + Bank.Format(amount) + " deposited. Pay back " + Bank.Format(Loans.Of(NetAccounts.Current).owed) + ".", Mint);
		}
		else
		{
			DeviceSounds.Deny();
			base.Device.Toast(error, Red);
		}
		Rebuild();
	}

	private void Repay(long amount)
	{
		if (Loans.TryRepay(NetAccounts.Current, amount, out var error))
		{
			DeviceSounds.Cash();
			LoanRecord loanRecord = Loans.Of(NetAccounts.Current);
			base.Device.Toast(loanRecord.Active ? ("Repaid " + Bank.Format(amount) + ". " + Bank.Format(loanRecord.owed) + " left.") : "Loan paid off. Thank you for banking with VaultLine.", Mint);
		}
		else
		{
			DeviceSounds.Deny();
			base.Device.Toast(error, Red);
		}
		Rebuild();
	}

	private void BuildTransfer(NetAccount acc)
	{
		Image image = DeviceUI.Panel(_body, PanelBg, Border, "Transfer");
		image.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(640f, 600f));
		DeviceUI.Text(image.transform, "Transfer funds", DeviceFonts.Display, 28, TextMain, TextAnchor.UpperLeft).rectTransform.FillParent(44f, 34f);
		DeviceUI.Text(image.transform, "Available " + Bank.Format(acc.balance), DeviceFonts.BodyBold, 19, Mint, TextAnchor.UpperLeft).rectTransform.FillParent(44f, 80f);
		InputLook look = new InputLook
		{
			bg = DeviceUI.Hex("#050f0d"),
			bgFocus = DeviceUI.Hex("#0a1d19"),
			border = Border,
			text = TextMain,
			placeholder = DeviceUI.Hex("#3f6359"),
			caret = Mint
		};
		_toUser = TransferField(image.transform, "TO HSC ID", "their HSC ID", look, 130f);
		_amount = TransferField(image.transform, "AMOUNT ($)", "0", look, 220f);
		_amount.contentType = InputField.ContentType.IntegerNumber;
		_memo = TransferField(image.transform, "MEMO (OPTIONAL)", "What's it for?", look, 310f);
		_transferMsg = DeviceUI.Text(image.transform, "", DeviceFonts.BodyBold, 18, Red, TextAnchor.UpperLeft, wrap: true);
		_transferMsg.rectTransform.FillParent(44f, 400f, 44f);
		((RectTransform)DeviceUI.Button(image.transform, DeviceUI.Track("SEND"), ButtonLook.Solid(DeviceUI.Hex("#1f8f6c"), Color.white), Send, DeviceFonts.Display, 14).transform).Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(44f, 40f), new Vector2(250f, 52f));
		((RectTransform)DeviceUI.Button(image.transform, DeviceUI.Track("BACK"), ButtonLook.Outline(TextDim, PanelBg), delegate
		{
			_view = View.Overview;
			Rebuild();
		}, DeviceFonts.Display, 12).transform).Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-44f, 40f), new Vector2(160f, 52f));
		DeviceUI.Focus(_toUser);
	}

	private InputField TransferField(Transform parent, string label, string placeholder, InputLook look, float y)
	{
		Label(parent, label, 44f, y);
		InputField inputField = DeviceUI.Input(parent, placeholder, look, password: false, 21, 40);
		((RectTransform)inputField.transform).TopStrip(y + 24f, 50f, 44f, 44f);
		return inputField;
	}

	private void Send()
	{
		long.TryParse(_amount.text, out var result);
		if (Bank.TryTransfer(NetAccounts.Current, _toUser.text, result, _memo.text, out var error))
		{
			DeviceSounds.Cash();
			base.Device.Toast("Sent " + Bank.Format(result) + " to HSC ID " + _toUser.text.Trim(), Mint);
			_view = View.Overview;
			Rebuild();
		}
		else
		{
			DeviceSounds.Deny();
			_transferMsg.text = error;
		}
	}

	private static void Label(Transform parent, string text, float x, float y)
	{
		DeviceUI.Text(parent, DeviceUI.Track(text), DeviceFonts.Display, 10, TextDim, TextAnchor.UpperLeft).rectTransform.FillParent(x, y);
	}

	private static void Value(Transform parent, string text, float x, float y, int size = 21)
	{
		DeviceUI.Text(parent, text, DeviceFonts.BodyBold, size, TextMain, TextAnchor.UpperLeft).rectTransform.FillParent(x, y);
	}
}
