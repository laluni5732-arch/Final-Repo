using System.Collections;
using System.Collections.Generic;
using CyberpunkCity;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GameHUD;

public sealed class SatelliteMap : MonoBehaviour
{
	public static int Resolution = 4096;

	private const int Tiles = 4;

	private const int Supersample = 2;

	private CyberpunkCityGenerator _city;

	private RenderTexture _rt;

	private Rect _area;

	private bool _ready;

	private bool _busy;

	private float _progress;

	private Coroutine _routine;

	private CityFoliageCuller[] _cullers;

	private RenderTexture _big;

	private RenderTexture _small;

	private GameObject _camGo;

	private GameObject _sunGo;

	private static readonly int WetnessId = Shader.PropertyToID("_CityWetness");

	public static SatelliteMap Instance { get; private set; }

	public static Texture Texture
	{
		get
		{
			if (!Ready)
			{
				return null;
			}
			return Instance._rt;
		}
	}

	public static Rect WorldRect
	{
		get
		{
			if (!(Instance != null))
			{
				return default(Rect);
			}
			return Instance._area;
		}
	}

	public static bool Ready
	{
		get
		{
			if (Instance != null && Instance._ready && Instance._rt != null)
			{
				return Instance._rt.IsCreated();
			}
			return false;
		}
	}

	public static bool Busy
	{
		get
		{
			if (Instance != null)
			{
				return Instance._busy;
			}
			return false;
		}
	}

	public static float Progress
	{
		get
		{
			if (!(Instance != null))
			{
				return 0f;
			}
			return Instance._progress;
		}
	}

