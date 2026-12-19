using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace CyberpunkCity;

public static class HdrSanitizer
{
	private sealed class SanitizePass : ScriptableRenderPass
	{
		private readonly Material _mat;

		public SanitizePass(Material mat)
		{
			_mat = mat;
			base.renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
			base.requiresIntermediateTexture = true;
			base.profilingSampler = new ProfilingSampler("HDR Sanitize");
		}

		public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
		{
			UniversalResourceData universalResourceData = frameData.Get<UniversalResourceData>();
			if (!universalResourceData.isActiveTargetBackBuffer)
			{
				TextureHandle texture = universalResourceData.activeColorTexture;
				if (texture.IsValid())
				{
					TextureDesc desc = renderGraph.GetTextureDesc(in texture);
					desc.name = "_HdrSanitized";
					desc.clearBuffer = false;
					TextureHandle textureHandle = renderGraph.CreateTexture(in desc);
					renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(texture, textureHandle, _mat, 0), "HDR Sanitize", returnBuilder: false, "Project\\Assets\\CyberpunkCity\\Scripts\\Runtime\\HdrSanitizer.cs", 97);
					universalResourceData.cameraColor = textureHandle;
				}
			}
		}
	}

	public static bool Enabled = true;

	public const float GameClamp = 96f;

	public const float ReflectionClamp = 16f;

	private static SanitizePass _game;

	private static SanitizePass _reflection;

	private static Material _gameMat;

	private static Material _reflectionMat;

	private static bool _failed;

	private static readonly int ClampId = Shader.PropertyToID("_HdrClamp");

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Init()
	{
		RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
		RenderPipelineManager.beginCameraRendering += OnBeginCamera;
	}

	private static bool Ensure()
	{
		if (_game != null)
		{
			return true;
		}
		if (_failed)
		{
			return false;
		}
		Shader shader = Resources.Load<Shader>("CityShaders/HdrSanitize");
		if (shader == null || !shader.isSupported)
		{
			_failed = true;
			Debug.LogWarning("[City] HDR sanitize shader missing or unsupported; skipping it.");
			return false;
		}
		_gameMat = CoreUtils.CreateEngineMaterial(shader);
		_gameMat.SetFloat(ClampId, 96f);
		_reflectionMat = CoreUtils.CreateEngineMaterial(shader);
		_reflectionMat.SetFloat(ClampId, 16f);
		_game = new SanitizePass(_gameMat);
		_reflection = new SanitizePass(_reflectionMat);
		return true;
	}

	private static void OnBeginCamera(ScriptableRenderContext context, Camera cam)
	{
		if (!Enabled || cam == null)
		{
			return;
		}
		bool flag = cam.cameraType == CameraType.Reflection;
		if ((flag || (cam.cameraType == CameraType.Game && cam.allowHDR)) && Ensure())
		{
			ScriptableRenderer scriptableRenderer = null;
			if (cam.TryGetComponent<UniversalAdditionalCameraData>(out var component))
			{
				scriptableRenderer = component.scriptableRenderer;
			}
			if (scriptableRenderer == null && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset universalRenderPipelineAsset)
			{
				scriptableRenderer = universalRenderPipelineAsset.scriptableRenderer;
			}
			scriptableRenderer?.EnqueuePass(flag ? _reflection : _game);
		}
	}
}
