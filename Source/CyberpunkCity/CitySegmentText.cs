using UnityEngine;

namespace CyberpunkCity;

public static class CitySegmentText
{
	private const int A = 1;

	private const int B = 2;

	private const int C = 4;

	private const int D = 8;

	private const int E = 16;

	private const int F = 32;

	private const int G = 64;

	private static int Mask(char ch)
	{
		return char.ToUpperInvariant(ch) switch
		{
			'0' => 63, 
			'1' => 6, 
			'2' => 91, 
			'3' => 79, 
			'4' => 102, 
			'5' => 109, 
			'6' => 125, 
			'7' => 7, 
			'8' => 127, 
			'9' => 111, 
			'L' => 56, 
			'R' => 80, 
			'P' => 115, 
			'E' => 121, 
			'-' => 64, 
			_ => 0, 
		};
	}

	public static float Advance(float height)
	{
		return height * 0.78f;
	}

	public static float Width(string text, float height)
	{
		return (float)Mathf.Max(0, text.Length) * Advance(height) - height * 0.23f;
	}

	public static void Build(CityMeshBuilder b, Material m, Vector3 origin, Vector3 right, Vector3 up, float h, string text)
	{
		float num = h * 0.55f;
		float num2 = h * 0.13f;
		float num3 = Advance(h);
		for (int i = 0; i < text.Length; i++)
		{
			Vector3 o = origin + right * ((float)i * num3);
			char c = text[i];
			switch (c)
			{
			case '^':
				b.AddTriangle(m, P(o, right, up, 0f, h * 0.35f), P(o, right, up, num, h * 0.35f), P(o, right, up, num * 0.5f, h * 0.95f), Vector2.zero, Vector2.right, Vector2.up);
				continue;
			case 'V':
			case 'v':
				b.AddTriangle(m, P(o, right, up, num * 0.5f, h * 0.05f), P(o, right, up, num, h * 0.65f), P(o, right, up, 0f, h * 0.65f), Vector2.zero, Vector2.right, Vector2.up);
				continue;
			case '<':
			case '>':
			{
				bool flag = c == '<';
				float num4 = num * 0.5f;
				for (int j = -1; j <= 1; j += 2)
				{
					float num5 = (flag ? (num4 + (float)j * num * 0.5f) : (num4 + (float)j * 0.04f * num));
					float num6 = (flag ? (num4 + (float)j * 0.08f * num) : (num4 + (float)j * num * 0.5f));
					Vector3 a = P(o, right, up, num6, h * 0.2f);
					Vector3 vector = P(o, right, up, num6, h * 0.8f);
					Vector3 vector2 = P(o, right, up, num5, h * 0.5f);
					if (num5 > num6)
					{
						b.AddTriangle(m, a, vector2, vector, Vector2.zero, Vector2.right, Vector2.up);
					}
					else
					{
						b.AddTriangle(m, a, vector, vector2, Vector2.zero, Vector2.right, Vector2.up);
					}
				}
				continue;
			}
			}
			int num7 = Mask(c);
			if ((num7 & 1) != 0)
			{
				Seg(b, m, o, right, up, num2, h - num2, num - num2, h);
			}
			if ((num7 & 2) != 0)
			{
				Seg(b, m, o, right, up, num - num2, h * 0.5f, num, h - num2);
			}
			if ((num7 & 4) != 0)
			{
				Seg(b, m, o, right, up, num - num2, num2, num, h * 0.5f);
			}
			if ((num7 & 8) != 0)
			{
				Seg(b, m, o, right, up, num2, 0f, num - num2, num2);
			}
			if ((num7 & 0x10) != 0)
			{
				Seg(b, m, o, right, up, 0f, num2, num2, h * 0.5f);
			}
			if ((num7 & 0x20) != 0)
			{
				Seg(b, m, o, right, up, 0f, h * 0.5f, num2, h - num2);
			}
			if ((num7 & 0x40) != 0)
			{
				Seg(b, m, o, right, up, num2, h * 0.5f - num2 * 0.5f, num - num2, h * 0.5f + num2 * 0.5f);
			}
		}
	}

	private static Vector3 P(Vector3 o, Vector3 r, Vector3 u, float x, float y)
	{
		return o + r * x + u * y;
	}

	private static void Seg(CityMeshBuilder b, Material m, Vector3 o, Vector3 r, Vector3 u, float x0, float y0, float x1, float y1)
	{
		b.AddQuad(m, P(o, r, u, x0, y0), P(o, r, u, x1, y0), P(o, r, u, x1, y1), P(o, r, u, x0, y1));
	}
}
