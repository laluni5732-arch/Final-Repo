using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;

namespace Bounties
{
    /// <summary>Where a bounty's body is.</summary>
    public enum BodyMode : byte
    {
        /// <summary>Lying somewhere (a limp ragdoll that settles; cars can shove it).</summary>
        Ground = 0,
        /// <summary>Over a hunter's shoulder (<see cref="BountyBody.Carrier"/>).</summary>
        Carried = 1,
        /// <summary>Shut in a car's trunk (<see cref="BountyBody.Vehicle"/>).</summary>
        Trunk = 2,
        /// <summary>Strapped across a hunter's back while they ride a motorbike.</summary>
        Bike = 3,
        /// <summary>Turned in (booked at a police desk): about to go.</summary>
        Gone = 4,
    }

    /// <summary>
    /// A dead bounty's body: what you turn in at a police station now (no more proof tags). Killing a contract's target
    /// leaves the body where it fell; walk up and pick it up (<see cref="BodyCarrier"/> plays the lift), then carry it on
    /// foot, put it in a car's trunk, or ride a motorbike with it across your back, and hand it over at a police desk.
    ///
    /// The body is its own copy of the bounty's model, posed here: limp (a ragdoll) on the ground, folded over the
    /// carrier's shoulder, draped across a rider's back, or out of sight in a trunk. It never despawns while the contract
    /// is open, and its whereabouts are kept on the account (<see cref="Save"/>) so a reload puts it back.
    ///
    /// Co-op: on a crew contract every game has a copy of the same body; one hunter carries it at a time (the host says
    /// who) and the others see it on that hunter's shoulder, in the car, on the bike (see Coop.CoopBodies).
    /// </summary>
    [DefaultExecutionOrder(500)]   // after the player, cars and bikes have moved: the body follows them the same frame
    public sealed class BountyBody : CityInteractable
    {
        // ================================================================== registry and hooks

        static readonly Dictionary<string, BountyBody> Bodies = new Dictionary<string, BountyBody>();

        /// <summary>Every body in the world (bounty id → body).</summary>
        public static IReadOnlyDictionary<string, BountyBody> All => Bodies;

        /// <summary>A body appeared, moved between ground / shoulder / trunk / bike, or went (HUD, guide, apps).</summary>
        public static event Action<BountyBody> StateChanged;
        /// <summary>Co-op: this game's player changed a body (picked it up, put it down, stowed it...): tell the crew.</summary>
        public static event Action<BountyBody> LocalChanged;
        /// <summary>
        /// Co-op: asks the host whether we may take this body (off the ground or out of a trunk). Returns true if the
        /// request went out: <see cref="BodyCarrier"/> waits for the answer (<see cref="ApplyNetwork"/>). Null offline.
        /// </summary>
        public static Func<BountyBody, bool> GrabRequest;
        /// <summary>Co-op: another player's avatar (by player id), for a body they carry.</summary>
        public static Func<byte, Transform> RemoteAnchor;
        /// <summary>Co-op: a player's display name (by id), for "X has it" messages.</summary>
        public static Func<byte, string> PlayerName;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Bodies.Clear();
            StateChanged = null;
            LocalChanged = null;
            GrabRequest = null;
            RemoteAnchor = null;
            PlayerName = null;
        }

        public static BountyBody Find(string bountyId) =>
            bountyId != null && Bodies.TryGetValue(bountyId, out var b) && b != null ? b : null;

        public static BountyBody Find(BountyDefinition def) => def != null ? Find(def.Id) : null;

        /// <summary>The body this game's player has over their shoulder or on their bike (null if none).</summary>
        public static BountyBody CarriedByLocal
        {
            get
            {
                foreach (var b in Bodies.Values)
                    if (b != null && b.HeldByLocal) return b;
                return null;
            }
        }

        // ================================================================== state

        public BountyDefinition Definition { get; private set; }
        public string Id => Definition != null ? Definition.Id : "";
        public BodyMode Mode { get; private set; } = BodyMode.Ground;
        /// <summary>Player id carrying it (on foot or on a bike), 255 = nobody.</summary>
        public byte Carrier { get; private set; } = 255;
        /// <summary>The car it's in (trunk) or the bike it's on. Null on foot / on the ground.</summary>
        public CityVehicle Vehicle { get; private set; }
        /// <summary>Co-op net index of <see cref="Vehicle"/> (-1 = none / not shared).</summary>
        public int VehicleNet { get; private set; } = -1;
        /// <summary>Bike seat of the rider carrying it.</summary>
        public int Seat { get; private set; }
        /// <summary>This game's player has it (over the shoulder or across their back on a bike).</summary>
        public bool HeldByLocal => _local && (Mode == BodyMode.Carried || Mode == BodyMode.Bike);
        /// <summary>This game's player is carrying it on foot.</summary>
        public bool CarriedOnFootByLocal => _local && Mode == BodyMode.Carried;
        /// <summary>An animation (lift, stow, take out) is playing.</summary>
        public bool Animating => _blendT >= 0f;
        /// <summary>The model is a skeleton we can pose and drop limp (false: a stiff placeholder).</summary>
        public bool Humanoid => _rig != null && _rig.IsHumanoid;
        /// <summary>The player asked to pick it up; waiting for the host (co-op).</summary>
        public bool GrabPending { get; internal set; }

