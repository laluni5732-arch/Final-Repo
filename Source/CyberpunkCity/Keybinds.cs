using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.DualShock;

namespace CyberpunkCity;

public static class Keybinds
{
	public sealed class Info
	{
		public GameAction action;

		public string label;

		public string description;

		public string group;

		public BindContext context;

		public int primary;

		public int secondary;
	}

	public static float PadLookSensitivity = 1f;

	public static bool PadInvertY;

	public static bool PadVibration = true;

	public static float PadCursorSpeed = 1f;

	public static bool PadAimAssist = true;

	private const int PadCount = 27;

	private static readonly bool[] _padCur = new bool[27];

	private static readonly bool[] _padPrev = new bool[27];

	private static PadButton[] _padPrimary;

	private static PadButton[] _padSecondary;

	private static int _padFrame = -1;

	private static int _ctxFrame = -1;

	private static int _injectFrame = -100;

	private static BindContext _ctx = BindContext.OnFoot;

	private static Vector2 _rawLeft;

	private static Vector2 _rawRight;

	private static Vector2 _padMove;

	private static Vector2 _padLook;

	private static float _lt;

	private static float _rt;

	private static bool _sprintLatch;

	private static bool _viewWasHeld;

	private static bool _viewChord;

	private static bool _dpadBlocked;

	private static float _viewDownAt;

	private static float _rumbleUntil = -1f;

	private static bool _rumbling;

	public const string GamepadCursorMouseName = "GamepadPointer";

	public const int None = 0;

	public const int MouseLeft = 1000;

	public const int MouseRight = 1001;

	public const int MouseMiddle = 1002;

	public const int MouseForward = 1003;

	public const int MouseBack = 1004;

	private const string Foot = "ON FOOT";

	private const string Car = "IN A CAR";

	private const string Menus = "MAP & MENUS";

	private static readonly Info[] Table = new Info[31]
	{
		I(GameAction.MoveForward, "Move Forward", "Walk forward.", "ON FOOT", BindContext.OnFoot, K("W")),
		I(GameAction.MoveBack, "Move Back", "Walk backward.", "ON FOOT", BindContext.OnFoot, K("S")),
		I(GameAction.MoveLeft, "Move Left", "Step to the left.", "ON FOOT", BindContext.OnFoot, K("A")),
		I(GameAction.MoveRight, "Move Right", "Step to the right.", "ON FOOT", BindContext.OnFoot, K("D")),
		I(GameAction.Sprint, "Sprint / Hold Breath", "Hold to run. Behind a scope it holds your breath to steady the aim.", "ON FOOT", BindContext.OnFoot, K("LeftShift")),
		I(GameAction.Jump, "Jump", "Jump.", "ON FOOT", BindContext.OnFoot, K("Space")),
		I(GameAction.Interact, "Interact", "Use what the crosshair points at: doors, elevator buttons, pickups, the laptop, shops, cars (get in / ride along).", "ON FOOT", BindContext.OnFoot, K("E"), 1000),
		I(GameAction.Fire, "Fire / Use Item", "Fire the weapon in your hands, swing a blade or use a consumable.", "ON FOOT", BindContext.OnFoot | BindContext.Riding, 1000),
		I(GameAction.Aim, "Aim Down Sights", "Raise the sights or scope (hold or toggle: Options ▸ Gameplay ▸ Aim Mode).", "ON FOOT", BindContext.OnFoot | BindContext.Riding, 1001),
		I(GameAction.Reload, "Reload", "Reload the weapon in your hands.", "ON FOOT", BindContext.OnFoot | BindContext.Riding, K("R")),
		I(GameAction.DropItem, "Drop Item", "Drop one of the held item (hold Ctrl to drop the whole stack).", "ON FOOT", BindContext.OnFoot, K("Q")),
		I(GameAction.Inventory, "Inventory", "Open or close the inventory and backpack.", "ON FOOT", BindContext.Everywhere, K("Tab"), K("I")),
		I(GameAction.Flashlight, "Flashlight", "Switch the flashlight on or off.", "ON FOOT", BindContext.OnFoot, K("F")),
		I(GameAction.Ability, "Character Ability", "Use your selected active ability.", "ON FOOT", BindContext.OnFoot, K("G")),
		I(GameAction.SwitchAbility, "Switch Ability", "Change which of your unlocked active abilities the ability key uses.", "ON FOOT", BindContext.OnFoot, K("X")),
		I(GameAction.MapZoomIn, "Minimap Zoom In", "Hold to zoom the minimap in.", "ON FOOT", BindContext.Everywhere, K("Equals"), K("NumpadPlus")),
		I(GameAction.MapZoomOut, "Minimap Zoom Out", "Hold to zoom the minimap out.", "ON FOOT", BindContext.Everywhere, K("Minus"), K("NumpadMinus")),
		I(GameAction.Accelerate, "Accelerate", "Throttle.", "IN A CAR", BindContext.Driving, K("W"), K("UpArrow")),
		I(GameAction.BrakeReverse, "Brake / Reverse", "Brake; hold at a standstill to reverse.", "IN A CAR", BindContext.Driving, K("S"), K("DownArrow")),
		I(GameAction.SteerLeft, "Steer Left", "Turn the wheel left.", "IN A CAR", BindContext.Driving, K("A"), K("LeftArrow")),
		I(GameAction.SteerRight, "Steer Right", "Turn the wheel right.", "IN A CAR", BindContext.Driving, K("D"), K("RightArrow")),
		I(GameAction.Handbrake, "Handbrake", "Pull the handbrake.", "IN A CAR", BindContext.Driving, K("Space")),
		I(GameAction.Horn, "Horn", "Sound the horn.", "IN A CAR", BindContext.Driving, K("H")),
		I(GameAction.Headlights, "Headlights", "Switch the headlights on or off.", "IN A CAR", BindContext.Driving, K("F")),
		I(GameAction.CarCamera, "Change Camera", "Chase camera, far chase camera or the seat view.", "IN A CAR", BindContext.Driving | BindContext.Riding, K("V")),
		I(GameAction.FlipCar, "Flip Car", "Put the car back on its wheels after a rollover.", "IN A CAR", BindContext.Driving, K("R")),
		I(GameAction.ExitVehicle, "Get Out", "Leave the car.", "IN A CAR", BindContext.Driving | BindContext.Riding, K("E")),
		I(GameAction.TakeWheel, "Take the Wheel", "Passenger: slide over to the driver's seat when it's free.", "IN A CAR", BindContext.Riding, K("C")),
		I(GameAction.WorldMap, "City Map", "Open the full map of the city: shops, car dealerships, garages, your cars, waypoints.", "MAP & MENUS", BindContext.Everywhere, K("M")),
		I(GameAction.SkillsMenu, "Skills & Level", "Open your level, skill points, skill upgrades, abilities and feats.", "MAP & MENUS", BindContext.Everywhere, K("K")),
		I(GameAction.Armband, "Armband (Apps)", "Raise your wrist: the armband projects a hologram with all your apps (HSC bounties, bank, police, notes...). Press again or Esc to put it away.", "MAP & MENUS", BindContext.Everywhere, K("B"))
	};

