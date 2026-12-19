using System.Collections.Generic;
using UnityEngine;

namespace Characters;

[CreateAssetMenu(menuName = "Characters/Character", fileName = "New Character", order = 0)]
public class CharacterDefinition : ScriptableObject
{
	[Header("Identity (select screen)")]
	[Tooltip("Id used in save games. Leave empty to use the asset name. Don't change it once people have saves with this character.")]
	public string characterId = "";

	public string displayName = "New Hunter";

	[Tooltip("Shown under the name, e.g. \"The Night Countess\".")]
	public string title = "";

	[Tooltip("One or two words for the play style, e.g. TANK, STEALTH, SUSTAIN.")]
	public string role = "ALL-ROUNDER";

	[TextArea(3, 8)]
	public string bio = "";

	[Tooltip("Colour of the character's highlights on the select screen and HUD.")]
	public Color accent = new Color(0.2f, 0.95f, 0.88f);

	[Tooltip("Lower numbers are listed first. The first character is the default.")]
	public int order;

	[Tooltip("Untick to hide it from the select screen (saves that use it still work).")]
	public bool selectable = true;

	[Header("Model")]
	[Tooltip("The character model (FBX or prefab). Humanoid rigs such as Mixamo characters work best.")]
	public GameObject model;

	[Tooltip("The model is scaled to this height, in metres.")]
	public float height = 1.8f;

	[Tooltip("Extra rotation (degrees) if the model doesn't face forward (+Z).")]
	public float modelYaw;

	[Tooltip("First-person camera height in metres (a normal hunter: 1.65). Small characters see the world from lower down.")]
	public float eyeHeight = 1.65f;

	[Tooltip("Optional portrait for the select screen. Empty = rendered from the model.")]
	public Texture2D portrait;

	[Header("Base stats (1 = normal)")]
	[Tooltip("Hit points. A normal hunter has 100.")]
	public float maxHealth = 100f;

	public float moveSpeed = 1f;

	public float jumpHeight = 1f;

	[Tooltip("Damage of every weapon.")]
	public float damage = 1f;

	[Tooltip("Damage taken (0.8 = 20% less).")]
	public float damageTaken = 1f;

	public float healthRegen = 1f;

	[Header("Abilities")]
	[Tooltip("Used with the ability key (G). Leave empty for none.")]
	public CharacterAbility activeAbility;

	[Tooltip("Always on.")]
	public List<CharacterAbility> passiveAbilities = new List<CharacterAbility>();

	public string Id
	{
		get
		{
			if (!string.IsNullOrEmpty(characterId))
			{
				return characterId;
			}
			return base.name;
		}
	}

	public CharacterStats BaseStats
	{
		get
		{
			CharacterStats normal = CharacterStats.Normal;
			normal.maxHealth = maxHealth;
			normal.moveSpeed = moveSpeed;
			normal.jumpHeight = jumpHeight;
			normal.damage = damage;
			normal.damageTaken = damageTaken;
			normal.healthRegen = healthRegen;
			return normal;
		}
	}

	public CharacterStats PassiveStats
	{
		get
		{
			CharacterStats stats = BaseStats;
			foreach (CharacterAbility passiveAbility in passiveAbilities)
			{
				if (passiveAbility != null)
				{
					passiveAbility.ModifyStats(ref stats, null, running: false);
				}
			}
			return stats;
		}
	}

	public IEnumerable<CharacterAbility> AllAbilities
	{
		get
		{
			if (activeAbility != null)
			{
				yield return activeAbility;
			}
			foreach (CharacterAbility passiveAbility in passiveAbilities)
			{
				if (passiveAbility != null)
				{
					yield return passiveAbility;
				}
			}
		}
	}

	private void OnValidate()
	{
		maxHealth = Mathf.Max(1f, maxHealth);
		height = Mathf.Max(0.3f, height);
		eyeHeight = Mathf.Clamp(eyeHeight, 0.8f, 1.75f);
		moveSpeed = Mathf.Max(0.1f, moveSpeed);
		jumpHeight = Mathf.Max(0f, jumpHeight);
		damage = Mathf.Max(0f, damage);
		damageTaken = Mathf.Max(0f, damageTaken);
		healthRegen = Mathf.Max(0f, healthRegen);
		if (activeAbility != null && !activeAbility.IsActive)
		{
			Debug.LogWarning("[Characters] " + base.name + ": '" + activeAbility.name + "' is a passive ability; put it in Passive Abilities instead.", this);
		}
	}
}
