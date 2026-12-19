using System;
using System.Collections.Generic;
using UnityEngine;

namespace Devices;

[Serializable]
public class DebtLedger
{
	public bool opened;

	public long original;

	public long owed;

	public long paidBounties;

	public long paidMissions;

	public long paidCasino;

	public long paidDirect;

	public long addedCasinoTab;

	public int bountiesCounted;

	public int missionsCounted;

	public long clearedAt;

	public List<DebtEntry> history = new List<DebtEntry>();

	public long PaidTotal => paidBounties + paidMissions + paidCasino + paidDirect;

	public long TotalOwedEver => original + addedCasinoTab;

	public float Progress
	{
		get
		{
			if (TotalOwedEver > 0)
			{
				return Mathf.Clamp01((float)((double)(TotalOwedEver - owed) / (double)TotalOwedEver));
			}
			return 1f;
		}
	}

	public bool IsCleared
	{
		get
		{
			if (opened)
			{
				return owed <= 0;
			}
			return false;
		}
	}
}
