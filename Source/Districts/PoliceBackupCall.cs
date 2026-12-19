using System;
using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using GameHUD;
using UnityEngine;
using UnityEngine.Rendering;

namespace Districts;

public sealed class PoliceBackupCall : MonoBehaviour
{
	private ResponderRoute _route;

	private Vector3 _scene;

	private Vector3 _awayFromCar = Vector3.forward;

	private CityVehicle _car;

	private Renderer _red;

	private Renderer _blue;

	private Light _beacon;

	private AudioSource _siren;

	private readonly List<PoliceOfficerUnit> _officers = new List<PoliceOfficerUnit>();

	private readonly List<BountyTarget> _hostiles = new List<BountyTarget>();

	private float _t;

	private float _dispatchDelay;

	private float _onScene;

	private float _calm;

	private float _far;

	private float _allDown;

	private float _nextScan;

	private float _nextAlarm;

	private float _sirenOff = -1f;

	private float _leaveT;

	private float _driveOff;

	private bool _arrived;

	private bool _anyEngaged;

	private bool _ended;

	private string _leaveReason;

	private static AudioClip _sirenClip;

	public BackupPhase Phase { get; private set; }

	public string Unit { get; private set; }

	public IReadOnlyList<PoliceOfficerUnit> Officers => _officers;

	public float Eta
	{
		get
		{
			if (Phase == BackupPhase.Dispatching)
			{
				return Mathf.Max(0f, _dispatchDelay - _t) + _route.driveT;
			}
			if (Phase == BackupPhase.EnRoute)
			{
				return Mathf.Max(0f, _route.driveT - _t);
			}
			return 0f;
		}
	}

	public float Distance
	{
		get
		{
			if (!(_car != null) || !(Player != null))
			{
				return -1f;
			}
			return Vector3.Distance(_car.transform.position, Player.position);
		}
	}

	public float DriveProgress
	{
		get
		{
			if (Phase != BackupPhase.EnRoute)
			{
				if (Phase < BackupPhase.OnScene)
				{
					return 0f;
				}
				return 1f;
			}
			return Mathf.Clamp01(_t / Mathf.Max(0.1f, _route.driveT));
		}
	}

	public float OnSceneTime => _onScene;

	public int OfficersUp
	{
		get
		{
			int num = 0;
			foreach (PoliceOfficerUnit officer in _officers)
			{
				if (!officer.Down && !officer.Gone)
				{
					num++;
				}
			}
			return num;
		}
	}

	private static Transform Player
	{
		get
		{
			if (!(CityPlayerController.Active != null))
			{
				return null;
			}
			return CityPlayerController.Active.transform;
		}
	}

	private static AudioClip SirenClip
	{
		get
		{
			if (_sirenClip != null)
			{
				return _sirenClip;
			}
			int num = 70560;
			float[] array = new float[num];
			double num2 = 0.0;
			for (int i = 0; i < num; i++)
			{
				float num3 = (float)i / 22050f;
				float num4 = 0.5f - 0.5f * Mathf.Cos(MathF.PI * 2f * num3 / 3.2f);
				float num5 = 620f + 780f * num4 * num4;
				num2 += Math.PI * 2.0 * (double)num5 / 22050.0;
				float num6 = (float)Math.Sin(num2);
				array[i] = 0.3f * (num6 + 0.3f * (float)Math.Sin(num2 * 2.0));
			}
			_sirenClip = AudioClip.Create("Police Siren", num, 1, 22050, stream: false);
			_sirenClip.SetData(array, 0);
			return _sirenClip;
		}
	}

	internal static PoliceBackupCall Begin(string unit, Vector3 at)
	{
		PoliceBackupCall policeBackupCall = new GameObject("Police Backup - " + unit).AddComponent<PoliceBackupCall>();
		policeBackupCall.Unit = unit;
		policeBackupCall._scene = at;
		policeBackupCall._dispatchDelay = UnityEngine.Random.Range(2.5f, 4.5f);
		policeBackupCall._route = ResponderRoute.Find(at, "Police", 120f, 15f);
		policeBackupCall.Phase = BackupPhase.Dispatching;
		BountyTarget.Killed += policeBackupCall.OnKilled;
		return policeBackupCall;
	}

