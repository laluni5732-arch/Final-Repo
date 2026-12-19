using UnityEngine;

namespace Districts;

internal sealed class EmtCallJanitor : MonoBehaviour
{
	public EmtCall call;

	private void Update()
	{
		if (call != null)
		{
			call.Tick(Time.deltaTime);
		}
	}
}
