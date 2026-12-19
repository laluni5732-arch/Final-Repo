using System;
using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shop;

public sealed class ShopHologram : MonoBehaviour
{
	public const string ModelPath = "Shop/Hologram/Businessman";

	public const float AppearDistance = 9f;

	public const float VanishDistance = 12.5f;

	public const float FigureHeight = 1.78f;

	private static GameObject _model;

	private static bool _looked;

	private static Material _figureMat;

	private static Material _beamMat;

	private static Material _glowMat;

	private static Material _metalMat;

	private static Mesh _cone;

	private static Mesh _ring;

	private Shopkeeper _keeper;

	private readonly List<Renderer> _figure = new List<Renderer>();

	private Renderer _beam;

	private Renderer _lens;

	private Renderer _floorRing;

	private MaterialPropertyBlock _mpb;

	private float _reveal;

	private float _target;

	private float _floorY;

	private float _topY;

	private float _hum;

	private bool _want;

	private static readonly int RevealId = Shader.PropertyToID("_Reveal");

	private static readonly int FloorId = Shader.PropertyToID("_FloorY");

	private static readonly int TopId = Shader.PropertyToID("_TopY");

	private static readonly int AlphaId = Shader.PropertyToID("_Alpha");

	private static readonly Dictionary<PrimitiveType, Mesh> Builtin = new Dictionary<PrimitiveType, Mesh>();

	public static GameObject Model
	{
		get
		{
			if (!_looked)
			{
				_looked = true;
				_model = Resources.Load<GameObject>("Shop/Hologram/Businessman");
			}
			return _model;
		}
	}

	public float Reveal => _reveal;

