using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using Shop;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Voices;

namespace Districts;

public class NpcDialog : MonoBehaviour
{
	private const float W = 1040f;

	private const float H = 360f;

	private RectTransform _panel;

	private RectTransform _optionsRoot;

	private CanvasGroup _group;

	private Text _line;

	private readonly List<(Button button, DialogOption option)> _options = new List<(Button, DialogOption)>();

	private string _full = "";

	private float _shown;

	private float _fade;

	private float _closeAt = -1f;

	private int _openedFrame;

	private bool _closing;

	private VoiceLine _voice;

	public static NpcDialog Current { get; private set; }

	public static int LastClosedFrame { get; private set; } = -1;

	public StaffNpc Npc { get; private set; }

	public static bool Busy
	{
		get
		{
			if (!(Current != null) && !(ShopDialog.Current != null) && !OverlayWindow.IsOpen)
			{
				return DeviceScreen.IsOpen;
			}
			return true;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Current = null;
		LastClosedFrame = -1;
	}

	public static NpcDialog Open(StaffNpc npc)
	{
		if (npc == null)
		{
			return null;
		}
		if (Current != null)
		{
			Current.Close();
		}
		NpcDialog npcDialog = new GameObject("NPC Dialog", typeof(RectTransform))
		{
			layer = 5
		}.AddComponent<NpcDialog>();
		npcDialog.Npc = npc;
		npcDialog._openedFrame = Time.frameCount;
		Current = npcDialog;
		npcDialog.Build();
		npcDialog.Capture(on: true);
		(string, string) tuple = npc.GreetingLine();
		npcDialog.Say(tuple.Item1, tuple.Item2);
		npcDialog.SetOptions(npc.Options(npcDialog));
		return npcDialog;
	}

	public void Close()
	{
		if (!_closing)
		{
			_closing = true;
			LastClosedFrame = Time.frameCount;
			Capture(on: false);
			if (Current == this)
			{
				Current = null;
			}
			UnityEngine.Object.Destroy(base.gameObject);
		}
	}

	private void OnDestroy()
	{
		if (Current == this)
		{
			Current = null;
		}
		if (!_closing)
		{
			Capture(on: false);
		}
		WeaponViewmodel.Lowered = false;
	}

	public void Say(string line, string spoken = null)
	{
		_full = line ?? "";
		_shown = 0f;
		if (_line != null)
		{
			_line.text = "";
		}
		_voice?.Stop();
		_voice = ((Npc != null) ? Voice.Say(Npc.Voice, _full, Npc.Mouth, spoken) : null);
	}

	public void SayAndClose(string line, float after = 1.6f, string spoken = null)
	{
		Say(line, spoken);
		foreach (var option in _options)
		{
			option.button.interactable = false;
		}
		_closeAt = Time.unscaledTime + after;
	}

	public void SetOptions(List<DialogOption> options)
	{
		foreach (var option in _options)
		{
			Button item = option.button;
			if (item != null)
			{
				UnityEngine.Object.Destroy(item.gameObject);
			}
		}
		_options.Clear();
		if (options == null)
		{
			return;
		}
		Color accent = Npc.Accent.WithAlpha(1f);
		int num = Mathf.Min(options.Count, 6);
		int num2 = (num + 1) / 2;
		float num3 = 482f;
		float num4 = 44f;
		for (int i = 0; i < num; i++)
		{
			DialogOption opt = options[i];
			int num5 = i % 2;
			int num6 = i / 2;
			ButtonLook look = ((opt.disabledReason == null) ? ButtonLook.Outline(accent, new Color(0.02f, 0.03f, 0.05f)) : ButtonLook.Outline(new Color(0.4f, 0.42f, 0.46f), new Color(0.02f, 0.03f, 0.05f)));
			Button button = DeviceUI.Button(_optionsRoot, i + 1 + "    " + opt.text, look, delegate
			{
				Pick(opt);
			}, DeviceFonts.BodyBold, 20, "Reply " + (i + 1));
			((RectTransform)button.transform).Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2((float)num5 * (num3 + 16f), (float)(num2 - 1 - num6) * (num4 + 10f)), new Vector2(num3, num4));
			Text componentInChildren = button.GetComponentInChildren<Text>();
			if (componentInChildren != null)
			{
				componentInChildren.alignment = TextAnchor.MiddleLeft;
			}
			_options.Add((button, opt));
		}
	}

