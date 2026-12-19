using UnityEngine;

namespace Bounties;

public interface IBountyHunter
{
	bool Targetable { get; }

	bool Alive { get; }

	float Noticeability { get; }

	Transform Root { get; }

	Vector3 EyePosition { get; }

	Vector3 Velocity { get; }

	bool TakeHit(float damage, Vector3 point, Vector3 knockback);
}
