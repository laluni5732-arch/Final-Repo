using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Bounties;

public static class BountyStudio
{
	public sealed class Scan : IDisposable
	{
		public float Yaw;

		private Transform _subject;

		private readonly float _height;

		private bool _disposed;

		public RenderTexture Texture { get; private set; }

		internal Scan(BountyDefinition def, int width, int height)
		{
			_height = def.height;
			Texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
			{
				antiAliasing = 4,
				name = "HSC Scan"
			};
			Texture.Create();
			_subject = Pose(def, 180f);
			Yaw = 180f;
			Frame((float)width / (float)height);
			_cam.targetTexture = Texture;
			_cam.enabled = true;
		}

		private void Frame(float aspect)
		{
			_cam.aspect = aspect;
			Vector3 vector = _subject.position + Vector3.up * _height * 0.5f;
			float num = _height * 1.18f * 0.5f / Mathf.Tan(_cam.fieldOfView * 0.5f * (MathF.PI / 180f));
			_cam.transform.position = vector + Vector3.back * num + Vector3.up * _height * 0.05f;
			_cam.transform.rotation = Quaternion.LookRotation(vector - _cam.transform.position, Vector3.up);
		}

		public void Update(float spinSpeed, float dragDegrees)
		{
			if (!_disposed && !(_subject == null))
			{
				Yaw += spinSpeed * Time.unscaledDeltaTime + dragDegrees;
				_subject.localRotation = Quaternion.Euler(0f, Yaw, 0f);
			}
		}

		public void Dispose()
		{
			if (!_disposed)
			{
				_disposed = true;
				if (_cam != null && _cam.targetTexture == Texture)
				{
					_cam.enabled = false;
					_cam.targetTexture = null;
				}
				if (_subject != null)
				{
					UnityEngine.Object.Destroy(_subject.gameObject);
				}
				if (Texture != null)
				{
					Texture.Release();
					UnityEngine.Object.Destroy(Texture);
				}
				if (_activeScan == this)
				{
					_activeScan = null;
				}
			}
		}
	}

	public const int Layer = 31;

	private const int PortraitW = 256;

	private const int PortraitH = 320;

	private static readonly Vector3 Origin = new Vector3(0f, -4000f, 0f);

	private static GameObject _root;

	private static Camera _cam;

	private static readonly Dictionary<BountyDefinition, Texture2D> Portraits = new Dictionary<BountyDefinition, Texture2D>();

