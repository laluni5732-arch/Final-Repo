using System;
using System.Collections.Generic;
using Bounties;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Characters;

public static class CharacterStudio
{
	public sealed class Preview : IDisposable
	{
		public float Yaw = 180f;

		private Transform _subject;

		private BountyRig _rig;

		public RenderTexture Texture { get; private set; }

		public CharacterDefinition Character { get; private set; }

		internal Preview(int width, int height)
		{
			Texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
			{
				antiAliasing = 4,
				name = "Character Preview",
				hideFlags = HideFlags.DontSave
			};
			Texture.Create();
			_previewCam.targetTexture = Texture;
			_previewCam.aspect = (float)width / (float)height;
			_previewCam.enabled = true;
		}

		public void Show(CharacterDefinition def)
		{
			if (!(def == Character) || !(_subject != null))
			{
				Character = def;
				if (_subject != null)
				{
					UnityEngine.Object.Destroy(_subject.gameObject);
				}
				_subject = Stand(def, Yaw, out _rig);
				if (_floorMat != null)
				{
					_floorMat.color = ((def != null) ? Color.Lerp(def.accent, Color.white, 0.35f) : Color.white);
				}
				float num = ((def != null) ? def.height : 1.8f);
				float num2 = Mathf.Max(1.5f, num) * 1.28f;
				Vector3 vector = _subject.position + Vector3.up * Mathf.Max(1.5f, num) * 0.5f;
				float num3 = num2 * 0.5f / Mathf.Tan(_previewCam.fieldOfView * 0.5f * (MathF.PI / 180f));
				_previewCam.transform.position = vector + Vector3.back * num3 + Vector3.up * num * 0.1f;
				_previewCam.transform.rotation = Quaternion.LookRotation(vector - _previewCam.transform.position, Vector3.up);
			}
		}

		public void Update(float spinSpeed, float dragDegrees)
		{
			if (!(_subject == null))
			{
				Yaw += spinSpeed * Time.unscaledDeltaTime + dragDegrees;
				_subject.localRotation = Quaternion.Euler(0f, Yaw, 0f);
				if (_rig != null)
				{
					_rig.MoveSpeed = 0f;
				}
			}
		}

		public void Dispose()
		{
			if (_previewCam != null && _previewCam.targetTexture == Texture)
			{
				_previewCam.enabled = false;
				_previewCam.targetTexture = null;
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
			Texture = null;
		}
	}

	public const int Layer = 30;

	private static readonly Vector3 Origin = new Vector3(0f, -6000f, 0f);

	private static GameObject _root;

	private static Camera _previewCam;

	private static Camera _portraitCam;

	private static Material _floorMat;

	private static readonly Dictionary<CharacterDefinition, Texture> Portraits = new Dictionary<CharacterDefinition, Texture>();

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_root = null;
		_previewCam = (_portraitCam = null);
		_floorMat = null;
		Portraits.Clear();
	}

	private static void Ensure()
	{
		if (_root != null)
		{
			Exclude();
			return;
		}
		_root = new GameObject("Character Studio")
		{
			hideFlags = HideFlags.DontSave
		};
		_root.transform.position = Origin;
		_previewCam = MakeCamera("Preview Camera", 30f);
		_portraitCam = MakeCamera("Portrait Camera", 22f);
		_portraitCam.enabled = false;
		AddLight(new Vector3(1.8f, 3f, -3.4f), new Color(1f, 0.96f, 0.92f), 16f, 16f);
		AddLight(new Vector3(-2.6f, 2.2f, -1.6f), new Color(0.45f, 0.8f, 1f), 9f, 12f);
		AddLight(new Vector3(0.4f, 2.8f, 2.6f), new Color(1f, 0.35f, 0.45f), 14f, 12f);
		AddLight(new Vector3(0f, 0.4f, -2.2f), new Color(0.6f, 0.7f, 0.9f), 3f, 6f);
		GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
		gameObject.name = "Floor Ring";
		UnityEngine.Object.Destroy(gameObject.GetComponent<Collider>());
		gameObject.transform.SetParent(_root.transform, worldPositionStays: false);
		gameObject.transform.localPosition = new Vector3(0f, 0.01f, 0f);
		gameObject.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
		gameObject.transform.localScale = Vector3.one * 2.6f;
		gameObject.layer = 30;
		_floorMat = new Material(Shader.Find("Sprites/Default"))
		{
			hideFlags = HideFlags.DontSave,
			mainTexture = RingTexture()
		};
		gameObject.GetComponent<Renderer>().sharedMaterial = _floorMat;
		Exclude();
	}

