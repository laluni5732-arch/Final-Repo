using System.Collections.Generic;
using UnityEngine;

namespace GameHUD
{
    /// <summary>
    /// The shield some trinkets give (<see cref="TrinketDefinition.shieldAbsorb"/>, e.g. the Chip of Defense: 20 points,
    /// full again 10 seconds after its last hit). It soaks up damage to the local player before their health does.
    /// The health bar shows how much is left.
    /// </summary>
    public static class TrinketShield
    {
        /// <summary>The biggest shield among the equipped trinkets (0 = none).</summary>
        public static float Capacity { get; private set; }
        public static float Points { get; private set; }
        static float _recharge = 10f, _lastHit = -999f, _nextScan;
        static readonly List<TrinketDefinition> Scratch = new List<TrinketDefinition>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Capacity = Points = 0f;
            _recharge = 10f;
            _lastHit = -999f;
            _nextScan = 0f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            PlayerHealth.DamageFilter -= Filter;
            PlayerHealth.DamageFilter += Filter;
        }

        static void Scan()
        {
            if (Time.unscaledTime < _nextScan) return;
            _nextScan = Time.unscaledTime + 0.5f;
            TrinketDefinition.Equipped(Scratch);
            float cap = 0f, rec = 10f;
            foreach (var t in Scratch)
                if (t != null && t.shieldAbsorb > cap) { cap = t.shieldAbsorb; rec = Mathf.Max(0.5f, t.shieldRecharge); }
            if (cap > Capacity) Points = Mathf.Min(cap, Points + (cap - Capacity));   // a new shield comes up charged
            Capacity = cap;
            _recharge = rec;
            Points = Mathf.Min(Points, Capacity);
        }

        /// <summary>Keeps the shield up to date (the health bar calls this every frame through <see cref="Points"/>).</summary>
        public static void Tick()
        {
            Scan();
            if (Capacity > 0f && Points < Capacity && Time.time - _lastHit >= _recharge) Points = Capacity;
        }

        static float Filter(PlayerHealth hp, float amount)
        {
            if (hp == null || hp.gameObject != CyberpunkCity.CityPlayerSpawner.Player) return amount;
            Tick();
            if (Capacity <= 0f) return amount;
            _lastHit = Time.time;
            if (Points <= 0f) return amount;
            float soaked = Mathf.Min(Points, amount);
            Points -= soaked;
            if (Points <= 0f) HUDAudio.Play(HUDAudio.Deny, 0.5f, 0.7f);
            return amount - soaked;
        }
    }
}
