using GameHUD;
using UnityEngine;

namespace Characters;

[CreateAssetMenu(menuName = "Characters/Abilities/Life Steal", fileName = "Life Steal", order = 11)]
public class LifestealAbility : CharacterAbility
{
	private class State
	{
		public float healed;

		public float lastFx;
	}

	[Header("Life Steal")]
	[Range(0f, 1f)]
	[Tooltip("Share of the damage you deal that heals you (0.1 = 10%).")]
	public float share = 0.1f;

	[Range(0f, 1f)]
	[Tooltip("Share while the character's active ability is on (e.g. a frenzy).")]
	public float shareWhileActive = 0.3f;

	[Tooltip("Most health one hit can give back.")]
	public float maxPerHit = 25f;

	public override string Details => $"{Mathf.RoundToInt(share * 100f)}% of damage dealt" + ((shareWhileActive > share) ? $", {Mathf.RoundToInt(shareWhileActive * 100f)}% while your active ability is on" : "");

	public override void OnDamageDealt(PlayerCharacter self, float amount, bool killed, bool melee)
	{
		if (self.Health == null || !self.Health.IsAlive)
		{
			return;
		}
		float num = (self.ActiveRunning ? shareWhileActive : share);
		float num2 = self.Health.Heal(Mathf.Min(maxPerHit, amount * num));
		if (!(num2 <= 0f))
		{
			State state = self.Data<State>(this);
			state.healed += num2;
			if (Time.time - state.lastFx > 0.4f)
			{
				state.lastFx = Time.time;
				HUDAudio.Play(HUDAudio.HealSound, 0.25f, 1.6f);
			}
		}
	}
}
