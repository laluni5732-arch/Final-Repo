using System;
using System.Collections.Generic;
using System.Text;
using CyberpunkCity;
using Devices;
using GameHUD;
using Shop;
using UnityEngine;
using UnityEngine.UI;

namespace Vehicles;

public class GarageWindow : OverlayWindow
{
	private const float W = 1080f;

	private const float H = 720f;

	private const float Pad = 28f;

	private const float HeaderH = 100f;

	private const float BodyY = 150f;

	private const float FooterH = 46f;

	private static readonly Color Ink = new Color(0.03f, 0.035f, 0.05f, 1f);

	private static readonly Color Accent = PublicGarage.Accent;

	private static PublicGarage _pending;

	private PublicGarage _garage;

	private RectTransform _panel;

	private RectTransform _list;

	private Text _bay;

	private Text _status;

	private Text _balance;

	private float _statusT;

	private float _refreshT;

	private string _lastKey;

	protected override bool InteractCloses => true;

	protected override int SortingOrder => 61;

	public static void Open(PublicGarage g)
	{
		if (!(g == null))
		{
			_pending = g;
			OverlayWindow.Open<GarageWindow>();
		}
	}

	protected override void Build(RectTransform screen)
	{
		_garage = _pending;
		_pending = null;
		DeviceUI.Img(screen, new Color(0.01f, 0.015f, 0.03f, 0.84f), null, "Dim", raycast: true).rectTransform.FillParent();
		_panel = HUDTheme.Img("Garage", screen, HUDTheme.Panel, HUDTheme.PanelBg, raycast: true).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1080f, 720f));
		HUDTheme.Img("Frame", _panel, HUDTheme.Frame, Accent.WithAlpha(0.45f)).rectTransform.Fill();
		HUDTheme.Img("Top Accent", _panel, null, Accent).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -1f), new Vector2(180f, 3f));
		Image image = HUDTheme.Img("Badge", _panel, HUDTheme.Panel, new Color(0.06f, 0.18f, 0.55f));
		image.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -20f), new Vector2(58f, 58f));
		HUDTheme.Img("Badge Frame", image.transform, HUDTheme.Frame, Color.white.WithAlpha(0.85f)).rectTransform.Fill();
		DeviceUI.Text(image.transform, "P", DeviceFonts.Heavy, 32, Color.white, TextAnchor.MiddleCenter).rectTransform.FillParent();
		Text text = DeviceUI.Text(_panel, ((_garage != null) ? _garage.DisplayName : "Public Garage").ToUpperInvariant(), DeviceFonts.Heavy, 30, HUDTheme.TextMain, TextAnchor.UpperLeft);
		text.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(104f, -16f), new Vector2(700f, 40f));
		DeviceUI.AddGlow(text, Accent, 0.45f);
		DeviceUI.Text(_panel, "Automated parking  ·  your cars are stored safely and can be collected at any public garage", DeviceFonts.Body, 18, HUDTheme.TextDim, TextAnchor.UpperLeft).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(106f, -58f), new Vector2(820f, 26f));
		_balance = DeviceUI.Text(_panel, "", DeviceFonts.Display, 12, HUDTheme.TextDim, TextAnchor.UpperRight);
		_balance.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -24f), new Vector2(360f, 20f));
		HUDTheme.Img("Divider", _panel, null, new Color(1f, 1f, 1f, 0.08f)).rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(1024f, 1f));
		_bay = DeviceUI.Text(_panel, "", DeviceFonts.Display, 12, Accent);
		_bay.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -110f), new Vector2(1024f, 30f));
		((RectTransform)DeviceUI.Scroll(DeviceUI.Rect(_panel, "Cars").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -150f), new Vector2(1024f, 484f)), out _list, 8f, new RectOffset(0, 6, 0, 8), Accent.WithAlpha(0.6f)).transform).FillParent();
		_status = DeviceUI.Text(_panel, "", DeviceFonts.BodyBold, 17, HUDTheme.Heal, TextAnchor.MiddleCenter, wrap: true);
		_status.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(1024f, 40f));
		string text2 = HUDTheme.Hex(Accent);
		DeviceUI.Text(_panel, "Drive onto the lift, get out, then STORE.  <color=#" + text2 + ">" + Keybinds.Name(GameAction.Interact) + "</color> / <color=#" + text2 + ">ESC</color>  close", DeviceFonts.Body, 17, HUDTheme.TextDim).rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(28f, 6f), new Vector2(1024f, 36f));
		OwnedCars.Changed += Rebuild;
		Rebuild();
	}

	protected override void OnClosing()
	{
		OwnedCars.Changed -= Rebuild;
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
		if (_statusT > 0f)
		{
			_statusT -= unscaledDeltaTime;
			Color color = _status.color;
			color.a = Mathf.Clamp01(_statusT / 0.6f);
			_status.color = color;
		}
		if ((_refreshT -= unscaledDeltaTime) <= 0f)
		{
			_refreshT = 0.25f;
			if (StateKey() != _lastKey)
			{
				Rebuild();
			}
		}
	}

	private string StateKey()
	{
		StringBuilder stringBuilder = new StringBuilder();
		CityVehicle cityVehicle = ((_garage != null) ? _garage.CarOnLift() : null);
		stringBuilder.Append(_garage != null && _garage.Busy).Append((cityVehicle != null) ? cityVehicle.name : "-").Append(NetAccounts.Current?.balance ?? (-1));
		Vector3 b = ((CityPlayerController.Active != null) ? CityPlayerController.Active.transform.position : Vector3.zero);
		foreach (OwnedCarData item in OwnedCars.All)
		{
			CityVehicle cityVehicle2 = OwnedCars.VehicleOf(item);
			stringBuilder.Append(item.id).Append(item.stored);
			if (cityVehicle2 != null)
			{
				stringBuilder.Append(Mathf.RoundToInt(Vector3.Distance(cityVehicle2.transform.position, b) / 10f)).Append(cityVehicle2.Driven);
			}
		}
		return stringBuilder.ToString();
	}

	private void SetStatus(string msg, Color c)
	{
		_status.text = msg;
		_status.color = c;
		_statusT = 6f;
	}

	private void Rebuild()
	{
		if (base.Closing || _list == null)
		{
			return;
		}
		_lastKey = StateKey();
		DeviceUI.Clear(_list);
		NetAccount current = NetAccounts.Current;
		_balance.text = DeviceUI.Track((current != null) ? ("VaultLine".ToUpperInvariant() + "  " + Bank.Format(current.balance)) : ("VaultLine".ToUpperInvariant() + "  //  NOT SIGNED IN"));
		CityVehicle onLift = ((_garage != null) ? _garage.CarOnLift() : null);
		if (_garage != null && _garage.Busy)
		{
			_bay.text = DeviceUI.Track("LIFT  ·  " + (_garage.BusyText ?? "WORKING...").ToUpperInvariant());
		}
		else if (onLift != null)
		{
			_bay.text = DeviceUI.Track("LIFT  ·  " + (OwnedCars.IsMine(onLift) ? ("YOUR " + OwnedCars.DataOf(onLift).DisplayName.ToUpperInvariant() + " IS ON THE LIFT") : "A CAR THAT ISN'T YOURS IS ON THE LIFT"));
		}
		else
		{
			_bay.text = DeviceUI.Track("LIFT  ·  CLEAR");
		}
		if (OwnedCars.Count == 0)
		{
			DeviceUI.Text(_list, "You don't own any cars yet.\nBuy one at a car dealership (the car icons on your map) and it can be stored here.", DeviceFonts.Body, 20, HUDTheme.TextDim, TextAnchor.MiddleCenter, wrap: true).Layout(140f);
			return;
		}
		Vector3 me = ((CityPlayerController.Active != null) ? CityPlayerController.Active.transform.position : Vector3.zero);
		List<OwnedCarData> list = new List<OwnedCarData>(OwnedCars.All);
		list.Sort((OwnedCarData a, OwnedCarData b) => Rank(a).CompareTo(Rank(b)));
		foreach (OwnedCarData item in list)
		{
			Row(item, onLift, me);
		}
		int Rank(OwnedCarData c)
		{
			CityVehicle cityVehicle = OwnedCars.VehicleOf(c);
			if (!(cityVehicle != null) || !(cityVehicle == onLift))
			{
				if (!c.stored)
				{
					return 2;
				}
				return 1;
			}
			return 0;
		}
	}

	private void Row(OwnedCarData c, CityVehicle onLift, Vector3 me)
	{
		_ = c.Info;
		CityVehicle cityVehicle = OwnedCars.VehicleOf(c);
		RectTransform rt = DeviceUI.Rect(_list, "Car " + c.plate);
		rt.Layout(86f);
		HUDTheme.Img("Bg", rt, HUDTheme.Panel, HUDTheme.SlotBg).rectTransform.Fill();
		Image image = DeviceUI.Img(rt, c.Paint.Swatch, DeviceUI.Chamfer, "Paint");
		image.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(52f, 52f));
		HUDTheme.Img("Car", image.transform, Minimap.IconSprite(MinimapIcon.Car), new Color(0f, 0f, 0f, 0.55f)).rectTransform.Fill(8f);
		DeviceUI.Text(rt, c.DisplayName + "   <color=#" + HUDTheme.Hex(HUDTheme.TextDim) + ">" + c.Paint.name + "  ·  " + c.plate + "</color>", DeviceFonts.BodyBold, 22, HUDTheme.TextMain, TextAnchor.UpperLeft).rectTransform.FillParent(84f, 12f, 330f);
		string text;
		Color color;
		if (cityVehicle != null && cityVehicle == onLift)
		{
			text = "On this garage's lift";
			color = Accent;
		}
		else if (c.stored)
		{
			text = "In storage" + (string.IsNullOrEmpty(c.garage) ? "" : ("  ·  last parked at " + c.garage));
			color = HUDTheme.Heal;
		}
		else if (cityVehicle != null)
		{
			float num = Vector3.Distance(cityVehicle.transform.position, me);
			text = (cityVehicle.Driven ? "Being driven" : "Parked in the city") + "  ·  " + ((num >= 1000f) ? ((num / 1000f).ToString("0.0") + " km") : (Mathf.RoundToInt(num) + " m")) + " away";
			color = HUDTheme.Warn;
		}
		else
		{
			text = "Unknown";
			color = HUDTheme.TextDim;
		}
		Text text2 = DeviceUI.Text(rt, text, DeviceFonts.Body, 17, color, TextAnchor.UpperLeft);
		text2.rectTransform.FillParent(84f, 46f, 330f);
		float bx = -16f;
		ButtonLook buttonLook = ButtonLook.Solid(Accent, Ink);
		ButtonLook buttonLook2 = ButtonLook.Outline(Accent, HUDTheme.SlotBg);
		ButtonLook buttonLook3 = ButtonLook.Outline(new Color(1f, 1f, 1f, 0.25f), HUDTheme.SlotBg);
		if (_garage == null)
		{
			return;
		}
		if (cityVehicle != null && cityVehicle == onLift)
		{
			string text3 = _garage.CheckStore(c);
			Btn((text3 == null) ? "STORE" : "STORE", (text3 == null) ? buttonLook : buttonLook3, delegate
			{
				Act(_garage.Store(c, out var message), message);
			}, text3 == null);
			if (text3 != null)
			{
				text2.text = text + "  ·  " + text3;
			}
		}
		else if (c.stored)
		{
			string text4 = _garage.CheckRetrieve(c);
			Btn("TAKE OUT", (text4 == null) ? buttonLook : buttonLook3, delegate
			{
				Act(_garage.Retrieve(c, out var message), message);
			}, text4 == null);
			if (text4 != null)
			{
				text2.text = text + "  ·  " + text4;
			}
		}
		else
		{
			if (!(cityVehicle != null))
			{
				return;
			}
			string text5 = _garage.CheckTow(c);
			long amount = ShopService.Discounted(PublicGarage.TowFee);
			Btn("TOW IN  " + Bank.Format(amount), (text5 == null) ? buttonLook2 : buttonLook3, delegate
			{
				Act(_garage.Tow(c, out var message), message);
			}, text5 == null, 190f);
			Btn("WAYPOINT", buttonLook2, delegate
			{
				CityVehicle cityVehicle2 = OwnedCars.VehicleOf(c);
				if (!(cityVehicle2 == null))
				{
					MapWaypoint.Set(cityVehicle2.transform.position, "Your " + c.DisplayName);
					SetStatus("Waypoint set to your " + c.DisplayName + ".", Accent);
				}
			}, enabled: true, 130f);
		}
		Button Btn(string label, ButtonLook look, Action act, bool enabled, float width = 150f)
		{
			Button button = DeviceUI.Button(rt, DeviceUI.Track(label), look, act, DeviceFonts.Display, 12);
			((RectTransform)button.transform).Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(bx, 0f), new Vector2(width, 40f));
			bx -= width + 10f;
			button.interactable = enabled;
			return button;
		}
	}

	private void Act(bool ok, string message)
	{
		SetStatus(message, ok ? HUDTheme.Heal : HUDTheme.Hot);
		if (!ok)
		{
			DeviceSounds.Deny();
		}
		Rebuild();
	}
}
