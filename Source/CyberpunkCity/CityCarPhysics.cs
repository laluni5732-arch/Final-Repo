using System;
using GameHUD;
using UnityEngine;

namespace CyberpunkCity;

[RequireComponent(typeof(Rigidbody))]
public class CityCarPhysics : MonoBehaviour
{
	public static float RolloverSpeedMph = 45f;

	public const float MsToMph = 2.23694f;

	public CityVehicle vehicle;

	[Header("Input (-1..1)")]
	public float throttle;

	public float brake;

	public float steer;

	public bool handbrake;

	[Header("Tuning")]
	public float enginePower = 92000f;

	public float maxDriveForce = 7200f;

	public float brakeForce = 15000f;

	public float maxSpeed = 46f;

	public float maxReverse = 8f;

	[Tooltip("Steering lock at parking speed, degrees.")]
	public float maxSteerLow = 34f;

	[Tooltip("Smallest steering lock at top speed, degrees.")]
	public float maxSteerHigh = 4.5f;

	[Tooltip("How far past the tyres' grip limit full lock steers at speed (1 = exactly at the limit).")]
	public float steerOverGrip = 1.35f;

	public float gripFront = 1.15f;

	public float gripRear = 1.2f;

	public float suspensionTravel = 0.2f;

	public float suspensionRest = 0.12f;

	public float antiRoll = 16000f;

	[Header("Stability")]
	[Tooltip("Per-car override of the rollover speed in mph (0 = use the game setting).")]
	public float rolloverSpeedOverrideMph;

	[Tooltip("Where the tyre side forces act, from the contact patch (0) up to the centre of mass (1). Higher = less body roll.")]
	[Range(0f, 1f)]
	public float rollCenter = 0.55f;

	[Tooltip("Body roll the stability system allows before it pushes back, degrees.")]
	public float rollAllowance = 4f;

	[Tooltip("Roll angle the stability system never lets the car pass below the rollover speed, degrees.")]
	public float rollLimit = 10f;

	[Tooltip("Aero drag and downforce relative to a car (a motorbike pushes far less air).")]
	public float aero = 1f;

	[Header("Rollovers (above the rollover speed)")]
	[Tooltip("Height the cornering load acts at, as a share of the roof height. The physics centre of mass is kept low so the car is calm in everything else; this is where the body's weight really sits when it leans. Higher = tips sooner.")]
	public float rollHeightScale = 0.62f;

	[Tooltip("Sideways slide speed (m/s) at which wheels catching a kerb or a low obstacle trip the car over.")]
	public float tripSlideSpeed = 7f;

	[Tooltip("How hard a kerb trips a sliding car (1 = the sliding momentum turned into roll about the kerb edge).")]
	public float tripStrength = 1.4f;

	[Tooltip("Extra car damage per hard impact while tumbling (the roof and pillars crushing), on top of the crash damage.")]
	public float tumbleCrush = 3f;

	[Tooltip("Roll damping on two wheels (1/s): the outside tyres' sidewalls and bump stops soak up the roll, giving a moment to save it. Higher = a longer two-wheel moment.")]
	public float twoWheelHold = 14f;

	[Tooltip("How hard the car slews round as a turn takes it over (yaw, rad/s at 30 m/s): the slide that keeps it rolling.")]
	public float rollSlew = 1.1f;

	[Tooltip("Tumbling: how hard the body digs in sliding across the car (pillars, door edges, glass), turning the slide into roll. Lengthwise it only skids.")]
	public float tumbleDig = 0.65f;

	[Header("Driver aids")]
	[Tooltip("Stability control: how firmly the car is held to the turn the wheel asks for (stops spins). 0 = off.")]
	public float yawControl = 5f;

	[Tooltip("Body slip angle (degrees) the stability control lets the car slide at before it pulls it straight.")]
	public float slipAllowance = 7f;

	[Tooltip("Traction control: the share of a driven tyre's grip the engine may use (the rest is kept for cornering).")]
	[Range(0.3f, 1f)]
	public float tractionLimit = 0.8f;

	private Rigidbody _rb;

	private readonly float[] _comp = new float[4];

	private readonly float[] _lastComp = new float[4];

	private readonly float[] _springF = new float[4];

	private readonly bool[] _hit = new bool[4];

	private readonly bool[] _wasHit = new bool[4];

	private float _tumbleT;

	private float _restT;

	private float _wheelsT;

	private float _tripCool;

	private float _impactCool;

	private float _sparkT;

	private float _scrapeContact;

	private bool _glassGone;

	private AudioSource _scrape;

	private static PhysicsMaterial _bodyMat;

	private readonly RaycastHit[] _hits = new RaycastHit[8];

	private readonly float[] _wheelTarget = new float[4];

	private readonly float[] _wheelShown = new float[4];

	private bool _wheelsKnown;

	private float _steerSmoothed;

	private float _k;

	private float _c;

	private float _shiftT;

	private Vector3 _lastVel;

	private bool _haveLastVel;

	private Vector3 _preVel;

	private Vector3 _preAng;

	private CarDamage _damage;

	private static readonly float[] GearTop = new float[7] { 0f, 8f, 14.5f, 21f, 28.5f, 37f, 50f };

	private const float ShiftTime = 0.22f;

	private bool _bodyMatSet;

	private float _lastLatAcc;

	private float _nextHit;

	private float _crashWindow;

	private float _crashTaken;

	private float _scrapeSpeed;

	private float _scrapeWear;

	private Vector3 _crashPre;

	private Vector3 _crashPoint;

	private float _crashUntil = -1f;

	private float _crashShare;

	private bool TwoWheeler
	{
		get
		{
			if (vehicle != null && vehicle.Model != null)
			{
				return vehicle.Model.twoWheeler;
			}
			return false;
		}
	}

	public float ForwardSpeed { get; private set; }

	public float SteerAngle { get; private set; }

