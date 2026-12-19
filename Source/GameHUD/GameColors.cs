using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GameHUD;

public static class GameColors
{
	public const int RoleCount = 10;

	public static readonly string[] RoleNames = new string[10] { "Interface Accent", "Health Bar", "Danger & Damage", "Warnings", "Healing & Money", "Bounty Targets", "Co-op Allies", "Map Waypoint", "Crosshair", "Scope Reticle" };

	public static readonly string[] RoleDescriptions = new string[10] { "Menus, HUD frames, highlights and selected items.", "The health bar while you're above half health (it turns to Warnings, then Danger, as you get hurt).", "Damage taken, low health, hostile and failed messages.", "Cautions such as half health, a target that dropped its proof, locked areas.", "Healing, money received and successful actions.", "The tracked bounty's diamond on the minimap, compass and city map.", "Other players in your co-op crew on the city map.", "The pin you place on the city map (and its compass marker).", "The small crosshair in the middle of the screen.", "The reticle in scopes and sights. Left at its default, each weapon keeps its own reticle colour." };

	public static readonly string[] PaletteNames = new string[5] { "Default", "Protanopia", "Deuteranopia", "Tritanopia", "High Contrast" };

	public const int PaletteCustom = -1;

	public static readonly string[] FilterNames = new string[4] { "Off", "Protanopia", "Deuteranopia", "Tritanopia" };

	private static readonly Color[][] Palettes = new Color[5][]
	{
		new Color[10]
		{
			new Color(0.2f, 0.95f, 0.88f),
			new Color(0.2f, 0.95f, 0.88f),
			new Color(1f, 0.24f, 0.42f),
			new Color(1f, 0.74f, 0.22f),
			new Color(0.45f, 1f, 0.55f),
			new Color(1f, 0.23f, 0.31f),
			new Color(0.35f, 0.75f, 1f),
			new Color(1f, 0.32f, 0.85f),
			Color.white,
			new Color(1f, 0.12f, 0.08f)
		},
		new Color[10]
		{
			H("#56B4E9"),
			H("#56B4E9"),
			H("#FF8C1A"),
			H("#F0E442"),
			H("#D6ECFF"),
			H("#FFB000"),
			H("#648FFF"),
			Color.white,
			Color.white,
			H("#FFD21F")
		},
		new Color[10]
		{
			H("#56B4E9"),
			H("#56B4E9"),
			H("#FE6100"),
			H("#FFB000"),
			H("#D6ECFF"),
			H("#FE6100"),
			H("#648FFF"),
			Color.white,
			Color.white,
			H("#FFD21F")
		},
		new Color[10]
		{
			H("#2EE6D6"),
			H("#2EE6D6"),
			H("#FF2E4D"),
			H("#FF9EC4"),
			H("#B8FFE9"),
			H("#FF2E4D"),
			H("#9FFFF5"),
			H("#FF4FD8"),
			Color.white,
			H("#FF2E4D")
		},
		new Color[10]
		{
			H("#00FFFF"),
			H("#00FF66"),
			H("#FF0033"),
			H("#FFFF00"),
			H("#66FF66"),
			H("#FF0033"),
			H("#3399FF"),
			H("#FF00FF"),
			H("#FFFF00"),
			H("#FFFF00")
		}
	};

	public static readonly Color[] Swatches = new Color[12]
	{
		Color.white,
		H("#56B4E9"),
		H("#648FFF"),
		H("#2EE6D6"),
		H("#33F2E0"),
		H("#66FF66"),
		H("#F0E442"),
		H("#FFB000"),
		H("#FE6100"),
		H("#FF2E4D"),
		H("#DC267F"),
		H("#B07CFF")
	};

	private static Color[] _current = (Color[])Palettes[0].Clone();

	private static readonly HudColor[] StaticRoles = new HudColor[4]
	{
		HudColor.Accent,
		HudColor.Danger,
		HudColor.Warning,
		HudColor.Positive
	};

	public static int Version { get; private set; }

	public static Color Accent => _current[0];

	public static Color Health => _current[1];

	public static Color Danger => _current[2];

	public static Color Warning => _current[3];

	public static Color Positive => _current[4];

	public static Color Enemy => _current[5];

	public static Color Ally => _current[6];

	public static Color Waypoint => _current[7];

	public static Color Crosshair => _current[8];

	public static event Action Changed;

