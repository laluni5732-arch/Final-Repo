using System;
using GameHUD;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CyberpunkCity;

[DisallowMultipleComponent]
public class CityPlayerDriver : MonoBehaviour
{
	[NonSerialized]
	public bool skipEntryAnimation;

	[NonSerialized]
	public bool scriptedInput;

	private CityPlayerController _pc;

	private CharacterController _cc;

	private CityInteractor _interactor;

	private PlayerHealth _health;

	private HeldItemController _held;

	private Vector3 _camLocalPos;

	private Quaternion _camLocalRot;

	private int _camMode;

	private int _enteredFrame = -1;

	private float _orbitYaw;

	private float _orbitPitch;

	private float _orbitIdle;

	private float _camYaw;

	private float _camDist;

	private float _enteredTime;

	private bool _camInit;

	private bool _wasArmed;

	private float _throttleIn;

	private float _brakeIn;

	private float _camYawVel;

	private float _camDistVel;

	private float _camDistWant;

	private float _pivotY;

	private float _pivotYVel;

	private float _camBlock = 1f;

	private float _camBlockVel;

	private Quaternion _seatRot;

	private AudioSource _engine;

	private AudioSource _horn;

	private static AudioClip _engineClip;

	private static AudioClip _hornClip;

	private static AudioClip _doorOpenClip;

	private static AudioClip _doorSlamClip;

	private CarEntry _entry;

	private Vector3 _entryCamPos;

	private Quaternion _entryCamRot;

	private bool _entryOpenSound;

	private bool _diedHooked;

	public const float RollHurtCap = 40f;

	public const float RollMinHealth = 5f;

	private float _rollHurt;

	private float _joltAmp;

	private float _joltEnd;

	private float _joltLen = 1f;

	private static readonly RaycastHit[] CamHits = new RaycastHit[16];

	private static readonly float[] CamRay = new float[5];

	public static CityPlayerDriver Local { get; private set; }

	public static CityVehicle LocalVehicle
	{
		get
		{
			if (!(Local != null))
			{
				return null;
			}
			return Local.Vehicle;
		}
	}

	public CityVehicle Vehicle { get; private set; }

	public bool InVehicle => Vehicle != null;

	public int Seat { get; private set; }

	public bool IsPassenger
	{
		get
		{
			if (InVehicle)
			{
				return Seat > 0;
			}
			return false;
		}
	}

	public int CameraMode
	{
		get
		{
			if (!Armed)
			{
				return _camMode;
			}
			return 2;
		}
	}

	public bool Armed
	{
		get
		{
			if (IsPassenger && _held != null)
			{
				return _held.HoldingWeapon;
			}
			return false;
		}
	}

	public float TimeInVehicle
	{
		get
		{
			if (!InVehicle)
			{
				return 0f;
			}
			return Time.time - _enteredTime;
		}
	}

	public bool Boarding => _entry != null;

	public CarEntry Entry => _entry;

	private static int CameraMask => -517;

	private static AudioClip DoorOpenSound
	{
		get
		{
			if (!(_doorOpenClip != null))
			{
				return _doorOpenClip = MakeDoor(slam: false);
			}
			return _doorOpenClip;
		}
	}

	private static AudioClip DoorSlam
	{
		get
		{
			if (!(_doorSlamClip != null))
			{
				return _doorSlamClip = MakeDoor(slam: true);
			}
			return _doorSlamClip;
		}
	}

	public static event Action<CityVehicle> VehicleChanged;

	public void AddLookKick(float up, float side)
	{
		_orbitPitch -= up;
		_orbitYaw += side;
		_orbitIdle = 0f;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Local = null;
		CityPlayerDriver.VehicleChanged = null;
	}

	private void Awake()
	{
		_pc = GetComponent<CityPlayerController>();
		_cc = GetComponent<CharacterController>();
		_health = GetComponent<PlayerHealth>();
		_held = GetComponent<HeldItemController>();
	}

	private void HookDied()
	{
		if (!_diedHooked)
		{
			if (_health == null)
			{
				_health = GetComponent<PlayerHealth>();
			}
			if (!(_health == null))
			{
				_health.Died += OnDied;
				_diedHooked = true;
			}
		}
	}

	private void Start()
	{
		HookDied();
	}

	private void OnEnable()
	{
		Local = this;
		HookDied();
		CityCarPhysics.RolledOver += OnRolledOver;
		CityCarPhysics.TumbleImpact += OnTumbleImpact;
	}

	private void OnDisable()
	{
		if (_diedHooked && _health != null)
		{
			_health.Died -= OnDied;
		}
		_diedHooked = false;
		CityCarPhysics.RolledOver -= OnRolledOver;
		CityCarPhysics.TumbleImpact -= OnTumbleImpact;
		if (InVehicle)
		{
			Exit();
		}
		if (Local == this)
		{
			Local = null;
		}
	}

