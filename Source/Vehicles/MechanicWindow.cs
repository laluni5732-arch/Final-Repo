using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using Shop;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Vehicles;

public class MechanicWindow : OverlayWindow
{
	private const float W = 1440f;

	private const float H = 820f;

	private const float Pad = 28f;

	private const float HeaderH = 100f;

	private const float BodyY = 116f;

	private const float FooterH = 46f;

	private const float ListW = 380f;

	private const float Gap = 22f;

	private const float PreviewW = 560f;

	private const float SideW = 400f;

	private static readonly Color Ink = new Color(0.03f, 0.035f, 0.05f, 1f);

	private static readonly Color CardBg = new Color(0.045f, 0.058f, 0.085f, 1f);

	private static readonly string[] Tabs = new string[6] { "PAINT", "RIMS", "TINT", "GLOW", "PERF", "REPAIR" };

	private const int PerfTab = 4;

	private const int RepairTab = 5;

	private static MechanicShop _pending;

	private MechanicShop _shop;

	private Color _accent;

	private OwnedCarData _car;

	private CarPaint _paint;

	private RimStyle _rims;

	private int _tint;

	private GlowKit _glow;

	private int _tab;

	private bool _confirm;

	private int _confirmUpgrade = -1;

	private float _confirmT;

	private float _statusT;

	private float _punch;

	private CarPreview _preview;

	private bool _dragging;

	private Vector2 _lastMouse;

	private RectTransform _panel;

	private RectTransform _listContent;

	private RectTransform _tabBody;

	private RawImage _previewImage;

	private Text _account;

	private Text _balance;

	private Text _name;

	private Text _where;

	private Text _summary;

	private Text _price;

	private Text _priceNote;

	private Text _applyLabel;

	private Text _status;

	private Text _empty;

	private Button _signIn;

	private Button _apply;

	private readonly List<(OwnedCarData car, Image frame, Text sub)> _rows = new List<(OwnedCarData, Image, Text)>();

	private readonly List<(Button b, Text t)> _tabButtons = new List<(Button, Text)>();

	private readonly List<(RectTransform fill, RectTransform boost, Text value)> _bars = new List<(RectTransform, RectTransform, Text)>();

	private readonly List<Action> _tabRefresh = new List<Action>();

	public static MechanicWindow Showing => OverlayWindow.Current as MechanicWindow;

	protected override bool InteractCloses => true;

	protected override int SortingOrder => 61;

	public static void Open(MechanicShop shop)
	{
		_pending = shop;
		OverlayWindow.Open<MechanicWindow>();
	}

