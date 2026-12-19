using System;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Districts;

public class HscDebtWindow : OverlayWindow
{
	private static readonly Color Cyan = HscDebt.Cyan;

	private static readonly Color Red = new Color(1f, 0.36f, 0.42f);

	private static readonly Color Green = new Color(0.33f, 0.92f, 0.6f);

	private static readonly long[] PayAmounts = new long[3] { 1000L, 10000L, 100000L };

	private const float PW = 1440f;

	private const float PH = 860f;

	private const float Pad = 34f;

	private NetAccount _acc;

	private RectTransform _panel;

	private RectTransform _body;

	private string _msg;

	private Color _msgColor;

	protected override bool InteractCloses => true;

	public static void Show()
	{
		if (NetAccounts.EnsureSignedIn() != null)
		{
			OverlayWindow.Open<HscDebtWindow>();
		}
	}

	protected override void Build(RectTransform screen)
	{
		_acc = NetAccounts.EnsureSignedIn();
		DeviceUI.Img(screen, new Color(0.005f, 0.01f, 0.02f, 0.88f), null, "Dim", raycast: true).rectTransform.FillParent();
		_panel = HUDTheme.Img("HSC Debt", screen, HUDTheme.Panel, new Color(0.02f, 0.035f, 0.055f, 1f), raycast: true).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1440f, 860f));
		HUDTheme.Img("Frame", _panel, HUDTheme.Frame, Cyan.WithAlpha(0.55f)).rectTransform.Fill();
		HUDTheme.Img("Accent", _panel, null, Cyan).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -1f), new Vector2(220f, 3f));
		DeviceUI.Text(_panel, DeviceUI.Track("HUMAN SYSTEMS CHECK  //  RECONSTRUCTION ACCOUNT HSC-MED-0001"), DeviceFonts.Display, 12, Cyan, TextAnchor.UpperLeft).rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -22f), new Vector2(900f, 20f));
		Text text = DeviceUI.Text(_panel, "YOUR HSC DEBT", DeviceFonts.Heavy, 40, HUDTheme.TextMain, TextAnchor.UpperLeft);
		text.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -44f), new Vector2(700f, 52f));
		DeviceUI.AddGlow(text, Cyan, 0.5f);
		if (_acc != null)
		{
			DeviceUI.Text(_panel, _acc.displayName + "\n<color=#" + HUDTheme.Hex(HUDTheme.TextDim) + ">HSC ID " + _acc.username + "</color>", DeviceFonts.BodyBold, 19, HUDTheme.TextMain, TextAnchor.UpperRight).rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-34f, -26f), new Vector2(600f, 56f));
		}
		_body = DeviceUI.Rect(_panel, "Body").FillParent(0f, 110f);
		string text2 = HUDTheme.Hex(Cyan);
		DeviceUI.Text(_panel, "Every bounty and every mission or HSC gig you complete pays the same amount off this debt.  ·  <color=#" + text2 + ">" + Keybinds.Name(GameAction.Interact) + "</color> / <color=#" + text2 + ">ESC</color>  close", DeviceFonts.Body, 16, HUDTheme.TextDim).rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(34f, 12f), new Vector2(1372f, 28f));
		Rebuild();
	}

	private void Rebuild()
	{
		if (_body == null)
		{
			return;
		}
		for (int num = _body.childCount - 1; num >= 0; num--)
		{
			UnityEngine.Object.Destroy(_body.GetChild(num).gameObject);
		}
		if (_acc == null)
		{
			return;
		}
		DebtLedger debtLedger = HscDebt.Ledger(_acc);
		float num2 = 700f;
		RectTransform parent = DeviceUI.Rect(_body, "Left").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, 0f), new Vector2(num2, 640f));
		Label(parent, "DEBT LEFT", 0f, 0f);
		bool isCleared = debtLedger.IsCleared;
		Text text = DeviceUI.Text(parent, isCleared ? "CLEARED" : Bank.Format(debtLedger.owed), DeviceFonts.Heavy, 66, isCleared ? Green : Red, TextAnchor.UpperLeft);
		text.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -20f), new Vector2(num2, 80f));
		DeviceUI.AddGlow(text, isCleared ? Green : Red, 0.6f);
		RectTransform parent2 = DeviceUI.Img(parent, new Color(0.06f, 0.1f, 0.14f, 1f), null, "Bar").rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -112f), new Vector2(num2, 30f));
		HUDTheme.Img("Frame", parent2, HUDTheme.Frame, Cyan.WithAlpha(0.5f)).rectTransform.Fill();
		float progress = debtLedger.Progress;
		RectTransform rectTransform = DeviceUI.Img(parent2, Cyan, null, "Fill").rectTransform;
		rectTransform.anchorMin = Vector2.zero;
		rectTransform.anchorMax = new Vector2((progress > 0f) ? Mathf.Max(progress, 16f / num2) : 0f, 1f);
		rectTransform.offsetMin = new Vector2(2f, 2f);
		rectTransform.offsetMax = new Vector2(-2f, -2f);
		DeviceUI.Text(parent, "PAID OFF  " + Bank.Format(debtLedger.PaidTotal) + "   ·   " + HscDebt.Percent(progress), DeviceFonts.Heavy, 26, Cyan, TextAnchor.UpperLeft).rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -152f), new Vector2(num2, 34f));
		DeviceUI.Text(parent, "of " + Bank.Format(debtLedger.TotalOwedEver) + " owed in all:  the " + Bank.Format(debtLedger.original) + " reconstruction bill" + ((debtLedger.addedCasinoTab > 0) ? (" + " + Bank.Format(debtLedger.addedCasinoTab) + " on your casino tab") : ""), DeviceFonts.Body, 18, HUDTheme.TextDim, TextAnchor.UpperLeft, wrap: true).rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -188f), new Vector2(num2, 50f));
		Label(parent, "HOW YOU'VE PAID IT", 0f, 246f);
		Tile(parent, 0, 0, "BOUNTIES", debtLedger.paidBounties, debtLedger.bountiesCounted + ((debtLedger.bountiesCounted == 1) ? " bounty" : " bounties") + " turned in");
		Tile(parent, 1, 0, "MISSIONS & GIGS", debtLedger.paidMissions, debtLedger.missionsCounted + ((debtLedger.missionsCounted == 1) ? " job" : " jobs") + " done");
		Tile(parent, 0, 1, "CASINO", debtLedger.paidCasino, "chips cashed out to HSC");
		Tile(parent, 1, 1, "DIRECT PAYMENTS", debtLedger.paidDirect, "paid here at the desk");
		DeviceUI.Text(parent, "ADDED ON YOUR CASINO TAB   " + ((debtLedger.addedCasinoTab > 0) ? ("+" + Bank.Format(debtLedger.addedCasinoTab)) : "$0") + "      ·      CHIPS HELD  " + Bank.Format(CasinoChips.Chips(_acc)), DeviceFonts.BodyBold, 18, (debtLedger.addedCasinoTab > 0) ? HUDTheme.Warn : HUDTheme.TextDim, TextAnchor.UpperLeft).rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -522f), new Vector2(num2, 28f));
		float num3 = 34f + num2 + 36f;
		float num4 = 1440f - num3 - 34f;
		RectTransform parent3 = HUDTheme.Img("Activity", _body, HUDTheme.Panel, new Color(0.03f, 0.05f, 0.075f, 1f)).rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num3, 0f), new Vector2(num4, 470f));
		HUDTheme.Img("Frame", parent3, HUDTheme.Frame, Cyan.WithAlpha(0.25f)).rectTransform.Fill();
		Label(parent3, "RECENT ACTIVITY", 22f, 18f);
		((RectTransform)DeviceUI.Scroll(parent3, out var content, 0f, new RectOffset(0, 0, 0, 8), Cyan.WithAlpha(0.6f)).transform).FillParent(10f, 48f, 8f, 10f);
		if (debtLedger.history.Count == 0)
		{
			DeviceUI.Text(content, "Nothing yet. Turn in a bounty or finish a mission and it shows up here.", DeviceFonts.Body, 18, HUDTheme.TextDim, TextAnchor.MiddleLeft, wrap: true).Layout(60f);
		}
		int num5 = debtLedger.history.Count - 1;
		int num6 = 0;
		while (num5 >= 0 && num6 < 30)
		{
			DebtEntry debtEntry = debtLedger.history[num5];
			RectTransform rectTransform2 = DeviceUI.Rect(content, "Row");
			rectTransform2.Layout(56f);
			if (num6 % 2 == 0)
			{
				DeviceUI.Img(rectTransform2, new Color(0.05f, 0.08f, 0.11f, 1f), null, "Stripe").rectTransform.FillParent();
			}
			DeviceUI.Text(rectTransform2, new DateTime(debtEntry.time).ToString("dd MMM\nHH:mm"), DeviceFonts.Display, 11, HUDTheme.TextDim).rectTransform.FillParent(12f);
			DeviceUI.Text(rectTransform2, debtEntry.memo, DeviceFonts.BodyBold, 17, HUDTheme.TextMain, TextAnchor.MiddleLeft, wrap: true).rectTransform.FillParent(84f, 0f, 170f);
			bool flag = debtEntry.amount >= 0;
			DeviceUI.Text(rectTransform2, (flag ? "-" : "+") + Bank.Format(Math.Abs(debtEntry.amount)), DeviceFonts.Display, 15, flag ? Green : Red, TextAnchor.MiddleRight).rectTransform.FillParent(0f, 0f, 14f);
			num5--;
			num6++;
		}
		RectTransform parent4 = HUDTheme.Img("Pay", _body, HUDTheme.Panel, new Color(0.03f, 0.05f, 0.075f, 1f)).rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num3, -486f), new Vector2(num4, 214f));
		HUDTheme.Img("Frame", parent4, HUDTheme.Frame, Cyan.WithAlpha(0.25f)).rectTransform.Fill();
		Label(parent4, "PAY TOWARD MY DEBT  //  FROM VaultLine  " + Bank.Format(_acc.balance), 22f, 18f);
		float num7 = 22f;
		float num8 = (num4 - 44f - 30f) / 4f;
		for (int i = 0; i < PayAmounts.Length; i++)
		{
			long v = PayAmounts[i];
			Button button = DeviceUI.Button(parent4, Bank.Format(v), ButtonLook.Outline(Cyan, new Color(0.02f, 0.035f, 0.055f)), delegate
			{
				Pay(v);
			}, DeviceFonts.Heavy, 18);
			((RectTransform)button.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num7 + (float)i * (num8 + 10f), -54f), new Vector2(num8, 52f));
			button.interactable = !isCleared;
		}
		long all = Math.Min(_acc.balance, debtLedger.owed);
		Button button2 = DeviceUI.Button(parent4, "ALL  " + Bank.Format(Math.Max(0L, all)), ButtonLook.Solid(Cyan, new Color(0.02f, 0.035f, 0.055f)), delegate
		{
			Pay(all);
		}, DeviceFonts.Heavy, 18);
		((RectTransform)button2.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num7 + 3f * (num8 + 10f), -54f), new Vector2(num8, 52f));
		button2.interactable = !isCleared && all > 0;
		string text2 = ((!string.IsNullOrEmpty(_msg)) ? _msg : (isCleared ? "Your reconstruction account is paid in full." : "Payments here count as direct payments. Your bank balance stays yours otherwise: bounty and mission pay already comes off the debt."));
		DeviceUI.Text(parent4, text2, DeviceFonts.Body, 17, (!string.IsNullOrEmpty(_msg)) ? _msgColor : HUDTheme.TextDim, TextAnchor.UpperLeft, wrap: true).rectTransform.FillParent(22f, 120f, 22f, 10f);
	}

	private void Tile(RectTransform parent, int col, int row, string label, long value, string sub)
	{
		float num = 340f;
		float num2 = 118f;
		RectTransform parent2 = HUDTheme.Img(label, parent, HUDTheme.Panel, new Color(0.03f, 0.05f, 0.075f, 1f)).rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2((float)col * (num + 20f), -274f - (float)row * (num2 + 12f)), new Vector2(num, num2));
		HUDTheme.Img("Frame", parent2, HUDTheme.Frame, Cyan.WithAlpha(0.25f)).rectTransform.Fill();
		DeviceUI.Text(parent2, DeviceUI.Track(label), DeviceFonts.Display, 12, Cyan, TextAnchor.UpperLeft).rectTransform.FillParent(20f, 14f, 10f);
		DeviceUI.Text(parent2, Bank.Format(value), DeviceFonts.Heavy, 32, (value > 0) ? Green : HUDTheme.TextMain, TextAnchor.UpperLeft).rectTransform.FillParent(20f, 38f, 10f);
		DeviceUI.Text(parent2, sub, DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.UpperLeft).rectTransform.FillParent(20f, 82f, 10f);
	}

	private static void Label(RectTransform parent, string text, float x, float y)
	{
		DeviceUI.Text(parent, DeviceUI.Track(text), DeviceFonts.Display, 13, HUDTheme.TextDim, TextAnchor.UpperLeft).rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, 0f - y), new Vector2(900f, 22f));
	}

	private void Pay(long amount)
	{
		long amount2 = Math.Min(amount, HscDebt.Owed(_acc));
		if (HscDebt.TryPay(_acc, amount, out var error))
		{
			DeviceSounds.Cash();
			_msg = "Paid " + Bank.Format(amount2) + " toward your debt. Thank you for your service.";
			_msgColor = Green;
		}
		else
		{
			DeviceSounds.Deny();
			_msg = ((error == "Insufficient funds.") ? "Not enough in your VaultLine account for that." : error);
			_msgColor = Red;
		}
		Rebuild();
	}
}
