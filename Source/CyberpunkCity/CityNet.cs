using System;
using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity;

public static class CityNet
{
	public enum NetRole
	{
		Offline,
		Host,
		Client
	}

	public static double Clock;

	public static readonly List<Transform> OtherPlayers = new List<Transform>();

	public static Action<int, int, int> ElevatorPress;

	public static Func<CityVehicle, bool> DriveRequest;

	public static Action<CityVehicle> DriveExited;

	public static Func<CityVehicle, bool> RideRequest;

	public static Action<CityVehicle> RideExited;

	public static byte LocalId;

	public static Action<CityVehicle> KnockedLoose;

	public static Action<CityVehicle, int, float> VehicleRecycled;

	public static NetRole Role { get; set; }

	public static bool IsClient => Role == NetRole.Client;

	public static bool IsHost => Role == NetRole.Host;

	public static bool Authority => Role != NetRole.Client;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Role = NetRole.Offline;
		Clock = 0.0;
		OtherPlayers.Clear();
		ElevatorPress = null;
		DriveRequest = null;
		DriveExited = null;
		RideRequest = null;
		RideExited = null;
		LocalId = 0;
		KnockedLoose = null;
		VehicleRecycled = null;
	}

	public static void RegisterPlayer(Transform t)
	{
		if (t != null && !OtherPlayers.Contains(t))
		{
			OtherPlayers.Add(t);
		}
	}

	public static void UnregisterPlayer(Transform t)
	{
		OtherPlayers.Remove(t);
	}

	public static bool AnyoneNear(Vector3 point, float radius)
	{
		float num = radius * radius;
		CityPlayerController active = CityPlayerController.Active;
		if (active != null)
		{
			Vector3 vector = active.transform.position - point;
			vector.y *= 0.5f;
			if (vector.sqrMagnitude < num)
			{
				return true;
			}
		}
		for (int num2 = OtherPlayers.Count - 1; num2 >= 0; num2--)
		{
			Transform transform = OtherPlayers[num2];
			if (transform == null)
			{
				OtherPlayers.RemoveAt(num2);
			}
			else if (transform.gameObject.activeInHierarchy)
			{
				Vector3 vector2 = transform.position - point;
				vector2.y *= 0.5f;
				if (vector2.sqrMagnitude < num)
				{
					return true;
				}
			}
		}
		return false;
	}

	public static List<Vector3> PeoplePositions(List<Vector3> into)
	{
		into.Clear();
		CityPlayerController active = CityPlayerController.Active;
		if (active != null && active.isActiveAndEnabled)
		{
			into.Add(active.transform.position);
		}
		for (int num = OtherPlayers.Count - 1; num >= 0; num--)
		{
			Transform transform = OtherPlayers[num];
			if (transform == null)
			{
				OtherPlayers.RemoveAt(num);
			}
			else if (transform.gameObject.activeInHierarchy)
			{
				into.Add(transform.position);
			}
		}
		return into;
	}
}
