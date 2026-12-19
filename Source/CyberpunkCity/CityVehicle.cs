using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity;

[DisallowMultipleComponent]
public class CityVehicle : CityInteractable
{
	public enum Mode
	{
		Traffic,
		Local,
		Remote
	}

	private struct Snap
	{
		public float t;

		public Vector3 pos;

		public Quaternion rot;

		public Vector3 vel;

		public float steer;
	}

	public static readonly List<CityVehicle> All = new List<CityVehicle>();

	public static Func<CityVehicle, string> LockedReason;

	[NonSerialized]
	public bool scriptedPose;

	[NonSerialized]
	public CityInteractable interactionProxy;

	[NonSerialized]
	public GameObject Occupant;

	internal CityTrafficSystem.GroundCar TrafficCar;

	private byte[] _passengers;

	private Transform _steeringWheel;

	private Transform _lean;

	private float _leanAngle;

	private float _leanYaw;

	private bool _leanInit;

	private Renderer _body;

	private Renderer _lod;

	private Renderer _pool;

	private readonly Transform[] _wheels = new Transform[4];

	private Material[] _slots;

	private Material[] _bodyMats;

	private Material[] _lodMats;

	private int[] _tailBody;

	private int[] _tailLod;

	private int[] _headBody;

	private int[] _headLod;

	private bool _braking;

	private bool _lightsOn = true;

	private float _spin;

	private float _steer;

	private Collider[] _colliders;

	private readonly List<Snap> _snaps = new List<Snap>(8);

	private const float RemoteDelay = 0.12f;

	public const float DoorMaxAngle = 68f;

	private Transform _door;

	private Renderer _doorR;

	private Renderer _openingR;

	private float _doorOpen;

	private float _pendingFor;

	private string Locked
	{
		get
		{
			if (Driven || LockedReason == null)
			{
				return null;
			}
			return LockedReason(this);
		}
	}

	public int NetIndex { get; internal set; } = -1;

	public CityCarFactory.Model Model { get; private set; }

	public Mode State { get; private set; }

	public Rigidbody Body { get; private set; }

	public CityCarPhysics Physics { get; private set; }

	public byte OwnerId { get; internal set; } = byte.MaxValue;

	public bool Driven { get; internal set; }

	public bool DrivenLocally
	{
		get
		{
			if (Driven && State == Mode.Local && CityPlayerDriver.Local != null)
			{
				return CityPlayerDriver.Local.Vehicle == this;
			}
			return false;
		}
	}

	public Vector3 Velocity { get; internal set; }

	public float Speed => Velocity.magnitude;

	public float IdleTime { get; internal set; }

	public bool RequestPending { get; internal set; }

	public int SeatCount
	{
		get
		{
			if (Model == null)
			{
				return 1;
			}
			return Model.SeatCount;
		}
	}

	public byte DriverId
	{
		get
		{
			if (Driven)
			{
				if (State != Mode.Local)
				{
					return OwnerId;
				}
				return CityNet.LocalId;
			}
			return byte.MaxValue;
		}
	}

	public bool HasPassengers { get; private set; }

	public Transform RideFrame
	{
		get
		{
			if (!(_lean != null))
			{
				return base.transform;
			}
			return _lean;
		}
	}

	public float LeanAngle => _leanAngle;

	public Transform SteeringWheel => _steeringWheel;

	public float DoorOpen
	{
		get
		{
			return _doorOpen;
		}
		set
		{
			_doorOpen = Mathf.Clamp(value, 0f, 1.1f);
			bool flag = _doorOpen > 0.0005f;
			if (Model == null || Model.door == null)
			{
				return;
			}
			if (_door == null)
			{
				if (!flag)
				{
					return;
				}
				GameObject gameObject = new GameObject("Driver Door");
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				gameObject.transform.localPosition = Model.doorHinge;
				gameObject.AddComponent<MeshFilter>().sharedMesh = Model.door;
				_doorR = gameObject.AddComponent<MeshRenderer>();
				_doorR.sharedMaterials = CityCarFactory.Model.Materials(Model.doorSlots, _slots);
				_door = gameObject.transform;
				GameObject gameObject2 = new GameObject("Door Opening");
				gameObject2.transform.SetParent(base.transform, worldPositionStays: false);
				gameObject2.AddComponent<MeshFilter>().sharedMesh = Model.doorOpening;
				_openingR = gameObject2.AddComponent<MeshRenderer>();
				_openingR.sharedMaterials = CityCarFactory.Model.Materials(Model.doorOpeningSlots, _slots);
				_openingR.shadowCastingMode = ShadowCastingMode.Off;
			}
			_door.localRotation = Quaternion.Euler(0f, _doorOpen * 68f, 0f);
			if (_doorR.enabled != flag)
			{
				_doorR.enabled = flag;
				_openingR.enabled = flag;
			}
		}
	}

