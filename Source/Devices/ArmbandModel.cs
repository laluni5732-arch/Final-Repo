using System.Collections.Generic;
using GameHUD;
using UnityEngine;
using UnityEngine.Rendering;

namespace Devices;

public sealed class ArmbandModel
{
	public static Color GlowColor = new Color(0.25f, 0.88f, 1f);

	public readonly Transform Root;

	public readonly Transform Emitter;

	private readonly Renderer _renderer;

	private readonly Material _glow;

	private readonly Material _screen;

	private float _radius;

	private float _activity = -1f;

	private bool _visible = true;

	private static readonly Dictionary<int, (Mesh mesh, int[] slots)> Meshes = new Dictionary<int, (Mesh, int[])>();

	private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

	public const float Width = 0.054f;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Meshes.Clear();
	}

	private ArmbandModel(Transform parent, int layer, float radius, bool shadows, string name)
	{
		_radius = Mathf.Clamp(radius, 0.018f, 0.08f);
		GameObject gameObject = new GameObject(name)
		{
			layer = layer
		};
		Root = gameObject.transform;
		Root.SetParent(parent, worldPositionStays: false);
		int num = Mathf.RoundToInt(_radius * 1000f);
		_radius = (float)num / 1000f;
		if (!Meshes.TryGetValue(num, out (Mesh, int[]) value) || value.Item1 == null)
		{
			value.Item1 = Build((float)num / 1000f, out value.Item2);
			Meshes[num] = value;
		}
		gameObject.AddComponent<MeshFilter>().sharedMesh = value.Item1;
		_renderer = gameObject.AddComponent<MeshRenderer>();
		_renderer.shadowCastingMode = (shadows ? ShadowCastingMode.On : ShadowCastingMode.Off);
		_renderer.receiveShadows = shadows;
		_renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
		Color glowColor = GlowColor;
		_glow = ItemPickup.MakeMat(glowColor * 0.35f, glowColor * 2.6f, 0.6f, 0f);
		_screen = ItemPickup.MakeMat(new Color(0.01f, 0.014f, 0.02f), glowColor * 0.6f, 0.94f, 0f);
		Material material = ItemPickup.MakeMat(new Color(0.045f, 0.05f, 0.058f), Color.black, 0.42f, 0.25f);
		Material material2 = ItemPickup.MakeMat(new Color(0.16f, 0.17f, 0.19f), Color.black, 0.7f, 0.9f);
		Material material3 = ItemPickup.MakeMat(new Color(0.02f, 0.021f, 0.024f), Color.black, 0.15f, 0f);
		Material[] array = new Material[value.Item2.Length];
		for (int i = 0; i < array.Length; i++)
		{
			switch ((ItemSlot)value.Item2[i])
			{
			case ItemSlot.Glow:
				array[i] = _glow;
				break;
			case ItemSlot.Screen:
				array[i] = _screen;
				break;
			case ItemSlot.Metal:
				array[i] = material2;
				break;
			case ItemSlot.Rubber:
				array[i] = material3;
				break;
			default:
				array[i] = material;
				break;
			}
		}
		_renderer.sharedMaterials = array;
		GameObject gameObject2 = new GameObject("Emitter")
		{
			layer = layer
		};
		Emitter = gameObject2.transform;
		Emitter.SetParent(Root, worldPositionStays: false);
		Emitter.localPosition = EmitterLocal(_radius);
	}

	private static Vector3 EmitterLocal(float r)
	{
		return new Vector3(0f, r + 0.018f, 0.019f);
	}

	public static ArmbandModel Create(Transform parent, int layer, float radius, bool castShadows, string name = "Holo Armband")
	{
		return new ArmbandModel(parent, layer, radius, castShadows, name);
	}

	public void Place(Vector3 elbow, Vector3 wrist, Vector3 backOfHand, float along = 0.82f)
	{
		Vector3 vector = wrist - elbow;
		if (!(vector.sqrMagnitude < 1E-08f))
		{
			Vector3 upwards = Vector3.ProjectOnPlane(backOfHand, vector);
			if (upwards.sqrMagnitude < 1E-08f)
			{
				upwards = Vector3.ProjectOnPlane(Vector3.up, vector);
			}
			Root.SetPositionAndRotation(Vector3.Lerp(elbow, wrist, along), Quaternion.LookRotation(vector, upwards));
		}
	}

	public void SetVisible(bool on)
	{
		if (on != _visible && !(_renderer == null))
		{
			_visible = on;
			_renderer.enabled = on;
		}
	}

	public void SetActivity(float a)
	{
		a = Mathf.Clamp01(a);
		float num = ((a > 0.01f) ? (1f + 0.12f * Mathf.Sin(Time.unscaledTime * 47f) * Mathf.Sin(Time.unscaledTime * 13f)) : 1f);
		float num2 = Mathf.Lerp(1f, 2.4f, a) * num;
		if (!(Mathf.Abs(num2 - _activity) < 0.005f))
		{
			_activity = num2;
			Color glowColor = GlowColor;
			if (_glow != null)
			{
				_glow.SetColor(EmissionId, glowColor * 2.6f * num2);
			}
			if (_screen != null)
			{
				_screen.SetColor(EmissionId, glowColor * Mathf.Lerp(0.6f, 1.6f, a));
			}
		}
	}

	public void Destroy()
	{
		if (_renderer != null)
		{
			Material[] sharedMaterials = _renderer.sharedMaterials;
			foreach (Material material in sharedMaterials)
			{
				if (material != null)
				{
					Object.Destroy(material);
				}
			}
		}
		if (Root != null)
		{
			Object.Destroy(Root.gameObject);
		}
	}

	private static Mesh Build(float r, out int[] slots)
	{
		ItemMeshBuilder itemMeshBuilder = new ItemMeshBuilder();
		float num = 0.054f;
		float num2 = num * 0.5f;
		float num3 = r + 0.0045f;
		itemMeshBuilder.Cyl(0, new Vector3(0f, 0f, 0f - num2 + 0.004f), new Vector3(0f, 0f, num2 - 0.004f), num3, 32, capA: false, capB: false);
		itemMeshBuilder.Cyl(3, new Vector3(0f, 0f, 0f - num2), new Vector3(0f, 0f, 0f - num2 + 0.004f), num3 - 0.0015f, 32, capA: false, capB: false, 0f, num3);
		itemMeshBuilder.Cyl(3, new Vector3(0f, 0f, num2 - 0.004f), new Vector3(0f, 0f, num2), num3, 32, capA: false, capB: false, 0f, num3 - 0.0015f);
		itemMeshBuilder.Torus(1, new Vector3(0f, 0f, 0f - num2 + 0.004f), Vector3.forward, num3 + 0.0006f, 0.0022f, 40);
		itemMeshBuilder.Torus(1, new Vector3(0f, 0f, num2 - 0.004f), Vector3.forward, num3 + 0.0006f, 0.0022f, 40);
		itemMeshBuilder.Torus(6, new Vector3(0f, 0f, 0f - num2 + 0.0115f), Vector3.forward, num3 + 0.0002f, 0.0009f, 40, 6);
		itemMeshBuilder.Torus(6, new Vector3(0f, 0f, num2 - 0.0115f), Vector3.forward, num3 + 0.0002f, 0.0009f, 40, 6);
		for (int i = 0; i < 10; i++)
		{
			float num4 = (float)i * 36f + 18f;
			if (!(Mathf.Abs(Mathf.DeltaAngle(num4, 90f)) < 40f))
			{
				Quaternion quaternion = Quaternion.AngleAxis(num4, Vector3.forward);
				itemMeshBuilder.Box(1, quaternion * new Vector3(num3 + 0.0003f, 0f, 0f), new Vector3(0.0012f, 0.0014f, num * 0.7f), 0f, quaternion);
			}
		}
		float num5 = num3;
		itemMeshBuilder.Box(1, new Vector3(0f, num5 - 0.003f, 0f), new Vector3(0.036f, 0.024f, 0.05f), 0.0025f);
		itemMeshBuilder.Box(0, new Vector3(0f, num5 + 0.0105f, -0.004f), new Vector3(0.034f, 0.003f, 0.036f), 0.001f);
		itemMeshBuilder.Box(11, new Vector3(0f, num5 + 0.0124f, -0.0055f), new Vector3(0.027f, 0.0008f, 0.027f));
		itemMeshBuilder.Box(6, new Vector3(0f, num5 + 0.0123f, 0.0105f), new Vector3(0.024f, 0.0008f, 0.0014f));
		itemMeshBuilder.Box(6, new Vector3(-0.009f, num5 + 0.0123f, -0.0207f), new Vector3(0.0045f, 0.0008f, 0.0012f));
		itemMeshBuilder.Box(6, new Vector3(-0.0025f, num5 + 0.0123f, -0.0207f), new Vector3(0.0045f, 0.0008f, 0.0012f));
		Vector3 vector = EmitterLocal(r);
		itemMeshBuilder.Cyl(1, new Vector3(0f, num5 + 0.008f, vector.z), new Vector3(0f, num5 + 0.0125f, vector.z), 0.0058f, 20, capA: false, capB: true, 0.0008f);
		itemMeshBuilder.Torus(6, new Vector3(0f, num5 + 0.0127f, vector.z), Vector3.up, 0.0045f, 0.0008f, 24, 6);
		itemMeshBuilder.Cyl(6, new Vector3(0f, num5 + 0.0119f, vector.z), new Vector3(0f, num5 + 0.0131f, vector.z), 0.0031f, 18, capA: false);
		itemMeshBuilder.Box(1, new Vector3(num3 + 0.0012f, 0.006f, 0.007f), new Vector3(0.003f, 0.004f, 0.008f), 0.0008f);
		itemMeshBuilder.Box(1, new Vector3(num3 + 0.0012f, 0.006f, -0.007f), new Vector3(0.003f, 0.004f, 0.008f), 0.0008f);
		return itemMeshBuilder.ToMesh("Holo Armband " + Mathf.RoundToInt(r * 1000f) + "mm", out slots);
	}

	public static float MeasureForearm(IReadOnlyList<Renderer> renderers, Vector3 elbow, Vector3 wrist, float along)
	{
		if (renderers == null)
		{
			return -1f;
		}
		Vector3 vector = wrist - elbow;
		float magnitude = vector.magnitude;
		if (magnitude < 0.0001f)
		{
			return -1f;
		}
		vector /= magnitude;
		List<float> list = new List<float>(256);
		Mesh mesh = new Mesh
		{
			hideFlags = HideFlags.DontSave
		};
		List<Vector3> list2 = new List<Vector3>(4096);
		try
		{
			foreach (Renderer renderer in renderers)
			{
				if (renderer == null)
				{
					continue;
				}
				Matrix4x4 matrix4x;
				if (renderer is SkinnedMeshRenderer skinnedMeshRenderer)
				{
					if (skinnedMeshRenderer.sharedMesh == null)
					{
						continue;
					}
					skinnedMeshRenderer.BakeMesh(mesh, useScale: true);
					mesh.GetVertices(list2);
					matrix4x = Matrix4x4.TRS(skinnedMeshRenderer.transform.position, skinnedMeshRenderer.transform.rotation, Vector3.one);
				}
				else
				{
					MeshFilter component = renderer.GetComponent<MeshFilter>();
					if (component == null || component.sharedMesh == null || !component.sharedMesh.isReadable)
					{
						continue;
					}
					component.sharedMesh.GetVertices(list2);
					matrix4x = renderer.transform.localToWorldMatrix;
				}
				foreach (Vector3 item in list2)
				{
					Vector3 vector2 = matrix4x.MultiplyPoint3x4(item) - elbow;
					float num = Vector3.Dot(vector2, vector) / magnitude;
					if (!(num < along - 0.1f) && !(num > along + 0.05f))
					{
						float magnitude2 = (vector2 - vector * (num * magnitude)).magnitude;
						if (magnitude2 < magnitude * 0.45f)
						{
							list.Add(magnitude2);
						}
					}
				}
			}
		}
		finally
		{
			Object.Destroy(mesh);
		}
		if (list.Count < 8)
		{
			return -1f;
		}
		list.Sort();
		return list[Mathf.Clamp((int)((float)list.Count * 0.9f), 0, list.Count - 1)];
	}
}
