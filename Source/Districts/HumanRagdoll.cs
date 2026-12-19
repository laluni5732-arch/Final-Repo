using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using UnityEngine;

namespace Districts;

public static class HumanRagdoll
{
	public const float TotalMass = 72f;

	public static List<Rigidbody> Make(BountyRig rig, Vector3 velocity)
	{
		return Make(rig, velocity, keepLayers: false);
	}

	public static List<Rigidbody> Make(BountyRig rig, Vector3 velocity, bool keepLayers)
	{
		if (rig == null || !rig.IsHumanoid)
		{
			return null;
		}
		if (!IsFinite(velocity))
		{
			velocity = Vector3.zero;
		}
		velocity = Vector3.ClampMagnitude(velocity, 40f);
		rig.enabled = false;
		Animator[] componentsInChildren = rig.GetComponentsInChildren<Animator>();
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].enabled = false;
		}
		Transform transform = ((rig.Root != null) ? rig.Root : rig.transform);
		Vector3 right = transform.right;
		Vector3 fwd = transform.forward;
		float k = Mathf.Clamp(rig.HipHeight / 0.95f, 0.35f, 3.5f);
		float massK = Mathf.Clamp(k * k * k, 0.3f, 6f);
		Transform transform2 = ((rig.Chest != null) ? rig.Chest : rig.Spine);
		List<Rigidbody> bodies = new List<Rigidbody>(11);
		BoxCollider boxCollider = rig.Hips.gameObject.AddComponent<BoxCollider>();
		boxCollider.center = new Vector3(0f, 0f, 0f);
		boxCollider.size = new Vector3(Local(rig.Hips, 0.32f), Local(rig.Hips, 0.26f), Local(rig.Hips, 0.22f));
		Rigidbody hips = Part(rig.Hips, 0.15f, boxCollider);
		Rigidbody chestRb = hips;
		if (transform2 != null && transform2 != rig.Hips)
		{
			BoxCollider boxCollider2 = transform2.gameObject.AddComponent<BoxCollider>();
			boxCollider2.center = new Vector3(0f, Local(transform2, 0.04f), 0f);
			boxCollider2.size = new Vector3(Local(transform2, 0.36f), Local(transform2, 0.42f), Local(transform2, 0.22f));
			chestRb = Part(transform2, 0.26f, boxCollider2);
			Joint(chestRb, hips, right, fwd, -25f, 25f, 15f, 15f);
		}
		if (rig.Head != null)
		{
			SphereCollider sphereCollider = rig.Head.gameObject.AddComponent<SphereCollider>();
			sphereCollider.center = new Vector3(0f, Local(rig.Head, 0.095f), Local(rig.Head, 0.015f));
			sphereCollider.radius = Local(rig.Head, 0.11f);
			Joint(Part(rig.Head, 0.08f, sphereCollider), chestRb, right, fwd, -40f, 25f, 25f, 30f);
		}
		Arm(rig.LUpperArm, rig.LForeArm, rig.LHand);
		Arm(rig.RUpperArm, rig.RForeArm, rig.RHand);
		Leg(rig.LThigh, rig.LShin, rig.LFoot);
		Leg(rig.RThigh, rig.RShin, rig.RFoot);
		GameObject player = CityPlayerSpawner.Player;
		CharacterController characterController = ((player != null) ? player.GetComponent<CharacterController>() : null);
		if (characterController != null)
		{
			foreach (Rigidbody item in bodies)
			{
				Collider[] components = item.GetComponents<Collider>();
				foreach (Collider collider in components)
				{
					Physics.IgnoreCollision(characterController, collider, ignore: true);
				}
			}
		}
		return bodies;
		void Arm(Transform upper, Transform fore, Transform hand)
		{
			if (!(upper == null) && !(fore == null))
			{
				Rigidbody rigidbody = Part(upper, 0.03f, Limb(upper, fore, 0.055f, 0f));
				Joint(rigidbody, chestRb, right, fwd, -70f, 70f, 55f, 35f);
				Joint(Part(fore, 0.025f, Limb(fore, hand, 0.045f, 0.1f)), rigidbody, right, fwd, -5f, 110f, 4f, 4f);
			}
		}
		static void Joint(Rigidbody body, Rigidbody parent, Vector3 twistAxisWorld, Vector3 swingAxisWorld, float low, float high, float swing1, float swing2)
		{
			CharacterJoint characterJoint = body.gameObject.AddComponent<CharacterJoint>();
			characterJoint.connectedBody = parent;
			characterJoint.axis = body.transform.InverseTransformDirection(twistAxisWorld).normalized;
			characterJoint.swingAxis = body.transform.InverseTransformDirection(swingAxisWorld).normalized;
			characterJoint.lowTwistLimit = new SoftJointLimit
			{
				limit = low
			};
			characterJoint.highTwistLimit = new SoftJointLimit
			{
				limit = high
			};
			characterJoint.swing1Limit = new SoftJointLimit
			{
				limit = swing1
			};
			characterJoint.swing2Limit = new SoftJointLimit
			{
				limit = swing2
			};
			characterJoint.enableProjection = true;
			characterJoint.projectionDistance = 0.04f;
			characterJoint.projectionAngle = 8f;
			characterJoint.enablePreprocessing = false;
		}
		void Leg(Transform thigh, Transform shin, Transform foot)
		{
			if (!(thigh == null) && !(shin == null))
			{
				Rigidbody rigidbody = Part(thigh, 0.1f, Limb(thigh, shin, 0.085f, 0f));
				Joint(rigidbody, hips, right, fwd, -30f, 80f, 25f, 15f);
				Joint(Part(shin, 0.06f, Limb(shin, foot, 0.06f, 0.08f)), rigidbody, right, fwd, -110f, 4f, 4f, 4f);
			}
		}
		CapsuleCollider Limb(Transform bone, Transform child, float radius, float extra)
		{
			CapsuleCollider capsuleCollider = bone.gameObject.AddComponent<CapsuleCollider>();
			Vector3 vector = ((child != null) ? child.localPosition : (Vector3.down * Local(bone, 0.3f)));
			int direction = ((!(Mathf.Abs(vector.x) > Mathf.Abs(vector.y))) ? ((Mathf.Abs(vector.y) > Mathf.Abs(vector.z)) ? 1 : 2) : ((!(Mathf.Abs(vector.x) > Mathf.Abs(vector.z))) ? 2 : 0));
			radius = Local(bone, radius);
			float num = vector.magnitude + Local(bone, extra);
			capsuleCollider.direction = direction;
			capsuleCollider.radius = radius;
			capsuleCollider.height = Mathf.Max(radius * 2f + 0.01f, num + radius);
			capsuleCollider.center = vector.normalized * (num * 0.5f);
			return capsuleCollider;
		}
		float Local(Transform bone, float worldSize)
		{
			float b = Mathf.Abs(bone.lossyScale.x);
			return worldSize * k / Mathf.Max(0.0001f, b);
		}
		Rigidbody Part(Transform bone, float massShare, Collider col)
		{
			if (!keepLayers)
			{
				bone.gameObject.layer = 2;
			}
			Rigidbody rigidbody = bone.gameObject.AddComponent<Rigidbody>();
			rigidbody.mass = 72f * massShare * massK;
			rigidbody.linearDamping = 0.05f;
			rigidbody.angularDamping = 0.6f;
			rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
			rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
			rigidbody.solverIterations = 12;
			rigidbody.maxDepenetrationVelocity = 4f;
			rigidbody.linearVelocity = velocity;
			bodies.Add(rigidbody);
			return rigidbody;
		}
	}

	internal static bool IsFinite(Vector3 v)
	{
		if (!float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) && !float.IsInfinity(v.x) && !float.IsInfinity(v.y))
		{
			return !float.IsInfinity(v.z);
		}
		return false;
	}

	public static void Remove(List<Rigidbody> bodies)
	{
		if (bodies == null)
		{
			return;
		}
		foreach (Rigidbody body in bodies)
		{
			if (body != null)
			{
				Joint[] components = body.GetComponents<Joint>();
				for (int i = 0; i < components.Length; i++)
				{
					Object.DestroyImmediate(components[i]);
				}
			}
		}
		foreach (Rigidbody body2 in bodies)
		{
			if (!(body2 == null))
			{
				Collider[] components2 = body2.GetComponents<Collider>();
				for (int i = 0; i < components2.Length; i++)
				{
					Object.DestroyImmediate(components2[i]);
				}
				Object.DestroyImmediate(body2);
			}
		}
		bodies.Clear();
	}

	public static bool Still(List<Rigidbody> bodies, float speed = 0.35f)
	{
		if (bodies == null || bodies.Count == 0 || bodies[0] == null)
		{
			return true;
		}
		return bodies[0].linearVelocity.sqrMagnitude < speed * speed;
	}

	public static Vector3 GroundUnder(Vector3 hips, float maxDrop = 3f)
	{
		int layerMask = -517;
		if (Physics.Raycast(hips + Vector3.up * 0.4f, Vector3.down, out var hitInfo, maxDrop + 0.4f, layerMask, QueryTriggerInteraction.Ignore))
		{
			return hitInfo.point;
		}
		return hips;
	}

	public static void Ignore(List<Rigidbody> bodies, IReadOnlyList<Collider> colliders)
	{
		if (bodies == null || colliders == null)
		{
			return;
		}
		foreach (Rigidbody body in bodies)
		{
			if (!(body != null))
			{
				continue;
			}
			Collider[] components = body.GetComponents<Collider>();
			foreach (Collider collider in components)
			{
				foreach (Collider collider2 in colliders)
				{
					if (collider2 != null)
					{
						Physics.IgnoreCollision(collider, collider2, ignore: true);
					}
				}
			}
		}
	}
}
