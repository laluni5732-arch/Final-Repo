using System;
using System.Collections.Generic;
using System.Globalization;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace GameMenu;

public class OptionsPanel : MonoBehaviour, IMenuPanel
{
	private static readonly string[] TabNames = new string[7] { "DISPLAY", "GRAPHICS", "AUDIO", "CONTROLS", "GAMEPLAY", "INTERFACE", "COLORS" };

	private Action _onClose;

	private CanvasGroup _group;

	private RectTransform _panel;

	private RectTransform _content;

	private ScrollRect _scroll;

	private Text _desc;

	private readonly List<(Text label, Image underline)> _tabs = new List<(Text, Image)>();

	private readonly List<Action> _refreshers = new List<Action>();

	private int _tab;

	private float _fade;

	private RectTransform _capOverlay;

	private Text _capTitle;

	private bool _capturing;

	private GameAction _capAction;

	private int _capSlot;

	private int _capStartFrame;

	private const string KeyHelp = "  Click a key, then press the new key or mouse button (Esc cancels, Backspace clears).";

	private const float KeyBoxW = 200f;

	private const float KeyGap = 14f;

	private static readonly float[] InterfaceSizes = new float[6] { 0.8f, 0.9f, 1f, 1.1f, 1.2f, 1.25f };

	private const float SwatchSize = 26f;

	private const float SwatchGap = 5f;

	private readonly List<Texture2D> _gradients = new List<Texture2D>();

	public bool IsOpen { get; private set; }

	private static SettingsData S => GameSettings.Current;

	public static OptionsPanel Create(Transform parent, Action onClose)
	{
		RectTransform rectTransform = DeviceUI.Rect(parent, "Options").FillParent();
		OptionsPanel optionsPanel = rectTransform.gameObject.AddComponent<OptionsPanel>();
		optionsPanel._onClose = onClose;
		optionsPanel.Build();
		rectTransform.gameObject.SetActive(value: false);
		return optionsPanel;
	}

	public void Open()
	{
		IsOpen = true;
		base.gameObject.SetActive(value: true);
		base.transform.SetAsLastSibling();
		_fade = 0f;
		_group.alpha = 0f;
		ShowTab(_tab);
	}

	public void Close()
	{
		if (IsOpen)
		{
			if (_capturing)
			{
				EndCapture();
			}
			IsOpen = false;
			GameSettings.SaveIfDirty();
			base.gameObject.SetActive(value: false);
			_onClose?.Invoke();
		}
	}

	private void OnDisable()
	{
		if (_capturing)
		{
			EndCapture();
		}
	}

	private void Update()
	{
		_fade = Mathf.MoveTowards(_fade, 1f, Time.unscaledDeltaTime * 8f);
		_group.alpha = _fade;
		float t = 1f - (1f - _fade) * (1f - _fade);
		_panel.localScale = Vector3.one * Mathf.Lerp(0.975f, 1f, t);
		if (_capturing)
		{
			UpdateCapture();
		}
	}