	private void OnDied()
	{
		if (InVehicle)
		{
			Exit();
		}
	}

	private void OnRolledOver(CityCarPhysics car)
	{
		if (InVehicle && !(Vehicle == null) && !(Vehicle.Physics != car))
		{
			_rollHurt = 0f;
			Jolt(0.25f, 0.5f);
		}
	}

	private void OnTumbleImpact(CityCarPhysics car, float carDamage, Vector3 point)
	{
		if (!InVehicle || Vehicle == null || Vehicle.Physics != car)
		{
			return;
		}
		Jolt(Mathf.Clamp(carDamage / 10f, 0.25f, 1.1f), 0.45f);
		if (_health == null)
		{
			_health = GetComponent<PlayerHealth>();
		}
		if (!(_health == null) && _health.IsAlive)
		{
			float num = Mathf.Min(Mathf.Clamp(carDamage * 0.8f, 3f, 14f), 40f - _rollHurt, _health.Current - 5f);
			if (!(num <= 0.5f))
			{
				_rollHurt += num;
				Vector3 vector = base.transform.position - point;
				_health.TakeDamage(num, point, (vector.sqrMagnitude > 0.0001f) ? vector.normalized : Vector3.up);
			}
		}
	}

	public void Jolt(float amplitude, float seconds)
	{
		float num = Mathf.Max(0f, _joltEnd - Time.time) / Mathf.Max(0.05f, _joltLen);
		_joltAmp = Mathf.Max(_joltAmp * num, amplitude);
		_joltLen = Mathf.Max(0.05f, seconds);
		_joltEnd = Time.time + _joltLen;
	}

	private void ApplyJolt(ref Vector3 pos, ref Quaternion rot)
	{
		float num = _joltEnd - Time.time;
		if (!(num <= 0f))
		{
			float num2 = _joltAmp * (num / _joltLen);
			float num3 = Time.time * 31f;
			Vector3 vector = new Vector3(Mathf.PerlinNoise(num3, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, num3) - 0.5f, Mathf.PerlinNoise(num3, 5.1f) - 0.5f);
			pos += rot * (vector * (num2 * 0.22f));
			rot *= Quaternion.Euler(vector.y * num2 * 6f, vector.x * num2 * 6f, vector.z * num2 * 8f);
		}
	}

	public void Enter(CityVehicle v)
	{
		if (v == null || InVehicle)
		{
			return;
		}
		Vector3 position = base.transform.position;
		bool num = !skipEntryAnimation && v.Model != null && v.Model.door != null && v.Model.seats != null && (position - v.transform.position).sqrMagnitude < (v.Model.length + 4f) * (v.Model.length + 4f);
		Camera camera = ((_pc != null) ? _pc.playerCamera : null);
		Board(v, 0);
		if (num)
		{
			_entry = new CarEntry(v, position, v.Occupant != null);
			_entryOpenSound = false;
			if (camera != null)
			{
				_entryCamPos = camera.transform.position;
				_entryCamRot = camera.transform.rotation;
			}
			if (_entry.Carjack)
			{
				_entry.Announce();
			}
		}
		else
		{
			EnsureAudio(v);
		}
		v.SetLights(on: true);
		CityPlayerDriver.VehicleChanged?.Invoke(v);
	}

	private void FinishEntry(CityVehicle v)
	{
		_entry = null;
		v.DoorOpen = 0f;
		PlayAt(DoorSlam, v.transform.TransformPoint(v.Model.doorHinge), 0.9f);
		EnsureAudio(v);
		_enteredTime = Time.time;
	}

	public void EnterAsPassenger(CityVehicle v, int seat)
	{
		if (!(v == null) && !InVehicle && seat >= 1)
		{
			Board(v, seat);
			HUDHint("Riding along.");
			CityPlayerDriver.VehicleChanged?.Invoke(v);
		}
	}

	public void TakeWheel()
	{
		if (IsPassenger)
		{
			Seat = 0;
			_camInit = false;
			_enteredTime = Time.time;
			Vehicle.SetLights(on: true);
			if (_engine == null)
			{
				EnsureAudio(Vehicle);
			}
			CityVehicles.RaiseChanged(Vehicle);
			CityPlayerDriver.VehicleChanged?.Invoke(Vehicle);
		}
	}

	public void MoveToSeat(int seat)
	{
		if (IsPassenger && seat >= 1)
		{
			Seat = seat;
		}
	}

	private static void HUDHint(string text)
	{
		HUDMessages.Show(text, HUDTheme.Accent);
	}

