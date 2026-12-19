using CyberpunkCity;
using UnityEngine;

namespace Districts;

internal struct ResponderRoute
{
	public bool valid;

	public Vector3 start;

	public Vector3 dir;

	public float s0;

	public float s1;

	public float driveT;

	public Vector3 StopPoint => Point(s1);

	public Vector3 Point(float s)
	{
		return start + dir * s;
	}

	public static ResponderRoute Find(Vector3 target, string who = "Responder", float runIn = 85f, float speed = 11f)
	{
		ResponderRoute r = default(ResponderRoute);
		if (GridRoad(target, runIn, speed, ref r))
		{
			return r;
		}
		CityTrafficSystem instance = CityTrafficSystem.Instance;
		if (instance == null || instance.roadLanes.Count == 0)
		{
			Debug.LogWarning("[" + who + "] no roads to drive on: they come on foot.");
			return r;
		}
		float num = float.MaxValue;
		CityTrafficSystem.RoadLane roadLane = null;
		float num2 = 0f;
		foreach (CityTrafficSystem.RoadLane roadLane2 in instance.roadLanes)
		{
			float num3 = Mathf.Clamp(Vector3.Dot(target - roadLane2.start, roadLane2.dir), 0f, roadLane2.length);
			Vector3 vector = roadLane2.Point(num3);
			Vector3 vector2 = target - vector;
			vector2.y = 0f;
			float num4 = vector2.magnitude - (roadLane2.outer ? 2.5f : 0f);
			if (num4 < num)
			{
				num = num4;
				roadLane = roadLane2;
				num2 = num3;
			}
		}
		if (roadLane == null)
		{
			return r;
		}
		if (num > 120f)
		{
			Debug.LogWarning($"[{who}] nearest road is {num:F0} m away: it parks there.");
		}
		r.valid = true;
		r.start = roadLane.start;
		r.dir = roadLane.dir;
		r.s1 = Mathf.Clamp(num2 - 5f, Mathf.Min(10f, roadLane.length), roadLane.length - 2f);
		r.s0 = Mathf.Max(0f, r.s1 - runIn);
		r.driveT = Mathf.Max(3.5f, (r.s1 - r.s0) / speed);
		return r;
	}

	private static bool GridRoad(Vector3 target, float runIn, float speed, ref ResponderRoute r)
	{
		if (!CityZones.HasLayout || CityZones.Pitch <= 0f)
		{
			return false;
		}
		Vector2 origin = CityZones.Origin;
		float pitch = CityZones.Pitch;
		int num = Mathf.Clamp(Mathf.RoundToInt((target.x - origin.x) / pitch), 0, CityZones.BlocksX);
		int num2 = Mathf.Clamp(Mathf.RoundToInt((target.z - origin.y) / pitch), 0, CityZones.BlocksZ);
		float num3 = origin.x + (float)num * pitch;
		float num4 = origin.y + (float)num2 * pitch;
		bool flag = Mathf.Abs(target.x - num3) <= Mathf.Abs(target.z - num4);
		Vector3 vector = (flag ? Vector3.right : Vector3.forward);
		Vector3 vector2 = (flag ? Vector3.forward : Vector3.right);
		float num5 = (flag ? num3 : num4);
		float num6 = (((flag ? target.x : target.z) - num5 >= 0f) ? 1f : (-1f));
		float num7 = (flag ? origin.y : origin.x);
		float num8 = num7 + (float)(flag ? CityZones.BlocksZ : CityZones.BlocksX) * pitch;
		float num9 = (flag ? target.z : target.x);
		float num10 = ((Vector3.Dot(Vector3.Cross(Vector3.up, vector2), vector * num6) > 0f) ? 1f : (-1f));
		float num11 = 0f;
		float num12 = 0f;
		int num13 = 0;
		while (num13 < 2)
		{
			num11 = Mathf.Clamp(num9 - 5f * num10, num7 + 4f, num8 - 4f);
			num12 = Mathf.Clamp(num11 - runIn * num10, num7 + 2f, num8 - 2f);
			if (Mathf.Abs(num11 - num12) >= 30f)
			{
				break;
			}
			num13++;
			num10 = 0f - num10;
		}
		if (Mathf.Abs(num11 - num12) < 1f)
		{
			return false;
		}
		num10 = Mathf.Sign(num11 - num12);
		Vector3 vector3 = vector * (num5 + num6 * CityZones.RoadWidth * 0.345f);
		r.start = vector3 + vector2 * num12;
		r.dir = vector2 * num10;
		r.s0 = 0f;
		r.s1 = Mathf.Abs(num11 - num12);
		r.driveT = Mathf.Max(3.5f, r.s1 / speed);
		r.valid = true;
		return true;
	}
}
