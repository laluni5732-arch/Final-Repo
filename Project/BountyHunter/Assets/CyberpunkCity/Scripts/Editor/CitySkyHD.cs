using UnityEngine;

namespace CyberpunkCity.EditorTools
{
    /// <summary>
    /// The HD night sky over the city: an overcast deck of clouds lit warm from below by the city (light pollution),
    /// thinning to a darker sky with a few stars, a moon glowing through the cloud, and haze at the horizon. Baked
    /// into a lat-long panorama for the skybox and a cubemap (with a distant lit skyline) for reflections.
    /// All values are linear radiance.
    /// </summary>
    static class CitySkyHD
    {
        public static readonly Color Haze = new Color(0.05f, 0.036f, 0.026f);        // horizon glow (linear)
        static readonly Color Zenith = new Color(0.0035f, 0.0045f, 0.009f);
        static readonly Color CloudLow = new Color(0.085f, 0.058f, 0.04f);          // cloud base over the city, near the horizon
        static readonly Color CloudHigh = new Color(0.026f, 0.021f, 0.02f);         // cloud base overhead
        static readonly Vector3 MoonDir = new Vector3(-0.55f, 0.52f, 0.65f).normalized;

        /// <summary>The fog colour that matches the sky at the horizon (sRGB, for RenderSettings.fogColor).</summary>
        public static Color FogColor => Haze.gamma;

        static float Fbm(float x, float y, int oct)
        {
            float s = 0f, a = 0.5f, n = 0f;
            for (int i = 0; i < oct; i++)
            {
                s += Mathf.PerlinNoise(x + i * 17.3f, y - i * 9.1f) * a;
                n += a; a *= 0.5f; x *= 2.03f; y *= 2.03f;
            }
            return s / n;
        }

        static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        /// <summary>Sky radiance in direction <paramref name="d"/> (unit). <paramref name="skyline"/> adds a lit city band at the horizon.</summary>
        public static Color Radiance(Vector3 d, int octaves, bool skyline)
        {
            float up = Mathf.Clamp01(d.y);
            Color c = Color.Lerp(Haze, Zenith, Mathf.Pow(up, 0.38f));
            // Light-pollution dome: a warm glow just above the skyline.
            c += new Color(0.06f, 0.035f, 0.018f) * Mathf.Exp(-up * 9f) * 0.6f;

            if (d.y > 0.004f)
            {
                // Cloud deck: noise on a horizontal plane, seen in perspective.
                float k = 1f / (d.y + 0.05f);
                float px = d.x * k * 1.25f + 31.7f, pz = d.z * k * 1.25f + 12.4f;
                float n = Fbm(px, pz, octaves);
                float detail = Fbm(px * 3.1f + 5f, pz * 3.1f - 2f, Mathf.Max(2, octaves - 2));
                float cover = Mathf.SmoothStep(0.36f, 0.66f, n + (detail - 0.5f) * 0.18f);
                float horizonFade = Mathf.SmoothStep(0.0f, 0.16f, d.y);
                Color cloud = Color.Lerp(CloudLow, CloudHigh, Mathf.Pow(up, 0.6f));
                cloud *= 0.65f + 0.55f * detail;                                        // lumpy undersides
                // Moon behind the cloud: a broad silver glow on the cloud base.
                float mAng = Mathf.Acos(Mathf.Clamp(Vector3.Dot(d, MoonDir), -1f, 1f));
                cloud += new Color(0.05f, 0.055f, 0.065f) * Mathf.Exp(-mAng * mAng / 0.05f) * (0.6f + 0.6f * detail);
                c = Color.Lerp(c, Color.Lerp(c, cloud, horizonFade), cover);

                // Clear gaps: the moon itself and a few stars.
                float gap = 1f - cover;
                if (gap > 0.01f)
                {
                    // In the reflection cubemap the disc stays below 1: a 3x HDR moon glinted off guns, arms and
                    // puddles as a white flash whenever the view swung past it.
                    c += new Color(0.5f, 0.52f, 0.56f) * Mathf.Exp(-mAng * mAng / 0.00009f) * gap * (skyline ? 0.9f : 6f);
                    c += new Color(0.03f, 0.032f, 0.04f) * Mathf.Exp(-mAng * mAng / 0.004f) * gap;
                    float sx = Mathf.Atan2(d.z, d.x) * 300f, sy = Mathf.Asin(d.y) * 300f;
                    int ix = Mathf.FloorToInt(sx), iy = Mathf.FloorToInt(sy);
                    float hs = Hash(ix, iy);
                    if (hs > 0.9975f && up > 0.25f)
                    {
                        float fx = sx - ix - 0.5f, fy = sy - iy - 0.5f;
                        float star = Mathf.Exp(-(fx * fx + fy * fy) * 18f) * (hs - 0.9975f) / 0.0025f;
                        c += new Color(0.12f, 0.12f, 0.14f) * star * gap * Mathf.SmoothStep(0.25f, 0.6f, up);
                    }
                }
            }
            else
            {
                // Below the horizon: the dark city floor.
                float down = Mathf.Clamp01(-d.y);
                c = Color.Lerp(Haze, new Color(0.006f, 0.005f, 0.0045f), Mathf.SmoothStep(0f, 0.08f, down));
            }

            if (skyline)
            {
                // A distant skyline for reflections: dark towers with lit windows, from just below the horizon up.
                float az = Mathf.Atan2(d.z, d.x);
                int col = Mathf.FloorToInt((az + Mathf.PI) / (Mathf.PI * 2f) * 220f);
                float top = 0.02f + 0.16f * Mathf.Pow(Hash(col, 7), 2.2f);
                if (d.y > -0.03f && d.y < top)
                {
                    var b = new Color(0.008f, 0.007f, 0.007f);
                    int wx = Mathf.FloorToInt((az + Mathf.PI) * 900f), wy = Mathf.FloorToInt(d.y * 700f);
                    float lit = Hash(wx, wy);
                    if (((wx & 1) == 0) && ((wy & 1) == 0) && lit > 0.72f)
                    {
                        float w = Hash(wx + 3, wy);
                        b += (w < 0.7f ? new Color(1f, 0.62f, 0.32f) : new Color(0.75f, 0.85f, 1f)) * (0.18f + 0.35f * Hash(wx, wy + 5));
                    }
                    c = b;
                }
            }
            c.a = 1f;
            return c;
        }

