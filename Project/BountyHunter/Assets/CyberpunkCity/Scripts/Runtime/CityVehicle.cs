using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity
{
    /// <summary>
    /// A road car. It starts in the traffic (moved by <see cref="CityTrafficSystem"/>, stopping at lights and for
    /// people); look at it and press E to steal it and drive it yourself (<see cref="CityCarPhysics"/>). Cars that
    /// leave the traffic stay where they are left. In co-op one game simulates each free car (its owner) and the
    /// others mirror it (<see cref="Mode.Remote"/>), and other players can ride along in the free seats.
    /// </summary>
    [DisallowMultipleComponent]
    public class CityVehicle : CityInteractable
    {
        public enum Mode { Traffic, Local, Remote }

        public static readonly List<CityVehicle> All = new List<CityVehicle>();

        /// <summary>
        /// Why the local player may not take the wheel of a car (e.g. a car another player bought), or null.
        /// Shown as the prompt instead of "Drive"; riding along with its driver still works.
        /// </summary>
        public static System.Func<CityVehicle, string> LockedReason;

        /// <summary>A script moves this car (a garage lift, a delivery): parking sleep and wake-up leave it alone.</summary>
        [System.NonSerialized] public bool scriptedPose;

        /// <summary>
        /// Takes over this car's prompt and Interact (e.g. a taxi: "Get in the taxi" instead of steal / drive).
        /// </summary>
        [System.NonSerialized] public CityInteractable interactionProxy;

        /// <summary>
        /// Someone (not a player) sitting at the wheel, e.g. a traffic driver. Stealing the car drags them out
        /// (<see cref="CarEntry"/>). Set by whatever seats them.
        /// </summary>
        [System.NonSerialized] public GameObject Occupant;

        string Locked => !Driven && LockedReason != null ? LockedReason(this) : null;

        /// <summary>Stable number of this car in the city's traffic (identical on every machine with the same seed).</summary>
        public int NetIndex { get; internal set; } = -1;
        public CityCarFactory.Model Model { get; private set; }
        public Mode State { get; private set; } = Mode.Traffic;
        public Rigidbody Body { get; private set; }
        public CityCarPhysics Physics { get; private set; }
        internal CityTrafficSystem.GroundCar TrafficCar;

        /// <summary>Co-op: who simulates this car while it's out of the traffic (255 = nobody / offline).</summary>
        public byte OwnerId { get; internal set; } = 255;
        /// <summary>Someone is at the wheel (the local player, or another player when remote).</summary>
        public bool Driven { get; internal set; }
        /// <summary>The local player is driving it.</summary>
        public bool DrivenLocally => Driven && State == Mode.Local && CityPlayerDriver.Local != null && CityPlayerDriver.Local.Vehicle == this;

        /// <summary>World velocity (traffic, physics or network).</summary>
        public Vector3 Velocity { get; internal set; }
        public float Speed => Velocity.magnitude;
        /// <summary>Seconds since this car was last moving or driven (for parking / returning it to the traffic).</summary>
        public float IdleTime { get; internal set; }
        /// <summary>A co-op request for this car is waiting for the host's answer.</summary>
        public bool RequestPending { get; internal set; }

        /// <summary>Seats: 0 = driver, then passengers (front passenger first).</summary>
        public int SeatCount => Model != null ? Model.SeatCount : 1;
        /// <summary>Player id at the wheel (255 = nobody). Offline the local player is 0.</summary>
        public byte DriverId => !Driven ? (byte)255 : State == Mode.Local ? CityNet.LocalId : OwnerId;
        /// <summary>Player in a passenger seat (1..SeatCount-1), 255 = empty.</summary>
        public byte Passenger(int seat) => _passengers != null && seat >= 1 && seat - 1 < _passengers.Length ? _passengers[seat - 1] : (byte)255;
        public bool HasPassengers { get; private set; }
        /// <summary>Which seat player <paramref name="id"/> is in, or -1.</summary>
        public int SeatOf(byte id)
        {
            if (id == 255) return -1;
            if (DriverId == id) return 0;
            if (_passengers != null) for (int i = 0; i < _passengers.Length; i++) if (_passengers[i] == id) return i + 1;
            return -1;
        }
        /// <summary>First free passenger seat, or -1.</summary>
        public int FreePassengerSeat()
        {
            if (_passengers != null) for (int i = 0; i < _passengers.Length; i++) if (_passengers[i] == 255) return i + 1;
            return -1;
        }
        /// <summary>Hip point of a seat in the world (on a motorbike it leans with the bike).</summary>
        public Vector3 SeatPosition(int seat) => RideFrame.TransformPoint(Model.seats[Mathf.Clamp(seat, 0, Model.seats.Length - 1)]);
        /// <summary>
        /// What the riders sit in: the car itself, or on a motorbike the leaning frame the bike is drawn in (the
        /// physics body stays upright; the bike and its riders lean into turns).
        /// </summary>
        public Transform RideFrame => _lean != null ? _lean : transform;
        /// <summary>A motorbike's lean, degrees (+ = leaning left).</summary>
        public float LeanAngle => _leanAngle;
        /// <summary>The turning steering wheel (its Z axis runs down the column, away from the driver).</summary>
        public Transform SteeringWheel => _steeringWheel;

        byte[] _passengers;
        Transform _steeringWheel, _lean;
        float _leanAngle, _leanYaw;
        bool _leanInit;
        Renderer _body, _lod, _pool;
        readonly Transform[] _wheels = new Transform[4];
        Material[] _slots, _bodyMats, _lodMats;
        int[] _tailBody, _tailLod, _headBody, _headLod;
        bool _braking, _lightsOn = true;
        float _spin, _steer;
        Collider[] _colliders;

        // remote interpolation
        struct Snap { public float t; public Vector3 pos; public Quaternion rot; public Vector3 vel; public float steer; }
        readonly List<Snap> _snaps = new List<Snap>(8);
        const float RemoteDelay = 0.12f;

        // ================================================================== creation

        /// <summary>Builds a car (LODs, wheels, contact shadow, headlight pool, colliders) from a shared model.</summary>
        public static CityVehicle Create(CityCarFactory.Model model, Material paint, Material roof, bool darkRims, Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<CityVehicle>();
            v.Build(model, paint, roof, darkRims);
            return v;
        }

        void Build(CityCarFactory.Model model, Material paint, Material roof, bool darkRims)
        {
            Model = model;
            _slots = CityCarFactory.SlotMaterials(paint, roof, true, darkRims);
            _bodyMats = CityCarFactory.Model.Materials(model.bodySlots, _slots);
            var lodSlots = (Material[])_slots.Clone();
            lodSlots[(int)CityCarFactory.Slot.Glass] = CityRuntimeMaterials.Glass;   // far away: plain tinted glass, no interior
            _lodMats = CityCarFactory.Model.Materials(model.lodSlots, lodSlots);
            _passengers = new byte[Mathf.Max(0, model.SeatCount - 1)];
            for (int i = 0; i < _passengers.Length; i++) _passengers[i] = 255;
            _tailBody = SlotIndices(model.bodySlots, CityCarFactory.Slot.Tail);
            _tailLod = SlotIndices(model.lodSlots, CityCarFactory.Slot.Tail);
            _headBody = SlotIndices(model.bodySlots, CityCarFactory.Slot.Head);
            _headLod = SlotIndices(model.lodSlots, CityCarFactory.Slot.Head);

            if (model.twoWheeler)
            {
                // The bike is drawn in a frame that leans about the tyres' contact line.
                _lean = new GameObject("Lean").transform;
                _lean.SetParent(transform, false);
            }
            var frame = RideFrame;
            _body = Part("Body", model.body, _bodyMats, model.twoWheeler ? ShadowCastingMode.TwoSided : ShadowCastingMode.On, frame);
            for (int i = 0; i < 4; i++)
            {
                if (!model.HasWheel(i)) continue;
                var w = new GameObject(model.twoWheeler ? (i < 2 ? "Front Wheel" : "Rear Wheel") : i switch { 0 => "Wheel FL", 1 => "Wheel FR", 2 => "Wheel RL", _ => "Wheel RR" });
                w.transform.SetParent(frame, false);
                w.transform.localPosition = model.WheelVisualPosition(i);
                w.transform.localRotation = Quaternion.Euler(0f, i % 2 == 0 ? 180f : 0f, 0f);
                w.AddComponent<MeshFilter>().sharedMesh = model.WheelMesh(i, out var ws);
                var mr = w.AddComponent<MeshRenderer>();
                mr.sharedMaterials = CityCarFactory.Model.Materials(ws, _slots);
                mr.shadowCastingMode = model.twoWheeler ? ShadowCastingMode.On : ShadowCastingMode.Off;
                _wheels[i] = w.transform;
            }
            Renderer wheelR = null;
            if (model.steeringWheel != null)
            {
                var sw = new GameObject(model.twoWheeler ? "Handlebars" : "Steering Wheel");
                sw.transform.SetParent(frame, false);
                sw.transform.localPosition = model.wheelCenter;
                sw.transform.localRotation = model.wheelRotation;
                sw.AddComponent<MeshFilter>().sharedMesh = model.steeringWheel;
                wheelR = sw.AddComponent<MeshRenderer>();
                wheelR.sharedMaterials = CityCarFactory.Model.Materials(model.steeringSlots, _slots);
                wheelR.shadowCastingMode = ShadowCastingMode.Off;
                _steeringWheel = sw.transform;
            }
            _lod = Part("LOD", model.lod, _lodMats, ShadowCastingMode.Off, frame);
            var shadow = Part("Contact Shadow", model.shadow, new[] { CityRuntimeMaterials.ContactShadow }, ShadowCastingMode.Off);
            shadow.receiveShadows = false;
            _pool = Part("Headlight Pool", model.lightPool, new[] { CityRuntimeMaterials.HeadlightPool }, ShadowCastingMode.Off);
            _pool.receiveShadows = false;

            var lods = gameObject.AddComponent<LODGroup>();
            var lod0 = new List<Renderer> { _body, shadow, _pool };
            if (wheelR != null) lod0.Add(wheelR);
            foreach (var w in _wheels) if (w != null) lod0.Add(w.GetComponent<Renderer>());
            lods.SetLODs(new[]
            {
                new LOD(0.055f, lod0.ToArray()),
                new LOD(0.006f, new[] { _lod, shadow }),
            });
            lods.RecalculateBounds();

            var lower = gameObject.AddComponent<BoxCollider>();
            lower.center = model.lowerBox.center; lower.size = model.lowerBox.size;
            var cabin = gameObject.AddComponent<BoxCollider>();
            cabin.center = model.cabinBox.center; cabin.size = model.cabinBox.size;
            _colliders = new Collider[] { lower, cabin };

            Body = gameObject.AddComponent<Rigidbody>();
            Body.mass = model.mass;
            Body.isKinematic = true;
            Body.interpolation = RigidbodyInterpolation.None;
            Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            Body.centerOfMass = new Vector3(0f, model.wheelRadius + 0.12f, 0.08f);
            // Pedestrians aren't solid to cars: the pedestrian system sends whoever a car hits flying (and the car
            // keeps going) instead of the car stopping dead against them.
            Body.excludeLayers = 1 << CityLayers.Pedestrian;
            lower.excludeLayers = cabin.excludeLayers = 1 << CityLayers.Pedestrian;
            All.Add(this);
        }

        static int[] SlotIndices(CityCarFactory.Slot[] slots, CityCarFactory.Slot want)
        {
            var l = new List<int>();
            for (int i = 0; i < slots.Length; i++) if (slots[i] == want) l.Add(i);
            return l.ToArray();
        }

        Renderer Part(string n, Mesh mesh, Material[] mats, ShadowCastingMode shadows, Transform parent = null)
        {
            var go = new GameObject(n);
            go.transform.SetParent(parent != null ? parent : transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = shadows;
            return mr;
        }

        void OnDestroy() => All.Remove(this);

        // ================================================================== driver's door

        /// <summary>How far the driver's door opens at <see cref="DoorOpen"/> = 1 (degrees).</summary>
        public const float DoorMaxAngle = 68f;
        Transform _door;
        Renderer _doorR, _openingR;
        float _doorOpen;

        /// <summary>
        /// How far the driver's door is open: 0 shut (the door painted on the body shows) .. 1 wide open. The door
        /// and the opening behind it are only built and shown while it's open.
        /// </summary>
        public float DoorOpen
        {
            get => _doorOpen;
            set
            {
                _doorOpen = Mathf.Clamp(value, 0f, 1.1f);
                bool open = _doorOpen > 0.0005f;
                if (Model == null || Model.door == null) return;
                if (_door == null)
                {
                    if (!open) return;
                    var go = new GameObject("Driver Door");
                    go.transform.SetParent(transform, false);
                    go.transform.localPosition = Model.doorHinge;
                    go.AddComponent<MeshFilter>().sharedMesh = Model.door;
                    _doorR = go.AddComponent<MeshRenderer>();
                    _doorR.sharedMaterials = CityCarFactory.Model.Materials(Model.doorSlots, _slots);
                    _door = go.transform;
                    var hole = new GameObject("Door Opening");
                    hole.transform.SetParent(transform, false);
                    hole.AddComponent<MeshFilter>().sharedMesh = Model.doorOpening;
                    _openingR = hole.AddComponent<MeshRenderer>();
                    _openingR.sharedMaterials = CityCarFactory.Model.Materials(Model.doorOpeningSlots, _slots);
                    _openingR.shadowCastingMode = ShadowCastingMode.Off;
                }
                _door.localRotation = Quaternion.Euler(0f, _doorOpen * DoorMaxAngle, 0f);
                if (_doorR.enabled != open) { _doorR.enabled = open; _openingR.enabled = open; }
            }
        }

        /// <summary>A point given on the shut driver's door (local), where it is with the door <paramref name="open"/> (local).</summary>
        public Vector3 DoorPointAt(Vector3 shutLocal, float open) =>
            Model.doorHinge + Quaternion.Euler(0f, Mathf.Clamp(open, 0f, 1.1f) * DoorMaxAngle, 0f) * (shutLocal - Model.doorHinge);

        /// <summary>The driver's door handle (world) with the door <paramref name="open"/>.</summary>
        public Vector3 DoorHandleAt(float open) => transform.TransformPoint(DoorPointAt(Model.doorHandle, open));

        public IReadOnlyList<Collider> Colliders => _colliders;

        /// <summary>True while this traffic car is far from every player and its colliders are out of the physics scene.</summary>
        public bool DistantTraffic { get; private set; }

        /// <summary>
        /// Traffic far from every player leaves the physics scene: hundreds of kinematic cars moving every frame were
        /// most of the physics step. They come back well before anyone can reach them (see CityTrafficSystem).
        /// </summary>
        internal void SetDistantTraffic(bool far)
        {
            if (far == DistantTraffic || _colliders == null) return;
            DistantTraffic = far;
            foreach (var c in _colliders) if (c != null) c.enabled = !far;
        }
        public Transform Wheel(int i) => _wheels[i];

        // ================================================================== interaction

        /// <summary>Someone else drives and there's a free seat (co-op): you can ride along.</summary>
        public bool CanRide => Driven && !DrivenLocally && CityNet.RideRequest != null && FreePassengerSeat() >= 0 && Speed < 4f;

        public override string Prompt
        {
            get
            {
                if (interactionProxy != null) return interactionProxy.Prompt;
                if (RequestPending) return "...";
                if (Driven)
                {
                    if (CanRide) return "Ride along";
                    return FreePassengerSeat() < 0 && CityNet.RideRequest != null ? "No free seats" : Speed >= 4f && CityNet.RideRequest != null ? "Too fast to get in" : "Someone's driving this";
                }
                if (State == Mode.Traffic) return Speed > 3f ? "Too fast to grab" : "Steal car";
                if (scriptedPose) return "...";
                if (TowPrompt(out var tow)) return tow;
                return Locked ?? (Occupant != null ? "Pull the driver out" : "Drive");   // e.g. a driver shot at the wheel
            }
        }

        /// <summary>A broken-down car (ours to simulate, not someone's locked car): "Call a tow truck" instead of driving.</summary>
        bool TowPrompt(out string prompt)
        {
            prompt = null;
            if (State != Mode.Local || Driven || scriptedPose || Locked != null || !CarDamage.IsBroken(this) || CarDamage.BrokenPrompt == null) return false;
            prompt = CarDamage.BrokenPrompt(this);
            return !string.IsNullOrEmpty(prompt);
        }

        public override void Interact()
        {
            if (interactionProxy != null) { interactionProxy.Interact(); return; }
            if (RequestPending) return;
            if (Driven)
            {
                if (CanRide) CityVehicles.RequestRide(this);
                return;
            }
            if (scriptedPose || Locked != null) return;
            if (State == Mode.Traffic && Speed > 3f) return;
            if (TowPrompt(out _)) { CarDamage.BrokenInteract?.Invoke(this); return; }
            CityVehicles.RequestDrive(this);
        }

        /// <summary>Co-op: who sits in the passenger seats (from the host).</summary>
        internal void SetPassengers(byte[] ids)
        {
            bool any = false;
            for (int i = 0; i < _passengers.Length; i++)
            {
                _passengers[i] = ids != null && i < ids.Length ? ids[i] : (byte)255;
                any |= _passengers[i] != 255;
            }
            HasPassengers = any;
        }

        /// <summary>Co-op: updates the passenger seats without moving the local player in or out (see <see cref="CityVehicles.SetPassengers"/>).</summary>
        public void SetPassengersQuiet(byte[] ids) => SetPassengers(ids);

        /// <summary>A copy of the passenger seats (index 0 = seat 1).</summary>
        public byte[] PassengerIds() => (byte[])_passengers.Clone();

        // ================================================================== looks

        public void SetBraking(bool on)
        {
            if (on == _braking) return;
            _braking = on;
            RefreshLamps();
        }

        public void SetLights(bool on)
        {
            if (on == _lightsOn) return;
            _lightsOn = on;
            if (_pool != null) _pool.enabled = on;
            RefreshLamps();
        }

        public bool LightsOn => _lightsOn;
        public bool Braking => _braking;

        void RefreshLamps()
        {
            var tail = _braking ? CityRuntimeMaterials.TailBrake : _lightsOn ? CityRuntimeMaterials.TailOn : CityRuntimeMaterials.TailOff;
            var head = _lightsOn ? CityRuntimeMaterials.HeadlightOn : CityRuntimeMaterials.HeadlightOff;
            foreach (int i in _tailBody) _bodyMats[i] = tail;
            foreach (int i in _headBody) _bodyMats[i] = head;
            foreach (int i in _tailLod) _lodMats[i] = tail;
            foreach (int i in _headLod) _lodMats[i] = head;
            _body.sharedMaterials = _bodyMats;
            _lod.sharedMaterials = _lodMats;
        }

        /// <summary>
        /// Restyles the car (owned cars at a mechanic): body paint, rims and window glass. Null keeps what it has. The
        /// far LOD keeps its plain tinted glass.
        /// </summary>
        public void Restyle(Material paint, Material rim, Material glass)
        {
            if (_slots == null || Model == null) return;
            if (paint != null)
            {
                _slots[(int)CityCarFactory.Slot.Paint] = paint;
                _slots[(int)CityCarFactory.Slot.Roof] = paint;
            }
            if (rim != null) _slots[(int)CityCarFactory.Slot.Rim] = rim;
            if (glass != null) _slots[(int)CityCarFactory.Slot.Glass] = glass;
            _bodyMats = CityCarFactory.Model.Materials(Model.bodySlots, _slots);
            var lodSlots = (Material[])_slots.Clone();
            lodSlots[(int)CityCarFactory.Slot.Glass] = CityRuntimeMaterials.Glass;
            _lodMats = CityCarFactory.Model.Materials(Model.lodSlots, lodSlots);
            for (int i = 0; i < _wheels.Length; i++)
                if (_wheels[i] != null && _wheels[i].TryGetComponent<MeshRenderer>(out var wr))
                {
                    Model.WheelMesh(i, out var ws);
                    wr.sharedMaterials = CityCarFactory.Model.Materials(ws, _slots);
                }
            if (_steeringWheel != null && _steeringWheel.TryGetComponent<MeshRenderer>(out var sr))
                sr.sharedMaterials = CityCarFactory.Model.Materials(Model.steeringSlots, _slots);
            if (_doorR != null) _doorR.sharedMaterials = CityCarFactory.Model.Materials(Model.doorSlots, _slots);
            if (_openingR != null) _openingR.sharedMaterials = CityCarFactory.Model.Materials(Model.doorOpeningSlots, _slots);
            RefreshLamps();   // puts the lamps' on/off/brake state back and assigns the body and LOD
        }

        /// <summary>Rolls the wheels for a ground speed (m/s) and steers the front ones (degrees).</summary>
        public void AnimateWheels(float forwardSpeed, float steerDeg, float dt)
        {
            if (Model == null) return;
            _spin = Mathf.Repeat(_spin + forwardSpeed / Mathf.Max(0.1f, Model.wheelRadius) * Mathf.Rad2Deg * dt, 360f);
            _steer = steerDeg;
            for (int i = 0; i < 4; i++)
            {
                if (_wheels[i] == null) continue;
                bool left = i % 2 == 0;
                float yaw = (left ? 180f : 0f) + (i < 2 ? steerDeg : 0f);
                _wheels[i].localRotation = Quaternion.Euler(left ? -_spin : _spin, yaw, 0f);
            }
            if (_steeringWheel != null) _steeringWheel.localRotation = Model.wheelRotation * Quaternion.Euler(0f, 0f, -steerDeg * Model.steerRatio);
        }

        /// <summary>Puts a wheel's visual at a suspension height (local Y of its centre).</summary>
        public void SetWheelHeight(int i, float localY)
        {
            if (_wheels[i] == null) return;
            var p = _wheels[i].localPosition;
            p.y = localY;
            _wheels[i].localPosition = p;
        }

        public float Steer => _steer;

        // ================================================================== modes

        /// <summary>Kinematic, driven by the traffic system.</summary>
        internal void EnterTraffic()
        {
            DropPhysics();
            State = Mode.Traffic;
            DoorOpen = 0f;
            OwnerId = 255;
            Driven = false;
            SetPassengers(null);
            _snaps.Clear();
            Body.isKinematic = true;
            Body.interpolation = RigidbodyInterpolation.None;
            Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            SetLights(true);
            SetBraking(false);
            for (int i = 0; i < 4; i++) SetWheelHeight(i, Model.wheelRadius);
            // Back in the traffic: a fresh car (the traffic doesn't drive wrecks around).
            var dmg = CarDamage.Peek(this);
            if (dmg != null) dmg.ResetQuiet();
        }

        /// <summary>Simulated by this game (driven by the local player, or rolling / parked after being left or hit).</summary>
        internal void EnterLocal(Vector3 velocity)
        {
            SetDistantTraffic(false);
            State = Mode.Local;
            _snaps.Clear();
            if (Physics == null)
            {
                Physics = gameObject.AddComponent<CityCarPhysics>();
                Physics.vehicle = this;
                Physics.ApplyModel(Model);
            }
            Physics.enabled = true;
            Physics.vehicle = this;
            Body.isKinematic = false;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.linearVelocity = velocity;
            Body.WakeUp();
            IdleTime = 0f;
        }

        /// <summary>Mirrors another game's simulation (co-op).</summary>
        internal void EnterRemote()
        {
            SetDistantTraffic(false);
            DropPhysics();
            State = Mode.Remote;
            Body.isKinematic = true;
            Body.interpolation = RigidbodyInterpolation.None;
            Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            _snaps.Clear();
        }

        void DropPhysics()
        {
            if (Physics != null) { Physics.ResetInputs(); Physics.enabled = false; }
        }

        // ================================================================== network state

        /// <summary>Co-op: the owner's latest state for this car.</summary>
        public void PushRemoteState(Vector3 pos, Quaternion rot, Vector3 vel, float steer, bool braking, bool lights, bool snap)
        {
            if (State != Mode.Remote) return;
            float now = Time.unscaledTime;
            if (snap || _snaps.Count == 0 || (pos - _snaps[_snaps.Count - 1].pos).sqrMagnitude > 900f) _snaps.Clear();
            _snaps.Add(new Snap { t = now, pos = pos, rot = rot, vel = vel, steer = steer });
            while (_snaps.Count > 10) _snaps.RemoveAt(0);
            if (_snaps.Count == 1 || snap) { transform.SetPositionAndRotation(pos, rot); Velocity = vel; }
            SetBraking(braking);
            SetLights(lights);
        }

        float _pendingFor;

        void Update()
        {
            // A co-op request the host never answered (connection hiccup) shouldn't lock the car.
            _pendingFor = RequestPending ? _pendingFor + Time.unscaledDeltaTime : 0f;
            if (_pendingFor > 6f) { RequestPending = false; _pendingFor = 0f; }
            if (State == Mode.Remote) InterpolateRemote();
            if (State != Mode.Traffic)
            {
                IdleTime = Driven || Speed > 0.4f ? 0f : IdleTime + Time.deltaTime;
            }
            if (State == Mode.Local && !Driven && !scriptedPose)
            {
                // A parked car far from us sleeps (kinematic): far-away traffic, which doesn't look out for
                // obstacles, then can't shove it around. It wakes up when we come back.
                var me = CityPlayerController.Active;
                float d2 = me != null ? (me.transform.position - transform.position).sqrMagnitude : 0f;
                if (!Body.isKinematic && IdleTime > 3f && d2 > 150f * 150f) { Body.isKinematic = true; Velocity = Vector3.zero; }
                else if (Body.isKinematic && d2 < 120f * 120f) { Body.isKinematic = false; Body.WakeUp(); }
            }
        }

        /// <summary>
        /// A motorbike leans into turns (the angle that balances the turn: atan of the sideways acceleration over g),
        /// stands upright with someone on it, and rests on its side stand when parked. Works the same for bikes we
        /// drive, mirrors and parked ones, from how the body actually moves.
        /// </summary>
        void LateUpdate()
        {
            if (_lean == null) return;
            float dt = Time.deltaTime;
            float yaw = transform.eulerAngles.y;
            if (!_leanInit || dt <= 0f) { _leanYaw = yaw; _leanInit = true; return; }
            float yawRate = Mathf.DeltaAngle(_leanYaw, yaw) * Mathf.Deg2Rad / dt;
            _leanYaw = yaw;
            float fwd = Vector3.Dot(Velocity, transform.forward);
            float target;
            if (!Driven && !HasPassengers && Mathf.Abs(fwd) < 0.4f && State != Mode.Traffic) target = 9f;   // on the side stand (leaning left)
            else
            {
                float lat = fwd * yawRate;   // towards the inside of the turn (+ = turning right)
                target = Mathf.Clamp(-Mathf.Atan2(lat, 9.81f) * Mathf.Rad2Deg, -44f, 44f) * Mathf.InverseLerp(0.5f, 3f, Mathf.Abs(fwd));
            }
            _leanAngle = Mathf.Lerp(_leanAngle, target, 1f - Mathf.Exp(-dt * (Mathf.Abs(target) > Mathf.Abs(_leanAngle) ? 5f : 7f)));
            _lean.localRotation = Quaternion.Euler(0f, 0f, _leanAngle);
        }

        void InterpolateRemote()
        {
            if (_snaps.Count == 0) return;
            float t = Time.unscaledTime - RemoteDelay;
            Snap a = _snaps[0], b = a;
            for (int i = 0; i < _snaps.Count - 1; i++)
            {
                if (_snaps[i + 1].t >= t) { a = _snaps[i]; b = _snaps[i + 1]; break; }
                a = b = _snaps[i + 1];
            }
            float k = b.t > a.t ? Mathf.Clamp01((t - a.t) / (b.t - a.t)) : 1f;
            var pos = Vector3.Lerp(a.pos, b.pos, k);
            var rot = Quaternion.Slerp(a.rot, b.rot, k);
            // A little extrapolation if packets are late (keeps a fast car from stuttering).
            float late = t - b.t;
            if (late > 0f && late < 0.4f) pos += b.vel * late;
            Body.MovePosition(pos);
            Body.MoveRotation(rot);
            transform.SetPositionAndRotation(pos, rot);
            Velocity = Vector3.Lerp(a.vel, b.vel, k);
            float fwd = Vector3.Dot(Velocity, rot * Vector3.forward);
            AnimateWheels(fwd, Mathf.Lerp(a.steer, b.steer, k), Time.deltaTime);
            while (_snaps.Count > 2 && _snaps[1].t < t) _snaps.RemoveAt(0);
        }
    }

    /// <summary>
    /// Getting in and out of cars, and moving cars between the traffic, this game's physics and co-op mirrors.
    /// </summary>
    public static class CityVehicles
    {
        /// <summary>A car left the traffic, changed owner or went back (co-op status, minimap...).</summary>
        public static event System.Action<CityVehicle> Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Changed = null;

        public static CityVehicle Find(int netIndex)
        {
            var sys = CityTrafficSystem.Instance;
            if (sys != null && netIndex >= 0 && netIndex < sys.cars.Count) return sys.cars[netIndex].vehicle;
            foreach (var v in CityVehicle.All) if (v != null && v.NetIndex == netIndex) return v;
            return null;
        }

        /// <summary>The local player wants to drive <paramref name="v"/> (E). Co-op asks the host first.</summary>
        public static void RequestDrive(CityVehicle v)
        {
            var driver = CityPlayerDriver.Local;
            if (v == null || driver == null || driver.InVehicle) return;
            if (CityNet.DriveRequest != null && CityNet.DriveRequest(v)) { v.RequestPending = true; return; }
            TakeLocal(v, true);
        }

        /// <summary>The local player, in a passenger seat, slides over to the free driver's seat (co-op asks the host).</summary>
        public static void RequestWheel(CityVehicle v)
        {
            var driver = CityPlayerDriver.Local;
            if (v == null || driver == null || driver.Vehicle != v || !driver.IsPassenger || v.Driven) return;
            if (CityNet.DriveRequest != null && CityNet.DriveRequest(v)) { v.RequestPending = true; return; }
            TakeLocal(v, true);
        }

        /// <summary>The local player wants a passenger seat in a car someone else drives (co-op: the host picks the seat).</summary>
        public static void RequestRide(CityVehicle v)
        {
            var driver = CityPlayerDriver.Local;
            if (v == null || driver == null || driver.InVehicle || CityNet.RideRequest == null) return;
            if (CityNet.RideRequest(v)) v.RequestPending = true;
        }

        /// <summary>
        /// Co-op: who sits in the passenger seats now. Puts the local player in (or takes them out of) their seat.
        /// </summary>
        public static void SetPassengers(CityVehicle v, byte[] ids)
        {
            if (v == null) return;
            v.SetPassengers(ids);
            var driver = CityPlayerDriver.Local;
            if (driver == null) { Changed?.Invoke(v); return; }
            int mySeat = -1;
            for (int i = 0; ids != null && i < ids.Length; i++) if (ids[i] == CityNet.LocalId) { mySeat = i + 1; break; }
            if (mySeat > 0)
            {
                v.RequestPending = false;
                if (!driver.InVehicle) driver.EnterAsPassenger(v, mySeat);
                else if (driver.Vehicle == v && driver.Seat != mySeat && driver.IsPassenger) driver.MoveToSeat(mySeat);
            }
            else if (driver.Vehicle == v && driver.IsPassenger) driver.Exit(false);
            Changed?.Invoke(v);
        }

        /// <summary>Which car and seat player <paramref name="id"/> is in (false if they're on foot).</summary>
        public static bool SeatOf(byte id, out CityVehicle vehicle, out int seat)
        {
            foreach (var v in CityVehicle.All)
            {
                if (v == null || (!v.Driven && !v.HasPassengers)) continue;
                int s = v.SeatOf(id);
                if (s >= 0) { vehicle = v; seat = s; return true; }
            }
            vehicle = null;
            seat = -1;
            return false;
        }

        /// <summary>This game simulates the car from now on (optionally with the local player at the wheel).</summary>
        public static void TakeLocal(CityVehicle v, bool drive)
        {
            if (v == null) return;
            v.RequestPending = false;
            var vel = v.Velocity;
            if (v.State == CityVehicle.Mode.Traffic) CityTrafficSystem.Instance?.Detach(v);
            v.EnterLocal(drive ? Vector3.zero : vel);
            v.Driven = drive;
            var driver = CityPlayerDriver.Local;
            if (drive && driver != null)
            {
                if (driver.Vehicle == v && driver.IsPassenger) driver.TakeWheel();
                else driver.Enter(v);
            }
            Changed?.Invoke(v);
        }

        /// <summary>Another game simulates the car (co-op).</summary>
        public static void SetRemote(CityVehicle v, byte owner, bool driven)
        {
            if (v == null) return;
            v.RequestPending = false;
            if (v.DrivenLocally) CityPlayerDriver.Local.Exit(false);
            if (v.State == CityVehicle.Mode.Traffic) CityTrafficSystem.Instance?.Detach(v);
            if (v.State != CityVehicle.Mode.Remote) v.EnterRemote();
            v.OwnerId = owner;
            v.Driven = driven;
            Changed?.Invoke(v);
        }

        /// <summary>
        /// Co-op: the host says who has this car now. <paramref name="localId"/> is this game's player id.
        /// Pose is where the owner has it (used when we take it over or it leaves the traffic).
        /// </summary>
        public static void SetOwner(CityVehicle v, byte owner, bool driven, byte localId, Vector3 pos, Quaternion rot, Vector3 vel)
        {
            if (v == null) return;
            bool wasTraffic = v.State == CityVehicle.Mode.Traffic;
            if (owner == localId)
            {
                bool wantDrive = driven && !v.DrivenLocally;
                if (v.State != CityVehicle.Mode.Local)
                {
                    if (wasTraffic) CityTrafficSystem.Instance?.Detach(v);
                    v.transform.SetPositionAndRotation(pos, rot);
                    v.Body.position = pos; v.Body.rotation = rot;
                    v.EnterLocal(wantDrive ? Vector3.zero : vel);
                }
                v.OwnerId = owner;
                v.RequestPending = false;
                v.Driven = driven;
                var driver = CityPlayerDriver.Local;
                if (wantDrive)
                {
                    if (driver != null && driver.Vehicle == v && driver.IsPassenger) driver.TakeWheel();   // slid over from a passenger seat
                    else if (driver != null && !driver.InVehicle) driver.Enter(v);
                    else { v.Driven = false; CityNet.DriveExited?.Invoke(v); }   // can't take it after all: hand it back
                }
                else if (!driven && v.DrivenLocally) driver.Exit(false);
                Changed?.Invoke(v);
            }
            else
            {
                bool sameOwner = v.State == CityVehicle.Mode.Remote && v.OwnerId == owner;
                SetRemote(v, owner, driven);
                // A new owner (or a car just leaving the traffic): start from the pose the host sent.
                if (!sameOwner) v.PushRemoteState(pos, rot, vel, 0f, false, true, true);
            }
        }

        /// <summary>A car in the traffic got rammed: it leaves the traffic and rolls on under this game's physics.</summary>
        public static void KnockLoose(CityVehicle v, Vector3 push)
        {
            if (v == null || v.State != CityVehicle.Mode.Traffic) return;
            var vel = v.Velocity;
            CityTrafficSystem.Instance?.Detach(v);
            v.EnterLocal(vel + push);
            v.Driven = false;
            v.SetBraking(false);
            CityNet.KnockedLoose?.Invoke(v);
            Changed?.Invoke(v);
        }

        /// <summary>Puts a car back into the traffic at a lane position (when it's out of everyone's sight).</summary>
        public static void ReturnToTraffic(CityVehicle v, int lane, float s)
        {
            if (v == null) return;
            if (CityPlayerDriver.Local != null && CityPlayerDriver.Local.Vehicle == v) CityPlayerDriver.Local.Exit(false);
            CityTrafficSystem.Instance?.Attach(v, lane, s);
            Changed?.Invoke(v);
        }

        /// <summary>Every car back into the traffic (joining someone else's world: theirs counts).</summary>
        public static void ResetAll()
        {
            var sys = CityTrafficSystem.Instance;
            if (CityPlayerDriver.Local != null && CityPlayerDriver.Local.InVehicle) CityPlayerDriver.Local.Exit(false);
            if (sys == null) return;
            foreach (var car in sys.cars)
                if (car.vehicle != null && car.vehicle.State != CityVehicle.Mode.Traffic)
                    sys.Attach(car.vehicle, car.homeLane, car.homeS);
        }

        /// <summary>Leaving a co-op world: every mirrored car becomes ours (parked where it is).</summary>
        public static void AdoptRemotes()
        {
            foreach (var v in CityVehicle.All)
            {
                if (v == null) continue;
                // Our own scripted cars (a taxi, a police cruiser, an ambulance) aren't anybody else's: they're moved
                // by their scripts through PushRemoteState, and adopting them would freeze them mid-road.
                if (v.scriptedPose && v.NetIndex < 0) continue;
                v.SetPassengers(null);
                if (v.State != CityVehicle.Mode.Remote) continue;
                v.EnterLocal(Vector3.zero);
                v.OwnerId = 255;
                v.Driven = false;
            }
        }

        internal static void RaiseChanged(CityVehicle v) => Changed?.Invoke(v);
    }
}
