using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using UnityEngine;

namespace Districts
{
    /// <summary>
    /// Turns a person animated by <see cref="BountyRig"/> (pedestrians, drivers, staff from <see cref="HumanFactory"/>)
    /// into a physics ragdoll: rigid bodies on the hips, chest, head, arms and legs joined like a skeleton, so a
    /// body hit by a car tumbles through the air and one that's shot crumples where it stands.
    /// </summary>
    public static class HumanRagdoll
    {
        public const float TotalMass = 72f;

        /// <summary>
        /// Stops the rig's animation and makes the body physical, starting from its current pose and moving at
        /// <paramref name="velocity"/>. Returns the bodies (hips first), or null if the rig lacks the bones.
        /// </summary>
        public static List<Rigidbody> Make(BountyRig rig, Vector3 velocity) => Make(rig, velocity, false);

        /// <summary>
        /// As <see cref="Make(BountyRig, Vector3)"/>. <paramref name="keepLayers"/>: the bones stay on their own layers
        /// (a knocked-down fighter that gets back up: bullets still hit it), instead of becoming a <see cref="CityLayers.Corpse"/>.
        /// Sizes and masses follow the body's size, so a small goblin and a three-metre brute both tumble right.
        /// </summary>
        public static List<Rigidbody> Make(BountyRig rig, Vector3 velocity, bool keepLayers)
        {
            if (rig == null || !rig.IsHumanoid) return null;
            if (!IsFinite(velocity)) velocity = Vector3.zero;
            velocity = Vector3.ClampMagnitude(velocity, 40f);
            rig.enabled = false;   // the procedural animation must stop writing the bones
            // A Mecanim-driven body (some bosses): the Animator would keep writing the bones over the physics.
            foreach (var an in rig.GetComponentsInChildren<Animator>()) an.enabled = false;
            var root = rig.Root != null ? rig.Root : rig.transform;
            var right = root.right;
            var fwd = root.forward;
            // Body size relative to an average adult (hips ~0.95 m up): collider sizes are in world metres times this.
            float k = Mathf.Clamp(rig.HipHeight / 0.95f, 0.35f, 3.5f);
            float massK = Mathf.Clamp(k * k * k, 0.3f, 6f);
            var chest = rig.Chest != null ? rig.Chest : rig.Spine;
            var bodies = new List<Rigidbody>(11);

            // World size → the bone's own units (imported models often carry a scale on their bones).
            float Local(Transform bone, float worldSize)
            {
                float ls = Mathf.Abs(bone.lossyScale.x);
                return worldSize * k / Mathf.Max(1e-4f, ls);
            }

            Rigidbody Part(Transform bone, float massShare, Collider col)
            {
                if (!keepLayers) bone.gameObject.layer = CityLayers.Corpse;
                var rb = bone.gameObject.AddComponent<Rigidbody>();
                rb.mass = TotalMass * massShare * massK;
                rb.linearDamping = 0.05f;
                rb.angularDamping = 0.6f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                rb.solverIterations = 12;
                rb.maxDepenetrationVelocity = 4f;
                rb.linearVelocity = velocity;
                bodies.Add(rb);
                return rb;
            }

            CapsuleCollider Limb(Transform bone, Transform child, float radius, float extra)
            {
                var c = bone.gameObject.AddComponent<CapsuleCollider>();
                var local = child != null ? child.localPosition : Vector3.down * Local(bone, 0.3f);
                int axis = Mathf.Abs(local.x) > Mathf.Abs(local.y) ? (Mathf.Abs(local.x) > Mathf.Abs(local.z) ? 0 : 2) : (Mathf.Abs(local.y) > Mathf.Abs(local.z) ? 1 : 2);
                radius = Local(bone, radius);
                float len = local.magnitude + Local(bone, extra);
                c.direction = axis;
                c.radius = radius;
                c.height = Mathf.Max(radius * 2f + 0.01f, len + radius);
                c.center = local.normalized * (len * 0.5f);
                return c;
            }

            void Joint(Rigidbody body, Rigidbody parent, Vector3 twistAxisWorld, Vector3 swingAxisWorld, float low, float high, float swing1, float swing2)
            {
                var j = body.gameObject.AddComponent<CharacterJoint>();
                j.connectedBody = parent;
                j.axis = body.transform.InverseTransformDirection(twistAxisWorld).normalized;
                j.swingAxis = body.transform.InverseTransformDirection(swingAxisWorld).normalized;
                j.lowTwistLimit = new SoftJointLimit { limit = low };
                j.highTwistLimit = new SoftJointLimit { limit = high };
                j.swing1Limit = new SoftJointLimit { limit = swing1 };
                j.swing2Limit = new SoftJointLimit { limit = swing2 };
                j.enableProjection = true;
                j.projectionDistance = 0.04f;
                j.projectionAngle = 8f;
                j.enablePreprocessing = false;
            }

            // Pelvis and chest: boxes; head: a sphere.
            var hipsBox = rig.Hips.gameObject.AddComponent<BoxCollider>();
            hipsBox.center = new Vector3(0f, 0.0f, 0.0f);
            hipsBox.size = new Vector3(Local(rig.Hips, 0.32f), Local(rig.Hips, 0.26f), Local(rig.Hips, 0.22f));
            var hips = Part(rig.Hips, 0.15f, hipsBox);

            Rigidbody chestRb = hips;
            if (chest != null && chest != rig.Hips)
            {
                var box = chest.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, Local(chest, 0.04f), 0f);
                box.size = new Vector3(Local(chest, 0.36f), Local(chest, 0.42f), Local(chest, 0.22f));
                chestRb = Part(chest, 0.26f, box);
                Joint(chestRb, hips, right, fwd, -25f, 25f, 15f, 15f);
            }
            if (rig.Head != null)
            {
                var sph = rig.Head.gameObject.AddComponent<SphereCollider>();
                sph.center = new Vector3(0f, Local(rig.Head, 0.095f), Local(rig.Head, 0.015f));
                sph.radius = Local(rig.Head, 0.11f);
                var head = Part(rig.Head, 0.08f, sph);
                Joint(head, chestRb, right, fwd, -40f, 25f, 25f, 30f);
            }

