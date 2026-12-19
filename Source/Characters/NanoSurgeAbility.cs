using Bounties;
using GameHUD;
using UnityEngine;

namespace Characters;

[CreateAssetMenu(menuName = "Characters/Abilities/Nano Surge", fileName = "Nano Surge", order = 14)]
public class NanoSurgeAbility : CharacterAbility
{
	[Header("Nano Surge")]
	[Range(0f, 1f)]
	[Tooltip("Share of max health healed straight away.")]
	public float healFraction = 0.4f;

	[Tooltip("Health regeneration multiplier while it lasts.")]
	public float regenBoost = 4f;

	[Tooltip("Damage taken while it lasts (0.85 = 15% less).")]
	public float damageTaken = 0.85f;

	public override bool IsActive => true;

	public override string Details => $"Heals {Mathf.RoundToInt(healFraction * 100f)}% at once, then {regenBoost:0.#}x regeneration";

	private void Reset()
	{
		abilityName = "Nano Surge";
		cooldown = 45f;
		duration = 6f;
		color = new Color(0.35f, 1f, 0.6f);
	}

	public override bool CanActivate(PlayerCharacter self, out string reason)
	{
		reason = null;
		if (self.Health != null && self.Health.Current >= self.Health.Max - 0.5f)
		{
			reason = "Already at full health";
			return false;
		}
		return true;
	}

	public override void Activate(PlayerCharacter self)
	{
		if (self.Health != null)
		{
			self.Health.Heal(self.Health.Max * healFraction);
		}
		HUDAudio.Play(HUDAudio.HealSound, 0.9f, 1.25f);
		BountyFX.Flash(self.transform.position + Vector3.up, color, 4f, 5f, 0.4f);
	}

	public override void ModifyStats(ref CharacterStats s, PlayerCharacter self, bool running)
	{
		if (running)
		{
			s.healthRegen *= regenBoost;
			s.regenToFull = true;
			s.damageTaken *= damageTaken;
		}
	}

	public override string Status(PlayerCharacter self)
	{
		if (!self.IsRunning(this))
		{
			return null;
		}
		return "REGENERATING";
	}
}
