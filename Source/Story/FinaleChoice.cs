using System;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Story;

public class FinaleChoice : MonoBehaviour
{
	private Action<string> _chosen;

	private string _armed;

	private float _armedAt;

	private float _opened;

	private Text _spareLabel;

	private Text _endLabel;

	private CanvasGroup _group;

	private bool _done;

	private static readonly Color Pink = new Color(1f, 0.5f, 0.78f);

	private static readonly Color Red = new Color(1f, 0.3f, 0.32f);

	public static FinaleChoice Current { get; private set; }

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Current = null;
	}

	public static void Show(Action<string> chosen)
	{
		if (!(Current != null))
		{
			FinaleChoice finaleChoice = new GameObject("Final Choice").AddComponent<FinaleChoice>();
			finaleChoice._chosen = chosen;
			finaleChoice.Build();
			Current = finaleChoice;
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
		RectTransform rectTransform = (RectTransform)base.transform;
		DeviceUI.Img(rectTransform, new Color(0f, 0f, 0f, 0.9f), null, "Black", raycast: true).rectTransform.FillParent();
		Text text = DeviceUI.Text(rectTransform, DeviceUI.Track("THE FINAL CHOICE"), DeviceFonts.Display, 18, Pink, TextAnchor.UpperCenter, wrap: false, "Kicker");
		RectTransform rectTransform2 = text.rectTransform;
		Vector2 anchorMin = (text.rectTransform.anchorMax = new Vector2(0.5f, 1f));
		rectTransform2.anchorMin = anchorMin;
		text.rectTransform.pivot = new Vector2(0.5f, 1f);
		text.rectTransform.anchoredPosition = new Vector2(0f, -150f);
		text.rectTransform.sizeDelta = new Vector2(1400f, 30f);
		Text text2 = DeviceUI.Text(rectTransform, "HSC-MED-0002 is your daughter.", DeviceFonts.Heavy, 54, Color.white, TextAnchor.UpperCenter, wrap: false, "Title");
		RectTransform rectTransform3 = text2.rectTransform;
		anchorMin = (text2.rectTransform.anchorMax = new Vector2(0.5f, 1f));
		rectTransform3.anchorMin = anchorMin;
		text2.rectTransform.pivot = new Vector2(0.5f, 1f);
		text2.rectTransform.anchoredPosition = new Vector2(0f, -190f);
		text2.rectTransform.sizeDelta = new Vector2(1600f, 70f);
		DeviceUI.Shadow(text2, 3f);
		Text text3 = DeviceUI.Text(rectTransform, "HSC ordered you to terminate her. Whatever you choose can't be undone.", DeviceFonts.Body, 24, new Color(0.8f, 0.85f, 0.92f), TextAnchor.UpperCenter, wrap: false, "Sub");
		RectTransform rectTransform4 = text3.rectTransform;
		anchorMin = (text3.rectTransform.anchorMax = new Vector2(0.5f, 1f));
		rectTransform4.anchorMin = anchorMin;
		text3.rectTransform.pivot = new Vector2(0.5f, 1f);
		text3.rectTransform.anchoredPosition = new Vector2(0f, -272f);
		text3.rectTransform.sizeDelta = new Vector2(1600f, 34f);
		_spareLabel = Card(rectTransform, -380f, "SPARE HER", Pink, "She lives.\n\nHSC shuts you down for refusing the order. You go on as her: back to level 1, skills and abilities reset, but in her stronger body (more health, damage and regeneration, and her Arc Burst).\n\nYour gear waits in the apartment's chest and gun locker. You keep his memory chip, to bring him back.", "1", delegate
		{
			Pick("spare");
		});
		_endLabel = Card(rectTransform, 380f, "END IT", Red, "She dies.\n\nYou keep your life, your character, your level and everything you own.\n\nYou keep her memory chip, to bring her back one day.", "2", delegate
		{
			Pick("end");
		});
		CityPlayerController.UIWantsKeyboard = true;
		CityPlayerController.UIWantsCursor = true;
		Cursor.lockState = CursorLockMode.None;
		Cursor.visible = true;
		_opened = Time.unscaledTime;
	}

	private Text Card(RectTransform root, float x, string label, Color accent, string body, string key, Action click)
	{
		RectTransform rectTransform = HUDTheme.Rect(label, root);
		Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0.5f, 0.5f));
		rectTransform.anchorMin = anchorMin;
		rectTransform.anchoredPosition = new Vector2(x, -110f);
		rectTransform.sizeDelta = new Vector2(660f, 520f);
		DeviceUI.Panel(rectTransform, new Color(accent.r * 0.08f, accent.g * 0.06f, accent.b * 0.08f, 0.95f), accent.WithAlpha(0.85f), "Frame").rectTransform.FillParent();
		DeviceUI.Text(rectTransform, body, DeviceFonts.Body, 23, new Color(0.88f, 0.9f, 0.95f), TextAnchor.UpperLeft, wrap: true, "Body").rectTransform.FillParent(40f, 40f, 40f, 140f);
		Button button = DeviceUI.Button(rectTransform, label + "   [" + key + "]", ButtonLook.Outline(accent, new Color(0.03f, 0.02f, 0.03f, 0.95f)), click, DeviceFonts.Display, 26, label);
		RectTransform component = button.GetComponent<RectTransform>();
		component.anchorMin = new Vector2(0f, 0f);
		component.anchorMax = new Vector2(1f, 0f);
		component.pivot = new Vector2(0.5f, 0f);
		component.offsetMin = new Vector2(40f, 36f);
		component.offsetMax = new Vector2(-40f, 116f);
		return button.GetComponentInChildren<Text>();
	}

	private void Pick(string choice)
	{
		if (!_done && !(Time.unscaledTime - _opened < 0.6f))
		{
			if (_armed == choice && Time.unscaledTime - _armedAt < 4f)
			{
				Finish(choice);
				return;
			}
			_armed = choice;
			_armedAt = Time.unscaledTime;
			DeviceSounds.Click();
			_spareLabel.text = ((choice == "spare") ? "CLICK AGAIN TO SPARE HER" : "SPARE HER   [1]");
			_endLabel.text = ((choice == "end") ? "CLICK AGAIN TO END IT" : "END IT   [2]");
		}
	}

	private void Update()
	{
		if (_done)
		{
			return;
		}
		_group.alpha = Mathf.Clamp01((Time.unscaledTime - _opened) * 2f);
		Cursor.lockState = CursorLockMode.None;
		Cursor.visible = true;
		CityPlayerController.UIWantsKeyboard = true;
		CityPlayerController.UIWantsCursor = true;
		if (!string.IsNullOrEmpty(StoryFinale.AutoChoice) && Time.unscaledTime - _opened > 1f)
		{
			Finish(StoryFinale.AutoChoice);
			return;
		}
		if (_armed != null && Time.unscaledTime - _armedAt >= 4f)
		{
			_armed = null;
			_spareLabel.text = "SPARE HER   [1]";
			_endLabel.text = "END IT   [2]";
		}
		Keyboard current = Keyboard.current;
		if (current != null)
		{
			if (current.digit1Key.wasPressedThisFrame || current.numpad1Key.wasPressedThisFrame)
			{
				Pick("spare");
			}
			else if (current.digit2Key.wasPressedThisFrame || current.numpad2Key.wasPressedThisFrame)
			{
				Pick("end");
			}
		}
	}

	private void Finish(string choice)
	{
		if (_done)
		{
			return;
		}
		_done = true;
		Current = null;
		CityPlayerController.UIWantsKeyboard = false;
		CityPlayerController.UIWantsCursor = false;
		Cursor.lockState = CursorLockMode.Locked;
		Cursor.visible = false;
		DeviceSounds.Success();
		Action<string> chosen = _chosen;
		UnityEngine.Object.Destroy(base.gameObject);
		try
		{
			chosen?.Invoke(choice);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	private void OnDestroy()
	{
		if (Current == this)
		{
			Current = null;
		}
	}
}
