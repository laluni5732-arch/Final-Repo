using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Voices;

namespace Shop;

public class ShopDialog : MonoBehaviour
{
	private const float W = 1000f;

	private const float H = 318f;

	private RectTransform _panel;

	private CanvasGroup _group;

	private Text _line;

	private readonly List<Button> _options = new List<Button>();

	private string _full = "";

	private float _shown;

	private float _fade;

	private float _closeAt = -1f;

	private int _openedFrame;

	private bool _closing;

	private static (Shopkeeper keeper, ShopCatalog catalog, int bought)? _watch;

	private VoiceLine _voice;

	public static ShopDialog Current { get; private set; }

	public static int LastClosedFrame { get; private set; } = -1;

	public Shopkeeper Keeper { get; private set; }

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Current = null;
		LastClosedFrame = -1;
		_watch = null;
	}

	public static ShopDialog Open(Shopkeeper keeper)
	{
		if (keeper == null || keeper.Profile == null)
		{
			return null;
		}
		if (Current != null)
		{
			Current.Close();
		}
		ShopDialog shopDialog = new GameObject("Shop Dialog", typeof(RectTransform))
		{
			layer = 5
		}.AddComponent<ShopDialog>();
		shopDialog.Keeper = keeper;
		shopDialog._openedFrame = Time.frameCount;
		Current = shopDialog;
		shopDialog.Build();
		shopDialog.Capture(on: true);
		shopDialog.Say(keeper.NextGreeting());
		return shopDialog;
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

	private void Browse()
	{
		Shopkeeper keeper = Keeper;
		ShopCatalog catalog = keeper.Profile.catalog;
		Close();
		if (!(ShopWindow.Open(catalog, PlayerInventory.Local) == null))
		{
			_watch = (keeper, catalog, 0);
			ShopService.Purchased -= OnPurchased;
			ShopService.Purchased += OnPurchased;
			ShopWindow.Closed -= OnShopClosed;
			ShopWindow.Closed += OnShopClosed;
		}
	}

	private static void OnPurchased(ShopCatalog catalog, ShopCatalog.Entry entry, int quantity, long total)
	{
		if (_watch.HasValue && _watch.Value.catalog == catalog)
		{
			_watch = (_watch.Value.keeper, catalog, _watch.Value.bought + quantity);
		}
	}

	private static void OnShopClosed(ShopCatalog catalog)
	{
		ShopService.Purchased -= OnPurchased;
		ShopWindow.Closed -= OnShopClosed;
		if (_watch.HasValue)
		{
			(Shopkeeper keeper, ShopCatalog catalog, int bought) value = _watch.Value;
			Shopkeeper item = value.keeper;
			ShopCatalog item2 = value.catalog;
			int item3 = value.bought;
			_watch = null;
			if (!(item == null) && !(item2 != catalog))
			{
				string text = ((item3 > 0) ? item.Pick(item.Profile.thanks) : ShopDirectory.NoSaleLine(Time.frameCount));
				HUDMessages.Show(item.Profile.keeperName + ": " + text, item.Profile.accent);
				Voice.Say(item.Voice, text, item.Mouth);
			}
		}
	}

	private void WhatsGood()
	{
		var (line, spoken) = Keeper.Profile.RandomPitch();
		Say(line, spoken);
	}

	private void AskWork()
	{
		Say(Keeper.Pick(Keeper.Profile.work));
	}

	private void Leave()
	{
		Say(Keeper.Pick(Keeper.Profile.farewells));
		foreach (Button option in _options)
		{
			option.interactable = false;
		}
		_closeAt = Time.unscaledTime + 1.3f;
	}

	private void Say(string line, string spoken = null)
	{
		_full = line ?? "";
		_shown = 0f;
		_line.text = "";
		_voice?.Stop();
		_voice = ((Keeper != null) ? Voice.Say(Keeper.Voice, _full, Keeper.Mouth, spoken) : null);
	}

	private void Update()
	{
		if (_closing)
		{
			return;
		}
		PlayerInventory local = PlayerInventory.Local;
		PlayerHealth playerHealth = ((local != null) ? local.GetComponent<PlayerHealth>() : null);
		if (Keeper == null || local == null || (playerHealth != null && !playerHealth.IsAlive) || DeviceScreen.IsOpen || ShopWindow.IsOpen)
		{
			Close();
			return;
		}
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		_fade = Mathf.MoveTowards(_fade, 1f, unscaledDeltaTime * 7f);
		_group.alpha = _fade;
		_panel.anchoredPosition = new Vector2(0f, Mathf.Lerp(110f, 130f, 1f - (1f - _fade) * (1f - _fade)));
		if (_shown < (float)_full.Length)
		{
			int num = (int)_shown;
			_shown = Mathf.Min(_full.Length, _shown + unscaledDeltaTime * 48f);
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
				_options[i].onClick.Invoke();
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
		if (!ShopWindow.IsOpen && !DeviceScreen.IsOpen)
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
		ShopDirectory.Profile profile = Keeper.Profile;
		Color color = profile.accent.WithAlpha(1f);
		Image image = HUDTheme.Img("Shade", parent, DeviceUI.GradientV, new Color(0f, 0f, 0f, 0.75f), raycast: true);
		image.rectTransform.anchorMin = Vector2.zero;
		image.rectTransform.anchorMax = new Vector2(1f, 0.5f);
		RectTransform rectTransform = image.rectTransform;
		Vector2 offsetMin = (image.rectTransform.offsetMax = Vector2.zero);
		rectTransform.offsetMin = offsetMin;
		image.rectTransform.localScale = new Vector3(1f, -1f, 1f);
		_panel = HUDTheme.Img("Dialog", parent, HUDTheme.Panel, HUDTheme.PanelBg.WithAlpha(0.94f), raycast: true).rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(1000f, 318f));
		_group = _panel.gameObject.AddComponent<CanvasGroup>();
		_group.alpha = 0f;
		HUDTheme.Img("Frame", _panel, HUDTheme.Frame, color.WithAlpha(0.45f)).rectTransform.Fill();
		HUDTheme.Img("Top Accent", _panel, null, color).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -1f), new Vector2(180f, 3f));
		DeviceUI.Text(HUDTheme.Img("Badge", _panel, DeviceUI.Circle, color.WithAlpha(0.9f)).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -22f), new Vector2(56f, 56f)), profile.keeperName.Substring(0, 1).ToUpperInvariant(), DeviceFonts.Heavy, 28, new Color(0.02f, 0.03f, 0.05f), TextAnchor.MiddleCenter).rectTransform.FillParent();
		Text text = DeviceUI.Text(_panel, profile.keeperName.ToUpperInvariant(), DeviceFonts.Display, 26, Color.white, TextAnchor.UpperLeft, wrap: false, "Name");
		text.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(98f, -22f), new Vector2(600f, 32f));
		DeviceUI.AddGlow(text, color, 0.4f);
		DeviceUI.Text(_panel, DeviceUI.Track(profile.keeperTitle.ToUpperInvariant()) + "   //   " + profile.shopName, DeviceFonts.BodyBold, 18, color, TextAnchor.UpperLeft, wrap: false, "Role").rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(98f, -56f), new Vector2(820f, 24f));
		_line = DeviceUI.Text(_panel, "", DeviceFonts.Body, 25, HUDTheme.TextMain, TextAnchor.UpperLeft, wrap: true, "Line");
		_line.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -96f), new Vector2(940f, 70f));
		_line.lineSpacing = 1.05f;
		(string, Action)[] array = new(string, Action)[4]
		{
			("Show me what you've got.", Browse),
			("What's good today?", WhatsGood),
			("Any work around here?", AskWork),
			("See you around.", Leave)
		};
		float num = 462f;
		float num2 = 46f;
		for (int i = 0; i < array.Length; i++)
		{
			int num3 = i % 2;
			int num4 = i / 2;
			(string, Action) tuple = array[i];
			string item = tuple.Item1;
			Action act = tuple.Item2;
			Button button = DeviceUI.Button(_panel, i + 1 + "    " + item, ButtonLook.Outline(color, new Color(0.02f, 0.03f, 0.05f)), delegate
			{
				act();
			}, DeviceFonts.BodyBold, 21, "Reply " + (i + 1));
			((RectTransform)button.transform).Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f + (float)num3 * (num + 16f), 22f + (float)(1 - num4) * (num2 + 12f)), new Vector2(num, num2));
			Text componentInChildren = button.GetComponentInChildren<Text>();
			if (componentInChildren != null)
			{
				componentInChildren.alignment = TextAnchor.MiddleLeft;
			}
			_options.Add(button);
		}
	}
}
