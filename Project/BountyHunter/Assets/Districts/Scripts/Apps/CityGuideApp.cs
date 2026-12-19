using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Districts
{
    /// <summary>
    /// City Guide: the nearest hospitals, precincts, shops, garages, dealerships, hotels, your home and your cars,
    /// sorted by distance with a compass direction, one tap to set a map waypoint. Reads the same place markers the
    /// minimap and the city map (M) use, so anything that adds a <see cref="MinimapMarker"/> with a
    /// <see cref="MapCategory"/> shows up here too.
    /// </summary>
    public class CityGuideApp : DeviceApp
    {
        public override string Name => "City Guide";
        public override string Description => "Nearest places, set a waypoint";
        public override AppGlyph Glyph => AppGlyph.Map;
        public override Color AccentColor => Accent;
        public override int Order => 30;
        public override Color BackgroundColor => Bg;

        static readonly Color Accent = DeviceUI.Hex("#3ee0c4"), Bg = DeviceUI.Hex("#030a0b"), PanelBg = DeviceUI.Hex("#081314"),
                              Border = DeviceUI.Hex("#17363a"), TextMain = DeviceUI.Hex("#dcf5f1"), TextDim = DeviceUI.Hex("#6f9a96");

        /// <summary>What the guide lists, in order. Add a row here to list another marker category.</summary>
        static readonly (MapCategory cat, string name, Color color)[] Categories =
        {
            (MapCategory.Hsc, "HSC Headquarters", new Color(0.25f, 0.85f, 1f)),
            (MapCategory.Hospital, "Hospitals", new Color(1f, 0.3f, 0.35f)),
            (MapCategory.Police, "Police", new Color(0.35f, 0.6f, 1f)),
            (MapCategory.Shop, "Shops", new Color(1f, 0.74f, 0.22f)),
            (MapCategory.Garage, "Garages", new Color(0.3f, 0.55f, 1f)),
            (MapCategory.Mechanic, "Mechanics", new Color(1f, 0.55f, 0.2f)),
            (MapCategory.Dealership, "Car dealers", new Color(1f, 0.82f, 0.3f)),
            (MapCategory.MyCars, "Your cars", new Color(0.4f, 1f, 0.75f)),
            (MapCategory.Home, "Home", new Color(0.37f, 0.83f, 1f)),
            (MapCategory.Hotel, "Hotels", new Color(1f, 0.72f, 0.35f)),
            (MapCategory.Casino, "Casino", new Color(1f, 0.8f, 0.3f)),
            (MapCategory.Property, "Houses for sale", new Color(0.6f, 1f, 0.6f)),
        };

        const int MaxRows = 12;

        int _selected;
        RectTransform _list, _catHost;
        Text _waypoint, _listTitle;
        Button _clear;
        readonly List<(Image bg, Text label, Text count)> _cats = new List<(Image, Text, Text)>();
        readonly List<(MinimapMarker m, Text dist)> _rows = new List<(MinimapMarker, Text)>();
        readonly List<(MinimapMarker m, float d)> _found = new List<(MinimapMarker, float)>();
        float _nextRefresh;

        static int _lastSelected;   // reopen on the same tab

        public override void OnOpen()
        {
            _selected = Mathf.Clamp(_lastSelected, 0, Categories.Length - 1);

            var header = DeviceUI.Img(Root, DeviceUI.Hex("#020707"), null, "Header");
            header.rectTransform.TopStrip(0f, 92f);
            var icon = DeviceUI.Img(header.transform, Color.white, AppIcons.Get(AppGlyph.Map, Accent), "Icon");
            icon.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(60f, 60f));
            var logo = DeviceUI.Text(header.transform, "CITY GUIDE", DeviceFonts.Heavy, 32, TextMain, TextAnchor.MiddleLeft);
            logo.rectTransform.FillParent(118f, 0f, 0f, 16f);
            DeviceUI.AddGlow(logo, Accent, 0.5f);
            var tag = DeviceUI.Text(header.transform, DeviceUI.Track("NEAREST PLACES // LIVE"), DeviceFonts.Display, 10, TextDim, TextAnchor.LowerLeft);
            tag.rectTransform.FillParent(120f, 0f, 0f, 14f);

            _waypoint = DeviceUI.Text(header.transform, "", DeviceFonts.Body, 19, TextDim, TextAnchor.MiddleRight);
            _waypoint.rectTransform.FillParent(0f, 0f, 236f, 0f);
            _clear = DeviceUI.Button(header.transform, DeviceUI.Track("CLEAR"), ButtonLook.Outline(TextDim, PanelBg), () =>
            {
                MapWaypoint.Clear();
                Refresh(true);
            }, DeviceFonts.Display, 11, "Clear Waypoint");
            ((RectTransform)_clear.transform).Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-40f, 0f), new Vector2(170f, 44f));
            var line = DeviceUI.Img(header.transform, Accent.Alpha(0.5f), DeviceUI.GradientH, "Line");
            line.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1500f, 1f));

            var body = DeviceUI.Rect(Root, "Body").FillParent(0f, 92f, 0f, 0f);

            // Categories (left)
            _catHost = DeviceUI.Rect(body, "Categories");
            _catHost.anchorMin = Vector2.zero;
            _catHost.anchorMax = new Vector2(0f, 1f);
            _catHost.pivot = new Vector2(0f, 1f);
            _catHost.offsetMin = new Vector2(40f, 30f);
            _catHost.offsetMax = new Vector2(40f + 360f, -26f);
            DeviceUI.VStack(_catHost, 6f);
            for (int i = 0; i < Categories.Length; i++)
            {
                int index = i;
                var row = DeviceUI.Rect(_catHost, "Category " + Categories[i].name);
                row.Layout(52f);
                var bg = DeviceUI.Img(row, PanelBg, DeviceUI.Chamfer, "Bg");
                bg.rectTransform.FillParent();
                bg.type = Image.Type.Sliced;
                var dot = DeviceUI.Img(row, Categories[i].color, DeviceUI.Circle, "Dot");
                dot.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(12f, 12f));
                var label = DeviceUI.Text(row, Categories[i].name, DeviceFonts.BodyBold, 21, TextMain, TextAnchor.MiddleLeft);
                label.rectTransform.FillParent(48f, 0f, 60f, 0f);
                var count = DeviceUI.Text(row, "", DeviceFonts.Display, 14, TextDim, TextAnchor.MiddleRight);
                count.rectTransform.FillParent(0f, 0f, 22f, 0f);
                DeviceUI.Clickable(row, () => Select(index));
                _cats.Add((bg, label, count));
            }

            // Places (right)
            var panel = DeviceUI.Panel(body, PanelBg, Border, "Places", DeviceUI.Chamfer);
            panel.rectTransform.FillParent(40f + 360f + 24f, 30f, 40f, 26f);
            _listTitle = DeviceUI.Text(panel.transform, "", DeviceFonts.Display, 11, Accent, TextAnchor.UpperLeft);
            _listTitle.rectTransform.FillParent(30f, 24f, 0f, 0f);
            _list = DeviceUI.Rect(panel.transform, "List").FillParent(18f, 58f, 18f, 18f);

            MapWaypoint.Changed += MarkDirty;
            Select(_selected);
        }

        public override void OnClose() => MapWaypoint.Changed -= MarkDirty;

        public override void OnUpdate()
        {
            if (Time.unscaledTime >= _nextRefresh) Refresh(false);
        }

        void MarkDirty() => _nextRefresh = 0f;

        void Select(int index)
        {
            _selected = _lastSelected = index;
            for (int i = 0; i < _cats.Count; i++)
            {
                bool on = i == index;
                _cats[i].bg.color = on ? Color.Lerp(PanelBg, Categories[i].color, 0.22f) : PanelBg;
                _cats[i].label.color = on ? Color.white : TextMain;
            }
            Refresh(true);
        }

        // ================================================================== data

        static Vector3 PlayerPos(out bool ok)
        {
            var pc = CityPlayerController.Active;
            ok = pc != null;
            return ok ? pc.transform.position : Vector3.zero;
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        static void Collect(MapCategory cat, Vector3 from, List<(MinimapMarker m, float d)> into)
        {
            into.Clear();
            foreach (var m in MinimapMarker.All)
            {
                if (m == null || m.category != cat) continue;
                into.Add((m, Flat(m.transform.position, from)));
            }
            into.Sort((a, b) => a.d.CompareTo(b.d));
        }

        void Refresh(bool rebuild)
        {
            _nextRefresh = Time.unscaledTime + 0.5f;
            var pos = PlayerPos(out bool ok);

            // Waypoint in the header
            if (MapWaypoint.Active)
            {
                string label = string.IsNullOrEmpty(MapWaypoint.Label) ? "Waypoint" : MapWaypoint.Label;
                _waypoint.text = ok ? $"{label}  <color=#{ColorUtility.ToHtmlStringRGB(Accent)}>{Distance(Flat(MapWaypoint.Position, pos))} {Bearing(pos, MapWaypoint.Position)}</color>"
                                    : label;
            }
            else _waypoint.text = "No waypoint set";
            _clear.gameObject.SetActive(MapWaypoint.Active);

            // Category counts
            var scratch = new List<(MinimapMarker, float)>();
            for (int i = 0; i < Categories.Length; i++)
            {
                Collect(Categories[i].cat, pos, scratch);
                _cats[i].count.text = scratch.Count > 0 ? scratch.Count.ToString() : "-";
            }

            var c = Categories[_selected];
            Collect(c.cat, pos, _found);
            _listTitle.text = DeviceUI.Track(c.name.ToUpperInvariant() + (ok ? "  ·  NEAREST FIRST" : ""));

            // Rebuild the rows when the order changed, otherwise just update the distances.
            int shown = Mathf.Min(MaxRows, _found.Count);
            if (!rebuild && shown == _rows.Count)
                for (int i = 0; i < shown; i++)
                    if (_rows[i].m != _found[i].m) { rebuild = true; break; }
            if (rebuild) BuildRows(c.color, shown);
            for (int i = 0; i < _rows.Count && i < _found.Count; i++)
            {
                var m = _found[i].m;
                if (m == null) continue;
                _rows[i].dist.text = ok ? $"{Distance(_found[i].d)}  <color=#{ColorUtility.ToHtmlStringRGB(TextDim)}>{Bearing(pos, m.transform.position)}</color>" : "";
            }
        }

        void BuildRows(Color color, int shown)
        {
            DeviceUI.Clear(_list);
            _rows.Clear();
            if (shown == 0)
            {
                var none = DeviceUI.Text(_list, "Nothing like that on the network yet.\nExplore the city: places you find show up here and on the map (" +
                                                Keybinds.Name(GameAction.WorldMap) + ").",
                                         DeviceFonts.Body, 20, TextDim, TextAnchor.UpperLeft, true);
                none.rectTransform.FillParent(12f, 6f, 12f, 0f);
                return;
            }
            float rowH = Mathf.Min(64f, (_list.rect.height > 1f ? _list.rect.height : 640f) / Mathf.Max(6, shown) - 4f);
            for (int i = 0; i < shown; i++)
            {
                var m = _found[i].m;
                var row = DeviceUI.Rect(_list, "Place " + i);
                row.TopStrip(i * (rowH + 4f), rowH);
                var bg = DeviceUI.Img(row, i % 2 == 0 ? Color.white.Alpha(0.025f) : Color.clear, null, "Bg");
                bg.rectTransform.FillParent();
                var dot = DeviceUI.Img(row, color, DeviceUI.Circle, "Dot");
                dot.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(10f, 10f));
                string name = string.IsNullOrEmpty(m.label) ? Categories[_selected].name : m.label;
                var p = m.transform.position;
                string zone = CityZones.HasLayout ? CityZones.DefinitionAt(p).displayName : "";
                var label = DeviceUI.Text(row, $"{name}  <color=#{ColorUtility.ToHtmlStringRGB(TextDim)}>{zone}</color>", DeviceFonts.BodyBold, 20, TextMain, TextAnchor.MiddleLeft);
                label.rectTransform.FillParent(38f, 0f, 420f, 0f);
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.verticalOverflow = VerticalWrapMode.Truncate;
                var dist = DeviceUI.Text(row, "", DeviceFonts.Body, 19, TextMain, TextAnchor.MiddleRight);
                dist.rectTransform.FillParent(0f, 0f, 200f, 0f);
                var marker = m;
                var go = DeviceUI.Button(row, DeviceUI.Track("WAYPOINT"), ButtonLook.Outline(Accent, PanelBg), () => SetWaypoint(marker, name), DeviceFonts.Display, 11, "Waypoint");
                ((RectTransform)go.transform).Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-8f, 0f), new Vector2(176f, Mathf.Min(44f, rowH - 8f)));
                _rows.Add((m, dist));
            }
        }

        void SetWaypoint(MinimapMarker m, string name)
        {
            if (m == null) { DeviceSounds.Deny(); return; }
            MapWaypoint.Set(m.transform.position, name);
            DeviceSounds.Success();
            Device?.Toast("Waypoint set: " + name, Accent);
            Refresh(false);
        }

        static string Distance(float d) => d >= 1000f ? (d / 1000f).ToString("0.0") + " km" : Mathf.RoundToInt(d) + " m";

        static readonly string[] Compass = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        static string Bearing(Vector3 from, Vector3 to)
        {
            float dx = to.x - from.x, dz = to.z - from.z;
            if (dx * dx + dz * dz < 4f) return "here";
            float deg = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
            if (deg < 0f) deg += 360f;
            return Compass[Mathf.RoundToInt(deg / 45f) % 8];
        }
    }
}
