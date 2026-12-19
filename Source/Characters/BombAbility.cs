using System.Collections.Generic;
using Bounties;
using GameHUD;
using UnityEngine;

namespace Characters;

[CreateAssetMenu(menuName = "Characters/Abilities/Bomb", fileName = "Bomb", order = 13)]
public class BombAbility : CharacterAbility
{
	[Header("Throw")]
	public float throwSpeed = 22f;

	public float gravity = 14f;

	[Tooltip("Seconds before it goes off by itself.")]
	public float fuse = 2.5f;

	[Header("Blast")]
	public float radius = 6.5f;

	[Tooltip("Damage at the centre (falls off to half at the edge). Multiplied by the character's damage stat.")]
	public float damage = 140f;

	[Tooltip("Seconds bounties caught in the blast are stunned.")]
	public float stunSeconds = 3f;

	public override bool IsActive => true;

	public override string Details => $"{Mathf.RoundToInt(damage)} damage in {radius:0.#} m, stuns bounties for {stunSeconds:0.#} s";

	private void Reset()
	{
		abilityName = "Bomb";
		cooldown = 20f;
		duration = 0f;
		color = new Color(1f, 0.6f, 0.2f);
	}

	public override void Activate(PlayerCharacter self)
	{
		Camera camera = self.Camera;
		Transform transform = ((camera != null) ? camera.transform : self.transform);
		Vector3 position = transform.position + transform.forward * 0.7f - transform.up * 0.15f;
		Vector3 velocity = transform.forward * throwSpeed + Vector3.up * 3f;
		ThrownBomb.Launch(this, self, position, velocity);
		HUDAudio.Play(HUDAudio.Swing, 0.9f, 0.8f);
	}

	internal void Explode(PlayerCharacter self, Vector3 point)
	{
		BountyFX.Shockwave(point, radius, color, 0.6f);
		BountyFX.Flash(point + Vector3.up * 0.6f, color, 10f, radius * 2.2f, 0.35f);
		BountyFX.Sound(BountyFX.Boom, point, 1f, 1.15f);
		BountyFX.Shake(0.7f, 0.45f, point, radius * 4f);
		float num = ((self != null) ? self.Stats.damage : 1f);
		HashSet<Component> hashSet = new HashSet<Component>();
		Collider[] array = Physics.OverlapSphere(point, radius, -1, QueryTriggerInteraction.Ignore);
		foreach (Collider collider in array)
		{
			IDamageable componentInParent = collider.GetComponentInParent<IDamageable>();
			if (componentInParent != null && componentInParent is Component component && hashSet.Add(component) && componentInParent.IsAlive && (!(self != null) || !component.transform.IsChildOf(self.transform)))
			{
				BountyTarget bountyTarget = component as BountyTarget;
				Vector3 vector = ((bountyTarget != null) ? bountyTarget.ChestPosition : collider.bounds.center);
				float num2 = Vector3.Distance(point, collider.ClosestPoint(point));
				float amount = damage * num * Mathf.Lerp(1f, 0.5f, Mathf.Clamp01(num2 / radius));
				componentInParent.TakeDamage(amount, vector, (vector - point).normalized);
				if (self != null)
				{
					self.ReportDamage(amount, !componentInParent.IsAlive, melee: false);
				}
				if (bountyTarget != null && bountyTarget.IsAlive && stunSeconds > 0f)
				{
					bountyTarget.Stun(stunSeconds);
				}
			}
		}
	}
}
