using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Bounties;
using Devices;
using Districts;
using GameHUD;
using Shop;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Vehicles;

namespace CyberpunkCity;

[ExecuteAlways]
[DisallowMultipleComponent]
public class CyberpunkCityGenerator : MonoBehaviour
{
	private struct Tier
	{
		public Vector2 c;

		public Vector2 size;

		public float y0;

		public float y1;

		public bool round;

		public int sides;

		public float Radius => Mathf.Min(size.x, size.y) * 0.5f;
	}

	private class FacilityPlan
	{
		public FacilityKind kind;

		public ZoneId zone;

		public int index;

		public string id;

		public string name;

		public bool made;
	}

	private class HotelLayout
	{
		public int floors;

		public int rooms;

		public float zCar;

		public float zShaft;

		public float zCorr;

		public float[] slotX0;

		public float[] slotX1;

		public float[] doorX;

		public float topRel;

		public float RoomBack => zCorr - 0.15f;

		public float FloorRel(int k)
		{
			return 5f + (float)(k - 1) * 3.5f;
		}
	}

	public enum RoomKind
	{
		Hideout,
		NoodleBar,
		Arcade,
		Clinic,
		Club,
		GunShop,
		Store,
		Pharmacy,
		Dealership,
		Garage,
		Police,
		Hospital,
		Hotel,
		Jail,
		Casino,
		House,
		Hsc,
		Mechanic
	}

	private class Room
	{
		public RoomKind kind;

		public int dir;

		public Vector3 n;

		public Vector3 right;

		public Vector3 fwd;

		public Vector3 faceCenter;

		public float faceWidth;

		public float depth;

		public float y0;

		public float yC;

		public float x0;

		public float x1;

		public float z1;

		public float doorX;

		public float doorW = 2.2f;

		public float doorH = 3f;

		public readonly List<Bounds> colliders = new List<Bounds>();

		public Vector3 curb;

		public readonly List<Vector2> showCars = new List<Vector2>();

		public Vector3 deliveryPos;

		public Quaternion deliveryRot = Quaternion.identity;

		public Vector2 lift;

		public Vector2 liftSize;

		public Vector2 terminal;

		public readonly List<(Vector3 pos, Color color)> spinLights = new List<(Vector3, Color)>();

		public Vector2 keeper;

		public Vector3 keeperFacing;

		public int shopNumber;

		public readonly List<(ShopFront.Shelf shelf, Vector3 pos, Quaternion rot, float scale)> displays = new List<(ShopFront.Shelf, Vector3, Quaternion, float)>();

		public float door2X;

		public float door2W;

		public float door2H;

		public FacilityPlan plan;

		public CitySlidingDoor slidingDoor;

		public readonly List<(string what, Vector3 pos, Quaternion rot)> spots = new List<(string, Vector3, Quaternion)>();

		public float tierTop;

		public HotelLayout hotel;

		public float W => x1 - x0;

		public float D => z1 - 0.3f;

		public float Cx => (x0 + x1) * 0.5f;

		public Vector3 P(float lx, float lz, float y)
		{
			return faceCenter + right * (Cx + lx) + fwd * (0.3f + lz) + Vector3.up * (y0 + y);
		}
	}

	private struct PosterSite
	{
		public Vector3 p;

		public Vector3 n;

		public Vector3 right;

		public int kind;
	}

	private class SubsKit
	{
		public Material grass;

		public Material path;

		public Material drive;

		public Material trim;

		public Material dark;

		public Material lit;

		public Material unlit;

		public Material trunk;

		public Material picket;

		public Material cedar;

		public Material cedarDark;

		public Material water;

		public Material coping;

		public Material shedWall;

		public Material shingle;

		public Material brick;

		public Material[] leaves;

		public Material[] shutters;

		public Material[] doors;
	}

	private delegate Vector3 RowPoint(float s, float dep);

	private struct HouseLayout
	{
		public float garageX;

		public float doorX;

		public Vector3 porchLight;
	}

	private class TowerFrame
	{
		public float cx;

		public float z0;

		public float W;

		public float D;

		public float baseY;

		public int floors;

		public int StopCount => floors + 1;

		public float RoofY => StopY(floors);

		public Vector3 P(float lx, float y, float lz)
		{
			return new Vector3(cx + lx, y, z0 + lz);
		}

		public float StopY(int s)
		{
			if (s != 0)
			{
				return baseY + 7f + (float)(s - 1) * 3.5f;
			}
			return baseY + 0.012f;
		}

		public string StopName(int s)
		{
			if (s != 0)
			{
				if (s != floors)
				{
					return (s + 1).ToString();
				}
				return "R";
			}
			return "L";
		}
	}

	private struct Hole
	{
		public Vector3 center;

		public float width;

		public float y0;

		public float y1;

		public Hole(Vector3 c, float w, float a, float b)
		{
			center = c;
			width = w;
			y0 = a;
			y1 = b;
		}
	}

	private sealed class LampMesh
	{
		private readonly List<Vector3> _v = new List<Vector3>();

		private readonly List<Vector3> _n = new List<Vector3>();

		private readonly List<int>[] _t = new List<int>[5]
		{
			new List<int>(),
			new List<int>(),
			new List<int>(),
			new List<int>(),
			new List<int>()
		};

		private void Tri(int slot, int a, int b, int c, Vector3 normal)
		{
			List<int> list = _t[slot];
			if (Vector3.Dot(Vector3.Cross(_v[b] - _v[a], _v[c] - _v[a]), normal) >= 0f)
			{
				list.Add(a);
				list.Add(b);
				list.Add(c);
			}
			else
			{
				list.Add(a);
				list.Add(c);
				list.Add(b);
			}
		}

		private int V(Vector3 p, Vector3 n)
		{
			_v.Add(p);
			_n.Add(n);
			return _v.Count - 1;
		}

		public void Disc(int slot, Vector3 c, Vector3 normal, float r, int seg = 14)
		{
			Vector3 normalized = Vector3.Cross(Vector3.up, normal).normalized;
			int a = V(c, normal);
			int count = _v.Count;
			for (int i = 0; i < seg; i++)
			{
				float f = (float)i * MathF.PI * 2f / (float)seg;
				V(c + (normalized * Mathf.Cos(f) + Vector3.up * Mathf.Sin(f)) * r, normal);
			}
			for (int j = 0; j < seg; j++)
			{
				Tri(slot, a, count + j, count + (j + 1) % seg, normal);
			}
		}

		public void Rect(int slot, Vector3 c, Vector3 normal, float w, float h)
		{
			Vector3 vector = Vector3.Cross(Vector3.up, normal).normalized * (w * 0.5f);
			Vector3 vector2 = Vector3.up * (h * 0.5f);
			int a = V(c - vector - vector2, normal);
			int b = V(c + vector - vector2, normal);
			int num = V(c + vector + vector2, normal);
			int c2 = V(c - vector + vector2, normal);
			Tri(slot, a, b, num, normal);
			Tri(slot, a, num, c2, normal);
		}

		public Mesh ToMesh(string name, Vector3 pivot)
		{
			Vector3[] array = new Vector3[_v.Count];
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = _v[i] - pivot;
			}
			Mesh mesh = new Mesh
			{
				name = name
			};
			mesh.vertices = array;
			mesh.normals = _n.ToArray();
			mesh.subMeshCount = 5;
			for (int j = 0; j < 5; j++)
			{
				mesh.SetTriangles(_t[j], j, calculateBounds: false);
			}
			mesh.RecalculateBounds();
			return mesh;
		}
	}

	public enum CityLook
	{
		Realistic,
		Stylized
	}

	private struct LightRequest
	{
		public Vector3 pos;

		public Color color;

		public float intensity;

		public float range;

		public float priority;

		public string name;
	}

	private System.Random _arng;

	private Material _graniteMat;

	private Material _ironMat;

	private Material _tankWood;

	[Header("City Limits")]
	[Tooltip("Build a wall round the outside of the city (just past the outermost road) so players can't walk, drive or jump off the edge of the map.")]
	public bool cityLimitWall = true;

	[Range(4f, 30f)]
	[Tooltip("Height of the visible wall in metres. An invisible barrier above it goes up much higher.")]
	public float cityLimitWallHeight = 11f;

	private const float WallGap = 1.6f;

	private const float WallThick = 1.2f;

	private const int IgnoreRaycastLayer = 2;

	private const float Cell = 3.5f;

	private const float FacadeTile = 28f;

	private static readonly Vector3[] Normals = new Vector3[4]
	{
		Vector3.back,
		Vector3.right,
		Vector3.forward,
		Vector3.left
	};

	[Header("Districts")]
	[Tooltip("Split the city into Downtown (neutral, around the apartment), the Subs, the Slums and Rich: each its own look, level requirement, bosses and facilities (police, hospital, hotel, jail; the casino in Rich; houses for sale).")]
	public bool districts = true;

	private ZoneId[,] _zones;

	private readonly Dictionary<Vector2Int, FacilityPlan> _facilityBlocks = new Dictionary<Vector2Int, FacilityPlan>();

	private readonly Dictionary<Vector2Int, RoomKind> _blockShopKind = new Dictionary<Vector2Int, RoomKind>();

	private System.Random _drng;

	private Material _zoneTrim;

	private float _zoneTrimChance;

	private static readonly Color SubsGrass = new Color(0.16f, 0.3f, 0.12f);

	private static readonly Color SlumsRust = new Color(0.38f, 0.2f, 0.1f);

	private static readonly Color RichGold = new Color(1f, 0.78f, 0.32f);

	private static readonly (FacilityKind kind, ZoneId zone, int count)[] FacilityWants = new(FacilityKind, ZoneId, int)[19]
	{
		(FacilityKind.Police, ZoneId.Downtown, 1),
		(FacilityKind.Hospital, ZoneId.Downtown, 1),
		(FacilityKind.Hotel, ZoneId.Downtown, 1),
		(FacilityKind.Police, ZoneId.Subs, 1),
		(FacilityKind.Hospital, ZoneId.Subs, 1),
		(FacilityKind.Hotel, ZoneId.Subs, 1),
		(FacilityKind.Jail, ZoneId.Subs, 1),
		(FacilityKind.House, ZoneId.Subs, 3),
		(FacilityKind.Police, ZoneId.Slums, 1),
		(FacilityKind.Hospital, ZoneId.Slums, 1),
		(FacilityKind.Hotel, ZoneId.Slums, 1),
		(FacilityKind.Jail, ZoneId.Slums, 1),
		(FacilityKind.House, ZoneId.Slums, 2),
		(FacilityKind.Police, ZoneId.Rich, 1),
		(FacilityKind.Hospital, ZoneId.Rich, 1),
		(FacilityKind.Hotel, ZoneId.Rich, 1),
		(FacilityKind.Jail, ZoneId.Rich, 1),
		(FacilityKind.Casino, ZoneId.Rich, 1),
		(FacilityKind.House, ZoneId.Rich, 3)
	};

	private const float FoliageCell = 64f;

	private const float FoliageCullDistance = 240f;

	private readonly Dictionary<Vector2Int, CityMeshBuilder> _foliageCells = new Dictionary<Vector2Int, CityMeshBuilder>();

	private static readonly Color PoliceBlue = new Color(0.25f, 0.5f, 1f);

	private static readonly Color HospitalRed = new Color(1f, 0.22f, 0.25f);

	private static readonly Color HotelAmber = new Color(1f, 0.72f, 0.35f);

	private static readonly Color JailGrey = new Color(0.75f, 0.8f, 0.85f);

	private static readonly Color CasinoGold = new Color(1f, 0.8f, 0.3f);

	private static readonly Color HouseGreen = new Color(0.45f, 1f, 0.6f);

	private const float HotelLobbyH = 5f;

	private const float HotelFloorH = 3.5f;

	private const float HotelCorridorH = 2.9f;

	private const float HotelCorridorD = 2.1f;

	private const float HotelWallT = 0.15f;

	public const int HotelMaxFloors = 9;

	private const float HotelDoorW = 1f;

	private const float HotelDoorH = 2.2f;

	private Mesh _hotelDoorMesh;

	private Material[] _hotelDoorMats;

	private static readonly Color HscCyan = new Color(0.25f, 0.85f, 1f);

	private Vector2Int _hscBlock = new Vector2Int(-1, -1);

	private int _hideSignsDir = -1;

	private bool _dropLights;

	private const float RoomHeight = 5f;

	private const float WallT = 0.3f;

	private const float DoorW = 2.2f;

	private const float DoorH = 3f;

	private const float PartitionT = 0.2f;

	private System.Random _irng;

	private System.Random _srng;

	private Vector3 _spawnCenter;

	private Transform _propRoot;

	private int _acCount;

	private readonly List<Vector3> _doorways = new List<Vector3>();

	private readonly HashSet<Vector2Int> _interiorBlocks = new HashSet<Vector2Int>();

	private Vector2Int _spawnBlock = new Vector2Int(-1, -1);

	private Vector2Int _currentBlock;

	private bool _blockHasInterior;

	private bool _spawnBlockMissed;

	private int _shopIndex;

	private Mesh _doorMesh;

	private Material[] _doorMats;

	private static readonly RoomKind[] ShopKinds = new RoomKind[12]
	{
		RoomKind.GunShop,
		RoomKind.Store,
		RoomKind.NoodleBar,
		RoomKind.Pharmacy,
		RoomKind.Arcade,
		RoomKind.GunShop,
		RoomKind.Store,
		RoomKind.Club,
		RoomKind.Clinic,
		RoomKind.Pharmacy,
		RoomKind.Store,
		RoomKind.GunShop
	};

	private readonly int[] _staffedCount = new int[4];

	private int _shopSignDir = -1;

	private const float InteriorLightBoost = 2.4f;

	private readonly Dictionary<string, (Mesh mesh, Material[] mats)> _vehicleMeshes = new Dictionary<string, (Mesh, Material[])>();

	private Mesh _coneMesh;

	private CityTrafficSystem _trafficSystem;

	private float _lampLightChance = 0.3f;

	private Light _moon;

	[Range(0f, 6f)]
	[Tooltip("Mechanic shops in the city (where players customise and upgrade the cars they own).")]
	public int mechanicShops = 3;

	private static readonly Color MechanicOrange = new Color(1f, 0.55f, 0.2f);

	[Header("Wanted posters")]
	[Tooltip("Wanted posters around the city (kiosks, bus shelters, building walls, police stations) cycling through the unlocked bounties.")]
	public bool wantedPosters = true;

	private Transform _posterRoot;

	private int _posterCount;

	private Material _shelterGlass;

	[Header("Car Dealerships & Garages")]
	[Range(0f, 6f)]
	[Tooltip("Car dealerships in the city (where players buy their own cars).")]
	public int dealerships = 2;

	[Range(0f, 10f)]
	[Tooltip("Public garages in the city (where players store and take out their cars).")]
	public int publicGarages = 4;

	private const float LiftPitDepth = 3.6f;

	private readonly Dictionary<Vector2Int, RoomKind> _serviceBlocks = new Dictionary<Vector2Int, RoomKind>();

	private readonly int[] _serviceMade = new int[3];

	private readonly List<Vector3> _curbObstacles = new List<Vector3>();

	private readonly List<Vector4> _driveways = new List<Vector4>();

	private readonly List<Rect> _groundHoles = new List<Rect>();

	private Rect? _blockHole;

	private const float FenceLow = 1f;

	private const float FenceHigh = 1.85f;

	private bool _houseStyle;

	private Rect _lastFootprint;

	private Vector3 _fenceHole;

	private float _fenceHoleR;

	private static readonly Color[] SidingColors = new Color[8]
	{
		new Color(0.86f, 0.82f, 0.7f),
		new Color(0.62f, 0.72f, 0.78f),
		new Color(0.78f, 0.66f, 0.58f),
		new Color(0.72f, 0.77f, 0.62f),
		new Color(0.9f, 0.9f, 0.88f),
		new Color(0.58f, 0.55f, 0.62f),
		new Color(0.8f, 0.72f, 0.52f),
		new Color(0.5f, 0.56f, 0.6f)
	};

	private static readonly Color[] ShingleColors = new Color[5]
	{
		new Color(0.2f, 0.2f, 0.22f),
		new Color(0.3f, 0.2f, 0.16f),
		new Color(0.28f, 0.27f, 0.25f),
		new Color(0.16f, 0.22f, 0.2f),
		new Color(0.36f, 0.33f, 0.3f)
	};

	private const float FloorH = 3.5f;

	private const float LobbyH = 7f;

	private const float ShaftX = 1.25f;

	private const float ShaftZ0 = 14.25f;

	private const float ShaftZ1 = 16.75f;

	private const float ShaftWall = 0.25f;

	private const float CarHalf = 1.1f;

	private const float CarH = 2.5f;

	private const float CarDoorHalf = 0.6f;

	private const float CarDoorH = 2.2f;

	private const float CarCenterZ = 15.55f;

	private const float LandingDoorZ = 14.29f;

	private System.Random _trng;

	private CityElevator _elevator;

	private static Material _lampShade;

	private static Material _lampDiffuser;

	private static Material _lightPanel;

	private static readonly Regex WornToken = new Regex("_(aged|rusted|rust|worn|dirty)(?=_|$)", RegexOptions.IgnoreCase);

	private static readonly (CityCarFactory.Kind kind, float weight)[] CarMix = new(CityCarFactory.Kind, float)[7]
	{
		(CityCarFactory.Kind.Sedan, 0.28f),
		(CityCarFactory.Kind.Suv, 0.22f),
		(CityCarFactory.Kind.Hatchback, 0.17f),
		(CityCarFactory.Kind.Taxi, 0.1f),
		(CityCarFactory.Kind.Pickup, 0.08f),
		(CityCarFactory.Kind.Coupe, 0.08f),
		(CityCarFactory.Kind.Van, 0.07f)
	};

	public const string RootName = "Generated City";

	[Header("Materials (auto-created by the editor tools)")]
	public CityMaterialLibrary library;

	[Tooltip("Realistic: real-world night lighting, sparing neon. Stylized: saturated synthwave look.")]
	public CityLook look;

	[Header("Layout")]
	public int seed = 2077;

	[Range(2f, 24f)]
	public int blocksX = 10;

	[Range(2f, 24f)]
	public int blocksZ = 10;

	[Tooltip("Extra rings of simpler buildings around the core that fade into the fog as a distant skyline.")]
	[Range(0f, 6f)]
	public int outskirtRings = 3;

	[Range(30f, 120f)]
	public float blockSize = 64f;

	[Range(8f, 30f)]
	public float roadWidth = 16f;

	[Range(2f, 8f)]
	public float sidewalkWidth = 4.5f;

	[Header("Skyline")]
	[Range(8f, 60f)]
	public float minHeight = 14f;

	[Range(60f, 600f)]
	public float maxHeight = 240f;

	[Tooltip("Higher = heights drop off faster away from downtown.")]
	[Range(0.3f, 4f)]
	public float downtownFalloff = 1.4f;

	[Range(0f, 6f)]
	public int megaTowers = 3;

	[Range(0f, 3f)]
	public int plazas = 1;

	[Header("Detail")]
	[Range(0f, 1f)]
	public float signDensity = 0.8f;

	[Range(0f, 1f)]
	public float propDensity = 0.8f;

	[Range(0f, 1f)]
	public float neonTrimChance = 0.45f;

	[Range(0f, 600f)]
	public int maxPointLights = 220;

	public bool addColliders = true;

	[Tooltip("In play, merge the static buildings and street blocks into a few big meshes per area (far fewer draws in wide views).")]
	public bool mergeStaticGeometry = true;

	[Header("Interiors & Player")]
	[Tooltip("Enterable shops (noodle bar, arcade, club, clinic) in downtown buildings, besides the player's hideout.")]
	[Range(0f, 30f)]
	public int interiorCount = 12;

	[Tooltip("Spawn a player when Play starts (inside the hideout, or at the custom spawn point).")]
	public bool spawnPlayer = true;

	[Tooltip("Optional: your own player prefab. If empty, a first-person controller is created.")]
	public GameObject playerPrefab;

	[Tooltip("Optional: spawn here instead of inside the generated apartment.")]
	public Transform customSpawnPoint;

	[Tooltip("Build the residential tower with the player's apartment and a working elevator.")]
	public bool apartmentTower = true;

	[Range(6f, 40f)]
	public int towerFloors = 16;

	[Tooltip("Floor of the player's apartment (the lobby is floor 1).")]
	[Range(2f, 39f)]
	public int apartmentFloor = 10;

	[Header("Life")]
	[Tooltip("Ground cars per lane, per block length.")]
	[Range(0f, 2f)]
	public float groundTraffic = 0.5f;

	[Range(0f, 80f)]
	public int flyingLanes = 36;

	[Range(0f, 16f)]
	public int flyingCarsPerLane = 6;

	[Range(0f, 4f)]
	public int adBarges = 2;

	public bool monorail = true;

	[Range(0f, 24f)]
	public int searchlights = 8;

	[Header("Atmosphere")]
	public bool applyEnvironment = true;

	public bool rain = true;

	[Range(0.1f, 3f)]
	public float rainIntensity = 1f;

	[Range(0f, 0.01f)]
	public float fogDensity = 0.0019f;

	public Color fogColor = CityMaterialLibrary.DefaultHorizon;

	public bool createMoonLight = true;

	[Header("Lifecycle")]
	[Tooltip("Rebuild the city automatically when the scene opens / play mode starts.")]
	public bool generateOnEnable = true;

	[Tooltip("When off, generated objects are not saved into the scene (they are rebuilt deterministically).")]
	public bool saveGeneratedObjects;

	private Material DarkMetal;

	private Material ConcreteMat;

	private Material RoofMat;

	private Material RoadMat;

	private Material SidewalkMat;

	private Material PaintMat;

	private Material PaintYellowMat;

	private System.Random _rng;

	private CityMaterialLibrary _lib;

	private bool _ownsLibrary;

	private Transform _root;

	private Transform _buildings;

	private Transform _streets;

	private Transform _traffic;

	private Transform _lights;

	private Transform _fx;

	private int _lightBudget;

	private int _buildingCount;

	private float _pitch;

	private float _originX;

	private float _originZ;

	private int _nx;

	private int _nz;

	private readonly List<Vector4> _rooftops = new List<Vector4>();

	private readonly HashSet<int> _monorailRoadsX = new HashSet<int>();

	private readonly HashSet<int> _monorailRoadsZ = new HashSet<int>();

	private readonly List<UnityEngine.Object> _generatedAssets = new List<UnityEngine.Object>();

	private readonly CityCollisionBuilder _solid = new CityCollisionBuilder();

	private readonly CityCollisionBuilder _streetSolid = new CityCollisionBuilder();

	private readonly List<LightRequest> _lightRequests = new List<LightRequest>();

	private const float Curb = 0.2f;

	private Material GraniteMat
	{
		get
		{
			if (!(_graniteMat != null))
			{
				return _graniteMat = ((Props != null && Props.concreteDark != null) ? Props.concreteDark : DistrictMaterials.Lit(new Color(0.17f, 0.17f, 0.18f), 0f, 0.5f));
			}
			return _graniteMat;
		}
	}

	private Material IronMat
	{
		get
		{
			if (!(_ironMat != null))
			{
				return _ironMat = DistrictMaterials.Lit(new Color(0.11f, 0.11f, 0.12f), 0.7f);
			}
			return _ironMat;
		}
	}

	private Material TankWood
	{
		get
		{
			if (!(_tankWood != null))
			{
				return _tankWood = ResidentialMaterials.Get(ResidentialMaterials.Kind.FenceBoards, new Color(0.46f, 0.36f, 0.27f), 0.1f);
			}
			return _tankWood;
		}
	}

	public Rect PlayableBounds
	{
		get
		{
			float num = blockSize + 2f * sidewalkWidth + roadWidth;
			float num2 = (float)(blocksX + 2 * outskirtRings) * num * 0.5f + roadWidth * 0.5f + 1.6f;
			float num3 = (float)(blocksZ + 2 * outskirtRings) * num * 0.5f + roadWidth * 0.5f + 1.6f;
			return new Rect(0f - num2, 0f - num3, num2 * 2f, num3 * 2f);
		}
	}

	private bool WordSigns
	{
		get
		{
			if (Realistic && _lib != null)
			{
				return _lib.wordSigns;
			}
			return false;
		}
	}

	private bool HDTrees
	{
		get
		{
			if (Realistic && _lib != null && _lib.hdLook && _lib.treeBark != null)
			{
				return _lib.treeLeaves != null;
			}
			return false;
		}
	}

	private Material SteelMat
	{
		get
		{
			if (!(Props != null) || !(Props.brushedSteel != null))
			{
				return DarkMetal;
			}
			return Props.brushedSteel;
		}
	}

	private Material LinenMat
	{
		get
		{
			if (!(Props != null) || !(Props.linen != null))
			{
				return Mt(new Color(0.9f, 0.9f, 0.88f));
			}
			return Props.linen;
		}
	}

	private Material GlassMat
	{
		get
		{
			CityRuntimeMaterials.Ensure();
			return CityRuntimeMaterials.GlassClear;
		}
	}

	public CitySpawnPoint SpawnPoint { get; private set; }

	public Vector3 FallbackSpawnPosition { get; private set; }

	public Quaternion FallbackSpawnRotation { get; private set; } = Quaternion.identity;

	private Transform PropRoot
	{
		get
		{
			if (_propRoot == null)
			{
				_propRoot = new GameObject("Street Props").transform;
				_propRoot.SetParent(_streets, worldPositionStays: false);
			}
			return _propRoot;
		}
	}

	private Material IFloor
	{
		get
		{
			if (!(_lib.interiorFloor != null))
			{
				return _lib.sidewalk;
			}
			return _lib.interiorFloor;
		}
	}

	private Material IWall
	{
		get
		{
			if (!(_lib.interiorWall != null))
			{
				return ConcreteMat;
			}
			return _lib.interiorWall;
		}
	}

	private Material ICeil
	{
		get
		{
			if (!(_lib.interiorCeiling != null))
			{
				return DarkMetal;
			}
			return _lib.interiorCeiling;
		}
	}

	private Material IWood
	{
		get
		{
			if (!(_lib.wood != null))
			{
				return DarkMetal;
			}
			return _lib.wood;
		}
	}

	private Transform PosterRoot
	{
		get
		{
			if (_posterRoot == null)
			{
				_posterRoot = new GameObject("Wanted Posters").transform;
				_posterRoot.SetParent(_streets, worldPositionStays: false);
			}
			return _posterRoot;
		}
	}

	private Material ShelterGlass
	{
		get
		{
			if (_shelterGlass != null)
			{
				return _shelterGlass;
			}
			_shelterGlass = new Material(Shader.Find("Universal Render Pipeline/Lit"))
			{
				name = "Shelter Glass",
				hideFlags = HideFlags.DontSave
			};
			_shelterGlass.SetColor("_BaseColor", new Color(0.62f, 0.75f, 0.8f, 0.22f));
			_shelterGlass.SetFloat("_Smoothness", 0.95f);
			_shelterGlass.SetFloat("_Metallic", 0f);
			CityMaterialLibrary.Transparent(_shelterGlass, additive: false, twoSided: true);
			return _shelterGlass;
		}
	}

	public CityElevator Elevator => _elevator;

	private CityPropLibrary Props
	{
		get
		{
			if (!(_lib != null) || !(_lib.props != null))
			{
				return null;
			}
			return _lib.props;
		}
	}

	private bool Realistic => look == CityLook.Realistic;

	public Transform GeneratedRoot => base.transform.Find("Generated City");

	public float CityHalfExtent => (float)blocksX * (blockSize + 2f * sidewalkWidth + roadWidth) * 0.5f;

	public Rect CoreBounds
	{
		get
		{
			float num = blockSize + 2f * sidewalkWidth + roadWidth;
			return new Rect((float)(-blocksX) * num * 0.5f, (float)(-blocksZ) * num * 0.5f, (float)blocksX * num, (float)blocksZ * num);
		}
	}

	public event Action<CyberpunkCityGenerator> Generated;

	private float AR()
	{
		return (float)_arng.NextDouble();
	}

	private float AR(float a, float b)
	{
		return a + (b - a) * (float)_arng.NextDouble();
	}

	private int FacadeStyle(Material facade)
	{
		return Mathf.Max(0, Array.IndexOf(_lib.facades, facade)) / 2;
	}

	private void Architecture(CityMeshBuilder b, List<Tier> tiers, Material facade, float baseY, bool detailed, bool[] street, Room room, float height)
	{
		if (!Realistic || _houseStyle)
		{
			return;
		}
		Vector2 c = tiers[0].c;
		_arng = new System.Random(seed * 977 + Mathf.RoundToInt(c.x * 7.3f) * 7919 + Mathf.RoundToInt(c.y * 3.1f) * 104729);
		int num = FacadeStyle(facade);
		bool flag = num == 1 || num == 3;
		ZoneId zoneId = ZoneOfBlock(_currentBlock.x, _currentBlock.y);
		Material concreteMat = ConcreteMat;
		Material mat = (flag ? DarkMetal : concreteMat);
		for (int i = 0; i < tiers.Count; i++)
		{
			Tier t = tiers[i];
			if (t.round)
			{
				continue;
			}
			float num2 = t.y1 - t.y0;
			float y = t.y0;
			for (int j = -1; j <= 1; j += 2)
			{
				for (int k = -1; k <= 1; k += 2)
				{
					Vector3 center = new Vector3(t.c.x + (float)j * t.size.x * 0.5f, 0f, t.c.y + (float)k * t.size.y * 0.5f) + new Vector3((float)(-j) * 0.175f, (y + t.y1) * 0.5f, (float)(-k) * 0.175f);
					b.AddBox(center, new Vector3(0.55f, t.y1 - y, 0.55f), mat);
				}
			}
			if (flag)
			{
				Ring(b, t, t.y1 - 0.35f, t.y1, 0.18f, DarkMetal);
			}
			else
			{
				Ring(b, t, t.y1 - 0.55f, t.y1, 0.38f, concreteMat);
				Ring(b, t, t.y1 - 0.8f, t.y1 - 0.55f, 0.16f, concreteMat);
			}
			if (flag)
			{
				GlassFins(b, t, (i == 0) ? Mathf.Min(t.y1 - 1f, baseY + 7f) : t.y0);
			}
			else if (detailed && num2 < 64f)
			{
				float num3 = ((num == 2) ? 0.35f : 0.58f);
				int num4 = ((i == 0) ? 2 : Mathf.CeilToInt((t.y0 - baseY) / 3.5f));
				for (int l = 0; l < 4; l++)
				{
					if (i == 0 && !street[l])
					{
						continue;
					}
					Face(t, l, out var center2, out var normal, out var right, out var width);
					int num5 = num4;
					while (true)
					{
						float num6 = baseY + (float)num5 * 3.5f + num3 - 0.05f;
						if (num6 > t.y1 - 1.2f)
						{
							break;
						}
						if (!(num6 < t.y0 + 0.2f))
						{
							b.AddBox(center2 + normal * 0.035f + Vector3.up * num6, AxisSize(right, normal, width - 0.9f, 0.09f, 0.07f), concreteMat);
						}
						num5++;
					}
				}
			}
			if (i != 0)
			{
				continue;
			}
			for (int m = 0; m < 4; m++)
			{
				if (street[m] && (room == null || m != room.dir))
				{
					Face(t, m, out var center3, out var normal2, out var right2, out var width2);
					b.AddBox(center3 + normal2 * 0.04f + Vector3.up * (t.y0 + 0.15f), AxisSize(right2, normal2, width2 - 0.9f, 0.3f, 0.08f), GraniteMat);
				}
			}
			if (num2 > 10.5f)
			{
				Ring(b, t, baseY + 7f, baseY + 7.32f, flag ? 0.1f : 0.14f, flag ? DarkMetal : concreteMat);
			}
			if (!detailed)
			{
				continue;
			}
			int num7;
			if (!flag)
			{
				if (zoneId != ZoneId.Slums && zoneId != ZoneId.Downtown)
				{
					num7 = ((zoneId == ZoneId.Subs) ? 1 : 0);
					if (num7 == 0)
					{
						goto IL_04a1;
					}
				}
				else
				{
					num7 = 1;
				}
				if (num2 > 13f && num2 < 48f && AR() < 0.5f)
				{
					FireEscape(b, t, baseY, street, room);
				}
			}
			else
			{
				num7 = 0;
			}
			goto IL_04a1;
			IL_04a1:
			if (!flag && (zoneId == ZoneId.Rich || zoneId == ZoneId.Downtown) && num2 > 13f && num2 < 75f && AR() < 0.35f)
			{
				Balconies(b, t, baseY, street, room);
			}
			if (num7 != 0 && num == 0 && AR() < 0.45f)
			{
				WindowUnits(b, t, baseY, street);
			}
		}
		Tier tier = tiers[tiers.Count - 1];
		if (tier.round || !(tier.size.x >= 10f) || !(tier.size.y >= 10f) || !(height > 12f))
		{
			return;
		}
		Vector3 vector = new Vector3(tier.c.x + ((AR() < 0.5f) ? (-1f) : 1f) * (tier.size.x * 0.5f - 3.2f), tier.y1, tier.c.y + ((AR() < 0.5f) ? (-1f) : 1f) * (tier.size.y * 0.5f - 3f));
		b.AddBox(vector + Vector3.up * 1.45f, new Vector3(3.6f, 2.9f, 3f), 0f, concreteMat, DarkMetal, null, new Vector2(2f, 2f), Vector2.zero);
		b.AddBox(vector + Vector3.up * 2.95f, new Vector3(3.9f, 0.12f, 3.3f), DarkMetal);
		_solid.AddBox(vector + Vector3.up * 1.45f, new Vector3(3.6f, 2.9f, 3f));
		if (!flag && height > 16f && height < 70f && AR() < 0.4f)
		{
			Vector3 at = new Vector3(tier.c.x + AR(-1f, 1f) * (tier.size.x * 0.5f - 4f), tier.y1, tier.c.y + AR(-1f, 1f) * (tier.size.y * 0.5f - 4f));
			if (Vector3.Distance(new Vector3(at.x, 0f, at.z), new Vector3(vector.x, 0f, vector.z)) > 5f)
			{
				WaterTower(b, at);
			}
		}
	}

	private void GlassFins(CityMeshBuilder b, Tier t, float fy0)
	{
		float num = t.y1 - 0.35f;
		if (num - fy0 < 1f)
		{
			return;
		}
		for (int i = 0; i < 4; i++)
		{
			Face(t, i, out var center, out var normal, out var right, out var width);
			int num2 = Mathf.RoundToInt(width / 3.5f);
			for (int j = 1; j < num2; j++)
			{
				float num3 = (0f - width) * 0.5f + (float)j * 3.5f;
				b.AddBox(center + right * num3 + normal * 0.11f + Vector3.up * ((fy0 + num) * 0.5f), AxisSize(right, normal, 0.1f, num - fy0, 0.22f), DarkMetal);
			}
		}
	}

	private void Ring(CityMeshBuilder b, Tier t, float y0, float y1, float depth, Material m)
	{
		float y2 = y1 - y0;
		float y3 = (y0 + y1) * 0.5f;
		float num = t.size.x * 0.5f;
		float num2 = t.size.y * 0.5f;
		b.AddBox(new Vector3(t.c.x, y3, t.c.y - num2 - depth * 0.5f), new Vector3(t.size.x + depth * 2f, y2, depth), m);
		b.AddBox(new Vector3(t.c.x, y3, t.c.y + num2 + depth * 0.5f), new Vector3(t.size.x + depth * 2f, y2, depth), m);
		b.AddBox(new Vector3(t.c.x - num - depth * 0.5f, y3, t.c.y), new Vector3(depth, y2, t.size.y), m);
		b.AddBox(new Vector3(t.c.x + num + depth * 0.5f, y3, t.c.y), new Vector3(depth, y2, t.size.y), m);
	}

	private void FireEscape(CityMeshBuilder b, Tier t, float baseY, bool[] street, Room room)
	{
		int num = -1;
		for (int i = 0; i < 4; i++)
		{
			if (street[i] && (room == null || i != room.dir) && (num < 0 || AR() < 0.4f))
			{
				num = i;
			}
		}
		if (num < 0)
		{
			return;
		}
		Face(t, num, out var center, out var normal, out var right, out var width);
		int num2 = Mathf.RoundToInt(width / 3.5f);
		if (num2 < 3)
		{
			return;
		}
		int num3 = ((AR() < 0.5f) ? 1 : (num2 - 3));
		float num4 = (0f - width) * 0.5f + (float)num3 * 3.5f + 0.25f;
		float num5 = num4 + 7f - 0.5f;
		float num6 = (num4 + num5) * 0.5f;
		float num7 = num5 - num4;
		Material ironMat = IronMat;
		int num8 = Mathf.FloorToInt((t.y1 - 1.5f - baseY) / 3.5f);
		int num9 = 0;
		for (int j = 2; j <= num8; j++)
		{
			float num10 = baseY + (float)j * 3.5f + 0.02f;
			Vector3 vector = center + right * num6 + normal * 0.625f + Vector3.up * num10;
			b.AddBox(vector, AxisSize(right, normal, num7, 0.06f, 1.25f), ironMat);
			b.AddBox(vector + normal * 0.625f + Vector3.up * 0.98f, AxisSize(right, normal, num7, 0.05f, 0.05f), ironMat);
			b.AddBox(vector + normal * 0.625f + Vector3.up * 0.5f, AxisSize(right, normal, num7, 0.03f, 0.03f), ironMat);
			for (int k = -1; k <= 1; k += 2)
			{
				b.AddBox(center + right * (num6 + (float)k * num7 * 0.5f) + normal * 0.625f + Vector3.up * (num10 + 0.5f), AxisSize(right, normal, 0.04f, 1f, 1.25f), ironMat);
			}
			for (int l = 0; l <= 4; l++)
			{
				b.AddBox(center + right * (num4 + num7 * (float)l / 4f) + normal * 1.25f + Vector3.up * (num10 + 0.5f), new Vector3(0.04f, 1f, 0.04f), ironMat);
			}
			for (int m = -1; m <= 1; m += 2)
			{
				OrientedBox(b, center + right * (num6 + (float)m * num7 * 0.4f) + normal * 0.5625f + Vector3.up * (num10 - 0.45f), right, (normal + Vector3.up).normalized, new Vector3(0.05f, 0.05f, 1.25f), ironMat);
			}
			if (j < num8)
			{
				float num11 = ((num9 == 0) ? (num4 + 0.3f) : (num5 - 0.3f));
				float num12 = ((num9 == 0) ? (num11 + 3.5f) : (num11 - 3.5f));
				Vector3 vector2 = center + right * num11 + normal * 0.775f + Vector3.up * num10;
				Vector3 vector3 = center + right * num12 + normal * 0.775f + Vector3.up * (num10 + 3.5f);
				Vector3 normalized = (vector3 - vector2).normalized;
				OrientedBox(b, (vector2 + vector3) * 0.5f, normalized, Vector3.Cross(normalized, normal).normalized * ((Vector3.Dot(Vector3.Cross(normalized, normal), Vector3.up) < 0f) ? (-1f) : 1f), new Vector3(Vector3.Distance(vector2, vector3), 0.06f, 0.7f), ironMat);
				OrientedBox(b, (vector2 + vector3) * 0.5f + normal * 0.35f + Vector3.up * 0.9f, normalized, Vector3.up, new Vector3(Vector3.Distance(vector2, vector3), 0.04f, 0.04f), ironMat);
				num9 ^= 1;
			}
		}
		if (num8 >= 2)
		{
			float num13 = baseY + 7f;
			Vector3 vector4 = center + right * (num4 + 0.5f) + normal * 0.95f;
			for (int n = -1; n <= 1; n += 2)
			{
				b.AddBox(vector4 + right * ((float)n * 0.22f) + Vector3.up * (num13 - 1.4f), new Vector3(0.04f, 2.8f, 0.04f), ironMat);
			}
			for (int num14 = 0; num14 < 9; num14++)
			{
				b.AddBox(vector4 + Vector3.up * (num13 - 2.7f + (float)num14 * 0.3f), AxisSize(right, normal, 0.44f, 0.03f, 0.03f), ironMat);
			}
		}
	}

	private void Balconies(CityMeshBuilder b, Tier t, float baseY, bool[] street, Room room)
	{
		int num = -1;
		for (int i = 0; i < 4; i++)
		{
			if (street[i] && (room == null || i != room.dir) && (num < 0 || AR() < 0.5f))
			{
				num = i;
			}
		}
		if (num < 0)
		{
			return;
		}
		Face(t, num, out var center, out var normal, out var right, out var width);
		int num2 = Mathf.RoundToInt(width / 3.5f);
		if (num2 < 3)
		{
			return;
		}
		Material concreteMat = ConcreteMat;
		bool flag = AR() < 0.5f;
		Material mat = (flag ? _lib.darkGlass : IronMat);
		int num3 = ((num2 < 6 || !(AR() < 0.6f)) ? 1 : 2);
		for (int j = 0; j < num3; j++)
		{
			int num4 = ((num3 == 1) ? (num2 / 2) : ((j == 0) ? 1 : (num2 - 2)));
			float num5 = (0f - width) * 0.5f + ((float)num4 + 0.5f) * 3.5f;
			int num6 = Mathf.FloorToInt((t.y1 - 2f - baseY) / 3.5f);
			for (int k = 2; k <= num6; k++)
			{
				float num7 = baseY + (float)k * 3.5f;
				Vector3 vector = center + right * num5 + normal * 0.65f + Vector3.up * (num7 - 0.07f);
				b.AddBox(vector, AxisSize(right, normal, 3.2f, 0.16f, 1.3f), concreteMat);
				if (flag)
				{
					b.AddBox(vector + normal * 0.62f + Vector3.up * 0.55f, AxisSize(right, normal, 3.18f, 0.95f, 0.03f), mat);
					for (int l = -1; l <= 1; l += 2)
					{
						b.AddBox(vector + right * ((float)l * 1.58f) + normal * 0.02f + Vector3.up * 0.55f, AxisSize(right, normal, 0.03f, 0.95f, 1.22f), mat);
					}
					b.AddBox(vector + normal * 0.62f + Vector3.up * 1.04f, AxisSize(right, normal, 3.2f, 0.04f, 0.06f), IronMat);
				}
				else
				{
					b.AddBox(vector + normal * 0.62f + Vector3.up * 1.02f, AxisSize(right, normal, 3.2f, 0.05f, 0.05f), mat);
					for (int m = 0; m <= 8; m++)
					{
						b.AddBox(vector + right * (-1.55f + 3.1f * (float)m / 8f) + normal * 0.62f + Vector3.up * 0.55f, new Vector3(0.03f, 0.95f, 0.03f), mat);
					}
				}
			}
		}
	}

	private void WindowUnits(CityMeshBuilder b, Tier t, float baseY, bool[] street)
	{
		Material mat = DistrictMaterials.Lit(new Color(0.72f, 0.72f, 0.68f), 0.2f, 0.3f);
		Material mat2 = DistrictMaterials.Lit(new Color(0.2f, 0.2f, 0.2f), 0.4f, 0.3f);
		for (int i = 0; i < 4; i++)
		{
			if (!street[i])
			{
				continue;
			}
			Face(t, i, out var center, out var normal, out var right, out var width);
			int num = Mathf.RoundToInt(width / 3.5f);
			int num2 = Mathf.Min(12, Mathf.FloorToInt((t.y1 - 1.5f - baseY) / 3.5f));
			for (int j = 2; j <= num2; j++)
			{
				for (int k = 0; k < num; k++)
				{
					if (!(AR() > 0.18f))
					{
						float num3 = (0f - width) * 0.5f + ((float)k + 0.5f) * 3.5f + AR(-0.4f, 0.4f);
						Vector3 vector = center + right * num3 + normal * 0.24f + Vector3.up * (baseY + (float)j * 3.5f + 0.58f + 0.22f);
						b.AddBox(vector, AxisSize(right, normal, 0.68f, 0.42f, 0.48f), mat);
						b.AddBox(vector + normal * 0.245f, AxisSize(right, normal, 0.56f, 0.3f, 0.01f), mat2);
					}
				}
			}
		}
	}

	private void WaterTower(CityMeshBuilder b, Vector3 at)
	{
		float num = AR(2.6f, 3.6f);
		float num2 = AR(1.5f, 2f);
		float num3 = AR(3.2f, 4.2f);
		Material ironMat = IronMat;
		for (int i = -1; i <= 1; i += 2)
		{
			for (int j = -1; j <= 1; j += 2)
			{
				Vector3 center = at + new Vector3((float)i * num2 * 0.62f, num * 0.5f, (float)j * num2 * 0.62f);
				b.AddBox(center, new Vector3(0.18f, num, 0.18f), ironMat);
				_solid.AddBox(center, new Vector3(0.2f, num, 0.2f));
			}
		}
		b.AddBox(at + Vector3.up * (num - 0.1f), new Vector3(num2 * 1.9f, 0.2f, num2 * 1.9f), ironMat);
		b.AddPrism(at + Vector3.up * num, num2, num3, 16, TankWood, TankWood, new Vector2(ResidentialMaterials.Tile(ResidentialMaterials.Kind.FenceBoards), ResidentialMaterials.Tile(ResidentialMaterials.Kind.FenceBoards)), Vector2.zero);
		_solid.AddPrism(at + Vector3.up * num, num2, num3, 10);
		for (int k = 0; k < 4; k++)
		{
			b.AddPrism(at + Vector3.up * (num + 0.4f + (float)k * (num3 - 0.8f) / 3f), num2 + 0.03f, 0.06f, 16, ironMat, null, Vector2.one, Vector2.zero);
		}
		float num4 = num + num3;
		for (int l = 0; l < 5; l++)
		{
			float radius = Mathf.Lerp(num2 + 0.12f, 0.15f, (float)l / 4f);
			b.AddPrism(at + Vector3.up * (num4 + (float)l * 0.22f), radius, 0.22f, 16, DarkMetal, DarkMetal, Vector2.one, Vector2.zero);
		}
		b.AddBox(at + Vector3.up * (num4 + 1.25f), new Vector3(0.08f, 0.4f, 0.08f), ironMat);
	}

	private static void OrientedBox(CityMeshBuilder b, Vector3 c, Vector3 ax, Vector3 ay, Vector3 size, Material m)
	{
		ax = ax.normalized;
		ay = (ay - Vector3.Dot(ay, ax) * ax).normalized;
		Vector3 vector = Vector3.Cross(ax, ay);
		Vector3 vector2 = size * 0.5f;
		F(ax, vector2.x, vector, vector2.z, ay, vector2.y);
		F(-ax, vector2.x, -vector, vector2.z, ay, vector2.y);
		F(ay, vector2.y, ax, vector2.x, vector, vector2.z);
		F(-ay, vector2.y, -ax, vector2.x, vector, vector2.z);
		F(vector, vector2.z, ay, vector2.y, ax, vector2.x);
		F(-vector, vector2.z, -ay, vector2.y, ax, vector2.x);
		void F(Vector3 nrm, float hn, Vector3 u, float hu, Vector3 v, float hv)
		{
			Vector3 vector3 = c + nrm * hn;
			Vector3 a = vector3 - u * hu - v * hv;
			Vector3 b2 = vector3 + u * hu - v * hv;
			Vector3 c2 = vector3 + u * hu + v * hv;
			Vector3 d = vector3 - u * hu + v * hv;
			b.AddQuad(m, a, b2, c2, d, Vector2.zero, new Vector2(hu, 0f), new Vector2(hu, hv), new Vector2(0f, hv));
		}
	}

	private void BuildBoundary()
	{
		if (!cityLimitWall)
		{
			return;
		}
		Rect playableBounds = PlayableBounds;
		float num = cityLimitWallHeight;
		Material material = ((Props != null && Props.concreteDark != null) ? Props.concreteDark : ConcreteMat);
		Material m = ((Props != null && Props.metalPanels != null) ? Props.metalPanels : DarkMetal);
		Material m2 = HazardStripes();
		Material material2 = ((_lib.blinkRed != null && _lib.blinkRed.Length != 0) ? _lib.blinkRed[0] : _lib.taillight);
		Material mat = ((_lib.taillight != null) ? _lib.taillight : material2);
		Material material3 = LimitField();
		Transform parent = Child("City Limits");
		for (int i = 0; i < 4; i++)
		{
			Vector3 vector;
			Vector3 vector2;
			Vector3 vector3;
			switch (i)
			{
			case 0:
				vector = new Vector3(playableBounds.xMin, 0f, playableBounds.yMin);
				vector2 = new Vector3(playableBounds.xMax, 0f, playableBounds.yMin);
				vector3 = Vector3.forward;
				break;
			case 1:
				vector = new Vector3(playableBounds.xMax, 0f, playableBounds.yMin);
				vector2 = new Vector3(playableBounds.xMax, 0f, playableBounds.yMax);
				vector3 = Vector3.left;
				break;
			case 2:
				vector = new Vector3(playableBounds.xMax, 0f, playableBounds.yMax);
				vector2 = new Vector3(playableBounds.xMin, 0f, playableBounds.yMax);
				vector3 = Vector3.back;
				break;
			default:
				vector = new Vector3(playableBounds.xMin, 0f, playableBounds.yMax);
				vector2 = new Vector3(playableBounds.xMin, 0f, playableBounds.yMin);
				vector3 = Vector3.right;
				break;
			}
			Vector3 normalized = (vector2 - vector).normalized;
			float num2 = Vector3.Distance(vector, vector2);
			float yRotation = YRot(vector3);
			Vector3 vector4 = (vector + vector2) * 0.5f - vector3 * 0.6f;
			CityMeshBuilder cityMeshBuilder = new CityMeshBuilder();
			Vector3 size = ((i % 2 == 0) ? new Vector3(num2 + 2.4f, num, 1.2f) : new Vector3(1.2f, num, num2 + 2.4f));
			cityMeshBuilder.AddBox(vector4 + Vector3.up * (num * 0.5f), size, 0f, material, material, null, new Vector2(4f, 4f), Vector2.zero);
			Vector3 vector5 = (vector + vector2) * 0.5f + vector3 * 0.02f;
			AddPanel(cityMeshBuilder, m, vector5 + Vector3.up * (3.1f + (num - 3.6f) * 0.5f), vector3, num2, num - 3.6f, Vector2.zero, new Vector2(num2 / 3f, (num - 3.6f) / 3f));
			AddPanel(cityMeshBuilder, m2, vector5 + vector3 * 0.01f + Vector3.up * 2.7f, vector3, num2, 0.55f, Vector2.zero, new Vector2(num2 / 1.1f, 1f));
			Vector3 size2 = ((i % 2 == 0) ? new Vector3(num2, 0.9f, 0.7f) : new Vector3(0.7f, 0.9f, num2));
			cityMeshBuilder.AddBox((vector + vector2) * 0.5f + vector3 * 0.35f + Vector3.up * 0.45f, size2, 0f, ConcreteMat, ConcreteMat, null, new Vector2(3f, 3f), Vector2.zero);
			Vector3 size3 = ((i % 2 == 0) ? new Vector3(num2, 0.14f, 0.95f) : new Vector3(0.95f, 0.14f, num2));
			cityMeshBuilder.AddBox((vector + vector2) * 0.5f + vector3 * 0.47f + Vector3.up * 0.97f, size3, 0f, ConcreteMat, ConcreteMat, null, new Vector2(3f, 3f), Vector2.zero);
			Vector3 size4 = ((i % 2 == 0) ? new Vector3(num2 + 2.4f, 0.35f, 1.6f) : new Vector3(1.6f, 0.35f, num2 + 2.4f));
			cityMeshBuilder.AddBox(vector4 + Vector3.up * (num + 0.17f), size4, DarkMetal);
			Vector3 size5 = ((i % 2 == 0) ? new Vector3(num2, 0.08f, 0.08f) : new Vector3(0.08f, 0.08f, num2));
			cityMeshBuilder.AddBox(vector5 + vector3 * 0.2f + Vector3.up * (num - 0.1f), size5, mat);
			float num3 = 48f;
			int num4 = Mathf.Max(2, Mathf.RoundToInt(num2 / num3) + 1);
			for (int j = 0; j < num4; j++)
			{
				Vector3 vector6 = vector + normalized * (num2 * (float)j / (float)(num4 - 1)) + vector3 * 0.45f;
				cityMeshBuilder.AddBox(vector6 + Vector3.up * ((num + 3.5f) * 0.5f), new Vector3(1.3f, num + 3.5f, 1.3f), DarkMetal, yRotation);
				_streetSolid.AddBox(vector6 + Vector3.up * ((num + 3.5f) * 0.5f), new Vector3(1.32f, num + 3.5f, 1.32f), yRotation);
				cityMeshBuilder.AddBox(vector6 + Vector3.up * (num + 3.75f), new Vector3(0.5f, 0.5f, 0.5f), material2, yRotation);
				cityMeshBuilder.AddBox(vector6 + vector3 * 0.66f + Vector3.up * (num * 0.5f + 1.5f), new Vector3(0.6f, num - 3f, 0.04f), mat, yRotation);
			}
			for (float num5 = 6f; num5 < num2 - 3f; num5 += 6f)
			{
				cityMeshBuilder.AddBox(vector + normalized * num5 + vector3 * 0.05f + Vector3.up * (3.1f + (num - 3.6f) * 0.5f), new Vector3(0.18f, num - 3.6f, 0.1f), DarkMetal, yRotation);
			}
			if (material3 != null)
			{
				AddPanel(cityMeshBuilder, material3, (vector + vector2) * 0.5f - vector3 * 0.3f + Vector3.up * (num + 13f), vector3, num2, 24f, Vector2.zero, new Vector2(num2 / 24f, 3f));
			}
			GameObject gameObject = Commit(cityMeshBuilder, "City Limit Wall " + "SENW"[i], parent, Vector3.zero, castShadows: false);
			if (!(gameObject == null) && addColliders)
			{
				BoxCollider boxCollider = gameObject.AddComponent<BoxCollider>();
				Vector3 size6 = ((i % 2 == 0) ? new Vector3(num2 + 2.4f, num + 0.5f, 2.4f) : new Vector3(2.4f, num + 0.5f, num2 + 2.4f));
				boxCollider.center = vector4 - vector3 * 0.6f + Vector3.up * ((num + 0.5f) * 0.5f);
				boxCollider.size = size6;
				BoxCollider boxCollider2 = gameObject.AddComponent<BoxCollider>();
				boxCollider2.center = (vector + vector2) * 0.5f + vector3 * 0.47f + Vector3.up * 0.52f;
				boxCollider2.size = ((i % 2 == 0) ? new Vector3(num2, 1.04f, 0.95f) : new Vector3(0.95f, 1.04f, num2));
				GameObject obj = new GameObject("City Limit Barrier " + "SENW"[i]);
				obj.layer = 2;
				obj.transform.SetParent(parent, worldPositionStays: false);
				BoxCollider boxCollider3 = obj.AddComponent<BoxCollider>();
				boxCollider3.center = boxCollider.center + Vector3.up * 300f;
				boxCollider3.size = new Vector3(size6.x, 600f, size6.z);
			}
		}
		for (int k = 0; k < 4; k++)
		{
			Vector3 vector7 = Normals[(k + 2) % 4];
			float num6 = ((k % 2 == 0) ? playableBounds.width : playableBounds.height);
			int num7 = Mathf.Max(1, Mathf.RoundToInt(num6 / 48f));
			float num8 = num6 / (float)num7;
			for (float num9 = 0.18f; num9 < 0.95f; num9 += 0.32f)
			{
				float num10 = (Mathf.Floor(num9 * (float)num7) + 0.5f) * num8 / num6;
				LimitSign(parent, k switch
				{
					0 => new Vector3(playableBounds.xMin + num6 * num10, 0f, playableBounds.yMin), 
					1 => new Vector3(playableBounds.xMax, 0f, playableBounds.yMin + num6 * num10), 
					2 => new Vector3(playableBounds.xMax - num6 * num10, 0f, playableBounds.yMax), 
					_ => new Vector3(playableBounds.xMin, 0f, playableBounds.yMax - num6 * num10), 
				} + vector7 * 0.1f + Vector3.up * (num * 0.55f + 1.2f), vector7);
			}
		}
	}

	private Material LimitField()
	{
		if (_lib.holograms == null || _lib.holograms.Length == 0 || _lib.holograms[0] == null)
		{
			return null;
		}
		Material material = new Material(_lib.holograms[0])
		{
			name = "City Limit Field"
		};
		Color value = new Color(1f, 0.16f, 0.12f) * 0.55f;
		value.a = 0.35f;
		if (material.HasProperty("_BaseColor"))
		{
			material.SetColor("_BaseColor", value);
		}
		if (!saveGeneratedObjects)
		{
			material.hideFlags = HideFlags.DontSave;
		}
		_generatedAssets.Add(material);
		return material;
	}

	private Material HazardStripes()
	{
		Texture2D texture2D = new Texture2D(64, 64, TextureFormat.RGBA32, mipChain: true)
		{
			name = "Hazard Stripes",
			wrapMode = TextureWrapMode.Repeat,
			filterMode = FilterMode.Bilinear,
			anisoLevel = 4
		};
		Color32[] array = new Color32[4096];
		Color32 color = new Color32(214, 162, 18, byte.MaxValue);
		Color32 color2 = new Color32(18, 18, 20, byte.MaxValue);
		for (int i = 0; i < 64; i++)
		{
			for (int j = 0; j < 64; j++)
			{
				array[i * 64 + j] = (((j + i) / 32 % 2 == 0) ? color : color2);
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: false);
		Material material = new Material((Props != null && Props.paintYellow != null) ? Props.paintYellow : _lib.paint)
		{
			name = "Hazard Stripes"
		};
		if (material.HasProperty("_BaseMap"))
		{
			material.SetTexture("_BaseMap", texture2D);
		}
		if (material.HasProperty("_MainTex"))
		{
			material.SetTexture("_MainTex", texture2D);
		}
		if (material.HasProperty("_BaseColor"))
		{
			material.SetColor("_BaseColor", Color.white);
		}
		if (material.HasProperty("_BaseMap"))
		{
			material.SetTextureScale("_BaseMap", Vector2.one);
		}
		if (!saveGeneratedObjects)
		{
			texture2D.hideFlags = HideFlags.DontSave;
			material.hideFlags = HideFlags.DontSave;
		}
		_generatedAssets.Add(texture2D);
		_generatedAssets.Add(material);
		return material;
	}

	private void LimitSign(Transform parent, Vector3 center, Vector3 facing)
	{
		GameObject obj = new GameObject("City Limit Sign", typeof(RectTransform));
		obj.transform.SetParent(parent, worldPositionStays: false);
		obj.transform.SetPositionAndRotation(center, Quaternion.LookRotation(-facing, Vector3.up));
		RectTransform rectTransform = (RectTransform)obj.transform;
		rectTransform.sizeDelta = new Vector2(900f, 260f);
		rectTransform.localScale = Vector3.one * 0.01f;
		obj.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
		obj.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
		Color color = new Color(1f, 0.22f, 0.2f);
		DeviceUI.Img(rectTransform, new Color(0.02f, 0.02f, 0.025f, 0.95f), null, "Back").rectTransform.FillParent();
		DeviceUI.Img(rectTransform, color, DeviceUI.Border2, "Frame").rectTransform.FillParent();
		Text text = DeviceUI.Text(rectTransform, "CITY LIMIT", DeviceFonts.Heavy, 110, new Color(1f, 0.55f, 0.5f), TextAnchor.MiddleCenter, wrap: false, "Title");
		text.rectTransform.FillParent(10f, 10f, 10f, 90f);
		DeviceUI.AddGlow(text, color);
		DeviceUI.Text(rectTransform, DeviceUI.Track("NO ACCESS BEYOND THIS POINT"), DeviceFonts.Display, 36, color, TextAnchor.MiddleCenter, wrap: false, "Line").rectTransform.FillParent(10f, 175f, 10f, 20f);
	}

	private static float YRot(Vector3 n)
	{
		return Mathf.Atan2(n.x, n.z) * 57.29578f;
	}

	private static void Face(Tier t, int dir, out Vector3 center, out Vector3 normal, out Vector3 right, out float width)
	{
		normal = Normals[dir];
		right = Vector3.Cross(normal, Vector3.up);
		float num = ((dir % 2 == 0) ? (t.size.y * 0.5f) : (t.size.x * 0.5f));
		width = ((dir % 2 == 0) ? t.size.x : t.size.y);
		center = new Vector3(t.c.x, 0f, t.c.y) + normal * num;
	}

	private void BuildBuilding(Rect lot, Rect blockLots, float height, bool detailed)
	{
		bool[] array = new bool[4]
		{
			lot.yMin <= blockLots.yMin + 0.5f,
			lot.xMax >= blockLots.xMax - 0.5f,
			lot.yMax >= blockLots.yMax - 0.5f,
			lot.xMin <= blockLots.xMin + 0.5f
		};
		float num = (array[0] ? 0.2f : Rand(0.6f, 2.2f));
		float num2 = (array[1] ? 0.2f : Rand(0.6f, 2.2f));
		float num3 = (array[2] ? 0.2f : Rand(0.6f, 2.2f));
		float num4 = (array[3] ? 0.2f : Rand(0.6f, 2.2f));
		Rect fp = Rect.MinMaxRect(lot.xMin + num4, lot.yMin + num, lot.xMax - num2, lot.yMax - num3);
		fp = SnapFootprint(fp, array);
		if (fp.width < 7f || fp.height < 7f)
		{
			return;
		}
		_lastFootprint = fp;
		float num5 = Mathf.Min(fp.width, fp.height);
		height = Mathf.Min(height, num5 * 9f);
		CityMeshBuilder cityMeshBuilder = new CityMeshBuilder();
		List<Tier> list = new List<Tier>();
		Material facade = Pick(_lib.facades);
		if (_houseStyle)
		{
			facade = _lib.facades[0];
		}
		Vector2 uvOff = new Vector2((float)RandInt(0, 8) / 8f, (float)RandInt(0, 8) / 8f);
		float num6 = 0.2f;
		float num7 = num6 + height;
		if (detailed && height > 80f && num5 > 18f && Chance(0.3f))
		{
			float num8 = Rand(9f, 16f);
			list.Add(new Tier
			{
				c = fp.center,
				size = fp.size,
				y0 = num6,
				y1 = num6 + num8
			});
			float num9 = num5 * Rand(0.72f, 0.9f);
			list.Add(new Tier
			{
				c = fp.center,
				size = new Vector2(num9, num9),
				y0 = num6 + num8,
				y1 = num7,
				round = true,
				sides = Pick(new int[5] { 6, 8, 8, 12, 16 })
			});
		}
		else if (height > 40f && Chance(detailed ? 0.6f : 0.45f))
		{
			int num10 = ((height > 120f) ? RandInt(3, 5) : RandInt(2, 4));
			Vector2 vector = fp.size;
			Vector2 center = fp.center;
			float num11 = num6;
			float num12 = Rand(0.3f, 0.55f);
			for (int i = 0; i < num10; i++)
			{
				float num13 = ((i == 0) ? (height * num12) : ((num7 - num11) / (float)(num10 - i)));
				if (i == num10 - 1)
				{
					num13 = num7 - num11;
				}
				list.Add(new Tier
				{
					c = center,
					size = vector,
					y0 = num11,
					y1 = num11 + num13
				});
				num11 += num13;
				Vector2 lhs = new Vector2(SnapDown(vector.x * Rand(0.72f, 0.88f)), SnapDown(vector.y * Rand(0.72f, 0.88f)));
				lhs = Vector2.Max(lhs, new Vector2(7f, 7f));
				Vector2 vector2 = (vector - lhs) * 0.5f;
				center += new Vector2(Rand(0f - vector2.x, vector2.x), Rand(0f - vector2.y, vector2.y)) * 0.6f;
				vector = lhs;
			}
		}
		else
		{
			list.Add(new Tier
			{
				c = fp.center,
				size = fp.size,
				y0 = num6,
				y1 = num7
			});
		}
		Room room = (detailed ? PlanRoom(list[0], array) : null);
		float p = (detailed ? neonTrimChance : (neonTrimChance * 0.6f)) * (Realistic ? 0.25f : 1f);
		Material material = (Chance(p) ? Pick(_lib.neon) : null);
		if (_zoneTrim != null)
		{
			material = (Chance(_zoneTrimChance) ? _zoneTrim : ((material != null && Chance(0.5f)) ? material : null));
		}
		bool flag = material != null && Chance(0.5f);
		if (material != null && Chance(0.15f))
		{
			material = Pick(_lib.neonFlicker);
		}
		if (_houseStyle)
		{
			material = null;
			flag = false;
		}
		if (Realistic && material != null)
		{
			float num14 = ((material == _zoneTrim) ? 0.2f : 0.3f);
			if (Hash01(new Vector2Int(Mathf.RoundToInt(fp.center.x * 3f), Mathf.RoundToInt(fp.center.y * 3f))) > num14)
			{
				material = null;
			}
			flag = false;
		}
		for (int j = 0; j < list.Count; j++)
		{
			Tier t = list[j];
			if (j == 0 && room != null)
			{
				BuildShell(cityMeshBuilder, t, facade, uvOff, num6, room);
			}
			else
			{
				AddTier(cityMeshBuilder, t, facade, uvOff, num6, detailed);
			}
			if (material != null && (!Realistic || j == list.Count - 1))
			{
				if (Realistic && _lib.ledWarm != null)
				{
					material = ((Hash01(new Vector2Int(Mathf.RoundToInt(fp.center.x), Mathf.RoundToInt(fp.center.y))) < 0.5f) ? _lib.ledWarm : _lib.lampCool);
				}
				if (!t.round)
				{
					NeonBand(cityMeshBuilder, t, t.y1 - 0.9f, material);
				}
				else
				{
					cityMeshBuilder.AddPrism(new Vector3(t.c.x, t.y1 - 1.2f, t.c.y), t.Radius + 0.15f, 0.35f, t.sides, material, null, Vector2.one, Vector2.zero, StartAngle(t));
				}
				if (flag && !t.round)
				{
					CornerStrips(cityMeshBuilder, t, material);
				}
			}
		}
		Architecture(cityMeshBuilder, list, facade, num6, detailed, array, room, height);
		if (detailed)
		{
			WallPosters(list[0], array, room);
		}
		if (detailed)
		{
			if (!list[0].round)
			{
				for (int k = 0; k < 4; k++)
				{
					if (array[k] && (room == null || k != room.dir))
					{
						Face(list[0], k, out var center2, out var normal, out var right, out var width);
						FacadeUnits(center2, normal, right, width, list[0].y0, list[0].y1);
					}
				}
			}
			Signage(_houseStyle ? new CityMeshBuilder() : cityMeshBuilder, list[0], array, height, room?.dir ?? (-1));
			if (height > 30f)
			{
				FacadeBillboards(cityMeshBuilder, list, array);
			}
			if (height > 70f && Chance(0.35f * signDensity) && !list[list.Count - 1].round)
			{
				Ticker(cityMeshBuilder, list[list.Count - 1]);
			}
		}
		Rooftop(_houseStyle ? new CityMeshBuilder() : cityMeshBuilder, list[list.Count - 1], detailed, height, array);
		if (_houseStyle && !list[list.Count - 1].round)
		{
			HipRoof(cityMeshBuilder, list[list.Count - 1], list[list.Count - 1].y1 + (detailed ? 0.75f : (-0.25f)));
		}
		if (room != null)
		{
			FurnishRoom(cityMeshBuilder, room);
		}
		Vector3 pivot = new Vector3(fp.center.x, num6, fp.center.y);
		GameObject gameObject = Commit(cityMeshBuilder, (room != null) ? $"Building_{_buildingCount++:000} ({room.kind})" : $"Building_{_buildingCount++:000}", _buildings, pivot);
		if (gameObject == null)
		{
			return;
		}
		if (room != null)
		{
			List<Tier> list2 = new List<Tier>(list);
			Tier value = list2[0];
			value.y0 = room.yC;
			list2[0] = value;
			if (addColliders)
			{
				if (room.hotel != null)
				{
					AddHotelColliders(gameObject, list2, pivot, room);
				}
				else
				{
					AddColliders(gameObject, list2, pivot);
				}
			}
			FinishRoom(gameObject, room, pivot);
		}
		else if (addColliders)
		{
			AddColliders(gameObject, list, pivot);
		}
	}

	private static float SnapDown(float v)
	{
		return Mathf.Max(7f, Mathf.Floor(v / 3.5f) * 3.5f);
	}

	private static Rect SnapFootprint(Rect fp, bool[] street)
	{
		float num = fp.width - SnapDown(fp.width);
		if (num > 0f)
		{
			if (street[3] && !street[1])
			{
				fp.xMax -= num;
			}
			else if (street[1] && !street[3])
			{
				fp.xMin += num;
			}
			else
			{
				fp.xMin += num * 0.5f;
				fp.xMax -= num * 0.5f;
			}
		}
		float num2 = fp.height - SnapDown(fp.height);
		if (num2 > 0f)
		{
			if (street[0] && !street[2])
			{
				fp.yMax -= num2;
			}
			else if (street[2] && !street[0])
			{
				fp.yMin += num2;
			}
			else
			{
				fp.yMin += num2 * 0.5f;
				fp.yMax -= num2 * 0.5f;
			}
		}
		return fp;
	}

	private static float StartAngle(Tier t)
	{
		if (t.sides % 4 != 0)
		{
			return 0f;
		}
		return MathF.PI / (float)t.sides;
	}

	private void AddTier(CityMeshBuilder b, Tier t, Material facade, Vector2 uvOff, float baseY, bool parapet)
	{
		Vector2 uvOffset = new Vector2(uvOff.x, uvOff.y + (t.y0 - baseY) / 28f);
		if (t.round)
		{
			b.AddPrism(new Vector3(t.c.x, t.y0, t.c.y), t.Radius, t.y1 - t.y0, t.sides, facade, _lib.roof, new Vector2(28f, 28f), uvOffset, StartAngle(t));
			return;
		}
		b.AddBox(new Vector3(t.c.x, (t.y0 + t.y1) * 0.5f, t.c.y), new Vector3(t.size.x, t.y1 - t.y0, t.size.y), 0f, facade, (RoofMat != null) ? null : _lib.roof, null, new Vector2(28f, 28f), uvOffset);
		if (RoofMat != null)
		{
			FloorQuad(b, RoofMat, t.c.x - t.size.x * 0.5f, t.c.y - t.size.y * 0.5f, t.c.x + t.size.x * 0.5f, t.c.y + t.size.y * 0.5f, t.y1, 3f);
		}
		if (parapet)
		{
			float num = 1f;
			float num2 = 0.35f;
			float y = t.y1 + num * 0.5f;
			Material mat = (Realistic ? ConcreteMat : DarkMetal);
			b.AddBox(new Vector3(t.c.x, y, t.c.y - t.size.y * 0.5f + num2 * 0.5f), new Vector3(t.size.x, num, num2), mat);
			b.AddBox(new Vector3(t.c.x, y, t.c.y + t.size.y * 0.5f - num2 * 0.5f), new Vector3(t.size.x, num, num2), mat);
			b.AddBox(new Vector3(t.c.x - t.size.x * 0.5f + num2 * 0.5f, y, t.c.y), new Vector3(num2, num, t.size.y - num2 * 2f), mat);
			b.AddBox(new Vector3(t.c.x + t.size.x * 0.5f - num2 * 0.5f, y, t.c.y), new Vector3(num2, num, t.size.y - num2 * 2f), mat);
			if (Realistic)
			{
				Tier t2 = t;
				t2.size -= Vector2.one * (num2 + 0.06f) * 2f;
				Ring(b, t2, t.y1 + num, t.y1 + num + 0.08f, num2 + 0.12f, DarkMetal);
			}
		}
	}

	private void NeonBand(CityMeshBuilder b, Tier t, float y, Material m)
	{
		float num = 0.12f;
		float num2 = 0.28f;
		b.AddBox(new Vector3(t.c.x, y, t.c.y - t.size.y * 0.5f - num), new Vector3(t.size.x + 2f * num + num2, num2, num2), m);
		b.AddBox(new Vector3(t.c.x, y, t.c.y + t.size.y * 0.5f + num), new Vector3(t.size.x + 2f * num + num2, num2, num2), m);
		b.AddBox(new Vector3(t.c.x - t.size.x * 0.5f - num, y, t.c.y), new Vector3(num2, num2, t.size.y + 2f * num), m);
		b.AddBox(new Vector3(t.c.x + t.size.x * 0.5f + num, y, t.c.y), new Vector3(num2, num2, t.size.y + 2f * num), m);
	}

	private void CornerStrips(CityMeshBuilder b, Tier t, Material m)
	{
		float y = t.y1 - t.y0;
		for (int i = -1; i <= 1; i += 2)
		{
			for (int j = -1; j <= 1; j += 2)
			{
				b.AddBox(new Vector3(t.c.x + (float)i * (t.size.x * 0.5f + 0.05f), (t.y0 + t.y1) * 0.5f, t.c.y + (float)j * (t.size.y * 0.5f + 0.05f)), new Vector3(0.3f, y, 0.3f), m);
			}
		}
	}

	private void AddColliders(GameObject go, List<Tier> tiers, Vector3 pivot)
	{
		foreach (Tier tier in tiers)
		{
			BoxCollider boxCollider = go.AddComponent<BoxCollider>();
			Vector2 vector = (tier.round ? new Vector2(tier.Radius * 1.6f, tier.Radius * 1.6f) : tier.size);
			boxCollider.center = new Vector3(tier.c.x - pivot.x, (tier.y0 + tier.y1) * 0.5f - pivot.y, tier.c.y - pivot.z);
			boxCollider.size = new Vector3(vector.x, tier.y1 - tier.y0, vector.y);
		}
	}

	private static void AddPanel(CityMeshBuilder b, Material m, Vector3 center, Vector3 normal, float w, float h, Vector2 uvMin, Vector2 uvMax)
	{
		Vector3 normalized = Vector3.Cross(normal, Vector3.up).normalized;
		Vector3 up = Vector3.up;
		b.AddQuad(m, center - normalized * w * 0.5f - up * h * 0.5f, center + normalized * w * 0.5f - up * h * 0.5f, center + normalized * w * 0.5f + up * h * 0.5f, center - normalized * w * 0.5f + up * h * 0.5f, new Vector2(uvMin.x, uvMin.y), new Vector2(uvMax.x, uvMin.y), new Vector2(uvMax.x, uvMax.y), new Vector2(uvMin.x, uvMax.y));
	}

	private static void AddFrame(CityMeshBuilder b, Material m, Vector3 center, Vector3 normal, float w, float h, float t)
	{
		float yRotation = YRot(normal);
		Vector3 normalized = Vector3.Cross(normal, Vector3.up).normalized;
		b.AddBox(center + Vector3.up * (h * 0.5f), new Vector3(w + t, t, t), m, yRotation);
		b.AddBox(center - Vector3.up * (h * 0.5f), new Vector3(w + t, t, t), m, yRotation);
		b.AddBox(center + normalized * (w * 0.5f), new Vector3(t, h, t), m, yRotation);
		b.AddBox(center - normalized * (w * 0.5f), new Vector3(t, h, t), m, yRotation);
	}

	private (Vector2 min, Vector2 max) GlyphRow(int n, System.Random rng = null)
	{
		if (rng == null)
		{
			rng = _rng;
		}
		n = Mathf.Clamp(n, 1, 16);
		int num = rng.Next(0, 16);
		int num2 = rng.Next(0, 16 - n + 1);
		if (WordSigns)
		{
			return CitySignAtlas.Pick(n, vertical: false, num * 17 + num2);
		}
		return (min: new Vector2((float)num2 * 0.0625f, (float)num * 0.0625f), max: new Vector2((float)(num2 + n) * 0.0625f, (float)(num + 1) * 0.0625f));
	}

	private (Vector2 min, Vector2 max) GlyphColumn(int n, System.Random rng = null)
	{
		if (rng == null)
		{
			rng = _rng;
		}
		n = Mathf.Clamp(n, 1, 16);
		int num = rng.Next(0, 16);
		int num2 = rng.Next(0, 16 - n + 1);
		if (WordSigns)
		{
			return CitySignAtlas.Pick(n, vertical: true, num * 17 + num2);
		}
		return (min: new Vector2((float)num * 0.0625f, (float)num2 * 0.0625f), max: new Vector2((float)(num + 1) * 0.0625f, (float)(num2 + n) * 0.0625f));
	}

	private (Vector2 min, Vector2 max) AdCell(System.Random rng = null)
	{
		if (rng == null)
		{
			rng = _rng;
		}
		int num = rng.Next(0, 4);
		int num2 = rng.Next(0, 4);
		if (WordSigns)
		{
			num2 = 2 + num2 % 2;
		}
		return (min: new Vector2((float)num * 0.25f + 0.003f, (float)num2 * 0.25f + 0.003f), max: new Vector2((float)(num + 1) * 0.25f - 0.003f, (float)(num2 + 1) * 0.25f - 0.003f));
	}

	private (Vector2 min, Vector2 max) WideAd((Vector2 min, Vector2 max) ad)
	{
		if (!WordSigns)
		{
			return ad;
		}
		int num = (Mathf.FloorToInt(ad.min.x * 4f) + Mathf.FloorToInt(ad.min.y * 4f) * 4) % 4;
		float num2 = (float)(num % 2) * 0.5f;
		float num3 = (float)(num / 2) * 0.25f;
		return (min: new Vector2(num2 + 0.003f, num3 + 0.003f), max: new Vector2(num2 + 0.5f - 0.003f, num3 + 0.25f - 0.003f));
	}

	private Material Trim(Material neon, bool led = false)
	{
		if (!Realistic || neon == null)
		{
			return neon;
		}
		if (led)
		{
			if (!(_lib.ledWarm != null))
			{
				return _lib.lampWarm;
			}
			return _lib.ledWarm;
		}
		return DarkMetal;
	}

	private static (Vector2 min, Vector2 max) ShopUV(float w, float h)
	{
		return (min: Vector2.zero, max: new Vector2(w / 28f, h / 28f));
	}

	private Color SignColor(Material m)
	{
		int num = Array.IndexOf(_lib.signs, m);
		if (num < 0)
		{
			num = Array.IndexOf(_lib.neon, m);
		}
		if (num < 0)
		{
			return new Color(0.6f, 0.8f, 1f);
		}
		return CityTextures.NeonColors[num % CityTextures.NeonColors.Length];
	}

	private void Signage(CityMeshBuilder into, Tier t, bool[] street, float height, int entranceDir = -1)
	{
		if (t.round)
		{
			return;
		}
		float num = t.y1 - t.y0;
		CityMeshBuilder cityMeshBuilder = ((_hideSignsDir >= 0) ? new CityMeshBuilder() : null);
		for (int i = 0; i < 4; i++)
		{
			CityMeshBuilder cityMeshBuilder2 = ((i == _hideSignsDir) ? cityMeshBuilder : into);
			_dropLights = i == _hideSignsDir;
			if (!street[i])
			{
				continue;
			}
			Face(t, i, out var center, out var normal, out var right, out var width);
			center.y = t.y0;
			if (width < 6f)
			{
				continue;
			}
			if (num > 7f && Chance(0.85f))
			{
				float num2 = width - 1.2f;
				bool flag = Realistic && _lib.shopfront != null;
				(Vector2, Vector2) tuple = ShopUV(num2, 2.8f);
				if (Chance(0.5f))
				{
					(Vector2, Vector2) tuple2 = AdCell();
					Material m = Pick(_lib.billboards);
					if (flag)
					{
						m = _lib.shopfront;
						tuple2 = tuple;
					}
					if (i != entranceDir && !Shutter(center, normal, num2))
					{
						AddPanel(cityMeshBuilder2, m, center + normal * 0.06f + Vector3.up * 1.7f, normal, num2, 2.8f, tuple2.Item1, tuple2.Item2);
					}
				}
				else if (i != entranceDir && !Shutter(center, normal, num2))
				{
					if (flag)
					{
						AddPanel(cityMeshBuilder2, (_lib.shopfrontClosed != null) ? _lib.shopfrontClosed : _lib.shopfront, center + normal * 0.06f + Vector3.up * 1.7f, normal, num2, 2.8f, tuple.Item1, tuple.Item2);
					}
					else
					{
						AddPanel(cityMeshBuilder2, _lib.darkGlass, center + normal * 0.06f + Vector3.up * 1.7f, normal, num2, 2.8f, Vector2.zero, Vector2.one);
					}
				}
				cityMeshBuilder2.AddBox(center + normal * 0.9f + Vector3.up * 3.6f, new Vector3(num2 + 0.4f, 0.22f, 1.8f), DarkMetal, YRot(normal));
				Material material = Pick(_lib.neon);
				cityMeshBuilder2.AddBox(center + normal * 1.82f + Vector3.up * 3.47f, new Vector3(num2 + 0.4f, 0.12f, 0.12f), Trim(material, led: true), YRot(normal));
				if (Chance(0.3f))
				{
					AddPointLight(center + normal * 3f + Vector3.up * 2.5f, Realistic ? new Color(1f, 0.82f, 0.62f) : SignColor(material), 3f, 9f, "Shop Light");
				}
				if (Chance(0.75f * signDensity))
				{
					float num3 = Rand(0.9f, 1.6f);
					int num4 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(width - 2f, Rand(4f, 12f)) / num3), 2, 10);
					float num5 = (float)num4 * num3;
					Material m2 = Pick(_lib.signs);
					Vector3 vector = center + normal * 0.2f + Vector3.up * (4.4f + num3 * 0.5f) + right * Rand((0f - (width - num5)) * 0.4f, (width - num5) * 0.4f);
					bool flag2 = i == _shopSignDir && i == entranceDir;
					if (!flag2)
					{
						cityMeshBuilder2.AddBox(vector - normal * 0.1f, new Vector3(num5 + 0.4f, num3 + 0.3f, 0.2f), DarkMetal, YRot(normal));
					}
					(Vector2, Vector2) tuple3 = GlyphRow(num4);
					if (!flag2)
					{
						AddPanel(cityMeshBuilder2, m2, vector + normal * 0.02f, normal, num5, num3, tuple3.Item1, tuple3.Item2);
					}
					bool num6 = Chance(0.5f);
					Material neon = (num6 ? Pick(_lib.neon) : null);
					if (num6 && !flag2)
					{
						AddFrame(cityMeshBuilder2, Trim(neon), vector + normal * 0.05f, normal, num5 + 0.3f, num3 + 0.2f, 0.07f);
					}
				}
			}
			int num7 = Mathf.RoundToInt(Rand(0f, 2.4f) * signDensity);
			for (int j = 0; j < num7; j++)
			{
				if (!(num > 9f))
				{
					break;
				}
				float num8 = Rand(1.1f, 1.9f);
				float num9 = num8 - 0.2f;
				float num10 = Mathf.Min(16f, num - 6f);
				if (num10 < num9 * 2f)
				{
					break;
				}
				int num11 = Mathf.Clamp(Mathf.FloorToInt(Rand(num9 * 2f, num10) / num9), 2, 12);
				float num12 = (float)num11 * num9;
				float num13 = Rand((0f - width) * 0.5f + 1.2f, width * 0.5f - 1.2f);
				Vector3 vector2 = center + right * num13 + normal * (0.35f + num8 * 0.5f) + Vector3.up * (Rand(4.8f, 7f) + num12 * 0.5f);
				Material m3 = Pick(_lib.signs);
				cityMeshBuilder2.AddBox(vector2, new Vector3(0.36f, num12 + 0.3f, num8 + 0.2f), DarkMetal, YRot(normal));
				(Vector2, Vector2) tuple4 = GlyphColumn(num11);
				AddPanel(cityMeshBuilder2, m3, vector2 + right * 0.19f, right, num9, num12, tuple4.Item1, tuple4.Item2);
				AddPanel(cityMeshBuilder2, m3, vector2 - right * 0.19f, -right, num9, num12, tuple4.Item1, tuple4.Item2);
				Material m4 = (Chance(0.2f) ? Pick(_lib.neonFlicker) : Pick(_lib.neon));
				if (Realistic && Hash01(new Vector2Int(Mathf.RoundToInt(vector2.x * 2f), Mathf.RoundToInt(vector2.z * 2f))) > 0.25f)
				{
					m4 = DarkMetal;
				}
				AddFrame(cityMeshBuilder2, m4, vector2 + right * 0.2f, right, num8 + 0.15f, num12 + 0.25f, 0.08f);
				AddFrame(cityMeshBuilder2, m4, vector2 - right * 0.2f, -right, num8 + 0.15f, num12 + 0.25f, 0.08f);
				cityMeshBuilder2.AddBox(center + right * num13 + normal * 0.2f + Vector3.up * (vector2.y - num12 * 0.5f), new Vector3(0.12f, 0.12f, 0.5f), DarkMetal, YRot(normal));
				cityMeshBuilder2.AddBox(center + right * num13 + normal * 0.2f + Vector3.up * (vector2.y + num12 * 0.5f), new Vector3(0.12f, 0.12f, 0.5f), DarkMetal, YRot(normal));
				if (Chance(0.25f))
				{
					AddPointLight(vector2 + normal * 1.5f, SignColor(m3), 4f, 10f, "Sign Light");
				}
			}
			if (height > 35f && num > 25f && Chance(0.3f * signDensity))
			{
				float num14 = Rand(2.2f, 3.6f);
				int num15 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(num - 12f, Rand(12f, 40f)) / num14), 3, 14);
				float num16 = (float)num15 * num14;
				float num17 = Rand((0f - width) * 0.5f + num14, width * 0.5f - num14);
				Vector3 vector3 = center + right * num17 + normal * 0.15f + Vector3.up * (Rand(9f, Mathf.Max(9.5f, num - num16 - 2f)) + num16 * 0.5f);
				(Vector2, Vector2) tuple5 = GlyphColumn(num15);
				Material m5 = Pick(_lib.signs);
				cityMeshBuilder2.AddBox(vector3 - normal * 0.08f, new Vector3(num14 + 0.5f, num16 + 0.5f, 0.15f), DarkMetal, YRot(normal));
				AddPanel(cityMeshBuilder2, m5, vector3 + normal * 0.01f, normal, num14, num16, tuple5.Item1, tuple5.Item2);
			}
		}
		_dropLights = false;
	}

	private bool Shutter(Vector3 faceCenter, Vector3 n, float width)
	{
		CityPropLibrary props = Props;
		if (props == null || props.rollerShutterDoor == null || !NearSpawn(faceCenter, 180f) || SR() > 0.3f)
		{
			return false;
		}
		GameObject prefab = ((width > 4.5f && props.rollerShutterWindow != null && SR() < 0.5f) ? props.rollerShutterWindow : props.rollerShutterDoor);
		PlaceProp(prefab, PropRoot, faceCenter + n * 0.16f + Vector3.up * 0.2f, YRot(n), 0f, Mathf.Min(width, 5.2f), collide: false);
		return true;
	}

	private void FacadeBillboards(CityMeshBuilder b, List<Tier> tiers, bool[] street)
	{
		int num = 0;
		for (int i = 0; i < tiers.Count; i++)
		{
			if (num >= 2)
			{
				break;
			}
			Tier t = tiers[i];
			if (t.round)
			{
				continue;
			}
			float num2 = t.y1 - t.y0;
			for (int j = 0; j < 4; j++)
			{
				if (num >= 2)
				{
					break;
				}
				if (!street[j] || !Chance(0.4f * signDensity))
				{
					continue;
				}
				Face(t, j, out var center, out var normal, out var right, out var width);
				float num3 = Mathf.Min(Rand(8f, 20f), width * 0.85f, num2 * 0.6f);
				if (num3 < 6f)
				{
					continue;
				}
				float num4 = t.y0 + ((i == 0) ? 10f : 2f);
				float num5 = t.y1 - num3 - 2f;
				if (!(num5 < num4))
				{
					Vector3 vector = center + right * Rand((0f - (width - num3)) * 0.5f, (width - num3) * 0.5f) + normal * 0.55f + Vector3.up * (Rand(num4, num5) + num3 * 0.5f);
					float num6 = (Chance(0.5f) ? 1f : 0.5f);
					float num7 = num3;
					float num8 = num3 * num6;
					b.AddBox(vector - normal * 0.3f, new Vector3(num7 + 0.8f, num8 + 0.8f, 0.4f), DarkMetal, YRot(normal));
					(Vector2, Vector2) ad = AdCell();
					if (num6 < 0.75f)
					{
						ad = WideAd(ad);
					}
					Material m = Pick(_lib.billboards);
					AddPanel(b, m, vector - normal * 0.08f, normal, num7, num8, ad.Item1, ad.Item2);
					if (Chance(0.5f))
					{
						AddFrame(b, Trim(Pick(_lib.neon)), vector - normal * 0.05f, normal, num7 + 0.5f, num8 + 0.5f, 0.12f);
					}
					if (Chance(0.3f))
					{
						AddPointLight(vector + normal * 4f, Realistic ? new Color(0.9f, 0.92f, 1f) : new Color(0.7f, 0.6f, 1f), 8f, 18f, "Billboard Light");
					}
					num++;
				}
			}
		}
	}

	private void Ticker(CityMeshBuilder b, Tier t)
	{
		float num = Rand(2.2f, 3.2f);
		float num2 = t.y1 - Rand(4f, Mathf.Min(14f, (t.y1 - t.y0) * 0.5f));
		Material m = Pick(_lib.tickers);
		int num3 = RandInt(0, 16);
		float num4 = 0f;
		for (int i = 0; i < 4; i++)
		{
			Face(t, i, out var center, out var normal, out var _, out var width);
			float num5 = width / num * 0.0625f;
			AddPanel(b, m, center + normal * 0.2f + Vector3.up * num2, normal, width, num, new Vector2(num4, (float)num3 * 0.0625f), new Vector2(num4 + num5, (float)(num3 + 1) * 0.0625f));
			b.AddBox(center + normal * 0.08f + Vector3.up * num2, new Vector3(width, num + 0.4f, 0.2f), DarkMetal, YRot(normal));
			num4 += num5;
		}
	}

	private void Rooftop(CityMeshBuilder b, Tier t, bool detailed, float height, bool[] street)
	{
		float y = t.y1;
		Vector3 c = new Vector3(t.c.x, y, t.c.y);
		Vector2 half = (t.round ? (Vector2.one * t.Radius * 0.65f) : (t.size * 0.5f - Vector2.one * 1.8f));
		if (half.x < 1f || half.y < 1f)
		{
			half = Vector2.one;
		}
		if (detailed)
		{
			int num = RandInt(0, 5);
			for (int i = 0; i < num; i++)
			{
				Vector3 size = new Vector3(Rand(1.5f, 3.5f), Rand(1f, 2.2f), Rand(1.5f, 3.5f));
				Vector3 vector = RandomSpot(2f);
				Material mat = (Chance(0.5f) ? ConcreteMat : DarkMetal);
				float yRotation = (float)RandInt(0, 2) * 90f;
				b.AddBox(vector + Vector3.up * size.y * 0.5f, size, mat, yRotation);
				_solid.AddBox(vector + Vector3.up * size.y * 0.5f, size, yRotation);
			}
			if (height < 90f && Chance(0.3f))
			{
				Vector3 vector2 = RandomSpot(2.5f);
				b.AddBox(vector2 + Vector3.up * 0.75f, new Vector3(3.6f, 1.5f, 3.6f), DarkMetal);
				float radius = Rand(1.4f, 2f);
				float height2 = Rand(2.5f, 4f);
				b.AddPrism(vector2 + Vector3.up * 1.5f, radius, height2, 10, DarkMetal, DarkMetal, new Vector2(4f, 4f), Vector2.zero);
				_solid.AddBox(vector2 + Vector3.up * 0.75f, new Vector3(3.6f, 1.5f, 3.6f));
				_solid.AddPrism(vector2 + Vector3.up * 1.5f, radius, height2, 10);
			}
			if (!t.round && t.size.x > 22f && t.size.y > 22f && height > 60f && Chance(0.3f))
			{
				b.AddBox(c + Vector3.up * 0.2f, new Vector3(14f, 0.4f, 14f), ConcreteMat);
				for (int j = 0; j < 12; j++)
				{
					float f = (float)j * MathF.PI * 2f / 12f;
					b.AddBox(c + new Vector3(Mathf.Cos(f) * 6.2f, 0.5f, Mathf.Sin(f) * 6.2f), new Vector3(0.3f, 0.15f, 0.3f), _lib.lampCool);
				}
			}
			if (height < 60f && !t.round && Chance(0.35f * signDensity))
			{
				int num2 = -1;
				for (int k = 0; k < 4; k++)
				{
					if (street[k] && (num2 < 0 || Chance(0.5f)))
					{
						num2 = k;
					}
				}
				if (num2 >= 0)
				{
					Face(t, num2, out var center, out var normal, out var right, out var width);
					float num3 = Mathf.Min(width * 0.8f, Rand(8f, 14f));
					float num4 = Rand(1.5f, 3f);
					Vector3 vector3 = new Vector3(center.x, y + num4 + num3 * 0.5f, center.z) - normal * 1.5f;
					float[] array = new float[2]
					{
						(0f - num3) * 0.35f,
						num3 * 0.35f
					};
					foreach (float num5 in array)
					{
						b.AddBox(new Vector3(vector3.x, y + (num4 + num3 * 0.5f) * 0.5f, vector3.z) + right * num5 - normal * 0.6f, new Vector3(0.3f, num4 + num3 * 0.5f, 0.3f), DarkMetal);
						_solid.AddBox(new Vector3(vector3.x, y + (num4 + num3 * 0.5f) * 0.5f, vector3.z) + right * num5 - normal * 0.6f, new Vector3(0.32f, num4 + num3 * 0.5f, 0.32f));
					}
					b.AddBox(vector3 - normal * 0.25f, new Vector3(num3 + 0.6f, num3 + 0.6f, 0.35f), DarkMetal, YRot(normal));
					_solid.AddBox(vector3 - normal * 0.25f, new Vector3(num3 + 0.6f, num3 + 0.6f, 0.6f), YRot(normal));
					(Vector2, Vector2) tuple = AdCell();
					AddPanel(b, Pick(_lib.billboards), vector3, normal, num3, num3, tuple.Item1, tuple.Item2);
					AddPanel(b, Pick(_lib.billboards), vector3 - normal * 0.5f, -normal, num3, num3, tuple.Item1, tuple.Item2);
					if (Chance(0.6f))
					{
						AddFrame(b, Trim(Pick(_lib.neon)), vector3 + normal * 0.03f, normal, num3 + 0.4f, num3 + 0.4f, 0.12f);
					}
				}
			}
		}
		int num6 = ((height > 50f) ? RandInt(1, 4) : (Chance(0.3f) ? 1 : 0));
		if (!detailed)
		{
			num6 = ((height > 80f && Chance(0.6f)) ? 1 : 0);
		}
		for (int m = 0; m < num6; m++)
		{
			Vector3 vector4 = RandomSpot(0.5f);
			float num7 = Rand(5f, 12f + height * 0.12f);
			b.AddBox(vector4 + Vector3.up * num7 * 0.5f, new Vector3(0.25f, num7, 0.25f), DarkMetal);
			_solid.AddBox(vector4 + Vector3.up * num7 * 0.5f, new Vector3(0.27f, num7, 0.27f));
			b.AddBox(vector4 + Vector3.up * (num7 + 0.3f), new Vector3(0.6f, 0.6f, 0.6f), Pick(_lib.blinkRed));
		}
		if (height > 150f && Chance(0.6f))
		{
			float num8 = Rand(6f, 12f);
			float num9 = Rand(8f, 16f);
			float num10 = Rand(10f, 25f);
			b.AddBox(c + Vector3.up * (num8 * 0.5f), new Vector3(4f, num8, 4f), DarkMetal);
			b.AddBox(c + Vector3.up * (num8 + num9 * 0.5f), new Vector3(2f, num9, 2f), DarkMetal);
			b.AddBox(c + Vector3.up * (num8 + num9 + num10 * 0.5f), new Vector3(0.6f, num10, 0.6f), DarkMetal);
			b.AddBox(c + Vector3.up * (num8 + num9 + num10 + 0.4f), new Vector3(0.9f, 0.9f, 0.9f), Pick(_lib.blinkRed));
		}
		if (detailed && height > 110f)
		{
			_rooftops.Add(new Vector4(c.x, y, c.z, height));
		}
		Vector3 RandomSpot(float margin)
		{
			return c + new Vector3(Rand(0f - half.x + margin, half.x - margin), 0f, Rand(0f - half.y + margin, half.y - margin));
		}
	}

	private void BuildMegaTower(Rect lot, Rect block, bool hsc = false)
	{
		CityMeshBuilder cityMeshBuilder = new CityMeshBuilder();
		List<Tier> list = new List<Tier>();
		float num = 0.2f;
		float num2 = maxHeight * Rand(1.3f, 1.7f);
		Vector2 center = lot.center;
		int num3 = Pick(new int[4] { 3, 3, 1, 2 });
		Material facade = _lib.facades[Mathf.Min(_lib.facades.Length - 1, num3 * 2 + RandInt(0, 2))];
		Material facade2 = Pick(_lib.facades);
		Vector2 uvOff = new Vector2((float)RandInt(0, 8) / 8f, 0f);
		Material material = Pick(_lib.neon);
		Material neon = Pick(_lib.neon);
		float num4 = Rand(16f, 24f);
		Tier tier = new Tier
		{
			c = center,
			size = new Vector2(SnapDown(lot.width - 1f), SnapDown(lot.height - 1f)),
			y0 = num,
			y1 = num + num4
		};
		list.Add(tier);
		Room room = null;
		System.Random irng = _irng;
		if (hsc)
		{
			_irng = new System.Random(seed * 4973 + 211);
			room = PlanHscLobby(tier, HscLookToward());
			BuildShell(cityMeshBuilder, tier, facade2, uvOff, num, room);
			FurnishRoom(cityMeshBuilder, room);
			_irng = irng;
		}
		else
		{
			AddTier(cityMeshBuilder, tier, facade2, uvOff, num, parapet: true);
		}
		NeonBand(cityMeshBuilder, tier, tier.y1 - 1f, Trim(neon, led: true));
		int num5 = RandInt(3, 5);
		Vector2 size = new Vector2(SnapDown(Mathf.Min(lot.width, lot.height) * 0.78f), SnapDown(Mathf.Min(lot.width, lot.height) * Rand(0.6f, 0.78f)));
		float num6 = tier.y1;
		for (int i = 0; i < num5; i++)
		{
			float num7 = ((i == num5 - 1) ? (num + num2 - num6) : ((num + num2 - num6) * Rand(0.35f, 0.5f)));
			Tier tier2 = new Tier
			{
				c = center,
				size = size,
				y0 = num6,
				y1 = num6 + num7
			};
			list.Add(tier2);
			AddTier(cityMeshBuilder, tier2, facade, uvOff, num, parapet: false);
			if (Realistic)
			{
				GlassFins(cityMeshBuilder, tier2, tier2.y0);
			}
			else
			{
				CornerStrips(cityMeshBuilder, tier2, material);
			}
			NeonBand(cityMeshBuilder, tier2, tier2.y1 - 0.6f, Trim(neon, led: true));
			cityMeshBuilder.AddBox(new Vector3(center.x, tier2.y1 + 0.6f, center.y), new Vector3(size.x - 1.2f, 1f, size.y - 1.2f), _lib.lampCool);
			cityMeshBuilder.AddBox(new Vector3(center.x, tier2.y1 + 2.4f, center.y), new Vector3(size.x + 0.6f, 2.6f, size.y + 0.6f), DarkMetal);
			num6 = tier2.y1 + 3.7f;
			size = new Vector2(SnapDown(size.x * Rand(0.72f, 0.85f)), SnapDown(size.y * Rand(0.72f, 0.85f)));
			size = Vector2.Max(size, new Vector2(10.5f, 10.5f));
		}
		Tier tier3 = list[list.Count - 1];
		Ticker(cityMeshBuilder, list[1]);
		Ticker(cityMeshBuilder, tier3);
		Tier tier4 = (hsc ? HscCrown(cityMeshBuilder, list, center, num, num2, facade, uvOff, material) : tier3);
		Tier t = list[1];
		for (int j = 0; j < 4; j++)
		{
			if (Chance(0.6f))
			{
				Face(t, j, out var center2, out var normal, out var _, out var width);
				float num8 = width * 0.5f;
				float num9 = Mathf.Min(t.y1 - t.y0 - 10f, num8 * 2f);
				if (!(num9 < 10f))
				{
					Vector3 vector = center2 + normal * 0.6f + Vector3.up * (t.y0 + 6f + num9 * 0.5f);
					cityMeshBuilder.AddBox(vector - normal * 0.3f, new Vector3(num8 + 1f, num9 + 1f, 0.4f), DarkMetal, YRot(normal));
					(Vector2, Vector2) tuple = AdCell();
					AddPanel(cityMeshBuilder, Pick(_lib.billboards), vector - normal * 0.08f, normal, num8, num9, tuple.Item1, tuple.Item2);
					AddFrame(cityMeshBuilder, Trim(material), vector - normal * 0.04f, normal, num8 + 0.6f, num9 + 0.6f, 0.2f);
				}
			}
		}
		if (room != null)
		{
			_hideSignsDir = room.dir;
		}
		Signage(cityMeshBuilder, tier, new bool[4] { true, true, true, true }, num4, room?.dir ?? (-1));
		_hideSignsDir = -1;
		float y = tier4.y1;
		Vector3 vector2 = new Vector3(center.x, y, center.y);
		cityMeshBuilder.AddPrism(vector2, Mathf.Min(tier4.size.x, tier4.size.y) * 0.3f, 8f, 8, DarkMetal, DarkMetal, new Vector2(8f, 8f), Vector2.zero);
		cityMeshBuilder.AddPrism(vector2 + Vector3.up * 8f, 1.8f, 30f, 6, DarkMetal, DarkMetal, new Vector2(8f, 8f), Vector2.zero);
		cityMeshBuilder.AddPrism(vector2 + Vector3.up * 38f, 0.6f, 25f, 6, DarkMetal, DarkMetal, new Vector2(8f, 8f), Vector2.zero);
		cityMeshBuilder.AddBox(vector2 + Vector3.up * 63.5f, new Vector3(1.2f, 1.2f, 1.2f), Pick(_lib.blinkRed));
		for (int k = 0; k < 4; k++)
		{
			cityMeshBuilder.AddBox(vector2 + Vector3.up * (12f + (float)k * 7f), new Vector3(4.5f, 0.3f, 4.5f), Trim(material, led: true));
		}
		Vector3 pivot = new Vector3(center.x, num, center.y);
		GameObject gameObject = Commit(cityMeshBuilder, hsc ? $"MegaTower_{_buildingCount++:000} (HSC Headquarters)" : $"MegaTower_{_buildingCount++:000}", _buildings, pivot);
		if (gameObject != null && room != null)
		{
			List<Tier> list2 = new List<Tier>(list);
			Tier value = list2[0];
			value.y0 = room.yC;
			list2[0] = value;
			if (addColliders)
			{
				AddColliders(gameObject, list2, pivot);
			}
			_irng = new System.Random(seed * 4973 + 223);
			FinishRoom(gameObject, room, pivot);
			_irng = irng;
			FinishHsc(gameObject, room, center, y + 63.5f);
		}
		else if (gameObject != null && addColliders)
		{
			AddColliders(gameObject, list, pivot);
		}
		for (int l = 0; l < 2; l++)
		{
			Tier tier5 = list[Mathf.Clamp(list.Count - 1 - l, 1, list.Count - 1)];
			float num10 = Mathf.Max(tier5.size.x, tier5.size.y) * 0.75f + 6f + (float)l * 4f;
			float y2 = Mathf.Lerp(tier5.y0, tier5.y1, 0.55f);
			CityMeshBuilder cityMeshBuilder2 = new CityMeshBuilder();
			cityMeshBuilder2.AddPrism(Vector3.zero, num10, Rand(3f, 6f), 48, _lib.holograms[l % _lib.holograms.Length], null, new Vector2(num10 * 0.4f, 6f), Vector2.zero);
			GameObject obj = Commit(cityMeshBuilder2, "HoloRing", _fx, Vector3.zero, castShadows: false);
			obj.transform.position = new Vector3(center.x, y2, center.y);
			obj.transform.rotation = Quaternion.Euler(Rand(-6f, 6f), 0f, Rand(-6f, 6f));
			obj.AddComponent<CitySpinner>().spinSpeed = (float)((l % 2 == 0) ? 1 : (-1)) * Rand(8f, 16f);
		}
		AddPointLight(new Vector3(center.x, tier.y1 + 4f, center.y - tier.size.y * 0.5f - 6f), Realistic ? new Color(1f, 0.85f, 0.7f) : SignColor(material), 30f, 45f, "Tower Light");
		_rooftops.Add(new Vector4(center.x, y + 8f, center.y, num2 * 3f));
	}

	private void BuildPlaza(CityMeshBuilder props, Rect lot)
	{
		Vector3 vector = new Vector3(lot.center.x, 0.2f, lot.center.y);
		props.AddBox(vector + Vector3.up * 0.2f, new Vector3(lot.width - 4f, 0.4f, lot.height - 4f), 0f, ConcreteMat, _lib.sidewalk, null, new Vector2(8f, 8f), Vector2.zero);
		_solid.AddBox(vector + Vector3.up * 0.2f, new Vector3(lot.width - 4f, 0.4f, lot.height - 4f));
		float y = 0.6f;
		Vector3 vector2 = new Vector3(vector.x, y, vector.z);
		props.AddPrism(vector2, 13f, 0.25f, 48, Trim(Pick(_lib.neon), led: true), _lib.darkGlass, Vector2.one, Vector2.zero);
		props.AddPrism(vector2, 3f, 2f, 8, DarkMetal, DarkMetal, new Vector2(4f, 4f), Vector2.zero);
		props.AddPrism(vector2 + Vector3.up * 2f, 1.2f, 26f, 8, ConcreteMat, _lib.lampCool, new Vector2(4f, 4f), Vector2.zero);
		_solid.AddPrism(vector2, 3f, 2f);
		_solid.AddPrism(vector2 + Vector3.up * 2f, 1.2f, 26f);
		for (int i = 0; i < 8; i++)
		{
			float num = (float)i * MathF.PI * 2f / 8f + MathF.PI / 8f;
			Vector3 vector3 = vector2 + new Vector3(Mathf.Cos(num), 0f, Mathf.Sin(num)) * 18f;
			float num2 = (0f - num) * 57.29578f;
			props.AddBox(vector3 + Vector3.up * 0.45f, new Vector3(5f, 0.9f, 1.6f), ConcreteMat, num2 + 90f);
			_solid.AddBox(vector3 + Vector3.up * 0.45f, new Vector3(5f, 0.9f, 1.6f), num2 + 90f);
			props.AddBox(vector3 + Vector3.up * 0.05f, new Vector3(5.2f, 0.08f, 1.8f), Trim(Pick(_lib.neon), led: true), num2 + 90f);
		}
		for (int j = 0; j < 3; j++)
		{
			CityMeshBuilder cityMeshBuilder = new CityMeshBuilder();
			float num3 = 4.5f + (float)j * 2.5f;
			float num4 = 6f - (float)j;
			cityMeshBuilder.AddPrism(Vector3.zero, num3, num4, 24, _lib.holograms[j % _lib.holograms.Length], null, new Vector2(num3, num4), Vector2.zero);
			GameObject obj = Commit(cityMeshBuilder, "PlazaHologram", _fx, Vector3.zero, castShadows: false);
			obj.transform.position = vector2 + Vector3.up * (6f + (float)j * 7f);
			obj.transform.rotation = Quaternion.Euler(Rand(-10f, 10f), 0f, Rand(-10f, 10f));
			obj.AddComponent<CitySpinner>().spinSpeed = ((j % 2 == 0) ? 25f : (-18f));
		}
		AddPointLight(vector2 + new Vector3(0f, 6f, 0f), new Color(0.2f, 0.9f, 1f), 25f, 30f, "Plaza Light");
		AddPointLight(vector2 + new Vector3(10f, 3f, 10f), new Color(1f, 0.2f, 0.7f), 10f, 20f, "Plaza Light");
		AddPointLight(vector2 + new Vector3(-10f, 3f, -10f), new Color(0.6f, 0.3f, 1f), 10f, 20f, "Plaza Light");
		_rooftops.Add(new Vector4(vector2.x, y, vector2.z, 60f));
	}

	private float DR()
	{
		return (float)_drng.NextDouble();
	}

	private float DR(float a, float b)
	{
		return a + (b - a) * (float)_drng.NextDouble();
	}

	private T DPick<T>(T[] a)
	{
		return a[_drng.Next(a.Length)];
	}

	private ZoneId ZoneOfBlock(int i, int j)
	{
		if (_zones == null || i < 0 || j < 0 || i >= _nx || j >= _nz)
		{
			return ZoneId.Downtown;
		}
		return _zones[i, j];
	}

	private void PlanZones()
	{
		_drng = new System.Random(seed * 31 + 4099);
		CityFacilities.Clear();
		if (!districts)
		{
			_zones = null;
			CityZones.ClearLayout();
			return;
		}
		_zones = new ZoneId[_nx, _nz];
		int num = outskirtRings + blocksX / 2;
		int num2 = outskirtRings + blocksZ / 2;
		int num3 = num - 2;
		int num4 = num + 1;
		int num5 = num2 - 2;
		int num6 = num2 + 1;
		for (int i = 0; i < _nx; i++)
		{
			for (int j = 0; j < _nz; j++)
			{
				ZoneId zoneId = ((i < num3 || i > num4 || j < num5 || j > num6) ? ((j < num5) ? ZoneId.Subs : ((i >= num) ? ZoneId.Rich : ZoneId.Slums)) : ZoneId.Downtown);
				_zones[i, j] = zoneId;
			}
		}
		if (_spawnBlock.x >= 0)
		{
			_zones[_spawnBlock.x, _spawnBlock.y] = ZoneId.Downtown;
		}
		CityZones.SetLayout(_originX, _originZ, _pitch, roadWidth, _zones);
	}

	private void ChooseFacilityBlocks(List<Vector2Int> usable)
	{
		_facilityBlocks.Clear();
		if (_zones == null)
		{
			return;
		}
		if (_spawnBlock.x >= 0 && _zones[_spawnBlock.x, _spawnBlock.y] != ZoneId.Downtown)
		{
			_zones[_spawnBlock.x, _spawnBlock.y] = ZoneId.Downtown;
			CityZones.SetLayout(_originX, _originZ, _pitch, roadWidth, _zones);
		}
		List<Vector2Int> list = new List<Vector2Int>();
		foreach (Vector2Int item4 in usable)
		{
			if (item4 != _spawnBlock)
			{
				list.Add(item4);
			}
		}
		List<Vector2Int> list2 = new List<Vector2Int>();
		if (_spawnBlock.x >= 0)
		{
			list2.Add(_spawnBlock);
		}
		Dictionary<(FacilityKind, ZoneId), int> dictionary = new Dictionary<(FacilityKind, ZoneId), int>();
		(FacilityKind, ZoneId, int)[] facilityWants = FacilityWants;
		for (int i = 0; i < facilityWants.Length; i++)
		{
			(FacilityKind, ZoneId, int) tuple = facilityWants[i];
			FacilityKind item = tuple.Item1;
			ZoneId item2 = tuple.Item2;
			int item3 = tuple.Item3;
			for (int j = 0; j < item3; j++)
			{
				int num = -1;
				float num2 = float.MinValue;
				for (int k = 0; k < list.Count; k++)
				{
					Vector2Int vector2Int = list[k];
					if (ZoneOfBlock(vector2Int.x, vector2Int.y) != item2)
					{
						continue;
					}
					float num3;
					if (item == FacilityKind.Police && _spawnBlock.x >= 0)
					{
						num3 = 0f - Vector2Int.Distance(vector2Int, _spawnBlock);
					}
					else
					{
						num3 = 99f;
						foreach (Vector2Int item5 in list2)
						{
							if (ZoneOfBlock(item5.x, item5.y) == item2 || item5 == _spawnBlock)
							{
								num3 = Mathf.Min(num3, Vector2Int.Distance(vector2Int, item5));
							}
						}
						if (item == FacilityKind.House)
						{
							num3 = Mathf.Min(num3, 3.2f) + Hash01(vector2Int * 5 + new Vector2Int(9, 1)) * 2f;
						}
					}
					num3 += Hash01(vector2Int * 11 + new Vector2Int(7, 3)) * 0.3f;
					if (num3 > num2)
					{
						num2 = num3;
						num = k;
					}
				}
				if (num < 0)
				{
					break;
				}
				Vector2Int vector2Int2 = list[num];
				list.RemoveAt(num);
				list2.Add(vector2Int2);
				dictionary.TryGetValue((item, item2), out var value);
				dictionary[(item, item2)] = value + 1;
				FacilityPlan facilityPlan = new FacilityPlan
				{
					kind = item,
					zone = item2,
					index = value
				};
				facilityPlan.id = $"{item}-{item2}-{value}".ToLowerInvariant();
				facilityPlan.name = FacilityName(facilityPlan);
				_facilityBlocks[vector2Int2] = facilityPlan;
				_interiorBlocks.Add(vector2Int2);
			}
		}
	}

	private string FacilityName(FacilityPlan p)
	{
		string displayName = CityZones.Get(p.zone).displayName;
		switch (p.kind)
		{
		case FacilityKind.Police:
			if (p.zone != ZoneId.Downtown)
			{
				return "NCPD " + displayName + " Precinct";
			}
			return "NCPD Central Precinct";
		case FacilityKind.Hospital:
			return p.zone switch
			{
				ZoneId.Subs => "Greenfield Family Hospital", 
				ZoneId.Slums => "St. Lazarus Free Clinic", 
				ZoneId.Rich => "Aurum Medical Pavilion", 
				_ => "Mercy General Hospital", 
			};
		case FacilityKind.Hotel:
			return p.zone switch
			{
				ZoneId.Subs => "Maple Court Motor Inn", 
				ZoneId.Slums => "The Rust Bucket Rooms", 
				ZoneId.Rich => "The Gilded Spire Hotel", 
				_ => "Neon Arms Hotel", 
			};
		case FacilityKind.Jail:
			return p.zone switch
			{
				ZoneId.Subs => "Subs County Lockup", 
				ZoneId.Slums => "Ironworks Detention Block", 
				ZoneId.Rich => "Sterling Secure Detention", 
				_ => "City Jail", 
			};
		case FacilityKind.Casino:
			return "The Golden Wyrm Casino";
		default:
		{
			string[] array = p.zone switch
			{
				ZoneId.Subs => new string[3] { "Maple Lane", "Juniper Drive", "Orchard Way" }, 
				ZoneId.Slums => new string[2] { "Scrapyard Row", "Cinder Alley" }, 
				_ => new string[3] { "Sovereign Terrace", "Gilt Avenue", "Crown Heights" }, 
			};
			int num = 12 + (p.index * 37 + seed) % 80;
			return $"{num} {array[p.index % array.Length]}";
		}
		}
	}

	private bool BuildDistrictBlock(Vector2Int id, Rect blockRect, Rect lotRect, bool isCore, float dist, CityMeshBuilder props)
	{
		if (_zones == null)
		{
			return false;
		}
		ZoneId zoneId = ZoneOfBlock(id.x, id.y);
		SetZoneTrim(zoneId);
		try
		{
			if (_facilityBlocks.TryGetValue(id, out var value))
			{
				BuildFacilityBlock(id, lotRect, isCore, dist, value, props);
				return true;
			}
			if (zoneId == ZoneId.Subs && !_interiorBlocks.Contains(id))
			{
				BuildSuburbBlock(props, lotRect, id, isCore);
				return true;
			}
			foreach (Rect item in SplitLots(lotRect, isCore, dist))
			{
				float h = (isCore ? CoreHeight(dist) : OutskirtHeight(id.x, id.y));
				BuildBuilding(item, lotRect, ZoneHeight(zoneId, h, isCore), isCore);
			}
			return true;
		}
		finally
		{
			_zoneTrim = null;
		}
	}

	private void SetZoneTrim(ZoneId zone)
	{
		_zoneTrim = null;
		switch (zone)
		{
		case ZoneId.Rich:
			_zoneTrim = DistrictMaterials.Glow(RichGold, 5f);
			_zoneTrimChance = 0.55f;
			break;
		case ZoneId.Slums:
			_zoneTrim = DistrictMaterials.Glow(new Color(1f, 0.42f, 0.08f));
			_zoneTrimChance = 0.18f;
			break;
		case ZoneId.Subs:
			_zoneTrim = DistrictMaterials.Glow(new Color(0.3f, 1f, 0.55f));
			_zoneTrimChance = 0.2f;
			break;
		}
	}

	private float ZoneHeight(ZoneId zone, float h, bool isCore)
	{
		return zone switch
		{
			ZoneId.Slums => Mathf.Clamp(h * 0.32f, minHeight * 0.8f, 44f), 
			ZoneId.Subs => Mathf.Clamp(h * 0.25f, 10f, 26f), 
			ZoneId.Rich => h * (isCore ? 1.3f : 1.1f), 
			_ => h, 
		};
	}

	private unsafe void BuildFacilityBlock(Vector2Int id, Rect lotRect, bool isCore, float dist, FacilityPlan plan, CityMeshBuilder props)
	{
		object obj = plan.kind switch
		{
			FacilityKind.Casino => (36f, 30f), 
			FacilityKind.Hospital => (30f, 24f), 
			FacilityKind.Hotel => (28f, 24f), 
			FacilityKind.Jail => (30f, 24f), 
			FacilityKind.House => (24f, 18f), 
			_ => (28f, 22f), 
		};
		float item = ((ValueTuple<float, float>*)(&obj))->Item1;
		float item2 = ((ValueTuple<float, float>*)(&obj))->Item2;
		item = Mathf.Min(item, lotRect.width - 2f);
		item2 = Mathf.Min(item2, lotRect.height - 2f);
		int num = -1;
		for (int i = 0; i < 4; i++)
		{
			if (num >= 0)
			{
				break;
			}
			int num2 = (int)(Hash01(id * 3 + new Vector2Int(1, 8)) * 4f + (float)i) % 4;
			if (!MonorailFace(id.x, id.y, num2))
			{
				num = num2;
			}
		}
		if (num < 0)
		{
			num = 3;
		}
		Vector2 center = lotRect.center;
		Rect rect = num switch
		{
			0 => Rect.MinMaxRect(center.x - item * 0.5f, lotRect.yMin, center.x + item * 0.5f, lotRect.yMin + item2), 
			2 => Rect.MinMaxRect(center.x - item * 0.5f, lotRect.yMax - item2, center.x + item * 0.5f, lotRect.yMax), 
			1 => Rect.MinMaxRect(lotRect.xMax - item2, center.y - item * 0.5f, lotRect.xMax, center.y + item * 0.5f), 
			_ => Rect.MinMaxRect(lotRect.xMin, center.y - item * 0.5f, lotRect.xMin + item2, center.y + item * 0.5f), 
		};
		bool flag = (_houseStyle = plan.kind == FacilityKind.House && plan.zone == ZoneId.Subs);
		try
		{
			BuildBuilding(rect, lotRect, FacilityHeight(plan), detailed: true);
		}
		finally
		{
			_houseStyle = false;
		}
		if (!plan.made)
		{
			Debug.LogWarning($"[Districts] {plan.name} could not be placed in block {id}.");
		}
		if (flag)
		{
			BuildSuburbBlock(props, lotRect, id, isCore, rect, num, _lastFootprint);
			return;
		}
		ZoneId zone = plan.zone;
		foreach (Rect item3 in Pieces(lotRect, new List<Rect> { rect }))
		{
			if (item3.width < 8f || item3.height < 8f)
			{
				continue;
			}
			foreach (Rect item4 in SplitLots(item3, isCore, dist))
			{
				float h = (isCore ? CoreHeight(dist) : OutskirtHeight(id.x, id.y));
				h = ZoneHeight(zone, h, isCore);
				if (plan.kind == FacilityKind.House)
				{
					h = Mathf.Min(h, (zone == ZoneId.Rich) ? 60f : 22f);
				}
				BuildBuilding(item4, lotRect, h, detailed: false);
			}
		}
	}

	private float FacilityHeight(FacilityPlan p)
	{
		return p.kind switch
		{
			FacilityKind.Police => DR(17f, 26f), 
			FacilityKind.Hospital => DR(28f, 46f), 
			FacilityKind.Jail => DR(14f, 19f), 
			FacilityKind.Casino => DR(38f, 52f), 
			FacilityKind.Hotel => p.zone switch
			{
				ZoneId.Rich => DR(110f, 160f), 
				ZoneId.Downtown => DR(70f, 110f), 
				ZoneId.Slums => DR(16f, 24f), 
				_ => DR(13f, 18f), 
			}, 
			_ => p.zone switch
			{
				ZoneId.Rich => DR(16f, 22f), 
				ZoneId.Slums => DR(10.5f, 13f), 
				_ => DR(10f, 11.5f), 
			}, 
		};
	}

	private static void Quad2(CityMeshBuilder b, Material m, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
	{
		b.AddQuad(m, p0, p1, p2, p3);
		b.AddQuad(m, p3, p2, p1, p0);
	}

	private void AddTree(CityTrees.Species species, int variant, Vector3 foot, float yaw, float scale)
	{
		Vector2Int key = new Vector2Int(Mathf.FloorToInt(foot.x / 64f), Mathf.FloorToInt(foot.z / 64f));
		if (!_foliageCells.TryGetValue(key, out var value))
		{
			value = (_foliageCells[key] = new CityMeshBuilder());
		}
		CityTrees.Add(value, species, variant, foot, yaw, scale, _lib.treeBark, _lib.treeLeaves);
	}

	private void BuildFoliage()
	{
		if (_foliageCells.Count == 0)
		{
			return;
		}
		Transform transform = Child("Foliage");
		List<Renderer> list = new List<Renderer>(_foliageCells.Count);
		foreach (KeyValuePair<Vector2Int, CityMeshBuilder> foliageCell in _foliageCells)
		{
			Vector3 pivot = new Vector3(((float)foliageCell.Key.x + 0.5f) * 64f, 0f, ((float)foliageCell.Key.y + 0.5f) * 64f);
			GameObject gameObject = Commit(foliageCell.Value, $"Trees {foliageCell.Key.x},{foliageCell.Key.y}", transform, pivot);
			if (gameObject != null)
			{
				list.Add(gameObject.GetComponent<MeshRenderer>());
			}
		}
		_foliageCells.Clear();
		CityFoliageCuller cityFoliageCuller = transform.gameObject.AddComponent<CityFoliageCuller>();
		cityFoliageCuller.baseDistance = 240f;
		cityFoliageCuller.Init(list);
	}

	private void Tree(CityMeshBuilder b, Vector3 at, Material trunk, Material leaves, float scale)
	{
		float num = 2.6f * scale;
		if (HDTrees)
		{
			Vector2Int vector2Int = new Vector2Int(Mathf.RoundToInt(at.x * 3f) + 911, Mathf.RoundToInt(at.z * 3f) - 377);
			float num2 = Hash01(vector2Int);
			float num3 = Hash01(vector2Int + new Vector2Int(5, 13));
			AddTree(CityTrees.Species.Yard, Mathf.FloorToInt(num2 * 4f), at + Vector3.up * 0.2f, num3 * 360f, scale);
			_solid.AddBox(at + Vector3.up * (0.2f + num * 0.5f), new Vector3(0.4f * scale, num, 0.4f * scale));
		}
		else
		{
			b.AddPrism(at + Vector3.up * 0.2f, 0.16f * scale, num, 6, trunk, null, new Vector2(1f, 1f), Vector2.zero);
			float num4 = 1.6f * scale;
			b.AddPrism(at + Vector3.up * (0.2f + num - 0.3f), num4, num4 * 0.9f, 8, leaves, leaves, new Vector2(2f, 2f), Vector2.zero);
			b.AddPrism(at + Vector3.up * (0.2f + num + num4 * 0.6f), num4 * 0.68f, num4 * 0.75f, 8, leaves, leaves, new Vector2(2f, 2f), Vector2.zero);
			_solid.AddBox(at + Vector3.up * (0.2f + num * 0.5f), new Vector3(0.35f * scale, num, 0.35f * scale));
		}
	}

	private void CrashSite(CityMeshBuilder b, Vector3 c)
	{
		Material material = DistrictMaterials.Lit(new Color(0.55f, 0.6f, 0.62f), 0.9f, 0.75f);
		Material side = DistrictMaterials.Glow(new Color(0.3f, 1f, 0.45f), 5f);
		Material material2 = DistrictMaterials.Lit(new Color(0.06f, 0.05f, 0.04f), 0f, 0.05f);
		b.AddPrism(c + Vector3.up * 0.22f, 9f, 0.02f, 16, material2, material2, new Vector2(4f, 4f), Vector2.zero);
		Vector3 vector = c + Vector3.up * 0.6f;
		b.AddPrism(vector, 6.5f, 0.6f, 20, material, material, new Vector2(3f, 3f), Vector2.zero);
		b.AddPrism(vector + Vector3.up * 0.6f, 5.2f, 0.5f, 20, material, material, new Vector2(3f, 3f), Vector2.zero);
		b.AddPrism(vector + Vector3.up * 1.1f, 2.6f, 1.3f, 14, DistrictMaterials.Glow(new Color(0.2f, 0.9f, 0.6f), 1.5f), material, new Vector2(2f, 2f), Vector2.zero);
		b.AddPrism(vector + Vector3.up * 0.55f, 6.55f, 0.08f, 20, side, null, new Vector2(1f, 1f), Vector2.zero);
		for (int i = 0; i < 6; i++)
		{
			Vector3 vector2 = c + Quaternion.Euler(0f, (float)i * 61f + 17f, 0f) * Vector3.forward * DR(7f, 10f);
			Vector3 size = new Vector3(DR(0.6f, 1.8f), DR(0.3f, 0.8f), DR(0.6f, 1.4f));
			float yRotation = DR(0f, 180f);
			b.AddBox(vector2 + Vector3.up * 0.5f, size, material, yRotation);
			_solid.AddBox(vector2 + Vector3.up * 0.5f, size, yRotation);
		}
		_solid.AddBox(c + Vector3.up * 1.3000001f, new Vector3(11f, 2.2f, 11f));
		AddPointLight(c + Vector3.up * 3f, new Color(0.3f, 1f, 0.45f), 14f, 22f, "Crash Site Glow", 6f);
	}

	private void CropCircles(CityMeshBuilder b, Vector3 c, float r)
	{
		Material mat = DistrictMaterials.Lit(new Color(0.42f, 0.42f, 0.2f), 0f, 0.1f);
		for (int i = 0; i < 3; i++)
		{
			float num = r * (0.35f + (float)i * 0.3f);
			int num2 = 24;
			for (int j = 0; j < num2; j++)
			{
				float num3 = (float)j * MathF.PI * 2f / (float)num2;
				Vector3 vector = c + new Vector3(Mathf.Cos(num3), 0f, Mathf.Sin(num3)) * num;
				b.AddBox(vector + Vector3.up * 0.216f, new Vector3(0.5f, 0.01f, num * 2f * MathF.PI / (float)num2 + 0.1f), mat, (0f - num3) * 57.29578f);
			}
		}
	}

	private void ZoneDressing(CityMeshBuilder props, Rect blockRect, Rect lotRect, Vector2Int id, bool isCore)
	{
		if (_zones == null)
		{
			return;
		}
		ZoneId zoneId = ZoneOfBlock(id.x, id.y);
		if (zoneId == ZoneId.Downtown)
		{
			return;
		}
		float num = sidewalkWidth;
		List<(Vector3, Vector3)> list = new List<(Vector3, Vector3)>();
		for (int i = 0; i < 4; i++)
		{
			Vector3 vector = Normals[i];
			Vector3 vector2 = Vector3.Cross(vector, Vector3.up);
			float num2 = ((i % 2 == 0) ? blockRect.width : blockRect.height);
			float num3 = ((i % 2 == 0) ? blockRect.height : blockRect.width) * 0.5f;
			Vector3 vector3 = new Vector3(blockRect.center.x, 0.2f, blockRect.center.y) + vector * (num3 - num * 0.5f);
			for (float num4 = (0f - num2) * 0.5f + 9f; num4 < num2 * 0.5f - 9f; num4 += DR(7f, 12f))
			{
				Vector3 vector4 = vector3 + vector2 * num4;
				if (!NearDoorway(vector4, 4f) && !NearDriveway(vector4, 4f))
				{
					list.Add((vector4, vector));
				}
			}
		}
		switch (zoneId)
		{
		case ZoneId.Slums:
			SlumsDressing(props, list, id, isCore);
			break;
		case ZoneId.Rich:
			RichDressing(props, list, id, isCore);
			break;
		case ZoneId.Subs:
			if (!isCore)
			{
				break;
			}
			{
				foreach (var (vector5, vector6) in list)
				{
					if (DR() < 0.12f)
					{
						if (StreetBreakables.Building)
						{
							StreetBreakables.AddHydrant(vector5 - vector6 * 0.9f, DistrictMaterials.Lit(new Color(0.8f, 0.12f, 0.1f), 0.3f, 0.5f), DistrictMaterials.Lit(new Color(0.8f, 0.12f, 0.1f)));
							continue;
						}
						props.AddPrism(vector5 - vector6 * 0.9f, 0.18f, 0.7f, 8, DistrictMaterials.Lit(new Color(0.8f, 0.12f, 0.1f), 0.3f, 0.5f), DistrictMaterials.Lit(new Color(0.8f, 0.12f, 0.1f)), Vector2.one, Vector2.zero);
						_solid.AddBox(vector5 - vector6 * 0.9f + Vector3.up * 0.35f, new Vector3(0.36f, 0.7f, 0.36f));
					}
				}
				break;
			}
		}
	}

	private void SlumsDressing(CityMeshBuilder b, List<(Vector3 p, Vector3 n)> spots, Vector2Int id, bool isCore)
	{
		Material material = ((Props != null && Props.rustyMetal != null) ? Props.rustyMetal : DistrictMaterials.Lit(SlumsRust, 0.5f, 0.2f));
		Material material2 = ((Props != null && Props.corrugated != null) ? Props.corrugated : material);
		Material material3 = DistrictMaterials.Glow(new Color(1f, 0.45f, 0.08f), 6f);
		Material mat = DistrictMaterials.Glow(new Color(0.35f, 1f, 0.15f), 1.6f);
		Material[] a = new Material[3]
		{
			DistrictMaterials.Lit(new Color(0.12f, 0.25f, 0.4f)),
			DistrictMaterials.Lit(new Color(0.45f, 0.35f, 0.15f)),
			DistrictMaterials.Lit(new Color(0.3f, 0.1f, 0.08f))
		};
		Material mat2 = DistrictMaterials.Lit(new Color(0.3f, 0.3f, 0.3f), 0.8f, 0.4f);
		int num = 0;
		foreach (var spot in spots)
		{
			Vector3 item = spot.p;
			Vector3 item2 = spot.n;
			Vector3 vector = Vector3.Cross(item2, Vector3.up);
			float num2 = DR();
			if (num2 < 0.22f)
			{
				Vector3 vector2 = item + vector * DR(-1f, 1f);
				b.AddPrism(vector2, 0.32f, 0.9f, 10, material, material, new Vector2(1f, 1f), Vector2.zero);
				b.AddPrism(vector2 + Vector3.up * 0.86f, 0.27f, 0.08f, 10, material3, material3, Vector2.one, Vector2.zero);
				b.AddBox(vector2 + Vector3.up * 1.05f, new Vector3(0.18f, 0.35f, 0.18f), material3, DR(0f, 90f));
				_solid.AddBox(vector2 + Vector3.up * 0.45f, new Vector3(0.64f, 0.9f, 0.64f));
				if (num++ < 3 || DR() < 0.35f)
				{
					AddPointLight(vector2 + Vector3.up * 1.4f, new Color(1f, 0.5f, 0.15f), 4f, 9f, "Barrel Fire", 4f + DR());
				}
			}
			else if (num2 < 0.4f)
			{
				for (int i = 0; i < 5; i++)
				{
					b.AddBox(item + vector * DR(-1.2f, 1.2f) - item2 * DR(0f, 0.8f) + Vector3.up * DR(0.15f, 0.5f), new Vector3(DR(0.3f, 1.2f), DR(0.2f, 0.6f), DR(0.3f, 1f)), (DR() < 0.5f) ? material : material2, DR(0f, 180f));
				}
				_solid.AddBox(item + Vector3.up * 0.4f, new Vector3(1.8f, 0.8f, 1.4f));
			}
			else if (num2 < 0.55f)
			{
				Vector3 vector3 = item - item2 * (sidewalkWidth * 0.5f - 0.4f);
				Material m = DPick(a);
				for (int j = -1; j <= 1; j += 2)
				{
					b.AddBox(vector3 + item2 * 1.5f + vector * ((float)j * 1.1f) + Vector3.up * 0.9f, new Vector3(0.06f, 1.8f, 0.06f), material);
				}
				Vector3 p = vector3 + vector * -1.2f + Vector3.up * 2.4f;
				Vector3 p2 = vector3 + vector * 1.2f + Vector3.up * 2.4f;
				Vector3 p3 = vector3 + vector * 1.2f + item2 * 1.6f + Vector3.up * 1.7f;
				Vector3 p4 = vector3 + vector * -1.2f + item2 * 1.6f + Vector3.up * 1.7f;
				Quad2(b, m, p, p2, p3, p4);
				b.AddBox(vector3 + item2 * 0.6f + Vector3.up * 0.12f, AxisSize(vector, item2, 1.8f, 0.24f, 0.9f), DPick(a));
				for (int k = -1; k <= 1; k += 2)
				{
					_solid.AddBox(vector3 + item2 * 1.5f + vector * ((float)k * 1.1f) + Vector3.up * 0.9f, new Vector3(0.12f, 1.8f, 0.12f));
				}
				_solid.AddBox(vector3 + item2 * 0.6f + Vector3.up * 0.12f, AxisSize(vector, item2, 1.8f, 0.24f, 0.9f));
			}
			else if (num2 < 0.7f)
			{
				b.AddBox(item + Vector3.up * 0.012f + vector * DR(-1f, 1f), new Vector3(DR(1.2f, 2.6f), 0.01f, DR(1f, 2f)), mat, DR(0f, 180f));
			}
			else if (num2 < 0.8f)
			{
				Vector3 vector4 = item - item2 * (sidewalkWidth * 0.5f - 0.25f) - vector * 2.5f;
				Vector3 vector5 = vector4 + vector * 5f;
				for (float num3 = 0f; num3 <= 5f; num3 += 2.5f)
				{
					b.AddBox(vector4 + vector * num3 + Vector3.up * 1.1f, new Vector3(0.07f, 2.2f, 0.07f), mat2);
				}
				b.AddBox((vector4 + vector5) * 0.5f + Vector3.up * 2.18f, AxisSize(vector, item2, 5f, 0.05f, 0.05f), mat2);
				for (float num4 = 0.25f; num4 < 5f; num4 += 0.25f)
				{
					b.AddBox(vector4 + vector * num4 + Vector3.up * 1.1f, new Vector3(0.015f, 2.1f, 0.015f), mat2);
				}
				_solid.AddBox((vector4 + vector5) * 0.5f + Vector3.up * 1.1f, AxisSize(vector, item2, 5f, 2.2f, 0.1f));
			}
		}
	}

	private void RichDressing(CityMeshBuilder b, List<(Vector3 p, Vector3 n)> spots, Vector2Int id, bool isCore)
	{
		Material material = ((HDTrees && _lib.hedge != null) ? _lib.hedge : DistrictMaterials.Lit(new Color(0.08f, 0.22f, 0.08f), 0f, 0.2f));
		Material material2 = DistrictMaterials.Lit(RichGold, 1f, 0.82f);
		Material material3 = ((Props != null && Props.marble != null) ? Props.marble : DistrictMaterials.Lit(new Color(0.9f, 0.9f, 0.88f), 0f, 0.7f));
		Material material4 = DistrictMaterials.Glow(new Color(0.3f, 0.7f, 1f), 1.1f);
		Material material5 = DistrictMaterials.Glow(RichGold);
		foreach (var spot in spots)
		{
			Vector3 item = spot.p;
			Vector3 item2 = spot.n;
			Vector3 vector = Vector3.Cross(item2, Vector3.up);
			float num = DR();
			if (num < 0.35f)
			{
				Vector3 vector2 = item + item2 * (sidewalkWidth * 0.5f - 0.6f);
				b.AddBox(vector2 + Vector3.up * 0.55f, AxisSize(vector, item2, 4f, 1.1f, 0.7f), material);
				for (int i = -1; i <= 1; i += 2)
				{
					b.AddBox(vector2 + vector * ((float)i * 2.15f) + Vector3.up * 0.6f, new Vector3(0.3f, 1.2f, 0.3f), material2);
				}
				_solid.AddBox(vector2 + Vector3.up * 0.55f, AxisSize(vector, item2, 4.6f, 1.1f, 0.7f));
			}
			else if (num < 0.5f)
			{
				b.AddPrism(item, 0.9f, 0.7f, 12, material3, material, Vector2.one, Vector2.zero);
				if (HDTrees)
				{
					Vector2Int vector2Int = new Vector2Int(Mathf.RoundToInt(item.x * 3f) - 71, Mathf.RoundToInt(item.z * 3f) + 233);
					AddTree(CityTrees.Species.Ornamental, Mathf.FloorToInt(Hash01(vector2Int) * 4f), item + Vector3.up * 0.7f, Hash01(vector2Int + new Vector2Int(3, 1)) * 360f, 1.15f);
				}
				else
				{
					b.AddPrism(item + Vector3.up * 0.7f, 0.08f, 1.4f, 6, DistrictMaterials.Lit(new Color(0.2f, 0.14f, 0.1f)), null, Vector2.one, Vector2.zero);
					b.AddPrism(item + Vector3.up * 2f, 0.75f, 1.2f, 10, material, material, Vector2.one, Vector2.zero);
				}
				_solid.AddBox(item + Vector3.up * 0.35f, new Vector3(1.8f, 0.7f, 1.8f));
			}
			else if (num < 0.6f)
			{
				for (int j = -1; j <= 1; j++)
				{
					Vector3 vector3 = item + item2 * (sidewalkWidth * 0.5f - 0.5f) + vector * ((float)j * 1.6f);
					if (StreetBreakables.Building)
					{
						StreetBreakables.AddGoldBollard(vector3, material2, material5);
						continue;
					}
					b.AddPrism(vector3, 0.12f, 0.9f, 8, material2, material5, Vector2.one, Vector2.zero);
					_solid.AddBox(vector3 + Vector3.up * 0.45f, new Vector3(0.24f, 0.9f, 0.24f));
				}
			}
			else if (num < 0.63f && isCore)
			{
				b.AddPrism(item - item2 * 0.2f, 1.5f, 0.6f, 16, material3, material3, Vector2.one, Vector2.zero);
				b.AddPrism(item - item2 * 0.2f + Vector3.up * 0.61f, 1.3f, 0.01f, 16, material4, material4, Vector2.one, Vector2.zero);
				b.AddPrism(item - item2 * 0.2f + Vector3.up * 0.6f, 0.25f, 1.6f, 8, material3, material2, Vector2.one, Vector2.zero);
				_solid.AddBox(item - item2 * 0.2f + Vector3.up * 0.3f, new Vector3(3f, 0.6f, 3f));
				AddPointLight(item + Vector3.up * 1.2f, new Color(0.4f, 0.75f, 1f), 2f, 6f, "Fountain Light", 3f + DR());
			}
		}
		float num2 = Hash01(id * 23 + new Vector2Int(4, 4));
		if (isCore && num2 < 0.14f && spots.Count > 0)
		{
			ToriiGate(b, spots[spots.Count / 2].p, spots[spots.Count / 2].n);
		}
		else if (isCore && num2 > 0.86f && spots.Count > 1)
		{
			KnightStatue(b, spots[1].p, spots[1].n, material3, material2);
		}
	}

	private void ToriiGate(CityMeshBuilder b, Vector3 p, Vector3 n)
	{
		Material material = DistrictMaterials.Lit(new Color(0.7f, 0.06f, 0.04f), 0.1f, 0.5f);
		Material mat = DistrictMaterials.Lit(new Color(0.04f, 0.04f, 0.04f));
		Vector3 b2 = Vector3.Cross(n, Vector3.up);
		float num = sidewalkWidth * 0.5f - 0.3f;
		float num2 = 5.4f;
		YRot(n);
		float[] array = new float[2] { -1f, 1f };
		foreach (float num3 in array)
		{
			Vector3 vector = p + n * (num3 * num);
			b.AddPrism(vector, 0.22f, num2, 10, material, null, Vector2.one, Vector2.zero);
			_solid.AddBox(vector + Vector3.up * (num2 * 0.5f), new Vector3(0.44f, num2, 0.44f));
		}
		b.AddBox(p + Vector3.up * (num2 - 0.9f), AxisSize(n, b2, num * 2f + 1.2f, 0.3f, 0.3f), material);
		b.AddBox(p + Vector3.up * (num2 + 0.15f), AxisSize(n, b2, num * 2f + 2.4f, 0.35f, 0.45f), mat);
		b.AddBox(p + Vector3.up * (num2 - 0.05f), AxisSize(n, b2, num * 2f + 2f, 0.25f, 0.38f), material);
		AddPointLight(p + Vector3.up * 3f, new Color(1f, 0.3f, 0.25f), 3f, 9f, "Torii Light", 4f);
	}

	private void KnightStatue(CityMeshBuilder b, Vector3 p, Vector3 n, Material marble, Material gold)
	{
		Material mat = DistrictMaterials.Lit(new Color(0.28f, 0.22f, 0.16f), 0.85f, 0.55f);
		Vector3 vector = p - n * 0.3f;
		float yRotation = YRot(n);
		b.AddBox(vector + Vector3.up * 0.7f, new Vector3(1.6f, 1.4f, 1.6f), marble, yRotation);
		b.AddBox(vector + Vector3.up * 1.45f, new Vector3(1.75f, 0.1f, 1.75f), gold, yRotation);
		b.AddBox(vector + Vector3.up * 2.4f, new Vector3(0.7f, 1.8f, 0.45f), mat, yRotation);
		b.AddBox(vector + Vector3.up * 3.55f, new Vector3(0.42f, 0.5f, 0.42f), mat, yRotation);
		b.AddBox(vector + Vector3.up * 3.3f, new Vector3(1.3f, 0.35f, 0.4f), mat, yRotation);
		Vector3 vector2 = Vector3.Cross(n, Vector3.up);
		b.AddBox(vector + vector2 * 0.55f + n * 0.25f + Vector3.up * 2.6f, new Vector3(0.12f, 2.6f, 0.08f), gold, yRotation);
		b.AddBox(vector + vector2 * 0.55f + n * 0.25f + Vector3.up * 3.2f, new Vector3(0.5f, 0.08f, 0.08f), gold, yRotation);
		_solid.AddBox(vector + Vector3.up * 1.8f, new Vector3(1.6f, 3.6f, 1.6f));
		AddPointLight(vector + n * 1.5f + Vector3.up * 1f, new Color(1f, 0.85f, 0.6f), 2.5f, 7f, "Statue Light", 3f);
	}

	private void BuildZoneBarriers()
	{
		if (_zones == null)
		{
			return;
		}
		Transform transform = new GameObject("Zone Barriers").transform;
		transform.SetParent(_root, worldPositionStays: false);
		for (int i = 1; i < _nx; i++)
		{
			for (int j = 0; j < _nz; j++)
			{
				ZoneId zoneId = _zones[i - 1, j];
				ZoneId zoneId2 = _zones[i, j];
				if (zoneId != zoneId2)
				{
					float x = RoadX(i);
					ZoneBarrier.Create(transform, new Vector3(x, 0f, RoadZ(j)), new Vector3(x, 0f, RoadZ(j + 1)), 7f, zoneId, zoneId2);
				}
			}
		}
		for (int k = 1; k < _nz; k++)
		{
			for (int l = 0; l < _nx; l++)
			{
				ZoneId zoneId3 = _zones[l, k - 1];
				ZoneId zoneId4 = _zones[l, k];
				if (zoneId3 != zoneId4)
				{
					float z = RoadZ(k);
					ZoneBarrier.Create(transform, new Vector3(RoadX(l), 0f, z), new Vector3(RoadX(l + 1), 0f, z), 7f, zoneId3, zoneId4);
				}
			}
		}
	}

	private static Color FacilityColor(FacilityKind k)
	{
		return k switch
		{
			FacilityKind.Police => PoliceBlue, 
			FacilityKind.Hospital => HospitalRed, 
			FacilityKind.Hotel => HotelAmber, 
			FacilityKind.Jail => JailGrey, 
			FacilityKind.Casino => CasinoGold, 
			_ => HouseGreen, 
		};
	}

	private static Material Mt(Color c, float metallic = 0f, float smooth = 0.35f)
	{
		return DistrictMaterials.Lit(c, metallic, smooth);
	}

	private static Material Gl(Color c, float intensity = 4f)
	{
		return DistrictMaterials.Glow(c, intensity);
	}

	private unsafe Room PlanFacility(Tier t, bool[] street, FacilityPlan fp)
	{
		if (fp.made)
		{
			return null;
		}
		RoomKind roomKind = fp.kind switch
		{
			FacilityKind.Police => RoomKind.Police, 
			FacilityKind.Hospital => RoomKind.Hospital, 
			FacilityKind.Hotel => RoomKind.Hotel, 
			FacilityKind.Jail => RoomKind.Jail, 
			FacilityKind.Casino => RoomKind.Casino, 
			_ => RoomKind.House, 
		};
		object obj = roomKind switch
		{
			RoomKind.Casino => (26f, 19f, 18f, 14f), 
			RoomKind.Hospital => (18f, 14f, 14f, 11f), 
			RoomKind.Hotel => (17f, 14f, 13f, 11.5f), 
			RoomKind.Jail => (18f, 14f, 14f, 11f), 
			RoomKind.Police => (17f, 13f, 13f, 11f), 
			_ => (16f, 12.5f, 15f, 11.6f), 
		};
		float item = ((ValueTuple<float, float, float, float>*)(&obj))->Item1;
		float item2 = ((ValueTuple<float, float, float, float>*)(&obj))->Item2;
		float item3 = ((ValueTuple<float, float, float, float>*)(&obj))->Item3;
		float item4 = ((ValueTuple<float, float, float, float>*)(&obj))->Item4;
		int x = _currentBlock.x;
		int y = _currentBlock.y;
		int num = -1;
		float num2 = 0f;
		for (int i = 0; i < 4; i++)
		{
			if (street[i] && (roomKind != RoomKind.House || !MonorailFace(x, y, i)))
			{
				float num3 = ((i % 2 == 0) ? t.size.x : t.size.y);
				if (num3 > num2 + 0.01f)
				{
					num = i;
					num2 = num3;
				}
			}
		}
		if (num < 0)
		{
			return null;
		}
		Room room = new Room
		{
			kind = roomKind,
			dir = num,
			plan = fp
		};
		Face(t, num, out room.faceCenter, out room.n, out room.right, out room.faceWidth);
		room.fwd = -room.n;
		room.depth = ((num % 2 == 0) ? t.size.y : t.size.x);
		float num4 = room.faceWidth - 0.6f;
		float num5 = room.depth - 0.6f;
		if (num4 < item3 || num5 < item4)
		{
			return null;
		}
		float num6 = Mathf.Min(num4, item);
		float num7 = Mathf.Min(num5, item2);
		room.x0 = (0f - num6) * 0.5f;
		room.x1 = num6 * 0.5f;
		room.z1 = 0.3f + num7;
		room.doorX = 0f;
		room.y0 = t.y0;
		room.yC = t.y0 + 5f;
		room.tierTop = t.y1;
		if (roomKind == RoomKind.House)
		{
			float num8 = num6 * 0.5f - 5.6f;
			room.doorX = room.Cx + ((0f - num6) * 0.5f + num8) * 0.5f;
			room.door2X = room.Cx + (num8 + num6 * 0.5f) * 0.5f;
			room.door2W = 4.4f;
			room.door2H = 3.3f;
			room.liftSize = new Vector2(3.2f, 6f);
			room.lift = new Vector2((num8 + num6 * 0.5f) * 0.5f, 1.1f + room.liftSize.y * 0.5f);
			room.terminal = new Vector2(num8 + 0.5f, 2.4f);
			Vector3 p = room.faceCenter + room.right * room.door2X;
			room.curb = CurbOutside(p, num);
		}
		fp.made = true;
		_blockHasInterior = true;
		_shopSignDir = num;
		return room;
	}

	private Vector3 CurbOutside(Vector3 p, int dir)
	{
		int x = _currentBlock.x;
		int y = _currentBlock.y;
		float num = roadWidth * 0.5f;
		Rect rect = Rect.MinMaxRect(RoadX(x) + num, RoadZ(y) + num, RoadX(x + 1) - num, RoadZ(y + 1) - num);
		float num2 = dir switch
		{
			0 => p.z - rect.yMin, 
			1 => rect.xMax - p.x, 
			2 => rect.yMax - p.z, 
			_ => p.x - rect.xMin, 
		};
		Vector3 result = p + Normals[dir] * num2;
		result.y = 0f;
		return result;
	}

	private void FurnishFacility(CityMeshBuilder b, Room r)
	{
		switch (r.kind)
		{
		case RoomKind.Police:
			FurnishPolice(b, r, jail: false);
			break;
		case RoomKind.Jail:
			FurnishPolice(b, r, jail: true);
			break;
		case RoomKind.Hospital:
			FurnishHospital(b, r);
			break;
		case RoomKind.Hotel:
			FurnishHotel(b, r);
			break;
		case RoomKind.Casino:
			FurnishCasino(b, r);
			break;
		default:
			FurnishHouse(b, r);
			break;
		}
	}

	private Quaternion FacingDoor(Room r)
	{
		return Quaternion.LookRotation(r.n, Vector3.up);
	}

	private void FurnishPolice(CityMeshBuilder b, Room r, bool jail)
	{
		float w = r.W;
		float d = r.D;
		float num = 5f;
		Material material = Mt(new Color(0.07f, 0.1f, 0.2f), 0.1f, 0.4f);
		Material m = ((Props != null && Props.lightWood != null) ? Props.lightWood : IWood);
		Material steelMat = SteelMat;
		Material m2 = Mt(new Color(0.22f, 0.23f, 0.25f), 0.9f, 0.55f);
		Material material2 = Gl(new Color(0.2f, 0.45f, 1f), 5f);
		Material m3 = Gl(new Color(1f, 0.1f, 0.12f), 5f);
		Material material3 = ((Props != null && Props.tilesDark != null) ? Props.tilesDark : null);
		if (material3 != null)
		{
			RBox(b, r, 0f, d * 0.5f, 0f, w - 0.1f, 0.012f, d - 0.1f, material3, collide: false);
		}
		for (int i = -1; i <= 1; i += 2)
		{
			RBox(b, r, (float)i * (w * 0.5f - 0.03f), d * 0.5f, 0f, 0.05f, 1.2f, d - 0.2f, jail ? Mt(new Color(0.35f, 0.36f, 0.38f)) : material, collide: false);
		}
		CeilingNeon(b, r, jail ? Gl(new Color(0.9f, 0.95f, 1f), 2.5f) : material2);
		float num2 = 3.2f;
		int num3 = Mathf.Clamp(Mathf.FloorToInt((w - 0.4f) / (jail ? 3f : 3.4f)), 2, jail ? 6 : 4);
		float num4 = (w - 0.4f) / (float)num3;
		float num5 = d - num2;
		RBox(b, r, 0f, num5, 3f, w - 0.1f, num - 3f, 0.3f, IWall);
		for (int j = 0; j < num3; j++)
		{
			float num6 = (0f - w) * 0.5f + 0.2f + num4 * ((float)j + 0.5f);
			if (j > 0)
			{
				RBox(b, r, num6 - num4 * 0.5f, num5 + num2 * 0.5f, 0f, 0.2f, 3f, num2, IWall);
			}
			for (float num7 = (0f - num4) * 0.5f + 0.18f; num7 < num4 * 0.5f - 0.1f; num7 += 0.19f)
			{
				RBox(b, r, num6 + num7, num5, 0f, 0.045f, 3f, 0.045f, m2, collide: false);
			}
			RBox(b, r, num6, num5, 1.05f, num4 - 0.1f, 0.06f, 0.07f, m2, collide: false);
			RBox(b, r, num6, num5, 2.9f, num4 - 0.1f, 0.1f, 0.09f, m2, collide: false);
			RCollider(r, num6, num5, 0f, num4, 3f, 0.12f);
			RBox(b, r, num6 - num4 * 0.18f, d - 0.32f, 0f, num4 * 0.55f, 0.45f, 0.5f, steelMat);
			RBox(b, r, num6 + num4 * 0.32f, d - 0.4f, 0f, 0.45f, 0.42f, 0.55f, Mt(new Color(0.85f, 0.85f, 0.85f), 0.2f, 0.8f));
			r.spots.Add(("cell", r.P(num6 - 0.2f, num5 + num2 * 0.5f, 0f), FacingDoor(r)));
			RLight(r, num6, num5 + 1.6f, 2.75f, new Color(0.85f, 0.92f, 1f), 0.55f, 4.5f);
			RBox(b, r, num6, num5 - 0.16f, 3.25f, 0.5f, 0.3f, 0.02f, jail ? Gl(new Color(1f, 0.75f, 0.2f), 3f) : material2, collide: false);
		}
		if (!jail)
		{
			float num8 = 4f;
			float num9 = (0f - w) * 0.5f + 0.3f;
			float num10 = -0.9f;
			float num11 = (num9 + num10) * 0.5f;
			RBox(b, r, num11, num8, 0f, num10 - num9, 1.1f, 0.75f, material);
			RBox(b, r, num11, num8, 1.1f, num10 - num9 + 0.1f, 0.06f, 0.85f, m, collide: false);
			RBox(b, r, num11, num8 - 0.3f, 1.16f, num10 - num9, 0.85f, 0.03f, GlassMat, collide: false);
			RBox(b, r, num11 - 1f, num8 + 0.2f, 1.16f, 0.55f, 0.35f, 0.05f, Gl(new Color(0.3f, 0.7f, 1f), 1.5f), collide: false);
			RBox(b, r, num9 + 0.1f, num8 + 0.9f, 0f, 0.2f, 1.1f, 1.6f, material);
			r.spots.Add(("officer", r.P(num11 + 0.4f, num8 + 0.95f, 0f), FacingDoor(r)));
			RBox(b, r, num11, num5 - 0.2f, 3.35f, 1.2f, 1.2f, 0.06f, Mt(new Color(0.85f, 0.68f, 0.25f), 0.9f, 0.7f), collide: false);
			RBox(b, r, num11 - 1.2f, num5 - 0.2f, 3.6f, 0.4f, 0.1f, 0.05f, m3, collide: false);
			RBox(b, r, num11 + 1.2f, num5 - 0.2f, 3.6f, 0.4f, 0.1f, 0.05f, material2, collide: false);
			RBox(b, r, w * 0.5f - 0.45f, 2.8f, 0f, 0.55f, 0.45f, 3.4f, steelMat);
			for (int k = 0; k < 3; k++)
			{
				Poster(b, r, (0f - w) * 0.5f + 0.07f, 5.6f + (float)k * 1.5f, 2.2f, r.right, 1.1f, 1.4f);
			}
			RLight(r, num11, num8 + 1.2f, num - 0.9f, new Color(0.35f, 0.5f, 1f), 1.4f, 6f);
			RLight(r, w * 0.25f, num8, num - 0.8f, new Color(1f, 0.25f, 0.25f), 0.8f, 5f);
		}
		else
		{
			float num12 = 3.6f;
			float num13 = w * 0.5f - 4.8f;
			float num14 = w * 0.5f - 0.3f;
			float lx = (num13 + num14) * 0.5f;
			RBox(b, r, lx, num12, 0f, num14 - num13, 1.05f, 0.7f, Mt(new Color(0.3f, 0.32f, 0.34f), 0.6f, 0.4f));
			RBox(b, r, lx, num12, 1.05f, num14 - num13, 1.6f, 0.04f, GlassMat, collide: false);
			RBox(b, r, num13, num12 + 1.2f, 0f, 0.15f, num, 2.4f, IWall);
			r.spots.Add(("guard", r.P(lx, num12 + 0.9f, 0f), FacingDoor(r)));
			for (int l = 0; l < 3; l++)
			{
				float num15 = 2.4f + (float)l * 1.6f;
				float num16 = (0f - w) * 0.5f + 0.9f;
				RBox(b, r, num16, num15, 0f, 1f, 0.8f, 0.05f, IWall);
				RBox(b, r, num16 + 0.5f, num15 + 0.8f, 0.75f, 0.04f, 1.2f, 1.5f, GlassMat, collide: false);
				RBox(b, r, num16 + 0.3f, num15 + 0.8f, 0f, 0.4f, 0.75f, 1.4f, steelMat);
				RBox(b, r, num16 + 0.4f, num15 + 0.4f, 1f, 0.06f, 0.25f, 0.08f, Mt(new Color(0.05f, 0.05f, 0.05f)), collide: false);
			}
			RLight(r, lx, num12 + 1f, num - 0.9f, new Color(1f, 0.85f, 0.55f), 1.2f, 6f);
			RLight(r, (0f - w) * 0.3f, d * 0.35f, num - 0.8f, new Color(0.9f, 0.95f, 1f), 1.6f, 8f);
		}
	}

	private void FurnishHospital(CityMeshBuilder b, Room r)
	{
		float w = r.W;
		float d = r.D;
		float num = 5f;
		Material material = Mt(new Color(0.93f, 0.94f, 0.95f), 0.1f, 0.5f);
		Material steelMat = SteelMat;
		Material m = ((Props != null && Props.curtain != null) ? Props.curtain : Mt(new Color(0.55f, 0.75f, 0.78f)));
		Material m2 = Mt(new Color(0.35f, 0.55f, 0.75f));
		Material m3 = Gl(new Color(0.25f, 1f, 0.55f), 1.8f);
		Material m4 = Gl(HospitalRed, 5f);
		Material m5 = ((Props != null && Props.tilesWhite != null) ? Props.tilesWhite : material);
		RBox(b, r, 0f, d * 0.5f, 0f, w - 0.1f, 0.012f, d - 0.1f, m5, collide: false);
		CeilingNeon(b, r, Gl(new Color(0.85f, 0.95f, 1f), 3f));
		float num2 = 3.2f;
		float num3 = w * 0.5f - 5.2f;
		float num4 = w * 0.5f - 0.3f;
		float num5 = (num3 + num4) * 0.5f;
		RBox(b, r, num5, num2, 0f, num4 - num3, 1.05f, 0.7f, material);
		RBox(b, r, num5, num2 - 0.36f, 0.4f, num4 - num3, 0.06f, 0.02f, m4, collide: false);
		RBox(b, r, num3, num2 + 0.8f, 0f, 0.15f, 1.05f, 1.6f, material);
		RBox(b, r, num5 + 0.8f, num2 + 0.1f, 1.05f, 0.5f, 0.35f, 0.05f, m3, collide: false);
		r.spots.Add(("reception", r.P(num5 - 0.4f, num2 + 0.95f, 0f), FacingDoor(r)));
		RBox(b, r, num5, num2 + 3.2f, 3.2f, 1.2f, 0.36f, 0.05f, m4, collide: false);
		RBox(b, r, num5, num2 + 3.2f, 2.78f, 0.36f, 1.2f, 0.05f, m4, collide: false);
		for (int i = 0; i < 2; i++)
		{
			for (int j = 0; j < 4; j++)
			{
				float lx = (0f - w) * 0.5f + 1.1f + (float)j * 0.75f;
				float num6 = 2.2f + (float)i * 1.6f;
				RBox(b, r, lx, num6, 0f, 0.6f, 0.45f, 0.55f, Mt(new Color(0.2f, 0.45f, 0.6f), 0.1f, 0.4f), i == 0 && j == 0);
				RBox(b, r, lx, num6 + 0.26f, 0.45f, 0.6f, 0.45f, 0.06f, Mt(new Color(0.2f, 0.45f, 0.6f), 0.1f, 0.4f), collide: false);
			}
		}
		RCollider(r, (0f - w) * 0.5f + 2.2f, 3f, 0f, 3.2f, 0.9f, 2.4f);
		int num7 = Mathf.Clamp(Mathf.FloorToInt((w - 1f) / 2.9f), 3, 6);
		float num8 = (w - 1f) / (float)num7;
		for (int k = 0; k < num7; k++)
		{
			float num9 = (0f - w) * 0.5f + 0.5f + num8 * ((float)k + 0.5f);
			float num10 = d - 1.25f;
			RBox(b, r, num9, num10, 0f, 1f, 0.5f, 2.1f, material);
			RBox(b, r, num9, num10, 0.5f, 0.94f, 0.14f, 2f, LinenMat, collide: false);
			RBox(b, r, num9, d - 0.45f, 0.64f, 0.62f, 0.1f, 0.34f, LinenMat, collide: false);
			RBox(b, r, num9, num10 - 0.35f, 0.64f, 0.97f, 0.05f, 1.25f, m2, collide: false);
			RBox(b, r, num9, d - 0.2f, 0f, 1f, 1.1f, 0.08f, steelMat);
			RBox(b, r, num9 + 0.72f, d - 0.5f, 0f, 0.05f, 1.35f, 0.05f, steelMat, collide: false);
			RBox(b, r, num9 + 0.72f, d - 0.5f, 1.35f, 0.42f, 0.32f, 0.08f, Mt(new Color(0.05f, 0.05f, 0.06f)), collide: false);
			RBox(b, r, num9 + 0.72f, d - 0.55f, 1.4f, 0.36f, 0.24f, 0.02f, m3, collide: false);
			RBox(b, r, num9 - 0.68f, d - 0.6f, 0f, 0.04f, 1.9f, 0.04f, steelMat, collide: false);
			RBox(b, r, num9 - 0.68f, d - 0.6f, 1.6f, 0.16f, 0.26f, 0.06f, Mt(new Color(0.8f, 0.9f, 1f), 0f, 0.9f), collide: false);
			if (k < num7 - 1)
			{
				RBox(b, r, num9 + num8 * 0.5f, d - 1.35f, 0f, 0.04f, 2.3f, 2.5f, m);
			}
			r.spots.Add(("bed", r.P(num9, num10 - 0.95f, 0.66f), FacingDoor(r)));
			r.spots.Add(("stand", r.P(num9 + num8 * 0.3f, num10 - 1.75f, 0f), FacingDoor(r)));
			RLight(r, num9, num10, num - 0.6f, new Color(0.95f, 0.97f, 1f), 0.7f, 4f);
		}
		r.spots.Add(("doctor", r.P((0f - w) * 0.15f, d - 4.1f, 0f), FacingDoor(r)));
		RLight(r, 0f, d * 0.4f, num - 0.5f, new Color(0.95f, 0.98f, 1f), 2.6f, Mathf.Max(w, d));
	}

	private static Color HotelAccent(ZoneId zone)
	{
		return zone switch
		{
			ZoneId.Rich => RichGold, 
			ZoneId.Slums => new Color(1f, 0.45f, 0.15f), 
			ZoneId.Subs => new Color(0.5f, 0.9f, 0.6f), 
			_ => HotelAmber, 
		};
	}

	private void FurnishHotel(CityMeshBuilder b, Room r)
	{
		float w = r.W;
		float d = r.D;
		float num = 5f;
		ZoneId zoneId = ((r.plan != null) ? r.plan.zone : ZoneId.Downtown);
		Color color = HotelAccent(zoneId);
		Material m = Gl(color);
		Material material = ((Props != null && Props.woodFloor != null) ? Props.woodFloor : IWood);
		Material m2 = ((zoneId == ZoneId.Rich && Props != null && Props.marble != null) ? Props.marble : IWood);
		Material m3 = ((Props != null && Props.upholstery != null) ? Props.upholstery : Fabric(2));
		Material m4 = ((Props != null && Props.carpet != null) ? Props.carpet : Mt(new Color(0.3f, 0.08f, 0.1f)));
		r.hotel = PlanHotel(r);
		float zShaft = r.hotel.zShaft;
		Material material2 = (((zoneId == ZoneId.Rich || zoneId == ZoneId.Downtown) && Props != null && Props.marble != null) ? Props.marble : Pbr(Props?.plasterOld, IWall));
		RBox(b, r, 0f, zShaft * 0.5f, 0f, w - 0.1f, 0.012f, zShaft - 0.1f, (zoneId == ZoneId.Rich && Props != null && Props.marble != null) ? Props.marble : material, collide: false);
		float num2 = 3.3f;
		float num3 = (0f - w) * 0.5f + 0.3f;
		float num4 = (0f - w) * 0.5f + 5f;
		float num5 = (num3 + num4) * 0.5f;
		RBox(b, r, num5, num2, 0f, num4 - num3, 1.08f, 0.75f, m2);
		RBox(b, r, num5, num2 - 0.38f, 0.85f, num4 - num3, 0.05f, 0.02f, m, collide: false);
		RBox(b, r, num4, num2 + 0.8f, 0f, 0.15f, 1.08f, 1.6f, m2);
		r.spots.Add(("clerk", r.P(num5, num2 + 0.95f, 0f), FacingDoor(r)));
		float num6 = num2 + 1.9f;
		RBox(b, r, num5, num6, 0f, num4 - num3, 2.8f, 0.15f, material2);
		RBox(b, r, num5, num6 - 0.09f, 2.62f, num4 - num3, 0.05f, 0.03f, m, collide: false);
		RBox(b, r, num5, num6 - 0.1f, 1.3f, 2.4f, 1.2f, 0.06f, IWood, collide: false);
		for (int i = 0; i < 12; i++)
		{
			RBox(b, r, num5 - 1f + (float)(i % 6) * 0.4f, num6 - 0.15f, 1.5f + (float)(i / 6) * 0.5f, 0.08f, 0.14f, 0.03f, Mt(RichGold, 1f, 0.8f), collide: false);
		}
		RBox(b, r, w * 0.5f - 0.6f, 2.6f, 0f, 0.9f, 0.45f, 2.4f, m3);
		RBox(b, r, w * 0.5f - 0.15f, 2.6f, 0.45f, 0.2f, 0.5f, 2.4f, m3, collide: false);
		RBox(b, r, w * 0.5f - 2f, 2.6f, 0f, 0.9f, 0.42f, 1.2f, IWood);
		float lz = Mathf.Min(d * 0.5f - 0.8f, zShaft - 1.2f);
		RBox(b, r, w * 0.5f - 0.7f, lz, 0f, 0.6f, 0.6f, 0.6f, Mt(new Color(0.2f, 0.18f, 0.16f)));
		RBox(b, r, w * 0.5f - 0.7f, lz, 0.6f, 0.9f, 1.1f, 0.9f, Mt(new Color(0.1f, 0.3f, 0.1f)), collide: false);
		RBox(b, r, 0f, 2.2f, 0f, 3.6f, 0.015f, 2.4f, m4, collide: false);
		RBox(b, r, 0f, (3.4f + zShaft - 0.3f) * 0.5f, 0f, 1.6f, 0.015f, zShaft - 0.3f - 3.4f, m4, collide: false);
		RLight(r, num5, num2, num - 0.8f, color, 1.2f, 6f);
		BuildHotelCore(b, r, r.hotel, color, material2);
		r.spots.Add(("hotelcore", r.P(0f, 0f, 0f), FacingDoor(r)));
		RLight(r, 0f, zShaft - 2.2f, num - 0.8f, new Color(1f, 0.82f, 0.6f), 1.3f, 7f);
	}

	private void FurnishCasino(CityMeshBuilder b, Room r)
	{
		float w = r.W;
		float d = r.D;
		float num = 5f;
		Material material = Mt(RichGold, 1f, 0.85f);
		Material material2 = Gl(RichGold, 5f);
		Material material3 = Gl(new Color(1f, 0.1f, 0.2f));
		Material m = Mt(new Color(0.05f, 0.35f, 0.15f), 0f, 0.1f);
		Material m2 = Mt(new Color(0.32f, 0.04f, 0.08f), 0f, 0.1f);
		Material material4 = Mt(new Color(0.03f, 0.03f, 0.035f), 0.3f, 0.6f);
		Material iWood = IWood;
		RBox(b, r, 0f, d * 0.5f, 0f, w - 0.1f, 0.012f, d - 0.1f, m2, collide: false);
		CeilingNeon(b, r, material2);
		for (int i = -1; i <= 1; i += 2)
		{
			RBox(b, r, (float)i * (w * 0.5f - 0.03f), d * 0.5f, 3.6f, 0.05f, 0.08f, d - 0.2f, material3, collide: false);
			RBox(b, r, (float)i * (w * 0.5f - 0.03f), d * 0.5f, 0f, 0.05f, 0.9f, d - 0.2f, material4, collide: false);
		}
		for (int j = -1; j <= 1; j += 2)
		{
			for (float num2 = 2.6f; num2 < d - 3.2f; num2 += 1.45f)
			{
				float lx = (float)j * (w * 0.5f - 0.6f);
				RBox(b, r, lx, num2, 0f, 0.85f, 1.75f, 0.9f, material4);
				Vector3 vector = ((j < 0) ? r.right : (-r.right));
				Vector3 vector2 = r.P(lx, num2, 0f) + vector * 0.44f;
				b.AddBox(vector2 + Vector3.up * 1.15f, AxisSize(r.right, r.fwd, 0.03f, 0.5f, 0.6f), Gl(new Color(0.4f, 0.8f, 1f), 1.5f));
				b.AddBox(vector2 + Vector3.up * 1.62f, AxisSize(r.right, r.fwd, 0.03f, 0.12f, 0.75f), (j < 0) ? material2 : material3);
				b.AddBox(r.P(lx, num2, 1.78f), new Vector3(0.6f, 0.05f, 0.6f), material2);
				r.spots.Add(("slot", r.P(lx, num2, 0f) + vector * 0.45f, Quaternion.LookRotation(vector, Vector3.up)));
			}
		}
		float num3 = d * 0.46f;
		float num4 = (0f - w) * 0.2f;
		float lx2 = w * 0.2f;
		RBox(b, r, num4, num3, 0f, 3.2f, 0.82f, 1.5f, iWood);
		RBox(b, r, num4, num3, 0.82f, 3f, 0.04f, 1.3f, m, collide: false);
		b.AddPrism(r.P(num4 - 0.9f, num3, 0.86f), 0.55f, 0.12f, 24, iWood, Mt(new Color(0.5f, 0.08f, 0.08f), 0.2f, 0.6f), Vector2.one, Vector2.zero);
		b.AddPrism(r.P(num4 - 0.9f, num3, 0.98f), 0.12f, 0.12f, 12, material, material, Vector2.one, Vector2.zero);
		for (int k = 0; k < 12; k++)
		{
			RBox(b, r, num4 + 0.1f + (float)(k % 6) * 0.22f, num3 - 0.25f + (float)(k / 6) * 0.3f, 0.865f, 0.2f, 0.005f, 0.26f, (k % 2 == 0) ? Mt(new Color(0.7f, 0.05f, 0.05f)) : material4, collide: false);
		}
		r.spots.Add(("roulette", r.P(num4, num3 + 1.15f, 0f), FacingDoor(r)));
		RBox(b, r, lx2, num3, 0f, 2.6f, 0.82f, 1.3f, iWood);
		RBox(b, r, lx2, num3, 0.82f, 2.4f, 0.04f, 1.1f, m, collide: false);
		RBox(b, r, lx2, num3 + 0.35f, 0.86f, 0.5f, 0.12f, 0.2f, material4, collide: false);
		r.spots.Add(("blackjack", r.P(lx2, num3 + 1f, 0f), FacingDoor(r)));
		RLight(r, num4, num3, num - 1.2f, new Color(1f, 0.85f, 0.5f), 2f, 6f);
		RLight(r, lx2, num3, num - 1.2f, new Color(1f, 0.85f, 0.5f), 2f, 6f);
		RBox(b, r, 0f, d - 1.4f, 0f, w * 0.55f, 1.1f, 0.7f, iWood);
		RBox(b, r, 0f, d - 1.4f, 1.1f, w * 0.55f + 0.1f, 0.06f, 0.8f, material, collide: false);
		RBox(b, r, 0f, d - 1.78f, 0.3f, w * 0.55f, 0.05f, 0.02f, material2, collide: false);
		RBox(b, r, 0f, d - 0.12f, 1.4f, w * 0.5f, 1.8f, 0.12f, (Props != null && Props.mirror != null) ? Props.mirror : material4, collide: false);
		r.spots.Add(("host", r.P(0f, d - 0.7f, 0f), FacingDoor(r)));
		for (int l = -1; l <= 1; l += 2)
		{
			RBox(b, r, (float)l * w * 0.33f, d * 0.72f, 0f, 0.6f, num, 0.6f, material);
			RBox(b, r, (float)l * w * 0.33f, 2.2f, 0f, 0.6f, num, 0.6f, material);
		}
		for (int n = 0; n < 3; n++)
		{
			float lz = d * (0.25f + (float)n * 0.25f);
			RBox(b, r, 0f, lz, num - 0.9f, 1.4f, 0.5f, 1.4f, material2, collide: false);
			RBox(b, r, 0f, lz, num - 0.4f, 0.05f, 0.4f, 0.05f, material, collide: false);
			RLight(r, 0f, lz, num - 1.3f, new Color(1f, 0.82f, 0.5f), 1.8f, 9f);
		}
		r.spinLights.Add((r.P((0f - w) * 0.3f, d * 0.5f, num - 0.3f), new Color(1f, 0.75f, 0.2f)));
		r.spinLights.Add((r.P(w * 0.3f, d * 0.5f, num - 0.3f), new Color(1f, 0.15f, 0.3f)));
	}

	private void FurnishHouse(CityMeshBuilder b, Room r)
	{
		float w = r.W;
		float d = r.D;
		float num = 5f;
		ZoneId zoneId = ((r.plan == null) ? ZoneId.Subs : r.plan.zone);
		float num2 = w * 0.5f - 5.6f;
		float num3 = (0f - w) * 0.5f;
		float num4 = num2 - 0.2f;
		float num5 = (num3 + num4) * 0.5f;
		Material material = ((Props != null && Props.woodFloor != null) ? Props.woodFloor : IWood);
		Material m = ((Props != null && Props.upholstery != null) ? Props.upholstery : Fabric(3));
		Material m2 = ((zoneId == ZoneId.Rich && Props != null && Props.marble != null) ? Props.marble : ((Props != null && Props.tilesWhite != null) ? Props.tilesWhite : IWood));
		Material steelMat = SteelMat;
		Color color = new Color(1f, 0.8f, 0.58f);
		RBox(b, r, num5, d * 0.5f, 0f, num4 - num3 - 0.1f, 0.012f, d - 0.1f, (zoneId == ZoneId.Slums && Props != null && Props.plasterOld != null) ? (Props.concreteDark ?? material) : material, collide: false);
		float num6 = d - 3f;
		float num7 = d - 1.7f;
		RBox(b, r, num2 - 0.1f, num6 * 0.5f, 0f, 0.2f, num, num6, IWall);
		RBox(b, r, num2 - 0.1f, (num7 + d) * 0.5f, 0f, 0.2f, num, d - num7, IWall);
		RBox(b, r, num2 - 0.1f, (num6 + num7) * 0.5f, 2.4f, 0.2f, num - 2.4f, num7 - num6, IWall);
		float num8 = num3 + 1.25f;
		float num9 = d - 1.2f;
		RBox(b, r, num8, num9, 0f, 1.7f, 0.42f, 2.1f, IWood);
		RBox(b, r, num8, num9, 0.42f, 1.64f, 0.18f, 2f, LinenMat, collide: false);
		RBox(b, r, num8, d - 0.42f, 0.6f, 1.3f, 0.12f, 0.34f, LinenMat, collide: false);
		RBox(b, r, num8, num9 - 0.35f, 0.6f, 1.68f, 0.06f, 1.25f, Fabric(0), collide: false);
		RBox(b, r, num8 + 1.2f, d - 0.35f, 0f, 0.5f, 0.55f, 0.45f, IWood);
		RBox(b, r, num8 + 1.2f, d - 0.35f, 0.55f, 0.16f, 0.3f, 0.16f, Gl(color, 3f), collide: false);
		r.spots.Add(("bed", r.P(num8 - 0.35f, num9 - 0.95f, 0.62f), FacingDoor(r)));
		r.spots.Add(("stand", r.P(num8 + 1.1f, num9 - 1.7f, 0f), FacingDoor(r)));
		r.spots.Add(("chest", r.P(num8, num9 - 1.45f, 0f), FacingDoor(r)));
		RBox(b, r, num8, num9 - 1.45f, 0f, 1.2f, 0.5f, 0.5f, IWood);
		RBox(b, r, num3 + 0.35f, 2.6f, 0f, 0.65f, 0.92f, 3.6f, IWood);
		RBox(b, r, num3 + 0.35f, 2.6f, 0.92f, 0.7f, 0.05f, 3.7f, m2, collide: false);
		RBox(b, r, num3 + 0.1f, 2.6f, 1.5f, 0.3f, 0.7f, 3.4f, IWood, collide: false);
		RBox(b, r, num3 + 0.45f, 4.8f, 0f, 0.75f, 1.9f, 0.75f, steelMat);
		RBox(b, r, num5 + 0.6f, 3f, 0f, 1.4f, 0.75f, 0.9f, IWood);
		for (int i = -1; i <= 1; i += 2)
		{
			RBox(b, r, num5 + 0.6f + (float)i * 0.95f, 3f, 0f, 0.42f, 0.45f, 0.42f, IWood, collide: false);
		}
		float lz = d * 0.55f;
		RBox(b, r, num4 - 0.08f, lz, 1.2f, 0.06f, 0.85f, 1.5f, Mt(new Color(0.02f, 0.02f, 0.03f), 0.4f, 0.9f), collide: false);
		RBox(b, r, num4 - 0.12f, lz, 1.25f, 0.02f, 0.75f, 1.4f, Gl(new Color(0.3f, 0.5f, 0.9f), 0.8f), collide: false);
		RBox(b, r, num4 - 3.1f, lz, 0f, 0.9f, 0.45f, 2.3f, m);
		RBox(b, r, num4 - 3.5f, lz, 0.45f, 0.2f, 0.5f, 2.3f, m, collide: false);
		RBox(b, r, num4 - 1.8f, lz, 0f, 0.6f, 0.4f, 1f, IWood);
		RBox(b, r, num4 - 2.2f, lz, 0f, 2.6f, 0.012f, 2.8f, (Props != null && Props.rug != null) ? Props.rug : Fabric(4), collide: false);
		RBox(b, r, num4 - 0.45f, 1.2f, 0f, 0.7f, 2f, 1.1f, steelMat);
		RBox(b, r, num4 - 0.82f, 1.2f, 1.7f, 0.02f, 0.06f, 0.9f, Gl(new Color(0.3f, 0.9f, 1f), 3f), collide: false);
		r.spots.Add(("locker", r.P(num4 - 0.45f, 1.2f, 0f), Quaternion.LookRotation(-r.right, Vector3.up)));
		RLight(r, num5, d * 0.45f, num - 0.7f, color, 1.4f, 7f);
		RLight(r, num8, num9 - 1f, num - 0.8f, color, 0.7f, 4f);
		Material paintYellowMat = PaintYellowMat;
		Material mat = ((Props != null && Props.concreteDark != null) ? Props.concreteDark : ConcreteMat);
		Rect rect = LiftRect(r);
		float y = r.y0 - 0.2f;
		float y2 = r.y0 - 3.6f;
		Vector3[] array = new Vector3[4]
		{
			new Vector3(rect.xMin, y2, rect.yMin),
			new Vector3(rect.xMax, y2, rect.yMin),
			new Vector3(rect.xMax, y2, rect.yMax),
			new Vector3(rect.xMin, y2, rect.yMax)
		};
		Vector3[] array2 = new Vector3[4]
		{
			new Vector3(rect.xMin, y, rect.yMin),
			new Vector3(rect.xMax, y, rect.yMin),
			new Vector3(rect.xMax, y, rect.yMax),
			new Vector3(rect.xMin, y, rect.yMax)
		};
		for (int j = 0; j < 4; j++)
		{
			int num10 = (j + 1) % 4;
			b.AddQuad(mat, array[num10], array[j], array2[j], array2[num10]);
		}
		b.AddQuad(mat, array[0], array[1], array[2], array[3]);
		float x = r.liftSize.x;
		float y3 = r.liftSize.y;
		RBox(b, r, r.lift.x, r.lift.y - y3 * 0.5f - 0.12f, 0f, x + 0.48f, 0.012f, 0.24f, paintYellowMat, collide: false);
		RBox(b, r, r.lift.x, r.lift.y + y3 * 0.5f + 0.12f, 0f, x + 0.48f, 0.012f, 0.24f, paintYellowMat, collide: false);
		for (int k = -1; k <= 1; k += 2)
		{
			RBox(b, r, r.lift.x + (float)k * (x * 0.5f + 0.12f), r.lift.y, 0f, 0.24f, 0.012f, y3, paintYellowMat, collide: false);
		}
		AddPointLight(r.P(r.lift.x, r.lift.y, 0f) + Vector3.down * 3.1999998f, new Color(1f, 0.75f, 0.4f), 1.4f, 4.5f, "Garage Pit Light", 10.5f);
		RBox(b, r, w * 0.5f - 0.03f, d * 0.5f, 0f, 0.04f, 2.2f, d - 0.2f, (Props != null && Props.metalPanels != null) ? Props.metalPanels : DarkMetal, collide: false);
		Vector2 terminal = r.terminal;
		RBox(b, r, terminal.x, terminal.y, 0f, 0.5f, 1.05f, 0.45f, steelMat);
		RBox(b, r, terminal.x + 0.05f, terminal.y, 1.05f, 0.5f, 0.42f, 0.5f, DarkMetal, collide: false);
		RBox(b, r, terminal.x + 0.3f, terminal.y, 1.52f, 0.04f, 0.04f, 0.5f, _lib.neon[0], collide: false);
		RBox(b, r, r.lift.x, d - 0.6f, 0f, 2.4f, 0.9f, 0.6f, steelMat);
		RLight(r, r.lift.x, d * 0.45f, num - 0.7f, new Color(0.85f, 0.95f, 1f), 1.6f, 7f);
		Vector3 vector = r.faceCenter + r.right * r.door2X;
		Vector3 vector2 = r.curb + r.n * 1.3f;
		float num11 = r.door2W * 0.5f + 0.5f;
		Vector3 vector3 = vector2 - r.right * num11;
		vector3.y = 0.006f;
		Vector3 vector4 = vector2 + r.right * num11;
		vector4.y = 0.006f;
		Vector3 c = r.curb + r.right * num11;
		c.y = 0.206f;
		Vector3 vector5 = r.curb - r.right * num11;
		vector5.y = 0.206f;
		if (Vector3.Cross(vector5 - vector3, vector4 - vector3).y > 0f)
		{
			b.AddQuad(mat, vector3, vector4, c, vector5);
		}
		else
		{
			b.AddQuad(mat, vector3, vector5, c, vector4);
		}
		Vector3 center = vector + r.n * 0.25f + Vector3.up * (r.y0 + r.door2H + 0.45f);
		b.AddBox(center, AxisSize(r.right, r.n, r.door2W + 0.6f, 0.5f, 0.5f), steelMat);
		Vector3 vector6 = r.faceCenter + r.right * r.doorX + Vector3.up * r.y0;
		b.AddBox(vector6 + r.n * 0.12f + r.right * 1.55f + Vector3.up * 2.4f, new Vector3(0.2f, 0.25f, 0.2f), Gl(color, 3f));
		AddPointLight(vector6 + r.n * 0.8f + Vector3.up * 2.6f, color, 1.6f, 6f, "Porch Light", 10.2f);
	}

	private void FinishFacility(GameObject building, Room r)
	{
		FacilityPlan plan = r.plan;
		Transform transform = building.transform;
		Vector3 vector = r.faceCenter + r.right * r.doorX + Vector3.up * r.y0;
		Color color = FacilityColor(plan.kind);
		Facility facility = new Facility
		{
			kind = plan.kind,
			zone = plan.zone,
			id = plan.id,
			name = plan.name,
			root = transform,
			door = vector,
			outward = r.n,
			curb = CurbOutside(vector, r.dir) + Vector3.up * 0.2f,
			number = plan.index
		};
		ZoneDefinition zoneDefinition = CityZones.Get(plan.zone);
		int num = seed + plan.index * 101 + (int)plan.kind * 13 + (int)plan.zone * 7;
		int num2 = 0;
		foreach (var spot in r.spots)
		{
			string item = spot.what;
			Vector3 item2 = spot.pos;
			Quaternion item3 = spot.rot;
			Vector3 vector2 = item3 * Vector3.forward;
			switch (item)
			{
			case "cell":
				facility.cells.Add(new Pose(item2, item3));
				break;
			case "bed":
				facility.beds.Add(new Pose(item2, item3));
				if (plan.kind != FacilityKind.Hospital)
				{
					float num3 = ((plan.kind == FacilityKind.Hotel) ? 0.4f : ((plan.kind == FacilityKind.House) ? 0.35f : 0f));
					RestBed.Create(transform, item2, item3, plan.id, plan.name, Quaternion.Inverse(item3) * (-vector2 * 0.95f + r.right * num3));
				}
				break;
			case "stand":
				facility.standSpots.Add(new Pose(item2, item3));
				break;
			case "officer":
				StaffNpc.Spawn<PoliceOfficer>(transform, item2, vector2, Outfit.Police, num + num2++, "Desk Sergeant", plan.name, PoliceBlue, plan.id);
				break;
			case "guard":
				StaffNpc.Spawn<JailGuard>(transform, item2, vector2, Outfit.Guard, num + num2++, "Corrections Officer", plan.name, JailGrey, plan.id);
				break;
			case "reception":
				StaffNpc.Spawn<HospitalReceptionist>(transform, item2, vector2, Outfit.Nurse, num + num2++, "Admissions", plan.name, HospitalRed, plan.id);
				break;
			case "doctor":
				StaffNpc.Spawn<HospitalDoctor>(transform, item2, vector2, Outfit.Doctor, num + num2++, "Attending Physician", plan.name, HospitalRed, plan.id);
				break;
			case "clerk":
				StaffNpc.Spawn<HotelClerk>(transform, item2, vector2, Outfit.Receptionist, num + num2++, "Front Desk", plan.name, zoneDefinition.color, plan.id);
				break;
			case "roulette":
				StaffNpc.Spawn<CasinoCroupier>(transform, item2, vector2, Outfit.Croupier, num + num2++, "Roulette Croupier", plan.name, CasinoGold, plan.id).game = CasinoGame.Roulette;
				break;
			case "blackjack":
				StaffNpc.Spawn<CasinoCroupier>(transform, item2, vector2, Outfit.Croupier, num + num2++, "Blackjack Dealer", plan.name, CasinoGold, plan.id).game = CasinoGame.Blackjack;
				break;
			case "host":
				StaffNpc.Spawn<CasinoHost>(transform, item2, vector2, Outfit.Suit, num + num2++, "Casino Host", plan.name, CasinoGold, plan.id);
				break;
			case "slot":
				SlotMachine.Create(transform, item2, item3, plan.id);
				break;
			case "hotelcore":
				FinishHotel(transform, r, facility, HotelAccent(plan.zone));
				break;
			case "roomdoor":
			{
				CitySlidingDoor citySlidingDoor = InnerDoor(transform, item2, r.n);
				string id = plan.id;
				citySlidingDoor.allowOpen = () => DistrictState.HasHotelRoom(id);
				LockedDoorPrompt.Add(citySlidingDoor, id);
				break;
			}
			case "stash":
				StorageBox.Create(transform, item2 + Vector3.up * 0.3f, new Vector3(1.2f, 0.6f, 0.6f), item3, plan.id + "-stash", "Room Stash", plan.name, 30, color, plan.id);
				break;
			case "chest":
				StorageBox.Create(transform, item2 + Vector3.up * 0.25f, new Vector3(1.2f, 0.5f, 0.5f), item3, plan.id + "-chest", "Bedroom Chest", plan.name, 40, color, plan.id);
				break;
			case "locker":
				StorageBox.Create(transform, item2 + Vector3.up * 1f, new Vector3(1.1f, 2f, 0.7f), item3, plan.id + "-locker", "Gun Locker", plan.name, 24, color, plan.id);
				break;
			case "wardrobe":
				StorageBox.Create(transform, item2 + Vector3.up * 1.1f, new Vector3(1.4f, 2.2f, 0.6f), item3, plan.id + "-wardrobe", "Wardrobe", plan.name, 20, color, plan.id);
				break;
			}
		}
		if (plan.kind == FacilityKind.Police)
		{
			PoliceWantedScreens(transform, vector, r.n, r.right, r.faceWidth);
		}
		if (plan.kind == FacilityKind.Police || plan.kind == FacilityKind.Jail)
		{
			JailBlock jailBlock = building.AddComponent<JailBlock>();
			jailBlock.facilityId = plan.id;
			jailBlock.zone = plan.zone;
		}
		if (plan.kind == FacilityKind.House)
		{
			facility.price = zoneDefinition.housePrice + (plan.index * 7919 + seed) % 5 * (zoneDefinition.housePrice / 20);
			facility.number = 12 + (plan.index * 37 + seed) % 80;
			FinishHouseGarage(building, r, facility);
			if (r.slidingDoor != null)
			{
				string id2 = plan.id;
				r.slidingDoor.allowOpen = () => DistrictState.OwnsHouse(id2);
				LockedDoorPrompt.Add(r.slidingDoor, id2);
			}
			HouseForSale.Create(transform, vector + r.n * 1.6f + r.right * -2.3000002f + Vector3.up * 0.2f * 0f, r.n, facility);
		}
		else
		{
			string line = plan.kind switch
			{
				FacilityKind.Police => "POLICE  //  BOUNTY PAYOUTS", 
				FacilityKind.Hospital => "HOSPITAL  //  EMERGENCY", 
				FacilityKind.Hotel => "HOTEL  //  ROOMS " + Bank(zoneDefinition.hotelPrice) + " / STAY", 
				FacilityKind.Jail => "DETENTION CENTER", 
				_ => "CASINO  //  SLOTS  //  ROULETTE  //  BLACKJACK", 
			};
			VehicleSigns.Sign(transform, vector + Vector3.up * 4.35f, r.n, Mathf.Clamp(r.faceWidth - 3f, 4f, (plan.kind == FacilityKind.Casino) ? 12f : 8f), plan.name, line, color);
			if (plan.kind == FacilityKind.Hotel)
			{
				facility.price = zoneDefinition.hotelPrice;
			}
			if (plan.kind == FacilityKind.Hospital)
			{
				CityMeshBuilder cityMeshBuilder = new CityMeshBuilder();
				Vector3 vector3 = vector + r.n * 0.15f + Vector3.up * 7.8f;
				cityMeshBuilder.AddBox(vector3, AxisSize(r.right, r.n, 2.4f, 0.7f, 0.12f), Gl(HospitalRed, 6f));
				cityMeshBuilder.AddBox(vector3, AxisSize(r.right, r.n, 0.7f, 2.4f, 0.12f), Gl(HospitalRed, 6f));
				Commit(cityMeshBuilder, "Hospital Cross", transform, Vector3.zero, castShadows: false);
				AddPointLight(vector3 + r.n * 1.5f, HospitalRed, 6f, 12f, "Cross Light", 10.3f);
			}
			if (plan.kind == FacilityKind.Casino)
			{
				CityMeshBuilder cityMeshBuilder2 = new CityMeshBuilder();
				Material mat = Gl(CasinoGold, 6f);
				for (int num4 = -1; num4 <= 1; num4 += 2)
				{
					cityMeshBuilder2.AddBox(vector + r.n * 0.6f + r.right * ((float)num4 * 2.2f) + Vector3.up * 2.2f, new Vector3(0.25f, 4.4f, 0.25f), mat, YRot(r.n));
				}
				cityMeshBuilder2.AddBox(vector + r.n * 0.6f + Vector3.up * 4.45f, AxisSize(r.right, r.n, 4.7f, 0.25f, 0.25f), mat);
				GameObject gameObject = Commit(cityMeshBuilder2, "Casino Arch", transform, Vector3.zero, castShadows: false);
				if (gameObject != null && addColliders)
				{
					for (int num5 = -1; num5 <= 1; num5 += 2)
					{
						GameObject obj = new GameObject("Arch Post");
						obj.transform.SetParent(gameObject.transform, worldPositionStays: false);
						obj.transform.SetPositionAndRotation(vector + r.n * 0.6f + r.right * ((float)num5 * 2.2f) + Vector3.up * 2.2f, Quaternion.LookRotation(r.n, Vector3.up));
						obj.AddComponent<BoxCollider>().size = new Vector3(0.3f, 4.4f, 0.3f);
					}
				}
				AddPointLight(vector + r.n * 2f + Vector3.up * 3f, CasinoGold, 8f, 14f, "Casino Light", 10.4f);
			}
		}
		GameObject gameObject2 = new GameObject(plan.name + " Marker");
		gameObject2.transform.SetParent(transform, worldPositionStays: false);
		gameObject2.transform.position = vector;
		var (icon, glyph, category) = plan.kind switch
		{
			FacilityKind.Police => (MinimapIcon.Square, "*", MapCategory.Police), 
			FacilityKind.Hospital => (MinimapIcon.Square, "+", MapCategory.Hospital), 
			FacilityKind.Hotel => (MinimapIcon.Square, "H", MapCategory.Hotel), 
			FacilityKind.Jail => (MinimapIcon.Square, "J", MapCategory.Police), 
			FacilityKind.Casino => (MinimapIcon.Diamond, "$", MapCategory.Casino), 
			_ => (MinimapIcon.Square, "h", MapCategory.Property), 
		};
		MinimapMarker.Add(gameObject2, icon, color, glyph, plan.name, clampToEdge: false, (plan.kind == FacilityKind.Casino) ? 24f : 20f, 12).category = category;
		CityFacilities.Register(facility);
	}

	private static string Bank(long amount)
	{
		return Devices.Bank.Format(amount);
	}

	private void FinishHouseGarage(GameObject building, Room r, Facility f)
	{
		Transform parent = building.transform;
		Vector3 vector = r.faceCenter + r.right * r.door2X + Vector3.up * r.y0;
		_doorways.Add(vector + r.right * 1.7f);
		_doorways.Add(vector - r.right * 1.7f);
		_driveways.Add(new Vector4(vector.x, vector.z, r.curb.x, r.curb.z));
		if (addColliders)
		{
			Vector3 vector2 = r.curb + r.n * 1.3f;
			Vector3 vector3 = r.curb + Vector3.up * 0.2f;
			Vector3 normalized = (vector3 - vector2).normalized;
			GameObject obj = new GameObject("Driveway Ramp");
			obj.transform.SetParent(parent, worldPositionStays: true);
			Quaternion quaternion = Quaternion.LookRotation(normalized, Vector3.up);
			obj.transform.SetPositionAndRotation((vector2 + vector3) * 0.5f - quaternion * Vector3.up * 0.15f, quaternion);
			obj.AddComponent<BoxCollider>().size = new Vector3(r.door2W + 1f, 0.3f, Vector3.Distance(vector2, vector3) + 0.02f);
		}
		GameObject gameObject = BuildLift(parent, r, r.P(r.lift.x, r.lift.y, 0f));
		float doorW = r.doorW;
		float doorH = r.doorH;
		r.doorW = r.door2W;
		r.doorH = r.door2H;
		GameObject gameObject2 = BuildRollDoor(parent, r, vector);
		r.doorW = doorW;
		r.doorH = doorH;
		PublicGarage garage = PublicGarage.Create(parent, 100 + r.plan.index + (int)r.plan.zone * 10, seed, gameObject.transform, 3.6f, r.liftSize, gameObject2.transform, r.door2H, r.P(r.terminal.x, r.terminal.y, 0f), Quaternion.LookRotation(r.right, Vector3.up), vector, r.n, 5f, f.id, f.name + " Garage");
		f.garage = garage;
	}

	private CitySlidingDoor InnerDoor(Transform parent, Vector3 pos, Vector3 normal)
	{
		GameObject door = new GameObject("Room Door");
		door.transform.SetParent(parent, worldPositionStays: false);
		door.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(normal, Vector3.up));
		CitySlidingDoor citySlidingDoor = door.AddComponent<CitySlidingDoor>();
		citySlidingDoor.leftPanel = MakePanel("Left Panel", -0.55f);
		citySlidingDoor.rightPanel = MakePanel("Right Panel", 0.55f);
		citySlidingDoor.slideDistance = 1.02f;
		citySlidingDoor.triggerRadius = 2.4f;
		return citySlidingDoor;
		Transform MakePanel(string name, float x)
		{
			GameObject gameObject = new GameObject(name);
			gameObject.transform.SetParent(door.transform, worldPositionStays: false);
			gameObject.transform.localPosition = new Vector3(x, 0f, 0f);
			if (_doorMesh != null)
			{
				gameObject.AddComponent<MeshFilter>().sharedMesh = _doorMesh;
				gameObject.AddComponent<MeshRenderer>().sharedMaterials = _doorMats;
			}
			BoxCollider boxCollider = gameObject.AddComponent<BoxCollider>();
			boxCollider.center = new Vector3(0f, 1.5f, 0f);
			boxCollider.size = new Vector3(1.1f, 3f, 0.14f);
			return gameObject.transform;
		}
	}

	private HotelLayout PlanHotel(Room r)
	{
		HotelLayout hotelLayout = new HotelLayout();
		float w = r.W;
		float d = r.D;
		hotelLayout.zCar = d - 1.45f;
		hotelLayout.zShaft = hotelLayout.zCar - 1.55f;
		hotelLayout.zCorr = hotelLayout.zShaft - 2.1f;
		float num = ((r.tierTop > r.y0 + 1f) ? r.tierTop : (r.yC + 12f)) - r.y0;
		hotelLayout.floors = Mathf.Clamp(Mathf.FloorToInt((num - 5f - 0.4f) / 3.5f), 1, 9);
		hotelLayout.topRel = hotelLayout.FloorRel(hotelLayout.floors) + 3.5f;
		hotelLayout.rooms = ((w >= 15.5f) ? 4 : 3);
		hotelLayout.slotX0 = new float[hotelLayout.rooms];
		hotelLayout.slotX1 = new float[hotelLayout.rooms];
		hotelLayout.doorX = new float[hotelLayout.rooms];
		float num2 = w / (float)hotelLayout.rooms;
		for (int i = 0; i < hotelLayout.rooms; i++)
		{
			hotelLayout.slotX0[i] = (0f - w) * 0.5f + (float)i * num2;
			hotelLayout.slotX1[i] = hotelLayout.slotX0[i] + num2;
			hotelLayout.doorX[i] = (hotelLayout.slotX0[i] + hotelLayout.slotX1[i]) * 0.5f;
		}
		return hotelLayout;
	}

	private void HRect(Room r, float lx0, float lz0, float lx1, float lz1, out float x0, out float z0, out float x1, out float z1)
	{
		Vector3 vector = r.P(lx0, lz0, 0f);
		Vector3 vector2 = r.P(lx1, lz1, 0f);
		x0 = Mathf.Min(vector.x, vector2.x);
		x1 = Mathf.Max(vector.x, vector2.x);
		z0 = Mathf.Min(vector.z, vector2.z);
		z1 = Mathf.Max(vector.z, vector2.z);
	}

	private void HFloor(CityMeshBuilder b, Room r, Material m, float lx0, float lz0, float lx1, float lz1, float y, float tile)
	{
		HRect(r, lx0, lz0, lx1, lz1, out var x, out var z, out var x2, out var z2);
		FloorQuad(b, m, x, z, x2, z2, r.y0 + y, tile);
	}

	private void HCeiling(CityMeshBuilder b, Room r, Material m, float lx0, float lz0, float lx1, float lz1, float y, float tile)
	{
		HRect(r, lx0, lz0, lx1, lz1, out var x, out var z, out var x2, out var z2);
		float y2 = r.y0 + y;
		b.AddQuad(m, new Vector3(x, y2, z), new Vector3(x, y2, z2), new Vector3(x2, y2, z2), new Vector3(x2, y2, z), new Vector2(x, z) / tile, new Vector2(x, z2) / tile, new Vector2(x2, z2) / tile, new Vector2(x2, z) / tile);
	}

	private void HBox(CityMeshBuilder b, Room r, float lx0, float lz0, float y0, float lx1, float lz1, float y1, Material m, bool collide = true)
	{
		if (!(lx1 - lx0 < 0.005f) && !(lz1 - lz0 < 0.005f) && !(y1 - y0 < 0.005f))
		{
			RBox(b, r, (lx0 + lx1) * 0.5f, (lz0 + lz1) * 0.5f, y0, lx1 - lx0, y1 - y0, lz1 - lz0, m, collide);
		}
	}

	private void HCol(Room r, float lx0, float lz0, float y0, float lx1, float lz1, float y1)
	{
		if (!(lx1 - lx0 < 0.005f) && !(lz1 - lz0 < 0.005f) && !(y1 - y0 < 0.005f))
		{
			RCollider(r, (lx0 + lx1) * 0.5f, (lz0 + lz1) * 0.5f, y0, lx1 - lx0, y1 - y0, lz1 - lz0);
		}
	}

	private void BuildHotelCore(CityMeshBuilder b, Room r, HotelLayout h, Color accentC, Material lobbyMat)
	{
		float w = r.W;
		float d = r.D;
		float num = w * 0.5f;
		CityPropLibrary props = Props;
		Material m = Pbr(props?.plasterOld, IWall);
		Material m2 = Pbr(props?.plasterWhite, IWall);
		Material m3 = Pbr(props?.ceilingPaint, ICeil);
		Material m4 = ((props != null && props.carpet != null) ? props.carpet : Mt(new Color(0.3f, 0.08f, 0.1f)));
		_ = SteelMat;
		Material m5 = Pbr(props?.woodFloor, IWood);
		Material m6 = Pbr(props?.blackMetal, DarkMetal);
		Material m7 = Gl(accentC, 3.2f);
		Material m8 = ((_lib.lampWarm != null) ? _lib.lampWarm : Gl(new Color(1f, 0.85f, 0.65f), 2f));
		float zShaft = h.zShaft;
		float zCorr = h.zCorr;
		float num2 = d;
		float num3 = h.FloorRel(h.floors) + 3.25f;
		for (int i = -1; i <= 1; i += 2)
		{
			HBox(b, r, (i < 0) ? (-1.5f) : 1.25f, zShaft, 0f, (i < 0) ? (-1.25f) : 1.5f, num2, 5f, lobbyMat);
			HBox(b, r, (i < 0) ? (-1.5f) : 1.25f, zShaft, 5f, (i < 0) ? (-1.25f) : 1.5f, num2, num3, m);
			HBox(b, r, (i < 0) ? (-1.5f) : 0.6f, zShaft, 0f, (i < 0) ? (-0.6f) : 1.5f, zShaft + 0.25f, 5f, lobbyMat);
			HBox(b, r, (i < 0) ? (-1.5f) : 0.6f, zShaft, 5f, (i < 0) ? (-0.6f) : 1.5f, zShaft + 0.25f, num3, m);
		}
		HBox(b, r, -1.25f, num2 - 0.25f, 0f, 1.25f, num2, num3, m);
		for (int j = 0; j <= h.floors; j++)
		{
			float y = ((j == 0) ? 0f : h.FloorRel(j)) + 2.2f;
			float y2 = ((j < h.floors) ? h.FloorRel(j + 1) : num3);
			if (j == 0)
			{
				HBox(b, r, -0.6f, zShaft, y, 0.6f, zShaft + 0.25f, 5f, lobbyMat);
				HBox(b, r, -0.6f, zShaft, 5f, 0.6f, zShaft + 0.25f, y2, m);
			}
			else
			{
				HBox(b, r, -0.6f, zShaft, y, 0.6f, zShaft + 0.25f, y2, m);
			}
		}
		HBox(b, r, -1.5f, zShaft, num3, 1.5f, num2, num3 + 0.25f, m);
		HBox(b, r, -0.8f, zShaft - 0.04f, 2.8200002f, 0.8f, zShaft, 2.88f, m7, collide: false);
		for (int k = -1; k <= 1; k += 2)
		{
			HBox(b, r, (float)k * 0.8f - 0.025f, zShaft - 0.04f, 0.02f, (float)k * 0.8f + 0.025f, zShaft, 2.88f, m7, collide: false);
		}
		CitySegmentText.Build(b, m7, r.P(-1.32f, zShaft - 0.006f, 1f), r.right, Vector3.up, 0.5f, "L");
		for (int l = 1; l <= h.floors; l++)
		{
			float num4 = h.FloorRel(l);
			float num5 = num4 + 2.9f;
			float y3 = num4 + 3.5f - 0.3f;
			string text = (l + 1).ToString();
			HFloor(b, r, m4, 0f - num, zCorr, num, zShaft, num4 + 0.002f, 2f);
			HCol(r, 0f - num, 0f, num4 - 0.3f, num, zShaft, num4);
			HCol(r, 0f - num, zShaft, num4 - 0.3f, -1.5f, num2, num4);
			HCol(r, 1.5f, zShaft, num4 - 0.3f, num, num2, num4);
			HCeiling(b, r, m3, 0f - num, zCorr, num, zShaft, num5, 2f);
			HBox(b, r, 0f - num, zShaft, num4, -1.5f, zShaft + 0.15f, num5, m2);
			HBox(b, r, 1.5f, zShaft, num4, num, zShaft + 0.15f, num5, m2);
			HBox(b, r, 0f - num, zCorr, num4, 0f - num + 0.12f, zShaft, num5, m2);
			HBox(b, r, num - 0.12f, zCorr, num4, num, zShaft, num5, m2);
			float lx = 0f - num;
			for (int n = 0; n < h.rooms; n++)
			{
				float num6 = h.doorX[n] - 0.5f;
				float num7 = h.doorX[n] + 0.5f;
				HBox(b, r, lx, zCorr - 0.15f, num4, num6, zCorr, y3, m2);
				HBox(b, r, num6, zCorr - 0.15f, num4 + 2.2f, num7, zCorr, y3, m2);
				for (int num8 = -1; num8 <= 1; num8 += 2)
				{
					HBox(b, r, h.doorX[n] + (float)num8 * 0.53f - 0.03f, zCorr - 0.01f, num4, h.doorX[n] + (float)num8 * 0.53f + 0.03f, zCorr + 0.025f, num4 + 2.2f + 0.06f, m5, collide: false);
				}
				HBox(b, r, num6 - 0.06f, zCorr - 0.01f, num4 + 2.2f, num7 + 0.06f, zCorr + 0.025f, num4 + 2.2f + 0.06f, m5, collide: false);
				string text2 = HotelTower.RoomNumber(l - 1, n).ToString();
				float num9 = 0.11f;
				float num10 = CitySegmentText.Width(text2, num9);
				float num11 = num10 + 0.12f;
				float num12 = num7 + 0.16f + num11 * 0.5f;
				HBox(b, r, num12 - num11 * 0.5f, zCorr, num4 + 1.42f, num12 + num11 * 0.5f, zCorr + 0.02f, num4 + 1.42f + num9 + 0.1f, m6, collide: false);
				CitySegmentText.Build(b, m7, r.P(num12 + num10 * 0.5f, zCorr + 0.022f, num4 + 1.47f), -r.right, Vector3.up, num9, text2);
				lx = num7;
			}
			HBox(b, r, lx, zCorr - 0.15f, num4, num, zCorr, y3, m2);
			float num13 = 0.55f;
			float num14 = CitySegmentText.Width(text, num13);
			CitySegmentText.Build(b, m7, r.P(-1.65f - num14, zShaft - 0.006f, num4 + 1f), r.right, Vector3.up, num13, text);
			HBox(b, r, 0f - num + 0.4f, (zCorr + zShaft) * 0.5f - 0.09f, num5 - 0.03f, num - 0.4f, (zCorr + zShaft) * 0.5f + 0.09f, num5, m8, collide: false);
			HBox(b, r, 0f - num + 0.12f, zCorr, num4, num - 0.12f, zCorr + 0.015f, num4 + 0.09f, m6, collide: false);
			HBox(b, r, 0f - num + 0.12f, zShaft - 0.015f, num4, -1.5f, zShaft, num4 + 0.09f, m6, collide: false);
			HBox(b, r, 1.5f, zShaft - 0.015f, num4, num - 0.12f, zShaft, num4 + 0.09f, m6, collide: false);
		}
	}

	private void FinishHotel(Transform parent, Room r, Facility f, Color accentC)
	{
		HotelLayout hotel = r.hotel;
		if (hotel == null)
		{
			return;
		}
		int num = hotel.floors + 1;
		float[] array = new float[num];
		string[] array2 = new string[num];
		array[0] = r.y0 + 0.022f;
		array2[0] = "L";
		for (int i = 1; i <= hotel.floors; i++)
		{
			array[i] = r.y0 + hotel.FloorRel(i);
			array2[i] = (i + 1).ToString();
		}
		HRect(r, -1.5f, hotel.zShaft - 0.4f, 1.5f, r.D, out var x, out var z, out var x2, out var z2);
		Bounds shaftBounds = new Bounds(new Vector3(x, r.y0 - 0.5f, z), Vector3.zero);
		shaftBounds.Encapsulate(new Vector3(x2, r.y0 + hotel.FloorRel(hotel.floors) + 2.5f + 0.6f, z2));
		CityElevator elevator = BuildElevatorKit(parent, "Hotel Elevator", r.P(0f, hotel.zCar, 0f), Quaternion.LookRotation(r.fwd, Vector3.up), r.y0, array, array2, 0, (hotel.floors >= 5) ? 4.5f : 3f, shaftBounds);
		Material[] mats;
		Mesh sharedMesh = HotelDoorMesh(out mats);
		CitySlidingDoor[] array3 = new CitySlidingDoor[hotel.floors * hotel.rooms];
		for (int j = 1; j <= hotel.floors; j++)
		{
			float num2 = hotel.FloorRel(j);
			for (int k = 0; k < hotel.rooms; k++)
			{
				Vector3 position = r.P(hotel.doorX[k], hotel.zCorr - 0.075f, num2);
				GameObject gameObject = new GameObject($"Room {HotelTower.RoomNumber(j - 1, k)} Door");
				gameObject.transform.SetParent(parent, worldPositionStays: false);
				gameObject.transform.SetPositionAndRotation(position, Quaternion.LookRotation(r.fwd, Vector3.up));
				GameObject gameObject2 = new GameObject("Panel");
				gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
				gameObject2.AddComponent<MeshFilter>().sharedMesh = sharedMesh;
				gameObject2.AddComponent<MeshRenderer>().sharedMaterials = mats;
				BoxCollider boxCollider = gameObject2.AddComponent<BoxCollider>();
				boxCollider.center = new Vector3(0f, 1.1f, 0f);
				boxCollider.size = new Vector3(1f, 2.2f, 0.08f);
				CitySlidingDoor citySlidingDoor = gameObject.AddComponent<CitySlidingDoor>();
				citySlidingDoor.leftPanel = gameObject2.transform;
				citySlidingDoor.slideDistance = 1.04f;
				citySlidingDoor.triggerRadius = 1.7f;
				citySlidingDoor.speed = 1.8f;
				array3[(j - 1) * hotel.rooms + k] = citySlidingDoor;
			}
			HRect(r, (0f - r.W) * 0.5f, 0f, r.W * 0.5f, r.D, out var x3, out var z3, out var x4, out var z4);
			GameObject obj = new GameObject($"Interior (Hotel floor {j + 1})");
			obj.transform.SetParent(parent, worldPositionStays: false);
			CityInteriorVolume cityInteriorVolume = obj.AddComponent<CityInteriorVolume>();
			cityInteriorVolume.roomType = "Hotel Floor";
			cityInteriorVolume.bounds = new Bounds(new Vector3((x3 + x4) * 0.5f, r.y0 + num2 + 1.5f, (z3 + z4) * 0.5f), new Vector3(x4 - x3, 3.2f, z4 - z3));
			cityInteriorVolume.doorPosition = r.faceCenter + r.right * r.doorX + Vector3.up * r.y0;
			cityInteriorVolume.doorOutward = r.n;
		}
		CityPropLibrary props = Props;
		HotelTower hotelTower = parent.gameObject.AddComponent<HotelTower>();
		hotelTower.facilityId = f.id;
		hotelTower.hotelName = f.name;
		hotelTower.accent = accentC;
		hotelTower.origin = r.P(0f, 0f, 0f);
		hotelTower.right = r.right;
		hotelTower.fwd = r.fwd;
		hotelTower.roomW = r.W;
		hotelTower.depth = r.D;
		hotelTower.floors = hotel.floors;
		hotelTower.roomsPerFloor = hotel.rooms;
		hotelTower.slotX0 = hotel.slotX0;
		hotelTower.slotX1 = hotel.slotX1;
		hotelTower.doorX = hotel.doorX;
		hotelTower.roomBack = hotel.RoomBack;
		hotelTower.corridorFront = hotel.zCorr;
		hotelTower.corridorBack = hotel.zShaft;
		hotelTower.floorY = new float[hotel.floors];
		for (int l = 1; l <= hotel.floors; l++)
		{
			hotelTower.floorY[l - 1] = r.y0 + hotel.FloorRel(l);
		}
		hotelTower.corridorHeight = 2.9f;
		hotelTower.doors = array3;
		hotelTower.elevator = elevator;
		hotelTower.wood = IWood;
		hotelTower.floorMat = ((props != null && props.carpet != null) ? props.carpet : Mt(new Color(0.3f, 0.08f, 0.1f)));
		hotelTower.wallMat = Pbr(props?.plasterWhite, IWall);
		hotelTower.ceilingMat = Pbr(props?.ceilingPaint, ICeil);
		hotelTower.linen = LinenMat;
		hotelTower.fabric = ((props != null && props.upholstery != null) ? props.upholstery : Fabric(2));
		hotelTower.blanket = Fabric(1);
		hotelTower.curtain = ((props != null && props.curtain != null) ? props.curtain : Fabric(3));
		hotelTower.leather = ((props != null && props.leather != null) ? props.leather : IWood);
		hotelTower.rug = ((props != null && props.rug != null) ? props.rug : Fabric(4));
		hotelTower.dark = Mt(new Color(0.02f, 0.02f, 0.03f), 0.4f, 0.9f);
		hotelTower.screen = Gl(new Color(0.25f, 0.4f, 0.8f), 0.9f);
		hotelTower.lamp = Gl(new Color(1f, 0.72f, 0.35f), 3f);
		hotelTower.glow = Gl(new Color(0.3f, 1f, 0.55f));
		hotelTower.trim = Gl(accentC, 3f);
		f.number = hotel.floors * hotel.rooms;
	}

	private Mesh HotelDoorMesh(out Material[] mats)
	{
		if (_hotelDoorMesh != null)
		{
			mats = _hotelDoorMats;
			return _hotelDoorMesh;
		}
		CityMeshBuilder cityMeshBuilder = new CityMeshBuilder();
		Material material = ((Props != null && Props.lightWood != null) ? Props.lightWood : IWood);
		Material steelMat = SteelMat;
		cityMeshBuilder.AddBox(new Vector3(0f, 1.1f, 0f), new Vector3(0.99f, 2.19f, 0.05f), 0f, material, material, material, Vector2.one * 2f, Vector2.zero);
		for (int i = -1; i <= 1; i += 2)
		{
			cityMeshBuilder.AddBox(new Vector3(0.36f, 1.02f, (float)i * 0.04f), new Vector3(0.14f, 0.025f, 0.03f), steelMat);
			cityMeshBuilder.AddBox(new Vector3(0.36f, 1.22f, (float)i * 0.032f), new Vector3(0.06f, 0.1f, 0.014f), DarkMetal);
			cityMeshBuilder.AddBox(new Vector3(0.36f, 1.255f, (float)i * 0.04f), new Vector3(0.03f, 0.012f, 0.004f), Gl(new Color(1f, 0.25f, 0.2f), 3f));
		}
		_hotelDoorMesh = cityMeshBuilder.ToMesh("HotelRoomDoor", out _hotelDoorMats);
		if (!saveGeneratedObjects)
		{
			_hotelDoorMesh.hideFlags = HideFlags.DontSave;
		}
		_generatedAssets.Add(_hotelDoorMesh);
		mats = _hotelDoorMats;
		return _hotelDoorMesh;
	}

	private void AddHotelColliders(GameObject go, List<Tier> tiers, Vector3 pivot, Room r)
	{
		HotelLayout hotel = r.hotel;
		List<Tier> list = new List<Tier>(tiers);
		Tier tier = list[0];
		list.RemoveAt(0);
		AddColliders(go, list, pivot);
		float num = Mathf.Min(tier.y1, r.y0 + hotel.topRel);
		float num2 = tier.c.x - tier.size.x * 0.5f;
		float num3 = tier.c.x + tier.size.x * 0.5f;
		float num4 = tier.c.y - tier.size.y * 0.5f;
		float num5 = tier.c.y + tier.size.y * 0.5f;
		HRect(r, (0f - r.W) * 0.5f, 0f, r.W * 0.5f, r.D, out var x, out var z, out var x2, out var z2);
		x = Mathf.Max(x, num2);
		x2 = Mathf.Min(x2, num3);
		z = Mathf.Max(z, num4);
		z2 = Mathf.Min(z2, num5);
		Box(num2, num4, tier.y0, x, num5, num);
		Box(x2, num4, tier.y0, num3, num5, num);
		Box(x, num4, tier.y0, x2, z, num);
		Box(x, z2, tier.y0, x2, num5, num);
		Box(num2, num4, num, num3, num5, tier.y1);
		void Box(float num7, float num9, float y0, float num6, float num8, float y1)
		{
			if (!(num6 - num7 < 0.01f) && !(num8 - num9 < 0.01f) && !(y1 - y0 < 0.01f))
			{
				BoxCollider boxCollider = go.AddComponent<BoxCollider>();
				boxCollider.center = new Vector3((num7 + num6) * 0.5f, (y0 + y1) * 0.5f, (num9 + num8) * 0.5f) - pivot;
				boxCollider.size = new Vector3(num6 - num7, y1 - y0, num8 - num9);
			}
		}
	}

	private Room PlanHscLobby(Tier podium, Vector2 toward)
	{
		Vector2 c = podium.c;
		Vector3 vector = new Vector3(toward.x - c.x, 0f, toward.y - c.y);
		if (vector.sqrMagnitude < 1f)
		{
			vector = new Vector3(0f - c.x, 0f, 0f - c.y);
		}
		int num = 0;
		float num2 = float.MinValue;
		for (int i = 0; i < 4; i++)
		{
			float num3 = Vector3.Dot(Normals[i], vector.normalized);
			if (num3 > num2)
			{
				num2 = num3;
				num = i;
			}
		}
		Room room = new Room
		{
			kind = RoomKind.Hsc,
			dir = num
		};
		Face(podium, num, out room.faceCenter, out room.n, out room.right, out room.faceWidth);
		room.fwd = -room.n;
		room.depth = ((num % 2 == 0) ? podium.size.y : podium.size.x);
		room.y0 = podium.y0;
		room.yC = podium.y0 + Mathf.Clamp(podium.y1 - podium.y0 - 7f, 5f, 8f);
		float num4 = Mathf.Min(room.faceWidth - 0.6f, 30f);
		float num5 = Mathf.Min(room.depth - 0.6f, 20f);
		room.x0 = (0f - num4) * 0.5f;
		room.x1 = num4 * 0.5f;
		room.z1 = 0.3f + num5;
		room.doorX = 0f;
		room.doorW = 3.3f;
		room.doorH = 3.4f;
		return room;
	}

	private void FurnishHsc(CityMeshBuilder b, Room r)
	{
		float w = r.W;
		float d = r.D;
		float num = r.yC - r.y0;
		Material material = Gl(HscCyan, 5f);
		Material material2 = Gl(new Color(0.85f, 0.93f, 1f), 3f);
		Material m = Mt(new Color(0.05f, 0.06f, 0.08f), 0.6f, 0.75f);
		Material m2 = Mt(new Color(0.8f, 0.83f, 0.86f), 0.1f, 0.65f);
		Material steelMat = SteelMat;
		RBox(b, r, 0f, d - 0.05f, 0f, w - 0.2f, num - 0.05f, 0.06f, m2, collide: false);
		for (int i = -1; i <= 1; i += 2)
		{
			RBox(b, r, (float)i * (w * 0.5f - 0.05f), d * 0.5f, 0f, 0.06f, num - 0.05f, d - 0.2f, m2, collide: false);
			RBox(b, r, (float)i * (w * 0.5f - 0.1f), d * 0.5f, 0.08f, 0.03f, 0.04f, d - 0.3f, material, collide: false);
		}
		RBox(b, r, 0f, d - 0.1f, 0.08f, w - 0.4f, 0.04f, 0.03f, material, collide: false);
		float num2 = d * 0.6f;
		float num3 = Mathf.Min(9f, w * 0.4f);
		RBox(b, r, 0f, (num2 - 0.6f) * 0.5f, 0f, 0.14f, 0.016f, num2 - 0.8f, material, collide: false);
		RBox(b, r, 0f, num2, 0f, num3, 1.08f, 0.9f, m);
		RBox(b, r, 0f, num2 - 0.05f, 1.08f, num3 + 0.2f, 0.06f, 1.15f, m2, collide: false);
		RBox(b, r, 0f, num2 - 0.47f, 0.55f, num3 - 0.4f, 0.05f, 0.02f, material, collide: false);
		RBox(b, r, 0f, num2 - 0.47f, 0.12f, num3 - 0.4f, 0.03f, 0.02f, material, collide: false);
		for (int j = -1; j <= 1; j += 2)
		{
			RBox(b, r, (float)j * (num3 * 0.5f - 0.45f), num2 + 1.25f, 0f, 0.9f, 1.08f, 1.6f, m);
			RBox(b, r, (float)j * (num3 * 0.5f - 0.45f), num2 + 1.25f, 1.08f, 1f, 0.05f, 1.7f, m2, collide: false);
			RBox(b, r, (float)j * 1.4f, num2 + 0.12f, 1.14f, 0.7f, 0.42f, 0.05f, m, collide: false);
			RBox(b, r, (float)j * 1.4f, num2 + 0.15f, 1.18f, 0.64f, 0.34f, 0.01f, Gl(HscCyan, 1.4f), collide: false);
		}
		float num4 = Mathf.Min(2.4f, num * 0.3f);
		HscLetters(b, material, r.P(0f, d - 0.14f, num - num4 * 0.5f - 0.9f), r.n, r.right, num4, 0.14f);
		for (int k = -1; k <= 1; k += 2)
		{
			float num5 = (float)k * Mathf.Min(w * 0.5f - 2.4f, num3 * 0.5f + 4f);
			RBox(b, r, num5, d - 0.12f, 0f, 1.9f, 2.8f, 0.08f, steelMat, collide: false);
			RBox(b, r, num5, d - 0.15f, 0f, 0.02f, 2.8f, 0.04f, m, collide: false);
			RBox(b, r, num5, d - 0.13f, 2.8f, 2.3f, 0.12f, 0.1f, material, collide: false);
			for (int l = -1; l <= 1; l += 2)
			{
				RBox(b, r, num5 + (float)l * 1.05f, d - 0.13f, 0f, 0.12f, 2.8f, 0.1f, m, collide: false);
			}
			RBox(b, r, num5 + (float)k * 1.5f, d - 0.13f, 1.3f, 0.18f, 0.3f, 0.05f, Gl(new Color(1f, 0.25f, 0.2f)), collide: false);
			for (int n = 0; n < 3; n++)
			{
				RBox(b, r, num5 - 1.2f + (float)n * 1.2f, d - 2.6f, 0f, 0.2f, 1f, 1f, steelMat);
			}
			RBox(b, r, num5, d - 2.6f, 1f, 2.6f, 0.03f, 0.04f, material, collide: false);
		}
		for (int num6 = -1; num6 <= 1; num6 += 2)
		{
			float[] array = new float[2]
			{
				d * 0.24f,
				d * 0.7f
			};
			foreach (float num8 in array)
			{
				RBox(b, r, (float)num6 * w * 0.32f, num8, 0f, 0.9f, num, 0.9f, m2);
				RBox(b, r, (float)num6 * w * 0.32f, num8 - 0.46f, 0f, 0.1f, num, 0.02f, material, collide: false);
			}
			RBox(b, r, (float)num6 * w * 0.32f, d * 0.47f, 0f, 0.7f, 0.42f, 3.6f, m);
			RBox(b, r, (float)num6 * w * 0.32f, d * 0.47f, 0.42f, 0.6f, 0.06f, 3.4f, Fabric(3));
			RBox(b, r, (float)num6 * (w * 0.5f - 1.1f), 1.2f, 0f, 1.2f, 0.9f, 1.2f, m);
			RBox(b, r, (float)num6 * (w * 0.5f - 1.1f), 1.2f, 0.9f, 1f, 0.05f, 1f, Mt(new Color(0.08f, 0.25f, 0.1f), 0f, 0.2f), collide: false);
		}
		for (int num9 = 0; num9 < 4; num9++)
		{
			RBox(b, r, 0f, d * ((float)num9 + 0.5f) / 4f, num - 0.06f, w - 2.4f, 0.04f, 0.35f, material2, collide: false);
		}
		RBox(b, r, 0f, num2 - 0.2f, num - 0.1f, num3 + 1.6f, 0.05f, 0.12f, material, collide: false);
		RBox(b, r, 0f, num2 + 2.2f, num - 0.1f, num3 + 1.6f, 0.05f, 0.12f, material, collide: false);
		RLight(r, 0f, d * 0.3f, num - 0.6f, new Color(0.85f, 0.92f, 1f), 2.4f, Mathf.Max(w, d) * 0.7f);
		RLight(r, 0f, num2 + 0.4f, 3.4f, HscCyan, 1.6f, 8f);
		for (int num10 = -1; num10 <= 1; num10 += 2)
		{
			RLight(r, (float)num10 * w * 0.3f, d * 0.55f, num - 0.8f, new Color(0.9f, 0.95f, 1f), 1.4f, 11f);
		}
		Vector3 vector = r.faceCenter + r.right * r.doorX + Vector3.up * r.y0;
		float num11 = r.doorW + 5f;
		b.AddBox(vector + r.n * 1.7f + Vector3.up * (r.doorH + 0.65f), AxisSize(r.right, r.n, num11, 0.3f, 3.4f), DarkMetal);
		b.AddBox(vector + r.n * 3.42f + Vector3.up * (r.doorH + 0.65f), AxisSize(r.right, r.n, num11, 0.1f, 0.06f), material);
		b.AddBox(vector + r.n * 1.7f + Vector3.up * (r.doorH + 0.49f), AxisSize(r.right, r.n, num11 - 0.4f, 0.02f, 3f), material2);
		AddPointLight(vector + r.n * 1.6f + Vector3.up * r.doorH, new Color(0.8f, 0.95f, 1f), 4f, 10f, "HSC Canopy Light", 10f);
		r.spots.Add(("clerk", r.P(0f, num2 + 1.15f, 0f), FacingDoor(r)));
		r.spots.Add(("backwall", r.P(0f, d - 0.12f, 0f), FacingDoor(r)));
		r.spots.Add(("board", r.P(w * 0.5f - 0.12f, d * 0.47f, 0f), Quaternion.LookRotation(-r.right, Vector3.up)));
	}

	private void FinishHsc(GameObject tower, Room r, Vector2 c, float top)
	{
		Vector3 door = r.faceCenter + r.right * r.doorX + Vector3.up * r.y0;
		HscHeadquarters.Furnish(tower.transform, new Vector3(c.x, 0.2f, c.y), top, door, r.n, r.right, r.W, r.D, r.yC - r.y0, Spot("clerk"), Spot("backwall"), Spot("board"));
		Vector3 Spot(string what)
		{
			foreach (var spot in r.spots)
			{
				if (spot.what == what)
				{
					return spot.pos;
				}
			}
			return r.P(0f, r.D * 0.5f, 0f);
		}
	}

	private static void HscLetters(CityMeshBuilder b, Material m, Vector3 center, Vector3 n, Vector3 right, float height, float depth)
	{
		float num = height * 0.68f;
		float num2 = height * 0.24f;
		float num3 = num * 0.24f;
		float num4 = num3 / height;
		float num5 = num3 / num;
		float num6 = num * 3f + num2 * 2f;
		Vector4[][] array = new Vector4[3][]
		{
			new Vector4[3]
			{
				new Vector4(0f, 0f, num5, 1f),
				new Vector4(1f - num5, 0f, 1f, 1f),
				new Vector4(num5, 0.5f - num4 * 0.5f, 1f - num5, 0.5f + num4 * 0.5f)
			},
			new Vector4[5]
			{
				new Vector4(0f, 1f - num4, 1f, 1f),
				new Vector4(0f, 0.5f, num5, 1f - num4),
				new Vector4(0f, 0.5f - num4 * 0.5f, 1f, 0.5f + num4 * 0.5f),
				new Vector4(1f - num5, num4, 1f, 0.5f),
				new Vector4(0f, 0f, 1f, num4)
			},
			new Vector4[3]
			{
				new Vector4(0f, 1f - num4, 1f, 1f),
				new Vector4(0f, num4, num5, 1f - num4),
				new Vector4(0f, 0f, 1f, num4)
			}
		};
		Vector3 vector = center - right * (num6 * 0.5f) - Vector3.up * (height * 0.5f) + n * (depth * 0.5f);
		for (int i = 0; i < array.Length; i++)
		{
			float num7 = (float)i * (num + num2);
			Vector4[] array2 = array[i];
			for (int j = 0; j < array2.Length; j++)
			{
				Vector4 vector2 = array2[j];
				float num8 = num7 + vector2.x * num;
				float num9 = num7 + vector2.z * num;
				float num10 = vector2.y * height;
				float num11 = vector2.w * height;
				Vector3 center2 = vector + right * ((num8 + num9) * 0.5f) + Vector3.up * ((num10 + num11) * 0.5f);
				b.AddBox(center2, AxisSize(right, n, num9 - num8, num11 - num10, depth), m);
			}
		}
	}

	private Tier HscCrown(CityMeshBuilder b, List<Tier> tiers, Vector2 c, float baseY, float H, Material facade, Vector2 uvOff, Material neon)
	{
		Tier tier = tiers[tiers.Count - 1];
		b.AddBox(new Vector3(c.x, tier.y1 + 0.6f, c.y), new Vector3(tier.size.x - 1.2f, 1f, tier.size.y - 1.2f), _lib.lampCool);
		b.AddBox(new Vector3(c.x, tier.y1 + 2.4f, c.y), new Vector3(tier.size.x + 0.6f, 2.6f, tier.size.y + 0.6f), DarkMetal);
		float num = Mathf.Max(40f, H * 0.35f);
		Vector2 size = Vector2.Max(new Vector2(SnapDown(tier.size.x * 0.86f), SnapDown(tier.size.y * 0.86f)), new Vector2(10.5f, 10.5f));
		Tier tier2 = new Tier
		{
			c = c,
			size = size,
			y0 = tier.y1 + 3.7f,
			y1 = tier.y1 + 3.7f + num
		};
		tiers.Add(tier2);
		AddTier(b, tier2, facade, uvOff, baseY, parapet: false);
		if (Realistic)
		{
			GlassFins(b, tier2, tier2.y0);
		}
		else
		{
			CornerStrips(b, tier2, neon);
		}
		Material m = Gl(HscCyan, 6f);
		NeonBand(b, tier2, tier2.y1 - 0.6f, m);
		NeonBand(b, tier2, tier2.y0 + 0.6f, m);
		for (int i = 0; i < 4; i++)
		{
			Face(tier2, i, out var center, out var normal, out var right, out var width);
			float num2 = Mathf.Min(width * 0.3f, num * 0.3f, 16f);
			Vector3 vector = center + Vector3.up * (tier2.y1 - num2 * 0.5f - 4f);
			b.AddBox(vector + normal * 0.1f, AxisSize(right, normal, Mathf.Min(num2 * 2.75f, width - 1f), num2 * 1.3f, 0.2f), DarkMetal);
			HscLetters(b, m, vector + normal * 0.2f, normal, right, num2, 0.5f);
			AddPointLight(vector + normal * 6f, HscCyan, 10f, num2 * 3f, "HSC Crown Light", 10f);
		}
		return tier2;
	}

	private Vector2 HscLookToward()
	{
		if (_spawnBlock.x < 0)
		{
			return Vector2.zero;
		}
		return new Vector2((RoadX(_spawnBlock.x) + RoadX(_spawnBlock.x + 1)) * 0.5f, (RoadZ(_spawnBlock.y) + RoadZ(_spawnBlock.y + 1)) * 0.5f);
	}

	private float SR()
	{
		return (float)_srng.NextDouble();
	}

	private float SR(float a, float b)
	{
		return a + (b - a) * (float)_srng.NextDouble();
	}

	private bool NearSpawn(Vector3 p, float r)
	{
		float num = p.x - _spawnCenter.x;
		float num2 = p.z - _spawnCenter.z;
		return num * num + num2 * num2 < r * r;
	}

	private static bool IsStaffed(RoomKind k)
	{
		if (k != RoomKind.GunShop && k != RoomKind.Store && k != RoomKind.Pharmacy)
		{
			return k == RoomKind.Clinic;
		}
		return true;
	}

	private static ShopKind StaffedKind(RoomKind k)
	{
		return k switch
		{
			RoomKind.GunShop => ShopKind.Guns, 
			RoomKind.Store => ShopKind.General, 
			RoomKind.Pharmacy => ShopKind.Pharmacy, 
			_ => ShopKind.Clinic, 
		};
	}

	private float IR()
	{
		return (float)_irng.NextDouble();
	}

	private float IR(float a, float b)
	{
		return a + (b - a) * (float)_irng.NextDouble();
	}

	private T IPick<T>(T[] a)
	{
		return a[_irng.Next(a.Length)];
	}

	private Material Fabric(int i)
	{
		if (_lib.fabrics == null || _lib.fabrics.Length == 0)
		{
			return _lib.vehicleBodies[i % _lib.vehicleBodies.Length];
		}
		return _lib.fabrics[i % _lib.fabrics.Length];
	}

	private static Vector3 AxisSize(Vector3 a, Vector3 b, float sa, float sy, float sb)
	{
		return new Vector3(Mathf.Abs(a.x) * sa + Mathf.Abs(b.x) * sb, sy, Mathf.Abs(a.z) * sa + Mathf.Abs(b.z) * sb);
	}

	private void ResetInteriors()
	{
		_irng = new System.Random(seed * 7919 + 17);
		_srng = new System.Random(seed * 13 + 7);
		_propRoot = null;
		_acCount = 0;
		_spawnCenter = Vector3.zero;
		_doorways.Clear();
		_interiorBlocks.Clear();
		_serviceBlocks.Clear();
		Array.Clear(_serviceMade, 0, _serviceMade.Length);
		_curbObstacles.Clear();
		_driveways.Clear();
		_groundHoles.Clear();
		_blockHole = null;
		_spawnBlock = new Vector2Int(-1, -1);
		_spawnBlockMissed = false;
		_shopIndex = 0;
		_blockShopKind.Clear();
		_facilityBlocks.Clear();
		for (int i = 0; i < _staffedCount.Length; i++)
		{
			_staffedCount[i] = 0;
		}
		_shopSignDir = -1;
		_doorMesh = null;
		SpawnPoint = null;
	}

	private void ChooseInteriorBlocks(List<Vector2Int> coreByDistance, HashSet<Vector2Int> mega, HashSet<Vector2Int> plaza)
	{
		List<Vector2Int> list = new List<Vector2Int>();
		foreach (Vector2Int item in coreByDistance)
		{
			if (!mega.Contains(item) && !plaza.Contains(item))
			{
				list.Add(item);
			}
		}
		if (list.Count == 0)
		{
			return;
		}
		_spawnBlock = list[0];
		_spawnCenter = new Vector3((RoadX(_spawnBlock.x) + RoadX(_spawnBlock.x + 1)) * 0.5f, 0f, (RoadZ(_spawnBlock.y) + RoadZ(_spawnBlock.y + 1)) * 0.5f);
		_interiorBlocks.Add(_spawnBlock);
		ChooseFacilityBlocks(list);
		list.RemoveAll((Vector2Int id) => _facilityBlocks.ContainsKey(id));
		int a = Mathf.Max(1, Mathf.CeilToInt((float)list.Count * 0.6f));
		List<Vector2Int> list2 = list.GetRange(1, Mathf.Min(a, list.Count) - 1);
		list2.Sort((Vector2Int vector2Int, Vector2Int b) => Hash01(vector2Int * 7 + new Vector2Int(3, 11)).CompareTo(Hash01(b * 7 + new Vector2Int(3, 11))));
		if (_zones != null)
		{
			List<Vector2Int> open = list2.FindAll((Vector2Int id) => ZoneOfBlock(id.x, id.y) == ZoneId.Downtown || ZoneOfBlock(id.x, id.y) == ZoneId.Subs);
			List<Vector2Int> list3 = list2.FindAll((Vector2Int id) => !open.Contains(id));
			int num = Mathf.Min(list3.Count, Mathf.Max(0, interiorCount / 4));
			list2 = new List<Vector2Int>(open);
			list2.InsertRange(Mathf.Min(list2.Count, interiorCount - num), list3);
		}
		int num2 = 0;
		for (int num3 = 0; num3 < list2.Count; num3++)
		{
			if (_interiorBlocks.Count >= interiorCount + 1 + _facilityBlocks.Count)
			{
				break;
			}
			_interiorBlocks.Add(list2[num3]);
			_blockShopKind[list2[num3]] = ShopKinds[num2++ % ShopKinds.Length];
		}
		ChooseServiceBlocks(list);
	}

	private void BeginBlock(Vector2Int id)
	{
		_currentBlock = id;
		_blockHole = null;
		_blockHasInterior = false;
		_shopSignDir = -1;
	}

	private void EndBlock(Vector2Int id)
	{
		if (id == _spawnBlock && SpawnPoint == null)
		{
			_spawnBlockMissed = true;
		}
	}

	private Room PlanRoom(Tier t, bool[] street)
	{
		if (!_interiorBlocks.Contains(_currentBlock) || _blockHasInterior)
		{
			return null;
		}
		if (t.round || t.y1 - t.y0 < 9f || t.size.x < 9f || t.size.y < 9f)
		{
			return null;
		}
		if (_facilityBlocks.TryGetValue(_currentBlock, out var value))
		{
			return PlanFacility(t, street, value);
		}
		bool flag = SpawnPoint == null && (_currentBlock == _spawnBlock || _spawnBlockMissed);
		if (!flag && _serviceBlocks.TryGetValue(_currentBlock, out var value2))
		{
			return PlanService(t, street, value2);
		}
		int num = -1;
		float num2 = 0f;
		for (int i = 0; i < 4; i++)
		{
			if (street[i])
			{
				float num3 = ((i % 2 == 0) ? t.size.x : t.size.y);
				if (num3 > num2 + 0.01f)
				{
					num = i;
					num2 = num3;
				}
			}
		}
		if (num < 0 || num2 < (flag ? 9.5f : 8f))
		{
			return null;
		}
		RoomKind value3;
		Room room = new Room
		{
			kind = ((!flag) ? (_blockShopKind.TryGetValue(_currentBlock, out value3) ? value3 : ShopKinds[_shopIndex % ShopKinds.Length]) : RoomKind.Hideout),
			dir = num
		};
		Face(t, num, out room.faceCenter, out room.n, out room.right, out room.faceWidth);
		room.fwd = -room.n;
		room.depth = ((num % 2 == 0) ? t.size.y : t.size.x);
		if (room.depth < 9f)
		{
			return null;
		}
		room.y0 = t.y0;
		room.yC = t.y0 + 5f;
		float num4 = room.faceWidth - 0.6f;
		float num5 = Mathf.Min(num4, flag ? 13f : 17f);
		float num6 = Mathf.Min(room.depth - 0.6f, flag ? 11f : 14f);
		room.x0 = (0f - room.faceWidth) * 0.5f + 0.3f + IR(0f, num4 - num5);
		room.x1 = room.x0 + num5;
		room.z1 = 0.3f + num6;
		room.doorX = room.Cx;
		if (!flag)
		{
			_shopIndex++;
		}
		if (IsStaffed(room.kind))
		{
			int num7 = (int)StaffedKind(room.kind);
			room.shopNumber = _staffedCount[num7]++ + seed % 5;
			_shopSignDir = num;
		}
		_blockHasInterior = true;
		return room;
	}

	private void BuildShell(CityMeshBuilder b, Tier t, Material facade, Vector2 uvOff, float baseY, Room r)
	{
		Tier t2 = t;
		t2.y0 = r.yC;
		AddTier(b, t2, facade, uvOff, baseY, parapet: true);
		float num = t.c.x - t.size.x * 0.5f;
		float num2 = t.c.x + t.size.x * 0.5f;
		float num3 = t.c.y - t.size.y * 0.5f;
		float num4 = t.c.y + t.size.y * 0.5f;
		if (r.kind == RoomKind.Garage || r.kind == RoomKind.House)
		{
			GarageFloor(b, r, num + 0.3f, num3 + 0.3f, num2 - 0.3f, num4 - 0.3f);
		}
		else
		{
			FloorQuad(b, ((r.kind == RoomKind.Dealership || r.kind == RoomKind.Hsc) && Props != null && Props.tilesTerrazzo != null) ? Props.tilesTerrazzo : IFloor, num + 0.3f, num3 + 0.3f, num2 - 0.3f, num4 - 0.3f, r.y0 + 0.01f, 4f);
		}
		float y = r.yC - 0.005f;
		b.AddQuad(ICeil, new Vector3(num, y, num3), new Vector3(num, y, num4), new Vector3(num2, y, num4), new Vector3(num2, y, num3), new Vector2(num, num3) / 4f, new Vector2(num, num4) / 4f, new Vector2(num2, num4) / 4f, new Vector2(num2, num3) / 4f);
		float[] array = new float[4]
		{
			0f,
			t.size.x,
			t.size.x + t.size.y,
			2f * t.size.x + t.size.y
		};
		for (int i = 0; i < 4; i++)
		{
			Face(t, i, out var center, out var normal, out var right, out var width);
			ShellWall(b, r, center, normal, right, width, array[i], i == r.dir, facade, uvOff, baseY);
		}
		float num5 = (0f - r.faceWidth) * 0.5f + 0.3f;
		float num6 = r.faceWidth * 0.5f - 0.3f;
		bool num7 = r.z1 < r.depth - 0.3f - 0.05f;
		float to = (num7 ? (r.z1 + 0.2f) : r.z1);
		if (r.x0 > num5 + 0.05f)
		{
			Partition(b, r, r.x0 - 0.1f, 0.3f, to, alongDepth: true);
		}
		if (r.x1 < num6 - 0.05f)
		{
			Partition(b, r, r.x1 + 0.1f, 0.3f, to, alongDepth: true);
		}
		if (num7)
		{
			Partition(b, r, r.z1 + 0.1f, r.x0 - 0.2f, r.x1 + 0.2f, alongDepth: false);
		}
	}

	private void ShellWall(CityMeshBuilder b, Room r, Vector3 fc, Vector3 n, Vector3 right, float w, float uStart, bool door, Material facade, Vector2 uvOff, float baseY)
	{
		float y = r.y0;
		float yC = r.yC;
		float doorW = r.doorW;
		float doorH = r.doorH;
		List<Vector4> list = new List<Vector4>(6);
		List<Vector4> list2 = new List<Vector4>(2);
		if (!door)
		{
			list.Add(new Vector4((0f - w) * 0.5f, w * 0.5f, y, yC));
		}
		else
		{
			List<Vector4> list3 = new List<Vector4>
			{
				new Vector4(r.doorX - doorW * 0.5f, r.doorX + doorW * 0.5f, y, y + doorH)
			};
			if (r.door2W > 0.01f)
			{
				list3.Add(new Vector4(r.door2X - r.door2W * 0.5f, r.door2X + r.door2W * 0.5f, y, y + r.door2H));
				list3.Sort((Vector4 p, Vector4 q) => p.x.CompareTo(q.x));
			}
			if (r.kind == RoomKind.Dealership || r.kind == RoomKind.Hsc)
			{
				float z = y + 0.45f;
				float w2 = ((r.kind == RoomKind.Hsc) ? (yC - 0.9f) : (y + 3.7f));
				float num = r.x0 + 0.45f;
				float num2 = r.doorX - doorW * 0.5f - 0.6f;
				float num3 = r.doorX + doorW * 0.5f + 0.6f;
				float num4 = r.x1 - 0.45f;
				if (num2 - num > 1.2f)
				{
					list2.Add(new Vector4(num, num2, z, w2));
				}
				if (num4 - num3 > 1.2f)
				{
					list2.Add(new Vector4(num3, num4, z, w2));
				}
				list3.AddRange(list2);
				list3.Sort((Vector4 p, Vector4 q) => p.x.CompareTo(q.x));
			}
			float x = (0f - w) * 0.5f;
			foreach (Vector4 item in list3)
			{
				list.Add(new Vector4(x, item.x, y, yC));
				if (item.z > y + 0.01f)
				{
					list.Add(new Vector4(item.x, item.y, y, item.z));
				}
				list.Add(new Vector4(item.x, item.y, item.w, yC));
				x = item.y;
			}
			list.Add(new Vector4(x, w * 0.5f, y, yC));
		}
		foreach (Vector4 item2 in list)
		{
			if (!(item2.y - item2.x < 0.01f))
			{
				float num5 = item2.y - item2.x;
				float num6 = item2.w - item2.z;
				float num7 = (item2.x + item2.y) * 0.5f;
				float num8 = (item2.z + item2.w) * 0.5f;
				AddPanel(b, facade, fc + right * num7 + Vector3.up * num8, n, num5, num6, new Vector2(U(item2.x), V(item2.z)), new Vector2(U(item2.y), V(item2.w)));
				float num9 = Mathf.Max(item2.x, (0f - w) * 0.5f + 0.3f);
				float num10 = Mathf.Min(item2.y, w * 0.5f - 0.3f);
				if (num10 - num9 > 0.01f)
				{
					AddPanel(b, IWall, fc - n * 0.3f + right * ((num9 + num10) * 0.5f) + Vector3.up * num8, -n, num10 - num9, num6, new Vector2(0f, (item2.z - y) / 5f), new Vector2((num10 - num9) / 4f, (item2.w - y) / 5f));
				}
				r.colliders.Add(new Bounds(fc - n * 0.15f + right * num7 + Vector3.up * num8, AxisSize(right, n, num5, num6, 0.3f)));
			}
		}
		if (!door)
		{
			return;
		}
		float yRotation = YRot(n);
		Vector3 vector = fc + right * r.doorX + Vector3.up * y;
		for (int num11 = -1; num11 <= 1; num11 += 2)
		{
			b.AddBox(vector + right * ((float)num11 * (doorW * 0.5f + 0.08f)) - n * 0.15f + Vector3.up * (doorH * 0.5f), new Vector3(0.16f, doorH, 0.42000002f), yRotation, DarkMetal, DarkMetal, null, Vector2.one, Vector2.zero);
		}
		b.AddBox(vector - n * 0.15f + Vector3.up * (doorH + 0.1f), new Vector3(doorW + 0.32f, 0.2f, 0.42000002f), yRotation, DarkMetal, DarkMetal, DarkMetal, Vector2.one, Vector2.zero);
		Material mat = ((r.kind == RoomKind.Hideout) ? _lib.neon[1 % _lib.neon.Length] : IPick(_lib.neon));
		b.AddBox(vector + n * 0.09f + Vector3.up * (doorH + 0.28f), new Vector3(doorW + 0.5f, 0.07f, 0.07f), mat, yRotation);
		for (int num12 = -1; num12 <= 1; num12 += 2)
		{
			b.AddBox(vector + n * 0.09f + right * ((float)num12 * (doorW * 0.5f + 0.25f)) + Vector3.up * ((doorH + 0.28f) * 0.5f), new Vector3(0.07f, doorH + 0.28f, 0.07f), mat, yRotation);
		}
		foreach (Vector4 item3 in list2)
		{
			ShowroomWindow(b, r, fc, n, right, item3);
		}
		if (r.kind == RoomKind.Hideout)
		{
			(Vector2, Vector2) tuple = GlyphRow(3, _irng);
			AddPanel(b, _lib.signs[1 % _lib.signs.Length], vector + n * 0.08f + Vector3.up * 3.7f + right * 0.6f, n, 0.9f, 0.3f, tuple.Item1, tuple.Item2);
		}
		float U(float s)
		{
			return uvOff.x + (uStart + s + w * 0.5f) / 28f;
		}
		float V(float num13)
		{
			return uvOff.y + (num13 - baseY) / 28f;
		}
	}

	private void Partition(CityMeshBuilder b, Room r, float at, float from, float to, bool alongDepth)
	{
		float num = r.yC - r.y0;
		float num2 = r.y0 + num * 0.5f;
		Vector3 center;
		Vector3 size;
		if (alongDepth)
		{
			center = r.faceCenter + r.right * at + r.fwd * ((from + to) * 0.5f) + Vector3.up * num2;
			size = new Vector3(0.2f, num, to - from);
		}
		else
		{
			center = r.faceCenter + r.right * ((from + to) * 0.5f) + r.fwd * at + Vector3.up * num2;
			size = new Vector3(to - from, num, 0.2f);
		}
		b.AddBox(center, size, YRot(r.fwd), IWall, null, null, new Vector2(4f, 5f), Vector2.zero);
		r.colliders.Add(new Bounds(center, AxisSize(r.right, r.fwd, size.x, size.y, size.z)));
	}

	private void RBox(CityMeshBuilder b, Room r, float lx, float lz, float y, float sx, float sy, float sz, Material m, bool collide = true)
	{
		Vector3 center = r.P(lx, lz, y + sy * 0.5f);
		b.AddBox(center, new Vector3(sx, sy, sz), m, YRot(r.fwd));
		if (collide)
		{
			r.colliders.Add(new Bounds(center, AxisSize(r.right, r.fwd, sx, sy, sz)));
		}
	}

	private static void RCollider(Room r, float lx, float lz, float y, float sx, float sy, float sz)
	{
		r.colliders.Add(new Bounds(r.P(lx, lz, y + sy * 0.5f), AxisSize(r.right, r.fwd, sx, sy, sz)));
	}

	private void RLight(Room r, float lx, float lz, float y, Color c, float intensity, float range)
	{
		AddPointLight(r.P(lx, lz, y), c, intensity * 2.4f, range * 1.15f, $"{r.kind} Light", 10f + IR());
	}

	private void CeilingNeon(CityMeshBuilder b, Room r, Material m)
	{
		float y = 4.88f;
		float w = r.W;
		float d = r.D;
		RBox(b, r, 0f, 0.08f, y, w - 0.2f, 0.05f, 0.05f, m, collide: false);
		RBox(b, r, 0f, d - 0.08f, y, w - 0.2f, 0.05f, 0.05f, m, collide: false);
		RBox(b, r, (0f - w) * 0.5f + 0.08f, d * 0.5f, y, 0.05f, 0.05f, d - 0.2f, m, collide: false);
		RBox(b, r, w * 0.5f - 0.08f, d * 0.5f, y, 0.05f, 0.05f, d - 0.2f, m, collide: false);
	}

	private void Poster(CityMeshBuilder b, Room r, float lx, float lz, float y, Vector3 facing, float w, float h)
	{
		(Vector2, Vector2) tuple = AdCell(_irng);
		AddPanel(b, IPick(_lib.billboards), r.P(lx, lz, y), facing, w, h, tuple.Item1, tuple.Item2);
	}

	private void FurnishRoom(CityMeshBuilder b, Room r)
	{
		RLight(r, 0f, r.D * 0.5f, 4.6f, new Color(0.85f, 0.8f, 1f), 2.2f, Mathf.Max(r.W, r.D) * 0.85f);
		switch (r.kind)
		{
		case RoomKind.Hideout:
			FurnishHideout(b, r);
			break;
		case RoomKind.NoodleBar:
			FurnishNoodleBar(b, r);
			break;
		case RoomKind.Arcade:
			FurnishArcade(b, r);
			break;
		case RoomKind.Clinic:
			FurnishClinic(b, r);
			break;
		case RoomKind.GunShop:
			FurnishGunShop(b, r);
			break;
		case RoomKind.Store:
			FurnishStore(b, r);
			break;
		case RoomKind.Pharmacy:
			FurnishPharmacy(b, r);
			break;
		case RoomKind.Dealership:
			FurnishDealership(b, r);
			break;
		case RoomKind.Garage:
			FurnishGarage(b, r);
			break;
		case RoomKind.Hsc:
			FurnishHsc(b, r);
			break;
		case RoomKind.Mechanic:
			FurnishMechanic(b, r);
			break;
		case RoomKind.Police:
		case RoomKind.Hospital:
		case RoomKind.Hotel:
		case RoomKind.Jail:
		case RoomKind.Casino:
		case RoomKind.House:
			FurnishFacility(b, r);
			break;
		default:
			FurnishClub(b, r);
			break;
		}
	}

	private void FurnishHideout(CityMeshBuilder b, Room r)
	{
		float w = r.W;
		float d = r.D;
		float num = 5f;
		Material m = _lib.neon[0];
		RBox(b, r, 0f, d * 0.47f, 0f, Mathf.Min(w - 4f, 4.5f), 0.02f, Mathf.Min(d - 4.5f, 3.5f), Fabric(2), collide: false);
		float lx = (0f - w) * 0.5f + 1.15f;
		float lz = d - 1.25f;
		RBox(b, r, lx, lz, 0f, 2.2f, 0.03f, 2.4f, m, collide: false);
		RBox(b, r, lx, lz, 0f, 2.1f, 0.4f, 2.3f, IWood);
		RBox(b, r, lx, lz, 0.4f, 2f, 0.22f, 2.2f, Fabric(0), collide: false);
		RBox(b, r, lx, d - 0.45f, 0.62f, 1.6f, 0.14f, 0.45f, ConcreteMat, collide: false);
		RBox(b, r, lx, d - 0.05f, 0.6f, 2.1f, 0.9f, 0.08f, IWood, collide: false);
		float num2 = w * 0.5f - 1.4f;
		float num3 = d - 0.55f;
		RBox(b, r, num2, num3, 0.72f, 2.4f, 0.06f, 0.9f, IWood, collide: false);
		RBox(b, r, num2 - 1.1f, num3, 0f, 0.08f, 0.72f, 0.8f, DarkMetal, collide: false);
		RBox(b, r, num2 + 1.1f, num3, 0f, 0.08f, 0.72f, 0.8f, DarkMetal, collide: false);
		RCollider(r, num2, num3, 0f, 2.4f, 0.8f, 0.9f);
		for (int i = -1; i <= 1; i++)
		{
			float num4 = 0.82f + ((i == 0) ? 0.06f : 0f);
			RBox(b, r, num2 + (float)i * 0.72f, num3 + 0.2f, num4, 0.68f, 0.44f, 0.04f, DarkMetal, collide: false);
			(Vector2, Vector2) tuple = AdCell(_irng);
			AddPanel(b, IPick(_lib.billboards), r.P(num2 + (float)i * 0.72f, num3 + 0.17f, num4 + 0.22f), -r.fwd, 0.62f, 0.38f, tuple.Item1, tuple.Item2);
		}
		RBox(b, r, num2, num3 - 0.3f, 0.78f, 0.5f, 0.02f, 0.18f, _lib.neon[1], collide: false);
		RBox(b, r, num2, num3 - 0.95f, 0f, 0.08f, 0.45f, 0.08f, DarkMetal, collide: false);
		RBox(b, r, num2, num3 - 0.95f, 0.45f, 0.55f, 0.08f, 0.55f, Fabric(3), collide: false);
		RBox(b, r, num2, num3 - 1.2f, 0.53f, 0.55f, 0.65f, 0.08f, Fabric(3), collide: false);
		RCollider(r, num2, num3 - 1f, 0f, 0.6f, 1.1f, 0.6f);
		float num5 = d * 0.45f;
		RBox(b, r, (0f - w) * 0.5f + 0.5f, num5, 0f, 0.95f, 0.42f, 2.4f, Fabric(1));
		RBox(b, r, (0f - w) * 0.5f + 0.14f, num5, 0.42f, 0.25f, 0.5f, 2.4f, Fabric(1), collide: false);
		RBox(b, r, (0f - w) * 0.5f + 0.5f, num5 - 1.28f, 0f, 0.95f, 0.62f, 0.16f, Fabric(1), collide: false);
		RBox(b, r, (0f - w) * 0.5f + 0.5f, num5 + 1.28f, 0f, 0.95f, 0.62f, 0.16f, Fabric(1), collide: false);
		RBox(b, r, (0f - w) * 0.5f + 1.7f, num5, 0f, 0.55f, 0.38f, 1.1f, IWood);
		Poster(b, r, (0f - w) * 0.5f + 0.02f, num5, 1.9f, r.right, 1.6f, 1f);
		RBox(b, r, w * 0.5f - 0.35f, 2.3f, 0f, 0.65f, 0.92f, 2.4f, DarkMetal);
		RBox(b, r, w * 0.5f - 0.35f, 2.3f, 0.92f, 0.7f, 0.04f, 2.45f, ConcreteMat, collide: false);
		RBox(b, r, w * 0.5f - 0.2f, 2.3f, 1.55f, 0.35f, 0.7f, 2.4f, IWood, collide: false);
		RBox(b, r, w * 0.5f - 0.4f, 2.3f, 1.53f, 0.04f, 0.03f, 2.35f, m, collide: false);
		RBox(b, r, w * 0.5f - 0.42f, 4f, 0f, 0.75f, 1.95f, 0.75f, _lib.vehicleBodies[1 % _lib.vehicleBodies.Length]);
		float num6 = Mathf.Max(5.4f, d * 0.66f);
		if (num6 + 0.8f < num3 - 1.4f)
		{
			RBox(b, r, w * 0.5f - 0.22f, num6, 0f, 0.4f, 2.1f, 1.6f, IWood);
			for (int j = 0; j < 6; j++)
			{
				RBox(b, r, w * 0.5f - 0.48f, num6 - 0.6f + (float)(j % 3) * 0.6f, 0.55f + (float)(j / 3) * 0.75f, 0.12f, 0.18f, 0.12f, IPick(_lib.neon), collide: false);
			}
		}
		Material m2 = _lib.signs[0];
		float num7 = Mathf.Min(w - 5f, 3.6f);
		if (num7 > 1.5f)
		{
			(Vector2, Vector2) tuple2 = GlyphRow(5, _irng);
			RBox(b, r, 0f, d - 0.06f, 2.35f, num7 + 0.3f, num7 / 5f + 0.3f, 0.06f, DarkMetal, collide: false);
			AddPanel(b, m2, r.P(0f, d - 0.1f, 2.5f + num7 / 10f), -r.fwd, num7, num7 / 5f, tuple2.Item1, tuple2.Item2);
		}
		float num8 = r.doorX - r.Cx;
		Material m3 = _lib.neon[1 % _lib.neon.Length];
		AddFrame(b, m3, r.P(num8, 0.04f, 1.62f), r.fwd, 2.65f, 3.3f, 0.06f);
		Poster(b, r, num8 - 2.6f, 0.02f, 2f, r.fwd, 1.1f, 1.5f);
		Poster(b, r, num8 + 2.6f, 0.02f, 2f, r.fwd, 1.1f, 1.5f);
		RBox(b, r, num8 - 2.6f, 0.25f, 0f, 1.4f, 0.8f, 0.4f, IWood);
		RBox(b, r, num8 - 2.9f, 0.25f, 0.8f, 0.12f, 0.35f, 0.12f, _lib.lampWarm, collide: false);
		RBox(b, r, num8 - 2.2f, 0.25f, 0.8f, 0.3f, 0.12f, 0.2f, IPick(_lib.neon), collide: false);
		RLight(r, num8, 1.3f, 2.8f, new Color(0.55f, 0.85f, 1f), 1.6f, 5f);
		RLight(r, num8 - 2.9f, 0.6f, 1.3f, new Color(1f, 0.7f, 0.45f), 0.8f, 3f);
		CeilingNeon(b, r, m);
		RBox(b, r, 0f, d * 0.5f, num - 0.08f, 1.2f, 0.06f, 1.2f, _lib.lampWarm, collide: false);
		RLight(r, 0f, d * 0.5f, num - 0.8f, new Color(1f, 0.72f, 0.5f), 4f, Mathf.Max(w, d) * 0.75f);
		RLight(r, num2, num3 - 0.6f, 1.4f, new Color(0.35f, 0.8f, 1f), 1.5f, 4f);
		RLight(r, 0f, d - 1f, 2.6f, SignColor(m2), 3f, 6f);
		RLight(r, lx, lz, 0.3f, SignColor(m), 1.5f, 3.5f);
	}

	private void FurnishNoodleBar(CityMeshBuilder b, Room r)
	{
		float w = r.W;
		float d = r.D;
		float num = 5f;
		Material m = IPick(_lib.neon);
		float num2 = d * 0.58f;
		float num3 = w - 3f;
		RBox(b, r, 0f, num2, 0f, num3, 1f, 0.7f, IWood);
		RBox(b, r, 0f, num2, 1f, num3 + 0.1f, 0.05f, 0.85f, DarkMetal, collide: false);
		RBox(b, r, 0f, num2 - 0.37f, 0.1f, num3, 0.05f, 0.03f, m, collide: false);
		for (float num4 = (0f - num3) * 0.5f + 0.5f; num4 <= num3 * 0.5f - 0.5f; num4 += 1.1f)
		{
			RBox(b, r, num4, num2 - 0.85f, 0f, 0.09f, 0.7f, 0.09f, DarkMetal, collide: false);
			RBox(b, r, num4, num2 - 0.85f, 0.7f, 0.45f, 0.07f, 0.45f, Fabric(0), collide: false);
			RCollider(r, num4, num2 - 0.85f, 0f, 0.45f, 0.78f, 0.45f);
		}
		RBox(b, r, 0f, d - 0.4f, 0f, w - 1f, 0.9f, 0.7f, DarkMetal);
		for (float num5 = (0f - w) * 0.5f + 1.2f; num5 < w * 0.5f - 1f; num5 += 1.3f)
		{
			b.AddPrism(r.P(num5, d - 0.4f, 0.9f), 0.25f, 0.35f, 10, DarkMetal, ConcreteMat, new Vector2(2f, 2f), Vector2.zero);
		}
		for (int i = -1; i <= 1; i++)
		{
			(Vector2, Vector2) tuple = GlyphColumn(4, _irng);
			AddPanel(b, IPick(_lib.signs), r.P((float)i * 2.2f, d - 0.03f, 2.7f), -r.fwd, 0.7f, 2.4f, tuple.Item1, tuple.Item2);
		}
		Material m2 = IPick(_lib.signs);
		(Vector2, Vector2) tuple2 = GlyphRow(6, _irng);
		RBox(b, r, 0f, num2 + 0.9f, num - 1.25f, 3.3f, 0.75f, 0.1f, DarkMetal, collide: false);
		AddPanel(b, m2, r.P(0f, num2 + 0.84f, num - 0.88f), -r.fwd, 3f, 0.5f, tuple2.Item1, tuple2.Item2);
		for (float num6 = (0f - num3) * 0.5f + 0.8f; num6 <= num3 * 0.5f - 0.6f; num6 += 1.8f)
		{
			RBox(b, r, num6, num2, num - 0.95f, 0.02f, 0.95f, 0.02f, DarkMetal, collide: false);
			RBox(b, r, num6, num2, num - 1.45f, 0.32f, 0.5f, 0.32f, _lib.lampWarm, collide: false);
		}
		for (int j = -1; j <= 1; j += 2)
		{
			float lx = (float)j * (w * 0.5f - 1.5f);
			RBox(b, r, lx, 2.1f, 0.72f, 0.9f, 0.05f, 0.9f, IWood, collide: false);
			RBox(b, r, lx, 2.1f, 0f, 0.1f, 0.72f, 0.1f, DarkMetal, collide: false);
			RCollider(r, lx, 2.1f, 0f, 0.9f, 0.77f, 0.9f);
			RBox(b, r, lx, 1.25f, 0f, 0.4f, 0.45f, 0.4f, Fabric(0));
			RBox(b, r, lx, 2.95f, 0f, 0.4f, 0.45f, 0.4f, Fabric(0));
		}
		Poster(b, r, (0f - w) * 0.5f + 0.02f, d * 0.3f, 2f, r.right, 1.2f, 1.2f);
		CeilingNeon(b, r, m);
		RLight(r, (0f - num3) * 0.25f, num2 - 0.5f, num - 1.6f, new Color(1f, 0.6f, 0.35f), 3f, 6f);
		RLight(r, num3 * 0.25f, num2 - 0.5f, num - 1.6f, new Color(1f, 0.6f, 0.35f), 3f, 6f);
		RLight(r, 0f, 2.2f, num - 1f, SignColor(m), 2.5f, 7f);
	}

	private void FurnishArcade(CityMeshBuilder b, Room r)
	{
		float w = r.W;
		float d = r.D;
		float num = 5f;
		Material m = IPick(_lib.neon);
		int num2 = Mathf.Max(1, Mathf.FloorToInt((d - 3.6f) / 1.05f));
		for (int i = -1; i <= 1; i += 2)
		{
			for (int j = 0; j < num2; j++)
			{
				Cabinet(b, r, (float)i * (w * 0.5f - 0.45f), 2.6f + (float)j * 1.05f, -i);
			}
		}
		if (w >= 9f)
		{
			for (float num3 = 4.6f; num3 < d - 2.4f; num3 += 1.05f)
			{
				Cabinet(b, r, -0.42f, num3, -1);
				Cabinet(b, r, 0.42f, num3, 1);
			}
		}
		float num4 = Mathf.Min(w - 3f, 5f);
		RBox(b, r, 0f, d - 0.5f, 0f, num4, 1f, 0.6f, DarkMetal);
		RBox(b, r, 0f, d - 0.5f, 1f, num4, 0.03f, 0.62f, _lib.darkGlass, collide: false);
		for (int k = 0; k < 8; k++)
		{
			RBox(b, r, (0f - num4) * 0.5f + 0.4f + (float)k * (num4 - 0.8f) / 7f, d - 0.12f, 1.3f + (float)(k % 2) * 0.5f, 0.3f, 0.3f, 0.2f, (k % 2 == 0) ? Fabric(k / 2) : IPick(_lib.neon), collide: false);
		}
		RBox(b, r, (0f - w) * 0.5f + 1.55f, d * 0.5f, 0f, 0.06f, 0.012f, d - 1.2f, m, collide: false);
		RBox(b, r, w * 0.5f - 1.55f, d * 0.5f, 0f, 0.06f, 0.012f, d - 1.2f, m, collide: false);
		for (float num5 = 1.5f; num5 < d; num5 += 2.5f)
		{
			RBox(b, r, 0f, num5, num - 0.1f, w - 0.4f, 0.05f, 0.05f, IPick(_lib.neon), collide: false);
		}
		RLight(r, 0f, d * 0.3f, num - 1f, new Color(1f, 0.2f, 0.8f), 3f, 8f);
		RLight(r, 0f, d * 0.75f, num - 1f, new Color(0.2f, 0.8f, 1f), 3f, 8f);
		RLight(r, 0f, d - 1.2f, 2f, new Color(0.6f, 0.3f, 1f), 2f, 5f);
	}

	private void Cabinet(CityMeshBuilder b, Room r, float lx, float lz, int face)
	{
		Vector3 vector = r.right * face;
		RBox(b, r, lx, lz, 0f, 0.8f, 1.85f, 0.85f, DarkMetal);
		(Vector2, Vector2) tuple = AdCell(_irng);
		AddPanel(b, IPick(_lib.billboards), r.P(lx, lz, 1.3f) + vector * 0.41f, vector, 0.66f, 0.5f, tuple.Item1, tuple.Item2);
		(Vector2, Vector2) tuple2 = GlyphRow(4, _irng);
		AddPanel(b, IPick(_lib.signs), r.P(lx, lz, 1.72f) + vector * 0.41f, vector, 0.72f, 0.2f, tuple2.Item1, tuple2.Item2);
		RBox(b, r, lx + (float)face * 0.5f, lz, 0.92f, 0.22f, 0.06f, 0.7f, IPick(_lib.neon), collide: false);
	}

	private void FurnishClinic(CityMeshBuilder b, Room r)
	{
		float w = r.W;
		float d = r.D;
		float num = 5f;
		Material material = _lib.neon[1 % _lib.neon.Length];
		Material material2 = _lib.holograms[0];
		float num2 = d * 0.62f;
		RBox(b, r, 0f, num2, 0f, 0.5f, 0.55f, 0.5f, DarkMetal, collide: false);
		RBox(b, r, 0f, num2, 0.55f, 0.85f, 0.14f, 2f, Fabric(3), collide: false);
		RBox(b, r, 0f, num2, 0.5f, 0.9f, 0.04f, 2.05f, material, collide: false);
		RCollider(r, 0f, num2, 0f, 0.85f, 0.7f, 2f);
		RBox(b, r, 0f, num2, num - 0.7f, 0.08f, 0.7f, 0.08f, DarkMetal, collide: false);
		RBox(b, r, 0f, num2, num - 0.85f, 1.1f, 0.12f, 1.1f, _lib.lampCool, collide: false);
		for (int i = -1; i <= 1; i += 2)
		{
			RBox(b, r, (float)i * 1f, num2 - 0.6f, 0f, 0.25f, 1.6f, 0.25f, DarkMetal);
			RBox(b, r, (float)i * 0.75f, num2 - 0.6f, 1.5f, 0.6f, 0.12f, 0.12f, DarkMetal, collide: false);
			RBox(b, r, (float)i * 0.5f, num2 - 0.6f, 1.35f, 0.08f, 0.2f, 0.08f, material, collide: false);
		}
		RBox(b, r, w * 0.5f - 0.4f, num2, 0f, 0.7f, 0.92f, 3f, DarkMetal);
		for (int j = 0; j < 9; j++)
		{
			RBox(b, r, w * 0.5f - 0.4f, num2 - 1.3f + (float)j * 0.32f, 0.92f, 0.07f, 0.22f, 0.07f, (j % 3 == 0) ? _lib.neon[4 % _lib.neon.Length] : material, collide: false);
		}
		Poster(b, r, (0f - w) * 0.5f + 0.02f, num2 - 1f, 1.8f, r.right, 1.4f, 0.9f);
		Poster(b, r, (0f - w) * 0.5f + 0.02f, num2 + 0.6f, 1.8f, r.right, 1.4f, 0.9f);
		float lx = (0f - w) * 0.5f + 1.6f;
		float lz = d - 1.4f;
		RBox(b, r, lx, lz, 0f, 1.2f, 0.12f, 1.2f, DarkMetal);
		b.AddPrism(r.P(lx, lz, 0.12f), 0.62f, 0.05f, 24, material, null, Vector2.one, Vector2.zero);
		b.AddPrism(r.P(lx, lz, 0.2f), 0.4f, 1.7f, 16, material2, null, new Vector2(0.5f, 1.7f), Vector2.zero);
		AddPanel(b, material2, r.P(w * 0.2f, d * 0.38f, 1.5f), -r.fwd, Mathf.Min(w * 0.45f, 4f), 3f, Vector2.zero, new Vector2(2f, 3f));
		for (int k = 0; k < 3; k++)
		{
			RBox(b, r, (0f - w) * 0.5f + 0.4f, 1.3f + (float)k * 0.7f, 0f, 0.55f, 0.45f, 0.55f, Fabric(1));
		}
		CeilingNeon(b, r, material);
		r.keeper = new Vector2(0f - Mathf.Min(1.9f, w * 0.22f), num2 - 1.3f);
		r.keeperFacing = -r.fwd;
		RLight(r, 0f, num2, num - 1.4f, new Color(0.85f, 0.95f, 1f), 5f, 6f);
		RLight(r, lx, lz, 1.2f, new Color(0.1f, 0.9f, 1f), 2.5f, 4f);
		RLight(r, 0f, 1.8f, num - 1f, new Color(0.2f, 1f, 0.8f), 2f, 7f);
	}

	private float ShopCounter(CityMeshBuilder b, Room r, Material body, Material top, Material accent, bool glassCase)
	{
		float w = r.W;
		float num = Mathf.Clamp(r.D * 0.5f, 4.2f, 6.5f);
		float num2 = Mathf.Min(w - 2.6f, 6.5f);
		Material m = ((Props != null && Props.windowGlass != null) ? Props.windowGlass : _lib.darkGlass);
		if (glassCase)
		{
			RBox(b, r, 0f, num, 0f, num2, 0.62f, 0.72f, body, collide: false);
			RBox(b, r, 0f, num, 0.62f, num2 - 0.06f, 0.015f, 0.66f, Fabric(0), collide: false);
			RBox(b, r, 0f, num, 0.635f, num2, 0.39f, 0.72f, m, collide: false);
			RBox(b, r, 0f, num, 1.02f, num2 + 0.04f, 0.03f, 0.76f, top, collide: false);
			RCollider(r, 0f, num, 0f, num2, 1.05f, 0.72f);
		}
		else
		{
			RBox(b, r, 0f, num, 0f, num2, 1f, 0.72f, body);
			RBox(b, r, 0f, num, 1f, num2 + 0.1f, 0.05f, 0.82f, top, collide: false);
		}
		RBox(b, r, 0f, num - 0.37f, 0.08f, num2, 0.04f, 0.02f, accent, collide: false);
		float num3 = (w - num2) * 0.5f;
		for (int i = -1; i <= 1; i += 2)
		{
			RBox(b, r, (float)i * (num2 * 0.5f + num3 * 0.5f), num, 0f, num3, 1f, 0.1f, body);
		}
		RBox(b, r, num2 * 0.5f - 0.6f, num + 0.05f, 1.05f, 0.42f, 0.1f, 0.34f, DarkMetal, collide: false);
		RBox(b, r, num2 * 0.5f - 0.6f, num + 0.15f, 1.15f, 0.36f, 0.26f, 0.04f, _lib.darkGlass, collide: false);
		r.keeper = new Vector2(0f, num + 0.9f);
		r.keeperFacing = -r.fwd;
		return num;
	}

	private float[] SideShelves(CityMeshBuilder b, Room r, int side, float lz0, float lz1, Material frame, Material board, int levels = 4)
	{
		float w = r.W;
		float num = lz1 - lz0;
		float num2 = (float)side * (w * 0.5f - 0.25f);
		float lz2 = (lz0 + lz1) * 0.5f;
		RBox(b, r, num2 + (float)side * 0.22f, lz2, 0f, 0.04f, 2.2f, num, frame);
		for (int i = 0; i < 2; i++)
		{
			RBox(b, r, num2, (i == 0) ? (lz0 + 0.02f) : (lz1 - 0.02f), 0f, 0.46f, 2.2f, 0.04f, frame, collide: false);
		}
		float[] array = new float[levels];
		for (int j = 0; j < levels; j++)
		{
			array[j] = 0.18f + (float)j * (2f / (float)levels);
			RBox(b, r, num2, lz2, array[j] - 0.025f, 0.46f, 0.025f, num - 0.06f, board, collide: false);
		}
		return array;
	}

	private void ShelfSpot(Room r, int side, float lz, float shelfY, ShopFront.Shelf what, float scale = 1f, float yaw = 0f)
	{
		Vector3 item = r.P((float)side * (r.W * 0.5f - 0.27f), lz, shelfY);
		Quaternion item2 = Quaternion.LookRotation(r.fwd, Vector3.up) * Quaternion.Euler(0f, yaw, 0f);
		r.displays.Add((what, item, item2, scale));
	}

	private void FurnishGunShop(CityMeshBuilder b, Room r)
	{
		float w = r.W;
		float d = r.D;
		float num = 5f;
		Material material = _lib.neon[5 % _lib.neon.Length];
		Material material2 = ((Props != null && Props.blackMetal != null) ? Props.blackMetal : DarkMetal);
		Material m = ((Props != null && Props.diamondPlate != null) ? Props.diamondPlate : DarkMetal);
		float num2 = ShopCounter(b, r, material2, IWood, material, glassCase: true);
		float num3 = Mathf.Min(w - 2.6f, 6.5f);
		for (float num4 = (0f - num3) * 0.5f + 0.5f; num4 <= num3 * 0.5f - 1f; num4 += 0.75f)
		{
			r.displays.Add((ShopFront.Shelf.Handgun, r.P(num4, num2, 0.637f), Quaternion.LookRotation(r.right, Vector3.up) * Quaternion.Euler(0f, 0f, 90f), 1f));
		}
		float num5 = Mathf.Min(w - 1.2f, 8f);
		RBox(b, r, 0f, d - 0.06f, 0.9f, num5, 2.6f, 0.06f, m, collide: false);
		RBox(b, r, 0f, d - 0.1f, 3.55f, num5, 0.05f, 0.05f, material, collide: false);
		int num6 = Mathf.Max(2, Mathf.FloorToInt(num5 / 1.05f));
		for (int i = 0; i < 3; i++)
		{
			for (int j = 0; j < num6; j++)
			{
				float num7 = (0f - num5) * 0.5f + ((float)j + 0.5f) * num5 / (float)num6;
				float num8 = 1.35f + (float)i * 0.72f;
				for (int k = -1; k <= 1; k += 2)
				{
					RBox(b, r, num7 + (float)k * 0.22f, d - 0.14f, num8 - 0.06f, 0.02f, 0.02f, 0.12f, DarkMetal, collide: false);
				}
				r.displays.Add((ShopFront.Shelf.Weapon, r.P(num7, d - 0.16f, num8), Quaternion.LookRotation(r.right, Vector3.up), 1f));
			}
		}
		float num9 = 0.9f;
		float num10 = num2 - 0.9f;
		if (num10 - num9 > 1.2f)
		{
			for (int l = -1; l <= 1; l += 2)
			{
				float[] array = SideShelves(b, r, l, num9, num10, material2, material2);
				foreach (float shelfY in array)
				{
					for (float num11 = num9 + 0.25f; num11 < num10 - 0.15f; num11 += 0.32f)
					{
						ShelfSpot(r, l, num11, shelfY, ShopFront.Shelf.Ammo, 1f, (float)l * 90f);
					}
				}
			}
		}
		Poster(b, r, (0f - w) * 0.5f + 0.02f, Mathf.Min(d - 1.2f, num2 + 1.6f), 2.4f, r.right, 1f, 1.3f);
		Poster(b, r, w * 0.5f - 0.02f, Mathf.Min(d - 1.2f, num2 + 1.6f), 2.4f, -r.right, 1f, 1.3f);
		CeilingNeon(b, r, material);
		RLight(r, 0f, num2 + 1.4f, num - 1.2f, new Color(1f, 0.82f, 0.62f), 6f, 7f);
		RLight(r, 0f, num2 - 2f, num - 1f, new Color(1f, 0.72f, 0.45f), 6f, 9f);
	}

	private void FurnishStore(CityMeshBuilder b, Room r)
	{
		float w = r.W;
		float d = r.D;
		float num = 5f;
		Material m = _lib.neon[1 % _lib.neon.Length];
		Material m2 = ((Props != null && Props.ceramic != null) ? Props.ceramic : IWall);
		Material material = ((Props != null && Props.brushedSteel != null) ? Props.brushedSteel : DarkMetal);
		CityRuntimeMaterials.Ensure();
		Material[] paints = CityRuntimeMaterials.Paints;
		float num2 = w * 0.5f - 1.45f;
		float num3 = 2.6f;
		float num4 = Mathf.Min(3f, d * 0.3f);
		RBox(b, r, num2, num3, 0f, 0.72f, 1f, num4, m2);
		RBox(b, r, num2, num3, 1f, 0.82f, 0.05f, num4 + 0.1f, material, collide: false);
		RBox(b, r, num2 - 0.37f, num3, 0.08f, 0.02f, 0.04f, num4, m, collide: false);
		RBox(b, r, num2 + 0.05f, num3 - num4 * 0.25f, 1.05f, 0.36f, 0.1f, 0.42f, DarkMetal, collide: false);
		RBox(b, r, num2 + 0.15f, num3 - num4 * 0.25f, 1.15f, 0.04f, 0.26f, 0.36f, _lib.darkGlass, collide: false);
		RBox(b, r, num2, num3 + num4 * 0.5f + 0.05f, 0f, 0.72f, 1f, 0.1f, m2);
		r.keeper = new Vector2(w * 0.5f - 0.6f, num3);
		r.keeperFacing = -r.right;
		RBox(b, r, w * 0.5f - 0.12f, num3, 1.2f, 0.2f, 1.4f, num4, material, collide: false);
		for (int i = 0; i < 18; i++)
		{
			float lz = num3 - num4 * 0.5f + 0.12f + (float)(i % 9) * (num4 - 0.24f) / 8f;
			RBox(b, r, w * 0.5f - 0.26f, lz, 1.3f + (float)(i / 9) * 0.55f, 0.08f, 0.22f, 0.14f, paints[i * 5 % paints.Length], collide: false);
		}
		float num5 = 4.2f;
		float num6 = d - 2f;
		if (num6 - num5 > 1.5f)
		{
			float num7 = Mathf.Min(w - 4.6f, 5f);
			for (int j = 0; j < 2; j++)
			{
				float num8 = (0f - num7) * 0.5f + (float)j * num7 - 0.3f;
				float lz2 = (num5 + num6) * 0.5f;
				float num9 = num6 - num5;
				RBox(b, r, num8, lz2, 0f, 0.7f, 0.12f, num9, DarkMetal);
				RBox(b, r, num8, lz2, 0.12f, 0.06f, 1.55f, num9, material, collide: false);
				for (int k = 0; k < 4; k++)
				{
					float num10 = 0.16f + (float)k * 0.42f;
					RBox(b, r, num8, lz2, num10, 0.7f, 0.025f, num9, m2, collide: false);
					int num11 = Mathf.FloorToInt(num9 / 0.26f);
					for (int l = 0; l < num11; l++)
					{
						float lz3 = num5 + 0.13f + (float)l * 0.26f;
						if (!(_irng.NextDouble() < 0.15))
						{
							Material m3 = paints[_irng.Next(paints.Length)];
							float sy = IR(0.14f, 0.3f);
							for (int n = -1; n <= 1; n += 2)
							{
								RBox(b, r, num8 + (float)n * 0.2f, lz3, num10 + 0.025f, 0.22f, sy, 0.2f, m3, collide: false);
							}
						}
					}
				}
				RCollider(r, num8, lz2, 0f, 0.7f, 1.8f, num9);
				RBox(b, r, num8, lz2, num - 1.4f, 0.04f, 0.35f, 1.2f, m, collide: false);
			}
		}
		float num12 = Mathf.Min(w - 3.5f, 6f);
		Material m4 = ((Props != null && Props.windowGlass != null) ? Props.windowGlass : _lib.darkGlass);
		RBox(b, r, -0.6f, d - 0.4f, 0f, num12, 2.2f, 0.7f, DarkMetal);
		for (int num13 = 0; num13 < 4; num13++)
		{
			for (float num14 = -0.6f - num12 * 0.5f + 0.12f; num14 < -0.6f + num12 * 0.5f - 0.1f; num14 += 0.11f)
			{
				b.AddPrism(r.P(num14, d - 0.85f, 0.25f + (float)num13 * 0.48f), 0.04f, 0.26f, 8, paints[(int)((num14 + 10f) * 9f + (float)num13) % paints.Length], material, Vector2.one, Vector2.zero);
			}
		}
		RBox(b, r, -0.6f, d - 0.77f, 2.08f, num12 - 0.1f, 0.04f, 0.04f, _lib.lampCool, collide: false);
		AddPanel(b, m4, r.P(-0.6f, d - 0.76f, 1.1f), -r.fwd, num12 - 0.1f, 1.95f, Vector2.zero, Vector2.one);
		for (float num15 = -0.6f - num12 * 0.5f; num15 <= -0.6f + num12 * 0.5f + 0.01f; num15 += num12 / 4f)
		{
			RBox(b, r, num15, d - 0.76f, 0.1f, 0.05f, 2f, 0.04f, material, collide: false);
		}
		ShelfSpotAt(r, new Vector3(num2, 1.05f, num3 + num4 * 0.12f), ShopFront.Shelf.Health);
		ShelfSpotAt(r, new Vector3(num2, 1.05f, num3 + num4 * 0.32f), ShopFront.Shelf.Ammo);
		CeilingNeon(b, r, m);
		for (float num16 = 2.5f; num16 < d - 1f; num16 += 3f)
		{
			RBox(b, r, 0f, num16, num - 0.08f, w - 2f, 0.04f, 0.3f, _lib.lampCool, collide: false);
		}
		for (int num17 = 0; num17 < 2; num17++)
		{
			for (int num18 = 0; num18 < 2; num18++)
			{
				RLight(r, ((float)num17 - 0.5f) * w * 0.45f, d * (0.3f + (float)num18 * 0.42f), num - 0.6f, new Color(0.92f, 0.97f, 1f), 6.5f, 9f);
			}
		}
	}

	private void ShelfSpotAt(Room r, Vector3 local, ShopFront.Shelf what)
	{
		r.displays.Add((what, r.P(local.x, local.z, local.y), Quaternion.LookRotation(r.fwd, Vector3.up) * Quaternion.Euler(0f, 90f, 0f), 1f));
	}

	private void FurnishPharmacy(CityMeshBuilder b, Room r)
	{
		float w = r.W;
		float d = r.D;
		float num = 5f;
		Material material = _lib.neon[4 % _lib.neon.Length];
		Material material2 = ((Props != null && Props.ceramic != null) ? Props.ceramic : IWall);
		Material top = ((Props != null && Props.brushedSteel != null) ? Props.brushedSteel : DarkMetal);
		CityRuntimeMaterials.Ensure();
		Material[] paints = CityRuntimeMaterials.Paints;
		float num2 = ShopCounter(b, r, material2, top, material, glassCase: false);
		float num3 = Mathf.Min(w - 1.6f, 7f);
		RBox(b, r, 0f, d - 0.25f, 0f, num3, 2.4f, 0.4f, material2);
		for (int i = 0; i < 4; i++)
		{
			float num4 = 0.5f + (float)i * 0.5f;
			RBox(b, r, 0f, d - 0.6f, num4, num3, 0.03f, 0.3f, material2, collide: false);
			RBox(b, r, 0f, d - 0.755f, num4, num3, 0.03f, 0.01f, material, collide: false);
			int num5 = Mathf.Max(2, Mathf.FloorToInt(num3 / 0.7f));
			for (int j = 0; j < num5; j++)
			{
				float lx = (0f - num3) * 0.5f + ((float)j + 0.5f) * num3 / (float)num5;
				r.displays.Add((ShopFront.Shelf.Health, r.P(lx, d - 0.6f, num4 + 0.03f), Quaternion.LookRotation(r.right, Vector3.up), 1f));
			}
		}
		RBox(b, r, 0f, d - 0.06f, 3f, 0.22f, 0.8f, 0.06f, material, collide: false);
		RBox(b, r, 0f, d - 0.06f, 3.29f, 0.8f, 0.22f, 0.06f, material, collide: false);
		float num6 = 0.9f;
		float num7 = num2 - 0.9f;
		if (num7 - num6 > 1.2f)
		{
			for (int k = -1; k <= 1; k += 2)
			{
				float[] array = SideShelves(b, r, k, num6, num7, material2, material2);
				for (int l = 0; l < array.Length; l++)
				{
					for (float num8 = num6 + 0.15f; num8 < num7 - 0.1f; num8 += 0.2f)
					{
						Material m = (((l + (int)(num8 * 5f)) % 3 == 0) ? material2 : paints[((int)(num8 * 7f) + l * 3) % paints.Length]);
						RBox(b, r, (float)k * (r.W * 0.5f - 0.3f), num8, array[l], 0.16f, IR(0.12f, 0.22f), 0.13f, m, collide: false);
					}
				}
			}
		}
		CeilingNeon(b, r, material);
		RLight(r, 0f, d * 0.3f, num - 0.7f, new Color(0.9f, 1f, 0.96f), 7f, 9f);
		RLight(r, 0f, d * 0.7f, num - 0.7f, new Color(0.9f, 1f, 0.96f), 6f, 8f);
		RLight(r, 0f, d - 1.2f, num - 1.2f, new Color(0.6f, 1f, 0.7f), 2.5f, 5f);
	}

	private void FurnishClub(CityMeshBuilder b, Room r)
	{
		float w = r.W;
		float d = r.D;
		float num = 5f;
		Material m = IPick(_lib.neon);
		float num2 = d * 0.25f;
		float num3 = d * 0.85f;
		float num4 = num3 - num2;
		float lz = (num2 + num3) * 0.5f;
		float num5 = w * 0.5f - 1.6f;
		RBox(b, r, num5, lz, 0f, 0.7f, 1.1f, num4, IWood);
		RBox(b, r, num5, lz, 1.1f, 0.85f, 0.05f, num4 + 0.1f, DarkMetal, collide: false);
		RBox(b, r, num5 - 0.37f, lz, 0.1f, 0.03f, 0.05f, num4, m, collide: false);
		for (int i = 0; i < 3; i++)
		{
			float num6 = 1.2f + (float)i * 0.5f;
			RBox(b, r, w * 0.5f - 0.2f, lz, num6, 0.35f, 0.04f, num4, DarkMetal, collide: false);
			for (float num7 = num2 + 0.15f; num7 < num3 - 0.1f; num7 += 0.26f)
			{
				RBox(b, r, w * 0.5f - 0.22f, num7, num6 + 0.04f, 0.08f, 0.28f, 0.08f, IPick(_lib.neon), collide: false);
			}
		}
		for (float num8 = num2 + 0.4f; num8 < num3 - 0.3f; num8 += 0.9f)
		{
			RBox(b, r, num5 - 0.85f, num8, 0f, 0.08f, 0.75f, 0.08f, DarkMetal, collide: false);
			RBox(b, r, num5 - 0.85f, num8, 0.75f, 0.42f, 0.07f, 0.42f, Fabric(2), collide: false);
			RCollider(r, num5 - 0.85f, num8, 0f, 0.42f, 0.82f, 0.42f);
		}
		float num9 = Mathf.Min(4.5f, w - 6.5f, d - 5f);
		if (num9 >= 2.5f)
		{
			int num10 = Mathf.FloorToInt(num9);
			float num11 = 0.3f;
			float num12 = d * 0.52f;
			for (int j = 0; j < num10; j++)
			{
				for (int k = 0; k < num10; k++)
				{
					float lx = num11 - (float)(num10 - 1) * 0.5f + (float)j;
					float lz2 = num12 - (float)(num10 - 1) * 0.5f + (float)k;
					Material m2 = (((j + k) % 2 == 0) ? _lib.neonFlicker[(j + k * 3) % _lib.neonFlicker.Length] : _lib.darkGlass);
					RBox(b, r, lx, lz2, 0f, 0.94f, 0.025f, 0.94f, m2, collide: false);
				}
			}
		}
		float lx2 = (0f - w) * 0.12f;
		RBox(b, r, lx2, d - 0.9f, 0f, 2.4f, 1.1f, 0.8f, DarkMetal);
		RBox(b, r, lx2, d - 1.31f, 0.5f, 2.4f, 0.06f, 0.02f, m, collide: false);
		Poster(b, r, lx2, d - 0.03f, 2.9f, -r.fwd, Mathf.Min(w - 4f, 5f), 2.6f);
		for (float num13 = 2.4f; num13 + 0.9f < d - 2f; num13 += 2.4f)
		{
			RBox(b, r, (0f - w) * 0.5f + 0.45f, num13, 0f, 0.8f, 0.45f, 1.8f, Fabric(0));
			RBox(b, r, (0f - w) * 0.5f + 0.12f, num13, 0.45f, 0.2f, 0.6f, 1.8f, Fabric(0), collide: false);
			RBox(b, r, (0f - w) * 0.5f + 1.35f, num13, 0f, 0.7f, 0.72f, 1f, IWood);
			RBox(b, r, (0f - w) * 0.5f + 1.35f, num13, 0.72f, 0.12f, 0.1f, 0.12f, IPick(_lib.neon), collide: false);
		}
		CeilingNeon(b, r, m);
		RLight(r, 0.3f, d * 0.52f, num - 0.8f, new Color(1f, 0.15f, 0.7f), 4f, 7f);
		RLight(r, num5 - 1f, lz, num - 1.2f, new Color(0.2f, 0.8f, 1f), 3f, 6f);
		RLight(r, lx2, d - 2f, 2.5f, new Color(0.6f, 0.25f, 1f), 3f, 5f);
		r.spinLights.Add((r.P((0f - w) * 0.25f, d * 0.5f, num - 0.3f), new Color(1f, 0.2f, 0.75f)));
		r.spinLights.Add((r.P(w * 0.15f, d * 0.5f, num - 0.3f), new Color(0.2f, 0.85f, 1f)));
	}

	private void FinishRoom(GameObject building, Room r, Vector3 pivot)
	{
		if (addColliders)
		{
			foreach (Bounds collider in r.colliders)
			{
				BoxCollider boxCollider = building.AddComponent<BoxCollider>();
				boxCollider.center = collider.center - pivot;
				boxCollider.size = collider.size;
			}
		}
		GameObject obj = new GameObject($"Interior ({r.kind})");
		obj.transform.SetParent(building.transform, worldPositionStays: false);
		CityInteriorVolume cityInteriorVolume = obj.AddComponent<CityInteriorVolume>();
		Bounds bounds = new Bounds(r.P((0f - r.W) * 0.5f, 0f, 0f), Vector3.zero);
		bounds.Encapsulate(r.P(r.W * 0.5f, r.D, r.yC - r.y0 - 0.05f));
		cityInteriorVolume.bounds = bounds;
		cityInteriorVolume.roomType = r.kind.ToString();
		cityInteriorVolume.doorPosition = r.faceCenter + r.right * r.doorX + Vector3.up * r.y0;
		cityInteriorVolume.doorOutward = r.n;
		_doorways.Add(cityInteriorVolume.doorPosition);
		if (r.kind == RoomKind.Garage || r.kind == RoomKind.Dealership)
		{
			FinishService(building, r);
		}
		if (r.kind == RoomKind.Mechanic)
		{
			FinishMechanic(building, r);
		}
		if (r.kind != RoomKind.Garage && r.kind != RoomKind.Mechanic)
		{
			r.slidingDoor = CreateDoor(building.transform, r);
		}
		if (r.plan != null)
		{
			FinishFacility(building, r);
		}
		if (IsStaffed(r.kind))
		{
			ShopKind kind = StaffedKind(r.kind);
			Vector3 facing = ((r.keeperFacing.sqrMagnitude > 0.01f) ? r.keeperFacing : (-r.fwd));
			float ceiling = ((r.yC > r.y0 + 2.4f) ? (r.yC - r.y0) : 5f);
			ShopDirectory.Profile profile = Shopkeeper.Create(building.transform, r.P(r.keeper.x, r.keeper.y, 0f), facing, kind, r.shopNumber, ceiling, DarkMetal).Profile;
			Vector3 vector = r.faceCenter + r.right * r.doorX + Vector3.up * r.y0;
			ShopFront.Sign(building.transform, vector + Vector3.up * 4.35f, r.n, Mathf.Clamp(r.faceWidth - 3f, 3.2f, 6.5f), profile);
			Dictionary<ShopFront.Shelf, List<ItemDefinition>> dictionary = new Dictionary<ShopFront.Shelf, List<ItemDefinition>>();
			Dictionary<ShopFront.Shelf, int> dictionary2 = new Dictionary<ShopFront.Shelf, int>();
			foreach (var (shelf, vector2, quaternion, num) in r.displays)
			{
				if (!dictionary.TryGetValue(shelf, out var value))
				{
					value = (dictionary[shelf] = ShopFront.Items(profile, shelf));
				}
				if (value.Count != 0)
				{
					dictionary2.TryGetValue(shelf, out var value2);
					dictionary2[shelf] = value2 + 1;
					ItemDefinition item = value[value2 % value.Count];
					Vector3 vector3 = ShopFront.Extents(item);
					float num2 = ((shelf == ShopFront.Shelf.Weapon) ? 0f : ((Mathf.Abs((quaternion * Vector3.up).y) > 0.5f) ? vector3.y : vector3.x));
					ShopFront.Display(building.transform, item, vector2 + Vector3.up * num2 * num, quaternion, num);
				}
			}
		}
		if (r.kind == RoomKind.Hideout)
		{
			GameObject gameObject = new GameObject("Player Spawn");
			gameObject.transform.SetParent(building.transform, worldPositionStays: false);
			gameObject.transform.SetPositionAndRotation(r.P(0f, r.D * 0.42f, 0f), Quaternion.LookRotation(-r.fwd, Vector3.up));
			SpawnPoint = gameObject.AddComponent<CitySpawnPoint>();
			SpawnPoint.label = "Player Spawn (Hideout)";
		}
		foreach (var spinLight in r.spinLights)
		{
			Vector3 item2 = spinLight.pos;
			Color item3 = spinLight.color;
			GameObject gameObject2 = new GameObject("Club Spotlight");
			gameObject2.transform.SetParent(building.transform, worldPositionStays: false);
			gameObject2.transform.position = item2;
			GameObject obj2 = new GameObject("Spot");
			obj2.transform.SetParent(gameObject2.transform, worldPositionStays: false);
			obj2.transform.localRotation = Quaternion.Euler(55f, 0f, 0f);
			Light light = obj2.AddComponent<Light>();
			light.type = LightType.Spot;
			light.color = item3;
			light.intensity = 18f;
			light.range = 10f;
			light.spotAngle = 32f;
			light.shadows = LightShadows.None;
			gameObject2.AddComponent<CitySpinner>().spinSpeed = ((item3.r > item3.b) ? 70f : (-55f));
		}
	}

	private CitySlidingDoor CreateDoor(Transform parent, Room r)
	{
		if (_doorMesh == null)
		{
			CityMeshBuilder cityMeshBuilder = new CityMeshBuilder();
			float num = 1.07f;
			cityMeshBuilder.AddBox(new Vector3(0f, 1.5f, 0f), new Vector3(num, 2.96f, 0.06f), _lib.darkGlass);
			cityMeshBuilder.AddBox(new Vector3(0f, 1.1f, 0f), new Vector3(num, 0.08f, 0.08f), DarkMetal);
			cityMeshBuilder.AddBox(new Vector3(0f, 2.94f, 0f), new Vector3(num, 0.1f, 0.08f), DarkMetal);
			for (int i = -1; i <= 1; i += 2)
			{
				cityMeshBuilder.AddBox(new Vector3((float)i * (num * 0.5f - 0.03f), 1.5f, 0f), new Vector3(0.05f, 2.9f, 0.08f), _lib.neon[1 % _lib.neon.Length]);
			}
			_doorMesh = cityMeshBuilder.ToMesh("SlidingDoorPanel", out _doorMats);
			if (!saveGeneratedObjects)
			{
				_doorMesh.hideFlags = HideFlags.DontSave;
			}
			_generatedAssets.Add(_doorMesh);
		}
		GameObject door = new GameObject("Sliding Door");
		door.transform.SetParent(parent, worldPositionStays: false);
		door.transform.SetPositionAndRotation(r.faceCenter + r.right * r.doorX - r.n * 0.15f + Vector3.up * r.y0, Quaternion.LookRotation(r.n, Vector3.up));
		if (r.kind == RoomKind.Hsc)
		{
			door.transform.localScale = new Vector3(r.doorW / 2.2f, r.doorH / 3f, 1f);
		}
		CitySlidingDoor citySlidingDoor = door.AddComponent<CitySlidingDoor>();
		citySlidingDoor.leftPanel = MakePanel("Left Panel", -0.55f);
		citySlidingDoor.rightPanel = MakePanel("Right Panel", 0.55f);
		citySlidingDoor.slideDistance = 1.02f;
		return citySlidingDoor;
		Transform MakePanel(string name, float x)
		{
			GameObject obj = new GameObject(name);
			obj.transform.SetParent(door.transform, worldPositionStays: false);
			obj.transform.localPosition = new Vector3(x, 0f, 0f);
			obj.AddComponent<MeshFilter>().sharedMesh = _doorMesh;
			obj.AddComponent<MeshRenderer>().sharedMaterials = _doorMats;
			BoxCollider boxCollider = obj.AddComponent<BoxCollider>();
			boxCollider.center = new Vector3(0f, 1.5f, 0f);
			boxCollider.size = new Vector3(1.1f, 3f, 0.14f);
			return obj.transform;
		}
	}

	private bool NearDoorway(Vector3 p, float radius)
	{
		foreach (Vector3 doorway in _doorways)
		{
			float num = doorway.x - p.x;
			float num2 = doorway.z - p.z;
			if (num * num + num2 * num2 < radius * radius)
			{
				return true;
			}
		}
		return false;
	}

	private void StreetProps(CityMeshBuilder b, Rect block, Rect lots)
	{
		Vector3 vector = new Vector3(block.center.x, 0.2f, block.center.y);
		for (int i = 0; i < 4; i++)
		{
			Vector3 vector2 = Normals[i];
			Vector3 vector3 = Vector3.Cross(vector2, Vector3.up);
			float num = ((i % 2 == 0) ? block.width : block.height);
			float num2 = ((i % 2 == 0) ? block.height : block.width);
			float num3 = ((i % 2 == 0) ? lots.height : lots.width);
			Vector3 vector4 = vector + vector2 * (num2 * 0.5f);
			Vector3 vector5 = vector + vector2 * (num3 * 0.5f);
			int num4 = Mathf.Max(1, Mathf.FloorToInt((num - 10f) / 26f) + 1);
			float num5 = ((num4 > 1) ? ((num - 10f) / (float)(num4 - 1)) : 0f);
			for (int j = 0; j < num4; j++)
			{
				float num6 = ((num4 > 1) ? ((0f - num) * 0.5f + 5f + (float)j * num5) : 0f);
				Vector3 vector6 = vector4 + vector3 * num6 - vector2 * 0.7f;
				if (NearDriveway(vector6, 3f))
				{
					vector6 += vector3 * (NearDriveway(vector6 + vector3 * 3.8f, 3f) ? (-3.8f) : 3.8f);
				}
				bool flag = Hash01(new Vector2Int(Mathf.RoundToInt(vector6.x), Mathf.RoundToInt(vector6.z))) > 0.4f;
				Color color = ((!Realistic) ? (flag ? new Color(1f, 0.7f, 0.45f) : new Color(0.6f, 0.8f, 1f)) : (flag ? new Color(1f, 0.56f, 0.24f) : new Color(0.88f, 0.92f, 1f)));
				if (StreetBreakables.Building)
				{
					StreetBreakables.AddLamp(vector6, vector2, DarkMetal, flag ? _lib.lampWarm : _lib.lampCool);
				}
				else
				{
					b.AddPrism(vector6, 0.13f, 0.5f, 12, DarkMetal, DarkMetal, new Vector2(2f, 2f), Vector2.zero);
					b.AddPrism(vector6, 0.085f, 7.4f, 12, DarkMetal, DarkMetal, new Vector2(2f, 2f), Vector2.zero);
					_solid.AddPrism(vector6, 0.16f, 7.4f);
					b.AddBox(vector6 + vector2 * 1.2f + Vector3.up * 7.35f, new Vector3(0.09f, 0.09f, 2.4f), DarkMetal, YRot(vector2));
					b.AddBox(vector6 + vector2 * 2.5f + Vector3.up * 7.3f, new Vector3(0.42f, 0.16f, 0.95f), YRot(vector2), DarkMetal, DarkMetal, DarkMetal, new Vector2(2f, 2f), Vector2.zero);
					b.AddBox(vector6 + vector2 * 2.5f + Vector3.up * 7.215f, new Vector3(0.34f, 0.012f, 0.8f), YRot(vector2), flag ? _lib.lampWarm : _lib.lampCool, null, flag ? _lib.lampWarm : _lib.lampCool, Vector2.one, Vector2.zero);
				}
				bool num7 = Chance(_lampLightChance);
				bool flag2 = Realistic && NearSpawn(vector6, 260f);
				if (num7 || flag2)
				{
					AddPointLight(vector6 + vector2 * 2.5f + Vector3.up * 6.9f, color, Realistic ? 45f : 9f, Realistic ? 26f : 17f, "Street Light", flag2 ? 10.2f : (-1f));
				}
			}
			if (Chance(0.55f * propDensity))
			{
				int num8 = RandInt(1, 3);
				for (int k = 0; k < num8; k++)
				{
					Vector3 vector7 = vector5 + vector3 * Rand((0f - num) * 0.4f, num * 0.4f) + vector2 * 0.55f;
					(Vector2, Vector2) tuple = AdCell();
					Material m = Pick(_lib.billboards);
					Material neon = Pick(_lib.neon);
					if (!NearDoorway(vector7, 2.6f))
					{
						b.AddBox(vector7 + Vector3.up * 1.05f, new Vector3(1.2f, 2.1f, 0.8f), DarkMetal, YRot(vector2));
						_solid.AddBox(vector7 + Vector3.up * 1.05f, new Vector3(1.2f, 2.1f, 0.8f), YRot(vector2));
						AddPanel(b, m, vector7 + vector2 * 0.41f + Vector3.up * 1.3f, vector2, 0.95f, 1.3f, tuple.Item1, tuple.Item2);
						b.AddBox(vector7 + vector2 * 0.42f + Vector3.up * 2f, new Vector3(1.1f, 0.08f, 0.04f), Trim(neon, led: true), YRot(vector2));
					}
				}
			}
			if (Chance(0.6f * propDensity))
			{
				for (int l = 0; l < 4; l++)
				{
					float num9 = (float)((l >= 2) ? 1 : (-1)) * (num * 0.5f - 3f - (float)(l % 2) * 1.6f);
					if (!NearDriveway(vector4 + vector3 * num9 - vector2 * 0.35f, 1.2f))
					{
						if (StreetBreakables.Building)
						{
							StreetBreakables.AddBollard(vector4 + vector3 * num9 - vector2 * 0.35f, DarkMetal, _lib.lampWarm);
							continue;
						}
						b.AddBox(vector4 + vector3 * num9 - vector2 * 0.35f + Vector3.up * 0.45f, new Vector3(0.25f, 0.9f, 0.25f), DarkMetal);
						_solid.AddBox(vector4 + vector3 * num9 - vector2 * 0.35f + Vector3.up * 0.45f, new Vector3(0.27f, 0.9f, 0.27f));
						b.AddBox(vector4 + vector3 * num9 - vector2 * 0.35f + Vector3.up * 0.82f, new Vector3(0.27f, 0.06f, 0.27f), _lib.lampWarm);
					}
				}
			}
			if (!Chance(0.4f * propDensity))
			{
				continue;
			}
			Vector3 vector8 = vector5 + vector3 * Rand((0f - num) * 0.4f, num * 0.4f) + vector2 * 0.9f;
			for (int n = 0; n < RandInt(1, 4); n++)
			{
				Vector3 size = new Vector3(Rand(0.6f, 1.2f), Rand(0.5f, 1f), Rand(0.6f, 1.2f));
				Material mat = (Chance(0.5f) ? ConcreteMat : DarkMetal);
				float yRotation = Rand(0f, 30f);
				Vector3 vector9 = vector8 + vector3 * ((float)n * 1.3f);
				if (!NearDoorway(vector9, 2.4f))
				{
					b.AddBox(vector9 + Vector3.up * size.y * 0.5f, size, mat, yRotation);
					_solid.AddBox(vector9 + Vector3.up * size.y * 0.5f, size, yRotation);
				}
			}
		}
		RealStreetProps(block, lots);
		for (int num10 = -1; num10 <= 1; num10 += 2)
		{
			for (int num11 = -1; num11 <= 1; num11 += 2)
			{
				if (Chance(0.4f * propDensity))
				{
					Vector3 vector10 = vector + new Vector3((float)num10 * (block.width * 0.5f - 11f), 0f, (float)num11 * (block.height * 0.5f - 1.6f));
					if (NearDoorway(vector10, 2.5f))
					{
						vector10 += new Vector3((float)(-num10) * 4f, 0f, 0f);
					}
					if (NearDriveway(vector10, 3.2f))
					{
						vector10 += new Vector3((float)(-num10) * 6f, 0f, 0f);
					}
					b.AddBox(vector10 + Vector3.up * 2.9f, new Vector3(0.95f, 5.8f, 0.95f), DarkMetal);
					_solid.AddBox(vector10 + Vector3.up * 2.9f, new Vector3(0.97f, 5.8f, 0.97f));
					Material m2 = Pick(_lib.signs);
					(Vector2, Vector2) tuple2 = GlyphColumn(4);
					for (int num12 = 0; num12 < 4; num12++)
					{
						AddPanel(b, m2, vector10 + Normals[num12] * 0.48f + Vector3.up * 3.2f, Normals[num12], 0.8f, 3.2f, tuple2.Item1, tuple2.Item2);
					}
					b.AddBox(vector10 + Vector3.up * 5.9f, new Vector3(1.15f, 0.15f, 1.15f), Trim(Pick(_lib.neon), led: true));
					if (Chance(0.3f))
					{
						AddPointLight(vector10 + Vector3.up * 3f, SignColor(m2), 3f, 8f, "Pillar Light");
					}
				}
			}
		}
	}

	private void RealStreetProps(Rect block, Rect lots)
	{
		CityPropLibrary props = Props;
		Vector3 vector = new Vector3(block.center.x, 0.2f, block.center.y);
		if (props == null || !NearSpawn(vector, 200f))
		{
			return;
		}
		float num = 26f;
		for (int i = 0; i < 4; i++)
		{
			Vector3 vector2 = Normals[i];
			Vector3 vector3 = Vector3.Cross(vector2, Vector3.up);
			float num2 = ((i % 2 == 0) ? block.width : block.height);
			float num3 = ((i % 2 == 0) ? block.height : block.width);
			float num4 = ((i % 2 == 0) ? lots.height : lots.width);
			Vector3 vector4 = vector + vector2 * (num3 * 0.5f);
			Vector3 vector5 = vector + vector2 * (num4 * 0.5f);
			for (float num5 = (0f - num2) * 0.5f + 5f + num * 0.5f; num5 < num2 * 0.5f - 4f; num5 += num)
			{
				Vector3 vector6 = vector4 + vector3 * (num5 + SR(-2f, 2f)) - vector2 * 1.25f;
				if (SR() < 0.7f && !NearDoorway(vector6, 2.5f) && !NearDriveway(vector6, 2.4f))
				{
					StreetBreakables.AddObject(PlaceProp(props.trashCan, PropRoot, vector6, YRot(vector3) + SR(-8f, 8f), 0f, 1.5f), BreakKind.TrashCan);
				}
			}
			float num6 = SR();
			Vector3 vector7 = vector5 + vector3 * SR((0f - num2) * 0.4f, num2 * 0.4f) + vector2 * 0.35f;
			if (!NearDoorway(vector7, 2.6f))
			{
				if (num6 < 0.3f)
				{
					PlaceProp((SR() < 0.5f) ? props.utilityBox1 : props.utilityBox2, PropRoot, vector7, YRot(vector2));
				}
				else if (num6 < 0.5f)
				{
					StreetBreakables.AddObject(PlaceProp(props.barrel, PropRoot, vector7, SR(0f, 360f)), BreakKind.Barrel);
					StreetBreakables.AddObject(PlaceProp(props.barrel, PropRoot, vector7 + vector3 * 0.6f, SR(0f, 360f)), BreakKind.Barrel);
				}
				else if (num6 < 0.6f)
				{
					StreetBreakables.AddObject(PlaceProp(props.tyre, PropRoot, vector7, SR(0f, 360f)), BreakKind.Tyre);
				}
			}
		}
		Vector3 floor = new Vector3(block.xMin + 2.4f, 0.2f, block.yMin + 0.9f);
		if (SR() < 0.8f)
		{
			StreetBreakables.AddObject(PlaceProp(props.hydrant, PropRoot, floor, 0f, 0.85f), BreakKind.FireHydrant);
		}
		Vector3 vector8 = new Vector3(block.xMin - roadWidth * 0.5f, 0f, block.yMin - roadWidth * 0.5f);
		PlaceProp(props.manhole, PropRoot, vector8 + new Vector3(3.2f, -0.055f, 2.1f), SR(0f, 360f), 0f, 0f, collide: false);
		if (SR() < 0.5f)
		{
			PlaceProp(props.manhole, PropRoot, vector8 + new Vector3(-2.6f, -0.055f, -3.6f), SR(0f, 360f), 0f, 0f, collide: false);
		}
		if (SR() < 0.35f && props.streetSeating != null)
		{
			Vector3 vector9 = new Vector3(block.center.x + SR(-12f, 12f), 0.2f, block.yMin + 1.8f);
			if (!NearDoorway(vector9, 3.5f))
			{
				StreetBreakables.AddObject(PlaceProp(props.streetSeating, PropRoot, vector9, 0f, 0f, 3.2f), BreakKind.Bench);
			}
		}
	}

	private void FacadeUnits(Vector3 faceCenter, Vector3 n, Vector3 right, float width, float y0, float y1)
	{
		CityPropLibrary props = Props;
		if (props == null || props.acUnit == null || _acCount > 160 || !NearSpawn(faceCenter, 190f))
		{
			return;
		}
		int num = (int)SR(0f, 4f);
		for (int i = 0; i < num; i++)
		{
			float num2 = y0 + 4.4f + Mathf.Floor(SR(0f, 4f)) * 3.5f;
			if (!(num2 > y1 - 2f))
			{
				float num3 = SR((0f - width) * 0.5f + 1.5f, width * 0.5f - 1.5f);
				PlaceProp(props.acUnit, PropRoot, faceCenter + right * num3 + n * 0.3f + Vector3.up * num2, YRot(n), 0f, 0f, collide: false);
				_acCount++;
				continue;
			}
			break;
		}
	}

	private void BuildSkyTraffic(CityTrafficSystem sys)
	{
		float z = RoadZ(0);
		float z2 = RoadZ(_nz);
		float x = RoadX(0);
		float x2 = RoadX(_nx);
		float[] arr = new float[7] { 28f, 38f, 52f, 70f, 95f, 125f, 160f };
		for (int i = 0; i < flyingLanes; i++)
		{
			if (flyingCarsPerLane <= 0)
			{
				break;
			}
			bool num = Chance(0.5f);
			int k = (num ? RandInt(outskirtRings, outskirtRings + blocksX + 1) : RandInt(outskirtRings, outskirtRings + blocksZ + 1));
			float y = Pick(arr) + Rand(-3f, 3f);
			float num2 = Rand((0f - roadWidth) * 0.3f, roadWidth * 0.3f);
			bool flag = Chance(0.5f);
			Vector3 vector;
			Vector3 vector2;
			if (num)
			{
				float x3 = RoadX(k) + num2;
				vector = new Vector3(x3, y, z);
				vector2 = new Vector3(x3, y, z2);
			}
			else
			{
				float z3 = RoadZ(k) + num2;
				vector = new Vector3(x, y, z3);
				vector2 = new Vector3(x2, y, z3);
			}
			int num3 = (flag ? sys.AddLane(vector, vector2) : sys.AddLane(vector2, vector));
			float length = sys.lanes[num3].length;
			for (int j = 0; j < flyingCarsPerLane; j++)
			{
				GameObject gameObject = Vehicle("FlyingCar", RandInt(0, _lib.vehicleBodies.Length), RandInt(0, _lib.neon.Length));
				sys.AddVehicle(gameObject.transform, num3, ((float)j + Rand(0f, 0.7f)) * length / (float)flyingCarsPerLane, Rand(24f, 42f), Rand(0.2f, 0.6f));
			}
		}
		for (int l = 0; l < adBarges; l++)
		{
			bool num4 = l % 2 == 0;
			int k2 = (num4 ? (outskirtRings + RandInt(1, blocksX)) : (outskirtRings + RandInt(1, blocksZ)));
			float y2 = Rand(maxHeight * 0.75f, maxHeight * 1.05f);
			Vector3 vector3 = (num4 ? new Vector3(RoadX(k2), y2, z) : new Vector3(x, y2, RoadZ(k2)));
			Vector3 vector4 = (num4 ? new Vector3(RoadX(k2), y2, z2) : new Vector3(x2, y2, RoadZ(k2)));
			int num5 = (Chance(0.5f) ? sys.AddLane(vector3, vector4) : sys.AddLane(vector4, vector3));
			GameObject gameObject2 = Vehicle("AdBarge", 0, RandInt(0, _lib.neon.Length));
			sys.AddVehicle(gameObject2.transform, num5, Rand(0.3f, 0.7f) * sys.lanes[num5].length, Rand(5f, 8f), 1.2f);
		}
	}

	private GameObject Vehicle(string kind, int body, int neon)
	{
		string key = $"{kind}_{body}_{neon}";
		if (!_vehicleMeshes.TryGetValue(key, out (Mesh, Material[]) value))
		{
			CityMeshBuilder cityMeshBuilder = new CityMeshBuilder();
			Material paint = _lib.vehicleBodies[body % _lib.vehicleBodies.Length];
			Material material = _lib.neon[neon % _lib.neon.Length];
			Mesh mesh;
			Material[] materials;
			if (kind == "FlyingCar")
			{
				CityPropLibrary props = Props;
				CityHoverCarFactory.Materials m = new CityHoverCarFactory.Materials
				{
					paint = paint,
					glass = _lib.darkGlass,
					trim = ((props != null && props.chrome != null) ? props.chrome : DarkMetal),
					tire = ((props != null && props.rubber != null) ? props.rubber : DarkMetal),
					headlight = _lib.headlight,
					taillight = _lib.taillight,
					glow = material
				};
				mesh = CityHoverCarFactory.Build(CityHoverCarFactory.Kind.Hover, m, out materials);
				mesh.name = key;
			}
			else
			{
				if (kind == "AdBarge")
				{
					BuildBarge(cityMeshBuilder, material);
				}
				else
				{
					BuildTrainCar(cityMeshBuilder, material);
				}
				mesh = cityMeshBuilder.ToMesh(key, out materials);
			}
			if (!saveGeneratedObjects)
			{
				mesh.hideFlags = HideFlags.DontSave;
			}
			_generatedAssets.Add(mesh);
			value = (mesh, materials);
			_vehicleMeshes[key] = value;
		}
		GameObject obj = new GameObject(kind);
		obj.transform.SetParent(_traffic, worldPositionStays: false);
		obj.AddComponent<MeshFilter>().sharedMesh = value.Item1;
		MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
		meshRenderer.sharedMaterials = value.Item2;
		meshRenderer.shadowCastingMode = ((kind == "AdBarge") ? ShadowCastingMode.On : ShadowCastingMode.Off);
		return obj;
	}

	private void BuildBarge(CityMeshBuilder b, Material neon)
	{
		b.AddBox(Vector3.zero, new Vector3(8f, 6f, 36f), DarkMetal);
		b.AddBox(new Vector3(0f, -3.4f, 0f), new Vector3(5f, 0.8f, 30f), DarkMetal);
		b.AddBox(new Vector3(0f, -3.85f, 0f), new Vector3(4f, 0.1f, 28f), _lib.lampCool);
		Material m = _lib.billboards[0];
		for (int i = -1; i <= 1; i += 2)
		{
			Vector3 normal = ((i > 0) ? Vector3.right : Vector3.left);
			for (int j = -1; j <= 1; j++)
			{
				(Vector2, Vector2) tuple = WideAd(AdCell());
				AddPanel(b, m, new Vector3((float)i * 4.02f, 0.6f, (float)j * 10.5f), normal, 9.5f, 4.6f, tuple.Item1, tuple.Item2);
			}
			b.AddBox(new Vector3((float)i * 4.05f, -2.6f, 0f), new Vector3(0.1f, 0.12f, 36f), neon);
			b.AddBox(new Vector3((float)i * 4.05f, 3f, 0f), new Vector3(0.1f, 0.12f, 36f), neon);
		}
		b.AddBox(new Vector3(0f, 3.4f, 17.5f), new Vector3(0.7f, 0.7f, 0.7f), _lib.blinkRed[0]);
		b.AddBox(new Vector3(0f, 3.4f, -17.5f), new Vector3(0.7f, 0.7f, 0.7f), _lib.blinkRed[1 % _lib.blinkRed.Length]);
		b.AddBox(new Vector3(0f, 0f, 18.02f), new Vector3(6f, 0.3f, 0.06f), _lib.headlight);
	}

	private void BuildTrainCar(CityMeshBuilder b, Material neon)
	{
		Material mat = _lib.vehicleBodies[1 % _lib.vehicleBodies.Length];
		b.AddBox(new Vector3(0f, 0.35f, 0f), new Vector3(1.9f, 0.7f, 12.5f), DarkMetal);
		b.AddBox(new Vector3(0f, 2.1f, 0f), new Vector3(3f, 2.8f, 13.6f), mat);
		for (int i = -1; i <= 1; i += 2)
		{
			Vector3 normal = ((i > 0) ? Vector3.right : Vector3.left);
			AddPanel(b, _lib.darkGlass, new Vector3((float)i * 1.51f, 2.4f, 0f), normal, 12.4f, 1f, Vector2.zero, Vector2.one);
			b.AddBox(new Vector3((float)i * 1.52f, 3f, 0f), new Vector3(0.04f, 0.12f, 12.4f), _lib.lampCool);
			b.AddBox(new Vector3((float)i * 1.52f, 0.85f, 0f), new Vector3(0.04f, 0.1f, 13.4f), neon);
		}
		b.AddBox(new Vector3(0.8f, 1.6f, 6.81f), new Vector3(0.5f, 0.15f, 0.04f), _lib.headlight);
		b.AddBox(new Vector3(-0.8f, 1.6f, 6.81f), new Vector3(0.5f, 0.15f, 0.04f), _lib.headlight);
		b.AddBox(new Vector3(0f, 1.6f, -6.81f), new Vector3(2.2f, 0.1f, 0.04f), _lib.taillight);
	}

	private void BuildMonorail()
	{
		CityMeshBuilder b = new CityMeshBuilder();
		float num = roadWidth * 0.5f;
		List<float> list = new List<float>();
		foreach (int item in _monorailRoadsX)
		{
			list.Add(RoadX(item));
		}
		List<float> list2 = new List<float>();
		foreach (int item2 in _monorailRoadsZ)
		{
			list2.Add(RoadZ(item2));
		}
		foreach (int item3 in _monorailRoadsX)
		{
			RailLine(b, new Vector3(RoadX(item3), 0f, RoadZ(0) - num), new Vector3(RoadX(item3), 0f, RoadZ(_nz) + num), 14f, list2, alongX: false);
		}
		foreach (int item4 in _monorailRoadsZ)
		{
			RailLine(b, new Vector3(RoadX(0) - num, 0f, RoadZ(item4)), new Vector3(RoadX(_nx) + num, 0f, RoadZ(item4)), 21f, list, alongX: true);
		}
		Commit(b, "Monorail", _streets, Vector3.zero);
	}

	private void RailLine(CityMeshBuilder b, Vector3 a, Vector3 c, float H, List<float> avoid, bool alongX)
	{
		Vector3 normalized = (c - a).normalized;
		Vector3 vector = Vector3.Cross(Vector3.up, normalized);
		float magnitude = (c - a).magnitude;
		float yRotation = YRot(normalized);
		Material material = Pick(_lib.neon);
		Material mat = ((Realistic && _lib.lampCool != null) ? _lib.lampCool : material);
		Material mat2 = (Realistic ? DarkMetal : material);
		float num = roadWidth * 0.5f;
		int num2 = (alongX ? _nx : _nz);
		float num3 = _pitch - roadWidth;
		for (int i = 0; i < num2; i++)
		{
			float num4 = (alongX ? RoadX(i) : RoadZ(i)) + num;
			float[] array = new float[2]
			{
				25f,
				num3 - 25f
			};
			foreach (float num5 in array)
			{
				float num6 = num4 + num5;
				Vector3 vector2 = (alongX ? new Vector3(num6, 0f, a.z) : new Vector3(a.x, 0f, num6));
				for (int k = -1; k <= 1; k += 2)
				{
					Vector3 vector3 = vector2 + vector * ((float)k * (num + 1.2f)) + Vector3.up * 0.2f;
					b.AddBox(vector3 + Vector3.up * ((H - 0.2f) * 0.5f), new Vector3(1f, H - 0.2f, 1f), ConcreteMat);
					b.AddBox(vector3 + Vector3.up * 0.25f, new Vector3(1.3f, 0.5f, 1.3f), ConcreteMat);
					_streetSolid.AddBox(vector3 + Vector3.up * ((H - 0.2f) * 0.5f), new Vector3(1f, H - 0.2f, 1f));
					_streetSolid.AddBox(vector3 + Vector3.up * 0.25f, new Vector3(1.3f, 0.5f, 1.3f));
				}
				b.AddBox(vector2 + Vector3.up * (H - 0.45f), new Vector3(roadWidth + 4.4f, 1.1f, 1.3f), ConcreteMat, yRotation);
				b.AddBox(vector2 + Vector3.up * (H - 1.05f), new Vector3(roadWidth + 3.4f, 0.1f, 0.2f), mat, yRotation);
			}
		}
		for (int l = -1; l <= 1; l += 2)
		{
			Vector3 vector4 = (a + c) * 0.5f + vector * ((float)l * 1.9f) + Vector3.up * (H + 0.5f);
			b.AddBox(vector4, new Vector3(1.2f, 1f, magnitude), yRotation, ConcreteMat, ConcreteMat, DarkMetal, new Vector2(8f, 8f), Vector2.zero);
			b.AddBox(vector4 + Vector3.up * -0.55f, new Vector3(0.15f, 0.08f, magnitude), mat2, yRotation);
		}
		if (_trafficSystem == null)
		{
			return;
		}
		Vector3 vector5 = Vector3.up * (H + 1f);
		int num7 = _trafficSystem.AddLane(a + vector * 1.9f + vector5, c + vector * 1.9f + vector5);
		int num8 = _trafficSystem.AddLane(c - vector * 1.9f + vector5, a - vector * 1.9f + vector5);
		int[] array2 = new int[2] { num7, num8 };
		foreach (int num9 in array2)
		{
			float length = _trafficSystem.lanes[num9].length;
			for (int m = 0; m < 2; m++)
			{
				float num10 = ((float)m * 0.5f + Rand(0f, 0.3f)) * length;
				int neon = RandInt(0, _lib.neon.Length);
				for (int n = 0; n < 4; n++)
				{
					GameObject gameObject = Vehicle("Train", 1, neon);
					_trafficSystem.AddVehicle(gameObject.transform, num9, num10 - (float)n * 14.1f, 24f);
				}
			}
		}
	}

	private void BuildSearchlights()
	{
		if (searchlights <= 0 || _rooftops.Count == 0)
		{
			return;
		}
		_rooftops.Sort((Vector4 p, Vector4 q) => q.w.CompareTo(p.w));
		List<Vector3> list = new List<Vector3>();
		foreach (Vector4 rooftop in _rooftops)
		{
			if (list.Count >= searchlights)
			{
				break;
			}
			Vector3 vector = new Vector3(rooftop.x, rooftop.y, rooftop.z);
			bool flag = false;
			foreach (Vector3 item in list)
			{
				if ((item - vector).sqrMagnitude < 4900f)
				{
					flag = true;
				}
			}
			if (!flag)
			{
				list.Add(vector);
				Searchlight(vector + new Vector3(Rand(-2f, 2f), 0f, Rand(-2f, 2f)));
			}
		}
	}

	private void Searchlight(Vector3 p)
	{
		CityMeshBuilder cityMeshBuilder = new CityMeshBuilder();
		cityMeshBuilder.AddBox(p + Vector3.up * 0.6f, new Vector3(1.8f, 1.2f, 1.8f), DarkMetal);
		cityMeshBuilder.AddBox(p + Vector3.up * 1.5f, new Vector3(1.1f, 0.6f, 1.1f), _lib.lampCool);
		GameObject gameObject = Commit(cityMeshBuilder, "Searchlight", _fx, p);
		if (_coneMesh == null)
		{
			CityMeshBuilder cityMeshBuilder2 = new CityMeshBuilder();
			cityMeshBuilder2.AddCone(_lib.beam, 420f, 26f, 24);
			_coneMesh = cityMeshBuilder2.ToMesh("SearchlightBeam", out var _);
			if (!saveGeneratedObjects)
			{
				_coneMesh.hideFlags = HideFlags.DontSave;
			}
			_generatedAssets.Add(_coneMesh);
		}
		Transform transform = new GameObject("Beam Pivot").transform;
		transform.SetParent(gameObject.transform, worldPositionStays: false);
		transform.position = p + Vector3.up * 1.6f;
		transform.rotation = Quaternion.Euler(0f, Rand(0f, 360f), 0f) * Quaternion.Euler(Rand(10f, 28f), 0f, 0f);
		GameObject obj = new GameObject("Beam");
		obj.transform.SetParent(transform, worldPositionStays: false);
		obj.AddComponent<MeshFilter>().sharedMesh = _coneMesh;
		MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
		meshRenderer.sharedMaterial = _lib.beam;
		meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
		meshRenderer.receiveShadows = false;
		CitySpinner citySpinner = transform.gameObject.AddComponent<CitySpinner>();
		citySpinner.mode = CitySpinner.Mode.Sweep;
		citySpinner.sweepYaw = Rand(30f, 80f);
		citySpinner.sweepPitch = Rand(4f, 10f);
		citySpinner.sweepSpeed = Rand(0.12f, 0.3f);
		citySpinner.phase = Rand(0f, 10f);
	}

	private void BuildAtmosphere()
	{
		if (createMoonLight)
		{
			GameObject gameObject = new GameObject("Moonlight");
			gameObject.transform.SetParent(_lights, worldPositionStays: false);
			gameObject.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
			_moon = gameObject.AddComponent<Light>();
			_moon.type = LightType.Directional;
			_moon.color = (Realistic ? new Color(0.62f, 0.68f, 0.85f) : new Color(0.45f, 0.52f, 0.9f));
			_moon.intensity = (Realistic ? 0.3f : 0.5f);
			_moon.shadows = LightShadows.Soft;
			_moon.shadowStrength = 0.7f;
		}
		if (rain && _lib.rain != null)
		{
			CityRain.Create(_fx, _lib.rain, rainIntensity * (Realistic ? 0.7f : 1f));
		}
		GameObject obj = new GameObject("Camera Reflections");
		obj.transform.SetParent(_fx, worldPositionStays: false);
		obj.AddComponent<CityReflectionFollower>();
		obj.GetComponent<ReflectionProbe>().enabled = Application.isPlaying;
		if (applyEnvironment)
		{
			ApplyEnvironment();
		}
	}

	public void ApplyEnvironment()
	{
		CityMaterialLibrary cityMaterialLibrary = ((_lib != null) ? _lib : library);
		RenderSettings.fog = fogDensity > 0f;
		RenderSettings.fogMode = FogMode.ExponentialSquared;
		RenderSettings.ambientMode = AmbientMode.Trilight;
		if (Realistic && cityMaterialLibrary != null && cityMaterialLibrary.hdLook)
		{
			RenderSettings.fogDensity = Mathf.Min(fogDensity, 0.0014f);
			RenderSettings.fogColor = cityMaterialLibrary.hdFog;
			RenderSettings.ambientSkyColor = new Color(0.17f, 0.16f, 0.17f);
			RenderSettings.ambientEquatorColor = new Color(0.2f, 0.17f, 0.14f);
			RenderSettings.ambientGroundColor = new Color(0.06f, 0.052f, 0.045f);
		}
		else if (Realistic)
		{
			RenderSettings.fogDensity = Mathf.Min(fogDensity, 0.0015f);
			RenderSettings.fogColor = CityMaterialLibrary.RealHorizon;
			RenderSettings.ambientSkyColor = new Color(0.13f, 0.14f, 0.18f);
			RenderSettings.ambientEquatorColor = new Color(0.16f, 0.14f, 0.13f);
			RenderSettings.ambientGroundColor = new Color(0.05f, 0.045f, 0.04f);
		}
		else
		{
			RenderSettings.fogDensity = fogDensity;
			RenderSettings.fogColor = fogColor;
			RenderSettings.ambientSkyColor = new Color(0.26f, 0.2f, 0.46f);
			RenderSettings.ambientEquatorColor = new Color(0.2f, 0.11f, 0.28f);
			RenderSettings.ambientGroundColor = new Color(0.05f, 0.03f, 0.07f);
		}
		if (cityMaterialLibrary != null && cityMaterialLibrary.skybox != null)
		{
			RenderSettings.skybox = cityMaterialLibrary.skybox;
		}
		if (cityMaterialLibrary != null && cityMaterialLibrary.reflection != null)
		{
			RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
			RenderSettings.customReflectionTexture = cityMaterialLibrary.reflection;
			RenderSettings.reflectionIntensity = 1f;
		}
		if (_moon != null)
		{
			RenderSettings.sun = _moon;
		}
		Shader.SetGlobalVector("_CityStreetGlow", Realistic ? new Vector4(0.05f, 0.03f, 0.016f, 13f) : Vector4.zero);
		Shader.SetGlobalFloat("_CityWetness", rain ? 1f : 0.45f);
		CityGraphics.BaseFogDensity = (RenderSettings.fog ? RenderSettings.fogDensity : 0f);
	}

	private void FurnishMechanic(CityMeshBuilder b, Room r)
	{
		float w = r.W;
		float d = r.D;
		float num = 5f;
		Material m = Mt(new Color(0.11f, 0.115f, 0.125f), 0.1f, 0.55f);
		Material m2 = Mt(new Color(0.85f, 0.62f, 0.05f), 0.2f, 0.5f);
		Material material = Mt(new Color(0.55f, 0.05f, 0.04f), 0.4f, 0.55f);
		Material steelMat = SteelMat;
		Material material2 = Mt(new Color(0.05f, 0.05f, 0.055f), 0.5f, 0.4f);
		Material m3 = Mt(new Color(0.42f, 0.3f, 0.18f), 0f, 0.3f);
		Material m4 = Gl(MechanicOrange, 4.5f);
		Material m5 = Gl(new Color(0.95f, 0.97f, 1f), 3.5f);
		RBox(b, r, 0f, d * 0.5f, 0f, w - 0.1f, 0.012f, d - 0.1f, m, collide: false);
		float y = r.lift.y;
		float num2 = 6.4f;
		for (int i = -1; i <= 1; i += 2)
		{
			RBox(b, r, (float)i * 1.7f, y, 0.012f, 0.12f, 0.004f, num2, m2, collide: false);
		}
		RBox(b, r, 0f, y + num2 * 0.5f + 0.1f, 0.012f, 3.52f, 0.004f, 0.16f, m2, collide: false);
		for (int j = -1; j <= 1; j += 2)
		{
			RBox(b, r, (float)j * 2.35f, y, 0f, 0.38f, 3.7f, 0.38f, m2);
			RBox(b, r, (float)j * 2.35f, y, 0f, 0.7f, 0.06f, 0.7f, material2, collide: false);
			RBox(b, r, (float)j * 1.75f, y - 0.9f, 0.18f, 0.9f, 0.1f, 0.12f, steelMat, collide: false);
			RBox(b, r, (float)j * 1.75f, y + 0.9f, 0.18f, 0.9f, 0.1f, 0.12f, steelMat, collide: false);
		}
		RBox(b, r, 0f, y, 3.7f, 5.1f, 0.22f, 0.3f, m2, collide: false);
		float num3 = (0f - w) * 0.5f + 0.42f;
		for (int k = 0; k < 3; k++)
		{
			float num4 = 1.6f + (float)k * 1.35f;
			if (num4 > d - 2f)
			{
				break;
			}
			RBox(b, r, num3, num4, 0f, 0.7f, 1.05f, 1.2f, material);
			for (int l = 1; l < 5; l++)
			{
				RBox(b, r, num3 + 0.355f, num4, (float)l * 0.2f, 0.01f, 0.015f, 1.1f, material2, collide: false);
			}
			RBox(b, r, num3, num4, 1.05f, 0.72f, 0.03f, 1.22f, steelMat, collide: false);
		}
		RBox(b, r, (0f - w) * 0.18f, d - 0.45f, 0f, 3.6f, 0.92f, 0.75f, steelMat);
		RBox(b, r, (0f - w) * 0.18f, d - 0.06f, 1.2f, 3.6f, 1.3f, 0.03f, m3, collide: false);
		for (int n = 0; n < 7; n++)
		{
			RBox(b, r, (0f - w) * 0.18f - 1.5f + (float)n * 0.5f, d - 0.09f, 1.5f + (float)(n % 3) * 0.3f, 0.06f, 0.32f + (float)(n % 2) * 0.12f, 0.03f, material2, collide: false);
		}
		RBox(b, r, 0f, d - 0.05f, num - 0.9f, w - 0.6f, 0.07f, 0.03f, m4, collide: false);
		Material material3 = ((CityRuntimeMaterials.Tire != null) ? CityRuntimeMaterials.Tire : material2);
		for (int num5 = 0; num5 < 2; num5++)
		{
			Vector3 vector = r.P(w * 0.5f - 0.75f, 1.3f + (float)num5 * 0.85f, 0f);
			int num6 = 4 - num5;
			for (int num7 = 0; num7 < num6; num7++)
			{
				b.AddPrism(vector + Vector3.up * ((float)num7 * 0.25f), 0.34f, 0.24f, 10, material3, material3, Vector2.one, Vector2.zero);
			}
			r.colliders.Add(new Bounds(vector + Vector3.up * ((float)num6 * 0.125f), new Vector3(0.68f, (float)num6 * 0.25f, 0.68f)));
		}
		for (int num8 = 0; num8 < 2; num8++)
		{
			Vector3 vector2 = r.P(w * 0.5f - 0.6f, d - 0.7f - (float)num8 * 0.7f, 0f);
			b.AddPrism(vector2, 0.3f, 0.9f, 12, (num8 == 0) ? Mt(new Color(0.05f, 0.15f, 0.45f), 0.4f, 0.5f) : material, material2, Vector2.one, Vector2.zero);
			r.colliders.Add(new Bounds(vector2 + Vector3.up * 0.45f, new Vector3(0.6f, 0.9f, 0.6f)));
		}
		RBox(b, r, w * 0.5f - 0.7f, d * 0.5f + 0.6f, 0f, 0.6f, 0.8f, 0.9f, Mt(new Color(0.75f, 0.2f, 0.05f), 0.3f, 0.5f));
		float x = r.keeper.x;
		float y2 = r.keeper.y;
		RBox(b, r, x - 1f, y2, 0f, 0.6f, 1.05f, 2f, material2);
		RBox(b, r, x - 1f, y2, 1.05f, 0.72f, 0.05f, 2.1f, steelMat, collide: false);
		RBox(b, r, x - 1.32f, y2, 0.55f, 0.02f, 0.05f, 1.8f, m4, collide: false);
		Vector3 vector3 = r.faceCenter + r.right * r.doorX + Vector3.up * r.y0;
		b.AddBox(vector3 - r.n * 0.6f + Vector3.up * (r.doorH + 0.32f), AxisSize(r.right, r.n, r.doorW + 0.5f, 0.6f, 0.6f), DarkMetal);
		for (int num9 = -1; num9 <= 1; num9 += 2)
		{
			RBox(b, r, (float)num9 * 0.9f, y, num - 0.12f, 0.25f, 0.06f, num2 - 0.6f, m5, collide: false);
		}
		RLight(r, 0f, y, num - 0.5f, new Color(0.95f, 0.97f, 1f), 4.8f, Mathf.Max(w, d) * 0.8f);
		RLight(r, 0f, Mathf.Min(d - 1.5f, y + num2 * 0.5f + 1.2f), num - 0.6f, new Color(0.95f, 0.97f, 1f), 2.6f, Mathf.Max(w, d) * 0.6f);
		RLight(r, (0f - w) * 0.18f, d - 1.2f, 2.6f, new Color(1f, 0.75f, 0.5f), 2f, 6f);
		RLight(r, x - 0.6f, y2, 2.8f, MechanicOrange, 1.2f, 5f);
	}

	private void FinishMechanic(GameObject building, Room r)
	{
		Transform parent = building.transform;
		Vector3 vector = r.faceCenter + r.right * r.doorX + Vector3.up * r.y0;
		_doorways.Add(vector + r.right * 1.8f);
		_doorways.Add(vector - r.right * 1.8f);
		_driveways.Add(new Vector4(vector.x, vector.z, r.curb.x, r.curb.z));
		if (addColliders)
		{
			Vector3 vector2 = r.curb + r.n * 1.3f;
			Vector3 vector3 = r.curb + Vector3.up * 0.2f;
			Vector3 normalized = (vector3 - vector2).normalized;
			GameObject obj = new GameObject("Driveway Ramp");
			obj.transform.SetParent(parent, worldPositionStays: true);
			Quaternion quaternion = Quaternion.LookRotation(normalized, Vector3.up);
			obj.transform.SetPositionAndRotation((vector2 + vector3) * 0.5f - quaternion * Vector3.up * 0.15f, quaternion);
			obj.AddComponent<BoxCollider>().size = new Vector3(r.doorW + 1f, 0.3f, Vector3.Distance(vector2, vector3) + 0.02f);
		}
		MechanicShop.Create(parent, r.shopNumber, seed, r.P(r.keeper.x, r.keeper.y, 0f), r.keeperFacing, vector, r.n, Mathf.Clamp(r.faceWidth - 3f, 4.5f, 7.5f), r.P(0f, r.lift.y, 0f), Quaternion.LookRotation(r.fwd, Vector3.up));
	}

	private void ResetPosters()
	{
		_posterRoot = null;
		_posterCount = 0;
	}

	private BountyPoster AddPoster(Vector3 center, Vector3 outward, float height, PosterStyle style, System.Random r)
	{
		_posterCount++;
		return BountyPoster.Create(PosterRoot, center, outward, height, style, (float)r.NextDouble() * 120f);
	}

	private List<PosterSite> PlanPosterSites(Rect block, Vector2Int id, bool isCore)
	{
		List<PosterSite> list = new List<PosterSite>();
		if (!isCore)
		{
			return list;
		}
		System.Random random = new System.Random(seed * 211 + id.x * 7919 + id.y * 104729 + 5);
		ZoneId zoneId = ZoneOfBlock(id.x, id.y);
		float num = zoneId switch
		{
			ZoneId.Downtown => 0.45f, 
			ZoneId.Rich => 0.35f, 
			ZoneId.Slums => 0.3f, 
			_ => 0.15f, 
		};
		float num2 = ((zoneId == ZoneId.Slums) ? 0.3f : 0.55f);
		int num3 = ((random.NextDouble() < (double)num2) ? random.Next(4) : (-1));
		if (!wantedPosters)
		{
			num = 0f;
			num3 = -1;
		}
		bool flag = Realistic && zoneId == ZoneId.Downtown;
		Vector3 vector = new Vector3(block.center.x, 0.2f, block.center.y);
		for (int i = 0; i < 4; i++)
		{
			Vector3 vector2 = Normals[i];
			Vector3 vector3 = Vector3.Cross(vector2, Vector3.up);
			float num4 = ((i % 2 == 0) ? block.width : block.height);
			float num5 = ((i % 2 == 0) ? block.height : block.width);
			Vector3 vector4 = vector + vector2 * (num5 * 0.5f);
			int num6 = Mathf.Max(1, Mathf.FloorToInt((num4 - 10f) / 26f) + 1);
			float num7 = ((num6 > 1) ? ((num4 - 10f) / (float)(num6 - 1)) : 0f);
			if (num6 < 2)
			{
				continue;
			}
			List<float> list2 = new List<float>();
			for (int j = 0; j < num6 - 1; j++)
			{
				float[] array = new float[2] { 0.25f, 0.75f };
				foreach (float num8 in array)
				{
					float num9 = (0f - num4) * 0.5f + 5f + ((float)j + num8) * num7;
					if (Mathf.Abs(num9) < num4 * 0.5f - 13f)
					{
						list2.Add(num9);
					}
				}
			}
			if (list2.Count == 0)
			{
				continue;
			}
			for (int num10 = list2.Count - 1; num10 > 0; num10--)
			{
				int num11 = random.Next(num10 + 1);
				List<float> list3 = list2;
				int k = num10;
				List<float> list4 = list2;
				int index = num11;
				float value = list2[num11];
				float value2 = list2[num10];
				list3[k] = value;
				list4[index] = value2;
			}
			bool flag2 = i == num3;
			bool flag3 = random.NextDouble() < (double)num;
			foreach (float item in list2)
			{
				if (!flag2 && !flag3 && !flag)
				{
					break;
				}
				int num12 = (flag2 ? 1 : ((!flag3) ? 3 : ((zoneId == ZoneId.Slums) ? 2 : 0)));
				Vector3 vector5 = vector4 + vector3 * item - vector2 * num12 switch
				{
					2 => 3.3f, 
					1 => 1.55f, 
					_ => 1.15f, 
				};
				if (!NearDriveway(vector5, 3.5f) && !NearDoorway(vector5, (num12 == 1) ? 3.5f : 2.5f) && (num12 != 3 || !NearCurbObstacle(vector5, 2.5f)))
				{
					list.Add(new PosterSite
					{
						p = vector5,
						n = vector2,
						right = vector3,
						kind = num12
					});
					_doorways.Add(vector5);
					if (num12 == 1)
					{
						_doorways.Add(vector5 + vector3 * 1.8f);
						_doorways.Add(vector5 - vector3 * 1.8f);
					}
					switch (num12)
					{
					case 1:
						flag2 = false;
						break;
					default:
						flag3 = false;
						break;
					case 3:
						break;
					}
				}
			}
		}
		return list;
	}

	private void BuildPosterSites(CityMeshBuilder b, List<PosterSite> sites, Vector2Int id)
	{
		if (sites == null || sites.Count == 0)
		{
			return;
		}
		System.Random r = new System.Random(seed * 409 + id.x * 31 + id.y * 1009);
		foreach (PosterSite site in sites)
		{
			switch (site.kind)
			{
			case 0:
				Kiosk(b, site.p, site.n, site.right, r);
				break;
			case 1:
				BusShelter(b, site.p, site.n, site.right, r);
				break;
			case 2:
				WantedBoard(b, site.p, site.n, site.right, r);
				break;
			default:
				StreetTree(b, site.p, r);
				break;
			}
		}
	}

	private void Kiosk(CityMeshBuilder b, Vector3 p, Vector3 n, Vector3 right, System.Random r)
	{
		YRot(right);
		Material mat = DistrictMaterials.Glow(new Color(1f, 0.23f, 0.31f), 3.2f);
		Material mat2 = DistrictMaterials.Glow(new Color(0.5f, 0.83f, 0.96f), 2.2f);
		Material mat3 = DistrictMaterials.Lit(new Color(0.1f, 0.11f, 0.12f), 0.6f, 0.55f);
		b.AddBox(p + Vector3.up * 0.06f, AxisSize(right, n, 0.5f, 0.12f, 1.15f), ConcreteMat);
		b.AddBox(p + Vector3.up * 1.4f, AxisSize(right, n, 0.32f, 2.6f, 0.98f), mat3);
		b.AddBox(p + Vector3.up * 2.62f, AxisSize(right, n, 0.34f, 0.12f, 1f), mat);
		b.AddBox(p + Vector3.up * 0.32f, AxisSize(right, n, 0.34f, 0.04f, 1f), mat2);
		_solid.AddBox(p + Vector3.up * 1.35f, AxisSize(right, n, 0.36f, 2.7f, 1.02f));
		for (int i = -1; i <= 1; i += 2)
		{
			Vector3 vector = p + right * ((float)i * 0.165f) + Vector3.up * 1.55f;
			AddPoster(vector + right * ((float)i * 0.004f), right * i, 1.12f, PosterStyle.Screen, r);
		}
	}

	private void BusShelter(CityMeshBuilder b, Vector3 p, Vector3 n, Vector3 right, System.Random r)
	{
		Material mat = DistrictMaterials.Lit(new Color(0.16f, 0.17f, 0.18f), 0.75f, 0.5f);
		Material shelterGlass = ShelterGlass;
		Vector3 vector = p - n * 0.8f;
		float[] array = new float[2] { -2.1f, 2.1f };
		foreach (float num in array)
		{
			float[] array2 = new float[2] { -0.75f, 0.7f };
			foreach (float num2 in array2)
			{
				Vector3 center = p + right * num + n * num2 + Vector3.up * 1.275f;
				b.AddBox(center, new Vector3(0.08f, 2.55f, 0.08f), mat);
				_solid.AddBox(center, new Vector3(0.1f, 2.55f, 0.1f));
			}
		}
		b.AddBox(p + Vector3.up * 2.61f, AxisSize(right, n, 4.5f, 0.12f, 1.9000001f), mat);
		b.AddBox(p + n * 0.92f + Vector3.up * 2.57f, AxisSize(right, n, 4.5f, 0.2f, 0.06f), mat);
		b.AddBox(vector + n * 0.05f + Vector3.up * 1.375f, AxisSize(right, n, 4.1f, 2.2f, 0.02f), shelterGlass);
		b.AddBox(vector + n * 0.05f + Vector3.up * 1f, AxisSize(right, n, 4.2f, 0.05f, 0.04f), mat);
		_solid.AddBox(vector + n * 0.05f + Vector3.up * 1.275f, AxisSize(right, n, 4.2f, 2.55f, 0.1f));
		b.AddBox(vector + n * 0.32f + Vector3.up * 0.46f, AxisSize(right, n, 2.52f, 0.05f, 0.38f), DistrictMaterials.Lit(new Color(0.35f, 0.25f, 0.17f), 0f, 0.3f));
		for (int k = -1; k <= 1; k += 2)
		{
			b.AddBox(vector + n * 0.32f + right * ((float)k * 4.2f * 0.26f) + Vector3.up * 0.22f, AxisSize(right, n, 0.06f, 0.44f, 0.3f), mat);
		}
		_solid.AddBox(vector + n * 0.32f + Vector3.up * 0.25f, AxisSize(right, n, 2.52f, 0.5f, 0.4f));
		float num3 = ((r.NextDouble() < 0.5) ? (-1f) : 1f);
		Vector3 vector2 = p + right * (num3 * 2.1f) + Vector3.up * 1.3f;
		b.AddBox(vector2, AxisSize(right, n, 0.14f, 2f, 1.45f), mat);
		_solid.AddBox(vector2, AxisSize(right, n, 0.18f, 2f, 1.5f));
		AddPoster(vector2 + right * (num3 * 0.074f), right * num3, 1.6f, PosterStyle.Screen, r);
		AddPoster(vector2 - right * (num3 * 0.074f), -right * num3, 1.6f, PosterStyle.Screen, r);
		Vector3 vector3 = p + right * ((0f - num3) * 2.8f) + n * 0.75f;
		b.AddBox(vector3 + Vector3.up * 1.5f, new Vector3(0.06f, 3f, 0.06f), mat);
		b.AddBox(vector3 + Vector3.up * 2.75f, AxisSize(right, n, 0.04f, 0.45f, 0.5f), DistrictMaterials.Lit(new Color(0.1f, 0.35f, 0.7f), 0.2f, 0.5f));
		_solid.AddBox(vector3 + Vector3.up * 1.5f, new Vector3(0.1f, 3f, 0.1f));
		if (r.NextDouble() < 0.35)
		{
			AddPointLight(p + Vector3.up * 2.25f, new Color(0.85f, 0.92f, 1f), 1.2f, 5f, "Shelter Light");
		}
	}

	private void WantedBoard(CityMeshBuilder b, Vector3 p, Vector3 n, Vector3 right, System.Random r)
	{
		Material mat = DistrictMaterials.Lit(new Color(0.42f, 0.33f, 0.22f), 0f, 0.15f);
		Material mat2 = DistrictMaterials.Lit(new Color(0.22f, 0.17f, 0.12f), 0f, 0.15f);
		float[] array = new float[2] { -0.99f, 0.99f };
		foreach (float num in array)
		{
			b.AddBox(p + right * num + Vector3.up * 1.15f, new Vector3(0.1f, 2.3f, 0.1f), mat2);
		}
		b.AddBox(p + n * 0.07f + Vector3.up * 1.55f, AxisSize(right, n, 2.2f, 1.25f, 0.04f), mat);
		_solid.AddBox(p + Vector3.up * 1.15f, AxisSize(right, n, 2.2f, 2.3f, 0.2f));
		for (int j = 0; j < 3; j++)
		{
			float num2 = (float)(j - 1) * 0.68f + (float)(r.NextDouble() - 0.5) * 0.06f;
			AddPoster(p + n * 0.095f + right * num2 + Vector3.up * (1.55f + (float)(r.NextDouble() - 0.5) * 0.08f), n, 0.82f, PosterStyle.Paper, r);
		}
		AddPoster(p + n * 0.045f + Vector3.up * 1.55f, -n, 0.82f, PosterStyle.Paper, r);
	}

	private bool NearCurbObstacle(Vector3 p, float radius)
	{
		foreach (Vector3 curbObstacle in _curbObstacles)
		{
			float num = curbObstacle.x - p.x;
			float num2 = curbObstacle.z - p.z;
			if (num * num + num2 * num2 < radius * radius)
			{
				return true;
			}
		}
		return false;
	}

	private void StreetTree(CityMeshBuilder b, Vector3 p, System.Random r)
	{
		Material mat = DistrictMaterials.Lit(new Color(0.07f, 0.07f, 0.07f), 0.7f);
		Material mat2 = DistrictMaterials.Lit(new Color(0.12f, 0.09f, 0.07f), 0f, 0.05f);
		Material side = DistrictMaterials.Lit(new Color(0.2f, 0.16f, 0.12f), 0f, 0.15f);
		Material material = DistrictMaterials.Lit((r.NextDouble() < 0.5) ? new Color(0.13f, 0.25f, 0.1f) : new Color(0.17f, 0.28f, 0.11f), 0f, 0.2f);
		b.AddBox(p + Vector3.up * 0.005f, new Vector3(1.4f, 0.01f, 1.4f), mat2);
		b.AddBox(p + Vector3.up * 0.015f, new Vector3(1.3f, 0.02f, 1.3f), mat);
		float num = 0.85f + (float)r.NextDouble() * 0.35f;
		float num2 = 3.1f * num;
		if (HDTrees)
		{
			float num3 = (float)r.NextDouble();
			float num4 = (float)r.NextDouble();
			AddTree(CityTrees.Species.Street, Mathf.FloorToInt(num3 * 4f), p, num4 * 360f, num);
			_solid.AddPrism(p, 0.2f * num, num2, 6);
		}
		else
		{
			b.AddPrism(p, 0.13f * num, num2, 7, side, null, Vector2.one, Vector2.zero);
			float num5 = 1.7f * num;
			b.AddPrism(p + Vector3.up * (num2 - 0.4f), num5, num5 * 0.85f, 9, material, material, new Vector2(2f, 2f), Vector2.zero, (float)r.NextDouble());
			b.AddPrism(p + Vector3.up * (num2 - 0.4f + num5 * 0.85f), num5 * 0.72f, num5 * 0.7f, 9, material, material, new Vector2(2f, 2f), Vector2.zero, (float)r.NextDouble());
			b.AddPrism(p + Vector3.up * (num2 - 0.4f + num5 * 1.55f), num5 * 0.38f, num5 * 0.4f, 7, material, material, new Vector2(2f, 2f), Vector2.zero);
			_solid.AddPrism(p, 0.2f * num, num2, 6);
		}
	}

	private void WallPosters(Tier t, bool[] street, Room room)
	{
		if (!wantedPosters || t.round || _houseStyle)
		{
			return;
		}
		for (int i = 0; i < 4; i++)
		{
			if (!street[i] || (room != null && i == room.dir))
			{
				continue;
			}
			Face(t, i, out var center, out var normal, out var right, out var width);
			if (width < 7f)
			{
				continue;
			}
			Vector2Int vector2Int = new Vector2Int(Mathf.RoundToInt(center.x * 2f) + 17, Mathf.RoundToInt(center.z * 2f) - 5);
			float num = Hash01(vector2Int);
			if (num > 0.34f)
			{
				continue;
			}
			float num2 = ((Hash01(vector2Int + new Vector2Int(3, 9)) < 0.5f) ? (-1f) : 1f) * (Realistic ? (width * 0.5f - 0.175f) : (width * 0.5f - 0.3f));
			float num3 = (Realistic ? 0.112f : 0.012f);
			Vector3 vector = center + right * num2 + normal * num3 + Vector3.up * (t.y0 + 1.62f);
			if (!NearDoorway(vector, 1.6f))
			{
				System.Random random = new System.Random(vector2Int.x * 7919 + vector2Int.y * 31 + seed);
				AddPoster(vector, normal, 0.6f, PosterStyle.Paper, random);
				if (num < 0.12f)
				{
					AddPoster(vector + Vector3.up * 0.68f + right * (float)(random.NextDouble() - 0.5) * 0.04f, normal, 0.6f, PosterStyle.Paper, random);
				}
			}
		}
	}

	private void PoliceWantedScreens(Transform parent, Vector3 door, Vector3 n, Vector3 right, float faceWidth)
	{
		if (wantedPosters)
		{
			System.Random r = new System.Random(seed * 13 + Mathf.RoundToInt(door.x) * 7 + Mathf.RoundToInt(door.z));
			CityMeshBuilder cityMeshBuilder = new CityMeshBuilder();
			Material mat = DistrictMaterials.Lit(new Color(0.08f, 0.09f, 0.1f), 0.6f, 0.5f);
			Material mat2 = DistrictMaterials.Glow(new Color(0.3f, 0.55f, 1f), 3f);
			float num = Mathf.Min(2.65f, faceWidth * 0.5f - 1f);
			for (int i = -1; i <= 1; i += 2)
			{
				Vector3 vector = door + right * ((float)i * num) + Vector3.up * 1.75f;
				cityMeshBuilder.AddBox(vector + n * 0.05f, AxisSize(right, n, 1.15f, 1.6f, 0.1f), mat);
				cityMeshBuilder.AddBox(vector + n * 0.06f + Vector3.up * 0.86f, AxisSize(right, n, 1.15f, 0.08f, 0.1f), mat2);
				AddPoster(vector + n * 0.104f, n, 1.4f, PosterStyle.Screen, r);
			}
			Commit(cityMeshBuilder, "Most Wanted Screens", parent, Vector3.zero, castShadows: false);
		}
	}

	private void ChooseServiceBlocks(List<Vector2Int> usable)
	{
		List<Vector2Int> free = new List<Vector2Int>();
		foreach (Vector2Int item in usable)
		{
			if (!_interiorBlocks.Contains(item))
			{
				free.Add(item);
			}
		}
		List<Vector2Int> chosen = new List<Vector2Int>();
		if (_spawnBlock.x >= 0)
		{
			chosen.Add(_spawnBlock);
		}
		if (publicGarages > 0)
		{
			Pick(publicGarages + 2, RoomKind.Garage, firstNearHome: true);
		}
		if (dealerships > 0)
		{
			Pick(dealerships + 1, RoomKind.Dealership, firstNearHome: false);
		}
		if (mechanicShops > 0)
		{
			Pick(mechanicShops + 1, RoomKind.Mechanic, firstNearHome: false);
		}
		void Pick(int count, RoomKind kind, bool firstNearHome)
		{
			for (int i = 0; i < count; i++)
			{
				if (free.Count <= 0)
				{
					break;
				}
				int index = -1;
				float num = float.MinValue;
				for (int j = 0; j < free.Count; j++)
				{
					Vector2Int vector2Int = free[j];
					float num2;
					if (i == 0 && firstNearHome && _spawnBlock.x >= 0)
					{
						num2 = 0f - Vector2Int.Distance(vector2Int, _spawnBlock);
					}
					else
					{
						num2 = float.MaxValue;
						foreach (Vector2Int item2 in chosen)
						{
							num2 = Mathf.Min(num2, Vector2Int.Distance(vector2Int, item2));
						}
						if (chosen.Count == 0)
						{
							num2 = 0f;
						}
					}
					num2 += Hash01(vector2Int * 13 + new Vector2Int(5, 2)) * 0.3f;
					if (num2 > num)
					{
						num = num2;
						index = j;
					}
				}
				Vector2Int vector2Int2 = free[index];
				free.RemoveAt(index);
				chosen.Add(vector2Int2);
				_serviceBlocks[vector2Int2] = kind;
				_interiorBlocks.Add(vector2Int2);
			}
		}
	}

	private bool MonorailFace(int bi, int bj, int dir)
	{
		return dir switch
		{
			0 => _monorailRoadsZ.Contains(bj), 
			2 => _monorailRoadsZ.Contains(bj + 1), 
			1 => _monorailRoadsX.Contains(bi + 1), 
			_ => _monorailRoadsX.Contains(bi), 
		};
	}

	private bool CurbBlocked(Vector3 curb, float radius)
	{
		foreach (Vector3 curbObstacle in _curbObstacles)
		{
			float num = curbObstacle.x - curb.x;
			float num2 = curbObstacle.z - curb.z;
			if (num * num + num2 * num2 < radius * radius)
			{
				return true;
			}
		}
		return false;
	}

	private Room PlanService(Tier t, bool[] street, RoomKind kind)
	{
		bool flag = kind == RoomKind.Garage;
		bool flag2 = kind == RoomKind.Mechanic;
		bool flag3 = flag || flag2;
		int num = (flag ? 1 : (flag2 ? 2 : 0));
		if (_serviceMade[num] >= (flag ? publicGarages : (flag2 ? mechanicShops : dealerships)))
		{
			return null;
		}
		float num2 = (flag ? 9.4f : (flag2 ? 10.5f : 14.6f));
		float num3 = (flag ? 11.4f : (flag2 ? 11.5f : 10.5f));
		float num4 = (flag3 ? 14f : 9f);
		int x = _currentBlock.x;
		int y = _currentBlock.y;
		float num5 = roadWidth * 0.5f;
		Rect rect = Rect.MinMaxRect(RoadX(x) + num5, RoadZ(y) + num5, RoadX(x + 1) - num5, RoadZ(y + 1) - num5);
		Vector3 vector = new Vector3(rect.center.x, 0f, rect.center.y);
		List<int> list = new List<int>();
		list.Add(0);
		list.Add(1);
		list.Add(2);
		list.Add(3);
		list.Sort((int p, int q) => ((q % 2 == 0) ? t.size.x : t.size.y).CompareTo((p % 2 == 0) ? t.size.x : t.size.y));
		foreach (int item in list)
		{
			if (!street[item] || (flag3 && MonorailFace(x, y, item)))
			{
				continue;
			}
			Face(t, item, out var center, out var normal, out var right, out var width);
			float num6 = ((item % 2 == 0) ? t.size.y : t.size.x);
			float num7 = width - 0.6f;
			if (num7 < num2 || num6 - 0.6f < num3)
			{
				continue;
			}
			float num8 = Mathf.Min(num7, flag ? 11.5f : (flag2 ? 14f : 20f));
			float num9 = Mathf.Min(num6 - 0.6f, flag ? 12.5f : (flag2 ? 13f : 15f));
			float num10 = Vector3.Dot(center - vector, right);
			float num11 = ((item % 2 == 0) ? rect.width : rect.height) * 0.5f;
			float num12 = Mathf.Max((0f - num7) * 0.5f + num8 * 0.5f, 0f - (num11 - num4) - num10);
			float num13 = Mathf.Min(num7 * 0.5f - num8 * 0.5f, num11 - num4 - num10);
			if (num12 > num13)
			{
				continue;
			}
			float num14 = Mathf.Clamp(0f, num12, num13);
			Vector3 vector2 = center + right * num14;
			float num15 = item switch
			{
				0 => vector2.z - rect.yMin, 
				1 => rect.xMax - vector2.x, 
				2 => rect.yMax - vector2.z, 
				_ => vector2.x - rect.xMin, 
			};
			Vector3 vector3 = vector2 + normal * num15;
			vector3.y = 0f;
			if (!flag3 || !CurbBlocked(vector3, 4.2f))
			{
				Room room = new Room
				{
					kind = kind,
					dir = item,
					faceCenter = center,
					n = normal,
					right = right,
					faceWidth = width,
					fwd = -normal,
					depth = num6
				};
				room.y0 = t.y0;
				room.yC = t.y0 + 5f;
				room.x0 = num14 - num8 * 0.5f;
				room.x1 = num14 + num8 * 0.5f;
				room.z1 = 0.3f + num9;
				room.doorX = num14;
				room.curb = vector3;
				if (flag)
				{
					room.doorW = 4.4f;
					room.doorH = 3.3f;
					room.liftSize = new Vector2(3.2f, 6f);
					room.lift = new Vector2(0f, 1.1f + room.liftSize.y * 0.5f);
					room.terminal = new Vector2((0f - num8) * 0.5f + 0.55f, 2.4f);
				}
				else if (flag2)
				{
					room.doorW = 4.6f;
					room.doorH = 3.6f;
					room.lift = new Vector2(0f, Mathf.Min(4.1f, num9 - 4.2f));
					room.keeper = new Vector2(num8 * 0.5f - 1.3f, Mathf.Max(room.lift.y + 2.6f, num9 - 2.4f));
					room.keeperFacing = (room.n * 0.55f - room.right).normalized;
				}
				else
				{
					room.deliveryPos = vector3 + normal * 1.4f;
					room.deliveryRot = Quaternion.LookRotation(Vector3.Cross(Vector3.up, normal), Vector3.up);
					room.keeper = new Vector2(0f, num9 - 1.05f);
					room.keeperFacing = normal;
					float y2 = Mathf.Min(num9 * 0.43f, num9 - 5.4f);
					float num16 = Mathf.Clamp(num8 * 0.27f, 4.1f, num8 * 0.5f - 3.2f);
					room.showCars.Add(new Vector2(0f - num16, y2));
					room.showCars.Add(new Vector2(num16, y2));
				}
				room.shopNumber = _serviceMade[num]++;
				_shopSignDir = item;
				_blockHasInterior = true;
				return room;
			}
		}
		return null;
	}

	private void GarageFloor(CityMeshBuilder b, Room r, float xMin, float zMin, float xMax, float zMax)
	{
		Material floor = ((Props != null && Props.concreteSmooth != null) ? Props.concreteSmooth : ConcreteMat);
		Rect rect = LiftRect(r);
		_blockHole = rect;
		_groundHoles.Add(rect);
		float y = r.y0 + 0.01f;
		Q(xMin, zMin, rect.xMin, zMax);
		Q(rect.xMax, zMin, xMax, zMax);
		Q(rect.xMin, zMin, rect.xMax, rect.yMin);
		Q(rect.xMin, rect.yMax, rect.xMax, zMax);
		void Q(float x0, float z0, float x1, float z1)
		{
			if (x1 - x0 > 0.01f && z1 - z0 > 0.01f)
			{
				FloorQuad(b, floor, x0, z0, x1, z1, y, 3f);
			}
		}
	}

	private static Rect LiftRect(Room r)
	{
		Vector3 vector = r.P(r.lift.x - r.liftSize.x * 0.5f, r.lift.y - r.liftSize.y * 0.5f, 0f);
		Vector3 vector2 = r.P(r.lift.x + r.liftSize.x * 0.5f, r.lift.y + r.liftSize.y * 0.5f, 0f);
		return Rect.MinMaxRect(Mathf.Min(vector.x, vector2.x), Mathf.Min(vector.z, vector2.z), Mathf.Max(vector.x, vector2.x), Mathf.Max(vector.z, vector2.z));
	}

	private void ShowroomWindow(CityMeshBuilder b, Room r, Vector3 fc, Vector3 n, Vector3 right, Vector4 win)
	{
		CityRuntimeMaterials.Ensure();
		float yRotation = YRot(n);
		float num = win.y - win.x;
		float num2 = win.w - win.z;
		float num3 = (win.x + win.y) * 0.5f;
		float num4 = (win.z + win.w) * 0.5f;
		Vector3 vector = fc + right * num3 + Vector3.up * num4;
		AddPanel(b, CityRuntimeMaterials.GlassClear, vector - n * 0.12f, n, num, num2, Vector2.zero, Vector2.one);
		AddPanel(b, CityRuntimeMaterials.GlassClear, vector - n * 0.13f, -n, num, num2, Vector2.zero, Vector2.one);
		b.AddBox(vector - n * 0.15f + Vector3.up * (num2 * 0.5f + 0.05f), new Vector3(num + 0.2f, 0.1f, 0.4f), DarkMetal, yRotation);
		b.AddBox(vector - n * 0.15f - Vector3.up * (num2 * 0.5f + 0.05f), new Vector3(num + 0.2f, 0.1f, 0.44f), DarkMetal, yRotation);
		for (int i = -1; i <= 1; i += 2)
		{
			b.AddBox(vector - n * 0.15f + right * ((float)i * (num * 0.5f + 0.05f)), new Vector3(0.1f, num2, 0.4f), DarkMetal, yRotation);
		}
		int num5 = Mathf.Max(1, Mathf.RoundToInt(num / 2.4f));
		for (int j = 1; j < num5; j++)
		{
			b.AddBox(vector - n * 0.12f + right * ((0f - num) * 0.5f + num * (float)j / (float)num5), new Vector3(0.07f, num2, 0.09f), DarkMetal, yRotation);
		}
		r.colliders.Add(new Bounds(vector - n * 0.15f, AxisSize(right, n, num, num2, 0.3f)));
	}

	private void FurnishDealership(CityMeshBuilder b, Room r)
	{
		float w = r.W;
		float d = r.D;
		float num = 5f;
		Material material = _lib.neon[2 % _lib.neon.Length];
		Material material2 = ((Props != null && Props.brushedSteel != null) ? Props.brushedSteel : DarkMetal);
		Material m = ((Props != null && Props.chrome != null) ? Props.chrome : material2);
		foreach (Vector2 showCar in r.showCars)
		{
			b.AddPrism(r.P(showCar.x, showCar.y, 0f), 2.95f, 0.1f, 40, material2, DarkMetal, new Vector2(2f, 2f), Vector2.zero);
			b.AddPrism(r.P(showCar.x, showCar.y, 0.1f), 3f, 0.025f, 40, material, null, Vector2.one, Vector2.zero);
			RCollider(r, showCar.x, showCar.y, 0f, 4.1f, 0.125f, 4.1f);
			RLight(r, showCar.x, showCar.y, num - 0.6f, new Color(0.95f, 0.97f, 1f), 3.2f, 7f);
		}
		float num2 = r.keeper.y - 0.9f;
		RBox(b, r, 0f, num2, 0f, 2.6f, 0.76f, 0.75f, material2);
		RBox(b, r, 0f, num2 - 0.38f, 0.1f, 2.62f, 0.05f, 0.02f, material, collide: false);
		RBox(b, r, 0f, num2, 0.76f, 2.75f, 0.05f, 0.85f, m, collide: false);
		RBox(b, r, 0.75f, num2 + 0.15f, 0.81f, 0.6f, 0.38f, 0.04f, DarkMetal, collide: false);
		(Vector2, Vector2) tuple = AdCell(_irng);
		AddPanel(b, IPick(_lib.billboards), r.P(0.75f, num2 + 0.12f, 1f), -r.fwd, 0.55f, 0.32f, tuple.Item1, tuple.Item2);
		for (int i = -1; i <= 1; i += 2)
		{
			RBox(b, r, (float)i * 0.7f, num2 - 1f, 0f, 0.5f, 0.46f, 0.5f, Fabric(3), collide: false);
			RBox(b, r, (float)i * 0.7f, num2 - 1.22f, 0.46f, 0.5f, 0.5f, 0.07f, Fabric(3), collide: false);
			RCollider(r, (float)i * 0.7f, num2 - 1.05f, 0f, 0.55f, 0.95f, 0.55f);
		}
		float num3 = Mathf.Min(w - 3f, 7f);
		RBox(b, r, 0f, d - 0.06f, 1.7f, num3 + 0.3f, 2.3f, 0.06f, DarkMetal, collide: false);
		Poster(b, r, 0f, d - 0.1f, 2.85f, -r.fwd, num3, 2f);
		RBox(b, r, 0f, d - 0.1f, 4.1f, num3 + 0.3f, 0.05f, 0.05f, material, collide: false);
		for (int j = -1; j <= 1; j += 2)
		{
			RBox(b, r, (float)j * (w * 0.5f - 0.04f), d * 0.6f, 0.9f, 0.04f, 2.6f, Mathf.Min(d * 0.6f, 6f), material2, collide: false);
			Poster(b, r, (float)j * (w * 0.5f - 0.07f), d * 0.6f, 2.2f, (j < 0) ? r.right : (-r.right), Mathf.Min(d * 0.5f, 4.8f), 1.8f);
		}
		Material lampCool = _lib.lampCool;
		for (float num4 = 1.5f; num4 < d - 0.8f; num4 += 2.6f)
		{
			RBox(b, r, 0f, num4, num - 0.06f, w - 1.4f, 0.05f, 0.22f, lampCool, collide: false);
		}
		CeilingNeon(b, r, material);
		RLight(r, 0f, d * 0.5f, num - 0.7f, new Color(0.92f, 0.96f, 1f), 5f, Mathf.Max(w, d) * 0.8f);
		RLight(r, 0f, num2, 2.6f, new Color(1f, 0.92f, 0.82f), 2.2f, 4f);
		Vector3 vector = r.deliveryRot * Vector3.forward;
		Vector3 n = r.n;
		Vector3 deliveryPos = r.deliveryPos;
		float num5 = 3.4f;
		float num6 = 1.25f;
		Vector3 vector2 = deliveryPos - vector * num5 - n * num6;
		Vector3 vector3 = deliveryPos + vector * num5 - n * num6;
		Vector3 vector4 = deliveryPos + vector * num5 + n * num6;
		Vector3 vector5 = deliveryPos - vector * num5 + n * num6;
		Line(vector2, vector3, 0.15f);
		Line(vector3, vector4, 0.15f);
		Line(vector4, vector5, 0.15f);
		Line(vector5, vector2, 0.15f);
		for (float num7 = 0f - num5 + 0.8f; num7 < num5 - 0.6f; num7 += 1.1f)
		{
			Line(deliveryPos + vector * num7 - n * (num6 - 0.1f), deliveryPos + vector * (num7 + 0.9f) + n * (num6 - 0.1f), 0.12f);
		}
		void Line(Vector3 from, Vector3 to, float width)
		{
			Vector3 normalized = (to - from).normalized;
			Vector3 vector6 = Vector3.Cross(Vector3.up, normalized) * (width * 0.5f);
			Vector3 vector7 = from - vector6;
			Vector3 vector8 = from + vector6;
			Vector3 c = to + vector6;
			Vector3 vector9 = to - vector6;
			vector7.y = (vector8.y = (c.y = (vector9.y = 0.014f)));
			if (Vector3.Cross(vector9 - vector7, vector8 - vector7).y > 0f)
			{
				b.AddQuad(PaintYellowMat, vector7, vector8, c, vector9);
			}
			else
			{
				b.AddQuad(PaintYellowMat, vector7, vector9, c, vector8);
			}
		}
	}

	private void FurnishGarage(CityMeshBuilder b, Room r)
	{
		float w = r.W;
		float d = r.D;
		float num = 5f;
		Material material = ((Props != null && Props.blackMetal != null) ? Props.blackMetal : DarkMetal);
		Material m = ((Props != null && Props.metalPanels != null) ? Props.metalPanels : DarkMetal);
		Material material2 = ((Props != null && Props.concreteDark != null) ? Props.concreteDark : ConcreteMat);
		Material paintYellowMat = PaintYellowMat;
		Material lampCool = _lib.lampCool;
		Material m2 = _lib.neon[0];
		Rect rect = LiftRect(r);
		float y = r.y0 - 0.2f;
		float y2 = r.y0 - 3.6f;
		Vector3[] array = new Vector3[4]
		{
			new Vector3(rect.xMin, y2, rect.yMin),
			new Vector3(rect.xMax, y2, rect.yMin),
			new Vector3(rect.xMax, y2, rect.yMax),
			new Vector3(rect.xMin, y2, rect.yMax)
		};
		Vector3[] array2 = new Vector3[4]
		{
			new Vector3(rect.xMin, y, rect.yMin),
			new Vector3(rect.xMax, y, rect.yMin),
			new Vector3(rect.xMax, y, rect.yMax),
			new Vector3(rect.xMin, y, rect.yMax)
		};
		for (int i = 0; i < 4; i++)
		{
			int num2 = (i + 1) % 4;
			b.AddQuad(material2, array[num2], array[i], array2[i], array2[num2]);
		}
		b.AddQuad(material2, array[0], array[1], array[2], array[3]);
		Vector3 vector = r.P(r.lift.x, r.lift.y, 0f);
		float x = r.liftSize.x;
		float y3 = r.liftSize.y;
		RBox(b, r, r.lift.x, r.lift.y - y3 * 0.5f - 0.12f, 0f, x + 0.48f, 0.012f, 0.24f, paintYellowMat, collide: false);
		RBox(b, r, r.lift.x, r.lift.y + y3 * 0.5f + 0.12f, 0f, x + 0.48f, 0.012f, 0.24f, paintYellowMat, collide: false);
		for (int j = -1; j <= 1; j += 2)
		{
			RBox(b, r, r.lift.x + (float)j * (x * 0.5f + 0.12f), r.lift.y, 0f, 0.24f, 0.012f, y3, paintYellowMat, collide: false);
		}
		AddPointLight(vector + Vector3.down * 3.1999998f, new Color(1f, 0.75f, 0.4f), 1.6f, 4.5f, "Garage Pit Light", 10.5f);
		for (int k = -1; k <= 1; k += 2)
		{
			RBox(b, r, (float)k * (x * 0.5f + 0.35f), 0.55f, 0f, 0.1f, 0.012f, 0.9f, paintYellowMat, collide: false);
		}
		for (int l = -1; l <= 1; l += 2)
		{
			RBox(b, r, (float)l * (w * 0.5f - 0.03f), d * 0.5f, 0f, 0.04f, 2.2f, d - 0.2f, m, collide: false);
			RBox(b, r, (float)l * (w * 0.5f - 0.06f), d * 0.5f, 0.7f, 0.03f, 0.3f, d - 0.2f, paintYellowMat, collide: false);
			RBox(b, r, (float)l * (w * 0.5f - 0.35f), d - 0.35f, 0f, 0.6f, num, 0.6f, material2);
			RBox(b, r, (float)l * (w * 0.5f - 0.35f), d - 0.35f, 0f, 0.62f, 1f, 0.62f, paintYellowMat, collide: false);
		}
		RBox(b, r, 0f, d - 0.03f, 0f, w - 1.4f, 2.2f, 0.04f, m, collide: false);
		RBox(b, r, 0f, d - 0.08f, 2.6f, 3.6f, 0.9f, 0.06f, DarkMetal, collide: false);
		(Vector2, Vector2) tuple = GlyphRow(4, _irng);
		AddPanel(b, _lib.signs[2 % _lib.signs.Length], r.P(0f, d - 0.12f, 3.05f), -r.fwd, 3.3f, 0.7f, tuple.Item1, tuple.Item2);
		RBox(b, r, 0f, d - 0.1f, 3.6f, w - 1.4f, 0.05f, 0.05f, m2, collide: false);
		Poster(b, r, w * 0.5f - 0.06f, 2.6f, 2.5f, -r.right, 1.4f, 1f);
		Vector2 terminal = r.terminal;
		RBox(b, r, terminal.x, terminal.y, 0f, 0.5f, 1.05f, 0.45f, material);
		RBox(b, r, terminal.x + 0.05f, terminal.y, 1.05f, 0.5f, 0.42f, 0.5f, DarkMetal, collide: false);
		(Vector2, Vector2) tuple2 = AdCell(_irng);
		AddPanel(b, IPick(_lib.billboards), r.P(terminal.x + 0.31f, terminal.y, 1.27f), r.right, 0.42f, 0.32f, tuple2.Item1, tuple2.Item2);
		RBox(b, r, terminal.x + 0.3f, terminal.y, 1.52f, 0.04f, 0.04f, 0.5f, m2, collide: false);
		for (float num3 = 1.4f; num3 < d - 0.6f; num3 += 2.8f)
		{
			for (int n = -1; n <= 1; n += 2)
			{
				RBox(b, r, (float)n * w * 0.22f, num3, num - 0.12f, 0.16f, 0.06f, 1.6f, lampCool, collide: false);
				RBox(b, r, (float)n * w * 0.22f, num3, num - 0.06f, 0.06f, 0.06f, 0.06f, material, collide: false);
			}
		}
		RLight(r, 0f, d * 0.35f, num - 0.7f, new Color(0.85f, 0.95f, 1f), 4f, Mathf.Max(w, d) * 0.8f);
		RLight(r, 0f, d * 0.8f, num - 0.7f, new Color(0.85f, 0.95f, 1f), 3f, Mathf.Max(w, d) * 0.6f);
		RLight(r, terminal.x + 0.6f, terminal.y, 1.8f, new Color(0.3f, 0.6f, 1f), 1.2f, 3f);
		Vector3 vector2 = r.faceCenter + r.right * r.doorX;
		Vector3 vector3 = r.curb + r.n * 1.3f;
		float num4 = r.doorW * 0.5f + 0.5f;
		Vector3 vector4 = vector3 - r.right * num4;
		vector4.y = 0.006f;
		Vector3 vector5 = vector3 + r.right * num4;
		vector5.y = 0.006f;
		Vector3 c = r.curb + r.right * num4;
		c.y = 0.206f;
		Vector3 vector6 = r.curb - r.right * num4;
		vector6.y = 0.206f;
		if (Vector3.Cross(vector6 - vector4, vector5 - vector4).y > 0f)
		{
			b.AddQuad(material2, vector4, vector5, c, vector6);
		}
		else
		{
			b.AddQuad(material2, vector4, vector6, c, vector5);
		}
		Vector3 vector7 = vector2 - r.right * (r.doorW * 0.5f);
		vector7.y = 0.212f;
		for (int num5 = -1; num5 <= 1; num5 += 2)
		{
			Vector3 vector8 = vector2 + r.right * ((float)num5 * r.doorW * 0.5f);
			vector8.y = 0.212f;
			Vector3 vector9 = r.curb + r.right * ((float)num5 * r.doorW * 0.5f);
			vector9.y = 0.212f;
			b.AddBox((vector8 + vector9) * 0.5f, AxisSize(r.n, r.right, Vector3.Distance(vector8, vector9), 0.01f, 0.12f), paintYellowMat);
		}
		Vector3 center = vector2 + r.n * 0.25f + Vector3.up * (r.y0 + r.doorH + 0.45f);
		b.AddBox(center, AxisSize(r.right, r.n, r.doorW + 0.6f, 0.5f, 0.5f), material);
	}

	private void FinishService(GameObject building, Room r)
	{
		Transform parent = building.transform;
		Vector3 vector = r.faceCenter + r.right * r.doorX + Vector3.up * r.y0;
		if (r.kind == RoomKind.Dealership)
		{
			List<Vector3> list = new List<Vector3>();
			foreach (Vector2 showCar in r.showCars)
			{
				list.Add(r.P(showCar.x, showCar.y, 0.125f));
			}
			CarDealership.Create(parent, r.shopNumber, seed, r.P(r.keeper.x, r.keeper.y, 0f), r.keeperFacing, vector, r.n, Mathf.Clamp(r.faceWidth - 3f, 4f, 8f), r.deliveryPos, r.deliveryRot, list, YRot(r.right));
			return;
		}
		_doorways.Add(vector + r.right * 1.7f);
		_doorways.Add(vector - r.right * 1.7f);
		_driveways.Add(new Vector4(vector.x, vector.z, r.curb.x, r.curb.z));
		if (addColliders)
		{
			Vector3 vector2 = r.curb + r.n * 1.3f;
			Vector3 vector3 = r.curb + Vector3.up * 0.2f;
			Vector3 normalized = (vector3 - vector2).normalized;
			GameObject obj = new GameObject("Driveway Ramp");
			obj.transform.SetParent(parent, worldPositionStays: true);
			Quaternion quaternion = Quaternion.LookRotation(normalized, Vector3.up);
			obj.transform.SetPositionAndRotation((vector2 + vector3) * 0.5f - quaternion * Vector3.up * 0.15f, quaternion);
			obj.AddComponent<BoxCollider>().size = new Vector3(r.doorW + 1f, 0.3f, Vector3.Distance(vector2, vector3) + 0.02f);
		}
		Vector3 center = r.P(r.lift.x, r.lift.y, 0f);
		GameObject gameObject = BuildLift(parent, r, center);
		GameObject gameObject2 = BuildRollDoor(parent, r, vector);
		Vector3 terminalPos = r.P(r.terminal.x, r.terminal.y, 0f);
		PublicGarage.Create(parent, r.shopNumber, seed, gameObject.transform, 3.6f, r.liftSize, gameObject2.transform, r.doorH, terminalPos, Quaternion.LookRotation(r.right, Vector3.up), vector, r.n, Mathf.Clamp(r.faceWidth - 3f, 4.5f, 7.5f));
	}

	private GameObject BuildLift(Transform parent, Room r, Vector3 center)
	{
		CityMeshBuilder cityMeshBuilder = new CityMeshBuilder();
		Material top = ((Props != null && Props.diamondPlate != null) ? Props.diamondPlate : DarkMetal);
		float num = r.liftSize.x - 0.04f;
		float num2 = r.liftSize.y - 0.04f;
		cityMeshBuilder.AddBox(new Vector3(0f, -0.09f, 0f), new Vector3(num, 0.18f, num2), 0f, DarkMetal, top, DarkMetal, new Vector2(1.5f, 1.5f), Vector2.zero);
		cityMeshBuilder.AddBox(new Vector3(0f, 0.006f, num2 * 0.5f - 0.1f), new Vector3(num, 0.012f, 0.2f), PaintYellowMat);
		cityMeshBuilder.AddBox(new Vector3(0f, 0.006f, (0f - num2) * 0.5f + 0.1f), new Vector3(num, 0.012f, 0.2f), PaintYellowMat);
		for (int i = -1; i <= 1; i += 2)
		{
			cityMeshBuilder.AddBox(new Vector3((float)i * (num * 0.5f - 0.1f), 0.006f, 0f), new Vector3(0.2f, 0.012f, num2), PaintYellowMat);
			cityMeshBuilder.AddBox(new Vector3((float)i * 0.78f, 0.03f, 0f), new Vector3(0.06f, 0.06f, num2 - 0.8f), DarkMetal);
			cityMeshBuilder.AddBox(new Vector3((float)i * (num * 0.5f + 0.02f), -1.8f, 0f), new Vector3(0.04f, 3.6f, 0.12f), DarkMetal);
		}
		for (int j = 0; j < 3; j++)
		{
			cityMeshBuilder.AddBox(new Vector3(0f, 0.008f, (0f - num2) * 0.5f + 0.5f + (float)j * 0.45f), new Vector3(0.9f, 0.012f, 0.12f), _lib.neon[0]);
		}
		GameObject gameObject = cityMeshBuilder.Build("Car Lift", parent, Vector3.zero);
		if (gameObject == null)
		{
			gameObject = new GameObject("Car Lift");
		}
		MeshFilter component = gameObject.GetComponent<MeshFilter>();
		if (component != null)
		{
			if (!saveGeneratedObjects)
			{
				component.sharedMesh.hideFlags = HideFlags.DontSave;
			}
			_generatedAssets.Add(component.sharedMesh);
		}
		gameObject.transform.SetPositionAndRotation(center, Quaternion.LookRotation(r.n, Vector3.up));
		if (addColliders)
		{
			BoxCollider boxCollider = gameObject.AddComponent<BoxCollider>();
			boxCollider.center = new Vector3(0f, -0.09f, 0f);
			boxCollider.size = new Vector3(num, 0.18f, num2);
		}
		return gameObject;
	}

	private GameObject BuildRollDoor(Transform parent, Room r, Vector3 door)
	{
		CityMeshBuilder cityMeshBuilder = new CityMeshBuilder();
		Material side = ((Props != null && Props.corrugated != null) ? Props.corrugated : DarkMetal);
		float x = r.doorW + 0.12f;
		float doorH = r.doorH;
		cityMeshBuilder.AddBox(new Vector3(0f, doorH * 0.5f, 0f), new Vector3(x, doorH, 0.06f), 0f, side, DarkMetal, DarkMetal, new Vector2(1.2f, 1.2f), Vector2.zero);
		for (float num = 0.25f; num < doorH; num += 0.32f)
		{
			cityMeshBuilder.AddBox(new Vector3(0f, num, 0f), new Vector3(x, 0.035f, 0.09f), DarkMetal);
		}
		cityMeshBuilder.AddBox(new Vector3(0f, 0.06f, 0f), new Vector3(x, 0.12f, 0.1f), PaintYellowMat);
		GameObject gameObject = cityMeshBuilder.Build("Roll-up Door", parent, Vector3.zero);
		if (gameObject == null)
		{
			gameObject = new GameObject("Roll-up Door");
		}
		MeshFilter component = gameObject.GetComponent<MeshFilter>();
		if (component != null)
		{
			if (!saveGeneratedObjects)
			{
				component.sharedMesh.hideFlags = HideFlags.DontSave;
			}
			_generatedAssets.Add(component.sharedMesh);
		}
		gameObject.transform.SetPositionAndRotation(door - r.n * 0.15f, Quaternion.LookRotation(r.n, Vector3.up));
		BoxCollider boxCollider = gameObject.AddComponent<BoxCollider>();
		boxCollider.center = new Vector3(0f, doorH * 0.5f, 0f);
		boxCollider.size = new Vector3(x, doorH, 0.14f);
		return gameObject;
	}

	private static List<Rect> Pieces(Rect outer, List<Rect> holes)
	{
		List<Rect> list = new List<Rect>();
		if (holes == null || holes.Count == 0)
		{
			list.Add(outer);
			return list;
		}
		List<float> list2 = new List<float> { outer.yMin, outer.yMax };
		foreach (Rect hole in holes)
		{
			list2.Add(Mathf.Clamp(hole.yMin, outer.yMin, outer.yMax));
			list2.Add(Mathf.Clamp(hole.yMax, outer.yMin, outer.yMax));
		}
		list2.Sort();
		for (int i = 0; i + 1 < list2.Count; i++)
		{
			float num = list2[i];
			float num2 = list2[i + 1];
			if (num2 - num < 0.001f)
			{
				continue;
			}
			float num3 = (num + num2) * 0.5f;
			List<Vector2> list3 = new List<Vector2>();
			foreach (Rect hole2 in holes)
			{
				if (num3 > hole2.yMin && num3 < hole2.yMax)
				{
					list3.Add(new Vector2(hole2.xMin, hole2.xMax));
				}
			}
			list3.Sort((Vector2 a, Vector2 b) => a.x.CompareTo(b.x));
			float num4 = outer.xMin;
			foreach (Vector2 item in list3)
			{
				if (item.x - num4 > 0.001f)
				{
					list.Add(Rect.MinMaxRect(num4, num, item.x, num2));
				}
				num4 = Mathf.Max(num4, item.y);
			}
			if (outer.xMax - num4 > 0.001f)
			{
				list.Add(Rect.MinMaxRect(num4, num, outer.xMax, num2));
			}
		}
		return list;
	}

	private void BuildFarGround()
	{
		CityMeshBuilder b = new CityMeshBuilder();
		float num = roadWidth * 0.5f;
		float num2 = 2500f;
		Rect outer = Rect.MinMaxRect(RoadX(0) - num - num2, RoadZ(0) - num - num2, RoadX(_nx) + num + num2, RoadZ(_nz) + num + num2);
		Material m = ((RoadMat != null) ? RoadMat : _lib.asphalt);
		float tile = ((RoadMat != null) ? 4f : 14f);
		foreach (Rect item in Pieces(outer, _groundHoles))
		{
			FloorQuad(b, m, item.xMin, item.yMin, item.xMax, item.yMax, -0.25f, tile);
		}
		Commit(b, "Ground", _streets, Vector3.zero, castShadows: false);
	}

	private bool NearDriveway(Vector3 p, float radius)
	{
		Vector2 vector = new Vector2(p.x, p.z);
		foreach (Vector4 driveway in _driveways)
		{
			Vector2 vector2 = new Vector2(driveway.x, driveway.y);
			Vector2 vector3 = new Vector2(driveway.z, driveway.w) - vector2;
			float num = Mathf.Clamp01(Vector2.Dot(vector - vector2, vector3) / Mathf.Max(0.0001f, vector3.sqrMagnitude));
			if ((vector2 + vector3 * num - vector).sqrMagnitude < radius * radius)
			{
				return true;
			}
		}
		return false;
	}

	private SubsKit MakeSubsKit()
	{
		SubsKit subsKit = new SubsKit();
		subsKit.grass = DistrictMaterials.Lit(SubsGrass, 0f, 0.15f);
		subsKit.path = ((Props != null && Props.concreteSmooth != null) ? Props.concreteSmooth : ConcreteMat);
		subsKit.drive = ConcreteMat;
		subsKit.trim = DistrictMaterials.Lit(new Color(0.93f, 0.93f, 0.91f));
		subsKit.dark = DistrictMaterials.Lit(new Color(0.08f, 0.07f, 0.07f), 0.2f, 0.4f);
		subsKit.lit = DistrictMaterials.Glow(new Color(1f, 0.78f, 0.45f), 1.6f);
		subsKit.unlit = DistrictMaterials.Lit(new Color(0.04f, 0.05f, 0.07f), 0.3f, 0.92f);
		subsKit.trunk = DistrictMaterials.Lit(new Color(0.22f, 0.15f, 0.1f));
		subsKit.picket = DistrictMaterials.Lit(new Color(0.9f, 0.9f, 0.88f), 0f, 0.3f);
		subsKit.cedar = ResidentialMaterials.Get(ResidentialMaterials.Kind.FenceBoards, new Color(0.66f, 0.47f, 0.33f), 0.12f);
		subsKit.cedarDark = DistrictMaterials.Lit(new Color(0.3f, 0.21f, 0.15f), 0f, 0.2f);
		subsKit.water = DistrictMaterials.Glow(new Color(0.1f, 0.55f, 0.85f), 0.9f);
		subsKit.coping = DistrictMaterials.Lit(new Color(0.8f, 0.78f, 0.72f), 0f, 0.3f);
		subsKit.shedWall = ResidentialMaterials.Get(ResidentialMaterials.Kind.Siding, new Color(0.55f, 0.42f, 0.3f), 0.15f);
		subsKit.shingle = ResidentialMaterials.Get(ResidentialMaterials.Kind.Shingles, new Color(0.3f, 0.3f, 0.32f), 0.1f);
		subsKit.brick = ResidentialMaterials.Get(ResidentialMaterials.Kind.Brick, new Color(0.62f, 0.36f, 0.28f), 0.15f);
		subsKit.leaves = new Material[3]
		{
			DistrictMaterials.Lit(new Color(0.12f, 0.28f, 0.1f)),
			DistrictMaterials.Lit(new Color(0.18f, 0.32f, 0.12f)),
			DistrictMaterials.Lit(new Color(0.25f, 0.3f, 0.1f))
		};
		subsKit.shutters = new Material[3]
		{
			DistrictMaterials.Lit(new Color(0.1f, 0.16f, 0.12f)),
			DistrictMaterials.Lit(new Color(0.08f, 0.1f, 0.18f)),
			DistrictMaterials.Lit(new Color(0.06f, 0.06f, 0.06f))
		};
		subsKit.doors = new Material[4]
		{
			DistrictMaterials.Lit(new Color(0.45f, 0.08f, 0.06f), 0f, 0.5f),
			DistrictMaterials.Lit(new Color(0.08f, 0.12f, 0.25f), 0f, 0.5f),
			DistrictMaterials.Lit(new Color(0.12f, 0.08f, 0.05f), 0f, 0.45f),
			DistrictMaterials.Lit(new Color(0.15f, 0.3f, 0.2f), 0f, 0.5f)
		};
		return subsKit;
	}

	private void BuildSuburbBlock(CityMeshBuilder props, Rect lot, Vector2Int id, bool isCore, Rect? reservedLot = null, int reservedSide = -1, Rect reservedHouse = default(Rect))
	{
		System.Random drng = _drng;
		_drng = new System.Random(seed * 7919 + id.x * 104729 + id.y * 1299709 + 17);
		try
		{
			SuburbBlock(lot, id, isCore, reservedLot, reservedSide, reservedHouse);
		}
		finally
		{
			_drng = drng;
			_fenceHoleR = 0f;
		}
	}

	private void SuburbBlock(Rect lot, Vector2Int id, bool isCore, Rect? reservedLot, int reservedSide, Rect reservedHouse)
	{
		CityMeshBuilder b = new CityMeshBuilder();
		SubsKit subsKit = MakeSubsKit();
		Vector3 vector = new Vector3(lot.center.x, 0f, lot.center.y);
		foreach (Rect item in reservedLot.HasValue ? Pieces(lot, new List<Rect> { reservedHouse }) : new List<Rect> { lot })
		{
			FloorQuad(b, subsKit.grass, item.xMin, item.yMin, item.xMax, item.yMax, 0.212f, 6f);
		}
		int num = ((reservedSide >= 0) ? (reservedSide % 2) : ((!(Hash01(id * 29 + new Vector2Int(3, 7)) < 0.5f)) ? 1 : 0));
		float num2 = ((num == 0) ? lot.width : lot.height);
		float num3 = ((num == 0) ? lot.height : lot.width) * 0.5f;
		float num4 = Hash01(id * 17 + new Vector2Int(2, 5));
		bool flag = isCore && num4 < 0.12f && !reservedLot.HasValue;
		bool flag2 = !flag && num4 > 0.9f && !reservedLot.HasValue;
		float num5 = Mathf.Max(3f, num3 - 18f);
		_fenceHole = vector;
		_fenceHoleR = (flag ? 11.5f : (flag2 ? (num5 + 0.8f) : 0f));
		int[] array = ((num != 0) ? new int[2] { 1, 3 } : new int[2] { 0, 2 });
		foreach (int num6 in array)
		{
			Vector3 n = Normals[num6];
			Vector3 right = Vector3.Cross(n, Vector3.up);
			Vector3 edge = vector + n * num3;
			float num7 = DR(6f, 7.5f);
			float num8 = num7 + 2.2f;
			List<(float, float, bool)> list = new List<(float, float, bool)>();
			bool num9 = reservedLot.HasValue && num6 == reservedSide;
			float num10 = 0f;
			float num11 = 0f;
			if (num9)
			{
				Rect value = reservedLot.Value;
				num10 = Mathf.Min(Vector3.Dot(new Vector3(value.xMin, 0f, value.yMin) - vector, right), Vector3.Dot(new Vector3(value.xMax, 0f, value.yMax) - vector, right));
				num11 = Mathf.Max(Vector3.Dot(new Vector3(value.xMin, 0f, value.yMin) - vector, right), Vector3.Dot(new Vector3(value.xMax, 0f, value.yMax) - vector, right));
				if (num10 + num2 * 0.5f < 10f)
				{
					num10 = (0f - num2) * 0.5f;
				}
				if (num2 * 0.5f - num11 < 10f)
				{
					num11 = num2 * 0.5f;
				}
				Runs(list, (0f - num2) * 0.5f, num10);
				list.Add((num10, num11, true));
				Runs(list, num11, num2 * 0.5f);
			}
			else
			{
				Runs(list, (0f - num2) * 0.5f, num2 * 0.5f);
			}
			for (int num12 = 0; num12 <= list.Count; num12++)
			{
				float num13 = ((num12 < list.Count) ? list[num12].Item1 : list[num12 - 1].Item2);
				int num14;
				float num15;
				if (num12 != 0)
				{
					num14 = ((num12 == list.Count) ? 1 : 0);
					if (num14 == 0)
					{
						num15 = 0f;
						goto IL_0417;
					}
				}
				else
				{
					num14 = 1;
				}
				num15 = ((num13 < 0f) ? 0.25f : (-0.25f));
				goto IL_0417;
				IL_0417:
				float num16 = num15;
				if (num14 != 0)
				{
					Fence(b, subsKit, P(num13 + num16, 0.35f), P(num13 + num16, num8), privacy: false);
				}
				Fence(b, subsKit, P(num13 + num16, num8), P(num13 + num16, num3 - 0.1f), privacy: true);
			}
			foreach (var item2 in list)
			{
				var (a, a2, _) = item2;
				if (item2.Item3)
				{
					ReservedParcel(b, subsKit, a, a2, P, n, right, reservedHouse, vector, num8, num3);
				}
				else
				{
					Parcel(b, subsKit, a, a2, P, n, right, num7, num8, num3);
				}
			}
			Vector3 P(float s, float dep)
			{
				return edge + right * s - n * dep;
			}
		}
		Vector3 vector2 = Vector3.Cross(Normals[(num != 0) ? 1u : 0u], Vector3.up);
		Fence(b, subsKit, vector - vector2 * (num2 * 0.5f - 0.25f), vector + vector2 * (num2 * 0.5f - 0.25f), privacy: true);
		if (flag)
		{
			CrashSite(b, vector);
		}
		else if (flag2)
		{
			CropCircles(b, vector, num5);
		}
		Commit(pivot: new Vector3(lot.center.x, 0f, lot.center.y), b: b, name: $"Suburb_{id.x}_{id.y}", parent: _buildings);
	}

	private static void Runs(List<(float, float, bool)> cuts, float a, float b)
	{
		float num = b - a;
		if (!(num < 6f))
		{
			int num2 = Mathf.Max(1, Mathf.FloorToInt(num / 14f));
			for (int i = 0; i < num2; i++)
			{
				cuts.Add((a + num * (float)i / (float)num2, a + num * (float)(i + 1) / (float)num2, false));
			}
		}
	}

	private bool InFenceHole(Vector3 p, float pad)
	{
		if (_fenceHoleR > 0f)
		{
			return new Vector2(p.x - _fenceHole.x, p.z - _fenceHole.z).sqrMagnitude < (_fenceHoleR + pad) * (_fenceHoleR + pad);
		}
		return false;
	}

	private void Parcel(CityMeshBuilder b, SubsKit kit, float a0, float a1, RowPoint P, Vector3 n, Vector3 right, float setback, float returnDepth, float depth)
	{
		float num = a1 - a0;
		float num2 = Mathf.Min(num - 4.6f, DR(9.5f, 12.5f));
		if (num2 < 6.5f)
		{
			return;
		}
		float num3 = DR(8.5f, 10.5f);
		int num4 = ((!(DR() < 0.6f)) ? 1 : 2);
		float wallH = ((num4 == 2) ? 5.9f : 3.2f);
		float num5 = (num - num2) * 0.5f - 2.3f;
		float num6 = (a0 + a1) * 0.5f + DR(0f - num5, num5) * 0.5f;
		int num7 = ((DR() < 0.5f) ? 1 : (-1));
		float num8 = ((num2 > 11f && DR() < 0.45f) ? 5f : 2.8f);
		Vector3 c = P(num6, setback + num3 * 0.5f);
		bool flag = DR() < 0.6f;
		Material wallMat = ((DR() < 0.18f) ? kit.brick : ResidentialMaterials.Get(ResidentialMaterials.Kind.Siding, SidingColors[_drng.Next(SidingColors.Length)], 0.2f));
		Material roofMat = ResidentialMaterials.Get(ResidentialMaterials.Kind.Shingles, ShingleColors[_drng.Next(ShingleColors.Length)], 0.12f);
		HouseLayout houseLayout = SubsHouse(b, kit, c, n, right * num7, num2, num3, wallH, num4, num8, wallMat, roofMat, flag);
		float num9 = num6 + houseLayout.garageX * (float)num7;
		float num10 = num6 + houseLayout.doorX * (float)num7;
		DrivePad(b, kit.drive, P(num9, 0f), P(num9, setback), right, num8 + 0.8f);
		DrivePad(b, kit.path, P(num10, 0f), P(num10, setback - 1.4f), right, 1.1f);
		List<(float, float)> gaps = new List<(float, float)>
		{
			(num10, 1.3f),
			(num9, num8 + 1.2f)
		};
		FenceWithGaps(b, kit, P, a0 + 0.12f, a1 - 0.12f, 0.35f, gaps, privacy: false);
		float s = num6 - num2 * 0.5f;
		float s2 = num6 + num2 * 0.5f;
		bool flag2 = (float)num7 * houseLayout.garageX < 0f;
		ReturnFence(b, kit, P, a0, s, returnDepth, flag2);
		ReturnFence(b, kit, P, s2, a1, returnDepth, !flag2);
		Vector3 p = P(num9 + (num8 * 0.5f + 0.75f) * ((num10 > num9) ? 1f : (-1f)), 0.75f);
		Mailbox(b, kit, p, n);
		if (DR() < 0.65f)
		{
			float num11 = num6 - Mathf.Sign(num9 - num6) * (num2 * 0.5f - 0.6f);
			if (Mathf.Abs(num11 - num10) > 2.2f)
			{
				Tree(b, P(num11, setback * 0.5f), kit.trunk, DPick(kit.leaves), DR(0.85f, 1.25f));
			}
		}
		if (flag && DR() < 0.3f)
		{
			AddPointLight(houseLayout.porchLight + n * 0.6f, new Color(1f, 0.75f, 0.45f), 1.6f, 7f, "Porch Light");
		}
		BackYard(b, kit, P, n, right, a0, a1, setback + num3 + 1.2f, depth - 0.6f, num2);
	}

	private void ReservedParcel(CityMeshBuilder b, SubsKit kit, float a0, float a1, RowPoint P, Vector3 n, Vector3 right, Rect house, Vector3 c, float returnDepth, float depth)
	{
		float num = float.MaxValue;
		float num2 = float.MinValue;
		float num3 = 0f;
		Vector3 vector = P(0f, 0f);
		Vector3[] array = new Vector3[4]
		{
			new Vector3(house.xMin, 0f, house.yMin),
			new Vector3(house.xMax, 0f, house.yMin),
			new Vector3(house.xMin, 0f, house.yMax),
			new Vector3(house.xMax, 0f, house.yMax)
		};
		foreach (Vector3 vector2 in array)
		{
			float b2 = Vector3.Dot(vector2 - vector, right);
			num = Mathf.Min(num, b2);
			num2 = Mathf.Max(num2, b2);
			num3 = Mathf.Max(num3, Vector3.Dot(vector - vector2, n));
		}
		float dep = Mathf.Min(num3 - 1f, Mathf.Max(returnDepth, num3 * 0.5f));
		if (num - a0 > 0.8f)
		{
			FenceWithGaps(b, kit, P, a0 + 0.12f, num, 0.35f, null, privacy: false);
		}
		if (a1 - num2 > 0.8f)
		{
			FenceWithGaps(b, kit, P, num2, a1 - 0.12f, 0.35f, null, privacy: false);
		}
		if (num - a0 > 0.8f)
		{
			ReturnFence(b, kit, P, a0, num, dep, gate: true);
		}
		if (a1 - num2 > 0.8f)
		{
			ReturnFence(b, kit, P, num2, a1, dep, gate: false);
		}
		BackYard(b, kit, P, n, right, a0, a1, num3 + 1.2f, depth - 0.6f, num2 - num);
	}

	private void BackYard(CityMeshBuilder b, SubsKit kit, RowPoint P, Vector3 n, Vector3 right, float a0, float a1, float d0, float d1, float houseW)
	{
		float num = d1 - d0;
		float num2 = a1 - a0;
		if (num < 5f || num2 < 6f)
		{
			return;
		}
		float num3 = (a0 + a1) * 0.5f;
		Vector3 vector = P(num3, d0 + 1.2f);
		if (!InFenceHole(vector, 2f))
		{
			b.AddBox(vector + Vector3.up * 0.23f, AxisSize(right, n, Mathf.Min(houseW * 0.6f, num2 - 3f), 0.06f, 2.6f), kit.path);
			_solid.AddBox(vector + Vector3.up * 0.23f, AxisSize(right, n, Mathf.Min(houseW * 0.6f, num2 - 3f), 0.06f, 2.6f));
		}
		if (DR() < 0.4f && num > 10f)
		{
			float num4 = Mathf.Min(num2 - 5f, DR(6f, 9f));
			float num5 = Mathf.Min(num - 6.5f, DR(3.4f, 4.6f));
			Vector3 vector2 = P(num3 + DR(-1f, 1f), d0 + 3.4f + num5 * 0.5f);
			if (num4 > 3f && num5 > 2.5f && !InFenceHole(vector2, num4 * 0.5f + 1f))
			{
				b.AddBox(vector2 + Vector3.up * 0.25f, AxisSize(right, n, num4 + 0.7f, 0.1f, num5 + 0.7f), kit.coping);
				b.AddBox(vector2 + Vector3.up * 0.305f, AxisSize(right, n, num4, 0.01f, num5), kit.water);
				_solid.AddBox(vector2 + Vector3.up * 0.255f, AxisSize(right, n, num4 + 0.7f, 0.11f, num5 + 0.7f));
				if (DR() < 0.4f)
				{
					AddPointLight(vector2 + Vector3.up * 0.6f, new Color(0.3f, 0.75f, 1f), 1.5f, 6f, "Pool Light");
				}
			}
		}
		if (DR() < 0.45f)
		{
			float s = ((DR() < 0.5f) ? (a0 + 1.7f) : (a1 - 1.7f));
			Vector3 vector3 = P(s, d1 - 1.4f);
			if (!InFenceHole(vector3, 2f))
			{
				float num6 = 2.3f;
				b.AddBox(vector3 + Vector3.up * (0.2f + num6 * 0.5f), AxisSize(right, n, 2.4f, num6, 2f), 0f, kit.shedWall, null, null, Vector2.one * ResidentialMaterials.Tile(ResidentialMaterials.Kind.Siding), Vector2.zero);
				b.AddBox(vector3 + Vector3.up * (0.2f + num6 + 0.06f), AxisSize(right, n, 2.7f, 0.12f, 2.3f), kit.shingle);
				b.AddBox(vector3 + n * 1.01f + Vector3.up * 1.15f, AxisSize(right, n, 1f, 1.9f, 0.04f), kit.trim);
				_solid.AddBox(vector3 + Vector3.up * (0.2f + num6 * 0.5f), AxisSize(right, n, 2.4f, num6, 2f));
			}
		}
		int num7 = ((DR() < 0.5f) ? 1 : 2);
		for (int i = 0; i < num7; i++)
		{
			Vector3 vector4 = P((i == 0) ? (a0 + DR(1.8f, num2 * 0.35f)) : (a1 - DR(1.8f, num2 * 0.35f)), d1 - DR(1.6f, Mathf.Max(1.7f, num * 0.4f)));
			if (!InFenceHole(vector4, 2f))
			{
				Tree(b, vector4, kit.trunk, DPick(kit.leaves), DR(0.9f, 1.4f));
			}
		}
	}

	private HouseLayout SubsHouse(CityMeshBuilder b, SubsKit kit, Vector3 c, Vector3 n, Vector3 right, float w, float d, float wallH, int storeys, float gW, Material wallMat, Material roofMat, bool lights)
	{
		float y0 = 0.2f;
		YRot(n);
		float num = ResidentialMaterials.Tile(ResidentialMaterials.Kind.Siding);
		b.AddBox(F(0f, 0.2f, 0f), Sz(w + 0.12f, 0.4f, d + 0.12f), ConcreteMat);
		b.AddBox(F(0f, 0.4f + (wallH - 0.4f) * 0.5f, 0f), Sz(w, wallH - 0.4f, d), 0f, wallMat, null, null, Vector2.one * ((wallMat == kit.brick) ? ResidentialMaterials.Tile(ResidentialMaterials.Kind.Brick) : num), Vector2.zero);
		_solid.AddBox(F(0f, wallH * 0.5f, 0f), Sz(w, wallH, d));
		for (int i = -1; i <= 1; i += 2)
		{
			for (int j = -1; j <= 1; j += 2)
			{
				b.AddBox(F((float)i * (w * 0.5f - 0.02f), 0.4f + (wallH - 0.4f) * 0.5f, (float)j * (d * 0.5f - 0.02f)), Sz(0.16f, wallH - 0.4f, 0.16f), kit.trim);
			}
		}
		if (storeys == 2)
		{
			b.AddBox(F(0f, 3.05f, 0f), Sz(w + 0.06f, 0.18f, d + 0.06f), kit.trim);
		}
		float num2 = 0.5f;
		float num3 = 0.35f;
		float num4 = d * 0.36f;
		float num5 = y0 + wallH - 0.12f;
		Vector3 vector = F((0f - w) * 0.5f - num3, wallH + num4, 0f);
		Vector3 vector2 = F(w * 0.5f + num3, wallH + num4, 0f);
		float num6 = Mathf.Sqrt((d * 0.5f + num2) * (d * 0.5f + num2) + (num4 + 0.12f) * (num4 + 0.12f));
		float num7 = ResidentialMaterials.Tile(ResidentialMaterials.Kind.Shingles);
		float x = (w + num3 * 2f) / num7;
		float y1 = num6 / num7;
		for (int k = -1; k <= 1; k += 2)
		{
			Vector3 vector3 = c + right * ((0f - w) * 0.5f - num3) + n * ((float)k * (d * 0.5f + num2)) + Vector3.up * num5;
			Vector3 vector4 = c + right * (w * 0.5f + num3) + n * ((float)k * (d * 0.5f + num2)) + Vector3.up * num5;
			Vector3 vector5 = n * k + Vector3.up;
			QuadOut(b, roofMat, vector3, vector4, vector2, vector, new Vector2(0f, 0f), new Vector2(x, 0f), new Vector2(x, y1), new Vector2(0f, y1), vector5);
			QuadOut(b, kit.trim, vector3, vector4, vector2, vector, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, -vector5);
			b.AddBox((vector3 + vector4) * 0.5f + Vector3.down * 0.1f, Sz(w + num3 * 2f, 0.2f, 0.05f), kit.trim);
			b.AddBox((vector3 + vector4) * 0.5f + Vector3.down * 0.16f + n * ((float)k * 0.07f), Sz(w + num3 * 2f, 0.1f, 0.1f), kit.coping);
		}
		_solid.AddExtrusion(new Vector3[3]
		{
			F((0f - w) * 0.5f - num3, wallH - 0.12f, d * 0.5f + num2),
			F((0f - w) * 0.5f - num3, wallH - 0.12f, (0f - d) * 0.5f - num2),
			vector
		}, right * (w + num3 * 2f));
		b.AddBox((vector + vector2) * 0.5f, Sz(w + num3 * 2f + 0.02f, 0.1f, 0.22f), roofMat);
		for (int l = -1; l <= 1; l += 2)
		{
			Vector3 a = c + right * ((float)l * w * 0.5f) + n * (d * 0.5f) + Vector3.up * (y0 + wallH);
			Vector3 p = c + right * ((float)l * w * 0.5f) - n * (d * 0.5f) + Vector3.up * (y0 + wallH);
			Vector3 p2 = c + right * ((float)l * w * 0.5f) + Vector3.up * (y0 + wallH + num4 - 0.05f);
			float num8 = d / num;
			float y2 = num4 / num;
			TriOut(b, wallMat, a, p, p2, new Vector2(0f, 0f), new Vector2(num8, 0f), new Vector2(num8 * 0.5f, y2), right * l);
			b.AddBox(c + right * ((float)l * (w * 0.5f + 0.03f)) + Vector3.up * (y0 + wallH + num4 * 0.45f), Sz(0.06f, 0.55f, 0.55f), kit.trim);
		}
		if (DR() < 0.55f)
		{
			Vector3 vector6 = F(DR(-0.3f, 0.3f) * w, wallH + num4 * 0.55f, (0f - d) * 0.22f);
			b.AddBox(vector6, Sz(0.9f, num4 * 1.25f + 0.6f, 0.7f), 0f, kit.brick, kit.dark, null, Vector2.one * ResidentialMaterials.Tile(ResidentialMaterials.Kind.Brick), Vector2.zero);
			b.AddBox(vector6 + Vector3.up * (num4 * 0.625f + 0.33f), Sz(1f, 0.08f, 0.8f), ConcreteMat);
			_solid.AddBox(vector6, Sz(0.9f, num4 * 1.25f + 0.6f, 0.7f));
		}
		float num9 = d * 0.5f;
		float num10 = (0f - w) * 0.5f + 0.55f + gW * 0.5f;
		float num11 = 2.35f;
		b.AddBox(F(num10, 0.4f + num11 * 0.5f, num9 + 0.01f), Sz(gW + 0.3f, num11 + 0.15f, 0.04f), kit.trim);
		b.AddBox(F(num10, 0.4f + num11 * 0.5f, num9 + 0.04f), Sz(gW, num11, 0.04f), kit.trim);
		for (int m = 1; m < 4; m++)
		{
			b.AddBox(F(num10, 0.4f + num11 * (float)m / 4f, num9 + 0.065f), Sz(gW - 0.05f, 0.03f, 0.01f), kit.coping);
		}
		if (gW > 4f)
		{
			b.AddBox(F(num10, 0.4f + num11 * 0.5f, num9 + 0.065f), Sz(0.03f, num11 - 0.05f, 0.01f), kit.coping);
		}
		b.AddBox(F(num10, 0.4f + num11 + 0.35f, num9 + 0.08f), Sz(0.18f, 0.24f, 0.12f), lights ? kit.lit : kit.dark);
		float num12 = num10 + gW * 0.5f + 1.35f;
		Material mat = kit.doors[_drng.Next(kit.doors.Length)];
		b.AddBox(F(num12, 1.5f, num9 + 0.01f), Sz(1.3f, 2.25f, 0.05f), kit.trim);
		b.AddBox(F(num12, 1.47f, num9 + 0.03f), Sz(0.98f, 2.08f, 0.05f), mat);
		b.AddBox(F(num12 + 0.35f, 1.45f, num9 + 0.07f), Sz(0.06f, 0.06f, 0.06f), kit.coping);
		b.AddBox(F(num12, 0.22f, num9 + 0.85f), Sz(2.4f, 0.44f, 1.7f), ConcreteMat);
		b.AddBox(F(num12, 0.11f, num9 + 1.95f), Sz(1.6f, 0.22f, 0.5f), ConcreteMat);
		_solid.AddBox(F(num12, 0.22f, num9 + 0.85f), Sz(2.4f, 0.44f, 1.7f));
		_solid.AddBox(F(num12, 0.11f, num9 + 1.95f), Sz(1.6f, 0.22f, 0.5f));
		for (int num13 = -1; num13 <= 1; num13 += 2)
		{
			b.AddBox(F(num12 + (float)num13 * 1.05f, 1.74f, num9 + 1.55f), Sz(0.14f, 2.6f, 0.14f), kit.trim);
			_solid.AddBox(F(num12 + (float)num13 * 1.05f, 1.74f, num9 + 1.55f), Sz(0.16f, 2.6f, 0.16f));
		}
		b.AddBox(F(num12, 3.1200001f, num9 + 0.85f), Sz(2.7f, 0.16f, 1.95f), 0f, kit.trim, roofMat, kit.trim, Vector2.one * num7, Vector2.zero);
		_solid.AddBox(F(num12, 3.1200001f, num9 + 0.85f), Sz(2.7f, 0.16f, 1.95f));
		Vector3 vector7 = F(num12 - 0.8f, 2.4f, num9 + 0.08f);
		b.AddBox(vector7, Sz(0.14f, 0.24f, 0.12f), lights ? kit.lit : kit.dark);
		bool shutters = DR() < 0.4f;
		Material shutterMat = kit.shutters[_drng.Next(kit.shutters.Length)];
		float num14 = 1.9000001f;
		float num15 = 4.5f;
		float num16 = num12 + 1.3f;
		float num17 = w * 0.5f - 0.5f;
		int num18 = Mathf.Clamp(Mathf.FloorToInt((num17 - num16) / 2.1f), 0, 2);
		for (int num19 = 0; num19 < num18; num19++)
		{
			Window(num16 + (num17 - num16) * ((float)num19 + 0.5f) / (float)num18, num14, num9, n, right, 1.3f, 1.4f);
		}
		if (storeys == 2)
		{
			int num20 = Mathf.Clamp(Mathf.FloorToInt(w / 3.2f), 2, 4);
			for (int num21 = 0; num21 < num20; num21++)
			{
				Window((0f - w) * 0.5f + w * ((float)num21 + 0.5f) / (float)num20, num15, num9, n, right, 1.15f, 1.3f);
			}
		}
		int num22 = Mathf.Clamp(Mathf.FloorToInt(w / 3.5f), 1, 3);
		for (int num23 = 0; num23 < storeys; num23++)
		{
			float num24 = ((num23 == 0) ? num14 : num15);
			for (int num25 = 0; num25 < num22; num25++)
			{
				Window((0f - w) * 0.5f + w * ((float)num25 + 0.5f) / (float)num22, num24, 0f - num9, -n, right, 1.2f, 1.3f);
			}
			for (int num26 = -1; num26 <= 1; num26 += 2)
			{
				Vector3 vector8 = right * num26;
				if (num23 != 0 || num26 >= 0)
				{
					Vector3 vector9 = c + vector8 * (w * 0.5f) + Vector3.up * (y0 + num24);
					bool flag = lights && DR() < 0.5f;
					b.AddBox(vector9 + vector8 * 0.03f, AxisSize(n, vector8, 1.32f, 1.52f, 0.06f), kit.trim);
					b.AddBox(vector9 + vector8 * 0.035f, AxisSize(n, vector8, 1.1f, 1.3f, 0.07f), flag ? kit.lit : kit.unlit);
					b.AddBox(vector9 + vector8 * 0.08f - Vector3.up * 0.79f, AxisSize(n, vector8, 1.5f, 0.06f, 0.16f), kit.trim);
				}
			}
		}
		return new HouseLayout
		{
			garageX = num10,
			doorX = num12,
			porchLight = vector7
		};
		Vector3 F(float num27, float num28, float z)
		{
			return c + right * num27 + Vector3.up * (y0 + num28) + n * z;
		}
		Vector3 Sz(float sx, float sy, float sz)
		{
			return AxisSize(right, n, sx, sy, sz);
		}
		void Window(float num27, float num28, float z, Vector3 normal, Vector3 along, float ww, float wh)
		{
			Vector3 vector10 = c + right * num27 + Vector3.up * (y0 + num28) + n * z;
			bool flag2 = lights && DR() < 0.55f;
			b.AddBox(vector10 + normal * 0.03f, S(ww + 0.22f, wh + 0.22f, 0.06f), kit.trim);
			b.AddBox(vector10 + normal * 0.035f, S(ww, wh, 0.07f), flag2 ? kit.lit : kit.unlit);
			b.AddBox(vector10 + normal * 0.075f, S(ww, 0.05f, 0.01f), kit.trim);
			b.AddBox(vector10 + normal * 0.075f, S(0.05f, wh, 0.01f), kit.trim);
			b.AddBox(vector10 + normal * 0.08f - Vector3.up * (wh * 0.5f + 0.14f), S(ww + 0.4f, 0.06f, 0.16f), kit.trim);
			if (shutters && normal == n)
			{
				for (int num29 = -1; num29 <= 1; num29 += 2)
				{
					b.AddBox(vector10 + along * ((float)num29 * (ww * 0.5f + 0.38f)) + normal * 0.04f, S(0.42f, wh + 0.1f, 0.05f), shutterMat);
				}
			}
			Vector3 S(float sa, float h, float t)
			{
				return AxisSize(along, normal, sa, h, t);
			}
		}
	}

	private void DrivePad(CityMeshBuilder b, Material m, Vector3 a, Vector3 z, Vector3 right, float width)
	{
		Vector3 vector = z - a;
		float magnitude = vector.magnitude;
		if (!(magnitude < 0.3f))
		{
			Vector3 b2 = vector / magnitude;
			b.AddBox((a + z) * 0.5f + Vector3.up * 0.22f, AxisSize(right, b2, width, 0.04f, magnitude), m);
		}
	}

	private void Mailbox(CityMeshBuilder b, SubsKit kit, Vector3 p, Vector3 n)
	{
		Vector3 vector = Vector3.Cross(n, Vector3.up);
		if (StreetBreakables.Building)
		{
			StreetBreakables.AddMailbox(p + Vector3.up * 0.2f, n, kit.cedarDark, DistrictMaterials.Lit(new Color(0.15f, 0.17f, 0.2f), 0.5f, 0.5f), DistrictMaterials.Lit(new Color(0.7f, 0.1f, 0.08f)));
			return;
		}
		b.AddBox(p + Vector3.up * 0.75f, new Vector3(0.09f, 1.1f, 0.09f), kit.cedarDark);
		b.AddBox(p + Vector3.up * 1.4000001f, AxisSize(vector, n, 0.26f, 0.26f, 0.5f), DistrictMaterials.Lit(new Color(0.15f, 0.17f, 0.2f), 0.5f, 0.5f));
		b.AddBox(p + vector * 0.15f + Vector3.up * 1.5f, AxisSize(vector, n, 0.02f, 0.18f, 0.06f), DistrictMaterials.Lit(new Color(0.7f, 0.1f, 0.08f)));
		_solid.AddBox(p + Vector3.up * 0.9f, AxisSize(vector, n, 0.3f, 1.4f, 0.55f));
	}

	private void FenceWithGaps(CityMeshBuilder b, SubsKit kit, RowPoint P, float s0, float s1, float dep, List<(float c, float w)> gaps, bool privacy)
	{
		if (s1 < s0)
		{
			float num = s1;
			s1 = s0;
			s0 = num;
		}
		float num2 = s0;
		if (gaps != null)
		{
			gaps.Sort(((float c, float w) x, (float c, float w) y) => x.c.CompareTo(y.c));
			foreach (var gap in gaps)
			{
				float item = gap.c;
				float item2 = gap.w;
				float num3 = item - item2 * 0.5f;
				float num4 = item + item2 * 0.5f;
				if (!(num4 <= num2) && !(num3 >= s1))
				{
					if (num3 > num2 + 0.3f)
					{
						Fence(b, kit, P(num2, dep), P(num3, dep), privacy);
					}
					num2 = Mathf.Max(num2, num4);
				}
			}
		}
		if (s1 > num2 + 0.3f)
		{
			Fence(b, kit, P(num2, dep), P(s1, dep), privacy);
		}
	}

	private void ReturnFence(CityMeshBuilder b, SubsKit kit, RowPoint P, float s0, float s1, float dep, bool gate)
	{
		float num = Mathf.Abs(s1 - s0);
		if (!(num < 0.6f))
		{
			if (gate && num > 2.2f)
			{
				float num2 = (s0 + s1) * 0.5f;
				FenceWithGaps(b, kit, P, s0, s1, dep, new List<(float, float)> { (num2, 1.1f) }, privacy: true);
				Vector3 vector = P(num2 - 0.55f, dep);
				Vector3 vector2 = P(num2 - 0.55f, dep + 1f);
				Vector3 normalized = (vector2 - vector).normalized;
				b.AddBox((vector + vector2) * 0.5f + Vector3.up * 1.075f, new Vector3(1f, 1.65f, 0.04f), YRot(Vector3.Cross(normalized, Vector3.up)), kit.cedar, kit.cedarDark, null, Vector2.one * ResidentialMaterials.Tile(ResidentialMaterials.Kind.FenceBoards), Vector2.zero);
				_solid.AddBox((vector + vector2) * 0.5f + Vector3.up * 1.075f, new Vector3(1f, 1.65f, 0.1f), YRot(Vector3.Cross(normalized, Vector3.up)));
			}
			else
			{
				FenceWithGaps(b, kit, P, s0, s1, dep, null, privacy: true);
			}
		}
	}

	private void Fence(CityMeshBuilder b, SubsKit kit, Vector3 from, Vector3 to, bool privacy)
	{
		from.y = (to.y = 0f);
		if (_fenceHoleR > 0f)
		{
			Vector3 vector = to - from;
			float num = Vector3.Dot(vector, vector);
			if (num > 0.0001f)
			{
				Vector3 vector2 = from - new Vector3(_fenceHole.x, 0f, _fenceHole.z);
				float num2 = 2f * Vector3.Dot(vector2, vector);
				float num3 = Vector3.Dot(vector2, vector2) - _fenceHoleR * _fenceHoleR;
				float num4 = num2 * num2 - 4f * num * num3;
				if (num4 > 0f)
				{
					float num5 = Mathf.Sqrt(num4);
					float num6 = (0f - num2 - num5) / (2f * num);
					float num7 = (0f - num2 + num5) / (2f * num);
					if (num7 > 0f && num6 < 1f)
					{
						if (num6 > 0.02f)
						{
							FenceSegment(b, kit, from, from + vector * num6, privacy);
						}
						if (num7 < 0.98f)
						{
							FenceSegment(b, kit, from + vector * num7, to, privacy);
						}
						return;
					}
				}
			}
		}
		FenceSegment(b, kit, from, to, privacy);
	}

	private void FenceSegment(CityMeshBuilder b, SubsKit kit, Vector3 from, Vector3 to, bool privacy)
	{
		Vector3 vector = to - from;
		float magnitude = vector.magnitude;
		if (magnitude < 0.3f)
		{
			return;
		}
		vector /= magnitude;
		float yRotation = YRot(Vector3.Cross(vector, Vector3.up));
		Vector3 vector2 = (from + to) * 0.5f;
		if (privacy)
		{
			float num = ResidentialMaterials.Tile(ResidentialMaterials.Kind.FenceBoards);
			b.AddBox(vector2 + Vector3.up * 1.125f, new Vector3(magnitude, 1.75f, 0.035f), yRotation, kit.cedar, kit.cedar, null, new Vector2(num, num), Vector2.zero);
			b.AddBox(vector2 + Vector3.up * 2.07f, new Vector3(magnitude, 0.05f, 0.12f), kit.cedarDark, yRotation);
			int num2 = Mathf.Max(1, Mathf.CeilToInt(magnitude / 2.4f));
			for (int i = 0; i <= num2; i++)
			{
				b.AddBox(from + vector * (magnitude * (float)i / (float)num2) + Vector3.up * 1.125f, new Vector3(0.1f, 1.85f, 0.1f), kit.cedarDark, yRotation);
			}
			_solid.AddBox(vector2 + Vector3.up * 1.125f, new Vector3(magnitude, 1.85f, 0.14f), yRotation);
			return;
		}
		b.AddBox(vector2 + Vector3.up * 0.92f, new Vector3(magnitude, 0.07f, 0.04f), kit.picket, yRotation);
		b.AddBox(vector2 + Vector3.up * 0.5f, new Vector3(magnitude, 0.07f, 0.04f), kit.picket, yRotation);
		int num3 = Mathf.Max(1, Mathf.RoundToInt(magnitude / 0.17f));
		for (int j = 0; j <= num3; j++)
		{
			Vector3 vector3 = from + vector * (magnitude * (float)j / (float)num3);
			b.AddBox(vector3 + Vector3.up * 0.68f + Vector3.Cross(vector, Vector3.up) * 0.03f, new Vector3(0.075f, 0.88f, 0.02f), kit.picket, yRotation);
		}
		int num4 = Mathf.Max(1, Mathf.CeilToInt(magnitude / 2.4f));
		for (int k = 0; k <= num4; k++)
		{
			b.AddBox(from + vector * (magnitude * (float)k / (float)num4) + Vector3.up * 0.7f, new Vector3(0.09f, 1f, 0.09f), kit.picket, yRotation);
		}
		_solid.AddBox(vector2 + Vector3.up * 0.7f, new Vector3(magnitude, 1f, 0.12f), yRotation);
	}

	private static void QuadOut(CityMeshBuilder b, Material m, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector2 u0, Vector2 u1, Vector2 u2, Vector2 u3, Vector3 outward)
	{
		if (Vector3.Dot(Vector3.Cross(p3 - p0, p1 - p0), outward) >= 0f)
		{
			b.AddQuad(m, p0, p1, p2, p3, u0, u1, u2, u3);
		}
		else
		{
			b.AddQuad(m, p1, p0, p3, p2, u1, u0, u3, u2);
		}
	}

	private static void TriOut(CityMeshBuilder b, Material m, Vector3 a, Vector3 p1, Vector3 p2, Vector2 ua, Vector2 u1, Vector2 u2, Vector3 outward)
	{
		if (Vector3.Dot(Vector3.Cross(p2 - a, p1 - a), outward) >= 0f)
		{
			b.AddTriangle(m, a, p1, p2, ua, u1, u2);
		}
		else
		{
			b.AddTriangle(m, a, p2, p1, ua, u2, u1);
		}
	}

	private void HipRoof(CityMeshBuilder b, Tier t, float baseY)
	{
		Material roofMat = ResidentialMaterials.Get(ResidentialMaterials.Kind.Shingles, new Color(0.24f, 0.22f, 0.22f), 0.12f);
		Material trim = DistrictMaterials.Lit(new Color(0.93f, 0.93f, 0.91f));
		float num = 0.6f;
		float num2 = t.size.x * 0.5f + num;
		float num3 = t.size.y * 0.5f + num;
		float num4 = Mathf.Min(num2, num3) * 0.5f;
		Vector3 c = new Vector3(t.c.x, baseY, t.c.y);
		bool flag = num2 >= num3;
		float num5 = (flag ? (num2 - num3) : (num3 - num2));
		Vector3 vector = c + (flag ? Vector3.right : Vector3.forward) * (0f - num5) + Vector3.up * num4;
		Vector3 vector2 = c + (flag ? Vector3.right : Vector3.forward) * num5 + Vector3.up * num4;
		Vector3 vector3 = c + new Vector3(0f - num2, 0f, 0f - num3);
		Vector3 vector4 = c + new Vector3(num2, 0f, 0f - num3);
		Vector3 vector5 = c + new Vector3(num2, 0f, num3);
		Vector3 vector6 = c + new Vector3(0f - num2, 0f, num3);
		float tile = ResidentialMaterials.Tile(ResidentialMaterials.Kind.Shingles);
		if (flag)
		{
			Slope(vector3, vector4, vector2, vector);
			Slope(vector5, vector6, vector, vector2);
			Hip(vector4, vector5, vector2);
			Hip(vector6, vector3, vector);
		}
		else
		{
			Slope(vector4, vector5, vector2, vector);
			Slope(vector6, vector3, vector, vector2);
			Hip(vector3, vector4, vector);
			Hip(vector5, vector6, vector2);
		}
		b.AddBox(c + Vector3.down * 0.12f, new Vector3(num2 * 2f + 0.04f, 0.24f, num3 * 2f + 0.04f), 0f, trim, null, null, Vector2.one * 2f, Vector2.zero);
		void Hip(Vector3 e0, Vector3 e1, Vector3 vector8)
		{
			Vector3 vector7 = ((e0 + e1) * 0.5f - c).normalized + Vector3.up;
			float num6 = Vector3.Distance(e0, e1) / tile;
			float y = Vector3.Distance((e0 + e1) * 0.5f, vector8) / tile;
			TriOut(b, roofMat, e0, e1, vector8, new Vector2(0f, 0f), new Vector2(num6, 0f), new Vector2(num6 * 0.5f, y), vector7);
			TriOut(b, trim, e0, e1, vector8, Vector2.zero, Vector2.right, new Vector2(0.5f, 1f), -vector7);
		}
		void Slope(Vector3 e0, Vector3 e1, Vector3 vector9, Vector3 vector8)
		{
			Vector3 vector7 = ((e0 + e1) * 0.5f - c).normalized + Vector3.up;
			float num6 = Vector3.Distance(e0, e1) / tile;
			float y = Vector3.Distance((e0 + e1) * 0.5f, (vector8 + vector9) * 0.5f) / tile;
			float num7 = (Vector3.Distance(e0, e1) - Vector3.Distance(vector8, vector9)) * 0.5f / tile;
			QuadOut(b, roofMat, e0, e1, vector9, vector8, new Vector2(0f, 0f), new Vector2(num6, 0f), new Vector2(num6 - num7, y), new Vector2(num7, y), vector7);
			QuadOut(b, trim, e0, e1, vector9, vector8, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, -vector7);
		}
	}

	private Material Pbr(Material pbr, Material fallback)
	{
		if (!(pbr != null))
		{
			return fallback;
		}
		return pbr;
	}

	private static void Box6(CityMeshBuilder b, Vector3 center, Vector3 size, Material m)
	{
		b.AddBox(center, size, 0f, m, m, m, new Vector2(2f, 2f), Vector2.zero);
	}

	private void BuildTowerBlock(Rect lot, bool isCore, float dist)
	{
		_trng = new System.Random(seed * 31 + 5);
		TowerFrame towerFrame = new TowerFrame
		{
			cx = lot.center.x,
			z0 = lot.yMin + 0.2f,
			baseY = 0.2f,
			W = Mathf.Min(28f, lot.width - 4f),
			D = Mathf.Min(24.5f, lot.height - 4f),
			floors = Mathf.Max(apartmentFloor + 2, towerFloors)
		};
		_blockHasInterior = true;
		float num = towerFrame.cx - towerFrame.W * 0.5f;
		float num2 = towerFrame.cx + towerFrame.W * 0.5f;
		float num3 = towerFrame.z0 + towerFrame.D;
		Rect[] array = new Rect[3]
		{
			Rect.MinMaxRect(lot.xMin, lot.yMin, num - 2f, lot.yMax),
			Rect.MinMaxRect(num2 + 2f, lot.yMin, lot.xMax, lot.yMax),
			Rect.MinMaxRect(num - 2f, num3 + 2f, num2 + 2f, lot.yMax)
		};
		for (int i = 0; i < array.Length; i++)
		{
			Rect r = array[i];
			if (!(r.width >= 10f) || !(r.height >= 10f))
			{
				continue;
			}
			foreach (Rect item in SplitLots(r, isCore, dist))
			{
				BuildBuilding(item, lot, CoreHeight(dist), detailed: true);
			}
		}
		BuildTower(towerFrame);
	}

	private void BuildTower(TowerFrame t)
	{
		CityPropLibrary props = Props;
		CityMeshBuilder b = new CityMeshBuilder();
		List<Bounds> cols = new List<Bounds>();
		Material facade = _lib.facades[0];
		Material material = Pbr(props?.concreteSmooth, ConcreteMat);
		Material mat = Pbr(props?.concreteDark, ConcreteMat);
		Pbr(props?.plasterOld, IWall);
		Pbr(props?.plasterWhite, IWall);
		Pbr(props?.tilesDark, IFloor);
		Material frameMat = Pbr(props?.brushedSteel, DarkMetal);
		Material material2 = Pbr(props?.blackMetal, DarkMetal);
		Material gravel = Pbr(props?.gravel, _lib.roof);
		float w = t.W;
		float d = t.D;
		float top;
		float num = (top = t.RoofY);
		int num2 = Mathf.Clamp(apartmentFloor - 1, 1, t.floors - 1);
		float num3 = t.StopY(num2);
		List<Hole> holes = new List<Hole>
		{
			new Hole(t.P(0f, 0f, 0f), 11f, 0f, 6.2f),
			new Hole(t.P(0f, 0f, 0f), 13.2f, num3 - t.baseY + 0.8f, num3 - t.baseY + 2.9f)
		};
		float perim = 0f;
		Vector3 vector = t.P((0f - w) * 0.5f, 0f, 0f);
		Vector3 vector2 = t.P(w * 0.5f, 0f, 0f);
		Vector3 vector3 = t.P(w * 0.5f, 0f, d);
		Vector3 vector4 = t.P((0f - w) * 0.5f, 0f, d);
		vector.y = (vector2.y = (vector3.y = (vector4.y = t.baseY)));
		Facade(vector, vector2, holes);
		Facade(vector2, vector3, null);
		Facade(vector3, vector4, null);
		Facade(vector4, vector, null);
		RoofDeck(b, cols, t, gravel, material);
		Reveal(b, cols, t, 0f, 13.2f, num3 + 0.8f, num3 + 2.9f, material);
		Reveal(b, cols, t, 0f, 11f, t.baseY, t.baseY + 6.2f, material2);
		float num4 = num + 4.2f;
		List<Hole> list = new List<Hole>();
		for (int i = 0; i < t.StopCount; i++)
		{
			list.Add(new Hole(t.P(0f, 0f, 14f), 1.2f, t.StopY(i) - t.baseY, t.StopY(i) - t.baseY + 2.2f));
		}
		WallWithHoles(b, cols, mat, t.P(1.25f, t.baseY, 14.25f), Vector3.left, 2.5f, t.baseY, num4 - t.baseY, list, Vector3.back, 0.25f, 2.5f, Vector2.zero, collide: true);
		WallWithHoles(b, cols, mat, t.P(-1.25f, t.baseY, 16.75f), Vector3.right, 2.5f, t.baseY, num4 - t.baseY, null, Vector3.forward, 0.25f, 2.5f, Vector2.zero, collide: true);
		WallWithHoles(b, cols, mat, t.P(-1.25f, t.baseY, 14.25f), Vector3.forward, 2.5f, t.baseY, num4 - t.baseY, null, Vector3.left, 0.25f, 2.5f, Vector2.zero, collide: true);
		WallWithHoles(b, cols, mat, t.P(1.25f, t.baseY, 16.75f), Vector3.back, 2.5f, t.baseY, num4 - t.baseY, null, Vector3.right, 0.25f, 2.5f, Vector2.zero, collide: true);
		b.AddBox(t.P(0f, t.baseY - 0.15f, 15.5f), new Vector3(2.5f, 0.3f, 2.5f), material2);
		List<(string, Bounds)> list2 = new List<(string, Bounds)>();
		BuildLobby(b, cols, t, list2);
		for (int j = 1; j < t.floors; j++)
		{
			BuildLanding(b, cols, t, j, j == num2, list2);
		}
		BuildApartment(b, cols, t, num3, list2);
		BuildRoofHut(b, cols, t, list2);
		Material m = _lib.signs[2 % _lib.signs.Length];
		(Vector2, Vector2) tuple = GlyphColumn(8, _trng);
		Vector3 vector5 = t.P(w * 0.5f + 0.9f, t.baseY + 12f + 8f, 1.2f);
		b.AddBox(vector5, new Vector3(0.4f, 16.5f, 2f), DarkMetal);
		AddPanel(b, m, vector5 + Vector3.right * 0.21f, Vector3.right, 1.8f, 16f, tuple.Item1, tuple.Item2);
		AddPanel(b, m, vector5 + Vector3.left * 0.21f, Vector3.left, 1.8f, 16f, tuple.Item1, tuple.Item2);
		AddFrame(b, _lib.neon[2 % _lib.neon.Length], vector5 + Vector3.right * 0.22f, Vector3.right, 2f, 16.3f, 0.09f);
		Vector3 vector6 = t.P(0f, t.baseY, d * 0.5f);
		GameObject gameObject = Commit(b, "Residential Tower", _buildings, vector6);
		if (addColliders)
		{
			foreach (Bounds item3 in cols)
			{
				BoxCollider boxCollider = gameObject.AddComponent<BoxCollider>();
				boxCollider.center = item3.center - vector6;
				boxCollider.size = item3.size;
			}
		}
		foreach (var item4 in list2)
		{
			string item = item4.Item1;
			Bounds item2 = item4.Item2;
			GameObject obj = new GameObject("Interior (" + item + ")");
			obj.transform.SetParent(gameObject.transform, worldPositionStays: false);
			CityInteriorVolume cityInteriorVolume = obj.AddComponent<CityInteriorVolume>();
			cityInteriorVolume.roomType = item;
			cityInteriorVolume.bounds = item2;
			cityInteriorVolume.doorPosition = t.P(0f, t.baseY, 0f);
			cityInteriorVolume.doorOutward = Vector3.back;
		}
		_doorways.Add(t.P(0f, t.baseY, 0f));
		BuildElevator(gameObject.transform, t, num2);
		PlaceTowerProps(gameObject.transform, t, num3);
		LaptopTerminal.Create(gameObject.transform, t.P(-4.05f, num3 + 0.905f, 7.98f), Quaternion.identity);
		Quaternion rotation = Quaternion.LookRotation((t.P(0f, 0f, 0f) - t.P(0f, 0f, 1f)).normalized, Vector3.up);
		StorageBox.Create(gameObject.transform, t.P(6.7f, num3 + 0.95f, 2.95f), new Vector3(0.5f, 1.9f, 0.8f), rotation, "apartment-locker", "Gun Locker", "Your apartment", 30, new Color(0.35f, 0.85f, 1f));
		StorageBox.Create(gameObject.transform, t.P(5f, num3 + 0.24f, 2.62f), new Vector3(1f, 0.48f, 0.45f), rotation, "apartment-chest", "Storage Chest", "Your apartment", 40, new Color(1f, 0.78f, 0.45f));
		RestBed.Create(gameObject.transform, t.P(5.25f, num3 + 0.6f, 3.25f), rotation, "", "Your apartment", new Vector3(0f, 0f, -0.87f));
		ShopTerminal.Create(gameObject.transform, t.P(-5.6f, t.baseY, 3f), Vector3.right);
		ApartmentClerk.Create(gameObject.transform, t.P(3.6f, t.baseY, 8.95f), Vector3.back, apartmentFloor, seed * 7 + 3);
		MakeSlidingDoor(gameObject.transform, t.P(0f, t.baseY, 0.2f), Vector3.back, 2.2f, 2.8f, Pbr(props?.windowGlass, _lib.darkGlass), frameMat, "Lobby Doors");
		MakeSlidingDoor(gameObject.transform, t.P(0f, num3, 8.5f), Vector3.forward, 1.1f, 2.2f, Pbr(props?.woodFloor, IWood), frameMat, "Apartment Door");
		MakeSlidingDoor(gameObject.transform, t.P(3.46f, num3, 6.8f), Vector3.left, 0.9f, 2.1f, Pbr(props?.lightWood, IWood), frameMat, "Bathroom Door");
		GameObject obj2 = new GameObject("Apartment Reflections");
		obj2.transform.SetParent(gameObject.transform, worldPositionStays: false);
		obj2.transform.position = t.P(0f, num3 + 1.5f, 4.4f);
		ReflectionProbe reflectionProbe = obj2.AddComponent<ReflectionProbe>();
		reflectionProbe.mode = ReflectionProbeMode.Realtime;
		reflectionProbe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
		reflectionProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
		reflectionProbe.size = new Vector3(14f, 3f, 8f);
		reflectionProbe.boxProjection = true;
		reflectionProbe.importance = 2;
		reflectionProbe.resolution = 256;
		reflectionProbe.hdr = true;
		reflectionProbe.blendDistance = 0.5f;
		reflectionProbe.enabled = Application.isPlaying;
		obj2.AddComponent<CityProbeRefresher>();
		GameObject obj3 = new GameObject("Bathroom Reflections");
		obj3.transform.SetParent(gameObject.transform, worldPositionStays: false);
		obj3.transform.position = t.P(5.25f, num3 + 1.5f, 6.85f);
		ReflectionProbe reflectionProbe2 = obj3.AddComponent<ReflectionProbe>();
		reflectionProbe2.mode = ReflectionProbeMode.Realtime;
		reflectionProbe2.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
		reflectionProbe2.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
		reflectionProbe2.size = new Vector3(3.5f, 3f, 3.1f);
		reflectionProbe2.boxProjection = true;
		reflectionProbe2.importance = 3;
		reflectionProbe2.resolution = 128;
		reflectionProbe2.hdr = true;
		reflectionProbe2.blendDistance = 0.1f;
		reflectionProbe2.enabled = Application.isPlaying;
		obj3.AddComponent<CityProbeRefresher>();
		GameObject gameObject2 = new GameObject("Player Spawn");
		gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
		gameObject2.transform.SetPositionAndRotation(t.P(0.4f, num3, 3.2f), Quaternion.LookRotation(Vector3.back, Vector3.up));
		SpawnPoint = gameObject2.AddComponent<CitySpawnPoint>();
		SpawnPoint.label = $"Player Spawn (Apartment, floor {apartmentFloor})";
		void Facade(Vector3 a, Vector3 c, List<Hole> holes2)
		{
			Vector3 normalized = (c - a).normalized;
			float num5 = Vector3.Distance(a, c);
			Vector3 vector7 = Vector3.Cross(Vector3.up, normalized);
			WallWithHoles(b, cols, facade, a, normalized, num5, t.baseY, top - t.baseY, holes2, -vector7, 0.4f, 28f, new Vector2(perim / 28f, 0f), collide: true);
			perim += num5;
		}
	}

	private void WallWithHoles(CityMeshBuilder b, List<Bounds> cols, Material mat, Vector3 origin, Vector3 right, float width, float y0, float height, List<Hole> holes, Vector3 colliderDir, float thick, float tile, Vector2 uvOffset, bool collide)
	{
		origin.y = y0;
		List<Vector4> list = new List<Vector4>();
		if (holes != null)
		{
			foreach (Hole hole in holes)
			{
				float num = Vector3.Dot(hole.center - origin, right);
				float num2 = Mathf.Max(0f, num - hole.width * 0.5f);
				float num3 = Mathf.Min(width, num + hole.width * 0.5f);
				if (num3 - num2 > 0.01f && hole.y1 > 0f && hole.y0 < height)
				{
					list.Add(new Vector4(num2, num3, Mathf.Max(0f, hole.y0), Mathf.Min(height, hole.y1)));
				}
			}
		}
		List<float> list2 = new List<float> { 0f, width };
		foreach (Vector4 item in list)
		{
			list2.Add(item.x);
			list2.Add(item.y);
		}
		list2.Sort();
		for (int i = 0; i < list2.Count - 1; i++)
		{
			float num4 = list2[i];
			float num5 = list2[i + 1];
			if (num5 - num4 < 0.005f)
			{
				continue;
			}
			List<Vector2> list3 = new List<Vector2>();
			foreach (Vector4 item2 in list)
			{
				if (item2.x <= num4 + 0.001f && item2.y >= num5 - 0.001f)
				{
					list3.Add(new Vector2(item2.z, item2.w));
				}
			}
			list3.Sort((Vector2 u, Vector2 v) => u.x.CompareTo(v.x));
			float num6 = 0f;
			foreach (Vector2 item3 in list3)
			{
				if (item3.x > num6 + 0.005f)
				{
					WallQuad(b, cols, mat, origin, right, num4, num5, num6, item3.x, colliderDir, thick, tile, uvOffset, collide);
				}
				num6 = Mathf.Max(num6, item3.y);
			}
			if (height > num6 + 0.005f)
			{
				WallQuad(b, cols, mat, origin, right, num4, num5, num6, height, colliderDir, thick, tile, uvOffset, collide);
			}
		}
	}

	private static void WallQuad(CityMeshBuilder b, List<Bounds> cols, Material mat, Vector3 o, Vector3 r, float xa, float xb, float ya, float yb, Vector3 colliderDir, float thick, float tile, Vector2 uvOff, bool collide)
	{
		Vector3 up = Vector3.up;
		Vector3 vector = o + r * xa + up * ya;
		Vector3 b2 = o + r * xb + up * ya;
		Vector3 vector2 = o + r * xb + up * yb;
		Vector3 d = o + r * xa + up * yb;
		b.AddQuad(mat, vector, b2, vector2, d, new Vector2(xa / tile, ya / tile) + uvOff, new Vector2(xb / tile, ya / tile) + uvOff, new Vector2(xb / tile, yb / tile) + uvOff, new Vector2(xa / tile, yb / tile) + uvOff);
		if (collide && cols != null)
		{
			Vector3 center = (vector + vector2) * 0.5f + colliderDir * (thick * 0.5f);
			cols.Add(new Bounds(center, AxisSize(r, colliderDir, xb - xa, yb - ya, thick)));
		}
	}

	private void RoomBox(CityMeshBuilder b, List<Bounds> cols, TowerFrame t, float lx0, float lz0, float lx1, float lz1, float y0, float h, Material floor, float floorTile, Material wall, float wallTile, Material ceil, float ceilTile, List<Hole>[] holes, bool[] skip = null)
	{
		(Vector3, Vector3, Vector3, float)[] array = new(Vector3, Vector3, Vector3, float)[4]
		{
			(t.P(lx1, y0, lz0), Vector3.left, Vector3.back, lx1 - lx0),
			(t.P(lx1, y0, lz1), Vector3.back, Vector3.right, lz1 - lz0),
			(t.P(lx0, y0, lz1), Vector3.right, Vector3.forward, lx1 - lx0),
			(t.P(lx0, y0, lz0), Vector3.forward, Vector3.left, lz1 - lz0)
		};
		for (int i = 0; i < 4; i++)
		{
			if (skip == null || !skip[i])
			{
				(Vector3, Vector3, Vector3, float) tuple = array[i];
				WallWithHoles(b, cols, wall, tuple.Item1, tuple.Item2, tuple.Item4, y0, h, (holes != null) ? holes[i] : null, tuple.Item3, 0.2f, wallTile, Vector2.zero, collide: true);
			}
		}
		Vector3 vector = t.P(lx0, y0, lz0);
		Vector3 vector2 = t.P(lx1, y0, lz1);
		FloorQuad(b, floor, vector.x, vector.z, vector2.x, vector2.z, y0 + 0.002f, floorTile);
		float num = y0 + h;
		b.AddQuad(ceil, new Vector3(vector.x, num, vector.z), new Vector3(vector.x, num, vector2.z), new Vector3(vector2.x, num, vector2.z), new Vector3(vector2.x, num, vector.z), new Vector2(vector.x, vector.z) / ceilTile, new Vector2(vector.x, vector2.z) / ceilTile, new Vector2(vector2.x, vector2.z) / ceilTile, new Vector2(vector2.x, vector.z) / ceilTile);
		cols.Add(new Bounds(new Vector3((vector.x + vector2.x) * 0.5f, y0 - 0.1f, (vector.z + vector2.z) * 0.5f), new Vector3(vector2.x - vector.x + 0.4f, 0.2f, vector2.z - vector.z + 0.4f)));
		cols.Add(new Bounds(new Vector3((vector.x + vector2.x) * 0.5f, num + 0.1f, (vector.z + vector2.z) * 0.5f), new Vector3(vector2.x - vector.x + 0.4f, 0.2f, vector2.z - vector.z + 0.4f)));
	}

	private static List<Hole>[] Holes(List<Hole> front = null, List<Hole> right = null, List<Hole> back = null, List<Hole> left = null)
	{
		return new List<Hole>[4] { front, right, back, left };
	}

	private void Reveal(CityMeshBuilder b, List<Bounds> cols, TowerFrame t, float lxCenter, float width, float y0, float y1, Material m)
	{
		float num = 0.4f;
		b.AddBox(t.P(lxCenter, y0 - 0.05f, num * 0.5f), new Vector3(width, 0.1f, num + 0.05f), m);
		b.AddBox(t.P(lxCenter, y1 + 0.05f, num * 0.5f), new Vector3(width, 0.1f, num + 0.05f), 0f, m, m, m, Vector2.one, Vector2.zero);
		for (int i = -1; i <= 1; i += 2)
		{
			b.AddBox(t.P(lxCenter + (float)i * (width * 0.5f + 0.05f), (y0 + y1) * 0.5f, num * 0.5f), new Vector3(0.1f, y1 - y0 + 0.2f, num + 0.05f), m);
		}
	}

	private void BuildLobby(CityMeshBuilder b, List<Bounds> cols, TowerFrame t, List<(string, Bounds)> volumes)
	{
		CityPropLibrary props = Props;
		float baseY = t.baseY;
		float num = 6.7f;
		List<Hole> back = new List<Hole>
		{
			new Hole(t.P(0f, 0f, 14f), 1.2f, 0f, 2.2f)
		};
		List<Hole> front = new List<Hole>
		{
			new Hole(t.P(0f, 0f, 0.4f), 11f, 0f, 6.2f)
		};
		RoomBox(b, cols, t, -6f, 0.4f, 6f, 14f, baseY, num, Pbr(props?.tilesDark, IFloor), 2f, Pbr(props?.concreteSmooth, ConcreteMat), 2.5f, Pbr(props?.metalPanels, ICeil), 2f, Holes(front, null, back));
		Material m = Pbr(props?.windowGlass, _lib.darkGlass);
		Material mat = Pbr(props?.blackMetal, DarkMetal);
		for (float num2 = -5.5f; num2 <= 5.51f; num2 += 2.2f)
		{
			if (!(Mathf.Abs(num2) < 1.2f))
			{
				b.AddBox(t.P(num2, baseY + 3.1f, 0.2f), new Vector3(0.08f, 6.2f, 0.12f), mat);
			}
		}
		b.AddBox(t.P(0f, baseY + 3.05f, 0.2f), new Vector3(11f, 0.1f, 0.12f), mat);
		(float, float)[] array = new(float, float)[2]
		{
			(-5.5f, -1.15f),
			(1.15f, 5.5f)
		};
		for (int i = 0; i < array.Length; i++)
		{
			var (num3, num4) = array[i];
			AddPanel(b, m, t.P((num3 + num4) * 0.5f, baseY + 1.5f, 0.2f), Vector3.back, num4 - num3, 3f, Vector2.zero, Vector2.one);
			cols.Add(new Bounds(t.P((num3 + num4) * 0.5f, baseY + 1.5f, 0.2f), new Vector3(num4 - num3, 3f, 0.1f)));
		}
		AddPanel(b, m, t.P(0f, baseY + 4.65f, 0.2f), Vector3.back, 11f, 3.1f, Vector2.zero, Vector2.one);
		Material mat2 = Pbr(props?.woodFloor, IWood);
		b.AddBox(t.P(3.6f, baseY + 0.55f, 8f), new Vector3(3.2f, 1.1f, 0.8f), mat);
		b.AddBox(t.P(3.6f, baseY + 1.12f, 8f), new Vector3(3.3f, 0.05f, 0.9f), mat2);
		b.AddBox(t.P(3.6f, baseY + 0.1f, 7.58f), new Vector3(3.1f, 0.04f, 0.03f), _lib.neon[1]);
		cols.Add(new Bounds(t.P(3.6f, baseY + 0.57f, 8f), new Vector3(3.3f, 1.15f, 0.9f)));
		Material m2 = _lib.signs[1];
		(Vector2, Vector2) tuple2 = GlyphRow(6, _trng);
		b.AddBox(t.P(3.6f, baseY + 4.2f, 13.93f), new Vector3(3.6f, 0.9f, 0.08f), DarkMetal);
		AddPanel(b, m2, t.P(3.6f, baseY + 4.2f, 13.88f), Vector3.back, 3.3f, 0.55f, tuple2.Item1, tuple2.Item2);
		Material mat3 = Pbr(props?.brushedSteel, DarkMetal);
		for (int j = 0; j < 5; j++)
		{
			for (int k = 0; k < 8; k++)
			{
				Vector3 vector = t.P(-5.96f, baseY + 0.9f + (float)j * 0.36f, 6f + (float)k * 0.42f);
				b.AddBox(vector, new Vector3(0.06f, 0.32f, 0.38f), mat3);
				b.AddBox(vector + new Vector3(0.035f, 0.08f, 0f), new Vector3(0.01f, 0.03f, 0.12f), DarkMetal);
			}
		}
		for (int l = 0; l < 3; l++)
		{
			Box6(b, t.P(0f, baseY + num - 0.035f, 3f + (float)l * 4f), new Vector3(8.1f, 0.07f, 0.22f), Pbr(props?.blackMetal, DarkMetal));
			Box6(b, t.P(0f, baseY + num - 0.072f, 3f + (float)l * 4f), new Vector3(7.96f, 0.006f, 0.14f), _lib.lampCool);
		}
		AddPointLight(t.P(0f, baseY + 5.5f, 5f), new Color(0.85f, 0.9f, 1f), 14f, 13f, "Lobby Light", 12f);
		AddPointLight(t.P(0f, baseY + 4.5f, 11f), new Color(0.85f, 0.9f, 1f), 9f, 9f, "Lobby Light", 12f);
		AddPointLight(t.P(3.6f, baseY + 2f, 7f), SignColor(m2), 4f, 6f, "Reception Light", 12f);
		volumes.Add(("Lobby", BoundsOf(t, -6f, 0.4f, 6f, 14f, baseY, num)));
	}

	private Bounds BoundsOf(TowerFrame t, float lx0, float lz0, float lx1, float lz1, float y0, float h)
	{
		Bounds result = new Bounds(t.P(lx0, y0, lz0), Vector3.zero);
		result.Encapsulate(t.P(lx1, y0 + h, lz1));
		return result;
	}

	private void BuildLanding(CityMeshBuilder b, List<Bounds> cols, TowerFrame t, int stop, bool apartmentFloorLanding, List<(string, Bounds)> volumes)
	{
		CityPropLibrary props = Props;
		float num = t.StopY(stop);
		float num2 = 2.9f;
		List<Hole> back = new List<Hole>
		{
			new Hole(t.P(0f, 0f, 14f), 1.2f, 0f, 2.2f)
		};
		List<Hole> front = (apartmentFloorLanding ? new List<Hole>
		{
			new Hole(t.P(0f, 0f, 10.8f), 1.8f, 0f, num2)
		} : null);
		RoomBox(b, cols, t, -2.6f, 10.8f, 2.6f, 14f, num, num2, Pbr(props?.tilesDark, IFloor), 2f, Pbr(props?.plasterOld, IWall), 2.5f, Pbr(props?.plasterWhite, ICeil), 2f, Holes(front, null, back));
		string text = t.StopName(stop);
		float num3 = 0.7f;
		float num4 = CitySegmentText.Width(text, num3);
		CitySegmentText.Build(b, DarkMetal, t.P(-1.35f - num4, num + 1f, 13.985f), Vector3.right, Vector3.up, num3, text);
		if (!apartmentFloorLanding)
		{
			Material mat = Pbr(props?.woodFloor, IWood);
			b.AddBox(t.P(0f, num + 1.05f, 10.83f), new Vector3(1f, 2.1f, 0.06f), mat);
			b.AddBox(t.P(0f, num + 1.1f, 10.82f), new Vector3(1.16f, 2.24f, 0.03f), DarkMetal);
			b.AddBox(t.P(0.38f, num + 1f, 10.87f), new Vector3(0.12f, 0.03f, 0.05f), Pbr(props?.brushedSteel, DarkMetal));
			(Vector2, Vector2) tuple = GlyphRow(3, _trng);
			AddPanel(b, _lib.signs[1], t.P(0f, num + 2.4f, 10.83f), Vector3.forward, 0.45f, 0.15f, tuple.Item1, tuple.Item2);
		}
		Box6(b, t.P(0f, num + num2 - 0.025f, 12.4f), new Vector3(1.26f, 0.05f, 0.24f), Pbr(props?.brushedSteel, DarkMetal));
		Box6(b, t.P(0f, num + num2 - 0.052f, 12.4f), new Vector3(1.18f, 0.006f, 0.16f), _lib.lampCool);
		AddPointLight(t.P(0f, num + num2 - 0.5f, 12.4f), new Color(0.9f, 0.93f, 1f), 4f, 3.6f, "Landing Light", 10.5f);
		volumes.Add(("Landing " + text, BoundsOf(t, -2.6f, 10.8f, 2.6f, 14f, num, num2)));
	}

	private void BuildApartment(CityMeshBuilder b, List<Bounds> cols, TowerFrame t, float y0, List<(string, Bounds)> volumes)
	{
		CityPropLibrary props = Props;
		float h = 3f;
		Material material = Pbr(props?.plasterWhite, IWall);
		Material material2 = Pbr(props?.lightWood, IWood);
		Material marble = Pbr(props?.marble, ConcreteMat);
		Material material3 = Pbr(props?.tilesWhite, IWall);
		Material floor = Pbr(props?.tilesTerrazzo, IFloor);
		Material material4 = Pbr(props?.upholstery, Fabric(3));
		Material material5 = Pbr(props?.linen, Pbr(props?.paintWhite, _lib.paint));
		Material material6 = Pbr(props?.ceramic, _lib.paint);
		Material m = Pbr(props?.mirror, _lib.darkGlass);
		Material m2 = Pbr(props?.curtain, material4);
		Material material7 = Pbr(props?.blanket, material4);
		Material material8 = Pbr(props?.chrome, DarkMetal);
		Material material9 = Pbr(props?.brushedSteel, DarkMetal);
		Material material10 = Pbr(props?.blackMetal, DarkMetal);
		Material m3 = Pbr(props?.windowGlass, _lib.darkGlass);
		Material mat = Pbr(props?.carpet, Fabric(1));
		Color color = new Color(1f, 0.79f, 0.6f);
		Color c = new Color(1f, 0.92f, 0.82f);
		Color c2 = new Color(0.92f, 0.96f, 1f);
		List<Hole> front = new List<Hole>
		{
			new Hole(t.P(0f, 0f, 8.6f), 1.1f, 0f, 2.2f)
		};
		RoomBox(b, cols, t, -0.9f, 8.6f, 0.9f, 10.8f, y0, 2.9f, Pbr(props?.carpet, IFloor), 2f, Pbr(props?.plasterOld, IWall), 2.5f, Pbr(props?.ceilingPaint, ICeil), 2f, Holes(front), new bool[4] { false, false, true, false });
		volumes.Add(("Corridor", BoundsOf(t, -0.9f, 8.6f, 0.9f, 10.8f, y0, 2.9f)));
		AddPointLight(t.P(0f, y0 + 2.3f, 9.7f), color, 3f, 3.5f, "Corridor Light", 10.5f);
		Downlight(0f, 9.7f);
		for (int i = -1; i <= 1; i += 2)
		{
			b.AddBox(t.P((float)i * 0.61f, y0 + 1.1f, 8.5f), new Vector3(0.12f, 2.2f, 0.24f), material9);
		}
		b.AddBox(t.P(0f, y0 + 2.26f, 8.5f), new Vector3(1.34f, 0.12f, 0.24f), 0f, material9, material9, material9, Vector2.one, Vector2.zero);
		GlyphRow(3, _trng);
		string text = ApartmentClerk.UnitFor(apartmentFloor);
		float num = 0.16f;
		float num2 = CitySegmentText.Width(text, num);
		b.AddBox(t.P(0f, y0 + 2.5f, 8.62f), new Vector3(num2 + 0.12f, num + 0.1f, 0.02f), material9);
		CitySegmentText.Build(b, DarkMetal, t.P(num2 * 0.5f, y0 + 2.5f - num * 0.5f, 8.635f), Vector3.left, Vector3.up, num, text);
		List<Hole> front2 = new List<Hole>
		{
			new Hole(t.P(0f, 0f, 0.4f), 13.2f, 0.8f, 2.9f)
		};
		List<Hole> back = new List<Hole>
		{
			new Hole(t.P(0f, 0f, 8.4f), 1.1f, 0f, 2.2f)
		};
		Material ceil = Pbr(props?.ceilingPaint, material);
		RoomBox(b, cols, t, -7f, 0.4f, 7f, 8.4f, y0, h, Pbr(props?.woodFloor, IFloor), 2.2f, material, 2.5f, ceil, 2f, Holes(front2, null, back));
		volumes.Add(("Apartment", BoundsOf(t, -7f, 0.4f, 7f, 8.4f, y0, h)));
		for (float num3 = -6.6f; num3 <= 6.61f; num3 += 3.3f)
		{
			b.AddBox(t.P(num3, y0 + 1.85f, 0.22f), new Vector3(0.07f, 2.1f, 0.1f), material10);
		}
		b.AddBox(t.P(0f, y0 + 2.35f, 0.22f), new Vector3(13.2f, 0.06f, 0.1f), material10);
		AddPanel(b, m3, t.P(0f, y0 + 1.85f, 0.2f), Vector3.back, 13.2f, 2.1f, Vector2.zero, Vector2.one);
		Col(t.P(0f, y0 + 1.85f, 0.22f), new Vector3(13.2f, 2.1f, 0.1f));
		Curtain(b, t, -6.97f, -6.12f, 0.56f, y0 + 0.015f, h - 0.05f, 8, 0.07f, m2);
		Curtain(b, t, 6.12f, 6.97f, 0.56f, y0 + 0.015f, h - 0.05f, 8, 0.07f, m2);
		Box6(b, t.P(0f, y0 + h - 0.02f, 0.56f), new Vector3(13.9f, 0.03f, 0.05f), material10);
		Skirt(-7f, 0.407f, 7f, 0.407f);
		Skirt(-6.993f, 0.4f, -6.993f, 8.4f);
		Skirt(6.993f, 0.4f, 6.993f, 5.2f);
		Skirt(-7f, 8.393f, -0.62f, 8.393f);
		Skirt(0.62f, 8.393f, 3.4f, 8.393f);
		Skirt(3.393f, 5.2f, 3.393f, 6.33f);
		Skirt(3.393f, 7.27f, 3.393f, 8.4f);
		Skirt(3.4f, 5.193f, 7f, 5.193f);
		Skirt(3.393f, 2.7f, 3.393f, 5.2f);
		Skirt(3.527f, 2.7f, 3.527f, 5.2f);
		Skirt(3.4f, 2.693f, 3.52f, 2.693f);
		float num4 = 6.8f;
		float num5 = 0.9f;
		float num6 = 2.1f;
		RoomBox(b, cols, t, 3.52f, 5.3199997f, 6.98f, 8.38f, y0 + 0.005f, h - 0.015f, floor, 1.2f, material3, 1f, ceil, 2f, Holes(null, null, null, new List<Hole>
		{
			new Hole(t.P(3.52f, 0f, num4), num5, 0f, num6)
		}));
		volumes.Add(("Bathroom", BoundsOf(t, 3.52f, 5.3199997f, 6.98f, 8.38f, y0, h)));
		WallWithHoles(b, cols, material, t.P(3.4f, y0, 8.4f), Vector3.back, 3.1999998f, y0, h, new List<Hole>
		{
			new Hole(t.P(3.4f, 0f, num4), num5, 0f, num6)
		}, Vector3.right, 0.12f, 2.5f, Vector2.zero, collide: true);
		WallWithHoles(b, cols, material, t.P(3.4f, y0, 5.2f), Vector3.right, 3.6f, y0, h, null, Vector3.forward, 0.12f, 2.5f, Vector2.zero, collide: true);
		for (int j = -1; j <= 1; j += 2)
		{
			b.AddBox(t.P(3.46f, y0 + num6 * 0.5f, num4 + (float)j * (num5 * 0.5f + 0.02f)), new Vector3(0.14999999f, num6, 0.04f), material2);
		}
		b.AddBox(t.P(3.46f, y0 + num6 + 0.02f, num4), new Vector3(0.14999999f, 0.04f, num5 + 0.08f), 0f, material2, material2, material2, Vector2.one, Vector2.zero);
		float lx = 4.45f;
		float num7 = 8.13f;
		Box6(b, t.P(lx, y0 + 0.5f, num7), new Vector3(1.1f, 0.62f, 0.48f), material2);
		b.AddBox(t.P(lx, y0 + 0.83f, num7 - 0.01f), new Vector3(1.14f, 0.04f, 0.52f), marble);
		b.AddBox(t.P(lx, y0 + 0.88f, num7 - 0.03f), new Vector3(0.5f, 0.07f, 0.36f), material6);
		b.AddBox(t.P(lx, y0 + 1f, num7 + 0.17f), new Vector3(0.035f, 0.26f, 0.035f), material8);
		b.AddBox(t.P(lx, y0 + 1.11f, num7 + 0.08f), new Vector3(0.03f, 0.03f, 0.18f), material8);
		b.AddBox(t.P(lx, y0 + 1.55f, 8.37f), new Vector3(0.98f, 0.84f, 0.015f), material10);
		AddPanel(b, m, t.P(lx, y0 + 1.55f, 8.36f), Vector3.back, 0.94f, 0.8f, Vector2.zero, Vector2.one);
		Glow(t.P(lx, y0 + 2.04f, 8.33f), new Vector3(0.8f, 0.035f, 0.05f), _lib.lampCool);
		Col(t.P(lx, y0 + 0.45f, num7), new Vector3(1.14f, 0.9f, 0.52f));
		float num8 = 6.98f;
		float lz = 6.2f;
		b.AddBox(t.P(num8 - 0.1f, y0 + 0.62f, lz), new Vector3(0.2f, 0.44f, 0.44f), material6);
		b.AddBox(t.P(num8 - 0.1f, y0 + 0.85f, lz), new Vector3(0.22f, 0.03f, 0.46f), material6);
		b.AddBox(t.P(num8 - 0.1f, y0 + 0.875f, lz), new Vector3(0.06f, 0.01f, 0.1f), material8);
		b.AddPrism(t.P(num8 - 0.42f, y0, lz), 0.15f, 0.32f, 20, material6, material6, Vector2.one, Vector2.zero);
		b.AddPrism(t.P(num8 - 0.44f, y0 + 0.3f, lz), 0.22f, 0.1f, 24, material6, material6, Vector2.one, Vector2.zero);
		b.AddPrism(t.P(num8 - 0.44f, y0 + 0.4f, lz), 0.225f, 0.025f, 24, material5, material5, Vector2.one, Vector2.zero);
		Col(t.P(num8 - 0.33f, y0 + 0.43f, lz), new Vector3(0.66f, 0.86f, 0.48f));
		float num9 = 5.6f;
		float num10 = 6.95f;
		float num11 = (num9 + 6.98f) * 0.5f;
		float lz2 = (num10 + 8.38f) * 0.5f;
		b.AddBox(t.P(num11, y0 + 0.03f, lz2), new Vector3(6.98f - num9, 0.06f, 8.38f - num10), material6);
		b.AddPrism(t.P(num11, y0 + 0.061f, lz2), 0.05f, 0.003f, 12, material10, material10, Vector2.one, Vector2.zero);
		AddPanel(b, m3, t.P(num11 + 0.3f, y0 + 1.08f, num10), Vector3.back, 6.98f - num9 - 0.6f, 2f, Vector2.zero, Vector2.one);
		AddPanel(b, m3, t.P(num9, y0 + 1.08f, (num10 + 8.38f) * 0.5f + 0.25f), Vector3.left, 8.38f - num10 - 0.5f, 2f, Vector2.zero, Vector2.one);
		b.AddBox(t.P(num11 + 0.3f, y0 + 2.09f, num10), new Vector3(6.98f - num9 - 0.6f, 0.02f, 0.02f), material8);
		b.AddBox(t.P(num9, y0 + 2.09f, (num10 + 8.38f) * 0.5f + 0.25f), new Vector3(0.02f, 0.02f, 8.38f - num10 - 0.5f), material8);
		Col(t.P(num11 + 0.3f, y0 + 1.08f, num10), new Vector3(6.98f - num9 - 0.6f, 2f, 0.04f));
		Col(t.P(num9, y0 + 1.08f, (num10 + 8.38f) * 0.5f + 0.25f), new Vector3(0.04f, 2f, 8.38f - num10 - 0.5f));
		b.AddBox(t.P(num11, y0 + 1.55f, 8.36f), new Vector3(0.03f, 0.95f, 0.03f), material8);
		b.AddBox(t.P(num11, y0 + 2.03f, 8.22f), new Vector3(0.03f, 0.03f, 0.28f), material8);
		b.AddPrism(t.P(num11, y0 + 2f, 8.1f), 0.13f, 0.02f, 20, material8, material8, Vector2.one, Vector2.zero);
		b.AddBox(t.P(num11, y0 + 1.1f, 8.36f), new Vector3(0.16f, 0.16f, 0.03f), material8);
		b.AddBox(t.P(4.9f, y0 + 1.25f, 5.37f), new Vector3(0.6f, 0.02f, 0.02f), material8);
		Box6(b, t.P(4.9f, y0 + 0.98f, 5.39f), new Vector3(0.5f, 0.55f, 0.04f), material7);
		b.AddBox(t.P(5.2f, y0 + 0.006f, 7.35f), new Vector3(0.55f, 0.012f, 0.8f), material5);
		Downlight(4.6f, 6.4f);
		Downlight(5.9f, 6.4f);
		Downlight(num11, lz2);
		Lamp(5.1f, 2.6f, 6.8f, c2, 4.5f, 4f, "Bathroom Light");
		Lamp(lx, 1.9f, 7.85f, c2, 1.2f, 2f, "Mirror Light");
		b.AddBox(t.P(3.46f, y0 + h * 0.5f, 3.9499998f), new Vector3(0.12f, h, MathF.PI * 113f / 142f), 0f, material, null, null, new Vector2(2.5f, 2.5f), Vector2.zero);
		Col(t.P(3.46f, y0 + h * 0.5f, 3.9499998f), new Vector3(0.12f, h, MathF.PI * 113f / 142f));
		float num12 = 5.25f;
		float num13 = 4.12f;
		b.AddBox(t.P(num12, y0 + 0.15f, num13), new Vector3(1.72f, 0.3f, 2.1f), material2);
		b.AddBox(t.P(num12, y0 + 0.41f, num13 - 0.02f), new Vector3(1.62f, 0.22f, 2f), material5);
		b.AddBox(t.P(num12, y0 + 0.54f, num13 - 0.3f), new Vector3(1.68f, 0.07f, 1.48f), material7);
		for (int k = -1; k <= 1; k += 2)
		{
			b.AddBox(t.P(num12 + (float)k * 0.83f, y0 + 0.43f, num13 - 0.3f), new Vector3(0.025f, 0.2f, 1.48f), material7);
		}
		b.AddBox(t.P(num12, y0 + 0.43f, num13 - 1.045f), new Vector3(1.685f, 0.2f, 0.025f), material7);
		b.AddBox(t.P(num12, y0 + 0.58f, num13 + 0.4f), new Vector3(1.68f, 0.05f, 0.22f), material5);
		for (int l = -1; l <= 1; l += 2)
		{
			b.AddBox(t.P(num12 + (float)l * 0.4f, y0 + 0.6f, num13 + 0.76f), new Vector3(0.62f, 0.14f, 0.38f), material5);
		}
		b.AddBox(t.P(num12, y0 + 0.78f, 5.16f), new Vector3(1.8f, 0.95f, 0.07f), material4);
		Col(t.P(num12, y0 + 0.3f, num13), new Vector3(1.72f, 0.6f, 2.1f));
		b.AddBox(t.P(num12, y0 + 0.006f, num13 - 0.6f), new Vector3(2.4f, 0.012f, 1.9f), mat);
		for (int n = -1; n <= 1; n += 2)
		{
			b.AddBox(t.P(num12 + (float)n * 1.15f, y0 + 1.32f, 5.16f), new Vector3(0.14f, 0.2f, 0.07f), _lib.lampWarm);
			Lamp(num12 + (float)n * 1.15f, 1.25f, 4.8999996f, color, 0.9f, 2.4f, "Reading Light");
		}
		float num14 = 1.5f;
		b.AddBox(t.P(6.68f, y0 + 1.15f, num14), new Vector3(0.6f, 2.3f, 1.9f), material2);
		b.AddBox(t.P(6.375f, y0 + 1.15f, num14), new Vector3(0.012f, 2.2f, 0.012f), material10);
		for (int num15 = -1; num15 <= 1; num15 += 2)
		{
			b.AddBox(t.P(6.37f, y0 + 1.1f, num14 + (float)num15 * 0.08f), new Vector3(0.02f, 0.35f, 0.02f), material9);
		}
		Col(t.P(6.68f, y0 + 1.15f, num14), new Vector3(0.6f, 2.3f, 1.9f));
		Downlight(num12, 2.2f);
		Downlight(num12, 3.6f);
		Lamp(num12, 2.6f, 2.6f, color, 3f, 5f, "Bedroom Light");
		b.AddBox(t.P(-6.55f, y0 + 0.975f, 8f), new Vector3(0.8f, 1.95f, 0.72f), material9);
		b.AddBox(t.P(-6.55f, y0 + 1.22f, 7.638f), new Vector3(0.79f, 0.008f, 0.006f), material10);
		b.AddBox(t.P(-6.55f, y0 + 0.055f, 7.637f), new Vector3(0.7f, 0.07f, 0.006f), material10);
		(float, float)[] array = new(float, float)[2]
		{
			(0.62f, 1.16f),
			(1.3f, 1.75f)
		};
		for (int num16 = 0; num16 < array.Length; num16++)
		{
			var (num17, num18) = array[num16];
			b.AddBox(t.P(-6.2f, y0 + (num17 + num18) * 0.5f, 7.6f), new Vector3(0.022f, num18 - num17, 0.022f), material8);
			for (int num19 = 0; num19 < 2; num19++)
			{
				b.AddBox(t.P(-6.2f, y0 + ((num19 == 0) ? (num17 + 0.02f) : (num18 - 0.02f)), 7.623f), new Vector3(0.018f, 0.018f, 0.03f), material8);
			}
		}
		Col(t.P(-6.55f, y0 + 0.975f, 8f), new Vector3(0.8f, 1.95f, 0.72f));
		float num20 = -6.12f;
		float num21 = -2.2f;
		float lx2 = (num20 + num21) * 0.5f;
		float num22 = num21 - num20;
		b.AddBox(t.P(lx2, y0 + 0.05f, 8.12f), new Vector3(num22, 0.1f, 0.5f), material10);
		b.AddBox(t.P((num20 + -5.27f) * 0.5f, y0 + 0.48f, 8.08f), new Vector3(-5.27f - num20, 0.76f, 0.6f), material2);
		b.AddBox(t.P((-4.73f + num21) * 0.5f, y0 + 0.48f, 8.08f), new Vector3(num21 - -4.73f, 0.76f, 0.6f), material2);
		float num23 = 0.695f;
		b.AddBox(t.P(-5f, y0 + (0.1f + num23) * 0.5f, 8.08f), new Vector3(0.53999996f, num23 - 0.1f, 0.6f), material2);
		b.AddBox(t.P(-5f, y0 + (num23 + 0.865f) * 0.5f, 7.79f), new Vector3(0.53999996f, 0.865f - num23, 0.02f), material2);
		for (float num24 = num20 + 0.6f; num24 < num21 - 0.1f; num24 += 0.6f)
		{
			b.AddBox(t.P(num24, y0 + 0.48f, 7.775f), new Vector3(0.008f, 0.72f, 0.008f), material10);
		}
		for (float num25 = num20 + 0.3f; num25 < num21; num25 += 0.6f)
		{
			b.AddBox(t.P(num25, y0 + 0.78f, 7.77f), new Vector3(0.3f, 0.015f, 0.02f), material9);
		}
		Top(num20 - 0.02f, 7.75f, -5.27f, 8.39f);
		Top(-4.73f, 7.75f, num21 + 0.02f, 8.39f);
		Top(-5.27f, 7.75f, -4.73f, 7.86f);
		Top(-5.27f, 8.24f, -4.73f, 8.39f);
		Box6(b, t.P(-5f, y0 + 0.905f - 0.19f, 8.05f), new Vector3(0.53999996f, 0.008f, 0.37999964f), material9);
		Box6(b, t.P(-5.266f, y0 + 0.905f - 0.095f, 8.05f), new Vector3(0.008f, 0.19f, 0.37999964f), material9);
		Box6(b, t.P(-4.734f, y0 + 0.905f - 0.095f, 8.05f), new Vector3(0.008f, 0.19f, 0.37999964f), material9);
		Box6(b, t.P(-5f, y0 + 0.905f - 0.095f, 7.8640003f), new Vector3(0.53999996f, 0.19f, 0.008f), material9);
		Box6(b, t.P(-5f, y0 + 0.905f - 0.095f, 8.236f), new Vector3(0.53999996f, 0.19f, 0.008f), material9);
		b.AddPrism(t.P(-5f, y0 + 0.905f - 0.19f + 0.004f, 8.05f), 0.04f, 0.002f, 16, material10, material10, Vector2.one, Vector2.zero);
		b.AddBox(t.P(-5f, y0 + 1.07f, 8.3f), new Vector3(0.03f, 0.32f, 0.03f), material8);
		b.AddBox(t.P(-5f, y0 + 1.22f, 8.19f), new Vector3(0.03f, 0.03f, 0.22f), material8);
		b.AddBox(t.P(-3.2f, y0 + 0.91f, 8.05f), new Vector3(0.6f, 0.01f, 0.5f), material10);
		for (int num26 = -1; num26 <= 1; num26 += 2)
		{
			for (int num27 = -1; num27 <= 1; num27 += 2)
			{
				Vector3 vector = t.P(-3.2f + (float)num26 * 0.14f, y0 + 0.9151f, 8.05f + (float)num27 * 0.11f);
				float num28 = ((num27 > 0) ? 0.085f : 0.07f);
				b.AddPrism(vector, num28, 0.0008f, 28, material9, material9, Vector2.one, Vector2.zero);
				b.AddPrism(vector + Vector3.up * 0.0009f, num28 - 0.006f, 0.0006f, 28, material10, material10, Vector2.one, Vector2.zero);
			}
		}
		Box6(b, t.P(-3.2f, y0 + 1.95f, 8.15f), new Vector3(0.72f, 0.18f, 0.48f), material9);
		b.AddBox(t.P(-3.2f, y0 + 2.5f, 8.25f), new Vector3(0.3f, 0.92f, 0.28f), material9);
		AddPanel(b, material3, t.P(lx2, y0 + 1.2f, 8.375f), Vector3.back, num22, 0.6f, Vector2.zero, new Vector2(num22 / 1f, 0.6f));
		Box6(b, t.P(-4.86f, y0 + 1.85f, 8.2f), new Vector3(2.52f, 0.7f, 0.36f), material2);
		for (int num29 = 1; num29 < 4; num29++)
		{
			b.AddBox(t.P(-6.12f + (float)num29 * 0.63f, y0 + 1.85f, 8.018f), new Vector3(0.006f, 0.68f, 0.006f), material10);
		}
		for (int num30 = 0; num30 < 4; num30++)
		{
			b.AddBox(t.P(-6.12f + (float)num30 * 0.63f + ((num30 % 2 == 0) ? 0.58f : 0.05f), y0 + 1.56f, 8.01f), new Vector3(0.012f, 0.1f, 0.018f), material10);
		}
		Glow(t.P(-4.86f, y0 + 1.493f, 8.1f), new Vector3(2.4f, 0.012f, 0.03f), _lib.lampWarm);
		Col(t.P(lx2, y0 + 0.45f, 8.08f), new Vector3(num22, 0.9f, 0.64f));
		Lamp(-4.86f, 1.3f, 7.95f, color, 1.6f, 2.6f, "Under-cabinet");
		b.AddBox(t.P(-4.2f, y0 + 0.45f, 5.95f), new Vector3(1.9f, 0.9f, 0.62f), material2);
		b.AddBox(t.P(-4.2f, y0 + 0.92f, 5.82f), new Vector3(2f, 0.04f, 0.95f), marble);
		Col(t.P(-4.2f, y0 + 0.47f, 5.9f), new Vector3(2f, 0.94f, 0.8f));
		Downlight(-4.9f, 7.2f);
		Downlight(-3.5f, 7.2f);
		Lamp(-4.2f, 2.3f, 6.2f, color, 4f, 5.5f, "Kitchen Light");
		float num31 = 2.4f;
		b.AddBox(t.P(-6.97f, y0 + 1.45f, num31), new Vector3(0.04f, 0.92f, 1.62f), material10);
		(Vector2, Vector2) tuple2 = AdCell(_trng);
		AddPanel(b, _lib.billboards[0], t.P(-6.945f, y0 + 1.45f, num31), Vector3.right, 1.56f, 0.86f, tuple2.Item1, tuple2.Item2);
		Lamp(-6.3f, 1.4f, num31, new Color(0.6f, 0.72f, 1f), 0.9f, 3.2f, "TV Glow");
		float num32 = -3.1f;
		b.AddBox(t.P(num32, y0 + 0.25f, num31), new Vector3(0.95f, 0.3f, 2.4f), material4);
		for (int num33 = -1; num33 <= 1; num33++)
		{
			b.AddBox(t.P(num32 - 0.08f, y0 + 0.47f, num31 + (float)num33 * 0.74f), new Vector3(0.78f, 0.14f, 0.72f), material4);
			b.AddBox(t.P(num32 + 0.24f, y0 + 0.74f, num31 + (float)num33 * 0.74f), new Vector3(0.16f, 0.42f, 0.7f), material4);
		}
		b.AddBox(t.P(num32 + 0.38f, y0 + 0.62f, num31), new Vector3(0.2f, 0.5f, 2.3f), material4);
		for (int num34 = -1; num34 <= 1; num34 += 2)
		{
			b.AddBox(t.P(num32, y0 + 0.42f, num31 + (float)num34 * 1.12f), new Vector3(0.95f, 0.42f, 0.16f), material4);
			for (int num35 = -1; num35 <= 1; num35 += 2)
			{
				b.AddBox(t.P(num32 + (float)num35 * 0.4f, y0 + 0.05f, num31 + (float)num34 * 1.1f), new Vector3(0.05f, 0.1f, 0.05f), material10);
			}
		}
		Col(t.P(num32, y0 + 0.42f, num31), new Vector3(0.95f, 0.85f, 2.4f));
		b.AddBox(t.P(-5f, y0 + 0.006f, num31), new Vector3(2.6f, 0.012f, 2.1f), mat);
		float lx3 = -2.5f;
		float lz3 = 0.86f;
		b.AddPrism(t.P(lx3, y0, lz3), 0.16f, 0.025f, 28, material10, material10, Vector2.one, Vector2.zero);
		b.AddPrism(t.P(lx3, y0 + 0.025f, lz3), 0.012f, 1.32f, 10, material10, material10, Vector2.one, Vector2.zero);
		b.AddPrism(t.P(lx3, y0 + 1.28f, lz3), 0.215f, 0.3f, 40, LampShade(material5), LampShade(material5), new Vector2(1f, 1f), Vector2.zero);
		Disc(b, LampDiffuser(), t.P(lx3, y0 + 1.282f, lz3), 0.21f, 40, faceDown: true);
		Lamp(lx3, 1.43f, lz3, color, 1.6f, 3.5f, "Floor Lamp");
		Downlight(-4.6f, 1.6f);
		Downlight(-4.6f, 3.2f);
		Lamp(-4.4f, 2.5f, 2.4f, color, 3.8f, 6f, "Living Light");
		float num36 = 1.3f;
		float lz4 = 0.95f;
		b.AddBox(t.P(num36, y0 + 0.74f, lz4), new Vector3(1.4f, 0.035f, 0.7f), material2);
		for (int num37 = -1; num37 <= 1; num37 += 2)
		{
			b.AddBox(t.P(num36 + (float)num37 * 0.66f, y0 + 0.36f, lz4), new Vector3(0.04f, 0.72f, 0.65f), material10);
		}
		Col(t.P(num36, y0 + 0.38f, lz4), new Vector3(1.4f, 0.76f, 0.7f));
		float num38 = 1.72f;
		for (int num39 = 0; num39 < 2; num39++)
		{
			b.AddBox(t.P(num36, y0 + 0.04f, num38), new Vector3((num39 == 0) ? 0.6f : 0.05f, 0.04f, (num39 == 0) ? 0.05f : 0.6f), material10);
		}
		b.AddBox(t.P(num36, y0 + 0.25f, num38), new Vector3(0.05f, 0.4f, 0.05f), material8);
		b.AddBox(t.P(num36, y0 + 0.48f, num38), new Vector3(0.5f, 0.08f, 0.5f), material4);
		b.AddBox(t.P(num36, y0 + 0.88f, num38 + 0.26f), new Vector3(0.48f, 0.6f, 0.06f), material4);
		Col(t.P(num36, y0 + 0.55f, num38), new Vector3(0.6f, 1.1f, 0.6f));
		Lamp(num36 + 0.6f, 1.1f, lz4, color, 1.1f, 2.4f, "Desk Lamp");
		b.AddBox(t.P(1.45f, y0 + 0.25f, 8.22f), new Vector3(1f, 0.5f, 0.32f), material2);
		b.AddBox(t.P(1.45f, y0 + 0.252f, 8.059f), new Vector3(0.006f, 0.42f, 0.004f), material10);
		b.AddBox(t.P(1.45f, y0 + 0.503f, 8.22f), new Vector3(1.02f, 0.012f, 0.33f), marble);
		for (int num40 = -1; num40 <= 1; num40 += 2)
		{
			b.AddBox(t.P(1.45f + (float)num40 * 0.06f, y0 + 0.38f, 8.05f), new Vector3(0.012f, 0.08f, 0.018f), material9);
		}
		Col(t.P(1.45f, y0 + 0.25f, 8.22f), new Vector3(1f, 0.5f, 0.32f));
		for (int num41 = 0; num41 < 4; num41++)
		{
			b.AddBox(t.P(1.05f + (float)num41 * 0.27f, y0 + 1.75f, 8.36f), new Vector3(0.03f, 0.03f, 0.08f), material10);
		}
		b.AddBox(t.P(2.6f, y0 + 1.35f, 8.385f), new Vector3(0.54f, 1.3f, 0.015f), material10);
		AddPanel(b, m, t.P(2.6f, y0 + 1.35f, 8.375f), Vector3.back, 0.5f, 1.26f, Vector2.zero, Vector2.one);
		Downlight(0f, 7.4f);
		Downlight(0.9f, 4f);
		Downlight(0.9f, 2f);
		Lamp(0f, 2.5f, 7.3f, color, 2.2f, 4f, "Entry Light");
		Lamp(0.6f, 2.6f, 3.6f, c, 2.6f, 6f, "Apartment Light");
		b.AddBox(t.P(6.7f, y0 + 0.95f, 2.95f), new Vector3(0.5f, 1.9f, 0.8f), material9);
		b.AddBox(t.P(6.444f, y0 + 0.95f, 2.95f), new Vector3(0.012f, 1.8f, 0.012f), material10);
		for (int num42 = -1; num42 <= 1; num42 += 2)
		{
			b.AddBox(t.P(6.44f, y0 + 1f, 2.95f + (float)num42 * 0.07f), new Vector3(0.02f, 0.3f, 0.02f), material10);
		}
		b.AddBox(t.P(6.443f, y0 + 1.62f, 2.95f), new Vector3(0.01f, 0.04f, 0.6f), _lib.neon[0]);
		Col(t.P(6.7f, y0 + 0.95f, 2.95f), new Vector3(0.5f, 1.9f, 0.8f));
		b.AddBox(t.P(5f, y0 + 0.23f, 2.62f), new Vector3(1f, 0.46f, 0.45f), material2);
		b.AddBox(t.P(5f, y0 + 0.475f, 2.62f), new Vector3(1.04f, 0.03f, 0.49f), material10);
		for (int num43 = -1; num43 <= 1; num43 += 2)
		{
			b.AddBox(t.P(5f + (float)num43 * 0.53f, y0 + 0.3f, 2.62f), new Vector3(0.03f, 0.06f, 0.2f), material9);
		}
		Col(t.P(5f, y0 + 0.24f, 2.62f), new Vector3(1f, 0.48f, 0.45f));
		void Col(Vector3 center, Vector3 s)
		{
			cols.Add(new Bounds(center, s));
		}
		void Downlight(float lx4, float lz5)
		{
			Glow(t.P(lx4, y0 + h - 0.008f, lz5), new Vector3(0.14f, 0.012f, 0.14f), _lib.lampWarm);
		}
		void Glow(Vector3 center, Vector3 size, Material material11)
		{
			b.AddBox(center, size, 0f, material11, material11, material11, Vector2.one, Vector2.zero);
		}
		void Lamp(float lx4, float num44, float lz5, Color color2, float intensity, float r, string text2)
		{
			AddPointLight(t.P(lx4, y0 + num44, lz5), color2, intensity, r, text2, 12.5f + IR() * 0.4f);
		}
		void Skirt(float lx4, float lz5, float lx5, float lz6)
		{
			Vector3 vector2 = t.P(lx4, y0 + 0.045f, lz5);
			Vector3 vector3 = t.P(lx5, y0 + 0.045f, lz6);
			b.AddBox((vector2 + vector3) * 0.5f, new Vector3(Mathf.Max(0.014f, Mathf.Abs(vector3.x - vector2.x)), 0.09f, Mathf.Max(0.014f, Mathf.Abs(vector3.z - vector2.z))), ceil);
		}
		void Top(float x0, float z0, float x1, float z1)
		{
			b.AddBox(t.P((x0 + x1) * 0.5f, y0 + 0.885f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 0.04f, z1 - z0), marble);
		}
	}

	private void BuildRoofHut(CityMeshBuilder b, List<Bounds> cols, TowerFrame t, List<(string, Bounds)> volumes)
	{
		CityPropLibrary props = Props;
		float roofY = t.RoofY;
		float h = 3f;
		List<Hole> back = new List<Hole>
		{
			new Hole(t.P(0f, 0f, 14f), 1.2f, 0f, 2.2f)
		};
		List<Hole> front = new List<Hole>
		{
			new Hole(t.P(0f, 0f, 10.8f), 1.2f, 0f, 2.3f)
		};
		RoomBox(b, cols, t, -2.6f, 10.8f, 2.6f, 14f, roofY, h, Pbr(props?.diamondPlate, IFloor), 1.5f, Pbr(props?.concreteDark, ConcreteMat), 2.5f, Pbr(props?.concreteDark, ICeil), 2f, Holes(front, null, back));
		volumes.Add(("Roof Exit", BoundsOf(t, -2.6f, 10.8f, 2.6f, 14f, roofY, h)));
		Material mat = Pbr(props?.corrugated, DarkMetal);
		float num = 4.2f;
		List<Hole> holes = new List<Hole>
		{
			new Hole(t.P(0f, 0f, 10.6f), 1.2f, 0f, 2.3f)
		};
		WallWithHoles(b, null, mat, t.P(-2.8f, roofY, 10.6f), Vector3.right, 5.6f, roofY, num, holes, Vector3.forward, 0.2f, 2f, Vector2.zero, collide: false);
		WallWithHoles(b, null, mat, t.P(2.8f, roofY, 10.6f), Vector3.forward, 6.6f, roofY, num, null, Vector3.left, 0.2f, 2f, Vector2.zero, collide: false);
		WallWithHoles(b, null, mat, t.P(2.8f, roofY, 17.2f), Vector3.left, 5.6f, roofY, num, null, Vector3.back, 0.2f, 2f, Vector2.zero, collide: false);
		WallWithHoles(b, null, mat, t.P(-2.8f, roofY, 17.2f), Vector3.back, 6.6f, roofY, num, null, Vector3.right, 0.2f, 2f, Vector2.zero, collide: false);
		Vector3 vector = t.P(-2.8f, roofY + num, 10.6f);
		Vector3 vector2 = t.P(2.8f, roofY + num, 17.2f);
		FloorQuad(b, Pbr(props?.blackMetal, DarkMetal), vector.x, vector.z, vector2.x, vector2.z, roofY + num, 2f);
		cols.Add(new Bounds(t.P(-2.7f, roofY + num * 0.5f, 13.9f), new Vector3(0.2f, num, 6.6f)));
		cols.Add(new Bounds(t.P(2.7f, roofY + num * 0.5f, 13.9f), new Vector3(0.2f, num, 6.6f)));
		cols.Add(new Bounds(t.P(0f, roofY + num * 0.5f, 17.1f), new Vector3(5.6f, num, 0.2f)));
		b.AddBox(t.P(0f, roofY + 2.38f, 10.7f), new Vector3(1.5f, 0.16f, 0.32f), 0f, DarkMetal, DarkMetal, DarkMetal, Vector2.one, Vector2.zero);
		for (int i = -1; i <= 1; i += 2)
		{
			b.AddBox(t.P((float)i * 0.66f, roofY + 1.15f, 10.7f), new Vector3(0.12f, 2.3f, 0.32f), DarkMetal);
		}
		Box6(b, t.P(0f, roofY + 2.75f, 10.5f), new Vector3(0.5f, 0.1f, 0.12f), _lib.lampWarm);
		AddPointLight(t.P(0f, roofY + 2.6f, 9.8f), new Color(1f, 0.75f, 0.5f), 6f, 8f, "Roof Door Light", 12f);
		AddPointLight(t.P(0f, roofY + 2.5f, 12.4f), new Color(0.9f, 0.93f, 1f), 3f, 3.6f, "Roof Exit Light", 12f);
	}

	private void RoofDeck(CityMeshBuilder b, List<Bounds> cols, TowerFrame t, Material gravel, Material parapetMat)
	{
		float roofY = t.RoofY;
		float w = t.W;
		float d = t.D;
		float x = t.P((0f - w) * 0.5f, roofY, 0f).x;
		float x2 = t.P(w * 0.5f, roofY, 0f).x;
		float z = t.z0;
		float ymax = t.z0 + d;
		float xmax = t.cx - 1.25f - 0.25f;
		float xmin = t.cx + 1.25f + 0.25f;
		float num = t.z0 + 14.25f - 0.25f;
		float num2 = t.z0 + 16.75f + 0.25f;
		Rect[] array = new Rect[4]
		{
			Rect.MinMaxRect(x, z, x2, num),
			Rect.MinMaxRect(x, num2, x2, ymax),
			Rect.MinMaxRect(x, num, xmax, num2),
			Rect.MinMaxRect(xmin, num, x2, num2)
		};
		for (int i = 0; i < array.Length; i++)
		{
			Rect rect = array[i];
			FloorQuad(b, gravel, rect.xMin, rect.yMin, rect.xMax, rect.yMax, roofY, 2.5f);
			cols.Add(new Bounds(new Vector3(rect.center.x, roofY - 0.15f, rect.center.y), new Vector3(rect.width, 0.3f, rect.height)));
		}
		float num3 = 1.1f;
		float num4 = 0.3f;
		b.AddBox(t.P(0f, roofY + num3 * 0.5f, num4 * 0.5f), new Vector3(w, num3, num4), parapetMat);
		b.AddBox(t.P(0f, roofY + num3 * 0.5f, d - num4 * 0.5f), new Vector3(w, num3, num4), parapetMat);
		b.AddBox(t.P((0f - w) * 0.5f + num4 * 0.5f, roofY + num3 * 0.5f, d * 0.5f), new Vector3(num4, num3, d - 2f * num4), parapetMat);
		b.AddBox(t.P(w * 0.5f - num4 * 0.5f, roofY + num3 * 0.5f, d * 0.5f), new Vector3(num4, num3, d - 2f * num4), parapetMat);
		cols.Add(new Bounds(t.P(0f, roofY + num3 * 0.5f, num4 * 0.5f), new Vector3(w, num3, num4)));
		cols.Add(new Bounds(t.P(0f, roofY + num3 * 0.5f, d - num4 * 0.5f), new Vector3(w, num3, num4)));
		cols.Add(new Bounds(t.P((0f - w) * 0.5f + num4 * 0.5f, roofY + num3 * 0.5f, d * 0.5f), new Vector3(num4, num3, d)));
		cols.Add(new Bounds(t.P(w * 0.5f - num4 * 0.5f, roofY + num3 * 0.5f, d * 0.5f), new Vector3(num4, num3, d)));
		b.AddBox(t.P(0f, roofY + num3 + 0.06f, num4 * 0.5f), new Vector3(w, 0.06f, 0.06f), _lib.neon[1]);
		b.AddPrism(t.P(-9f, roofY, 18f), 1.8f, 0.6f, 12, DarkMetal, DarkMetal, new Vector2(4f, 4f), Vector2.zero);
		b.AddPrism(t.P(-9f, roofY + 0.6f, 18f), 1.6f, 3.2f, 16, Pbr(Props?.rustyMetal, DarkMetal), DarkMetal, new Vector2(4f, 4f), Vector2.zero);
		cols.Add(new Bounds(t.P(-9f, roofY + 1.9f, 18f), new Vector3(3.2f, 3.8f, 3.2f)));
		b.AddBox(t.P(9f, roofY + 7f, 19f), new Vector3(0.25f, 14f, 0.25f), DarkMetal);
		b.AddBox(t.P(9f, roofY + 14.3f, 19f), new Vector3(0.6f, 0.6f, 0.6f), _lib.blinkRed[0]);
	}

	private void BuildElevator(Transform parent, TowerFrame t, int aptStop)
	{
		int stopCount = t.StopCount;
		float[] array = new float[stopCount];
		string[] array2 = new string[stopCount];
		for (int i = 0; i < stopCount; i++)
		{
			array[i] = t.StopY(i);
			array2[i] = t.StopName(i);
		}
		Bounds shaftBounds = new Bounds(t.P(-1.25f, t.baseY - 0.5f, 13.85f), Vector3.zero);
		shaftBounds.Encapsulate(t.P(1.25f, t.RoofY + 2.5f + 0.5f, 16.75f));
		_elevator = BuildElevatorKit(parent, "Elevator", t.P(0f, t.baseY, 15.55f), Quaternion.identity, t.baseY, array, array2, Mathf.Min(stopCount - 1, aptStop + 3), 3f, shaftBounds);
	}

	private CityElevator BuildElevatorKit(Transform parent, string name, Vector3 centre, Quaternion rot, float baseY, float[] stopY, string[] stopNames, int startStop, float maxSpeed, Bounds shaftBounds)
	{
		CityPropLibrary props = Props;
		Material material = Pbr(props?.brushedSteel, DarkMetal);
		Material material2 = Pbr(props?.chrome, _lib.darkGlass);
		Material top = Pbr(props?.diamondPlate, DarkMetal);
		Material mat = Pbr(props?.metalPanels, DarkMetal);
		Material m = Pbr(props?.paintWhite, _lib.paint);
		int num = stopY.Length;
		float y = rot.eulerAngles.y;
		GameObject gameObject = new GameObject(name);
		gameObject.SetActive(value: false);
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.SetPositionAndRotation(new Vector3(centre.x, baseY, centre.z), rot);
		GameObject carGo = new GameObject(name + " Car");
		carGo.transform.SetParent(gameObject.transform, worldPositionStays: false);
		startStop = Mathf.Clamp(startStop, 0, num - 1);
		carGo.transform.localPosition = new Vector3(0f, stopY[startStop] - baseY, 0f);
		carGo.transform.localRotation = Quaternion.identity;
		CityMeshBuilder cityMeshBuilder = new CityMeshBuilder();
		float num2 = 1.1f;
		float num3 = 1.1f;
		cityMeshBuilder.AddBox(new Vector3(0f, -0.08f, 0f), new Vector3(num2 * 2f, 0.16f, num3 * 2f), 0f, material, top, material, new Vector2(1.5f, 1.5f), Vector2.zero);
		cityMeshBuilder.AddBox(new Vector3(0f, -0.04f, 0f - num3 - 0.065f), new Vector3(1.3000001f, 0.08f, 0.13f), 0f, material, material, material, Vector2.one, Vector2.zero);
		cityMeshBuilder.AddBox(new Vector3(0f, 1.25f, num3 + 0.03f), new Vector3(num2 * 2f + 0.1f, 2.5f, 0.06f), mat);
		cityMeshBuilder.AddBox(new Vector3(0f - num2 - 0.03f, 1.25f, 0f), new Vector3(0.06f, 2.5f, num3 * 2f), mat);
		cityMeshBuilder.AddBox(new Vector3(num2 + 0.03f, 1.25f, 0f), new Vector3(0.06f, 2.5f, num3 * 2f), mat);
		float num4 = num2 - 0.6f;
		for (int i = -1; i <= 1; i += 2)
		{
			cityMeshBuilder.AddBox(new Vector3((float)i * (0.6f + num4 * 0.5f), 1.25f, 0f - num3 - 0.03f), new Vector3(num4, 2.5f, 0.06f), material);
		}
		cityMeshBuilder.AddBox(new Vector3(0f, 2.35f, 0f - num3 - 0.03f), new Vector3(1.2f, 0.29999995f, 0.06f), material);
		cityMeshBuilder.AddBox(new Vector3(0f, 2.54f, 0f), new Vector3(num2 * 2f + 0.12f, 0.08f, num3 * 2f + 0.12f), 0f, DarkMetal, DarkMetal, DarkMetal, Vector2.one, Vector2.zero);
		cityMeshBuilder.AddBox(new Vector3(0f, 2.488f, 0f), new Vector3(1.5f, 0.024f, 1.5f), 0f, material, null, material, Vector2.one, Vector2.zero);
		cityMeshBuilder.AddBox(new Vector3(0f, 2.474f, 0f), new Vector3(1.36f, 0.006f, 1.36f), 0f, LightPanel(), null, LightPanel(), Vector2.one, Vector2.zero);
		AddPanel(cityMeshBuilder, material2, new Vector3(0f, 1.45f, num3 - 0.005f), Vector3.back, 1.8f, 1.6f, Vector2.zero, Vector2.one);
		cityMeshBuilder.AddBox(new Vector3(0f, 0.95f, num3 - 0.06f), new Vector3(1.9f, 0.04f, 0.04f), material2);
		for (int j = -1; j <= 1; j += 2)
		{
			cityMeshBuilder.AddBox(new Vector3((float)j * (num2 - 0.06f), 0.95f, 0.1f), new Vector3(0.04f, 0.04f, 1.6f), material2);
		}
		float num5 = num2 - 0.005f;
		float num6 = -0.62f;
		cityMeshBuilder.AddBox(new Vector3(num5 - 0.012f, 1.35f, num6), new Vector3(0.024f, 1.2f, 0.42f), material);
		cityMeshBuilder.AddBox(new Vector3(0f, 2.3500001f, 0f - num3 + 0.006f), new Vector3(0.52f, 0.22f, 0.012f), 0f, material, material, material, Vector2.one, Vector2.zero);
		cityMeshBuilder.AddBox(new Vector3(0f, 2.3500001f, 0f - num3 + 0.009f), new Vector3(0.48f, 0.18f, 0.018f), 0f, DarkMetal, DarkMetal, DarkMetal, Vector2.one, Vector2.zero);
		Material[] materials;
		Mesh mesh = cityMeshBuilder.ToMesh(name + "Car", out materials);
		if (!saveGeneratedObjects)
		{
			mesh.hideFlags = HideFlags.DontSave;
		}
		_generatedAssets.Add(mesh);
		carGo.AddComponent<MeshFilter>().sharedMesh = mesh;
		carGo.AddComponent<MeshRenderer>().sharedMaterials = materials;
		CarCol(new Vector3(0f, -0.08f, -0.065f), new Vector3(num2 * 2f, 0.16f, num3 * 2f + 0.13f));
		CarCol(new Vector3(0f, 1.25f, num3 + 0.03f), new Vector3(num2 * 2f, 2.5f, 0.08f));
		CarCol(new Vector3(0f - num2 - 0.03f, 1.25f, 0f), new Vector3(0.08f, 2.5f, num3 * 2f));
		CarCol(new Vector3(num2 + 0.03f, 1.25f, 0f), new Vector3(0.08f, 2.5f, num3 * 2f));
		for (int k = -1; k <= 1; k += 2)
		{
			CarCol(new Vector3((float)k * (0.6f + num4 * 0.5f), 1.25f, 0f - num3 - 0.03f), new Vector3(num4, 2.5f, 0.08f));
		}
		CarCol(new Vector3(0f, 2.54f, 0f), new Vector3(num2 * 2f, 0.1f, num3 * 2f));
		carGo.AddComponent<CityMovingPlatform>();
		GameObject obj = new GameObject("Car Light");
		obj.transform.SetParent(carGo.transform, worldPositionStays: false);
		obj.transform.localPosition = new Vector3(0f, 1.9f, 0f);
		Light light = obj.AddComponent<Light>();
		light.type = LightType.Point;
		light.color = new Color(0.92f, 0.95f, 1f);
		light.intensity = 1.4f;
		light.range = 3.2f;
		light.shadows = LightShadows.None;
		Material edge = Pbr(props?.rubber, DarkMetal);
		Material[] doorMatsL;
		Mesh doorMeshL = DoorPanelMesh(material, edge, 0.6f, 2.2f, 1, out doorMatsL);
		Material[] doorMatsR;
		Mesh doorMeshR = DoorPanelMesh(material, edge, 0.6f, 2.2f, -1, out doorMatsR);
		Transform carDoorLeft = Panel(carGo.transform, "Car Door L", new Vector3(-0.3f, 0f, 0f - num3 - 0.1f));
		Transform carDoorRight = Panel(carGo.transform, "Car Door R", new Vector3(0.3f, 0f, 0f - num3 - 0.1f));
		CityElevator cityElevator = gameObject.AddComponent<CityElevator>();
		cityElevator.carDisplay = MakeDisplay(carGo.transform, new Vector3(0f, 2.3500001f, 0f - num3 + 0.0195f), Vector3.forward, 0.13f);
		Mesh mesh2 = ButtonMesh(0.062f);
		Mesh mesh3 = ButtonMesh(0.085f);
		Material litMaterial = CityElevatorButton.LitMaterial;
		Material offMaterial = CityElevatorButton.OffMaterial;
		int num7 = 3;
		for (int l = 0; l < num; l++)
		{
			int num8 = l / num7;
			int num9 = l % num7;
			MakeButton(position: new Vector3(num5 - 0.03f, 0.9f + (float)num8 * 0.115f, num6 - 0.12f + (float)num9 * 0.12f), parent: carGo.transform, facing: Vector3.left, mesh: mesh2, off: offMaterial, on: litMaterial, e: cityElevator, kind: CityElevatorButton.Kind.CarCall, stop: l, label: stopNames[l], haloSize: 0.16f);
		}
		MakeButton(carGo.transform, new Vector3(num5 - 0.03f, 0.78f, num6 - 0.06f), Vector3.left, mesh2, offMaterial, litMaterial, cityElevator, CityElevatorButton.Kind.Open, 0, "<>", 0.16f);
		MakeButton(carGo.transform, new Vector3(num5 - 0.03f, 0.78f, num6 + 0.06f), Vector3.left, mesh2, offMaterial, litMaterial, cityElevator, CityElevatorButton.Kind.Close, 0, "><", 0.16f);
		CityMeshBuilder b = new CityMeshBuilder();
		for (int n = 0; n < num; n++)
		{
			int num10 = n / num7;
			int num11 = n % num7;
			string text = stopNames[n];
			float num12 = 0.026f;
			Vector3 origin = new Vector3(num5 - 0.026f, 0.9f + (float)num10 * 0.115f - num12 * 0.5f, num6 - 0.12f + (float)num11 * 0.12f + 0.035f + CitySegmentText.Width(text, num12));
			CitySegmentText.Build(b, m, origin, Vector3.back, Vector3.up, num12, text);
		}
		CitySegmentText.Build(b, m, new Vector3(num5 - 0.026f, 0.767f, num6 - 0.06f + 0.06f), Vector3.back, Vector3.up, 0.026f, "<");
		CitySegmentText.Build(b, m, new Vector3(num5 - 0.026f, 0.767f, num6 + 0.06f + 0.06f), Vector3.back, Vector3.up, 0.026f, ">");
		GameObject gameObject2 = Commit(b, "Panel Labels", carGo.transform, Vector3.zero, castShadows: false);
		if (gameObject2 != null)
		{
			gameObject2.transform.localPosition = Vector3.zero;
			gameObject2.transform.localRotation = Quaternion.identity;
		}
		Transform[] array = new Transform[num];
		Transform[] array2 = new Transform[num];
		CitySegmentDisplay[] array3 = new CitySegmentDisplay[num];
		CityMeshBuilder cityMeshBuilder2 = new CityMeshBuilder();
		Vector3 facing = Dir(Vector3.back);
		Vector3 right = Dir(Vector3.right);
		for (int num13 = 0; num13 < num; num13++)
		{
			float num14 = stopY[num13];
			GameObject gameObject3 = new GameObject("Landing Doors " + stopNames[num13]);
			gameObject3.transform.SetParent(gameObject.transform, worldPositionStays: false);
			gameObject3.transform.localPosition = new Vector3(0f, num14 - baseY, -1.2600002f);
			gameObject3.transform.localRotation = Quaternion.identity;
			array[num13] = Panel(gameObject3.transform, "Door L", new Vector3(-0.3f, 0f, 0f));
			array2[num13] = Panel(gameObject3.transform, "Door R", new Vector3(0.3f, 0f, 0f));
			for (int num15 = -1; num15 <= 1; num15 += 2)
			{
				cityMeshBuilder2.AddBox(W((float)num15 * 0.68f, num14 + 1.1750001f, -1.61f), new Vector3(0.16f, 2.3500001f, 0.12f), material, y);
			}
			cityMeshBuilder2.AddBox(W(0f, num14 + 2.2f + 0.08f, -1.61f), new Vector3(1.52f, 0.16f, 0.12f), material, y);
			cityMeshBuilder2.AddBox(W(0f, num14 + 2.2f + 0.44f, -1.5799999f), new Vector3(0.62f, 0.26f, 0.05f), DarkMetal, y);
			float num16 = 0.26999974f;
			for (int num17 = -1; num17 <= 1; num17 += 2)
			{
				cityMeshBuilder2.AddBox(W((float)num17 * 0.61f, num14 + 1.1f, -1.55f + num16 * 0.5f), new Vector3(0.02f, 2.2f, num16), y, material, material, material, Vector2.one, Vector2.zero);
			}
			cityMeshBuilder2.AddBox(W(0f, num14 + 2.2f + 0.01f, -1.55f + num16 * 0.5f), new Vector3(1.24f, 0.02f, num16), y, material, material, material, Vector2.one, Vector2.zero);
			cityMeshBuilder2.AddBox(W(0f, num14 - 0.008f, -1.4550002f), new Vector3(1.24f, 0.024f, 0.4299997f), material, y);
			array3[num13] = MakeDisplay(gameObject.transform, W(0f, num14 + 2.2f + 0.44f, -1.61f), facing, 0.15f);
			cityMeshBuilder2.AddBox(W(1f, num14 + 1.1f, -1.5649999f), new Vector3(0.24f, 0.44f, 0.03f), material, y);
			if (num13 < num - 1)
			{
				MakeButton(gameObject.transform, W(0.98f, num14 + 1.21f, -1.5899999f), facing, mesh3, offMaterial, litMaterial, cityElevator, CityElevatorButton.Kind.HallUp, num13, stopNames[num13], 0.26f);
			}
			if (num13 > 0)
			{
				MakeButton(gameObject.transform, W(0.98f, num14 + 0.99f, -1.5899999f), facing, mesh3, offMaterial, litMaterial, cityElevator, CityElevatorButton.Kind.HallDown, num13, stopNames[num13], 0.26f);
			}
			if (num13 < num - 1)
			{
				CitySegmentText.Build(cityMeshBuilder2, m, W(1.045f, num14 + 1.185f, -1.5819999f), right, Vector3.up, 0.05f, "^");
			}
			if (num13 > 0)
			{
				CitySegmentText.Build(cityMeshBuilder2, m, W(1.045f, num14 + 0.965f, -1.5819999f), right, Vector3.up, 0.05f, "v");
			}
		}
		GameObject gameObject4 = Commit(cityMeshBuilder2, "Landing Frames", gameObject.transform, gameObject.transform.position);
		if (gameObject4 != null)
		{
			gameObject4.transform.rotation = Quaternion.identity;
		}
		cityElevator.car = carGo.transform;
		cityElevator.carDoorLeft = carDoorLeft;
		cityElevator.carDoorRight = carDoorRight;
		cityElevator.landingDoorLeft = array;
		cityElevator.landingDoorRight = array2;
		cityElevator.hallDisplays = array3;
		cityElevator.stopHeights = new float[num];
		cityElevator.stopNames = new string[num];
		for (int num18 = 0; num18 < num; num18++)
		{
			cityElevator.stopHeights[num18] = stopY[num18];
			cityElevator.stopNames[num18] = stopNames[num18];
		}
		cityElevator.startStop = startStop;
		cityElevator.doorSillLocal = new Vector3(0f, 0f, 0f - num3 - 0.25f);
		cityElevator.doorPanelTravel = 0.56f;
		cityElevator.maxSpeed = maxSpeed;
		if (maxSpeed > 3.5f)
		{
			cityElevator.maxAcceleration = 1.3f;
			cityElevator.maxJerk = 2f;
		}
		cityElevator.buttons.AddRange(gameObject.GetComponentsInChildren<CityElevatorButton>(includeInactive: true));
		AudioSource audioSource = carGo.AddComponent<AudioSource>();
		audioSource.clip = CityAudio.Hum();
		audioSource.loop = true;
		audioSource.spatialBlend = 1f;
		audioSource.minDistance = 1.5f;
		audioSource.maxDistance = 25f;
		audioSource.volume = 0.05f;
		audioSource.playOnAwake = true;
		AudioSource audioSource2 = carGo.AddComponent<AudioSource>();
		audioSource2.clip = CityAudio.Chime();
		audioSource2.loop = false;
		audioSource2.spatialBlend = 0.6f;
		audioSource2.minDistance = 2f;
		audioSource2.maxDistance = 30f;
		audioSource2.volume = 0.8f;
		audioSource2.playOnAwake = false;
		cityElevator.humSource = audioSource;
		cityElevator.chimeSource = audioSource2;
		GameObject obj2 = new GameObject("Interior (Elevator Shaft)");
		obj2.transform.SetParent(gameObject.transform, worldPositionStays: false);
		CityInteriorVolume cityInteriorVolume = obj2.AddComponent<CityInteriorVolume>();
		cityInteriorVolume.roomType = "Elevator";
		cityInteriorVolume.bounds = shaftBounds;
		string text2 = stopNames[startStop] + " ";
		cityElevator.carDisplay.SetText(text2);
		CitySegmentDisplay[] array4 = array3;
		for (int num19 = 0; num19 < array4.Length; num19++)
		{
			array4[num19].SetText(text2);
		}
		gameObject.SetActive(value: true);
		return cityElevator;
		void CarCol(Vector3 c, Vector3 s)
		{
			BoxCollider boxCollider = carGo.AddComponent<BoxCollider>();
			boxCollider.center = c;
			boxCollider.size = s;
		}
		Vector3 Dir(Vector3 local)
		{
			return rot * local;
		}
		Transform Panel(Transform par, string pname, Vector3 localPos)
		{
			bool flag = localPos.x < 0f;
			GameObject obj3 = new GameObject(pname);
			obj3.transform.SetParent(par, worldPositionStays: false);
			obj3.transform.localPosition = localPos;
			obj3.AddComponent<MeshFilter>().sharedMesh = (flag ? doorMeshL : doorMeshR);
			obj3.AddComponent<MeshRenderer>().sharedMaterials = (flag ? doorMatsL : doorMatsR);
			BoxCollider boxCollider = obj3.AddComponent<BoxCollider>();
			boxCollider.center = new Vector3(0f, 1.1f, 0f);
			boxCollider.size = new Vector3(0.6f, 2.2f, 0.06f);
			return obj3.transform;
		}
		Vector3 W(float lx, float y2, float lz)
		{
			return new Vector3(centre.x, y2, centre.z) + rot * new Vector3(lx, 0f, lz);
		}
	}

	private Mesh DoorPanelMesh(Material face, Material edge, float width, float height, int lead, out Material[] mats)
	{
		CityMeshBuilder cityMeshBuilder = new CityMeshBuilder();
		float num = (width - 0.008f) * 0.5f;
		float num2 = 0.014f;
		float num3 = 0.04f;
		float num4 = 0f - num;
		float num5 = num;
		if (lead > 0)
		{
			num5 -= num2;
		}
		else
		{
			num4 += num2;
		}
		cityMeshBuilder.AddBox(new Vector3((num4 + num5) * 0.5f, height * 0.5f, 0f), new Vector3(num5 - num4, height - 0.01f, num3), 0f, face, face, face, Vector2.one, Vector2.zero);
		float x = ((lead > 0) ? (num - num2 * 0.5f) : (0f - num + num2 * 0.5f));
		cityMeshBuilder.AddBox(new Vector3(x, height * 0.5f, 0f), new Vector3(num2, height - 0.01f, num3 - 0.008f), 0f, edge, edge, edge, Vector2.one, Vector2.zero);
		for (int i = -1; i <= 1; i += 2)
		{
			float z = (float)i * (num3 * 0.5f + 0.0005f);
			float num6 = num4 + 0.04f;
			float num7 = num5 - 0.04f;
			float num8 = 0.05f;
			float num9 = height - 0.06f;
			cityMeshBuilder.AddBox(new Vector3((num6 + num7) * 0.5f, num8, z), new Vector3(num7 - num6, 0.003f, 0.001f), edge);
			cityMeshBuilder.AddBox(new Vector3((num6 + num7) * 0.5f, num9, z), new Vector3(num7 - num6, 0.003f, 0.001f), edge);
			cityMeshBuilder.AddBox(new Vector3(num6, (num8 + num9) * 0.5f, z), new Vector3(0.003f, num9 - num8, 0.001f), edge);
			cityMeshBuilder.AddBox(new Vector3(num7, (num8 + num9) * 0.5f, z), new Vector3(0.003f, num9 - num8, 0.001f), edge);
		}
		Mesh mesh = cityMeshBuilder.ToMesh("ElevatorDoorPanel" + ((lead > 0) ? "L" : "R"), out mats);
		if (!saveGeneratedObjects)
		{
			mesh.hideFlags = HideFlags.DontSave;
		}
		_generatedAssets.Add(mesh);
		return mesh;
	}

	private static void Disc(CityMeshBuilder b, Material m, Vector3 center, float radius, int sides, bool faceDown)
	{
		for (int i = 0; i < sides; i++)
		{
			float f = (float)i * MathF.PI * 2f / (float)sides;
			float f2 = (float)(i + 1) * MathF.PI * 2f / (float)sides;
			Vector3 vector = center + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * radius;
			Vector3 vector2 = center + new Vector3(Mathf.Cos(f2), 0f, Mathf.Sin(f2)) * radius;
			if (faceDown)
			{
				b.AddTriangle(m, center, vector2, vector, new Vector2(0.5f, 0.5f), U(vector2), U(vector));
			}
			else
			{
				b.AddTriangle(m, center, vector, vector2, new Vector2(0.5f, 0.5f), U(vector), U(vector2));
			}
		}
		Vector2 U(Vector3 q)
		{
			return new Vector2((q.x - center.x) / radius * 0.5f + 0.5f, (q.z - center.z) / radius * 0.5f + 0.5f);
		}
	}

	private static void Curtain(CityMeshBuilder b, TowerFrame t, float lx0, float lx1, float lz, float y0, float h, int folds, float depth, Material m)
	{
		int num = folds * 2;
		float num2 = 0f;
		for (int i = 0; i < num; i++)
		{
			float num3 = Mathf.Lerp(lx0, lx1, (float)i / (float)num);
			float num4 = Mathf.Lerp(lx0, lx1, (float)(i + 1) / (float)num);
			float num5 = lz + ((i % 2 == 0) ? (0f - depth) : depth) * 0.5f;
			float num6 = lz + ((i % 2 == 0) ? depth : (0f - depth)) * 0.5f;
			Vector3 vector = t.P(num3, y0, num5);
			Vector3 vector2 = t.P(num4, y0, num6);
			Vector3 vector3 = t.P(num3, y0 + h, num5);
			Vector3 vector4 = t.P(num4, y0 + h, num6);
			float num7 = Vector2.Distance(new Vector2(num3, num5), new Vector2(num4, num6));
			Vector2 vector5 = new Vector2(num2 * 0.5f, 0f);
			Vector2 vector6 = new Vector2((num2 + num7) * 0.5f, 0f);
			Vector2 vector7 = new Vector2((num2 + num7) * 0.5f, h * 0.5f);
			Vector2 vector8 = new Vector2(num2 * 0.5f, h * 0.5f);
			b.AddQuad(m, vector2, vector, vector3, vector4, vector6, vector5, vector8, vector7);
			b.AddQuad(m, vector, vector2, vector4, vector3, vector5, vector6, vector7, vector8);
			num2 += num7;
		}
	}

	private static Material LampShade(Material fabric)
	{
		if (_lampShade != null)
		{
			return _lampShade;
		}
		Material material = ((fabric != null) ? new Material(fabric) : new Material(Shader.Find("Universal Render Pipeline/Lit")));
		material.name = "Lamp Shade";
		material.hideFlags = HideFlags.DontSave;
		material.SetColor("_BaseColor", new Color(0.92f, 0.86f, 0.74f));
		material.EnableKeyword("_EMISSION");
		material.SetColor("_EmissionColor", new Color(1f, 0.72f, 0.42f) * 0.55f);
		if (fabric != null && fabric.GetTexture("_BaseMap") != null)
		{
			material.SetTexture("_EmissionMap", fabric.GetTexture("_BaseMap"));
		}
		material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
		return _lampShade = material;
	}

	private static Material LightPanel()
	{
		if (_lightPanel != null)
		{
			return _lightPanel;
		}
		Material material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
		material.name = "Light Panel";
		material.hideFlags = HideFlags.DontSave;
		material.SetColor("_BaseColor", new Color(0.2f, 0.205f, 0.215f));
		material.SetFloat("_Smoothness", 0.35f);
		material.EnableKeyword("_EMISSION");
		material.SetColor("_EmissionColor", new Color(0.92f, 0.95f, 1f) * 0.5f);
		material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
		_lightPanel = material;
		return material;
	}

	private static Material LampDiffuser()
	{
		if (_lampDiffuser != null)
		{
			return _lampDiffuser;
		}
		Material material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
		material.name = "Lamp Diffuser";
		material.hideFlags = HideFlags.DontSave;
		material.SetColor("_BaseColor", new Color(1f, 0.95f, 0.88f));
		material.SetFloat("_Smoothness", 0.4f);
		material.EnableKeyword("_EMISSION");
		material.SetColor("_EmissionColor", new Color(1f, 0.74f, 0.45f) * 2.2f);
		material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
		_lampDiffuser = material;
		return material;
	}

	private Mesh ButtonMesh(float size)
	{
		CityMeshBuilder cityMeshBuilder = new CityMeshBuilder();
		cityMeshBuilder.AddBox(new Vector3(0f, 0f, 0.004f), new Vector3(size, size, 0.012f), DarkMetal);
		Material[] materials;
		Mesh mesh = cityMeshBuilder.ToMesh("ElevatorButton", out materials);
		if (!saveGeneratedObjects)
		{
			mesh.hideFlags = HideFlags.DontSave;
		}
		_generatedAssets.Add(mesh);
		return mesh;
	}

	private void MakeButton(Transform parent, Vector3 position, Vector3 facing, Mesh mesh, Material off, Material on, CityElevator e, CityElevatorButton.Kind kind, int stop, string label, float haloSize)
	{
		GameObject gameObject = new GameObject($"Button {kind} {label}");
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		if (parent.GetComponent<CityMovingPlatform>() != null)
		{
			gameObject.transform.localPosition = position;
			gameObject.transform.localRotation = Quaternion.LookRotation(-facing);
		}
		else
		{
			gameObject.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-facing));
		}
		gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
		MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
		meshRenderer.sharedMaterial = off;
		meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
		BoxCollider boxCollider = gameObject.AddComponent<BoxCollider>();
		float num = Mathf.Max(0.085f, mesh.bounds.size.x + 0.025f);
		boxCollider.size = new Vector3(num, num, 0.05f);
		CityElevatorButton cityElevatorButton = gameObject.AddComponent<CityElevatorButton>();
		cityElevatorButton.elevator = e;
		cityElevatorButton.kind = kind;
		cityElevatorButton.stop = stop;
		cityElevatorButton.label = label;
		cityElevatorButton.lamp = meshRenderer;
		cityElevatorButton.offMaterial = off;
		cityElevatorButton.onMaterial = on;
		cityElevatorButton.halo = CityElevatorButton.AddHalo(gameObject.transform, haloSize);
	}

	private CitySegmentDisplay MakeDisplay(Transform parent, Vector3 position, Vector3 facing, float height)
	{
		GameObject gameObject = new GameObject("Floor Display");
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		if (parent.GetComponent<CityMovingPlatform>() != null)
		{
			gameObject.transform.localPosition = position;
			gameObject.transform.localRotation = Quaternion.LookRotation(-facing);
		}
		else
		{
			gameObject.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-facing));
		}
		gameObject.AddComponent<MeshFilter>();
		gameObject.AddComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
		CitySegmentDisplay citySegmentDisplay = gameObject.AddComponent<CitySegmentDisplay>();
		citySegmentDisplay.litMaterial = _lib.neon[6 % _lib.neon.Length];
		citySegmentDisplay.height = height;
		return citySegmentDisplay;
	}

	private void MakeSlidingDoor(Transform parent, Vector3 bottomCenter, Vector3 outward, float width, float height, Material panelMat, Material frameMat, string name)
	{
		CityMeshBuilder cityMeshBuilder = new CityMeshBuilder();
		float pw = width * 0.5f;
		cityMeshBuilder.AddBox(new Vector3(0f, height * 0.5f, 0f), new Vector3(pw - 0.02f, height - 0.02f, 0.04f), panelMat);
		cityMeshBuilder.AddBox(new Vector3(0f, height * 0.5f, 0f), new Vector3(pw, 0.05f, 0.05f), frameMat);
		for (int i = -1; i <= 1; i += 2)
		{
			cityMeshBuilder.AddBox(new Vector3((float)i * (pw * 0.5f - 0.02f), height * 0.5f, 0f), new Vector3(0.04f, height, 0.05f), frameMat);
		}
		Material[] mats;
		Mesh mesh = cityMeshBuilder.ToMesh(name + "Panel", out mats);
		if (!saveGeneratedObjects)
		{
			mesh.hideFlags = HideFlags.DontSave;
		}
		_generatedAssets.Add(mesh);
		GameObject door = new GameObject(name);
		door.transform.SetParent(parent, worldPositionStays: false);
		door.transform.SetPositionAndRotation(bottomCenter, Quaternion.LookRotation(outward, Vector3.up));
		CitySlidingDoor citySlidingDoor = door.AddComponent<CitySlidingDoor>();
		citySlidingDoor.leftPanel = P("Left Panel", (0f - pw) * 0.5f);
		citySlidingDoor.rightPanel = P("Right Panel", pw * 0.5f);
		citySlidingDoor.slideDistance = pw - 0.05f;
		citySlidingDoor.triggerRadius = 2.4f;
		Transform P(string n, float x)
		{
			GameObject obj = new GameObject(n);
			obj.transform.SetParent(door.transform, worldPositionStays: false);
			obj.transform.localPosition = new Vector3(x, 0f, 0f);
			obj.AddComponent<MeshFilter>().sharedMesh = mesh;
			obj.AddComponent<MeshRenderer>().sharedMaterials = mats;
			BoxCollider boxCollider = obj.AddComponent<BoxCollider>();
			boxCollider.center = new Vector3(0f, height * 0.5f, 0f);
			boxCollider.size = new Vector3(pw, height, 0.1f);
			return obj.transform;
		}
	}

	private GameObject PlaceProp(GameObject prefab, Transform parent, Vector3 floor, float yaw, float fitHeight = 0f, float maxSize = 0f, bool collide = true, bool hang = false)
	{
		if (prefab == null)
		{
			return null;
		}
		GameObject gameObject = UnityEngine.Object.Instantiate(prefab, parent);
		gameObject.name = prefab.name;
		Collider[] componentsInChildren = gameObject.GetComponentsInChildren<Collider>(includeInactive: true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			SafeDestroy(componentsInChildren[i]);
		}
		gameObject.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.rotation;
		gameObject.transform.position = floor;
		Renderer[] componentsInChildren2 = gameObject.GetComponentsInChildren<Renderer>();
		foreach (Renderer renderer in componentsInChildren2)
		{
			if ((renderer.bounds.center - floor).magnitude > 6f)
			{
				renderer.enabled = false;
			}
		}
		KeepOneVariant(gameObject, floor);
		Renderer[] array = Array.FindAll(gameObject.GetComponentsInChildren<Renderer>(), (Renderer r) => r.enabled);
		if (array.Length == 0)
		{
			return gameObject;
		}
		Bounds bounds = array[0].bounds;
		componentsInChildren2 = array;
		foreach (Renderer renderer2 in componentsInChildren2)
		{
			bounds.Encapsulate(renderer2.bounds);
		}
		float num = 1f;
		if (fitHeight > 0f && bounds.size.y > 0.001f)
		{
			num = fitHeight / bounds.size.y;
		}
		if (maxSize > 0f)
		{
			num = Mathf.Min(num, maxSize / Mathf.Max(bounds.size.x, bounds.size.z, 0.001f));
		}
		if (!Mathf.Approximately(num, 1f))
		{
			gameObject.transform.localScale *= num;
			bounds = array[0].bounds;
			componentsInChildren2 = array;
			foreach (Renderer renderer3 in componentsInChildren2)
			{
				bounds.Encapsulate(renderer3.bounds);
			}
		}
		gameObject.transform.position += new Vector3(floor.x - bounds.center.x, floor.y - (hang ? bounds.max.y : bounds.min.y), floor.z - bounds.center.z);
		if (collide)
		{
			bounds = array[0].bounds;
			componentsInChildren2 = array;
			foreach (Renderer renderer4 in componentsInChildren2)
			{
				bounds.Encapsulate(renderer4.bounds);
			}
			BoxCollider boxCollider = gameObject.AddComponent<BoxCollider>();
			Vector3 lossyScale = gameObject.transform.lossyScale;
			boxCollider.center = gameObject.transform.InverseTransformPoint(bounds.center);
			Vector3 vector = Quaternion.Inverse(gameObject.transform.rotation) * bounds.size;
			boxCollider.size = new Vector3(Mathf.Abs(vector.x / lossyScale.x), Mathf.Abs(vector.y / lossyScale.y), Mathf.Abs(vector.z / lossyScale.z));
		}
		return gameObject;
	}

	private static void KeepOneVariant(GameObject go, Vector3 at)
	{
		Renderer[] componentsInChildren = go.GetComponentsInChildren<Renderer>();
		HashSet<string> hashSet = new HashSet<string>();
		bool flag = false;
		Renderer[] array = componentsInChildren;
		foreach (Renderer renderer in array)
		{
			if (renderer.enabled)
			{
				if (WornToken.IsMatch(renderer.name))
				{
					flag = true;
				}
				else
				{
					hashSet.Add(renderer.name.ToLowerInvariant());
				}
			}
		}
		if (!flag || hashSet.Count == 0)
		{
			return;
		}
		array = componentsInChildren;
		foreach (Renderer renderer2 in array)
		{
			if (renderer2.enabled && WornToken.IsMatch(renderer2.name) && !hashSet.Contains(WornToken.Replace(renderer2.name, "").ToLowerInvariant()))
			{
				return;
			}
		}
		bool flag2 = (((Mathf.FloorToInt(at.x * 3.1f) * 73856093) ^ (Mathf.FloorToInt(at.z * 3.1f) * 19349663)) & 1) != 0;
		array = componentsInChildren;
		foreach (Renderer renderer3 in array)
		{
			if (renderer3.enabled && WornToken.IsMatch(renderer3.name) != flag2)
			{
				renderer3.enabled = false;
			}
		}
	}

	private static Bounds PropBounds(GameObject go)
	{
		Renderer[] array = Array.FindAll(go.GetComponentsInChildren<Renderer>(), (Renderer r) => r.enabled);
		if (array.Length == 0)
		{
			return new Bounds(go.transform.position, Vector3.zero);
		}
		Bounds bounds = array[0].bounds;
		Renderer[] array2 = array;
		foreach (Renderer renderer in array2)
		{
			bounds.Encapsulate(renderer.bounds);
		}
		return bounds;
	}

	private GameObject PlaceOnWall(GameObject prefab, Transform parent, Vector3 wallPoint, Vector3 outward, float fitHeight = 0f, float maxSize = 0f, bool hang = false, float turn = 0f)
	{
		float yaw = Mathf.Atan2(0f - outward.x, 0f - outward.z) * 57.29578f + turn;
		GameObject gameObject = PlaceProp(prefab, parent, wallPoint, yaw, fitHeight, maxSize, collide: false, hang);
		if (gameObject == null)
		{
			return null;
		}
		Bounds bounds = PropBounds(gameObject);
		Vector3 extents = bounds.extents;
		float num = Mathf.Abs(outward.x) * extents.x + Mathf.Abs(outward.y) * extents.y + Mathf.Abs(outward.z) * extents.z;
		float num2 = Vector3.Dot(bounds.center - wallPoint, outward) - num;
		gameObject.transform.position -= outward * (num2 - 0.002f);
		return gameObject;
	}

	private void PlaceTowerProps(Transform parent, TowerFrame t, float aptY)
	{
		CityPropLibrary props = Props;
		if (props == null)
		{
			return;
		}
		Transform transform = new GameObject("Furniture").transform;
		transform.SetParent(parent, worldPositionStays: false);
		PlaceProp(props.coffeeTable, transform, t.P(-4.95f, aptY, 2.4f), 90f, 0f, 1.25f);
		PlaceProp(props.armchair, transform, t.P(-4.7f, aptY, 0.95f), 150f);
		GameObject gameObject = PlaceProp(props.sideboard, transform, t.P(-6.72f, aptY, 2.4f), 270f, 0.6f, 1.9f);
		if (gameObject != null)
		{
			PlaceProp(props.gameConsole, transform, t.P(-6.7f, PropBounds(gameObject).max.y + 0.001f, 3.05f), 270f, 0f, 0.3f, collide: false);
		}
		GameObject gameObject2 = PlaceProp(props.bookshelf, transform, t.P(-6.72f, aptY, 4.55f), 270f, 1.9f, 1.2f);
		if (gameObject2 != null && props.books != null)
		{
			Bounds bounds = PropBounds(gameObject2);
			float num = bounds.size.y / 2.063f;
			float[] array = new float[6] { 0.108f, 0.392f, 0.672f, 0.96f, 1.277f, 1.663f };
			float[] array2 = new float[6] { -0.27f, 0.24f, -0.2f, 0.27f, -0.12f, 0.2f };
			for (int i = 0; i < array.Length; i++)
			{
				float num2 = (((i + 1 < array.Length) ? array[i + 1] : 2.063f) - 0.038f - array[i]) * num;
				Vector3 floor = t.P(-6.62f, 0f, 4.55f + array2[i]);
				floor.y = bounds.min.y + array[i] * num + 0.001f;
				PlaceProp(props.books, transform, floor, 270f, Mathf.Min(0.24f, num2 * 0.86f), 0f, collide: false);
				if (i == 3 && props.plantSmall != null)
				{
					Vector3 floor2 = t.P(-6.7f, 0f, 4.3f);
					floor2.y = floor.y;
					PlaceProp(props.plantSmall, transform, floor2, 0f, Mathf.Min(0.22f, num2 * 0.85f), 0f, collide: false);
				}
			}
		}
		PlaceProp(props.throwPillows, transform, t.P(-3.2f, aptY + 0.54f, 2.4f), 90f, 0f, 1.5f, collide: false);
		PlaceProp(props.throwPillows, transform, t.P(5.25f, aptY + 0.63f, 4.45f), 0f, 0f, 1.1f, collide: false);
		PlaceProp(props.nightstand, transform, t.P(4.02f, aptY, 5.01f), 0f, 0.55f, 0.5f);
		PlaceProp(props.nightstand, transform, t.P(6.5f, aptY, 5.01f), 0f, 0.55f, 0.5f);
		PlaceProp(props.plantSmall, transform, t.P(3.98f, aptY + 0.551f, 5f), 0f, 0.22f, 0f, collide: false);
		PlaceProp(props.books, transform, t.P(6.5f, aptY + 0.551f, 5.03f), 0f, 0.12f, 0f, collide: false);
		PlaceOnWall(props.pictureFrame2, transform, t.P(5.25f, aptY + 1.38f, 5.2f), Vector3.back, 0f, 1f);
		PlaceOnWall(props.pictureFrame1, transform, t.P(-1.6f, aptY + 1f, 8.4f), Vector3.back, 0f, 0.9f);
		PlaceOnWall(props.wallClock, transform, t.P(-1.6f, aptY + 2.06f, 8.4f), Vector3.back);
		PlaceProp(props.laptop, transform, t.P(1.2f, aptY + 0.76f, 1f), 180f, 0.26f, 0f, collide: false);
		PlaceProp(props.deskLamp, transform, t.P(1.85f, aptY + 0.76f, 0.82f), 200f, 0.5f, 0f, collide: false);
		PlaceProp(props.standingFrame, transform, t.P(0.75f, aptY + 0.76f, 0.75f), 160f, 0.18f, 0f, collide: false);
		for (int j = -1; j <= 1; j++)
		{
			PlaceProp(props.barStool, transform, t.P(-4.2f + (float)j * 0.7f, aptY, 5.05f), 0f, 0f, 0f, collide: false);
		}
		for (int k = -1; k <= 1; k += 2)
		{
			PlaceProp(props.pendantLamp, transform, t.P(-4.2f + (float)k * 0.55f, aptY + 2.998f, 5.85f), 0f, 0.9f, 0f, collide: false, hang: true);
		}
		PlaceProp(props.plantLarge, transform, t.P(-6.4f, aptY, 0.98f), 0f, 1.3f, 0.8f);
		PlaceProp(props.plantLarge, transform, t.P(2.85f, aptY, 0.88f), 60f, 1.1f, 0.8f);
		PlaceProp(props.plantSmall, transform, t.P(-1.6f, aptY + 0.8f, 0.3f), 0f, 0.3f, 0f, collide: false);
		PlaceProp(props.plantSmall, transform, t.P(-4.7f, aptY + 0.94f, 5.85f), 0f, 0.25f, 0f, collide: false);
		PlaceOnWall(props.securityCamera, transform, t.P(1.95f, aptY + 2.86f, 10.8f), Vector3.forward, 0f, 0f, hang: true, -30f);
		for (int l = 1; l < t.floors; l++)
		{
			if (props.fluorescentLight != null)
			{
				PlaceProp(props.fluorescentLight, transform, t.P(-1.4f, t.StopY(l) + 2.898f, 12.4f), 90f, 0f, 0f, collide: false, hang: true);
			}
		}
		PlaceProp(props.plantLarge, transform, t.P(-5.3f, t.baseY, 1.2f), 0f, 1.6f);
		PlaceProp(props.plantLarge, transform, t.P(5.3f, t.baseY, 1.2f), 70f, 1.6f);
		PlaceProp(props.streetSeating, transform, t.P(-5.3f, t.baseY, 11.3f), 270f, 0f, 3.4f);
		PlaceOnWall(props.securityCamera, transform, t.P(-5.55f, t.baseY + 4.7f, 14f), Vector3.back, 0f, 0f, hang: true, -45f);
		for (int m = 0; m < 3; m++)
		{
			PlaceProp(props.hangingLamp, transform, t.P(0f, t.baseY + 6.698f, 3f + (float)m * 4f), 0f, 1.8f, 0f, collide: false, hang: true);
		}
		float roofY = t.RoofY;
		PlaceProp(props.acUnit, transform, t.P(6f, roofY, 6f), 0f);
		PlaceProp(props.acUnit, transform, t.P(8.5f, roofY, 6f), 0f);
		PlaceProp(props.acUnit, transform, t.P(-6f, roofY, 7f), 90f);
		PlaceOnWall(props.securityLight, transform, t.P(0.9f, roofY + 2.2f, 10.6f), Vector3.back);
		PlaceProp(props.barrel, transform, t.P(10f, roofY, 20f), 0f);
	}

	private void BuildTraffic()
	{
		_trafficSystem = _traffic.gameObject.AddComponent<CityTrafficSystem>();
		CityTrafficSystem trafficSystem = _trafficSystem;
		Dictionary<Vector2Int, int> signals = BuildTrafficSignals(trafficSystem);
		if (groundTraffic > 0f)
		{
			BuildGroundTraffic(trafficSystem, signals);
		}
		BuildSkyTraffic(trafficSystem);
	}

	private CityCarFactory.Kind PickCarKind()
	{
		float num = Rand();
		(CityCarFactory.Kind, float)[] carMix = CarMix;
		for (int i = 0; i < carMix.Length; i++)
		{
			var (result, num2) = carMix[i];
			if (num < num2)
			{
				return result;
			}
			num -= num2;
		}
		return CityCarFactory.Kind.Sedan;
	}

	private void BuildGroundTraffic(CityTrafficSystem sys, Dictionary<Vector2Int, int> signals)
	{
		float hw = roadWidth * 0.5f;
		int k = Mathf.Max(0, outskirtRings - 1);
		int k2 = Mathf.Min(_nx, outskirtRings + blocksX + 1);
		int k3 = Mathf.Max(0, outskirtRings - 1);
		int k4 = Mathf.Min(_nz, outskirtRings + blocksZ + 1);
		float z = RoadZ(k3) - hw;
		float z2 = RoadZ(k4) + hw;
		float x = RoadX(k) - hw;
		float x2 = RoadX(k2) + hw;
		float[] array = new float[2] { 0.115f, 0.345f };
		List<int> list = new List<int>();
		for (int i = outskirtRings; i <= outskirtRings + blocksX; i++)
		{
			for (int j = 0; j < array.Length; j++)
			{
				float num = RoadX(i);
				float num2 = roadWidth * array[j];
				int num3 = sys.AddRoadLane(new Vector3(num + num2, 0f, z), new Vector3(num + num2, 0f, z2), 0, j == 1);
				int num4 = sys.AddRoadLane(new Vector3(num - num2, 0f, z2), new Vector3(num - num2, 0f, z), 0, j == 1);
				Stops(num3, alongZ: true, i);
				Stops(num4, alongZ: true, i);
				list.Add(num3);
				list.Add(num4);
			}
		}
		for (int l = outskirtRings; l <= outskirtRings + blocksZ; l++)
		{
			for (int m = 0; m < array.Length; m++)
			{
				float num5 = RoadZ(l);
				float num6 = roadWidth * array[m];
				int num7 = sys.AddRoadLane(new Vector3(x, 0f, num5 - num6), new Vector3(x2, 0f, num5 - num6), 1, m == 1);
				int num8 = sys.AddRoadLane(new Vector3(x2, 0f, num5 + num6), new Vector3(x, 0f, num5 + num6), 1, m == 1);
				Stops(num7, alongZ: false, l);
				Stops(num8, alongZ: false, l);
				list.Add(num7);
				list.Add(num8);
			}
		}
		sys.FinishLanes();
		CityRuntimeMaterials.Ensure();
		int num9 = 0;
		foreach (int item in list)
		{
			float length = sys.roadLanes[item].length;
			int num10 = Mathf.Max(1, Mathf.RoundToInt(groundTraffic * length / _pitch));
			for (int n = 0; n < num10; n++)
			{
				CityCarFactory.Kind kind = PickCarKind();
				CityCarFactory.Model model = CityCarFactory.Get(kind);
				Material paint = ((kind == CityCarFactory.Kind.Taxi) ? CityRuntimeMaterials.TaxiPaint : CityRuntimeMaterials.PaintFor(RandInt(0, 1048576)));
				float num11 = Rand();
				Material roof = null;
				bool flag = kind == CityCarFactory.Kind.Sedan || kind == CityCarFactory.Kind.Suv || kind == CityCarFactory.Kind.Hatchback || kind == CityCarFactory.Kind.Coupe;
				if (flag && num11 < 0.12f)
				{
					roof = CityRuntimeMaterials.TrimBlack;
				}
				else if (flag && num11 < 0.2f)
				{
					roof = CityRuntimeMaterials.Glass;
				}
				bool darkRims = Chance(0.3f);
				CityVehicle v = CityVehicle.Create(model, paint, roof, darkRims, _traffic, $"Car_{num9:000} ({kind})");
				float s = ((float)n + Rand(0f, 0.7f)) * length / (float)num10;
				float vPref = Rand(10.5f, 15f) * kind switch
				{
					CityCarFactory.Kind.Van => 0.92f, 
					CityCarFactory.Kind.Coupe => 1.1f, 
					_ => 1f, 
				};
				sys.AddCar(v, item, s, vPref, Rand(1.6f, 2.4f));
				num9++;
			}
		}
		void Stops(int lane, bool alongZ, int road)
		{
			CityTrafficSystem.RoadLane roadLane = sys.roadLanes[lane];
			int num12 = (alongZ ? blocksZ : blocksX);
			for (int num13 = outskirtRings; num13 <= outskirtRings + num12; num13++)
			{
				Vector2Int key = (alongZ ? new Vector2Int(road, num13) : new Vector2Int(num13, road));
				if (signals.TryGetValue(key, out var value))
				{
					float num14 = (alongZ ? RoadZ(num13) : RoadX(num13));
					Vector3 vector = (alongZ ? new Vector3(roadLane.start.x, 0f, num14 - hw) : new Vector3(num14 - hw, 0f, roadLane.start.z));
					Vector3 obj = (alongZ ? new Vector3(roadLane.start.x, 0f, num14 + hw) : new Vector3(num14 + hw, 0f, roadLane.start.z));
					float a = Vector3.Dot(vector - roadLane.start, roadLane.dir);
					float b = Vector3.Dot(obj - roadLane.start, roadLane.dir);
					sys.AddStop(lane, Mathf.Min(a, b), Mathf.Max(a, b), value);
				}
			}
		}
	}

	private Dictionary<Vector2Int, int> BuildTrafficSignals(CityTrafficSystem sys)
	{
		Dictionary<Vector2Int, int> dictionary = new Dictionary<Vector2Int, int>();
		CityTrafficSignals cityTrafficSignals = (sys.signals = _traffic.gameObject.AddComponent<CityTrafficSignals>());
		CityRuntimeMaterials.Ensure();
		Material signalHousing = CityRuntimeMaterials.SignalHousing;
		Transform transform = new GameObject("Traffic Signals").transform;
		transform.SetParent(_streets, worldPositionStays: false);
		float num = roadWidth * 0.5f;
		Vector3[] array = new Vector3[4]
		{
			Vector3.forward,
			Vector3.left,
			Vector3.back,
			Vector3.right
		};
		for (int i = outskirtRings; i <= outskirtRings + blocksX; i++)
		{
			for (int j = outskirtRings; j <= outskirtRings + blocksZ; j++)
			{
				Vector3 vector = new Vector3(RoadX(i), 0f, RoadZ(j));
				float offset = Mathf.Repeat((float)(i - outskirtRings) * 4.3f + (float)(j - outskirtRings) * 7.1f, 41f);
				int num2 = cityTrafficSignals.Add(vector, offset);
				dictionary[new Vector2Int(i, j)] = num2;
				CityMeshBuilder cityMeshBuilder = new CityMeshBuilder();
				LampMesh[] array2 = new LampMesh[2]
				{
					new LampMesh(),
					new LampMesh()
				};
				Vector3[] array3 = array;
				for (int k = 0; k < array3.Length; k++)
				{
					Vector3 vector2 = array3[k];
					Vector3 vector3 = Vector3.Cross(Vector3.up, vector2);
					int num3 = ((!(Mathf.Abs(vector2.z) > 0.5f)) ? 1 : 0);
					int num4 = 1 - num3;
					Vector3 vector4 = vector + vector2 * (num + 1f) + vector3 * (num + 1f) + Vector3.up * 0.2f;
					cityMeshBuilder.AddPrism(vector4, 0.24f, 0.45f, 10, signalHousing, signalHousing, new Vector2(2f, 2f), Vector2.zero);
					cityMeshBuilder.AddPrism(vector4, 0.12f, 6.25f, 10, signalHousing, signalHousing, new Vector2(2f, 2f), Vector2.zero);
					_streetSolid.AddPrism(vector4, 0.17f, 6.3f);
					float num5 = 6.05f;
					float num6 = num + 1f;
					float num7 = 0.9f;
					Vector3 center = vector + vector2 * (num + 1f) + vector3 * ((num6 + num7) * 0.5f) + Vector3.up * num5;
					cityMeshBuilder.AddBox(center, new Vector3(0.16f, 0.16f, num6 - num7), signalHousing, YRot(vector3));
					cityMeshBuilder.AddBox(vector4 + Vector3.up * (num5 - 0.2f + 0.25f), new Vector3(0.2f, 0.5f, 0.2f), signalHousing);
					Vector3 vector5 = -vector2;
					float[] array4 = new float[2]
					{
						roadWidth * 0.345f,
						roadWidth * 0.115f
					};
					foreach (float num8 in array4)
					{
						SignalHead(cityMeshBuilder, array2[num3], vector + vector2 * (num + 1f) + vector3 * num8 + Vector3.up * (num5 - 0.75f), vector5, signalHousing, backplate: true);
					}
					SignalHead(cityMeshBuilder, array2[num3], vector4 + vector5 * 0.3f + Vector3.up * 3.1f - vector3 * 0.05f, vector5, signalHousing, backplate: false);
					PedHead(cityMeshBuilder, array2[num4], vector4 - vector3 * 0.24f + Vector3.up * 2.55f, -vector3, signalHousing);
					PedHead(cityMeshBuilder, array2[num3], vector4 - vector2 * 0.24f + Vector3.up * 2.55f, -vector2, signalHousing);
				}
				GameObject gameObject = Commit(cityMeshBuilder, $"Signal_{i}_{j}", transform, vector);
				if (gameObject == null)
				{
					continue;
				}
				gameObject.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
				for (int m = 0; m < 2; m++)
				{
					Mesh mesh = array2[m].ToMesh($"SignalLamps_{i}_{j}_{m}", vector);
					if (!saveGeneratedObjects)
					{
						mesh.hideFlags = HideFlags.DontSave;
					}
					_generatedAssets.Add(mesh);
					GameObject obj = new GameObject((m == 0) ? "Lamps N-S" : "Lamps E-W");
					obj.transform.SetParent(gameObject.transform, worldPositionStays: false);
					obj.AddComponent<MeshFilter>().sharedMesh = mesh;
					MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
					meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
					meshRenderer.sharedMaterials = new Material[5]
					{
						CityRuntimeMaterials.SignalRedOff,
						CityRuntimeMaterials.SignalYellowOff,
						CityRuntimeMaterials.SignalGreenOff,
						CityRuntimeMaterials.WalkOff,
						CityRuntimeMaterials.DontWalkOff
					};
					cityTrafficSignals.signals[num2].lamps[m] = meshRenderer;
				}
			}
		}
		return dictionary;
	}

	private static void SignalHead(CityMeshBuilder b, LampMesh lamps, Vector3 center, Vector3 face, Material housing, bool backplate)
	{
		float yRotation = YRot(face);
		b.AddBox(center, new Vector3(0.36f, 1.02f, 0.26f), housing, yRotation);
		if (backplate)
		{
			b.AddBox(center - face * 0.15f, new Vector3(0.62f, 1.28f, 0.03f), housing, yRotation);
		}
		b.AddBox(center + Vector3.up * 0.58f, new Vector3(0.06f, 0.14f, 0.06f), housing, yRotation);
		for (int i = 0; i < 3; i++)
		{
			float num = 0.32f - (float)i * 0.32f;
			Vector3 vector = center + face * 0.132f + Vector3.up * num;
			lamps.Disc(i, vector, face, 0.115f);
			b.AddBox(vector + face * 0.07f + Vector3.up * 0.125f, new Vector3(0.28f, 0.02f, 0.15f), housing, yRotation);
		}
	}

	private static void PedHead(CityMeshBuilder b, LampMesh lamps, Vector3 center, Vector3 face, Material housing)
	{
		b.AddBox(center, new Vector3(0.34f, 0.42f, 0.2f), housing, YRot(face));
		lamps.Rect(4, center + face * 0.102f + Vector3.up * 0.09f, face, 0.24f, 0.15f);
		lamps.Rect(3, center + face * 0.102f - Vector3.up * 0.09f, face, 0.24f, 0.15f);
	}

	private void OnEnable()
	{
		AutoGenerate();
	}

	private void OnDisable()
	{
		if (!saveGeneratedObjects && !Application.isPlaying)
		{
			Clear();
		}
	}

	private void OnDestroy()
	{
		if (!saveGeneratedObjects)
		{
			ReleaseAssets();
		}
	}

	private void AutoGenerate()
	{
		if (generateOnEnable && base.isActiveAndEnabled && (Application.isPlaying || (!(library == null) && library.IsValid)))
		{
			Transform generatedRoot = GeneratedRoot;
			if (generatedRoot == null || generatedRoot.childCount == 0)
			{
				Generate();
			}
		}
	}

	[ContextMenu("Generate")]
	public void Generate()
	{
		Clear();
		_lib = library;
		_ownsLibrary = false;
		if (_lib == null || !_lib.IsValid)
		{
			_lib = CityMaterialLibrary.Create(seed);
			_ownsLibrary = true;
		}
		CityPropLibrary props = _lib.props;
		bool flag = props != null;
		DarkMetal = ((flag && props.blackMetal != null) ? props.blackMetal : _lib.darkMetal);
		ConcreteMat = ((flag && props.concreteSmooth != null) ? props.concreteSmooth : _lib.concrete);
		RoofMat = ((flag && props.gravel != null) ? props.gravel : null);
		RoadMat = ((flag && props.asphalt != null) ? props.asphalt : null);
		SidewalkMat = ((flag && props.pavers != null) ? props.pavers : _lib.sidewalk);
		if (Realistic && _lib.hdLook)
		{
			if (_lib.roadHD != null)
			{
				RoadMat = _lib.roadHD;
			}
			if (_lib.sidewalkHD != null)
			{
				SidewalkMat = _lib.sidewalkHD;
			}
		}
		PaintMat = ((flag && props.paintWhite != null) ? props.paintWhite : _lib.paint);
		PaintYellowMat = ((flag && props.paintYellow != null) ? props.paintYellow : _lib.paint);
		CitySurfaceTextures.EnsureKeywords(_lib);
		_rng = new System.Random(seed);
		_lightBudget = (Realistic ? Mathf.Max(maxPointLights, 320) : maxPointLights);
		_buildingCount = 0;
		_rooftops.Clear();
		_monorailRoadsX.Clear();
		_monorailRoadsZ.Clear();
		_root = new GameObject("Generated City").transform;
		_root.SetParent(base.transform, worldPositionStays: false);
		_buildings = Child("Buildings");
		_streets = Child("Streets");
		_traffic = Child("Traffic");
		_lights = Child("Lights");
		_fx = Child("FX");
		StreetBreakables.BeginCity(_root, _lights);
		_pitch = blockSize + 2f * sidewalkWidth + roadWidth;
		_nx = blocksX + 2 * outskirtRings;
		_nz = blocksZ + 2 * outskirtRings;
		_originX = (float)(-_nx) * _pitch * 0.5f;
		_originZ = (float)(-_nz) * _pitch * 0.5f;
		int k = outskirtRings + blocksX / 2;
		int k2 = outskirtRings + blocksZ / 2;
		FallbackSpawnPosition = new Vector3(RoadX(k) + roadWidth * 0.5f + 1.2f, 0.2f, RoadZ(k2) + roadWidth * 0.5f + 3.8f);
		FallbackSpawnRotation = Quaternion.identity;
		_lightRequests.Clear();
		ResetInteriors();
		int num = Mathf.Max(1, Mathf.FloorToInt((blockSize + 2f * sidewalkWidth - 10f) / 26f) + 1);
		_lampLightChance = Mathf.Clamp01((float)maxPointLights * 0.6f / Mathf.Max(1f, (float)(blocksX * blocksZ) * 4f * (float)num));
		_solid.Clear();
		_streetSolid.Clear();
		_foliageCells.Clear();
		if (monorail)
		{
			PickMonorailRoads();
		}
		BuildGroundAndRoads();
		BuildBlocks();
		BuildFoliage();
		BuildFarGround();
		BuildTraffic();
		if (monorail)
		{
			BuildMonorail();
		}
		BuildSearchlights();
		BuildAtmosphere();
		BuildBoundary();
		BuildZoneBarriers();
		FlushLights();
		StreetBreakables.FinishCity();
		if (addColliders)
		{
			GameObject gameObject = new GameObject("Street Collision");
			gameObject.transform.SetParent(_streets, worldPositionStays: false);
			Mesh mesh = _streetSolid.Apply(gameObject, Vector3.zero, "Streets");
			if (mesh != null)
			{
				if (!saveGeneratedObjects)
				{
					mesh.hideFlags = HideFlags.DontSave;
				}
				_generatedAssets.Add(mesh);
			}
		}
		_streetSolid.Clear();
		if (Application.isPlaying && mergeStaticGeometry)
		{
			CityMeshMerger.Merge(_root, new Transform[2] { _buildings, _streets }, _generatedAssets, _generatedAssets);
		}
		CityAmbientAnimator cityAmbientAnimator = _root.gameObject.AddComponent<CityAmbientAnimator>();
		cityAmbientAnimator.library = _lib;
		cityAmbientAnimator.cityRoot = _root;
		cityAmbientAnimator.steadyScreens = Realistic;
		if (Application.isPlaying)
		{
			_root.gameObject.AddComponent<CityLightManager>().RegisterAllUnder(_root);
		}
		if (!saveGeneratedObjects)
		{
			MarkDontSave(_root);
		}
		this.Generated?.Invoke(this);
		if (Application.isPlaying && spawnPlayer)
		{
			CityPlayerSpawner.SpawnOrMove(this);
		}
	}

	[ContextMenu("Clear")]
	public void Clear()
	{
		Transform generatedRoot;
		while ((generatedRoot = GeneratedRoot) != null)
		{
			MeshFilter[] componentsInChildren = generatedRoot.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				Mesh sharedMesh = componentsInChildren[i].sharedMesh;
				if (sharedMesh != null && IsSceneOwned(sharedMesh))
				{
					SafeDestroy(sharedMesh);
				}
			}
			SafeDestroy(generatedRoot.gameObject);
			if (Application.isPlaying)
			{
				generatedRoot.SetParent(null);
			}
		}
		ReleaseAssets();
	}

	private void ReleaseAssets()
	{
		foreach (UnityEngine.Object generatedAsset in _generatedAssets)
		{
			if (generatedAsset != null && IsSceneOwned(generatedAsset))
			{
				SafeDestroy(generatedAsset);
			}
		}
		_generatedAssets.Clear();
		if (_ownsLibrary && _lib != null)
		{
			CityMaterialLibrary.DestroyRuntime(_lib);
		}
		_ownsLibrary = false;
		_lib = null;
		_vehicleMeshes.Clear();
		_coneMesh = null;
	}

	public List<Vector3> GetSidewalkPoints()
	{
		List<Vector3> list = new List<Vector3>();
		float num = blockSize + 2f * sidewalkWidth + roadWidth;
		int num2 = blocksX + 2 * outskirtRings;
		int num3 = blocksZ + 2 * outskirtRings;
		float num4 = (float)(-num2) * num * 0.5f;
		float num5 = (float)(-num3) * num * 0.5f;
		float num6 = roadWidth * 0.5f + sidewalkWidth * 0.5f;
		for (int i = outskirtRings; i <= outskirtRings + blocksX; i++)
		{
			for (int j = outskirtRings; j <= outskirtRings + blocksZ; j++)
			{
				float num7 = num4 + (float)i * num;
				float num8 = num5 + (float)j * num;
				for (int k = -1; k <= 1; k += 2)
				{
					for (int l = -1; l <= 1; l += 2)
					{
						list.Add(new Vector3(num7 + (float)k * num6, 0.2f, num8 + (float)l * num6));
					}
				}
				if (i < outskirtRings + blocksX)
				{
					list.Add(new Vector3(num7 + num * 0.5f, 0.2f, num8 + num6));
					list.Add(new Vector3(num7 + num * 0.5f, 0.2f, num8 - num6));
				}
				if (j < outskirtRings + blocksZ)
				{
					list.Add(new Vector3(num7 + num6, 0.2f, num8 + num * 0.5f));
					list.Add(new Vector3(num7 - num6, 0.2f, num8 + num * 0.5f));
				}
			}
		}
		return list;
	}

	private Transform Child(string n)
	{
		Transform obj = new GameObject(n).transform;
		obj.SetParent(_root, worldPositionStays: false);
		return obj;
	}

	private float Rand()
	{
		return (float)_rng.NextDouble();
	}

	private float Rand(float a, float b)
	{
		return a + (b - a) * (float)_rng.NextDouble();
	}

	private int RandInt(int a, int bExclusive)
	{
		return _rng.Next(a, bExclusive);
	}

	private bool Chance(float p)
	{
		return _rng.NextDouble() < (double)p;
	}

	private T Pick<T>(T[] arr)
	{
		return arr[_rng.Next(arr.Length)];
	}

	private static bool IsSceneOwned(UnityEngine.Object o)
	{
		return true;
	}

	private static void SafeDestroy(UnityEngine.Object o)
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

	private static void MarkDontSave(Transform t)
	{
		t.gameObject.hideFlags = HideFlags.DontSave;
		foreach (Transform item in t)
		{
			MarkDontSave(item);
		}
	}

	private GameObject Commit(CityMeshBuilder b, string name, Transform parent, Vector3 pivot, bool castShadows = true)
	{
		GameObject gameObject = b.Build(name, parent, pivot);
		if (gameObject == null)
		{
			return null;
		}
		MeshFilter component = gameObject.GetComponent<MeshFilter>();
		if (!saveGeneratedObjects)
		{
			component.sharedMesh.hideFlags = HideFlags.DontSave;
		}
		_generatedAssets.Add(component.sharedMesh);
		if (!castShadows)
		{
			gameObject.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
		}
		return gameObject;
	}

	private void AddPointLight(Vector3 pos, Color color, float intensity, float range, string name = "Light", float priority = -1f)
	{
		if (priority < 0f)
		{
			priority = ((intensity >= 10f) ? 2f : 0f) + Rand();
		}
		if (!_dropLights)
		{
			_lightRequests.Add(new LightRequest
			{
				pos = pos,
				color = color,
				intensity = intensity,
				range = range,
				name = name,
				priority = priority
			});
		}
	}

	private void FlushLights()
	{
		_lightRequests.Sort((LightRequest a, LightRequest b) => b.priority.CompareTo(a.priority));
		int num = 0;
		foreach (LightRequest lightRequest2 in _lightRequests)
		{
			if (lightRequest2.priority >= 10f)
			{
				num++;
			}
		}
		int num2 = Mathf.Min(Mathf.Max(_lightBudget, num), _lightRequests.Count);
		for (int num3 = 0; num3 < num2; num3++)
		{
			LightRequest lightRequest = _lightRequests[num3];
			GameObject obj = new GameObject(lightRequest.name);
			obj.transform.SetParent(_lights, worldPositionStays: false);
			obj.transform.position = lightRequest.pos;
			Light light = obj.AddComponent<Light>();
			light.type = LightType.Point;
			light.color = lightRequest.color;
			light.intensity = lightRequest.intensity;
			light.range = lightRequest.range;
			light.shadows = LightShadows.None;
		}
		_lightRequests.Clear();
	}

	private float RoadX(int k)
	{
		return _originX + (float)k * _pitch;
	}

	private float RoadZ(int k)
	{
		return _originZ + (float)k * _pitch;
	}

	private bool IsCoreX(int i)
	{
		if (i >= outskirtRings)
		{
			return i < outskirtRings + blocksX;
		}
		return false;
	}

	private bool IsCoreZ(int j)
	{
		if (j >= outskirtRings)
		{
			return j < outskirtRings + blocksZ;
		}
		return false;
	}

	private void PickMonorailRoads()
	{
		int item = outskirtRings + blocksX / 2 + ((blocksX >= 6) ? (-2) : 0);
		int item2 = outskirtRings + blocksZ / 2 + ((blocksZ >= 6) ? 1 : 0);
		_monorailRoadsX.Add(item);
		_monorailRoadsZ.Add(item2);
	}

	private void BuildGroundAndRoads()
	{
		CityMeshBuilder b = new CityMeshBuilder();
		float num = roadWidth * 0.5f;
		float num2 = RoadX(0) - num;
		float num3 = RoadX(_nx) + num;
		float num4 = RoadZ(0) - num;
		float num5 = RoadZ(_nz) + num;
		for (int i = 0; i <= _nx; i++)
		{
			for (int j = 0; j <= _nz; j++)
			{
				float num6 = RoadX(i);
				float num7 = RoadZ(j);
				if (RoadMat != null)
				{
					FloorQuad(b, RoadMat, num6 - num, num7 - num, num6 + num, num7 + num, 0f, 4f);
				}
				else
				{
					FloorQuad(b, _lib.asphalt, num6 - num, num7 - num, num6 + num, num7 + num, 0f, roadWidth);
				}
			}
		}
		float num8 = roadWidth * 2f;
		for (int k = 0; k <= _nx; k++)
		{
			for (int l = 0; l < _nz; l++)
			{
				float num9 = RoadX(k);
				float num10 = RoadZ(l) + num;
				float num11 = RoadZ(l + 1) - num;
				float y = num10 / num8;
				float y2 = num11 / num8;
				if (RoadMat != null)
				{
					FloorQuad(b, RoadMat, num9 - num, num10, num9 + num, num11, 0f, 4f);
					if (l >= outskirtRings - 1 && l <= outskirtRings + blocksZ)
					{
						LaneMarkings(b, new Vector3(num9, 0f, num10), new Vector3(num9, 0f, num11), Signalized(k, l + 1), Signalized(k, l));
					}
				}
				else
				{
					FloorQuad(b, _lib.road, num9 - num, num10, num9 + num, num11, 0f, new Vector2(0f, y), new Vector2(1f, y), new Vector2(1f, y2), new Vector2(0f, y2));
				}
				int num12;
				if (IsCoreZ(l) && k >= outskirtRings)
				{
					num12 = ((k <= outskirtRings + blocksX) ? 1 : 0);
					if (num12 != 0)
					{
						Crosswalk(b, new Vector3(num9, 0f, num10 + 2f), roadAlongZ: true);
						Crosswalk(b, new Vector3(num9, 0f, num11 - 2f), roadAlongZ: true);
					}
				}
				else
				{
					num12 = 0;
				}
				if (num12 != 0 && !_monorailRoadsX.Contains(k) && Chance(0.12f * signDensity))
				{
					StreetBanner(b, new Vector3(num9, 0f, (num10 + num11) * 0.5f - 10f), roadAlongZ: true);
				}
			}
		}
		for (int m = 0; m <= _nz; m++)
		{
			for (int n = 0; n < _nx; n++)
			{
				float num13 = RoadZ(m);
				float num14 = RoadX(n) + num;
				float num15 = RoadX(n + 1) - num;
				float y3 = num14 / num8;
				float y4 = num15 / num8;
				if (RoadMat != null)
				{
					FloorQuad(b, RoadMat, num14, num13 - num, num15, num13 + num, 0f, 4f);
					if (n >= outskirtRings - 1 && n <= outskirtRings + blocksX)
					{
						LaneMarkings(b, new Vector3(num14, 0f, num13), new Vector3(num15, 0f, num13), Signalized(n + 1, m), Signalized(n, m));
					}
				}
				else
				{
					FloorQuad(b, _lib.road, num14, num13 - num, num15, num13 + num, 0f, new Vector2(0f, y3), new Vector2(0f, y4), new Vector2(1f, y4), new Vector2(1f, y3));
				}
				int num16;
				if (IsCoreX(n) && m >= outskirtRings)
				{
					num16 = ((m <= outskirtRings + blocksZ) ? 1 : 0);
					if (num16 != 0)
					{
						Crosswalk(b, new Vector3(num14 + 2f, 0f, num13), roadAlongZ: false);
						Crosswalk(b, new Vector3(num15 - 2f, 0f, num13), roadAlongZ: false);
					}
				}
				else
				{
					num16 = 0;
				}
				if (num16 != 0 && !_monorailRoadsZ.Contains(m) && Chance(0.12f * signDensity))
				{
					StreetBanner(b, new Vector3((num14 + num15) * 0.5f - 10f, 0f, num13), roadAlongZ: false);
				}
			}
		}
		Commit(b, "Roads", _streets, Vector3.zero, castShadows: false);
		if (addColliders)
		{
			GameObject obj = new GameObject("Ground Collider");
			obj.transform.SetParent(_streets, worldPositionStays: false);
			BoxCollider boxCollider = obj.AddComponent<BoxCollider>();
			boxCollider.center = new Vector3(0f, -0.5f, 0f);
			boxCollider.size = new Vector3(num3 - num2 + 400f, 1f, num5 - num4 + 400f);
		}
	}

	private static void FloorQuad(CityMeshBuilder b, Material m, float x0, float z0, float x1, float z1, float y, Vector2 uv00, Vector2 uv10, Vector2 uv11, Vector2 uv01)
	{
		b.AddQuad(m, new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1), uv00, uv10, uv11, uv01);
	}

	private static void FloorQuad(CityMeshBuilder b, Material m, float x0, float z0, float x1, float z1, float y, float tile)
	{
		FloorQuad(b, m, x0, z0, x1, z1, y, new Vector2(x0, z0) / tile, new Vector2(x1, z0) / tile, new Vector2(x1, z1) / tile, new Vector2(x0, z1) / tile);
	}

	private bool Signalized(int i, int j)
	{
		if (i >= outskirtRings && i <= outskirtRings + blocksX && j >= outskirtRings)
		{
			return j <= outskirtRings + blocksZ;
		}
		return false;
	}

	private void LaneMarkings(CityMeshBuilder b, Vector3 a, Vector3 c, bool stopAtEnd = false, bool stopAtStart = false)
	{
		Vector3 dir = (c - a).normalized;
		Vector3 side = Vector3.Cross(Vector3.up, dir);
		float num = Vector3.Distance(a, c);
		float num2 = 4.2f;
		float num3 = num - 4.2f;
		if (!(num3 <= num2))
		{
			Strip(PaintYellowMat, -0.12f, num2, num3);
			Strip(PaintYellowMat, 0.12f, num2, num3);
			float num4 = roadWidth * 0.23f;
			for (float num5 = num2; num5 < num3 - 3f; num5 += 6f)
			{
				Strip(PaintMat, 0f - num4, num5, num5 + 3f);
				Strip(PaintMat, num4, num5, num5 + 3f);
			}
			Strip(PaintMat, 0f - (roadWidth * 0.5f - 0.35f), num2, num3);
			Strip(PaintMat, roadWidth * 0.5f - 0.35f, num2, num3);
			float num6 = roadWidth * 0.5f - 0.45f;
			if (stopAtEnd)
			{
				Bar(0.25f, num6, num - 4.3f, num - 3.8f);
			}
			if (stopAtStart)
			{
				Bar(0f - num6, -0.25f, 3.8f, 4.3f);
			}
		}
		void Bar(float o0, float o1, float s0, float s1)
		{
			Vector3 vector = a + side * o0 + dir * s0;
			Vector3 vector2 = a + side * o1 + dir * s0;
			Vector3 c2 = a + side * o1 + dir * s1;
			Vector3 vector3 = a + side * o0 + dir * s1;
			vector.y = (vector2.y = (c2.y = (vector3.y = 0.014f)));
			if (Vector3.Cross(vector3 - vector, vector2 - vector).y > 0f)
			{
				b.AddQuad(PaintMat, vector, vector2, c2, vector3);
			}
			else
			{
				b.AddQuad(PaintMat, vector, vector3, c2, vector2);
			}
		}
		void Strip(Material m, float offset, float s0, float s1)
		{
			Vector3 vector = a + side * (offset - 0.06f) + dir * s0;
			Vector3 vector2 = a + side * (offset + 0.06f) + dir * s0;
			Vector3 c2 = a + side * (offset + 0.06f) + dir * s1;
			Vector3 vector3 = a + side * (offset - 0.06f) + dir * s1;
			vector.y = (vector2.y = (c2.y = (vector3.y = 0.012f)));
			if (Vector3.Cross(vector3 - vector, vector2 - vector).y > 0f)
			{
				b.AddQuad(m, vector, vector2, c2, vector3);
			}
			else
			{
				b.AddQuad(m, vector, vector3, c2, vector2);
			}
		}
	}

	private void Crosswalk(CityMeshBuilder b, Vector3 c, bool roadAlongZ)
	{
		float num = roadWidth * 0.5f - 0.8f;
		for (float num2 = 0f - num; num2 < num; num2 += 1.3f)
		{
			Vector3 vector = (roadAlongZ ? (c + new Vector3(num2, 0.015f, 0f)) : (c + new Vector3(0f, 0.015f, num2)));
			Vector3 vector2 = (roadAlongZ ? new Vector3(0.3f, 0f, 1.6f) : new Vector3(1.6f, 0f, 0.3f));
			FloorQuad(b, PaintMat, vector.x - vector2.x, vector.z - vector2.z, vector.x + vector2.x, vector.z + vector2.z, vector.y, 1f);
		}
	}

	private void StreetBanner(CityMeshBuilder b, Vector3 c, bool roadAlongZ)
	{
		Vector3 vector = (roadAlongZ ? Vector3.right : Vector3.forward);
		Vector3 vector2 = (roadAlongZ ? Vector3.forward : Vector3.right);
		float num = roadWidth * 0.5f + 0.9f;
		float num2 = Rand(7.5f, 10f);
		float[] array = new float[2]
		{
			0f - num,
			num
		};
		foreach (float num3 in array)
		{
			b.AddBox(c + vector * num3 + Vector3.up * (num2 * 0.5f), new Vector3(0.35f, num2, 0.35f), DarkMetal);
			_streetSolid.AddBox(c + vector * num3 + Vector3.up * (num2 * 0.5f), new Vector3(0.37f, num2, 0.37f));
		}
		array = new float[2]
		{
			0f - num,
			num
		};
		foreach (float num4 in array)
		{
			_curbObstacles.Add(c + vector * num4);
		}
		b.AddBox(c + Vector3.up * (num2 + 0.3f), roadAlongZ ? new Vector3(num * 2f + 0.6f, 0.5f, 0.5f) : new Vector3(0.5f, 0.5f, num * 2f + 0.6f), DarkMetal);
		int num5 = RandInt(5, 10);
		float num6 = Rand(1.4f, 2f);
		float num7 = Mathf.Min((float)num5 * num6, roadWidth - 1f);
		num5 = Mathf.Max(3, Mathf.FloorToInt(num7 / num6));
		num7 = (float)num5 * num6;
		Material m = Pick(_lib.signs);
		(Vector2, Vector2) tuple = GlyphRow(num5);
		Vector3 vector3 = c + Vector3.up * (num2 - num6 * 0.5f - 0.2f);
		b.AddBox(vector3, roadAlongZ ? new Vector3(num7 + 0.4f, num6 + 0.4f, 0.3f) : new Vector3(0.3f, num6 + 0.4f, num7 + 0.4f), DarkMetal);
		AddPanel(b, m, vector3 + vector2 * 0.17f, vector2, num7, num6, tuple.Item1, tuple.Item2);
		AddPanel(b, m, vector3 - vector2 * 0.17f, -vector2, num7, num6, tuple.Item1, tuple.Item2);
		Material neon = Pick(_lib.neon);
		AddFrame(b, Trim(neon), vector3 + vector2 * 0.18f, vector2, num7 + 0.3f, num6 + 0.3f, 0.08f);
		AddFrame(b, Trim(neon), vector3 - vector2 * 0.18f, -vector2, num7 + 0.3f, num6 + 0.3f, 0.08f);
		if (Chance(0.5f))
		{
			AddPointLight(vector3 + Vector3.down * 1.5f, SignColor(m), 6f, 14f, "Banner Light");
		}
	}

	private void BuildBlocks()
	{
		List<Vector2Int> list = new List<Vector2Int>();
		for (int i = outskirtRings; i < outskirtRings + blocksX; i++)
		{
			for (int j = outskirtRings; j < outskirtRings + blocksZ; j++)
			{
				list.Add(new Vector2Int(i, j));
			}
		}
		Vector2 mid = new Vector2((float)outskirtRings + (float)(blocksX - 1) * 0.5f, (float)outskirtRings + (float)(blocksZ - 1) * 0.5f);
		list.Sort((Vector2Int a, Vector2Int c) => (Vector2.Distance((Vector2)a, mid) + Hash01(a) * 1.5f).CompareTo(Vector2.Distance((Vector2)c, mid) + Hash01(c) * 1.5f));
		HashSet<Vector2Int> hashSet = new HashSet<Vector2Int>();
		HashSet<Vector2Int> hashSet2 = new HashSet<Vector2Int>();
		for (int num = 0; num < list.Count; num++)
		{
			if (hashSet.Count >= megaTowers)
			{
				break;
			}
			hashSet.Add(list[num]);
		}
		_hscBlock = ((megaTowers > 0 && list.Count > 0) ? list[0] : new Vector2Int(-1, -1));
		for (int num2 = megaTowers + 2; num2 < list.Count; num2 += 3)
		{
			if (hashSet2.Count >= plazas)
			{
				break;
			}
			hashSet2.Add(list[num2]);
		}
		PlanZones();
		ChooseInteriorBlocks(list, hashSet, hashSet2);
		ResetPosters();
		float num3 = (float)Mathf.Max(blocksX, blocksZ) * _pitch * 0.5f;
		for (int num4 = 0; num4 < _nx; num4++)
		{
			for (int num5 = 0; num5 < _nz; num5++)
			{
				Vector2Int vector2Int = new Vector2Int(num4, num5);
				BeginBlock(vector2Int);
				bool flag = IsCoreX(num4) && IsCoreZ(num5);
				float num6 = RoadX(num4) + roadWidth * 0.5f;
				float num7 = RoadX(num4 + 1) - roadWidth * 0.5f;
				float num8 = RoadZ(num5) + roadWidth * 0.5f;
				float num9 = RoadZ(num5 + 1) - roadWidth * 0.5f;
				Rect rect = Rect.MinMaxRect(num6, num8, num7, num9);
				Rect rect2 = Rect.MinMaxRect(num6 + sidewalkWidth, num8 + sidewalkWidth, num7 - sidewalkWidth, num9 - sidewalkWidth);
				float dist = rect.center.magnitude / num3;
				CityMeshBuilder cityMeshBuilder = new CityMeshBuilder();
				if (hashSet2.Contains(vector2Int))
				{
					BuildPlaza(cityMeshBuilder, rect2);
				}
				else if (hashSet.Contains(vector2Int))
				{
					BuildMegaTower(rect2, rect, vector2Int == _hscBlock);
				}
				else if (apartmentTower && vector2Int == _spawnBlock)
				{
					BuildTowerBlock(rect2, flag, dist);
				}
				else if (!BuildDistrictBlock(vector2Int, rect, rect2, flag, dist, cityMeshBuilder))
				{
					foreach (Rect item in SplitLots(rect2, flag, dist))
					{
						float height = (flag ? CoreHeight(dist) : OutskirtHeight(num4, num5));
						BuildBuilding(item, rect2, height, flag);
					}
				}
				Vector2 uvScale = ((SidewalkMat == _lib.sidewalkHD && SidewalkMat != null) ? new Vector2(3.2f, 3.2f) : ((SidewalkMat != _lib.sidewalk) ? new Vector2(2.5f, 2.5f) : new Vector2(8f, 8f)));
				foreach (Rect item2 in Pieces(rect, _blockHole.HasValue ? new List<Rect> { _blockHole.Value } : null))
				{
					cityMeshBuilder.AddBox(new Vector3(item2.center.x, 0.1f, item2.center.y), new Vector3(item2.width, 0.2f, item2.height), 0f, ConcreteMat, SidewalkMat, null, uvScale, Vector2.zero);
				}
				List<PosterSite> sites = PlanPosterSites(rect, vector2Int, flag);
				if (flag)
				{
					StreetProps(cityMeshBuilder, rect, rect2);
				}
				ZoneDressing(cityMeshBuilder, rect, rect2, vector2Int, flag);
				BuildPosterSites(cityMeshBuilder, sites, vector2Int);
				EndBlock(vector2Int);
				Vector3 pivot = new Vector3(rect.center.x, 0f, rect.center.y);
				GameObject gameObject = Commit(cityMeshBuilder, $"Block_{num4}_{num5}", _streets, pivot);
				if (gameObject != null && addColliders)
				{
					BoxCollider boxCollider = gameObject.AddComponent<BoxCollider>();
					boxCollider.center = new Vector3(0f, 0.1f, 0f);
					boxCollider.size = new Vector3(rect.width, 0.2f, rect.height);
					Mesh mesh = _solid.Apply(gameObject, pivot, gameObject.name);
					if (mesh != null)
					{
						if (!saveGeneratedObjects)
						{
							mesh.hideFlags = HideFlags.DontSave;
						}
						_generatedAssets.Add(mesh);
					}
				}
				_solid.Clear();
			}
		}
	}

	private static float Hash01(Vector2Int v)
	{
		int num = (v.x * 73856093) ^ (v.y * 19349663);
		return (float)(uint)(((num ^ (num >>> 13)) * 1274126177) & 0xFFFF) / 65535f;
	}

	private float CoreHeight(float dist)
	{
		float t = Mathf.Pow(1f - Mathf.Clamp01(dist), downtownFalloff);
		float num = Mathf.Lerp(minHeight, maxHeight, t) * Rand(0.45f, 1.05f);
		if (Chance(0.07f))
		{
			num *= 1.5f;
		}
		if (Chance(0.25f))
		{
			num = Mathf.Min(num, Rand(minHeight, minHeight * 2.2f));
		}
		return Mathf.Max(minHeight, num);
	}

	private float OutskirtHeight(int i, int j)
	{
		int num = Mathf.Max(Mathf.Max(outskirtRings - i, i - (outskirtRings + blocksX - 1)), Mathf.Max(outskirtRings - j, j - (outskirtRings + blocksZ - 1)));
		float num2 = 1f - 0.15f * (float)(num - 1);
		return Rand(minHeight * 1.5f, maxHeight * 0.55f) * num2 * (Chance(0.1f) ? 1.6f : 1f);
	}

	private List<Rect> SplitLots(Rect r, bool isCore, float dist)
	{
		List<Rect> list = new List<Rect>();
		float maxLot = (isCore ? Mathf.Lerp(44f, 24f, Mathf.Clamp01(dist)) : 34f);
		Split(r, maxLot, 0, list);
		return list;
	}

	private void Split(Rect r, float maxLot, int depth, List<Rect> outList)
	{
		bool flag = r.width > maxLot || r.height > maxLot;
		if (depth > 5 || (!flag && (r.width < maxLot * 0.7f || Chance(0.5f))) || (r.width < 14f && r.height < 14f))
		{
			outList.Add(r);
			return;
		}
		bool num = r.width >= r.height;
		float num2 = Rand(0.35f, 0.65f);
		if (num && r.width >= 14f)
		{
			float num3 = r.xMin + r.width * num2;
			Split(Rect.MinMaxRect(r.xMin, r.yMin, num3, r.yMax), maxLot, depth + 1, outList);
			Split(Rect.MinMaxRect(num3, r.yMin, r.xMax, r.yMax), maxLot, depth + 1, outList);
		}
		else if (r.height >= 14f)
		{
			float num4 = r.yMin + r.height * num2;
			Split(Rect.MinMaxRect(r.xMin, r.yMin, r.xMax, num4), maxLot, depth + 1, outList);
			Split(Rect.MinMaxRect(r.xMin, num4, r.xMax, r.yMax), maxLot, depth + 1, outList);
		}
		else
		{
			outList.Add(r);
		}
	}
}
