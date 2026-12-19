using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using Progression;
using UnityEngine;
using UnityEngine.Rendering;

namespace Districts;

public sealed class TaxiService : MonoBehaviour
{
	private struct RoadSpot
	{
		public bool alongZ;

		public int line;

		public float along;

		public float side;
	}

	public const long BaseFare = 12L;

	public const float FarePerKm = 45f;

	public const string StandName = "Central Taxi Stand";

	public const float Cruise = 15f;

	private const float Accel = 2.8f;

	private const float Decel = 3.2f;

	private const float RightTurnR = 5.5f;

	private const float LeftTurnR = 10f;

	private static readonly Color Yellow = new Color(1f, 0.82f, 0.18f);

	private TaxiPhase _phase;

	private TaxiDestination _dest;

	private long _fare;

	private CityVehicle _cab;

	private float _y;

	private float _s;

	private float _v;

	private float _len;

	private float _stuckT;

	private float _blockedT;

	private float _phaseT;

	private float _obstacleLimit = 99f;

	private float _nextScan;

	private float _skipCooldown;

	private bool _stopEarly;

	private readonly List<Vector3> _path = new List<Vector3>();

	private readonly List<float> _dist = new List<float>();

	private readonly List<float> _vmax = new List<float>();

	private GameObject _stand;

	private Vector3 _standSpot;

	private float _nextStand;

	private static readonly Collider[] Hits = new Collider[32];

	private static readonly Vector2Int[] Step = new Vector2Int[4]
	{
		new Vector2Int(1, 0),
		new Vector2Int(-1, 0),
		new Vector2Int(0, 1),
		new Vector2Int(0, -1)
	};

	public static TaxiService Instance { get; private set; }

	public static TaxiPhase Phase
	{
		get
		{
			if (!(Instance != null))
			{
				return TaxiPhase.None;
			}
			return Instance._phase;
		}
	}

	public static bool Busy
	{
		get
		{
			if (Phase != TaxiPhase.None)
			{
				return Phase != TaxiPhase.Leaving;
			}
			return false;
		}
	}

	public static string DestinationName
	{
		get
		{
			if (!(Instance != null))
			{
				return "";
			}
			return Instance._dest.name;
		}
	}

	public static bool FreeRide
	{
		get
		{
			if (Instance != null)
			{
				return Instance._dest.free;
			}
			return false;
		}
	}

	public static long FarePaid
	{
		get
		{
			if (!(Instance != null))
			{
				return 0L;
			}
			return Instance._fare;
		}
	}

	public static CityVehicle Cab
	{
		get
		{
			if (!(Instance != null))
			{
				return null;
			}
			return Instance._cab;
		}
	}

	public static Vector3? Stand
	{
		get
		{
			if (!(Instance != null) || !(Instance._stand != null))
			{
				return null;
			}
			return Instance._standSpot;
		}
	}

	public static float RemainingMetres
	{
		get
		{
			if (!(Instance != null) || Instance._path.Count <= 0)
			{
				return 0f;
			}
			return Mathf.Max(0f, Instance._len - Instance._s);
		}
	}

	public static float Speed
	{
		get
		{
			if (!(Instance != null))
			{
				return 0f;
			}
			return Instance._v;
		}
	}

	private static Transform Player
	{
		get
		{
			if (!(CityPlayerSpawner.Player != null))
			{
				return null;
			}
			return CityPlayerSpawner.Player.transform;
		}
	}

	public static bool CanSkip
	{
		get
		{
			if (Instance != null && Instance._phase == TaxiPhase.Riding && RemainingMetres > 60f)
			{
				return !ScreenFade.Busy;
			}
			return false;
		}
	}

	private static float LaneOffset => CityZones.RoadWidth * 0.345f;

