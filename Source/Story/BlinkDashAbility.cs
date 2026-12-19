using System.Collections;
using Bounties;
using UnityEngine;

namespace Story;

[CreateAssetMenu(menuName = "Bounties/Abilities/Blink Dash", fileName = "BlinkDash", order = 17)]
public class BlinkDashAbility : BountyAbility
{
	[Header("Blink Dash")]
	public float windUp = 0.3f;

	public float distance = 7f;

	public float dashTime = 0.18f;

	public float strikeRange = 2.4f;

	public float damage = 16f;

	public float knockback = 7f;

	public override IEnumerator Use(BountyTarget self)
	{
		self.Announce(abilityName);
		self.Rig.Play(BountyRig.Move.Crouch, windUp + dashTime + 0.5f, 0.4f);
		for (float t = 0f; t < windUp; t += Time.deltaTime)
		{
			self.FacePlayer(720f);
			self.AddGlow(color * (t / windUp) * 2f);
			yield return null;
		}
		Vector3 vector = self.PlayerPosition - self.transform.position;
		vector.y = 0f;
		Vector3 vector2 = Vector3.Cross(Vector3.up, (vector.sqrMagnitude > 0.01f) ? vector.normalized : self.transform.forward) * ((Random.value < 0.5f) ? (-1f) : 1f);
		Vector3 vector3 = self.PlayerPosition + vector2 * 2.6f + ((vector.sqrMagnitude > 0.01f) ? vector.normalized : Vector3.zero) * 1.2f;
		Vector3 path = vector3 - self.transform.position;
		path.y = 0f;
		if (path.magnitude > distance)
		{
			path = path.normalized * distance;
		}
		BountyFX.Flash(self.ChestPosition, color, 6f, 6f, 0.2f);
		BountyFX.Sound(BountyFX.Whoosh, self.ChestPosition, 0.9f, 1.4f);
		for (int i = 0; i < 6; i++)
		{
			self.MoveBy(path / 6f);
			self.AddGlow(color * 3f);
			yield return new WaitForSeconds(dashTime / 6f);
		}
		BountyFX.Flash(self.ChestPosition, color, 6f, 6f, 0.2f);
		self.FacePlayer(5000f);
		if (Vector3.Distance(self.transform.position, self.PlayerPosition) <= strikeRange)
		{
			self.Rig.Play(BountyRig.Move.Swipe, 0.5f, 0.45f);
			yield return new WaitForSeconds(0.2f);
			if (Vector3.Distance(self.transform.position, self.PlayerPosition) <= strikeRange + 0.4f)
			{
				Vector3 vector4 = self.PlayerPosition - self.transform.position;
				vector4.y = 0f;
				self.DamagePlayer(damage, vector4.normalized * knockback + Vector3.up * 2f);
				BountyFX.Sound(BountyFX.Thud, self.PlayerChest, 0.9f, 1.2f);
			}
			yield return new WaitForSeconds(0.3f);
		}
		else
		{
			yield return new WaitForSeconds(0.25f);
		}
	}
}
