using System;
using System.Collections.Generic;
using System.Globalization;
using CyberpunkCity;
using Devices;
using Districts;
using GameHUD;
using UnityEngine;

namespace Bounties;

[DefaultExecutionOrder(500)]
public sealed class BountyBody : CityInteractable
{
	private static readonly Dictionary<string, BountyBody> Bodies = new Dictionary<string, BountyBody>();

	public static Func<BountyBody, bool> GrabRequest;

	public static Func<byte, Transform> RemoteAnchor;

	public static Func<byte, string> PlayerName;

	private bool _local;

	private Transform _model;

	private Transform _grab;

	private BoxCollider _grabBox;

	private BountyRig _rig;

	private Transform[] _all;

	private Vector3[] _restPos;

	private Vector3[] _restScale;

	private Quaternion[] _restRot;

	private int[] _main;

	private List<Rigidbody> _bodies;

	private Renderer[] _renderers;

	private bool _visible = true;

	private float _carryScale = 1f;

	private Vector3 _groundPoint;

	private Vector3 _lastGood;

	private Vector3 _vehicleLast;

	private float _settleT;

	private float _nextSave;

	private bool _settled;

	private BountyTarget _source;

	private float _sourceSince;

	private float _blendT = -1f;

	private float _blendDur = 1f;

	private Vector3[] _fromPos;

	private Vector3[] _toPos;

	private Quaternion[] _fromRot;

	private Quaternion[] _toRot;

	private Vector3 _fromRootPos;

	private Vector3 _fromRootScale;

	private Quaternion _fromRootRot;

	private Action _blendDone;

	private float _arc;

	private bool _hideAtEnd;

	private Vector3 _lastSaved;

	private bool _sourceDead;

	private bool _fullRestDone;

	private const string SaveKey = "bounty-body:";

	public static IReadOnlyDictionary<string, BountyBody> All => Bodies;

	public static BountyBody CarriedByLocal
	{
		get
		{
			foreach (BountyBody value in Bodies.Values)
			{
				if (value != null && value.HeldByLocal)
				{
					return value;
				}
			}
			return null;
		}
	}

	public BountyDefinition Definition { get; private set; }

	public string Id
	{
		get
		{
			if (!(Definition != null))
			{
				return "";
			}
			return Definition.Id;
		}
	}

	public BodyMode Mode { get; private set; }

	public byte Carrier { get; private set; } = byte.MaxValue;

	public CityVehicle Vehicle { get; private set; }

	public int VehicleNet { get; private set; } = -1;

	public int Seat { get; private set; }

	public bool HeldByLocal
	{
		get
		{
			if (_local)
			{
				if (Mode != BodyMode.Carried)
				{
					return Mode == BodyMode.Bike;
				}
				return true;
			}
			return false;
		}
	}

	public bool CarriedOnFootByLocal
	{
		get
		{
			if (_local)
			{
				return Mode == BodyMode.Carried;
			}
			return false;
		}
	}

	public bool Animating => _blendT >= 0f;

	public bool Humanoid
	{
		get
		{
			if (_rig != null)
			{
				return _rig.IsHumanoid;
			}
			return false;
		}
	}

	public bool GrabPending { get; internal set; }

	public Vector3 Position
	{
		get
		{
			if (Mode == BodyMode.Trunk && Vehicle != null)
			{
				return Vehicle.transform.position;
			}
			Transform hips = Hips;
			if (hips != null)
			{
				return hips.position;
			}
			if (!(_model != null))
			{
				return base.transform.position;
			}
			return _model.position;
		}
	}

	public Vector3 GroundPoint => _groundPoint;

	private Transform Hips
	{
		get
		{
			if (!(_rig != null) || !(_rig.Hips != null))
			{
				return null;
			}
			return _rig.Hips;
		}
	}

	public override string Prompt
	{
		get
		{
			if (Mode != BodyMode.Ground || Animating || Definition == null)
			{
				return null;
			}
			if (GrabPending)
			{
				return "...";
			}
			BodyCarrier local = BodyCarrier.Local;
			if (local == null)
			{
				return null;
			}
			if (local.Holding != null)
			{
				return null;
			}
			return "Pick up " + Definition.subjectName + "'s body";
		}
	}

	private static bool CoopOffline => GrabRequest == null;

	public Transform Model => _model;

	public bool Visible => _visible;

