using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GameHUD
{
    /// <summary>
    /// Opens the city map with the City Map key (M by default). Added to the player with the minimap.
    /// </summary>
    [DisallowMultipleComponent]
    public class WorldMap : MonoBehaviour
    {
        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            if (OverlayWindow.IsOpen || !OverlayWindow.CanOpenFromKey()) return;
            if (Keybinds.Down(GameAction.WorldMap, allowMouse: false)) OverlayWindow.Open<WorldMapScreen>();
#endif
        }
    }

    /// <summary>
    /// The full city map: the whole city inside the city-limit wall seen from above (the satellite view,
    /// <see cref="SatelliteMap"/>, or the minimap's street plan), every place on it
    /// (home, shops, car dealerships, public garages, your cars, the tracked bounty, co-op friends) with a legend,
    /// and waypoints. Scroll to zoom, drag to pan, right-click to set / clear a waypoint, click a legend row to jump
    /// to the next place of that kind. Pauses the game when playing alone.
    /// </summary>
    public class WorldMapScreen : OverlayWindow
    {
        protected override bool PauseWorld => true;
        protected override GameAction? ToggleKey => GameAction.WorldMap;
        protected override int SortingOrder => 64;

        const float SideW = 370f, Margin = 36f, TopY = 104f, BottomY = 64f;
        static Color Accent => HUDTheme.Accent;
        static Color FriendColor => GameColors.Ally;

        static float _savedZoom = 1.4f;
        static readonly HashSet<MapCategory> Hidden = new HashSet<MapCategory>();
        /// <summary>The flat street plan instead of the satellite picture (the VIEW button).</summary>
        static bool _streetView;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetMapStatics() { _savedZoom = 1.4f; Hidden.Clear(); _streetView = false; }

        Text _viewLabel;
        int _shown = -1;   // 0 street plan, 1 satellite
        readonly List<(Image img, Color color, bool locked)> _zoneTints = new List<(Image, Color, bool)>();

        RectTransform _viewport, _content, _markerLayer, _player, _cone, _tooltip, _focusRing, _scaleBar;
        RawImage _map;
        Text _status, _tooltipText, _coords, _waypointText, _scaleLabel;
        Button _clearWaypoint;
        Vector2 _center;       // world X / Z at the middle of the view
        float _zoom = 1.4f;    // UI pixels per metre
        Rect _world;
        bool _hasWorld, _dragging;
        Vector2 _dragFrom, _dragCenter, _pressAt;
        float _lastClick = -10f, _focusT;
        Vector3 _focusAt;

        sealed class View
        {
            public RectTransform rt;
            public Image icon;
            public Text glyph;
            public MinimapIcon shape = (MinimapIcon)(-1);
            public string text;
        }

        readonly Dictionary<MinimapMarker, View> _views = new Dictionary<MinimapMarker, View>();
        readonly List<MinimapMarker> _stale = new List<MinimapMarker>();
        readonly List<View> _friends = new List<View>();

        sealed class LegendRow
        {
            public MapCategory cat;
            public RectTransform rt;
            public Image icon, eye;
            public Text name, count, eyeLabel;
            public int cycle;
        }
        readonly List<LegendRow> _legend = new List<LegendRow>();

        static readonly (MapCategory cat, string name, MinimapIcon icon, Color color)[] Categories =
        {
            (MapCategory.Home, "HOME", MinimapIcon.Square, new Color(0.37f, 0.83f, 1f)),
            (MapCategory.Hsc, "HSC HEADQUARTERS", MinimapIcon.Diamond, new Color(0.25f, 0.85f, 1f)),
            (MapCategory.Shop, "SHOPS", MinimapIcon.Dot, new Color(1f, 0.74f, 0.22f)),
            (MapCategory.Dealership, "CAR DEALERSHIPS", MinimapIcon.Car, new Color(1f, 0.82f, 0.3f)),
            (MapCategory.Garage, "PUBLIC GARAGES", MinimapIcon.Square, new Color(0.3f, 0.55f, 1f)),
            (MapCategory.Mechanic, "MECHANIC SHOPS", MinimapIcon.Square, new Color(1f, 0.55f, 0.2f)),
            (MapCategory.MyCars, "YOUR CARS", MinimapIcon.Car, new Color(0.4f, 1f, 0.75f)),
            (MapCategory.Bounty, "TRACKED BOUNTY", MinimapIcon.Diamond, new Color(1f, 0.25f, 0.3f)),
            (MapCategory.Police, "POLICE STATIONS", MinimapIcon.Square, new Color(0.35f, 0.6f, 1f)),
            (MapCategory.Hospital, "HOSPITALS", MinimapIcon.Square, new Color(1f, 0.3f, 0.35f)),
            (MapCategory.Hotel, "HOTELS", MinimapIcon.Square, new Color(1f, 0.72f, 0.35f)),
            (MapCategory.Casino, "CASINO", MinimapIcon.Diamond, new Color(1f, 0.8f, 0.3f)),
            (MapCategory.Property, "HOUSES FOR SALE", MinimapIcon.Square, new Color(0.6f, 1f, 0.6f)),
            (MapCategory.Quest, "SIDE QUESTS", MinimapIcon.Diamond, new Color(1f, 0.78f, 0.25f)),
            (MapCategory.Taxi, "TAXI STANDS", MinimapIcon.Square, new Color(1f, 0.86f, 0.2f)),
            (MapCategory.Waypoint, "WAYPOINT", MinimapIcon.Pin, MapWaypoint.Tint),
        };

        // ================================================================== build

        protected override void Build(RectTransform screen)
        {
            DeviceUI.Img(screen, new Color(0.008f, 0.012f, 0.022f, 0.985f), null, "Dim", raycast: true).rectTransform.FillParent();

            var title = DeviceUI.Text(screen, "CITY MAP", DeviceFonts.Heavy, 34, HUDTheme.TextMain, TextAnchor.UpperLeft);
            title.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Margin, -28f), new Vector2(600f, 44f));
            DeviceUI.AddGlow(title, Accent, 0.45f);
            var sub = DeviceUI.Text(screen, DeviceUI.Track("DISTRICTS  //  POLICE  //  HOSPITALS  //  HOTELS  //  SHOPS  //  GARAGES  //  YOUR CARS"), DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperLeft);
            sub.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Margin + 2f, -72f), new Vector2(900f, 20f));

            // ---- viewport (left): the map, clipped
            var frame = HUDTheme.Img("Map Frame", screen, HUDTheme.Panel, new Color(0.02f, 0.027f, 0.04f, 1f)).rectTransform;
            frame.anchorMin = Vector2.zero;
            frame.anchorMax = Vector2.one;
            frame.offsetMin = new Vector2(Margin, BottomY);
            frame.offsetMax = new Vector2(-(SideW + Margin * 2f), -TopY);
            _viewport = HUDTheme.Rect("Viewport", frame).Fill(3f);
            _viewport.gameObject.AddComponent<RectMask2D>();
            _content = HUDTheme.Rect("Content", _viewport).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _map = HUDTheme.Rect("Map", _content).gameObject.AddComponent<RawImage>();
            _map.raycastTarget = false;
            _map.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one);
            _zoneLayer = HUDTheme.Rect("Districts", _content).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            BuildZones();
            _markerLayer = HUDTheme.Rect("Markers", _content).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _focusRing = HUDTheme.Img("Focus", _content, Minimap.CircleSprite, Color.white.WithAlpha(0f)).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 60f));
            _cone = HUDTheme.Img("View Cone", _content, Minimap.ConeSprite, Accent.WithAlpha(0.28f)).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(80f, 60f));
            _player = HUDTheme.Rect("Player", _content).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f));
            HUDTheme.Img("Outline", _player, Minimap.PlayerArrowSprite, new Color(0f, 0f, 0f, 0.9f)).rectTransform.Fill(-3f);
            HUDTheme.Img("Fill", _player, Minimap.PlayerArrowSprite, Color.white).rectTransform.Fill();
            HUDTheme.Img("Frame", frame, HUDTheme.Frame, Accent.WithAlpha(0.45f)).rectTransform.Fill();

            _status = DeviceUI.Text(_viewport, "", DeviceFonts.Display, 16, Accent, TextAnchor.MiddleCenter);
            _status.rectTransform.FillParent();

            // Compass and scale bar inside the view.
            var north = DeviceUI.Text(frame, "N\n▲", DeviceFonts.Display, 14, Accent, TextAnchor.UpperCenter);
            north.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -12f), new Vector2(30f, 44f));
            DeviceUI.Shadow(north, 1.5f);
            _scaleBar = HUDTheme.Img("Scale", frame, null, HUDTheme.TextMain.WithAlpha(0.8f)).rectTransform
                .Place(Vector2.zero, Vector2.zero, new Vector2(18f, 20f), new Vector2(100f, 3f));
            _scaleLabel = DeviceUI.Text(frame, "", DeviceFonts.Display, 11, HUDTheme.TextMain, TextAnchor.LowerLeft);
            _scaleLabel.rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(18f, 27f), new Vector2(200f, 18f));
            DeviceUI.Shadow(_scaleLabel, 1.5f);

            // Hover tooltip.
            _tooltip = HUDTheme.Img("Tooltip", _viewport, HUDTheme.Panel, new Color(0.02f, 0.03f, 0.05f, 0.94f)).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), Vector2.zero, new Vector2(280f, 34f));
            HUDTheme.Img("Frame", _tooltip, HUDTheme.Frame, Accent.WithAlpha(0.6f)).rectTransform.Fill();
            _tooltipText = DeviceUI.Text(_tooltip, "", DeviceFonts.BodyBold, 17, HUDTheme.TextMain, TextAnchor.MiddleLeft);
            _tooltipText.rectTransform.FillParent(12f, 0f, 10f, 0f);
            _tooltip.gameObject.SetActive(false);

            BuildSide(screen);

            var k = HUDTheme.Hex(Accent);
            var hint = DeviceUI.Text(screen,
                $"<color=#{k}>SCROLL</color>  zoom     <color=#{k}>DRAG</color>  pan     <color=#{k}>RIGHT-CLICK</color>  set / clear waypoint     " +
                $"<color=#{k}>CLICK A LEGEND ROW</color>  find the next one     <color=#{k}>{Keybinds.Name(GameAction.WorldMap)}</color> / <color=#{k}>ESC</color>  close",
                DeviceFonts.Body, 17, HUDTheme.TextDim, TextAnchor.MiddleLeft);
            hint.rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(Margin, 14f), new Vector2(1500f, 36f));

            // Start centred on the player at the last zoom.
            var me = PlayerWorld();
            _center = new Vector2(me.x, me.z);
            _zoom = _savedZoom;
        }

        void BuildSide(RectTransform screen)
        {
            var side = HUDTheme.Img("Side", screen, HUDTheme.Panel, HUDTheme.PanelBg).rectTransform;
            side.anchorMin = new Vector2(1f, 0f);
            side.anchorMax = new Vector2(1f, 1f);
            side.pivot = new Vector2(1f, 0.5f);
            side.offsetMin = new Vector2(-(SideW + Margin), BottomY);
            side.offsetMax = new Vector2(-Margin, -TopY);
            HUDTheme.Img("Frame", side, HUDTheme.Frame, Accent.WithAlpha(0.3f)).rectTransform.Fill();

            var you = DeviceUI.Text(side, DeviceUI.Track("YOU ARE HERE"), DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperLeft);
            you.rectTransform.TopStrip(18f, 18f, 20f, 20f);
            _coords = DeviceUI.Text(side, "", DeviceFonts.BodyBold, 19, HUDTheme.TextMain, TextAnchor.UpperLeft);
            _coords.rectTransform.TopStrip(38f, 26f, 20f, 20f);
            var center = DeviceUI.Button(side, DeviceUI.Track("CENTER ON ME"), ButtonLook.Outline(Accent, HUDTheme.PanelBg), CenterOnPlayer, DeviceFonts.Display, 11);
            ((RectTransform)center.transform).TopStrip(72f, 34f, 20f, SideW * 0.5f + 4f);
            var view = DeviceUI.Button(side, "", ButtonLook.Outline(Accent, HUDTheme.PanelBg), () => _streetView = !_streetView, DeviceFonts.Display, 11);
            ((RectTransform)view.transform).TopStrip(72f, 34f, SideW * 0.5f + 4f, 20f);
            _viewLabel = view.GetComponentInChildren<Text>();

            var legendTitle = DeviceUI.Text(side, DeviceUI.Track("LEGEND"), DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperLeft);
            legendTitle.rectTransform.TopStrip(128f, 18f, 20f, 20f);
            float y = 152f;
            foreach (var (cat, name, icon, legendColor) in Categories)
            {
                // Palette roles (Options > Accessibility) for the coloured-by-meaning entries.
                var color = cat == MapCategory.Bounty ? GameColors.Enemy : cat == MapCategory.Waypoint ? GameColors.Waypoint : legendColor;
                var row = new LegendRow { cat = cat };
                row.rt = DeviceUI.Rect(side, "Legend " + cat).TopStrip(y, 36f, 14f, 14f);
                var bg = DeviceUI.Img(row.rt, new Color(1f, 1f, 1f, 0f), null, "Bg");
                bg.rectTransform.FillParent();
                row.icon = HUDTheme.Img("Icon", row.rt, Minimap.IconSprite(icon), color);
                row.icon.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(22f, 0f), new Vector2(24f, 24f));
                row.name = DeviceUI.Text(row.rt, name, DeviceFonts.BodyBold, 18, HUDTheme.TextMain, TextAnchor.MiddleLeft);
                row.name.rectTransform.FillParent(46f, 0f, 120f, 0f);
                row.count = DeviceUI.Text(row.rt, "", DeviceFonts.Display, 13, HUDTheme.TextDim, TextAnchor.MiddleRight);
                row.count.rectTransform.FillParent(0f, 0f, 76f, 0f);
                var c = row;
                DeviceUI.Clickable(row.rt, () => FocusNext(c), bg, new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0.06f));
                // Show / hide toggle.
                var eyeRt = DeviceUI.Rect(row.rt, "Toggle").Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-6f, 0f), new Vector2(58f, 26f));
                row.eye = DeviceUI.Img(eyeRt, Accent.WithAlpha(0.15f), DeviceUI.Chamfer, "Bg");
                row.eye.rectTransform.FillParent();
                row.eyeLabel = DeviceUI.Text(eyeRt, "ON", DeviceFonts.Display, 11, Accent, TextAnchor.MiddleCenter);
                row.eyeLabel.rectTransform.FillParent();
                DeviceUI.Clickable(eyeRt, () => ToggleCategory(c));
                _legend.Add(row);
                y += 38f;
            }

            var wpTitle = DeviceUI.Text(side, DeviceUI.Track("WAYPOINT"), DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperLeft);
            wpTitle.rectTransform.TopStrip(y + 18f, 18f, 20f, 20f);
            _waypointText = DeviceUI.Text(side, "", DeviceFonts.Body, 18, HUDTheme.TextMain, TextAnchor.UpperLeft, wrap: true);
            _waypointText.rectTransform.TopStrip(y + 40f, 50f, 20f, 20f);
            _clearWaypoint = DeviceUI.Button(side, DeviceUI.Track("CLEAR WAYPOINT"), ButtonLook.Outline(MapWaypoint.Tint, HUDTheme.PanelBg), MapWaypoint.Clear, DeviceFonts.Display, 11);
            ((RectTransform)_clearWaypoint.transform).TopStrip(y + 96f, 34f, 20f, 20f);
            RefreshLegendToggles();
        }

        // ================================================================== update

        protected override void Update()
        {
            base.Update();
            if (Closing) return;
            float dt = Time.unscaledDeltaTime;
            UpdateWorld();
            HandleInput(dt);
            ClampView();
            Layout();
            UpdateMarkers();
            UpdateSide();
            _focusT = Mathf.MoveTowards(_focusT, 0f, dt * 0.7f);
        }

        void UpdateWorld()
        {
            var mm = Minimap.Active;
            var baker = mm != null ? mm.Map : null;
            bool satellite = !_streetView && SatelliteMap.Ready;
            if (_viewLabel != null)
                _viewLabel.text = DeviceUI.Track(_streetView ? "SATELLITE VIEW"
                    : SatelliteMap.Busy ? "SATELLITE " + Mathf.RoundToInt(SatelliteMap.Progress * 100f) + "%"
                    : SatelliteMap.Ready ? "STREET PLAN" : "SATELLITE N/A");
            if (satellite)
            {
                if (_map.texture != SatelliteMap.Texture) _map.texture = SatelliteMap.Texture;
                _world = SatelliteMap.WorldRect;
                _hasWorld = true;
                _map.enabled = true;
                _status.text = "";
                ShowZoneTints(true);
            }
            else if (baker != null && baker.Done && baker.Texture != null)
            {
                ShowZoneTints(false);
                if (_map.texture != baker.Texture) _map.texture = baker.Texture;
                _world = baker.WorldRect;
                _hasWorld = true;
                _map.enabled = true;
                _status.text = "";
            }
            else
            {
                _map.enabled = false;
                _status.text = baker != null ? "SCANNING CITY  " + Mathf.RoundToInt(baker.Progress * 100f) + "%" : "NO MAP DATA";
                if (!_hasWorld)
                {
                    var me = PlayerWorld();
                    _world = new Rect(me.x - 800f, me.z - 800f, 1600f, 1600f);
                }
            }
        }

        float MinZoom
        {
            get
            {
                var size = _viewport.rect.size;
                if (_world.width < 1f || _world.height < 1f) return 0.2f;
                return Mathf.Min(size.x / _world.width, size.y / _world.height) * 0.92f;
            }
        }

        const float MaxZoom = 5f;

        void HandleInput(float dt)
        {
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if (mouse != null)
            {
                var screenPos = mouse.position.ReadValue();
                bool inside = RectTransformUtility.RectangleContainsScreenPoint(_viewport, screenPos, null);
                HUDTheme.ScreenToLocal(_viewport, screenPos, out var local);
                local -= _viewport.rect.center;   // relative to the middle of the view

                float scroll = mouse.scroll.ReadValue().y;
                if (inside && Mathf.Abs(scroll) > 0.01f) ZoomAt(local, Mathf.Pow(1.18f, Mathf.Sign(scroll)));

                if (mouse.leftButton.wasPressedThisFrame && inside)
                {
                    _dragging = true;
                    _dragFrom = local;
                    _pressAt = local;
                    _dragCenter = _center;
                }
                if (_dragging && mouse.leftButton.isPressed) _center = _dragCenter - (local - _dragFrom) / _zoom;
                if (_dragging && mouse.leftButton.wasReleasedThisFrame)
                {
                    _dragging = false;
                    if ((local - _pressAt).sqrMagnitude < 25f)
                    {
                        // A click (not a drag): double-click works like right-click.
                        if (Time.unscaledTime - _lastClick < 0.32f) { WaypointAt(local); _lastClick = -10f; }
                        else _lastClick = Time.unscaledTime;
                    }
                }
                if (inside && mouse.rightButton.wasPressedThisFrame) WaypointAt(local);
                Hover(inside, local);
            }
            if (kb != null)
            {
                var pan = Vector2.zero;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) pan.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) pan.y -= 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) pan.x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) pan.x += 1f;
                if (pan != Vector2.zero) _center += pan.normalized * (700f / _zoom) * dt;
                float z = 0f;
                if (Keybinds.Held(GameAction.MapZoomIn, false)) z += 1f;
                if (Keybinds.Held(GameAction.MapZoomOut, false)) z -= 1f;
                if (z != 0f) ZoomAt(Vector2.zero, Mathf.Pow(2.4f, z * dt));
            }
