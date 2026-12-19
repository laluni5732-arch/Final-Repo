using System;
using System.Collections.Generic;
using Coop;
using CyberpunkCity;
using Devices;
using Districts;
using GameHUD;
using Shop;
using Story;
using UnityEngine;

namespace GameMenu;

[DefaultExecutionOrder(20000)]
public sealed class StuckWatchdog : MonoBehaviour
{
	public static readonly List<Func<bool>> Owners = new List<Func<bool>>();

	public static float UnstuckCooldown = 15f;

	private const float FlagGrace = 3f;

	private const float TimeGrace = 2f;

	private const float ControllerGrace = 5f;

	private const float ColliderGrace = 2.5f;

	private const float DeadGrace = 45f;

	private const float WedgeTime = 2.5f;

	private const float EmbedTime = 1.5f;

	private const float BelowWorld = -50f;

	private const float CheckEvery = 0.25f;

	private float _flagsSince = -1f;

	private float _timeSince = -1f;

	private float _pcSince = -1f;

	private float _ccSince = -1f;

	private float _deadSince = -1f;

	private float _fallSince = -1f;

	private float _wedgeSince = -1f;

	private float _embedSince = -1f;

	private float _checkAt;

	private Vector3 _wedgeAnchor;

	private Vector3 _embedAnchor;

	private static float _lastUnstuck = -999f;

	public static StuckWatchdog Instance { get; private set; }

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Instance = null;
		Owners.Clear();
		_lastUnstuck = -999f;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Boot()
	{
		PauseMenu.Building -= AddToPauseMenu;
		PauseMenu.Building += AddToPauseMenu;
		if (!(Instance != null))
		{
			GameObject obj = new GameObject("Stuck Watchdog")
			{
				hideFlags = HideFlags.HideInHierarchy
			};
			UnityEngine.Object.DontDestroyOnLoad(obj);
			Instance = obj.AddComponent<StuckWatchdog>();
		}
	}

	private void OnDestroy()
	{
		if (Instance == this)
		{
			Instance = null;
		}
	}

	private static void AddToPauseMenu(PauseMenu menu)
	{
		menu.AddEntry("UNSTUCK", "Can't move? Back to the nearest street you can stand on", delegate
		{
			if (!Unstuck(out var message))
			{
				HUDMessages.Show(message, HUDTheme.Accent);
			}
			else
			{
				if (PauseMenu.IsPaused && PauseMenu.Instance != null)
				{
					PauseMenu.Instance.Resume();
				}
				HUDMessages.Show(message, HUDTheme.Accent);
			}
		});
	}

	private void Update()
	{
		float unscaledTime = Time.unscaledTime;
		try
		{
			GameObject player = CityPlayerSpawner.Player;
			if (!GameFlow.InGame || GameFlow.IsLoading || player == null)
			{
				ResetTimers();
				return;
			}
			CityPlayerController component = player.GetComponent<CityPlayerController>();
			if (component == null)
			{
				ResetTimers();
				return;
			}
			PlayerHealth component2 = player.GetComponent<PlayerHealth>();
			bool alive = component2 == null || component2.IsAlive;
			bool flag = AnyOwner();
			bool scripted = flag || ScreenFade.Busy || PlayerRagdoll.Active || Downed.IsDown;
			CheckFlags(unscaledTime, component, flag);
			CheckTime(unscaledTime, flag);
			CheckController(unscaledTime, component, alive, scripted);
			CheckDead(unscaledTime, component2, alive, scripted);
			if (unscaledTime >= _checkAt)
			{
				_checkAt = unscaledTime + 0.25f;
				CheckBody(unscaledTime, player, component, alive, scripted);
			}
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
			_checkAt = unscaledTime + 5f;
		}
	}

	private void ResetTimers()
	{
		_flagsSince = (_timeSince = (_pcSince = (_ccSince = (_deadSince = (_fallSince = (_wedgeSince = (_embedSince = -1f)))))));
	}

