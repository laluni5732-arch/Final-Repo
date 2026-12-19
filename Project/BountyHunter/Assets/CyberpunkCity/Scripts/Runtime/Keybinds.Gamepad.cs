using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.DualShock;
#endif

namespace CyberpunkCity
{
    /// <summary>
    /// A controller button as the game reads it. Besides the real buttons there are a few made-up ones: the left
    /// stick pushed past half way (move / steer as keys), the sprint latch (click L3 and keep running until you
    /// stop), a quick tap of View, and View held with a d-pad direction (the less-used menus).
    /// </summary>
    public enum PadButton
    {
        None,
        A, B, X, Y, LB, RB, LT, RT, LS, RS,
        DUp, DDown, DLeft, DRight, Start, View,
        LUp, LDown, LLeft, LRight,
        SprintLatch,
        ViewTap,
        ViewUp, ViewDown, ViewLeft, ViewRight,
    }

    // Gamepad half of the key bindings. Every GameAction also answers to a fixed controller button (the table in
    // EnsurePad), only in the situation it belongs to (on foot / at the wheel / riding along), so one button can do
    // a different job in a car. The device used last decides what the prompts show (Name / Prompt) and is
    // reported by UsingGamepad. While a menu or window has the mouse cursor, GamepadCursor turns the left stick into
    // a pointer (A click, X right click, right stick scroll, B back), and those buttons stop counting as actions.
    public static partial class Keybinds
    {
        // ================================================================== settings (Options ▸ Controls ▸ Gamepad)

        /// <summary>Right stick camera speed (1 = default).</summary>
        public static float PadLookSensitivity = 1f;
        /// <summary>Right stick up looks down.</summary>
        public static bool PadInvertY;
        /// <summary>Controller rumble (shots, hits).</summary>
        public static bool PadVibration = true;
        /// <summary>Speed of the on-screen pointer the left stick moves in menus (1 = default).</summary>
        public static float PadCursorSpeed = 1f;
        /// <summary>The camera slows down a little while the crosshair is over an enemy (controller only).</summary>
        public static bool PadAimAssist = true;

        // ================================================================== state

        /// <summary>The player's last input came from a controller (prompts show its buttons).</summary>
        public static bool UsingGamepad { get; private set; }
        /// <summary>The player switched between controller and keyboard / mouse.</summary>
        public static event Action DeviceChanged;

#if ENABLE_INPUT_SYSTEM
        public static bool GamepadConnected => Gamepad.current != null;
#else
        public static bool GamepadConnected => false;
#endif

        const int PadCount = (int)PadButton.ViewRight + 1;
        static readonly bool[] _padCur = new bool[PadCount], _padPrev = new bool[PadCount];
        static PadButton[] _padPrimary, _padSecondary;
        static int _padFrame = -1, _ctxFrame = -1, _injectFrame = -100;
        static BindContext _ctx = BindContext.OnFoot;
        static Vector2 _rawLeft, _rawRight, _padMove, _padLook;
        static float _lt, _rt;
        static bool _sprintLatch, _viewWasHeld, _viewChord, _dpadBlocked;
        static float _viewDownAt;
        static float _rumbleUntil = -1f;
        static bool _rumbling;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPadStatics()
        {
            _padFrame = -1;
            _ctxFrame = -1;
            _injectFrame = -100;
            Array.Clear(_padCur, 0, PadCount);
            Array.Clear(_padPrev, 0, PadCount);
            _rawLeft = _rawRight = _padMove = _padLook = Vector2.zero;
            _lt = _rt = 0f;
            _sprintLatch = _viewWasHeld = _viewChord = _dpadBlocked = false;
            UsingGamepad = false;
            DeviceChanged = null;
            _rumbleUntil = -1f;
            _rumbling = false;
        }