        /// <summary>Where the body is now (the hips; on a shoulder or in a car, wherever that is).</summary>
        public Vector3 Position
        {
            get
            {
                if (Mode == BodyMode.Trunk && Vehicle != null) return Vehicle.transform.position;
                var h = Hips;
                if (h != null) return h.position;
                return _model != null ? _model.position : transform.position;
            }
        }

        /// <summary>Last place it was seen lying (the hips' ground point).</summary>
        public Vector3 GroundPoint => _groundPoint;

        bool _local;
        Transform _model, _grab;
        BoxCollider _grabBox;
        BountyRig _rig;
        Transform[] _all;
        Vector3[] _restPos, _restScale;
        Quaternion[] _restRot;
        int[] _main;   // indices (in _all) of the bones a pose sets
        List<Rigidbody> _bodies;
        Renderer[] _renderers;
        bool _visible = true;
        float _carryScale = 1f;
        Vector3 _groundPoint, _lastGood, _vehicleLast;
        float _settleT, _nextSave;
        bool _settled;

        // Adopting the dead target's own corpse (its pose) a moment after it fell.
        BountyTarget _source;
        float _sourceSince;

        // Blending from one pose into another (lifts, stowing, taking out).
        float _blendT = -1f, _blendDur = 1f;
        Vector3[] _fromPos, _toPos;
        Quaternion[] _fromRot, _toRot;
        Vector3 _fromRootPos, _fromRootScale;
        Quaternion _fromRootRot;
        Action _blendDone;
        float _arc;
        bool _hideAtEnd;

        Transform Hips => _rig != null && _rig.Hips != null ? _rig.Hips : null;

        // ================================================================== creation

        /// <summary>
        /// The body of <paramref name="corpse"/> (a contract target that just died): lies where it fell. It takes over the
        /// target's own corpse a moment later (same pose), so the death animation plays out first.
        /// </summary>
        public static BountyBody FromCorpse(BountyTarget corpse)
        {
            if (corpse == null || corpse.Definition == null) return null;
            var existing = Find(corpse.Definition);
            if (existing != null) return existing;
            var b = Create(corpse.Definition, corpse.transform.position);
            if (b == null) return null;
            b._source = corpse;
            b._sourceSince = Time.time;
            b.SetVisible(false);   // the corpse shows until we take it over
            b._groundPoint = b._lastGood = corpse.transform.position;
            b.PlaceGrab(corpse.ChestPosition);
            return b;
        }

        /// <summary>A body lying at <paramref name="point"/> (a reload, a crewmate's kill we only heard about).</summary>
        public static BountyBody Lying(BountyDefinition def, Vector3 point, float headYaw = 0f)
        {
            if (def == null) return null;
            var existing = Find(def);
            if (existing != null) return existing;
            var b = Create(def, point);
            if (b == null) return null;
            b.LayDown(point, Quaternion.Euler(0f, headYaw, 0f) * Vector3.forward);
            return b;
        }

        static BountyBody Create(BountyDefinition def, Vector3 at)
        {
            var go = new GameObject("Bounty Body - " + def.subjectName);
            go.transform.position = at;
            var b = go.AddComponent<BountyBody>();
            b.Definition = def;
            try { b.BuildModel(); }
            catch (Exception e) { Debug.LogException(e); }
            if (b._model == null) { Destroy(go); return null; }
            Bodies[def.Id] = b;
            b.Raise(false);
            return b;
        }