	private void Board(CityVehicle v, int seat)
	{
		Vehicle = v;
		Seat = seat;
		_enteredFrame = Time.frameCount;
		_enteredTime = Time.time;
		if (_held == null)
		{
			_held = GetComponent<HeldItemController>();
		}
		if (_cc != null)
		{
			_cc.enabled = false;
		}
		Camera camera = ((_pc != null) ? _pc.playerCamera : null);
		if (camera != null)
		{
			_camLocalPos = camera.transform.localPosition;
			_camLocalRot = camera.transform.localRotation;
			_interactor = camera.GetComponent<CityInteractor>();
			if (_interactor != null)
			{
				_interactor.enabled = false;
			}
		}
		if (_pc != null && _pc.flashlight != null)
		{
			_pc.flashlight.enabled = false;
		}
		_camInit = false;
		_orbitYaw = (_orbitPitch = 0f);
		_throttleIn = (_brakeIn = 0f);
	}

	public void Exit(bool notify = true)
	{
		CityVehicle vehicle = Vehicle;
		if (vehicle == null)
		{
			return;
		}
		bool flag = Seat > 0;
		_entry = null;
		Vehicle = null;
		if (!flag)
		{
			if (vehicle.Physics != null)
			{
				vehicle.Physics.ResetInputs();
			}
			vehicle.Driven = false;
		}
		if (_engine != null)
		{
			UnityEngine.Object.Destroy(_engine);
		}
		if (_horn != null)
		{
			UnityEngine.Object.Destroy(_horn);
		}
		Vector3 position = ExitSpot(vehicle);
		Quaternion rotation = Quaternion.Euler(0f, vehicle.transform.eulerAngles.y, 0f);
		Camera camera = ((_pc != null) ? _pc.playerCamera : null);
		if (camera != null)
		{
			camera.transform.localPosition = _camLocalPos;
			camera.transform.localRotation = Quaternion.identity;
		}
		if (_interactor != null)
		{
			_interactor.enabled = true;
		}
		if (_pc != null)
		{
			_pc.Teleport(position, rotation);
		}
		else
		{
			base.transform.SetPositionAndRotation(position, rotation);
			if (_cc != null)
			{
				_cc.enabled = true;
			}
		}
		if (_cc != null)
		{
			_cc.enabled = true;
		}
		if (notify)
		{
			if (flag)
			{
				CityNet.RideExited?.Invoke(vehicle);
			}
			else
			{
				CityNet.DriveExited?.Invoke(vehicle);
			}
		}
		Seat = 0;
		CityVehicles.RaiseChanged(vehicle);
		CityPlayerDriver.VehicleChanged?.Invoke(null);
	}

	private Vector3 ExitSpot(CityVehicle v)
	{
		CityCarFactory.Model model = v.Model;
		Transform transform = v.transform;
		float num = 0.35f;
		float num2 = 1.8f;
		Vector3 vector = ((model.seats != null && Seat < model.seats.Length) ? model.seats[Seat] : model.driverEye);
		float num3 = ((vector.x < 0f) ? (-1f) : 1f);
		Vector3[] array = new Vector3[4]
		{
			new Vector3(num3 * (model.HalfWidth + 0.65f), 0f, vector.z - 0.18f),
			new Vector3((0f - num3) * (model.HalfWidth + 0.65f), 0f, vector.z - 0.18f),
			new Vector3(0f, 0f, 0f - (model.HalfLength + 0.8f)),
			new Vector3(0f, 0f, model.HalfLength + 0.8f)
		};
		foreach (Vector3 position in array)
		{
			Vector3 vector2 = transform.TransformPoint(position);
			vector2.y = transform.position.y + 0.05f;
			if (Physics.Raycast(vector2 + Vector3.up * 1.5f, Vector3.down, out var hitInfo, 3f, -5, QueryTriggerInteraction.Ignore))
			{
				vector2.y = hitInfo.point.y + 0.03f;
			}
			Vector3 start = vector2 + Vector3.up * (num + 0.05f);
			Vector3 end = vector2 + Vector3.up * (num2 - num);
			if (!Physics.CheckCapsule(start, end, num * 0.95f, -5, QueryTriggerInteraction.Ignore))
			{
				return vector2;
			}
		}
		return transform.position + Vector3.up * (model.height + 0.2f);
	}

