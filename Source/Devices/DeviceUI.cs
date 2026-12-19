using System;
using System.Text;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Devices;

public static class DeviceUI
{
	private static Sprite _border;

	private static Sprite _border2;

	private static Sprite _chamfer;

	private static Sprite _chamferBorder;

	private static Sprite _round;

	private static Sprite _roundBorder;

	private static Sprite _circle;

	private static Sprite _ring;

	private static Sprite _gradV;

	private static Sprite _gradH;

	private static Sprite _glow;

	public static Sprite Border
	{
		get
		{
			if (!(_border != null))
			{
				return _border = MakeSquareBorder(1);
			}
			return _border;
		}
	}

	public static Sprite Border2
	{
		get
		{
			if (!(_border2 != null))
			{
				return _border2 = MakeSquareBorder(2);
			}
			return _border2;
		}
	}

	public static Sprite Chamfer
	{
		get
		{
			if (!(_chamfer != null))
			{
				return _chamfer = MakeShape("Chamfer", 40, 14, ChamferSdf, outline: false);
			}
			return _chamfer;
		}
	}

	public static Sprite ChamferBorder
	{
		get
		{
			if (!(_chamferBorder != null))
			{
				return _chamferBorder = MakeShape("ChamferBorder", 40, 14, ChamferSdf, outline: true);
			}
			return _chamferBorder;
		}
	}

	public static Sprite Round
	{
		get
		{
			if (!(_round != null))
			{
				return _round = MakeShape("Round", 48, 20, RoundSdf, outline: false);
			}
			return _round;
		}
	}

	public static Sprite RoundBorder
	{
		get
		{
			if (!(_roundBorder != null))
			{
				return _roundBorder = MakeShape("RoundBorder", 48, 20, RoundSdf, outline: true);
			}
			return _roundBorder;
		}
	}

	public static Sprite Circle
	{
		get
		{
			if (!(_circle != null))
			{
				return _circle = MakeShape("Circle", 64, 0, (Vector2 p, int n) => (p - new Vector2(n, n) * 0.5f).magnitude - (float)n * 0.5f + 1f, outline: false);
			}
			return _circle;
		}
	}

	public static Sprite Ring
	{
		get
		{
			if (!(_ring != null))
			{
				return _ring = MakeShape("Ring", 256, 0, (Vector2 p, int n) => Mathf.Abs((p - new Vector2(n, n) * 0.5f).magnitude - ((float)n * 0.5f - 3f)) - 1.1f, outline: false);
			}
			return _ring;
		}
	}

	public static Sprite GradientV
	{
		get
		{
			if (!(_gradV != null))
			{
				return _gradV = MakeGradient(vertical: true);
			}
			return _gradV;
		}
	}

	public static Sprite GradientH
	{
		get
		{
			if (!(_gradH != null))
			{
				return _gradH = MakeGradient(vertical: false);
			}
			return _gradH;
		}
	}

	public static Sprite Glow
	{
		get
		{
			if (!(_glow != null))
			{
				return _glow = MakeShape("Glow", 64, 0, (Vector2 p, int n) => 0f, outline: false, delegate(Vector2 p, int n)
				{
					float num = (p - new Vector2(n, n) * 0.5f).magnitude / ((float)n * 0.5f);
					return Mathf.Pow(Mathf.Clamp01(1f - num), 2f);
				});
			}
			return _glow;
		}
	}

	private static Texture2D NewTex(int w, int h, string name)
	{
		return new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
		{
			name = "Device_" + name,
			wrapMode = TextureWrapMode.Clamp,
			filterMode = FilterMode.Bilinear,
			hideFlags = HideFlags.DontSave
		};
	}

