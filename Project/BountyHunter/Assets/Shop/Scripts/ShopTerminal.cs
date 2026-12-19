using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Shop
{
    /// <summary>
    /// A shop kiosk in the world: look at it and press E (or click) to open the <see cref="ShopWindow"/>.
    /// <see cref="Create"/> builds a complete vending kiosk (lit screen, neon trim, sign) with a "$" minimap marker;
    /// or add this component to your own model (it needs a collider) and assign a catalog.
    /// The city generator puts one just inside every shop interior and one in the apartment tower lobby.
    /// </summary>
    public class ShopTerminal : CityInteractable
    {
        [Tooltip("What this kiosk sells. Empty = the default catalog (Resources/Shop/DefaultCatalog).")]
        public ShopCatalog catalog;
        [Tooltip("Text after [E]. Empty = \"Shop: <shop name>\".")]
        public string prompt = "";

        public ShopCatalog Catalog => catalog != null ? catalog : ShopCatalog.Default;

        public override string Prompt => !string.IsNullOrEmpty(prompt) ? prompt : "Shop: " + (Catalog != null ? Catalog.shopName : "Kiosk");

        public override void Interact()
        {
            if (ShopWindow.LastClosedFrame == Time.frameCount || DeviceScreen.IsOpen) return;   // the E that just closed it
            ShopWindow.Open(Catalog, PlayerInventory.Local);
        }

        // ================================================================== procedural kiosk

        static Material _body, _trim, _screen, _slot;
        static readonly Dictionary<Color, Material> Glow = new Dictionary<Color, Material>();

        /// <summary>
        /// Builds a kiosk standing on the floor at <paramref name="floorPosition"/>, its screen facing
        /// <paramref name="facing"/> (towards the customer).
        /// </summary>
        public static ShopTerminal Create(Transform parent, Vector3 floorPosition, Vector3 facing, ShopCatalog catalog = null)
        {
            facing.y = 0f;
            if (facing.sqrMagnitude < 1e-4f) facing = Vector3.forward;
            var go = new GameObject("Shop Kiosk");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(floorPosition, Quaternion.LookRotation(facing.normalized, Vector3.up));
            var t = go.AddComponent<ShopTerminal>();
            t.catalog = catalog;
            var cat = t.Catalog;
            var accent = cat != null ? cat.accent.WithAlpha(1f) : new Color(1f, 0.71f, 0.28f);
            t.BuildVisual(accent, cat != null ? cat.shopName : "SHOP");
            MinimapMarker.Add(go, MinimapIcon.Dot, accent, "$", cat != null ? cat.shopName : "Shop", size: 20f, priority: 10).category = MapCategory.Shop;
            return t;
        }

        static void EnsureMaterials()
        {
            if (_body != null) return;
            // Powder-coated, not mirror-like: glossy metal reflects whole billboards from the city's reflection probe.
            _body = ItemPickup.MakeMat(new Color(0.07f, 0.08f, 0.095f), Color.black, 0.32f, 0.2f);
            _trim = ItemPickup.MakeMat(new Color(0.16f, 0.17f, 0.19f), Color.black, 0.42f, 0.45f);
            _screen = ItemPickup.MakeMat(new Color(0.01f, 0.015f, 0.02f), new Color(0.03f, 0.03f, 0.02f), 0.92f, 0f);
            _slot = ItemPickup.MakeMat(new Color(0.01f, 0.01f, 0.012f), Color.black, 0.3f, 0.2f);
        }

        static Material GlowMat(Color c)
        {
            if (!Glow.TryGetValue(c, out var m) || m == null)
                Glow[c] = m = ItemPickup.MakeMat(c * 0.3f, c * 1.15f, 0.5f, 0f);   // keeps its colour under bloom
            return m;
        }

        // Front of the kiosk is local +Z. Size: 0.9 wide, 2.25 tall, 0.7 deep.
        void BuildVisual(Color accent, string shopName)
        {
            EnsureMaterials();
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var glow = GlowMat(accent);
            var back = Quaternion.Euler(0f, 180f, 0f);   // quads and canvases face -Z by default

            Part(cube, _trim, new Vector3(0f, 0.04f, 0f), new Vector3(0.94f, 0.08f, 0.74f));                 // plinth
            Part(cube, _body, new Vector3(0f, 1.03f, 0f), new Vector3(0.9f, 1.9f, 0.7f));                    // cabinet
            Part(cube, _trim, new Vector3(0f, 2.12f, 0f), new Vector3(0.96f, 0.26f, 0.76f));                 // sign box
            Part(cube, glow, new Vector3(0f, 2.12f, 0.382f), new Vector3(0.9f, 0.2f, 0.01f));                // sign face
            for (int s = -1; s <= 1; s += 2)
                Part(cube, glow, new Vector3(s * 0.452f, 1.03f, 0.352f), new Vector3(0.022f, 1.86f, 0.022f));  // neon edges

            Part(cube, _trim, new Vector3(0f, 1.36f, 0.355f), new Vector3(0.7f, 0.86f, 0.02f));              // screen bezel
            Part(quad, _screen, new Vector3(0f, 1.36f, 0.367f), new Vector3(0.62f, 0.78f, 1f), back);        // screen
            Part(cube, _slot, new Vector3(0f, 0.5f, 0.355f), new Vector3(0.56f, 0.18f, 0.03f));              // dispenser
            Part(cube, glow, new Vector3(0f, 0.62f, 0.366f), new Vector3(0.5f, 0.012f, 0.01f));
            Part(cube, _trim, new Vector3(0.27f, 0.86f, 0.372f), new Vector3(0.12f, 0.15f, 0.04f));          // card reader
            Part(cube, glow, new Vector3(0.27f, 0.9f, 0.393f), new Vector3(0.07f, 0.02f, 0.005f));

            ScreenCanvas(new Vector3(0f, 1.36f, 0.369f), new Vector2(0.62f, 0.78f), back, accent, shopName);
            SignCanvas(new Vector3(0f, 2.12f, 0.389f), new Vector2(0.9f, 0.2f), back, shopName);

            var lightGo = new GameObject("Kiosk Glow");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.7f, 0.7f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = Color.Lerp(accent, Color.white, 0.3f);
            l.intensity = 1.1f;
            l.range = 2.6f;
            l.shadows = LightShadows.None;

            // Solid: blocks the player, catches the interaction ray.
            var box = gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1.125f, 0f);
            box.size = new Vector3(0.94f, 2.25f, 0.74f);
        }

        void Part(Mesh mesh, Material mat, Vector3 pos, Vector3 scale, Quaternion? rot = null)
        {
            var go = new GameObject("Part");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            if (mesh.name.StartsWith("Quad")) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        RectTransform WorldCanvas(string name, Vector3 center, Vector2 sizeMeters, Quaternion rot)
        {
            const float ppm = 1000f;   // canvas units per metre
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var rt = (RectTransform)go.transform;
            rt.SetParent(transform, false);
            rt.localPosition = center;
            rt.localRotation = rot;
            rt.localScale = Vector3.one / ppm;
            rt.sizeDelta = sizeMeters * ppm;
            go.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
            return rt;
        }

        void ScreenCanvas(Vector3 center, Vector2 size, Quaternion rot, Color accent, string shopName)
        {
            var rt = WorldCanvas("Screen UI", center, size, rot);
            DeviceUI.Img(rt, new Color(0.03f, 0.025f, 0.02f), null, "Bg").rectTransform.FillParent();
            DeviceUI.Img(rt, accent.Alpha(0.1f), DeviceUI.GradientV, "Wash").rectTransform.FillParent();
            var top = DeviceUI.Text(rt, DeviceUI.Track("SELF SERVICE // OPEN 24/7"), DeviceFonts.Display, 18, accent.Alpha(0.75f), TextAnchor.UpperCenter);
            top.rectTransform.FillParent(10f, 34f, 10f, 0f);
            var ring = DeviceUI.Img(rt, accent.Alpha(0.9f), DeviceUI.Ring, "Ring");
            ring.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(230f, 230f));
            var dollar = DeviceUI.Text(rt, "$", DeviceFonts.Heavy, 150, Color.Lerp(accent, Color.white, 0.35f), TextAnchor.MiddleCenter);
            dollar.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(300f, 260f));
            var name = DeviceUI.Text(rt, (shopName ?? "SHOP").ToUpperInvariant(), DeviceFonts.Heavy, 52, Color.white, TextAnchor.MiddleCenter, true);
            name.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(560f, 130f));
            var line = DeviceUI.Img(rt, accent.Alpha(0.85f), DeviceUI.GradientH, "Line");
            line.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -170f), new Vector2(420f, 3f));
            var sub = DeviceUI.Text(rt, DeviceUI.Track("AMMO · MEDS · HARDWARE"), DeviceFonts.Display, 20, accent, TextAnchor.MiddleCenter);
            sub.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -205f), new Vector2(600f, 40f));
            var cta = DeviceUI.Text(rt, DeviceUI.Track("PRESS E  //  " + Bank.BankName.ToUpperInvariant() + " ACCEPTED"), DeviceFonts.Display, 16, accent.Alpha(0.8f), TextAnchor.LowerCenter);
            cta.rectTransform.FillParent(0f, 0f, 0f, 30f);
        }

        void SignCanvas(Vector3 center, Vector2 size, Quaternion rot, string shopName)
        {
            var rt = WorldCanvas("Sign UI", center, size, rot);
            var t = DeviceUI.Text(rt, DeviceUI.Track((shopName ?? "SHOP").ToUpperInvariant()), DeviceFonts.Heavy, 90, new Color(0.06f, 0.04f, 0.02f), TextAnchor.MiddleCenter);
            t.rectTransform.FillParent();
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 20;
            t.resizeTextMaxSize = 90;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
        }
    }
}
