using System;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Story;

public class MemoryChooser : MonoBehaviour
{
	private static MemoryChooser _open;

	private MemoryRecord _rec;

	private CanvasGroup _group;

	private RectTransform _panel;

	private float _opened;

	private bool _closing;

	private CursorLockMode _lock;

	private bool _visible;

	public static bool IsOpen => _open != null;

	public static string LastChoice { get; private set; } = "";

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_open = null;
		LastChoice = "";
	}

	public static MemoryChooser Open(MemoryRecord rec)
	{
		if (rec == null)
		{
			return null;
		}
		if (_open != null)
		{
			_open.Close("cancel");
		}
		MemoryChooser memoryChooser = new GameObject("Memory Chooser").AddComponent<MemoryChooser>();
		memoryChooser._rec = rec;
		memoryChooser.Build();
		_open = memoryChooser;
		return memoryChooser;
	}

	public static void Choose(string choice)
	{
		if (_open != null)
		{
			_open.Close(choice);
		}
	}

	private void Build()
	{
		Color accent = _rec.accent;
		Canvas canvas = base.gameObject.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 85;
		CanvasScaler canvasScaler = base.gameObject.AddComponent<CanvasScaler>();
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
		canvasScaler.matchWidthOrHeight = 0.5f;
		base.gameObject.AddComponent<GraphicRaycaster>();
		_group = base.gameObject.AddComponent<CanvasGroup>();
		_group.alpha = 0f;
		RectTransform parent = (RectTransform)base.transform;
		DeviceUI.Img(parent, new Color(0f, 0.02f, 0.04f, 0.45f), null, "Dim", raycast: true).rectTransform.FillParent();
		_panel = HUDTheme.Rect("Hologram", parent);
		RectTransform panel = _panel;
		Vector2 anchorMin = (_panel.anchorMax = new Vector2(0.5f, 0.5f));
		panel.anchorMin = anchorMin;
		_panel.sizeDelta = new Vector2(760f, 430f);
		DeviceUI.Panel(_panel, new Color(accent.r * 0.08f, accent.g * 0.1f, accent.b * 0.14f, 0.82f), accent.WithAlpha(0.9f), "Frame").rectTransform.FillParent();
		Image image = DeviceUI.Img(_panel, accent.WithAlpha(0.16f), HUDTheme.Glow, "Glow");
		image.rectTransform.FillParent(-140f, -140f, -140f, -140f);
		image.transform.SetAsFirstSibling();
		for (int i = 0; i < 26; i++)
		{
			Image image2 = DeviceUI.Img(_panel, accent.WithAlpha(0.05f), null, "Scan");
			image2.rectTransform.anchorMin = new Vector2(0f, 1f);
			image2.rectTransform.anchorMax = new Vector2(1f, 1f);
			image2.rectTransform.pivot = new Vector2(0.5f, 1f);
			image2.rectTransform.sizeDelta = new Vector2(-4f, 2f);
			image2.rectTransform.anchoredPosition = new Vector2(0f, -8f - (float)i * 16.4f);
		}
		DeviceUI.Text(_panel, DeviceUI.Track("MEMORY CHIP INSERTED  //  " + _rec.label), DeviceFonts.Display, 14, accent, TextAnchor.UpperLeft, wrap: false, "Kicker").rectTransform.FillParent(36f, 30f, 36f);
		Text text = DeviceUI.Text(_panel, _rec.title, DeviceFonts.Heavy, 46, Color.white, TextAnchor.UpperLeft, wrap: false, "Title");
		text.rectTransform.FillParent(36f, 58f, 36f);
		DeviceUI.Shadow(text);
		DeviceUI.Text(_panel, _rec.blurb, DeviceFonts.Body, 21, new Color(0.82f, 0.9f, 0.96f), TextAnchor.UpperLeft, wrap: true, "Blurb").rectTransform.FillParent(36f, 126f, 36f);
		string s = (StoryState.HasMemory(_rec.id) ? "PLAYED BEFORE" : "NEW MEMORY");
		DeviceUI.Text(_panel, DeviceUI.Track(s), DeviceFonts.Display, 12, StoryState.HasMemory(_rec.id) ? HUDTheme.TextDim : new Color(1f, 0.85f, 0.4f), TextAnchor.UpperRight, wrap: false, "Seen").rectTransform.FillParent(36f, 30f, 36f);
		ButtonLook look = ButtonLook.Outline(accent, new Color(0.02f, 0.05f, 0.08f, 0.9f));
		Place(DeviceUI.Button(_panel, "WATCH THE MEMORY   [1]", look, delegate
		{
			Close("watch");
		}, DeviceFonts.Display, 20, "Watch"), new Vector2(36f, -250f), new Vector2(330f, 74f));
		Text text2 = DeviceUI.Text(_panel, "Play it as a film.", DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.UpperCenter, wrap: false, "Watch Hint");
		RectTransform rectTransform = text2.rectTransform;
		RectTransform rectTransform2 = text2.rectTransform;
		Vector2 vector2 = (text2.rectTransform.pivot = new Vector2(0f, 1f));
		anchorMin = (rectTransform2.anchorMax = vector2);
		rectTransform.anchorMin = anchorMin;
		text2.rectTransform.anchoredPosition = new Vector2(36f, -330f);
		text2.rectTransform.sizeDelta = new Vector2(330f, 24f);
		Place(DeviceUI.Button(_panel, "LISTEN TO IT   [2]", look, delegate
		{
			Close("listen");
		}, DeviceFonts.Display, 20, "Listen"), new Vector2(394f, -250f), new Vector2(330f, 74f));
		Text text3 = DeviceUI.Text(_panel, "Hear it while you keep playing.", DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.UpperCenter, wrap: false, "Listen Hint");
		RectTransform rectTransform3 = text3.rectTransform;
		RectTransform rectTransform4 = text3.rectTransform;
		vector2 = (text3.rectTransform.pivot = new Vector2(0f, 1f));
		anchorMin = (rectTransform4.anchorMax = vector2);
		rectTransform3.anchorMin = anchorMin;
		text3.rectTransform.anchoredPosition = new Vector2(394f, -330f);
		text3.rectTransform.sizeDelta = new Vector2(330f, 24f);
		Button button = DeviceUI.Button(_panel, "EJECT  [ESC]", ButtonLook.Outline(HUDTheme.TextDim, new Color(0.02f, 0.04f, 0.06f, 0.8f)), delegate
		{
			Close("cancel");
		}, DeviceFonts.Display, 13, "Eject");
		RectTransform component = button.GetComponent<RectTransform>();
		RectTransform component2 = button.GetComponent<RectTransform>();
		vector2 = (button.GetComponent<RectTransform>().pivot = new Vector2(1f, 0f));
		anchorMin = (component2.anchorMax = vector2);
		component.anchorMin = anchorMin;
		button.GetComponent<RectTransform>().anchoredPosition = new Vector2(-24f, 18f);
		button.GetComponent<RectTransform>().sizeDelta = new Vector2(150f, 36f);
		_lock = Cursor.lockState;
		_visible = Cursor.visible;
		CityPlayerController.UIWantsKeyboard = true;
		CityPlayerController.UIWantsCursor = true;
		Cursor.lockState = CursorLockMode.None;
		Cursor.visible = true;
		_opened = Time.unscaledTime;
	}

	private static void Place(Button b, Vector2 topLeft, Vector2 size)
	{
		RectTransform component = b.GetComponent<RectTransform>();
		Vector2 vector = (component.pivot = new Vector2(0f, 1f));
		Vector2 anchorMin = (component.anchorMax = vector);
		component.anchorMin = anchorMin;
		component.anchoredPosition = topLeft;
		component.sizeDelta = size;
	}

	private void Update()
	{
		if (_closing)
		{
			return;
		}
		float num = Time.unscaledTime - _opened;
		_group.alpha = Mathf.Clamp01(num * 5f);
		float x = Mathf.Lerp(0.92f, 1f, Mathf.Clamp01(num * 6f));
		_panel.localScale = new Vector3(x, Mathf.Lerp(0.2f, 1f, Mathf.Clamp01(num * 6f)), 1f);
		if (Cursor.lockState != CursorLockMode.None)
		{
			Cursor.lockState = CursorLockMode.None;
		}
		Cursor.visible = true;
		CityPlayerController.UIWantsKeyboard = true;
		CityPlayerController.UIWantsCursor = true;
		Keyboard current = Keyboard.current;
		if (current != null && !(num < 0.25f))
		{
			if (current.digit1Key.wasPressedThisFrame || current.numpad1Key.wasPressedThisFrame || current.wKey.wasPressedThisFrame)
			{
				Close("watch");
			}
			else if (current.digit2Key.wasPressedThisFrame || current.numpad2Key.wasPressedThisFrame || current.lKey.wasPressedThisFrame)
			{
				Close("listen");
			}
			else if (current.escapeKey.wasPressedThisFrame || current.backspaceKey.wasPressedThisFrame)
			{
				Close("cancel");
			}
		}
	}

	private void Close(string choice)
	{
		if (_closing)
		{
			return;
		}
		_closing = true;
		LastChoice = choice;
		if (_open == this)
		{
			_open = null;
		}
		CityPlayerController.UIWantsKeyboard = false;
		CityPlayerController.UIWantsCursor = false;
		Cursor.lockState = CursorLockMode.Locked;
		Cursor.visible = false;
		MemoryRecord rec = _rec;
		UnityEngine.Object.Destroy(base.gameObject);
		if (choice == "cancel")
		{
			return;
		}
		DeviceSounds.Click();
		StoryState.AddMemory(rec.id);
		try
		{
			if (choice == "watch")
			{
				IntroCinematic.PlayMemory(rec, null);
			}
			else
			{
				StoryRadio.Play(rec);
			}
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	private void OnDestroy()
	{
		if (_open == this)
		{
			_open = null;
			CityPlayerController.UIWantsKeyboard = false;
			CityPlayerController.UIWantsCursor = false;
		}
	}
}
