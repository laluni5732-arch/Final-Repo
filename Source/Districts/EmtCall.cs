using System;
using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using GameHUD;
using UnityEngine;
using UnityEngine.Rendering;

namespace Districts;

internal sealed class EmtCall
{
	private enum Step
	{
		Driving,
		Walking,
		Treating,
		Done
	}

	private readonly Vector3 _patient;

	private readonly Transform _patientRoot;

	private readonly GameObject _root;

	private CityVehicle _van;

	private Light _beacon;

	private Renderer _red;

	private Renderer _blue;

	private AudioSource _siren;

	private readonly List<(Transform t, BountyRig rig)> _medics = new List<(Transform, BountyRig)>();

	private Transform _gurney;

	private Step _step;

	private float _t;

	private float _driveT;

	private float _treatT;

	private Vector3 _laneStart;

	private Vector3 _laneDir;

	private float _s0;

	private float _s1;

	private bool _hasLane;

	private float _dismissAt = -1f;

	private static AudioClip _sirenClip;

	public bool ReadyToCarry => _step == Step.Done;

	public float Progress { get; private set; }

	public string Status
	{
		get
		{
			switch (_step)
			{
			case Step.Driving:
			{
				float num = ((_van != null) ? Vector3.Distance(_van.transform.position, _patient) : 0f);
				return $"Ambulance {num:0} m away";
			}
			case Step.Walking:
				return "Paramedics on scene";
			default:
				return "Paramedics are loading you onto the stretcher";
			}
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
			int num = 57329;
			float[] array = new float[num];
			double num2 = 0.0;
			for (int i = 0; i < num; i++)
			{
				float num3 = (float)i / 22050f;
				float num4 = 720f + 520f * (0.5f - 0.5f * Mathf.Cos(MathF.PI * 2f * num3 / 2.6f));
				num2 += Math.PI * 2.0 * (double)num4 / 22050.0;
				float num5 = (float)Math.Sin(num2);
				array[i] = 0.32f * (num5 + 0.25f * Mathf.Sign(num5));
			}
			_sirenClip = AudioClip.Create("Siren", num, 1, 22050, stream: false);
			_sirenClip.SetData(array, 0);
			return _sirenClip;
		}
	}

	public EmtCall(Vector3 patient, Transform patientRoot)
	{
		_patient = patient;
		_patientRoot = patientRoot;
		_root = new GameObject("EMT Call");
		FindLane();
		SpawnVan();
		_step = Step.Driving;
	}

	private void FindLane()
	{
		ResponderRoute responderRoute = ResponderRoute.Find(_patient, "EMT");
		if (responderRoute.valid)
		{
			_hasLane = true;
			_laneStart = responderRoute.start;
			_laneDir = responderRoute.dir;
			_s0 = responderRoute.s0;
			_s1 = responderRoute.s1;
			_driveT = responderRoute.driveT;
		}
	}

	private Vector3 LanePoint(float s)
	{
		return _laneStart + _laneDir * s;
	}

