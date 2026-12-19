using System;
using System.Collections.Generic;
using GameHUD;
using UnityEngine;

namespace CyberpunkCity;

public class CityTrafficSystem : MonoBehaviour
{
	[Serializable]
	public class Lane
	{
		public Vector3 start;

		public Vector3 direction;

		public float length;
	}

	[Serializable]
	public class Vehicle
	{
		public Transform transform;

		public int lane;

		public float offset;

		public float speed;

		public float bobAmplitude;

		public float bobPhase;
	}

	public sealed class StopLine
	{
		public float s;

		public float boxStart;

		public float boxEnd;

		public int signal;

		public int turnLane = -1;

		public float turnStartS;

		public float turnEndS;

		public float arcLen;

		public Vector3 p0;

		public Vector3 p1;

		public Vector3 p2;
	}

	public sealed class RoadLane
	{
		public Vector3 start;

		public Vector3 dir;

		public Vector3 right;

		public float length;

		public int axis;

		public bool outer;

		public int sibling = -1;

		public readonly List<StopLine> stops = new List<StopLine>();

		public readonly List<GroundCar> cars = new List<GroundCar>();

		public Vector3 Point(float s)
		{
			return start + dir * s;
		}
	}

	public sealed class GroundCar
	{
		public int index;

		public CityVehicle vehicle;

		public int lane;

		public int homeLane;

		public int loops;

		public float s;

		public float v;

		public float homeS;

		public float vPref;

		public float accel;

		public float decel;

		public float halfLen;

		public float halfWidth;

		public float acc;

		public bool inTraffic = true;

		public int turnFrom = -1;

		public float turnEndS;

		public float turnLen;

		public Vector3 tp0;

		public Vector3 tp1;

		public Vector3 tp2;

		public int shiftFrom = -1;

		public float shift;

		public int planLane = -1;

		public int planStop = -1;

		public bool planTurn;

		public float blocked;

		public float honkAt;

		public bool blockedByObstacle;

		public Vector3 pos;

		public Vector3 fwd;

		public Vector3 shownPos;

		public Vector3 shownFwd;
	}

	private struct Obstacle
	{
		public Vector3 pos;

		public Vector3 fwd;

		public Vector3 right;

		public Vector3 vel;

		public float halfLen;

		public float halfWid;

		public bool person;
	}

	public struct NetCar
	{
		public ushort lane;

		public float s;

		public float v;

		public byte flags;

		public ushort aux;

		public byte auxT;
	}

	public float speedMultiplier = 1f;

	public List<Lane> lanes = new List<Lane>();

	public List<Vehicle> vehicles = new List<Vehicle>();

	public readonly List<RoadLane> roadLanes = new List<RoadLane>();

	public readonly List<GroundCar> cars = new List<GroundCar>();

	public CityTrafficSignals signals;

	[Header("Ground traffic")]
	[Tooltip("Cars only look out for people and parked cars within this distance of a player (the rest of the city just flows).")]
	public float awarenessRange = 220f;

	public float hitDamageMin = 5f;

	public float hitDamageMax = 22f;

	private const float S0 = 2.2f;

	private const float Headway = 1.15f;

	private const float TurnSpeed = 5.2f;

	private readonly List<Vector3> _people = new List<Vector3>();

	private readonly List<Obstacle> _obstacles = new List<Obstacle>();

	private readonly List<GroundCar> _turning = new List<GroundCar>();

	private float _hitCooldown;

	private static AudioClip _hornClip;

	private float _recycleTimer;

	private const float FarCarDistance = 240f;

	private const float CollideOff = 260f;

	private const float CollideOn = 230f;

	public static bool CullDistantColliders = true;

	private const int FarCarEvery = 3;

	public static CityTrafficSystem Instance { get; private set; }

	public static event Action<Vector3, float> PlayerRunOver;

	public int AddLane(Vector3 start, Vector3 end)
	{
		Vector3 vector = end - start;
		lanes.Add(new Lane
		{
			start = start,
			direction = vector.normalized,
			length = vector.magnitude
		});
		return lanes.Count - 1;
	}

	public void AddVehicle(Transform t, int lane, float offset, float speed, float bobAmplitude = 0f)
	{
		Vehicle vehicle = new Vehicle
		{
			transform = t,
			lane = lane,
			offset = offset,
			speed = speed,
			bobAmplitude = bobAmplitude,
			bobPhase = UnityEngine.Random.value * 10f
		};
		vehicles.Add(vehicle);
		Place(vehicle, 0f);
	}

	private void Place(Vehicle v, float time)
	{
		if (!(v.transform == null) && v.lane >= 0 && v.lane < lanes.Count)
		{
			Lane lane = lanes[v.lane];
			v.offset = Mathf.Repeat(v.offset, lane.length);
			Vector3 position = lane.start + lane.direction * v.offset;
			if (v.bobAmplitude > 0f)
			{
				position.y += Mathf.Sin(time * 1.3f + v.bobPhase) * v.bobAmplitude;
			}
			v.transform.SetPositionAndRotation(position, Quaternion.LookRotation(lane.direction, Vector3.up));
		}
	}

