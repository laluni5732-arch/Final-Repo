using GameHUD;
using UnityEngine;

namespace Districts;

public class PedestrianTag : MonoBehaviour, IDamageable
{
	internal object ped;

	public bool IsAlive
	{
		get
		{
			if (ped is IDamageable damageable)
			{
				return damageable.IsAlive;
			}
			return false;
		}
	}

	public void TakeDamage(float amount, Vector3 point, Vector3 direction)
	{
		if (ped is IDamageable { IsAlive: not false } damageable)
		{
			damageable.TakeDamage(amount, point, direction);
		}
		else if (amount > 0f)
		{
			BloodFX.Spray(point, direction, 0.35f);
		}
	}
}
