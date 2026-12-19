using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using Districts;
using GameHUD;
using Voices;

namespace Vehicles;

public class Mechanic : StaffNpc
{
	public MechanicShop Shop;

	private static readonly string[] NoCarGreetings = new string[2] { "No car? Then I've got nothing to fix. Go see a dealer, then come back and we'll make it yours.", "You walked here? Get yourself some wheels first. Then we talk paint." };

	private static readonly string[] CarHereSpoken = new string[2] { "That your car out front? Nice. Let's make it nicer.", "Pull it into the bay. Paint, rims, glow, more go. What'll it be?" };

	private static readonly string[] Greetings = new string[3] { "Welcome in. Paint, rims, tint, underglow, engine work. If it's yours, I can make it better.", "Bring your ride in, or tell me which garage it's sitting in. I'll have it towed.", "Custom work, fast turnaround. What are we building today?" };

	private const string NoCarLine = "You don't own a car yet. Buy one at a dealership; they're on your map.";

	private const string ServicesLine = "Paint jobs, rims, window tint, underglow. And under the hood: engine, turbo, tyres, brakes, three stages each. Faster off the line, faster flat out, more grip, shorter stops.";

	private static readonly string[] Tips = new string[3] { "Tyres first. Power's no good if you can't put it down.", "Brakes are the cheapest way to go faster. Brake later, brake harder.", "Turbo's for the long boulevards downtown. In the Slums you want grip." };

	private static readonly string[] Farewells = new string[3] { "Drive safe. Or don't. Just don't scratch my paint.", "Come back when it's dented.", "Keep it shiny." };

	private const string FixedLine = "All fixed. Runs like new. Try to keep it off the lamp posts.";

	private const string CantAffordLine = "Parts and labour aren't free. Come back when you've got the money.";

	private const string RepairServiceLine = "Dents, smoke, a dead engine: I fix it all. Your own cars are in the shop window. Anything else you drive in, I'll fix on the spot.";

	protected override StaffRole VoiceRole => StaffRole.Mechanic;

	public override string Greeting()
	{
		return GreetingLine().text;
	}

	public override (string text, string spoken) GreetingLine()
	{
		if (OwnedCars.Count == 0)
		{
			return (text: StaffNpc.Pick(NoCarGreetings), spoken: null);
		}
		OwnedCarData ownedCarData = ((Shop != null) ? Shop.CarInBay() : null);
		if (ownedCarData != null)
		{
			if (StaffNpc.PickIndex(2) != 0)
			{
				return (text: "Pull the " + ownedCarData.DisplayName + " into the bay. Paint, rims, glow, more go. What'll it be?", spoken: CarHereSpoken[1]);
			}
			return (text: "That your " + ownedCarData.DisplayName + " out front? Nice. Let's make it nicer.", spoken: CarHereSpoken[0]);
		}
		return (text: StaffNpc.Pick(Greetings), spoken: null);
	}

	public override List<DialogOption> Options(NpcDialog d)
	{
		List<DialogOption> list = new List<DialogOption>
		{
			new DialogOption("Let's work on my car", delegate
			{
				if (OwnedCars.Count == 0)
				{
					d.Say("You don't own a car yet. Buy one at a dealership; they're on your map.");
				}
				else
				{
					d.Close();
					MechanicWindow.Open(Shop);
				}
			}),
			new DialogOption("What can you do?", delegate
			{
				d.Say("Paint jobs, rims, window tint, underglow. And under the hood: engine, turbo, tyres, brakes, three stages each. Faster off the line, faster flat out, more grip, shorter stops.");
			}),
			new DialogOption("Any driving tips?", delegate
			{
				d.Say(StaffNpc.Pick(Tips));
			}),
			Leave(d, Farewells)
		};
		CityVehicle wreck = ((Shop != null) ? Shop.DamagedStrangerInBay() : null);
		if (wreck != null)
		{
			long price = MechanicShop.StrangerRepairPrice(wreck);
			NetAccount current = NetAccounts.Current;
			list.Insert(1, new DialogOption("Fix the car out front (" + Bank.Format(price) + ")", delegate
			{
				RepairStranger(d, wreck, price);
			}, (current != null && current.balance < price) ? "Not enough money" : null));
		}
		else
		{
			list.Insert(2, new DialogOption("Do you do repairs?", delegate
			{
				d.Say("Dents, smoke, a dead engine: I fix it all. Your own cars are in the shop window. Anything else you drive in, I'll fix on the spot.");
			}));
		}
		return list;
	}

	private void RepairStranger(NpcDialog d, CityVehicle v, long price)
	{
		if (!(v == null))
		{
			NetAccount netAccount = NetAccounts.EnsureSignedIn();
			if (netAccount == null || netAccount.balance < price || !Bank.TryWithdraw(netAccount, price, ((Shop != null) ? Shop.DisplayName : "Mechanic") + ": repair", out var _))
			{
				DeviceSounds.Deny();
				d.Say("Parts and labour aren't free. Come back when you've got the money.");
				return;
			}
			NetAccounts.MarkChanged();
			DeviceSounds.Cash();
			CarDamage.Of(v).Repair();
			HUDMessages.Show("CAR REPAIRED", HUDTheme.Heal);
			d.Say("All fixed. Runs like new. Try to keep it off the lamp posts.");
		}
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> VoiceLines()
	{
		List<string> list = new List<string>(NoCarGreetings);
		list.AddRange(CarHereSpoken);
		list.AddRange(Greetings);
		list.Add("You don't own a car yet. Buy one at a dealership; they're on your map.");
		list.Add("Paint jobs, rims, window tint, underglow. And under the hood: engine, turbo, tyres, brakes, three stages each. Faster off the line, faster flat out, more grip, shorter stops.");
		list.AddRange(Tips);
		list.AddRange(Farewells);
		list.Add("All fixed. Runs like new. Try to keep it off the lamp posts.");
		list.Add("Parts and labour aren't free. Come back when you've got the money.");
		list.Add("Dents, smoke, a dead engine: I fix it all. Your own cars are in the shop window. Anything else you drive in, I'll fix on the spot.");
		return StaffNpc.BakeLines(MechanicShop.MechanicVoices(), "City: mechanic", list);
	}
}
