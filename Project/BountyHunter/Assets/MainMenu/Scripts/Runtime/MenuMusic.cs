using System.Linq;
using UnityEngine;

namespace GameMenu
{
    /// <summary>
    /// Background music on the main menu (home screen, Options, hunter select). Fades in when the menu opens, fades out
    /// when a game starts loading, and starts again from the top when you come back to the menu.
    ///
    /// The track is an ordinary audio file you can swap: <c>Assets/MainMenu/Resources/Music/MainMenuMusic</c> (.wav,
    /// .ogg, .mp3 or anything else Unity imports). Replace that file, or drop in a file with another name and delete
    /// the old one: with no file named MainMenuMusic, the first track in the folder (by name) plays. It loops.
    /// Volume: Options ▸ Audio ▸ Music Volume (under Master Volume).
    /// </summary>
    public class MenuMusic : MonoBehaviour
    {
        /// <summary>The Resources sub-folder the track lives in.</summary>
        public const string Folder = "Music";
        /// <summary>The track's file name (without extension) that plays first.</summary>
        public const string ClipName = "MainMenuMusic";

        /// <summary>Full volume at 100% Music Volume (the track is mixed a little hot).</summary>
        const float BaseVolume = 0.8f;
        const float FadeIn = 2.0f, FadeOut = 1.4f;

        static MenuMusic _instance;
        static int _menus;

        AudioSource _src;
        float _fade;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _instance = null; _menus = 0; }

        /// <summary>Makes sure the music player exists (the main menu calls this when it opens).</summary>
        public static void Ensure()
        {
            if (_instance != null) return;
            var go = new GameObject("[Menu Music]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<MenuMusic>();
        }

        /// <summary>The clip that plays: MainMenuMusic, else the first track in Resources/Music.</summary>
        public static AudioClip FindClip()
        {
            var clip = Resources.Load<AudioClip>(Folder + "/" + ClipName);
            if (clip != null) return clip;
            return Resources.LoadAll<AudioClip>(Folder).OrderBy(c => c.name, System.StringComparer.OrdinalIgnoreCase).FirstOrDefault();
        }

        /// <summary>True while the menu music is playing (or fading).</summary>
        public static bool Playing => _instance != null && _instance._src != null && _instance._src.isPlaying;
        public static float CurrentVolume => _instance != null && _instance._src != null ? _instance._src.volume : 0f;

        // The main menu registers itself so the music knows when a menu is on screen.
        internal static void MenuOpened() => _menus++;
        internal static void MenuClosed() => _menus = Mathf.Max(0, _menus - 1);

        void Awake()
        {
            _src = gameObject.AddComponent<AudioSource>();
            _src.playOnAwake = false;
            _src.loop = true;
            _src.spatialBlend = 0f;
            _src.priority = 0;
            _src.ignoreListenerPause = true;   // keeps playing if something paused the listener on the way back from a game
            _src.volume = 0f;
        }

        bool Wanted => _menus > 0 && !GameFlow.IsLoading && !GameFlow.InGame;

        float _lastReal = -1f;

        void Update()
        {
            // Real seconds since the last update: loading a game hitches for seconds at a time, and frame time
            // (unscaledDeltaTime) only crept forward then, so the music lingered faintly into the load.
            float now = Time.realtimeSinceStartup;
            float dt = _lastReal < 0f ? 0f : Mathf.Clamp(now - _lastReal, 0f, 5f);
            _lastReal = now;
            float target = BaseVolume * Mathf.Clamp01(GameSettings.Current.musicVolume / 100f);
            if (Wanted)
            {
                if (!_src.isPlaying)
                {
                    if (_src.clip == null) _src.clip = FindClip();
                    if (_src.clip == null) return;   // no track in the folder: silent menu
                    _fade = 0f;
                    _src.time = 0f;
                    _src.Play();
                }
                _fade = Mathf.MoveTowards(_fade, 1f, dt / FadeIn);
            }
            else if (_src.isPlaying)
            {
                _fade = Mathf.MoveTowards(_fade, 0f, dt / FadeOut);
                if (_fade <= 0f) { _src.Stop(); _src.clip = null; }   // let a streamed clip go while you play
            }
            _src.volume = target * _fade * _fade;   // squared: a smoother-sounding fade
        }
    }
}