	private static Camera MakeCamera(string name, float fov)
	{
		GameObject gameObject = new GameObject(name);
		gameObject.transform.SetParent(_root.transform, worldPositionStays: false);
		Camera camera = gameObject.AddComponent<Camera>();
		camera.clearFlags = CameraClearFlags.Color;
		camera.backgroundColor = new Color(0.025f, 0.035f, 0.055f, 1f);
		camera.cullingMask = 1073741824;
		camera.nearClipPlane = 0.05f;
		camera.farClipPlane = 40f;
		camera.fieldOfView = fov;
		camera.allowHDR = false;
		camera.allowMSAA = true;
		camera.enabled = false;
		UniversalAdditionalCameraData universalAdditionalCameraData = camera.GetUniversalAdditionalCameraData();
		universalAdditionalCameraData.renderPostProcessing = false;
		universalAdditionalCameraData.antialiasing = AntialiasingMode.None;
		universalAdditionalCameraData.renderShadows = false;
		universalAdditionalCameraData.requiresDepthTexture = false;
		universalAdditionalCameraData.requiresColorTexture = false;
		return camera;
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
		light.cullingMask = 1073741824;
	}

	private static void Exclude()
	{
		Camera[] allCameras = Camera.allCameras;
		foreach (Camera camera in allCameras)
		{
			if (camera != _previewCam && camera != _portraitCam)
			{
				camera.cullingMask &= -1073741825;
			}
		}
	}

	private static Texture2D RingTexture()
	{
		Texture2D texture2D = new Texture2D(128, 128, TextureFormat.RGBA32, mipChain: false)
		{
			hideFlags = HideFlags.DontSave,
			wrapMode = TextureWrapMode.Clamp
		};
		Color[] array = new Color[16384];
		for (int i = 0; i < 128; i++)
		{
			for (int j = 0; j < 128; j++)
			{
				float num = new Vector2((float)j - 64f + 0.5f, (float)i - 64f + 0.5f).magnitude / 64f;
				float num2 = Mathf.Exp(0f - Mathf.Pow((num - 0.82f) / 0.035f, 2f));
				float num3 = Mathf.Clamp01(1f - num) * 0.35f;
				array[i * 128 + j] = new Color(1f, 1f, 1f, Mathf.Clamp01(num2 + num3));
			}
		}
		texture2D.SetPixels(array);
		texture2D.Apply();
		return texture2D;
	}

	private static void SetLayer(GameObject go)
	{
		Transform[] componentsInChildren = go.GetComponentsInChildren<Transform>(includeInactive: true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].gameObject.layer = 30;
		}
		Renderer[] componentsInChildren2 = go.GetComponentsInChildren<Renderer>(includeInactive: true);
		for (int i = 0; i < componentsInChildren2.Length; i++)
		{
			componentsInChildren2[i].shadowCastingMode = ShadowCastingMode.Off;
		}
	}

	private static Transform Stand(CharacterDefinition def, float yaw, out BountyRig rig)
	{
		GameObject gameObject = new GameObject("Character " + ((def != null) ? def.displayName : "?"));
		gameObject.transform.SetParent(_root.transform, worldPositionStays: false);
		gameObject.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
		rig = CharacterModels.Spawn(def, gameObject.transform);
		SetLayer(gameObject);
		if (rig != null)
		{
			rig.ApplyNow();
		}
		return gameObject.transform;
	}

	public static Texture Portrait(CharacterDefinition def, Color background)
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
		Texture texture = null;
		try
		{
			texture = RenderPortrait(def, background);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		Portraits[def] = texture;
		return texture;
	}

	private static Texture RenderPortrait(CharacterDefinition def, Color background)
	{
		if (!Application.isPlaying)
		{
			return null;
		}
		Ensure();
		BountyRig rig;
		Transform transform = Stand(def, 198f, out rig);
		float height = def.height;
		Vector3 vector = ((rig != null && rig.Head != null) ? rig.Head.position : (transform.position + Vector3.up * height * 0.88f)) + Vector3.down * height * 0.05f;
		float num = Mathf.Max(0.55f, height * 0.42f) * 0.5f / Mathf.Tan(_portraitCam.fieldOfView * 0.5f * (MathF.PI / 180f));
		_portraitCam.transform.position = vector + Vector3.back * num + Vector3.up * height * 0.02f;
		_portraitCam.transform.rotation = Quaternion.LookRotation(vector - _portraitCam.transform.position, Vector3.up);
		_portraitCam.aspect = 0.8f;
		_portraitCam.backgroundColor = background;
		RenderTexture renderTexture = new RenderTexture(256, 320, 24, RenderTextureFormat.ARGB32)
		{
			antiAliasing = 4,
			name = "Portrait " + def.displayName,
			hideFlags = HideFlags.DontSave
		};
		renderTexture.Create();
		bool fog = RenderSettings.fog;
		RenderSettings.fog = false;
		_portraitCam.targetTexture = renderTexture;
		_portraitCam.Render();
		_portraitCam.targetTexture = null;
		RenderSettings.fog = fog;
		transform.gameObject.SetActive(value: false);
		UnityEngine.Object.Destroy(transform.gameObject);
		return renderTexture;
	}

	public static void ReleasePortraits()
	{
		foreach (Texture value in Portraits.Values)
		{
			if (value is RenderTexture renderTexture && renderTexture != null)
			{
				renderTexture.Release();
				UnityEngine.Object.Destroy(renderTexture);
			}
		}
		Portraits.Clear();
	}

	public static Preview BeginPreview(int width = 760, int height = 940)
	{
		if (!Application.isPlaying)
		{
			return null;
		}
		Ensure();
		return new Preview(width, height);
	}
}
