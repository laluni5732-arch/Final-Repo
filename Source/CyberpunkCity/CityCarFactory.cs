using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity;

public static class CityCarFactory
{
	public enum Kind
	{
		Sedan,
		Hatchback,
		Suv,
		Pickup,
		Van,
		Coupe,
		Taxi,
		Motorcycle
	}

	public enum Slot
	{
		Paint,
		Roof,
		Glass,
		Trim,
		Chrome,
		Grille,
		Under,
		Head,
		Tail,
		Plate,
		Indicator,
		Sign,
		Tire,
		Rim,
		Disc,
		Barrel,
		Cabin,
		Seat,
		Screen
	}

	public sealed class Model
	{
		public Kind kind;

		public Mesh body;

		public Mesh lod;

		public Mesh wheel;

		public Mesh shadow;

		public Mesh lightPool;

		public Slot[] bodySlots;

		public Slot[] lodSlots;

		public Slot[] wheelSlots;

		public float length;

		public float width;

		public float height;

		public float wheelRadius;

		public float wheelBase;

		public float frontAxleZ;

		public float rearAxleZ;

		public float wheelX;

		public float belt;

		public float bottom;

		public float mass;

		public Bounds lowerBox;

		public Bounds cabinBox;

		public Vector3 driverEye;

		public Vector3[] seats;

		public Vector3 wheelCenter;

		public Quaternion wheelRotation = Quaternion.identity;

		public float steeringRadius = 0.175f;

		public Mesh steeringWheel;

		public Slot[] steeringSlots;

		public Mesh door;

		public Mesh doorOpening;

		public Slot[] doorSlots;

		public Slot[] doorOpeningSlots;

		public Vector3 doorHinge;

		public Vector3 doorHandle;

		public float doorLength;

		public bool twoWheeler;

		public Mesh frontWheel;

		public Slot[] frontWheelSlots;

		public float steerRatio = 7f;

		public float driveScale = 1f;

		public float speedScale = 1f;

		public float aero = 1f;

		public int SeatCount
		{
			get
			{
				if (seats == null)
				{
					return 1;
				}
				return seats.Length;
			}
		}

		public float HalfLength => length * 0.5f;

		public float HalfWidth => width * 0.5f;

		public Vector3 WheelPosition(int i)
		{
			return new Vector3((i % 2 == 0) ? (0f - wheelX) : wheelX, wheelRadius, (i < 2) ? frontAxleZ : rearAxleZ);
		}

		public Vector3 WheelVisualPosition(int i)
		{
			if (!twoWheeler)
			{
				return WheelPosition(i);
			}
			return new Vector3(0f, wheelRadius, (i < 2) ? frontAxleZ : rearAxleZ);
		}

		public bool HasWheel(int i)
		{
			if (twoWheeler)
			{
				return i % 2 == 0;
			}
			return true;
		}

		public Mesh WheelMesh(int i, out Slot[] slots)
		{
			if (i < 2 && frontWheel != null)
			{
				slots = frontWheelSlots;
				return frontWheel;
			}
			slots = wheelSlots;
			return wheel;
		}

		public static Material[] Materials(Slot[] slots, Material[] slotMaterials)
		{
			Material[] array = new Material[slots.Length];
			for (int i = 0; i < slots.Length; i++)
			{
				array[i] = slotMaterials[(int)slots[i]];
			}
			return array;
		}
	}

	private sealed class Spec
	{
		public Kind kind;

		public float L;

		public float W;

		public float R;

		public float tireW;

		public float WB;

		public float OF;

		public float rimScale = 0.64f;

		public float yBottom;

		public float yBelt;

		public float yHoodF;

		public float yTailTop;

		public float yRoof;

		public float zCowl;

		public float zWT;

		public float zRE;

		public float zDeck;

		public float tumble = 0.76f;

		public float cornerR = 0.32f;

		public float tailCornerR = 0.26f;

		public float shoulderR = 0.07f;

		public float bottomR = 0.06f;

		public float noseLen = 0.16f;

		public float noseDrop = 0.1f;

		public float tailLen = 0.12f;

		public float tailDrop = 0.07f;

		public float tuck = 0.035f;

		public float tumbleIn = 0.03f;

		public float archGap = 0.07f;

		public float sideGlassRearZ;

		public float bPillarZ;

		public bool fourDoors = true;

		public bool cladding;

		public bool bed;

		public bool roofRails;

		public bool taxiSign;

		public bool cargo;

		public float mass = 1450f;

		public float zNose => L * 0.5f;

		public float zTail => (0f - L) * 0.5f;

		public float FrontAxle => zNose - OF;

		public float RearAxle => FrontAxle - WB;

		public float ArchR => R + archGap;

		public float RimR => R * rimScale;

		public float WheelX => W * 0.5f - tireW * 0.5f - 0.035f;
	}

	private sealed class MB
	{
		public readonly List<Vector3> v = new List<Vector3>(4096);

		public readonly List<Vector2> uv = new List<Vector2>(4096);

		private readonly Dictionary<Slot, List<int>> _tris = new Dictionary<Slot, List<int>>();

		private readonly List<Slot> _order = new List<Slot>();

		private List<int> T(Slot s)
		{
			if (!_tris.TryGetValue(s, out var value))
			{
				value = new List<int>(512);
				_tris[s] = value;
				_order.Add(s);
			}
			return value;
		}

		public int Add(Vector3 p, Vector2 u)
		{
			v.Add(p);
			uv.Add(u);
			return v.Count - 1;
		}

		public int Add(Vector3 p)
		{
			return Add(p, new Vector2(p.x * 0.5f, p.z * 0.5f));
		}

		public void Quad(Slot s, int a, int b, int c, int d)
		{
			List<int> list = T(s);
			list.Add(a);
			list.Add(c);
			list.Add(b);
			list.Add(a);
			list.Add(d);
			list.Add(c);
		}

		public void Tri(Slot s, int a, int b, int c)
		{
			List<int> list = T(s);
			list.Add(a);
			list.Add(c);
			list.Add(b);
		}

		public void FlatQuad(Slot s, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
		{
			int num = Add(a, new Vector2(0f, 0f));
			Add(b, new Vector2(1f, 0f));
			Add(c, new Vector2(1f, 1f));
			Add(d, new Vector2(0f, 1f));
			Quad(s, num, num + 1, num + 2, num + 3);
		}

		public void Box(Slot s, Vector3 center, Vector3 size, Quaternion rot)
		{
			Vector3 vector = size * 0.5f;
			Vector3[] array = new Vector3[4]
			{
				P(0f - vector.x, 0f - vector.y, 0f - vector.z),
				P(vector.x, 0f - vector.y, 0f - vector.z),
				P(vector.x, 0f - vector.y, vector.z),
				P(0f - vector.x, 0f - vector.y, vector.z)
			};
			Vector3[] array2 = new Vector3[4]
			{
				P(0f - vector.x, vector.y, 0f - vector.z),
				P(vector.x, vector.y, 0f - vector.z),
				P(vector.x, vector.y, vector.z),
				P(0f - vector.x, vector.y, vector.z)
			};
			for (int i = 0; i < 4; i++)
			{
				int num = (i + 1) % 4;
				FlatQuad(s, array[i], array[num], array2[num], array2[i]);
			}
			FlatQuad(s, array2[0], array2[1], array2[2], array2[3]);
			FlatQuad(s, array[0], array[3], array[2], array[1]);
			Vector3 P(float x, float y, float z)
			{
				return center + rot * new Vector3(x, y, z);
			}
		}

		public void Box(Slot s, Vector3 center, Vector3 size)
		{
			Box(s, center, size, Quaternion.identity);
		}

		public Mesh ToMesh(string name, out Slot[] slots, bool recalcNormals = true)
		{
			Mesh mesh = new Mesh
			{
				name = name,
				hideFlags = HideFlags.DontSave
			};
			if (v.Count > 65000)
			{
				mesh.indexFormat = IndexFormat.UInt32;
			}
			mesh.SetVertices(v);
			mesh.SetUVs(0, uv);
			mesh.subMeshCount = _order.Count;
			slots = new Slot[_order.Count];
			for (int i = 0; i < _order.Count; i++)
			{
				mesh.SetTriangles(_tris[_order[i]], i, calculateBounds: false);
				slots[i] = _order[i];
			}
			mesh.RecalculateBounds();
			if (recalcNormals)
			{
				mesh.RecalculateNormals();
			}
			mesh.RecalculateTangents();
			return mesh;
		}
	}

	private static readonly Dictionary<Kind, Model> FilmCache = new Dictionary<Kind, Model>();

	private const Slot Carpet = Slot.Under;

	public const int SlotCount = 19;

	private static readonly Dictionary<Kind, Model> Cache = new Dictionary<Kind, Model>();

	private const float U1 = 0.07f;

	private const float U2 = 0.13f;

	private const float U3 = 0.33f;

	private const float U4 = 0.41f;

	private const float C1 = 0.22f;

	private const float C2 = 0.3f;

	private static readonly float[] TubHi = new float[19]
	{
		0f, 0.035f, 0.07f, 0.09f, 0.11f, 0.13f, 0.17f, 0.21f, 0.25f, 0.29f,
		0.33f, 0.35f, 0.37f, 0.39f, 0.41f, 0.435f, 0.46f, 0.48f, 0.5f
	};

	private static readonly float[] TubLo = new float[7] { 0f, 0.07f, 0.13f, 0.23f, 0.33f, 0.41f, 0.5f };

	private static readonly float[] CabHi = new float[15]
	{
		0f, 0.012f, 0.06f, 0.11f, 0.16f, 0.208f, 0.22f, 0.24f, 0.26f, 0.28f,
		0.3f, 0.35f, 0.4f, 0.45f, 0.5f
	};

	private static readonly float[] CabLo = new float[5] { 0f, 0.22f, 0.3f, 0.4f, 0.5f };

	private static readonly Vector3 ColumnDir = new Vector3(0f, -0.4067f, 0.9135f);

	private static Model BuildBike()
	{
		CityBikeAsset cityBikeAsset = Resources.Load<CityBikeAsset>("Vehicles/Motorcycle");
		if (cityBikeAsset == null || cityBikeAsset.body == null || cityBikeAsset.rearWheel == null)
		{
			Debug.LogWarning("[Cars] The baked motorcycle is missing (Tools ▸ Vehicles ▸ Build Motorcycle); showing a coupe instead.");
			return null;
		}
		float num = Mathf.Max(0.2f, cityBikeAsset.wheelRadius);
		Model model = new Model();
		model.kind = Kind.Motorcycle;
		model.twoWheeler = true;
		model.length = cityBikeAsset.length;
		model.width = cityBikeAsset.width;
		model.height = cityBikeAsset.height;
		model.wheelRadius = num;
		model.frontAxleZ = cityBikeAsset.frontAxleZ;
		model.rearAxleZ = cityBikeAsset.rearAxleZ;
		model.wheelBase = cityBikeAsset.frontAxleZ - cityBikeAsset.rearAxleZ;
		model.wheelX = 0.26f;
		model.belt = cityBikeAsset.riderHip.y;
		model.bottom = num * 0.75f;
		model.mass = Mathf.Max(120f, cityBikeAsset.mass);
		model.body = cityBikeAsset.body;
		model.bodySlots = CityBikeAsset.Slots(cityBikeAsset.bodySlots);
		model.lod = ((cityBikeAsset.lod != null) ? cityBikeAsset.lod : cityBikeAsset.body);
		model.lodSlots = CityBikeAsset.Slots((cityBikeAsset.lod != null) ? cityBikeAsset.lodSlots : cityBikeAsset.bodySlots);
		model.wheel = cityBikeAsset.rearWheel;
		model.wheelSlots = CityBikeAsset.Slots(cityBikeAsset.rearWheelSlots);
		model.frontWheel = cityBikeAsset.frontWheel;
		model.frontWheelSlots = ((cityBikeAsset.frontWheel != null) ? CityBikeAsset.Slots(cityBikeAsset.frontWheelSlots) : null);
		model.steeringWheel = cityBikeAsset.bars;
		model.steeringSlots = ((cityBikeAsset.bars != null) ? CityBikeAsset.Slots(cityBikeAsset.barSlots) : null);
		model.wheelCenter = cityBikeAsset.barPivot;
		model.wheelRotation = cityBikeAsset.barRotation;
		model.steeringRadius = Mathf.Max(0.08f, cityBikeAsset.gripHalfWidth);
		model.steerRatio = 1f;
		model.driverEye = cityBikeAsset.riderEye;
		model.seats = new Vector3[2] { cityBikeAsset.riderHip, cityBikeAsset.pillionHip };
		model.driveScale = Mathf.Max(120f, cityBikeAsset.mass) / 1450f;
		model.speedScale = 1f;
		model.aero = 0.3f;
		float num2 = Mathf.Min(cityBikeAsset.width, 0.62f);
		float num3 = num * 0.75f;
		float num4 = cityBikeAsset.riderHip.y - 0.08f;
		float z = (cityBikeAsset.frontAxleZ + cityBikeAsset.rearAxleZ) * 0.5f;
		model.lowerBox = new Bounds(new Vector3(0f, (num3 + num4) * 0.5f, z), new Vector3(num2 * 0.8f, Mathf.Max(0.2f, num4 - num3), Mathf.Max(1f, cityBikeAsset.length - 0.15f)));
		float num5 = cityBikeAsset.riderHip.z + 0.22f;
		float num6 = cityBikeAsset.frontAxleZ + num * 0.55f;
		float num7 = Mathf.Max(num4 + 0.25f, cityBikeAsset.height * 0.9f);
		model.cabinBox = new Bounds(new Vector3(0f, (num4 + num7) * 0.5f, (num5 + num6) * 0.5f), new Vector3(num2 * 0.75f, num7 - num4, Mathf.Max(0.3f, num6 - num5)));
		model.shadow = BikeShadow(model);
		model.lightPool = BikePool(model);
		return model;
	}