	public IReadOnlyList<Collider> Colliders => _colliders;

	public bool DistantTraffic { get; private set; }

	public bool CanRide
	{
		get
		{
			if (Driven && !DrivenLocally && CityNet.RideRequest != null && FreePassengerSeat() >= 0)
			{
				return Speed < 4f;
			}
			return false;
		}
	}

	public override string Prompt
	{
		get
		{
			if (interactionProxy != null)
			{
				return interactionProxy.Prompt;
			}
			if (RequestPending)
			{
				return "...";
			}
			if (Driven)
			{
				if (CanRide)
				{
					return "Ride along";
				}
				if (FreePassengerSeat() >= 0 || CityNet.RideRequest == null)
				{
					if (!(Speed >= 4f) || CityNet.RideRequest == null)
					{
						return "Someone's driving this";
					}
					return "Too fast to get in";
				}
				return "No free seats";
			}
			if (State == Mode.Traffic)
			{
				if (!(Speed > 3f))
				{
					return "Steal car";
				}
				return "Too fast to grab";
			}
			if (scriptedPose)
			{
				return "...";
			}
			if (TowPrompt(out var prompt))
			{
				return prompt;
			}
			object obj = Locked;
			if (obj == null)
			{
				if (!(Occupant != null))
				{
					return "Drive";
				}
				obj = "Pull the driver out";
			}
			return (string)obj;
		}
	}

	public bool LightsOn => _lightsOn;

	public bool Braking => _braking;

	public float Steer => _steer;

	public byte Passenger(int seat)
	{
		if (_passengers == null || seat < 1 || seat - 1 >= _passengers.Length)
		{
			return byte.MaxValue;
		}
		return _passengers[seat - 1];
	}

	public int SeatOf(byte id)
	{
		if (id == byte.MaxValue)
		{
			return -1;
		}
		if (DriverId == id)
		{
			return 0;
		}
		if (_passengers != null)
		{
			for (int i = 0; i < _passengers.Length; i++)
			{
				if (_passengers[i] == id)
				{
					return i + 1;
				}
			}
		}
		return -1;
	}

	public int FreePassengerSeat()
	{
		if (_passengers != null)
		{
			for (int i = 0; i < _passengers.Length; i++)
			{
				if (_passengers[i] == byte.MaxValue)
				{
					return i + 1;
				}
			}
		}
		return -1;
	}

	public Vector3 SeatPosition(int seat)
	{
		return RideFrame.TransformPoint(Model.seats[Mathf.Clamp(seat, 0, Model.seats.Length - 1)]);
	}

	public static CityVehicle Create(CityCarFactory.Model model, Material paint, Material roof, bool darkRims, Transform parent, string name)
	{
		GameObject obj = new GameObject(name);
		obj.transform.SetParent(parent, worldPositionStays: false);
		CityVehicle cityVehicle = obj.AddComponent<CityVehicle>();
		cityVehicle.Build(model, paint, roof, darkRims);
		return cityVehicle;
	}

