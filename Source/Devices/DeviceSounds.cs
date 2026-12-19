using System;
using GameHUD;

namespace Devices;

public static class DeviceSounds
{
	public static Func<bool> Silent;

	public static void Click()
	{
		if (Silent == null || !Silent())
		{
			HUDAudio.Play(HUDAudio.UIClick, 0.55f, 1.25f);
		}
	}

	public static void Deny()
	{
		HUDAudio.Play(HUDAudio.Deny, 0.7f);
	}

	public static void Success()
	{
		HUDAudio.Play(HUDAudio.Pickup, 0.8f, 1.1f);
	}

	public static void Cash()
	{
		HUDAudio.Play(HUDAudio.HealSound, 0.9f, 1.35f);
	}
}
