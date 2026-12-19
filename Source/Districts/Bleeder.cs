using System.Collections.Generic;
using Bounties;
using UnityEngine;

namespace Districts;

[DisallowMultipleComponent]
public sealed class Bleeder : MonoBehaviour
{
	private sealed class Wound
	{
		public Transform bone;

		public Vector3 local;

		public Vector3 localDir;

		public float severity;

		public bool arterial;
	}

	private struct Segment
	{
		public Transform bone;

		public Transform tip;

		public Vector3 extend;

		public float radius;

		public float arterialChance;
	}

	public const float ShowRadius = 85f;

	public const float HeartFade = 13f;

	public const float MaxLoss = 2.6f;

	private const int MaxWounds = 6;

	private readonly List<Wound> _wounds = new List<Wound>();

	private readonly List<Segment> _segments = new List<Segment>();

	private BountyRig _rig;

	private Corpse _corpse;

	private bool _dead;

	private float _deathAge;

	private float _beatClock;

	private float _echo = -1f;

	private float _oozeClock;

	private float _dripClock;

	private float _poolRetry;

	private float _lost;

	private float _poolBase;

	private float _poolCap;

	private BloodFX.PoolHandle _pool;

	private Vector3 _poolAt;

	private Vector3 _smearFrom;

	private bool _smearing;

	public float Lost => _lost;

	public float Heart
	{
		get
		{
			if (!_dead)
			{
				return 1f;
			}
			return Mathf.Exp((0f - _deathAge) / 13f);
		}
	}

	public bool Dead => _dead;

	public int Wounds => _wounds.Count;

	public float PoolSize
	{
		get
		{
			if (_pool == null || !_pool.Alive)
			{
				return 0f;
			}
			return _pool.Size;
		}
	}

	public static Bleeder For(GameObject go, BountyRig rig)
	{
		if (go == null)
		{
			return null;
		}
		Bleeder bleeder = go.GetComponent<Bleeder>();
		if (bleeder == null)
		{
			bleeder = go.AddComponent<Bleeder>();
		}
		if (bleeder._rig == null && rig != null)
		{
			bleeder.Setup(rig);
		}
		return bleeder;
	}

	private void Setup(BountyRig rig)
	{
		_rig = rig;
		_segments.Clear();
		_poolCap = Random.Range(1.5f, 2.2f);
		if (!(rig == null))
		{
			Seg(rig.Hips, rig.Spine, 0.15f, 0.15f);
			Seg(rig.Spine, rig.Chest, 0.14f, 0.15f);
			Seg(rig.Chest, (rig.Neck != null) ? rig.Neck : rig.Head, 0.15f, 0.3f);
			Seg(rig.Neck, rig.Head, 0.06f, 0.85f);
			if (rig.Head != null)
			{
				Vector3 direction = ((rig.Neck != null) ? (rig.Head.position - rig.Neck.position).normalized : Vector3.up);
				_segments.Add(new Segment
				{
					bone = rig.Head,
					extend = rig.Head.InverseTransformDirection(direction),
					radius = 0.1f,
					arterialChance = 0.55f
				});
			}
			Seg(rig.LUpperArm, rig.LForeArm, 0.055f, 0.3f);
			Seg(rig.LForeArm, rig.LHand, 0.045f, 0.2f);
			Seg(rig.RUpperArm, rig.RForeArm, 0.055f, 0.3f);
			Seg(rig.RForeArm, rig.RHand, 0.045f, 0.2f);
			Seg(rig.LThigh, rig.LShin, 0.085f, 0.5f);
			Seg(rig.LShin, rig.LFoot, 0.06f, 0.15f);
			Seg(rig.RThigh, rig.RShin, 0.085f, 0.5f);
			Seg(rig.RShin, rig.RFoot, 0.06f, 0.15f);
		}
		void Seg(Transform a, Transform b, float r, float art)
		{
			if (a != null)
			{
				_segments.Add(new Segment
				{
					bone = a,
					tip = b,
					radius = r,
					arterialChance = art
				});
			}
		}
	}