	private void Build(CityCarFactory.Model model, Material paint, Material roof, bool darkRims)
	{
		Model = model;
		_slots = CityCarFactory.SlotMaterials(paint, roof, lightsOn: true, darkRims);
		_bodyMats = CityCarFactory.Model.Materials(model.bodySlots, _slots);
		Material[] array = (Material[])_slots.Clone();
		array[2] = CityRuntimeMaterials.Glass;
		_lodMats = CityCarFactory.Model.Materials(model.lodSlots, array);
		_passengers = new byte[Mathf.Max(0, model.SeatCount - 1)];
		for (int i = 0; i < _passengers.Length; i++)
		{
			_passengers[i] = byte.MaxValue;
		}
		_tailBody = SlotIndices(model.bodySlots, CityCarFactory.Slot.Tail);
		_tailLod = SlotIndices(model.lodSlots, CityCarFactory.Slot.Tail);
		_headBody = SlotIndices(model.bodySlots, CityCarFactory.Slot.Head);
		_headLod = SlotIndices(model.lodSlots, CityCarFactory.Slot.Head);
		if (model.twoWheeler)
		{
			_lean = new GameObject("Lean").transform;
			_lean.SetParent(base.transform, worldPositionStays: false);
		}
		Transform rideFrame = RideFrame;
		_body = Part("Body", model.body, _bodyMats, (!model.twoWheeler) ? ShadowCastingMode.On : ShadowCastingMode.TwoSided, rideFrame);
		for (int j = 0; j < 4; j++)
		{
			if (model.HasWheel(j))
			{
				string text = ((!model.twoWheeler) ? (j switch
				{
					0 => "Wheel FL", 
					1 => "Wheel FR", 
					2 => "Wheel RL", 
					_ => "Wheel RR", 
				}) : ((j < 2) ? "Front Wheel" : "Rear Wheel"));
				GameObject gameObject = new GameObject(text);
				gameObject.transform.SetParent(rideFrame, worldPositionStays: false);
				gameObject.transform.localPosition = model.WheelVisualPosition(j);
				gameObject.transform.localRotation = Quaternion.Euler(0f, (j % 2 == 0) ? 180f : 0f, 0f);
				gameObject.AddComponent<MeshFilter>().sharedMesh = model.WheelMesh(j, out var slots);
				MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
				meshRenderer.sharedMaterials = CityCarFactory.Model.Materials(slots, _slots);
				meshRenderer.shadowCastingMode = (model.twoWheeler ? ShadowCastingMode.On : ShadowCastingMode.Off);
				_wheels[j] = gameObject.transform;
			}
		}
		Renderer renderer = null;
		if (model.steeringWheel != null)
		{
			GameObject gameObject2 = new GameObject(model.twoWheeler ? "Handlebars" : "Steering Wheel");
			gameObject2.transform.SetParent(rideFrame, worldPositionStays: false);
			gameObject2.transform.localPosition = model.wheelCenter;
			gameObject2.transform.localRotation = model.wheelRotation;
			gameObject2.AddComponent<MeshFilter>().sharedMesh = model.steeringWheel;
			renderer = gameObject2.AddComponent<MeshRenderer>();
			renderer.sharedMaterials = CityCarFactory.Model.Materials(model.steeringSlots, _slots);
			renderer.shadowCastingMode = ShadowCastingMode.Off;
			_steeringWheel = gameObject2.transform;
		}
		_lod = Part("LOD", model.lod, _lodMats, ShadowCastingMode.Off, rideFrame);
		Renderer renderer2 = Part("Contact Shadow", model.shadow, new Material[1] { CityRuntimeMaterials.ContactShadow }, ShadowCastingMode.Off);
		renderer2.receiveShadows = false;
		_pool = Part("Headlight Pool", model.lightPool, new Material[1] { CityRuntimeMaterials.HeadlightPool }, ShadowCastingMode.Off);
		_pool.receiveShadows = false;
		LODGroup lODGroup = base.gameObject.AddComponent<LODGroup>();
		List<Renderer> list = new List<Renderer> { _body, renderer2, _pool };
		if (renderer != null)
		{
			list.Add(renderer);
		}
		Transform[] wheels = _wheels;
		foreach (Transform transform in wheels)
		{
			if (transform != null)
			{
				list.Add(transform.GetComponent<Renderer>());
			}
		}
		lODGroup.SetLODs(new LOD[2]
		{
			new LOD(0.055f, list.ToArray()),
			new LOD(0.006f, new Renderer[2] { _lod, renderer2 })
		});
		lODGroup.RecalculateBounds();
		BoxCollider boxCollider = base.gameObject.AddComponent<BoxCollider>();
		boxCollider.center = model.lowerBox.center;
		boxCollider.size = model.lowerBox.size;
		BoxCollider boxCollider2 = base.gameObject.AddComponent<BoxCollider>();
		boxCollider2.center = model.cabinBox.center;
		boxCollider2.size = model.cabinBox.size;
		_colliders = new Collider[2] { boxCollider, boxCollider2 };
		Body = base.gameObject.AddComponent<Rigidbody>();
		Body.mass = model.mass;
		Body.isKinematic = true;
		Body.interpolation = RigidbodyInterpolation.None;
		Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
		Body.centerOfMass = new Vector3(0f, model.wheelRadius + 0.12f, 0.08f);
		Body.excludeLayers = 512;
		LayerMask excludeLayers = (boxCollider2.excludeLayers = 512);
		boxCollider.excludeLayers = excludeLayers;
		All.Add(this);
	}

