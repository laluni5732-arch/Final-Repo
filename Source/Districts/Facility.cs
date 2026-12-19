using System.Collections.Generic;
using UnityEngine;
using Vehicles;

namespace Districts;

public sealed class Facility
{
	public FacilityKind kind;

	public ZoneId zone;

	public string id;

	public string name;

	public Transform root;

	public Vector3 door;

	public Vector3 outward;

	public Vector3 curb;

	public readonly List<Pose> beds = new List<Pose>();

	public long price;

	public int number;

	public readonly List<Pose> standSpots = new List<Pose>();

	public readonly List<Pose> cells = new List<Pose>();

	public PublicGarage garage;

	public string ZoneName => CityZones.Get(zone).displayName;
}
