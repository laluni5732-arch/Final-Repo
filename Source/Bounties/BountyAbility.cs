using System.Collections;
using UnityEngine;

namespace Bounties;

public abstract class BountyAbility : ScriptableObject
{
	[Header("Shown on the HSC case file")]
	public string abilityName = "Ability";

	[TextArea(2, 4)]
	public string description = "";

	public Color color = new Color(1f, 0.3f, 0.36f);

	[Header("When it is used")]
	[Tooltip("Seconds before it can be used again.")]
	public float cooldown = 10f;

	[Tooltip("Seconds after the fight starts before the first use.")]
	public float firstUseDelay = 2f;

	[Tooltip("Only used when the player is between these distances (metres).")]
	public float minRange;

	public float maxRange = 12f;

	public bool needsLineOfSight = true;

	[Range(0f, 1f)]
	[Tooltip("Chance to use it when it is ready and in range (checked a few times a second).")]
	public float chance = 0.6f;

	public virtual bool IsPassive => false;

	public virtual bool CanUse(BountyTarget self)
	{
		return true;
	}

	public virtual IEnumerator Use(BountyTarget self)
	{
		yield break;
	}

	public virtual void OnSpawned(BountyTarget self)
	{
	}

	public virtual void Tick(BountyTarget self, float dt)
	{
	}

	public virtual float ModifyDamageTaken(BountyTarget self, float amount)
	{
		return amount;
	}

	public virtual float SpeedMultiplier(BountyTarget self)
	{
		return 1f;
	}

	public virtual float DamageMultiplier(BountyTarget self)
	{
		return 1f;
	}

	public virtual string Status(BountyTarget self)
	{
		return null;
	}
}
