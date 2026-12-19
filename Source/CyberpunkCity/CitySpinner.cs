using UnityEngine;

namespace CyberpunkCity;

public class CitySpinner : MonoBehaviour
{
	public enum Mode
	{
		Spin,
		Sweep
	}

	public Mode mode;

	[Tooltip("Spin: degrees per second around the local axis.")]
	public Vector3 spinAxis = Vector3.up;

	public float spinSpeed = 20f;

	[Tooltip("Sweep: yaw range in degrees, pitch range in degrees, speed.")]
	public float sweepYaw = 60f;

	public float sweepPitch = 15f;

	public float sweepSpeed = 0.3f;

	public float phase;

	private Quaternion _baseRotation;

	private void Start()
	{
		_baseRotation = base.transform.localRotation;
	}

	private void Update()
	{
		if (mode == Mode.Spin)
		{
			base.transform.Rotate(spinAxis, spinSpeed * Time.deltaTime, Space.Self);
			return;
		}
		float num = Time.time * sweepSpeed + phase;
		float y = Mathf.Sin(num) * sweepYaw;
		float x = Mathf.Sin(num * 0.73f + 1.3f) * sweepPitch;
		base.transform.localRotation = Quaternion.Euler(0f, y, 0f) * _baseRotation * Quaternion.Euler(x, 0f, 0f);
	}
}