	private void OnDestroy()
	{
		BountyTarget.Killed -= OnKilled;
		foreach (PoliceOfficerUnit officer in _officers)
		{
			officer.Dispose();
		}
		_officers.Clear();
		if (!_ended)
		{
			_ended = true;
			PoliceDispatch.Ended(this, _arrived);
		}
	}

	public void Dismiss(string reason)
	{
		switch (Phase)
		{
		case BackupPhase.Dispatching:
			PoliceDispatch.Radio(Unit + ": " + reason + " Disregarding.");
			UnityEngine.Object.Destroy(base.gameObject);
			break;
		case BackupPhase.EnRoute:
			PoliceDispatch.Radio(Unit + ": " + reason + " Disregarding.");
			StartLeaving(reason, silent: true);
			break;
		case BackupPhase.OnScene:
			StartLeaving(reason, silent: false);
			break;
		}
	}

	private void Update()
	{
		float deltaTime = Time.deltaTime;
		_t += deltaTime;
		Flash();
		if (_sirenOff > 0f && Time.time > _sirenOff && _siren != null)
		{
			_siren.Stop();
			_sirenOff = -1f;
		}
		switch (Phase)
		{
		case BackupPhase.Dispatching:
			if (_t >= _dispatchDelay)
			{
				SendCar();
			}
			break;
		case BackupPhase.EnRoute:
			Drive();
			break;
		case BackupPhase.OnScene:
			OnSceneTick(deltaTime);
			break;
		case BackupPhase.Leaving:
			LeavingTick(deltaTime);
			break;
		}
	}

	private void SendCar()
	{
		_t = 0f;
		Transform player = Player;
		if (player != null)
		{
			_scene = player.position;
			_route = ResponderRoute.Find(_scene, "Police", 120f, 15f);
		}
		if (!_route.valid || !SpawnCar())
		{
			Arrive();
			return;
		}
		Phase = BackupPhase.EnRoute;
		PoliceDispatch.Radio($"{Unit} en route, ETA {Mathf.CeilToInt(_route.driveT)} seconds.", alert: false, hud: false);
	}

	private void Drive()
	{
		if (_car == null)
		{
			Arrive();
			return;
		}
		float num = Mathf.Clamp01(_t / _route.driveT);
		float t = 1f - (1f - num) * (1f - num);
		float s = Mathf.Lerp(_route.s0, _route.s1, t);
		float num2 = (_route.s1 - _route.s0) * 2f * (1f - num) / _route.driveT;
		_car.PushRemoteState(_route.Point(s), Quaternion.LookRotation(_route.dir, Vector3.up), _route.dir * num2, 0f, num > 0.6f, lights: true, snap: false);
		if (num >= 1f)
		{
			Arrive();
		}
		PoliceDispatch.Notify();
	}

	private void Arrive()
	{
		_arrived = true;
		Phase = BackupPhase.OnScene;
		_t = 0f;
		_onScene = 0f;
		if (_car != null)
		{
			_car.PushRemoteState(_car.transform.position, _car.transform.rotation, Vector3.zero, 0f, braking: true, lights: true, snap: false);
			_sirenOff = Time.time + 1.2f;
		}
		SpawnOfficers();
		PoliceDispatch.Radio(Unit + " on scene. Two officers with you, hunter.");
	}

