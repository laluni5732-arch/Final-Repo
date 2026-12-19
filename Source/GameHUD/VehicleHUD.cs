using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace GameHUD;

public class VehicleHUD : MonoBehaviour
{
	private const float GaugeMaxMph = 120f;

	private const float Sweep = 240f;

	private const float Dial = 300f;

	private CanvasGroup _group;

	private RectTransform _root;

	private RectTransform _needle;

	private RectTransform _gDot;

	private Image _speedFill;

	private Image _rollZone;

	private Image _rpmFill;

	private Image _needleImg;

	private Image _needleGlow;

	private Image _hubRing;

	private Image _warnBg;

	private Image _lampLights;

	private Image _lampBrake;

	private Image _lampRoll;

	private Text _speed;

	private Text _unit;

	private Text _gear;

	private Text _rpmText;

	private Text _title;

	private Text _tag;

	private Text _trip;

	private Text _rollInfo;

	private Text _warn;

	private Text _lampLightsT;

	private Text _lampBrakeT;

	private Text _lampRollT;

	private float _alpha;

	private float _needleT;

	private float _tripMiles;

	private float _rpmShown;

	private float _warnPulse;

	private int _lastRpm = -1;

	private int _lastMph = -1;

	private int _lastGear = int.MinValue;

	private int _lastTripTenth = -1;

	private float _lastRollMph = -1f;

	private CityVehicle _lastVehicle;

	private bool _lastPassenger;

	private Image _hpFill;

	private Image _carWarnBg;

	private Text _hpText;

	private Text _carWarn;

	private float _hpShown = 1f;

	private int _lastHp = -1;

	private static readonly Dictionary<int, Sprite> Rings = new Dictionary<int, Sprite>();

	private static Sprite _disc;

	private static Color Accent => HUDTheme.Accent;

	private static Sprite Disc
	{
		get
		{
			if (_disc != null)
			{
				return _disc;
			}
			Texture2D texture2D = new Texture2D(256, 256, TextureFormat.RGBA32, mipChain: false)
			{
				name = "VehicleHUD_Disc",
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.DontSave
			};
			Color32[] array = new Color32[65536];
			for (int i = 0; i < 256; i++)
			{
				for (int j = 0; j < 256; j++)
				{
					float num = new Vector2((float)j + 0.5f - 128f, (float)i + 0.5f - 128f).magnitude - 127f;
					array[i * 256 + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(Mathf.Clamp01(0.5f - num) * 255f));
				}
			}
			texture2D.SetPixels32(array);
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			_disc = Sprite.Create(texture2D, new Rect(0f, 0f, 256f, 256f), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
			_disc.hideFlags = HideFlags.DontSave;
			return _disc;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Rings.Clear();
		_disc = null;
	}

	public static VehicleHUD Build(RectTransform screen)
	{
		RectTransform rectTransform = HUDTheme.Rect("Vehicle HUD", screen).Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-26f, 22f), new Vector2(600f, 340f));
		VehicleHUD vehicleHUD = rectTransform.gameObject.AddComponent<VehicleHUD>();
		vehicleHUD._root = rectTransform;
		vehicleHUD._group = rectTransform.gameObject.AddComponent<CanvasGroup>();
		vehicleHUD._group.alpha = 0f;
		vehicleHUD._group.blocksRaycasts = false;
		vehicleHUD._group.interactable = false;
		vehicleHUD.BuildDial();
		vehicleHUD.BuildPanel();
		return vehicleHUD;
	}

