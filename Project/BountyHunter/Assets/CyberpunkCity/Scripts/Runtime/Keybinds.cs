using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace CyberpunkCity
{
    /// <summary>Everything the player can rebind (Options ▸ Controls). Saved by name, so the order can change.</summary>
    public enum GameAction
    {
        // On foot
        MoveForward, MoveBack, MoveLeft, MoveRight, Sprint, Jump, Interact,
        Fire, Aim, Reload, DropItem, Inventory, Flashlight, Ability, MapZoomIn, MapZoomOut,
        // In a car
        Accelerate, BrakeReverse, SteerLeft, SteerRight, Handbrake, Horn, Headlights, CarCamera, FlipCar, ExitVehicle, TakeWheel,
        // Added later (saved by name, so appending is safe)
        SwitchAbility, WorldMap, SkillsMenu,
        Armband,
    }

    /// <summary>When an action is used. Two actions may only share a key if they're never used at the same time.</summary>
    [Flags]
    public enum BindContext { OnFoot = 1, Driving = 2, Riding = 4, Everywhere = OnFoot | Driving | Riding }

    /// <summary>One saved binding (Options file). Keys are stored by name ("W", "LeftShift", "Mouse0"...).</summary>
    [Serializable]
    public class KeyBindingEntry
    {
        public string action;
        public string primary;
        public string secondary;
    }

    /// <summary>
    /// The player's key bindings: every gameplay key goes through here, so Options ▸ Controls can change them.
    /// A binding is a key code: 0 = nothing, keyboard keys are their Input System <c>Key</c> value, mouse buttons are
    /// <see cref="MouseLeft"/>.. Each action has a primary and a secondary binding; either one triggers it.
    /// Read input with <see cref="Held"/> / <see cref="Down"/> / <see cref="Up"/>, show keys with <see cref="Name"/>.
    /// Esc (pause) and 1-0 (hotbar slots) are fixed.
    /// A gamepad answers too: every action also has a fixed controller button (Keybinds.Gamepad.cs), so
    /// Held / Down / Up work with either device, and <see cref="Name"/> shows the device used last.
    /// </summary>
    public static partial class Keybinds
    {
        public const int None = 0;
        public const int MouseLeft = 1000, MouseRight = 1001, MouseMiddle = 1002, MouseForward = 1003, MouseBack = 1004;

        public sealed class Info
        {
            public GameAction action;
            public string label, description, group;
            public BindContext context;
            public int primary, secondary;   // defaults
        }

        static int K(string key)
        {
#if ENABLE_INPUT_SYSTEM
            return Enum.TryParse<Key>(key, out var k) ? (int)k : None;
#else
            return None;
#endif
        }

        const string Foot = "ON FOOT", Car = "IN A CAR", Menus = "MAP & MENUS";

        static readonly Info[] Table =
        {
            I(GameAction.MoveForward, "Move Forward", "Walk forward.", Foot, BindContext.OnFoot, K("W")),
            I(GameAction.MoveBack, "Move Back", "Walk backward.", Foot, BindContext.OnFoot, K("S")),
            I(GameAction.MoveLeft, "Move Left", "Step to the left.", Foot, BindContext.OnFoot, K("A")),
            I(GameAction.MoveRight, "Move Right", "Step to the right.", Foot, BindContext.OnFoot, K("D")),
            I(GameAction.Sprint, "Sprint / Hold Breath", "Hold to run. Behind a scope it holds your breath to steady the aim.", Foot, BindContext.OnFoot, K("LeftShift")),
            I(GameAction.Jump, "Jump", "Jump.", Foot, BindContext.OnFoot, K("Space")),
            I(GameAction.Interact, "Interact", "Use what the crosshair points at: doors, elevator buttons, pickups, the laptop, shops, cars (get in / ride along).", Foot, BindContext.OnFoot, K("E"), MouseLeft),
            I(GameAction.Fire, "Fire / Use Item", "Fire the weapon in your hands, swing a blade or use a consumable.", Foot, BindContext.OnFoot | BindContext.Riding, MouseLeft),
            I(GameAction.Aim, "Aim Down Sights", "Raise the sights or scope (hold or toggle: Options ▸ Gameplay ▸ Aim Mode).", Foot, BindContext.OnFoot | BindContext.Riding, MouseRight),
            I(GameAction.Reload, "Reload", "Reload the weapon in your hands.", Foot, BindContext.OnFoot | BindContext.Riding, K("R")),
            I(GameAction.DropItem, "Drop Item", "Drop one of the held item (hold Ctrl to drop the whole stack).", Foot, BindContext.OnFoot, K("Q")),
            I(GameAction.Inventory, "Inventory", "Open or close the inventory and backpack.", Foot, BindContext.Everywhere, K("Tab"), K("I")),
            I(GameAction.Flashlight, "Flashlight", "Switch the flashlight on or off.", Foot, BindContext.OnFoot, K("F")),
            I(GameAction.Ability, "Character Ability", "Use your selected active ability.", Foot, BindContext.OnFoot, K("G")),
            I(GameAction.SwitchAbility, "Switch Ability", "Change which of your unlocked active abilities the ability key uses.", Foot, BindContext.OnFoot, K("X")),
            I(GameAction.MapZoomIn, "Minimap Zoom In", "Hold to zoom the minimap in.", Foot, BindContext.Everywhere, K("Equals"), K("NumpadPlus")),
            I(GameAction.MapZoomOut, "Minimap Zoom Out", "Hold to zoom the minimap out.", Foot, BindContext.Everywhere, K("Minus"), K("NumpadMinus")),

            I(GameAction.Accelerate, "Accelerate", "Throttle.", Car, BindContext.Driving, K("W"), K("UpArrow")),
            I(GameAction.BrakeReverse, "Brake / Reverse", "Brake; hold at a standstill to reverse.", Car, BindContext.Driving, K("S"), K("DownArrow")),
            I(GameAction.SteerLeft, "Steer Left", "Turn the wheel left.", Car, BindContext.Driving, K("A"), K("LeftArrow")),
            I(GameAction.SteerRight, "Steer Right", "Turn the wheel right.", Car, BindContext.Driving, K("D"), K("RightArrow")),
            I(GameAction.Handbrake, "Handbrake", "Pull the handbrake.", Car, BindContext.Driving, K("Space")),
            I(GameAction.Horn, "Horn", "Sound the horn.", Car, BindContext.Driving, K("H")),
            I(GameAction.Headlights, "Headlights", "Switch the headlights on or off.", Car, BindContext.Driving, K("F")),
            I(GameAction.CarCamera, "Change Camera", "Chase camera, far chase camera or the seat view.", Car, BindContext.Driving | BindContext.Riding, K("V")),
            I(GameAction.FlipCar, "Flip Car", "Put the car back on its wheels after a rollover.", Car, BindContext.Driving, K("R")),
            I(GameAction.ExitVehicle, "Get Out", "Leave the car.", Car, BindContext.Driving | BindContext.Riding, K("E")),
            I(GameAction.TakeWheel, "Take the Wheel", "Passenger: slide over to the driver's seat when it's free.", Car, BindContext.Riding, K("C")),

            I(GameAction.WorldMap, "City Map", "Open the full map of the city: shops, car dealerships, garages, your cars, waypoints.", Menus, BindContext.Everywhere, K("M")),
            I(GameAction.SkillsMenu, "Skills & Level", "Open your level, skill points, skill upgrades, abilities and feats.", Menus, BindContext.Everywhere, K("K")),
            I(GameAction.Armband, "Armband (Apps)", "Raise your wrist: the armband projects a hologram with all your apps (HSC bounties, bank, police, notes...). Press again or Esc to put it away.", Menus, BindContext.Everywhere, K("B")),
        };

        static Info I(GameAction a, string label, string desc, string group, BindContext ctx, int primary, int secondary = None) =>
            new Info { action = a, label = label, description = desc, group = group, context = ctx, primary = primary, secondary = secondary };

        static readonly int Count = Enum.GetValues(typeof(GameAction)).Length;
        static int[] _primary, _secondary;
        static Info[] _byAction;

        /// <summary>Bumped whenever a binding changes (HUD labels re-read their key names).</summary>
        public static int Version { get; private set; }
        public static event Action Changed;

        /// <summary>Every rebindable action, in the order the Options screen lists them.</summary>
        public static IReadOnlyList<Info> Actions => Table;

        public static Info InfoOf(GameAction a) { Ensure(); return _byAction[(int)a]; }

        static void Ensure()
        {
            if (_primary != null) return;
            _primary = new int[Count];
            _secondary = new int[Count];
            _byAction = new Info[Count];
            foreach (var i in Table) _byAction[(int)i.action] = i;
            ResetAll(false);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _primary = null; _secondary = null; Changed = null; CaptureFrame = -10; Capturing = false; }

        // ================================================================== bindings

        /// <summary>The key code in <paramref name="slot"/> (0 primary, 1 secondary).</summary>
        public static int Get(GameAction a, int slot)
        {
            Ensure();
            return slot == 0 ? _primary[(int)a] : _secondary[(int)a];
        }

        public static void ResetAll(bool notify = true)
        {
            if (_primary == null) { Ensure(); if (!notify) return; }
            foreach (var i in Table) { _primary[(int)i.action] = i.primary; _secondary[(int)i.action] = i.secondary; }
            if (notify) Bump();
        }

        static void Bump()
        {
            Version++;
            Changed?.Invoke();
        }

        /// <summary>These two may share a key: clicking also uses what the crosshair is on (the weapon then holds fire).</summary>
        static bool MayShare(GameAction a, GameAction b) =>
            (a == GameAction.Interact && b == GameAction.Fire) || (a == GameAction.Fire && b == GameAction.Interact);

        /// <summary>
        /// Binds <paramref name="code"/> to an action's slot. Any other action used at the same time that had this key
        /// loses it (it'd do both otherwise); their names come back in <paramref name="cleared"/>.
        /// </summary>
        public static void Set(GameAction a, int slot, int code, List<GameAction> cleared = null)
        {
            Ensure();
            int ai = (int)a;
            if (code != None)
            {
                var ctx = _byAction[ai].context;
                foreach (var other in Table)
                {
                    int oi = (int)other.action;
                    if ((other.context & ctx) == 0 || MayShare(a, other.action)) continue;
                    if (oi == ai)
                    {
                        // Same key in this action's other slot: keep just one.
                        if (slot == 0 && _secondary[oi] == code) _secondary[oi] = None;
                        if (slot == 1 && _primary[oi] == code) _primary[oi] = None;
                        continue;
                    }
                    bool hit = false;
                    if (_primary[oi] == code) { _primary[oi] = _secondary[oi]; _secondary[oi] = None; hit = true; }
                    if (_secondary[oi] == code) { _secondary[oi] = None; hit = true; }
                    if (hit) cleared?.Add(other.action);
                }
            }
            if (slot == 0) _primary[ai] = code; else _secondary[ai] = code;
            // An empty primary with a secondary: move it up so the main column is never blank.
            if (_primary[ai] == None && _secondary[ai] != None) { _primary[ai] = _secondary[ai]; _secondary[ai] = None; }
            Bump();
        }

        /// <summary>Keys that can't be bound: Esc (pause / back) and 1-0 (hotbar slots).</summary>
        public static bool IsReserved(int code)
        {
#if ENABLE_INPUT_SYSTEM
            if (code == (int)Key.Escape) return true;
            if (code >= (int)Key.Digit1 && code <= (int)Key.Digit0) return true;
#endif
            return false;
        }

        // ================================================================== saving

        public static List<KeyBindingEntry> Save()
        {
            Ensure();
            var list = new List<KeyBindingEntry>(Table.Length);
            foreach (var i in Table)
                list.Add(new KeyBindingEntry { action = i.action.ToString(), primary = CodeToId(_primary[(int)i.action]), secondary = CodeToId(_secondary[(int)i.action]) });
            return list;
        }

        /// <summary>Applies saved bindings (actions missing from the list keep their defaults).</summary>
        public static void Load(List<KeyBindingEntry> saved)
        {
            Ensure();
            int before = Hash();
            ResetAll(false);
            if (saved != null)
                foreach (var e in saved)
                {
                    if (e == null || !Enum.TryParse<GameAction>(e.action, out var a) || (int)a >= Count) continue;
                    int p = IdToCode(e.primary), s = IdToCode(e.secondary);
                    if (IsReserved(p)) p = None;
                    if (IsReserved(s)) s = None;
                    _primary[(int)a] = p;
                    _secondary[(int)a] = s;
                    if (p == None && s == None && e.primary == null && e.secondary == null) { _primary[(int)a] = _byAction[(int)a].primary; _secondary[(int)a] = _byAction[(int)a].secondary; }
                }
            if (Hash() != before) Bump();
        }

        static int Hash()
        {
            int h = 17;
            for (int i = 0; i < Count; i++) h = h * 31 + _primary[i] * 7 + _secondary[i];
            return h;
        }

        static string CodeToId(int code)
        {
            if (code == None) return "";
            if (code >= MouseLeft) return "Mouse" + (code - MouseLeft);
#if ENABLE_INPUT_SYSTEM
            return ((Key)code).ToString();
#else
            return code.ToString();
#endif
        }

        static int IdToCode(string id)
        {
            if (string.IsNullOrEmpty(id)) return None;
            if (id.StartsWith("Mouse") && int.TryParse(id.Substring(5), out int m) && m >= 0 && m <= 4) return MouseLeft + m;
#if ENABLE_INPUT_SYSTEM
            if (Enum.TryParse<Key>(id, out var k) && k != Key.None) return (int)k;
#endif
            return None;
        }

        // ================================================================== reading input

        /// <summary>Set by the Options screen while it waits for a new key (gameplay and menus ignore Esc then).</summary>
        public static bool Capturing;
        /// <summary>Frame the last key capture ended on (the Esc that cancelled it mustn't also close a menu).</summary>
        public static int CaptureFrame = -10;
        /// <summary>A key capture is running or just ended this frame: leave Esc / keys alone.</summary>
        public static bool CaptureBusy => Capturing || Time.frameCount - CaptureFrame <= 1;

#if ENABLE_INPUT_SYSTEM
        public static ButtonControl Control(int code)
        {
            if (code == None) return null;
            if (code >= MouseLeft)
            {
                var m = Mouse.current;
                if (m == null) return null;
                switch (code)
                {
                    case MouseLeft: return m.leftButton;
                    case MouseRight: return m.rightButton;
                    case MouseMiddle: return m.middleButton;
                    case MouseForward: return m.forwardButton;
                    case MouseBack: return m.backButton;
                    default: return null;
                }
            }
            var kb = Keyboard.current;
            if (kb == null || code < 1 || code > Keyboard.KeyCount) return null;
            return kb[(Key)code];
        }
#endif

        /// <summary>Either key of the action is held down (or its gamepad button).</summary>
        public static bool Held(GameAction a, bool allowMouse = true)
        {
            Ensure();
#if ENABLE_INPUT_SYSTEM
            return IsHeld(_primary[(int)a], allowMouse) || IsHeld(_secondary[(int)a], allowMouse) || PadQuery(a, 0);
#else
            return false;
#endif
        }

        /// <summary>Either key of the action went down this frame (or its gamepad button).</summary>
        public static bool Down(GameAction a, bool allowMouse = true)
        {
            Ensure();
#if ENABLE_INPUT_SYSTEM
            return IsDown(_primary[(int)a], allowMouse) || IsDown(_secondary[(int)a], allowMouse) || PadQuery(a, 1);
#else
            return false;
#endif
        }

        /// <summary>A key of the action was released this frame (or its gamepad button).</summary>
        public static bool Up(GameAction a, bool allowMouse = true)
        {
            Ensure();
#if ENABLE_INPUT_SYSTEM
            return IsUp(_primary[(int)a], allowMouse) || IsUp(_secondary[(int)a], allowMouse) || PadQuery(a, 2);
#else
            return false;
#endif
        }

        /// <summary>The action's keyboard / mouse keys only (no gamepad): held down.</summary>
        public static bool KeyHeld(GameAction a, bool allowMouse = true)
        {
            Ensure();
#if ENABLE_INPUT_SYSTEM
            return IsHeld(_primary[(int)a], allowMouse) || IsHeld(_secondary[(int)a], allowMouse);
#else
            return false;
#endif
        }

        /// <summary>
        /// Some action used in <paramref name="context"/> is on this key (debug hotkeys stand down then, so a
        /// rebound key never does two things).
        /// </summary>
        public static bool IsBound(int code, BindContext context = BindContext.Everywhere)
        {
            Ensure();
            if (code == None) return false;
            foreach (var i in Table)
                if ((i.context & context) != 0 && (_primary[(int)i.action] == code || _secondary[(int)i.action] == code)) return true;
            return false;
        }

        /// <summary>The action is bound to a mouse button (callers that must not react to UI clicks check this).</summary>
        public static bool UsesMouse(GameAction a)
        {
            Ensure();
            return _primary[(int)a] >= MouseLeft || _secondary[(int)a] >= MouseLeft;
        }

#if ENABLE_INPUT_SYSTEM
        static bool IsHeld(int code, bool mouse) { if (!mouse && code >= MouseLeft) return false; var c = Control(code); return c != null && c.isPressed; }
        static bool IsDown(int code, bool mouse) { if (!mouse && code >= MouseLeft) return false; var c = Control(code); return c != null && c.wasPressedThisFrame; }
        static bool IsUp(int code, bool mouse) { if (!mouse && code >= MouseLeft) return false; var c = Control(code); return c != null && c.wasReleasedThisFrame; }
#endif

        // ================================================================== names

        /// <summary>
        /// The action's key as shown on the HUD ("E", "LMB", "L SHIFT"...): the primary, else the secondary. While
        /// the player uses a gamepad it's the controller button instead ("A", "RT", "D-PAD UP"...), so every prompt
        /// follows the device in their hands. <see cref="KeyName"/> is always the keyboard / mouse key.
        /// </summary>
        public static string Name(GameAction a)
        {
            if (UsingGamepad && GamepadConnected) return PadName(a);
            return KeyName(a);
        }

        /// <summary>The action's keyboard / mouse key ("E", "LMB"...), whatever device is in use.</summary>
        public static string KeyName(GameAction a)
        {
            Ensure();
            int c = _primary[(int)a] != None ? _primary[(int)a] : _secondary[(int)a];
            return c == None ? "UNBOUND" : CodeName(c);
        }

        /// <summary>Both keys, "TAB / I" style.</summary>
        public static string Names(GameAction a)
        {
            Ensure();
            int p = _primary[(int)a], s = _secondary[(int)a];
            if (p == None && s == None) return "UNBOUND";
            if (s == None) return CodeName(p);
            if (p == None) return CodeName(s);
            return CodeName(p) + " / " + CodeName(s);
        }

        public static string CodeName(int code)
        {
            if (code == None) return "";
            switch (code)
            {
                case MouseLeft: return "LMB";
                case MouseRight: return "RMB";
                case MouseMiddle: return "MMB";
                case MouseForward: return "MOUSE 5";
                case MouseBack: return "MOUSE 4";
            }
#if ENABLE_INPUT_SYSTEM
            var key = (Key)code;
            switch (key)
            {
                case Key.Space: return "SPACE";
                case Key.LeftShift: return "L SHIFT";
                case Key.RightShift: return "R SHIFT";
                case Key.LeftCtrl: return "L CTRL";
                case Key.RightCtrl: return "R CTRL";
                case Key.LeftAlt: return "L ALT";
                case Key.RightAlt: return "R ALT";
                case Key.Tab: return "TAB";
                case Key.Enter: return "ENTER";
                case Key.Backspace: return "BACKSPACE";
                case Key.CapsLock: return "CAPS LOCK";
                case Key.UpArrow: return "UP";
                case Key.DownArrow: return "DOWN";
                case Key.LeftArrow: return "LEFT";
                case Key.RightArrow: return "RIGHT";
                case Key.NumpadPlus: return "NUM +";
                case Key.NumpadMinus: return "NUM -";
                case Key.NumpadMultiply: return "NUM *";
                case Key.NumpadDivide: return "NUM /";
                case Key.NumpadEnter: return "NUM ENTER";
                case Key.NumpadPeriod: return "NUM .";
                case Key.PageUp: return "PG UP";
                case Key.PageDown: return "PG DN";
                case Key.Insert: return "INS";
                case Key.Delete: return "DEL";
            }
            if (key >= Key.Numpad0 && key <= Key.Numpad9) return "NUM " + (key - Key.Numpad0);
            if (key >= Key.Digit1 && key <= Key.Digit9) return (key - Key.Digit1 + 1).ToString();
            if (key == Key.Digit0) return "0";
            // Printable keys: what the keyboard layout puts there (Q on QWERTY is A on AZERTY).
            var kb = Keyboard.current;
            if (kb != null && code >= 1 && code <= Keyboard.KeyCount)
            {
                string dn = kb[key].displayName;
                if (!string.IsNullOrEmpty(dn) && dn.Length <= 2) return dn.ToUpperInvariant();
            }
            switch (key)
            {
                case Key.Minus: return "-";
                case Key.Equals: return "=";
                case Key.LeftBracket: return "[";
                case Key.RightBracket: return "]";
                case Key.Semicolon: return ";";
                case Key.Quote: return "'";
                case Key.Comma: return ",";
                case Key.Period: return ".";
                case Key.Slash: return "/";
                case Key.Backslash: return "\\";
                case Key.Backquote: return "`";
            }
            // CamelCase enum name → spaced capitals ("PrintScreen" → "PRINT SCREEN").
            var s = key.ToString();
            var sb = new System.Text.StringBuilder(s.Length + 4);
            for (int i = 0; i < s.Length; i++)
            {
                if (i > 0 && char.IsUpper(s[i]) && !char.IsUpper(s[i - 1])) sb.Append(' ');
                sb.Append(char.ToUpperInvariant(s[i]));
            }
            return sb.ToString();
#else
            return code.ToString();
#endif
        }
    }
}
