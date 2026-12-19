using System;
using CyberpunkCity;
using Devices;
using GameHUD;
using GameMenu;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Story;

public class TutorialChoice : MonoBehaviour
{
	public const string AskedFlag = "tutorial-choice";

	private Action<bool> _done;

	private bool _chosen;

	private float _shownAt;

	private CanvasGroup _group;

	private Text _hint;

	private static readonly Color Accent = new Color(0.3f, 0.88f, 1f);

	private bool _pad;

	public static TutorialChoice Current { get; private set; }

	public static bool Open => Current != null;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Current = null;
	}

	public static void Ask(Action<bool> done)
	{
		if (Current != null)
		{
			TutorialChoice current = Current;
			current._done = (Action<bool>)Delegate.Combine(current._done, done);
		}
		else
		{
			Current = new GameObject("Tutorial Choice").AddComponent<TutorialChoice>();
			Current._done = done;
		}
	}

	private void Start()
	{
		_shownAt = Time.unscaledTime;
		MenuTheme.EnsureEventSystem();
		Build();
		Capture(on: true);
	}

	private void OnDestroy()
	{
		if (Current == this)
		{
			Current = null;
		}
	}

	private void Capture(bool on)
	{
		CityPlayerController.UIWantsCursor = on;
		CityPlayerController.UIWantsKeyboard = on;
		Cursor.lockState = ((!on) ? CursorLockMode.Locked : CursorLockMode.None);
		Cursor.visible = on;
		if (!on && EventSystem.current != null)
		{
			EventSystem.current.SetSelectedGameObject(null);
		}
	}

	private void Build()
	{
		Canvas canvas = base.gameObject.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 95;
		CanvasScaler canvasScaler = base.gameObject.AddComponent<CanvasScaler>();
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
		canvasScaler.matchWidthOrHeight = 0.5f;
		base.gameObject.AddComponent<GraphicRaycaster>();
		_group = base.gameObject.AddComponent<CanvasGroup>();
		_group.alpha = 0f;
		RectTransform parent = (RectTransform)base.transform;
		DeviceUI.Img(parent, new Color(0.01f, 0.015f, 0.03f, 0.82f), null, "Dim", raycast: true).rectTransform.FillParent();
		Image image = DeviceUI.Panel(parent, HUDTheme.PanelBg, Accent.WithAlpha(0.7f), "Panel", DeviceUI.Chamfer);
		image.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 470f));
		RectTransform rectTransform = image.rectTransform;
		DeviceUI.Text(rectTransform, DeviceUI.Track("HSC NEURAL OS  //  FIRST BOOT"), DeviceFonts.Display, 15, Accent, TextAnchor.UpperCenter).rectTransform.TopStrip(34f, 26f, 40f, 40f);
		Text text = DeviceUI.Text(rectTransform, "PLAY THE TUTORIAL?", DeviceFonts.Heavy, 46, Color.white, TextAnchor.UpperCenter);
		text.rectTransform.TopStrip(70f, 60f, 40f, 40f);
		DeviceUI.AddGlow(text, Accent, 0.5f);
		Text text2 = DeviceUI.Text(rectTransform, "The tutorial walks you through moving, gearing up, fighting, taking your first bounty and finding your way around, with a voice guide for every step.\n\nNew to the game? Play it. Know the ropes? Skip it: you get your gear back and go straight to the story missions.", DeviceFonts.Body, 23, HUDTheme.TextMain, TextAnchor.UpperCenter, wrap: true);
		text2.rectTransform.TopStrip(146f, 170f, 70f, 70f);
		text2.lineSpacing = 1.1f;
		RectTransform parent2 = DeviceUI.Rect(rectTransform, "Buttons").Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 74f), new Vector2(760f, 74f));
		Button button = DeviceUI.Button(parent2, DeviceUI.Track("PLAY TUTORIAL"), ButtonLook.Solid(Accent, new Color(0.02f, 0.04f, 0.08f, 1f)), delegate
		{
			Choose(play: true);
		}, DeviceFonts.Heavy, 24);
		((RectTransform)button.transform).Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(370f, 74f));
		((RectTransform)DeviceUI.Button(parent2, DeviceUI.Track("SKIP TUTORIAL"), ButtonLook.Outline(HUDTheme.Warn, HUDTheme.PanelBg), delegate
		{
			Choose(play: false);
		}, DeviceFonts.Heavy, 24).transform).Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(370f, 74f));
		_hint = DeviceUI.Text(rectTransform, "", DeviceFonts.BodyBold, 18, HUDTheme.TextDim, TextAnchor.LowerCenter);
		_hint.rectTransform.FillParent(30f, 0f, 30f, 22f);
		if (EventSystem.current != null)
		{
			EventSystem.current.SetSelectedGameObject(button.gameObject);
		}
	}

	private void Update()
	{
		if (_chosen)
		{
			return;
		}
		_group.alpha = Mathf.MoveTowards(_group.alpha, 1f, Time.unscaledDeltaTime * 4f);
		CityPlayerController.UIWantsCursor = true;
		CityPlayerController.UIWantsKeyboard = true;
		if (Cursor.lockState != CursorLockMode.None)
		{
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
		}
		Gamepad current = Gamepad.current;
		Keyboard current2 = Keyboard.current;
		bool flag = Keybinds.UsingGamepad && Keybinds.GamepadConnected;
		if (flag != _pad || _hint.text.Length == 0)
		{
			_pad = flag;
			_hint.text = (_pad ? (Keybinds.PadButtonName(PadButton.A) + "  Play the tutorial      " + Keybinds.PadButtonName(PadButton.X) + "  Skip it") : "ENTER  Play the tutorial      BACKSPACE  Skip it");
		}
		if (Time.unscaledTime - _shownAt < 0.6f)
		{
			return;
		}
		if (current2 != null)
		{
			if (current2.enterKey.wasPressedThisFrame || current2.numpadEnterKey.wasPressedThisFrame)
			{
				Choose(play: true);
				return;
			}
			if (current2.backspaceKey.wasPressedThisFrame)
			{
				Choose(play: false);
				return;
			}
		}
		if (current != null)
		{
			if (current.buttonSouth.wasPressedThisFrame)
			{
				Choose(play: true);
			}
			else if (current.buttonWest.wasPressedThisFrame)
			{
				Choose(play: false);
			}
		}
	}

	private void Choose(bool play)
	{
		if (!_chosen)
		{
			_chosen = true;
			StoryState.SetFlag("tutorial-choice");
			DeviceSounds.Click();
			Capture(on: false);
			Action<bool> done = _done;
			_done = null;
			try
			{
				done?.Invoke(play);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
			UnityEngine.Object.Destroy(base.gameObject);
		}
	}
}