	private static Mesh BikeShadow(Model m)
	{
		MB mB = new MB();
		float num = m.width * 0.5f + 0.2f;
		float z = m.rearAxleZ - m.wheelRadius - 0.2f;
		float z2 = m.frontAxleZ + m.wheelRadius + 0.2f;
		float y = 0.018f;
		int a = mB.Add(new Vector3(0f - num, y, z), new Vector2(0f, 0f));
		int b = mB.Add(new Vector3(num, y, z), new Vector2(1f, 0f));
		int c = mB.Add(new Vector3(num, y, z2), new Vector2(1f, 1f));
		int d = mB.Add(new Vector3(0f - num, y, z2), new Vector2(0f, 1f));
		mB.Quad(Slot.Under, a, b, c, d);
		Slot[] slots;
		Mesh mesh = mB.ToMesh("CarShadow_Motorcycle", out slots, recalcNormals: false);
		mesh.normals = new Vector3[4]
		{
			Vector3.up,
			Vector3.up,
			Vector3.up,
			Vector3.up
		};
		return mesh;
	}

	private static Mesh BikePool(Model m)
	{
		MB mB = new MB();
		float num = m.frontAxleZ + m.wheelRadius + 0.1f;
		float z = num + 0.2f;
		float z2 = num + 10f;
		float y = 0.025f;
		int a = mB.Add(new Vector3(-0.5f, y, z), new Vector2(0f, 0.22f));
		int b = mB.Add(new Vector3(0.5f, y, z), new Vector2(1f, 0.22f));
		int c = mB.Add(new Vector3(2.6f, y, z2), new Vector2(1f, 1f));
		int d = mB.Add(new Vector3(-2.6f, y, z2), new Vector2(0f, 1f));
		mB.Quad(Slot.Head, a, b, c, d);
		Slot[] slots;
		Mesh mesh = mB.ToMesh("CarLightPool_Motorcycle", out slots, recalcNormals: false);
		mesh.normals = new Vector3[4]
		{
			Vector3.up,
			Vector3.up,
			Vector3.up,
			Vector3.up
		};
		return mesh;
	}

	public static Model GetFilm(Kind kind)
	{
		if (kind == Kind.Motorcycle)
		{
			return Get(kind);
		}
		if (FilmCache.TryGetValue(kind, out var value) && value != null && value.body != null && value.wheel != null)
		{
			return value;
		}
		value = BuildModel(kind, film: true);
		FilmCache[kind] = value;
		return value;
	}

	private static float HoleFrontZ(Spec s)
	{
		return DashRearZ(s) + 0.22f;
	}

	private static float HoleRearZ(Spec s)
	{
		if (!HasRearSeats(s))
		{
			return EyeZ(s) + 0.18f - 0.45f;
		}
		return RearSeatZ(s) - 0.42f;
	}

	private static float ShelfFrontZ(Spec s)
	{
		if (!HasRearSeats(s))
		{
			return HoleRearZ(s);
		}
		return HoleRearZ(s) + 0.12f;
	}

	private static bool InHole(Spec s, float z, float u)
	{
		if (u > 0.41f && u < 0.59000003f && z < HoleFrontZ(s))
		{
			return z > HoleRearZ(s);
		}
		return false;
	}

	private static float FloorBase(Spec s)
	{
		return s.yBottom + 0.06f;
	}

	private static float FloorAt(Spec s, float z)
	{
		float num = FloorBase(s);
		float num2 = HoleFrontZ(s);
		float num3 = num2 - 0.3f;
		if (!(z > num3))
		{
			return num;
		}
		return Mathf.Lerp(num, num + 0.22f, Mathf.InverseLerp(num3, num2, z));
	}

	private static float DoorX(Spec s, float z)
	{
		return TubTopHalf(s, z) * 0.985f - 0.055f;
	}

	private static float ArchTop(Spec s, float z)
	{
		return BottomY(s, z) + 0.06f;
	}

	private static float WheelhouseX(Spec s)
	{
		return s.WheelX - s.tireW * 0.5f - 0.04f;
	}

	private static void AddSlices(List<float> z, params float[] extra)
	{
		z.AddRange(extra);
		z.Sort((float a, float c) => c.CompareTo(a));
		for (int num = z.Count - 1; num > 0; num--)
		{
			if (z[num - 1] - z[num] < 0.0015f)
			{
				z.RemoveAt(num);
			}
		}
	}

	private static void Face(MB b, Slot slot, Vector3 a, Vector3 c1, Vector3 c2, Vector3 d, Vector3 facing)
	{
		if (Vector3.Dot(Vector3.Cross(c1 - a, d - a), facing) <= 0f)
		{
			b.FlatQuad(slot, a, c1, c2, d);
		}
		else
		{
			b.FlatQuad(slot, a, d, c2, c1);
		}
	}

