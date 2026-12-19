using GameHUD;
using UnityEngine;

namespace Devices;

public static class DeviceFonts
{
	private static Font _display;

	private static Font _heavy;

	private static Font _body;

	private static Font _bodyBold;

	private static Font _builtin;

	public static Font Display
	{
		get
		{
			if (!UIAccess.ReadableFont)
			{
				return Load(ref _display, "Devices/Fonts/Orbitron-Bold");
			}
			return BodyBold;
		}
	}

	public static Font Heavy
	{
		get
		{
			if (!UIAccess.ReadableFont)
			{
				return Load(ref _heavy, "Devices/Fonts/Orbitron-Black");
			}
			return BodyBold;
		}
	}

	public static Font Body => Load(ref _body, "Devices/Fonts/Rajdhani-Medium");

	public static Font BodyBold => Load(ref _bodyBold, "Devices/Fonts/Rajdhani-Bold");

	private static Font Load(ref Font f, string path)
	{
		if (f != null)
		{
			return f;
		}
		f = Resources.Load<Font>(path);
		if (f == null)
		{
			if (_builtin == null)
			{
				_builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
			}
			f = _builtin;
		}
		return f;
	}
}