        void BuildModel()
        {
            _model = BountyTarget.SpawnModel(Definition, transform);
            foreach (var an in _model.GetComponentsInChildren<Animator>(true)) an.enabled = false;
            _rig = _model.gameObject.AddComponent<BountyRig>();
            _rig.Init(transform, null);   // finds the bones (no animation: the body is posed here)
            _rig.enabled = false;
            _renderers = _model.GetComponentsInChildren<Renderer>(true);
            foreach (var r in _renderers)
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;

            _all = _model.GetComponentsInChildren<Transform>(true);
            int n = _all.Length;
            _restPos = new Vector3[n];
            _restRot = new Quaternion[n];
            _restScale = new Vector3[n];
            _fromPos = new Vector3[n];
            _toPos = new Vector3[n];
            _fromRot = new Quaternion[n];
            _toRot = new Quaternion[n];
            for (int i = 0; i < n; i++)
            {
                _restPos[i] = _all[i].localPosition;
                _restRot[i] = _all[i].localRotation;
                _restScale[i] = _all[i].localScale;
            }
            var main = new List<int>();
            foreach (var bone in new[] { _rig.Hips, _rig.Spine, _rig.Chest, _rig.Neck, _rig.Head, _rig.LUpperArm, _rig.LForeArm, _rig.LHand,
                                         _rig.RUpperArm, _rig.RForeArm, _rig.RHand, _rig.LThigh, _rig.LShin, _rig.LFoot, _rig.RThigh, _rig.RShin, _rig.RFoot })
            {
                if (bone == null) continue;
                int i = Array.IndexOf(_all, bone);
                if (i > 0 && !main.Contains(i)) main.Add(i);
            }
            main.Sort();   // parents before children (the order GetComponentsInChildren lists them)
            _main = main.ToArray();

            // Giants are carried smaller (a three-and-a-half-metre war-frame over one shoulder would bury its legs in the
            // street). Everyone else keeps their size.
            _carryScale = Mathf.Min(1f, 2.6f / Mathf.Max(0.5f, Definition.height));

            // What you aim at to pick it up: a box round the hips (the limbs' own colliders count too, once it's limp).
            _grab = new GameObject("Grab").transform;
            _grab.SetParent(transform, false);
            _grabBox = _grab.gameObject.AddComponent<BoxCollider>();
            _grabBox.isTrigger = true;
            float k = Mathf.Clamp(Definition.height / 1.9f, 0.7f, 1.6f);
            _grabBox.size = new Vector3(1.1f, 0.55f, 1.1f) * k;
        }

        void OnDestroy()
        {
            if (Definition != null && Bodies.TryGetValue(Definition.Id, out var b) && b == this) Bodies.Remove(Definition.Id);
            if (_source != null && _source.Model != null) _source.Model.gameObject.SetActive(true);
        }

        // ================================================================== interaction

        public override string Prompt
        {
            get
            {
                if (Mode != BodyMode.Ground || Animating || Definition == null) return null;
                if (GrabPending) return "...";
                var carrier = BodyCarrier.Local;
                if (carrier == null) return null;
                if (carrier.Holding != null) return null;   // one at a time
                return "Pick up " + Definition.subjectName + "'s body";
            }
        }

        public override void Interact()
        {
            if (Mode != BodyMode.Ground || Animating || GrabPending) return;
            var carrier = BodyCarrier.Local;
            if (carrier == null) return;
            carrier.TryPickUp(this);
        }

        // ================================================================== per frame

        void LateUpdate()
        {
            if (Definition == null || _model == null) { Destroy(gameObject); return; }
            if (_source != null) TryAdopt();

            switch (Mode)
            {
                case BodyMode.Ground: TickGround(); break;
                case BodyMode.Carried: TickCarried(); break;
                case BodyMode.Bike: TickBike(); break;
                case BodyMode.Trunk: TickTrunk(); break;
                case BodyMode.Gone: Destroy(gameObject); return;
            }
            if (_grabBox != null)
            {
                bool want = Mode == BodyMode.Ground && !Animating;
                if (_grabBox.enabled != want) _grabBox.enabled = want;
            }
        }

        void TickGround()
        {
            if (_source != null) return;   // still the target's own corpse
            if (Animating) { StepBlend(null); return; }
            var hips = Hips;
            var p = hips != null ? hips.position : _model.position;
            if (!HumanRagdollFinite(p) || p.y < _lastGood.y - 40f)
            {
                // Fell out of the world (or physics blew up): back where it last lay.
                LayDown(_lastGood + Vector3.up * 0.4f, _model.forward);
                return;
            }
            PlaceGrab(p);
            if (!_settled)
            {
                _settleT += Time.deltaTime;
                bool still = _bodies == null || Districts.HumanRagdoll.Still(_bodies, 0.4f);
                if ((still && _settleT > 0.8f) || _settleT > 6f)
                {
                    _settled = true;
                    _groundPoint = _lastGood = Districts.HumanRagdoll.GroundUnder(p);
                    Save();
                }
            }
            else if (_bodies != null && _bodies.Count > 0 && _bodies[0] != null && _bodies[0].linearVelocity.sqrMagnitude > 2f)
            {
                _settled = false;   // shoved (a car): settle again, then remember the new spot
                _settleT = 0f;
            }
        }

        void TickCarried()
        {
            Vector3 origin;
            Quaternion frame;
            if (_local)
            {
                var c = BodyCarrier.Local;
                if (c == null) { DropHere(transform.position, Vector3.zero); return; }
                c.CarryFrame(out origin, out frame);
            }
            else
            {
                var avatar = RemoteAnchor != null ? RemoteAnchor(Carrier) : null;
                if (avatar == null) { SetVisible(false); return; }   // they're out of view (a mission arena, loading)
                var yaw = Quaternion.Euler(0f, avatar.eulerAngles.y, 0f);
                origin = avatar.position + yaw * new Vector3(0.2f, 1.46f, 0.08f);
                frame = yaw * Quaternion.Euler(0f, 15f, 0f);
            }
            SetVisible(true);
            float sway = 0f;
            if (_local && BodyCarrier.Local != null) sway = BodyCarrier.Local.WalkSway;
            if (Animating) StepBlend(() => PoseCarry(origin, frame, sway));
            else PoseCarry(origin, frame, sway);
            _lastGood = origin;
            SaveOnTheWay();
        }

