using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Districts;

public class SideQuestRunner : MonoBehaviour
{
	private float _next;

	private bool _hadBeer;

	private bool _known;

	private void Update()
	{
		if (Time.unscaledTime >= _next)
		{
			_next = Time.unscaledTime + 1f;
			EnsureDrunk();
		}
		DrunkBeerQuest instance = DrunkBeerQuest.Instance;
		if (!instance.Active || PlayerInventory.Local == null)
		{
			_known = false;
			return;
		}
		bool hasBeer = DrunkBeerQuest.HasBeer;
		if (!_known)
		{
			_known = true;
			_hadBeer = hasBeer;
		}
		else if (hasBeer != _hadBeer)
		{
			_hadBeer = hasBeer;
			SideQuests.Notify(instance, "step");
			if (hasBeer)
			{
				HUDMessages.Show("Got the beer. Take it to " + DrunkBeerQuest.NpcFirstName + ".", instance.Accent);
				DrunkBeerQuest.PointToNextStep();
			}
		}
	}

	private static void EnsureDrunk()
	{
		if (!(DrunkBeerQuest.Npc != null) && !(CityPlayerSpawner.Player == null) && CityZones.HasLayout)
		{
			CyberpunkCityGenerator cyberpunkCityGenerator = Object.FindAnyObjectByType<CyberpunkCityGenerator>();
			if (!(cyberpunkCityGenerator == null) && !(cyberpunkCityGenerator.GeneratedRoot == null) && DrunkBeerQuest.FindSpot(cyberpunkCityGenerator, out var floor, out var facing))
			{
				DrunkBeerQuest.Npc = StaffNpc.Spawn<DrunkNpc>(cyberpunkCityGenerator.GeneratedRoot, floor, facing, Outfit.Coat, 4207, "Thirsty Local", "Downtown", new Color(1f, 0.78f, 0.25f), "");
			}
		}
	}
}