	private static int[] SlotIndices(CityCarFactory.Slot[] slots, CityCarFactory.Slot want)
	{
		List<int> list = new List<int>();
		for (int i = 0; i < slots.Length; i++)
		{
			if (slots[i] == want)
			{
				list.Add(i);
			}
		}
		return list.ToArray();
	}

	private Renderer Part(string n, Mesh mesh, Material[] mats, ShadowCastingMode shadows, Transform parent = null)
	{
		GameObject obj = new GameObject(n);
		obj.transform.SetParent((parent != null) ? parent : base.transform, worldPositionStays: false);
		obj.AddComponent<MeshFilter>().sharedMesh = mesh;
		MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
		meshRenderer.sharedMaterials = mats;
		meshRenderer.shadowCastingMode = shadows;
		return meshRenderer;
	}

	private void OnDestroy()
	{
		All.Remove(this);
	}

	public Vector3 DoorPointAt(Vector3 shutLocal, float open)
	{
		return Model.doorHinge + Quaternion.Euler(0f, Mathf.Clamp(open, 0f, 1.1f) * 68f, 0f) * (shutLocal - Model.doorHinge);
	}

	public Vector3 DoorHandleAt(float open)
	{
		return base.transform.TransformPoint(DoorPointAt(Model.doorHandle, open));
	}

	internal void SetDistantTraffic(bool far)
	{
		if (far == DistantTraffic || _colliders == null)
		{
			return;
		}
		DistantTraffic = far;
		Collider[] colliders = _colliders;
		foreach (Collider collider in colliders)
		{
			if (collider != null)
			{
				collider.enabled = !far;
			}
		}
	}

	public Transform Wheel(int i)
	{
		return _wheels[i];
	}

	private bool TowPrompt(out string prompt)
	{
		prompt = null;
		if (State != Mode.Local || Driven || scriptedPose || Locked != null || !CarDamage.IsBroken(this) || CarDamage.BrokenPrompt == null)
		{
			return false;
		}
		prompt = CarDamage.BrokenPrompt(this);
		return !string.IsNullOrEmpty(prompt);
	}

	public override void Interact()
	{
		if (interactionProxy != null)
		{
			interactionProxy.Interact();
		}
		else
		{
			if (RequestPending)
			{
				return;
			}
			if (Driven)
			{
				if (CanRide)
				{
					CityVehicles.RequestRide(this);
				}
			}
			else if (!scriptedPose && Locked == null && (State != Mode.Traffic || !(Speed > 3f)))
			{
				if (TowPrompt(out var _))
				{
					CarDamage.BrokenInteract?.Invoke(this);
				}
				else
				{
					CityVehicles.RequestDrive(this);
				}
			}
		}
	}

	internal void SetPassengers(byte[] ids)
	{
		bool flag = false;
		for (int i = 0; i < _passengers.Length; i++)
		{
			_passengers[i] = ((ids != null && i < ids.Length) ? ids[i] : byte.MaxValue);
			flag |= _passengers[i] != byte.MaxValue;
		}
		HasPassengers = flag;
	}

	public void SetPassengersQuiet(byte[] ids)
	{
		SetPassengers(ids);
	}

	public byte[] PassengerIds()
	{
		return (byte[])_passengers.Clone();
	}

	public void SetBraking(bool on)
	{
		if (on != _braking)
		{
			_braking = on;
			RefreshLamps();
		}
	}

	public void SetLights(bool on)
	{
		if (on != _lightsOn)
		{
			_lightsOn = on;
			if (_pool != null)
			{
				_pool.enabled = on;
			}
			RefreshLamps();
		}
	}

	private void RefreshLamps()
	{
		Material material = (_braking ? CityRuntimeMaterials.TailBrake : (_lightsOn ? CityRuntimeMaterials.TailOn : CityRuntimeMaterials.TailOff));
		Material material2 = (_lightsOn ? CityRuntimeMaterials.HeadlightOn : CityRuntimeMaterials.HeadlightOff);
		int[] tailBody = _tailBody;
		foreach (int num in tailBody)
		{
			_bodyMats[num] = material;
		}
		tailBody = _headBody;
		foreach (int num2 in tailBody)
		{
			_bodyMats[num2] = material2;
		}
		tailBody = _tailLod;
		foreach (int num3 in tailBody)
		{
			_lodMats[num3] = material;
		}
		tailBody = _headLod;
		foreach (int num4 in tailBody)
		{
			_lodMats[num4] = material2;
		}
		_body.sharedMaterials = _bodyMats;
		_lod.sharedMaterials = _lodMats;
	}

