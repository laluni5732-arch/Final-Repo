using System.Collections.Generic;
using UnityEngine;

namespace Characters;

public static class CharacterRoster
{
	public const string ResourcesFolder = "Characters";

	private static List<CharacterDefinition> _all;

	private static List<CharacterDefinition> _selectable;

	public static IReadOnlyList<CharacterDefinition> All
	{
		get
		{
			if (_all == null)
			{
				_all = new List<CharacterDefinition>(Resources.LoadAll<CharacterDefinition>("Characters"));
				_all.Sort((CharacterDefinition a, CharacterDefinition b) => (a.order == b.order) ? string.CompareOrdinal(a.displayName, b.displayName) : a.order.CompareTo(b.order));
			}
			return _all;
		}
	}

	public static IReadOnlyList<CharacterDefinition> Selectable
	{
		get
		{
			if (_selectable == null)
			{
				_selectable = new List<CharacterDefinition>();
				foreach (CharacterDefinition item in All)
				{
					if (item.selectable)
					{
						_selectable.Add(item);
					}
				}
			}
			return _selectable;
		}
	}

	public static CharacterDefinition Default
	{
		get
		{
			if (Selectable.Count <= 0)
			{
				if (All.Count <= 0)
				{
					return null;
				}
				return All[0];
			}
			return Selectable[0];
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_all = null;
		_selectable = null;
	}

	public static CharacterDefinition Find(string id)
	{
		if (string.IsNullOrEmpty(id))
		{
			return null;
		}
		foreach (CharacterDefinition item in All)
		{
			if (item.Id == id)
			{
				return item;
			}
		}
		return null;
	}

	public static CharacterDefinition Resolve(string id)
	{
		return Find(id) ?? Default;
	}
}
