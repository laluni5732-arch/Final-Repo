using System;
using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using GameHUD;
using UnityEngine;
using UnityEngine.Rendering;

namespace Districts;

public sealed class PoliceOfficerUnit : IBountyHunter
{
	public const float MaxHealth = 260f;

	public const float Walk = 1.7f;

	public const float Run = 4.2f;

	public readonly string Name;

	public readonly int Index;

	private readonly PoliceBackupCall _call;

	private readonly BountyRig _rig;

	private readonly GameObject _go;

	private ItemInstance _gun;

	private Light _flash;

	private Quaternion _rFore0;

	private Quaternion _lFore0;

	private Vector3 _vel;

	private Vector3 _push;

	private Vector3 _aimDir;

	private Vector3 _returnTo;

	private float _down01;

	private float _nextPick;

	private float _nextSight;

	private float _nextShot;

	private float _lastShot = -99f;

	private float _flashT;

	private float _aimW;

	private int _shotsLeft;

	private bool _sees;

	private bool _returning;

	private static readonly RaycastHit[] Hits = new RaycastHit[8];

	private static ItemDefinition _sidearm;

	private static Material _tracerMat;

	public float Health { get; private set; } = 260f;

	public bool Down { get; private set; }

	public bool Gone { get; private set; }

	public string Activity { get; private set; } = "Arriving";

	public BountyTarget Target { get; private set; }

	public bool Firing => Time.time - _lastShot < 0.3f;

	private static ItemDefinition Sidearm
	{
		get
		{
			if (_sidearm != null)
			{
				return _sidearm;
			}
			_sidearm = ScriptableObject.CreateInstance<ItemDefinition>();
			_sidearm.name = "Police Sidearm";
			_sidearm.hideFlags = HideFlags.DontSave;
			_sidearm.displayName = "Police Sidearm";
			_sidearm.iconShape = ItemIconShape.Pistol;
			_sidearm.iconTint = new Color(0.32f, 0.5f, 1f);
			return _sidearm;
		}
	}

	public Transform Root { get; }

	public bool Targetable
	{
		get
		{
			if (!Gone && !Down && Root != null)
			{
				return Root.gameObject.activeInHierarchy;
			}
			return false;
		}
	}

	public bool Alive => !Down;

	public float Noticeability => 0.85f;

	public Vector3 EyePosition
	{
		get
		{
			if (!(Root != null))
			{
				return Vector3.zero;
			}
			return Root.position + Vector3.up * 1.62f;
		}
	}

	public Vector3 Velocity => _vel;

	private Vector3 LowReady
	{
		get
		{
			if (!(Root != null))
			{
				return Vector3.down;
			}
			return (Root.forward * 0.62f - Vector3.up * 0.78f).normalized;
		}
	}