	public void Restyle(Material paint, Material rim, Material glass)
	{
		if (_slots == null || Model == null)
		{
			return;
		}
		if (paint != null)
		{
			_slots[0] = paint;
			_slots[1] = paint;
		}
		if (rim != null)
		{
			_slots[13] = rim;
		}
		if (glass != null)
		{
			_slots[2] = glass;
		}
		_bodyMats = CityCarFactory.Model.Materials(Model.bodySlots, _slots);
		Material[] array = (Material[])_slots.Clone();
		array[2] = CityRuntimeMaterials.Glass;
		_lodMats = CityCarFactory.Model.Materials(Model.lodSlots, array);
		for (int i = 0; i < _wheels.Length; i++)
		{
			if (_wheels[i] != null && _wheels[i].TryGetComponent<MeshRenderer>(out var component))
			{
				Model.WheelMesh(i, out var slots);
				component.sharedMaterials = CityCarFactory.Model.Materials(slots, _slots);
			}
		}
		if (_steeringWheel != null && _steeringWheel.TryGetComponent<MeshRenderer>(out var component2))
		{
			component2.sharedMaterials = CityCarFactory.Model.Materials(Model.steeringSlots, _slots);
		}
		if (_doorR != null)
		{
			_doorR.sharedMaterials = CityCarFactory.Model.Materials(Model.doorSlots, _slots);
		}
		if (_openingR != null)
		{
			_openingR.sharedMaterials = CityCarFactory.Model.Materials(Model.doorOpeningSlots, _slots);
		}
		RefreshLamps();
	}

	public void AnimateWheels(float forwardSpeed, float steerDeg, float dt)
	{
		if (Model == null)
		{
			return;
		}
		_spin = Mathf.Repeat(_spin + forwardSpeed / Mathf.Max(0.1f, Model.wheelRadius) * 57.29578f * dt, 360f);
		_steer = steerDeg;
		for (int i = 0; i < 4; i++)
		{
			if (!(_wheels[i] == null))
			{
				bool flag = i % 2 == 0;
				float y = (flag ? 180f : 0f) + ((i < 2) ? steerDeg : 0f);
				_wheels[i].localRotation = Quaternion.Euler(flag ? (0f - _spin) : _spin, y, 0f);
			}
		}
		if (_steeringWheel != null)
		{
			_steeringWheel.localRotation = Model.wheelRotation * Quaternion.Euler(0f, 0f, (0f - steerDeg) * Model.steerRatio);
		}
	}

	public void SetWheelHeight(int i, float localY)
	{
		if (!(_wheels[i] == null))
		{
			Vector3 localPosition = _wheels[i].localPosition;
			localPosition.y = localY;
			_wheels[i].localPosition = localPosition;
		}
	}

	internal void EnterTraffic()
	{
		DropPhysics();
		State = Mode.Traffic;
		DoorOpen = 0f;
		OwnerId = byte.MaxValue;
		Driven = false;
		SetPassengers(null);
		_snaps.Clear();
		Body.isKinematic = true;
		Body.interpolation = RigidbodyInterpolation.None;
		Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
		SetLights(on: true);
		SetBraking(on: false);
		for (int i = 0; i < 4; i++)
		{
			SetWheelHeight(i, Model.wheelRadius);
		}
		CarDamage carDamage = CarDamage.Peek(this);
		if (carDamage != null)
		{
			carDamage.ResetQuiet();
		}
	}

