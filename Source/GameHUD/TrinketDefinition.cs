using System.Collections.Generic;
using System.Text;
using Characters;
using UnityEngine;

namespace GameHUD;

[CreateAssetMenu(menuName = "Game HUD/Trinket", fileName = "New Trinket", order = 4)]
public class TrinketDefinition : ItemDefinition
{
	[Header("Bonuses while equipped")]
	[Tooltip("Extra max health (a normal hunter has 100).")]
	public float maxHealth;

	[Tooltip("Health regained every second, all the time (also straight after a hit), up to full.")]
	public float healthPerSecond;

	[Tooltip("Walk / run speed, percent (8 = 8% faster).")]
	public float moveSpeedPercent;

	[Tooltip("Damage you take, percent less (10 = 10% less).")]
	public float damageResistPercent;

	[Tooltip("Damage of every weapon, percent more.")]
	public float weaponDamagePercent;

	[Tooltip("Melee damage, percent more (on top of weapon damage).")]
	public float meleeDamagePercent;

	[Tooltip("Reload speed, percent faster.")]
	public float reloadSpeedPercent;

	[Tooltip("Bounty payouts, percent more.")]
	public float payoutPercent;

	[Tooltip("Shop and dealership prices, percent off.")]
	public float discountPercent;

	[Tooltip("Jump height, percent higher.")]
	public float jumpPercent;

	[Header("Shield")]
	[Tooltip("A shield that takes this much damage before your health does (the Chip of Defense: 20).")]
	public float shieldAbsorb;

	[Tooltip("Seconds after the shield last took a hit before it's full again.")]
	public float shieldRecharge = 10f;

	private static readonly List<string> Lines = new List<string>();

	private static readonly HashSet<TrinketDefinition> Seen = new HashSet<TrinketDefinition>();

	private static readonly List<TrinketDefinition> Scratch = new List<TrinketDefinition>();

	public override ItemCategory Category => ItemCategory.Trinket;

	public void Apply(ref CharacterStats s)
	{
		s.maxHealth += maxHealth;
		s.regenTrickle += healthPerSecond;
		s.moveSpeed *= 1f + moveSpeedPercent / 100f;
		s.damageTaken *= Mathf.Max(0.05f, 1f - damageResistPercent / 100f);
		s.damage *= 1f + weaponDamagePercent / 100f;
		s.meleeDamage *= 1f + meleeDamagePercent / 100f;
		s.reloadSpeed *= 1f + reloadSpeedPercent / 100f;
		s.payout *= 1f + payoutPercent / 100f;
		s.prices *= Mathf.Max(0.1f, 1f - discountPercent / 100f);
		s.jumpHeight *= 1f + jumpPercent / 100f;
	}

	public void Describe(List<string> lines)
	{
		if (maxHealth != 0f)
		{
			lines.Add(Signed(maxHealth) + " max health");
		}
		if (healthPerSecond != 0f)
		{
			lines.Add(Signed(healthPerSecond) + " health / second");
		}
		if (moveSpeedPercent != 0f)
		{
			lines.Add(Signed(moveSpeedPercent) + "% move speed");
		}
		if (damageResistPercent != 0f)
		{
			lines.Add(Signed(0f - damageResistPercent) + "% damage taken");
		}
		if (weaponDamagePercent != 0f)
		{
			lines.Add(Signed(weaponDamagePercent) + "% weapon damage");
		}
		if (meleeDamagePercent != 0f)
		{
			lines.Add(Signed(meleeDamagePercent) + "% melee damage");
		}
		if (reloadSpeedPercent != 0f)
		{
			lines.Add(Signed(reloadSpeedPercent) + "% reload speed");
		}
		if (payoutPercent != 0f)
		{
			lines.Add(Signed(payoutPercent) + "% bounty payouts");
		}
		if (discountPercent != 0f)
		{
			lines.Add(Signed(0f - discountPercent) + "% shop prices");
		}
		if (jumpPercent != 0f)
		{
			lines.Add(Signed(jumpPercent) + "% jump height");
		}
		if (shieldAbsorb > 0f)
		{
			lines.Add("Shield: absorbs " + Signed(shieldAbsorb).TrimStart('+') + " damage, recharges in " + Signed(shieldRecharge).TrimStart('+') + " s");
		}
	}

	private static string Signed(float v)
	{
		return ((v > 0f) ? "+" : "") + (Mathf.Approximately(v, Mathf.Round(v)) ? Mathf.RoundToInt(v).ToString() : v.ToString("0.#"));
	}

	public override void AppendStats(StringBuilder sb)
	{
		Lines.Clear();
		Describe(Lines);
		foreach (string line in Lines)
		{
			sb.Append(line).Append('\n');
		}
		sb.Append("Equip in a TRINKETS slot\n");
	}

	protected override void OnValidate()
	{
		maxStack = 1;
		category = ItemCategory.Trinket;
	}

	public static void Equipped(List<TrinketDefinition> into)
	{
		into.Clear();
		PlayerInventory local = PlayerInventory.Local;
		if (local == null || local.Trinkets == null)
		{
			return;
		}
		Seen.Clear();
		for (int i = 0; i < local.Trinkets.Size; i++)
		{
			if (local.Trinkets[i]?.Item is TrinketDefinition item && Seen.Add(item))
			{
				into.Add(item);
			}
		}
	}

	private static void ApplyEquipped(ref CharacterStats stats, PlayerCharacter self)
	{
		if (self == null || self != PlayerCharacter.Local)
		{
			return;
		}
		Equipped(Scratch);
		foreach (TrinketDefinition item in Scratch)
		{
			item.Apply(ref stats);
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Install()
	{
		PlayerCharacter.ExtraStats -= ApplyEquipped;
		PlayerCharacter.ExtraStats += ApplyEquipped;
	}
}
