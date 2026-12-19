using CyberpunkCity;
using UnityEngine;

namespace Districts;

public class DistrictsRunner : MonoBehaviour
{
	private float _next;

	private void Update()
	{
		if (CityPlayerSpawner.Player == null)
		{
			HumanFactory.WarmStep();
		}
		if (!(Time.unscaledTime < _next))
		{
			_next = Time.unscaledTime + 0.5f;
			GameObject player = CityPlayerSpawner.Player;
			if (player != null && player.GetComponent<ZoneGuard>() == null)
			{
				player.AddComponent<ZoneGuard>();
			}
		}
	}
}
