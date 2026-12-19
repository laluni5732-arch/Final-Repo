using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GameHUD;

public static class UIAccess
{
	public static readonly string[] TextSizeNames = new string[3] { "Normal", "Large", "Extra Large" };

	private static readonly float[] Factors = new float[3] { 1f, 1.15f, 1.3f };

	private static readonly int[] Floors = new int[3] { 0, 13, 15 };

	public const float MinScale = 0.8f;

	public const float MaxScale = 1.25f;

	private static readonly Dictionary<CanvasScaler, (CanvasScaler scaler, Vector2 res, float factor)> _scalers = new Dictionary<CanvasScaler, (CanvasScaler, Vector2, float)>();

	public static float InterfaceScale { get; private set; } = 1f;

	public static int TextSize { get; private set; }

	public static bool ReadableFont { get; private set; }

	public static bool HighContrast { get; private set; }

	public static int Version { get; private set; }

	public static bool SpaceLetters => !ReadableFont;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		InterfaceScale = 1f;
		TextSize = 0;
		ReadableFont = false;
		HighContrast = false;
		_scalers.Clear();
	}

	public static void Apply(float interfaceScale, int textSize, bool readableFont, bool highContrast)
	{
		interfaceScale = Mathf.Clamp((interfaceScale <= 0f) ? 1f : interfaceScale, 0.8f, 1.25f);
		textSize = Mathf.Clamp(textSize, 0, Factors.Length - 1);
		bool flag = textSize != TextSize || highContrast != HighContrast;
		bool num = flag || readableFont != ReadableFont || !Mathf.Approximately(interfaceScale, InterfaceScale);
		InterfaceScale = interfaceScale;
		TextSize = textSize;
		ReadableFont = readableFont;
		HighContrast = highContrast;
		if (num)
		{
			Version++;
			UIAccessRuntime.Ensure();
			ScaleCanvases();
			if (flag && Application.isPlaying)
			{
				RefreshAllText();
			}
		}
	}

	public static int Size(int size)
	{
		if (TextSize <= 0 || size <= 0)
		{
			return size;
		}
		float num = Factors[TextSize];
		return Mathf.Max(Mathf.RoundToInt((size <= 20) ? ((float)size * num) : (20f * num + (float)(size - 20) * (1f + (num - 1f) * 0.4f))), Mathf.Min(Floors[TextSize], size + 6));
	}

	public static bool OnScreen(Component t)
	{
		if (t == null)
		{
			return false;
		}
		Canvas componentInParent = t.GetComponentInParent<Canvas>(includeInactive: true);
		if (componentInParent == null)
		{
			return false;
		}
		componentInParent = componentInParent.rootCanvas;
		if (componentInParent.renderMode == RenderMode.WorldSpace)
		{
			return false;
		}
		if (componentInParent.renderMode == RenderMode.ScreenSpaceCamera && componentInParent.worldCamera != null && componentInParent.worldCamera.targetTexture != null)
		{
			return false;
		}
		return true;
	}

	public static void Style(Text t, int requestedSize)
	{
		if (!(t == null) && (TextSize != 0 || HighContrast) && OnScreen(t))
		{
			AccessibleText accessibleText = t.gameObject.AddComponent<AccessibleText>();
			accessibleText.baseSize = requestedSize;
			accessibleText.Apply();
		}
	}

	private static void RefreshAllText()
	{
		Text[] array = Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
		foreach (Text text in array)
		{
			if (text == null || !OnScreen(text))
			{
				continue;
			}
			AccessibleText accessibleText = text.GetComponent<AccessibleText>();
			if (accessibleText == null)
			{
				if (TextSize == 0 && !HighContrast)
				{
					continue;
				}
				accessibleText = text.gameObject.AddComponent<AccessibleText>();
				accessibleText.baseSize = text.fontSize;
			}
			accessibleText.Apply();
		}
	}

	public static void MarkHud(CanvasScaler scaler)
	{
		if (scaler == null)
		{
			return;
		}
		if (scaler.GetComponent<HudCanvas>() == null)
		{
			scaler.gameObject.AddComponent<HudCanvas>();
		}
		if (Application.isPlaying)
		{
			if (!Mathf.Approximately(InterfaceScale, 1f))
			{
				UIAccessRuntime.Ensure();
			}
			ScaleOne(scaler);
		}
	}

	public static void ScaleCanvases()
	{
		if (!Application.isPlaying)
		{
			return;
		}
		CanvasScaler[] array = Object.FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None);
		for (int i = 0; i < array.Length; i++)
		{
			ScaleOne(array[i]);
		}
		List<CanvasScaler> list = null;
		foreach (KeyValuePair<CanvasScaler, (CanvasScaler, Vector2, float)> scaler in _scalers)
		{
			if (scaler.Value.Item1 == null)
			{
				(list ?? (list = new List<CanvasScaler>())).Add(scaler.Key);
			}
		}
		if (list == null)
		{
			return;
		}
		foreach (CanvasScaler item in list)
		{
			_scalers.Remove(item);
		}
	}

	private static void ScaleOne(CanvasScaler s)
	{
		if (s == null)
		{
			return;
		}
		Canvas component = s.GetComponent<Canvas>();
		if (component == null || !component.isRootCanvas || component.renderMode == RenderMode.WorldSpace || (component.renderMode == RenderMode.ScreenSpaceCamera && component.worldCamera != null && component.worldCamera.targetTexture != null))
		{
			return;
		}
		if (!_scalers.TryGetValue(s, out (CanvasScaler, Vector2, float) value))
		{
			value = (s, s.referenceResolution, s.scaleFactor);
			_scalers[s] = value;
		}
		float num = ((s.GetComponent<HudCanvas>() != null) ? InterfaceScale : 1f);
		if (s.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
		{
			Vector2 vector = value.Item2 / num;
			if ((s.referenceResolution - vector).sqrMagnitude > 0.01f)
			{
				s.referenceResolution = vector;
			}
		}
		else if (s.uiScaleMode == CanvasScaler.ScaleMode.ConstantPixelSize)
		{
			float num2 = value.Item3 * num;
			if (Mathf.Abs(s.scaleFactor - num2) > 0.0001f)
			{
				s.scaleFactor = num2;
			}
		}
	}
}
