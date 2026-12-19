using System;
using UnityEngine;

namespace Devices;

public static class CasinoChips
{
	public const long TabLimit = 1000000L;

	public static event Action<NetAccount> Changed;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		CasinoChips.Changed = null;
	}

	public static CasinoWallet Of(NetAccount a)
	{
		if (a == null)
		{
			return null;
		}
		if (a.casino == null)
		{
			a.casino = new CasinoWallet();
		}
		return a.casino;
	}

	public static long Chips(NetAccount a)
	{
		if (a != null)
		{
			return Of(a).chips;
		}
		return 0L;
	}

	public static long TabHeld(NetAccount a)
	{
		CasinoWallet casinoWallet = Of(a);
		if (casinoWallet != null)
		{
			return Math.Min(casinoWallet.tabChips, casinoWallet.chips);
		}
		return 0L;
	}

	public static long Bankable(NetAccount a)
	{
		CasinoWallet casinoWallet = Of(a);
		if (casinoWallet != null)
		{
			return casinoWallet.chips - TabHeld(a);
		}
		return 0L;
	}

	public static long TabRoom(NetAccount a)
	{
		CasinoWallet casinoWallet = Of(a);
		if (casinoWallet != null)
		{
			return Math.Max(0L, 1000000 - casinoWallet.tabChips);
		}
		return 0L;
	}

	public static bool BuyWithBank(NetAccount a, long amount, string place, out string error)
	{
		if (a == null)
		{
			error = "Not signed in.";
			return false;
		}
		if (amount <= 0)
		{
			error = "Pick an amount.";
			return false;
		}
		if (!Bank.TryWithdraw(a, amount, Place(place) + ": casino chips", out error))
		{
			if (error == "Insufficient funds.")
			{
				error = "Not enough in your VaultLine account for " + Bank.Format(amount) + " in chips.";
			}
			return false;
		}
		CasinoWallet casinoWallet = Of(a);
		casinoWallet.chips += amount;
		casinoWallet.boughtBank += amount;
		Done(a);
		return true;
	}

	public static bool BuyOnTab(NetAccount a, long amount, string place, out string error)
	{
		if (a == null)
		{
			error = "Not signed in.";
			return false;
		}
		if (amount <= 0)
		{
			error = "Pick an amount.";
			return false;
		}
		long num = TabRoom(a);
		if (amount > num)
		{
			error = ((num <= 0) ? ("Your HSC tab is maxed out (" + Bank.Format(1000000L) + " in chips). Cash some out to HSC first.") : ("HSC will only cover " + Bank.Format(num) + " more on your tab."));
			return false;
		}
		CasinoWallet casinoWallet = Of(a);
		HscDebt.AddToTab(a, amount, Place(place) + ": chips on your HSC tab");
		casinoWallet.chips += amount;
		casinoWallet.tabChips += amount;
		casinoWallet.boughtTab += amount;
		Done(a);
		error = null;
		return true;
	}

	public static bool Stake(NetAccount a, long amount)
	{
		CasinoWallet casinoWallet = Of(a);
		if (casinoWallet == null || amount <= 0 || amount > casinoWallet.chips)
		{
			return false;
		}
		casinoWallet.chips -= amount;
		casinoWallet.tabChips = Math.Min(casinoWallet.tabChips, casinoWallet.chips);
		return true;
	}

	public static void Win(NetAccount a, long amount)
	{
		CasinoWallet casinoWallet = Of(a);
		if (casinoWallet != null && amount > 0)
		{
			casinoWallet.chips += amount;
		}
	}

	public static void Commit(NetAccount a, bool notify = false)
	{
		if (a != null)
		{
			if (notify)
			{
				Done(a);
			}
			else
			{
				NetAccounts.Save();
			}
		}
	}

	public static bool CashToBank(NetAccount a, long amount, string place, out string error)
	{
		if (a == null)
		{
			error = "Not signed in.";
			return false;
		}
		CasinoWallet casinoWallet = Of(a);
		if (casinoWallet.chips <= 0)
		{
			error = "You don't have any chips.";
			return false;
		}
		long num = Bankable(a);
		if (num <= 0)
		{
			error = "Those chips came from your HSC tab: they go back to HSC first.";
			return false;
		}
		amount = Math.Min(amount, num);
		if (amount <= 0)
		{
			error = "Pick an amount.";
			return false;
		}
		casinoWallet.chips -= amount;
		casinoWallet.cashedBank += amount;
		Bank.Deposit(a, amount, Place(place) + ": chips cashed out", save: false);
		Done(a);
		error = null;
		return true;
	}

	public static bool CashToDebt(NetAccount a, long amount, string place, out string error, out long credited)
	{
		credited = 0L;
		if (a == null)
		{
			error = "Not signed in.";
			return false;
		}
		CasinoWallet casinoWallet = Of(a);
		if (casinoWallet.chips <= 0)
		{
			error = "You don't have any chips.";
			return false;
		}
		long num = HscDebt.Owed(a);
		if (num <= 0)
		{
			error = "Your HSC debt is already clear.";
			return false;
		}
		amount = Math.Min(Math.Min(amount, casinoWallet.chips), num);
		if (amount <= 0)
		{
			error = "Pick an amount.";
			return false;
		}
		casinoWallet.chips -= amount;
		casinoWallet.tabChips = Math.Max(0L, casinoWallet.tabChips - amount);
		casinoWallet.cashedDebt += amount;
		credited = HscDebt.Credit(a, amount, DebtSource.Casino, Place(place) + ": chips paid to HSC", save: false);
		Done(a);
		error = null;
		return true;
	}

	private static string Place(string place)
	{
		if (!string.IsNullOrEmpty(place))
		{
			return place;
		}
		return "Casino";
	}

	private static void Done(NetAccount a)
	{
		NetAccounts.MarkChanged();
		try
		{
			CasinoChips.Changed?.Invoke(a);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}
}