        /// <summary>The default controller layout (Xbox names; PlayStation pads show their own).</summary>
        static void EnsurePad()
        {
            if (_padPrimary != null) return;
            _padPrimary = new PadButton[Count];
            _padSecondary = new PadButton[Count];
            void P(GameAction a, PadButton p, PadButton s = PadButton.None) { _padPrimary[(int)a] = p; _padSecondary[(int)a] = s; }

            // On foot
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
            // In a car / on the bike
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
            // Map & menus
            P(GameAction.WorldMap, PadButton.ViewTap);
            P(GameAction.SkillsMenu, PadButton.ViewRight);
            P(GameAction.Armband, PadButton.DLeft);
        }

        /// <summary>The controller button an action answers to (primary 0 / secondary 1).</summary>
        public static PadButton PadBinding(GameAction a, int slot = 0)
        {
            Ensure();
            EnsurePad();
            return slot == 0 ? _padPrimary[(int)a] : _padSecondary[(int)a];
        }

        // ================================================================== reading

        /// <summary>
        /// Where the player is (on foot / at the wheel / riding along), read once per frame so getting out of a car
        /// doesn't also fire the on-foot action on the same button that frame.
        /// </summary>
        public static BindContext PadContext
        {
            get
            {
                int f = Time.frameCount;
                if (_ctxFrame != f)
                {
                    _ctxFrame = f;
                    var pc = CityPlayerController.Active;
                    _ctx = pc == null ? BindContext.OnFoot : pc.IsDriving ? BindContext.Driving : pc.InVehicle ? BindContext.Riding : BindContext.OnFoot;
                }
                return _ctx;
            }
        }

