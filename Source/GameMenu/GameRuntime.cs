using System;
using System.Collections;
using Characters;
using CyberpunkCity;
using Devices;
using Districts;
using GameHUD;
using Progression;
using Story;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vehicles;

namespace GameMenu;

public class GameRuntime : MonoBehaviour
{
	private GameObject _handledPlayer;

	private float _autosaveTimer;

	public static GameRuntime Instance { get; private set; }

	public bool Loading { get; private set; }

	public bool Restoring { get; private set; }

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Instance = null;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Boot()
	{
		GameSettings.Load();
		GameSettings.ApplyAll();
		ContactsBook.MainMenuClock = () => GameFlow.PlaySeconds;
		DeviceSounds.Silent = () => PauseMenu.IsPaused || !GameFlow.InGame;
		Ensure();
	}

	public static GameRuntime Ensure()
	{
		if (Instance != null)
		{
			return Instance;
		}
		GameObject obj = new GameObject("[Game Runtime]");
		UnityEngine.Object.DontDestroyOnLoad(obj);
		Instance = obj.AddComponent<GameRuntime>();
		obj.AddComponent<SettingsRuntime>();
		return Instance;
	}

	private void Awake()
	{
		if (Instance != null && Instance != this)
		{
			UnityEngine.Object.Destroy(base.gameObject);
			return;
		}
		Instance = this;
		CityPlayerSpawner.PlayerSpawned -= OnPlayerSpawned;
		CityPlayerSpawner.PlayerSpawned += OnPlayerSpawned;
	}

	private void OnDestroy()
	{
		CityPlayerSpawner.PlayerSpawned -= OnPlayerSpawned;
		if (Instance == this)
		{
			Instance = null;
		}
	}

	private void Update()
	{
		GameObject player = CityPlayerSpawner.Player;
		if (player != null && player != _handledPlayer)
		{
			OnPlayerSpawned(player);
		}
		if (!GameFlow.InGame || Loading || PauseMenu.IsPaused)
		{
			return;
		}
		GameFlow.PlaySeconds += Time.unscaledDeltaTime;
		if (GameFlow.AutosaveSeconds > 0f && (_autosaveTimer += Time.unscaledDeltaTime) >= GameFlow.AutosaveSeconds)
		{
			_autosaveTimer = 0f;
			if (GameFlow.Save(manual: false))
			{
				SaveIndicator.Flash("AUTOSAVED");
			}
		}
	}

	private void OnApplicationQuit()
	{
		if (GameFlow.InGame && !Loading)
		{
			GameFlow.Save(manual: false);
		}
	}

	private void OnPlayerSpawned(GameObject player)
	{
		if (player == null || player == _handledPlayer)
		{
			return;
		}
		_handledPlayer = player;
		_autosaveTimer = 0f;
		SettingsRuntime.ApplyToNewPlayer(player);
		PauseMenu.Ensure();
		LaunchMode launch = GameFlow.Launch;
		GameFlow.Launch = LaunchMode.Auto;
		SaveData saveData = ((launch == LaunchMode.NewGame) ? null : SaveSystem.Peek());
		CharacterDefinition character = CharacterRoster.Resolve((launch == LaunchMode.NewGame) ? GameFlow.NewGameCharacter : saveData?.character);
		try
		{
			PlayerCharacter.Equip(player, character);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		if (player.GetComponent<ProgressionRuntime>() == null)
		{
			player.AddComponent<ProgressionRuntime>();
		}
		if (saveData != null)
		{
			Restoring = true;
			GameFlow.PlaySeconds = saveData.playSeconds;
			try
			{
				SaveSystem.RestoreImmediate(player, saveData);
			}
			catch (Exception exception2)
			{
				Debug.LogException(exception2);
			}
			StartCoroutine(FinishRestore(player, saveData, character));
			return;
		}
		GameFlow.PlaySeconds = 0f;
		try
		{
			PlayerProgress.Load(null);
			OwnedCars.Restore(null);
			DistrictState.Load(null);
			ContactsBook.Load(null);
			StoryState.Load(null, launch == LaunchMode.NewGame);
			NetAccounts.SignIn();
		}
		catch (Exception exception3)
		{
			Debug.LogException(exception3);
		}
		StartCoroutine(SaveNewGame(player));
		try
		{
			StoryDirector.Begin(player, character);
		}
		catch (Exception exception4)
		{
			Debug.LogException(exception4);
		}
	}

	private IEnumerator FinishRestore(GameObject player, SaveData save, CharacterDefinition character)
	{
		yield return null;
		try
		{
			if (player != null)
			{
				SaveSystem.RestorePosition(player, save);
				SaveSystem.RestoreSession(save);
				OwnedCars.Restore(save.cars);
			}
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		Restoring = false;
		try
		{
			if (player != null)
			{
				StoryDirector.Begin(player, character);
			}
		}
		catch (Exception exception2)
		{
			Debug.LogException(exception2);
		}
	}

	private IEnumerator SaveNewGame(GameObject player)
	{
		yield return null;
		yield return null;
		if (player != null && player == CityPlayerSpawner.Player)
		{
			GameFlow.Save(manual: false);
		}
	}

	public void LoadScene(string scene)
	{
		if (!Loading)
		{
			if (!GameFlow.CanLoad(scene))
			{
				Debug.LogError("[GameMenu] Scene '" + scene + "' can't be loaded. Add it to File ▸ Build Profiles ▸ Scene List.");
			}
			else
			{
				StartCoroutine(LoadRoutine(scene));
			}
		}
	}

	private IEnumerator LoadRoutine(string scene)
	{
		Loading = true;
		PauseMenu.ForceResume();
		Time.timeScale = 1f;
		AudioListener.pause = false;
		CityPlayerController.UIWantsCursor = false;
		CityPlayerController.UIWantsKeyboard = false;
		bool flag = scene == GameFlow.MenuScene;
		LoadingScreen.Show(flag ? "MAIN MENU" : "LOADING", flag ? "Saving and leaving the city..." : "Building the city...");
		yield return null;
		yield return null;
		AsyncOperation op = SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
		if (op == null)
		{
			Loading = false;
			LoadingScreen.Hide();
			yield break;
		}
		while (!op.isDone)
		{
			LoadingScreen.SetProgress(Mathf.Clamp01(op.progress / 0.9f) * 0.75f);
			yield return null;
		}
		LoadingScreen.SetProgress(0.9f);
		float waited = 0f;
		while (Restoring && waited < 10f)
		{
			waited += Time.unscaledDeltaTime;
			yield return null;
		}
		yield return null;
		yield return null;
		if (SatelliteMap.Busy)
		{
			LoadingScreen.SetStatus("Mapping the city...");
		}
		waited = 0f;
		while (SatelliteMap.Busy && waited < 25f)
		{
			LoadingScreen.SetProgress(0.9f + 0.1f * SatelliteMap.Progress);
			waited += Time.unscaledDeltaTime;
			yield return null;
		}
		LoadingScreen.SetProgress(1f);
		yield return null;
		yield return null;
		Loading = false;
		LoadingScreen.Hide();
	}
}