	private void ReleaseTrees()
	{
		if (_cullers != null)
		{
			CityFoliageCuller[] cullers = _cullers;
			foreach (CityFoliageCuller cityFoliageCuller in cullers)
			{
				if (cityFoliageCuller != null)
				{
					cityFoliageCuller.ShowAll(on: false);
				}
			}
		}
		_cullers = null;
		if (_big != null)
		{
			_big.Release();
			Object.Destroy(_big);
			_big = null;
		}
		if (_small != null)
		{
			_small.Release();
			Object.Destroy(_small);
			_small = null;
		}
		if (_camGo != null)
		{
			Object.Destroy(_camGo);
			_camGo = null;
		}
		if (_sunGo != null)
		{
			Object.Destroy(_sunGo);
			_sunGo = null;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Instance = null;
	}

	public static void EnsureFor(CyberpunkCityGenerator city)
	{
		if (!(city == null) && Application.isPlaying && (!(Instance != null) || !(Instance._city == city)))
		{
			if (Instance != null)
			{
				Object.Destroy(Instance.gameObject);
			}
			Instance = new GameObject("Satellite Map").AddComponent<SatelliteMap>();
			Instance._city = city;
			city.Generated += Instance.OnGenerated;
			Instance.Capture();
		}
	}

	private void OnGenerated(CyberpunkCityGenerator _)
	{
		Capture();
	}

	private void Capture()
	{
		if (_routine != null)
		{
			StopCoroutine(_routine);
		}
		ReleaseTrees();
		_routine = StartCoroutine(CaptureRoutine());
	}

	private void OnDestroy()
	{
		ReleaseTrees();
		if (_city != null)
		{
			_city.Generated -= OnGenerated;
		}
		if (_rt != null)
		{
			_rt.Release();
			Object.Destroy(_rt);
		}
		if (Instance == this)
		{
			Instance = null;
		}
	}

	private IEnumerator CaptureRoutine()
	{
		_busy = true;
		_ready = false;
		_progress = 0f;
		yield return null;
		yield return null;
		if (_city == null)
		{
			_busy = false;
			yield break;
		}
		Rect playableBounds = _city.PlayableBounds;
		Vector3 position = _city.transform.position;
		float num = Mathf.Max(playableBounds.width, playableBounds.height) + 24f;
		Vector2 vector = new Vector2(playableBounds.center.x + position.x, playableBounds.center.y + position.z);
		_area = new Rect(vector - Vector2.one * num * 0.5f, Vector2.one * num);
		float num2 = CityTop();
		int num3 = Mathf.Clamp(Mathf.ClosestPowerOfTwo(Resolution), 1024, 8192);
		if (SystemInfo.graphicsMemorySize > 0 && SystemInfo.graphicsMemorySize < 2500)
		{
			num3 = Mathf.Min(num3, 2048);
		}
		int tilePx = num3 / 4;
		int num4 = tilePx * 2;
		float tileW = num / 4f;
		if (_rt == null || _rt.width != num3)
		{
			if (_rt != null)
			{
				_rt.Release();
				Object.Destroy(_rt);
			}
			_rt = new RenderTexture(num3, num3, GraphicsFormat.R8G8B8A8_SRGB, GraphicsFormat.None)
			{
				name = "Satellite Map",
				useMipMap = true,
				autoGenerateMips = false,
				filterMode = FilterMode.Trilinear,
				anisoLevel = 4,
				wrapMode = TextureWrapMode.Clamp
			};
			_rt.Create();
		}
		RenderTexture big = (_big = new RenderTexture(num4, num4, GraphicsFormat.R8G8B8A8_SRGB, GraphicsFormat.D32_SFloat_S8_UInt)
		{
			name = "Satellite Tile (2x)"
		});
		RenderTexture small = (_small = new RenderTexture(tilePx, tilePx, GraphicsFormat.R8G8B8A8_SRGB, GraphicsFormat.None)
		{
			name = "Satellite Tile",
			filterMode = FilterMode.Bilinear
		});
		big.Create();
		small.Create();
		GameObject camGo = (_camGo = new GameObject("Satellite Camera")
		{
			hideFlags = HideFlags.DontSave
		});
		camGo.transform.SetParent(base.transform, worldPositionStays: false);
		Camera cam = camGo.AddComponent<Camera>();
		cam.enabled = false;
		cam.orthographic = true;
		cam.orthographicSize = tileW * 0.5f;
		cam.aspect = 1f;
		float camY = num2 + 25f;
		cam.nearClipPlane = 1f;
		cam.farClipPlane = camY + 60f;
		cam.clearFlags = CameraClearFlags.Color;
		cam.backgroundColor = new Color(0.05f, 0.055f, 0.06f, 1f);
		cam.cullingMask = -1879048229;
		cam.allowHDR = false;
		cam.allowMSAA = false;
		cam.useOcclusionCulling = false;
		cam.targetTexture = big;
		UniversalAdditionalCameraData universalAdditionalCameraData = cam.GetUniversalAdditionalCameraData();
		universalAdditionalCameraData.renderPostProcessing = false;
		universalAdditionalCameraData.antialiasing = AntialiasingMode.None;
		universalAdditionalCameraData.renderShadows = true;
		universalAdditionalCameraData.requiresColorOption = CameraOverrideOption.Off;
		GameObject gameObject = (_sunGo = new GameObject("Satellite Sun")
		{
			hideFlags = HideFlags.DontSave
		});
		gameObject.transform.SetParent(base.transform, worldPositionStays: false);
		gameObject.transform.rotation = Quaternion.Euler(54f, -32f, 0f);
		Light sun = gameObject.AddComponent<Light>();
		sun.type = LightType.Directional;
		sun.color = new Color(1f, 0.95f, 0.87f);
		sun.intensity = 1.55f;
		sun.shadows = LightShadows.Soft;
		sun.shadowStrength = 0.78f;
		sun.shadowBias = 0.6f;
		sun.shadowNormalBias = 0.8f;
		sun.enabled = false;
		_cullers = new List<CityFoliageCuller>(CityFoliageCuller.All).ToArray();
		CityFoliageCuller[] cullers = _cullers;
		foreach (CityFoliageCuller cityFoliageCuller in cullers)
		{
			if (cityFoliageCuller != null)
			{
				cityFoliageCuller.ShowAll(on: true);
			}
		}
		for (int ty = 0; ty < 4; ty++)
		{
			for (int tx = 0; tx < 4; tx++)
			{
				if (_city == null)
				{
					break;
				}
				if (cam == null)
				{
					break;
				}
				float x = _area.xMin + ((float)tx + 0.5f) * tileW;
				float z = _area.yMin + ((float)ty + 0.5f) * tileW;
				camGo.transform.SetPositionAndRotation(new Vector3(x, camY, z), Quaternion.Euler(90f, 0f, 0f));
				yield return null;
				if (cam == null)
				{
					break;
				}
				RenderInDaylight(cam, sun, camY);
				Graphics.Blit(big, small);
				Graphics.CopyTexture(small, 0, 0, 0, 0, tilePx, tilePx, _rt, 0, 0, tx * tilePx, ty * tilePx);
				_progress = ((float)(ty * 4 + tx) + 1f) / 16f;
			}
		}
		_rt.GenerateMips();
		ReleaseTrees();
		_ready = _city != null;
		_busy = false;
		_progress = 1f;
		_routine = null;
	}

	private float CityTop()
	{
		float num = 80f;
		Transform transform = ((_city != null) ? _city.GeneratedRoot : null);
		if (transform == null)
		{
			return 400f;
		}
		MeshRenderer[] componentsInChildren = transform.GetComponentsInChildren<MeshRenderer>(includeInactive: false);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			float y = componentsInChildren[i].bounds.max.y;
			if (y > num && y < 2000f)
			{
				num = y;
			}
		}
		return Mathf.Min(num, 1200f);
	}

