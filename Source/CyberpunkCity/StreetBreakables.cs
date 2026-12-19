using System;
using System.Collections.Generic;
using Districts;
using UnityEngine;

namespace CyberpunkCity;

public static class StreetBreakables
{
	private struct KindInfo
	{
		public float speed;

		public float keep;

		public float dmg;

		public float dmgPerSpeed;

		public float mass;

		public int sound;
	}

	private sealed class Template
	{
		public Mesh mesh;

		public Mesh[] parts;

		public Material[] mats;

		public Material[] fallenMats;
	}

	internal sealed class Item
	{
		public int id;

		public BreakKind kind;

		public Vector3 foot;

		public Quaternion rot;

		public int tpl = -1;

		public Collider col;

		public BreakableChunk chunk;

		public GameObject obj;

		public Vector3 objPos;

		public Quaternion objRot;

		public int objLayer;

		public bool lamp;

		public Vector3 lightPos;

		public Light light;

		public bool hadLight;

		public Color lightColor;

		public float lightIntensity;

		public float lightRange;

		public bool down;

		public float downAt;

		public float brokeStep;

		public CityVehicle brokeBy;

		public GameObject piece;
	}

	public const float ChunkSize = 200f;

	public const float RestoreAfter = 90f;

	public const float RestoreClear = 60f;

	public const float DrawDistance = 520f;

	public const int MaxDown = 60;

	public static bool Enabled = true;

	public static Action<int, Vector3> NetBroken;

	private static readonly List<Item> _items = new List<Item>();

	private static readonly List<Item> _down = new List<Item>();

	private static readonly Dictionary<Collider, Item> _byCollider = new Dictionary<Collider, Item>();

	private static readonly Dictionary<int, Item> _byId = new Dictionary<int, Item>();

	private static readonly Dictionary<Vector2Int, BreakableChunk> _chunks = new Dictionary<Vector2Int, BreakableChunk>();

	private static readonly List<Template> _templates = new List<Template>();

	private static readonly Dictionary<(BreakKind, Material, Material, Material), int> _tplKey = new Dictionary<(BreakKind, Material, Material, Material), int>();

	private static Transform _holder;

	private static Transform _lightsRoot;

	private static Material _lensOff;

	public static bool Building { get; private set; }

	public static int Count => _items.Count;

	public static int DownCount => _down.Count;

	private static bool Live
	{
		get
		{
			if (Application.isPlaying)
			{
				return Enabled;
			}
			return false;
		}
	}

	private static Material LensOff
	{
		get
		{
			if (!(_lensOff != null))
			{
				return _lensOff = DistrictMaterials.Lit(new Color(0.13f, 0.13f, 0.12f), 0.2f, 0.85f);
			}
			return _lensOff;
		}
	}

	public static event Action<int, BreakKind, Vector3> Broken;

	private static KindInfo Info(BreakKind k)
	{
		switch (k)
		{
		case BreakKind.LampPost:
			return new KindInfo
			{
				speed = 5f,
				keep = 0.8f,
				dmg = 3f,
				dmgPerSpeed = 0.35f,
				mass = 160f,
				sound = 1
			};
		case BreakKind.Bollard:
		case BreakKind.GoldBollard:
			return new KindInfo
			{
				speed = 4f,
				keep = 0.86f,
				dmg = 2f,
				dmgPerSpeed = 0.2f,
				mass = 60f,
				sound = 1
			};
		case BreakKind.Hydrant:
		case BreakKind.FireHydrant:
			return new KindInfo
			{
				speed = 3.5f,
				keep = 0.86f,
				dmg = 2f,
				dmgPerSpeed = 0.2f,
				mass = 90f,
				sound = 1
			};
		case BreakKind.Mailbox:
			return new KindInfo
			{
				speed = 2f,
				keep = 0.95f,
				dmg = 0.5f,
				dmgPerSpeed = 0.03f,
				mass = 15f,
				sound = 2
			};
		case BreakKind.TrashCan:
			return new KindInfo
			{
				speed = 1.5f,
				keep = 0.96f,
				dmg = 0.3f,
				dmgPerSpeed = 0.02f,
				mass = 12f,
				sound = 1
			};
		case BreakKind.Barrel:
			return new KindInfo
			{
				speed = 1.5f,
				keep = 0.93f,
				dmg = 1f,
				dmgPerSpeed = 0.05f,
				mass = 25f,
				sound = 1
			};
		case BreakKind.Tyre:
			return new KindInfo
			{
				speed = 1f,
				keep = 0.98f,
				dmg = 0f,
				dmgPerSpeed = 0f,
				mass = 10f,
				sound = 2
			};
		case BreakKind.Bench:
			return new KindInfo
			{
				speed = 3f,
				keep = 0.9f,
				dmg = 1.5f,
				dmgPerSpeed = 0.08f,
				mass = 60f,
				sound = 2
			};
		default:
			return new KindInfo
			{
				speed = 3f,
				keep = 0.9f,
				dmg = 1f,
				dmgPerSpeed = 0.1f,
				mass = 40f,
				sound = 2
			};
		}
	}

