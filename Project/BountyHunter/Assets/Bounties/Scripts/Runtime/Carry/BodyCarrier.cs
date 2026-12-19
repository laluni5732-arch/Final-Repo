using System.Collections.Generic;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Bounties
{
    /// <summary>
    /// The local hunter carrying a bounty's body (<see cref="BountyBody"/>):
    /// - Pick it up: look at the body and press Interact. You crouch, heave it up and onto your shoulder.
    /// - Carrying: slower, no sprinting, no weapons (your hands are full). Interact (with nothing else under the
    ///   crosshair) or Drop Item puts it down.
    /// - At the back of a car: Interact puts it in the trunk (and takes it back out). Getting into a car while carrying
    ///   stows it in that car's trunk; getting on a motorbike straps it across your back, and you're carrying it again
    ///   when you get off.
    /// - Hand it over at a police station's front desk (talk to the sergeant, or put it down at the desk).
    /// Lives on its own object and follows whichever player controller is active. Starts itself.
    /// </summary>
    [DefaultExecutionOrder(-200)]   // early: the camera dip comes off before anything else reads the camera
    public sealed class BodyCarrier : MonoBehaviour
    {
        static BodyCarrier _instance;

        /// <summary>The local hunter's carrier (null when there's no player in the world).</summary>
        public static BodyCarrier Local => _instance != null && _instance._pc != null ? _instance : null;

        /// <summary>The local hunter picked a body up / put it down / stowed it (HUD, guide).</summary>
        public static event System.Action<BountyBody> PickedUp, PutDown, Stowed;

        /// <summary>The body this game's player last put down (a police desk books only the ones you put there).</summary>
        public static BountyBody LastPutDown { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _instance = null; PickedUp = null; PutDown = null; Stowed = null; LastPutDown = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (_instance != null) return;
            var go = new GameObject("[Body Carrier]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<BodyCarrier>();
        }

        /// <summary>How much slower you walk carrying a body.</summary>
        public const float CarrySpeed = 0.62f;
        public const float LiftTime = 1.05f;

        CityPlayerController _pc;
        CityPlayerDriver _driver;
        HeldItemController _held;
        PlayerHealth _health;
        CityInteractor _interactor;

        BountyBody _body;        // over our shoulder / on our bike
        bool _heldOff, _speedOverride, _sprintBlocked;
        float _speedWas = 1f;

        enum Anim { None, Lift, PutDown, Stow, TakeOut }
        Anim _anim;
        float _animT, _animDur;
        bool _animFired;
        BountyBody _animBody;
        CarTrunk _animTrunk;
        Vector3 _putPoint;
        float _pendingSince;
        BountyBody _pending;
        bool _toldRoute;

        // The camera dip (crouching to lift, bending to put down).
        float _dip, _dipPitch;
        Vector3 _dipApplied;
        Quaternion _dipRotApplied = Quaternion.identity;
        Camera _dipCam;

        /// <summary>The body you have (carried on foot or across your back on a bike), or null.</summary>
        public BountyBody Holding => _body != null && _body.HeldByLocal ? _body : null;
        /// <summary>A lift, put-down or trunk move is playing (you can't move meanwhile).</summary>
        public bool Busy => _anim != Anim.None;
        /// <summary>0..1: how much the carried body swings (walking).</summary>
        public float WalkSway { get; private set; }

        // ================================================================== frame of the carry

        /// <summary>Where the carried body's hips sit (the right shoulder) and which way the carrier faces.</summary>
        public void CarryFrame(out Vector3 origin, out Quaternion frame)
        {
            var t = _pc != null ? _pc.transform : transform;
            var yaw = Quaternion.Euler(0f, t.eulerAngles.y, 0f);
            float eye = _pc != null && _pc.playerCamera != null ? _pc.playerCamera.transform.localPosition.y - _dipApplied.y : 1.65f;
            // Hips on the right shoulder, a touch forward so you see the body at the edge of the view.
            origin = t.position + yaw * new Vector3(0.31f, eye - 0.17f, 0.24f);
            frame = yaw * Quaternion.Euler(0f, 15f, 0f);
        }

        // ================================================================== per frame

        void Update()
        {
            RemoveDip();
            if (!FindPlayer()) { ReleaseLimits(); return; }
            TickPending();
            TickTrunks();

            if (_body != null && !_body.HeldByLocal && _anim == Anim.None) _body = null;   // the crew took it, or it went
            bool alive = _health == null || _health.IsAlive;
            bool down = Districts.Downed.IsDown || Districts.PlayerRagdoll.Active;
            if (_body != null && (!alive || down))
            {
                // Shot down / run over with it on your shoulder: it drops where you fell.
                var b = _body;
                _body = null;
                _anim = Anim.None;
                b.DropHere(_pc.transform.position + Vector3.up * 0.4f, Vector3.zero, true);
            }

            if (_anim != Anim.None) TickAnim();
            else if (_body != null && _body.Mode == BodyMode.Carried && !_pc.InVehicle) TickCarryInput();

            ApplyLimits();
            float sp = _pc.InVehicle ? 0f : Vector3.ProjectOnPlane(_pc.MoveVelocity, Vector3.up).magnitude;
            WalkSway = Mathf.MoveTowards(WalkSway, Mathf.Clamp01(sp / 3f), Time.deltaTime * 3f);
        }

        void LateUpdate()
        {
            if (_pc == null) return;
            if (_sprintBlocked) _pc.sprintBlocked = true;
            ApplyDip();
        }

        bool FindPlayer()
        {
            var pc = CityPlayerController.Active;
            if (pc != _pc)
            {
                ReleaseLimits();
                if (_driver != null) CityPlayerDriver.VehicleChanged -= OnVehicleChanged;
                _pc = pc;
                _driver = pc != null ? pc.GetComponent<CityPlayerDriver>() : null;
                _held = pc != null ? pc.GetComponent<HeldItemController>() : null;
                _health = pc != null ? pc.GetComponent<PlayerHealth>() : null;
                _interactor = pc != null && pc.playerCamera != null ? pc.playerCamera.GetComponent<CityInteractor>() : null;
                if (_driver != null) { CityPlayerDriver.VehicleChanged -= OnVehicleChanged; CityPlayerDriver.VehicleChanged += OnVehicleChanged; }
                _body = null;
                _anim = Anim.None;
            }
            return _pc != null;
        }

        void OnDestroy()
        {
            CityPlayerDriver.VehicleChanged -= OnVehicleChanged;
            if (_instance == this) _instance = null;
        }

        void TickCarryInput()
        {
            if (CityPlayerController.UIWantsCursor || CityPlayerController.UIWantsKeyboard || Time.timeScale <= 0f) return;
            if (Keybinds.CaptureBusy) return;
            bool put = Keybinds.Down(GameAction.DropItem);
            if (!put && Keybinds.Down(GameAction.Interact))
            {
                if (_interactor == null && _pc.playerCamera != null) _interactor = _pc.playerCamera.GetComponent<CityInteractor>();
                put = _interactor == null || !_interactor.isActiveAndEnabled || _interactor.Hovered == null;
            }
            if (put) BeginPutDown();
        }

        // ================================================================== picking up

        /// <summary>Interact on a body lying on the ground.</summary>
        public void TryPickUp(BountyBody body)
        {
            if (body == null || body.Mode != BodyMode.Ground || _pc == null) return;
            string why = CantTake();
            if (why != null) { HUDMessages.Show(why, HUDTheme.Warn); Devices.DeviceSounds.Deny(); return; }
            if (BountyBody.GrabRequest != null && BountyBody.GrabRequest(body))
            {
                body.GrabPending = true;
                _pending = body;
                _pendingSince = Time.time;
                return;
            }
            StartLift(body);
        }

        /// <summary>Why the hunter can't take a body right now (null: they can).</summary>
        string CantTake()
        {
            if (Busy) return "";
            if (Holding != null) return "Your hands are full: put the body you're carrying down first.";
            if (_pc.InVehicle) return "Get out first.";
            if (_health != null && !_health.IsAlive) return "";
            return null;
        }

        /// <summary>Co-op: the host says the body is ours (off the ground or out of a trunk).</summary>
        public void Granted(BountyBody body)
        {
            if (body == null) return;
            if (_pending == body) _pending = null;
            body.GrabPending = false;
            if (body.Mode == BodyMode.Trunk)
            {
                var trunk = CarTrunk.For(body.Vehicle);
                if (trunk != null) { StartTakeOut(body, trunk); return; }
            }
            StartLift(body);
        }

        void TickPending()
        {
            if (_pending == null) return;
            if (!_pending.GrabPending || Time.time - _pendingSince > 3f)
            {
                if (_pending.GrabPending)
                {
                    _pending.GrabPending = false;
                    string who = BountyBody.PlayerName != null && _pending.Carrier != 255 ? BountyBody.PlayerName(_pending.Carrier) : null;
                    HUDMessages.Show(who != null ? who + " has the body." : "Someone else has the body.", HUDTheme.Warn);
                }
                _pending = null;
            }
        }

        void StartLift(BountyBody body)
        {
            _anim = Anim.Lift;
            _animT = 0f;
            _animDur = LiftTime;
            _animFired = false;
            _animBody = body;
            _body = body;
            // Bend down towards it: the camera dips and tips towards the body.
            body.SetCarried(Coop2.LocalId, true, true, LiftTime);
            BountyFX.Sound(BountyFX.Whoosh, body.Position, 0.45f, 0.7f);
        }

        // ================================================================== putting down

        void BeginPutDown()
        {
            if (_body == null) return;
            _anim = Anim.PutDown;
            _animT = 0f;
            _animDur = 0.6f;
            _animFired = false;
            _animBody = _body;
            var t = _pc.transform;
            _putPoint = t.position + t.forward * 0.9f;
        }

        // ================================================================== trunks

        /// <summary>Interact at the back of a car: put the body in, or take the one in there out.</summary>
        public void UseTrunk(CarTrunk trunk)
        {
            if (trunk == null || trunk.Car == null || Busy) return;
            var inside = trunk.Body;
            if (_body != null && _body.CarriedOnFootByLocal)
            {
                if (inside != null) { HUDMessages.Show("There's already a body in this trunk.", HUDTheme.Warn); return; }
                _anim = Anim.Stow;
                _animT = 0f;
                _animDur = 1.25f;
                _animFired = false;
                _animBody = _body;
                _animTrunk = trunk;
                trunk.Open();
                return;
            }
            if (inside == null) return;
            string why = CantTake();
            if (why != null) { if (why.Length > 0) HUDMessages.Show(why, HUDTheme.Warn); return; }
            if (BountyBody.GrabRequest != null && BountyBody.GrabRequest(inside))
            {
                inside.GrabPending = true;
                _pending = inside;
                _pendingSince = Time.time;
                return;
            }
            StartTakeOut(inside, trunk);
        }

        void StartTakeOut(BountyBody body, CarTrunk trunk)
        {
            _anim = Anim.TakeOut;
            _animT = 0f;
            _animDur = 1.2f;
            _animFired = false;
            _animBody = body;
            _animTrunk = trunk;
            _body = body;
            trunk.Open();
        }

        // ================================================================== animations

        void TickAnim()
        {
            _animT += Time.deltaTime;
            float t = _animT;
            switch (_anim)
            {
                case Anim.Lift:
                {
                    // Crouch (0 → 0.4 s), heave up (→ 0.85 s), settle.
                    float down = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.38f));
                    float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.42f) / 0.5f));
                    _dip = 0.55f * down * (1f - up) + 0.05f * Mathf.Sin(Mathf.Clamp01((t - 0.85f) / 0.2f) * Mathf.PI);
                    _dipPitch = 24f * down * (1f - up);
                    if (!_animFired && t > 0.5f)
                    {
                        _animFired = true;
                        BountyFX.Sound(BountyFX.Thud, _pc.transform.position + Vector3.up, 0.35f, 1.3f);
                    }
                    if (t >= _animDur) FinishLift();
                    break;
                }
                case Anim.PutDown:
                {
                    float k = Mathf.Sin(Mathf.Clamp01(t / _animDur) * Mathf.PI);
                    _dip = 0.42f * k;
                    _dipPitch = 18f * k;
                    if (!_animFired && t > 0.22f)
                    {
                        _animFired = true;
                        var b = _animBody;
                        _body = null;
                        if (b != null)
                        {
                            var fwd = _pc.transform.forward;
                            b.DropHere(_putPoint, fwd * 1.4f + Vector3.up * 0.2f + _pc.MoveVelocity * 0.5f, true);
                            LastPutDown = b;
                            PutDown?.Invoke(b);
                        }
                    }
                    if (t > 0.5f && t - Time.deltaTime <= 0.5f) BountyFX.Sound(BountyFX.Thud, _putPoint, 0.7f, 0.8f);
                    if (t >= _animDur) EndAnim();
                    break;
                }
                case Anim.Stow:
                {
                    float k = Mathf.Sin(Mathf.Clamp01(t / _animDur) * Mathf.PI);
                    _dip = 0.22f * k;
                    _dipPitch = 14f * k;
                    if (!_animFired && t > 0.3f)
                    {
                        _animFired = true;
                        var b = _animBody;
                        _body = null;
                        if (b != null && _animTrunk != null && _animTrunk.Car != null)
                        {
                            b.SetInTrunk(_animTrunk.Car, true, true);
                            Stowed?.Invoke(b);
                        }
                        else if (b != null) b.DropHere(_pc.transform.position + _pc.transform.forward * 0.8f, Vector3.zero, true);
                    }
                    if (t > 1.05f && _animTrunk != null && _animTrunk.IsOpen)
                    {
                        _animTrunk.Close();
                        BountyFX.Sound(BountyFX.Thud, _animTrunk.transform.position, 0.8f, 1.15f);
                    }
                    if (t >= _animDur) EndAnim();
                    break;
                }
                case Anim.TakeOut:
                {
                    float k = Mathf.Sin(Mathf.Clamp01(t / _animDur) * Mathf.PI);
                    _dip = 0.3f * k;
                    _dipPitch = 16f * k;
                    if (!_animFired && t > 0.3f)
                    {
                        _animFired = true;
                        var b = _animBody;
                        if (b != null) b.SetCarried(Coop2.LocalId, true, true, 0.75f);
                    }
                    if (t > 1f && _animTrunk != null && _animTrunk.IsOpen)
                    {
                        _animTrunk.Close();
                        BountyFX.Sound(BountyFX.Thud, _animTrunk.transform.position, 0.8f, 1.15f);
                    }
                    if (t >= _animDur)
                    {
                        EndAnim();
                        if (_body != null) { PickedUp?.Invoke(_body); TellRoute(); }
                    }
                    break;
                }
            }
        }

        void FinishLift()
        {
            EndAnim();
            if (_body == null) return;
            PickedUp?.Invoke(_body);
            TellRoute();
        }

        /// <summary>The first time you pick a body up: a waypoint on the nearest police station.</summary>
        void TellRoute()
        {
            if (_body == null) return;
            var at = BountyManager.NearestStation != null ? BountyManager.NearestStation(_pc.transform.position) : null;
            string name = _body.Definition != null ? _body.Definition.subjectName : "the subject";
            if (at.HasValue && (!MapWaypoint.Active || !_toldRoute))
            {
                MapWaypoint.Set(at.Value, "POLICE STATION");
                _toldRoute = true;
            }
            HUDMessages.Show($"CARRYING {name.ToUpperInvariant()}  //  take the body to a police station front desk", HUDTheme.Warn);
        }

        void EndAnim()
        {
            _anim = Anim.None;
            _animBody = null;
            _animTrunk = null;
            _dip = 0f;
            _dipPitch = 0f;
        }

        // ================================================================== getting in and out of vehicles

        void OnVehicleChanged(CityVehicle v)
        {
            if (_pc == null) return;
            if (v != null)
            {
                var b = _body;
                if (b == null || !b.HeldByLocal) return;
                if (_anim != Anim.None) EndAnim();
                if (v.Model != null && v.Model.twoWheeler)
                {
                    int seat = _driver != null ? _driver.Seat : 0;
                    b.SetOnBike(v, seat, true);
                    HUDMessages.Show($"{b.Definition.subjectName}'s body is strapped across your back.", HUDTheme.Accent);
                }
                else
                {
                    // A car: it goes in the trunk on the way in.
                    _body = null;
                    var trunk = CarTrunk.Ensure(v);
                    if (trunk != null) { trunk.Open(); trunk.CloseSoon(0.9f); }
                    b.SetInTrunk(v, true, true);
                    Stowed?.Invoke(b);
                    HUDMessages.Show($"{b.Definition.subjectName}'s body is in the trunk.", HUDTheme.Accent);
                }
                return;
            }
            // Got off: a body that rode on our back is on our shoulder again.
            if (_body != null && _body.Mode == BodyMode.Bike && _body.HeldByLocal)
                _body.SetCarried(Coop2.LocalId, true, false);
        }

        // ================================================================== limits while carrying

        bool Carrying => _body != null && (_body.Mode == BodyMode.Carried || _anim != Anim.None);

        void ApplyLimits()
        {
            bool carrying = Carrying || _anim != Anim.None;
            // Hands full: no weapons, no aiming, no items.
            if (carrying && _held != null && _held.enabled)
            {
                _held.enabled = false;
                _heldOff = true;
                if (_held.Viewmodel != null) _held.Viewmodel.Show(null);
            }
            else if (!carrying && _heldOff)
            {
                _heldOff = false;
                if (_held != null) _held.enabled = true;
            }
            if (carrying && _held != null && _held.Viewmodel != null && !_held.enabled) _held.Viewmodel.Show(null);

            if (carrying && !_pc.InVehicle)
            {
                _sprintBlocked = true;
                _pc.sprintBlocked = true;
            }
            else if (_sprintBlocked)
            {
                _sprintBlocked = false;
                _pc.sprintBlocked = false;
            }

            // Slower (and frozen while lifting). The character's stats are rebuilt each frame through a hook; without a
            // character (tests) the controller's multiplier is set directly.
            HookStats();
            bool viaStats = Characters.PlayerCharacter.Local != null;
            if (!viaStats && carrying)
            {
                if (!_speedOverride) { _speedOverride = true; _speedWas = _pc.speedMultiplier; }
                _pc.speedMultiplier = _speedWas * (_anim != Anim.None ? 0f : CarrySpeed);
            }
            else if (_speedOverride)
            {
                _speedOverride = false;
                _pc.speedMultiplier = _speedWas;
            }
        }

        void ReleaseLimits()
        {
            if (_heldOff && _held != null) _held.enabled = true;
            _heldOff = false;
            if (_sprintBlocked && _pc != null) _pc.sprintBlocked = false;
            _sprintBlocked = false;
            if (_speedOverride && _pc != null) _pc.speedMultiplier = _speedWas;
            _speedOverride = false;
        }

        static bool _hooked;

        static void HookStats()
        {
            if (_hooked) return;
            _hooked = true;
            Characters.PlayerCharacter.ExtraStats += CarryStats;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetHook() => _hooked = false;

        static void CarryStats(ref Characters.CharacterStats s, Characters.PlayerCharacter pc)
        {
            var c = _instance;
            if (c == null || !c.Carrying || c._pc == null || c._pc.InVehicle) return;
            bool frozen = c._anim != Anim.None;
            s.moveSpeed *= frozen ? 0f : CarrySpeed;
            s.jumpHeight *= frozen ? 0f : 0.35f;
        }

        // ================================================================== camera dip

        void RemoveDip()
        {
            if (_dipCam == null) { _dipApplied = Vector3.zero; _dipRotApplied = Quaternion.identity; return; }
            var t = _dipCam.transform;
            t.localPosition -= _dipApplied;
            _dipApplied = Vector3.zero;
            _dipRotApplied = Quaternion.identity;
        }

        void ApplyDip()
        {
            var cam = _pc.playerCamera;
            if (cam == null || _pc.InVehicle || (_dip < 0.001f && _dipPitch < 0.01f)) { _dipCam = cam; return; }
            _dipCam = cam;
            var off = new Vector3(0f, -_dip, 0f);
            cam.transform.localPosition += off;
            _dipApplied = off;
            var r = Quaternion.Euler(_dipPitch, 0f, 0f);
            cam.transform.localRotation *= r;   // the controller sets the look rotation fresh every frame
            _dipRotApplied = r;
        }

        // ================================================================== trunk prompts near you

        float _nextTrunkScan;
        static readonly List<CarTrunk> Trunks = new List<CarTrunk>();

        /// <summary>
        /// Cars get a trunk you can use (a prompt at the back) only while it matters: you're carrying a body, or a body
        /// is in that car. Only the cars near you, so the hundreds in the traffic don't each carry one.
        /// </summary>
        void TickTrunks()
        {
            if (Time.time < _nextTrunkScan) return;
            _nextTrunkScan = Time.time + 0.25f;
            var me = _pc.transform.position;
            bool carrying = _body != null && _body.CarriedOnFootByLocal;
            bool anyInTrunk = false;
            foreach (var b in BountyBody.All.Values) if (b != null && b.Mode == BodyMode.Trunk) { anyInTrunk = true; break; }
            if (carrying || anyInTrunk)
            {
                foreach (var v in CityVehicle.All)
                {
                    if (v == null || v.Model == null || v.Model.twoWheeler || v.DistantTraffic) continue;
                    if ((v.transform.position - me).sqrMagnitude > 10f * 10f) continue;
                    bool want = carrying || HasBody(v);
                    if (want) CarTrunk.Ensure(v);
                }
            }
            CarTrunk.Collect(Trunks);
            foreach (var t in Trunks)
            {
                if (t == null) continue;
                if (t.Car == null) { Destroy(t.gameObject); continue; }
                bool keep = !t.IsIdle || (t.Car.transform.position - me).sqrMagnitude < 14f * 14f && (carrying || HasBody(t.Car));
                if (!keep) t.Remove();
            }
        }

        static bool HasBody(CityVehicle v)
        {
            foreach (var b in BountyBody.All.Values) if (b != null && b.Mode == BodyMode.Trunk && b.Vehicle == v) return true;
            return false;
        }
    }

    /// <summary>The local player's id on the network (0 offline): the carrier id this game sends.</summary>
    static class Coop2
    {
        public static byte LocalId => CityNet.LocalId;
    }
}
