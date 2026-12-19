using System;
using Bounties;
using CyberpunkCity;
using UnityEngine;

namespace Districts;

[DisallowMultipleComponent]
public sealed class DeadDriverPose : MonoBehaviour
{
	public bool external;

	public float Slump;

	public float Limp;

	private CityVehicle _v;

	private BountyRig _rig;

	private float _age;

	private float _slideAt;

	private float _jolt;

	private float _slide;

	private float _arm;

	private bool _hornWanted;

	private bool _hornDone;

	private AudioSource _horn;

	private Vector3 _shotLocal;

	private const float JoltTime = 0.2f;

	private const float FallStart = 0.14f;

	private const float FallTime = 0.5f;

	public float Side { get; private set; } = 1f;

	public bool HornOn
	{
		get
		{
			if (_horn != null)
			{
				return _horn.isPlaying;
			}
			return false;
		}
	}

	public bool HornWasOn { get; private set; }

	public float Age => _age;

	public float SlideAt => _slideAt;

	public Vector3 WheelRestPoint => WheelRest();

	private float LandAt => 0.64f;

	internal void Begin(CityVehicle v, BountyRig rig, Vector3 shotDir, int seed)
	{
		_v = v;
		if (_rig != null)
		{
			_rig.Posed -= Apply;
		}
		_rig = rig;
		if (_rig != null)
		{
			_rig.Posed += Apply;
		}
		System.Random random = new System.Random(seed);
		Side = ((random.Next(2) == 0) ? (-1f) : 1f);
		_slideAt = 6f + (float)random.NextDouble() * 9f;
		_hornWanted = random.NextDouble() < 0.8;
		_arm = (float)random.NextDouble();
		_shotLocal = ((v != null && shotDir.sqrMagnitude > 1E-06f) ? v.transform.InverseTransformDirection(shotDir.normalized) : Vector3.forward);
		_age = 0f;
	}

	public void SkipToRest()
	{
		_age = LandAt + 1f;
		_hornWanted = false;
	}

	public void StopHorn()
	{
		_hornDone = true;
		if (_horn != null)
		{
			_horn.Stop();
		}
	}

	private void OnDestroy()
	{
		if (_rig != null)
		{
			_rig.Posed -= Apply;
		}
		if (_horn != null)
		{
			UnityEngine.Object.Destroy(_horn);
		}
	}

