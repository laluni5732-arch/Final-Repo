using System;

namespace Characters;

[Serializable]
public struct CharacterStats
{
	public float maxHealth;

	public float moveSpeed;

	public float jumpHeight;

	public float damage;

	public float meleeDamage;

	public float reloadSpeed;

	public float damageTaken;

	public float knockback;

	public float healthRegen;

	public bool regenToFull;

	public float regenTrickle;

	public bool fallDamage;

	public float noticeDistance;

	public float payout;

	public bool hidden;

	public float abilityCooldown;

	public float prices;

	public static CharacterStats Normal => new CharacterStats
	{
		maxHealth = 100f,
		moveSpeed = 1f,
		jumpHeight = 1f,
		damage = 1f,
		meleeDamage = 1f,
		reloadSpeed = 1f,
		damageTaken = 1f,
		knockback = 1f,
		healthRegen = 1f,
		fallDamage = true,
		noticeDistance = 1f,
		payout = 1f,
		abilityCooldown = 1f,
		prices = 1f
	};
}
