using System.Collections.Generic;
using UnityEngine;

namespace Bounties
{
    /// <summary>
    /// Animates a humanoid character without any animation clips: arms down from the T-pose, breathing idle,
    /// walk / run cycle, melee swings, ability poses (slam, roar, crouch, leap, spit), hit flinch and a death fall.
    /// With <see cref="Expressive"/> on (bosses) it also does a fight stance, idle weight shifts and fidgets,
    /// stepping while turning on the spot, hooks / uppercuts / kicks / combos / claw swipes / stomps / taunts,
    /// directional hit reactions and three different death falls.
    /// Works with Mixamo rigs and any Humanoid avatar. If the bounty has an Animator Controller, that drives the
    /// character instead and this just feeds it parameters (Speed, Attack, Hit, Ability, AbilityIndex, Dead).
    /// </summary>
    public class BountyRig : MonoBehaviour
    {
        // Append only: co-op sends moves as a byte.
        public enum Move { None, Attack, Slam, Roar, Crouch, Leap, Spit, Stagger, Hook, Uppercut, Kick, Combo, Taunt, Stomp, Swipe }

        /// <summary>A move started (move, duration, impact). Co-op mirrors these to the other players' copies.</summary>
        public event System.Action<Move, float, float> Played;

        /// <summary>The character root (whose forward is "forward" for the poses).</summary>
        public Transform Root;
        /// <summary>Horizontal speed in m/s (set every frame by the owner).</summary>
        public float MoveSpeed;
        /// <summary>-1 while walking backwards (the leg cycle runs in reverse).</summary>
        public float MoveSign = 1f;
        /// <summary>Metres per step.</summary>
        public float Stride = 0.9f;
        /// <summary>Degrees of permanent forward hunch.</summary>
        public float Hunch = 6f;
        public Vector3 LookTarget;
        public bool HasLookTarget;
        /// <summary>0 standing .. 1 sitting (thighs forward, shins down, leaning back a little), e.g. in a car seat.</summary>
        public float Sit;
        /// <summary>
        /// 0 .. 1 astride a motorbike: knees apart and forward along the tank, feet back on the pegs, leaning into
        /// the bars. Used instead of <see cref="Sit"/>.
        /// </summary>
        public float Straddle;
        /// <summary>
        /// 0 standing .. 1 lying flat on the back, arms at the sides (downed on the street, on a stretcher or in a
        /// hospital bed). Unlike <see cref="Die"/> it can go back to 0, and the body gets up again.
        /// </summary>
        public float Down;
        /// <summary>Pose every frame even when far from the main camera (portrait and character-select studios).</summary>
        public bool AlwaysPose;
        /// <summary>Boss acting: fight stance, idle fidgets, turning steps, dramatic hit reactions and deaths.</summary>
        public bool Expressive;
        /// <summary>Monster body language (claws out, chest pounding, sniffing) instead of a boxer's.</summary>
        public bool Beastly;
        /// <summary>0 relaxed .. 1 in a fight (raised guard, bent knees). Only with <see cref="Expressive"/>.</summary>
        public float Combat;
        /// <summary>
        /// Raised every frame right after the procedural pose is applied (before a death fall tips the body over):
        /// the place to add IK such as hands on a held weapon.
        /// </summary>
        public event System.Action Posed;
        /// <summary>Height of the hips above the root in the rest pose (world units).</summary>
        public float HipHeight => _hipH;

        public Transform Hips, Spine, Chest, Neck, Head;
        public Transform LUpperArm, LForeArm, LHand, RUpperArm, RForeArm, RHand;
        public Transform LThigh, LShin, LFoot, RThigh, RShin, RFoot;

        public bool IsHumanoid => Hips != null && LThigh != null && RThigh != null && LShin != null && RShin != null &&
                                  LUpperArm != null && RUpperArm != null && LForeArm != null && RForeArm != null;
        public bool IsDead => _deadT >= 0f;
        public bool UsesAnimator => _useAnimator;

        Animator _animator;
        bool _useAnimator, _ready;
        readonly HashSet<string> _params = new HashSet<string>();
        Transform[] _bones;
        Quaternion[] _rest;
        Vector3 _hipsRestPos, _modelRestPos;
        Quaternion _modelRestRot;
        float _hipH = 1f, _phase, _moveW, _hitT, _deadT = -1f, _time;
        Move _move;
        float _moveStart, _moveDur = 1f, _impact = 0.5f;
        float _side = 1f;   // which hand swings (+1 right, -1 left)

        // Expressive extras
        float _combatW, _turnW, _lastYaw, _hitStrength = 0.6f;
        Vector3 _hitLocal;            // direction the last hit travelled, character space (zero = unknown)
        int _deathStyle;              // 0 backwards, 1 to the knees then face down, 2 spinning sideways
        float _deathSide = 1f;
        int _fidget = -1;
        float _fidgetStart, _fidgetDur, _nextFidget = 4f;
        bool _yawInit;

        // Posing cost: characters nobody sees aren't posed every frame, far ones at a lower rate.
        Renderer[] _bodyRenderers;
        float _pendingDt;
        int _slot = -1;
        static int _nextSlot;

        // ------------------------------------------------------------------ setup

        /// <summary>Finds the bones and remembers the rest pose. Call once after the model is placed and scaled.</summary>
        public void Init(Transform root, RuntimeAnimatorController controller)
        {
            Root = root != null ? root : transform.parent;
            _animator = GetComponentInChildren<Animator>();
            FindBones();
            _modelRestPos = transform.localPosition;
            _modelRestRot = transform.localRotation;

            if (controller != null && _animator != null)
            {
                _animator.runtimeAnimatorController = controller;
                _animator.applyRootMotion = false;
                _animator.enabled = true;
                foreach (var p in _animator.parameters) _params.Add(p.name);
                _useAnimator = true;
                _ready = true;
                return;
            }
            if (_animator != null) _animator.enabled = false;   // procedural: nothing else may write the bones

            var list = new List<Transform>();
            foreach (var b in new[] { Hips, Spine, Chest, Neck, Head, LUpperArm, LForeArm, LHand, RUpperArm, RForeArm, RHand, LThigh, LShin, LFoot, RThigh, RShin, RFoot })
                if (b != null && !list.Contains(b)) list.Add(b);
            _bones = list.ToArray();
            _rest = new Quaternion[_bones.Length];
            for (int i = 0; i < _bones.Length; i++) _rest[i] = _bones[i].localRotation;
            if (Hips != null)
            {
                _hipsRestPos = Hips.localPosition;
                _hipH = Mathf.Max(0.3f, Hips.position.y - Root.position.y);
            }
            _ready = true;
        }

