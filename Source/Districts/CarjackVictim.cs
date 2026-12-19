using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Districts;

public sealed class CarjackVictim : MonoBehaviour, IDamageable
{
	public enum Stage
	{
		Pulled,
		Thrown,
		Rising,
		Gone
	}

	public CarEntry entry;

	public BountyRig rig;

	public bool dead;

	public DeadDriverPose limp;

	internal Transform woundBone;

	internal Vector3 woundLocal;

	internal Vector3 woundDir;

	private const float StartHealth = 60f;

	private const float BlendTime = 0.6f;

	private Stage _stage;

	private List<Rigidbody> _bodies;

	private float _thrownAt = -1f;

	private float _upAt;

	private float _riseT;

	private float _health = 60f;

	private float _runYaw;

	private float _fromYaw;

	private bool _flinch;

	private bool _struggle;

	private bool _landed;

	private bool _died;

	private bool _posedHooked;

	private Vector3 _carPos;

	private List<(GameObject go, int layer)> _layers;

	private Transform[] _blendBones;

	private Quaternion[] _blendFrom;

	private Vector3 _blendHipsFrom;

	public Stage Current => _stage;

	public List<Rigidbody> Bodies => _bodies;

	public float ThrownAt => _thrownAt;

	public Vector3 CarAtThrow => _carPos;

	public bool IsAlive
	{
		get
		{
			if (!dead && !_died && _stage != Stage.Gone)
			{
				return rig != null;
			}
			return false;
		}
	}

	private void Update()
	{
		if (rig == null)
		{
			Object.Destroy(base.gameObject);
			return;
		}
		switch (_stage)
		{
		case Stage.Pulled:
			Pulled();
			break;
		case Stage.Thrown:
			Down();
			break;
		case Stage.Rising:
			Rise();
			break;
		}
	}

	private void OnDestroy()
	{
		if (_posedHooked && rig != null)
		{
			rig.Posed -= OnPosed;
		}
	}

