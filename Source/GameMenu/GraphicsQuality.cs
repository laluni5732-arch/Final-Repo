using System;
using System.Reflection;
using CyberpunkCity;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GameMenu;

public static class GraphicsQuality
{
	private static readonly float[] ShadowDistance = new float[5] { 0f, 45f, 70f, 100f, 140f };

	private static readonly int[] ShadowCascades = new int[5] { 1, 1, 2, 3, 4 };

	private static readonly int[] ShadowResolution = new int[5] { 512, 1024, 2048, 2048, 4096 };

	private static readonly float[] MeshLodThreshold = new float[3] { 1f, 1.6f, 2.5f };

	private static FieldInfo _aoSettingsField;

	public static void Apply(SettingsData s)
	{
		CityGraphics.MaxLights = GameSettings.LightCounts[s.lightQuality];
		CityGraphics.LightDistance = GameSettings.LightDistances[s.lightQuality];
		CityGraphics.Reflections = s.reflectionQuality;
		CityGraphics.RainDensity = GameSettings.RainDensities[s.rainDensity];
		CityGraphics.WindowDetailDistance = GameSettings.WindowDetailDistances[s.windowDetail];
		CityGraphics.CrowdDensity = GameSettings.CrowdDensities[s.crowdDensity];
		CityGraphics.NotifyChanged();
		QualitySettings.globalTextureMipmapLimit = s.textureQuality;
		QualitySettings.anisotropicFiltering = s.anisotropic switch
		{
			0 => AnisotropicFiltering.Disable, 
			2 => AnisotropicFiltering.ForceEnable, 
			_ => AnisotropicFiltering.Enable, 
		};
		QualitySettings.lodBias = (new float[4] { 1f, 1.5f, 2f, 2.5f })[s.drawDistance];
		QualitySettings.meshLodThreshold = MeshLodThreshold[s.detailCulling];
		UniversalRenderPipelineAsset universalRenderPipelineAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
		if (!(universalRenderPipelineAsset == null))
		{
			universalRenderPipelineAsset.renderScale = s.renderScale;
			universalRenderPipelineAsset.upscalingFilter = ((!(s.renderScale >= 0.999f)) ? ((s.upscaler != 1) ? UpscalingFilterSelection.Linear : UpscalingFilterSelection.FSR) : UpscalingFilterSelection.Auto);
			int shadowQuality = s.shadowQuality;
			if (shadowQuality > 0)
			{
				universalRenderPipelineAsset.shadowDistance = ShadowDistance[shadowQuality];
				universalRenderPipelineAsset.shadowCascadeCount = ShadowCascades[shadowQuality];
				universalRenderPipelineAsset.mainLightShadowmapResolution = ShadowResolution[shadowQuality];
			}
			universalRenderPipelineAsset.supportsCameraOpaqueTexture = false;
			universalRenderPipelineAsset.smallMeshScreenPercentage = GameSettings.DetailCullingPercent[s.detailCulling];
			ApplyAmbientOcclusion(universalRenderPipelineAsset, s.ambientOcclusion, s.shadowQuality >= 4);
		}
	}

	public static void ApplyMainLight(Light sun, SettingsData s)
	{
		if (!(sun == null))
		{
			int shadowQuality = s.shadowQuality;
			sun.shadows = ((shadowQuality > 0) ? ((shadowQuality == 1) ? LightShadows.Hard : LightShadows.Soft) : LightShadows.None);
			UniversalAdditionalLightData universalAdditionalLightData = sun.GetComponent<UniversalAdditionalLightData>();
			if (universalAdditionalLightData == null)
			{
				universalAdditionalLightData = sun.gameObject.AddComponent<UniversalAdditionalLightData>();
			}
			UniversalAdditionalLightData universalAdditionalLightData2 = universalAdditionalLightData;
			universalAdditionalLightData2.softShadowQuality = shadowQuality switch
			{
				2 => SoftShadowQuality.Low, 
				3 => SoftShadowQuality.Medium, 
				_ => SoftShadowQuality.High, 
			};
		}
	}

	private static void ApplyAmbientOcclusion(UniversalRenderPipelineAsset a, bool on, bool full)
	{
		ReadOnlySpan<ScriptableRendererData> rendererDataList = a.rendererDataList;
		for (int i = 0; i < rendererDataList.Length; i++)
		{
			ScriptableRendererData scriptableRendererData = rendererDataList[i];
			if (scriptableRendererData == null)
			{
				continue;
			}
			foreach (ScriptableRendererFeature rendererFeature in scriptableRendererData.rendererFeatures)
			{
				if (rendererFeature == null || rendererFeature.GetType().Name != "ScreenSpaceAmbientOcclusion")
				{
					continue;
				}
				if (rendererFeature.isActive != on)
				{
					rendererFeature.SetActive(on);
				}
				if (!on)
				{
					continue;
				}
				try
				{
					if ((object)_aoSettingsField == null)
					{
						_aoSettingsField = rendererFeature.GetType().GetField("m_Settings", BindingFlags.Instance | BindingFlags.NonPublic);
					}
					object obj = _aoSettingsField?.GetValue(rendererFeature);
					if (obj != null)
					{
						Set(obj, "Downsample", !full);
						Set(obj, "AfterOpaque", !full);
						Set(obj, "Source", full ? 1 : 0);
						Set(obj, "Samples", full ? 1 : 2);
						Set(obj, "BlurQuality", (!full) ? 1 : 0);
						_aoSettingsField.SetValue(rendererFeature, obj);
					}
				}
				catch (Exception ex)
				{
					Debug.LogWarning("[Graphics] Could not set ambient occlusion quality: " + ex.Message);
				}
			}
		}
	}

	private static void Set(object o, string field, object value)
	{
		FieldInfo field2 = o.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		if (!(field2 == null))
		{
			field2.SetValue(o, field2.FieldType.IsEnum ? Enum.ToObject(field2.FieldType, value) : value);
		}
	}
}
