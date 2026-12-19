using UnityEngine;
using UnityEngine.UI;

namespace GameHUD
{
    /// <summary>
    /// A slanted (parallelogram) bar graphic. Draws only the [start, end] slice of its length, or just its outline,
    /// with a slightly brighter top edge. The health bar's quarter segments are built from these.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class SkewedBar : MaskableGraphic
    {
        [SerializeField, Range(0f, 1f)] float _start = 0f;
        [SerializeField, Range(0f, 1f)] float _end = 1f;
        [SerializeField] float _skew = 8f;
        [SerializeField, Tooltip("0 = solid. > 0 = outline only, this many pixels thick.")] float _outline = 0f;
        [SerializeField] float _topBrightness = 1.25f;

        public float Skew { get => _skew; set { _skew = value; SetVerticesDirty(); } }
        public float Outline { get => _outline; set { _outline = value; SetVerticesDirty(); } }
        public float TopBrightness { get => _topBrightness; set { _topBrightness = value; SetVerticesDirty(); } }
        public float RangeStart => _start;
        public float RangeEnd => _end;

        public void SetRange(float start, float end)
        {
            start = Mathf.Clamp01(start);
            end = Mathf.Clamp01(end);
            if (Mathf.Abs(start - _start) < 0.0005f && Mathf.Abs(end - _end) < 0.0005f) return;
            _start = start;
            _end = end;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            if (r.width <= 0f || r.height <= 0f) return;
            float s = Mathf.Clamp(_skew, 0f, r.width * 0.5f);
            float w = r.width - s, h = r.height;
            float x0 = r.xMin, y0 = r.yMin, y1 = r.yMax;

            Color32 bottom = color;
            var topCol = color * _topBrightness;
            topCol.a = color.a;
            Color32 top = topCol;

            if (_outline > 0f)
            {
                float t = _outline, slope = s / h;
                var bl = new Vector2(x0, y0);
                var br = new Vector2(x0 + w, y0);
                var tl = new Vector2(x0 + s, y1);
                var tr = new Vector2(x0 + w + s, y1);
                var up = new Vector2(slope * t, t);
                var side = new Vector2(t, 0f);
                Quad(vh, bl, bl + up, br + up, br, bottom, bottom);          // bottom edge
                Quad(vh, tl - up, tl, tr, tr - up, top, top);                // top edge
                Quad(vh, bl, tl, tl + side, bl + side, bottom, top);         // left edge
                Quad(vh, br - side, tr - side, tr, br, bottom, top);         // right edge
                return;
            }

            if (_end - _start <= 0.0001f) return;
            float a = _start * w, b = _end * w;
            Quad(vh,
                new Vector2(x0 + a, y0),
                new Vector2(x0 + s + a, y1),
                new Vector2(x0 + s + b, y1),
                new Vector2(x0 + b, y0),
                bottom, top);
        }

        static void Quad(VertexHelper vh, Vector2 bl, Vector2 tl, Vector2 tr, Vector2 br, Color32 cb, Color32 ct)
        {
            int i = vh.currentVertCount;
            vh.AddVert(bl, cb, new Vector4(0f, 0f));
            vh.AddVert(tl, ct, new Vector4(0f, 1f));
            vh.AddVert(tr, ct, new Vector4(1f, 1f));
            vh.AddVert(br, cb, new Vector4(1f, 0f));
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i + 2, i + 3, i);
        }
    }
}
