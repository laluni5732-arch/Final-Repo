using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bounties;

public class BountyRig : MonoBehaviour
{
	public enum Move
	{
		None,
		Attack,
		Slam,
		Roar,
		Crouch,
		Leap,
		Spit,
		Stagger,
		Hook,
		Uppercut,
		Kick,
		Combo,
		Taunt,
		Stomp,
		Swipe
	}

	public Transform Root;

	public float MoveSpeed;

	public float MoveSign = 1f;

	public float Stride = 0.9f;

	public float Hunch = 6f;

	public Vector3 LookTarget;

	public bool HasLookTarget;

	public float Sit;

	public float Straddle;

	public float Down;

	public bool AlwaysPose;

	public bool Expressive;

	public bool Beastly;

	public float Combat;

	public Transform Hips;

	public Transform Spine;

	public Transform Chest;

	public Transform Neck;

	public Transform Head;

	public Transform LUpperArm;

	public Transform LForeArm;

	public Transform LHand;

	public Transform RUpperArm;

	public Transform RForeArm;

	public Transform RHand;

	public Transform LThigh;

	public Transform LShin;

	public Transform LFoot;

	public Transform RThigh;

	public Transform RShin;

	public Transform RFoot;

	private Animator _animator;

	private bool _useAnimator;

	private bool _ready;

	private readonly HashSet<string> _params = new HashSet<string>();

	private Transform[] _bones;

	private Quaternion[] _rest;

	private Vector3 _hipsRestPos;

	private Vector3 _modelRestPos;

	private Quaternion _modelRestRot;

	private float _hipH = 1f;

	private float _phase;

	private float _moveW;

	private float _hitT;

	private float _deadT = -1f;

	private float _time;

	private Move _move;

	private float _moveStart;

	private float _moveDur = 1f;

	private float _impact = 0.5f;

	private float _side = 1f;

	private float _combatW;

	private float _turnW;

	private float _lastYaw;

	private float _hitStrength = 0.6f;

	private Vector3 _hitLocal;

	private int _deathStyle;

	private float _deathSide = 1f;

	private int _fidget = -1;

	private float _fidgetStart;

	private float _fidgetDur;

	private float _nextFidget = 4f;

	private bool _yawInit;

	private Renderer[] _bodyRenderers;

	private float _pendingDt;

	private int _slot = -1;

	private static int _nextSlot;

	public float HipHeight => _hipH;

	public bool IsHumanoid
	{
		get
		{
			if (Hips != null && LThigh != null && RThigh != null && LShin != null && RShin != null && LUpperArm != null && RUpperArm != null && LForeArm != null)
			{
				return RForeArm != null;
			}
			return false;
		}
	}

	public bool IsDead => _deadT >= 0f;

	public bool UsesAnimator => _useAnimator;

	public event Action<Move, float, float> Played;

	public event Action Posed;

	public void Init(Transform root, RuntimeAnimatorController controller)
	{
		Root = ((root != null) ? root : base.transform.parent);
		_animator = GetComponentInChildren<Animator>();
		FindBones();
		_modelRestPos = base.transform.localPosition;
		_modelRestRot = base.transform.localRotation;
		if (controller != null && _animator != null)
		{
			_animator.runtimeAnimatorController = controller;
			_animator.applyRootMotion = false;
			_animator.enabled = true;
			AnimatorControllerParameter[] parameters = _animator.parameters;
			foreach (AnimatorControllerParameter animatorControllerParameter in parameters)
			{
				_params.Add(animatorControllerParameter.name);
			}
			_useAnimator = true;
			_ready = true;
			return;
		}
		if (_animator != null)
		{
			_animator.enabled = false;
		}
		List<Transform> list = new List<Transform>();
		Transform[] array = new Transform[17]
		{
			Hips, Spine, Chest, Neck, Head, LUpperArm, LForeArm, LHand, RUpperArm, RForeArm,
			RHand, LThigh, LShin, LFoot, RThigh, RShin, RFoot
		};
		foreach (Transform transform in array)
		{
			if (transform != null && !list.Contains(transform))
			{
				list.Add(transform);
			}
		}
		_bones = list.ToArray();
		_rest = new Quaternion[_bones.Length];
		for (int j = 0; j < _bones.Length; j++)
		{
			_rest[j] = _bones[j].localRotation;
		}
		if (Hips != null)
		{
			_hipsRestPos = Hips.localPosition;
			_hipH = Mathf.Max(0.3f, Hips.position.y - Root.position.y);
		}
		_ready = true;
	}

	private void FindBones()
	{
		bool human = _animator != null && _animator.avatar != null && _animator.avatar.isHuman;
		Hips = B(HumanBodyBones.Hips, new string[3] { "Hips", "pelvis", "Pelvis" });
		Spine = B(HumanBodyBones.Spine, new string[3] { "Spine", "spine_01", "Spine01" });
		Chest = B(HumanBodyBones.UpperChest, new string[3] { "Spine2", "spine_03", "UpperChest" });
		if (Chest == null)
		{
			Chest = B(HumanBodyBones.Chest, new string[3] { "Spine1", "spine_02", "Chest" });
		}
		Neck = B(HumanBodyBones.Neck, new string[2] { "Neck", "neck_01" });
		Head = B(HumanBodyBones.Head, new string[2] { "Head", "head" });
		LUpperArm = B(HumanBodyBones.LeftUpperArm, new string[4] { "LeftArm", "upperarm_l", "LeftUpperArm", "L_UpperArm" });
		LForeArm = B(HumanBodyBones.LeftLowerArm, new string[4] { "LeftForeArm", "lowerarm_l", "LeftLowerArm", "L_Forearm" });
		LHand = B(HumanBodyBones.LeftHand, new string[3] { "LeftHand", "hand_l", "L_Hand" });
		RUpperArm = B(HumanBodyBones.RightUpperArm, new string[4] { "RightArm", "upperarm_r", "RightUpperArm", "R_UpperArm" });
		RForeArm = B(HumanBodyBones.RightLowerArm, new string[4] { "RightForeArm", "lowerarm_r", "RightLowerArm", "R_Forearm" });
		RHand = B(HumanBodyBones.RightHand, new string[3] { "RightHand", "hand_r", "R_Hand" });
		LThigh = B(HumanBodyBones.LeftUpperLeg, new string[4] { "LeftUpLeg", "thigh_l", "LeftUpperLeg", "L_Thigh" });
		LShin = B(HumanBodyBones.LeftLowerLeg, new string[4] { "LeftLeg", "calf_l", "LeftLowerLeg", "L_Calf" });
		LFoot = B(HumanBodyBones.LeftFoot, new string[3] { "LeftFoot", "foot_l", "L_Foot" });
		RThigh = B(HumanBodyBones.RightUpperLeg, new string[4] { "RightUpLeg", "thigh_r", "RightUpperLeg", "R_Thigh" });
		RShin = B(HumanBodyBones.RightLowerLeg, new string[4] { "RightLeg", "calf_r", "RightLowerLeg", "R_Calf" });
		RFoot = B(HumanBodyBones.RightFoot, new string[3] { "RightFoot", "foot_r", "R_Foot" });
		Transform B(HumanBodyBones hb, string[] names)
		{
			if (human)
			{
				Transform boneTransform = _animator.GetBoneTransform(hb);
				if (boneTransform != null)
				{
					return boneTransform;
				}
			}
			return FindByName(base.transform, names);
		}
	}

