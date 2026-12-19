using UnityEngine;

namespace CyberpunkCity;

public class CityMovingPlatform : MonoBehaviour
{
	public Vector3 Delta { get; private set; }

	public int Frame { get; private set; } = -1;

	public void MoveTo(Vector3 position)
	{
		Delta = position - base.transform.position;
		Frame = Time.frameCount;
		if (Delta.sqrMagnitude > 0f)
		{
			base.transform.position = position;
			Physics.SyncTransforms();
		}
	}

	public void ResetTracking()
	{
		Delta = Vector3.zero;
		Frame = -1;
	}
}
