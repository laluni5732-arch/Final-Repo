using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GameMenu
{
    /// <summary>
    /// Lives for the whole game (on the "[Game Runtime]" object) and keeps the world in line with the Options:
    /// camera field of view, anti-aliasing and draw distance, the moon's shadows, brightness, bloom and the
    /// colour-blind filter (through a high-priority post-processing override), the FPS counter, muting when the
    /// window loses focus, and saving changed settings.
    /// </summary>
    public class SettingsRuntime : MonoBehaviour
    {
        CityPlayerController _player;
        int _appliedVersion = -1;

        Volume _volume;
        Bloom _bloom;
        ColorAdjustments _color;
        ChannelMixer _mixer;
        Light _sun;
        float _baseExposure;
        bool _baseKnown;

        Canvas _fpsCanvas;
        Text _fpsText;
        float _fpsTime;
        int _fpsFrames;

        void Awake()
        {
            // Keep running AND drawing when the window loses focus (alt-tab). With this off, Unity stopped updating
            // and rendering in the background while sound carried on, so the picture froze and then jumped ahead when
            // you came back. Pausing on alt-tab is an option instead (Options > Gameplay > Pause When Tabbed Out).
            Application.runInBackground = true;
            BuildOverrideVolume();
            BuildFpsCounter();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (_volume != null && _volume.sharedProfile != null) Destroy(_volume.sharedProfile);
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _baseKnown = false;      // a new scene may bring its own post-processing volume
            _appliedVersion = -1;
        }

        void Update()
        {
            GameSettings.Tick();
            var pc = CityPlayerController.Active;
            if (pc != _player || _appliedVersion != GameSettings.Version || RenderSettings.sun != _sun)
            {
                _player = pc;
                _appliedVersion = GameSettings.Version;
                _sun = RenderSettings.sun;
                ApplyToPlayer(pc);
                GraphicsQuality.ApplyMainLight(_sun, GameSettings.Current);
                ApplyPostFx();
            }
            UpdateFps();
        }

        void OnApplicationFocus(bool focused) => GameSettings.SetFocusMuted(!focused && GameSettings.Current.muteInBackground);

        void OnApplicationQuit() => GameSettings.SaveIfDirty();

        // ================================================================== player

        /// <summary>Applies settings to a player that was just created, and again whenever settings change.</summary>
        public static void ApplyToNewPlayer(GameObject player)
        {
            if (player == null) return;
            ApplyToPlayer(player.GetComponent<CityPlayerController>());
        }

        static void ApplyToPlayer(CityPlayerController pc)
        {
            var s = GameSettings.Current;
            if (pc != null && pc.playerCamera != null)
            {
                pc.playerCamera.fieldOfView = s.fieldOfView;
                ApplyAntiAliasing(pc.playerCamera, s.antiAliasing);
                ApplyDrawDistance(pc.playerCamera, s);
            }
        }

        /// <summary>
        /// How far the camera draws. Below the fog's own reach the fog thickens so the far edge of the city fades out
        /// instead of being cut off.
        /// </summary>
        static void ApplyDrawDistance(Camera cam, SettingsData s)
        {
            if (cam == null) return;
            float far = GameSettings.DrawDistances[s.drawDistance];
            cam.farClipPlane = far;
            if (CityGraphics.BaseFogDensity > 0f && RenderSettings.fog)
                RenderSettings.fogDensity = Mathf.Max(CityGraphics.BaseFogDensity, 1.9f / far);   // ~3% visible at the far plane
        }

        static void ApplyAntiAliasing(Camera cam, int mode)
        {
            if (cam == null) return;
            var data = cam.GetUniversalAdditionalCameraData();
            if (data == null) return;
            data.antialiasing = mode switch
            {
                1 => AntialiasingMode.FastApproximateAntialiasing,
                2 => AntialiasingMode.SubpixelMorphologicalAntiAliasing,
                3 => AntialiasingMode.TemporalAntiAliasing,
                _ => AntialiasingMode.None,
            };
        }

        // ================================================================== brightness / bloom

        const float BloomClamp = 12f;

        void BuildOverrideVolume()
        {
            var go = new GameObject("Settings Post FX");
            go.transform.SetParent(transform, false);
            _volume = go.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 1000f;   // above any scene volume
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Settings Overrides";
            profile.hideFlags = HideFlags.DontSave;
            _bloom = profile.Add<Bloom>(false);
            _bloom.intensity.Override(0f);
            // Tiny, extremely bright highlights (a white street lamp in a mirror-smooth puddle, on a steel gun or a
            // scope lens: thousands of times brighter than the screen can show) were blown up by bloom into a white
            // flash over the hands whenever you faced the lights. Bloom now counts no pixel brighter than this; the
            // ordinary glow of signs and lamps (2-8x) is unchanged.
            _bloom.clamp.Override(BloomClamp);
            _color = profile.Add<ColorAdjustments>(false);
            _color.postExposure.Override(0f);
            _mixer = profile.Add<ChannelMixer>(false);
            _mixer.active = false;
            _volume.sharedProfile = profile;
            ApplyPostFx();
        }

        void ApplyPostFx()
        {
            if (_volume == null) return;
            var s = GameSettings.Current;
            _bloom.active = true;
            _bloom.intensity.overrideState = !s.bloom;   // Options > Bloom off forces intensity 0; the clamp always applies
            float offset = (s.brightness - 50f) / 50f * 1.25f;   // +-1.25 EV around the scene's own exposure
            _color.active = Mathf.Abs(offset) > 0.001f;
            _color.postExposure.value = BaseExposure() + offset;

            // Colour-blind correction: a 3x3 colour matrix through the channel mixer (Options > Colors).
            bool filter = s.colorBlindMode > 0 && s.colorFilterStrength > 0.5f;
            _mixer.active = filter;
            if (filter)
            {
                var m = GameColors.CorrectionMatrix(s.colorBlindMode, s.colorFilterStrength / 100f);
                _mixer.redOutRedIn.Override(m[0] * 100f); _mixer.redOutGreenIn.Override(m[1] * 100f); _mixer.redOutBlueIn.Override(m[2] * 100f);
                _mixer.greenOutRedIn.Override(m[3] * 100f); _mixer.greenOutGreenIn.Override(m[4] * 100f); _mixer.greenOutBlueIn.Override(m[5] * 100f);
                _mixer.blueOutRedIn.Override(m[6] * 100f); _mixer.blueOutGreenIn.Override(m[7] * 100f); _mixer.blueOutBlueIn.Override(m[8] * 100f);
            }
        }

        /// <summary>Post exposure of the strongest scene volume (the override replaces it, so start from it).</summary>
        float BaseExposure()
        {
            if (_baseKnown) return _baseExposure;
            _baseKnown = true;
            _baseExposure = 0f;
            float best = float.MinValue;
            foreach (var v in FindObjectsByType<Volume>())
            {
                if (v == _volume || !v.isGlobal || !v.isActiveAndEnabled || v.sharedProfile == null) continue;
                if (v.sharedProfile.TryGet<ColorAdjustments>(out var ca) && ca.active && ca.postExposure.overrideState && v.priority > best)
                {
                    best = v.priority;
                    _baseExposure = ca.postExposure.value;
                }
            }
            return _baseExposure;
        }

        // ================================================================== FPS counter

        void BuildFpsCounter()
        {
            _fpsCanvas = MenuTheme.MakeCanvas("FPS Counter", 95, transform);
            _fpsText = DeviceUI.Text(_fpsCanvas.transform, "", DeviceFonts.BodyBold, 18, MenuTheme.Accent, TextAnchor.UpperRight, false, "FPS");
            _fpsText.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -6f), new Vector2(160f, 24f));
            DeviceUI.Shadow(_fpsText, 1.5f, 0.9f);
            _fpsCanvas.gameObject.SetActive(false);
        }

        void UpdateFps()
        {
            bool show = GameSettings.Current.showFps;
            if (_fpsCanvas.gameObject.activeSelf != show) _fpsCanvas.gameObject.SetActive(show);
            if (!show) return;
            _fpsFrames++;
            _fpsTime += Time.unscaledDeltaTime;
            if (_fpsTime < 0.5f) return;
            int fps = Mathf.RoundToInt(_fpsFrames / _fpsTime);
            _fpsText.text = fps + " FPS";
            _fpsText.color = fps >= 50 ? MenuTheme.Accent : fps >= 30 ? HUDTheme.Warn : HUDTheme.Hot;
            _fpsFrames = 0;
            _fpsTime = 0f;
        }
    }
}
