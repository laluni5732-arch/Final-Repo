using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Districts;

public static class HscHeadquarters
{
	public static readonly Color Cyan = new Color(0.25f, 0.85f, 1f);

	public const string Slogan = "HSC  //  HERE FOR ALL YOUR NEEDS";

	public const int ClerkSeed = 9041;

	public const Outfit ClerkOutfit = Outfit.Suit;

	public static bool Exists { get; private set; }

	public static Vector3 Entrance { get; private set; }

	public static Vector3 LobbyCenter { get; private set; }

	public static Vector3 Position { get; private set; }

	public static float Top { get; private set; }

	public static Vector3 Outward { get; private set; }

	public static HscClerk Clerk { get; private set; }

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Exists = false;
		Clerk = null;
	}

	public static void Furnish(Transform parent, Vector3 towerBase, float top, Vector3 door, Vector3 outward, Vector3 right, float lobbyWidth, float lobbyDepth, float lobbyHeight, Vector3 clerkSpot, Vector3 backWall, Vector3 sideWall)
	{
		Exists = true;
		Position = towerBase;
		Top = top;
		Outward = outward;
		Entrance = door + outward * 2.2f;
		LobbyCenter = door - outward * (lobbyDepth * 0.5f);
		Transform transform = new GameObject("HSC Headquarters").transform;
		transform.SetParent(parent, worldPositionStays: true);
		transform.position = door;
		Clerk = StaffNpc.Spawn<HscClerk>(transform, clerkSpot, outward, Outfit.Suit, 9041, "Contracts Desk", "HSC Headquarters", Cyan, "hsc-hq");
		GameObject gameObject = new GameObject("HSC Marker");
		gameObject.transform.SetParent(transform, worldPositionStays: false);
		gameObject.transform.position = door + outward;
		MinimapMarker.Add(gameObject, MinimapIcon.Diamond, Cyan, "H", "HSC Headquarters", clampToEdge: false, 24f, 5).category = MapCategory.Hsc;
		Banner(transform, door + Vector3.up * (lobbyHeight + 2f) + outward * 0.3f, outward, Mathf.Min(lobbyWidth + 2f, 30f), 2.6f, "HSC", "HERE FOR ALL YOUR NEEDS");
		Banner(transform, backWall + Vector3.up * 3.3f, outward, Mathf.Min(9f, lobbyWidth * 0.45f), 1.3f, "HUMAN SYSTEMS CHECK", "HEADQUARTERS  //  BOUNTY DIVISION");
		Banner(transform, sideWall + Vector3.up * 3.2f, -right, Mathf.Clamp(lobbyDepth - 6f, 5f, 10f), 4.2f, "OPEN CONTRACTS", "").AddComponent<HscBoardScreen>();
	}

	public static GameObject Banner(Transform parent, Vector3 center, Vector3 outward, float width, float height, string title, string line)
	{
		outward.y = 0f;
		outward.Normalize();
		GameObject gameObject = new GameObject("Banner (" + title + ")", typeof(RectTransform));
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.SetPositionAndRotation(center + outward * 0.08f, Quaternion.LookRotation(-outward, Vector3.up));
		RectTransform rectTransform = (RectTransform)gameObject.transform;
		rectTransform.sizeDelta = new Vector2(width * 100f, height * 100f);
		rectTransform.localScale = Vector3.one * 0.01f;
		gameObject.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
		gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
		DeviceUI.Img(rectTransform, new Color(0.01f, 0.02f, 0.035f, 0.97f), null, "Back").rectTransform.FillParent();
		DeviceUI.Img(rectTransform, Cyan, DeviceUI.Border2, "Frame").rectTransform.FillParent();
		float num = (string.IsNullOrEmpty(line) ? (height * 100f - 20f) : (height * 100f * 0.62f));
		Text text = DeviceUI.Text(rectTransform, title, DeviceFonts.Heavy, Mathf.RoundToInt(num * 0.8f), Color.Lerp(Cyan, Color.white, 0.6f), TextAnchor.MiddleCenter, wrap: false, "Title");
		if (title == "OPEN CONTRACTS")
		{
			text.alignment = TextAnchor.UpperCenter;
			text.fontSize = 44;
			text.rectTransform.FillParent(16f, 10f, 16f);
		}
		else
		{
			text.rectTransform.FillParent(12f, 6f, 12f, height * 100f - num);
		}
		text.resizeTextForBestFit = title != "OPEN CONTRACTS";
		text.resizeTextMinSize = 12;
		text.resizeTextMaxSize = Mathf.RoundToInt(num * 0.8f);
		DeviceUI.AddGlow(text, Cyan);
		if (!string.IsNullOrEmpty(line))
		{
			Text text2 = DeviceUI.Text(rectTransform, DeviceUI.Track(line), DeviceFonts.Display, Mathf.RoundToInt(height * 100f * 0.2f), Cyan, TextAnchor.MiddleCenter, wrap: false, "Line");
			text2.rectTransform.FillParent(10f, num, 10f, 6f);
			text2.resizeTextForBestFit = true;
			text2.resizeTextMinSize = 8;
			text2.resizeTextMaxSize = Mathf.RoundToInt(height * 100f * 0.2f);
		}
		Light light = new GameObject("Banner Light").AddComponent<Light>();
		light.transform.SetParent(parent, worldPositionStays: false);
		light.transform.position = center + outward * 1.2f;
		light.type = LightType.Point;
		light.color = Cyan;
		light.intensity = 2.2f;
		light.range = Mathf.Max(5f, width * 0.6f);
		light.shadows = LightShadows.None;
		return gameObject;
	}
}
