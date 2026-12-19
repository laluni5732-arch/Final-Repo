using System;
using Bounties;
using UnityEngine;

namespace Story
{
    /// <summary>
    /// The daughter can't be killed in the fight: at <see cref="holdAt"/> of her health she stops fighting
    /// (<see cref="Yielded"/>), and the story takes over (the recognition, then the final choice).
    /// </summary>
    [CreateAssetMenu(menuName = "Bounties/Abilities/Finale Guard", fileName = "FinaleGuard", order = 18)]
    public class FinaleGuardAbility : BountyAbility
    {
        [Range(0.01f, 0.5f)] public float holdAt = 0.08f;

        /// <summary>The boss reached <see cref="holdAt"/> and gave up the fight.</summary>
        public static event Action<BountyTarget> Yielded;

        public override bool IsPassive => true;

        class State { public bool yielded; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Yielded = null;

        public static bool HasYielded(BountyTarget t)
        {
            if (t == null || t.Definition == null) return false;
            foreach (var a in t.Definition.abilities)
                if (a is FinaleGuardAbility g) return t.Data<State>(g).yielded;
            return false;
        }

        public override float ModifyDamageTaken(BountyTarget self, float amount)
        {
            var s = self.Data<State>(this);
            if (s.yielded) return 0f;
            float floor = self.MaxHealth * holdAt;
            if (self.Health - amount > floor) return amount;
            s.yielded = true;
            amount = Mathf.Max(0f, self.Health - floor);
            try { Yielded?.Invoke(self); }
            catch (Exception e) { Debug.LogException(e); }
            return amount;
        }
    }
}
