using System;
using System.Collections.Generic;
using System.Globalization;
using Bounties;
using GameHUD;
using UnityEngine;

namespace Devices;

public static class HscDebt
{
	public const int HistoryMax = 60;

	public static readonly Color Cyan = new Color(0.25f, 0.85f, 1f);

	public static event Action<NetAccount, long, DebtSource> Changed;

	public static event Action<NetAccount> Cleared;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		HscDebt.Changed = null;
		HscDebt.Cleared = null;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Hook()
	{
		BountyManager.Paid -= OnBountyPaid;
		BountyManager.Paid += OnBountyPaid;
	}

	private static void OnBountyPaid(BountyDefinition def, long amount)
	{
		NetAccount current = NetAccounts.Current;
		if (current != null && amount > 0)
		{
			WorkPaid(current, amount, DebtSource.Bounty, "Bounty: " + ((def != null) ? def.subjectName : "subject"));
		}
	}

	public static DebtLedger Ledger(NetAccount a)
	{
		if (a == null)
		{
			return null;
		}
		if (a.hscDebt == null)
		{
			a.hscDebt = new DebtLedger();
		}
		DebtLedger hscDebt = a.hscDebt;
		DebtLedger debtLedger = hscDebt;
		if (debtLedger.history == null)
		{
			debtLedger.history = new List<DebtEntry>();
		}
		if (!hscDebt.opened)
		{
			hscDebt.opened = true;
			hscDebt.original = 100000000L;
			hscDebt.owed = 100000000L;
		}
		return hscDebt;
	}

	public static long Owed(NetAccount a)
	{
		if (a != null)
		{
			return Ledger(a).owed;
		}
		return 100000000L;
	}

	public static long Owed()
	{
		return Owed(NetAccounts.Current);
	}

	public static long PaidTotal(NetAccount a)
	{
		if (a != null)
		{
			return Ledger(a).PaidTotal;
		}
		return 0L;
	}

	public static bool IsCleared(NetAccount a)
	{
		if (a != null)
		{
			return Ledger(a).IsCleared;
		}
		return false;
	}

	public static string Percent(float progress)
	{
		float num = progress * 100f;
		if (num > 0f && num < 0.01f)
		{
			return "<0.01%";
		}
		return num.ToString((num < 10f) ? "0.00" : "0.0", CultureInfo.InvariantCulture) + "%";
	}

	public static string SourceName(DebtSource s)
	{
		return s switch
		{
			DebtSource.Bounty => "Bounties", 
			DebtSource.Mission => "Missions & gigs", 
			DebtSource.Casino => "Casino", 
			DebtSource.Direct => "Direct payments", 
			_ => "Casino tab", 
		};
	}

	public static void WorkPaid(NetAccount a, long payout, DebtSource source, string memo)
	{
		if (a == null || payout <= 0)
		{
			return;
		}
		try
		{
			DebtLedger debtLedger = Ledger(a);
			switch (source)
			{
			case DebtSource.Bounty:
				debtLedger.bountiesCounted++;
				break;
			case DebtSource.Mission:
				debtLedger.missionsCounted++;
				break;
			}
			long num = Credit(a, payout, source, memo, save: false);
			if (num > 0)
			{
				HUDFeed.Post("HSC DEBT  -" + Bank.Format(num), Bank.Format(debtLedger.owed) + " left  //  " + Percent(debtLedger.Progress) + " paid off", Cyan);
			}
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		try
		{
			Loans.AutoRepay(a, payout, (source == DebtSource.Bounty) ? "bounty" : "mission");
		}
		catch (Exception exception2)
		{
			Debug.LogException(exception2);
		}
		NetAccounts.MarkChanged();
	}

	public static long Credit(NetAccount a, long amount, DebtSource source, string memo, bool save = true)
	{
		if (a == null || amount <= 0)
		{
			return 0L;
		}
		DebtLedger debtLedger = Ledger(a);
		long num = Math.Min(amount, Math.Max(0L, debtLedger.owed));
		if (num <= 0)
		{
			return 0L;
		}
		debtLedger.owed -= num;
		switch (source)
		{
		case DebtSource.Bounty:
			debtLedger.paidBounties += num;
			break;
		case DebtSource.Mission:
			debtLedger.paidMissions += num;
			break;
		case DebtSource.Casino:
			debtLedger.paidCasino += num;
			break;
		default:
			debtLedger.paidDirect += num;
			break;
		}
		Add(debtLedger, num, source, memo);
		bool num2 = debtLedger.owed <= 0;
		if (num2 && debtLedger.clearedAt == 0L)
		{
			debtLedger.clearedAt = DateTime.Now.Ticks;
		}
		if (save)
		{
			NetAccounts.MarkChanged();
		}
		Raise(a, num, source);
		if (num2)
		{
			OnCleared(a);
		}
		return num;
	}

	public static bool TryPay(NetAccount a, long amount, out string error)
	{
		if (a == null)
		{
			error = "Not signed in.";
			return false;
		}
		DebtLedger debtLedger = Ledger(a);
		if (debtLedger.owed <= 0)
		{
			error = "Your account is clear. Nothing to pay.";
			return false;
		}
		amount = Math.Min(amount, debtLedger.owed);
		if (amount <= 0)
		{
			error = "Enter an amount above $0.";
			return false;
		}
		if (!Bank.TryWithdraw(a, amount, "HSC // reconstruction debt payment", out error))
		{
			return false;
		}
		Credit(a, amount, DebtSource.Direct, "Payment at the HSC front desk");
		return true;
	}

	public static void AddToTab(NetAccount a, long amount, string memo)
	{
		if (a != null && amount > 0)
		{
			DebtLedger debtLedger = Ledger(a);
			debtLedger.owed += amount;
			debtLedger.addedCasinoTab += amount;
			Add(debtLedger, -amount, DebtSource.CasinoTab, memo);
			NetAccounts.MarkChanged();
			Raise(a, -amount, DebtSource.CasinoTab);
		}
	}

	private static void Add(DebtLedger l, long amount, DebtSource source, string memo)
	{
		l.history.Add(new DebtEntry
		{
			time = DateTime.Now.Ticks,
			memo = (memo ?? ""),
			amount = amount,
			source = (int)source,
			owedAfter = l.owed
		});
		if (l.history.Count > 60)
		{
			l.history.RemoveRange(0, l.history.Count - 60);
		}
	}

	private static void Raise(NetAccount a, long amount, DebtSource source)
	{
		try
		{
			HscDebt.Changed?.Invoke(a, amount, source);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	private static void OnCleared(NetAccount a)
	{
		if (a != NetAccounts.Current)
		{
			return;
		}
		HUDMessages.Show("HSC DEBT CLEARED  //  your reconstruction account is paid in full", Cyan);
		HUDFeed.Post("DEBT CLEARED", "HSC reconstruction account: $0 owed. You're free and clear.", Cyan);
		DeviceSounds.Success();
		try
		{
			HscDebt.Cleared?.Invoke(a);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}
}