	private static Scan _activeScan;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_root = null;
		_cam = null;
		Portraits.Clear();
		_activeScan = null;
	}

	private static void EnsureStudio()
	{
		if (_root != null)
		{
			ExcludeFromOtherCameras();
			return;
		}
		_root = new GameObject("HSC Scan Studio")
		{
			hideFlags = HideFlags.DontSave
		};
		_root.transform.position = Origin;
		GameObject gameObject = new GameObject("Studio Camera");
		gameObject.transform.SetParent(_root.transform, worldPositionStays: false);
		_cam = gameObject.AddComponent<Camera>();
		_cam.enabled = false;
		_cam.clearFlags = CameraClearFlags.Color;
		_cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
		_cam.cullingMask = int.MinValue;
		_cam.nearClipPlane = 0.05f;
		_cam.farClipPlane = 40f;
		_cam.fieldOfView = 24f;
		_cam.allowHDR = false;
		_cam.allowMSAA = true;
		UniversalAdditionalCameraData universalAdditionalCameraData = _cam.GetUniversalAdditionalCameraData();
		universalAdditionalCameraData.renderPostProcessing = false;
		universalAdditionalCameraData.antialiasing = AntialiasingMode.None;
		universalAdditionalCameraData.renderShadows = false;
		universalAdditionalCameraData.requiresDepthTexture = false;
		universalAdditionalCameraData.requiresColorTexture = false;
		AddLight(new Vector3(1.6f, 2.8f, -3.2f), new Color(1f, 0.96f, 0.92f), 14f, 14f);
		AddLight(new Vector3(-2.4f, 2.2f, -1.5f), new Color(0.45f, 0.8f, 1f), 9f, 12f);
		AddLight(new Vector3(0.5f, 2.6f, 2.6f), new Color(1f, 0.35f, 0.4f), 12f, 12f);
		ExcludeFromOtherCameras();
	}

	private static void AddLight(Vector3 local, Color c, float intensity, float range)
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
		light.cullingMask = int.MinValue;
	}

	private static void ExcludeFromOtherCameras()
	{
		Camera[] allCameras = Camera.allCameras;
		foreach (Camera camera in allCameras)
		{
			if (camera != _cam)
			{
				camera.cullingMask &= int.MaxValue;
			}
		}
	}

	private static Transform Pose(BountyDefinition def, float yaw)
	{
		GameObject gameObject = new GameObject("Subject " + def.subjectName);
		gameObject.transform.SetParent(_root.transform, worldPositionStays: false);
		gameObject.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
		Transform transform = BountyTarget.SpawnModel(def, gameObject.transform);
		Transform[] componentsInChildren = gameObject.GetComponentsInChildren<Transform>(includeInactive: true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].gameObject.layer = 31;
		}
		Renderer[] componentsInChildren2 = gameObject.GetComponentsInChildren<Renderer>(includeInactive: true);
		for (int i = 0; i < componentsInChildren2.Length; i++)
		{
			componentsInChildren2[i].shadowCastingMode = ShadowCastingMode.Off;
		}
		BountyRig bountyRig = transform.gameObject.AddComponent<BountyRig>();
		bountyRig.Hunch = def.hunch;
		bountyRig.AlwaysPose = true;
		bountyRig.Init(gameObject.transform, null);
		bountyRig.ApplyNow();
		return gameObject.transform;
	}

	public static Texture Portrait(BountyDefinition def)
	{
		if (def == null)
		{
			return null;
		}
		if (def.portrait != null)
		{
			return def.portrait;
		}
		if (Portraits.TryGetValue(def, out var value) && value != null)
		{
			return value;
		}
		Texture2D texture2D = null;
		try
		{
			texture2D = RenderPortrait(def);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		if (texture2D == null)
		{
			texture2D = Blank();
		}
		Portraits[def] = texture2D;
		return texture2D;
	}

	private static Texture2D RenderPortrait(BountyDefinition def)
	{
		if (!Application.isPlaying)
		{
			return null;
		}
		EnsureStudio();
		Transform transform = Pose(def, 180f);
		BountyRig componentInChildren = transform.GetComponentInChildren<BountyRig>();
		float height = def.height;
		Vector3 vector = ((componentInChildren != null && componentInChildren.Head != null) ? componentInChildren.Head.position : (transform.position + Vector3.up * height * 0.9f));
		Vector3 vector2 = vector + Vector3.down * height * 0.015f;
		float num = height * 0.34f * 0.5f / Mathf.Tan(_cam.fieldOfView * 0.5f * (MathF.PI / 180f));
		_cam.transform.position = vector2 + transform.forward * num + Vector3.down * height * 0.02f;
		_cam.transform.rotation = Quaternion.LookRotation(vector2 - _cam.transform.position, Vector3.up);
		_cam.aspect = 0.8f;
		float y = _cam.WorldToViewportPoint(vector + Vector3.up * height * 0.045f).y;
		RenderTexture temporary = RenderTexture.GetTemporary(256, 320, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
		bool fog = RenderSettings.fog;
		RenderSettings.fog = false;
		_cam.targetTexture = temporary;
		_cam.Render();
		_cam.targetTexture = null;
		RenderSettings.fog = fog;
		RenderTexture active = RenderTexture.active;
		RenderTexture.active = temporary;
		Texture2D texture2D = new Texture2D(256, 320, TextureFormat.RGBA32, mipChain: false);
		texture2D.ReadPixels(new Rect(0f, 0f, 256f, 320f), 0, 0);
		texture2D.Apply(updateMipmaps: false);
		RenderTexture.active = active;
		RenderTexture.ReleaseTemporary(temporary);
		UnityEngine.Object.Destroy(transform.gameObject);
		Texture2D result = Sketch(texture2D.GetPixels(), y);
		UnityEngine.Object.Destroy(texture2D);
		return result;
	}

	private static Texture2D Sketch(Color[] src, float eyeY)
	{
		int w = 256;
		int h = 320;
		int num = w * h;
		float[] array = new float[num];
		float[] array2 = new float[num];
		bool flag = false;
		for (int i = 0; i < num; i++)
		{
			Color color = src[i];
			array2[i] = color.a;
			if (color.a < 0.99f)
			{
				flag = true;
			}
			array[i] = color.r * 0.3f + color.g * 0.59f + color.b * 0.11f;
		}
		if (!flag)
		{
			for (int j = 0; j < num; j++)
			{
				array2[j] = Mathf.Clamp01(array[j] * 12f);
			}
		}
		float num2 = 0.0001f;
		for (int k = 0; k < num; k++)
		{
			if (array2[k] > 0.5f)
			{
				num2 = Mathf.Max(num2, array[k]);
			}
		}
		for (int l = 0; l < num; l++)
		{
			array[l] = Mathf.Sqrt(Mathf.Clamp01(array[l] / num2)) * array2[l];
		}
		float[] array3 = new float[num];
		for (int m = 0; m < h; m++)
		{
			for (int n = 0; n < w; n++)
			{
				float num3 = Sobel(array, n, m) * 1.25f + Sobel(array2, n, m) * 0.9f;
				array3[m * w + n] = Mathf.Clamp01((num3 - 0.17f) * 1.5f);
			}
		}
		float[] array4 = new float[num];
		for (int num4 = 0; num4 < h; num4++)
		{
			for (int num5 = 0; num5 < w; num5++)
			{
				float num6 = 0f;
				int num7 = 0;
				for (int num8 = -3; num8 <= 3; num8 += 2)
				{
					for (int num9 = -3; num9 <= 3; num9 += 2)
					{
						int num10 = Mathf.Clamp(num5 + num9, 0, w - 1);
						int num11 = Mathf.Clamp(num4 + num8, 0, h - 1);
						num6 += array3[num11 * w + num10];
						num7++;
					}
				}
				array4[num4 * w + num5] = num6 / (float)num7;
			}
		}
		Color b = new Color(0.055f, 0.1f, 0.15f);
		Color a = new Color(0.03f, 0.055f, 0.085f);
		Color b2 = new Color(0.16f, 0.035f, 0.06f);
		Color color2 = new Color(0.82f, 0.95f, 1f);
		Color color3 = new Color(0.3f, 0.75f, 1f);
		int num12 = Mathf.Clamp(Mathf.RoundToInt(eyeY * (float)h), 2, h - 3);
		Color[] array5 = new Color[num];
		for (int num13 = 0; num13 < h; num13++)
		{
			for (int num14 = 0; num14 < w; num14++)
			{
				int num15 = num13 * w + num14;
				float num16 = (float)num14 / (float)(w - 1);
				float t = (float)num13 / (float)(h - 1);
				Color color4 = Color.Lerp(Color.Lerp(a, b, t), b2, Mathf.SmoothStep(0.45f, 1f, num16) * 0.55f);
				float num17 = 1f - 0.35f * Mathf.Pow(Mathf.Abs(num16 - 0.45f) * 1.6f, 2f);
				Color color5 = color4 * num17 + color3 * (array[num15] * 0.07f) + color3 * (array4[num15] * 0.55f) + color2 * array3[num15];
				if (num13 == num12 || num13 == num12 + 1)
				{
					float t2 = ((num13 == num12) ? 0.55f : 0.25f);
					color5 = Color.Lerp(color5, color3 * 1.2f, t2);
				}
				color5.a = 1f;
				array5[num15] = color5;
			}
		}
		Texture2D texture2D = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false);
		texture2D.name = "Portrait";
		texture2D.wrapMode = TextureWrapMode.Clamp;
		texture2D.hideFlags = HideFlags.DontSave;
		texture2D.SetPixels(array5);
		texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
		return texture2D;
		float Sobel(float[] array6, int x, int y)
		{
			float num18 = 0f - P(-1, -1) - 2f * P(-1, 0) - P(-1, 1) + P(1, -1) + 2f * P(1, 0) + P(1, 1);
			float num19 = 0f - P(-1, -1) - 2f * P(0, -1) - P(1, -1) + P(-1, 1) + 2f * P(0, 1) + P(1, 1);
			return Mathf.Sqrt(num18 * num18 + num19 * num19);
			float P(int dx, int dy)
			{
				return array6[Mathf.Clamp(y + dy, 0, h - 1) * w + Mathf.Clamp(x + dx, 0, w - 1)];
			}
		}
	}

	private static Texture2D Blank()
	{
		Texture2D texture2D = new Texture2D(4, 5, TextureFormat.RGBA32, mipChain: false)
		{
			hideFlags = HideFlags.DontSave
		};
		Color[] array = new Color[20];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = new Color(0.04f, 0.08f, 0.12f);
		}
		texture2D.SetPixels(array);
		texture2D.Apply();
		return texture2D;
	}

	public static Scan BeginScan(BountyDefinition def, int width = 560, int height = 700)
	{
		if (!Application.isPlaying || def == null)
		{
			return null;
		}
		EnsureStudio();
		_activeScan?.Dispose();
		_activeScan = new Scan(def, width, height);
		return _activeScan;
	}
}