	public int AddRoadLane(Vector3 start, Vector3 end, int axis, bool outer)
	{
		Vector3 vector = end - start;
		RoadLane roadLane = new RoadLane
		{
			start = start,
			dir = vector.normalized,
			length = vector.magnitude,
			axis = axis,
			outer = outer
		};
		roadLane.right = Vector3.Cross(Vector3.up, roadLane.dir);
		roadLanes.Add(roadLane);
		return roadLanes.Count - 1;
	}

	public void AddStop(int lane, float boxStart, float boxEnd, int signal, float stopBack = 4.6f)
	{
		RoadLane roadLane = roadLanes[lane];
		roadLane.stops.Add(new StopLine
		{
			s = boxStart - stopBack,
			boxStart = boxStart,
			boxEnd = boxEnd,
			signal = signal
		});
		roadLane.stops.Sort((StopLine a, StopLine b) => a.s.CompareTo(b.s));
	}

	public void FinishLanes()
	{
		for (int i = 0; i < roadLanes.Count; i++)
		{
			RoadLane roadLane = roadLanes[i];
			for (int j = 0; j < roadLanes.Count; j++)
			{
				if (i == j)
				{
					continue;
				}
				RoadLane roadLane2 = roadLanes[j];
				if (!(Vector3.Dot(roadLane.dir, roadLane2.dir) < 0.99f))
				{
					float f = Vector3.Dot(roadLane2.start - roadLane.start, roadLane.right);
					if (Mathf.Abs(f) > 0.8f && Mathf.Abs(f) < 5f)
					{
						roadLane.sibling = j;
						break;
					}
				}
			}
		}
		for (int k = 0; k < roadLanes.Count; k++)
		{
			RoadLane roadLane3 = roadLanes[k];
			if (!roadLane3.outer)
			{
				continue;
			}
			foreach (StopLine stop in roadLane3.stops)
			{
				for (int l = 0; l < roadLanes.Count; l++)
				{
					RoadLane roadLane4 = roadLanes[l];
					if (roadLane4.outer && !(Vector3.Dot(roadLane4.dir, roadLane3.right) < 0.99f) && LineCross(roadLane3.start, roadLane3.dir, roadLane4.start, roadLane4.dir, out var sa, out var sb) && !(sa < stop.boxStart - 0.5f) && !(sa > stop.boxEnd + 0.5f) && !(sb < 8f) && !(sb > roadLane4.length - 20f))
					{
						Vector3 vector = (stop.p1 = roadLane3.Point(sa));
						stop.p0 = vector - roadLane3.dir * 5.5f;
						stop.p2 = vector + roadLane4.dir * 5.5f;
						stop.turnLane = l;
						stop.turnStartS = sa - 5.5f;
						stop.turnEndS = sb + 5.5f;
						float num = 0f;
						Vector3 a = stop.p0;
						for (int m = 1; m <= 16; m++)
						{
							Vector3 vector2 = Bezier(stop.p0, stop.p1, stop.p2, (float)m / 16f);
							num += Vector3.Distance(a, vector2);
							a = vector2;
						}
						stop.arcLen = num;
						break;
					}
				}
			}
		}
	}

	private static bool LineCross(Vector3 a, Vector3 da, Vector3 b, Vector3 db, out float sa, out float sb)
	{
		float num = da.x * db.z - da.z * db.x;
		sa = (sb = 0f);
		if (Mathf.Abs(num) < 0.0001f)
		{
			return false;
		}
		Vector3 vector = b - a;
		sa = (vector.x * db.z - vector.z * db.x) / num;
		sb = (vector.x * da.z - vector.z * da.x) / num;
		return true;
	}

	private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
	{
		float num = 1f - t;
		return num * num * a + 2f * num * t * b + t * t * c;
	}

	private static Vector3 BezierTangent(Vector3 a, Vector3 b, Vector3 c, float t)
	{
		return 2f * (1f - t) * (b - a) + 2f * t * (c - b);
	}

	public GroundCar AddCar(CityVehicle v, int lane, float s, float vPref, float accel)
	{
		GroundCar groundCar = new GroundCar
		{
			index = cars.Count,
			vehicle = v,
			lane = lane,
			homeLane = lane,
			s = s,
			homeS = s,
			v = vPref * 0.8f,
			vPref = vPref,
			accel = accel,
			decel = 3f,
			halfLen = v.Model.HalfLength,
			halfWidth = v.Model.HalfWidth
		};
		v.NetIndex = groundCar.index;
		v.TrafficCar = groundCar;
		v.Velocity = roadLanes[lane].dir * groundCar.v;
		cars.Add(groundCar);
		roadLanes[lane].cars.Add(groundCar);
		groundCar.shownPos = new Vector3(float.NaN, 0f, 0f);
		PlaceCar(groundCar, 0f);
		return groundCar;
	}

