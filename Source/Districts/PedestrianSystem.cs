using System;
using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Districts;

public class PedestrianSystem : MonoBehaviour
{
	private enum Act
	{
		Walk,
		Wait,
		Cross,
		Flee
	}

	private sealed class Ped : IDamageable
	{
		public PedestrianSystem sys;

		public GameObject go;

		public Transform t;

		public BountyRig rig;

		public ZoneId zone;

		public Vector2Int block;

		public int corner;

		public int dir;

		public float inset;

		public float speed;

		public float pace;

		public float side;

		public float sideGoal;

		public Act act;

		public float timer;

		public Vector3 crossTo;

		public Vector2Int crossBlock;

		public int crossCorner;

		public int crossSignal;

		public int crossAxis;

		public float health;

		public bool dead;

		public bool IsAlive
		{
			get
			{
				if (go != null)
				{
					return !dead;
				}
				return false;
			}
		}

		public void TakeDamage(float amount, Vector3 point, Vector3 direction)
		{
			sys.Damage(this, amount, point, direction);
		}
	}

	public float spawnRadius = 85f;

	public float despawnRadius = 115f;

	public float minSpawnDistance = 22f;

	public float walkSpeed = 1.35f;

	public float crossSpeed = 1.8f;

	public float runSpeed = 4.6f;

	public float pedestrianHealth = 60f;

	public float runOverSpeed = 2.5f;

	private readonly List<Ped> _peds = new List<Ped>();

	private readonly Dictionary<Vector2Int, int> _signalAt = new Dictionary<Vector2Int, int>();

	private CityTrafficSignals _signals;

	private System.Random _rng = new System.Random(1234);

	private HeldItemController _watched;

	private float _nextSpawn;

	private float _nextAvoid;

	private float _layoutStamp = -1f;

	private Transform _root;

	private static readonly Dictionary<ZoneId, int> Density = new Dictionary<ZoneId, int>
	{
		{
			ZoneId.Downtown,
			30
		},
		{
			ZoneId.Rich,
			26
		},
		{
			ZoneId.Slums,
			22
		},
		{
			ZoneId.Subs,
			14
		}
	};

	public static PedestrianSystem Instance { get; private set; }

	public static event Action<Vector3, bool> Killed;

