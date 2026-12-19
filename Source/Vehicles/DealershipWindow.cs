using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using Shop;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Voices;

namespace Vehicles;

public class DealershipWindow : OverlayWindow
{
	private const float W = 1440f;

	private const float H = 820f;

	private const float Pad = 28f;

	private const float HeaderH = 100f;

	private const float BodyY = 116f;

	private const float FooterH = 46f;

	private const float ListW = 420f;

	private const float Gap = 22f;

	private const float PreviewW = 600f;

	private const float SideW = 320f;

	private static readonly Color Ink = new Color(0.03f, 0.035f, 0.05f, 1f);

	private static readonly Color CardBg = new Color(0.045f, 0.058f, 0.085f, 1f);

	private static readonly string[] Greetings = new string[4] { "Looking for wheels? Everything on the floor is street legal and ready tonight.", "Stealing cars is so last year. Own one: nobody takes it, it's always where you left it.", "Pick a ride, pick a colour. I'll have it waiting outside before you reach the door.", "Hunters get the good deals here. Well, the same deals. But with a smile." };

	private static CarDealership _pending;

	private CarDealership _dealership;

	private Color _accent;

	private CarModelInfo _model;

	private CarPaint _paint;

	private bool _toGarage;

	private bool _confirm;

	private float _confirmT;

	private float _statusT;

	private float _punch;

	private CarPreview _preview;

	private bool _dragging;

	private Vector2 _lastMouse;

	private RectTransform _panel;

	private RectTransform _listContent;

	private RectTransform _swatches;

	private RawImage _previewImage;

	private Text _account;

	private Text _balance;

	private Text _name;

	private Text _style;

	private Text _desc;

	private Text _paintName;

	private Text _price;

	private Text _priceNote;

	private Text _buyLabel;

	private Text _status;

	private Text _owned;

	private Button _signIn;

	private Button _buy;

	private Button _outside;

	private Button _garage;

	private readonly List<(CarModelInfo model, Image frame, Text price)> _rows = new List<(CarModelInfo, Image, Text)>();

	private readonly List<(CarPaint paint, Image ring)> _swatchViews = new List<(CarPaint, Image)>();

	private readonly List<(RectTransform fill, Text value)> _bars = new List<(RectTransform, Text)>();

	public static DealershipWindow Showing => OverlayWindow.Current as DealershipWindow;

	public static CarDealer CurrentDealer
	{
		get
		{
			if (!(Showing != null) || !(Showing._dealership != null))
			{
				return null;
			}
			return Showing._dealership.Dealer;
		}
	}

	protected override bool InteractCloses => true;

	protected override int SortingOrder => 61;

	public static void Open(CarDealership d)
	{
		if (!(d == null))
		{
			_pending = d;
			OverlayWindow.Open<DealershipWindow>();
		}
	}

