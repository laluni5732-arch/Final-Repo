using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Districts
{
    /// <summary>
    /// Cars hitting fighters: bounty targets, story enemies and police backup. A car that isn't in the traffic (driven,
    /// rolling, a crewmate's) running into one fast enough knocks them flat as a ragdoll (<see cref="RagdollKnockdown"/>)
    /// instead of stopping dead against them; slower bumps leave the old behaviour (the car stops, the hit hurts).
    /// Pedestrians are handled by <see cref="PedestrianSystem"/>.
    /// </summary>
    public class VehicleImpacts : MonoBehaviour
    {
        /// <summary>Slower than this (m/s) a car just bumps into a fighter.</summary>
        public float knockSpeed = 6.5f;
        /// <summary>A body this tall (a brute, a big boss) needs a faster car to go over.</summary>
        public float bigHeight = 2.6f, bigKnockSpeed = 12f;

        readonly List<BountyTarget> _targets = new List<BountyTarget>();
        readonly List<IBountyHunter> _hunters = new List<IBountyHunter>();
        readonly Dictionary<object, float> _cooldown = new Dictionary<object, float>();
        float _nextScan;

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            var all = CityVehicle.All;
            bool anyFast = false;
            for (int i = 0; i < all.Count; i++)
            {
                var v = all[i];
                if (v != null && v.Model != null && v.State != CityVehicle.Mode.Traffic && v.Velocity.sqrMagnitude > knockSpeed * knockSpeed * 0.8f) { anyFast = true; break; }
            }
            if (!anyFast) return;
            if (Time.time >= _nextScan)
            {
                _nextScan = Time.time + 0.5f;
                _targets.Clear();
                foreach (var t in FindObjectsByType<BountyTarget>()) if (t != null) _targets.Add(t);
                _hunters.Clear();
                BountyHunters.Collect(_hunters);
            }
            for (int i = 0; i < all.Count; i++)
            {
                var v = all[i];
                if (v == null || v.Model == null || v.State == CityVehicle.Mode.Traffic) continue;
                var vel = v.Velocity;
                vel.y = 0f;
                float sp = vel.magnitude;
                if (sp < knockSpeed * 0.9f) continue;
                foreach (var t in _targets)
                {
                    if (t == null || !t.isActiveAndEnabled) continue;
                    float r = t.Radius;
                    if (!Ahead(v, vel, sp, dt, t.transform.position, r, t.Height)) continue;
                    HitTarget(v, t, vel, sp);
                }
                foreach (var h in _hunters)
                {
                    if (!(h is PoliceOfficerUnit cop) || !cop.Alive || cop.Root == null) continue;
                    if (!Ahead(v, vel, sp, dt, cop.Root.position, 0.3f, 1.8f)) continue;
                    if (!Cool(cop)) continue;
                    float dmg = Damage(sp);
                    cop.TakeHit(dmg, cop.Root.position + Vector3.up, vel * 0.9f + Vector3.up * 3f);
                    BloodFX.Thud(cop.Root.position + Vector3.up * 0.9f, Mathf.Clamp01(sp / 20f));
                }
            }
        }

        /// <summary>Is a body at <paramref name="pos"/> about to be (or being) hit by the front or back of the moving car?</summary>
        static bool Ahead(CityVehicle v, Vector3 vel, float sp, float dt, Vector3 pos, float radius, float height)
        {
            var tr = v.transform;
            var d = pos - tr.position;
            float ahead = sp * Mathf.Max(dt, 0.016f) * 2f;
            float ex = v.Model.HalfWidth + radius + 0.1f, ez = v.Model.HalfLength + radius + 0.1f;
            float reach = ez + ahead + 1f;
            if (d.x * d.x + d.z * d.z > reach * reach) return false;
            var inv = Quaternion.Inverse(tr.rotation);
            var local = inv * d;
            if (local.y < -1.6f || local.y > Mathf.Max(1.5f, height * 0.5f) || Mathf.Abs(local.x) > ex) return false;
            var lv = inv * vel;
            float front = ez + (lv.z > 0f ? ahead : 0f), back = -ez - (lv.z < 0f ? ahead : 0f);
            if (local.z > front || local.z < back) return false;
            // Only the end of the car that's moving into them.
            return Vector3.Dot(vel, new Vector3(d.x, 0f, d.z)) > 0f;
        }

        bool Cool(object who)
        {
            if (_cooldown.TryGetValue(who, out float until) && Time.time < until) return false;
            _cooldown[who] = Time.time + 1.2f;
            if (_cooldown.Count > 64)
            {
                var stale = new List<object>();
                foreach (var kv in _cooldown) if (Time.time > kv.Value + 5f) stale.Add(kv.Key);
                foreach (var k in stale) _cooldown.Remove(k);
            }
            return true;
        }

        /// <summary>Same hurt as the car's own collision damage (CityCarPhysics), which the knockdown now replaces.</summary>
        static float Damage(float speed) => speed * speed * 0.35f + speed * 2f;

        void HitTarget(CityVehicle v, BountyTarget t, Vector3 vel, float sp)
        {
            bool big = t.Height >= bigHeight;
            bool knock = sp >= (big ? bigKnockSpeed : knockSpeed);
            if (!knock) return;   // a slow bump: the car meets the body and its collision does the rest
            if (RagdollKnockdown.IsDown(t))
            {
                // Already on the ground: the car rolls over / shoves the body.
                if (Cool(t)) RagdollKnockdown.Shove(t, vel * 0.6f + Vector3.up * 1.5f, v.Colliders);
                return;
            }
            if (!Cool(t)) return;
            var tr = v.transform;
            float k = big ? 0.55f : 1f;
            float lift = Mathf.Clamp(1.2f + sp * 0.25f, 1.5f, 7f) * k;
            var throwVel = (vel * Random.Range(0.85f, 1.05f) + tr.right * (Random.Range(-1f, 1f) * sp * 0.1f)) * k + Vector3.up * lift;
            var hitAt = t.transform.position + Vector3.up * Mathf.Min(1f, t.Height * 0.45f);
            if (t.IsAlive)
            {
                // The hit itself (remote copies forward it to the owner, like a bullet).
                t.TakeDamage(Damage(sp), hitAt, vel.normalized);
            }
            RagdollKnockdown.Hit(t, throwVel, Mathf.Lerp(1.6f, 3.2f, Mathf.Clamp01((sp - knockSpeed) / 14f)), v.Colliders);
            BloodFX.Impact(hitAt, vel, Mathf.Clamp01(sp / 16f));
            BloodFX.Thud(hitAt, Mathf.Clamp01(sp / 20f));
            // A body barely slows a car; a big one more.
            if (v.Body != null && !v.Body.isKinematic) v.Body.linearVelocity *= big ? 0.8f : 0.93f;
            // ...and dents it (a big brute like a wall, almost).
            if (v.State == CityVehicle.Mode.Local) CarDamage.Of(v).Hit((big ? 6f : 2f) + sp * (big ? 0.45f : 0.12f), hitAt);
        }
    }

    /// <summary>
    /// A fighter knocked off their feet (hit by a car): their own body goes limp as a ragdoll, lies there a moment,
    /// then they get back up where they landed and carry on. One that dies on the ground stays a body. Their AI is
    /// stunned meanwhile (<see cref="BountyTarget.Stun"/>), which co-op mirrors as a stagger; bullets still hit the
    /// limp body (<see cref="RagdollDamageProxy"/>).
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(200)]   // after the rigs pose (the get-up blend writes over them)
    public sealed class RagdollKnockdown : MonoBehaviour
    {
        BountyTarget _t;
        BountyRig _rig;
        Transform _model, _modelParent;
        Vector3 _modelLocalPos;
        Quaternion _modelLocalRot;
        List<Rigidbody> _bodies;
        readonly List<(Animator a, bool on)> _animators = new List<(Animator, bool)>();
        CapsuleCollider _hitCapsule;
        bool _down, _corpse, _hitCapsuleWas;
        float _since, _downFor;

        // The get-up blend: from the pose they lay in to the animation's, over a moment.
        Transform[] _blendBones;
        Quaternion[] _blendFrom;
        Vector3 _blendHipsFrom;
        float _blendT = -1f;
        const float BlendTime = 0.55f;

        public static bool IsDown(BountyTarget t) => t != null && t.TryGetComponent<RagdollKnockdown>(out var k) && (k._down || k._corpse);

        /// <summary>Knocks <paramref name="t"/> down moving at <paramref name="velocity"/>, for about <paramref name="seconds"/>.</summary>
        public static void Hit(BountyTarget t, Vector3 velocity, float seconds, IReadOnlyList<Collider> ignore = null)
        {
            if (t == null || !t.isActiveAndEnabled || !HumanRagdoll.IsFinite(velocity)) return;
            if (t.Rig == null || !t.Rig.IsHumanoid || t.Model == null)
            {
                // No skeleton to go limp: a heavy stagger.
                t.Stun(Mathf.Min(seconds, 1.5f));
                if (!t.IsRemote) t.Push(velocity);
                return;
            }
            var k = t.GetComponent<RagdollKnockdown>();
            if (k == null) k = t.gameObject.AddComponent<RagdollKnockdown>();
            k.Begin(velocity, seconds, ignore);
        }

        /// <summary>A body already down gets shoved again.</summary>
        public static void Shove(BountyTarget t, Vector3 velocity, IReadOnlyList<Collider> ignore = null)
        {
            if (t == null || !t.TryGetComponent<RagdollKnockdown>(out var k) || k._bodies == null) return;
            velocity = Vector3.ClampMagnitude(velocity, 30f);
            foreach (var rb in k._bodies) if (rb != null) rb.linearVelocity += velocity;
            HumanRagdoll.Ignore(k._bodies, ignore);
            if (k._down) k._since = Mathf.Min(k._since, 0.3f);
        }

        void Begin(Vector3 velocity, float seconds, IReadOnlyList<Collider> ignore)
        {
            _t = GetComponent<BountyTarget>();
            if (_t == null) { Destroy(this); return; }
            if (_down || _corpse)
            {
                Shove(_t, velocity, ignore);
                _downFor = Mathf.Max(_downFor, seconds);
                return;
            }
            _rig = _t.Rig;
            _model = _t.Model;
            _blendT = -1f;
            _modelParent = _model.parent;
            _modelLocalPos = _model.localPosition;
            _modelLocalRot = _model.localRotation;
            _animators.Clear();
            foreach (var a in _model.GetComponentsInChildren<Animator>()) _animators.Add((a, a.enabled));

            // The limp body leaves the root behind (the root may still be turned or moved by the AI or the network).
            _model.SetParent(null, true);
            bool alive = _t.IsAlive;
            _bodies = HumanRagdoll.Make(_rig, velocity, keepLayers: alive);
            if (_bodies == null || _bodies.Count == 0)
            {
                Reattach();
                _t.Stun(Mathf.Min(seconds, 1.5f));
                return;
            }
            HumanRagdoll.Ignore(_bodies, ignore);
            // Its own capsules mustn't hold the limbs up.
            var own = new List<Collider>();
            if (_t.Controller != null) own.Add(_t.Controller);
            _hitCapsule = GetComponent<CapsuleCollider>();
            if (_hitCapsule != null) own.Add(_hitCapsule);
            HumanRagdoll.Ignore(_bodies, own);
            if (_hitCapsule != null) { _hitCapsuleWas = _hitCapsule.enabled; _hitCapsule.enabled = false; }
            if (!_t.IsRemote && _t.Controller != null) _t.Controller.enabled = false;
            var proxy = _model.gameObject.GetComponent<RagdollDamageProxy>();
            if (proxy == null) proxy = _model.gameObject.AddComponent<RagdollDamageProxy>();
            proxy.target = _t;

            _since = 0f;
            _downFor = Mathf.Max(0.8f, seconds);
            if (alive)
            {
                _down = true;
                _t.Stun(_downFor + BlendTime + 0.9f);   // no fighting while flat on the ground (co-op: the owner staggers)
            }
            else _corpse = true;
        }

        void Update()
        {
            if (_t == null) { Destroy(this); return; }
            if (!_down) return;
            _since += Time.deltaTime;
            var hips = _rig != null ? _rig.Hips : null;
            if (hips == null) { EndNow(); return; }
            if (!HumanRagdoll.IsFinite(hips.position) || hips.position.y < -200f) { EndNow(); return; }
            // The fighter is where their body is (the AI, the hunters' aim, the minimap).
            if (!_t.IsRemote) _t.transform.position = HumanRagdoll.GroundUnder(hips.position);
            if (!_t.IsAlive)
            {
                // Died on the ground: a body now.
                _down = false;
                _corpse = true;
                foreach (var rb in _bodies) if (rb != null) rb.gameObject.layer = CityLayers.Corpse;
                return;
            }
            bool still = HumanRagdoll.Still(_bodies, 0.5f);
            if (_since >= _downFor && (still || _since > _downFor + 3f)) GetUp(hips);
        }

        void GetUp(Transform hips)
        {
            // Where they lie, facing the way their body points.
            var at = HumanRagdoll.GroundUnder(hips.position);
            var chest = _rig.Chest != null ? _rig.Chest : _rig.Spine;
            var along = chest != null ? chest.position - hips.position : _t.transform.forward;
            along.y = 0f;
            var rot = along.sqrMagnitude > 0.01f ? Quaternion.LookRotation(along.normalized, Vector3.up) : _t.transform.rotation;

            // Remember the lying pose (world space for the hips; the limbs' own rotations) for the blend.
            var bones = new List<Transform>();
            foreach (var b in new[] { _rig.Hips, _rig.Spine, _rig.Chest, _rig.Neck, _rig.Head, _rig.LUpperArm, _rig.LForeArm, _rig.LHand, _rig.RUpperArm, _rig.RForeArm, _rig.RHand, _rig.LThigh, _rig.LShin, _rig.LFoot, _rig.RThigh, _rig.RShin, _rig.RFoot })
                if (b != null && !bones.Contains(b)) bones.Add(b);
            var hipsWorldRot = hips.rotation;
            _blendHipsFrom = hips.position;
            HumanRagdoll.Remove(_bodies);
            _bodies = null;
            // Not inside the wall or car it came to rest against.
            if (SafeSpot.Find(at, _t.Radius, _t.Height * 0.94f, 3f, _t.transform, out var free)) at = free;

            if (!_t.IsRemote)
            {
                if (_t.Controller != null) _t.Controller.enabled = false;
                _t.transform.SetPositionAndRotation(at, rot);
                if (_t.Controller != null) _t.Controller.enabled = _t.IsAlive;
            }
            Reattach();
            _blendBones = bones.ToArray();
            _blendFrom = new Quaternion[_blendBones.Length];
            for (int i = 0; i < _blendBones.Length; i++)
                _blendFrom[i] = _blendBones[i] == hips && hips.parent != null ? Quaternion.Inverse(hips.parent.rotation) * hipsWorldRot : _blendBones[i].localRotation;
            _blendT = 0f;
            _down = false;
        }

        /// <summary>Puts the model back under its fighter and its animation back on.</summary>
        void Reattach()
        {
            if (_model != null)
            {
                if (_modelParent != null) _model.SetParent(_modelParent, false);
                _model.localPosition = _modelLocalPos;
                _model.localRotation = _modelLocalRot;
                var proxy = _model.GetComponent<RagdollDamageProxy>();
                if (proxy != null) Destroy(proxy);
            }
            foreach (var (a, on) in _animators) if (a != null) a.enabled = on;
            _animators.Clear();
            if (_rig != null) _rig.enabled = true;
            if (_hitCapsule != null) _hitCapsule.enabled = _hitCapsuleWas && _t != null && _t.IsAlive;
        }

        /// <summary>Something went wrong (the body fell out of the world): straight back up, no blend.</summary>
        void EndNow()
        {
            HumanRagdoll.Remove(_bodies);
            _bodies = null;
            Reattach();
            if (_t != null && !_t.IsRemote && _t.Controller != null) _t.Controller.enabled = _t.IsAlive;
            _down = false;
        }

        void LateUpdate()
        {
            if (_blendT < 0f || _blendBones == null) return;
            _blendT += Time.deltaTime;
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_blendT / BlendTime));
            var hips = _rig != null ? _rig.Hips : null;
            if (hips != null) hips.position = Vector3.Lerp(_blendHipsFrom, hips.position, e);
            for (int i = 0; i < _blendBones.Length; i++)
                if (_blendBones[i] != null) _blendBones[i].localRotation = Quaternion.Slerp(_blendFrom[i], _blendBones[i].localRotation, e);
            if (_blendT >= BlendTime) { _blendT = -1f; _blendBones = null; _blendFrom = null; }
        }

        void OnDestroy()
        {
            // The fighter's gone (a mission torn down, a corpse cleaned up): its detached body goes with it.
            if (_model != null && _model.parent == null && (_down || _corpse)) Destroy(_model.gameObject);
        }
    }

    /// <summary>Bullets that hit a limp body (detached from its fighter while it's down) still hurt the fighter.</summary>
    public sealed class RagdollDamageProxy : MonoBehaviour, IDamageable
    {
        public BountyTarget target;
        public bool IsAlive => target != null && target.IsAlive;
        public void TakeDamage(float amount, Vector3 point, Vector3 direction)
        {
            if (target != null) target.TakeDamage(amount, point, direction);
            else if (amount > 0f) BloodFX.Spray(point, direction, 0.3f);
        }
    }
}
