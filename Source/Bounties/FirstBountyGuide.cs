using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using GameMenu;
using Progression;
using UnityEngine;
using UnityEngine.UI;
using Voices;

namespace Bounties;

public sealed class FirstBountyGuide : MonoBehaviour
{
	public const string Stat = "tip-first-bounty";

	private const float AtStationRange = 45f;

	private const float CardW = 1120f;

	private static FirstBountyGuide _instance;

	private static BountyDefinition _def;

	private int _done;

	private float _finishedAt = -1f;

	private bool _subscribed;

	private int _voiced;

	private const string LineDown = "Target down. HSC pays for the body, not the kill. Pick it up and bring it to a police station.";

	private const string LinePicked = "Body secured. Carry it, put it in a car's trunk, or ride a motorbike with it on your back. Follow the waypoint to the police station.";

	private const string LineStation = "Police station ahead. Carry the body to the front desk and hand it over to the sergeant.";

	private const string LinePaid = "Bounty paid. That's the job, hunter.";

	private VoiceLine _speaking;

	private Canvas _canvas;

	private CanvasGroup _group;

	private RectTransform _panel;

	private Text _title;

	private Text _device;

	private Text _foot;

	private readonly Text[] _stepTitle = new Text[3];

	private readonly Text[] _stepText = new Text[3];

	private readonly Image[] _box = new Image[3];

	private readonly Image[] _tick = new Image[3];

	private readonly RectTransform[] _row = new RectTransform[3];

	private Image _pulse;

	private float _alpha;

	private int _builtVersion = -1;

	private int _builtAccess = -1;

	private int _builtState = -1;

	private bool _builtPad;

	public static bool Pending
	{
		get
		{
			double num = PlayerProgress.Stat("tip-first-bounty");
			if (num >= 1.0)
			{
				return num < 2.0;
			}
			return false;
		}
	}

	public static int DoneMask
	{
		get
		{
			if (!(_instance != null))
			{
				return 0;
			}
			return _instance._done;
		}
	}

	public static bool Showing
	{
		get
		{
			if (_instance != null && _instance._canvas != null && _instance._canvas.enabled)
			{
				return _instance._group.alpha > 0.5f;
			}
			return false;
		}
	}

	public static float BottomEdge
	{
		get
		{
			if (!(_instance != null) || !(_instance._canvas != null) || !_instance._canvas.enabled || !(_instance._panel != null))
			{
				return 0f;
			}
			return (0f - _instance._panel.anchoredPosition.y + _instance._panel.sizeDelta.y) * _instance._group.alpha;
		}
	}

	private static bool VoiceOn
	{
		get
		{
			try
			{
				return GameSettings.Current.tutorialVoice;
			}
			catch
			{
				return true;
			}
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_instance = null;
		_def = null;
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
			GameObject obj = new GameObject("[First Bounty Guide]");
			UnityEngine.Object.DontDestroyOnLoad(obj);
			_instance = obj.AddComponent<FirstBountyGuide>();
		}
	}

	public static void OnBountyDown(BountyDefinition def)
	{
		if (!(def == null) && !(PlayerProgress.Stat("tip-first-bounty") >= 2.0))
		{
			bool first = PlayerProgress.Stat("tip-first-bounty") < 1.0;
			PlayerProgress.SetStatAtLeast("tip-first-bounty", 1.0);
			_def = def;
			Ensure();
			_instance.Restart(first);
		}
	}

	private void OnEnable()
	{
		Subscribe();
	}

	private void OnDisable()
	{
		BountyManager.Paid -= OnPaid;
		_subscribed = false;
	}

	private void Subscribe()
	{
		if (!_subscribed)
		{
			_subscribed = true;
			BountyManager.Paid -= OnPaid;
			BountyManager.Paid += OnPaid;
		}
	}

	private void Restart(bool first)
	{
		Subscribe();
		_done = 0;
		_finishedAt = -1f;
		_builtVersion = -1;
		if (first)
		{
			_voiced = 0;
			Say(0, "Target down. HSC pays for the body, not the kill. Pick it up and bring it to a police station.");
		}
	}

	private void OnPaid(BountyDefinition def, long amount)
	{
		if (Pending)
		{
			_done |= 7;
			_finishedAt = Time.unscaledTime;
			PlayerProgress.SetStatAtLeast("tip-first-bounty", 2.0);
			_builtVersion = -1;
			Say(3, "Bounty paid. That's the job, hunter.");
		}
	}