	public static event Action Changed;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Instance = null;
		TaxiService.Changed = null;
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
	}

	public static long EstimateFare(Vector3 to)
	{
		Transform player = Player;
		if (player == null)
		{
			return 12L;
		}
		return FareFor((Mathf.Abs(to.x - player.position.x) + Mathf.Abs(to.z - player.position.z)) * 1.08f + 60f);
	}

	private static long FareFor(float metres)
	{
		return 12 + (long)Mathf.Round(Mathf.Max(0f, metres) / 1000f * 45f);
	}

	public static bool Call(TaxiDestination dest, out string message)
	{
		message = null;
		TaxiService instance = Instance;
		if (instance == null)
		{
			message = "No cabs running right now.";
			return false;
		}
		if (Busy)
		{
			message = "A cab is already on its way.";
			return false;
		}
		Transform player = Player;
		CityPlayerDriver local = CityPlayerDriver.Local;
		if (player == null)
		{
			message = "No cabs running right now.";
			return false;
		}
		if (local != null && local.InVehicle)
		{
			message = "Get out of the car first.";
			return false;
		}
		if (dest.free)
		{
			if (instance._stand == null)
			{
				instance.EnsureStand();
			}
			if (instance._stand == null)
			{
				message = "The taxi stand isn't open.";
				return false;
			}
			dest.position = instance._standSpot;
			dest.name = "Central Taxi Stand";
		}
		else
		{
			long num = EstimateFare(dest.position);
			NetAccount current = NetAccounts.Current;
			if (current == null)
			{
				message = "Sign in to VaultLine to pay for a ride, or take the free ride to the Central Taxi Stand.";
				return false;
			}
			if (current.balance < num)
			{
				message = "Not enough money (about " + Bank.Format(num) + "). The free ride to the Central Taxi Stand costs nothing.";
				return false;
			}
		}
		Vector3 vector = dest.position - player.position;
		vector.y = 0f;
		if (vector.magnitude < 40f)
		{
			message = "You're already there.";
			return false;
		}
		instance._dest = dest;
		instance._fare = 0L;
		if (!instance.StartPickup(player.position))
		{
			message = "No cab can reach you here. Walk to a street and try again.";
			return false;
		}
		message = "AUTOCAB on its way. ETA " + Mathf.CeilToInt(instance._len / 15f + 4f) + " seconds.";
		HUDFeed.Post("TAXI", "Cab on its way", Yellow);
		TaxiService.Changed?.Invoke();
		return true;
	}

	public static void Cancel()
	{
		TaxiService instance = Instance;
		if (!(instance == null))
		{
			switch (instance._phase)
			{
			case TaxiPhase.EnRoute:
			case TaxiPhase.Waiting:
				instance.Leave();
				HUDMessages.Show("Taxi cancelled.", Yellow);
				break;
			case TaxiPhase.Riding:
				instance._stopEarly = true;
				HUDMessages.Show("Pulling over.", Yellow);
				break;
			}
			TaxiService.Changed?.Invoke();
		}
	}

	public static void SkipRide()
	{
		TaxiService instance = Instance;
		if (!(instance == null) && instance._phase == TaxiPhase.Riding && !ScreenFade.Busy)
		{
			instance.Skip();
		}
	}

	private bool StartPickup(Vector3 at)
	{
		ResponderRoute responderRoute = ResponderRoute.Find(at, "Taxi", 150f, 15f);
		if (!responderRoute.valid)
		{
			return false;
		}
		Vector3 vector = responderRoute.Point(responderRoute.s0);
		Vector3 b = responderRoute.Point(responderRoute.s1);
		_y = GroundY(vector);
		vector.y = (b.y = _y);
		ClearPath();
		AddLine(vector, b);
		if (_path.Count < 2)
		{
			return false;
		}
		FinishPath(0f);
		if (!SpawnCab(vector, Quaternion.LookRotation(responderRoute.dir, Vector3.up)))
		{
			return false;
		}
		_s = 0f;
		_v = 12f;
		SetPhase(TaxiPhase.EnRoute);
		return true;
	}

	private bool SpawnCab(Vector3 pos, Quaternion rot)
	{
		CyberpunkCityGenerator cyberpunkCityGenerator = UnityEngine.Object.FindAnyObjectByType<CyberpunkCityGenerator>();
		Transform parent = ((cyberpunkCityGenerator != null && cyberpunkCityGenerator.GeneratedRoot != null) ? cyberpunkCityGenerator.GeneratedRoot : null);
		try
		{
			CityCarFactory.Model model = CityCarFactory.Get(CityCarFactory.Kind.Taxi);
			CityRuntimeMaterials.Ensure();
			Material paint = ((CityRuntimeMaterials.TaxiPaint != null) ? CityRuntimeMaterials.TaxiPaint : DistrictMaterials.Lit(new Color(0.85f, 0.6f, 0.05f), 0.1f, 0.85f));
			_cab = CityVehicle.Create(model, paint, null, darkRims: true, parent, "AUTOCAB");
			_cab.scriptedPose = true;
			_cab.transform.SetPositionAndRotation(pos, rot);
			_cab.EnterRemote();
			_cab.Driven = true;
			_cab.OwnerId = 254;
			_cab.SetLights(on: true);
			_cab.interactionProxy = _cab.gameObject.AddComponent<TaxiDoor>();
			Bounds lowerBox = model.lowerBox;
			float num = lowerBox.size.x * 0.5f + 0.012f;
			Material material = DistrictMaterials.Lit(new Color(0.03f, 0.03f, 0.035f), 0.2f, 0.5f);
			Material material2 = DistrictMaterials.Lit(new Color(0.9f, 0.9f, 0.9f), 0.2f, 0.5f);
			for (int i = -1; i <= 1; i += 2)
			{
				for (int j = 0; j < 10; j++)
				{
					float z = lowerBox.center.z - lowerBox.size.z * 0.4f + (float)j * lowerBox.size.z * 0.8f / 9f;
					for (int k = 0; k < 2; k++)
					{
						Box(_cab.transform, "Checker", new Vector3((float)i * num, lowerBox.center.y + lowerBox.size.y * 0.05f + (float)k * 0.055f, z), new Vector3(0.012f, 0.055f, lowerBox.size.z * 0.8f / 10f), ((j + k) % 2 == 0) ? material : material2);
					}
				}
			}
			MinimapMarker.Add(_cab.gameObject, MinimapIcon.Car, Yellow, "", "Your taxi", clampToEdge: true, 22f, 8);
			return true;
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
			if (_cab != null)
			{
				UnityEngine.Object.Destroy(_cab.gameObject);
			}
			_cab = null;
			return false;
		}
	}

	private static void Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
	{
		GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
		obj.name = name;
		UnityEngine.Object.Destroy(obj.GetComponent<Collider>());
		obj.transform.SetParent(parent, worldPositionStays: false);
		obj.transform.localPosition = pos;
		obj.transform.localScale = size;
		Renderer component = obj.GetComponent<Renderer>();
		component.sharedMaterial = mat;
		component.shadowCastingMode = ShadowCastingMode.Off;
	}

	internal void Board()
	{
		if (_phase != TaxiPhase.Waiting || _cab == null)
		{
			return;
		}
		CityPlayerDriver local = CityPlayerDriver.Local;
		Transform player = Player;
		if (local == null || player == null || local.InVehicle || (player.position - _cab.transform.position).magnitude > 6f)
		{
			return;
		}
		bool flag = false;
		if (!_dest.free)
		{
			flag = PlanRide(_dest.position);
			long num = FareFor((_path.Count > 1) ? _len : (Mathf.Abs(_dest.position.x - player.position.x) + Mathf.Abs(_dest.position.z - player.position.z)));
			NetAccount current = NetAccounts.Current;
			if (current != null && Bank.TryWithdraw(current, num, "AUTOCAB ride to " + _dest.name, out var _))
			{
				_fare = num;
				NetAccounts.MarkChanged();
				DeviceSounds.Cash();
				HUDMessages.Show("Fare " + Bank.Format(num) + " paid. Heading to " + _dest.name + ".", Yellow);
			}
			else
			{
				_dest = new TaxiDestination
				{
					name = "Central Taxi Stand",
					position = _standSpot,
					free = true
				};
				HUDMessages.Show("Payment declined: free ride to the Central Taxi Stand.", HUDTheme.Hot);
			}
		}
		if (_dest.free)
		{
			if (_stand == null)
			{
				EnsureStand();
			}
			_dest.position = _standSpot;
			flag = PlanRide(_dest.position);
			HUDMessages.Show("Free ride to the Central Taxi Stand.", Yellow);
		}
		int num2 = BackSeat(_cab);
		byte[] array = new byte[Mathf.Max(0, _cab.SeatCount - 1)];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = byte.MaxValue;
		}
		if (num2 - 1 < array.Length)
		{
			array[num2 - 1] = CityNet.LocalId;
		}
		_cab.SetPassengersQuiet(array);
		local.EnterAsPassenger(_cab, num2);
		_s = 0f;
		_v = 0f;
		_stopEarly = false;
		SetPhase(TaxiPhase.Riding);
		if (!flag)
		{
			ClearPath();
			FadeTravel();
		}
	}

	private static int BackSeat(CityVehicle v)
	{
		Vector3[] seats = v.Model.seats;
		int value = 1;
		float num = float.MinValue;
		for (int i = 1; i < seats.Length; i++)
		{
			float num2 = seats[i].x * 2f - seats[i].z;
			if (num2 > num)
			{
				num = num2;
				value = i;
			}
		}
		return Mathf.Clamp(value, 1, Mathf.Max(1, v.SeatCount - 1));
	}

	private void Leave()
	{
		if (_cab == null)
		{
			SetPhase(TaxiPhase.None);
			return;
		}
		Vector3 forward = _cab.transform.forward;
		forward.y = 0f;
		forward.Normalize();
		Vector3 position = _cab.transform.position;
		position.y = _y;
		ClearPath();
		AddLine(position, position + forward * 120f);
		FinishPath(15f);
		_s = 0f;
		_cab.interactionProxy = null;
		_cab.Driven = true;
		SetPhase(TaxiPhase.Leaving);
	}

	private void Despawn()
	{
		CityPlayerDriver local = CityPlayerDriver.Local;
		if (local != null && local.Vehicle == _cab && _cab != null)
		{
			local.Exit(notify: false);
		}
		if (_cab != null)
		{
			UnityEngine.Object.Destroy(_cab.gameObject);
		}
		_cab = null;
		ClearPath();
		SetPhase(TaxiPhase.None);
	}

	private void SetPhase(TaxiPhase p)
	{
		_phase = p;
		_phaseT = 0f;
		_stuckT = 0f;
		_blockedT = 0f;
		TaxiService.Changed?.Invoke();
	}

	private void Skip()
	{
		if (_path.Count < 2)
		{
			return;
		}
		float to = Mathf.Max(_s, _len - 30f);
		ScreenFade.Run(0.45f, 0.5f, 0.6f, delegate
		{
			if (!(_cab == null))
			{
				_s = to;
				_v = Mathf.Min(_v, 7f);
				Vector3 tangent;
				Vector3 pos = PointAt(_s, out tangent);
				tangent = HeadingAt(_s, tangent);
				_cab.PushRemoteState(pos, Quaternion.LookRotation(tangent, Vector3.up), tangent * _v, 0f, braking: false, lights: true, snap: true);
			}
		}, "AUTOCAB  //  " + _dest.name.ToUpperInvariant());
	}

	private void FadeTravel()
	{
		Vector3 dest = _dest.position;
		ScreenFade.Run(0.6f, 0.8f, 0.7f, delegate
		{
			CityPlayerDriver local = CityPlayerDriver.Local;
			if (local != null && local.Vehicle == _cab)
			{
				local.Exit(notify: false);
			}
			if (_cab != null)
			{
				UnityEngine.Object.Destroy(_cab.gameObject);
			}
			_cab = null;
			CityPlayerController active = CityPlayerController.Active;
			Vector3 vector = dest;
			if (Physics.Raycast(vector + Vector3.up * 50f, Vector3.down, out var hitInfo, 120f, -5, QueryTriggerInteraction.Ignore))
			{
				vector = hitInfo.point + Vector3.up * 0.05f;
			}
			if (active != null)
			{
				active.Teleport(vector, active.transform.rotation);
			}
			SetPhase(TaxiPhase.None);
		}, "AUTOCAB  //  " + _dest.name.ToUpperInvariant());
	}

	private void Update()
	{
		if (Time.unscaledTime >= _nextStand)
		{
			_nextStand = Time.unscaledTime + 1f;
			if (_stand == null)
			{
				EnsureStand();
			}
		}
		if (_phase == TaxiPhase.None)
		{
			return;
		}
		if (_cab == null)
		{
			ClearPath();
			SetPhase(TaxiPhase.None);
			return;
		}
		float deltaTime = Time.deltaTime;
		if (deltaTime <= 0f)
		{
			return;
		}
		_phaseT += deltaTime;
		_skipCooldown -= deltaTime;
		Transform player = Player;
		CityPlayerDriver local = CityPlayerDriver.Local;
		bool flag = local != null && local.Vehicle == _cab;
		switch (_phase)
		{
		case TaxiPhase.EnRoute:
			Drive(deltaTime, flag);
			if (player != null && (player.position - _cab.transform.position).magnitude < 11f && _v < 0.4f)
			{
				_blockedT += deltaTime;
			}
			else
			{
				_blockedT = 0f;
			}
			if (_s >= _len - 0.3f || _blockedT > 1.2f)
			{
				Stop();
				SetPhase(TaxiPhase.Waiting);
				HUDMessages.Show("Your AUTOCAB is here.", Yellow);
				DeviceSounds.Success();
			}
			else if (player != null && (player.position - _cab.transform.position).magnitude > 400f)
			{
				Leave();
				HUDMessages.Show("You walked away: the cab left.", Yellow);
			}
			else if (_stuckT > 15f)
			{
				_stuckT = 0f;
				_s = Mathf.Max(_s, _len - 14f);
				Vector3 tangent;
				Vector3 pos = PointAt(_s, out tangent);
				tangent = HeadingAt(_s, tangent);
				_cab.PushRemoteState(pos, Quaternion.LookRotation(tangent, Vector3.up), Vector3.zero, 0f, braking: false, lights: true, snap: true);
			}
			break;
		case TaxiPhase.Waiting:
			Stop();
			if (!flag && (player == null || (player.position - _cab.transform.position).magnitude > 160f || _phaseT > 150f))
			{
				Leave();
				HUDMessages.Show("Your cab couldn't wait any longer.", Yellow);
			}
			break;
		case TaxiPhase.Riding:
			if (!flag)
			{
				Leave();
				HUDMessages.Show("Ride ended.", Yellow);
			}
			else if (_path.Count >= 2)
			{
				Drive(deltaTime, withPassenger: true);
				if ((_stopEarly && _v < 0.3f) || _s >= _len - 0.3f)
				{
					Stop();
					SetPhase(TaxiPhase.Arrived);
					HUDMessages.Show(_stopEarly ? "Here you go." : ("You've arrived: " + _dest.name + "."), Yellow);
					DeviceSounds.Success();
					PlayerProgress.AddStat("taxi_rides", 1.0);
				}
				else if (_stuckT > 12f && !ScreenFade.Busy && _skipCooldown <= 0f)
				{
					_skipCooldown = 20f;
					_stuckT = 0f;
					Skip();
				}
			}
			break;
		case TaxiPhase.Arrived:
			Stop();
			if (!flag && _phaseT > 0.5f)
			{
				Leave();
			}
			break;
		case TaxiPhase.Leaving:
			Drive(deltaTime, withPassenger: false);
			if (_s >= _len - 1f || _phaseT > 14f || player == null || (player.position - _cab.transform.position).magnitude > 160f)
			{
				Despawn();
			}
			break;
		}
	}

	private void Stop()
	{
		_v = 0f;
		if (!(_cab == null))
		{
			Vector3 position = _cab.transform.position;
			position.y = _y;
			_cab.PushRemoteState(position, _cab.transform.rotation, Vector3.zero, 0f, braking: true, lights: true, snap: true);
		}
	}

	private void Drive(float dt, bool withPassenger)
	{
		if (_path.Count >= 2 && !(_cab == null))
		{
			if (Time.time >= _nextScan)
			{
				_nextScan = Time.time + 0.1f;
				_obstacleLimit = ScanAhead();
			}
			float num = Mathf.Min((_phase == TaxiPhase.Leaving) ? 18f : 15f, VmaxAt(_s), _obstacleLimit);
			if (_stopEarly)
			{
				num = 0f;
			}
			float num2 = ((num > _v) ? (2.8f * (withPassenger ? 1f : 1.3f)) : ((_obstacleLimit < _v) ? 9f : 5.1200004f));
			_v = Mathf.MoveTowards(_v, num, num2 * dt);
			_s = Mathf.Min(_s + _v * dt, _len);
			_stuckT = ((_v < 0.4f && num < 0.5f && _s < _len - 1f) ? (_stuckT + dt) : 0f);
			Vector3 tangent;
			Vector3 pos = PointAt(_s, out tangent);
			Vector3 vector = HeadingAt(_s, tangent);
			Vector3 to = HeadingAt(Mathf.Min(_s + 2.6f, _len), vector);
			float steer = Mathf.Clamp(Vector3.SignedAngle(vector, to, Vector3.up) * 1.6f, -35f, 35f);
			bool braking = num < _v - 0.2f || _v < 0.3f;
			_cab.PushRemoteState(pos, Quaternion.LookRotation(vector, Vector3.up), vector * _v, steer, braking, lights: true, snap: true);
		}
	}

	private float ScanAhead()
	{
		Transform transform = _cab.transform;
		Vector3 forward = transform.forward;
		forward.y = 0f;
		if (forward.sqrMagnitude < 0.0001f)
		{
			return 99f;
		}
		forward.Normalize();
		float num = ((_cab.Model != null) ? _cab.Model.HalfLength : 2.3f);
		float num2 = Mathf.Clamp(4f + _v * 1.6f, 6f, 26f);
		Vector3 center = transform.position + forward * (num + num2 * 0.5f) + Vector3.up * 1f;
		int mask = -5;
		int num3 = Physics.OverlapBoxNonAlloc(center, new Vector3(1.25f, 0.9f, num2 * 0.5f), Hits, Quaternion.LookRotation(forward, Vector3.up), mask, QueryTriggerInteraction.Ignore);
		float num4 = float.MaxValue;
		for (int i = 0; i < num3; i++)
		{
			Collider collider = Hits[i];
			if (collider == null || collider.transform.IsChildOf(transform))
			{
				continue;
			}
			bool num5 = collider.gameObject.layer == 9;
			bool flag = !num5 && collider.GetComponentInParent<CityVehicle>() != null;
			bool flag2 = !num5 && !flag && collider.GetComponentInParent<CityPlayerController>() != null;
			if (num5 || flag || flag2)
			{
				float num6 = Vector3.Dot(collider.ClosestPoint(transform.position) - transform.position, forward) - num;
				if (num6 < num4)
				{
					num4 = num6;
				}
			}
		}
		if (num4 == float.MaxValue)
		{
			return 99f;
		}
		return Mathf.Max(0f, (num4 - 2.2f) * 1.2f);
	}

	private void ClearPath()
	{
		_path.Clear();
		_dist.Clear();
		_vmax.Clear();
		_len = 0f;
	}

	private void AddLine(Vector3 a, Vector3 b)
	{
		float num = Vector3.Distance(a, b);
		int num2 = Mathf.Max(1, Mathf.CeilToInt(num / 1f));
		if (_path.Count <= 0 || !((_path[_path.Count - 1] - a).sqrMagnitude < 0.01f))
		{
			Push(a, 99f);
		}
		for (int i = 1; i <= num2; i++)
		{
			Push(Vector3.Lerp(a, b, (float)i / (float)num2), 99f);
		}
	}

	private void AddCurve(Vector3 a, Vector3 c, Vector3 b, float speed)
	{
		for (int i = 1; i <= 14; i++)
		{
			float num = (float)i / 14f;
			Vector3 p = (1f - num) * (1f - num) * a + 2f * (1f - num) * num * c + num * num * b;
			Push(p, speed);
		}
	}

	private void Push(Vector3 p, float vmax)
	{
		p.y = _y;
		if (_path.Count <= 0 || !((_path[_path.Count - 1] - p).sqrMagnitude < 0.0004f))
		{
			_path.Add(p);
			_vmax.Add(vmax);
		}
	}

	private void FinishPath(float endSpeed)
	{
		_dist.Clear();
		float num = 0f;
		for (int i = 0; i < _path.Count; i++)
		{
			if (i > 0)
			{
				num += Vector3.Distance(_path[i - 1], _path[i]);
			}
			_dist.Add(num);
		}
		_len = num;
		while (_vmax.Count > _path.Count)
		{
			_vmax.RemoveAt(_vmax.Count - 1);
		}
		while (_vmax.Count < _path.Count)
		{
			_vmax.Add(99f);
		}
		if (_vmax.Count > 0)
		{
			_vmax[_vmax.Count - 1] = endSpeed;
		}
		for (int num2 = _vmax.Count - 2; num2 >= 0; num2--)
		{
			float num3 = _dist[num2 + 1] - _dist[num2];
			_vmax[num2] = Mathf.Min(_vmax[num2], Mathf.Sqrt(_vmax[num2 + 1] * _vmax[num2 + 1] + 6.4f * num3));
		}
	}

	private int IndexAt(float s)
	{
		int num = 0;
		int num2 = _dist.Count - 1;
		while (num < num2)
		{
			int num3 = (num + num2 + 1) / 2;
			if (_dist[num3] <= s)
			{
				num = num3;
			}
			else
			{
				num2 = num3 - 1;
			}
		}
		return Mathf.Clamp(num, 0, Mathf.Max(0, _path.Count - 2));
	}

	private float VmaxAt(float s)
	{
		if (_vmax.Count == 0)
		{
			return 0f;
		}
		int num = IndexAt(s);
		float num2 = _dist[num + 1] - _dist[num];
		float t = ((num2 > 0.0001f) ? ((s - _dist[num]) / num2) : 0f);
		return Mathf.Lerp(_vmax[num], _vmax[num + 1], t);
	}

	private Vector3 PointAt(float s, out Vector3 tangent)
	{
		int num = IndexAt(s);
		Vector3 vector = _path[num];
		Vector3 vector2 = _path[num + 1];
		float num2 = _dist[num + 1] - _dist[num];
		float t = ((num2 > 0.0001f) ? Mathf.Clamp01((s - _dist[num]) / num2) : 0f);
		tangent = vector2 - vector;
		tangent.y = 0f;
		tangent = ((tangent.sqrMagnitude > 1E-06f) ? tangent.normalized : ((_cab != null) ? _cab.transform.forward : Vector3.forward));
		return Vector3.Lerp(vector, vector2, t);
	}

	private Vector3 HeadingAt(float s, Vector3 fallback)
	{
		Vector3 tangent;
		Vector3 vector = PointAt(Mathf.Min(_len, s + 1.6f), out tangent) - PointAt(Mathf.Max(0f, s - 1.6f), out tangent);
		vector.y = 0f;
		if (!(vector.sqrMagnitude > 0.0001f))
		{
			return fallback;
		}
		return vector.normalized;
	}

	private static float GroundY(Vector3 at)
	{
		RaycastHit[] array = Physics.RaycastAll(at + Vector3.up * 8f, Vector3.down, 30f, -5, QueryTriggerInteraction.Ignore);
		float num = float.MinValue;
		RaycastHit[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			RaycastHit raycastHit = array2[i];
			if (!(raycastHit.collider.GetComponentInParent<CityVehicle>() != null) && !(raycastHit.collider.GetComponentInParent<CityPlayerController>() != null) && raycastHit.collider.gameObject.layer != 9 && raycastHit.point.y > num && raycastHit.point.y < at.y + 3f)
			{
				num = raycastHit.point.y;
			}
		}
		if (num != float.MinValue)
		{
			return num;
		}
		return at.y;
	}

	private static Vector3 Dir3(int d)
	{
		return new Vector3(Step[d].x, 0f, Step[d].y);
	}

	private static int Opposite(int d)
	{
		return d ^ 1;
	}

	private static Vector3 RightOf(Vector3 d)
	{
		return new Vector3(d.z, 0f, 0f - d.x);
	}

	private Vector3 Node(int i, int j)
	{
		return new Vector3(CityZones.Origin.x + (float)i * CityZones.Pitch, _y, CityZones.Origin.y + (float)j * CityZones.Pitch);
	}

	private static RoadSpot Snap(Vector3 p)
	{
		Vector2 origin = CityZones.Origin;
		float pitch = CityZones.Pitch;
		int num = Mathf.Clamp(Mathf.RoundToInt((p.x - origin.x) / pitch), 0, CityZones.BlocksX);
		int num2 = Mathf.Clamp(Mathf.RoundToInt((p.z - origin.y) / pitch), 0, CityZones.BlocksZ);
		float num3 = origin.x + (float)num * pitch;
		float num4 = origin.y + (float)num2 * pitch;
		RoadSpot result = new RoadSpot
		{
			alongZ = (Mathf.Abs(p.x - num3) <= Mathf.Abs(p.z - num4))
		};
		if (result.alongZ)
		{
			result.line = num;
			result.along = p.z;
			result.side = ((p.x >= num3) ? 1f : (-1f));
		}
		else
		{
			result.line = num2;
			result.along = p.x;
			result.side = ((p.z >= num4) ? 1f : (-1f));
		}
		return result;
	}

	private bool PlanRide(Vector3 dest)
	{
		ClearPath();
		if (_cab == null || !CityZones.HasLayout || CityZones.Pitch <= 1f)
		{
			return false;
		}
		int blocksX = CityZones.BlocksX;
		int blocksZ = CityZones.BlocksZ;
		float pitch = CityZones.Pitch;
		Vector2 origin = CityZones.Origin;
		float laneOffset = LaneOffset;
		Vector3 position = _cab.transform.position;
		Vector3 forward = _cab.transform.forward;
		int num = ((Mathf.Abs(forward.x) >= Mathf.Abs(forward.z)) ? ((!(forward.x >= 0f)) ? 1 : 0) : ((forward.z >= 0f) ? 2 : 3));
		bool flag = num >= 2;
		int num2 = (flag ? Mathf.Clamp(Mathf.RoundToInt((position.x - origin.x) / pitch), 0, blocksX) : Mathf.Clamp(Mathf.RoundToInt((position.z - origin.y) / pitch), 0, blocksZ));
		float num3 = (flag ? position.z : position.x);
		float num4 = (num3 - (flag ? origin.y : origin.x)) / pitch;
		int num5 = Step[num].x + Step[num].y;
		int num6 = ((num5 > 0) ? (Mathf.FloorToInt(num4 + 0.2f) + 1) : (Mathf.CeilToInt(num4 - 0.2f) - 1));
		int num7 = (flag ? blocksZ : blocksX);
		if (num6 < 0 || num6 > num7)
		{
			return false;
		}
		Vector2Int v = (flag ? new Vector2Int(num2, num6) : new Vector2Int(num6, num2));
		RoadSpot roadSpot = Snap(dest);
		float num8 = (roadSpot.alongZ ? origin.y : origin.x);
		int num9 = Mathf.Clamp(Mathf.FloorToInt((roadSpot.along - num8) / pitch), 0, (roadSpot.alongZ ? blocksZ : blocksX) - 1);
		float num10 = num8 + (float)num9 * pitch;
		float num11 = num10 + pitch;
		float num12 = Mathf.Clamp(roadSpot.along, num10 + 14f, num11 - 14f);
		Vector2Int vector2Int = (roadSpot.alongZ ? new Vector2Int(roadSpot.line, num9) : new Vector2Int(num9, roadSpot.line));
		Vector2Int vector2Int2 = (roadSpot.alongZ ? new Vector2Int(roadSpot.line, num9 + 1) : new Vector2Int(num9 + 1, roadSpot.line));
		int num13 = (roadSpot.alongZ ? 2 : 0);
		int num14 = Opposite(num13);
		Vector3 rhs = (roadSpot.alongZ ? new Vector3(roadSpot.side, 0f, 0f) : new Vector3(0f, 0f, roadSpot.side));
		Vector3 vector = (flag ? new Vector3(origin.x + (float)num2 * pitch, _y, position.z) : new Vector3(position.x, _y, origin.y + (float)num2 * pitch));
		Vector3 d = Dir3(num);
		if (flag == roadSpot.alongZ && num2 == roadSpot.line)
		{
			float num15 = (num12 - num3) * (float)num5;
			float num16 = ((num5 > 0) ? ((flag ? origin.y : origin.x) + (float)num6 * pitch - num3) : (num3 - ((flag ? origin.y : origin.x) + (float)num6 * pitch)));
			if (num15 > 12f && num15 < num16 + 0.01f)
			{
				Vector3 vector2 = (flag ? new Vector3(vector.x, _y, num12) : new Vector3(num12, _y, vector.z));
				Vector3 vector3 = RightOf(d) * laneOffset;
				Vector3 a = new Vector3(position.x, _y, position.z);
				AddLine(a, vector2 + vector3);
				FinishPath(0f);
				return _path.Count > 1;
			}
		}
		int nx = blocksX + 1;
		int num17 = blocksZ + 1;
		int num18 = nx * num17 * 4;
		float[] array = new float[num18];
		int[] array2 = new int[num18];
		bool[] array3 = new bool[num18];
		for (int i = 0; i < num18; i++)
		{
			array[i] = float.MaxValue;
			array2[i] = -1;
		}
		float num19 = Vector3.Distance(vector, Node(v.x, v.y));
		int num20 = Id(v, num);
		array[num20] = num19;
		float num21 = float.MaxValue;
		int num22 = -1;
		int item = -1;
		for (int j = 0; j < num18; j++)
		{
			int num23 = -1;
			float num24 = float.MaxValue;
			for (int k = 0; k < num18; k++)
			{
				if (!array3[k] && array[k] < num24)
				{
					num24 = array[k];
					num23 = k;
				}
			}
			if (num23 < 0 || num24 >= num21)
			{
				break;
			}
			array3[num23] = true;
			int num25 = num23 % 4;
			int num26 = num23 / 4;
			Vector2Int vector2Int3 = new Vector2Int(num26 % nx, num26 / nx);
			for (int l = 0; l < 2; l++)
			{
				Vector2Int vector2Int4 = ((l == 0) ? vector2Int : vector2Int2);
				int num27 = ((l == 0) ? num13 : num14);
				if (!(vector2Int3 != vector2Int4) && num27 != Opposite(num25))
				{
					float num28 = Mathf.Abs(num12 - ((l == 0) ? num10 : num11));
					float num29 = num24 + num28 + ((num27 != num25) ? 18f : 0f);
					if (Vector3.Dot(RightOf(Dir3(num27)), rhs) < 0f)
					{
						num29 += 70f;
					}
					if (num29 < num21)
					{
						num21 = num29;
						num22 = num23;
						item = num27;
					}
				}
			}
			for (int m = 0; m < 4; m++)
			{
				if (m == Opposite(num25))
				{
					continue;
				}
				Vector2Int v2 = vector2Int3 + Step[m];
				if (v2.x >= 0 && v2.y >= 0 && v2.x <= blocksX && v2.y <= blocksZ)
				{
					int num30 = Id(v2, m);
					float num31 = num24 + pitch + ((m != num25) ? 18f : 0f);
					if (num31 < array[num30])
					{
						array[num30] = num31;
						array2[num30] = num23;
					}
				}
			}
		}
		if (num22 < 0)
		{
			return false;
		}
		List<(Vector2Int, int)> list = new List<(Vector2Int, int)>();
		for (int num32 = num22; num32 >= 0; num32 = array2[num32])
		{
			int num33 = num32 / 4;
			list.Add((new Vector2Int(num33 % nx, num33 / nx), num32 % 4));
		}
		list.Reverse();
		_ = list[list.Count - 1];
		Vector3 vector4 = (roadSpot.alongZ ? new Vector3(origin.x + (float)roadSpot.line * pitch, _y, num12) : new Vector3(num12, _y, origin.y + (float)roadSpot.line * pitch));
		List<int> list2 = new List<int>();
		List<Vector3> list3 = new List<Vector3> { vector };
		for (int n = 0; n < list.Count; n++)
		{
			list3.Add(Node(list[n].Item1.x, list[n].Item1.y));
			list2.Add(list[n].Item2);
		}
		list2.Add(item);
		list3.Add(vector4);
		Vector3 vector5 = new Vector3(position.x, _y, position.z);
		Push(vector5, 99f);
		for (int num34 = 1; num34 < list3.Count - 1; num34++)
		{
			int num35 = list2[num34 - 1];
			int num36 = list2[num34];
			Vector3 vector6 = Dir3(num35);
			Vector3 vector7 = Dir3(num36);
			Vector3 vector8 = list3[num34];
			if (num35 != num36)
			{
				bool flag2 = Vector3.Cross(vector6, vector7).y > 0f;
				float num37 = (flag2 ? 5.5f : 10f);
				Vector3 vector9 = vector8 + RightOf(vector6) * laneOffset + RightOf(vector7) * laneOffset;
				Vector3 vector10 = vector9 - vector6 * num37;
				Vector3 vector11 = vector9 + vector7 * num37;
				AddLine(vector5, vector10);
				AddCurve(vector10, vector9, vector11, flag2 ? 5.5f : 7f);
				vector5 = vector11;
			}
		}
		Vector3 d2 = Dir3(list2[list2.Count - 1]);
		AddLine(vector5, vector4 + RightOf(d2) * laneOffset);
		FinishPath(0f);
		return _path.Count > 1;
		int Id(Vector2Int vector2Int5, int num38)
		{
			return (vector2Int5.y * nx + vector2Int5.x) * 4 + num38;
		}
	}

	private void EnsureStand()
	{
		if (_stand != null || CityPlayerSpawner.Player == null || !CityZones.HasLayout)
		{
			return;
		}
		CyberpunkCityGenerator cyberpunkCityGenerator = UnityEngine.Object.FindAnyObjectByType<CyberpunkCityGenerator>();
		if (cyberpunkCityGenerator == null || cyberpunkCityGenerator.GeneratedRoot == null)
		{
			return;
		}
		List<Vector2Int> list = CityZones.BlocksOf(ZoneId.Downtown);
		if (list.Count == 0)
		{
			return;
		}
		Vector3 centre = Vector3.zero;
		foreach (Vector2Int item in list)
		{
			centre += CityZones.BlockCenter(item);
		}
		centre /= (float)list.Count;
		list.Sort((Vector2Int a, Vector2Int b) => (CityZones.BlockCenter(a) - centre).sqrMagnitude.CompareTo((CityZones.BlockCenter(b) - centre).sqrMagnitude));
		int layerMask = -517;
		Vector3 vector = ((DrunkBeerQuest.Npc != null) ? DrunkBeerQuest.Npc.transform.position : new Vector3(1000000f, 0f, 1000000f));
		foreach (Vector2Int item2 in list)
		{
			Rect rect = CityZones.BlockRect(item2);
			Rect rect2 = Rect.MinMaxRect(rect.xMin + 1.1f, rect.yMin + 1.1f, rect.xMax - 1.1f, rect.yMax - 1.1f);
			(Vector3, Vector3)[] array = new(Vector3, Vector3)[4]
			{
				(new Vector3(rect2.center.x + 9f, 0f, rect2.yMin), Vector3.back),
				(new Vector3(rect2.center.x - 9f, 0f, rect2.yMax), Vector3.forward),
				(new Vector3(rect2.xMin, 0f, rect2.center.y + 9f), Vector3.left),
				(new Vector3(rect2.xMax, 0f, rect2.center.y - 9f), Vector3.right)
			};
			for (int num = 0; num < array.Length; num++)
			{
				var (vector2, roadward) = array[num];
				if (!((vector2 - vector).sqrMagnitude < 1600f) && Physics.Raycast(vector2 + Vector3.up * 6f, Vector3.down, out var hitInfo, 12f, layerMask, QueryTriggerInteraction.Ignore) && !(hitInfo.normal.y < 0.9f))
				{
					Vector3 point = hitInfo.point;
					if (!Physics.CheckCapsule(point + Vector3.up * 0.6f, point + Vector3.up * 2.4f, 0.45f, layerMask, QueryTriggerInteraction.Ignore))
					{
						BuildStand(cyberpunkCityGenerator.GeneratedRoot, point, roadward);
						return;
					}
				}
			}
		}
	}

	private void BuildStand(Transform parent, Vector3 at, Vector3 roadward)
	{
		_standSpot = at;
		GameObject gameObject = new GameObject("Central Taxi Stand");
		gameObject.transform.SetParent(parent, worldPositionStays: true);
		gameObject.transform.SetPositionAndRotation(at, Quaternion.LookRotation(roadward, Vector3.up));
		_stand = gameObject;
		Material sharedMaterial = DistrictMaterials.Lit(new Color(0.12f, 0.13f, 0.15f), 0.8f, 0.55f);
		Material material = DistrictMaterials.Glow(Yellow, 3.2f);
		Material material2 = DistrictMaterials.Lit(new Color(0.03f, 0.03f, 0.035f), 0.2f, 0.4f);
		GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
		obj.name = "Post";
		obj.transform.SetParent(gameObject.transform, worldPositionStays: false);
		obj.transform.localPosition = new Vector3(0f, 1.5f, 0f);
		obj.transform.localScale = new Vector3(0.09f, 1.5f, 0.09f);
		obj.GetComponent<Renderer>().sharedMaterial = sharedMaterial;
		UnityEngine.Object.Destroy(obj.GetComponent<Collider>());
		CapsuleCollider capsuleCollider = gameObject.AddComponent<CapsuleCollider>();
		capsuleCollider.center = new Vector3(0f, 1.4f, 0f);
		capsuleCollider.height = 2.8f;
		capsuleCollider.radius = 0.35f;
		gameObject.AddComponent<TaxiStandPost>();
		Transform transform = new GameObject("Sign").transform;
		transform.SetParent(gameObject.transform, worldPositionStays: false);
		transform.localPosition = new Vector3(0f, 3.05f, 0f);
		transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
		StandBox(transform, new Vector3(0f, 0f, 0f), new Vector3(1.1f, 0.5f, 0.12f), material2);
		StandBox(transform, new Vector3(0f, 0.03f, 0.065f), new Vector3(0.98f, 0.36f, 0.01f), material);
		StandBox(transform, new Vector3(0f, 0.03f, -0.065f), new Vector3(0.98f, 0.36f, 0.01f), material);
		for (int i = 0; i < 8; i++)
		{
			StandBox(transform, new Vector3(-0.49f + (float)i * 0.14f, -0.2f, 0f), new Vector3(0.07f, 0.06f, 0.13f), (i % 2 == 0) ? material2 : material);
		}
		StandBox(gameObject.transform, new Vector3(0f, 0.01f, 0.35f), new Vector3(9f, 0.02f, 0.12f), material, Quaternion.Euler(0f, 90f, 0f));
		MinimapMarker.Add(gameObject, MinimapIcon.Square, Yellow, "T", "Central Taxi Stand (free rides)", clampToEdge: false, 20f, 12).category = MapCategory.Taxi;
	}

	private static void StandBox(Transform parent, Vector3 pos, Vector3 size, Material mat, Quaternion? rot = null)
	{
		GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
		UnityEngine.Object.Destroy(obj.GetComponent<Collider>());
		obj.transform.SetParent(parent, worldPositionStays: false);
		obj.transform.localPosition = pos;
		obj.transform.localRotation = rot ?? Quaternion.identity;
		obj.transform.localScale = size;
		Renderer component = obj.GetComponent<Renderer>();
		component.sharedMaterial = mat;
		component.shadowCastingMode = ShadowCastingMode.Off;
	}
}