	public void Detach(CityVehicle v)
	{
		GroundCar groundCar = ((v != null) ? v.TrafficCar : null);
		if (groundCar != null && groundCar.inTraffic)
		{
			roadLanes[groundCar.lane].cars.Remove(groundCar);
			groundCar.inTraffic = false;
			groundCar.turnFrom = -1;
			groundCar.shiftFrom = -1;
			v.Velocity = groundCar.fwd * groundCar.v;
		}
	}

	public void Attach(CityVehicle v, int lane, float s)
	{
		GroundCar groundCar = ((v != null) ? v.TrafficCar : null);
		if (groundCar != null && lane >= 0 && lane < roadLanes.Count)
		{
			if (groundCar.inTraffic)
			{
				roadLanes[groundCar.lane].cars.Remove(groundCar);
			}
			groundCar.lane = lane;
			groundCar.s = Mathf.Repeat(s, roadLanes[lane].length);
			groundCar.v = 0f;
			groundCar.turnFrom = -1;
			groundCar.shiftFrom = -1;
			groundCar.planStop = -1;
			groundCar.blocked = 0f;
			groundCar.inTraffic = true;
			roadLanes[lane].cars.Add(groundCar);
			v.EnterTraffic();
			groundCar.shownPos = new Vector3(float.NaN, 0f, 0f);
			PlaceCar(groundCar, 0f);
		}
	}

	public bool FindHiddenSpot(List<Vector3> people, float minDistance, out int lane, out float s)
	{
		lane = -1;
		s = 0f;
		if (roadLanes.Count == 0)
		{
			return false;
		}
		for (int i = 0; i < 40; i++)
		{
			int num = UnityEngine.Random.Range(0, roadLanes.Count);
			RoadLane roadLane = roadLanes[num];
			float num2 = UnityEngine.Random.Range(0f, roadLane.length);
			Vector3 vector = roadLane.Point(num2);
			bool flag = true;
			foreach (Vector3 person in people)
			{
				if ((person - vector).sqrMagnitude < minDistance * minDistance)
				{
					flag = false;
					break;
				}
			}
			if (!flag)
			{
				continue;
			}
			foreach (GroundCar car in roadLane.cars)
			{
				if (Mathf.Abs(car.s - num2) < 12f)
				{
					flag = false;
					break;
				}
			}
			if (flag)
			{
				lane = num;
				s = num2;
				return true;
			}
		}
		return false;
	}

	private void OnEnable()
	{
		Instance = this;
	}

	private void OnDisable()
	{
		if (Instance == this)
		{
			Instance = null;
		}
	}

	private void Update()
	{
		float num = Mathf.Min(Time.deltaTime, 0.1f);
		if (Instance == this)
		{
			CityNet.Clock += num;
		}
		float num2 = num * speedMultiplier;
		float time = Time.time;
		for (int i = 0; i < vehicles.Count; i++)
		{
			Vehicle vehicle = vehicles[i];
			vehicle.offset += vehicle.speed * num2;
			Place(vehicle, time);
		}
		if (cars.Count != 0)
		{
			int num3 = Mathf.Clamp(Mathf.CeilToInt(num / 0.034f), 1, 3);
			GatherObstacles();
			for (int j = 0; j < num3; j++)
			{
				Step(num / (float)num3);
			}
			Present(num);
			CheckHits();
			Recycle(num);
		}
	}

	private void Recycle(float dt)
	{
		if (!CityNet.Authority || (_recycleTimer -= dt) > 0f)
		{
			return;
		}
		_recycleTimer = 2f;
		foreach (GroundCar car in cars)
		{
			CityVehicle vehicle = car.vehicle;
			if (!car.inTraffic && !(vehicle == null) && !vehicle.Driven && !vehicle.HasPassengers && !vehicle.RequestPending && (vehicle.transform.position.y < -40f || (!(vehicle.IdleTime < 30f) && !NearPeople(vehicle.transform.position, 260f))) && FindHiddenSpot(_people, 260f, out var lane, out var s))
			{
				CityVehicles.ReturnToTraffic(vehicle, lane, s);
				CityNet.VehicleRecycled?.Invoke(vehicle, lane, s);
			}
		}
	}

	private void GatherObstacles()
	{
		CityNet.PeoplePositions(_people);
		_obstacles.Clear();
		CityVehicle localVehicle = CityPlayerDriver.LocalVehicle;
		CityPlayerController active = CityPlayerController.Active;
		foreach (Vector3 person in _people)
		{
			if (!(localVehicle != null) || !(active != null) || !((person - active.transform.position).sqrMagnitude < 0.01f))
			{
				_obstacles.Add(new Obstacle
				{
					pos = person,
					person = true,
					halfLen = 0.45f,
					halfWid = 0.45f
				});
			}
		}
		foreach (CityVehicle item in CityVehicle.All)
		{
			if (!(item == null) && item.State != CityVehicle.Mode.Traffic && item.Model != null)
			{
				Transform transform = item.transform;
				_obstacles.Add(new Obstacle
				{
					pos = transform.position,
					fwd = transform.forward,
					right = transform.right,
					vel = item.Velocity,
					halfLen = item.Model.HalfLength,
					halfWid = item.Model.HalfWidth
				});
			}
		}
	}