	private void BuildDial()
	{
		RectTransform parent = HUDTheme.Rect("Speedometer", _root).Place(new Vector2(1f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(300f, 300f));
		Vector2 vector = new Vector2(0.5f, 0.5f);
		Img("Glow", parent, DeviceUI.Glow, Accent.Alpha(0.1f)).rectTransform.Place(vector, vector, Vector2.zero, new Vector2(375f, 375f));
		Img("Plate", parent, Disc, new Color(0.015f, 0.022f, 0.035f, 0.86f)).rectTransform.Place(vector, vector, Vector2.zero, new Vector2(300f, 300f));
		Img("Bezel", parent, Ring(3), Accent.Alpha(0.35f)).rectTransform.Place(vector, vector, Vector2.zero, new Vector2(300f, 300f));
		Img("Inner Bezel", parent, Ring(2), Color.white.Alpha(0.08f)).rectTransform.Place(vector, vector, Vector2.zero, new Vector2(147f, 147f));
		float num = 274f;
		Arc("Speed Track", parent, num, 14, HUDTheme.TrackBg.Alpha(0.95f), 0f, 1f);
		_rollZone = Arc("Rollover Band", parent, 292f, 6, HUDTheme.Hot.Alpha(0.75f), 0.5f, 1f);
		_speedFill = Arc("Speed", parent, num, 14, Accent, 0f, 0f);
		float num2 = num * 0.5f - 22f;
		for (int i = 0; i <= 120; i += 5)
		{
			float t = (float)i / 120f;
			bool flag = i % 20 == 0;
			bool flag2 = i % 10 == 0;
			float num3 = (flag ? 14f : (flag2 ? 9f : 5f));
			Image image = Img("Tick " + i, parent, null, Color.white.Alpha(flag ? 0.85f : (flag2 ? 0.5f : 0.28f)));
			float num4 = Angle(t);
			Vector2 vector2 = Dir(num4);
			image.rectTransform.Place(vector, vector, vector2 * (num2 - num3 * 0.5f), new Vector2(flag ? 3f : 2f, num3));
			image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, num4);
			if (flag)
			{
				Label("Label " + i, parent, i.ToString(), DeviceFonts.Display, 15, Color.white.Alpha(0.78f), TextAnchor.MiddleCenter).rectTransform.Place(vector, vector, vector2 * (num2 - 27f), new Vector2(50f, 22f));
			}
		}
		float size = 138f;
		Arc("Rpm Track", parent, size, 7, HUDTheme.TrackBg.Alpha(0.9f), 0f, 1f);
		Arc("Redline", parent, size, 7, HUDTheme.Hot.Alpha(0.55f), 0.85f, 1f);
		_rpmFill = Arc("Rpm", parent, size, 7, Color.white.Alpha(0.85f), 0f, 0f);
		_needle = HUDTheme.Rect("Needle", parent).Place(vector, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(4f, num2 - 2f));
		_needleGlow = Img("Glow", _needle, DeviceUI.Glow, Accent.Alpha(0.5f));
		_needleGlow.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -6f), new Vector2(24f, num2 + 8f));
		_needleImg = Img("Bar", _needle, null, Color.white);
		_needleImg.rectTransform.Fill();
		Img("Tip", _needle, null, Accent).rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(4f, 26f));
		Img("Hub", parent, Disc, new Color(0.03f, 0.04f, 0.06f, 1f)).rectTransform.Place(vector, vector, Vector2.zero, new Vector2(120f, 120f));
		_hubRing = Img("Hub Ring", parent, Ring(3), Accent.Alpha(0.6f));
		_hubRing.rectTransform.Place(vector, vector, Vector2.zero, new Vector2(120f, 120f));
		_speed = Label("Speed", parent, "0", DeviceFonts.Heavy, 44, Color.white, TextAnchor.MiddleCenter);
		_speed.rectTransform.Place(vector, vector, new Vector2(0f, 12f), new Vector2(130f, 50f));
		DeviceUI.AddGlow(_speed, Accent, 0.6f);
		_unit = Label("Unit", parent, DeviceUI.Track("MPH"), DeviceFonts.Display, 13, Accent, TextAnchor.MiddleCenter);
		_unit.rectTransform.Place(vector, vector, new Vector2(0f, -18f), new Vector2(110f, 18f));
		_rpmText = Label("Rpm Text", parent, "", DeviceFonts.BodyBold, 15, HUDTheme.TextDim, TextAnchor.MiddleCenter);
		_rpmText.rectTransform.Place(vector, vector, new Vector2(0f, -36f), new Vector2(110f, 18f));
		_gear = Label("Gear", parent, "P", DeviceFonts.Heavy, 26, Color.white, TextAnchor.MiddleCenter);
		_gear.rectTransform.Place(vector, vector, new Vector2(0f, -108.00001f), new Vector2(70f, 34f));
		Label("Gear Label", parent, DeviceUI.Track("GEAR"), DeviceFonts.Display, 9, HUDTheme.TextDim, TextAnchor.MiddleCenter).rectTransform.Place(vector, vector, new Vector2(0f, -130f), new Vector2(70f, 14f));
	}

	private void BuildPanel()
	{
		RectTransform parent = HUDTheme.Rect("Info", _root).Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-314f, 18f), new Vector2(270f, 236f));
		Img("Bg", parent, DeviceUI.Chamfer, new Color(0.015f, 0.022f, 0.035f, 0.82f)).rectTransform.Fill();
		Img("Frame", parent, DeviceUI.ChamferBorder, Accent.Alpha(0.3f)).rectTransform.Fill();
		Img("Stripe", parent, null, Accent.Alpha(0.85f)).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -16f), new Vector2(3f, 34f));
		_title = Label("Car", parent, "", DeviceFonts.Display, 19, Color.white, TextAnchor.UpperLeft);
		_title.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -14f), new Vector2(230f, 22f));
		_tag = Label("Seat", parent, "", DeviceFonts.BodyBold, 16, Accent, TextAnchor.UpperLeft);
		_tag.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -37f), new Vector2(230f, 20f));
		RectTransform parent2 = HUDTheme.Rect("Lamps", parent).Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -66f), new Vector2(240f, 26f));
		_lampLights = Lamp(parent2, "LIGHTS", 0, out _lampLightsT);
		_lampBrake = Lamp(parent2, "P-BRAKE", 1, out _lampBrakeT);
		_lampRoll = Lamp(parent2, "ROLL", 2, out _lampRollT);
		Label("Health Label", parent, DeviceUI.Track("CAR HEALTH"), DeviceFonts.Display, 10, HUDTheme.TextDim, TextAnchor.MiddleLeft).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -98f), new Vector2(160f, 18f));
		_hpText = Label("Health", parent, "100%", DeviceFonts.Heavy, 18, Color.white, TextAnchor.MiddleRight);
		_hpText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(146f, -96f), new Vector2(110f, 22f));
		Image image = Img("Health Track", parent, null, HUDTheme.TrackBg);
		image.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -122f), new Vector2(240f, 9f));
		_hpFill = Img("Health Fill", image.rectTransform, null, HUDTheme.Heal);
		_hpFill.rectTransform.anchorMin = Vector2.zero;
		_hpFill.rectTransform.anchorMax = Vector2.one;
		RectTransform rectTransform = _hpFill.rectTransform;
		Vector2 offsetMin = (_hpFill.rectTransform.offsetMax = Vector2.zero);
		rectTransform.offsetMin = offsetMin;
		RectTransform parent3 = HUDTheme.Rect("G Meter", parent).Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 14f), new Vector2(86f, 86f));
		Img("Plate", parent3, Disc, new Color(0f, 0f, 0f, 0.45f)).rectTransform.Fill();
		Img("Ring", parent3, Ring(2), Accent.Alpha(0.45f)).rectTransform.Fill();
		Img("Half", parent3, Ring(1), Color.white.Alpha(0.15f)).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(43f, 43f));
		Img("H", parent3, null, Color.white.Alpha(0.12f)).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(80f, 1f));
		Img("V", parent3, null, Color.white.Alpha(0.12f)).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1f, 80f));
		Image image2 = Img("Dot", parent3, Disc, Accent);
		_gDot = image2.rectTransform;
		_gDot.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(11f, 11f));
		Label("G", parent3, "G", DeviceFonts.Display, 9, HUDTheme.TextDim, TextAnchor.UpperRight).rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, 2f), new Vector2(20f, 12f));
		_trip = Label("Trip", parent, "", DeviceFonts.BodyBold, 18, HUDTheme.TextMain, TextAnchor.LowerLeft);
		_trip.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(116f, 52f), new Vector2(150f, 24f));
		_rollInfo = Label("Roll Info", parent, "", DeviceFonts.BodyBold, 16, HUDTheme.TextDim, TextAnchor.LowerLeft);
		_rollInfo.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(116f, 14f), new Vector2(150f, 40f));
		_rollInfo.lineSpacing = 0.9f;
		RectTransform parent4 = HUDTheme.Rect("Rollover Warning", _root).Place(new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(-150f, 306f), new Vector2(250f, 30f));
		_warnBg = Img("Bg", parent4, DeviceUI.Chamfer, HUDTheme.Hot.Alpha(0.85f));
		_warnBg.rectTransform.Fill();
		_warn = Label("Text", parent4, DeviceUI.Track("ROLLOVER RISK"), DeviceFonts.Display, 13, Color.white, TextAnchor.MiddleCenter);
		_warn.rectTransform.Fill();
		RectTransform parent5 = HUDTheme.Rect("Car Warning", _root).Place(new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(-210f, 342f), new Vector2(420f, 32f));
		_carWarnBg = Img("Bg", parent5, DeviceUI.Chamfer, HUDTheme.Hot.Alpha(0f));
		_carWarnBg.rectTransform.Fill();
		_carWarn = Label("Text", parent5, "", DeviceFonts.Display, 13, Color.white.Alpha(0f), TextAnchor.MiddleCenter);
		_carWarn.rectTransform.Fill();
	}

	private Image Lamp(RectTransform parent, string text, int index, out Text label)
	{
		RectTransform parent2 = HUDTheme.Rect("Lamp " + text, parent).Place(Vector2.zero, Vector2.zero, new Vector2((float)index * 80f, 0f), new Vector2(74f, 26f));
		Image image = Img("Bg", parent2, DeviceUI.Chamfer, HUDTheme.TrackBg);
		image.rectTransform.Fill();
		label = Label("Text", parent2, text, DeviceFonts.BodyBold, 15, HUDTheme.TextDim, TextAnchor.MiddleCenter);
		label.rectTransform.Fill();
		return image;
	}

	private void LateUpdate()
	{
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		CityPlayerDriver local = CityPlayerDriver.Local;
		CityVehicle cityVehicle = ((local != null && local.InVehicle) ? local.Vehicle : null);
		bool flag = cityVehicle != null && !CityPlayerController.UIWantsCursor && !DeviceScreen.IsOpen;
		_alpha = Mathf.MoveTowards(_alpha, flag ? 1f : 0f, unscaledDeltaTime * 5f);
		_group.alpha = _alpha;
		if (cityVehicle == null)
		{
			_lastVehicle = null;
			return;
		}
		CityCarPhysics physics = cityVehicle.Physics;
		bool isPassenger = local.IsPassenger;
		if (cityVehicle != _lastVehicle || isPassenger != _lastPassenger)
		{
			if (cityVehicle != _lastVehicle)
			{
				_tripMiles = 0f;
				_needleT = 0f;
				_hpShown = CarDamage.HealthOf(cityVehicle) / 100f;
				_lastHp = -1;
			}
			_lastVehicle = cityVehicle;
			_lastPassenger = isPassenger;
			_title.text = DeviceUI.Track(KindName(cityVehicle));
			_tag.text = ((!isPassenger) ? "DRIVER" : (local.Armed ? "PASSENGER  //  ARMED" : "PASSENGER"));
			_lastGear = int.MinValue;
		}
		else if (isPassenger)
		{
			_tag.text = (local.Armed ? "PASSENGER  //  ARMED" : "PASSENGER");
		}
		float f = Vector3.Dot(cityVehicle.Velocity, cityVehicle.transform.forward);
		float num = ((physics != null && cityVehicle.State == CityVehicle.Mode.Local) ? Mathf.Abs(physics.ForwardSpeed) : Mathf.Abs(f));
		float num2 = num * 2.23694f;
		_tripMiles += cityVehicle.Speed * Time.deltaTime / 1609.344f;
		_needleT = Mathf.Lerp(_needleT, Mathf.Clamp01(num2 / 120f), 1f - Mathf.Exp((0f - unscaledDeltaTime) * 12f));
		_needle.localRotation = Quaternion.Euler(0f, 0f, Angle(_needleT));
		SetArc(_speedFill, 0f, _needleT);
		int num3 = Mathf.RoundToInt(num2);
		if (num3 != _lastMph)
		{
			_lastMph = num3;
			_speed.text = num3.ToString();
		}
		float num4 = ((physics != null) ? (physics.RolloverSpeed * 2.23694f) : CityCarPhysics.RolloverSpeedMph);
		bool flag2 = float.IsInfinity(num4) || num4 >= 170f;
		if (!Mathf.Approximately(num4, _lastRollMph))
		{
			_lastRollMph = num4;
			_rollZone.enabled = !flag2 && num4 < 120f;
			if (_rollZone.enabled)
			{
				SetArc(_rollZone, Mathf.Clamp01(num4 / 120f), 1f);
			}
			_rollInfo.text = (flag2 ? "ROLL-SAFE\n<size=14>cars can't tip over</size>" : ("ROLLS ABOVE\n<size=14>" + Mathf.RoundToInt(num4) + " MPH, hard turns</size>"));
		}
		float num5 = ((physics != null) ? physics.RolloverRisk : 0f);
		bool flag3 = !flag2 && num2 > num4;
		Color b = ((num5 > 0.3f) ? HUDTheme.Hot : (flag3 ? HUDTheme.Warn : Accent));
		if (!flag2 && !flag3)
		{
			b = Color.Lerp(Accent, HUDTheme.Warn, Mathf.InverseLerp(num4 - 12f, num4, num2) * 0.6f);
		}
		_speedFill.color = Color.Lerp(_speedFill.color, b, unscaledDeltaTime * 8f);
		_needleGlow.color = _speedFill.color.Alpha(0.45f);
		_hubRing.color = _speedFill.color.Alpha(0.6f);
		_unit.color = _speedFill.color;
		float b2 = ((physics != null && cityVehicle.State == CityVehicle.Mode.Local) ? physics.Rpm01 : (Mathf.Repeat(num / 8f, 1f) * 0.7f + 0.12f));
		_rpmShown = Mathf.Lerp(_rpmShown, b2, 1f - Mathf.Exp((0f - unscaledDeltaTime) * 14f));
		SetArc(_rpmFill, 0f, _rpmShown);
		_rpmFill.color = ((_rpmShown > 0.85f) ? HUDTheme.Hot : Color.white.Alpha(0.85f));
		int num6 = ((physics != null && cityVehicle.State == CityVehicle.Mode.Local) ? physics.Gear : ((!(num < 0.4f)) ? (1 + Mathf.Min(5, (int)(num / 8f))) : 0));
		bool flag4 = num6 == 0 && (physics == null || physics.brake <= 0.01f) && num < 0.2f && !cityVehicle.Driven;
		int num7 = (flag4 ? 99 : num6);
		if (num7 != _lastGear)
		{
			_lastGear = num7;
			_gear.text = (flag4 ? "P" : ((num6 < 0) ? "R" : ((num6 == 0) ? "N" : ("D" + num6))));
			_gear.color = ((num6 < 0) ? HUDTheme.Warn : Color.white);
		}
		int num8 = Mathf.RoundToInt(Mathf.Lerp(800f, 7200f, _rpmShown) / 50f) * 50;
		if (num8 != _lastRpm)
		{
			_lastRpm = num8;
			_rpmText.text = num8 + " RPM";
		}
		SetLamp(_lampLights, _lampLightsT, cityVehicle.LightsOn, Accent);
		bool flag5 = physics != null && physics.handbrake;
		SetLamp(_lampBrake, _lampBrakeT, flag5, HUDTheme.Warn);
		_warnPulse += unscaledDeltaTime * ((num5 > 0.3f) ? 9f : 4f);
		bool flag6 = Mathf.Sin(_warnPulse) > 0f;
		if (num5 > 0.3f)
		{
			SetLamp(_lampRoll, _lampRollT, flag6, HUDTheme.Hot);
		}
		else
		{
			SetLamp(_lampRoll, _lampRollT, flag3, HUDTheme.Warn);
		}
		float num9 = ((!(num5 > 0.3f)) ? 0f : (flag6 ? 1f : 0.55f));
		_warnBg.color = HUDTheme.Hot.Alpha(0.85f * num9);
		_warn.color = Color.white.Alpha(num9);
		Vector2 vector = ((physics != null && cityVehicle.State == CityVehicle.Mode.Local) ? new Vector2(physics.LateralG, physics.LongitudinalG) : Vector2.zero);
		vector = Vector2.ClampMagnitude(vector, 1.2f);
		_gDot.anchoredPosition = Vector2.Lerp(_gDot.anchoredPosition, new Vector2(0f - vector.x, 0f - vector.y) * 36f, unscaledDeltaTime * 10f);
		int num10 = Mathf.FloorToInt(_tripMiles * 100f);
		if (num10 != _lastTripTenth)
		{
			_lastTripTenth = num10;
			_trip.text = "TRIP  " + _tripMiles.ToString("0.00") + " mi";
		}
		UpdateCarHealth(cityVehicle, unscaledDeltaTime);
	}

	private void UpdateCarHealth(CityVehicle v, float dt)
	{
		CarDamage carDamage = CarDamage.Peek(v);
		float num = ((carDamage != null) ? carDamage.Health : 100f);
		CarDamage.Condition condition = CarDamage.Classify(num);
		_hpShown = Mathf.Lerp(_hpShown, num / 100f, 1f - Mathf.Exp((0f - dt) * 8f));
		_hpFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(_hpShown), 1f);
		Color color = condition switch
		{
			CarDamage.Condition.Damaged => HUDTheme.Warn, 
			CarDamage.Condition.Fine => HUDTheme.Heal, 
			_ => HUDTheme.Hot, 
		};
		bool flag = condition >= CarDamage.Condition.Critical && Mathf.Sin(Time.unscaledTime * 8f) > 0f;
		_hpFill.color = (flag ? color.Alpha(0.45f) : color);
		int num2 = Mathf.CeilToInt(num);
		if (num2 != _lastHp)
		{
			_lastHp = num2;
			_hpText.text = num2 + "%";
		}
		_hpText.color = ((condition == CarDamage.Condition.Fine) ? Color.white : color);
		string text = null;
		CityCarPhysics physics = v.Physics;
		CityPlayerDriver local = CityPlayerDriver.Local;
		bool flag2 = physics != null && physics.enabled && v.State == CityVehicle.Mode.Local && physics.CanFlip;
		if (flag2)
		{
			text = ((local != null && local.IsPassenger) ? (((physics.Tilt > 120f) ? "ON ITS ROOF" : "ON ITS SIDE") + "  //  " + Keybinds.Name(GameAction.ExitVehicle) + ": CLIMB OUT") : (((physics.Tilt > 120f) ? "ON ITS ROOF" : "ON ITS SIDE") + "  //  " + Keybinds.Name(GameAction.FlipCar) + ": FLIP IT BACK OVER"));
		}
		else
		{
			switch (condition)
			{
			case CarDamage.Condition.Broken:
				text = ((CarDamage.BrokenStatus != null) ? CarDamage.BrokenStatus(v) : "BROKEN DOWN");
				break;
			case CarDamage.Condition.Critical:
			{
				float f = ((carDamage != null) ? carDamage.SecondsToBreakdown : 0f);
				int num3 = ((!float.IsInfinity(f)) ? Mathf.CeilToInt(f) : 0);
				text = "ENGINE CRITICAL  //  GET TO A MECHANIC" + ((num3 > 0) ? ("  ~" + num3 / 60 + ":" + (num3 % 60).ToString("00")) : "");
				break;
			}
			}
		}
		float num4 = ((text == null) ? 0f : ((condition == CarDamage.Condition.Broken || flag2) ? 1f : ((Mathf.Sin(Time.unscaledTime * 5f) > -0.3f) ? 1f : 0.6f)));
		if (text != null && _carWarn.text != text)
		{
			_carWarn.text = text;
		}
		_carWarnBg.color = HUDTheme.Hot.Alpha(0.85f * num4);
		_carWarn.color = Color.white.Alpha(num4);
	}

	private static string KindName(CityVehicle v)
	{
		if (v.Model == null)
		{
			return "CAR";
		}
		return (v.Model.kind != CityCarFactory.Kind.Suv) ? v.Model.kind.ToString().ToUpperInvariant() : "SUV";
	}

	private static void SetLamp(Image bg, Text t, bool on, Color c)
	{
		bg.color = (on ? c.Alpha(0.9f) : HUDTheme.TrackBg);
		t.color = (on ? new Color(0.02f, 0.03f, 0.05f) : HUDTheme.TextDim.Alpha(0.7f));
	}

	private static float Angle(float t)
	{
		return 120f - 240f * Mathf.Clamp01(t);
	}

	private static Vector2 Dir(float angle)
	{
		float f = angle * (MathF.PI / 180f);
		return new Vector2(0f - Mathf.Sin(f), Mathf.Cos(f));
	}

	private static Image Arc(string name, RectTransform parent, float size, int thickness, Color color, float from, float to)
	{
		Image image = Img(name, parent, Ring(Mathf.RoundToInt((float)thickness * 256f / size)), color);
		image.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
		image.type = Image.Type.Filled;
		image.fillMethod = Image.FillMethod.Radial360;
		image.fillOrigin = 0;
		image.fillClockwise = true;
		SetArc(image, from, to);
		return image;
	}

	private static void SetArc(Image img, float from, float to)
	{
		from = Mathf.Clamp01(from);
		to = Mathf.Clamp01(Mathf.Max(from, to));
		float num = 60f + 240f * from;
		img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 0f - num);
		img.fillAmount = (to - from) * 240f / 360f;
	}

	private static Image Img(string name, Transform parent, Sprite sprite, Color color)
	{
		Image image = HUDTheme.Img(name, parent, sprite, color);
		image.raycastTarget = false;
		return image;
	}

	private static Text Label(string name, Transform parent, string text, Font font, int size, Color color, TextAnchor align)
	{
		return DeviceUI.Text(parent, text, font, size, color, align, wrap: false, name);
	}

	private static Sprite Ring(int px)
	{
		px = Mathf.Clamp(px, 1, 120);
		if (Rings.TryGetValue(px, out var value) && value != null)
		{
			return value;
		}
		Texture2D texture2D = new Texture2D(256, 256, TextureFormat.RGBA32, mipChain: false)
		{
			name = "VehicleHUD_Ring" + px,
			wrapMode = TextureWrapMode.Clamp,
			hideFlags = HideFlags.DontSave
		};
		Color32[] array = new Color32[65536];
		float num = 127f - (float)px * 0.5f;
		for (int i = 0; i < 256; i++)
		{
			for (int j = 0; j < 256; j++)
			{
				float num2 = Mathf.Abs(new Vector2((float)j + 0.5f - 128f, (float)i + 0.5f - 128f).magnitude - num) - (float)px * 0.5f;
				array[i * 256 + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(Mathf.Clamp01(0.5f - num2) * 255f));
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
		value = Sprite.Create(texture2D, new Rect(0f, 0f, 256f, 256f), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
		value.hideFlags = HideFlags.DontSave;
		Rings[px] = value;
		return value;
	}
}