	private void SpawnVan()
	{
		if (!_hasLane)
		{
			return;
		}
		try
		{
			CityCarFactory.Model model = CityCarFactory.Get(CityCarFactory.Kind.Van);
			Material paint = DistrictMaterials.Lit(new Color(0.93f, 0.94f, 0.95f), 0.2f, 0.7f);
			_van = CityVehicle.Create(model, paint, DistrictMaterials.Lit(new Color(0.85f, 0.1f, 0.12f), 0.2f, 0.6f), darkRims: false, _root.transform, "Ambulance");
			_van.scriptedPose = true;
			_van.transform.SetPositionAndRotation(LanePoint(_s0), Quaternion.LookRotation(_laneDir, Vector3.up));
			_van.EnterRemote();
			_van.SetLights(on: true);
			Bounds cabinBox = model.cabinBox;
			Bounds lowerBox = model.lowerBox;
			float num = cabinBox.center.y + cabinBox.size.y * 0.5f;
			_red = Box(_van.transform, "Beacon Red", new Vector3(-0.35f, num + 0.08f, cabinBox.center.z + cabinBox.size.z * 0.3f), new Vector3(0.5f, 0.16f, 0.25f), DistrictMaterials.Glow(new Color(1f, 0.1f, 0.1f), 6f));
			_blue = Box(_van.transform, "Beacon Blue", new Vector3(0.35f, num + 0.08f, cabinBox.center.z + cabinBox.size.z * 0.3f), new Vector3(0.5f, 0.16f, 0.25f), DistrictMaterials.Glow(new Color(0.2f, 0.4f, 1f), 6f));
			float num2 = lowerBox.size.x * 0.5f + 0.01f;
			for (int i = -1; i <= 1; i += 2)
			{
				Box(_van.transform, "Stripe", new Vector3((float)i * num2, lowerBox.center.y + lowerBox.size.y * 0.15f, lowerBox.center.z), new Vector3(0.02f, 0.16f, lowerBox.size.z * 0.92f), DistrictMaterials.Glow(new Color(0.9f, 0.08f, 0.1f), 1.4f));
				Vector3 pos = new Vector3((float)i * (cabinBox.size.x * 0.5f + 0.015f), cabinBox.center.y, cabinBox.center.z - cabinBox.size.z * 0.15f);
				Box(_van.transform, "Cross", pos, new Vector3(0.02f, 0.55f, 0.16f), DistrictMaterials.Glow(new Color(0.9f, 0.08f, 0.1f), 1.6f));
				Box(_van.transform, "Cross", pos, new Vector3(0.02f, 0.16f, 0.55f), DistrictMaterials.Glow(new Color(0.9f, 0.08f, 0.1f), 1.6f));
			}
			GameObject gameObject = new GameObject("Beacon Light");
			gameObject.transform.SetParent(_van.transform, worldPositionStays: false);
			gameObject.transform.localPosition = new Vector3(0f, num + 0.4f, 0f);
			_beacon = gameObject.AddComponent<Light>();
			_beacon.type = LightType.Point;
			_beacon.range = 16f;
			_beacon.intensity = 6f;
			_beacon.shadows = LightShadows.None;
			_siren = _van.gameObject.AddComponent<AudioSource>();
			_siren.clip = SirenClip;
			_siren.loop = true;
			_siren.spatialBlend = 1f;
			_siren.minDistance = 10f;
			_siren.maxDistance = 220f;
			_siren.rolloffMode = AudioRolloffMode.Linear;
			_siren.volume = 0.55f * HUDAudio.Volume;
			_siren.dopplerLevel = 0.6f;
			_siren.Play();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
			_van = null;
		}
	}

	private static Renderer Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
	{
		GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
		gameObject.name = name;
		UnityEngine.Object.Destroy(gameObject.GetComponent<Collider>());
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.localPosition = pos;
		gameObject.transform.localScale = size;
		Renderer component = gameObject.GetComponent<Renderer>();
		component.sharedMaterial = mat;
		component.shadowCastingMode = ShadowCastingMode.Off;
		return component;
	}

