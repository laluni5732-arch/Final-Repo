using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;

namespace Vehicles;

public class GarageTerminal : CityInteractable
{
	public PublicGarage Garage;

	public override string Prompt => "Use parking terminal";

	public override void Interact()
	{
		if (!(Garage == null) && !OverlayWindow.IsOpen && !DeviceScreen.IsOpen && Time.frameCount - OverlayWindow.LastClosedFrame > 1)
		{
			string text = ((Garage.IsPrivate && PublicGarage.AccessCheck != null) ? PublicGarage.AccessCheck(Garage) : null);
			if (text != null)
			{
				HUDAudio.Play(HUDAudio.Deny);
				HUDMessages.Show(text, HUDTheme.Hot);
			}
			else
			{
				GarageWindow.Open(Garage);
			}
		}
	}
}