        Vector3 _lastSaved;

        /// <summary>While it's carried or ridden somewhere, the save keeps up (every few seconds, every few metres).</summary>
        void SaveOnTheWay()
        {
            if (!_local || Time.time < _nextSave) return;
            _nextSave = Time.time + 5f;
            if ((_lastSaved - _lastGood).sqrMagnitude < 25f) return;
            _lastSaved = _lastGood;
            Save();
        }

        void TickBike()
        {
            var v = Vehicle;
            if (v == null || v.Model == null)
            {
                // The bike's gone (parked away, despawned): the rider has it again, or it drops where it was.
                if (_local && BodyCarrier.Local != null) { SetCarried(Carrier, true, false); return; }
                DropHere(_vehicleLast, Vector3.zero);
                return;
            }
            _vehicleLast = v.transform.position;
            var frameT = v.RideFrame;
            int seat = Mathf.Clamp(Seat, 0, Mathf.Max(0, v.SeatCount - 1));
            var hip = v.SeatPosition(seat);
            var origin = hip + frameT.up * 0.62f - frameT.forward * 0.16f;
            var frame = frameT.rotation * Quaternion.Euler(0f, 90f, 0f);   // across the rider's shoulders
            SetVisible(true);
            if (Animating) StepBlend(() => PoseCarry(origin, frame, 0f));
            else PoseCarry(origin, frame, 0f);
            _lastGood = origin;
            SaveOnTheWay();
        }

        void TickTrunk()
        {
            var v = Vehicle;
            if (v == null || v.Model == null || !v.gameObject.activeInHierarchy)
            {
                // The car went (into a garage, back to the traffic system, destroyed): the body drops out where it was.
                DropHere(_vehicleLast + Vector3.up * 0.3f, Vector3.zero);
                if (_local || CoopOffline) HUDMessages.Show($"{Definition.subjectName}'s body fell out of the trunk.", HUDTheme.Warn);
                return;
            }
            var at = TrunkPoint(v);
            if ((at - _vehicleLast).sqrMagnitude > 30f * 30f && !Animating)
            {
                // The car jumped across the city (the traffic reused it somewhere else): the body stays here.
                DropHere(_vehicleLast + Vector3.up * 0.3f, Vector3.zero);
                return;
            }
            _vehicleLast = at;
            if (Animating) StepBlend(() => PoseTrunk(v));
            else
            {
                if (_visible) SetVisible(false);
                _model.position = _vehicleLast;   // out of sight, but where the car is (shadows, audio, distance checks)
            }
            if (Time.time >= _nextSave && v.Speed < 0.5f)
            {
                // Parked: remember where (a reload puts the body behind the car).
                _nextSave = Time.time + 5f;
                if ((_groundPoint - _vehicleLast).sqrMagnitude > 4f) { _groundPoint = _vehicleLast; Save(); }
            }
        }

        static bool CoopOffline => GrabRequest == null;

        // ================================================================== adopting the corpse

        void TryAdopt()
        {
            var src = _source;
            if (src == null || src.Model == null) { _source = null; LayDown(_groundPoint + Vector3.up * 0.3f, transform.forward); return; }
            if (src.IsAlive)
            {
                // Co-op: the crew heard it went down before our copy of it did. Wait for our copy to fall.
                if (Time.time - _sourceSince > 10f) { _source = null; LayDown(_groundPoint + Vector3.up * 0.3f, transform.forward); }
                return;
            }
            if (!_sourceDead) { _sourceDead = true; _sourceSince = Time.time; }
            PlaceGrab(src.ChestPosition);
            _groundPoint = Districts.HumanRagdoll.GroundUnder(src.ChestPosition);
            float age = Time.time - _sourceSince;
            bool still = age > 2.6f;
            var rbs = src.Model.GetComponentsInChildren<Rigidbody>();
            if (rbs.Length > 0)
            {
                still = age > 1.2f;
                foreach (var rb in rbs) if (rb != null && rb.linearVelocity.sqrMagnitude > 0.16f) still = false;
                if (age > 6f) still = true;
            }
            if (!still) return;
            Adopt(true);
        }

        bool _sourceDead;

        /// <summary>
        /// Takes over the target's corpse: the same pose (bone for bone), then the original goes out of sight (the dead
        /// target itself stays, invisible, until the contract is settled). <paramref name="limp"/>: and goes limp.
        /// </summary>
        void Adopt(bool limp)
        {
            var src = _source;
            _source = null;
            _fullRestDone = false;
            var from = src != null ? src.Model : null;
            if (from == null) LayDown(_groundPoint + Vector3.up * 0.3f, transform.forward, false);
            else
            {
                _model.SetPositionAndRotation(from.position, from.rotation);
                _model.localScale = _restScale[0];
                CopyChildren(from, _model);
                from.gameObject.SetActive(false);
            }
            SetVisible(true);
            if (limp) GoLimp(Vector3.zero);
            Save();
        }