	private void SpawnMedics(Vector3 from)
	{
		for (int i = 0; i < 2; i++)
		{
			GameObject gameObject = new GameObject("Paramedic " + (i + 1));
			gameObject.transform.SetParent(_root.transform, worldPositionStays: false);
			Vector3 vector = ((i == 0) ? Vector3.left : Vector3.right);
			gameObject.transform.position = from + Quaternion.LookRotation(Flat(_patient - from)) * vector * 0.7f;
			gameObject.transform.rotation = Quaternion.LookRotation(Flat(_patient - from), Vector3.up);
			BountyRig item = HumanFactory.Create(HumanFactory.Staff(Outfit.Emt, 4242 + i * 17 + UnityEngine.Random.Range(0, 1000)), gameObject.transform);
			_medics.Add((gameObject.transform, item));
		}
		GameObject gameObject2 = new GameObject("Stretcher");
		gameObject2.transform.SetParent(_medics[0].t, worldPositionStays: false);
		gameObject2.transform.localPosition = new Vector3(0.7f, 0f, 1.3f);
		Material mat = DistrictMaterials.Lit(new Color(0.75f, 0.77f, 0.8f), 0.8f, 0.6f);
		Box(gameObject2.transform, "Mattress", new Vector3(0f, 0.9f, 0f), new Vector3(0.62f, 0.12f, 1.9f), DistrictMaterials.Lit(new Color(0.15f, 0.35f, 0.75f), 0f, 0.3f));
		Box(gameObject2.transform, "Frame", new Vector3(0f, 0.8f, 0f), new Vector3(0.66f, 0.06f, 1.95f), mat);
		for (int j = 0; j < 4; j++)
		{
			Box(gameObject2.transform, "Leg", new Vector3((j % 2 == 0) ? (-0.26f) : 0.26f, 0.4f, (j < 2) ? (-0.8f) : 0.8f), new Vector3(0.05f, 0.8f, 0.05f), mat);
		}
		_gurney = gameObject2.transform;
	}

	private static Vector3 Flat(Vector3 v)
	{
		v.y = 0f;
		if (!(v.sqrMagnitude > 0.0001f))
		{
			return Vector3.forward;
		}
		return v.normalized;
	}

	private Vector3 MedicStart()
	{
		if (_van != null)
		{
			Vector3 vector = _van.transform.position - _van.transform.forward * (_van.Model.lowerBox.size.z * 0.5f + 0.8f);
			vector.y = _patient.y;
			Vector3 vector2 = vector + Vector3.up * 0.9f;
			Vector3 vector3 = _patient + Vector3.up * 0.9f;
			Vector3 normalized = (vector3 - vector2).normalized;
			vector3 -= normalized * 0.9f;
			if ((vector3 - vector2).magnitude < 45f && !Physics.Linecast(vector2, vector3, -1, QueryTriggerInteraction.Ignore))
			{
				return vector;
			}
		}
		for (int i = 0; i < 12; i++)
		{
			Vector3 vector4 = Quaternion.Euler(0f, (float)i * 30f + 15f, 0f) * Vector3.forward;
			if (!Physics.Raycast(_patient + Vector3.up * 0.9f, vector4, 6f, -1, QueryTriggerInteraction.Ignore))
			{
				return _patient + vector4 * 5f;
			}
		}
		return _patient + Vector3.forward * 2f;
	}

