using System.Collections.Generic;
using Characters;
using UnityEngine;

namespace Progression;

public static class AbilityCatalog
{
	private static List<AbilityUnlock> _all;

	public static IReadOnlyList<AbilityUnlock> All
	{
		get
		{
			if (_all == null)
			{
				Build();
			}
			return _all;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_all = null;
	}

	public static AbilityUnlock Find(string id)
	{
		foreach (AbilityUnlock item in All)
		{
			if (item.id == id)
			{
				return item;
			}
		}
		return null;
	}

	public static AbilityUnlock ForAbility(CharacterAbility ability)
	{
		if (ability == null)
		{
			return null;
		}
		foreach (AbilityUnlock item in All)
		{
			if (item.Ability == ability)
			{
				return item;
			}
		}
		return null;
	}

	public static List<CharacterAbility> UnlockedFor(CharacterDefinition current)
	{
		List<CharacterAbility> list = new List<CharacterAbility>();
		foreach (AbilityUnlock item in All)
		{
			if (PlayerProgress.HasAbility(item.id))
			{
				CharacterAbility ability = item.Ability;
				if (!(ability == null) && (!(current != null) || !(ability == current.activeAbility)))
				{
					list.Add(ability);
				}
			}
		}
		return list;
	}

	private static void Build()
	{
		_all = new List<AbilityUnlock>();
		_all.Add(new AbilityUnlock
		{
			id = "nano-surge",
			cost = 3,
			level = 3,
			source = "Med-tech implant",
			make = () => Make<NanoSurgeAbility>("Nano Surge", "A burst of medical nanites: heals you at once, then you regenerate fast for a few seconds and take less damage.", new Color(0.35f, 1f, 0.6f), 45f, 6f)
		});
		_all.Add(new AbilityUnlock
		{
			id = "adrenaline",
			cost = 3,
			level = 5,
			source = "Combat stims",
			make = delegate
			{
				StatBoostAbility statBoostAbility = Make<StatBoostAbility>("Adrenaline Rush", "Floods your system for a few seconds: faster, harder hitting, quicker reloads and tougher.", new Color(1f, 0.45f, 0.2f), 40f, 8f);
				statBoostAbility.useWithKey = true;
				statBoostAbility.moveSpeed = 1.3f;
				statBoostAbility.damage = 1.2f;
				statBoostAbility.reloadSpeed = 1.35f;
				statBoostAbility.damageTaken = 0.8f;
				statBoostAbility.statusText = "ADRENALINE";
				return statBoostAbility;
			}
		});
		_all.Add(new AbilityUnlock
		{
			id = "shock-pulse",
			cost = 4,
			level = 7,
			source = "Arc-coil implant",
			make = () => Make<ShockPulseAbility>("Shock Pulse", "An EMP shockwave from where you stand: damages everything around you and stuns bounties.", new Color(0.45f, 0.7f, 1f), 35f, 0f)
		});
		int num = 0;
		foreach (CharacterDefinition item in CharacterRoster.All)
		{
			if (!(item == null) && !(item.activeAbility == null) && item.activeAbility.IsActive)
			{
				CharacterDefinition d = item;
				_all.Add(new AbilityUnlock
				{
					id = "signature:" + item.Id,
					cost = 3,
					level = 4 + 2 * num,
					source = item.displayName + "'s signature",
					signatureOf = item,
					make = () => d.activeAbility
				});
				num++;
			}
		}
	}

	private static T Make<T>(string name, string description, Color color, float cooldown, float duration) where T : CharacterAbility
	{
		T val = ScriptableObject.CreateInstance<T>();
		val.name = name;
		val.hideFlags = HideFlags.DontSave;
		val.abilityName = name;
		val.description = description;
		val.color = color;
		val.cooldown = cooldown;
		val.duration = duration;
		return val;
	}
}