	private bool NearPeople(Vector3 p, float range)
	{
		float num = range * range;
		foreach (Vector3 person in _people)
		{
			if ((person - p).sqrMagnitude < num)
			{
				return true;
			}
		}
		return false;
	}

	private void Step(float dt)
	{
		foreach (RoadLane roadLane2 in roadLanes)
		{
			List<GroundCar> list = roadLane2.cars;
			for (int i = 1; i < list.Count; i++)
			{
				GroundCar groundCar = list[i];
				int num = i - 1;
				while (num >= 0 && list[num].s > groundCar.s)
				{
					list[num + 1] = list[num];
					num--;
				}
				list[num + 1] = groundCar;
			}
		}
		_turning.Clear();
		foreach (GroundCar car in cars)
		{
			if (car.inTraffic && car.turnFrom >= 0)
			{
				_turning.Add(car);
			}
		}
		foreach (RoadLane roadLane3 in roadLanes)
		{
			int count = roadLane3.cars.Count;
			for (int j = 0; j < count; j++)
			{
				GroundCar groundCar2 = roadLane3.cars[j];
				GroundCar groundCar3 = null;
				float leaderS = 0f;
				if (j + 1 < count)
				{
					groundCar3 = roadLane3.cars[j + 1];
					leaderS = groundCar3.s;
				}
				else if (count > 1)
				{
					groundCar3 = roadLane3.cars[0];
					leaderS = groundCar3.s + roadLane3.length;
				}
				groundCar2.acc = Accel(groundCar2, roadLane3, groundCar3, leaderS);
			}
		}
		for (int k = 0; k < cars.Count; k++)
		{
			GroundCar groundCar4 = cars[k];
			if (!groundCar4.inTraffic)
			{
				continue;
			}
			groundCar4.v = Mathf.Max(0f, groundCar4.v + groundCar4.acc * dt);
			groundCar4.s += groundCar4.v * dt;
			RoadLane roadLane = roadLanes[groundCar4.lane];
			if (groundCar4.v < 0.3f && groundCar4.blockedByObstacle)
			{
				groundCar4.blocked += dt;
			}
			else if (groundCar4.v > 2f)
			{
				groundCar4.blocked = 0f;
			}
			if (groundCar4.shiftFrom >= 0)
			{
				groundCar4.shift -= dt / 2.6f;
				if (groundCar4.shift <= 0f)
				{
					groundCar4.shift = 0f;
					groundCar4.shiftFrom = -1;
				}
			}
			if (groundCar4.turnFrom >= 0 && groundCar4.s >= groundCar4.turnEndS)
			{
				groundCar4.turnFrom = -1;
			}
			if (groundCar4.planTurn && groundCar4.planLane == groundCar4.lane && groundCar4.planStop >= 0 && groundCar4.planStop < roadLane.stops.Count && groundCar4.turnFrom < 0)
			{
				StopLine stopLine = roadLane.stops[groundCar4.planStop];
				if (groundCar4.s >= stopLine.turnStartS && stopLine.turnLane >= 0)
				{
					float num2 = groundCar4.s - stopLine.turnStartS;
					roadLane.cars.Remove(groundCar4);
					groundCar4.turnFrom = groundCar4.lane;
					groundCar4.lane = stopLine.turnLane;
					groundCar4.tp0 = stopLine.p0;
					groundCar4.tp1 = stopLine.p1;
					groundCar4.tp2 = stopLine.p2;
					groundCar4.turnLen = stopLine.arcLen;
					groundCar4.turnEndS = stopLine.turnEndS;
					groundCar4.s = stopLine.turnEndS - stopLine.arcLen + num2;
					groundCar4.shiftFrom = -1;
					groundCar4.planTurn = false;
					groundCar4.planStop = -1;
					roadLanes[groundCar4.lane].cars.Add(groundCar4);
					roadLane = roadLanes[groundCar4.lane];
				}
			}
			if (groundCar4.blocked > 2.6f && groundCar4.turnFrom < 0 && groundCar4.shiftFrom < 0 && roadLane.sibling >= 0 && SiblingClear(groundCar4, roadLanes[roadLane.sibling]))
			{
				roadLane.cars.Remove(groundCar4);
				groundCar4.shiftFrom = groundCar4.lane;
				groundCar4.shift = 1f;
				groundCar4.lane = roadLane.sibling;
				groundCar4.blocked = 0f;
				groundCar4.planStop = -1;
				roadLanes[groundCar4.lane].cars.Add(groundCar4);
				roadLane = roadLanes[groundCar4.lane];
			}
			if (groundCar4.turnFrom < 0 && groundCar4.s >= roadLane.length)
			{
				groundCar4.s -= roadLane.length;
				groundCar4.loops++;
				groundCar4.planStop = -1;
			}
		}
	}