	private void Pick(DialogOption opt)
	{
		if (_closeAt > 0f)
		{
			return;
		}
		if (opt.disabledReason != null)
		{
			DeviceSounds.Deny();
			Say(opt.disabledReason);
			return;
		}
		try
		{
			opt.act?.Invoke();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	private void Update()
	{
		if (_closing)
		{
			return;
		}
		PlayerInventory local = PlayerInventory.Local;
		PlayerHealth playerHealth = ((local != null) ? local.GetComponent<PlayerHealth>() : null);
		if (Npc == null || local == null || (playerHealth != null && !playerHealth.IsAlive) || DeviceScreen.IsOpen || OverlayWindow.IsOpen)
		{
			if (OverlayWindow.IsOpen)
			{
				_ = Npc != null;
				Close();
			}
			else
			{
				Close();
			}
			return;
		}
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		_fade = Mathf.MoveTowards(_fade, 1f, unscaledDeltaTime * 7f);
		_group.alpha = _fade;
		_panel.anchoredPosition = new Vector2(0f, Mathf.Lerp(90f, 110f, 1f - (1f - _fade) * (1f - _fade)));
		if (_shown < (float)_full.Length)
		{
			int num = (int)_shown;
			_shown = Mathf.Min(_full.Length, _shown + unscaledDeltaTime * 52f);
			if ((int)_shown != num)
			{
				_line.text = _full.Substring(0, (int)_shown);
			}
		}
		if (_closeAt > 0f && Time.unscaledTime >= _closeAt)
		{
			Close();
			return;
		}
		if (Cursor.lockState == CursorLockMode.Locked)
		{
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
		}
		Keyboard current = Keyboard.current;
		if (current == null || Time.frameCount == _openedFrame || _closeAt > 0f)
		{
			return;
		}
		if (current.escapeKey.wasPressedThisFrame || Keybinds.Down(GameAction.Interact, allowMouse: false))
		{
			Close();
			return;
		}
		if (current.spaceKey.wasPressedThisFrame && _shown < (float)_full.Length)
		{
			_shown = _full.Length;
			_line.text = _full;
		}
		for (int i = 0; i < _options.Count; i++)
		{
			Key key = (Key)(41 + i);
			if (current[key].wasPressedThisFrame || current[(Key)(85 + i)].wasPressedThisFrame)
			{
				Pick(_options[i].option);
				break;
			}
		}
	}

	private void Capture(bool on)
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
			WeaponViewmodel.Lowered = true;
			return;
		}
		WeaponViewmodel.Lowered = false;
		if (!OverlayWindow.IsOpen && !DeviceScreen.IsOpen)
		{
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
	}

	private void Build()
	{
		if (EventSystem.current == null && UnityEngine.Object.FindAnyObjectByType<EventSystem>() == null)
		{
			new GameObject("EventSystem", typeof(EventSystem)).AddComponent<InputSystemUIInputModule>();
		}
		Canvas canvas = base.gameObject.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 58;
		CanvasScaler canvasScaler = base.gameObject.AddComponent<CanvasScaler>();
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
		canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
		canvasScaler.matchWidthOrHeight = 0.5f;
		base.gameObject.AddComponent<GraphicRaycaster>();
		RectTransform parent = (RectTransform)base.transform;
		Color color = Npc.Accent.WithAlpha(1f);
		Image image = HUDTheme.Img("Shade", parent, DeviceUI.GradientV, new Color(0f, 0f, 0f, 0.75f), raycast: true);
		image.rectTransform.anchorMin = Vector2.zero;
		image.rectTransform.anchorMax = new Vector2(1f, 0.5f);
		RectTransform rectTransform = image.rectTransform;
		Vector2 offsetMin = (image.rectTransform.offsetMax = Vector2.zero);
		rectTransform.offsetMin = offsetMin;
		image.rectTransform.localScale = new Vector3(1f, -1f, 1f);
		_panel = HUDTheme.Img("Dialog", parent, HUDTheme.Panel, HUDTheme.PanelBg.WithAlpha(0.94f), raycast: true).rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(1040f, 360f));
		_group = _panel.gameObject.AddComponent<CanvasGroup>();
		_group.alpha = 0f;
		HUDTheme.Img("Frame", _panel, HUDTheme.Frame, color.WithAlpha(0.45f)).rectTransform.Fill();
		HUDTheme.Img("Top Accent", _panel, null, color).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -1f), new Vector2(180f, 3f));
		RectTransform parent2 = HUDTheme.Img("Badge", _panel, DeviceUI.Circle, color.WithAlpha(0.9f)).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -22f), new Vector2(56f, 56f));
		string text = (string.IsNullOrEmpty(Npc.PersonName) ? "?" : Npc.PersonName);
		DeviceUI.Text(parent2, text.Substring(0, 1).ToUpperInvariant(), DeviceFonts.Heavy, 28, new Color(0.02f, 0.03f, 0.05f), TextAnchor.MiddleCenter).rectTransform.FillParent();
		Text text2 = DeviceUI.Text(_panel, text.ToUpperInvariant(), DeviceFonts.Display, 26, Color.white, TextAnchor.UpperLeft, wrap: false, "Name");
		text2.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(98f, -22f), new Vector2(600f, 32f));
		DeviceUI.AddGlow(text2, color, 0.4f);
		DeviceUI.Text(_panel, DeviceUI.Track(Npc.Title.ToUpperInvariant()) + "   //   " + Npc.Place, DeviceFonts.BodyBold, 18, color, TextAnchor.UpperLeft, wrap: false, "Role").rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(98f, -56f), new Vector2(880f, 24f));
		_line = DeviceUI.Text(_panel, "", DeviceFonts.Body, 24, HUDTheme.TextMain, TextAnchor.UpperLeft, wrap: true, "Line");
		_line.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -94f), new Vector2(980f, 90f));
		_line.lineSpacing = 1.05f;
		_optionsRoot = DeviceUI.Rect(_panel, "Options").Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 20f), new Vector2(980f, 160f));
	}
}