	private static bool Tall(BreakKind k)
	{
		return k == BreakKind.LampPost;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Reset();
		Enabled = true;
		Building = false;
		NetBroken = null;
		StreetBreakables.Broken = null;
		_lensOff = null;
	}

	private static void Reset()
	{
		_items.Clear();
		_down.Clear();
		_byCollider.Clear();
		_byId.Clear();
		_chunks.Clear();
		foreach (Template template in _templates)
		{
			Free(template.mesh);
			if (template.parts != null)
			{
				Mesh[] parts = template.parts;
				for (int i = 0; i < parts.Length; i++)
				{
					Free(parts[i]);
				}
			}
		}
		_templates.Clear();
		_tplKey.Clear();
		_holder = null;
		_lightsRoot = null;
	}

	private static void Free(UnityEngine.Object o)
	{
		if (!(o == null))
		{
			if (Application.isPlaying)
			{
				UnityEngine.Object.Destroy(o);
			}
			else
			{
				UnityEngine.Object.DestroyImmediate(o);
			}
		}
	}

	public static void BeginCity(Transform root, Transform lights)
	{
		Building = false;
		if (Live)
		{
			Reset();
			_lightsRoot = lights;
			GameObject gameObject = new GameObject("Breakables");
			gameObject.transform.SetParent(root, worldPositionStays: false);
			gameObject.AddComponent<StreetBreakablesRunner>();
			_holder = gameObject.transform;
			Building = true;
		}
	}

	public static void FinishCity()
	{
		if (!Building)
		{
			return;
		}
		Building = false;
		MatchLights();
		foreach (BreakableChunk value in _chunks.Values)
		{
			if (value != null)
			{
				value.Rebuild();
			}
		}
	}

	public static int AddLamp(Vector3 foot, Vector3 n, Material metal, Material lens)
	{
		if (!Live)
		{
			return -1;
		}
		int tpl = TemplateFor(BreakKind.LampPost, metal, lens, null, delegate(CityMeshBuilder b)
		{
			b.AddPrism(Vector3.zero, 0.13f, 0.5f, 12, metal, metal, new Vector2(2f, 2f), Vector2.zero);
			b.AddPrism(Vector3.zero, 0.085f, 7.4f, 12, metal, metal, new Vector2(2f, 2f), Vector2.zero);
			b.AddBox(new Vector3(0f, 7.35f, 1.2f), new Vector3(0.09f, 0.09f, 2.4f), metal);
			b.AddBox(new Vector3(0f, 7.3f, 2.5f), new Vector3(0.42f, 0.16f, 0.95f), 0f, metal, metal, metal, new Vector2(2f, 2f), Vector2.zero);
			b.AddBox(new Vector3(0f, 7.215f, 2.5f), new Vector3(0.34f, 0.012f, 0.8f), 0f, lens, null, lens, Vector2.one, Vector2.zero);
		}, lens);
		Item item = Add(BreakKind.LampPost, foot, Quaternion.Euler(0f, YRot(n), 0f), tpl);
		item.lamp = true;
		item.lightPos = foot + n * 2.5f + Vector3.up * 6.9f;
		return item.id;
	}

	public static int AddBollard(Vector3 foot, Material metal, Material cap)
	{
		if (!Live)
		{
			return -1;
		}
		int tpl = TemplateFor(BreakKind.Bollard, metal, cap, null, delegate(CityMeshBuilder b)
		{
			b.AddBox(new Vector3(0f, 0.45f, 0f), new Vector3(0.25f, 0.9f, 0.25f), metal);
			b.AddBox(new Vector3(0f, 0.82f, 0f), new Vector3(0.27f, 0.06f, 0.27f), cap);
		});
		return Add(BreakKind.Bollard, foot, Quaternion.identity, tpl).id;
	}