	public void AddWound(Vector3 point, Vector3 dir, float severity)
	{
		severity = Mathf.Clamp01(severity);
		if (Nearest(point, out var best, out var onBone))
		{
			Vector3 vector = point - onBone;
			if (vector.sqrMagnitude < 0.0001f)
			{
				vector = -dir;
			}
			vector.Normalize();
			Add(best, onBone + vector * best.radius, vector, severity, Random.value < best.arterialChance);
			if (severity > 0.45f && dir.sqrMagnitude > 0.0001f)
			{
				Add(best, onBone + dir.normalized * best.radius, dir.normalized, severity * 0.7f, arterial: false);
			}
		}
	}

	public void AddCarWounds()
	{
		if (!(_rig == null))
		{
			AddOnBone(_rig.Head, 0.95f, arterial: true);
			AddOnBone((Random.value < 0.5f) ? _rig.LShin : _rig.RShin, 0.6f, arterial: false);
			AddOnBone((_rig.Chest != null) ? _rig.Chest : _rig.Spine, 0.65f, Random.value < 0.35f);
			if (Random.value < 0.55f)
			{
				AddOnBone((Random.value < 0.5f) ? _rig.LThigh : _rig.RThigh, 0.7f, arterial: true);
			}
		}
	}

	private void AddOnBone(Transform bone, float severity, bool arterial)
	{
		if (bone == null)
		{
			return;
		}
		foreach (Segment segment in _segments)
		{
			if (!(segment.bone != bone))
			{
				Vector3 position = segment.bone.position;
				Vector3 vector = Tip(segment);
				Vector3 planeNormal = (((vector - position).sqrMagnitude > 0.0001f) ? (vector - position).normalized : Vector3.up);
				Vector3 vector2 = Vector3.ProjectOnPlane(Random.onUnitSphere, planeNormal);
				if (vector2.sqrMagnitude < 0.01f)
				{
					vector2 = Vector3.ProjectOnPlane(Vector3.up, planeNormal);
				}
				vector2.Normalize();
				Vector3 vector3 = Vector3.Lerp(position, vector, Random.Range(0.3f, 0.7f));
				Add(segment, vector3 + vector2 * segment.radius, vector2, severity, arterial);
				break;
			}
		}
	}

	private void Add(Segment seg, Vector3 worldPoint, Vector3 worldDir, float severity, bool arterial)
	{
		if (_wounds.Count >= 6)
		{
			Wound wound = _wounds[0];
			foreach (Wound wound2 in _wounds)
			{
				if (wound2.severity > wound.severity)
				{
					wound = wound2;
				}
			}
			wound.severity = Mathf.Clamp01(wound.severity + severity * 0.4f);
			wound.arterial |= arterial;
		}
		else
		{
			_wounds.Add(new Wound
			{
				bone = seg.bone,
				local = seg.bone.InverseTransformPoint(worldPoint),
				localDir = seg.bone.InverseTransformDirection(worldDir),
				severity = Mathf.Max(0.15f, severity),
				arterial = arterial
			});
		}
	}

	private bool Nearest(Vector3 p, out Segment best, out Vector3 onBone)
	{
		best = default(Segment);
		onBone = p;
		float num = float.MaxValue;
		foreach (Segment segment in _segments)
		{
			if (!(segment.bone == null))
			{
				Vector3 position = segment.bone.position;
				Vector3 vector = Tip(segment) - position;
				float num2 = ((vector.sqrMagnitude > 0.0001f) ? Mathf.Clamp01(Vector3.Dot(p - position, vector) / vector.sqrMagnitude) : 0f);
				Vector3 vector2 = position + vector * num2;
				float sqrMagnitude = (p - vector2).sqrMagnitude;
				if (sqrMagnitude < num)
				{
					num = sqrMagnitude;
					best = segment;
					onBone = vector2;
				}
			}
		}
		return num < float.MaxValue;
	}

	private static Vector3 Tip(Segment s)
	{
		if (!(s.tip != null))
		{
			return s.bone.position + s.bone.TransformDirection(s.extend) * 0.2f;
		}
		return s.tip.position;
	}

	private bool Where(Wound w, out Vector3 pos, out Vector3 dir)
	{
		if (w.bone == null)
		{
			pos = (dir = default(Vector3));
			return false;
		}
		pos = w.bone.TransformPoint(w.local);
		dir = w.bone.TransformDirection(w.localDir);
		return true;
	}

