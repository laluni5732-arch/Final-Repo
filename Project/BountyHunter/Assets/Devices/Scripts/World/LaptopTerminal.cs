using CyberpunkCity;
using UnityEngine;
using UnityEngine.UI;

namespace Devices
{
    /// <summary>
    /// A laptop in the world: the terminal HSC issued for bounty work. Look at it and press E (or click) to open it;
    /// it runs only HSC's own app (<see cref="DeviceScreen.LaptopApps"/>), straight into the bounty board. Every other
    /// app lives on the holo armband.
    /// <see cref="Create"/> builds a complete laptop (body, lit screen showing the HSC logo, screen glow);
    /// or add this component to your own laptop model (it needs a collider).
    /// The city generator places one on the apartment's kitchen counter.
    /// </summary>
    public class LaptopTerminal : CityInteractable
    {
        [Tooltip("Optional: app to open straight away (by name), e.g. \"HSC\" or \"Bank\". Empty = home screen.")]
        public string openApp = "";
        public string prompt = "Use HSC terminal";

        /// <summary>Every LaptopTerminal in the world (the city is DontSave, so FindObjectsByType can't see them).</summary>
        public static readonly System.Collections.Generic.List<LaptopTerminal> All = new System.Collections.Generic.List<LaptopTerminal>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRegistry() => All.Clear();

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);

        public override string Prompt => prompt;

        public override void Interact() => DeviceScreen.Open(DeviceKind.Laptop, string.IsNullOrEmpty(openApp) ? null : openApp);

        static Material _body, _deck, _pad, _screenMat, _strip;

        /// <summary>
        /// Builds a laptop standing on a surface at <paramref name="position"/>; the user sits on the -Z side of
        /// <paramref name="rotation"/> (the keyboard faces them, the screen faces them).
        /// </summary>
        public static LaptopTerminal Create(Transform parent, Vector3 position, Quaternion rotation)
        {
            var go = new GameObject("HSC Laptop");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            var lt = go.AddComponent<LaptopTerminal>();
            lt.BuildVisual();
            // "H" (home) on the minimap.
            GameHUD.MinimapMarker.Add(go, GameHUD.MinimapIcon.Square, new Color(0.37f, 0.83f, 1f), "H", "Home", size: 20f, priority: 20).category = GameHUD.MapCategory.Home;
            return lt;
        }

        static void EnsureMaterials()
        {
            if (_body != null) return;
            _body = GameHUD.ItemPickup.MakeMat(new Color(0.13f, 0.14f, 0.16f), Color.black, 0.62f, 0.85f);
            _deck = GameHUD.ItemPickup.MakeMat(new Color(0.035f, 0.04f, 0.05f), Color.black, 0.35f, 0.2f);
            _pad = GameHUD.ItemPickup.MakeMat(new Color(0.2f, 0.21f, 0.24f), Color.black, 0.7f, 0.7f);
            _screenMat = GameHUD.ItemPickup.MakeMat(new Color(0.01f, 0.02f, 0.03f), new Color(0.02f, 0.06f, 0.09f), 0.9f, 0f);
            _strip = GameHUD.ItemPickup.MakeMat(new Color(0.1f, 0.4f, 0.5f), new Color(0.25f, 1.4f, 2f), 0.5f, 0f);
        }

