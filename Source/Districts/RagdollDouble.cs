using System;
using System.Collections.Generic;
using Bounties;
using Characters;
using CyberpunkCity;
using UnityEngine;
using UnityEngine.Rendering;

namespace Districts;

public sealed class RagdollDouble
{
	private readonly float _born;

	private static readonly List<RagdollDouble> Live = new List<RagdollDouble>();

	public GameObject Root { get; private set; }

	public BountyRig Rig { get; private set; }

	public List<Rigidbody> Bodies { get; private set; }

	public bool Alive => Root != null;

	public float Age => Time.time - _born;

	public Transform Hips
	{
		get
		{
			if (!(Rig != null) || !(Rig.Hips != null))
			{
				if (!(Root != null))
				{
					return null;
				}
				return Root.transform;
			}
			return Rig.Hips;
		}
	}

	public bool Settled
	{
		get
		{
			if (Bodies != null && Bodies.Count != 0)
			{
				if (HumanRagdoll.Still(Bodies, 0.4f))
				{
					return Age > 0.8f;
				}
				return false;
			}
			return Age > 1.5f;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Live.Clear();
	}

	private RagdollDouble()
	{
		_born = Time.time;
	}

	public static RagdollDouble Spawn(CharacterDefinition def, Vector3 position, Quaternion rotation, Vector3 velocity, string name = "Ragdoll")
	{
		if (!HumanRagdoll.IsFinite(position))
		{
			return null;
		}
		RagdollDouble ragdollDouble = new RagdollDouble();
		try
		{
			ragdollDouble.Root = new GameObject(name);
			ragdollDouble.Root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
			ragdollDouble.Rig = ((def != null && def.model != null) ? CharacterModels.Spawn(def, ragdollDouble.Root.transform) : null);
			Renderer[] componentsInChildren = ragdollDouble.Root.GetComponentsInChildren<Renderer>();
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].shadowCastingMode = ShadowCastingMode.On;
			}
			if (ragdollDouble.Rig != null)
			{
				ragdollDouble.Rig.ApplyNow();
				ragdollDouble.Bodies = HumanRagdoll.Make(ragdollDouble.Rig, velocity);
			}
			if (ragdollDouble.Bodies == null || ragdollDouble.Bodies.Count == 0)
			{
				ragdollDouble.Bodies = new List<Rigidbody>();
				CapsuleCollider capsuleCollider = ragdollDouble.Root.AddComponent<CapsuleCollider>();
				float num = (capsuleCollider.height = ((def != null) ? Mathf.Max(0.6f, def.height) : 1.8f));
				capsuleCollider.radius = Mathf.Clamp(num * 0.16f, 0.2f, 0.5f);
				capsuleCollider.center = new Vector3(0f, num * 0.5f, 0f);
				ragdollDouble.Root.layer = 2;
				Rigidbody rigidbody = ragdollDouble.Root.AddComponent<Rigidbody>();
				rigidbody.mass = 70f;
				rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
				rigidbody.linearVelocity = Vector3.ClampMagnitude(velocity, 40f);
				rigidbody.angularVelocity = ragdollDouble.Root.transform.right * UnityEngine.Random.Range(1.5f, 3f);
				ragdollDouble.Bodies.Add(rigidbody);
				GameObject player = CityPlayerSpawner.Player;
				CharacterController characterController = ((player != null) ? player.GetComponent<CharacterController>() : null);
				if (characterController != null)
				{
					Physics.IgnoreCollision(characterController, capsuleCollider, ignore: true);
				}
			}
			Live.Add(ragdollDouble);
			return ragdollDouble;
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
			ragdollDouble.Destroy();
			return null;
		}
	}

	public void Push(Vector3 velocity)
	{
		if (Bodies == null || !HumanRagdoll.IsFinite(velocity))
		{
			return;
		}
		velocity = Vector3.ClampMagnitude(velocity, 40f);
		foreach (Rigidbody body in Bodies)
		{
			if (body != null)
			{
				body.linearVelocity += velocity;
			}
		}
	}

	public void Destroy()
	{
		Live.Remove(this);
		if (Root != null)
		{
			UnityEngine.Object.Destroy(Root);
		}
		Root = null;
		Rig = null;
		Bodies = null;
	}

	public static void DestroyAll()
	{
		RagdollDouble[] array = Live.ToArray();
		for (int i = 0; i < array.Length; i++)
		{
			array[i].Destroy();
		}
		Live.Clear();
	}
}