	public void Die(Corpse corpse)
	{
		if (_dead)
		{
			return;
		}
		_dead = true;
		_corpse = corpse;
		_deathAge = 0f;
		_beatClock = Random.Range(0.15f, 0.35f);
		foreach (Wound wound in _wounds)
		{
			wound.severity = Mathf.Max(wound.severity, 0.5f);
		}
		if (_wounds.Count == 0 && _rig != null)
		{
			AddOnBone((_rig.Chest != null) ? _rig.Chest : _rig.Hips, 0.6f, arterial: false);
		}
	}

	private void Update()
	{
		float deltaTime = Time.deltaTime;
		if (!(deltaTime <= 0f) && (_wounds.Count != 0 || _dead))
		{
			Camera main = Camera.main;
			Vector3 vector = Centre();
			bool show = main == null || (main.transform.position - vector).sqrMagnitude < 7225f;
			if (_dead)
			{
				Bleed(deltaTime, show);
			}
			else
			{
				Drip(deltaTime, show);
			}
		}
	}

	private Vector3 Centre()
	{
		if (!(_rig != null) || !(_rig.Hips != null))
		{
			return base.transform.position;
		}
		return _rig.Hips.position;
	}

	private void Drip(float dt, bool show)
	{
		float num = 0f;
		for (int num2 = _wounds.Count - 1; num2 >= 0; num2--)
		{
			Wound wound = _wounds[num2];
			wound.severity -= dt * 0.022f;
			if (wound.severity <= 0f || wound.bone == null)
			{
				_wounds.RemoveAt(num2);
			}
			else
			{
				num += wound.severity;
			}
		}
		if (num <= 0.01f)
		{
			return;
		}
		_lost += dt * 0.004f * num;
		_oozeClock -= dt;
		if (_oozeClock <= 0f)
		{
			_oozeClock = Random.Range(0.12f, 0.3f) / Mathf.Clamp(num * 2f, 0.4f, 3f);
			if (show && Where(Pick(), out var pos, out var dir))
			{
				BloodFX.Spurt(pos, Vector3.down + dir * 0.35f, 0.45f, Random.Range(1, 3), 0.3f, splat: false);
			}
		}
		_dripClock -= dt;
		if (_dripClock <= 0f)
		{
			_dripClock = Mathf.Lerp(1.4f, 0.32f, Mathf.Clamp01(num)) * Random.Range(0.7f, 1.3f);
			if (show && Where(Pick(), out var pos2, out var dir2))
			{
				BloodFX.Spurt(pos2, Vector3.down + dir2 * 0.2f, 0.25f, 3, 0.2f);
			}
		}
	}

	private void Bleed(float dt, bool show)
	{
		_deathAge += dt;
		float heart = Heart;
		float num = Mathf.Clamp01((2.6f - _lost) / 0.5f);
		if (heart > 0.07f && num > 0f)
		{
			_beatClock -= dt;
			if (_beatClock <= 0f)
			{
				float num2 = Mathf.Lerp(32f, 150f, heart);
				_beatClock += 60f / num2 * Random.Range(0.88f, 1.12f);
				if (_beatClock < 0.1f)
				{
					_beatClock = 0.1f;
				}
				Beat(heart * num, 1f, show);
				_echo = 0.14f;
			}
			if (_echo > 0f)
			{
				_echo -= dt;
				if (_echo <= 0f)
				{
					Beat(heart * num * 0.55f, 0.45f, show);
				}
			}
		}
		float num3 = Mathf.Exp((0f - _deathAge) / 55f) * num;
		if (num3 > 0.03f)
		{
			float num4 = 0f;
			foreach (Wound wound in _wounds)
			{
				num4 += wound.severity;
			}
			_lost += dt * 0.012f * num3 * num4;
			_oozeClock -= dt;
			if (_oozeClock <= 0f)
			{
				_oozeClock = Random.Range(0.06f, 0.16f) / Mathf.Clamp(num3 * num4, 0.15f, 2.5f);
				if (show && Where(Pick(), out var pos, out var dir))
				{
					BloodFX.Spurt(pos + dir * 0.015f, dir * 0.4f + Vector3.down, Mathf.Lerp(0.15f, 0.55f, num3), Random.Range(1, 4), 0.4f, splat: false);
				}
			}
		}
		UpdatePool(dt);
	}