	private bool SiblingClear(GroundCar c, RoadLane other)
	{
		foreach (GroundCar car in other.cars)
		{
			float num = car.s - c.s;
			if (num > other.length * 0.5f)
			{
				num -= other.length;
			}
			else if (num < (0f - other.length) * 0.5f)
			{
				num += other.length;
			}
			if (num > -14f && num < 10f)
			{
				return false;
			}
		}
		Vector3 vector = other.Point(c.s);
		foreach (Obstacle obstacle in _obstacles)
		{
			Vector3 lhs = obstacle.pos - vector;
			if (Mathf.Abs(Vector3.Dot(lhs, other.dir)) < 9f && Mathf.Abs(Vector3.Dot(lhs, other.right)) < 2.2f)
			{
				return false;
			}
		}
		return true;
	}

	private float Follow(GroundCar c, float gap, float vLead, float vDesired)
	{
		float v = c.v;
		float num = v - vLead;
		float num2 = 2.2f + Mathf.Max(0f, v * 1.15f + v * num / (2f * Mathf.Sqrt(c.accel * c.decel)));
		gap = Mathf.Max(gap, 0.05f);
		float num3 = num2 / gap;
		return c.accel * (1f - Mathf.Pow(v / Mathf.Max(0.5f, vDesired), 4f) - num3 * num3);
	}

	private float Accel(GroundCar c, RoadLane L, GroundCar leader, float leaderS)
	{
		float num = c.s + c.halfLen;
		bool flag = c.planTurn && c.planLane == c.lane && c.planStop >= 0 && c.planStop < L.stops.Count && c.s < L.stops[c.planStop].turnStartS && num > L.stops[c.planStop].s - 0.3f;
		float num2 = (((c.turnFrom >= 0 && c.s < c.turnEndS) || flag) ? 5.2f : c.vPref);
		float num3 = c.accel * (1f - Mathf.Pow(c.v / num2, 4f));
		if (leader != null)
		{
			float gap = leaderS - leader.halfLen - num;
			num3 = Mathf.Min(num3, Follow(c, gap, leader.v, num2));
		}
		for (int i = 0; i < _turning.Count; i++)
		{
			GroundCar groundCar = _turning[i];
			if (groundCar != c && roadLanes[groundCar.turnFrom] == L)
			{
				Vector3 lhs = groundCar.pos - L.start;
				float num4 = Vector3.Dot(lhs, L.dir);
				if (!(num4 <= c.s) && !(Mathf.Abs(Vector3.Dot(lhs, L.right)) > 2.6f))
				{
					num3 = Mathf.Min(num3, Follow(c, num4 - groundCar.halfLen - num, Mathf.Max(0f, Vector3.Dot(groundCar.fwd, L.dir)) * groundCar.v, num2));
				}
			}
		}
		int num5 = -1;
		for (int j = 0; j < L.stops.Count; j++)
		{
			if (L.stops[j].s > num - 0.3f)
			{
				num5 = j;
				break;
			}
		}
		if (num5 >= 0)
		{
			StopLine stopLine = L.stops[num5];
			float num6 = stopLine.s - num;
			if (!flag && (c.planLane != c.lane || c.planStop != num5))
			{
				c.planLane = c.lane;
				c.planStop = num5;
				c.planTurn = L.outer && stopLine.turnLane >= 0 && Hash01(c.index, c.lane, num5, c.loops) < 0.24f;
			}
			if (num6 < 80f)
			{
				CityTrafficSignals.Light light = ((signals != null) ? signals.State(stopLine.signal, L.axis) : CityTrafficSignals.Light.Green);
				bool flag2 = false;
				switch (light)
				{
				case CityTrafficSignals.Light.Red:
					flag2 = true;
					break;
				case CityTrafficSignals.Light.Yellow:
					flag2 = num6 > c.v * c.v / 8.4f - 0.5f;
					break;
				default:
					if (leader != null)
					{
						float num7 = leaderS - leader.halfLen;
						if (num7 > stopLine.s && num7 < stopLine.boxEnd + c.halfLen * 2f + 1.5f && leader.v < 2.5f && num6 > 0.3f && num6 < 30f)
						{
							flag2 = true;
						}
					}
					break;
				}
				if (!flag2 && c.planTurn && c.planStop == num5 && c.planLane == c.lane)
				{
					if (num6 < 30f)
					{
						num3 = Mathf.Min(num3, c.accel * (1f - Mathf.Pow(c.v / 5.2f, 4f)));
					}
					if (num6 < 12f && !TurnClear(stopLine))
					{
						c.planTurn = false;
					}
				}
				if (flag2)
				{
					num3 = Mathf.Min(num3, Follow(c, num6 + 2.2f - 0.6f, 0f, num2));
				}
			}
		}
		c.blockedByObstacle = false;
		if (_obstacles.Count > 0 && NearPeople(c.pos, awarenessRange))
		{
			num3 = Mathf.Min(num3, ObstacleAccel(c, num2, num3));
		}
		return Mathf.Clamp(num3, -9f, c.accel);
	}