            void Arm(Transform upper, Transform fore, Transform hand)
            {
                if (upper == null || fore == null) return;
                var ua = Part(upper, 0.03f, Limb(upper, fore, 0.055f, 0f));
                Joint(ua, chestRb, right, fwd, -70f, 70f, 55f, 35f);
                var fa = Part(fore, 0.025f, Limb(fore, hand, 0.045f, 0.1f));
                Joint(fa, ua, right, fwd, -5f, 110f, 4f, 4f);
            }
            void Leg(Transform thigh, Transform shin, Transform foot)
            {
                if (thigh == null || shin == null) return;
                var th = Part(thigh, 0.1f, Limb(thigh, shin, 0.085f, 0f));
                Joint(th, hips, right, fwd, -30f, 80f, 25f, 15f);
                var sh = Part(shin, 0.06f, Limb(shin, foot, 0.06f, 0.08f));
                Joint(sh, th, right, fwd, -110f, 4f, 4f, 4f);
            }
            Arm(rig.LUpperArm, rig.LForeArm, rig.LHand);
            Arm(rig.RUpperArm, rig.RForeArm, rig.RHand);
            Leg(rig.LThigh, rig.LShin, rig.LFoot);
            Leg(rig.RThigh, rig.RShin, rig.RFoot);

            // The local player walks over bodies rather than getting stuck on them.
            var player = CityPlayerSpawner.Player;
            var cc = player != null ? player.GetComponent<CharacterController>() : null;
            if (cc != null)
                foreach (var rb in bodies)
                    foreach (var c in rb.GetComponents<Collider>())
                        Physics.IgnoreCollision(cc, c, true);
            return bodies;
        }

