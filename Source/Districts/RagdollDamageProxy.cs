using Bounties;
using GameHUD;
using UnityEngine;

namespace Districts;

public sealed class RagdollDamageProxy : MonoBehaviour, IDamageable
{
	public BountyTarget target;

	public bool IsAlive
	{
		get
		{
			if (target != null)
			{
				return target.IsAlive;
			}
			return false;
		}
	}

	public void TakeDamage(float amount, Vector3 point, Vector3 direction)
	{
		if (target != null)
		{
			target.TakeDamage(amount, point, direction);
		}
		else if (amount > 0f)
		{
			BloodFX.Spray(point, direction, 0.3f);
		}
	}
}
