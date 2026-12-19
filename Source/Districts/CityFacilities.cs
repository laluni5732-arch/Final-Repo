using System;
using System.Collections.Generic;
using UnityEngine;

namespace Districts;

public static class CityFacilities
{
	private static readonly List<Facility> _all = new List<Facility>();

	public static IReadOnlyList<Facility> All => _all;

	public static event Action Changed;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_all.Clear();
		CityFacilities.Changed = null;
	}

	public static void Clear()
	{
		_all.Clear();
		CityFacilities.Changed?.Invoke();
	}

	public static void Register(Facility f)
	{
		if (f != null)
		{
			_all.RemoveAll((Facility x) => x.id == f.id);
			_all.Add(f);
			CityFacilities.Changed?.Invoke();
		}
	}

	public static Facility Find(string id)
	{
		if (!string.IsNullOrEmpty(id))
		{
			return _all.Find((Facility f) => f.id == id);
		}
		return null;
	}

	public static IEnumerable<Facility> OfKind(FacilityKind kind)
	{
		foreach (Facility item in _all)
		{
			if (item.kind == kind)
			{
				yield return item;
			}
		}
	}

	public static Facility Nearest(FacilityKind kind, Vector3 from, ZoneId? zone = null)
	{
		Facility result = null;
		float num = float.MaxValue;
		foreach (Facility item in _all)
		{
			if (item.kind == kind && (!zone.HasValue || item.zone == zone.Value))
			{
				float sqrMagnitude = (item.door - from).sqrMagnitude;
				if (sqrMagnitude < num)
				{
					num = sqrMagnitude;
					result = item;
				}
			}
		}
		return result;
	}

	public static Facility HospitalFor(Vector3 at)
	{
		return Nearest(FacilityKind.Hospital, at, CityZones.ZoneAt(at)) ?? Nearest(FacilityKind.Hospital, at);
	}
}
