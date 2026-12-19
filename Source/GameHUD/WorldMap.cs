using CyberpunkCity;
using UnityEngine;

namespace GameHUD;

[DisallowMultipleComponent]
public class WorldMap : MonoBehaviour
{
	private void Update()
	{
		if (!OverlayWindow.IsOpen && OverlayWindow.CanOpenFromKey() && Keybinds.Down(GameAction.WorldMap, allowMouse: false))
		{
			OverlayWindow.Open<WorldMapScreen>();
		}
	}
}
