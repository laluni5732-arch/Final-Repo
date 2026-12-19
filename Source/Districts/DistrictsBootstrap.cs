using Bounties;
using GameHUD;
using UnityEngine;
using Vehicles;

namespace Districts;

public static class DistrictsBootstrap
{
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Init()
	{
		PlayerHealth.DeathHandler = Downed.HandleDeath;
		PublicGarage.AccessCheck = (PublicGarage g) => (g.IsPrivate && !DistrictState.OwnsHouse(g.privateOwner)) ? "Private garage (this house isn't yours)" : null;
		BountyManager.NearestStation = delegate(Vector3 from)
		{
			Facility facility = CityFacilities.Nearest(FacilityKind.Police, from);
			return (facility == null) ? ((Vector3?)null) : new Vector3?(facility.door + facility.outward * 1.5f);
		};
		BountyManager.Paid += delegate(BountyDefinition def, long amount)
		{
			JailBlock.Book(def);
		};
		GameObject gameObject = new GameObject("Districts");
		Object.DontDestroyOnLoad(gameObject);
		gameObject.AddComponent<DistrictsRunner>();
		gameObject.AddComponent<DownedController>();
		gameObject.AddComponent<ZoneHUD>();
		gameObject.AddComponent<PedestrianSystem>();
		gameObject.AddComponent<TrafficDrivers>();
		gameObject.AddComponent<VehicleImpacts>();
		gameObject.AddComponent<PlayerRagdoll>();
		gameObject.AddComponent<SideQuestRunner>();
		gameObject.AddComponent<TaxiService>();
		gameObject.AddComponent<TaxiHUD>();
	}
}