	private void Beat(float strength, float scale, bool show)
	{
		foreach (Wound wound in _wounds)
		{
			float severity = wound.severity;
			float speed = (wound.arterial ? 3.6f : 1.5f) * (0.3f + 0.7f * strength) * scale * Random.Range(0.85f, 1.1f) * Mathf.Lerp(0.6f, 1f, severity);
			int count = Mathf.RoundToInt((3f + 12f * strength * severity) * scale);
			_lost += 0.012f * strength * severity * scale * (wound.arterial ? 1.6f : 1f);
			if (show && Where(wound, out var pos, out var dir))
			{
				Vector3 normalized = (dir + Vector3.up * (wound.arterial ? 0.55f : 0.25f)).normalized;
				bool splat = scale >= 1f && Random.value < 0.1f + 0.4f * strength;
				BloodFX.Spurt(pos + dir * 0.02f, normalized, speed, count, wound.arterial ? 0.12f : 0.22f, splat);
			}
		}
	}

	private Wound Pick()
	{
		float num = 0f;
		foreach (Wound wound in _wounds)
		{
			num += wound.severity;
		}
		float num2 = Random.value * num;
		foreach (Wound wound2 in _wounds)
		{
			num2 -= wound2.severity;
			if (num2 <= 0f)
			{
				return wound2;
			}
		}
		return _wounds[_wounds.Count - 1];
	}

	private void UpdatePool(float dt)
	{
		if (_corpse == null || !_corpse.AtRest)
		{
			Smear();
			return;
		}
		_smearing = false;
		Vector3 vector = PoolCentre();
		Vector3 vector2 = vector - _poolAt;
		vector2.y = 0f;
		if (_pool == null || !_pool.Alive || vector2.sqrMagnitude > 1.6899998f)
		{
			if (_poolRetry > 0f)
			{
				_poolRetry -= dt;
				return;
			}
			BloodFX.PoolHandle poolHandle = BloodFX.StartPool(vector);
			if (poolHandle == null)
			{
				_poolRetry = 1f;
				return;
			}
			_pool = poolHandle;
			_poolAt = vector;
			_poolBase = _lost;
		}
		float num = _lost - _poolBase + Mathf.Min(_poolBase, 0.8f) * 0.45f;
		float target = Mathf.Lerp(0.3f, _poolCap, Mathf.Sqrt(Mathf.Clamp01(num / 1.7f)));
		_pool.Size = Mathf.MoveTowards(_pool.Size, target, dt * 0.16f);
	}

	private Vector3 PoolCentre()
	{
		Vector3 vector = Centre();
		Vector3 zero = Vector3.zero;
		float num = 0f;
		foreach (Wound wound in _wounds)
		{
			if (Where(wound, out var pos, out var _))
			{
				float num2 = wound.severity * (wound.arterial ? 1.5f : 1f);
				zero += pos * num2;
				num += num2;
			}
		}
		if (!(num > 0f))
		{
			return vector;
		}
		return Vector3.Lerp(vector, zero / num, 0.6f);
	}

	private void Smear()
	{
		Transform transform = ((_rig != null) ? _rig.Hips : null);
		Rigidbody rigidbody = ((_corpse != null && _corpse.bodies != null && _corpse.bodies.Count > 0) ? _corpse.bodies[0] : null);
		if (transform == null || rigidbody == null)
		{
			_smearing = false;
			return;
		}
		Vector3 linearVelocity = rigidbody.linearVelocity;
		linearVelocity.y = 0f;
		if (linearVelocity.sqrMagnitude < 0.36f || !Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, out var hitInfo, 0.6f, BloodFX.GroundMask, QueryTriggerInteraction.Ignore))
		{
			_smearing = false;
			return;
		}
		if (!_smearing)
		{
			_smearing = true;
			_smearFrom = hitInfo.point;
			return;
		}
		Vector3 along = hitInfo.point - _smearFrom;
		float magnitude = along.magnitude;
		if (!(magnitude < 0.4f))
		{
			BloodFX.Smear((hitInfo.point + _smearFrom) * 0.5f, along, Random.Range(0.2f, 0.3f), magnitude + 0.15f);
			_smearFrom = hitInfo.point;
		}
	}
}
