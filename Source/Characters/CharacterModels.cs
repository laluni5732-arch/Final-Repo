using Bounties;
using UnityEngine;

namespace Characters;

public static class CharacterModels
{
	public static BountyRig Spawn(CharacterDefinition def, Transform parent, float stride = 0.6f, float heightOverride = 0f)
	{
		return Spawn((def != null) ? def.model : null, (def != null) ? def.modelYaw : 0f, parent, stride, (heightOverride > 0f) ? heightOverride : ((def != null) ? def.height : 1.8f));
	}

	public static BountyRig Spawn(GameObject model, float yaw, Transform parent, float stride, float height)
	{
		GameObject gameObject;
		if (model != null)
		{
			gameObject = Object.Instantiate(model, parent);
			gameObject.name = "Model";
		}
		else
		{
			gameObject = GameObject.CreatePrimitive(PrimitiveType.Capsule);
			gameObject.name = "Model (placeholder)";
			gameObject.transform.SetParent(parent, worldPositionStays: false);
		}
		Transform transform = gameObject.transform;
		transform.localPosition = Vector3.zero;
		transform.localRotation = Quaternion.identity;
		if (float.IsNaN(yaw))
		{
			yaw = FacingYaw(gameObject, parent);
		}
		transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
		Collider[] componentsInChildren = gameObject.GetComponentsInChildren<Collider>(includeInactive: true);
		foreach (Collider obj in componentsInChildren)
		{
			if (Application.isPlaying)
			{
				Object.Destroy(obj);
			}
			else
			{
				Object.DestroyImmediate(obj);
			}
		}
		SkinnedMeshRenderer[] componentsInChildren2 = gameObject.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);
		for (int i = 0; i < componentsInChildren2.Length; i++)
		{
			componentsInChildren2[i].updateWhenOffscreen = true;
		}
		Renderer[] componentsInChildren3 = gameObject.GetComponentsInChildren<Renderer>();
		if (componentsInChildren3.Length != 0)
		{
			Bounds bounds = Bounds(componentsInChildren3);
			if (bounds.size.y > 0.01f)
			{
				transform.localScale *= height / bounds.size.y;
			}
			bounds = Bounds(componentsInChildren3);
			transform.position += Vector3.up * (parent.position.y - bounds.min.y);
		}
		if (model == null)
		{
			return null;
		}
		BountyRig bountyRig = gameObject.AddComponent<BountyRig>();
		bountyRig.Hunch = 0f;
		bountyRig.AlwaysPose = true;
		bountyRig.Stride = Mathf.Max(0.3f, height * stride / 1.8f);
		bountyRig.Init(parent, null);
		return bountyRig;
	}

	private static float FacingYaw(GameObject go, Transform parent)
	{
		Transform transform = null;
		Transform transform2 = null;
		Transform[] componentsInChildren = go.GetComponentsInChildren<Transform>(includeInactive: true);
		foreach (Transform transform3 in componentsInChildren)
		{
			string text = transform3.name.ToLowerInvariant();
			if (transform == null)
			{
				switch (text)
				{
				case "upperarm_l":
				case "leftarm":
				case "mixamorig:leftarm":
				case "l_upperarm":
				case "upperarm.l":
					transform = transform3;
					break;
				}
			}
			if (transform2 == null)
			{
				switch (text)
				{
				case "upperarm_r":
				case "rightarm":
				case "mixamorig:rightarm":
				case "r_upperarm":
				case "upperarm.r":
					transform2 = transform3;
					break;
				}
			}
		}
		if (transform == null || transform2 == null)
		{
			return 0f;
		}
		Vector3 to = Vector3.Cross(parent.InverseTransformDirection(transform2.position - transform.position), Vector3.up);
		to.y = 0f;
		if (to.sqrMagnitude < 1E-06f)
		{
			return 0f;
		}
		return 0f - Vector3.SignedAngle(Vector3.forward, to, Vector3.up);
	}

	private static Bounds Bounds(Renderer[] rs)
	{
		Bounds bounds = rs[0].bounds;
		foreach (Renderer renderer in rs)
		{
			bounds.Encapsulate(renderer.bounds);
		}
		return bounds;
	}
}