	protected override void Build(RectTransform screen)
	{
		_dealership = _pending;
		_pending = null;
		_accent = ((_dealership != null) ? _dealership.Accent : HUDTheme.Accent);
		_model = CarCatalog.Models[Mathf.Min(2, CarCatalog.Models.Length - 1)];
		_paint = CarCatalog.Paints[4];
		_preview = new CarPreview(1200, 660);
		DeviceUI.Img(screen, new Color(0.01f, 0.015f, 0.03f, 0.84f), null, "Dim", raycast: true).rectTransform.FillParent();
		_panel = HUDTheme.Img("Dealership", screen, HUDTheme.Panel, HUDTheme.PanelBg, raycast: true).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1440f, 820f));
		HUDTheme.Img("Frame", _panel, HUDTheme.Frame, _accent.WithAlpha(0.4f)).rectTransform.Fill();
		HUDTheme.Img("Top Accent", _panel, null, _accent).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -1f), new Vector2(180f, 3f));
		BuildHeader();
		BuildList();
		BuildPreview();
		BuildSide();
		string text = HUDTheme.Hex(_accent);
		DeviceUI.Text(_panel, "<color=#" + text + ">CLICK</color>  select     <color=#" + text + ">DRAG</color>  turn the car     <color=#" + text + ">" + Keybinds.Name(GameAction.Interact) + "</color> / <color=#" + text + ">ESC</color>  close", DeviceFonts.Body, 17, HUDTheme.TextDim).rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(28f, 6f), new Vector2(800f, 36f));
		DeviceUI.Text(_panel, "Paid from your VaultLine account  ·  store and take out your cars at any public garage (P on the map)", DeviceFonts.Body, 16, HUDTheme.TextDim.WithAlpha(0.8f), TextAnchor.MiddleRight).rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 6f), new Vector2(760f, 36f));
		NetAccounts.DataChanged += OnAccountChanged;
		NetAccounts.SessionChanged += OnAccountChanged;
		Select(_model);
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
			RefreshRows();
			RefreshSide();
		}
	}

	private void BuildHeader()
	{
		Image image = HUDTheme.Img("Badge", _panel, HUDTheme.Panel, _accent.WithAlpha(0.14f));
		image.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -20f), new Vector2(58f, 58f));
		HUDTheme.Img("Badge Frame", image.transform, HUDTheme.Frame, _accent.WithAlpha(0.85f)).rectTransform.Fill();
		HUDTheme.Img("Car", image.transform, Minimap.IconSprite(MinimapIcon.Car), _accent).rectTransform.Fill(9f);
		Text text = DeviceUI.Text(_panel, ((_dealership != null) ? _dealership.DisplayName : "Car Dealership").ToUpperInvariant(), DeviceFonts.Heavy, 30, HUDTheme.TextMain, TextAnchor.UpperLeft);
		text.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(104f, -16f), new Vector2(820f, 40f));
		DeviceUI.AddGlow(text, _accent, 0.45f);
		string text2 = ((_dealership != null) ? _dealership.DealerName : "Sales");
		string text3 = Greetings[Random.Range(0, Greetings.Length)];
		CarDealer carDealer = ((_dealership != null) ? _dealership.Dealer : null);
		if (carDealer != null)
		{
			Voice.Say(carDealer.Voice, text3, carDealer.Mouth);
		}
		DeviceUI.Text(_panel, "<color=#" + HUDTheme.Hex(_accent) + ">" + text2 + ":</color>  \"" + text3 + "\"", DeviceFonts.Body, 18, HUDTheme.TextDim, TextAnchor.UpperLeft).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(106f, -58f), new Vector2(920f, 26f));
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
		ScrollRect scrollRect = DeviceUI.Scroll(DeviceUI.Rect(_panel, "Models").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -116f), new Vector2(420f, y)), out _listContent, 8f, new RectOffset(0, 6, 0, 8), _accent.WithAlpha(0.6f));
		((RectTransform)scrollRect.transform).FillParent();
		scrollRect.scrollSensitivity = 28f;
		CarModelInfo[] models = CarCatalog.Models;
		foreach (CarModelInfo carModelInfo in models)
		{
			RectTransform rectTransform = DeviceUI.Rect(_listContent, "Row " + carModelInfo.name);
			rectTransform.Layout(78f);
			Image image = HUDTheme.Img("Bg", rectTransform, HUDTheme.Panel, HUDTheme.SlotBg);
			image.rectTransform.Fill();
			Image image2 = HUDTheme.Img("Selected", rectTransform, HUDTheme.Frame, _accent);
			image2.rectTransform.Fill();
			image2.enabled = false;
			HUDTheme.Img("Icon", rectTransform, Minimap.IconSprite(MinimapIcon.Car), HUDTheme.TextDim).rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(34f, 34f));
			DeviceUI.Text(rectTransform, carModelInfo.name, DeviceFonts.BodyBold, 22, HUDTheme.TextMain, TextAnchor.UpperLeft).rectTransform.FillParent(62f, 10f, 140f);
			DeviceUI.Text(rectTransform, carModelInfo.bodyStyle + "  ·  " + carModelInfo.Seats + " seats", DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.UpperLeft).rectTransform.FillParent(62f, 42f, 140f);
			Text text = DeviceUI.Text(rectTransform, "", DeviceFonts.Display, 16, _accent, TextAnchor.MiddleRight);
			text.rectTransform.FillParent(0f, 0f, 18f);
			CarModelInfo model = carModelInfo;
			DeviceUI.Clickable(rectTransform, delegate
			{
				Select(model);
			}, image, HUDTheme.SlotBg, HUDTheme.SlotBgHover);
			_rows.Add((carModelInfo, image2, text));
		}
	}

	private void BuildPreview()
	{
		float num = 470f;
		RectTransform parent = HUDTheme.Img("Preview", _panel, HUDTheme.Panel, new Color(0.02f, 0.03f, 0.05f, 1f)).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num, -116f), new Vector2(600f, 330f));
		_previewImage = HUDTheme.Rect("Render", parent).Fill(2f).gameObject.AddComponent<RawImage>();
		_previewImage.texture = _preview.Texture;
		_previewImage.raycastTarget = true;
		HUDTheme.Img("Frame", parent, HUDTheme.Frame, _accent.WithAlpha(0.35f)).rectTransform.Fill();
		_name = DeviceUI.Text(_panel, "", DeviceFonts.Heavy, 28, Color.white, TextAnchor.UpperLeft);
		_name.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num, -460f), new Vector2(600f, 38f));
		DeviceUI.AddGlow(_name, _accent, 0.4f);
		_style = DeviceUI.Text(_panel, "", DeviceFonts.Display, 11, _accent, TextAnchor.UpperLeft);
		_style.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num, -500f), new Vector2(600f, 18f));
		_desc = DeviceUI.Text(_panel, "", DeviceFonts.Body, 18, new Color(0.84f, 0.89f, 0.94f), TextAnchor.UpperLeft, wrap: true);
		_desc.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num, -524f), new Vector2(600f, 50f));
		string[] array = new string[3] { "TOP SPEED", "ACCELERATION", "HANDLING" };
		for (int i = 0; i < array.Length; i++)
		{
			float num2 = -586f - (float)i * 30f;
			DeviceUI.Text(_panel, DeviceUI.Track(array[i]), DeviceFonts.Display, 10, HUDTheme.TextDim).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num, num2), new Vector2(170f, 20f));
			Image image = DeviceUI.Img(_panel, HUDTheme.TrackBg, null, "Track");
			image.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num + 170f, num2 - 6f), new Vector2(350f, 8f));
			RectTransform rectTransform = DeviceUI.Img(image.rectTransform, _accent, null, "Fill").rectTransform;
			rectTransform.anchorMin = Vector2.zero;
			rectTransform.anchorMax = new Vector2(0f, 1f);
			Vector2 offsetMin = (rectTransform.offsetMax = Vector2.zero);
			rectTransform.offsetMin = offsetMin;
			Text text = DeviceUI.Text(_panel, "", DeviceFonts.BodyBold, 16, HUDTheme.TextMain, TextAnchor.MiddleRight);
			text.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num + 600f - 70f, num2), new Vector2(70f, 20f));
			_bars.Add((rectTransform, text));
		}
		_owned = DeviceUI.Text(_panel, "", DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.UpperLeft);
		_owned.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num, -678f), new Vector2(600f, 24f));
	}

	private void BuildSide()
	{
		float x = 1092f;
		float y = 658f;
		RectTransform parent = HUDTheme.Img("Order", _panel, HUDTheme.Panel, CardBg).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -116f), new Vector2(320f, y));
		HUDTheme.Img("Frame", parent, HUDTheme.Frame, Color.white.WithAlpha(0.07f)).rectTransform.Fill();
		DeviceUI.Text(parent, DeviceUI.Track("PAINT"), DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperLeft).rectTransform.TopStrip(18f, 18f, 18f, 18f);
		_swatches = DeviceUI.Rect(parent, "Swatches").TopStrip(42f, 150f, 18f, 18f);
		int num = 4;
		float num2 = (284f - (float)(num - 1) * 8f) / (float)num;
		for (int i = 0; i < CarCatalog.Paints.Length; i++)
		{
			CarPaint carPaint = CarCatalog.Paints[i];
			RectTransform rectTransform = DeviceUI.Rect(_swatches, "Paint " + carPaint.id).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2((float)(i % num) * (num2 + 8f), (float)(-(i / num)) * 48f), new Vector2(num2, 40f));
			DeviceUI.Img(rectTransform, carPaint.Swatch, DeviceUI.Chamfer, "Chip").rectTransform.FillParent(3f, 3f, 3f, 3f);
			Image image = DeviceUI.Img(rectTransform, Color.white, DeviceUI.ChamferBorder, "Ring");
			image.rectTransform.FillParent();
			CarPaint paint = carPaint;
			DeviceUI.Clickable(rectTransform, delegate
			{
				SelectPaint(paint);
			});
			_swatchViews.Add((carPaint, image));
		}
		_paintName = DeviceUI.Text(parent, "", DeviceFonts.BodyBold, 18, HUDTheme.TextMain, TextAnchor.UpperLeft);
		_paintName.rectTransform.TopStrip(194f, 24f, 18f, 18f);
		DeviceUI.Text(parent, DeviceUI.Track("DELIVERY"), DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperLeft).rectTransform.TopStrip(236f, 18f, 18f, 18f);
		_outside = DeviceUI.Button(parent, DeviceUI.Track("LOADING ZONE OUTSIDE"), ButtonLook.Outline(_accent, CardBg), delegate
		{
			SetDelivery(garage: false);
		}, DeviceFonts.Display, 11);
		((RectTransform)_outside.transform).TopStrip(260f, 34f, 18f, 18f);
		_garage = DeviceUI.Button(parent, DeviceUI.Track("STORE AT A GARAGE"), ButtonLook.Outline(_accent, CardBg), delegate
		{
			SetDelivery(garage: true);
		}, DeviceFonts.Display, 11);
		((RectTransform)_garage.transform).TopStrip(300f, 34f, 18f, 18f);
		HUDTheme.Img("Divider", parent, null, new Color(1f, 1f, 1f, 0.07f)).rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 210f), new Vector2(284f, 1f));
		DeviceUI.Text(parent, DeviceUI.Track("PRICE"), DeviceFonts.Display, 12, HUDTheme.TextDim).rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(18f, 160f), new Vector2(140f, 40f));
		_price = DeviceUI.Text(parent, "", DeviceFonts.Heavy, 28, _accent, TextAnchor.MiddleRight);
		_price.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 160f), new Vector2(200f, 40f));
		_priceNote = DeviceUI.Text(parent, "", DeviceFonts.Body, 15, HUDTheme.Heal, TextAnchor.MiddleRight);
		_priceNote.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 134f), new Vector2(284f, 24f));
		_buy = DeviceUI.Button(parent, "", ButtonLook.Solid(_accent, Ink), OnBuy, DeviceFonts.Display, 15, "Buy");
		((RectTransform)_buy.transform).Place(Vector2.zero, Vector2.zero, new Vector2(18f, 72f), new Vector2(284f, 54f));
		_buyLabel = _buy.GetComponentInChildren<Text>();
		_status = DeviceUI.Text(parent, "", DeviceFonts.Body, 16, HUDTheme.Heal, TextAnchor.MiddleCenter, wrap: true);
		_status.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(18f, 8f), new Vector2(284f, 60f));
	}

	private void Select(CarModelInfo m)
	{
		_model = m;
		_confirm = false;
		_status.text = "";
		RefreshRows();
		RefreshSide();
		_preview?.Show(m.kind, _paint.Material);
	}

	private void SelectPaint(CarPaint p)
	{
		_paint = p;
		_confirm = false;
		RefreshSide();
		_preview?.Show(_model.kind, p.Material);
	}

	private void SetDelivery(bool garage)
	{
		_toGarage = garage;
		_confirm = false;
		RefreshSide();
	}

	private void OnBuy()
	{
		if (NetAccounts.EnsureSignedIn() == null)
		{
			Close();
			Armband.Open("Bank");
			return;
		}
		if (!_confirm)
		{
			_confirm = true;
			_confirmT = 4f;
			RefreshSide();
			return;
		}
		_confirm = false;
		OwnedCarData ownedCarData = null;
		string message;
		if (_dealership != null)
		{
			ownedCarData = _dealership.Buy(_model, _paint, _toGarage, out message);
		}
		else
		{
			message = "This dealership is closed.";
		}
		SetStatus(message, (ownedCarData != null) ? HUDTheme.Heal : HUDTheme.Hot);
		if (ownedCarData != null)
		{
			_punch = 1f;
			if (!_toGarage)
			{
				CityVehicle cityVehicle = OwnedCars.VehicleOf(ownedCarData);
				if (cityVehicle != null)
				{
					MapWaypoint.Set(cityVehicle.transform.position, "Your new " + _model.name);
				}
			}
		}
		else
		{
			DeviceSounds.Deny();
		}
		RefreshHeader();
		RefreshRows();
		RefreshSide();
	}

	private void SetStatus(string msg, Color c)
	{
		_status.text = msg;
		_status.color = c;
		_statusT = 7f;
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
		if (_confirm && (_confirmT -= unscaledDeltaTime) <= 0f)
		{
			_confirm = false;
			RefreshSide();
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

	private void RefreshRows()
	{
		NetAccount current = NetAccounts.Current;
		foreach (var row in _rows)
		{
			CarModelInfo item = row.model;
			Image item2 = row.frame;
			Text item3 = row.price;
			long num = ShopService.Discounted(item.price);
			item3.text = Bank.Format(num);
			item3.color = ((current != null && current.balance < num) ? HUDTheme.Hot : _accent);
			item2.enabled = item == _model;
		}
	}

	private void RefreshSide()
	{
		CarModelInfo model = _model;
		_name.text = model.name.ToUpperInvariant();
		_style.text = DeviceUI.Track(model.bodyStyle.ToUpperInvariant() + "  ·  " + model.Seats + " SEATS");
		_desc.text = model.blurb;
		float[] array = new float[3] { model.speedRating, model.accelRating, model.handlingRating };
		for (int i = 0; i < _bars.Count; i++)
		{
			_bars[i].fill.anchorMax = new Vector2(Mathf.Clamp01(array[i]), 1f);
			_bars[i].value.text = Mathf.RoundToInt(array[i] * 10f) + " / 10";
		}
		int num = 0;
		foreach (OwnedCarData item in OwnedCars.All)
		{
			if (item.model == model.id)
			{
				num++;
			}
		}
		_owned.text = ((OwnedCars.Count == 0) ? "You don't own any cars yet." : (string.Format("You own {0} car{1}", OwnedCars.Count, (OwnedCars.Count == 1) ? "" : "s") + ((num > 0) ? $"  ·  {num} of these" : "")));
		foreach (var swatchView in _swatchViews)
		{
			var (carPaint, _) = swatchView;
			swatchView.ring.color = ((carPaint == _paint) ? Color.white : new Color(1f, 1f, 1f, 0.12f));
		}
		_paintName.text = _paint.name;
		ButtonLook buttonLook = ButtonLook.Solid(_accent, Ink);
		ButtonLook buttonLook2 = ButtonLook.Outline(_accent, CardBg);
		Style(_outside, _toGarage ? buttonLook2 : buttonLook);
		Style(_garage, _toGarage ? buttonLook : buttonLook2);
		long price = model.price;
		long num2 = ShopService.Discounted(model.price);
		_price.text = Bank.Format(num2);
		_priceNote.text = ((num2 < price) ? ("Haggler discount: " + Bank.Format(price - num2) + " off") : "");
		NetAccount current2 = NetAccounts.Current;
		bool flag = current2 != null && current2.balance >= num2;
		_price.color = ((current2 == null || flag) ? _accent : HUDTheme.Hot);
		ButtonLook buttonLook3;
		if (current2 == null)
		{
			_buyLabel.text = DeviceUI.Track("SIGN IN TO BUY");
			buttonLook3 = ButtonLook.Solid(_accent, Ink);
		}
		else if (!flag)
		{
			_buyLabel.text = DeviceUI.Track("CAN'T AFFORD");
			buttonLook3 = ButtonLook.Outline(HUDTheme.Hot, CardBg);
		}
		else if (_confirm)
		{
			_buyLabel.text = DeviceUI.Track("CONFIRM  ·  " + Bank.Format(num2));
			buttonLook3 = ButtonLook.Solid(HUDTheme.Heal, Ink);
		}
		else
		{
			_buyLabel.text = DeviceUI.Track("BUY") + "   " + Bank.Format(num2);
			buttonLook3 = ButtonLook.Solid(_accent, Ink);
		}
		_buy.colors = DeviceUI.Tints(buttonLook3.bg, buttonLook3.bgHover, buttonLook3.bgPressed);
		_buyLabel.color = buttonLook3.text;
		_buy.interactable = current2 == null || flag;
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

	[VoiceScript]
	private static IEnumerable<ScriptedLine> VoiceLines()
	{
		foreach (VoiceProfile v in CarDealership.DealerVoices())
		{
			string[] greetings = Greetings;
			foreach (string text in greetings)
			{
				yield return new ScriptedLine(v, text, null, "City: car dealer");
			}
		}
	}
}