	public void Tick(float dt)
	{
		_t += dt;
		if (_dismissAt > 0f)
		{
			if (Time.time > _dismissAt)
			{
				Dispose();
			}
			return;
		}
		Flash();
		switch (_step)
		{
		case Step.Driving:
		{
			if (_van == null)
			{
				Arrive();
				break;
			}
			float num2 = Mathf.Clamp01(_t / _driveT);
			float t = 1f - (1f - num2) * (1f - num2);
			float s = Mathf.Lerp(_s0, _s1, t);
			float num3 = (_s1 - _s0) * 2f * (1f - num2) / _driveT;
			Vector3 pos = LanePoint(s);
			_van.PushRemoteState(pos, Quaternion.LookRotation(_laneDir, Vector3.up), _laneDir * num3, 0f, num2 > 0.6f, lights: true, snap: false);
			Progress = num2 * 0.6f;
			if (num2 >= 1f)
			{
				Arrive();
			}
			break;
		}
		case Step.Walking:
		{
			bool flag = true;
			for (int i = 0; i < _medics.Count; i++)
			{
				(Transform t, BountyRig rig) tuple = _medics[i];
				Transform item2 = tuple.t;
				BountyRig item3 = tuple.rig;
				Vector3 vector = Vector3.Cross(Vector3.up, Flat(_patient - item2.position)) * ((i == 0) ? (-0.9f) : 0.9f);
				Vector3 vector2 = _patient + vector * 0.6f - Flat(_patient - item2.position) * 0.9f - item2.position;
				vector2.y = 0f;
				float magnitude = vector2.magnitude;
				if (magnitude > 0.15f)
				{
					flag = false;
					float num = Mathf.Min(magnitude, 2.4f * dt);
					item2.position += vector2 / magnitude * num;
					item2.rotation = Quaternion.Slerp(item2.rotation, Quaternion.LookRotation(vector2 / magnitude, Vector3.up), dt * 8f);
					item3.MoveSpeed = 2.4f;
					SnapToGround(item2);
				}
				else
				{
					item3.MoveSpeed = 0f;
					Vector3 forward = Flat(_patient - item2.position);
					item2.rotation = Quaternion.Slerp(item2.rotation, Quaternion.LookRotation(forward, Vector3.up), dt * 6f);
				}
				item3.HasLookTarget = true;
				item3.LookTarget = _patient + Vector3.up * 0.3f;
			}
			Progress = 0.6f + 0.25f * Mathf.Clamp01(_t / 6f);
			if (flag || _t > 18f)
			{
				_step = Step.Treating;
				_treatT = 0f;
				if (_medics.Count > 0)
				{
					_medics[0].rig.Play(BountyRig.Move.Crouch, 2.6f, 0f);
				}
				if (_gurney != null)
				{
					_gurney.SetParent(_root.transform, worldPositionStays: true);
					_gurney.position = new Vector3(_gurney.position.x, _patient.y, _gurney.position.z);
				}
			}
			break;
		}
		case Step.Treating:
			_treatT += dt;
			Progress = 0.85f + 0.15f * Mathf.Clamp01(_treatT / 2.8f);
			foreach (var medic in _medics)
			{
				BountyRig item = medic.rig;
				item.MoveSpeed = 0f;
				item.HasLookTarget = true;
				item.LookTarget = _patient + Vector3.up * 0.2f;
			}
			if (_treatT > 2.8f)
			{
				_step = Step.Done;
			}
			break;
		}
	}

	private void Arrive()
	{
		if (_step == Step.Driving)
		{
			if (_van != null)
			{
				_van.PushRemoteState(_van.transform.position, _van.transform.rotation, Vector3.zero, 0f, braking: true, lights: true, snap: false);
			}
			SpawnMedics(MedicStart());
			_step = Step.Walking;
			_t = 0f;
		}
	}

	private static void SnapToGround(Transform t)
	{
		if (Physics.Raycast(t.position + Vector3.up * 1.2f, Vector3.down, out var hitInfo, 3f, -1, QueryTriggerInteraction.Ignore) && !hitInfo.collider.transform.IsChildOf(t))
		{
			t.position = new Vector3(t.position.x, hitInfo.point.y, t.position.z);
		}
	}

	private void Flash()
	{
		if (!(_red == null) && !(_blue == null))
		{
			bool flag = Mathf.Repeat(Time.time * 3f, 1f) < 0.5f;
			_red.enabled = flag;
			_blue.enabled = !flag;
			if (_beacon != null)
			{
				_beacon.color = (flag ? new Color(1f, 0.15f, 0.15f) : new Color(0.25f, 0.45f, 1f));
			}
		}
	}

	public void Dismiss()
	{
		if (_dismissAt > 0f)
		{
			return;
		}
		_dismissAt = Time.time + 4f;
		if (_siren != null)
		{
			_siren.Stop();
		}
		foreach (var medic in _medics)
		{
			medic.rig.MoveSpeed = 0f;
		}
		if (_root != null)
		{
			_root.AddComponent<EmtCallJanitor>().call = this;
		}
	}

	public void Dispose()
	{
		if (_root != null)
		{
			UnityEngine.Object.Destroy(_root);
		}
		_medics.Clear();
		_van = null;
	}
}
