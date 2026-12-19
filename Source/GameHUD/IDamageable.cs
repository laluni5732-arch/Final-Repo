using UnityEngine;

namespace GameHUD;

public interface IDamageable
{
	bool IsAlive { get; }

	void TakeDamage(float amount, Vector3 point, Vector3 direction);
}