	private bool TurnClear(StopLine st)
	{
		RoadLane roadLane = roadLanes[st.turnLane];
		float num = st.turnEndS - st.arcLen - 3f;
		float num2 = st.turnEndS + 9f;
		foreach (GroundCar car in roadLane.cars)
		{
			if (car.s - car.halfLen < num2 && car.s + car.halfLen > num)
			{
				return false;
			}
		}
		return true;
	}

	private float ObstacleAccel(GroundCar c, float vDesired, float a)
	{
		Vector3 fwd = c.fwd;
		if (fwd.sqrMagnitude < 0.5f)
		{
			return a;
		}
		Vector3 rhs = new Vector3(fwd.z, 0f, 0f - fwd.x);
		foreach (Obstacle obstacle in _obstacles)
		{
			Vector3 lhs = obstacle.pos - c.pos;
			if (Mathf.Abs(lhs.y) > 2.5f)
			{
				continue;
			}
			lhs.y = 0f;
			float num = Vector3.Dot(lhs, fwd);
			if (num < 0f || num > 34f)
			{
				continue;
			}
			float f = Vector3.Dot(lhs, rhs);
			float num2 = (obstacle.person ? obstacle.halfWid : (Mathf.Abs(Vector3.Dot(obstacle.right, rhs)) * obstacle.halfWid + Mathf.Abs(Vector3.Dot(obstacle.fwd, rhs)) * obstacle.halfLen));
			if (Mathf.Abs(f) > c.halfWidth + num2 + 0.35f)
			{
				continue;
			}
			float num3 = (obstacle.person ? obstacle.halfLen : (Mathf.Abs(Vector3.Dot(obstacle.fwd, fwd)) * obstacle.halfLen + Mathf.Abs(Vector3.Dot(obstacle.right, fwd)) * obstacle.halfWid));
			float num4 = num - c.halfLen - num3 - (obstacle.person ? 1.2f : 0.3f);
			float num5 = Mathf.Max(0f, Vector3.Dot(obstacle.vel, fwd));
			a = Mathf.Min(a, Follow(c, num4, num5, vDesired));
			if (num4 < 10f && num5 < 0.5f)
			{
				c.blockedByObstacle = true;
				if (obstacle.person && c.v < 0.5f && Time.time > c.honkAt && c.blocked > 1.5f)
				{
					Honk(c);
				}
			}
		}
		return a;
	}

	private static float Hash01(int a, int b, int c, int d)
	{
		int num = (a * 73856093) ^ (b * 19349663) ^ (c * 83492791) ^ (int)(d * 2654435761u);
		int num2 = (num ^ (num >>> 13)) * 1274126177;
		return (float)(uint)((num2 ^ (num2 >>> 16)) & 0xFFFF) / 65535f;
	}

	private void Honk(GroundCar c)
	{
		c.honkAt = Time.time + UnityEngine.Random.Range(4f, 9f);
		Camera main = Camera.main;
		if (main == null || (main.transform.position - c.pos).sqrMagnitude > 4900f)
		{
			return;
		}
		if (_hornClip == null)
		{
			int num = 8820;
			float[] array = new float[num];
			for (int i = 0; i < num; i++)
			{
				float num2 = (float)i / 22050f;
				float num3 = Mathf.Clamp01(num2 * 40f) * Mathf.Clamp01((float)(num - i) / 661.5f);
				array[i] = Mathf.Clamp((Mathf.Sin(MathF.PI * 760f * num2) + Mathf.Sin(MathF.PI * 952f * num2)) * 0.8f, -0.55f, 0.55f) * num3;
			}
			_hornClip = AudioClip.Create("Traffic Horn", num, 1, 22050, stream: false);
			_hornClip.SetData(array, 0);
		}
		AudioSource.PlayClipAtPoint(_hornClip, c.pos + Vector3.up, 0.6f);
	}

	private float NearestPersonSqr(Vector3 p, Vector3 camPos)
	{
		float num = (p - camPos).sqrMagnitude;
		for (int i = 0; i < _people.Count; i++)
		{
			num = Mathf.Min(num, (p - _people[i]).sqrMagnitude);
		}
		return num;
	}

