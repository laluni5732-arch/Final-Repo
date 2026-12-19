using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using Districts;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Bounties;

public class HSCApp : DeviceApp
{
	private sealed class Blip
	{
		public BountyDefinition def;

		public RectTransform rt;

		public Image dot;

		public Text label;

		public Text row;
	}

	public enum Page
	{
		Home,
		Wanted,
		Contracts,
		Tracker,
		Support,
		CaseFile
	}

	public static string SupportName = "LEAH";

	public static string SupportEmail = "support@example.com";

	public static string SupportPhone = "(555) 555-0100";

	public static string SupportHours = "Mon-Fri // 9:00 AM-5:00 PM";

	private bool _appointmentOpen;

	private InputField _apptReason;

	private string _apptSlot = "MORNING";

	private const float RadarRadius = 250f;

	private static float _radarRange = 400f;

	private RectTransform _radar;

	private RectTransform _sweep;

	private Text _radarStatus;

	private readonly List<Blip> _blips = new List<Blip>();

	private static readonly (Page page, string label)[] Tabs = new(Page, string)[5]
	{
		(Page.Home, "HOME"),
		(Page.Wanted, "WANTED BOARD"),
		(Page.Contracts, "CONTRACTS"),
		(Page.Tracker, "TRACKER"),
		(Page.Support, "CUSTOMER SERVICE")
	};

	private Page _page;

	private BountyDefinition _case;

	private RectTransform _header;

	private RectTransform _headerRight;

	private RectTransform _nav;

	private RectTransform _pageHost;

	private RectTransform _modal;

	private bool _dirty;

	private float _areaWidth = 1700f;

	private BountyStudio.Scan _scan;

	private RawImage _scanImage;

	private RectTransform _scanLine;

	private float _drag;

	private bool SupportFormBusy
	{
		get
		{
			if (_page == Page.Support && _apptReason != null)
			{
				return _apptReason.isFocused;
			}
			return false;
		}
	}

	public override string Name => "HSC";

	public override AppGlyph Glyph => AppGlyph.Target;

	public override Color AccentColor => DeviceUI.Hex("#2b8fc4");

	public override int Order => 0;

	public override Color BackgroundColor => HSCTheme.Bg;

	private static BountyManager Mgr => BountyManager.Instance;

	private float ContentWidth { get; set; } = 1300f;

	private void BuildHome(RectTransform c)
	{
		NetAccount current = NetAccounts.Current;
		HSCTheme.PageHeader(c, "HSC HUNTER NETWORK // WELCOME BACK, " + current.displayName, "HOME", "Your hunter dashboard. Take contracts from the wanted board, track subjects on your holo armband, and bring their bodies in at any police station front desk to get paid straight into your VaultLine account. Clearance level: " + CityZones.LocalLevel + ".");
		RectTransform rectTransform = DeviceUI.Rect(c, "Stats");
		rectTransform.Layout(128f);
		DeviceUI.HStack(rectTransform, 18f).childForceExpandWidth = true;
		Tile(rectTransform, "ACCOUNT BALANCE", Bank.Format(current.balance), "VaultLine  " + current.accountNumber, HSCTheme.Green);
		Tile(rectTransform, "ACTIVE CONTRACTS", BountyManager.ActiveContractCount.ToString(), "Open warrants you hold", HSCTheme.Cyan);
		Tile(rectTransform, "BOUNTIES CLAIMED", current.bountiesClaimed.ToString(), "Verified neutralizations", HSCTheme.Title);
		Tile(rectTransform, "LIFETIME EARNINGS", Bank.Format(current.totalEarned), "Paid out by HSC", HSCTheme.RedText);
		DebtLedger debtLedger = HscDebt.Ledger(current);
		Tile(rectTransform, "HSC DEBT LEFT", debtLedger.IsCleared ? "CLEARED" : Bank.Format(debtLedger.owed), HscDebt.Percent(debtLedger.Progress) + " paid off", debtLedger.IsCleared ? HSCTheme.Green : HSCTheme.Amber);
		RectTransform rectTransform2 = DeviceUI.Rect(c, "Featured Row");
		rectTransform2.Layout(340f);
		DeviceUI.HStack(rectTransform2, 18f).childForceExpandWidth = false;
		BuildFeatured(rectTransform2);
		BuildBulletin(rectTransform2);
		RectTransform parent = HSCTheme.AutoPanel(c, new RectOffset(32, 32, 26, 28), 16f);
		HSCTheme.Label(parent, "HOW PAYOUTS WORK");
		RectTransform rectTransform3 = DeviceUI.Rect(parent, "Steps");
		rectTransform3.Layout(118f);
		DeviceUI.HStack(rectTransform3, 26f).childForceExpandWidth = true;
		Step(rectTransform3, "01", "ACCEPT", "Take a contract on the wanted board. The subject is located and marked for you.");
		Step(rectTransform3, "02", "TRACK", "Follow the HUD waypoint, or open the tracker on your holo armband.");
		Step(rectTransform3, "03", "NEUTRALIZE", "Bring the target down, then pick up the body: carry it, put it in a car's trunk, or ride a motorbike with it on your back.");
		Step(rectTransform3, "04", "TURN IN", "Carry the body to a police station front desk. The bounty is deposited to your bank account.");
	}

	private void Tile(RectTransform parent, string label, string value, string sub, Color valueColor)
	{
		Image image = DeviceUI.Panel(parent, HSCTheme.Panel, HSCTheme.Border, label);
		image.Layout(-1f, -1f, 1f);
		DeviceUI.Text(image.transform, DeviceUI.Track(label), DeviceFonts.Display, 10, HSCTheme.Cyan, TextAnchor.UpperLeft).rectTransform.FillParent(24f, 22f, 10f);
		Text text = DeviceUI.Text(image.transform, value, DeviceFonts.Heavy, 30, valueColor, TextAnchor.UpperLeft);
		text.rectTransform.FillParent(24f, 46f, 10f);
		DeviceUI.AddGlow(text, valueColor, 0.35f);
		DeviceUI.Text(image.transform, sub, DeviceFonts.Body, 15, HSCTheme.Dim, TextAnchor.UpperLeft).rectTransform.FillParent(25f, 92f, 10f);
	}

	private void Step(RectTransform parent, string num, string title, string text)
	{
		RectTransform rectTransform = DeviceUI.Rect(parent, title);
		rectTransform.Layout(-1f, -1f, 1f);
		DeviceUI.Text(rectTransform, num.Replace('0', 'Ø'), DeviceFonts.Heavy, 30, HSCTheme.CyanDim, TextAnchor.UpperLeft).rectTransform.FillParent();
		DeviceUI.Text(rectTransform, DeviceUI.Track(title), DeviceFonts.Display, 13, HSCTheme.Ice, TextAnchor.UpperLeft).rectTransform.FillParent(68f, 10f);
		DeviceUI.Text(rectTransform, text, DeviceFonts.Body, 17, HSCTheme.Text, TextAnchor.UpperLeft, wrap: true).rectTransform.FillParent(0f, 48f);
	}

