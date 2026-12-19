using System;
using UnityEngine;

namespace CyberpunkCity;

public static class CityPlayerSpawner
{
	private static GameObject _player;

	public static GameObject Player => _player;

	public static event Action<GameObject> PlayerSpawned;

	public static void SpawnOrMove(CyberpunkCityGenerator gen)
	{
		Vector3 position;
		Quaternion rotation;
		if (gen.customSpawnPoint != null)
		{
			position = gen.customSpawnPoint.position;
			rotation = gen.customSpawnPoint.rotation;
		}
		else if (gen.SpawnPoint != null)
		{
			position = gen.SpawnPoint.transform.position;
			rotation = gen.SpawnPoint.transform.rotation;
		}
		else
		{
			position = gen.FallbackSpawnPosition;
			rotation = gen.FallbackSpawnRotation;
		}
		position += Vector3.up * 0.05f;
		if (_player != null)
		{
			CityPlayerController component = _player.GetComponent<CityPlayerController>();
			if (component != null)
			{
				component.Teleport(position, rotation);
				return;
			}
			CharacterController component2 = _player.GetComponent<CharacterController>();
			if (component2 != null)
			{
				component2.enabled = false;
			}
			_player.transform.SetPositionAndRotation(position, rotation);
			if (component2 != null)
			{
				component2.enabled = true;
			}
			return;
		}
		Camera[] array = UnityEngine.Object.FindObjectsByType<Camera>();
		foreach (Camera camera in array)
		{
			if (camera.CompareTag("MainCamera") && camera.gameObject.scene == gen.gameObject.scene)
			{
				camera.gameObject.SetActive(value: false);
			}
		}
		if (gen.playerPrefab != null)
		{
			_player = UnityEngine.Object.Instantiate(gen.playerPrefab, position, rotation);
			_player.name = gen.playerPrefab.name;
			if (_player.GetComponent<CityPlayerController>() != null && _player.GetComponent<CityPlayerDriver>() == null)
			{
				_player.AddComponent<CityPlayerDriver>();
			}
		}
		else
		{
			_player = CityPlayerController.CreateDefault(position, rotation).gameObject;
		}
		CityPlayerSpawner.PlayerSpawned?.Invoke(_player);
	}
}
