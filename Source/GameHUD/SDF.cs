using System;
using UnityEngine;

namespace GameHUD;

public static class SDF
{
	public static Vector2 Rotate(Vector2 p, float degrees)
	{
		float f = degrees * (MathF.PI / 180f);
		float num = Mathf.Cos(f);
		float num2 = Mathf.Sin(f);
		return new Vector2(p.x * num - p.y * num2, p.x * num2 + p.y * num);
	}

	public static float Box(Vector2 p, Vector2 c, Vector2 half, float rot = 0f, float radius = 0f)
	{
		p -= c;
		if (rot != 0f)
		{
			p = Rotate(p, 0f - rot);
		}
		float a = Mathf.Abs(p.x) - half.x + radius;
		float num = Mathf.Abs(p.y) - half.y + radius;
		return new Vector2(Mathf.Max(a, 0f), Mathf.Max(num, 0f)).magnitude + Mathf.Min(Mathf.Max(a, num), 0f) - radius;
	}

	public static float Circle(Vector2 p, Vector2 c, float r)
	{
		return (p - c).magnitude - r;
	}

	public static float Ring(Vector2 p, Vector2 c, float r, float halfThickness)
	{
		return Mathf.Abs((p - c).magnitude - r) - halfThickness;
	}

	public static float Capsule(Vector2 p, Vector2 a, Vector2 b, float r)
	{
		Vector2 vector = p - a;
		Vector2 vector2 = b - a;
		float num = Mathf.Clamp01(Vector2.Dot(vector, vector2) / Vector2.Dot(vector2, vector2));
		return (vector - vector2 * num).magnitude - r;
	}

	public static float Union(float a, float b)
	{
		return Mathf.Min(a, b);
	}

	public static float Subtract(float a, float b)
	{
		return Mathf.Max(a, 0f - b);
	}

	public static float Intersect(float a, float b)
	{
		return Mathf.Max(a, b);
	}
}
