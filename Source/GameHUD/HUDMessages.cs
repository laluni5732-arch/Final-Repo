using System;
using UnityEngine;

namespace GameHUD;

public static class HUDMessages
{
	public static event Action<string, Color> Posted;

	public static void Show(string message)
	{
		Show(message, HUDTheme.TextMain);
	}

	public static void Show(string message, Color color)
	{
		HUDMessages.Posted?.Invoke(message, color);
	}
}
