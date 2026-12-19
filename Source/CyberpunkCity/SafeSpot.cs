using System;
using UnityEngine;

namespace CyberpunkCity;

public static class SafeSpot
{
	private static readonly Collider[] Overlaps = new Collider[16];

	private static int Mask => -517;

	public static bool Fits(Vector3 feet, float radius, float height, Transform ignore = null)
	{
		float num = Mathf.Max(0.05f, radius * 0.92f);
		Vector3 point = feet + Vector3.up * (num + 0.06f);
		Vector3 point2 = feet + Vector3.up * Mathf.Max(num + 0.07f, height - num);
		int num2 = Physics.OverlapCapsuleNonAlloc(point, point2, num, Overlaps, Mask, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < num2; i++)
		{
			Collider collider = Overlaps[i];
			if (!(collider == null) && (!(ignore != null) || !collider.transform.IsChildOf(ignore)))
			{
				return false;
			}
		}
		return true;
	}

	public static bool Ground(Vector3 p, float drop, Transform ignore, out Vector3 ground)
	{
		ground = p;
		RaycastHit[] array = Physics.RaycastAll(p + Vector3.up * 1.2f, Vector3.down, drop + 1.2f, Mask, QueryTriggerInteraction.Ignore);
		float num = float.MaxValue;
		bool result = false;
		RaycastHit[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			RaycastHit raycastHit = array2[i];
			if ((!(ignore != null) || !raycastHit.collider.transform.IsChildOf(ignore)) && !(raycastHit.normal.y < 0.55f) && raycastHit.distance < num)
			{
				num = raycastHit.distance;
				ground = raycastHit.point;
				result = true;
			}
		}
		return result;
	}

	public static bool Find(Vector3 near, float radius, float height, float maxRadius, Transform ignore, out Vector3 feet)
	{
		feet = near;
		if (!IsFinite(near))
		{
			return false;
		}
		if (Try(near, radius, height, ignore, out feet))
		{
			return true;
		}
		for (float num = 0.5f; num <= maxRadius + 0.01f; num += 0.5f)
		{
			for (int i = 0; i < 12; i++)
			{
				float f = ((float)i + num * 2f % 2f * 0.5f) * MathF.PI * 2f / 12f;
				if (Try(near + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * num, radius, height, ignore, out feet))
				{
					return true;
				}
			}
		}
		feet = near;
		return false;
	}

	private static bool Try(Vector3 p, float radius, float height, Transform ignore, out Vector3 feet)
	{
		feet = p;
		if (!Ground(p + Vector3.up * 0.6f, 2.6f, ignore, out var ground))
		{
			return false;
		}
		if (!Fits(ground + Vector3.up * 0.03f, radius, height, ignore))
		{
			return false;
		}
		feet = ground + Vector3.up * 0.03f;
		return true;
	}

	public static bool IsFinite(Vector3 v)
	{
		if (!float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) && !float.IsInfinity(v.x) && !float.IsInfinity(v.y))
		{
			return !float.IsInfinity(v.z);
		}
		return false;
	}
}
