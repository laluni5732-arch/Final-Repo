using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace CyberpunkCity
{
    /// <summary>
    /// Stops the "random white flash". Before post-processing, every HDR game camera and every reflection-probe render
    /// gets one cheap full-screen pass that turns NaN / infinite pixels black and caps absurdly bright ones.
    ///
    /// Why it flashed: a mirror-smooth surface (a puddle, a steel gun, a scope lens) right under a bright lamp makes a
    /// highlight thousands of times brighter than the screen, sometimes past what a half-float can hold (infinity), and
    /// a stray NaN does the same. On screen, bloom and the temporal anti-aliasing smear one such pixel into a white
    /// blob. In the camera-following reflection probe it's worse: the bad texel averages into every mip of the cubemap,
    /// so every shiny surface in view reflects white until the probe renders again a few seconds later.
    /// </summary>
    public static class HdrSanitizer
    {
        /// <summary>Off = no pass at all (for comparisons).</summary>
        public static bool Enabled = true;

        /// <summary>Brightest value a game camera keeps (bloom clamps itself lower, at 12).</summary>
        public const float GameClamp = 96f;
        /// <summary>Brightest value a reflection probe keeps: signs and lamps (2-8) stay, a hot specular glint can't
        /// light up a whole cubemap.</summary>
        public const float ReflectionClamp = 16f;

        static SanitizePass _game, _reflection;
        static Material _gameMat, _reflectionMat;
        static bool _failed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        static bool Ensure()
        {
            if (_game != null) return true;
            if (_failed) return false;
            var shader = Resources.Load<Shader>("CityShaders/HdrSanitize");
            if (shader == null || !shader.isSupported)
            {
                _failed = true;
                Debug.LogWarning("[City] HDR sanitize shader missing or unsupported; skipping it.");
                return false;
            }
            _gameMat = CoreUtils.CreateEngineMaterial(shader);
            _gameMat.SetFloat(ClampId, GameClamp);
            _reflectionMat = CoreUtils.CreateEngineMaterial(shader);
            _reflectionMat.SetFloat(ClampId, ReflectionClamp);
            _game = new SanitizePass(_gameMat);
            _reflection = new SanitizePass(_reflectionMat);
            return true;
        }

        static readonly int ClampId = Shader.PropertyToID("_HdrClamp");

        static void OnBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            if (!Enabled || cam == null) return;
            bool reflection = cam.cameraType == CameraType.Reflection;
            if (!reflection && (cam.cameraType != CameraType.Game || !cam.allowHDR)) return;
            if (!Ensure()) return;
            ScriptableRenderer renderer = null;
            if (cam.TryGetComponent<UniversalAdditionalCameraData>(out var data)) renderer = data.scriptableRenderer;
            if (renderer == null && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp) renderer = urp.scriptableRenderer;
            renderer?.EnqueuePass(reflection ? _reflection : _game);
        }

        sealed class SanitizePass : ScriptableRenderPass
        {
            readonly Material _mat;

            public SanitizePass(Material mat)
            {
                _mat = mat;
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                requiresIntermediateTexture = true;
                profilingSampler = new ProfilingSampler("HDR Sanitize");
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var res = frameData.Get<UniversalResourceData>();
                if (res.isActiveTargetBackBuffer) return;
                var src = res.activeColorTexture;
                if (!src.IsValid()) return;
                var desc = renderGraph.GetTextureDesc(src);
                desc.name = "_HdrSanitized";
                desc.clearBuffer = false;
                var dst = renderGraph.CreateTexture(desc);
                renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(src, dst, _mat, 0), "HDR Sanitize");
                res.cameraColor = dst;
            }
        }
    }
}
