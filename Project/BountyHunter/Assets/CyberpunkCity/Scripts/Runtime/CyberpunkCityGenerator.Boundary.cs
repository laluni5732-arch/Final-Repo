using UnityEngine;

namespace CyberpunkCity
{
    public partial class CyberpunkCityGenerator
    {
        // =====================================================================================
        //  City limits: a wall round the whole city so nobody walks or drives off the map
        // =====================================================================================

        [Header("City Limits")]
        [Tooltip("Build a wall round the outside of the city (just past the outermost road) so players can't walk, " +
                 "drive or jump off the edge of the map.")]
        public bool cityLimitWall = true;
        [Range(4f, 30f), Tooltip("Height of the visible wall in metres. An invisible barrier above it goes up much higher.")]
        public float cityLimitWallHeight = 11f;

        /// <summary>Gap between the outermost road's edge and the inside face of the wall.</summary>
        const float WallGap = 1.6f;
        const float WallThick = 1.2f;
        /// <summary>Unity's built-in "Ignore Raycast" layer: blocks movement, invisible to rays (minimap scan, weapons).</summary>
        const int IgnoreRaycastLayer = 2;

        /// <summary>
        /// The area inside the city-limit wall (X / Z, relative to the generator), whether or not the wall is built.
        /// The full map and minimap cover this area.
        /// </summary>
        public Rect PlayableBounds
        {
            get
            {
                float p = blockSize + 2f * sidewalkWidth + roadWidth;
                float hx = (blocksX + 2 * outskirtRings) * p * 0.5f + roadWidth * 0.5f + WallGap;
                float hz = (blocksZ + 2 * outskirtRings) * p * 0.5f + roadWidth * 0.5f + WallGap;
                return new Rect(-hx, -hz, hx * 2f, hz * 2f);
            }
        }

