using System;
using CyberpunkCity;
using Devices;
using Districts;
using GameHUD;
using UnityEngine;
using UnityEngine.Rendering;

namespace Vehicles;

public sealed class TowService : MonoBehaviour
{
	public const long BaseFee = 250L;

	public const float FeePerKm = 60f;

	public const float RideRadius = 30f;

	public const string WaypointPrefix = "Mechanic: ";

	private const float Cruise = 14f;

	private const float DispatchDelay = 2.5f;

	private const float WinchTime = 2.8f;

	private const float TowDriveTime = 4.2f;

	public static readonly Color Orange = new Color(1f, 0.56f, 0.12f);

	private static TowService _instance;

	private TowPhase _phase;

	private CityVehicle _car;

	private CityVehicle _truck;

	private MechanicShop _shop;

	private ResponderRoute _route;

	private float _stopMin;

	private float _stopMax;

	private float _t;

	private float _etaAt;

	private float _beaconT;

	private float _towV;

	private float _towS;

	private bool _riding;

	private bool _faded;

	private Renderer _beaconA;

	private Renderer _beaconB;

	private Light _beacon;

	private LineRenderer _cable;

	private Transform _boomTip;

	private Material _amberOn;

	private Material _amberOff;

	private Vector3 _winchFromPos;

	private Quaternion _winchFromRot;

	public static TowPhase Phase
	{
		get
		{
			if (!(_instance != null))
			{
				return TowPhase.None;
			}
			return _instance._phase;
		}
	}

	public static bool Busy => Phase != TowPhase.None;

	public static CityVehicle Truck
	{
		get
		{
			if (!(_instance != null))
			{
				return null;
			}
			return _instance._truck;
		}
	}

	public static CityVehicle Car
	{
		get
		{
			if (!(_instance != null))
			{
				return null;
			}
			return _instance._car;
		}
	}

	public static MechanicShop Destination
	{
		get
		{
			if (!(_instance != null))
			{
				return null;
			}
			return _instance._shop;
		}
	}

	public static float Eta
	{
		get
		{
			if (!(_instance != null) || _instance._phase != TowPhase.EnRoute)
			{
				return 0f;
			}
			return Mathf.Max(0f, _instance._etaAt - Time.time);
		}
	}

	public static long LastFee { get; private set; }

	public static long LastPaid { get; private set; }

	public static event Action Changed;

	public static event Action<CityVehicle, MechanicShop> Delivered;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_instance = null;
		TowService.Changed = null;
		TowService.Delivered = null;
		LastFee = (LastPaid = 0L);
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Install()
	{
		CarDamage.BrokenPrompt = PromptFor;
		CarDamage.BrokenInteract = Request;
		CarDamage.BrokenStatus = StatusFor;
		CarDamage.ConditionChanged -= OnCondition;
		CarDamage.ConditionChanged += OnCondition;
	}

	public static MechanicShop NearestShop(Vector3 p)
	{
		MechanicShop result = null;
		float num = float.MaxValue;
		foreach (MechanicShop item in MechanicShop.All)
		{
			if (!(item == null))
			{
				float sqrMagnitude = (item.BayCenter - p).sqrMagnitude;
				if (sqrMagnitude < num)
				{
					num = sqrMagnitude;
					result = item;
				}
			}
		}
		return result;
	}

	public static long FeeFor(Vector3 from, MechanicShop shop)
	{
		if (shop == null)
		{
			return 250L;
		}
		float num = (Mathf.Abs(shop.BayCenter.x - from.x) + Mathf.Abs(shop.BayCenter.z - from.z)) * 1.08f;
		return 250 + (long)Mathf.Round(num / 1000f * 60f);
	}

	private static string PromptFor(CityVehicle v)
	{
		if (v == null)
		{
			return null;
		}
		if (Busy && Car == v)
		{
			if (Phase != TowPhase.EnRoute)
			{
				return "Being towed";
			}
			return "Tow truck on its way";
		}
		if (Busy)
		{
			return "Broken down (the tow truck is busy)";
		}
		MechanicShop mechanicShop = NearestShop(v.transform.position);
		if (mechanicShop == null)
		{
			return "Broken down";
		}
		return "Call a tow truck (" + Bank.Format(FeeFor(v.transform.position, mechanicShop)) + ")";
	}

