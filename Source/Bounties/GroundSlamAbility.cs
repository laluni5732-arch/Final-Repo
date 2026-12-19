using System.Collections;
using UnityEngine;

namespace Bounties;

[CreateAssetMenu(menuName = "Bounties/Abilities/Ground Slam", fileName = "Ground Slam", order = 10)]
public class GroundSlamAbility : BountyAbility
{
	[Header("Ground Slam")]
	public float windUp = 0.75f;

	public float radius = 6f;

	public float damage = 30f;

	public float knockback = 11f;

	public float lift = 5f;

	public float recovery = 0.7f;

	private void Reset()
	{
		abilityName = "Ground Slam";
		description = "Smashes the ground with both fists. The shockwave hurts and throws back everything within a few metres.";
		cooldown = 9f;
		firstUseDelay = 1.5f;
		minRange = 0f;
		maxRange = 5.5f;
		chance = 0.7f;
		color = new Color(1f, 0.55f, 0.2f);
	}

	public override IEnumerator Use(BountyTarget self)
	{
		self.Announce(abilityName);
		float num = windUp + 0.25f + recovery;
		self.Rig.Play(BountyRig.Move.Slam, num, windUp / num);
		BountyFX.Sound(BountyFX.Roar, self.HeadPosition, 0.7f, 1.15f);
		for (float t = 0f; t < windUp; t += Time.deltaTime)
		{
			self.FacePlayer(200f);
			self.AddGlow(color * (t / windUp) * 1.5f);
			yield return null;
		}
		Vector3 vector = self.transform.position + self.transform.forward * self.Radius * 1.4f;
		BountyFX.Shockwave(vector, radius, color);
		BountyFX.Flash(vector + Vector3.up * 0.6f, color, 8f, radius * 1.8f, 0.3f);
		BountyFX.Sound(BountyFX.Boom, vector, 1f, Random.Range(0.85f, 1f));
		BountyFX.Shake(0.9f, 0.6f, vector, radius * 4f);
		self.DamagePlayerInRadius(vector, radius, damage, knockback, lift);
		yield return new WaitForSeconds(0.25f + recovery);
	}
}