	public static int AddGoldBollard(Vector3 foot, Material gold, Material glow)
	{
		if (!Live)
		{
			return -1;
		}
		int tpl = TemplateFor(BreakKind.GoldBollard, gold, glow, null, delegate(CityMeshBuilder b)
		{
			b.AddPrism(Vector3.zero, 0.12f, 0.9f, 8, gold, glow, Vector2.one, Vector2.zero);
		});
		return Add(BreakKind.GoldBollard, foot, Quaternion.identity, tpl).id;
	}

	public static int AddHydrant(Vector3 foot, Material side, Material top)
	{
		if (!Live)
		{
			return -1;
		}
		int tpl = TemplateFor(BreakKind.Hydrant, side, top, null, delegate(CityMeshBuilder b)
		{
			b.AddPrism(Vector3.zero, 0.18f, 0.7f, 8, side, top, Vector2.one, Vector2.zero);
		});
		return Add(BreakKind.Hydrant, foot, Quaternion.identity, tpl).id;
	}

	public static int AddMailbox(Vector3 foot, Vector3 n, Material post, Material box, Material flag)
	{
		if (!Live)
		{
			return -1;
		}
		int tpl = TemplateFor(BreakKind.Mailbox, post, box, flag, delegate(CityMeshBuilder b)
		{
			b.AddBox(new Vector3(0f, 0.55f, 0f), new Vector3(0.09f, 1.1f, 0.09f), post);
			b.AddBox(new Vector3(0f, 1.2f, 0f), new Vector3(0.26f, 0.26f, 0.5f), box);
			b.AddBox(new Vector3(-0.15f, 1.3f, 0f), new Vector3(0.02f, 0.18f, 0.06f), flag);
		});
		return Add(BreakKind.Mailbox, foot, Quaternion.Euler(0f, YRot(n), 0f), tpl).id;
	}

	public static int AddObject(GameObject go, BreakKind kind)
	{
		if (!Live || go == null || !go.TryGetComponent<BoxCollider>(out var component))
		{
			return -1;
		}
		EnsureHolder();
		Item obj = new Item
		{
			kind = kind,
			foot = go.transform.position,
			rot = go.transform.rotation,
			obj = go,
			objPos = go.transform.position,
			objRot = go.transform.rotation,
			objLayer = go.layer,
			col = component
		};
		Register(obj);
		return obj.id;
	}

	private static Item Add(BreakKind kind, Vector3 foot, Quaternion rot, int tpl)
	{
		EnsureHolder();
		Item item = new Item
		{
			kind = kind,
			foot = foot,
			rot = rot,
			tpl = tpl
		};
		Vector2Int key = new Vector2Int(Mathf.FloorToInt(foot.x / 200f), Mathf.FloorToInt(foot.z / 200f));
		if (!_chunks.TryGetValue(key, out var value) || value == null)
		{
			GameObject gameObject = new GameObject("Breakables " + key.x + "," + key.y);
			gameObject.transform.SetParent(_holder, worldPositionStays: false);
			gameObject.transform.position = new Vector3(((float)key.x + 0.5f) * 200f, 0f, ((float)key.y + 0.5f) * 200f);
			value = gameObject.AddComponent<BreakableChunk>();
			_chunks[key] = value;
		}
		item.chunk = value;
		item.col = MakeCollider(value.gameObject, item, piece: false);
		value.items.Add(item);
		if (!Building)
		{
			value.MarkDirty();
		}
		Register(item);
		return item;
	}

	private static void Register(Item it)
	{
		int num = Mathf.RoundToInt(it.foot.x * 4f);
		int num2 = Mathf.RoundToInt(it.foot.z * 4f);
		int num3 = Mathf.RoundToInt(it.foot.y * 2f);
		int num4 = (num * 73856093) ^ (num2 * 19349663) ^ (num3 * 83492791) ^ ((int)it.kind * 461845907);
		num4 &= 0x7FFFFFFF;
		while (_byId.ContainsKey(num4))
		{
			num4 = (num4 + 1) & 0x7FFFFFFF;
		}
		it.id = num4;
		_byId[num4] = it;
		_items.Add(it);
		if (it.col != null)
		{
			_byCollider[it.col] = it;
		}
	}