	private static readonly int Count = Enum.GetValues(typeof(GameAction)).Length;

	private static int[] _primary;

	private static int[] _secondary;

	private static Info[] _byAction;

	public static bool Capturing;

	public static int CaptureFrame = -10;

	public static bool UsingGamepad { get; private set; }

	public static bool GamepadConnected => Gamepad.current != null;

	public static BindContext PadContext
	{
		get
		{
			int frameCount = Time.frameCount;
			if (_ctxFrame != frameCount)
			{
				_ctxFrame = frameCount;
				CityPlayerController active = CityPlayerController.Active;
				_ctx = ((active == null) ? BindContext.OnFoot : (active.IsDriving ? BindContext.Driving : ((!active.InVehicle) ? BindContext.OnFoot : BindContext.Riding)));
			}
			return _ctx;
		}
	}

	public static bool PadCursorMode
	{
		get
		{
			if (!UsingGamepad || Gamepad.current == null)
			{
				return false;
			}
			if (Cursor.lockState == CursorLockMode.Locked)
			{
				return CityPlayerController.UIWantsCursor;
			}
			return true;
		}
	}

	public static Vector2 PadMove
	{
		get
		{
			TickPad();
			if (!PadCursorMode)
			{
				return _padMove;
			}
			return Vector2.zero;
		}
	}

	public static Vector2 PadLook
	{
		get
		{
			TickPad();
			if (!PadCursorMode)
			{
				return _padLook;
			}
			return Vector2.zero;
		}
	}

	public static Vector2 PadLeftStickRaw
	{
		get
		{
			TickPad();
			return _rawLeft;
		}
	}

	public static Vector2 PadRightStickRaw
	{
		get
		{
			TickPad();
			return _rawRight;
		}
	}

	public static int Version { get; private set; }

	public static IReadOnlyList<Info> Actions => Table;

	public static bool CaptureBusy
	{
		get
		{
			if (!Capturing)
			{
				return Time.frameCount - CaptureFrame <= 1;
			}
			return true;
		}
	}

	public static event Action DeviceChanged;

	public static event Action Changed;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetPadStatics()
	{
		_padFrame = -1;
		_ctxFrame = -1;
		_injectFrame = -100;
		Array.Clear(_padCur, 0, 27);
		Array.Clear(_padPrev, 0, 27);
		_rawLeft = (_rawRight = (_padMove = (_padLook = Vector2.zero)));
		_lt = (_rt = 0f);
		_sprintLatch = (_viewWasHeld = (_viewChord = (_dpadBlocked = false)));
		UsingGamepad = false;
		Keybinds.DeviceChanged = null;
		_rumbleUntil = -1f;
		_rumbling = false;
	}

