using UnityEngine;

namespace Story;

public sealed class CrewMissionSpec
{
	public int token;

	public byte owner;

	public string ownerName = "";

	public bool gig;

	public string missionId = "";

	public int zone;

	public int seed;

	public int level;

	public Vector3 above;

	public Vector3 outward;

	public Vector3 exit;

	public Quaternion exitRot = Quaternion.identity;

	public string facility = "";

	public Vector3 doorPos;

	public Vector3 doorForward;

	public string title = "";

	public Color color = Color.white;
}