        /// <summary>Copies a pose bone for bone (matched by name, the models are the same prefab).</summary>
        static void CopyChildren(Transform s, Transform d)
        {
            int n = d.childCount;
            for (int i = 0; i < n; i++)
            {
                var dc = d.GetChild(i);
                var sc = i < s.childCount && s.GetChild(i).name == dc.name ? s.GetChild(i) : s.Find(dc.name);
                if (sc == null) continue;
                dc.localPosition = sc.localPosition;
                dc.localRotation = sc.localRotation;
                CopyChildren(sc, dc);
            }
        }

        /// <summary>A body is still waiting to take over <paramref name="corpse"/> (it has to stay till then).</summary>
        public static bool Adopting(BountyTarget corpse)
        {
            if (corpse == null) return false;
            foreach (var b in Bodies.Values) if (b != null && b._source == corpse) return true;
            return false;
        }

        /// <summary>The target's corpse hasn't been taken over yet: do it now (it's being picked up / moved).</summary>
        void AdoptNow()
        {
            if (_source != null) Adopt(false);
        }

        // ================================================================== changing state (local player)

        /// <summary>
        /// This game's player takes it: off the ground (lift), out of a trunk, or (instant) back onto their shoulder
        /// after riding. <paramref name="animate"/> plays the lift.
        /// </summary>
        public void SetCarried(byte carrier, bool local, bool animate, float duration = 1.05f)
        {
            var wasMode = Mode;
            var wasVehicle = Vehicle;
            AdoptNow();
            StopLimp();
            _fullRestDone = false;
            Mode = BodyMode.Carried;
            Carrier = carrier;
            _local = local;
            Vehicle = null;
            VehicleNet = -1;
            GrabPending = false;
            if (animate)
            {
                if (wasMode == BodyMode.Trunk && wasVehicle != null) PoseTrunk(wasVehicle, true);   // start from the opening
                BeginBlend(duration, 0.35f);
            }
            else _blendT = -1f;
            SetVisible(true);
            Raise(local);
            if (local) Save();
        }

        /// <summary>The carrier got on a motorbike: it rides across their back.</summary>
        public void SetOnBike(CityVehicle bike, int seat, bool local)
        {
            if (bike == null) return;
            AdoptNow();
            StopLimp();
            _fullRestDone = false;
            Mode = BodyMode.Bike;
            Vehicle = bike;
            VehicleNet = bike.NetIndex;
            Seat = seat;
            _local = local;
            _vehicleLast = bike.transform.position;
            BeginBlend(0.35f, 0f);
            Raise(local);
            if (local) Save();
        }

        /// <summary>Into <paramref name="car"/>'s trunk (<paramref name="animate"/>: lowered in from the shoulder).</summary>
        public void SetInTrunk(CityVehicle car, bool local, bool animate)
        {
            if (car == null) return;
            AdoptNow();
            StopLimp();
            _fullRestDone = false;
            Mode = BodyMode.Trunk;
            Vehicle = car;
            VehicleNet = car.NetIndex;
            Carrier = 255;
            _local = local;
            _vehicleLast = TrunkPoint(car);
            _groundPoint = _vehicleLast;
            if (animate) BeginBlend(0.75f, 0.12f, hideAtEnd: true);
            else { _blendT = -1f; SetVisible(false); }
            Raise(local);
            if (local) Save();
        }

        /// <summary>
        /// Put down / dropped at <paramref name="point"/>: it goes limp from wherever it is now (off the shoulder, out of
        /// the trunk) and settles. <paramref name="push"/>: how it's thrown.
        /// </summary>
        public void DropHere(Vector3 point, Vector3 push, bool local = false)
        {
            bool fromShoulder = (Mode == BodyMode.Carried || Mode == BodyMode.Bike) && _visible;
            _blendT = -1f;
            AdoptNow();
            _fullRestDone = false;
            Mode = BodyMode.Ground;
            Carrier = 255;
            _local = false;
            Vehicle = null;
            VehicleNet = -1;
            GrabPending = false;
            SetVisible(true);
            if (!fromShoulder || !Humanoid)
            {
                // Nothing to fall from (it was in a trunk / is stiff): laid down where asked.
                LayDown(point, _model.forward, false);
            }
            GoLimp(push);
            Raise(local);
            Save();
        }

        /// <summary>Booked at a police desk (or the contract ended): the body goes, and the save forgets it.</summary>
        public void Remove()
        {
            ClearSave(Definition);
            Unload();
        }

        /// <summary>
        /// Leaves the world but stays on the save (another account signed in; in a friend's world the host's copy is
        /// the real one).
        /// </summary>
        public void Unload()
        {
            if (!this) return;
            Mode = BodyMode.Gone;
            Carrier = 255;
            _local = false;
            Vehicle = null;
            StopLimp();
            if (Definition != null && Bodies.TryGetValue(Definition.Id, out var b) && b == this) Bodies.Remove(Definition.Id);
            try { StateChanged?.Invoke(this); }
            catch (Exception e) { Debug.LogException(e); }
            gameObject.SetActive(false);   // gone right away (Destroy waits for the end of the frame)
            Destroy(gameObject);
        }