	private void OnSceneTick(float dt)
	{
		_onScene += dt;
		Transform player = Player;
		Vector3 vector = ((player != null) ? player.position : _scene);
		if (Time.time >= _nextScan)
		{
			_nextScan = Time.time + 0.4f;
			ScanHostiles(vector);
		}
		bool flag = false;
		foreach (BountyTarget hostile in _hostiles)
		{
			if (hostile != null && hostile.IsAlive && (hostile.Engaged || Flat(hostile.transform.position - vector).magnitude < 26f))
			{
				flag = true;
				break;
			}
		}
		_calm = (flag ? 0f : (_calm + dt));
		bool flag2 = false;
		for (int i = 0; i < _officers.Count; i++)
		{
			_officers[i].Tick(dt, _hostiles, vector, _awayFromCar);
			if (_officers[i].Firing)
			{
				flag2 = true;
			}
		}
		if (flag2)
		{
			_anyEngaged = true;
			if (Time.time >= _nextAlarm)
			{
				_nextAlarm = Time.time + 1.5f;
				PedestrianSystem.Alarm(vector, 40f);
			}
		}
		_far = ((player != null && Flat(vector - _scene).magnitude > 170f) ? (_far + dt) : 0f);
		_allDown = ((OfficersUp == 0) ? (_allDown + dt) : 0f);
		if (_allDown > 6f)
		{
			StartLeaving("Officers down, we're pulling back. You're on your own, hunter.", silent: false, alert: true);
		}
		else if (_far > 8f)
		{
			StartLeaving("Lost contact with the hunter.", silent: false);
		}
		else if (_onScene > 150f)
		{
			StartLeaving("We've been here long enough.", silent: false);
		}
		else if (_calm > (_anyEngaged ? 15f : 22f) && _onScene > 20f)
		{
			StartLeaving(_anyEngaged ? "Area secure." : "No threat found, area's quiet.", silent: false);
		}
	}

	private void StartLeaving(string reason, bool silent, bool alert = false)
	{
		if (Phase == BackupPhase.Leaving)
		{
			return;
		}
		_leaveReason = reason;
		Phase = BackupPhase.Leaving;
		_leaveT = 0f;
		_driveOff = -1f;
		foreach (PoliceOfficerUnit officer in _officers)
		{
			officer.ReturnTo(DoorPoint(officer.Index));
		}
		if (_siren != null)
		{
			_siren.Stop();
		}
		if (!silent)
		{
			PoliceDispatch.Radio(Unit + ": " + reason + " Clearing the scene.", alert);
		}
		PoliceDispatch.Notify();
	}

	private void LeavingTick(float dt)
	{
		_leaveT += dt;
		if (_driveOff < 0f)
		{
			bool flag = true;
			Transform player = Player;
			foreach (PoliceOfficerUnit officer in _officers)
			{
				officer.Tick(dt, null, (player != null) ? player.position : _scene, _awayFromCar);
				if (!officer.Gone)
				{
					flag = false;
				}
			}
			if (!flag && !(_leaveT > 16f))
			{
				return;
			}
			foreach (PoliceOfficerUnit officer2 in _officers)
			{
				officer2.GetIn();
			}
			_driveOff = 0f;
			if (_car == null)
			{
				Finish();
			}
		}
		else
		{
			_driveOff += dt;
			if (_car != null)
			{
				float num = Mathf.Min(16f, 2f + _driveOff * 5f);
				Vector3 pos = _car.transform.position + _route.dir * num * dt;
				_car.PushRemoteState(pos, Quaternion.LookRotation(_route.dir, Vector3.up), _route.dir * num, 0f, braking: false, lights: true, snap: false);
			}
			if (_driveOff > 7f || _car == null)
			{
				Finish();
			}
		}
	}

	private void Finish()
	{
		_ended = true;
		PoliceDispatch.Ended(this, _arrived);
		UnityEngine.Object.Destroy(base.gameObject);
	}

	private void OnKilled(BountyTarget t)
	{
		if (Phase == BackupPhase.OnScene && !(t == null))
		{
			Transform player = Player;
			if (!(player != null) || !(Flat(t.transform.position - player.position).magnitude > 70f))
			{
				string text = ((t.Definition != null) ? t.Definition.subjectName : "Suspect");
				PoliceDispatch.Radio(Unit + ": " + text + " is down. Nice work, hunter.");
			}
		}
	}

	private void ScanHostiles(Vector3 around)
	{
		_hostiles.Clear();
		BountyTarget[] array = UnityEngine.Object.FindObjectsByType<BountyTarget>(FindObjectsSortMode.None);
		foreach (BountyTarget bountyTarget in array)
		{
			if (bountyTarget != null && bountyTarget.IsAlive && Flat(bountyTarget.transform.position - around).magnitude < 60f)
			{
				_hostiles.Add(bountyTarget);
			}
		}
	}

