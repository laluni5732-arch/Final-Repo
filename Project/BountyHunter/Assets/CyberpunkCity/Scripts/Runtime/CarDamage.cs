using System;
using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// A car's health (every drivable car and the motorbike). Crashes take health by how hard they were (walls,
    /// other cars, street furniture, people), see <see cref="CrashDamage"/>. Below <see cref="DamagedBelow"/> the engine
    /// smokes and loses a little power; below <see cref="CriticalBelow"/> it pours dark smoke, sputters, tops out
    /// lower and slowly loses health while you drive it (get it to a mechanic); at 0 it breaks down and won't drive
    /// (call a tow truck). Traffic cars are reset when they go back into the traffic; your own cars keep their
    /// damage in the save. Added to a car the first time it's hurt (<see cref="Of"/>).
    ///
    /// Co-op: the game that simulates the car decides its health and shares it (<see cref="NetChanged"/>); the copies
    /// on other machines only show it (<see cref="ShowRemote"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public class CarDamage : MonoBehaviour
    {
        public enum Condition { Fine, Damaged, Critical, Broken }

        public const float Max = 100f, DamagedBelow = 60f, CriticalBelow = 25f;
        /// <summary>Health lost per second while a critical car is being driven (25 health: about 100 s of driving).</summary>
        public static float CriticalDrain = 0.25f;
        /// <summary>Tests / cheats: cars take no damage.</summary>
        public static bool Invulnerable;

        /// <summary>A car's condition changed (any car, on every machine; the HUD and tow service check whose it is).</summary>
        public static event Action<CityVehicle, Condition, Condition> ConditionChanged;
        /// <summary>A car this game simulates took damage (amount, where).</summary>
        public static event Action<CityVehicle, float, Vector3> Damaged;
        /// <summary>Co-op (set by CoopWorld): a car this game simulates changed health enough to tell the others.</summary>
        public static Action<CityVehicle, float> NetChanged;
        /// <summary>Set by the tow service: the prompt on a broken-down car (null = the car's usual prompt).</summary>
        public static Func<CityVehicle, string> BrokenPrompt;
        /// <summary>Set by the tow service: interact with / press the flip key in a broken-down car.</summary>
        public static Action<CityVehicle> BrokenInteract;
        /// <summary>Set by the tow service: the dashboard's line for a broken-down car ("TOW TRUCK ON ITS WAY 0:12").</summary>
        public static Func<CityVehicle, string> BrokenStatus;

        static readonly List<CarDamage> _all = new List<CarDamage>();
        public static IReadOnlyList<CarDamage> All => _all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _all.Clear();
            ConditionChanged = null;
            Damaged = null;
            NetChanged = null;
            BrokenPrompt = null;
            BrokenInteract = null;
            BrokenStatus = null;
            Invulnerable = false;
            CriticalDrain = 0.25f;
        }

        // ================================================================== lookups

        /// <summary>The car's damage component (added the first time it's needed).</summary>
        public static CarDamage Of(CityVehicle v)
        {
            if (v == null) return null;
            if (!v.TryGetComponent(out CarDamage d))
            {
                d = v.gameObject.AddComponent<CarDamage>();
                d.Vehicle = v;
            }
            return d;
        }

        /// <summary>The car's damage component if it has one (a car never hurt has none: full health).</summary>
        public static CarDamage Peek(CityVehicle v) => v != null && v.TryGetComponent(out CarDamage d) ? d : null;

        public static float HealthOf(CityVehicle v)
        {
            var d = Peek(v);
            return d != null ? d._health : Max;
        }

        public static Condition StateOf(CityVehicle v) => Classify(HealthOf(v));
        public static bool IsBroken(CityVehicle v) => HealthOf(v) <= 0f;
        public static Condition Classify(float health) =>
            health <= 0f ? Condition.Broken : health < CriticalBelow ? Condition.Critical : health < DamagedBelow ? Condition.Damaged : Condition.Fine;

        /// <summary>
        /// Health a crash takes from the change of speed it caused (m/s): nothing below 3 m/s (kerbs, nudges), about
        /// 17 hitting a wall at 30 mph, about 65 at 60 mph and the whole car at 80. A motorbike takes a quarter more.
        /// </summary>
        public static float CrashDamage(float deltaV, bool bike)
        {
            if (deltaV <= 3f) return 0f;
            return Mathf.Pow(deltaV - 3f, 1.5f) * 0.55f * (bike ? 1.25f : 1f);
        }

        // ================================================================== state

        public CityVehicle Vehicle { get; private set; }
        public float Health => _health;
        public float Health01 => _health / Max;
        public Condition State => Classify(_health);
        public bool IsBrokenDown => _health <= 0f;
        /// <summary>The engine is coughing right now (critical): almost no power for a moment.</summary>
        public bool Sputtering => _sputter > 0f;
        /// <summary>Time.time of the last hit.</summary>
        public float LastHit { get; private set; } = -100f;
        /// <summary>Seconds left before a critical car breaks down if it's driven non-stop.</summary>
        public float SecondsToBreakdown => State == Condition.Critical && CriticalDrain > 0f ? _health / CriticalDrain : float.PositiveInfinity;

        /// <summary>Engine power multiplier: full, a little less damaged, half critical (coughing to nothing), none broken.</summary>
        public float PowerFactor
        {
            get
            {
                switch (State)
                {
                    case Condition.Broken: return 0f;
                    case Condition.Critical: return _sputter > 0f ? 0.15f : 0.55f;
                    case Condition.Damaged: return 0.88f;
                    default: return 1f;
                }
            }
        }

        /// <summary>Top speed multiplier.</summary>
        public float TopSpeedFactor => State switch
        {
            Condition.Broken => 0f,
            Condition.Critical => 0.6f,
            Condition.Damaged => 0.92f,
            _ => 1f,
        };

        float _health = Max, _lastSent = Max, _sputter, _nextSputter = 2f, _brokenT;
        ParticleSystem _smoke;
        Condition _shown = Condition.Fine;

        void Awake()
        {
            if (Vehicle == null) Vehicle = GetComponent<CityVehicle>();
        }

        void OnEnable() { if (!_all.Contains(this)) _all.Add(this); }
        void OnDisable() => _all.Remove(this);

        // ================================================================== changing health

        /// <summary>
        /// A hit on a car this game simulates (crashes, ramming, people, street furniture). Traffic cars on their AI,
        /// co-op copies and scripted cars (taxis, tow trucks) don't take damage.
        /// </summary>
        public void Hit(float amount, Vector3 point)
        {
            if (amount <= 0.05f || Vehicle == null || Invulnerable) return;
            if (Vehicle.State != CityVehicle.Mode.Local || Vehicle.scriptedPose) return;
            LastHit = Time.time;
            try { Damaged?.Invoke(Vehicle, amount, point); } catch (Exception e) { Debug.LogException(e); }
            Change(_health - amount, true);
        }

        /// <summary>Sets the health (repairs, loading a save). Shared with co-op friends when this game simulates the car.</summary>
        public void Set(float health) => Change(health, Vehicle != null && Vehicle.State == CityVehicle.Mode.Local);

        /// <summary>Good as new.</summary>
        public void Repair() => Set(Max);

        /// <summary>Back to full health without telling the network (the car went back into the traffic).</summary>
        public void ResetQuiet()
        {
            _lastSent = Max;
            Change(Max, false);
        }

        /// <summary>Co-op: the health the car's owner reported.</summary>
        public void ShowRemote(float health)
        {
            _lastSent = health;
            Change(health, false);
        }

        void Change(float health, bool share)
        {
            health = Mathf.Clamp(health, 0f, Max);
            if (Mathf.Approximately(health, _health)) return;
            var from = State;
            _health = health;
            var to = State;
            if (share && Vehicle != null && (Mathf.Abs(_health - _lastSent) >= 4f || from != to || _health >= Max || _health <= 0f))
            {
                _lastSent = _health;
                try { NetChanged?.Invoke(Vehicle, _health); } catch (Exception e) { Debug.LogException(e); }
            }
            if (from != to)
            {
                if (to == Condition.Broken) _brokenT = 0f;
                if (to != Condition.Critical) _sputter = 0f;
                ApplyLooks();
                try { ConditionChanged?.Invoke(Vehicle, from, to); } catch (Exception e) { Debug.LogException(e); }
            }
        }

        // ================================================================== per frame

        void Update()
        {
            if (Vehicle == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            var st = State;
            if (st == Condition.Critical)
            {
                // Driving on a dying engine wears it down further.
                var phys = Vehicle.Physics;
                if (Vehicle.State == CityVehicle.Mode.Local && Vehicle.Driven && !Vehicle.scriptedPose && phys != null && phys.enabled &&
                    Mathf.Abs(phys.ForwardSpeed) > 1f && !Invulnerable)
                    Change(_health - CriticalDrain * dt, true);
                if (_sputter > 0f) _sputter -= dt;
                else if ((_nextSputter -= dt) <= 0f)
                {
                    _sputter = UnityEngine.Random.Range(0.25f, 0.6f);
                    _nextSputter = UnityEngine.Random.Range(1.6f, 4.5f);
                }
            }
            if (st == Condition.Broken) _brokenT += dt;
            if (st != _shown) ApplyLooks();
            UpdateSmoke(st);
        }

        void ApplyLooks()
        {
            _shown = State;
            if (_shown == Condition.Fine)
            {
                if (_smoke != null)
                {
                    var em = _smoke.emission;
                    em.rateOverTime = 0f;
                }
                return;
            }
            if (_smoke == null && Vehicle != null && Vehicle.Model != null)
            {
                var m = Vehicle.Model;
                var at = m.twoWheeler ? new Vector3(0f, m.wheelRadius * 1.5f, 0.1f) : new Vector3(0f, m.belt + 0.05f, m.HalfLength - 0.7f);
                _smoke = CityCrashFX.MakeSmoke(Vehicle.transform, at);
            }
        }

        void UpdateSmoke(Condition st)
        {
            if (_smoke == null) return;
            var em = _smoke.emission;
            var main = _smoke.main;
            switch (st)
            {
                case Condition.Fine:
                    em.rateOverTime = 0f;
                    break;
                case Condition.Damaged:
                    em.rateOverTime = 5f;
                    main.startColor = new Color(0.72f, 0.72f, 0.74f, 0.35f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
                    break;
                case Condition.Critical:
                    em.rateOverTime = _sputter > 0f ? 40f : 20f;
                    main.startColor = new Color(0.16f, 0.16f, 0.17f, 0.7f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
                    break;
                case Condition.Broken:
                    // A big black plume that thins to a wisp.
                    float k = Mathf.Clamp01(_brokenT / 25f);
                    em.rateOverTime = Mathf.Lerp(34f, 4f, k);
                    main.startColor = new Color(0.07f, 0.07f, 0.075f, Mathf.Lerp(0.85f, 0.45f, k));
                    main.startSize = new ParticleSystem.MinMaxCurve(Mathf.Lerp(0.6f, 0.35f, k), Mathf.Lerp(1.3f, 0.7f, k));
                    break;
            }
        }

        // ================================================================== mechanic

        /// <summary>
        /// What a mechanic charges to fix a car: the share of its health that's gone times 6% of what the car is
        /// worth (<paramref name="carValue"/>), at least $150. Free when it's (nearly) undamaged.
        /// </summary>
        public static long RepairCost(float health, long carValue)
        {
            float lost = Mathf.Clamp01(1f - health / Max);
            if (lost < 0.005f) return 0;
            long cost = (long)Mathf.Round(lost * Mathf.Max(1000f, carValue) * 0.06f / 10f) * 10;
            return Math.Max(150, cost);
        }
    }
}
