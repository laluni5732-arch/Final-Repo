using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Districts
{
    /// <summary>
    /// Drivers at the wheel of the road traffic near the camera. When someone takes a car, its driver bails out and
    /// runs (or gets dragged out and thrown, <see cref="CarjackVictim"/>). They can be shot through the glass and the
    /// doors (<see cref="DriverBody"/>): a dead driver slumps over the wheel, the horn blares, and the car leaves the
    /// traffic and rolls on until it stops (<see cref="DeadDriverCar"/>). The body stays in the seat until someone
    /// pulls it out, the car goes back into the traffic, or the camera is far away.
    /// Drivers are local to each game; in co-op a kill is shared (<see cref="NetKilled"/> / <see cref="ApplyRemoteKill"/>).
    /// </summary>
    public class TrafficDrivers : MonoBehaviour
    {
        public static TrafficDrivers Instance { get; private set; }

        /// <summary>Co-op: this game shot a traffic driver dead (raised before the car is knocked loose).</summary>
        public static System.Action<CityVehicle> NetKilled;

        /// <summary>Dead drivers left sitting in their cars at most (the farthest goes first).</summary>
        public const int MaxDead = 8;

        public float radius = 75f;
        /// <summary>A dead driver's body goes when the camera is this far from the car.</summary>
        public float deadRadius = 220f;

        readonly Dictionary<CityVehicle, GameObject> _drivers = new Dictionary<CityVehicle, GameObject>();
        readonly Dictionary<CityVehicle, DriverBody> _dead = new Dictionary<CityVehicle, DriverBody>();
        // Car → when it was first seen out of the traffic with its live driver still in it.
        readonly Dictionary<CityVehicle, float> _left = new Dictionary<CityVehicle, float>();
        // Co-op: cars whose driver another player killed while we had no driver in them (net index → when).
        readonly Dictionary<int, float> _remoteDead = new Dictionary<int, float>();
        readonly List<CityVehicle> _remove = new List<CityVehicle>(), _eject = new List<CityVehicle>();
        float _next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { NetKilled = null; Instance = null; }

        void Awake() => Instance = this;

        void OnEnable() => CarEntry.Started += OnCarjack;
        void OnDisable() => CarEntry.Started -= OnCarjack;

        void OnDestroy()
        {
            foreach (var kv in _drivers)
            {
                if (kv.Key != null && kv.Key.Occupant == kv.Value) kv.Key.Occupant = null;
                if (kv.Value != null) Destroy(kv.Value);
            }
            _drivers.Clear();
            foreach (var kv in _dead)
            {
                if (kv.Value == null) continue;
                if (kv.Key != null && kv.Key.Occupant == kv.Value.gameObject) kv.Key.Occupant = null;
                Destroy(kv.Value.gameObject);
            }
            _dead.Clear();
            _left.Clear();
            if (Instance == this) Instance = null;
        }

        // ================================================================== queries (HUD, tests)

        /// <summary>The live driver at the wheel of <paramref name="v"/> (null if none, or dead).</summary>
        public static DriverBody DriverOf(CityVehicle v)
        {
            var s = Instance;
            if (s == null || v == null || !s._drivers.TryGetValue(v, out var go) || go == null) return null;
            return go.GetComponent<DriverBody>();
        }

        /// <summary>The dead driver slumped in <paramref name="v"/> (null if none).</summary>
        public static DriverBody DeadIn(CityVehicle v)
        {
            var s = Instance;
            return s != null && v != null && s._dead.TryGetValue(v, out var b) ? b : null;
        }

        public static int DeadCount => Instance != null ? Instance._dead.Count : 0;

        // ================================================================== carjacks

        /// <summary>The player is stealing a car with someone at the wheel: that driver (alive or dead) gets dragged out.</summary>
        void OnCarjack(CarEntry e)
        {
            var v = e.Vehicle;
            if (v == null) return;
            GameObject go = null;
            bool dead = false;
            if (_drivers.TryGetValue(v, out var live) && live != null) { go = live; _drivers.Remove(v); }
            else if (_dead.TryGetValue(v, out var body) && body != null) { go = body.gameObject; dead = true; _dead.Remove(v); }
            else return;
            _left.Remove(v);
            if (v.Occupant == go) v.Occupant = null;
            var rig = go.GetComponentInChildren<BountyRig>();
            if (rig == null) { Destroy(go); return; }
            var victim = TakeOut(go, v, dead, out var limp);
            go.name = dead ? "Dead Driver" : "Carjacked Driver";
            victim.entry = e;
            victim.rig = rig;
            victim.dead = dead;
            victim.limp = limp;
            if (limp != null) { limp.external = true; limp.StopHorn(); }
        }

        /// <summary>
        /// Lifts a driver's body out of the car's hierarchy (its hit zones go: from here on it's a person on the street)
        /// and gives it a <see cref="CarjackVictim"/>, carrying over where a dead one was shot.
        /// </summary>
        CarjackVictim TakeOut(GameObject go, CityVehicle v, bool dead, out DeadDriverPose limp)
        {
            var victim = go.AddComponent<CarjackVictim>();
            var body = go.GetComponent<DriverBody>();
            if (body != null)
            {
                victim.woundBone = body.WoundBone;
                victim.woundLocal = body.WoundLocal;
                victim.woundDir = body.WoundDir;
                DestroyImmediate(body);   // its hit zones go with it
            }
            var kin = go.GetComponent<Rigidbody>();
            if (kin != null) DestroyImmediate(kin);
            if (v != null && v.TryGetComponent<DeadDriverCar>(out var coast)) Destroy(coast);
            limp = dead ? go.GetComponent<DeadDriverPose>() : null;
            go.transform.SetParent(transform, true);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return victim;
        }

        // ================================================================== deaths

        /// <summary>
        /// A driver was shot dead at the wheel. <paramref name="local"/>: this game killed them (feed, panic, co-op,
        /// and the car leaves the traffic); otherwise another player did and their game moves the car.
        /// </summary>
        internal void OnKilled(DriverBody b, Vector3 point, Vector3 dir, bool local)
        {
            if (b == null || b.Vehicle == null) return;
            var v = b.Vehicle;
            if (_drivers.TryGetValue(v, out var go) && go == b.gameObject) _drivers.Remove(v);
            _left.Remove(v);
            _dead[v] = b;
            v.Occupant = b.gameObject;
            b.Die(dir);
            if (local)
            {
                PedestrianSystem.RaiseKilled(point, false);
                PedestrianSystem.Alarm(point, 45f);
                try { NetKilled?.Invoke(v); }
                catch (System.Exception e) { Debug.LogException(e); }
            }
            // The foot comes off the pedals: the car leaves the traffic and rolls on under this game's physics.
            if (local && v.State == CityVehicle.Mode.Traffic) CityVehicles.KnockLoose(v, Vector3.zero);
            if (v.State == CityVehicle.Mode.Local && !v.Driven)
            {
                var coast = v.GetComponent<DeadDriverCar>();
                if (coast == null) coast = v.gameObject.AddComponent<DeadDriverCar>();
                coast.Begin(v, b.Pose != null ? b.Pose.Side : 1f);
            }
            CapDead();
        }

        /// <summary>Co-op: another player shot the driver of <paramref name="v"/>.</summary>
        public static void ApplyRemoteKill(CityVehicle v)
        {
            var s = Instance;
            if (s == null || v == null) return;
            if (s._dead.ContainsKey(v)) return;
            if (s._drivers.TryGetValue(v, out var go) && go != null && go.TryGetComponent<DriverBody>(out var b))
            {
                s.OnKilled(b, b.transform.position + Vector3.up, v.transform.right, false);
                return;
            }
            // No driver in our copy of that car (too far, or already run off): one appears dead when it comes near.
            if (v.NetIndex >= 0) s._remoteDead[v.NetIndex] = Time.time;
        }

        void CapDead()
        {
            var cam = Camera.main;
            var c = cam != null ? cam.transform.position : Vector3.zero;
            while (_dead.Count > MaxDead)
            {
                CityVehicle far = null;
                float best = -1f;
                foreach (var kv in _dead)
                {
                    float d = kv.Key != null ? (kv.Key.transform.position - c).sqrMagnitude : float.MaxValue;
                    if (d > best) { best = d; far = kv.Key; }
                }
                RemoveDead(far);
            }
        }

        void RemoveDead(CityVehicle v)
        {
            if (!_dead.TryGetValue(v, out var b)) { _dead.Remove(v); return; }
            _dead.Remove(v);
            if (b == null) return;
            if (v != null && v.Occupant == b.gameObject) v.Occupant = null;
            if (v != null && v.TryGetComponent<DeadDriverCar>(out var coast)) Destroy(coast);
            Destroy(b.gameObject);
        }

        /// <summary>
        /// Someone took the wheel of a car with a dead driver in it without the walk-up (a co-op crewmate on their
        /// machine, a script): the body ends up on the road by the driver's door.
        /// </summary>
        void Eject(CityVehicle v, DriverBody b)
        {
            _dead.Remove(v);
            if (b == null) return;
            var go = b.gameObject;
            if (v.Occupant == go) v.Occupant = null;
            var rig = go.GetComponentInChildren<BountyRig>();
            var victim = TakeOut(go, v, true, out var limp);
            if (limp != null) Destroy(limp);
            go.name = "Dead Driver";
            if (rig == null) { Destroy(go); return; }
            var tr = v.transform;
            var door = tr.position - tr.right * (v.Model != null ? v.Model.HalfWidth + 0.55f : 1.4f);
            door.y = HumanRagdoll.GroundUnder(door + Vector3.up).y;
            go.transform.SetPositionAndRotation(door, Quaternion.LookRotation(-tr.right, Vector3.up));
            rig.Sit = 0.5f;
            victim.rig = rig;
            victim.DropDead(-tr.right * 0.8f, v.Colliders);
        }

        // ================================================================== per tick

        void Update()
        {
            if (Time.time < _next) return;
            // One new driver per tick, ticking more often: three at once (a few ms of building people) was a hitch
            // every third of a second while driving.
            _next = Time.time + 0.12f;
            var sys = CityTrafficSystem.Instance;
            var cam = Camera.main;
            if (sys == null || cam == null)
            {
                if (_drivers.Count > 0 || _dead.Count > 0) OnDestroy();
                Instance = this;
                return;
            }
            var center = cam.transform.position;
            float r2 = radius * radius, out2 = (radius + 20f) * (radius + 20f);

            // Drivers whose car left the traffic (stolen / taken) or drove away.
            _remove.Clear();
            foreach (var kv in _drivers)
            {
                var v = kv.Key;
                if (v == null || kv.Value == null) { _remove.Add(v); continue; }
                if (v.State != CityVehicle.Mode.Traffic)
                {
                    // A crewmate's game moved it: a moment's grace (their "driver killed" may be on its way).
                    if (!_left.TryGetValue(v, out float since)) { _left[v] = since = Time.time; }
                    if (v.State == CityVehicle.Mode.Remote && Time.time - since < 0.6f) continue;
                    // Someone took it (without dragging them out): the driver gets out and runs.
                    if (v.Occupant == kv.Value) v.Occupant = null;
                    var door = v.transform.position - v.transform.right * 1.4f;
                    door.y = v.transform.position.y;
                    PedestrianSystem.SpawnFleeing(door, v.transform.position + v.transform.right * 2f);
                    _remove.Add(v);
                    continue;
                }
                _left.Remove(v);
                if ((v.transform.position - center).sqrMagnitude > out2) _remove.Add(v);
            }
            foreach (var v in _remove)
            {
                if (v != null && _drivers.TryGetValue(v, out var go) && go != null)
                {
                    if (v.Occupant == go) v.Occupant = null;
                    Destroy(go);
                }
                if (v != null) _left.Remove(v);
                _drivers.Remove(v);
            }

            // Dead drivers: gone when their car rejoins the traffic or the camera is far; out on the road when someone
            // drives the car off without the walk-up.
            _remove.Clear();
            _eject.Clear();
            foreach (var kv in _dead)
            {
                var v = kv.Key;
                var b = kv.Value;
                if (v == null || b == null) { _remove.Add(v); continue; }
                bool recycled = v.State == CityVehicle.Mode.Traffic && Time.time - b.DiedAt > 5f;
                bool far = (v.transform.position - center).sqrMagnitude > deadRadius * deadRadius;
                if (recycled || far) { _remove.Add(v); continue; }
                if (v.Driven) _eject.Add(v);
            }
            foreach (var v in _remove) RemoveDead(v);
            foreach (var v in _eject) if (_dead.TryGetValue(v, out var b)) Eject(v, b);

            int added = 0;
            foreach (var car in sys.cars)
            {
                var v = car.vehicle;
                if (v == null || v.State != CityVehicle.Mode.Traffic || _drivers.ContainsKey(v) || _dead.ContainsKey(v) || v.Model == null || v.Model.seats == null || v.Model.seats.Length == 0) continue;
                if ((v.transform.position - center).sqrMagnitude > r2) continue;
                var d = MakeDriver(v);
                _drivers[v] = d;
                v.Occupant = d;
                if (_remoteDead.Remove(v.NetIndex) && d.TryGetComponent<DriverBody>(out var rb)) OnKilled(rb, d.transform.position + Vector3.up, v.transform.right, false);
                if (++added >= 1) break;
            }

            // Co-op: a car a crewmate's shot left without a driver, now near us (out of the traffic): its dead driver.
            if (_remoteDead.Count > 0 && added == 0)
            {
                int found = -1;
                foreach (var kv in _remoteDead)
                {
                    if (Time.time - kv.Value > 180f) { found = kv.Key; break; }   // stale: forget it
                    var v = CityVehicles.Find(kv.Key);
                    if (v == null || v.Model == null || v.Model.seats == null || v.Model.seats.Length == 0) { found = kv.Key; break; }
                    if (v.State == CityVehicle.Mode.Traffic || v.Driven || v.Occupant != null || _dead.ContainsKey(v)) continue;
                    if ((v.transform.position - center).sqrMagnitude > r2) continue;
                    var d = MakeDriver(v);
                    v.Occupant = d;
                    if (d.TryGetComponent<DriverBody>(out var rb)) { OnKilled(rb, d.transform.position + Vector3.up, v.transform.right, false); rb.Pose?.SkipToRest(); }
                    found = kv.Key;
                    break;
                }
                if (found >= 0) _remoteDead.Remove(found);
            }
        }

        static GameObject MakeDriver(CityVehicle v)
        {
            var holder = new GameObject("Driver");
            holder.transform.SetParent(v.transform, false);
            holder.transform.localPosition = v.Model.seats[0];
            holder.transform.localRotation = Quaternion.identity;
            try
            {
                var rng = new System.Random(v.NetIndex * 7919 + 17);
                var zone = CityZones.HasLayout ? CityZones.ZoneAt(v.transform.position) : ZoneId.Downtown;
                var rig = HumanFactory.Create(HumanFactory.RandomLook(rng, zone), holder.transform);
                rig.Sit = 1f;
                holder.transform.localPosition = v.Model.seats[0] - Vector3.up * rig.HipHeight;
                foreach (var r in holder.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                holder.AddComponent<DriverBody>().Init(v, rig, rng.Next());
            }
            catch (System.Exception e) { Debug.LogException(e); }
            return holder;
        }

        // ================================================================== the horn

        static AudioClip _hornClip;

        /// <summary>A car horn (two tones, a seamless half-second loop): a head on the wheel holds it down.</summary>
        internal static AudioClip HornClip
        {
            get
            {
                if (_hornClip != null) return _hornClip;
                const int rate = 22050;
                int n = rate / 2;
                var data = new float[n];
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)rate;
                    float a = Mathf.Sin(2f * Mathf.PI * 410f * t), b = Mathf.Sin(2f * Mathf.PI * 510f * t);
                    data[i] = Mathf.Clamp((a + b) * 0.9f, -0.6f, 0.6f);
                }
                _hornClip = AudioClip.Create("Stuck Horn", n, 1, rate, false);
                _hornClip.SetData(data, 0);
                _hornClip.hideFlags = HideFlags.DontSave;
                return _hornClip;
            }
        }
    }

    /// <summary>
    /// A traffic driver's body while they sit at the wheel: a seated torso and a head that bullets reach through the
    /// car's glass and doors (<see cref="DriverHitZone"/>, <see cref="IShelteredHitbox"/>), and their health (like a
    /// passer-by: two or three pistol rounds, one to the head). The zones sit under a kinematic body of their own on the
    /// Pedestrian layer, so they're no part of the car's physics and cars and cameras look through them.
    /// </summary>
    [DefaultExecutionOrder(1000)]   // after BountyRig has posed the body this frame: the zones follow it
    [DisallowMultipleComponent]
    public sealed class DriverBody : MonoBehaviour, IDamageable
    {
        public const float StartHealth = 60f, HeadMultiplier = 3f;

        public CityVehicle Vehicle { get; private set; }
        public BountyRig Rig { get; private set; }
        public bool Dead { get; private set; }
        public float DiedAt { get; private set; } = -1f;
        public float Health { get; private set; } = StartHealth;
        public DeadDriverPose Pose { get; private set; }
        /// <summary>Where the last shot went in (local to the bone it hit) and which way it went, for the wound on the body later.</summary>
        public Transform WoundBone { get; private set; }
        public Vector3 WoundLocal { get; private set; }
        public Vector3 WoundDir { get; private set; }
        /// <summary>The zones (for tests: aim at them).</summary>
        public Collider TorsoZone => _torsoCol;
        public Collider HeadZone => _headCol;

        public bool IsAlive => !Dead && Rig != null;

        Transform _torso, _head;
        CapsuleCollider _torsoCol;
        SphereCollider _headCol;
        int _seed;

        internal void Init(CityVehicle v, BountyRig rig, int seed)
        {
            Vehicle = v;
            Rig = rig;
            _seed = seed;
            var kin = gameObject.AddComponent<Rigidbody>();
            kin.isKinematic = true;
            kin.useGravity = false;
            kin.excludeLayers = ~0;   // touches nothing: it's only there to be shot
            float k = Scale;
            _torsoCol = Zone("Hit Torso", false).gameObject.AddComponent<CapsuleCollider>();
            _torsoCol.direction = 1;
            _torsoCol.radius = 0.17f * k;
            _torso = _torsoCol.transform;
            _headCol = Zone("Hit Head", true).gameObject.AddComponent<SphereCollider>();
            _headCol.radius = 0.12f * k;
            _head = _headCol.transform;
            Follow();
        }

        float Scale => Rig != null ? Mathf.Clamp(Rig.HipHeight / 0.95f, 0.6f, 1.6f) : 1f;

        DriverHitZone Zone(string name, bool head)
        {
            var go = new GameObject(name) { layer = CityLayers.Pedestrian };
            go.transform.SetParent(transform, false);
            var z = go.AddComponent<DriverHitZone>();
            z.body = this;
            z.head = head;
            return z;
        }

        void OnDestroy()
        {
            if (_torso != null) Destroy(_torso.gameObject);
            if (_head != null) Destroy(_head.gameObject);
        }

        void LateUpdate() => Follow();

        /// <summary>The zones follow the seated (or slumped) body.</summary>
        void Follow()
        {
            if (Rig == null || Rig.Hips == null || _torso == null || _head == null) return;
            var hips = Rig.Hips.position;
            var top = Rig.Neck != null ? Rig.Neck.position : Rig.Head != null ? Rig.Head.position : hips + transform.up * 0.55f;
            var d = top - hips;
            float len = d.magnitude;
            if (len < 0.05f) { d = transform.up; len = 0.55f; }
            _torso.SetPositionAndRotation((hips + top) * 0.5f, Quaternion.FromToRotation(Vector3.up, d / len));
            _torsoCol.height = len + _torsoCol.radius * 2f;
            _head.position = SkullCentre(Rig);
        }

        /// <summary>The middle of the skull: a little up the head from the head bone (which sits at its base).</summary>
        internal static Vector3 SkullCentre(BountyRig rig)
        {
            if (rig == null || rig.Head == null) return rig != null && rig.Hips != null ? rig.Hips.position + Vector3.up * 0.7f : Vector3.zero;
            var below = rig.Neck != null ? rig.Neck : rig.Chest;
            var up = below != null ? rig.Head.position - below.position : rig.Head.up;
            if (up.sqrMagnitude < 1e-6f) up = rig.Head.up;
            float k = Mathf.Clamp(rig.HipHeight / 0.95f, 0.6f, 1.6f);
            return rig.Head.position + up.normalized * 0.09f * k;
        }

        public void TakeDamage(float amount, Vector3 point, Vector3 direction) => Hit(amount, point, direction, false);

        internal void Hit(float amount, Vector3 point, Vector3 dir, bool head)
        {
            if (Rig == null) return;
            if (Dead)
            {
                if (amount > 0f) BloodFX.Spray(point, dir, 0.35f);
                return;
            }
            if (head) amount *= HeadMultiplier;
            amount = Mathf.Max(0f, amount);
            Health -= amount;
            BloodFX.Spray(point, dir, Mathf.Clamp01(amount / 45f));
            var bone = NearestBone(point);
            if (bone != null)
            {
                WoundBone = bone;
                WoundLocal = bone.InverseTransformPoint(point);
                WoundDir = bone.InverseTransformDirection(dir.sqrMagnitude > 1e-6f ? dir.normalized : -transform.forward);
            }
            if (Health > 0f)
            {
                Rig.Hit(dir, 0.6f);
                PedestrianSystem.Alarm(point, 35f);
                return;
            }
            var sys = TrafficDrivers.Instance;
            if (sys != null) sys.OnKilled(this, point, dir, true);
            else Die(dir);
        }

        Transform NearestBone(Vector3 p)
        {
            Transform best = null;
            float bd = float.MaxValue;
            foreach (var b in new[] { Rig.Head, Rig.Neck, Rig.Chest, Rig.Spine, Rig.Hips, Rig.LUpperArm, Rig.RUpperArm })
            {
                if (b == null) continue;
                float d = (b.position - p).sqrMagnitude;
                if (d < bd) { bd = d; best = b; }
            }
            return best;
        }

        /// <summary>Dead at the wheel: the slump (and the horn) starts.</summary>
        internal void Die(Vector3 shotDir)
        {
            if (Dead) return;
            Dead = true;
            DiedAt = Time.time;
            Health = 0f;
            Pose = gameObject.GetComponent<DeadDriverPose>();
            if (Pose == null) Pose = gameObject.AddComponent<DeadDriverPose>();
            Pose.Begin(Vehicle, Rig, shotDir, _seed);
        }
    }

    /// <summary>A driver's hit zone (seated torso or head): shots through the car count here.</summary>
    public sealed class DriverHitZone : MonoBehaviour, IShelteredHitbox, IDamageable
    {
        internal DriverBody body;
        internal bool head;
        public Transform Shelter => body != null && body.Vehicle != null ? body.Vehicle.transform : null;
        public bool IsAlive => body != null && body.IsAlive;
        public bool IsHead => head;
        public void TakeDamage(float amount, Vector3 point, Vector3 direction)
        {
            if (body != null) body.Hit(amount, point, direction, head);
        }
    }

    /// <summary>
    /// A driver shot dead at the wheel, drawn on top of their seated pose: the shot jolts them, they fold forward
    /// with the forehead on the top of the steering wheel and the arms hanging, and (most of the time) the horn
    /// blares under their weight until the body slides off the wheel to one side. While someone drags the body out
    /// (<see cref="CarjackVictim"/>) the pose is driven from outside: <see cref="Slump"/> fades as they're hauled up
    /// by the collar and <see cref="Limp"/> lets the head and arms hang.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DeadDriverPose : MonoBehaviour
    {
        /// <summary>Driven from outside (being dragged out): the timeline stops and only <see cref="Slump"/> / <see cref="Limp"/> count.</summary>
        public bool external;
        public float Slump, Limp;
        /// <summary>Which way the head turns on the wheel and the body slides off it (+1 = towards the passenger seat).</summary>
        public float Side { get; private set; } = 1f;
        public bool HornOn => _horn != null && _horn.isPlaying;
        public bool HornWasOn { get; private set; }
        /// <summary>Seconds since death.</summary>
        public float Age => _age;
        /// <summary>When (seconds after death) the body slides off the wheel.</summary>
        public float SlideAt => _slideAt;
        /// <summary>The point on the steering wheel the forehead rests on (world).</summary>
        public Vector3 WheelRestPoint => WheelRest();

        CityVehicle _v;
        BountyRig _rig;
        float _age, _slideAt, _jolt, _slide, _arm;
        bool _hornWanted, _hornDone;
        AudioSource _horn;
        Vector3 _shotLocal;

        const float JoltTime = 0.2f, FallStart = 0.14f, FallTime = 0.5f;
        float LandAt => FallStart + FallTime;

        internal void Begin(CityVehicle v, BountyRig rig, Vector3 shotDir, int seed)
        {
            _v = v;
            if (_rig != null) _rig.Posed -= Apply;
            _rig = rig;
            if (_rig != null) _rig.Posed += Apply;
            var rng = new System.Random(seed);
            Side = rng.Next(2) == 0 ? -1f : 1f;
            _slideAt = 6f + (float)rng.NextDouble() * 9f;   // 6-15 s on the wheel
            _hornWanted = rng.NextDouble() < 0.8;
            _arm = (float)rng.NextDouble();
            _shotLocal = v != null && shotDir.sqrMagnitude > 1e-6f ? v.transform.InverseTransformDirection(shotDir.normalized) : Vector3.forward;
            _age = 0f;
        }

        /// <summary>Straight to lying on the wheel (a body that was already dead when it came into view).</summary>
        public void SkipToRest()
        {
            _age = LandAt + 1f;
            _hornWanted = false;
        }

        public void StopHorn()
        {
            _hornDone = true;
            if (_horn != null) _horn.Stop();
        }

        void OnDestroy()
        {
            if (_rig != null) _rig.Posed -= Apply;
            if (_horn != null) Destroy(_horn);
        }

        void Update()
        {
            if (external)
            {
                if (_horn != null && _horn.isPlaying) _horn.Stop();
                _jolt = 0f;
                _slide = Mathf.MoveTowards(_slide, 0f, Time.deltaTime * 3f);
                return;
            }
            float dt = Time.deltaTime;
            _age += dt;
            // The shot: a jerk (head snaps, the chest kicks), then the body folds forward, falling faster as it goes,
            // and bounces once as the head meets the wheel.
            _jolt = _age < JoltTime ? Mathf.Sin(Mathf.PI * _age / JoltTime) : 0f;
            float fall = Mathf.Clamp01((_age - FallStart) / FallTime);
            float s = fall * fall;
            float after = _age - LandAt;
            if (after > 0f) s += Mathf.Exp(-after * 9f) * Mathf.Sin(after * 26f) * 0.06f;
            Slump = s;
            _slide = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_age - _slideAt) / 1.3f));
            Limp = 0f;

            // The horn: on while the head is on the wheel.
            bool want = _hornWanted && !_hornDone && _age >= LandAt && _age < _slideAt + 0.35f && _v != null;
            if (want && _horn == null) _horn = MakeHorn();
            if (_horn != null)
            {
                if (want && !_horn.isPlaying) { _horn.Play(); HornWasOn = true; }
                else if (!want && _horn.isPlaying) _horn.Stop();
            }
            if (_age >= _slideAt + 0.35f) _hornDone = true;
        }

        AudioSource MakeHorn()
        {
            var a = _v.gameObject.AddComponent<AudioSource>();
            a.clip = TrafficDrivers.HornClip;
            a.loop = true;
            a.playOnAwake = false;
            a.spatialBlend = 1f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 6f;
            a.maxDistance = 110f;
            a.dopplerLevel = 0f;
            a.volume = 0.5f;
            return a;
        }

        /// <summary>Where the forehead rests: on top of the steering wheel's rim, a little towards the driver.</summary>
        Vector3 WheelRest()
        {
            if (_v == null || _v.Model == null) return transform.position + transform.forward * 0.5f + transform.up * 1.1f;
            var car = _v.transform;
            var m = _v.Model;
            var centre = _v.SteeringWheel != null ? _v.SteeringWheel.position : car.TransformPoint(m.wheelCenter);
            var rot = car.rotation * m.wheelRotation;    // Z down the column, away from the driver
            return centre + rot * Vector3.up * (m.steeringRadius * 0.9f) - rot * Vector3.forward * 0.06f + car.up * 0.07f;
        }

        void Apply()
        {
            if (_rig == null || _rig.Root == null) return;
            var root = _rig.Root;
            var R = root.right;
            var U = root.up;
            var F = root.forward;
            float s = Mathf.Max(0f, Slump), limp = Mathf.Clamp01(Limp);
            var head = _rig.Head;

            // The shot's jolt: the head snaps back and the chest kicks the way the bullet went.
            if (_jolt > 0f)
            {
                float side = Mathf.Clamp(_shotLocal.x, -1f, 1f);
                if (_rig.Spine != null) _rig.Spine.rotation = Quaternion.AngleAxis(-9f * _jolt, R) * Quaternion.AngleAxis(-side * 8f * _jolt, F) * _rig.Spine.rotation;
                if (head != null) head.rotation = Quaternion.AngleAxis(-26f * _jolt, R) * head.rotation;
            }

            // Folded over the wheel: pitch the spine and chest forward until the skull reaches the rim.
            if (s > 0.001f && head != null)
            {
                var target = WheelRest();
                Bend(_rig.Spine, target, R, 0.6f, s);
                if (_rig.Chest != _rig.Spine) Bend(_rig.Chest, target, R, 1f, s);
                if (_rig.Neck != null) Bend(_rig.Neck, target, R, 0.7f, s);
                // Cheek on the wheel: the face turns to one side.
                head.rotation = Quaternion.AngleAxis(Side * 38f * Mathf.Min(1f, s), F) * Quaternion.AngleAxis(Side * 30f * Mathf.Min(1f, s), U) * head.rotation;
            }
            // Later the weight shifts and the body slides off the wheel, sideways.
            if (_slide > 0f && _rig.Spine != null)
                _rig.Spine.rotation = Quaternion.AngleAxis(-Side * 26f * _slide, F) * _rig.Spine.rotation;
            // Being dragged: the head lolls.
            if (limp > 0f && head != null)
                head.rotation = Quaternion.AngleAxis(40f * limp, R) * Quaternion.AngleAxis(Side * 22f * limp, F) * head.rotation;

            // Arms hang (towards the real ground: a car on its side has them hanging into the door).
            float arms = Mathf.Clamp01(Mathf.Max(Mathf.Min(1f, s), limp));
            if (arms > 0f)
            {
                Hang(_rig.LUpperArm, _rig.LForeArm, _rig.LHand, -R, F, arms, 0.2f + _arm * 0.15f);
                Hang(_rig.RUpperArm, _rig.RForeArm, _rig.RHand, R, F, arms, 0.35f - _arm * 0.15f);
            }
        }

        /// <summary>Pitches <paramref name="bone"/> about <paramref name="axis"/> so the skull swings towards <paramref name="target"/>.</summary>
        void Bend(Transform bone, Vector3 target, Vector3 axis, float share, float w)
        {
            if (bone == null) return;
            var skull = DriverBody.SkullCentre(_rig);
            var from = Vector3.ProjectOnPlane(skull - bone.position, axis);
            var to = Vector3.ProjectOnPlane(target - bone.position, axis);
            if (from.sqrMagnitude < 1e-6f || to.sqrMagnitude < 1e-6f) return;
            float a = Mathf.Clamp(Vector3.SignedAngle(from, to, axis), -5f, 80f) * share * w;
            bone.rotation = Quaternion.AngleAxis(a, axis) * bone.rotation;
        }

        static void Hang(Transform upper, Transform fore, Transform hand, Vector3 outward, Vector3 fwd, float w, float reach)
        {
            if (upper == null || fore == null) return;
            var want = (Vector3.down + fwd * reach + outward * 0.1f).normalized;
            var cur = fore.position - upper.position;
            if (cur.sqrMagnitude > 1e-6f) upper.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(cur, want), w) * upper.rotation;
            if (hand == null) return;
            var want2 = (Vector3.down + fwd * (reach + 0.25f)).normalized;
            var cur2 = hand.position - fore.position;
            if (cur2.sqrMagnitude > 1e-6f) fore.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(cur2, want2), w) * fore.rotation;
        }
    }

    /// <summary>
    /// A car whose driver was shot: off the gas, the dead weight on the wheel pulling it gently to one side, rolling
    /// on until it stops, then held there. Gone as soon as anyone takes the wheel (or another game takes the car).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DeadDriverCar : MonoBehaviour
    {
        CityVehicle _v;
        float _drift, _steer;

        internal void Begin(CityVehicle v, float side)
        {
            _v = v;
            _drift = side * Random.Range(0.06f, 0.16f);
            _steer = 0f;
        }

        void FixedUpdate()
        {
            var p = _v != null ? _v.Physics : null;
            if (_v == null || p == null || _v.Driven || _v.State != CityVehicle.Mode.Local || !p.enabled)
            {
                if (p != null && _v != null && !_v.Driven) p.ResetInputs();
                Destroy(this);
                return;
            }
            float sp = Mathf.Abs(p.ForwardSpeed);
            _steer = Mathf.MoveTowards(_steer, _drift, Time.fixedDeltaTime * 0.12f);
            p.throttle = 0f;
            p.steer = _steer;
            // A light drag of the brakes while rolling (at a standstill brake would mean reverse), then parked.
            p.brake = sp > 2f ? 0.05f : 0f;
            p.handbrake = sp < 0.8f;
        }
    }
}