	private static void EnsureHolder()
	{
		if (!(_holder != null))
		{
			GameObject gameObject = new GameObject("Breakables");
			gameObject.AddComponent<StreetBreakablesRunner>();
			_holder = gameObject.transform;
		}
	}

	private static Collider MakeCollider(GameObject on, Item it, bool piece)
	{
		Vector3 vector = (piece ? Vector3.zero : (it.foot - on.transform.position));
		Quaternion quaternion = (piece ? Quaternion.identity : it.rot);
		switch (it.kind)
		{
		case BreakKind.LampPost:
		{
			CapsuleCollider capsuleCollider = on.AddComponent<CapsuleCollider>();
			capsuleCollider.direction = 1;
			capsuleCollider.radius = (piece ? 0.12f : 0.16f);
			capsuleCollider.height = 7.4f;
			capsuleCollider.center = vector + new Vector3(0f, 3.7f, 0f);
			if (piece)
			{
				BoxCollider boxCollider = on.AddComponent<BoxCollider>();
				boxCollider.center = new Vector3(0f, 7.3f, 1.35f);
				boxCollider.size = new Vector3(0.42f, 0.2f, 2.7f);
			}
			return capsuleCollider;
		}
		case BreakKind.Bollard:
			return Box(on, vector + quaternion * new Vector3(0f, 0.45f, 0f), AxisAligned(quaternion, new Vector3(0.27f, 0.9f, 0.27f), piece));
		case BreakKind.GoldBollard:
			return Box(on, vector + quaternion * new Vector3(0f, 0.45f, 0f), AxisAligned(quaternion, new Vector3(0.24f, 0.9f, 0.24f), piece));
		case BreakKind.Hydrant:
			return Box(on, vector + quaternion * new Vector3(0f, 0.35f, 0f), AxisAligned(quaternion, new Vector3(0.36f, 0.7f, 0.36f), piece));
		case BreakKind.Mailbox:
			return Box(on, vector + quaternion * new Vector3(0f, 0.7f, 0f), AxisAligned(quaternion, new Vector3(0.3f, 1.4f, 0.55f), piece));
		default:
			return Box(on, vector + Vector3.up * 0.5f, Vector3.one * 0.5f);
		}
	}

	private static BoxCollider Box(GameObject on, Vector3 center, Vector3 size)
	{
		BoxCollider boxCollider = on.AddComponent<BoxCollider>();
		boxCollider.center = center;
		boxCollider.size = size;
		return boxCollider;
	}

	private static Vector3 AxisAligned(Quaternion rot, Vector3 size, bool piece)
	{
		if (piece)
		{
			return size;
		}
		Vector3 vector = rot * new Vector3(size.x, 0f, 0f);
		Vector3 vector2 = rot * new Vector3(0f, 0f, size.z);
		return new Vector3(Mathf.Abs(vector.x) + Mathf.Abs(vector2.x), size.y, Mathf.Abs(vector.z) + Mathf.Abs(vector2.z));
	}

	private static float YRot(Vector3 n)
	{
		return Mathf.Atan2(n.x, n.z) * 57.29578f;
	}

	private static int TemplateFor(BreakKind kind, Material a, Material b, Material c, Action<CityMeshBuilder> build, Material lens = null)
	{
		(BreakKind, Material, Material, Material) key = (kind, a, b, c);
		if (_tplKey.TryGetValue(key, out var value))
		{
			return value;
		}
		CityMeshBuilder cityMeshBuilder = new CityMeshBuilder();
		build(cityMeshBuilder);
		Template template = new Template();
		template.mesh = cityMeshBuilder.ToMesh("Breakable " + kind, out template.mats);
		template.mesh.hideFlags = HideFlags.DontSave;
		template.parts = new Mesh[template.mats.Length];
		for (int i = 0; i < template.mats.Length; i++)
		{
			template.parts[i] = Submesh(template.mesh, i);
		}
		template.fallenMats = template.mats;
		if (lens != null)
		{
			template.fallenMats = (Material[])template.mats.Clone();
			for (int j = 0; j < template.fallenMats.Length; j++)
			{
				if (template.fallenMats[j] == lens)
				{
					template.fallenMats[j] = LensOff;
				}
			}
		}
		_templates.Add(template);
		_tplKey[key] = _templates.Count - 1;
		return _templates.Count - 1;
	}

