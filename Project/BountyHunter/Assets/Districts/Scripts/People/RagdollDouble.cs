using System.Collections.Generic;
using Bounties;
using Characters;
using CyberpunkCity;
using UnityEngine;

namespace Districts
{
    /// <summary>
    /// A ragdoll copy of a hunter's character (the local player, or a co-op crewmate's avatar): built standing where they
    /// were, then let go with their velocity so it falls, tumbles or flies the way the hit sent it. The real player
    /// object stays put (hidden); <see cref="Destroy"/> removes the copy when they get back up.
    /// </summary>
    public sealed class RagdollDouble
    {
        public GameObject Root { get; private set; }
        public BountyRig Rig { get; private set; }
        public List<Rigidbody> Bodies { get; private set; }
        readonly float _born;

        /// <summary>All live copies (they're cleaned up with the scene: the city object owns none of them).</summary>
        static readonly List<RagdollDouble> Live = new List<RagdollDouble>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Live.Clear();

        RagdollDouble() { _born = Time.time; }

        public bool Alive => Root != null;
        public float Age => Time.time - _born;

        /// <summary>The hips (the middle of the body), or the copy's root without a skeleton.</summary>
        public Transform Hips => Rig != null && Rig.Hips != null ? Rig.Hips : Root != null ? Root.transform : null;

        /// <summary>Stopped moving (or a second and a half without bodies to wait for).</summary>
        public bool Settled => Bodies == null || Bodies.Count == 0 ? Age > 1.5f : HumanRagdoll.Still(Bodies, 0.4f) && Age > 0.8f;

        /// <summary>
        /// Builds <paramref name="def"/>'s body standing at <paramref name="position"/> facing <paramref name="rotation"/>
        /// and lets it go at <paramref name="velocity"/>. Never throws (returns null if nothing could be built).
        /// </summary>
        public static RagdollDouble Spawn(CharacterDefinition def, Vector3 position, Quaternion rotation, Vector3 velocity, string name = "Ragdoll")
        {
            if (!HumanRagdoll.IsFinite(position)) return null;
            var d = new RagdollDouble();
            try
            {
                d.Root = new GameObject(name);
                d.Root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
                d.Rig = def != null && def.model != null ? CharacterModels.Spawn(def, d.Root.transform, 0.6f) : null;
                foreach (var r in d.Root.GetComponentsInChildren<Renderer>())
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                if (d.Rig != null)
                {
                    d.Rig.ApplyNow();   // standing pose first: the physics starts from it
                    d.Bodies = HumanRagdoll.Make(d.Rig, velocity);
                }
                if (d.Bodies == null || d.Bodies.Count == 0)
                {
                    // No skeleton to simulate (a stand-in model): one body that topples over.
                    d.Bodies = new List<Rigidbody>();
                    var col = d.Root.AddComponent<CapsuleCollider>();
                    float h = def != null ? Mathf.Max(0.6f, def.height) : 1.8f;
                    col.height = h;
                    col.radius = Mathf.Clamp(h * 0.16f, 0.2f, 0.5f);
                    col.center = new Vector3(0f, h * 0.5f, 0f);
                    d.Root.layer = CityLayers.Corpse;
                    var rb = d.Root.AddComponent<Rigidbody>();
                    rb.mass = 70f;
                    rb.interpolation = RigidbodyInterpolation.Interpolate;
                    rb.linearVelocity = Vector3.ClampMagnitude(velocity, 40f);
                    rb.angularVelocity = d.Root.transform.right * Random.Range(1.5f, 3f);
                    d.Bodies.Add(rb);
                    var player = CityPlayerSpawner.Player;
                    var cc = player != null ? player.GetComponent<CharacterController>() : null;
                    if (cc != null) Physics.IgnoreCollision(cc, col, true);
                }
                Live.Add(d);
                return d;
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                d.Destroy();
                return null;
            }
        }

        /// <summary>A shove on every part (another car hits the body).</summary>
        public void Push(Vector3 velocity)
        {
            if (Bodies == null || !HumanRagdoll.IsFinite(velocity)) return;
            velocity = Vector3.ClampMagnitude(velocity, 40f);
            foreach (var rb in Bodies) if (rb != null) rb.linearVelocity += velocity;
        }

        public void Destroy()
        {
            Live.Remove(this);
            if (Root != null) Object.Destroy(Root);
            Root = null;
            Rig = null;
            Bodies = null;
        }

        /// <summary>Removes every copy (leaving the game).</summary>
        public static void DestroyAll()
        {
            foreach (var d in Live.ToArray()) d.Destroy();
            Live.Clear();
        }
    }
}