	private static void FilmInterior(MB b, Spec s)
	{
		float yBelt = s.yBelt;
		float y = yBelt + 0.028f;
		float y2 = yBelt + 0.006f;
		float num = HoleFrontZ(s);
		float num2 = HoleRearZ(s);
		float num3 = yBelt - 0.42f;
		float num4 = EyeZ(s) + 0.18f;
		float num5 = DashRearZ(s);
		float num6 = FloorBase(s);
		float num7 = WheelhouseX(s);
		for (int i = 0; i < 36; i++)
		{
			float z = Mathf.Lerp(num, num2, (float)i / 36f);
			float z2 = Mathf.Lerp(num, num2, (float)(i + 1) / 36f);
			float num8 = FloorAt(s, z);
			float num9 = FloorAt(s, z2);
			float num10 = DoorX(s, z);
			float num11 = DoorX(s, z2);
			float num12 = ArchTop(s, z);
			float b2 = ArchTop(s, z2);
			bool flag = Mathf.Max(num12, b2) > num6 + 0.01f;
			float num13 = (flag ? Mathf.Min(num7, num10) : num10);
			float num14 = (flag ? Mathf.Min(num7, num11) : num11);
			Face(b, Slot.Under, new Vector3(0f - num13, num8, z), new Vector3(0f - num14, num9, z2), new Vector3(num14, num9, z2), new Vector3(num13, num8, z), Vector3.up);
			for (int j = -1; j <= 1; j += 2)
			{
				Vector3 vector = Vector3.right * -j;
				float y3 = (flag ? Mathf.Max(num8, num12) : num8);
				float y4 = (flag ? Mathf.Max(num9, b2) : num9);
				Face(b, Slot.Cabin, new Vector3((float)j * num10, y3, z), new Vector3((float)j * num11, y4, z2), new Vector3((float)j * num11, y2, z2), new Vector3((float)j * num10, y2, z), vector);
				float num15 = TubTopHalf(s, z) * 0.985f;
				float num16 = TubTopHalf(s, z2) * 0.985f;
				Face(b, Slot.Trim, new Vector3((float)j * num10, y2, z), new Vector3((float)j * num11, y2, z2), new Vector3((float)j * num16, y2, z2), new Vector3((float)j * num15, y2, z), Vector3.up);
				if (flag && num13 < num10 - 0.005f)
				{
					float y5 = Mathf.Max(num8, num12);
					float y6 = Mathf.Max(num9, b2);
					Face(b, Slot.Under, new Vector3((float)j * num13, num8, z), new Vector3((float)j * num14, num9, z2), new Vector3((float)j * num14, y6, z2), new Vector3((float)j * num13, y5, z), vector);
					Face(b, Slot.Under, new Vector3((float)j * num13, y5, z), new Vector3((float)j * num14, y6, z2), new Vector3((float)j * num11, y6, z2), new Vector3((float)j * num10, y5, z), Vector3.up);
					Face(b, Slot.Under, new Vector3((float)j * num10, s.yBottom, z), new Vector3((float)j * num11, s.yBottom, z2), new Vector3((float)j * num11, y6, z2), new Vector3((float)j * num10, y5, z), -vector);
				}
			}
		}
		float num17 = DoorX(s, num);
		float num18 = DoorX(s, num2);
		Face(b, Slot.Cabin, new Vector3(0f - num17, FloorAt(s, num), num), new Vector3(num17, FloorAt(s, num), num), new Vector3(num17, y, num), new Vector3(0f - num17, y, num), Vector3.back);
		Face(b, Slot.Cabin, new Vector3(0f - num18, num6, num2), new Vector3(num18, num6, num2), new Vector3(num18, y, num2), new Vector3(0f - num18, y, num2), Vector3.forward);
		float num19 = DoorX(s, num5);
		float num20 = yBelt - 0.3f;
		b.Box(Slot.Cabin, new Vector3(0f, (num20 + yBelt + 0.012f) * 0.5f, (num5 + num) * 0.5f), new Vector3(num19 * 2f, yBelt + 0.012f - num20, num - num5));
		b.Box(Slot.Cabin, new Vector3(-0.36f, yBelt - 0.21f, num5 - 0.025f), new Vector3(0.44f, 0.15f, 0.06f), Quaternion.Euler(-12f, 0f, 0f));
		b.Box(Slot.Trim, new Vector3(0.4f, yBelt - 0.12f, num5 - 0.004f), new Vector3(0.4f, 0.15f, 0.01f));
		b.Box(Slot.Chrome, new Vector3(0.4f, yBelt - 0.06f, num5 - 0.012f), new Vector3(0.09f, 0.012f, 0.012f));
		float[] array = new float[4] { -0.64f, -0.1f, 0.1f, 0.64f };
		foreach (float x in array)
		{
			b.Box(Slot.Trim, new Vector3(x, yBelt + 0.055f, num5 - 0.003f), new Vector3(0.13f, 0.045f, 0.008f));
		}
		b.Box(Slot.Cabin, new Vector3(0f, yBelt - 0.12f, num5 - 0.045f), new Vector3(0.27f, 0.27f, 0.1f));
		b.Box(Slot.Screen, new Vector3(0f, yBelt - 0.05f, num5 - 0.097f), new Vector3(0.17f, 0.05f, 0.004f));
		for (int l = -1; l <= 1; l += 2)
		{
			b.Box(Slot.Chrome, new Vector3((float)l * 0.085f, yBelt - 0.14f, num5 - 0.1f), new Vector3(0.045f, 0.045f, 0.02f));
		}
		b.Box(Slot.Trim, new Vector3(0f, yBelt - 0.21f, num5 - 0.096f), new Vector3(0.2f, 0.04f, 0.006f));
		float num21 = num - 0.12f;
		float num22 = Mathf.Atan2(0.22f, 0.3f) * 57.29578f;
		b.Box(Slot.Chrome, new Vector3(-0.27f, FloorAt(s, num21) + 0.07f, num21 - 0.03f), new Vector3(0.05f, 0.12f, 0.012f), Quaternion.Euler(90f - num22 - 20f, 0f, 0f));
		b.Box(Slot.Trim, new Vector3(-0.43f, FloorAt(s, num21) + 0.12f, num21 - 0.09f), new Vector3(0.09f, 0.07f, 0.014f), Quaternion.Euler(90f - num22 - 30f, 0f, 0f));
		float num23 = num5 - 0.05f;
		float num24 = num4 - 0.24f;
		float num25 = yBelt - 0.2f;
		b.Box(Slot.Under, new Vector3(0f, num6 + 0.07f, (num - 0.2f + num2 + 0.3f) * 0.5f), new Vector3(0.28f, 0.14f, num - 0.2f - num2 - 0.3f));
		b.Box(Slot.Cabin, new Vector3(0f, (num6 + num25) * 0.5f, (num23 + num24) * 0.5f), new Vector3(0.21f, num25 - num6, num23 - num24));
		b.Box(Slot.Seat, new Vector3(0f, num25 + 0.035f, num24 + 0.17f), new Vector3(0.23f, 0.07f, 0.34f));
		float num26 = (num23 + num24 + 0.34f) * 0.5f + 0.06f;
		b.Box(Slot.Trim, new Vector3(0f, num25 + 0.02f, num26), new Vector3(0.1f, 0.04f, 0.13f));
		b.Box(Slot.Chrome, new Vector3(0f, num25 + 0.08f, num26), new Vector3(0.022f, 0.1f, 0.022f), Quaternion.Euler(-10f, 0f, 0f));
		b.Box(Slot.Trim, new Vector3(0f, num25 + 0.14f, num26 + 0.01f), new Vector3(0.045f, 0.04f, 0.055f));
		for (int m = 0; m < 2; m++)
		{
			b.Box(Slot.Trim, new Vector3(0f, num25 + 0.002f, num26 - 0.12f - (float)m * 0.085f), new Vector3(0.075f, 0.006f, 0.075f));
		}
		array = new float[2] { -0.36f, 0.36f };
		foreach (float num27 in array)
		{
			b.Box(Slot.Seat, new Vector3(num27, num3 - 0.135f, num4 + 0.12f), new Vector3(0.46f, 0.13f, 0.52f), Quaternion.Euler(-5f, 0f, 0f));
			for (int n = -1; n <= 1; n += 2)
			{
				b.Box(Slot.Seat, new Vector3(num27 + (float)n * 0.235f, num3 - 0.11f, num4 + 0.1f), new Vector3(0.07f, 0.14f, 0.5f), Quaternion.Euler(-5f, 0f, 0f));
			}
			b.Box(Slot.Seat, new Vector3(num27, num3 - 0.05f, num4 - 0.16f), new Vector3(0.5f, 0.13f, 0.12f), Quaternion.Euler(-18f, 0f, 0f));
			float num28 = num3 - 0.2f;
			b.Box(Slot.Trim, new Vector3(num27, (num6 + num28) * 0.5f, num4 + 0.1f), new Vector3(0.36f, num28 - num6, 0.42f));
			float x2 = num27 - Mathf.Sign(num27) * 0.29f;
			b.Box(Slot.Trim, new Vector3(x2, num3 - 0.06f, num4 - 0.1f), new Vector3(0.03f, 0.13f, 0.035f), Quaternion.Euler(-20f, 0f, 0f));
			b.Box(Slot.Chrome, new Vector3(x2, num3 + 0.01f, num4 - 0.125f), new Vector3(0.034f, 0.035f, 0.04f), Quaternion.Euler(-20f, 0f, 0f));
		}
		if (HasRearSeats(s))
		{
			float num29 = RearSeatZ(s);
			float num30 = num3 + 0.02f;
			float num31 = Mathf.Min(DoorX(s, num29), num7) - 0.03f;
			b.Box(Slot.Seat, new Vector3(0f, num30 - 0.135f, num29 + 0.12f), new Vector3(num31 * 2f, 0.13f, 0.52f), Quaternion.Euler(-5f, 0f, 0f));
			b.Box(Slot.Seat, new Vector3(0f, num30 - 0.05f, num29 - 0.16f), new Vector3(num31 * 2f, 0.13f, 0.12f), Quaternion.Euler(-22f, 0f, 0f));
			float num32 = num29 + 0.37f;
			float num33 = num30 - 0.2f;
			float num34 = FloorAt(s, num32);
			b.Box(Slot.Seat, new Vector3(0f, (num34 + num33) * 0.5f, num32 - 0.02f), new Vector3(num31 * 2f - 0.04f, num33 - num34, 0.05f));
			b.Box(Slot.Trim, new Vector3(0f, num30 - 0.068f, num29 + 0.12f), new Vector3(0.012f, 0.006f, 0.48f), Quaternion.Euler(-5f, 0f, 0f));
		}
		float bPillarZ = s.bPillarZ;
		List<(float, float)> list = new List<(float, float)>();
		if (s.fourDoors && HasRearSeats(s))
		{
			list.Add((num - 0.05f, bPillarZ + 0.05f));
			list.Add((bPillarZ - 0.05f, Mathf.Max(num2 + 0.15f, s.RearAxle + s.ArchR + 0.08f)));
		}
		else
		{
			list.Add((num - 0.05f, Mathf.Max(num2 + 0.15f, bPillarZ - 0.1f)));
		}
		for (int num35 = -1; num35 <= 1; num35 += 2)
		{
			for (int num36 = 0; num36 < list.Count; num36++)
			{
				var (num37, num38) = list[num36];
				if (!(num37 - num38 < 0.25f))
				{
					float num39 = (num37 + num38) * 0.5f;
					float num40 = num37 - num38;
					float num41 = (float)num35 * DoorX(s, num39);
					b.Box(Slot.Seat, new Vector3(num41 - (float)num35 * 0.045f, yBelt - 0.25f, num39 - num40 * 0.05f), new Vector3(0.09f, 0.05f, num40 * 0.6f));
					b.Box(Slot.Cabin, new Vector3(num41 - (float)num35 * 0.03f, yBelt - 0.29f, num39 - num40 * 0.05f), new Vector3(0.06f, 0.06f, num40 * 0.6f));
					b.Box(Slot.Seat, new Vector3(num41 - (float)num35 * 0.006f, yBelt - 0.08f, num39), new Vector3(0.012f, 0.13f, num40 * 0.78f));
					b.Box(Slot.Chrome, new Vector3(num41 - (float)num35 * 0.022f, yBelt - 0.09f, num37 - num40 * 0.22f), new Vector3(0.02f, 0.028f, 0.11f));
					b.Box(Slot.Trim, new Vector3(num41 - (float)num35 * 0.008f, FloorAt(s, num39) + 0.17f, num37 - ((num36 == 0) ? 0.32f : 0.15f)), new Vector3(0.014f, 0.15f, 0.2f));
					b.Box(Slot.Trim, new Vector3(num41 - (float)num35 * 0.07f, yBelt - 0.221f, num37 - num40 * 0.3f), new Vector3(0.05f, 0.008f, 0.1f));
				}
			}
			Vector3 a = Cabin(s, bPillarZ - 0.065f, 0f);
			Vector3 vector2 = Cabin(s, bPillarZ - 0.065f, 0.2f);
			a.y = yBelt - 0.05f;
			a.x = (float)num35 * (Mathf.Abs(a.x) - 0.04f);
			vector2.x = (float)num35 * (Mathf.Abs(vector2.x) - 0.03f);
			Strut(b, Slot.Trim, a, vector2, 0.048f, 0.012f);
			b.Box(Slot.Chrome, vector2 + Vector3.down * 0.02f + Vector3.right * -num35 * 0.006f, new Vector3(0.022f, 0.045f, 0.055f));
			float z3 = (s.zWT + bPillarZ) * 0.5f;
			Vector3 vector3 = Cabin(s, z3, 0.23f);
			b.Box(Slot.Cabin, new Vector3((float)num35 * (Mathf.Abs(vector3.x) - 0.05f), vector3.y - 0.06f, z3), new Vector3(0.025f, 0.03f, 0.2f));
		}
		float z4 = s.zWT - 0.13f;
		for (int num42 = -1; num42 <= 1; num42 += 2)
		{
			b.Box(Slot.Cabin, new Vector3((float)num42 * 0.36f, RoofY(s, z4) - 0.055f, z4), new Vector3(0.4f, 0.02f, 0.17f), Quaternion.Euler(-6f, 0f, 0f));
		}
		FilmPillars(b, s);
	}

	private static void Strut(MB b, Slot slot, Vector3 a, Vector3 c, float w, float d)
	{
		Vector3 vector = c - a;
		Quaternion rot = Quaternion.FromToRotation(Vector3.up, vector.normalized);
		b.Box(slot, (a + c) * 0.5f, new Vector3(d, vector.magnitude, w), rot);
	}

	private static void FilmPillars(MB b, Spec s)
	{
		List<float> list = CabinSlices(s, 48);
		List<float> list2 = FullRing(CabHi, closed: false);
		for (int i = 0; i < list.Count - 1; i++)
		{
			for (int j = 0; j < list2.Count - 1; j++)
			{
				float z = (list[i] + list[i + 1]) * 0.5f;
				float u = (list2[j] + list2[j + 1]) * 0.5f;
				Slot slot = CabinSlot(s, z, u);
				if (slot != Slot.Glass && slot != Slot.Roof)
				{
					Vector3 vector = new Vector3(0f, s.yBelt + 0.2f, z);
					Vector3 vector2 = In(list[i], list2[j]);
					Vector3 c = In(list[i], list2[j + 1]);
					Vector3 vector3 = In(list[i + 1], list2[j + 1]);
					Vector3 d = In(list[i + 1], list2[j]);
					Face(b, Slot.Cabin, vector2, c, vector3, d, vector - (vector2 + vector3) * 0.5f);
				}
			}
		}
		Vector3 In(float z2, float u2)
		{
			Vector3 vector4 = Cabin(s, z2, u2);
			Vector3 vector5 = new Vector3(0f, s.yBelt + 0.2f, z2);
			return vector4 + (vector5 - vector4).normalized * 0.014f;
		}
	}

	public static Material[] SlotMaterials(Material paint, Material roof, bool lightsOn, bool darkRims)
	{
		CityRuntimeMaterials.Ensure();
		Material[] array = new Material[19];
		array[0] = paint;
		array[1] = ((roof != null) ? roof : paint);
		array[2] = CityRuntimeMaterials.Glass;
		array[3] = CityRuntimeMaterials.TrimBlack;
		array[4] = CityRuntimeMaterials.Chrome;
		array[5] = CityRuntimeMaterials.Grille;
		array[6] = CityRuntimeMaterials.Underbody;
		array[7] = (lightsOn ? CityRuntimeMaterials.HeadlightOn : CityRuntimeMaterials.HeadlightOff);
		array[8] = (lightsOn ? CityRuntimeMaterials.TailOn : CityRuntimeMaterials.TailOff);
		array[9] = CityRuntimeMaterials.Plate;
		array[10] = CityRuntimeMaterials.Indicator;
		array[11] = CityRuntimeMaterials.TaxiSign;
		array[12] = CityRuntimeMaterials.Tire;
		array[13] = (darkRims ? CityRuntimeMaterials.RimDark : CityRuntimeMaterials.Rim);
		array[14] = CityRuntimeMaterials.BrakeDisc;
		array[15] = CityRuntimeMaterials.RimDark;
		array[2] = CityRuntimeMaterials.GlassClear;
		array[16] = CityRuntimeMaterials.CabinPlastic;
		array[17] = CityRuntimeMaterials.SeatFabric;
		array[18] = CityRuntimeMaterials.DashScreen;
		return array;
	}

	public static Model Get(Kind kind)
	{
		if (Cache.TryGetValue(kind, out var value) && value != null && value.body != null && value.wheel != null)
		{
			return value;
		}
		value = BuildModel(kind);
		Cache[kind] = value;
		return value;
	}

