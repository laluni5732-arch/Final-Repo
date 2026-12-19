using System;
using System.Collections.Generic;
using Bounties;
using Devices;
using UnityEngine;

namespace Districts;

public class JailBlock : MonoBehaviour
{
	public string facilityId;

	public ZoneId zone;

	private static readonly List<JailBlock> All = new List<JailBlock>();

	private static readonly List<string> _booked = new List<string>();

	private readonly List<GameObject> _inmates = new List<GameObject>();

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		All.Clear();
		_booked.Clear();
	}

	private void OnEnable()
	{
		if (!All.Contains(this))
		{
			All.Add(this);
		}
		Refresh();
	}

	private void OnDisable()
	{
		All.Remove(this);
	}

	public static void Book(BountyDefinition def)
	{
		if (def == null)
		{
			return;
		}
		_booked.Remove(def.Id);
		_booked.Add(def.Id);
		foreach (JailBlock item in All)
		{
			if (item != null)
			{
				item.Refresh();
			}
		}
	}

	private static void SeedFromAccount()
	{
		if (_booked.Count > 0)
		{
			return;
		}
		NetAccount current = NetAccounts.Current;
		if (current == null)
		{
			return;
		}
		List<ContractRecord> list = new List<ContractRecord>(current.contracts);
		list.Sort((ContractRecord a, ContractRecord b) => a.updated.CompareTo(b.updated));
		foreach (ContractRecord item in list)
		{
			if (item.state == 3 && !_booked.Contains(item.bountyId))
			{
				_booked.Add(item.bountyId);
			}
		}
	}

	private void Refresh()
	{
		SeedFromAccount();
		foreach (GameObject inmate in _inmates)
		{
			if (inmate != null)
			{
				UnityEngine.Object.Destroy(inmate);
			}
		}
		_inmates.Clear();
		Facility facility = CityFacilities.Find(facilityId);
		if (facility == null || facility.cells.Count == 0)
		{
			return;
		}
		int num = 0;
		int num2 = _booked.Count - 1;
		while (num2 >= 0 && num < facility.cells.Count)
		{
			BountyDefinition bountyDefinition = BountyManager.Find(_booked[num2]);
			if (!(bountyDefinition == null) && (facility.kind != FacilityKind.Jail || bountyDefinition.zone == zone))
			{
				_inmates.Add(SpawnInmate(bountyDefinition, facility.cells[num++]));
			}
			num2--;
		}
	}

	private GameObject SpawnInmate(BountyDefinition def, Pose cell)
	{
		GameObject gameObject = new GameObject("Inmate - " + def.subjectName);
		gameObject.transform.SetParent(base.transform, worldPositionStays: true);
		gameObject.transform.SetPositionAndRotation(cell.position, cell.rotation);
		float num = Mathf.Min(1f, 2.7f / Mathf.Max(0.5f, def.height));
		gameObject.transform.localScale = Vector3.one * num;
		try
		{
			BountyRig bountyRig = BountyTarget.SpawnModel(def, gameObject.transform).gameObject.AddComponent<BountyRig>();
			bountyRig.Hunch = def.hunch + 6f;
			bountyRig.Init(gameObject.transform, def.animatorController);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		return gameObject;
	}
}
