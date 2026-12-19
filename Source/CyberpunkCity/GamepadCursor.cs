using System;
using System.Reflection;
using GameHUD;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace CyberpunkCity;

[DefaultExecutionOrder(-1000)]
public sealed class GamepadCursor : MonoBehaviour
{
	private static GamepadCursor _instance;

	private Mouse _pointer;

	private Keyboard _padKeys;

	private InputSystemUIInputModule _module;

	private InputActionReference _modMove;

	private InputActionReference _modSubmit;

	private InputActionReference _modCancel;

	private bool _modStripped;

	private bool _driving;

	private bool _left;

	private bool _right;

	private bool _escStart;

	private bool _escB;

	private bool _escSent;

	private Vector2 _pos;

	private float _scrollAcc;

	private int _freeFrames;

	private Canvas _canvas;

	private RectTransform _ring;

	private Image _ringImg;

	private CityPlayerController _hookedPc;

	private PlayerHealth _health;

	private HeldItemController _held;

	private static float _tick = -1f;

	private static Sprite _ringSprite;

	public static bool Active
	{
		get
		{
			if (_instance != null)
			{
				return _instance._driving;
			}
			return false;
		}
	}

	public static Vector2 Position
	{
		get
		{
			if (!(_instance != null))
			{
				return Vector2.zero;
			}
			return _instance._pos;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Boot()
	{
		if (!(_instance != null))
		{
			GameObject obj = new GameObject("[Gamepad]");
			UnityEngine.Object.DontDestroyOnLoad(obj);
			_instance = obj.AddComponent<GamepadCursor>();
		}
	}

	private void OnDestroy()
	{
		Unhook();
		Keybinds.TickRumble(now: true);
		StripUi(strip: false);
		if (_pointer != null && _pointer.added)
		{
			try
			{
				InputSystem.RemoveDevice(_pointer);
			}
			catch
			{
			}
		}
		if (_padKeys != null && _padKeys.added)
		{
			try
			{
				InputSystem.RemoveDevice(_padKeys);
			}
			catch
			{
			}
		}
		if (_instance == this)
		{
			_instance = null;
		}
	}

	private void OnApplicationFocus(bool focus)
	{
		if (!focus)
		{
			Keybinds.TickRumble(now: true);
		}
	}

	private void Update()
	{
		Keybinds.TickPad();
		Keybinds.TickRumble(Time.timeScale <= 0f);
		HookPlayer();
		Gamepad current = Gamepad.current;
		if (current == null)
		{
			if (_driving)
			{
				StopDriving();
			}
			if (_escSent)
			{
				SendEsc(down: false);
			}
			ShowRing(on: false);
			return;
		}
		bool flag = Keybinds.PadCursorMode && Application.isFocused;
		if (Keybinds.PadDown(PadButton.Start))
		{
			_escStart = true;
		}
		if (!Keybinds.PadHeld(PadButton.Start))
		{
			_escStart = false;
		}
		if (Keybinds.PadDown(PadButton.B) && flag)
		{
			_escB = true;
		}
		if (!Keybinds.PadHeld(PadButton.B))
		{
			_escB = false;
		}
		bool flag2 = _escStart || _escB;
		if (flag2 != _escSent)
		{
			SendEsc(flag2);
		}
		if (flag)
		{
			Drive(current);
		}
		else if (_driving)
		{
			StopDriving();
		}
		ShowRing(_driving);
		RecaptureInGame();
	}

	private void Drive(Gamepad g)
	{
		Mouse mouse = RealMouse();
		Mouse mouse2 = EnsurePointer(mouse);
		if (mouse2 == null)
		{
			return;
		}
		if (!_driving)
		{
			_driving = true;
			_pos = mouse?.position.ReadValue() ?? new Vector2((float)Screen.width * 0.5f, (float)Screen.height * 0.5f);
			_scrollAcc = 0f;
		}
		StripUi(strip: true);
		float num = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
		float num2 = Mathf.Max(0.5f, (float)Screen.height / 1080f);
		Vector2 padLeftStickRaw = Keybinds.PadLeftStickRaw;
		float magnitude = padLeftStickRaw.magnitude;
		Vector2 vector = Vector2.zero;
		if (magnitude > 0.14f)
		{
			float f = Mathf.Clamp01((magnitude - 0.14f) / 0.82f);
			float num3 = (90f + 1650f * Mathf.Pow(f, 2.2f)) * num2 * Mathf.Clamp(Keybinds.PadCursorSpeed, 0.25f, 3f);
			if (OverUi())
			{
				num3 *= 0.55f;
			}
			vector = padLeftStickRaw / magnitude * num3 * num;
		}
		Vector2 pos = _pos;
		_pos += vector;
		_pos.x = Mathf.Clamp(_pos.x, 0f, Mathf.Max(1f, (float)Screen.width - 1f));
		_pos.y = Mathf.Clamp(_pos.y, 0f, Mathf.Max(1f, (float)Screen.height - 1f));
		vector = _pos - pos;
		bool captureBusy = Keybinds.CaptureBusy;
		_left = !captureBusy && Keybinds.PadHeld(PadButton.A);
		_right = !captureBusy && Keybinds.PadHeld(PadButton.X);
		float y = 0f;
		float y2 = Keybinds.PadRightStickRaw.y;
		if (Mathf.Abs(y2) > 0.25f)
		{
			float num4 = Mathf.Clamp01((Mathf.Abs(y2) - 0.25f) / 0.7f);
			_scrollAcc += Mathf.Lerp(3f, 16f, num4 * num4) * num;
			if (_scrollAcc >= 1f)
			{
				_scrollAcc -= 1f;
				y = Mathf.Sign(y2) * ScrollTick();
			}
		}
		else
		{
			_scrollAcc = 0.999f;
		}
		MouseState state = new MouseState
		{
			position = _pos,
			delta = vector,
			scroll = new Vector2(0f, y)
		}.WithButton(MouseButton.Left, _left).WithButton(MouseButton.Right, _right);
		InputSystem.QueueStateEvent(mouse2, state);
		mouse2.MakeCurrent();
		if (mouse != null && vector.sqrMagnitude > 0.0001f)
		{
			try
			{
				mouse.WarpCursorPosition(_pos);
			}
			catch
			{
			}
			Keybinds.MarkInjected();
		}
	}

	private void StopDriving()
	{
		_driving = false;
		Mouse pointer = _pointer;
		if (pointer != null && pointer.added && (_left || _right))
		{
			InputSystem.QueueStateEvent(pointer, new MouseState
			{
				position = _pos
			});
		}
		_left = (_right = false);
		StripUi(strip: false);
		RealMouse()?.MakeCurrent();
	}

	private Mouse RealMouse()
	{
		foreach (InputDevice device in InputSystem.devices)
		{
			if (device is Mouse { added: not false } mouse && !Keybinds.IsPointerMouse(mouse))
			{
				return mouse;
			}
		}
		return null;
	}

	private Mouse EnsurePointer(Mouse real)
	{
		if (_pointer != null && _pointer.added)
		{
			return _pointer;
		}
		_pointer = null;
		foreach (InputDevice device in InputSystem.devices)
		{
			if (device is Mouse mouse && Keybinds.IsPointerMouse(mouse))
			{
				_pointer = mouse;
				break;
			}
		}
		if (_pointer == null)
		{
			try
			{
				_pointer = InputSystem.AddDevice<Mouse>("GamepadPointer");
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
				return null;
			}
			real?.MakeCurrent();
		}
		return _pointer;
	}

	private bool OverUi()
	{
		EventSystem current = EventSystem.current;
		if (current != null)
		{
			return current.IsPointerOverGameObject();
		}
		return false;
	}

	private void StripUi(bool strip)
	{
		EventSystem current = EventSystem.current;
		InputSystemUIInputModule inputSystemUIInputModule = null;
		if (current != null)
		{
			inputSystemUIInputModule = current.currentInputModule as InputSystemUIInputModule;
			if (inputSystemUIInputModule == null)
			{
				inputSystemUIInputModule = current.GetComponent<InputSystemUIInputModule>();
			}
		}
		if (inputSystemUIInputModule != _module)
		{
			if (_module != null && _modStripped)
			{
				RestoreUi(_module);
			}
			_module = inputSystemUIInputModule;
			_modStripped = false;
		}
		if (!(_module == null))
		{
			if (strip && !_modStripped)
			{
				_modMove = _module.move;
				_modSubmit = _module.submit;
				_modCancel = _module.cancel;
				_module.move = null;
				_module.submit = null;
				_module.cancel = null;
				_modStripped = true;
			}
			else if (!strip && _modStripped)
			{
				RestoreUi(_module);
			}
		}
	}

	private void RestoreUi(InputSystemUIInputModule mod)
	{
		if (mod != null)
		{
			mod.move = _modMove;
			mod.submit = _modSubmit;
			mod.cancel = _modCancel;
		}
		_modStripped = false;
	}

	private static float ScrollTick()
	{
		if (_tick > 0f)
		{
			return _tick;
		}
		float num = 0f;
		try
		{
			Type typeFromHandle = typeof(InputSystem);
			PropertyInfo property = typeFromHandle.GetProperty("scrollWheelDeltaPerTick", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			if (property != null)
			{
				num = Convert.ToSingle(property.GetValue(null));
			}
			else
			{
				FieldInfo field = typeFromHandle.GetField("scrollWheelDeltaPerTick", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				if (field != null)
				{
					num = Convert.ToSingle(field.GetValue(null));
				}
			}
		}
		catch
		{
		}
		_tick = ((num > 0f) ? num : 1f);
		return _tick;
	}

	private void SendEsc(bool down)
	{
		_escSent = down;
		Keyboard keyboard = Keyboard.current;
		if (keyboard == null)
		{
			if (!down)
			{
				return;
			}
			try
			{
				_padKeys = InputSystem.AddDevice<Keyboard>("GamepadKeys");
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
				return;
			}
			keyboard = _padKeys;
		}
		KeyboardState state = default(KeyboardState);
		foreach (KeyControl allKey in keyboard.allKeys)
		{
			if (allKey != null && allKey.keyCode != Key.Escape && allKey.isPressed)
			{
				state.Set(allKey.keyCode, state: true);
			}
		}
		if (down)
		{
			state.Set(Key.Escape, state: true);
		}
		InputSystem.QueueStateEvent(keyboard, state);
		Keybinds.MarkInjected();
	}

	private void RecaptureInGame()
	{
		bool flag = Keybinds.UsingGamepad && CityPlayerController.Active != null && Cursor.lockState != CursorLockMode.Locked && !CityPlayerController.UIWantsCursor && !CityPlayerController.UIWantsKeyboard && Time.timeScale > 0f && Application.isFocused && !Keybinds.CaptureBusy;
		_freeFrames = (flag ? (_freeFrames + 1) : 0);
		if (_freeFrames >= 3)
		{
			_freeFrames = 0;
			if (_driving)
			{
				StopDriving();
			}
			Cursor.lockState = CursorLockMode.Locked;
			Cursor.visible = false;
		}
	}

	private void ShowRing(bool on)
	{
		if (!on)
		{
			if (_canvas != null && _canvas.enabled)
			{
				_canvas.enabled = false;
			}
			return;
		}
		if (_canvas == null)
		{
			BuildRing();
		}
		if (!_canvas.enabled)
		{
			_canvas.enabled = true;
		}
		float num = 34f * Mathf.Max(0.6f, (float)Screen.height / 1080f);
		_ring.sizeDelta = new Vector2(num, num);
		_ring.anchoredPosition = _pos;
		_ring.localScale = Vector3.one * ((_left || _right) ? 0.8f : 1f);
		_ringImg.color = HUDTheme.Accent;
	}

	private void BuildRing()
	{
		GameObject gameObject = new GameObject("Gamepad Pointer", typeof(RectTransform));
		gameObject.transform.SetParent(base.transform, worldPositionStays: false);
		_canvas = gameObject.AddComponent<Canvas>();
		_canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		_canvas.sortingOrder = 32767;
		_canvas.pixelPerfect = false;
		GameObject gameObject2 = new GameObject("Ring", typeof(RectTransform));
		_ring = (RectTransform)gameObject2.transform;
		_ring.SetParent(gameObject.transform, worldPositionStays: false);
		RectTransform ring = _ring;
		Vector2 anchorMin = (_ring.anchorMax = Vector2.zero);
		ring.anchorMin = anchorMin;
		_ring.pivot = new Vector2(0.5f, 0.5f);
		_ringImg = gameObject2.AddComponent<Image>();
		_ringImg.sprite = RingSprite();
		_ringImg.raycastTarget = false;
	}

	private static Sprite RingSprite()
	{
		if (_ringSprite != null)
		{
			return _ringSprite;
		}
		Texture2D texture2D = new Texture2D(64, 64, TextureFormat.RGBA32, mipChain: false)
		{
			wrapMode = TextureWrapMode.Clamp,
			filterMode = FilterMode.Bilinear,
			name = "Gamepad Pointer"
		};
		Color32[] array = new Color32[4096];
		float num = 31.5f;
		for (int i = 0; i < 64; i++)
		{
			for (int j = 0; j < 64; j++)
			{
				float num2 = Mathf.Sqrt(((float)j - num) * ((float)j - num) + ((float)i - num) * ((float)i - num));
				float a = Mathf.Clamp01(1f - Mathf.Abs(num2 - 24f) / 3.2f);
				float a2 = Mathf.Clamp01(1f - Mathf.Abs(num2 - 24f) / 6.5f);
				float b = Mathf.Clamp01(5f - num2);
				float b2 = Mathf.Clamp01(7.5f - num2);
				float num3 = Mathf.Max(a, b);
				float num4 = Mathf.Max(num3, Mathf.Max(a2, b2) * 0.75f);
				float num5 = ((num4 > 0f) ? (num3 / num4) : 0f);
				array[i * 64 + j] = new Color32((byte)(num5 * 255f), (byte)(num5 * 255f), (byte)(num5 * 255f), (byte)(num4 * 255f));
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
		_ringSprite = Sprite.Create(texture2D, new Rect(0f, 0f, 64f, 64f), new Vector2(0.5f, 0.5f), 100f);
		return _ringSprite;
	}

	private void HookPlayer()
	{
		CityPlayerController active = CityPlayerController.Active;
		if (active == _hookedPc)
		{
			return;
		}
		Unhook();
		_hookedPc = active;
		if (!(active == null))
		{
			_health = active.GetComponentInChildren<PlayerHealth>();
			_held = active.GetComponentInChildren<HeldItemController>();
			if (_health != null)
			{
				_health.Damaged += OnDamaged;
			}
			if (_held != null)
			{
				_held.Fired += OnFired;
			}
		}
	}

	private void Unhook()
	{
		if (_health != null)
		{
			_health.Damaged -= OnDamaged;
		}
		if (_held != null)
		{
			_held.Fired -= OnFired;
		}
		_health = null;
		_held = null;
		_hookedPc = null;
	}

	private static void OnDamaged(float amount)
	{
		float num = Mathf.Clamp01(amount / 40f);
		Keybinds.Rumble(0.25f + 0.55f * num, 0.15f + 0.5f * num, 0.12f + 0.2f * num);
	}

	private static void OnFired()
	{
		Keybinds.Rumble(0.12f, 0.32f, 0.07f);
	}
}
