using System.Collections.Generic;
using Bounties;
using GameHUD;
using UnityEngine;

namespace Characters;

[CreateAssetMenu(menuName = "Characters/Abilities/Shock Pulse", fileName = "Shock Pulse", order = 15)]
public class ShockPulseAbility : CharacterAbility
{
	[Header("Shock Pulse")]
	public float radius = 9f;

	[Tooltip("Damage at the centre (half at the edge). Multiplied by the character's damage stat.")]
	public float damage = 80f;

	[Tooltip("Seconds bounties caught in it are stunned.")]
	public float stunSeconds = 3.5f;

	public override bool IsActive => true;

	public override string Details => $"{Mathf.RoundToInt(damage)} damage in {radius:0.#} m around you, stuns bounties for {stunSeconds:0.#} s";

	private void Reset()
	{
		abilityName = "Shock Pulse";
		cooldown = 35f;
		duration = 0f;
		color = new Color(0.45f, 0.7f, 1f);
	}

	public override void Activate(PlayerCharacter self)
	{
		Vector3 vector = self.transform.position + Vector3.up * 0.9f;
		BountyFX.Shockwave(self.transform.position + Vector3.up * 0.1f, radius, color);
		BountyFX.Flash(vector, color, 9f, radius * 1.8f, 0.3f);
		BountyFX.Sound(BountyFX.Boom, vector, 0.8f, 1.6f);
		BountyFX.Shake(0.35f, 0.3f, vector, radius * 3f);
		float num = self.Stats.damage;
		HashSet<Component> hashSet = new HashSet<Component>();
		Collider[] array = Physics.OverlapSphere(vector, radius, -1, QueryTriggerInteraction.Ignore);
		foreach (Collider collider in array)
		{
			IDamageable componentInParent = collider.GetComponentInParent<IDamageable>();
			if (componentInParent != null && componentInParent is Component component && hashSet.Add(component) && componentInParent.IsAlive && !component.transform.IsChildOf(self.transform))
			{
				BountyTarget bountyTarget = component as BountyTarget;
				Vector3 vector2 = ((bountyTarget != null) ? bountyTarget.ChestPosition : collider.bounds.center);
				float num2 = Vector3.Distance(vector, collider.ClosestPoint(vector));
				float amount = damage * num * Mathf.Lerp(1f, 0.5f, Mathf.Clamp01(num2 / radius));
				componentInParent.TakeDamage(amount, vector2, (vector2 - vector).normalized);
				self.ReportDamage(amount, !componentInParent.IsAlive, melee: false);
				if (bountyTarget != null && bountyTarget.IsAlive && stunSeconds > 0f)
				{
					bountyTarget.Stun(stunSeconds);
				}
			}
		}
	}
}
