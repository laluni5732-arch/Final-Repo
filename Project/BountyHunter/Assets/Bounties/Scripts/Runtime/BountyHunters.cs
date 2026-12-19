using System;
using System.Collections.Generic;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Bounties
{
    /// <summary>Someone a bounty can fight: the local player, or (co-op) another player in the world.</summary>
    public interface IBountyHunter
    {
        /// <summary>In the world and fightable (not away watching a film, not gone).</summary>
        bool Targetable { get; }
        bool Alive { get; }
        /// <summary>Bounties notice this hunter from this fraction of their usual distance (1 = normal, 0.5 = half as far).</summary>
        float Noticeability { get; }
        /// <summary>The hunter's root, at the feet.</summary>
        Transform Root { get; }
        /// <summary>Eye / camera position.</summary>
        Vector3 EyePosition { get; }
        Vector3 Velocity { get; }
        /// <summary>Damages the hunter and knocks them back (<paramref name="knockback"/> is a velocity change). False if it didn't land.</summary>
        bool TakeHit(float damage, Vector3 point, Vector3 knockback);
    }

    /// <summary>
    /// Every hunter the bounties can fight, and how many hunters share the world: bosses get tougher the more
    /// there are (see the co-op scaling settings on each <see cref="BountyDefinition"/>). The local player is always
    /// included; co-op registers the other players and sets <see cref="PartySize"/>.
    /// </summary>
    public static class BountyHunters
    {
        static readonly List<IBountyHunter> Others = new List<IBountyHunter>();
        static readonly LocalHunter LocalPlayer = new LocalHunter();
        static int _partySize = 1;

        /// <summary><see cref="PartySize"/> changed.</summary>
        public static event Action PartySizeChanged;

        /// <summary>The local player's character: how far bounties notice them (1 = their normal aggro range).</summary>
        public static float LocalNoticeability = 1f;
        /// <summary>The local player is hidden from bounties right now (they can't target them).</summary>
        public static bool LocalHidden;

        /// <summary>
        /// Where the local player is: 0 = the city streets, otherwise the token of the story arena they're in (their own
        /// mission or a crewmate's). Bounties only fight hunters in their own place (<see cref="BountyTarget.Space"/>).
        /// </summary>
        public static int LocalSpace;
        /// <summary>Co-op: where another hunter is (same meaning as <see cref="LocalSpace"/>); null = everyone is on the streets.</summary>
        public static Func<IBountyHunter, int> RemoteSpace;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Others.Clear();
            _partySize = 1;
            PartySizeChanged = null;
            LocalNoticeability = 1f;
            LocalHidden = false;
            LocalSpace = 0;
            RemoteSpace = null;
        }

        /// <summary>Where <paramref name="h"/> is (see <see cref="LocalSpace"/>).</summary>
        public static int SpaceOf(IBountyHunter h)
        {
            if (h == null) return 0;
            if (h == LocalPlayer) return LocalSpace;
            return RemoteSpace != null ? RemoteSpace(h) : 0;
        }

        /// <summary>Is <paramref name="h"/> in <paramref name="space"/> (the streets, or that arena)?</summary>
        public static bool InSpace(IBountyHunter h, int space) => SpaceOf(h) == space;

        /// <summary>Hunters in the world (everyone in the co-op lobby), 1 when playing solo.</summary>
        public static int PartySize
        {
            get => _partySize;
            set
            {
                value = Mathf.Max(1, value);
                if (value == _partySize) return;
                _partySize = value;
                PartySizeChanged?.Invoke();
            }
        }

        /// <summary>The local player as a hunter (null if there's no player in the world).</summary>
        public static IBountyHunter Local => CityPlayerController.Active != null ? LocalPlayer : null;

        public static void Register(IBountyHunter hunter)
        {
            if (hunter != null && !Others.Contains(hunter)) Others.Add(hunter);
        }

        public static void Unregister(IBountyHunter hunter) => Others.Remove(hunter);

        /// <summary>Fills <paramref name="into"/> with every hunter, local player first (including ones that can't be fought right now).</summary>
        public static void Collect(List<IBountyHunter> into)
        {
            into.Clear();
            if (CityPlayerController.Active != null) into.Add(LocalPlayer);
            for (int i = Others.Count - 1; i >= 0; i--)
            {
                var h = Others[i];
                if (h == null || (h is UnityEngine.Object o && o == null)) { Others.RemoveAt(i); continue; }
                into.Add(h);
            }
        }

        /// <summary>Co-op: a bounty on another player's game hit the local player.</summary>
        public static void HitLocal(float damage, Vector3 point, Vector3 knockback)
        {
            if (Local == null) return;
            if (LocalPlayer.TakeHit(damage, point, knockback))
                BountyFX.Sound(BountyFX.Thud, LocalPlayer.EyePosition - Vector3.up * 0.45f, 0.8f, UnityEngine.Random.Range(0.85f, 1.1f));
        }

        sealed class LocalHunter : IBountyHunter
        {
            CityPlayerController _pc;
            PlayerHealth _health;
            CharacterController _cc;

            CityPlayerController Pc
            {
                get
                {
                    var pc = CityPlayerController.Active;
                    if (pc != _pc)
                    {
                        _pc = pc;
                        _health = pc != null ? pc.GetComponent<PlayerHealth>() : null;
                        _cc = pc != null ? pc.GetComponent<CharacterController>() : null;
                    }
                    return pc;
                }
            }

            public bool Targetable { get { var pc = Pc; return pc != null && pc.isActiveAndEnabled && !LocalHidden; } }
            public bool Alive { get { var pc = Pc; return pc != null && (_health == null || _health.IsAlive); } }
            public float Noticeability => LocalNoticeability;
            public Transform Root => Pc != null ? _pc.transform : null;

            public Vector3 EyePosition
            {
                get
                {
                    var pc = Pc;
                    if (pc == null) return Vector3.zero;
                    return pc.playerCamera != null ? pc.playerCamera.transform.position : pc.transform.position + Vector3.up * 1.6f;
                }
            }

            public Vector3 Velocity => Pc != null && _cc != null && _cc.enabled ? _cc.velocity : Vector3.zero;

            public bool TakeHit(float damage, Vector3 point, Vector3 knockback)
            {
                var pc = Pc;
                if (pc == null || _health == null || !_health.IsAlive) return false;
                _health.TakeDamage(damage, point, knockback.normalized);
                if (knockback.sqrMagnitude > 0.01f) pc.AddImpulse(knockback);
                return true;
            }
        }
    }
}