	private static Color H(string hex)
	{
		ColorUtility.TryParseHtmlString(hex, out var color);
		return color;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		GameColors.Changed = null;
		_current = (Color[])Palettes[0].Clone();
		Version++;
	}

	public static Color Get(HudColor role)
	{
		return _current[(int)role];
	}

	public static Color Reticle(Color weaponDefault)
	{
		Color color = _current[9];
		if (!Same(color, Palettes[0][9]))
		{
			return color;
		}
		return weaponDefault;
	}

	public static Color PresetColor(int palette, HudColor role)
	{
		palette = Mathf.Clamp(palette, 0, Palettes.Length - 1);
		return Palettes[palette][(int)role];
	}

	public static Color[] Preset(int palette)
	{
		return (Color[])Palettes[Mathf.Clamp(palette, 0, Palettes.Length - 1)].Clone();
	}

	public static int MatchPreset(Color[] colors)
	{
		for (int i = 0; i < Palettes.Length; i++)
		{
			bool flag = true;
			for (int j = 0; j < 10 && flag; j++)
			{
				flag = Same(colors[j], Palettes[i][j]);
			}
			if (flag)
			{
				return i;
			}
		}
		return -1;
	}

	public static void Apply(Color[] colors)
	{
		if (colors == null || colors.Length < 10)
		{
			return;
		}
		bool flag = false;
		for (int i = 0; i < 10; i++)
		{
			if (flag)
			{
				break;
			}
			flag = !Same(colors[i], _current[i]);
		}
		if (!flag)
		{
			return;
		}
		Color[] current = _current;
		_current = new Color[10];
		for (int j = 0; j < 10; j++)
		{
			Color color = colors[j];
			color.a = 1f;
			_current[j] = color;
		}
		Version++;
		RecolorUI(current, _current);
		foreach (MinimapMarker item in MinimapMarker.All)
		{
			if (item != null)
			{
				item.RefreshRoleColor();
			}
		}
		GameColors.Changed?.Invoke();
	}

	private static void RecolorUI(Color[] old, Color[] now)
	{
		List<(Color from, Color to)> map = new List<(Color, Color)>();
		HudColor[] staticRoles = StaticRoles;
		foreach (HudColor hudColor in staticRoles)
		{
			Color color = old[(int)hudColor];
			if (Same(color, now[(int)hudColor]))
			{
				continue;
			}
			bool flag = false;
			foreach (var item in map)
			{
				flag |= Same(item.from, color);
			}
			if (!flag)
			{
				map.Add((color, now[(int)hudColor]));
			}
		}
		if (map.Count == 0)
		{
			return;
		}
		Graphic[] array = Resources.FindObjectsOfTypeAll<Graphic>();
		foreach (Graphic graphic in array)
		{
			if (!(graphic == null) && graphic.gameObject.scene.IsValid() && !(graphic.GetComponent<FixedColor>() != null) && Remap(graphic.color, out var result))
			{
				graphic.color = result;
			}
		}
		Selectable[] array2 = Resources.FindObjectsOfTypeAll<Selectable>();
		foreach (Selectable selectable in array2)
		{
			if (!(selectable == null) && selectable.gameObject.scene.IsValid() && (!(selectable.targetGraphic != null) || !(selectable.targetGraphic.GetComponent<FixedColor>() != null)))
			{
				ColorBlock colors = selectable.colors;
				bool flag2 = false;
				if (Remap(colors.normalColor, out var result2))
				{
					colors.normalColor = result2;
					flag2 = true;
				}
				if (Remap(colors.highlightedColor, out var result3))
				{
					colors.highlightedColor = result3;
					flag2 = true;
				}
				if (Remap(colors.pressedColor, out var result4))
				{
					colors.pressedColor = result4;
					flag2 = true;
				}
				if (Remap(colors.selectedColor, out var result5))
				{
					colors.selectedColor = result5;
					flag2 = true;
				}
				if (flag2)
				{
					selectable.colors = colors;
				}
			}
		}
		Shadow[] array3 = Resources.FindObjectsOfTypeAll<Shadow>();
		foreach (Shadow shadow in array3)
		{
			if (!(shadow == null) && shadow.gameObject.scene.IsValid() && !(shadow.GetComponent<FixedColor>() != null) && Remap(shadow.effectColor, out var result6))
			{
				shadow.effectColor = result6;
			}
		}
		bool Remap(Color c, out Color reference)
		{
			foreach (var (color2, to) in map)
			{
				if (TryRemap(c, color2, to, out reference))
				{
					return true;
				}
			}
			reference = c;
			return false;
		}
	}