	private static void EnsurePad()
	{
		if (_padPrimary == null)
		{
			_padPrimary = new PadButton[Count];
			_padSecondary = new PadButton[Count];
			P(GameAction.MoveForward, PadButton.LUp);
			P(GameAction.MoveBack, PadButton.LDown);
			P(GameAction.MoveLeft, PadButton.LLeft);
			P(GameAction.MoveRight, PadButton.LRight);
			P(GameAction.Sprint, PadButton.SprintLatch);
			P(GameAction.Jump, PadButton.A);
			P(GameAction.Interact, PadButton.X);
			P(GameAction.Fire, PadButton.RT);
			P(GameAction.Aim, PadButton.LT);
			P(GameAction.Reload, PadButton.B);
			P(GameAction.DropItem, PadButton.DDown);
			P(GameAction.Inventory, PadButton.DRight);
			P(GameAction.Flashlight, PadButton.DUp);
			P(GameAction.Ability, PadButton.Y);
			P(GameAction.SwitchAbility, PadButton.RS);
			P(GameAction.MapZoomIn, PadButton.ViewUp);
			P(GameAction.MapZoomOut, PadButton.ViewDown);
			P(GameAction.Accelerate, PadButton.RT);
			P(GameAction.BrakeReverse, PadButton.LT);
			P(GameAction.SteerLeft, PadButton.LLeft);
			P(GameAction.SteerRight, PadButton.LRight);
			P(GameAction.Handbrake, PadButton.A, PadButton.RB);
			P(GameAction.Horn, PadButton.LS);
			P(GameAction.Headlights, PadButton.DUp);
			P(GameAction.CarCamera, PadButton.RS);
			P(GameAction.FlipCar, PadButton.B);
			P(GameAction.ExitVehicle, PadButton.Y);
			P(GameAction.TakeWheel, PadButton.X);
			P(GameAction.WorldMap, PadButton.ViewTap);
			P(GameAction.SkillsMenu, PadButton.ViewRight);
			P(GameAction.Armband, PadButton.DLeft);
		}
		static void P(GameAction a, PadButton p, PadButton s = PadButton.None)
		{
			_padPrimary[(int)a] = p;
			_padSecondary[(int)a] = s;
		}
	}

	public static PadButton PadBinding(GameAction a, int slot = 0)
	{
		Ensure();
		EnsurePad();
		if (slot != 0)
		{
			return _padSecondary[(int)a];
		}
		return _padPrimary[(int)a];
	}

	private static bool CursorOwns(PadButton b)
	{
		switch (b)
		{
		case PadButton.A:
		case PadButton.B:
		case PadButton.Y:
		case PadButton.LT:
		case PadButton.RT:
		case PadButton.LS:
		case PadButton.RS:
		case PadButton.LUp:
		case PadButton.LDown:
		case PadButton.LLeft:
		case PadButton.LRight:
		case PadButton.SprintLatch:
			return true;
		default:
			return false;
		}
	}

	private static bool PadQuery(GameAction a, int kind)
	{
		if (Gamepad.current == null)
		{
			return false;
		}
		EnsurePad();
		TickPad();
		if ((_byAction[(int)a].context & PadContext) == 0)
		{
			return false;
		}
		if (PadCursorMode && a != GameAction.Interact && (_padPrimary[(int)a] == PadButton.X || _padSecondary[(int)a] == PadButton.X))
		{
			return false;
		}
		if (!PadState(_padPrimary[(int)a], kind))
		{
			return PadState(_padSecondary[(int)a], kind);
		}
		return true;
	}

	private static bool PadState(PadButton b, int kind)
	{
		if (b == PadButton.None)
		{
			return false;
		}
		if (CursorOwns(b) && PadCursorMode)
		{
			return false;
		}
		switch (kind)
		{
		case 0:
			return _padCur[(int)b];
		case 1:
			if (_padCur[(int)b])
			{
				return !_padPrev[(int)b];
			}
			return false;
		default:
			if (!_padCur[(int)b])
			{
				return _padPrev[(int)b];
			}
			return false;
		}
	}

	public static bool PadHeld(PadButton b)
	{
		TickPad();
		if (b != PadButton.None)
		{
			return _padCur[(int)b];
		}
		return false;
	}

	public static bool PadDown(PadButton b)
	{
		TickPad();
		if (b != PadButton.None && _padCur[(int)b])
		{
			return !_padPrev[(int)b];
		}
		return false;
	}

	public static bool PadUp(PadButton b)
	{
		TickPad();
		if (b != PadButton.None && !_padCur[(int)b])
		{
			return _padPrev[(int)b];
		}
		return false;
	}

	public static bool PadPressed(PadButton b)
	{
		TickPad();
		if (!PadCursorMode)
		{
			return PadDown(b);
		}
		return false;
	}

	public static float Axis(GameAction a)
	{
		Ensure();
		float num = 0f;
		if (IsHeld(_primary[(int)a], mouse: true) || IsHeld(_secondary[(int)a], mouse: true))
		{
			num = 1f;
		}
		if (Gamepad.current != null)
		{
			EnsurePad();
			TickPad();
			if ((_byAction[(int)a].context & PadContext) != 0)
			{
				num = Mathf.Max(num, PadAnalog(_padPrimary[(int)a]));
				num = Mathf.Max(num, PadAnalog(_padSecondary[(int)a]));
			}
		}
		return num;
	}

