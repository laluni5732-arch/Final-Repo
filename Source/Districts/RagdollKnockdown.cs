using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using UnityEngine;

namespace Districts;

[DisallowMultipleComponent]
[DefaultExecutionOrder(200)]
public sealed class RagdollKnockdown : MonoBehaviour
{
	private BountyTarget _t;

	private BountyRig _rig;

	private Transform _model;

	private Transform _modelParent;

	private Vector3 _modelLocalPos;

	private Quaternion _modelLocalRot;

	private List<Rigidbody> _bodies;

	private readonly List<(Animator a, bool on)> _animators = new List<(Animator, bool)>();

	private CapsuleCollider _hitCapsule;

	private bool _down;

	private bool _corpse;

	private bool _hitCapsuleWas;

	private float _since;

	private float _downFor;

	private Transform[] _blendBones;

	private Quaternion[] _blendFrom;

	private Vector3 _blendHipsFrom;

	private float _blendT = -1f;

	private const float BlendTime = 0.55f;

	public static bool IsDown(BountyTarget t)
	{
		if (t != null && t.TryGetComponent<RagdollKnockdown>(out var component))
		{
			if (!component._down)
			{
				return component._corpse;
			}
			return true;
		}
		return false;
	}

	public static void Hit(BountyTarget t, Vector3 velocity, float seconds, IReadOnlyList<Collider> ignore = null)
	{
		if (t == null || !t.isActiveAndEnabled || !HumanRagdoll.IsFinite(velocity))
		{
			return;
		}
		if (t.Rig == null || !t.Rig.IsHumanoid || t.Model == null)
		{
			t.Stun(Mathf.Min(seconds, 1.5f));
			if (!t.IsRemote)
			{
				t.Push(velocity);
			}
			return;
		}
		RagdollKnockdown ragdollKnockdown = t.GetComponent<RagdollKnockdown>();
		if (ragdollKnockdown == null)
		{
			ragdollKnockdown = t.gameObject.AddComponent<RagdollKnockdown>();
		}
		ragdollKnockdown.Begin(velocity, seconds, ignore);
	}

	public static void Shove(BountyTarget t, Vector3 velocity, IReadOnlyList<Collider> ignore = null)
	{
		if (t == null || !t.TryGetComponent<RagdollKnockdown>(out var component) || component._bodies == null)
		{
			return;
		}
		velocity = Vector3.ClampMagnitude(velocity, 30f);
		foreach (Rigidbody body in component._bodies)
		{
			if (body != null)
			{
				body.linearVelocity += velocity;
			}
		}
		HumanRagdoll.Ignore(component._bodies, ignore);
		if (component._down)
		{
			component._since = Mathf.Min(component._since, 0.3f);
		}
	}

	private void Begin(Vector3 velocity, float seconds, IReadOnlyList<Collider> ignore)
	{
		_t = GetComponent<BountyTarget>();
		if (_t == null)
		{
			Object.Destroy(this);
			return;
		}
		if (_down || _corpse)
		{
			Shove(_t, velocity, ignore);
			_downFor = Mathf.Max(_downFor, seconds);
			return;
		}
		_rig = _t.Rig;
		_model = _t.Model;
		_blendT = -1f;
		_modelParent = _model.parent;
		_modelLocalPos = _model.localPosition;
		_modelLocalRot = _model.localRotation;
		_animators.Clear();
		Animator[] componentsInChildren = _model.GetComponentsInChildren<Animator>();
		foreach (Animator animator in componentsInChildren)
		{
			_animators.Add((animator, animator.enabled));
		}
		_model.SetParent(null, worldPositionStays: true);
		bool isAlive = _t.IsAlive;
		_bodies = HumanRagdoll.Make(_rig, velocity, isAlive);
		if (_bodies == null || _bodies.Count == 0)
		{
			Reattach();
			_t.Stun(Mathf.Min(seconds, 1.5f));
			return;
		}
		HumanRagdoll.Ignore(_bodies, ignore);
		List<Collider> list = new List<Collider>();
		if (_t.Controller != null)
		{
			list.Add(_t.Controller);
		}
		_hitCapsule = GetComponent<CapsuleCollider>();
		if (_hitCapsule != null)
		{
			list.Add(_hitCapsule);
		}
		HumanRagdoll.Ignore(_bodies, list);
		if (_hitCapsule != null)
		{
			_hitCapsuleWas = _hitCapsule.enabled;
			_hitCapsule.enabled = false;
		}
		if (!_t.IsRemote && _t.Controller != null)
		{
			_t.Controller.enabled = false;
		}
		RagdollDamageProxy ragdollDamageProxy = _model.gameObject.GetComponent<RagdollDamageProxy>();
		if (ragdollDamageProxy == null)
		{
			ragdollDamageProxy = _model.gameObject.AddComponent<RagdollDamageProxy>();
		}
		ragdollDamageProxy.target = _t;
		_since = 0f;
		_downFor = Mathf.Max(0.8f, seconds);
		if (isAlive)
		{
			_down = true;
			_t.Stun(_downFor + 0.55f + 0.9f);
		}
		else
		{
			_corpse = true;
		}
	}

