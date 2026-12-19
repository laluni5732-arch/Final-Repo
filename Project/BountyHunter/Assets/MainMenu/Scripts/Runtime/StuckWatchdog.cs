using System;
using System.Collections.Generic;
using CyberpunkCity;
using Districts;
using GameHUD;
using UnityEngine;

namespace GameMenu
{
    /// <summary>
    /// Safety nets for "I can't move": a hunter left frozen by something that never let go.
    /// <list type="bullet">
    /// <item>The game's input held (<see cref="CityPlayerController.UIWantsKeyboard"/> / UIWantsCursor) with no window
    /// open: released after a few seconds (this also blocks Esc, so the pause menu wouldn't open either).</item>
    /// <item>The world left frozen (time scale 0, sound paused) with nothing paused: started again.</item>
    /// <item>The walking controls (or the body's collider) switched off while alive and nothing scripted is running: back on.</item>
    /// <item>Dead with nothing handling it (no downed state, no film, no fade) for a long time: back up.</item>
    /// <item>Wedged (in the air, not moving) or inside geometry (pushing, not moving, overlapping something solid):
    /// moved to the nearest free spot. Fallen out of the world: back to the nearest street.</item>
    /// </list>
    /// And the pause menu's UNSTUCK entry (<see cref="Unstuck"/>): the nearest street you may stand on (the arena's
    /// start in a story mission, nearby in the tutorial apartment). Every rescue is written to the <see cref="ErrorLog"/>.
    /// </summary>
    [DefaultExecutionOrder(20000)]   // after the windows have had their say this frame
    public sealed class StuckWatchdog : MonoBehaviour
    {
        public static StuckWatchdog Instance { get; private set; }

        /// <summary>
        /// Anything that legitimately holds the hunter still or holds the game's input (a window, a scripted scene)
        /// and isn't one of the known ones: return true while it does, and the watchdog leaves things alone.
        /// </summary>
        public static readonly List<Func<bool>> Owners = new List<Func<bool>>();

        /// <summary>Seconds between two UNSTUCKs.</summary>
        public static float UnstuckCooldown = 15f;

        const float FlagGrace = 3f, TimeGrace = 2f, ControllerGrace = 5f, ColliderGrace = 2.5f, DeadGrace = 45f;
        const float WedgeTime = 2.5f, EmbedTime = 1.5f, BelowWorld = -50f, CheckEvery = 0.25f;

        float _flagsSince = -1f, _timeSince = -1f, _pcSince = -1f, _ccSince = -1f, _deadSince = -1f, _fallSince = -1f;
        float _wedgeSince = -1f, _embedSince = -1f, _checkAt;
        Vector3 _wedgeAnchor, _embedAnchor;
        static float _lastUnstuck = -999f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            Owners.Clear();
            _lastUnstuck = -999f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            // PauseMenu.Building is cleared at SubsystemRegistration, so this goes in after that.
            PauseMenu.Building -= AddToPauseMenu;
            PauseMenu.Building += AddToPauseMenu;
            if (Instance != null) return;
            var go = new GameObject("Stuck Watchdog") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<StuckWatchdog>();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        static void AddToPauseMenu(PauseMenu menu)
        {
            menu.AddEntry("UNSTUCK", "Can't move? Back to the nearest street you can stand on", () =>
            {
                if (!Unstuck(out string message))
                {
                    HUDMessages.Show(message, HUDTheme.Accent);
                    return;
                }
                if (PauseMenu.IsPaused && PauseMenu.Instance != null) PauseMenu.Instance.Resume();
                HUDMessages.Show(message, HUDTheme.Accent);
            });
        }

        // ================================================================== per frame