	private static Vector3 Flat(Vector3 v)
	{
		v.y = 0f;
		return v;
	}

	private bool SpawnCar()
	{
		try
		{
			CityCarFactory.Model model = CityCarFactory.Get(CityCarFactory.Kind.Sedan);
			Material paint = DistrictMaterials.Lit(new Color(0.03f, 0.035f, 0.05f), 0.55f, 0.75f);
			Material roof = DistrictMaterials.Lit(new Color(0.92f, 0.93f, 0.95f), 0.2f, 0.7f);
			_car = CityVehicle.Create(model, paint, roof, darkRims: true, base.transform, "Police Cruiser - " + Unit);
			_car.scriptedPose = true;
			_car.transform.SetPositionAndRotation(_route.Point(_route.s0), Quaternion.LookRotation(_route.dir, Vector3.up));
			_car.EnterRemote();
			_car.SetLights(on: true);
			Bounds cabinBox = model.cabinBox;
			Bounds lowerBox = model.lowerBox;
			float num = cabinBox.center.y + cabinBox.size.y * 0.5f;
			float z = cabinBox.center.z + cabinBox.size.z * 0.1f;
			Box(_car.transform, "Light Bar", new Vector3(0f, num + 0.05f, z), new Vector3(1.15f, 0.08f, 0.26f), DistrictMaterials.Lit(new Color(0.05f, 0.05f, 0.06f), 0.3f, 0.6f));
			_red = Box(_car.transform, "Beacon Red", new Vector3(-0.32f, num + 0.13f, z), new Vector3(0.46f, 0.1f, 0.22f), DistrictMaterials.Glow(new Color(1f, 0.08f, 0.1f), 7f));
			_blue = Box(_car.transform, "Beacon Blue", new Vector3(0.32f, num + 0.13f, z), new Vector3(0.46f, 0.1f, 0.22f), DistrictMaterials.Glow(new Color(0.15f, 0.35f, 1f), 7f));
			float num2 = lowerBox.size.x * 0.5f + 0.012f;
			Material mat = DistrictMaterials.Lit(new Color(0.9f, 0.91f, 0.93f), 0.2f, 0.65f);
			for (int i = -1; i <= 1; i += 2)
			{
				Box(_car.transform, "Door Panel", new Vector3((float)i * num2, lowerBox.center.y + lowerBox.size.y * 0.1f, lowerBox.center.z + lowerBox.size.z * 0.05f), new Vector3(0.02f, lowerBox.size.y * 0.62f, lowerBox.size.z * 0.42f), mat);
				Box(_car.transform, "Stripe", new Vector3((float)i * (num2 + 0.006f), lowerBox.center.y + lowerBox.size.y * 0.02f, lowerBox.center.z), new Vector3(0.012f, 0.07f, lowerBox.size.z * 0.94f), DistrictMaterials.Glow(PoliceDispatch.Blue, 1.6f));
			}
			Box(_car.transform, "Push Bar", new Vector3(0f, lowerBox.center.y - lowerBox.size.y * 0.05f, lowerBox.center.z + lowerBox.size.z * 0.5f + 0.09f), new Vector3(lowerBox.size.x * 0.55f, lowerBox.size.y * 0.5f, 0.06f), DistrictMaterials.Lit(new Color(0.04f, 0.04f, 0.045f), 0.5f, 0.4f));
			GameObject gameObject = new GameObject("Beacon Light");
			gameObject.transform.SetParent(_car.transform, worldPositionStays: false);
			gameObject.transform.localPosition = new Vector3(0f, num + 0.45f, z);
			_beacon = gameObject.AddComponent<Light>();
			_beacon.type = LightType.Point;
			_beacon.range = 18f;
			_beacon.intensity = 6f;
			_beacon.shadows = LightShadows.None;
			_siren = _car.gameObject.AddComponent<AudioSource>();
			_siren.clip = SirenClip;
			_siren.loop = true;
			_siren.spatialBlend = 1f;
			_siren.minDistance = 10f;
			_siren.maxDistance = 240f;
			_siren.rolloffMode = AudioRolloffMode.Linear;
			_siren.volume = 0.5f * HUDAudio.Volume;
			_siren.dopplerLevel = 0.6f;
			_siren.Play();
			MinimapMarker.Add(_car.gameObject, MinimapIcon.Car, PoliceDispatch.Blue, "", "Police - " + Unit, clampToEdge: true, 22f, 6);
			return true;
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
			if (_car != null)
			{
				UnityEngine.Object.Destroy(_car.gameObject);
			}
			_car = null;
			return false;
		}
	}

