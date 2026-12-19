using System;
using System.IO;
using CyberpunkCity;
using Devices;
using UnityEngine;

namespace GameMenu;

public static class GameFlow
{
	public static string MenuScene = "MainMenu";

	public static string GameScene = "CyberpunkCity";

	public static float AutosaveSeconds = 120f;

	public static bool NewGameErasesAccounts = true;

	public static LaunchMode Launch = LaunchMode.Auto;

	public static string NewGameCharacter;

	public static float PlaySeconds;

	public static DateTime LastSaved = DateTime.MinValue;

	public static bool HasSave => SaveSystem.HasSave;

	public static bool HasProgress
	{
		get
		{
			if (!SaveSystem.HasSave)
			{
				if (NewGameErasesAccounts)
				{
					return File.Exists(NetAccounts.SavePath);
				}
				return false;
			}
			return true;
		}
	}

	public static bool IsLoading
	{
		get
		{
			if (GameRuntime.Instance != null)
			{
				return GameRuntime.Instance.Loading;
			}
			return false;
		}
	}

	public static bool InGame
	{
		get
		{
			if (CityPlayerSpawner.Player != null)
			{
				if (!(GameRuntime.Instance == null))
				{
					return !GameRuntime.Instance.Restoring;
				}
				return true;
			}
			return false;
		}
	}

	public static event Action<bool> Saved;

	public static event Action LeavingGame;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Launch = LaunchMode.Auto;
		NewGameCharacter = null;
		PlaySeconds = 0f;
		LastSaved = DateTime.MinValue;
		GameFlow.Saved = null;
		GameFlow.LeavingGame = null;
	}

	public static bool CanLoad(string scene)
	{
		if (!string.IsNullOrEmpty(scene))
		{
			return Application.CanStreamedLevelBeLoaded(scene);
		}
		return false;
	}

	public static void NewGame(string characterId = null)
	{
		EraseProgress();
		Launch = LaunchMode.NewGame;
		NewGameCharacter = characterId;
		PlaySeconds = 0f;
		GameRuntime.Ensure().LoadScene(GameScene);
	}

	public static void Continue()
	{
		SaveData saveData = SaveSystem.Peek();
		if (saveData == null)
		{
			NewGame();
			return;
		}
		Launch = LaunchMode.Continue;
		GameRuntime.Ensure().LoadScene(CanLoad(saveData.scene) ? saveData.scene : GameScene);
	}

	public static void ReturnToMenu()
	{
		Save(manual: false);
		RaiseLeaving();
		NetAccounts.Logout();
		GameRuntime.Ensure().LoadScene(MenuScene);
	}

	public static void Quit()
	{
		if (InGame)
		{
			Save(manual: false);
		}
		RaiseLeaving();
		Application.Quit();
	}

	private static void RaiseLeaving()
	{
		try
		{
			GameFlow.LeavingGame?.Invoke();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	public static bool Save(bool manual)
	{
		if (!InGame)
		{
			return false;
		}
		SaveData saveData = SaveSystem.Capture(CityPlayerSpawner.Player);
		saveData.playSeconds = PlaySeconds;
		if (!SaveSystem.Write(saveData))
		{
			return false;
		}
		LastSaved = DateTime.Now;
		GameFlow.Saved?.Invoke(manual);
		return true;
	}

	public static void EraseProgress()
	{
		SaveSystem.Delete();
		if (NewGameErasesAccounts)
		{
			NetAccounts.DeleteAll();
		}
		LastSaved = DateTime.MinValue;
	}

	public static string FormatPlayTime(float seconds)
	{
		int num = Mathf.FloorToInt(seconds / 60f);
		if (num < 1)
		{
			return "<1m";
		}
		if (num < 60)
		{
			return $"{num}m";
		}
		return $"{num / 60}h {num % 60:00}m";
	}
}