	private void Update()
	{
		if (_t == null)
		{
			Object.Destroy(this);
		}
		else
		{
			if (!_down)
			{
				return;
			}
			_since += Time.deltaTime;
			Transform transform = ((_rig != null) ? _rig.Hips : null);
			if (transform == null)
			{
				EndNow();
				return;
			}
			if (!HumanRagdoll.IsFinite(transform.position) || transform.position.y < -200f)
			{
				EndNow();
				return;
			}
			if (!_t.IsRemote)
			{
				_t.transform.position = HumanRagdoll.GroundUnder(transform.position);
			}
			if (!_t.IsAlive)
			{
				_down = false;
				_corpse = true;
				{
					foreach (Rigidbody body in _bodies)
					{
						if (body != null)
						{
							body.gameObject.layer = 2;
						}
					}
					return;
				}
			}
			bool flag = HumanRagdoll.Still(_bodies, 0.5f);
			if (_since >= _downFor && (flag || _since > _downFor + 3f))
			{
				GetUp(transform);
			}
		}
	}

	private void GetUp(Transform hips)
	{
		Vector3 vector = HumanRagdoll.GroundUnder(hips.position);
		Transform transform = ((_rig.Chest != null) ? _rig.Chest : _rig.Spine);
		Vector3 vector2 = ((transform != null) ? (transform.position - hips.position) : _t.transform.forward);
		vector2.y = 0f;
		Quaternion rotation = ((vector2.sqrMagnitude > 0.01f) ? Quaternion.LookRotation(vector2.normalized, Vector3.up) : _t.transform.rotation);
		List<Transform> list = new List<Transform>();
		Transform[] array = new Transform[17]
		{
			_rig.Hips, _rig.Spine, _rig.Chest, _rig.Neck, _rig.Head, _rig.LUpperArm, _rig.LForeArm, _rig.LHand, _rig.RUpperArm, _rig.RForeArm,
			_rig.RHand, _rig.LThigh, _rig.LShin, _rig.LFoot, _rig.RThigh, _rig.RShin, _rig.RFoot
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
		if (SafeSpot.Find(vector, _t.Radius, _t.Height * 0.94f, 3f, _t.transform, out var feet))
		{
			vector = feet;
		}
		if (!_t.IsRemote)
		{
			if (_t.Controller != null)
			{
				_t.Controller.enabled = false;
			}
			_t.transform.SetPositionAndRotation(vector, rotation);
			if (_t.Controller != null)
			{
				_t.Controller.enabled = _t.IsAlive;
			}
		}
		Reattach();
		_blendBones = list.ToArray();
		_blendFrom = new Quaternion[_blendBones.Length];
		for (int j = 0; j < _blendBones.Length; j++)
		{
			_blendFrom[j] = ((_blendBones[j] == hips && hips.parent != null) ? (Quaternion.Inverse(hips.parent.rotation) * rotation2) : _blendBones[j].localRotation);
		}
		_blendT = 0f;
		_down = false;
	}

	private void Reattach()
	{
		if (_model != null)
		{
			if (_modelParent != null)
			{
				_model.SetParent(_modelParent, worldPositionStays: false);
			}
			_model.localPosition = _modelLocalPos;
			_model.localRotation = _modelLocalRot;
			RagdollDamageProxy component = _model.GetComponent<RagdollDamageProxy>();
			if (component != null)
			{
				Object.Destroy(component);
			}
		}
		foreach (var (animator, flag) in _animators)
		{
			if (animator != null)
			{
				animator.enabled = flag;
			}
		}
		_animators.Clear();
		if (_rig != null)
		{
			_rig.enabled = true;
		}
		if (_hitCapsule != null)
		{
			_hitCapsule.enabled = _hitCapsuleWas && _t != null && _t.IsAlive;
		}
	}

	private void EndNow()
	{
		HumanRagdoll.Remove(_bodies);
		_bodies = null;
		Reattach();
		if (_t != null && !_t.IsRemote && _t.Controller != null)
		{
			_t.Controller.enabled = _t.IsAlive;
		}
		_down = false;
	}

	private void LateUpdate()
	{
		if (_blendT < 0f || _blendBones == null)
		{
			return;
		}
		_blendT += Time.deltaTime;
		float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_blendT / 0.55f));
		Transform transform = ((_rig != null) ? _rig.Hips : null);
		if (transform != null)
		{
			transform.position = Vector3.Lerp(_blendHipsFrom, transform.position, t);
		}
		for (int i = 0; i < _blendBones.Length; i++)
		{
			if (_blendBones[i] != null)
			{
				_blendBones[i].localRotation = Quaternion.Slerp(_blendFrom[i], _blendBones[i].localRotation, t);
			}
		}
		if (_blendT >= 0.55f)
		{
			_blendT = -1f;
			_blendBones = null;
			_blendFrom = null;
		}
	}

	private void OnDestroy()
	{
		if (_model != null && _model.parent == null && (_down || _corpse))
		{
			Object.Destroy(_model.gameObject);
		}
	}
}
