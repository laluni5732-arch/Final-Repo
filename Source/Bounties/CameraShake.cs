using UnityEngine;

namespace Bounties;

public class CameraShake : MonoBehaviour
{
	private float _amp;

	private float _end;

	private float _duration = 1f;

	private Vector3 _offset;

	public void Add(float amplitude, float duration)
	{
		_amp = Mathf.Max(_amp * Mathf.Clamp01((_end - Time.time) / _duration), 0f) + amplitude;
		_duration = Mathf.Max(0.05f, duration);
		_end = Time.time + _duration;
	}

	private void LateUpdate()
	{
		base.transform.localPosition -= _offset;
		_offset = Vector3.zero;
		float num = _end - Time.time;
		if (!(num <= 0f))
		{
			float num2 = _amp * (num / _duration);
			float num3 = Time.time * 38f;
			_offset = new Vector3(Mathf.PerlinNoise(num3, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, num3) - 0.5f, 0f) * (num2 * 0.12f);
			base.transform.localPosition += _offset;
		}
	}

	private void OnDisable()
	{
		base.transform.localPosition -= _offset;
		_offset = Vector3.zero;
	}
}
