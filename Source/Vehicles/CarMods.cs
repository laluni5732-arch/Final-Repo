using System;
using CyberpunkCity;
using UnityEngine;

namespace Vehicles;

public static class CarMods
{
	public const long PaintPrice = 1800L;

	public const int MaxLevel = 3;

	public static readonly RimStyle[] Rims = new RimStyle[8]
	{
		new RimStyle
		{
			id = "stock",
			name = "Factory Alloy",
			color = new Color(0.62f, 0.63f, 0.65f),
			price = 0L
		},
		new RimStyle
		{
			id = "chrome",
			name = "Mirror Chrome",
			color = new Color(0.9f, 0.9f, 0.92f),
			metallic = 1f,
			smoothness = 0.95f,
			price = 2400L
		},
		new RimStyle
		{
			id = "satin-black",
			name = "Satin Black",
			color = new Color(0.03f, 0.03f, 0.035f),
			metallic = 0.5f,
			smoothness = 0.45f,
			price = 1600L
		},
		new RimStyle
		{
			id = "gunmetal",
			name = "Gunmetal",
			color = new Color(0.16f, 0.17f, 0.19f),
			metallic = 0.85f,
			smoothness = 0.7f,
			price = 1400L
		},
		new RimStyle
		{
			id = "gold",
			name = "24K Gold",
			color = new Color(0.85f, 0.62f, 0.2f),
			metallic = 1f,
			smoothness = 0.85f,
			price = 5200L
		},
		new RimStyle
		{
			id = "candy-red",
			name = "Candy Red",
			color = new Color(0.55f, 0.03f, 0.04f),
			metallic = 0.7f,
			smoothness = 0.85f,
			price = 2200L
		},
		new RimStyle
		{
			id = "neon-cyan",
			name = "Neon Cyan",
			color = new Color(0.03f, 0.55f, 0.62f),
			metallic = 0.7f,
			smoothness = 0.85f,
			price = 2600L
		},
		new RimStyle
		{
			id = "white",
			name = "Track White",
			color = new Color(0.86f, 0.87f, 0.88f),
			metallic = 0.1f,
			smoothness = 0.6f,
			price = 1800L
		}
	};

	public static readonly (string name, float opacity, long price)[] Tints = new(string, float, long)[4]
	{
		("Factory", 0.5f, 0L),
		("Light Smoke", 0.66f, 600L),
		("Dark Smoke", 0.8f, 900L),
		("Limo Black", 0.93f, 1300L)
	};

	public static readonly GlowKit[] Glows = new GlowKit[8]
	{
		new GlowKit
		{
			id = "",
			name = "None",
			color = Color.black,
			price = 0L
		},
		new GlowKit
		{
			id = "cyan",
			name = "Ice Cyan",
			color = new Color(0.2f, 0.9f, 1f),
			price = 3500L
		},
		new GlowKit
		{
			id = "magenta",
			name = "Hot Magenta",
			color = new Color(1f, 0.15f, 0.7f),
			price = 3500L
		},
		new GlowKit
		{
			id = "violet",
			name = "Ultraviolet",
			color = new Color(0.55f, 0.2f, 1f),
			price = 3500L
		},
		new GlowKit
		{
			id = "lime",
			name = "Acid Lime",
			color = new Color(0.5f, 1f, 0.15f),
			price = 3500L
		},
		new GlowKit
		{
			id = "red",
			name = "Brake Red",
			color = new Color(1f, 0.1f, 0.08f),
			price = 3500L
		},
		new GlowKit
		{
			id = "amber",
			name = "Sodium Amber",
			color = new Color(1f, 0.6f, 0.1f),
			price = 3500L
		},
		new GlowKit
		{
			id = "white",
			name = "Xenon White",
			color = new Color(0.85f, 0.9f, 1f),
			price = 3500L
		}
	};