	private void Pulled()
	{
		if (entry == null)
		{
			Throw();
			return;
		}
		float t = entry.T;
		CarEntry.VictimState victimState = entry.VictimPose(t, rig.HipHeight);
		base.transform.SetPositionAndRotation(victimState.position, victimState.rotation);
		rig.Sit = victimState.sit;
		rig.Down = victimState.down;
		if (dead)
		{
			rig.MoveSpeed = 0f;
			rig.HasLookTarget = false;
			if (limp != null)
			{
				limp.Slump = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(entry.GrabEnd - 0.12f, entry.GrabEnd + 0.2f, t));
				limp.Limp = Mathf.Clamp01(Mathf.InverseLerp(entry.GrabEnd - 0.15f, entry.GrabEnd + 0.1f, t));
			}
		}
		else
		{
			rig.MoveSpeed = victimState.moveSpeed;
			CityPlayerDriver local = CityPlayerDriver.Local;
			rig.HasLookTarget = local != null && t < entry.PullEnd;
			if (rig.HasLookTarget)
			{
				rig.LookTarget = local.transform.position + Vector3.up * 1.6f;
			}
			if (victimState.flinch && !_flinch)
			{
				_flinch = true;
				rig.Hit();
			}
			if (t >= entry.GrabEnd && !_struggle)
			{
				_struggle = true;
				rig.Play(BountyRig.Move.Stagger, entry.PullEnd - entry.GrabEnd + 0.25f, 0.3f);
			}
		}
		if (t >= entry.VictimThrowTime)
		{
			Throw();
		}
	}

	private void Throw()
	{
		CityVehicle cityVehicle = ((entry != null) ? entry.Vehicle : null);
		_carPos = ((cityVehicle != null) ? cityVehicle.transform.position : (base.transform.position + base.transform.forward));
		Vector3 vector = ((entry != null) ? entry.ThrowDirection : (-base.transform.forward));
		vector.y = 0f;
		vector = ((vector.sqrMagnitude > 0.0001f) ? vector.normalized : (-base.transform.forward));
		if (dead)
		{
			DropDead(vector * Random.Range(2.2f, 2.8f) + Vector3.up * 0.5f, (cityVehicle != null) ? cityVehicle.Colliders : null);
			return;
		}
		Vector3 velocity = vector * Random.Range(3.6f, 4.6f) + Vector3.up * Random.Range(1.1f, 1.6f);
		rig.HasLookTarget = false;
		Remember();
		_bodies = HumanRagdoll.Make(rig, velocity, keepLayers: false);
		_thrownAt = Time.time;
		if (_bodies == null || _bodies.Count == 0)
		{
			_bodies = null;
			Restore();
			Run();
			return;
		}
		HumanRagdoll.Ignore(_bodies, (cityVehicle != null) ? cityVehicle.Colliders : null);
		foreach (Rigidbody body in _bodies)
		{
			Transform transform = body.transform;
			if (transform == rig.Chest || transform == rig.Head || transform == rig.LUpperArm || transform == rig.RUpperArm)
			{
				body.linearVelocity += vector * 1.1f;
			}
			else if (transform == rig.LShin || transform == rig.RShin || transform == rig.LFoot || transform == rig.RFoot)
			{
				body.linearVelocity -= vector * 0.6f;
			}
		}
		_bodies[0].angularVelocity = Vector3.Cross(Vector3.up, vector) * Random.Range(2.5f, 4f) + Vector3.up * Random.Range(-2.5f, 2.5f);
		float b = ((entry != null) ? (entry.StartTime + entry.VictimUpTime) : (Time.time + 1.6f));
		_upAt = Mathf.Max(Time.time + 1.3f, b) + Random.Range(-0.2f, 0.5f);
		_stage = Stage.Thrown;
		PedestrianSystem.Alarm(base.transform.position, 25f);
	}

	private void Down()
	{
		Transform hips = rig.Hips;
		if (hips == null || !HumanRagdoll.IsFinite(hips.position) || hips.position.y < -200f)
		{
			Object.Destroy(base.gameObject);
			return;
		}
		float num = Time.time - _thrownAt;
		if (!_landed && num > 0.3f)
		{
			_landed = true;
			BloodFX.Thud(hips.position, 0.3f);
		}
		if (!RunOver())
		{
			bool flag = HumanRagdoll.Still(_bodies, 0.45f);
			if ((Time.time >= _upAt && flag) || Time.time > _upAt + 2.5f)
			{
				GetUp();
			}
		}
	}

	private bool RunOver()
	{
		Vector3 position = rig.Hips.position;
		List<CityVehicle> all = CityVehicle.All;
		for (int i = 0; i < all.Count; i++)
		{
			CityVehicle cityVehicle = all[i];
			if (cityVehicle == null || cityVehicle.Model == null)
			{
				continue;
			}
			Vector3 velocity = cityVehicle.Velocity;
			velocity.y = 0f;
			float magnitude = velocity.magnitude;
			if (magnitude < 3f)
			{
				continue;
			}
			Vector3 vector = cityVehicle.transform.InverseTransformPoint(position);
			if (Mathf.Abs(vector.x) > cityVehicle.Model.HalfWidth + 0.25f || Mathf.Abs(vector.z) > cityVehicle.Model.HalfLength + 0.25f || vector.y < -1f || vector.y > 1.6f)
			{
				continue;
			}
			foreach (Rigidbody body in _bodies)
			{
				if (body != null)
				{
					body.linearVelocity += velocity * 0.6f + Vector3.up * 1.2f;
				}
			}
			HumanRagdoll.Ignore(_bodies, cityVehicle.Colliders);
			BloodFX.Impact(position, velocity, Mathf.Clamp01(magnitude / 16f));
			BloodFX.Thud(position, Mathf.Clamp01(magnitude / 20f));
			if (cityVehicle.State == CityVehicle.Mode.Local)
			{
				CarDamage.Of(cityVehicle).Hit(1f + magnitude * 0.08f, position);
			}
			Die(position, velocity, byCar: true);
			return true;
		}
		return false;
	}

	public void TakeDamage(float amount, Vector3 point, Vector3 direction)
	{
		if (!IsAlive || _stage != Stage.Thrown)
		{
			if (amount > 0f)
			{
				BloodFX.Spray(point, direction, 0.3f);
			}
			return;
		}
		if (rig.Head != null && (point - DriverBody.SkullCentre(rig)).sqrMagnitude < 0.0256f)
		{
			amount *= 3f;
		}
		amount = Mathf.Max(0f, amount);
		_health -= amount;
		BloodFX.Spray(point, direction, Mathf.Clamp01(amount / 45f));
		Bleeder.For(base.gameObject, rig)?.AddWound(point, direction, Mathf.Clamp(amount / 40f, 0.3f, 1f));
		if (_health <= 0f)
		{
			Die(point, direction, byCar: false);
		}
		else
		{
			_upAt += 0.8f;
		}
	}

	private void Die(Vector3 point, Vector3 dir, bool byCar)
	{
		if (!_died)
		{
			_died = true;
			base.gameObject.name = "Dead Pedestrian";
			Lay(base.gameObject, rig, _bodies, null, default(Vector3), default(Vector3), byCar);
			PedestrianSystem.RaiseKilled(point, byCar);
			PedestrianSystem.Alarm(point, 45f);
			_stage = Stage.Gone;
			Object.Destroy(this);
		}
	}

	internal void DropDead(Vector3 velocity, IReadOnlyList<Collider> ignore)
	{
		dead = true;
		if (limp != null)
		{
			Object.Destroy(limp);
			limp = null;
		}
		if (_thrownAt < 0f)
		{
			_thrownAt = Time.time;
		}
		rig.HasLookTarget = false;
		_bodies = HumanRagdoll.Make(rig, velocity, keepLayers: false);
		if (_bodies != null && _bodies.Count > 0)
		{
			HumanRagdoll.Ignore(_bodies, ignore);
			Vector3 vector = new Vector3(velocity.x, 0f, velocity.z);
			if (vector.sqrMagnitude > 0.0001f)
			{
				_bodies[0].angularVelocity = Vector3.Cross(Vector3.up, vector.normalized) * 1.6f;
			}
		}
		else
		{
			rig.Die();
		}
		Lay(base.gameObject, rig, _bodies, woundBone, woundLocal, woundDir, byCar: false);
		BloodFX.Thud(base.transform.position + Vector3.up * 0.3f, 0.25f);
		_stage = Stage.Gone;
		Object.Destroy(this);
	}

	private static void Lay(GameObject go, BountyRig rig, List<Rigidbody> bodies, Transform woundBone, Vector3 woundLocal, Vector3 woundDir, bool byCar)
	{
		Corpse corpse = go.AddComponent<Corpse>();
		corpse.bodies = bodies;
		corpse.hips = ((rig.Hips != null) ? rig.Hips : go.transform);
		Bleeder bleeder = Bleeder.For(go, rig);
		if (!(bleeder == null))
		{
			if (woundBone != null)
			{
				bleeder.AddWound(woundBone.TransformPoint(woundLocal), woundBone.TransformDirection(woundDir), 0.8f);
			}
			if (byCar)
			{
				bleeder.AddCarWounds();
			}
			bleeder.Die(corpse);
		}
	}

	private void GetUp()
	{
		Transform hips = rig.Hips;
		Vector3 vector = HumanRagdoll.GroundUnder(hips.position);
		Transform transform = ((rig.Chest != null) ? rig.Chest : rig.Spine);
		Vector3 vector2 = ((transform != null) ? (transform.position - hips.position) : base.transform.forward);
		vector2.y = 0f;
		Quaternion rotation = ((vector2.sqrMagnitude > 0.01f) ? Quaternion.LookRotation(vector2.normalized, Vector3.up) : base.transform.rotation);
		List<Transform> list = new List<Transform>();
		Transform[] array = new Transform[17]
		{
			rig.Hips, rig.Spine, rig.Chest, rig.Neck, rig.Head, rig.LUpperArm, rig.LForeArm, rig.LHand, rig.RUpperArm, rig.RForeArm,
			rig.RHand, rig.LThigh, rig.LShin, rig.LFoot, rig.RThigh, rig.RShin, rig.RFoot
		};
		foreach (Transform transform2 in array)
		{
			if (transform2 != null && !list.Contains(transform2))
			{
				list.Add(transform2);
			}
		}
		Quaternion rotation2 = hips.rotation;
		_blendHipsFrom = hips.position;
		HumanRagdoll.Remove(_bodies);
		_bodies = null;
		Restore();
		if (SafeSpot.Find(vector, 0.3f, 1.7f, 3f, base.transform, out var feet))
		{
			vector = feet;
		}
		base.transform.SetPositionAndRotation(vector, rotation);
		rig.enabled = true;
		rig.Sit = (rig.Down = 0f);
		rig.MoveSpeed = 0f;
		_blendBones = list.ToArray();
		_blendFrom = new Quaternion[_blendBones.Length];
		for (int j = 0; j < _blendBones.Length; j++)
		{
			_blendFrom[j] = ((_blendBones[j] == hips && hips.parent != null) ? (Quaternion.Inverse(hips.parent.rotation) * rotation2) : _blendBones[j].localRotation);
		}
		if (!_posedHooked)
		{
			rig.Posed += OnPosed;
			_posedHooked = true;
		}
		rig.Play(BountyRig.Move.Stagger, 1.1f, 0.25f);
		_fromYaw = rotation.eulerAngles.y;
		Vector3 vector3 = vector - _carPos;
		vector3.y = 0f;
		_runYaw = ((vector3.sqrMagnitude > 0.01f) ? Quaternion.LookRotation(vector3.normalized, Vector3.up).eulerAngles.y : (_fromYaw + 180f));
		_riseT = 0f;
		_stage = Stage.Rising;
	}

	private void Rise()
	{
		_riseT += Time.deltaTime;
		float num = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.48000002f, 1f, _riseT));
		base.transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(_fromYaw, _runYaw, num), 0f);
		rig.MoveSpeed = num * 2.5f;
		if (_riseT >= 1.05f)
		{
			Run();
		}
	}

	private void OnPosed()
	{
		if (_stage != Stage.Rising || _blendBones == null)
		{
			return;
		}
		float num = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_riseT / 0.6f));
		if (num >= 1f)
		{
			return;
		}
		Transform hips = rig.Hips;
		if (hips != null)
		{
			hips.position = Vector3.Lerp(_blendHipsFrom, hips.position, num);
		}
		for (int i = 0; i < _blendBones.Length; i++)
		{
			if (_blendBones[i] != null)
			{
				_blendBones[i].localRotation = Quaternion.Slerp(_blendFrom[i], _blendBones[i].localRotation, num);
			}
		}
	}

	private void Run()
	{
		if (_posedHooked && rig != null)
		{
			rig.Posed -= OnPosed;
			_posedHooked = false;
		}
		_stage = Stage.Gone;
		base.enabled = false;
		PedestrianSystem.AdoptFleeing(rig, _carPos);
		Object.Destroy(base.gameObject);
	}

	private void Remember()
	{
		_layers = new List<(GameObject, int)>();
		Transform[] componentsInChildren = rig.GetComponentsInChildren<Transform>(includeInactive: true);
		foreach (Transform transform in componentsInChildren)
		{
			_layers.Add((transform.gameObject, transform.gameObject.layer));
		}
	}

	private void Restore()
	{
		if (_layers == null)
		{
			return;
		}
		foreach (var (gameObject, layer) in _layers)
		{
			if (gameObject != null)
			{
				gameObject.layer = layer;
			}
		}
	}
}
