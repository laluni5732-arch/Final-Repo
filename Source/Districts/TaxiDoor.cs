using CyberpunkCity;

namespace Districts;

public class TaxiDoor : CityInteractable
{
	public override string Prompt => TaxiService.Phase switch
	{
		TaxiPhase.Waiting => "Get in the taxi" + (TaxiService.FreeRide ? " (free ride to the Central Taxi Stand)" : (" to " + TaxiService.DestinationName)), 
		TaxiPhase.EnRoute => "Your taxi is pulling up...", 
		_ => "AUTOCAB", 
	};

	public override void Interact()
	{
		if (TaxiService.Instance != null)
		{
			TaxiService.Instance.Board();
		}
	}
}
