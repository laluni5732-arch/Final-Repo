using System;
using System.Collections;
using System.IO;
using CyberpunkCity;
using Devices;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameMenu
{
    /// <summary>How the game scene should start when it loads.</summary>
    public enum LaunchMode
    {
        /// <summary>Continue if there is a save, otherwise start fresh (used when the game scene is played directly).</summary>
        Auto,
        NewGame,
        Continue,
    }

    /// <summary>
    /// Moving between the main menu and the game: New Game, Continue, Save, back to the menu, Quit.
    /// The work happens on <see cref="GameRuntime"/>, a persistent object created before the first scene loads.
    /// </summary>
    public static class GameFlow
    {
        /// <summary>Main menu scene (set by the <see cref="MainMenuController"/> in it).</summary>
        public static string MenuScene = "MainMenu";
        /// <summary>The game scene New Game loads (set on the <see cref="MainMenuController"/>).</summary>
        public static string GameScene = "CyberpunkCity";

        /// <summary>Seconds of play between autosaves (0 = off). The game also saves when you quit or go back to the menu.</summary>
        public static float AutosaveSeconds = 120f;

        /// <summary>
        /// New Game also deletes the city network accounts (bank balance, bounty contracts), so it really starts
        /// over. Set to false to keep accounts between games.
        /// </summary>
        public static bool NewGameErasesAccounts = true;

        /// <summary>What the next game scene load does (consumed when the player spawns).</summary>
        public static LaunchMode Launch = LaunchMode.Auto;

        /// <summary>The character picked on the select screen for the next New Game (character id; null = the default one).</summary>
        public static string NewGameCharacter;

        /// <summary>Play time of the current game, in seconds (saved with the game).</summary>
        public static float PlaySeconds;

        /// <summary>When the current game was last saved (DateTime.MinValue = not yet this session).</summary>
        public static DateTime LastSaved = DateTime.MinValue;

        /// <summary>Raised after a successful save; true when the player saved by hand.</summary>
        public static event Action<bool> Saved;

        /// <summary>Raised when the player leaves the game world (back to the menu, or quitting). Co-op closes the session here.</summary>
        public static event Action LeavingGame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Launch = LaunchMode.Auto;
            NewGameCharacter = null;
            PlaySeconds = 0f;
            LastSaved = DateTime.MinValue;
            Saved = null;
            LeavingGame = null;
        }

        public static bool HasSave => SaveSystem.HasSave;

        /// <summary>Anything New Game would erase: a saved game, or city network accounts.</summary>
        public static bool HasProgress => SaveSystem.HasSave || (NewGameErasesAccounts && File.Exists(NetAccounts.SavePath));

        public static bool IsLoading => GameRuntime.Instance != null && GameRuntime.Instance.Loading;

        /// <summary>A player is in the world (and not still being restored from a save).</summary>
        public static bool InGame => CityPlayerSpawner.Player != null && (GameRuntime.Instance == null || !GameRuntime.Instance.Restoring);

        public static bool CanLoad(string scene) => !string.IsNullOrEmpty(scene) && Application.CanStreamedLevelBeLoaded(scene);

        // ================================================================== actions

        /// <summary>Erases the saved game and starts over as <paramref name="characterId"/> (null = the default character).</summary>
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
            var save = SaveSystem.Peek();
            if (save == null) { NewGame(); return; }
            Launch = LaunchMode.Continue;
            GameRuntime.Ensure().LoadScene(CanLoad(save.scene) ? save.scene : GameScene);
        }

        /// <summary>Saves, signs out and goes back to the main menu.</summary>
        public static void ReturnToMenu()
        {
            Save(false);
            RaiseLeaving();
            NetAccounts.Logout();
            GameRuntime.Ensure().LoadScene(MenuScene);
        }

        /// <summary>Saves (when in game) and closes the game.</summary>
        public static void Quit()
        {
            if (InGame) Save(false);
            RaiseLeaving();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        static void RaiseLeaving()
        {
            try { LeavingGame?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>Saves the current game. Returns false if there is nothing to save (no player) or writing failed.</summary>
        public static bool Save(bool manual)
        {
            if (!InGame) return false;
            var data = SaveSystem.Capture(CityPlayerSpawner.Player);
            data.playSeconds = PlaySeconds;
            if (!SaveSystem.Write(data)) return false;
            LastSaved = DateTime.Now;
            Saved?.Invoke(manual);
            return true;
        }

        /// <summary>Deletes the saved game (and, if <see cref="NewGameErasesAccounts"/>, every network account).</summary>
        public static void EraseProgress()
        {
            SaveSystem.Delete();
            if (NewGameErasesAccounts) NetAccounts.DeleteAll();
            LastSaved = DateTime.MinValue;
        }

        // ================================================================== formatting

        /// <summary>"1h 12m" / "8m" / "&lt;1m"</summary>
        public static string FormatPlayTime(float seconds)
        {
            int m = Mathf.FloorToInt(seconds / 60f);
            if (m < 1) return "<1m";
            return m >= 60 ? $"{m / 60}h {m % 60:00}m" : $"{m}m";
        }
    }

    /// <summary>
    /// Persistent helper object ("[Game Runtime]", DontDestroyOnLoad): loads scenes behind the loading screen,
    /// restores saved games when the player spawns, autosaves, saves on quit, and hosts <see cref="SettingsRuntime"/>.
    /// </summary>
    public class GameRuntime : MonoBehaviour
    {
        public static GameRuntime Instance { get; private set; }

        public bool Loading { get; private set; }
        public bool Restoring { get; private set; }

        GameObject _handledPlayer;
        float _autosaveTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            GameSettings.Load();
            GameSettings.ApplyAll();
            Devices.ContactsBook.MainMenuClock = () => GameFlow.PlaySeconds;
            // No click sounds on main menu / pause menu buttons (options, social, character select included).
            Devices.DeviceSounds.Silent = () => PauseMenu.IsPaused || !GameFlow.InGame;
            Ensure();
        }

        public static GameRuntime Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("[Game Runtime]");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GameRuntime>();
            go.AddComponent<SettingsRuntime>();
            return Instance;
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            CityPlayerSpawner.PlayerSpawned -= OnPlayerSpawned;
            CityPlayerSpawner.PlayerSpawned += OnPlayerSpawned;
        }

        void OnDestroy()
        {
            CityPlayerSpawner.PlayerSpawned -= OnPlayerSpawned;
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            // Fallback in case the player was created before this object subscribed (editor play-mode ordering).
            var player = CityPlayerSpawner.Player;
            if (player != null && player != _handledPlayer) OnPlayerSpawned(player);

            if (!GameFlow.InGame || Loading || PauseMenu.IsPaused) return;
            GameFlow.PlaySeconds += Time.unscaledDeltaTime;
            if (GameFlow.AutosaveSeconds > 0f && (_autosaveTimer += Time.unscaledDeltaTime) >= GameFlow.AutosaveSeconds)
            {
                _autosaveTimer = 0f;
                if (GameFlow.Save(false)) SaveIndicator.Flash("AUTOSAVED");
            }
        }

        void OnApplicationQuit()
        {
            if (GameFlow.InGame && !Loading) GameFlow.Save(false);
        }

        // ================================================================== player spawn → new game / restore

        void OnPlayerSpawned(GameObject player)
        {
            if (player == null || player == _handledPlayer) return;
            _handledPlayer = player;
            _autosaveTimer = 0f;
            SettingsRuntime.ApplyToNewPlayer(player);
            PauseMenu.Ensure();

            var mode = GameFlow.Launch;
            GameFlow.Launch = LaunchMode.Auto;
            var save = mode == LaunchMode.NewGame ? null : SaveSystem.Peek();

            // The character for this playthrough: picked on the select screen, or the one the save was made with.
            // Applied before restoring, so the saved health fits the character's max health.
            var character = Characters.CharacterRoster.Resolve(mode == LaunchMode.NewGame ? GameFlow.NewGameCharacter : save?.character);
            try { Characters.PlayerCharacter.Equip(player, character); }
            catch (Exception e) { Debug.LogException(e); }
            // Levels, skills, abilities and feats (and the Skills & Level window).
            if (player.GetComponent<Progression.ProgressionRuntime>() == null) player.AddComponent<Progression.ProgressionRuntime>();

            if (save != null)
            {
                Restoring = true;
                GameFlow.PlaySeconds = save.playSeconds;
                try { SaveSystem.RestoreImmediate(player, save); }
                catch (Exception e) { Debug.LogException(e); }
                StartCoroutine(FinishRestore(player, save, character));
            }
            else
            {
                GameFlow.PlaySeconds = 0f;
                // A fresh start: level 1, no cars.
                try
                {
                    Progression.PlayerProgress.Load(null); Vehicles.OwnedCars.Restore(null); Districts.DistrictState.Load(null);
                    Devices.ContactsBook.Load(null);
                    // The intro and tutorial only on a real New Game (not when the scene is played directly).
                    Story.StoryState.Load(null, mode == LaunchMode.NewGame);
                    // Signed in to the HSC network as yourself (your Steam ID): no account to make.
                    NetAccounts.SignIn();
                }
                catch (Exception e) { Debug.LogException(e); }
                StartCoroutine(SaveNewGame(player));
                // The opening: cutscene, waking up in the apartment, the tutorial (only on a real New Game).
                try { Story.StoryDirector.Begin(player, character); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        IEnumerator FinishRestore(GameObject player, SaveData save, Characters.CharacterDefinition character)
        {
            yield return null;   // let Start() run: the respawn point stays at the hideout
            try
            {
                if (player != null)
                {
                    SaveSystem.RestorePosition(player, save);
                    SaveSystem.RestoreSession(save);   // bounty targets respawn around the restored position
                    Vehicles.OwnedCars.Restore(save.cars);   // your cars park where you left them
                }
            }
            catch (Exception e) { Debug.LogException(e); }
            Restoring = false;
            // A save made before the opening was over picks it up again (the intro, waking up, or the tutorial step).
            try { if (player != null) Story.StoryDirector.Begin(player, character); }
            catch (Exception e) { Debug.LogException(e); }
        }

        IEnumerator SaveNewGame(GameObject player)
        {
            // Save straight away, so "Continue" is available even if the game is closed in the first minute.
            yield return null;
            yield return null;
            if (player != null && player == CityPlayerSpawner.Player) GameFlow.Save(false);
        }

        // ================================================================== scene loading

        public void LoadScene(string scene)
        {
            if (Loading) return;
            if (!GameFlow.CanLoad(scene))
            {
                Debug.LogError($"[GameMenu] Scene '{scene}' can't be loaded. Add it to File ▸ Build Profiles ▸ Scene List.");
                return;
            }
            StartCoroutine(LoadRoutine(scene));
        }

        IEnumerator LoadRoutine(string scene)
        {
            Loading = true;
            PauseMenu.ForceResume();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            CityPlayerController.UIWantsCursor = false;
            CityPlayerController.UIWantsKeyboard = false;

            bool toMenu = scene == GameFlow.MenuScene;
            LoadingScreen.Show(toMenu ? "MAIN MENU" : "LOADING", toMenu ? "Saving and leaving the city..." : "Building the city...");
            yield return null;   // let the loading screen draw before the (blocking) scene activation
            yield return null;

            var op = SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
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

            // The city map's satellite picture is taken now, behind the loading screen (about a second).
            yield return null;
            yield return null;
            if (GameHUD.SatelliteMap.Busy) LoadingScreen.SetStatus("Mapping the city...");
            waited = 0f;
            while (GameHUD.SatelliteMap.Busy && waited < 25f)
            {
                LoadingScreen.SetProgress(0.9f + 0.1f * GameHUD.SatelliteMap.Progress);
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
}