	internal static bool TemplateParts(int tpl, out Mesh[] parts, out Material[] mats)
	{
		parts = null;
		mats = null;
		if (tpl < 0 || tpl >= _templates.Count)
		{
			return false;
		}
		parts = _templates[tpl].parts;
		mats = _templates[tpl].mats;
		if (parts != null)
		{
			return mats != null;
		}
		return false;
	}

	private static Mesh Submesh(Mesh m, int s)
	{
		int[] triangles = m.GetTriangles(s);
		Vector3[] vertices = m.vertices;
		Vector3[] normals = m.normals;
		Vector4[] tangents = m.tangents;
		Vector2[] uv = m.uv;
		Dictionary<int, int> dictionary = new Dictionary<int, int>();
		List<Vector3> list = new List<Vector3>();
		List<Vector3> list2 = new List<Vector3>();
		List<Vector4> list3 = new List<Vector4>();
		List<Vector2> list4 = new List<Vector2>();
		int[] array = new int[triangles.Length];
		for (int i = 0; i < triangles.Length; i++)
		{
			int num = triangles[i];
			if (!dictionary.TryGetValue(num, out var value))
			{
				value = (dictionary[num] = list.Count);
				list.Add(vertices[num]);
				list2.Add((normals.Length > num) ? normals[num] : Vector3.up);
				list3.Add((tangents.Length > num) ? tangents[num] : new Vector4(1f, 0f, 0f, 1f));
				list4.Add((uv.Length > num) ? uv[num] : Vector2.zero);
			}
			array[i] = value;
		}
		Mesh mesh = new Mesh();
		mesh.name = m.name + " " + s;
		mesh.hideFlags = HideFlags.DontSave;
		mesh.SetVertices(list);
		mesh.SetNormals(list2);
		mesh.SetTangents(list3);
		mesh.SetUVs(0, list4);
		mesh.SetTriangles(array, 0);
		mesh.RecalculateBounds();
		return mesh;
	}

	private static void MatchLights()
	{
		if (_lightsRoot == null)
		{
			return;
		}
		Dictionary<Vector2Int, List<Light>> dictionary = new Dictionary<Vector2Int, List<Light>>();
		Light[] componentsInChildren = _lightsRoot.GetComponentsInChildren<Light>(includeInactive: true);
		foreach (Light light in componentsInChildren)
		{
			Vector3 position = light.transform.position;
			Vector2Int key = new Vector2Int(Mathf.FloorToInt(position.x / 2f), Mathf.FloorToInt(position.z / 2f));
			if (!dictionary.TryGetValue(key, out var value))
			{
				value = (dictionary[key] = new List<Light>(1));
			}
			value.Add(light);
		}
		foreach (Item item in _items)
		{
			if (!item.lamp)
			{
				continue;
			}
			Vector2Int vector2Int = new Vector2Int(Mathf.FloorToInt(item.lightPos.x / 2f), Mathf.FloorToInt(item.lightPos.z / 2f));
			Light light2 = null;
			float num = 0.16000001f;
			for (int j = -1; j <= 1; j++)
			{
				for (int k = -1; k <= 1; k++)
				{
					if (!dictionary.TryGetValue(new Vector2Int(vector2Int.x + j, vector2Int.y + k), out var value2))
					{
						continue;
					}
					foreach (Light item2 in value2)
					{
						float sqrMagnitude = (item2.transform.position - item.lightPos).sqrMagnitude;
						if (sqrMagnitude < num)
						{
							num = sqrMagnitude;
							light2 = item2;
						}
					}
				}
			}
			if (!(light2 == null))
			{
				item.light = light2;
				item.hadLight = true;
				item.lightColor = light2.color;
				item.lightIntensity = light2.intensity;
				item.lightRange = light2.range;
			}
		}
	}