	private static BountyBody Body()
	{
		BountyBody bountyBody = BountyBody.Find(_def);
		if (bountyBody != null)
		{
			return bountyBody;
		}
		BountyBody carriedByLocal = BountyBody.CarriedByLocal;
		if (carriedByLocal != null)
		{
			return carriedByLocal;
		}
		foreach (BountyBody value in BountyBody.All.Values)
		{
			if (value != null)
			{
				return value;
			}
		}
		return null;
	}

	private void Update()
	{
		bool flag = _finishedAt >= 0f && Time.unscaledTime - _finishedAt < 4f;
		bool flag2 = (Pending || flag) && CityPlayerController.Active != null;
		BountyBody bountyBody = null;
		if (flag2 && !flag)
		{
			bountyBody = Body();
			if (bountyBody == null && (_def == null || BountyManager.ProofCount(_def) == 0))
			{
				flag2 = false;
			}
			if (bountyBody != null)
			{
				_def = bountyBody.Definition;
			}
			Track(bountyBody);
		}
		bool flag3 = flag2 && !CityPlayerController.UIWantsCursor && Time.timeScale > 0f;
		if (flag3 && _canvas == null)
		{
			Build();
		}
		if (_canvas == null)
		{
			return;
		}
		_alpha = Mathf.MoveTowards(_alpha, flag3 ? 1f : 0f, Time.unscaledDeltaTime * (flag3 ? 4f : 2f));
		_group.alpha = _alpha;
		bool flag4 = _alpha > 0.001f;
		if (_canvas.enabled != flag4)
		{
			_canvas.enabled = flag4;
		}
		if (flag4)
		{
			bool flag5 = Keybinds.UsingGamepad && Keybinds.GamepadConnected;
			int num = _done | (flag ? 8 : 0) | ((bountyBody != null && bountyBody.HeldByLocal) ? 16 : 0) | ((bountyBody != null && bountyBody.Mode == BodyMode.Trunk) ? 32 : 0);
			if (_builtVersion != Keybinds.Version || _builtPad != flag5 || _builtAccess != UIAccess.Version || _builtState != num)
			{
				Refresh(flag5, num);
			}
			float num2 = (1f - Mathf.SmoothStep(0f, 1f, _alpha)) * 18f;
			_panel.anchoredPosition = new Vector2(0f, -104f + num2);
			if (_pulse != null)
			{
				float num3 = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f);
				_pulse.color = HUDTheme.Accent.Alpha(0.25f + 0.35f * num3);
			}
		}
	}

	private void Track(BountyBody body)
	{
		if (body == null)
		{
			return;
		}
		if ((body.HeldByLocal || BountyManager.BodySecured(body.Definition) || (body.Mode == BodyMode.Trunk && body.Vehicle != null && Near(body.Vehicle.transform.position, 12f))) && (_done & 1) == 0)
		{
			_done |= 1;
			Say(1, "Body secured. Carry it, put it in a car's trunk, or ride a motorbike with it on your back. Follow the waypoint to the police station.");
		}
		if ((_done & 1) != 0 && (_done & 2) == 0 && (body.HeldByLocal || BountyManager.BodySecured(body.Definition)))
		{
			CityPlayerController active = CityPlayerController.Active;
			Vector3? vector = ((BountyManager.NearestStation != null && active != null) ? BountyManager.NearestStation(active.transform.position) : ((Vector3?)null));
			if (vector.HasValue && (vector.Value - active.transform.position).sqrMagnitude < 2025f)
			{
				_done |= 2;
				Say(2, "Police station ahead. Carry the body to the front desk and hand it over to the sergeant.");
			}
		}
	}

	private static bool Near(Vector3 p, float r)
	{
		CityPlayerController active = CityPlayerController.Active;
		if (active != null)
		{
			return (active.transform.position - p).sqrMagnitude < r * r;
		}
		return false;
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> Script()
	{
		yield return new ScriptedLine(VoiceCast.System, "Target down. HSC pays for the body, not the kill. Pick it up and bring it to a police station.", null, "First bounty guide: the Neural OS explains turning a body in");
		yield return new ScriptedLine(VoiceCast.System, "Body secured. Carry it, put it in a car's trunk, or ride a motorbike with it on your back. Follow the waypoint to the police station.", null, "First bounty guide: the Neural OS explains turning a body in");
		yield return new ScriptedLine(VoiceCast.System, "Police station ahead. Carry the body to the front desk and hand it over to the sergeant.", null, "First bounty guide: the Neural OS explains turning a body in");
		yield return new ScriptedLine(VoiceCast.System, "Bounty paid. That's the job, hunter.", null, "First bounty guide: the Neural OS explains turning a body in");
	}

	private void Say(int bit, string line)
	{
		if ((_voiced & (1 << bit)) != 0)
		{
			return;
		}
		_voiced |= 1 << bit;
		if (!VoiceOn || string.IsNullOrEmpty(line))
		{
			return;
		}
		try
		{
			if (_speaking != null && !_speaking.Done)
			{
				_speaking.Stop();
			}
			_speaking = Voice.Say(VoiceCast.System, line);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	private void Refresh(bool pad, int state)
	{
		_builtAccess = UIAccess.Version;
		_builtVersion = Keybinds.Version;
		_builtPad = pad;
		_builtState = state;
		string k = HUDTheme.Hex(HUDTheme.Accent);
		bool flag = (state & 8) != 0;
		bool flag2 = (state & 0x20) != 0;
		string text = ((_def != null) ? _def.subjectName : "the target");
		_title.text = DeviceUI.Track(flag ? "BOUNTY TURNED IN" : "FIRST BOUNTY DOWN  //  WHAT NOW");
		_device.text = DeviceUI.Track(pad ? "CONTROLLER" : "KEYBOARD & MOUSE");
		string[] array = new string[3] { "PICK UP THE BODY", "GET IT TO A POLICE STATION", "HAND IT OVER AT THE FRONT DESK" };
		string[] array2 = new string[3]
		{
			"Walk up to " + text + "'s body and press " + N(GameAction.Interact) + ". Your character crouches and lifts it onto their shoulder.",
			"Follow the <color=#" + HUDTheme.Hex(HUDTheme.Warn) + "><b>POLICE STATION</b></color> waypoint. Carry it on foot (slower, no weapons), put it in a car's trunk (" + N(GameAction.Interact) + " at the back of the car, or just get in), or ride a motorbike with it on your back." + (flag2 ? (" Take it back out of the trunk with " + N(GameAction.Interact) + " at the back of the car.") : ""),
			"Carry it inside to the desk sergeant and press " + N(GameAction.Interact) + ", or put it down at the desk (" + N(GameAction.DropItem) + "). HSC pays straight into your bank."
		};
		int num = (((_done & 1) != 0) ? (((_done & 2) == 0) ? 1 : (((_done & 4) == 0) ? 2 : 3)) : 0);
		if (num == 1 && (state & 0x10) == 0 && !flag2)
		{
			num = 0;
		}
		float num2 = -52f;
		for (int i = 0; i < 3; i++)
		{
			bool flag3 = (_done & (1 << i)) != 0 && (i != 0 || num != 0);
			bool flag4 = i == num;
			_stepTitle[i].text = i + 1 + "  " + DeviceUI.Track(array[i]) + (flag3 ? ("   <color=#" + HUDTheme.Hex(HUDTheme.Heal) + ">DONE</color>") : "");
			_stepTitle[i].color = (flag4 ? Color.white : (flag3 ? HUDTheme.TextDim : HUDTheme.TextDim.Alpha(0.85f)));
			_stepText[i].text = array2[i];
			_stepText[i].color = (flag4 ? HUDTheme.TextMain : HUDTheme.TextDim.Alpha(flag3 ? 0.7f : 0.9f));
			_tick[i].enabled = flag3;
			_box[i].color = (flag4 ? HUDTheme.Accent : HUDTheme.TextDim).Alpha(flag4 ? 0.9f : 0.5f);
			if (flag4 && _pulse != null)
			{
				_pulse.rectTransform.SetParent(_box[i].rectTransform, worldPositionStays: false);
			}
			if (_pulse != null && flag4)
			{
				_pulse.enabled = true;
			}
			RectTransform rectTransform = _stepText[i].rectTransform;
			rectTransform.sizeDelta = new Vector2(1010f, 30f);
			float num3 = Mathf.Ceil(Mathf.Max(24f, _stepText[i].preferredHeight));
			rectTransform.sizeDelta = new Vector2(1010f, num3);
			float num4 = 32f + num3 + 10f;
			_row[i].anchoredPosition = new Vector2(0f, num2);
			_row[i].sizeDelta = new Vector2(1080f, num4);
			num2 -= num4 + 6f;
		}
		if (_pulse != null && num > 2)
		{
			_pulse.enabled = false;
		}
		_foot.text = (flag ? "That's the job. Every bounty works this way: take the body to the police." : ("Put the body down any time with " + N(GameAction.DropItem) + " (or " + N(GameAction.Interact) + " with nothing in front of you)."));
		float num5 = Mathf.Ceil(Mathf.Max(22f, _foot.preferredHeight));
		_foot.rectTransform.sizeDelta = new Vector2(1080f, num5);
		_panel.sizeDelta = new Vector2(1120f, 0f - num2 + 6f + num5 + 16f);
		string Key(string name)
		{
			return "<color=#" + k + "><b>" + name + "</b></color>";
		}
		string N(GameAction a)
		{
			return Key(pad ? Keybinds.PadName(a) : Keybinds.KeyName(a));
		}
	}

	private void Build()
	{
		GameObject gameObject = new GameObject("First Bounty Guide", typeof(RectTransform))
		{
			layer = 5
		};
		gameObject.transform.SetParent(base.transform, worldPositionStays: false);
		_canvas = gameObject.AddComponent<Canvas>();
		_canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		_canvas.sortingOrder = 56;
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
		_panel = HUDTheme.Rect("Card", gameObject.transform).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(1120f, 300f));
		DeviceUI.Img(_panel, accent.Alpha(0.08f), DeviceUI.Glow, "Glow").rectTransform.FillParent(-40f, -30f, -40f, -30f);
		DeviceUI.Img(_panel, new Color(0.015f, 0.022f, 0.035f, 0.92f), DeviceUI.Chamfer, "Back").rectTransform.FillParent();
		DeviceUI.Img(_panel, accent.Alpha(0.6f), DeviceUI.ChamferBorder, "Frame").rectTransform.FillParent();
		DeviceUI.Img(_panel, HUDTheme.Warn, null, "Accent Bar").rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -16f), new Vector2(4f, 22f));
		_title = DeviceUI.Text(_panel, "", DeviceFonts.Display, 18, Color.white, TextAnchor.MiddleLeft, wrap: false, "Title");
		_title.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -12f), new Vector2(700f, 30f));
		_device = DeviceUI.Text(_panel, "", DeviceFonts.Display, 13, accent, TextAnchor.MiddleRight, wrap: false, "Device");
		_device.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-26f, -12f), new Vector2(360f, 30f));
		for (int i = 0; i < 3; i++)
		{
			RectTransform rectTransform = HUDTheme.Rect("Step " + (i + 1), _panel).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -52f - (float)i * 80f), new Vector2(1080f, 74f));
			_row[i] = rectTransform;
			_box[i] = DeviceUI.Img(rectTransform, accent, DeviceUI.ChamferBorder, "Box");
			_box[i].rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -4f), new Vector2(26f, 26f));
			_tick[i] = DeviceUI.Img(_box[i].rectTransform, HUDTheme.Heal, DeviceUI.Chamfer, "Tick");
			_tick[i].rectTransform.FillParent(5f, 5f, 5f, 5f);
			_tick[i].enabled = false;
			_stepTitle[i] = DeviceUI.Text(rectTransform, "", DeviceFonts.BodyBold, 22, Color.white, TextAnchor.MiddleLeft, wrap: false, "Title");
			_stepTitle[i].rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(54f, -2f), new Vector2(1010f, 30f));
			HUDTheme.AddShadow(_stepTitle[i], 1.5f, 0.9f);
			_stepText[i] = DeviceUI.Text(rectTransform, "", DeviceFonts.Body, 19, HUDTheme.TextMain, TextAnchor.UpperLeft, wrap: true);
			_stepText[i].rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(54f, -34f), new Vector2(1010f, 30f));
			_stepText[i].lineSpacing = 1.1f;
			HUDTheme.AddShadow(_stepText[i], 1.2f, 0.8f);
		}
		_pulse = DeviceUI.Img(_box[0].rectTransform, accent.Alpha(0.4f), DeviceUI.Glow, "Pulse");
		_pulse.rectTransform.FillParent(-10f, -10f, -10f, -10f);
		_foot = DeviceUI.Text(_panel, "", DeviceFonts.Body, 17, HUDTheme.TextDim, TextAnchor.MiddleCenter, wrap: true, "Hint");
		_foot.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(1080f, 24f));
		_canvas.enabled = false;
		_alpha = 0f;
		_builtVersion = -1;
	}

	public static void ShowForTest(BountyDefinition def)
	{
		OnBountyDown(def);
	}
}