	private static Sprite ToSprite(Texture2D tex, Vector4 border)
	{
		Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, border);
		sprite.name = tex.name;
		sprite.hideFlags = HideFlags.DontSave;
		return sprite;
	}

	private static Sprite MakeSquareBorder(int px)
	{
		Texture2D texture2D = NewTex(8, 8, "Border" + px);
		Color32[] array = new Color32[64];
		for (int i = 0; i < 8; i++)
		{
			for (int j = 0; j < 8; j++)
			{
				bool flag = j < px || i < px || j >= 8 - px || i >= 8 - px;
				array[i * 8 + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(flag ? 255u : 0u));
			}
		}
		texture2D.SetPixels32(array);
		texture2D.filterMode = FilterMode.Point;
		texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
		return ToSprite(texture2D, new Vector4(px + 1, px + 1, px + 1, px + 1));
	}

	private static float ChamferSdf(Vector2 p, int n)
	{
		Vector2 vector = new Vector2(Mathf.Abs(p.x - (float)n * 0.5f), Mathf.Abs(p.y - (float)n * 0.5f));
		float num = (float)n * 0.5f - 0.5f;
		float num2 = 11f;
		float a = Mathf.Max(vector.x - num, vector.y - num);
		float b = (vector.x + vector.y - (2f * num - num2)) * 0.70710677f;
		return Mathf.Max(a, b);
	}

	private static float RoundSdf(Vector2 p, int n)
	{
		float num = 16f;
		float num2 = (float)n * 0.5f - 0.5f;
		Vector2 vector = new Vector2(Mathf.Abs(p.x - (float)n * 0.5f), Mathf.Abs(p.y - (float)n * 0.5f)) - new Vector2(num2 - num, num2 - num);
		return new Vector2(Mathf.Max(vector.x, 0f), Mathf.Max(vector.y, 0f)).magnitude + Mathf.Min(Mathf.Max(vector.x, vector.y), 0f) - num;
	}

	private static Sprite MakeShape(string name, int n, int border, Func<Vector2, int, float> sdf, bool outline, Func<Vector2, int, float> alphaFn = null)
	{
		Texture2D texture2D = NewTex(n, n, name);
		Color32[] array = new Color32[n * n];
		for (int i = 0; i < n; i++)
		{
			for (int j = 0; j < n; j++)
			{
				Vector2 arg = new Vector2((float)j + 0.5f, (float)i + 0.5f);
				float num;
				if (alphaFn != null)
				{
					num = alphaFn(arg, n);
				}
				else
				{
					float num2 = sdf(arg, n);
					num = Mathf.Clamp01(0.5f - num2);
					if (outline)
					{
						num *= Mathf.Clamp01(0.5f + num2 + 1.5f);
					}
				}
				array[i * n + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(Mathf.Clamp01(num) * 255f));
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
		return ToSprite(texture2D, new Vector4(border, border, border, border));
	}

	private static Sprite MakeGradient(bool vertical)
	{
		int num = (vertical ? 4 : 128);
		int num2 = (vertical ? 128 : 4);
		Texture2D texture2D = NewTex(num, num2, vertical ? "GradV" : "GradH");
		Color32[] array = new Color32[num * num2];
		for (int i = 0; i < num2; i++)
		{
			for (int j = 0; j < num; j++)
			{
				float num3 = (vertical ? (((float)i + 0.5f) / (float)num2) : (1f - Mathf.Abs(((float)j + 0.5f) / (float)num * 2f - 1f)));
				if (!vertical)
				{
					num3 = Mathf.SmoothStep(0f, 1f, num3);
				}
				array[i * num + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(num3 * 255f));
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
		return ToSprite(texture2D, Vector4.zero);
	}

	public static RectTransform Rect(Transform parent, string name = "Rect")
	{
		RectTransform obj = (RectTransform)new GameObject(name, typeof(RectTransform))
		{
			layer = 5
		}.transform;
		obj.SetParent(parent, worldPositionStays: false);
		return obj;
	}

	public static RectTransform Anchor(this RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
	{
		Vector2 anchorMin = (rt.anchorMax = anchor);
		rt.anchorMin = anchorMin;
		rt.pivot = pivot;
		rt.anchoredPosition = position;
		rt.sizeDelta = size;
		return rt;
	}

	public static RectTransform FillParent(this RectTransform rt, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
	{
		rt.anchorMin = Vector2.zero;
		rt.anchorMax = Vector2.one;
		rt.pivot = new Vector2(0.5f, 0.5f);
		rt.offsetMin = new Vector2(left, bottom);
		rt.offsetMax = new Vector2(0f - right, 0f - top);
		return rt;
	}

	public static RectTransform TopStrip(this RectTransform rt, float y, float height, float left = 0f, float right = 0f)
	{
		rt.anchorMin = new Vector2(0f, 1f);
		rt.anchorMax = new Vector2(1f, 1f);
		rt.pivot = new Vector2(0.5f, 1f);
		rt.offsetMin = new Vector2(left, 0f - y - height);
		rt.offsetMax = new Vector2(0f - right, 0f - y);
		return rt;
	}

	public static Color Alpha(this Color c, float a)
	{
		c.a = a;
		return c;
	}

	public static Color Hex(string hex)
	{
		if (!ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : ("#" + hex), out var color))
		{
			return Color.magenta;
		}
		return color;
	}

	public static LayoutElement Layout(this Component c, float preferredHeight = -1f, float preferredWidth = -1f, float flexibleWidth = 0f, float flexibleHeight = 0f, float minHeight = -1f)
	{
		LayoutElement layoutElement = c.GetComponent<LayoutElement>();
		if (layoutElement == null)
		{
			layoutElement = c.gameObject.AddComponent<LayoutElement>();
		}
		layoutElement.preferredHeight = preferredHeight;
		layoutElement.preferredWidth = preferredWidth;
		layoutElement.flexibleWidth = flexibleWidth;
		layoutElement.flexibleHeight = flexibleHeight;
		layoutElement.minHeight = minHeight;
		return layoutElement;
	}

	public static VerticalLayoutGroup VStack(Component c, float spacing = 0f, RectOffset padding = null, TextAnchor align = TextAnchor.UpperLeft)
	{
		VerticalLayoutGroup verticalLayoutGroup = c.gameObject.AddComponent<VerticalLayoutGroup>();
		verticalLayoutGroup.spacing = spacing;
		verticalLayoutGroup.padding = padding ?? new RectOffset(0, 0, 0, 0);
		verticalLayoutGroup.childAlignment = align;
		bool childControlWidth = (verticalLayoutGroup.childControlHeight = true);
		verticalLayoutGroup.childControlWidth = childControlWidth;
		verticalLayoutGroup.childForceExpandWidth = true;
		verticalLayoutGroup.childForceExpandHeight = false;
		return verticalLayoutGroup;
	}

	public static HorizontalLayoutGroup HStack(Component c, float spacing = 0f, RectOffset padding = null, TextAnchor align = TextAnchor.MiddleLeft)
	{
		HorizontalLayoutGroup horizontalLayoutGroup = c.gameObject.AddComponent<HorizontalLayoutGroup>();
		horizontalLayoutGroup.spacing = spacing;
		horizontalLayoutGroup.padding = padding ?? new RectOffset(0, 0, 0, 0);
		horizontalLayoutGroup.childAlignment = align;
		bool childControlWidth = (horizontalLayoutGroup.childControlHeight = true);
		horizontalLayoutGroup.childControlWidth = childControlWidth;
		horizontalLayoutGroup.childForceExpandWidth = false;
		horizontalLayoutGroup.childForceExpandHeight = true;
		return horizontalLayoutGroup;
	}

	public static void FitHeight(Component c)
	{
		ContentSizeFitter contentSizeFitter = c.gameObject.GetComponent<ContentSizeFitter>();
		if (contentSizeFitter == null)
		{
			contentSizeFitter = c.gameObject.AddComponent<ContentSizeFitter>();
		}
		contentSizeFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
	}

	public static void Clear(Transform t)
	{
		for (int num = t.childCount - 1; num >= 0; num--)
		{
			GameObject gameObject = t.GetChild(num).gameObject;
			gameObject.SetActive(value: false);
			UnityEngine.Object.Destroy(gameObject);
		}
	}

	public static Image Img(Transform parent, Color color, Sprite sprite = null, string name = "Image", bool raycast = false)
	{
		Image image = Rect(parent, name).gameObject.AddComponent<Image>();
		image.sprite = sprite;
		image.color = color;
		image.raycastTarget = raycast;
		if (sprite != null && sprite.border != Vector4.zero)
		{
			image.type = Image.Type.Sliced;
		}
		return image;
	}

	public static Image Panel(Transform parent, Color bg, Color border, string name = "Panel", Sprite shape = null)
	{
		Image image = Img(parent, bg, shape, name);
		if (border.a > 0f)
		{
			Image image2 = Img(image.transform, border, (shape == Chamfer) ? ChamferBorder : ((shape == Round) ? RoundBorder : Border), "Border");
			image2.rectTransform.FillParent();
			image2.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
		}
		return image;
	}

	public static Text Text(Transform parent, string text, Font font, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft, bool wrap = false, string name = "Text")
	{
		Text text2 = Rect(parent, name).gameObject.AddComponent<Text>();
		text2.font = ((font != null) ? font : DeviceFonts.Body);
		text2.text = text;
		text2.fontSize = size;
		text2.color = color;
		text2.alignment = align;
		text2.horizontalOverflow = ((!wrap) ? HorizontalWrapMode.Overflow : HorizontalWrapMode.Wrap);
		text2.verticalOverflow = VerticalWrapMode.Overflow;
		text2.raycastTarget = false;
		text2.supportRichText = true;
		UIAccess.Style(text2, size);
		return text2;
	}

	public static string Track(string s)
	{
		if (string.IsNullOrEmpty(s) || !UIAccess.SpaceLetters)
		{
			return s;
		}
		StringBuilder stringBuilder = new StringBuilder(s.Length * 2 + 4);
		for (int i = 0; i < s.Length; i++)
		{
			char c = s[i];
			if (c == ' ')
			{
				stringBuilder.Append("   ");
				continue;
			}
			stringBuilder.Append(c);
			if (i < s.Length - 1 && s[i + 1] != ' ')
			{
				stringBuilder.Append(' ');
			}
		}
		return stringBuilder.ToString();
	}

	public static void AddGlow(Graphic g, Color color, float strength = 1f)
	{
		Outline outline = g.gameObject.AddComponent<Outline>();
		outline.effectColor = color.Alpha(0.32f * strength);
		outline.effectDistance = new Vector2(1.6f, 1.6f);
		Outline outline2 = g.gameObject.AddComponent<Outline>();
		outline2.effectColor = color.Alpha(0.14f * strength);
		outline2.effectDistance = new Vector2(3.6f, 3.6f);
	}

	public static void Shadow(Graphic g, float distance = 2f, float alpha = 0.8f)
	{
		Shadow shadow = g.gameObject.AddComponent<Shadow>();
		shadow.effectColor = new Color(0f, 0f, 0f, alpha);
		shadow.effectDistance = new Vector2(distance, 0f - distance);
	}

	public static Button Button(Transform parent, string label, ButtonLook look, Action onClick, Font font = null, int size = 15, string name = null)
	{
		RectTransform rectTransform = Rect(parent, name ?? ("Button " + label));
		rectTransform.gameObject.SetActive(value: false);
		Image image = rectTransform.gameObject.AddComponent<Image>();
		image.sprite = look.shape;
		image.type = ((look.shape != null && look.shape.border != Vector4.zero) ? Image.Type.Sliced : Image.Type.Simple);
		image.color = Color.white;
		image.raycastTarget = true;
		if (look.border.a > 0f)
		{
			Image image2 = Img(rectTransform, look.border, (look.shape == Chamfer) ? ChamferBorder : ((look.shape == Round) ? RoundBorder : Border), "Border");
			image2.rectTransform.FillParent();
			image2.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
		}
		Text text = Text(rectTransform, label, (font != null) ? font : DeviceFonts.Display, size, look.text, TextAnchor.MiddleCenter, wrap: false, "Label");
		text.rectTransform.FillParent(8f, 0f, 8f);
		text.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
		Button button = rectTransform.gameObject.AddComponent<Button>();
		button.targetGraphic = image;
		button.colors = Tints(look.bg, look.bgHover, look.bgPressed);
		button.navigation = new Navigation
		{
			mode = Navigation.Mode.None
		};
		if (onClick != null)
		{
			button.onClick.AddListener(delegate
			{
				DeviceSounds.Click();
				onClick();
			});
		}
		rectTransform.gameObject.SetActive(value: true);
		return button;
	}

	public static Button Clickable(RectTransform rt, Action onClick, Graphic hoverTarget = null, Color? normal = null, Color? hover = null)
	{
		Image image = rt.GetComponent<Image>();
		if (image == null)
		{
			image = rt.gameObject.AddComponent<Image>();
			image.color = new Color(0f, 0f, 0f, 0f);
		}
		image.raycastTarget = true;
		Button button = rt.gameObject.AddComponent<Button>();
		button.transition = Selectable.Transition.None;
		button.navigation = new Navigation
		{
			mode = Navigation.Mode.None
		};
		button.targetGraphic = image;
		if (hoverTarget != null)
		{
			UIHover uIHover = rt.gameObject.AddComponent<UIHover>();
			uIHover.target = hoverTarget;
			uIHover.normal = normal ?? hoverTarget.color;
			uIHover.hover = hover ?? Color.Lerp(hoverTarget.color, Color.white, 0.25f);
		}
		if (onClick != null)
		{
			button.onClick.AddListener(delegate
			{
				DeviceSounds.Click();
				onClick();
			});
		}
		return button;
	}

	public static ColorBlock Tints(Color normal, Color hover, Color pressed)
	{
		ColorBlock defaultColorBlock = ColorBlock.defaultColorBlock;
		defaultColorBlock.normalColor = normal;
		defaultColorBlock.highlightedColor = hover;
		defaultColorBlock.pressedColor = pressed;
		defaultColorBlock.selectedColor = normal;
		defaultColorBlock.disabledColor = Color.Lerp(normal, Color.black, 0.4f);
		defaultColorBlock.colorMultiplier = 1f;
		defaultColorBlock.fadeDuration = 0.06f;
		return defaultColorBlock;
	}

	public static InputField Input(Transform parent, string placeholder, InputLook look, bool password = false, int size = 20, int characterLimit = 32, string name = "Input")
	{
		RectTransform rectTransform = Rect(parent, name);
		rectTransform.gameObject.SetActive(value: false);
		Image image = rectTransform.gameObject.AddComponent<Image>();
		image.color = Color.white;
		image.raycastTarget = true;
		Img(rectTransform, look.border, Border, "Border").rectTransform.FillParent();
		RectTransform rectTransform2 = Rect(rectTransform, "Text Area").FillParent(14f, 4f, 14f, 4f);
		rectTransform2.gameObject.AddComponent<RectMask2D>();
		Text text = Text(rectTransform2, placeholder, DeviceFonts.Body, size, look.placeholder, TextAnchor.MiddleLeft, wrap: false, "Placeholder");
		text.rectTransform.FillParent();
		text.horizontalOverflow = HorizontalWrapMode.Wrap;
		Text text2 = Rect(rectTransform2, "Text").FillParent().gameObject.AddComponent<Text>();
		text2.font = DeviceFonts.Body;
		text2.fontSize = size;
		text2.color = look.text;
		text2.alignment = TextAnchor.MiddleLeft;
		text2.supportRichText = false;
		InputField inputField = rectTransform.gameObject.AddComponent<InputField>();
		inputField.textComponent = text2;
		inputField.placeholder = text;
		inputField.targetGraphic = image;
		inputField.colors = Tints(look.bg, Color.Lerp(look.bg, look.bgFocus, 0.5f), look.bgFocus);
		ColorBlock colors = inputField.colors;
		colors.selectedColor = look.bgFocus;
		inputField.colors = colors;
		inputField.contentType = (password ? InputField.ContentType.Password : InputField.ContentType.Standard);
		inputField.lineType = InputField.LineType.SingleLine;
		inputField.characterLimit = characterLimit;
		inputField.customCaretColor = true;
		inputField.caretColor = look.caret;
		inputField.caretWidth = 2;
		inputField.selectionColor = look.caret.Alpha(0.35f);
		inputField.navigation = new Navigation
		{
			mode = Navigation.Mode.None
		};
		rectTransform.gameObject.SetActive(value: true);
		return inputField;
	}

	public static ScrollRect Scroll(Transform parent, out RectTransform content, float spacing = 16f, RectOffset padding = null, Color? barColor = null, string name = "Scroll")
	{
		RectTransform rectTransform = Rect(parent, name);
		rectTransform.gameObject.SetActive(value: false);
		ScrollRect scrollRect = rectTransform.gameObject.AddComponent<ScrollRect>();
		RectTransform rectTransform2 = Rect(rectTransform, "Viewport").FillParent(0f, 0f, 12f);
		rectTransform2.gameObject.AddComponent<RectMask2D>();
		Image image = rectTransform2.gameObject.AddComponent<Image>();
		image.color = new Color(0f, 0f, 0f, 0f);
		image.raycastTarget = true;
		content = Rect(rectTransform2, "Content");
		content.anchorMin = new Vector2(0f, 1f);
		content.anchorMax = new Vector2(1f, 1f);
		content.pivot = new Vector2(0.5f, 1f);
		content.anchoredPosition = Vector2.zero;
		content.sizeDelta = Vector2.zero;
		VStack(content, spacing, padding, TextAnchor.UpperCenter);
		FitHeight(content);
		Color color = barColor ?? new Color(0.25f, 0.55f, 0.7f);
		RectTransform rectTransform3 = Rect(rectTransform, "Scrollbar");
		rectTransform3.anchorMin = new Vector2(1f, 0f);
		rectTransform3.anchorMax = new Vector2(1f, 1f);
		rectTransform3.pivot = new Vector2(1f, 0.5f);
		rectTransform3.sizeDelta = new Vector2(6f, 0f);
		rectTransform3.anchoredPosition = Vector2.zero;
		rectTransform3.gameObject.AddComponent<Image>().color = Color.Lerp(color, Color.black, 0.8f);
		RectTransform rectTransform4 = Rect(Rect(rectTransform3, "Sliding Area").FillParent(), "Handle").FillParent();
		Image image2 = rectTransform4.gameObject.AddComponent<Image>();
		image2.color = color;
		Scrollbar scrollbar = rectTransform3.gameObject.AddComponent<Scrollbar>();
		scrollbar.handleRect = rectTransform4;
		scrollbar.targetGraphic = image2;
		scrollbar.direction = Scrollbar.Direction.BottomToTop;
		scrollbar.navigation = new Navigation
		{
			mode = Navigation.Mode.None
		};
		scrollRect.viewport = rectTransform2;
		scrollRect.content = content;
		scrollRect.horizontal = false;
		scrollRect.vertical = true;
		scrollRect.movementType = ScrollRect.MovementType.Clamped;
		scrollRect.scrollSensitivity = 12f;
		scrollRect.inertia = true;
		scrollRect.decelerationRate = 0.08f;
		scrollRect.verticalScrollbar = scrollbar;
		scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
		rectTransform.gameObject.SetActive(value: true);
		return scrollRect;
	}

	public static void Focus(InputField f)
	{
		if (!(f == null))
		{
			f.Select();
			f.ActivateInputField();
		}
	}
}