	public bool Present => _reveal > 0.35f;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_model = null;
		_looked = false;
	}

	public static ShopHologram Attach(Shopkeeper keeper, BountyRig rig, float ceiling, Material deviceMaterial)
	{
		EnsureAssets(deviceMaterial);
		ShopHologram shopHologram = keeper.gameObject.AddComponent<ShopHologram>();
		shopHologram._keeper = keeper;
		shopHologram._mpb = new MaterialPropertyBlock();
		shopHologram._floorY = keeper.transform.position.y;
		shopHologram._topY = shopHologram._floorY + 1.78f + 0.04f;
		if (rig != null)
		{
			Renderer[] componentsInChildren = rig.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				string text = renderer.name.ToLowerInvariant();
				if (text.Contains("teeth") || text.Contains("tongue"))
				{
					renderer.enabled = false;
					continue;
				}
				Material[] array = new Material[Mathf.Max(1, renderer.sharedMaterials.Length)];
				for (int j = 0; j < array.Length; j++)
				{
					array[j] = _figureMat;
				}
				renderer.sharedMaterials = array;
				renderer.shadowCastingMode = ShadowCastingMode.Off;
				renderer.receiveShadows = false;
				renderer.lightProbeUsage = LightProbeUsage.Off;
				renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
				renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
				shopHologram._figure.Add(renderer);
			}
		}
		shopHologram.BuildProjector(ceiling);
		shopHologram._reveal = (shopHologram._target = (Application.isPlaying ? 0f : 1f));
		shopHologram.Apply();
		return shopHologram;
	}

	private void BuildProjector(float ceiling)
	{
		Transform transform = new GameObject("Hologram Projector").transform;
		transform.SetParent(base.transform, worldPositionStays: false);
		float num = Mathf.Clamp(ceiling - 0.3f, 2.23f, 2.55f);
		transform.localPosition = new Vector3(0f, num, 0f);
		float num2 = Mathf.Max(0.05f, ceiling - num - 0.06f);
		Part(transform, "Rod", PrimitiveType.Cylinder, new Vector3(0f, 0.06f + num2 * 0.5f, 0f), Quaternion.identity, new Vector3(0.03f, num2 * 0.5f, 0.03f), _metalMat);
		Part(transform, "Body", PrimitiveType.Cylinder, new Vector3(0f, 0.025f, 0f), Quaternion.identity, new Vector3(0.36f, 0.035f, 0.36f), _metalMat);
		Part(transform, "Cap", PrimitiveType.Sphere, new Vector3(0f, 0.06f, 0f), Quaternion.identity, new Vector3(0.22f, 0.07f, 0.22f), _metalMat);
		for (int i = 0; i < 3; i++)
		{
			Quaternion quaternion = Quaternion.Euler(0f, (float)i * 120f + 30f, 0f);
			Part(transform, "Fin", PrimitiveType.Cube, quaternion * new Vector3(0f, 0.005f, 0.2f), quaternion, new Vector3(0.025f, 0.09f, 0.11f), _metalMat);
		}
		_lens = Part(transform, "Lens", PrimitiveType.Cylinder, new Vector3(0f, -0.015f, 0f), Quaternion.identity, new Vector3(0.24f, 0.012f, 0.24f), _glowMat);
		Part(transform, "Emitter", PrimitiveType.Sphere, new Vector3(0f, -0.03f, 0f), Quaternion.identity, new Vector3(0.08f, 0.05f, 0.08f), _glowMat);
		GameObject gameObject = new GameObject("Beam");
		gameObject.transform.SetParent(transform, worldPositionStays: false);
		gameObject.transform.localPosition = new Vector3(0f, -0.04f, 0f);
		float y = num - 0.04f;
		gameObject.transform.localScale = new Vector3(1f, y, 1f);
		gameObject.AddComponent<MeshFilter>().sharedMesh = _cone;
		_beam = gameObject.AddComponent<MeshRenderer>();
		_beam.sharedMaterial = _beamMat;
		GameObject gameObject2 = new GameObject("Floor Ring");
		gameObject2.transform.SetParent(base.transform, worldPositionStays: false);
		gameObject2.transform.localPosition = new Vector3(0f, 0.012f, 0f);
		gameObject2.AddComponent<MeshFilter>().sharedMesh = _ring;
		_floorRing = gameObject2.AddComponent<MeshRenderer>();
		_floorRing.sharedMaterial = _glowMat;
		Renderer[] array = new Renderer[2] { _beam, _floorRing };
		foreach (Renderer obj in array)
		{
			obj.shadowCastingMode = ShadowCastingMode.Off;
			obj.receiveShadows = false;
			obj.lightProbeUsage = LightProbeUsage.Off;
			obj.reflectionProbeUsage = ReflectionProbeUsage.Off;
		}
	}

	private static Renderer Part(Transform parent, string name, PrimitiveType shape, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
	{
		GameObject obj = new GameObject(name);
		obj.transform.SetParent(parent, worldPositionStays: false);
		obj.transform.SetLocalPositionAndRotation(pos, rot);
		obj.transform.localScale = scale;
		obj.AddComponent<MeshFilter>().sharedMesh = BuiltinMesh(shape);
		MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
		meshRenderer.sharedMaterial = mat;
		meshRenderer.shadowCastingMode = ((mat == _metalMat) ? ShadowCastingMode.On : ShadowCastingMode.Off);
		return meshRenderer;
	}

	private static Mesh BuiltinMesh(PrimitiveType shape)
	{
		if (Builtin.TryGetValue(shape, out var value) && value != null)
		{
			return value;
		}
		GameObject gameObject = GameObject.CreatePrimitive(shape);
		value = gameObject.GetComponent<MeshFilter>().sharedMesh;
		if (Application.isPlaying)
		{
			UnityEngine.Object.Destroy(gameObject);
		}
		else
		{
			UnityEngine.Object.DestroyImmediate(gameObject);
		}
		Builtin[shape] = value;
		return value;
	}

	private static void EnsureAssets(Material deviceMaterial)
	{
		if (_figureMat == null)
		{
			Shader shader = Resources.Load<Shader>("Shop/Hologram/ShopHologram");
			if (shader == null)
			{
				shader = Shader.Find("Shop/Hologram");
			}
			_figureMat = new Material(shader)
			{
				name = "Shop Hologram",
				hideFlags = HideFlags.DontSave
			};
		}
		if (_beamMat == null || _glowMat == null)
		{
			Shader shader2 = Resources.Load<Shader>("Shop/Hologram/ShopHoloGlow");
			if (shader2 == null)
			{
				shader2 = Shader.Find("Shop/HoloGlow");
			}
			_beamMat = new Material(shader2)
			{
				name = "Shop Hologram Beam",
				hideFlags = HideFlags.DontSave
			};
			_beamMat.SetColor("_Color", new Color(0.1f, 0.45f, 0.8f, 1f));
			_beamMat.SetFloat("_Fade", 1f);
			_beamMat.SetFloat("_Rings", 1f);
			_glowMat = new Material(shader2)
			{
				name = "Shop Hologram Glow",
				hideFlags = HideFlags.DontSave
			};
			_glowMat.SetColor("_Color", new Color(0.3f, 1.3f, 2.2f, 1f));
		}
		if (_metalMat == null)
		{
			if (deviceMaterial != null)
			{
				_metalMat = deviceMaterial;
			}
			else
			{
				Shader shader3 = Shader.Find("Universal Render Pipeline/Lit");
				_metalMat = new Material((shader3 != null) ? shader3 : Shader.Find("Standard"))
				{
					name = "Hologram Projector",
					hideFlags = HideFlags.DontSave
				};
				_metalMat.SetColor("_BaseColor", new Color(0.06f, 0.065f, 0.075f));
				_metalMat.SetFloat("_Metallic", 0.85f);
				_metalMat.SetFloat("_Smoothness", 0.7f);
			}
		}
		if (_cone == null)
		{
			_cone = ConeMesh(0.05f, 0.5f, 28);
		}
		if (_ring == null)
		{
			_ring = RingMesh(0.42f, 0.5f, 48);
		}
	}

	private static Mesh ConeMesh(float top, float bottom, int sides)
	{
		List<Vector3> list = new List<Vector3>();
		List<Vector3> list2 = new List<Vector3>();
		List<Vector2> list3 = new List<Vector2>();
		List<int> list4 = new List<int>();
		float num = bottom - top;
		for (int i = 0; i <= sides; i++)
		{
			float f = (float)i / (float)sides * MathF.PI * 2f;
			Vector3 vector = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f));
			Vector3 normalized = (vector + Vector3.up * num).normalized;
			list.Add(vector * top);
			list2.Add(normalized);
			list3.Add(new Vector2((float)i / (float)sides, 0f));
			list.Add(vector * bottom + Vector3.down);
			list2.Add(normalized);
			list3.Add(new Vector2((float)i / (float)sides, 1f));
			if (i < sides)
			{
				int num2 = i * 2;
				list4.AddRange(new int[6]
				{
					num2,
					num2 + 2,
					num2 + 1,
					num2 + 1,
					num2 + 2,
					num2 + 3
				});
			}
		}
		Mesh mesh = new Mesh();
		mesh.name = "Hologram Beam";
		mesh.hideFlags = HideFlags.DontSave;
		mesh.SetVertices(list);
		mesh.SetNormals(list2);
		mesh.SetUVs(0, list3);
		mesh.SetTriangles(list4, 0);
		mesh.RecalculateBounds();
		return mesh;
	}

	private static Mesh RingMesh(float inner, float outer, int sides)
	{
		List<Vector3> list = new List<Vector3>();
		List<Vector2> list2 = new List<Vector2>();
		List<int> list3 = new List<int>();
		for (int i = 0; i <= sides; i++)
		{
			float f = (float)i / (float)sides * MathF.PI * 2f;
			Vector3 vector = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f));
			list.Add(vector * inner);
			list2.Add(new Vector2((float)i / (float)sides, 0f));
			list.Add(vector * outer);
			list2.Add(new Vector2((float)i / (float)sides, 1f));
			if (i < sides)
			{
				int num = i * 2;
				list3.AddRange(new int[6]
				{
					num,
					num + 1,
					num + 2,
					num + 1,
					num + 3,
					num + 2
				});
			}
		}
		Mesh mesh = new Mesh();
		mesh.name = "Hologram Floor Ring";
		mesh.hideFlags = HideFlags.DontSave;
		mesh.SetVertices(list);
		mesh.SetUVs(0, list2);
		mesh.SetTriangles(list3, 0);
		mesh.RecalculateNormals();
		mesh.RecalculateBounds();
		return mesh;
	}

	private void Update()
	{
		float deltaTime = Time.deltaTime;
		CityPlayerController active = CityPlayerController.Active;
		bool flag = false;
		if (active != null && active.playerCamera != null)
		{
			Vector3 vector = active.playerCamera.transform.position - base.transform.position;
			flag = vector.magnitude < (_want ? 12.5f : 9f) && Mathf.Abs(vector.y) < 6f;
		}
		if (ShopDialog.Current != null && ShopDialog.Current.Keeper == _keeper)
		{
			flag = true;
		}
		if (ShopWindow.IsOpen && _reveal > 0f)
		{
			flag = true;
		}
		_want = flag;
		_target = (flag ? 1f : 0f);
		_reveal = Mathf.MoveTowards(_reveal, _target, deltaTime / (flag ? 1.4f : 0.9f));
		_hum += deltaTime;
		Apply();
	}

	private void Apply()
	{
		if (_mpb == null)
		{
			_mpb = new MaterialPropertyBlock();
		}
		float num = ((_reveal >= 1f) ? 1f : ((_reveal <= 0f) ? 0f : (1f - (1f - _reveal) * (1f - _reveal))));
		_mpb.Clear();
		_mpb.SetFloat(RevealId, num);
		_mpb.SetFloat(FloorId, _floorY);
		_mpb.SetFloat(TopId, _topY);
		_mpb.SetFloat(AlphaId, Mathf.Lerp(0.6f, 1f, num));
		bool flag = _reveal > 0.001f;
		foreach (Renderer item in _figure)
		{
			if (!(item == null))
			{
				if (item.enabled != flag)
				{
					item.enabled = flag;
				}
				if (flag)
				{
					item.SetPropertyBlock(_mpb);
				}
			}
		}
		float num2 = Mathf.Sin(Mathf.Clamp01(_reveal) * MathF.PI);
		float num3 = ((_reveal <= 0.001f) ? 0f : ((_reveal >= 0.999f) ? 0.1f : (0.14f + num2 * 0.5f)));
		if (_beam != null)
		{
			bool flag2 = num3 > 0.001f;
			if (_beam.enabled != flag2)
			{
				_beam.enabled = flag2;
			}
			if (flag2)
			{
				_mpb.Clear();
				_mpb.SetFloat(AlphaId, num3 * (0.92f + 0.08f * Mathf.Sin(_hum * 31f)));
				_beam.SetPropertyBlock(_mpb);
			}
		}
		float value = 0.3f + 0.25f * Mathf.Clamp01(_reveal) + 0.7f * num2;
		if (_lens != null)
		{
			_mpb.Clear();
			_mpb.SetFloat(AlphaId, value);
			_lens.SetPropertyBlock(_mpb);
		}
		if (_floorRing != null)
		{
			_mpb.Clear();
			_mpb.SetFloat(AlphaId, (0.12f + 0.5f * Mathf.Clamp01(_reveal) + 0.5f * num2) * (0.85f + 0.15f * Mathf.Sin(_hum * 3f)));
			_floorRing.SetPropertyBlock(_mpb);
		}
	}
}
