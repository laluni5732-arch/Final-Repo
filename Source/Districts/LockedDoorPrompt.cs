using CyberpunkCity;
using Devices;
using GameHUD;

namespace Districts;

public class LockedDoorPrompt : CityInteractable
{
	public CitySlidingDoor door;

	public string facilityId;

	private bool Allowed
	{
		get
		{
			if (!(door == null) && door.allowOpen != null)
			{
				return door.allowOpen();
			}
			return true;
		}
	}

	public override string Prompt
	{
		get
		{
			Facility facility = CityFacilities.Find(facilityId);
			if (Allowed)
			{
				if (facility == null || facility.kind != FacilityKind.Hotel)
				{
					return "Home (walk up to open)";
				}
				return "Your room (walk up to open)";
			}
			if (facility == null)
			{
				return "Locked";
			}
			if (facility.kind == FacilityKind.House)
			{
				return "Locked: " + facility.name + " (" + ((facility.price > 0) ? ("for sale, " + Bank.Format(facility.price)) : "private") + ")";
			}
			if (facility.kind == FacilityKind.Hotel)
			{
				return "Guests only (book a room at the front desk)";
			}
			return "Locked";
		}
	}

	public static LockedDoorPrompt Add(CitySlidingDoor door, string facilityId)
	{
		if (door == null)
		{
			return null;
		}
		LockedDoorPrompt lockedDoorPrompt = door.gameObject.AddComponent<LockedDoorPrompt>();
		lockedDoorPrompt.door = door;
		lockedDoorPrompt.facilityId = facilityId ?? "";
		return lockedDoorPrompt;
	}

	public override void Interact()
	{
		if (!Allowed)
		{
			HUDAudio.Play(HUDAudio.Deny);
			Facility facility = CityFacilities.Find(facilityId);
			HUDMessages.Show((facility != null && facility.kind == FacilityKind.House) ? "Locked. Buy the house at the FOR SALE sign out front." : "Locked. Book a room with the front desk clerk.", HUDTheme.Hot);
		}
	}
}