	public bool Grounded { get; private set; }

	public float UpsideDownTime { get; private set; }

	public float RolloverSpeed => ((rolloverSpeedOverrideMph > 0f) ? rolloverSpeedOverrideMph : RolloverSpeedMph) / 2.23694f;

	public float RollAngle { get; private set; }

	public float Stability { get; private set; } = 1f;

	public float RolloverRisk { get; private set; }

	public float LateralG { get; private set; }

	public float LongitudinalG { get; private set; }

	public int Gear { get; private set; }

	public float Rpm01 { get; private set; } = 0.1f;

	public float Rpm => Mathf.Lerp(800f, 7200f, Rpm01);

	public bool Tumbling { get; private set; }

	public bool TwoWheeling { get; private set; }

	public float CriticalLateralG { get; private set; } = 1f;

	public float Tilt => Vector3.Angle(base.transform.up, Vector3.up);

	public bool Overturned => Vector3.Dot(base.transform.up, Vector3.up) < 0.5f;

	public bool CanFlip
	{
		get
		{
			if (Overturned && (_rb == null || _rb.linearVelocity.sqrMagnitude < 9f))
			{
				return !TwoWheeler;
			}
			return false;
		}
	}

	public int Rollovers { get; private set; }

	public float LastRollDegrees { get; private set; }

	public float LastRollDamage { get; private set; }

	public string LastRollCause { get; private set; } = "";

	public float TargetYawRate { get; private set; }

	public float YawRate { get; private set; }

	public float SlipAngle { get; private set; }

	private float RollHeight
	{
		get
		{
			CityCarFactory.Model model = vehicle.Model;
			return Mathf.Max(_rb.centerOfMass.y + 0.1f, model.height * rollHeightScale);
		}
	}

	public static event Action<CityCarPhysics> RolledOver;