	private void PlaceCar(GroundCar c, float dt, bool writeTransform = true)
	{
		RoadLane roadLane = roadLanes[c.lane];
		Vector3 vector;
		Vector3 vector2;
		if (c.turnFrom >= 0 && c.s < c.turnEndS)
		{
			float t = Mathf.Clamp01(1f - (c.turnEndS - c.s) / Mathf.Max(0.1f, c.turnLen));
			vector = Bezier(c.tp0, c.tp1, c.tp2, t);
			vector2 = BezierTangent(c.tp0, c.tp1, c.tp2, t).normalized;
		}
		else
		{
			vector = roadLane.Point(Mathf.Repeat(c.s, roadLane.length));
			vector2 = roadLane.dir;
		}
		if (c.shiftFrom >= 0)
		{
			float num = Vector3.Dot(roadLanes[c.shiftFrom].start - roadLane.start, roadLane.right);
			float num2 = c.shift * c.shift * (3f - 2f * c.shift);
			vector += roadLane.right * (num * num2);
			float num3 = 6f * c.shift * (1f - c.shift);
			float num4 = (0f - num) * num3 / 2.6f;
			vector2 = (roadLane.dir * Mathf.Max(c.v, 2f) + roadLane.right * num4).normalized;
		}
		c.pos = vector;
		c.fwd = vector2;
		if (c.vehicle != null)
		{
			c.vehicle.Velocity = vector2 * c.v;
			if (writeTransform && (vector != c.shownPos || vector2 != c.shownFwd))
			{
				c.shownPos = vector;
				c.shownFwd = vector2;
				c.vehicle.transform.SetPositionAndRotation(vector, Quaternion.LookRotation(vector2, Vector3.up));
			}
		}
	}

	private void Present(float dt)
	{
		Camera main = Camera.main;
		Vector3 vector = ((main != null) ? main.transform.position : Vector3.zero);
		int frameCount = Time.frameCount;
		int num = 6;
		for (int i = 0; i < cars.Count; i++)
		{
			GroundCar groundCar = cars[i];
			if (!groundCar.inTraffic)
			{
				continue;
			}
			bool flag = (groundCar.pos - vector).sqrMagnitude > 57600f;
			PlaceCar(groundCar, dt, !flag || (i + frameCount) % 3 == 0);
			CityVehicle vehicle = groundCar.vehicle;
			if (vehicle == null)
			{
				continue;
			}
			if (!CullDistantColliders)
			{
				if (vehicle.DistantTraffic)
				{
					vehicle.SetDistantTraffic(far: false);
				}
			}
			else if (((i + frameCount) & 7) == 0)
			{
				float num2 = NearestPersonSqr(groundCar.pos, vector);
				if (vehicle.DistantTraffic)
				{
					if (num2 < 52900f)
					{
						vehicle.SetDistantTraffic(far: false);
					}
				}
				else if (num2 > 67600f && num > 0)
				{
					num--;
					vehicle.SetDistantTraffic(far: true);
				}
			}
			vehicle.SetBraking(groundCar.acc < -1.2f || groundCar.v < 0.4f);
			if ((groundCar.pos - vector).sqrMagnitude < 8100f)
			{
				float steerDeg = 0f;
				if (groundCar.turnFrom >= 0)
				{
					steerDeg = 24f;
				}
				else if (groundCar.shiftFrom >= 0)
				{
					steerDeg = -6f * Mathf.Sign(Vector3.Dot(roadLanes[groundCar.shiftFrom].start - roadLanes[groundCar.lane].start, roadLanes[groundCar.lane].right));
				}
				vehicle.AnimateWheels(groundCar.v, steerDeg, dt);
			}
		}
	}

	private void CheckHits()
	{
		CityPlayerController active = CityPlayerController.Active;
		if (active == null || CityPlayerDriver.LocalVehicle != null || Time.time < _hitCooldown)
		{
			return;
		}
		PlayerHealth component = active.GetComponent<PlayerHealth>();
		if (component != null && !component.IsAlive)
		{
			return;
		}
		Vector3 position = active.transform.position;
		foreach (GroundCar car in cars)
		{
			if (car.inTraffic && !((car.pos - position).sqrMagnitude > 64f) && TryHit(active, component, position, car.pos, Quaternion.LookRotation(car.fwd, Vector3.up), car.halfLen, car.halfWidth, car.fwd * car.v))
			{
				car.v *= 0.5f;
				return;
			}
		}
		foreach (CityVehicle item in CityVehicle.All)
		{
			if (!(item == null) && item.State != CityVehicle.Mode.Traffic && !item.DrivenLocally && item.Model != null)
			{
				Transform transform = item.transform;
				if (!((transform.position - position).sqrMagnitude > 64f) && TryHit(active, component, position, transform.position, transform.rotation, item.Model.HalfLength, item.Model.HalfWidth, item.Velocity))
				{
					break;
				}
			}
		}
	}

