using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Districts;

public static class LocalPlayer
{
	public static GameObject Go => CityPlayerSpawner.Player;

	public static PlayerHealth Health
	{
		get
		{
			if (!(Go != null))
			{
				return null;
			}
			return Go.GetComponent<PlayerHealth>();
		}
	}

	public static CityPlayerController Controller
	{
		get
		{
			if (!(Go != null))
			{
				return null;
			}
			return Go.GetComponent<CityPlayerController>();
		}
	}

	public static Vector3 Position
	{
		get
		{
			if (!(Go != null))
			{
				return Vector3.zero;
			}
			return Go.transform.position;
		}
	}
}
