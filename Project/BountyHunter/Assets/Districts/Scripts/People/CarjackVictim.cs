using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Districts
{
    /// <summary>
    /// A driver being dragged out of their car by the player (<see cref="CarEntry"/>). They turn to see who opened the
    /// door and get hauled out by the collar. As they clear the door frame the player flings them away and they go
    /// limp: a ragdoll that tumbles and rolls across the road. They lie there a moment, then scramble up (their pose
    /// blends from however they landed) and run, joining the crowd as a fleeing pedestrian.
    /// <list type="bullet">
    /// <item>Shot or run over while they're down: they die there and stay a body (bleeding out).</item>
    /// <item>A driver who was already dead (shot at the wheel, <see cref="DriverBody"/>) is pulled out limp, head lolling,
    /// and dropped on the road as a body that never gets up.</item>
    /// </list>
    /// </summary>
    public sealed class CarjackVictim : MonoBehaviour, IDamageable
    {
        public enum Stage { Pulled, Thrown, Rising, Gone }

        public CarEntry entry;
        public BountyRig rig;
        /// <summary>Already dead (shot at the wheel): no flinch, no struggle, dropped as a body.</summary>
        public bool dead;
        /// <summary>A dead driver's slumped pose, driven from here while they're pulled out.</summary>
        public DeadDriverPose limp;
        /// <summary>Where a dead driver was shot (on a bone, local), for the wound on the body.</summary>
        internal Transform woundBone;
        internal Vector3 woundLocal, woundDir;

        public Stage Current => _stage;
        /// <summary>The ragdoll's bodies while they're down (hips first).</summary>
        public List<Rigidbody> Bodies => _bodies;
        public float ThrownAt => _thrownAt;
        public Vector3 CarAtThrow => _carPos;
        public bool IsAlive => !dead && !_died && _stage != Stage.Gone && rig != null;

        const float StartHealth = 60f, BlendTime = 0.6f;

        Stage _stage;
        List<Rigidbody> _bodies;
        float _thrownAt = -1f, _upAt, _riseT, _health = StartHealth, _runYaw, _fromYaw;
        bool _flinch, _struggle, _landed, _died, _posedHooked;
        Vector3 _carPos;
        List<(GameObject go, int layer)> _layers;

        // Getting up: from the pose they lay in to the animation's, over a moment.
        Transform[] _blendBones;
        Quaternion[] _blendFrom;
        Vector3 _blendHipsFrom;

        void Update()
        {
            if (rig == null) { Destroy(gameObject); return; }
            switch (_stage)
            {
                case Stage.Pulled: Pulled(); break;
                case Stage.Thrown: Down(); break;
                case Stage.Rising: Rise(); break;
            }
        }

        void OnDestroy()
        {
            if (_posedHooked && rig != null) rig.Posed -= OnPosed;
        }

        // ================================================================== hauled out

        void Pulled()
        {
            if (entry == null) { Throw(); return; }
            float t = entry.T;
            var s = entry.VictimPose(t, rig.HipHeight);
            transform.SetPositionAndRotation(s.position, s.rotation);
            rig.Sit = s.sit;
            rig.Down = s.down;
            if (dead)
            {
                // Dead weight: no look, no struggle; hauled up off the wheel by the collar, the head lolling.
                rig.MoveSpeed = 0f;
                rig.HasLookTarget = false;
                if (limp != null)
                {
                    limp.Slump = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(entry.GrabEnd - 0.12f, entry.GrabEnd + 0.2f, t));
                    limp.Limp = Mathf.Clamp01(Mathf.InverseLerp(entry.GrabEnd - 0.15f, entry.GrabEnd + 0.1f, t));
                }
            }
            else
            {
                rig.MoveSpeed = s.moveSpeed;
                var player = CityPlayerDriver.Local;
                rig.HasLookTarget = player != null && t < entry.PullEnd;
                if (rig.HasLookTarget) rig.LookTarget = player.transform.position + Vector3.up * 1.6f;
                if (s.flinch && !_flinch) { _flinch = true; rig.Hit(); }
                if (t >= entry.GrabEnd && !_struggle)
                {
                    _struggle = true;
                    rig.Play(BountyRig.Move.Stagger, entry.PullEnd - entry.GrabEnd + 0.25f, 0.3f);
                }
            }
            if (t >= entry.VictimThrowTime) Throw();
        }

        /// <summary>Flung clear of the door: from here on a ragdoll.</summary>
        void Throw()
        {
            var car = entry != null ? entry.Vehicle : null;
            _carPos = car != null ? car.transform.position : transform.position + transform.forward;
            var dir = entry != null ? entry.ThrowDirection : -transform.forward;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : -transform.forward;
            if (dead)
            {
                DropDead(dir * Random.Range(2.2f, 2.8f) + Vector3.up * 0.5f, car != null ? car.Colliders : null);
                return;
            }
            var vel = dir * Random.Range(3.6f, 4.6f) + Vector3.up * Random.Range(1.1f, 1.6f);
            rig.HasLookTarget = false;
            Remember();
            _bodies = HumanRagdoll.Make(rig, vel, false);
            _thrownAt = Time.time;
            if (_bodies == null || _bodies.Count == 0)
            {
                // No skeleton to throw (shouldn't happen with town folk): they just run.
                _bodies = null;
                Restore();
                Run();
                return;
            }
            HumanRagdoll.Ignore(_bodies, car != null ? car.Colliders : null);
            // Flung by the collar: the shoulders lead, the feet trail, the body pitches over the way it's thrown and spins.
            foreach (var rb in _bodies)
            {
                var b = rb.transform;
                if (b == rig.Chest || b == rig.Head || b == rig.LUpperArm || b == rig.RUpperArm) rb.linearVelocity += dir * 1.1f;
                else if (b == rig.LShin || b == rig.RShin || b == rig.LFoot || b == rig.RFoot) rb.linearVelocity -= dir * 0.6f;
            }
            _bodies[0].angularVelocity = Vector3.Cross(Vector3.up, dir) * Random.Range(2.5f, 4f) + Vector3.up * Random.Range(-2.5f, 2.5f);
            float earliest = entry != null ? entry.StartTime + entry.VictimUpTime : Time.time + 1.6f;
            _upAt = Mathf.Max(Time.time + 1.3f, earliest) + Random.Range(-0.2f, 0.5f);
            _stage = Stage.Thrown;
            PedestrianSystem.Alarm(transform.position, 25f);
        }

        // ================================================================== on the ground

        void Down()
        {
            var hips = rig.Hips;
            if (hips == null || !HumanRagdoll.IsFinite(hips.position) || hips.position.y < -200f) { Destroy(gameObject); return; }
            float since = Time.time - _thrownAt;
            if (!_landed && since > 0.3f)
            {
                _landed = true;
                BloodFX.Thud(hips.position, 0.3f);
            }
            if (RunOver()) return;
            bool still = HumanRagdoll.Still(_bodies, 0.45f);
            if ((Time.time >= _upAt && still) || Time.time > _upAt + 2.5f) GetUp();
        }

        /// <summary>A car (any car, moving) going over them while they're down.</summary>
        bool RunOver()
        {
            var hips = rig.Hips.position;
            var all = CityVehicle.All;
            for (int i = 0; i < all.Count; i++)
            {
                var v = all[i];
                if (v == null || v.Model == null) continue;
                var vel = v.Velocity;
                vel.y = 0f;
                float sp = vel.magnitude;
                if (sp < 3f) continue;
                var local = v.transform.InverseTransformPoint(hips);
                if (Mathf.Abs(local.x) > v.Model.HalfWidth + 0.25f || Mathf.Abs(local.z) > v.Model.HalfLength + 0.25f || local.y < -1f || local.y > 1.6f) continue;
                foreach (var rb in _bodies) if (rb != null) rb.linearVelocity += vel * 0.6f + Vector3.up * 1.2f;
                HumanRagdoll.Ignore(_bodies, v.Colliders);
                BloodFX.Impact(hips, vel, Mathf.Clamp01(sp / 16f));
                BloodFX.Thud(hips, Mathf.Clamp01(sp / 20f));
                if (v.State == CityVehicle.Mode.Local) CarDamage.Of(v).Hit(1f + sp * 0.08f, hips);
                Die(hips, vel, true);
                return true;
            }
            return false;
        }

        public void TakeDamage(float amount, Vector3 point, Vector3 direction)
        {
            if (!IsAlive || _stage != Stage.Thrown)
            {
                if (amount > 0f) BloodFX.Spray(point, direction, 0.3f);
                return;
            }
            if (rig.Head != null && (point - DriverBody.SkullCentre(rig)).sqrMagnitude < 0.16f * 0.16f) amount *= DriverBody.HeadMultiplier;
            amount = Mathf.Max(0f, amount);
            _health -= amount;
            BloodFX.Spray(point, direction, Mathf.Clamp01(amount / 45f));
            Bleeder.For(gameObject, rig)?.AddWound(point, direction, Mathf.Clamp(amount / 40f, 0.3f, 1f));
            if (_health <= 0f) Die(point, direction, false);
            else _upAt += 0.8f;   // hurt: they stay down a little longer
        }

        void Die(Vector3 point, Vector3 dir, bool byCar)
        {
            if (_died) return;
            _died = true;
            gameObject.name = "Dead Pedestrian";
            Lay(gameObject, rig, _bodies, null, default, default, byCar);
            PedestrianSystem.RaiseKilled(point, byCar);
            PedestrianSystem.Alarm(point, 45f);
            _stage = Stage.Gone;
            Destroy(this);
        }

        /// <summary>A dead driver goes down as a body moving at <paramref name="velocity"/> (it never gets up).</summary>
        internal void DropDead(Vector3 velocity, IReadOnlyList<Collider> ignore)
        {
            dead = true;
            if (limp != null) { Destroy(limp); limp = null; }
            if (_thrownAt < 0f) _thrownAt = Time.time;
            rig.HasLookTarget = false;
            _bodies = HumanRagdoll.Make(rig, velocity, false);
            if (_bodies != null && _bodies.Count > 0)
            {
                HumanRagdoll.Ignore(_bodies, ignore);
                var flat = new Vector3(velocity.x, 0f, velocity.z);
                if (flat.sqrMagnitude > 1e-4f) _bodies[0].angularVelocity = Vector3.Cross(Vector3.up, flat.normalized) * 1.6f;
            }
            else rig.Die();
            Lay(gameObject, rig, _bodies, woundBone, woundLocal, woundDir, false);
            BloodFX.Thud(transform.position + Vector3.up * 0.3f, 0.25f);
            _stage = Stage.Gone;
            Destroy(this);
        }

        /// <summary>Makes a ragdolled person a body: it comes to rest, bleeds out, and is cleaned up later.</summary>
        static void Lay(GameObject go, BountyRig rig, List<Rigidbody> bodies, Transform woundBone, Vector3 woundLocal, Vector3 woundDir, bool byCar)
        {
            var corpse = go.AddComponent<Corpse>();
            corpse.bodies = bodies;
            corpse.hips = rig.Hips != null ? rig.Hips : go.transform;
            var bleeder = Bleeder.For(go, rig);
            if (bleeder == null) return;
            if (woundBone != null) bleeder.AddWound(woundBone.TransformPoint(woundLocal), woundBone.TransformDirection(woundDir), 0.8f);
            if (byCar) bleeder.AddCarWounds();
            bleeder.Die(corpse);
        }

        // ================================================================== back on their feet

        void GetUp()
        {
            var hips = rig.Hips;
            var at = HumanRagdoll.GroundUnder(hips.position);
            var chest = rig.Chest != null ? rig.Chest : rig.Spine;
            var along = chest != null ? chest.position - hips.position : transform.forward;
            along.y = 0f;
            var rot = along.sqrMagnitude > 0.01f ? Quaternion.LookRotation(along.normalized, Vector3.up) : transform.rotation;

            // Remember the lying pose (world space for the hips, the limbs' own rotations) for the blend.
            var bones = new List<Transform>();
            foreach (var b in new[] { rig.Hips, rig.Spine, rig.Chest, rig.Neck, rig.Head, rig.LUpperArm, rig.LForeArm, rig.LHand, rig.RUpperArm, rig.RForeArm, rig.RHand, rig.LThigh, rig.LShin, rig.LFoot, rig.RThigh, rig.RShin, rig.RFoot })
                if (b != null && !bones.Contains(b)) bones.Add(b);
            var hipsWorldRot = hips.rotation;
            _blendHipsFrom = hips.position;
            HumanRagdoll.Remove(_bodies);
            _bodies = null;
            Restore();
            // Not inside the car or wall they came to rest against.
            if (SafeSpot.Find(at, 0.3f, 1.7f, 3f, transform, out var free)) at = free;
            transform.SetPositionAndRotation(at, rot);
            rig.enabled = true;
            rig.Sit = rig.Down = 0f;
            rig.MoveSpeed = 0f;
            _blendBones = bones.ToArray();
            _blendFrom = new Quaternion[_blendBones.Length];
            for (int i = 0; i < _blendBones.Length; i++)
                _blendFrom[i] = _blendBones[i] == hips && hips.parent != null ? Quaternion.Inverse(hips.parent.rotation) * hipsWorldRot : _blendBones[i].localRotation;
            if (!_posedHooked) { rig.Posed += OnPosed; _posedHooked = true; }
            rig.Play(BountyRig.Move.Stagger, BlendTime + 0.5f, 0.25f);
            _fromYaw = rot.eulerAngles.y;
            var away = at - _carPos;
            away.y = 0f;
            _runYaw = away.sqrMagnitude > 0.01f ? Quaternion.LookRotation(away.normalized, Vector3.up).eulerAngles.y : _fromYaw + 180f;
            _riseT = 0f;
            _stage = Stage.Rising;
        }

        void Rise()
        {
            _riseT += Time.deltaTime;
            // Up, then a turn away from the car into a run.
            float turn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BlendTime * 0.8f, BlendTime + 0.4f, _riseT));
            transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(_fromYaw, _runYaw, turn), 0f);
            rig.MoveSpeed = turn * 2.5f;
            if (_riseT >= BlendTime + 0.45f) Run();
        }

        void OnPosed()
        {
            if (_stage != Stage.Rising || _blendBones == null) return;
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_riseT / BlendTime));
            if (e >= 1f) return;
            var hips = rig.Hips;
            if (hips != null) hips.position = Vector3.Lerp(_blendHipsFrom, hips.position, e);
            for (int i = 0; i < _blendBones.Length; i++)
                if (_blendBones[i] != null) _blendBones[i].localRotation = Quaternion.Slerp(_blendFrom[i], _blendBones[i].localRotation, e);
        }

        /// <summary>Off they go, into the crowd (the body moves to its new pedestrian; or it goes with us).</summary>
        void Run()
        {
            if (_posedHooked && rig != null) { rig.Posed -= OnPosed; _posedHooked = false; }
            _stage = Stage.Gone;
            enabled = false;
            PedestrianSystem.AdoptFleeing(rig, _carPos);
            Destroy(gameObject);
        }

        // ================================================================== layers

        // The ragdoll puts the bones on the Corpse layer (wheels, cameras and prompts look through it); a body that
        // gets up again goes back to its own layers.
        void Remember()
        {
            _layers = new List<(GameObject, int)>();
            foreach (var t in rig.GetComponentsInChildren<Transform>(true)) _layers.Add((t.gameObject, t.gameObject.layer));
        }

        void Restore()
        {
            if (_layers == null) return;
            foreach (var (go, layer) in _layers) if (go != null) go.layer = layer;
        }
    }
}
