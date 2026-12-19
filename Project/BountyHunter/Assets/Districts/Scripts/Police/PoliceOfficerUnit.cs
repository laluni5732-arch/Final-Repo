using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Districts
{
    /// <summary>
    /// One officer of a backup unit: a uniformed person with a sidearm who covers the hunter, moves up to get a line
    /// on a bounty subject that's fighting nearby and shoots at it (two-handed stance, muzzle flash, tracer, shot
    /// sound). Bosses can fight them back (they're an <see cref="IBountyHunter"/>): body armour soaks part of each
    /// hit, and an officer who takes too much goes down until the unit leaves.
    /// </summary>
    public sealed class PoliceOfficerUnit : IBountyHunter
    {
        public const float MaxHealth = 260f, Walk = 1.7f, Run = 4.2f;

        public readonly string Name;
        public readonly int Index;
        public float Health { get; private set; } = MaxHealth;
        public bool Down { get; private set; }
        /// <summary>Back in the cruiser.</summary>
        public bool Gone { get; private set; }
        /// <summary>What they're doing, for the Police app ("Covering you", "Engaging Warrok"...).</summary>
        public string Activity { get; private set; } = "Arriving";
        public BountyTarget Target { get; private set; }
        /// <summary>Fired in the last moment (the unit raises a pedestrian alarm).</summary>
        public bool Firing => Time.time - _lastShot < 0.3f;

        readonly PoliceBackupCall _call;
        readonly BountyRig _rig;
        readonly GameObject _go;
        ItemInstance _gun;
        Light _flash;
        Quaternion _rFore0, _lFore0;
        Vector3 _vel, _push, _aimDir, _returnTo;
        float _down01, _nextPick, _nextSight, _nextShot, _lastShot = -99f, _flashT, _aimW;
        int _shotsLeft;
        bool _sees, _returning;

        static readonly RaycastHit[] Hits = new RaycastHit[8];
        static ItemDefinition _sidearm;
        static Material _tracerMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _sidearm = null; _tracerMat = null; }

        /// <summary>A plain pistol for the officers (only its model is used; it's never in an inventory).</summary>
        static ItemDefinition Sidearm
        {
            get
            {
                if (_sidearm != null) return _sidearm;
                _sidearm = ScriptableObject.CreateInstance<ItemDefinition>();
                _sidearm.name = "Police Sidearm";
                _sidearm.hideFlags = HideFlags.DontSave;
                _sidearm.displayName = "Police Sidearm";
                _sidearm.iconShape = ItemIconShape.Pistol;
                _sidearm.iconTint = new Color(0.32f, 0.5f, 1f);
                return _sidearm;
            }
        }

        public Transform Root { get; }

        // ================================================================== IBountyHunter

        public bool Targetable => !Gone && !Down && Root != null && Root.gameObject.activeInHierarchy;
        public bool Alive => !Down;
        public float Noticeability => 0.85f;
        public Vector3 EyePosition => Root != null ? Root.position + Vector3.up * 1.62f : Vector3.zero;
        public Vector3 Velocity => _vel;

        public bool TakeHit(float damage, Vector3 point, Vector3 knockback)
        {
            if (!Targetable || damage <= 0f) return false;
            Health -= damage * 0.6f;   // body armour
            _push += new Vector3(knockback.x, 0f, knockback.z) * 0.6f;
            _rig.Hit();
            if (Health <= 0f) GoDown();
            return true;
        }

        // ================================================================== life

        PoliceOfficerUnit(PoliceBackupCall call, int index, string name, Vector3 at, Quaternion rot)
        {
            _call = call;
            Index = index;
            Name = name;
            _go = new GameObject(name);
            Root = _go.transform;
            Root.SetParent(call.transform, true);
            Root.SetPositionAndRotation(at, rot);
            _rig = HumanFactory.Create(HumanFactory.Staff(Outfit.Police, 900 + index * 37 + Random.Range(0, 5000)), Root);
            if (_rig.RForeArm != null) _rFore0 = _rig.RForeArm.localRotation;
            if (_rig.LForeArm != null) _lFore0 = _rig.LForeArm.localRotation;
            try
            {
                _gun = ItemInstance.Create(Sidearm, Root, _go.layer, true, "Sidearm");
            }
            catch (System.Exception e) { Debug.LogException(e); _gun = null; }
            var fl = new GameObject("Muzzle Flash");
            fl.transform.SetParent(Root, false);
            _flash = fl.AddComponent<Light>();
            _flash.type = LightType.Point;
            _flash.range = 6f;
            _flash.intensity = 0f;
            _flash.color = new Color(1f, 0.78f, 0.45f);
            _flash.shadows = LightShadows.None;
            _flash.enabled = false;
            _aimDir = LowReady;
            _shotsLeft = Random.Range(5, 9);
            _rig.Posed += OnPosed;
            BountyHunters.Register(this);
            MinimapMarker.Add(_go, MinimapIcon.Dot, PoliceDispatch.Blue, "", name, false, 11f, 4);
            SnapToGround();
        }

        internal static PoliceOfficerUnit Create(PoliceBackupCall call, int index, string name, Vector3 at, Quaternion rot) =>
            new PoliceOfficerUnit(call, index, name, at, rot);

        internal void Dispose()
        {
            BountyHunters.Unregister(this);
            if (_rig != null) _rig.Posed -= OnPosed;
            _gun?.Destroy();
            _gun = null;
            if (_go != null) Object.Destroy(_go);
        }

        void GoDown()
        {
            if (Down) return;
            Down = true;
            Health = 0f;
            Target = null;
            Activity = "Down";
            PoliceDispatch.Radio($"{_call.Unit}: officer down! {Name} is hit!", alert: true);
        }

        /// <summary>The unit's leaving: back to the cruiser (anyone down gets up, hurt).</summary>
        internal void ReturnTo(Vector3 door)
        {
            _returning = true;
            _returnTo = door;
            Target = null;
            if (Down)
            {
                Down = false;
                Health = MaxHealth * 0.25f;
            }
            Activity = "Heading back to the cruiser";
        }

        /// <summary>Into the car (out of the world).</summary>
        internal void GetIn()
        {
            if (Gone) return;
            Gone = true;
            BountyHunters.Unregister(this);
            if (_go != null) _go.SetActive(false);
        }

        // ================================================================== per frame

        Vector3 LowReady => Root != null ? (Root.forward * 0.62f - Vector3.up * 0.78f).normalized : Vector3.down;

        internal void Tick(float dt, List<BountyTarget> hostiles, Vector3 player, Vector3 awayFromCar)
        {
            if (Gone || Root == null) return;
            _flashT = Mathf.MoveTowards(_flashT, 0f, dt * 20f);
            _flash.enabled = _flashT > 0f;
            _flash.intensity = _flashT * 5f;

            // Lying down / getting up.
            _down01 = Mathf.MoveTowards(_down01, Down ? 1f : 0f, dt * (Down ? 2.6f : 1.1f));
            _rig.Down = Mathf.SmoothStep(0f, 1f, _down01);
            if (Down || _down01 > 0.05f)
            {
                _rig.MoveSpeed = 0f;
                _rig.HasLookTarget = false;
                if (_gun != null) _gun.SetVisible(false);
                return;
            }
            if (_gun != null) _gun.SetVisible(true);

            Vector3 goal;
            float speed;
            Vector3 face;
            bool engaging = false;
            if (_returning)
            {
                goal = _returnTo;
                speed = Walk * 1.3f;
                face = _returnTo - Root.position;
                if (Flat(_returnTo - Root.position).magnitude < 0.7f) { GetIn(); return; }
            }
            else
            {
                if (Time.time >= _nextPick) { _nextPick = Time.time + 0.5f; Target = Pick(hostiles, player); }
                if (Target != null && !Target.IsAlive) Target = null;
                if (Target != null && Time.time >= _nextSight)
                {
                    _nextSight = Time.time + 0.25f;
                    _sees = Visible(EyePosition, Target.ChestPosition, Target.transform);
                }

                if (Target != null)
                {
                    var toT = Flat(Target.transform.position - Root.position);
                    float d = toT.magnitude;
                    var dir = d > 0.01f ? toT / d : Root.forward;
                    string who = Target.Definition != null ? Target.Definition.subjectName : "the suspect";
                    face = dir;
                    if (!_sees)
                    {
                        // Get a line on it from beside the hunter.
                        var across = Vector3.Cross(Vector3.up, Flat(Target.transform.position - player).normalized);
                        goal = player + across * (Index == 0 ? 3.5f : -3.5f);
                        speed = Run;
                        Activity = "Moving up on " + who;
                    }
                    else if (d > 24f) { goal = Root.position + dir * (d - 18f); speed = Run; Activity = "Closing in on " + who; engaging = true; }
                    else if (d < 6f) { goal = Root.position - dir * 3f; speed = Walk; Activity = "Backing off from " + who; engaging = true; }
                    else { goal = Root.position; speed = 0f; Activity = "Engaging " + who; engaging = true; }
                }
                else
                {
                    // Cover the hunter: stand off to their sides, facing away from the car.
                    var post = player + Quaternion.Euler(0f, Index == 0 ? -70f : 70f, 0f) * awayFromCar * 3.2f;
                    goal = post;
                    float d = Flat(post - Root.position).magnitude;
                    speed = d > 7f ? Run : Walk;
                    face = d > 1f ? post - Root.position : Quaternion.Euler(0f, Index == 0 ? -35f : 35f, 0f) * awayFromCar;
                    Activity = "Covering you";
                }
            }

            Move(goal, speed, face, dt);

            // Aim: on the target when engaging, else low ready.
            _aimW = Mathf.MoveTowards(_aimW, engaging ? 1f : 0f, dt * 4f);
            var want = engaging && Target != null ? (Target.ChestPosition - Chest).normalized : LowReady;
            _aimDir = Vector3.Slerp(_aimDir, want, dt * 9f);
            _rig.HasLookTarget = true;
            _rig.LookTarget = Target != null ? Target.HeadPosition : player + Vector3.up * 1.5f;

            if (engaging && _sees && Target != null && Time.time >= _nextShot && Vector3.Angle(_aimDir, want) < 12f) Fire();
        }

        Vector3 Chest => _rig.Chest != null ? _rig.Chest.position : Root.position + Vector3.up * 1.35f;

        /// <summary>Nearest live subject that's in the fight (or close to the hunter).</summary>
        BountyTarget Pick(List<BountyTarget> hostiles, Vector3 player)
        {
            if (hostiles == null) return null;
            BountyTarget best = null;
            float bestScore = float.MaxValue;
            foreach (var h in hostiles)
            {
                if (h == null || !h.IsAlive) continue;
                float toPlayer = Flat(h.transform.position - player).magnitude;
                if (!h.Engaged && toPlayer > 28f) continue;
                float score = Flat(h.transform.position - Root.position).magnitude;
                if (h == Target) score -= 5f;
                if (score < bestScore) { bestScore = score; best = h; }
            }
            return best != null && bestScore < 55f ? best : null;
        }

        void Fire()
        {
            if (_shotsLeft <= 0)
            {
                // Magazine change.
                _shotsLeft = Random.Range(6, 10);
                _nextShot = Time.time + 1.7f;
                return;
            }
            _shotsLeft--;
            _nextShot = Time.time + Random.Range(0.7f, 1.3f);
            _lastShot = Time.time;
            var muzzle = _gun != null ? _gun.MuzzlePosition : EyePosition - Vector3.up * 0.3f + Root.forward * 0.6f;
            var aim = Target.ChestPosition + Random.insideUnitSphere * 0.25f;
            float dist = Vector3.Distance(muzzle, aim);
            bool hit = Random.value < Mathf.Lerp(0.7f, 0.3f, Mathf.InverseLerp(8f, 40f, dist));
            var end = hit ? aim : aim + Random.onUnitSphere * Random.Range(0.7f, 1.6f) + (aim - muzzle).normalized * 6f;
            var dir = (end - muzzle).normalized;
            if (Physics.Linecast(muzzle, end, out var h, ~(1 << BountyStudio.Layer), QueryTriggerInteraction.Ignore))
            {
                end = h.point;
                hit = h.collider.transform.IsChildOf(Target.transform);
            }
            if (hit)
            {
                float dmg = PoliceDispatch.OfficerDamage;
                if (Target.IsRemote) Target.TakeDamage(dmg, end, dir);           // a crewmate's bounty: its owner applies it
                else Target.ApplyNetworkDamage(dmg, end, dir, this);             // ours: and it turns on this officer
            }
            _flashT = 1f;
            _flash.transform.position = muzzle;
            BountyFX.Sound(HUDAudio.Shot, muzzle, 0.75f, Random.Range(1.05f, 1.2f));
            Tracer(muzzle, end);
        }

        void Move(Vector3 goal, float speed, Vector3 face, float dt)
        {
            var to = Flat(goal - Root.position);
            float d = to.magnitude;
            if (d < 0.35f || speed <= 0f) _vel = Vector3.Lerp(_vel, Vector3.zero, dt * 8f);
            else
            {
                var dir = Steer(to / d);
                float sp = Mathf.Min(speed, d * 2.2f + 0.4f);
                _vel = Vector3.Lerp(_vel, dir * sp, dt * 6f);
            }
            Root.position += (_vel + _push) * dt;
            _push = Vector3.MoveTowards(_push, Vector3.zero, dt * 14f);
            SnapToGround();
            face = Flat(face);
            if (face.sqrMagnitude > 1e-4f)
                Root.rotation = Quaternion.RotateTowards(Root.rotation, Quaternion.LookRotation(face.normalized, Vector3.up), 420f * dt);
            float v = _vel.magnitude;
            _rig.MoveSpeed = v;
            _rig.MoveSign = Vector3.Dot(_vel, Root.forward) < -0.2f ? -1f : 1f;
        }

        /// <summary>Whisker avoidance: the closest free direction to <paramref name="want"/>.</summary>
        Vector3 Steer(Vector3 want)
        {
            var o = Root.position + Vector3.up * 0.55f;
            float[] tries = { 0f, 35f, -35f, 70f, -70f, 110f, -110f };
            foreach (var a in tries)
            {
                var d = Quaternion.Euler(0f, a, 0f) * want;
                if (!BlockedBy(o, d, 1.1f)) return d;
            }
            return want;
        }

        static bool BlockedBy(Vector3 o, Vector3 d, float len)
        {
            int n = Physics.RaycastNonAlloc(o, d, Hits, len, ~(1 << BountyStudio.Layer), QueryTriggerInteraction.Ignore);
            var player = CityPlayerController.Active != null ? CityPlayerController.Active.transform : null;
            for (int i = 0; i < n; i++)
            {
                var t = Hits[i].collider.transform;
                if (player != null && t.IsChildOf(player)) continue;   // slip past the hunter
                if (t.GetComponentInParent<BountyTarget>() != null) continue;   // the fight isn't a wall
                return true;
            }
            return false;
        }

        void SnapToGround()
        {
            var o = Root.position + Vector3.up * 1.1f;
            int n = Physics.RaycastNonAlloc(o, Vector3.down, Hits, 3f, ~(1 << BountyStudio.Layer), QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            var player = CityPlayerController.Active != null ? CityPlayerController.Active.transform : null;
            for (int i = 0; i < n; i++)
            {
                var t = Hits[i].collider.transform;
                if (player != null && t.IsChildOf(player)) continue;
                if (t.GetComponentInParent<BountyTarget>() != null || t.GetComponentInParent<CityVehicle>() != null) continue;
                if (Hits[i].distance < best) best = Hits[i].distance;
            }
            if (best < float.MaxValue) Root.position = new Vector3(Root.position.x, o.y - best, Root.position.z);
        }

        static bool Visible(Vector3 from, Vector3 to, Transform target)
        {
            if (!Physics.Linecast(from, to, out var hit, ~(1 << BountyStudio.Layer), QueryTriggerInteraction.Ignore)) return true;
            return hit.collider.transform.IsChildOf(target);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        // ================================================================== pose

        /// <summary>After the body's walk pose: arms out to the sidearm (two-handed), the gun along the aim.</summary>
        void OnPosed()
        {
            if (_gun == null || Down || Gone || _down01 > 0.05f) return;
            var up = Vector3.up;
            var aim = _aimDir.sqrMagnitude > 0.01f ? _aimDir.normalized : LowReady;
            if (_rig.RForeArm != null) _rig.RForeArm.localRotation = _rFore0;
            if (_rig.LForeArm != null) _rig.LForeArm.localRotation = _lFore0;
            float reach = ArmLength(_rig.RUpperArm, _rig.RForeArm, _rig.RHand);
            var right = Vector3.Cross(up, aim).normalized;
            if (right.sqrMagnitude < 0.01f) right = Root.right;
            var grip = Chest + aim * reach * Mathf.Lerp(0.62f, 0.8f, _aimW) + Root.right * 0.03f - up * Mathf.Lerp(0.1f, 0.06f, _aimW);
            PointArm(_rig.RUpperArm, _rig.RHand, grip);
            PointArm(_rig.LUpperArm, _rig.LHand, grip - right * 0.04f - aim * 0.04f);
            if (_rig.RHand == null) return;
            var rot = Quaternion.LookRotation(aim, up);
            var hand = _rig.RHand.position + aim * 0.05f;
            _gun.Root.rotation = rot;
            _gun.Root.position = hand - rot * _gun.Model.right.point;
            _gun.Root.localScale = Vector3.one;
        }

        static float ArmLength(Transform upper, Transform fore, Transform hand)
        {
            if (upper == null || fore == null || hand == null) return 0.55f;
            return Vector3.Distance(upper.position, fore.position) + Vector3.Distance(fore.position, hand.position);
        }

        static void PointArm(Transform upper, Transform hand, Vector3 target)
        {
            if (upper == null || hand == null) return;
            var cur = hand.position - upper.position;
            var want = target - upper.position;
            if (cur.sqrMagnitude < 1e-6f || want.sqrMagnitude < 1e-6f) return;
            upper.rotation = Quaternion.FromToRotation(cur, want) * upper.rotation;
        }

        // ================================================================== effects

        void Tracer(Vector3 from, Vector3 to)
        {
            if (_tracerMat == null) _tracerMat = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave };
            var go = new GameObject("Police Tracer") { hideFlags = HideFlags.DontSave };
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = _tracerMat;
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.startWidth = 0.022f;
            line.endWidth = 0.008f;
            line.startColor = new Color(1f, 0.95f, 0.8f, 0.9f);
            line.endColor = new Color(1f, 0.7f, 0.35f, 0.5f);
            Object.Destroy(go, 0.06f);
        }
    }
}