        /// <summary>Co-op: the body's state as the crew sees it (from whoever changed it, through the host).</summary>
        public void ApplyNetwork(BodyMode mode, byte carrier, int vehicleNet, int seat, Vector3 point, bool carrierIsLocal)
        {
            GrabPending = false;
            switch (mode)
            {
                case BodyMode.Ground:
                    if (Mode == BodyMode.Ground && (Position - point).sqrMagnitude < 9f) return;   // already lying there
                    if (Mode == BodyMode.Ground)
                    {
                        // Moved while we weren't looking (a car shoved it in the host's world): it's there now.
                        AdoptNow();
                        LayDown(point + Vector3.up * 0.3f, _model.forward);
                        Raise(false);
                        return;
                    }
                    DropHere(point, Vector3.zero);
                    break;
                case BodyMode.Carried:
                    if (Mode == BodyMode.Carried && Carrier == carrier) return;
                    if (carrierIsLocal) { if (BodyCarrier.Local != null) BodyCarrier.Local.Granted(this); }
                    else SetCarried(carrier, false, true, 0.9f);
                    break;
                case BodyMode.Trunk:
                {
                    var car = CityVehicles.Find(vehicleNet);
                    if (car == null) { DropHere(point, Vector3.zero); return; }
                    if (Mode == BodyMode.Trunk && Vehicle == car) return;
                    SetInTrunk(car, false, Mode == BodyMode.Carried);
                    break;
                }
                case BodyMode.Bike:
                {
                    var bike = CityVehicles.Find(vehicleNet);
                    if (bike == null) { SetCarried(carrier, carrierIsLocal, false); return; }
                    Carrier = carrier;
                    SetOnBike(bike, seat, carrierIsLocal);
                    break;
                }
                case BodyMode.Gone:
                    Remove();
                    break;
            }
        }

        void Raise(bool local)
        {
            try { StateChanged?.Invoke(this); }
            catch (Exception e) { Debug.LogException(e); }
            if (!local) return;
            try { LocalChanged?.Invoke(this); }
            catch (Exception e) { Debug.LogException(e); }
        }

        // ================================================================== going limp

        void GoLimp(Vector3 velocity)
        {
            StopLimp();
            _settled = false;
            _settleT = 0f;
            if (!Humanoid) return;
            AlignRootToBody();
            try { _bodies = Districts.HumanRagdoll.Make(_rig, velocity); }
            catch (Exception e) { Debug.LogException(e); _bodies = null; }
            if (_bodies == null) return;
            // The player can't trip over it (HumanRagdoll does that), and it mustn't block cars stopping: it's shoved.
            foreach (var rb in _bodies) if (rb != null) rb.sleepThreshold = 0.12f;
        }

        void StopLimp()
        {
            if (_bodies == null) return;
            Districts.HumanRagdoll.Remove(_bodies);
            _bodies = null;
        }

        /// <summary>
        /// The ragdoll's joints are set up in the root's axes, so the root has to face the way the body does before it
        /// goes limp: turn the container to the body and put the model back exactly where it was.
        /// </summary>
        void AlignRootToBody()
        {
            var pos = _model.position;
            var rot = _model.rotation;
            var bodyRot = rot * Quaternion.Inverse(_restRot[0]);
            transform.rotation = bodyRot;
            _model.SetPositionAndRotation(pos, rot);
        }

        // ================================================================== poses

        /// <summary>The body lying on its back at <paramref name="point"/>, head towards <paramref name="headDir"/>.</summary>
        void LayDown(Vector3 point, Vector3 headDir, bool limp = true)
        {
            StopLimp();
            _blendT = -1f;
            headDir.y = 0f;
            if (headDir.sqrMagnitude < 1e-4f) headDir = Vector3.forward;
            var ground = Districts.HumanRagdoll.GroundUnder(point + Vector3.up * 0.5f, 4f);
            RestoreRest(true);
            _model.localScale = _restScale[0] * _carryScale;
            var faceUp = Quaternion.LookRotation(Vector3.up, headDir.normalized);
            _model.rotation = faceUp * _restRot[0];
            var hips = Hips;
            float lift = 0.14f * Mathf.Clamp(Definition.height / 1.9f, 0.6f, 1.6f) * _carryScale;
            if (hips != null) _model.position += ground + Vector3.up * lift - hips.position;
            else
            {
                var b = RendererBounds();
                _model.position += ground + Vector3.up * (b.extents.y + 0.02f) - b.center;
            }
            _groundPoint = _lastGood = ground;
            PlaceGrab(ground + Vector3.up * 0.2f);
            SetVisible(true);
            if (limp) GoLimp(Vector3.zero);
        }

