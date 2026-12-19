using UnityEngine;
using UnityEngine.UI;

namespace GameHUD;

public static class HUDTheme
{
	public static readonly Color PanelBg = new Color(0.03f, 0.04f, 0.065f, 1f);

	public static readonly Color SlotBg = new Color(0.07f, 0.085f, 0.12f, 0.9f);

	public static readonly Color SlotBgHover = new Color(0.11f, 0.14f, 0.19f, 0.95f);

	public static readonly Color TrackBg = new Color(0.05f, 0.07f, 0.1f, 0.92f);

	public static readonly Color TextMain = new Color(0.92f, 0.96f, 1f, 1f);

	public static readonly Color TextDim = new Color(0.52f, 0.6f, 0.68f, 1f);

	private static Font _font;

	private static Sprite _panel;

	private static Sprite _frame;

	private static Sprite _glow;

	private static Sprite _vignette;

	public static Color Accent => GameColors.Accent;

	public static Color Hot => GameColors.Danger;

	public static Color Warn => GameColors.Warning;

	public static Color Heal => GameColors.Positive;

	public static Font Font
	{
		get
		{
			if (_font == null)
			{
				_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
			}
			return _font;
		}
	}

	public static Sprite Panel
	{
		get
		{
			if (_panel == null)
			{
				_panel = MakeRounded(frameOnly: false);
			}
			return _panel;
		}
	}

	public static Sprite Frame
	{
		get
		{
			if (_frame == null)
			{
				_frame = MakeRounded(frameOnly: true);
			}
			return _frame;
		}
	}

	public static Sprite Glow
	{
		get
		{
			if (_glow == null)
			{
				_glow = MakeRadial(64, 0f, 1f, 2f, invert: false);
			}
			return _glow;
		}
	}

	public static Sprite Vignette
	{
		get
		{
			if (_vignette == null)
			{
				_vignette = MakeRadial(128, 0.55f, 1.25f, 1.4f, invert: true);
			}
			return _vignette;
		}
	}

	public static Color WithAlpha(this Color c, float a)
	{
		c.a = a;
		return c;
	}

	public static Color RarityColor(ItemRarity r)
	{
		return r switch
		{
			ItemRarity.Uncommon => new Color(0.35f, 0.9f, 0.45f), 
			ItemRarity.Rare => new Color(0.3f, 0.62f, 1f), 
			ItemRarity.Epic => new Color(0.78f, 0.4f, 1f), 
			ItemRarity.Legendary => new Color(1f, 0.66f, 0.18f), 
			_ => new Color(0.72f, 0.75f, 0.8f), 
		};
	}

	public static string Hex(Color c)
	{
		return ColorUtility.ToHtmlStringRGB(c);
	}

	private static Texture2D NewTex(int n, string name)
	{
		return new Texture2D(n, n, TextureFormat.RGBA32, mipChain: false)
		{
			name = name,
			wrapMode = TextureWrapMode.Clamp,
			filterMode = FilterMode.Bilinear,
			hideFlags = HideFlags.DontSave
		};
	}

	private static Sprite MakeRounded(bool frameOnly)
	{
		Texture2D texture2D = NewTex(32, frameOnly ? "HUD_Frame" : "HUD_Panel");
		Color32[] array = new Color32[1024];
		Vector2 c = new Vector2(16f, 16f);
		Vector2 half = new Vector2(15.5f, 15.5f);
		for (int i = 0; i < 32; i++)
		{
			for (int j = 0; j < 32; j++)
			{
				float num = SDF.Box(new Vector2((float)j + 0.5f, (float)i + 0.5f), c, half, 0f, 7f);
				float num2 = Mathf.Clamp01(0.5f - num);
				if (frameOnly)
				{
					num2 *= Mathf.Clamp01(0.5f + num + 1.6f);
				}
				array[i * 32 + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(num2 * 255f));
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
		Sprite sprite = Sprite.Create(texture2D, new Rect(0f, 0f, 32f, 32f), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, new Vector4(10f, 10f, 10f, 10f));
		sprite.hideFlags = HideFlags.DontSave;
		return sprite;
	}

	private static Sprite MakeRadial(int n, float inner, float outer, float power, bool invert)
	{
		Texture2D texture2D = NewTex(n, invert ? "HUD_Vignette" : "HUD_Glow");
		Color32[] array = new Color32[n * n];
		for (int i = 0; i < n; i++)
		{
			for (int j = 0; j < n; j++)
			{
				float num = ((float)j + 0.5f) / (float)n * 2f - 1f;
				float num2 = ((float)i + 0.5f) / (float)n * 2f - 1f;
				float num3 = Mathf.Clamp01((Mathf.Sqrt(num * num + num2 * num2) - inner) / (outer - inner));
				float value = (invert ? Mathf.Pow(num3, power) : Mathf.Pow(1f - num3, power));
				array[i * n + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(Mathf.Clamp01(value) * 255f));
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
		Sprite sprite = Sprite.Create(texture2D, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f);
		sprite.hideFlags = HideFlags.DontSave;
		return sprite;
	}

	public static RectTransform Rect(string name, Transform parent)
	{
		RectTransform obj = (RectTransform)new GameObject(name, typeof(RectTransform))
		{
			layer = 5
		}.transform;
		obj.SetParent(parent, worldPositionStays: false);
		return obj;
	}

	public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
	{
		Vector2 anchorMin = (rt.anchorMax = anchor);
		rt.anchorMin = anchorMin;
		rt.pivot = pivot;
		rt.anchoredPosition = position;
		rt.sizeDelta = size;
		return rt;
	}

	public static RectTransform Fill(this RectTransform rt, float inset = 0f)
	{
		rt.anchorMin = Vector2.zero;
		rt.anchorMax = Vector2.one;
		rt.pivot = new Vector2(0.5f, 0.5f);
		rt.offsetMin = new Vector2(inset, inset);
		rt.offsetMax = new Vector2(0f - inset, 0f - inset);
		return rt;
	}

	public static Image Img(string name, Transform parent, Sprite sprite, Color color, bool raycast = false)
	{
		Image image = Rect(name, parent).gameObject.AddComponent<Image>();
		image.sprite = sprite;
		image.color = color;
		image.raycastTarget = raycast;
		if (sprite != null && sprite.border != Vector4.zero)
		{
			image.type = Image.Type.Sliced;
		}
		return image;
	}

	public static Text Label(string name, Transform parent, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
	{
		Text text2 = Rect(name, parent).gameObject.AddComponent<Text>();
		text2.font = Font;
		text2.text = text;
		text2.fontSize = size;
		text2.fontStyle = style;
		text2.color = color;
		text2.alignment = align;
		text2.horizontalOverflow = HorizontalWrapMode.Overflow;
		text2.verticalOverflow = VerticalWrapMode.Overflow;
		text2.raycastTarget = false;
		text2.supportRichText = true;
		UIAccess.Style(text2, size);
		return text2;
	}

	public static bool ScreenToLocal(RectTransform rt, Vector2 screenPos, out Vector2 local)
	{
		Canvas canvas = rt.GetComponentInParent<Canvas>();
		if (canvas != null)
		{
			canvas = canvas.rootCanvas;
		}
		Camera cam = ((canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? canvas.worldCamera : null);
		return RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screenPos, cam, out local);
	}

	public static Shadow AddShadow(Graphic g, float distance = 1.5f, float alpha = 0.85f)
	{
		Shadow shadow = g.gameObject.AddComponent<Shadow>();
		shadow.effectColor = new Color(0f, 0f, 0f, alpha);
		shadow.effectDistance = new Vector2(distance, 0f - distance);
		return shadow;
	}
}