	private static bool AnyOwner()
	{
		try
		{
			if (PauseMenu.IsPaused || OverlayWindow.IsOpen || DeviceScreen.IsOpen || NpcDialog.Current != null || ShopDialog.Current != null || ShopWindow.IsOpen || CoopChat.IsOpen || IntroCinematic.Playing || MemoryChooser.IsOpen || StoryFinale.Choosing || TutorialChoice.Current != null || Keybinds.CaptureBusy)
			{
				return true;
			}
			PlayerHUD active = PlayerHUD.Active;
			if (active != null && active.InventoryOpen)
			{
				return true;
			}
			foreach (Func<bool> owner in Owners)
			{
				if (owner != null && owner())
				{
					return true;
				}
			}
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
			return true;
		}
		return false;
	}

	private static bool Due(ref float since, bool condition, float now, float grace)
	{
		if (!condition)
		{
			since = -1f;
			return false;
		}
		if (since < 0f)
		{
			since = now;
			return false;
		}
		if (now - since < grace)
		{
			return false;
		}
		since = -1f;
		return true;
	}

	private void CheckFlags(float now, CityPlayerController pc, bool owned)
	{
		bool uIWantsKeyboard = CityPlayerController.UIWantsKeyboard;
		bool uIWantsCursor = CityPlayerController.UIWantsCursor;
		if (Due(ref _flagsSince, (uIWantsKeyboard || uIWantsCursor) && !owned, now, 3f))
		{
			Debug.LogWarning("[Stuck] The game's input was held (" + (uIWantsKeyboard ? "keyboard " : "") + (uIWantsCursor ? "cursor" : "") + ") with no window open: released.");
			ReleaseInput(pc);
		}
	}

	private static void ReleaseInput(CityPlayerController pc)
	{
		CityPlayerController.UIWantsKeyboard = false;
		CityPlayerController.UIWantsCursor = false;
		if (pc != null && pc.isActiveAndEnabled && !PauseMenu.IsPaused)
		{
			Cursor.lockState = CursorLockMode.Locked;
			Cursor.visible = false;
		}
	}

	private void CheckTime(float now, bool owned)
	{
		bool flag = Time.timeScale <= 0f || AudioListener.pause;
		if (Due(ref _timeSince, flag && !owned, now, 2f))
		{
			Debug.LogWarning("[Stuck] The world was left frozen (time scale " + Time.timeScale + ", sound " + (AudioListener.pause ? "paused" : "on") + ") with nothing paused: started again.");
			StartTime();
		}
	}

	private static void StartTime()
	{
		if (Time.timeScale <= 0f)
		{
			Time.timeScale = 1f;
		}
		AudioListener.pause = false;
	}

	private void CheckController(float now, CityPlayerController pc, bool alive, bool scripted)
	{
		if (Due(ref _pcSince, !pc.enabled && alive && !scripted, now, 5f))
		{
			Debug.LogWarning("[Stuck] The walking controls were left off with nothing running: back on.");
			pc.enabled = true;
		}
		CharacterController component = pc.GetComponent<CharacterController>();
		bool condition = component != null && !component.enabled && pc.enabled && alive && !scripted && !pc.InVehicle;
		if (Due(ref _ccSince, condition, now, 2.5f))
		{
			Debug.LogWarning("[Stuck] The hunter's collider was left off on foot: back on.");
			component.enabled = true;
		}
	}

	private void CheckDead(float now, PlayerHealth hp, bool alive, bool scripted)
	{
		if (hp == null)
		{
			_deadSince = -1f;
		}
		else
		{
			if (!Due(ref _deadSince, !alive && !scripted, now, 45f))
			{
				return;
			}
			Debug.LogWarning("[Stuck] Dead for " + Mathf.RoundToInt(45f) + " s with nothing handling it (downed: " + hp.Downed + "): getting the hunter up.");
			if (StoryMissions.InArena && Downed.ArenaGiveUp != null)
			{
				try
				{
					Downed.ArenaGiveUp();
					return;
				}
				catch (Exception exception)
				{
					Debug.LogException(exception);
				}
			}
			hp.Revive(hp.Max * 0.5f);
			CityPlayerController component = hp.GetComponent<CityPlayerController>();
			if (component != null)
			{
				Nudge(component, 3f, "after getting up");
			}
		}
	}

