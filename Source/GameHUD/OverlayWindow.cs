using System;
using CyberpunkCity;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace GameHUD;

public abstract class OverlayWindow : MonoBehaviour
{
	private float _prevTimeScale = 1f;

	private bool _paused;

	private PlayerHealth _health;

	public static OverlayWindow Current { get; private set; }

	public static bool IsOpen => Current != null;

	public static int LastClosedFrame { get; private set; } = -1;

	protected virtual bool PauseWorld => false;

	protected virtual GameAction? ToggleKey => null;

	protected virtual bool InteractCloses => false;

	protected virtual int SortingOrder => 62;

	protected RectTransform Screen { get; private set; }

	protected CanvasGroup Group { get; private set; }

	protected int OpenedFrame { get; private set; }

	protected bool Closing { get; private set; }

	protected float Fade { get; private set; }

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Current = null;
		LastClosedFrame = -1;
	}

	public static T Open<T>() where T : OverlayWindow
	{
		if (Current != null)
		{
			Current.Close();
		}
		T val = new GameObject(typeof(T).Name, typeof(RectTransform))
		{
			layer = 5
		}.AddComponent<T>();
		val.Init();
		return val;
	}

	public static void CloseCurrent()
	{
		if (Current != null)
		{
			Current.Close();
		}
	}

	public static bool CanOpenFromKey()
	{
		if (CityPlayerController.Active == null || CityPlayerController.UIWantsKeyboard || Keybinds.CaptureBusy)
		{
			return false;
		}
		if (Time.frameCount - LastClosedFrame <= 1)
		{
			return false;
		}
		if (!(Time.timeScale > 0f))
		{
			return IsOpen;
		}
		return true;
	}

	private void Init()
	{
		Current = this;
		OpenedFrame = Time.frameCount;
		EnsureEventSystem();
		Canvas canvas = base.gameObject.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = SortingOrder;
		CanvasScaler canvasScaler = base.gameObject.AddComponent<CanvasScaler>();
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
		canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
		canvasScaler.matchWidthOrHeight = 0.5f;
		base.gameObject.AddComponent<GraphicRaycaster>();
		Screen = (RectTransform)base.transform;
		Group = base.gameObject.AddComponent<CanvasGroup>();
		Group.alpha = 0f;
		PlayerHUD active = PlayerHUD.Active;
		if (active != null && active.InventoryOpen)
		{
			active.SetInventoryOpen(open: false, relockCursor: false);
		}
		CityPlayerController.UIWantsCursor = true;
		CityPlayerController.UIWantsKeyboard = true;
		Cursor.lockState = CursorLockMode.None;
		Cursor.visible = true;
		if (PauseWorld && CityNet.Role == CityNet.NetRole.Offline)
		{
			_prevTimeScale = ((Time.timeScale > 0f) ? Time.timeScale : 1f);
			Time.timeScale = 0f;
			_paused = true;
		}
		_health = ((CityPlayerController.Active != null) ? CityPlayerController.Active.GetComponent<PlayerHealth>() : null);
		if (_health != null)
		{
			_health.Died += Close;
		}
		Build(Screen);
	}

	protected abstract void Build(RectTransform screen);

	protected virtual void OnClosing()
	{
	}

	public void Close()
	{
		if (!Closing)
		{
			Closing = true;
			try
			{
				OnClosing();
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
			Release();
			LastClosedFrame = Time.frameCount;
			UnityEngine.Object.Destroy(base.gameObject);
		}
	}

	protected virtual void OnDestroy()
	{
		if (!Closing)
		{
			Closing = true;
			try
			{
				OnClosing();
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
			Release();
		}
	}

	private void Release()
	{
		if (_health != null)
		{
			_health.Died -= Close;
		}
		if (_paused)
		{
			if (Time.timeScale == 0f)
			{
				Time.timeScale = _prevTimeScale;
			}
			_paused = false;
		}
		if (Current == this)
		{
			Current = null;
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

	protected virtual void Update()
	{
		if (Closing)
		{
			return;
		}
		if (Time.frameCount != OpenedFrame && ClosePressed())
		{
			Close();
			return;
		}
		if (Cursor.lockState == CursorLockMode.Locked)
		{
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
		}
		CityPlayerController.UIWantsCursor = true;
		CityPlayerController.UIWantsKeyboard = true;
		Fade = Mathf.MoveTowards(Fade, 1f, Time.unscaledDeltaTime * 8f);
		Group.alpha = Fade;
	}

	private bool ClosePressed()
	{
		Keyboard current = Keyboard.current;
		if (current == null || Keybinds.CaptureBusy)
		{
			return false;
		}
		if (current.escapeKey.wasPressedThisFrame)
		{
			return true;
		}
		if (ToggleKey.HasValue && Keybinds.Down(ToggleKey.Value, allowMouse: false))
		{
			return true;
		}
		if (InteractCloses && Keybinds.Down(GameAction.Interact, allowMouse: false))
		{
			return true;
		}
		return false;
	}

	private static void EnsureEventSystem()
	{
		if (!(EventSystem.current != null) && !(UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null))
		{
			new GameObject("EventSystem", typeof(EventSystem)).AddComponent<InputSystemUIInputModule>();
		}
	}
}
