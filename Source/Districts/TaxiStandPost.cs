using CyberpunkCity;
using Devices;

namespace Districts;

public class TaxiStandPost : CityInteractable
{
	public override string Prompt
	{
		get
		{
			if (!TaxiService.Busy)
			{
				return "Call a taxi";
			}
			return "Taxi stand (your cab is on its way)";
		}
	}

	public override void Interact()
	{
		if (!TaxiService.Busy)
		{
			Armband.Open("Taxi");
		}
	}
}
