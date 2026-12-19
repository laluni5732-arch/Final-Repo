using UnityEngine;
using UnityEngine.UI;

namespace GameHUD;

[RequireComponent(typeof(CanvasRenderer))]
public class SkewedBar : MaskableGraphic
{
	[SerializeField]
	[Range(0f, 1f)]
	private float _start;

	[SerializeField]
	[Range(0f, 1f)]
	private float _end = 1f;

	[SerializeField]
	private float _skew = 8f;

	[SerializeField]
	[Tooltip("0 = solid. > 0 = outline only, this many pixels thick.")]
	private float _outline;

	[SerializeField]
	private float _topBrightness = 1.25f;

	public float Skew
	{
		get
		{
			return _skew;
		}
		set
		{
			_skew = value;
			SetVerticesDirty();
		}
	}

	public float Outline
	{
		get
		{
			return _outline;
		}
		set
		{
			_outline = value;
			SetVerticesDirty();
		}
	}

	public float TopBrightness
	{
		get
		{
			return _topBrightness;
		}
		set
		{
			_topBrightness = value;
			SetVerticesDirty();
		}
	}

	public float RangeStart => _start;

	public float RangeEnd => _end;

	public void SetRange(float start, float end)
	{
		start = Mathf.Clamp01(start);
		end = Mathf.Clamp01(end);
		if (!(Mathf.Abs(start - _start) < 0.0005f) || !(Mathf.Abs(end - _end) < 0.0005f))
		{
			_start = start;
			_end = end;
			SetVerticesDirty();
		}
	}

	protected override void OnPopulateMesh(VertexHelper vh)
	{
		vh.Clear();
		Rect pixelAdjustedRect = GetPixelAdjustedRect();
		if (!(pixelAdjustedRect.width <= 0f) && !(pixelAdjustedRect.height <= 0f))
		{
			float num = Mathf.Clamp(_skew, 0f, pixelAdjustedRect.width * 0.5f);
			float num2 = pixelAdjustedRect.width - num;
			float height = pixelAdjustedRect.height;
			float xMin = pixelAdjustedRect.xMin;
			float yMin = pixelAdjustedRect.yMin;
			float yMax = pixelAdjustedRect.yMax;
			Color32 color = this.color;
			Color color2 = this.color * _topBrightness;
			color2.a = this.color.a;
			Color32 color3 = color2;
			if (_outline > 0f)
			{
				float outline = _outline;
				float num3 = num / height;
				Vector2 vector = new Vector2(xMin, yMin);
				Vector2 vector2 = new Vector2(xMin + num2, yMin);
				Vector2 vector3 = new Vector2(xMin + num, yMax);
				Vector2 vector4 = new Vector2(xMin + num2 + num, yMax);
				Vector2 vector5 = new Vector2(num3 * outline, outline);
				Vector2 vector6 = new Vector2(outline, 0f);
				Quad(vh, vector, vector + vector5, vector2 + vector5, vector2, color, color);
				Quad(vh, vector3 - vector5, vector3, vector4, vector4 - vector5, color3, color3);
				Quad(vh, vector, vector3, vector3 + vector6, vector + vector6, color, color3);
				Quad(vh, vector2 - vector6, vector4 - vector6, vector4, vector2, color, color3);
			}
			else if (!(_end - _start <= 0.0001f))
			{
				float num4 = _start * num2;
				float num5 = _end * num2;
				Quad(vh, new Vector2(xMin + num4, yMin), new Vector2(xMin + num + num4, yMax), new Vector2(xMin + num + num5, yMax), new Vector2(xMin + num5, yMin), color, color3);
			}
		}
	}

	private static void Quad(VertexHelper vh, Vector2 bl, Vector2 tl, Vector2 tr, Vector2 br, Color32 cb, Color32 ct)
	{
		int currentVertCount = vh.currentVertCount;
		vh.AddVert(bl, cb, new Vector4(0f, 0f));
		vh.AddVert(tl, ct, new Vector4(0f, 1f));
		vh.AddVert(tr, ct, new Vector4(1f, 1f));
		vh.AddVert(br, cb, new Vector4(1f, 0f));
		vh.AddTriangle(currentVertCount, currentVertCount + 1, currentVertCount + 2);
		vh.AddTriangle(currentVertCount + 2, currentVertCount + 3, currentVertCount);
	}
}