        /// <summary>
        /// A menu or window has the mouse cursor and the player is on a controller: the left stick moves the pointer
        /// (A click, X right click, B back, right stick scroll), so A / B / Y, the sticks and triggers don't count as
        /// game actions.
        /// </summary>
        public static bool PadCursorMode
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                if (!UsingGamepad || Gamepad.current == null) return false;
                return Cursor.lockState != CursorLockMode.Locked || CityPlayerController.UIWantsCursor;
#else
                return false;
#endif
            }
        }

        /// <summary>
        /// Buttons the menu pointer uses while <see cref="PadCursorMode"/> is on. X stays free: it's the right click
        /// and still counts as Interact, so the windows that close on Interact close on X too.
        /// </summary>
        static bool CursorOwns(PadButton b)
        {
            switch (b)
            {
                case PadButton.A: case PadButton.B: case PadButton.Y:
                case PadButton.LT: case PadButton.RT: case PadButton.LS: case PadButton.RS:
                case PadButton.LUp: case PadButton.LDown: case PadButton.LLeft: case PadButton.LRight:
                case PadButton.SprintLatch:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>0 held, 1 went down this frame, 2 released this frame.</summary>
        static bool PadQuery(GameAction a, int kind)
        {
#if ENABLE_INPUT_SYSTEM
            if (Gamepad.current == null) return false;
            EnsurePad();
            TickPad();
            if ((_byAction[(int)a].context & PadContext) == 0) return false;
            if (PadCursorMode && a != GameAction.Interact && (_padPrimary[(int)a] == PadButton.X || _padSecondary[(int)a] == PadButton.X)) return false;   // X in a menu: right click / Interact only
            return PadState(_padPrimary[(int)a], kind) || PadState(_padSecondary[(int)a], kind);
#else
            return false;
#endif
        }

        static bool PadState(PadButton b, int kind)
        {
            if (b == PadButton.None) return false;
            if (CursorOwns(b) && PadCursorMode) return false;
            int i = (int)b;
            switch (kind)
            {
                case 0: return _padCur[i];
                case 1: return _padCur[i] && !_padPrev[i];
                default: return !_padCur[i] && _padPrev[i];
            }
        }

        /// <summary>A controller button (made-up ones included) is held (no context / menu filtering).</summary>
        public static bool PadHeld(PadButton b) { TickPad(); return b != PadButton.None && _padCur[(int)b]; }
        /// <summary>A controller button went down this frame (no context / menu filtering).</summary>
        public static bool PadDown(PadButton b) { TickPad(); return b != PadButton.None && _padCur[(int)b] && !_padPrev[(int)b]; }
        /// <summary>A controller button was released this frame (no context / menu filtering).</summary>
        public static bool PadUp(PadButton b) { TickPad(); return b != PadButton.None && !_padCur[(int)b] && _padPrev[(int)b]; }

        /// <summary>A controller button went down this frame and is free for gameplay (not in a menu).</summary>
        public static bool PadPressed(PadButton b) { TickPad(); return !PadCursorMode && PadDown(b); }

        /// <summary>Left stick for walking (dead zone removed, -1..1; zero while a menu has the pointer).</summary>
        public static Vector2 PadMove { get { TickPad(); return PadCursorMode ? Vector2.zero : _padMove; } }

        /// <summary>Right stick for the camera (dead zone and response curve applied; zero while a menu has the pointer).</summary>
        public static Vector2 PadLook { get { TickPad(); return PadCursorMode ? Vector2.zero : _padLook; } }

        /// <summary>The raw sticks (for the menu pointer).</summary>
        public static Vector2 PadLeftStickRaw { get { TickPad(); return _rawLeft; } }
        public static Vector2 PadRightStickRaw { get { TickPad(); return _rawRight; } }

        /// <summary>
        /// How hard an action is pressed, 0..1: 1 for a held key, the trigger / stick amount on a controller
        /// (throttle, brake, steering).
        /// </summary>
        public static float Axis(GameAction a)
        {
            Ensure();
            float v = 0f;
#if ENABLE_INPUT_SYSTEM
            if (IsHeld(_primary[(int)a], true) || IsHeld(_secondary[(int)a], true)) v = 1f;
            if (Gamepad.current != null)
            {
                EnsurePad();
                TickPad();
                if ((_byAction[(int)a].context & PadContext) != 0)
                {
                    v = Mathf.Max(v, PadAnalog(_padPrimary[(int)a]));
                    v = Mathf.Max(v, PadAnalog(_padSecondary[(int)a]));
                }
            }
#endif
            return v;
        }

        static float PadAnalog(PadButton b)
        {
            if (b == PadButton.None || (CursorOwns(b) && PadCursorMode)) return 0f;
            switch (b)
            {
                case PadButton.LT: return Trigger(_lt);
                case PadButton.RT: return Trigger(_rt);
                case PadButton.LUp: return Mathf.Max(0f, _padMove.y);
                case PadButton.LDown: return Mathf.Max(0f, -_padMove.y);
                case PadButton.LLeft: return Mathf.Max(0f, -_padMove.x);
                case PadButton.LRight: return Mathf.Max(0f, _padMove.x);
                default: return _padCur[(int)b] ? 1f : 0f;
            }
        }

        static float Trigger(float t) => t < 0.06f ? 0f : Mathf.Clamp01((t - 0.06f) / 0.9f);

        /// <summary>Radial dead zone, rescaled so just past it is ~0 and full tilt is 1.</summary>
        static Vector2 Deadzone(Vector2 v, float dead)
        {
            float m = v.magnitude;
            if (m <= dead) return Vector2.zero;
            float s = Mathf.Clamp01((m - dead) / (0.95f - dead));
            return v / m * s;
        }

        /// <summary>Remembers that a menu-pointer or Back press was fed into the mouse / keyboard (not the player's own).</summary>
        public static void MarkInjected() => _injectFrame = Time.frameCount;

        /// <summary>Reads the controller once per frame (any caller may trigger it; GamepadCursor does every frame).</summary>
        public static void TickPad()
        {
#if ENABLE_INPUT_SYSTEM
            int f = Time.frameCount;
            if (_padFrame == f) return;
            _padFrame = f;
            Array.Copy(_padCur, _padPrev, PadCount);
            Array.Clear(_padCur, 0, PadCount);

            var g = Gamepad.current;
            if (g == null)
            {
                _rawLeft = _rawRight = _padMove = _padLook = Vector2.zero;
                _lt = _rt = 0f;
                _sprintLatch = _viewWasHeld = _viewChord = _dpadBlocked = false;
                if (UsingGamepad) SetUsingGamepad(false);
                return;
            }

            bool On(ButtonControl c) => c != null && c.isPressed;
            _padCur[(int)PadButton.A] = On(g.buttonSouth);
            _padCur[(int)PadButton.B] = On(g.buttonEast);
            _padCur[(int)PadButton.X] = On(g.buttonWest);
            _padCur[(int)PadButton.Y] = On(g.buttonNorth);
            _padCur[(int)PadButton.LB] = On(g.leftShoulder);
            _padCur[(int)PadButton.RB] = On(g.rightShoulder);
            _padCur[(int)PadButton.LS] = On(g.leftStickButton);
            _padCur[(int)PadButton.RS] = On(g.rightStickButton);
            _padCur[(int)PadButton.Start] = On(g.startButton);
            _lt = g.leftTrigger.ReadValue();
            _rt = g.rightTrigger.ReadValue();
            _padCur[(int)PadButton.LT] = _lt > (_padPrev[(int)PadButton.LT] ? 0.2f : 0.35f);
            _padCur[(int)PadButton.RT] = _rt > (_padPrev[(int)PadButton.RT] ? 0.2f : 0.35f);

            _rawLeft = g.leftStick.ReadValue();
            _rawRight = g.rightStick.ReadValue();
            _padMove = Deadzone(_rawLeft, 0.16f);
            var look = Deadzone(_rawRight, 0.13f);
            float lm = look.magnitude;
            _padLook = lm > 0f ? look / lm * Mathf.Pow(lm, 1.7f) : Vector2.zero;   // fine control near the middle

            // The left stick as keys (move / steer), with a little hysteresis so it doesn't chatter at the edge.
            _padCur[(int)PadButton.LUp] = _rawLeft.y > (_padPrev[(int)PadButton.LUp] ? 0.35f : 0.5f);
            _padCur[(int)PadButton.LDown] = _rawLeft.y < -(_padPrev[(int)PadButton.LDown] ? 0.35f : 0.5f);
            _padCur[(int)PadButton.LRight] = _rawLeft.x > (_padPrev[(int)PadButton.LRight] ? 0.35f : 0.5f);
            _padCur[(int)PadButton.LLeft] = _rawLeft.x < -(_padPrev[(int)PadButton.LLeft] ? 0.35f : 0.5f);

            // Sprint: click L3 and keep running until you let the stick go (holding L3 works too).
            if (_padCur[(int)PadButton.LS] && !_padPrev[(int)PadButton.LS]) _sprintLatch = true;
            if (_rawLeft.magnitude < 0.25f && !_padCur[(int)PadButton.LS]) _sprintLatch = false;
            _padCur[(int)PadButton.SprintLatch] = _sprintLatch || _padCur[(int)PadButton.LS];

            // View: a quick tap opens the map; held with the d-pad it's a shortcut layer (minimap zoom, skills).
            bool view = On(g.selectButton);
            bool du = On(g.dpad.up), dd = On(g.dpad.down), dl = On(g.dpad.left), dr = On(g.dpad.right);
            bool anyD = du || dd || dl || dr;
            if (view && !_viewWasHeld) { _viewChord = false; _viewDownAt = Time.unscaledTime; }
            if (view)
            {
                _padCur[(int)PadButton.ViewUp] = du;
                _padCur[(int)PadButton.ViewDown] = dd;
                _padCur[(int)PadButton.ViewLeft] = dl;
                _padCur[(int)PadButton.ViewRight] = dr;
                if (anyD) _viewChord = true;
                _dpadBlocked = true;
            }
            else if (!anyD) _dpadBlocked = false;   // a d-pad still held from a View chord waits to be let go
            if (!view && !_dpadBlocked)
            {
                _padCur[(int)PadButton.DUp] = du;
                _padCur[(int)PadButton.DDown] = dd;
                _padCur[(int)PadButton.DLeft] = dl;
                _padCur[(int)PadButton.DRight] = dr;
            }
            _padCur[(int)PadButton.View] = view;
            // Only a quick tap: holding View (e.g. to skip the tutorial) and letting go doesn't open the map.
            _padCur[(int)PadButton.ViewTap] = !view && _viewWasHeld && !_viewChord && Time.unscaledTime - _viewDownAt < 0.45f;
            _viewWasHeld = view;

            TrackDevice(g);
#endif
        }

#if ENABLE_INPUT_SYSTEM
        /// <summary>Switches the prompts to whichever device the player touched last.</summary>
        static void TrackDevice(Gamepad g)
        {
            bool pad = false;
            for (int i = (int)PadButton.A; i <= (int)PadButton.View; i++)
                if (_padCur[i] && !_padPrev[i]) { pad = true; break; }
            if (!pad) pad = _rawLeft.sqrMagnitude > 0.16f || _rawRight.sqrMagnitude > 0.16f || _lt > 0.3f || _rt > 0.3f
                            || g.dpad.ReadValue().sqrMagnitude > 0.25f;

            bool kbm = false;
            // Ignore what GamepadCursor itself fed in: Back = Esc on the keyboard, and the real cursor it warps along
            // with the pointer (that can show up as mouse motion for a frame or two).
            int since = Time.frameCount - _injectFrame;
            var kb = Keyboard.current;
            if (since > 2 && kb != null && kb.anyKey.wasPressedThisFrame) kbm = true;
            foreach (var d in InputSystem.devices)
            {
                if (kbm) break;
                if (!(d is Mouse m) || IsPointerMouse(m) || !m.enabled) continue;
                if (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame || Mathf.Abs(m.scroll.ReadValue().y) > 0.01f
                    || (since > 4 && m.delta.ReadValue().sqrMagnitude > 9f)) kbm = true;
            }

            if (pad && !UsingGamepad) SetUsingGamepad(true);
            else if (kbm && !pad && UsingGamepad) SetUsingGamepad(false);
        }
#endif

        /// <summary>The name of the virtual mouse the menu pointer drives (so it never counts as the real mouse).</summary>
        public const string GamepadCursorMouseName = "GamepadPointer";

#if ENABLE_INPUT_SYSTEM
        /// <summary>The virtual mouse <see cref="GamepadCursor"/> drives (not a real one).</summary>
        public static bool IsPointerMouse(InputDevice d) => d != null && d.name != null && d.name.StartsWith(GamepadCursorMouseName, StringComparison.Ordinal);
#endif

        static void SetUsingGamepad(bool on)
        {
            if (UsingGamepad == on) return;
            UsingGamepad = on;
            Version++;   // cached prompts ("[E] Open") re-read their key names
            try { DeviceChanged?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
        }

        // ================================================================== names

        static bool IsPlayStation()
        {
#if ENABLE_INPUT_SYSTEM
            return Gamepad.current is DualShockGamepad;
#else
            return false;
#endif
        }

        /// <summary>A controller button as shown on screen ("A", "RT", "D-PAD UP"; PlayStation pads: "CROSS", "R2"...).</summary>
        public static string PadButtonName(PadButton b)
        {
            bool ps = IsPlayStation();
            switch (b)
            {
                case PadButton.A: return ps ? "CROSS" : "A";
                case PadButton.B: return ps ? "CIRCLE" : "B";
                case PadButton.X: return ps ? "SQUARE" : "X";
                case PadButton.Y: return ps ? "TRIANGLE" : "Y";
                case PadButton.LB: return ps ? "L1" : "LB";
                case PadButton.RB: return ps ? "R1" : "RB";
                case PadButton.LT: return ps ? "L2" : "LT";
                case PadButton.RT: return ps ? "R2" : "RT";
                case PadButton.LS: case PadButton.SprintLatch: return "L3";
                case PadButton.RS: return "R3";
                case PadButton.DUp: return "D-PAD UP";
                case PadButton.DDown: return "D-PAD DOWN";
                case PadButton.DLeft: return "D-PAD LEFT";
                case PadButton.DRight: return "D-PAD RIGHT";
                case PadButton.Start: return ps ? "OPTIONS" : "MENU";
                case PadButton.View: case PadButton.ViewTap: return ps ? "SHARE" : "VIEW";
                case PadButton.LUp: case PadButton.LDown: case PadButton.LLeft: case PadButton.LRight: return "L STICK";
                case PadButton.ViewUp: return (ps ? "SHARE" : "VIEW") + " + D-PAD UP";
                case PadButton.ViewDown: return (ps ? "SHARE" : "VIEW") + " + D-PAD DOWN";
                case PadButton.ViewLeft: return (ps ? "SHARE" : "VIEW") + " + D-PAD LEFT";
                case PadButton.ViewRight: return (ps ? "SHARE" : "VIEW") + " + D-PAD RIGHT";
                default: return "";
            }
        }

        /// <summary>The action's controller button as shown on screen.</summary>
        public static string PadName(GameAction a)
        {
            var b = PadBinding(a);
            if (b == PadButton.None) b = PadBinding(a, 1);
            return b == PadButton.None ? "UNBOUND" : PadButtonName(b);
        }

        /// <summary>
        /// The action's button for the device in use (same as <see cref="Name"/>): "E" on keyboard, "X" / "SQUARE"
        /// on a controller.
        /// </summary>
        public static string Prompt(GameAction a) => Name(a);

        /// <summary>The walking keys for the device in use: "W A S D" or "L STICK".</summary>
        public static string MovePrompt()
        {
            if (UsingGamepad && GamepadConnected) return "L STICK";
            return KeyName(GameAction.MoveForward) + " " + KeyName(GameAction.MoveLeft) + " " + KeyName(GameAction.MoveBack) + " " + KeyName(GameAction.MoveRight);
        }

        /// <summary>The camera control for the device in use: "MOUSE" or "R STICK".</summary>
        public static string LookPrompt() => UsingGamepad && GamepadConnected ? "R STICK" : "MOUSE";

        /// <summary>The steering keys for the device in use: "A / D" or "L STICK".</summary>
        public static string SteerPrompt()
        {
            if (UsingGamepad && GamepadConnected) return "L STICK";
            return KeyName(GameAction.SteerLeft) + " / " + KeyName(GameAction.SteerRight);
        }

        /// <summary>Back / pause for the device in use: "ESC" or "B" / "MENU".</summary>
        public static string BackPrompt() => UsingGamepad && GamepadConnected ? PadButtonName(PadButton.B) : "ESC";
        public static string PausePrompt() => UsingGamepad && GamepadConnected ? PadButtonName(PadButton.Start) : "ESC";

        /// <summary>Hotbar slots for the device in use: "1 - 0" or "LB / RB".</summary>
        public static string HotbarPrompt() => UsingGamepad && GamepadConnected ? PadButtonName(PadButton.LB) + " / " + PadButtonName(PadButton.RB) : "1 - 0";

        // ================================================================== rumble

        /// <summary>Shakes the controller (if one is in use and vibration is on) for a moment.</summary>
        public static void Rumble(float low, float high, float seconds)
        {
#if ENABLE_INPUT_SYSTEM
            if (!PadVibration || !UsingGamepad) return;
            var g = Gamepad.current;
            if (g == null) return;
            try { g.SetMotorSpeeds(Mathf.Clamp01(low), Mathf.Clamp01(high)); } catch { return; }
            _rumbling = true;
            _rumbleUntil = Mathf.Max(_rumbleUntil, Time.unscaledTime + Mathf.Max(0.02f, seconds));
#endif
        }

        /// <summary>Stops the rumble once its time is up (or right away with <paramref name="now"/>).</summary>
        public static void TickRumble(bool now = false)
        {
#if ENABLE_INPUT_SYSTEM
            if (!_rumbling) return;
            if (!now && Time.unscaledTime < _rumbleUntil && PadVibration) return;
            _rumbling = false;
            _rumbleUntil = -1f;
            var g = Gamepad.current;
            if (g != null) { try { g.SetMotorSpeeds(0f, 0f); } catch { } }
#endif
        }
    }
}