	private void Update()
	{
		if (external)
		{
			if (_horn != null && _horn.isPlaying)
			{
				_horn.Stop();
			}
			_jolt = 0f;
			_slide = Mathf.MoveTowards(_slide, 0f, Time.deltaTime * 3f);
			return;
		}
		float deltaTime = Time.deltaTime;
		_age += deltaTime;
		_jolt = ((_age < 0.2f) ? Mathf.Sin(MathF.PI * _age / 0.2f) : 0f);
		float num = Mathf.Clamp01((_age - 0.14f) / 0.5f);
		float num2 = num * num;
		float num3 = _age - LandAt;
		if (num3 > 0f)
		{
			num2 += Mathf.Exp((0f - num3) * 9f) * Mathf.Sin(num3 * 26f) * 0.06f;
		}
		Slump = num2;
		_slide = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_age - _slideAt) / 1.3f));
		Limp = 0f;
		bool flag = _hornWanted && !_hornDone && _age >= LandAt && _age < _slideAt + 0.35f && _v != null;
		if (flag && _horn == null)
		{
			_horn = MakeHorn();
		}
		if (_horn != null)
		{
			if (flag && !_horn.isPlaying)
			{
				_horn.Play();
				HornWasOn = true;
			}
			else if (!flag && _horn.isPlaying)
			{
				_horn.Stop();
			}
		}
		if (_age >= _slideAt + 0.35f)
		{
			_hornDone = true;
		}
	}

	private AudioSource MakeHorn()
	{
		AudioSource audioSource = _v.gameObject.AddComponent<AudioSource>();
		audioSource.clip = TrafficDrivers.HornClip;
		audioSource.loop = true;
		audioSource.playOnAwake = false;
		audioSource.spatialBlend = 1f;
		audioSource.rolloffMode = AudioRolloffMode.Linear;
		audioSource.minDistance = 6f;
		audioSource.maxDistance = 110f;
		audioSource.dopplerLevel = 0f;
		audioSource.volume = 0.5f;
		return audioSource;
	}

	private Vector3 WheelRest()
	{
		if (_v == null || _v.Model == null)
		{
			return base.transform.position + base.transform.forward * 0.5f + base.transform.up * 1.1f;
		}
		Transform transform = _v.transform;
		CityCarFactory.Model model = _v.Model;
		Vector3 obj = ((_v.SteeringWheel != null) ? _v.SteeringWheel.position : transform.TransformPoint(model.wheelCenter));
		Quaternion quaternion = transform.rotation * model.wheelRotation;
		return obj + quaternion * Vector3.up * (model.steeringRadius * 0.9f) - quaternion * Vector3.forward * 0.06f + transform.up * 0.07f;
	}

	private void Apply()
	{
		if (_rig == null || _rig.Root == null)
		{
			return;
		}
		Transform root = _rig.Root;
		Vector3 right = root.right;
		Vector3 up = root.up;
		Vector3 forward = root.forward;
		float num = Mathf.Max(0f, Slump);
		float num2 = Mathf.Clamp01(Limp);
		Transform head = _rig.Head;
		if (_jolt > 0f)
		{
			float num3 = Mathf.Clamp(_shotLocal.x, -1f, 1f);
			if (_rig.Spine != null)
			{
				_rig.Spine.rotation = Quaternion.AngleAxis(-9f * _jolt, right) * Quaternion.AngleAxis((0f - num3) * 8f * _jolt, forward) * _rig.Spine.rotation;
			}
			if (head != null)
			{
				head.rotation = Quaternion.AngleAxis(-26f * _jolt, right) * head.rotation;
			}
		}
		if (num > 0.001f && head != null)
		{
			Vector3 target = WheelRest();
			Bend(_rig.Spine, target, right, 0.6f, num);
			if (_rig.Chest != _rig.Spine)
			{
				Bend(_rig.Chest, target, right, 1f, num);
			}
			if (_rig.Neck != null)
			{
				Bend(_rig.Neck, target, right, 0.7f, num);
			}
			head.rotation = Quaternion.AngleAxis(Side * 38f * Mathf.Min(1f, num), forward) * Quaternion.AngleAxis(Side * 30f * Mathf.Min(1f, num), up) * head.rotation;
		}
		if (_slide > 0f && _rig.Spine != null)
		{
			_rig.Spine.rotation = Quaternion.AngleAxis((0f - Side) * 26f * _slide, forward) * _rig.Spine.rotation;
		}
		if (num2 > 0f && head != null)
		{
			head.rotation = Quaternion.AngleAxis(40f * num2, right) * Quaternion.AngleAxis(Side * 22f * num2, forward) * head.rotation;
		}
		float num4 = Mathf.Clamp01(Mathf.Max(Mathf.Min(1f, num), num2));
		if (num4 > 0f)
		{
			Hang(_rig.LUpperArm, _rig.LForeArm, _rig.LHand, -right, forward, num4, 0.2f + _arm * 0.15f);
			Hang(_rig.RUpperArm, _rig.RForeArm, _rig.RHand, right, forward, num4, 0.35f - _arm * 0.15f);
		}
	}

	private void Bend(Transform bone, Vector3 target, Vector3 axis, float share, float w)
	{
		if (!(bone == null))
		{
			Vector3 vector = Vector3.ProjectOnPlane(DriverBody.SkullCentre(_rig) - bone.position, axis);
			Vector3 to = Vector3.ProjectOnPlane(target - bone.position, axis);
			if (!(vector.sqrMagnitude < 1E-06f) && !(to.sqrMagnitude < 1E-06f))
			{
				float angle = Mathf.Clamp(Vector3.SignedAngle(vector, to, axis), -5f, 80f) * share * w;
				bone.rotation = Quaternion.AngleAxis(angle, axis) * bone.rotation;
			}
		}
	}

	private static void Hang(Transform upper, Transform fore, Transform hand, Vector3 outward, Vector3 fwd, float w, float reach)
	{
		if (upper == null || fore == null)
		{
			return;
		}
		Vector3 normalized = (Vector3.down + fwd * reach + outward * 0.1f).normalized;
		Vector3 fromDirection = fore.position - upper.position;
		if (fromDirection.sqrMagnitude > 1E-06f)
		{
			upper.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(fromDirection, normalized), w) * upper.rotation;
		}
		if (!(hand == null))
		{
			Vector3 normalized2 = (Vector3.down + fwd * (reach + 0.25f)).normalized;
			Vector3 fromDirection2 = hand.position - fore.position;
			if (fromDirection2.sqrMagnitude > 1E-06f)
			{
				fore.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(fromDirection2, normalized2), w) * fore.rotation;
			}
		}
	}
}
