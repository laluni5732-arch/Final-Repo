using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Devices;

public class NotesApp : DeviceApp
{
	private InputField _text;

	private string _latest;

	public override string Name => "Notes";

	public override AppGlyph Glyph => AppGlyph.Notes;

	public override Color AccentColor => new Color(1f, 0.74f, 0.28f);

	public override int Order => 50;

	public override void OnOpen()
	{
		DeviceUI.Text(base.Root, "Notes", DeviceFonts.Display, 30, Color.white, TextAnchor.UpperLeft).rectTransform.FillParent(48f, 34f);
		string text = ((NetAccounts.Current != null) ? ("Saved to HSC ID " + NetAccounts.Current.username) : "Not signed in - saved on this device");
		DeviceUI.Text(base.Root, text, DeviceFonts.Body, 18, new Color(0.6f, 0.65f, 0.7f), TextAnchor.UpperLeft).rectTransform.FillParent(50f, 80f);
		_text = DeviceUI.Input(base.Root, "Write something...", InputLook.Default(AccentColor), password: false, 22, 5000, "Note");
		((RectTransform)_text.transform).FillParent(48f, 120f, 48f, 48f);
		_text.lineType = InputField.LineType.MultiLineNewline;
		_text.textComponent.alignment = TextAnchor.UpperLeft;
		_text.textComponent.horizontalOverflow = HorizontalWrapMode.Wrap;
		((Text)_text.placeholder).alignment = TextAnchor.UpperLeft;
		_text.text = (_latest = Load());
		_text.onValueChanged.AddListener(delegate(string s)
		{
			if (!EscapeHeld())
			{
				_latest = s;
			}
		});
		DeviceUI.Focus(_text);
	}

	public override void OnClose()
	{
		if (!(_text == null))
		{
			if (NetAccounts.Current != null)
			{
				NetAccounts.Current.Set("notes", _latest);
				NetAccounts.Save();
			}
			else
			{
				PlayerPrefs.SetString("Devices.Notes", _latest);
			}
		}
	}

	private static bool EscapeHeld()
	{
		return Keyboard.current?.escapeKey.isPressed ?? false;
	}

	private static string Load()
	{
		if (NetAccounts.Current == null)
		{
			return PlayerPrefs.GetString("Devices.Notes", "");
		}
		return NetAccounts.Current.Get("notes");
	}
}
