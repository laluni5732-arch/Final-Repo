using UnityEngine;

namespace GameHUD
{
    /// <summary>2D signed-distance helpers (pixel units) used to paint the HUD sprites and item icons in code.</summary>
    public static class SDF
    {
        public static Vector2 Rotate(Vector2 p, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(p.x * c - p.y * s, p.x * s + p.y * c);
        }

        /// <summary>Rounded box centred at <paramref name="c"/>, rotated by <paramref name="rot"/> degrees.</summary>
        public static float Box(Vector2 p, Vector2 c, Vector2 half, float rot = 0f, float radius = 0f)
        {
            p -= c;
            if (rot != 0f) p = Rotate(p, -rot);
            float qx = Mathf.Abs(p.x) - half.x + radius, qy = Mathf.Abs(p.y) - half.y + radius;
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }

        public static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

        public static float Ring(Vector2 p, Vector2 c, float r, float halfThickness) => Mathf.Abs((p - c).magnitude - r) - halfThickness;

        public static float Capsule(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - r;
        }

        public static float Union(float a, float b) => Mathf.Min(a, b);
        public static float Subtract(float a, float b) => Mathf.Max(a, -b);
        public static float Intersect(float a, float b) => Mathf.Max(a, b);
    }
}
