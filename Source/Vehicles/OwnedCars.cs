using System;
using System.Collections.Generic;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Vehicles;

public static class OwnedCars
{
	public const int NetIndexBase = 40000;

	private static readonly List<OwnedCarData> _cars = new List<OwnedCarData>();

	private static readonly Dictionary<int, CityVehicle> _spawned = new Dictionary<int, CityVehicle>();

	private static readonly Dictionary<int, CityVehicle> _mirrors = new Dictionary<int, CityVehicle>();

	private static int _nextId = 1;

	private static Transform _root;

	public static IReadOnlyList<OwnedCarData> All => _cars;

	public static int Count => _cars.Count;

	public static event Action Changed;

	public static event Action<CityVehicle, OwnedCarData> Spawned;

	public static event Action<CityVehicle, OwnedCarData> Removed;

	public static event Action<OwnedCarData> Bought;

	public static event Action<CityVehicle, OwnedCarData> Restyled;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_cars.Clear();
		_spawned.Clear();
		_mirrors.Clear();
		_nextId = 1;
		_root = null;
		OwnedCars.Changed = null;
		OwnedCars.Spawned = null;
		OwnedCars.Removed = null;
		OwnedCars.Bought = null;
		OwnedCars.Restyled = null;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Install()
	{
		CityVehicle.LockedReason = delegate(CityVehicle v)
		{
			OwnedVehicle ownedVehicle = ((v != null) ? v.GetComponent<OwnedVehicle>() : null);
			if (!(ownedVehicle != null) || !ownedVehicle.mirror)
			{
				return (string)null;
			}
			return (!string.IsNullOrEmpty(ownedVehicle.ownerName)) ? ("Locked (" + ownedVehicle.ownerName + "'s car)") : "Locked (someone's car)";
		};
	}

	public static CityVehicle VehicleOf(OwnedCarData c)
	{
		if (c == null || !_spawned.TryGetValue(c.id, out var value))
		{
			return null;
		}
		if (value == null)
		{
			_spawned.Remove(c.id);
			return null;
		}
		return value;
	}

	public static OwnedCarData Find(int id)
	{
		return _cars.Find((OwnedCarData c) => c.id == id);
	}

	public static OwnedCarData DataOf(CityVehicle v)
	{
		if (v == null)
		{
			return null;
		}
		OwnedVehicle component = v.GetComponent<OwnedVehicle>();
		if (!(component != null) || component.mirror)
		{
			return null;
		}
		return Find(component.carId);
	}

	public static bool IsMine(CityVehicle v)
	{
		return DataOf(v) != null;
	}

	public static IEnumerable<(OwnedCarData data, CityVehicle vehicle)> OutInWorld()
	{
		foreach (OwnedCarData car in _cars)
		{
			CityVehicle cityVehicle = VehicleOf(car);
			if (cityVehicle != null)
			{
				yield return (data: car, vehicle: cityVehicle);
			}
		}
	}

