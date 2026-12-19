using System;
using System.Collections.Generic;
using CyberpunkCity;
using GameHUD;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Devices;

public class DeviceScreen : MonoBehaviour
{
	public static float HoloAppOpacity = 0.84f;

	private static readonly Color HoloStatusBg = new Color(0.01f, 0.045f, 0.07f, 0.72f);

	private static readonly Color HoloGlass = new Color(0.008f, 0.05f, 0.075f, 0.8f);

	private static readonly Color HoloEdge = DeviceUI.Hex("#7fe8ff");

	private const float HoloScale = 0.9f;

	private static readonly Vector2 HoloPanel = new Vector2(1602f, 924f);

	private const float HoloLift = 206f;

	private const float HoloOpenTime = 0.36f;

	private const float HoloCloseTime = 0.2f;

	private RectTransform _root;

	private RectTransform _sweepRt;

	private CanvasGroup _panelGroup;

	private HoloBeam _beam;

	private Image _emitterGlow;

	private Image _emitterCore;

	private Image _baseLine;

	private RawImage _scan;

	private float _holoT = -0.22f;

	private float _closeT = -1f;

	private float _nextGlitch;

	private float _glitchEnd;

	private Vector2 _glitch;

	private static readonly Color Bezel = DeviceUI.Hex("#0c0f14");

	private static readonly Color BezelEdge = DeviceUI.Hex("#2b3644");

	private static readonly Color StatusBg = DeviceUI.Hex("#03060a");

	private static readonly Color ShellText = DeviceUI.Hex("#c2dcec");

	private static readonly Color ShellDim = DeviceUI.Hex("#5a7385");

	private static readonly Color ShellAccent = DeviceUI.Hex("#5fd4ff");

	private Canvas _canvas;

	private CanvasGroup _group;

	private RectTransform _device;

	private RectTransform _screen;

	private RectTransform _home;

	private RectTransform _appHost;

	private RectTransform _toastRoot;

	private Text _clock;

	private Text _appTitle;

	private Text _user;

	private Text _homeClock;

	private Text _homeDate;

	private Text _homeWelcome;

	private GameObject _homeButton;

	private List<DeviceApp> _apps = new List<DeviceApp>();

	private readonly List<(DeviceApp app, GameObject badge, Text count)> _badges = new List<(DeviceApp, GameObject, Text)>();

	private float _nextBadge;

	private readonly List<(RectTransform rt, CanvasGroup g, float born)> _toasts = new List<(RectTransform, CanvasGroup, float)>();

	private float _openT;

	private bool _closing;

	private bool _hadPlayer;

	private int _lastMinute = -1;

