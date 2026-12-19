using GameHUD;
using UnityEngine;

namespace Districts;

public sealed class DriverHitZone : MonoBehaviour, IShelteredHitbox, IDamageable
{
	internal DriverBody body;

	internal bool head;

	public Transform Shelter
	{
		get
		{
			if (!(body != null) || !(body.Vehicle != null))
			{
				return null;
			}
			return body.Vehicle.transform;
		}
	}

	public bool IsAlive
	{
		get
		{
			if (body != null)
			{
				return body.IsAlive;
			}
			return false;
		}
	}

	public bool IsHead => head;

	public void TakeDamage(float amount, Vector3 point, Vector3 direction)
	{
		if (body != null)
		{
			body.Hit(amount, point, direction, head);
		}
	}
}
