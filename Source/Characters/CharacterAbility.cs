using UnityEngine;

namespace Characters;

public abstract class CharacterAbility : ScriptableObject
{
	[Header("Shown on the character select screen")]
	public string abilityName = "Ability";

	[TextArea(2, 4)]
	public string description = "";

	public Color color = new Color(0.3f, 0.85f, 1f);

	[Header("Active use (ability key)")]
	[Tooltip("Seconds before it can be used again, counted from when its effect ends.")]
	public float cooldown = 30f;

	[Tooltip("How long its effect lasts once used (0 = instant).")]
	public float duration;

	public virtual bool IsActive => false;

	public virtual string Details => null;

	public string TimingText
	{
		get
		{
			if (!IsActive)
			{
				return null;
			}
			string text = "Cooldown " + Mathf.RoundToInt(cooldown) + " s";
			if (duration > 0f)
			{
				text = text + "  //  lasts " + duration.ToString("0.#") + " s";
			}
			return text;
		}
	}

	public virtual void OnEquip(PlayerCharacter self)
	{
	}

	public virtual void OnUnequip(PlayerCharacter self)
	{
	}

	public virtual void Tick(PlayerCharacter self, float dt)
	{
	}

	public virtual bool CanActivate(PlayerCharacter self, out string reason)
	{
		reason = null;
		return true;
	}

	public virtual void Activate(PlayerCharacter self)
	{
	}

	public virtual void OnEnd(PlayerCharacter self)
	{
	}

	public virtual void ModifyStats(ref CharacterStats stats, PlayerCharacter self, bool running)
	{
	}

	public virtual void OnDamageDealt(PlayerCharacter self, float amount, bool killed, bool melee)
	{
	}

	public virtual string Status(PlayerCharacter self)
	{
		return null;
	}
}
