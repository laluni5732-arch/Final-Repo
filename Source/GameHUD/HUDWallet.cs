using System;
using System.Globalization;
using UnityEngine;

namespace GameHUD;

public static class HUDWallet
{
	public static Func<long?> Balance;

	public static event Action<long, string> Changed;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		HUDWallet.Changed = null;
	}

	public static void Post(long delta, string memo)
	{
		HUDWallet.Changed?.Invoke(delta, memo);
	}

	public static string Format(long amount)
	{
		return ((amount < 0) ? "-$" : "$") + Math.Abs(amount).ToString("N0", CultureInfo.InvariantCulture);
	}
}
