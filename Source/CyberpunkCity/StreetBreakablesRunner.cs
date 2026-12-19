using UnityEngine;

namespace CyberpunkCity;

internal sealed class StreetBreakablesRunner : MonoBehaviour
{
	private float _next;

	private void LateUpdate()
	{
		if (!(Time.unscaledTime < _next))
		{
			_next = Time.unscaledTime + 0.5f;
			StreetBreakables.Tick(Camera.main);
		}
	}
}
