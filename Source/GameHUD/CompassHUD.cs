using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace GameHUD;

public class CompassHUD : MonoBehaviour
{
	private sealed class Pin
	{
		public RectTransform rt;

		public Image icon;

		public Image edge;

		public Text glyph;

		public Text dist;

		public CanvasGroup group;

		public int shownDist = -1;
	}

	private const float Width = 640f;

	private const float StripH = 30f;

	private const float Span = 160f;

	private const int MaxPins = 14;

	private RectTransform _root;

	private RectTransform _ticksRoot;

	private RectTransform _pinsRoot;

	private CanvasGroup _group;

	private Text _heading;

	private readonly List<(RectTransform rt, Image img, int deg)> _ticks = new List<(RectTransform, Image, int)>();

	private readonly List<(Text t, int deg)> _labels = new List<(Text, int)>();

	private readonly List<Pin> _pins = new List<Pin>();

	private readonly List<(MinimapMarker m, bool important, float dist)> _chosen = new List<(MinimapMarker, bool, float)>();

	private CityPlayerController _pc;

	private float _nextPick;

	private float _lastHdg = -999f;

	private int _lastHdgText = -1;

	private static Sprite _fade;

	private static Sprite _diamond;

	private static readonly string[] CardinalNames = new string[8] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

	public float Alpha
	{
		get
		{
			return _group.alpha;
		}
		set
		{
			_group.alpha = value;
		}
	}