	private void CheckBody(float now, GameObject player, CityPlayerController pc, bool alive, bool scripted)
	{
		Vector3 position = player.transform.position;
		bool flag = !SafeSpot.IsFinite(position) || position.y < -50f;
		if (Due(ref _fallSince, flag && alive && !scripted, now, 0.75f))
		{
			Debug.LogWarning("[Stuck] The hunter fell out of the world (at " + position.ToString() + "): back to the nearest street.");
			if (Rescue(pc, out var at))
			{
				ErrorLog.Note("rescued to " + at);
			}
			return;
		}
		CharacterController component = pc.GetComponent<CharacterController>();
		if (!alive || scripted || !pc.enabled || pc.InVehicle || component == null || !component.enabled || flag)
		{
			_wedgeSince = (_embedSince = -1f);
			return;
		}
		if (pc.IsGrounded || (position - _wedgeAnchor).sqrMagnitude > 0.0225f)
		{
			_wedgeAnchor = position;
			_wedgeSince = -1f;
		}
		else if (_wedgeSince < 0f)
		{
			_wedgeSince = now;
		}
		else if (now - _wedgeSince >= 2.5f)
		{
			_wedgeSince = -1f;
			Debug.LogWarning("[Stuck] The hunter was hung up in the air at " + position.ToString() + ": moved to the nearest free spot.");
			Nudge(pc, 3f, "wedged");
			return;
		}
		Vector3 moveVelocity = pc.MoveVelocity;
		if (!(new Vector2(moveVelocity.x, moveVelocity.z).sqrMagnitude > 1f) || (position - _embedAnchor).sqrMagnitude > 0.010000001f)
		{
			_embedAnchor = position;
			_embedSince = -1f;
		}
		else if (_embedSince < 0f)
		{
			_embedSince = now;
		}
		else if (now - _embedSince >= 1.5f)
		{
			_embedSince = -1f;
			_embedAnchor = position;
			if (!SafeSpot.Fits(position, component.radius * 0.85f, component.height * 0.95f, player.transform))
			{
				Debug.LogWarning("[Stuck] The hunter was inside something at " + position.ToString() + ": moved to the nearest free spot.");
				Nudge(pc, 4f, "embedded");
			}
		}
	}

	private static bool Nudge(CityPlayerController pc, float radius, string why)
	{
		CharacterController component = pc.GetComponent<CharacterController>();
		float radius2 = ((component != null) ? component.radius : 0.35f);
		float height = ((component != null) ? component.height : 1.8f);
		Vector3 position = pc.transform.position;
		if (!SafeSpot.Find(position, radius2, height, radius, pc.transform, out var feet))
		{
			return false;
		}
		if ((feet - position).sqrMagnitude < 0.0004f)
		{
			return false;
		}
		if (component != null)
		{
			component.enabled = false;
		}
		pc.transform.position = feet + Vector3.up * 0.02f;
		if (component != null)
		{
			component.enabled = true;
		}
		ErrorLog.Note("[Stuck] nudged (" + why + ") from " + position.ToString() + " to " + feet);
		return true;
	}