	public static event Action<BountyBody> StateChanged;

	public static event Action<BountyBody> LocalChanged;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Bodies.Clear();
		BountyBody.StateChanged = null;
		BountyBody.LocalChanged = null;
		GrabRequest = null;
		RemoteAnchor = null;
		PlayerName = null;
	}

	public static BountyBody Find(string bountyId)
	{
		if (bountyId == null || !Bodies.TryGetValue(bountyId, out var value) || !(value != null))
		{
			return null;
		}
		return value;
	}

	public static BountyBody Find(BountyDefinition def)
	{
		if (!(def != null))
		{
			return null;
		}
		return Find(def.Id);
	}

	public static BountyBody FromCorpse(BountyTarget corpse)
	{
		if (corpse == null || corpse.Definition == null)
		{
			return null;
		}
		BountyBody bountyBody = Find(corpse.Definition);
		if (bountyBody != null)
		{
			return bountyBody;
		}
		BountyBody bountyBody2 = Create(corpse.Definition, corpse.transform.position);
		if (bountyBody2 == null)
		{
			return null;
		}
		bountyBody2._source = corpse;
		bountyBody2._sourceSince = Time.time;
		bountyBody2.SetVisible(on: false);
		bountyBody2._groundPoint = (bountyBody2._lastGood = corpse.transform.position);
		bountyBody2.PlaceGrab(corpse.ChestPosition);
		return bountyBody2;
	}

	public static BountyBody Lying(BountyDefinition def, Vector3 point, float headYaw = 0f)
	{
		if (def == null)
		{
			return null;
		}
		BountyBody bountyBody = Find(def);
		if (bountyBody != null)
		{
			return bountyBody;
		}
		BountyBody bountyBody2 = Create(def, point);
		if (bountyBody2 == null)
		{
			return null;
		}
		bountyBody2.LayDown(point, Quaternion.Euler(0f, headYaw, 0f) * Vector3.forward);
		return bountyBody2;
	}

	private static BountyBody Create(BountyDefinition def, Vector3 at)
	{
		GameObject gameObject = new GameObject("Bounty Body - " + def.subjectName);
		gameObject.transform.position = at;
		BountyBody bountyBody = gameObject.AddComponent<BountyBody>();
		bountyBody.Definition = def;
		try
		{
			bountyBody.BuildModel();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		if (bountyBody._model == null)
		{
			UnityEngine.Object.Destroy(gameObject);
			return null;
		}
		Bodies[def.Id] = bountyBody;
		bountyBody.Raise(local: false);
		return bountyBody;
	}

	private void BuildModel()
	{
		_model = BountyTarget.SpawnModel(Definition, base.transform);
		Animator[] componentsInChildren = _model.GetComponentsInChildren<Animator>(includeInactive: true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].enabled = false;
		}
		_rig = _model.gameObject.AddComponent<BountyRig>();
		_rig.Init(base.transform, null);
		_rig.enabled = false;
		_renderers = _model.GetComponentsInChildren<Renderer>(includeInactive: true);
		Renderer[] renderers = _renderers;
		for (int i = 0; i < renderers.Length; i++)
		{
			if (renderers[i] is SkinnedMeshRenderer skinnedMeshRenderer)
			{
				skinnedMeshRenderer.updateWhenOffscreen = true;
			}
		}
		_all = _model.GetComponentsInChildren<Transform>(includeInactive: true);
		int num = _all.Length;
		_restPos = new Vector3[num];
		_restRot = new Quaternion[num];
		_restScale = new Vector3[num];
		_fromPos = new Vector3[num];
		_toPos = new Vector3[num];
		_fromRot = new Quaternion[num];
		_toRot = new Quaternion[num];
		for (int j = 0; j < num; j++)
		{
			_restPos[j] = _all[j].localPosition;
			_restRot[j] = _all[j].localRotation;
			_restScale[j] = _all[j].localScale;
		}
		List<int> list = new List<int>();
		Transform[] array = new Transform[17]
		{
			_rig.Hips, _rig.Spine, _rig.Chest, _rig.Neck, _rig.Head, _rig.LUpperArm, _rig.LForeArm, _rig.LHand, _rig.RUpperArm, _rig.RForeArm,
			_rig.RHand, _rig.LThigh, _rig.LShin, _rig.LFoot, _rig.RThigh, _rig.RShin, _rig.RFoot
		};
		foreach (Transform transform in array)
		{
			if (!(transform == null))
			{
				int num2 = Array.IndexOf(_all, transform);
				if (num2 > 0 && !list.Contains(num2))
				{
					list.Add(num2);
				}
			}
		}
		list.Sort();
		_main = list.ToArray();
		_carryScale = Mathf.Min(1f, 2.6f / Mathf.Max(0.5f, Definition.height));
		_grab = new GameObject("Grab").transform;
		_grab.SetParent(base.transform, worldPositionStays: false);
		_grabBox = _grab.gameObject.AddComponent<BoxCollider>();
		_grabBox.isTrigger = true;
		float num3 = Mathf.Clamp(Definition.height / 1.9f, 0.7f, 1.6f);
		_grabBox.size = new Vector3(1.1f, 0.55f, 1.1f) * num3;
	}

	private void OnDestroy()
	{
		if (Definition != null && Bodies.TryGetValue(Definition.Id, out var value) && value == this)
		{
			Bodies.Remove(Definition.Id);
		}
		if (_source != null && _source.Model != null)
		{
			_source.Model.gameObject.SetActive(value: true);
		}
	}

	public override void Interact()
	{
		if (Mode == BodyMode.Ground && !Animating && !GrabPending)
		{
			BodyCarrier local = BodyCarrier.Local;
			if (!(local == null))
			{
				local.TryPickUp(this);
			}
		}
	}

	private void LateUpdate()
	{
		if (Definition == null || _model == null)
		{
			UnityEngine.Object.Destroy(base.gameObject);
			return;
		}
		if (_source != null)
		{
			TryAdopt();
		}
		switch (Mode)
		{
		case BodyMode.Ground:
			TickGround();
			break;
		case BodyMode.Carried:
			TickCarried();
			break;
		case BodyMode.Bike:
			TickBike();
			break;
		case BodyMode.Trunk:
			TickTrunk();
			break;
		case BodyMode.Gone:
			UnityEngine.Object.Destroy(base.gameObject);
			return;
		}
		if (_grabBox != null)
		{
			bool flag = Mode == BodyMode.Ground && !Animating;
			if (_grabBox.enabled != flag)
			{
				_grabBox.enabled = flag;
			}
		}
	}

	private void TickGround()
	{
		if (_source != null)
		{
			return;
		}
		if (Animating)
		{
			StepBlend(null);
			return;
		}
		Transform hips = Hips;
		Vector3 vector = ((hips != null) ? hips.position : _model.position);
		if (!HumanRagdollFinite(vector) || vector.y < _lastGood.y - 40f)
		{
			LayDown(_lastGood + Vector3.up * 0.4f, _model.forward);
			return;
		}
		PlaceGrab(vector);
		if (!_settled)
		{
			_settleT += Time.deltaTime;
			if (((_bodies == null || HumanRagdoll.Still(_bodies, 0.4f)) && _settleT > 0.8f) || _settleT > 6f)
			{
				_settled = true;
				_groundPoint = (_lastGood = HumanRagdoll.GroundUnder(vector));
				Save();
			}
		}
		else if (_bodies != null && _bodies.Count > 0 && _bodies[0] != null && _bodies[0].linearVelocity.sqrMagnitude > 2f)
		{
			_settled = false;
			_settleT = 0f;
		}
	}

	private void TickCarried()
	{
		Vector3 origin;
		Quaternion frame;
		if (_local)
		{
			BodyCarrier local = BodyCarrier.Local;
			if (local == null)
			{
				DropHere(base.transform.position, Vector3.zero);
				return;
			}
			local.CarryFrame(out origin, out frame);
		}
		else
		{
			Transform transform = ((RemoteAnchor != null) ? RemoteAnchor(Carrier) : null);
			if (transform == null)
			{
				SetVisible(on: false);
				return;
			}
			Quaternion quaternion = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
			origin = transform.position + quaternion * new Vector3(0.2f, 1.46f, 0.08f);
			frame = quaternion * Quaternion.Euler(0f, 15f, 0f);
		}
		SetVisible(on: true);
		float sway = 0f;
		if (_local && BodyCarrier.Local != null)
		{
			sway = BodyCarrier.Local.WalkSway;
		}
		if (Animating)
		{
			StepBlend(delegate
			{
				PoseCarry(origin, frame, sway);
			});
		}
		else
		{
			PoseCarry(origin, frame, sway);
		}
		_lastGood = origin;
		SaveOnTheWay();
	}

	private void SaveOnTheWay()
	{
		if (_local && !(Time.time < _nextSave))
		{
			_nextSave = Time.time + 5f;
			if (!((_lastSaved - _lastGood).sqrMagnitude < 25f))
			{
				_lastSaved = _lastGood;
				Save();
			}
		}
	}

	private void TickBike()
	{
		CityVehicle vehicle = Vehicle;
		if (vehicle == null || vehicle.Model == null)
		{
			if (_local && BodyCarrier.Local != null)
			{
				SetCarried(Carrier, local: true, animate: false);
			}
			else
			{
				DropHere(_vehicleLast, Vector3.zero);
			}
			return;
		}
		_vehicleLast = vehicle.transform.position;
		Transform rideFrame = vehicle.RideFrame;
		int seat = Mathf.Clamp(Seat, 0, Mathf.Max(0, vehicle.SeatCount - 1));
		Vector3 vector = vehicle.SeatPosition(seat);
		Vector3 origin = vector + rideFrame.up * 0.62f - rideFrame.forward * 0.16f;
		Quaternion frame = rideFrame.rotation * Quaternion.Euler(0f, 90f, 0f);
		SetVisible(on: true);
		if (Animating)
		{
			StepBlend(delegate
			{
				PoseCarry(origin, frame, 0f);
			});
		}
		else
		{
			PoseCarry(origin, frame, 0f);
		}
		_lastGood = origin;
		SaveOnTheWay();
	}

	private void TickTrunk()
	{
		CityVehicle v = Vehicle;
		if (v == null || v.Model == null || !v.gameObject.activeInHierarchy)
		{
			DropHere(_vehicleLast + Vector3.up * 0.3f, Vector3.zero);
			if (_local || CoopOffline)
			{
				HUDMessages.Show(Definition.subjectName + "'s body fell out of the trunk.", HUDTheme.Warn);
			}
			return;
		}
		Vector3 vector = TrunkPoint(v);
		if ((vector - _vehicleLast).sqrMagnitude > 900f && !Animating)
		{
			DropHere(_vehicleLast + Vector3.up * 0.3f, Vector3.zero);
			return;
		}
		_vehicleLast = vector;
		if (Animating)
		{
			StepBlend(delegate
			{
				PoseTrunk(v);
			});
		}
		else
		{
			if (_visible)
			{
				SetVisible(on: false);
			}
			_model.position = _vehicleLast;
		}
		if (Time.time >= _nextSave && v.Speed < 0.5f)
		{
			_nextSave = Time.time + 5f;
			if ((_groundPoint - _vehicleLast).sqrMagnitude > 4f)
			{
				_groundPoint = _vehicleLast;
				Save();
			}
		}
	}

	private void TryAdopt()
	{
		BountyTarget source = _source;
		if (source == null || source.Model == null)
		{
			_source = null;
			LayDown(_groundPoint + Vector3.up * 0.3f, base.transform.forward);
			return;
		}
		if (source.IsAlive)
		{
			if (Time.time - _sourceSince > 10f)
			{
				_source = null;
				LayDown(_groundPoint + Vector3.up * 0.3f, base.transform.forward);
			}
			return;
		}
		if (!_sourceDead)
		{
			_sourceDead = true;
			_sourceSince = Time.time;
		}
		PlaceGrab(source.ChestPosition);
		_groundPoint = HumanRagdoll.GroundUnder(source.ChestPosition);
		float num = Time.time - _sourceSince;
		bool flag = num > 2.6f;
		Rigidbody[] componentsInChildren = source.Model.GetComponentsInChildren<Rigidbody>();
		if (componentsInChildren.Length != 0)
		{
			flag = num > 1.2f;
			Rigidbody[] array = componentsInChildren;
			foreach (Rigidbody rigidbody in array)
			{
				if (rigidbody != null && rigidbody.linearVelocity.sqrMagnitude > 0.16f)
				{
					flag = false;
				}
			}
			if (num > 6f)
			{
				flag = true;
			}
		}
		if (flag)
		{
			Adopt(limp: true);
		}
	}

	private void Adopt(bool limp)
	{
		BountyTarget source = _source;
		_source = null;
		_fullRestDone = false;
		Transform transform = ((source != null) ? source.Model : null);
		if (transform == null)
		{
			LayDown(_groundPoint + Vector3.up * 0.3f, base.transform.forward, limp: false);
		}
		else
		{
			_model.SetPositionAndRotation(transform.position, transform.rotation);
			_model.localScale = _restScale[0];
			CopyChildren(transform, _model);
			transform.gameObject.SetActive(value: false);
		}
		SetVisible(on: true);
		if (limp)
		{
			GoLimp(Vector3.zero);
		}
		Save();
	}

	private static void CopyChildren(Transform s, Transform d)
	{
		int childCount = d.childCount;
		for (int i = 0; i < childCount; i++)
		{
			Transform child = d.GetChild(i);
			Transform transform = ((i < s.childCount && s.GetChild(i).name == child.name) ? s.GetChild(i) : s.Find(child.name));
			if (!(transform == null))
			{
				child.localPosition = transform.localPosition;
				child.localRotation = transform.localRotation;
				CopyChildren(transform, child);
			}
		}
	}

	public static bool Adopting(BountyTarget corpse)
	{
		if (corpse == null)
		{
			return false;
		}
		foreach (BountyBody value in Bodies.Values)
		{
			if (value != null && value._source == corpse)
			{
				return true;
			}
		}
		return false;
	}

	private void AdoptNow()
	{
		if (_source != null)
		{
			Adopt(limp: false);
		}
	}

	public void SetCarried(byte carrier, bool local, bool animate, float duration = 1.05f)
	{
		BodyMode mode = Mode;
		CityVehicle vehicle = Vehicle;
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
			if (mode == BodyMode.Trunk && vehicle != null)
			{
				PoseTrunk(vehicle, atOpening: true);
			}
			BeginBlend(duration, 0.35f);
		}
		else
		{
			_blendT = -1f;
		}
		SetVisible(on: true);
		Raise(local);
		if (local)
		{
			Save();
		}
	}

	public void SetOnBike(CityVehicle bike, int seat, bool local)
	{
		if (!(bike == null))
		{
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
			if (local)
			{
				Save();
			}
		}
	}

	public void SetInTrunk(CityVehicle car, bool local, bool animate)
	{
		if (!(car == null))
		{
			AdoptNow();
			StopLimp();
			_fullRestDone = false;
			Mode = BodyMode.Trunk;
			Vehicle = car;
			VehicleNet = car.NetIndex;
			Carrier = byte.MaxValue;
			_local = local;
			_vehicleLast = TrunkPoint(car);
			_groundPoint = _vehicleLast;
			if (animate)
			{
				BeginBlend(0.75f, 0.12f, hideAtEnd: true);
			}
			else
			{
				_blendT = -1f;
				SetVisible(on: false);
			}
			Raise(local);
			if (local)
			{
				Save();
			}
		}
	}

	public void DropHere(Vector3 point, Vector3 push, bool local = false)
	{
		bool num = (Mode == BodyMode.Carried || Mode == BodyMode.Bike) && _visible;
		_blendT = -1f;
		AdoptNow();
		_fullRestDone = false;
		Mode = BodyMode.Ground;
		Carrier = byte.MaxValue;
		_local = false;
		Vehicle = null;
		VehicleNet = -1;
		GrabPending = false;
		SetVisible(on: true);
		if (!num || !Humanoid)
		{
			LayDown(point, _model.forward, limp: false);
		}
		GoLimp(push);
		Raise(local);
		Save();
	}

	public void Remove()
	{
		ClearSave(Definition);
		Unload();
	}

	public void Unload()
	{
		if ((bool)this)
		{
			Mode = BodyMode.Gone;
			Carrier = byte.MaxValue;
			_local = false;
			Vehicle = null;
			StopLimp();
			if (Definition != null && Bodies.TryGetValue(Definition.Id, out var value) && value == this)
			{
				Bodies.Remove(Definition.Id);
			}
			try
			{
				BountyBody.StateChanged?.Invoke(this);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
			base.gameObject.SetActive(value: false);
			UnityEngine.Object.Destroy(base.gameObject);
		}
	}

	public void ApplyNetwork(BodyMode mode, byte carrier, int vehicleNet, int seat, Vector3 point, bool carrierIsLocal)
	{
		GrabPending = false;
		switch (mode)
		{
		case BodyMode.Ground:
			if (Mode != BodyMode.Ground || !((Position - point).sqrMagnitude < 9f))
			{
				if (Mode == BodyMode.Ground)
				{
					AdoptNow();
					LayDown(point + Vector3.up * 0.3f, _model.forward);
					Raise(local: false);
				}
				else
				{
					DropHere(point, Vector3.zero);
				}
			}
			break;
		case BodyMode.Carried:
			if (Mode == BodyMode.Carried && Carrier == carrier)
			{
				break;
			}
			if (carrierIsLocal)
			{
				if (BodyCarrier.Local != null)
				{
					BodyCarrier.Local.Granted(this);
				}
			}
			else
			{
				SetCarried(carrier, local: false, animate: true, 0.9f);
			}
			break;
		case BodyMode.Trunk:
		{
			CityVehicle cityVehicle2 = CityVehicles.Find(vehicleNet);
			if (cityVehicle2 == null)
			{
				DropHere(point, Vector3.zero);
			}
			else if (Mode != BodyMode.Trunk || !(Vehicle == cityVehicle2))
			{
				SetInTrunk(cityVehicle2, local: false, Mode == BodyMode.Carried);
			}
			break;
		}
		case BodyMode.Bike:
		{
			CityVehicle cityVehicle = CityVehicles.Find(vehicleNet);
			if (cityVehicle == null)
			{
				SetCarried(carrier, carrierIsLocal, animate: false);
				break;
			}
			Carrier = carrier;
			SetOnBike(cityVehicle, seat, carrierIsLocal);
			break;
		}
		case BodyMode.Gone:
			Remove();
			break;
		}
	}

	private void Raise(bool local)
	{
		try
		{
			BountyBody.StateChanged?.Invoke(this);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		if (!local)
		{
			return;
		}
		try
		{
			BountyBody.LocalChanged?.Invoke(this);
		}
		catch (Exception exception2)
		{
			Debug.LogException(exception2);
		}
	}

	private void GoLimp(Vector3 velocity)
	{
		StopLimp();
		_settled = false;
		_settleT = 0f;
		if (!Humanoid)
		{
			return;
		}
		AlignRootToBody();
		try
		{
			_bodies = HumanRagdoll.Make(_rig, velocity);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
			_bodies = null;
		}
		if (_bodies == null)
		{
			return;
		}
		foreach (Rigidbody body in _bodies)
		{
			if (body != null)
			{
				body.sleepThreshold = 0.12f;
			}
		}
	}

	private void StopLimp()
	{
		if (_bodies != null)
		{
			HumanRagdoll.Remove(_bodies);
			_bodies = null;
		}
	}

	private void AlignRootToBody()
	{
		Vector3 position = _model.position;
		Quaternion rotation = _model.rotation;
		Quaternion rotation2 = rotation * Quaternion.Inverse(_restRot[0]);
		base.transform.rotation = rotation2;
		_model.SetPositionAndRotation(position, rotation);
	}

	private void LayDown(Vector3 point, Vector3 headDir, bool limp = true)
	{
		StopLimp();
		_blendT = -1f;
		headDir.y = 0f;
		if (headDir.sqrMagnitude < 0.0001f)
		{
			headDir = Vector3.forward;
		}
		Vector3 vector = HumanRagdoll.GroundUnder(point + Vector3.up * 0.5f, 4f);
		RestoreRest(everything: true);
		_model.localScale = _restScale[0] * _carryScale;
		Quaternion quaternion = Quaternion.LookRotation(Vector3.up, headDir.normalized);
		_model.rotation = quaternion * _restRot[0];
		Transform hips = Hips;
		float num = 0.14f * Mathf.Clamp(Definition.height / 1.9f, 0.6f, 1.6f) * _carryScale;
		if (hips != null)
		{
			_model.position += vector + Vector3.up * num - hips.position;
		}
		else
		{
			Bounds bounds = RendererBounds();
			_model.position += vector + Vector3.up * (bounds.extents.y + 0.02f) - bounds.center;
		}
		_groundPoint = (_lastGood = vector);
		PlaceGrab(vector + Vector3.up * 0.2f);
		SetVisible(on: true);
		if (limp)
		{
			GoLimp(Vector3.zero);
		}
	}

	private void RestoreRest(bool everything)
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
		int[] main = _main;
		foreach (int num in main)
		{
			_all[num].localRotation = _restRot[num];
			_all[num].localPosition = _restPos[num];
		}
	}

	private void PoseCarry(Vector3 origin, Quaternion frame, float sway)
	{
		RestoreRest(!_fullRestDone);
		_fullRestDone = true;
		_model.localScale = _restScale[0] * _carryScale;
		Vector3 normalized = new Vector3(0f, -1f, -0.32f).normalized;
		Vector3 vector = Vector3.Cross(Vector3.right, normalized).normalized;
		if (Vector3.Dot(vector, Vector3.forward) < 0f)
		{
			vector = -vector;
		}
		_model.rotation = frame * Quaternion.LookRotation(vector, normalized) * _restRot[0];
		Transform hips = Hips;
		if (hips == null)
		{
			Bounds bounds = RendererBounds();
			_model.position += origin - bounds.center;
			return;
		}
		_model.position += origin - hips.position;
		float time = Time.time;
		float num = Mathf.Sin(time * 5.2f) * 0.18f * sway;
		Aim(_rig.LThigh, _rig.LShin, W(new Vector3(-0.07f, -1f, 0.52f + num)));
		Aim(_rig.LShin, _rig.LFoot, W(new Vector3(-0.06f, -1f, 0.85f + num)));
		Aim(_rig.RThigh, _rig.RShin, W(new Vector3(0.07f, -1f, 0.46f - num)));
		Aim(_rig.RShin, _rig.RFoot, W(new Vector3(0.08f, -1f, 0.8f - num)));
		float num2 = Mathf.Sin(time * 5.2f + 1.3f) * 0.22f * sway;
		Aim(_rig.LUpperArm, _rig.LForeArm, W(new Vector3(-0.16f, -1f, -0.2f + num2)));
		Aim(_rig.LForeArm, _rig.LHand, W(new Vector3(-0.1f, -1f, -0.08f + num2)));
		Aim(_rig.RUpperArm, _rig.RForeArm, W(new Vector3(0.16f, -1f, -0.24f - num2)));
		Aim(_rig.RForeArm, _rig.RHand, W(new Vector3(0.1f, -1f, -0.1f - num2)));
		Aim((_rig.Neck != null) ? _rig.Neck : _rig.Head, (_rig.Neck != null) ? _rig.Head : null, W(new Vector3(0f, -1f, -0.45f)));
		Vector3 W(Vector3 local)
		{
			return frame * local.normalized;
		}
	}

	private void PoseTrunk(CityVehicle car, bool atOpening = false)
	{
		Transform transform = car.transform;
		Vector3 origin = TrunkPoint(car) + transform.up * (atOpening ? 0.55f : (-0.15f));
		PoseCarry(origin, transform.rotation * Quaternion.Euler(0f, 90f, 0f), 0f);
	}

	public static Vector3 TrunkPoint(CityVehicle car)
	{
		Bounds lowerBox = car.Model.lowerBox;
		float num = Mathf.Min(0.95f, lowerBox.size.z * 0.24f);
		return car.transform.TransformPoint(new Vector3(0f, lowerBox.max.y - 0.12f, lowerBox.min.z + num * 0.55f));
	}

	private static void Aim(Transform bone, Transform child, Vector3 dir)
	{
		if (!(bone == null))
		{
			Vector3 fromDirection = ((!(child != null)) ? (bone.rotation * Vector3.up) : (child.position - bone.position));
			if (!(fromDirection.sqrMagnitude < 1E-08f) && !(dir.sqrMagnitude < 1E-08f))
			{
				bone.rotation = Quaternion.FromToRotation(fromDirection, dir) * bone.rotation;
			}
		}
	}

	private Bounds RendererBounds()
	{
		Bounds result = new Bounds(_model.position, Vector3.zero);
		bool flag = false;
		Renderer[] renderers = _renderers;
		foreach (Renderer renderer in renderers)
		{
			if (!(renderer == null))
			{
				if (!flag)
				{
					result = renderer.bounds;
					flag = true;
				}
				else
				{
					result.Encapsulate(renderer.bounds);
				}
			}
		}
		return result;
	}

	private void BeginBlend(float duration, float arc, bool hideAtEnd = false, Action done = null)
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

	private void StepBlend(Action target)
	{
		_blendT += Time.deltaTime;
		float num = Mathf.Clamp01(_blendT / _blendDur);
		float num2 = num * num * (3f - 2f * num);
		_fullRestDone = false;
		if (target != null)
		{
			target();
			if (num >= 1f)
			{
				_blendT = -1f;
				if (_hideAtEnd)
				{
					SetVisible(on: false);
				}
				Action blendDone = _blendDone;
				_blendDone = null;
				blendDone?.Invoke();
				return;
			}
			for (int i = 1; i < _all.Length; i++)
			{
				_toPos[i] = _all[i].localPosition;
				_toRot[i] = _all[i].localRotation;
			}
			Vector3 position = _model.position;
			Quaternion rotation = _model.rotation;
			Vector3 localScale = _model.localScale;
			for (int j = 1; j < _all.Length; j++)
			{
				_all[j].localPosition = Vector3.Lerp(_fromPos[j], _toPos[j], num2);
				_all[j].localRotation = Quaternion.Slerp(_fromRot[j], _toRot[j], num2);
			}
			_model.localScale = Vector3.Lerp(_fromRootScale, localScale, num2);
			_model.SetPositionAndRotation(Vector3.Lerp(_fromRootPos, position, num2) + Vector3.up * (_arc * Mathf.Sin(num2 * MathF.PI)), Quaternion.Slerp(_fromRootRot, rotation, num2));
		}
		else
		{
			_blendT = -1f;
		}
	}

	private void SetVisible(bool on)
	{
		if (_visible == on || _renderers == null)
		{
			return;
		}
		_visible = on;
		Renderer[] renderers = _renderers;
		foreach (Renderer renderer in renderers)
		{
			if (renderer != null)
			{
				renderer.enabled = on;
			}
		}
	}

	private void PlaceGrab(Vector3 at)
	{
		if (!(_grab == null))
		{
			_grab.SetPositionAndRotation(at, Quaternion.identity);
		}
	}

	private static bool HumanRagdollFinite(Vector3 v)
	{
		if (!float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) && !float.IsInfinity(v.x) && !float.IsInfinity(v.y))
		{
			return !float.IsInfinity(v.z);
		}
		return false;
	}

	public float HipsHeightAbove(Vector3 ground)
	{
		if (!(Hips != null))
		{
			return -1f;
		}
		return Hips.position.y - ground.y;
	}

	public void Save()
	{
		NetAccount current = NetAccounts.Current;
		if (current != null && !(Definition == null) && Mode != BodyMode.Gone && (BountyManager.Role != BountyManager.CrewRole.Guest || !BountyManager.IsCrewOpen(Definition)))
		{
			Vector3 vector = ((Mode == BodyMode.Ground) ? _groundPoint : ((Mode == BodyMode.Trunk) ? _vehicleLast : _lastGood));
			string text = (int)Mode + "|" + vector.x.ToString("0.##", CultureInfo.InvariantCulture) + "|" + vector.y.ToString("0.##", CultureInfo.InvariantCulture) + "|" + vector.z.ToString("0.##", CultureInfo.InvariantCulture);
			if (!(current.Get("bounty-body:" + Definition.Id) == text))
			{
				current.Set("bounty-body:" + Definition.Id, text);
				NetAccounts.MarkChanged();
			}
		}
	}

	public static bool Saved(BountyDefinition def, out BodyMode mode, out Vector3 point)
	{
		mode = BodyMode.Ground;
		point = default(Vector3);
		NetAccount current = NetAccounts.Current;
		if (current == null || def == null)
		{
			return false;
		}
		string text = current.Get("bounty-body:" + def.Id);
		if (string.IsNullOrEmpty(text))
		{
			return false;
		}
		string[] array = text.Split('|');
		if (array.Length < 4)
		{
			return false;
		}
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		if (!int.TryParse(array[0], out var result) || !float.TryParse(array[1], NumberStyles.Float, invariantCulture, out var result2) || !float.TryParse(array[2], NumberStyles.Float, invariantCulture, out var result3) || !float.TryParse(array[3], NumberStyles.Float, invariantCulture, out var result4))
		{
			return false;
		}
		mode = (BodyMode)result;
		point = new Vector3(result2, result3, result4);
		return true;
	}

	public static void ClearSave(BountyDefinition def)
	{
		NetAccount current = NetAccounts.Current;
		if (current != null && !(def == null) && !string.IsNullOrEmpty(current.Get("bounty-body:" + def.Id)))
		{
			current.Set("bounty-body:" + def.Id, "");
			NetAccounts.MarkChanged();
		}
	}
}
