using System.Collections.Generic;
using CyberpunkCity;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace GameHUD;

[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerHealth), typeof(PlayerInventory), typeof(HeldItemController))]
public class PlayerHUD : MonoBehaviour
{
	[Header("Layout (pixels at 1920x1080)")]
	public float margin = 28f;

	public float slotSize = 60f;

	public float slotGap = 6f;

	[Tooltip("Space between the top of the hotbar and the health bar.")]
	public float healthBarGap = 16f;

	[Header("Misc")]
	public int canvasSortingOrder = 50;

	private PlayerHealth _health;

	private PlayerInventory _inv;

	private HeldItemController _held;

	private CityPlayerController _pc;

	private Canvas _canvas;

	private RectTransform _screen;

	private InventoryUIContext _ctx;

	private InventoryUI _inventoryUI;

	private HotbarUI _hotbar;

	private CanvasGroup _hotbarGroup;

	private HealthBarUI _healthUI;

	private CompassHUD _compass;

	private InfoHUD _info;

	private QuestTrackerHUD _quests;

	private float _driveBlend;

	private readonly List<(Text text, float born)> _toasts = new List<(Text, float)>();

	private RectTransform _toastRoot;

	private Image[] _hitLines;

	private float _hitT;

	private Color _hitColor;

	public static PlayerHUD Active { get; private set; }

	public bool InventoryOpen { get; private set; }

	private void Awake()
	{
		_health = GetComponent<PlayerHealth>();
		_inv = GetComponent<PlayerInventory>();
		_held = GetComponent<HeldItemController>();
		_pc = GetComponent<CityPlayerController>();
	}

	private void Start()
	{
		BuildUI();
		HUDMessages.Posted += OnToast;
		_held.HitConfirmed += OnHit;
		_health.Died += OnDied;
	}

	private void OnEnable()
	{
		Active = this;
		if (_canvas != null)
		{
			_canvas.gameObject.SetActive(value: true);
		}
	}

	private void OnDisable()
	{
		if (InventoryOpen)
		{
			SetInventoryOpen(open: false, relockCursor: false);
		}
		CityPlayerController.UIWantsCursor = false;
		if (_canvas != null)
		{
			_canvas.gameObject.SetActive(value: false);
		}
		if (Active == this)
		{
			Active = null;
		}
	}

	private void OnDestroy()
	{
		HUDMessages.Posted -= OnToast;
		if (_held != null)
		{
			_held.HitConfirmed -= OnHit;
		}
		if (_health != null)
		{
			_health.Died -= OnDied;
		}
		if (_canvas != null)
		{
			Object.Destroy(_canvas.gameObject);
		}
	}

	private void BuildUI()
	{
		EnsureEventSystem();
		GameObject gameObject = new GameObject("Game HUD", typeof(RectTransform))
		{
			layer = 5
		};
		_canvas = gameObject.AddComponent<Canvas>();
		_canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		_canvas.sortingOrder = canvasSortingOrder;
		CanvasScaler canvasScaler = gameObject.AddComponent<CanvasScaler>();
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
		canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
		canvasScaler.matchWidthOrHeight = 0.5f;
		UIAccess.MarkHud(canvasScaler);
		gameObject.AddComponent<GraphicRaycaster>();
		_screen = (RectTransform)gameObject.transform;
		_ctx = new InventoryUIContext(_inv, _screen);
		RectTransform parent = HUDTheme.Rect("Bottom Left", _screen).Place(Vector2.zero, Vector2.zero, new Vector2(margin, margin), new Vector2(10f, 10f));
		HotbarUI hotbarUI = HotbarUI.Build(parent, _ctx, _inv, _held, slotSize, slotGap);
		HealthBarUI healthBarUI = HealthBarUI.Build(parent, _screen, _health, new Vector2(0f, slotSize + healthBarGap), hotbarUI.Width);
		_hotbar = hotbarUI;
		_hotbarGroup = hotbarUI.gameObject.AddComponent<CanvasGroup>();
		_healthUI = healthBarUI;
		_inventoryUI = InventoryUI.Build(_screen, _ctx, _inv, slotSize, slotGap);
		VehicleHUD.Build(_screen);
		AimHUD aimHUD = AimHUD.Build(_screen, _held, _health);
		BuildToasts();
		BuildHitMarker();
		_compass = CompassHUD.Build(_screen, _pc);
		_info = InfoHUD.Build(_screen);
		_quests = QuestTrackerHUD.Build(_screen);
		DamageIndicatorHUD.Build(_screen, _health, _pc);
		_inventoryUI.Dim.SetAsFirstSibling();
		aimHUD.ScopeRoot.SetAsFirstSibling();
		healthBarUI.Vignette.SetAsFirstSibling();
		healthBarUI.DeathScreen.SetAsLastSibling();
	}

