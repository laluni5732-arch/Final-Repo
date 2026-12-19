using System;
using GameHUD;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity;

public class CityElevatorButton : CityInteractable
{
	public enum Kind
	{
		CarCall,
		HallUp,
		HallDown,
		Open,
		Close
	}

	public CityElevator elevator;

	public Kind kind;

	public int stop;

	public string label;

	public Renderer lamp;

	public Material offMaterial;

	public Material onMaterial;

	public Renderer halo;

	public const float PressTime = 0.6f;

	private const float PushDepth = 0.012f;

	private bool _lit;

	private bool _moved;

	private float _press;

	private Vector3 _rest;

	private Vector3 _restScale;

	private Light _wash;

	private float _haloT;

	public static readonly Color LitColor = new Color(1f, 0.62f, 0.18f);

	private static Material _litMat;

	private static Material _offMat;

	private static Material _haloMat;

	private static Mesh _haloMesh;

	private static Texture2D _haloTex;

	private static AudioClip _beep;

	public bool IsLit => _lit;

	public Light Wash => _wash;

	public override string Prompt => kind switch
	{
		Kind.CarCall => "Floor " + label, 
		Kind.HallUp => "Call elevator (up)", 
		Kind.HallDown => "Call elevator (down)", 
		Kind.Open => "Open doors", 
		_ => "Close doors", 
	};

	public static Material LitMaterial
	{
		get
		{
			if (_litMat != null)
			{
				return _litMat;
			}
			Material material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
			material.name = "Elevator Button (lit)";
			material.hideFlags = HideFlags.DontSave;
			material.SetColor("_BaseColor", new Color(1f, 0.85f, 0.6f));
			material.SetFloat("_Smoothness", 0.6f);
			material.EnableKeyword("_EMISSION");
			material.SetColor("_EmissionColor", LitColor * 9f);
			material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
			_litMat = material;
			return material;
		}
	}

	public static Material OffMaterial
	{
		get
		{
			if (_offMat != null)
			{
				return _offMat;
			}
			Material material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
			material.name = "Elevator Button (off)";
			material.hideFlags = HideFlags.DontSave;
			material.SetColor("_BaseColor", new Color(0.72f, 0.74f, 0.78f));
			material.SetFloat("_Smoothness", 0.55f);
			material.SetFloat("_Metallic", 0.2f);
			material.EnableKeyword("_EMISSION");
			material.SetColor("_EmissionColor", new Color(0.55f, 0.65f, 0.8f) * 0.18f);
			material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
			_offMat = material;
			return material;
		}
	}

	public static Material HaloMaterial
	{
		get
		{
			if (_haloMat != null)
			{
				return _haloMat;
			}
			Material material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit"));
			material.name = "Elevator Button Halo";
			material.hideFlags = HideFlags.DontSave;
			material.SetTexture("_BaseMap", HaloTexture);
			material.SetColor("_BaseColor", LitColor * 2.2f);
			CityMaterialLibrary.Transparent(material, additive: true, twoSided: true);
			_haloMat = material;
			return material;
		}
	}

	private static Texture2D HaloTexture
	{
		get
		{
			if (_haloTex != null)
			{
				return _haloTex;
			}
			Texture2D texture2D = new Texture2D(64, 64, TextureFormat.RGBA32, mipChain: false)
			{
				name = "Button Halo",
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.DontSave
			};
			Color32[] array = new Color32[4096];
			for (int i = 0; i < 64; i++)
			{
				for (int j = 0; j < 64; j++)
				{
					float num = ((float)j + 0.5f) / 64f * 2f - 1f;
					float num2 = ((float)i + 0.5f) / 64f * 2f - 1f;
					float num3 = Mathf.Sqrt(num * num + num2 * num2);
					float num4 = Mathf.Clamp01(1f - num3);
					num4 = num4 * num4 * (0.6f + 0.4f * num4);
					array[i * 64 + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(num4 * 255f));
				}
			}
			texture2D.SetPixels32(array);
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			return _haloTex = texture2D;
		}
	}

	public static Mesh HaloMesh
	{
		get
		{
			if (_haloMesh != null)
			{
				return _haloMesh;
			}
			Mesh mesh = new Mesh
			{
				name = "Button Halo",
				hideFlags = HideFlags.DontSave
			};
			mesh.vertices = new Vector3[4]
			{
				new Vector3(-0.5f, -0.5f, 0f),
				new Vector3(0.5f, -0.5f, 0f),
				new Vector3(0.5f, 0.5f, 0f),
				new Vector3(-0.5f, 0.5f, 0f)
			};
			mesh.uv = new Vector2[4]
			{
				new Vector2(0f, 0f),
				new Vector2(1f, 0f),
				new Vector2(1f, 1f),
				new Vector2(0f, 1f)
			};
			mesh.triangles = new int[6] { 0, 2, 1, 0, 3, 2 };
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return _haloMesh = mesh;
		}
	}

	private void Awake()
	{
		_rest = base.transform.localPosition;
		_restScale = base.transform.localScale;
		if (halo != null)
		{
			halo.enabled = false;
		}
	}

	public override void Interact()
	{
		if (!(elevator == null))
		{
			string text = Toast();
			_press = 0.6f;
			elevator.Press(kind, stop);
			PlayBeep(base.transform.position);
			if (!string.IsNullOrEmpty(text))
			{
				HUDMessages.Show(text, HUDTheme.Accent);
			}
			RefreshLight(elevator);
		}
	}

