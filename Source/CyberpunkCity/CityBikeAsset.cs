using UnityEngine;

namespace CyberpunkCity;

public class CityBikeAsset : ScriptableObject
{
	public const string ResourcePath = "Vehicles/Motorcycle";

	public Mesh body;

	public Mesh lod;

	public Mesh frontWheel;

	public Mesh rearWheel;

	public Mesh bars;

	public int[] bodySlots;

	public int[] lodSlots;

	public int[] frontWheelSlots;

	public int[] rearWheelSlots;

	public int[] barSlots;

	[Header("Measurements (metres)")]
	public float length;

	[Header("Measurements (metres)")]
	public float width;

	[Header("Measurements (metres)")]
	public float height;

	[Header("Measurements (metres)")]
	public float wheelRadius;

	[Header("Measurements (metres)")]
	public float frontAxleZ;

	[Header("Measurements (metres)")]
	public float rearAxleZ;

	[Header("Handlebars")]
	[Tooltip("Pivot of the bars on the steering head (local).")]
	public Vector3 barPivot;

	[Tooltip("Bars frame: Z down the fork towards the front axle, X to the right.")]
	public Quaternion barRotation = Quaternion.identity;

	[Tooltip("Centre of the bars to each grip, metres.")]
	public float gripHalfWidth = 0.2f;

	[Header("Rider")]
	public Vector3 riderHip;

	[Header("Rider")]
	public Vector3 pillionHip;

	[Header("Rider")]
	public Vector3 riderEye;

	public float mass = 300f;

	public static CityCarFactory.Slot[] Slots(int[] s)
	{
		if (s == null)
		{
			return new CityCarFactory.Slot[0];
		}
		CityCarFactory.Slot[] array = new CityCarFactory.Slot[s.Length];
		for (int i = 0; i < s.Length; i++)
		{
			array[i] = (CityCarFactory.Slot)s[i];
		}
		return array;
	}
}
