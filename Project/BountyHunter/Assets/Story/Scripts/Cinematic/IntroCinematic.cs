using System;
using System.Collections;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Voices;

namespace Story
{
    /// <summary>
    /// The opening cutscene of a new game, played in the engine: the 3026 election, the rise of HSC, the wars,
    /// Helix City, the crash, the operating room, the bill and the Collector, the HSC tower. The character picked on
    /// the select screen plays the hunter. Then the hunter wakes up in the apartment (<see cref="Phase.WakeUp"/>).
    /// <para>
    /// Sets are built in code high above the city (away from its lights and fog) and torn down after each scene;
    /// the Helix City and HSC tower shots fly the real city. Hold Space / Esc / Enter to skip.
    /// </para>
    /// </summary>
    public partial class IntroCinematic : MonoBehaviour
    {
        [Flags]
        public enum Phase { None = 0, Intro = 1, WakeUp = 2, Both = Intro | WakeUp }

        public static IntroCinematic Current { get; private set; }
        public static bool Playing => Current != null;
        /// <summary>The scene playing now ("rally", "hsc", "wars", "city", "crash", "surgery", "debt", "tower", "wake").</summary>
        public static string SceneName { get; private set; } = "";
        /// <summary>Tests: play only the scene with this name (null = all).</summary>
        public static string OnlyScene;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Current = null;
            SceneName = "";
            OnlyScene = null;
        }

        Characters.CharacterDefinition _hero;
        Phase _phases;
        Action _done;
        bool _finished;

        /// <summary>Starts the cutscene (the screen goes black at once, it begins when the loading screen is gone).</summary>
        public static IntroCinematic Play(Characters.CharacterDefinition hero, Phase phases, Action done)
        {
            if (Current != null) return Current;
            var go = new GameObject("Intro Cinematic");   // in the game scene: leaving the game ends it
            var c = go.AddComponent<IntroCinematic>();
            c._hero = hero;
            c._phases = phases;
            c._done = done;
            Current = c;
            c.BuildUI();
            return c;
        }

        void Start() => StartCoroutine(Run());

        IEnumerator Run()
        {
            SetBlack(1f);
            float wait = 0f;
            while (GameMenu.GameFlow.IsLoading && wait < 120f) { wait += Time.unscaledDeltaTime; yield return null; }
            yield return null;
            yield return null;
            try { TakeOver(); }
            catch (Exception e) { Debug.LogException(e); Finish(); yield break; }
            if (_film != null) { yield return RunFilm(); yield break; }

            if ((_phases & Phase.Intro) != 0)
            {
                PrefetchLines();
                StartMusic();
                _letterboxWant = 1f;
                foreach (var scene in IntroScenes())
                {
                    if (_skip) break;
                    if (!string.IsNullOrEmpty(OnlyScene) && scene.name != OnlyScene) continue;
                    SceneName = scene.name;
                    yield return Step(scene.body());
                    EndScene();
                }
                if (_skip) { Voice.StopAll(); yield return FadeBlack(1f, 0.5f, true); }
                EndScene();
                StopMusic();
                StoryState.IntroSeen = true;
            }

            if ((_phases & Phase.WakeUp) != 0 && string.IsNullOrEmpty(OnlyScene) || OnlyScene == "wake")
            {
                // A skip only ends the part it was pressed in: let go of the key first.
                _skip = false;
                _skipHeld = 0f;
                _needRelease = true;
                SceneName = "wake";
                _letterboxWant = 0f;
                yield return Step(WakeUp());
                EndScene();
                StoryState.WokeUp = true;
            }
            SceneName = "";
            Finish();
        }

        // ================================================================== running scenes safely

        float _beat;

