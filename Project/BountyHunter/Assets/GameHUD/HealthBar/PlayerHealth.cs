using System;
using CyberpunkCity;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GameHUD
{
    public enum RegenMode
    {
        [Tooltip("No passive regeneration.")] Off,
        [Tooltip("Regenerates only up to the top of the current quarter. Lost quarters need healing items.")] WithinSegment,
        [Tooltip("Regenerates all the way to full.")] Full,
    }

    /// <summary>
    /// Player health split into quarters (4 segments by default). Takes damage (guns, falls), regenerates
    /// within the current segment, dies and respawns. The HealthBarUI draws it.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerHealth : MonoBehaviour, IDamageable
    {
        public float maxHealth = 100f;
        [Range(1, 8), Tooltip("How many segments the bar is split into (4 = quarters).")]
        public int segments = 4;

        [Header("Regeneration")]
        public RegenMode regenMode = RegenMode.WithinSegment;
        [Tooltip("Seconds without damage before regeneration starts.")]
        public float regenDelay = 4f;
        public float regenPerSecond = 6f;
        [Tooltip("Health regained every second all the time, even straight after a hit, up to full (trinkets set this).")]
        public float bonusRegenPerSecond;

        [Header("Fall damage")]
        public bool fallDamage = true;
        [Tooltip("Landing faster than this (m/s) hurts. ~14 m/s is a 4-5 m drop.")]
        public float safeFallSpeed = 14f;
        public float damagePerExtraSpeed = 6f;

        [Header("Death")]
        public float respawnDelay = 4f;
        [Tooltip("Respawn where the player first appeared (otherwise where they died).")]
        public bool respawnAtStart = true;

        [Header("Modifiers (set by the player's character and its abilities)")]
        [Tooltip("Multiplies all damage taken (0.8 = 20% less).")]
        public float damageTakenMultiplier = 1f;

        [Header("Debug")]
        [Tooltip("K = take 15 damage, H = heal 25. Handy for testing the bar.")]
        public bool debugKeys = true;

        public float Current { get; private set; }
        public float Max => maxHealth;
        public float Fraction => maxHealth > 0f ? Current / maxHealth : 0f;
        public float SegmentSize => maxHealth / Mathf.Max(1, segments);
        public bool IsAlive => Current > 0f;
        public bool IsRegenerating { get; private set; }
        /// <summary>Seconds until respawn while dead.</summary>
        public float RespawnIn => IsAlive || Downed ? 0f : Mathf.Max(0f, _respawnAt - Time.time);

        /// <summary>
        /// Decides what happens when health hits zero. Return true to take over (the player goes down and waits
        /// for a crewmate or the EMTs: see <see cref="Revive"/>) instead of the timed respawn.
        /// </summary>
        public static Func<PlayerHealth, bool> DeathHandler;
        /// <summary>Takes a hit before health does (a trinket shield): given the damage, returns what's left of it.</summary>
        public static Func<PlayerHealth, float, float> DamageFilter;

        /// <summary>Down (not dead): <see cref="DeathHandler"/> took over; no timed respawn until <see cref="Revive"/>.</summary>
        public bool Downed { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => DeathHandler = null;
        /// <summary>Number of segments that still hold some health.</summary>
        public int FilledSegments => SegmentsHolding(Current);

        public event Action<float> Damaged;
        /// <summary>Raised for every hit that hurts, with where it landed and which way it was going (zero if unknown), before <see cref="Damaged"/>.</summary>
        public event Action<float, Vector3, Vector3> Hurt;
        public event Action<float> Healed;
        /// <summary>A segment was fully emptied (index 0 = leftmost).</summary>
        public event Action<int> SegmentLost;
        public event Action Died;
        public event Action Respawned;

        CharacterController _cc;
        CityPlayerController _pc;
        Vector3 _spawnPos;
        Quaternion _spawnRot;
        float _lastDamage = -999f, _respawnAt, _minFallVelocity;
        bool _wasAirborne;

        void Awake()
        {
            Current = maxHealth;
            _cc = GetComponent<CharacterController>();
            _pc = GetComponent<CityPlayerController>();
        }

        void Start() => SetRespawnPoint(transform.position, transform.rotation);

        void OnEnable()
        {
            _wasAirborne = false;
            _minFallVelocity = 0f;
        }

        public void SetRespawnPoint(Vector3 position, Quaternion rotation)
        {
            _spawnPos = position;
            _spawnRot = rotation;
        }

        int SegmentsHolding(float hp) => Mathf.Clamp(Mathf.CeilToInt(hp / SegmentSize - 0.0001f), 0, segments);

        // ------------------------------------------------------------------ damage / healing

        public void TakeDamage(float amount) => TakeDamage(amount, transform.position, Vector3.zero);

        public void TakeDamage(float amount, Vector3 point, Vector3 direction)
        {
            if (!IsAlive || amount <= 0f) return;
            amount *= Mathf.Max(0f, damageTakenMultiplier);
            if (DamageFilter != null)
            {
                try { amount = DamageFilter(this, amount); }
                catch (Exception e) { Debug.LogException(e); }
            }
            if (amount <= 0f) return;
            try { Hurt?.Invoke(amount, point, direction); }
            catch (Exception e) { Debug.LogException(e); }
            ApplyDamage(amount);
        }

        void ApplyDamage(float amount)
        {
            int before = SegmentsHolding(Current);
            Current = Mathf.Max(0f, Current - amount);
            _lastDamage = Time.time;
            IsRegenerating = false;
            int after = SegmentsHolding(Current);
            Damaged?.Invoke(amount);
            for (int i = before - 1; i >= after; i--) SegmentLost?.Invoke(i);
            if (Current <= 0f) Die();
        }

        /// <summary>Heals and returns how much was actually restored.</summary>
        public float Heal(float amount)
        {
            if (!IsAlive || amount <= 0f) return 0f;
            float old = Current;
            Current = Mathf.Min(maxHealth, Current + amount);
            float healed = Current - old;
            if (healed > 0f) Healed?.Invoke(healed);
            return healed;
        }

        public void Kill() { if (IsAlive) ApplyDamage(Current + 1f); }

        /// <summary>Changes max health, keeping the same fraction of health (a full bar stays full).</summary>
        public void SetMaxHealth(float value)
        {
            value = Mathf.Max(1f, value);
            if (Mathf.Approximately(value, maxHealth)) return;
            float fraction = Fraction;
            maxHealth = value;
            if (IsAlive) Current = Mathf.Clamp(maxHealth * fraction, 1f, maxHealth);
        }

        /// <summary>Sets health directly, without damage / heal effects (used when loading a saved game).</summary>
        public void RestoreHealth(float value)
        {
            if (!IsAlive) return;
            Current = Mathf.Clamp(value, 1f, maxHealth);
            _lastDamage = Time.time;   // no instant regen straight after loading
            IsRegenerating = false;
        }

        void Die()
        {
            if (_pc != null) _pc.enabled = false;
            bool held = false;
            try { held = DeathHandler != null && DeathHandler(this); }
            catch (Exception e) { Debug.LogException(e); }
            Downed = held;
            _respawnAt = held ? float.PositiveInfinity : Time.time + respawnDelay;
            Died?.Invoke();
        }

        /// <summary>Gets a downed (or dead) player back up where they are, with <paramref name="health"/>.</summary>
        public void Revive(float health)
        {
            if (IsAlive) return;
            Downed = false;
            if (_pc != null) _pc.enabled = true;
            Current = Mathf.Clamp(health, 1f, maxHealth);
            _lastDamage = Time.time;
            IsRegenerating = false;
            _wasAirborne = false;
            _minFallVelocity = 0f;
            Respawned?.Invoke();
        }

        /// <summary>Revives somewhere else (a hospital bed).</summary>
        public void ReviveAt(Vector3 position, Quaternion rotation, float health)
        {
            if (IsAlive) return;
            if (_pc != null)
            {
                _pc.enabled = true;
                _pc.Teleport(position, rotation);
            }
            else
            {
                if (_cc != null) _cc.enabled = false;
                transform.SetPositionAndRotation(position, rotation);
                if (_cc != null) _cc.enabled = true;
            }
            Revive(health);
        }

        public void Respawn()
        {
            if (_pc != null)
            {
                _pc.enabled = true;
                if (respawnAtStart) _pc.Teleport(_spawnPos, _spawnRot);
            }
            else if (respawnAtStart)
            {
                if (_cc != null) _cc.enabled = false;
                transform.SetPositionAndRotation(_spawnPos, _spawnRot);
                if (_cc != null) _cc.enabled = true;
            }
            Downed = false;
            Current = maxHealth;
            _lastDamage = -999f;
            _wasAirborne = false;
            _minFallVelocity = 0f;
            Respawned?.Invoke();
        }

        // ------------------------------------------------------------------ per frame

        void Update()
        {
            if (!IsAlive)
            {
                if (Time.time >= _respawnAt) Respawn();
                return;
            }

            // Regeneration (by default only up to the top of the current quarter).
            float cap = regenMode == RegenMode.Full ? maxHealth : SegmentsHolding(Current) * SegmentSize;
            IsRegenerating = regenMode != RegenMode.Off && Current < cap && Time.time - _lastDamage >= regenDelay;
            if (IsRegenerating)
            {
                Current += regenPerSecond * Time.deltaTime;
                if (Current >= cap - 0.001f) { Current = cap; IsRegenerating = false; }   // land exactly on the quarter line
            }
            // Steady trickle (trinkets): any time you're up, all the way to full.
            if (bonusRegenPerSecond > 0f && !Downed && Current < maxHealth)
                Current = Mathf.Min(maxHealth, Current + bonusRegenPerSecond * Time.deltaTime);

            TrackFall();

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (debugKeys && kb != null && !CityPlayerController.UIWantsCursor)
            {
                // Debug hotkeys only on keys no action uses where you are (H is the horn in a car).
                var ctx = CityPlayerController.Active != null && CityPlayerController.Active.InVehicle ? BindContext.Driving | BindContext.Riding : BindContext.OnFoot;
                if (kb.kKey.wasPressedThisFrame && !Keybinds.IsBound((int)Key.K, ctx)) TakeDamage(15f);
                if (kb.hKey.wasPressedThisFrame && !Keybinds.IsBound((int)Key.H, ctx)) Heal(25f);
            }
#endif
        }

        void TrackFall()
        {
            if (!fallDamage || _cc == null || !_cc.enabled) return;
            bool grounded = _cc.isGrounded;
            if (!grounded) _minFallVelocity = Mathf.Min(_minFallVelocity, _cc.velocity.y);
            else if (_wasAirborne)
            {
                float impact = -_minFallVelocity;
                if (impact > safeFallSpeed) TakeDamage((impact - safeFallSpeed) * damagePerExtraSpeed, transform.position, Vector3.down);
                _minFallVelocity = 0f;
            }
            _wasAirborne = !grounded;
        }
    }
}