	private bool TryHit(CityPlayerController pc, PlayerHealth health, Vector3 pp, Vector3 carPos, Quaternion carRot, float halfLen, float halfWid, Vector3 vel)
	{
		Vector3 vector = Quaternion.Inverse(carRot) * (pp - carPos);
		if (Mathf.Abs(vector.x) > halfWid + 0.4f || Mathf.Abs(vector.z) > halfLen + 0.4f || vector.y < -0.6f || vector.y > 1.7f)
		{
			return false;
		}
		Vector3 vector2 = vel;
		vector2.y = 0f;
		float magnitude = vector2.magnitude;
		if (magnitude < 2.2f)
		{
			return false;
		}
		Vector3 rhs = pp - carPos;
		rhs.y = 0f;
		if (Vector3.Dot(vector2, rhs) < 0f)
		{
			return false;
		}
		float amount = Mathf.Clamp(3f + magnitude * 1.25f, hitDamageMin, hitDamageMax);
		Vector3 vector3 = carRot * Vector3.right * ((vector.x >= 0f) ? 1f : (-1f));
		Vector3 vector4 = vector2 * 0.7f + vector3 * 3.5f + Vector3.up * (2.5f + magnitude * 0.15f);
		try
		{
			CityTrafficSystem.PlayerRunOver?.Invoke(vector4, magnitude);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		if (health != null)
		{
			health.TakeDamage(amount, pp + Vector3.up, vector2.normalized);
		}
		pc.AddImpulse(vector4);
		_hitCooldown = Time.time + 0.9f;
		return true;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetRunOver()
	{
		CityTrafficSystem.PlayerRunOver = null;
	}

	public bool ReadNet(int index, out NetCar n)
	{
		n = default(NetCar);
		if (index < 0 || index >= cars.Count)
		{
			return false;
		}
		GroundCar groundCar = cars[index];
		if (!groundCar.inTraffic)
		{
			return false;
		}
		n.lane = (ushort)groundCar.lane;
		n.s = groundCar.s;
		n.v = groundCar.v;
		if (groundCar.turnFrom >= 0)
		{
			n.flags |= 1;
			n.aux = (ushort)groundCar.turnFrom;
		}
		else if (groundCar.shiftFrom >= 0)
		{
			n.flags |= 2;
			n.aux = (ushort)groundCar.shiftFrom;
			n.auxT = (byte)Mathf.RoundToInt(groundCar.shift * 255f);
		}
		return true;
	}

	public void ApplyNet(int index, NetCar n, float age)
	{
		if (index < 0 || index >= cars.Count || n.lane >= roadLanes.Count)
		{
			return;
		}
		GroundCar groundCar = cars[index];
		if (!groundCar.inTraffic)
		{
			return;
		}
		RoadLane roadLane = roadLanes[n.lane];
		float num = n.s + n.v * Mathf.Clamp(age, 0f, 0.5f);
		bool flag = (n.flags & 1) != 0;
		bool flag2 = (n.flags & 2) != 0;
		bool flag3 = groundCar.lane == n.lane && groundCar.turnFrom >= 0 == flag && groundCar.shiftFrom >= 0 == flag2;
		if (flag3 && !flag)
		{
			float num2 = num - groundCar.s;
			if (num2 > roadLane.length * 0.5f)
			{
				num2 -= roadLane.length;
			}
			else if (num2 < (0f - roadLane.length) * 0.5f)
			{
				num2 += roadLane.length;
			}
			if (Mathf.Abs(num2) < 7f)
			{
				groundCar.s += num2 * 0.35f;
				groundCar.v = Mathf.Lerp(groundCar.v, n.v, 0.5f);
				if (flag2)
				{
					groundCar.shift = Mathf.Lerp(groundCar.shift, (float)(int)n.auxT / 255f, 0.5f);
				}
				return;
			}
		}
		if (flag3 && flag && Mathf.Abs(num - groundCar.s) < 5f)
		{
			groundCar.s += (num - groundCar.s) * 0.35f;
			groundCar.v = Mathf.Lerp(groundCar.v, n.v, 0.5f);
			return;
		}
		if (groundCar.lane != n.lane)
		{
			roadLanes[groundCar.lane].cars.Remove(groundCar);
			roadLane.cars.Add(groundCar);
		}
		groundCar.lane = n.lane;
		groundCar.s = num;
		groundCar.v = n.v;
		groundCar.turnFrom = -1;
		groundCar.shiftFrom = -1;
		groundCar.planStop = -1;
		if (flag && n.aux < roadLanes.Count)
		{
			foreach (StopLine stop in roadLanes[n.aux].stops)
			{
				if (stop.turnLane == n.lane && num <= stop.turnEndS + 0.5f && num >= stop.turnEndS - stop.arcLen - 1f)
				{
					groundCar.turnFrom = n.aux;
					groundCar.tp0 = stop.p0;
					groundCar.tp1 = stop.p1;
					groundCar.tp2 = stop.p2;
					groundCar.turnLen = stop.arcLen;
					groundCar.turnEndS = stop.turnEndS;
					break;
				}
			}
		}
		else if (flag2 && n.aux < roadLanes.Count)
		{
			groundCar.shiftFrom = n.aux;
			groundCar.shift = (float)(int)n.auxT / 255f;
		}
		groundCar.shownPos = new Vector3(float.NaN, 0f, 0f);
		PlaceCar(groundCar, 0f);
	}
}