        /// <summary>
        /// Runs a scene (nested IEnumerators included) one step at a time: an exception or a skip ends just that
        /// scene, never the game's control of the camera.
        /// </summary>
        IEnumerator Step(IEnumerator body)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(body);
            while (stack.Count > 0)
            {
                _beat = Time.unscaledTime;
                if (_skip) yield break;
                var top = stack.Peek();
                bool more;
                try { more = top.MoveNext(); }
                catch (Exception e) { Debug.LogException(e); yield break; }
                if (!more) { stack.Pop(); continue; }
                if (top.Current is IEnumerator nested) { stack.Push(nested); continue; }
                yield return top.Current;
            }
        }

        IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (_skip) yield break;
                yield return null;
            }
        }

        /// <summary>Says a line with a subtitle and waits for it (or for the skip).</summary>
        IEnumerator Say(VoiceProfile voice, string who, Color whoColor, string text, string spoken = null, float min = 0f)
        {
            if (_skip) yield break;
            ShowSubtitle(who, whoColor, text);
            var e = VoiceSequence.SayAndWait(voice, text, null, spoken, () => _skip, null, min, 9f, 0.35f);
            while (true)
            {
                bool more;
                try { more = e.MoveNext(); }
                catch (Exception ex) { Debug.LogException(ex); break; }
                if (!more) break;
                yield return e.Current;
            }
            HideSubtitle();
        }

        void Update()
        {
            if (_finished) return;
            // Gameplay input stays off and the cursor hidden while the film plays.
            CityPlayerController.UIWantsKeyboard = true;
            CityPlayerController.UIWantsCursor = true;
            if (Cursor.lockState != CursorLockMode.Locked) Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            PhoneCall.Hold = true;

            ReadSkip();
            AnimateUI();
            if (Time.frameCount % 30 == 0) HideOtherCanvases();
            if (_tookOver && Time.unscaledTime - _beat > 30f)
            {
                Debug.LogWarning("[Story] The intro stopped moving; handing control back.");
                Finish();
            }
        }

        // ================================================================== skipping

        bool _skip, _needRelease;
        float _skipHeld, _skipShow = 4f;
        const float SkipHoldTime = 1f;

        void ReadSkip()
        {
            var kb = Keyboard.current;
            bool held = kb != null && (kb.spaceKey.isPressed || kb.escapeKey.isPressed || kb.enterKey.isPressed);
            if (kb != null && kb.anyKey.wasPressedThisFrame) _skipShow = 3f;
            if (_needRelease) { if (!held) _needRelease = false; held = false; }
            _skipHeld = held ? _skipHeld + Time.unscaledDeltaTime : Mathf.MoveTowards(_skipHeld, 0f, Time.unscaledDeltaTime * 3f);
            _skipShow = Mathf.Max(0f, _skipShow - Time.unscaledDeltaTime);
            if (!_skip && _skipHeld >= SkipHoldTime)
            {
                _skip = true;
                _needRelease = true;
                Voice.StopAll();
            }
        }

        // ================================================================== taking over the screen

        bool _tookOver;
        Camera _cam, _playerCam;
        readonly List<AudioListener> _listeners = new List<AudioListener>();
        readonly List<Canvas> _hidden = new List<Canvas>();
        readonly List<Renderer> _playerRenderers = new List<Renderer>();
        readonly List<GameObject> _rain = new List<GameObject>();
        CityPlayerController _pc;
        Vector3 _stageBase;

        // the city's look, put back after the stage scenes
        bool _fog;
        FogMode _fogMode;
        float _fogDensity;
        Color _fogColor, _ambSky, _ambEq, _ambGround;
        AmbientMode _ambMode;
        float _ambIntensity;
        Light _sun;
        float _sunIntensity;

        void TakeOver()
        {
            var player = CityPlayerSpawner.Player;
            _pc = player != null ? player.GetComponent<CityPlayerController>() : null;
            if (_pc != null)
            {
                _pc.enabled = false;
                _playerCam = _pc.playerCamera;
            }
            if (_playerCam == null) _playerCam = Camera.main;
            if (_playerCam != null) _playerCam.enabled = false;
            if (player != null)
                foreach (var l in player.GetComponentsInChildren<AudioListener>())
                    if (l.enabled) { l.enabled = false; _listeners.Add(l); }
            if (_playerCam != null)
                foreach (var l in _playerCam.GetComponentsInChildren<AudioListener>())
                    if (l.enabled) { l.enabled = false; _listeners.Add(l); }

            var go = new GameObject("Intro Camera");
            go.transform.SetParent(transform, false);
            go.tag = "MainCamera";
            _cam = go.AddComponent<Camera>();
            _cam.nearClipPlane = 0.03f;
            _cam.farClipPlane = 900f;
            _cam.fieldOfView = 40f;
            _cam.allowHDR = true;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.renderShadows = true;
            if (_playerCam != null)
            {
                _cam.cullingMask = _playerCam.cullingMask;
                var pd = _playerCam.GetUniversalAdditionalCameraData();
                if (pd != null)
                {
                    data.antialiasing = pd.antialiasing;
                    data.antialiasingQuality = pd.antialiasingQuality;
                    data.volumeLayerMask = pd.volumeLayerMask;
                }
            }
            go.AddComponent<AudioListener>();

            _fog = RenderSettings.fog;
            _fogMode = RenderSettings.fogMode;
            _fogDensity = RenderSettings.fogDensity;
            _fogColor = RenderSettings.fogColor;
            _ambMode = RenderSettings.ambientMode;
            _ambSky = RenderSettings.ambientSkyColor;
            _ambEq = RenderSettings.ambientEquatorColor;
            _ambGround = RenderSettings.ambientGroundColor;
            _ambIntensity = RenderSettings.ambientIntensity;
            _sun = RenderSettings.sun;
            _sunIntensity = _sun != null ? _sun.intensity : 0f;

            var p = player != null ? player.transform.position : Vector3.zero;
            _stageBase = new Vector3(p.x, 2600f, p.z);
            HideOtherCanvases();
            ShowPlayer(false);
            foreach (var r in CityRain.All) if (r != null) _rain.Add(r.gameObject);
            ItemPickup.IconsHidden = true;
            _tookOver = true;
            _beat = Time.unscaledTime;
        }

        void HideOtherCanvases()
        {
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (c == null || !c.enabled || !c.isRootCanvas || c.renderMode == RenderMode.WorldSpace) continue;
                if (c == _canvas || c.GetComponentInParent<Districts.ScreenFade>() != null) continue;
                string n = c.gameObject.name;
                if (n == "Loading Screen" || n == "FPS Counter") continue;
                c.enabled = false;
                _hidden.Add(c);
            }
        }

        /// <summary>Hides (or shows again) the player's own body, arms and held item: the film's camera would see them.</summary>
        void ShowPlayer(bool show)
        {
            if (show)
            {
                foreach (var r in _playerRenderers) if (r != null) r.enabled = true;
                _playerRenderers.Clear();
                return;
            }
            var player = CityPlayerSpawner.Player;
            if (player == null) return;
            foreach (var r in player.GetComponentsInChildren<Renderer>())
                if (r.enabled) { r.enabled = false; _playerRenderers.Add(r); }
        }

        /// <summary>The city's rain follows the camera: it has no place on the built sets.</summary>
        void SetRain(bool on)
        {
            foreach (var go in _rain) if (go != null && go.activeSelf != on) go.SetActive(on);
        }

        /// <summary>Walking controls come back only for a hunter on their feet (a downed one stays down).</summary>
        static bool PlayerUp(CityPlayerController pc)
        {
            var hp = pc != null ? pc.GetComponent<PlayerHealth>() : null;
            return hp == null || hp.IsAlive;
        }

        /// <summary>Gives everything back: the player's camera, sound, HUD, controls and the city's light and fog.</summary>
        void Finish()
        {
            if (_finished) return;
            _finished = true;
            StopAllCoroutines();
            // Each step on its own: one throwing (a set piece already gone) must never keep the player frozen.
            try { Voice.StopAll(); } catch (Exception e) { Debug.LogException(e); }
            try { ClearSet(); } catch (Exception e) { Debug.LogException(e); }
            try { CityLook(); } catch (Exception e) { Debug.LogException(e); }
            try
            {
                ShowPlayer(true);
                ItemPickup.IconsHidden = false;
                if (_playerCam != null) _playerCam.enabled = true;
                foreach (var l in _listeners) if (l != null) l.enabled = true;
                foreach (var c in _hidden) if (c != null) c.enabled = true;
                if (_cam != null) Destroy(_cam.gameObject);
            }
            catch (Exception e) { Debug.LogException(e); }
            finally
            {
                if (_pc != null) _pc.enabled = PlayerUp(_pc);
                CityPlayerController.UIWantsKeyboard = false;
                CityPlayerController.UIWantsCursor = false;
                PhoneCall.Hold = false;
            }
            // Never play the same part twice, even if it was cut short.
            if (_tookOver)
            {
                if ((_phases & Phase.Intro) != 0) StoryState.IntroSeen = true;
                if ((_phases & Phase.WakeUp) != 0) StoryState.WokeUp = true;
            }
            Current = null;
            SceneName = "";
            var done = _done;
            _done = null;
            try { done?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (!_finished)
            {
                // Torn down from outside (the scene unloaded): at least give the input back.
                CityPlayerController.UIWantsKeyboard = false;
                CityPlayerController.UIWantsCursor = false;
                PhoneCall.Hold = false;
                ItemPickup.IconsHidden = false;
                try
                {
                    ShowPlayer(true);
                    SetRain(true);
                    if (_pc != null) _pc.enabled = PlayerUp(_pc);
                    if (_playerCam != null) _playerCam.enabled = true;
                    foreach (var l in _listeners) if (l != null) l.enabled = true;
                    foreach (var c in _hidden) if (c != null) c.enabled = true;
                }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        // ================================================================== the set and its look

        Transform _set;
        readonly List<Coroutine> _sceneRoutines = new List<Coroutine>();

        /// <summary>A fresh, empty set for the next scene (the last one is thrown away).</summary>
        Transform NewSet(string name)
        {
            ClearSet();
            _set = new GameObject("Set: " + name).transform;
            _set.SetParent(transform, false);
            _set.position = _stageBase;
            return _set;
        }

        /// <summary>A point on the current set.</summary>
        Vector3 P(float x, float y, float z) => _set != null ? _set.position + new Vector3(x, y, z) : new Vector3(x, y, z);

        void ClearSet()
        {
            if (_set != null) Destroy(_set.gameObject);
            _set = null;
        }

        void EndScene()
        {
            foreach (var r in _sceneRoutines) if (r != null) StopCoroutine(r);
            _sceneRoutines.Clear();
            ClearSet();
            HideSubtitle();
            _titleWant = 0f;
            _shake = 0f;
            _flash = 0f;
            _shot = null;
            Stamp("");
        }

        /// <summary>Runs something alongside the scene (stopped when the scene ends).</summary>
        void Also(IEnumerator routine) => _sceneRoutines.Add(StartCoroutine(routine));

        /// <summary>A built set's look: background, fog, ambient light; the moon off.</summary>
        void Stage(Color background, Color fog, float fogDensity, Color ambSky, Color ambEq, Color ambGround, float farClip = 400f)
        {
            if (_cam == null) return;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = background;
            _cam.farClipPlane = farClip;
            RenderSettings.fog = fogDensity > 0f;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.fogColor = fog;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambSky;
            RenderSettings.ambientEquatorColor = ambEq;
            RenderSettings.ambientGroundColor = ambGround;
            RenderSettings.ambientIntensity = 1f;
            if (_sun != null) _sun.intensity = 0f;
            SetRain(false);
        }

        /// <summary>The real city's own look (for the shots that fly over it).</summary>
        void CityLook()
        {
            if (!_tookOver) return;
            RenderSettings.fog = _fog;
            RenderSettings.fogMode = _fogMode;
            RenderSettings.fogDensity = _fogDensity;
            RenderSettings.fogColor = _fogColor;
            RenderSettings.ambientMode = _ambMode;
            RenderSettings.ambientSkyColor = _ambSky;
            RenderSettings.ambientEquatorColor = _ambEq;
            RenderSettings.ambientGroundColor = _ambGround;
            RenderSettings.ambientIntensity = _ambIntensity;
            if (_sun != null) _sun.intensity = _sunIntensity;
            SetRain(true);
            if (_cam != null)
            {
                _cam.clearFlags = CameraClearFlags.Skybox;
                _cam.farClipPlane = _playerCam != null ? _playerCam.farClipPlane : 900f;
            }
        }

        // ================================================================== the camera

        Func<float, (Vector3 pos, Quaternion rot, float fov)> _shot;
        float _shotStart, _shotLength;
        float _shake;

        /// <summary>A camera move from one framing to another over <paramref name="seconds"/> (eased).</summary>
        void Shot(float seconds, Vector3 fromPos, Vector3 fromLook, Vector3 toPos, Vector3 toLook, float fov = 40f, float fovTo = -1f)
        {
            if (fovTo < 0f) fovTo = fov;
            ShotF(seconds, t =>
            {
                var p = Vector3.Lerp(fromPos, toPos, t);
                var l = Vector3.Lerp(fromLook, toLook, t);
                return (p, Look(p, l), Mathf.Lerp(fov, fovTo, t));
            });
        }

        /// <summary>A camera path given as a function of eased time 0..1.</summary>
        void ShotF(float seconds, Func<float, (Vector3 pos, Quaternion rot, float fov)> path)
        {
            _shot = path;
            _shotStart = Time.unscaledTime;
            _shotLength = Mathf.Max(0.01f, seconds);
            ApplyShot();
        }

        static Quaternion Look(Vector3 from, Vector3 at, Vector3? up = null)
        {
            var d = at - from;
            if (d.sqrMagnitude < 1e-6f) d = Vector3.forward;
            var u = up ?? Vector3.up;
            if (Mathf.Abs(Vector3.Dot(d.normalized, u.normalized)) > 0.999f) u = Vector3.forward;
            return Quaternion.LookRotation(d, u);
        }

        void LateUpdate()
        {
            if (_finished) return;
            ApplyShot();
        }

        void ApplyShot()
        {
            if (_cam == null || _shot == null) return;
            float t = Mathf.Clamp01((Time.unscaledTime - _shotStart) / _shotLength);
            t = t * t * (3f - 2f * t);
            (Vector3 pos, Quaternion rot, float fov) f;
            try { f = _shot(t); }
            catch (Exception e) { Debug.LogException(e); _shot = null; return; }
            if (_shake > 0f)
            {
                float time = Time.unscaledTime * 23f;
                f.pos += new Vector3(Mathf.PerlinNoise(time, 1.3f) - 0.5f, Mathf.PerlinNoise(2.7f, time) - 0.5f, 0f) * (_shake * 0.12f);
                f.rot *= Quaternion.Euler((Mathf.PerlinNoise(time, 5f) - 0.5f) * _shake * 3f, (Mathf.PerlinNoise(9f, time) - 0.5f) * _shake * 3f, 0f);
            }
            _cam.transform.SetPositionAndRotation(f.pos, f.rot);
            _cam.fieldOfView = f.fov;
        }

        // ================================================================== sound

        AudioSource _music, _sfx;
        float _musicWant;

        void StartMusic()
        {
            _music = gameObject.AddComponent<AudioSource>();
            _music.clip = CineKit.Drone;
            _music.loop = true;
            _music.spatialBlend = 0f;
            _music.volume = 0f;
            _music.Play();
            _musicWant = 0.55f;
        }

        void StopMusic() => _musicWant = 0f;

        void Sfx(AudioClip clip, float volume = 1f)
        {
            if (clip == null) return;
            if (_sfx == null)
            {
                _sfx = gameObject.AddComponent<AudioSource>();
                _sfx.spatialBlend = 0f;
            }
            _sfx.PlayOneShot(clip, volume);
        }

        // ================================================================== screen (letterbox, subtitles, titles)

        Canvas _canvas;
        RectTransform _barTop, _barBottom;
        Text _subWho, _subText, _title, _titleSmall, _skipText;
        Image _black, _white, _skipFill, _lidTop, _lidBottom;
        CanvasGroup _titleGroup, _subGroup, _skipGroup;
        RectTransform _bootPanel;
        Text _boot, _stamp;
        float _letterbox, _letterboxWant, _titleWant, _subWant, _blackAlpha, _flash;
        const float BarHeight = 132f;

        void BuildUI()
        {
            // The canvas lives on its own child: a screen canvas drives its transform (moved to the middle of the
            // screen, scaled with the resolution), and the sets and the camera hang off this object's own transform.
            var screen = new GameObject("Screen", typeof(RectTransform));
            screen.transform.SetParent(transform, false);
            _canvas = screen.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 92;
            var scaler = screen.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var root = (RectTransform)screen.transform;

            _barTop = Bar(root, "Letterbox Top", true);
            _barBottom = Bar(root, "Letterbox Bottom", false);

            // Subtitles sit on the lower bar.
            var sub = HUDTheme.Rect("Subtitles", root);
            sub.anchorMin = new Vector2(0.5f, 0f);
            sub.anchorMax = new Vector2(0.5f, 0f);
            sub.pivot = new Vector2(0.5f, 0f);
            sub.anchoredPosition = new Vector2(0f, 26f);
            sub.sizeDelta = new Vector2(1500f, 110f);
            _subGroup = sub.gameObject.AddComponent<CanvasGroup>();
            _subGroup.alpha = 0f;
            _subWho = DeviceUI.Text(sub, "", DeviceFonts.Display, 15, Color.white, TextAnchor.UpperCenter, false, "Speaker");
            _subWho.rectTransform.FillParent(0f, 0f, 0f, 78f);
            _subText = DeviceUI.Text(sub, "", DeviceFonts.Body, 33, new Color(0.95f, 0.97f, 1f), TextAnchor.UpperCenter, true, "Line");
            _subText.rectTransform.FillParent(0f, 26f, 0f, 0f);
            DeviceUI.Shadow(_subText, 2f);

            // Title cards in the middle of the screen.
            var title = HUDTheme.Rect("Title Card", root);
            title.anchorMin = title.anchorMax = new Vector2(0.5f, 0.5f);
            title.sizeDelta = new Vector2(1600f, 260f);
            _titleGroup = title.gameObject.AddComponent<CanvasGroup>();
            _titleGroup.alpha = 0f;
            _title = DeviceUI.Text(title, "", DeviceFonts.Heavy, 84, Color.white, TextAnchor.MiddleCenter, false, "Title");
            _title.rectTransform.FillParent(0f, 30f, 0f, 90f);
            DeviceUI.Shadow(_title, 3f);
            var rule = DeviceUI.Img(title, new Color(0.35f, 0.85f, 1f, 0.9f), null, "Rule");
            rule.rectTransform.anchorMin = rule.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            rule.rectTransform.sizeDelta = new Vector2(420f, 2f);
            rule.rectTransform.anchoredPosition = new Vector2(0f, -38f);
            _titleSmall = DeviceUI.Text(title, "", DeviceFonts.Display, 22, new Color(0.6f, 0.9f, 1f), TextAnchor.UpperCenter, false, "Subtitle");
            _titleSmall.rectTransform.FillParent(0f, 182f, 0f, 0f);

            // Skip hint (bottom right).
            var skip = HUDTheme.Rect("Skip", root);
            skip.anchorMin = skip.anchorMax = skip.pivot = new Vector2(1f, 0f);
            skip.anchoredPosition = new Vector2(-40f, 30f);
            skip.sizeDelta = new Vector2(260f, 34f);
            _skipGroup = skip.gameObject.AddComponent<CanvasGroup>();
            _skipGroup.alpha = 0f;
            _skipText = DeviceUI.Text(skip, DeviceUI.Track("HOLD SPACE TO SKIP"), DeviceFonts.Display, 12, new Color(0.75f, 0.85f, 0.95f), TextAnchor.UpperRight, false, "Label");
            _skipText.rectTransform.FillParent();
            var track = DeviceUI.Img(skip, new Color(1f, 1f, 1f, 0.15f), null, "Track");
            track.rectTransform.anchorMin = new Vector2(0f, 0f);
            track.rectTransform.anchorMax = new Vector2(1f, 0f);
            track.rectTransform.pivot = new Vector2(1f, 0f);
            track.rectTransform.sizeDelta = new Vector2(0f, 3f);
            _skipFill = DeviceUI.Img(skip, new Color(0.35f, 0.85f, 1f, 1f), null, "Fill");
            _skipFill.rectTransform.anchorMin = new Vector2(0f, 0f);
            _skipFill.rectTransform.anchorMax = new Vector2(0f, 0f);
            _skipFill.rectTransform.pivot = new Vector2(0f, 0f);
            _skipFill.rectTransform.sizeDelta = new Vector2(0f, 3f);

            // Cyborg boot read-out (the wake-up).
            _bootPanel = HUDTheme.Rect("Boot", root);
            _bootPanel.anchorMin = _bootPanel.anchorMax = _bootPanel.pivot = new Vector2(0f, 1f);
            _bootPanel.anchoredPosition = new Vector2(90f, -90f);
            _bootPanel.sizeDelta = new Vector2(900f, 420f);
            _boot = DeviceUI.Text(_bootPanel, "", DeviceFonts.Display, 17, new Color(0.45f, 1f, 0.85f), TextAnchor.UpperLeft, false, "Text");
            _boot.rectTransform.FillParent();
            _boot.lineSpacing = 1.35f;
            DeviceUI.Shadow(_boot, 1.5f, 0.9f);
            _bootPanel.gameObject.SetActive(false);

            // A recording's stamp in the top left corner (the memory films: "PLAY > 00:14 // HOME CAM").
            var stamp = HUDTheme.Rect("Stamp", root);
            stamp.anchorMin = stamp.anchorMax = stamp.pivot = new Vector2(0f, 1f);
            stamp.anchoredPosition = new Vector2(70f, -BarHeight - 22f);
            stamp.sizeDelta = new Vector2(1100f, 40f);
            _stamp = DeviceUI.Text(stamp, "", DeviceFonts.Display, 18, new Color(0.9f, 0.95f, 1f, 0.85f), TextAnchor.UpperLeft, false, "Text");
            _stamp.rectTransform.FillParent();
            DeviceUI.Shadow(_stamp, 1.5f, 0.9f);
            stamp.gameObject.SetActive(false);

            // Eyelids (the wake-up blinks), white flash (the crash) and black (fades) over everything.
            _lidTop = DeviceUI.Img(root, Color.black, null, "Lid Top");
            _lidTop.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            _lidTop.rectTransform.anchorMax = new Vector2(1f, 1f);
            _lidTop.rectTransform.offsetMin = _lidTop.rectTransform.offsetMax = Vector2.zero;
            _lidBottom = DeviceUI.Img(root, Color.black, null, "Lid Bottom");
            _lidBottom.rectTransform.anchorMin = new Vector2(0f, 0f);
            _lidBottom.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            _lidBottom.rectTransform.offsetMin = _lidBottom.rectTransform.offsetMax = Vector2.zero;
            SetLids(1f);
            _lidTop.enabled = _lidBottom.enabled = false;
            _white = DeviceUI.Img(root, new Color(1f, 1f, 1f, 0f), null, "Flash");
            _white.rectTransform.FillParent();
            _black = DeviceUI.Img(root, Color.black, null, "Black");
            _black.rectTransform.FillParent();
            SetBlack(1f);
        }

        static RectTransform Bar(RectTransform root, string name, bool top)
        {
            var img = DeviceUI.Img(root, Color.black, null, name);
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0f, top ? 1f : 0f);
            rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
            rt.pivot = new Vector2(0.5f, top ? 1f : 0f);
            rt.sizeDelta = new Vector2(0f, 0f);
            return rt;
        }

        void AnimateUI()
        {
            float dt = Time.unscaledDeltaTime;
            _letterbox = Mathf.MoveTowards(_letterbox, _letterboxWant, dt * 0.8f);
            float h = BarHeight * Mathf.SmoothStep(0f, 1f, _letterbox);
            _barTop.sizeDelta = new Vector2(0f, h);
            _barBottom.sizeDelta = new Vector2(0f, h);
            _titleGroup.alpha = Mathf.MoveTowards(_titleGroup.alpha, _titleWant, dt * 1.1f);
            _subGroup.alpha = Mathf.MoveTowards(_subGroup.alpha, _subWant, dt * 6f);
            _skipGroup.alpha = Mathf.MoveTowards(_skipGroup.alpha, _tookOver && (_skipShow > 0f || _skipHeld > 0f) && !_skip ? 1f : 0f, dt * 4f);
            _skipFill.rectTransform.sizeDelta = new Vector2(260f * Mathf.Clamp01(_skipHeld / SkipHoldTime), 3f);
            _flash = Mathf.MoveTowards(_flash, 0f, dt * 0.9f);
            if (_stampText.StartsWith("●")) _stamp.text = (Mathf.Repeat(Time.unscaledTime, 1.2f) < 0.7f ? "●" : "<color=#00000000>●</color>") + _stampText.Substring(1);
            _white.color = new Color(1f, 1f, 1f, Mathf.Clamp01(_flash));
            _white.enabled = _flash > 0.001f;
            if (_music != null) _music.volume = Mathf.MoveTowards(_music.volume, _musicWant * Mathf.Clamp01(Voice.Volume + 0.3f), dt * 0.25f);
        }

        void SetBlack(float a)
        {
            _blackAlpha = Mathf.Clamp01(a);
            if (_black == null) return;
            _black.color = new Color(0f, 0f, 0f, _blackAlpha);
            _black.enabled = _blackAlpha > 0.001f;
        }

        /// <summary>Fades the black over the picture to <paramref name="to"/>.</summary>
        IEnumerator FadeBlack(float to, float seconds, bool evenWhenSkipping = false)
        {
            float from = _blackAlpha;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (_skip && !evenWhenSkipping) { SetBlack(to); yield break; }
                SetBlack(Mathf.Lerp(from, to, t / seconds));
                yield return null;
            }
            SetBlack(to);
        }

        void ShowSubtitle(string who, Color whoColor, string text)
        {
            _subWho.text = DeviceUI.Track((who ?? "").ToUpperInvariant());
            _subWho.color = whoColor;
            _subText.text = string.IsNullOrEmpty(who) ? "<i>" + text + "</i>" : text;   // narration in italics
            _subWant = 1f;
        }

        void HideSubtitle() => _subWant = 0f;

        /// <summary>The recording's stamp in the corner (empty = none); a leading "●" blinks like a tape's REC light.</summary>
        void Stamp(string text, Color? color = null)
        {
            if (_stamp == null) return;
            _stampText = text ?? "";
            _stamp.color = color ?? new Color(0.9f, 0.95f, 1f, 0.85f);
            _stamp.transform.parent.gameObject.SetActive(_stampText != "");
            _stamp.text = _stampText;
        }

        string _stampText = "";

        /// <summary>Shows a title card for <paramref name="hold"/> seconds (runs alongside the scene).</summary>
        IEnumerator TitleCard(string big, string small, float delay, float hold, bool boom = true)
        {
            for (float t = 0f; t < delay; t += Time.unscaledDeltaTime) yield return null;
            _title.text = big;
            _titleSmall.text = DeviceUI.Track(small ?? "");
            _titleWant = 1f;
            if (boom) Sfx(CineKit.Boom, 0.8f);
            for (float t = 0f; t < hold; t += Time.unscaledDeltaTime) yield return null;
            _titleWant = 0f;
        }

        void SetLids(float closed)
        {
            closed = Mathf.Clamp01(closed);
            _lidTop.enabled = _lidBottom.enabled = closed > 0.001f;
            // Each lid covers half the screen when shut; slightly curved by the soft edge of the panel.
            _lidTop.rectTransform.anchorMin = new Vector2(-0.1f, Mathf.Lerp(1f, 0.5f, closed));
            _lidBottom.rectTransform.anchorMax = new Vector2(1.1f, Mathf.Lerp(0f, 0.5f, closed));
        }

        IEnumerator Lids(float from, float to, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                float k = t / seconds;
                SetLids(Mathf.Lerp(from, to, k * k * (3f - 2f * k)));
                yield return null;
            }
            SetLids(to);
        }

        // ================================================================== voices

        // Who speaks, and the colour of their name in the subtitles.
        static readonly Color CNarrator = new Color(0.78f, 0.84f, 0.92f);
        static readonly Color CStalbert = new Color(1f, 0.8f, 0.35f);
        static readonly Color CHsc = new Color(0.3f, 0.85f, 1f);
        static readonly Color CDoctor = new Color(0.5f, 1f, 0.7f);
        static readonly Color CNurse = new Color(0.75f, 1f, 0.85f);
        static readonly Color CCollector = new Color(1f, 0.32f, 0.38f);
        static readonly Color CSystem = new Color(0.45f, 1f, 0.85f);

        Color HeroColor => _hero != null ? _hero.accent : new Color(0.2f, 0.95f, 0.88f);
        static VoiceProfile HeroVoice => PhoneCall.PlayerVoice?.Invoke() ?? VoiceCast.Player;

        IEnumerator Narrate(string text, string spoken = null) => Say(VoiceCast.Narrator, "", CNarrator, text, spoken);

        void PrefetchLines()
        {
            try
            {
                foreach (var l in Script())
                    VoiceBank.Prefetch(l.voice, string.IsNullOrEmpty(l.spoken) ? l.text : l.spoken);
            }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
