using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CyberpunkCity;

[RequireComponent(typeof(ReflectionProbe))]
public class CityProbeRefresher : MonoBehaviour
{
	private RenderTexture _cube;

	private IEnumerator Start()
	{
		yield return null;
		Capture();
	}

	public void Capture()
	{
		ReflectionProbe component = GetComponent<ReflectionProbe>();
		if (_cube == null)
		{
			_cube = new RenderTexture(component.resolution, component.resolution, 24, RenderTextureFormat.ARGBHalf)
			{
				dimension = TextureDimension.Cube,
				useMipMap = true,
				autoGenerateMips = true,
				name = base.name + " Cubemap"
			};
			_cube.Create();
		}
		GameObject gameObject = new GameObject("Probe Capture Camera");
		Camera camera = gameObject.AddComponent<Camera>();
		camera.enabled = false;
		camera.nearClipPlane = 0.05f;
		camera.farClipPlane = 600f;
		camera.allowHDR = true;
		camera.clearFlags = CameraClearFlags.Skybox;
		gameObject.GetComponent<Camera>().GetUniversalAdditionalCameraData().renderPostProcessing = false;
		gameObject.transform.position = base.transform.position + component.center;
		camera.RenderToCubemap(_cube, 63);
		component.mode = ReflectionProbeMode.Custom;
		component.customBakedTexture = _cube;
		Object.Destroy(gameObject);
	}

	private void OnDestroy()
	{
		if (_cube != null)
		{
			_cube.Release();
			Object.Destroy(_cube);
		}
	}
}