	private static void RenderInDaylight(Camera cam, Light sun, float camY)
	{
		Light sun2 = RenderSettings.sun;
		bool flag = sun2 != null && sun2.enabled;
		SphericalHarmonicsL2 ambientProbe = RenderSettings.ambientProbe;
		AmbientMode ambientMode = RenderSettings.ambientMode;
		bool fog = RenderSettings.fog;
		float reflectionIntensity = RenderSettings.reflectionIntensity;
		float globalFloat = Shader.GetGlobalFloat(WetnessId);
		float lodBias = QualitySettings.lodBias;
		int maximumLODLevel = QualitySettings.maximumLODLevel;
		UniversalRenderPipelineAsset universalRenderPipelineAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
		float shadowDistance = 0f;
		float smallMeshScreenPercentage = 0f;
		int shadowCascadeCount = 1;
		int mainLightShadowmapResolution = 2048;
		if (universalRenderPipelineAsset != null)
		{
			shadowDistance = universalRenderPipelineAsset.shadowDistance;
			shadowCascadeCount = universalRenderPipelineAsset.shadowCascadeCount;
			mainLightShadowmapResolution = universalRenderPipelineAsset.mainLightShadowmapResolution;
			smallMeshScreenPercentage = universalRenderPipelineAsset.smallMeshScreenPercentage;
		}
		List<Renderer> list = new List<Renderer>();
		try
		{
			if (sun2 != null)
			{
				sun2.enabled = false;
			}
			sun.enabled = true;
			RenderSettings.sun = sun;
			RenderSettings.ambientMode = AmbientMode.Custom;
			RenderSettings.ambientProbe = DaySky();
			RenderSettings.fog = false;
			RenderSettings.reflectionIntensity = 0.55f;
			Shader.SetGlobalFloat(WetnessId, 0f);
			QualitySettings.lodBias = 12f;
			QualitySettings.maximumLODLevel = 0;
			if (universalRenderPipelineAsset != null)
			{
				universalRenderPipelineAsset.shadowDistance = camY + 60f;
				universalRenderPipelineAsset.shadowCascadeCount = 1;
				universalRenderPipelineAsset.mainLightShadowmapResolution = 4096;
				universalRenderPipelineAsset.smallMeshScreenPercentage = 0f;
			}
			foreach (CityRain item in CityRain.All)
			{
				Renderer[] componentsInChildren = item.GetComponentsInChildren<Renderer>();
				foreach (Renderer renderer in componentsInChildren)
				{
					if (renderer.enabled)
					{
						renderer.enabled = false;
						list.Add(renderer);
					}
				}
			}
			cam.Render();
		}
		finally
		{
			foreach (Renderer item2 in list)
			{
				if (item2 != null)
				{
					item2.enabled = true;
				}
			}
			if (universalRenderPipelineAsset != null)
			{
				universalRenderPipelineAsset.shadowDistance = shadowDistance;
				universalRenderPipelineAsset.shadowCascadeCount = shadowCascadeCount;
				universalRenderPipelineAsset.mainLightShadowmapResolution = mainLightShadowmapResolution;
				universalRenderPipelineAsset.smallMeshScreenPercentage = smallMeshScreenPercentage;
			}
			QualitySettings.lodBias = lodBias;
			QualitySettings.maximumLODLevel = maximumLODLevel;
			Shader.SetGlobalFloat(WetnessId, globalFloat);
			RenderSettings.reflectionIntensity = reflectionIntensity;
			RenderSettings.fog = fog;
			RenderSettings.ambientProbe = ambientProbe;
			RenderSettings.ambientMode = ambientMode;
			RenderSettings.sun = sun2;
			sun.enabled = false;
			if (sun2 != null)
			{
				sun2.enabled = flag;
			}
		}
	}

	private static SphericalHarmonicsL2 DaySky()
	{
		SphericalHarmonicsL2 result = default(SphericalHarmonicsL2);
		result.AddAmbientLight(new Color(0.36f, 0.4f, 0.46f));
		result.AddDirectionalLight(Vector3.up, new Color(0.5f, 0.6f, 0.78f), 0.7f);
		result.AddDirectionalLight(Vector3.down, new Color(0.3f, 0.27f, 0.22f), 0.35f);
		return result;
	}
}