        void BuildBoundary()
        {
            if (!cityLimitWall) return;
            var area = PlayableBounds;
            float H = cityLimitWallHeight;
            var concrete = Props != null && Props.concreteDark != null ? Props.concreteDark : ConcreteMat;
            var panels = Props != null && Props.metalPanels != null ? Props.metalPanels : DarkMetal;
            var stripes = HazardStripes();
            var beacon = _lib.blinkRed != null && _lib.blinkRed.Length > 0 ? _lib.blinkRed[0] : _lib.taillight;
            var glow = _lib.taillight != null ? _lib.taillight : beacon;
            var holo = LimitField();

            var wallRoot = Child("City Limits");
            for (int side = 0; side < 4; side++)
            {
                // Side 0 = south (-Z), 1 = east (+X), 2 = north (+Z), 3 = west (-X); n points into the city.
                Vector3 a, c, n;
                switch (side)
                {
                    case 0: a = new Vector3(area.xMin, 0f, area.yMin); c = new Vector3(area.xMax, 0f, area.yMin); n = Vector3.forward; break;
                    case 1: a = new Vector3(area.xMax, 0f, area.yMin); c = new Vector3(area.xMax, 0f, area.yMax); n = Vector3.left; break;
                    case 2: a = new Vector3(area.xMax, 0f, area.yMax); c = new Vector3(area.xMin, 0f, area.yMax); n = Vector3.back; break;
                    default: a = new Vector3(area.xMin, 0f, area.yMax); c = new Vector3(area.xMin, 0f, area.yMin); n = Vector3.right; break;
                }
                var dir = (c - a).normalized;
                float len = Vector3.Distance(a, c);
                float rot = YRot(n);
                // The wall's centre line sits half its thickness outside the playable edge.
                var mid = (a + c) * 0.5f - n * (WallThick * 0.5f);
                var b = new CityMeshBuilder();

                // Main wall (long sides run along dir; extended so the corners close).
                var size = side % 2 == 0 ? new Vector3(len + WallThick * 2f, H, WallThick) : new Vector3(WallThick, H, len + WallThick * 2f);
                b.AddBox(mid + Vector3.up * (H * 0.5f), size, 0f, concrete, concrete, null, new Vector2(4f, 4f), Vector2.zero);
                // Metal panelling on the inside face above the barrier, hazard band, jersey barrier at its foot.
                var face = (a + c) * 0.5f + n * 0.02f;
                AddPanel(b, panels, face + Vector3.up * (3.1f + (H - 3.6f) * 0.5f), n, len, H - 3.6f, Vector2.zero, new Vector2(len / 3f, (H - 3.6f) / 3f));
                AddPanel(b, stripes, face + n * 0.01f + Vector3.up * 2.7f, n, len, 0.55f, Vector2.zero, new Vector2(len / 1.1f, 1f));
                var jersey = side % 2 == 0 ? new Vector3(len, 0.9f, 0.7f) : new Vector3(0.7f, 0.9f, len);
                b.AddBox((a + c) * 0.5f + n * 0.35f + Vector3.up * 0.45f, jersey, 0f, ConcreteMat, ConcreteMat, null, new Vector2(3f, 3f), Vector2.zero);
                var lip = side % 2 == 0 ? new Vector3(len, 0.14f, 0.95f) : new Vector3(0.95f, 0.14f, len);
                b.AddBox((a + c) * 0.5f + n * 0.47f + Vector3.up * 0.97f, lip, 0f, ConcreteMat, ConcreteMat, null, new Vector2(3f, 3f), Vector2.zero);
                // Coping with a red glow strip along the top.
                var cap = side % 2 == 0 ? new Vector3(len + WallThick * 2f, 0.35f, WallThick + 0.4f) : new Vector3(WallThick + 0.4f, 0.35f, len + WallThick * 2f);
                b.AddBox(mid + Vector3.up * (H + 0.17f), cap, DarkMetal);
                var strip = side % 2 == 0 ? new Vector3(len, 0.08f, 0.08f) : new Vector3(0.08f, 0.08f, len);
                b.AddBox(face + n * 0.2f + Vector3.up * (H - 0.1f), strip, glow);

                // Pylons with blinking beacons and seam ribs between them.
                float pylonGap = 48f;
                int pylons = Mathf.Max(2, Mathf.RoundToInt(len / pylonGap) + 1);
                for (int k = 0; k < pylons; k++)
                {
                    var p = a + dir * (len * k / (pylons - 1)) + n * 0.45f;
                    b.AddBox(p + Vector3.up * ((H + 3.5f) * 0.5f), new Vector3(1.3f, H + 3.5f, 1.3f), DarkMetal, rot);
                    _streetSolid.AddBox(p + Vector3.up * ((H + 3.5f) * 0.5f), new Vector3(1.32f, H + 3.5f, 1.32f), rot);
                    b.AddBox(p + Vector3.up * (H + 3.75f), new Vector3(0.5f, 0.5f, 0.5f), beacon, rot);
                    b.AddBox(p + n * 0.66f + Vector3.up * (H * 0.5f + 1.5f), new Vector3(0.6f, H - 3f, 0.04f), glow, rot);
                }
                for (float s = 6f; s < len - 3f; s += 6f)
                    b.AddBox(a + dir * s + n * 0.05f + Vector3.up * (3.1f + (H - 3.6f) * 0.5f), new Vector3(0.18f, H - 3.6f, 0.1f), DarkMetal, rot);

                // A faint holographic curtain above the wall (two-sided): the city ends here.
                if (holo != null)
                    AddPanel(b, holo, (a + c) * 0.5f - n * 0.3f + Vector3.up * (H + 13f), n, len, 24f, Vector2.zero, new Vector2(len / 24f, 3f));

                var go = Commit(b, "City Limit Wall " + "SENW"[side], wallRoot, Vector3.zero, false);
                if (go == null || !addColliders) continue;
                // What you bump into: the wall and its barrier...
                var wall = go.AddComponent<BoxCollider>();
                var csize = side % 2 == 0 ? new Vector3(len + WallThick * 2f, H + 0.5f, WallThick + 1.2f) : new Vector3(WallThick + 1.2f, H + 0.5f, len + WallThick * 2f);
                wall.center = mid - n * 0.6f + Vector3.up * ((H + 0.5f) * 0.5f);
                wall.size = csize;
                var foot = go.AddComponent<BoxCollider>();
                foot.center = (a + c) * 0.5f + n * 0.47f + Vector3.up * 0.52f;
                foot.size = side % 2 == 0 ? new Vector3(len, 1.04f, 0.95f) : new Vector3(0.95f, 1.04f, len);
                // ...and an invisible barrier far above it, so nothing gets over (not seen by rays or the map scan).
                var blocker = new GameObject("City Limit Barrier " + "SENW"[side]) { layer = IgnoreRaycastLayer };
                blocker.transform.SetParent(wallRoot, false);
                var bc = blocker.AddComponent<BoxCollider>();
                bc.center = wall.center + Vector3.up * 300f;
                bc.size = new Vector3(csize.x, 600f, csize.z);
            }

            // "CITY LIMIT" signs on the inside, every few hundred metres.
            for (int side = 0; side < 4; side++)
            {
                var n = Normals[(side + 2) % 4];   // facing into the city
                float span = side % 2 == 0 ? area.width : area.height;
                // Halfway between two pylons, near 18%, 50% and 82% along the side.
                int gaps = Mathf.Max(1, Mathf.RoundToInt(span / 48f));
                float gap = span / gaps;
                for (float f = 0.18f; f < 0.95f; f += 0.32f)
                {
                    float s = (Mathf.Floor(f * gaps) + 0.5f) * gap / span;
                    Vector3 p = side switch
                    {
                        0 => new Vector3(area.xMin + span * s, 0f, area.yMin),
                        1 => new Vector3(area.xMax, 0f, area.yMin + span * s),
                        2 => new Vector3(area.xMax - span * s, 0f, area.yMax),
                        _ => new Vector3(area.xMin, 0f, area.yMax - span * s),
                    };
                    LimitSign(wallRoot, p + n * 0.1f + Vector3.up * (H * 0.55f + 1.2f), n);
                }
            }
        }

