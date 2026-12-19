using System.Collections.Generic;
using CyberpunkCity;
using GameHUD;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Devices;

public class LaptopTerminal : CityInteractable
{
	[Tooltip("Optional: app to open straight away (by name), e.g. \"HSC\" or \"Bank\". Empty = home screen.")]
	public string openApp = "";

	public string prompt = "Use HSC terminal";

	public static readonly List<LaptopTerminal> All = new List<LaptopTerminal>();

	private static Material _body;

	private static Material _deck;

	private static Material _pad;

	private static Material _screenMat;

	private static Material _strip;

	public override string Prompt => prompt;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetRegistry()
	{
		All.Clear();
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

	public override void Interact()
	{
		DeviceScreen.Open(DeviceKind.Laptop, string.IsNullOrEmpty(openApp) ? null : openApp);
	}

	public static LaptopTerminal Create(Transform parent, Vector3 position, Quaternion rotation)
	{
		GameObject obj = new GameObject("HSC Laptop");
		obj.transform.SetParent(parent, worldPositionStays: false);
		obj.transform.SetPositionAndRotation(position, rotation);
		LaptopTerminal laptopTerminal = obj.AddComponent<LaptopTerminal>();
		laptopTerminal.BuildVisual();
		MinimapMarker.Add(obj, MinimapIcon.Square, new Color(0.37f, 0.83f, 1f), "H", "Home", clampToEdge: false, 20f, 20).category = MapCategory.Home;
		return laptopTerminal;
	}

	private static void EnsureMaterials()
	{
		if (!(_body != null))
		{
			_body = ItemPickup.MakeMat(new Color(0.13f, 0.14f, 0.16f), Color.black, 0.62f, 0.85f);
			_deck = ItemPickup.MakeMat(new Color(0.035f, 0.04f, 0.05f), Color.black, 0.35f, 0.2f);
			_pad = ItemPickup.MakeMat(new Color(0.2f, 0.21f, 0.24f), Color.black, 0.7f, 0.7f);
			_screenMat = ItemPickup.MakeMat(new Color(0.01f, 0.02f, 0.03f), new Color(0.02f, 0.06f, 0.09f), 0.9f, 0f);
			_strip = ItemPickup.MakeMat(new Color(0.1f, 0.4f, 0.5f), new Color(0.25f, 1.4f, 2f), 0.5f, 0f);
		}
	}

	private void BuildVisual()
	{
		EnsureMaterials();
		Mesh builtinResource = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
		Mesh builtinResource2 = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
		Part(base.transform, builtinResource, _body, new Vector3(0f, 0.008f, 0f), new Vector3(0.34f, 0.016f, 0.235f));
		Part(base.transform, builtinResource, _deck, new Vector3(0f, 0.0165f, 0.028f), new Vector3(0.31f, 0.002f, 0.105f));
		for (int i = 0; i < 5; i++)
		{
			Part(base.transform, builtinResource, _strip, new Vector3(0f, 0.0176f, -0.012f + (float)i * 0.02f), new Vector3(0.29f, 0.0004f, 0.0012f));
		}
		Part(base.transform, builtinResource, _pad, new Vector3(0f, 0.0163f, -0.072f), new Vector3(0.1f, 0.001f, 0.062f));
		Transform obj = new GameObject("Lid").transform;
		obj.SetParent(base.transform, worldPositionStays: false);
		obj.localPosition = new Vector3(0f, 0.016f, 0.1135f);
		obj.localRotation = Quaternion.Euler(14f, 0f, 0f);
		Part(obj, builtinResource, _body, new Vector3(0f, 0.1125f, 0.0035f), new Vector3(0.34f, 0.225f, 0.007f));
		Part(obj, builtinResource2, _screenMat, new Vector3(0f, 0.1165f, -0.0003f), new Vector3(0.32f, 0.199f, 1f)).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
		BuildScreenCanvas(obj, new Vector3(0f, 0.1165f, -0.0012f), new Vector2(0.32f, 0.199f));
		GameObject obj2 = new GameObject("Screen Glow");
		obj2.transform.SetParent(base.transform, worldPositionStays: false);
		obj2.transform.localPosition = new Vector3(0f, 0.14f, -0.12f);
		Light light = obj2.AddComponent<Light>();
		light.type = LightType.Point;
		light.color = new Color(0.45f, 0.82f, 1f);
		light.intensity = 0.7f;
		light.range = 1.3f;
		light.shadows = LightShadows.None;
		BoxCollider boxCollider = base.gameObject.AddComponent<BoxCollider>();
		boxCollider.isTrigger = true;
		boxCollider.center = new Vector3(0f, 0.1f, 0.02f);
		boxCollider.size = new Vector3(0.4f, 0.22f, 0.315f);
	}

	private static Transform Part(Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 scale)
	{
		GameObject obj = new GameObject("Part");
		obj.transform.SetParent(parent, worldPositionStays: false);
		obj.transform.localPosition = pos;
		obj.transform.localScale = scale;
		obj.AddComponent<MeshFilter>().sharedMesh = mesh;
		obj.AddComponent<MeshRenderer>().sharedMaterial = mat;
		return obj.transform;
	}

	private static void BuildScreenCanvas(Transform lid, Vector3 center, Vector2 sizeMeters)
	{
		GameObject gameObject = new GameObject("Screen UI", typeof(RectTransform));
		gameObject.layer = 5;
		RectTransform obj = (RectTransform)gameObject.transform;
		obj.SetParent(lid, worldPositionStays: false);
		obj.localPosition = center;
		obj.localRotation = Quaternion.identity;
		obj.localScale = Vector3.one / 1000f;
		obj.sizeDelta = sizeMeters * 1000f;
		gameObject.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
		gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
		Color color = DeviceUI.Hex("#9fe6ff");
		DeviceUI.Img(obj, DeviceUI.Hex("#06111b"), null, "Bg").rectTransform.FillParent();
		DeviceUI.Img(obj, color.Alpha(0.08f), DeviceUI.GradientV, "Wash").rectTransform.FillParent();
		DeviceUI.Text(obj, DeviceUI.Track("CIVIL PROTECTION // ACTIVE NETWORK"), DeviceFonts.Display, 7, color.Alpha(0.7f), TextAnchor.UpperLeft).rectTransform.FillParent(12f, 10f);
		DeviceUI.Text(obj, "HSC", DeviceFonts.Heavy, 62, DeviceUI.Hex("#d9f6ff"), TextAnchor.MiddleCenter).rectTransform.FillParent(0f, 0f, 0f, 30f);
		DeviceUI.Text(obj, DeviceUI.Track("HUMAN SYSTEMS CHECK"), DeviceFonts.Display, 10, Color.white, TextAnchor.MiddleCenter).rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -32f), new Vector2(300f, 20f));
		DeviceUI.Img(obj, color.Alpha(0.8f), DeviceUI.GradientH, "Line").rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -48f), new Vector2(240f, 1.5f));
		DeviceUI.Text(obj, DeviceUI.Track("HUNTER TERMINAL  //  PRESS E"), DeviceFonts.Display, 7, color, TextAnchor.LowerCenter).rectTransform.FillParent(0f, 0f, 0f, 14f);
	}
}
