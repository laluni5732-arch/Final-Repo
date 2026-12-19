using System;
using System.Globalization;
using UnityEngine;

namespace Devices;

public static class Bank
{
	public const string BankName = "VaultLine";

	public static long Balance => NetAccounts.Current?.balance ?? 0;

	public static event Action<NetAccount, long, string> Transaction;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Bank.Transaction = null;
	}

	public static string Format(long amount)
	{
		return ((amount < 0) ? "-$" : "$") + Math.Abs(amount).ToString("N0", CultureInfo.InvariantCulture);
	}

	public static string FormatSigned(long amount)
	{
		return ((amount >= 0) ? "+" : "") + Format(amount);
	}

	public static bool Deposit(NetAccount account, long amount, string memo, bool save = true)
	{
		if (account == null || amount <= 0)
		{
			return false;
		}
		Record(account, amount, memo);
		if (save)
		{
			NetAccounts.MarkChanged();
		}
		Bank.Transaction?.Invoke(account, amount, memo);
		return true;
	}

	public static bool TryWithdraw(NetAccount account, long amount, string memo, out string error)
	{
		if (account == null)
		{
			error = "Not signed in.";
			return false;
		}
		if (amount <= 0)
		{
			error = "Enter an amount above $0.";
			return false;
		}
		if (account.balance < amount)
		{
			error = "Insufficient funds.";
			return false;
		}
		Record(account, -amount, memo);
		NetAccounts.MarkChanged();
		Bank.Transaction?.Invoke(account, -amount, memo);
		error = null;
		return true;
	}

	public static bool TryTransfer(NetAccount from, string toUsername, long amount, string memo, out string error)
	{
		NetAccount netAccount = NetAccounts.Find(toUsername);
		if (from == null)
		{
			error = "Not signed in.";
			return false;
		}
		if (netAccount == null)
		{
			error = "No account with that username.";
			return false;
		}
		if (netAccount == from)
		{
			error = "You can't transfer to yourself.";
			return false;
		}
		if (amount <= 0)
		{
			error = "Enter an amount above $0.";
			return false;
		}
		if (from.balance < amount)
		{
			error = "Insufficient funds.";
			return false;
		}
		string text = (string.IsNullOrWhiteSpace(memo) ? "" : (" // " + memo.Trim()));
		Record(from, -amount, "Transfer to HSC ID " + netAccount.username + text);
		Record(netAccount, amount, "Transfer from HSC ID " + from.username + text);
		NetAccounts.MarkChanged();
		Bank.Transaction?.Invoke(from, -amount, memo);
		Bank.Transaction?.Invoke(netAccount, amount, memo);
		error = null;
		return true;
	}

	private static void Record(NetAccount a, long amount, string memo)
	{
		a.balance += amount;
		a.transactions.Add(new BankTransaction
		{
			time = DateTime.Now.Ticks,
			memo = (memo ?? ""),
			amount = amount,
			balance = a.balance
		});
		if (a.transactions.Count > 250)
		{
			a.transactions.RemoveRange(0, a.transactions.Count - 250);
		}
	}
}
