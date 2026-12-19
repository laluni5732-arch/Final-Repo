using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Story
{
    /// <summary>
    /// The red mission waypoint: a marker on screen over where the current story mission is (its door out in the
    /// city, or the next objective inside a mission), with the distance. Off screen it sits on the edge and points the
    /// way. The mission door's map and minimap marker is red to match. Created by <see cref="StoryMissions.Begin"/>.
    /// </summary>
    public class MissionWaypoint : MonoBehaviour
    {
        /// <summary>Mission red (the waypoint, the door's map marker).</summary>
        public static readonly Color Red = new Color(1f, 0.17f, 0.2f);

        static MissionWaypoint _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _instance = null;

        Canvas _canvas;
        CanvasGroup _group;
        RectTransform _root, _icon, _arrow;
        Text _dist, _label;
        float _alpha;

        public static void Ensure()
        {
            if (_instance != null) return;
            var go = new GameObject("Mission Waypoint");   // in the game scene: leaving the game removes it
            _instance = go.AddComponent<MissionWaypoint>();
        }

        void Awake() => Build();

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        void Build()
        {
            gameObject.layer = 5;
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 45;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            GameHUD.UIAccess.MarkHud(scaler);   // HUD Size scales it
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _group.alpha = 0f;
            var screen = (RectTransform)transform;

            _root = HUDTheme.Rect("Waypoint", screen).Place(Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44f, 44f));
            // A red diamond with a "!" (the mission marker), and an arrow for when it's off screen.
            var diamond = HUDTheme.Img("Diamond", _root, null, Red);
            _icon = diamond.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));
            _icon.localRotation = Quaternion.Euler(0f, 0f, 45f);
            HUDTheme.AddShadow(diamond, 2f, 0.7f);
            var inner = HUDTheme.Img("Inner", _icon, null, new Color(0.12f, 0.01f, 0.02f, 1f));
            inner.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 18f));
            var bang = HUDTheme.Label("Bang", _root, "!", 20, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            bang.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(30f, 30f));
            _arrow = HUDTheme.Img("Arrow", _root, Minimap.PlayerArrowSprite, Red).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));

            _dist = HUDTheme.Label("Distance", _root, "", 19, Color.white, TextAnchor.UpperCenter, FontStyle.Bold);
            _dist.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(220f, 26f));
            HUDTheme.AddShadow(_dist);
            _label = HUDTheme.Label("Label", _root, "", 16, Red, TextAnchor.UpperCenter, FontStyle.Bold);
            _label.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(560f, 24f));
            HUDTheme.AddShadow(_label);
        }

        bool Wanted(out Vector3 target)
        {
            target = default;
            if (!GameMenu.GameFlow.InGame || GameMenu.PauseMenu.IsPaused) return false;
            if (IntroCinematic.Playing || Tutorial.Running || TutorialChoice.Open) return false;
            if (!StoryState.TutorialDone && !StoryMissions.Following) return false;
            if (CityPlayerController.UIWantsKeyboard || Minimap.HiddenBySettings) return false;
            var t = StoryMissions.ObjectiveTarget;
            if (!t.HasValue) return false;
            target = t.Value;
            return true;
        }

        void LateUpdate()
        {
            var pc = CityPlayerController.Active;
            var cam = pc != null ? pc.playerCamera : Camera.main;
            bool want = Wanted(out var target) && cam != null;
            _alpha = Mathf.MoveTowards(_alpha, want ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            if (!want)
            {
                _group.alpha = _alpha;
                return;
            }

            var aim = target + Vector3.up * (StoryMissions.InArena ? 0.6f : 2.6f);
            var me = pc != null ? pc.transform.position : cam.transform.position;
            float flat = Vector2.Distance(new Vector2(me.x, me.z), new Vector2(aim.x, aim.z));
            // Right at it: fade out so it doesn't sit on top of the door or what you're using.
            float near = Mathf.InverseLerp(2.5f, 6f, flat);
            _group.alpha = _alpha * Mathf.Lerp(0.15f, 1f, near);

            var screen = (RectTransform)_canvas.transform;
            var size = screen.rect.size;
            var vp = cam.WorldToViewportPoint(aim);
            bool behind = vp.z < 0f;
            var p = new Vector2(vp.x, vp.y);
            if (behind) p = new Vector2(1f - p.x, 1f - p.y);
            const float m = 0.06f;
            bool off = behind || p.x < m || p.x > 1f - m || p.y < m || p.y > 1f - m;
            var dir = p - new Vector2(0.5f, 0.5f);
            if (off)
            {
                if (dir.sqrMagnitude < 1e-6f) dir = Vector2.down;
                float s = Mathf.Min((0.5f - m) / Mathf.Max(1e-4f, Mathf.Abs(dir.x)), (0.5f - m) / Mathf.Max(1e-4f, Mathf.Abs(dir.y)));
                p = new Vector2(0.5f, 0.5f) + dir * s;
            }
            _root.anchoredPosition = new Vector2(p.x * size.x, p.y * size.y);
            _arrow.gameObject.SetActive(off);
            if (off) _arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
            _dist.text = flat >= 1000f ? (flat / 1000f).ToString("0.0") + " KM" : Mathf.RoundToInt(flat) + " M";
            var title = StoryMissions.Runner != null ? StoryMissions.Runner.Title : "";
            _label.text = DeviceUI.Track(StoryMissions.InArena ? "OBJECTIVE" : "MISSION") + (string.IsNullOrEmpty(title) || StoryMissions.InArena ? "" : "  //  " + title.ToUpperInvariant());

            // Keep the words on screen when the marker sits at an edge (above it at the bottom edge).
            float x = _root.anchoredPosition.x;
            float half = Mathf.Min(_label.preferredWidth, _label.rectTransform.rect.width) * 0.5f + 10f;
            bool low = p.y < 0.16f;
            _label.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(x, half, Mathf.Max(half, size.x - half)) - x, low ? 76f : -50f);
            float dh = _dist.preferredWidth * 0.5f + 10f;
            _dist.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(x, dh, Mathf.Max(dh, size.x - dh)) - x, low ? 50f : -24f);
        }
    }
}
