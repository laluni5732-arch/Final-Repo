using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Shop;

public class ShopTerminal : CityInteractable
{
	[Tooltip("What this kiosk sells. Empty = the default catalog (Resources/Shop/DefaultCatalog).")]
	public ShopCatalog catalog;

	[Tooltip("Text after [E]. Empty = \"Shop: <shop name>\".")]
	public string prompt = "";

	private static Material _body;

	private static Material _trim;

	private static Material _screen;

	private static Material _slot;

	private static readonly Dictionary<Color, Material> Glow = new Dictionary<Color, Material>();

	public ShopCatalog Catalog
	{
		get
		{
			if (!(catalog != null))
			{
				return ShopCatalog.Default;
			}
			return catalog;
		}
	}

	public override string Prompt
	{
		get
		{
			if (string.IsNullOrEmpty(prompt))
			{
				return "Shop: " + ((Catalog != null) ? Catalog.shopName : "Kiosk");
			}
			return prompt;
		}
	}

	public override void Interact()
	{
		if (ShopWindow.LastClosedFrame != Time.frameCount && !DeviceScreen.IsOpen)
		{
			ShopWindow.Open(Catalog, PlayerInventory.Local);
		}
	}

	public static ShopTerminal Create(Transform parent, Vector3 floorPosition, Vector3 facing, ShopCatalog catalog = null)
	{
		facing.y = 0f;
		if (facing.sqrMagnitude < 0.0001f)
		{
			facing = Vector3.forward;
		}
		GameObject gameObject = new GameObject("Shop Kiosk");
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.SetPositionAndRotation(floorPosition, Quaternion.LookRotation(facing.normalized, Vector3.up));
		ShopTerminal shopTerminal = gameObject.AddComponent<ShopTerminal>();
		shopTerminal.catalog = catalog;
		ShopCatalog shopCatalog = shopTerminal.Catalog;
		Color color = ((shopCatalog != null) ? shopCatalog.accent.WithAlpha(1f) : new Color(1f, 0.71f, 0.28f));
		shopTerminal.BuildVisual(color, (shopCatalog != null) ? shopCatalog.shopName : "SHOP");
		MinimapMarker.Add(gameObject, MinimapIcon.Dot, color, "$", (shopCatalog != null) ? shopCatalog.shopName : "Shop", clampToEdge: false, 20f, 10).category = MapCategory.Shop;
		return shopTerminal;
	}

	private static void EnsureMaterials()
	{
		if (!(_body != null))
		{
			_body = ItemPickup.MakeMat(new Color(0.07f, 0.08f, 0.095f), Color.black, 0.32f, 0.2f);
			_trim = ItemPickup.MakeMat(new Color(0.16f, 0.17f, 0.19f), Color.black, 0.42f, 0.45f);
			_screen = ItemPickup.MakeMat(new Color(0.01f, 0.015f, 0.02f), new Color(0.03f, 0.03f, 0.02f), 0.92f, 0f);
			_slot = ItemPickup.MakeMat(new Color(0.01f, 0.01f, 0.012f), Color.black, 0.3f, 0.2f);
		}
	}

	private static Material GlowMat(Color c)
	{
		if (!Glow.TryGetValue(c, out var value) || value == null)
		{
			value = (Glow[c] = ItemPickup.MakeMat(c * 0.3f, c * 1.15f, 0.5f, 0f));
		}
		return value;
	}

	private void BuildVisual(Color accent, string shopName)
	{
		EnsureMaterials();
		Mesh builtinResource = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
		Mesh builtinResource2 = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
		Material mat = GlowMat(accent);
		Quaternion quaternion = Quaternion.Euler(0f, 180f, 0f);
		Part(builtinResource, _trim, new Vector3(0f, 0.04f, 0f), new Vector3(0.94f, 0.08f, 0.74f));
		Part(builtinResource, _body, new Vector3(0f, 1.03f, 0f), new Vector3(0.9f, 1.9f, 0.7f));
		Part(builtinResource, _trim, new Vector3(0f, 2.12f, 0f), new Vector3(0.96f, 0.26f, 0.76f));
		Part(builtinResource, mat, new Vector3(0f, 2.12f, 0.382f), new Vector3(0.9f, 0.2f, 0.01f));
		for (int i = -1; i <= 1; i += 2)
		{
			Part(builtinResource, mat, new Vector3((float)i * 0.452f, 1.03f, 0.352f), new Vector3(0.022f, 1.86f, 0.022f));
		}
		Part(builtinResource, _trim, new Vector3(0f, 1.36f, 0.355f), new Vector3(0.7f, 0.86f, 0.02f));
		Part(builtinResource2, _screen, new Vector3(0f, 1.36f, 0.367f), new Vector3(0.62f, 0.78f, 1f), quaternion);
		Part(builtinResource, _slot, new Vector3(0f, 0.5f, 0.355f), new Vector3(0.56f, 0.18f, 0.03f));
		Part(builtinResource, mat, new Vector3(0f, 0.62f, 0.366f), new Vector3(0.5f, 0.012f, 0.01f));
		Part(builtinResource, _trim, new Vector3(0.27f, 0.86f, 0.372f), new Vector3(0.12f, 0.15f, 0.04f));
		Part(builtinResource, mat, new Vector3(0.27f, 0.9f, 0.393f), new Vector3(0.07f, 0.02f, 0.005f));
		ScreenCanvas(new Vector3(0f, 1.36f, 0.369f), new Vector2(0.62f, 0.78f), quaternion, accent, shopName);
		SignCanvas(new Vector3(0f, 2.12f, 0.389f), new Vector2(0.9f, 0.2f), quaternion, shopName);
		GameObject obj = new GameObject("Kiosk Glow");
		obj.transform.SetParent(base.transform, worldPositionStays: false);
		obj.transform.localPosition = new Vector3(0f, 1.7f, 0.7f);
		Light light = obj.AddComponent<Light>();
		light.type = LightType.Point;
		light.color = Color.Lerp(accent, Color.white, 0.3f);
		light.intensity = 1.1f;
		light.range = 2.6f;
		light.shadows = LightShadows.None;
		BoxCollider boxCollider = base.gameObject.AddComponent<BoxCollider>();
		boxCollider.center = new Vector3(0f, 1.125f, 0f);
		boxCollider.size = new Vector3(0.94f, 2.25f, 0.74f);
	}