	private void Update()
	{
		if (!InVehicle)
		{
			return;
		}
		CityVehicle vehicle = Vehicle;
		if (vehicle == null)
		{
			Vehicle = null;
			RestoreAfterLost();
			return;
		}
		if (IsPassenger)
		{
			PassengerUpdate(vehicle);
			return;
		}
		CityCarPhysics physics = vehicle.Physics;
		if (vehicle.State != CityVehicle.Mode.Local || physics == null)
		{
			Exit(notify: false);
			return;
		}
		if (_entry != null)
		{
			float t = _entry.T;
			if (!scriptedInput)
			{
				physics.throttle = 0f;
				physics.steer = 0f;
			}
			physics.brake = 1f;
			physics.handbrake = true;
			vehicle.Driven = true;
			vehicle.DoorOpen = _entry.DoorOpen(t);
			if (!_entryOpenSound && t >= _entry.WalkEnd + 0.06f)
			{
				_entryOpenSound = true;
				PlayAt(DoorOpenSound, vehicle.DoorHandleAt(0f), 0.6f);
			}
			if (_entry.Done)
			{
				physics.brake = 0f;
				physics.handbrake = false;
				FinishEntry(vehicle);
			}
			return;
		}
		float num = 0f;
		float num2 = 0f;
		float steer = 0f;
		bool handbrake = false;
		bool flag = false;
		bool flag2 = false;
		if (!CityPlayerController.UIWantsKeyboard)
		{
			_ = Keyboard.current;
		}
		if (!CityPlayerController.UIWantsKeyboard && Time.timeScale > 0f)
		{
			num = Keybinds.Axis(GameAction.Accelerate);
			num2 = Keybinds.Axis(GameAction.BrakeReverse);
			steer = Keybinds.Axis(GameAction.SteerRight) - Keybinds.Axis(GameAction.SteerLeft);
			steer = Mathf.Sign(steer) * Mathf.Pow(Mathf.Abs(steer), 1.35f);
			handbrake = Keybinds.Held(GameAction.Handbrake);
			flag2 = Keybinds.Held(GameAction.Horn);
			flag = Keybinds.Down(GameAction.ExitVehicle) && Time.frameCount != _enteredFrame;
			if (Keybinds.Down(GameAction.CarCamera))
			{
				_camMode = (_camMode + 1) % 3;
				_camInit = false;
			}
			if (Keybinds.Down(GameAction.Headlights))
			{
				vehicle.SetLights(!vehicle.LightsOn);
			}
			if (Keybinds.Down(GameAction.FlipCar))
			{
				if (physics.CanFlip)
				{
					physics.Flip();
				}
				else if (!physics.Overturned && CarDamage.IsBroken(vehicle))
				{
					CarDamage.BrokenInteract?.Invoke(vehicle);
				}
			}
		}
		Mouse current = Mouse.current;
		if (current != null && Cursor.lockState == CursorLockMode.Locked && !CityPlayerController.UIWantsCursor)
		{
			Vector2 vector = current.delta.ReadValue() * 0.12f * CityPlayerController.LookSensitivityScale;
			if (vector.sqrMagnitude > 0.01f)
			{
				_orbitIdle = 0f;
			}
			_orbitYaw += vector.x;
			_orbitPitch = Mathf.Clamp(_orbitPitch - vector.y * (CityPlayerController.InvertLookY ? (-1f) : 1f), -25f, 50f);
		}
		if (Cursor.lockState == CursorLockMode.Locked && !CityPlayerController.UIWantsCursor)
		{
			Vector2 vector2 = PadOrbit(1f);
			_orbitYaw += vector2.x;
			_orbitPitch = Mathf.Clamp(_orbitPitch - vector2.y, -25f, 50f);
		}
		if (CityPlayerController.UIWantsCursor)
		{
			num = 0f;
			num2 = 0.5f;
			steer = 0f;
		}
		if (scriptedInput)
		{
			num = physics.throttle;
		}
		else
		{
			float deltaTime = Time.deltaTime;
			_throttleIn = Mathf.MoveTowards(_throttleIn, num, deltaTime * ((num > _throttleIn) ? 4.5f : 8f));
			_brakeIn = Mathf.MoveTowards(_brakeIn, num2, deltaTime * ((num2 > _brakeIn) ? 6f : 10f));
			physics.throttle = _throttleIn;
			physics.brake = _brakeIn;
			physics.steer = steer;
			physics.handbrake = handbrake;
		}
		vehicle.Driven = true;
		if (_engine != null)
		{
			float num3 = Mathf.Clamp01(Mathf.Abs(physics.ForwardSpeed) / 35f);
			float num4 = ((vehicle.Model != null && vehicle.Model.twoWheeler) ? 1.45f : 1f);
			CarDamage carDamage = CarDamage.Peek(vehicle);
			CarDamage.Condition condition = ((carDamage != null) ? carDamage.State : CarDamage.Condition.Fine);
			float num5 = ((condition == CarDamage.Condition.Broken) ? 0.1f : ((carDamage != null && carDamage.Sputtering) ? 0.35f : 1f));
			_engine.pitch = Mathf.Lerp(_engine.pitch, (0.5f + physics.Rpm01 * 1.05f + num3 * 0.12f + num * 0.06f) * num4 * condition switch
			{
				CarDamage.Condition.Critical => 0.85f, 
				CarDamage.Condition.Broken => 0.45f, 
				_ => 1f, 
			}, Time.deltaTime * 8f);
			_engine.volume = Mathf.Lerp(_engine.volume, (0.12f + num * 0.16f + num3 * 0.08f) * num5, Time.deltaTime * ((num5 < 1f) ? 14f : 4f));
		}
		if (_horn != null)
		{
			if (flag2 && !_horn.isPlaying)
			{
				_horn.Play();
			}
			else if (!flag2 && _horn.isPlaying)
			{
				_horn.Stop();
			}
		}
		if (flag)
		{
			Exit();
		}
	}

