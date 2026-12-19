using System.Collections.Generic;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Districts;

public class StorageBox : CityInteractable
{
	public string storageId;

	public string displayName = "Storage";

	public string subtitle = "";

	public int size = 40;

	public Color accent = new Color(0.35f, 0.85f, 1f);

	public string facility = "";

	public static readonly List<StorageBox> All = new List<StorageBox>();

	private string Denied
	{
		get
		{
			if (string.IsNullOrEmpty(this.facility))
			{
				return null;
			}
			Facility facility = CityFacilities.Find(this.facility);
			if (facility == null)
			{
				return null;
			}
			if (facility.kind == FacilityKind.House)
			{
				if (!DistrictState.OwnsHouse(this.facility))
				{
					return "Locked (not your house)";
				}
				return null;
			}
			if (facility.kind == FacilityKind.Hotel)
			{
				if (!DistrictState.HasHotelRoom(this.facility))
				{
					return "Locked (book a room at the desk)";
				}
				return null;
			}
			return null;
		}
	}

	public override string Prompt => Denied ?? ("Open " + displayName);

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

	public static StorageBox Find(string id)
	{
		foreach (StorageBox item in All)
		{
			if (item != null && item.storageId == id)
			{
				return item;
			}
		}
		return null;
	}

	public static StorageBox Create(Transform parent, Vector3 center, Vector3 size, Quaternion rotation, string id, string name, string subtitle, int slots, Color accent, string facility = "")
	{
		GameObject obj = new GameObject(name);
		obj.transform.SetParent(parent, worldPositionStays: false);
		obj.transform.SetPositionAndRotation(center, rotation);
		BoxCollider boxCollider = obj.AddComponent<BoxCollider>();
		boxCollider.isTrigger = true;
		boxCollider.size = size + Vector3.one * 0.08f;
		StorageBox storageBox = obj.AddComponent<StorageBox>();
		storageBox.storageId = id;
		storageBox.displayName = name;
		storageBox.subtitle = subtitle;
		storageBox.size = slots;
		storageBox.accent = accent;
		storageBox.facility = facility ?? "";
		return storageBox;
	}

	public override void Interact()
	{
		if (!OverlayWindow.IsOpen && Time.frameCount - OverlayWindow.LastClosedFrame > 1)
		{
			string denied = Denied;
			if (denied != null)
			{
				HUDAudio.Play(HUDAudio.Deny);
				HUDMessages.Show(denied, HUDTheme.Hot);
			}
			else
			{
				StorageWindow.Show(DistrictState.Storage(storageId, displayName, size), displayName, subtitle, accent);
			}
		}
	}
}
