using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using Shop;
using UnityEngine;
using Voices;

namespace Vehicles;

public class CarDealership : MonoBehaviour
{
	public static readonly List<CarDealership> All = new List<CarDealership>();

	private static readonly (string name, string tagline, string dealer, bool female, Color accent)[] Profiles = new(string, string, string, bool, Color)[4]
	{
		("Neon Mile Motors", "New wheels. No questions.", "Rico Vance", false, new Color(1f, 0.78f, 0.2f)),
		("Kestrel Auto Exchange", "Drive away tonight.", "Nadia Okafor", true, new Color(0.3f, 0.85f, 1f)),
		("Chrome Coast Cars", "Every ride, street legal. Mostly.", "Tobias Lund", false, new Color(1f, 0.35f, 0.6f)),
		("Midnight Motor Co.", "Built for the night shift.", "Sana Ibarra", true, new Color(0.55f, 1f, 0.5f))
	};

	public int index;

	public string DealerName { get; private set; }

	public bool DealerFemale { get; private set; }

	public string DisplayName { get; private set; }

	public string Tagline { get; private set; }

	public Color Accent { get; private set; }

	public Vector3 DeliveryPosition { get; private set; }

	public Quaternion DeliveryRotation { get; private set; }

	public CarDealer Dealer { get; private set; }

	public static event Action<OwnedCarData, long> Sold;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		All.Clear();
		CarDealership.Sold = null;
	}

	public static CarDealership Create(Transform parent, int index, int seed, Vector3 keeperFloor, Vector3 keeperFacing, Vector3 door, Vector3 outward, float signWidth, Vector3 deliveryPos, Quaternion deliveryRot, List<Vector3> displaySpots, float displayYaw)
	{
		(string, string, string, bool, Color) tuple = Profiles[(index + seed) % Profiles.Length];
		GameObject gameObject = new GameObject("Car Dealership (" + tuple.Item1 + ")");
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.position = door;
		CarDealership carDealership = gameObject.AddComponent<CarDealership>();
		carDealership.index = index;
		carDealership.DisplayName = tuple.Item1;
		carDealership.Tagline = tuple.Item2;
		carDealership.DealerName = tuple.Item3;
		carDealership.DealerFemale = tuple.Item4;
		carDealership.Accent = tuple.Item5;
		carDealership.DeliveryPosition = deliveryPos;
		carDealership.DeliveryRotation = deliveryRot;
		VehicleSigns.Sign(gameObject.transform, door + Vector3.up * 4.35f, outward, signWidth, tuple.Item1, "CAR DEALERSHIP", tuple.Item5);
		carDealership.Dealer = CarDealer.Create(gameObject.transform, keeperFloor, keeperFacing, carDealership, index + seed);
		for (int i = 0; i < displaySpots.Count; i++)
		{
			CarModelInfo[] models = CarCatalog.Models;
			int num = ((models.Length - 1 - (i * 2 + index * 3)) % models.Length + models.Length) % models.Length;
			CarModelInfo carModelInfo = models[num];
			CarPaint carPaint = CarCatalog.Paints[(4 + i * 5 + index * 3) % CarCatalog.Paints.Length];
			GameObject gameObject2 = new GameObject("Turntable " + i);
			gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
			gameObject2.transform.SetPositionAndRotation(displaySpots[i], Quaternion.Euler(0f, displayYaw + 35f + (float)i * 50f, 0f));
			GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
			obj.name = "Disc";
			UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
			obj.transform.SetParent(gameObject2.transform, worldPositionStays: false);
			obj.transform.localPosition = new Vector3(0f, -0.012f, 0f);
			obj.transform.localScale = new Vector3(5.5f, 0.012f, 5.5f);
			CityRuntimeMaterials.Ensure();
			obj.GetComponent<Renderer>().sharedMaterial = CityRuntimeMaterials.TrimBlack;
			CarDisplay.Build(gameObject2.transform, carModelInfo.kind, carPaint.Material, collider: true, "Display " + carModelInfo.name).transform.localPosition = Vector3.zero;
			gameObject2.AddComponent<CitySpinner>().spinSpeed = ((i % 2 == 0) ? 7f : (-6f));
			GameObject obj2 = new GameObject("Price Tag");
			obj2.transform.SetParent(gameObject.transform, worldPositionStays: false);
			Vector3 normalized = new Vector3(outward.x, 0f, outward.z).normalized;
			Vector3 vector = Vector3.Cross(Vector3.up, normalized);
			float num2 = Mathf.Sign(Vector3.Dot(door - displaySpots[i], vector));
			Vector3 pos = displaySpots[i] + normalized * 3.2f + vector * (num2 * 1.4f);
			pos.y = displaySpots[i].y - 0.12f;
			VehicleSigns.PriceTag(obj2.transform, pos, Quaternion.LookRotation(normalized, Vector3.up), carModelInfo, tuple.Item5);
		}
		MinimapMarker.Add(gameObject, MinimapIcon.Car, tuple.Item5, "", tuple.Item1, clampToEdge: false, 22f, 12).category = MapCategory.Dealership;
		return carDealership;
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

	internal static IEnumerable<VoiceProfile> DealerVoices()
	{
		(string name, string tagline, string dealer, bool female, Color accent)[] profiles = Profiles;
		for (int i = 0; i < profiles.Length; i++)
		{
			(string, string, string, bool, Color) tuple = profiles[i];
			yield return VoiceCast.Staff(tuple.Item3, tuple.Item4, StaffRole.Sales);
		}
	}

	public bool FindDeliverySpot(CarModelInfo model, out Vector3 position, out Quaternion rotation)
	{
		position = DeliveryPosition;
		rotation = DeliveryRotation;
		return OwnedCars.FindClearSpot(model, ref position, rotation, 6.8f);
	}

	public OwnedCarData Buy(CarModelInfo model, CarPaint paint, bool toGarage, out string message)
	{
		NetAccount current = NetAccounts.Current;
		long num = ShopService.Discounted(model.price);
		if (current == null)
		{
			message = "Sign in to VaultLine on your armband or laptop to pay.";
			return null;
		}
		if (current.balance < num)
		{
			message = "Insufficient funds: you need " + Bank.Format(num - current.balance) + " more.";
			return null;
		}
		Vector3 position = default(Vector3);
		Quaternion rotation = default(Quaternion);
		if (!toGarage && !FindDeliverySpot(model, out position, out rotation))
		{
			message = "The loading zone outside is blocked. Clear it, or send the car to a garage.";
			return null;
		}
		if (!Bank.TryWithdraw(current, num, DisplayName + ": " + model.name + " (" + paint.name + ")", out message))
		{
			return null;
		}
		OwnedCarData ownedCarData = OwnedCars.Add(model, paint);
		if (toGarage)
		{
			ownedCarData.garage = "Any public garage";
			message = model.name + " bought for " + Bank.Format(num) + ". It's waiting at every public garage: pick it up at any terminal.";
		}
		else
		{
			OwnedCars.Spawn(ownedCarData, position, rotation);
			message = model.name + " bought for " + Bank.Format(num) + ". It's parked in the loading zone outside.";
		}
		try
		{
			CarDealership.Sold?.Invoke(ownedCarData, num);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		DeviceSounds.Cash();
		HUDMessages.Show("NEW CAR  " + model.name.ToUpperInvariant() + "  [" + ownedCarData.plate + "]", HUDTheme.Heal);
		return ownedCarData;
	}
}
