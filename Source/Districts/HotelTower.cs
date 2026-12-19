using System.Collections.Generic;
using CyberpunkCity;
using GameHUD;
using Story;
using UnityEngine;
using UnityEngine.Rendering;

namespace Districts;

public class HotelTower : MonoBehaviour
{
	public static readonly List<HotelTower> All = new List<HotelTower>();

	public string facilityId = "";

	public string hotelName = "";

	public Color accent = new Color(1f, 0.72f, 0.35f);

	public Vector3 origin;

	public Vector3 right = Vector3.right;

	public Vector3 fwd = Vector3.forward;

	public float roomW;

	public float depth;

	public int floors;

	public int roomsPerFloor;

	public float[] slotX0;

	public float[] slotX1;

	public float[] doorX;

	public float roomBack;

	public float corridorFront;

	public float corridorBack;

	public float[] floorY;

	public float corridorHeight = 2.9f;

	public CitySlidingDoor[] doors;

	public CityElevator elevator;

	public Material wood;

	public Material floorMat;

	public Material wallMat;

	public Material ceilingMat;

	public Material linen;

	public Material fabric;

	public Material blanket;

	public Material curtain;

	public Material leather;

	public Material rug;

	public Material dark;

	public Material screen;

	public Material lamp;

	public Material glow;

	public Material trim;

	public const float RoomCeiling = 3f;

	private const float PartT = 0.12f;

	private const float Tick = 0.25f;

	private int _built;

	private GameObject _suite;

	private readonly List<Object> _owned = new List<Object>();

	private GameObject[] _floorLights;

	private Light _roomLight;

	private int _band = -2;

	private int _announced = -1;

	private float _next;

	private bool[] _doorsOn;

