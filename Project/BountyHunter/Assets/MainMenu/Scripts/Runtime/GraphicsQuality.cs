using System;
using System.Reflection;
using CyberpunkCity;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GameMenu
{
    /// <summary>
    /// Applies Options ▸ Graphics: the city's own knobs (<see cref="CityGraphics"/>), Unity's quality settings and the
    /// URP pipeline asset (render scale, shadows, ambient occlusion, small-object culling). Per-camera pieces (draw
    /// distance, anti-aliasing) and the moon's shadows are applied by <see cref="SettingsRuntime"/>.
    /// In the editor the pipeline asset and quality settings are project files: their original values are put back
    /// when play mode ends, so playing never changes the project.
    /// </summary>
    public static class GraphicsQuality
    {
        // Shadows per Shadow Quality level (0 = off).
        static readonly float[] ShadowDistance = { 0f, 45f, 70f, 100f, 140f };
        static readonly int[] ShadowCascades = { 1, 1, 2, 3, 4 };
        static readonly int[] ShadowResolution = { 512, 1024, 2048, 2048, 4096 };
        static readonly float[] MeshLodThreshold = { 1f, 1.6f, 2.5f };

        public static void Apply(SettingsData s)
        {
            // ---- the city
            CityGraphics.MaxLights = GameSettings.LightCounts[s.lightQuality];
            CityGraphics.LightDistance = GameSettings.LightDistances[s.lightQuality];
            CityGraphics.Reflections = s.reflectionQuality;
            CityGraphics.RainDensity = GameSettings.RainDensities[s.rainDensity];
            CityGraphics.WindowDetailDistance = GameSettings.WindowDetailDistances[s.windowDetail];
            CityGraphics.CrowdDensity = GameSettings.CrowdDensities[s.crowdDensity];
            CityGraphics.NotifyChanged();

            // ---- Unity quality settings
#if UNITY_EDITOR
            Remember();
#endif
            QualitySettings.globalTextureMipmapLimit = s.textureQuality;
            QualitySettings.anisotropicFiltering = s.anisotropic switch
            {
                0 => AnisotropicFiltering.Disable,
                2 => AnisotropicFiltering.ForceEnable,
                _ => AnisotropicFiltering.Enable,
            };
            QualitySettings.lodBias = new[] { 1f, 1.5f, 2f, 2.5f }[s.drawDistance];
            // Scanned props carry generated Mesh LODs: Detail Culling switches to the simpler ones sooner.
            QualitySettings.meshLodThreshold = MeshLodThreshold[s.detailCulling];

            // ---- URP pipeline asset
            var a = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (a == null) return;
            a.renderScale = s.renderScale;
            a.upscalingFilter = s.renderScale >= 0.999f ? UpscalingFilterSelection.Auto
                : s.upscaler == 1 ? UpscalingFilterSelection.FSR : UpscalingFilterSelection.Linear;
            int sq = s.shadowQuality;
            if (sq > 0)
            {
                a.shadowDistance = ShadowDistance[sq];
                a.shadowCascadeCount = ShadowCascades[sq];
                a.mainLightShadowmapResolution = ShadowResolution[sq];
            }
            // Nothing in the game samples the opaque scene copy: skip that full-screen copy every frame.
            a.supportsCameraOpaqueTexture = false;
            // GPU-side culling of meshes smaller than this share of the screen (tiny far-away props, cars, signs).
            a.smallMeshScreenPercentage = GameSettings.DetailCullingPercent[s.detailCulling];
            ApplyAmbientOcclusion(a, s.ambientOcclusion, s.shadowQuality >= 4);
        }

        /// <summary>Shadow type and softness for the city's moon (or any main light).</summary>
        public static void ApplyMainLight(Light sun, SettingsData s)
        {
            if (sun == null) return;
            int sq = s.shadowQuality;
            sun.shadows = sq <= 0 ? LightShadows.None : sq == 1 ? LightShadows.Hard : LightShadows.Soft;
            var data = sun.GetComponent<UniversalAdditionalLightData>();
            if (data == null) data = sun.gameObject.AddComponent<UniversalAdditionalLightData>();
            data.softShadowQuality = sq switch
            {
                2 => SoftShadowQuality.Low,
                3 => SoftShadowQuality.Medium,
                _ => SoftShadowQuality.High,
            };
        }

        // ================================================================== ambient occlusion

        static FieldInfo _aoSettingsField;

        /// <summary>
        /// Turns the SSAO renderer feature on or off. Below Ultra it runs at half resolution after the opaque pass,
        /// from the depth buffer the frame already has (the full version first draws the whole city once more for
        /// depth + normals, which is most of its cost); Ultra keeps the full-resolution, normals-based version.
        /// </summary>
        static void ApplyAmbientOcclusion(UniversalRenderPipelineAsset a, bool on, bool full)
        {
            foreach (var data in a.rendererDataList)
            {
                if (data == null) continue;
                foreach (var f in data.rendererFeatures)
                {
                    if (f == null || f.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
#if UNITY_EDITOR
                    RememberFeature(f);
#endif
                    if (f.isActive != on) f.SetActive(on);
                    if (!on) continue;
                    try
                    {
                        _aoSettingsField ??= f.GetType().GetField("m_Settings", BindingFlags.Instance | BindingFlags.NonPublic);
                        var st = _aoSettingsField?.GetValue(f);
                        if (st == null) continue;
                        Set(st, "Downsample", !full);
                        Set(st, "AfterOpaque", !full);
                        Set(st, "Source", full ? 1 : 0);       // DepthNormals : Depth
                        Set(st, "Samples", full ? 1 : 2);      // Medium : Low
                        Set(st, "BlurQuality", full ? 0 : 1);  // High : Medium
                        _aoSettingsField.SetValue(f, st);      // (a class today, but stay safe if it ever becomes a struct)
                    }
                    catch (Exception e) { Debug.LogWarning("[Graphics] Could not set ambient occlusion quality: " + e.Message); }
                }
            }
        }

        static void Set(object o, string field, object value)
        {
            var f = o.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (f == null) return;
            f.SetValue(o, f.FieldType.IsEnum ? Enum.ToObject(f.FieldType, value) : value);
        }

#if UNITY_EDITOR
        // ================================================================== editor: put the project back after play

        static UniversalRenderPipelineAsset _savedAsset;
        static float _scale, _shadowDist, _smallMesh, _lodBias, _meshLod;
        static int _cascades, _shadowRes, _texLimit;
        static UpscalingFilterSelection _upscale;
        static bool _opaque, _remembered;
        static AnisotropicFiltering _aniso;
        static ScriptableRendererFeature _aoFeature;
        static bool _aoActive;
        static object _aoSettingsCopy;

        static void Remember()
        {
            if (_remembered) return;
            _remembered = true;
            _texLimit = QualitySettings.globalTextureMipmapLimit;
            _aniso = QualitySettings.anisotropicFiltering;
            _lodBias = QualitySettings.lodBias;
            _meshLod = QualitySettings.meshLodThreshold;
            var a = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (a != null)
            {
                _savedAsset = a;
                _scale = a.renderScale; _upscale = a.upscalingFilter;
                _shadowDist = a.shadowDistance; _cascades = a.shadowCascadeCount; _shadowRes = a.mainLightShadowmapResolution;
                _opaque = a.supportsCameraOpaqueTexture; _smallMesh = a.smallMeshScreenPercentage;
            }
            Application.quitting += Restore;
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayMode;
        }

        static void RememberFeature(ScriptableRendererFeature f)
        {
            if (_aoFeature != null) return;
            _aoFeature = f;
            _aoActive = f.isActive;
            try
            {
                var fld = f.GetType().GetField("m_Settings", BindingFlags.Instance | BindingFlags.NonPublic);
                var st = fld?.GetValue(f);
                if (st != null) _aoSettingsCopy = UnityEngine.JsonUtility.ToJson(st);
            }
            catch { _aoSettingsCopy = null; }
        }

        static void OnPlayMode(UnityEditor.PlayModeStateChange s)
        {
            if (s == UnityEditor.PlayModeStateChange.ExitingPlayMode || s == UnityEditor.PlayModeStateChange.EnteredEditMode) Restore();
        }

        static void Restore()
        {
            if (!_remembered) return;
            _remembered = false;
            Application.quitting -= Restore;
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayMode;
            QualitySettings.globalTextureMipmapLimit = _texLimit;
            QualitySettings.anisotropicFiltering = _aniso;
            QualitySettings.lodBias = _lodBias;
            QualitySettings.meshLodThreshold = _meshLod;
            if (_savedAsset != null)
            {
                _savedAsset.renderScale = _scale; _savedAsset.upscalingFilter = _upscale;
                _savedAsset.shadowDistance = _shadowDist; _savedAsset.shadowCascadeCount = _cascades; _savedAsset.mainLightShadowmapResolution = _shadowRes;
                _savedAsset.supportsCameraOpaqueTexture = _opaque; _savedAsset.smallMeshScreenPercentage = _smallMesh;
                _savedAsset = null;
            }
            if (_aoFeature != null)
            {
                _aoFeature.SetActive(_aoActive);
                try
                {
                    var fld = _aoFeature.GetType().GetField("m_Settings", BindingFlags.Instance | BindingFlags.NonPublic);
                    var st = fld?.GetValue(_aoFeature);
                    if (st != null && _aoSettingsCopy is string json) { UnityEngine.JsonUtility.FromJsonOverwrite(json, st); fld.SetValue(_aoFeature, st); }
                }
                catch { /* the asset keeps the play-mode values until the editor reloads it */ }
                _aoFeature = null;
            }
        }
#endif
    }
}