        void Update()
        {
            float now = Time.unscaledTime;
            try
            {
                var player = CityPlayerSpawner.Player;
                if (!GameFlow.InGame || GameFlow.IsLoading || player == null) { ResetTimers(); return; }
                var pc = player.GetComponent<CityPlayerController>();
                if (pc == null) { ResetTimers(); return; }
                var hp = player.GetComponent<PlayerHealth>();
                bool alive = hp == null || hp.IsAlive;
                bool owned = AnyOwner();
                bool scripted = owned || ScreenFade.Busy || PlayerRagdoll.Active || Downed.IsDown;

                CheckFlags(now, pc, owned);
                CheckTime(now, owned);
                CheckController(now, pc, alive, scripted);
                CheckDead(now, hp, alive, scripted);
                if (now >= _checkAt)
                {
                    _checkAt = now + CheckEvery;
                    CheckBody(now, player, pc, alive, scripted);
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                _checkAt = now + 5f;   // don't fail every frame
            }
        }

        void ResetTimers()
        {
            _flagsSince = _timeSince = _pcSince = _ccSince = _deadSince = _fallSince = _wedgeSince = _embedSince = -1f;
        }

        /// <summary>Is a known window / scene (or a registered <see cref="Owners"/> entry) legitimately holding things?</summary>
        static bool AnyOwner()
        {
            try
            {
                if (PauseMenu.IsPaused || OverlayWindow.IsOpen || global::Devices.DeviceScreen.IsOpen || NpcDialog.Current != null
                    || global::Shop.ShopDialog.Current != null || global::Shop.ShopWindow.IsOpen || global::Coop.CoopChat.IsOpen
                    || global::Story.IntroCinematic.Playing || global::Story.MemoryChooser.IsOpen || global::Story.StoryFinale.Choosing
                    || global::Story.TutorialChoice.Current != null || Keybinds.CaptureBusy)
                    return true;
                var hud = PlayerHUD.Active;
                if (hud != null && hud.InventoryOpen) return true;
                foreach (var o in Owners)
                    if (o != null && o()) return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return true;   // can't tell: leave things alone
            }
            return false;
        }

        static bool Due(ref float since, bool condition, float now, float grace)
        {
            if (!condition) { since = -1f; return false; }
            if (since < 0f) { since = now; return false; }
            if (now - since < grace) return false;
            since = -1f;
            return true;
        }

        // ---------------------------------------------------------------- input flags

        void CheckFlags(float now, CityPlayerController pc, bool owned)
        {
            bool kb = CityPlayerController.UIWantsKeyboard, cursor = CityPlayerController.UIWantsCursor;
            if (!Due(ref _flagsSince, (kb || cursor) && !owned, now, FlagGrace)) return;
            Debug.LogWarning("[Stuck] The game's input was held (" + (kb ? "keyboard " : "") + (cursor ? "cursor" : "") + ") with no window open: released.");
            ReleaseInput(pc);
        }

        static void ReleaseInput(CityPlayerController pc)
        {
            CityPlayerController.UIWantsKeyboard = false;
            CityPlayerController.UIWantsCursor = false;
            if (pc != null && pc.isActiveAndEnabled && !PauseMenu.IsPaused)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        // ---------------------------------------------------------------- time

        void CheckTime(float now, bool owned)
        {
            bool frozen = Time.timeScale <= 0f || AudioListener.pause;
            if (!Due(ref _timeSince, frozen && !owned, now, TimeGrace)) return;
            Debug.LogWarning("[Stuck] The world was left frozen (time scale " + Time.timeScale + ", sound " + (AudioListener.pause ? "paused" : "on") + ") with nothing paused: started again.");
            StartTime();
        }

        static void StartTime()
        {
            if (Time.timeScale <= 0f) Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        // ---------------------------------------------------------------- controller / collider

        void CheckController(float now, CityPlayerController pc, bool alive, bool scripted)
        {
            if (Due(ref _pcSince, !pc.enabled && alive && !scripted, now, ControllerGrace))
            {
                Debug.LogWarning("[Stuck] The walking controls were left off with nothing running: back on.");
                pc.enabled = true;
            }
            var cc = pc.GetComponent<CharacterController>();
            bool ccOff = cc != null && !cc.enabled && pc.enabled && alive && !scripted && !pc.InVehicle;
            if (Due(ref _ccSince, ccOff, now, ColliderGrace))
            {
                Debug.LogWarning("[Stuck] The hunter's collider was left off on foot: back on.");
                cc.enabled = true;
            }
        }

        // ---------------------------------------------------------------- dead with nobody handling it

        void CheckDead(float now, PlayerHealth hp, bool alive, bool scripted)
        {
            if (hp == null) { _deadSince = -1f; return; }
            if (!Due(ref _deadSince, !alive && !scripted, now, DeadGrace)) return;
            Debug.LogWarning("[Stuck] Dead for " + Mathf.RoundToInt(DeadGrace) + " s with nothing handling it (downed: " + hp.Downed + "): getting the hunter up.");
            if (global::Story.StoryMissions.InArena && Downed.ArenaGiveUp != null)
            {
                try { Downed.ArenaGiveUp(); return; }
                catch (Exception e) { Debug.LogException(e); }
            }
            hp.Revive(hp.Max * 0.5f);
            var pc = hp.GetComponent<CityPlayerController>();
            if (pc != null) Nudge(pc, 3f, "after getting up");
        }

        // ---------------------------------------------------------------- wedged, inside geometry, out of the world

        void CheckBody(float now, GameObject player, CityPlayerController pc, bool alive, bool scripted)
        {
            var pos = player.transform.position;
            bool lost = !SafeSpot.IsFinite(pos) || pos.y < BelowWorld;
            if (Due(ref _fallSince, lost && alive && !scripted, now, 0.75f))
            {
                Debug.LogWarning("[Stuck] The hunter fell out of the world (at " + pos + "): back to the nearest street.");
                if (Rescue(pc, out var at)) ErrorLog.Note("rescued to " + at);
                return;
            }
            var cc = pc.GetComponent<CharacterController>();
            if (!alive || scripted || !pc.enabled || pc.InVehicle || cc == null || !cc.enabled || lost)
            {
                _wedgeSince = _embedSince = -1f;
                return;
            }

            // In the air but going nowhere: hung up on an edge, or wedged between two things.
            if (pc.IsGrounded || (pos - _wedgeAnchor).sqrMagnitude > 0.15f * 0.15f) { _wedgeAnchor = pos; _wedgeSince = -1f; }
            else if (_wedgeSince < 0f) _wedgeSince = now;
            else if (now - _wedgeSince >= WedgeTime)
            {
                _wedgeSince = -1f;
                Debug.LogWarning("[Stuck] The hunter was hung up in the air at " + pos + ": moved to the nearest free spot.");
                Nudge(pc, 3f, "wedged");
                return;
            }

            // Pushing to walk, going nowhere, and the body overlaps something solid: inside a wall, a car, a prop.
            var wish = pc.MoveVelocity;
            bool pushing = new Vector2(wish.x, wish.z).sqrMagnitude > 1f;
            if (!pushing || (pos - _embedAnchor).sqrMagnitude > 0.1f * 0.1f) { _embedAnchor = pos; _embedSince = -1f; }
            else if (_embedSince < 0f) _embedSince = now;
            else if (now - _embedSince >= EmbedTime)
            {
                _embedSince = -1f;
                _embedAnchor = pos;
                if (!SafeSpot.Fits(pos, cc.radius * 0.85f, cc.height * 0.95f, player.transform))
                {
                    Debug.LogWarning("[Stuck] The hunter was inside something at " + pos + ": moved to the nearest free spot.");
                    Nudge(pc, 4f, "embedded");
                }
            }
        }

        /// <summary>Moves the hunter to the nearest free spot within <paramref name="radius"/> (keeping where they look).</summary>
        static bool Nudge(CityPlayerController pc, float radius, string why)
        {
            var cc = pc.GetComponent<CharacterController>();
            float r = cc != null ? cc.radius : 0.35f, h = cc != null ? cc.height : 1.8f;
            var from = pc.transform.position;
            if (!SafeSpot.Find(from, r, h, radius, pc.transform, out var feet)) return false;
            if ((feet - from).sqrMagnitude < 0.0004f) return false;
            if (cc != null) cc.enabled = false;
            pc.transform.position = feet + Vector3.up * 0.02f;
            if (cc != null) cc.enabled = true;
            ErrorLog.Note("[Stuck] nudged (" + why + ") from " + from + " to " + feet);
            return true;
        }

        // ================================================================== UNSTUCK

        /// <summary>
        /// The pause menu's UNSTUCK: lets go of anything holding the hunter and puts them where they can walk (the
        /// nearest street they may stand on; the arena's start in a story mission; nearby during the apartment
        /// tutorial). False (with the reason in <paramref name="message"/>) when it can't right now.
        /// </summary>
        public static bool Unstuck(out string message)
        {
            message = "";
            var player = CityPlayerSpawner.Player;
            var pc = player != null ? player.GetComponent<CityPlayerController>() : null;
            if (!GameFlow.InGame || pc == null) { message = "You're not in the city."; return false; }
            var hp = player.GetComponent<PlayerHealth>();
            if ((hp != null && !hp.IsAlive) || Downed.IsDown) { message = "You're down: wait for a crewmate or the EMTs."; return false; }
            if (global::Story.IntroCinematic.Playing || ScreenFade.Busy || PlayerRagdoll.Active) { message = "Wait for this to finish first."; return false; }
            float wait = _lastUnstuck + UnstuckCooldown - Time.unscaledTime;
            if (wait > 0f) { message = "UNSTUCK again in " + Mathf.CeilToInt(wait) + " s."; return false; }
            _lastUnstuck = Time.unscaledTime;

            var from = player.transform.position;
            if (!pc.enabled) pc.enabled = true;
            var cc = player.GetComponent<CharacterController>();
            if (cc != null && !cc.enabled && !pc.InVehicle) cc.enabled = true;
            if (!PauseMenu.IsPaused) ReleaseInput(pc);
            if (!PauseMenu.IsPaused && !OverlayWindow.IsOpen) StartTime();

            bool moved = Rescue(pc, out var at);
            Debug.LogWarning("[Stuck] UNSTUCK used at " + from + (moved ? " → " + at : " (stayed put: nowhere better found)") + ".");
            message = moved ? "Unstuck." : "Couldn't find anywhere better to stand: try moving now.";
            return true;
        }

        /// <summary>Somewhere the hunter can walk: arena start, nearby (tutorial), the nearest open street, or the spawn.</summary>
        static bool Rescue(CityPlayerController pc, out Vector3 at)
        {
            var cc = pc.GetComponent<CharacterController>();
            float r = cc != null ? cc.radius : 0.35f, h = cc != null ? cc.height : 1.8f;
            var from = pc.transform.position;
            bool finite = SafeSpot.IsFinite(from);
            var facing = Quaternion.Euler(0f, finite ? pc.transform.eulerAngles.y : 0f, 0f);
            at = from;

            // A story mission: the arena's own start (its streets aren't the city's).
            var arena = global::Story.StoryMissions.Arena;
            if (arena != null)
            {
                at = arena.spawn;
                if (SafeSpot.Find(arena.spawn, r, h, 4f, pc.transform, out var free)) at = free;
                pc.Teleport(at + Vector3.up * 0.02f, arena.spawnRot);
                return true;
            }

            // The apartment tutorial: stay in the apartment, just somewhere free.
            if (global::Story.Tutorial.Running && finite && from.y > BelowWorld)
            {
                if (SafeSpot.Find(from, r, h, 4f, pc.transform, out var free)) { at = free; pc.Teleport(at + Vector3.up * 0.02f, facing); return true; }
                return false;
            }

            // The nearest street the hunter may stand on (never into a district that's locked to them).
            if (finite && CityZones.HasLayout && CityZones.NearestOpenPoint(from, out var street))
            {
                at = street;
                if (SafeSpot.Find(street, r, h, 6f, pc.transform, out var free)) at = free;
                else if (SafeSpot.Ground(street + Vector3.up * 2f, 6f, pc.transform, out var g)) at = g;
                pc.Teleport(at + Vector3.up * 0.02f, facing);
                return true;
            }

            // No district layout: nearby, else where the city puts new hunters.
            if (finite && from.y > BelowWorld && SafeSpot.Find(from, r, h, 8f, pc.transform, out var near))
            {
                at = near;
                pc.Teleport(at + Vector3.up * 0.02f, facing);
                return true;
            }
            var gen = FindAnyObjectByType<CyberpunkCityGenerator>();
            if (gen == null) return false;
            Quaternion rot;
            if (gen.customSpawnPoint != null) { at = gen.customSpawnPoint.position; rot = gen.customSpawnPoint.rotation; }
            else if (gen.SpawnPoint != null) { at = gen.SpawnPoint.transform.position; rot = gen.SpawnPoint.transform.rotation; }
            else { at = gen.FallbackSpawnPosition; rot = gen.FallbackSpawnRotation; }
            pc.Teleport(at + Vector3.up * 0.05f, rot);
            return true;
        }
    }
}
