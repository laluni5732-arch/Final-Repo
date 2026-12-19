using System;
using System.Collections.Generic;
using UnityEngine;

namespace Districts;

public static class CasinoArt
{
	private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

	private static Sprite _wheel;

	public static readonly int[] WheelOrder = new int[37]
	{
		0, 32, 15, 19, 4, 21, 2, 25, 17, 34,
		6, 27, 13, 36, 11, 30, 8, 23, 10, 5,
		24, 16, 33, 1, 20, 14, 31, 9, 22, 18,
		29, 7, 28, 12, 35, 3, 26
	};

	private static readonly HashSet<int> Reds = new HashSet<int>
	{
		1, 3, 5, 7, 9, 12, 14, 16, 18, 19,
		21, 23, 25, 27, 30, 32, 34, 36
	};

	public static readonly Color RouletteRed = new Color(0.78f, 0.08f, 0.12f);

	public static readonly Color RouletteBlack = new Color(0.06f, 0.06f, 0.07f);

	public static readonly Color RouletteGreen = new Color(0.05f, 0.55f, 0.25f);

	public static Sprite Disc => Make("Disc", (Vector2 p) => Circle(p, Vector2.zero, 0.9f));

	public static Sprite Ring => Make("Ring", (Vector2 p) => Mathf.Abs(Circle(p, Vector2.zero, 0.8f)) - 0.1f);

	public static Sprite Hearts => Make("Heart", Heart);

	public static Sprite Diamonds => Make("Diamond", (Vector2 p) => Poly(p, new Vector2(0f, 0.9f), new Vector2(0.62f, 0f), new Vector2(0f, -0.9f), new Vector2(-0.62f, 0f)));

	public static Sprite Spades => Make("Spade", (Vector2 p) => Mathf.Min(Heart(new Vector2(p.x, 0f - p.y + 0.16f) * 1.08f) / 1.08f, Poly(p, new Vector2(-0.32f, -0.86f), new Vector2(0f, -0.2f), new Vector2(0.32f, -0.86f))));

	public static Sprite Clubs => Make("Club", (Vector2 p) => Mathf.Min(Mathf.Min(Circle(p, new Vector2(0f, 0.38f), 0.32f), Circle(p, new Vector2(-0.36f, -0.06f), 0.32f)), Mathf.Min(Circle(p, new Vector2(0.36f, -0.06f), 0.32f), Poly(p, new Vector2(-0.3f, -0.86f), new Vector2(0f, 0.05f), new Vector2(0.3f, -0.86f)))));

	public static Sprite Cherries => Make("Cherries", (Vector2 p) => Mathf.Min(Circle(p, new Vector2(-0.36f, -0.4f), 0.33f), Circle(p, new Vector2(0.34f, -0.48f), 0.31f)));

	public static Sprite CherryStem => Make("Cherry Stem", (Vector2 p) => Mathf.Min(Mathf.Min(Segment(p, new Vector2(-0.33f, -0.1f), new Vector2(0.1f, 0.72f), 0.05f), Segment(p, new Vector2(0.33f, -0.2f), new Vector2(0.1f, 0.72f), 0.05f)), Ellipse(p, new Vector2(0.36f, 0.66f), 0.3f, 0.13f)));

	public static Sprite Lemon => Make("Lemon", (Vector2 p) => Mathf.Min(Ellipse(p, Vector2.zero, 0.74f, 0.52f), Mathf.Min(Circle(p, new Vector2(-0.76f, 0.02f), 0.11f), Circle(p, new Vector2(0.76f, 0.02f), 0.11f))));

	public static Sprite Bell => Make("Bell", delegate(Vector2 p)
	{
		float a = Mathf.Max(Circle(p, new Vector2(0f, 0.12f), 0.5f), 0f - (p.y - 0.12f));
		float b = Poly(p, new Vector2(-0.5f, 0.14f), new Vector2(0.5f, 0.14f), new Vector2(0.74f, -0.46f), new Vector2(-0.74f, -0.46f));
		float a2 = Circle(p, new Vector2(0f, 0.72f), 0.13f);
		float b2 = Circle(p, new Vector2(0f, -0.62f), 0.15f);
		return Mathf.Min(Mathf.Min(a, b), Mathf.Min(a2, b2));
	});

	public static Sprite Gem => Make("Gem", (Vector2 p) => Poly(p, new Vector2(-0.8f, 0.22f), new Vector2(-0.42f, 0.66f), new Vector2(0.42f, 0.66f), new Vector2(0.8f, 0.22f), new Vector2(0f, -0.82f)));