	private static Spec SpecFor(Kind k)
	{
		Spec spec;
		switch (k)
		{
		case Kind.Hatchback:
			spec = new Spec
			{
				L = 4.3f,
				W = 1.79f,
				R = 0.32f,
				tireW = 0.215f,
				WB = 2.64f,
				OF = 0.86f,
				yBottom = 0.16f,
				yBelt = 0.96f,
				yHoodF = 0.74f,
				yTailTop = 0.98f,
				yRoof = 1.49f,
				mass = 1250f
			};
			spec.zCowl = spec.zNose - 1.2f;
			spec.zWT = spec.zCowl - 0.78f;
			spec.zRE = spec.zTail + 0.42f;
			spec.zDeck = spec.zTail + 0.07f;
			spec.sideGlassRearZ = spec.zTail + 0.62f;
			spec.tailCornerR = 0.2f;
			spec.tailLen = 0.08f;
			spec.tailDrop = 0.04f;
			break;
		case Kind.Suv:
			spec = new Spec
			{
				L = 4.78f,
				W = 1.93f,
				R = 0.38f,
				tireW = 0.25f,
				WB = 2.84f,
				OF = 0.92f,
				yBottom = 0.24f,
				yBelt = 1.1f,
				yHoodF = 0.94f,
				yTailTop = 1.12f,
				yRoof = 1.74f,
				tumble = 0.8f,
				cladding = true,
				roofRails = true,
				mass = 1950f,
				shoulderR = 0.08f,
				archGap = 0.08f
			};
			spec.zCowl = spec.zNose - 1.3f;
			spec.zWT = spec.zCowl - 0.7f;
			spec.zRE = spec.zTail + 0.3f;
			spec.zDeck = spec.zTail + 0.05f;
			spec.sideGlassRearZ = spec.zTail + 0.5f;
			spec.tailCornerR = 0.22f;
			spec.tailLen = 0.08f;
			spec.tailDrop = 0.04f;
			break;
		case Kind.Pickup:
			spec = new Spec
			{
				L = 5.35f,
				W = 1.99f,
				R = 0.39f,
				tireW = 0.26f,
				WB = 3.45f,
				OF = 0.98f,
				yBottom = 0.28f,
				yBelt = 1.12f,
				yHoodF = 1.02f,
				yTailTop = 1.12f,
				yRoof = 1.86f,
				tumble = 0.82f,
				cladding = true,
				bed = true,
				mass = 2150f,
				cornerR = 0.24f,
				tailCornerR = 0.1f,
				archGap = 0.09f
			};
			spec.zCowl = spec.zNose - 1.45f;
			spec.zWT = spec.zCowl - 0.62f;
			spec.zRE = spec.zWT - 1.15f;
			spec.zDeck = spec.zRE - 0.1f;
			spec.sideGlassRearZ = spec.zRE + 0.08f;
			spec.tailLen = 0.05f;
			spec.tailDrop = 0.02f;
			spec.noseDrop = 0.07f;
			break;
		case Kind.Van:
			spec = new Spec
			{
				L = 5.2f,
				W = 2f,
				R = 0.36f,
				tireW = 0.235f,
				WB = 3.2f,
				OF = 0.88f,
				yBottom = 0.22f,
				yBelt = 1.12f,
				yHoodF = 0.98f,
				yTailTop = 1.14f,
				yRoof = 2.08f,
				tumble = 0.93f,
				cargo = true,
				mass = 2250f,
				shoulderR = 0.05f,
				cornerR = 0.26f,
				tailCornerR = 0.12f
			};
			spec.zCowl = spec.zNose - 0.98f;
			spec.zWT = spec.zCowl - 0.78f;
			spec.zRE = spec.zTail + 0.12f;
			spec.zDeck = spec.zTail + 0.02f;
			spec.sideGlassRearZ = spec.zWT - 0.55f;
			spec.tailLen = 0.04f;
			spec.tailDrop = 0.02f;
			break;
		case Kind.Coupe:
			spec = new Spec
			{
				L = 4.55f,
				W = 1.9f,
				R = 0.345f,
				tireW = 0.255f,
				WB = 2.62f,
				OF = 1f,
				rimScale = 0.72f,
				yBottom = 0.12f,
				yBelt = 0.86f,
				yHoodF = 0.66f,
				yTailTop = 0.87f,
				yRoof = 1.28f,
				tumble = 0.7f,
				fourDoors = false,
				mass = 1420f,
				archGap = 0.05f,
				cornerR = 0.36f,
				noseDrop = 0.09f
			};
			spec.zCowl = spec.zNose - 1.58f;
			spec.zWT = spec.zCowl - 0.95f;
			spec.zRE = spec.zWT - 0.6f;
			spec.zDeck = spec.zRE - 0.95f;
			spec.sideGlassRearZ = spec.zRE - 0.12f;
			break;
		default:
			spec = new Spec
			{
				L = 4.78f,
				W = 1.84f,
				R = 0.335f,
				tireW = 0.225f,
				WB = 2.82f,
				OF = 0.93f,
				yBottom = 0.16f,
				yBelt = 0.95f,
				yHoodF = 0.72f,
				yTailTop = 0.93f,
				yRoof = 1.45f,
				mass = 1480f
			};
			spec.zCowl = spec.zNose - 1.42f;
			spec.zWT = spec.zCowl - 0.82f;
			spec.zRE = spec.zWT - 1.22f;
			spec.zDeck = spec.zRE - 0.58f;
			spec.sideGlassRearZ = spec.zRE + 0.12f;
			spec.taxiSign = k == Kind.Taxi;
			break;
		}
		spec.kind = k;
		spec.bPillarZ = (spec.fourDoors ? Mathf.Lerp(spec.zWT, spec.zRE, 0.42f) : Mathf.Lerp(spec.zWT, spec.zRE, 0.85f));
		if (spec.cargo)
		{
			spec.bPillarZ = spec.zWT - 0.6f;
		}
		return spec;
	}

	private static float TopY(Spec s, float z)
	{
		float num = ((z >= s.zCowl) ? Mathf.Lerp(s.yBelt, s.yHoodF, Mathf.Pow(Mathf.Clamp01((z - s.zCowl) / (s.zNose - s.zCowl)), 1.5f)) : ((!(z >= s.zDeck)) ? Mathf.Lerp(s.yBelt, s.yTailTop, Mathf.Pow(Mathf.Clamp01((s.zDeck - z) / (s.zDeck - s.zTail)), 1.3f)) : s.yBelt));
		float num2 = z - (s.zNose - s.noseLen);
		if (num2 > 0f)
		{
			float num3 = Mathf.Clamp01(num2 / s.noseLen);
			num -= s.noseDrop * (1f - Mathf.Sqrt(1f - num3 * num3));
		}
		float num4 = s.zTail + s.tailLen - z;
		if (num4 > 0f)
		{
			float num5 = Mathf.Clamp01(num4 / s.tailLen);
			num -= s.tailDrop * (1f - Mathf.Sqrt(1f - num5 * num5));
		}
		return num;
	}

	private static float BottomY(Spec s, float z)
	{
		float yBottom = s.yBottom;
		float num = Mathf.InverseLerp(s.zNose - 0.55f, s.zNose, z);
		float num2 = Mathf.InverseLerp(s.zTail + 0.5f, s.zTail, z);
		yBottom += 0.1f * num * num + 0.12f * num2 * num2;
		float archR = s.ArchR;
		float[] array = new float[2] { s.FrontAxle, s.RearAxle };
		foreach (float num3 in array)
		{
			float num4 = z - num3;
			if (Mathf.Abs(num4) < archR)
			{
				yBottom = Mathf.Max(yBottom, s.R + Mathf.Sqrt(archR * archR - num4 * num4));
			}
		}
		return yBottom;
	}

	private static float HalfW(Spec s, float z)
	{
		float num = s.W * 0.5f;
		float num2 = z - (s.zNose - s.cornerR);
		if (num2 > 0f)
		{
			float num3 = Mathf.Clamp01(num2 / s.cornerR);
			num -= s.cornerR * (1f - Mathf.Sqrt(Mathf.Max(0f, 1f - num3 * num3)));
		}
		float num4 = s.zTail + s.tailCornerR - z;
		if (num4 > 0f)
		{
			float num5 = Mathf.Clamp01(num4 / s.tailCornerR);
			num -= s.tailCornerR * (1f - Mathf.Sqrt(Mathf.Max(0f, 1f - num5 * num5)));
		}
		return num;
	}

	private static float SideX(Spec s, float hw, float yn)
	{
		return hw - s.tuck * Mathf.Pow(1f - Mathf.Clamp01(yn), 3f) - s.tumbleIn * Mathf.Pow(Mathf.Clamp01(yn), 2f);
	}

	private static Vector3 Tub(Spec s, float z, float u)
	{
		u = Mathf.Repeat(u, 1f);
		bool num = u > 0.5f;
		if (num)
		{
			u = 1f - u;
		}
		float num2 = BottomY(s, z);
		float num3 = TopY(s, z);
		float hw = HalfW(s, z);
		float num4 = Mathf.Max(0.02f, num3 - num2);
		float num5 = Mathf.Min(s.bottomR, num4 * 0.3f);
		float num6 = Mathf.Min(s.shoulderR, num4 * 0.4f);
		float num7 = SideX(s, hw, num5 / num4);
		float num8 = SideX(s, hw, 1f - num6 / num4);
		float num9;
		float num10;
		if (u <= 0.07f)
		{
			float t = u / 0.07f;
			num9 = Mathf.Lerp(0f, num7 - num5, t);
			num10 = num2;
		}
		else if (u <= 0.13f)
		{
			float f = Mathf.Lerp(-90f, 0f, (u - 0.07f) / 0.059999995f) * (MathF.PI / 180f);
			num9 = num7 - num5 + num5 * Mathf.Cos(f);
			num10 = num2 + num5 + num5 * Mathf.Sin(f);
		}
		else if (u <= 0.33f)
		{
			float t2 = (u - 0.13f) / 0.20000002f;
			num10 = Mathf.Lerp(num2 + num5, num3 - num6, t2);
			num9 = SideX(s, hw, (num10 - num2) / num4);
		}
		else if (u <= 0.41f)
		{
			float f2 = Mathf.Lerp(0f, 90f, (u - 0.33f) / 0.07999998f) * (MathF.PI / 180f);
			num9 = num8 - num6 + num6 * Mathf.Cos(f2);
			num10 = num3 - num6 + num6 * Mathf.Sin(f2);
		}
		else
		{
			float num11 = (u - 0.41f) / 0.09f;
			num9 = Mathf.Lerp(num8 - num6, 0f, num11);
			num10 = num3 + 0.025f * Mathf.Clamp01(num4 / 0.3f) * (1f - (1f - num11) * (1f - num11));
		}
		return new Vector3(num ? (0f - num9) : num9, num10, z);
	}

	private static float TubTopHalf(Spec s, float z)
	{
		float num = BottomY(s, z);
		float num2 = TopY(s, z);
		float hw = HalfW(s, z);
		float num3 = Mathf.Max(0.02f, num2 - num);
		float num4 = Mathf.Min(s.shoulderR, num3 * 0.4f);
		return SideX(s, hw, 1f - num4 / num3) - num4;
	}

	private static float SmoothMin(float a, float b, float k)
	{
		float num = Mathf.Max(k - Mathf.Abs(a - b), 0f) / k;
		return Mathf.Min(a, b) - num * num * k * 0.25f;
	}

	private static float RoofY(Spec s, float z)
	{
		float num = s.yRoof - s.yBelt;
		float a = s.yBelt + num * (s.zCowl - z) / Mathf.Max(0.01f, s.zCowl - s.zWT);
		float b = s.yBelt + num * (z - s.zDeck) / Mathf.Max(0.01f, s.zRE - s.zDeck);
		float num2 = (s.zWT + s.zRE) * 0.5f;
		float num3 = Mathf.Max(0.1f, (s.zWT - s.zRE) * 0.5f + 0.4f);
		return Mathf.Max(SmoothMin(b: s.yRoof + 0.025f * (1f - Mathf.Clamp01(Mathf.Pow((z - num2) / num3, 2f))), a: SmoothMin(a, b, 0.08f), k: 0.1f), TopY(s, z));
	}

	private static Vector3 Cabin(Spec s, float z, float u)
	{
		bool num = u > 0.5f;
		if (num)
		{
			u = 1f - u;
		}
		float num2 = TopY(s, z) - 0.006f;
		float num3 = Mathf.Max(RoofY(s, z), num2 + 0.002f);
		float num4 = num3 - num2;
		float a = TubTopHalf(s, z) * 0.985f;
		float num5 = Mathf.Min(a, s.W * 0.5f * s.tumble);
		float num6 = Mathf.Min(0.11f, num4 * 0.45f);
		float y;
		float num8;
		if (u <= 0.22f)
		{
			float num7 = u / 0.22f;
			y = Mathf.Lerp(num2, num3 - num6, num7);
			num8 = Mathf.Lerp(a, num5, num7) + 0.012f * Mathf.Sin(num7 * MathF.PI) * Mathf.Clamp01(num4 / 0.3f);
		}
		else if (u <= 0.3f)
		{
			float f = Mathf.Lerp(0f, 90f, (u - 0.22f) / 0.08000001f) * (MathF.PI / 180f);
			num8 = num5 - num6 + num6 * Mathf.Cos(f);
			y = num3 - num6 + num6 * Mathf.Sin(f);
		}
		else
		{
			float num9 = (u - 0.3f) / 0.19999999f;
			num8 = Mathf.Lerp(num5 - num6, 0f, num9);
			y = num3 + 0.02f * Mathf.Clamp01(num4 / 0.3f) * (1f - (1f - num9) * (1f - num9));
		}
		return new Vector3(num ? (0f - num8) : num8, y, z);
	}

