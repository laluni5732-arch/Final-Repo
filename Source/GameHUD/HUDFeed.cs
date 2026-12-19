using System;
using UnityEngine;

namespace GameHUD;

public static class HUDFeed
{
	public static event Action<string, string, Color> Posted;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		HUDFeed.Posted = null;
	}

	public static void Post(string title, string detail, Color color)
	{
		HUDFeed.Posted?.Invoke(title, detail, color);
	}
}