	public static Sprite Wheel
	{
		get
		{
			if (_wheel != null)
			{
				return _wheel;
			}
			Texture2D texture2D = new Texture2D(512, 512, TextureFormat.RGBA32, mipChain: true)
			{
				name = "Roulette Wheel",
				hideFlags = HideFlags.DontSave,
				wrapMode = TextureWrapMode.Clamp
			};
			Color32[] array = new Color32[262144];
			float num = 9.72973f;
			Color color = new Color(0.95f, 0.75f, 0.32f);
			Color color2 = new Color(0.32f, 0.16f, 0.07f);
			Color color3 = new Color(0.16f, 0.07f, 0.03f);
			for (int i = 0; i < 512; i++)
			{
				for (int j = 0; j < 512; j++)
				{
					Vector2 vector = new Vector2(((float)j + 0.5f) / 512f * 2f - 1f, ((float)i + 0.5f) / 512f * 2f - 1f);
					float magnitude = vector.magnitude;
					float num2 = Mathf.Atan2(vector.x, vector.y) * 57.29578f;
					if (num2 < 0f)
					{
						num2 += 360f;
					}
					float num3 = 1f;
					Color color4;
					if (magnitude > 0.995f)
					{
						color4 = Color.clear;
					}
					else if (magnitude > 0.94f)
					{
						color4 = Color.Lerp(color3, color2, (magnitude - 0.94f) / 0.06f);
					}
					else if (magnitude > 0.925f || (magnitude > 0.6f && magnitude < 0.615f))
					{
						color4 = color;
					}
					else if (magnitude > 0.6f)
					{
						float num4 = num2 + num * 0.5f;
						int num5 = Mathf.FloorToInt(num4 / num) % 37;
						float num6 = num4 - Mathf.Floor(num4 / num) * num;
						color4 = NumberColor(WheelOrder[num5]);
						if (num6 < 0.55f || num6 > num - 0.55f)
						{
							color4 = color;
						}
						if (magnitude < 0.7f)
						{
							color4 = Color.Lerp(color4, Color.black, 0.35f);
						}
					}
					else if (magnitude > 0.3f)
					{
						float num7 = Mathf.Sin(num2 * (MathF.PI / 180f) * 8f) * 0.5f + 0.5f;
						color4 = Color.Lerp(color2, color3, num7 * 0.5f + (0.6f - magnitude));
					}
					else
					{
						float num8 = Mathf.Abs(Mathf.Sin(num2 * (MathF.PI / 180f) * 2f));
						color4 = Color.Lerp(color, color * 0.55f, num8 * (magnitude / 0.3f));
						color4.a = 1f;
					}
					if (magnitude > 0.99f)
					{
						num3 = Mathf.Clamp01((0.995f - magnitude) / 0.005f);
					}
					color4.a *= num3;
					array[i * 512 + j] = color4;
				}
			}
			texture2D.SetPixels32(array);
			texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
			_wheel = Sprite.Create(texture2D, new Rect(0f, 0f, 512f, 512f), new Vector2(0.5f, 0.5f), 100f);
			_wheel.hideFlags = HideFlags.DontSave;
			return _wheel;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Cache.Clear();
		_wheel = null;
	}

	public static bool IsRed(int n)
	{
		return Reds.Contains(n);
	}

	public static Color NumberColor(int n)
	{
		if (n != 0)
		{
			if (!IsRed(n))
			{
				return RouletteBlack;
			}
			return RouletteRed;
		}
		return RouletteGreen;
	}

	private static float Circle(Vector2 p, Vector2 c, float r)
	{
		return (p - c).magnitude - r;
	}

	private static float Ellipse(Vector2 p, Vector2 c, float a, float b)
	{
		Vector2 vector = p - c;
		return (new Vector2(vector.x / a, vector.y / b).magnitude - 1f) * Mathf.Min(a, b);
	}

	private static float Poly(Vector2 p, params Vector2[] v)
	{
		float num = float.MinValue;
		for (int i = 0; i < v.Length; i++)
		{
			Vector2 vector = v[i];
			Vector2 normalized = (v[(i + 1) % v.Length] - vector).normalized;
			num = Mathf.Max(num, Vector2.Dot(rhs: new Vector2(0f - normalized.y, normalized.x), lhs: p - vector));
		}
		return num;
	}

	private static float Segment(Vector2 p, Vector2 a, Vector2 b, float r)
	{
		Vector2 vector = p - a;
		Vector2 vector2 = b - a;
		float num = Mathf.Clamp01(Vector2.Dot(vector, vector2) / Vector2.Dot(vector2, vector2));
		return (vector - vector2 * num).magnitude - r;
	}

	private static float Heart(Vector2 p)
	{
		return Mathf.Min(Mathf.Min(Circle(p, new Vector2(-0.33f, 0.24f), 0.42f), Circle(p, new Vector2(0.33f, 0.24f), 0.42f)), Poly(p, new Vector2(-0.73f, 0.12f), new Vector2(0.73f, 0.12f), new Vector2(0f, -0.86f)));
	}

	private static Sprite Make(string key, Func<Vector2, float> sdf, int size = 96)
	{
		if (Cache.TryGetValue(key, out var value) && value != null)
		{
			return value;
		}
		Texture2D texture2D = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
		{
			name = "Casino " + key,
			hideFlags = HideFlags.DontSave,
			wrapMode = TextureWrapMode.Clamp
		};
		Color32[] array = new Color32[size * size];
		float num = 2.2f / (float)size;
		for (int i = 0; i < size; i++)
		{
			for (int j = 0; j < size; j++)
			{
				Vector2 arg = new Vector2(((float)j + 0.5f) / (float)size * 2f - 1f, ((float)i + 0.5f) / (float)size * 2f - 1f);
				float num2 = Mathf.Clamp01(0.5f - sdf(arg) / num);
				array[i * size + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(num2 * 255f));
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
		value = Sprite.Create(texture2D, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
		value.name = key;
		value.hideFlags = HideFlags.DontSave;
		Cache[key] = value;
		return value;
	}

	public static Sprite Suit(int suit)
	{
		return suit switch
		{
			0 => Spades, 
			1 => Hearts, 
			2 => Diamonds, 
			_ => Clubs, 
		};
	}

	public static bool SuitIsRed(int suit)
	{
		if (suit != 1)
		{
			return suit == 2;
		}
		return true;
	}
}