	public static readonly HashSet<string> LaptopApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "HSC" };

	public static DeviceScreen Current { get; private set; }

	public static bool IsOpen => Current != null;

	public DeviceKind Kind { get; private set; }

	public DeviceApp ActiveApp { get; private set; }

	public IReadOnlyList<DeviceApp> Apps => _apps;

	public bool IsHologram => Kind == DeviceKind.Armband;

	public bool IsClosing => _closing;

	public Vector2 AppAreaSize
	{
		get
		{
			if (!(_appHost != null))
			{
				return Vector2.zero;
			}
			return _appHost.rect.size;
		}
	}

	public bool Dedicated
	{
		get
		{
			if (Kind == DeviceKind.Laptop && LaptopApps.Count > 0)
			{
				return _apps.Count == 1;
			}
			return false;
		}
	}

	public static event Action<DeviceScreen> Opened;

	public static event Action<DeviceScreen> Closed;

	private void BuildHoloFrame(RectTransform root)
	{
		_root = root;
		DeviceUI.Img(root, new Color(0f, 0.012f, 0.025f, 1f), HoloArt.Vignette, "Vignette", raycast: true).rectTransform.FillParent();
		DeviceUI.Img(root, ShellAccent.Alpha(0.03f), null, "Tint").rectTransform.FillParent();
		RectTransform rectTransform = DeviceUI.Rect(root, "Beam").FillParent();
		_beam = rectTransform.gameObject.AddComponent<HoloBeam>();
		_beam.color = HoloEdge;
		_beam.raycastTarget = false;
		_emitterGlow = DeviceUI.Img(root, HoloEdge.Alpha(0.55f), DeviceUI.Glow, "Emitter Glow");
		_emitterGlow.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 150f));
		_emitterCore = DeviceUI.Img(root, Color.Lerp(HoloEdge, Color.white, 0.6f), DeviceUI.Glow, "Emitter Core");
		_emitterCore.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f));
		_device = DeviceUI.Rect(root, "Hologram").Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 206f), HoloPanel);
		_device.localScale = new Vector3(0.03f, 0.006f, 1f) * 0.9f;
		_panelGroup = _device.gameObject.AddComponent<CanvasGroup>();
		_panelGroup.alpha = 0f;
		DeviceUI.Img(_device, HoloEdge.Alpha(0.12f), DeviceUI.Glow, "Aura").rectTransform.FillParent(-170f, -150f, -170f, -110f);
		_screen = DeviceUI.Rect(_device, "Screen").FillParent();
		DeviceUI.Img(_screen, HoloGlass, DeviceUI.Round, "Glass").rectTransform.FillParent();
		_screen.gameObject.AddComponent<RectMask2D>();
	}

	private void BuildHoloOverlay()
	{
		_scan = DeviceUI.Rect(_screen, "Scanlines").FillParent().gameObject.AddComponent<RawImage>();
		_scan.texture = HoloArt.Scanlines;
		_scan.color = new Color(0f, 0.02f, 0.03f, 0.26f);
		_scan.raycastTarget = false;
		_scan.uvRect = new Rect(0f, 0f, 1f, HoloPanel.y / 4f);
		Image image = DeviceUI.Img(_screen, HoloEdge.Alpha(0.045f), DeviceUI.GradientV, "Sweep");
		_sweepRt = image.rectTransform;
		_sweepRt.anchorMin = new Vector2(0f, 1f);
		_sweepRt.anchorMax = new Vector2(1f, 1f);
		_sweepRt.pivot = new Vector2(0.5f, 0f);
		_sweepRt.sizeDelta = new Vector2(0f, 240f);
		DeviceUI.Img(_device, HoloEdge.Alpha(0.2f), DeviceUI.RoundBorder, "Edge Glow").rectTransform.FillParent(-4f, -4f, -4f, -4f);
		DeviceUI.Img(_device, HoloEdge.Alpha(0.85f), DeviceUI.RoundBorder, "Edge").rectTransform.FillParent();
		for (int i = 0; i < 4; i++)
		{
			Vector2 anchor = new Vector2(i % 2, i / 2);
			Vector2 vector = new Vector2((anchor.x > 0.5f) ? 1f : (-1f), (anchor.y > 0.5f) ? 1f : (-1f));
			Image image2 = DeviceUI.Img(_device, HoloEdge, null, "Bracket");
			image2.rectTransform.Anchor(anchor, new Vector2(anchor.x, 0.5f), new Vector2(vector.x * 10f, vector.y * 10f), new Vector2(58f, 3f));
			Image image3 = DeviceUI.Img(_device, HoloEdge, null, "Bracket");
			image3.rectTransform.Anchor(anchor, new Vector2(0.5f, anchor.y), new Vector2(vector.x * 10f, vector.y * 10f), new Vector2(3f, 58f));
			image2.rectTransform.pivot = new Vector2((anchor.x > 0.5f) ? 1f : 0f, 0.5f);
			image3.rectTransform.pivot = new Vector2(0.5f, (anchor.y > 0.5f) ? 1f : 0f);
			image2.rectTransform.anchoredPosition = new Vector2(vector.x * 11.5f, vector.y * 10f);
			image3.rectTransform.anchoredPosition = new Vector2(vector.x * 10f, vector.y * 11.5f);
		}
		_baseLine = DeviceUI.Img(_device, HoloEdge, DeviceUI.GradientH, "Base Line");
		_baseLine.rectTransform.anchorMin = new Vector2(-0.04f, 0f);
		_baseLine.rectTransform.anchorMax = new Vector2(1.04f, 0f);
		_baseLine.rectTransform.pivot = new Vector2(0.5f, 0.5f);
		_baseLine.rectTransform.sizeDelta = new Vector2(0f, 5f);
		_baseLine.rectTransform.anchoredPosition = Vector2.zero;
		_nextGlitch = Time.unscaledTime + UnityEngine.Random.Range(3f, 7f);
	}

	private void BuildHoloWallpaper(RectTransform home)
	{
		DeviceUI.Img(home, ShellAccent.Alpha(0.06f), DeviceUI.GradientV, "Wash").rectTransform.FillParent();
		for (int i = 1; i < 20; i++)
		{
			Image image = DeviceUI.Img(home, ShellAccent.Alpha(0.035f), null, "Grid");
			image.rectTransform.anchorMin = new Vector2((float)i / 20f, 0f);
			image.rectTransform.anchorMax = new Vector2((float)i / 20f, 1f);
			image.rectTransform.sizeDelta = new Vector2(1f, 0f);
		}
		for (int j = 1; j < 11; j++)
		{
			Image image2 = DeviceUI.Img(home, ShellAccent.Alpha(0.022f + 0.02f * (1f - (float)j / 11f)), null, "Grid");
			image2.rectTransform.anchorMin = new Vector2(0f, (float)j / 11f);
			image2.rectTransform.anchorMax = new Vector2(1f, (float)j / 11f);
			image2.rectTransform.sizeDelta = new Vector2(0f, 1f);
		}
		DeviceUI.Img(home, ShellAccent.Alpha(0.08f), DeviceUI.Ring, "Ring").rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-150f, -110f), new Vector2(230f, 230f));
		DeviceUI.Img(home, ShellAccent.Alpha(0.05f), DeviceUI.Ring, "Ring").rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-150f, -110f), new Vector2(150f, 150f));
		DeviceUI.Text(home, "NEXUS", DeviceFonts.Heavy, 200, ShellAccent.Alpha(0.04f), TextAnchor.LowerRight).rectTransform.FillParent(0f, 0f, 30f, 10f);
	}

	private void HoloTick(float dt)
	{
		_holoT += dt / 0.36f;
		float num = Mathf.Clamp01(_holoT);
		_group.alpha = Mathf.Clamp01((_holoT + 0.22f) / 0.2f);
		float t = Smooth(0f, 0.32f, num);
		float t2 = Smooth(0.2f, 1f, num);
		float unscaledTime = Time.unscaledTime;
		float num2 = ((num < 1f) ? UnityEngine.Random.Range(0.55f, 1f) : 1f);
		float num3 = 0.975f + 0.025f * Mathf.Sin(unscaledTime * 31f) * Mathf.Sin(unscaledTime * 7.3f);
		if (num >= 1f && unscaledTime >= _nextGlitch)
		{
			_glitchEnd = unscaledTime + UnityEngine.Random.Range(0.04f, 0.11f);
			_nextGlitch = unscaledTime + UnityEngine.Random.Range(4f, 9f);
			_glitch = new Vector2(UnityEngine.Random.Range(-7f, 7f), UnityEngine.Random.Range(-2f, 2f));
		}
		bool num4 = unscaledTime < _glitchEnd;
		if (num4)
		{
			num2 = 0.8f;
		}
		Vector2 offset = (num4 ? _glitch : Vector2.zero);
		_device.localScale = new Vector3(Mathf.Lerp(0.03f, 1f, t), Mathf.Lerp(0.006f, 1f, t2), 1f) * 0.9f;
		_device.anchoredPosition = new Vector2(offset.x, 206f + offset.y);
		_panelGroup.alpha = Smooth(0f, 0.25f, num) * num2 * num3;
		if (_baseLine != null)
		{
			_baseLine.color = HoloEdge.Alpha(Mathf.Lerp(1f, 0.6f, t2));
		}
		ScrollHoloEffects(dt);
		UpdateBeam(Smooth(0f, 0.4f, num) * num2, offset);
	}

	private void StartHoloClose()
	{
		_closeT = 0f;
		if (_group != null)
		{
			_group.blocksRaycasts = false;
			_group.interactable = false;
		}
	}

	private void HoloCloseTick()
	{
		if (!(_closeT < 0f))
		{
			_closeT += Time.unscaledDeltaTime / 0.2f;
			float num = Mathf.Clamp01(_closeT);
			float num2 = Mathf.Clamp01(_holoT);
			float t = Smooth(0f, 0.6f, num);
			float t2 = Smooth(0.45f, 1f, num);
			_device.localScale = new Vector3(Mathf.Lerp(Mathf.Lerp(0.03f, 1f, num2), 0.02f, t2), Mathf.Lerp(num2, 0.006f, t), 1f) * 0.9f;
			_panelGroup.alpha = (1f - Smooth(0.55f, 1f, num)) * UnityEngine.Random.Range(0.7f, 1f);
			_group.alpha = Mathf.Min(_group.alpha, 1f - Smooth(0.35f, 1f, num));
			UpdateBeam(1f - num, Vector2.zero);
			if (num >= 1f)
			{
				UnityEngine.Object.Destroy(base.gameObject);
			}
		}
	}

	private void ScrollHoloEffects(float dt)
	{
		if (_scan != null)
		{
			Rect uvRect = _scan.uvRect;
			uvRect.y = Mathf.Repeat(uvRect.y - dt * 0.7f, 1f);
			uvRect.height = Mathf.Max(1f, _screen.rect.height / 4f);
			_scan.uvRect = uvRect;
		}
		if (_sweepRt != null)
		{
			float height = _screen.rect.height;
			float num = Mathf.Repeat(Time.unscaledTime / 4.6f, 1f);
			_sweepRt.anchoredPosition = new Vector2(0f, (0f - num) * (height + 480f) + 240f);
		}
	}

	private void UpdateBeam(float strength, Vector2 offset)
	{
		if (!(_beam == null))
		{
			float raised = 0f;
			Vector2 localPoint = default(Vector2);
			if (Armband.TryGetEmitterScreen(out var screen, out raised))
			{
				RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, (_canvas.renderMode == RenderMode.ScreenSpaceOverlay) ? null : _canvas.worldCamera, out localPoint);
			}
			float num = _root.rect.yMin + 206f + offset.y;
			bool flag = raised > 0.02f && strength > 0.01f && localPoint.y < num - 12f;
			_beam.enabled = flag;
			Image emitterGlow = _emitterGlow;
			bool flag2 = (_emitterCore.enabled = flag);
			emitterGlow.enabled = flag2;
			if (flag)
			{
				float num2 = HoloPanel.x * 0.5f * _device.localScale.x;
				float num3 = Mathf.Clamp01(strength) * raised;
				_beam.Set(localPoint, new Vector2(offset.x - num2 * 0.94f, num), new Vector2(offset.x + num2 * 0.94f, num), num3);
				_emitterGlow.rectTransform.anchoredPosition = localPoint;
				_emitterCore.rectTransform.anchoredPosition = localPoint;
				float num4 = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 9f);
				_emitterGlow.color = HoloEdge.Alpha(0.55f * num3 * num4);
				_emitterCore.color = Color.Lerp(HoloEdge, Color.white, 0.6f).Alpha(0.95f * num3);
			}
		}
	}

	private static float Smooth(float a, float b, float x)
	{
		return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Current = null;
		DeviceScreen.Opened = null;
		DeviceScreen.Closed = null;
	}

	public static DeviceScreen Open(DeviceKind kind, string app = null, string argument = null)
	{
		if (kind != DeviceKind.Laptop && kind != DeviceKind.Armband)
		{
			kind = DeviceKind.Laptop;
		}
		if (Current != null)
		{
			if (Current.Kind == kind)
			{
				if (!string.IsNullOrEmpty(app))
				{
					Current.Launch(app, argument);
				}
				return Current;
			}
			Current.Close();
		}
		DeviceScreen deviceScreen = new GameObject(kind.ToString() + " Screen", typeof(RectTransform)).AddComponent<DeviceScreen>();
		deviceScreen.Kind = kind;
		Current = deviceScreen;
		deviceScreen._hadPlayer = CityPlayerController.Active != null;
		deviceScreen.Build();
		deviceScreen.CaptureInput(on: true);
		DeviceScreen.Opened?.Invoke(deviceScreen);
		if (!string.IsNullOrEmpty(app) && deviceScreen.Launch(app, argument))
		{
			return deviceScreen;
		}
		if (deviceScreen.Dedicated)
		{
			deviceScreen.Launch(deviceScreen._apps[0], argument);
		}
		return deviceScreen;
	}

	public static void CloseCurrent()
	{
		if (Current != null)
		{
			Current.Close();
		}
	}

	public void Close()
	{
		if (!_closing)
		{
			_closing = true;
			CloseApp();
			CaptureInput(on: false);
			if (Current == this)
			{
				Current = null;
			}
			NetAccounts.SessionChanged -= RefreshShell;
			NetAccounts.DataChanged -= RefreshShell;
			DeviceScreen.Closed?.Invoke(this);
			if (IsHologram && base.isActiveAndEnabled)
			{
				StartHoloClose();
			}
			else
			{
				UnityEngine.Object.Destroy(base.gameObject);
			}
		}
	}

	private void OnDestroy()
	{
		NetAccounts.SessionChanged -= RefreshShell;
		NetAccounts.DataChanged -= RefreshShell;
		if (!_closing)
		{
			_closing = true;
			CloseApp();
			CaptureInput(on: false);
			if (Current == this)
			{
				Current = null;
			}
		}
	}

	private void CaptureInput(bool on)
	{
		if (on)
		{
			PlayerHUD active = PlayerHUD.Active;
			if (active != null && active.InventoryOpen)
			{
				active.SetInventoryOpen(open: false, relockCursor: false);
			}
			CityPlayerController.UIWantsCursor = true;
			CityPlayerController.UIWantsKeyboard = true;
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
			return;
		}
		CityPlayerController.UIWantsCursor = false;
		CityPlayerController.UIWantsKeyboard = false;
		if (EventSystem.current != null)
		{
			EventSystem.current.SetSelectedGameObject(null);
		}
		if (CityPlayerController.Active != null)
		{
			Cursor.lockState = CursorLockMode.Locked;
			Cursor.visible = false;
		}
	}

	public void Launch(DeviceApp app, string argument = null)
	{
		if (app == null)
		{
			return;
		}
		CloseApp();
		ActiveApp = app;
		app.Device = this;
		app.LaunchArgument = argument;
		RectTransform rectTransform = DeviceUI.Rect(_appHost, "App: " + app.Name).FillParent();
		Image image = rectTransform.gameObject.AddComponent<Image>();
		Color backgroundColor = app.BackgroundColor;
		if (IsHologram)
		{
			backgroundColor.a *= HoloAppOpacity;
		}
		image.color = backgroundColor;
		image.raycastTarget = true;
		app.Root = rectTransform;
		_home.gameObject.SetActive(value: false);
		_appTitle.text = DeviceUI.Track(app.Name.ToUpperInvariant());
		_homeButton.SetActive(!Dedicated);
		try
		{
			app.OnOpen();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	public bool Launch(string appName, string argument = null)
	{
		foreach (DeviceApp app in _apps)
		{
			if (string.Equals(app.Name, appName, StringComparison.OrdinalIgnoreCase) || string.Equals(app.GetType().Name, appName, StringComparison.OrdinalIgnoreCase))
			{
				Launch(app, argument);
				return true;
			}
		}
		Debug.LogWarning($"[Devices] No app called \"{appName}\" on the {Kind}.");
		return false;
	}

	public void Launch<T>(string argument = null) where T : DeviceApp, new()
	{
		foreach (DeviceApp app in _apps)
		{
			if (app is T)
			{
				Launch(app, argument);
				return;
			}
		}
		Launch(new T(), argument);
	}

	public void GoHome()
	{
		if (Dedicated)
		{
			Close();
			return;
		}
		CloseApp();
		RefreshShell();
	}

	private void CloseApp()
	{
		if (ActiveApp != null)
		{
			try
			{
				ActiveApp.OnClose();
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
			if (ActiveApp.Root != null)
			{
				UnityEngine.Object.Destroy(ActiveApp.Root.gameObject);
			}
			ActiveApp.Root = null;
			ActiveApp = null;
		}
		if (_home != null)
		{
			_home.gameObject.SetActive(value: true);
		}
		if (_appTitle != null)
		{
			_appTitle.text = DeviceUI.Track("HOME");
		}
		if (_homeButton != null)
		{
			_homeButton.SetActive(value: false);
		}
	}

	public void Back()
	{
		if (ActiveApp != null)
		{
			bool flag = false;
			try
			{
				flag = ActiveApp.OnBack();
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
			if (!flag)
			{
				GoHome();
			}
		}
		else
		{
			Close();
		}
	}

	public void Toast(string message, Color? color = null)
	{
		if (!(_toastRoot == null))
		{
			Color color2 = color ?? ShellAccent;
			RectTransform rectTransform = DeviceUI.Rect(_toastRoot, "Toast");
			rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(760f, 44f));
			CanvasGroup canvasGroup = rectTransform.gameObject.AddComponent<CanvasGroup>();
			canvasGroup.blocksRaycasts = false;
			DeviceUI.Panel(rectTransform, DeviceUI.Hex("#081018"), color2, "Bg").rectTransform.FillParent();
			DeviceUI.Text(rectTransform, message, DeviceFonts.BodyBold, 19, Color.Lerp(color2, Color.white, 0.4f), TextAnchor.MiddleCenter).rectTransform.FillParent(14f, 0f, 14f);
			_toasts.Insert(0, (rectTransform, canvasGroup, Time.unscaledTime));
			while (_toasts.Count > 4)
			{
				UnityEngine.Object.Destroy(_toasts[_toasts.Count - 1].rt.gameObject);
				_toasts.RemoveAt(_toasts.Count - 1);
			}
		}
	}

	private void Update()
	{
		if (_closing)
		{
			if (IsHologram)
			{
				HoloCloseTick();
			}
			return;
		}
		if (_hadPlayer && CityPlayerController.Active == null)
		{
			Close();
			return;
		}
		CityPlayerController.UIWantsCursor = true;
		CityPlayerController.UIWantsKeyboard = true;
		if (Cursor.lockState != CursorLockMode.None)
		{
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
		}
		Keyboard current = Keyboard.current;
		if (current != null && current.escapeKey.wasPressedThisFrame)
		{
			Back();
			if (_closing)
			{
				return;
			}
		}
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		if (IsHologram)
		{
			HoloTick(unscaledDeltaTime);
		}
		else
		{
			_openT = Mathf.MoveTowards(_openT, 1f, unscaledDeltaTime * 7f);
			float num = 1f - Mathf.Pow(1f - _openT, 3f);
			_group.alpha = num;
			_device.localScale = Vector3.one * Mathf.Lerp(0.965f, 1f, num);
		}
		DateTime now = DateTime.Now;
		if (now.Minute != _lastMinute)
		{
			_lastMinute = now.Minute;
			_clock.text = now.ToString("HH:mm");
			_homeClock.text = now.ToString("HH:mm");
			_homeDate.text = DeviceUI.Track(now.ToString("dddd  dd MMMM").ToUpperInvariant());
		}
		if (ActiveApp != null)
		{
			try
			{
				ActiveApp.OnUpdate();
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}
		else if (Time.unscaledTime >= _nextBadge)
		{
			RefreshBadges();
		}
		UpdateToasts();
	}

	private void UpdateToasts()
	{
		float unscaledTime = Time.unscaledTime;
		for (int num = _toasts.Count - 1; num >= 0; num--)
		{
			(RectTransform rt, CanvasGroup g, float born) tuple = _toasts[num];
			RectTransform item = tuple.rt;
			CanvasGroup item2 = tuple.g;
			float item3 = tuple.born;
			float num2 = unscaledTime - item3;
			if (num2 > 3.2f)
			{
				UnityEngine.Object.Destroy(item.gameObject);
				_toasts.RemoveAt(num);
			}
			else
			{
				item.anchoredPosition = Vector2.Lerp(item.anchoredPosition, new Vector2(0f, (float)num * 52f), Time.unscaledDeltaTime * 14f);
				item2.alpha = Mathf.Clamp01((3.2f - num2) / 0.5f) * Mathf.Clamp01(num2 / 0.1f);
			}
		}
	}

	private static void EnsureEventSystem()
	{
		if (!(EventSystem.current != null) && !(UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null))
		{
			new GameObject("EventSystem", typeof(EventSystem)).AddComponent<InputSystemUIInputModule>();
		}
	}

	private void Build()
	{
		EnsureEventSystem();
		base.gameObject.layer = 5;
		_canvas = base.gameObject.AddComponent<Canvas>();
		_canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		_canvas.sortingOrder = 300;
		CanvasScaler canvasScaler = base.gameObject.AddComponent<CanvasScaler>();
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
		canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
		canvasScaler.matchWidthOrHeight = 0.5f;
		base.gameObject.AddComponent<GraphicRaycaster>();
		_group = base.gameObject.AddComponent<CanvasGroup>();
		_group.alpha = 0f;
		RectTransform root = (RectTransform)base.transform;
		if (IsHologram)
		{
			BuildHoloFrame(root);
		}
		else
		{
			BuildLaptopFrame(root);
		}
		BuildStatusBar();
		RectTransform rectTransform = DeviceUI.Rect(_screen, "Content").FillParent(0f, 34f);
		_home = DeviceUI.Rect(rectTransform, "Home").FillParent();
		_appHost = DeviceUI.Rect(rectTransform, "App Host").FillParent();
		_toastRoot = DeviceUI.Rect(_screen, "Toasts").Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(800f, 240f));
		_apps = DeviceAppRegistry.CreateApps(Kind);
		if (Kind == DeviceKind.Laptop && LaptopApps.Count > 0)
		{
			_apps.RemoveAll((DeviceApp a) => !LaptopApps.Contains(a.Name));
		}
		BuildHome(rectTransform);
		if (IsHologram)
		{
			BuildHoloOverlay();
		}
		NetAccounts.SessionChanged += RefreshShell;
		NetAccounts.DataChanged += RefreshShell;
		RefreshShell();
		Canvas.ForceUpdateCanvases();
	}

	private void BuildLaptopFrame(RectTransform root)
	{
		DeviceUI.Img(root, new Color(0.004f, 0.006f, 0.01f, 0.975f), null, "Dim", raycast: true).rectTransform.FillParent();
		DeviceUI.Img(root, ShellAccent.Alpha(0.07f), DeviceUI.Glow, "Halo").rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(2300f, 1500f));
		Vector2 size = new Vector2(1784f, 994f);
		Vector2 position = new Vector2(0f, 24f);
		_device = DeviceUI.Rect(root, "Laptop").Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, size);
		DeviceUI.Img(_device, Bezel, DeviceUI.Round, "Bezel").rectTransform.FillParent();
		DeviceUI.Img(_device, BezelEdge, DeviceUI.RoundBorder, "Edge").rectTransform.FillParent();
		DeviceUI.Img(_device, DeviceUI.Hex("#1a2330"), DeviceUI.Circle, "Camera").rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -15f), new Vector2(8f, 8f));
		_screen = DeviceUI.Rect(_device, "Screen");
		_screen.FillParent(24f, 30f, 24f, 24f);
		DeviceUI.Img(_screen, Color.black, null, "Black").rectTransform.FillParent();
		_screen.gameObject.AddComponent<RectMask2D>();
		Image image = DeviceUI.Img(root, DeviceUI.Hex("#161b22"), DeviceUI.Round, "Keyboard Deck");
		image.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, position.y - size.y * 0.5f + 2f), new Vector2(1890f, 30f));
		image.pixelsPerUnitMultiplier = 2f;
		Image image2 = DeviceUI.Img(image.transform, DeviceUI.Hex("#0a0d12"), DeviceUI.Round, "Lip");
		image2.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(300f, 10f));
		image2.pixelsPerUnitMultiplier = 3f;
		DeviceUI.Text(root, DeviceUI.Track("ESC  BACK / CLOSE"), DeviceFonts.Display, 11, ShellDim, TextAnchor.LowerCenter).rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(800f, 20f));
	}

	private void BuildStatusBar()
	{
		Image image = DeviceUI.Img(_screen, IsHologram ? HoloStatusBg : StatusBg, null, "Status Bar");
		image.rectTransform.TopStrip(0f, 34f);
		DeviceUI.Img(image.transform, ShellAccent.Alpha(0.35f), DeviceUI.GradientH, "Line").rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1400f, 1f));
		DeviceUI.Text(image.transform, DeviceUI.Track("NEXUS//OS") + "   <color=#" + ColorUtility.ToHtmlStringRGB(ShellDim) + ">" + DeviceUI.Track((Kind != DeviceKind.Laptop) ? "HOLO ARMBAND" : ((LaptopApps.Count > 0) ? "HSC BOUNTY TERMINAL // ISSUED HARDWARE" : "LAPTOP")) + "</color>", DeviceFonts.Display, 11, ShellAccent).rectTransform.FillParent(16f);
		_appTitle = DeviceUI.Text(image.transform, DeviceUI.Track("HOME"), DeviceFonts.Display, 12, ShellText, TextAnchor.MiddleCenter);
		_appTitle.rectTransform.FillParent();
		((RectTransform)DeviceUI.Button(image.transform, "X", ButtonLook.Solid(DeviceUI.Hex("#3a0c14"), DeviceUI.Hex("#ff8a95")), Close, DeviceFonts.Display, 13, "Close").transform).Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(46f, 34f));
		_clock = DeviceUI.Text(image.transform, "00:00", DeviceFonts.Display, 13, ShellText, TextAnchor.MiddleRight);
		_clock.rectTransform.Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-60f, 0f), new Vector2(80f, 34f));
		_user = DeviceUI.Text(image.transform, "", DeviceFonts.BodyBold, 16, ShellDim, TextAnchor.MiddleRight);
		_user.rectTransform.Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-160f, 0f), new Vector2(520f, 34f));
		Button button = DeviceUI.Button(image.transform, DeviceUI.Track("HOME"), ButtonLook.Outline(ShellAccent, StatusBg), GoHome, DeviceFonts.Display, 10, "Home");
		((RectTransform)button.transform).Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(330f, 0f), new Vector2(110f, 24f));
		_homeButton = button.gameObject;
		_homeButton.SetActive(value: false);
	}

	private void BuildHome(RectTransform content)
	{
		if (IsHologram)
		{
			BuildHoloWallpaper(_home);
		}
		else
		{
			BuildLaptopWallpaper(_home);
		}
		_homeClock = DeviceUI.Text(_home, "00:00", DeviceFonts.Heavy, 72, ShellText, TextAnchor.UpperLeft);
		_homeClock.rectTransform.FillParent(60f, 40f);
		DeviceUI.AddGlow(_homeClock, ShellAccent, 0.6f);
		_homeDate = DeviceUI.Text(_home, "", DeviceFonts.Display, 13, ShellAccent, TextAnchor.UpperLeft);
		_homeDate.rectTransform.FillParent(64f, 132f);
		_homeWelcome = DeviceUI.Text(_home, "", DeviceFonts.Body, 22, ShellText, TextAnchor.UpperLeft);
		_homeWelcome.rectTransform.FillParent(64f, 162f);
		BuildAppGrid();
		DeviceUI.Text(_home, DeviceUI.Track("NEXUS OS 4.2  //  SECURE CITY NETWORK  //  " + _apps.Count + " APPS"), DeviceFonts.Display, 10, ShellDim, TextAnchor.LowerLeft).rectTransform.FillParent(64f, 0f, 0f, 22f);
	}

	private void BuildLaptopWallpaper(RectTransform home)
	{
		DeviceUI.Img(home, DeviceUI.Hex("#050a10"), null, "Wallpaper").rectTransform.FillParent();
		DeviceUI.Img(home, ShellAccent.Alpha(0.05f), DeviceUI.GradientV, "Wash").rectTransform.FillParent();
		for (int i = 1; i < 16; i++)
		{
			Image image = DeviceUI.Img(home, ShellAccent.Alpha(0.025f), null, "Grid");
			image.rectTransform.anchorMin = new Vector2((float)i / 16f, 0f);
			image.rectTransform.anchorMax = new Vector2((float)i / 16f, 1f);
			image.rectTransform.sizeDelta = new Vector2(1f, 0f);
		}
		for (int j = 1; j < 9; j++)
		{
			Image image2 = DeviceUI.Img(home, ShellAccent.Alpha(0.025f), null, "Grid");
			image2.rectTransform.anchorMin = new Vector2(0f, (float)j / 9f);
			image2.rectTransform.anchorMax = new Vector2(1f, (float)j / 9f);
			image2.rectTransform.sizeDelta = new Vector2(0f, 1f);
		}
		DeviceUI.Text(home, "NEXUS", DeviceFonts.Heavy, 200, ShellAccent.Alpha(0.035f), TextAnchor.LowerRight).rectTransform.FillParent(0f, 0f, 30f, 10f);
	}

	private void BuildAppGrid()
	{
		_badges.Clear();
		if (_apps.Count == 0)
		{
			DeviceUI.Text(_home, "No apps installed.", DeviceFonts.Body, 22, ShellDim, TextAnchor.MiddleCenter).rectTransform.FillParent();
			return;
		}
		bool flag = false;
		if (IsHologram)
		{
			foreach (DeviceApp app in _apps)
			{
				if (!string.IsNullOrEmpty(app.Description))
				{
					flag = true;
					break;
				}
			}
		}
		Vector2 cellSize = new Vector2(190f, flag ? 238f : 190f);
		Vector2 spacing = new Vector2(26f, 22f);
		RectTransform rectTransform = DeviceUI.Rect(_home, "Apps").FillParent(40f, 212f, 40f, 48f);
		RectTransform content;
		ScrollRect scrollRect = DeviceUI.Scroll(rectTransform, out content, 0f, null, ShellAccent.Alpha(0.6f), "App Scroll");
		((RectTransform)scrollRect.transform).FillParent();
		scrollRect.scrollSensitivity = 30f;
		int a = Mathf.Clamp(Mathf.FloorToInt((Mathf.Max(cellSize.x, rectTransform.rect.width - 12f) + spacing.x) / (cellSize.x + spacing.x)), 1, 8);
		a = Mathf.Min(a, _apps.Count);
		int num = (_apps.Count + a - 1) / a;
		float num2 = (float)num * cellSize.y + (float)(num - 1) * spacing.y;
		float num3 = Mathf.Max(0f, (rectTransform.rect.height - num2) * 0.4f);
		RectTransform rectTransform2 = DeviceUI.Rect(content, "Grid");
		rectTransform2.Layout(num2 + num3 + 8f);
		GridLayoutGroup gridLayoutGroup = rectTransform2.gameObject.AddComponent<GridLayoutGroup>();
		gridLayoutGroup.cellSize = cellSize;
		gridLayoutGroup.spacing = spacing;
		gridLayoutGroup.padding = new RectOffset(0, 0, Mathf.RoundToInt(num3), 8);
		gridLayoutGroup.childAlignment = TextAnchor.UpperCenter;
		gridLayoutGroup.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
		gridLayoutGroup.constraintCount = a;
		foreach (DeviceApp app2 in _apps)
		{
			DeviceApp a2 = app2;
			RectTransform rectTransform3 = DeviceUI.Rect(rectTransform2, "Icon " + app2.Name);
			Image image = DeviceUI.Img(rectTransform3, new Color(1f, 1f, 1f, 0f), DeviceUI.Round, "Hover");
			image.rectTransform.FillParent();
			if (IsHologram)
			{
				DeviceUI.Img(rectTransform3, ShellAccent.Alpha(0.06f), DeviceUI.RoundBorder, "Plate").rectTransform.FillParent(6f, 4f, 6f, 4f);
			}
			Image image2 = DeviceUI.Img(rectTransform3, Color.white, AppIcons.Get(app2), "Icon");
			image2.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(112f, 112f));
			DeviceUI.Text(rectTransform3, DeviceUI.Track(app2.Name.ToUpperInvariant()), DeviceFonts.Display, 12, ShellText, TextAnchor.UpperCenter).rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -142f), new Vector2(cellSize.x, 30f));
			if (flag && !string.IsNullOrEmpty(app2.Description))
			{
				Text text = DeviceUI.Text(rectTransform3, app2.Description, DeviceFonts.Body, 16, ShellDim, TextAnchor.UpperCenter, wrap: true);
				text.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -166f), new Vector2(cellSize.x - 14f, 62f));
				text.verticalOverflow = VerticalWrapMode.Truncate;
				text.lineSpacing = 0.9f;
			}
			Image image3 = DeviceUI.Img(image2.transform, DeviceUI.Hex("#ff3b4e"), DeviceUI.Circle, "Badge");
			image3.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-8f, -8f), new Vector2(36f, 36f));
			Text text2 = DeviceUI.Text(image3.transform, "", DeviceFonts.Display, 15, Color.white, TextAnchor.MiddleCenter);
			text2.rectTransform.FillParent();
			image3.gameObject.SetActive(value: false);
			_badges.Add((app2, image3.gameObject, text2));
			DeviceUI.Clickable(rectTransform3, delegate
			{
				Launch(a2);
			}, image, new Color(1f, 1f, 1f, 0f), new Color(0.6f, 0.85f, 1f, IsHologram ? 0.12f : 0.09f));
		}
		RefreshBadges();
	}

	private void RefreshBadges()
	{
		_nextBadge = Time.unscaledTime + 1f;
		foreach (var (deviceApp, gameObject, text) in _badges)
		{
			if (!(gameObject == null))
			{
				int num = 0;
				try
				{
					num = deviceApp.Badge;
				}
				catch (Exception exception)
				{
					Debug.LogException(exception);
				}
				gameObject.SetActive(num > 0);
				if (num > 0)
				{
					text.text = ((num > 99) ? "99+" : num.ToString());
				}
			}
		}
	}

	private void RefreshShell()
	{
		if (!(_user == null))
		{
			if (ActiveApp == null)
			{
				RefreshBadges();
			}
			NetAccount current = NetAccounts.Current;
			if (current != null)
			{
				_user.text = "<color=#" + ColorUtility.ToHtmlStringRGB(ShellText) + ">HSC " + current.username + "</color>    " + Bank.Format(current.balance);
				_homeWelcome.text = "Welcome back, <color=#" + ColorUtility.ToHtmlStringRGB(ShellAccent) + ">" + current.displayName + "</color>.  Balance " + Bank.Format(current.balance);
			}
			else
			{
				_user.text = DeviceUI.Track("NOT SIGNED IN");
				_homeWelcome.text = "Connecting to the <color=#" + ColorUtility.ToHtmlStringRGB(ShellAccent) + ">HSC</color> network with your Steam ID...";
			}
		}
	}
}
