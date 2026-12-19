using System.Collections;
using UnityEngine;

namespace Bounties;

[CreateAssetMenu(menuName = "Bounties/Abilities/Blaster", fileName = "Blaster", order = 16)]
public class BlasterAbility : BountyAbility
{
	[Header("Blaster")]
	public float windUp = 0.35f;

	public int shots = 3;

	public float interval = 0.2f;

	public float boltSpeed = 42f;

	[Tooltip("Random aim error, degrees.")]
	public float spread = 3.5f;

	public float damage = 7f;

	[Tooltip("Shout the ability's name on the HUD when it's used (bosses).")]
	public bool announce;

	[Tooltip("How the shooter moves: Spit = a raised hand, Attack = a swing.")]
	public BountyRig.Move move = BountyRig.Move.Spit;

	private void Reset()
	{
		abilityName = "Blaster";
		description = "Fires a burst of energy bolts.";
		cooldown = 2.6f;
		firstUseDelay = 0.8f;
		minRange = 2.5f;
		maxRange = 34f;
		chance = 0.85f;
		color = new Color(1f, 0.35f, 0.25f);
	}

	public override IEnumerator Use(BountyTarget self)
	{
		if (announce)
		{
			self.Announce(abilityName);
		}
		float num = windUp + (float)shots * interval + 0.15f;
		self.Rig.Play(move, num, windUp / num);
		for (float t = 0f; t < windUp; t += Time.deltaTime)
		{
			self.FacePlayer(540f);
			yield return null;
		}
		for (int i = 0; i < shots; i++)
		{
			self.FacePlayer(900f);
			Vector3 vector = self.ChestPosition + self.transform.forward * (self.Radius + 0.3f) + Vector3.up * 0.15f;
			Vector3 playerChest = self.PlayerChest;
			float num2 = Vector3.Distance(vector, playerChest) / Mathf.Max(1f, boltSpeed);
			playerChest += self.PlayerVelocity * num2 * 0.5f;
			Vector3 vector2 = Quaternion.Euler(Random.Range(0f - spread, spread), Random.Range(0f - spread, spread), 0f) * (playerChest - vector).normalized;
			BountyProjectile bountyProjectile = BountyProjectile.Launch(vector, vector2 * boltSpeed, self.transform, color);
			bountyProjectile.damage = damage * self.DamageMultiplier * BossLevel.DamageDealt(self.Definition, BossLevel.LevelOf(self.Target));
			bountyProjectile.gravity = 0f;
			bountyProjectile.puddleDuration = 0f;
			BountyFX.Sound(BountyFX.Spit, vector, 0.6f, Random.Range(1.6f, 2f));
			yield return new WaitForSeconds(interval);
		}
		yield return new WaitForSeconds(0.15f);
	}
}