	private void PassengerUpdate(CityVehicle v)
	{
		if (v.State == CityVehicle.Mode.Traffic)
		{
			Exit(notify: false);
			return;
		}
		if ((CityPlayerController.UIWantsKeyboard ? null : Keyboard.current) != null && Time.timeScale > 0f)
		{
			if (Keybinds.Down(GameAction.CarCamera))
			{
				_camMode = (_camMode + 1) % 3;
				_camInit = false;
			}
			if (Keybinds.Down(GameAction.TakeWheel) && v.DriverId == byte.MaxValue && !v.RequestPending)
			{
				CityVehicles.RequestWheel(v);
			}
			if (Keybinds.Down(GameAction.ExitVehicle) && Time.frameCount != _enteredFrame)
			{
				Exit();
				return;
			}
		}
		Mouse current = Mouse.current;
		if (current != null && Cursor.lockState == CursorLockMode.Locked && !CityPlayerController.UIWantsCursor)
		{
			float num = ((_pc != null) ? Mathf.Max(0.01f, _pc.lookZoomScale) : 1f);
			Vector2 vector = current.delta.ReadValue() * 0.12f * CityPlayerController.LookSensitivityScale * num;
			if (vector.sqrMagnitude > 0.01f)
			{
				_orbitIdle = 0f;
			}
			_orbitYaw += vector.x;
			_orbitPitch -= vector.y * (CityPlayerController.InvertLookY ? (-1f) : 1f);
		}
		if (Cursor.lockState == CursorLockMode.Locked && !CityPlayerController.UIWantsCursor)
		{
			Vector2 vector2 = PadOrbit((_pc != null) ? Mathf.Max(0.01f, _pc.lookZoomScale) : 1f);
			_orbitYaw += vector2.x;
			_orbitPitch -= vector2.y;
		}
		bool armed = Armed;
		if (armed)
		{
			_orbitYaw = Mathf.Clamp(Mathf.DeltaAngle(0f, _orbitYaw), -170f, 170f);
			_orbitPitch = Mathf.Clamp(_orbitPitch, -70f, 70f);
		}
		else
		{
			_orbitPitch = Mathf.Clamp(_orbitPitch, -25f, 50f);
		}
		if (armed != _wasArmed)
		{
			_camInit = false;
			_wasArmed = armed;
		}
	}

	private Vector2 PadOrbit(float zoom)
	{
		Vector2 padLook = Keybinds.PadLook;
		if (padLook.sqrMagnitude < 1E-06f)
		{
			return Vector2.zero;
		}
		_orbitIdle = 0f;
		float num = Mathf.Max(0.05f, Keybinds.PadLookSensitivity) * zoom * Time.deltaTime;
		return new Vector2(padLook.x * 170f * num, padLook.y * 115f * num * (Keybinds.PadInvertY ? (-1f) : 1f));
	}

	private void RestoreAfterLost()
	{
		Seat = 0;
		_entry = null;
		if (_cc != null)
		{
			_cc.enabled = true;
		}
		if (_interactor != null)
		{
			_interactor.enabled = true;
		}
		Camera camera = ((_pc != null) ? _pc.playerCamera : null);
		if (camera != null)
		{
			camera.transform.localPosition = _camLocalPos;
			camera.transform.localRotation = Quaternion.identity;
		}
		CityPlayerDriver.VehicleChanged?.Invoke(null);
	}