	private string Toast()
	{
		CityElevator cityElevator = elevator;
		bool flag = cityElevator.CurrentStop == stop && cityElevator.CurrentState != CityElevator.State.Moving;
		switch (kind)
		{
		case Kind.CarCall:
			if (flag)
			{
				return "Doors opening";
			}
			return "Going to " + cityElevator.FloorPhrase(stop);
		case Kind.HallUp:
		case Kind.HallDown:
			if (flag)
			{
				return "Elevator's here: doors opening";
			}
			return "Elevator called (" + ((kind == Kind.HallUp) ? "going up" : "going down") + "). It's at " + cityElevator.FloorPhrase(cityElevator.CurrentStop) + " now";
		case Kind.Open:
			return "Holding the doors open";
		default:
			return "Closing the doors";
		}
	}

	private void Update()
	{
		float deltaTime = Time.deltaTime;
		if (_press > 0f)
		{
			_press -= deltaTime;
		}
		if (_press > 0f || _moved)
		{
			float num = ((_press > 0.38000003f) ? 1f : Mathf.Clamp01(_press / 0.38000003f * 3f));
			base.transform.localPosition = _rest + base.transform.localRotation * Vector3.forward * (0.012f * num);
			float num2 = ((_press > 0f) ? (1f + 0.12f * Mathf.Sin(Mathf.Clamp01(1f - _press / 0.6f) * MathF.PI)) : 1f);
			base.transform.localScale = _restScale * num2;
			_moved = _press > 0f;
		}
		if (_lit && halo != null)
		{
			_haloT += deltaTime;
			float num3 = 1f + 0.08f * Mathf.Sin(_haloT * 4f);
			halo.transform.localScale = Vector3.one * num3;
		}
	}

	public void RefreshLight(CityElevator e)
	{
		bool flag = kind switch
		{
			Kind.CarCall => e.IsCarCallLit(stop), 
			Kind.HallUp => e.IsHallLit(stop, 1), 
			Kind.HallDown => e.IsHallLit(stop, -1), 
			_ => false, 
		} || _press > 0f;
		if (flag != _lit)
		{
			_lit = flag;
			if (lamp != null)
			{
				lamp.sharedMaterial = (flag ? onMaterial : offMaterial);
			}
			if (halo != null)
			{
				halo.enabled = flag;
				_haloT = 0f;
			}
			if (flag && _wash == null)
			{
				_wash = MakeWash();
			}
			if (_wash != null)
			{
				_wash.enabled = flag;
			}
		}
	}

	private Light MakeWash()
	{
		GameObject obj = new GameObject("Button Glow");
		obj.transform.SetParent(base.transform, worldPositionStays: false);
		obj.transform.localPosition = new Vector3(0f, 0f, -0.06f);
		Light light = obj.AddComponent<Light>();
		light.type = LightType.Point;
		light.color = LitColor;
		light.intensity = 0.9f;
		light.range = 0.75f;
		light.shadows = LightShadows.None;
		light.renderMode = LightRenderMode.ForcePixel;
		return light;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_litMat = (_offMat = (_haloMat = null));
		_haloMesh = null;
		_haloTex = null;
		_beep = null;
	}

	public static Renderer AddHalo(Transform button, float size)
	{
		GameObject gameObject = new GameObject("Halo");
		gameObject.transform.SetParent(button, worldPositionStays: false);
		gameObject.transform.localPosition = new Vector3(0f, 0f, -0.004f);
		gameObject.transform.localRotation = Quaternion.identity;
		GameObject obj = new GameObject("Disc");
		obj.transform.SetParent(gameObject.transform, worldPositionStays: false);
		obj.transform.localScale = new Vector3(size, size, 1f);
		obj.AddComponent<MeshFilter>().sharedMesh = HaloMesh;
		MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
		meshRenderer.sharedMaterial = HaloMaterial;
		meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
		meshRenderer.receiveShadows = false;
		meshRenderer.enabled = false;
		return meshRenderer;
	}

	public static void PlayBeep(Vector3 at)
	{
		if (_beep == null)
		{
			_beep = MakeBeep();
		}
		GameObject obj = new GameObject("Elevator Button Beep");
		obj.transform.position = at;
		AudioSource audioSource = obj.AddComponent<AudioSource>();
		audioSource.clip = _beep;
		audioSource.spatialBlend = 0.85f;
		audioSource.minDistance = 1.2f;
		audioSource.maxDistance = 14f;
		audioSource.rolloffMode = AudioRolloffMode.Logarithmic;
		audioSource.volume = 0.55f * Mathf.Clamp01(HUDAudio.Volume);
		audioSource.dopplerLevel = 0f;
		audioSource.Play();
		UnityEngine.Object.Destroy(obj, _beep.length + 0.1f);
	}

	private static AudioClip MakeBeep()
	{
		float num = 0.16f;
		int num2 = (int)(44100f * num);
		float[] array = new float[num2];
		for (int i = 0; i < num2; i++)
		{
			float num3 = (float)i / 44100f;
			float num4 = ((num3 < 0.006f) ? ((1f - num3 / 0.006f) * Mathf.Sin(num3 * 2f * MathF.PI * 2400f) * 0.6f) : 0f);
			float num5 = ((num3 < 0.07f) ? 1318.5f : 1760f);
			float num6 = Mathf.Clamp01(num3 / 0.004f) * Mathf.Exp((0f - ((num3 < 0.07f) ? num3 : (num3 - 0.07f))) * 30f) * ((num3 > 0.012f) ? 1f : 0f);
			float num7 = (Mathf.Sin(num3 * 2f * MathF.PI * num5) * 0.75f + Mathf.Sin(num3 * 2f * MathF.PI * num5 * 2f) * 0.12f) * num6 * 0.45f;
			array[i] = num4 + num7;
		}
		AudioClip audioClip = AudioClip.Create("Elevator Button Beep", num2, 1, 44100, stream: false);
		audioClip.SetData(array, 0);
		audioClip.hideFlags = HideFlags.DontSave;
		return audioClip;
	}
}
