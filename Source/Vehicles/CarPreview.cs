using System;
using CyberpunkCity;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Vehicles;

public sealed class CarPreview : IDisposable
{
	public const int Layer = 29;

	private static readonly Vector3 Origin = new Vector3(0f, -8000f, 0f);

	public float Yaw = 215f;

	private readonly GameObject _root;

	private readonly Camera _cam;

	private GameObject _car;

	private CityCarFactory.Kind _kind;

	private Material _paint;

	private Material _rim;

	private Material _glass;

	private GlowKit _glow;

	private Material _floorMat;

	public RenderTexture Texture { get; private set; }

	public CarPreview(int width, int height)
	{
		_root = new GameObject("Car Preview Studio")
		{
			hideFlags = HideFlags.DontSave
		};
		_root.transform.position = Origin;
		Texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
		{
			antiAliasing = 4,
			name = "Car Preview",
			hideFlags = HideFlags.DontSave
		};
		Texture.Create();
		GameObject gameObject = new GameObject("Preview Camera");
		gameObject.transform.SetParent(_root.transform, worldPositionStays: false);
		_cam = gameObject.AddComponent<Camera>();
		_cam.clearFlags = CameraClearFlags.Color;
		_cam.backgroundColor = new Color(0.02f, 0.03f, 0.05f, 1f);
		_cam.cullingMask = 536870912;
		_cam.nearClipPlane = 0.1f;
		_cam.farClipPlane = 60f;
		_cam.fieldOfView = 26f;
		_cam.allowHDR = false;
		_cam.allowMSAA = true;
		_cam.targetTexture = Texture;
		_cam.aspect = (float)width / (float)height;
		UniversalAdditionalCameraData universalAdditionalCameraData = _cam.GetUniversalAdditionalCameraData();
		universalAdditionalCameraData.renderPostProcessing = false;
		universalAdditionalCameraData.antialiasing = AntialiasingMode.None;
		universalAdditionalCameraData.renderShadows = false;
		gameObject.transform.localPosition = new Vector3(0f, 1.9f, -11f);
		gameObject.transform.LookAt(Origin + new Vector3(0f, 0.6f, 0f));
		Light(new Vector3(3.5f, 4f, -4f), new Color(1f, 0.97f, 0.92f), 30f, 16f);
		Light(new Vector3(-4f, 3f, -2f), new Color(0.45f, 0.8f, 1f), 18f, 14f);
		Light(new Vector3(0.5f, 3.5f, 4.5f), new Color(1f, 0.35f, 0.6f), 22f, 14f);
		Light(new Vector3(0f, 6f, 0f), new Color(0.9f, 0.92f, 1f), 14f, 12f);
		GameObject gameObject2 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
		gameObject2.name = "Floor";
		UnityEngine.Object.Destroy(gameObject2.GetComponent<Collider>());
		gameObject2.transform.SetParent(_root.transform, worldPositionStays: false);
		gameObject2.transform.localPosition = new Vector3(0f, -0.02f, 0f);
		gameObject2.transform.localScale = new Vector3(7f, 0.02f, 7f);
		Shader shader = Shader.Find("Universal Render Pipeline/Lit");
		_floorMat = new Material(shader)
		{
			hideFlags = HideFlags.DontSave
		};
		_floorMat.SetColor("_BaseColor", new Color(0.018f, 0.02f, 0.026f));
		_floorMat.SetFloat("_Metallic", 0.2f);
		_floorMat.SetFloat("_Smoothness", 0.6f);
		gameObject2.GetComponent<Renderer>().sharedMaterial = _floorMat;
		gameObject2.layer = 29;
		Camera[] allCameras = Camera.allCameras;
		foreach (Camera camera in allCameras)
		{
			if (camera != _cam)
			{
				camera.cullingMask &= -536870913;
			}
		}
	}

	private void Light(Vector3 local, Color c, float intensity, float range)
	{
		GameObject gameObject = new GameObject("Studio Light");
		gameObject.transform.SetParent(_root.transform, worldPositionStays: false);
		gameObject.transform.localPosition = local;
		Light light = gameObject.AddComponent<Light>();
		light.type = LightType.Point;
		light.color = c;
		light.intensity = intensity;
		light.range = range;
		light.shadows = LightShadows.None;
		light.cullingMask = 536870912;
	}

	public void Show(CityCarFactory.Kind kind, Material paint)
	{
		Show(kind, paint, null, null, null);
	}

	public void Show(CityCarFactory.Kind kind, Material paint, Material rim, Material glass, GlowKit glow)
	{
		if (!(_car != null) || kind != _kind || !(paint == _paint) || !(rim == _rim) || !(glass == _glass) || glow != _glow)
		{
			_kind = kind;
			_paint = paint;
			_rim = rim;
			_glass = glass;
			_glow = glow;
			if (_car != null)
			{
				UnityEngine.Object.Destroy(_car);
			}
			_car = CarDisplay.Build(_root.transform, kind, paint, collider: false, "Preview Car", rim, glass);
			CarDisplay.SetLayer(_car, 29);
			CarUnderglow.Set(_car, CityCarFactory.Get(kind), glow, 29);
			Renderer[] componentsInChildren = _car.GetComponentsInChildren<Renderer>();
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].shadowCastingMode = ShadowCastingMode.Off;
			}
			CityCarFactory.Model model = CityCarFactory.Get(kind);
			float num = model?.length ?? 4.6f;
			_cam.transform.localPosition = new Vector3(0f, 1.45f + num * 0.06f, 0f - (num * 1.45f + 1f));
			_cam.transform.LookAt(_root.transform.position + new Vector3(0f, (model?.height ?? 1.5f) * 0.4f, 0f));
			Update(0f, 0f);
		}
	}

	public void Update(float spin, float drag)
	{
		Yaw += spin * Time.unscaledDeltaTime + drag;
		if (_car != null)
		{
			_car.transform.localRotation = Quaternion.Euler(0f, Yaw, 0f);
		}
	}

	public void Dispose()
	{
		if (_cam != null)
		{
			_cam.targetTexture = null;
		}
		if (_root != null)
		{
			UnityEngine.Object.Destroy(_root);
		}
		if (_floorMat != null)
		{
			UnityEngine.Object.Destroy(_floorMat);
		}
		if (Texture != null)
		{
			Texture.Release();
			UnityEngine.Object.Destroy(Texture);
		}
		Texture = null;
	}
}
