using System;
using System.Collections.Generic;
using Bounties;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Characters
{
    /// <summary>Puts a character's model in the world: scaled to its height, feet on the ground, animated procedurally.</summary>
    public static class CharacterModels
    {
        /// <summary>Instantiates <paramref name="def"/>'s model under <paramref name="parent"/>. Returns the rig (null for a placeholder).</summary>
        public static BountyRig Spawn(CharacterDefinition def, Transform parent, float stride = 0.6f, float heightOverride = 0f) =>
            Spawn(def != null ? def.model : null, def != null ? def.modelYaw : 0f, parent, stride,
                heightOverride > 0f ? heightOverride : def != null ? def.height : 1.8f);

        /// <summary>
        /// Instantiates any rigged human <paramref name="model"/> under <paramref name="parent"/>, scaled to
        /// <paramref name="height"/> and standing on it. <paramref name="yaw"/> turns it to face the parent's forward;
        /// <see cref="float.NaN"/> works it out from the shoulders.
        /// </summary>
        public static BountyRig Spawn(GameObject model, float yaw, Transform parent, float stride, float height)
        {
            GameObject go;
            if (model != null)
            {
                go = UnityEngine.Object.Instantiate(model, parent);
                go.name = "Model";
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.name = "Model (placeholder)";
                go.transform.SetParent(parent, false);
            }
            var tf = go.transform;
            tf.localPosition = Vector3.zero;
            tf.localRotation = Quaternion.identity;
            if (float.IsNaN(yaw)) yaw = FacingYaw(go, parent);
            tf.localRotation = Quaternion.Euler(0f, yaw, 0f);
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(c);
                else UnityEngine.Object.DestroyImmediate(c);
            }
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                var b = Bounds(rs);
                if (b.size.y > 0.01f) tf.localScale *= height / b.size.y;
                b = Bounds(rs);
                tf.position += Vector3.up * (parent.position.y - b.min.y);
            }
            if (model == null) return null;
            var rig = go.AddComponent<BountyRig>();
            rig.Hunch = 0f;
            rig.AlwaysPose = true;
            rig.Stride = Mathf.Max(0.3f, height * stride / 1.8f);
            rig.Init(parent, null);
            return rig;
        }

        /// <summary>
        /// How far to turn a model (about the parent's up) so it faces the parent's forward, worked out from which
        /// side its left and right shoulders are on. 0 when the bones can't be found.
        /// </summary>
        static float FacingYaw(GameObject go, Transform parent)
        {
            Transform l = null, r = null;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (l == null && (n == "upperarm_l" || n == "leftarm" || n == "mixamorig:leftarm" || n == "l_upperarm" || n == "upperarm.l")) l = t;
                if (r == null && (n == "upperarm_r" || n == "rightarm" || n == "mixamorig:rightarm" || n == "r_upperarm" || n == "upperarm.r")) r = t;
            }
            if (l == null || r == null) return 0f;
            var right = parent.InverseTransformDirection(r.position - l.position);
            var fwd = Vector3.Cross(right, Vector3.up);
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-6f) return 0f;
            return -Vector3.SignedAngle(Vector3.forward, fwd, Vector3.up);
        }

        static Bounds Bounds(Renderer[] rs)
        {
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }
    }

    /// <summary>
    /// Renders characters for the select screen: a live, slowly turning full-body preview and head-and-shoulders
    /// portraits for the cards. Models stand in a hidden studio far below the world on <see cref="Layer"/>, which only
    /// the studio cameras see.
    /// </summary>
    public static class CharacterStudio
    {
        public const int Layer = 30;
        static readonly Vector3 Origin = new Vector3(0f, -6000f, 0f);

        static GameObject _root;
        static Camera _previewCam, _portraitCam;
        static Material _floorMat;
        static readonly Dictionary<CharacterDefinition, Texture> Portraits = new Dictionary<CharacterDefinition, Texture>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _root = null;
            _previewCam = _portraitCam = null;
            _floorMat = null;
            Portraits.Clear();
        }

        static void Ensure()
        {
            if (_root != null) { Exclude(); return; }
            _root = new GameObject("Character Studio") { hideFlags = HideFlags.DontSave };
            _root.transform.position = Origin;
            _previewCam = MakeCamera("Preview Camera", 30f);
            _portraitCam = MakeCamera("Portrait Camera", 22f);
            _portraitCam.enabled = false;

            AddLight(new Vector3(1.8f, 3.0f, -3.4f), new Color(1f, 0.96f, 0.92f), 16f, 16f);   // key
            AddLight(new Vector3(-2.6f, 2.2f, -1.6f), new Color(0.45f, 0.8f, 1f), 9f, 12f);    // cyan fill
            AddLight(new Vector3(0.4f, 2.8f, 2.6f), new Color(1f, 0.35f, 0.45f), 14f, 12f);    // magenta rim
            AddLight(new Vector3(0f, 0.4f, -2.2f), new Color(0.6f, 0.7f, 0.9f), 3f, 6f);       // bounce from the floor

            // Glowing ring on the floor.
            var floor = GameObject.CreatePrimitive(PrimitiveType.Quad);
            floor.name = "Floor Ring";
            UnityEngine.Object.Destroy(floor.GetComponent<Collider>());
            floor.transform.SetParent(_root.transform, false);
            floor.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            floor.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            floor.transform.localScale = Vector3.one * 2.6f;
            floor.layer = Layer;
            _floorMat = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave, mainTexture = RingTexture() };
            floor.GetComponent<Renderer>().sharedMaterial = _floorMat;
            Exclude();
        }

        static Camera MakeCamera(string name, float fov)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            var cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.025f, 0.035f, 0.055f, 1f);
            cam.cullingMask = 1 << Layer;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 40f;
            cam.fieldOfView = fov;
            cam.allowHDR = false;
            cam.allowMSAA = true;
            cam.enabled = false;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            data.renderShadows = false;
            data.requiresDepthTexture = false;
            data.requiresColorTexture = false;
            return cam;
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

        static void Exclude()
        {
            foreach (var c in Camera.allCameras)
                if (c != _previewCam && c != _portraitCam) c.cullingMask &= ~(1 << Layer);
        }

        static Texture2D RingTexture()
        {
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float r = new Vector2(x - n * 0.5f + 0.5f, y - n * 0.5f + 0.5f).magnitude / (n * 0.5f);
                float ring = Mathf.Exp(-Mathf.Pow((r - 0.82f) / 0.035f, 2f));
                float pool = Mathf.Clamp01(1f - r) * 0.35f;
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(ring + pool));
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        static void SetLayer(GameObject go)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Transform Stand(CharacterDefinition def, float yaw, out BountyRig rig)
        {
            var holder = new GameObject("Character " + (def != null ? def.displayName : "?"));
            holder.transform.SetParent(_root.transform, false);
            holder.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            rig = CharacterModels.Spawn(def, holder.transform);
            SetLayer(holder);
            if (rig != null) rig.ApplyNow();
            return holder.transform;
        }

        // ================================================================== portraits

        /// <summary>Head-and-shoulders portrait: the character's own portrait texture, or one rendered from its model.</summary>
        public static Texture Portrait(CharacterDefinition def, Color background)
        {
            if (def == null) return null;
            if (def.portrait != null) return def.portrait;
            if (Portraits.TryGetValue(def, out var cached) && cached != null) return cached;
            Texture tex = null;
            try { tex = RenderPortrait(def, background); }
            catch (Exception e) { Debug.LogException(e); }
            Portraits[def] = tex;
            return tex;
        }

        static Texture RenderPortrait(CharacterDefinition def, Color background)
        {
            if (!Application.isPlaying) return null;
            Ensure();
            var subject = Stand(def, 180f + 18f, out var rig);
            float h = def.height;
            var head = rig != null && rig.Head != null ? rig.Head.position : subject.position + Vector3.up * h * 0.88f;
            var look = head + Vector3.down * h * 0.05f;
            float frameH = Mathf.Max(0.55f, h * 0.42f);
            float dist = frameH * 0.5f / Mathf.Tan(_portraitCam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            _portraitCam.transform.position = look + Vector3.back * dist + Vector3.up * h * 0.02f;
            _portraitCam.transform.rotation = Quaternion.LookRotation(look - _portraitCam.transform.position, Vector3.up);
            _portraitCam.aspect = 0.8f;
            _portraitCam.backgroundColor = background;
            var rt = new RenderTexture(256, 320, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Portrait " + def.displayName, hideFlags = HideFlags.DontSave };
            rt.Create();
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            _portraitCam.targetTexture = rt;
            _portraitCam.Render();
            _portraitCam.targetTexture = null;
            RenderSettings.fog = fog;
            subject.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(subject.gameObject);
            return rt;
        }

        /// <summary>Frees the rendered portraits (they're recreated when needed).</summary>
        public static void ReleasePortraits()
        {
            foreach (var t in Portraits.Values)
                if (t is RenderTexture rt && rt != null) { rt.Release(); UnityEngine.Object.Destroy(rt); }
            Portraits.Clear();
        }

        // ================================================================== live preview

        /// <summary>A live render of one character slowly turning on a podium. Dispose when done.</summary>
        public sealed class Preview : IDisposable
        {
            public RenderTexture Texture { get; private set; }
            public CharacterDefinition Character { get; private set; }
            public float Yaw = 180f;
            Transform _subject;
            BountyRig _rig;

            internal Preview(int width, int height)
            {
                Texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Character Preview", hideFlags = HideFlags.DontSave };
                Texture.Create();
                _previewCam.targetTexture = Texture;
                _previewCam.aspect = width / (float)height;
                _previewCam.enabled = true;
            }

            /// <summary>Shows another character.</summary>
            public void Show(CharacterDefinition def)
            {
                if (def == Character && _subject != null) return;
                Character = def;
                if (_subject != null) UnityEngine.Object.Destroy(_subject.gameObject);
                _subject = Stand(def, Yaw, out _rig);
                if (_floorMat != null) _floorMat.color = def != null ? Color.Lerp(def.accent, Color.white, 0.35f) : Color.white;
                // Frame the whole body, a bit of floor below and room above the head.
                float h = def != null ? def.height : 1.8f;
                float frameH = Mathf.Max(1.5f, h) * 1.28f;
                var center = _subject.position + Vector3.up * Mathf.Max(1.5f, h) * 0.5f;
                float dist = frameH * 0.5f / Mathf.Tan(_previewCam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                _previewCam.transform.position = center + Vector3.back * dist + Vector3.up * h * 0.1f;
                _previewCam.transform.rotation = Quaternion.LookRotation(center - _previewCam.transform.position, Vector3.up);
            }

            /// <summary>Spins the model (degrees per second) plus any drag rotation.</summary>
            public void Update(float spinSpeed, float dragDegrees)
            {
                if (_subject == null) return;
                Yaw += spinSpeed * Time.unscaledDeltaTime + dragDegrees;
                _subject.localRotation = Quaternion.Euler(0f, Yaw, 0f);
                if (_rig != null) _rig.MoveSpeed = 0f;   // breathing idle
            }

            public void Dispose()
            {
                if (_previewCam != null && _previewCam.targetTexture == Texture) { _previewCam.enabled = false; _previewCam.targetTexture = null; }
                if (_subject != null) UnityEngine.Object.Destroy(_subject.gameObject);
                if (Texture != null) { Texture.Release(); UnityEngine.Object.Destroy(Texture); }
                Texture = null;
            }
        }

        public static Preview BeginPreview(int width = 760, int height = 940)
        {
            if (!Application.isPlaying) return null;
            Ensure();
            return new Preview(width, height);
        }
    }
}
