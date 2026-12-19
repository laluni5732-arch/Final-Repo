using System;
using UnityEngine;

namespace Bounties;

public class FXAnimator : MonoBehaviour
{
	public float duration = 0.5f;

	public Action<float> update;

	private float _t;

	private void Update()
	{
		_t += Time.deltaTime;
		float num = Mathf.Clamp01(_t / Mathf.Max(0.01f, duration));
		try
		{
			update?.Invoke(num);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
			UnityEngine.Object.Destroy(base.gameObject);
			return;
		}
		if (num >= 1f)
		{
			UnityEngine.Object.Destroy(base.gameObject);
		}
	}

	public void Stop()
	{
		if (duration - _t > 0.2f)
		{
			_t = duration - 0.2f;
		}
	}
}
