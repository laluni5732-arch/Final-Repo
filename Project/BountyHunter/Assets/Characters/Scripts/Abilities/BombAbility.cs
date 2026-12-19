using System.Collections.Generic;
using Bounties;
using GameHUD;
using UnityEngine;

namespace Characters
{
    /// <summary>
    /// Active: throws a bomb where you're looking. It bursts on impact (or when its fuse runs out), damaging
    /// everything in the blast and stunning bounties caught in it.
    /// </summary>
    [CreateAssetMenu(menuName = "Characters/Abilities/Bomb", fileName = "Bomb", order = 13)]
    public class BombAbility : CharacterAbility
    {
        [Header("Throw")]
        public float throwSpeed = 22f;
        public float gravity = 14f;
        [Tooltip("Seconds before it goes off by itself.")]
        public float fuse = 2.5f;

        [Header("Blast")]
        public float radius = 6.5f;
        [Tooltip("Damage at the centre (falls off to half at the edge). Multiplied by the character's damage stat.")]
        public float damage = 140f;
        [Tooltip("Seconds bounties caught in the blast are stunned.")]
        public float stunSeconds = 3f;

        void Reset()
        {
            abilityName = "Bomb";
            cooldown = 20f;
            duration = 0f;
            color = new Color(1f, 0.6f, 0.2f);
        }

        public override bool IsActive => true;

        public override void Activate(PlayerCharacter self)
        {
            var cam = self.Camera;
            var from = cam != null ? cam.transform : self.transform;
            var start = from.position + from.forward * 0.7f - from.up * 0.15f;
            var velocity = from.forward * throwSpeed + Vector3.up * 3f;
            ThrownBomb.Launch(this, self, start, velocity);
            HUDAudio.Play(HUDAudio.Swing, 0.9f, 0.8f);
        }

        /// <summary>Damage and stun everything around <paramref name="point"/>.</summary>
        internal void Explode(PlayerCharacter self, Vector3 point)
        {
            BountyFX.Shockwave(point, radius, color, 0.6f);
            BountyFX.Flash(point + Vector3.up * 0.6f, color, 10f, radius * 2.2f, 0.35f);
            BountyFX.Sound(BountyFX.Boom, point, 1f, 1.15f);
            BountyFX.Shake(0.7f, 0.45f, point, radius * 4f);

            float mul = self != null ? self.Stats.damage : 1f;
            var done = new HashSet<Component>();
            foreach (var col in Physics.OverlapSphere(point, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                var dmg = col.GetComponentInParent<IDamageable>();
                if (dmg == null || !(dmg is Component c) || !done.Add(c) || !dmg.IsAlive) continue;
                if (self != null && c.transform.IsChildOf(self.transform)) continue;   // never yourself
                var bounty = c as BountyTarget;
                var at = bounty != null ? bounty.ChestPosition : col.bounds.center;
                float dist = Vector3.Distance(point, col.ClosestPoint(point));
                float amount = damage * mul * Mathf.Lerp(1f, 0.5f, Mathf.Clamp01(dist / radius));
                dmg.TakeDamage(amount, at, (at - point).normalized);
                if (self != null) self.ReportDamage(amount, !dmg.IsAlive, false);
                if (bounty != null && bounty.IsAlive && stunSeconds > 0f) bounty.Stun(stunSeconds);
            }
        }

        public override string Details => $"{Mathf.RoundToInt(damage)} damage in {radius:0.#} m, stuns bounties for {stunSeconds:0.#} s";
    }

    /// <summary>The bomb in flight.</summary>
    public class ThrownBomb : MonoBehaviour
    {
        BombAbility _ability;
        PlayerCharacter _owner;
        Vector3 _velocity;
        float _fuse;
        bool _done;
        Material _mat;

        public static ThrownBomb Launch(BombAbility ability, PlayerCharacter owner, Vector3 position, Vector3 velocity)
        {
            var go = new GameObject("Thrown Bomb");
            go.transform.position = position;
            var b = go.AddComponent<ThrownBomb>();
            b._ability = ability;
            b._owner = owner;
            b._velocity = velocity;
            b._fuse = ability.fuse;
            b.Build(ability.color);
            return b;
        }

        void Build(Color color)
        {
            var body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(transform, false);
            body.transform.localScale = Vector3.one * 0.22f;
            _mat = ItemPickup.MakeMat(new Color(0.1f, 0.1f, 0.12f), color * 3f, 0.6f, 0.3f);
            body.GetComponent<Renderer>().sharedMaterial = _mat;
            var trail = gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = BountyFX.Transparent;
            trail.time = 0.25f;
            trail.startWidth = 0.14f;
            trail.endWidth = 0f;
            trail.startColor = BountyFX.Hdr(color, 2f, 1f);
            trail.endColor = color.WithAlpha(0f);
            var l = gameObject.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = 4f;
            l.intensity = 3f;
            l.shadows = LightShadows.None;
        }

        void Update()
        {
            if (_done) return;
            float dt = Time.deltaTime;
            _fuse -= dt;
            if (_fuse <= 0f) { Burst(transform.position); return; }
            _velocity += Vector3.down * _ability.gravity * dt;
            var from = transform.position;
            var step = _velocity * dt;
            var hits = Physics.SphereCastAll(from, 0.12f, step.normalized, step.magnitude, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3? at = null;
            foreach (var h in hits)
            {
                if (_owner != null && h.collider.transform.IsChildOf(_owner.transform)) continue;
                if (h.distance < best) { best = h.distance; at = h.point == Vector3.zero ? from : h.point; }
            }
            if (at.HasValue) { Burst(at.Value); return; }
            transform.position = from + step;
            transform.Rotate(720f * dt, 300f * dt, 0f);
        }

        void Burst(Vector3 point)
        {
            _done = true;
            if (_ability != null) _ability.Explode(_owner, point);
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
        }
    }
}
