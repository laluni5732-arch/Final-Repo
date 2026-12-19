using System.Collections.Generic;
using UnityEngine;

namespace Story;

public sealed class StoryArena
{
	public string id;

	public string caption;

	public Transform root;

	public Vector3 spawn;

	public Quaternion spawnRot = Quaternion.identity;

	public Vector3 exit;

	public Quaternion exitRot = Quaternion.identity;

	public bool interior = true;

	public float floorY;

	public readonly List<Vector3> enemySpots = new List<Vector3>();

	public readonly List<Vector3> waveSpots = new List<Vector3>();

	public Vector3 bossSpot;

	public StoryProp loot;

	public bool hasLootSpot;

	public Pose lootSpot;

	public readonly List<Pose> useSpots = new List<Pose>();

	public StoryProp exitDoor;

	public GameObject reveal;

	public Bounds inner;

	public bool hasInner;

	public readonly List<Bounds> keepClear = new List<Bounds>();

	public Vector3 Facing(Vector3 from)
	{
		if (!(root != null))
		{
			return Vector3.forward;
		}
		return root.position - from;
	}

	public void SetInner(float w, float d, float h, float x = 0f, float z = 0f)
	{
		inner = new Bounds(new Vector3(x, h * 0.5f, z), new Vector3(w, h, d));
		hasInner = true;
	}
}