        void RestoreRest(bool everything)
        {
            if (everything)
            {
                for (int i = 1; i < _all.Length; i++)
                {
                    _all[i].localPosition = _restPos[i];
                    _all[i].localRotation = _restRot[i];
                    _all[i].localScale = _restScale[i];
                }
                return;
            }
            foreach (int i in _main)
            {
                _all[i].localRotation = _restRot[i];
                _all[i].localPosition = _restPos[i];
            }
        }

        bool _fullRestDone;

        /// <summary>
        /// Folded over a shoulder: hips on the shoulder point <paramref name="origin"/>, torso hanging down behind,
        /// legs down in front, arms dangling. <paramref name="frame"/>: the carrier's facing (z forward).
        /// </summary>
        void PoseCarry(Vector3 origin, Quaternion frame, float sway)
        {
            RestoreRest(!_fullRestDone);
            _fullRestDone = true;
            _model.localScale = _restScale[0] * _carryScale;
            var torso = new Vector3(0f, -1f, -0.32f).normalized;
            var belly = Vector3.Cross(Vector3.right, torso).normalized;   // ⟂ torso, facing the carrier
            if (Vector3.Dot(belly, Vector3.forward) < 0f) belly = -belly;
            _model.rotation = frame * Quaternion.LookRotation(belly, torso) * _restRot[0];
            var hips = Hips;
            if (hips == null)
            {
                var b = RendererBounds();
                _model.position += origin - b.center;
                return;
            }
            _model.position += origin - hips.position;

            float t = Time.time;
            float s = sway;
            Vector3 W(Vector3 local) => frame * local.normalized;
            // Legs hang down in front, swinging a little with the walk; knees bend.
            float legSwing = Mathf.Sin(t * 5.2f) * 0.18f * s;
            Aim(_rig.LThigh, _rig.LShin, W(new Vector3(-0.07f, -1f, 0.52f + legSwing)));
            Aim(_rig.LShin, _rig.LFoot, W(new Vector3(-0.06f, -1f, 0.85f + legSwing)));
            Aim(_rig.RThigh, _rig.RShin, W(new Vector3(0.07f, -1f, 0.46f - legSwing)));
            Aim(_rig.RShin, _rig.RFoot, W(new Vector3(0.08f, -1f, 0.8f - legSwing)));
            // Arms dangle behind (they hang off the hanging torso).
            float armSwing = Mathf.Sin(t * 5.2f + 1.3f) * 0.22f * s;
            Aim(_rig.LUpperArm, _rig.LForeArm, W(new Vector3(-0.16f, -1f, -0.2f + armSwing)));
            Aim(_rig.LForeArm, _rig.LHand, W(new Vector3(-0.1f, -1f, -0.08f + armSwing)));
            Aim(_rig.RUpperArm, _rig.RForeArm, W(new Vector3(0.16f, -1f, -0.24f - armSwing)));
            Aim(_rig.RForeArm, _rig.RHand, W(new Vector3(0.1f, -1f, -0.1f - armSwing)));
            // Head hangs.
            Aim(_rig.Neck != null ? _rig.Neck : _rig.Head, _rig.Neck != null ? _rig.Head : null, W(new Vector3(0f, -1f, -0.45f)));
        }

        /// <summary>Folded into a trunk (going down through the opening; hidden once it's in).</summary>
        void PoseTrunk(CityVehicle car, bool atOpening = false)
        {
            var t = car.transform;
            var p = TrunkPoint(car) + t.up * (atOpening ? 0.55f : -0.15f);
            PoseCarry(p, t.rotation * Quaternion.Euler(0f, 90f, 0f), 0f);
        }

        /// <summary>The middle of a car's trunk opening (world).</summary>
        public static Vector3 TrunkPoint(CityVehicle car)
        {
            var m = car.Model;
            var box = m.lowerBox;
            float len = Mathf.Min(0.95f, box.size.z * 0.24f);
            return car.transform.TransformPoint(new Vector3(0f, box.max.y - 0.12f, box.min.z + len * 0.55f));
        }

