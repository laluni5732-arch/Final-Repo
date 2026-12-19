using UnityEngine;

namespace GameHUD;

public sealed class ItemModel
{
	public HoldStyle style;

	public Mesh body;

	public Mesh slide;

	public Mesh mag;

	public int[] bodySlots;

	public int[] slideSlots;

	public int[] magSlots;

	public Vector3 slideTravel;

	public bool pumpAction;

	public Vector3 magEject;

	public HandGrip magGrip;

	public Vector3 muzzle;

	public Vector3 stock;

	public Vector3 loadPort;

	public HandGrip right;

	public HandGrip left;

	public Bounds bounds;

	public Mesh irons;

	public int[] ironSlots;

	public bool hasIrons;

	public Vector3 ironSight;

	public float ironRelief = 0.22f;

	public bool hasRail;

	public Vector3 opticMount;

	public bool opticOnSlide;

	public bool TwoHanded => left.valid;
}
