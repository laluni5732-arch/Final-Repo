using System;
using CyberpunkCity;
using GameHUD;
using Progression;
using UnityEngine;

namespace Devices;

public static class Loans
{
	public const long EligibleBelow = 1000L;

	public const long NotifyBelow = 100L;

	public const float FeeRate = 0.15f;

	public const float AutoShare = 0.25f;

	public static readonly Color Mint = new Color(0.24f, 0.95f, 0.71f);

	private static int Level
	{
		get
		{
			try
			{
				return Mathf.Max(1, PlayerProgress.Level);
			}
			catch
			{
				return 1;
			}
		}
	}

	public static event Action<NetAccount> Changed;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Loans.Changed = null;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Hook()
	{
		Bank.Transaction -= OnTransaction;
		Bank.Transaction += OnTransaction;
	}

	public static LoanRecord Of(NetAccount a)
	{
		if (a == null)
		{
			return null;
		}
		if (a.loan == null)
		{
			a.loan = new LoanRecord();
		}
		return a.loan;
	}

	public static long MaxLoan(int level)
	{
		return (level >= 22) ? 500000 : ((level >= 12) ? 250000 : ((level >= 5) ? 50000 : 10000));
	}

	public static long MaxLoan()
	{
		return MaxLoan(Level);
	}

	public static long[] Offers()
	{
		long num = MaxLoan();
		return new long[3]
		{
			num / 4,
			num / 2,
			num
		};
	}

	public static long FeeFor(long amount)
	{
		return (long)Math.Round((double)amount * 0.15000000596046448);
	}

	public static bool CanBorrow(NetAccount a, out string reason)
	{
		LoanRecord loanRecord = Of(a);
		if (a == null)
		{
			reason = "Not signed in.";
			return false;
		}
		if (loanRecord.Active)
		{
			reason = "Pay off your current loan first (" + Bank.Format(loanRecord.owed) + " left).";
			return false;
		}
		if (a.balance >= 1000)
		{
			reason = "Loans open up when your balance drops under " + Bank.Format(1000L) + ".";
			return false;
		}
		reason = null;
		return true;
	}

	public static bool TryTake(NetAccount a, long amount, out string error)
	{
		if (!CanBorrow(a, out error))
		{
			return false;
		}
		long num = MaxLoan();
		if (amount <= 0)
		{
			error = "Pick an amount.";
			return false;
		}
		if (amount > num)
		{
			error = "At level " + Level + " the most VaultLine lends is " + Bank.Format(num) + ".";
			return false;
		}
		LoanRecord loanRecord = Of(a);
		loanRecord.principal = amount;
		loanRecord.fee = FeeFor(amount);
		loanRecord.owed = loanRecord.principal + loanRecord.fee;
		loanRecord.repaid = 0L;
		loanRecord.taken = DateTime.Now.Ticks;
		loanRecord.loansTaken++;
		loanRecord.lifetimeBorrowed += amount;
		loanRecord.notified = false;
		Bank.Deposit(a, amount, "VaultLine loan // pay back " + Bank.Format(loanRecord.owed) + " (" + Mathf.RoundToInt(15.000001f) + "% fee)");
		Raise(a);
		error = null;
		return true;
	}

	public static bool TryRepay(NetAccount a, long amount, out string error)
	{
		LoanRecord loanRecord = Of(a);
		if (a == null)
		{
			error = "Not signed in.";
			return false;
		}
		if (!loanRecord.Active)
		{
			error = "You don't have a loan.";
			return false;
		}
		amount = Math.Min(Math.Min(amount, loanRecord.owed), a.balance);
		if (amount <= 0)
		{
			error = "Insufficient funds.";
			return false;
		}
		return Repay(a, amount, "VaultLine loan repayment", out error);
	}

	private static bool Repay(NetAccount a, long amount, string memo, out string error)
	{
		LoanRecord loanRecord = Of(a);
		loanRecord.owed -= amount;
		loanRecord.repaid += amount;
		if (!Bank.TryWithdraw(a, amount, memo, out error))
		{
			loanRecord.owed += amount;
			loanRecord.repaid -= amount;
			return false;
		}
		if (!loanRecord.Active)
		{
			loanRecord.owed = 0L;
			if (a == NetAccounts.Current)
			{
				HUDMessages.Show("VaultLine LOAN PAID OFF  //  thanks for banking with us", Mint);
				HUDFeed.Post("LOAN PAID OFF", "VaultLine: you're clear. Borrow again any time you run low.", Mint);
			}
		}
		NetAccounts.MarkChanged();
		Raise(a);
		return true;
	}

	public static long AutoRepay(NetAccount a, long payout, string what)
	{
		LoanRecord loanRecord = Of(a);
		if (a == null || loanRecord == null || !loanRecord.Active || payout <= 0)
		{
			return 0L;
		}
		long num = Math.Min(Math.Min((long)Math.Ceiling((double)payout * 0.25), loanRecord.owed), a.balance);
		if (num <= 0)
		{
			return 0L;
		}
		if (!Repay(a, num, "VaultLine loan // auto-repayment (" + Mathf.RoundToInt(25f) + "% of your " + what + " payout)", out var _))
		{
			return 0L;
		}
		if (a == NetAccounts.Current)
		{
			HUDFeed.Post("LOAN REPAYMENT  -" + Bank.Format(num), loanRecord.Active ? (Bank.Format(loanRecord.owed) + " left on your VaultLine loan") : "Loan paid off", Mint);
		}
		return num;
	}

	private static void OnTransaction(NetAccount a, long amount, string memo)
	{
		if (a != null && a == NetAccounts.Current)
		{
			LoanRecord loanRecord = Of(a);
			if (a.balance >= 1000)
			{
				loanRecord.notified = false;
			}
			else if (amount < 0 && a.balance < 100 && !loanRecord.notified && !loanRecord.Active && (memo == null || !memo.StartsWith("VaultLine loan")))
			{
				loanRecord.notified = true;
				NotifyBroke();
			}
		}
	}

	public static void NotifyBroke()
	{
		string text;
		try
		{
			text = Keybinds.Name(GameAction.Armband);
		}
		catch
		{
			text = "B";
		}
		HUDMessages.Show("Running on empty? VaultLine can front you up to " + Bank.Format(MaxLoan()) + ". Open Bank on your armband (" + text + ").", Mint);
		HUDFeed.Post("VaultLine BANK", "Balance " + Bank.Format((NetAccounts.Current != null) ? NetAccounts.Current.balance : 0) + ". A loan is available in the Bank app.", Mint);
		HUDAudio.Play(HUDAudio.UIClick, 0.6f, 0.8f);
	}

	private static void Raise(NetAccount a)
	{
		try
		{
			Loans.Changed?.Invoke(a);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}
}