	internal void EnterLocal(Vector3 velocity)
	{
		SetDistantTraffic(far: false);
		State = Mode.Local;
		_snaps.Clear();
		if (Physics == null)
		{
			Physics = base.gameObject.AddComponent<CityCarPhysics>();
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

	internal void EnterRemote()
	{
		SetDistantTraffic(far: false);
		DropPhysics();
		State = Mode.Remote;
		Body.isKinematic = true;
		Body.interpolation = RigidbodyInterpolation.None;
		Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
		_snaps.Clear();
	}

	private void DropPhysics()
	{
		if (Physics != null)
		{
			Physics.ResetInputs();
			Physics.enabled = false;
		}
	}

	public void PushRemoteState(Vector3 pos, Quaternion rot, Vector3 vel, float steer, bool braking, bool lights, bool snap)
	{
		if (State == Mode.Remote)
		{
			float unscaledTime = Time.unscaledTime;
			if (snap || _snaps.Count == 0 || (pos - _snaps[_snaps.Count - 1].pos).sqrMagnitude > 900f)
			{
				_snaps.Clear();
			}
			_snaps.Add(new Snap
			{
				t = unscaledTime,
				pos = pos,
				rot = rot,
				vel = vel,
				steer = steer
			});
			while (_snaps.Count > 10)
			{
				_snaps.RemoveAt(0);
			}
			if (_snaps.Count == 1 || snap)
			{
				base.transform.SetPositionAndRotation(pos, rot);
				Velocity = vel;
			}
			SetBraking(braking);
			SetLights(lights);
		}
	}

	private void Update()
	{
		_pendingFor = (RequestPending ? (_pendingFor + Time.unscaledDeltaTime) : 0f);
		if (_pendingFor > 6f)
		{
			RequestPending = false;
			_pendingFor = 0f;
		}
		if (State == Mode.Remote)
		{
			InterpolateRemote();
		}
		if (State != Mode.Traffic)
		{
			IdleTime = ((Driven || Speed > 0.4f) ? 0f : (IdleTime + Time.deltaTime));
		}
		if (State == Mode.Local && !Driven && !scriptedPose)
		{
			CityPlayerController active = CityPlayerController.Active;
			float num = ((active != null) ? (active.transform.position - base.transform.position).sqrMagnitude : 0f);
			if (!Body.isKinematic && IdleTime > 3f && num > 22500f)
			{
				Body.isKinematic = true;
				Velocity = Vector3.zero;
			}
			else if (Body.isKinematic && num < 14400f)
			{
				Body.isKinematic = false;
				Body.WakeUp();
			}
		}
	}

	private void LateUpdate()
	{
		if (!(_lean == null))
		{
			float deltaTime = Time.deltaTime;
			float y = base.transform.eulerAngles.y;
			if (!_leanInit || deltaTime <= 0f)
			{
				_leanYaw = y;
				_leanInit = true;
				return;
			}
			float num = Mathf.DeltaAngle(_leanYaw, y) * (MathF.PI / 180f) / deltaTime;
			_leanYaw = y;
			float num2 = Vector3.Dot(Velocity, base.transform.forward);
			float num3 = ((Driven || HasPassengers || !(Mathf.Abs(num2) < 0.4f) || State == Mode.Traffic) ? (Mathf.Clamp((0f - Mathf.Atan2(num2 * num, 9.81f)) * 57.29578f, -44f, 44f) * Mathf.InverseLerp(0.5f, 3f, Mathf.Abs(num2))) : 9f);
			_leanAngle = Mathf.Lerp(_leanAngle, num3, 1f - Mathf.Exp((0f - deltaTime) * ((Mathf.Abs(num3) > Mathf.Abs(_leanAngle)) ? 5f : 7f)));
			_lean.localRotation = Quaternion.Euler(0f, 0f, _leanAngle);
		}
	}

	private void InterpolateRemote()
	{
		if (_snaps.Count == 0)
		{
			return;
		}
		float num = Time.unscaledTime - 0.12f;
		Snap snap = _snaps[0];
		Snap snap2 = snap;
		for (int i = 0; i < _snaps.Count - 1; i++)
		{
			if (_snaps[i + 1].t >= num)
			{
				snap = _snaps[i];
				snap2 = _snaps[i + 1];
				break;
			}
			snap = (snap2 = _snaps[i + 1]);
		}
		float t = ((snap2.t > snap.t) ? Mathf.Clamp01((num - snap.t) / (snap2.t - snap.t)) : 1f);
		Vector3 position = Vector3.Lerp(snap.pos, snap2.pos, t);
		Quaternion quaternion = Quaternion.Slerp(snap.rot, snap2.rot, t);
		float num2 = num - snap2.t;
		if (num2 > 0f && num2 < 0.4f)
		{
			position += snap2.vel * num2;
		}
		Body.MovePosition(position);
		Body.MoveRotation(quaternion);
		base.transform.SetPositionAndRotation(position, quaternion);
		Velocity = Vector3.Lerp(snap.vel, snap2.vel, t);
		float forwardSpeed = Vector3.Dot(Velocity, quaternion * Vector3.forward);
		AnimateWheels(forwardSpeed, Mathf.Lerp(snap.steer, snap2.steer, t), Time.deltaTime);
		while (_snaps.Count > 2 && _snaps[1].t < num)
		{
			_snaps.RemoveAt(0);
		}
	}
}
