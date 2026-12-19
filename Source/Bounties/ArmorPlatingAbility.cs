using System.Collections;
using UnityEngine;

namespace Bounties;

[CreateAssetMenu(menuName = "Bounties/Abilities/Armor Plating", fileName = "Armor Plating", order = 12)]
public class ArmorPlatingAbility : BountyAbility
{
	private class State
	{
		public float activeUntil;

		public GameObject bubble;
	}

	[Header("Armor Plating")]
	public float duration = 5f;

	[Range(0f, 1f)]
	[Tooltip("Fraction of damage that still gets through while active.")]
	public float damageTaken = 0.2f;

	[Range(0f, 1f)]
	[Tooltip("Only used once its health is below this fraction.")]
	public float belowHealth = 0.85f;

	private void Reset()
	{
		abilityName = "Iron Hide";
		description = "Under fire it locks its reactive plating for a few seconds and shrugs off most damage. Wait it out, or reposition.";
		cooldown = 16f;
		minRange = 0f;
		maxRange = 60f;
		needsLineOfSight = false;
		chance = 0.8f;
		color = new Color(0.45f, 0.75f, 1f);
	}

	private bool Active(BountyTarget self)
	{
		return Time.time < self.Data<State>(this).activeUntil;
	}

	public override bool CanUse(BountyTarget self)
	{
		if (self.TimeSinceDamaged < 1.2f && self.HealthFraction < belowHealth)
		{
			return !Active(self);
		}
		return false;
	}

	public override IEnumerator Use(BountyTarget self)
	{
		State state = self.Data<State>(this);
		state.activeUntil = Time.time + duration;
		self.Announce(abilityName);
		self.Rig.Play(BountyRig.Move.Roar, 0.7f);
		BountyFX.Sound(BountyFX.Boom, self.ChestPosition, 0.6f, 1.6f);
		BountyFX.Flash(self.ChestPosition, color, 6f, 6f, 0.4f);
		state.bubble = BountyFX.Bubble(self.transform, Vector3.up * self.Height * 0.5f, self.Height * 0.55f, color, duration);
		yield return new WaitForSeconds(0.7f);
	}

	public override float ModifyDamageTaken(BountyTarget self, float amount)
	{
		if (!Active(self))
		{
			return amount;
		}
		return amount * damageTaken;
	}

	public override void Tick(BountyTarget self, float dt)
	{
		if (Active(self))
		{
			self.AddGlow(color * (0.9f + 0.4f * Mathf.Sin(Time.time * 10f)));
		}
	}

	public override string Status(BountyTarget self)
	{
		if (!Active(self))
		{
			return null;
		}
		return abilityName + " active";
	}
}
