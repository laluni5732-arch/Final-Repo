using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace GameHUD
{
    /// <summary>
    /// Builds the minimap image from the scene's colliders: a grid of rays is cast straight down over an area
    /// (as batched background jobs, one slice per frame so there is no hitch) and every pixel is painted as road,
    /// sidewalk or building (brighter = taller) with neon outlines around the buildings. Works in any scene that
    /// has colliders; nothing has to be set up by hand.
    /// </summary>
    public sealed class MinimapBaker
    {
        public struct Palette
        {
            public Color32 empty, road, sidewalk, buildingLow, buildingHigh, outline, stepLine;
        }

        public static Palette DefaultPalette => new Palette
        {
            empty = new Color32(5, 7, 11, 255),
            road = new Color32(15, 19, 26, 255),
            sidewalk = new Color32(30, 37, 47, 255),
            buildingLow = new Color32(36, 48, 62, 255),
            buildingHigh = new Color32(82, 104, 128, 255),
            outline = new Color32(52, 196, 206, 255),
            stepLine = new Color32(104, 132, 156, 255),
        };

        /// <summary>The painted map (row 0 = the south edge of <see cref="WorldRect"/>).</summary>
        public Texture2D Texture { get; private set; }
        /// <summary>Mapped area in world X / Z.</summary>
        public Rect WorldRect { get; private set; }
        public float Progress { get; private set; }
        public bool Done { get; private set; }

        /// <summary>Anything at least this high above the street counts as a building.</summary>
        public float buildingHeight = 2.5f;
        /// <summary>Height at which buildings reach the brightest colour.</summary>
        public float tallHeight = 180f;
        /// <summary>Rays start this high and stop this low (world Y).</summary>
        public float rayTop = 3000f, rayBottom = -500f;

        public void Release()
        {
            if (Texture != null) Object.Destroy(Texture);
            Texture = null;
            Done = false;
            Progress = 0f;
        }

        /// <summary>Coroutine: bakes <paramref name="area"/> (world X/Z) at <paramref name="metersPerPixel"/>.</summary>
        public IEnumerator Bake(Rect area, float metersPerPixel, int layerMask, Palette pal, int raysPerFrame = 40000)
        {
            Release();
            metersPerPixel = Mathf.Max(0.25f, metersPerPixel);
            int w = Mathf.Clamp(Mathf.CeilToInt(area.width / metersPerPixel), 16, 4096);
            int h = Mathf.Clamp(Mathf.CeilToInt(area.height / metersPerPixel), 16, 4096);
            // Square pixels: grow the area to a whole number of pixels around its centre.
            float mpp = Mathf.Max(area.width / w, area.height / h);
            var size = new Vector2(w * mpp, h * mpp);
            area = new Rect(area.center - size * 0.5f, size);
            WorldRect = area;

            var heights = new float[w * h];
            var query = new QueryParameters(layerMask, false, QueryTriggerInteraction.Ignore, false);
            float dist = rayTop - rayBottom;
            int rowsPerSlice = Mathf.Max(1, raysPerFrame / w);

            Physics.SyncTransforms();
            for (int y0 = 0; y0 < h; y0 += rowsPerSlice)
            {
                int rows = Mathf.Min(rowsPerSlice, h - y0), n = rows * w;
                var cmds = new NativeArray<RaycastCommand>(n, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
                var hits = new NativeArray<RaycastHit>(n, Allocator.TempJob);   // cleared: misses keep distance 0
                try
                {
                    for (int r = 0; r < rows; r++)
                    {
                        float z = area.yMin + (y0 + r + 0.5f) * mpp;
                        for (int x = 0; x < w; x++)
                            cmds[r * w + x] = new RaycastCommand(new Vector3(area.xMin + (x + 0.5f) * mpp, rayTop, z), Vector3.down, query, dist);
                    }
                    RaycastCommand.ScheduleBatch(cmds, hits, 256, 1).Complete();
                    for (int i = 0; i < n; i++)
                    {
                        float d = hits[i].distance;
                        heights[y0 * w + i] = d > 0f ? rayTop - d : float.NaN;
                    }
                }
                finally
                {
                    cmds.Dispose();
                    hits.Dispose();
                }
                Progress = (float)(y0 + rows) / h;
                yield return null;
            }

            Texture = Paint(heights, w, h, pal);
            Progress = 1f;
            Done = true;
        }

        Texture2D Paint(float[] hgt, int w, int h, Palette pal)
        {
            float ground = GroundLevel(hgt);
            var cls = new float[hgt.Length];   // height above the street, NaN = nothing there
            for (int i = 0; i < hgt.Length; i++) cls[i] = float.IsNaN(hgt[i]) ? float.NaN : hgt[i] - ground;

            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                float v = cls[i];
                Color32 c;
                if (float.IsNaN(v)) c = pal.empty;
                else if (v < 0.1f) c = pal.road;
                else if (v < buildingHeight) c = pal.sidewalk;
                else
                {
                    float t = Mathf.Sqrt(Mathf.Clamp01(v / tallHeight));
                    c = Color32.Lerp(pal.buildingLow, pal.buildingHigh, t);
                    // Outline where the building meets the street; a softer line where heights step.
                    bool edge = false, step = false;
                    for (int k = 0; k < 4 && !edge; k++)
                    {
                        int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        float nv = cls[ny * w + nx];
                        if (float.IsNaN(nv) || nv < buildingHeight) edge = true;
                        else if (nv - v > 4f) step = true;
                    }
                    if (edge) c = pal.outline;
                    else if (step) c = Color32.Lerp(c, pal.stepLine, 0.7f);
                }
                px[i] = c;
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                name = "Minimap",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 2,
                hideFlags = HideFlags.DontSave,
            };
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>Street level: a low percentile of everything the rays hit (roads cover a big share of a city).</summary>
        static float GroundLevel(float[] hgt)
        {
            var sample = new List<float>(hgt.Length / 7 + 1);
            for (int i = 0; i < hgt.Length; i += 7)
                if (!float.IsNaN(hgt[i])) sample.Add(hgt[i]);
            if (sample.Count == 0) return 0f;
            sample.Sort();
            return sample[Mathf.Clamp(sample.Count / 10, 0, sample.Count - 1)];
        }
    }
}
