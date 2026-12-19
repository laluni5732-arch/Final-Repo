using System;
using System.Collections.Generic;
using GameHUD;
using UnityEngine;

namespace Devices;

public static class AppIcons
{
	private sealed class Canvas
	{
		public readonly Color[] Px = new Color[16384];

		public void Fill(Func<Vector2, float> sdf, Func<Vector2, Color> color)
		{
			for (int i = 0; i < 128; i++)
			{
				for (int j = 0; j < 128; j++)
				{
					Vector2 arg = V((float)j + 0.5f, (float)i + 0.5f);
					float num = Mathf.Clamp01(0.5f - sdf(arg));
					if (!(num <= 0f))
					{
						Color color2 = color(arg);
						num *= color2.a;
						int num2 = i * 128 + j;
						Color color3 = Px[num2];
						float num3 = num + color3.a * (1f - num);
						if (!(num3 <= 0f))
						{
							float num4 = color3.a * (1f - num);
							Px[num2] = new Color((color2.r * num + color3.r * num4) / num3, (color2.g * num + color3.g * num4) / num3, (color2.b * num + color3.b * num4) / num3, num3);
						}
					}
				}
			}
		}

		public void Fill(Func<Vector2, float> sdf, Color c)
		{
			Fill(sdf, (Vector2 _) => c);
		}
	}

	private const int N = 128;

	private static readonly Dictionary<(AppGlyph, Color), Sprite> Cache = new Dictionary<(AppGlyph, Color), Sprite>();

	public static Sprite Get(DeviceApp app)
	{
		if (!(app.CustomIcon != null))
		{
			return Get(app.Glyph, app.AccentColor);
		}
		return app.CustomIcon;
	}

	public static Sprite Get(AppGlyph glyph, Color tint)
	{
		if (Cache.TryGetValue((glyph, tint), out var value) && value != null)
		{
			return value;
		}
		value = Paint(glyph, tint);
		Cache[(glyph, tint)] = value;
		return value;
	}

	private static Vector2 V(float x, float y)
	{
		return new Vector2(x, y);
	}

