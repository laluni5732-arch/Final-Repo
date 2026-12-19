using Bounties;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Districts;

[DefaultExecutionOrder(1000)]
[DisallowMultipleComponent]
public sealed class DriverBody : MonoBehaviour, IDamageable
{
	public const float StartHealth = 60f;

	public const float HeadMultiplier = 3f;

	private Transform _torso;

	private Transform _head;

	private CapsuleCollider _torsoCol;

	private SphereCollider _headCol;

	private int _seed;

	public CityVehicle Vehicle { get; private set; }

	public BountyRig Rig { get; private set; }

	public bool Dead { get; private set; }

	public float DiedAt { get; private set; } = -1f;

	public float Health { get; private set; } = 60f;

	public DeadDriverPose Pose { get; private set; }

	public Transform WoundBone { get; private set; }

	public Vector3 WoundLocal { get; private set; }

	public Vector3 WoundDir { get; private set; }

	public Collider TorsoZone => _torsoCol;

	public Collider HeadZone => _headCol;

	public bool IsAlive
	{
		get
		{
			if (!Dead)
			{
				return Rig != null;
			}
			return false;
		}
	}

	private float Scale
	{
		get
		{
			if (!(Rig != null))
			{
				return 1f;
			}
			return Mathf.Clamp(Rig.HipHeight / 0.95f, 0.6f, 1.6f);
		}
	}

	internal void Init(CityVehicle v, BountyRig rig, int seed)
	{
		Vehicle = v;
		Rig = rig;
		_seed = seed;
		Rigidbody rigidbody = base.gameObject.AddComponent<Rigidbody>();
		rigidbody.isKinematic = true;
		rigidbody.useGravity = false;
		rigidbody.excludeLayers = -1;
		float scale = Scale;
		_torsoCol = Zone("Hit Torso", head: false).gameObject.AddComponent<CapsuleCollider>();
		_torsoCol.direction = 1;
		_torsoCol.radius = 0.17f * scale;
		_torso = _torsoCol.transform;
		_headCol = Zone("Hit Head", head: true).gameObject.AddComponent<SphereCollider>();
		_headCol.radius = 0.12f * scale;
		_head = _headCol.transform;
		Follow();
	}

	private DriverHitZone Zone(string name, bool head)
	{
		GameObject obj = new GameObject(name);
		obj.layer = 9;
		obj.transform.SetParent(base.transform, worldPositionStays: false);
		DriverHitZone driverHitZone = obj.AddComponent<DriverHitZone>();
		driverHitZone.body = this;
		driverHitZone.head = head;
		return driverHitZone;
	}

	private void OnDestroy()
	{
		if (_torso != null)
		{
			Object.Destroy(_torso.gameObject);
		}
		if (_head != null)
		{
			Object.Destroy(_head.gameObject);
		}
	}

	private void LateUpdate()
	{
		Follow();
	}

	private void Follow()
	{
		if (!(Rig == null) && !(Rig.Hips == null) && !(_torso == null) && !(_head == null))
		{
			Vector3 position = Rig.Hips.position;
			Vector3 vector = ((Rig.Neck != null) ? Rig.Neck.position : ((Rig.Head != null) ? Rig.Head.position : (position + base.transform.up * 0.55f)));
			Vector3 vector2 = vector - position;
			float num = vector2.magnitude;
			if (num < 0.05f)
			{
				vector2 = base.transform.up;
				num = 0.55f;
			}
			_torso.SetPositionAndRotation((position + vector) * 0.5f, Quaternion.FromToRotation(Vector3.up, vector2 / num));
			_torsoCol.height = num + _torsoCol.radius * 2f;
			_head.position = SkullCentre(Rig);
		}
	}

	internal static Vector3 SkullCentre(BountyRig rig)
	{
		if (rig == null || rig.Head == null)
		{
			if (!(rig != null) || !(rig.Hips != null))
			{
				return Vector3.zero;
			}
			return rig.Hips.position + Vector3.up * 0.7f;
		}
		Transform transform = ((rig.Neck != null) ? rig.Neck : rig.Chest);
		Vector3 vector = ((transform != null) ? (rig.Head.position - transform.position) : rig.Head.up);
		if (vector.sqrMagnitude < 1E-06f)
		{
			vector = rig.Head.up;
		}
		float num = Mathf.Clamp(rig.HipHeight / 0.95f, 0.6f, 1.6f);
		return rig.Head.position + vector.normalized * 0.09f * num;
	}

	public void TakeDamage(float amount, Vector3 point, Vector3 direction)
	{
		Hit(amount, point, direction, head: false);
	}

	internal void Hit(float amount, Vector3 point, Vector3 dir, bool head)
	{
		if (Rig == null)
		{
			return;
		}
		if (Dead)
		{
			if (amount > 0f)
			{
				BloodFX.Spray(point, dir, 0.35f);
			}
			return;
		}
		if (head)
		{
			amount *= 3f;
		}
		amount = Mathf.Max(0f, amount);
		Health -= amount;
		BloodFX.Spray(point, dir, Mathf.Clamp01(amount / 45f));
		Transform transform = NearestBone(point);
		if (transform != null)
		{
			WoundBone = transform;
			WoundLocal = transform.InverseTransformPoint(point);
			WoundDir = transform.InverseTransformDirection((dir.sqrMagnitude > 1E-06f) ? dir.normalized : (-base.transform.forward));
		}
		if (Health > 0f)
		{
			Rig.Hit(dir, 0.6f);
			PedestrianSystem.Alarm(point);
			return;
		}
		TrafficDrivers instance = TrafficDrivers.Instance;
		if (instance != null)
		{
			instance.OnKilled(this, point, dir, local: true);
		}
		else
		{
			Die(dir);
		}
	}

	private Transform NearestBone(Vector3 p)
	{
		Transform result = null;
		float num = float.MaxValue;
		Transform[] array = new Transform[7] { Rig.Head, Rig.Neck, Rig.Chest, Rig.Spine, Rig.Hips, Rig.LUpperArm, Rig.RUpperArm };
		foreach (Transform transform in array)
		{
			if (!(transform == null))
			{
				float sqrMagnitude = (transform.position - p).sqrMagnitude;
				if (sqrMagnitude < num)
				{
					num = sqrMagnitude;
					result = transform;
				}
			}
		}
		return result;
	}

	internal void Die(Vector3 shotDir)
	{
		if (!Dead)
		{
			Dead = true;
			DiedAt = Time.time;
			Health = 0f;
			Pose = base.gameObject.GetComponent<DeadDriverPose>();
			if (Pose == null)
			{
				Pose = base.gameObject.AddComponent<DeadDriverPose>();
			}
			Pose.Begin(Vehicle, Rig, shotDir, _seed);
		}
	}
}
