using UnityEngine;

namespace Devices;

public struct ButtonLook
{
	public Color bg;

	public Color bgHover;

	public Color bgPressed;

	public Color border;

	public Color text;

	public Sprite shape;

	public static ButtonLook Outline(Color accent, Color dark)
	{
		return new ButtonLook
		{
			bg = dark,
			bgHover = Color.Lerp(dark, accent, 0.18f),
			bgPressed = Color.Lerp(dark, accent, 0.32f),
			border = accent,
			text = Color.Lerp(accent, Color.white, 0.35f)
		};
	}

	public static ButtonLook Solid(Color fill, Color text)
	{
		return new ButtonLook
		{
			bg = fill,
			bgHover = Color.Lerp(fill, Color.white, 0.15f),
			bgPressed = Color.Lerp(fill, Color.black, 0.2f),
			border = Color.clear,
			text = text
		};
	}
}
