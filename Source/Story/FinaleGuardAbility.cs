using System;
using Bounties;
using UnityEngine;

namespace Story;

[CreateAssetMenu(menuName = "Bounties/Abilities/Finale Guard", fileName = "FinaleGuard", order = 18)]
public class FinaleGuardAbility : BountyAbility
{
	private class State
	{
		public bool yielded;
	}

	[Range(0.01f, 0.5f)]
	public float holdAt = 0.08f;

	public override bool IsPassive => true;

	public static event Action<BountyTarget> Yielded;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		FinaleGuardAbility.Yielded = null;
	}

	public static bool HasYielded(BountyTarget t)
	{
		if (t == null || t.Definition == null)
		{
			return false;
		}
		foreach (BountyAbility ability2 in t.Definition.abilities)
		{
			if (ability2 is FinaleGuardAbility ability)
			{
				return t.Data<State>(ability).yielded;
			}
		}
		return false;
	}

	public override float ModifyDamageTaken(BountyTarget self, float amount)
	{
		State state = self.Data<State>(this);
		if (state.yielded)
		{
			return 0f;
		}
		float num = self.MaxHealth * holdAt;
		if (self.Health - amount > num)
		{
			return amount;
		}
		state.yielded = true;
		amount = Mathf.Max(0f, self.Health - num);
		try
		{
			FinaleGuardAbility.Yielded?.Invoke(self);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		return amount;
	}
}
