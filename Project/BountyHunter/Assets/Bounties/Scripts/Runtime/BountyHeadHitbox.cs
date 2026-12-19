using System.Collections.Generic;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Bounties
{
    /// <summary>
    /// A head-sized sphere that follows a bounty's (or a story enemy's) head bone, so a shot at the head counts as a
    /// headshot. The movement capsule alone didn't: its sides sit further from the head bone than a head is wide (face
    /// shots came out as body hits) and on most models the top of the head couldn't be hit at all.
    /// <list type="bullet">
    /// <item>On the Pedestrian layer: bullets and blasts hit it; cars, cameras and ground probes look through it.</item>
    /// <item>A gun ray that hits the body capsule and goes on through this head counts the head
    /// (<see cref="IPreferredHitbox"/>, HeldItemController).</item>
    /// <item>The whole sphere sits within the headshot reach of <see cref="BountyTarget.TakeDamage"/> (0.11 x height of the
    /// head bone), so every hit on it is a headshot. Off while the enemy is down (ragdoll) or dead.</item>
    /// </list>
    /// Added to every target automatically (on spawn, and co-op copies within a moment).
    /// </summary>
    [DefaultExecutionOrder(1000)]   // after BountyRig has posed the head this frame
    [DisallowMultipleComponent]
    public sealed class BountyHeadHitbox : MonoBehaviour, IPreferredHitbox
    {
        /// <summary>Sphere radius, and how far above the head bone its centre sits, as shares of the model height.</summary>
        public const float RadiusShare = 0.06f, LiftShare = 0.045f;

        public BountyTarget Target { get; private set; }
        SphereCollider _col;
        CharacterController _ignoredPlayer;

        static readonly List<BountyHeadHitbox> All = new List<BountyHeadHitbox>();

        /// <summary>Gives <paramref name="t"/> a head hitbox (once).</summary>
        public static void Attach(BountyTarget t)
        {
            if (t == null) return;
            foreach (var h in All) if (h != null && h.Target == t) return;
            var go = new GameObject("Head Hitbox") { layer = CityLayers.Pedestrian, hideFlags = HideFlags.DontSave };
            go.transform.SetParent(t.transform, false);
            go.AddComponent<BountyHeadHitbox>().Init(t);
        }

        void Init(BountyTarget t)
        {
            Target = t;
            _col = gameObject.AddComponent<SphereCollider>();
            _col.radius = RadiusShare * t.Height;
            var cc = t.GetComponent<CharacterController>();
            if (cc != null) Physics.IgnoreCollision(cc, _col, true);   // it mustn't trip over its own head
            All.Add(this);
            Follow();
        }

        void OnDestroy() => All.Remove(this);

        void LateUpdate() => Follow();

        void Follow()
        {
            if (_col == null) return;
            if (Target == null) { Destroy(gameObject); return; }
            var head = Target.Rig != null ? Target.Rig.Head : null;
            // A knocked-down or dead body is detached from its fighter (and has ragdoll colliders of its own).
            bool on = head != null && Target.IsAlive && head.IsChildOf(Target.transform);
            if (_col.enabled != on) _col.enabled = on;
            if (!on) return;
            transform.position = head.position + Vector3.up * (LiftShare * Target.Height);
            // The hunter walking into a hunched boss shouldn't bump into its head either.
            var pc = CityPlayerController.Active;
            var pcc = pc != null ? pc.GetComponent<CharacterController>() : null;
            if (pcc != null && pcc != _ignoredPlayer) { Physics.IgnoreCollision(pcc, _col, true); _ignoredPlayer = pcc; }
        }

        // ------------------------------------------------------------------ every target gets one

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            BountyTarget.Spawned -= Attach;
            BountyTarget.Spawned += Attach;
            var go = new GameObject("Bounty Head Hitboxes") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<Scanner>();
        }

        /// <summary>Co-op copies of other players' bounties don't raise <see cref="BountyTarget.Spawned"/>: picks them up.</summary>
        sealed class Scanner : MonoBehaviour
        {
            float _next;
            void Update()
            {
                if (Time.unscaledTime < _next) return;
                _next = Time.unscaledTime + 0.3f;
                foreach (var t in FindObjectsByType<BountyTarget>(FindObjectsSortMode.None))
                    if (t != null && t.IsAlive && t.GetComponentInChildren<BountyHeadHitbox>(true) == null) Attach(t);
            }
        }
    }
}