	public static bool CarHit(CityVehicle v, Collider c, Vector3 preVel, Vector3 point, out float keep, out float damage)
	{
		keep = 1f;
		damage = 0f;
		if (c == null || _byCollider.Count == 0 || !_byCollider.TryGetValue(c, out var value))
		{
			return false;
		}
		KindInfo kindInfo = Info(value.kind);
		bool flag = v != null && v.Model != null && v.Model.twoWheeler;
		float num = (flag ? Mathf.Clamp01(1f - (1f - kindInfo.keep) * 1.8f) : kindInfo.keep);
		if (value.down)
		{
			if (value.brokeBy == v && Mathf.Abs(value.brokeStep - Time.fixedTime) < 0.0001f)
			{
				keep = num;
				return true;
			}
			return false;
		}
		Vector3 vector = new Vector3(preVel.x, 0f, preVel.z);
		float magnitude = vector.magnitude;
		if (magnitude < kindInfo.speed * (flag ? 1.6f : 1f))
		{
			return false;
		}
		if (v != null)
		{
			Vector3 vector2 = value.foot - v.transform.position;
			vector2.y = 0f;
			if (vector2.sqrMagnitude > 0.01f && Vector3.Dot(vector / magnitude, vector2.normalized) < -0.35f)
			{
				return false;
			}
		}
		keep = num;
		damage = (kindInfo.dmg + kindInfo.dmgPerSpeed * magnitude) * (flag ? 1.3f : 1f);
		Break(value, vector, point, v, local: true);
		return true;
	}

	public static void ApplyRemote(int id, Vector3 velocity)
	{
		if (_byId.TryGetValue(id, out var value) && !value.down)
		{
			Break(value, velocity, value.foot + Vector3.up * 0.5f, null, local: false);
		}
	}

	private static void Break(Item it, Vector3 vel, Vector3 point, CityVehicle car, bool local)
	{
		if (it.down)
		{
			return;
		}
		it.down = true;
		it.downAt = Time.time;
		it.brokeBy = car;
		it.brokeStep = Time.fixedTime;
		_down.Add(it);
		KindInfo info = Info(it.kind);
		float magnitude = vel.magnitude;
		Vector3 dir = ((magnitude > 0.1f) ? (vel / magnitude) : Vector3.forward);
		if (it.obj != null)
		{
			it.piece = Unfreeze(it, vel, car, info);
		}
		else
		{
			if (it.col != null)
			{
				it.col.enabled = false;
			}
			it.chunk?.MarkDirty();
			it.piece = SpawnPiece(it, vel, car, info);
		}
		if (it.light != null)
		{
			UnityEngine.Object.Destroy(it.light.gameObject);
		}
		it.light = null;
		float num = Mathf.Clamp01(magnitude / 18f);
		CityCrashFX.Sound(info.sound, point, 0.4f + num * 0.6f);
		switch (it.kind)
		{
		case BreakKind.LampPost:
			CityCrashFX.Sparks(point, dir, 34);
			break;
		case BreakKind.Bollard:
		case BreakKind.GoldBollard:
			CityCrashFX.Sparks(point, dir, 16);
			break;
		case BreakKind.Hydrant:
		case BreakKind.FireHydrant:
			CityCrashFX.Sparks(point, dir, 10);
			CityCrashFX.WaterJet(it.foot + Vector3.up * 0.35f, 12f);
			break;
		case BreakKind.Mailbox:
		case BreakKind.Bench:
			CityCrashFX.Debris(point, vel, 10, new Color(0.25f, 0.22f, 0.2f));
			break;
		}
		if (local)
		{
			try
			{
				NetBroken?.Invoke(it.id, vel);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}
		try
		{
			StreetBreakables.Broken?.Invoke(it.id, it.kind, it.foot);
		}
		catch (Exception exception2)
		{
			Debug.LogException(exception2);
		}
		if (_down.Count <= 60)
		{
			return;
		}
		for (int i = 0; i < _down.Count; i++)
		{
			if (Time.time - _down[i].downAt > 5f)
			{
				Restore(_down[i]);
				break;
			}
		}
	}

	private static GameObject SpawnPiece(Item it, Vector3 vel, CityVehicle car, KindInfo info)
	{
		if (it.tpl < 0 || it.tpl >= _templates.Count)
		{
			return null;
		}
		Template template = _templates[it.tpl];
		GameObject gameObject = new GameObject("Knocked Over " + it.kind);
		gameObject.hideFlags = HideFlags.DontSave;
		gameObject.layer = 2;
		gameObject.transform.SetParent(_holder, worldPositionStays: false);
		gameObject.transform.SetPositionAndRotation(it.foot + Vector3.up * 0.02f, it.rot);
		gameObject.AddComponent<MeshFilter>().sharedMesh = template.mesh;
		gameObject.AddComponent<MeshRenderer>().sharedMaterials = template.fallenMats;
		MakeCollider(gameObject, it, piece: true);
		Rigidbody rb = gameObject.AddComponent<Rigidbody>();
		Launch(rb, it, vel, info);
		gameObject.AddComponent<FallenPiece>().Init(rb, car, Tall(it.kind) ? 1.2f : 0.4f, info.sound, Tall(it.kind));
		return gameObject;
	}

	private static GameObject Unfreeze(Item it, Vector3 vel, CityVehicle car, KindInfo info)
	{
		GameObject obj = it.obj;
		SetLayer(obj.transform, 2);
		Rigidbody rigidbody = obj.GetComponent<Rigidbody>();
		if (rigidbody == null)
		{
			rigidbody = obj.AddComponent<Rigidbody>();
		}
		rigidbody.isKinematic = false;
		Launch(rigidbody, it, vel, info);
		FallenPiece fallenPiece = obj.GetComponent<FallenPiece>();
		if (fallenPiece == null)
		{
			fallenPiece = obj.AddComponent<FallenPiece>();
		}
		fallenPiece.enabled = true;
		fallenPiece.Init(rigidbody, car, 0.4f, info.sound, tall: false);
		return obj;
	}

	private static void Launch(Rigidbody rb, Item it, Vector3 vel, KindInfo info)
	{
		rb.mass = info.mass;
		rb.linearDamping = 0.05f;
		rb.angularDamping = 0.4f;
		rb.interpolation = RigidbodyInterpolation.Interpolate;
		rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
		float magnitude = vel.magnitude;
		Vector3 vector = ((magnitude > 0.1f) ? (vel / magnitude) : Vector3.forward);
		System.Random random = new System.Random(it.id);
		float num = (float)random.NextDouble() * 2f - 1f;
		if (Tall(it.kind))
		{
			Vector3 rhs = Quaternion.Euler(0f, num * 35f, 0f) * vector;
			rb.linearVelocity = vel * 0.35f + Vector3.up * 0.4f;
			rb.angularVelocity = Vector3.Cross(Vector3.up, rhs) * Mathf.Lerp(1.1f, 1.8f, Mathf.Clamp01(magnitude / 25f));
		}
		else
		{
			Vector3 vector2 = Vector3.Cross(Vector3.up, vector);
			rb.linearVelocity = vel * 1.1f + vector2 * (num * magnitude * 0.25f) + Vector3.up * Mathf.Min(1.5f + magnitude * 0.15f, 5f);
			rb.angularVelocity = new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f) * 12f;
		}
	}

