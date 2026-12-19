using UnityEngine;
using UnityEngine.UI;

namespace Devices;

public sealed class HoloBeam : MaskableGraphic
{
	private Vector2 _o;

	private Vector2 _l;

	private Vector2 _r;

	private float _a;

	public void Set(Vector2 origin, Vector2 left, Vector2 right, float alpha)
	{
		_o = origin;
		_l = left;
		_r = right;
		_a = alpha;
		SetVerticesDirty();
	}

	protected override void OnPopulateMesh(VertexHelper vh)
	{
		vh.Clear();
		if (!(_a <= 0.001f))
		{
			Color c = color;
			float unscaledTime = Time.unscaledTime;
			Fan(vh, _o, 10f, _l, _r, c.Alpha(0.34f * _a), c.Alpha(0.07f * _a));
			Vector2 l = Vector2.Lerp(_l, _r, 0.3f);
			Vector2 r = Vector2.Lerp(_l, _r, 0.7f);
			Fan(vh, _o, 4f, l, r, c.Alpha(0.3f * _a), c.Alpha(0.02f * _a));
			Ray(vh, _o, _l, 1.6f, 3.5f, c.Alpha(0.5f * _a), c.Alpha(0.18f * _a));
			Ray(vh, _o, _r, 1.6f, 3.5f, c.Alpha(0.5f * _a), c.Alpha(0.18f * _a));
			for (int i = 1; i < 8; i++)
			{
				float t = (float)i / 8f;
				float num = 0.5f + 0.5f * Mathf.Sin(unscaledTime * (2.1f + (float)i * 0.37f) + (float)i * 1.9f);
				Ray(vh, _o, Vector2.Lerp(_l, _r, t), 1f, 7f, c.Alpha(0.16f * num * _a), c.Alpha(0.03f * num * _a));
			}
		}
	}

	private static void Fan(VertexHelper vh, Vector2 o, float baseHalf, Vector2 l, Vector2 r, Color bottom, Color top)
	{
		int currentVertCount = vh.currentVertCount;
		Vector2 vector = (r - l).normalized * baseHalf;
		vh.AddVert(o - vector, bottom, Vector2.zero);
		vh.AddVert(o + vector, bottom, Vector2.zero);
		vh.AddVert(r, top, Vector2.zero);
		vh.AddVert(l, top, Vector2.zero);
		vh.AddTriangle(currentVertCount, currentVertCount + 1, currentVertCount + 2);
		vh.AddTriangle(currentVertCount, currentVertCount + 2, currentVertCount + 3);
	}

	private static void Ray(VertexHelper vh, Vector2 a, Vector2 b, float wa, float wb, Color ca, Color cb)
	{
		Vector2 vector = b - a;
		if (!(vector.sqrMagnitude < 1f))
		{
			Vector2 normalized = new Vector2(0f - vector.y, vector.x).normalized;
			int currentVertCount = vh.currentVertCount;
			vh.AddVert(a - normalized * wa, ca, Vector2.zero);
			vh.AddVert(a + normalized * wa, ca, Vector2.zero);
			vh.AddVert(b + normalized * wb, cb, Vector2.zero);
			vh.AddVert(b - normalized * wb, cb, Vector2.zero);
			vh.AddTriangle(currentVertCount, currentVertCount + 1, currentVertCount + 2);
			vh.AddTriangle(currentVertCount, currentVertCount + 2, currentVertCount + 3);
		}
	}
}
