using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Districts;

public class HouseForSale : CityInteractable
{
	public string facilityId;

	private Text _title;

	private Text _price;

	private Text _line;

	private bool _shownOwned;

	private bool _first = true;

	private Text _backTitle;

	private Text _backPrice;

	private Text _backLine;

	public Facility House => CityFacilities.Find(facilityId);

	public override string Prompt
	{
		get
		{
			Facility house = House;
			if (house == null)
			{
				return "House listing";
			}
			if (!DistrictState.OwnsHouse(facilityId))
			{
				return "View listing: " + house.name + " (" + Bank.Format(house.price) + ")";
			}
			return "Your house: " + house.name;
		}
	}

	public static HouseForSale Create(Transform parent, Vector3 ground, Vector3 outward, Facility f)
	{
		outward.y = 0f;
		if (outward.sqrMagnitude < 0.0001f)
		{
			outward = Vector3.forward;
		}
		GameObject gameObject = new GameObject("For Sale Sign - " + f.name);
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.SetPositionAndRotation(ground, Quaternion.LookRotation(outward.normalized, Vector3.up));
		HouseForSale houseForSale = gameObject.AddComponent<HouseForSale>();
		houseForSale.facilityId = f.id;
		Material mat = DistrictMaterials.Lit(new Color(0.85f, 0.85f, 0.82f), 0f, 0.3f);
		Color color = CityZones.Get(f.zone).color;
		Part(gameObject.transform, "Post", new Vector3(-0.75f, 0.9f, 0f), new Vector3(0.09f, 1.8f, 0.09f), mat);
		Part(gameObject.transform, "Post", new Vector3(0.75f, 0.9f, 0f), new Vector3(0.09f, 1.8f, 0.09f), mat);
		Part(gameObject.transform, "Board", new Vector3(0f, 1.35f, 0f), new Vector3(1.7f, 0.95f, 0.06f), DistrictMaterials.Lit(new Color(0.06f, 0.07f, 0.1f), 0.2f, 0.6f));
		Part(gameObject.transform, "Trim", new Vector3(0f, 1.85f, 0f), new Vector3(1.75f, 0.06f, 0.08f), DistrictMaterials.Glow(color, 3f));
		BoxCollider boxCollider = gameObject.AddComponent<BoxCollider>();
		boxCollider.isTrigger = true;
		boxCollider.center = new Vector3(0f, 1.2f, 0f);
		boxCollider.size = new Vector3(1.9f, 1.4f, 0.5f);
		for (int i = 0; i < 2; i++)
		{
			GameObject obj = new GameObject((i == 0) ? "Front" : "Back", typeof(RectTransform));
			obj.transform.SetParent(gameObject.transform, worldPositionStays: false);
			obj.transform.localPosition = new Vector3(0f, 1.35f, (i == 0) ? 0.035f : (-0.035f));
			obj.transform.localRotation = ((i == 0) ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity);
			RectTransform rectTransform = (RectTransform)obj.transform;
			rectTransform.sizeDelta = new Vector2(820f, 460f);
			rectTransform.localScale = Vector3.one * 0.002f;
			obj.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
			obj.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
			DeviceUI.Img(rectTransform, color.Alpha(0.16f), null, "Tint").rectTransform.FillParent(10f, 10f, 10f, 10f);
			Text text = DeviceUI.Text(rectTransform, "FOR SALE", DeviceFonts.Heavy, 120, Color.white, TextAnchor.UpperCenter, wrap: false, "Title");
			text.rectTransform.FillParent(10f, 24f, 10f);
			Text text2 = DeviceUI.Text(rectTransform, "", DeviceFonts.Heavy, 84, color, TextAnchor.MiddleCenter, wrap: false, "Price");
			text2.rectTransform.FillParent(10f, 150f, 10f, 140f);
			Text text3 = DeviceUI.Text(rectTransform, "", DeviceFonts.BodyBold, 40, HUDTheme.TextMain, TextAnchor.LowerCenter, wrap: true, "Line");
			text3.rectTransform.FillParent(30f, 0f, 30f, 36f);
			if (i == 0)
			{
				houseForSale._title = text;
				houseForSale._price = text2;
				houseForSale._line = text3;
			}
			else
			{
				houseForSale._backTitle = text;
				houseForSale._backPrice = text2;
				houseForSale._backLine = text3;
			}
		}
		return houseForSale;
	}

	private static void Part(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
	{
		GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
		obj.name = name;
		Object.DestroyImmediate(obj.GetComponent<Collider>());
		obj.transform.SetParent(parent, worldPositionStays: false);
		obj.transform.localPosition = pos;
		obj.transform.localScale = size;
		MeshRenderer component = obj.GetComponent<MeshRenderer>();
		component.sharedMaterial = mat;
		component.shadowCastingMode = ShadowCastingMode.Off;
	}

	private void Update()
	{
		bool flag = DistrictState.OwnsHouse(facilityId);
		if (!_first && flag == _shownOwned)
		{
			return;
		}
		Facility house = House;
		if (house == null)
		{
			return;
		}
		_first = false;
		_shownOwned = flag;
		ZoneDefinition zoneDefinition = CityZones.Get(house.zone);
		string text = (flag ? "SOLD" : "FOR SALE");
		string text2 = (flag ? "HOME" : Bank.Format(house.price));
		string text3 = (flag ? (house.name + "  ·  yours") : (house.name + "  ·  " + zoneDefinition.displayName + "  ·  garage included"));
		Text[] array = new Text[2] { _title, _backTitle };
		foreach (Text text4 in array)
		{
			if (text4 != null)
			{
				text4.text = text;
				text4.color = (flag ? HUDTheme.Heal : Color.white);
			}
		}
		array = new Text[2] { _price, _backPrice };
		foreach (Text text5 in array)
		{
			if (text5 != null)
			{
				text5.text = text2;
			}
		}
		array = new Text[2] { _line, _backLine };
		foreach (Text text6 in array)
		{
			if (text6 != null)
			{
				text6.text = text3;
			}
		}
		if (!(house.root != null))
		{
			return;
		}
		MinimapMarker[] componentsInChildren = house.root.GetComponentsInChildren<MinimapMarker>(includeInactive: true);
		foreach (MinimapMarker minimapMarker in componentsInChildren)
		{
			if (minimapMarker.category == MapCategory.Property || minimapMarker.category == MapCategory.Home)
			{
				minimapMarker.category = (flag ? MapCategory.Home : MapCategory.Property);
				minimapMarker.label = (flag ? ("Your house: " + house.name) : (house.name + " (for sale, " + Bank.Format(house.price) + ")"));
				minimapMarker.color = (flag ? new Color(0.37f, 0.83f, 1f) : new Color(0.6f, 1f, 0.6f));
			}
		}
	}

	public override void Interact()
	{
		if (!OverlayWindow.IsOpen && Time.frameCount - OverlayWindow.LastClosedFrame > 1)
		{
			Facility house = House;
			if (house != null)
			{
				PropertyWindow.Show(house);
			}
		}
	}
}