	private static string StatusFor(CityVehicle v)
	{
		if (Busy && Car == v)
		{
			if (Phase != TowPhase.EnRoute)
			{
				return "TOW TRUCK HERE  //  HOOKING UP";
			}
			int num = Mathf.CeilToInt(Eta);
			return "TOW TRUCK ON ITS WAY  //  " + num / 60 + ":" + (num % 60).ToString("00");
		}
		return "BROKEN DOWN  //  " + Keybinds.Name(GameAction.FlipCar) + ": CALL A TOW TRUCK";
	}

	private static void Request(CityVehicle v)
	{
		if (Call(v, out var message))
		{
			HUDMessages.Show(message, Orange);
			return;
		}
		HUDMessages.Show(message, HUDTheme.Warn);
		DeviceSounds.Deny();
	}

	public static bool Call(CityVehicle v, out string message)
	{
		message = null;
		if (v == null)
		{
			message = "No car to tow.";
			return false;
		}
		if (!CarDamage.IsBroken(v))
		{
			message = "It still runs: drive it to a mechanic.";
			return false;
		}
		if (Busy)
		{
			message = ((Car == v) ? "The tow truck is already on its way." : "The tow truck is busy with another car.");
			return false;
		}
		if (v.State != CityVehicle.Mode.Local || v.scriptedPose)
		{
			message = "Someone else has this car.";
			return false;
		}
		if (v.Driven && !v.DrivenLocally)
		{
			message = "Someone's in it.";
			return false;
		}
		MechanicShop mechanicShop = NearestShop(v.transform.position);
		if (mechanicShop == null)
		{
			message = "No mechanic shop will take it.";
			return false;
		}
		long num = FeeFor(v.transform.position, mechanicShop);
		long num2 = Charge(num, mechanicShop);
		LastFee = num;
		LastPaid = num2;
		TowService towService = Ensure();
		towService.Begin(v, mechanicShop);
		float f = Mathf.Max(0f, towService._etaAt - Time.time);
		string text = ((num2 >= num) ? (Bank.Format(num) + " paid") : ((num2 > 0) ? ("you paid " + Bank.Format(num2) + ", HSC Roadside covers the rest") : "HSC Roadside covers it"));
		message = "Tow truck on its way (ETA " + Mathf.CeilToInt(f) + " s). " + char.ToUpper(text[0]) + text.Substring(1) + ".";
		HUDFeed.Post("TOW", "Tow truck on its way to " + mechanicShop.DisplayName, Orange);
		return true;
	}

	private static long Charge(long fee, MechanicShop shop)
	{
		NetAccount current = NetAccounts.Current;
		if (current == null || fee <= 0)
		{
			return 0L;
		}
		long num = Math.Min(fee, Math.Max(0L, current.balance));
		if (num <= 0)
		{
			return 0L;
		}
		if (!Bank.TryWithdraw(current, num, "HSC Roadside: tow to " + shop.DisplayName, out var _))
		{
			return 0L;
		}
		NetAccounts.MarkChanged();
		DeviceSounds.Cash();
		return num;
	}

	private static TowService Ensure()
	{
		if (_instance != null)
		{
			return _instance;
		}
		_instance = new GameObject("HSC Roadside (Tow Service)").AddComponent<TowService>();
		return _instance;
	}

	private void OnDestroy()
	{
		if (_instance == this)
		{
			_instance = null;
		}
	}

	private static void OnCondition(CityVehicle v, CarDamage.Condition from, CarDamage.Condition to)
	{
		if (v == null)
		{
			return;
		}
		CityPlayerDriver local = CityPlayerDriver.Local;
		bool flag = local != null && local.Vehicle == v && !local.IsPassenger;
		if (to == CarDamage.Condition.Critical && from < CarDamage.Condition.Critical && flag)
		{
			MechanicShop mechanicShop = NearestShop(v.transform.position);
			HUDMessages.Show("ENGINE CRITICAL: GET TO A MECHANIC" + ((mechanicShop != null) ? (" (" + mechanicShop.DisplayName + ")") : ""), HUDTheme.Hot);
			HUDFeed.Post("CAR", "Engine critical. It won't last long: get it to a mechanic.", HUDTheme.Hot);
			if (mechanicShop != null && (!MapWaypoint.Active || MapWaypoint.Label.StartsWith("Mechanic: ")))
			{
				MapWaypoint.Set(mechanicShop.BayCenter, "Mechanic: " + mechanicShop.DisplayName);
			}
		}
		else if (to == CarDamage.Condition.Broken && flag)
		{
			HUDMessages.Show("BROKEN DOWN: " + Keybinds.Name(GameAction.FlipCar) + " TO CALL A TOW TRUCK", HUDTheme.Hot);
			HUDFeed.Post("CAR", "Broken down. Press " + Keybinds.Name(GameAction.FlipCar) + " to call a tow truck.", HUDTheme.Hot);
		}
		else if (to < CarDamage.Condition.Critical && from >= CarDamage.Condition.Critical && MapWaypoint.Active && MapWaypoint.Label.StartsWith("Mechanic: ") && (flag || OwnedCars.IsMine(v)))
		{
			MapWaypoint.Clear();
		}
	}

