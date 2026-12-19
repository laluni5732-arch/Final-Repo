using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameHUD;

public static class SideQuests
{
	private static readonly List<SideQuest> _all = new List<SideQuest>();

	public static IReadOnlyList<SideQuest> All => _all;

	public static SideQuest Tracked
	{
		get
		{
			SideQuest sideQuest = null;
			foreach (SideQuest item in _all)
			{
				if (item.Active && (sideQuest == null || item.Priority > sideQuest.Priority))
				{
					sideQuest = item;
				}
			}
			return sideQuest;
		}
	}

	public static event Action<SideQuest, string> Changed;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_all.Clear();
		SideQuests.Changed = null;
	}

	public static void Register(SideQuest q)
	{
		if (q != null && !_all.Contains(q))
		{
			_all.Add(q);
		}
	}

	public static void Unregister(SideQuest q)
	{
		_all.Remove(q);
	}

	public static void Notify(SideQuest q, string what)
	{
		try
		{
			SideQuests.Changed?.Invoke(q, what);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}
}
