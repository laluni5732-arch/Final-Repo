using System;
using System.Collections.Generic;
using Devices;
using UnityEngine;

namespace Coop;

public static class RecentHunters
{
	[Serializable]
	private class Store
	{
		public List<RecentHunter> items = new List<RecentHunter>();
	}

	private const string Key = "coop.recent";

	private const int Max = 24;

	public static List<RecentHunter> Load()
	{
		NetAccount current = NetAccounts.Current;
		if (current == null)
		{
			return new List<RecentHunter>();
		}
		try
		{
			string text = current.Get("coop.recent");
			return (string.IsNullOrEmpty(text) ? null : JsonUtility.FromJson<Store>(text))?.items ?? new List<RecentHunter>();
		}
		catch
		{
			return new List<RecentHunter>();
		}
	}

	public static void Remember(CoopProfile p)
	{
		NetAccount current = NetAccounts.Current;
		if (current != null && (p.SignedIn || p.steamId != 0L))
		{
			List<RecentHunter> list = Load();
			list.RemoveAll((RecentHunter h) => (p.SignedIn && h.hscId == p.hscId) || (p.steamId != 0L && h.steamId == p.steamId));
			list.Insert(0, new RecentHunter
			{
				hscId = p.hscId,
				handle = p.DisplayName,
				steamName = p.steamName,
				steamId = p.steamId,
				lastSeen = DateTime.Now.Ticks
			});
			if (list.Count > 24)
			{
				list.RemoveRange(24, list.Count - 24);
			}
			current.Set("coop.recent", JsonUtility.ToJson(new Store
			{
				items = list
			}));
			NetAccounts.MarkChanged();
		}
	}
}