	public int MyRoom
	{
		get
		{
			if (!DistrictState.HasHotelRoom(facilityId))
			{
				return 0;
			}
			int hotelRoom = DistrictState.HotelRoom;
			if (!Parse(hotelRoom, out var _, out var _))
			{
				return 0;
			}
			return hotelRoom;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetRegistry()
	{
		All.Clear();
	}

	public static HotelTower For(string facilityId)
	{
		if (string.IsNullOrEmpty(facilityId))
		{
			return null;
		}
		foreach (HotelTower item in All)
		{
			if (item != null && item.facilityId == facilityId)
			{
				return item;
			}
		}
		return null;
	}

	public static int RoomNumber(int floorIndex, int slot)
	{
		return (floorIndex + 2) * 100 + slot + 1;
	}

	public static int FloorOf(int room)
	{
		return room / 100;
	}

	public bool Parse(int room, out int floorIndex, out int slot)
	{
		floorIndex = room / 100 - 2;
		slot = room % 100 - 1;
		if (room > 0 && floorIndex >= 0 && floorIndex < floors && slot >= 0)
		{
			return slot < roomsPerFloor;
		}
		return false;
	}

	public int RandomRoom()
	{
		int num = ((floors > 2) ? (floors / 2) : 0);
		return RoomNumber(Random.Range(num, Mathf.Max(num + 1, floors)), Random.Range(0, Mathf.Max(1, roomsPerFloor)));
	}

	public Vector3 DoorPosition(int room)
	{
		if (!Parse(room, out var floorIndex, out var slot))
		{
			return base.transform.position;
		}
		return W(doorX[slot], corridorFront + 0.6f, floorY[floorIndex]);
	}

	public CitySlidingDoor DoorOf(int room)
	{
		if (!Parse(room, out var floorIndex, out var slot) || doors == null || floorIndex * roomsPerFloor + slot >= doors.Length)
		{
			return null;
		}
		return doors[floorIndex * roomsPerFloor + slot];
	}

	private Vector3 W(float lx, float lz, float y)
	{
		return new Vector3(origin.x, y, origin.z) + right * lx + fwd * lz;
	}

	private void OnEnable()
	{
		if (!All.Contains(this))
		{
			All.Add(this);
		}
		DistrictState.Changed += Reconcile;
	}

	private void OnDisable()
	{
		All.Remove(this);
		DistrictState.Changed -= Reconcile;
	}

	private void OnDestroy()
	{
		foreach (Object item in _owned)
		{
			if (item != null)
			{
				Object.Destroy(item);
			}
		}
		_owned.Clear();
	}

	private void Start()
	{
		if (doors != null)
		{
			for (int i = 0; i < doors.Length; i++)
			{
				CitySlidingDoor citySlidingDoor = doors[i];
				if (!(citySlidingDoor == null))
				{
					int room = RoomNumber(i / Mathf.Max(1, roomsPerFloor), i % Mathf.Max(1, roomsPerFloor));
					citySlidingDoor.allowOpen = () => MyRoom == room || InsideRoom(room);
					HotelRoomDoor hotelRoomDoor = citySlidingDoor.gameObject.AddComponent<HotelRoomDoor>();
					hotelRoomDoor.tower = this;
					hotelRoomDoor.room = room;
				}
			}
		}
		_doorsOn = new bool[Mathf.Max(0, floors)];
		for (int num = 0; num < _doorsOn.Length; num++)
		{
			_doorsOn[num] = true;
		}
		BuildFloorLights();
		LobbySign();
		Reconcile();
	}

	public void Reconcile()
	{
		if (this == null || floorY == null)
		{
			return;
		}
		int num = 0;
		if (DistrictState.HasHotelRoom(facilityId))
		{
			int hotelRoom = DistrictState.HotelRoom;
			if (!Parse(hotelRoom, out var _, out var _))
			{
				DistrictState.SetHotelRoom(RandomRoom());
				return;
			}
			num = hotelRoom;
		}
		if (num != _built || (num != 0 && !(_suite != null)))
		{
			ClearSuite();
			if (num != 0)
			{
				BuildSuite(num);
			}
			_built = num;
			_announced = -1;
		}
	}

	private void ClearSuite()
	{
		if (_suite != null)
		{
			Object.Destroy(_suite);
		}
		_suite = null;
		_roomLight = null;
		foreach (Object item in _owned)
		{
			if (item != null && !(item is Material))
			{
				Object.Destroy(item);
			}
		}
		_owned.RemoveAll((Object o) => o == null || !(o is Material));
	}

	private bool InsideRoom(int room)
	{
		CityPlayerController active = CityPlayerController.Active;
		if (active == null || !Parse(room, out var floorIndex, out var slot))
		{
			return false;
		}
		Vector3 position = active.transform.position;
		Vector3 lhs = position - origin;
		float num = Vector3.Dot(lhs, right);
		float num2 = Vector3.Dot(lhs, fwd);
		if (num > slotX0[slot] && num < slotX1[slot] && num2 > -0.2f && num2 < roomBack + 0.05f && position.y > floorY[floorIndex] - 0.3f)
		{
			return position.y < floorY[floorIndex] + 3f;
		}
		return false;
	}

	private void Update()
	{
		if (Time.unscaledTime < _next || floorY == null)
		{
			return;
		}
		_next = Time.unscaledTime + 0.25f;
		Camera main = Camera.main;
		if (main == null)
		{
			return;
		}
		Vector3 position = main.transform.position;
		Vector3 lhs = position - origin;
		float f = Vector3.Dot(lhs, right);
		float num = Vector3.Dot(lhs, fwd);
		bool flag = Mathf.Abs(f) < roomW * 0.5f + 30f && num > -30f && num < depth + 30f;
		bool num2 = Mathf.Abs(f) < roomW * 0.5f + 0.2f && num > -0.4f && num < depth + 0.4f;
		int num3 = -1;
		if (num2)
		{
			for (int i = 0; i < floors; i++)
			{
				if (position.y > floorY[i] - 0.4f && position.y < floorY[i] + 3.2f)
				{
					num3 = i;
					break;
				}
			}
		}
		if (num3 != _band)
		{
			_band = num3;
			if (_floorLights != null)
			{
				for (int j = 0; j < _floorLights.Length; j++)
				{
					if (_floorLights[j] != null)
					{
						_floorLights[j].SetActive(j == num3);
					}
				}
			}
			if (_roomLight != null && Parse(_built, out var floorIndex, out var _))
			{
				_roomLight.gameObject.SetActive(floorIndex == num3);
			}
		}
		if (doors != null && _doorsOn != null)
		{
			for (int k = 0; k < floors; k++)
			{
				bool flag2 = flag && Mathf.Abs(position.y - (floorY[k] + 1.5f)) < 8f;
				if (flag2 == _doorsOn[k])
				{
					continue;
				}
				bool flag3 = true;
				for (int l = 0; l < roomsPerFloor; l++)
				{
					CitySlidingDoor citySlidingDoor = doors[k * roomsPerFloor + l];
					if (!(citySlidingDoor == null))
					{
						if (!flag2 && citySlidingDoor.OpenAmount > 0f)
						{
							flag3 = false;
						}
						else
						{
							citySlidingDoor.enabled = flag2;
						}
					}
				}
				if (flag3)
				{
					_doorsOn[k] = flag2;
				}
			}
		}
		int myRoom = MyRoom;
		if (myRoom != 0 && elevator != null && Parse(myRoom, out var floorIndex2, out var slot2))
		{
			int num4 = floorIndex2 + 1;
			if (elevator.CurrentState == CityElevator.State.Moving)
			{
				_announced = -1;
			}
			else if (_announced != num4 && elevator.CurrentStop == num4 && elevator.CurrentState == CityElevator.State.Open && elevator.LocalRiderInside())
			{
				_announced = num4;
				string text = ((doorX[slot2] < -0.3f) ? "left" : ((doorX[slot2] > 0.3f) ? "right" : "ahead"));
				text = ((text == "left") ? "right" : ((text == "right") ? "left" : text));
				HUDMessages.Show($"YOUR FLOOR // ROOM {myRoom}: the green door, to your {text}", accent);
			}
		}
	}

	private void BuildFloorLights()
	{
		_floorLights = new GameObject[floors];
		for (int i = 0; i < floors; i++)
		{
			GameObject gameObject = new GameObject($"Floor {i + 2} Lights");
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			gameObject.SetActive(value: false);
			float lz = (corridorFront + corridorBack) * 0.5f;
			for (int j = -1; j <= 1; j += 2)
			{
				GameObject obj = new GameObject("Corridor Light");
				obj.transform.SetParent(gameObject.transform, worldPositionStays: false);
				obj.transform.position = W((float)j * roomW * 0.25f, lz, floorY[i] + corridorHeight - 0.3f);
				Light light = obj.AddComponent<Light>();
				light.type = LightType.Point;
				light.color = new Color(1f, 0.86f, 0.7f);
				light.intensity = 2.2f;
				light.range = Mathf.Max(5.5f, roomW * 0.32f);
				light.shadows = LightShadows.None;
			}
			_floorLights[i] = gameObject;
		}
	}

	private void LobbySign()
	{
		if (floors > 0)
		{
			Vector3 position = W(0f, corridorBack - 0.05f, origin.y + 3.45f);
			CineKit.Text3D(base.transform, base.transform.InverseTransformPoint(position), base.transform.InverseTransformDirection(fwd), $"GUEST ROOMS  //  FLOORS 2-{floors + 1}", 0.24f, accent, null, 3.4f).gameObject.name = "Guest Rooms Sign";
		}
	}

	private void BuildSuite(int room)
	{
		if (!Parse(room, out var floorIndex, out var slot))
		{
			return;
		}
		float num = floorY[floorIndex];
		float num2 = slotX0[slot];
		float num3 = slotX1[slot];
		float num4 = doorX[slot];
		float num5 = roomBack;
		float num6 = num + 3f;
		_suite = new GameObject($"Hotel Room {room}");
		_suite.transform.SetParent(base.transform, worldPositionStays: false);
		CityMeshBuilder b = new CityMeshBuilder();
		List<Bounds> cols = new List<Bounds>();
		float num7 = num2 + 0.12f;
		float num8 = num3 - 0.12f;
		Box(num2, -0.05f, num, num7, num5, num6 + 0.2f, wallMat);
		Box(num8, -0.05f, num, num3, num5, num6 + 0.2f, wallMat);
		float num9 = num7 + 0.55f;
		float num10 = num8 - 0.55f;
		float num11 = num + 0.85f;
		float num12 = num + 2.45f;
		Box(num7, -0.12f, num, num9, 0f, num6, wallMat);
		Box(num10, -0.12f, num, num8, 0f, num6, wallMat);
		Box(num9, -0.12f, num, num10, 0f, num11, wallMat);
		Box(num9, -0.12f, num12, num10, 0f, num6, wallMat);
		Box(num9 - 0.04f, -0.02f, num11 - 0.04f, num10 + 0.04f, 0.18f, num11, wood, collide: false);
		CityRuntimeMaterials.Ensure();
		if (CityRuntimeMaterials.GlassClear != null)
		{
			Box(num9, -0.09f, num11, num10, -0.07f, num12, CityRuntimeMaterials.GlassClear, collide: false);
		}
		Box(num9 - 0.45f, 0.06f, num + 0.05f, num9 + 0.12f, 0.16f, num12 + 0.3f, curtain, collide: false);
		Box(num10 - 0.12f, 0.06f, num + 0.05f, num10 + 0.45f, 0.16f, num12 + 0.3f, curtain, collide: false);
		Box(num9 - 0.5f, 0.02f, num12 + 0.3f, num10 + 0.5f, 0.2f, num12 + 0.38f, trim, collide: false);
		Quad(num7, 0f, num8, num5, num + 0.004f, floorMat, down: false);
		Quad(num7, 0f, num8, num5, num6, ceilingMat, down: true);
		Box(num7, num5 - 0.02f, num, num8, num5, num + 0.09f, dark, collide: false);
		for (int i = -1; i <= 1; i += 2)
		{
			Box(num4 + (float)i * 0.53f - 0.03f, num5 - 0.025f, num, num4 + (float)i * 0.53f + 0.03f, num5, num + 2.26f, wood, collide: false);
		}
		Box(num4 - 0.56f, num5 - 0.025f, num + 2.2f, num4 + 0.56f, num5, num + 2.26f, wood, collide: false);
		float num13 = Mathf.Clamp(num5 * 0.5f, 1.9f, num5 - 2.2f);
		float num14 = 2.15f;
		float num15 = 1.6f;
		float num16 = num7;
		float num17 = num7 + num14;
		Box(num16, num13 - num15 * 0.5f, num, num17, num13 + num15 * 0.5f, num + 0.42f, wood);
		Box(num16 + 0.04f, num13 - num15 * 0.5f + 0.03f, num + 0.42f, num17 - 0.03f, num13 + num15 * 0.5f - 0.03f, num + 0.62f, linen, collide: false);
		Box(num16 + 0.1f, num13 - 0.68f, num + 0.62f, num16 + 0.48f, num13 + 0.68f, num + 0.74f, linen, collide: false);
		Box(num16 + 0.75f, num13 - num15 * 0.5f, num + 0.6f, num17 + 0.02f, num13 + num15 * 0.5f, num + 0.67f, blanket, collide: false);
		Box(num16, num13 - num15 * 0.5f - 0.05f, num, num16 + 0.09f, num13 + num15 * 0.5f + 0.05f, num + 1.25f, leather, collide: false);
		for (int j = -1; j <= 1; j += 2)
		{
			float num18 = num13 + (float)j * (num15 * 0.5f + 0.32f);
			Box(num16, num18 - 0.23f, num, num16 + 0.46f, num18 + 0.23f, num + 0.56f, wood);
			Box(num16 + 0.17f, num18 - 0.06f, num + 0.56f, num16 + 0.29f, num18 + 0.06f, num + 0.86f, lamp, collide: false);
		}
		Quaternion rotation = Quaternion.LookRotation(right, Vector3.up);
		Vector3 mattressTop = W((num16 + num17) * 0.5f + 0.45f, num13, num + 0.62f);
		RestBed.Create(_suite.transform, mattressTop, rotation, facilityId, hotelName, new Vector3(0f, 0f, -0.45f));
		float num19 = 0.35f;
		float num20 = Mathf.Min(1.55f, num13 - num15 * 0.5f - 0.7f);
		if (num20 - num19 > 0.8f)
		{
			Box(num7, num19, num, num7 + 0.55f, num20, num + 0.55f, leather);
			Box(num7 + 0.54f, (num19 + num20) * 0.5f - 0.1f, num + 0.4f, num7 + 0.56f, (num19 + num20) * 0.5f + 0.1f, num + 0.46f, trim, collide: false);
			StorageBox.Create(_suite.transform, W(num7 + 0.28f, (num19 + num20) * 0.5f, num + 0.3f), new Vector3(num20 - num19, 0.6f, 0.6f), Quaternion.LookRotation(right, Vector3.up), facilityId + "-stash", "Room Stash", hotelName, 30, accent, facilityId);
		}
		else
		{
			Box(num17 + 0.05f, num13 - 0.6f, num, num17 + 0.6f, num13 + 0.6f, num + 0.5f, leather);
			StorageBox.Create(_suite.transform, W(num17 + 0.33f, num13, num + 0.3f), new Vector3(1.2f, 0.6f, 0.6f), Quaternion.LookRotation(right, Vector3.up), facilityId + "-stash", "Room Stash", hotelName, 30, accent, facilityId);
		}
		float num21 = num5 - 0.05f;
		float num22 = Mathf.Max(num21 - 1.3f, num13 + 0.2f);
		if (num4 + 0.56f < num8 - 0.6f)
		{
			Box(num8 - 0.6f, num22, num, num8, num21, num + 2.2f, wood);
			Box(num8 - 0.61f, (num22 + num21) * 0.5f - 0.005f, num + 0.2f, num8 - 0.6f, (num22 + num21) * 0.5f + 0.005f, num + 2f, dark, collide: false);
			StorageBox.Create(_suite.transform, W(num8 - 0.3f, (num22 + num21) * 0.5f, num + 1.1f), new Vector3(num21 - num22, 2.2f, 0.6f), Quaternion.LookRotation(-right, Vector3.up), facilityId + "-wardrobe", "Wardrobe", hotelName, 20, accent, facilityId);
		}
		float num23 = num13;
		Box(num8 - 0.4f, num23 - 0.65f, num, num8, num23 + 0.65f, num + 0.5f, wood);
		Box(num8 - 0.06f, num23 - 0.62f, num + 1.05f, num8, num23 + 0.62f, num + 1.75f, dark, collide: false);
		Box(num8 - 0.075f, num23 - 0.58f, num + 1.08f, num8 - 0.06f, num23 + 0.58f, num + 1.72f, screen, collide: false);
		Box(num8 - 0.85f, 0.45f, num, num8 - 0.1f, 1.2f, num + 0.45f, fabric);
		Box(num8 - 0.85f, 0.45f, num + 0.45f, num8 - 0.1f, 0.6f, num + 0.95f, fabric, collide: false);
		Box(num8 - 0.85f, 0.45f, num + 0.45f, num8 - 0.7f, 1.2f, num + 0.65f, fabric, collide: false);
		Box(num8 - 0.25f, 0.45f, num + 0.45f, num8 - 0.1f, 1.2f, num + 0.65f, fabric, collide: false);
		Quad(num7 + 0.9f, num13 - 1.3f, Mathf.Min(num8 - 0.6f, num7 + 3.4f), num13 + 1.3f, num + 0.012f, rug, down: false);
		Box((num7 + num8) * 0.5f - 0.3f, num5 * 0.5f - 0.3f, num6 - 0.04f, (num7 + num8) * 0.5f + 0.3f, num5 * 0.5f + 0.3f, num6, lamp, collide: false);
		float num24 = corridorFront;
		for (int k = -1; k <= 1; k += 2)
		{
			Box(num4 + (float)k * 0.62f - 0.035f, num24 + 0.025f, num + 0.02f, num4 + (float)k * 0.62f + 0.035f, num24 + 0.05f, num + 2.36f, glow, collide: false);
		}
		Box(num4 - 0.655f, num24 + 0.025f, num + 2.29f, num4 + 0.655f, num24 + 0.05f, num + 2.36f, glow, collide: false);
		GameObject gameObject = b.Build("Room " + room, _suite.transform, W((num2 + num3) * 0.5f, num5 * 0.5f, num));
		if (gameObject != null)
		{
			gameObject.transform.rotation = Quaternion.identity;
			MeshFilter component = gameObject.GetComponent<MeshFilter>();
			if (component != null)
			{
				_owned.Add(component.sharedMesh);
			}
			gameObject.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
		}
		GameObject gameObject2 = new GameObject("Colliders");
		gameObject2.transform.SetParent(_suite.transform, worldPositionStays: false);
		gameObject2.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
		foreach (Bounds item in cols)
		{
			BoxCollider boxCollider = gameObject2.AddComponent<BoxCollider>();
			boxCollider.center = gameObject2.transform.InverseTransformPoint(item.center);
			boxCollider.size = item.size;
		}
		CineKit.Text3D(_suite.transform, _suite.transform.InverseTransformPoint(W(num4, num24 + 0.07f, num + 2.62f)), _suite.transform.InverseTransformDirection(-fwd), $"YOUR ROOM  {room}", 0.2f, new Color(0.35f, 1f, 0.55f), null, 2.2f).gameObject.name = "Your Room Sign";
		GameObject obj = new GameObject("Your Hotel Room");
		obj.transform.SetParent(_suite.transform, worldPositionStays: false);
		obj.transform.position = W(num4, num24 + 0.5f, num + 1f);
		MinimapMarker.Add(obj, MinimapIcon.Diamond, new Color(0.35f, 1f, 0.55f), "", $"Your room {room} (floor {FloorOf(room)}, {hotelName})", clampToEdge: false, 15f, 6).category = MapCategory.Home;
		GameObject gameObject3 = new GameObject("Room Light");
		gameObject3.transform.SetParent(_suite.transform, worldPositionStays: false);
		gameObject3.transform.position = W((num7 + num8) * 0.5f, num5 * 0.5f, num6 - 0.35f);
		_roomLight = gameObject3.AddComponent<Light>();
		_roomLight.type = LightType.Point;
		_roomLight.color = new Color(1f, 0.82f, 0.6f);
		_roomLight.intensity = 2.4f;
		_roomLight.range = Mathf.Max(6f, num5 + 1f);
		_roomLight.shadows = LightShadows.None;
		gameObject3.SetActive(floorIndex == _band);
		void Box(float lx0, float lz0, float y0, float lx1, float lz1, float y1, Material m, bool collide = true)
		{
			if (!(m == null) && !(lx1 - lx0 < 0.004f) && !(lz1 - lz0 < 0.004f) && !(y1 - y0 < 0.004f))
			{
				Vector3 center = W((lx0 + lx1) * 0.5f, (lz0 + lz1) * 0.5f, (y0 + y1) * 0.5f);
				Vector3 size = Size(lx1 - lx0, y1 - y0, lz1 - lz0);
				b.AddBox(center, size, m);
				if (collide)
				{
					cols.Add(new Bounds(center, size));
				}
			}
		}
		void Quad(float lx0, float lz0, float lx1, float lz1, float y, Material m, bool down)
		{
			Vector3 vector = W(lx0, lz0, y);
			Vector3 vector2 = W(lx1, lz1, y);
			float x = Mathf.Min(vector.x, vector2.x);
			float x2 = Mathf.Max(vector.x, vector2.x);
			float num25 = Mathf.Min(vector.z, vector2.z);
			float num26 = Mathf.Max(vector.z, vector2.z);
			if (!down)
			{
				b.AddQuad(m, new Vector3(x, y, num25), new Vector3(x2, y, num25), new Vector3(x2, y, num26), new Vector3(x, y, num26), new Vector2(x, num25) / 2f, new Vector2(x2, num25) / 2f, new Vector2(x2, num26) / 2f, new Vector2(x, num26) / 2f);
			}
			else
			{
				b.AddQuad(m, new Vector3(x, y, num25), new Vector3(x, y, num26), new Vector3(x2, y, num26), new Vector3(x2, y, num25), new Vector2(x, num25) / 2f, new Vector2(x, num26) / 2f, new Vector2(x2, num26) / 2f, new Vector2(x2, num25) / 2f);
			}
		}
		Vector3 Size(float sx, float sy, float sz)
		{
			return new Vector3(Mathf.Abs(right.x) * sx + Mathf.Abs(fwd.x) * sz, sy, Mathf.Abs(right.z) * sx + Mathf.Abs(fwd.z) * sz);
		}
	}
}