	private static float Tri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
	{
		if ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) < 0f)
		{
			Vector2 vector = b;
			b = c;
			c = vector;
		}
		return Mathf.Max(Edge(a, b), Mathf.Max(Edge(b, c), Edge(c, a)));
		float Edge(Vector2 e0, Vector2 e1)
		{
			Vector2 vector2 = e1 - e0;
			return Vector2.Dot(p - e0, new Vector2(vector2.y, 0f - vector2.x).normalized);
		}
	}

	private static float Star(Vector2 p, Vector2 c, float outer, float inner)
	{
		float num = float.MaxValue;
		for (int i = 0; i < 5; i++)
		{
			float num2 = (90f + 72f * (float)i) * (MathF.PI / 180f);
			float f = num2 + MathF.PI / 5f;
			float f2 = num2 - MathF.PI / 5f;
			Vector2 a = c + V(Mathf.Cos(num2), Mathf.Sin(num2)) * outer;
			Vector2 b = c + V(Mathf.Cos(f), Mathf.Sin(f)) * inner;
			Vector2 c2 = c + V(Mathf.Cos(f2), Mathf.Sin(f2)) * inner;
			num = Mathf.Min(num, Mathf.Min(Tri(p, a, b, c2), Tri(p, c, b, c2)));
		}
		return num;
	}

	private static Sprite Paint(AppGlyph glyph, Color tint)
	{
		Canvas canvas = new Canvas();
		Color top = Color.Lerp(tint, Color.white, 0.18f);
		Color bottom = Color.Lerp(tint, Color.black, 0.45f);
		canvas.Fill((Vector2 p) => SDF.Box(p, V(64f, 64f), V(60f, 60f), 0f, 26f), (Vector2 p) => Color.Lerp(bottom, top, p.y / 128f));
		canvas.Fill((Vector2 p) => Mathf.Max(SDF.Box(p, V(64f, 64f), V(60f, 60f), 0f, 26f), 0f - (p.y - 92f)), new Color(1f, 1f, 1f, 0.08f));
		Color c = new Color(0.97f, 0.99f, 1f);
		Color c2 = Color.Lerp(tint, Color.black, 0.65f);
		switch (glyph)
		{
		case AppGlyph.Target:
			canvas.Fill((Vector2 p) => SDF.Ring(p, V(64f, 64f), 34f, 4f), c);
			canvas.Fill((Vector2 p) => SDF.Ring(p, V(64f, 64f), 17f, 3f), c);
			canvas.Fill((Vector2 p) => SDF.Box(p, V(64f, 104f), V(3f, 10f)), c);
			canvas.Fill((Vector2 p) => SDF.Box(p, V(64f, 24f), V(3f, 10f)), c);
			canvas.Fill((Vector2 p) => SDF.Box(p, V(24f, 64f), V(10f, 3f)), c);
			canvas.Fill((Vector2 p) => SDF.Box(p, V(104f, 64f), V(10f, 3f)), c);
			canvas.Fill((Vector2 p) => SDF.Circle(p, V(64f, 64f), 5f), c);
			break;
		case AppGlyph.Bank:
		{
			canvas.Fill((Vector2 p) => SDF.Box(p, V(64f, 30f), V(40f, 5f), 0f, 1f), c);
			for (int num4 = 0; num4 < 4; num4++)
			{
				float x3 = 37 + num4 * 18;
				canvas.Fill((Vector2 p) => SDF.Box(p, V(x3, 55f), V(5f, 20f), 0f, 1f), c);
			}
			canvas.Fill((Vector2 p) => SDF.Box(p, V(64f, 79f), V(40f, 4f)), c);
			canvas.Fill((Vector2 p) => Tri(p, V(20f, 85f), V(108f, 85f), V(64f, 108f)), c);
			break;
		}
		case AppGlyph.Notes:
		{
			canvas.Fill((Vector2 p) => SDF.Box(p, V(64f, 64f), V(32f, 42f), 0f, 5f), c);
			for (int i = 0; i < 4; i++)
			{
				float y2 = 84 - i * 14;
				canvas.Fill((Vector2 p) => SDF.Box(p, V((i == 3) ? 56 : 64, y2), V((i == 3) ? 14 : 22, 2.6f), 0f, 1.3f), c2);
			}
			break;
		}
		case AppGlyph.Radar:
			canvas.Fill((Vector2 p) => SDF.Ring(p, V(64f, 64f), 40f, 3f), c);
			canvas.Fill((Vector2 p) => SDF.Ring(p, V(64f, 64f), 24f, 2.2f), c.Alpha(0.8f));
			canvas.Fill((Vector2 p) => Mathf.Max(SDF.Circle(p, V(64f, 64f), 40f), Tri(p, V(64f, 64f), V(108f, 96f), V(110f, 64f))), c.Alpha(0.45f));
			canvas.Fill((Vector2 p) => SDF.Circle(p, V(86f, 82f), 5f), new Color(1f, 0.3f, 0.35f));
			canvas.Fill((Vector2 p) => SDF.Circle(p, V(64f, 64f), 4f), c);
			break;
		case AppGlyph.Mail:
			canvas.Fill((Vector2 p) => SDF.Box(p, V(64f, 62f), V(40f, 28f), 0f, 5f), c);
			canvas.Fill((Vector2 p) => SDF.Capsule(p, V(30f, 86f), V(64f, 60f), 2.6f), c2);
			canvas.Fill((Vector2 p) => SDF.Capsule(p, V(64f, 60f), V(98f, 86f), 2.6f), c2);
			break;
		case AppGlyph.Gear:
			canvas.Fill(delegate(Vector2 p)
			{
				float a = SDF.Circle(p, V(64f, 64f), 30f);
				for (int j = 0; j < 8; j++)
				{
					float num6 = (float)j * 45f;
					a = SDF.Union(a, SDF.Box(p, V(64f, 64f) + SDF.Rotate(V(0f, 36f), num6), V(8f, 8f), num6, 2f));
				}
				return SDF.Subtract(a, SDF.Circle(p, V(64f, 64f), 12f));
			}, c);
			break;
		case AppGlyph.Map:
			canvas.Fill((Vector2 p) => SDF.Box(p, V(64f, 64f), V(40f, 34f), 0f, 3f), c);
			canvas.Fill((Vector2 p) => SDF.Box(p, V(51f, 64f), V(1.6f, 34f)), c2);
			canvas.Fill((Vector2 p) => SDF.Box(p, V(77f, 64f), V(1.6f, 34f)), c2);
			canvas.Fill((Vector2 p) => SDF.Circle(p, V(64f, 70f), 9f), new Color(1f, 0.3f, 0.35f));
			canvas.Fill((Vector2 p) => Tri(p, V(56f, 66f), V(72f, 66f), V(64f, 50f)), new Color(1f, 0.3f, 0.35f));
			break;
		case AppGlyph.Chat:
		{
			canvas.Fill((Vector2 p) => SDF.Box(p, V(64f, 70f), V(40f, 26f), 0f, 12f), c);
			canvas.Fill((Vector2 p) => Tri(p, V(40f, 50f), V(58f, 50f), V(36f, 32f)), c);
			for (int num3 = 0; num3 < 3; num3++)
			{
				float x2 = 48 + num3 * 16;
				canvas.Fill((Vector2 p) => SDF.Circle(p, V(x2, 70f), 5f), c2);
			}
			break;
		}
		case AppGlyph.Shop:
			canvas.Fill((Vector2 p) => SDF.Box(p, V(64f, 54f), V(36f, 30f), 0f, 5f), c);
			canvas.Fill((Vector2 p) => SDF.Intersect(SDF.Ring(p, V(64f, 84f), 16f, 3.5f), 84f - p.y), c);
			break;
		case AppGlyph.Shield:
			canvas.Fill((Vector2 p) => SDF.Union(SDF.Box(p, V(64f, 82f), V(34f, 22f), 0f, 6f), Tri(p, V(30f, 74f), V(98f, 74f), V(64f, 18f))), c);
			canvas.Fill((Vector2 p) => Star(p, V(64f, 70f), 21f, 9f), c2);
			canvas.Fill((Vector2 p) => SDF.Box(p, V(64f, 100f), V(22f, 2.2f), 0f, 1f), c2.Alpha(0.7f));
			break;
		case AppGlyph.Phone:
		{
			canvas.Fill((Vector2 p) => SDF.Intersect(SDF.Ring(p, V(76f, 52f), 40f, 7f), SDF.Box(p, V(46f, 52f), V(32f, 40f))), c);
			canvas.Fill((Vector2 p) => SDF.Box(p, V(55f, 91f), V(13f, 8f), -38f, 5f), c);
			canvas.Fill((Vector2 p) => SDF.Box(p, V(55f, 13f) + V(0f, 8f), V(13f, 8f), 38f, 5f), c);
			for (int num5 = 0; num5 < 3; num5++)
			{
				float r = 12 + num5 * 9;
				canvas.Fill((Vector2 p) => SDF.Intersect(SDF.Ring(p, V(70f, 70f), r, 2.2f), SDF.Box(p, V(90f, 90f), V(20f, 20f))), c.Alpha(0.85f));
			}
			break;
		}
		case AppGlyph.Medical:
			canvas.Fill((Vector2 p) => SDF.Union(SDF.Box(p, V(64f, 64f), V(12f, 36f), 0f, 3f), SDF.Box(p, V(64f, 64f), V(36f, 12f), 0f, 3f)), c);
			break;
		case AppGlyph.Car:
			canvas.Fill((Vector2 p) => SDF.Box(p, V(64f, 56f), V(42f, 13f), 0f, 6f), c);
			canvas.Fill((Vector2 p) => SDF.Box(p, V(62f, 76f), V(25f, 12f), 0f, 7f), c);
			canvas.Fill((Vector2 p) => SDF.Box(p, V(62f, 76f), V(19f, 6f), 0f, 3f), c2);
			canvas.Fill((Vector2 p) => SDF.Circle(p, V(40f, 42f), 10f), c2);
			canvas.Fill((Vector2 p) => SDF.Circle(p, V(88f, 42f), 10f), c2);
			canvas.Fill((Vector2 p) => SDF.Circle(p, V(40f, 42f), 5f), c);
			canvas.Fill((Vector2 p) => SDF.Circle(p, V(88f, 42f), 5f), c);
			break;
		case AppGlyph.Music:
			canvas.Fill((Vector2 p) => SDF.Circle(p, V(48f, 38f), 13f), c);
			canvas.Fill((Vector2 p) => SDF.Circle(p, V(88f, 48f), 13f), c);
			canvas.Fill((Vector2 p) => SDF.Box(p, V(58f, 68f), V(3.5f, 30f)), c);
			canvas.Fill((Vector2 p) => SDF.Box(p, V(98f, 78f), V(3.5f, 30f)), c);
			canvas.Fill((Vector2 p) => SDF.Box(p, V(78f, 99f), V(23f, 6f), -14f), c);
			break;
		case AppGlyph.Camera:
			canvas.Fill((Vector2 p) => SDF.Box(p, V(64f, 58f), V(42f, 28f), 0f, 7f), c);
			canvas.Fill((Vector2 p) => SDF.Box(p, V(50f, 90f), V(12f, 6f), 0f, 2f), c);
			canvas.Fill((Vector2 p) => SDF.Circle(p, V(64f, 57f), 17f), c2);
			canvas.Fill((Vector2 p) => SDF.Ring(p, V(64f, 57f), 10f, 2.5f), c.Alpha(0.85f));
			break;
		default:
		{
			for (int num = 0; num < 3; num++)
			{
				for (int num2 = 0; num2 < 3; num2++)
				{
					float x = 40 + num * 24;
					float y = 40 + num2 * 24;
					canvas.Fill((Vector2 p) => SDF.Box(p, V(x, y), V(8f, 8f), 0f, 3f), c);
				}
			}
			break;
		}
		}
		Texture2D texture2D = new Texture2D(128, 128, TextureFormat.RGBA32, mipChain: true)
		{
			name = "AppIcon_" + glyph,
			wrapMode = TextureWrapMode.Clamp,
			filterMode = FilterMode.Trilinear,
			hideFlags = HideFlags.DontSave
		};
		texture2D.SetPixels(canvas.Px);
		texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
		Sprite sprite = Sprite.Create(texture2D, new Rect(0f, 0f, 128f, 128f), new Vector2(0.5f, 0.5f), 100f);
		sprite.name = texture2D.name;
		sprite.hideFlags = HideFlags.DontSave;
		return sprite;
	}
}