	public static bool Unstuck(out string message)
	{
		message = "";
		GameObject player = CityPlayerSpawner.Player;
		CityPlayerController cityPlayerController = ((player != null) ? player.GetComponent<CityPlayerController>() : null);
		if (!GameFlow.InGame || cityPlayerController == null)
		{
			message = "You're not in the city.";
			return false;
		}
		PlayerHealth component = player.GetComponent<PlayerHealth>();
		if ((component != null && !component.IsAlive) || Downed.IsDown)
		{
			message = "You're down: wait for a crewmate or the EMTs.";
			return false;
		}
		if (IntroCinematic.Playing || ScreenFade.Busy || PlayerRagdoll.Active)
		{
			message = "Wait for this to finish first.";
			return false;
		}
		float num = _lastUnstuck + UnstuckCooldown - Time.unscaledTime;
		if (num > 0f)
		{
			message = "UNSTUCK again in " + Mathf.CeilToInt(num) + " s.";
			return false;
		}
		_lastUnstuck = Time.unscaledTime;
		Vector3 position = player.transform.position;
		if (!cityPlayerController.enabled)
		{
			cityPlayerController.enabled = true;
		}
		CharacterController component2 = player.GetComponent<CharacterController>();
		if (component2 != null && !component2.enabled && !cityPlayerController.InVehicle)
		{
			component2.enabled = true;
		}
		if (!PauseMenu.IsPaused)
		{
			ReleaseInput(cityPlayerController);
		}
		if (!PauseMenu.IsPaused && !OverlayWindow.IsOpen)
		{
			StartTime();
		}
		Vector3 at;
		bool flag = Rescue(cityPlayerController, out at);
		Debug.LogWarning("[Stuck] UNSTUCK used at " + position.ToString() + (flag ? (" → " + at) : " (stayed put: nowhere better found)") + ".");
		message = (flag ? "Unstuck." : "Couldn't find anywhere better to stand: try moving now.");
		return true;
	}

	private static bool Rescue(CityPlayerController pc, out Vector3 at)
	{
		CharacterController component = pc.GetComponent<CharacterController>();
		float radius = ((component != null) ? component.radius : 0.35f);
		float height = ((component != null) ? component.height : 1.8f);
		Vector3 position = pc.transform.position;
		bool flag = SafeSpot.IsFinite(position);
		Quaternion rotation = Quaternion.Euler(0f, flag ? pc.transform.eulerAngles.y : 0f, 0f);
		at = position;
		StoryArena arena = StoryMissions.Arena;
		if (arena != null)
		{
			at = arena.spawn;
			if (SafeSpot.Find(arena.spawn, radius, height, 4f, pc.transform, out var feet))
			{
				at = feet;
			}
			pc.Teleport(at + Vector3.up * 0.02f, arena.spawnRot);
			return true;
		}
		if (Tutorial.Running && flag && position.y > -50f)
		{
			if (SafeSpot.Find(position, radius, height, 4f, pc.transform, out var feet2))
			{
				at = feet2;
				pc.Teleport(at + Vector3.up * 0.02f, rotation);
				return true;
			}
			return false;
		}
		if (flag && CityZones.HasLayout && CityZones.NearestOpenPoint(position, out var point))
		{
			at = point;
			Vector3 ground;
			if (SafeSpot.Find(point, radius, height, 6f, pc.transform, out var feet3))
			{
				at = feet3;
			}
			else if (SafeSpot.Ground(point + Vector3.up * 2f, 6f, pc.transform, out ground))
			{
				at = ground;
			}
			pc.Teleport(at + Vector3.up * 0.02f, rotation);
			return true;
		}
		if (flag && position.y > -50f && SafeSpot.Find(position, radius, height, 8f, pc.transform, out var feet4))
		{
			at = feet4;
			pc.Teleport(at + Vector3.up * 0.02f, rotation);
			return true;
		}
		CyberpunkCityGenerator cyberpunkCityGenerator = UnityEngine.Object.FindAnyObjectByType<CyberpunkCityGenerator>();
		if (cyberpunkCityGenerator == null)
		{
			return false;
		}
		Quaternion rotation2;
		if (cyberpunkCityGenerator.customSpawnPoint != null)
		{
			at = cyberpunkCityGenerator.customSpawnPoint.position;
			rotation2 = cyberpunkCityGenerator.customSpawnPoint.rotation;
		}
		else if (cyberpunkCityGenerator.SpawnPoint != null)
		{
			at = cyberpunkCityGenerator.SpawnPoint.transform.position;
			rotation2 = cyberpunkCityGenerator.SpawnPoint.transform.rotation;
		}
		else
		{
			at = cyberpunkCityGenerator.FallbackSpawnPosition;
			rotation2 = cyberpunkCityGenerator.FallbackSpawnRotation;
		}
		pc.Teleport(at + Vector3.up * 0.05f, rotation2);
		return true;
	}
}