	private static Sprite Fade
	{
		get
		{
			if (_fade != null)
			{
				return _fade;
			}
			Texture2D texture2D = new Texture2D(128, 4, TextureFormat.RGBA32, mipChain: false)
			{
				name = "Compass Fade",
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.DontSave
			};
			Color32[] array = new Color32[512];
			for (int i = 0; i < 128; i++)
			{
				float num = ((float)i + 0.5f) / 128f;
				float num2 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(num, 1f - num) / 0.22f));
				for (int j = 0; j < 4; j++)
				{
					array[j * 128 + i] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(num2 * 255f));
				}
			}
			texture2D.SetPixels32(array);
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			_fade = Sprite.Create(texture2D, new Rect(0f, 0f, 128f, 4f), new Vector2(0.5f, 0.5f), 100f);
			_fade.hideFlags = HideFlags.DontSave;
			return _fade;
		}
	}

	private static Sprite Diamond
	{
		get
		{
			if (_diamond != null)
			{
				return _diamond;
			}
			Texture2D texture2D = new Texture2D(32, 32, TextureFormat.RGBA32, mipChain: false)
			{
				name = "Compass Diamond",
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.DontSave
			};
			Color32[] array = new Color32[1024];
			for (int i = 0; i < 32; i++)
			{
				for (int j = 0; j < 32; j++)
				{
					float num = Mathf.Abs((float)j + 0.5f - 16f);
					float num2 = Mathf.Abs((float)i + 0.5f - 16f);
					float num3 = num + num2 - 15f;
					array[i * 32 + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(Mathf.Clamp01(0.5f - num3 * 0.75f) * 255f));
				}
			}
			texture2D.SetPixels32(array);
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			_diamond = Sprite.Create(texture2D, new Rect(0f, 0f, 32f, 32f), new Vector2(0.5f, 0.5f), 100f);
			_diamond.hideFlags = HideFlags.DontSave;
			return _diamond;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_fade = (_diamond = null);
	}

	public static CompassHUD Build(RectTransform screen, CityPlayerController pc)
	{
		RectTransform rectTransform = HUDTheme.Rect("Compass", screen).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(640f, 64f));
		CompassHUD compassHUD = rectTransform.gameObject.AddComponent<CompassHUD>();
		compassHUD._root = rectTransform;
		compassHUD._pc = pc;
		compassHUD._group = rectTransform.gameObject.AddComponent<CanvasGroup>();
		compassHUD._group.blocksRaycasts = false;
		compassHUD._group.interactable = false;
		rectTransform.gameObject.AddComponent<Canvas>().pixelPerfect = false;
		compassHUD.BuildStrip();
		return compassHUD;
	}

	private void BuildStrip()
	{
		Vector2 vector = new Vector2(0.5f, 1f);
		RectTransform parent = HUDTheme.Rect("Strip", _root).Place(vector, vector, Vector2.zero, new Vector2(640f, 30f));
		HUDTheme.Img("Back", parent, Fade, HUDTheme.PanelBg.WithAlpha(0.86f)).rectTransform.Fill();
		HUDTheme.Img("Line", parent, Fade, HUDTheme.Accent.WithAlpha(0.55f)).rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(640f, 1.5f));
		HUDTheme.Img("Top Line", parent, Fade, Color.white.WithAlpha(0.12f)).rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(640f, 1f));
		_ticksRoot = HUDTheme.Rect("Ticks", parent).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
		for (int i = 0; i < 360; i += 5)
		{
			bool num = i % 45 == 0;
			bool flag = i % 15 == 0;
			if (!num)
			{
				Image image = HUDTheme.Img("Tick " + i, _ticksRoot, null, Color.white.WithAlpha(flag ? 0.6f : 0.3f));
				image.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(flag ? 2f : 1.5f, flag ? 9f : 5f));
				_ticks.Add((image.rectTransform, image, i));
				if (flag)
				{
					Text text = DeviceUI.Text(_ticksRoot, i.ToString(), DeviceFonts.BodyBold, 13, HUDTheme.TextDim, TextAnchor.LowerCenter, wrap: false, "Bearing " + i);
					text.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(40f, 18f));
					_labels.Add((text, i));
				}
			}
		}
		string[] array = new string[8] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
		for (int j = 0; j < 8; j++)
		{
			bool flag2 = j % 2 == 0;
			Text text2 = DeviceUI.Text(_ticksRoot, array[j], flag2 ? DeviceFonts.Heavy : DeviceFonts.Display, flag2 ? 17 : 13, (j == 0) ? HUDTheme.Hot : (flag2 ? Color.white : HUDTheme.TextMain), TextAnchor.MiddleCenter, wrap: false, array[j]);
			text2.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(44f, 30f));
			HUDTheme.AddShadow(text2);
			_labels.Add((text2, j * 45));
		}
		_pinsRoot = HUDTheme.Rect("Pins", parent).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
		HUDTheme.Img("Notch", parent, Diamond, HUDTheme.Accent).rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));
		RectTransform parent2 = HUDTheme.Rect("Heading", _root).Place(vector, vector, new Vector2(0f, -36f), new Vector2(78f, 22f));
		DeviceUI.Img(parent2, new Color(0.02f, 0.03f, 0.05f, 0.88f), DeviceUI.Chamfer, "Bg").rectTransform.FillParent();
		DeviceUI.Img(parent2, HUDTheme.Accent.WithAlpha(0.7f), DeviceUI.ChamferBorder, "Frame").rectTransform.FillParent();
		_heading = DeviceUI.Text(parent2, "000", DeviceFonts.Display, 13, Color.white, TextAnchor.MiddleCenter);
		_heading.rectTransform.FillParent();
	}

	private Pin MakePin()
	{
		RectTransform rectTransform = HUDTheme.Rect("Pin", _pinsRoot).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16f, 16f));
		Pin pin = new Pin
		{
			rt = rectTransform,
			group = rectTransform.gameObject.AddComponent<CanvasGroup>()
		};
		pin.edge = HUDTheme.Img("Edge", rectTransform, Diamond, new Color(0f, 0f, 0f, 0.85f));
		pin.edge.rectTransform.Fill(-2f);
		pin.icon = HUDTheme.Img("Icon", rectTransform, Diamond, Color.white);
		pin.icon.rectTransform.Fill();
		pin.glyph = DeviceUI.Text(rectTransform, "", DeviceFonts.Heavy, 9, new Color(0.03f, 0.04f, 0.06f), TextAnchor.MiddleCenter, wrap: false, "Glyph");
		pin.glyph.rectTransform.Fill();
		pin.dist = DeviceUI.Text(rectTransform, "", DeviceFonts.BodyBold, 13, Color.white, TextAnchor.UpperCenter, wrap: false, "Distance");
		pin.dist.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(70f, 16f));
		HUDTheme.AddShadow(pin.dist);
		_pins.Add(pin);
		return pin;
	}

	private void LateUpdate()
	{
		if (_pc == null)
		{
			_pc = CityPlayerController.Active;
		}
		Camera camera = ((_pc != null && _pc.playerCamera != null) ? _pc.playerCamera : Camera.main);
		if (camera == null)
		{
			return;
		}
		Vector3 forward = camera.transform.forward;
		float num = (Mathf.Atan2(forward.x, forward.z) * 57.29578f % 360f + 360f) % 360f;
		int num2 = Mathf.RoundToInt(num) % 360;
		if (num2 != _lastHdgText)
		{
			_lastHdgText = num2;
			_heading.text = Cardinal(num) + "  " + num2.ToString("000");
		}
		if (Mathf.Abs(Mathf.DeltaAngle(num, _lastHdg)) > 0.02f)
		{
			_lastHdg = num;
			foreach (var (rectTransform, image, num3) in _ticks)
			{
				if (!Place(num, num3, out var x, out var alpha))
				{
					if (image.enabled)
					{
						image.enabled = false;
					}
					continue;
				}
				if (!image.enabled)
				{
					image.enabled = true;
				}
				rectTransform.anchoredPosition = new Vector2(x, 2f);
				Color color = image.color;
				color.a = alpha * ((num3 % 15 == 0) ? 0.6f : 0.3f);
				if (!Mathf.Approximately(color.a, image.color.a))
				{
					image.color = color;
				}
			}
			foreach (var (text, num4) in _labels)
			{
				if (!Place(num, num4, out var x2, out var alpha2))
				{
					if (text.enabled)
					{
						text.enabled = false;
					}
					continue;
				}
				if (!text.enabled)
				{
					text.enabled = true;
				}
				bool flag = num4 % 45 == 0;
				text.rectTransform.anchoredPosition = new Vector2(x2, flag ? 0f : 11f);
				Color color2 = text.color;
				color2.a = alpha2;
				if (!Mathf.Approximately(color2.a, text.color.a))
				{
					text.color = color2;
				}
			}
		}
		Vector3 vector = ((_pc != null) ? _pc.transform.position : camera.transform.position);
		if (Time.unscaledTime >= _nextPick)
		{
			_nextPick = Time.unscaledTime + 0.3f;
			Choose(vector);
		}
		int num5 = 0;
		foreach (var (minimapMarker, flag2, _) in _chosen)
		{
			if (minimapMarker == null || !minimapMarker.isActiveAndEnabled)
			{
				continue;
			}
			Vector3 vector2 = minimapMarker.transform.position - vector;
			vector2.y = 0f;
			float magnitude = vector2.magnitude;
			float target = Mathf.Atan2(vector2.x, vector2.z) * 57.29578f;
			float num6 = Mathf.DeltaAngle(num, target);
			float num7 = 80f;
			bool flag3 = Mathf.Abs(num6) > num7 - 4f;
			if (!flag3 || flag2)
			{
				Pin pin = ((num5 < _pins.Count) ? _pins[num5] : MakePin());
				num5++;
				if (!pin.rt.gameObject.activeSelf)
				{
					pin.rt.gameObject.SetActive(value: true);
				}
				float x3 = Mathf.Clamp(num6, 0f - num7 + 4f, num7 - 4f) / num7 * 320f;
				pin.rt.anchoredPosition = new Vector2(x3, 15f);
				float num8 = (flag2 ? 15f : 11f);
				pin.rt.sizeDelta = new Vector2(num8, num8);
				if (pin.icon.color != minimapMarker.color)
				{
					pin.icon.color = minimapMarker.color;
				}
				pin.glyph.text = ((flag2 || string.IsNullOrEmpty(minimapMarker.glyph) || minimapMarker.glyph.Length > 1) ? "" : minimapMarker.glyph);
				int num9 = ((!flag2) ? (-1) : ((magnitude >= 1000f) ? (100000 + Mathf.RoundToInt(magnitude / 100f)) : Mathf.RoundToInt(magnitude)));
				if (num9 != pin.shownDist)
				{
					pin.shownDist = num9;
					pin.dist.text = (flag2 ? Distance(magnitude) : "");
				}
				Color color3 = Color.Lerp(minimapMarker.color, Color.white, 0.4f);
				if (pin.dist.color != color3)
				{
					pin.dist.color = color3;
				}
				pin.group.alpha = (flag3 ? 0.55f : (flag2 ? 1f : 0.8f));
				if (pin.rt.GetSiblingIndex() != num5 - 1)
				{
					pin.rt.SetSiblingIndex(num5 - 1);
				}
			}
		}
		for (int i = num5; i < _pins.Count; i++)
		{
			if (_pins[i].rt.gameObject.activeSelf)
			{
				_pins[i].rt.gameObject.SetActive(value: false);
			}
		}
	}

	private static bool Place(float heading, float deg, out float x, out float alpha)
	{
		float num = Mathf.DeltaAngle(heading, deg);
		float num2 = 80f;
		x = num / num2 * 320f;
		alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(num2 * 0.72f, num2, Mathf.Abs(num)));
		return Mathf.Abs(num) < num2;
	}

	private void Choose(Vector3 me)
	{
		_chosen.Clear();
		IReadOnlyList<MinimapMarker> all = MinimapMarker.All;
		for (int i = 0; i < all.Count; i++)
		{
			MinimapMarker minimapMarker = all[i];
			if (minimapMarker == null || minimapMarker.mapOnly)
			{
				continue;
			}
			Vector3 vector = minimapMarker.transform.position - me;
			vector.y = 0f;
			float magnitude = vector.magnitude;
			if (!(magnitude < 2f) && (!(minimapMarker.maxDistance > 0f) || !(magnitude > minimapMarker.maxDistance)))
			{
				bool flag = minimapMarker.clampToEdge;
				float num;
				switch (minimapMarker.category)
				{
				case MapCategory.Waypoint:
					flag = true;
					num = float.MaxValue;
					break;
				case MapCategory.Home:
				case MapCategory.MyCars:
				case MapCategory.Bounty:
					num = 450f;
					break;
				case MapCategory.Shop:
				case MapCategory.Dealership:
				case MapCategory.Garage:
				case MapCategory.Police:
				case MapCategory.Hospital:
				case MapCategory.Hotel:
				case MapCategory.Casino:
					num = 130f;
					break;
				default:
					num = 0f;
					break;
				}
				if (flag || !(magnitude > num))
				{
					_chosen.Add((minimapMarker, flag, magnitude));
				}
			}
		}
		_chosen.Sort(delegate((MinimapMarker m, bool important, float dist) a, (MinimapMarker m, bool important, float dist) b)
		{
			if (a.important == b.important)
			{
				return a.dist.CompareTo(b.dist);
			}
			return (!a.important) ? 1 : (-1);
		});
		if (_chosen.Count > 14)
		{
			_chosen.RemoveRange(14, _chosen.Count - 14);
		}
		_chosen.Reverse();
	}

	private static string Distance(float m)
	{
		if (!(m >= 1000f))
		{
			return Mathf.RoundToInt(m) + "m";
		}
		return (m / 1000f).ToString("0.0") + "km";
	}

	private static string Cardinal(float h)
	{
		return CardinalNames[Mathf.RoundToInt(h / 45f) % 8];
	}
}