#endif
        }

        void ZoomAt(Vector2 local, float factor)
        {
            var worldUnder = _center + local / _zoom;
            _zoom = Mathf.Clamp(_zoom * factor, MinZoom, MaxZoom);
            _center = worldUnder - local / _zoom;
            _savedZoom = _zoom;
        }

        void ClampView()
        {
            _zoom = Mathf.Clamp(_zoom, MinZoom, MaxZoom);
            var half = _viewport.rect.size * 0.5f / _zoom;
            float x0 = _world.xMin + half.x, x1 = _world.xMax - half.x;
            float y0 = _world.yMin + half.y, y1 = _world.yMax - half.y;
            _center.x = x0 > x1 ? _world.center.x : Mathf.Clamp(_center.x, x0, x1);
            _center.y = y0 > y1 ? _world.center.y : Mathf.Clamp(_center.y, y0, y1);
        }

        Vector2 ToLocal(Vector3 world) => (new Vector2(world.x, world.z) - _center) * _zoom;

        // ================================================================== districts

        RectTransform _zoneLayer;
        readonly List<(Rect world, RectTransform rt)> _zoneRects = new List<(Rect, RectTransform)>();
        readonly List<(Vector3 world, RectTransform rt)> _zoneLabels = new List<(Vector3, RectTransform)>();

        /// <summary>Tinted areas for Downtown / Subs / Slums / Rich, with their names and levels (locked ones say so).</summary>
        void BuildZones()
        {
            if (!Districts.CityZones.HasLayout) return;
            int lvl = Districts.CityZones.LocalLevel;
            foreach (var (zone, rect) in Districts.CityZones.Regions)
            {
                var def = Districts.CityZones.Get(zone);
                bool locked = Districts.CityZones.IsLocked(zone);
                var img = HUDTheme.Img("District " + zone, _zoneLayer, null, def.color.WithAlpha(locked ? 0.2f : 0.09f));
                img.raycastTarget = false;
                _zoneTints.Add((img, def.color, locked));
                _zoneRects.Add((rect, img.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero)));
            }
            foreach (var def in Districts.CityZones.All)
            {
                bool any = false;
                foreach (var (z, _) in Districts.CityZones.Regions) if (z == def.id) { any = true; break; }
                if (!any) continue;
                bool locked = Districts.CityZones.IsLocked(def.id);
                var rt = HUDTheme.Rect("Label " + def.id, _zoneLayer).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420f, 90f));
                var name = DeviceUI.Text(rt, def.UpperName, DeviceFonts.Heavy, 40, Color.Lerp(def.color, Color.white, 0.35f).WithAlpha(0.9f), TextAnchor.UpperCenter);
                name.rectTransform.FillParent();
                DeviceUI.Shadow(name, 3f, 0.9f);
                string line = def.neutral ? "NEUTRAL  //  NO BOUNTIES"
                    : locked ? $"LOCKED  //  LEVEL {def.requiredLevel} REQUIRED"
                    : $"LEVEL {def.requiredLevel}+  //  RECOMMENDED {def.recommendedLevel}";
                var sub = DeviceUI.Text(rt, line, DeviceFonts.Display, 14, locked ? HUDTheme.Hot : HUDTheme.TextMain.WithAlpha(0.85f), TextAnchor.LowerCenter);
                sub.rectTransform.FillParent(0f, 0f, 0f, 14f);
                DeviceUI.Shadow(sub, 2f, 0.9f);
                _zoneLabels.Add((Districts.CityZones.LabelPoint(def.id), rt));
            }
        }

        /// <summary>District tints: lighter over the satellite picture so the city shows through.</summary>
        void ShowZoneTints(bool satellite)
        {
            int mode = satellite ? 1 : 0;
            if (_shown == mode) return;
            _shown = mode;
            foreach (var (img, color, locked) in _zoneTints)
                if (img != null) img.color = color.WithAlpha(satellite ? (locked ? 0.16f : 0.045f) : (locked ? 0.2f : 0.09f));
        }

        void LayoutZones()
        {
            foreach (var (world, rt) in _zoneRects)
            {
                rt.anchoredPosition = ToLocal(new Vector3(world.center.x, 0f, world.center.y));
                rt.sizeDelta = world.size * _zoom;
            }
            float scale = Mathf.Clamp(_zoom * 1.6f, 0.55f, 1.15f);
            foreach (var (world, rt) in _zoneLabels)
            {
                rt.anchoredPosition = ToLocal(world);
                rt.localScale = Vector3.one * scale;
            }
        }

        void Layout()
        {
            _content.anchoredPosition = _viewport.rect.center;
            LayoutZones();
            var rt = _map.rectTransform;
            rt.sizeDelta = _world.size * _zoom;
            rt.anchoredPosition = (_world.center - _center) * _zoom;

            var pc = CityPlayerController.Active;
            var cam = pc != null && pc.playerCamera != null ? pc.playerCamera : Camera.main;
            float yaw = cam != null ? cam.transform.eulerAngles.y : 0f;
            var me = PlayerWorld();
            _player.anchoredPosition = ToLocal(me);
            _player.localRotation = Quaternion.Euler(0f, 0f, -yaw);
            _player.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(Time.unscaledTime * 4f));
            _cone.anchoredPosition = _player.anchoredPosition;
            _cone.localRotation = _player.localRotation;
            _cone.sizeDelta = new Vector2(70f, 52f) * Mathf.Clamp(_zoom, 0.8f, 2f);

            if (_focusT > 0f)
            {
                _focusRing.anchoredPosition = ToLocal(_focusAt);
                float t = 1f - Mathf.Repeat(_focusT * 2.4f, 1f);
                _focusRing.sizeDelta = Vector2.one * Mathf.Lerp(26f, 90f, t);
                _focusRing.GetComponent<Image>().color = Color.white.WithAlpha((1f - t) * 0.5f * Mathf.Clamp01(_focusT * 3f));
            }
            else _focusRing.GetComponent<Image>().color = Color.clear;

            // Scale bar: a round number of metres about 100-180 px long.
            float target = 140f / _zoom;
            float[] steps = { 10f, 20f, 50f, 100f, 200f, 250f, 500f, 1000f, 2000f };
            float metres = steps[steps.Length - 1];
            foreach (var s in steps) if (s >= target * 0.7f) { metres = s; break; }
            _scaleBar.sizeDelta = new Vector2(metres * _zoom, 3f);
            _scaleLabel.text = metres >= 1000f ? (metres / 1000f) + " KM" : metres + " M";
        }

        // ================================================================== markers

        void UpdateMarkers()
        {
            var half = _viewport.rect.size * 0.5f + Vector2.one * 40f;
            var all = MinimapMarker.All;
            for (int i = 0; i < all.Count; i++)
            {
                var m = all[i];
                if (m == null) continue;
                if (!_views.TryGetValue(m, out var v)) _views[m] = v = NewView(_markerLayer);
                var local = ToLocal(m.transform.position);
                bool show = !Hidden.Contains(m.category) && Mathf.Abs(local.x) < half.x && Mathf.Abs(local.y) < half.y;
                if (v.rt.gameObject.activeSelf != show) v.rt.gameObject.SetActive(show);
                if (!show) continue;
                Style(v, m);
                v.rt.anchoredPosition = local;
                float size = Mathf.Max(18f, m.size * 1.2f);
                v.rt.sizeDelta = new Vector2(size, size);
                v.rt.localRotation = m.rotateWithObject ? Quaternion.Euler(0f, 0f, -m.transform.eulerAngles.y) : Quaternion.identity;
                v.icon.color = m.color;
            }
            _stale.Clear();
            foreach (var kv in _views) if (kv.Key == null || !kv.Key.isActiveAndEnabled) _stale.Add(kv.Key);
            foreach (var k in _stale)
            {
                if (_views[k].rt != null) Destroy(_views[k].rt.gameObject);
                _views.Remove(k);
            }
            // Draw order: by priority (cheap enough for a few dozen markers).
            var order = new List<KeyValuePair<MinimapMarker, View>>(_views);
            order.Sort((a, b) => a.Key.priority.CompareTo(b.Key.priority));
            foreach (var kv in order) kv.Value.rt.SetAsLastSibling();

            // Co-op friends.
            var others = CityNet.OtherPlayers;
            while (_friends.Count < others.Count)
            {
                var f = NewView(_markerLayer);
                f.icon.sprite = Minimap.CircleSprite;
                f.icon.color = FriendColor;
                f.rt.sizeDelta = new Vector2(16f, 16f);
                _friends.Add(f);
            }
            for (int i = 0; i < _friends.Count; i++)
            {
                bool on = i < others.Count && others[i] != null;
                _friends[i].rt.gameObject.SetActive(on);
                if (on) { _friends[i].rt.anchoredPosition = ToLocal(others[i].position); _friends[i].rt.SetAsLastSibling(); }
            }
        }

        static View NewView(RectTransform parent)
        {
            var rt = HUDTheme.Rect("Marker", parent).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22f, 22f));
            HUDTheme.Img("Shadow", rt, Minimap.CircleSprite, new Color(0f, 0f, 0f, 0.5f)).rectTransform.Fill(-3f);
            var icon = HUDTheme.Img("Icon", rt, Minimap.CircleSprite, Color.white);
            icon.rectTransform.Fill();
            var glyph = HUDTheme.Label("Glyph", rt, "", 13, new Color(0.04f, 0.05f, 0.08f), TextAnchor.MiddleCenter, FontStyle.Bold);
            glyph.rectTransform.Fill();
            return new View { rt = rt, icon = icon, glyph = glyph };
        }

        static void Style(View v, MinimapMarker m)
        {
            if (v.shape != m.icon)
            {
                v.shape = m.icon;
                v.icon.sprite = Minimap.IconSprite(m.icon);
                v.glyph.color = Minimap.HollowIcon(m.icon) ? m.color : new Color(0.04f, 0.05f, 0.08f);
            }
            if (v.text != m.glyph)
            {
                v.text = m.glyph;
                v.glyph.text = m.glyph;
                v.glyph.fontSize = Mathf.Max(9, Mathf.RoundToInt(m.size * 0.7f));
            }
        }

        void Hover(bool inside, Vector2 local)
        {
            MinimapMarker best = null;
            float bestD = 22f * 22f;
            if (inside && !_dragging)
                foreach (var kv in _views)
                {
                    if (kv.Key == null || !kv.Value.rt.gameObject.activeSelf) continue;
                    float d = (kv.Value.rt.anchoredPosition - local).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = kv.Key; }
                }
            _tooltip.gameObject.SetActive(best != null);
            if (best == null) return;
            var me = PlayerWorld();
            var p = best.transform.position;
            float dist = Vector2.Distance(new Vector2(me.x, me.z), new Vector2(p.x, p.z));
            string label = string.IsNullOrEmpty(best.label) ? best.category.ToString() : best.label;
            _tooltipText.text = label.ToUpperInvariant() + "   <color=#" + HUDTheme.Hex(HUDTheme.TextDim) + ">" + FormatDistance(dist) + "</color>";
            _tooltip.sizeDelta = new Vector2(Mathf.Min(520f, _tooltipText.preferredWidth + 26f), 34f);
            var pos = local + _viewport.rect.center + new Vector2(16f, 12f);
            // Keep it inside the view.
            var r = _viewport.rect;
            pos.x = Mathf.Min(pos.x, r.xMax - _tooltip.sizeDelta.x - 6f);
            pos.y = Mathf.Min(pos.y, r.yMax - 40f);
            _tooltip.anchorMin = _tooltip.anchorMax = new Vector2(0.5f, 0.5f);
            _tooltip.anchoredPosition = pos - r.center;
        }

        // ================================================================== actions

        void WaypointAt(Vector2 local)
        {
            // On the waypoint itself: clear it. On a place: snap to it (with its name).
            foreach (var kv in _views)
            {
                if (kv.Key == null || !kv.Value.rt.gameObject.activeSelf) continue;
                if ((kv.Value.rt.anchoredPosition - local).sqrMagnitude > 20f * 20f) continue;
                if (kv.Key.category == MapCategory.Waypoint) { MapWaypoint.Clear(); return; }
                MapWaypoint.Set(kv.Key.transform.position, kv.Key.label);
                return;
            }
            var world = _center + local / _zoom;
            MapWaypoint.Set(new Vector3(world.x, 0f, world.y));
        }

        void FocusNext(LegendRow row)
        {
            var list = new List<MinimapMarker>();
            foreach (var m in MinimapMarker.All) if (m != null && m.category == row.cat) list.Add(m);
            if (list.Count == 0) { HUDAudio.Play(HUDAudio.Deny, 0.5f); return; }
            // Nearest first, then onwards each click.
            var me = PlayerWorld();
            list.Sort((a, b) => (a.transform.position - me).sqrMagnitude.CompareTo((b.transform.position - me).sqrMagnitude));
            var target = list[row.cycle % list.Count];
            row.cycle++;
            if (Hidden.Remove(row.cat)) RefreshLegendToggles();
            _focusAt = target.transform.position;
            _center = new Vector2(_focusAt.x, _focusAt.z);
            _zoom = Mathf.Max(_zoom, 1.3f);
            _focusT = 1f;
        }

        void ToggleCategory(LegendRow row)
        {
            if (!Hidden.Remove(row.cat)) Hidden.Add(row.cat);
            RefreshLegendToggles();
        }

        void RefreshLegendToggles()
        {
            foreach (var row in _legend)
            {
                bool on = !Hidden.Contains(row.cat);
                row.eyeLabel.text = on ? "ON" : "OFF";
                row.eyeLabel.color = on ? Accent : HUDTheme.TextDim;
                row.eye.color = on ? Accent.WithAlpha(0.15f) : new Color(1f, 1f, 1f, 0.04f);
                row.name.color = on ? HUDTheme.TextMain : HUDTheme.TextDim;
            }
        }

        void CenterOnPlayer()
        {
            var me = PlayerWorld();
            _center = new Vector2(me.x, me.z);
            _focusAt = me;
            _focusT = 1f;
        }

        void UpdateSide()
        {
            var me = PlayerWorld();
            // A simple grid reference: columns A.. west → east, rows 1.. north → south, 100 m squares.
            int col = Mathf.Clamp(Mathf.FloorToInt((me.x - _world.xMin) / 100f), 0, 25);
            int row = Mathf.Max(0, Mathf.FloorToInt((_world.yMax - me.z) / 100f)) + 1;
            var cam = CityPlayerController.Active != null ? CityPlayerController.Active.playerCamera : Camera.main;
            float yaw = cam != null ? (cam.transform.eulerAngles.y % 360f + 360f) % 360f : 0f;
            string[] pts = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            _coords.text = $"GRID {(char)('A' + col)}{row}   ·   FACING {pts[Mathf.RoundToInt(yaw / 45f) % 8]}";

            var counts = new Dictionary<MapCategory, int>();
            foreach (var m in MinimapMarker.All) if (m != null) { counts.TryGetValue(m.category, out int c); counts[m.category] = c + 1; }
            foreach (var r in _legend)
            {
                counts.TryGetValue(r.cat, out int c);
                r.count.text = c.ToString();
                r.count.color = c > 0 ? HUDTheme.TextMain : HUDTheme.TextDim.WithAlpha(0.6f);
            }

            if (MapWaypoint.Active)
            {
                var p = MapWaypoint.Position;
                float d = Vector2.Distance(new Vector2(me.x, me.z), new Vector2(p.x, p.z));
                string what = string.IsNullOrEmpty(MapWaypoint.Label) ? "Marked spot" : MapWaypoint.Label;
                _waypointText.text = what + "\n<color=#" + HUDTheme.Hex(MapWaypoint.Tint) + ">" + FormatDistance(d) + " away</color>";
                _clearWaypoint.gameObject.SetActive(true);
            }
            else
            {
                _waypointText.text = "<color=#" + HUDTheme.Hex(HUDTheme.TextDim) + ">Right-click the map to set one.</color>";
                _clearWaypoint.gameObject.SetActive(false);
            }
        }

        static Vector3 PlayerWorld()
        {
            var pc = CityPlayerController.Active;
            if (pc != null) return pc.transform.position;
            return Camera.main != null ? Camera.main.transform.position : Vector3.zero;
        }

        static string FormatDistance(float m) => m >= 1000f ? (m / 1000f).ToString("0.0") + " KM" : Mathf.RoundToInt(m) + " M";
    }
}