	private Vector3 Chest
	{
		get
		{
			if (!(_rig.Chest != null))
			{
				return Root.position + Vector3.up * 1.35f;
			}
			return _rig.Chest.position;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_sidearm = null;
		_tracerMat = null;
	}

	public bool TakeHit(float damage, Vector3 point, Vector3 knockback)
	{
		if (!Targetable || damage <= 0f)
		{
			return false;
		}
		Health -= damage * 0.6f;
		_push += new Vector3(knockback.x, 0f, knockback.z) * 0.6f;
		_rig.Hit();
		if (Health <= 0f)
		{
			GoDown();
		}
		return true;
	}

	private PoliceOfficerUnit(PoliceBackupCall call, int index, string name, Vector3 at, Quaternion rot)
	{
		_call = call;
		Index = index;
		Name = name;
		_go = new GameObject(name);
		Root = _go.transform;
		Root.SetParent(call.transform, worldPositionStays: true);
		Root.SetPositionAndRotation(at, rot);
		_rig = HumanFactory.Create(HumanFactory.Staff(Outfit.Police, 900 + index * 37 + UnityEngine.Random.Range(0, 5000)), Root);
		if (_rig.RForeArm != null)
		{
			_rFore0 = _rig.RForeArm.localRotation;
		}
		if (_rig.LForeArm != null)
		{
			_lFore0 = _rig.LForeArm.localRotation;
		}
		try
		{
			_gun = ItemInstance.Create(Sidearm, Root, _go.layer, castShadows: true, "Sidearm");
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
			_gun = null;
		}
		GameObject gameObject = new GameObject("Muzzle Flash");
		gameObject.transform.SetParent(Root, worldPositionStays: false);
		_flash = gameObject.AddComponent<Light>();
		_flash.type = LightType.Point;
		_flash.range = 6f;
		_flash.intensity = 0f;
		_flash.color = new Color(1f, 0.78f, 0.45f);
		_flash.shadows = LightShadows.None;
		_flash.enabled = false;
		_aimDir = LowReady;
		_shotsLeft = UnityEngine.Random.Range(5, 9);
		_rig.Posed += OnPosed;
		BountyHunters.Register(this);
		MinimapMarker.Add(_go, MinimapIcon.Dot, PoliceDispatch.Blue, "", name, clampToEdge: false, 11f, 4);
		SnapToGround();
	}

	internal static PoliceOfficerUnit Create(PoliceBackupCall call, int index, string name, Vector3 at, Quaternion rot)
	{
		return new PoliceOfficerUnit(call, index, name, at, rot);
	}

	internal void Dispose()
	{
		BountyHunters.Unregister(this);
		if (_rig != null)
		{
			_rig.Posed -= OnPosed;
		}
		_gun?.Destroy();
		_gun = null;
		if (_go != null)
		{
			UnityEngine.Object.Destroy(_go);
		}
	}

	private void GoDown()
	{
		if (!Down)
		{
			Down = true;
			Health = 0f;
			Target = null;
			Activity = "Down";
			PoliceDispatch.Radio(_call.Unit + ": officer down! " + Name + " is hit!", alert: true);
		}
	}

	internal void ReturnTo(Vector3 door)
	{
		_returning = true;
		_returnTo = door;
		Target = null;
		if (Down)
		{
			Down = false;
			Health = 65f;
		}
		Activity = "Heading back to the cruiser";
	}

	internal void GetIn()
	{
		if (!Gone)
		{
			Gone = true;
			BountyHunters.Unregister(this);
			if (_go != null)
			{
				_go.SetActive(value: false);
			}
		}
	}

	internal void Tick(float dt, List<BountyTarget> hostiles, Vector3 player, Vector3 awayFromCar)
	{
		if (Gone || Root == null)
		{
			return;
		}
		_flashT = Mathf.MoveTowards(_flashT, 0f, dt * 20f);
		_flash.enabled = _flashT > 0f;
		_flash.intensity = _flashT * 5f;
		_down01 = Mathf.MoveTowards(_down01, Down ? 1f : 0f, dt * (Down ? 2.6f : 1.1f));
		_rig.Down = Mathf.SmoothStep(0f, 1f, _down01);
		if (Down || _down01 > 0.05f)
		{
			_rig.MoveSpeed = 0f;
			_rig.HasLookTarget = false;
			if (_gun != null)
			{
				_gun.SetVisible(on: false);
			}
			return;
		}
		if (_gun != null)
		{
			_gun.SetVisible(on: true);
		}
		bool flag = false;
		Vector3 goal;
		float speed;
		Vector3 face;
		if (_returning)
		{
			goal = _returnTo;
			speed = 2.21f;
			face = _returnTo - Root.position;
			if (Flat(_returnTo - Root.position).magnitude < 0.7f)
			{
				GetIn();
				return;
			}
		}
		else
		{
			if (Time.time >= _nextPick)
			{
				_nextPick = Time.time + 0.5f;
				Target = Pick(hostiles, player);
			}
			if (Target != null && !Target.IsAlive)
			{
				Target = null;
			}
			if (Target != null && Time.time >= _nextSight)
			{
				_nextSight = Time.time + 0.25f;
				_sees = Visible(EyePosition, Target.ChestPosition, Target.transform);
			}
			if (Target != null)
			{
				Vector3 vector = Flat(Target.transform.position - Root.position);
				float magnitude = vector.magnitude;
				Vector3 vector2 = ((magnitude > 0.01f) ? (vector / magnitude) : Root.forward);
				string text = ((Target.Definition != null) ? Target.Definition.subjectName : "the suspect");
				face = vector2;
				if (!_sees)
				{
					Vector3 vector3 = Vector3.Cross(Vector3.up, Flat(Target.transform.position - player).normalized);
					goal = player + vector3 * ((Index == 0) ? 3.5f : (-3.5f));
					speed = 4.2f;
					Activity = "Moving up on " + text;
				}
				else if (magnitude > 24f)
				{
					goal = Root.position + vector2 * (magnitude - 18f);
					speed = 4.2f;
					Activity = "Closing in on " + text;
					flag = true;
				}
				else if (magnitude < 6f)
				{
					goal = Root.position - vector2 * 3f;
					speed = 1.7f;
					Activity = "Backing off from " + text;
					flag = true;
				}
				else
				{
					goal = Root.position;
					speed = 0f;
					Activity = "Engaging " + text;
					flag = true;
				}
			}
			else
			{
				Vector3 vector4 = player + Quaternion.Euler(0f, (Index == 0) ? (-70f) : 70f, 0f) * awayFromCar * 3.2f;
				goal = vector4;
				float magnitude2 = Flat(vector4 - Root.position).magnitude;
				speed = ((magnitude2 > 7f) ? 4.2f : 1.7f);
				face = ((magnitude2 > 1f) ? (vector4 - Root.position) : (Quaternion.Euler(0f, (Index == 0) ? (-35f) : 35f, 0f) * awayFromCar));
				Activity = "Covering you";
			}
		}
		Move(goal, speed, face, dt);
		_aimW = Mathf.MoveTowards(_aimW, flag ? 1f : 0f, dt * 4f);
		Vector3 vector5 = ((flag && Target != null) ? (Target.ChestPosition - Chest).normalized : LowReady);
		_aimDir = Vector3.Slerp(_aimDir, vector5, dt * 9f);
		_rig.HasLookTarget = true;
		_rig.LookTarget = ((Target != null) ? Target.HeadPosition : (player + Vector3.up * 1.5f));
		if (flag && _sees && Target != null && Time.time >= _nextShot && Vector3.Angle(_aimDir, vector5) < 12f)
		{
			Fire();
		}
	}

	private BountyTarget Pick(List<BountyTarget> hostiles, Vector3 player)
	{
		if (hostiles == null)
		{
			return null;
		}
		BountyTarget bountyTarget = null;
		float num = float.MaxValue;
		foreach (BountyTarget hostile in hostiles)
		{
			if (hostile == null || !hostile.IsAlive)
			{
				continue;
			}
			float magnitude = Flat(hostile.transform.position - player).magnitude;
			if (hostile.Engaged || !(magnitude > 28f))
			{
				float num2 = Flat(hostile.transform.position - Root.position).magnitude;
				if (hostile == Target)
				{
					num2 -= 5f;
				}
				if (num2 < num)
				{
					num = num2;
					bountyTarget = hostile;
				}
			}
		}
		if (!(bountyTarget != null) || !(num < 55f))
		{
			return null;
		}
		return bountyTarget;
	}

	private void Fire()
	{
		if (_shotsLeft <= 0)
		{
			_shotsLeft = UnityEngine.Random.Range(6, 10);
			_nextShot = Time.time + 1.7f;
			return;
		}
		_shotsLeft--;
		_nextShot = Time.time + UnityEngine.Random.Range(0.7f, 1.3f);
		_lastShot = Time.time;
		Vector3 vector = ((_gun != null) ? _gun.MuzzlePosition : (EyePosition - Vector3.up * 0.3f + Root.forward * 0.6f));
		Vector3 vector2 = Target.ChestPosition + UnityEngine.Random.insideUnitSphere * 0.25f;
		float value = Vector3.Distance(vector, vector2);
		bool flag = UnityEngine.Random.value < Mathf.Lerp(0.7f, 0.3f, Mathf.InverseLerp(8f, 40f, value));
		Vector3 vector3 = (flag ? vector2 : (vector2 + UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(0.7f, 1.6f) + (vector2 - vector).normalized * 6f));
		Vector3 normalized = (vector3 - vector).normalized;
		if (Physics.Linecast(vector, vector3, out var hitInfo, int.MaxValue, QueryTriggerInteraction.Ignore))
		{
			vector3 = hitInfo.point;
			flag = hitInfo.collider.transform.IsChildOf(Target.transform);
		}
		if (flag)
		{
			float officerDamage = PoliceDispatch.OfficerDamage;
			if (Target.IsRemote)
			{
				Target.TakeDamage(officerDamage, vector3, normalized);
			}
			else
			{
				Target.ApplyNetworkDamage(officerDamage, vector3, normalized, this);
			}
		}
		_flashT = 1f;
		_flash.transform.position = vector;
		BountyFX.Sound(HUDAudio.Shot, vector, 0.75f, UnityEngine.Random.Range(1.05f, 1.2f));
		Tracer(vector, vector3);
	}

	private void Move(Vector3 goal, float speed, Vector3 face, float dt)
	{
		Vector3 vector = Flat(goal - Root.position);
		float magnitude = vector.magnitude;
		if (magnitude < 0.35f || speed <= 0f)
		{
			_vel = Vector3.Lerp(_vel, Vector3.zero, dt * 8f);
		}
		else
		{
			Vector3 vector2 = Steer(vector / magnitude);
			float num = Mathf.Min(speed, magnitude * 2.2f + 0.4f);
			_vel = Vector3.Lerp(_vel, vector2 * num, dt * 6f);
		}
		Root.position += (_vel + _push) * dt;
		_push = Vector3.MoveTowards(_push, Vector3.zero, dt * 14f);
		SnapToGround();
		face = Flat(face);
		if (face.sqrMagnitude > 0.0001f)
		{
			Root.rotation = Quaternion.RotateTowards(Root.rotation, Quaternion.LookRotation(face.normalized, Vector3.up), 420f * dt);
		}
		float magnitude2 = _vel.magnitude;
		_rig.MoveSpeed = magnitude2;
		_rig.MoveSign = ((Vector3.Dot(_vel, Root.forward) < -0.2f) ? (-1f) : 1f);
	}

	private Vector3 Steer(Vector3 want)
	{
		Vector3 o = Root.position + Vector3.up * 0.55f;
		float[] array = new float[7] { 0f, 35f, -35f, 70f, -70f, 110f, -110f };
		foreach (float y in array)
		{
			Vector3 vector = Quaternion.Euler(0f, y, 0f) * want;
			if (!BlockedBy(o, vector, 1.1f))
			{
				return vector;
			}
		}
		return want;
	}

	private static bool BlockedBy(Vector3 o, Vector3 d, float len)
	{
		int num = Physics.RaycastNonAlloc(o, d, Hits, len, int.MaxValue, QueryTriggerInteraction.Ignore);
		Transform transform = ((CityPlayerController.Active != null) ? CityPlayerController.Active.transform : null);
		for (int i = 0; i < num; i++)
		{
			Transform transform2 = Hits[i].collider.transform;
			if ((!(transform != null) || !transform2.IsChildOf(transform)) && !(transform2.GetComponentInParent<BountyTarget>() != null))
			{
				return true;
			}
		}
		return false;
	}

	private void SnapToGround()
	{
		Vector3 origin = Root.position + Vector3.up * 1.1f;
		int num = Physics.RaycastNonAlloc(origin, Vector3.down, Hits, 3f, int.MaxValue, QueryTriggerInteraction.Ignore);
		float num2 = float.MaxValue;
		Transform transform = ((CityPlayerController.Active != null) ? CityPlayerController.Active.transform : null);
		for (int i = 0; i < num; i++)
		{
			Transform transform2 = Hits[i].collider.transform;
			if ((!(transform != null) || !transform2.IsChildOf(transform)) && !(transform2.GetComponentInParent<BountyTarget>() != null) && !(transform2.GetComponentInParent<CityVehicle>() != null) && Hits[i].distance < num2)
			{
				num2 = Hits[i].distance;
			}
		}
		if (num2 < float.MaxValue)
		{
			Root.position = new Vector3(Root.position.x, origin.y - num2, Root.position.z);
		}
	}

	private static bool Visible(Vector3 from, Vector3 to, Transform target)
	{
		if (!Physics.Linecast(from, to, out var hitInfo, int.MaxValue, QueryTriggerInteraction.Ignore))
		{
			return true;
		}
		return hitInfo.collider.transform.IsChildOf(target);
	}

	private static Vector3 Flat(Vector3 v)
	{
		v.y = 0f;
		return v;
	}

	private void OnPosed()
	{
		if (_gun != null && !Down && !Gone && !(_down01 > 0.05f))
		{
			Vector3 up = Vector3.up;
			Vector3 vector = ((_aimDir.sqrMagnitude > 0.01f) ? _aimDir.normalized : LowReady);
			if (_rig.RForeArm != null)
			{
				_rig.RForeArm.localRotation = _rFore0;
			}
			if (_rig.LForeArm != null)
			{
				_rig.LForeArm.localRotation = _lFore0;
			}
			float num = ArmLength(_rig.RUpperArm, _rig.RForeArm, _rig.RHand);
			Vector3 vector2 = Vector3.Cross(up, vector).normalized;
			if (vector2.sqrMagnitude < 0.01f)
			{
				vector2 = Root.right;
			}
			Vector3 vector3 = Chest + vector * num * Mathf.Lerp(0.62f, 0.8f, _aimW) + Root.right * 0.03f - up * Mathf.Lerp(0.1f, 0.06f, _aimW);
			PointArm(_rig.RUpperArm, _rig.RHand, vector3);
			PointArm(_rig.LUpperArm, _rig.LHand, vector3 - vector2 * 0.04f - vector * 0.04f);
			if (!(_rig.RHand == null))
			{
				Quaternion quaternion = Quaternion.LookRotation(vector, up);
				Vector3 vector4 = _rig.RHand.position + vector * 0.05f;
				_gun.Root.rotation = quaternion;
				_gun.Root.position = vector4 - quaternion * _gun.Model.right.point;
				_gun.Root.localScale = Vector3.one;
			}
		}
	}

	private static float ArmLength(Transform upper, Transform fore, Transform hand)
	{
		if (upper == null || fore == null || hand == null)
		{
			return 0.55f;
		}
		return Vector3.Distance(upper.position, fore.position) + Vector3.Distance(fore.position, hand.position);
	}

	private static void PointArm(Transform upper, Transform hand, Vector3 target)
	{
		if (!(upper == null) && !(hand == null))
		{
			Vector3 fromDirection = hand.position - upper.position;
			Vector3 toDirection = target - upper.position;
			if (!(fromDirection.sqrMagnitude < 1E-06f) && !(toDirection.sqrMagnitude < 1E-06f))
			{
				upper.rotation = Quaternion.FromToRotation(fromDirection, toDirection) * upper.rotation;
			}
		}
	}

	private void Tracer(Vector3 from, Vector3 to)
	{
		if (_tracerMat == null)
		{
			_tracerMat = new Material(Shader.Find("Sprites/Default"))
			{
				hideFlags = HideFlags.DontSave
			};
		}
		GameObject obj = new GameObject("Police Tracer")
		{
			hideFlags = HideFlags.DontSave
		};
		LineRenderer lineRenderer = obj.AddComponent<LineRenderer>();
		lineRenderer.sharedMaterial = _tracerMat;
		lineRenderer.positionCount = 2;
		lineRenderer.useWorldSpace = true;
		lineRenderer.numCapVertices = 2;
		lineRenderer.shadowCastingMode = ShadowCastingMode.Off;
		lineRenderer.receiveShadows = false;
		lineRenderer.SetPosition(0, from);
		lineRenderer.SetPosition(1, to);
		lineRenderer.startWidth = 0.022f;
		lineRenderer.endWidth = 0.008f;
		lineRenderer.startColor = new Color(1f, 0.95f, 0.8f, 0.9f);
		lineRenderer.endColor = new Color(1f, 0.7f, 0.35f, 0.5f);
		UnityEngine.Object.Destroy(obj, 0.06f);
	}
}