	private static Model BuildModel(Kind kind, bool film = false)
	{
		if (kind == Kind.Motorcycle)
		{
			Model model = BuildBike();
			if (model != null)
			{
				return model;
			}
			kind = Kind.Coupe;
		}
		Spec spec = SpecFor(kind);
		Model model2 = new Model
		{
			kind = kind,
			length = spec.L,
			width = spec.W,
			height = spec.yRoof,
			wheelRadius = spec.R,
			wheelBase = spec.WB,
			frontAxleZ = spec.FrontAxle,
			rearAxleZ = spec.RearAxle,
			wheelX = spec.WheelX,
			belt = spec.yBelt,
			bottom = spec.yBottom,
			mass = spec.mass
		};
		float num = Mathf.Max(spec.yBottom + 0.14f, spec.R * 0.95f);
		model2.lowerBox = new Bounds(new Vector3(0f, (num + spec.yBelt) * 0.5f, 0f), new Vector3(spec.W, spec.yBelt - num, spec.L - 0.04f));
		float num2 = spec.zCowl - 0.15f;
		float num3 = (spec.bed ? spec.zDeck : (spec.zDeck + 0.1f));
		model2.cabinBox = new Bounds(new Vector3(0f, (spec.yBelt + spec.yRoof) * 0.5f - 0.02f, (num2 + num3) * 0.5f), new Vector3(spec.W * spec.tumble * 1.05f, spec.yRoof - spec.yBelt, num2 - num3));
		model2.driverEye = new Vector3(-0.36f, spec.yBelt + 0.26f, Mathf.Lerp(spec.zWT, spec.bPillarZ, 0.85f));
		Layout(spec, model2);
		model2.body = BuildBody(spec, hi: true, out model2.bodySlots, film);
		model2.steeringWheel = BuildSteeringWheel(model2.steeringRadius, out model2.steeringSlots);
		model2.lod = BuildBody(spec, hi: false, out model2.lodSlots);
		model2.wheel = BuildWheel(spec, out model2.wheelSlots);
		model2.shadow = BuildShadow(spec);
		model2.lightPool = BuildPool(spec);
		BuildDoor(spec, model2);
		return model2;
	}

	private static void BuildDoor(Spec s, Model m)
	{
		float num = s.zCowl - 0.05f;
		float bPillarZ = s.bPillarZ;
		Vector3 vector = (m.doorHinge = new Vector3(Tub(s, num, 0.77f).x, (s.yBottom + s.yBelt) * 0.5f, num));
		m.doorLength = num - bPillarZ;
		Vector3 vector2 = Tub(s, s.bPillarZ + 0.165f, 0.6885f);
		m.doorHandle = vector2 + Vector3.left * 0.03f;
		MB b = new MB();
		int[,] array = new int[17, 13];
		int[,] array2 = new int[17, 13];
		Vector3[,] array3 = new Vector3[17, 13];
		Vector3[,] array4 = new Vector3[17, 13];
		Vector3[,] array5 = new Vector3[17, 13];
		for (int i = 0; i <= 16; i++)
		{
			for (int j = 0; j <= 12; j++)
			{
				float z = Mathf.Lerp(num, bPillarZ, (float)i / 16f);
				float uh = Mathf.Lerp(0.14999999f, 0.41f, (float)j / 12f);
				Vector3 n;
				Vector3 vector3 = Side(z, uh, out n);
				array5[i, j] = n;
				array3[i, j] = vector3 + n * 0.0075f - vector;
				array4[i, j] = vector3 - n * 0.07f - vector;
				array[i, j] = b.Add(array3[i, j]);
				array2[i, j] = b.Add(array4[i, j]);
			}
		}
		_ = array3[8, 6];
		for (int k = 0; k < 16; k++)
		{
			for (int l = 0; l < 12; l++)
			{
				Vector3 normalized = (array5[k, l] + array5[k + 1, l + 1]).normalized;
				QuadFacing(b, Slot.Paint, array[k, l], array[k, l + 1], array[k + 1, l + 1], array[k + 1, l], array3[k, l], array3[k, l + 1], array3[k + 1, l], normalized);
				QuadFacing(b, Slot.Cabin, array2[k, l], array2[k, l + 1], array2[k + 1, l + 1], array2[k + 1, l], array4[k, l], array4[k, l + 1], array4[k + 1, l], -normalized);
			}
		}
		for (int num2 = 0; num2 < 12; num2++)
		{
			Edge(array3[0, num2], array3[0, num2 + 1], array4[0, num2], array4[0, num2 + 1], Vector3.forward);
			Edge(array3[16, num2], array3[16, num2 + 1], array4[16, num2], array4[16, num2 + 1], Vector3.back);
		}
		for (int num3 = 0; num3 < 16; num3++)
		{
			Edge(array3[num3, 0], array3[num3 + 1, 0], array4[num3, 0], array4[num3 + 1, 0], Vector3.down + array5[num3, 0] * 0.3f);
			Edge(array3[num3, 12], array3[num3 + 1, 12], array4[num3, 12], array4[num3 + 1, 12], Vector3.up);
		}
		int num4 = 3;
		int num5 = 1;
		for (int num6 = 0; num6 < 2; num6++)
		{
			float num7 = ((num6 == 0) ? 0.0135f : 0.0105f);
			float a = s.bPillarZ + ((num6 == 0) ? 0.24f : 0.26f);
			float b2 = s.bPillarZ + ((num6 == 0) ? 0.09f : 0.07f);
			float a2 = ((num6 == 0) ? 0.305f : 0.299f);
			float b3 = ((num6 == 0) ? 0.318f : 0.324f);
			int[,] array6 = new int[num4 + 1, num5 + 1];
			Vector3[,] array7 = new Vector3[num4 + 1, num5 + 1];
			Vector3 n2 = Vector3.left;
			for (int num8 = 0; num8 <= num4; num8++)
			{
				for (int num9 = 0; num9 <= num5; num9++)
				{
					Vector3 vector4 = Side(Mathf.Lerp(a, b2, (float)num8 / (float)num4), Mathf.Lerp(a2, b3, (float)num9 / (float)num5), out n2);
					array7[num8, num9] = vector4 + n2 * num7 - vector;
					array6[num8, num9] = b.Add(array7[num8, num9]);
				}
			}
			for (int num10 = 0; num10 < num4; num10++)
			{
				QuadFacing(b, (num6 == 0) ? Slot.Chrome : Slot.Trim, array6[num10, 0], array6[num10, 1], array6[num10 + 1, 1], array6[num10 + 1, 0], array7[num10, 0], array7[num10, 1], array7[num10 + 1, 0], n2);
			}
		}
		Vector3 n3;
		Vector3 vector5 = Side((num + bPillarZ) * 0.5f - 0.05f, 0.33f, out n3);
		b.Box(Slot.Cabin, vector5 - n3 * 0.12f - vector, new Vector3(0.1f, 0.06f, (num - bPillarZ) * 0.55f));
		b.Box(Slot.Seat, Side((num + bPillarZ) * 0.5f, 0.25f, out var n4) - n4 * 0.075f - vector, new Vector3(0.012f, 0.16f, (num - bPillarZ) * 0.6f));
		float num11 = Mathf.Min(num, s.zCowl - 0.04f);
		List<float> list = new List<float>();
		for (int num12 = 0; num12 <= 12; num12++)
		{
			list.Add(Mathf.Lerp(num11, bPillarZ, (float)num12 / 12f));
		}
		list.Add(bPillarZ + 0.05f);
		list.Add(num11 - 0.03f);
		list.Sort((float x, float y) => y.CompareTo(x));
		float[] array8 = new float[7] { 0f, 0.012f, 0.06f, 0.11f, 0.16f, 0.208f, 0.22f };
		int[,] array9 = new int[list.Count, array8.Length];
		Vector3[,] array10 = new Vector3[list.Count, array8.Length];
		for (int num13 = 0; num13 < list.Count; num13++)
		{
			for (int num14 = 0; num14 < array8.Length; num14++)
			{
				Vector3 vector6 = Cabin(s, list[num13], 1f - array8[num14]);
				Vector3 normalized2 = new Vector3(-1f, 0.15f, 0f).normalized;
				array10[num13, num14] = vector6 + normalized2 * 0.006f - vector;
				array9[num13, num14] = b.Add(array10[num13, num14]);
			}
		}
		for (int num15 = 0; num15 < list.Count - 1; num15++)
		{
			for (int num16 = 0; num16 < array8.Length - 1; num16++)
			{
				float num17 = (list[num15] + list[num15 + 1]) * 0.5f;
				float num18 = (array8[num16] + array8[num16 + 1]) * 0.5f;
				Slot s2 = ((num18 < 0.012f || num18 > 0.208f || num17 < bPillarZ + 0.05f || num17 > num11 - 0.03f) ? Slot.Trim : Slot.Glass);
				b.Quad(s2, array9[num15, num16], array9[num15, num16 + 1], array9[num15 + 1, num16 + 1], array9[num15 + 1, num16]);
				b.Quad(s2, array9[num15, num16], array9[num15 + 1, num16], array9[num15 + 1, num16 + 1], array9[num15, num16 + 1]);
			}
		}
		m.door = b.ToMesh("CarDoor_" + s.kind, out m.doorSlots);
		MB mB = new MB();
		int[,] array11 = new int[17, 13];
		Vector3[,] array12 = new Vector3[17, 13];
		for (int num19 = 0; num19 <= 16; num19++)
		{
			for (int num20 = 0; num20 <= 12; num20++)
			{
				Vector3 n5;
				Vector3 vector7 = Side(Mathf.Lerp(num, bPillarZ, (float)num19 / 16f), Mathf.Lerp(0.14999999f, 0.41f, (float)num20 / 12f), out n5);
				array12[num19, num20] = vector7 + n5 * 0.0068f;
				array11[num19, num20] = mB.Add(array12[num19, num20]);
			}
		}
		for (int num21 = 0; num21 < 16; num21++)
		{
			for (int num22 = 0; num22 < 12; num22++)
			{
				QuadFacing(mB, Slot.Cabin, array11[num21, num22], array11[num21, num22 + 1], array11[num21 + 1, num22 + 1], array11[num21 + 1, num22], array12[num21, num22], array12[num21, num22 + 1], array12[num21 + 1, num22], array5[num21, num22]);
			}
		}
		m.doorOpening = mB.ToMesh("CarDoorOpening_" + s.kind, out m.doorOpeningSlots);
		void Edge(Vector3 vector8, Vector3 vector9, Vector3 vector10, Vector3 p, Vector3 away)
		{
			int a3 = b.Add(vector8);
			int bb = b.Add(vector9);
			int c = b.Add(p);
			int d = b.Add(vector10);
			QuadFacing(b, Slot.Trim, a3, bb, c, d, vector8, vector9, vector10, away);
		}
		Vector3 Side(float num25, float num24, out Vector3 reference)
		{
			float num23 = 1f - num24;
			Vector3 vector8 = Tub(s, num25, num23);
			Vector3 rhs = Tub(s, num25, num23 + 0.004f) - Tub(s, num25, num23 - 0.004f);
			Vector3 lhs = Tub(s, num25 - 0.004f, num23) - Tub(s, num25 + 0.004f, num23);
			reference = Vector3.Cross(lhs, rhs).normalized;
			if (Vector3.Dot(reference, vector8 - new Vector3(0f, (BottomY(s, num25) + TopY(s, num25)) * 0.5f, num25)) < 0f)
			{
				reference = -reference;
			}
			return vector8;
		}
	}

	private static void QuadFacing(MB b, Slot slot, int a, int bb, int c, int d, Vector3 pa, Vector3 pb, Vector3 pd, Vector3 outward)
	{
		if (Vector3.Dot(Vector3.Cross(pb - pa, pd - pa), outward) <= 0f)
		{
			b.Quad(slot, a, bb, c, d);
		}
		else
		{
			b.Quad(slot, a, d, c, bb);
		}
	}

	private static List<float> FullRing(float[] half, bool closed)
	{
		List<float> list = new List<float>(half);
		for (int num = half.Length - 2; num >= (closed ? 1 : 0); num--)
		{
			list.Add(1f - half[num]);
		}
		return list;
	}

	private static List<float> TubSlices(Spec s, int n)
	{
		List<float> list = new List<float>();
		for (int i = 0; i <= n; i++)
		{
			list.Add(Mathf.Lerp(s.zNose, s.zTail, (float)i / (float)n));
		}
		float[] array = new float[3] { 0.012f, 0.03f, 0.06f };
		foreach (float num in array)
		{
			list.Add(s.zNose - num);
			list.Add(s.zTail + num);
		}
		array = new float[2] { s.FrontAxle, s.RearAxle };
		foreach (float num2 in array)
		{
			list.Add(num2 + s.ArchR - 0.003f);
			list.Add(num2 + s.ArchR + 0.003f);
			list.Add(num2 - s.ArchR + 0.003f);
			list.Add(num2 - s.ArchR - 0.003f);
		}
		list.Sort((float a, float b) => b.CompareTo(a));
		for (int num3 = list.Count - 1; num3 > 0; num3--)
		{
			if (list[num3 - 1] - list[num3] < 0.0015f)
			{
				list.RemoveAt(num3);
			}
		}
		return list;
	}