        void FindBones()
        {
            bool human = _animator != null && _animator.avatar != null && _animator.avatar.isHuman;
            Transform B(HumanBodyBones hb, params string[] names)
            {
                if (human)
                {
                    var t = _animator.GetBoneTransform(hb);
                    if (t != null) return t;
                }
                return FindByName(transform, names);
            }
            Hips = B(HumanBodyBones.Hips, "Hips", "pelvis", "Pelvis");
            Spine = B(HumanBodyBones.Spine, "Spine", "spine_01", "Spine01");
            Chest = B(HumanBodyBones.UpperChest, "Spine2", "spine_03", "UpperChest");
            if (Chest == null) Chest = B(HumanBodyBones.Chest, "Spine1", "spine_02", "Chest");
            Neck = B(HumanBodyBones.Neck, "Neck", "neck_01");
            Head = B(HumanBodyBones.Head, "Head", "head");
            LUpperArm = B(HumanBodyBones.LeftUpperArm, "LeftArm", "upperarm_l", "LeftUpperArm", "L_UpperArm");
            LForeArm = B(HumanBodyBones.LeftLowerArm, "LeftForeArm", "lowerarm_l", "LeftLowerArm", "L_Forearm");
            LHand = B(HumanBodyBones.LeftHand, "LeftHand", "hand_l", "L_Hand");
            RUpperArm = B(HumanBodyBones.RightUpperArm, "RightArm", "upperarm_r", "RightUpperArm", "R_UpperArm");
            RForeArm = B(HumanBodyBones.RightLowerArm, "RightForeArm", "lowerarm_r", "RightLowerArm", "R_Forearm");
            RHand = B(HumanBodyBones.RightHand, "RightHand", "hand_r", "R_Hand");
            LThigh = B(HumanBodyBones.LeftUpperLeg, "LeftUpLeg", "thigh_l", "LeftUpperLeg", "L_Thigh");
            LShin = B(HumanBodyBones.LeftLowerLeg, "LeftLeg", "calf_l", "LeftLowerLeg", "L_Calf");
            LFoot = B(HumanBodyBones.LeftFoot, "LeftFoot", "foot_l", "L_Foot");
            RThigh = B(HumanBodyBones.RightUpperLeg, "RightUpLeg", "thigh_r", "RightUpperLeg", "R_Thigh");
            RShin = B(HumanBodyBones.RightLowerLeg, "RightLeg", "calf_r", "RightLowerLeg", "R_Calf");
            RFoot = B(HumanBodyBones.RightFoot, "RightFoot", "foot_r", "R_Foot");
        }

        /// <summary>Finds a bone whose name (after any "prefix:") matches one of <paramref name="names"/>.</summary>
        static Transform FindByName(Transform root, string[] names)
        {
            var stack = new Stack<Transform>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var t = stack.Pop();
                string n = t.name;
                int colon = n.LastIndexOf(':');
                if (colon >= 0) n = n.Substring(colon + 1);
                foreach (var cand in names)
                    if (string.Equals(n, cand, System.StringComparison.OrdinalIgnoreCase)) return t;
                for (int i = 0; i < t.childCount; i++) stack.Push(t.GetChild(i));
            }
            return null;
        }

        // ------------------------------------------------------------------ commands

        /// <summary>Plays a move for <paramref name="duration"/> seconds; <paramref name="impact"/> (0-1) is when the blow lands.</summary>
        public void Play(Move move, float duration, float impact = 0.5f)
        {
            _move = move;
            _moveStart = Time.time;
            _moveDur = Mathf.Max(0.05f, duration);
            _impact = Mathf.Clamp01(impact);
            if (move == Move.Attack) _side = -_side;
            if (_useAnimator)
            {
                if (move == Move.Attack) Trigger("Attack");
                else if (move != Move.None)
                {
                    if (_params.Contains("AbilityIndex")) _animator.SetInteger("AbilityIndex", (int)move);
                    Trigger("Ability");
                }
            }
            Played?.Invoke(move, duration, impact);
        }

        public void Stop() => _move = Move.None;

        public void Hit() => Hit(Vector3.zero, 0.6f);

        /// <summary>Flinch from a hit travelling along <paramref name="worldDirection"/> (zero = unknown); strength 0..1.</summary>
        public void Hit(Vector3 worldDirection, float strength)
        {
            _hitT = 1f;
            _hitStrength = Mathf.Clamp(strength, 0.2f, 1f);
            _hitLocal = Vector3.zero;
            if (Root != null && worldDirection.sqrMagnitude > 1e-6f)
            {
                var l = Root.InverseTransformDirection(worldDirection);
                l.y = 0f;
                if (l.sqrMagnitude > 1e-6f) _hitLocal = l.normalized;
            }
            if (_useAnimator) Trigger("Hit");
        }

        public void Die() => Die(Vector3.zero);

        /// <summary>Dies; <paramref name="killingBlow"/> (the direction the last hit travelled) picks which way it falls.</summary>
        public void Die(Vector3 killingBlow)
        {
            if (_deadT >= 0f) return;
            _deadT = 0f;
            _move = Move.None;
            _deathStyle = 0;
            if (Expressive)
            {
                var l = Root != null && killingBlow.sqrMagnitude > 1e-6f ? Root.InverseTransformDirection(killingBlow) : Vector3.zero;
                l.y = 0f;
                if (l.sqrMagnitude < 1e-4f) _deathStyle = Random.Range(0, 3);
                else
                {
                    l.Normalize();
                    if (l.z > 0.35f) _deathStyle = 1;                                   // shot in the back: to the knees, face down
                    else if (Mathf.Abs(l.x) > 0.6f) _deathStyle = 2;                    // from the side: spins over
                    else _deathStyle = Random.value < 0.7f ? 0 : 1 + Random.Range(0, 2);
                    _deathSide = Mathf.Abs(l.x) > 0.1f ? Mathf.Sign(l.x) : (Random.value < 0.5f ? -1f : 1f);
                }
                if (Mathf.Abs(l.x) <= 0.1f) _deathSide = Random.value < 0.5f ? -1f : 1f;
            }
            if (_useAnimator && _params.Contains("Dead")) _animator.SetBool("Dead", true);
        }

        void Trigger(string p)
        {
            if (_animator != null && _params.Contains(p)) _animator.SetTrigger(p);
        }

        // ------------------------------------------------------------------ per frame

        void Update()
        {
            if (_useAnimator && _animator != null && _params.Contains("Speed")) _animator.SetFloat("Speed", MoveSpeed);
        }

        void LateUpdate()
        {
            if (!_ready || _useAnimator) { if (_useAnimator && _deadT >= 0f && !_params.Contains("Dead")) FallOver(Time.deltaTime); return; }
            // The pose is only looks: move timing runs on the clock, so skipped frames just add up their time.
            float dt = Time.deltaTime + _pendingDt;
            if (!AlwaysPose && !ShouldPose()) { _pendingDt = Mathf.Min(dt, 2f); return; }
            _pendingDt = 0f;
            Apply(dt);
        }

        /// <summary>
        /// Every frame when on screen and near; every 2nd / 4th frame farther away; only now and then when no camera
        /// sees the body (so it never shows a stale pose for long when it comes into view).
        /// </summary>
        bool ShouldPose()
        {
            if (_slot < 0) _slot = _nextSlot++ % 60;   // spread the skipped frames over the characters
            int frame = Time.frameCount + _slot;
            bool any = false, seen = false;
            if (_bodyRenderers != null)
                foreach (var r in _bodyRenderers)
                {
                    if (r == null) continue;
                    any = true;
                    if (r.isVisible) { seen = true; break; }
                }
            if (!any)
            {
                _bodyRenderers = GetComponentsInChildren<Renderer>(true);
                return true;
            }
            if (!seen) return frame % 15 == 0;
            var cam = Camera.main;
            if (cam == null) return true;
            float d2 = (cam.transform.position - transform.position).sqrMagnitude;
            int every = d2 > 90f * 90f ? 4 : d2 > 45f * 45f ? 2 : 1;
            return every == 1 || frame % every == 0;
        }

        /// <summary>Poses the character right now (e.g. for a portrait render).</summary>
        public void ApplyNow() { if (_ready && !_useAnimator) Apply(0f); }

