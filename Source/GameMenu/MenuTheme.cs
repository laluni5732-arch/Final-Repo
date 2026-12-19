using System;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace GameMenu;

public static class MenuTheme
{
	public static readonly Color Text = new Color(0.92f, 0.96f, 1f, 1f);

	public static readonly Color Dim = new Color(0.62f, 0.7f, 0.79f, 1f);

	public static readonly Color Faint = new Color(0.34f, 0.41f, 0.49f, 1f);

	public static readonly Color PanelBg = new Color(0.02f, 0.03f, 0.05f, 0.95f);

	public static readonly Color RowBg = new Color(1f, 1f, 1f, 0.015f);

	public static readonly Color Track = new Color(0.1f, 0.14f, 0.19f, 1f);

	private static Sprite _fadeRight;

	private static Sprite _fadeUp;

	private static Sprite _chevron;

	private static Sprite _pill;

	public static Color Accent => HUDTheme.Accent;

	public static Color Hot => HUDTheme.Hot;

	public static Font Title => DeviceFonts.Heavy;

	public static Font Display => DeviceFonts.Display;

	public static Font Body => DeviceFonts.Body;

	public static Font BodyBold => DeviceFonts.BodyBold;

	public static Sprite FadeRight
	{
		get
		{
			if (!(_fadeRight != null))
			{
				return _fadeRight = Paint("FadeRight", 256, 4, (float x, float y) => Smooth(Mathf.Clamp01((1f - x) * 1.7f)));
			}
			return _fadeRight;
		}
	}

	public static Sprite FadeUp
	{
		get
		{
			if (!(_fadeUp != null))
			{
				return _fadeUp = Paint("FadeUp", 4, 256, (float x, float y) => Smooth(1f - y));
			}
			return _fadeUp;
		}
	}

	public static Sprite Chevron
	{
		get
		{
			if (!(_chevron != null))
			{
				return _chevron = Paint("Chevron", 32, 32, ChevronAlpha);
			}
			return _chevron;
		}
	}

	public static Sprite Pill
	{
		get
		{
			if (!(_pill != null))
			{
				return _pill = Paint("Pill", 64, 32, PillAlpha, new Vector4(16f, 16f, 16f, 16f));
			}
			return _pill;
		}
	}

	public static Canvas MakeCanvas(string name, int sortingOrder, Transform parent = null)
	{
		GameObject gameObject = new GameObject(name, typeof(RectTransform))
		{
			layer = 5
		};
		if (parent != null)
		{
			gameObject.transform.SetParent(parent, worldPositionStays: false);
		}
		Canvas canvas = gameObject.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = sortingOrder;
		CanvasScaler canvasScaler = gameObject.AddComponent<CanvasScaler>();
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
		canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
		canvasScaler.matchWidthOrHeight = 0.5f;
		gameObject.AddComponent<GraphicRaycaster>();
		return canvas;
	}

	public static void EnsureEventSystem()
	{
		if (!(EventSystem.current != null) && !(UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null))
		{
			new GameObject("EventSystem", typeof(EventSystem)).AddComponent<InputSystemUIInputModule>();
		}
	}

	public static void HoverSound()
	{
	}

	public static void ClickSound()
	{
	}

	private static float Smooth(float t)
	{
		return t * t * (3f - 2f * t);
	}

	private static float ChevronAlpha(float x, float y)
	{
		Vector2 vector = new Vector2(x, y);
		float num = Mathf.Max(0.3f - vector.x, Mathf.Abs(vector.y - 0.5f) - (0.72f - vector.x) * 0.62f);
		return Mathf.Clamp01(0.5f - num * 32f);
	}

	private static float PillAlpha(float x, float y)
	{
		Vector2 a = new Vector2(x * 64f, y * 32f);
		float num = Vector2.Distance(b: new Vector2(Mathf.Clamp(a.x, 16f, 48f), 16f), a: a) - 15f;
		return Mathf.Clamp01(0.5f - num);
	}

	private static Sprite Paint(string name, int w, int h, Func<float, float, float> alpha, Vector4 border = default(Vector4))
	{
		Texture2D texture2D = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
		{
			name = "Menu_" + name,
			wrapMode = TextureWrapMode.Clamp,
			filterMode = FilterMode.Bilinear,
			hideFlags = HideFlags.DontSave
		};
		Color32[] array = new Color32[w * h];
		for (int i = 0; i < h; i++)
		{
			for (int j = 0; j < w; j++)
			{
				float num = Mathf.Clamp01(alpha(((float)j + 0.5f) / (float)w, ((float)i + 0.5f) / (float)h));
				array[i * w + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)Mathf.RoundToInt(num * 255f));
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
		Sprite sprite = Sprite.Create(texture2D, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, border);
		sprite.name = texture2D.name;
		sprite.hideFlags = HideFlags.DontSave;
		return sprite;
	}

	public static Image Line(Transform parent, Color color, string name = "Line")
	{
		return DeviceUI.Img(parent, color, null, name);
	}

	public static void Cover(RawImage img, Texture tex)
	{
		img.texture = tex;
		AspectRatioFitter aspectRatioFitter = img.GetComponent<AspectRatioFitter>();
		if (aspectRatioFitter == null)
		{
			aspectRatioFitter = img.gameObject.AddComponent<AspectRatioFitter>();
		}
		aspectRatioFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
		aspectRatioFitter.aspectRatio = ((tex != null && tex.height > 0) ? ((float)tex.width / (float)tex.height) : 1.7777778f);
	}
}
