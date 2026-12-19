using System.Collections.Generic;
using CyberpunkCity;
using Districts;
using GameHUD;
using Shop;
using UnityEngine;
using Voices;

namespace Vehicles;

public class MechanicShop : MonoBehaviour
{
	public static readonly List<MechanicShop> All = new List<MechanicShop>();

	public const float WorkRadius = 35f;

	private static readonly (string name, string tagline, string mechanic, bool female, Color accent)[] Profiles = new(string, string, string, bool, Color)[4]
	{
		("Torque & Chrome", "Custom work. Fast turnaround.", "Dex Moreno", false, new Color(1f, 0.55f, 0.2f)),
		("Ghost Lane Kustoms", "We make cars disappear. Into the night.", "Juno Park", true, new Color(0.65f, 0.4f, 1f)),
		("Ironsong Garage", "Built loud. Built proud.", "Abe Kessler", false, new Color(1f, 0.3f, 0.25f)),
		("Pit Lane Neon", "Paint, glow, go.", "Marisol Vega", true, new Color(0.3f, 1f, 0.75f))
	};

	public int index;

	public string DisplayName { get; private set; }

	public string Tagline { get; private set; }

	public string MechanicName { get; private set; }

	public Color Accent { get; private set; }

	public Vector3 Door { get; private set; }

	public Vector3 BayCenter { get; private set; }

	public Quaternion BayRotation { get; private set; }

	public Mechanic Mechanic { get; private set; }

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		All.Clear();
	}

	public static MechanicShop Create(Transform parent, int index, int seed, Vector3 keeperFloor, Vector3 keeperFacing, Vector3 door, Vector3 outward, float signWidth, Vector3 bayCenter, Quaternion bayRotation)
	{
		(string, string, string, bool, Color) tuple = Profiles[(index + seed) % Profiles.Length];
		GameObject gameObject = new GameObject("Mechanic Shop (" + tuple.Item1 + ")");
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.position = door;
		MechanicShop mechanicShop = gameObject.AddComponent<MechanicShop>();
		mechanicShop.index = index;
		mechanicShop.DisplayName = tuple.Item1;
		mechanicShop.Tagline = tuple.Item2;
		mechanicShop.MechanicName = tuple.Item3;
		mechanicShop.Accent = tuple.Item5;
		mechanicShop.Door = door;
		mechanicShop.BayCenter = bayCenter;
		mechanicShop.BayRotation = bayRotation;
		VehicleSigns.Sign(gameObject.transform, door + Vector3.up * 4.35f, outward, signWidth, tuple.Item1, "MECHANIC  //  CUSTOM SHOP", tuple.Item5);
		int num = 7300 + (index + seed) * 23;
		for (int i = 0; i < 16; i++)
		{
			if (HumanFactory.Staff(Outfit.Worker, num).build == HumanBuild.Female == tuple.Item4)
			{
				break;
			}
			num += 101;
		}
		Mechanic mechanic = StaffNpc.Spawn<Mechanic>(gameObject.transform, keeperFloor, keeperFacing, Outfit.Worker, num, "Mechanic", tuple.Item1, tuple.Item5, "");
		mechanic.personName = tuple.Item3;
		mechanic.Shop = mechanicShop;
		mechanic.name = "Mechanic (" + tuple.Item3 + ")";
		mechanicShop.Mechanic = mechanic;
		MinimapMarker.Add(gameObject, MinimapIcon.Square, new Color(1f, 0.55f, 0.2f), "M", tuple.Item1, clampToEdge: false, 20f, 10).category = MapCategory.Mechanic;
		return mechanicShop;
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

	internal static IEnumerable<VoiceProfile> MechanicVoices()
	{
		(string name, string tagline, string mechanic, bool female, Color accent)[] profiles = Profiles;
		for (int i = 0; i < profiles.Length; i++)
		{
			(string, string, string, bool, Color) tuple = profiles[i];
			yield return VoiceCast.Staff(tuple.Item3, tuple.Item4, StaffRole.Mechanic);
		}
	}

	public bool CanWorkOn(OwnedCarData c, out string why)
	{
		why = null;
		if (c == null)
		{
			why = "Pick a car.";
			return false;
		}
		if (c.stored)
		{
			return true;
		}
		CityVehicle cityVehicle = OwnedCars.VehicleOf(c);
		if (cityVehicle == null)
		{
			return true;
		}
		if ((cityVehicle.transform.position - BayCenter).sqrMagnitude > 1225f)
		{
			why = "It's parked across town. Drive it here, or put it in a garage and we'll tow it over.";
			return false;
		}
		if (cityVehicle.Driven && CityPlayerDriver.Local != null && CityPlayerDriver.Local.Vehicle == cityVehicle && cityVehicle.Physics != null && Mathf.Abs(cityVehicle.Physics.ForwardSpeed) > 1f)
		{
			why = "Bring it to a stop first.";
			return false;
		}
		return true;
	}

	public CityVehicle DamagedStrangerInBay()
	{
		CityVehicle result = null;
		float num = 1225f;
		foreach (CityVehicle item in CityVehicle.All)
		{
			if (item == null || item.State != CityVehicle.Mode.Local || item.scriptedPose || OwnedCars.DataOf(item) != null)
			{
				continue;
			}
			OwnedVehicle component = item.GetComponent<OwnedVehicle>();
			if ((!(component != null) || !component.mirror) && !(CarDamage.HealthOf(item) > 99.5f))
			{
				float sqrMagnitude = (item.transform.position - BayCenter).sqrMagnitude;
				if (sqrMagnitude < num)
				{
					num = sqrMagnitude;
					result = item;
				}
			}
		}
		return result;
	}

	public static long StrangerRepairPrice(CityVehicle v)
	{
		return ShopService.Discounted(CarDamage.RepairCost(CarDamage.HealthOf(v), 30000L));
	}

	public OwnedCarData CarInBay()
	{
		OwnedCarData result = null;
		float num = 1225f;
		foreach (var item2 in OwnedCars.OutInWorld())
		{
			OwnedCarData item = item2.data;
			float sqrMagnitude = (item2.vehicle.transform.position - BayCenter).sqrMagnitude;
			if (sqrMagnitude < num)
			{
				num = sqrMagnitude;
				result = item;
			}
		}
		return result;
	}
}
