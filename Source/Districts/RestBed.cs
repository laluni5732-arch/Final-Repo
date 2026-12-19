using System.Collections.Generic;
using CyberpunkCity;
using GameHUD;
using GameMenu;
using UnityEngine;

namespace Districts;

public class RestBed : CityInteractable
{
	public string facilityId = "";

	public string place = "";

	public static readonly List<RestBed> All = new List<RestBed>();

	public static RestBed Apartment
	{
		get
		{
			foreach (RestBed item in All)
			{
				if (item != null && string.IsNullOrEmpty(item.facilityId))
				{
					return item;
				}
			}
			return null;
		}
	}

	private string Denied
	{
		get
		{
			Facility facility = CityFacilities.Find(facilityId);
			if (facility == null)
			{
				return null;
			}
			if (facility.kind == FacilityKind.House && !DistrictState.OwnsHouse(facilityId))
			{
				return "Not your bed (this house isn't yours)";
			}
			if (facility.kind == FacilityKind.Hotel && !DistrictState.HasHotelRoom(facilityId))
			{
				return "Not your room (book one at the front desk)";
			}
			return null;
		}
	}

	public override string Prompt
	{
		get
		{
			object obj = Denied;
			if (obj == null)
			{
				if (!(DistrictState.Home == facilityId))
				{
					return "Sleep here (heal, save + make it home)";
				}
				obj = "Sleep (heal + save)";
			}
			return (string)obj;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetRegistry()
	{
		All.Clear();
	}

	private void OnEnable()
	{
		if (!All.Contains(this))
		{
			All.Add(this);
		}
	}

	private void OnDisable()
	{
		All.Remove(this);
	}

	public static RestBed Create(Transform parent, Vector3 mattressTop, Quaternion rotation, string facilityId, string place, Vector3 bedCentre = default(Vector3))
	{
		GameObject obj = new GameObject("Bed (" + (string.IsNullOrEmpty(place) ? "home" : place) + ")");
		obj.transform.SetParent(parent, worldPositionStays: false);
		obj.transform.SetPositionAndRotation(mattressTop, rotation);
		BoxCollider boxCollider = obj.AddComponent<BoxCollider>();
		boxCollider.isTrigger = true;
		boxCollider.center = new Vector3(bedCentre.x, 0.15f, bedCentre.z);
		boxCollider.size = new Vector3(1.5f, 0.6f, 2.1f);
		RestBed restBed = obj.AddComponent<RestBed>();
		restBed.facilityId = facilityId ?? "";
		restBed.place = place ?? "";
		return restBed;
	}

	public override void Interact()
	{
		if (ScreenFade.Busy || OverlayWindow.IsOpen)
		{
			return;
		}
		string denied = Denied;
		if (denied != null)
		{
			HUDAudio.Play(HUDAudio.Deny);
			HUDMessages.Show(denied, HUDTheme.Hot);
			return;
		}
		PlayerHealth hp = LocalPlayer.Health;
		if ((hp != null && !hp.IsAlive) || Downed.IsDown)
		{
			return;
		}
		ScreenFade.Run(0.7f, 1.1f, 0.9f, delegate
		{
			if (hp != null && hp.IsAlive)
			{
				hp.Heal(hp.Max);
			}
			bool num = DistrictState.Home != facilityId;
			DistrictState.SetHome(facilityId);
			bool flag = GameFlow.Save(manual: true);
			string text = (string.IsNullOrEmpty(place) ? "your apartment" : place);
			HUDMessages.Show((num ? ("Home is now " + text + ".  ") : "Rested.  ") + (flag ? "Game saved." : "Couldn't save right now."), HUDTheme.Accent);
		}, "<size=22>Z  z  z</size>");
	}
}
