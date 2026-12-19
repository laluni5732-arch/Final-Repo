using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity;

public class CityInteriorVolume : MonoBehaviour
{
	private static readonly List<CityInteriorVolume> Active = new List<CityInteriorVolume>();

	[Tooltip("Room type, e.g. Hideout, NoodleBar, Arcade, Clinic, Club.")]
	public string roomType;

	[Tooltip("World-space bounds of the room.")]
	public Bounds bounds;

	[Tooltip("World position of the doorway (floor level, middle of the wall).")]
	public Vector3 doorPosition;

	[Tooltip("Direction pointing out of the building through the door.")]
	public Vector3 doorOutward;

	public static IReadOnlyList<CityInteriorVolume> All => Active;

	private void OnEnable()
	{
		if (!Active.Contains(this))
		{
			Active.Add(this);
		}
	}

	private void OnDisable()
	{
		Active.Remove(this);
	}

	public static CityInteriorVolume Find(Vector3 p)
	{
		for (int i = 0; i < Active.Count; i++)
		{
			if (Active[i] != null && Active[i].bounds.Contains(p))
			{
				return Active[i];
			}
		}
		return null;
	}

	public static bool IsInside(Vector3 p)
	{
		return Find(p) != null;
	}

	private void OnDrawGizmosSelected()
	{
		Gizmos.color = new Color(1f, 0.3f, 0.8f, 0.6f);
		Gizmos.DrawWireCube(bounds.center, bounds.size);
		Gizmos.color = Color.cyan;
		Gizmos.DrawLine(doorPosition + Vector3.up, doorPosition + Vector3.up + doorOutward * 2f);
	}
}