	private void BuildFeatured(RectTransform row)
	{
		BountyDefinition def = null;
		foreach (BountyDefinition item in BountyManager.AccessibleCatalog())
		{
			if ((BountyManager.StateOf(item) != ContractState.Paid || item.repeatable) && (def == null || item.reward > def.reward))
			{
				def = item;
			}
		}
		Image image = DeviceUI.Panel(row, HSCTheme.Panel, HSCTheme.Border, "Priority Warrant");
		image.Layout(-1f, ContentWidth * 0.58f);
		Transform transform = image.transform;
		HSCTheme.Label(transform, "PRIORITY WARRANT", HSCTheme.Red).rectTransform.FillParent(30f, 24f, 30f);
		if (def == null)
		{
			HSCTheme.Body(transform, "No active warrants right now. Check back later.").rectTransform.FillParent(30f, 60f, 30f);
			return;
		}
		RectTransform rt = DeviceUI.Rect(transform, "Portrait").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -60f), new Vector2(200f, 250f));
		PortraitImage(rt, def);
		DeviceUI.Clickable(rt, delegate
		{
			OpenScan(def);
		});
		float num = 254f;
		DeviceUI.Text(transform, def.subjectName, DeviceFonts.Display, 30, HSCTheme.Ice, TextAnchor.UpperLeft).rectTransform.FillParent(num, 60f, 20f);
		DeviceUI.Text(transform, "ALIAS: " + def.DisplayAlias, DeviceFonts.Display, 12, HSCTheme.Cyan, TextAnchor.UpperLeft).rectTransform.FillParent(num, 104f, 20f);
		HSCTheme.Body(transform, def.summary, 17).rectTransform.FillParent(num, 130f, 30f);
		Text text = DeviceUI.Text(transform, Bank.Format(def.reward), DeviceFonts.Heavy, 30, Color.white, TextAnchor.UpperLeft);
		text.rectTransform.FillParent(num, 218f, 20f);
		DeviceUI.AddGlow(text, HSCTheme.Red, 0.9f);
		HSCTheme.Badge(transform, def.threat.ToString(), BountyDefinition.ThreatColor(def.threat)).Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -22f), new Vector2(110f, 28f));
		((RectTransform)DeviceUI.Button(transform, DeviceUI.Track("OPEN CASE FILE"), HSCTheme.Danger, delegate
		{
			OpenCase(def);
		}, DeviceFonts.Display, 11).transform).Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(num, 28f), new Vector2(230f, 42f));
		((RectTransform)DeviceUI.Button(transform, DeviceUI.Track("VIEW BOARD"), HSCTheme.Ghost, delegate
		{
			Show(Page.Wanted);
		}, DeviceFonts.Display, 11).transform).Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(num + 246f, 28f), new Vector2(180f, 42f));
	}

	private void BuildBulletin(RectTransform row)
	{
		Image image = DeviceUI.Panel(row, HSCTheme.Panel, HSCTheme.Border, "Bulletin");
		image.Layout(-1f, ContentWidth * 0.42f - 18f, 1f);
		DeviceUI.VStack(image, 10f, new RectOffset(30, 30, 24, 20));
		HSCTheme.Label(image.transform, "NETWORK BULLETIN");
		DateTime now = DateTime.Now;
		List<string> list = new List<string>();
		BountyManager mgr = Mgr;
		foreach (BountyDefinition item in BountyManager.AccessibleCatalog())
		{
			ContractState contractState = BountyManager.StateOf(item);
			BountyTarget bountyTarget = ((mgr != null) ? mgr.LiveTarget(item) : null);
			if (contractState == ContractState.Active && bountyTarget != null && bountyTarget.IsAlive && CityPlayerController.Active != null)
			{
				list.Add($"Telemetry lock on <color=#{HSCTheme.HexOf(HSCTheme.Ice)}>{item.subjectName}</color>: {Mathf.RoundToInt(Vector3.Distance(bountyTarget.transform.position, CityPlayerController.Active.transform.position))} m from your position.");
			}
			else if (contractState == ContractState.TargetDown)
			{
				list.Add("<color=#" + HSCTheme.HexOf(HSCTheme.Amber) + ">" + item.subjectName + "</color> is down. Bring the body to a police station to claim " + Bank.Format(item.reward) + ".");
			}
			else
			{
				list.Add("Sighting: <color=#" + HSCTheme.HexOf(HSCTheme.Ice) + ">" + item.subjectName + "</color> reported in " + item.ZoneName.ToUpperInvariant() + ", near " + item.lastSeen + ".");
			}
		}
		list.Add("Reminder: HSC pays for the body, not the kill. No body, no payout.");
		list.Add("Payout desk: every police station books subjects and pays on the spot. No more uploads.");
		for (int i = 0; i < list.Count && i < 5; i++)
		{
			string text = now.AddMinutes(-(i * 17 + 3)).ToString("HH:mm");
			HSCTheme.Body(image.transform, "<color=#" + HSCTheme.HexOf(HSCTheme.CyanDim) + ">" + text + "</color>   " + list[i], 16).Layout(-1f, -1f, -1f, -1f, 22f);
		}
	}

	private void BuildWanted(RectTransform c)
	{
		HSCTheme.PageHeader(c, "HSC GLOBAL THREAT DATABASE // ACTIVE WARRANTS", "WANTED BOUNTY BOARD", "Select a subject portrait to open the 3D scan. Select the red bounty button to open that subject's case story.");
		int num = 0;
		int num2 = 0;
		int num3 = int.MaxValue;
		string text = "";
		foreach (BountyDefinition item in BountyManager.Catalog)
		{
			if (BountyManager.Accessible(item))
			{
				WantedRow(c, item, ++num);
				continue;
			}
			num2++;
			if (item.RequiredLevel < num3)
			{
				num3 = item.RequiredLevel;
				text = item.ZoneName;
			}
		}
		if (num == 0)
		{
			HSCTheme.Body(HSCTheme.AutoPanel(c), (BountyManager.Catalog.Count == 0) ? "No active warrants. Bounties are BountyDefinition assets in a Resources/Bounties folder." : "No warrants match your clearance yet. Level up to unlock the first district.");
		}
		if (num2 > 0)
		{
			RectTransform parent = HSCTheme.AutoPanel(c, new RectOffset(32, 32, 22, 22), 8f, HSCTheme.PanelDark, HSCTheme.Border, "Classified");
			HSCTheme.Label(parent, "CLASSIFIED WARRANTS", HSCTheme.Amber);
			HSCTheme.Body(parent, string.Format("{0} more warrant{1} above your clearance (level {2}). ", num2, (num2 == 1) ? " is" : "s are", CityZones.LocalLevel) + $"Reach level {num3} to open {text.ToUpperInvariant()} contracts.", 18, HSCTheme.Text);
		}
	}

	private void WantedRow(RectTransform c, BountyDefinition def, int index)
	{
		Image image = DeviceUI.Panel(c, HSCTheme.Panel, HSCTheme.Border, "Row " + def.subjectName);
		image.Layout(240f);
		RectTransform rectTransform = image.rectTransform;
		Image image2 = DeviceUI.Img(rectTransform, HSCTheme.PanelDark, null, "Index");
		image2.rectTransform.anchorMin = new Vector2(0f, 0f);
		image2.rectTransform.anchorMax = new Vector2(0f, 1f);
		image2.rectTransform.pivot = new Vector2(0f, 0.5f);
		image2.rectTransform.offsetMin = new Vector2(1f, 1f);
		image2.rectTransform.offsetMax = new Vector2(58f, -1f);
		Text text = DeviceUI.Text(image2.transform, index.ToString("00").Replace('0', 'Ø'), DeviceFonts.Display, 18, HSCTheme.CyanDim, TextAnchor.MiddleCenter);
		text.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(80f, 30f));
		text.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);
		Image image3 = DeviceUI.Img(rectTransform, HSCTheme.Border, null, "Sep");
		image3.rectTransform.anchorMin = new Vector2(0f, 0f);
		image3.rectTransform.anchorMax = new Vector2(0f, 1f);
		image3.rectTransform.sizeDelta = new Vector2(1f, 0f);
		image3.rectTransform.anchoredPosition = new Vector2(58f, 0f);
		RectTransform rectTransform2 = DeviceUI.Rect(rectTransform, "Portrait");
		rectTransform2.anchorMin = new Vector2(0f, 0f);
		rectTransform2.anchorMax = new Vector2(0f, 1f);
		rectTransform2.pivot = new Vector2(0f, 0.5f);
		rectTransform2.offsetMin = new Vector2(59f, 1f);
		rectTransform2.offsetMax = new Vector2(249f, -1f);
		PortraitImage(rectTransform2, def);
		Image image4 = DeviceUI.Img(rectTransform2, new Color(0.3f, 0.75f, 1f, 0f), null, "Hover");
		image4.rectTransform.FillParent();
		Text text2 = DeviceUI.Text(image4.transform, DeviceUI.Track("OPEN 3D SCAN"), DeviceFonts.Display, 10, new Color(1f, 1f, 1f, 0f), TextAnchor.LowerCenter);
		text2.rectTransform.FillParent(0f, 0f, 0f, 14f);
		DeviceUI.Clickable(rectTransform2, delegate
		{
			OpenScan(def);
		}, image4, new Color(0.3f, 0.75f, 1f, 0f), new Color(0.3f, 0.75f, 1f, 0.12f));
		UIHover uIHover = rectTransform2.gameObject.AddComponent<UIHover>();
		uIHover.target = text2;
		uIHover.normal = new Color(1f, 1f, 1f, 0f);
		uIHover.hover = HSCTheme.Ice;
		float left = 274f;
		RectTransform rectTransform3 = DeviceUI.Rect(rectTransform, "Details");
		rectTransform3.FillParent(left, 0f, 274f);
		DeviceUI.Text(rectTransform3, DeviceUI.Track("WANTED // CASE " + def.caseNumber), DeviceFonts.Display, 12, HSCTheme.Red, TextAnchor.UpperLeft).rectTransform.FillParent(0f, 24f);
		DeviceUI.Text(rectTransform3, def.subjectName, DeviceFonts.Display, 30, HSCTheme.Ice, TextAnchor.UpperLeft).rectTransform.FillParent(0f, 44f, 140f);
		DeviceUI.Text(rectTransform3, "ALIAS: " + def.DisplayAlias, DeviceFonts.Display, 11, HSCTheme.Cyan, TextAnchor.UpperLeft).rectTransform.FillParent(0f, 86f);
		Text text3 = DeviceUI.Text(rectTransform3, def.summary, DeviceFonts.Body, 18, HSCTheme.Text, TextAnchor.UpperLeft, wrap: true);
		text3.rectTransform.FillParent(0f, 110f);
		text3.lineSpacing = 1.12f;
		DeviceUI.Img(rectTransform3, DeviceUI.Hex("#15324a"), null, "Divider").rectTransform.TopStrip(170f, 1f);
		Column(rectTransform3, 0f, "CLASSIFICATION", def.classification);
		Column(rectTransform3, 0.38f, "STATUS", StatusText(def));
		Column(rectTransform3, 0.62f, "ZONE // LEVEL", def.ZoneName.ToUpperInvariant() + "  //  LV " + def.RequiredLevel + "+  (rec " + def.RecommendedLevel + ")");
		HSCTheme.Badge(rectTransform3, def.threat.ToString(), BountyDefinition.ThreatColor(def.threat)).Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -20f), new Vector2(104f, 30f));
		Image image5 = DeviceUI.Img(rectTransform, HSCTheme.RedBg, null, "Bounty");
		image5.rectTransform.anchorMin = new Vector2(1f, 0f);
		image5.rectTransform.anchorMax = new Vector2(1f, 1f);
		image5.rectTransform.pivot = new Vector2(1f, 0.5f);
		image5.rectTransform.offsetMin = new Vector2(-250f, 1f);
		image5.rectTransform.offsetMax = new Vector2(-1f, -1f);
		Image image6 = DeviceUI.Img(image5.transform, HSCTheme.RedBg2, DeviceUI.GradientV, "Gradient");
		image6.rectTransform.FillParent();
		image6.rectTransform.localScale = new Vector3(1f, -1f, 1f);
		Image image7 = DeviceUI.Img(image5.transform, HSCTheme.RedBorder, null, "Edge");
		image7.rectTransform.anchorMin = new Vector2(0f, 0f);
		image7.rectTransform.anchorMax = new Vector2(0f, 1f);
		image7.rectTransform.sizeDelta = new Vector2(1f, 0f);
		DeviceUI.Text(image5.transform, DeviceUI.Track("WANTED BOUNTY"), DeviceFonts.Display, 10, HSCTheme.RedText, TextAnchor.MiddleCenter).rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 34f), new Vector2(250f, 20f));
		Text text4 = DeviceUI.Text(image5.transform, Bank.Format(def.reward), DeviceFonts.Heavy, (def.reward >= 10000000) ? 24 : 29, Color.white, TextAnchor.MiddleCenter);
		text4.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(250f, 40f));
		DeviceUI.AddGlow(text4, HSCTheme.Red, 1.1f);
		DeviceUI.Text(image5.transform, DeviceUI.Track("OPEN CASE FILE") + "  >", DeviceFonts.Display, 9, HSCTheme.RedText, TextAnchor.MiddleCenter).rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(250f, 20f));
		ContractState contractState = BountyManager.StateOf(def);
		if (contractState != ContractState.None)
		{
			ContractRecord contractRecord = BountyManager.RecordOf(def);
			string s = ((contractState == ContractState.Paid) ? ("CLAIMED" + ((contractRecord != null && contractRecord.claims > 1) ? (" x" + contractRecord.claims) : "")) : HSCTheme.StateText(contractState).ToUpperInvariant());
			DeviceUI.Text(image5.transform, DeviceUI.Track(s), DeviceFonts.Display, 9, HSCTheme.StateColor(contractState), TextAnchor.LowerCenter).rectTransform.FillParent(6f, 0f, 6f, 16f);
		}
		Image image8 = DeviceUI.Img(image5.transform, new Color(1f, 0.3f, 0.35f, 0f), null, "Hover");
		image8.rectTransform.FillParent();
		DeviceUI.Clickable(image5.rectTransform, delegate
		{
			OpenCase(def);
		}, image8, new Color(1f, 0.3f, 0.35f, 0f), new Color(1f, 0.3f, 0.35f, 0.08f));
	}

	private static string StatusText(BountyDefinition def)
	{
		switch (BountyManager.StateOf(def))
		{
		case ContractState.Active:
			return "Hunted";
		case ContractState.TargetDown:
			return "Neutralized (unverified)";
		case ContractState.Paid:
			if (BountyManager.LevelLocked(def))
			{
				return "Locked // LV " + def.RecommendedLevel;
			}
			return def.repeatable ? "Re-sighted" : "Closed";
		default:
			if (BountyManager.LevelLocked(def))
			{
				return "Locked // LV " + def.RecommendedLevel;
			}
			return def.status;
		}
	}

	private static void Column(RectTransform parent, float x, string label, string value)
	{
		RectTransform rectTransform = DeviceUI.Rect(parent, label);
		rectTransform.anchorMin = new Vector2(x, 0f);
		rectTransform.anchorMax = new Vector2(x + 0.36f, 0f);
		rectTransform.pivot = new Vector2(0f, 0f);
		rectTransform.offsetMin = new Vector2(0f, 18f);
		rectTransform.offsetMax = new Vector2(0f, 62f);
		DeviceUI.Text(rectTransform, DeviceUI.Track(label), DeviceFonts.Display, 9, HSCTheme.Dim, TextAnchor.UpperLeft).rectTransform.FillParent();
		DeviceUI.Text(rectTransform, value, DeviceFonts.BodyBold, 17, HSCTheme.Ice, TextAnchor.UpperLeft).rectTransform.FillParent(0f, 20f);
	}

	private static void PortraitImage(RectTransform rt, BountyDefinition def)
	{
		DeviceUI.Img(rt, DeviceUI.Hex("#08121b"), null, "Bg").rectTransform.FillParent();
		RawImage rawImage = DeviceUI.Rect(rt, "Image").gameObject.AddComponent<RawImage>();
		rawImage.texture = BountyStudio.Portrait(def);
		rawImage.raycastTarget = false;
		rawImage.rectTransform.FillParent();
		AspectRatioFitter aspectRatioFitter = rawImage.gameObject.AddComponent<AspectRatioFitter>();
		aspectRatioFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
		aspectRatioFitter.aspectRatio = ((rawImage.texture != null) ? ((float)rawImage.texture.width / (float)rawImage.texture.height) : 0.8f);
		rt.gameObject.AddComponent<RectMask2D>();
	}

	private void BuildCaseFile(RectTransform c, BountyDefinition def)
	{
		Button button = DeviceUI.Button(c, DeviceUI.Track("<  BACK TO WANTED BOARD"), new ButtonLook
		{
			bg = HSCTheme.Bg,
			bgHover = DeviceUI.Hex("#0c1d2a"),
			bgPressed = DeviceUI.Hex("#102637"),
			border = Color.clear,
			text = HSCTheme.Cyan
		}, delegate
		{
			Show(Page.Wanted);
		}, DeviceFonts.Display, 11);
		button.Layout(30f);
		button.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;
		Image image = DeviceUI.Panel(c, HSCTheme.Panel, HSCTheme.Border, "Case Header");
		image.Layout(170f);
		Transform transform = image.transform;
		HSCTheme.Label(transform, "HSC CASE FILE // CASE " + def.caseNumber, HSCTheme.Red).rectTransform.FillParent(32f, 26f, 300f);
		HSCTheme.Heading(transform, def.subjectName, 44, HSCTheme.Ice).rectTransform.FillParent(32f, 50f, 300f);
		DeviceUI.Text(transform, "ALIAS: " + def.DisplayAlias + "     " + DeviceUI.Track(def.classification.ToUpperInvariant()), DeviceFonts.Display, 12, HSCTheme.Cyan, TextAnchor.UpperLeft).rectTransform.FillParent(34f, 116f, 300f);
		Image image2 = DeviceUI.Img(transform, HSCTheme.RedBg, null, "Reward");
		image2.rectTransform.anchorMin = new Vector2(1f, 0f);
		image2.rectTransform.anchorMax = new Vector2(1f, 1f);
		image2.rectTransform.pivot = new Vector2(1f, 0.5f);
		image2.rectTransform.offsetMin = new Vector2(-280f, 1f);
		image2.rectTransform.offsetMax = new Vector2(-1f, -1f);
		DeviceUI.Text(image2.transform, DeviceUI.Track("WANTED BOUNTY"), DeviceFonts.Display, 10, HSCTheme.RedText, TextAnchor.MiddleCenter).rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 36f), new Vector2(280f, 20f));
		Text text = DeviceUI.Text(image2.transform, Bank.Format(def.reward), DeviceFonts.Heavy, 30, Color.white, TextAnchor.MiddleCenter);
		text.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(280f, 44f));
		DeviceUI.AddGlow(text, HSCTheme.Red, 1.1f);
		HSCTheme.Badge(image2.transform, def.threat.ToString(), BountyDefinition.ThreatColor(def.threat)).Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(110f, 26f));
		RectTransform rectTransform = DeviceUI.Rect(c, "Columns");
		HorizontalLayoutGroup horizontalLayoutGroup = DeviceUI.HStack(rectTransform, 18f, null, TextAnchor.UpperLeft);
		horizontalLayoutGroup.childForceExpandHeight = false;
		horizontalLayoutGroup.childControlHeight = true;
		RectTransform rectTransform2 = DeviceUI.Rect(rectTransform, "Left");
		rectTransform2.Layout(-1f, 360f);
		DeviceUI.VStack(rectTransform2, 18f);
		RectTransform rectTransform3 = DeviceUI.Rect(rectTransform2, "Portrait");
		rectTransform3.Layout(450f);
		PortraitImage(rectTransform3, def);
		DeviceUI.Panel(rectTransform3, Color.clear, HSCTheme.Border, "Frame").rectTransform.FillParent();
		Text text2 = DeviceUI.Text(rectTransform3, DeviceUI.Track("CLICK FOR 3D SCAN"), DeviceFonts.Display, 9, HSCTheme.Cyan, TextAnchor.LowerCenter);
		text2.rectTransform.FillParent(0f, 0f, 0f, 12f);
		DeviceUI.Shadow(text2);
		DeviceUI.Clickable(rectTransform3, delegate
		{
			OpenScan(def);
		});
		RectTransform parent = HSCTheme.AutoPanel(rectTransform2, new RectOffset(24, 24, 20, 20), 6f);
		Fact(parent, "STATUS", StatusText(def));
		Fact(parent, "DISTRICT", def.ZoneName.ToUpperInvariant(), CityZones.Get(def.zone).color);
		Fact(parent, "LAST SEEN", def.lastSeen);
		Fact(parent, "REQUIRED LEVEL", def.RequiredLevel.ToString(), (CityZones.LocalLevel >= def.RequiredLevel) ? HSCTheme.Ice : HSCTheme.RedText);
		Fact(parent, "RECOMMENDED", "LEVEL " + def.RecommendedLevel, (CityZones.LocalLevel >= def.RecommendedLevel) ? HSCTheme.Ice : HSCTheme.Amber);
		BossLevel.Rating r = BossLevel.Rate(def, BossLevel.LocalLevel);
		float num = BossLevel.DamageTaken(def, BossLevel.LocalLevel);
		float num2 = BossLevel.DamageDealt(def, BossLevel.LocalLevel);
		Fact(parent, "FIGHT ODDS", BossLevel.Label(r) + ((Mathf.Abs(num - 1f) > 0.01f) ? $"  //  YOU {num:0.##}X / IT {num2:0.##}X" : ""), BossLevel.ColorOf(r));
		Fact(parent, "HEIGHT", def.height.ToString("0.00") + " m");
		Fact(parent, "THREAT", def.threat.ToString().ToUpperInvariant(), BountyDefinition.ThreatColor(def.threat));
		Fact(parent, "PROOF REQUIRED", "The body (police front desk)");
		RectTransform rectTransform4 = DeviceUI.Rect(rectTransform, "Right");
		rectTransform4.Layout(-1f, ContentWidth - 378f, 1f);
		DeviceUI.VStack(rectTransform4, 18f);
		RectTransform parent2 = HSCTheme.AutoPanel(rectTransform4);
		HSCTheme.Label(parent2, "CASE STORY");
		HSCTheme.Body(parent2, string.IsNullOrEmpty(def.caseStory) ? def.summary : def.caseStory);
		RectTransform parent3 = HSCTheme.AutoPanel(rectTransform4, null, 14f);
		HSCTheme.Label(parent3, "KNOWN ABILITIES");
		if (def.abilities.Count == 0)
		{
			HSCTheme.Body(parent3, "None on record.", 18);
		}
		foreach (BountyAbility ability in def.abilities)
		{
			if (!(ability == null))
			{
				RectTransform rectTransform5 = DeviceUI.Rect(parent3, ability.abilityName);
				DeviceUI.VStack(rectTransform5, 4f, new RectOffset(18, 0, 2, 2));
				Image image3 = DeviceUI.Img(rectTransform5, ability.color, null, "Bar");
				image3.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
				image3.rectTransform.anchorMin = new Vector2(0f, 0f);
				image3.rectTransform.anchorMax = new Vector2(0f, 1f);
				image3.rectTransform.pivot = new Vector2(0f, 0.5f);
				image3.rectTransform.sizeDelta = new Vector2(3f, 0f);
				DeviceUI.Text(rectTransform5, ability.abilityName.ToUpperInvariant() + (ability.IsPassive ? ("   <size=10><color=#" + HSCTheme.HexOf(HSCTheme.Dim) + ">PASSIVE</color></size>") : ""), DeviceFonts.Display, 15, Color.Lerp(ability.color, Color.white, 0.45f), TextAnchor.UpperLeft, wrap: true).Layout(22f);
				HSCTheme.Body(rectTransform5, ability.description, 17);
			}
		}
		BuildContractBox(rectTransform4, def);
	}

	private void BuildContractBox(RectTransform parent, BountyDefinition def)
	{
		RectTransform parent2 = HSCTheme.AutoPanel(parent, null, 12f, null, HSCTheme.BorderBright, "Contract");
		HSCTheme.Label(parent2, "CONTRACT");
		ContractState contractState = BountyManager.StateOf(def);
		ContractRecord contractRecord = BountyManager.RecordOf(def);
		bool flag = BountyManager.AwaitingTurnIn(def);
		bool flag2 = BountyManager.BodySecured(def) || BountyManager.ProofCount(def) > 0;
		HSCTheme.Body(parent2, contractState switch
		{
			ContractState.Active => (BountyManager.ProofCount(def) > 0) ? ("You are carrying the " + def.proofName + ". Turn it in at a police station front desk to claim " + Bank.Format(def.reward) + ".") : ("Contract active. " + def.subjectName + " has been located in " + def.ZoneName.ToUpperInvariant() + " - follow your waypoint or open the tracker."), 
			ContractState.TargetDown => flag2 ? "Target down. You have the body - take it to any police station front desk to get paid." : ("Target down. Pick up " + def.subjectName + "'s body and bring it to a police station front desk (carry it, use a car's trunk, or ride a motorbike)."), 
			ContractState.Paid => "Paid " + Bank.Format((contractRecord != null && contractRecord.reward > 0) ? contractRecord.reward : def.reward) + ((contractRecord != null && contractRecord.claims > 1) ? $" ({contractRecord.claims} times)" : "") + (def.repeatable ? ". The warrant has been reissued - you can take it again." : ". Case closed."), 
			ContractState.Abandoned => "You abandoned this contract. You can take it again.", 
			_ => (!BountyManager.LevelLocked(def)) ? ("Accept the contract and HSC will locate " + def.subjectName + " in " + def.ZoneName.ToUpperInvariant() + " for you. Paid at any police station when you bring the body in: " + Bank.Format(def.reward) + ".") : ($"LOCKED: {def.subjectName} is a level {def.RecommendedLevel} contract and you're level {CityZones.LocalLevel}. " + "HSC hands it out once you reach that level: hunt lower contracts, play missions or take HSC gigs to level up."), 
		}, 19, (HSCTheme.StateColor(contractState) == HSCTheme.Text) ? HSCTheme.Text : Color.Lerp(HSCTheme.StateColor(contractState), Color.white, 0.25f)).Layout(-1f, -1f, -1f, -1f, 26f);
		string text = BountyManager.CrewNote(def);
		if (text != null)
		{
			HSCTheme.Body(parent2, text, 17, HSCTheme.Cyan).Layout(-1f, -1f, -1f, -1f, 24f);
		}
		Text msg = HSCTheme.Body(parent2, "", 17, HSCTheme.RedText);
		msg.Layout(-1f, -1f, -1f, -1f, 0f);
		RectTransform buttons = DeviceUI.Rect(parent2, "Buttons");
		buttons.Layout(48f);
		DeviceUI.HStack(buttons, 14f);
		if (BountyManager.CanAccept(def) && BountyManager.LevelLocked(def))
		{
			Btn("LOCKED  //  LEVEL " + def.RecommendedLevel, HSCTheme.Ghost, 300f, delegate
			{
				msg.text = BountyManager.LevelLockReason(def);
				DeviceSounds.Deny();
			});
		}
		else if (BountyManager.CanAccept(def))
		{
			Btn((BountyManager.Role != BountyManager.CrewRole.Solo) ? "ACCEPT FOR CREW" : "ACCEPT CONTRACT", HSCTheme.Danger, 280f, delegate
			{
				if (Mgr.Accept(def, out var message))
				{
					Toast(message, HSCTheme.Cyan);
				}
				else
				{
					msg.text = message;
					DeviceSounds.Deny();
				}
			});
		}
		if (contractState != ContractState.Active && contractState != ContractState.TargetDown)
		{
			return;
		}
		if (flag)
		{
			Btn("ROUTE TO POLICE", HSCTheme.Solid(HSCTheme.Green), 260f, delegate
			{
				RouteToStation(msg);
			});
		}
		bool tracking = Mgr.Tracked == def;
		Btn(tracking ? "WAYPOINT ON" : "SET WAYPOINT", tracking ? HSCTheme.Primary : HSCTheme.Ghost, 220f, delegate
		{
			Mgr.Tracked = (tracking ? null : def);
		});
		Btn("TRACKER", HSCTheme.Ghost, 160f, delegate
		{
			Show(Page.Tracker);
		});
		Btn("ABANDON", HSCTheme.Ghost, 150f, delegate
		{
			Mgr.Abandon(def);
			Toast("Contract abandoned.", HSCTheme.Dim);
		});
		void Btn(string label, ButtonLook look, float w, Action a)
		{
			DeviceUI.Button(buttons, DeviceUI.Track(label), look, a, DeviceFonts.Display, 12).Layout(-1f, w);
		}
	}

	private void RouteToStation(Text msg)
	{
		CityPlayerController active = CityPlayerController.Active;
		Vector3? vector = ((BountyManager.NearestStation != null && active != null) ? BountyManager.NearestStation(active.transform.position) : ((Vector3?)null));
		if (!vector.HasValue)
		{
			if (msg != null)
			{
				msg.text = "No police station on file. Bring the body to any police station front desk.";
			}
			Toast("No police station on file. Bring the body to any police station front desk.", HSCTheme.RedText);
			DeviceSounds.Deny();
		}
		else
		{
			MapWaypoint.Set(vector.Value, "POLICE STATION");
			Toast($"Waypoint set: nearest police station, {Mathf.RoundToInt(Vector3.Distance(vector.Value, active.transform.position))} m. Carry the body in to the front desk.", HSCTheme.Green);
		}
	}

	private void BuildContracts(RectTransform c)
	{
		NetAccount current = NetAccounts.Current;
		HSCTheme.PageHeader(c, "HSC CONTRACT LEDGER // " + current.displayName, "MY CONTRACTS", "Warrants you have taken, their status and payouts. Once a subject is down, bring the body to a police station front desk.");
		int num = 0;
		foreach (BountyDefinition item in BountyManager.Catalog)
		{
			ContractState contractState = BountyManager.StateOf(item);
			if (contractState != ContractState.None)
			{
				ContractRow(c, item, contractState);
				num++;
			}
		}
		if (num == 0)
		{
			RectTransform parent = HSCTheme.AutoPanel(c, null, 14f);
			HSCTheme.Body(parent, "You don't hold any contracts yet. Pick a subject on the wanted board and accept the contract.");
			RectTransform rectTransform = DeviceUI.Rect(parent, "Buttons");
			rectTransform.Layout(46f);
			DeviceUI.HStack(rectTransform);
			DeviceUI.Button(rectTransform, DeviceUI.Track("OPEN WANTED BOARD"), HSCTheme.Danger, delegate
			{
				Show(Page.Wanted);
			}, DeviceFonts.Display, 12).Layout(-1f, 280f);
		}
	}

	private void ContractRow(RectTransform c, BountyDefinition def, ContractState st)
	{
		Image image = DeviceUI.Panel(c, HSCTheme.Panel, (st == ContractState.TargetDown) ? HSCTheme.Amber : HSCTheme.Border, "Contract " + def.subjectName);
		image.Layout(156f);
		RectTransform rectTransform = image.rectTransform;
		RectTransform rectTransform2 = DeviceUI.Rect(rectTransform, "Portrait");
		rectTransform2.anchorMin = new Vector2(0f, 0f);
		rectTransform2.anchorMax = new Vector2(0f, 1f);
		rectTransform2.pivot = new Vector2(0f, 0.5f);
		rectTransform2.offsetMin = new Vector2(1f, 1f);
		rectTransform2.offsetMax = new Vector2(124f, -1f);
		PortraitImage(rectTransform2, def);
		DeviceUI.Clickable(rectTransform2, delegate
		{
			OpenCase(def);
		});
		ContractRecord contractRecord = BountyManager.RecordOf(def);
		DeviceUI.Text(rectTransform, DeviceUI.Track("CASE " + def.caseNumber), DeviceFonts.Display, 11, HSCTheme.Red, TextAnchor.UpperLeft).rectTransform.FillParent(150f, 22f);
		DeviceUI.Text(rectTransform, def.subjectName, DeviceFonts.Display, 24, HSCTheme.Ice, TextAnchor.UpperLeft).rectTransform.FillParent(150f, 42f);
		DeviceUI.Text(rectTransform, DeviceUI.Track(HSCTheme.StateText(st).ToUpperInvariant()), DeviceFonts.Display, 11, HSCTheme.StateColor(st), TextAnchor.UpperLeft).rectTransform.FillParent(150f, 80f);
		string text = Bank.Format(def.reward);
		if (contractRecord != null)
		{
			text = text + "   //   accepted " + new DateTime(contractRecord.accepted).ToString("dd MMM HH:mm");
		}
		BountyTarget bountyTarget = Mgr.LiveTarget(def);
		if (st == ContractState.Active && bountyTarget != null && bountyTarget.IsAlive && CityPlayerController.Active != null)
		{
			text = text + "   //   " + Mathf.RoundToInt(Vector3.Distance(bountyTarget.transform.position, CityPlayerController.Active.transform.position)) + " m away";
		}
		bool flag = BountyManager.AwaitingTurnIn(def);
		if ((st == ContractState.Active || st == ContractState.TargetDown) && BountyManager.BodySecured(def))
		{
			text += "   //   you have the body - turn in at a police station";
		}
		else if ((st == ContractState.Active || st == ContractState.TargetDown) && BountyManager.ProofCount(def) > 0)
		{
			text += "   //   proof in inventory - turn in at a police station";
		}
		else if (st == ContractState.TargetDown && flag)
		{
			text += "   //   body waiting to be picked up";
		}
		text = text + "   //   " + def.ZoneName.ToUpperInvariant();
		DeviceUI.Text(rectTransform, text, DeviceFonts.BodyBold, 17, HSCTheme.Text, TextAnchor.UpperLeft).rectTransform.FillParent(150f, 104f);
		RectTransform buttons = DeviceUI.Rect(rectTransform, "Buttons").Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-26f, 0f), new Vector2(560f, 46f));
		DeviceUI.HStack(buttons, 12f, null, TextAnchor.MiddleRight).childForceExpandWidth = false;
		if (st == ContractState.Active || st == ContractState.TargetDown)
		{
			bool tracking = Mgr.Tracked == def;
			Btn(tracking ? "TRACKING" : "TRACK", tracking ? HSCTheme.Primary : HSCTheme.Ghost, 140f, delegate
			{
				Mgr.Tracked = (tracking ? null : def);
			});
			if (flag)
			{
				Btn("ROUTE TO POLICE", HSCTheme.Solid(HSCTheme.Green), 220f, delegate
				{
					RouteToStation(null);
				});
			}
			Btn("ABANDON", HSCTheme.Ghost, 130f, delegate
			{
				Mgr.Abandon(def);
				Toast("Contract abandoned.", HSCTheme.Dim);
			});
			return;
		}
		if (BountyManager.CanAccept(def) && BountyManager.LevelLocked(def))
		{
			Btn("LOCKED  //  LV " + def.RecommendedLevel, HSCTheme.Ghost, 200f, delegate
			{
				Toast(BountyManager.LevelLockReason(def), HSCTheme.RedText);
			});
		}
		else if (BountyManager.CanAccept(def))
		{
			Btn("TAKE AGAIN", HSCTheme.Danger, 170f, delegate
			{
				if (Mgr.Accept(def, out var message))
				{
					Toast(message, HSCTheme.Cyan);
				}
				else
				{
					Toast(message, HSCTheme.RedText);
				}
			});
		}
		Btn("CASE FILE", HSCTheme.Ghost, 150f, delegate
		{
			OpenCase(def);
		});
		void Btn(string label, ButtonLook look, float w, Action a)
		{
			DeviceUI.Button(buttons, DeviceUI.Track(label), look, a, DeviceFonts.Display, 11).Layout(-1f, w);
		}
	}

	private void BuildSupport(RectTransform c)
	{
		_apptReason = null;
		RectTransform rectTransform = DeviceUI.Rect(c, "Support");
		HorizontalLayoutGroup horizontalLayoutGroup = DeviceUI.HStack(rectTransform, 0f, null, TextAnchor.UpperCenter);
		horizontalLayoutGroup.childForceExpandWidth = false;
		horizontalLayoutGroup.childControlHeight = true;
		horizontalLayoutGroup.childForceExpandHeight = false;
		RectTransform rectTransform2 = HSCTheme.AutoPanel(rectTransform, new RectOffset(52, 52, 52, 46), 14f, DeviceUI.Hex("#081723"), HSCTheme.Border, "Customer Service");
		rectTransform2.Layout(-1f, Mathf.Min(1120f, ContentWidth));
		HSCTheme.Label(rectTransform2, "HSC SUPPORT NETWORK // CUSTOMER SERVICE");
		HSCTheme.Heading(rectTransform2, "CUSTOMER SERVICE", 50).Layout(-1f, -1f, -1f, -1f, 66f);
		HSCTheme.Body(rectTransform2, "Need help with an HSC record, case access, or account issue? Contact the support desk below or request an appointment.");
		RectTransform rectTransform3 = DeviceUI.Rect(rectTransform2, "Contact Grid");
		rectTransform3.Layout(226f);
		GridLayoutGroup gridLayoutGroup = rectTransform3.gameObject.AddComponent<GridLayoutGroup>();
		float x = (Mathf.Min(1120f, ContentWidth) - 104f - 14f) * 0.5f;
		gridLayoutGroup.cellSize = new Vector2(x, 106f);
		gridLayoutGroup.spacing = new Vector2(14f, 14f);
		gridLayoutGroup.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
		gridLayoutGroup.constraintCount = 2;
		InfoBox(rectTransform3, "CONTACT NAME", SupportName);
		InfoBox(rectTransform3, "EMAIL", SupportEmail);
		InfoBox(rectTransform3, "PHONE", SupportPhone);
		InfoBox(rectTransform3, "HOURS", SupportHours);
		DeviceUI.Rect(rectTransform2, "Gap").Layout(10f);
		RectTransform rectTransform4 = DeviceUI.Rect(rectTransform2, "Buttons");
		rectTransform4.Layout(42f);
		DeviceUI.HStack(rectTransform4);
		DeviceUI.Button(rectTransform4, DeviceUI.Track(_appointmentOpen ? "CANCEL REQUEST" : "MAKE APPOINTMENT"), new ButtonLook
		{
			bg = DeviceUI.Hex("#0b2131"),
			bgHover = DeviceUI.Hex("#11304a"),
			bgPressed = DeviceUI.Hex("#174060"),
			border = HSCTheme.Cyan,
			text = HSCTheme.Ice
		}, delegate
		{
			_appointmentOpen = !_appointmentOpen;
			Rebuild();
		}, DeviceFonts.Display, 11).Layout(-1f, 200f);
		HSCTheme.Body(rectTransform2, "Submitting an appointment request sends an email alert to the customer service email listed above.", 14, DeviceUI.Hex("#4fa8d6")).Layout(-1f, -1f, -1f, -1f, 18f);
		if (_appointmentOpen)
		{
			BuildAppointmentForm(rectTransform2);
		}
	}

	private static void InfoBox(RectTransform parent, string label, string value)
	{
		Image image = DeviceUI.Panel(parent, DeviceUI.Hex("#081620"), HSCTheme.Border, label);
		DeviceUI.Text(image.transform, DeviceUI.Track(label), DeviceFonts.Display, 10, HSCTheme.Cyan, TextAnchor.UpperLeft).rectTransform.FillParent(18f, 22f, 10f);
		DeviceUI.Text(image.transform, value, DeviceFonts.Display, 15, HSCTheme.Ice, TextAnchor.UpperLeft).rectTransform.FillParent(18f, 44f, 10f);
	}

	private void BuildAppointmentForm(RectTransform p)
	{
		HSCTheme.Divider(p);
		HSCTheme.Label(p, "APPOINTMENT REQUEST");
		RectTransform rectTransform = DeviceUI.Rect(p, "Reason");
		rectTransform.Layout(52f);
		_apptReason = DeviceUI.Input(rectTransform, "What do you need help with?", HSCTheme.Input, password: false, 19, 120);
		((RectTransform)_apptReason.transform).FillParent();
		DeviceUI.Text(p, DeviceUI.Track("PREFERRED TIME"), DeviceFonts.Display, 10, HSCTheme.Dim, TextAnchor.UpperLeft).Layout(18f);
		RectTransform rectTransform2 = DeviceUI.Rect(p, "Slots");
		rectTransform2.Layout(40f);
		DeviceUI.HStack(rectTransform2, 10f);
		string[] array = new string[3] { "MORNING", "AFTERNOON", "EVENING" };
		foreach (string text in array)
		{
			bool flag = _apptSlot == text;
			string slot = text;
			DeviceUI.Button(rectTransform2, DeviceUI.Track(text), flag ? HSCTheme.Primary : HSCTheme.Ghost, delegate
			{
				_apptSlot = slot;
				string text2 = ((_apptReason != null) ? _apptReason.text : "");
				Rebuild();
				if (_apptReason != null)
				{
					_apptReason.text = text2;
				}
			}, DeviceFonts.Display, 10).Layout(-1f, 170f);
		}
		RectTransform rectTransform3 = DeviceUI.Rect(p, "Send");
		rectTransform3.Layout(44f);
		DeviceUI.HStack(rectTransform3);
		DeviceUI.Button(rectTransform3, DeviceUI.Track("SEND REQUEST"), HSCTheme.Danger, SendAppointment, DeviceFonts.Display, 11).Layout(-1f, 220f);
	}

	private void SendAppointment()
	{
		NetAccount current = NetAccounts.Current;
		string text = ((_apptReason != null) ? _apptReason.text.Trim() : "");
		if (text.Length < 3)
		{
			DeviceSounds.Deny();
			Toast("Tell support what you need help with.", HSCTheme.RedText);
			return;
		}
		int num = UnityEngine.Random.Range(1000, 9999);
		if (current != null)
		{
			int.TryParse(current.Get("hsc.appointments", "0"), out var result);
			current.Set("hsc.appointments", (result + 1).ToString());
			current.Set("hsc.lastAppointment", $"A-{num} // {_apptSlot} // {text}");
			NetAccounts.Save();
		}
		_appointmentOpen = false;
		DeviceSounds.Success();
		Toast($"Request A-{num} sent. {SupportName.Substring(0, 1)}{SupportName.Substring(1).ToLowerInvariant()} will contact you ({_apptSlot.ToLowerInvariant()}). Alert emailed to {SupportEmail}.", HSCTheme.Cyan);
		Rebuild();
	}

	private void ClearTracker()
	{
		_radar = null;
		_sweep = null;
		_radarStatus = null;
		_blips.Clear();
	}

	private void BuildTracker(RectTransform c)
	{
		HSCTheme.PageHeader(c, "HSC TELEMETRY // LIVE TRACKING", "TARGET TRACKER", "Live signals from your active contracts. The radar is heading-up: the top is the way you are facing. Set a waypoint to put the subject's marker on your HUD.");
		RectTransform rectTransform = DeviceUI.Rect(c, "Tracker");
		rectTransform.Layout(640f);
		DeviceUI.HStack(rectTransform, 18f).childForceExpandWidth = false;
		Image image = DeviceUI.Panel(rectTransform, HSCTheme.PanelDark, HSCTheme.Border, "Radar Panel");
		image.Layout(-1f, 620f);
		HSCTheme.Label(image.transform, "RADAR // HEADING UP").rectTransform.FillParent(26f, 22f, 26f);
		_radarStatus = DeviceUI.Text(image.transform, "", DeviceFonts.Display, 10, HSCTheme.Green, TextAnchor.UpperRight);
		_radarStatus.rectTransform.FillParent(26f, 22f, 26f);
		_radar = DeviceUI.Rect(image.transform, "Radar").Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(500f, 500f));
		DeviceUI.Img(_radar, DeviceUI.Hex("#061521"), DeviceUI.Circle, "Disc").rectTransform.FillParent();
		DeviceUI.Img(_radar, HSCTheme.Cyan.Alpha(0.08f), DeviceUI.Glow, "Glow").rectTransform.FillParent();
		for (int i = 1; i <= 4; i++)
		{
			float num = 500f * (float)i / 4f;
			DeviceUI.Img(_radar, HSCTheme.Cyan.Alpha((i == 4) ? 0.55f : 0.2f), DeviceUI.Ring, "Ring").rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(num, num));
		}
		DeviceUI.Img(_radar, HSCTheme.Cyan.Alpha(0.12f), null, "Cross H").rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(500f, 1f));
		DeviceUI.Img(_radar, HSCTheme.Cyan.Alpha(0.12f), null, "Cross V").rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1f, 500f));
		_sweep = DeviceUI.Rect(_radar, "Sweep").Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4f, 4f));
		for (int j = 0; j < 8; j++)
		{
			Image image2 = DeviceUI.Img(_sweep, HSCTheme.Cyan.Alpha(0.5f * (1f - (float)j / 8f)), DeviceUI.GradientV, "Sweep");
			image2.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2((j == 0) ? 3f : 2f, 246f));
			image2.rectTransform.localRotation = Quaternion.Euler(0f, 0f, (float)j * 2.2f);
		}
		DeviceUI.Text(_radar, DeviceUI.Track("FWD"), DeviceFonts.Display, 10, HSCTheme.Cyan, TextAnchor.LowerCenter).rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(100f, 18f));
		Image image3 = DeviceUI.Img(_radar, HSCTheme.Ice, DeviceUI.Border2, "You");
		image3.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 12f));
		image3.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
		DeviceUI.Img(_radar, HSCTheme.Ice, null, "Heading").rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), new Vector2(0f, 9f), new Vector2(2f, 16f));
		RectTransform rectTransform2 = DeviceUI.Rect(image.transform, "Ranges").Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(420f, 34f));
		DeviceUI.HStack(rectTransform2, 10f, null, TextAnchor.MiddleCenter).childForceExpandWidth = true;
		(float, string)[] array = new(float, string)[3]
		{
			(150f, "150 M"),
			(400f, "400 M"),
			(1000f, "1 KM")
		};
		for (int k = 0; k < array.Length; k++)
		{
			(float, string) tuple = array[k];
			float r = tuple.Item1;
			string item = tuple.Item2;
			bool flag = Mathf.Approximately(_radarRange, r);
			DeviceUI.Button(rectTransform2, DeviceUI.Track(item), flag ? HSCTheme.Primary : HSCTheme.Ghost, delegate
			{
				_radarRange = r;
				Rebuild();
			}, DeviceFonts.Display, 10).Layout(-1f, -1f, 1f);
		}
		RectTransform rectTransform3 = HSCTheme.AutoPanel(rectTransform, new RectOffset(28, 28, 22, 24), 14f, null, null, "Signals");
		rectTransform3.Layout(-1f, ContentWidth - 638f, 1f);
		HSCTheme.Label(rectTransform3, "ACTIVE SIGNALS");
		int num2 = 0;
		foreach (BountyDefinition item2 in BountyManager.Catalog)
		{
			ContractState contractState = BountyManager.StateOf(item2);
			if (contractState != ContractState.Active && contractState != ContractState.TargetDown)
			{
				continue;
			}
			num2++;
			Blip blip = new Blip
			{
				def = item2
			};
			blip.rt = DeviceUI.Rect(_radar, "Blip " + item2.subjectName).Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 18f));
			DeviceUI.Img(blip.rt, HSCTheme.Red.Alpha(0.35f), DeviceUI.Glow, "Halo").rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f));
			blip.dot = DeviceUI.Img(blip.rt, HSCTheme.Red, DeviceUI.Circle, "Dot");
			blip.dot.rectTransform.FillParent();
			blip.label = DeviceUI.Text(blip.rt, "", DeviceFonts.Display, 10, HSCTheme.Ice, TextAnchor.LowerCenter);
			blip.label.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(240f, 18f));
			DeviceUI.Shadow(blip.label, 1.5f);
			RectTransform parent = HSCTheme.AutoPanel(rectTransform3, new RectOffset(20, 20, 16, 16), 6f, HSCTheme.PanelDark, (contractState == ContractState.TargetDown) ? HSCTheme.Amber : HSCTheme.Border, "Signal " + item2.subjectName);
			DeviceUI.Text(parent, item2.subjectName + "   <size=12><color=#" + HSCTheme.HexOf(HSCTheme.Cyan) + ">" + item2.DisplayAlias.ToUpperInvariant() + "</color></size>", DeviceFonts.Display, 19, HSCTheme.Ice, TextAnchor.UpperLeft, wrap: true).Layout(28f);
			DeviceUI.Text(parent, DeviceUI.Track(HSCTheme.StateText(contractState).ToUpperInvariant()), DeviceFonts.Display, 10, HSCTheme.StateColor(contractState), TextAnchor.UpperLeft).Layout(18f);
			blip.row = HSCTheme.Body(parent, "", 18, HSCTheme.Text);
			blip.row.Layout(-1f, -1f, -1f, -1f, 24f);
			RectTransform rectTransform4 = DeviceUI.Rect(parent, "Buttons");
			rectTransform4.Layout(40f);
			DeviceUI.HStack(rectTransform4, 10f).childForceExpandWidth = false;
			bool tracking = Mgr.Tracked == item2;
			BountyDefinition d = item2;
			DeviceUI.Button(rectTransform4, DeviceUI.Track(tracking ? "WAYPOINT ON" : "SET WAYPOINT"), tracking ? HSCTheme.Primary : HSCTheme.Ghost, delegate
			{
				Mgr.Tracked = (tracking ? null : d);
			}, DeviceFonts.Display, 10).Layout(-1f, 190f);
			if (BountyManager.AwaitingTurnIn(item2))
			{
				DeviceUI.Button(rectTransform4, DeviceUI.Track("ROUTE TO POLICE"), HSCTheme.Solid(HSCTheme.Green), delegate
				{
					RouteToStation(null);
				}, DeviceFonts.Display, 10).Layout(-1f, 180f);
			}
			DeviceUI.Button(rectTransform4, DeviceUI.Track("CASE FILE"), HSCTheme.Ghost, delegate
			{
				OpenCase(d);
			}, DeviceFonts.Display, 10).Layout(-1f, 140f);
			_blips.Add(blip);
		}
		if (num2 == 0)
		{
			HSCTheme.Body(rectTransform3, "No active contracts. Accept a warrant on the wanted board and HSC will start tracking the subject.");
			RectTransform rectTransform5 = DeviceUI.Rect(rectTransform3, "Buttons");
			rectTransform5.Layout(46f);
			DeviceUI.HStack(rectTransform5);
			DeviceUI.Button(rectTransform5, DeviceUI.Track("OPEN WANTED BOARD"), HSCTheme.Danger, delegate
			{
				Show(Page.Wanted);
			}, DeviceFonts.Display, 12).Layout(-1f, 280f);
		}
		UpdateTracker();
	}

	private void UpdateTracker()
	{
		if (_radar == null)
		{
			return;
		}
		if (_sweep != null)
		{
			_sweep.localRotation = Quaternion.Euler(0f, 0f, (0f - Time.unscaledTime) * 120f);
		}
		CityPlayerController active = CityPlayerController.Active;
		BountyManager mgr = Mgr;
		if (active == null || mgr == null)
		{
			if (_radarStatus != null)
			{
				_radarStatus.text = DeviceUI.Track("NO SIGNAL");
				_radarStatus.color = HSCTheme.RedText;
			}
			{
				foreach (Blip blip in _blips)
				{
					blip.rt.gameObject.SetActive(value: false);
				}
				return;
			}
		}
		if (_radarStatus != null)
		{
			_radarStatus.text = DeviceUI.Track((_blips.Count > 0) ? "SIGNAL LOCK" : "SCANNING") + "    " + DeviceUI.Track("RANGE " + ((_radarRange >= 1000f) ? "1 KM" : (_radarRange + " M")));
			_radarStatus.color = ((_blips.Count > 0) ? HSCTheme.Green : HSCTheme.Cyan);
		}
		float y = ((active.playerCamera != null) ? active.playerCamera.transform : active.transform).eulerAngles.y;
		Quaternion quaternion = Quaternion.Euler(0f, 0f - y, 0f);
		float num = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 6f);
		foreach (Blip blip2 in _blips)
		{
			if (!mgr.TrackPosition(blip2.def, out Vector3 position, out BountyManager.TrackKind kind))
			{
				blip2.rt.gameObject.SetActive(value: false);
				if (blip2.row != null)
				{
					blip2.row.text = "Signal lost.";
				}
				continue;
			}
			blip2.rt.gameObject.SetActive(value: true);
			Vector3 vector = position - active.transform.position;
			Vector3 vector2 = quaternion * new Vector3(vector.x, 0f, vector.z);
			Vector2 anchoredPosition = new Vector2(vector2.x, vector2.z) * (250f / _radarRange);
			bool flag = anchoredPosition.magnitude > 240f;
			if (flag)
			{
				anchoredPosition = anchoredPosition.normalized * 240f;
			}
			blip2.rt.anchoredPosition = anchoredPosition;
			Color c = ((kind != BountyManager.TrackKind.Subject) ? HSCTheme.Amber : HSCTheme.Red);
			blip2.dot.color = c.Alpha(flag ? 0.55f : num);
			float magnitude = new Vector2(vector.x, vector.z).magnitude;
			string s = kind switch
			{
				BountyManager.TrackKind.Body => "BODY", 
				BountyManager.TrackKind.Station => "POLICE", 
				_ => blip2.def.subjectName.ToUpperInvariant(), 
			};
			blip2.label.text = DeviceUI.Track(s) + "  " + Mathf.RoundToInt(magnitude) + " M";
			if (blip2.row != null)
			{
				string text = Compass(Mathf.Atan2(vector.x, vector.z) * 57.29578f);
				string text2 = ((Mathf.Abs(vector.y) > 4f) ? string.Format("   //   elevation {0}{1} m", (vector.y > 0f) ? "+" : "", Mathf.RoundToInt(vector.y)) : "");
				string text3 = kind switch
				{
					BountyManager.TrackKind.Body => BodyWhere(blip2.def), 
					BountyManager.TrackKind.Station => "You have the body. Nearest police station", 
					_ => "Subject", 
				};
				blip2.row.text = $"{text3}: <color=#{HSCTheme.HexOf(HSCTheme.Ice)}>{Mathf.RoundToInt(magnitude)} m {text}</color>{text2}";
			}
		}
	}

	private static string BodyWhere(BountyDefinition def)
	{
		BountyBody bountyBody = BountyBody.Find(def);
		if (bountyBody == null)
		{
			return "Body";
		}
		switch (bountyBody.Mode)
		{
		case BodyMode.Trunk:
			return "Body in a car's trunk";
		case BodyMode.Carried:
		case BodyMode.Bike:
		{
			string text = ((BountyBody.PlayerName != null) ? BountyBody.PlayerName(bountyBody.Carrier) : null);
			return "Body carried by " + (string.IsNullOrEmpty(text) ? "a crewmate" : text);
		}
		default:
			return "Body on the ground";
		}
	}

	private static string Compass(float degrees)
	{
		string[] obj = new string[8] { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };
		int num = Mathf.RoundToInt((degrees % 360f + 360f) % 360f / 45f) % 8;
		return obj[num];
	}

	public override void OnOpen()
	{
		NetAccounts.EnsureSignedIn();
		_ = BountyManager.Instance;
		Vector2 vector = ((base.Device != null) ? base.Device.AppAreaSize : Vector2.zero);
		_areaWidth = ((vector.x > 400f) ? vector.x : ((base.RunningOn == DeviceKind.Armband) ? 1602f : 1736f));
		BuildHeader();
		_pageHost = DeviceUI.Rect(base.Root, "Page").FillParent(0f, 186f);
		NetAccounts.SessionChanged += OnSession;
		NetAccounts.DataChanged += MarkDirty;
		BountyManager.Changed += MarkDirty;
		if (!string.IsNullOrEmpty(base.LaunchArgument) && Enum.TryParse<Page>(base.LaunchArgument, ignoreCase: true, out var result))
		{
			_page = result;
		}
		else if (base.RunningOn == DeviceKind.Armband && BountyManager.ActiveContractCount > 0)
		{
			_page = Page.Tracker;
		}
		Rebuild();
	}

	public override void OnClose()
	{
		NetAccounts.SessionChanged -= OnSession;
		NetAccounts.DataChanged -= MarkDirty;
		BountyManager.Changed -= MarkDirty;
		CloseModal();
	}

	public override bool OnBack()
	{
		if (_modal != null)
		{
			CloseModal();
			return true;
		}
		if (!NetAccounts.LoggedIn)
		{
			return false;
		}
		if (_page == Page.CaseFile)
		{
			Show(Page.Wanted);
			return true;
		}
		if (_page != Page.Home)
		{
			Show(Page.Home);
			return true;
		}
		return false;
	}

	public override void OnUpdate()
	{
		if (_dirty && _modal == null && !SupportFormBusy)
		{
			_dirty = false;
			Rebuild();
		}
		if (_page == Page.Tracker)
		{
			UpdateTracker();
		}
		UpdateScan();
	}

	private void MarkDirty()
	{
		_dirty = true;
	}

	private void OnSession()
	{
		if (!NetAccounts.LoggedIn)
		{
			_page = Page.Home;
		}
		CloseModal();
		_dirty = false;
		Rebuild();
	}

	public void Show(Page page)
	{
		_page = page;
		CloseModal();
		_dirty = false;
		Rebuild();
	}

	private void OpenCase(BountyDefinition def)
	{
		_case = def;
		Show(Page.CaseFile);
	}

	private void Toast(string msg, Color c)
	{
		base.Device?.Toast(msg, c);
	}

	private void BuildHeader()
	{
		_header = DeviceUI.Rect(base.Root, "Header").TopStrip(0f, 128f);
		DeviceUI.Img(_header, HSCTheme.Cyan.Alpha(0.045f), DeviceUI.GradientV, "Glow").rectTransform.FillParent();
		DeviceUI.Text(_header, DeviceUI.Track("CIVIL PROTECTION // ACTIVE NETWORK"), DeviceFonts.Display, 12, DeviceUI.Hex("#5ea8c9"), TextAnchor.UpperLeft).rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -26f), new Vector2(700f, 20f));
		Text text = DeviceUI.Text(_header, "HSC", DeviceFonts.Heavy, 70, HSCTheme.Title, TextAnchor.UpperCenter);
		text.rectTransform.TopStrip(6f, 86f);
		DeviceUI.AddGlow(text, HSCTheme.Cyan, 1.2f);
		DeviceUI.Text(_header, DeviceUI.Track("HUMAN SYSTEMS CHECK"), DeviceFonts.Display, 16, HSCTheme.Ice, TextAnchor.UpperCenter).rectTransform.TopStrip(90f, 24f);
		DeviceUI.Img(_header, HSCTheme.Cyan.Alpha(0.55f), DeviceUI.GradientH, "Line").rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1100f, 1f));
		_headerRight = DeviceUI.Rect(_header, "Right").Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -14f), new Vector2(380f, 100f));
	}

	private void RefreshHeaderRight()
	{
		DeviceUI.Clear(_headerRight);
		NetAccount current = NetAccounts.Current;
		if (current != null)
		{
			DeviceUI.Text(_headerRight, DeviceUI.Track("HSC ID") + "   <color=#" + HSCTheme.HexOf(HSCTheme.Ice) + ">" + current.username + "</color>", DeviceFonts.Display, 10, HSCTheme.Dim, TextAnchor.UpperRight).rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -18f), new Vector2(380f, 18f));
			DeviceUI.Text(_headerRight, DeviceUI.Track("HUNTER") + "   <color=#" + HSCTheme.HexOf(HSCTheme.Ice) + ">" + current.displayName.ToUpperInvariant() + "</color>", DeviceFonts.Display, 10, HSCTheme.Dim, TextAnchor.UpperRight).rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -42f), new Vector2(380f, 18f));
			DeviceUI.Text(_headerRight, Bank.Format(current.balance), DeviceFonts.Display, 15, HSCTheme.Green, TextAnchor.UpperRight).rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -62f), new Vector2(380f, 22f));
		}
	}

	private void BuildNav()
	{
		if (_nav != null)
		{
			_nav.gameObject.SetActive(value: false);
			UnityEngine.Object.Destroy(_nav.gameObject);
		}
		_nav = DeviceUI.Rect(base.Root, "Nav").TopStrip(128f, 58f);
		DeviceUI.Img(_nav, HSCTheme.BgDeep, null, "Bg").rectTransform.FillParent();
		DeviceUI.Img(_nav, DeviceUI.Hex("#11283a"), null, "Top").rectTransform.TopStrip(0f, 1f);
		Image image = DeviceUI.Img(_nav, DeviceUI.Hex("#11283a"), null, "Bottom");
		image.rectTransform.anchorMin = Vector2.zero;
		image.rectTransform.anchorMax = new Vector2(1f, 0f);
		image.rectTransform.sizeDelta = new Vector2(0f, 1f);
		image.rectTransform.pivot = new Vector2(0.5f, 0f);
		float num = Mathf.Min(232f, (_areaWidth - 120f) / (float)Tabs.Length - 16f);
		RectTransform rectTransform = DeviceUI.Rect(_nav, "Tabs").Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2((float)Tabs.Length * (num + 16f), 40f));
		DeviceUI.HStack(rectTransform, 16f, null, TextAnchor.MiddleCenter).childForceExpandHeight = true;
		Page page = ((_page == Page.CaseFile) ? Page.Wanted : _page);
		for (int i = 0; i < Tabs.Length; i++)
		{
			(Page page, string label) tuple = Tabs[i];
			Page item = tuple.page;
			string item2 = tuple.label;
			bool flag = item == page;
			RectTransform rectTransform2 = DeviceUI.Rect(rectTransform, "Tab " + item2);
			rectTransform2.Layout(-1f, num);
			Image image2;
			if (flag)
			{
				image2 = DeviceUI.Img(rectTransform2, DeviceUI.Hex("#0d2a3d"), DeviceUI.Chamfer, "Fill");
				image2.rectTransform.FillParent();
				DeviceUI.Img(rectTransform2, HSCTheme.Cyan, DeviceUI.ChamferBorder, "Edge").rectTransform.FillParent();
			}
			else
			{
				image2 = DeviceUI.Img(rectTransform2, HSCTheme.BgDeep, null, "Fill");
				image2.rectTransform.FillParent(8f, 0f, 8f);
				DeviceUI.Img(rectTransform2, DeviceUI.Hex("#1f4864"), null, "Line Top").rectTransform.TopStrip(0f, 1f, 8f, 8f);
				DeviceUI.Img(rectTransform2, DeviceUI.Hex("#1f4864"), null, "Line Bottom").rectTransform.TopStrip(39f, 1f, 8f, 8f);
			}
			string text = (i + 1).ToString("00").Replace('0', 'Ø');
			DeviceUI.Text(rectTransform2, "<size=11><color=#" + HSCTheme.HexOf(flag ? HSCTheme.Cyan : HSCTheme.Dim) + ">" + text + "</color></size>   " + item2, DeviceFonts.Display, 14, flag ? HSCTheme.Ice : HSCTheme.Text, TextAnchor.MiddleCenter).rectTransform.FillParent();
			Page p = item;
			DeviceUI.Clickable(rectTransform2, delegate
			{
				Show(p);
			}, image2, image2.color, flag ? DeviceUI.Hex("#123650") : DeviceUI.Hex("#0b1b28"));
		}
	}

	private void Rebuild()
	{
		if (base.Root == null)
		{
			return;
		}
		if (!NetAccounts.LoggedIn && NetAccounts.EnsureSignedIn() != null && NetAccounts.LoggedIn)
		{
			Rebuild();
			return;
		}
		ClearTracker();
		RefreshHeaderRight();
		DeviceUI.Clear(_pageHost);
		_pageHost.FillParent(0f, 186f);
		BuildNav();
		float num = Mathf.Max(44f, (_areaWidth - 1340f) * 0.5f);
		((RectTransform)DeviceUI.Scroll(_pageHost, out var content, 18f, new RectOffset((int)num, (int)num, 26, 46), HSCTheme.CyanDim).transform).FillParent();
		ContentWidth = _areaWidth - num * 2f - 12f;
		switch (_page)
		{
		case Page.Home:
			BuildHome(content);
			break;
		case Page.Wanted:
			BuildWanted(content);
			break;
		case Page.CaseFile:
			if (_case == null)
			{
				BuildWanted(content);
			}
			else
			{
				BuildCaseFile(content, _case);
			}
			break;
		case Page.Contracts:
			BuildContracts(content);
			break;
		case Page.Tracker:
			BuildTracker(content);
			break;
		case Page.Support:
			BuildSupport(content);
			break;
		}
	}

	private void OpenScan(BountyDefinition def)
	{
		CloseModal();
		_modal = DeviceUI.Rect(base.Root, "Scan Modal").FillParent();
		DeviceUI.Img(_modal, new Color(0.01f, 0.02f, 0.035f, 0.96f), null, "Dim", raycast: true).rectTransform.FillParent();
		Image image = DeviceUI.Panel(_modal, HSCTheme.PanelDark, HSCTheme.BorderBright);
		image.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(1240f, 800f));
		Transform transform = image.transform;
		RectTransform rectTransform = DeviceUI.Rect(transform, "Viewer").Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(34f, 0f), new Vector2(580f, 730f));
		DeviceUI.Img(rectTransform, DeviceUI.Hex("#050d15"), null, "Bg").rectTransform.FillParent();
		DeviceUI.Img(rectTransform, HSCTheme.Cyan.Alpha(0.12f), DeviceUI.Glow, "Floor Glow").rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(520f, 120f));
		for (int i = 1; i < 10; i++)
		{
			Image image2 = DeviceUI.Img(rectTransform, HSCTheme.Cyan.Alpha(0.05f), null, "Grid");
			image2.rectTransform.anchorMin = new Vector2(0f, (float)i / 10f);
			image2.rectTransform.anchorMax = new Vector2(1f, (float)i / 10f);
			image2.rectTransform.sizeDelta = new Vector2(0f, 1f);
		}
		_scan = BountyStudio.BeginScan(def);
		_scanImage = DeviceUI.Rect(rectTransform, "Render").gameObject.AddComponent<RawImage>();
		_scanImage.rectTransform.FillParent(10f, 15f, 10f, 15f);
		_scanImage.texture = ((_scan != null) ? _scan.Texture : BountyStudio.Portrait(def));
		_scanImage.raycastTarget = true;
		_scanImage.gameObject.AddComponent<DragArea>().Dragged += delegate(float dx)
		{
			_drag += dx * 0.35f;
		};
		_scanLine = DeviceUI.Img(rectTransform, HSCTheme.Cyan.Alpha(0.7f), DeviceUI.GradientH, "Scan Line").rectTransform;
		_scanLine.anchorMin = new Vector2(0f, 0f);
		_scanLine.anchorMax = new Vector2(1f, 0f);
		_scanLine.sizeDelta = new Vector2(0f, 2f);
		Corners(rectTransform, HSCTheme.Cyan);
		DeviceUI.Text(rectTransform, DeviceUI.Track("BIOMETRIC SCAN // 3D"), DeviceFonts.Display, 11, HSCTheme.Cyan, TextAnchor.UpperLeft).rectTransform.FillParent(22f, 18f);
		DeviceUI.Text(rectTransform, DeviceUI.Track("DRAG TO ROTATE"), DeviceFonts.Display, 10, HSCTheme.Dim, TextAnchor.LowerCenter).rectTransform.FillParent(0f, 0f, 0f, 16f);
		RectTransform rectTransform2 = DeviceUI.Rect(transform, "Info");
		rectTransform2.FillParent(650f, 40f, 40f, 40f);
		DeviceUI.VStack(rectTransform2, 10f).childForceExpandHeight = false;
		HSCTheme.Label(rectTransform2, "WANTED // CASE " + def.caseNumber, HSCTheme.Red);
		DeviceUI.Text(rectTransform2, def.subjectName, DeviceFonts.Display, 34, HSCTheme.Ice, TextAnchor.UpperLeft, wrap: true).Layout(48f);
		DeviceUI.Text(rectTransform2, "ALIAS: " + def.DisplayAlias, DeviceFonts.Display, 13, HSCTheme.Cyan, TextAnchor.UpperLeft).Layout(24f);
		HSCTheme.Divider(rectTransform2);
		Fact(rectTransform2, "MATCH CONFIDENCE", (96.5f + (float)(def.Id.GetHashCode() & 0x1F) / 10f).ToString("0.0") + " %");
		Fact(rectTransform2, "HEIGHT", def.height.ToString("0.00") + " m");
		Fact(rectTransform2, "CLASSIFICATION", def.classification);
		Fact(rectTransform2, "THREAT LEVEL", def.threat.ToString().ToUpperInvariant(), BountyDefinition.ThreatColor(def.threat));
		Fact(rectTransform2, "WANTED BOUNTY", Bank.Format(def.reward), HSCTheme.RedText);
		HSCTheme.Divider(rectTransform2);
		HSCTheme.Label(rectTransform2, "KNOWN ABILITIES").Layout(20f);
		foreach (BountyAbility ability in def.abilities)
		{
			if (!(ability == null))
			{
				DeviceUI.Text(rectTransform2, "<color=#" + HSCTheme.HexOf(ability.color) + ">" + ability.abilityName.ToUpperInvariant() + "</color>", DeviceFonts.Display, 14, HSCTheme.Ice, TextAnchor.UpperLeft).Layout(22f);
			}
		}
		DeviceUI.Rect(rectTransform2, "Spacer").Layout(-1f, -1f, -1f, 1f);
		RectTransform rectTransform3 = DeviceUI.Rect(rectTransform2, "Buttons");
		rectTransform3.Layout(50f);
		DeviceUI.HStack(rectTransform3, 14f);
		DeviceUI.Button(rectTransform3, DeviceUI.Track("OPEN CASE FILE"), HSCTheme.Danger, delegate
		{
			OpenCase(def);
		}, DeviceFonts.Display, 12).Layout(-1f, 260f);
		DeviceUI.Button(rectTransform3, DeviceUI.Track("CLOSE"), HSCTheme.Ghost, CloseModal, DeviceFonts.Display, 12).Layout(-1f, 160f);
	}

	private static void Fact(Transform parent, string label, string value, Color? color = null)
	{
		RectTransform rectTransform = DeviceUI.Rect(parent, label);
		rectTransform.Layout(26f);
		DeviceUI.Text(rectTransform, DeviceUI.Track(label), DeviceFonts.Display, 10, HSCTheme.Dim).rectTransform.FillParent();
		DeviceUI.Text(rectTransform, value, DeviceFonts.BodyBold, 18, color ?? HSCTheme.Ice, TextAnchor.MiddleRight).rectTransform.FillParent();
	}

	private static void Corners(RectTransform rt, Color c)
	{
		for (int i = 0; i < 4; i++)
		{
			Vector2 vector = new Vector2(i % 2, i / 2);
			DeviceUI.Img(rt, c, null, "Corner H").rectTransform.Anchor(vector, vector, Vector2.zero, new Vector2(34f, 2f));
			DeviceUI.Img(rt, c, null, "Corner V").rectTransform.Anchor(vector, vector, Vector2.zero, new Vector2(2f, 34f));
		}
	}

	private void UpdateScan()
	{
		if (_scan != null)
		{
			_scan.Update(24f, _drag);
			_drag = 0f;
			if (_scanLine != null)
			{
				float y = Mathf.PingPong(Time.unscaledTime * 0.35f, 1f);
				_scanLine.anchorMin = new Vector2(0f, y);
				_scanLine.anchorMax = new Vector2(1f, y);
			}
		}
	}

	private void CloseModal()
	{
		_scan?.Dispose();
		_scan = null;
		_scanImage = null;
		_scanLine = null;
		if (_modal != null)
		{
			_modal.gameObject.SetActive(value: false);
			UnityEngine.Object.Destroy(_modal.gameObject);
			_modal = null;
		}
	}
}