	private static bool TryRemap(Color c, Color from, Color to, out Color result)
	{
		result = c;
		if (Same(c, from))
		{
			result = new Color(to.r, to.g, to.b, c.a);
			return true;
		}
		for (int i = 0; i < 2; i++)
		{
			Color b = ((i == 0) ? Color.white : Color.black);
			float num = 0f;
			float num2 = 0f;
			for (int j = 0; j < 3; j++)
			{
				float num3 = b[j] - from[j];
				if (!(Mathf.Abs(num3) < 0.08f))
				{
					float num4 = Mathf.Abs(num3);
					num += (c[j] - from[j]) / num3 * num4;
					num2 += num4;
				}
			}
			if (num2 <= 0f)
			{
				continue;
			}
			float num5 = num / num2;
			if (!(num5 < 0.02f) && !(num5 > 0.7f))
			{
				Color color = Color.Lerp(from, b, num5);
				if (!(Mathf.Abs(color.r - c.r) > 0.012f) && !(Mathf.Abs(color.g - c.g) > 0.012f) && !(Mathf.Abs(color.b - c.b) > 0.012f))
				{
					Color color2 = Color.Lerp(to, b, num5);
					result = new Color(color2.r, color2.g, color2.b, c.a);
					return true;
				}
			}
		}
		return false;
	}

	public static bool Same(Color a, Color b)
	{
		if (Mathf.Abs(a.r - b.r) < 0.006f && Mathf.Abs(a.g - b.g) < 0.006f)
		{
			return Mathf.Abs(a.b - b.b) < 0.006f;
		}
		return false;
	}

	public static string ToHex(Color c)
	{
		return ColorUtility.ToHtmlStringRGB(c);
	}

	public static Color FromHex(string hex, Color fallback)
	{
		if (string.IsNullOrEmpty(hex))
		{
			return fallback;
		}
		if (!hex.StartsWith("#"))
		{
			hex = "#" + hex;
		}
		if (!ColorUtility.TryParseHtmlString(hex, out var color))
		{
			return fallback;
		}
		return color;
	}

	public static float[] CorrectionMatrix(int type, float strength)
	{
		float[] array = new float[9] { 1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f };
		if (type <= 0 || type > 3 || strength <= 0f)
		{
			return array;
		}
		float[] b = new float[9] { 17.8824f, 43.5161f, 4.11935f, 3.45565f, 27.1554f, 3.86714f, 0.0299566f, 0.184309f, 1.46709f };
		float[] a = new float[9] { 0.08094445f, -0.13050441f, 0.116721064f, -0.010248533f, 0.05401933f, -0.11361471f, -0.00036529693f, -0.0041216146f, 0.6935114f };
		float[] array2 = Mul(a, Mul(type switch
		{
			1 => new float[9] { 0f, 2.02344f, -2.52581f, 0f, 1f, 0f, 0f, 0f, 1f }, 
			2 => new float[9] { 1f, 0f, 0f, 0.494207f, 0f, 1.24827f, 0f, 0f, 1f }, 
			_ => new float[9] { 1f, 0f, 0f, 0f, 1f, 0f, -0.395913f, 0.801109f, 0f }, 
		}, b));
		float[] a2 = ((type != 3) ? new float[9] { 0f, 0f, 0f, 0.7f, 1f, 0f, 0.7f, 0f, 1f } : new float[9] { 1f, 0f, 0.7f, 0f, 1f, 0.7f, 0f, 0f, 0f });
		float[] array3 = new float[9];
		for (int i = 0; i < 9; i++)
		{
			array3[i] = array[i] - array2[i];
		}
		float[] array4 = Mul(a2, array3);
		float[] array5 = new float[9];
		strength = Mathf.Clamp01(strength);
		for (int j = 0; j < 9; j++)
		{
			array5[j] = array[j] + array4[j] * strength;
		}
		return array5;
	}

	private static float[] Mul(float[] a, float[] b)
	{
		float[] array = new float[9];
		for (int i = 0; i < 3; i++)
		{
			for (int j = 0; j < 3; j++)
			{
				array[i * 3 + j] = a[i * 3] * b[j] + a[i * 3 + 1] * b[3 + j] + a[i * 3 + 2] * b[6 + j];
			}
		}
		return array;
	}
}