	private void LateUpdate()
	{
		if (!InVehicle || Vehicle == null)
		{
			return;
		}
		CityVehicle vehicle = Vehicle;
		if (_entry != null)
		{
			EntryLateUpdate(vehicle);
			return;
		}
		Transform transform = vehicle.transform;
		CityCarFactory.Model model = vehicle.Model;
		Vector3 vector = ((model.seats != null && Seat < model.seats.Length) ? (model.seats[Seat] - model.seats[0]) : Vector3.zero);
		Vector3 vector2 = model.driverEye + vector;
		base.transform.SetPositionAndRotation(transform.TransformPoint(new Vector3(vector2.x, 0.25f, vector2.z)), Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
		Camera camera = ((_pc != null) ? _pc.playerCamera : null);
		if (!(camera == null))
		{
			CarCamera(vehicle, out var camPos, out var camRot);
			ApplyJolt(ref camPos, ref camRot);
			camera.transform.SetPositionAndRotation(camPos, camRot);
		}
	}

	private void EntryLateUpdate(CityVehicle v)
	{
		float t = _entry.T;
		CarEntry.BodyPose bodyPose = _entry.PlayerPose(t);
		base.transform.SetPositionAndRotation(bodyPose.position + Vector3.up * 0.02f, Quaternion.Euler(0f, bodyPose.rotation.eulerAngles.y, 0f));
		Camera camera = ((_pc != null) ? _pc.playerCamera : null);
		if (!(camera == null))
		{
			_entry.Camera(out var position, out var lookAt);
			Quaternion b = Quaternion.LookRotation(lookAt - position, Vector3.up);
			float t2 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.6f));
			Vector3 vector = Vector3.Lerp(_entryCamPos, position, t2);
			Quaternion quaternion = Quaternion.Slerp(_entryCamRot, b, t2);
			float num = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_entry.End - 0.6f, _entry.End, t));
			if (num > 0f)
			{
				CarCamera(v, out var camPos, out var camRot);
				vector = Vector3.Lerp(vector, camPos, num);
				quaternion = Quaternion.Slerp(quaternion, camRot, num);
			}
			camera.transform.SetPositionAndRotation(vector, quaternion);
		}
	}

	private void CarCamera(CityVehicle v, out Vector3 camPos, out Quaternion camRot)
	{
		Transform transform = v.transform;
		CityCarFactory.Model model = v.Model;
		Vector3 vector = ((model.seats != null && Seat < model.seats.Length) ? (model.seats[Seat] - model.seats[0]) : Vector3.zero);
		Vector3 vector2 = model.driverEye + vector;
		if (Armed)
		{
			camPos = transform.TransformPoint(vector2 + new Vector3(0f, 0.02f, 0.02f));
			Quaternion quaternion = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
			camRot = quaternion * Quaternion.Euler(_orbitPitch, _orbitYaw, 0f);
			return;
		}
		float deltaTime = Time.deltaTime;
		if (_camMode == 2)
		{
			Transform rideFrame = v.RideFrame;
			camPos = rideFrame.TransformPoint(vector2 + new Vector3(model.twoWheeler ? 0f : 0.06f, 0.02f, 0.05f));
			Quaternion rotation = rideFrame.rotation;
			Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
			Quaternion quaternion2 = ((forward.sqrMagnitude > 0.001f) ? Quaternion.Slerp(rotation, Quaternion.LookRotation(forward, Vector3.up), 0.45f) : rotation);
			if (!_camInit)
			{
				_seatRot = quaternion2;
				_camInit = true;
			}
			_seatRot = Quaternion.Slerp(_seatRot, quaternion2, 1f - Mathf.Exp((0f - deltaTime) * 18f));
			Vector3 vector3 = Vector3.ProjectOnPlane(transform.forward, _seatRot * Vector3.up);
			if (vector3.sqrMagnitude > 0.0001f)
			{
				_seatRot = Quaternion.LookRotation(vector3.normalized, _seatRot * Vector3.up);
			}
			camRot = _seatRot * Quaternion.Euler(4f + _orbitPitch * 0.6f, Mathf.Clamp(_orbitYaw, -110f, 110f), 0f);
			_orbitIdle += deltaTime;
			if (_orbitIdle > 1.2f)
			{
				_orbitYaw = Mathf.Lerp(_orbitYaw, 0f, deltaTime * 3f);
				_orbitPitch = Mathf.Lerp(_orbitPitch, 0f, deltaTime * 3f);
			}
			return;
		}
		Vector3 velocity = v.Velocity;
		float magnitude = new Vector3(velocity.x, 0f, velocity.z).magnitude;
		float num = ((_camMode == 0) ? 6.2f : 9.5f) + model.length * 0.25f + Mathf.Clamp((magnitude - 8f) * 0.045f, 0f, 1.3f);
		float num2 = ((_camMode == 0) ? 1.9f : 2.8f);
		Vector3 vector4 = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
		float num3 = ((vector4.sqrMagnitude > 0.04f) ? (Mathf.Atan2(vector4.x, vector4.z) * 57.29578f) : _camYaw);
		float num4 = ((v.Physics != null) ? v.Physics.ForwardSpeed : Vector3.Dot(velocity, transform.forward));
		float num5 = num3;
		bool flag = v.Physics != null && v.Physics.enabled && v.Physics.Tumbling;
		if (flag)
		{
			num5 = ((magnitude > 5f) ? (Mathf.Atan2(velocity.x, velocity.z) * 57.29578f) : _camYaw);
		}
		else if (num4 > 4f && magnitude > 0.1f)
		{
			float target = Mathf.Atan2(velocity.x, velocity.z) * 57.29578f;
			num5 = num3 + Mathf.DeltaAngle(num3, target) * Mathf.Clamp01((num4 - 4f) / 10f) * 0.35f;
		}
		Vector3 vector5 = transform.position;
		if (transform.up.y < 0.7f && v.Body != null)
		{
			Vector3 worldCenterOfMass = v.Body.worldCenterOfMass;
			vector5 = new Vector3(worldCenterOfMass.x, Mathf.Min(transform.position.y, worldCenterOfMass.y - 0.45f), worldCenterOfMass.z);
		}
		Vector3 vector6 = vector5 + Vector3.up * (model.height * 0.75f + 0.25f);
		if (!_camInit)
		{
			_camYaw = num5;
			_camYawVel = 0f;
			_camDist = (_camDistWant = num);
			_camDistVel = 0f;
			_pivotY = vector6.y;
			_pivotYVel = 0f;
			_camBlock = 1f;
			_camBlockVel = 0f;
			_camInit = true;
		}
		if (deltaTime > 0f)
		{
			float smoothTime = (flag ? 0.6f : Mathf.Lerp(0.34f, 0.16f, Mathf.Clamp01(magnitude / 28f)));
			_camYaw = Mathf.SmoothDampAngle(_camYaw, num5, ref _camYawVel, smoothTime, flag ? 240f : 720f, deltaTime);
			_camDistWant = Mathf.SmoothDamp(_camDistWant, num, ref _camDistVel, 0.6f, 20f, deltaTime);
			_pivotY = Mathf.SmoothDamp(_pivotY, vector6.y, ref _pivotYVel, 0.11f, 60f, deltaTime);
			if (Mathf.Abs(_pivotY - vector6.y) > 2.5f)
			{
				_pivotY = vector6.y + Mathf.Sign(_pivotY - vector6.y) * 2.5f;
			}
		}
		_orbitIdle += deltaTime;
		if (_orbitIdle > 1.6f)
		{
			_orbitYaw = Mathf.LerpAngle(_orbitYaw, 0f, deltaTime * 2.5f);
			_orbitPitch = Mathf.Lerp(_orbitPitch, 0f, deltaTime * 2.5f);
		}
		float y = _camYaw + _orbitYaw;
		float x = 9f + _orbitPitch;
		Vector3 vector7 = new Vector3(vector6.x, _pivotY, vector6.z);
		Quaternion quaternion3 = Quaternion.Euler(x, y, 0f);
		Vector3 vector8 = vector7 - quaternion3 * Vector3.forward * _camDistWant + Vector3.up * (num2 - 1.2f) - vector7;
		float magnitude2 = vector8.magnitude;
		Vector3 vector9 = vector8 / Mathf.Max(magnitude2, 0.001f);
		float num6 = CameraBlocked(v, vector7, vector9, quaternion3, magnitude2) / Mathf.Max(magnitude2, 0.001f);
		if (deltaTime > 0f)
		{
			_camBlock = ((num6 < _camBlock) ? Mathf.SmoothDamp(_camBlock, num6, ref _camBlockVel, 0.05f, 100f, deltaTime) : Mathf.SmoothDamp(_camBlock, num6, ref _camBlockVel, 0.45f, 100f, deltaTime));
		}
		_camBlock = Mathf.Min(_camBlock, Mathf.Max(num6, 0.06f) + 0.04f);
		_camDist = magnitude2 * Mathf.Clamp(_camBlock, 0.06f, 1f);
		camPos = vector7 + vector9 * _camDist;
		camRot = Quaternion.LookRotation(vector7 + Vector3.up * 0.2f - camPos, Vector3.up);
	}

	private float CameraBlocked(CityVehicle v, Vector3 pivot, Vector3 dir, Quaternion rot, float want)
	{
		Vector3 vector = rot * Vector3.right;
		Vector3 vector2 = rot * Vector3.up;
		float[] camRay = CamRay;
		for (int i = 0; i < 5; i++)
		{
			Vector3 vector3 = i switch
			{
				4 => -vector2 * 0.45f * 0.8f, 
				3 => vector2 * 0.45f * 0.8f, 
				2 => -vector * 0.45f, 
				1 => vector * 0.45f, 
				_ => Vector3.zero, 
			};
			Vector3 vector4 = pivot + vector3 * 0.25f;
			Vector3 vector5 = pivot + dir * want + vector3 - vector4;
			float magnitude = vector5.magnitude;
			camRay[i] = want;
			if (magnitude < 0.01f)
			{
				continue;
			}
			int num = Physics.RaycastNonAlloc(vector4, vector5 / magnitude, CamHits, magnitude, CameraMask, QueryTriggerInteraction.Ignore);
			float num2 = magnitude;
			for (int j = 0; j < num; j++)
			{
				Collider collider = CamHits[j].collider;
				if (!(collider == null) && !(collider.attachedRigidbody == v.Body) && !collider.transform.IsChildOf(base.transform) && !(collider.GetComponentInParent<CityVehicle>() != null) && CamHits[j].distance < num2)
				{
					num2 = CamHits[j].distance;
				}
			}
			camRay[i] = num2 / magnitude * want;
		}
		for (int k = 1; k < 5; k++)
		{
			int num3 = k;
			while (num3 > 0 && camRay[num3] < camRay[num3 - 1])
			{
				float num4 = camRay[num3];
				camRay[num3] = camRay[num3 - 1];
				camRay[num3 - 1] = num4;
				num3--;
			}
		}
		float num5 = camRay[2];
		if (num5 >= want - 0.01f)
		{
			return want;
		}
		return Mathf.Max(0.3f, num5 - 0.25f);
	}

	private static void PlayAt(AudioClip clip, Vector3 at, float volume)
	{
		if (!(clip == null))
		{
			AudioSource.PlayClipAtPoint(clip, at, volume * HUDAudio.Volume);
		}
	}

	private static AudioClip MakeDoor(bool slam)
	{
		int num = (int)(44100f * (slam ? 0.5f : 0.32f));
		float[] array = new float[num];
		System.Random random = new System.Random(slam ? 91 : 37);
		float num2 = 0f;
		for (int i = 0; i < num; i++)
		{
			float num3 = (float)i / 44100f;
			num2 = Mathf.Lerp(num2, (float)random.NextDouble() * 2f - 1f, slam ? 0.12f : 0.35f);
			float num7;
			if (slam)
			{
				float num4 = Mathf.Sin(MathF.PI * 2f * (78f - num3 * 50f) * num3) * Mathf.Exp((0f - num3) * 14f);
				float num5 = Mathf.Sin(MathF.PI * 460f * num3) * Mathf.Exp((0f - num3) * 22f) * 0.35f;
				float num6 = num2 * Mathf.Exp((0f - num3) * 40f) * 0.9f + ((num3 > 0.012f) ? (Mathf.Sin(MathF.PI * 3200f * num3) * Mathf.Exp((0f - (num3 - 0.012f)) * 90f) * 0.25f) : 0f);
				num7 = num4 * 0.95f + num5 + num6;
			}
			else
			{
				float num8 = num2 * Mathf.Exp((0f - num3) * 70f) + ((num3 > 0.05f) ? (num2 * Mathf.Exp((0f - (num3 - 0.05f)) * 60f) * 0.6f) : 0f);
				float num9 = (float)(random.NextDouble() * 2.0 - 1.0) * Mathf.Exp((0f - Mathf.Abs(num3 - 0.14f)) * 30f) * 0.18f;
				num7 = num8 * 0.7f + num9 + Mathf.Sin(MathF.PI * 280f * num3) * Mathf.Exp((0f - num3) * 30f) * 0.2f;
			}
			array[i] = Mathf.Clamp(num7 * Mathf.Clamp01((float)(num - i) / 441f), -1f, 1f);
		}
		AudioClip audioClip = AudioClip.Create(slam ? "Car Door Slam" : "Car Door Open", num, 1, 44100, stream: false);
		audioClip.SetData(array, 0);
		audioClip.hideFlags = HideFlags.DontSave;
		return audioClip;
	}

	private void EnsureAudio(CityVehicle v)
	{
		if (_engineClip == null)
		{
			_engineClip = MakeEngine();
		}
		if (_hornClip == null)
		{
			_hornClip = MakeHorn();
		}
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

	private static AudioClip MakeEngine()
	{
		int num = 22050;
		float[] array = new float[num];
		System.Random random = new System.Random(7);
		float num2 = 0f;
		for (int i = 0; i < num; i++)
		{
			float num3 = (float)i / 22050f;
			float num4 = 50f;
			float num5 = Mathf.Sin(MathF.PI * 2f * num4 * num3) * 0.5f + Mathf.Sin(MathF.PI * 2f * num4 * 2f * num3) * 0.3f + Mathf.Sin(MathF.PI * 2f * num4 * 3f * num3) * 0.12f + Mathf.Sign(Mathf.Sin(MathF.PI * 2f * num4 * 0.5f * num3)) * 0.08f;
			num2 += ((float)random.NextDouble() * 2f - 1f - num2) * 0.05f;
			array[i] = (num5 * 0.7f + num2 * 0.6f) * 0.5f;
		}
		AudioClip audioClip = AudioClip.Create("Engine", num, 1, 22050, stream: false);
		audioClip.SetData(array, 0);
		return audioClip;
	}

	private static AudioClip MakeHorn()
	{
		int num = 11025;
		float[] array = new float[num];
		for (int i = 0; i < num; i++)
		{
			float num2 = (float)i / 22050f;
			float num3 = Mathf.Sin(MathF.PI * 820f * num2);
			float num4 = Mathf.Sin(MathF.PI * 1020f * num2);
			array[i] = Mathf.Clamp((num3 + num4) * 0.9f, -0.6f, 0.6f);
		}
		AudioClip audioClip = AudioClip.Create("Horn", num, 1, 22050, stream: false);
		audioClip.SetData(array, 0);
		return audioClip;
	}
}