	internal static void RaiseKilled(Vector3 at, bool byCar)
	{
		try
		{
			PedestrianSystem.Killed?.Invoke(at, byCar);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	private void Awake()
	{
		Instance = this;
	}

	private void OnDestroy()
	{
		if (Instance == this)
		{
			Instance = null;
		}
		if (_watched != null)
		{
			_watched.Fired -= OnLocalFired;
		}
		Clear();
	}

	private void OnEnable()
	{
		CityZones.LayoutChanged += Clear;
	}

	private void OnDisable()
	{
		CityZones.LayoutChanged -= Clear;
	}

	private void Clear()
	{
		foreach (Ped ped in _peds)
		{
			if (ped.go != null)
			{
				UnityEngine.Object.Destroy(ped.go);
			}
		}
		_peds.Clear();
		Corpse[] array = Corpse.All.ToArray();
		foreach (Corpse corpse in array)
		{
			if (corpse != null)
			{
				UnityEngine.Object.Destroy(corpse.gameObject);
			}
		}
		_signalAt.Clear();
		_signals = null;
	}

	public static void Alarm(Vector3 at, float radius = 35f)
	{
		PedestrianSystem instance = Instance;
		if (instance == null)
		{
			return;
		}
		float num = radius * radius;
		foreach (Ped ped in instance._peds)
		{
			if (ped.go != null && !ped.dead && (ped.t.position - at).sqrMagnitude < num)
			{
				instance.Flee(ped, at);
			}
		}
	}

	private void OnLocalFired()
	{
		GameObject player = CityPlayerSpawner.Player;
		if (player != null)
		{
			Alarm(player.transform.position, 40f);
		}
	}

	private void Flee(Ped p, Vector3 from)
	{
		if (p.act == Act.Cross)
		{
			p.timer = 8f;
			p.speed = runSpeed;
			return;
		}
		p.act = Act.Flee;
		p.timer = UnityEngine.Random.Range(6f, 10f);
		Vector3 vector = CornerPoint(p.block, p.corner, p.inset);
		Vector3 vector2 = CornerPoint(p.block, (p.corner + 2) % 4, p.inset);
		if ((vector - from).sqrMagnitude < (vector2 - from).sqrMagnitude)
		{
			p.dir = -p.dir;
			p.corner = Mod4(p.corner + p.dir);
		}
		p.speed = runSpeed;
	}

	private void Damage(Ped p, float amount, Vector3 point, Vector3 dir)
	{
		if (p.go == null || p.dead)
		{
			return;
		}
		if (point.y - p.t.position.y > 1.42f * p.rig.transform.lossyScale.y)
		{
			amount *= 3f;
		}
		p.health -= Mathf.Max(0f, amount);
		BloodFX.Spray(point, dir, Mathf.Clamp01(amount / 45f));
		Bleeder.For(p.go, p.rig)?.AddWound(point, dir, Mathf.Clamp(amount / 40f, 0.3f, 1f));
		if (p.health > 0f)
		{
			p.rig.Hit();
			if (p.act == Act.Wait || p.act == Act.Walk)
			{
				p.act = Act.Walk;
				p.speed = p.pace;
			}
			Flee(p, point - dir * 6f);
			Alarm(point, 40f);
		}
		else
		{
			Vector3 vector = ((dir.sqrMagnitude > 0.0001f) ? dir.normalized : (-p.t.forward));
			Kill(p, vector * Mathf.Clamp(1.2f + amount * 0.04f, 1.2f, 6f) + Vector3.up * 0.4f, point, byCar: false);
		}
	}

	private List<Rigidbody> Kill(Ped p, Vector3 velocity, Vector3 point, bool byCar)
	{
		if (p.go == null || p.dead)
		{
			return null;
		}
		p.dead = true;
		p.health = 0f;
		_peds.Remove(p);
		GameObject go = p.go;
		go.name = "Dead Pedestrian";
		CapsuleCollider component = go.GetComponent<CapsuleCollider>();
		if (component != null)
		{
			component.enabled = false;
			UnityEngine.Object.Destroy(component);
		}
		Rigidbody component2 = go.GetComponent<Rigidbody>();
		if (component2 != null)
		{
			UnityEngine.Object.Destroy(component2);
		}
		List<Rigidbody> list = null;
		try
		{
			list = HumanRagdoll.Make(p.rig, velocity);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		if (list == null)
		{
			p.rig.Die();
		}
		Corpse corpse = go.AddComponent<Corpse>();
		corpse.bodies = list;
		corpse.hips = ((p.rig.Hips != null) ? p.rig.Hips : go.transform);
		Bleeder bleeder = Bleeder.For(go, p.rig);
		if (bleeder != null)
		{
			if (byCar)
			{
				bleeder.AddCarWounds();
			}
			bleeder.Die(corpse);
		}
		Alarm(point, 45f);
		try
		{
			PedestrianSystem.Killed?.Invoke(point, byCar);
		}
		catch (Exception exception2)
		{
			Debug.LogException(exception2);
		}
		return list;
	}

	private void CheckVehicles(float dt)
	{
		if (_peds.Count == 0)
		{
			return;
		}
		List<CityVehicle> all = CityVehicle.All;
		for (int i = 0; i < all.Count; i++)
		{
			CityVehicle cityVehicle = all[i];
			if (cityVehicle == null || cityVehicle.Model == null || cityVehicle.State == CityVehicle.Mode.Traffic)
			{
				continue;
			}
			Vector3 velocity = cityVehicle.Velocity;
			velocity.y = 0f;
			float magnitude = velocity.magnitude;
			if (magnitude < 0.8f)
			{
				continue;
			}
			Transform transform = cityVehicle.transform;
			Vector3 position = transform.position;
			float num = cityVehicle.Model.HalfWidth + 0.32f;
			float num2 = cityVehicle.Model.HalfLength + 0.32f;
			float num3 = magnitude * Mathf.Max(dt, 0.016f) * 1.6f;
			float num4 = num2 + num3 + 1f;
			Quaternion quaternion = Quaternion.Inverse(transform.rotation);
			Vector3 vector = quaternion * velocity;
			for (int num5 = _peds.Count - 1; num5 >= 0; num5--)
			{
				if (num5 < _peds.Count)
				{
					Ped ped = _peds[num5];
					if (!(ped.go == null) && !ped.dead)
					{
						Vector3 vector2 = ped.t.position - position;
						if (!(vector2.x * vector2.x + vector2.z * vector2.z > num4 * num4))
						{
							Vector3 vector3 = quaternion * vector2;
							if (!(vector3.y < -1.4f) && !(vector3.y > 2.2f) && !(Mathf.Abs(vector3.x) > num))
							{
								float num6 = num2 + ((vector.z > 0f) ? num3 : 0f);
								float num7 = 0f - num2 - ((vector.z < 0f) ? num3 : 0f);
								if (!(vector3.z > num6) && !(vector3.z < num7))
								{
									if (magnitude < runOverSpeed)
									{
										float num8 = ((vector3.x >= 0f) ? 1f : (-1f));
										Vector3 vector4 = transform.TransformPoint(new Vector3(num8 * (num + 0.25f), vector3.y, vector3.z));
										vector4.y = Ground(vector4);
										ped.t.position = vector4;
										if (ped.act != Act.Cross)
										{
											Flee(ped, position);
										}
									}
									else
									{
										RunOver(ped, cityVehicle, velocity, magnitude);
									}
								}
							}
						}
					}
				}
			}
		}
	}

	private void RunOver(Ped p, CityVehicle v, Vector3 vel, float sp)
	{
		Transform transform = v.transform;
		Vector3 vector = p.t.position + Vector3.up * 0.9f;
		float num = Mathf.Clamp(1.4f + sp * 0.3f, 1.6f, 9f);
		Vector3 vector2 = transform.right * (UnityEngine.Random.Range(-1f, 1f) * sp * 0.12f);
		Vector3 velocity = vel * UnityEngine.Random.Range(1.05f, 1.25f) + Vector3.up * num + vector2;
		BountyRig rig = p.rig;
		if (v.State == CityVehicle.Mode.Local)
		{
			CarDamage.Of(v).Hit(1.5f + sp * 0.12f, vector);
		}
		List<Rigidbody> list = Kill(p, velocity, vector, byCar: true);
		if (list != null && list.Count > 0)
		{
			foreach (Rigidbody item in list)
			{
				Transform transform2 = item.transform;
				if (transform2 == rig.LShin || transform2 == rig.RShin)
				{
					item.linearVelocity += vel * 0.45f;
				}
				else if (transform2 == rig.LThigh || transform2 == rig.RThigh)
				{
					item.linearVelocity += vel * 0.25f;
				}
				else if (transform2 == rig.Head)
				{
					item.linearVelocity -= vel * 0.1f;
				}
			}
			list[0].angularVelocity = transform.right * (sp * 0.7f) * ((Vector3.Dot(vel, transform.forward) >= 0f) ? 1f : (-1f)) + UnityEngine.Random.insideUnitSphere * 2f;
			HumanRagdoll.Ignore(list, v.Colliders);
		}
		BloodFX.Impact(vector, vel, Mathf.Clamp01(sp / 16f));
		BloodFX.Thud(vector, Mathf.Clamp01(sp / 20f));
		if (v.Body != null && !v.Body.isKinematic)
		{
			v.Body.linearVelocity *= Mathf.Lerp(0.9f, 0.97f, Mathf.Clamp01(sp / 25f));
		}
	}

	private static int Mod4(int k)
	{
		return (k % 4 + 4) % 4;
	}

	private static Vector3 CornerPoint(Vector2Int b, int k, float inset)
	{
		Rect rect = CityZones.BlockRect(b);
		float x = ((k == 1 || k == 2) ? (rect.xMax - inset) : (rect.xMin + inset));
		float z = ((k >= 2) ? (rect.yMax - inset) : (rect.yMin + inset));
		return new Vector3(x, 0.2f, z);
	}

	private static int CornerOf(int sx, int sz)
	{
		if (sx >= 0)
		{
			if (sz >= 0)
			{
				return 2;
			}
			return 1;
		}
		if (sz >= 0)
		{
			return 3;
		}
		return 0;
	}

	private static float Ground(Vector3 p)
	{
		if (!CityZones.BlockRect(CityZones.BlockAt(p)).Contains(new Vector2(p.x, p.z)))
		{
			return 0f;
		}
		return 0.2f;
	}

	private void IndexSignals()
	{
		_signalAt.Clear();
		CityTrafficSystem instance = CityTrafficSystem.Instance;
		_signals = ((instance != null) ? instance.signals : null);
		if (!(_signals == null) && !(CityZones.Pitch <= 0f))
		{
			Vector2 origin = CityZones.Origin;
			for (int i = 0; i < _signals.signals.Count; i++)
			{
				Vector3 center = _signals.signals[i].center;
				_signalAt[new Vector2Int(Mathf.RoundToInt((center.x - origin.x) / CityZones.Pitch), Mathf.RoundToInt((center.z - origin.y) / CityZones.Pitch))] = i;
			}
		}
	}

	private void Update()
	{
		GameObject player = CityPlayerSpawner.Player;
		if (player == null || !CityZones.HasLayout)
		{
			return;
		}
		if (_signals == null || _signalAt.Count == 0)
		{
			IndexSignals();
		}
		HeldItemController component = player.GetComponent<HeldItemController>();
		if (component != _watched)
		{
			if (_watched != null)
			{
				_watched.Fired -= OnLocalFired;
			}
			_watched = component;
			if (_watched != null)
			{
				_watched.Fired += OnLocalFired;
			}
		}
		Camera main = Camera.main;
		Vector3 vector = ((main != null) ? main.transform.position : player.transform.position);
		float deltaTime = Time.deltaTime;
		for (int num = _peds.Count - 1; num >= 0; num--)
		{
			Ped ped = _peds[num];
			if (ped.go == null)
			{
				_peds.RemoveAt(num);
			}
			else
			{
				Vector3 vector2 = ped.t.position - vector;
				vector2.y = 0f;
				if (vector2.sqrMagnitude > despawnRadius * despawnRadius)
				{
					UnityEngine.Object.Destroy(ped.go);
					_peds.RemoveAt(num);
				}
			}
		}
		int num2 = (Density.TryGetValue(CityZones.ZoneAt(vector), out var value) ? value : 20);
		num2 = Mathf.RoundToInt((float)num2 * Mathf.Clamp01(CityGraphics.CrowdDensity));
		if (_peds.Count < num2 && Time.time >= _nextSpawn)
		{
			_nextSpawn = Time.time + 0.12f;
			TrySpawn(vector, main);
		}
		bool flag = Time.time >= _nextAvoid;
		if (flag)
		{
			_nextAvoid = Time.time + 0.2f;
		}
		foreach (Ped ped2 in _peds)
		{
			Step(ped2, deltaTime, flag, player.transform.position);
		}
		CheckVehicles(deltaTime);
	}

	private void TrySpawn(Vector3 center, Camera cam)
	{
		Vector2Int vector2Int = CityZones.BlockAt(center);
		int num = Mathf.CeilToInt(spawnRadius / Mathf.Max(1f, CityZones.Pitch));
		for (int i = 0; i < 6; i++)
		{
			Vector2Int vector2Int2 = new Vector2Int(vector2Int.x + _rng.Next(-num, num + 1), vector2Int.y + _rng.Next(-num, num + 1));
			if (!CityZones.InGrid(vector2Int2))
			{
				continue;
			}
			float inset = 2.4f + (float)_rng.NextDouble() * 0.9f;
			int num2 = _rng.Next(4);
			int num3 = ((_rng.Next(2) == 0) ? 1 : (-1));
			Vector3 a = CornerPoint(vector2Int2, num2, inset);
			Vector3 b = CornerPoint(vector2Int2, Mod4(num2 + num3), inset);
			Vector3 vector = Vector3.Lerp(a, b, (float)_rng.NextDouble());
			Vector3 vector2 = vector - center;
			vector2.y = 0f;
			float magnitude = vector2.magnitude;
			if (magnitude > spawnRadius || magnitude < minSpawnDistance)
			{
				continue;
			}
			if (cam != null && magnitude < 55f)
			{
				Vector3 vector3 = cam.WorldToViewportPoint(vector + Vector3.up);
				if (vector3.z > 0f && vector3.x > -0.1f && vector3.x < 1.1f && vector3.y > -0.1f && vector3.y < 1.1f)
				{
					continue;
				}
			}
			Spawn(vector2Int2, Mod4(num2 + num3), num3, inset, vector);
			break;
		}
	}

	private Ped Spawn(Vector2Int block, int corner, int dir, float inset, Vector3 pos, BountyRig body = null)
	{
		if (_root == null)
		{
			_root = new GameObject("Pedestrians").transform;
			_root.SetParent(base.transform, worldPositionStays: false);
		}
		ZoneId zone = CityZones.ZoneOfBlock(block);
		GameObject gameObject = new GameObject("Pedestrian")
		{
			layer = 9
		};
		gameObject.transform.SetParent(_root, worldPositionStays: false);
		gameObject.transform.position = pos;
		BountyRig bountyRig;
		if (body != null)
		{
			bountyRig = body;
			bountyRig.transform.SetParent(gameObject.transform, worldPositionStays: false);
			bountyRig.Root = gameObject.transform;
			bountyRig.Sit = (bountyRig.Down = 0f);
		}
		else
		{
			try
			{
				bountyRig = HumanFactory.Create(HumanFactory.RandomLook(_rng, zone), gameObject.transform);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
				UnityEngine.Object.Destroy(gameObject);
				return null;
			}
		}
		CapsuleCollider capsuleCollider = gameObject.AddComponent<CapsuleCollider>();
		capsuleCollider.center = new Vector3(0f, 0.9f, 0f);
		capsuleCollider.height = 1.8f;
		capsuleCollider.radius = 0.28f;
		Rigidbody rigidbody = gameObject.AddComponent<Rigidbody>();
		rigidbody.isKinematic = true;
		rigidbody.useGravity = false;
		Ped ped = new Ped
		{
			sys = this,
			go = gameObject,
			t = gameObject.transform,
			rig = bountyRig,
			zone = zone,
			block = block,
			corner = corner,
			dir = dir,
			inset = inset,
			pace = walkSpeed * (0.82f + (float)_rng.NextDouble() * 0.36f),
			act = Act.Walk,
			health = pedestrianHealth
		};
		ped.speed = ped.pace;
		gameObject.AddComponent<PedestrianTag>().ped = ped;
		Vector3 vector = CornerPoint(block, corner, inset) - pos;
		vector.y = 0f;
		if (vector.sqrMagnitude > 0.01f)
		{
			gameObject.transform.rotation = Quaternion.LookRotation(vector.normalized, Vector3.up);
		}
		_peds.Add(ped);
		return ped;
	}

	public static void SpawnFleeing(Vector3 at, Vector3 awayFrom)
	{
		Fleeing(at, awayFrom, null);
	}

	public static bool AdoptFleeing(BountyRig body, Vector3 awayFrom)
	{
		if (body == null)
		{
			return false;
		}
		Transform obj = ((body.Root != null) ? body.Root : body.transform);
		Quaternion rotation = obj.rotation;
		Ped ped = Fleeing(obj.position, awayFrom, body);
		if (ped == null)
		{
			return false;
		}
		ped.t.rotation = rotation;
		return true;
	}

	private static Ped Fleeing(Vector3 at, Vector3 awayFrom, BountyRig body)
	{
		PedestrianSystem instance = Instance;
		if (instance == null || !CityZones.HasLayout)
		{
			return null;
		}
		Vector2Int vector2Int = CityZones.BlockAt(at);
		if (!CityZones.InGrid(vector2Int))
		{
			return null;
		}
		int corner = 0;
		float num = float.MaxValue;
		for (int i = 0; i < 4; i++)
		{
			float sqrMagnitude = (CornerPoint(vector2Int, i, 2.6f) - at).sqrMagnitude;
			if (sqrMagnitude < num)
			{
				num = sqrMagnitude;
				corner = i;
			}
		}
		Ped ped = instance.Spawn(vector2Int, corner, 1, 2.6f, at, body);
		if (ped != null)
		{
			instance.Flee(ped, awayFrom);
		}
		return ped;
	}

	private void Step(Ped p, float dt, bool avoid, Vector3 playerPos)
	{
		if (p.go == null)
		{
			return;
		}
		Vector3 position = p.t.position;
		Vector3 vector;
		switch (p.act)
		{
		case Act.Wait:
		{
			p.rig.MoveSpeed = 0f;
			p.timer -= dt;
			Vector3 vector2 = p.crossTo - position;
			vector2.y = 0f;
			if (vector2.sqrMagnitude > 0.01f)
			{
				p.t.rotation = Quaternion.Slerp(p.t.rotation, Quaternion.LookRotation(vector2.normalized, Vector3.up), dt * 4f);
			}
			if (CanCross(p.crossSignal, p.crossAxis))
			{
				p.act = Act.Cross;
				p.speed = crossSpeed;
			}
			else if (p.timer <= 0f)
			{
				p.act = Act.Walk;
				p.speed = p.pace;
			}
			return;
		}
		case Act.Cross:
			vector = p.crossTo;
			break;
		default:
			vector = CornerPoint(p.block, p.corner, p.inset);
			if (p.act == Act.Flee)
			{
				p.timer -= dt;
				if (p.timer <= 0f)
				{
					p.act = Act.Walk;
					p.speed = p.pace;
				}
			}
			break;
		}
		Vector3 vector3 = vector - position;
		vector3.y = 0f;
		float magnitude = vector3.magnitude;
		if (magnitude < 0.25f)
		{
			Arrive(p);
			return;
		}
		Vector3 vector4 = vector3 / magnitude;
		Vector3 vector5 = new Vector3(vector4.z, 0f, 0f - vector4.x);
		if (avoid)
		{
			p.sideGoal = 0f;
			Vector3 lhs = playerPos - position;
			lhs.y = 0f;
			float num = Vector3.Dot(lhs, vector4);
			if (num > 0f && num < 2.2f && Mathf.Abs(Vector3.Dot(lhs, vector5)) < 0.9f)
			{
				p.sideGoal = ((Vector3.Dot(lhs, vector5) > 0f) ? (-0.8f) : 0.8f);
			}
			else
			{
				foreach (Ped ped in _peds)
				{
					if (ped != p && !(ped.go == null))
					{
						Vector3 lhs2 = ped.t.position - position;
						lhs2.y = 0f;
						float num2 = Vector3.Dot(lhs2, vector4);
						if (num2 > 0f && num2 < 1.8f && Mathf.Abs(Vector3.Dot(lhs2, vector5)) < 0.6f)
						{
							p.sideGoal = 0.6f;
							break;
						}
					}
				}
			}
		}
		float side = p.side;
		p.side = Mathf.MoveTowards(p.side, p.sideGoal, dt * 1.2f);
		float num3 = Mathf.Min(magnitude, p.speed * dt);
		Vector3 vector6 = position + vector4 * num3 + vector5 * (p.side - side);
		vector6.y = Ground(vector6);
		p.t.position = vector6;
		p.t.rotation = Quaternion.Slerp(p.t.rotation, Quaternion.LookRotation(vector4, Vector3.up), dt * 7f);
		p.rig.MoveSpeed = p.speed;
		p.rig.Down = Mathf.MoveTowards(p.rig.Down, 0f, dt * 2f);
	}

	private bool CanCross(int signal, int axis)
	{
		if (_signals == null || signal < 0)
		{
			return false;
		}
		return _signals.GreenLeft(signal, axis) >= 6f;
	}

	private void Arrive(Ped p)
	{
		if (p.act == Act.Cross)
		{
			p.block = p.crossBlock;
			p.corner = Mod4(p.crossCorner + p.dir);
			p.act = Act.Walk;
			p.speed = p.pace;
			p.zone = CityZones.ZoneOfBlock(p.block);
			return;
		}
		int corner = p.corner;
		if (p.act != Act.Walk || !(_rng.NextDouble() < 0.38) || !TryCross(p, corner))
		{
			if (p.act == Act.Walk && _rng.NextDouble() < 0.05)
			{
				p.dir = -p.dir;
			}
			p.corner = Mod4(corner + p.dir);
		}
	}

	private bool TryCross(Ped p, int k)
	{
		int num = ((k == 1 || k == 2) ? 1 : (-1));
		int num2 = ((k >= 2) ? 1 : (-1));
		bool flag = _rng.Next(2) == 0;
		int num3 = 0;
		while (num3 < 2)
		{
			Vector2Int vector2Int = (flag ? new Vector2Int(p.block.x + num, p.block.y) : new Vector2Int(p.block.x, p.block.y + num2));
			if (CityZones.InGrid(vector2Int) && (CityZones.ZoneOfBlock(vector2Int) == p.zone || !(_rng.NextDouble() < 0.8)))
			{
				Vector2Int key = new Vector2Int(p.block.x + ((num > 0) ? 1 : 0), p.block.y + ((num2 > 0) ? 1 : 0));
				if (_signalAt.TryGetValue(key, out var value))
				{
					int num4 = (flag ? CornerOf(-num, num2) : CornerOf(num, -num2));
					p.crossBlock = vector2Int;
					p.crossCorner = num4;
					p.crossTo = CornerPoint(vector2Int, num4, p.inset);
					p.crossSignal = value;
					p.crossAxis = (flag ? 1 : 0);
					if (CanCross(value, p.crossAxis))
					{
						p.act = Act.Cross;
						p.speed = crossSpeed;
					}
					else
					{
						p.act = Act.Wait;
						p.timer = 45f;
					}
					return true;
				}
			}
			num3++;
			flag = !flag;
		}
		return false;
	}
}