	protected override void Build(RectTransform screen)
	{
		_shop = _pending;
		_pending = null;
		_accent = ((_shop != null) ? _shop.Accent : HUDTheme.Accent);
		_preview = new CarPreview(1100, 640);
		DeviceUI.Img(screen, new Color(0.01f, 0.015f, 0.03f, 0.84f), null, "Dim", raycast: true).rectTransform.FillParent();
		_panel = HUDTheme.Img("Mechanic", screen, HUDTheme.Panel, HUDTheme.PanelBg, raycast: true).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1440f, 820f));
		HUDTheme.Img("Frame", _panel, HUDTheme.Frame, _accent.WithAlpha(0.4f)).rectTransform.Fill();
		HUDTheme.Img("Top Accent", _panel, null, _accent).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -1f), new Vector2(180f, 3f));
		BuildHeader();
		BuildList();
		BuildPreview();
		BuildSide();
		string text = HUDTheme.Hex(_accent);
		DeviceUI.Text(_panel, "<color=#" + text + ">CLICK</color>  select     <color=#" + text + ">DRAG</color>  turn the car     <color=#" + text + ">" + Keybinds.Name(GameAction.Interact) + "</color> / <color=#" + text + ">ESC</color>  close", DeviceFonts.Body, 17, HUDTheme.TextDim).rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(28f, 6f), new Vector2(800f, 36f));
		DeviceUI.Text(_panel, "Cars out in the city: park them here  //  stored cars: towed over from the garage", DeviceFonts.Body, 16, HUDTheme.TextDim.WithAlpha(0.8f), TextAnchor.MiddleRight).rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 6f), new Vector2(760f, 36f));
		NetAccounts.DataChanged += OnAccountChanged;
		NetAccounts.SessionChanged += OnAccountChanged;
		OwnedCarData ownedCarData = ((_shop != null) ? _shop.CarInBay() : null);
		if (ownedCarData == null && OwnedCars.Count > 0)
		{
			ownedCarData = OwnedCars.All[0];
		}
		SelectCar(ownedCarData);
		SelectTab((ownedCarData != null && RepairPrice(ownedCarData) > 0) ? 5 : 0);
		RefreshHeader();
	}

	protected override void OnClosing()
	{
		NetAccounts.DataChanged -= OnAccountChanged;
		NetAccounts.SessionChanged -= OnAccountChanged;
		_preview?.Dispose();
		_preview = null;
	}

	private void OnAccountChanged()
	{
		if (!base.Closing)
		{
			RefreshHeader();
			RefreshAll();
		}
	}

	private void BuildHeader()
	{
		Image image = HUDTheme.Img("Badge", _panel, HUDTheme.Panel, _accent.WithAlpha(0.14f));
		image.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -20f), new Vector2(58f, 58f));
		HUDTheme.Img("Badge Frame", image.transform, HUDTheme.Frame, _accent.WithAlpha(0.85f)).rectTransform.Fill();
		HUDTheme.Img("Car", image.transform, Minimap.IconSprite(MinimapIcon.Car), _accent).rectTransform.Fill(9f);
		Text text = DeviceUI.Text(_panel, ((_shop != null) ? _shop.DisplayName : "Mechanic").ToUpperInvariant(), DeviceFonts.Heavy, 30, HUDTheme.TextMain, TextAnchor.UpperLeft);
		text.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(104f, -16f), new Vector2(820f, 40f));
		DeviceUI.AddGlow(text, _accent, 0.45f);
		string text2 = ((_shop != null) ? _shop.MechanicName : "Mechanic");
		DeviceUI.Text(_panel, "<color=#" + HUDTheme.Hex(_accent) + ">" + text2 + "</color>  //  " + ((_shop != null) ? _shop.Tagline : ""), DeviceFonts.Body, 18, HUDTheme.TextDim, TextAnchor.UpperLeft).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(106f, -58f), new Vector2(920f, 26f));
		_account = DeviceUI.Text(_panel, "", DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperRight);
		_account.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -22f), new Vector2(440f, 18f));
		_balance = DeviceUI.Text(_panel, "", DeviceFonts.Heavy, 30, _accent, TextAnchor.UpperRight);
		_balance.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-28f, -62f), new Vector2(440f, 40f));
		_signIn = DeviceUI.Button(_panel, DeviceUI.Track("SIGN IN"), ButtonLook.Outline(_accent, HUDTheme.PanelBg), delegate
		{
			Close();
			Armband.Open("Bank");
		}, DeviceFonts.Display, 12);
		((RectTransform)_signIn.transform).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -46f), new Vector2(150f, 34f));
		HUDTheme.Img("Divider", _panel, null, new Color(1f, 1f, 1f, 0.08f)).rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(1384f, 1f));
	}

	private void BuildList()
	{
		float y = 658f;
		RectTransform parent = DeviceUI.Rect(_panel, "Cars").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -116f), new Vector2(380f, y));
		DeviceUI.Text(parent, DeviceUI.Track("YOUR CARS"), DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperLeft).rectTransform.TopStrip(0f, 18f);
		ScrollRect scrollRect = DeviceUI.Scroll(DeviceUI.Rect(parent, "List").FillParent(0f, 26f), out _listContent, 8f, new RectOffset(0, 6, 0, 8), _accent.WithAlpha(0.6f));
		((RectTransform)scrollRect.transform).FillParent();
		scrollRect.scrollSensitivity = 28f;
		foreach (OwnedCarData item in OwnedCars.All)
		{
			RectTransform rectTransform = DeviceUI.Rect(_listContent, "Row " + item.plate);
			rectTransform.Layout(74f);
			Image image = HUDTheme.Img("Bg", rectTransform, HUDTheme.Panel, HUDTheme.SlotBg);
			image.rectTransform.Fill();
			Image image2 = HUDTheme.Img("Selected", rectTransform, HUDTheme.Frame, _accent);
			image2.rectTransform.Fill();
			image2.enabled = false;
			DeviceUI.Img(rectTransform, item.Paint.Swatch, DeviceUI.Circle, "Paint").rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(26f, 26f));
			DeviceUI.Text(rectTransform, item.DisplayName, DeviceFonts.BodyBold, 21, HUDTheme.TextMain, TextAnchor.UpperLeft).rectTransform.FillParent(58f, 9f, 12f);
			Text text = DeviceUI.Text(rectTransform, "", DeviceFonts.Body, 15, HUDTheme.TextDim, TextAnchor.UpperLeft);
			text.rectTransform.FillParent(58f, 40f, 12f);
			OwnedCarData car = item;
			DeviceUI.Clickable(rectTransform, delegate
			{
				SelectCar(car);
			}, image, HUDTheme.SlotBg, HUDTheme.SlotBgHover);
			_rows.Add((item, image2, text));
		}
		_empty = DeviceUI.Text(parent, "You don't own a car yet.\nBuy one at a car dealership (on your map), then bring it here.", DeviceFonts.Body, 18, HUDTheme.TextDim, TextAnchor.UpperLeft, wrap: true);
		_empty.rectTransform.TopStrip(40f, 80f);
		_empty.gameObject.SetActive(OwnedCars.Count == 0);
	}

	private void BuildPreview()
	{
		float num = 430f;
		RectTransform parent = HUDTheme.Img("Preview", _panel, HUDTheme.Panel, new Color(0.02f, 0.03f, 0.05f, 1f)).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num, -116f), new Vector2(560f, 326f));
		_previewImage = HUDTheme.Rect("Render", parent).Fill(2f).gameObject.AddComponent<RawImage>();
		_previewImage.texture = _preview.Texture;
		_previewImage.raycastTarget = true;
		HUDTheme.Img("Frame", parent, HUDTheme.Frame, _accent.WithAlpha(0.35f)).rectTransform.Fill();
		_name = DeviceUI.Text(_panel, "", DeviceFonts.Heavy, 26, Color.white, TextAnchor.UpperLeft);
		_name.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num, -454f), new Vector2(560f, 36f));
		DeviceUI.AddGlow(_name, _accent, 0.4f);
		_where = DeviceUI.Text(_panel, "", DeviceFonts.Display, 11, _accent, TextAnchor.UpperLeft);
		_where.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num, -492f), new Vector2(560f, 18f));
		string[] array = new string[4] { "TOP SPEED", "ACCELERATION", "GRIP", "BRAKING" };
		for (int i = 0; i < array.Length; i++)
		{
			float num2 = -528f - (float)i * 30f;
			DeviceUI.Text(_panel, DeviceUI.Track(array[i]), DeviceFonts.Display, 10, HUDTheme.TextDim).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num, num2), new Vector2(170f, 20f));
			Image image = DeviceUI.Img(_panel, HUDTheme.TrackBg, null, "Track");
			image.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num + 170f, num2 - 6f), new Vector2(300f, 8f));
			RectTransform rectTransform = DeviceUI.Img(image.rectTransform, HUDTheme.Heal, null, "Upgrade").rectTransform;
			rectTransform.anchorMin = Vector2.zero;
			rectTransform.anchorMax = new Vector2(0f, 1f);
			Vector2 offsetMin = (rectTransform.offsetMax = Vector2.zero);
			rectTransform.offsetMin = offsetMin;
			RectTransform rectTransform2 = DeviceUI.Img(image.rectTransform, _accent, null, "Fill").rectTransform;
			rectTransform2.anchorMin = Vector2.zero;
			rectTransform2.anchorMax = new Vector2(0f, 1f);
			offsetMin = (rectTransform2.offsetMax = Vector2.zero);
			rectTransform2.offsetMin = offsetMin;
			Text text = DeviceUI.Text(_panel, "", DeviceFonts.BodyBold, 16, HUDTheme.TextMain, TextAnchor.MiddleRight);
			text.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num + 560f - 80f, num2), new Vector2(80f, 20f));
			_bars.Add((rectTransform2, rectTransform, text));
		}
		_summary = DeviceUI.Text(_panel, "", DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.UpperLeft, wrap: true);
		_summary.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num, -652f), new Vector2(560f, 46f));
	}

	private void BuildSide()
	{
		float x = 1012f;
		float y = 658f;
		RectTransform parent = HUDTheme.Img("Work", _panel, HUDTheme.Panel, CardBg).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -116f), new Vector2(400f, y));
		HUDTheme.Img("Frame", parent, HUDTheme.Frame, Color.white.WithAlpha(0.07f)).rectTransform.Fill();
		float num = (364f - (float)(Tabs.Length - 1) * 5f) / (float)Tabs.Length;
		for (int i = 0; i < Tabs.Length; i++)
		{
			int index = i;
			Button button = DeviceUI.Button(parent, DeviceUI.Track(Tabs[i]), ButtonLook.Outline(_accent, CardBg), delegate
			{
				SelectTab(index);
			}, DeviceFonts.Display, 9);
			((RectTransform)button.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f + (float)i * (num + 5f), -16f), new Vector2(num, 32f));
			Text componentInChildren = button.GetComponentInChildren<Text>();
			if (componentInChildren != null)
			{
				componentInChildren.horizontalOverflow = HorizontalWrapMode.Overflow;
			}
			_tabButtons.Add((button, componentInChildren));
		}
		_tabBody = DeviceUI.Rect(parent, "Tab").FillParent(18f, 62f, 18f, 222f);
		HUDTheme.Img("Divider", parent, null, new Color(1f, 1f, 1f, 0.07f)).rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 210f), new Vector2(364f, 1f));
		DeviceUI.Text(parent, DeviceUI.Track("COST"), DeviceFonts.Display, 12, HUDTheme.TextDim).rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(18f, 160f), new Vector2(140f, 40f));
		_price = DeviceUI.Text(parent, "", DeviceFonts.Heavy, 28, _accent, TextAnchor.MiddleRight);
		_price.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 160f), new Vector2(280f, 40f));
		_priceNote = DeviceUI.Text(parent, "", DeviceFonts.Body, 15, HUDTheme.TextDim, TextAnchor.MiddleRight);
		_priceNote.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 134f), new Vector2(364f, 24f));
		_apply = DeviceUI.Button(parent, "", ButtonLook.Solid(_accent, Ink), OnApply, DeviceFonts.Display, 15, "Apply");
		((RectTransform)_apply.transform).Place(Vector2.zero, Vector2.zero, new Vector2(18f, 72f), new Vector2(364f, 54f));
		_applyLabel = _apply.GetComponentInChildren<Text>();
		_status = DeviceUI.Text(parent, "", DeviceFonts.Body, 16, HUDTheme.Heal, TextAnchor.MiddleCenter, wrap: true);
		_status.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(18f, 8f), new Vector2(364f, 60f));
	}

	private void SelectTab(int i)
	{
		_tab = Mathf.Clamp(i, 0, Tabs.Length - 1);
		_confirm = false;
		_confirmUpgrade = -1;
		for (int num = _tabBody.childCount - 1; num >= 0; num--)
		{
			UnityEngine.Object.Destroy(_tabBody.GetChild(num).gameObject);
		}
		_tabRefresh.Clear();
		switch (_tab)
		{
		case 0:
			BuildPaintTab();
			break;
		case 1:
			BuildRimsTab();
			break;
		case 2:
			BuildTintTab();
			break;
		case 3:
			BuildGlowTab();
			break;
		case 4:
			BuildPerfTab();
			break;
		default:
			BuildRepairTab();
			break;
		}
		RefreshAll();
	}

	private static long RepairPrice(OwnedCarData c)
	{
		if (c == null)
		{
			return 0L;
		}
		float num = OwnedCars.DamageOf(c);
		if (num < 0.5f)
		{
			return 0L;
		}
		CarModelInfo carModelInfo = c.Info ?? CarCatalog.Models[0];
		return ShopService.Discounted(CarDamage.RepairCost(100f - num, carModelInfo.price));
	}

	private void BuildRepairTab()
	{
		Caption("CONDITION", 0f);
		Image image = DeviceUI.Img(_tabBody, HUDTheme.TrackBg, null, "Health Track");
		image.rectTransform.TopStrip(24f, 14f);
		RectTransform fill = DeviceUI.Img(image.rectTransform, HUDTheme.Heal, null, "Health").rectTransform;
		fill.anchorMin = Vector2.zero;
		fill.anchorMax = new Vector2(1f, 1f);
		RectTransform rectTransform = fill;
		Vector2 offsetMin = (fill.offsetMax = Vector2.zero);
		rectTransform.offsetMin = offsetMin;
		Image fillImg = fill.GetComponent<Image>();
		Text state = Line(48f, 20);
		Text what = DeviceUI.Text(_tabBody, "", DeviceFonts.Body, 15, HUDTheme.TextDim, TextAnchor.UpperLeft, wrap: true);
		what.rectTransform.TopStrip(80f, 64f);
		Text price = Line(156f, 17);
		_tabRefresh.Add(delegate
		{
			if (_car == null)
			{
				state.text = "";
				what.text = "";
				price.text = "";
				fill.anchorMax = new Vector2(0f, 1f);
			}
			else
			{
				float num = 100f - OwnedCars.DamageOf(_car);
				CarDamage.Condition condition = CarDamage.Classify(num);
				Color color = condition switch
				{
					CarDamage.Condition.Damaged => HUDTheme.Warn, 
					CarDamage.Condition.Fine => HUDTheme.Heal, 
					_ => HUDTheme.Hot, 
				};
				fill.anchorMax = new Vector2(Mathf.Clamp01(num / 100f), 1f);
				if (fillImg != null)
				{
					fillImg.color = color;
				}
				state.text = Mathf.CeilToInt(num) + "%  //  " + ((condition == CarDamage.Condition.Broken) ? "BROKEN DOWN" : condition.ToString().ToUpperInvariant());
				state.color = color;
				Text text = what;
				text.text = condition switch
				{
					CarDamage.Condition.Fine => (num >= 99.5f) ? "Not a scratch on it." : "A few scuffs. Runs perfectly.", 
					CarDamage.Condition.Damaged => "Dented and smoking a little: down on power and top speed.", 
					CarDamage.Condition.Critical => "Engine failing: half power, coughing, and it gets worse the more you drive it.", 
					_ => "Broken down: it won't drive until it's fixed.", 
				};
				long num2 = RepairPrice(_car);
				price.text = ((num2 > 0) ? ("Full repair: bodywork, engine and all  //  " + Bank.Format(num2)) : "Nothing to fix.");
			}
		});
	}

	private void OnRepair()
	{
		if (_car == null)
		{
			return;
		}
		if (NetAccounts.EnsureSignedIn() == null)
		{
			Close();
			Armband.Open("Bank");
			return;
		}
		long num = RepairPrice(_car);
		if (num <= 0)
		{
			SetStatus("Nothing to fix: it runs like new.", HUDTheme.TextDim);
			return;
		}
		if (!WorkOk(out var why))
		{
			SetStatus(why, HUDTheme.Hot);
			DeviceSounds.Deny();
			return;
		}
		if (!_confirm)
		{
			_confirm = true;
			_confirmT = 4f;
			RefreshAll();
			return;
		}
		_confirm = false;
		if (!Pay(num, ((_shop != null) ? _shop.DisplayName : "Mechanic") + ": " + _car.DisplayName + " repair"))
		{
			RefreshAll();
			return;
		}
		OwnedCars.SetDamage(_car, 0f);
		SetStatus("Fixed. Your " + _car.DisplayName + " runs like new.", HUDTheme.Heal);
		HUDMessages.Show("CAR REPAIRED  " + _car.DisplayName.ToUpperInvariant(), HUDTheme.Heal);
		RefreshHeader();
		RefreshAll();
	}

	private void Caption(string text, float y)
	{
		DeviceUI.Text(_tabBody, DeviceUI.Track(text), DeviceFonts.Display, 10, HUDTheme.TextDim, TextAnchor.UpperLeft).rectTransform.TopStrip(y, 16f);
	}

	private void Chips(float y, int count, Func<int, Color> color, Func<int, string> label, Action<int> pick, Func<int, bool> isOn)
	{
		int num = 4;
		float num2 = (364f - (float)(num - 1) * 8f) / (float)num;
		List<Image> rings = new List<Image>();
		for (int i = 0; i < count; i++)
		{
			int index = i;
			RectTransform rectTransform = DeviceUI.Rect(_tabBody, "Chip " + i).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2((float)(i % num) * (num2 + 8f), 0f - y - (float)(i / num) * 48f), new Vector2(num2, 40f));
			DeviceUI.Img(rectTransform, color(i), DeviceUI.Chamfer, "Chip").rectTransform.FillParent(3f, 3f, 3f, 3f);
			string text = label?.Invoke(i);
			if (!string.IsNullOrEmpty(text))
			{
				DeviceUI.Text(rectTransform, text, DeviceFonts.Display, 9, Color.white, TextAnchor.MiddleCenter).rectTransform.FillParent();
			}
			Image image = DeviceUI.Img(rectTransform, Color.white, DeviceUI.ChamferBorder, "Ring");
			image.rectTransform.FillParent();
			rings.Add(image);
			DeviceUI.Clickable(rectTransform, delegate
			{
				pick(index);
			});
		}
		_tabRefresh.Add(delegate
		{
			for (int j = 0; j < rings.Count; j++)
			{
				rings[j].color = (isOn(j) ? Color.white : new Color(1f, 1f, 1f, 0.12f));
			}
		});
	}

	private Text Line(float y, int size = 18, Color? color = null)
	{
		Text text = DeviceUI.Text(_tabBody, "", DeviceFonts.BodyBold, size, color ?? HUDTheme.TextMain, TextAnchor.UpperLeft, wrap: true);
		text.rectTransform.TopStrip(y, (float)size + 10f);
		return text;
	}

	private void BuildPaintTab()
	{
		Caption("RESPRAY  //  " + Bank.Format(ShopService.Discounted(1800L)), 0f);
		Chips(22f, CarCatalog.Paints.Length, (int i) => CarCatalog.Paints[i].Swatch, null, delegate(int i)
		{
			_paint = CarCatalog.Paints[i];
			Changed();
		}, (int i) => CarCatalog.Paints[i] == _paint);
		Text name = Line(22f + (float)((CarCatalog.Paints.Length + 3) / 4) * 48f + 6f);
		_tabRefresh.Add(delegate
		{
			name.text = ((_paint != null) ? _paint.name : "");
		});
	}

	private void BuildRimsTab()
	{
		Caption("RIMS", 0f);
		Chips(22f, CarMods.Rims.Length, (int i) => CarMods.Rims[i].Swatch, null, delegate(int i)
		{
			_rims = CarMods.Rims[i];
			Changed();
		}, (int i) => CarMods.Rims[i] == _rims);
		Text name = Line(22f + (float)((CarMods.Rims.Length + 3) / 4) * 48f + 6f);
		_tabRefresh.Add(delegate
		{
			name.text = ((_rims != null) ? (_rims.name + ((_rims.price > 0) ? ("  //  " + Bank.Format(ShopService.Discounted(_rims.price))) : "")) : "");
		});
	}

	private void BuildTintTab()
	{
		Caption("WINDOW TINT", 0f);
		List<(Button b, int i)> buttons = new List<(Button, int)>();
		for (int i = 0; i < CarMods.Tints.Length; i++)
		{
			int index = i;
			(string, float, long) tuple = CarMods.Tints[i];
			string label = DeviceUI.Track(tuple.Item1.ToUpperInvariant()) + ((tuple.Item3 > 0) ? ("   " + Bank.Format(ShopService.Discounted(tuple.Item3))) : "");
			Button button = DeviceUI.Button(_tabBody, label, ButtonLook.Outline(_accent, CardBg), delegate
			{
				_tint = index;
				Changed();
			}, DeviceFonts.Display, 11);
			((RectTransform)button.transform).TopStrip(24f + (float)i * 42f, 34f);
			buttons.Add((button, i));
		}
		_tabRefresh.Add(delegate
		{
			foreach (var (b, num) in buttons)
			{
				Style(b, (num == _tint) ? ButtonLook.Solid(_accent, Ink) : ButtonLook.Outline(_accent, CardBg));
			}
		});
	}

	private void BuildGlowTab()
	{
		Caption("UNDERGLOW  //  " + Bank.Format(ShopService.Discounted(CarMods.Glows[1].price)), 0f);
		Chips(22f, CarMods.Glows.Length, (int i) => (i != 0) ? CarMods.Glows[i].color : new Color(0.08f, 0.09f, 0.11f), (int i) => (i != 0) ? null : "NONE", delegate(int i)
		{
			_glow = CarMods.Glows[i];
			Changed();
		}, (int i) => CarMods.Glows[i] == _glow);
		Text name = Line(22f + (float)((CarMods.Glows.Length + 3) / 4) * 48f + 6f);
		_tabRefresh.Add(delegate
		{
			name.text = ((_glow != null) ? _glow.name : "");
		});
	}

	private void BuildPerfTab()
	{
		for (int i = 0; i < CarMods.Upgrades.Length; i++)
		{
			int index = i;
			(string name, string what, string[] parts, long[] prices) u = CarMods.Upgrades[i];
			float num = (float)i * 66f;
			DeviceUI.Text(_tabBody, DeviceUI.Track(u.name), DeviceFonts.Display, 11, _accent, TextAnchor.UpperLeft).rectTransform.TopStrip(num, 16f);
			Text cur = DeviceUI.Text(_tabBody, "", DeviceFonts.BodyBold, 17, HUDTheme.TextMain, TextAnchor.UpperLeft);
			cur.rectTransform.TopStrip(num + 18f, 22f, 0f, 160f);
			DeviceUI.Text(_tabBody, u.what, DeviceFonts.Body, 14, HUDTheme.TextDim, TextAnchor.UpperLeft).rectTransform.TopStrip(num + 40f, 20f, 0f, 160f);
			Button b = DeviceUI.Button(_tabBody, "", ButtonLook.Outline(_accent, CardBg), delegate
			{
				OnUpgrade(index);
			}, DeviceFonts.Display, 10);
			((RectTransform)b.transform).Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f - num - 16f), new Vector2(150f, 40f));
			Text bl = b.GetComponentInChildren<Text>();
			bl.horizontalOverflow = HorizontalWrapMode.Wrap;
			_tabRefresh.Add(delegate
			{
				int num2 = CarMods.Level(_car, (CarUpgrade)index);
				cur.text = ((_car == null) ? "" : (u.parts[num2] + "  <color=#" + HUDTheme.Hex(HUDTheme.TextDim) + ">(" + num2 + "/" + 3 + ")</color>"));
				bool flag = num2 >= 3;
				long num3 = (flag ? 0 : ShopService.Discounted(u.prices[num2 + 1]));
				NetAccount current = NetAccounts.Current;
				string why;
				bool flag2 = _car != null && !flag && WorkOk(out why) && (current == null || current.balance >= num3);
				if (flag)
				{
					bl.text = DeviceUI.Track("MAXED");
				}
				else if (_confirmUpgrade == index)
				{
					bl.text = DeviceUI.Track("CONFIRM") + "\n" + Bank.Format(num3);
				}
				else
				{
					bl.text = DeviceUI.Track(u.parts[num2 + 1].ToUpperInvariant()) + "\n" + Bank.Format(num3);
				}
				Style(b, flag ? ButtonLook.Outline(HUDTheme.TextDim, CardBg) : ((_confirmUpgrade == index) ? ButtonLook.Solid(HUDTheme.Heal, Ink) : (flag2 ? ButtonLook.Solid(_accent, Ink) : ButtonLook.Outline(HUDTheme.Hot, CardBg))));
				b.interactable = !flag && _car != null;
			});
		}
	}

	private void SelectCar(OwnedCarData c)
	{
		_car = c;
		_confirm = false;
		_confirmUpgrade = -1;
		if (c != null)
		{
			_paint = c.Paint;
			_rims = CarMods.Rim(c.rims);
			_tint = CarMods.TintIndex(c.tint);
			_glow = CarMods.Glow(c.underglow);
		}
		if (_status != null)
		{
			_status.text = "";
		}
		Changed();
	}

	private void Changed()
	{
		_confirm = false;
		if (_car != null)
		{
			CarModelInfo carModelInfo = _car.Info ?? CarCatalog.Models[0];
			_preview?.Show(carModelInfo.kind, _paint.Material, _rims.Material, CityRuntimeMaterials.TintedGlass(CarMods.Tints[_tint].opacity), _glow);
		}
		RefreshAll();
	}

	private long PendingCost(out int changes)
	{
		changes = 0;
		if (_car == null)
		{
			return 0L;
		}
		long num = 0L;
		if (_paint != null && _paint.id != _car.paint)
		{
			num += 1800;
			changes++;
		}
		if (_rims != null && _rims != CarMods.Rim(_car.rims))
		{
			num += _rims.price;
			changes++;
		}
		if (_tint != CarMods.TintIndex(_car.tint))
		{
			num += CarMods.Tints[_tint].price;
			changes++;
		}
		if (_glow != null && _glow != CarMods.Glow(_car.underglow))
		{
			num += _glow.price;
			changes++;
		}
		return ShopService.Discounted(num);
	}

	private bool WorkOk(out string why)
	{
		why = null;
		if (_car == null)
		{
			why = "Pick a car.";
			return false;
		}
		if (!(_shop == null))
		{
			return _shop.CanWorkOn(_car, out why);
		}
		return true;
	}

	private bool Pay(long amount, string memo)
	{
		NetAccount current = NetAccounts.Current;
		if (current == null)
		{
			Close();
			Armband.Open("Bank");
			return false;
		}
		if (amount <= 0)
		{
			return true;
		}
		if (current.balance < amount)
		{
			SetStatus("Insufficient funds: you need " + Bank.Format(amount - current.balance) + " more.", HUDTheme.Hot);
			DeviceSounds.Deny();
			return false;
		}
		if (!Bank.TryWithdraw(current, amount, memo, out var error))
		{
			SetStatus(string.IsNullOrEmpty(error) ? "Card declined." : error, HUDTheme.Hot);
			DeviceSounds.Deny();
			return false;
		}
		NetAccounts.MarkChanged();
		DeviceSounds.Cash();
		_punch = 1f;
		return true;
	}

	private void OnApply()
	{
		if (_car == null)
		{
			return;
		}
		if (_tab == 5)
		{
			OnRepair();
			return;
		}
		if (NetAccounts.EnsureSignedIn() == null)
		{
			Close();
			Armband.Open("Bank");
			return;
		}
		int changes;
		long amount = PendingCost(out changes);
		if (changes == 0)
		{
			SetStatus("Nothing to change: pick a new paint, rims, tint or glow.", HUDTheme.TextDim);
			return;
		}
		if (!WorkOk(out var why))
		{
			SetStatus(why, HUDTheme.Hot);
			DeviceSounds.Deny();
			return;
		}
		if (!_confirm)
		{
			_confirm = true;
			_confirmT = 4f;
			RefreshAll();
			return;
		}
		_confirm = false;
		if (!Pay(amount, ((_shop != null) ? _shop.DisplayName : "Mechanic") + ": " + _car.DisplayName + " restyle"))
		{
			RefreshAll();
			return;
		}
		_car.paint = _paint.id;
		_car.rims = ((_rims.id == "stock") ? "" : _rims.id);
		_car.tint = _tint;
		_car.underglow = _glow.id ?? "";
		OwnedCars.Refit(_car);
		SetStatus("Done. Your " + _car.DisplayName + " looks the part.", HUDTheme.Heal);
		HUDMessages.Show("CAR RESTYLED  " + _car.DisplayName.ToUpperInvariant(), HUDTheme.Heal);
		RefreshHeader();
		RefreshAll();
	}

	private void OnUpgrade(int index)
	{
		if (_car == null)
		{
			return;
		}
		if (NetAccounts.EnsureSignedIn() == null)
		{
			Close();
			Armband.Open("Bank");
			return;
		}
		(string, string, string[], long[]) tuple = CarMods.Upgrades[index];
		int num = CarMods.Level(_car, (CarUpgrade)index);
		if (num >= 3)
		{
			return;
		}
		if (!WorkOk(out var why))
		{
			SetStatus(why, HUDTheme.Hot);
			DeviceSounds.Deny();
			return;
		}
		if (_confirmUpgrade != index)
		{
			_confirmUpgrade = index;
			_confirmT = 4f;
			RefreshAll();
			return;
		}
		_confirmUpgrade = -1;
		long amount = ShopService.Discounted(tuple.Item4[num + 1]);
		if (!Pay(amount, ((_shop != null) ? _shop.DisplayName : "Mechanic") + ": " + tuple.Item3[num + 1] + " (" + _car.DisplayName + ")"))
		{
			RefreshAll();
			return;
		}
		CarMods.SetLevel(_car, (CarUpgrade)index, num + 1);
		OwnedCars.Refit(_car);
		SetStatus(tuple.Item3[num + 1] + " installed.", HUDTheme.Heal);
		HUDMessages.Show(tuple.Item1 + " UPGRADED  " + tuple.Item3[num + 1].ToUpperInvariant(), HUDTheme.Heal);
		RefreshHeader();
		RefreshAll();
	}

	private void SetStatus(string msg, Color c)
	{
		if (!(_status == null))
		{
			_status.text = msg;
			_status.color = c;
			_statusT = 7f;
		}
	}

	protected override void Update()
	{
		base.Update();
		if (base.Closing)
		{
			return;
		}
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		_panel.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, base.Fade);
		float drag = 0f;
		Mouse current = Mouse.current;
		if (current != null)
		{
			Vector2 vector = current.position.ReadValue();
			if (current.leftButton.wasPressedThisFrame && RectTransformUtility.RectangleContainsScreenPoint(_previewImage.rectTransform, vector, null))
			{
				_dragging = true;
				_lastMouse = vector;
			}
			if (!current.leftButton.isPressed)
			{
				_dragging = false;
			}
			if (_dragging)
			{
				drag = (vector.x - _lastMouse.x) * -0.35f;
				_lastMouse = vector;
			}
		}
		_preview?.Update(_dragging ? 0f : 14f, drag);
		if ((_confirm || _confirmUpgrade >= 0) && (_confirmT -= unscaledDeltaTime) <= 0f)
		{
			_confirm = false;
			_confirmUpgrade = -1;
			RefreshAll();
		}
		_punch = Mathf.MoveTowards(_punch, 0f, unscaledDeltaTime * 4f);
		_balance.rectTransform.localScale = Vector3.one * (1f + 0.12f * _punch);
		if (_statusT > 0f)
		{
			_statusT -= unscaledDeltaTime;
			Color color = _status.color;
			color.a = Mathf.Clamp01(_statusT / 0.6f);
			_status.color = color;
		}
	}

	private void RefreshHeader()
	{
		NetAccount netAccount = NetAccounts.EnsureSignedIn();
		bool flag = netAccount != null;
		_account.text = DeviceUI.Track("VaultLine".ToUpperInvariant() + (flag ? ("  //  HSC ID " + netAccount.username.ToUpperInvariant()) : "  //  NOT SIGNED IN"));
		_account.color = (flag ? HUDTheme.TextDim : HUDTheme.Hot);
		_balance.gameObject.SetActive(flag);
		_signIn.gameObject.SetActive(!flag);
		if (flag)
		{
			_balance.text = Bank.Format(netAccount.balance);
		}
	}

	private void RefreshAll()
	{
		if (_name == null)
		{
			return;
		}
		foreach (var row in _rows)
		{
			OwnedCarData item = row.car;
			Image item2 = row.frame;
			Text item3 = row.sub;
			item2.enabled = item == _car;
			CityVehicle cityVehicle = OwnedCars.VehicleOf(item);
			string text = ((item.stored || cityVehicle == null) ? "In storage" : ((_shop != null && (cityVehicle.transform.position - _shop.BayCenter).sqrMagnitude < 1225f) ? "Here" : "Out in the city"));
			int num = item.engine + item.turbo + item.tires + item.brakes;
			float num2 = 100f - OwnedCars.DamageOf(item);
			string text2 = ((num2 < 99.5f) ? ("  //  <color=#" + HUDTheme.Hex((num2 < 25f) ? HUDTheme.Hot : HUDTheme.Warn) + ">" + Mathf.CeilToInt(num2) + "%</color>") : "");
			item3.text = item.plate + "  //  " + text + ((num > 0) ? ("  //  +" + num + " upgrades") : "") + text2;
		}
		OwnedCarData car = _car;
		if (car == null)
		{
			_name.text = "NO CAR";
			_where.text = "";
			_summary.text = "";
			foreach (var bar in _bars)
			{
				bar.fill.anchorMax = new Vector2(0f, 1f);
				bar.boost.anchorMax = new Vector2(0f, 1f);
				bar.value.text = "";
			}
		}
		else
		{
			CarModelInfo carModelInfo = car.Info ?? CarCatalog.Models[0];
			_name.text = carModelInfo.name.ToUpperInvariant();
			string why;
			bool flag = WorkOk(out why);
			_where.text = DeviceUI.Track(car.plate + "  //  " + (car.stored ? "TOWED FROM STORAGE" : (flag ? "IN THE BAY" : "NOT HERE")));
			_where.color = (flag ? _accent : HUDTheme.Hot);
			float[] array = new float[4] { carModelInfo.speedRating, carModelInfo.accelRating, carModelInfo.handlingRating, 0.5f };
			float[] array2 = new float[4]
			{
				CarMods.TopSpeedMul(car.turbo),
				CarMods.PowerMul(car.engine),
				CarMods.GripMul(car.tires),
				CarMods.BrakeMul(car.brakes)
			};
			for (int i = 0; i < _bars.Count; i++)
			{
				float num3 = Mathf.Clamp01(array[i]);
				float x = Mathf.Clamp01(array[i] * (1f + (array2[i] - 1f) * 2.2f));
				_bars[i].fill.anchorMax = new Vector2(num3, 1f);
				_bars[i].boost.anchorMax = new Vector2(x, 1f);
				_bars[i].value.text = ((array2[i] > 1.001f) ? ("+" + Mathf.RoundToInt((array2[i] - 1f) * 100f) + "%") : (Mathf.RoundToInt(num3 * 10f) + " / 10"));
			}
			_summary.text = (flag ? (_paint.name + "  //  " + _rims.name + " rims  //  " + CarMods.Tints[_tint].name + " tint  //  " + ((_glow == null || string.IsNullOrEmpty(_glow.id)) ? "no underglow" : (_glow.name + " glow"))) : why);
			_summary.color = (flag ? HUDTheme.TextDim : HUDTheme.Hot);
		}
		for (int j = 0; j < _tabButtons.Count; j++)
		{
			Style(_tabButtons[j].b, (j == _tab) ? ButtonLook.Solid(_accent, Ink) : ButtonLook.Outline(_accent, CardBg));
		}
		foreach (Action item4 in _tabRefresh)
		{
			item4();
		}
		bool flag2 = _tab == 4;
		_apply.gameObject.SetActive(!flag2);
		NetAccount current3 = NetAccounts.Current;
		if (_tab == 5)
		{
			RefreshRepairButton(car, current3);
			return;
		}
		int changes;
		long num4 = PendingCost(out changes);
		_price.text = (flag2 ? "" : ((changes == 0) ? "-" : Bank.Format(num4)));
		_priceNote.text = (flag2 ? "Upgrades are paid one at a time." : ((changes == 0) ? "Try something on: the preview shows it." : (changes + " change" + ((changes == 1) ? "" : "s"))));
		bool flag3 = current3 != null && current3.balance >= num4;
		string why2;
		bool flag4 = WorkOk(out why2);
		_price.color = ((current3 == null || flag3) ? _accent : HUDTheme.Hot);
		ButtonLook buttonLook;
		if (current3 == null)
		{
			_applyLabel.text = DeviceUI.Track("SIGN IN TO PAY");
			buttonLook = ButtonLook.Solid(_accent, Ink);
		}
		else if (car == null || changes == 0)
		{
			_applyLabel.text = DeviceUI.Track("NO CHANGES");
			buttonLook = ButtonLook.Outline(HUDTheme.TextDim, CardBg);
		}
		else if (!flag4)
		{
			_applyLabel.text = DeviceUI.Track("BRING THE CAR HERE");
			buttonLook = ButtonLook.Outline(HUDTheme.Hot, CardBg);
		}
		else if (!flag3)
		{
			_applyLabel.text = DeviceUI.Track("CAN'T AFFORD");
			buttonLook = ButtonLook.Outline(HUDTheme.Hot, CardBg);
		}
		else if (_confirm)
		{
			_applyLabel.text = DeviceUI.Track("CONFIRM  //  " + Bank.Format(num4));
			buttonLook = ButtonLook.Solid(HUDTheme.Heal, Ink);
		}
		else
		{
			_applyLabel.text = DeviceUI.Track("APPLY") + "   " + Bank.Format(num4);
			buttonLook = ButtonLook.Solid(_accent, Ink);
		}
		_apply.colors = DeviceUI.Tints(buttonLook.bg, buttonLook.bgHover, buttonLook.bgPressed);
		_applyLabel.color = buttonLook.text;
	}

	private void RefreshRepairButton(OwnedCarData c, NetAccount acc)
	{
		long num = RepairPrice(c);
		bool flag = num > 0;
		bool flag2 = acc != null && acc.balance >= num;
		_price.text = (flag ? Bank.Format(num) : "-");
		_price.color = ((acc == null || flag2 || !flag) ? _accent : HUDTheme.Hot);
		_priceNote.text = (flag ? "Priced by the damage." : "Nothing to fix.");
		ButtonLook buttonLook;
		string why;
		if (acc == null)
		{
			_applyLabel.text = DeviceUI.Track("SIGN IN TO PAY");
			buttonLook = ButtonLook.Solid(_accent, Ink);
		}
		else if (c == null || !flag)
		{
			_applyLabel.text = DeviceUI.Track("NOTHING TO FIX");
			buttonLook = ButtonLook.Outline(HUDTheme.TextDim, CardBg);
		}
		else if (!WorkOk(out why))
		{
			_applyLabel.text = DeviceUI.Track("BRING THE CAR HERE");
			buttonLook = ButtonLook.Outline(HUDTheme.Hot, CardBg);
		}
		else if (!flag2)
		{
			_applyLabel.text = DeviceUI.Track("CAN'T AFFORD");
			buttonLook = ButtonLook.Outline(HUDTheme.Hot, CardBg);
		}
		else if (_confirm)
		{
			_applyLabel.text = DeviceUI.Track("CONFIRM  //  " + Bank.Format(num));
			buttonLook = ButtonLook.Solid(HUDTheme.Heal, Ink);
		}
		else
		{
			_applyLabel.text = DeviceUI.Track("REPAIR") + "   " + Bank.Format(num);
			buttonLook = ButtonLook.Solid(_accent, Ink);
		}
		_apply.colors = DeviceUI.Tints(buttonLook.bg, buttonLook.bgHover, buttonLook.bgPressed);
		_applyLabel.color = buttonLook.text;
	}

	private static void Style(Button b, ButtonLook look)
	{
		b.colors = DeviceUI.Tints(look.bg, look.bgHover, look.bgPressed);
		Text componentInChildren = b.GetComponentInChildren<Text>();
		if (componentInChildren != null)
		{
			componentInChildren.color = look.text;
		}
	}
}