        /// <summary>Turns <paramref name="bone"/> so the line to <paramref name="child"/> points along <paramref name="dir"/>.</summary>
        static void Aim(Transform bone, Transform child, Vector3 dir)
        {
            if (bone == null) return;
            Vector3 from;
            if (child != null) from = child.position - bone.position;
            else from = bone.rotation * Vector3.up;
            if (from.sqrMagnitude < 1e-8f || dir.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.FromToRotation(from, dir) * bone.rotation;
        }

        Bounds RendererBounds()
        {
            var b = new Bounds(_model.position, Vector3.zero);
            bool any = false;
            foreach (var r in _renderers)
            {
                if (r == null) continue;
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        // ================================================================== blending

        void BeginBlend(float duration, float arc, bool hideAtEnd = false, Action done = null)
        {
            for (int i = 0; i < _all.Length; i++)
            {
                _fromPos[i] = _all[i].localPosition;
                _fromRot[i] = _all[i].localRotation;
            }
            _fromRootPos = _model.position;
            _fromRootRot = _model.rotation;
            _fromRootScale = _model.localScale;
            _blendT = 0f;
            _blendDur = Mathf.Max(0.05f, duration);
            _arc = arc;
            _hideAtEnd = hideAtEnd;
            _blendDone = done;
            _fullRestDone = false;
        }

        /// <summary>One frame of a blend: <paramref name="target"/> poses the goal, then we sit part way to it.</summary>
        void StepBlend(Action target)
        {
            _blendT += Time.deltaTime;
            float k = Mathf.Clamp01(_blendT / _blendDur);
            float e = k * k * (3f - 2f * k);
            _fullRestDone = false;   // the goal pose starts from the rest pose everywhere (the blend touched every bone)
            if (target != null) target();
            else
            {
                // No goal pose (lying): hold.
                _blendT = -1f;
                return;
            }
            if (k >= 1f)
            {
                _blendT = -1f;
                if (_hideAtEnd) SetVisible(false);
                var done = _blendDone;
                _blendDone = null;
                done?.Invoke();
                return;
            }
            for (int i = 1; i < _all.Length; i++)
            {
                _toPos[i] = _all[i].localPosition;
                _toRot[i] = _all[i].localRotation;
            }
            var toPos = _model.position;
            var toRot = _model.rotation;
            var toScale = _model.localScale;
            for (int i = 1; i < _all.Length; i++)
            {
                _all[i].localPosition = Vector3.Lerp(_fromPos[i], _toPos[i], e);
                _all[i].localRotation = Quaternion.Slerp(_fromRot[i], _toRot[i], e);
            }
            _model.localScale = Vector3.Lerp(_fromRootScale, toScale, e);
            _model.SetPositionAndRotation(Vector3.Lerp(_fromRootPos, toPos, e) + Vector3.up * (_arc * Mathf.Sin(e * Mathf.PI)),
                                          Quaternion.Slerp(_fromRootRot, toRot, e));
        }

        // ================================================================== helpers

        void SetVisible(bool on)
        {
            if (_visible == on || _renderers == null) return;
            _visible = on;
            foreach (var r in _renderers) if (r != null) r.enabled = on;
        }

        void PlaceGrab(Vector3 at)
        {
            if (_grab == null) return;
            _grab.SetPositionAndRotation(at, Quaternion.identity);
        }

        static bool HumanRagdollFinite(Vector3 v) =>
            !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) && !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);

        /// <summary>For tests: the main bones' heights above the ground point (the pose, without the renderer).</summary>
        public float HipsHeightAbove(Vector3 ground) => Hips != null ? Hips.position.y - ground.y : -1f;
        public Transform Model => _model;
        public bool Visible => _visible;

        // ================================================================== remembering where it is (per account)

        /// <summary>Account app-data key prefix (+ bounty id) of a body's saved spot.</summary>
        public const string SaveKey = "bounty-body:";

        /// <summary>Writes where the body is to the signed-in account (a reload puts it back there).</summary>
        public void Save()
        {
            var acc = NetAccounts.Current;
            if (acc == null || Definition == null || Mode == BodyMode.Gone) return;
            // A crewmate's body (on a guest) is the host's to keep.
            if (BountyManager.Role == BountyManager.CrewRole.Guest && BountyManager.IsCrewOpen(Definition)) return;
            var p = Mode == BodyMode.Ground ? _groundPoint : Mode == BodyMode.Trunk ? _vehicleLast : _lastGood;
            string v = (int)Mode + "|" + p.x.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "|" +
                       p.y.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "|" +
                       p.z.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            if (acc.Get(SaveKey + Definition.Id) == v) return;
            acc.Set(SaveKey + Definition.Id, v);
            NetAccounts.MarkChanged();
        }

        /// <summary>Where a body was last known to be (false: no record).</summary>
        public static bool Saved(BountyDefinition def, out BodyMode mode, out Vector3 point)
        {
            mode = BodyMode.Ground;
            point = default;
            var acc = NetAccounts.Current;
            if (acc == null || def == null) return false;
            var s = acc.Get(SaveKey + def.Id);
            if (string.IsNullOrEmpty(s)) return false;
            var parts = s.Split('|');
            if (parts.Length < 4) return false;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (!int.TryParse(parts[0], out int m) ||
                !float.TryParse(parts[1], System.Globalization.NumberStyles.Float, inv, out float x) ||
                !float.TryParse(parts[2], System.Globalization.NumberStyles.Float, inv, out float y) ||
                !float.TryParse(parts[3], System.Globalization.NumberStyles.Float, inv, out float z)) return false;
            mode = (BodyMode)m;
            point = new Vector3(x, y, z);
            return true;
        }

        public static void ClearSave(BountyDefinition def)
        {
            var acc = NetAccounts.Current;
            if (acc == null || def == null) return;
            if (string.IsNullOrEmpty(acc.Get(SaveKey + def.Id))) return;
            acc.Set(SaveKey + def.Id, "");
            NetAccounts.MarkChanged();
        }
    }
}