        /// <summary>The faint red scanline field above the wall (a dimmer copy of the hologram material).</summary>
        Material LimitField()
        {
            if (_lib.holograms == null || _lib.holograms.Length == 0 || _lib.holograms[0] == null) return null;
            var m = new Material(_lib.holograms[0]) { name = "City Limit Field" };
            var c = new Color(1f, 0.16f, 0.12f) * 0.55f;
            c.a = 0.35f;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (!saveGeneratedObjects) m.hideFlags = HideFlags.DontSave;
            _generatedAssets.Add(m);
            return m;
        }

        /// <summary>Yellow / black diagonal stripes, tiled along the wall.</summary>
        Material HazardStripes()
        {
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true)
            {
                name = "Hazard Stripes", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, anisoLevel = 4,
            };
            var px = new Color32[N * N];
            var yellow = new Color32(214, 162, 18, 255);
            var black = new Color32(18, 18, 20, 255);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                    px[y * N + x] = ((x + y) / (N / 2)) % 2 == 0 ? yellow : black;
            tex.SetPixels32(px);
            tex.Apply(true, false);
            var basis = Props != null && Props.paintYellow != null ? Props.paintYellow : _lib.paint;
            var m = new Material(basis) { name = "Hazard Stripes" };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", Vector2.one);
            if (!saveGeneratedObjects) { tex.hideFlags = HideFlags.DontSave; m.hideFlags = HideFlags.DontSave; }
            _generatedAssets.Add(tex);
            _generatedAssets.Add(m);
            return m;
        }

        /// <summary>A lit "CITY LIMIT" sign on the inside of the wall.</summary>
        void LimitSign(Transform parent, Vector3 center, Vector3 facing)
        {
            var go = new GameObject("City Limit Sign", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center, Quaternion.LookRotation(-facing, Vector3.up));
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(900f, 260f);
            rt.localScale = Vector3.one * 0.01f;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<UnityEngine.UI.CanvasScaler>().dynamicPixelsPerUnit = 3f;
            var red = new Color(1f, 0.22f, 0.2f);
            var bg = Devices.DeviceUI.Img(rt, new Color(0.02f, 0.02f, 0.025f, 0.95f), null, "Back");
            Devices.DeviceUI.FillParent(bg.rectTransform);
            Devices.DeviceUI.FillParent(Devices.DeviceUI.Img(rt, red, Devices.DeviceUI.Border2, "Frame").rectTransform);
            var title = Devices.DeviceUI.Text(rt, "CITY LIMIT", Devices.DeviceFonts.Heavy, 110, new Color(1f, 0.55f, 0.5f), TextAnchor.MiddleCenter, false, "Title");
            Devices.DeviceUI.FillParent(title.rectTransform, 10f, 10f, 10f, 90f);
            Devices.DeviceUI.AddGlow(title, red, 1f);
            var sub = Devices.DeviceUI.Text(rt, Devices.DeviceUI.Track("NO ACCESS BEYOND THIS POINT"), Devices.DeviceFonts.Display, 36, red, TextAnchor.MiddleCenter, false, "Line");
            Devices.DeviceUI.FillParent(sub.rectTransform, 10f, 175f, 10f, 20f);
        }
    }
}
