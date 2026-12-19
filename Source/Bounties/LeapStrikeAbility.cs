using System.Collections;
using UnityEngine;

namespace Bounties;

[CreateAssetMenu(menuName = "Bounties/Abilities/Leap Strike", fileName = "Leap Strike", order = 14)]
public class LeapStrikeAbility : BountyAbility
{
	[Header("Leap Strike")]
	public float crouchTime = 0.45f;

	public float flightTime = 0.85f;

	public float apexHeight = 4.5f;

	[Tooltip("How far ahead of the player it aims (0 = where they are now, 1 = where they'll be on landing).")]
	[Range(0f, 1f)]
	public float lead = 0.5f;

	public float radius = 3.8f;

	public float damage = 26f;

	public float knockback = 9f;

	public float lift = 4f;

	private void Reset()
	{
		abilityName = "Pounce";
		description = "Crouches, then leaps high across the street and lands where you're heading. Keep moving sideways.";
		cooldown = 8f;
		firstUseDelay = 0.6f;
		minRange = 6f;
		maxRange = 20f;
		chance = 0.65f;
		color = new Color(0.55f, 1f, 0.3f);
	}

	public override IEnumerator Use(BountyTarget self)
	{
		self.Announce(abilityName);
		self.Rig.Play(BountyRig.Move.Crouch, crouchTime + 0.08f);
		for (float t = 0f; t < crouchTime; t += Time.deltaTime)
		{
			self.FacePlayer(400f);
			yield return null;
		}
		Vector3 start = self.transform.position;
		Vector3 target = self.PlayerPosition + Vector3.ProjectOnPlane(self.PlayerVelocity, Vector3.up) * flightTime * lead;
		Vector3 vector = target - start;
		vector.y = 0f;
		if (vector.magnitude > maxRange + 4f)
		{
			target = start + vector.normalized * (maxRange + 4f) + Vector3.up * (target.y - start.y);
		}
		BountyFX.Sound(BountyFX.Whoosh, self.ChestPosition, 1f, 0.7f);
		self.Airborne = true;
		self.Rig.Play(BountyRig.Move.Leap, flightTime);
		for (float t = 0f; t < flightTime; t += Time.deltaTime)
		{
			float num = Mathf.Clamp01(t / flightTime);
			Vector3 vector2 = Vector3.Lerp(start, target, num) + Vector3.up * (4f * apexHeight * num * (1f - num));
			self.MoveBy(vector2 - self.transform.position);
			self.Face(target - start, 720f);
			yield return null;
		}
		self.MoveBy(Vector3.down * 0.6f);
		self.Airborne = false;
		Vector3 position = self.transform.position;
		self.Rig.Play(BountyRig.Move.Slam, 0.6f, 0.05f);
		BountyFX.Shockwave(position, radius, color);
		BountyFX.Flash(position + Vector3.up * 0.5f, color, 6f, radius * 2f, 0.3f);
		BountyFX.Sound(BountyFX.Boom, position, 1f, 1.2f);
		BountyFX.Shake(0.8f, 0.5f, position, radius * 4f);
		self.DamagePlayerInRadius(position, radius, damage, knockback, lift);
		yield return new WaitForSeconds(0.6f);
	}
}
