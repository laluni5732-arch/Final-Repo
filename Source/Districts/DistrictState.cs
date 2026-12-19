using System;
using System.Collections.Generic;
using GameHUD;
using GameMenu;
using UnityEngine;

namespace Districts;

public static class DistrictState
{
	private static readonly HashSet<string> _houses = new HashSet<string>();

	private static readonly Dictionary<string, ItemContainer> _storages = new Dictionary<string, ItemContainer>();

	private static DistrictSaveData _pending;

	private static string _hotel = "";

	private static string _home = "";

	private static int _hotelRoom;

	public static IReadOnlyCollection<string> Houses => _houses;

	public static string Hotel => _hotel;

	public static int HotelRoom => _hotelRoom;

	public static string Home => _home;

	public static event Action Changed;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_houses.Clear();
		_storages.Clear();
		_pending = null;
		_hotel = (_home = "");
		_hotelRoom = 0;
		DistrictState.Changed = null;
	}

	public static bool OwnsHouse(string id)
	{
		if (!string.IsNullOrEmpty(id))
		{
			return _houses.Contains(id);
		}
		return false;
	}

	public static bool HasHotelRoom(string hotelId)
	{
		if (!string.IsNullOrEmpty(hotelId))
		{
			return _hotel == hotelId;
		}
		return false;
	}

	public static void AddHouse(string id)
	{
		if (!string.IsNullOrEmpty(id) && _houses.Add(id))
		{
			DistrictState.Changed?.Invoke();
		}
	}

	public static void BookHotel(string id, int room = 0)
	{
		_hotel = id ?? "";
		_hotelRoom = ((!string.IsNullOrEmpty(_hotel)) ? room : 0);
		DistrictState.Changed?.Invoke();
	}

	public static void SetHotelRoom(int room)
	{
		if (!string.IsNullOrEmpty(_hotel) && room != _hotelRoom)
		{
			_hotelRoom = room;
			DistrictState.Changed?.Invoke();
		}
	}

	public static void CheckOut()
	{
		if (_home == _hotel)
		{
			_home = "";
		}
		_hotel = "";
		_hotelRoom = 0;
		DistrictState.Changed?.Invoke();
	}

	public static void SetHome(string id)
	{
		_home = id ?? "";
		DistrictState.Changed?.Invoke();
	}

	public static ItemContainer Storage(string id, string displayName, int size)
	{
		if (_storages.TryGetValue(id, out var value) && value != null)
		{
			return value;
		}
		value = new ItemContainer(displayName, size);
		_storages[id] = value;
		if (_pending != null)
		{
			StorageSave storageSave = _pending.storages.Find((StorageSave s) => s.id == id);
			if (storageSave != null)
			{
				SaveSystem.ReadContainer(value, storageSave.slots);
			}
		}
		return value;
	}

	public static DistrictSaveData Capture()
	{
		DistrictSaveData districtSaveData = new DistrictSaveData
		{
			hotel = _hotel,
			hotelRoom = _hotelRoom,
			home = _home
		};
		districtSaveData.houses.AddRange(_houses);
		HashSet<string> hashSet = new HashSet<string>();
		foreach (KeyValuePair<string, ItemContainer> storage in _storages)
		{
			if (storage.Value != null)
			{
				StorageSave storageSave = new StorageSave
				{
					id = storage.Key
				};
				SaveSystem.WriteContainer(storage.Value, storageSave.slots);
				districtSaveData.storages.Add(storageSave);
				hashSet.Add(storage.Key);
			}
		}
		if (_pending != null)
		{
			foreach (StorageSave storage2 in _pending.storages)
			{
				if (storage2 != null && !hashSet.Contains(storage2.id))
				{
					districtSaveData.storages.Add(storage2);
				}
			}
		}
		return districtSaveData;
	}

	public static void Load(DistrictSaveData data)
	{
		_houses.Clear();
		_storages.Clear();
		_pending = data ?? new DistrictSaveData();
		DistrictSaveData pending = _pending;
		if (pending.houses == null)
		{
			pending.houses = new List<string>();
		}
		pending = _pending;
		if (pending.storages == null)
		{
			pending.storages = new List<StorageSave>();
		}
		foreach (string house in _pending.houses)
		{
			if (!string.IsNullOrEmpty(house))
			{
				_houses.Add(house);
			}
		}
		_hotel = _pending.hotel ?? "";
		_hotelRoom = ((!string.IsNullOrEmpty(_hotel)) ? _pending.hotelRoom : 0);
		_home = _pending.home ?? "";
		DistrictState.Changed?.Invoke();
	}
}
