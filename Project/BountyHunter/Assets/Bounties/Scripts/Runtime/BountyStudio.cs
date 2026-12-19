using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Bounties
{
    /// <summary>
    /// Renders bounty characters for the HSC app: sketch-style board portraits (glowing line art drawn from the
    /// real 3D model, like the website's portraits) and the live, rotating "3D scan". Models are posed in a hidden
    /// studio far below the city on layer 31 that only the studio camera sees.
    /// </summary>
    public static class BountyStudio
    {
        public const int Layer = 31;
        const int PortraitW = 256, PortraitH = 320;
        static readonly Vector3 Origin = new Vector3(0f, -4000f, 0f);

        static GameObject _root;
        static Camera _cam;
        static readonly Dictionary<BountyDefinition, Texture2D> Portraits = new Dictionary<BountyDefinition, Texture2D>();
        static Scan _activeScan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _root = null;
            _cam = null;
            Portraits.Clear();
            _activeScan = null;
        }

        static void EnsureStudio()
        {
            if (_root != null) { ExcludeFromOtherCameras(); return; }
            _root = new GameObject("HSC Scan Studio") { hideFlags = HideFlags.DontSave };
            _root.transform.position = Origin;
            var camGo = new GameObject("Studio Camera");
            camGo.transform.SetParent(_root.transform, false);
            _cam = camGo.AddComponent<Camera>();
            _cam.enabled = false;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _cam.cullingMask = 1 << Layer;
            _cam.nearClipPlane = 0.05f;
            _cam.farClipPlane = 40f;
            _cam.fieldOfView = 24f;
            _cam.allowHDR = false;
            _cam.allowMSAA = true;
            var data = _cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            data.renderShadows = false;
            data.requiresDepthTexture = false;
            data.requiresColorTexture = false;

            AddLight(new Vector3(1.6f, 2.8f, -3.2f), new Color(1f, 0.96f, 0.92f), 14f, 14f);    // key
            AddLight(new Vector3(-2.4f, 2.2f, -1.5f), new Color(0.45f, 0.8f, 1f), 9f, 12f);     // cyan fill
            AddLight(new Vector3(0.5f, 2.6f, 2.6f), new Color(1f, 0.35f, 0.4f), 12f, 12f);    // red rim
            ExcludeFromOtherCameras();
        }

        static void AddLight(Vector3 local, Color c, float intensity, float range)
        {
            var go = new GameObject("Studio Light");
            go.transform.SetParent(_root.transform, false);
            go.transform.localPosition = local;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            l.cullingMask = 1 << Layer;
        }

        static void ExcludeFromOtherCameras()
        {
            foreach (var c in Camera.allCameras)
                if (c != _cam) c.cullingMask &= ~(1 << Layer);
        }

        static Transform Pose(BountyDefinition def, float yaw)
        {
            var holder = new GameObject("Subject " + def.subjectName);
            holder.transform.SetParent(_root.transform, false);
            holder.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var model = BountyTarget.SpawnModel(def, holder.transform);
            foreach (var t in holder.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            foreach (var r in holder.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var rig = model.gameObject.AddComponent<BountyRig>();
            rig.Hunch = def.hunch;
            rig.AlwaysPose = true;
            rig.Init(holder.transform, null);
            rig.ApplyNow();
            return holder.transform;
        }

        // ================================================================== portrait

        /// <summary>The board portrait: the bounty's own portrait texture, or a sketch rendered from its model.</summary>
        public static Texture Portrait(BountyDefinition def)
        {
            if (def == null) return null;
            if (def.portrait != null) return def.portrait;
            if (Portraits.TryGetValue(def, out var cached) && cached != null) return cached;
            Texture2D tex = null;
            try { tex = RenderPortrait(def); }
            catch (Exception e) { Debug.LogException(e); }
            if (tex == null) tex = Blank();
            Portraits[def] = tex;
            return tex;
        }

        static Texture2D RenderPortrait(BountyDefinition def)
        {
            if (!Application.isPlaying) return null;
            EnsureStudio();
            var subject = Pose(def, 180f);   // face the camera
            var rig = subject.GetComponentInChildren<BountyRig>();
            float h = def.height;
            Vector3 head = rig != null && rig.Head != null ? rig.Head.position : subject.position + Vector3.up * h * 0.9f;
            // Head and shoulders, slightly from below like a mugshot.
            Vector3 look = head + Vector3.down * h * 0.015f;
            float frameH = h * 0.34f;
            float dist = frameH * 0.5f / Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            _cam.transform.position = look + subject.forward * dist + Vector3.down * h * 0.02f;
            _cam.transform.rotation = Quaternion.LookRotation(look - _cam.transform.position, Vector3.up);
            _cam.aspect = PortraitW / (float)PortraitH;
            float eyeY = _cam.WorldToViewportPoint(head + Vector3.up * h * 0.045f).y;

            var rt = RenderTexture.GetTemporary(PortraitW, PortraitH, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            _cam.targetTexture = rt;
            _cam.Render();
            _cam.targetTexture = null;
            RenderSettings.fog = fog;

            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var raw = new Texture2D(PortraitW, PortraitH, TextureFormat.RGBA32, false);
            raw.ReadPixels(new Rect(0, 0, PortraitW, PortraitH), 0, 0);
            raw.Apply(false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.Destroy(subject.gameObject);

            var result = Sketch(raw.GetPixels(), eyeY);
            UnityEngine.Object.Destroy(raw);
            return result;
        }

        /// <summary>Edge-detects the render into glowing cyan line art on a dark gradient, with a scan line across the eyes.</summary>
        static Texture2D Sketch(Color[] src, float eyeY)
        {
            int w = PortraitW, h = PortraitH, n = w * h;
            var lum = new float[n];
            var alpha = new float[n];
            bool hasAlpha = false;
            for (int i = 0; i < n; i++)
            {
                var c = src[i];
                alpha[i] = c.a;
                if (c.a < 0.99f) hasAlpha = true;
                lum[i] = (c.r * 0.3f + c.g * 0.59f + c.b * 0.11f);
            }
            if (!hasAlpha)   // the pipeline dropped alpha: derive the silhouette from brightness
                for (int i = 0; i < n; i++) alpha[i] = Mathf.Clamp01(lum[i] * 12f);

            float Sobel(float[] a, int x, int y)
            {
                float P(int dx, int dy) => a[Mathf.Clamp(y + dy, 0, h - 1) * w + Mathf.Clamp(x + dx, 0, w - 1)];
                float gx = -P(-1, -1) - 2f * P(-1, 0) - P(-1, 1) + P(1, -1) + 2f * P(1, 0) + P(1, 1);
                float gy = -P(-1, -1) - 2f * P(0, -1) - P(1, -1) + P(-1, 1) + 2f * P(0, 1) + P(1, 1);
                return Mathf.Sqrt(gx * gx + gy * gy);
            }

            // Tone-map luminance so dark and bright models both give lines.
            float max = 0.0001f;
            for (int i = 0; i < n; i++) if (alpha[i] > 0.5f) max = Mathf.Max(max, lum[i]);
            for (int i = 0; i < n; i++) lum[i] = Mathf.Sqrt(Mathf.Clamp01(lum[i] / max)) * alpha[i];

            var edge = new float[n];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float e = Sobel(lum, x, y) * 1.25f + Sobel(alpha, x, y) * 0.9f;
                edge[y * w + x] = Mathf.Clamp01((e - 0.17f) * 1.5f);
            }
            // Soft glow = blurred edges
            var glow = new float[n];
            const int R = 3;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float s = 0f;
                int c = 0;
                for (int dy = -R; dy <= R; dy += 2)
                for (int dx = -R; dx <= R; dx += 2)
                {
                    int xx = Mathf.Clamp(x + dx, 0, w - 1), yy = Mathf.Clamp(y + dy, 0, h - 1);
                    s += edge[yy * w + xx];
                    c++;
                }
                glow[y * w + x] = s / c;
            }

            var navyTop = new Color(0.055f, 0.1f, 0.15f);
            var navyBottom = new Color(0.03f, 0.055f, 0.085f);
            var maroon = new Color(0.16f, 0.035f, 0.06f);
            var line = new Color(0.82f, 0.95f, 1f);
            var cyan = new Color(0.3f, 0.75f, 1f);
            int eyeRow = Mathf.Clamp(Mathf.RoundToInt(eyeY * h), 2, h - 3);
            var outPx = new Color[n];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                float u = x / (float)(w - 1), v = y / (float)(h - 1);
                var bg = Color.Lerp(navyBottom, navyTop, v);
                bg = Color.Lerp(bg, maroon, Mathf.SmoothStep(0.45f, 1f, u) * 0.55f);
                float vig = 1f - 0.35f * Mathf.Pow(Mathf.Abs(u - 0.45f) * 1.6f, 2f);
                bg *= vig;
                var c = bg + cyan * (lum[i] * 0.07f) + cyan * (glow[i] * 0.55f) + line * edge[i];
                if (y == eyeRow || y == eyeRow + 1)
                {
                    float k = y == eyeRow ? 0.55f : 0.25f;
                    c = Color.Lerp(c, cyan * 1.2f, k);
                }
                c.a = 1f;
                outPx[i] = c;
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Portrait", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            tex.SetPixels(outPx);
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D Blank()
        {
            var t = new Texture2D(4, 5, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
            var px = new Color[20];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0.04f, 0.08f, 0.12f);
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        // ================================================================== live 3D scan

        /// <summary>A live render of a rotating bounty model. Call <see cref="Update"/> every frame and Dispose when done.</summary>
        public sealed class Scan : IDisposable
        {
            public RenderTexture Texture { get; private set; }
            public float Yaw;
            Transform _subject;
            readonly float _height;
            bool _disposed;

            internal Scan(BountyDefinition def, int width, int height)
            {
                _height = def.height;
                Texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "HSC Scan" };
                Texture.Create();
                _subject = Pose(def, 180f);
                Yaw = 180f;
                Frame(width / (float)height);
                _cam.targetTexture = Texture;
                _cam.enabled = true;
            }

            void Frame(float aspect)
            {
                _cam.aspect = aspect;
                var center = _subject.position + Vector3.up * _height * 0.5f;
                float frameH = _height * 1.18f;
                float dist = frameH * 0.5f / Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                _cam.transform.position = center + Vector3.back * dist + Vector3.up * _height * 0.05f;
                _cam.transform.rotation = Quaternion.LookRotation(center - _cam.transform.position, Vector3.up);
            }

            /// <summary>Spins the model (degrees per second) plus any extra drag rotation.</summary>
            public void Update(float spinSpeed, float dragDegrees)
            {
                if (_disposed || _subject == null) return;
                Yaw += spinSpeed * Time.unscaledDeltaTime + dragDegrees;
                _subject.localRotation = Quaternion.Euler(0f, Yaw, 0f);
            }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                if (_cam != null && _cam.targetTexture == Texture) { _cam.enabled = false; _cam.targetTexture = null; }
                if (_subject != null) UnityEngine.Object.Destroy(_subject.gameObject);
                if (Texture != null) { Texture.Release(); UnityEngine.Object.Destroy(Texture); }
                if (_activeScan == this) _activeScan = null;
            }
        }

        /// <summary>Starts a live 3D scan of a bounty (only one at a time).</summary>
        public static Scan BeginScan(BountyDefinition def, int width = 560, int height = 700)
        {
            if (!Application.isPlaying || def == null) return null;
            EnsureStudio();
            _activeScan?.Dispose();
            _activeScan = new Scan(def, width, height);
            return _activeScan;
        }
    }
}
