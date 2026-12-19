using System.Text;
using Bounties;
using CyberpunkCity;
using Devices;
using GameHUD;
using Progression;
using UnityEngine;
using UnityEngine.UI;

namespace Vehicles;

public sealed class FirstCarControlsHint : MonoBehaviour
{
	public const string Stat = "tip-car-controls";

	private const float MovingSpeed = 1.5f;

	private const float CardW = 1060f;

	private static FirstCarControlsHint _instance;

	private Canvas _canvas;

	private CanvasGroup _group;

	private RectTransform _panel;

	private Text _title;

	private Text _device;

	private Text _rows;

	private Text _foot;

	private float _alpha;

	private int _builtVersion = -1;

	private int _builtAccess = -1;

	private bool _builtPad;

	public static bool Pending
	{
		get
		{
			double num = PlayerProgress.Stat("tip-car-controls");
			if (num >= 1.0)
			{
				return num < 2.0;
			}
			return false;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Install()
	{
		OwnedCars.Bought -= OnBought;
		OwnedCars.Bought += OnBought;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Boot()
	{
		Ensure();
	}

	private static void Ensure()
	{
		if (!(_instance != null))
		{
			GameObject obj = new GameObject("[First Car Controls]");
			Object.DontDestroyOnLoad(obj);
			_instance = obj.AddComponent<FirstCarControlsHint>();
		}
	}

	private static void OnBought(OwnedCarData car)
	{
		if (!(PlayerProgress.Stat("tip-car-controls") >= 1.0))
		{
			PlayerProgress.SetStatAtLeast("tip-car-controls", (OwnedCars.Count <= 1) ? 1.0 : 2.0);
			Ensure();
		}
	}

	public static void ShowForTest()
	{
		PlayerProgress.SetStatAtLeast("tip-car-controls", 1.0);
		Ensure();
	}

	private void Update()
	{
		bool flag = Pending && CityPlayerController.Active != null;
		if (flag)
		{
			CityPlayerDriver local = CityPlayerDriver.Local;
			if (local != null && local.InVehicle && !local.IsPassenger && local.Vehicle != null && local.Vehicle.Speed > 1.5f)
			{
				PlayerProgress.SetStatAtLeast("tip-car-controls", 2.0);
				flag = false;
			}
		}
		bool flag2 = flag && !CityPlayerController.UIWantsCursor && Time.timeScale > 0f;
		if (flag2 && _canvas == null)
		{
			Build();
		}
		if (_canvas == null)
		{
			return;
		}
		_alpha = Mathf.MoveTowards(_alpha, flag2 ? 1f : 0f, Time.unscaledDeltaTime * (flag2 ? 4f : 2.5f));
		_group.alpha = _alpha;
		bool flag3 = _alpha > 0.001f;
		if (_canvas.enabled != flag3)
		{
			_canvas.enabled = flag3;
		}
		if (flag3)
		{
			bool flag4 = Keybinds.UsingGamepad && Keybinds.GamepadConnected;
			if (_builtVersion != Keybinds.Version || _builtPad != flag4 || _builtAccess != UIAccess.Version)
			{
				Refresh(flag4);
			}
			float num = (1f - Mathf.SmoothStep(0f, 1f, _alpha)) * 18f;
			float num2 = Mathf.Max(104f, FirstBountyGuide.BottomEdge + 12f);
			_panel.anchoredPosition = new Vector2(0f, 0f - num2 + num);
		}
	}

	private void Refresh(bool pad)
	{
		_builtAccess = UIAccess.Version;
		_builtVersion = Keybinds.Version;
		_builtPad = pad;
		string k = HUDTheme.Hex(HUDTheme.Accent);
		_device.text = DeviceUI.Track(pad ? "CONTROLLER" : "KEYBOARD & MOUSE");
		StringBuilder stringBuilder = new StringBuilder(256);
		stringBuilder.Append(N(GameAction.Accelerate)).Append(" Throttle     ").Append(N(GameAction.BrakeReverse))
			.Append(" Brake / Reverse     ")
			.Append(Key(Keybinds.SteerPrompt()))
			.Append(" Steer     ")
			.Append(N(GameAction.Handbrake))
			.Append(" Handbrake\n")
			.Append(N(GameAction.ExitVehicle))
			.Append(" Get out     ")
			.Append(N(GameAction.CarCamera))
			.Append(" Camera     ")
			.Append(N(GameAction.Headlights))
			.Append(" Lights     ")
			.Append(N(GameAction.Horn))
			.Append(" Horn     ")
			.Append(N(GameAction.FlipCar))
			.Append(" Flip over     ")
			.Append(Key(Keybinds.LookPrompt()))
			.Append(" Look around");
		_rows.text = stringBuilder.ToString();
		_foot.text = "Walk up to your new ride and press " + N(GameAction.Interact) + " to get in. This card goes away once you drive off.";
		float num = Mathf.Ceil(Mathf.Max(30f, _rows.preferredHeight));
		float num2 = Mathf.Ceil(Mathf.Max(22f, _foot.preferredHeight));
		_rows.rectTransform.sizeDelta = new Vector2(1020f, num);
		_foot.rectTransform.sizeDelta = new Vector2(1020f, num2);
		_panel.sizeDelta = new Vector2(1060f, 48f + num + 12f + num2 + 14f);
		string Key(string name)
		{
			return "<color=#" + k + "><b>" + name + "</b></color>";
		}
		string N(GameAction a)
		{
			return Key(Keybinds.Name(a));
		}
	}

	private void Build()
	{
		GameObject gameObject = new GameObject("First Car Controls", typeof(RectTransform))
		{
			layer = 5
		};
		gameObject.transform.SetParent(base.transform, worldPositionStays: false);
		_canvas = gameObject.AddComponent<Canvas>();
		_canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		_canvas.sortingOrder = 55;
		CanvasScaler canvasScaler = gameObject.AddComponent<CanvasScaler>();
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
		canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
		canvasScaler.matchWidthOrHeight = 0.5f;
		UIAccess.MarkHud(canvasScaler);
		_group = gameObject.AddComponent<CanvasGroup>();
		_group.alpha = 0f;
		_group.blocksRaycasts = false;
		_group.interactable = false;
		Color accent = HUDTheme.Accent;
		_panel = HUDTheme.Rect("Card", gameObject.transform).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(1060f, 150f));
		DeviceUI.Img(_panel, accent.Alpha(0.08f), DeviceUI.Glow, "Glow").rectTransform.FillParent(-40f, -30f, -40f, -30f);
		DeviceUI.Img(_panel, new Color(0.015f, 0.022f, 0.035f, 0.9f), DeviceUI.Chamfer, "Back").rectTransform.FillParent();
		DeviceUI.Img(_panel, accent.Alpha(0.55f), DeviceUI.ChamferBorder, "Frame").rectTransform.FillParent();
		DeviceUI.Img(_panel, accent, null, "Accent Bar").rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -16f), new Vector2(4f, 22f));
		_title = DeviceUI.Text(_panel, DeviceUI.Track("DRIVING CONTROLS"), DeviceFonts.Display, 16, Color.white, TextAnchor.MiddleLeft, wrap: false, "Title");
		_title.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -12f), new Vector2(520f, 30f));
		_device = DeviceUI.Text(_panel, "", DeviceFonts.Display, 13, accent, TextAnchor.MiddleRight, wrap: false, "Device");
		_device.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-26f, -12f), new Vector2(400f, 30f));
		_rows = DeviceUI.Text(_panel, "", DeviceFonts.BodyBold, 22, Color.white, TextAnchor.MiddleCenter, wrap: true, "Controls");
		_rows.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -48f), new Vector2(1020f, 60f));
		_rows.lineSpacing = 1.15f;
		HUDTheme.AddShadow(_rows, 1.5f, 0.9f);
		_foot = DeviceUI.Text(_panel, "", DeviceFonts.Body, 17, HUDTheme.TextDim, TextAnchor.MiddleCenter, wrap: true, "Hint");
		_foot.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(1020f, 24f));
		_canvas.enabled = false;
		_alpha = 0f;
		_builtVersion = -1;
	}
}
