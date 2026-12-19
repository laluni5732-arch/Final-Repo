using System;
using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using UnityEngine;
using UnityEngine.Rendering;

namespace Districts;

public class TrafficDrivers : MonoBehaviour
{
	public static Action<CityVehicle> NetKilled;

	public const int MaxDead = 8;

	public float radius = 75f;

	public float deadRadius = 220f;

	private readonly Dictionary<CityVehicle, GameObject> _drivers = new Dictionary<CityVehicle, GameObject>();

	private readonly Dictionary<CityVehicle, DriverBody> _dead = new Dictionary<CityVehicle, DriverBody>();

	private readonly Dictionary<CityVehicle, float> _left = new Dictionary<CityVehicle, float>();

	private readonly Dictionary<int, float> _remoteDead = new Dictionary<int, float>();

	private readonly List<CityVehicle> _remove = new List<CityVehicle>();

	private readonly List<CityVehicle> _eject = new List<CityVehicle>();

	private float _next;

	private static AudioClip _hornClip;

	public static TrafficDrivers Instance { get; private set; }

	public static int DeadCount
	{
		get
		{
			if (!(Instance != null))
			{
				return 0;
			}
			return Instance._dead.Count;
		}
	}

	internal static AudioClip HornClip
	{
		get
		{
			if (_hornClip != null)
			{
				return _hornClip;
			}
			int num = 11025;
			float[] array = new float[num];
			for (int i = 0; i < num; i++)
			{
				float num2 = (float)i / 22050f;
				float num3 = Mathf.Sin(MathF.PI * 820f * num2);
				float num4 = Mathf.Sin(MathF.PI * 1020f * num2);
				array[i] = Mathf.Clamp((num3 + num4) * 0.9f, -0.6f, 0.6f);
			}
			_hornClip = AudioClip.Create("Stuck Horn", num, 1, 22050, stream: false);
			_hornClip.SetData(array, 0);
			_hornClip.hideFlags = HideFlags.DontSave;
			return _hornClip;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		NetKilled = null;
		Instance = null;
	}

	private void Awake()
	{
		Instance = this;
	}

	private void OnEnable()
	{
		CarEntry.Started += OnCarjack;
	}

	private void OnDisable()
	{
		CarEntry.Started -= OnCarjack;
	}

	private void OnDestroy()
	{
		foreach (KeyValuePair<CityVehicle, GameObject> driver in _drivers)
		{
			if (driver.Key != null && driver.Key.Occupant == driver.Value)
			{
				driver.Key.Occupant = null;
			}
			if (driver.Value != null)
			{
				UnityEngine.Object.Destroy(driver.Value);
			}
		}
		_drivers.Clear();
		foreach (KeyValuePair<CityVehicle, DriverBody> item in _dead)
		{
			if (!(item.Value == null))
			{
				if (item.Key != null && item.Key.Occupant == item.Value.gameObject)
				{
					item.Key.Occupant = null;
				}
				UnityEngine.Object.Destroy(item.Value.gameObject);
			}
		}
		_dead.Clear();
		_left.Clear();
		if (Instance == this)
		{
			Instance = null;
		}
	}

	public static DriverBody DriverOf(CityVehicle v)
	{
		TrafficDrivers instance = Instance;
		if (instance == null || v == null || !instance._drivers.TryGetValue(v, out var value) || value == null)
		{
			return null;
		}
		return value.GetComponent<DriverBody>();
	}

	public static DriverBody DeadIn(CityVehicle v)
	{
		TrafficDrivers instance = Instance;
		if (!(instance != null) || !(v != null) || !instance._dead.TryGetValue(v, out var value))
		{
			return null;
		}
		return value;
	}

	private void OnCarjack(CarEntry e)
	{
		CityVehicle vehicle = e.Vehicle;
		if (vehicle == null)
		{
			return;
		}
		GameObject gameObject = null;
		bool flag = false;
		if (_drivers.TryGetValue(vehicle, out var value) && value != null)
		{
			gameObject = value;
			_drivers.Remove(vehicle);
		}
		else
		{
			if (!_dead.TryGetValue(vehicle, out var value2) || !(value2 != null))
			{
				return;
			}
			gameObject = value2.gameObject;
			flag = true;
			_dead.Remove(vehicle);
		}
		_left.Remove(vehicle);
		if (vehicle.Occupant == gameObject)
		{
			vehicle.Occupant = null;
		}
		BountyRig componentInChildren = gameObject.GetComponentInChildren<BountyRig>();
		if (componentInChildren == null)
		{
			UnityEngine.Object.Destroy(gameObject);
			return;
		}
		DeadDriverPose limp;
		CarjackVictim carjackVictim = TakeOut(gameObject, vehicle, flag, out limp);
		gameObject.name = (flag ? "Dead Driver" : "Carjacked Driver");
		carjackVictim.entry = e;
		carjackVictim.rig = componentInChildren;
		carjackVictim.dead = flag;
		carjackVictim.limp = limp;
		if (limp != null)
		{
			limp.external = true;
			limp.StopHorn();
		}
	}

	private CarjackVictim TakeOut(GameObject go, CityVehicle v, bool dead, out DeadDriverPose limp)
	{
		CarjackVictim carjackVictim = go.AddComponent<CarjackVictim>();
		DriverBody component = go.GetComponent<DriverBody>();
		if (component != null)
		{
			carjackVictim.woundBone = component.WoundBone;
			carjackVictim.woundLocal = component.WoundLocal;
			carjackVictim.woundDir = component.WoundDir;
			UnityEngine.Object.DestroyImmediate(component);
		}
		Rigidbody component2 = go.GetComponent<Rigidbody>();
		if (component2 != null)
		{
			UnityEngine.Object.DestroyImmediate(component2);
		}
		if (v != null && v.TryGetComponent<DeadDriverCar>(out var component3))
		{
			UnityEngine.Object.Destroy(component3);
		}
		limp = (dead ? go.GetComponent<DeadDriverPose>() : null);
		go.transform.SetParent(base.transform, worldPositionStays: true);
		Renderer[] componentsInChildren = go.GetComponentsInChildren<Renderer>();
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].shadowCastingMode = ShadowCastingMode.On;
		}
		return carjackVictim;
	}

	internal void OnKilled(DriverBody b, Vector3 point, Vector3 dir, bool local)
	{
		if (b == null || b.Vehicle == null)
		{
			return;
		}
		CityVehicle vehicle = b.Vehicle;
		if (_drivers.TryGetValue(vehicle, out var value) && value == b.gameObject)
		{
			_drivers.Remove(vehicle);
		}
		_left.Remove(vehicle);
		_dead[vehicle] = b;
		vehicle.Occupant = b.gameObject;
		b.Die(dir);
		if (local)
		{
			PedestrianSystem.RaiseKilled(point, byCar: false);
			PedestrianSystem.Alarm(point, 45f);
			try
			{
				NetKilled?.Invoke(vehicle);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}
		if (local && vehicle.State == CityVehicle.Mode.Traffic)
		{
			CityVehicles.KnockLoose(vehicle, Vector3.zero);
		}
		if (vehicle.State == CityVehicle.Mode.Local && !vehicle.Driven)
		{
			DeadDriverCar deadDriverCar = vehicle.GetComponent<DeadDriverCar>();
			if (deadDriverCar == null)
			{
				deadDriverCar = vehicle.gameObject.AddComponent<DeadDriverCar>();
			}
			deadDriverCar.Begin(vehicle, (b.Pose != null) ? b.Pose.Side : 1f);
		}
		CapDead();
	}

	public static void ApplyRemoteKill(CityVehicle v)
	{
		TrafficDrivers instance = Instance;
		if (!(instance == null) && !(v == null) && !instance._dead.ContainsKey(v))
		{
			if (instance._drivers.TryGetValue(v, out var value) && value != null && value.TryGetComponent<DriverBody>(out var component))
			{
				instance.OnKilled(component, component.transform.position + Vector3.up, v.transform.right, local: false);
			}
			else if (v.NetIndex >= 0)
			{
				instance._remoteDead[v.NetIndex] = Time.time;
			}
		}
	}

	private void CapDead()
	{
		Camera main = Camera.main;
		Vector3 vector = ((main != null) ? main.transform.position : Vector3.zero);
		while (_dead.Count > 8)
		{
			CityVehicle v = null;
			float num = -1f;
			foreach (KeyValuePair<CityVehicle, DriverBody> item in _dead)
			{
				float num2 = ((item.Key != null) ? (item.Key.transform.position - vector).sqrMagnitude : float.MaxValue);
				if (num2 > num)
				{
					num = num2;
					v = item.Key;
				}
			}
			RemoveDead(v);
		}
	}

	private void RemoveDead(CityVehicle v)
	{
		if (!_dead.TryGetValue(v, out var value))
		{
			_dead.Remove(v);
			return;
		}
		_dead.Remove(v);
		if (!(value == null))
		{
			if (v != null && v.Occupant == value.gameObject)
			{
				v.Occupant = null;
			}
			if (v != null && v.TryGetComponent<DeadDriverCar>(out var component))
			{
				UnityEngine.Object.Destroy(component);
			}
			UnityEngine.Object.Destroy(value.gameObject);
		}
	}

	private void Eject(CityVehicle v, DriverBody b)
	{
		_dead.Remove(v);
		if (!(b == null))
		{
			GameObject gameObject = b.gameObject;
			if (v.Occupant == gameObject)
			{
				v.Occupant = null;
			}
			BountyRig componentInChildren = gameObject.GetComponentInChildren<BountyRig>();
			DeadDriverPose limp;
			CarjackVictim carjackVictim = TakeOut(gameObject, v, dead: true, out limp);
			if (limp != null)
			{
				UnityEngine.Object.Destroy(limp);
			}
			gameObject.name = "Dead Driver";
			if (componentInChildren == null)
			{
				UnityEngine.Object.Destroy(gameObject);
				return;
			}
			Transform transform = v.transform;
			Vector3 vector = transform.position - transform.right * ((v.Model != null) ? (v.Model.HalfWidth + 0.55f) : 1.4f);
			vector.y = HumanRagdoll.GroundUnder(vector + Vector3.up).y;
			gameObject.transform.SetPositionAndRotation(vector, Quaternion.LookRotation(-transform.right, Vector3.up));
			componentInChildren.Sit = 0.5f;
			carjackVictim.rig = componentInChildren;
			carjackVictim.DropDead(-transform.right * 0.8f, v.Colliders);
		}
	}

	private void Update()
	{
		if (Time.time < _next)
		{
			return;
		}
		_next = Time.time + 0.12f;
		CityTrafficSystem instance = CityTrafficSystem.Instance;
		Camera main = Camera.main;
		if (instance == null || main == null)
		{
			if (_drivers.Count > 0 || _dead.Count > 0)
			{
				OnDestroy();
			}
			Instance = this;
			return;
		}
		Vector3 position = main.transform.position;
		float num = radius * radius;
		float num2 = (radius + 20f) * (radius + 20f);
		_remove.Clear();
		foreach (KeyValuePair<CityVehicle, GameObject> driver in _drivers)
		{
			CityVehicle key = driver.Key;
			if (key == null || driver.Value == null)
			{
				_remove.Add(key);
			}
			else if (key.State != CityVehicle.Mode.Traffic)
			{
				if (!_left.TryGetValue(key, out var value))
				{
					value = (_left[key] = Time.time);
				}
				if (key.State != CityVehicle.Mode.Remote || !(Time.time - value < 0.6f))
				{
					if (key.Occupant == driver.Value)
					{
						key.Occupant = null;
					}
					Vector3 at = key.transform.position - key.transform.right * 1.4f;
					at.y = key.transform.position.y;
					PedestrianSystem.SpawnFleeing(at, key.transform.position + key.transform.right * 2f);
					_remove.Add(key);
				}
			}
			else
			{
				_left.Remove(key);
				if ((key.transform.position - position).sqrMagnitude > num2)
				{
					_remove.Add(key);
				}
			}
		}
		foreach (CityVehicle item in _remove)
		{
			if (item != null && _drivers.TryGetValue(item, out var value2) && value2 != null)
			{
				if (item.Occupant == value2)
				{
					item.Occupant = null;
				}
				UnityEngine.Object.Destroy(value2);
			}
			if (item != null)
			{
				_left.Remove(item);
			}
			_drivers.Remove(item);
		}
		_remove.Clear();
		_eject.Clear();
		foreach (KeyValuePair<CityVehicle, DriverBody> item2 in _dead)
		{
			CityVehicle key2 = item2.Key;
			DriverBody value3 = item2.Value;
			if (key2 == null || value3 == null)
			{
				_remove.Add(key2);
				continue;
			}
			bool num3 = key2.State == CityVehicle.Mode.Traffic && Time.time - value3.DiedAt > 5f;
			bool flag = (key2.transform.position - position).sqrMagnitude > deadRadius * deadRadius;
			if (num3 || flag)
			{
				_remove.Add(key2);
			}
			else if (key2.Driven)
			{
				_eject.Add(key2);
			}
		}
		foreach (CityVehicle item3 in _remove)
		{
			RemoveDead(item3);
		}
		foreach (CityVehicle item4 in _eject)
		{
			if (_dead.TryGetValue(item4, out var value4))
			{
				Eject(item4, value4);
			}
		}
		int num4 = 0;
		foreach (CityTrafficSystem.GroundCar car in instance.cars)
		{
			CityVehicle vehicle = car.vehicle;
			if (!(vehicle == null) && vehicle.State == CityVehicle.Mode.Traffic && !_drivers.ContainsKey(vehicle) && !_dead.ContainsKey(vehicle) && vehicle.Model != null && vehicle.Model.seats != null && vehicle.Model.seats.Length != 0 && !((vehicle.transform.position - position).sqrMagnitude > num))
			{
				GameObject gameObject = MakeDriver(vehicle);
				_drivers[vehicle] = gameObject;
				vehicle.Occupant = gameObject;
				if (_remoteDead.Remove(vehicle.NetIndex) && gameObject.TryGetComponent<DriverBody>(out var component))
				{
					OnKilled(component, gameObject.transform.position + Vector3.up, vehicle.transform.right, local: false);
				}
				if (++num4 >= 1)
				{
					break;
				}
			}
		}
		if (_remoteDead.Count <= 0 || num4 != 0)
		{
			return;
		}
		int num5 = -1;
		foreach (KeyValuePair<int, float> item5 in _remoteDead)
		{
			if (Time.time - item5.Value > 180f)
			{
				num5 = item5.Key;
				break;
			}
			CityVehicle cityVehicle = CityVehicles.Find(item5.Key);
			if (cityVehicle == null || cityVehicle.Model == null || cityVehicle.Model.seats == null || cityVehicle.Model.seats.Length == 0)
			{
				num5 = item5.Key;
				break;
			}
			if (cityVehicle.State != CityVehicle.Mode.Traffic && !cityVehicle.Driven && !(cityVehicle.Occupant != null) && !_dead.ContainsKey(cityVehicle) && !((cityVehicle.transform.position - position).sqrMagnitude > num))
			{
				GameObject gameObject2 = (cityVehicle.Occupant = MakeDriver(cityVehicle));
				if (gameObject2.TryGetComponent<DriverBody>(out var component2))
				{
					OnKilled(component2, gameObject2.transform.position + Vector3.up, cityVehicle.transform.right, local: false);
					component2.Pose?.SkipToRest();
				}
				num5 = item5.Key;
				break;
			}
		}
		if (num5 >= 0)
		{
			_remoteDead.Remove(num5);
		}
	}

	private static GameObject MakeDriver(CityVehicle v)
	{
		GameObject gameObject = new GameObject("Driver");
		gameObject.transform.SetParent(v.transform, worldPositionStays: false);
		gameObject.transform.localPosition = v.Model.seats[0];
		gameObject.transform.localRotation = Quaternion.identity;
		try
		{
			System.Random random = new System.Random(v.NetIndex * 7919 + 17);
			ZoneId zone = (CityZones.HasLayout ? CityZones.ZoneAt(v.transform.position) : ZoneId.Downtown);
			BountyRig bountyRig = HumanFactory.Create(HumanFactory.RandomLook(random, zone), gameObject.transform);
			bountyRig.Sit = 1f;
			gameObject.transform.localPosition = v.Model.seats[0] - Vector3.up * bountyRig.HipHeight;
			Renderer[] componentsInChildren = gameObject.GetComponentsInChildren<Renderer>();
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].shadowCastingMode = ShadowCastingMode.Off;
			}
			gameObject.AddComponent<DriverBody>().Init(v, bountyRig, random.Next());
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		return gameObject;
	}
}
