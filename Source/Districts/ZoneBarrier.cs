using System.Collections.Generic;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Districts;

public class ZoneBarrier : MonoBehaviour
{
	public ZoneId a;

	public ZoneId b;

	private static readonly List<ZoneBarrier> All = new List<ZoneBarrier>();

	private static readonly HashSet<Material> Scrolling = new HashSet<Material>();

	private static int _lastLevel = int.MinValue;

	private static int _scrollFrame = -1;

	private MeshRenderer _renderer;

	private BoxCollider _collider;

	private Text[] _labels;

	private Transform _visual;

	private float _length;

	private bool _on = true;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		All.Clear();
		Scrolling.Clear();
		_lastLevel = int.MinValue;
		_scrollFrame = -1;
	}

	public static ZoneBarrier Create(Transform parent, Vector3 from, Vector3 to, float height, ZoneId a, ZoneId b)
	{
		Vector3 vector = to - from;
		float magnitude = vector.magnitude;
		GameObject gameObject = new GameObject($"Barrier {a} | {b}");
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.SetPositionAndRotation((from + to) * 0.5f, Quaternion.LookRotation(vector / magnitude, Vector3.up));
		ZoneBarrier zoneBarrier = gameObject.AddComponent<ZoneBarrier>();
		zoneBarrier.a = a;
		zoneBarrier.b = b;
		zoneBarrier._length = magnitude;
		GameObject gameObject2 = new GameObject("Hologram");
		gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
		zoneBarrier._visual = gameObject2.transform;
		Mesh mesh = new Mesh
		{
			name = "Barrier Quad",
			hideFlags = HideFlags.DontSave
		};
		float num = magnitude * 0.5f;
		mesh.vertices = new Vector3[4]
		{
			new Vector3(0f, 0f, 0f - num),
			new Vector3(0f, 0f, num),
			new Vector3(0f, height, num),
			new Vector3(0f, height, 0f - num)
		};
		float x = magnitude / 9f;
		mesh.uv = new Vector2[4]
		{
			new Vector2(0f, 0f),
			new Vector2(x, 0f),
			new Vector2(x, 1f),
			new Vector2(0f, 1f)
		};
		mesh.triangles = new int[6] { 0, 1, 2, 0, 2, 3 };
		mesh.RecalculateNormals();
		mesh.RecalculateBounds();
		gameObject2.AddComponent<MeshFilter>().sharedMesh = mesh;
		zoneBarrier._renderer = gameObject2.AddComponent<MeshRenderer>();
		zoneBarrier._renderer.shadowCastingMode = ShadowCastingMode.Off;
		zoneBarrier._renderer.receiveShadows = false;
		for (int i = -1; i <= 1; i += 2)
		{
			GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
			obj.name = "Post";
			Object.DestroyImmediate(obj.GetComponent<Collider>());
			obj.transform.SetParent(gameObject2.transform, worldPositionStays: false);
			obj.transform.localPosition = new Vector3(0f, height * 0.5f, (float)i * num);
			obj.transform.localScale = new Vector3(0.18f, height, 0.18f);
			obj.GetComponent<Renderer>().sharedMaterial = DistrictMaterials.Glow(Color.white, 2.5f);
		}
		BoxCollider boxCollider = gameObject.AddComponent<BoxCollider>();
		boxCollider.center = new Vector3(0f, height * 0.5f, 0f);
		boxCollider.size = new Vector3(0.5f, height, magnitude);
		zoneBarrier._collider = boxCollider;
		zoneBarrier._labels = new Text[2];
		for (int j = 0; j < 2; j++)
		{
			GameObject obj2 = new GameObject("Label", typeof(RectTransform));
			obj2.transform.SetParent(gameObject2.transform, worldPositionStays: false);
			obj2.transform.localPosition = new Vector3((j == 0) ? 0.06f : (-0.06f), height * 0.55f, 0f);
			obj2.transform.localRotation = Quaternion.LookRotation((j == 0) ? Vector3.right : Vector3.left, Vector3.up) * Quaternion.Euler(0f, 180f, 0f);
			RectTransform rectTransform = (RectTransform)obj2.transform;
			rectTransform.sizeDelta = new Vector2(1400f, 300f);
			rectTransform.localScale = Vector3.one * 0.01f;
			obj2.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
			obj2.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
			Text text = DeviceUI.Text(rectTransform, "", DeviceFonts.Heavy, 88, Color.white, TextAnchor.MiddleCenter);
			text.rectTransform.FillParent();
			text.supportRichText = true;
			text.lineSpacing = 0.9f;
			zoneBarrier._labels[j] = text;
		}
		All.Add(zoneBarrier);
		zoneBarrier.Refresh(force: true);
		return zoneBarrier;
	}

	private void OnDestroy()
	{
		All.Remove(this);
	}

	private ZoneDefinition Locking()
	{
		bool flag = CityZones.IsLocked(a);
		bool flag2 = CityZones.IsLocked(b);
		if (!flag && !flag2)
		{
			return null;
		}
		if (flag && flag2)
		{
			if (CityZones.Get(a).requiredLevel > CityZones.Get(b).requiredLevel)
			{
				return CityZones.Get(b);
			}
			return CityZones.Get(a);
		}
		return CityZones.Get(flag ? a : b);
	}

	private void Refresh(bool force = false)
	{
		ZoneDefinition zoneDefinition = Locking();
		bool flag = zoneDefinition != null;
		if (!force && flag == _on && !flag)
		{
			return;
		}
		_on = flag;
		_visual.gameObject.SetActive(flag);
		_collider.enabled = flag;
		if (!flag)
		{
			return;
		}
		Material material = DistrictMaterials.Hologram(zoneDefinition.color);
		_renderer.sharedMaterial = material;
		Scrolling.Add(material);
		string text = $"<color=#{HUDTheme.Hex(zoneDefinition.color)}>{zoneDefinition.UpperName}</color>\nLEVEL {zoneDefinition.requiredLevel} REQUIRED";
		Text[] labels = _labels;
		foreach (Text text2 in labels)
		{
			if (text2 != null)
			{
				text2.text = text;
			}
		}
	}

	private void ShowFacingLabel()
	{
		Camera main = Camera.main;
		if (main == null || _labels == null)
		{
			return;
		}
		bool flag = Vector3.Dot(main.transform.position - base.transform.position, base.transform.right) >= 0f;
		for (int i = 0; i < _labels.Length; i++)
		{
			Canvas canvas = ((_labels[i] != null) ? _labels[i].canvas : null);
			bool flag2 = i == 0 == flag;
			if (canvas != null && canvas.enabled != flag2)
			{
				canvas.enabled = flag2;
			}
		}
	}

	private void Update()
	{
		int localLevel = CityZones.LocalLevel;
		if (localLevel != _lastLevel && Time.frameCount != _scrollFrame)
		{
			bool flag = _lastLevel == int.MinValue;
			_lastLevel = localLevel;
			foreach (ZoneBarrier item in All)
			{
				if (item != null)
				{
					item.Refresh(force: true);
				}
			}
			if (!flag)
			{
				foreach (ZoneDefinition item2 in CityZones.All)
				{
					if (!item2.neutral && item2.requiredLevel == localLevel)
					{
						HUDMessages.Show(item2.UpperName + " UNLOCKED  //  the barrier is down", item2.color);
					}
				}
			}
		}
		if (_on)
		{
			ShowFacingLabel();
		}
		if (_scrollFrame == Time.frameCount)
		{
			return;
		}
		_scrollFrame = Time.frameCount;
		Vector2 value = new Vector2(Time.time * 0.12f, 0f);
		foreach (Material item3 in Scrolling)
		{
			if (item3 != null)
			{
				item3.SetTextureOffset("_BaseMap", value);
			}
		}
	}
}