	private void Part(Mesh mesh, Material mat, Vector3 pos, Vector3 scale, Quaternion? rot = null)
	{
		GameObject obj = new GameObject("Part");
		obj.transform.SetParent(base.transform, worldPositionStays: false);
		obj.transform.localPosition = pos;
		obj.transform.localRotation = rot ?? Quaternion.identity;
		obj.transform.localScale = scale;
		obj.AddComponent<MeshFilter>().sharedMesh = mesh;
		MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
		meshRenderer.sharedMaterial = mat;
		if (mesh.name.StartsWith("Quad"))
		{
			meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
		}
	}

	private RectTransform WorldCanvas(string name, Vector3 center, Vector2 sizeMeters, Quaternion rot)
	{
		GameObject gameObject = new GameObject(name, typeof(RectTransform))
		{
			layer = 5
		};
		RectTransform obj = (RectTransform)gameObject.transform;
		obj.SetParent(base.transform, worldPositionStays: false);
		obj.localPosition = center;
		obj.localRotation = rot;
		obj.localScale = Vector3.one / 1000f;
		obj.sizeDelta = sizeMeters * 1000f;
		gameObject.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
		gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
		return obj;
	}

	private void ScreenCanvas(Vector3 center, Vector2 size, Quaternion rot, Color accent, string shopName)
	{
		RectTransform parent = WorldCanvas("Screen UI", center, size, rot);
		DeviceUI.Img(parent, new Color(0.03f, 0.025f, 0.02f), null, "Bg").rectTransform.FillParent();
		DeviceUI.Img(parent, accent.Alpha(0.1f), DeviceUI.GradientV, "Wash").rectTransform.FillParent();
		DeviceUI.Text(parent, DeviceUI.Track("SELF SERVICE // OPEN 24/7"), DeviceFonts.Display, 18, accent.Alpha(0.75f), TextAnchor.UpperCenter).rectTransform.FillParent(10f, 34f, 10f);
		DeviceUI.Img(parent, accent.Alpha(0.9f), DeviceUI.Ring, "Ring").rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(230f, 230f));
		DeviceUI.Text(parent, "$", DeviceFonts.Heavy, 150, Color.Lerp(accent, Color.white, 0.35f), TextAnchor.MiddleCenter).rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(300f, 260f));
		DeviceUI.Text(parent, (shopName ?? "SHOP").ToUpperInvariant(), DeviceFonts.Heavy, 52, Color.white, TextAnchor.MiddleCenter, wrap: true).rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(560f, 130f));
		DeviceUI.Img(parent, accent.Alpha(0.85f), DeviceUI.GradientH, "Line").rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -170f), new Vector2(420f, 3f));
		DeviceUI.Text(parent, DeviceUI.Track("AMMO · MEDS · HARDWARE"), DeviceFonts.Display, 20, accent, TextAnchor.MiddleCenter).rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -205f), new Vector2(600f, 40f));
		DeviceUI.Text(parent, DeviceUI.Track("PRESS E  //  " + "VaultLine".ToUpperInvariant() + " ACCEPTED"), DeviceFonts.Display, 16, accent.Alpha(0.8f), TextAnchor.LowerCenter).rectTransform.FillParent(0f, 0f, 0f, 30f);
	}

	private void SignCanvas(Vector3 center, Vector2 size, Quaternion rot, string shopName)
	{
		Text text = DeviceUI.Text(WorldCanvas("Sign UI", center, size, rot), DeviceUI.Track((shopName ?? "SHOP").ToUpperInvariant()), DeviceFonts.Heavy, 90, new Color(0.06f, 0.04f, 0.02f), TextAnchor.MiddleCenter);
		text.rectTransform.FillParent();
		text.resizeTextForBestFit = true;
		text.resizeTextMinSize = 20;
		text.resizeTextMaxSize = 90;
		text.horizontalOverflow = HorizontalWrapMode.Wrap;
	}
}