	private static Transform FindByName(Transform root, string[] names)
	{
		Stack<Transform> stack = new Stack<Transform>();
		stack.Push(root);
		while (stack.Count > 0)
		{
			Transform transform = stack.Pop();
			string text = transform.name;
			int num = text.LastIndexOf(':');
			if (num >= 0)
			{
				text = text.Substring(num + 1);
			}
			foreach (string b in names)
			{
				if (string.Equals(text, b, StringComparison.OrdinalIgnoreCase))
				{
					return transform;
				}
			}
			for (int j = 0; j < transform.childCount; j++)
			{
				stack.Push(transform.GetChild(j));
			}
		}
		return null;
	}

	public void Play(Move move, float duration, float impact = 0.5f)
	{
		_move = move;
		_moveStart = Time.time;
		_moveDur = Mathf.Max(0.05f, duration);
		_impact = Mathf.Clamp01(impact);
		if (move == Move.Attack)
		{
			_side = 0f - _side;
		}
		if (_useAnimator)
		{
			switch (move)
			{
			case Move.Attack:
				Trigger("Attack");
				break;
			default:
				if (_params.Contains("AbilityIndex"))
				{
					_animator.SetInteger("AbilityIndex", (int)move);
				}
				Trigger("Ability");
				break;
			case Move.None:
				break;
			}
		}
		this.Played?.Invoke(move, duration, impact);
	}

	public void Stop()
	{
		_move = Move.None;
	}

	public void Hit()
	{
		Hit(Vector3.zero, 0.6f);
	}

	public void Hit(Vector3 worldDirection, float strength)
	{
		_hitT = 1f;
		_hitStrength = Mathf.Clamp(strength, 0.2f, 1f);
		_hitLocal = Vector3.zero;
		if (Root != null && worldDirection.sqrMagnitude > 1E-06f)
		{
			Vector3 vector = Root.InverseTransformDirection(worldDirection);
			vector.y = 0f;
			if (vector.sqrMagnitude > 1E-06f)
			{
				_hitLocal = vector.normalized;
			}
		}
		if (_useAnimator)
		{
			Trigger("Hit");
		}
	}

	public void Die()
	{
		Die(Vector3.zero);
	}

	public void Die(Vector3 killingBlow)
	{
		if (_deadT >= 0f)
		{
			return;
		}
		_deadT = 0f;
		_move = Move.None;
		_deathStyle = 0;
		if (Expressive)
		{
			Vector3 vector = ((Root != null && killingBlow.sqrMagnitude > 1E-06f) ? Root.InverseTransformDirection(killingBlow) : Vector3.zero);
			vector.y = 0f;
			if (vector.sqrMagnitude < 0.0001f)
			{
				_deathStyle = UnityEngine.Random.Range(0, 3);
			}
			else
			{
				vector.Normalize();
				if (vector.z > 0.35f)
				{
					_deathStyle = 1;
				}
				else if (Mathf.Abs(vector.x) > 0.6f)
				{
					_deathStyle = 2;
				}
				else
				{
					_deathStyle = ((!(UnityEngine.Random.value < 0.7f)) ? (1 + UnityEngine.Random.Range(0, 2)) : 0);
				}
				_deathSide = ((Mathf.Abs(vector.x) > 0.1f) ? Mathf.Sign(vector.x) : ((UnityEngine.Random.value < 0.5f) ? (-1f) : 1f));
			}
			if (Mathf.Abs(vector.x) <= 0.1f)
			{
				_deathSide = ((UnityEngine.Random.value < 0.5f) ? (-1f) : 1f);
			}
		}
		if (_useAnimator && _params.Contains("Dead"))
		{
			_animator.SetBool("Dead", value: true);
		}
	}

	private void Trigger(string p)
	{
		if (_animator != null && _params.Contains(p))
		{
			_animator.SetTrigger(p);
		}
	}

	private void Update()
	{
		if (_useAnimator && _animator != null && _params.Contains("Speed"))
		{
			_animator.SetFloat("Speed", MoveSpeed);
		}
	}

	private void LateUpdate()
	{
		if (!_ready || _useAnimator)
		{
			if (_useAnimator && _deadT >= 0f && !_params.Contains("Dead"))
			{
				FallOver(Time.deltaTime);
			}
			return;
		}
		float num = Time.deltaTime + _pendingDt;
		if (!AlwaysPose && !ShouldPose())
		{
			_pendingDt = Mathf.Min(num, 2f);
			return;
		}
		_pendingDt = 0f;
		Apply(num);
	}

	private bool ShouldPose()
	{
		if (_slot < 0)
		{
			_slot = _nextSlot++ % 60;
		}
		int num = Time.frameCount + _slot;
		bool flag = false;
		bool flag2 = false;
		if (_bodyRenderers != null)
		{
			Renderer[] bodyRenderers = _bodyRenderers;
			foreach (Renderer renderer in bodyRenderers)
			{
				if (!(renderer == null))
				{
					flag = true;
					if (renderer.isVisible)
					{
						flag2 = true;
						break;
					}
				}
			}
		}
		if (!flag)
		{
			_bodyRenderers = GetComponentsInChildren<Renderer>(includeInactive: true);
			return true;
		}
		if (!flag2)
		{
			return num % 15 == 0;
		}
		Camera main = Camera.main;
		if (main == null)
		{
			return true;
		}
		float sqrMagnitude = (main.transform.position - base.transform.position).sqrMagnitude;
		int num2 = ((sqrMagnitude > 8100f) ? 4 : ((!(sqrMagnitude > 2025f)) ? 1 : 2));
		if (num2 != 1)
		{
			return num % num2 == 0;
		}
		return true;
	}

	public void ApplyNow()
	{
		if (_ready && !_useAnimator)
		{
			Apply(0f);
		}
	}

