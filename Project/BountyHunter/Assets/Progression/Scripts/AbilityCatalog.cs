using System;
using System.Collections.Generic;
using Characters;
using UnityEngine;

namespace Progression
{
    /// <summary>An active ability you can unlock with skill points.</summary>
    public sealed class AbilityUnlock
    {
        /// <summary>Saved with the game.</summary>
        public string id;
        public int cost, level;
        /// <summary>Where it comes from ("Doozey's signature", "Med-tech implant").</summary>
        public string source;
        /// <summary>The hunter whose signature ability this is (null for the ones anyone can learn).</summary>
        public CharacterDefinition signatureOf;
        internal Func<CharacterAbility> make;
        CharacterAbility _ability;

        public CharacterAbility Ability => _ability != null ? _ability : (_ability = make?.Invoke());
    }

    /// <summary>
    /// Active abilities you can unlock in the skills window: every other hunter's signature ability (from the
    /// character roster, so new characters add theirs automatically) plus abilities anyone can learn, made in code
    /// below. Unlocked ones join your ability loadout; the Switch Ability key picks which one the ability key uses.
    /// </summary>
    public static class AbilityCatalog
    {
        static List<AbilityUnlock> _all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _all = null;

        public static IReadOnlyList<AbilityUnlock> All
        {
            get
            {
                if (_all == null) Build();
                return _all;
            }
        }

        public static AbilityUnlock Find(string id)
        {
            foreach (var a in All) if (a.id == id) return a;
            return null;
        }

        public static AbilityUnlock ForAbility(CharacterAbility ability)
        {
            if (ability == null) return null;
            foreach (var a in All) if (a.Ability == ability) return a;
            return null;
        }

        /// <summary>Unlocked abilities the current character doesn't already have, in catalog order.</summary>
        public static List<CharacterAbility> UnlockedFor(CharacterDefinition current)
        {
            var list = new List<CharacterAbility>();
            foreach (var u in All)
            {
                if (!PlayerProgress.HasAbility(u.id)) continue;
                var a = u.Ability;
                if (a == null || (current != null && a == current.activeAbility)) continue;
                list.Add(a);
            }
            return list;
        }

        static void Build()
        {
            _all = new List<AbilityUnlock>();

            // Abilities anyone can learn.
            _all.Add(new AbilityUnlock
            {
                id = "nano-surge", cost = 3, level = 3, source = "Med-tech implant",
                make = () => Make<NanoSurgeAbility>("Nano Surge", "A burst of medical nanites: heals you at once, then you regenerate fast for a few seconds and take less damage.",
                    new Color(0.35f, 1f, 0.6f), 45f, 6f),
            });
            _all.Add(new AbilityUnlock
            {
                id = "adrenaline", cost = 3, level = 5, source = "Combat stims",
                make = () =>
                {
                    var a = Make<StatBoostAbility>("Adrenaline Rush", "Floods your system for a few seconds: faster, harder hitting, quicker reloads and tougher.",
                        new Color(1f, 0.45f, 0.2f), 40f, 8f);
                    a.useWithKey = true;
                    a.moveSpeed = 1.3f;
                    a.damage = 1.2f;
                    a.reloadSpeed = 1.35f;
                    a.damageTaken = 0.8f;
                    a.statusText = "ADRENALINE";
                    return a;
                },
            });
            _all.Add(new AbilityUnlock
            {
                id = "shock-pulse", cost = 4, level = 7, source = "Arc-coil implant",
                make = () => Make<ShockPulseAbility>("Shock Pulse", "An EMP shockwave from where you stand: damages everything around you and stuns bounties.",
                    new Color(0.45f, 0.7f, 1f), 35f, 0f),
            });

            // Every hunter's signature ability (other characters' own abilities).
            int n = 0;
            foreach (var def in CharacterRoster.All)
            {
                if (def == null || def.activeAbility == null || !def.activeAbility.IsActive) continue;
                var d = def;
                _all.Add(new AbilityUnlock
                {
                    id = "signature:" + def.Id, cost = 3, level = 4 + 2 * n, source = def.displayName + "'s signature", signatureOf = def,
                    make = () => d.activeAbility,
                });
                n++;
            }
        }

        static T Make<T>(string name, string description, Color color, float cooldown, float duration) where T : CharacterAbility
        {
            var a = ScriptableObject.CreateInstance<T>();
            a.name = name;
            a.hideFlags = HideFlags.DontSave;
            a.abilityName = name;
            a.description = description;
            a.color = color;
            a.cooldown = cooldown;
            a.duration = duration;
            return a;
        }
    }
}
