using System.Collections.Generic;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Shop;

public static class ShopFront
{
	public enum Shelf
	{
		Weapon,
		Ammo,
		Health,
		Gear,
		Any,
		Handgun
	}

	public static GameObject Sign(Transform parent, Vector3 center, Vector3 outward, float width, ShopDirectory.Profile p)
	{
		outward.y = 0f;
		float num = 1.05f;
		GameObject gameObject = new GameObject("Shop Sign (" + p.shopName + ")", typeof(RectTransform));
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.SetPositionAndRotation(center + outward.normalized * 0.12f, Quaternion.LookRotation(-outward.normalized, Vector3.up));
		RectTransform obj = (RectTransform)gameObject.transform;
		obj.sizeDelta = new Vector2(width * 100f, num * 100f);
		obj.localScale = Vector3.one * 0.01f;
		gameObject.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
		gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
		Color color = p.accent.WithAlpha(1f);
		DeviceUI.Img(obj, new Color(0.015f, 0.02f, 0.03f, 0.96f), null, "Back").rectTransform.FillParent();
		DeviceUI.Img(obj, color, DeviceUI.Border2, "Frame").rectTransform.FillParent();
		Text text = DeviceUI.Text(obj, p.shopName, DeviceFonts.Heavy, 44, Color.Lerp(color, Color.white, 0.55f), TextAnchor.MiddleCenter, wrap: false, "Name");
		text.rectTransform.FillParent(10f, 6f, 10f, 40f);
		text.resizeTextForBestFit = true;
		text.resizeTextMinSize = 16;
		text.resizeTextMaxSize = 44;
		text.horizontalOverflow = HorizontalWrapMode.Wrap;
		DeviceUI.AddGlow(text, color);
		DeviceUI.Text(obj, DeviceUI.Track(p.sign), DeviceFonts.Display, 20, color, TextAnchor.MiddleCenter, wrap: false, "Line").rectTransform.FillParent(10f, 66f, 10f, 8f);
		Light light = new GameObject("Sign Light").AddComponent<Light>();
		light.transform.SetParent(gameObject.transform.parent, worldPositionStays: false);
		light.transform.position = center + outward.normalized * 0.9f;
		light.type = LightType.Point;
		light.color = color;
		light.intensity = 2.2f;
		light.range = 5f;
		light.shadows = LightShadows.None;
		return gameObject;
	}

	public static List<ItemDefinition> Items(ShopDirectory.Profile p, Shelf shelf)
	{
		List<ItemDefinition> list = new List<ItemDefinition>();
		foreach (ShopCatalog.Entry entry in p.catalog.entries)
		{
			if (!(entry?.item == null) && !list.Contains(entry.item))
			{
				ShopCatalog.ShopTab shopTab = ShopCatalog.Tab(entry.item);
				if (shelf switch
				{
					Shelf.Weapon => shopTab == ShopCatalog.ShopTab.Weapons && (!(entry.item is WeaponDefinition weaponDefinition) || !weaponDefinition.melee), 
					Shelf.Handgun => shopTab == ShopCatalog.ShopTab.Weapons && !(entry.item is WeaponDefinition { melee: not false }) && Extents(entry.item).z < 0.2f, 
					Shelf.Ammo => shopTab == ShopCatalog.ShopTab.Ammo, 
					Shelf.Health => shopTab == ShopCatalog.ShopTab.Health, 
					Shelf.Gear => shopTab == ShopCatalog.ShopTab.Gear, 
					_ => true, 
				})
				{
					list.Add(entry.item);
				}
			}
		}
		return list;
	}

	public static GameObject Display(Transform parent, ItemDefinition item, Vector3 center, Quaternion rotation, float scale = 1f)
	{
		if (item == null)
		{
			return null;
		}
		ItemModel itemModel = ItemModels.Get(item.iconShape);
		if (itemModel == null || itemModel.body == null)
		{
			return null;
		}
		GameObject gameObject = new GameObject("Display (" + item.DisplayName + ")");
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.SetPositionAndRotation(center, rotation);
		gameObject.transform.localScale = Vector3.one * scale;
		if (item.model != null)
		{
			ItemInstance.Create(item, gameObject.transform, (parent != null) ? parent.gameObject.layer : 0, castShadows: false, "Model").Root.localPosition = -ItemModels.BoundsOf(item).center;
			return gameObject;
		}
		Transform inner = new GameObject("Model").transform;
		inner.SetParent(gameObject.transform, worldPositionStays: false);
		inner.localPosition = -itemModel.bounds.center;
		Part(itemModel.body, itemModel.bodySlots);
		Part(itemModel.slide, itemModel.slideSlots);
		Part(itemModel.mag, itemModel.magSlots);
		if (itemModel.hasIrons)
		{
			Part(itemModel.irons, itemModel.ironSlots);
		}
		return gameObject;
		void Part(Mesh mesh, int[] slots)
		{
			if (!(mesh == null) && slots != null)
			{
				GameObject gameObject2 = new GameObject(mesh.name);
				gameObject2.transform.SetParent(inner, worldPositionStays: false);
				gameObject2.AddComponent<MeshFilter>().sharedMesh = mesh;
				MeshRenderer meshRenderer = gameObject2.AddComponent<MeshRenderer>();
				meshRenderer.sharedMaterials = ItemModels.Materials(item, slots);
				meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
			}
		}
	}

	public static Vector3 Extents(ItemDefinition item)
	{
		if (!(item != null))
		{
			return new Vector3(0.05f, 0.05f, 0.05f);
		}
		return ItemModels.BoundsOf(item).extents;
	}
}