	public static readonly (string name, string what, string[] parts, long[] prices)[] Upgrades = new(string, string, string[], long[])[4]
	{
		("ENGINE", "More power: faster off the line.", new string[4] { "Stock", "Street Tune", "Sport Block", "Race Build" }, new long[4] { 0L, 6000L, 14000L, 30000L }),
		("TURBO", "Higher top speed.", new string[4] { "None", "Stage 1", "Stage 2", "Stage 3" }, new long[4] { 0L, 5000L, 12000L, 26000L }),
		("TIRES", "More grip in the corners.", new string[4] { "Stock", "Sport", "Semi-Slick", "Race Slick" }, new long[4] { 0L, 3000L, 7000L, 15000L }),
		("BRAKES", "Stops shorter.", new string[4] { "Stock", "Sport Pads", "Ceramic", "Carbon Race" }, new long[4] { 0L, 2500L, 6000L, 12000L })
	};

	public static float PowerMul(int level)
	{
		return 1f + 0.1f * (float)Mathf.Clamp(level, 0, 3);
	}

	public static float TopSpeedMul(int level)
	{
		return 1f + 0.06f * (float)Mathf.Clamp(level, 0, 3);
	}

	public static float GripMul(int level)
	{
		return 1f + 0.07f * (float)Mathf.Clamp(level, 0, 3);
	}

	public static float BrakeMul(int level)
	{
		return 1f + 0.15f * (float)Mathf.Clamp(level, 0, 3);
	}

	public static RimStyle Rim(string id)
	{
		if (!string.IsNullOrEmpty(id))
		{
			RimStyle[] rims = Rims;
			foreach (RimStyle rimStyle in rims)
			{
				if (rimStyle.id == id)
				{
					return rimStyle;
				}
			}
		}
		return Rims[0];
	}

	public static GlowKit Glow(string id)
	{
		if (!string.IsNullOrEmpty(id))
		{
			GlowKit[] glows = Glows;
			foreach (GlowKit glowKit in glows)
			{
				if (glowKit.id == id)
				{
					return glowKit;
				}
			}
		}
		return Glows[0];
	}

	public static int TintIndex(int tint)
	{
		return Mathf.Clamp(tint, 0, Tints.Length - 1);
	}

	public static int Level(OwnedCarData c, CarUpgrade u)
	{
		if (c == null)
		{
			return 0;
		}
		return u switch
		{
			CarUpgrade.Engine => c.engine, 
			CarUpgrade.Turbo => c.turbo, 
			CarUpgrade.Tires => c.tires, 
			_ => c.brakes, 
		};
	}

	public static void SetLevel(OwnedCarData c, CarUpgrade u, int level)
	{
		if (c != null)
		{
			level = Mathf.Clamp(level, 0, 3);
			switch (u)
			{
			case CarUpgrade.Engine:
				c.engine = level;
				break;
			case CarUpgrade.Turbo:
				c.turbo = level;
				break;
			case CarUpgrade.Tires:
				c.tires = level;
				break;
			default:
				c.brakes = level;
				break;
			}
		}
	}

	public static string StyleOf(OwnedCarData c)
	{
		if (c != null)
		{
			return c.rims + "|" + c.tint + "|" + c.underglow;
		}
		return "";
	}

	public static void ParseStyle(string style, out string rims, out int tint, out string glow)
	{
		rims = "";
		tint = 0;
		glow = "";
		if (!string.IsNullOrEmpty(style))
		{
			string[] array = style.Split('|');
			if (array.Length != 0)
			{
				rims = array[0];
			}
			if (array.Length > 1)
			{
				int.TryParse(array[1], out tint);
			}
			if (array.Length > 2)
			{
				glow = array[2];
			}
		}
	}

	public static void ApplyLook(CityVehicle v, CarPaint paint, string rims, int tint, string glow)
	{
		if (v == null)
		{
			return;
		}
		try
		{
			v.Restyle(paint?.Material, Rim(rims).Material, CityRuntimeMaterials.TintedGlass(Tints[TintIndex(tint)].opacity));
			CarUnderglow.Set(v.gameObject, v.Model, Glow(glow), v.gameObject.layer);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	public static void ApplyLook(CityVehicle v, OwnedCarData c)
	{
		if (c != null)
		{
			ApplyLook(v, c.Paint, c.rims, c.tint, c.underglow);
		}
	}

	public static void ApplyStyle(CityVehicle v, string paintId, string style)
	{
		ParseStyle(style, out var rims, out var tint, out var glow);
		ApplyLook(v, CarCatalog.Paint(paintId), rims, tint, glow);
	}
}
