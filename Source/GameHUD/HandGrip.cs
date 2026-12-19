using UnityEngine;

namespace GameHUD;

public struct HandGrip
{
	public bool valid;

	public GripKind kind;

	public Vector3 point;

	public Vector3 axis;

	public Vector3 back;

	public float fingers;

	public float index;

	public float thumb;

	public static HandGrip Rod(Vector3 point, Vector3 thumbAxis, Vector3 back, float fingers = 0.92f, float index = -1f, float thumb = 0.8f)
	{
		return new HandGrip
		{
			valid = true,
			kind = GripKind.Rod,
			point = point,
			axis = thumbAxis.normalized,
			back = back.normalized,
			fingers = fingers,
			index = ((index < 0f) ? fingers : index),
			thumb = thumb
		};
	}

	public static HandGrip Palm(Vector3 point, Vector3 fingerDir, Vector3 back, float fingers = 0.3f, float thumb = 0.35f)
	{
		return new HandGrip
		{
			valid = true,
			kind = GripKind.Palm,
			point = point,
			axis = fingerDir.normalized,
			back = back.normalized,
			fingers = fingers,
			index = fingers,
			thumb = thumb
		};
	}

	public HandGrip World(Transform t)
	{
		HandGrip result = this;
		result.point = t.TransformPoint(point);
		result.axis = t.TransformDirection(axis);
		result.back = t.TransformDirection(back);
		return result;
	}
}