	private static List<float> CabinSlices(Spec s, int n)
	{
		List<float> list = new List<float>();
		for (int i = 0; i <= n; i++)
		{
			list.Add(Mathf.Lerp(s.zCowl, s.zDeck, (float)i / (float)n));
		}
		if (n > 12)
		{
			float[] array = new float[7]
			{
				s.bPillarZ + 0.05f,
				s.bPillarZ - 0.05f,
				s.sideGlassRearZ,
				s.zWT,
				s.zRE,
				s.zCowl - 0.05f,
				s.zDeck + 0.04f
			};
			foreach (float num in array)
			{
				if (num < s.zCowl && num > s.zDeck)
				{
					list.Add(num);
				}
			}
		}
		list.Sort((float a, float b) => b.CompareTo(a));
		for (int num2 = list.Count - 1; num2 > 0; num2--)
		{
			if (list[num2 - 1] - list[num2] < 0.004f)
			{
				list.RemoveAt(num2);
			}
		}
		return list;
	}

	private static Slot TubSlot(Spec s, float z, float u)
	{
		float num = ((u > 0.5f) ? (1f - u) : u);
		if (num < 0.07f)
		{
			return Slot.Under;
		}
		if (num < 0.13f)
		{
			if (!s.cladding)
			{
				return Slot.Under;
			}
			return Slot.Trim;
		}
		if (s.cladding && num < 0.19f)
		{
			return Slot.Trim;
		}
		if (s.bed && num > 0.415f && z < s.zDeck - 0.06f && z > s.zTail + 0.12f)
		{
			return Slot.Trim;
		}
		return Slot.Paint;
	}

	private static Slot CabinSlot(Spec s, float z, float u)
	{
		float num = ((u > 0.5f) ? (1f - u) : u);
		if (num >= 0.3f)
		{
			if (z > s.zWT - 0.01f)
			{
				if (!(z < s.zCowl - 0.025f))
				{
					return Slot.Trim;
				}
				return Slot.Glass;
			}
			if (z < s.zRE + 0.01f)
			{
				if (!(z > s.zDeck + 0.03f) || !(num >= 0.32f))
				{
					return Slot.Paint;
				}
				return Slot.Glass;
			}
			return Slot.Roof;
		}
		if (num >= 0.22f)
		{
			return Slot.Paint;
		}
		if (!(z < s.zCowl - 0.04f) || !(z > s.sideGlassRearZ))
		{
			return Slot.Paint;
		}
		if (num < 0.012f || num > 0.208f)
		{
			return Slot.Trim;
		}
		if (Mathf.Abs(z - s.bPillarZ) < 0.05f)
		{
			return Slot.Trim;
		}
		return Slot.Glass;
	}

	private static Mesh BuildBody(Spec s, bool hi, out Slot[] slots, bool film = false)
	{
		MB mB = new MB();
		List<float> list = TubSlices(s, hi ? 84 : 18);
		if (film)
		{
			AddSlices(list, HoleFrontZ(s), HoleRearZ(s));
		}
		List<float> list2 = FullRing(hi ? TubHi : TubLo, closed: true);
		int count = list2.Count;
		int[,] array = new int[list.Count, count];
		for (int i = 0; i < list.Count; i++)
		{
			for (int j = 0; j < count; j++)
			{
				array[i, j] = mB.Add(Tub(s, list[i], list2[j]), new Vector2(list2[j], list[i] / s.L));
			}
		}
		for (int k = 0; k < list.Count - 1; k++)
		{
			for (int l = 0; l < count; l++)
			{
				int num = (l + 1) % count;
				float u = ((l == count - 1) ? ((list2[l] + 1f) * 0.5f) : ((list2[l] + list2[num]) * 0.5f));
				if (!film || !InHole(s, (list[k] + list[k + 1]) * 0.5f, u))
				{
					mB.Quad(TubSlot(s, (list[k] + list[k + 1]) * 0.5f, u), array[k, l], array[k, num], array[k + 1, num], array[k + 1, l]);
				}
			}
		}
		for (int m = 0; m < 2; m++)
		{
			float z = ((m == 0) ? list[0] : list[list.Count - 1]);
			Vector3 zero = Vector3.zero;
			int[] array2 = new int[count];
			for (int n = 0; n < count; n++)
			{
				Vector3 vector = Tub(s, z, list2[n]);
				zero += vector;
				array2[n] = mB.Add(vector);
			}
			zero /= (float)count;
			int a = mB.Add(zero);
			for (int num2 = 0; num2 < count; num2++)
			{
				int num3 = (num2 + 1) % count;
				if (m == 0)
				{
					mB.Tri(Slot.Paint, a, array2[num3], array2[num2]);
				}
				else
				{
					mB.Tri(Slot.Paint, a, array2[num2], array2[num3]);
				}
			}
		}
		List<float> list3 = CabinSlices(s, hi ? 48 : 8);
		List<float> list4 = FullRing(hi ? CabHi : CabLo, closed: false);
		int count2 = list4.Count;
		int[,] array3 = new int[list3.Count, count2];
		for (int num4 = 0; num4 < list3.Count; num4++)
		{
			for (int num5 = 0; num5 < count2; num5++)
			{
				array3[num4, num5] = mB.Add(Cabin(s, list3[num4], list4[num5]), new Vector2(list4[num5], list3[num4] / s.L));
			}
		}
		for (int num6 = 0; num6 < list3.Count - 1; num6++)
		{
			for (int num7 = 0; num7 < count2 - 1; num7++)
			{
				float z2 = (list3[num6] + list3[num6 + 1]) * 0.5f;
				float u2 = (list4[num7] + list4[num7 + 1]) * 0.5f;
				Slot s2 = (hi ? CabinSlot(s, z2, u2) : LowCabinSlot(s, z2, u2));
				mB.Quad(s2, array3[num6, num7], array3[num6, num7 + 1], array3[num6 + 1, num7 + 1], array3[num6 + 1, num7]);
			}
		}
		Fascia(mB, s, front: true, hi);
		Fascia(mB, s, front: false, hi);
		if (hi)
		{
			Details(mB, s);
			Interior(mB, s, film);
			if (film)
			{
				FilmInterior(mB, s);
			}
		}
		else
		{
			for (int num8 = 0; num8 < 4; num8++)
			{
				Vector3 c = new Vector3((num8 % 2 == 0) ? (0f - s.WheelX) : s.WheelX, s.R, (num8 < 2) ? s.FrontAxle : s.RearAxle);
				SimpleWheel(mB, c, (num8 % 2 != 0) ? 1 : (-1), s.R, s.tireW, s.RimR);
			}
		}
		return mB.ToMesh((film ? "CarFilm_" : (hi ? "Car_" : "CarLOD_")) + s.kind, out slots);
	}

	private static Slot LowCabinSlot(Spec s, float z, float u)
	{
		float num = ((u > 0.5f) ? (1f - u) : u);
		if (num >= 0.3f)
		{
			if (!(z > s.zWT - 0.01f) && !(z < s.zRE + 0.01f))
			{
				return Slot.Roof;
			}
			return Slot.Glass;
		}
		if (num >= 0.22f)
		{
			return Slot.Paint;
		}
		if (!(z < s.zCowl - 0.04f) || !(z > s.sideGlassRearZ))
		{
			return Slot.Paint;
		}
		return Slot.Glass;
	}

	private static void Patch(MB b, Spec s, Slot slot, float zA, float zB, float u0, float u1, float lift, int nz, int nu, bool both = true)
	{
		for (int i = 0; i < ((!both) ? 1 : 2); i++)
		{
			float a = ((i == 0) ? u0 : (1f - u1));
			float b2 = ((i == 0) ? u1 : (1f - u0));
			int[,] array = new int[nz + 1, nu + 1];
			for (int j = 0; j <= nz; j++)
			{
				for (int k = 0; k <= nu; k++)
				{
					float num = Mathf.Lerp(zA, zB, (float)j / (float)nz);
					float num2 = Mathf.Lerp(a, b2, (float)k / (float)nu);
					Vector3 vector = Tub(s, num, num2);
					Vector3 rhs = Tub(s, num, num2 + 0.004f) - Tub(s, num, num2 - 0.004f);
					Vector3 vector2 = Vector3.Cross(Tub(s, num - 0.004f, num2) - Tub(s, num + 0.004f, num2), rhs).normalized;
					if (Vector3.Dot(vector2, vector - new Vector3(0f, (BottomY(s, num) + TopY(s, num)) * 0.5f, num)) < 0f)
					{
						vector2 = -vector2;
					}
					array[j, k] = b.Add(vector + vector2 * lift);
				}
			}
			for (int l = 0; l < nz; l++)
			{
				for (int m = 0; m < nu; m++)
				{
					b.Quad(slot, array[l, m], array[l, m + 1], array[l + 1, m + 1], array[l + 1, m]);
				}
			}
		}
	}

	private static void Fascia(MB b, Spec s, bool front, bool hi)
	{
		float num = (front ? s.zNose : s.zTail);
		float zo = num + (front ? 0.004f : (-0.004f));
		float num2 = BottomY(s, num);
		float num3 = TopY(s, num) - num2;
		float num4 = HalfW(s, num) - 0.045f;
		if (front)
		{
			float num5 = Mathf.Min(num4 - 0.06f, s.W * 0.19f);
			Q(Slot.Head, num5, num4, num2 + num3 * 0.66f, num2 + num3 * 0.88f);
			Q(Slot.Head, 0f - num4, 0f - num5, num2 + num3 * 0.66f, num2 + num3 * 0.88f);
			float num6 = num5 - 0.04f;
			Q(Slot.Grille, 0f - num6, num6, num2 + num3 * 0.46f, num2 + num3 * 0.84f);
			if (hi)
			{
				Q(Slot.Chrome, 0f - num6 - 0.015f, num6 + 0.015f, num2 + num3 * 0.84f, num2 + num3 * 0.84f + 0.015f);
				Q(Slot.Chrome, 0f - num6 - 0.015f, num6 + 0.015f, num2 + num3 * 0.46f - 0.015f, num2 + num3 * 0.46f);
				Q(Slot.Grille, 0f - num4 + 0.05f, num4 - 0.05f, num2 + num3 * 0.08f, num2 + num3 * 0.3f);
				float num7 = Mathf.Min(0.11f, num3 * 0.13f);
				Q(Slot.Plate, -0.26f, 0.26f, num2 + num3 * 0.315f, num2 + num3 * 0.315f + num7);
				Q(Slot.Indicator, num5 - 0f, num4, num2 + num3 * 0.6f, num2 + num3 * 0.65f);
				Q(Slot.Indicator, 0f - num4, 0f - num5, num2 + num3 * 0.6f, num2 + num3 * 0.65f);
				Patch(b, s, Slot.Head, s.zNose - 0.004f, s.zNose - s.cornerR * 0.95f, 0.275f, 0.325f, 0.004f, 5, 2);
			}
			return;
		}
		float num8 = Mathf.Min(num4 - 0.07f, s.W * 0.21f);
		float y = ((s.cargo || s.bed) ? (num2 + num3 * 0.4f) : (num2 + num3 * 0.66f));
		float num9 = ((s.cargo || s.bed) ? (num2 + num3 * 0.92f) : (num2 + num3 * 0.9f));
		if (s.cargo || s.bed)
		{
			Q(Slot.Tail, num4 - 0.12f, num4, y, num9);
			Q(Slot.Tail, 0f - num4, 0f - num4 + 0.12f, y, num9);
		}
		else
		{
			Q(Slot.Tail, num8, num4, y, num9);
			Q(Slot.Tail, 0f - num4, 0f - num8, y, num9);
		}
		if (hi)
		{
			Q(Slot.Trim, -0.3f, 0.3f, num2 + num3 * 0.38f - 0.015f, num2 + num3 * 0.38f + 0.145f);
			Q(Slot.Plate, -0.26f, 0.26f, num2 + num3 * 0.38f, num2 + num3 * 0.38f + 0.12f);
			Q(Slot.Trim, 0f - num4 + 0.04f, num4 - 0.04f, num2 + num3 * 0.03f, num2 + num3 * 0.2f);
			if (!s.cargo && !s.bed)
			{
				Patch(b, s, Slot.Tail, s.zTail + s.tailCornerR * 0.95f, s.zTail + 0.004f, 0.262f, 0.322f, 0.004f, 4, 2);
				Q(Slot.Chrome, 0f - num8 + 0.03f, num8 - 0.03f, num9 - 0.03f, num9 - 0.015f);
			}
			else if (s.cargo)
			{
				Q(Slot.Trim, -0.006f, 0.006f, num2 + num3 * 0.22f, s.yRoof - 0.1f);
			}
		}
		void Q(Slot slot, float x0, float x1, float y2, float y3)
		{
			if (front)
			{
				b.FlatQuad(slot, new Vector3(x1, y2, zo), new Vector3(x0, y2, zo), new Vector3(x0, y3, zo), new Vector3(x1, y3, zo));
			}
			else
			{
				b.FlatQuad(slot, new Vector3(x0, y2, zo), new Vector3(x1, y2, zo), new Vector3(x1, y3, zo), new Vector3(x0, y3, zo));
			}
		}
	}