	public static event Action<CityCarPhysics, float, Vector3> TumbleImpact;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		CityCarPhysics.RolledOver = null;
		CityCarPhysics.TumbleImpact = null;
		RolloverSpeedMph = 45f;
	}

	public void ApplyModel(CityCarFactory.Model m)
	{
		if (m != null)
		{
			enginePower *= m.driveScale;
			maxDriveForce *= m.driveScale;
			brakeForce *= m.driveScale;
			maxSpeed *= m.speedScale;
			aero = m.aero;
			if (m.twoWheeler)
			{
				antiRoll *= m.driveScale;
				rolloverSpeedOverrideMph = 100000f;
				rollCenter = 1f;
				rollAllowance = 0.5f;
				rollLimit = 3f;
				maxSteerLow = 22f;
				maxSteerHigh = 2.2f;
				steerOverGrip = 1f;
				yawControl = 8f;
				slipAllowance = 4f;
				tractionLimit = 0.62f;
			}
		}
	}

	public void ResetInputs()
	{
		throttle = (brake = (steer = 0f));
		handbrake = false;
	}

	private void Awake()
	{
		_rb = GetComponent<Rigidbody>();
	}

	private void OnEnable()
	{
		if (_rb == null)
		{
			_rb = GetComponent<Rigidbody>();
		}
		for (int i = 0; i < 4; i++)
		{
			_comp[i] = (_lastComp[i] = 0f);
			_wasHit[i] = false;
		}
		_haveLastVel = false;
		_wheelsKnown = false;
		Gear = 0;
		EndTumble();
		_bodyMatSet = false;
	}

	private void EnsureBodyMaterial()
	{
		_bodyMatSet = true;
		if (_bodyMat == null)
		{
			_bodyMat = new PhysicsMaterial("Car Body")
			{
				dynamicFriction = 0.55f,
				staticFriction = 0.7f,
				bounciness = 0.12f,
				frictionCombine = PhysicsMaterialCombine.Average,
				bounceCombine = PhysicsMaterialCombine.Maximum,
				hideFlags = HideFlags.DontSave
			};
		}
		if (!(vehicle != null) || vehicle.Colliders == null)
		{
			return;
		}
		foreach (Collider collider in vehicle.Colliders)
		{
			if (collider != null && collider.sharedMaterial == null)
			{
				collider.sharedMaterial = _bodyMat;
			}
		}
	}

	private void OnDisable()
	{
		EndTumble();
		if (_scrape != null)
		{
			_scrape.Stop();
		}
	}

	private void Update()
	{
		if (Tumbling || _scrape != null)
		{
			UpdateScrape(Time.deltaTime);
		}
		if (vehicle == null || vehicle.Model == null || _rb == null || _rb.isKinematic || !_wheelsKnown)
		{
			return;
		}
		float deltaTime = Time.deltaTime;
		if (!(deltaTime <= 0f))
		{
			float t = 1f - Mathf.Exp((0f - deltaTime) * 30f);
			for (int i = 0; i < 4; i++)
			{
				_wheelShown[i] = Mathf.Lerp(_wheelShown[i], _wheelTarget[i], t);
				vehicle.SetWheelHeight(i, _wheelShown[i]);
			}
			vehicle.AnimateWheels(ForwardSpeed, SteerAngle, deltaTime);
		}
	}

	private void WheelAt(int i, float localY)
	{
		_wheelTarget[i] = localY;
		if (!_wheelsKnown)
		{
			_wheelShown[i] = localY;
		}
	}

	private void FixedUpdate()
	{
		if (vehicle == null || vehicle.Model == null || _rb == null || _rb.isKinematic)
		{
			return;
		}
		if (!_bodyMatSet)
		{
			EnsureBodyMaterial();
		}
		_preVel = _rb.linearVelocity;
		_preAng = _rb.angularVelocity;
		if (Time.time <= _crashUntil)
		{
			CrashFollowUp();
		}
		CityCarFactory.Model model = vehicle.Model;
		float fixedDeltaTime = Time.fixedDeltaTime;
		float mass = _rb.mass;
		if (_damage == null)
		{
			_damage = CarDamage.Peek(vehicle);
		}
		float num = ((_damage != null) ? _damage.PowerFactor : 1f);
		float num2 = ((_damage != null) ? _damage.TopSpeedFactor : 1f);
		float num3 = 0f - Physics.gravity.y;
		float num4 = mass * num3 * 0.25f;
		_k = num4 / (suspensionTravel * 0.42f);
		_c = 0.8f * Mathf.Sqrt(_k * mass * 0.25f);
		Vector3 forward = base.transform.forward;
		Vector3 up = base.transform.up;
		Vector3 right = base.transform.right;
		Vector3 linearVelocity = _rb.linearVelocity;
		ForwardSpeed = Vector3.Dot(linearVelocity, forward);
		float magnitude = linearVelocity.magnitude;
		float num5 = Mathf.Abs(ForwardSpeed);
		float rolloverSpeed = RolloverSpeed;
		Stability = (float.IsInfinity(rolloverSpeed) ? 1f : (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(rolloverSpeed - 0.5f, rolloverSpeed + 2f, magnitude))));
		if (Tumbling)
		{
			Stability = 0f;
		}
		float num6 = Mathf.Max(1.5f, model.wheelBase);
		float num7 = Mathf.Clamp(Mathf.Atan(num6 * gripFront * num3 / Mathf.Max(num5 * num5, 0.01f)) * 57.29578f * steerOverGrip + 2.5f, maxSteerHigh, maxSteerLow);
		float num8 = Mathf.Clamp(steer, -1f, 1f);
		bool num9 = Mathf.Abs(num8) < 0.01f || (Mathf.Sign(num8) != Mathf.Sign(_steerSmoothed) && Mathf.Abs(_steerSmoothed) > 0.02f);
		float t = Mathf.Clamp01(num5 / 30f);
		float num10 = ((!num9) ? (TwoWheeler ? Mathf.Lerp(2.8f, 1.1f, t) : Mathf.Lerp(3.2f, 1.5f, t)) : (TwoWheeler ? 5f : 4.5f));
		_steerSmoothed = Mathf.MoveTowards(_steerSmoothed, num8, fixedDeltaTime * num10);
		SteerAngle = _steerSmoothed * num7;
		float num11 = 0f;
		float num12 = Mathf.Clamp01(brake);
		if (throttle > 0.01f)
		{
			if (ForwardSpeed < -0.5f)
			{
				num12 = Mathf.Max(num12, throttle);
			}
			else
			{
				num11 = throttle;
			}
		}
		if (brake > 0.01f && ForwardSpeed < 0.6f && throttle <= 0.01f)
		{
			num11 = 0f - brake;
			num12 = 0f;
		}
		float num13 = 0f;
		if (num11 > 0f)
		{
			float b = enginePower * num / Mathf.Max(4f, num5);
			num13 = Mathf.Min(maxDriveForce * num, b) * num11;
			num13 *= Mathf.Clamp01((maxSpeed * num2 - ForwardSpeed) / 3f);
			if (_shiftT > 0f)
			{
				num13 *= 1f - 0.22f * Mathf.Sin(Mathf.Clamp01(_shiftT / 0.22f) * MathF.PI);
			}
		}
		else if (num11 < 0f)
		{
			num13 = maxDriveForce * 0.55f * num11 * Mathf.Min(1f, num * 1.3f);
			if (ForwardSpeed < 0f - maxReverse)
			{
				num13 = 0f;
			}
		}
		bool twoWheeler = TwoWheeler;
		float num14 = (twoWheeler ? (18f * mass / 1450f) : 18f);
		int num15 = 0;
		Vector3 zero = Vector3.zero;
		Vector3 worldCenterOfMass = _rb.worldCenterOfMass;
		float num16 = 0f;
		float num17 = Vector3.Dot(linearVelocity, right);
		int num18 = 0;
		for (int i = 0; i < 4; i++)
		{
			Vector3 vector = model.WheelPosition(i);
			Vector3 vector2 = base.transform.TransformPoint(new Vector3(vector.x, vector.y + suspensionRest, vector.z));
			float num19 = suspensionRest + suspensionTravel + model.wheelRadius;
			bool flag = _wasHit[i];
			bool[] hit = _hit;
			int num20 = i;
			bool flag2;
			_wasHit[i] = (flag2 = CastWheel(vector2, -up, num19, out var best));
			hit[num20] = flag2;
			_springF[i] = 0f;
			if (!_hit[i])
			{
				_comp[i] = 0f;
				WheelAt(i, Mathf.Lerp(base.transform.InverseTransformPoint(vector2).y - suspensionRest - suspensionTravel, vector.y, 0.3f));
				continue;
			}
			num15++;
			zero += best.normal;
			float num21 = Mathf.Clamp(num19 - best.distance, 0f, suspensionTravel + suspensionRest);
			_lastComp[i] = _comp[i];
			_comp[i] = num21;
			if (flag && num21 - _lastComp[i] > 0.08f && Mathf.Abs(num17) > tripSlideSpeed && Mathf.Sign(vector.x) == Mathf.Sign(num17))
			{
				num18 = ((num17 > 0f) ? 1 : (-1));
			}
			bool flag3 = !Tumbling || Vector3.Dot(up, best.normal) > 0.75f;
			float num22 = Mathf.Clamp((_comp[i] - _lastComp[i]) / fixedDeltaTime, -2.5f, 2.5f);
			float num23 = Mathf.Max(0f, _k * num21 + _c * num22);
			if (num21 > suspensionTravel)
			{
				num23 += (num21 - suspensionTravel) * _k * 6f;
			}
			WheelAt(i, base.transform.InverseTransformPoint(best.point).y + model.wheelRadius);
			bool flag4 = i < 2;
			Vector3 vector3 = (flag4 ? (Quaternion.AngleAxis(SteerAngle, up) * forward) : forward);
			vector3 = Vector3.ProjectOnPlane(vector3, best.normal).normalized;
			Vector3 normalized = Vector3.Cross(best.normal, vector3).normalized;
			Vector3 pointVelocity = _rb.GetPointVelocity(best.point);
			float num24 = Vector3.Dot(pointVelocity, vector3);
			float num25 = Vector3.Dot(pointVelocity, normalized);
			float num26 = Mathf.Min(Mathf.Max(0f, num23), num4 * 2.6f);
			float num27 = (flag4 ? gripFront : gripRear);
			if (!flag4 && handbrake)
			{
				num27 *= 0.45f;
			}
			float x = Mathf.Lerp(b: (0f - Mathf.Clamp(Mathf.Atan2(num25, Mathf.Abs(num24) + 0.6f) / 0.14f, -1f, 1f)) * num27 * num26, a: (0f - num25) * mass * 0.25f / Mathf.Max(fixedDeltaTime * 4f, 0.02f) * 0.25f, t: Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 2.4f, magnitude)));
			float num28 = num27 * num26 * 1.05f;
			float num29 = 0f;
			float num30 = (twoWheeler ? 0f : 0.35f);
			float num31 = num13 * (flag4 ? num30 : (1f - num30));
			float num32 = num28 * tractionLimit;
			if (Mathf.Abs(num31) > num32)
			{
				num31 = Mathf.Sign(num31) * num32;
			}
			num29 += num31;
			float num33 = num12 * brakeForce * 0.25f * (flag4 ? 1.2f : 0.8f);
			if (!flag4 && handbrake)
			{
				num33 += brakeForce * 0.3f;
			}
			if (num33 > 0f)
			{
				num29 -= Mathf.Clamp(num24 * mass * 0.25f / Mathf.Max(fixedDeltaTime, 0.005f), 0f - num33, num33);
			}
			if (Mathf.Abs(num11) < 0.01f)
			{
				num29 -= num24 * num14 + ((Mathf.Abs(num24) < 0.3f && num33 == 0f) ? (num24 * mass * 0.25f) : 0f);
			}
			Vector2 vector4 = new Vector2(x, num29);
			if (num28 > 0f && vector4.magnitude > num28)
			{
				if (!flag4 && handbrake)
				{
					vector4 = vector4.normalized * num28;
				}
				else
				{
					vector4.x = Mathf.Clamp(vector4.x, 0f - num28, num28);
					float num34 = Mathf.Max(num28 * 0.33f, Mathf.Sqrt(Mathf.Max(0f, num28 * num28 - vector4.x * vector4.x)));
					vector4.y = Mathf.Clamp(vector4.y, 0f - num34, num34);
					if (vector4.magnitude > num28)
					{
						vector4.x = Mathf.Sign(vector4.x) * Mathf.Sqrt(Mathf.Max(0f, num28 * num28 - vector4.y * vector4.y));
					}
				}
			}
			float b2 = Vector3.Dot(worldCenterOfMass - best.point, up);
			Vector3 position = best.point + up * (Mathf.Max(0f, b2) * rollCenter * Mathf.Lerp(0.15f, 1f, Stability));
			if (Tumbling)
			{
				num23 = Mathf.Min(num23, num4 * (flag3 ? 2f : 1.5f));
			}
			_springF[i] = num23;
			_rb.AddForceAtPosition(best.normal * num23, best.point);
			if (flag3)
			{
				_rb.AddForceAtPosition(normalized * vector4.x + vector3 * vector4.y, position);
				num16 += Vector3.Dot(normalized * vector4.x, right);
			}
		}
		float num35 = 1f - Stability;
		for (int j = 0; j < 2; j++)
		{
			int num36 = j * 2;
			int num37 = j * 2 + 1;
			if (_hit[num36] && _hit[num37])
			{
				float num38 = (_comp[num36] - _comp[num37]) * antiRoll;
				if (num35 > 0f)
				{
					float b3 = ((num38 > 0f) ? _springF[num37] : _springF[num36]);
					num38 = Mathf.Lerp(num38, Mathf.Sign(num38) * Mathf.Min(Mathf.Abs(num38), b3), num35);
				}
				_rb.AddForceAtPosition(up * num38, base.transform.TransformPoint(model.WheelPosition(num36)));
				_rb.AddForceAtPosition(-up * num38, base.transform.TransformPoint(model.WheelPosition(num37)));
			}
		}
		Grounded = num15 > 0;
		zero = ((num15 > 0) ? zero.normalized : Vector3.up);
		RollAngle = Mathf.Asin(Mathf.Clamp(Vector3.Dot(right, zero), -1f, 1f)) * 57.29578f;
		if (!Tumbling)
		{
			Stabilize(forward, up, fixedDeltaTime, num15);
		}
		WeightTransfer(forward, num16 / mass, num15, num3);
		if (num18 != 0 && !twoWheeler)
		{
			Trip(num18, num17, right, forward);
		}
		TrackRollover(forward, up, magnitude, num15, fixedDeltaTime);
		if (twoWheeler && Vector3.Dot(up, Vector3.up) > 0.2f)
		{
			float num39 = Vector3.Dot(_rb.angularVelocity, forward);
			_rb.AddTorque(forward * ((0f - RollAngle * (MathF.PI / 180f)) * 420f - num39 * 30f), ForceMode.Acceleration);
		}
		if (!Tumbling)
		{
			StabilityControl(forward, up, right, linearVelocity, num6, num3, num15, fixedDeltaTime);
		}
		_rb.AddForce(-linearVelocity * magnitude * 0.42f * aero);
		if (Grounded && Vector3.Dot(up, Vector3.up) > 0.8f)
		{
			_rb.AddForce(-up * magnitude * magnitude * 1.6f * aero);
		}
		else if (!Grounded && !Tumbling)
		{
			Vector3 angularVelocity = _rb.angularVelocity;
			_rb.angularVelocity = Vector3.Lerp(angularVelocity, Vector3.zero, fixedDeltaTime * 0.6f);
		}
		if (_haveLastVel)
		{
			Vector3 lhs = (linearVelocity - _lastVel) / fixedDeltaTime;
			LateralG = Mathf.Lerp(LateralG, Vector3.Dot(lhs, right) / num3, fixedDeltaTime * 6f);
			LongitudinalG = Mathf.Lerp(LongitudinalG, Vector3.Dot(lhs, forward) / num3, fixedDeltaTime * 6f);
		}
		_lastVel = linearVelocity;
		_haveLastVel = true;
		UpdateGearbox(num11, fixedDeltaTime);
		UpsideDownTime = ((Vector3.Dot(up, Vector3.up) < 0.3f && magnitude < 3f) ? (UpsideDownTime + fixedDeltaTime) : 0f);
		vehicle.Velocity = linearVelocity;
		_wheelsKnown = true;
		vehicle.SetBraking(num12 > 0.05f || (handbrake && num5 > 0.5f) || (vehicle.Driven && num5 < 0.2f && throttle <= 0.01f));
	}

	private void Stabilize(Vector3 fwd, Vector3 up, float dt, int grounded)
	{
		float stability = Stability;
		if (!(stability <= 0.001f) && !(Vector3.Dot(up, Vector3.up) < 0.2f))
		{
			float rollAngle = RollAngle;
			float num = Vector3.Dot(_rb.angularVelocity, fwd);
			float num2 = num * 57.29578f;
			float num3 = Mathf.Sign(rollAngle) * Mathf.Max(0f, Mathf.Abs(rollAngle) - rollAllowance);
			float num4 = ((grounded > 0) ? 1f : 0.5f);
			float num5 = (0f - (num3 * (MathF.PI / 180f) * 90f + num2 * (MathF.PI / 180f) * 7f)) * stability * num4;
			_rb.AddTorque(fwd * num5, ForceMode.Acceleration);
			if (Mathf.Abs(rollAngle) > rollLimit && Mathf.Sign(num2) == Mathf.Sign(rollAngle))
			{
				_rb.angularVelocity -= fwd * num * stability;
			}
		}
	}

	private void StabilityControl(Vector3 fwd, Vector3 up, Vector3 right, Vector3 vel, float wb, float g, int grounded, float dt)
	{
		YawRate = Vector3.Dot(_rb.angularVelocity, up);
		float num = Vector3.Dot(vel, fwd);
		float num2 = Vector3.Dot(vel, right);
		float num3 = Mathf.Abs(num);
		SlipAngle = ((num3 > 0.5f || Mathf.Abs(num2) > 0.5f) ? (Mathf.Atan2(num2, Mathf.Max(num3, 0.5f)) * 57.29578f) : 0f);
		float value = num * Mathf.Tan(SteerAngle * (MathF.PI / 180f)) / wb;
		float num4 = Mathf.Min(gripFront, gripRear) * g;
		float num5 = 0.92f * num4 / Mathf.Max(num3, 1f);
		TargetYawRate = Mathf.Clamp(value, 0f - num5, num5);
		if (yawControl <= 0f || grounded < 2 || Vector3.Dot(up, Vector3.up) < 0.5f)
		{
			return;
		}
		float num6 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.5f, 5f, num3)) * (handbrake ? 0.12f : 1f);
		if (!(num6 <= 0.001f))
		{
			float num7 = TargetYawRate - YawRate;
			_rb.AddTorque(up * (num7 * yawControl * num6), ForceMode.Acceleration);
			float num8 = Mathf.Abs(SlipAngle);
			if (num8 > slipAllowance && num3 > 3f)
			{
				float num9 = Mathf.Clamp01((num8 - slipAllowance) / 20f) * num6;
				float num10 = num2 * Mathf.Min(1f, num9 * 6f * dt);
				_rb.AddForce(-right * num10 + fwd * (Mathf.Sign(num) * Mathf.Abs(num10) * 0.6f), ForceMode.VelocityChange);
			}
		}
	}

	private void WeightTransfer(Vector3 fwd, float latAcc, int grounded, float g)
	{
		CityCarFactory.Model model = vehicle.Model;
		float fixedDeltaTime = Time.fixedDeltaTime;
		float rollHeight = RollHeight;
		CriticalLateralG = Mathf.Max(0.2f, model.wheelX / rollHeight);
		float num = 1f - Stability;
		bool flag = _hit[0] && _hit[2];
		bool flag2 = _hit[1] && _hit[3];
		bool flag3 = !_hit[0] && !_hit[2];
		bool flag4 = !_hit[1] && !_hit[3];
		float tilt = Tilt;
		TwoWheeling = !TwoWheeler && !Tumbling && ((flag && flag4) || (flag2 && flag3)) && tilt > 3f && tilt < 75f && _rb.linearVelocity.sqrMagnitude > 9f;
		float value = Mathf.Abs(latAcc) / (g * CriticalLateralG);
		float num2 = (TwoWheeler ? 0f : (Mathf.InverseLerp(0.72f, 1f, value) * num));
		if (TwoWheeling)
		{
			num2 = Mathf.Max(num2, Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(4f, 35f, tilt)));
		}
		if (Tumbling)
		{
			num2 = 1f;
		}
		RolloverRisk = Mathf.Max(num2, Mathf.MoveTowards(RolloverRisk, num2, fixedDeltaTime * 2f));
		_lastLatAcc = latAcc;
		if (TwoWheeling)
		{
			float num3 = twoWheelHold * (1f - Mathf.InverseLerp(30f, 55f, tilt));
			float num4 = Vector3.Dot(_rb.angularVelocity, fwd);
			if (num3 > 0f)
			{
				_rb.AddTorque(fwd * ((0f - num4) * num3), ForceMode.Acceleration);
			}
		}
		if (!TwoWheeler && !Tumbling && !(num <= 0.001f) && grounded != 0)
		{
			float num5 = rollHeight - Mathf.Max(0.05f, _rb.centerOfMass.y);
			_rb.AddTorque(fwd * (latAcc * _rb.mass * num5 * num));
		}
	}

	private void Trip(int side, float slideVel, Vector3 right, Vector3 fwd)
	{
		if (!Tumbling && !TwoWheeler && !(Time.time < _tripCool) && !float.IsInfinity(RolloverSpeed) && !(_rb.linearVelocity.magnitude < RolloverSpeed))
		{
			float num = Mathf.Abs(slideVel);
			if (!(num < tripSlideSpeed))
			{
				_tripCool = Time.time + 1f;
				CityCarFactory.Model model = vehicle.Model;
				float mass = _rb.mass;
				float rollHeight = RollHeight;
				float num2 = Mathf.Max(0.2f, rollHeight - 0.2f);
				float num3 = mass * (model.width * model.width + model.height * model.height) / 12f + mass * (rollHeight * rollHeight + model.wheelX * model.wheelX);
				float num4 = mass * num * num2 / num3 * tripStrength;
				_rb.angularVelocity += fwd * ((float)(-side) * num4);
				_rb.AddForce(-right * (slideVel * 0.25f), ForceMode.VelocityChange);
				Vector3 vector = base.transform.TransformPoint(new Vector3((float)side * model.wheelX, 0.2f, 0f));
				StartTumble("trip");
				CityCrashFX.Sound(2, vector, Mathf.Clamp01(num / 15f));
				float num5 = 2f + num * 0.3f;
				CarDamage.Of(vehicle).Hit(num5, vector);
				LastRollDamage += num5;
			}
		}
	}

	private void TrackRollover(Vector3 fwd, Vector3 up, float speed, int grounded, float dt)
	{
		if (TwoWheeler)
		{
			return;
		}
		float f = Vector3.Dot(_rb.angularVelocity, fwd) * 57.29578f;
		float tilt = Tilt;
		if (!Tumbling)
		{
			if (float.IsInfinity(RolloverSpeed))
			{
				return;
			}
			float f2 = Mathf.Asin(Mathf.Clamp(Vector3.Dot(base.transform.right, Vector3.up), -1f, 1f)) * 57.29578f;
			if (((tilt > 48f && Mathf.Abs(f) > 25f && Mathf.Sign(f) == Mathf.Sign(f2)) || tilt > 75f) && speed > 1.5f)
			{
				bool flag = TwoWheeling || RolloverRisk > 0.5f;
				StartTumble(flag ? "turn" : "crash");
				if (flag && Mathf.Abs(_lastLatAcc) > 1f)
				{
					_rb.angularVelocity += Vector3.up * (Mathf.Sign(_lastLatAcc) * rollSlew * Mathf.Clamp01((speed - 8f) / 22f));
				}
			}
		}
		else
		{
			_tumbleT += dt;
			LastRollDegrees += Mathf.Abs(f) * dt;
			bool flag2 = speed < 0.8f && _rb.angularVelocity.magnitude < 0.25f;
			_restT = (flag2 ? (_restT + dt) : 0f);
			bool flag3 = grounded >= 3 && tilt < 20f;
			_wheelsT = (flag3 ? (_wheelsT + dt) : 0f);
			if (_restT > 0.6f || (_wheelsT > 0.4f && _tumbleT > 0.6f) || _tumbleT > 20f)
			{
				EndTumble();
			}
		}
	}

	private void StartTumble(string cause)
	{
		if (Tumbling)
		{
			return;
		}
		Tumbling = true;
		TwoWheeling = false;
		_tumbleT = (_restT = (_wheelsT = 0f));
		_glassGone = false;
		LastRollDegrees = 0f;
		LastRollDamage = 0f;
		LastRollCause = cause;
		Rollovers++;
		try
		{
			CityCarPhysics.RolledOver?.Invoke(this);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	private void EndTumble()
	{
		Tumbling = false;
		_scrapeContact = 0f;
		if (_scrape != null && _scrape.isPlaying)
		{
			_scrape.Stop();
		}
	}

	private void OnTumbleHit(float crashDamage, Vector3 point, bool roofOrSide)
	{
		float num = 0f;
		if (Time.time >= _impactCool && (crashDamage > 1f || roofOrSide))
		{
			_impactCool = Time.time + 0.25f;
			num = tumbleCrush * Mathf.Clamp(_preVel.magnitude / 12f + 0.3f, 0.3f, 2f);
			CarDamage.Of(vehicle).Hit(num, point);
		}
		float num2 = crashDamage + num;
		LastRollDamage += num2;
		if (!_glassGone && (roofOrSide || num2 > 6f))
		{
			_glassGone = true;
			CityCrashFX.Glass(point, _rb.linearVelocity);
		}
		if (num2 < 1.5f)
		{
			return;
		}
		if (crashDamage < 2.5f)
		{
			CityCrashFX.Sound(0, point, Mathf.Clamp01(num2 / 20f));
		}
		try
		{
			CityCarPhysics.TumbleImpact?.Invoke(this, num2, point);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	private void UpdateGearbox(float drive, float dt)
	{
		float num = Mathf.Abs(ForwardSpeed);
		_shiftT = Mathf.Max(0f, _shiftT - dt);
		if (ForwardSpeed < -0.4f || (drive < 0f && num < 0.6f))
		{
			Gear = -1;
		}
		else if (num < 0.4f && throttle <= 0.01f)
		{
			Gear = 0;
		}
		else
		{
			if (Gear < 1)
			{
				Gear = 1;
			}
			if (Gear < 6 && num > GearTop[Gear] * 0.98f)
			{
				Gear++;
				_shiftT = 0.22f;
			}
			else if (Gear > 1 && num < GearTop[Gear - 1] * 0.72f)
			{
				Gear--;
			}
		}
		float num2;
		if (Gear == -1)
		{
			num2 = 0.15f + Mathf.Clamp01(num / Mathf.Max(1f, maxReverse)) * 0.6f;
		}
		else if (Gear == 0)
		{
			num2 = 0.08f + Mathf.Clamp01(throttle) * 0.5f;
		}
		else
		{
			float num3 = GearTop[Gear - 1] * 0.62f;
			float num4 = GearTop[Gear];
			num2 = 0.12f + Mathf.Clamp01((num - num3) / Mathf.Max(0.1f, num4 - num3)) * 0.83f + Mathf.Clamp01(throttle) * 0.05f;
			if (_shiftT > 0f)
			{
				num2 *= 0.8f;
			}
		}
		Rpm01 = Mathf.Lerp(Rpm01, Mathf.Clamp01(num2), dt * 9f);
	}

	private void OnCollisionEnter(Collision col)
	{
		if (vehicle == null || _rb == null || _rb.isKinematic || col.collider == null)
		{
			return;
		}
		Vector3 point = ((col.contactCount > 0) ? col.GetContact(0).point : col.collider.bounds.center);
		if (StreetBreakables.CarHit(vehicle, col.collider, _preVel, point, out var keep, out var damage))
		{
			_rb.linearVelocity = _preVel * keep;
			_rb.angularVelocity = _preAng;
			if (damage > 0f)
			{
				CarDamage.Of(vehicle).Hit(damage, point);
			}
			return;
		}
		float magnitude = col.relativeVelocity.magnitude;
		CityVehicle componentInParent = col.collider.GetComponentInParent<CityVehicle>();
		if (componentInParent != null && componentInParent != vehicle)
		{
			if (componentInParent.State == CityVehicle.Mode.Traffic && magnitude > 5.5f)
			{
				CityVehicles.KnockLoose(componentInParent, -col.relativeVelocity.normalized * Mathf.Min(magnitude, 20f) * 0.45f);
			}
			Crash(col, point, 0.85f);
			return;
		}
		if (magnitude >= 4f && Time.time >= _nextHit)
		{
			IDamageable componentInParent2 = col.collider.GetComponentInParent<IDamageable>();
			if (componentInParent2 != null && componentInParent2.IsAlive)
			{
				_nextHit = Time.time + 0.4f;
				componentInParent2.TakeDamage(magnitude * magnitude * 0.35f + magnitude * 2f, point, _rb.linearVelocity.normalized);
				CarDamage.Of(vehicle).Hit(1f + magnitude * 0.12f, point);
				return;
			}
		}
		if (!(col.collider.GetComponentInParent<CharacterController>() != null))
		{
			if (!Tumbling)
			{
				TripOnObstacle(col);
			}
			Crash(col, point, 1f);
		}
	}

	private void TripOnObstacle(Collision col)
	{
		if (TwoWheeler || col.contactCount == 0)
		{
			return;
		}
		Vector3 right = base.transform.right;
		float num = Vector3.Dot(_preVel, right);
		if (Mathf.Abs(num) < tripSlideSpeed)
		{
			return;
		}
		ContactPoint contact = col.GetContact(0);
		if (Mathf.Abs(contact.normal.y) > 0.6f || Vector3.Dot(contact.normal, right) * Mathf.Sign(num) > -0.5f)
		{
			return;
		}
		CityCarFactory.Model model = vehicle.Model;
		if (!(base.transform.InverseTransformPoint(contact.point).y > model.wheelRadius + 0.3f))
		{
			Vector3 origin = contact.point - contact.normal * 0.2f + Vector3.up * 1.2f;
			float y = base.transform.position.y;
			if (!Physics.Raycast(origin, Vector3.down, out var hitInfo, 2f, -5, QueryTriggerInteraction.Ignore) || !(hitInfo.point.y - y > 0.55f))
			{
				Trip((num > 0f) ? 1 : (-1), num, right, base.transform.forward);
			}
		}
	}

	private void OnCollisionStay(Collision col)
	{
		if (!Tumbling || vehicle == null || _rb == null || _rb.isKinematic || col.contactCount == 0 || col.collider == null || col.collider.GetComponentInParent<CharacterController>() != null)
		{
			return;
		}
		ContactPoint contact = col.GetContact(0);
		Vector3 vector = ((col.rigidbody != null) ? col.rigidbody.GetPointVelocity(contact.point) : Vector3.zero);
		Vector3 vector2 = _rb.GetPointVelocity(contact.point) - vector;
		Vector3 vector3 = Vector3.ProjectOnPlane(vector2, contact.normal);
		float magnitude = vector3.magnitude;
		if (contact.normal.y > 0.5f && tumbleDig > 0f)
		{
			Vector3 forward = base.transform.forward;
			Vector3 vector4 = vector3 - forward * Vector3.Dot(vector3, forward);
			float magnitude2 = vector4.magnitude;
			if (magnitude2 > 0.5f)
			{
				float fixedDeltaTime = Time.fixedDeltaTime;
				float num = col.impulse.magnitude / fixedDeltaTime;
				float num2 = Mathf.Min(tumbleDig * num, _rb.mass * magnitude2 / fixedDeltaTime * 0.25f);
				_rb.AddForceAtPosition(-vector4 / magnitude2 * num2, contact.point);
			}
		}
		if (magnitude > 2.5f)
		{
			_scrapeContact = Time.time;
			_scrapeSpeed = magnitude;
			_scrapeWear += magnitude * 0.1f * Time.fixedDeltaTime;
			if (_scrapeWear >= 1f)
			{
				CarDamage.Of(vehicle).Hit(_scrapeWear, contact.point);
				LastRollDamage += _scrapeWear;
				_scrapeWear = 0f;
			}
			if (Time.time >= _sparkT)
			{
				_sparkT = Time.time + 0.06f;
				CityCrashFX.Sparks(contact.point + contact.normal * 0.05f, vector2, Mathf.RoundToInt(Mathf.Lerp(3f, 12f, Mathf.Clamp01(magnitude / 15f))));
			}
		}
		if (col.impulse.magnitude / Mathf.Max(1f, _rb.mass) > 2.5f)
		{
			Crash(col, contact.point, 1f);
		}
	}

	private void UpdateScrape(float dt)
	{
		bool flag = Tumbling && Time.time - _scrapeContact < 0.12f;
		if (flag || (!(_scrape == null) && _scrape.isPlaying))
		{
			if (_scrape == null)
			{
				_scrape = base.gameObject.AddComponent<AudioSource>();
				_scrape.clip = CityCrashFX.ScrapeLoop;
				_scrape.loop = true;
				_scrape.playOnAwake = false;
				_scrape.spatialBlend = 1f;
				_scrape.minDistance = 4f;
				_scrape.maxDistance = 70f;
				_scrape.volume = 0f;
			}
			if (flag && !_scrape.isPlaying)
			{
				_scrape.Play();
			}
			float target = (flag ? (Mathf.Lerp(0.3f, 1f, Mathf.Clamp01(_scrapeSpeed / 14f)) * HUDAudio.Volume) : 0f);
			_scrape.volume = Mathf.MoveTowards(_scrape.volume, target, dt * (flag ? 8f : 3f));
			_scrape.pitch = Mathf.Lerp(0.75f, 1.25f, Mathf.Clamp01(_scrapeSpeed / 18f));
			if (!flag && _scrape.volume <= 0.001f)
			{
				_scrape.Stop();
			}
		}
	}

	private void Crash(Collision col, Vector3 point, float share)
	{
		if (Time.time > _crashUntil)
		{
			_crashPre = _preVel;
			_crashShare = share;
			_crashUntil = Time.time + 0.1f;
		}
		else
		{
			_crashShare = Mathf.Max(_crashShare, share);
		}
		_crashPoint = point;
		float a = col.impulse.magnitude / Mathf.Max(1f, _rb.mass);
		float magnitude = (_crashPre - _rb.linearVelocity).magnitude;
		TakeCrash(Mathf.Max(a, magnitude * 0.9f), share, point);
	}

	private void CrashFollowUp()
	{
		float dv = (_crashPre - _rb.linearVelocity).magnitude * 0.9f;
		TakeCrash(dv, _crashShare, _crashPoint);
	}

	private void TakeCrash(float dv, float share, Vector3 point)
	{
		float num = CarDamage.CrashDamage(dv, TwoWheeler) * share;
		bool flag = Tumbling && dv > 2f;
		bool roofOrSide = false;
		if (flag && vehicle.Model != null)
		{
			Vector3 vector = base.transform.InverseTransformPoint(point);
			roofOrSide = vector.y > vehicle.Model.belt - 0.05f || Mathf.Abs(vector.x) > vehicle.Model.width * 0.4f;
		}
		if (num < 0.5f)
		{
			if (flag)
			{
				OnTumbleHit(0f, point, roofOrSide);
			}
			return;
		}
		if (Time.time < _crashWindow)
		{
			if (num <= _crashTaken)
			{
				if (flag)
				{
					OnTumbleHit(0f, point, roofOrSide);
				}
				return;
			}
			float num2 = num - _crashTaken;
			_crashTaken = num;
			num = num2;
		}
		else
		{
			_crashWindow = Time.time + 0.2f;
			_crashTaken = num;
		}
		CarDamage.Of(vehicle).Hit(num, point);
		if (flag)
		{
			OnTumbleHit(num, point, roofOrSide);
		}
		if (!(num < 2.5f))
		{
			float num3 = Mathf.Clamp01(num / 35f);
			CityCrashFX.Sound(0, point, num3);
			CityCrashFX.Debris(point, _rb.linearVelocity, Mathf.RoundToInt(Mathf.Lerp(4f, 26f, num3)), new Color(0.32f, 0.33f, 0.36f));
			if (num > 10f)
			{
				CityCrashFX.Sparks(point, _rb.linearVelocity, Mathf.RoundToInt(Mathf.Lerp(8f, 30f, num3)));
			}
		}
	}

	private bool CastWheel(Vector3 origin, Vector3 dir, float len, out RaycastHit best)
	{
		best = default(RaycastHit);
		int num = Physics.RaycastNonAlloc(origin, dir, _hits, len, -5, QueryTriggerInteraction.Ignore);
		float num2 = float.MaxValue;
		bool result = false;
		for (int i = 0; i < num; i++)
		{
			Collider collider = _hits[i].collider;
			if (!(collider == null) && !(collider.attachedRigidbody == _rb) && collider.gameObject.layer != 9 && !(collider.GetComponentInParent<CityPlayerController>() != null) && _hits[i].distance < num2)
			{
				num2 = _hits[i].distance;
				best = _hits[i];
				result = true;
			}
		}
		return result;
	}

	public void Flip()
	{
		Vector3 vector = Vector3.ProjectOnPlane(base.transform.forward, Vector3.up);
		if (vector.sqrMagnitude < 0.01f)
		{
			vector = Vector3.forward;
		}
		_rb.linearVelocity = Vector3.zero;
		_rb.angularVelocity = Vector3.zero;
		Vector3 position = base.transform.position + Vector3.up * 1.2f;
		_rb.position = position;
		_rb.rotation = Quaternion.LookRotation(vector.normalized, Vector3.up);
		base.transform.SetPositionAndRotation(position, _rb.rotation);
		UpsideDownTime = 0f;
		EndTumble();
		TwoWheeling = false;
		RolloverRisk = 0f;
	}
}
