using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameHUD;

public static class ItemIcons
{
	private sealed class Painter
	{
		public readonly Color[] Px = new Color[9216];

		private static readonly Color Ink = new Color(0.02f, 0.03f, 0.05f, 1f);

		public void Draw(Func<Vector2, float> sdf, Color fill, float outline = 2.2f, float shade = 0.28f)
		{
			for (int i = 0; i < 96; i++)
			{
				float num = 1f + shade * ((float)i / 96f - 0.5f) * 2f;
				Color src = new Color(fill.r * num, fill.g * num, fill.b * num, fill.a);
				for (int j = 0; j < 96; j++)
				{
					float num2 = sdf(new Vector2((float)j + 0.5f, (float)i + 0.5f));
					float num3 = ((outline > 0f) ? Mathf.Clamp01(0.5f - (num2 - outline)) : 0f);
					float num4 = Mathf.Clamp01(0.5f - num2);
					if (!(num3 <= 0f) || !(num4 <= 0f))
					{
						int num5 = i * 96 + j;
						Color color = Px[num5];
						if (num3 > 0f)
						{
							color = Over(color, Ink, num3);
						}
						if (num4 > 0f)
						{
							color = Over(color, src, num4 * src.a);
						}
						Px[num5] = color;
					}
				}
			}
		}

		private static Color Over(Color dst, Color src, float a)
		{
			float num = a + dst.a * (1f - a);
			if (num <= 0f)
			{
				return Color.clear;
			}
			float num2 = dst.a * (1f - a);
			return new Color((src.r * a + dst.r * num2) / num, (src.g * a + dst.g * num2) / num, (src.b * a + dst.b * num2) / num, num);
		}
	}

	private const int N = 96;

	private static readonly Dictionary<(ItemIconShape, Color), Sprite> Cache = new Dictionary<(ItemIconShape, Color), Sprite>();

	private static readonly Color Dark = new Color(0.17f, 0.19f, 0.23f);

	private static readonly Color Mid = new Color(0.36f, 0.39f, 0.45f);

	private static readonly Color Light = new Color(0.66f, 0.7f, 0.76f);

	private static readonly Color Brass = new Color(0.86f, 0.66f, 0.3f);

	private static readonly Color Copper = new Color(0.78f, 0.46f, 0.3f);

	public static Sprite Get(ItemDefinition def)
	{
		if (!(def == null))
		{
			return Get(def.iconShape, def.iconTint);
		}
		return null;
	}

	public static Sprite Get(ItemIconShape shape, Color tint)
	{
		if (Cache.TryGetValue((shape, tint), out var value) && value != null)
		{
			return value;
		}
		value = Paint(shape, tint);
		Cache[(shape, tint)] = value;
		return value;
	}

	private static Vector2 V(float x, float y)
	{
		return new Vector2(x, y);
	}