	public static OwnedCarData Add(CarModelInfo model, CarPaint paint)
	{
		OwnedCarData ownedCarData = new OwnedCarData
		{
			id = _nextId++,
			model = model.id,
			paint = paint.id,
			plate = NewPlate(),
			stored = true,
			bought = DateTime.Now.Ticks
		};
		_cars.Add(ownedCarData);
		try
		{
			OwnedCars.Bought?.Invoke(ownedCarData);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		RaiseChanged();
		return ownedCarData;
	}

	public static CityVehicle Spawn(OwnedCarData c, Vector3 position, Quaternion rotation, bool scripted = false)
	{
		if (c == null)
		{
			return null;
		}
		CityVehicle cityVehicle = VehicleOf(c);
		if (cityVehicle != null)
		{
			return cityVehicle;
		}
		CarModelInfo carModelInfo = c.Info ?? CarCatalog.Models[0];
		CityVehicle cityVehicle2 = Create(carModelInfo, c.Paint, "My " + carModelInfo.name + " [" + c.plate + "]", position, rotation);
		OwnedVehicle ownedVehicle = cityVehicle2.gameObject.AddComponent<OwnedVehicle>();
		ownedVehicle.carId = c.id;
		ownedVehicle.owner = CityNet.LocalId;
		ownedVehicle.plate = c.plate;
		ownedVehicle.modelId = c.model;
		ownedVehicle.paintId = c.paint;
		ownedVehicle.style = CarMods.StyleOf(c);
		ownedVehicle.Vehicle = cityVehicle2;
		cityVehicle2.NetIndex = NetIndexFor(CityNet.LocalId, c.id);
		cityVehicle2.OwnerId = ((CityNet.Role == CityNet.NetRole.Offline) ? byte.MaxValue : CityNet.LocalId);
		cityVehicle2.scriptedPose = scripted;
		cityVehicle2.EnterLocal(Vector3.zero);
		if (scripted)
		{
			cityVehicle2.Body.isKinematic = true;
		}
		CarCatalog.Tune(cityVehicle2, carModelInfo, c);
		CarMods.ApplyLook(cityVehicle2, c);
		cityVehicle2.SetLights(on: false);
		MinimapMarker minimapMarker = MinimapMarker.Add(cityVehicle2.gameObject, MinimapIcon.Car, c.Paint.Swatch, "", "My " + carModelInfo.name, clampToEdge: false, 22f, 20);
		minimapMarker.rotateWithObject = true;
		minimapMarker.category = MapCategory.MyCars;
		_spawned[c.id] = cityVehicle2;
		c.stored = false;
		c.position = position;
		c.yaw = rotation.eulerAngles.y;
		try
		{
			OwnedCars.Spawned?.Invoke(cityVehicle2, c);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		if (c.damage > 0.01f)
		{
			CarDamage.Of(cityVehicle2).Set(100f - c.damage);
		}
		RaiseChanged();
		return cityVehicle2;
	}

	public static void Refit(OwnedCarData c)
	{
		if (c == null)
		{
			return;
		}
		CityVehicle cityVehicle = VehicleOf(c);
		if (cityVehicle != null)
		{
			CarCatalog.Tune(cityVehicle, c.Info, c);
			CarMods.ApplyLook(cityVehicle, c);
			OwnedVehicle component = cityVehicle.GetComponent<OwnedVehicle>();
			if (component != null)
			{
				component.paintId = c.paint;
				component.style = CarMods.StyleOf(c);
			}
			MinimapMarker component2 = cityVehicle.GetComponent<MinimapMarker>();
			if (component2 != null)
			{
				component2.color = c.Paint.Swatch;
			}
			try
			{
				OwnedCars.Restyled?.Invoke(cityVehicle, c);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}
		RaiseChanged();
	}

	public static void Store(OwnedCarData c, string garageName)
	{
		if (c == null)
		{
			return;
		}
		CityVehicle cityVehicle = VehicleOf(c);
		_spawned.Remove(c.id);
		c.stored = true;
		if (!string.IsNullOrEmpty(garageName))
		{
			c.garage = garageName;
		}
		if (cityVehicle != null)
		{
			c.damage = 100f - CarDamage.HealthOf(cityVehicle);
			if (CityPlayerDriver.Local != null && CityPlayerDriver.Local.Vehicle == cityVehicle)
			{
				CityPlayerDriver.Local.Exit();
			}
			try
			{
				OwnedCars.Removed?.Invoke(cityVehicle, c);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
			UnityEngine.Object.Destroy(cityVehicle.gameObject);
		}
		RaiseChanged();
	}

	private static CityVehicle Create(CarModelInfo info, CarPaint paint, string name, Vector3 position, Quaternion rotation)
	{
		CityRuntimeMaterials.Ensure();
		if (_root == null)
		{
			_root = new GameObject("Owned Cars").transform;
		}
		CityVehicle cityVehicle = CityVehicle.Create(info.Model, paint.Material, null, darkRims: false, _root, name);
		cityVehicle.transform.SetPositionAndRotation(position, rotation);
		cityVehicle.Body.position = position;
		cityVehicle.Body.rotation = rotation;
		return cityVehicle;
	}

	public static bool FindClearSpot(CarModelInfo info, ref Vector3 position, Quaternion rotation, float step = 6.5f, int tries = 5)
	{
		Vector3 vector = rotation * Vector3.forward;
		for (int i = 0; i < tries; i++)
		{
			float num = ((i == 0) ? 0f : ((float)((i + 1) / 2) * step * ((i % 2 == 1) ? 1f : (-1f))));
			Vector3 vector2 = position + vector * num;
			if (IsClear(info, vector2, rotation))
			{
				position = vector2;
				return true;
			}
		}
		return false;
	}

	public static bool IsClear(CarModelInfo info, Vector3 position, Quaternion rotation)
	{
		CityCarFactory.Model model = info.Model;
		if (model == null)
		{
			return true;
		}
		Vector3 halfExtents = new Vector3(model.HalfWidth + 0.15f, 0.65f, model.HalfLength + 0.25f);
		Collider[] array = Physics.OverlapBox(position + rotation * new Vector3(0f, halfExtents.y + 0.35f, 0f), halfExtents, rotation, -1, QueryTriggerInteraction.Ignore);
		foreach (Collider collider in array)
		{
			if (!(collider == null))
			{
				if (collider.GetComponentInParent<CityVehicle>() != null)
				{
					return false;
				}
				if (collider.GetComponentInParent<CharacterController>() != null)
				{
					return false;
				}
				if (collider.bounds.max.y > position.y + 0.6f)
				{
					return false;
				}
			}
		}
		return true;
	}

	public static void RaiseChanged()
	{
		try
		{
			OwnedCars.Changed?.Invoke();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	private static string NewPlate()
	{
		System.Random random = new System.Random(Environment.TickCount ^ (_nextId * 7919));
		string s;
		do
		{
			s = "ABCDEFGHJKLMNPRSTUVWXYZ"[random.Next("ABCDEFGHJKLMNPRSTUVWXYZ".Length)].ToString() + "ABCDEFGHJKLMNPRSTUVWXYZ"[random.Next("ABCDEFGHJKLMNPRSTUVWXYZ".Length)] + "ABCDEFGHJKLMNPRSTUVWXYZ"[random.Next("ABCDEFGHJKLMNPRSTUVWXYZ".Length)] + "-" + "0123456789"[random.Next(10)] + "0123456789"[random.Next(10)] + "0123456789"[random.Next(10)] + "0123456789"[random.Next(10)];
		}
		while (_cars.Exists((OwnedCarData c) => c.plate == s));
		return s;
	}

	public static List<OwnedCarData> Capture()
	{
		List<OwnedCarData> list = new List<OwnedCarData>(_cars.Count);
		foreach (OwnedCarData car in _cars)
		{
			CityVehicle cityVehicle = VehicleOf(car);
			if (cityVehicle != null)
			{
				car.position = cityVehicle.transform.position;
				car.yaw = cityVehicle.transform.eulerAngles.y;
				car.stored = false;
				car.damage = 100f - CarDamage.HealthOf(cityVehicle);
				if (car.position.y < -30f)
				{
					car.stored = true;
				}
			}
			list.Add(Copy(car));
		}
		return list;
	}

	public static void Restore(List<OwnedCarData> saved)
	{
		foreach (CityVehicle value in _spawned.Values)
		{
			if (value != null)
			{
				UnityEngine.Object.Destroy(value.gameObject);
			}
		}
		_spawned.Clear();
		_cars.Clear();
		_nextId = 1;
		if (saved != null)
		{
			foreach (OwnedCarData item in saved)
			{
				if (item != null && CarCatalog.Find(item.model) != null)
				{
					OwnedCarData ownedCarData = Copy(item);
					_cars.Add(ownedCarData);
					_nextId = Mathf.Max(_nextId, ownedCarData.id + 1);
				}
			}
		}
		foreach (OwnedCarData car in _cars)
		{
			if (!car.stored)
			{
				Quaternion rotation = Quaternion.Euler(0f, car.yaw, 0f);
				Vector3 position = car.position;
				if (car.position.y < -30f || !IsClear(car.Info, position, rotation))
				{
					car.stored = true;
				}
				else
				{
					Spawn(car, position, rotation);
				}
			}
		}
		RaiseChanged();
	}

	private static OwnedCarData Copy(OwnedCarData c)
	{
		return new OwnedCarData
		{
			id = c.id,
			model = c.model,
			paint = c.paint,
			plate = c.plate,
			stored = c.stored,
			garage = c.garage,
			position = c.position,
			yaw = c.yaw,
			bought = c.bought,
			rims = (c.rims ?? ""),
			tint = c.tint,
			underglow = (c.underglow ?? ""),
			engine = c.engine,
			turbo = c.turbo,
			tires = c.tires,
			brakes = c.brakes,
			damage = Mathf.Clamp(c.damage, 0f, 100f)
		};
	}

	public static float DamageOf(OwnedCarData c)
	{
		if (c == null)
		{
			return 0f;
		}
		CityVehicle cityVehicle = VehicleOf(c);
		if (!(cityVehicle != null))
		{
			return Mathf.Clamp(c.damage, 0f, 100f);
		}
		return 100f - CarDamage.HealthOf(cityVehicle);
	}

	public static void SetDamage(OwnedCarData c, float damage)
	{
		if (c != null)
		{
			c.damage = Mathf.Clamp(damage, 0f, 100f);
			CityVehicle cityVehicle = VehicleOf(c);
			if (cityVehicle != null)
			{
				CarDamage.Of(cityVehicle).Set(100f - c.damage);
			}
			RaiseChanged();
		}
	}

	public static int NetIndexFor(byte owner, int carId)
	{
		return 40000 + ((owner != byte.MaxValue) ? owner : 0) * 2000 + carId % 2000;
	}

	public static void Reindex()
	{
		foreach (KeyValuePair<int, CityVehicle> item in _spawned)
		{
			CityVehicle value = item.Value;
			if (!(value == null))
			{
				value.NetIndex = NetIndexFor(CityNet.LocalId, item.Key);
				value.OwnerId = ((CityNet.Role == CityNet.NetRole.Offline) ? byte.MaxValue : CityNet.LocalId);
				OwnedVehicle component = value.GetComponent<OwnedVehicle>();
				if (component != null)
				{
					component.owner = CityNet.LocalId;
				}
			}
		}
	}

	public static IEnumerable<(CityVehicle vehicle, OwnedCarData data)> SpawnedCars()
	{
		foreach (KeyValuePair<int, CityVehicle> item in _spawned)
		{
			if (item.Value != null)
			{
				yield return (vehicle: item.Value, data: Find(item.Key));
			}
		}
	}

	public static CityVehicle SpawnMirror(byte owner, int netIndex, string modelId, string paintId, string plate, string ownerName, Vector3 position, Quaternion rotation, string style = null)
	{
		if (_mirrors.TryGetValue(netIndex, out var value) && value != null)
		{
			OwnedVehicle component = value.GetComponent<OwnedVehicle>();
			if (component != null)
			{
				component.paintId = paintId;
				component.style = style ?? "";
			}
			CarMods.ApplyStyle(value, paintId, style);
			return value;
		}
		CarModelInfo carModelInfo = CarCatalog.Find(modelId) ?? CarCatalog.Models[0];
		CarPaint carPaint = CarCatalog.Paint(paintId);
		CityVehicle cityVehicle = Create(carModelInfo, carPaint, (string.IsNullOrEmpty(ownerName) ? "Friend" : ownerName) + "'s " + carModelInfo.name, position, rotation);
		OwnedVehicle ownedVehicle = cityVehicle.gameObject.AddComponent<OwnedVehicle>();
		ownedVehicle.mirror = true;
		ownedVehicle.owner = owner;
		ownedVehicle.ownerName = ownerName ?? "";
		ownedVehicle.plate = plate ?? "";
		ownedVehicle.modelId = carModelInfo.id;
		ownedVehicle.paintId = carPaint.id;
		ownedVehicle.style = style ?? "";
		ownedVehicle.Vehicle = cityVehicle;
		cityVehicle.NetIndex = netIndex;
		cityVehicle.EnterRemote();
		CityVehicles.SetRemote(cityVehicle, owner, driven: false);
		cityVehicle.PushRemoteState(position, rotation, Vector3.zero, 0f, braking: false, lights: false, snap: true);
		CarMods.ApplyStyle(cityVehicle, carPaint.id, style);
		_mirrors[netIndex] = cityVehicle;
		return cityVehicle;
	}

	public static CityVehicle Mirror(int netIndex)
	{
		if (!_mirrors.TryGetValue(netIndex, out var value))
		{
			return null;
		}
		return value;
	}

	public static void RemoveMirror(int netIndex)
	{
		if (!_mirrors.TryGetValue(netIndex, out var value))
		{
			return;
		}
		_mirrors.Remove(netIndex);
		if (!(value == null))
		{
			if (CityPlayerDriver.Local != null && CityPlayerDriver.Local.Vehicle == value)
			{
				CityPlayerDriver.Local.Exit();
			}
			UnityEngine.Object.Destroy(value.gameObject);
		}
	}

	public static void RemoveMirrors(byte owner = byte.MaxValue)
	{
		List<int> list = new List<int>();
		foreach (KeyValuePair<int, CityVehicle> mirror in _mirrors)
		{
			if (owner == byte.MaxValue || !(mirror.Value != null) || mirror.Value.GetComponent<OwnedVehicle>()?.owner == owner)
			{
				list.Add(mirror.Key);
			}
		}
		foreach (int item in list)
		{
			RemoveMirror(item);
		}
	}

	public static bool IsMirrorIndex(int netIndex)
	{
		return _mirrors.ContainsKey(netIndex);
	}
}
