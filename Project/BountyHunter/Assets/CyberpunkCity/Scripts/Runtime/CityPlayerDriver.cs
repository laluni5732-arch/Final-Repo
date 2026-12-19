using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CyberpunkCity
{
    /// <summary>
    /// The local player in a car. At the wheel: W / S throttle, brake and reverse, A / D steer, Space handbrake,
    /// F headlights, H horn, V camera (chase / far chase / seat), R flip the car back over, E get out. Hands are on
    /// the wheel: no weapons or abilities.
    /// In a passenger seat (co-op, riding along with another player): look around, V camera, C slide over to the
    /// wheel when nobody's driving, E get out. Holding a weapon in a passenger seat switches to the seat view with
    /// free look so you can aim and shoot out of the car. While in a car the walking controller is paused.
    /// The speedometer and the rest of the car HUD are drawn by GameHUD's VehicleHUD.
    /// </summary>
    [DisallowMultipleComponent]
    public class CityPlayerDriver : MonoBehaviour
    {
        public static CityPlayerDriver Local { get; private set; }
        /// <summary>The car the local player is driving (null on foot).</summary>
        public static CityVehicle LocalVehicle => Local != null ? Local.Vehicle : null;

        public CityVehicle Vehicle { get; private set; }
        public bool InVehicle => Vehicle != null;
        /// <summary>Seat in <see cref="Vehicle"/>: 0 = driver, 1+ = passenger.</summary>
        public int Seat { get; private set; }
        public bool IsPassenger => InVehicle && Seat > 0;
        /// <summary>0 chase, 1 far chase, 2 seat (first person). A passenger holding a weapon is always in the seat view.</summary>
        public int CameraMode => Armed ? 2 : _camMode;
        /// <summary>Riding as a passenger with a weapon out: seat view, free look, shooting allowed.</summary>
        public bool Armed => IsPassenger && _held != null && _held.HoldingWeapon;
        /// <summary>Seconds since the local player got in (HUD fades its hints in / out with it).</summary>
        public float TimeInVehicle => InVehicle ? Time.time - _enteredTime : 0f;

        /// <summary>Getting in right now: walking to the door, pulling the driver out, climbing in (no control yet).</summary>
        public bool Boarding => _entry != null;
        /// <summary>The entry being played (null when not boarding).</summary>
        public CarEntry Entry => _entry;
        /// <summary>Get straight into the seat instead (tests, scripted scenes).</summary>
        [System.NonSerialized] public bool skipEntryAnimation;

        /// <summary>Weapon recoil while riding along: kicks the seat view up.</summary>
        public void AddLookKick(float up, float side)
        {
            _orbitPitch -= up;
            _orbitYaw += side;
            _orbitIdle = 0f;
        }

        /// <summary>Something else sets the car's throttle / brake / steering (tests, cutscenes); the keyboard is ignored.</summary>
        [System.NonSerialized] public bool scriptedInput;

        /// <summary>Raised when the local player gets in (car) or out (null).</summary>
        public static event System.Action<CityVehicle> VehicleChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Local = null; VehicleChanged = null; }

        CityPlayerController _pc;
        CharacterController _cc;
        CityInteractor _interactor;
        GameHUD.PlayerHealth _health;
        GameHUD.HeldItemController _held;
        Vector3 _camLocalPos;
        Quaternion _camLocalRot;
        int _camMode, _enteredFrame = -1;
        float _orbitYaw, _orbitPitch, _orbitIdle, _camYaw, _camDist, _enteredTime;
        bool _camInit, _wasArmed;
        float _throttleIn, _brakeIn;
        // Chase camera smoothing.
        float _camYawVel, _camDistVel, _camDistWant, _pivotY, _pivotYVel, _camBlock = 1f, _camBlockVel;
        Quaternion _seatRot;
        AudioSource _engine, _horn;
        static AudioClip _engineClip, _hornClip, _doorOpenClip, _doorSlamClip;
        CarEntry _entry;
        Vector3 _entryCamPos;
        Quaternion _entryCamRot;
        bool _entryOpenSound;

        void Awake()
        {
            _pc = GetComponent<CityPlayerController>();
            _cc = GetComponent<CharacterController>();
            _health = GetComponent<GameHUD.PlayerHealth>();
            _held = GetComponent<GameHUD.HeldItemController>();
        }

        bool _diedHooked;

        /// <summary>
        /// Dying at the wheel gets you out of the car. PlayerHealth is usually added after this component (PlayerHUD
        /// requires it), so OnEnable can't see it yet: Start tries again.
        /// </summary>
        void HookDied()
        {
            if (_diedHooked) return;
            if (_health == null) _health = GetComponent<GameHUD.PlayerHealth>();
            if (_health == null) return;
            _health.Died += OnDied;
            _diedHooked = true;
        }

        void Start() => HookDied();

        void OnEnable()
        {
            Local = this;
            HookDied();
            CityCarPhysics.RolledOver += OnRolledOver;
            CityCarPhysics.TumbleImpact += OnTumbleImpact;
        }

        void OnDisable()
        {
            if (_diedHooked && _health != null) _health.Died -= OnDied;
            _diedHooked = false;
            CityCarPhysics.RolledOver -= OnRolledOver;
            CityCarPhysics.TumbleImpact -= OnTumbleImpact;
            if (InVehicle) Exit(true);
            if (Local == this) Local = null;
        }

        void OnDied() { if (InVehicle) Exit(true); }

        // ================================================================== rollovers: knocks for the people inside

        /// <summary>Most a rollover can hurt you (it can't kill: you're left on at least <see cref="RollMinHealth"/>).</summary>
        public const float RollHurtCap = 40f, RollMinHealth = 5f;
        float _rollHurt, _joltAmp, _joltEnd, _joltLen = 1f;

        void OnRolledOver(CityCarPhysics car)
        {
            if (!InVehicle || Vehicle == null || Vehicle.Physics != car) return;
            _rollHurt = 0f;
            Jolt(0.25f, 0.5f);
        }

        /// <summary>A hard knock while the car we're in tumbles: thrown against the belt, the door, the roof.</summary>
        void OnTumbleImpact(CityCarPhysics car, float carDamage, Vector3 point)
        {
            if (!InVehicle || Vehicle == null || Vehicle.Physics != car) return;
            Jolt(Mathf.Clamp(carDamage / 10f, 0.25f, 1.1f), 0.45f);
            // (The HUD adds PlayerHealth after this component, so Awake / OnEnable can miss it.)
            if (_health == null) _health = GetComponent<GameHUD.PlayerHealth>();
            if (_health == null || !_health.IsAlive) return;
            float hurt = Mathf.Min(Mathf.Clamp(carDamage * 0.8f, 3f, 14f), RollHurtCap - _rollHurt, _health.Current - RollMinHealth);
            if (hurt <= 0.5f) return;
            _rollHurt += hurt;
            var dir = (transform.position - point);
            _health.TakeDamage(hurt, point, dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.up);
        }

        /// <summary>A knock to the camera in the car (crashes, rollovers): shakes it for <paramref name="seconds"/>.</summary>
        public void Jolt(float amplitude, float seconds)
        {
            float left = Mathf.Max(0f, _joltEnd - Time.time) / Mathf.Max(0.05f, _joltLen);
            _joltAmp = Mathf.Max(_joltAmp * left, amplitude);
            _joltLen = Mathf.Max(0.05f, seconds);
            _joltEnd = Time.time + _joltLen;
        }

        void ApplyJolt(ref Vector3 pos, ref Quaternion rot)
        {
            float left = _joltEnd - Time.time;
            if (left <= 0f) return;
            float k = _joltAmp * (left / _joltLen);
            float t = Time.time * 31f;
            var off = new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, Mathf.PerlinNoise(t, 5.1f) - 0.5f);
            pos += rot * (off * (k * 0.22f));
            rot *= Quaternion.Euler(off.y * k * 6f, off.x * k * 6f, off.z * k * 8f);
        }

        // ================================================================== in / out

        /// <summary>Takes the wheel of a car this game now simulates (see <see cref="CityVehicles.TakeLocal"/>).</summary>
        public void Enter(CityVehicle v)
        {
            if (v == null || InVehicle) return;
            var from = transform.position;
            bool walkUp = !skipEntryAnimation && v.Model != null && v.Model.door != null && v.Model.seats != null &&
                          (from - v.transform.position).sqrMagnitude < (v.Model.length + 4f) * (v.Model.length + 4f);
            var cam = _pc != null ? _pc.playerCamera : null;
            Board(v, 0);
            if (walkUp)
            {
                // Walk up, (drag the driver out,) climb in: control starts when the door slams.
                _entry = new CarEntry(v, from, v.Occupant != null);
                _entryOpenSound = false;
                if (cam != null) { _entryCamPos = cam.transform.position; _entryCamRot = cam.transform.rotation; }
                if (_entry.Carjack) _entry.Announce();
            }
            else EnsureAudio(v);
            v.SetLights(true);
            VehicleChanged?.Invoke(v);
        }

        void FinishEntry(CityVehicle v)
        {
            _entry = null;
            v.DoorOpen = 0f;
            PlayAt(DoorSlam, v.transform.TransformPoint(v.Model.doorHinge), 0.9f);
            EnsureAudio(v);
            _enteredTime = Time.time;
        }

        /// <summary>Rides along in passenger seat <paramref name="seat"/> of a car someone else drives (co-op).</summary>
        public void EnterAsPassenger(CityVehicle v, int seat)
        {
            if (v == null || InVehicle || seat < 1) return;
            Board(v, seat);
            HUDHint("Riding along.");
            VehicleChanged?.Invoke(v);
        }

        /// <summary>Passenger → driver (the wheel was free and the host gave it to us).</summary>
        public void TakeWheel()
        {
            if (!IsPassenger) return;
            Seat = 0;
            _camInit = false;
            _enteredTime = Time.time;
            Vehicle.SetLights(true);
            if (_engine == null) EnsureAudio(Vehicle);
            CityVehicles.RaiseChanged(Vehicle);
            VehicleChanged?.Invoke(Vehicle);
        }

        /// <summary>Moves to another passenger seat in the same car.</summary>
        public void MoveToSeat(int seat)
        {
            if (!IsPassenger || seat < 1) return;
            Seat = seat;
        }

        static void HUDHint(string text) => GameHUD.HUDMessages.Show(text, GameHUD.HUDTheme.Accent);

        void Board(CityVehicle v, int seat)
        {
            Vehicle = v;
            Seat = seat;
            _enteredFrame = Time.frameCount;
            _enteredTime = Time.time;
            if (_held == null) _held = GetComponent<GameHUD.HeldItemController>();
            if (_cc != null) _cc.enabled = false;
            var cam = _pc != null ? _pc.playerCamera : null;
            if (cam != null)
            {
                _camLocalPos = cam.transform.localPosition;
                _camLocalRot = cam.transform.localRotation;
                _interactor = cam.GetComponent<CityInteractor>();
                if (_interactor != null) _interactor.enabled = false;
            }
            if (_pc != null && _pc.flashlight != null) _pc.flashlight.enabled = false;
            _camInit = false;
            _orbitYaw = _orbitPitch = 0f;
            _throttleIn = _brakeIn = 0f;
        }

        /// <summary>Gets out. <paramref name="notify"/> tells the network (co-op) the car is free again.</summary>
        public void Exit(bool notify = true)
        {
            var v = Vehicle;
            if (v == null) return;
            bool passenger = Seat > 0;
            _entry = null;   // interrupted (shot, respawned): the door stays as it is
            Vehicle = null;
            if (!passenger)
            {
                if (v.Physics != null) v.Physics.ResetInputs();
                v.Driven = false;
            }
            if (_engine != null) Destroy(_engine);
            if (_horn != null) Destroy(_horn);

            var spot = ExitSpot(v);
            var rot = Quaternion.Euler(0f, v.transform.eulerAngles.y, 0f);
            var cam = _pc != null ? _pc.playerCamera : null;
            if (cam != null) { cam.transform.localPosition = _camLocalPos; cam.transform.localRotation = Quaternion.identity; }
            if (_interactor != null) _interactor.enabled = true;
            if (_pc != null) _pc.Teleport(spot, rot);
            else
            {
                transform.SetPositionAndRotation(spot, rot);
                if (_cc != null) _cc.enabled = true;
            }
            if (_cc != null) _cc.enabled = true;
            if (notify)
            {
                if (passenger) CityNet.RideExited?.Invoke(v);
                else CityNet.DriveExited?.Invoke(v);
            }
            Seat = 0;
            CityVehicles.RaiseChanged(v);
            VehicleChanged?.Invoke(null);
        }

        Vector3 ExitSpot(CityVehicle v)
        {
            var m = v.Model;
            var t = v.transform;
            float radius = 0.35f, height = 1.8f;
            var seatPos = m.seats != null && Seat < m.seats.Length ? m.seats[Seat] : m.driverEye;
            float side = seatPos.x < 0f ? -1f : 1f;
            var candidates = new[]
            {
                new Vector3(side * (m.HalfWidth + 0.65f), 0f, seatPos.z - 0.18f),     // your own door
                new Vector3(-side * (m.HalfWidth + 0.65f), 0f, seatPos.z - 0.18f),    // the other side
                new Vector3(0f, 0f, -(m.HalfLength + 0.8f)),                           // behind
                new Vector3(0f, 0f, m.HalfLength + 0.8f),                              // in front
            };
            foreach (var c in candidates)
            {
                var p = t.TransformPoint(c);
                p.y = t.position.y + 0.05f;
                if (Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out var hit, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    p.y = hit.point.y + 0.03f;
                var bottom = p + Vector3.up * (radius + 0.05f);
                var top = p + Vector3.up * (height - radius);
                if (!Physics.CheckCapsule(bottom, top, radius * 0.95f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return p;
            }
            return t.position + Vector3.up * (m.height + 0.2f);   // on the roof as a last resort
        }

        // ================================================================== per frame

        void Update()
        {
            if (!InVehicle) return;
            var v = Vehicle;
            if (v == null) { Vehicle = null; RestoreAfterLost(); return; }
            if (IsPassenger) { PassengerUpdate(v); return; }
            var phys = v.Physics;
            if (v.State != CityVehicle.Mode.Local || phys == null) { Exit(false); return; }

            if (_entry != null)
            {
                // Getting in: the car waits with the handbrake on while the door opens and shuts.
                float et = _entry.T;
                if (!scriptedInput) { phys.throttle = 0f; phys.steer = 0f; }
                phys.brake = 1f;
                phys.handbrake = true;
                v.Driven = true;
                v.DoorOpen = _entry.DoorOpen(et);
                if (!_entryOpenSound && et >= _entry.WalkEnd + 0.06f)
                {
                    _entryOpenSound = true;
                    PlayAt(DoorOpenSound, v.DoorHandleAt(0f), 0.6f);
                }
                if (_entry.Done)
                {
                    phys.brake = 0f;
                    phys.handbrake = false;
                    FinishEntry(v);
                }
                return;
            }

            float throttle = 0f, brake = 0f, steer = 0f;
            bool hand = false, exit = false, horn = false;
#if ENABLE_INPUT_SYSTEM
            var kb = CityPlayerController.UIWantsKeyboard ? null : Keyboard.current;
            if (!CityPlayerController.UIWantsKeyboard && Time.timeScale > 0f)
            {
                // Keys give 1; a controller's triggers and stick give how far they're pressed.
                throttle = Keybinds.Axis(GameAction.Accelerate);
                brake = Keybinds.Axis(GameAction.BrakeReverse);
                steer = Keybinds.Axis(GameAction.SteerRight) - Keybinds.Axis(GameAction.SteerLeft);
                steer = Mathf.Sign(steer) * Mathf.Pow(Mathf.Abs(steer), 1.35f);   // gentle near the middle (keys stay ±1)
                hand = Keybinds.Held(GameAction.Handbrake);
                horn = Keybinds.Held(GameAction.Horn);
                exit = Keybinds.Down(GameAction.ExitVehicle) && Time.frameCount != _enteredFrame;
                if (Keybinds.Down(GameAction.CarCamera)) { _camMode = (_camMode + 1) % 3; _camInit = false; }
                if (Keybinds.Down(GameAction.Headlights)) v.SetLights(!v.LightsOn);
                if (Keybinds.Down(GameAction.FlipCar))
                {
                    // On its roof or side and stopped: back onto its wheels (not mid-roll).
                    if (phys.CanFlip) phys.Flip();
                    else if (!phys.Overturned && CarDamage.IsBroken(v)) CarDamage.BrokenInteract?.Invoke(v);   // broken down: call a tow truck
                }
            }
            var mouse = Mouse.current;
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked && !CityPlayerController.UIWantsCursor)
            {
                var d = mouse.delta.ReadValue() * 0.12f * CityPlayerController.LookSensitivityScale;
                if (d.sqrMagnitude > 0.01f) _orbitIdle = 0f;
                _orbitYaw += d.x;
                _orbitPitch = Mathf.Clamp(_orbitPitch - d.y * (CityPlayerController.InvertLookY ? -1f : 1f), -25f, 50f);
            }
            if (Cursor.lockState == CursorLockMode.Locked && !CityPlayerController.UIWantsCursor)
            {
                var d = PadOrbit(1f);
                _orbitYaw += d.x;
                _orbitPitch = Mathf.Clamp(_orbitPitch - d.y, -25f, 50f);
            }
#endif
            if (CityPlayerController.UIWantsCursor) { throttle = 0f; brake = 0.5f; steer = 0f; }
            if (scriptedInput) throttle = phys.throttle;
            else
            {
                // Keys are on / off: feed the pedals in over a fraction of a second, the way a foot does, instead of
                // slamming full power or full brakes on in one frame (that jolted the car and the camera).
                float dt = Time.deltaTime;
                _throttleIn = Mathf.MoveTowards(_throttleIn, throttle, dt * (throttle > _throttleIn ? 4.5f : 8f));
                _brakeIn = Mathf.MoveTowards(_brakeIn, brake, dt * (brake > _brakeIn ? 6f : 10f));
                phys.throttle = _throttleIn;
                phys.brake = _brakeIn;
                phys.steer = steer;
                phys.handbrake = hand;
            }
            v.Driven = true;
            // (A car left on its roof stays there until you flip it: the HUD says which key.)

            if (_engine != null)
            {
                // Same gears / revs as the dashboard.
                float k = Mathf.Clamp01(Mathf.Abs(phys.ForwardSpeed) / 35f);
                // A motorbike's smaller engine sings higher.
                float bikePitch = v.Model != null && v.Model.twoWheeler ? 1.45f : 1f;
                // A wrecked engine coughs (critical) or is dead (broken down: only the tyres rolling are heard).
                var dmg = CarDamage.Peek(v);
                var cond = dmg != null ? dmg.State : CarDamage.Condition.Fine;
                float rough = cond == CarDamage.Condition.Broken ? 0.1f : dmg != null && dmg.Sputtering ? 0.35f : 1f;
                float sag = cond == CarDamage.Condition.Broken ? 0.45f : cond == CarDamage.Condition.Critical ? 0.85f : 1f;
                _engine.pitch = Mathf.Lerp(_engine.pitch, (0.5f + phys.Rpm01 * 1.05f + k * 0.12f + throttle * 0.06f) * bikePitch * sag, Time.deltaTime * 8f);
                _engine.volume = Mathf.Lerp(_engine.volume, (0.12f + throttle * 0.16f + k * 0.08f) * rough, Time.deltaTime * (rough < 1f ? 14f : 4f));
            }
            if (_horn != null)
            {
                if (horn && !_horn.isPlaying) _horn.Play();
                else if (!horn && _horn.isPlaying) _horn.Stop();
            }
            if (exit) Exit(true);
        }

        void PassengerUpdate(CityVehicle v)
        {
            if (v.State == CityVehicle.Mode.Traffic) { Exit(false); return; }
#if ENABLE_INPUT_SYSTEM
            var kb = CityPlayerController.UIWantsKeyboard ? null : Keyboard.current;
            if (kb != null && Time.timeScale > 0f)
            {
                if (Keybinds.Down(GameAction.CarCamera)) { _camMode = (_camMode + 1) % 3; _camInit = false; }
                if (Keybinds.Down(GameAction.TakeWheel) && v.DriverId == 255 && !v.RequestPending) CityVehicles.RequestWheel(v);
                if (Keybinds.Down(GameAction.ExitVehicle) && Time.frameCount != _enteredFrame) { Exit(true); return; }
            }
            var mouse = Mouse.current;
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked && !CityPlayerController.UIWantsCursor)
            {
                float zoom = _pc != null ? Mathf.Max(0.01f, _pc.lookZoomScale) : 1f;
                var d = mouse.delta.ReadValue() * 0.12f * CityPlayerController.LookSensitivityScale * zoom;
                if (d.sqrMagnitude > 0.01f) _orbitIdle = 0f;
                _orbitYaw += d.x;
                _orbitPitch -= d.y * (CityPlayerController.InvertLookY ? -1f : 1f);
            }
            if (Cursor.lockState == CursorLockMode.Locked && !CityPlayerController.UIWantsCursor)
            {
                var d = PadOrbit(_pc != null ? Mathf.Max(0.01f, _pc.lookZoomScale) : 1f);
                _orbitYaw += d.x;
                _orbitPitch -= d.y;
            }
#endif
            // Weapon out: look (and shoot) all round from the seat; otherwise the usual limits.
            bool armed = Armed;
            if (armed)
            {
                _orbitYaw = Mathf.Clamp(Mathf.DeltaAngle(0f, _orbitYaw), -170f, 170f);
                _orbitPitch = Mathf.Clamp(_orbitPitch, -70f, 70f);
            }
            else _orbitPitch = Mathf.Clamp(_orbitPitch, -25f, 50f);
            if (armed != _wasArmed) { _camInit = false; _wasArmed = armed; }
        }

        /// <summary>Right stick camera this frame, in degrees (x yaw, y pitch up; invert applied).</summary>
        Vector2 PadOrbit(float zoom)
        {
            var pl = Keybinds.PadLook;
            if (pl.sqrMagnitude < 1e-6f) return Vector2.zero;
            _orbitIdle = 0f;
            float k = Mathf.Max(0.05f, Keybinds.PadLookSensitivity) * zoom * Time.deltaTime;
            return new Vector2(pl.x * 170f * k, pl.y * 115f * k * (Keybinds.PadInvertY ? -1f : 1f));
        }

        void RestoreAfterLost()
        {
            Seat = 0;
            _entry = null;
            if (_cc != null) _cc.enabled = true;
            if (_interactor != null) _interactor.enabled = true;
            var cam = _pc != null ? _pc.playerCamera : null;
            if (cam != null) { cam.transform.localPosition = _camLocalPos; cam.transform.localRotation = Quaternion.identity; }
            VehicleChanged?.Invoke(null);
        }

        void LateUpdate()
        {
            if (!InVehicle || Vehicle == null) return;
            var v = Vehicle;
            if (_entry != null) { EntryLateUpdate(v); return; }
            var t = v.transform;
            var m = v.Model;
            // Ride along: the player stands in their seat (others see us there; bounties chase the car).
            var seatOffset = m.seats != null && Seat < m.seats.Length ? m.seats[Seat] - m.seats[0] : Vector3.zero;
            var seatEye = m.driverEye + seatOffset;
            transform.SetPositionAndRotation(t.TransformPoint(new Vector3(seatEye.x, 0.25f, seatEye.z)), Quaternion.Euler(0f, t.eulerAngles.y, 0f));
            var cam = _pc != null ? _pc.playerCamera : null;
            if (cam == null) return;
            CarCamera(v, out var pos, out var rot);
            ApplyJolt(ref pos, ref rot);
            cam.transform.SetPositionAndRotation(pos, rot);
        }

        /// <summary>
        /// Boarding: the body walks the entry (others see us there), and the camera swings out of the eyes into a
        /// shot over the shoulder at the driver's door, then settles behind the car as the door slams.
        /// </summary>
        void EntryLateUpdate(CityVehicle v)
        {
            float t = _entry.T;
            var pose = _entry.PlayerPose(t);
            transform.SetPositionAndRotation(pose.position + Vector3.up * 0.02f, Quaternion.Euler(0f, pose.rotation.eulerAngles.y, 0f));
            var cam = _pc != null ? _pc.playerCamera : null;
            if (cam == null) return;
            _entry.Camera(out var cp, out var look);
            var cr = Quaternion.LookRotation(look - cp, Vector3.up);
            float kin = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.6f));
            var pos = Vector3.Lerp(_entryCamPos, cp, kin);
            var rot = Quaternion.Slerp(_entryCamRot, cr, kin);
            float kout = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_entry.End - 0.6f, _entry.End, t));
            if (kout > 0f)
            {
                CarCamera(v, out var cpos, out var crot);
                pos = Vector3.Lerp(pos, cpos, kout);
                rot = Quaternion.Slerp(rot, crot, kout);
            }
            cam.transform.SetPositionAndRotation(pos, rot);
        }

        /// <summary>Where the camera goes in the car this frame (seat view, chase or far chase; armed passengers look round).</summary>
        void CarCamera(CityVehicle v, out Vector3 camPos, out Quaternion camRot)
        {
            var t = v.transform;
            var m = v.Model;
            var seatOffset = m.seats != null && Seat < m.seats.Length ? m.seats[Seat] - m.seats[0] : Vector3.zero;
            var seatEye = m.driverEye + seatOffset;

            if (Armed)
            {
                // Riding along with a weapon: first person from the seat, free look, no drifting back to centre.
                camPos = t.TransformPoint(seatEye + new Vector3(0f, 0.02f, 0.02f));
                var flatYaw = Quaternion.Euler(0f, t.eulerAngles.y, 0f);
                camRot = flatYaw * Quaternion.Euler(_orbitPitch, _orbitYaw, 0f);
                return;
            }

            float dt = Time.deltaTime;
            if (_camMode == 2)
            {
                // On a motorbike the eyes lean with the bike (its lean frame).
                var frame = v.RideFrame;
                camPos = frame.TransformPoint(seatEye + new Vector3(m.twoWheeler ? 0f : 0.06f, 0.02f, 0.05f));
                // Your neck soaks up some of the body's pitch and roll over bumps (the horizon doesn't shake with
                // every ripple of the suspension), but the view still leans into hard turns and hills.
                var body = frame.rotation;
                var flat = Vector3.ProjectOnPlane(t.forward, Vector3.up);
                var target = flat.sqrMagnitude > 1e-3f ? Quaternion.Slerp(body, Quaternion.LookRotation(flat, Vector3.up), 0.45f) : body;
                if (!_camInit) { _seatRot = target; _camInit = true; }
                _seatRot = Quaternion.Slerp(_seatRot, target, 1f - Mathf.Exp(-dt * 18f));
                // Keep the heading exactly the car's (only pitch / roll are eased).
                var head = Vector3.ProjectOnPlane(t.forward, _seatRot * Vector3.up);
                if (head.sqrMagnitude > 1e-4f) _seatRot = Quaternion.LookRotation(head.normalized, _seatRot * Vector3.up);
                camRot = _seatRot * Quaternion.Euler(4f + _orbitPitch * 0.6f, Mathf.Clamp(_orbitYaw, -110f, 110f), 0f);
                _orbitIdle += dt;
                if (_orbitIdle > 1.2f) { _orbitYaw = Mathf.Lerp(_orbitYaw, 0f, dt * 3f); _orbitPitch = Mathf.Lerp(_orbitPitch, 0f, dt * 3f); }
                return;
            }

            // Chase cameras: a camera on a soft spring behind the car. It turns with the car a fraction of a second
            // late (and leans towards where the car is actually going in a slide), soaks up the suspension's bounce,
            // backs off a little at speed, and slides in smoothly when a wall gets between it and the car.
            var vel = v.Velocity;
            float speed = new Vector3(vel.x, 0f, vel.z).magnitude;
            float baseDist = (_camMode == 0 ? 6.2f : 9.5f) + m.length * 0.25f;
            float dist = baseDist + Mathf.Clamp((speed - 8f) * 0.045f, 0f, 1.3f);
            float height = _camMode == 0 ? 1.9f : 2.8f;
            // The car's heading from its nose (not Euler angles: those flip by 180 degrees when a rolling car's nose
            // passes straight up or down).
            var flatFwd = Vector3.ProjectOnPlane(t.forward, Vector3.up);
            float carYaw = flatFwd.sqrMagnitude > 0.04f ? Mathf.Atan2(flatFwd.x, flatFwd.z) * Mathf.Rad2Deg : _camYaw;
            float fwdSpeed = v.Physics != null ? v.Physics.ForwardSpeed : Vector3.Dot(vel, t.forward);
            float targetYaw = carYaw;
            bool tumbling = v.Physics != null && v.Physics.enabled && v.Physics.Tumbling;
            if (tumbling)
            {
                // Rolling over: watch it go from behind its path (following the spinning body would whirl the
                // camera round); once it's slowed right down, hold where we are.
                // (Slow bounces swing the velocity about: only a real slide moves the camera.)
                targetYaw = speed > 5f ? Mathf.Atan2(vel.x, vel.z) * Mathf.Rad2Deg : _camYaw;
            }
            else if (fwdSpeed > 4f && speed > 0.1f)
            {
                // In a drift, look partly along the way the car is travelling.
                float travelYaw = Mathf.Atan2(vel.x, vel.z) * Mathf.Rad2Deg;
                targetYaw = carYaw + Mathf.DeltaAngle(carYaw, travelYaw) * Mathf.Clamp01((fwdSpeed - 4f) / 10f) * 0.35f;
            }
            // Over the car's footprint on the road (on its side or roof the car's origin is up in the air: use the
            // body's middle instead).
            var basePos = t.position;
            if (t.up.y < 0.7f && v.Body != null)
            {
                var mid = v.Body.worldCenterOfMass;
                basePos = new Vector3(mid.x, Mathf.Min(t.position.y, mid.y - 0.45f), mid.z);
            }
            var pivotRaw = basePos + Vector3.up * (m.height * 0.75f + 0.25f);
            if (!_camInit)
            {
                _camYaw = targetYaw;
                _camYawVel = 0f;
                _camDist = _camDistWant = dist;
                _camDistVel = 0f;
                _pivotY = pivotRaw.y;
                _pivotYVel = 0f;
                _camBlock = 1f;
                _camBlockVel = 0f;
                _camInit = true;
            }
            if (dt > 0f)
            {
                float lag = tumbling ? 0.6f : Mathf.Lerp(0.34f, 0.16f, Mathf.Clamp01(speed / 28f));
                _camYaw = Mathf.SmoothDampAngle(_camYaw, targetYaw, ref _camYawVel, lag, tumbling ? 240f : 720f, dt);
                _camDistWant = Mathf.SmoothDamp(_camDistWant, dist, ref _camDistVel, 0.6f, 20f, dt);
                // Vertical: soak up the suspension's bounce, follow hills and drops.
                _pivotY = Mathf.SmoothDamp(_pivotY, pivotRaw.y, ref _pivotYVel, 0.11f, 60f, dt);
                if (Mathf.Abs(_pivotY - pivotRaw.y) > 2.5f) _pivotY = pivotRaw.y + Mathf.Sign(_pivotY - pivotRaw.y) * 2.5f;
            }
            _orbitIdle += dt;
            if (_orbitIdle > 1.6f)
            {
                _orbitYaw = Mathf.LerpAngle(_orbitYaw, 0f, dt * 2.5f);
                _orbitPitch = Mathf.Lerp(_orbitPitch, 0f, dt * 2.5f);
            }
            float yaw = _camYaw + _orbitYaw;
            float pitch = 9f + _orbitPitch;
            var pivot = new Vector3(pivotRaw.x, _pivotY, pivotRaw.z);
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            var desired = pivot - rot * Vector3.forward * _camDistWant + Vector3.up * (height - 1.2f);
            var dir = desired - pivot;
            float want = dir.magnitude;
            var dirN = dir / Mathf.Max(want, 0.001f);

            // Don't go through walls, but don't jump in for every lamp post, sign or tree trunk that flicks past
            // either: five rays (centre and a cross 0.45 m out) and only a solid blocker (most of them hit) counts.
            float blocked = CameraBlocked(v, pivot, dirN, rot, want);
            float frac = blocked / Mathf.Max(want, 0.001f);
            if (dt > 0f)
                _camBlock = frac < _camBlock ? Mathf.SmoothDamp(_camBlock, frac, ref _camBlockVel, 0.05f, 100f, dt)
                                             : Mathf.SmoothDamp(_camBlock, frac, ref _camBlockVel, 0.45f, 100f, dt);
            _camBlock = Mathf.Min(_camBlock, Mathf.Max(frac, 0.06f) + 0.04f);   // never sit inside a wall
            _camDist = want * Mathf.Clamp(_camBlock, 0.06f, 1f);
            camPos = pivot + dirN * _camDist;
            camRot = Quaternion.LookRotation(pivot + Vector3.up * 0.2f - camPos, Vector3.up);
        }

        static readonly RaycastHit[] CamHits = new RaycastHit[16];

        /// <summary>
        /// How far the chase camera can go out along <paramref name="dir"/> from the pivot before something solid
        /// (a wall, not a pole) is in the way.
        /// </summary>
        float CameraBlocked(CityVehicle v, Vector3 pivot, Vector3 dir, Quaternion rot, float want)
        {
            var right = rot * Vector3.right;
            var up = rot * Vector3.up;
            const float spread = 0.45f;
            var d = CamRay;
            for (int k = 0; k < 5; k++)
            {
                var off = k == 1 ? right * spread : k == 2 ? -right * spread : k == 3 ? up * spread * 0.8f : k == 4 ? -up * spread * 0.8f : Vector3.zero;
                var from = pivot + off * 0.25f;          // fan out from near the car...
                var to = pivot + dir * want + off;       // ...to a cross around the camera
                var seg = to - from;
                float len = seg.magnitude;
                d[k] = want;
                if (len < 0.01f) continue;
                int n = Physics.RaycastNonAlloc(from, seg / len, CamHits, len, CameraMask, QueryTriggerInteraction.Ignore);
                float best = len;
                for (int i = 0; i < n; i++)
                {
                    var c = CamHits[i].collider;
                    if (c == null || c.attachedRigidbody == v.Body || c.transform.IsChildOf(transform)) continue;
                    if (c.GetComponentInParent<CityVehicle>() != null) continue;   // other cars drive through the shot
                    if (CamHits[i].distance < best) best = CamHits[i].distance;
                }
                d[k] = best / len * want;
            }
            // Sort the five and take the middle one: a pole blocks one or two rays, a wall all of them.
            for (int i = 1; i < 5; i++)
                for (int j = i; j > 0 && d[j] < d[j - 1]; j--) { float tmp = d[j]; d[j] = d[j - 1]; d[j - 1] = tmp; }
            float median = d[2];
            if (median >= want - 0.01f) return want;
            return Mathf.Max(0.3f, median - 0.25f);   // stop a little short of the wall
        }

        static readonly float[] CamRay = new float[5];

        /// <summary>What the chase camera keeps out of: the world, minus people, bodies and the player.</summary>
        static int CameraMask => Physics.DefaultRaycastLayers & ~(1 << CityLayers.Pedestrian) & ~(1 << CityLayers.Corpse);

        // ================================================================== door sounds

        static AudioClip DoorOpenSound => _doorOpenClip != null ? _doorOpenClip : (_doorOpenClip = MakeDoor(false));
        static AudioClip DoorSlam => _doorSlamClip != null ? _doorSlamClip : (_doorSlamClip = MakeDoor(true));

        static void PlayAt(AudioClip clip, Vector3 at, float volume)
        {
            if (clip == null) return;
            AudioSource.PlayClipAtPoint(clip, at, volume * GameHUD.HUDAudio.Volume);
        }

        /// <summary>A car door: the latch clicking open, or the heavy thump and rattle of a slam.</summary>
        static AudioClip MakeDoor(bool slam)
        {
            const int rate = 44100;
            int n = (int)(rate * (slam ? 0.5f : 0.32f));
            var data = new float[n];
            var rng = new System.Random(slam ? 91 : 37);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                lp = Mathf.Lerp(lp, (float)rng.NextDouble() * 2f - 1f, slam ? 0.12f : 0.35f);
                float s;
                if (slam)
                {
                    float body = Mathf.Sin(2f * Mathf.PI * (78f - t * 50f) * t) * Mathf.Exp(-t * 14f);
                    float panel = Mathf.Sin(2f * Mathf.PI * 230f * t) * Mathf.Exp(-t * 22f) * 0.35f;
                    float latch = lp * Mathf.Exp(-t * 40f) * 0.9f + (t > 0.012f ? Mathf.Sin(2f * Mathf.PI * 1600f * t) * Mathf.Exp(-(t - 0.012f) * 90f) * 0.25f : 0f);
                    s = body * 0.95f + panel + latch;
                }
                else
                {
                    float click = lp * Mathf.Exp(-t * 70f) + (t > 0.05f ? lp * Mathf.Exp(-(t - 0.05f) * 60f) * 0.6f : 0f);
                    float seal = (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-Mathf.Abs(t - 0.14f) * 30f) * 0.18f;
                    s = click * 0.7f + seal + Mathf.Sin(2f * Mathf.PI * 140f * t) * Mathf.Exp(-t * 30f) * 0.2f;
                }
                data[i] = Mathf.Clamp(s * Mathf.Clamp01((n - i) / (rate * 0.01f)), -1f, 1f);
            }
            var clip = AudioClip.Create(slam ? "Car Door Slam" : "Car Door Open", n, 1, rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontSave;
            return clip;
        }

        // ================================================================== sound

        void EnsureAudio(CityVehicle v)
        {
            if (_engineClip == null) _engineClip = MakeEngine();
            if (_hornClip == null) _hornClip = MakeHorn();
            _engine = v.gameObject.AddComponent<AudioSource>();
            _engine.clip = _engineClip;
            _engine.loop = true;
            _engine.spatialBlend = 0.6f;
            _engine.volume = 0.12f;
            _engine.pitch = 0.6f;
            _engine.dopplerLevel = 0f;
            _engine.Play();
            _horn = v.gameObject.AddComponent<AudioSource>();
            _horn.clip = _hornClip;
            _horn.loop = true;
            _horn.spatialBlend = 0.5f;
            _horn.volume = 0.35f;
        }

        static AudioClip MakeEngine()
        {
            const int rate = 22050;
            int n = rate;   // 1 s loop
            var data = new float[n];
            var rng = new System.Random(7);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                // 4-cylinder firing at 50 Hz with harmonics, plus a rough low-passed rumble.
                float f = 50f;
                float s = Mathf.Sin(2f * Mathf.PI * f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.3f +
                          Mathf.Sin(2f * Mathf.PI * f * 3f * t) * 0.12f + Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * 0.5f * t)) * 0.08f;
                lp += ((float)rng.NextDouble() * 2f - 1f - lp) * 0.05f;
                data[i] = (s * 0.7f + lp * 0.6f) * 0.5f;
            }
            var clip = AudioClip.Create("Engine", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip MakeHorn()
        {
            const int rate = 22050;
            int n = rate / 2;
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float a = Mathf.Sin(2f * Mathf.PI * 410f * t), b = Mathf.Sin(2f * Mathf.PI * 510f * t);
                data[i] = Mathf.Clamp((a + b) * 0.9f, -0.6f, 0.6f);
            }
            var clip = AudioClip.Create("Horn", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