        /// <summary>Lat-long panorama (Skybox/Panoramic, latitude-longitude layout), sRGB.</summary>
        public static Texture2D Panorama(int width = 4096)
        {
            int height = width / 2;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, true, false)
            {
                name = "NightSkyHD", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear
            };
            var px = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float lat = ((y + 0.5f) / height - 0.5f) * Mathf.PI;
                float cl = Mathf.Cos(lat), sl = Mathf.Sin(lat);
                for (int x = 0; x < width; x++)
                {
                    // Unity's panoramic (lat-long) mapping: u = 0.5 - atan2(z, x) / 2pi.
                    float lon = (0.5f - (x + 0.5f) / width) * Mathf.PI * 2f;
                    var d = new Vector3(Mathf.Cos(lon) * cl, sl, Mathf.Sin(lon) * cl);
                    var c = Radiance(d, 7, false).gamma;
                    px[y * width + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Reflection cubemap (linear, HDR) with the distant skyline.</summary>
        public static Cubemap Reflection(int size = 256)
        {
            var cube = new Cubemap(size, TextureFormat.RGBAHalf, true) { name = "CityReflection", filterMode = FilterMode.Trilinear };
            var px = new Color[size * size];
            for (int f = 0; f < 6; f++)
            {
                var face = (CubemapFace)f;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                        Vector3 d;
                        switch (face)
                        {
                            case CubemapFace.PositiveX: d = new Vector3(1, -v, -u); break;
                            case CubemapFace.NegativeX: d = new Vector3(-1, -v, u); break;
                            case CubemapFace.PositiveY: d = new Vector3(u, 1, v); break;
                            case CubemapFace.NegativeY: d = new Vector3(u, -1, -v); break;
                            case CubemapFace.PositiveZ: d = new Vector3(u, -v, 1); break;
                            default: d = new Vector3(-u, -v, -1); break;
                        }
                        px[y * size + x] = Radiance(d.normalized, 5, true);
                    }
                cube.SetPixels(px, face);
            }
            cube.Apply(true);
            return cube;
        }
    }
}
