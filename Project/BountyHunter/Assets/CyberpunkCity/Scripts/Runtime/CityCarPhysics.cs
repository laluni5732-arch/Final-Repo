using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// Arcade-realistic car physics on a Rigidbody: four raycast wheels with spring / damper suspension, tyre grip
    /// (slip-based side force and a friction circle), engine with a power curve, brakes, reverse, handbrake,
    /// anti-roll bars, aero drag and a little downforce. Input comes from <see cref="throttle"/>, <see cref="brake"/>,
    /// <see cref="steer"/> and <see cref="handbrake"/> (set by <see cref="CityPlayerDriver"/>; zero = coasting).
    ///
    /// Rollovers: below <see cref="RolloverSpeedMph"/> a stability system keeps the car on its wheels however hard
    /// you turn (it can lean a little, but never tips). Above it the cornering load shifts the weight onto the outside
    /// wheels, acting at the body's real height (<see cref="rollHeightScale"/>): hold a hard turn and the inside
    /// wheels lift, keep holding and it goes over (straighten up or brake in time and it drops back down). Tall SUVs,
    /// pickups and vans tip at a lower load than sedans and coupes. A car sliding sideways fast whose wheels catch a
    /// kerb trips over it. Once it's going over it tumbles freely (<see cref="Tumbling"/>): no aids hold it, every
    /// impact damages the car and hurts the people inside, metal scrapes and the glass goes.
    /// Steering is speed-sensitive (full lock when parking, small angles at speed).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class CityCarPhysics : MonoBehaviour
    {
        /// <summary>
        /// Cars only tip over when turning hard above this speed (miles per hour). Infinity = never.
        /// Set from Options ▸ Gameplay ▸ Rollover Speed.
        /// </summary>
        public static float RolloverSpeedMph = 45f;
        public const float MsToMph = 2.23694f;

        public CityVehicle vehicle;

        [Header("Input (-1..1)")]
        public float throttle;
        public float brake;
        public float steer;
        public bool handbrake;

        [Header("Tuning")]
        public float enginePower = 92000f;      // W  (0-60 mph in about 7 s)
        public float maxDriveForce = 7200f;     // N (all driven wheels)
        public float brakeForce = 15000f;       // N
        public float maxSpeed = 46f;            // m/s (about 103 mph)
        public float maxReverse = 8f;
        [Tooltip("Steering lock at parking speed, degrees.")]
        public float maxSteerLow = 34f;
        [Tooltip("Smallest steering lock at top speed, degrees.")]
        public float maxSteerHigh = 4.5f;
        [Tooltip("How far past the tyres' grip limit full lock steers at speed (1 = exactly at the limit).")]
        public float steerOverGrip = 1.35f;
        public float gripFront = 1.15f, gripRear = 1.2f;
        public float suspensionTravel = 0.2f, suspensionRest = 0.12f;
        public float antiRoll = 16000f;

        [Header("Stability")]
        [Tooltip("Per-car override of the rollover speed in mph (0 = use the game setting).")]
        public float rolloverSpeedOverrideMph;
        [Tooltip("Where the tyre side forces act, from the contact patch (0) up to the centre of mass (1). Higher = less body roll.")]
        [Range(0f, 1f)] public float rollCenter = 0.55f;
        [Tooltip("Body roll the stability system allows before it pushes back, degrees.")]
        public float rollAllowance = 4f;
        [Tooltip("Roll angle the stability system never lets the car pass below the rollover speed, degrees.")]
        public float rollLimit = 10f;
        [Tooltip("Aero drag and downforce relative to a car (a motorbike pushes far less air).")]
        public float aero = 1f;

        [Header("Rollovers (above the rollover speed)")]
        [Tooltip("Height the cornering load acts at, as a share of the roof height. The physics centre of mass is kept low so " +
                 "the car is calm in everything else; this is where the body's weight really sits when it leans. Higher = tips sooner.")]
        public float rollHeightScale = 0.62f;
        [Tooltip("Sideways slide speed (m/s) at which wheels catching a kerb or a low obstacle trip the car over.")]
        public float tripSlideSpeed = 7f;
        [Tooltip("How hard a kerb trips a sliding car (1 = the sliding momentum turned into roll about the kerb edge).")]
        public float tripStrength = 1.4f;
        [Tooltip("Extra car damage per hard impact while tumbling (the roof and pillars crushing), on top of the crash damage.")]
        public float tumbleCrush = 3f;
        [Tooltip("Roll damping on two wheels (1/s): the outside tyres' sidewalls and bump stops soak up the roll, giving a " +
                 "moment to save it. Higher = a longer two-wheel moment.")]
        public float twoWheelHold = 14f;
        [Tooltip("How hard the car slews round as a turn takes it over (yaw, rad/s at 30 m/s): the slide that keeps it rolling.")]
        public float rollSlew = 1.1f;
        [Tooltip("Tumbling: how hard the body digs in sliding across the car (pillars, door edges, glass), turning the slide into roll. " +
                 "Lengthwise it only skids.")]
        public float tumbleDig = 0.65f;

        /// <summary>A car started going over (a rollover or a trip). Raised once per rollover.</summary>
        public static event System.Action<CityCarPhysics> RolledOver;
        /// <summary>A hard impact while tumbling: (car, car damage it did, point). The camera and the people inside feel it.</summary>
        public static event System.Action<CityCarPhysics, float, Vector3> TumbleImpact;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { RolledOver = null; TumbleImpact = null; RolloverSpeedMph = 45f; }

        [Header("Driver aids")]
        [Tooltip("Stability control: how firmly the car is held to the turn the wheel asks for (stops spins). 0 = off.")]
        public float yawControl = 5f;
        [Tooltip("Body slip angle (degrees) the stability control lets the car slide at before it pulls it straight.")]
        public float slipAllowance = 7f;
        [Tooltip("Traction control: the share of a driven tyre's grip the engine may use (the rest is kept for cornering).")]
        [Range(0.3f, 1f)] public float tractionLimit = 0.8f;

        /// <summary>A motorbike: rear-wheel drive, held upright (the lean is drawn by the vehicle), never rolls.</summary>
        bool TwoWheeler => vehicle != null && vehicle.Model != null && vehicle.Model.twoWheeler;

        /// <summary>
        /// Sets this body's base numbers from its model (once, when the physics is added): a motorbike's forces scale
        /// with its mass, it can't roll over and it leans visually instead. Owned cars are then tuned on top
        /// (CarCatalog.Tune), from the same scaled base.
        /// </summary>
        public void ApplyModel(CityCarFactory.Model m)
        {
            if (m == null) return;
            enginePower *= m.driveScale;
            maxDriveForce *= m.driveScale;
            brakeForce *= m.driveScale;
            maxSpeed *= m.speedScale;
            aero = m.aero;
            if (!m.twoWheeler) return;
            antiRoll *= m.driveScale;
            rolloverSpeedOverrideMph = 100000f;
            rollCenter = 1f;
            rollAllowance = 0.5f;
            rollLimit = 3f;
            // A short wheelbase turns far quicker for the same steering angle than a car: less lock, steering that
            // stays at the tyres' grip (not past it) at speed, a firmer stability control and a traction limit that
            // keeps the single rear tyre gripping sideways under full power (it used to spin the bike round).
            maxSteerLow = 22f;
            maxSteerHigh = 2.2f;
            steerOverGrip = 1f;
            yawControl = 8f;
            slipAllowance = 4f;
            tractionLimit = 0.62f;
        }

        public float ForwardSpeed { get; private set; }
        public float SteerAngle { get; private set; }
        public bool Grounded { get; private set; }
        public float UpsideDownTime { get; private set; }

        /// <summary>Rollover speed in m/s for this car (infinity = never).</summary>
        public float RolloverSpeed => (rolloverSpeedOverrideMph > 0f ? rolloverSpeedOverrideMph : RolloverSpeedMph) / MsToMph;
        /// <summary>Body roll relative to the road, degrees (positive = leaning right side up).</summary>
        public float RollAngle { get; private set; }
        /// <summary>0..1: the stability system's grip on the body (1 below the rollover speed, 0 well above).</summary>
        public float Stability { get; private set; } = 1f;
        /// <summary>0..1: how close a hard turn is to rolling the car (only above the rollover speed).</summary>
        public float RolloverRisk { get; private set; }
        /// <summary>Sideways and forward acceleration in g (smoothed, for the dashboard).</summary>
        public float LateralG { get; private set; }
        public float LongitudinalG { get; private set; }
        /// <summary>Automatic gearbox: -1 reverse, 0 neutral, 1..6 forward.</summary>
        public int Gear { get; private set; }
        /// <summary>Engine revs, 0 (idle) .. 1 (redline).</summary>
        public float Rpm01 { get; private set; } = 0.1f;
        /// <summary>Engine revs per minute (dashboard).</summary>
        public float Rpm => Mathf.Lerp(800f, 7200f, Rpm01);

        /// <summary>Going over: rolling / tumbling freely until it comes to rest (no stability aids meanwhile).</summary>
        public bool Tumbling { get; private set; }
        /// <summary>Up on two wheels in a hard turn (the inside wheels off the road).</summary>
        public bool TwoWheeling { get; private set; }
        /// <summary>Cornering load (in g) that lifts the inside wheels of this car above the rollover speed.</summary>
        public float CriticalLateralG { get; private set; } = 1f;
        /// <summary>Angle between the car's up and the sky, degrees (0 on its wheels, 90 on its side, 180 on its roof).</summary>
        public float Tilt => Vector3.Angle(transform.up, Vector3.up);
        /// <summary>On its side or roof.</summary>
        public bool Overturned => Vector3.Dot(transform.up, Vector3.up) < 0.5f;
        /// <summary>Overturned and (nearly) stopped: the flip key can put it back on its wheels.</summary>
        public bool CanFlip => Overturned && (_rb == null || _rb.linearVelocity.sqrMagnitude < 9f) && !TwoWheeler;
        /// <summary>How many times this car has gone over.</summary>
        public int Rollovers { get; private set; }
        /// <summary>Degrees the body rolled in the last (or current) rollover (360 = one full roll).</summary>
        public float LastRollDegrees { get; private set; }
        /// <summary>Car damage taken in the last (or current) rollover.</summary>
        public float LastRollDamage { get; private set; }
        /// <summary>What started the last rollover: "turn" or "trip".</summary>
        public string LastRollCause { get; private set; } = "";

        Rigidbody _rb;
        readonly float[] _comp = new float[4], _lastComp = new float[4], _springF = new float[4];
        readonly bool[] _hit = new bool[4], _wasHit = new bool[4];
        // Rollovers: the tumble's clock, how long it's been at rest / back on its wheels, the trip cooldown, glass.
        float _tumbleT, _restT, _wheelsT, _tripCool, _impactCool, _sparkT, _scrapeContact;
        bool _glassGone;
        AudioSource _scrape;
        static PhysicsMaterial _bodyMat;
        readonly RaycastHit[] _hits = new RaycastHit[8];
        // Wheel visuals: physics works out where each wheel should sit (50 times a second); they're moved and
        // spun every rendered frame (Update), so they don't step at the physics rate on a fast screen.
        readonly float[] _wheelTarget = new float[4], _wheelShown = new float[4];
        bool _wheelsKnown;
        float _steerSmoothed, _k, _c, _shiftT;
        Vector3 _lastVel;
        bool _haveLastVel;
        // Velocity before this physics step (a knocked-over lamp post gives most of it back), and the car's damage.
        Vector3 _preVel, _preAng;
        CarDamage _damage;

        // Top of each gear, m/s (1st .. 6th).
        static readonly float[] GearTop = { 0f, 8f, 14.5f, 21f, 28.5f, 37f, 50f };
        const float ShiftTime = 0.22f;

        public void ResetInputs() { throttle = brake = steer = 0f; handbrake = false; }

        void Awake() => _rb = GetComponent<Rigidbody>();

        void OnEnable()
        {
            if (_rb == null) _rb = GetComponent<Rigidbody>();
            for (int i = 0; i < 4; i++) { _comp[i] = _lastComp[i] = 0f; _wasHit[i] = false; }
            _haveLastVel = false;
            _wheelsKnown = false;
            Gear = 0;
            EndTumble();
            _bodyMatSet = false;
        }

        bool _bodyMatSet;

        /// <summary>
        /// Steel on tarmac for the body's colliders: grips enough to roll the car over its edges instead of sliding
        /// along like a puck, with a little bounce when it lands.
        /// </summary>
        void EnsureBodyMaterial()
        {
            _bodyMatSet = true;
            if (_bodyMat == null)
                _bodyMat = new PhysicsMaterial("Car Body")
                {
                    dynamicFriction = 0.55f, staticFriction = 0.7f, bounciness = 0.12f,
                    frictionCombine = PhysicsMaterialCombine.Average, bounceCombine = PhysicsMaterialCombine.Maximum,
                    hideFlags = HideFlags.DontSave,
                };
            if (vehicle != null && vehicle.Colliders != null)
                foreach (var c in vehicle.Colliders)
                    if (c != null && c.sharedMaterial == null) c.sharedMaterial = _bodyMat;
        }

        void OnDisable()
        {
            EndTumble();
            if (_scrape != null) _scrape.Stop();
        }

        /// <summary>Wheel visuals, once per rendered frame: spin, steer and suspension height.</summary>
        void Update()
        {
            if (Tumbling || _scrape != null) UpdateScrape(Time.deltaTime);
            if (vehicle == null || vehicle.Model == null || _rb == null || _rb.isKinematic || !_wheelsKnown) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            // Follow the physics heights quickly but without the 50 Hz staircase (kerbs still look sharp).
            float k = 1f - Mathf.Exp(-dt * 30f);
            for (int i = 0; i < 4; i++)
            {
                _wheelShown[i] = Mathf.Lerp(_wheelShown[i], _wheelTarget[i], k);
                vehicle.SetWheelHeight(i, _wheelShown[i]);
            }
            vehicle.AnimateWheels(ForwardSpeed, SteerAngle, dt);
        }

        void WheelAt(int i, float localY)
        {
            _wheelTarget[i] = localY;
            if (!_wheelsKnown) _wheelShown[i] = localY;
        }

        void FixedUpdate()
        {
            if (vehicle == null || vehicle.Model == null || _rb == null || _rb.isKinematic) return;
            if (!_bodyMatSet) EnsureBodyMaterial();
            _preVel = _rb.linearVelocity;
            _preAng = _rb.angularVelocity;
            if (Time.time <= _crashUntil) CrashFollowUp();
            var m = vehicle.Model;
            float dt = Time.fixedDeltaTime;
            float mass = _rb.mass;
            // A damaged engine: less power and a lower top speed (none at all once it's broken down).
            if (_damage == null) _damage = CarDamage.Peek(vehicle);
            float powerK = _damage != null ? _damage.PowerFactor : 1f;
            float topK = _damage != null ? _damage.TopSpeedFactor : 1f;
            float g = -Physics.gravity.y;
            float corner = mass * g * 0.25f;
            // Spring sits ~40% compressed at rest; damping ~0.4 of critical.
            _k = corner / (suspensionTravel * 0.42f);
            _c = 2f * 0.4f * Mathf.Sqrt(_k * mass * 0.25f);

            var fwd = transform.forward;
            var up = transform.up;
            var right = transform.right;
            var vel = _rb.linearVelocity;
            ForwardSpeed = Vector3.Dot(vel, fwd);
            float speed = vel.magnitude;
            float vAbs = Mathf.Abs(ForwardSpeed);

            // Stability: full below the rollover speed, fading out just above it.
            float rollSpeed = RolloverSpeed;
            Stability = float.IsInfinity(rollSpeed) ? 1f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(rollSpeed - 0.5f, rollSpeed + 2f, speed));
            // Going over: nothing holds it any more, however much speed the tumble scrubs off.
            if (Tumbling) Stability = 0f;

            // Steering: quick at parking speed; at speed, about as much as the tyres can actually use.
            float wb = Mathf.Max(1.5f, m.wheelBase);
            float gripAngle = Mathf.Atan(wb * gripFront * g / Mathf.Max(vAbs * vAbs, 0.01f)) * Mathf.Rad2Deg;
            float maxSteer = Mathf.Clamp(gripAngle * steerOverGrip + 2.5f, maxSteerHigh, maxSteerLow);
            // The wheel winds on more slowly the faster you go (a tap of a key is a small correction at speed, not a
            // swerve) and always comes back to the centre quickly, including when you steer the other way.
            float steerIn = Mathf.Clamp(steer, -1f, 1f);
            bool toCentre = Mathf.Abs(steerIn) < 0.01f || Mathf.Sign(steerIn) != Mathf.Sign(_steerSmoothed) && Mathf.Abs(_steerSmoothed) > 0.02f;
            float speed01 = Mathf.Clamp01(vAbs / 30f);
            float rate = toCentre ? (TwoWheeler ? 5f : 4.5f) : TwoWheeler ? Mathf.Lerp(2.8f, 1.1f, speed01) : Mathf.Lerp(3.2f, 1.5f, speed01);
            _steerSmoothed = Mathf.MoveTowards(_steerSmoothed, steerIn, dt * rate);
            SteerAngle = _steerSmoothed * maxSteer;

            // Throttle / brake / reverse.
            float drive = 0f, brakeAmt = Mathf.Clamp01(brake);
            if (throttle > 0.01f)
            {
                if (ForwardSpeed < -0.5f) brakeAmt = Mathf.Max(brakeAmt, throttle);            // rolling back: brake first
                else drive = throttle;
            }
            if (brake > 0.01f && ForwardSpeed < 0.6f && throttle <= 0.01f) { drive = -brake; brakeAmt = 0f; }   // reverse
            float driveForce = 0f;
            if (drive > 0f)
            {
                float powerLimited = enginePower * powerK / Mathf.Max(4f, vAbs);
                driveForce = Mathf.Min(maxDriveForce * powerK, powerLimited) * drive;
                // Ease off near the top speed instead of cutting the power dead (that surged and stuttered).
                driveForce *= Mathf.Clamp01((maxSpeed * topK - ForwardSpeed) / 3f);
                // A soft torque dip while changing gear (a smooth curve: a hard 45% cut was a jolt every shift).
                if (_shiftT > 0f) driveForce *= 1f - 0.22f * Mathf.Sin(Mathf.Clamp01(_shiftT / ShiftTime) * Mathf.PI);
            }
            else if (drive < 0f)
            {
                driveForce = maxDriveForce * 0.55f * drive * Mathf.Min(1f, powerK * 1.3f);
                if (ForwardSpeed < -maxReverse) driveForce = 0f;
            }

            bool bike = TwoWheeler;
            float coast = bike ? 18f * mass / 1450f : 18f;
            int grounded = 0;
            var groundUp = Vector3.zero;
            var com = _rb.worldCenterOfMass;
            float latForce = 0f;
            // Sliding sideways (body frame, + = towards the right): fast enough, a kerb under the leading wheels trips it.
            float slideVel = Vector3.Dot(vel, right);
            int tripSide = 0;
            for (int i = 0; i < 4; i++)
            {
                var wp = m.WheelPosition(i);
                var top = transform.TransformPoint(new Vector3(wp.x, wp.y + suspensionRest, wp.z));
                float rayLen = suspensionRest + suspensionTravel + m.wheelRadius;
                bool wasHit = _wasHit[i];
                _hit[i] = _wasHit[i] = CastWheel(top, -up, rayLen, out var hit);
                _springF[i] = 0f;
                if (!_hit[i])
                {
                    _comp[i] = 0f;
                    WheelAt(i, Mathf.Lerp(transform.InverseTransformPoint(top).y - suspensionRest - suspensionTravel, wp.y, 0.3f));
                    continue;
                }
                grounded++;
                groundUp += hit.normal;
                float compression = Mathf.Clamp(rayLen - hit.distance, 0f, suspensionTravel + suspensionRest);
                _lastComp[i] = _comp[i];
                _comp[i] = compression;
                // A step up under a wheel on the side the car is sliding towards: the tyre's caught a kerb.
                if (wasHit && compression - _lastComp[i] > 0.08f && Mathf.Abs(slideVel) > tripSlideSpeed && Mathf.Sign(wp.x) == Mathf.Sign(slideVel))
                    tripSide = slideVel > 0f ? 1 : -1;
                // Tumbling on its side or roof: a wheel touching the road isn't standing on its tread (no grip, just
                // the tyre bouncing off).
                bool onTread = !Tumbling || Vector3.Dot(up, hit.normal) > 0.75f;
                // The ray jumping between surfaces (kerb edges, seams between road pieces) makes the compression
                // speed spike for one step; the damper then kicked the body. Real dampers can't move that fast.
                float compVel = Mathf.Clamp((_comp[i] - _lastComp[i]) / dt, -2.5f, 2.5f);
                float spring = Mathf.Max(0f, _k * compression + _c * compVel);
                // Bump stop: stiff once the travel is used up.
                if (compression > suspensionTravel) spring += (compression - suspensionTravel) * _k * 6f;
                WheelAt(i, transform.InverseTransformPoint(hit.point).y + m.wheelRadius);

                bool front = i < 2;
                var wheelFwd = front ? Quaternion.AngleAxis(SteerAngle, up) * fwd : fwd;
                wheelFwd = Vector3.ProjectOnPlane(wheelFwd, hit.normal).normalized;
                var wheelRight = Vector3.Cross(hit.normal, wheelFwd).normalized;
                var pv = _rb.GetPointVelocity(hit.point);
                float vLong = Vector3.Dot(pv, wheelFwd), vLat = Vector3.Dot(pv, wheelRight);
                // Grip follows the static share of the weight more than the damper's spikes (kerbs, bumps).
                float load = Mathf.Min(Mathf.Max(0f, spring), corner * 2.6f);
                float mu = front ? gripFront : gripRear;
                if (!front && handbrake) mu *= 0.45f;

                // Side force from the slip angle, saturating past ~8 degrees.
                float slip = Mathf.Atan2(vLat, Mathf.Abs(vLong) + 0.6f);
                float fLat = -Mathf.Clamp(slip / 0.14f, -1f, 1f) * mu * load;
                // Near walking pace, kill sideways creep (blended in, not switched: the switch at 1.5 m/s was a
                // little lurch every time you pulled away or came to a stop).
                float creep = -vLat * mass * 0.25f / Mathf.Max(dt * 4f, 0.02f) * 0.25f;
                fLat = Mathf.Lerp(creep, fLat, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 2.4f, speed)));

                float maxF = mu * load * 1.05f;
                float fLong = 0f;
                float frontShare = bike ? 0f : 0.35f;   // mostly rear-wheel drive (a bike: all of it)
                float push = driveForce * (front ? frontShare : 1f - frontShare);
                // Traction control: the engine never gets more than its share of what this tyre can grip, so a
                // driven tyre always keeps some grip sideways (flooring it mid-turn used to spin the rear out).
                float pushCap = maxF * tractionLimit;
                if (Mathf.Abs(push) > pushCap) push = Mathf.Sign(push) * pushCap;
                fLong += push;
                float b = brakeAmt * brakeForce * 0.25f * (front ? 1.2f : 0.8f);
                if (!front && handbrake) b += brakeForce * 0.3f;
                if (b > 0f) fLong -= Mathf.Clamp(vLong * mass * 0.25f / Mathf.Max(dt, 0.005f), -b, b);
                // Rolling resistance and engine braking when coasting.
                if (Mathf.Abs(drive) < 0.01f) fLong -= vLong * coast + (Mathf.Abs(vLong) < 0.3f && b == 0f ? vLong * mass * 0.25f : 0f);

                // Friction circle, cornering first (like ABS and traction control): the turn keeps its grip and
                // the throttle / brakes get what's left, never less than a third (you can always slow down). Only
                // the handbrake lets the rear give up its side grip on purpose.
                var f = new Vector2(fLat, fLong);
                if (maxF > 0f && f.magnitude > maxF)
                {
                    if (!front && handbrake) f = f.normalized * maxF;
                    else
                    {
                        f.x = Mathf.Clamp(f.x, -maxF, maxF);
                        float longCap = Mathf.Max(maxF * 0.33f, Mathf.Sqrt(Mathf.Max(0f, maxF * maxF - f.x * f.x)));
                        f.y = Mathf.Clamp(f.y, -longCap, longCap);
                        if (f.magnitude > maxF) f.x = Mathf.Sign(f.x) * Mathf.Sqrt(Mathf.Max(0f, maxF * maxF - f.y * f.y));
                    }
                }

                // The suspension pushes at the contact patch; the tyre forces act part of the way up towards the
                // centre of mass (a raised roll centre), so the body leans in turns without levering itself over.
                // Above the rollover speed they drop to the road and a hard turn can tip the car.
                float h = Vector3.Dot(com - hit.point, up);
                var tyrePoint = hit.point + up * (Mathf.Max(0f, h) * rollCenter * Mathf.Lerp(0.15f, 1f, Stability));
                // Going over, the springs only cushion: a wheel thumping onto a kerb or the road mustn't catapult
                // the body back the way it came (that energy goes into bent suspension).
                if (Tumbling) spring = Mathf.Min(spring, corner * (onTread ? 2f : 1.5f));
                _springF[i] = spring;
                _rb.AddForceAtPosition(hit.normal * spring, hit.point);
                if (!onTread) continue;
                _rb.AddForceAtPosition(wheelRight * f.x + wheelFwd * f.y, tyrePoint);
                latForce += Vector3.Dot(wheelRight * f.x, right);
            }

            // Anti-roll bars: lift the body on the more compressed (outside) side and pull it down on the other.
            // (These are compressions, so the more compressed side gets the upward push. The old version used
            // extension-style signs and pushed the leaning side further down, which tipped cars in every turn.)
            // With one wheel of an axle in the air the bar only holds that wheel up to the body: no push on the road.
            // Above the rollover speed the bar is honest: it can only move load across the axle, never more than the
            // light (inside) wheel still has, so it can't hold the body down past the point the inside wheel lifts.
            float barHonest = 1f - Stability;
            for (int axle = 0; axle < 2; axle++)
            {
                int l = axle * 2, r = axle * 2 + 1;
                if (!_hit[l] || !_hit[r]) continue;
                float diff = (_comp[l] - _comp[r]) * antiRoll;
                if (barHonest > 0f)
                {
                    float light = diff > 0f ? _springF[r] : _springF[l];
                    diff = Mathf.Lerp(diff, Mathf.Sign(diff) * Mathf.Min(Mathf.Abs(diff), light), barHonest);
                }
                _rb.AddForceAtPosition(up * diff, transform.TransformPoint(m.WheelPosition(l)));
                _rb.AddForceAtPosition(-up * diff, transform.TransformPoint(m.WheelPosition(r)));
            }

            Grounded = grounded > 0;
            groundUp = grounded > 0 ? groundUp.normalized : Vector3.up;
            RollAngle = Mathf.Asin(Mathf.Clamp(Vector3.Dot(right, groundUp), -1f, 1f)) * Mathf.Rad2Deg;
            if (!Tumbling) Stabilize(fwd, up, dt, grounded);
            WeightTransfer(fwd, latForce / mass, grounded, g);
            if (tripSide != 0 && !bike) Trip(tripSide, slideVel, right, fwd);
            TrackRollover(fwd, up, speed, grounded, dt);
            if (bike && Vector3.Dot(up, Vector3.up) > 0.2f)
            {
                // The body stays upright on its outriggers (the rider balances it; the lean is drawn).
                float rollRate = Vector3.Dot(_rb.angularVelocity, fwd);
                _rb.AddTorque(fwd * (-(RollAngle * Mathf.Deg2Rad) * 420f - rollRate * 30f), ForceMode.Acceleration);
            }
            if (!Tumbling) StabilityControl(fwd, up, right, vel, wb, g, grounded, dt);

            // Aero drag + downforce.
            _rb.AddForce(-vel * speed * 0.42f * aero);
            if (Grounded && Vector3.Dot(up, Vector3.up) > 0.8f) _rb.AddForce(-up * speed * speed * 1.6f * aero);
            else if (!Grounded && !Tumbling)
            {
                // A little air control keeps jumps from ending on the roof.
                var ang = _rb.angularVelocity;
                _rb.angularVelocity = Vector3.Lerp(ang, Vector3.zero, dt * 0.6f);
            }

            // Dashboard: g-forces, gear and revs.
            if (_haveLastVel)
            {
                var acc = (vel - _lastVel) / dt;
                LateralG = Mathf.Lerp(LateralG, Vector3.Dot(acc, right) / g, dt * 6f);
                LongitudinalG = Mathf.Lerp(LongitudinalG, Vector3.Dot(acc, fwd) / g, dt * 6f);
            }
            _lastVel = vel;
            _haveLastVel = true;
            UpdateGearbox(drive, dt);

            UpsideDownTime = Vector3.Dot(up, Vector3.up) < 0.3f && speed < 3f ? UpsideDownTime + dt : 0f;
            vehicle.Velocity = vel;
            _wheelsKnown = true;   // Update spins / places the wheels every frame
            vehicle.SetBraking(brakeAmt > 0.05f || (handbrake && vAbs > 0.5f) || (vehicle.Driven && vAbs < 0.2f && throttle <= 0.01f));
        }

        /// <summary>
        /// Below the rollover speed: lets the body lean up to <see cref="rollAllowance"/>, pushes back beyond that
        /// and never lets it pass <see cref="rollLimit"/> (kerbs, ramming and hard turns included).
        /// </summary>
        void Stabilize(Vector3 fwd, Vector3 up, float dt, int grounded)
        {
            float s = Stability;
            if (s <= 0.001f || Vector3.Dot(up, Vector3.up) < 0.2f) return;   // already over: nothing to save
            float roll = RollAngle;                                          // + = right side up
            float rollRate = Vector3.Dot(_rb.angularVelocity, fwd);         // rad/s; spinning about +forward lifts the right side
            float rollVel = rollRate * Mathf.Rad2Deg;                        // deg/s, d(roll)/dt
            float excess = Mathf.Sign(roll) * Mathf.Max(0f, Mathf.Abs(roll) - rollAllowance);
            float air = grounded > 0 ? 1f : 0.5f;
            // Spring back towards upright past the allowance, damp the roll rate.
            float alpha = -(excess * Mathf.Deg2Rad * 90f + rollVel * Mathf.Deg2Rad * 7f) * s * air;
            _rb.AddTorque(fwd * alpha, ForceMode.Acceleration);
            // Hard stop: at the limit, cancel any roll that would take it further.
            if (Mathf.Abs(roll) > rollLimit && Mathf.Sign(rollVel) == Mathf.Sign(roll))
                _rb.angularVelocity -= fwd * rollRate * s;
        }

        /// <summary>How fast the stability control wants the car to turn now (rad/s about up, + = right).</summary>
        public float TargetYawRate { get; private set; }
        /// <summary>How fast the car is actually turning (rad/s about up, + = right).</summary>
        public float YawRate { get; private set; }
        /// <summary>Body slip angle, degrees (0 = going where it points).</summary>
        public float SlipAngle { get; private set; }

        /// <summary>
        /// Electronic stability control: holds the car to the turn the steering asks for (the bicycle-model yaw rate,
        /// capped at what the tyres can hold at this speed) and pulls a sideways slide straight. Without it a small
        /// steering input at speed could swing the tail round into a full spin. The handbrake turns it mostly off,
        /// so you can still slide the car on purpose.
        /// </summary>
        void StabilityControl(Vector3 fwd, Vector3 up, Vector3 right, Vector3 vel, float wb, float g, int grounded, float dt)
        {
            YawRate = Vector3.Dot(_rb.angularVelocity, up);
            float vF = Vector3.Dot(vel, fwd), vL = Vector3.Dot(vel, right);
            float vAbs = Mathf.Abs(vF);
            SlipAngle = vAbs > 0.5f || Mathf.Abs(vL) > 0.5f ? Mathf.Atan2(vL, Mathf.Max(vAbs, 0.5f)) * Mathf.Rad2Deg : 0f;
            float target = vF * Mathf.Tan(SteerAngle * Mathf.Deg2Rad) / wb;
            float grip = Mathf.Min(gripFront, gripRear) * g;
            float cap = 0.92f * grip / Mathf.Max(vAbs, 1f);
            TargetYawRate = Mathf.Clamp(target, -cap, cap);
            if (yawControl <= 0f || grounded < 2 || Vector3.Dot(up, Vector3.up) < 0.5f) return;
            // Fades in from walking pace (parking turns stay pure tyre physics).
            float on = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.5f, 5f, vAbs)) * (handbrake ? 0.12f : 1f);
            if (on <= 0.001f) return;
            float err = TargetYawRate - YawRate;
            _rb.AddTorque(up * (err * yawControl * on), ForceMode.Acceleration);

            // Slide: past the allowance, take the sideways speed off (into the direction of travel, so a slide
            // doesn't cost the car its speed the way scrubbing tyres would).
            float slip = Mathf.Abs(SlipAngle);
            if (slip > slipAllowance && vAbs > 3f)
            {
                float k = Mathf.Clamp01((slip - slipAllowance) / 20f) * on;
                float dv = vL * Mathf.Min(1f, k * 6f * dt);
                _rb.AddForce(-right * dv + fwd * (Mathf.Sign(vF) * Mathf.Abs(dv) * 0.6f), ForceMode.VelocityChange);
            }
        }

        // ================================================================== rollovers

        /// <summary>Height above the road the cornering load acts at (the body's real centre of mass), metres.</summary>
        float RollHeight
        {
            get
            {
                var m = vehicle.Model;
                return Mathf.Max(_rb.centerOfMass.y + 0.1f, m.height * rollHeightScale);
            }
        }

        /// <summary>
        /// Above the rollover speed: the cornering load acts at the body's real height (the physics centre of mass is
        /// kept low so nothing else gets tippy), shifting the weight onto the outside wheels. Past the car's limit
        /// (<see cref="CriticalLateralG"/>) the inside wheels lift; keep turning and it goes over. Straighten the
        /// wheel or slow down and the weight comes back: it drops onto four wheels again.
        /// </summary>
        float _lastLatAcc;

        void WeightTransfer(Vector3 fwd, float latAcc, int grounded, float g)
        {
            var m = vehicle.Model;
            float dt = Time.fixedDeltaTime;
            float hEff = RollHeight;
            CriticalLateralG = Mathf.Max(0.2f, m.wheelX / hEff);
            float over = 1f - Stability;
            // Two wheels: one side's wheels both on the road, the other side's both off it, the body leaning.
            bool leftDown = _hit[0] && _hit[2], rightDown = _hit[1] && _hit[3];
            bool leftUp = !_hit[0] && !_hit[2], rightUp = !_hit[1] && !_hit[3];
            float tilt = Tilt;
            TwoWheeling = !TwoWheeler && !Tumbling && ((leftDown && rightUp) || (rightDown && leftUp)) && tilt > 3f && tilt < 75f && _rb.linearVelocity.sqrMagnitude > 9f;

            float ratio = Mathf.Abs(latAcc) / (g * CriticalLateralG);
            float risk = TwoWheeler ? 0f : Mathf.InverseLerp(0.72f, 1f, ratio) * over;
            if (TwoWheeling) risk = Mathf.Max(risk, Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(4f, 35f, tilt)));
            if (Tumbling) risk = 1f;
            RolloverRisk = Mathf.Max(risk, Mathf.MoveTowards(RolloverRisk, risk, dt * 2f));

            _lastLatAcc = latAcc;
            if (TwoWheeling)
            {
                // Balanced on the outside wheels: the tyres' sidewalls and the bump stops soak up the roll, so there's a
                // moment to straighten up or brake before it goes. Past ~55 degrees nothing holds it.
                float hold = twoWheelHold * (1f - Mathf.InverseLerp(30f, 55f, tilt));
                float rr = Vector3.Dot(_rb.angularVelocity, fwd);
                if (hold > 0f) _rb.AddTorque(fwd * (-rr * hold), ForceMode.Acceleration);
            }
            if (TwoWheeler || Tumbling || over <= 0.001f || grounded == 0) return;
            // Tyres pulling the car into the turn (latAcc > 0 = towards the right) act below the body's weight: it
            // leans out, the outside goes down and the inside lifts. The tyre forces already act at the physics
            // centre of mass's height; this is the rest of the lever, up to where the weight really sits.
            float extra = hEff - Mathf.Max(0.05f, _rb.centerOfMass.y);
            _rb.AddTorque(fwd * (latAcc * _rb.mass * extra * over));
        }

        /// <summary>
        /// Sliding sideways fast, the leading wheels catch a kerb (or the body a low obstacle): they stop dead and
        /// the car's sideways momentum carries the body up and over them. <paramref name="side"/>: +1 the right side
        /// caught (sliding right), -1 the left.
        /// </summary>
        void Trip(int side, float slideVel, Vector3 right, Vector3 fwd)
        {
            if (Tumbling || TwoWheeler || Time.time < _tripCool) return;
            if (float.IsInfinity(RolloverSpeed) || _rb.linearVelocity.magnitude < RolloverSpeed) return;
            float vSide = Mathf.Abs(slideVel);
            if (vSide < tripSlideSpeed) return;
            _tripCool = Time.time + 1f;
            var m = vehicle.Model;
            float mass = _rb.mass;
            float hEff = RollHeight;
            // Angular momentum about the kerb edge (~0.2 m up), into the inertia of the body pivoting on it.
            float arm = Mathf.Max(0.2f, hEff - 0.2f);
            float iRoll = mass * (m.width * m.width + m.height * m.height) / 12f;
            float iEdge = iRoll + mass * (hEff * hEff + m.wheelX * m.wheelX);
            float omega = mass * vSide * arm / iEdge * tripStrength;
            // Sliding right, the right wheels catch: the body tips right (the left side lifts) = negative about forward.
            _rb.angularVelocity += fwd * (-side * omega);
            // The kerb takes some of the sideways speed; the rest goes into the roll.
            _rb.AddForce(-right * (slideVel * 0.25f), ForceMode.VelocityChange);
            var at = transform.TransformPoint(new Vector3(side * m.wheelX, 0.2f, 0f));
            StartTumble("trip");
            CityCrashFX.Sound(2, at, Mathf.Clamp01(vSide / 15f));
            float dmg = 2f + vSide * 0.3f;   // the wheels and suspension on that side
            CarDamage.Of(vehicle).Hit(dmg, at);
            LastRollDamage += dmg;
        }

        /// <summary>Starts / ends the free tumble and keeps its tally (degrees rolled, damage).</summary>
        void TrackRollover(Vector3 fwd, Vector3 up, float speed, int grounded, float dt)
        {
            if (TwoWheeler) return;
            float rollRate = Vector3.Dot(_rb.angularVelocity, fwd) * Mathf.Rad2Deg;   // + = right side lifting
            float tilt = Tilt;
            if (!Tumbling)
            {
                if (float.IsInfinity(RolloverSpeed)) return;
                // Past the point of no return: well over and still rolling further, or right over.
                float rollWorld = Mathf.Asin(Mathf.Clamp(Vector3.Dot(transform.right, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg;
                bool goingOver = tilt > 48f && Mathf.Abs(rollRate) > 25f && Mathf.Sign(rollRate) == Mathf.Sign(rollWorld);
                if ((goingOver || tilt > 75f) && speed > 1.5f)
                {
                    bool turn = TwoWheeling || RolloverRisk > 0.5f;
                    StartTumble(turn ? "turn" : "crash");
                    // Going over in a turn: the outside front tyre digs in as its rim hits the road and slews the car
                    // round into the turn, so it lands sliding sideways (the slide is what keeps it rolling).
                    if (turn && Mathf.Abs(_lastLatAcc) > 1f)
                        _rb.angularVelocity += Vector3.up * (Mathf.Sign(_lastLatAcc) * rollSlew * Mathf.Clamp01((speed - 8f) / 22f));
                }
                return;
            }
            _tumbleT += dt;
            LastRollDegrees += Mathf.Abs(rollRate) * dt;
            // At rest: not just slow, settled (a car rocking on its side isn't done yet).
            bool still = speed < 0.8f && _rb.angularVelocity.magnitude < 0.25f;
            _restT = still ? _restT + dt : 0f;
            // Landed back on its wheels and rolling on: it's a car again.
            bool onWheels = grounded >= 3 && tilt < 20f;
            _wheelsT = onWheels ? _wheelsT + dt : 0f;
            if (_restT > 0.6f || (_wheelsT > 0.4f && _tumbleT > 0.6f) || _tumbleT > 20f) EndTumble();
        }

        void StartTumble(string cause)
        {
            if (Tumbling) return;
            Tumbling = true;
            TwoWheeling = false;
            _tumbleT = _restT = _wheelsT = 0f;
            _glassGone = false;
            LastRollDegrees = 0f;
            LastRollDamage = 0f;
            LastRollCause = cause;
            Rollovers++;
            try { RolledOver?.Invoke(this); }
            catch (System.Exception e) { Debug.LogException(e); }
        }

        void EndTumble()
        {
            Tumbling = false;
            _scrapeContact = 0f;
            if (_scrape != null && _scrape.isPlaying) _scrape.Stop();
        }

        /// <summary>A hard knock while tumbling: the roof and pillars crush, the glass goes, the people inside are thrown about.</summary>
        void OnTumbleHit(float crashDamage, Vector3 point, bool roofOrSide)
        {
            // The body crushing (once per knock: a hit's follow-up steps don't crush it again).
            float crush = 0f;
            if (Time.time >= _impactCool && (crashDamage > 1f || roofOrSide))
            {
                _impactCool = Time.time + 0.25f;
                crush = tumbleCrush * Mathf.Clamp(_preVel.magnitude / 12f + 0.3f, 0.3f, 2f);
                CarDamage.Of(vehicle).Hit(crush, point);
            }
            float total = crashDamage + crush;
            LastRollDamage += total;
            if (!_glassGone && (roofOrSide || total > 6f))
            {
                _glassGone = true;
                CityCrashFX.Glass(point, _rb.linearVelocity);
            }
            if (total < 1.5f) return;
            if (crashDamage < 2.5f) CityCrashFX.Sound(0, point, Mathf.Clamp01(total / 20f));   // (bigger ones already crunched)
            try { TumbleImpact?.Invoke(this, total, point); }
            catch (System.Exception e) { Debug.LogException(e); }
        }

        void UpdateGearbox(float drive, float dt)
        {
            float v = Mathf.Abs(ForwardSpeed);
            _shiftT = Mathf.Max(0f, _shiftT - dt);
            if (ForwardSpeed < -0.4f || (drive < 0f && v < 0.6f)) Gear = -1;
            else if (v < 0.4f && throttle <= 0.01f) Gear = 0;
            else
            {
                if (Gear < 1) Gear = 1;
                if (Gear < 6 && v > GearTop[Gear] * 0.98f) { Gear++; _shiftT = ShiftTime; }
                else if (Gear > 1 && v < GearTop[Gear - 1] * 0.72f) Gear--;
            }
            float target;
            if (Gear == -1) target = 0.15f + Mathf.Clamp01(v / Mathf.Max(1f, maxReverse)) * 0.6f;
            else if (Gear == 0) target = 0.08f + Mathf.Clamp01(throttle) * 0.5f;
            else
            {
                float lo = GearTop[Gear - 1] * 0.62f, hi = GearTop[Gear];
                target = 0.12f + Mathf.Clamp01((v - lo) / Mathf.Max(0.1f, hi - lo)) * 0.83f + Mathf.Clamp01(throttle) * 0.05f;
                if (_shiftT > 0f) target *= 0.8f;
            }
            Rpm01 = Mathf.Lerp(Rpm01, Mathf.Clamp01(target), dt * 9f);
        }

        float _nextHit, _crashWindow, _crashTaken;

        void OnCollisionEnter(Collision col)
        {
            if (vehicle == null || _rb == null || _rb.isKinematic || col.collider == null) return;
            var point = col.contactCount > 0 ? col.GetContact(0).point : col.collider.bounds.center;
            // Street lights, bollards, hydrants...: knocked over, and the car carries on with most of its speed.
            if (StreetBreakables.CarHit(vehicle, col.collider, _preVel, point, out float keep, out float knock))
            {
                _rb.linearVelocity = _preVel * keep;
                _rb.angularVelocity = _preAng;
                if (knock > 0f) CarDamage.Of(vehicle).Hit(knock, point);
                return;
            }
            float impact = col.relativeVelocity.magnitude;
            // Ramming a car in the traffic knocks it loose (it rolls on under our physics).
            var other = col.collider.GetComponentInParent<CityVehicle>();
            if (other != null && other != vehicle)
            {
                if (other.State == CityVehicle.Mode.Traffic && impact > 5.5f)
                    CityVehicles.KnockLoose(other, -col.relativeVelocity.normalized * Mathf.Min(impact, 20f) * 0.45f);
                Crash(col, point, 0.85f);
                return;
            }
            // Running over a bounty (or anything else that takes damage): a knock for the car too.
            if (impact >= 4f && Time.time >= _nextHit)
            {
                var target = col.collider.GetComponentInParent<GameHUD.IDamageable>();
                if (target != null && target.IsAlive)
                {
                    _nextHit = Time.time + 0.4f;
                    target.TakeDamage(impact * impact * 0.35f + impact * 2f, point, _rb.linearVelocity.normalized);
                    CarDamage.Of(vehicle).Hit(1f + impact * 0.12f, point);
                    return;
                }
            }
            if (col.collider.GetComponentInParent<CharacterController>() != null) return;   // players
            if (!Tumbling) TripOnObstacle(col);
            Crash(col, point, 1f);
        }

        /// <summary>
        /// Sliding sideways into something low (a kerb's face, a step, a fallen pole): the body's lower edge catches
        /// it and the car trips over it. A wall just stops it.
        /// </summary>
        void TripOnObstacle(Collision col)
        {
            if (TwoWheeler || col.contactCount == 0) return;
            var right = transform.right;
            float slideVel = Vector3.Dot(_preVel, right);
            if (Mathf.Abs(slideVel) < tripSlideSpeed) return;
            var c = col.GetContact(0);
            // The contact faces back against the slide, low on the body.
            if (Mathf.Abs(c.normal.y) > 0.6f || Vector3.Dot(c.normal, right) * Mathf.Sign(slideVel) > -0.5f) return;
            var m = vehicle.Model;
            if (transform.InverseTransformPoint(c.point).y > m.wheelRadius + 0.3f) return;
            // How tall is it? Look down onto it just past the contact.
            var probe = c.point - c.normal * 0.2f + Vector3.up * 1.2f;
            float groundY = transform.position.y;
            if (Physics.Raycast(probe, Vector3.down, out var top, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                top.point.y - groundY > 0.55f) return;   // a wall or a car side, not a kerb
            Trip(slideVel > 0f ? 1 : -1, slideVel, right, transform.forward);
        }

        void OnCollisionStay(Collision col)
        {
            if (!Tumbling || vehicle == null || _rb == null || _rb.isKinematic || col.contactCount == 0 || col.collider == null) return;
            if (col.collider.GetComponentInParent<CharacterController>() != null) return;
            var c = col.GetContact(0);
            var other = col.rigidbody != null ? col.rigidbody.GetPointVelocity(c.point) : Vector3.zero;
            var pv = _rb.GetPointVelocity(c.point) - other;
            var slideV = Vector3.ProjectOnPlane(pv, c.normal);
            float slide = slideV.magnitude;
            // Sliding across the car (not along it) on the road, the body's edges dig in: the slide turns into roll
            // (it's why a car sliding sideways barrel-rolls rather than skidding on its roof).
            if (c.normal.y > 0.5f && tumbleDig > 0f)
            {
                var axis = transform.forward;
                var cross = slideV - axis * Vector3.Dot(slideV, axis);
                float vc = cross.magnitude;
                if (vc > 0.5f)
                {
                    float dtf = Time.fixedDeltaTime;
                    float n = col.impulse.magnitude / dtf;
                    float f = Mathf.Min(tumbleDig * n, _rb.mass * vc / dtf * 0.25f);
                    _rb.AddForceAtPosition(-cross / vc * f, c.point);
                }
            }
            if (slide > 2.5f)
            {
                // Metal grinding along the road (and the panels wearing through as it goes).
                _scrapeContact = Time.time;
                _scrapeSpeed = slide;
                _scrapeWear += slide * 0.1f * Time.fixedDeltaTime;
                if (_scrapeWear >= 1f)
                {
                    CarDamage.Of(vehicle).Hit(_scrapeWear, c.point);
                    LastRollDamage += _scrapeWear;
                    _scrapeWear = 0f;
                }
                if (Time.time >= _sparkT)
                {
                    _sparkT = Time.time + 0.06f;
                    CityCrashFX.Sparks(c.point + c.normal * 0.05f, pv, Mathf.RoundToInt(Mathf.Lerp(3f, 12f, Mathf.Clamp01(slide / 15f))));
                }
            }
            // A hard knock while another edge was already touching (the roof slamming down mid-roll).
            if (col.impulse.magnitude / Mathf.Max(1f, _rb.mass) > 2.5f) Crash(col, c.point, 1f);
        }

        float _scrapeSpeed, _scrapeWear;

        /// <summary>The grinding loop while the body scrapes along (follows the car; fades when it stops touching).</summary>
        void UpdateScrape(float dt)
        {
            bool on = Tumbling && Time.time - _scrapeContact < 0.12f;
            if (!on && (_scrape == null || !_scrape.isPlaying)) return;
            if (_scrape == null)
            {
                _scrape = gameObject.AddComponent<AudioSource>();
                _scrape.clip = CityCrashFX.ScrapeLoop;
                _scrape.loop = true;
                _scrape.playOnAwake = false;
                _scrape.spatialBlend = 1f;
                _scrape.minDistance = 4f;
                _scrape.maxDistance = 70f;
                _scrape.volume = 0f;
            }
            if (on && !_scrape.isPlaying) _scrape.Play();
            float want = on ? Mathf.Lerp(0.3f, 1f, Mathf.Clamp01(_scrapeSpeed / 14f)) * GameHUD.HUDAudio.Volume : 0f;
            _scrape.volume = Mathf.MoveTowards(_scrape.volume, want, dt * (on ? 8f : 3f));
            _scrape.pitch = Mathf.Lerp(0.75f, 1.25f, Mathf.Clamp01(_scrapeSpeed / 18f));
            if (!on && _scrape.volume <= 0.001f) _scrape.Stop();
        }

        /// <summary>Walls, buildings, cars: damage from how much the hit changed the car's speed.</summary>
        void Crash(Collision col, Vector3 point, float share)
        {
            // The solver can spread a hard hit over a few physics steps (the contact event comes first, most of the
            // stop after): keep measuring the change from the speed before the hit for a moment (CrashFollowUp).
            if (Time.time > _crashUntil) { _crashPre = _preVel; _crashShare = share; _crashUntil = Time.time + 0.1f; }
            else _crashShare = Mathf.Max(_crashShare, share);
            _crashPoint = point;
            float dvImpulse = col.impulse.magnitude / Mathf.Max(1f, _rb.mass);
            float dvMeasured = (_crashPre - _rb.linearVelocity).magnitude;
            TakeCrash(Mathf.Max(dvImpulse, dvMeasured * 0.9f), share, point);
        }

        Vector3 _crashPre, _crashPoint;
        float _crashUntil = -1f, _crashShare;

        /// <summary>A few physics steps after a crash: the rest of the speed it took off counts too.</summary>
        void CrashFollowUp()
        {
            float dv = (_crashPre - _rb.linearVelocity).magnitude * 0.9f;
            TakeCrash(dv, _crashShare, _crashPoint);
        }

        void TakeCrash(float dv, float share, Vector3 point)
        {
            float dmg = CarDamage.CrashDamage(dv, TwoWheeler) * share;
            // Rolling over: the roof, pillars and glass take knocks a straight crash doesn't (above the belt line =
            // the glasshouse: roof or side).
            bool tumbleKnock = Tumbling && dv > 2f;
            bool upper = false;
            if (tumbleKnock && vehicle.Model != null)
            {
                var lp = transform.InverseTransformPoint(point);
                upper = lp.y > vehicle.Model.belt - 0.05f || Mathf.Abs(lp.x) > vehicle.Model.width * 0.4f;   // roof or side
            }
            if (dmg < 0.5f)
            {
                if (tumbleKnock) OnTumbleHit(0f, point, upper);
                return;
            }
            // Two of the car's colliders hitting the same wall in the same instant (or bouncing off it) count once.
            if (Time.time < _crashWindow)
            {
                if (dmg <= _crashTaken)
                {
                    if (tumbleKnock) OnTumbleHit(0f, point, upper);
                    return;
                }
                float extra = dmg - _crashTaken;
                _crashTaken = dmg;
                dmg = extra;
            }
            else
            {
                _crashWindow = Time.time + 0.2f;
                _crashTaken = dmg;
            }
            CarDamage.Of(vehicle).Hit(dmg, point);
            if (tumbleKnock) OnTumbleHit(dmg, point, upper);
            if (dmg < 2.5f) return;
            float k = Mathf.Clamp01(dmg / 35f);
            CityCrashFX.Sound(0, point, k);
            CityCrashFX.Debris(point, _rb.linearVelocity, Mathf.RoundToInt(Mathf.Lerp(4f, 26f, k)), new Color(0.32f, 0.33f, 0.36f));
            if (dmg > 10f) CityCrashFX.Sparks(point, _rb.linearVelocity, Mathf.RoundToInt(Mathf.Lerp(8f, 30f, k)));
        }

        bool CastWheel(Vector3 origin, Vector3 dir, float len, out RaycastHit best)
        {
            best = default;
            int n = Physics.RaycastNonAlloc(origin, dir, _hits, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float bestD = float.MaxValue;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                var c = _hits[i].collider;
                if (c == null || c.attachedRigidbody == _rb) continue;
                if (c.gameObject.layer == CityLayers.Pedestrian) continue;   // people are run over, not driven up onto
                if (c.GetComponentInParent<CityPlayerController>() != null) continue;
                if (_hits[i].distance < bestD) { bestD = _hits[i].distance; best = _hits[i]; found = true; }
            }
            return found;
        }

        /// <summary>Stands the car back on its wheels (after a roll-over).</summary>
        public void Flip()
        {
            var fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            var pos = transform.position + Vector3.up * 1.2f;
            _rb.position = pos;
            _rb.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);
            transform.SetPositionAndRotation(pos, _rb.rotation);
            UpsideDownTime = 0f;
            EndTumble();
            TwoWheeling = false;
            RolloverRisk = 0f;
        }
    }
}