	private static float EyeZ(Spec s)
	{
		return Mathf.Lerp(s.zWT, s.bPillarZ, 0.85f);
	}

	private static bool HasRearSeats(Spec s)
	{
		if (!s.bed)
		{
			return !s.cargo;
		}
		return false;
	}

	private static float RearSeatZ(Spec s)
	{
		return EyeZ(s) + 0.18f - (s.fourDoors ? 0.86f : 0.76f);
	}

	private static float DashRearZ(Spec s)
	{
		float b = s.yRoof - s.yBelt;
		return s.zCowl - 0.13f * (s.zCowl - s.zWT) / Mathf.Max(0.1f, b) - 0.03f - 0.28f;
	}

	private static Vector3 WheelCentre(Spec s)
	{
		return new Vector3(-0.36f, s.yBelt - 0.05f, Mathf.Min(EyeZ(s) + 0.5f, DashRearZ(s) - 0.06f));
	}

	private static void Layout(Spec s, Model m)
	{
		float num = s.yBelt - 0.42f;
		float z = EyeZ(s) + 0.18f;
		List<Vector3> list = new List<Vector3>
		{
			new Vector3(-0.36f, num, z),
			new Vector3(0.36f, num, z)
		};
		if (HasRearSeats(s))
		{
			float z2 = RearSeatZ(s);
			list.Add(new Vector3(-0.36f, num + 0.02f, z2));
			list.Add(new Vector3(0.36f, num + 0.02f, z2));
		}
		m.seats = list.ToArray();
		m.steeringRadius = 0.175f;
		m.wheelCenter = WheelCentre(s);
		m.wheelRotation = Quaternion.LookRotation(ColumnDir, Vector3.Cross(ColumnDir, Vector3.right));
	}

	private static void Interior(MB b, Spec s, bool film = false)
	{
		float yB = s.yBelt;
		float num = s.zCowl - 0.05f;
		float num2 = ((s.bed || s.cargo) ? s.zRE : s.zDeck) + 0.06f;
		if (!film)
		{
			Floor(num, num2, 8);
		}
		else
		{
			if (num > HoleFrontZ(s))
			{
				Floor(num, HoleFrontZ(s), 3);
			}
			float num3 = ShelfFrontZ(s);
			if (num3 > num2)
			{
				Floor(num3, num2, 4);
			}
		}
		float num4 = DashRearZ(s);
		float num5 = num4 + 0.28f;
		float num6 = TubTopHalf(s, num4) * 0.9f;
		b.Box(Slot.Cabin, new Vector3(0f, yB + 0.06f, (num5 + num4) * 0.5f), new Vector3(num6 * 2f, 0.1f, num5 - num4));
		b.Box(Slot.Cabin, new Vector3(0f, yB + 0.1f, num4 + 0.06f), new Vector3(num6 * 2f - 0.04f, 0.035f, 0.14f), Quaternion.Euler(-8f, 0f, 0f));
		b.Box(Slot.Cabin, new Vector3(-0.36f, yB + 0.135f, num4 + 0.05f), new Vector3(0.32f, 0.05f, 0.12f), Quaternion.Euler(-12f, 0f, 0f));
		b.Box(Slot.Screen, new Vector3(-0.36f, yB + 0.122f, num4 - 0.003f), new Vector3(0.26f, 0.05f, 0.004f), Quaternion.Euler(-18f, 0f, 0f));
		b.Box(Slot.Screen, new Vector3(0.02f, yB + 0.128f, num4 + 0.004f), new Vector3(0.2f, 0.11f, 0.008f), Quaternion.Euler(-22f, 0f, 0f));
		Vector3 vector = WheelCentre(s);
		b.Box(Slot.Cabin, vector + ColumnDir * 0.13f, new Vector3(0.07f, 0.07f, 0.2f), Quaternion.LookRotation(ColumnDir));
		float num7 = s.zWT - 0.04f;
		float num8 = s.zRE + 0.04f;
		if (num7 > num8 + 0.1f)
		{
			for (int i = 0; i < 8; i++)
			{
				float z = Mathf.Lerp(num7, num8, (float)i / 8f);
				float z2 = Mathf.Lerp(num7, num8, (float)(i + 1) / 8f);
				float num9 = Mathf.Min(TubTopHalf(s, z) * 0.985f, s.W * 0.5f * s.tumble) * 0.97f;
				float num10 = Mathf.Min(TubTopHalf(s, z2) * 0.985f, s.W * 0.5f * s.tumble) * 0.97f;
				float y = RoofY(s, z) - 0.03f;
				float y2 = RoofY(s, z2) - 0.03f;
				b.FlatQuad(Slot.Cabin, new Vector3(num9, y, z), new Vector3(num10, y2, z2), new Vector3(0f - num10, y2, z2), new Vector3(0f - num9, y, z));
			}
		}
		b.Box(Slot.Cabin, new Vector3(0f, s.yRoof - 0.11f, s.zWT - 0.12f), new Vector3(0.22f, 0.06f, 0.025f), Quaternion.Euler(10f, 0f, 0f));
		b.Box(Slot.Cabin, new Vector3(0f, s.yRoof - 0.06f, s.zWT - 0.1f), new Vector3(0.02f, 0.06f, 0.02f));
		float num11 = yB - 0.42f;
		float num12 = EyeZ(s) + 0.18f;
		SeatBack(b, s, -0.36f, 0.5f, num11, num12, 18f, bench: false);
		SeatBack(b, s, 0.36f, 0.5f, num11, num12, 18f, bench: false);
		if (HasRearSeats(s))
		{
			float num13 = RearSeatZ(s);
			SeatBack(b, s, 0f, Mathf.Min(1.3f, TubTopHalf(s, num13) * 1.8f), num11 + 0.02f, num13, 22f, bench: true);
		}
		if (!film)
		{
			b.Box(Slot.Cabin, new Vector3(0f, yB - 0.02f, (num4 + num12) * 0.5f), new Vector3(0.18f, 0.1f, Mathf.Max(0.2f, num4 - num12 + 0.1f)));
		}
		void Floor(float za, float zb, int n)
		{
			for (int j = 0; j < n; j++)
			{
				float z3 = Mathf.Lerp(za, zb, (float)j / (float)n);
				float z4 = Mathf.Lerp(za, zb, (float)(j + 1) / (float)n);
				float num14 = TubTopHalf(s, z3) * 0.97f - 0.02f;
				float num15 = TubTopHalf(s, z4) * 0.97f - 0.02f;
				float y3 = yB + 0.028f;
				b.FlatQuad(Slot.Cabin, new Vector3(0f - num14, y3, z3), new Vector3(0f - num15, y3, z4), new Vector3(num15, y3, z4), new Vector3(num14, y3, z3));
			}
		}
	}

	private static void SeatBack(MB b, Spec s, float x, float width, float hy, float hz, float recline, bool bench)
	{
		float f = recline * (MathF.PI / 180f);
		Vector3 vector = new Vector3(0f, Mathf.Cos(f), 0f - Mathf.Sin(f));
		Quaternion quaternion = Quaternion.LookRotation(Vector3.Cross(Vector3.right, vector), vector);
		Vector3 vector2 = new Vector3(x, hy, hz - 0.12f);
		float num = Mathf.Clamp((RoofY(s, hz - 0.3f) - 0.2f - hy) / Mathf.Max(0.5f, vector.y), 0.4f, 0.64f);
		b.Box(Slot.Seat, vector2 + vector * (num * 0.5f + 0.02f) + quaternion * new Vector3(0f, 0f, -0.04f), new Vector3(width, num, 0.11f), quaternion);
		if (!bench)
		{
			for (int i = -1; i <= 1; i += 2)
			{
				b.Box(Slot.Seat, vector2 + vector * (num * 0.45f) + quaternion * new Vector3((float)i * (width * 0.5f - 0.03f), 0f, 0f), new Vector3(0.07f, num * 0.8f, 0.14f), quaternion);
			}
		}
		float num2 = (Mathf.Min(vector2.y + vector.y * (num + 0.2f), RoofY(s, hz - 0.25f) - 0.05f) - 0.085f - vector2.y) / Mathf.Max(0.3f, vector.y);
		float[] array = ((!bench) ? new float[1] : new float[2] { -0.36f, 0.36f });
		foreach (float x2 in array)
		{
			Vector3 vector3 = new Vector3(x2, 0f, 0f);
			b.Box(Slot.Seat, vector2 + vector3 + vector * num2 + quaternion * new Vector3(0f, 0f, -0.05f), new Vector3(0.25f, 0.15f, 0.09f), quaternion);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Box(Slot.Chrome, vector2 + vector3 + vector * (num2 - 0.1f) + quaternion * new Vector3((float)k * 0.07f, 0f, -0.05f), new Vector3(0.012f, 0.06f, 0.012f), quaternion);
			}
		}
	}

	private static Mesh BuildSteeringWheel(float radius, out Slot[] slots)
	{
		MB mB = new MB();
		int[,] array = new int[29, 9];
		for (int i = 0; i <= 28; i++)
		{
			float f = (float)i / 28f * MathF.PI * 2f;
			Vector3 vector = new Vector3(Mathf.Cos(f), Mathf.Sin(f), 0f);
			for (int j = 0; j <= 8; j++)
			{
				float f2 = (float)j / 8f * MathF.PI * 2f;
				Vector3 vector2 = vector * Mathf.Cos(f2) + Vector3.forward * Mathf.Sin(f2);
				array[i, j] = mB.Add(vector * radius + vector2 * 0.017f, new Vector2((float)i / 28f, (float)j / 8f));
			}
		}
		for (int k = 0; k < 28; k++)
		{
			for (int l = 0; l < 8; l++)
			{
				mB.Quad(Slot.Cabin, array[k, l], array[k, l + 1], array[k + 1, l + 1], array[k + 1, l]);
			}
		}
		float[] array2 = new float[3] { 0f, 180f, 270f };
		foreach (float z in array2)
		{
			Vector3 vector3 = Quaternion.Euler(0f, 0f, z) * Vector3.right;
			mB.Box(Slot.Cabin, vector3 * radius * 0.5f + Vector3.forward * 0.012f, new Vector3(radius * 0.95f, 0.035f, 0.014f), Quaternion.Euler(0f, 0f, z));
		}
		mB.Box(Slot.Cabin, new Vector3(0f, 0f, 0.02f), new Vector3(0.11f, 0.09f, 0.045f));
		mB.Box(Slot.Chrome, new Vector3(0f, 0f, -0.0035f), new Vector3(0.03f, 0.02f, 0.003f));
		return mB.ToMesh("SteeringWheel", out slots);
	}

