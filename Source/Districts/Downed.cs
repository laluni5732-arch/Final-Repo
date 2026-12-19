using System;
using Bounties;
using Coop;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Districts;

public static class Downed
{
	internal static DownedController Controller;

	private static string _wokeAt = "";

	private static float _wokeTime = -999f;

	public static Action ArenaGiveUp;

	public static bool IsDown
	{
		get
		{
			if (Controller != null)
			{
				return Controller.Phase != DownPhase.None;
			}
			return false;
		}
	}

	public static bool WithEmts
	{
		get
		{
			if (Controller != null)
			{
				return Controller.Phase >= DownPhase.Emts;
			}
			return false;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Controller = null;
		_wokeAt = "";
		_wokeTime = -999f;
		ArenaGiveUp = null;
	}

	internal static bool SamePlace(CoopPlayer p)
	{
		if (p != null)
		{
			return p.space == BountyHunters.LocalSpace;
		}
		return false;
	}

	public static bool WokeAt(string facilityId)
	{
		if (!string.IsNullOrEmpty(facilityId) && _wokeAt == facilityId)
		{
			return Time.time - _wokeTime < 90f;
		}
		return false;
	}

	internal static void MarkWoke(string facilityId)
	{
		_wokeAt = facilityId ?? "";
		_wokeTime = Time.time;
	}

	public static bool HandleDeath(PlayerHealth hp)
	{
		if (hp == null || hp.gameObject != CityPlayerSpawner.Player)
		{
			return false;
		}
		if (!CityZones.HasLayout || Controller == null)
		{
			return false;
		}
		Controller.GoDown(hp);
		return true;
	}

	public static void ReviveFromCrew(string by)
	{
		if (Controller != null)
		{
			Controller.RevivedBy(string.IsNullOrEmpty(by) ? "Your crewmate" : by);
		}
	}
}