	private void Flash()
	{
		if (!(_red == null) && !(_blue == null))
		{
			float num = Mathf.Repeat(Time.time * 2.2f, 1f);
			bool flag = num < 0.12f || (num > 0.2f && num < 0.32f);
			bool flag2 = (num > 0.5f && num < 0.62f) || (num > 0.7f && num < 0.82f);
			_red.enabled = flag;
			_blue.enabled = flag2;
			if (_beacon != null)
			{
				_beacon.enabled = flag || flag2;
				_beacon.color = (flag ? new Color(1f, 0.12f, 0.15f) : new Color(0.2f, 0.4f, 1f));
			}
		}
	}

	private Vector3 DoorPoint(int index)
	{
		if (_car == null)
		{
			return _scene + Vector3.right * ((index == 0) ? (-12f) : 12f);
		}
		Transform transform = _car.transform;
		float num = _car.Model.lowerBox.size.x * 0.5f + 0.55f;
		Vector3 result = transform.position + transform.right * ((index == 0) ? (0f - num) : num) + transform.forward * 0.3f;
		result.y = transform.position.y;
		return result;
	}

	private void SpawnOfficers()
	{
		Transform player = Player;
		Vector3 vector = ((player != null) ? player.position : _scene);
		bool flag = false;
		if (_car != null)
		{
			_awayFromCar = Flat(vector - _car.transform.position);
			_awayFromCar = ((_awayFromCar.sqrMagnitude > 0.01f) ? _awayFromCar.normalized : _car.transform.forward);
			Vector3 vector2 = _car.transform.position + Vector3.up * 1.3f;
			Vector3 vector3 = vector + Vector3.up * 1.3f;
			flag = (vector3 - vector2).magnitude < 60f && !Blocked(vector2, vector3);
		}
		string[] array = new string[10] { "Officer Reyes", "Officer Novak", "Officer Okafor", "Officer Brandt", "Sgt. Morales", "Officer Lindqvist", "Officer Haddad", "Officer Tanaka", "Officer Kowalski", "Sgt. Duarte" };
		int num = UnityEngine.Random.Range(0, array.Length);
		for (int i = 0; i < 2; i++)
		{
			Vector3 vector4 = (flag ? DoorPoint(i) : Nearby(vector, i));
			PoliceOfficerUnit item = PoliceOfficerUnit.Create(this, i, array[(num + i * 3) % array.Length], vector4, Quaternion.LookRotation((Flat(vector - vector4).sqrMagnitude > 0.01f) ? Flat(vector - vector4) : Vector3.forward));
			_officers.Add(item);
		}
	}

	private static Vector3 Nearby(Vector3 player, int i)
	{
		for (int j = 0; j < 12; j++)
		{
			Vector3 vector = Quaternion.Euler(0f, (float)j * 30f + 15f + (float)i * 90f, 0f) * Vector3.forward;
			if (!Physics.Raycast(player + Vector3.up * 0.9f, vector, 6f, -1, QueryTriggerInteraction.Ignore))
			{
				return player + vector * 4.5f;
			}
		}
		return player + Vector3.right * ((i == 0) ? 1.5f : (-1.5f));
	}

	private static bool Blocked(Vector3 a, Vector3 b)
	{
		if (!Physics.Linecast(a, b, out var hitInfo, int.MaxValue, QueryTriggerInteraction.Ignore))
		{
			return false;
		}
		Transform player = Player;
		if (!(player == null))
		{
			return !hitInfo.collider.transform.IsChildOf(player);
		}
		return true;
	}

	private static Renderer Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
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
		return component;
	}
}
