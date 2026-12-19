using System;
using System.Collections.Generic;
using CyberpunkCity;
using UnityEngine;

namespace GameHUD;

public static class TrinketShield
{
	private static float _recharge = 10f;

	private static float _lastHit = -999f;

	private static float _nextScan;

	private static readonly List<TrinketDefinition> Scratch = new List<TrinketDefinition>();

	public static float Capacity { get; private set; }

	public static float Points { get; private set; }

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Capacity = (Points = 0f);
		_recharge = 10f;
		_lastHit = -999f;
		_nextScan = 0f;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Install()
	{
		PlayerHealth.DamageFilter = (Func<PlayerHealth, float, float>)Delegate.Remove(PlayerHealth.DamageFilter, new Func<PlayerHealth, float, float>(Filter));
		PlayerHealth.DamageFilter = (Func<PlayerHealth, float, float>)Delegate.Combine(PlayerHealth.DamageFilter, new Func<PlayerHealth, float, float>(Filter));
	}

	private static void Scan()
	{
		if (Time.unscaledTime < _nextScan)
		{
			return;
		}
		_nextScan = Time.unscaledTime + 0.5f;
		TrinketDefinition.Equipped(Scratch);
		float num = 0f;
		float recharge = 10f;
		foreach (TrinketDefinition item in Scratch)
		{
			if (item != null && item.shieldAbsorb > num)
			{
				num = item.shieldAbsorb;
				recharge = Mathf.Max(0.5f, item.shieldRecharge);
			}
		}
		if (num > Capacity)
		{
			Points = Mathf.Min(num, Points + (num - Capacity));
		}
		Capacity = num;
		_recharge = recharge;
		Points = Mathf.Min(Points, Capacity);
	}

	public static void Tick()
	{
		Scan();
		if (Capacity > 0f && Points < Capacity && Time.time - _lastHit >= _recharge)
		{
			Points = Capacity;
		}
	}

	private static float Filter(PlayerHealth hp, float amount)
	{
		if (hp == null || hp.gameObject != CityPlayerSpawner.Player)
		{
			return amount;
		}
		Tick();
		if (Capacity <= 0f)
		{
			return amount;
		}
		_lastHit = Time.time;
		if (Points <= 0f)
		{
			return amount;
		}
		float num = Mathf.Min(Points, amount);
		Points -= num;
		if (Points <= 0f)
		{
			HUDAudio.Play(HUDAudio.Deny, 0.5f, 0.7f);
		}
		return amount - num;
	}
}