	private void Build()
	{
		_group = base.gameObject.AddComponent<CanvasGroup>();
		DeviceUI.Img(base.transform, new Color(0f, 0.005f, 0.015f, 0.72f), null, "Dim", raycast: true).rectTransform.FillParent();
		_panel = DeviceUI.Panel(base.transform, MenuTheme.PanelBg, MenuTheme.Accent.Alpha(0.35f), "Panel", DeviceUI.Chamfer).rectTransform;
		_panel.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1180f, 820f));
		_panel.GetComponent<Image>().raycastTarget = true;
		DeviceUI.Text(_panel, DeviceUI.Track("SYSTEM // CONFIG"), MenuTheme.BodyBold, 16, MenuTheme.Accent, TextAnchor.UpperLeft).rectTransform.TopStrip(34f, 22f, 56f, 56f);
		Text text = DeviceUI.Text(_panel, "OPTIONS", MenuTheme.Title, 40, MenuTheme.Text, TextAnchor.UpperLeft);
		text.rectTransform.TopStrip(56f, 50f, 56f, 56f);
		DeviceUI.AddGlow(text, MenuTheme.Accent, 0.5f);
		DeviceUI.Text(_panel, "Changes apply instantly and are saved automatically", MenuTheme.Body, 18, MenuTheme.Dim, TextAnchor.UpperRight).rectTransform.TopStrip(74f, 24f, 56f, 56f);
		RectTransform rectTransform = DeviceUI.Rect(_panel, "Tabs").TopStrip(126f, 46f, 56f, 56f);
		DeviceUI.HStack(rectTransform, 8f);
		for (int i = 0; i < TabNames.Length; i++)
		{
			int index = i;
			RectTransform rectTransform2 = DeviceUI.Rect(rectTransform, "Tab " + TabNames[i]);
			rectTransform2.Layout(-1f, -1f, 1f);
			Text text2 = DeviceUI.Text(rectTransform2, DeviceUI.Track(TabNames[i]), MenuTheme.Display, 15, MenuTheme.Dim, TextAnchor.MiddleCenter);
			text2.rectTransform.FillParent();
			Image image = DeviceUI.Img(rectTransform2, MenuTheme.Accent, null, "Underline");
			image.rectTransform.anchorMin = new Vector2(0f, 0f);
			image.rectTransform.anchorMax = new Vector2(1f, 0f);
			image.rectTransform.pivot = new Vector2(0.5f, 0f);
			image.rectTransform.sizeDelta = new Vector2(0f, 3f);
			Image image2 = DeviceUI.Img(rectTransform2, MenuTheme.Accent.Alpha(0f), null, "Hover");
			image2.rectTransform.FillParent();
			image2.transform.SetAsFirstSibling();
			DeviceUI.Clickable(rectTransform2, delegate
			{
				ShowTab(index);
			}, image2, MenuTheme.Accent.Alpha(0f), MenuTheme.Accent.Alpha(0.08f));
			_tabs.Add((text2, image));
		}
		DeviceUI.Img(_panel, MenuTheme.Accent.Alpha(0.18f), null, "Tab Line").rectTransform.TopStrip(172f, 1f, 56f, 56f);
		_scroll = DeviceUI.Scroll(_panel, out _content, 6f, new RectOffset(0, 8, 14, 14), MenuTheme.Accent.Alpha(0.6f), "Rows");
		_scroll.GetComponent<RectTransform>().FillParent(56f, 178f, 44f, 150f);
		Image image3 = DeviceUI.Img(_panel, MenuTheme.Accent.Alpha(0.18f), null, "Footer Line");
		image3.rectTransform.anchorMin = new Vector2(0f, 0f);
		image3.rectTransform.anchorMax = new Vector2(1f, 0f);
		image3.rectTransform.pivot = new Vector2(0.5f, 0f);
		image3.rectTransform.offsetMin = new Vector2(56f, 140f);
		image3.rectTransform.offsetMax = new Vector2(-56f, 141f);
		_desc = DeviceUI.Text(_panel, "", MenuTheme.Body, 20, MenuTheme.Dim, TextAnchor.UpperLeft, wrap: true, "Description");
		_desc.rectTransform.anchorMin = new Vector2(0f, 0f);
		_desc.rectTransform.anchorMax = new Vector2(1f, 0f);
		_desc.rectTransform.pivot = new Vector2(0f, 1f);
		_desc.rectTransform.offsetMin = new Vector2(56f, 86f);
		_desc.rectTransform.offsetMax = new Vector2(-56f, 128f);
		RectTransform rectTransform3 = DeviceUI.Rect(_panel, "Footer");
		rectTransform3.anchorMin = new Vector2(0f, 0f);
		rectTransform3.anchorMax = new Vector2(1f, 0f);
		rectTransform3.pivot = new Vector2(0.5f, 0f);
		rectTransform3.offsetMin = new Vector2(56f, 30f);
		rectTransform3.offsetMax = new Vector2(-56f, 78f);
		DeviceUI.HStack(rectTransform3, 16f);
		DeviceUI.Button(rectTransform3, DeviceUI.Track("RESET TO DEFAULTS"), ButtonLook.Outline(MenuTheme.Hot, new Color(0.06f, 0.03f, 0.05f)), delegate
		{
			GameSettings.ResetToDefaults();
			ShowTab(_tab);
			SetDescription("Every setting is back to its default.");
		}, MenuTheme.Display, 14).Layout(-1f, 300f);
		DeviceUI.Rect(rectTransform3, "Spacer").Layout(-1f, -1f, 1f);
		DeviceUI.Text(rectTransform3, "ESC  BACK", MenuTheme.Body, 18, MenuTheme.Faint, TextAnchor.MiddleRight).Layout(-1f, 120f);
		DeviceUI.Button(rectTransform3, DeviceUI.Track("BACK"), ButtonLook.Solid(MenuTheme.Accent, new Color(0.02f, 0.05f, 0.06f)), Close, MenuTheme.Display).Layout(-1f, 220f);
		BuildCaptureOverlay();
	}

	private void BuildCaptureOverlay()
	{
		_capOverlay = DeviceUI.Rect(_panel, "Key Capture").FillParent();
		DeviceUI.Img(_capOverlay, new Color(0f, 0.005f, 0.015f, 0.78f), null, "Dim", raycast: true).rectTransform.FillParent();
		RectTransform rectTransform = DeviceUI.Panel(_capOverlay, MenuTheme.PanelBg, MenuTheme.Accent.Alpha(0.6f), "Box", DeviceUI.Chamfer).rectTransform;
		rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 230f));
		DeviceUI.Text(rectTransform, DeviceUI.Track("PRESS A KEY"), MenuTheme.Display, 15, MenuTheme.Accent, TextAnchor.UpperCenter, wrap: false, "Kicker").rectTransform.TopStrip(34f, 22f);
		_capTitle = DeviceUI.Text(rectTransform, "", MenuTheme.Title, 30, MenuTheme.Text, TextAnchor.UpperCenter, wrap: false, "Action");
		_capTitle.rectTransform.TopStrip(70f, 44f, 20f, 20f);
		DeviceUI.AddGlow(_capTitle, MenuTheme.Accent, 0.4f);
		string text = ColorUtility.ToHtmlStringRGB(MenuTheme.Accent);
		Text text2 = DeviceUI.Text(rectTransform, "Press the new key or mouse button.\n<color=#" + text + ">ESC</color>  cancel        <color=#" + text + ">BACKSPACE</color>  clear", MenuTheme.Body, 21, MenuTheme.Dim, TextAnchor.UpperCenter, wrap: false, "Help");
		text2.rectTransform.TopStrip(130f, 70f, 20f, 20f);
		text2.lineSpacing = 1.15f;
		_capOverlay.gameObject.SetActive(value: false);
	}

	private void SetDescription(string text)
	{
		_desc.text = text ?? "";
	}

	private void ShowTab(int index)
	{
		_tab = index;
		for (int i = 0; i < _tabs.Count; i++)
		{
			bool flag = i == index;
			_tabs[i].label.color = (flag ? MenuTheme.Accent : MenuTheme.Dim);
			_tabs[i].underline.enabled = flag;
		}
		DeviceUI.Clear(_content);
		_refreshers.Clear();
		ReleaseGradients();
		SetDescription("Hover a setting to see what it does.");
		switch (index)
		{
		case 0:
			BuildDisplay();
			break;
		case 1:
			BuildGraphics();
			break;
		case 2:
			BuildAudio();
			break;
		case 3:
			BuildControls();
			break;
		case 4:
			BuildGameplay();
			break;
		case 5:
			BuildInterface();
			break;
		default:
			BuildColors();
			break;
		}
		_scroll.verticalNormalizedPosition = 1f;
	}

	private void RefreshAll()
	{
		foreach (Action refresher in _refreshers)
		{
			refresher();
		}
	}

	private void BuildDisplay()
	{
		string text = (Application.isEditor ? " (In the Unity editor the Game view sets its own size; this applies in the built game.)" : "");
		Selector("Window Mode", "Fullscreen fills the screen in a borderless window; Exclusive takes over the display; Windowed runs in a movable window." + text, () => GameSettings.WindowModeNames, () => GameSettings.WindowModeIndex, delegate(int i)
		{
			S.windowMode = i;
			GameSettings.NotifyChanged(display: true);
		});
		List<Vector2Int> resolutions = GameSettings.Resolutions();
		Selector("Resolution", "Screen resolution." + text, () => resolutions.ConvertAll((Vector2Int r) => r.x + " x " + r.y).ToArray(), () => Mathf.Max(0, resolutions.IndexOf(GameSettings.CurrentResolution)), delegate(int i)
		{
			S.resolutionWidth = resolutions[i].x;
			S.resolutionHeight = resolutions[i].y;
			GameSettings.NotifyChanged(display: true);
		});
		Toggle("V-Sync", "Locks the frame rate to your monitor's refresh rate to stop screen tearing.", () => S.vSync, delegate(bool v)
		{
			S.vSync = v;
			GameSettings.NotifyChanged();
			RefreshAll();
		});
		Selector("Frame Rate Limit", "Maximum frames per second. Only used while V-Sync is off.", () => Array.ConvertAll(GameSettings.FrameRateLimits, (int f) => (f != 0) ? (f + " FPS") : "Unlimited"), () => GameSettings.FrameRateIndex, delegate(int i)
		{
			S.frameRateLimit = GameSettings.FrameRateLimits[i];
			GameSettings.NotifyChanged();
		});
	}

	private void BuildGraphics()
	{
		Header("QUALITY");
		Selector("Graphics Preset", "Sets every option below at once. Low and Medium run much faster on older or laptop graphics cards; Ultra is the most detailed. Changing any single option makes it Custom.", () => GameSettings.GraphicsPresetNames, () => S.graphicsPreset, delegate(int i)
		{
			if (i == 4)
			{
				S.graphicsPreset = i;
				GameSettings.NotifyChanged();
			}
			else
			{
				GameSettings.ApplyGraphicsPreset(S, i);
				GameSettings.NotifyChanged();
				RefreshAll();
				SetDescription("All graphics options set to " + GameSettings.GraphicsPresetNames[i] + ".");
			}
		});
		Slider("Render Scale", "Resolution of the 3D world compared to your screen. Lower is much faster (the interface stays sharp). 100% = full resolution.", 50f, 100f, 5f, () => S.renderScale * 100f, delegate(float v)
		{
			S.renderScale = v / 100f;
			GraphicsChanged();
		}, (float v) => v.ToString("0", CultureInfo.InvariantCulture) + "%");
		Selector("Upscaling", "How a Render Scale below 100% is stretched to the screen. FSR 1.0 keeps edges sharper; Bilinear is softer.", () => GameSettings.UpscalerNames, () => S.upscaler, delegate(int i)
		{
			S.upscaler = i;
			GraphicsChanged();
		});
		Selector("Anti-Aliasing", "Smooths jagged edges. TAA is smoothest, SMAA is a good middle ground, FXAA is fastest.", () => GameSettings.AntiAliasingNames, () => S.antiAliasing, delegate(int i)
		{
			S.antiAliasing = i;
			GraphicsChanged();
		});
		Selector("Texture Quality", "Sharpness of surface textures. Half or Quarter uses less video memory on cards with little of it.", () => GameSettings.TextureQualityNames, () => S.textureQuality, delegate(int i)
		{
			S.textureQuality = i;
			GraphicsChanged();
		});
		Selector("Texture Filtering", "Keeps roads and walls sharp at a glancing angle (anisotropic filtering). Very cheap on most cards.", () => GameSettings.AnisotropicNames, () => S.anisotropic, delegate(int i)
		{
			S.anisotropic = i;
			GraphicsChanged();
		});
		Header("LIGHTING");
		Selector("Shadow Quality", "Moonlight shadows: how far they reach and how sharp they are. One of the bigger costs; Off is fastest.", () => GameSettings.ShadowQualityNames, () => S.shadowQuality, delegate(int i)
		{
			S.shadowQuality = i;
			GraphicsChanged();
		});
		Selector("Dynamic Lights", "How many street lamps, signs and room lights shine at once (the nearest ones). Far lamps still glow; they just stop lighting the street. Lower is faster in busy areas.", () => GameSettings.LightQualityNames, () => S.lightQuality, delegate(int i)
		{
			S.lightQuality = i;
			GraphicsChanged();
		});
		Selector("Reflections", "Live reflections of the surroundings in wet streets, glass and cars. Off uses a fixed night-sky reflection. High refreshes often while you move, which costs the most.", () => GameSettings.ReflectionQualityNames, () => S.reflectionQuality, delegate(int i)
		{
			S.reflectionQuality = i;
			GraphicsChanged();
		});
		Toggle("Ambient Occlusion", "Soft contact shadows in corners and under objects (SSAO). Ultra draws it at full resolution.", () => S.ambientOcclusion, delegate(bool v)
		{
			S.ambientOcclusion = v;
			GraphicsChanged();
		});
		Toggle("Bloom", "The glow around neon signs and bright lights.", () => S.bloom, delegate(bool v)
		{
			S.bloom = v;
			GameSettings.NotifyChanged();
		});
		Header("WORLD DETAIL");
		Selector("Draw Distance", "How far away the city is drawn. Shorter distances fade the far skyline into the fog. Big effect when looking across the city.", () => GameSettings.DrawDistanceNames, () => S.drawDistance, delegate(int i)
		{
			S.drawDistance = i;
			GraphicsChanged();
		});
		Selector("Detail Culling", "Skips objects too small on screen to notice (distant props, signs, cars) and switches detailed props (vents, bins, hydrants) to simpler models sooner. High is faster in wide views.", () => GameSettings.DetailCullingNames, () => S.detailCulling, delegate(int i)
		{
			S.detailCulling = i;
			GraphicsChanged();
		});
		Selector("Window Interiors", "The rooms you see through building windows. Nearby draws them only on close buildings; Flat shows lit panes everywhere (fastest).", () => GameSettings.WindowDetailNames, () => S.windowDetail, delegate(int i)
		{
			S.windowDetail = i;
			GraphicsChanged();
		});
		Selector("Rain", "How heavy the rain is. Lots of rain drops cost time when the view is full of them.", () => GameSettings.RainDensityNames, () => S.rainDensity, delegate(int i)
		{
			S.rainDensity = i;
			GraphicsChanged();
		});
		Selector("Crowds", "How many people walk the streets. Lower helps slower processors.", () => GameSettings.CrowdDensityNames, () => S.crowdDensity, delegate(int i)
		{
			S.crowdDensity = i;
			GraphicsChanged();
		});
		Header("VIEW");
		Slider("Field of View", "How wide the first-person camera sees, in degrees.", 60f, 110f, 1f, () => S.fieldOfView, delegate(float v)
		{
			S.fieldOfView = v;
			GameSettings.NotifyChanged();
		}, (float v) => v.ToString("0", CultureInfo.InvariantCulture));
		Slider("Brightness", "Overall image brightness. 50 is the city's normal exposure.", 0f, 100f, 1f, () => S.brightness, delegate(float v)
		{
			S.brightness = v;
			GameSettings.NotifyChanged();
		}, (float v) => v.ToString("0", CultureInfo.InvariantCulture));
	}

	private void GraphicsChanged()
	{
		S.graphicsPreset = GameSettings.MatchGraphicsPreset(S);
		GameSettings.NotifyChanged();
		RefreshAll();
	}

	private void BuildAudio()
	{
		Slider("Master Volume", "Volume of everything.", 0f, 100f, 1f, () => S.masterVolume, delegate(float v)
		{
			S.masterVolume = v;
			GameSettings.NotifyChanged();
		}, (float v) => v.ToString("0", CultureInfo.InvariantCulture) + "%");
		Slider("Music Volume", "The main menu's background music.", 0f, 100f, 1f, () => S.musicVolume, delegate(float v)
		{
			S.musicVolume = v;
			GameSettings.NotifyChanged();
		}, (float v) => v.ToString("0", CultureInfo.InvariantCulture) + "%");
		Slider("Effects Volume", "Weapons, pickups and interface sounds.", 0f, 100f, 1f, () => S.effectsVolume, delegate(float v)
		{
			S.effectsVolume = v;
			GameSettings.NotifyChanged();
		}, (float v) => v.ToString("0", CultureInfo.InvariantCulture) + "%");
		Slider("Voice Volume", "Characters talking: people you meet, calls on your armband, the narrator.", 0f, 100f, 1f, () => S.voiceVolume, delegate(float v)
		{
			S.voiceVolume = v;
			GameSettings.NotifyChanged();
		}, (float v) => v.ToString("0", CultureInfo.InvariantCulture) + "%");
		Toggle("Spoken Dialogue", "Characters speak their lines out loud. Off = read the text only.", () => S.voices, delegate(bool v)
		{
			S.voices = v;
			GameSettings.NotifyChanged();
		});
		Toggle("Tutorial Voice Guide", "Your HSC Neural OS talks you through every step of the tutorial out loud (it needs Spoken Dialogue on).", () => S.tutorialVoice, delegate(bool v)
		{
			S.tutorialVoice = v;
			GameSettings.NotifyChanged();
		});
		Toggle("Mute When Unfocused", "Silences the game while you're in another window.", () => S.muteInBackground, delegate(bool v)
		{
			S.muteInBackground = v;
			GameSettings.NotifyChanged();
		});
	}

	private void BuildControls()
	{
		Slider("Mouse Sensitivity", "How fast the camera turns when you move the mouse.", 0.1f, 3f, 0.05f, () => S.mouseSensitivity, delegate(float v)
		{
			S.mouseSensitivity = v;
			GameSettings.NotifyChanged();
		}, (float v) => v.ToString("0.00", CultureInfo.InvariantCulture));
		Toggle("Invert Mouse Y", "Moving the mouse up looks down.", () => S.invertY, delegate(bool v)
		{
			S.invertY = v;
			GameSettings.NotifyChanged();
		});
		string text = null;
		foreach (Keybinds.Info action in Keybinds.Actions)
		{
			if (action.group != text)
			{
				text = action.group;
				KeyColumnsHeader(text);
			}
			KeyRow(action);
		}
		Header("FIXED KEYS");
		Binding("Select hotbar slot", "1 - 0  /  Mouse Wheel");
		Binding("Drop the whole stack", "Ctrl + " + Keybinds.KeyName(GameAction.DropItem));
		Binding("Pause menu / Back", "Esc");
		RectTransform rectTransform = DeviceUI.Rect(_content, "Reset Keys");
		rectTransform.Layout(76f);
		((RectTransform)DeviceUI.Button(rectTransform, DeviceUI.Track("RESET KEY BINDINGS"), ButtonLook.Outline(MenuTheme.Accent, new Color(0.02f, 0.05f, 0.06f)), delegate
		{
			S.keyBindings = new List<KeyBindingEntry>();
			GameSettings.NotifyChanged();
			ShowTab(_tab);
			SetDescription("Every key is back to its default.");
		}, MenuTheme.Display, 14).transform).Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, -4f), new Vector2(330f, 46f));
		BuildGamepad();
	}

	private void BuildGamepad()
	{
		Header("GAMEPAD");
		Slider("Stick Look Speed", "How fast the camera turns with the right stick.", 0.2f, 3f, 0.05f, () => S.padLookSensitivity, delegate(float v)
		{
			S.padLookSensitivity = v;
			GameSettings.NotifyChanged();
		}, (float v) => v.ToString("0.00", CultureInfo.InvariantCulture));
		Toggle("Invert Stick Y", "Pushing the right stick up looks down.", () => S.padInvertY, delegate(bool v)
		{
			S.padInvertY = v;
			GameSettings.NotifyChanged();
		});
		Toggle("Aim Help", "The camera slows down a little while your crosshair is on an enemy (controller only).", () => S.padAimAssist, delegate(bool v)
		{
			S.padAimAssist = v;
			GameSettings.NotifyChanged();
		});
		Toggle("Vibration", "The controller rumbles when you shoot and when you're hit.", () => S.padVibration, delegate(bool v)
		{
			S.padVibration = v;
			GameSettings.NotifyChanged();
		});
		Slider("Menu Pointer Speed", "How fast the left stick moves the pointer in menus (A clicks, B goes back, right stick scrolls).", 0.25f, 3f, 0.05f, () => S.padCursorSpeed, delegate(float v)
		{
			S.padCursorSpeed = v;
			GameSettings.NotifyChanged();
		}, (float v) => v.ToString("0.00", CultureInfo.InvariantCulture));
		Header("GAMEPAD LAYOUT");
		Binding("Move / Look", "L STICK  /  R STICK");
		Binding("Sprint (click, keeps running)", P(PadButton.LS));
		Binding("Jump  ·  Interact  ·  Reload", P(PadButton.A) + "  ·  " + P(PadButton.X) + "  ·  " + P(PadButton.B));
		Binding("Aim  ·  Fire", P(PadButton.LT) + "  ·  " + P(PadButton.RT));
		Binding("Ability  ·  Switch Ability", P(PadButton.Y) + "  ·  " + P(PadButton.RS));
		Binding("Hotbar previous / next", P(PadButton.LB) + "  /  " + P(PadButton.RB));
		Binding("Flashlight  ·  Drop Item", P(PadButton.DUp) + "  ·  " + P(PadButton.DDown));
		Binding("Armband  ·  Inventory", P(PadButton.DLeft) + "  ·  " + P(PadButton.DRight));
		Binding("City Map (tap)", P(PadButton.View));
		Binding("Skills  ·  Minimap zoom", P(PadButton.ViewRight) + "  ·  " + P(PadButton.View) + " + D-PAD UP / DOWN");
		Binding("Pause", P(PadButton.Start));
		Binding("Drive: throttle / brake & reverse", P(PadButton.RT) + "  /  " + P(PadButton.LT));
		Binding("Drive: steer  ·  handbrake", "L STICK  ·  " + P(PadButton.A) + " / " + P(PadButton.RB));
		Binding("Drive: get out  ·  camera  ·  horn", P(PadButton.Y) + "  ·  " + P(PadButton.RS) + "  ·  " + P(PadButton.LS));
		Binding("Drive: lights  ·  flip car", P(PadButton.DUp) + "  ·  " + P(PadButton.B));
		Binding("Menus: pointer  ·  click  ·  back", "L STICK  ·  " + P(PadButton.A) + "  ·  " + P(PadButton.B));
		Binding("Menus: right click  ·  scroll", P(PadButton.X) + "  ·  R STICK");
		static string P(PadButton b)
		{
			return Keybinds.PadButtonName(b);
		}
	}

	private void KeyColumnsHeader(string text)
	{
		RectTransform rectTransform = DeviceUI.Rect(_content, "Header " + text);
		rectTransform.Layout(58f);
		DeviceUI.Text(rectTransform, DeviceUI.Track(text), MenuTheme.Display, 14, MenuTheme.Accent, TextAnchor.LowerLeft).rectTransform.FillParent(22f, 0f, 22f, 10f);
		for (int i = 0; i < 2; i++)
		{
			Text text2 = DeviceUI.Text(rectTransform, DeviceUI.Track((i == 0) ? "PRIMARY" : "SECONDARY"), MenuTheme.Display, 11, MenuTheme.Faint, TextAnchor.LowerCenter);
			RectTransform rectTransform2 = text2.rectTransform;
			Vector2 anchorMin = (text2.rectTransform.anchorMax = new Vector2(1f, 0f));
			rectTransform2.anchorMin = anchorMin;
			text2.rectTransform.pivot = new Vector2(1f, 0f);
			text2.rectTransform.sizeDelta = new Vector2(200f, 20f);
			text2.rectTransform.anchoredPosition = new Vector2(-22f - ((i == 0) ? 214f : 0f), 10f);
		}
	}

	private void KeyRow(Keybinds.Info info)
	{
		RectTransform rectTransform = Row(info.label, info.description + "  Click a key, then press the new key or mouse button (Esc cancels, Backspace clears).", 56f);
		Text label = rectTransform.Find("Label")?.GetComponent<Text>();
		for (int i = 0; i < 2; i++)
		{
			int s = i;
			RectTransform rectTransform2 = DeviceUI.Rect(rectTransform, (i == 0) ? "Primary" : "Secondary");
			Vector2 anchorMin = (rectTransform2.anchorMax = new Vector2(1f, 0.5f));
			rectTransform2.anchorMin = anchorMin;
			rectTransform2.pivot = new Vector2(1f, 0.5f);
			rectTransform2.sizeDelta = new Vector2(200f, 40f);
			rectTransform2.anchoredPosition = new Vector2(-22f - ((i == 0) ? 214f : 0f), 0f);
			DeviceUI.Img(rectTransform2, MenuTheme.Track.Alpha(0.75f), DeviceUI.Chamfer, "Bg").rectTransform.FillParent();
			Image image = DeviceUI.Img(rectTransform2, MenuTheme.Accent.Alpha(0f), DeviceUI.Chamfer, "Hover");
			image.rectTransform.FillParent();
			Image frame = DeviceUI.Img(rectTransform2, MenuTheme.Accent.Alpha(0.3f), DeviceUI.ChamferBorder, "Frame");
			frame.rectTransform.FillParent();
			Text key = DeviceUI.Text(rectTransform2, "", MenuTheme.Display, 15, MenuTheme.Text, TextAnchor.MiddleCenter, wrap: false, "Key");
			key.rectTransform.FillParent(6f, 0f, 6f);
			DeviceUI.Clickable(rectTransform2, delegate
			{
				BeginCapture(info.action, s);
			}, image, MenuTheme.Accent.Alpha(0f), MenuTheme.Accent.Alpha(0.14f));
			_refreshers.Add(Refresh);
			Refresh();
			void Refresh()
			{
				bool flag = _capturing && _capAction == info.action && _capSlot == s;
				int num = Keybinds.Get(info.action, s);
				bool flag2 = Keybinds.Get(info.action, 0) == 0 && Keybinds.Get(info.action, 1) == 0;
				if (flag)
				{
					key.text = DeviceUI.Track("...");
					key.color = MenuTheme.Accent;
				}
				else if (num == 0)
				{
					key.text = ((s == 0 && flag2) ? DeviceUI.Track("UNBOUND") : "-");
					key.color = ((s == 0 && flag2) ? MenuTheme.Hot : MenuTheme.Faint);
				}
				else
				{
					key.text = Keybinds.CodeName(num);
					key.color = MenuTheme.Text;
				}
				frame.color = (flag ? MenuTheme.Accent : ((flag2 && s == 0) ? MenuTheme.Hot.Alpha(0.6f) : MenuTheme.Accent.Alpha((s == 0) ? 0.32f : 0.18f)));
				if (label != null)
				{
					label.color = (flag2 ? MenuTheme.Hot : MenuTheme.Text);
				}
			}
		}
	}

	private void BeginCapture(GameAction action, int slot)
	{
		_capturing = true;
		_capAction = action;
		_capSlot = slot;
		_capStartFrame = Time.frameCount;
		Keybinds.Capturing = true;
		_capTitle.text = Keybinds.InfoOf(action).label.ToUpperInvariant() + ((slot == 1) ? "  (SECONDARY)" : "");
		_capOverlay.gameObject.SetActive(value: true);
		_capOverlay.SetAsLastSibling();
		RefreshAll();
	}

	private void EndCapture()
	{
		_capturing = false;
		Keybinds.Capturing = false;
		Keybinds.CaptureFrame = Time.frameCount;
		if (_capOverlay != null)
		{
			_capOverlay.gameObject.SetActive(value: false);
		}
		RefreshAll();
	}

	public void Rebind(GameAction action, int slot, int code)
	{
		BeginCapture(action, slot);
		Apply(code);
	}

	private void UpdateCapture()
	{
		if (Time.frameCount <= _capStartFrame)
		{
			return;
		}
		int num = -1;
		Keyboard current = Keyboard.current;
		Mouse current2 = Mouse.current;
		if (current != null)
		{
			if (current.escapeKey.wasPressedThisFrame)
			{
				EndCapture();
				return;
			}
			if (current.backspaceKey.wasPressedThisFrame || current.deleteKey.wasPressedThisFrame)
			{
				num = 0;
			}
			else
			{
				foreach (KeyControl allKey in current.allKeys)
				{
					if (allKey != null && allKey.wasPressedThisFrame)
					{
						num = (int)allKey.keyCode;
						break;
					}
				}
			}
		}
		if (num < 0 && current2 != null)
		{
			if (current2.leftButton.wasPressedThisFrame)
			{
				num = 1000;
			}
			else if (current2.rightButton.wasPressedThisFrame)
			{
				num = 1001;
			}
			else if (current2.middleButton.wasPressedThisFrame)
			{
				num = 1002;
			}
			else if (current2.forwardButton.wasPressedThisFrame)
			{
				num = 1003;
			}
			else if (current2.backButton.wasPressedThisFrame)
			{
				num = 1004;
			}
		}
		if (num >= 0)
		{
			Apply(num);
		}
	}

	private void Apply(int code)
	{
		Keybinds.Info info = Keybinds.InfoOf(_capAction);
		if (code != 0 && Keybinds.IsReserved(code))
		{
			DeviceSounds.Deny();
			SetDescription(Keybinds.CodeName(code) + " can't be changed: Esc pauses and 1-0 pick hotbar slots. Press another key.");
			return;
		}
		List<GameAction> list = new List<GameAction>();
		int capSlot = _capSlot;
		Keybinds.Set(_capAction, capSlot, code, list);
		S.keyBindings = Keybinds.Save();
		GameSettings.NotifyChanged();
		EndCapture();
		DeviceSounds.Click();
		string text = ((code == 0) ? (info.label + ": " + ((capSlot == 0) ? "primary" : "secondary") + " key cleared.") : (info.label + " is now on " + Keybinds.CodeName(code) + "."));
		foreach (GameAction item in list)
		{
			text = text + "  " + Keybinds.InfoOf(item).label + " was also on " + Keybinds.CodeName(code) + ", so it moved off it (now: " + Keybinds.Names(item) + ").";
		}
		SetDescription(text);
	}

	private void BuildGameplay()
	{
		Header("AIMING");
		Selector("Aim Mode", "Hold: aim down sights while the right mouse button is held. Toggle: click it to raise the sights, click again to lower them.", () => new string[2] { "Hold", "Toggle" }, () => S.aimToggle ? 1 : 0, delegate(int i)
		{
			S.aimToggle = i == 1;
			GameSettings.NotifyChanged();
		});
		Slider("Aim Sensitivity", "Mouse speed while zoomed in through sights or a scope. 1.00 turns the view at the same speed on screen as from the hip; lower is steadier.", 0.2f, 2f, 0.05f, () => S.aimSensitivity, delegate(float v)
		{
			S.aimSensitivity = v;
			GameSettings.NotifyChanged();
		}, (float v) => v.ToString("0.00", CultureInfo.InvariantCulture));
		Header("VEHICLES");
		Slider("Rollover Speed", "Above this speed a car can roll over: hold a hard turn and the inside wheels lift, then it goes over (straighten up or brake in time to save it), and a car sliding sideways into a kerb trips. Tall SUVs, pickups and vans tip sooner than sedans and sports cars. Below it cars stay on their wheels however sharply you turn. Slide all the way right and cars never roll. The red band on the speedometer starts here.", 20f, 130f, 5f, () => S.rolloverSpeedMph, delegate(float v)
		{
			S.rolloverSpeedMph = v;
			GameSettings.NotifyChanged();
		}, (float v) => (!(v >= 130f)) ? (v.ToString("0", CultureInfo.InvariantCulture) + " MPH") : "NEVER");
		Header("WINDOW");
		Toggle("Pause When Tabbed Out", "Opens the pause menu when you switch to another window, so nothing happens while you're away. Off: the game keeps running and stays on screen behind other windows. Co-op games never pause.", () => S.pauseWhenUnfocused, delegate(bool v)
		{
			S.pauseWhenUnfocused = v;
			GameSettings.NotifyChanged();
		});
	}

	private void BuildInterface()
	{
		Toggle("Show Minimap", "The round map in the top-right corner.", () => S.showMinimap, delegate(bool v)
		{
			S.showMinimap = v;
			GameSettings.NotifyChanged();
		});
		Toggle("Show FPS Counter", "Frames per second in the top-right corner of the screen.", () => S.showFps, delegate(bool v)
		{
			S.showFps = v;
			GameSettings.NotifyChanged();
		});
		Header("READABILITY");
		Selector("HUD Size", "Makes the in-game HUD bigger or smaller: health, hotbar, minimap, level, trackers and waypoints. Menus and windows already fill the screen: use Text Size for them.", () => Array.ConvertAll(InterfaceSizes, (float v) => Mathf.RoundToInt(v * 100f) + "%"), delegate
		{
			int num = 0;
			for (int i = 1; i < InterfaceSizes.Length; i++)
			{
				if (Mathf.Abs(InterfaceSizes[i] - S.uiScale) < Mathf.Abs(InterfaceSizes[num] - S.uiScale))
				{
					num = i;
				}
			}
			return num;
		}, delegate(int i)
		{
			S.uiScale = InterfaceSizes[Mathf.Clamp(i, 0, InterfaceSizes.Length - 1)];
			GameSettings.NotifyChanged();
		});
		Selector("Text Size", "Bigger text everywhere on screen. Small labels grow the most. Large is a good start if text is hard to read on your screen.", () => UIAccess.TextSizeNames, () => S.textSize, delegate(int i)
		{
			S.textSize = i;
			GameSettings.NotifyChanged();
			ShowTab(_tab);
		});
		Toggle("Readable Font", "Swaps the wide techno lettering for plain letters and stops spacing out the letters of labels. Screens opened after the change use it.", () => S.readableFont, delegate(bool v)
		{
			S.readableFont = v;
			GameSettings.NotifyChanged();
			ShowTab(_tab);
		});
		Toggle("High Contrast Text", "Puts a dark outline around text so it stands out over bright signs and the sky.", () => S.highContrastText, delegate(bool v)
		{
			S.highContrastText = v;
			GameSettings.NotifyChanged();
			ShowTab(_tab);
		});
	}

	private void BuildColors()
	{
		Header("COLOR BLIND SUPPORT");
		Selector("Color Blind Mode", "Pick the kind of colour blindness you have. This turns on a screen filter that shifts the colours you can't tell apart into ones you can, and switches the HUD to a palette made for it. Protanopia = red-weak, Deuteranopia = green-weak, Tritanopia = blue-weak.", () => GameColors.FilterNames, () => S.colorBlindMode, delegate(int i)
		{
			S.colorBlindMode = i;
			GameSettings.SetHudPalette(S, GameColors.Preset(i));
			GameSettings.NotifyChanged();
			RefreshAll();
			SetDescription((i == 0) ? "Screen filter off, HUD colours back to the default palette." : ("Screen filter set for " + GameColors.FilterNames[i] + " and the HUD switched to the " + GameColors.FilterNames[i] + " palette. You can still change any colour below."));
		});
		Slider("Filter Strength", "How strongly the screen filter shifts colours (only while a Color Blind Mode is on). The interface isn't filtered: it uses the HUD colours below.", 0f, 100f, 5f, () => S.colorFilterStrength, delegate(float v)
		{
			S.colorFilterStrength = v;
			GameSettings.NotifyChanged();
		}, (float v) => v.ToString("0", CultureInfo.InvariantCulture) + "%");
		Header("HUD COLORS");
		string[] presetNames = new string[GameColors.PaletteNames.Length + 1];
		GameColors.PaletteNames.CopyTo(presetNames, 0);
		presetNames[presetNames.Length - 1] = "Custom";
		Selector("HUD Color Preset", "A ready-made set of interface colours. The colour-blind sets use colour pairs that stay easy to tell apart; High Contrast uses the brightest, most saturated colours.", () => presetNames, delegate
		{
			int num2 = GameColors.MatchPreset(GameSettings.HudPalette(S));
			return (num2 >= 0) ? num2 : (presetNames.Length - 1);
		}, delegate(int i)
		{
			if (i < GameColors.PaletteNames.Length)
			{
				GameSettings.SetHudPalette(S, GameColors.Preset(i));
				GameSettings.NotifyChanged();
				RefreshAll();
			}
		});
		ColorPreview();
		for (int num = 0; num < 10; num++)
		{
			ColorRow((HudColor)num);
		}
		RectTransform rectTransform = DeviceUI.Rect(_content, "Reset Colors");
		rectTransform.Layout(76f);
		((RectTransform)DeviceUI.Button(rectTransform, DeviceUI.Track("RESET HUD COLORS"), ButtonLook.Outline(MenuTheme.Accent, new Color(0.02f, 0.05f, 0.06f)), delegate
		{
			S.hudColors = new List<HudColorEntry>();
			GameSettings.NotifyChanged();
			ShowTab(_tab);
			SetDescription("Every HUD colour is back to its default.");
		}, MenuTheme.Display, 14).transform).Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, -4f), new Vector2(330f, 46f));
	}

	private static Color RoleColor(HudColor role)
	{
		return GameSettings.HudPalette(S)[(int)role];
	}

	private void SetRoleColor(HudColor role, Color c)
	{
		Color[] array = GameSettings.HudPalette(S);
		c.a = 1f;
		if (!GameColors.Same(array[(int)role], c))
		{
			array[(int)role] = c;
			GameSettings.SetHudPalette(S, array);
			GameSettings.NotifyChanged();
			RefreshAll();
		}
	}

	private void ColorPreview()
	{
		RectTransform rectTransform = DeviceUI.Rect(_content, "Color Preview");
		rectTransform.Layout(92f);
		Image image = DeviceUI.Img(rectTransform, new Color(0.01f, 0.015f, 0.025f, 1f), null, "Bg");
		image.rectTransform.FillParent(22f, 6f, 22f, 6f);
		RectTransform strip = DeviceUI.Rect(image.rectTransform, "Items").FillParent(18f, 8f, 18f, 8f);
		DeviceUI.HStack(strip, 10f, null, TextAnchor.MiddleCenter);
		Image health = Item("HEALTH", null, 120f);
		Image danger = Item("DANGER", null, 100f);
		Image warn = Item("WARNING", null, 100f);
		Image good = Item("HEALING", null, 100f);
		Image enemy = Item("BOUNTY", Minimap.IconSprite(MinimapIcon.Diamond), 80f);
		Image ally = Item("ALLY", Minimap.IconSprite(MinimapIcon.Dot), 70f);
		Image way = Item("WAYPOINT", Minimap.IconSprite(MinimapIcon.Pin), 90f);
		Image image2 = Item("CROSSHAIR", DeviceUI.Circle, 90f);
		image2.rectTransform.sizeDelta = new Vector2(4f, 4f);
		image2.rectTransform.anchoredPosition = new Vector2(0f, -17f);
		List<Image> crossParts = new List<Image> { image2 };
		(float, float, float, float)[] array = new(float, float, float, float)[4]
		{
			(0f, -6f, 2f, 8f),
			(0f, -24f, 2f, 8f),
			(9f, -18f, 8f, 2f),
			(-9f, -18f, 8f, 2f)
		};
		for (int i = 0; i < array.Length; i++)
		{
			(float, float, float, float) tuple = array[i];
			float item = tuple.Item1;
			float item2 = tuple.Item2;
			float item3 = tuple.Item3;
			float item4 = tuple.Item4;
			Image image3 = DeviceUI.Img(image2.rectTransform.parent, Color.white, null, "Tick");
			image3.gameObject.AddComponent<FixedColor>();
			image3.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(item, item2), new Vector2(item3, item4));
			crossParts.Add(image3);
		}
		Image reticle = Item("RETICLE", DeviceUI.Circle, 80f);
		reticle.rectTransform.sizeDelta = new Vector2(12f, 12f);
		reticle.rectTransform.anchoredPosition = new Vector2(0f, -13f);
		_refreshers.Add(Refresh);
		Refresh();
		Image Item(string caption, Sprite icon, float w)
		{
			RectTransform rectTransform2 = DeviceUI.Rect(strip, caption);
			rectTransform2.Layout(-1f, w);
			Image image4 = DeviceUI.Img(rectTransform2, Color.white, icon, "Swatch");
			image4.gameObject.AddComponent<FixedColor>();
			image4.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2((icon != null) ? 30f : (w - 16f), (icon != null) ? 30f : 12f));
			DeviceUI.Text(rectTransform2, DeviceUI.Track(caption), MenuTheme.Display, 10, MenuTheme.Dim, TextAnchor.LowerCenter, wrap: false, "Caption").rectTransform.FillParent(0f, 40f, 0f, 2f);
			return image4;
		}
		void Refresh()
		{
			Color[] array2 = GameSettings.HudPalette(S);
			health.color = array2[1];
			danger.color = array2[2];
			warn.color = array2[3];
			good.color = array2[4];
			enemy.color = array2[5];
			ally.color = array2[6];
			way.color = array2[7];
			foreach (Image item5 in crossParts)
			{
				item5.color = array2[8];
			}
			reticle.color = (GameColors.Same(array2[9], GameColors.PresetColor(0, HudColor.Reticle)) ? new Color(1f, 0.12f, 0.08f) : array2[9]);
		}
	}

	private void ColorRow(HudColor role)
	{
		int ri = (int)role;
		RectTransform row = Row(GameColors.RoleNames[ri], GameColors.RoleDescriptions[ri] + "  Pick a swatch, or click the colour box on the right to mix any colour.");
		RectTransform rectTransform = row.Find("Label") as RectTransform;
		if (rectTransform != null)
		{
			rectTransform.offsetMax = new Vector2(-580f, 0f);
		}
		RectTransform parent = ControlArea(row, 560f);
		List<Color> swatches = new List<Color> { GameColors.PresetColor(0, role) };
		Color[] swatches2 = GameColors.Swatches;
		foreach (Color color in swatches2)
		{
			if (!GameColors.Same(color, swatches[0]))
			{
				swatches.Add(color);
			}
		}
		List<Image> rings = new List<Image>();
		Vector2 anchorMin;
		for (int j = 0; j < swatches.Count; j++)
		{
			Color col = swatches[j];
			bool isDefault = j == 0;
			RectTransform rectTransform2 = DeviceUI.Rect(parent, "Swatch");
			anchorMin = (rectTransform2.anchorMax = new Vector2(0f, 0.5f));
			rectTransform2.anchorMin = anchorMin;
			rectTransform2.pivot = new Vector2(0f, 0.5f);
			rectTransform2.sizeDelta = new Vector2(26f, 26f);
			rectTransform2.anchoredPosition = new Vector2((float)j * 31f, 0f);
			Image image = DeviceUI.Img(rectTransform2, col, DeviceUI.Circle, "Fill");
			image.gameObject.AddComponent<FixedColor>();
			image.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(20f, 20f));
			Image image2 = DeviceUI.Img(rectTransform2, Color.white, DeviceUI.Ring, "Ring");
			image2.rectTransform.FillParent(-3f, -3f, -3f, -3f);
			rings.Add(image2);
			if (isDefault)
			{
				DeviceUI.Img(rectTransform2, MenuTheme.Faint, null, "Default Mark").rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(10f, 2f));
			}
			DeviceUI.Clickable(rectTransform2, delegate
			{
				SetRoleColor(role, col);
				SetDescription(GameColors.RoleNames[ri] + ": #" + GameColors.ToHex(col) + (isDefault ? " (default)." : "."));
			});
		}
		RectTransform rectTransform3 = DeviceUI.Rect(parent, "Current");
		anchorMin = (rectTransform3.anchorMax = new Vector2(1f, 0.5f));
		rectTransform3.anchorMin = anchorMin;
		rectTransform3.pivot = new Vector2(1f, 0.5f);
		rectTransform3.sizeDelta = new Vector2(92f, 40f);
		rectTransform3.anchoredPosition = Vector2.zero;
		Image boxFill = DeviceUI.Img(rectTransform3, Color.white, DeviceUI.Chamfer, "Fill");
		boxFill.gameObject.AddComponent<FixedColor>();
		boxFill.rectTransform.FillParent(3f, 3f, 3f, 3f);
		DeviceUI.Img(rectTransform3, MenuTheme.Accent.Alpha(0.5f), DeviceUI.ChamferBorder, "Frame").rectTransform.FillParent();
		Text boxText = DeviceUI.Text(rectTransform3, "", MenuTheme.Display, 11, Color.black, TextAnchor.MiddleCenter, wrap: false, "Hex");
		boxText.rectTransform.FillParent();
		RectTransform mixer = null;
		DeviceUI.Clickable(rectTransform3, delegate
		{
			if (mixer != null)
			{
				UnityEngine.Object.Destroy(mixer.gameObject);
				mixer = null;
			}
			else
			{
				mixer = ColorMixer(role, row.GetSiblingIndex() + 1);
			}
		});
		_refreshers.Add(Refresh);
		Refresh();
		void Refresh()
		{
			Color color2 = RoleColor(role);
			for (int k = 0; k < rings.Count; k++)
			{
				rings[k].enabled = GameColors.Same(color2, swatches[k]);
			}
			boxFill.color = color2;
			boxText.text = "#" + GameColors.ToHex(color2);
			boxText.color = ((color2.grayscale > 0.45f) ? new Color(0.02f, 0.03f, 0.05f) : Color.white);
		}
	}

	private RectTransform ColorMixer(HudColor role, int siblingIndex)
	{
		RectTransform rt = DeviceUI.Rect(_content, "Mixer " + role);
		rt.Layout(150f);
		rt.SetSiblingIndex(siblingIndex);
		DeviceUI.Img(rt, MenuTheme.Accent.Alpha(0.04f), null, "Bg").rectTransform.FillParent(22f, 0f, 22f);
		Color.RGBToHSV(RoleColor(role), out float h, out float sat, out float val);
		Texture2D gradient = GradientTexture((float x) => Color.HSVToRGB(x, 1f, 1f));
		Texture2D satTex = GradientTexture((float x) => Color.white);
		Texture2D valTex = GradientTexture((float x) => Color.white);
		bool silent = false;
		Action hs = MiniSlider(rt, "HUE", 16f, gradient, () => h, delegate(float v)
		{
			h = v;
			Changed();
		});
		Action ss = MiniSlider(rt, "SATURATION", 58f, satTex, () => sat, delegate(float v)
		{
			sat = v;
			Changed();
		});
		Action vs = MiniSlider(rt, "BRIGHTNESS", 100f, valTex, () => val, delegate(float v)
		{
			val = v;
			Changed();
		});
		Repaint();
		_refreshers.Add(Refresh);
		return rt;
		void Changed()
		{
			if (!silent)
			{
				Repaint();
				SetRoleColor(role, Color.HSVToRGB(h, sat, val));
			}
		}
		void Refresh()
		{
			if (!(rt == null))
			{
				Color color = RoleColor(role);
				if (!GameColors.Same(color, Color.HSVToRGB(h, sat, val)))
				{
					Color.RGBToHSV(color, out h, out sat, out val);
					silent = true;
					hs();
					ss();
					vs();
					silent = false;
					Repaint();
				}
			}
		}
		void Repaint()
		{
			Fill(satTex, (float x) => Color.HSVToRGB(h, x, Mathf.Max(val, 0.25f)));
			Fill(valTex, (float x) => Color.HSVToRGB(h, sat, x));
		}
	}

	private Action MiniSlider(RectTransform parent, string caption, float top, Texture2D gradient, Func<float> get, Action<float> set)
	{
		Text text = DeviceUI.Text(parent, DeviceUI.Track(caption), MenuTheme.Display, 11, MenuTheme.Dim, TextAnchor.MiddleLeft, wrap: false, caption);
		text.rectTransform.anchorMin = new Vector2(0f, 1f);
		text.rectTransform.anchorMax = new Vector2(0f, 1f);
		text.rectTransform.pivot = new Vector2(0f, 1f);
		text.rectTransform.sizeDelta = new Vector2(200f, 30f);
		text.rectTransform.anchoredPosition = new Vector2(48f, 0f - top);
		RectTransform rectTransform = DeviceUI.Rect(parent, caption + " Slider");
		rectTransform.anchorMin = new Vector2(0f, 1f);
		rectTransform.anchorMax = new Vector2(1f, 1f);
		rectTransform.pivot = new Vector2(0.5f, 1f);
		rectTransform.offsetMin = new Vector2(260f, 0f - top - 30f);
		rectTransform.offsetMax = new Vector2(-48f, 0f - top);
		rectTransform.gameObject.SetActive(value: false);
		rectTransform.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
		RectTransform rectTransform2 = DeviceUI.Rect(rectTransform, "Track");
		rectTransform2.anchorMin = new Vector2(0f, 0.5f);
		rectTransform2.anchorMax = new Vector2(1f, 0.5f);
		rectTransform2.sizeDelta = new Vector2(0f, 14f);
		RawImage rawImage = rectTransform2.gameObject.AddComponent<RawImage>();
		rawImage.texture = gradient;
		rawImage.raycastTarget = false;
		Image image = DeviceUI.Img(DeviceUI.Rect(rectTransform, "Handle Area").FillParent(), Color.white, null, "Handle");
		image.rectTransform.anchorMin = new Vector2(0f, 0f);
		image.rectTransform.anchorMax = new Vector2(0f, 1f);
		image.rectTransform.sizeDelta = new Vector2(6f, 0f);
		Outline outline = image.gameObject.AddComponent<Outline>();
		outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
		outline.effectDistance = new Vector2(1.5f, 1.5f);
		Slider slider = rectTransform.gameObject.AddComponent<Slider>();
		slider.handleRect = image.rectTransform;
		slider.targetGraphic = image;
		slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
		slider.navigation = new Navigation
		{
			mode = Navigation.Mode.None
		};
		slider.minValue = 0f;
		slider.maxValue = 1f;
		rectTransform.gameObject.SetActive(value: true);
		bool quiet = false;
		slider.onValueChanged.AddListener(delegate(float v)
		{
			if (!quiet)
			{
				set(v);
			}
		});
		Refresh();
		return Refresh;
		void Refresh()
		{
			quiet = true;
			slider.value = get();
			quiet = false;
		}
	}

	private Texture2D GradientTexture(Func<float, Color> f)
	{
		Texture2D texture2D = new Texture2D(128, 1, TextureFormat.RGBA32, mipChain: false)
		{
			wrapMode = TextureWrapMode.Clamp,
			hideFlags = HideFlags.DontSave
		};
		Fill(texture2D, f);
		_gradients.Add(texture2D);
		return texture2D;
	}

	private void ReleaseGradients()
	{
		foreach (Texture2D gradient in _gradients)
		{
			if (gradient != null)
			{
				UnityEngine.Object.Destroy(gradient);
			}
		}
		_gradients.Clear();
	}

	private static void Fill(Texture2D t, Func<float, Color> f)
	{
		Color[] array = new Color[t.width];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = f((float)i / ((float)array.Length - 1f));
		}
		t.SetPixels(array);
		t.Apply(updateMipmaps: false);
	}

	private RectTransform Row(string label, string description, float height = 64f)
	{
		RectTransform rectTransform = DeviceUI.Rect(_content, "Row " + label);
		rectTransform.Layout(height);
		Image image = DeviceUI.Img(rectTransform, MenuTheme.RowBg, null, "Bg", raycast: true);
		image.rectTransform.FillParent();
		UIHover uIHover = rectTransform.gameObject.AddComponent<UIHover>();
		uIHover.target = image;
		uIHover.normal = MenuTheme.RowBg;
		uIHover.hover = MenuTheme.Accent.Alpha(0.07f);
		rectTransform.gameObject.AddComponent<PointerEnterCallback>().onEnter = delegate
		{
			SetDescription(description);
		};
		DeviceUI.Text(rectTransform, label, MenuTheme.BodyBold, 25, MenuTheme.Text, TextAnchor.MiddleLeft, wrap: false, "Label").rectTransform.FillParent(22f, 0f, 480f);
		return rectTransform;
	}

	private static RectTransform ControlArea(RectTransform row, float width = 440f)
	{
		RectTransform rectTransform = DeviceUI.Rect(row, "Control");
		rectTransform.anchorMin = new Vector2(1f, 0f);
		rectTransform.anchorMax = new Vector2(1f, 1f);
		rectTransform.pivot = new Vector2(1f, 0.5f);
		rectTransform.sizeDelta = new Vector2(width, 0f);
		rectTransform.anchoredPosition = new Vector2(-22f, 0f);
		return rectTransform;
	}

	private void Header(string text)
	{
		RectTransform rectTransform = DeviceUI.Rect(_content, "Header " + text);
		rectTransform.Layout(58f);
		DeviceUI.Text(rectTransform, DeviceUI.Track(text), MenuTheme.Display, 14, MenuTheme.Accent, TextAnchor.LowerLeft).rectTransform.FillParent(22f, 0f, 22f, 10f);
	}

	private void Binding(string action, string keys)
	{
		RectTransform rectTransform = DeviceUI.Rect(_content, "Binding " + action);
		rectTransform.Layout(40f);
		DeviceUI.Text(rectTransform, action, MenuTheme.Body, 21, MenuTheme.Dim).rectTransform.FillParent(22f, 0f, 480f);
		DeviceUI.Text(rectTransform, keys, MenuTheme.BodyBold, 21, MenuTheme.Text, TextAnchor.MiddleRight).rectTransform.FillParent(480f, 0f, 22f);
	}

	private void Selector(string label, string description, Func<string[]> options, Func<int> get, Action<int> set)
	{
		RectTransform rectTransform = ControlArea(Row(label, description));
		string[] opts = options();
		int count = Mathf.Max(1, opts.Length);
		RectTransform rt = DeviceUI.Rect(rectTransform, "Value Hit").FillParent(52f, 0f, 52f);
		Text value = DeviceUI.Text(rectTransform, "", MenuTheme.BodyBold, 24, MenuTheme.Text, TextAnchor.MiddleCenter, wrap: false, "Value");
		value.rectTransform.FillParent(56f, 0f, 56f, 8f);
		RectTransform rectTransform2 = DeviceUI.Rect(rectTransform, "Position");
		rectTransform2.anchorMin = new Vector2(0f, 0f);
		rectTransform2.anchorMax = new Vector2(1f, 0f);
		rectTransform2.pivot = new Vector2(0.5f, 0f);
		rectTransform2.offsetMin = new Vector2(70f, 10f);
		rectTransform2.offsetMax = new Vector2(-70f, 13f);
		DeviceUI.HStack(rectTransform2, 4f);
		List<Image> segs = new List<Image>();
		if (count <= 12)
		{
			for (int i = 0; i < count; i++)
			{
				Image image = DeviceUI.Img(rectTransform2, MenuTheme.Track, null, "Seg");
				image.Layout(-1f, -1f, 1f);
				segs.Add(image);
			}
		}
		Arrow(rectTransform, left: true, delegate
		{
			Step(-1);
		});
		Arrow(rectTransform, left: false, delegate
		{
			Step(1);
		});
		DeviceUI.Clickable(rt, delegate
		{
			Step(1);
		});
		_refreshers.Add(Refresh);
		Refresh();
		void Refresh()
		{
			int num = Mathf.Clamp(get(), 0, count - 1);
			value.text = ((opts.Length != 0) ? opts[num] : "-");
			for (int j = 0; j < segs.Count; j++)
			{
				segs[j].color = ((j == num) ? MenuTheme.Accent : MenuTheme.Track);
			}
		}
		void Step(int dir)
		{
			if (opts.Length != 0)
			{
				int obj = ((Mathf.Clamp(get(), 0, count - 1) + dir) % count + count) % count;
				set(obj);
				Refresh();
			}
		}
	}

	private static void Arrow(RectTransform area, bool left, Action onClick)
	{
		RectTransform rectTransform = DeviceUI.Rect(area, left ? "Prev" : "Next");
		Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(left ? 0f : 1f, 0.5f));
		rectTransform.anchorMin = anchorMin;
		rectTransform.pivot = new Vector2(left ? 0f : 1f, 0.5f);
		rectTransform.sizeDelta = new Vector2(44f, 44f);
		rectTransform.anchoredPosition = Vector2.zero;
		DeviceUI.Img(rectTransform, MenuTheme.Accent.Alpha(0.35f), DeviceUI.Border, "Frame").rectTransform.FillParent();
		Image image = DeviceUI.Img(rectTransform, MenuTheme.Accent, MenuTheme.Chevron, "Icon");
		image.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));
		if (left)
		{
			image.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
		}
		Image image2 = DeviceUI.Img(rectTransform, MenuTheme.Accent.Alpha(0f), null, "Hover");
		image2.rectTransform.FillParent();
		image2.transform.SetAsFirstSibling();
		DeviceUI.Clickable(rectTransform, onClick, image2, MenuTheme.Accent.Alpha(0f), MenuTheme.Accent.Alpha(0.16f));
	}

	private void Slider(string label, string description, float min, float max, float step, Func<float> get, Action<float> set, Func<float, string> format)
	{
		RectTransform parent = ControlArea(Row(label, description));
		Text value = DeviceUI.Text(parent, "", MenuTheme.BodyBold, 24, MenuTheme.Text, TextAnchor.MiddleRight, wrap: false, "Value");
		value.rectTransform.anchorMin = new Vector2(1f, 0f);
		value.rectTransform.anchorMax = new Vector2(1f, 1f);
		value.rectTransform.pivot = new Vector2(1f, 0.5f);
		value.rectTransform.sizeDelta = new Vector2(80f, 0f);
		value.rectTransform.anchoredPosition = Vector2.zero;
		RectTransform rectTransform = DeviceUI.Rect(parent, "Slider");
		rectTransform.anchorMin = new Vector2(0f, 0.5f);
		rectTransform.anchorMax = new Vector2(1f, 0.5f);
		rectTransform.pivot = new Vector2(0.5f, 0.5f);
		rectTransform.offsetMin = new Vector2(12f, -16f);
		rectTransform.offsetMax = new Vector2(-104f, 16f);
		rectTransform.gameObject.SetActive(value: false);
		rectTransform.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
		Image image = DeviceUI.Img(rectTransform, MenuTheme.Track, MenuTheme.Pill, "Track");
		image.rectTransform.anchorMin = new Vector2(0f, 0.5f);
		image.rectTransform.anchorMax = new Vector2(1f, 0.5f);
		image.rectTransform.sizeDelta = new Vector2(0f, 6f);
		image.pixelsPerUnitMultiplier = 5f;
		RectTransform rectTransform2 = DeviceUI.Rect(rectTransform, "Fill Area");
		rectTransform2.anchorMin = new Vector2(0f, 0.5f);
		rectTransform2.anchorMax = new Vector2(1f, 0.5f);
		rectTransform2.sizeDelta = new Vector2(0f, 6f);
		Image image2 = DeviceUI.Img(rectTransform2, MenuTheme.Accent, MenuTheme.Pill, "Fill");
		image2.pixelsPerUnitMultiplier = 5f;
		image2.rectTransform.anchorMin = Vector2.zero;
		image2.rectTransform.anchorMax = new Vector2(0f, 1f);
		image2.rectTransform.sizeDelta = Vector2.zero;
		Image image3 = DeviceUI.Img(DeviceUI.Rect(rectTransform, "Handle Area").FillParent(), Color.white, DeviceUI.Circle, "Handle");
		image3.rectTransform.anchorMin = new Vector2(0f, 0.5f);
		image3.rectTransform.anchorMax = new Vector2(0f, 0.5f);
		image3.rectTransform.sizeDelta = new Vector2(22f, 22f);
		DeviceUI.Img(image3.transform, MenuTheme.Accent, DeviceUI.Ring, "Ring").rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 34f));
		Slider slider = rectTransform.gameObject.AddComponent<Slider>();
		slider.fillRect = image2.rectTransform;
		slider.handleRect = image3.rectTransform;
		slider.targetGraphic = image3;
		slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
		slider.navigation = new Navigation
		{
			mode = Navigation.Mode.None
		};
		slider.transition = Selectable.Transition.ColorTint;
		slider.colors = DeviceUI.Tints(Color.white, Color.Lerp(Color.white, MenuTheme.Accent, 0.4f), MenuTheme.Accent);
		int num = Mathf.Max(1, Mathf.RoundToInt((max - min) / step));
		slider.wholeNumbers = true;
		slider.minValue = 0f;
		slider.maxValue = num;
		rectTransform.gameObject.SetActive(value: true);
		bool silent = false;
		slider.onValueChanged.AddListener(delegate(float i)
		{
			if (!silent)
			{
				float num2 = Mathf.Clamp(min + i * step, min, max);
				set(num2);
				value.text = format(num2);
			}
		});
		_refreshers.Add(Refresh);
		Refresh();
		void Refresh()
		{
			float num2 = get();
			silent = true;
			slider.value = Mathf.Round((num2 - min) / step);
			silent = false;
			value.text = format(num2);
		}
	}

	private void Toggle(string label, string description, Func<bool> get, Action<bool> set)
	{
		RectTransform rectTransform = ControlArea(Row(label, description));
		RectTransform rectTransform2 = DeviceUI.Rect(rectTransform, "Switch");
		Vector2 anchorMin = (rectTransform2.anchorMax = new Vector2(1f, 0.5f));
		rectTransform2.anchorMin = anchorMin;
		rectTransform2.pivot = new Vector2(1f, 0.5f);
		rectTransform2.sizeDelta = new Vector2(68f, 32f);
		rectTransform2.anchoredPosition = Vector2.zero;
		Image pill = DeviceUI.Img(rectTransform2, MenuTheme.Track, MenuTheme.Pill, "Pill");
		pill.rectTransform.FillParent();
		Image knob = DeviceUI.Img(rectTransform2, Color.white, DeviceUI.Circle, "Knob");
		RectTransform rectTransform3 = knob.rectTransform;
		anchorMin = (knob.rectTransform.anchorMax = new Vector2(0f, 0.5f));
		rectTransform3.anchorMin = anchorMin;
		knob.rectTransform.pivot = new Vector2(0.5f, 0.5f);
		knob.rectTransform.sizeDelta = new Vector2(24f, 24f);
		Text state = DeviceUI.Text(rectTransform, "", MenuTheme.Display, 15, MenuTheme.Dim, TextAnchor.MiddleRight, wrap: false, "State");
		state.rectTransform.anchorMin = new Vector2(1f, 0f);
		state.rectTransform.anchorMax = new Vector2(1f, 1f);
		state.rectTransform.pivot = new Vector2(1f, 0.5f);
		state.rectTransform.sizeDelta = new Vector2(80f, 0f);
		state.rectTransform.anchoredPosition = new Vector2(-84f, 0f);
		DeviceUI.Clickable(rectTransform, delegate
		{
			set(!get());
			Refresh();
		});
		_refreshers.Add(Refresh);
		Refresh();
		void Refresh()
		{
			bool flag = get();
			pill.color = (flag ? MenuTheme.Accent : MenuTheme.Track);
			knob.color = (flag ? new Color(0.02f, 0.05f, 0.06f) : MenuTheme.Dim);
			knob.rectTransform.anchoredPosition = new Vector2(flag ? 52f : 16f, 0f);
			state.text = DeviceUI.Track(flag ? "ON" : "OFF");
			state.color = (flag ? MenuTheme.Accent : MenuTheme.Faint);
		}
	}
}