	private static float PadAnalog(PadButton b)
	{
		if (b == PadButton.None || (CursorOwns(b) && PadCursorMode))
		{
			return 0f;
		}
		switch (b)
		{
		case PadButton.LT:
			return Trigger(_lt);
		case PadButton.RT:
			return Trigger(_rt);
		case PadButton.LUp:
			return Mathf.Max(0f, _padMove.y);
		case PadButton.LDown:
			return Mathf.Max(0f, 0f - _padMove.y);
		case PadButton.LLeft:
			return Mathf.Max(0f, 0f - _padMove.x);
		case PadButton.LRight:
			return Mathf.Max(0f, _padMove.x);
		default:
			if (!_padCur[(int)b])
			{
				return 0f;
			}
			return 1f;
		}
	}

	private static float Trigger(float t)
	{
		if (!(t < 0.06f))
		{
			return Mathf.Clamp01((t - 0.06f) / 0.9f);
		}
		return 0f;
	}

	private static Vector2 Deadzone(Vector2 v, float dead)
	{
		float magnitude = v.magnitude;
		if (magnitude <= dead)
		{
			return Vector2.zero;
		}
		float num = Mathf.Clamp01((magnitude - dead) / (0.95f - dead));
		return v / magnitude * num;
	}

	public static void MarkInjected()
	{
		_injectFrame = Time.frameCount;
	}

	public static void TickPad()
	{
		int frameCount = Time.frameCount;
		if (_padFrame == frameCount)
		{
			return;
		}
		_padFrame = frameCount;
		Array.Copy(_padCur, _padPrev, 27);
		Array.Clear(_padCur, 0, 27);
		Gamepad current = Gamepad.current;
		if (current == null)
		{
			_rawLeft = (_rawRight = (_padMove = (_padLook = Vector2.zero)));
			_lt = (_rt = 0f);
			_sprintLatch = (_viewWasHeld = (_viewChord = (_dpadBlocked = false)));
			if (UsingGamepad)
			{
				SetUsingGamepad(on: false);
			}
			return;
		}
		_padCur[1] = On(current.buttonSouth);
		_padCur[2] = On(current.buttonEast);
		_padCur[3] = On(current.buttonWest);
		_padCur[4] = On(current.buttonNorth);
		_padCur[5] = On(current.leftShoulder);
		_padCur[6] = On(current.rightShoulder);
		_padCur[9] = On(current.leftStickButton);
		_padCur[10] = On(current.rightStickButton);
		_padCur[15] = On(current.startButton);
		_lt = current.leftTrigger.ReadValue();
		_rt = current.rightTrigger.ReadValue();
		_padCur[7] = _lt > (_padPrev[7] ? 0.2f : 0.35f);
		_padCur[8] = _rt > (_padPrev[8] ? 0.2f : 0.35f);
		_rawLeft = current.leftStick.ReadValue();
		_rawRight = current.rightStick.ReadValue();
		_padMove = Deadzone(_rawLeft, 0.16f);
		Vector2 vector = Deadzone(_rawRight, 0.13f);
		float magnitude = vector.magnitude;
		_padLook = ((magnitude > 0f) ? (vector / magnitude * Mathf.Pow(magnitude, 1.7f)) : Vector2.zero);
		_padCur[17] = _rawLeft.y > (_padPrev[17] ? 0.35f : 0.5f);
		_padCur[18] = _rawLeft.y < 0f - (_padPrev[18] ? 0.35f : 0.5f);
		_padCur[20] = _rawLeft.x > (_padPrev[20] ? 0.35f : 0.5f);
		_padCur[19] = _rawLeft.x < 0f - (_padPrev[19] ? 0.35f : 0.5f);
		if (_padCur[9] && !_padPrev[9])
		{
			_sprintLatch = true;
		}
		if (_rawLeft.magnitude < 0.25f && !_padCur[9])
		{
			_sprintLatch = false;
		}
		_padCur[21] = _sprintLatch || _padCur[9];
		bool flag = On(current.selectButton);
		bool flag2 = On(current.dpad.up);
		bool flag3 = On(current.dpad.down);
		bool flag4 = On(current.dpad.left);
		bool flag5 = On(current.dpad.right);
		bool flag6 = flag2 || flag3 || flag4 || flag5;
		if (flag && !_viewWasHeld)
		{
			_viewChord = false;
			_viewDownAt = Time.unscaledTime;
		}
		if (flag)
		{
			_padCur[23] = flag2;
			_padCur[24] = flag3;
			_padCur[25] = flag4;
			_padCur[26] = flag5;
			if (flag6)
			{
				_viewChord = true;
			}
			_dpadBlocked = true;
		}
		else if (!flag6)
		{
			_dpadBlocked = false;
		}
		if (!flag && !_dpadBlocked)
		{
			_padCur[11] = flag2;
			_padCur[12] = flag3;
			_padCur[13] = flag4;
			_padCur[14] = flag5;
		}
		_padCur[16] = flag;
		_padCur[22] = !flag && _viewWasHeld && !_viewChord && Time.unscaledTime - _viewDownAt < 0.45f;
		_viewWasHeld = flag;
		TrackDevice(current);
		static bool On(ButtonControl c)
		{
			return c?.isPressed ?? false;
		}
	}

