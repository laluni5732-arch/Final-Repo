using UnityEngine;

namespace Devices;

public struct InputLook
{
	public Color bg;

	public Color bgFocus;

	public Color border;

	public Color text;

	public Color placeholder;

	public Color caret;

	public static InputLook Default(Color accent)
	{
		return new InputLook
		{
			bg = new Color(0.03f, 0.06f, 0.09f),
			bgFocus = new Color(0.045f, 0.09f, 0.13f),
			border = Color.Lerp(accent, Color.black, 0.55f),
			text = new Color(0.9f, 0.97f, 1f),
			placeholder = new Color(0.35f, 0.47f, 0.56f),
			caret = accent
		};
	}
}