        void Apply(float dt)
        {
            if (Root == null) return;
            _time += dt;
            // Pose upright first; FallOver() tips the whole posed body over afterwards.
            transform.localRotation = _modelRestRot;
            transform.localPosition = _modelRestPos;
            for (int i = 0; i < _bones.Length; i++) _bones[i].localRotation = _rest[i];
            if (Hips != null) Hips.localPosition = _hipsRestPos;
            if (!IsHumanoid) { FallOver(dt); return; }

            // ---------------- locomotion
            float speed = _deadT >= 0f ? 0f : MoveSpeed;
            _moveW = Mathf.MoveTowards(_moveW, Mathf.Clamp01(speed / 1.1f), dt * 4f);
            float run = Mathf.Clamp01((speed - 2.6f) / 3f);

            // Turning on the spot: little steps instead of sliding round.
            float yaw = Root.eulerAngles.y;
            if (!_yawInit) { _lastYaw = yaw; _yawInit = true; }
            float yawRate = dt > 1e-5f ? Mathf.DeltaAngle(_lastYaw, yaw) / dt : 0f;
            _lastYaw = yaw;
            float turnWant = Expressive && _deadT < 0f && Sit <= 0f && Straddle <= 0f && Down <= 0f
                ? Mathf.Clamp01((Mathf.Abs(yawRate) - 35f) / 110f) * (1f - Mathf.Clamp01(speed / 1.2f)) : 0f;
            _turnW = Mathf.MoveTowards(_turnW, turnWant, dt * 5f);
            float stepW = Mathf.Max(_moveW, _turnW * 0.5f);

            _phase += dt * (speed + _turnW * 1.6f) / Mathf.Max(0.25f, Stride) * Mathf.PI * (MoveSign < 0f ? -1f : 1f);
            float sL = Mathf.Sin(_phase), cL = Mathf.Cos(_phase);
            float legSwing = Mathf.Lerp(26f, 40f, run) * stepW;
            float kneeBend = Mathf.Lerp(38f, 78f, run) * stepW;
            float armSwing = Mathf.Lerp(20f, 42f, run) * _moveW;

            Vector3 down = Vector3.down;
            Vector3 thighL = Pitch(down, legSwing * sL + 4f), thighR = Pitch(down, -legSwing * sL + 4f);
            Vector3 shinL = Pitch(thighL, -(kneeBend * Mathf.Max(0f, cL) + 8f));
            Vector3 shinR = Pitch(thighR, -(kneeBend * Mathf.Max(0f, -cL) + 8f));
            float breath = Mathf.Sin(_time * 1.7f);
            Vector3 armL = Pitch(new Vector3(-0.26f - breath * 0.01f, -1f, 0.05f).normalized, armSwing * -sL);
            Vector3 armR = Pitch(new Vector3(0.26f + breath * 0.01f, -1f, 0.05f).normalized, armSwing * sL);
            Vector3 foreL = Pitch(armL, 16f + 18f * _moveW + Mathf.Max(0f, -sL) * armSwing * 0.7f);
            Vector3 foreR = Pitch(armR, 16f + 18f * _moveW + Mathf.Max(0f, sL) * armSwing * 0.7f);
            float lean = Hunch + Mathf.Lerp(3f, 14f, run) * _moveW + breath * 1.2f;
            float twist = 7f * _moveW * sL;
            float hipDrop = (Mathf.Abs(sL) * 0.035f - 0.02f) * _hipH * _moveW;
            float headPitch = 0f, headYaw = 0f, headRoll = 0f, roll = 0f, hipSide = 0f;

            // ---------------- expressive: idle life and the fight stance
            bool upright = _deadT < 0f && Sit <= 0f && Straddle <= 0f && Down <= 0f;
            _combatW = Mathf.MoveTowards(_combatW, Expressive && upright ? Mathf.Clamp01(Combat) : 0f, dt * 2.5f);
            if (Expressive && upright)
                ExpressivePose(dt, run, breath, ref thighL, ref thighR, ref shinL, ref shinR, ref armL, ref armR, ref foreL, ref foreR,
                               ref lean, ref twist, ref hipDrop, ref hipSide, ref roll, ref headPitch, ref headYaw, ref headRoll);

            // ---------------- sitting
            if (Sit > 0f)
            {
                float sw = Mathf.Clamp01(Sit);
                thighL = Vector3.Slerp(thighL, Pitch(down, 84f) + Vector3.left * 0.08f, sw).normalized;
                thighR = Vector3.Slerp(thighR, Pitch(down, 84f) + Vector3.right * 0.08f, sw).normalized;
                shinL = Vector3.Slerp(shinL, Pitch(down, 14f), sw);
                shinR = Vector3.Slerp(shinR, Pitch(down, 14f), sw);
                armL = Vector3.Slerp(armL, new Vector3(-0.2f, -0.85f, 0.45f).normalized, sw);
                armR = Vector3.Slerp(armR, new Vector3(0.2f, -0.85f, 0.45f).normalized, sw);
                foreL = Vector3.Slerp(foreL, new Vector3(0.05f, -0.25f, 1f).normalized, sw);
                foreR = Vector3.Slerp(foreR, new Vector3(-0.05f, -0.25f, 1f).normalized, sw);
                lean = Mathf.Lerp(lean, -12f, sw);
                twist *= 1f - sw;
                hipDrop *= 1f - sw;
            }

            // ---------------- astride a motorbike
            if (Straddle > 0f)
            {
                float sw = Mathf.Clamp01(Straddle);
                thighL = Vector3.Slerp(thighL, (Pitch(down, 58f) + Vector3.left * 0.36f).normalized, sw);
                thighR = Vector3.Slerp(thighR, (Pitch(down, 58f) + Vector3.right * 0.36f).normalized, sw);
                shinL = Vector3.Slerp(shinL, (Pitch(down, -32f) + Vector3.left * 0.12f).normalized, sw);
                shinR = Vector3.Slerp(shinR, (Pitch(down, -32f) + Vector3.right * 0.12f).normalized, sw);
                armL = Vector3.Slerp(armL, new Vector3(-0.25f, -0.55f, 0.8f).normalized, sw);
                armR = Vector3.Slerp(armR, new Vector3(0.25f, -0.55f, 0.8f).normalized, sw);
                foreL = Vector3.Slerp(foreL, new Vector3(0.1f, -0.35f, 1f).normalized, sw);
                foreR = Vector3.Slerp(foreR, new Vector3(-0.1f, -0.35f, 1f).normalized, sw);
                lean = Mathf.Lerp(lean, 30f, sw);
                twist *= 1f - sw;
                hipDrop *= 1f - sw;
            }

            // ---------------- move overlay
            if (_move != Move.None && _deadT < 0f)
            {
                float t = (Time.time - _moveStart) / _moveDur;
                if (t >= 1f) _move = Move.None;
                else
                {
                    float w = Mathf.Clamp01(t / 0.12f) * Mathf.Clamp01((1f - t) / 0.25f);
                    float s = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_impact - 0.1f, _impact + 0.06f, t));
                    switch (_move)
                    {
                        case Move.Attack:
                        {
                            float side = _side;
                            Vector3 upWind = new Vector3(side * 0.55f, 0.75f, -0.35f).normalized, upHit = new Vector3(-side * 0.2f, -0.35f, 1f).normalized;
                            Vector3 foWind = new Vector3(side * 0.2f, 0.95f, 0.35f).normalized, foHit = new Vector3(-side * 0.1f, -0.25f, 1f).normalized;
                            Vector3 up = Vector3.Slerp(upWind, upHit, s), fo = Vector3.Slerp(foWind, foHit, s);
                            if (side > 0f) { armR = Vector3.Slerp(armR, up, w); foreR = Vector3.Slerp(foreR, fo, w); }
                            else { armL = Vector3.Slerp(armL, up, w); foreL = Vector3.Slerp(foreL, fo, w); }
                            twist += (Expressive ? Mathf.Lerp(side * 22f, -side * 26f, s) : Mathf.Lerp(-side * 22f, side * 26f, s)) * w;
                            lean += 12f * s * w;
                            break;
                        }
                        case Move.Hook:
                        case Move.Uppercut:
                        case Move.Kick:
                        case Move.Combo:
                        case Move.Taunt:
                        case Move.Stomp:
                        case Move.Swipe:
                            ExtraMove(_move, t, w, s, ref thighL, ref thighR, ref shinL, ref shinR, ref armL, ref armR, ref foreL, ref foreR,
                                      ref lean, ref twist, ref hipDrop, ref headPitch);
                            break;
                        case Move.Slam:
                        {
                            for (int k = -1; k <= 1; k += 2)
                            {
                                Vector3 upW = new Vector3(k * 0.28f, 1f, 0.12f).normalized, upH = new Vector3(k * 0.25f, -0.55f, 0.9f).normalized;
                                Vector3 foW = new Vector3(k * 0.1f, 1f, 0.3f).normalized, foH = new Vector3(k * 0.08f, -0.85f, 0.6f).normalized;
                                var a = Vector3.Slerp(upW, upH, s);
                                var f = Vector3.Slerp(foW, foH, s);
                                if (k < 0) { armL = Vector3.Slerp(armL, a, w); foreL = Vector3.Slerp(foreL, f, w); }
                                else { armR = Vector3.Slerp(armR, a, w); foreR = Vector3.Slerp(foreR, f, w); }
                            }
                            lean += Mathf.Lerp(-16f, 40f, s) * w;
                            float crouch = s * w;
                            hipDrop -= 0.18f * _hipH * crouch;
                            thighL = Vector3.Slerp(thighL, Pitch(down, 38f), crouch);
                            thighR = Vector3.Slerp(thighR, Pitch(down, 30f), crouch);
                            shinL = Vector3.Slerp(shinL, Pitch(down, -38f), crouch);
                            shinR = Vector3.Slerp(shinR, Pitch(down, -44f), crouch);
                            break;
                        }
                        case Move.Roar:
                            armL = Vector3.Slerp(armL, new Vector3(-1f, 0.35f, 0.25f).normalized, w);
                            armR = Vector3.Slerp(armR, new Vector3(1f, 0.35f, 0.25f).normalized, w);
                            foreL = Vector3.Slerp(foreL, new Vector3(-0.55f, 0.85f, 0.2f).normalized, w);
                            foreR = Vector3.Slerp(foreR, new Vector3(0.55f, 0.85f, 0.2f).normalized, w);
                            lean -= 20f * w;
                            headPitch -= 26f * w;
                            break;
                        case Move.Crouch:
                            hipDrop -= 0.3f * _hipH * w;
                            thighL = Vector3.Slerp(thighL, Pitch(down, 58f), w);
                            thighR = Vector3.Slerp(thighR, Pitch(down, 52f), w);
                            shinL = Vector3.Slerp(shinL, Pitch(down, -58f), w);
                            shinR = Vector3.Slerp(shinR, Pitch(down, -62f), w);
                            lean += 34f * w;
                            armL = Vector3.Slerp(armL, new Vector3(-0.35f, -0.7f, -0.6f).normalized, w);
                            armR = Vector3.Slerp(armR, new Vector3(0.35f, -0.7f, -0.6f).normalized, w);
                            break;
                        case Move.Leap:
                            thighL = Vector3.Slerp(thighL, Pitch(down, 45f), w);
                            thighR = Vector3.Slerp(thighR, Pitch(down, 25f), w);
                            shinL = Vector3.Slerp(shinL, Pitch(down, -70f), w);
                            shinR = Vector3.Slerp(shinR, Pitch(down, -80f), w);
                            armL = Vector3.Slerp(armL, new Vector3(-0.3f, 0.25f, 1f).normalized, w);
                            armR = Vector3.Slerp(armR, new Vector3(0.3f, 0.25f, 1f).normalized, w);
                            foreL = Vector3.Slerp(foreL, new Vector3(-0.1f, 0.1f, 1f).normalized, w);
                            foreR = Vector3.Slerp(foreR, new Vector3(0.1f, 0.1f, 1f).normalized, w);
                            lean += 12f * w;
                            break;
                        case Move.Spit:
                        {
                            float thrust = s;
                            lean += (10f + 18f * thrust) * w;
                            headPitch += Mathf.Lerp(-18f, 22f, thrust) * w;
                            armL = Vector3.Slerp(armL, new Vector3(-0.35f, -0.8f, -0.45f).normalized, w);
                            armR = Vector3.Slerp(armR, new Vector3(0.35f, -0.8f, -0.45f).normalized, w);
                            break;
                        }
                        case Move.Stagger:
                            lean -= 10f * w;
                            headPitch += 18f * w * (0.5f + 0.5f * Mathf.Sin(_time * 9f));
                            twist += 10f * Mathf.Sin(_time * 4f) * w;
                            armL = Vector3.Slerp(armL, new Vector3(-0.6f, -0.8f, 0.1f).normalized, w);
                            armR = Vector3.Slerp(armR, new Vector3(0.6f, -0.8f, 0.1f).normalized, w);
                            break;
                    }
                }
            }

            // ---------------- hit flinch
            _hitT = Mathf.MoveTowards(_hitT, 0f, dt * 4f);
            float flinch = Mathf.Sin(_hitT * Mathf.PI) * _hitT;
            if (Expressive && _hitLocal.sqrMagnitude > 0.5f)
            {
                // Knocked the way the hit travelled: back from the front, forward from behind, twisted from the side.
                float k = flinch * Mathf.Lerp(0.8f, 1.8f, _hitStrength);
                lean += 13f * _hitLocal.z * k;
                twist -= 20f * _hitLocal.x * k;
                roll -= 9f * _hitLocal.x * k;
                headPitch -= 12f * k * Mathf.Max(0.3f, -_hitLocal.z);
                headRoll -= 10f * _hitLocal.x * k;
                if (_hitStrength > 0.75f)
                {
                    armL = Vector3.Slerp(armL, new Vector3(-0.7f, -0.55f, 0.2f).normalized, flinch * 0.6f);
                    armR = Vector3.Slerp(armR, new Vector3(0.7f, -0.55f, 0.2f).normalized, flinch * 0.6f);
                    hipDrop -= 0.05f * _hipH * flinch;
                }
            }
            else
            {
                lean -= 12f * flinch;
                headPitch -= 10f * flinch;
            }

            // ---------------- death pose (limbs; the body tips over in FallOver)
            if (_deadT >= 0f && Expressive && _deathStyle != 0)
                DeathLimbs(ref thighL, ref thighR, ref shinL, ref shinR, ref armL, ref armR, ref foreL, ref foreR, ref lean, ref twist, ref headPitch);
            else if (_deadT >= 0f)
            {
                float f = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_deadT / 0.9f));
                armL = Vector3.Slerp(armL, new Vector3(-1f, 0.15f, -0.25f).normalized, f);
                armR = Vector3.Slerp(armR, new Vector3(1f, 0.1f, -0.2f).normalized, f);
                foreL = Vector3.Slerp(foreL, new Vector3(-1f, 0.3f, 0f).normalized, f);
                foreR = Vector3.Slerp(foreR, new Vector3(1f, 0.4f, 0.1f).normalized, f);
                thighL = Vector3.Slerp(thighL, new Vector3(-0.22f, -1f, 0.05f).normalized, f);
                thighR = Vector3.Slerp(thighR, new Vector3(0.2f, -1f, 0.2f).normalized, f);
                shinL = Vector3.Slerp(shinL, new Vector3(-0.2f, -1f, -0.1f).normalized, f);
                shinR = Vector3.Slerp(shinR, new Vector3(0.18f, -1f, -0.3f).normalized, f);
                lean = Mathf.Lerp(lean, -8f, f);
                headPitch = Mathf.Lerp(headPitch, -20f, f);
                twist *= 1f - f;
            }

            // ---------------- downed / lying (limbs; the body tips back in FallOver)
            float lying = _deadT < 0f ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Down)) : 0f;
            if (lying > 0f)
            {
                armL = Vector3.Slerp(armL, new Vector3(-0.32f, -1f, -0.04f).normalized, lying);
                armR = Vector3.Slerp(armR, new Vector3(0.36f, -1f, 0.02f).normalized, lying);
                foreL = Vector3.Slerp(foreL, new Vector3(-0.12f, -1f, 0.25f).normalized, lying);
                foreR = Vector3.Slerp(foreR, new Vector3(0.2f, -1f, 0.32f).normalized, lying);
                thighL = Vector3.Slerp(thighL, new Vector3(-0.1f, -1f, 0.03f).normalized, lying);
                thighR = Vector3.Slerp(thighR, new Vector3(0.12f, -1f, 0.08f).normalized, lying);
                shinL = Vector3.Slerp(shinL, new Vector3(-0.08f, -1f, -0.06f).normalized, lying);
                shinR = Vector3.Slerp(shinR, new Vector3(0.1f, -1f, -0.1f).normalized, lying);
                lean = Mathf.Lerp(lean, -4f, lying);
                twist *= 1f - lying;
                hipDrop *= 1f - lying;
            }

            // ---------------- apply
            var R = Root.right;
            var U = Root.up;
            var F = Root.forward;
            Hips.position += U * hipDrop + R * hipSide;
            if (Spine != null) Spine.rotation = Quaternion.AngleAxis(lean * 0.45f, R) * Quaternion.AngleAxis(twist * 0.5f, U) * Quaternion.AngleAxis(roll * 0.5f, F) * Spine.rotation;
            if (Chest != null && Chest != Spine) Chest.rotation = Quaternion.AngleAxis(lean * 0.55f, R) * Quaternion.AngleAxis(twist * 0.5f, U) * Quaternion.AngleAxis(roll * 0.5f, F) * Chest.rotation;
            if (_deadT < 0f && HasLookTarget && Head != null) LookAtTarget(headPitch);
            else if (Head != null)
            {
                if (Neck != null && (headYaw != 0f || headRoll != 0f)) Neck.rotation = Quaternion.AngleAxis(headYaw * 0.4f, U) * Neck.rotation;
                Head.rotation = Quaternion.AngleAxis(headYaw * (Neck != null ? 0.6f : 1f), U) * Quaternion.AngleAxis(headRoll, F) * Quaternion.AngleAxis(headPitch, R) * Head.rotation;   // + = nod down
            }

            Aim(LUpperArm, LForeArm, armL);
            Aim(LForeArm, LHand, foreL);
            Aim(RUpperArm, RForeArm, armR);
            Aim(RForeArm, RHand, foreR);
            Aim(LThigh, LShin, thighL);
            Aim(LShin, LFoot, shinL);
            Aim(RThigh, RShin, thighR);
            Aim(RShin, RFoot, shinR);

            if (Posed != null && _deadT < 0f)
            {
                try { Posed(); }
                catch (System.Exception e) { Debug.LogException(e); }
            }
            FallOver(dt);
        }

        // ------------------------------------------------------------------ expressive (bosses)

        static Vector3 N(float x, float y, float z) => new Vector3(x, y, z).normalized;

        /// <summary>0 → 1 → 0 over a fidget / move, with a flat top.</summary>
        static float Bell(float p, float edge = 0.2f) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p / edge)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - p) / edge));

        void ExpressivePose(float dt, float run, float breath,
                            ref Vector3 thighL, ref Vector3 thighR, ref Vector3 shinL, ref Vector3 shinR,
                            ref Vector3 armL, ref Vector3 armR, ref Vector3 foreL, ref Vector3 foreR,
                            ref float lean, ref float twist, ref float hipDrop, ref float hipSide, ref float roll,
                            ref float headPitch, ref float headYaw, ref float headRoll)
        {
            Vector3 down = Vector3.down;
            float still = 1f - _moveW;
            float idle = still * (1f - _combatW);

            // Deeper breathing: the chest rises, shoulders lift a touch.
            lean -= breath * 1.4f * still;
            armL = (armL + Vector3.left * (0.025f * breath * still)).normalized;
            armR = (armR + Vector3.right * (0.025f * breath * still)).normalized;

            // Idle: weight shifts slowly from foot to foot, the free knee softens, the spine counters.
            if (idle > 0.01f)
            {
                float ws = Mathf.Sin(_time * 0.55f) * 0.8f + Mathf.Sin(_time * 0.21f + 1.3f) * 0.2f;
                hipSide += ws * 0.032f * _hipH * idle;
                thighL = (thighL + Vector3.left * (ws * 0.035f * idle)).normalized;
                thighR = (thighR + Vector3.left * (ws * 0.035f * idle)).normalized;
                float freeL = Mathf.Clamp01(ws) * idle, freeR = Mathf.Clamp01(-ws) * idle;   // weight on the right = left knee free
                thighL = Pitch(thighL, 7f * freeL); shinL = Pitch(shinL, -13f * freeL);
                thighR = Pitch(thighR, 7f * freeR); shinR = Pitch(shinR, -13f * freeR);
                hipDrop -= 0.012f * _hipH * Mathf.Abs(ws) * idle;
                roll += ws * 2.5f * idle;
                headRoll -= ws * 1.5f * idle;

                // Fidgets now and then.
                if (_fidget < 0 && _move == Move.None && idle > 0.9f && _time >= _nextFidget && !HasLookTarget)
                {
                    _fidget = Beastly ? 4 + Random.Range(0, 3) : Random.Range(0, 5);
                    _fidgetStart = _time;
                    _fidgetDur = Random.Range(1.6f, 2.6f);
                }
                if (_fidget >= 0)
                {
                    float p = (_time - _fidgetStart) / _fidgetDur;
                    if (p >= 1f || _move != Move.None || idle < 0.5f)
                    {
                        _fidget = -1;
                        _nextFidget = _time + Random.Range(5f, 11f);
                    }
                    else
                    {
                        float fw = Bell(p) * idle;
                        switch (_fidget)
                        {
                            case 0:   // look around
                                headYaw += Mathf.Sin(p * Mathf.PI * 2f) * 50f * Bell(p, 0.1f) * idle;
                                twist += Mathf.Sin(p * Mathf.PI * 2f) * 8f * fw;
                                break;
                            case 1:   // crack the neck, one side then the other
                                headRoll += Mathf.Sin(p * Mathf.PI * 2f) * 24f * Bell(p, 0.1f) * idle;
                                headPitch += 6f * fw;
                                break;
                            case 2:   // flex
                                armL = Vector3.Slerp(armL, N(-1f, 0.12f, 0.12f), fw); foreL = Vector3.Slerp(foreL, N(-0.12f, 1f, -0.12f), fw);
                                armR = Vector3.Slerp(armR, N(1f, 0.12f, 0.12f), fw); foreR = Vector3.Slerp(foreR, N(0.12f, 1f, -0.12f), fw);
                                lean -= 7f * fw;
                                headPitch -= 6f * fw;
                                break;
                            case 3:   // crack the knuckles
                            {
                                float rub = Mathf.Sin(p * Mathf.PI * 10f) * 0.08f;
                                armL = Vector3.Slerp(armL, N(-0.3f, -0.6f, 0.6f), fw); foreL = Vector3.Slerp(foreL, N(0.9f + rub, 0.15f, 0.42f), fw);
                                armR = Vector3.Slerp(armR, N(0.3f, -0.6f, 0.6f), fw); foreR = Vector3.Slerp(foreR, N(-0.9f + rub, 0.15f, 0.42f), fw);
                                headPitch += 14f * fw;
                                break;
                            }
                            case 4:   // roll the shoulders (and for beasts: rolls the whole upper body)
                                twist += Mathf.Sin(p * Mathf.PI * 4f) * 10f * fw;
                                roll += Mathf.Cos(p * Mathf.PI * 4f) * 4f * fw;
                                armL = (armL + Vector3.up * (0.12f * fw * Mathf.Max(0f, Mathf.Sin(p * Mathf.PI * 4f)))).normalized;
                                armR = (armR + Vector3.up * (0.12f * fw * Mathf.Max(0f, -Mathf.Sin(p * Mathf.PI * 4f)))).normalized;
                                break;
                            case 5:   // sniff the air
                                headPitch -= 20f * fw;
                                headYaw += Mathf.Sin(p * Mathf.PI * 6f) * 9f * fw;
                                lean -= 6f * fw;
                                break;
                            case 6:   // flex the claws
                            {
                                float open = 0.5f + 0.5f * Mathf.Sin(p * Mathf.PI * 6f);
                                armL = Vector3.Slerp(armL, N(-0.6f, -0.3f, 0.65f), fw); foreL = Vector3.Slerp(foreL, N(-0.1f, 0.05f + 0.35f * open, 1f), fw);
                                armR = Vector3.Slerp(armR, N(0.6f, -0.3f, 0.65f), fw); foreR = Vector3.Slerp(foreR, N(0.1f, 0.05f + 0.35f * open, 1f), fw);
                                lean += 6f * fw;
                                break;
                            }
                        }
                    }
                }
            }
            else if (_fidget >= 0) { _fidget = -1; _nextFidget = _time + Random.Range(4f, 8f); }

            // Fight stance: bent knees, a bounce, the guard up (or claws out).
            if (_combatW > 0.001f)
            {
                float legsW = _combatW * still;
                float armsW = _combatW * (1f - 0.65f * run) * (1f - 0.35f * _moveW);
                float bounce = Mathf.Sin(_time * (Beastly ? 3.4f : 5.2f));
                if (legsW > 0.001f)
                {
                    thighL = Vector3.Slerp(thighL, (Pitch(down, 16f) + Vector3.left * 0.16f).normalized, legsW);
                    thighR = Vector3.Slerp(thighR, (Pitch(down, -7f) + Vector3.right * 0.16f).normalized, legsW);
                    shinL = Vector3.Slerp(shinL, Pitch(down, -16f), legsW);
                    shinR = Vector3.Slerp(shinR, Pitch(down, -26f), legsW);
                    hipDrop -= (0.065f + 0.012f * bounce) * _hipH * legsW;
                }
                float sway = Mathf.Sin(_time * 2.1f);
                if (Beastly)
                {
                    armL = Vector3.Slerp(armL, N(-0.62f, -0.42f + 0.05f * sway, 0.55f), armsW);
                    armR = Vector3.Slerp(armR, N(0.62f, -0.42f - 0.05f * sway, 0.55f), armsW);
                    foreL = Vector3.Slerp(foreL, N(-0.12f, -0.1f, 1f), armsW);
                    foreR = Vector3.Slerp(foreR, N(0.12f, -0.1f, 1f), armsW);
                    lean += 13f * _combatW;
                    headPitch -= 9f * _combatW;
                }
                else
                {
                    armL = Vector3.Slerp(armL, N(-0.24f, -0.38f + 0.03f * sway, 0.75f), armsW);
                    armR = Vector3.Slerp(armR, N(0.32f, -0.56f - 0.03f * sway, 0.55f), armsW);
                    foreL = Vector3.Slerp(foreL, N(0.14f, 0.62f, 0.72f), armsW);
                    foreR = Vector3.Slerp(foreR, N(-0.26f, 0.78f, 0.45f), armsW);
                    lean += 8f * _combatW;
                    twist += 12f * _combatW * still;
                    headPitch += 6f * _combatW;   // chin down
                }
            }
        }

        void ExtraMove(Move move, float t, float w, float s,
                       ref Vector3 thighL, ref Vector3 thighR, ref Vector3 shinL, ref Vector3 shinR,
                       ref Vector3 armL, ref Vector3 armR, ref Vector3 foreL, ref Vector3 foreR,
                       ref float lean, ref float twist, ref float hipDrop, ref float headPitch)
        {
            Vector3 down = Vector3.down;
            float side = _side;
            switch (move)
            {
                case Move.Hook:
                {
                    Vector3 up = Vector3.Slerp(N(side * 0.9f, 0.05f, -0.35f), N(-side * 0.15f, 0.02f, 1f), s);
                    Vector3 fo = Vector3.Slerp(N(side * 0.1f, 0.08f, 1f), N(-side * 1f, 0.05f, 0.25f), s);
                    if (side > 0f) { armR = Vector3.Slerp(armR, up, w); foreR = Vector3.Slerp(foreR, fo, w); }
                    else { armL = Vector3.Slerp(armL, up, w); foreL = Vector3.Slerp(foreL, fo, w); }
                    twist += Mathf.Lerp(side * 26f, -side * 38f, s) * w;
                    lean += 8f * s * w;
                    hipDrop -= 0.04f * _hipH * w;
                    break;
                }
                case Move.Uppercut:
                {
                    Vector3 up = Vector3.Slerp(N(side * 0.25f, -0.85f, -0.35f), N(side * 0.05f, 0.5f, 0.86f), s);
                    Vector3 fo = Vector3.Slerp(N(side * 0.05f, -0.1f, 1f), N(-side * 0.05f, 1f, 0.15f), s);
                    if (side > 0f) { armR = Vector3.Slerp(armR, up, w); foreR = Vector3.Slerp(foreR, fo, w); }
                    else { armL = Vector3.Slerp(armL, up, w); foreL = Vector3.Slerp(foreL, fo, w); }
                    float dip = (1f - s) * w;
                    lean += Mathf.Lerp(16f, -12f, s) * w;
                    twist += Mathf.Lerp(side * 20f, -side * 18f, s) * w;
                    hipDrop -= (0.13f * dip - 0.02f * s * w) * _hipH;
                    thighL = Vector3.Slerp(thighL, Pitch(down, 26f), dip); shinL = Vector3.Slerp(shinL, Pitch(down, -32f), dip);
                    thighR = Vector3.Slerp(thighR, Pitch(down, 20f), dip); shinR = Vector3.Slerp(shinR, Pitch(down, -34f), dip);
                    headPitch -= 10f * s * w;
                    break;
                }
                case Move.Kick:
                {
                    float chamber = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / Mathf.Max(0.05f, _impact - 0.08f))) * w;
                    Vector3 kThigh = Pitch(down, Mathf.Lerp(88f, 80f, s));
                    Vector3 kShin = Vector3.Slerp(Pitch(down, -12f), Pitch(down, 88f), s);
                    if (side > 0f)
                    {
                        thighR = Vector3.Slerp(thighR, kThigh, chamber); shinR = Vector3.Slerp(shinR, kShin, chamber);
                        thighL = Vector3.Slerp(thighL, Pitch(down, -6f), chamber); shinL = Vector3.Slerp(shinL, Pitch(down, -12f), chamber);
                    }
                    else
                    {
                        thighL = Vector3.Slerp(thighL, kThigh, chamber); shinL = Vector3.Slerp(shinL, kShin, chamber);
                        thighR = Vector3.Slerp(thighR, Pitch(down, -6f), chamber); shinR = Vector3.Slerp(shinR, Pitch(down, -12f), chamber);
                    }
                    armL = Vector3.Slerp(armL, N(-0.7f, -0.2f, 0.45f), chamber); foreL = Vector3.Slerp(foreL, N(-0.2f, 0.5f, 0.85f), chamber);
                    armR = Vector3.Slerp(armR, N(0.7f, -0.2f, 0.45f), chamber); foreR = Vector3.Slerp(foreR, N(0.2f, 0.5f, 0.85f), chamber);
                    lean -= (8f + 10f * s) * chamber;
                    hipDrop -= 0.03f * _hipH * chamber;
                    break;
                }
                case Move.Combo:
                {
                    // Two blows: lead hand at ~0.32, the other at ~0.74.
                    float s1 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.22f, 0.34f, t));
                    float s2 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 0.76f, t));
                    float w1 = w * Mathf.Clamp01((0.6f - t) / 0.15f);
                    float w2 = w * Mathf.Clamp01((t - 0.36f) / 0.14f);
                    if (Beastly)
                    {
                        armL = Vector3.Slerp(armL, Vector3.Slerp(N(-0.75f, 0.6f, -0.1f), N(0.25f, -0.45f, 0.85f), s1), w1);
                        foreL = Vector3.Slerp(foreL, Vector3.Slerp(N(-0.4f, 0.9f, 0.1f), N(0.45f, -0.75f, 0.5f), s1), w1);
                        armR = Vector3.Slerp(armR, Vector3.Slerp(N(0.75f, 0.6f, -0.1f), N(-0.25f, -0.45f, 0.85f), s2), w2);
                        foreR = Vector3.Slerp(foreR, Vector3.Slerp(N(0.4f, 0.9f, 0.1f), N(-0.45f, -0.75f, 0.5f), s2), w2);
                        lean += (10f + 12f * Mathf.Max(s1 * w1, s2 * w2)) * w;
                    }
                    else
                    {
                        armL = Vector3.Slerp(armL, Vector3.Slerp(N(-0.3f, -0.5f, 0.6f), N(-0.08f, 0.06f, 1f), s1), w1);
                        foreL = Vector3.Slerp(foreL, Vector3.Slerp(N(0.2f, 0.7f, 0.5f), N(0.02f, 0.05f, 1f), s1), w1);
                        armR = Vector3.Slerp(armR, Vector3.Slerp(N(0.32f, -0.5f, 0.6f), N(0.04f, 0.06f, 1f), s2), w2);
                        foreR = Vector3.Slerp(foreR, Vector3.Slerp(N(-0.2f, 0.7f, 0.5f), N(-0.03f, 0.05f, 1f), s2), w2);
                        lean += 8f * Mathf.Max(s1 * w1, s2 * w2);
                    }
                    twist += (10f * s1 * w1 - 34f * s2 * w2) * (Beastly ? 0.7f : 1f);
                    break;
                }
                case Move.Taunt:
                {
                    if (Beastly)
                    {
                        // Pounds its chest, left, right, left...
                        float beat = Mathf.Sin(t * _moveDur * Mathf.PI * 5f);
                        float l = Mathf.Clamp01(beat), r = Mathf.Clamp01(-beat);
                        armL = Vector3.Slerp(armL, N(-0.6f, -0.15f + 0.2f * l, 0.55f), w); foreL = Vector3.Slerp(foreL, N(0.85f, 0.15f, -0.2f + 0.5f * (1f - l)), w);
                        armR = Vector3.Slerp(armR, N(0.6f, -0.15f + 0.2f * r, 0.55f), w); foreR = Vector3.Slerp(foreR, N(-0.85f, 0.15f, -0.2f + 0.5f * (1f - r)), w);
                        lean -= 12f * w;
                        headPitch -= 22f * w;
                    }
                    else
                    {
                        // Arms open, "come on": the right hand beckons.
                        float beckon = Mathf.Sin(t * _moveDur * Mathf.PI * 4f);
                        armL = Vector3.Slerp(armL, N(-0.8f, -0.4f, 0.35f), w); foreL = Vector3.Slerp(foreL, N(-0.55f, 0.15f, 0.8f), w);
                        armR = Vector3.Slerp(armR, N(0.45f, -0.2f, 0.85f), w); foreR = Vector3.Slerp(foreR, N(0.05f, 0.25f + 0.55f * Mathf.Max(0f, beckon), 0.95f), w);
                        lean -= 9f * w;
                        headPitch -= 10f * w;
                        twist -= 8f * w;
                    }
                    break;
                }
                case Move.Stomp:
                {
                    float lift = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / Mathf.Max(0.05f, _impact - 0.06f))) * (1f - s);
                    Vector3 sThigh = Pitch(down, 72f * lift + 8f * s), sShin = Pitch(down, -8f * lift);
                    if (side > 0f) { thighR = Vector3.Slerp(thighR, sThigh, w); shinR = Vector3.Slerp(shinR, sShin, w); }
                    else { thighL = Vector3.Slerp(thighL, sThigh, w); shinL = Vector3.Slerp(shinL, sShin, w); }
                    Vector3 aL = Vector3.Slerp(N(-0.6f, 0.6f, 0.25f), N(-0.4f, -0.7f, 0.5f), s), aR = Vector3.Slerp(N(0.6f, 0.6f, 0.25f), N(0.4f, -0.7f, 0.5f), s);
                    armL = Vector3.Slerp(armL, aL, w); armR = Vector3.Slerp(armR, aR, w);
                    foreL = Vector3.Slerp(foreL, Vector3.Slerp(N(-0.2f, 1f, 0.2f), N(-0.1f, -0.6f, 0.8f), s), w);
                    foreR = Vector3.Slerp(foreR, Vector3.Slerp(N(0.2f, 1f, 0.2f), N(0.1f, -0.6f, 0.8f), s), w);
                    lean += Mathf.Lerp(-10f, 20f, s) * w;
                    hipDrop -= 0.09f * _hipH * s * w;
                    break;
                }
                case Move.Swipe:
                {
                    Vector3 up = Vector3.Slerp(N(side * 0.75f, 0.6f, -0.1f), N(-side * 0.25f, -0.45f, 0.85f), s);
                    Vector3 fo = Vector3.Slerp(N(side * 0.4f, 0.9f, 0.1f), N(-side * 0.45f, -0.75f, 0.5f), s);
                    if (side > 0f) { armR = Vector3.Slerp(armR, up, w); foreR = Vector3.Slerp(foreR, fo, w); }
                    else { armL = Vector3.Slerp(armL, up, w); foreL = Vector3.Slerp(foreL, fo, w); }
                    twist += Mathf.Lerp(side * 25f, -side * 30f, s) * w;
                    lean += Mathf.Lerp(-6f, 22f, s) * w;
                    hipDrop -= 0.05f * _hipH * s * w;
                    break;
                }
            }
        }

        /// <summary>Limbs for the face-down and sideways deaths (the body itself is tipped in <see cref="FallOver"/>).</summary>
        void DeathLimbs(ref Vector3 thighL, ref Vector3 thighR, ref Vector3 shinL, ref Vector3 shinR,
                        ref Vector3 armL, ref Vector3 armR, ref Vector3 foreL, ref Vector3 foreR,
                        ref float lean, ref float twist, ref float headPitch)
        {
            Vector3 down = Vector3.down;
            if (_deathStyle == 1)
            {
                float kneel = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_deadT / 0.45f));
                float fb = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_deadT - 0.75f) / 0.6f));
                float k = kneel * (1f - fb);
                thighL = Vector3.Slerp(thighL, Vector3.Slerp(Pitch(down, 6f) + Vector3.left * 0.1f, N(-0.1f, -1f, -0.05f), fb).normalized, kneel);
                thighR = Vector3.Slerp(thighR, Vector3.Slerp(Pitch(down, 4f) + Vector3.right * 0.1f, N(0.12f, -1f, -0.08f), fb).normalized, kneel);
                shinL = Vector3.Slerp(shinL, Vector3.Slerp(Pitch(down, -88f), N(-0.08f, -1f, 0.1f), fb), kneel);
                shinR = Vector3.Slerp(shinR, Vector3.Slerp(Pitch(down, -86f), N(0.1f, -1f, 0.12f), fb), kneel);
                armL = Vector3.Slerp(armL, Vector3.Slerp(N(-0.2f, -1f, 0.05f), N(-0.55f, 0.6f, 0.2f), fb), kneel);
                armR = Vector3.Slerp(armR, Vector3.Slerp(N(0.2f, -1f, 0.05f), N(0.5f, 0.2f, 0.35f), fb), kneel);
                foreL = Vector3.Slerp(foreL, Vector3.Slerp(N(-0.1f, -1f, 0.1f), N(-0.3f, 0.9f, 0f), fb), kneel);
                foreR = Vector3.Slerp(foreR, Vector3.Slerp(N(0.1f, -1f, 0.1f), N(0.2f, 0.5f, 0.6f), fb), kneel);
                lean = Mathf.Lerp(lean, 6f, kneel);
                headPitch = Mathf.Lerp(headPitch, 28f * k - 10f * fb, kneel);
                twist *= 1f - kneel;
            }
            else
            {
                float f = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_deadT / 0.8f));
                float sd = _deathSide;
                armL = Vector3.Slerp(armL, sd > 0f ? N(-0.9f, 0.45f, 0.1f) : N(-0.3f, -0.6f, 0.75f), f);
                armR = Vector3.Slerp(armR, sd > 0f ? N(0.3f, -0.6f, 0.75f) : N(0.9f, 0.45f, 0.1f), f);
                foreL = Vector3.Slerp(foreL, sd > 0f ? N(-0.6f, 0.8f, 0.1f) : N(0.3f, -0.4f, 0.85f), f);
                foreR = Vector3.Slerp(foreR, sd > 0f ? N(-0.3f, -0.4f, 0.85f) : N(0.6f, 0.8f, 0.1f), f);
                thighL = Vector3.Slerp(thighL, Pitch(down, 38f), f); shinL = Vector3.Slerp(shinL, Pitch(down, -40f), f);
                thighR = Vector3.Slerp(thighR, Pitch(down, 12f), f); shinR = Vector3.Slerp(shinR, Pitch(down, -18f), f);
                lean = Mathf.Lerp(lean, 14f, f);
                headPitch = Mathf.Lerp(headPitch, 12f, f);
                twist = Mathf.Lerp(twist, sd * 14f, f);
            }
        }

        /// <summary>Death: the whole body tips over backwards and settles.</summary>
        void FallOver(float dt)
        {
            if (_deadT < 0f)
            {
                float d = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Down));
                if (d <= 0f) return;
                transform.localRotation = Quaternion.AngleAxis(-88f * d, Vector3.right) * _modelRestRot;
                transform.localPosition = _modelRestPos + Vector3.up * (_hipH * 0.13f * d);
                return;
            }
            _deadT += dt;
            if (Expressive && _deathStyle == 1)
            {
                // To the knees, a beat, then face down.
                float kneel = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_deadT / 0.45f));
                float fb = Mathf.Clamp01((_deadT - 0.75f) / 0.6f);
                fb = fb * fb * (3f - 2f * fb);
                float bounce1 = _deadT > 1.35f ? Mathf.Exp(-(_deadT - 1.35f) * 9f) * Mathf.Sin((_deadT - 1.35f) * 22f) * 3f : 0f;
                transform.localRotation = Quaternion.AngleAxis(84f * fb + bounce1, Vector3.right) * _modelRestRot;
                transform.localPosition = _modelRestPos + Vector3.up * (_hipH * (-0.42f * kneel * (1f - fb) + 0.12f * fb));
                return;
            }
            if (Expressive && _deathStyle == 2)
            {
                // Spun round by the blow and dropped on the side.
                float fs = Mathf.Clamp01((_deadT - 0.15f) / 0.85f);
                fs = fs * fs * (3f - 2f * fs);
                float bounce2 = _deadT > 1f ? Mathf.Exp(-(_deadT - 1f) * 9f) * Mathf.Sin((_deadT - 1f) * 22f) * 3f : 0f;
                transform.localRotation = Quaternion.AngleAxis(_deathSide * 38f * fs, Vector3.up) *
                                          Quaternion.AngleAxis(-_deathSide * (84f * fs + bounce2), Vector3.forward) * _modelRestRot;
                transform.localPosition = _modelRestPos + Vector3.up * (_hipH * 0.16f * fs);
                return;
            }
            float delay = Expressive ? 0.25f : 0f;   // bosses stagger a moment before they go over
            float f = Mathf.Clamp01((_deadT - delay) / 0.9f);
            f = f * f * (3f - 2f * f);
            float end = 0.9f + delay;
            float bounce = _deadT > end ? Mathf.Exp(-(_deadT - end) * 9f) * Mathf.Sin((_deadT - end) * 22f) * 3f : 0f;
            transform.localRotation = Quaternion.AngleAxis(-(86f * f + bounce), Vector3.right) * _modelRestRot;
            transform.localPosition = _modelRestPos + Vector3.up * (_hipH * 0.14f * f);
        }

        void LookAtTarget(float extraPitch)
        {
            var R = Root.right;
            var U = Root.up;
            var to = LookTarget - Head.position;
            var flat = Vector3.ProjectOnPlane(to, U);
            float yaw = flat.sqrMagnitude > 1e-4f ? Mathf.Clamp(Vector3.SignedAngle(Root.forward, flat, U), -60f, 60f) : 0f;
            float pitch = Mathf.Clamp(Vector3.SignedAngle(flat.sqrMagnitude > 1e-4f ? flat : Root.forward, to, Vector3.Cross(U, flat.sqrMagnitude > 1e-4f ? flat : Root.forward)), -35f, 35f);
            // Positive "pitch" from SignedAngle above means the target is below; rotate about the character's right axis.
            pitch += extraPitch;
            if (Neck != null) Neck.rotation = Quaternion.AngleAxis(yaw * 0.4f, U) * Quaternion.AngleAxis(pitch * 0.4f, R) * Neck.rotation;
            Head.rotation = Quaternion.AngleAxis(yaw * 0.6f, U) * Quaternion.AngleAxis(pitch * 0.6f, R) * Head.rotation;
        }

        /// <summary>Rotates a bone (minimal arc) so the direction towards its child matches a character-space direction.</summary>
        void Aim(Transform bone, Transform child, Vector3 charDir)
        {
            if (bone == null || child == null) return;
            var cur = child.position - bone.position;
            if (cur.sqrMagnitude < 1e-10f) return;
            var want = Root.TransformDirection(charDir);
            bone.rotation = Quaternion.FromToRotation(cur, want) * bone.rotation;
        }

        /// <summary>Swings a character-space direction forward (+) or back (-) around the character's right axis.</summary>
        static Vector3 Pitch(Vector3 v, float degrees) => Quaternion.AngleAxis(-degrees, Vector3.right) * v;
    }
}
