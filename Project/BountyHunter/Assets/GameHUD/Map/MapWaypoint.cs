using System;
using CyberpunkCity;
using UnityEngine;
using UnityEngine.UI;

namespace GameHUD
{
    /// <summary>
    /// The player's waypoint: set it on the city map (right-click) or from code (<see cref="Set"/>). It shows as a
    /// pin on the map, pinned to the rim of the minimap, and as a marker on screen with the distance. It clears
    /// itself when you get there.
    /// </summary>
    public class MapWaypoint : MonoBehaviour
    {
        public static Color Tint => GameColors.Waypoint;   // Options > Accessibility
        /// <summary>Metres from the waypoint that count as "arrived".</summary>
        public static float ArriveDistance = 14f;

        public static MapWaypoint Current { get; private set; }
        public static bool Active => Current != null;
        public static Vector3 Position => Current != null ? Current.transform.position : Vector3.zero;
        public static string Label => Current != null ? Current._label : "";

        /// <summary>Raised when the waypoint is set, moved or cleared.</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Current = null; Changed = null; }

        string _label;
        MinimapMarker _marker;
        Canvas _canvas;
        RectTransform _root, _icon, _arrow;
        Text _dist, _name;
        float _born;

        /// <summary>Puts the waypoint at <paramref name="worldPosition"/> (snapped to the ground below it).</summary>
        public static void Set(Vector3 worldPosition, string label = "")
        {
            if (Physics.Raycast(new Vector3(worldPosition.x, 800f, worldPosition.z), Vector3.down, out var hit, 1600f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                worldPosition.y = hit.point.y;
            if (Current == null)
            {
                var go = new GameObject("Map Waypoint");
                Current = go.AddComponent<MapWaypoint>();
            }
            Current.transform.position = worldPosition;
            Current._label = label ?? "";
            Current._born = Time.unscaledTime;
            if (Current._marker != null) Current._marker.label = string.IsNullOrEmpty(label) ? "Waypoint" : label;
            HUDAudio.Play(HUDAudio.UIClick, 0.6f, 1.4f);
            Changed?.Invoke();
        }

        public static void Clear()
        {
            if (Current == null) return;
            Destroy(Current.gameObject);
            Current = null;
            Changed?.Invoke();
        }

        int _palette;

        void Awake()
        {
            _marker = MinimapMarker.Add(gameObject, MinimapIcon.Pin, Tint, "", "Waypoint", clampToEdge: true, size: 24f, priority: 90).WithRole(HudColor.Waypoint);
            _marker.category = MapCategory.Waypoint;
            Build();
        }

        void OnDestroy()
        {
            if (_canvas != null) Destroy(_canvas.gameObject);
            if (Current == this) Current = null;
        }

        void Build()
        {
            var go = new GameObject("Waypoint HUD", typeof(RectTransform)) { layer = 5 };
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 46;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            GameHUD.UIAccess.MarkHud(scaler);   // HUD Size scales it
            var screen = (RectTransform)go.transform;
            _root = HUDTheme.Rect("Waypoint", screen).Place(Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
            _icon = HUDTheme.Img("Pin", _root, Minimap.IconSprite(MinimapIcon.Pin), Tint).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(30f, 30f));
            HUDTheme.AddShadow(_icon.GetComponent<Image>(), 2f, 0.7f);
            _arrow = HUDTheme.Img("Arrow", _root, Minimap.PlayerArrowSprite, Tint).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22f, 22f));
            _dist = HUDTheme.Label("Distance", _root, "", 15, HUDTheme.TextMain, TextAnchor.UpperCenter, FontStyle.Bold);
            _dist.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(200f, 20f));
            HUDTheme.AddShadow(_dist);
            _name = HUDTheme.Label("Label", _root, "", 12, Tint, TextAnchor.UpperCenter, FontStyle.Bold);
            _palette = GameColors.Version;
            _name.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(260f, 18f));
            HUDTheme.AddShadow(_name);
        }

        void LateUpdate()
        {
            var pc = CityPlayerController.Active;
            var cam = pc != null ? pc.playerCamera : Camera.main;
            if (cam == null || _canvas == null) return;
            var target = transform.position + Vector3.up * 1.2f;
            var me = pc != null ? pc.transform.position : cam.transform.position;
            float flat = Vector2.Distance(new Vector2(me.x, me.z), new Vector2(target.x, target.z));

            // Arrived (give it a moment so setting it right next to you doesn't clear it at once).
            if (flat < ArriveDistance && Time.unscaledTime - _born > 2f)
            {
                HUDMessages.Show("WAYPOINT REACHED", Tint);
                HUDAudio.Play(HUDAudio.Pickup, 0.5f, 1.3f);
                Clear();
                return;
            }

            _canvas.enabled = !CityPlayerController.UIWantsKeyboard && !Minimap.HiddenBySettings;
            if (!_canvas.enabled) return;
            if (_palette != GameColors.Version)
            {
                _palette = GameColors.Version;
                _icon.GetComponent<Image>().color = Tint;
                _arrow.GetComponent<Image>().color = Tint;
                _name.color = Tint;
            }
            var screen = (RectTransform)_canvas.transform;
            var size = screen.rect.size;
            var vp = cam.WorldToViewportPoint(target);
            bool behind = vp.z < 0f;
            var p = new Vector2(vp.x, vp.y);
            if (behind) p = new Vector2(1f - p.x, 1f - p.y);
            const float m = 0.05f;
            bool off = behind || p.x < m || p.x > 1f - m || p.y < m || p.y > 1f - m;
            Vector2 dir = (p - new Vector2(0.5f, 0.5f));
            if (off)
            {
                // Pin to the screen edge, pointing the way to go.
                if (dir.sqrMagnitude < 1e-6f) dir = Vector2.down;
                float s = Mathf.Min((0.5f - m) / Mathf.Max(1e-4f, Mathf.Abs(dir.x)), (0.5f - m) / Mathf.Max(1e-4f, Mathf.Abs(dir.y)));
                p = new Vector2(0.5f, 0.5f) + dir * s;
            }
            _root.anchoredPosition = new Vector2(p.x * size.x, p.y * size.y);
            _arrow.gameObject.SetActive(off);
            _icon.gameObject.SetActive(!off);
            if (off) _arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
            _dist.text = flat >= 1000f ? (flat / 1000f).ToString("0.0") + " KM" : Mathf.RoundToInt(flat) + " M";
            _name.text = string.IsNullOrEmpty(_label) ? "" : _label.ToUpperInvariant();
        }
    }
}
