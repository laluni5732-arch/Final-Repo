using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace GameMenu
{
    /// <summary>Full-screen loading overlay shown while switching between the menu and the game (survives the scene change).</summary>
    public class LoadingScreen : MonoBehaviour
    {
        static LoadingScreen _instance;

        CanvasGroup _group;
        Text _title, _status;
        RectTransform _fill, _spinner;
        float _progress, _shown, _alpha;
        bool _hiding;

        public static bool Visible => _instance != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _instance = null;

        public static void Show(string title, string status)
        {
            if (_instance == null)
            {
                var canvas = MenuTheme.MakeCanvas("Loading Screen", 500);
                DontDestroyOnLoad(canvas.gameObject);
                _instance = canvas.gameObject.AddComponent<LoadingScreen>();
                _instance.Build();
            }
            _instance._hiding = false;
            _instance._progress = 0f;
            _instance._title.text = title;
            _instance._status.text = status;
        }

        public static void SetProgress(float p)
        {
            if (_instance != null) _instance._progress = Mathf.Max(_instance._progress, Mathf.Clamp01(p));
        }

        /// <summary>Changes the line under the title (what's being loaded now).</summary>
        public static void SetStatus(string status)
        {
            if (_instance != null) _instance._status.text = status;
        }

        public static void Hide()
        {
            if (_instance != null) _instance._hiding = true;
        }

        void Build()
        {
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = true;
            var root = (RectTransform)transform;

            var black = DeviceUI.Img(root, Color.black, null, "Black", raycast: true);
            black.rectTransform.FillParent();

            var tex = MenuBackground.CurrentTexture != null ? MenuBackground.CurrentTexture : LoadAny();
            if (tex != null)
            {
                var frame = DeviceUI.Rect(root, "Image").FillParent();
                frame.gameObject.AddComponent<RectMask2D>();
                var img = DeviceUI.Rect(frame, "Picture").gameObject.AddComponent<RawImage>();
                img.raycastTarget = false;
                img.color = new Color(0.32f, 0.34f, 0.4f);
                MenuTheme.Cover(img, tex);
                img.rectTransform.localScale = Vector3.one * 1.06f;
            }
            var shade = DeviceUI.Img(root, new Color(0f, 0.01f, 0.02f, 0.92f), MenuTheme.FadeUp, "Shade");
            shade.rectTransform.FillParent();

            _title = DeviceUI.Text(root, "LOADING", MenuTheme.Title, 46, MenuTheme.Text, TextAnchor.LowerLeft, false, "Title");
            _title.rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(120f, 170f), new Vector2(1200f, 60f));
            DeviceUI.AddGlow(_title, MenuTheme.Accent, 0.6f);

            _status = DeviceUI.Text(root, "", MenuTheme.Body, 22, MenuTheme.Dim, TextAnchor.UpperLeft, false, "Status");
            _status.rectTransform.Anchor(Vector2.zero, new Vector2(0f, 1f), new Vector2(122f, 160f), new Vector2(1200f, 30f));

            var track = DeviceUI.Img(root, new Color(1f, 1f, 1f, 0.08f), null, "Track");
            track.rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(120f, 100f), new Vector2(720f, 3f));
            var fill = DeviceUI.Img(track.transform, MenuTheme.Accent, null, "Fill");
            _fill = fill.rectTransform;
            _fill.anchorMin = Vector2.zero;
            _fill.anchorMax = new Vector2(0f, 1f);
            _fill.pivot = new Vector2(0f, 0.5f);
            _fill.sizeDelta = Vector2.zero;

            var spin = DeviceUI.Img(root, MenuTheme.Accent, DeviceUI.Ring, "Spinner");
            spin.type = Image.Type.Filled;
            spin.fillMethod = Image.FillMethod.Radial360;
            spin.fillAmount = 0.28f;
            _spinner = spin.rectTransform;
            _spinner.Anchor(new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-150f, 120f), new Vector2(64f, 64f));
        }

        static Texture LoadAny()
        {
            var list = MenuBackground.LoadImages(MenuBackground.DefaultFolder);
            return list.Count > 0 ? list[0] : null;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _shown += dt;
            _alpha = Mathf.MoveTowards(_alpha, _hiding ? 0f : 1f, dt * (_hiding ? 2.4f : 6f));
            _group.alpha = _alpha;
            _group.blocksRaycasts = !_hiding;
            _fill.anchorMax = new Vector2(Mathf.Lerp(_fill.anchorMax.x, _progress, 1f - Mathf.Exp(-dt * 10f)), 1f);
            _spinner.localRotation = Quaternion.Euler(0f, 0f, -_shown * 300f);
            if (_hiding && _alpha <= 0f)
            {
                if (_instance == this) _instance = null;
                Destroy(gameObject);
            }
        }
    }

    /// <summary>Small "AUTOSAVED" / "GAME SAVED" note in the bottom-right corner.</summary>
    public class SaveIndicator : MonoBehaviour
    {
        static SaveIndicator _instance;
        Text _text;
        float _time;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _instance = null;

        public static void Flash(string message)
        {
            if (_instance == null)
            {
                var canvas = MenuTheme.MakeCanvas("Save Indicator", 94);
                DontDestroyOnLoad(canvas.gameObject);
                _instance = canvas.gameObject.AddComponent<SaveIndicator>();
                _instance._text = DeviceUI.Text(canvas.transform, "", MenuTheme.Display, 15, MenuTheme.Accent, TextAnchor.LowerRight, false, "Text");
                _instance._text.rectTransform.Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-30f, 24f), new Vector2(400f, 24f));
                DeviceUI.Shadow(_instance._text, 1.5f, 0.9f);
            }
            _instance._text.text = DeviceUI.Track(message);
            _instance._time = 0f;
        }

        void Update()
        {
            _time += Time.unscaledDeltaTime;
            float a = _time < 0.25f ? _time / 0.25f : Mathf.Clamp01((2.6f - _time) / 0.6f);
            var c = _text.color;
            c.a = a * (0.75f + 0.25f * Mathf.Sin(_time * 9f));
            _text.color = c;
            if (_time > 2.6f)
            {
                if (_instance == this) _instance = null;
                Destroy(gameObject);
            }
        }
    }
}