	private void Begin(CityVehicle car, MechanicShop shop)
	{
		_car = car;
		_shop = shop;
		_riding = false;
		_faded = false;
		_t = 0f;
		_route = ResponderRoute.Find(car.transform.position, "Tow", 110f, 14f);
		if (_route.valid)
		{
			_stopMin = _route.s0 + 20f;
			_stopMax = _route.s1 + 18f;
			_route.s1 = StopFor(car);
			_route.driveT = Mathf.Max(3.5f, (_route.s1 - _route.s0) / 14f);
		}
		_etaAt = Time.time + 2.5f + (_route.valid ? _route.driveT : 0f);
		SetPhase(TowPhase.EnRoute);
	}

	private void SetPhase(TowPhase p)
	{
		_phase = p;
		_t = 0f;
		try
		{
			TowService.Changed?.Invoke();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	private void Update()
	{
		if (_phase == TowPhase.None)
		{
			return;
		}
		float deltaTime = Time.deltaTime;
		if (deltaTime <= 0f)
		{
			return;
		}
		_t += deltaTime;
		if (_car == null)
		{
			Abort("The car's gone: tow cancelled.");
			return;
		}
		Flash(deltaTime);
		switch (_phase)
		{
		case TowPhase.EnRoute:
			if (!CarDamage.IsBroken(_car))
			{
				Abort("It runs again: tow cancelled.");
			}
			else if ((_car.Driven && !_car.DrivenLocally) || _car.State != CityVehicle.Mode.Local)
			{
				Abort("Someone took the car: tow cancelled.");
			}
			else
			{
				if (_t < 2.5f)
				{
					break;
				}
				if (!_route.valid)
				{
					StartHook();
					break;
				}
				if (_truck == null && !SpawnTruck())
				{
					StartHook();
					break;
				}
				float num = Mathf.Clamp01((_t - 2.5f) / _route.driveT);
				if (num < 0.8f)
				{
					_route.s1 = Mathf.MoveTowards(_route.s1, StopFor(_car), deltaTime * 10f);
				}
				float t = 1f - (1f - num) * (1f - num);
				float s = Mathf.Lerp(_route.s0, _route.s1, t);
				float num2 = (_route.s1 - _route.s0) * 2f * (1f - num) / _route.driveT;
				_truck.PushRemoteState(_route.Point(s), Quaternion.LookRotation(_route.dir, Vector3.up), _route.dir * num2, 0f, num > 0.6f, lights: true, snap: true);
				if (num >= 1f)
				{
					StartHook();
				}
			}
			break;
		case TowPhase.Hooking:
			if (_t >= 3.4f)
			{
				StartTow();
			}
			break;
		case TowPhase.Towing:
		{
			if (_truck != null)
			{
				_towV = Mathf.MoveTowards(_towV, 9f, deltaTime * 2.6f);
				_towS += _towV * deltaTime;
				Vector3 pos = _route.Point(_route.s1 + _towS);
				_truck.PushRemoteState(pos, Quaternion.LookRotation(_route.dir, Vector3.up), _route.dir * _towV, 0f, braking: false, lights: true, snap: true);
			}
			CityPlayerDriver local = CityPlayerDriver.Local;
			if (_riding && (local == null || local.Vehicle != _truck))
			{
				_riding = false;
			}
			if (!_faded && _t >= (_riding ? 3.3999999f : 9f))
			{
				_faded = true;
				if (_riding)
				{
					ScreenFade.Run(0.8f, 0.7f, 0.8f, Deliver, "HSC ROADSIDE  //  " + _shop.DisplayName.ToUpperInvariant());
				}
				else
				{
					Deliver();
				}
			}
			break;
		}
		}
	}

	private void LateUpdate()
	{
		if (!(_car == null) && !(_truck == null))
		{
			if (_phase == TowPhase.Hooking)
			{
				float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_t - 0.5f) / 2.8f));
				HitchPose(out var pos, out var rot);
				Hold(_car, Vector3.Lerp(_winchFromPos, pos, t), Quaternion.Slerp(_winchFromRot, rot, t));
				UpdateCable(on: true);
			}
			else if (_phase == TowPhase.Towing)
			{
				HitchPose(out var pos2, out var rot2);
				Hold(_car, pos2, rot2);
				UpdateCable(on: true);
			}
			else
			{
				UpdateCable(on: false);
			}
		}
	}

	private void StartHook()
	{
		CityPlayerDriver local = CityPlayerDriver.Local;
		if (local != null && local.Vehicle == _car)
		{
			local.Exit();
		}
		Freeze(_car);
		if (_truck != null)
		{
			_truck.PushRemoteState(_truck.transform.position, _truck.transform.rotation, Vector3.zero, 0f, braking: true, lights: true, snap: true);
			foreach (Collider collider in _truck.Colliders)
			{
				foreach (Collider collider2 in _car.Colliders)
				{
					if (collider != null && collider2 != null)
					{
						Physics.IgnoreCollision(collider, collider2, ignore: true);
					}
				}
			}
		}
		_winchFromPos = _car.transform.position;
		_winchFromRot = _car.transform.rotation;
		SetPhase(TowPhase.Hooking);
		if (_truck == null)
		{
			StartTow();
			return;
		}
		HUDMessages.Show("Tow truck's here. Hooking your car up.", Orange);
		DeviceSounds.Success();
	}

	private void StartTow()
	{
		_towV = 0f;
		_towS = 0f;
		CityPlayerDriver local = CityPlayerDriver.Local;
		CityPlayerController active = CityPlayerController.Active;
		if (_truck != null && local != null && !local.InVehicle && active != null && (active.transform.position - _truck.transform.position).magnitude < 30f)
		{
			byte[] array = new byte[Mathf.Max(0, _truck.SeatCount - 1)];
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = byte.MaxValue;
			}
			if (array.Length != 0)
			{
				array[0] = CityNet.LocalId;
			}
			_truck.SetPassengersQuiet(array);
			local.EnterAsPassenger(_truck, 1);
			_riding = local.Vehicle == _truck;
		}
		SetPhase(TowPhase.Towing);
		if (_truck == null)
		{
			_faded = true;
			Deliver();
		}
	}

	private void Deliver()
	{
		CityVehicle car = _car;
		MechanicShop shop = _shop;
		bool riding = _riding;
		CityPlayerDriver local = CityPlayerDriver.Local;
		if (local != null && local.Vehicle == _truck && _truck != null)
		{
			local.Exit(notify: false);
		}
		if (_truck != null)
		{
			UnityEngine.Object.Destroy(_truck.gameObject);
		}
		_truck = null;
		if (_cable != null)
		{
			UnityEngine.Object.Destroy(_cable.gameObject);
		}
		_cable = null;
		if (car != null && shop != null)
		{
			Quaternion bayRotation = shop.BayRotation;
			Vector3 p = ClearSpot(car, shop.BayCenter, bayRotation);
			p = Ground(p, car);
			Hold(car, p, bayRotation);
			Release(car);
		}
		if (shop != null)
		{
			if (riding)
			{
				CityPlayerController active = CityPlayerController.Active;
				Vector3 vector = Ground(shop.Door + (shop.BayCenter - shop.Door).normalized * 1.5f, null);
				Vector3 forward = Flat(shop.BayCenter - vector);
				if (active != null)
				{
					active.Teleport(vector, (forward.sqrMagnitude > 0.01f) ? Quaternion.LookRotation(forward, Vector3.up) : active.transform.rotation);
				}
			}
			else
			{
				MapWaypoint.Set(shop.BayCenter, "Mechanic: " + shop.DisplayName);
			}
			string text = ((car != null) ? ("Your " + CarName(car) + " is at " + shop.DisplayName) : ("Delivered to " + shop.DisplayName));
			HUDMessages.Show(text + ". Talk to " + shop.MechanicName + " to fix it.", Orange);
			HUDFeed.Post("TOW", text + ".", Orange);
		}
		SetPhase(TowPhase.None);
		try
		{
			if (car != null)
			{
				TowService.Delivered?.Invoke(car, shop);
			}
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		_car = null;
		_shop = null;
		_riding = false;
	}

	private void Abort(string why)
	{
		CityPlayerDriver local = CityPlayerDriver.Local;
		if (local != null && _truck != null && local.Vehicle == _truck)
		{
			local.Exit(notify: false);
		}
		if (_truck != null)
		{
			UnityEngine.Object.Destroy(_truck.gameObject);
		}
		_truck = null;
		if (_cable != null)
		{
			UnityEngine.Object.Destroy(_cable.gameObject);
		}
		_cable = null;
		if (_car != null && _car.scriptedPose)
		{
			Release(_car);
		}
		_car = null;
		_shop = null;
		_riding = false;
		HUDMessages.Show(why, HUDTheme.Warn);
		SetPhase(TowPhase.None);
	}

	private static string CarName(CityVehicle v)
	{
		OwnedCarData ownedCarData = OwnedCars.DataOf(v);
		if (ownedCarData == null)
		{
			return "car";
		}
		return ownedCarData.DisplayName;
	}

	private bool SpawnTruck()
	{
		try
		{
			CityCarFactory.Model model = CityCarFactory.Get(CityCarFactory.Kind.Pickup);
			if (model == null)
			{
				return false;
			}
			Material paint = DistrictMaterials.Lit(new Color(0.95f, 0.42f, 0.07f), 0.3f, 0.6f);
			Material roof = DistrictMaterials.Lit(new Color(0.9f, 0.9f, 0.88f), 0.2f, 0.6f);
			_truck = CityVehicle.Create(model, paint, roof, darkRims: true, base.transform, "Tow Truck (HSC Roadside)");
			_truck.scriptedPose = true;
			_truck.transform.SetPositionAndRotation(_route.Point(_route.s0), Quaternion.LookRotation(_route.dir, Vector3.up));
			_truck.EnterRemote();
			_truck.Driven = true;
			_truck.SetLights(on: true);
			Dress(_truck, model);
			MinimapMarker.Add(_truck.gameObject, MinimapIcon.Car, Orange, "", "Tow truck", clampToEdge: true, 22f, 30).rotateWithObject = true;
			return true;
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
			if (_truck != null)
			{
				UnityEngine.Object.Destroy(_truck.gameObject);
			}
			_truck = null;
			return false;
		}
	}

	private void Dress(CityVehicle truck, CityCarFactory.Model m)
	{
		Transform parent = truck.transform;
		Material mat = DistrictMaterials.Lit(new Color(0.12f, 0.12f, 0.13f), 0.7f, 0.45f);
		Material mat2 = DistrictMaterials.Lit(new Color(0.95f, 0.75f, 0.1f), 0.2f, 0.5f);
		_amberOn = DistrictMaterials.Glow(new Color(1f, 0.55f, 0.05f), 8f);
		_amberOff = DistrictMaterials.Lit(new Color(0.35f, 0.2f, 0.05f), 0.1f, 0.7f);
		Bounds cabinBox = m.cabinBox;
		float num = cabinBox.center.y + cabinBox.size.y * 0.5f;
		float z = cabinBox.center.z;
		float num2 = 0f - m.HalfLength;
		Box(parent, "Light Bar", new Vector3(0f, num + 0.05f, z), new Vector3(1.2f, 0.08f, 0.24f), mat);
		_beaconA = Box(parent, "Beacon L", new Vector3(-0.33f, num + 0.13f, z), new Vector3(0.44f, 0.1f, 0.2f), _amberOn);
		_beaconB = Box(parent, "Beacon R", new Vector3(0.33f, num + 0.13f, z), new Vector3(0.44f, 0.1f, 0.2f), _amberOff);
		float num3 = m.belt + 0.1f;
		Box(parent, "Boom Base", new Vector3(0f, num3 + 0.2f, num2 + 1.4f), new Vector3(0.9f, 0.4f, 0.5f), mat2);
		Transform obj = Box(parent, "Boom", Vector3.zero, new Vector3(0.22f, 0.22f, 2.3f), mat2).transform;
		obj.localRotation = Quaternion.Euler(-24f, 0f, 0f);
		obj.localPosition = new Vector3(0f, num3 + 0.75f, num2 + 0.55f);
		_boomTip = new GameObject("Boom Tip").transform;
		_boomTip.SetParent(parent, worldPositionStays: false);
		_boomTip.localPosition = new Vector3(0f, num3 + 1.2f, num2 - 0.4f);
		Box(parent, "Wheel Lift", new Vector3(0f, 0.32f, num2 - 0.45f), new Vector3(1.35f, 0.12f, 0.3f), mat);
		Box(parent, "Lift Arm", new Vector3(0f, 0.36f, num2 - 0.1f), new Vector3(0.18f, 0.14f, 0.8f), mat);
		float num4 = m.lowerBox.size.x * 0.5f + 0.012f;
		for (int i = -1; i <= 1; i += 2)
		{
			Box(parent, "Stripe", new Vector3((float)i * num4, m.lowerBox.center.y, m.lowerBox.center.z), new Vector3(0.012f, 0.1f, m.lowerBox.size.z * 0.9f), mat2);
		}
		GameObject gameObject = new GameObject("Beacon Light");
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.localPosition = new Vector3(0f, num + 0.5f, z);
		_beacon = gameObject.AddComponent<Light>();
		_beacon.type = LightType.Point;
		_beacon.color = Orange;
		_beacon.range = 16f;
		_beacon.intensity = 5f;
		_beacon.shadows = LightShadows.None;
	}

	private static Renderer Box(Transform parent, string name, Vector3 local, Vector3 size, Material mat)
	{
		GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
		obj.name = name;
		Collider component = obj.GetComponent<Collider>();
		if (component != null)
		{
			UnityEngine.Object.Destroy(component);
		}
		obj.transform.SetParent(parent, worldPositionStays: false);
		obj.transform.localPosition = local;
		obj.transform.localScale = size;
		MeshRenderer component2 = obj.GetComponent<MeshRenderer>();
		component2.sharedMaterial = mat;
		component2.shadowCastingMode = ShadowCastingMode.Off;
		return component2;
	}

	private void Flash(float dt)
	{
		if (!(_truck == null) && !(_beaconA == null))
		{
			_beaconT += dt;
			bool flag = Mathf.Repeat(_beaconT, 0.7f) < 0.35f;
			_beaconA.sharedMaterial = (flag ? _amberOn : _amberOff);
			_beaconB.sharedMaterial = (flag ? _amberOff : _amberOn);
			if (_beacon != null)
			{
				_beacon.intensity = 3f + 3f * Mathf.Abs(Mathf.Sin(_beaconT * 9f));
			}
		}
	}

	private void UpdateCable(bool on)
	{
		if (!on || _boomTip == null || _car == null)
		{
			if (_cable != null)
			{
				_cable.enabled = false;
			}
			return;
		}
		if (_cable == null)
		{
			GameObject gameObject = new GameObject("Tow Cable");
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			_cable = gameObject.AddComponent<LineRenderer>();
			_cable.positionCount = 2;
			_cable.widthMultiplier = 0.03f;
			_cable.useWorldSpace = true;
			_cable.sharedMaterial = DistrictMaterials.Lit(new Color(0.08f, 0.08f, 0.08f), 0.6f, 0.3f);
			_cable.shadowCastingMode = ShadowCastingMode.Off;
		}
		_cable.enabled = true;
		CityCarFactory.Model model = _car.Model;
		Vector3 position = _car.transform.TransformPoint(new Vector3(0f, (model != null) ? (model.belt * 0.6f) : 0.5f, model?.HalfLength ?? 2f));
		_cable.SetPosition(0, _boomTip.position);
		_cable.SetPosition(1, position);
	}

	private float StopFor(CityVehicle car)
	{
		CityCarFactory.Model model = CityCarFactory.Get(CityCarFactory.Kind.Pickup);
		return Mathf.Clamp(Vector3.Dot(Flat(car.transform.position - _route.start), _route.dir) + (model?.HalfLength ?? 2.8f) + ((car.Model != null) ? car.Model.HalfLength : 2.3f) + 2f, _stopMin, Mathf.Max(_stopMin, _stopMax));
	}

	private void HitchPose(out Vector3 pos, out Quaternion rot)
	{
		Transform transform = _truck.transform;
		CityCarFactory.Model model = _truck.Model;
		CityCarFactory.Model model2 = _car.Model;
		float num = model?.HalfLength ?? 2.8f;
		float num2 = model2?.HalfLength ?? 2.3f;
		float x = ((model2 != null) ? Mathf.Max(1.2f, model2.wheelBase) : 2.7f);
		float num3 = Mathf.Atan2((model2 != null && model2.twoWheeler) ? 0.3f : 0.45f, x) * 57.29578f;
		rot = transform.rotation * Quaternion.Euler(0f - num3, 0f, 0f);
		pos = transform.TransformPoint(new Vector3(0f, 0f, 0f - (num + 0.55f))) - rot * new Vector3(0f, 0f, num2);
		float z = model2?.rearAxleZ ?? ((0f - num2) * 0.6f);
		Vector3 vector = pos + rot * new Vector3(0f, 0f, z);
		pos.y += transform.position.y - vector.y;
	}

	private static void Freeze(CityVehicle v)
	{
		v.scriptedPose = true;
		if (!(v.Body == null))
		{
			if (!v.Body.isKinematic)
			{
				v.Body.linearVelocity = Vector3.zero;
				v.Body.angularVelocity = Vector3.zero;
			}
			v.Body.isKinematic = true;
			v.Body.interpolation = RigidbodyInterpolation.None;
		}
	}

	private static void Release(CityVehicle v)
	{
		if (!(v == null))
		{
			v.scriptedPose = false;
			if (!(v.Body == null))
			{
				v.Body.isKinematic = false;
				v.Body.interpolation = RigidbodyInterpolation.Interpolate;
				v.Body.linearVelocity = Vector3.zero;
				v.Body.angularVelocity = Vector3.zero;
				v.Body.WakeUp();
				v.Velocity = Vector3.zero;
			}
		}
	}

	private static void Hold(CityVehicle v, Vector3 pos, Quaternion rot)
	{
		if (!(v == null))
		{
			v.transform.SetPositionAndRotation(pos, rot);
			if (v.Body != null)
			{
				v.Body.position = pos;
				v.Body.rotation = rot;
			}
		}
	}

	private static Vector3 ClearSpot(CityVehicle car, Vector3 bay, Quaternion rot)
	{
		_ = car.Model;
		Vector3 vector = rot * Vector3.forward;
		Vector3 vector2 = rot * Vector3.right;
		Vector3[] array = new Vector3[5]
		{
			bay,
			bay - vector * 7f,
			bay + vector2 * 3.6f,
			bay - vector2 * 3.6f,
			bay - vector * 13f
		};
		foreach (Vector3 vector3 in array)
		{
			if (IsClear(car, vector3, rot))
			{
				return vector3;
			}
		}
		return bay;
	}

	private static bool IsClear(CityVehicle car, Vector3 p, Quaternion rot)
	{
		CityCarFactory.Model model = car.Model;
		Vector3 halfExtents = new Vector3((model?.HalfWidth ?? 1f) + 0.15f, 0.6f, (model?.HalfLength ?? 2.3f) + 0.2f);
		Collider[] array = Physics.OverlapBox(p + Vector3.up * (halfExtents.y + 0.35f), halfExtents, rot, -1, QueryTriggerInteraction.Ignore);
		foreach (Collider collider in array)
		{
			if (collider == null)
			{
				continue;
			}
			CityVehicle componentInParent = collider.GetComponentInParent<CityVehicle>();
			if (!(componentInParent == car))
			{
				if (componentInParent != null || collider.GetComponentInParent<CharacterController>() != null)
				{
					return false;
				}
				if (collider.bounds.max.y > p.y + 0.6f)
				{
					return false;
				}
			}
		}
		return true;
	}

	private static Vector3 Ground(Vector3 p, CityVehicle ignore)
	{
		RaycastHit[] array = Physics.RaycastAll(p + Vector3.up * 3f, Vector3.down, 8f, -5, QueryTriggerInteraction.Ignore);
		float num = float.MaxValue;
		Vector3 vector = p;
		RaycastHit[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			RaycastHit raycastHit = array2[i];
			if ((!(ignore != null) || !(raycastHit.collider.GetComponentInParent<CityVehicle>() == ignore)) && raycastHit.distance < num)
			{
				num = raycastHit.distance;
				vector = raycastHit.point;
			}
		}
		return vector + Vector3.up * 0.05f;
	}

	private static Vector3 Flat(Vector3 v)
	{
		v.y = 0f;
		return v;
	}
}
