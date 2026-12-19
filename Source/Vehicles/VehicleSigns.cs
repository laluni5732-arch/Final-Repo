using CyberpunkCity;
using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace Vehicles;

public static class VehicleSigns
{
	public static GameObject Sign(Transform parent, Vector3 center, Vector3 outward, float width, string title, string line, Color accent)
	{
		outward.y = 0f;
		outward.Normalize();
		float num = 1.1f;
		GameObject gameObject = new GameObject("Sign (" + title + ")", typeof(RectTransform));
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.SetPositionAndRotation(center + outward * 0.14f, Quaternion.LookRotation(-outward, Vector3.up));
		RectTransform rectTransform = (RectTransform)gameObject.transform;
		rectTransform.sizeDelta = new Vector2(width * 100f, num * 100f);
		rectTransform.localScale = Vector3.one * 0.01f;
		gameObject.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
		gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
		DeviceUI.Img(rectTransform, new Color(0.015f, 0.02f, 0.03f, 0.96f), null, "Back").rectTransform.FillParent();
		DeviceUI.Img(rectTransform, accent, DeviceUI.Border2, "Frame").rectTransform.FillParent();
		Text text = DeviceUI.Text(rectTransform, title, DeviceFonts.Heavy, 46, Color.Lerp(accent, Color.white, 0.55f), TextAnchor.MiddleCenter, wrap: false, "Name");
		text.rectTransform.FillParent(10f, 6f, 10f, 42f);
		text.resizeTextForBestFit = true;
		text.resizeTextMinSize = 16;
		text.resizeTextMaxSize = 46;
		text.horizontalOverflow = HorizontalWrapMode.Wrap;
		DeviceUI.AddGlow(text, accent);
		DeviceUI.Text(rectTransform, DeviceUI.Track(line), DeviceFonts.Display, 20, accent, TextAnchor.MiddleCenter, wrap: false, "Line").rectTransform.FillParent(10f, 70f, 10f, 8f);
		Light light = new GameObject("Sign Light").AddComponent<Light>();
		light.transform.SetParent(parent, worldPositionStays: false);
		light.transform.position = center + outward * 0.9f;
		light.type = LightType.Point;
		light.color = accent;
		light.intensity = 2.4f;
		light.range = 5.5f;
		light.shadows = LightShadows.None;
		return gameObject;
	}

	public static void PriceTag(Transform holder, Vector3 pos, Quaternion facing, CarModelInfo m, Color accent)
	{
		GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
		gameObject.name = "Stand";
		Object.DestroyImmediate(gameObject.GetComponent<Collider>());
		gameObject.transform.SetParent(holder, worldPositionStays: false);
		gameObject.transform.SetPositionAndRotation(pos + Vector3.up * 0.5f, facing);
		gameObject.transform.localScale = new Vector3(0.06f, 1f, 0.06f);
		CityRuntimeMaterials.Ensure();
		gameObject.GetComponent<Renderer>().sharedMaterial = CityRuntimeMaterials.Chrome;
		Quaternion quaternion = facing * Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(-15f, 0f, 0f);
		GameObject gameObject2 = GameObject.CreatePrimitive(PrimitiveType.Cube);
		gameObject2.name = "Card Back";
		Object.DestroyImmediate(gameObject2.GetComponent<Collider>());
		gameObject2.transform.SetParent(holder, worldPositionStays: false);
		gameObject2.transform.SetPositionAndRotation(pos + Vector3.up * 1.15f + quaternion * new Vector3(0f, 0f, 0.012f), quaternion);
		gameObject2.transform.localScale = new Vector3(0.72f, 0.42f, 0.012f);
		gameObject2.GetComponent<Renderer>().sharedMaterial = CityRuntimeMaterials.TrimBlack;
		GameObject gameObject3 = new GameObject("Price Card", typeof(RectTransform));
		gameObject3.transform.SetParent(holder, worldPositionStays: false);
		gameObject3.transform.SetPositionAndRotation(pos + Vector3.up * 1.15f, quaternion);
		RectTransform rectTransform = (RectTransform)gameObject3.transform;
		rectTransform.sizeDelta = new Vector2(70f, 40f);
		rectTransform.localScale = Vector3.one * 0.01f;
		gameObject3.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
		gameObject3.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
		DeviceUI.Img(rectTransform, new Color(0.02f, 0.025f, 0.035f, 0.96f), null, "Back").rectTransform.FillParent();
		DeviceUI.Img(rectTransform, accent.Alpha(0.8f), DeviceUI.Border, "Frame").rectTransform.FillParent();
		Text text = DeviceUI.Text(rectTransform, m.name.ToUpperInvariant(), DeviceFonts.Display, 6, Color.white, TextAnchor.MiddleCenter, wrap: false, "Name");
		text.rectTransform.FillParent(3f, 4f, 3f, 22f);
		text.resizeTextForBestFit = true;
		text.resizeTextMinSize = 3;
		text.resizeTextMaxSize = 6;
		DeviceUI.Text(rectTransform, Bank.Format(m.price), DeviceFonts.Heavy, 11, accent, TextAnchor.MiddleCenter, wrap: false, "Price").rectTransform.FillParent(3f, 18f, 3f, 4f);
	}
}