        internal static bool IsFinite(Vector3 v) =>
            !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) && !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);

        /// <summary>
        /// Takes the physics back off a body (<see cref="Make(BountyRig, Vector3, bool)"/>'s joints, bodies and colliders) so
        /// its animation can run again: a knocked-down fighter getting back up. Joints go first (a body can't be removed
        /// while a joint still hangs on it).
        /// </summary>
        public static void Remove(List<Rigidbody> bodies)
        {
            if (bodies == null) return;
            foreach (var rb in bodies)
                if (rb != null)
                    foreach (var j in rb.GetComponents<Joint>()) Object.DestroyImmediate(j);
            foreach (var rb in bodies)
            {
                if (rb == null) continue;
                foreach (var c in rb.GetComponents<Collider>()) Object.DestroyImmediate(c);
                Object.DestroyImmediate(rb);
            }
            bodies.Clear();
        }

        /// <summary>The hips have stopped moving (slower than <paramref name="speed"/> m/s).</summary>
        public static bool Still(List<Rigidbody> bodies, float speed = 0.35f)
        {
            if (bodies == null || bodies.Count == 0 || bodies[0] == null) return true;
            return bodies[0].linearVelocity.sqrMagnitude < speed * speed;
        }

        /// <summary>Where the body lies: the ground under its hips (falls back to the hips themselves).</summary>
        public static Vector3 GroundUnder(Vector3 hips, float maxDrop = 3f)
        {
            int mask = Physics.DefaultRaycastLayers & ~(1 << CityLayers.Pedestrian);
            if (Physics.Raycast(hips + Vector3.up * 0.4f, Vector3.down, out var hit, maxDrop + 0.4f, mask, QueryTriggerInteraction.Ignore))
                return hit.point;
            return hips;
        }

        /// <summary>Lets the ragdoll pass through <paramref name="colliders"/> (the car that hit it), so the car isn't slowed twice.</summary>
        public static void Ignore(List<Rigidbody> bodies, IReadOnlyList<Collider> colliders)
        {
            if (bodies == null || colliders == null) return;
            foreach (var rb in bodies)
                if (rb != null)
                    foreach (var c in rb.GetComponents<Collider>())
                        foreach (var o in colliders)
                            if (o != null) Physics.IgnoreCollision(c, o, true);
        }
    }

    /// <summary>
    /// A dead body: comes to rest (a <see cref="Bleeder"/> on it bleeds it out; without one it just leaves a pool), and
    /// is cleaned up after a while (or when far away).
    /// </summary>
    public class Corpse : MonoBehaviour
    {
        public static readonly List<Corpse> All = new List<Corpse>();
        public const int MaxBodies = 12;

        public List<Rigidbody> bodies;
        public Transform hips;
        public float lifetime = 150f;
        float _age, _still, _restBy = 6f;
        bool _rest;

        /// <summary>True once the body has stopped moving (or tumbled long enough).</summary>
        public bool AtRest => _rest;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        void OnEnable()
        {
            All.Add(this);
            // Too many bodies around: the oldest goes.
            while (All.Count > MaxBodies)
            {
                var oldest = All[0];
                All.RemoveAt(0);
                if (oldest != null && oldest != this) Destroy(oldest.gameObject);
            }
        }

        void OnDisable() => All.Remove(this);

        void Update()
        {
            _age += Time.deltaTime;
            if (hips == null) { Destroy(gameObject); return; }
            var rb = bodies != null && bodies.Count > 0 ? bodies[0] : null;
            float v = rb != null ? rb.linearVelocity.magnitude : 0f;
            _still = v < 0.35f ? _still + Time.deltaTime : 0f;
            if (!_rest && (_still > 0.6f || _age > _restBy))
            {
                _rest = true;
                if (!TryGetComponent<Bleeder>(out _)) BloodFX.Pool(hips.position, Random.Range(1.3f, 1.9f), Random.Range(7f, 11f));
            }
            // Knocked moving again (another car): it's not at rest until it stops again.
            else if (_rest && v > 1.5f) { _rest = false; _restBy = _age + 6f; }
            if (_age > lifetime) { Destroy(gameObject); return; }
            var cam = Camera.main;
            if (cam != null && _age > 8f && (cam.transform.position - hips.position).sqrMagnitude > 140f * 140f) Destroy(gameObject);
        }
    }
}