	private static void Details(MB b, Spec s)
	{
		List<float> list = new List<float>
		{
			s.zCowl - 0.05f,
			s.bPillarZ
		};
		float num = s.RearAxle + s.ArchR + 0.06f;
		if (s.fourDoors && !s.cargo)
		{
			list.Add(num);
		}
		if (s.cargo)
		{
			list.Add(s.bPillarZ - 1.1f);
		}
		foreach (float item in list)
		{
			if (item < s.zCowl && item > s.zTail + 0.3f)
			{
				Patch(b, s, Slot.Trim, item + 0.004f, item - 0.004f, 0.14999999f, 0.33400002f, 0.0015f, 1, 4);
			}
		}
		Patch(b, s, Slot.Chrome, s.bPillarZ + 0.24f, s.bPillarZ + 0.09f, 0.305f, 0.318f, 0.006f, 2, 1);
		if (s.fourDoors && !s.cargo)
		{
			Patch(b, s, Slot.Chrome, num + 0.24f, num + 0.09f, 0.305f, 0.318f, 0.006f, 2, 1);
		}
		float num2 = s.zNose - 0.13f;
		Patch(b, s, Slot.Trim, num2, s.zCowl + 0.02f, 0.40399998f, 0.412f, 0.0015f, 8, 1);
		Patch(b, s, Slot.Trim, num2 + 0.004f, num2 - 0.004f, 0.41f, 0.5f, 0.0015f, 1, 4);
		if (!s.cargo && !s.bed && s.zDeck - s.zTail > 0.3f)
		{
			float zB = s.zTail + 0.1f;
			Patch(b, s, Slot.Trim, s.zDeck - 0.02f, zB, 0.40399998f, 0.412f, 0.0015f, 4, 1);
		}
		float num3 = s.FrontAxle - s.ArchR - 0.12f;
		Patch(b, s, Slot.Indicator, num3 + 0.05f, num3 - 0.05f, 0.27f, 0.285f, 0.004f, 1, 1);
		float num4 = s.zCowl - 0.26f;
		float x = Tub(s, num4, 0.33f).x;
		for (int i = -1; i <= 1; i += 2)
		{
			Quaternion rot = Quaternion.Euler(0f, (float)i * 6f, 0f);
			b.Box(Slot.Trim, new Vector3((float)i * (x - 0.02f), s.yBelt + 0.02f, num4), new Vector3(0.06f, 0.1f, 0.16f));
			b.Box(Slot.Trim, new Vector3((float)i * (x + 0.06f), s.yBelt + 0.07f, num4 - 0.01f), new Vector3(0.12f, 0.04f, 0.06f), rot);
			b.Box(Slot.Paint, new Vector3((float)i * (x + 0.15f), s.yBelt + 0.1f, num4 - 0.01f), new Vector3(0.2f, 0.13f, 0.1f), rot);
			b.Box(Slot.Glass, new Vector3((float)i * (x + 0.15f), s.yBelt + 0.1f, num4 - 0.063f), new Vector3(0.17f, 0.1f, 0.006f), rot);
		}
		float num5 = (s.zWT + s.zRE) * 0.5f;
		if (s.roofRails)
		{
			for (int j = -1; j <= 1; j += 2)
			{
				float x2 = (float)j * s.W * s.tumble * 0.4f;
				float num6 = (s.zWT - s.zRE) * 0.78f;
				b.Box(Slot.Trim, new Vector3(x2, s.yRoof + 0.045f, num5), new Vector3(0.04f, 0.035f, num6));
				float[] array = new float[2]
				{
					num5 + num6 * 0.46f,
					num5 - num6 * 0.46f
				};
				foreach (float z in array)
				{
					b.Box(Slot.Trim, new Vector3(x2, s.yRoof + 0.02f, z), new Vector3(0.05f, 0.05f, 0.08f));
				}
			}
		}
		if (s.taxiSign)
		{
			b.Box(Slot.Trim, new Vector3(0f, s.yRoof + 0.035f, num5), new Vector3(0.6f, 0.04f, 0.22f));
			b.Box(Slot.Sign, new Vector3(0f, s.yRoof + 0.15f, num5), new Vector3(0.72f, 0.2f, 0.26f));
		}
		if (s.bed)
		{
			float num7 = s.zDeck - 0.06f;
			float num8 = s.zTail + 0.04f;
			float num9 = HalfW(s, (num7 + num8) * 0.5f);
			for (int l = -1; l <= 1; l += 2)
			{
				b.Box(Slot.Trim, new Vector3((float)l * (num9 - 0.06f), s.yBelt + 0.03f, (num7 + num8) * 0.5f), new Vector3(0.08f, 0.05f, num7 - num8));
			}
			b.Box(Slot.Trim, new Vector3(0f, s.yBelt + 0.03f, num8 + 0.04f), new Vector3(num9 * 2f - 0.1f, 0.05f, 0.08f));
		}
		for (int m = -1; m <= 1; m += 2)
		{
			float z2 = s.zCowl - 0.06f;
			Vector3 center = new Vector3((float)m * s.W * 0.18f, TopY(s, z2) + 0.03f, z2);
			b.Box(Slot.Trim, center, new Vector3(0.62f, 0.018f, 0.025f), Quaternion.Euler(0f, (float)m * -6f, 0f));
		}
		b.Box(Slot.Chrome, new Vector3(s.W * 0.28f, BottomY(s, s.zTail) + 0.05f, s.zTail + 0.05f), new Vector3(0.08f, 0.07f, 0.16f));
	}

	private static Mesh BuildWheel(Spec s, out Slot[] slots)
	{
		MB mB = new MB();
		float r = s.R;
		float tireW = s.tireW;
		float rimR = s.RimR;
		List<Vector2> list = new List<Vector2>
		{
			new Vector2(rimR + 0.01f, 0.44f * tireW),
			new Vector2(rimR + 0.035f, 0.5f * tireW),
			new Vector2(Mathf.Lerp(rimR, r, 0.55f), 0.53f * tireW),
			new Vector2(r * 0.975f, 0.5f * tireW),
			new Vector2(r, 0.42f * tireW),
			new Vector2(r, 0f),
			new Vector2(r, -0.42f * tireW),
			new Vector2(r * 0.975f, -0.5f * tireW),
			new Vector2(Mathf.Lerp(rimR, r, 0.55f), -0.53f * tireW),
			new Vector2(rimR + 0.035f, -0.5f * tireW),
			new Vector2(rimR + 0.01f, -0.44f * tireW)
		};
		int[,] array = new int[list.Count, 28];
		for (int i = 0; i < list.Count; i++)
		{
			for (int j = 0; j < 28; j++)
			{
				float f = (float)j * MathF.PI * 2f / 28f;
				array[i, j] = mB.Add(new Vector3(list[i].y, Mathf.Sin(f) * list[i].x, Mathf.Cos(f) * list[i].x), new Vector2((float)i / (float)list.Count, (float)j / 28f));
			}
		}
		for (int k = 0; k < list.Count - 1; k++)
		{
			for (int l = 0; l < 28; l++)
			{
				int num = (l + 1) % 28;
				mB.Quad(Slot.Tire, array[k, l], array[k + 1, l], array[k + 1, num], array[k, num]);
			}
		}
		float num2 = 0.4f * tireW;
		Ring(mB, Slot.Rim, num2 + 0.012f, rimR - 0.03f, rimR + 0.012f, 28, facePlusX: true);
		int[,] array2 = new int[2, 28];
		for (int m = 0; m < 28; m++)
		{
			float f2 = (float)m * MathF.PI * 2f / 28f;
			Vector3 vector = new Vector3(0f, Mathf.Sin(f2), Mathf.Cos(f2)) * (rimR - 0.028f);
			array2[0, m] = mB.Add(new Vector3(num2 + 0.012f, vector.y, vector.z));
			array2[1, m] = mB.Add(new Vector3(-0.3f * tireW, vector.y, vector.z));
		}
		for (int n = 0; n < 28; n++)
		{
			int num3 = (n + 1) % 28;
			mB.Quad(Slot.Barrel, array2[0, n], array2[0, num3], array2[1, num3], array2[1, n]);
		}
		Disc(mB, Slot.Disc, -0.02f * tireW, rimR * 0.8f, 28);
		mB.Box(Slot.Barrel, new Vector3(0.02f * tireW, rimR * 0.55f, (0f - rimR) * 0.35f), new Vector3(0.05f, rimR * 0.4f, rimR * 0.25f), Quaternion.Euler(-30f, 0f, 0f));
		int num4 = ((s.R > 0.37f) ? 6 : 5);
		for (int num5 = 0; num5 < num4; num5++)
		{
			Quaternion quaternion = Quaternion.AngleAxis((float)num5 * 360f / (float)num4, Vector3.right);
			float num6 = rimR - 0.045f;
			float y = 0.045f + num6 * 0.5f;
			mB.Box(Slot.Rim, quaternion * new Vector3(num2 - 0.005f, y, 0f), new Vector3(0.035f, num6, rimR * 0.2f), quaternion);
		}
		Disc(mB, Slot.Rim, num2 + 0.012f, 0.075f, 12);
		Disc(mB, Slot.Chrome, num2 + 0.02f, 0.03f, 8);
		return mB.ToMesh("CarWheel_" + s.kind, out slots);
	}

	private static void Disc(MB b, Slot slot, float x, float r, int seg)
	{
		int a = b.Add(new Vector3(x, 0f, 0f));
		int[] array = new int[seg];
		for (int i = 0; i < seg; i++)
		{
			float f = (float)i * MathF.PI * 2f / (float)seg;
			array[i] = b.Add(new Vector3(x, Mathf.Sin(f) * r, Mathf.Cos(f) * r));
		}
		for (int j = 0; j < seg; j++)
		{
			b.Tri(slot, a, array[j], array[(j + 1) % seg]);
		}
	}

	private static void Ring(MB b, Slot slot, float x, float r0, float r1, int seg, bool facePlusX)
	{
		int[] array = new int[seg];
		int[] array2 = new int[seg];
		for (int i = 0; i < seg; i++)
		{
			float f = (float)i * MathF.PI * 2f / (float)seg;
			Vector3 vector = new Vector3(0f, Mathf.Sin(f), Mathf.Cos(f));
			array[i] = b.Add(new Vector3(x, 0f, 0f) + vector * r0);
			array2[i] = b.Add(new Vector3(x, 0f, 0f) + vector * r1);
		}
		for (int j = 0; j < seg; j++)
		{
			int num = (j + 1) % seg;
			if (facePlusX)
			{
				b.Quad(slot, array[j], array2[j], array2[num], array[num]);
			}
			else
			{
				b.Quad(slot, array[j], array[num], array2[num], array2[j]);
			}
		}
	}

	private static void SimpleWheel(MB b, Vector3 c, int side, float R, float w, float rr)
	{
		int[] array = new int[10];
		int[] array2 = new int[10];
		for (int i = 0; i < 10; i++)
		{
			float f = (float)i * MathF.PI * 2f / 10f;
			Vector3 vector = new Vector3(0f, Mathf.Sin(f), Mathf.Cos(f)) * R;
			array[i] = b.Add(c + new Vector3((float)side * w * 0.5f, vector.y, vector.z));
			array2[i] = b.Add(c + new Vector3((float)(-side) * w * 0.5f, vector.y, vector.z));
		}
		for (int j = 0; j < 10; j++)
		{
			int num = (j + 1) % 10;
			if (side > 0)
			{
				b.Quad(Slot.Tire, array[j], array2[j], array2[num], array[num]);
			}
			else
			{
				b.Quad(Slot.Tire, array2[j], array[j], array[num], array2[num]);
			}
		}
		int a = b.Add(c + new Vector3((float)side * w * 0.5f, 0f, 0f));
		int[] array3 = new int[10];
		for (int k = 0; k < 10; k++)
		{
			float f2 = (float)k * MathF.PI * 2f / 10f;
			array3[k] = b.Add(c + new Vector3((float)side * w * 0.5f, Mathf.Sin(f2) * rr, Mathf.Cos(f2) * rr));
		}
		for (int l = 0; l < 10; l++)
		{
			int num2 = (l + 1) % 10;
			if (side > 0)
			{
				b.Tri(Slot.Rim, a, array3[l], array3[num2]);
			}
			else
			{
				b.Tri(Slot.Rim, a, array3[num2], array3[l]);
			}
		}
	}

	private static Mesh BuildShadow(Spec s)
	{
		MB mB = new MB();
		float num = s.W * 0.5f + 0.22f;
		float num2 = s.L * 0.5f + 0.25f;
		float y = 0.018f;
		int a = mB.Add(new Vector3(0f - num, y, 0f - num2), new Vector2(0f, 0f));
		int b = mB.Add(new Vector3(num, y, 0f - num2), new Vector2(1f, 0f));
		int c = mB.Add(new Vector3(num, y, num2), new Vector2(1f, 1f));
		int d = mB.Add(new Vector3(0f - num, y, num2), new Vector2(0f, 1f));
		mB.Quad(Slot.Under, a, b, c, d);
		Slot[] slots;
		Mesh mesh = mB.ToMesh("CarShadow_" + s.kind, out slots, recalcNormals: false);
		mesh.normals = new Vector3[4]
		{
			Vector3.up,
			Vector3.up,
			Vector3.up,
			Vector3.up
		};
		return mesh;
	}

	private static Mesh BuildPool(Spec s)
	{
		MB mB = new MB();
		float z = s.zNose + 0.2f;
		float z2 = s.zNose + 11f;
		float y = 0.025f;
		int a = mB.Add(new Vector3(-1f, y, z), new Vector2(0f, 0.22f));
		int b = mB.Add(new Vector3(1f, y, z), new Vector2(1f, 0.22f));
		int c = mB.Add(new Vector3(3.6f, y, z2), new Vector2(1f, 1f));
		int d = mB.Add(new Vector3(-3.6f, y, z2), new Vector2(0f, 1f));
		mB.Quad(Slot.Head, a, b, c, d);
		Slot[] slots;
		Mesh mesh = mB.ToMesh("CarLightPool_" + s.kind, out slots, recalcNormals: false);
		mesh.normals = new Vector3[4]
		{
			Vector3.up,
			Vector3.up,
			Vector3.up,
			Vector3.up
		};
		return mesh;
	}
}