        void BuildVisual()
        {
            EnsureMaterials();
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            const float W = 0.34f, D = 0.235f, T = 0.016f;

            // Base, keyboard deck, keys backlight, trackpad
            Part(transform, cube, _body, new Vector3(0f, T * 0.5f, 0f), new Vector3(W, T, D));
            Part(transform, cube, _deck, new Vector3(0f, T + 0.0005f, 0.028f), new Vector3(W - 0.03f, 0.002f, 0.105f));
            for (int r = 0; r < 5; r++)
                Part(transform, cube, _strip, new Vector3(0f, T + 0.0016f, -0.012f + r * 0.02f), new Vector3(W - 0.05f, 0.0004f, 0.0012f));
            Part(transform, cube, _pad, new Vector3(0f, T + 0.0003f, -0.072f), new Vector3(0.1f, 0.001f, 0.062f));

            // Lid, hinged at the back edge and tilted back a little.
            var lid = new GameObject("Lid").transform;
            lid.SetParent(transform, false);
            lid.localPosition = new Vector3(0f, T, D * 0.5f - 0.004f);
            lid.localRotation = Quaternion.Euler(14f, 0f, 0f);
            const float LH = 0.225f;
            Part(lid, cube, _body, new Vector3(0f, LH * 0.5f, 0.0035f), new Vector3(W, LH, 0.007f));
            var scr = Part(lid, quad, _screenMat, new Vector3(0f, LH * 0.5f + 0.004f, -0.0003f), new Vector3(W - 0.02f, LH - 0.026f, 1f));
            scr.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            BuildScreenCanvas(lid, new Vector3(0f, LH * 0.5f + 0.004f, -0.0012f), new Vector2(W - 0.02f, LH - 0.026f));

            // Screen glow on the counter / backsplash
            var lightGo = new GameObject("Screen Glow");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.14f, -0.12f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.45f, 0.82f, 1f);
            l.intensity = 0.7f;
            l.range = 1.3f;
            l.shadows = LightShadows.None;

            // Interaction volume (the crosshair ray hits triggers; bullets ignore them).
            var box = gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 0.1f, 0.02f);
            box.size = new Vector3(W + 0.06f, 0.22f, D + 0.08f);
        }

        static Transform Part(Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 scale)
        {
            var go = new GameObject("Part");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        /// <summary>World-space canvas on the display: the HSC idle screen.</summary>
        static void BuildScreenCanvas(Transform lid, Vector3 center, Vector2 sizeMeters)
        {
            const float ppm = 1000f;   // canvas units per metre
            var go = new GameObject("Screen UI", typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(lid, false);
            rt.localPosition = center;
            rt.localRotation = Quaternion.identity;
            rt.localScale = Vector3.one / ppm;
            rt.sizeDelta = sizeMeters * ppm;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 4f;

            var cyan = DeviceUI.Hex("#9fe6ff");
            DeviceUI.Img(rt, DeviceUI.Hex("#06111b"), null, "Bg").rectTransform.FillParent();
            DeviceUI.Img(rt, cyan.Alpha(0.08f), DeviceUI.GradientV, "Wash").rectTransform.FillParent();
            var top = DeviceUI.Text(rt, DeviceUI.Track("CIVIL PROTECTION // ACTIVE NETWORK"), DeviceFonts.Display, 7, cyan.Alpha(0.7f), TextAnchor.UpperLeft);
            top.rectTransform.FillParent(12f, 10f, 0f, 0f);
            var logo = DeviceUI.Text(rt, "HSC", DeviceFonts.Heavy, 62, DeviceUI.Hex("#d9f6ff"), TextAnchor.MiddleCenter);
            logo.rectTransform.FillParent(0f, 0f, 0f, 30f);
            var sub = DeviceUI.Text(rt, DeviceUI.Track("HUMAN SYSTEMS CHECK"), DeviceFonts.Display, 10, Color.white, TextAnchor.MiddleCenter);
            sub.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -32f), new Vector2(300f, 20f));
            var line = DeviceUI.Img(rt, cyan.Alpha(0.8f), DeviceUI.GradientH, "Line");
            line.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -48f), new Vector2(240f, 1.5f));
            var cta = DeviceUI.Text(rt, DeviceUI.Track("HUNTER TERMINAL  //  PRESS E"), DeviceFonts.Display, 7, cyan, TextAnchor.LowerCenter);
            cta.rectTransform.FillParent(0f, 0f, 0f, 14f);
        }
    }
}