	private static void EnsureEventSystem()
	{
		if (!(EventSystem.current != null) && !(Object.FindAnyObjectByType<EventSystem>() != null))
		{
			new GameObject("EventSystem", typeof(EventSystem)).AddComponent<InputSystemUIInputModule>();
		}
	}

	private void BuildToasts()
	{
		_toastRoot = HUDTheme.Rect("Toasts", _screen).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(700f, 200f));
	}

	private void BuildHitMarker()
	{
		RectTransform parent = HUDTheme.Rect("Hit Marker", _screen).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
		_hitLines = new Image[4];
		for (int i = 0; i < 4; i++)
		{
			float z = 45f + (float)i * 90f;
			Image image = HUDTheme.Img("Line", parent, null, Color.clear);
			Vector3 vector = Quaternion.Euler(0f, 0f, z) * Vector3.right;
			image.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), vector * 13f, new Vector2(10f, 2.5f));
			image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, z);
			_hitLines[i] = image;
		}
	}

	private void Update()
	{
		Keyboard keyboard = (CityPlayerController.UIWantsKeyboard ? null : Keyboard.current);
		Mouse mouse = (CityPlayerController.UIWantsKeyboard ? null : Mouse.current);
		if (keyboard != null)
		{
			if (Keybinds.Down(GameAction.Inventory) && _health.IsAlive)
			{
				SetInventoryOpen(!InventoryOpen);
			}
			else if (InventoryOpen && keyboard.escapeKey.wasPressedThisFrame)
			{
				SetInventoryOpen(open: false, relockCursor: false);
			}
		}
		if (!InventoryOpen && _health.IsAlive)
		{
			if (keyboard != null)
			{
				for (int i = 0; i < _inv.Hotbar.Size; i++)
				{
					Key key = ((i == 9) ? Key.Digit0 : ((Key)(41 + i)));
					if (keyboard[key].wasPressedThisFrame)
					{
						_inv.Select(i);
					}
				}
			}
			if (mouse != null)
			{
				float y = mouse.scroll.ReadValue().y;
				if (y > 0.01f)
				{
					_inv.SelectPrevious();
				}
				else if (y < -0.01f)
				{
					_inv.SelectNext();
				}
			}
			CityPlayerController active = CityPlayerController.Active;
			if (!CityPlayerController.UIWantsKeyboard && (active == null || !active.IsDriving))
			{
				if (Keybinds.PadPressed(PadButton.LB))
				{
					_inv.SelectPrevious();
				}
				else if (Keybinds.PadPressed(PadButton.RB))
				{
					_inv.SelectNext();
				}
			}
		}
		if (InventoryOpen && Cursor.lockState == CursorLockMode.Locked)
		{
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
		}
		UpdateOverlays(Time.unscaledDeltaTime);
	}

	public void SetInventoryOpen(bool open, bool relockCursor = true)
	{
		if (!(_inventoryUI == null))
		{
			InventoryOpen = open;
			_inventoryUI.SetOpen(open);
			CityPlayerController.UIWantsCursor = open;
			if (open)
			{
				Cursor.lockState = CursorLockMode.None;
				Cursor.visible = true;
			}
			else if (relockCursor)
			{
				Cursor.lockState = CursorLockMode.Locked;
				Cursor.visible = false;
			}
		}
	}

	private void OnDied()
	{
		if (InventoryOpen)
		{
			SetInventoryOpen(open: false);
		}
	}

	private void OnToast(string message, Color color)
	{
		if (!(_toastRoot == null))
		{
			Text text = HUDTheme.Label("Toast", _toastRoot, message, 18, color, TextAnchor.UpperCenter, FontStyle.Bold);
			text.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(700f, 26f));
			HUDTheme.AddShadow(text, 2f);
			_toasts.Insert(0, (text, Time.unscaledTime));
			while (_toasts.Count > 4)
			{
				Object.Destroy(_toasts[_toasts.Count - 1].text.gameObject);
				_toasts.RemoveAt(_toasts.Count - 1);
			}
		}
	}

	private void OnHit(bool killed)
	{
		_hitT = 1f;
		_hitColor = (killed ? HUDTheme.Hot : Color.white);
		HUDAudio.Play(HUDAudio.UIClick, killed ? 0.9f : 0.5f, killed ? 0.6f : 1.6f);
	}

	private void UpdateOverlays(float dt)
	{
		float unscaledTime = Time.unscaledTime;
		if (_pc == null)
		{
			_pc = GetComponent<CityPlayerController>();
		}
		bool flag = _pc != null && _pc.IsDriving;
		_driveBlend = Mathf.MoveTowards(_driveBlend, flag ? 1f : 0f, dt * 5f);
		if (_hotbarGroup != null)
		{
			_hotbarGroup.alpha = 1f - _driveBlend;
			_hotbarGroup.blocksRaycasts = _driveBlend < 0.5f;
		}
		if (_healthUI != null)
		{
			_healthUI.BasePosition = new Vector2(0f, Mathf.Lerp(slotSize + healthBarGap, 0f, Mathf.SmoothStep(0f, 1f, _driveBlend)));
		}
		float b = ((InventoryOpen && _inventoryUI != null) ? (_inventoryUI.Panel.anchoredPosition.y - _inventoryUI.Panel.sizeDelta.y * 0.5f - 14f) : (-70f));
		_toastRoot.anchoredPosition = new Vector2(0f, Mathf.Lerp(_toastRoot.anchoredPosition.y, b, dt * 12f));
		for (int num = _toasts.Count - 1; num >= 0; num--)
		{
			(Text text, float born) tuple = _toasts[num];
			Text item = tuple.text;
			float item2 = tuple.born;
			float num2 = unscaledTime - item2;
			if (num2 > 2.6f)
			{
				Object.Destroy(item.gameObject);
				_toasts.RemoveAt(num);
			}
			else
			{
				Vector2 b2 = new Vector2(0f, (float)(-num) * 26f);
				RectTransform rectTransform = item.rectTransform;
				rectTransform.anchoredPosition = Vector2.Lerp(rectTransform.anchoredPosition, b2, dt * 14f);
				Color color = item.color;
				color.a = Mathf.Clamp01((2.6f - num2) / 0.5f) * Mathf.Clamp01(num2 / 0.08f);
				item.color = color;
			}
		}
		bool flag2 = OverlayWindow.IsOpen || CityPlayerController.UIWantsKeyboard || InventoryOpen || !_health.IsAlive;
		if (_compass != null)
		{
			_compass.Alpha = Mathf.MoveTowards(_compass.Alpha, flag2 ? 0f : 1f, dt * 5f);
		}
		if (_info != null)
		{
			_info.Alpha = Mathf.MoveTowards(_info.Alpha, flag2 ? 0f : 1f, dt * 5f);
		}
		if (_quests != null)
		{
			_quests.Alpha = Mathf.MoveTowards(_quests.Alpha, flag2 ? 0f : 1f, dt * 5f);
		}
		if (_hitLines != null)
		{
			_hitT = Mathf.MoveTowards(_hitT, 0f, dt * 5f);
			Color color2 = _hitColor.WithAlpha(_hitT);
			Image[] hitLines = _hitLines;
			for (int i = 0; i < hitLines.Length; i++)
			{
				hitLines[i].color = color2;
			}
		}
	}
}