	private static Sprite Paint(ItemIconShape shape, Color tint)
	{
		Painter painter = new Painter();
		Color fill = Color.Lerp(tint, Color.black, 0.35f);
		switch (shape)
		{
		case ItemIconShape.Pistol:
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(34f, 33f), V(8.5f, 16f), 16f, 3f), Dark);
			painter.Draw((Vector2 p3) => SDF.Intersect(SDF.Ring(p3, V(50f, 46f), 8f, 2f), p3.y - 47f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(50f, 52f), V(25f, 6f), 0f, 2f), Mid);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(54f, 62f), V(31f, 9f), 0f, 3f), Light);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(52f, 62f), V(24f, 2f), 0f, 1f), tint, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(86f, 62f), V(2.5f, 5f)), Dark, 1.5f);
			break;
		case ItemIconShape.SMG:
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(15f, 57f), V(10f, 7f), 0f, 2f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(54f, 33f), V(6f, 15f), -8f, 2f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(32f, 39f), V(6f, 11f), 15f, 2f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(80f, 59f), V(10f, 3.5f)), Mid);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(47f, 58f), V(24f, 11f), 0f, 3f), Light);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(47f, 71f), V(17f, 2.5f)), Dark, 1.5f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(47f, 57f), V(18f, 2.2f), 0f, 1f), tint, 0f, 0f);
			break;
		case ItemIconShape.Shotgun:
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(14f, 50f), V(11f, 8f), 8f, 3f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(30f, 41f), V(5f, 9f), 15f, 2f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(66f, 62f), V(27f, 4.2f), 0f, 1.5f), Light);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(64f, 52f), V(23f, 4f), 0f, 1.5f), Mid);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(36f, 56f), V(14f, 10f), 0f, 2.5f), Mid);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(62f, 52f), V(10f, 6.5f), 0f, 2.5f), fill);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(36f, 58f), V(9f, 1.8f), 0f, 1f), tint, 0f, 0f);
			break;
		case ItemIconShape.Blade:
			painter.Draw((Vector2 p3) => SDF.Capsule(p3, V(36f, 36f), V(82f, 82f), 5.5f), Light, 2.2f, 0.4f);
			painter.Draw((Vector2 p3) => SDF.Capsule(p3, V(39f, 39f), V(80f, 80f), 1.6f), tint, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(31f, 31f), V(13f, 3.5f), -45f, 1.5f), fill);
			painter.Draw((Vector2 p3) => SDF.Capsule(p3, V(14f, 14f), V(27f, 27f), 5f), Dark);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(12f, 12f), 4.5f), tint, 1.8f);
			break;
		case ItemIconShape.Medkit:
			painter.Draw((Vector2 p3) => SDF.Intersect(SDF.Ring(p3, V(48f, 68f), 11f, 3f), 66f - p3.y), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 44f), V(34f, 24f), 0f, 7f), new Color(0.9f, 0.92f, 0.95f));
			painter.Draw((Vector2 p3) => SDF.Union(SDF.Box(p3, V(48f, 44f), V(5.5f, 15f), 0f, 1.5f), SDF.Box(p3, V(48f, 44f), V(15f, 5.5f), 0f, 1.5f)), tint, 0f, 0.1f);
			break;
		case ItemIconShape.Stim:
			painter.Draw((Vector2 p3) => SDF.Capsule(p3, V(68f, 68f), V(86f, 86f), 1.5f), Light, 1.4f);
			painter.Draw((Vector2 p3) => SDF.Capsule(p3, V(14f, 14f), V(24f, 24f), 6f), Dark);
			painter.Draw((Vector2 p3) => SDF.Capsule(p3, V(26f, 26f), V(62f, 62f), 11f), new Color(0.75f, 0.85f, 0.95f, 0.95f), 2.2f, 0.4f);
			painter.Draw((Vector2 p3) => SDF.Capsule(p3, V(31f, 31f), V(57f, 57f), 6.5f), tint, 0f, 0.3f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(65f, 65f), V(12f, 4f), -45f, 1.5f), Dark);
			break;
		case ItemIconShape.Rounds:
		{
			for (int num11 = 0; num11 < 3; num11++)
			{
				float x9 = 30 + num11 * 18;
				painter.Draw((Vector2 p3) => SDF.Capsule(p3, V(x9, 52f), V(x9, 64f), 6.5f), Copper);
				painter.Draw((Vector2 p3) => SDF.Box(p3, V(x9, 37f), V(7f, 17f), 0f, 1.5f), Brass);
				painter.Draw((Vector2 p3) => SDF.Box(p3, V(x9, 21f), V(8f, 2.5f), 0f, 1f), Color.Lerp(Brass, Color.black, 0.3f), 1.5f);
				painter.Draw((Vector2 p3) => SDF.Box(p3, V(x9, 42f), V(7f, 1.6f)), tint, 0f, 0f);
			}
			break;
		}
		case ItemIconShape.Shells:
		{
			for (int num12 = 0; num12 < 3; num12++)
			{
				float x10 = 26 + num12 * 22;
				painter.Draw((Vector2 p3) => SDF.Box(p3, V(x10, 54f), V(9f, 24f), 0f, 2.5f), tint);
				painter.Draw((Vector2 p3) => SDF.Box(p3, V(x10, 25f), V(10f, 7f), 0f, 1.5f), Brass);
				painter.Draw((Vector2 p3) => SDF.Box(p3, V(x10, 76f), V(6f, 1.2f)), fill, 0f, 0f);
			}
			break;
		}
		case ItemIconShape.Backpack:
		{
			Color fill6 = Color.Lerp(tint, Color.black, 0.45f);
			painter.Draw((Vector2 p3) => SDF.Intersect(SDF.Ring(p3, V(48f, 80f), 8f, 2.5f), 78f - p3.y), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(20f, 40f), V(6f, 14f), 0f, 3f), fill6);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(76f, 40f), V(6f, 14f), 0f, 3f), fill6);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 46f), V(28f, 32f), 0f, 12f), Color.Lerp(tint, Color.black, 0.15f));
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 66f), V(28f, 12f), 0f, 10f), fill);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 30f), V(18f, 12f), 0f, 5f), fill6);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 56f), V(4f, 5f), 0f, 1f), Light, 1.5f);
			break;
		}
		case ItemIconShape.Shard:
			painter.Draw((Vector2 p3) => SDF.Intersect(SDF.Box(p3, V(48f, 48f), V(18f, 34f)), SDF.Box(p3, V(48f, 48f), V(30f, 30f), 45f)), tint, 2.2f, 0.45f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 48f), V(3f, 20f), 0f, 1.5f), Color.Lerp(tint, Color.white, 0.6f), 0f, 0f);
			break;
		case ItemIconShape.Gear:
			painter.Draw(delegate(Vector2 p3)
			{
				float a = SDF.Circle(p3, V(48f, 48f), 24f);
				for (int j = 0; j < 8; j++)
				{
					float num14 = (float)j * 45f;
					Vector2 vector = SDF.Rotate(V(0f, 28f), num14);
					a = SDF.Union(a, SDF.Box(p3, V(48f, 48f) + vector, V(6f, 6f), num14, 1.5f));
				}
				return SDF.Subtract(a, SDF.Circle(p3, V(48f, 48f), 9f));
			}, Mid, 2.2f, 0.35f);
			painter.Draw((Vector2 p3) => SDF.Ring(p3, V(48f, 48f), 15f, 1.6f), tint, 0f, 0f);
			break;
		case ItemIconShape.Tablet:
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 48f), V(40f, 28f), 0f, 6f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(50f, 48f), V(32f, 21f), 0f, 2.5f), Color.Lerp(tint, Color.black, 0.62f), 0f, 0.5f);
			painter.Draw((Vector2 p3) => SDF.Ring(p3, V(58f, 48f), 9f, 1.6f), tint, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(58f, 48f), 2.4f), Color.Lerp(tint, Color.white, 0.5f), 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(33f, 58f), V(9f, 1.8f), 0f, 0.8f), tint, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(31f, 51f), V(7f, 1.8f), 0f, 0.8f), Color.Lerp(tint, Color.black, 0.2f), 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(32f, 44f), V(8f, 1.8f), 0f, 0.8f), Color.Lerp(tint, Color.black, 0.2f), 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(13f, 48f), 2f), Mid, 0f, 0f);
			break;
		case ItemIconShape.Tag:
			painter.Draw((Vector2 p3) => SDF.Ring(p3, V(48f, 81f), 7f, 2f), Light, 1.6f);
			painter.Draw((Vector2 p3) => SDF.Subtract(SDF.Box(p3, V(48f, 44f), V(22f, 30f), 0f, 10f), SDF.Circle(p3, V(48f, 66f), 4f)), Mid, 2.2f, 0.4f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 38f), V(14f, 13f), 0f, 3f), fill);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 44f), V(9f, 1.4f)), tint, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 38f), V(9f, 1.4f)), tint, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 32f), V(9f, 1.4f)), tint, 0f, 0f);
			break;
		case ItemIconShape.Rifle:
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(11f, 53f), V(8f, 9f), 0f, 2.5f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(22f, 57f), V(6f, 2.5f)), Mid);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(31f, 41f), V(4.5f, 9f), 14f, 2f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(46f, 38f), V(4.5f, 11f), -8f, 1.5f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(40f, 55f), V(13f, 7f), 0f, 2f), Light);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(66f, 56f), V(14f, 5.5f), 0f, 2f), Mid);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(66f, 56f), V(10f, 1.4f)), tint, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(87f, 56f), V(7f, 1.8f)), Dark, 1.5f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(54f, 63.5f), V(26f, 1.6f)), Dark, 1.2f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(42f, 69f), V(5.5f, 4.5f), 0f, 1.5f), Dark);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(42f, 69.5f), 1.6f), new Color(1f, 0.2f, 0.15f), 0f, 0f);
			break;
		case ItemIconShape.Marksman:
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(9f, 52f), V(7f, 9f), 0f, 2.5f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(12f, 62f), V(5f, 2.5f), 0f, 1f), fill);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(26f, 40f), V(4f, 8f), 14f, 2f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(39f, 43f), V(4.5f, 6f), 0f, 1.5f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(33f, 53f), V(13f, 6.5f), 0f, 2f), Light);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(57f, 54f), V(12f, 5f), 0f, 2f), Mid);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(76f, 54f), V(8f, 1.6f)), Dark, 1.5f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(88f, 54f), V(6f, 3.6f), 0f, 1.2f), Mid);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(88f, 54f), V(1f, 3.6f)), tint, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(33f, 62.5f), V(4f, 3f)), Dark, 1f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(51f, 62.5f), V(4f, 3f)), Dark, 1f);
			painter.Draw((Vector2 p3) => SDF.Capsule(p3, V(28f, 68f), V(56f, 68f), 3.6f), Light, 2f, 0.4f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(60f, 68f), V(5f, 5.6f), 0f, 1.5f), Light);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(23f, 68f), V(4f, 5f), 0f, 1.5f), Mid);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(42f, 74f), V(2.5f, 2.5f), 0f, 0.8f), Mid, 1.2f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(64.5f, 68f), V(0.8f, 4.5f)), tint, 0f, 0f);
			break;
		case ItemIconShape.TeddyBear:
		{
			Color fill7 = Color.Lerp(tint, Color.black, 0.3f);
			Color fill8 = Color.Lerp(tint, new Color(1f, 0.92f, 0.78f), 0.55f);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(29f, 78f), 10f), fill7);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(67f, 78f), 10f), fill7);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(29f, 78f), 4.5f), fill8, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(67f, 78f), 4.5f), fill8, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Capsule(p3, V(27f, 40f), V(17f, 27f), 7f), fill7);
			painter.Draw((Vector2 p3) => SDF.Capsule(p3, V(69f, 40f), V(79f, 27f), 7f), fill7);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(33f, 13f), 9f), fill7);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(63f, 13f), 9f), fill7);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 31f), V(20f, 19f), 0f, 17f), tint);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(48f, 29f), 10f), fill8, 0f, 0.1f);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(48f, 64f), 20f), tint);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 57f), V(9f, 6.5f), 0f, 6f), fill8, 0f, 0.1f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 60f), V(3.2f, 2.2f), 0f, 2f), Color.black, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(40f, 68f), 2.6f), Color.black, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(56f, 68f), V(2.6f, 2.6f), 0f, 0.6f), new Color(0.3f, 0.6f, 0.95f), 0.8f, 0f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 45f), V(9f, 3f), 0f, 1.5f), new Color(0.95f, 0.25f, 0.35f), 1.4f);
			break;
		}
		case ItemIconShape.Locket:
		{
			Func<Vector2, float> heart = (Vector2 p3) => SDF.Union(SDF.Union(SDF.Circle(p3, V(37f, 52f), 14f), SDF.Circle(p3, V(59f, 52f), 14f)), SDF.Box(p3, V(48f, 40f), V(15.5f, 15.5f), 45f, 2f));
			painter.Draw((Vector2 p3) => SDF.Ring(p3, V(48f, 74f), 6f, 1.6f), Light, 1.4f);
			painter.Draw((Vector2 p3) => SDF.Capsule(p3, V(42f, 79f), V(22f, 92f), 1.2f), Mid, 1f);
			painter.Draw((Vector2 p3) => SDF.Capsule(p3, V(54f, 79f), V(74f, 92f), 1.2f), Mid, 1f);
			painter.Draw(heart, tint, 2.4f, 0.4f);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(38f, 57f), 4f), Color.Lerp(tint, Color.white, 0.7f), 0f, 0f);
			Color fill2 = Color.Lerp(tint, Color.white, 0.85f);
			painter.Draw((Vector2 vector) => SDF.Intersect(SDF.Union(SDF.Union(SDF.Capsule(vector, V(26f, 46f), V(38f, 46f), 1.4f), SDF.Capsule(vector, V(38f, 46f), V(43f, 56f), 1.4f)), SDF.Union(SDF.Union(SDF.Capsule(vector, V(43f, 56f), V(49f, 34f), 1.4f), SDF.Capsule(vector, V(49f, 34f), V(54f, 46f), 1.4f)), SDF.Capsule(vector, V(54f, 46f), V(70f, 46f), 1.4f))), heart(vector)), fill2, 0f, 0f);
			break;
		}
		case ItemIconShape.Dice:
		{
			Color color2 = new Color(0.94f, 0.94f, 0.96f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(34f, 36f), V(19f, 19f), -14f, 5f), Color.Lerp(color2, Color.black, 0.12f));
			Vector2[] array = new Vector2[3]
			{
				V(-8f, 8f),
				V(8f, -8f),
				V(0f, 0f)
			};
			foreach (Vector2 p in array)
			{
				Vector2 at = V(34f, 36f) + SDF.Rotate(p, -14f);
				painter.Draw((Vector2 p3) => SDF.Circle(p3, at, 3.2f), Color.Lerp(tint, Color.black, 0.2f), 0f, 0f);
			}
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(60f, 58f), V(21f, 21f), 12f, 5.5f), color2);
			array = new Vector2[5]
			{
				V(-9f, 9f),
				V(9f, 9f),
				V(-9f, -9f),
				V(9f, -9f),
				V(0f, 0f)
			};
			foreach (Vector2 p2 in array)
			{
				Vector2 at2 = V(60f, 58f) + SDF.Rotate(p2, 12f);
				painter.Draw((Vector2 p3) => SDF.Circle(p3, at2, 3.6f), tint, 0f, 0f);
			}
			break;
		}
		case ItemIconShape.Keychain:
		{
			painter.Draw((Vector2 p3) => SDF.Ring(p3, V(20f, 76f), 10f, 2.2f), Light, 1.6f);
			painter.Draw((Vector2 p3) => SDF.Capsule(p3, V(27f, 68f), V(34f, 52f), 1.8f), Mid, 1.2f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(54f, 26f), V(34f, 5f), 0f, 3f), new Color(0.92f, 0.93f, 0.95f));
			painter.Draw((Vector2 p3) => SDF.Union(SDF.Box(p3, V(42f, 42f), V(22f, 13f), 0f, 9f), SDF.Capsule(p3, V(58f, 35f), V(82f, 33f), 8f)), tint);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(28f, 52f), V(8f, 5f), 0f, 3f), Color.Lerp(tint, Color.black, 0.3f));
			for (int i = 0; i < 3; i++)
			{
				float x4 = 46 + i * 7;
				painter.Draw((Vector2 p3) => SDF.Box(p3, V(x4, 45f - (float)i * 2.5f), V(1.4f, 4.5f), 30f, 0.7f), Color.white, 0f, 0f);
			}
			painter.Draw((Vector2 p3) => SDF.Capsule(p3, V(36f, 33f), V(76f, 31f), 1.3f), Color.Lerp(tint, Color.white, 0.6f), 0f, 0f);
			break;
		}
		case ItemIconShape.Shield:
		{
			Func<Vector2, float, float> shield = (Vector2 p3, float k) => SDF.Union(SDF.Box(p3, V(48f, 58f), V(28f * k, 22f * k), 0f, 5f * k), SDF.Box(p3, V(48f, 40f + 6f * (1f - k)), V(21f * k, 21f * k), 45f, 3f * k));
			painter.Draw((Vector2 arg) => shield(arg, 1f), Mid, 2.4f, 0.35f);
			painter.Draw((Vector2 arg) => shield(arg, 0.78f), fill, 0f, 0.3f);
			for (int num2 = -2; num2 <= 2; num2++)
			{
				float x = 48 + num2 * 8;
				painter.Draw((Vector2 vector) => SDF.Intersect(SDF.Box(vector, V(x, 50f), V(1.2f, 30f)), shield(vector, 0.78f)), Color.Lerp(tint, Color.black, 0.55f), 0f, 0f);
			}
			painter.Draw((Vector2 vector) => SDF.Intersect(SDF.Ring(vector, V(48f, 50f), 30f, 1.1f), shield(vector, 0.9f)), tint, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Union(SDF.Box(p3, V(48f, 54f), V(3f, 10f), 0f, 1f), SDF.Box(p3, V(48f, 56f), V(10f, 3f), 0f, 1f)), tint, 1.4f, 0.1f);
			break;
		}
		case ItemIconShape.Knuckles:
		{
			Color color3 = Color.Lerp(Brass, tint, 0.25f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 34f), V(30f, 9f), 0f, 9f), Color.Lerp(color3, Color.black, 0.15f), 2.2f, 0.4f);
			for (int num8 = 0; num8 < 4; num8++)
			{
				float x6 = 24 + num8 * 16;
				painter.Draw((Vector2 p3) => SDF.Ring(p3, V(x6, 58f), 8f, 3.6f), color3, 2.2f, 0.4f);
			}
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 34f), V(20f, 1.6f)), Color.Lerp(color3, Color.white, 0.5f), 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Ring(p3, V(80f, 22f), 6f, 1.5f), Light, 1.2f);
			break;
		}
		case ItemIconShape.WindUp:
		{
			Color color5 = Color.Lerp(Light, tint, 0.25f);
			painter.Draw((Vector2 p3) => SDF.Capsule(p3, V(14f, 26f), V(6f, 40f), 1.6f), Mid, 1.2f);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(34f, 22f), 5f), Dark);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(60f, 22f), 5f), Dark);
			painter.Draw((Vector2 p3) => SDF.Intersect(SDF.Box(p3, V(46f, 40f), V(32f, 22f), 0f, 21f), 24f - p3.y), color5, 2.2f, 0.45f);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(64f, 52f), 8.5f), Color.Lerp(color5, Color.black, 0.15f));
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(64f, 52f), 4f), new Color(1f, 0.6f, 0.7f), 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(70f, 38f), 2.4f), Color.black, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(79f, 28f), 2.8f), new Color(1f, 0.5f, 0.6f), 1.2f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(42f, 36f), V(2.2f, 11f), 0f, 1f), tint, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Capsule(p3, V(30f, 58f), V(26f, 70f), 2.4f), Brass, 1.4f);
			painter.Draw((Vector2 p3) => SDF.Union(SDF.Circle(p3, V(19f, 75f), 6.5f), SDF.Circle(p3, V(33f, 75f), 6.5f)), Brass, 1.8f, 0.4f);
			break;
		}
		case ItemIconShape.Coin:
		{
			Color color = Color.Lerp(Brass, tint, 0.4f);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(48f, 48f), 31f), Color.Lerp(color, Color.black, 0.2f), 2.4f, 0.4f);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(48f, 48f), 25f), color, 0f, 0.45f);
			painter.Draw((Vector2 p3) => SDF.Ring(p3, V(48f, 48f), 21f, 1.2f), Color.Lerp(color, Color.black, 0.3f), 0f, 0f);
			Color fill5 = Color.Lerp(color, Color.black, 0.45f);
			painter.Draw((Vector2 p3) => SDF.Union(SDF.Union(SDF.Subtract(SDF.Ring(p3, V(48f, 55f), 7f, 2.4f), SDF.Box(p3, V(58f, 45f), V(10f, 10f))), SDF.Subtract(SDF.Ring(p3, V(48f, 41f), 7f, 2.4f), SDF.Box(p3, V(38f, 51f), V(10f, 10f)))), SDF.Box(p3, V(48f, 48f), V(1.6f, 17f))), fill5, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(38f, 60f), 3.5f), Color.Lerp(color, Color.white, 0.7f), 0f, 0f);
			break;
		}
		case ItemIconShape.BeerCase:
		{
			Color fill11 = new Color(0.32f, 0.2f, 0.08f);
			Color color4 = new Color(0.74f, 0.56f, 0.32f);
			for (int num10 = 0; num10 < 4; num10++)
			{
				float x8 = 25f + (float)num10 * 15.3f;
				painter.Draw((Vector2 p3) => SDF.Box(p3, V(x8, 74f), V(3.6f, 9f), 0f, 1.5f), fill11, 1.8f, 0.4f);
				painter.Draw((Vector2 p3) => SDF.Box(p3, V(x8, 84f), V(4.6f, 2f), 0f, 0.8f), tint, 1.4f);
			}
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 40f), V(38f, 26f), 0f, 3f), color4, 2.2f, 0.3f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 58f), V(10f, 3f), 0f, 3f), Color.Lerp(color4, Color.black, 0.6f), 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 36f), V(38f, 9f)), tint, 0f, 0.1f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 36f), V(19f, 2.2f), 0f, 1f), Color.Lerp(tint, Color.white, 0.75f), 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 22f), V(30f, 1.2f)), Color.Lerp(color4, Color.black, 0.3f), 0f, 0f);
			break;
		}
		case ItemIconShape.Tie:
		{
			Color fill3 = Color.Lerp(tint, Color.black, 0.35f);
			Color fill4 = new Color(0.06f, 0.05f, 0.05f);
			painter.Draw((Vector2 p3) => SDF.Capsule(p3, V(40f, 84f), V(27f, 92f), 2.2f), fill3, 1f);
			painter.Draw((Vector2 p3) => SDF.Capsule(p3, V(56f, 84f), V(69f, 92f), 2.2f), fill3, 1f);
			painter.Draw((Vector2 p3) => SDF.Union(SDF.Box(p3, V(48f, 50f), V(10.5f, 22f), 0f, 3f), SDF.Box(p3, V(48f, 30f), V(10f, 10f), 45f, 2f)), tint);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 76f), V(8f, 6.5f), 0f, 2.5f), fill3);
			for (int num = 0; num < 3; num++)
			{
				float y = 58f - (float)num * 10f;
				painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, y), V(9f, 1.1f), -32f, 0.5f), Color.Lerp(tint, Color.white, 0.3f), 0f, 0f);
			}
			painter.Draw((Vector2 p3) => SDF.Union(SDF.Circle(p3, V(56f, 24f), 11f), SDF.Union(SDF.Circle(p3, V(42f, 20f), 8f), SDF.Circle(p3, V(60f, 36f), 6f))), fill4, 0f, 0.1f);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(46f, 27f), 1.6f), new Color(1f, 0.55f, 0.15f), 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(54f, 33f), 1.2f), new Color(1f, 0.45f, 0.1f), 0f, 0f);
			break;
		}
		case ItemIconShape.Chip:
		{
			Color fill9 = new Color(0.08f, 0.16f, 0.14f);
			Color fill10 = new Color(0.92f, 0.72f, 0.3f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 46f), V(24f, 34f), 0f, 3f), fill9, 2.2f, 0.35f);
			for (int num6 = 0; num6 < 6; num6++)
			{
				float x5 = 31f + (float)num6 * 6.8f;
				painter.Draw((Vector2 p3) => SDF.Box(p3, V(x5, 76f), V(2.2f, 5f), 0f, 0.6f), fill10, 1.2f);
			}
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 44f), V(11f, 11f), 0f, 1.5f), Mid, 1.4f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 44f), V(6f, 6f), 0f, 1f), tint, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 20f), V(15f, 1.6f), 0f, 0.8f), tint, 0f, 0f);
			for (int num7 = 0; num7 < 3; num7++)
			{
				float y2 = 36f + (float)num7 * 8f;
				painter.Draw((Vector2 p3) => SDF.Box(p3, V(30f, y2), V(4f, 0.9f)), Color.Lerp(tint, Color.black, 0.3f), 0f, 0f);
				painter.Draw((Vector2 p3) => SDF.Box(p3, V(66f, y2), V(4f, 0.9f)), Color.Lerp(tint, Color.black, 0.3f), 0f, 0f);
			}
			break;
		}
		case ItemIconShape.HandCannon:
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(28f, 33f), V(9f, 17f), 16f, 3f), Dark);
			painter.Draw((Vector2 p3) => SDF.Intersect(SDF.Ring(p3, V(46f, 45f), 8f, 2f), p3.y - 46f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 51f), V(25f, 6f), 0f, 2f), Mid);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(50f, 62f), V(30f, 10f), 0f, 3f), Light);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(86f, 61f), V(6f, 8.5f), 0f, 2f), Mid);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(86f, 68f), V(3.5f, 1.2f)), Dark, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(50f, 61f), V(22f, 1.8f), 0f, 1f), tint, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(50f, 73.5f), V(26f, 1.6f)), Dark, 1f);
			break;
		case ItemIconShape.MachinePistol:
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(28f, 20f), V(5.5f, 12f), 16f, 2f), fill);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(33f, 38f), V(8.5f, 14f), 16f, 3f), Dark);
			painter.Draw((Vector2 p3) => SDF.Intersect(SDF.Ring(p3, V(50f, 47f), 7f, 2f), p3.y - 48f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(50f, 53f), V(22f, 5.5f), 0f, 2f), Mid);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(52f, 63f), V(26f, 9f), 0f, 3f), Light);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(84f, 62f), V(7f, 3.5f), 0f, 1.5f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(52f, 74f), V(20f, 2f)), Dark, 1f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(56f, 62f), V(16f, 1.8f), 0f, 1f), tint, 0f, 0f);
			break;
		case ItemIconShape.AssaultRifle:
		{
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(10f, 52f), V(7f, 10f), 0f, 2.5f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(12f, 64f), V(5f, 2.5f), 0f, 1f), fill);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(29f, 40f), V(4.5f, 9f), 14f, 2f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(45f, 36f), V(4.5f, 12f), -10f, 1.5f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(37f, 55f), V(14f, 7f), 0f, 2f), Light);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(66f, 55f), V(16f, 7.5f), 0f, 3f), fill);
			for (int num9 = 0; num9 < 3; num9++)
			{
				float x7 = 58 + num9 * 8;
				painter.Draw((Vector2 p3) => SDF.Box(p3, V(x7, 55f), V(2.2f, 3.5f)), tint, 0f, 0f);
			}
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(88f, 55f), V(6f, 2.2f)), Dark, 1.5f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(52f, 65f), V(30f, 1.6f)), Dark, 1.2f);
			break;
		}
		case ItemIconShape.BattleRifle:
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(9f, 52f), V(5f, 11f), 0f, 1.5f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(19f, 61f), V(9f, 2.2f), 0f, 1f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(19f, 47f), V(9f, 2f), -14f, 1f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(29f, 41f), V(4f, 8f), 14f, 2f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(42f, 41f), V(4.5f, 8f), 0f, 1.5f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(37f, 55f), V(12f, 6.5f), 0f, 2f), Light);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(62f, 55f), V(14f, 5.5f), 0f, 2f), Mid);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(62f, 55f), V(10f, 1.3f)), tint, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(82f, 55f), V(6f, 1.8f)), Dark, 1.5f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(90f, 55f), V(3.5f, 3.6f), 0f, 1f), Mid);
			painter.Draw((Vector2 p3) => SDF.Capsule(p3, V(30f, 67f), V(54f, 67f), 3.2f), Light, 2f, 0.4f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(58f, 67f), V(4f, 4.8f), 0f, 1.2f), Light);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(58.5f, 67f), V(0.8f, 3.8f)), tint, 0f, 0f);
			break;
		case ItemIconShape.AutoShotgun:
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(12f, 52f), V(9f, 9f), 8f, 3f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(29f, 41f), V(4.5f, 9f), 14f, 2f), Dark);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(47f, 34f), 12f), Mid);
			painter.Draw((Vector2 p3) => SDF.Ring(p3, V(47f, 34f), 7.5f, 1f), tint, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(47f, 34f), 3f), Dark, 1f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(42f, 56f), V(17f, 9f), 0f, 3f), Light);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(68f, 57f), V(10f, 6f), 0f, 2f), fill);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(70f, 44f), V(3.5f, 8f), -6f, 1.5f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(86f, 58f), V(7f, 4f), 0f, 1.5f), Mid);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(42f, 56f), V(12f, 1.8f), 0f, 1f), tint, 0f, 0f);
			break;
		case ItemIconShape.LMG:
		{
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(9f, 52f), V(7f, 10f), 6f, 2.5f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(25f, 40f), V(4.5f, 9f), 14f, 2f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(40f, 37f), V(8f, 10f), 0f, 2f), fill);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(43.5f, 37f), V(1f, 7f)), tint, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(33f, 56f), V(15f, 9f), 0f, 2.5f), Light);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(66f, 56f), V(18f, 5f), 0f, 2.5f), Mid);
			for (int num5 = 0; num5 < 4; num5++)
			{
				float x3 = 54 + num5 * 8;
				painter.Draw((Vector2 p3) => SDF.Circle(p3, V(x3, 56f), 1.6f), Dark, 0f, 0f);
			}
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(89f, 56f), V(5f, 2.2f)), Dark, 1.5f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(62f, 66f), V(8f, 1.8f), 0f, 1f), Dark, 1.2f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(72f, 46f), V(2.5f, 7f), -8f, 1f), Dark);
			break;
		}
		case ItemIconShape.Railgun:
		{
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(22f, 54f), V(16f, 11f), 0f, 3f), Light);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(23f, 54f), V(8f, 4f), 0f, 1f), tint, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(41f, 38f), V(4.5f, 9f), 14f, 2f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(65f, 61f), V(26f, 2.2f), 0f, 1f), Mid);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(65f, 49f), V(26f, 2.2f), 0f, 1f), Mid);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(65f, 55f), V(25f, 1.2f)), tint, 0f, 0f);
			for (int num13 = 0; num13 < 4; num13++)
			{
				float x11 = 50 + num13 * 10;
				painter.Draw((Vector2 p3) => SDF.Box(p3, V(x11, 55f), V(2f, 9f), 0f, 1f), Copper);
			}
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(91f, 55f), V(3f, 9f), 0f, 1f), Dark);
			painter.Draw((Vector2 p3) => SDF.Capsule(p3, V(16f, 71f), V(36f, 71f), 3.2f), Mid, 2f, 0.4f);
			break;
		}
		case ItemIconShape.PlasmaRifle:
		{
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(28f, 40f), V(4.5f, 9f), 14f, 2f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(44f, 40f), V(4f, 7f), 0f, 1.5f), Dark);
			painter.Draw((Vector2 p3) => SDF.Capsule(p3, V(12f, 55f), V(66f, 56f), 9f), fill);
			painter.Draw((Vector2 p3) => SDF.Capsule(p3, V(34f, 55f), V(56f, 55f), 3f), tint, 0f, 0f);
			for (int num4 = 0; num4 < 5; num4++)
			{
				float x2 = 72f + (float)num4 * 3.5f;
				painter.Draw((Vector2 p3) => SDF.Box(p3, V(x2, 56f), V(0.9f, 5f)), Mid, 1f);
			}
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(85f, 56f), V(8f, 2f)), Mid, 1.5f);
			painter.Draw((Vector2 p3) => SDF.Circle(p3, V(92f, 56f), 2.2f), tint, 0f, 0f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(40f, 67f), V(6f, 3.5f), 0f, 1.2f), Dark);
			break;
		}
		case ItemIconShape.Knife:
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(28f, 30f), V(14f, 5f), 35f, 4f), Dark);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(41f, 40f), V(2.5f, 8.5f), 35f, 1f), Mid);
			painter.Draw((Vector2 p3) => SDF.Intersect(SDF.Box(p3, V(62f, 56f), V(23f, 6.5f), 35f, 1f), 0f - SDF.Circle(p3, V(83f, 79f), 9f)), Light);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(63f, 52f), V(20f, 1f), 35f), tint, 0f, 0f);
			break;
		default:
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 46f), V(32f, 30f), 0f, 4f), Mid);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 46f), V(26f, 24f), 0f, 2f), Dark, 0f);
			painter.Draw((Vector2 p3) => SDF.Box(p3, V(48f, 46f), V(26f, 3f)), tint, 0f, 0f);
			break;
		}
		Texture2D texture2D = new Texture2D(96, 96, TextureFormat.RGBA32, mipChain: true)
		{
			name = "Icon_" + shape,
			wrapMode = TextureWrapMode.Clamp,
			filterMode = FilterMode.Trilinear,
			hideFlags = HideFlags.DontSave
		};
		texture2D.SetPixels(painter.Px);
		texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
		Sprite sprite = Sprite.Create(texture2D, new Rect(0f, 0f, 96f, 96f), new Vector2(0.5f, 0.5f), 100f);
		sprite.name = texture2D.name;
		sprite.hideFlags = HideFlags.DontSave;
		return sprite;
	}
}
