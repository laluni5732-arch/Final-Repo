using System;
using System.Collections.Generic;
using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace GameMenu
{
    /// <summary>
    /// Full-screen background for the main menu. Uses every image (.png / .jpg) in the Resources folder named by
    /// <see cref="folder"/> (by default Assets/MainMenu/Resources/MenuBackgrounds):
    /// one image = it's always shown; several = they cross-fade from one to the next, in file-name order (or shuffled).
    /// If the folder is empty, Resources/MainMenu/DefaultBackground is shown instead.
    /// </summary>
    public class MenuBackground : MonoBehaviour
    {
        public const string DefaultFolder = "MenuBackgrounds";
        public const string FallbackImage = "MainMenu/DefaultBackground";

        [Tooltip("Folder inside any Resources folder that holds the background images.")]
        public string folder = DefaultFolder;
        [Min(1f)] public float secondsPerImage = 8f;
        [Min(0f)] public float fadeSeconds = 1.5f;
        public bool shuffle;
        [Tooltip("Slow zoom / drift on the images.")]
        public bool slowZoom = true;

        /// <summary>The image showing right now (the loading screen reuses it).</summary>
        public static Texture CurrentTexture { get; private set; }

        public IReadOnlyList<Texture2D> Images => _images;
        public int Index { get; private set; }

        /// <summary>Raised when the slideshow moves on (argument: new index).</summary>
        public event Action<int> SlideChanged;

        readonly List<Texture2D> _images = new List<Texture2D>();
        RawImage _front, _back;
        float _frontStart, _backStart, _timer, _fade = 1f;
        Vector2 _frontDrift, _backDrift;
        readonly System.Random _rng = new System.Random();

        public static MenuBackground Create(Transform parent, string folder, float secondsPerImage, float fadeSeconds, bool shuffle, bool slowZoom)
        {
            var rt = DeviceUI.Rect(parent, "Background").FillParent();
            rt.gameObject.AddComponent<RectMask2D>();
            var bg = rt.gameObject.AddComponent<MenuBackground>();
            bg.folder = folder;
            bg.secondsPerImage = secondsPerImage;
            bg.fadeSeconds = fadeSeconds;
            bg.shuffle = shuffle;
            bg.slowZoom = slowZoom;
            bg.Init();
            return bg;
        }

        /// <summary>Loads the background images (sorted by file name; or the default image if there are none).</summary>
        public static List<Texture2D> LoadImages(string folder)
        {
            var list = new List<Texture2D>();
            foreach (var t in Resources.LoadAll<Texture2D>(string.IsNullOrEmpty(folder) ? DefaultFolder : folder))
                if (t != null) list.Add(t);
            list.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
            if (list.Count == 0)
            {
                var fallback = Resources.Load<Texture2D>(FallbackImage);
                if (fallback != null) list.Add(fallback);
            }
            return list;
        }

        void Init()
        {
            _images.Clear();
            _images.AddRange(LoadImages(folder));
            if (_images.Count == 0) _images.Add(MakeGradient());
            if (shuffle) Shuffle();

            _back = Layer("Back");
            _front = Layer("Front");
            Index = 0;
            Show(_front, _images[0]);
            _frontStart = Time.unscaledTime;
            _frontDrift = RandomDrift();
            _back.gameObject.SetActive(false);
            CurrentTexture = _images[0];
        }

        RawImage Layer(string name)
        {
            var rt = DeviceUI.Rect(transform, name);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            var img = rt.gameObject.AddComponent<RawImage>();
            img.raycastTarget = false;
            return img;
        }

        static void Show(RawImage img, Texture2D tex)
        {
            MenuTheme.Cover(img, tex);
            img.color = Color.white;
        }

        Vector2 RandomDrift()
        {
            double a = _rng.NextDouble() * Math.PI * 2.0;
            return new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * 18f;
        }

        void Shuffle()
        {
            for (int i = _images.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                (_images[i], _images[j]) = (_images[j], _images[i]);
            }
        }

        void Update()
        {
            float now = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;

            if (_images.Count > 1)
            {
                _timer += dt;
                if (_timer >= secondsPerImage) { _timer = 0f; Next(); }
            }

            if (_fade < 1f)
            {
                _fade = fadeSeconds <= 0f ? 1f : Mathf.MoveTowards(_fade, 1f, dt / fadeSeconds);
                float e = _fade * _fade * (3f - 2f * _fade);
                _front.color = new Color(1f, 1f, 1f, e);
                if (_fade >= 1f) _back.gameObject.SetActive(false);
            }

            Animate(_front, now - _frontStart, _frontDrift);
            if (_back.gameObject.activeSelf) Animate(_back, now - _backStart, _backDrift);
        }

        void Animate(RawImage img, float age, Vector2 drift)
        {
            var rt = img.rectTransform;
            if (!slowZoom) { rt.localScale = Vector3.one; rt.anchoredPosition = Vector2.zero; return; }
            float k;
            if (_images.Count > 1)
                k = Mathf.Clamp01(age / (secondsPerImage + fadeSeconds * 2f));    // one slow push-in per slide
            else
                k = 0.5f - 0.5f * Mathf.Cos(age * 2f * Mathf.PI / 50f);         // single image: gentle breathing
            rt.localScale = Vector3.one * (1.03f + 0.06f * k);
            rt.anchoredPosition = drift * (k - 0.5f);
        }

        /// <summary>Cross-fades to the next image.</summary>
        public void Next()
        {
            if (_images.Count < 2) return;
            int next = Index + 1;
            if (next >= _images.Count)
            {
                next = 0;
                if (shuffle)
                {
                    var last = _images[Index];
                    Shuffle();
                    if (_images[0] == last) { _images[0] = _images[_images.Count - 1]; _images[_images.Count - 1] = last; }
                }
            }
            Index = next;

            // The current front becomes the back; the new image fades in on top.
            (_front, _back) = (_back, _front);
            (_frontStart, _backStart) = (Time.unscaledTime, _frontStart);
            (_frontDrift, _backDrift) = (RandomDrift(), _frontDrift);
            _back.gameObject.SetActive(true);
            _back.color = Color.white;
            _front.gameObject.SetActive(true);
            Show(_front, _images[Index]);
            _front.transform.SetAsLastSibling();
            _fade = 0f;
            _front.color = new Color(1f, 1f, 1f, 0f);
            CurrentTexture = _images[Index];
            SlideChanged?.Invoke(Index);
        }

        static Texture2D MakeGradient()
        {
            // Nothing in the folder and no default image: a dark neon gradient.
            const int h = 256;
            var tex = new Texture2D(4, h, TextureFormat.RGBA32, false) { name = "Menu_Gradient", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var top = new Color(0.02f, 0.03f, 0.07f);
            var mid = new Color(0.10f, 0.04f, 0.16f);
            var bottom = new Color(0.02f, 0.10f, 0.13f);
            var px = new Color[4 * h];
            for (int y = 0; y < h; y++)
            {
                float t = y / (h - 1f);
                var c = t < 0.5f ? Color.Lerp(bottom, mid, t * 2f) : Color.Lerp(mid, top, (t - 0.5f) * 2f);
                for (int x = 0; x < 4; x++) px[y * 4 + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