	private static void SetLayer(Transform t, int layer)
	{
		t.gameObject.layer = layer;
		foreach (Transform item in t)
		{
			SetLayer(item, layer);
		}
	}

	private static void Restore(Item it)
	{
		if (!it.down)
		{
			return;
		}
		it.down = false;
		it.brokeBy = null;
		_down.Remove(it);
		if (it.obj != null)
		{
			GameObject obj = it.obj;
			FallenPiece component = obj.GetComponent<FallenPiece>();
			if (component != null)
			{
				component.Release();
				component.enabled = false;
			}
			Rigidbody component2 = obj.GetComponent<Rigidbody>();
			if (component2 != null)
			{
				component2.isKinematic = true;
				UnityEngine.Object.Destroy(component2);
			}
			obj.transform.SetPositionAndRotation(it.objPos, it.objRot);
			SetLayer(obj.transform, it.objLayer);
		}
		else
		{
			if (it.piece != null)
			{
				UnityEngine.Object.Destroy(it.piece);
			}
			if (it.col != null)
			{
				it.col.enabled = true;
			}
			it.chunk?.MarkDirty();
		}
		it.piece = null;
		if (it.hadLight && it.light == null && _lightsRoot != null)
		{
			GameObject gameObject = new GameObject("Street Light");
			gameObject.hideFlags = HideFlags.DontSave;
			gameObject.transform.SetParent(_lightsRoot, worldPositionStays: false);
			gameObject.transform.position = it.lightPos;
			Light light = gameObject.AddComponent<Light>();
			light.type = LightType.Point;
			light.color = it.lightColor;
			light.intensity = it.lightIntensity;
			light.range = it.lightRange;
			light.shadows = LightShadows.None;
			it.light = light;
			if (CityLightManager.Instance != null)
			{
				CityLightManager.Instance.Register(light);
			}
		}
	}