	private void Apply(float dt)
	{
		if (Root == null)
		{
			return;
		}
		_time += dt;
		base.transform.localRotation = _modelRestRot;
		base.transform.localPosition = _modelRestPos;
		for (int i = 0; i < _bones.Length; i++)
		{
			_bones[i].localRotation = _rest[i];
		}
		if (Hips != null)
		{
			Hips.localPosition = _hipsRestPos;
		}
		if (!IsHumanoid)
		{
			FallOver(dt);
			return;
		}
		float num = ((_deadT >= 0f) ? 0f : MoveSpeed);
		_moveW = Mathf.MoveTowards(_moveW, Mathf.Clamp01(num / 1.1f), dt * 4f);
		float num2 = Mathf.Clamp01((num - 2.6f) / 3f);
		float y = Root.eulerAngles.y;
		if (!_yawInit)
		{
			_lastYaw = y;
			_yawInit = true;
		}
		float f = ((dt > 1E-05f) ? (Mathf.DeltaAngle(_lastYaw, y) / dt) : 0f);
		_lastYaw = y;
		float target = ((Expressive && _deadT < 0f && Sit <= 0f && Straddle <= 0f && Down <= 0f) ? (Mathf.Clamp01((Mathf.Abs(f) - 35f) / 110f) * (1f - Mathf.Clamp01(num / 1.2f))) : 0f);
		_turnW = Mathf.MoveTowards(_turnW, target, dt * 5f);
		float num3 = Mathf.Max(_moveW, _turnW * 0.5f);
		_phase += dt * (num + _turnW * 1.6f) / Mathf.Max(0.25f, Stride) * MathF.PI * ((MoveSign < 0f) ? (-1f) : 1f);
		float num4 = Mathf.Sin(_phase);
		float num5 = Mathf.Cos(_phase);
		float num6 = Mathf.Lerp(26f, 40f, num2) * num3;
		float num7 = Mathf.Lerp(38f, 78f, num2) * num3;
		float num8 = Mathf.Lerp(20f, 42f, num2) * _moveW;
		Vector3 down = Vector3.down;
		Vector3 thighL = Pitch(down, num6 * num4 + 4f);
		Vector3 thighR = Pitch(down, (0f - num6) * num4 + 4f);
		Vector3 shinL = Pitch(thighL, 0f - (num7 * Mathf.Max(0f, num5) + 8f));
		Vector3 shinR = Pitch(thighR, 0f - (num7 * Mathf.Max(0f, 0f - num5) + 8f));
		float num9 = Mathf.Sin(_time * 1.7f);
		Vector3 armL = Pitch(new Vector3(-0.26f - num9 * 0.01f, -1f, 0.05f).normalized, num8 * (0f - num4));
		Vector3 armR = Pitch(new Vector3(0.26f + num9 * 0.01f, -1f, 0.05f).normalized, num8 * num4);
		Vector3 foreL = Pitch(armL, 16f + 18f * _moveW + Mathf.Max(0f, 0f - num4) * num8 * 0.7f);
		Vector3 foreR = Pitch(armR, 16f + 18f * _moveW + Mathf.Max(0f, num4) * num8 * 0.7f);
		float lean = Hunch + Mathf.Lerp(3f, 14f, num2) * _moveW + num9 * 1.2f;
		float twist = 7f * _moveW * num4;
		float hipDrop = (Mathf.Abs(num4) * 0.035f - 0.02f) * _hipH * _moveW;
		float headPitch = 0f;
		float headYaw = 0f;
		float headRoll = 0f;
		float roll = 0f;
		float hipSide = 0f;
		bool flag = _deadT < 0f && Sit <= 0f && Straddle <= 0f && Down <= 0f;
		_combatW = Mathf.MoveTowards(_combatW, (Expressive && flag) ? Mathf.Clamp01(Combat) : 0f, dt * 2.5f);
		if (Expressive && flag)
		{
			ExpressivePose(dt, num2, num9, ref thighL, ref thighR, ref shinL, ref shinR, ref armL, ref armR, ref foreL, ref foreR, ref lean, ref twist, ref hipDrop, ref hipSide, ref roll, ref headPitch, ref headYaw, ref headRoll);
		}
		if (Sit > 0f)
		{
			float num10 = Mathf.Clamp01(Sit);
			thighL = Vector3.Slerp(thighL, Pitch(down, 84f) + Vector3.left * 0.08f, num10).normalized;
			thighR = Vector3.Slerp(thighR, Pitch(down, 84f) + Vector3.right * 0.08f, num10).normalized;
			shinL = Vector3.Slerp(shinL, Pitch(down, 14f), num10);
			shinR = Vector3.Slerp(shinR, Pitch(down, 14f), num10);
			armL = Vector3.Slerp(armL, new Vector3(-0.2f, -0.85f, 0.45f).normalized, num10);
			armR = Vector3.Slerp(armR, new Vector3(0.2f, -0.85f, 0.45f).normalized, num10);
			foreL = Vector3.Slerp(foreL, new Vector3(0.05f, -0.25f, 1f).normalized, num10);
			foreR = Vector3.Slerp(foreR, new Vector3(-0.05f, -0.25f, 1f).normalized, num10);
			lean = Mathf.Lerp(lean, -12f, num10);
			twist *= 1f - num10;
			hipDrop *= 1f - num10;
		}
		if (Straddle > 0f)
		{
			float num11 = Mathf.Clamp01(Straddle);
			thighL = Vector3.Slerp(thighL, (Pitch(down, 58f) + Vector3.left * 0.36f).normalized, num11);
			thighR = Vector3.Slerp(thighR, (Pitch(down, 58f) + Vector3.right * 0.36f).normalized, num11);
			shinL = Vector3.Slerp(shinL, (Pitch(down, -32f) + Vector3.left * 0.12f).normalized, num11);
			shinR = Vector3.Slerp(shinR, (Pitch(down, -32f) + Vector3.right * 0.12f).normalized, num11);
			armL = Vector3.Slerp(armL, new Vector3(-0.25f, -0.55f, 0.8f).normalized, num11);
			armR = Vector3.Slerp(armR, new Vector3(0.25f, -0.55f, 0.8f).normalized, num11);
			foreL = Vector3.Slerp(foreL, new Vector3(0.1f, -0.35f, 1f).normalized, num11);
			foreR = Vector3.Slerp(foreR, new Vector3(-0.1f, -0.35f, 1f).normalized, num11);
			lean = Mathf.Lerp(lean, 30f, num11);
			twist *= 1f - num11;
			hipDrop *= 1f - num11;
		}
		if (_move != Move.None && _deadT < 0f)
		{
			float num12 = (Time.time - _moveStart) / _moveDur;
			if (num12 >= 1f)
			{
				_move = Move.None;
			}
			else
			{
				float num13 = Mathf.Clamp01(num12 / 0.12f) * Mathf.Clamp01((1f - num12) / 0.25f);
				float num14 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_impact - 0.1f, _impact + 0.06f, num12));
				switch (_move)
				{
				case Move.Attack:
				{
					float side = _side;
					Vector3 normalized5 = new Vector3(side * 0.55f, 0.75f, -0.35f).normalized;
					Vector3 normalized6 = new Vector3((0f - side) * 0.2f, -0.35f, 1f).normalized;
					Vector3 normalized7 = new Vector3(side * 0.2f, 0.95f, 0.35f).normalized;
					Vector3 normalized8 = new Vector3((0f - side) * 0.1f, -0.25f, 1f).normalized;
					Vector3 b3 = Vector3.Slerp(normalized5, normalized6, num14);
					Vector3 b4 = Vector3.Slerp(normalized7, normalized8, num14);
					if (side > 0f)
					{
						armR = Vector3.Slerp(armR, b3, num13);
						foreR = Vector3.Slerp(foreR, b4, num13);
					}
					else
					{
						armL = Vector3.Slerp(armL, b3, num13);
						foreL = Vector3.Slerp(foreL, b4, num13);
					}
					twist += (Expressive ? Mathf.Lerp(side * 22f, (0f - side) * 26f, num14) : Mathf.Lerp((0f - side) * 22f, side * 26f, num14)) * num13;
					lean += 12f * num14 * num13;
					break;
				}
				case Move.Hook:
				case Move.Uppercut:
				case Move.Kick:
				case Move.Combo:
				case Move.Taunt:
				case Move.Stomp:
				case Move.Swipe:
					ExtraMove(_move, num12, num13, num14, ref thighL, ref thighR, ref shinL, ref shinR, ref armL, ref armR, ref foreL, ref foreR, ref lean, ref twist, ref hipDrop, ref headPitch);
					break;
				case Move.Slam:
				{
					for (int j = -1; j <= 1; j += 2)
					{
						Vector3 normalized = new Vector3((float)j * 0.28f, 1f, 0.12f).normalized;
						Vector3 normalized2 = new Vector3((float)j * 0.25f, -0.55f, 0.9f).normalized;
						Vector3 normalized3 = new Vector3((float)j * 0.1f, 1f, 0.3f).normalized;
						Vector3 normalized4 = new Vector3((float)j * 0.08f, -0.85f, 0.6f).normalized;
						Vector3 b = Vector3.Slerp(normalized, normalized2, num14);
						Vector3 b2 = Vector3.Slerp(normalized3, normalized4, num14);
						if (j < 0)
						{
							armL = Vector3.Slerp(armL, b, num13);
							foreL = Vector3.Slerp(foreL, b2, num13);
						}
						else
						{
							armR = Vector3.Slerp(armR, b, num13);
							foreR = Vector3.Slerp(foreR, b2, num13);
						}
					}
					lean += Mathf.Lerp(-16f, 40f, num14) * num13;
					float num16 = num14 * num13;
					hipDrop -= 0.18f * _hipH * num16;
					thighL = Vector3.Slerp(thighL, Pitch(down, 38f), num16);
					thighR = Vector3.Slerp(thighR, Pitch(down, 30f), num16);
					shinL = Vector3.Slerp(shinL, Pitch(down, -38f), num16);
					shinR = Vector3.Slerp(shinR, Pitch(down, -44f), num16);
					break;
				}
				case Move.Roar:
					armL = Vector3.Slerp(armL, new Vector3(-1f, 0.35f, 0.25f).normalized, num13);
					armR = Vector3.Slerp(armR, new Vector3(1f, 0.35f, 0.25f).normalized, num13);
					foreL = Vector3.Slerp(foreL, new Vector3(-0.55f, 0.85f, 0.2f).normalized, num13);
					foreR = Vector3.Slerp(foreR, new Vector3(0.55f, 0.85f, 0.2f).normalized, num13);
					lean -= 20f * num13;
					headPitch -= 26f * num13;
					break;
				case Move.Crouch:
					hipDrop -= 0.3f * _hipH * num13;
					thighL = Vector3.Slerp(thighL, Pitch(down, 58f), num13);
					thighR = Vector3.Slerp(thighR, Pitch(down, 52f), num13);
					shinL = Vector3.Slerp(shinL, Pitch(down, -58f), num13);
					shinR = Vector3.Slerp(shinR, Pitch(down, -62f), num13);
					lean += 34f * num13;
					armL = Vector3.Slerp(armL, new Vector3(-0.35f, -0.7f, -0.6f).normalized, num13);
					armR = Vector3.Slerp(armR, new Vector3(0.35f, -0.7f, -0.6f).normalized, num13);
					break;
				case Move.Leap:
					thighL = Vector3.Slerp(thighL, Pitch(down, 45f), num13);
					thighR = Vector3.Slerp(thighR, Pitch(down, 25f), num13);
					shinL = Vector3.Slerp(shinL, Pitch(down, -70f), num13);
					shinR = Vector3.Slerp(shinR, Pitch(down, -80f), num13);
					armL = Vector3.Slerp(armL, new Vector3(-0.3f, 0.25f, 1f).normalized, num13);
					armR = Vector3.Slerp(armR, new Vector3(0.3f, 0.25f, 1f).normalized, num13);
					foreL = Vector3.Slerp(foreL, new Vector3(-0.1f, 0.1f, 1f).normalized, num13);
					foreR = Vector3.Slerp(foreR, new Vector3(0.1f, 0.1f, 1f).normalized, num13);
					lean += 12f * num13;
					break;
				case Move.Spit:
				{
					float num15 = num14;
					lean += (10f + 18f * num15) * num13;
					headPitch += Mathf.Lerp(-18f, 22f, num15) * num13;
					armL = Vector3.Slerp(armL, new Vector3(-0.35f, -0.8f, -0.45f).normalized, num13);
					armR = Vector3.Slerp(armR, new Vector3(0.35f, -0.8f, -0.45f).normalized, num13);
					break;
				}
				case Move.Stagger:
					lean -= 10f * num13;
					headPitch += 18f * num13 * (0.5f + 0.5f * Mathf.Sin(_time * 9f));
					twist += 10f * Mathf.Sin(_time * 4f) * num13;
					armL = Vector3.Slerp(armL, new Vector3(-0.6f, -0.8f, 0.1f).normalized, num13);
					armR = Vector3.Slerp(armR, new Vector3(0.6f, -0.8f, 0.1f).normalized, num13);
					break;
				}
			}
		}
		_hitT = Mathf.MoveTowards(_hitT, 0f, dt * 4f);
		float num17 = Mathf.Sin(_hitT * MathF.PI) * _hitT;
		if (Expressive && _hitLocal.sqrMagnitude > 0.5f)
		{
			float num18 = num17 * Mathf.Lerp(0.8f, 1.8f, _hitStrength);
			lean += 13f * _hitLocal.z * num18;
			twist -= 20f * _hitLocal.x * num18;
			roll -= 9f * _hitLocal.x * num18;
			headPitch -= 12f * num18 * Mathf.Max(0.3f, 0f - _hitLocal.z);
			headRoll -= 10f * _hitLocal.x * num18;
			if (_hitStrength > 0.75f)
			{
				armL = Vector3.Slerp(armL, new Vector3(-0.7f, -0.55f, 0.2f).normalized, num17 * 0.6f);
				armR = Vector3.Slerp(armR, new Vector3(0.7f, -0.55f, 0.2f).normalized, num17 * 0.6f);
				hipDrop -= 0.05f * _hipH * num17;
			}
		}
		else
		{
			lean -= 12f * num17;
			headPitch -= 10f * num17;
		}
		if (_deadT >= 0f && Expressive && _deathStyle != 0)
		{
			DeathLimbs(ref thighL, ref thighR, ref shinL, ref shinR, ref armL, ref armR, ref foreL, ref foreR, ref lean, ref twist, ref headPitch);
		}
		else if (_deadT >= 0f)
		{
			float num19 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_deadT / 0.9f));
			armL = Vector3.Slerp(armL, new Vector3(-1f, 0.15f, -0.25f).normalized, num19);
			armR = Vector3.Slerp(armR, new Vector3(1f, 0.1f, -0.2f).normalized, num19);
			foreL = Vector3.Slerp(foreL, new Vector3(-1f, 0.3f, 0f).normalized, num19);
			foreR = Vector3.Slerp(foreR, new Vector3(1f, 0.4f, 0.1f).normalized, num19);
			thighL = Vector3.Slerp(thighL, new Vector3(-0.22f, -1f, 0.05f).normalized, num19);
			thighR = Vector3.Slerp(thighR, new Vector3(0.2f, -1f, 0.2f).normalized, num19);
			shinL = Vector3.Slerp(shinL, new Vector3(-0.2f, -1f, -0.1f).normalized, num19);
			shinR = Vector3.Slerp(shinR, new Vector3(0.18f, -1f, -0.3f).normalized, num19);
			lean = Mathf.Lerp(lean, -8f, num19);
			headPitch = Mathf.Lerp(headPitch, -20f, num19);
			twist *= 1f - num19;
		}
		float num20 = ((_deadT < 0f) ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Down)) : 0f);
		if (num20 > 0f)
		{
			armL = Vector3.Slerp(armL, new Vector3(-0.32f, -1f, -0.04f).normalized, num20);
			armR = Vector3.Slerp(armR, new Vector3(0.36f, -1f, 0.02f).normalized, num20);
			foreL = Vector3.Slerp(foreL, new Vector3(-0.12f, -1f, 0.25f).normalized, num20);
			foreR = Vector3.Slerp(foreR, new Vector3(0.2f, -1f, 0.32f).normalized, num20);
			thighL = Vector3.Slerp(thighL, new Vector3(-0.1f, -1f, 0.03f).normalized, num20);
			thighR = Vector3.Slerp(thighR, new Vector3(0.12f, -1f, 0.08f).normalized, num20);
			shinL = Vector3.Slerp(shinL, new Vector3(-0.08f, -1f, -0.06f).normalized, num20);
			shinR = Vector3.Slerp(shinR, new Vector3(0.1f, -1f, -0.1f).normalized, num20);
			lean = Mathf.Lerp(lean, -4f, num20);
			twist *= 1f - num20;
			hipDrop *= 1f - num20;
		}
		Vector3 right = Root.right;
		Vector3 up = Root.up;
		Vector3 forward = Root.forward;
		Hips.position += up * hipDrop + right * hipSide;
		if (Spine != null)
		{
			Spine.rotation = Quaternion.AngleAxis(lean * 0.45f, right) * Quaternion.AngleAxis(twist * 0.5f, up) * Quaternion.AngleAxis(roll * 0.5f, forward) * Spine.rotation;
		}
		if (Chest != null && Chest != Spine)
		{
			Chest.rotation = Quaternion.AngleAxis(lean * 0.55f, right) * Quaternion.AngleAxis(twist * 0.5f, up) * Quaternion.AngleAxis(roll * 0.5f, forward) * Chest.rotation;
		}
		if (_deadT < 0f && HasLookTarget && Head != null)
		{
			LookAtTarget(headPitch);
		}
		else if (Head != null)
		{
			if (Neck != null && (headYaw != 0f || headRoll != 0f))
			{
				Neck.rotation = Quaternion.AngleAxis(headYaw * 0.4f, up) * Neck.rotation;
			}
			Head.rotation = Quaternion.AngleAxis(headYaw * ((Neck != null) ? 0.6f : 1f), up) * Quaternion.AngleAxis(headRoll, forward) * Quaternion.AngleAxis(headPitch, right) * Head.rotation;
		}
		Aim(LUpperArm, LForeArm, armL);
		Aim(LForeArm, LHand, foreL);
		Aim(RUpperArm, RForeArm, armR);
		Aim(RForeArm, RHand, foreR);
		Aim(LThigh, LShin, thighL);
		Aim(LShin, LFoot, shinL);
		Aim(RThigh, RShin, thighR);
		Aim(RShin, RFoot, shinR);
		if (this.Posed != null && _deadT < 0f)
		{
			try
			{
				this.Posed();
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}
		FallOver(dt);
	}

	private static Vector3 N(float x, float y, float z)
	{
		return new Vector3(x, y, z).normalized;
	}

	private static float Bell(float p, float edge = 0.2f)
	{
		return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p / edge)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - p) / edge));
	}

	private void ExpressivePose(float dt, float run, float breath, ref Vector3 thighL, ref Vector3 thighR, ref Vector3 shinL, ref Vector3 shinR, ref Vector3 armL, ref Vector3 armR, ref Vector3 foreL, ref Vector3 foreR, ref float lean, ref float twist, ref float hipDrop, ref float hipSide, ref float roll, ref float headPitch, ref float headYaw, ref float headRoll)
	{
		Vector3 down = Vector3.down;
		float num = 1f - _moveW;
		float num2 = num * (1f - _combatW);
		lean -= breath * 1.4f * num;
		armL = (armL + Vector3.left * (0.025f * breath * num)).normalized;
		armR = (armR + Vector3.right * (0.025f * breath * num)).normalized;
		if (num2 > 0.01f)
		{
			float num3 = Mathf.Sin(_time * 0.55f) * 0.8f + Mathf.Sin(_time * 0.21f + 1.3f) * 0.2f;
			hipSide += num3 * 0.032f * _hipH * num2;
			thighL = (thighL + Vector3.left * (num3 * 0.035f * num2)).normalized;
			thighR = (thighR + Vector3.left * (num3 * 0.035f * num2)).normalized;
			float num4 = Mathf.Clamp01(num3) * num2;
			float num5 = Mathf.Clamp01(0f - num3) * num2;
			thighL = Pitch(thighL, 7f * num4);
			shinL = Pitch(shinL, -13f * num4);
			thighR = Pitch(thighR, 7f * num5);
			shinR = Pitch(shinR, -13f * num5);
			hipDrop -= 0.012f * _hipH * Mathf.Abs(num3) * num2;
			roll += num3 * 2.5f * num2;
			headRoll -= num3 * 1.5f * num2;
			if (_fidget < 0 && _move == Move.None && num2 > 0.9f && _time >= _nextFidget && !HasLookTarget)
			{
				_fidget = (Beastly ? (4 + UnityEngine.Random.Range(0, 3)) : UnityEngine.Random.Range(0, 5));
				_fidgetStart = _time;
				_fidgetDur = UnityEngine.Random.Range(1.6f, 2.6f);
			}
			if (_fidget >= 0)
			{
				float num6 = (_time - _fidgetStart) / _fidgetDur;
				if (num6 >= 1f || _move != Move.None || num2 < 0.5f)
				{
					_fidget = -1;
					_nextFidget = _time + UnityEngine.Random.Range(5f, 11f);
				}
				else
				{
					float num7 = Bell(num6) * num2;
					switch (_fidget)
					{
					case 0:
						headYaw += Mathf.Sin(num6 * MathF.PI * 2f) * 50f * Bell(num6, 0.1f) * num2;
						twist += Mathf.Sin(num6 * MathF.PI * 2f) * 8f * num7;
						break;
					case 1:
						headRoll += Mathf.Sin(num6 * MathF.PI * 2f) * 24f * Bell(num6, 0.1f) * num2;
						headPitch += 6f * num7;
						break;
					case 2:
						armL = Vector3.Slerp(armL, N(-1f, 0.12f, 0.12f), num7);
						foreL = Vector3.Slerp(foreL, N(-0.12f, 1f, -0.12f), num7);
						armR = Vector3.Slerp(armR, N(1f, 0.12f, 0.12f), num7);
						foreR = Vector3.Slerp(foreR, N(0.12f, 1f, -0.12f), num7);
						lean -= 7f * num7;
						headPitch -= 6f * num7;
						break;
					case 3:
					{
						float num9 = Mathf.Sin(num6 * MathF.PI * 10f) * 0.08f;
						armL = Vector3.Slerp(armL, N(-0.3f, -0.6f, 0.6f), num7);
						foreL = Vector3.Slerp(foreL, N(0.9f + num9, 0.15f, 0.42f), num7);
						armR = Vector3.Slerp(armR, N(0.3f, -0.6f, 0.6f), num7);
						foreR = Vector3.Slerp(foreR, N(-0.9f + num9, 0.15f, 0.42f), num7);
						headPitch += 14f * num7;
						break;
					}
					case 4:
						twist += Mathf.Sin(num6 * MathF.PI * 4f) * 10f * num7;
						roll += Mathf.Cos(num6 * MathF.PI * 4f) * 4f * num7;
						armL = (armL + Vector3.up * (0.12f * num7 * Mathf.Max(0f, Mathf.Sin(num6 * MathF.PI * 4f)))).normalized;
						armR = (armR + Vector3.up * (0.12f * num7 * Mathf.Max(0f, 0f - Mathf.Sin(num6 * MathF.PI * 4f)))).normalized;
						break;
					case 5:
						headPitch -= 20f * num7;
						headYaw += Mathf.Sin(num6 * MathF.PI * 6f) * 9f * num7;
						lean -= 6f * num7;
						break;
					case 6:
					{
						float num8 = 0.5f + 0.5f * Mathf.Sin(num6 * MathF.PI * 6f);
						armL = Vector3.Slerp(armL, N(-0.6f, -0.3f, 0.65f), num7);
						foreL = Vector3.Slerp(foreL, N(-0.1f, 0.05f + 0.35f * num8, 1f), num7);
						armR = Vector3.Slerp(armR, N(0.6f, -0.3f, 0.65f), num7);
						foreR = Vector3.Slerp(foreR, N(0.1f, 0.05f + 0.35f * num8, 1f), num7);
						lean += 6f * num7;
						break;
					}
					}
				}
			}
		}
		else if (_fidget >= 0)
		{
			_fidget = -1;
			_nextFidget = _time + UnityEngine.Random.Range(4f, 8f);
		}
		if (_combatW > 0.001f)
		{
			float num10 = _combatW * num;
			float t = _combatW * (1f - 0.65f * run) * (1f - 0.35f * _moveW);
			float num11 = Mathf.Sin(_time * (Beastly ? 3.4f : 5.2f));
			if (num10 > 0.001f)
			{
				thighL = Vector3.Slerp(thighL, (Pitch(down, 16f) + Vector3.left * 0.16f).normalized, num10);
				thighR = Vector3.Slerp(thighR, (Pitch(down, -7f) + Vector3.right * 0.16f).normalized, num10);
				shinL = Vector3.Slerp(shinL, Pitch(down, -16f), num10);
				shinR = Vector3.Slerp(shinR, Pitch(down, -26f), num10);
				hipDrop -= (0.065f + 0.012f * num11) * _hipH * num10;
			}
			float num12 = Mathf.Sin(_time * 2.1f);
			if (Beastly)
			{
				armL = Vector3.Slerp(armL, N(-0.62f, -0.42f + 0.05f * num12, 0.55f), t);
				armR = Vector3.Slerp(armR, N(0.62f, -0.42f - 0.05f * num12, 0.55f), t);
				foreL = Vector3.Slerp(foreL, N(-0.12f, -0.1f, 1f), t);
				foreR = Vector3.Slerp(foreR, N(0.12f, -0.1f, 1f), t);
				lean += 13f * _combatW;
				headPitch -= 9f * _combatW;
			}
			else
			{
				armL = Vector3.Slerp(armL, N(-0.24f, -0.38f + 0.03f * num12, 0.75f), t);
				armR = Vector3.Slerp(armR, N(0.32f, -0.56f - 0.03f * num12, 0.55f), t);
				foreL = Vector3.Slerp(foreL, N(0.14f, 0.62f, 0.72f), t);
				foreR = Vector3.Slerp(foreR, N(-0.26f, 0.78f, 0.45f), t);
				lean += 8f * _combatW;
				twist += 12f * _combatW * num;
				headPitch += 6f * _combatW;
			}
		}
	}

	private void ExtraMove(Move move, float t, float w, float s, ref Vector3 thighL, ref Vector3 thighR, ref Vector3 shinL, ref Vector3 shinR, ref Vector3 armL, ref Vector3 armR, ref Vector3 foreL, ref Vector3 foreR, ref float lean, ref float twist, ref float hipDrop, ref float headPitch)
	{
		Vector3 down = Vector3.down;
		float side = _side;
		switch (move)
		{
		case Move.Hook:
		{
			Vector3 b12 = Vector3.Slerp(N(side * 0.9f, 0.05f, -0.35f), N((0f - side) * 0.15f, 0.02f, 1f), s);
			Vector3 b13 = Vector3.Slerp(N(side * 0.1f, 0.08f, 1f), N((0f - side) * 1f, 0.05f, 0.25f), s);
			if (side > 0f)
			{
				armR = Vector3.Slerp(armR, b12, w);
				foreR = Vector3.Slerp(foreR, b13, w);
			}
			else
			{
				armL = Vector3.Slerp(armL, b12, w);
				foreL = Vector3.Slerp(foreL, b13, w);
			}
			twist += Mathf.Lerp(side * 26f, (0f - side) * 38f, s) * w;
			lean += 8f * s * w;
			hipDrop -= 0.04f * _hipH * w;
			break;
		}
		case Move.Uppercut:
		{
			Vector3 b6 = Vector3.Slerp(N(side * 0.25f, -0.85f, -0.35f), N(side * 0.05f, 0.5f, 0.86f), s);
			Vector3 b7 = Vector3.Slerp(N(side * 0.05f, -0.1f, 1f), N((0f - side) * 0.05f, 1f, 0.15f), s);
			if (side > 0f)
			{
				armR = Vector3.Slerp(armR, b6, w);
				foreR = Vector3.Slerp(foreR, b7, w);
			}
			else
			{
				armL = Vector3.Slerp(armL, b6, w);
				foreL = Vector3.Slerp(foreL, b7, w);
			}
			float num5 = (1f - s) * w;
			lean += Mathf.Lerp(16f, -12f, s) * w;
			twist += Mathf.Lerp(side * 20f, (0f - side) * 18f, s) * w;
			hipDrop -= (0.13f * num5 - 0.02f * s * w) * _hipH;
			thighL = Vector3.Slerp(thighL, Pitch(down, 26f), num5);
			shinL = Vector3.Slerp(shinL, Pitch(down, -32f), num5);
			thighR = Vector3.Slerp(thighR, Pitch(down, 20f), num5);
			shinR = Vector3.Slerp(shinR, Pitch(down, -34f), num5);
			headPitch -= 10f * s * w;
			break;
		}
		case Move.Kick:
		{
			float num4 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / Mathf.Max(0.05f, _impact - 0.08f))) * w;
			Vector3 b4 = Pitch(down, Mathf.Lerp(88f, 80f, s));
			Vector3 b5 = Vector3.Slerp(Pitch(down, -12f), Pitch(down, 88f), s);
			if (side > 0f)
			{
				thighR = Vector3.Slerp(thighR, b4, num4);
				shinR = Vector3.Slerp(shinR, b5, num4);
				thighL = Vector3.Slerp(thighL, Pitch(down, -6f), num4);
				shinL = Vector3.Slerp(shinL, Pitch(down, -12f), num4);
			}
			else
			{
				thighL = Vector3.Slerp(thighL, b4, num4);
				shinL = Vector3.Slerp(shinL, b5, num4);
				thighR = Vector3.Slerp(thighR, Pitch(down, -6f), num4);
				shinR = Vector3.Slerp(shinR, Pitch(down, -12f), num4);
			}
			armL = Vector3.Slerp(armL, N(-0.7f, -0.2f, 0.45f), num4);
			foreL = Vector3.Slerp(foreL, N(-0.2f, 0.5f, 0.85f), num4);
			armR = Vector3.Slerp(armR, N(0.7f, -0.2f, 0.45f), num4);
			foreR = Vector3.Slerp(foreR, N(0.2f, 0.5f, 0.85f), num4);
			lean -= (8f + 10f * s) * num4;
			hipDrop -= 0.03f * _hipH * num4;
			break;
		}
		case Move.Combo:
		{
			float num7 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.22f, 0.34f, t));
			float num8 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 0.76f, t));
			float num9 = w * Mathf.Clamp01((0.6f - t) / 0.15f);
			float num10 = w * Mathf.Clamp01((t - 0.36f) / 0.14f);
			if (Beastly)
			{
				armL = Vector3.Slerp(armL, Vector3.Slerp(N(-0.75f, 0.6f, -0.1f), N(0.25f, -0.45f, 0.85f), num7), num9);
				foreL = Vector3.Slerp(foreL, Vector3.Slerp(N(-0.4f, 0.9f, 0.1f), N(0.45f, -0.75f, 0.5f), num7), num9);
				armR = Vector3.Slerp(armR, Vector3.Slerp(N(0.75f, 0.6f, -0.1f), N(-0.25f, -0.45f, 0.85f), num8), num10);
				foreR = Vector3.Slerp(foreR, Vector3.Slerp(N(0.4f, 0.9f, 0.1f), N(-0.45f, -0.75f, 0.5f), num8), num10);
				lean += (10f + 12f * Mathf.Max(num7 * num9, num8 * num10)) * w;
			}
			else
			{
				armL = Vector3.Slerp(armL, Vector3.Slerp(N(-0.3f, -0.5f, 0.6f), N(-0.08f, 0.06f, 1f), num7), num9);
				foreL = Vector3.Slerp(foreL, Vector3.Slerp(N(0.2f, 0.7f, 0.5f), N(0.02f, 0.05f, 1f), num7), num9);
				armR = Vector3.Slerp(armR, Vector3.Slerp(N(0.32f, -0.5f, 0.6f), N(0.04f, 0.06f, 1f), num8), num10);
				foreR = Vector3.Slerp(foreR, Vector3.Slerp(N(-0.2f, 0.7f, 0.5f), N(-0.03f, 0.05f, 1f), num8), num10);
				lean += 8f * Mathf.Max(num7 * num9, num8 * num10);
			}
			twist += (10f * num7 * num9 - 34f * num8 * num10) * (Beastly ? 0.7f : 1f);
			break;
		}
		case Move.Taunt:
			if (Beastly)
			{
				float num = Mathf.Sin(t * _moveDur * MathF.PI * 5f);
				float num2 = Mathf.Clamp01(num);
				float num3 = Mathf.Clamp01(0f - num);
				armL = Vector3.Slerp(armL, N(-0.6f, -0.15f + 0.2f * num2, 0.55f), w);
				foreL = Vector3.Slerp(foreL, N(0.85f, 0.15f, -0.2f + 0.5f * (1f - num2)), w);
				armR = Vector3.Slerp(armR, N(0.6f, -0.15f + 0.2f * num3, 0.55f), w);
				foreR = Vector3.Slerp(foreR, N(-0.85f, 0.15f, -0.2f + 0.5f * (1f - num3)), w);
				lean -= 12f * w;
				headPitch -= 22f * w;
			}
			else
			{
				float b3 = Mathf.Sin(t * _moveDur * MathF.PI * 4f);
				armL = Vector3.Slerp(armL, N(-0.8f, -0.4f, 0.35f), w);
				foreL = Vector3.Slerp(foreL, N(-0.55f, 0.15f, 0.8f), w);
				armR = Vector3.Slerp(armR, N(0.45f, -0.2f, 0.85f), w);
				foreR = Vector3.Slerp(foreR, N(0.05f, 0.25f + 0.55f * Mathf.Max(0f, b3), 0.95f), w);
				lean -= 9f * w;
				headPitch -= 10f * w;
				twist -= 8f * w;
			}
			break;
		case Move.Stomp:
		{
			float num6 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / Mathf.Max(0.05f, _impact - 0.06f))) * (1f - s);
			Vector3 b8 = Pitch(down, 72f * num6 + 8f * s);
			Vector3 b9 = Pitch(down, -8f * num6);
			if (side > 0f)
			{
				thighR = Vector3.Slerp(thighR, b8, w);
				shinR = Vector3.Slerp(shinR, b9, w);
			}
			else
			{
				thighL = Vector3.Slerp(thighL, b8, w);
				shinL = Vector3.Slerp(shinL, b9, w);
			}
			Vector3 b10 = Vector3.Slerp(N(-0.6f, 0.6f, 0.25f), N(-0.4f, -0.7f, 0.5f), s);
			Vector3 b11 = Vector3.Slerp(N(0.6f, 0.6f, 0.25f), N(0.4f, -0.7f, 0.5f), s);
			armL = Vector3.Slerp(armL, b10, w);
			armR = Vector3.Slerp(armR, b11, w);
			foreL = Vector3.Slerp(foreL, Vector3.Slerp(N(-0.2f, 1f, 0.2f), N(-0.1f, -0.6f, 0.8f), s), w);
			foreR = Vector3.Slerp(foreR, Vector3.Slerp(N(0.2f, 1f, 0.2f), N(0.1f, -0.6f, 0.8f), s), w);
			lean += Mathf.Lerp(-10f, 20f, s) * w;
			hipDrop -= 0.09f * _hipH * s * w;
			break;
		}
		case Move.Swipe:
		{
			Vector3 b = Vector3.Slerp(N(side * 0.75f, 0.6f, -0.1f), N((0f - side) * 0.25f, -0.45f, 0.85f), s);
			Vector3 b2 = Vector3.Slerp(N(side * 0.4f, 0.9f, 0.1f), N((0f - side) * 0.45f, -0.75f, 0.5f), s);
			if (side > 0f)
			{
				armR = Vector3.Slerp(armR, b, w);
				foreR = Vector3.Slerp(foreR, b2, w);
			}
			else
			{
				armL = Vector3.Slerp(armL, b, w);
				foreL = Vector3.Slerp(foreL, b2, w);
			}
			twist += Mathf.Lerp(side * 25f, (0f - side) * 30f, s) * w;
			lean += Mathf.Lerp(-6f, 22f, s) * w;
			hipDrop -= 0.05f * _hipH * s * w;
			break;
		}
		}
	}

	private void DeathLimbs(ref Vector3 thighL, ref Vector3 thighR, ref Vector3 shinL, ref Vector3 shinR, ref Vector3 armL, ref Vector3 armR, ref Vector3 foreL, ref Vector3 foreR, ref float lean, ref float twist, ref float headPitch)
	{
		Vector3 down = Vector3.down;
		if (_deathStyle == 1)
		{
			float num = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_deadT / 0.45f));
			float num2 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_deadT - 0.75f) / 0.6f));
			float num3 = num * (1f - num2);
			thighL = Vector3.Slerp(thighL, Vector3.Slerp(Pitch(down, 6f) + Vector3.left * 0.1f, N(-0.1f, -1f, -0.05f), num2).normalized, num);
			thighR = Vector3.Slerp(thighR, Vector3.Slerp(Pitch(down, 4f) + Vector3.right * 0.1f, N(0.12f, -1f, -0.08f), num2).normalized, num);
			shinL = Vector3.Slerp(shinL, Vector3.Slerp(Pitch(down, -88f), N(-0.08f, -1f, 0.1f), num2), num);
			shinR = Vector3.Slerp(shinR, Vector3.Slerp(Pitch(down, -86f), N(0.1f, -1f, 0.12f), num2), num);
			armL = Vector3.Slerp(armL, Vector3.Slerp(N(-0.2f, -1f, 0.05f), N(-0.55f, 0.6f, 0.2f), num2), num);
			armR = Vector3.Slerp(armR, Vector3.Slerp(N(0.2f, -1f, 0.05f), N(0.5f, 0.2f, 0.35f), num2), num);
			foreL = Vector3.Slerp(foreL, Vector3.Slerp(N(-0.1f, -1f, 0.1f), N(-0.3f, 0.9f, 0f), num2), num);
			foreR = Vector3.Slerp(foreR, Vector3.Slerp(N(0.1f, -1f, 0.1f), N(0.2f, 0.5f, 0.6f), num2), num);
			lean = Mathf.Lerp(lean, 6f, num);
			headPitch = Mathf.Lerp(headPitch, 28f * num3 - 10f * num2, num);
			twist *= 1f - num;
		}
		else
		{
			float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_deadT / 0.8f));
			float deathSide = _deathSide;
			armL = Vector3.Slerp(armL, (deathSide > 0f) ? N(-0.9f, 0.45f, 0.1f) : N(-0.3f, -0.6f, 0.75f), t);
			armR = Vector3.Slerp(armR, (deathSide > 0f) ? N(0.3f, -0.6f, 0.75f) : N(0.9f, 0.45f, 0.1f), t);
			foreL = Vector3.Slerp(foreL, (deathSide > 0f) ? N(-0.6f, 0.8f, 0.1f) : N(0.3f, -0.4f, 0.85f), t);
			foreR = Vector3.Slerp(foreR, (deathSide > 0f) ? N(-0.3f, -0.4f, 0.85f) : N(0.6f, 0.8f, 0.1f), t);
			thighL = Vector3.Slerp(thighL, Pitch(down, 38f), t);
			shinL = Vector3.Slerp(shinL, Pitch(down, -40f), t);
			thighR = Vector3.Slerp(thighR, Pitch(down, 12f), t);
			shinR = Vector3.Slerp(shinR, Pitch(down, -18f), t);
			lean = Mathf.Lerp(lean, 14f, t);
			headPitch = Mathf.Lerp(headPitch, 12f, t);
			twist = Mathf.Lerp(twist, deathSide * 14f, t);
		}
	}

	private void FallOver(float dt)
	{
		if (_deadT < 0f)
		{
			float num = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Down));
			if (!(num <= 0f))
			{
				base.transform.localRotation = Quaternion.AngleAxis(-88f * num, Vector3.right) * _modelRestRot;
				base.transform.localPosition = _modelRestPos + Vector3.up * (_hipH * 0.13f * num);
			}
			return;
		}
		_deadT += dt;
		if (Expressive && _deathStyle == 1)
		{
			float num2 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_deadT / 0.45f));
			float num3 = Mathf.Clamp01((_deadT - 0.75f) / 0.6f);
			num3 = num3 * num3 * (3f - 2f * num3);
			float num4 = ((_deadT > 1.35f) ? (Mathf.Exp((0f - (_deadT - 1.35f)) * 9f) * Mathf.Sin((_deadT - 1.35f) * 22f) * 3f) : 0f);
			base.transform.localRotation = Quaternion.AngleAxis(84f * num3 + num4, Vector3.right) * _modelRestRot;
			base.transform.localPosition = _modelRestPos + Vector3.up * (_hipH * (-0.42f * num2 * (1f - num3) + 0.12f * num3));
		}
		else if (Expressive && _deathStyle == 2)
		{
			float num5 = Mathf.Clamp01((_deadT - 0.15f) / 0.85f);
			num5 = num5 * num5 * (3f - 2f * num5);
			float num6 = ((_deadT > 1f) ? (Mathf.Exp((0f - (_deadT - 1f)) * 9f) * Mathf.Sin((_deadT - 1f) * 22f) * 3f) : 0f);
			base.transform.localRotation = Quaternion.AngleAxis(_deathSide * 38f * num5, Vector3.up) * Quaternion.AngleAxis((0f - _deathSide) * (84f * num5 + num6), Vector3.forward) * _modelRestRot;
			base.transform.localPosition = _modelRestPos + Vector3.up * (_hipH * 0.16f * num5);
		}
		else
		{
			float num7 = (Expressive ? 0.25f : 0f);
			float num8 = Mathf.Clamp01((_deadT - num7) / 0.9f);
			num8 = num8 * num8 * (3f - 2f * num8);
			float num9 = 0.9f + num7;
			float num10 = ((_deadT > num9) ? (Mathf.Exp((0f - (_deadT - num9)) * 9f) * Mathf.Sin((_deadT - num9) * 22f) * 3f) : 0f);
			base.transform.localRotation = Quaternion.AngleAxis(0f - (86f * num8 + num10), Vector3.right) * _modelRestRot;
			base.transform.localPosition = _modelRestPos + Vector3.up * (_hipH * 0.14f * num8);
		}
	}

	private void LookAtTarget(float extraPitch)
	{
		Vector3 right = Root.right;
		Vector3 up = Root.up;
		Vector3 vector = LookTarget - Head.position;
		Vector3 vector2 = Vector3.ProjectOnPlane(vector, up);
		float num = ((vector2.sqrMagnitude > 0.0001f) ? Mathf.Clamp(Vector3.SignedAngle(Root.forward, vector2, up), -60f, 60f) : 0f);
		float num2 = Mathf.Clamp(Vector3.SignedAngle((vector2.sqrMagnitude > 0.0001f) ? vector2 : Root.forward, vector, Vector3.Cross(up, (vector2.sqrMagnitude > 0.0001f) ? vector2 : Root.forward)), -35f, 35f);
		num2 += extraPitch;
		if (Neck != null)
		{
			Neck.rotation = Quaternion.AngleAxis(num * 0.4f, up) * Quaternion.AngleAxis(num2 * 0.4f, right) * Neck.rotation;
		}
		Head.rotation = Quaternion.AngleAxis(num * 0.6f, up) * Quaternion.AngleAxis(num2 * 0.6f, right) * Head.rotation;
	}

	private void Aim(Transform bone, Transform child, Vector3 charDir)
	{
		if (!(bone == null) && !(child == null))
		{
			Vector3 fromDirection = child.position - bone.position;
			if (!(fromDirection.sqrMagnitude < 1E-10f))
			{
				Vector3 toDirection = Root.TransformDirection(charDir);
				bone.rotation = Quaternion.FromToRotation(fromDirection, toDirection) * bone.rotation;
			}
		}
	}

	private static Vector3 Pitch(Vector3 v, float degrees)
	{
		return Quaternion.AngleAxis(0f - degrees, Vector3.right) * v;
	}
}
