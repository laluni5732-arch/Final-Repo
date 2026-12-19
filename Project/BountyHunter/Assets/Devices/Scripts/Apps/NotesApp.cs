using UnityEngine;
using UnityEngine.UI;

namespace Devices
{
    /// <summary>
    /// A small, complete example app: a notepad that is saved per account.
    /// Copy this file, rename the class and change Name to make your own app - it shows up on the laptop and
    /// armband home screens automatically.
    /// </summary>
    public class NotesApp : DeviceApp
    {
        // Home-screen icon: name, colour, built-in glyph (or override CustomIcon with a sprite), position.
        public override string Name => "Notes";
        public override AppGlyph Glyph => AppGlyph.Notes;
        public override Color AccentColor => new Color(1f, 0.74f, 0.28f);
        public override int Order => 50;
        // public override DeviceKind Devices => DeviceKind.Armband;   // e.g. armband only

        InputField _text;

        // Build the UI under Root when the app opens.
        public override void OnOpen()
        {
            var title = DeviceUI.Text(Root, "Notes", DeviceFonts.Display, 30, Color.white, TextAnchor.UpperLeft);
            title.rectTransform.FillParent(48f, 34f, 0f, 0f);
            var who = NetAccounts.Current != null ? "Saved to HSC ID " + NetAccounts.Current.username : "Not signed in - saved on this device";
            var sub = DeviceUI.Text(Root, who, DeviceFonts.Body, 18, new Color(0.6f, 0.65f, 0.7f), TextAnchor.UpperLeft);
            sub.rectTransform.FillParent(50f, 80f, 0f, 0f);

            _text = DeviceUI.Input(Root, "Write something...", InputLook.Default(AccentColor), false, 22, 5000, "Note");
            ((RectTransform)_text.transform).FillParent(48f, 120f, 48f, 48f);
            _text.lineType = InputField.LineType.MultiLineNewline;
            _text.textComponent.alignment = TextAnchor.UpperLeft;
            _text.textComponent.horizontalOverflow = HorizontalWrapMode.Wrap;
            ((Text)_text.placeholder).alignment = TextAnchor.UpperLeft;
            _text.text = _latest = Load();
            // Unity's InputField puts the old text back when Esc is pressed; ignore that so Esc (= leave app) keeps edits.
            _text.onValueChanged.AddListener(s => { if (!EscapeHeld()) _latest = s; });
            DeviceUI.Focus(_text);
        }

        string _latest;

        // Save when the app closes (home button, Esc, device closed).
        public override void OnClose()
        {
            if (_text == null) return;
            if (NetAccounts.Current != null)
            {
                NetAccounts.Current.Set("notes", _latest);
                NetAccounts.Save();
            }
            else PlayerPrefs.SetString("Devices.Notes", _latest);
        }

        static bool EscapeHeld()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            return kb != null && kb.escapeKey.isPressed;
#else
            return false;
#endif
        }

        static string Load() =>
            NetAccounts.Current != null ? NetAccounts.Current.Get("notes") : PlayerPrefs.GetString("Devices.Notes", "");
    }
}