	private static bool Blocked(Item it)
	{
		Vector3 center = it.foot + Vector3.up * 1f;
		Vector3 halfExtents = (Tall(it.kind) ? new Vector3(0.3f, 1f, 0.3f) : new Vector3(0.45f, 0.8f, 0.45f));
		Collider[] array = Physics.OverlapBox(center, halfExtents, Quaternion.identity, -1, QueryTriggerInteraction.Ignore);
		foreach (Collider collider in array)
		{
			if (!(collider == null) && !(collider == it.col))
			{
				if (collider.attachedRigidbody != null && !collider.attachedRigidbody.isKinematic)
				{
					return true;
				}
				if (collider.GetComponentInParent<CityVehicle>() != null || collider.GetComponentInParent<CharacterController>() != null)
				{
					return true;
				}
			}
		}
		return false;
	}

	internal static void Tick(Camera cam)
	{
		float time = Time.time;
		Vector3 vector = ((cam != null) ? cam.transform.position : Vector3.zero);
		if (cam != null && _down.Count > 0)
		{
			CityPlayerController active = CityPlayerController.Active;
			Vector3 p = ((active != null) ? active.transform.position : vector);
			for (int num = _down.Count - 1; num >= 0; num--)
			{
				Item item = _down[num];
				if (!(time - item.downAt < 90f) && !Near(item, vector) && !Near(item, p) && !Visible(cam, item.foot) && (!(item.piece != null) || !Visible(cam, item.piece.transform.position)) && !Blocked(item))
				{
					Restore(item);
				}
			}
		}
		float num2 = 520f * Mathf.Max(1f, QualitySettings.lodBias);
		float num3 = num2 * num2;
		foreach (BreakableChunk value in _chunks.Values)
		{
			if (value != null)
			{
				value.SetVisible(cam == null || value.Bounds.SqrDistance(vector) < num3);
			}
		}
	}

	private static bool Near(Item it, Vector3 p)
	{
		if ((it.foot - p).sqrMagnitude < 3600f)
		{
			return true;
		}
		if (it.piece != null)
		{
			return (it.piece.transform.position - p).sqrMagnitude < 3600f;
		}
		return false;
	}

	private static bool Visible(Camera cam, Vector3 p)
	{
		if ((p - cam.transform.position).magnitude > 160f)
		{
			return false;
		}
		Vector3 vector = cam.WorldToViewportPoint(p + Vector3.up * 2f);
		if (vector.z > 0f && vector.x > -0.15f && vector.x < 1.15f && vector.y > -0.2f)
		{
			return vector.y < 1.2f;
		}
		return false;
	}

	public static int Nearest(Vector3 p, float max, BreakKind? kind = null, bool standingOnly = true)
	{
		int result = -1;
		float num = max * max;
		foreach (Item item in _items)
		{
			if ((!kind.HasValue || item.kind == kind.Value) && (!standingOnly || !item.down))
			{
				float sqrMagnitude = (item.foot - p).sqrMagnitude;
				if (sqrMagnitude < num)
				{
					num = sqrMagnitude;
					result = item.id;
				}
			}
		}
		return result;
	}

	public static bool Exists(int id)
	{
		return _byId.ContainsKey(id);
	}

	public static bool IsDown(int id)
	{
		if (_byId.TryGetValue(id, out var value))
		{
			return value.down;
		}
		return false;
	}

	public static Vector3 FootOf(int id)
	{
		if (!_byId.TryGetValue(id, out var value))
		{
			return Vector3.zero;
		}
		return value.foot;
	}

	public static BreakKind KindOf(int id)
	{
		if (!_byId.TryGetValue(id, out var value))
		{
			return BreakKind.Bollard;
		}
		return value.kind;
	}

	public static Transform PieceOf(int id)
	{
		if (!_byId.TryGetValue(id, out var value) || !value.down || !(value.piece != null))
		{
			return null;
		}
		return value.piece.transform;
	}

	public static bool LightOn(int id)
	{
		if (_byId.TryGetValue(id, out var value) && value.light != null)
		{
			return !value.down;
		}
		return false;
	}

	public static Collider ColliderOf(int id)
	{
		if (!_byId.TryGetValue(id, out var value))
		{
			return null;
		}
		return value.col;
	}

	public static void RestoreNow(int id)
	{
		if (_byId.TryGetValue(id, out var value))
		{
			Restore(value);
		}
	}

	public static int CountOf(BreakKind kind)
	{
		int num = 0;
		foreach (Item item in _items)
		{
			if (item.kind == kind)
			{
				num++;
			}
		}
		return num;
	}
}