	private static void TrackDevice(Gamepad g)
	{
		bool flag = false;
		for (int i = 1; i <= 16; i++)
		{
			if (_padCur[i] && !_padPrev[i])
			{
				flag = true;
				break;
			}
		}
		if (!flag)
		{
			flag = _rawLeft.sqrMagnitude > 0.16f || _rawRight.sqrMagnitude > 0.16f || _lt > 0.3f || _rt > 0.3f || g.dpad.ReadValue().sqrMagnitude > 0.25f;
		}
		bool flag2 = false;
		int num = Time.frameCount - _injectFrame;
		Keyboard current = Keyboard.current;
		if (num > 2 && current != null && current.anyKey.wasPressedThisFrame)
		{
			flag2 = true;
		}
		foreach (InputDevice device in InputSystem.devices)
		{
			if (flag2)
			{
				break;
			}
			if (device is Mouse mouse && !IsPointerMouse(mouse) && mouse.enabled && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || Mathf.Abs(mouse.scroll.ReadValue().y) > 0.01f || (num > 4 && mouse.delta.ReadValue().sqrMagnitude > 9f)))
			{
				flag2 = true;
			}
		}
		if (flag && !UsingGamepad)
		{
			SetUsingGamepad(on: true);
		}
		else if (flag2 && !flag && UsingGamepad)
		{
			SetUsingGamepad(on: false);
		}
	}

	public static bool IsPointerMouse(InputDevice d)
	{
		if (d != null && d.name != null)
		{
			return d.name.StartsWith("GamepadPointer", StringComparison.Ordinal);
		}
		return false;
	}

	private static void SetUsingGamepad(bool on)
	{
		if (UsingGamepad == on)
		{
			return;
		}
		UsingGamepad = on;
		Version++;
		try
		{
			Keybinds.DeviceChanged?.Invoke();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	private static bool IsPlayStation()
	{
		return Gamepad.current is DualShockGamepad;
	}

	public static string PadButtonName(PadButton b)
	{
		bool flag = IsPlayStation();
		switch (b)
		{
		case PadButton.A:
			if (!flag)
			{
				return "A";
			}
			return "CROSS";
		case PadButton.B:
			if (!flag)
			{
				return "B";
			}
			return "CIRCLE";
		case PadButton.X:
			if (!flag)
			{
				return "X";
			}
			return "SQUARE";
		case PadButton.Y:
			if (!flag)
			{
				return "Y";
			}
			return "TRIANGLE";
		case PadButton.LB:
			if (!flag)
			{
				return "LB";
			}
			return "L1";
		case PadButton.RB:
			if (!flag)
			{
				return "RB";
			}
			return "R1";
		case PadButton.LT:
			if (!flag)
			{
				return "LT";
			}
			return "L2";
		case PadButton.RT:
			if (!flag)
			{
				return "RT";
			}
			return "R2";
		case PadButton.LS:
		case PadButton.SprintLatch:
			return "L3";
		case PadButton.RS:
			return "R3";
		case PadButton.DUp:
			return "D-PAD UP";
		case PadButton.DDown:
			return "D-PAD DOWN";
		case PadButton.DLeft:
			return "D-PAD LEFT";
		case PadButton.DRight:
			return "D-PAD RIGHT";
		case PadButton.Start:
			if (!flag)
			{
				return "MENU";
			}
			return "OPTIONS";
		case PadButton.View:
		case PadButton.ViewTap:
			if (!flag)
			{
				return "VIEW";
			}
			return "SHARE";
		case PadButton.LUp:
		case PadButton.LDown:
		case PadButton.LLeft:
		case PadButton.LRight:
			return "L STICK";
		case PadButton.ViewUp:
			return (flag ? "SHARE" : "VIEW") + " + D-PAD UP";
		case PadButton.ViewDown:
			return (flag ? "SHARE" : "VIEW") + " + D-PAD DOWN";
		case PadButton.ViewLeft:
			return (flag ? "SHARE" : "VIEW") + " + D-PAD LEFT";
		case PadButton.ViewRight:
			return (flag ? "SHARE" : "VIEW") + " + D-PAD RIGHT";
		default:
			return "";
		}
	}

	public static string PadName(GameAction a)
	{
		PadButton padButton = PadBinding(a);
		if (padButton == PadButton.None)
		{
			padButton = PadBinding(a, 1);
		}
		if (padButton != PadButton.None)
		{
			return PadButtonName(padButton);
		}
		return "UNBOUND";
	}

	public static string Prompt(GameAction a)
	{
		return Name(a);
	}

	public static string MovePrompt()
	{
		if (UsingGamepad && GamepadConnected)
		{
			return "L STICK";
		}
		return KeyName(GameAction.MoveForward) + " " + KeyName(GameAction.MoveLeft) + " " + KeyName(GameAction.MoveBack) + " " + KeyName(GameAction.MoveRight);
	}

	public static string LookPrompt()
	{
		if (!UsingGamepad || !GamepadConnected)
		{
			return "MOUSE";
		}
		return "R STICK";
	}

	public static string SteerPrompt()
	{
		if (UsingGamepad && GamepadConnected)
		{
			return "L STICK";
		}
		return KeyName(GameAction.SteerLeft) + " / " + KeyName(GameAction.SteerRight);
	}

	public static string BackPrompt()
	{
		if (!UsingGamepad || !GamepadConnected)
		{
			return "ESC";
		}
		return PadButtonName(PadButton.B);
	}

	public static string PausePrompt()
	{
		if (!UsingGamepad || !GamepadConnected)
		{
			return "ESC";
		}
		return PadButtonName(PadButton.Start);
	}

	public static string HotbarPrompt()
	{
		if (!UsingGamepad || !GamepadConnected)
		{
			return "1 - 0";
		}
		return PadButtonName(PadButton.LB) + " / " + PadButtonName(PadButton.RB);
	}

	public static void Rumble(float low, float high, float seconds)
	{
		if (!PadVibration || !UsingGamepad)
		{
			return;
		}
		Gamepad current = Gamepad.current;
		if (current != null)
		{
			try
			{
				current.SetMotorSpeeds(Mathf.Clamp01(low), Mathf.Clamp01(high));
			}
			catch
			{
				return;
			}
			_rumbling = true;
			_rumbleUntil = Mathf.Max(_rumbleUntil, Time.unscaledTime + Mathf.Max(0.02f, seconds));
		}
	}

	public static void TickRumble(bool now = false)
	{
		if (!_rumbling || (!now && Time.unscaledTime < _rumbleUntil && PadVibration))
		{
			return;
		}
		_rumbling = false;
		_rumbleUntil = -1f;
		Gamepad current = Gamepad.current;
		if (current == null)
		{
			return;
		}
		try
		{
			current.SetMotorSpeeds(0f, 0f);
		}
		catch
		{
		}
	}

	private static int K(string key)
	{
		if (!Enum.TryParse<Key>(key, out var result))
		{
			return 0;
		}
		return (int)result;
	}

	private static Info I(GameAction a, string label, string desc, string group, BindContext ctx, int primary, int secondary = 0)
	{
		return new Info
		{
			action = a,
			label = label,
			description = desc,
			group = group,
			context = ctx,
			primary = primary,
			secondary = secondary
		};
	}

	public static Info InfoOf(GameAction a)
	{
		Ensure();
		return _byAction[(int)a];
	}

	private static void Ensure()
	{
		if (_primary == null)
		{
			_primary = new int[Count];
			_secondary = new int[Count];
			_byAction = new Info[Count];
			Info[] table = Table;
			foreach (Info info in table)
			{
				_byAction[(int)info.action] = info;
			}
			ResetAll(notify: false);
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_primary = null;
		_secondary = null;
		Keybinds.Changed = null;
		CaptureFrame = -10;
		Capturing = false;
	}

	public static int Get(GameAction a, int slot)
	{
		Ensure();
		if (slot != 0)
		{
			return _secondary[(int)a];
		}
		return _primary[(int)a];
	}

	public static void ResetAll(bool notify = true)
	{
		if (_primary == null)
		{
			Ensure();
			if (!notify)
			{
				return;
			}
		}
		Info[] table = Table;
		foreach (Info info in table)
		{
			_primary[(int)info.action] = info.primary;
			_secondary[(int)info.action] = info.secondary;
		}
		if (notify)
		{
			Bump();
		}
	}

	private static void Bump()
	{
		Version++;
		Keybinds.Changed?.Invoke();
	}

	private static bool MayShare(GameAction a, GameAction b)
	{
		if (a != GameAction.Interact || b != GameAction.Fire)
		{
			if (a == GameAction.Fire)
			{
				return b == GameAction.Interact;
			}
			return false;
		}
		return true;
	}

	public static void Set(GameAction a, int slot, int code, List<GameAction> cleared = null)
	{
		Ensure();
		if (code != 0)
		{
			BindContext context = _byAction[(int)a].context;
			Info[] table = Table;
			foreach (Info info in table)
			{
				int action = (int)info.action;
				if ((info.context & context) == 0 || MayShare(a, info.action))
				{
					continue;
				}
				if (action == (int)a)
				{
					if (slot == 0 && _secondary[action] == code)
					{
						_secondary[action] = 0;
					}
					if (slot == 1 && _primary[action] == code)
					{
						_primary[action] = 0;
					}
					continue;
				}
				bool flag = false;
				if (_primary[action] == code)
				{
					_primary[action] = _secondary[action];
					_secondary[action] = 0;
					flag = true;
				}
				if (_secondary[action] == code)
				{
					_secondary[action] = 0;
					flag = true;
				}
				if (flag)
				{
					cleared?.Add(info.action);
				}
			}
		}
		if (slot == 0)
		{
			_primary[(int)a] = code;
		}
		else
		{
			_secondary[(int)a] = code;
		}
		if (_primary[(int)a] == 0 && _secondary[(int)a] != 0)
		{
			_primary[(int)a] = _secondary[(int)a];
			_secondary[(int)a] = 0;
		}
		Bump();
	}

	public static bool IsReserved(int code)
	{
		switch (code)
		{
		case 60:
			return true;
		case 41:
		case 42:
		case 43:
		case 44:
		case 45:
		case 46:
		case 47:
		case 48:
		case 49:
		case 50:
			return true;
		default:
			return false;
		}
	}

	public static List<KeyBindingEntry> Save()
	{
		Ensure();
		List<KeyBindingEntry> list = new List<KeyBindingEntry>(Table.Length);
		Info[] table = Table;
		foreach (Info info in table)
		{
			list.Add(new KeyBindingEntry
			{
				action = info.action.ToString(),
				primary = CodeToId(_primary[(int)info.action]),
				secondary = CodeToId(_secondary[(int)info.action])
			});
		}
		return list;
	}

	public static void Load(List<KeyBindingEntry> saved)
	{
		Ensure();
		int num = Hash();
		ResetAll(notify: false);
		if (saved != null)
		{
			foreach (KeyBindingEntry item in saved)
			{
				if (item != null && Enum.TryParse<GameAction>(item.action, out var result) && (int)result < Count)
				{
					int num2 = IdToCode(item.primary);
					int num3 = IdToCode(item.secondary);
					if (IsReserved(num2))
					{
						num2 = 0;
					}
					if (IsReserved(num3))
					{
						num3 = 0;
					}
					_primary[(int)result] = num2;
					_secondary[(int)result] = num3;
					if (num2 == 0 && num3 == 0 && item.primary == null && item.secondary == null)
					{
						_primary[(int)result] = _byAction[(int)result].primary;
						_secondary[(int)result] = _byAction[(int)result].secondary;
					}
				}
			}
		}
		if (Hash() != num)
		{
			Bump();
		}
	}

	private static int Hash()
	{
		int num = 17;
		for (int i = 0; i < Count; i++)
		{
			num = num * 31 + _primary[i] * 7 + _secondary[i];
		}
		return num;
	}

	private static string CodeToId(int code)
	{
		if (code == 0)
		{
			return "";
		}
		if (code >= 1000)
		{
			return "Mouse" + (code - 1000);
		}
		Key key = (Key)code;
		return key.ToString();
	}

	private static int IdToCode(string id)
	{
		if (string.IsNullOrEmpty(id))
		{
			return 0;
		}
		if (id.StartsWith("Mouse") && int.TryParse(id.Substring(5), out var result) && result >= 0 && result <= 4)
		{
			return 1000 + result;
		}
		if (Enum.TryParse<Key>(id, out var result2) && result2 != Key.None)
		{
			return (int)result2;
		}
		return 0;
	}

	public static ButtonControl Control(int code)
	{
		if (code == 0)
		{
			return null;
		}
		if (code >= 1000)
		{
			Mouse current = Mouse.current;
			if (current == null)
			{
				return null;
			}
			return code switch
			{
				1000 => current.leftButton, 
				1001 => current.rightButton, 
				1002 => current.middleButton, 
				1003 => current.forwardButton, 
				1004 => current.backButton, 
				_ => null, 
			};
		}
		Keyboard current2 = Keyboard.current;
		if (current2 == null || code < 1 || code > 110)
		{
			return null;
		}
		return current2[(Key)code];
	}

	public static bool Held(GameAction a, bool allowMouse = true)
	{
		Ensure();
		if (!IsHeld(_primary[(int)a], allowMouse) && !IsHeld(_secondary[(int)a], allowMouse))
		{
			return PadQuery(a, 0);
		}
		return true;
	}

	public static bool Down(GameAction a, bool allowMouse = true)
	{
		Ensure();
		if (!IsDown(_primary[(int)a], allowMouse) && !IsDown(_secondary[(int)a], allowMouse))
		{
			return PadQuery(a, 1);
		}
		return true;
	}

	public static bool Up(GameAction a, bool allowMouse = true)
	{
		Ensure();
		if (!IsUp(_primary[(int)a], allowMouse) && !IsUp(_secondary[(int)a], allowMouse))
		{
			return PadQuery(a, 2);
		}
		return true;
	}

	public static bool KeyHeld(GameAction a, bool allowMouse = true)
	{
		Ensure();
		if (!IsHeld(_primary[(int)a], allowMouse))
		{
			return IsHeld(_secondary[(int)a], allowMouse);
		}
		return true;
	}

	public static bool IsBound(int code, BindContext context = BindContext.Everywhere)
	{
		Ensure();
		if (code == 0)
		{
			return false;
		}
		Info[] table = Table;
		foreach (Info info in table)
		{
			if ((info.context & context) != 0 && (_primary[(int)info.action] == code || _secondary[(int)info.action] == code))
			{
				return true;
			}
		}
		return false;
	}

	public static bool UsesMouse(GameAction a)
	{
		Ensure();
		if (_primary[(int)a] < 1000)
		{
			return _secondary[(int)a] >= 1000;
		}
		return true;
	}

	private static bool IsHeld(int code, bool mouse)
	{
		if (!mouse && code >= 1000)
		{
			return false;
		}
		return Control(code)?.isPressed ?? false;
	}

	private static bool IsDown(int code, bool mouse)
	{
		if (!mouse && code >= 1000)
		{
			return false;
		}
		return Control(code)?.wasPressedThisFrame ?? false;
	}

	private static bool IsUp(int code, bool mouse)
	{
		if (!mouse && code >= 1000)
		{
			return false;
		}
		return Control(code)?.wasReleasedThisFrame ?? false;
	}

	public static string Name(GameAction a)
	{
		if (UsingGamepad && GamepadConnected)
		{
			return PadName(a);
		}
		return KeyName(a);
	}

	public static string KeyName(GameAction a)
	{
		Ensure();
		int num = ((_primary[(int)a] != 0) ? _primary[(int)a] : _secondary[(int)a]);
		if (num != 0)
		{
			return CodeName(num);
		}
		return "UNBOUND";
	}

	public static string Names(GameAction a)
	{
		Ensure();
		int num = _primary[(int)a];
		int num2 = _secondary[(int)a];
		if (num == 0 && num2 == 0)
		{
			return "UNBOUND";
		}
		if (num2 == 0)
		{
			return CodeName(num);
		}
		if (num == 0)
		{
			return CodeName(num2);
		}
		return CodeName(num) + " / " + CodeName(num2);
	}

	public static string CodeName(int code)
	{
		switch (code)
		{
		case 0:
			return "";
		case 1000:
			return "LMB";
		case 1001:
			return "RMB";
		case 1002:
			return "MMB";
		case 1003:
			return "MOUSE 5";
		case 1004:
			return "MOUSE 4";
		default:
		{
			Key key = (Key)code;
			switch (key)
			{
			case Key.Space:
				return "SPACE";
			case Key.LeftShift:
				return "L SHIFT";
			case Key.RightShift:
				return "R SHIFT";
			case Key.LeftCtrl:
				return "L CTRL";
			case Key.RightCtrl:
				return "R CTRL";
			case Key.LeftAlt:
				return "L ALT";
			case Key.RightAlt:
				return "R ALT";
			case Key.Tab:
				return "TAB";
			case Key.Enter:
				return "ENTER";
			case Key.Backspace:
				return "BACKSPACE";
			case Key.CapsLock:
				return "CAPS LOCK";
			case Key.UpArrow:
				return "UP";
			case Key.DownArrow:
				return "DOWN";
			case Key.LeftArrow:
				return "LEFT";
			case Key.RightArrow:
				return "RIGHT";
			case Key.NumpadPlus:
				return "NUM +";
			case Key.NumpadMinus:
				return "NUM -";
			case Key.NumpadMultiply:
				return "NUM *";
			case Key.NumpadDivide:
				return "NUM /";
			case Key.NumpadEnter:
				return "NUM ENTER";
			case Key.NumpadPeriod:
				return "NUM .";
			case Key.PageUp:
				return "PG UP";
			case Key.PageDown:
				return "PG DN";
			case Key.Insert:
				return "INS";
			case Key.Delete:
				return "DEL";
			case Key.Numpad0:
			case Key.Numpad1:
			case Key.Numpad2:
			case Key.Numpad3:
			case Key.Numpad4:
			case Key.Numpad5:
			case Key.Numpad6:
			case Key.Numpad7:
			case Key.Numpad8:
			case Key.Numpad9:
				return "NUM " + (int)(key - 84);
			default:
			{
				if (key >= Key.Digit1 && key <= Key.Digit9)
				{
					return ((int)(key - 41 + 1)).ToString();
				}
				if (key == Key.Digit0)
				{
					return "0";
				}
				Keyboard current = Keyboard.current;
				if (current != null && code >= 1 && code <= 110)
				{
					string displayName = current[key].displayName;
					if (!string.IsNullOrEmpty(displayName) && displayName.Length <= 2)
					{
						return displayName.ToUpperInvariant();
					}
				}
				switch (key)
				{
				case Key.Minus:
					return "-";
				case Key.Equals:
					return "=";
				case Key.LeftBracket:
					return "[";
				case Key.RightBracket:
					return "]";
				case Key.Semicolon:
					return ";";
				case Key.Quote:
					return "'";
				case Key.Comma:
					return ",";
				case Key.Period:
					return ".";
				case Key.Slash:
					return "/";
				case Key.Backslash:
					return "\\";
				case Key.Backquote:
					return "`";
				default:
				{
					string text = key.ToString();
					StringBuilder stringBuilder = new StringBuilder(text.Length + 4);
					for (int i = 0; i < text.Length; i++)
					{
						if (i > 0 && char.IsUpper(text[i]) && !char.IsUpper(text[i - 1]))
						{
							stringBuilder.Append(' ');
						}
						stringBuilder.Append(char.ToUpperInvariant(text[i]));
					}
					return stringBuilder.ToString();
				}
				}
			}
			}
		}
		}
	}
}
