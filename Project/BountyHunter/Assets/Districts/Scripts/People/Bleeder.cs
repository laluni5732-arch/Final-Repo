using System.Collections.Generic;
using Bounties;
using UnityEngine;

namespace Districts
{
    /// <summary>
    /// Wounds that keep bleeding, on a person's bones so the blood comes from where they were hit.
    /// <para>Someone hurt but alive drips as they run, a trail of drops that eases off as the wound clots.</para>
    /// <para>A body bleeds the way a dying person does: the heart keeps pumping for half a minute, each beat a spurt
    /// (and a smaller second pulse) that gets weaker and slower as it fails; then the wounds well up, run and drip
    /// for a couple of minutes more. The pool under them spreads with every bit of blood lost, and a body that
    /// slides along the ground leaves a smear.</para>
    /// Added by <see cref="PedestrianSystem"/>; the pools and splats stay after the body is cleared away.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Bleeder : MonoBehaviour
    {
        /// <summary>Spurts and drops show within this distance of the camera; beyond it the bleeding carries on unseen.</summary>
        public const float ShowRadius = 85f;
        /// <summary>Seconds for the heart to fade to a third of its strength after death (it stops at about 2.6×).</summary>
        public const float HeartFade = 13f;
        /// <summary>Litres a body can lose before nothing more comes out.</summary>
        public const float MaxLoss = 2.6f;
        const int MaxWounds = 6;

        sealed class Wound
        {
            public Transform bone;
            public Vector3 local, localDir;
            public float severity;   // 0..1
            public bool arterial;
        }

        struct Segment
        {
            public Transform bone, tip;
            public Vector3 extend;   // for the head (no child bone): a direction in its own space, along the neck
            public float radius;
            public float arterialChance;
        }

        readonly List<Wound> _wounds = new List<Wound>();
        readonly List<Segment> _segments = new List<Segment>();
        BountyRig _rig;
        Corpse _corpse;
        bool _dead;
        float _deathAge, _beatClock, _echo = -1f, _oozeClock, _dripClock, _poolRetry;
        float _lost, _poolBase, _poolCap;
        BloodFX.PoolHandle _pool;
        Vector3 _poolAt, _smearFrom;
        bool _smearing;

        /// <summary>Litres lost so far.</summary>
        public float Lost => _lost;
        /// <summary>The body's heart strength, 1 while alive, fading to 0 after death.</summary>
        public float Heart => _dead ? Mathf.Exp(-_deathAge / HeartFade) : 1f;
        public bool Dead => _dead;
        public int Wounds => _wounds.Count;
        /// <summary>The pool's current size in metres across (0 until there is one).</summary>
        public float PoolSize => _pool != null && _pool.Alive ? _pool.Size : 0f;

        public static Bleeder For(GameObject go, BountyRig rig)
        {
            if (go == null) return null;
            var b = go.GetComponent<Bleeder>();
            if (b == null) b = go.AddComponent<Bleeder>();
            if (b._rig == null && rig != null) b.Setup(rig);
            return b;
        }

        void Setup(BountyRig rig)
        {
            _rig = rig;
            _segments.Clear();
            _poolCap = Random.Range(1.5f, 2.2f);
            if (rig == null) return;
            void Seg(Transform a, Transform b, float r, float art)
            {
                if (a != null) _segments.Add(new Segment { bone = a, tip = b, radius = r, arterialChance = art });
            }
            Seg(rig.Hips, rig.Spine, 0.15f, 0.15f);
            Seg(rig.Spine, rig.Chest, 0.14f, 0.15f);
            Seg(rig.Chest, rig.Neck != null ? rig.Neck : rig.Head, 0.15f, 0.3f);
            Seg(rig.Neck, rig.Head, 0.06f, 0.85f);
            if (rig.Head != null)
            {
                var up = rig.Neck != null ? (rig.Head.position - rig.Neck.position).normalized : Vector3.up;
                _segments.Add(new Segment { bone = rig.Head, extend = rig.Head.InverseTransformDirection(up), radius = 0.1f, arterialChance = 0.55f });
            }
            Seg(rig.LUpperArm, rig.LForeArm, 0.055f, 0.3f);
            Seg(rig.LForeArm, rig.LHand, 0.045f, 0.2f);
            Seg(rig.RUpperArm, rig.RForeArm, 0.055f, 0.3f);
            Seg(rig.RForeArm, rig.RHand, 0.045f, 0.2f);
            Seg(rig.LThigh, rig.LShin, 0.085f, 0.5f);
            Seg(rig.LShin, rig.LFoot, 0.06f, 0.15f);
            Seg(rig.RThigh, rig.RShin, 0.085f, 0.5f);
            Seg(rig.RShin, rig.RFoot, 0.06f, 0.15f);
        }

        // ================================================================== wounds

        /// <summary>A wound where something hit them at <paramref name="point"/> going <paramref name="dir"/> (and an exit wound if it was a big one).</summary>
        public void AddWound(Vector3 point, Vector3 dir, float severity)
        {
            severity = Mathf.Clamp01(severity);
            if (!Nearest(point, out var seg, out var onBone)) return;
            var outward = point - onBone;
            if (outward.sqrMagnitude < 0.0001f) outward = -dir;
            outward.Normalize();
            Add(seg, onBone + outward * seg.radius, outward, severity, Random.value < seg.arterialChance);
            // Through and through: it comes out the other side too.
            if (severity > 0.45f && dir.sqrMagnitude > 0.0001f)
                Add(seg, onBone + dir.normalized * seg.radius, dir.normalized, severity * 0.7f, false);
        }

        /// <summary>The injuries of being hit by a car: the head on the bonnet, the bumper through the legs, the ribs.</summary>
        public void AddCarWounds()
        {
            if (_rig == null) return;
            AddOnBone(_rig.Head, 0.95f, true);
            AddOnBone(Random.value < 0.5f ? _rig.LShin : _rig.RShin, 0.6f, false);
            AddOnBone(_rig.Chest != null ? _rig.Chest : _rig.Spine, 0.65f, Random.value < 0.35f);
            if (Random.value < 0.55f) AddOnBone(Random.value < 0.5f ? _rig.LThigh : _rig.RThigh, 0.7f, true);
        }

        void AddOnBone(Transform bone, float severity, bool arterial)
        {
            if (bone == null) return;
            foreach (var s in _segments)
            {
                if (s.bone != bone) continue;
                var a = s.bone.position;
                var b = Tip(s);
                var axis = (b - a).sqrMagnitude > 0.0001f ? (b - a).normalized : Vector3.up;
                var side = Vector3.ProjectOnPlane(Random.onUnitSphere, axis);
                if (side.sqrMagnitude < 0.01f) side = Vector3.ProjectOnPlane(Vector3.up, axis);
                side.Normalize();
                var at = Vector3.Lerp(a, b, Random.Range(0.3f, 0.7f));
                Add(s, at + side * s.radius, side, severity, arterial);
                return;
            }
        }

        void Add(Segment seg, Vector3 worldPoint, Vector3 worldDir, float severity, bool arterial)
        {
            if (_wounds.Count >= MaxWounds)
            {
                // Plenty of holes already: the worst gets worse.
                var w0 = _wounds[0];
                foreach (var w in _wounds) if (w.severity > w0.severity) w0 = w;
                w0.severity = Mathf.Clamp01(w0.severity + severity * 0.4f);
                w0.arterial |= arterial;
                return;
            }
            _wounds.Add(new Wound
            {
                bone = seg.bone,
                local = seg.bone.InverseTransformPoint(worldPoint),
                localDir = seg.bone.InverseTransformDirection(worldDir),
                severity = Mathf.Max(0.15f, severity),
                arterial = arterial,
            });
        }

        bool Nearest(Vector3 p, out Segment best, out Vector3 onBone)
        {
            best = default;
            onBone = p;
            float bestD = float.MaxValue;
            foreach (var s in _segments)
            {
                if (s.bone == null) continue;
                var a = s.bone.position;
                var b = Tip(s);
                var ab = b - a;
                float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                var c = a + ab * t;
                float d = (p - c).sqrMagnitude;
                if (d < bestD) { bestD = d; best = s; onBone = c; }
            }
            return bestD < float.MaxValue;
        }

        static Vector3 Tip(Segment s) => s.tip != null ? s.tip.position : s.bone.position + s.bone.TransformDirection(s.extend) * 0.2f;

        bool Where(Wound w, out Vector3 pos, out Vector3 dir)
        {
            if (w.bone == null) { pos = dir = default; return false; }
            pos = w.bone.TransformPoint(w.local);
            dir = w.bone.TransformDirection(w.localDir);
            return true;
        }

        // ================================================================== dying

        /// <summary>They're dead: the heart starts to fail and the body bleeds out.</summary>
        public void Die(Corpse corpse)
        {
            if (_dead) return;
            _dead = true;
            _corpse = corpse;
            _deathAge = 0f;
            _beatClock = Random.Range(0.15f, 0.35f);
            foreach (var w in _wounds) w.severity = Mathf.Max(w.severity, 0.5f);
            // No visible wound to bleed from (it shouldn't happen): one in the chest.
            if (_wounds.Count == 0 && _rig != null) AddOnBone(_rig.Chest != null ? _rig.Chest : _rig.Hips, 0.6f, false);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (_wounds.Count == 0 && !_dead) return;
            var cam = Camera.main;
            var centre = Centre();
            bool show = cam == null || (cam.transform.position - centre).sqrMagnitude < ShowRadius * ShowRadius;
            if (_dead) Bleed(dt, show);
            else Drip(dt, show);
        }

        Vector3 Centre() => _rig != null && _rig.Hips != null ? _rig.Hips.position : transform.position;

        /// <summary>Alive and hurt: drops fall from the wounds, a trail of little splats as they run; the wounds clot.</summary>
        void Drip(float dt, bool show)
        {
            float sum = 0f;
            for (int i = _wounds.Count - 1; i >= 0; i--)
            {
                var w = _wounds[i];
                w.severity -= dt * 0.022f;
                if (w.severity <= 0f || w.bone == null) { _wounds.RemoveAt(i); continue; }
                sum += w.severity;
            }
            if (sum <= 0.01f) return;
            _lost += dt * 0.004f * sum;
            _oozeClock -= dt;
            if (_oozeClock <= 0f)
            {
                _oozeClock = Random.Range(0.12f, 0.3f) / Mathf.Clamp(sum * 2f, 0.4f, 3f);
                if (show && Where(Pick(), out var pos, out var dir))
                    BloodFX.Spurt(pos, Vector3.down + dir * 0.35f, 0.45f, Random.Range(1, 3), 0.3f, false);
            }
            _dripClock -= dt;
            if (_dripClock <= 0f)
            {
                _dripClock = Mathf.Lerp(1.4f, 0.32f, Mathf.Clamp01(sum)) * Random.Range(0.7f, 1.3f);
                if (show && Where(Pick(), out var pos, out var dir))
                    BloodFX.Spurt(pos, Vector3.down + dir * 0.2f, 0.25f, 3, 0.2f, true);
            }
        }

        /// <summary>Dead: pulsed spurts while the heart still beats, then oozing; the pool and smears.</summary>
        void Bleed(float dt, bool show)
        {
            _deathAge += dt;
            float heart = Heart;
            float left = Mathf.Clamp01((MaxLoss - _lost) / 0.5f);
            if (heart > 0.07f && left > 0f)
            {
                _beatClock -= dt;
                if (_beatClock <= 0f)
                {
                    // A failing heart: fast and weak, slowing as it goes, and not quite regular.
                    float bpm = Mathf.Lerp(32f, 150f, heart);
                    _beatClock += 60f / bpm * Random.Range(0.88f, 1.12f);
                    if (_beatClock < 0.1f) _beatClock = 0.1f;
                    Beat(heart * left, 1f, show);
                    _echo = 0.14f;
                }
                if (_echo > 0f)
                {
                    _echo -= dt;
                    if (_echo <= 0f) Beat(heart * left * 0.55f, 0.45f, show);   // the second, smaller pulse of each beat
                }
            }

            // Between beats, and long after the heart stops, the wounds well up, run down the body and drip.
            float ooze = Mathf.Exp(-_deathAge / 55f) * left;
            if (ooze > 0.03f)
            {
                float sev = 0f;
                foreach (var w in _wounds) sev += w.severity;
                _lost += dt * 0.012f * ooze * sev;
                _oozeClock -= dt;
                if (_oozeClock <= 0f)
                {
                    _oozeClock = Random.Range(0.06f, 0.16f) / Mathf.Clamp(ooze * sev, 0.15f, 2.5f);
                    if (show && Where(Pick(), out var pos, out var dir))
                        BloodFX.Spurt(pos + dir * 0.015f, dir * 0.4f + Vector3.down, Mathf.Lerp(0.15f, 0.55f, ooze), Random.Range(1, 4), 0.4f, false);
                }
            }
            UpdatePool(dt);
        }

        void Beat(float strength, float scale, bool show)
        {
            foreach (var w in _wounds)
            {
                float sev = w.severity;
                float pressure = w.arterial ? 3.6f : 1.5f;
                float speed = pressure * (0.3f + 0.7f * strength) * scale * Random.Range(0.85f, 1.1f) * Mathf.Lerp(0.6f, 1f, sev);
                int count = Mathf.RoundToInt((3f + 12f * strength * sev) * scale);
                _lost += 0.012f * strength * sev * scale * (w.arterial ? 1.6f : 1f);
                if (!show || !Where(w, out var pos, out var dir)) continue;
                var aim = (dir + Vector3.up * (w.arterial ? 0.55f : 0.25f)).normalized;
                bool splat = scale >= 1f && Random.value < 0.1f + 0.4f * strength;
                BloodFX.Spurt(pos + dir * 0.02f, aim, speed, count, w.arterial ? 0.12f : 0.22f, splat);
            }
        }

        Wound Pick()
        {
            float total = 0f;
            foreach (var w in _wounds) total += w.severity;
            float r = Random.value * total;
            foreach (var w in _wounds)
            {
                r -= w.severity;
                if (r <= 0f) return w;
            }
            return _wounds[_wounds.Count - 1];
        }

        // ================================================================== pool and smears

        void UpdatePool(float dt)
        {
            if (_corpse == null || !_corpse.AtRest)
            {
                Smear();
                return;
            }
            _smearing = false;
            var at = PoolCentre();
            var off = at - _poolAt;
            off.y = 0f;
            if (_pool == null || !_pool.Alive || off.sqrMagnitude > 1.3f * 1.3f)
            {
                // A new pool under the body (or where it ended up after being moved).
                if (_poolRetry > 0f) { _poolRetry -= dt; return; }
                var p = BloodFX.StartPool(at);
                if (p == null) { _poolRetry = 1f; return; }
                _pool = p;
                _poolAt = at;
                _poolBase = _lost;
            }
            // What ran out before they came to rest is on the ground already; some of it gathers here.
            float vol = (_lost - _poolBase) + Mathf.Min(_poolBase, 0.8f) * 0.45f;
            float target = Mathf.Lerp(0.3f, _poolCap, Mathf.Sqrt(Mathf.Clamp01(vol / 1.7f)));
            _pool.Size = Mathf.MoveTowards(_pool.Size, target, dt * 0.16f);
        }

        /// <summary>Most of the blood gathers under the worst wounds, which for a body lying down is close to the hips.</summary>
        Vector3 PoolCentre()
        {
            var hips = Centre();
            Vector3 sum = Vector3.zero;
            float wsum = 0f;
            foreach (var w in _wounds)
            {
                if (!Where(w, out var pos, out _)) continue;
                float k = w.severity * (w.arterial ? 1.5f : 1f);
                sum += pos * k;
                wsum += k;
            }
            return wsum > 0f ? Vector3.Lerp(hips, sum / wsum, 0.6f) : hips;
        }

        /// <summary>A bleeding body sliding along the ground smears blood behind it.</summary>
        void Smear()
        {
            var hips = _rig != null ? _rig.Hips : null;
            var rb = _corpse != null && _corpse.bodies != null && _corpse.bodies.Count > 0 ? _corpse.bodies[0] : null;
            if (hips == null || rb == null) { _smearing = false; return; }
            var v = rb.linearVelocity;
            v.y = 0f;
            if (v.sqrMagnitude < 0.6f * 0.6f ||
                !Physics.Raycast(hips.position + Vector3.up * 0.1f, Vector3.down, out var hit, 0.6f, BloodFX.GroundMask, QueryTriggerInteraction.Ignore))
            {
                _smearing = false;
                return;
            }
            if (!_smearing) { _smearing = true; _smearFrom = hit.point; return; }
            var d = hit.point - _smearFrom;
            float len = d.magnitude;
            if (len < 0.4f) return;
            BloodFX.Smear((hit.point + _smearFrom) * 0.5f, d, Random.Range(0.2f, 0.3f), len + 0.15f);
            _smearFrom = hit.point;
        }
    }
}
