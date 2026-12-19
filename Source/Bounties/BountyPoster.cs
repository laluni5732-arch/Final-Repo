using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bounties;

[DisallowMultipleComponent]
public class BountyPoster : MonoBehaviour
{
	public PosterStyle style;

	public Renderer target;

	public float phase;

	internal static readonly List<BountyPoster> All = new List<BountyPoster>();

	internal BountyDefinition shown;

	internal bool hasShown;

	internal float flashUntil = -1f;

	internal BountyDefinition pending;

	internal Vector3 pos;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		All.Clear();
	}

	private void OnEnable()
	{
		All.Add(this);
		pos = base.transform.position;
		if (target == null)
		{
			target = GetComponent<Renderer>();
		}
		if (Application.isPlaying)
		{
			BountyPosterBoard.Ensure();
		}
	}

	private void OnDisable()
	{
		All.Remove(this);
	}

	public static BountyPoster Create(Transform parent, Vector3 center, Vector3 outward, float height, PosterStyle style, float phase)
	{
		outward.y = 0f;
		if (outward.sqrMagnitude < 0.0001f)
		{
			outward = Vector3.forward;
		}
		GameObject obj = new GameObject((style == PosterStyle.Screen) ? "Wanted Screen" : "Wanted Poster");
		obj.transform.SetParent(parent, worldPositionStays: false);
		obj.transform.SetPositionAndRotation(center, Quaternion.LookRotation(-outward.normalized, Vector3.up));
		obj.transform.localScale = new Vector3(height * (32f / 45f), height, 1f);
		obj.AddComponent<MeshFilter>().sharedMesh = BountyPosterArt.Quad;
		MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
		meshRenderer.sharedMaterial = BountyPosterArt.Placeholder(style);
		meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
		BountyPoster bountyPoster = obj.AddComponent<BountyPoster>();
		bountyPoster.style = style;
		bountyPoster.target = meshRenderer;
		bountyPoster.phase = phase;
		return bountyPoster;
	}
}
