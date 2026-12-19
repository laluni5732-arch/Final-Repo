using System;
using System.Collections;
using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using Devices;
using Districts;
using GameHUD;
using UnityEngine;
using Voices;

namespace Story
{
    /// <summary>
    /// The main story after the tutorial: forty missions (<see cref="StoryMissionList"/>) across Downtown, the Subs,
    /// the Slums and the Rich district, from the hospital emergency to the daughter on the hotel roof and the final
    /// choice (<see cref="StoryFinale"/>). A mission's giver rings your armband once you're strong enough for it;
    /// a door with a beacon then waits in the city; inside, the arena runs the mission's steps; walking back out with
    /// the job done pays out and lines up the next one. Progress is saved in <see cref="StoryState.MissionIndex"/>.
    /// Co-op: whoever goes through the door runs the mission in their game; the crew can follow them in
    /// (<see cref="JoinCrew"/>, the same arena built in their games) and the enemies get tougher and more numerous for
    /// every hunter inside. Everyone inside is paid; it moves your own story on when it's your next mission too.
    /// A guest in a friend's world plays the host's story (<see cref="FollowHostStory"/>): the host's mission, door and
    /// calls, moved on by the host's game. The guest's own progress waits (saves write it) and comes back when they
    /// leave (<see cref="ReturnToOwnStory"/>).
    /// </summary>
    public static class StoryMissions
    {
        /// <summary>The old (four-mission) progress, still kept in <see cref="StoryState.MissionStage"/> for older code and saves.</summary>
        public enum Stage { None = 0, HospitalCall = 1, Hospital = 2, SlumsCall = 3, Slums = 4, HotelCall = 5, Hotel = 6, RevelationCall = 7, Rooftop = 8, Epilogue = 9 }

        /// <summary>Which mission is next (0-based; <see cref="StoryMissionList.Count"/> once the story is done).</summary>
        public static int Index => Mathf.Clamp(StoryState.MissionIndex, 0, StoryMissionList.Count);
        public static bool Finished => Index >= StoryMissionList.Count;
        /// <summary>The current (or next) mission; null once the story is done.</summary>
        public static MissionDef Mission => Finished ? null : StoryMissionList.Get(Index);
        /// <summary>The current mission was handed out (its door is in the city).</summary>
        public static bool Accepted => StoryState.MissionActive && !Finished;
        public static Stage Current => (Stage)Mathf.Clamp(StoryState.MissionStage, 0, (int)Stage.Epilogue);

        public static StoryArena Arena => _runner != null ? _runner.arena : null;
        public static bool InArena => Arena != null;
        /// <summary>Inside an arena with enemies still standing.</summary>
        public static bool InFight => _runner != null && _runner.InFight;
        public static string Objective => _runner != null ? _runner.ObjectiveText : "";
        public static Vector3? ObjectiveTarget => _runner != null ? _runner.ObjectiveTarget : null;
        /// <summary>The current mission's door (null when there's none).</summary>
        public static Transform Door => _runner != null && _runner.DoorCurrent ? _runner.door.transform : null;
        /// <summary>Tests: seconds before a mission call rings (default 25).</summary>
        public static float CallDelay = 25f;
        /// <summary>Tests: ignore the missions' level requirements.</summary>
        public static bool IgnoreLevels;

        static StoryMissionRunner _runner;
        static MainStoryQuest _quest;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _runner = null;
            _quest = null;
            CallDelay = 25f;
            IgnoreLevels = false;
            CrewOpened = null;
            CrewProgress = null;
            CrewClosed = null;
            CrewUseRequested = null;
            CrewCount = null;
            JoinCrewAt = null;
            ProgressChanged = null;
            CrewLeadCheck = null;
            HostLevel = null;
            HostName = null;
            CrewHospital = CrewHotel = null;
        }

        // ================================================================== co-op: the host's story

        /// <summary>Your story moved on (a mission handed out or done). Co-op: the host's game tells its guests.</summary>
        public static event Action ProgressChanged;
        /// <summary>
        /// Co-op guest: may you take the host's story mission in through its door (door position, is it the finale)?
        /// Null = yes; otherwise why not (the host has to be right there to come in with you, and the ending is theirs).
        /// </summary>
        public static Func<Vector3, bool, string> CrewLeadCheck;
        /// <summary>Co-op guest: the host's level right now (0 = unknown).</summary>
        public static Func<int> HostLevel;
        /// <summary>Co-op: whose story you're on while you're a guest in their world (null in your own world).</summary>
        public static string HostName { get; private set; }
        /// <summary>Co-op guest: the hospital / hotel the host's story uses (facility ids), so the doors are where theirs are.</summary>
        internal static string CrewHospital, CrewHotel;

        /// <summary>
        /// Co-op guest: play the host's story while you're in their world: their mission, its door, their calls (only
        /// their game hands missions out and moves the story on; yours follows it). Your own progress waits in
        /// <see cref="StoryState.HomeMissionIndex"/> and is what saves write. Called again whenever the host's story moves.
        /// </summary>
        public static void FollowHostStory(string host, int index, bool active, string hospitalId, string hotelId)
        {
            bool fresh = !StoryState.Borrowed;
            bool places = (hospitalId ?? "") != (CrewHospital ?? "") || (hotelId ?? "") != (CrewHotel ?? "");
            StoryState.Borrow();
            HostName = string.IsNullOrEmpty(host) ? "Your crewmate" : host;
            CrewHospital = hospitalId ?? "";
            CrewHotel = hotelId ?? "";
            index = Mathf.Clamp(index, 0, StoryMissionList.Count);
            active = active && index < StoryMissionList.Count;
            bool moved = index != StoryState.MissionIndex || active != StoryState.MissionActive;
            if (moved) SetMission(index, active);
            if (fresh || places)
            {
                // The door goes up where the host's is (their hospital / hotel), even for the same mission number.
                SyncLegacy();
                if (_runner != null) { _runner.Changed(); _runner.DoorNow(); }
                if (_quest != null) SideQuests.Notify(_quest, Finished ? "done" : "step");
            }
        }

        /// <summary>
        /// Co-op: you left the friend's world: your own story again, exactly where you left it (the missions you played
        /// with them paid you, but don't move your own story). Returns a line saying where you are in it (null if nothing changed).
        /// </summary>
        public static string ReturnToOwnStory()
        {
            HostName = null;
            CrewHospital = CrewHotel = null;
            if (!StoryState.Borrowed) return null;
            StoryState.ReturnHome();
            SyncLegacy();
            if (_runner != null) { _runner.Changed(); _runner.DoorNow(); }
            if (_quest != null) SideQuests.Notify(_quest, Finished ? "done" : "step");
            Debug.Log("[Story] Back on our own story: mission " + (Index + 1) + (Accepted ? " (active)" : ""));
            if (!StoryState.TutorialDone) return null;
            var m = Mission;
            if (m == null) return "Your own story picks up where you left it.";
            return "Back on your own story: mission " + m.number + ", " + m.title + ".";
        }

        /// <summary>
        /// Co-op host: your story as your guests play it: the mission you're on, whether its door is open, and the
        /// hospital / hotel it uses (facility ids; "" when it doesn't use one).
        /// </summary>
        public static void CrewStory(out int index, out bool active, out string hospitalId, out string hotelId)
        {
            index = StoryState.MissionIndex;
            active = StoryState.MissionActive;
            hospitalId = hotelId = "";
            var m = Mission;
            if (m == null || CityFacilities.All.Count == 0) return;
            if (m.door == DoorKind.Hospital) hospitalId = StoryMissionRunner.ChosenId(FacilityKind.Hospital);
            else if (m.door == DoorKind.Hotel) hotelId = StoryMissionRunner.ChosenId(FacilityKind.Hotel);
        }

        /// <summary>Co-op guest: the host's level (0 when it isn't known).</summary>
        internal static int HostLevelNow()
        {
            if (HostLevel == null) return 0;
            try { return HostLevel(); }
            catch (Exception e) { Debug.LogException(e); return 0; }
        }

        // ================================================================== co-op crews

        /// <summary>
        /// Co-op: you went through a mission (or gig) door and its arena is open: your game runs it, and the crew can
        /// come in (<see cref="JoinCrew"/> in their games). Story missions are crew missions: everyone in the arena
        /// fights the same enemies, which get tougher with every hunter inside.
        /// </summary>
        public static event Action<CrewMissionSpec> CrewOpened;
        /// <summary>Co-op: your mission moved on (step, objective, props used).</summary>
        public static event Action<CrewMissionStatus> CrewProgress;
        /// <summary>Co-op: your mission's arena closed (token, objectives complete): the crew inside comes out with you.</summary>
        public static event Action<int, bool> CrewClosed;
        /// <summary>Co-op: you used a prop in a crewmate's mission (token, step, prop): their game uses it.</summary>
        public static event Action<int, int, int> CrewUseRequested;
        /// <summary>Co-op: hunters in the arena with this token, you included (null = just you).</summary>
        public static Func<int, int> CrewCount;
        /// <summary>Co-op: you used your story door where a crewmate is running that same mission: join theirs (door position, mission id → joined).</summary>
        public static Func<Vector3, string, bool> JoinCrewAt;

        /// <summary>The arena you're in, as the crew sees it (yours or a crewmate's); null outside.</summary>
        public static CrewMissionSpec CrewSpec => _runner != null ? _runner.Spec : null;
        /// <summary>In a crewmate's mission (their game runs it).</summary>
        public static bool Following => _runner != null && _runner.Following;
        /// <summary>In a mission your own game runs.</summary>
        public static bool OwnsArena => _runner != null && _runner.arena != null && !_runner.Following;
        /// <summary>Your mission's progress right now (null when you aren't running one).</summary>
        public static CrewMissionStatus? OwnStatus => OwnsArena ? _runner.OwnStatusNow() : (CrewMissionStatus?)null;
        /// <summary>You could go into a crewmate's mission right now (on your feet, on the street, not driving, no film playing).</summary>
        public static bool CanJoinCrew => _runner != null && _runner.CanJoin(out _);
        /// <summary>Into a crewmate's mission: builds the same arena here and puts you in it.</summary>
        public static bool JoinCrew(CrewMissionSpec spec, CrewMissionStatus? status) => _runner != null && _runner.JoinCrew(spec, status);
        /// <summary>The owner's latest progress in the crew mission you're in.</summary>
        public static void CrewStatus(CrewMissionStatus s) => _runner?.ApplyCrew(s, false);
        /// <summary>The owner closed crew mission <paramref name="token"/> (left it or finished it): out you come.</summary>
        public static void CrewEnded(int token, bool complete) => _runner?.CrewEnded(token, complete);
        /// <summary>A crewmate used a prop in your mission: use it.</summary>
        public static void CrewUse(int token, int step, int prop) => _runner?.CrewUse(token, step, prop);

        internal static void RaiseOpened(CrewMissionSpec s) { try { CrewOpened?.Invoke(s); } catch (Exception e) { Debug.LogException(e); } }
        internal static void RaiseProgress(CrewMissionStatus s) { try { CrewProgress?.Invoke(s); } catch (Exception e) { Debug.LogException(e); } }
        internal static void RaiseClosed(int token, bool complete) { try { CrewClosed?.Invoke(token, complete); } catch (Exception e) { Debug.LogException(e); } }
        internal static void RaiseUse(int token, int step, int prop) { try { CrewUseRequested?.Invoke(token, step, prop); } catch (Exception e) { Debug.LogException(e); } }

        /// <summary>Hunters in the arena <paramref name="token"/> (you included).</summary>
        internal static int Crew(int token)
        {
            if (CrewCount == null || token == 0) return 1;
            try { return Mathf.Max(1, CrewCount(token)); }
            catch (Exception e) { Debug.LogException(e); return 1; }
        }

        /// <summary>Starts (or resumes) the missions for this game: called when the hunter has spawned or a save was loaded.</summary>
        public static void Begin()
        {
            if (_runner == null)
            {
                var go = new GameObject("Story Missions");
                _runner = go.AddComponent<StoryMissionRunner>();
            }
            if (_quest == null) _quest = new MainStoryQuest();
            SideQuests.Register(_quest);
            StoryMissionList.RegisterContacts();
            ApplyIdentity();
            GameMenu.SaveSystem.PositionOverride = () => Arena != null ? (Arena.exit, Arena.exitRot.eulerAngles.y) : ((Vector3, float)?)null;
            // Arenas hang in the sky over whatever district is under them on the map: the district locks are for the streets.
            CityZones.OffStreetsCheck = () => Arena != null;
            StoryContacts.CollectorStory = CollectorLines;
            SyncLegacy();
            _runner.Changed();
            StoryGigs.Begin();
            MissionWaypoint.Ensure();   // the red waypoint to the current mission
        }

        /// <summary>The next mission's call comes in <paramref name="delay"/> seconds from now (or as soon as you're free).</summary>
        public static void CallSoon(float delay)
        {
            if (_runner != null) _runner.callAt = Time.time + Mathf.Max(0f, delay);
        }

        /// <summary>Once you play as the daughter, calls and films use her voice.</summary>
        public static void ApplyIdentity()
        {
            if (StoryState.PlaysDaughter) PhoneCall.PlayerVoice = () => VoiceCast.Daughter;
        }

        /// <summary>Old API: <see cref="Stage.Epilogue"/> ends the story (the finale does this); other stages map onto the forty missions.</summary>
        public static void SetStage(Stage s)
        {
            if (s == Stage.Epilogue) SetMission(StoryMissionList.Count, false);
            else
            {
                StoryMissionList.FromLegacyStage((int)s, out int index, out bool active);
                SetMission(index, active);
            }
        }

        /// <summary>Moves the story to mission <paramref name="index"/> (handed out already when <paramref name="active"/>).</summary>
        public static void SetMission(int index, bool active)
        {
            index = Mathf.Clamp(index, 0, StoryMissionList.Count);
            if (index == StoryState.MissionIndex && active == StoryState.MissionActive) return;
            bool next = index != StoryState.MissionIndex;
            StoryState.MissionIndex = index;
            StoryState.MissionActive = active && index < StoryMissionList.Count;
            SyncLegacy();
            Debug.Log("[Story] Mission " + (index + 1) + " / " + StoryMissionList.Count + (StoryState.MissionActive ? " (active)" : "") +
                      (index < StoryMissionList.Count ? ": " + StoryMissionList.Get(index).title : " (story done)"));
            if (_runner != null)
            {
                if (next) _runner.Changed();
                _runner.DoorNow();
            }
            if (_quest != null) SideQuests.Notify(_quest, Finished ? "done" : "step");
            try { ProgressChanged?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>Keeps the old stage number in step (older code checks it).</summary>
        static void SyncLegacy()
        {
            if (!StoryState.TutorialDone && StoryState.MissionIndex == 0 && !StoryState.MissionActive) return;
            int i = StoryState.MissionIndex;
            bool a = StoryState.MissionActive;
            int bar = StoryMissionList.IndexOf("bar"), pent = StoryMissionList.IndexOf("penthouse"), roof = StoryMissionList.IndexOf("roof");
            int stage;
            if (i >= StoryMissionList.Count) stage = (int)Stage.Epilogue;
            else if (i >= roof) stage = a ? (int)Stage.Rooftop : (int)Stage.RevelationCall;
            else if (i >= pent) stage = i == pent && !a ? (int)Stage.HotelCall : (int)Stage.Hotel;
            else if (i >= bar) stage = i == bar && !a ? (int)Stage.SlumsCall : (int)Stage.Slums;
            else stage = i == 0 && !a ? (int)Stage.HospitalCall : (int)Stage.Hospital;
            StoryState.MissionStage = stage;
        }

        /// <summary>Tests: jump to a mission (by id) and ring its call at once.</summary>
        public static void Skip(string id, bool active = false)
        {
            int i = StoryMissionList.IndexOf(id);
            if (i < 0) { Debug.LogWarning("[Story] No mission " + id); return; }
            SetMission(i, active);
            if (_runner != null) { _runner.Changed(); _runner.callAt = Time.time; }
        }

        /// <summary>Tests: jump to an old stage.</summary>
        public static void Skip(Stage s)
        {
            SetStage(s);
            if (_runner != null) { _runner.Changed(); _runner.callAt = Time.time; }
        }

        /// <summary>Tests: go into the current mission (as if the door was used).</summary>
        public static bool EnterNow()
        {
            if (_runner == null || _runner.door == null) return false;
            _runner.door.Interact();
            return true;
        }

        /// <summary>Tests: stops the story radio and drops the lines waiting to be said.</summary>
        public static void Hush() => _runner?.Hush();

        /// <summary>Tests: finish the step in progress (kills what's standing, uses the props).</summary>
        public static bool ForceStep() => _runner != null && _runner.ForceStep();

        /// <summary>Leaves the arena you're in (back out the door you came in).</summary>
        public static void Leave() => _runner?.ExitArena(false);

        internal static StoryMissionRunner Runner => _runner;

        internal static int PlayerLevel() => Progression.PlayerProgress.Level;

        /// <summary>You're strong enough for <paramref name="m"/>.</summary>
        internal static bool LevelOk(MissionDef m) => m == null || IgnoreLevels || PlayerLevel() >= m.level;

        /// <summary>Calling the Collector yourself: he reminds you what he wants.</summary>
        static IEnumerable<CallLine> CollectorLines()
        {
            var m = Mission;
            if (!Finished && (m == null || !StoryState.TutorialDone)) return null;
            return CollectorLinesFor(Finished, StoryState.PlaysDaughter, StoryState.Ending, m, Accepted, m != null && LevelOk(m));
        }

        /// <summary>What the Collector says when you call him (also listed for the voice baker).</summary>
        internal static IEnumerable<CallLine> CollectorLinesFor(bool finished, bool daughter, string ending, MissionDef m, bool accepted, bool levelOk)
        {
            if (finished)
            {
                if (daughter)
                    return new[] { CallLine.Them("Zero zero zero two. You're not supposed to have this number."), CallLine.Me("I have his. Give him back."), CallLine.Them("Come and take him.") };
                if (ending == "ended")
                    return new[] { CallLine.Them("Your balance is lower than it's ever been. Don't make me regret it."), CallLine.Me("You won't see me coming.") };
                return null;
            }
            if (m == null) return null;
            if (!accepted)
            {
                if (!levelOk)
                    return new[]
                    {
                        CallLine.Them("I don't have work for a hunter your size. Come back at level " + m.level + "."),
                        CallLine.Me("And until then?"),
                        CallLine.Them("Bounties. HSC gigs. Anything that makes you worth the hardware."),
                    };
                return new[] { CallLine.Them("I'll call you. Don't call me.") };
            }
            switch (m.id)
            {
                case "bar":
                    return new[] { CallLine.Them("The Rusty Halo. Rook. I wasn't unclear."), CallLine.Me("I'm on my way."), CallLine.Them("Then walk faster.") };
                case "penthouse":
                    return new[] { CallLine.Them("Marchetti. The penthouse. My component. Go."), CallLine.Me("And then?"), CallLine.Them("And then you get to keep existing.") };
                case "roof":
                    return new[] { CallLine.Them("It's on the roof. Terminate it."), CallLine.Me("Who is she?"), CallLine.Them("Property. Go.") };
            }
            if (m.giver != Giver.Collector)
                return new[] { CallLine.Them("Aren't you busy with someone else's errand? Finish it. Then you're mine again.") };
            return (m.number % 3) switch
            {
                0 => new[] { CallLine.Them(m.title + ". You have the address. Go."), CallLine.Me("Going.") },
                1 => new[] { CallLine.Them("Every minute on this line is a minute you're not doing " + m.title.ToLowerInvariant() + "."), CallLine.Me("I'm on it.") },
                _ => new[] { CallLine.Them("Follow the beacon. It's not complicated. Neither are you."), CallLine.Me("Charming.") },
            };
        }

        // ================================================================== memory chips

        /// <summary>Puts a memory chip in the hunter's pockets (or at their feet when there's no room). Each chip once per game.</summary>
        public static void GiveChip(string memoryId)
        {
            var rec = MemoryLibrary.Get(memoryId);
            if (rec == null) { Debug.LogWarning("[Story] No memory " + memoryId); return; }
            if (HasChip(memoryId))
            {
                HUDMessages.Show("You already have the memory chip: " + rec.title + ".", rec.accent);
                return;
            }
            var item = GameMenu.SaveSystem.FindItem(rec.itemKey);
            if (item == null)
            {
                // The chip assets weren't made (Tools ▸ Story ▸ Build Story Items): a temporary chip still plays.
                var chip = ScriptableObject.CreateInstance<MemoryChipDefinition>();
                chip.name = rec.itemKey;
                chip.hideFlags = HideFlags.DontSave;
                chip.displayName = "Memory Chip: " + rec.title;
                chip.description = rec.blurb;
                chip.category = ItemCategory.Tool;
                chip.rarity = ItemRarity.Legendary;
                chip.iconShape = ItemIconShape.Chip;
                chip.iconTint = rec.accent;
                chip.memoryId = rec.id;
                item = chip;
                Debug.LogWarning("[Story] Chip item " + rec.itemKey + " is missing: run Tools > Story > Build Story Items.");
            }
            GiveItem(item, 1);
            StoryState.SetFlag("chip:" + memoryId);
            HUDFeed.Post("MEMORY CHIP", rec.label + "  //  " + rec.title, rec.accent);
            HUDMessages.Show("Memory chip: " + rec.title + ". Select it on your hotbar and use it to remember.", rec.accent);
            DeviceSounds.Success();
        }

        public static bool HasChip(string memoryId) => StoryState.HasFlag("chip:" + memoryId);

        /// <summary>Into your pockets, or at your feet when they're full.</summary>
        internal static void GiveItem(ItemDefinition item, int count)
        {
            if (item == null || count <= 0) return;
            var inv = PlayerInventory.Local;
            var stack = new ItemStack(item, count);
            if (inv != null && inv.TryAdd(stack)) return;
            var pl = CityPlayerSpawner.Player;
            var at = pl != null ? pl.transform.position + pl.transform.forward * 0.8f + Vector3.up * 0.3f : Vector3.zero;
            var go = new GameObject("Pickup - " + item.DisplayName);
            go.transform.position = at;
            var p = go.AddComponent<ItemPickup>();
            p.item = item;
            p.count = count;
        }

        // ================================================================== who speaks a line

        internal static StoryRadio.Line ToRadio(RadioLine l)
        {
            if (l.contact != Giver.None)
            {
                ContactLook(l.contact, out var voice, out var name, out var color);
                return new StoryRadio.Line(VoiceCast.OverArmband(voice), name, color, l.text, l.spoken);
            }
            var v = MemoryLibrary.VoiceOf(l.who);
            if (l.who is Speaker.Collector or Speaker.Kalisky) v = VoiceCast.OverArmband(v);
            string who = l.who == Speaker.FatherCyborg ? "You" : MemoryLibrary.NameOf(l.who);
            return new StoryRadio.Line(v, who, MemoryLibrary.ColorOf(l.who), l.text, l.spoken);
        }

        internal static void ContactLook(Giver g, out VoiceProfile voice, out string name, out Color color)
        {
            switch (g)
            {
                case Giver.Collector: voice = VoiceCast.Collector; name = "The Collector"; color = MemoryLibrary.ColorOf(Speaker.Collector); return;
                case Giver.Kalisky: voice = VoiceCast.DrKalisky; name = "Dr. Kalisky"; color = MemoryLibrary.ColorOf(Speaker.Kalisky); return;
                case Giver.Reyes: voice = StoryMissionList.ReyesVoice; name = "Officer Reyes"; color = StoryMissionList.ReyesColor; return;
                case Giver.Juno: voice = StoryMissionList.JunoVoice; name = "Juno"; color = StoryMissionList.JunoColor; return;
                case Giver.Unknown: voice = StoryMissionList.UnknownVoice; name = "Unknown Caller"; color = StoryMissionList.UnknownColor; return;
            }
            voice = MemoryLibrary.HunterVoice;
            name = "You";
            color = MemoryLibrary.ColorOf(Speaker.FatherCyborg);
        }

        /// <summary>Plays mission lines as subtitles + voices (queued after whatever is playing).</summary>
        internal static void Say(RadioLine[] lines, string header = null, Color? accent = null, Action done = null)
        {
            if (lines == null || lines.Length == 0) { done?.Invoke(); return; }
            var list = new List<StoryRadio.Line>(lines.Length);
            foreach (var l in lines) list.Add(ToRadio(l));
            if (_runner != null) _runner.Queue(list, header, accent, done);
            else StoryRadio.Play(list, header, accent, done);
        }
    }

    /// <summary>The main story in the quest tracker.</summary>
    sealed class MainStoryQuest : SideQuest
    {
        public override string Id => "main_story";
        public override string Title => StoryMissions.Runner != null ? StoryMissions.Runner.Title : "Main Story";
        public override bool Active => (StoryState.TutorialDone || StoryMissions.Following) && !string.IsNullOrEmpty(StoryMissions.Objective);
        public override bool Done => false;
        public override string Objective => StoryMissions.Objective;
        public override Vector3? Target => StoryMissions.ObjectiveTarget;
        public override Color Accent => new Color(1f, 0.38f, 0.5f);
        public override string Kicker => StoryMissions.Runner != null ? StoryMissions.Runner.Kicker : "MAIN STORY";
        public override int Priority => StoryMissions.Finished ? -1 : 50;
    }

    /// <summary>Runs the missions in the game scene: calls, mission doors, arenas, steps, rewards.</summary>
    public class StoryMissionRunner : MonoBehaviour
    {
        internal StoryArena arena;
        internal StoryProp door;
        internal float callAt = -1f;
        bool _calling, _moving;
        int _doorIndex = -1;
        bool _doorAccepted;
        float _nextDoorCheck;
        bool _finale, _gig;
        int _errors;

        // The mission being played (null outside).
        MissionDef _m;
        int _step;
        bool _stepStarted, _allDone;
        readonly List<BountyTarget> _enemies = new List<BountyTarget>();
        BountyTarget _boss;
        bool _bossYielded;
        float _yieldAt;
        readonly List<StoryProp> _props = new List<StoryProp>();
        readonly HashSet<StoryProp> _used = new HashSet<StoryProp>();
        StoryProp _useProp;
        float _surviveEnd, _nextWave, _nextHolo;
        int _stepTotal, _stepBase, _stepCrew;
        /// <summary>How many grunts one hunter faces at once in this step (they're balanced as a room: see <see cref="StoryBalance"/>).</summary>
        int _room;
        readonly List<GameObject> _hiddenRain = new List<GameObject>();
        Func<PlayerHealth, bool> _prevDeath;

        // Co-op crews (see StoryMissions.CrewOpened / JoinCrew).
        int _token;                       // the arena's place: BountyHunters.LocalSpace while inside, Space of its enemies
        CrewMissionSpec _spec;            // the arena as the crew sees it (ours, or the crewmate's we followed into)
        bool _follower;                   // in a crewmate's mission: their game runs it, ours shows it
        bool _sameStory;                  // ... and it's our own next story mission too (it counts for us)
        bool _crewDone;                   // follower: the owner's objectives are complete
        bool? _crewEndPending;            // follower: the owner closed it while we were mid-fade
        int _builtStep = -1;              // follower: the step whose props stand in our arena
        CrewMissionStatus _crew;          // follower: the owner's latest news
        CrewMissionStatus _sent;          // owner: what the crew heard last
        bool _sentAny;
        readonly List<BountyTarget> _copies = new List<BountyTarget>();
        float _nextCopyScan;
        static readonly System.Random TokenRng = new System.Random();

        internal CrewMissionSpec Spec => arena != null ? _spec : null;
        internal bool Following => arena != null && _follower;

        // Lines waiting for the radio to be free.
        /// <summary>Radio lines waiting their turn; <c>inArena</c>: said inside a mission (dropped when you leave it).</summary>
        readonly List<(List<StoryRadio.Line> lines, string header, Color? accent, Action done, bool inArena)> _lines = new List<(List<StoryRadio.Line>, string, Color?, Action, bool)>();
        bool _playingArenaLines;

        static MissionDef Next => StoryMissions.Mission;

        public bool InFight
        {
            get
            {
                if (arena == null) return false;
                if (_follower)
                {
                    foreach (var c in Copies()) if (c != null && c.IsAlive && c.Engaged) return true;
                    return false;
                }
                foreach (var e in _enemies) if (e != null && e.IsAlive && e.Engaged) return true;
                return _boss != null && _boss.IsAlive && _boss.Engaged && !FinaleGuardAbility.HasYielded(_boss);
            }
        }

        // ================================================================== what the tracker shows

        public string Title
        {
            get
            {
                if (_m != null) return _m.title;
                if (StoryMissions.Finished) return StoryState.PlaysDaughter ? "Bring Him Back" : "Bring Her Back";
                var m = _m ?? Next;
                if (m == null) return "Main Story";
                if (StoryMissions.Accepted || _m != null) return m.title;
                return StoryState.Borrowed ? StoryMissions.HostName + "'s Story" : "Main Story";
            }
        }

        public string Kicker
        {
            get
            {
                if (_m != null && _follower && _spec != null) return "CREW  //  " + (string.IsNullOrEmpty(_spec.ownerName) ? "YOUR CREWMATE" : _spec.ownerName.ToUpperInvariant()) + "'S " + (_gig ? "GIG" : "MISSION");
                if (_m != null) return _m.Kicker;
                if (StoryState.Borrowed) return "CREW  //  " + (StoryMissions.HostName ?? "YOUR CREWMATE").ToUpperInvariant() + "'S STORY";
                if (StoryMissions.Finished) return "MAIN STORY";
                var m = _m ?? Next;
                return m != null ? m.Kicker : "MAIN STORY";
            }
        }

        public string ObjectiveText
        {
            get
            {
                if (arena != null) return ArenaObjective();
                if (StoryMissions.Finished)
                    return StoryState.PlaysDaughter ? "Keep his memory chip safe. Find a way to restore him. Bring down HSC."
                                                    : "Keep her memory chip safe. Find a way to restore her. Bring down HSC.";
                var m = Next;
                if (m == null || !StoryState.TutorialDone) return "";
                if (!StoryMissions.Accepted)
                {
                    if (StoryState.Borrowed)
                    {
                        // A friend's story: their game hands the next mission out (to them; you'll see its door).
                        string host = StoryMissions.HostName ?? "Your crewmate";
                        int hl = StoryMissions.HostLevelNow();
                        if (hl > 0 && hl < m.level)
                            return host + "'s next mission needs level " + m.level + " (" + host + " is level " + hl + "): hunt bounties or take HSC gigs together";
                        return "Stick with " + host + ": the call for their next mission is coming";
                    }
                    if (_calling) return m.giver == Giver.None ? "" : "Answer your armband (" + Keybinds.Name(GameAction.Armband) + ")";
                    if (!StoryMissions.LevelOk(m))
                        return "Reach level " + m.level + " for the next mission (you're level " + StoryMissions.PlayerLevel() + "): hunt bounties or take HSC gigs";
                    return "";
                }
                var zone = CityZones.HasLayout ? CityZones.Get(m.zone) : null;
                if (zone != null && CityZones.IsLocked(m.zone))
                    return "Reach level " + zone.requiredLevel + " to get into " + ZoneName(m.zone) + " (you're level " + StoryMissions.PlayerLevel() + ")";
                return m.door switch
                {
                    DoorKind.Hospital => "Go to " + FacilityName(Hospital(), "HSC Medical") + ": " + Cap(m.doorTitle),
                    DoorKind.Hotel => "Go to " + FacilityName(Hotel(), "the hotel") + ": " + Cap(m.doorTitle),
                    DoorKind.Bar => "Find the Rusty Halo bar in the Slums",
                    _ => "Go to " + Cap(m.doorTitle) + " in " + ZoneName(m.zone),
                };
            }
        }

        public Vector3? ObjectiveTarget
        {
            get
            {
                if (arena != null) return ArenaTarget();
                if (StoryMissions.Finished) return HscHeadquarters.Exists ? HscHeadquarters.Entrance : (Vector3?)null;
                return StoryMissions.Accepted && door != null ? door.transform.position : (Vector3?)null;
            }
        }

        static string ZoneName(ZoneId z) => z switch
        {
            ZoneId.Subs => "the Subs",
            ZoneId.Slums => "the Slums",
            ZoneId.Rich => "the Rich district",
            _ => "Downtown",
        };

        /// <summary>"PIKE RESIDENCE" → "Pike Residence".</summary>
        static string Cap(string s)
        {
            if (string.IsNullOrEmpty(s)) return "the mission door";
            var words = s.ToLowerInvariant().Split(' ');
            for (int i = 0; i < words.Length; i++)
                if (words[i].Length > 0) words[i] = char.ToUpperInvariant(words[i][0]) + words[i].Substring(1);
            return string.Join(" ", words).Replace("Hsc", "HSC").Replace("Dr.", "Dr.");
        }

        static string FacilityName(Facility f, string fallback) => f != null && !string.IsNullOrEmpty(f.name) ? f.name : fallback;

        // ================================================================== progress

        internal void Changed()
        {
            callAt = Time.time + StoryMissions.CallDelay;
            _calling = false;
            _doorIndex = -2;   // stale: the next check takes down the old door and builds the right one
        }

        /// <summary>The door matches the mission in hand (a finished mission's door is never left behind to walk back into).</summary>
        internal bool DoorCurrent => door != null && _doorIndex >= 0 && StoryMissions.Accepted && _doorIndex == StoryMissions.Index;

        /// <summary>Checks the door now instead of at the next tick.</summary>
        internal void DoorNow()
        {
            _nextDoorCheck = 0f;
            try { if (GameMenu.GameFlow.InGame) EnsureDoor(); }
            catch (Exception e) { Debug.LogException(e); }
        }

        void Update()
        {
            try
            {
                if (!GameMenu.GameFlow.InGame) return;
                PumpLines();
                // (In a friend's world their game gets the calls: ours shows their mission once they take it.)
                if (StoryState.TutorialDone && !StoryMissions.Finished && !StoryMissions.Accepted && !StoryState.Borrowed) TickHandout();
                if (Time.time >= _nextDoorCheck)
                {
                    _nextDoorCheck = Time.time + 1f;
                    EnsureDoor();
                    TickRecall();
                }
                if (arena != null && _m != null) TickArena();
            }
            catch (Exception e) { if (_errors++ < 5) Debug.LogException(e); }
        }

        bool Calm()
        {
            var hp = LocalPlayer.Health;
            return StoryState.TutorialDone && !Tutorial.Running && !IntroCinematic.Playing && !PhoneCall.Busy && arena == null && !_moving &&
                   !MemoryChooser.IsOpen && !StoryFinale.Choosing && !StoryRadio.Playing && hp != null && hp.IsAlive && !ScreenFade.Busy &&
                   !StoryGigs.InGig;
        }

        /// <summary>The next mission's giver rings (or, for a personal one, it comes back to you) once you're strong enough.</summary>
        void TickHandout()
        {
            var m = Next;
            if (m == null || _calling || callAt < 0f || Time.time < callAt || !StoryMissions.LevelOk(m) || !Calm()) return;
            if (m.giver == Giver.None)
            {
                _calling = true;
                ContactLookHeader(m, out var header, out var accent);
                StoryMissions.Say(m.thought, header, accent, () =>
                {
                    _calling = false;
                    Accept(m);
                });
                return;
            }
            string who = m.GiverContact;
            if (ContactsBook.Get(who) == null) StoryMissionList.RegisterContacts();
            bool known = ContactsBook.IsKnown(who);
            ContactsBook.Reveal(who, m.giver is Giver.Collector or Giver.Kalisky || known);
            IEnumerable<CallLine> lines = m.callFactory != null ? m.callFactory(FacilityName(Hotel(), "the hotel")) : m.call;
            _calling = ContactsBook.Call(who, lines, r =>
            {
                _calling = false;
                // Missed or declined, it's on your voicemail: the mission is yours either way.
                Accept(m);
            }, 20f, true);
            if (!_calling) callAt = Time.time + 8f;
        }

        static void ContactLookHeader(MissionDef m, out string header, out Color accent)
        {
            header = m.Kicker;
            accent = m.color;
        }

        void Accept(MissionDef m)
        {
            // A call that was still ringing when we joined a friend's world: their story is on now (ours waits).
            if (m != Next || StoryState.Borrowed) return;
            StoryMissions.SetMission(StoryMissions.Index, true);
            HUDFeed.Post("NEW MISSION", m.title + "  //  " + ZoneName(m.zone), m.color);
            if (GameMenu.GameFlow.InGame) GameMenu.GameFlow.Save(false);
            // The first mission in a new district: its chapter film.
            if (!string.IsNullOrEmpty(m.chapter) && !StoryState.HasFlag("chapter:" + m.chapter))
            {
                StoryState.SetFlag("chapter:" + m.chapter);
                StartCoroutine(PlayChapterSoon(m.chapter));
            }
        }

        IEnumerator PlayChapterSoon(string chapter)
        {
            float t = 0f;
            while ((PhoneCall.Busy || StoryRadio.Playing || ScreenFade.Busy) && t < 20f) { t += Time.unscaledDeltaTime; yield return null; }
            yield return new WaitForSeconds(0.6f);
            if (arena != null || _moving) yield break;
            try
            {
                if (!IntroCinematic.PlayChapter(chapter, null)) Debug.Log("[Story] No chapter film for " + chapter);
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>What goes through your head the first time you walk the Slums.</summary>
        internal static readonly string[] RecallLines =
        {
            "I know this street. The laundromat on the corner. The stairs with the broken rail.",
            "I grew up here. I raised someone here... Who?",
        };

        /// <summary>The first time you walk the Slums: the streets you grew up on.</summary>
        void TickRecall()
        {
            if (StoryState.PlaysDaughter || StoryState.HasFlag("slums-recall") || arena != null || !Calm()) return;
            var pl = CityPlayerSpawner.Player;
            if (pl == null || !CityZones.HasLayout || CityZones.ZoneAt(pl.transform.position) != ZoneId.Slums) return;
            StoryState.SetFlag("slums-recall");
            var me = MemoryLibrary.HunterVoice;
            var c = MemoryLibrary.ColorOf(Speaker.FatherCyborg);
            StoryRadio.Play(System.Array.ConvertAll(RecallLines, t => new StoryRadio.Line(me, "You", c, t)), "THE SLUMS", c);
        }

        // ================================================================== lines

        internal void Queue(List<StoryRadio.Line> lines, string header, Color? accent, Action done)
        {
            _lines.Add((lines, header, accent, done, arena != null));
            PumpLines();
        }

        void PumpLines()
        {
            if (_lines.Count == 0 || StoryRadio.Playing || PhoneCall.Busy || IntroCinematic.Playing) return;
            var (lines, header, accent, done, inArena) = _lines[0];
            _lines.RemoveAt(0);
            _playingArenaLines = inArena;
            StoryRadio.Play(lines, header, accent, () =>
            {
                _playingArenaLines = false;
                done?.Invoke();
            });
        }

        /// <summary>
        /// Leaving an arena: what was said in there stops piling up. Out of a finished mission the newest bit is kept (and
        /// what's playing finishes); out of a failed one it all goes.
        /// </summary>
        void DropArenaLines(bool keepNewest)
        {
            int newest = -1;
            if (keepNewest)
                for (int i = _lines.Count - 1; i >= 0; i--)
                    if (_lines[i].inArena) { newest = i; break; }
            for (int i = _lines.Count - 1; i >= 0; i--)
            {
                if (!_lines[i].inArena || i == newest) continue;
                var done = _lines[i].done;
                _lines.RemoveAt(i);
                try { done?.Invoke(); }
                catch (Exception e) { Debug.LogException(e); }
            }
            if (!keepNewest && _playingArenaLines && StoryRadio.Playing) StoryRadio.Stop();
        }

        /// <summary>Tests: silences the radio and drops every waiting line.</summary>
        internal void Hush()
        {
            var waiting = _lines.ToArray();
            _lines.Clear();
            foreach (var l in waiting)
                try { l.done?.Invoke(); }
                catch (Exception e) { Debug.LogException(e); }
            if (StoryRadio.Playing) StoryRadio.Stop();
        }

        // ================================================================== mission doors

        Facility Hospital() => Chosen(FacilityKind.Hospital, "story-hospital:", null);
        Facility Hotel() => Chosen(FacilityKind.Hotel, "story-hotel:", ZoneId.Rich);

        /// <summary>Co-op host: the id of the hospital / hotel your story uses (your guests' doors go up at the same one).</summary>
        internal static string ChosenId(FacilityKind kind)
        {
            var f = kind == FacilityKind.Hospital ? Chosen(kind, "story-hospital:", null)
                  : kind == FacilityKind.Hotel ? Chosen(kind, "story-hotel:", ZoneId.Rich) : null;
            return f != null ? f.id ?? "" : "";
        }

        /// <summary>The hospital / hotel the story uses (remembered): the nearest one to home in <paramref name="prefer"/>, else the nearest open one.</summary>
        static Facility Chosen(FacilityKind kind, string flag, ZoneId? prefer)
        {
            // Co-op: in a friend's world, theirs (the door is where it is in their game; nothing remembered for ours).
            if (StoryState.Borrowed)
            {
                var crew = CityFacilities.Find(kind == FacilityKind.Hospital ? StoryMissions.CrewHospital : kind == FacilityKind.Hotel ? StoryMissions.CrewHotel : null);
                if (crew != null) return crew;
            }
            foreach (var f in CityFacilities.OfKind(kind))
                if (StoryState.HasFlag(flag + f.id)) return f;
            var home = RestBed.Apartment != null ? RestBed.Apartment.transform.position : LocalPlayer.Position;
            Facility best = null;
            float bestD = float.MaxValue;
            if (prefer.HasValue)
                foreach (var f in CityFacilities.OfKind(kind))
                {
                    if (f.zone != prefer.Value) continue;
                    float d = (f.door - home).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = f; }
                }
            if (best == null)
                foreach (var f in CityFacilities.OfKind(kind))
                {
                    // Your own level (a crewmate opening a district for you mustn't make your story remember a door you can't reach alone).
                    if (CityZones.HasLayout && CityZones.OwnLocked(f.zone)) continue;
                    float d = (f.door - home).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = f; }
                }
            if (best == null) best = CityFacilities.Nearest(kind, home);
            // Only remember a pick that won't change: the preferred zone's, or one made with nothing locked.
            if (best != null && (!prefer.HasValue || best.zone == prefer.Value)) StoryState.SetFlag(flag + best.id);
            return best;
        }

        void EnsureDoor()
        {
            int want = StoryMissions.Accepted ? StoryMissions.Index : -1;
            if (arena != null || _moving) return;
            if (want == _doorIndex && (want < 0 ? door == null : door != null)) return;
            if (door != null)
            {
                // Off at once (Destroy waits for the end of the frame): the next door may go up on the same spot now.
                var old = door.transform.root.gameObject;
                old.SetActive(false);
                Destroy(old);
            }
            door = null;
            _doorIndex = want;
            if (want < 0) return;
            if (CityFacilities.All.Count == 0 || !CityZones.HasLayout) { _doorIndex = -1; return; }
            var m = StoryMissionList.Get(want);
            switch (m.door)
            {
                case DoorKind.Hospital:
                {
                    var f = Hospital();
                    if (f == null) break;
                    var side = Vector3.Cross(Vector3.up, Flat(f.outward));
                    door = BuildDoor(f.door + Flat(f.outward) * 1.4f + side * 3.4f, Flat(f.outward), m.doorTitle, "HSC MEDICAL", m);
                    break;
                }
                case DoorKind.Bar:
                {
                    if (!BarSpot(out var pos, out var facing)) break;
                    door = BuildBar(pos, facing, m);
                    break;
                }
                case DoorKind.Hotel:
                {
                    var f = Hotel();
                    if (f == null) break;
                    var side = Vector3.Cross(Vector3.up, Flat(f.outward));
                    door = BuildDoor(f.door + Flat(f.outward) * 1.4f - side * 3.4f, Flat(f.outward), m.doorTitle, f.name ?? "HOTEL", m);
                    break;
                }
                default:
                {
                    if (!SidewalkSpot(m, out var pos, out var facing)) break;
                    door = BuildDoor(pos, facing, m.doorTitle, m.doorSub ?? "", m);
                    break;
                }
            }
            if (door == null) _doorIndex = -1;
        }

        internal static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }

        /// <summary>
        /// The first solid thing below <paramref name="p"/> that isn't a story door post. The last mission's door is
        /// only gone at the end of the frame the next one is built in, so when two missions in a row share a door
        /// (the hotel's) the new post stood on top of the old one, 2.3 m up, and you came back out up there.
        /// </summary>
        internal static Vector3 Ground(Vector3 p)
        {
            float best = float.MaxValue;
            var at = p;
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 3f, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.distance >= best || IsDoorPost(h.collider)) continue;
                best = h.distance;
                at = h.point;
            }
            return at;
        }

        static bool IsDoorPost(Collider c) => c != null && c.transform.root.name.StartsWith("Story Door", StringComparison.Ordinal);

        /// <summary>
        /// Where you come back out of a mission door: the first spot in front of (or beside) the door that's on the
        /// street itself (not up on a bench or an awning) with room for a hunter. The spot straight ahead used to
        /// be taken blind, and about half the doors put you back out half inside a shop front, a porch or a post.
        /// </summary>
        internal static Vector3 WayOut(Transform door, GameObject player)
        {
            var fwd = Flat(door.forward);
            var side = Vector3.Cross(Vector3.up, fwd);
            var chest = door.position + fwd * 0.3f + Vector3.up * 1.1f;
            foreach (var o in WayOutTries)
            {
                var p = Ground(door.position + fwd * o.y + side * o.x);
                if (Mathf.Abs(p.y - door.position.y) > 0.35f) continue;   // up on something, or down a drop
                // In plain sight of the door (a building's walls are hollow: a spot inside one would "fit").
                if (Fits(p, player) && !Blocked(chest, p + Vector3.up * 1.1f, player)) return p + Vector3.up * 0.05f;
            }
            return Ground(door.position + fwd * 1.6f) + Vector3.up * 0.05f;
        }

        static bool Blocked(Vector3 from, Vector3 to, GameObject player)
        {
            var d = to - from;
            foreach (var h in Physics.RaycastAll(from, d, d.magnitude, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider != null && (player == null || !h.collider.transform.IsChildOf(player.transform))) return true;
            return false;
        }

        /// <summary>Spots to try (x to the side, y out from the door), nearest the old one first.</summary>
        static readonly Vector2[] WayOutTries =
        {
            new Vector2(0f, 1.6f), new Vector2(0f, 2.3f), new Vector2(-1.2f, 1.6f), new Vector2(1.2f, 1.6f), new Vector2(0f, 1.1f),
            new Vector2(-1.2f, 2.5f), new Vector2(1.2f, 2.5f), new Vector2(0f, 3.2f), new Vector2(-2.3f, 1.4f), new Vector2(2.3f, 1.4f),
            new Vector2(-2.3f, 2.6f), new Vector2(2.3f, 2.6f), new Vector2(-1.2f, 3.4f), new Vector2(1.2f, 3.4f), new Vector2(0f, 4.2f),
        };

        /// <summary>Does a standing hunter fit at <paramref name="feet"/> (nothing solid around them but the ground)?</summary>
        static bool Fits(Vector3 feet, GameObject player)
        {
            const float r = 0.36f, h = 1.8f;
            foreach (var c in Physics.OverlapCapsule(feet + Vector3.up * (r + 0.1f), feet + Vector3.up * (h - r), r, ~0, QueryTriggerInteraction.Ignore))
                if (c != null && (player == null || !c.transform.IsChildOf(player.transform))) return false;
            return true;
        }

        /// <summary>A sidewalk spot in the mission's district, always the same one for the same mission (away from the edges).</summary>
        internal static bool SidewalkSpot(MissionDef m, out Vector3 pos, out Vector3 facing) => SidewalkSpot(m.zone, m.id, out pos, out facing);

        internal static bool SidewalkSpot(ZoneId zone, string key, out Vector3 pos, out Vector3 facing)
        {
            pos = Vector3.zero;
            facing = Vector3.forward;
            var points = CityZones.SidewalkPoints(zone);
            if (points.Count == 0) return false;
            var mid = CityZones.LabelPoint(zone);
            var sorted = new List<Vector3>(points);
            sorted.Sort((a, b) => (a - mid).sqrMagnitude.CompareTo((b - mid).sqrMagnitude));
            int usable = Mathf.Max(1, Mathf.RoundToInt(sorted.Count * 0.75f));
            // Keep clear of the bar's spot (the nearest point to the middle of the Slums).
            int start = zone == ZoneId.Slums && usable > 4 ? 3 : 0;
            int h = StableHash(key);
            pos = sorted[start + (int)((uint)h % (uint)Mathf.Max(1, usable - start))];
            var block = CityZones.BlockCenter(CityZones.BlockAt(pos));
            facing = Flat(pos - block);   // away from the buildings, to the road
            return true;
        }

        static int StableHash(string s)
        {
            unchecked
            {
                int h = 23;
                if (s != null) foreach (char c in s) h = h * 31 + c;
                return h & 0x7fffffff;
            }
        }

        /// <summary>An access post by a door: a lit panel, a beam of light you can see from the street, a map marker.</summary>
        StoryProp BuildDoor(Vector3 pos, Vector3 facing, string title, string sub, MissionDef m)
        {
            var color = m.color;
            var p = BuildPost(pos, facing, title, sub, "MISSION " + m.number, color, new Color(1f, 0.45f, 0.55f), out var root);
            p.prompt = () => DoorPrompt(m);
            p.use = () => TryEnter(m);
            // Red, like the mission waypoint on screen; high priority so it's on top of shop and street pins.
            var marker = MinimapMarker.Add(root.gameObject, MinimapIcon.Diamond, MissionWaypoint.Red, "!", "Mission: " + Cap(title), true, 26f, 95);
            marker.category = MapCategory.Quest;
            return p;
        }

        /// <summary>The beacon post itself (used by gigs too).</summary>
        internal static StoryProp BuildPost(Vector3 pos, Vector3 facing, string title, string sub, string kicker, Color color, Color kickerColor, out Transform root)
        {
            pos = Ground(pos);
            root = new GameObject("Story Door - " + title).transform;
            root.SetPositionAndRotation(pos, Quaternion.LookRotation(facing, Vector3.up));
            var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = "Post";
            post.transform.SetParent(root, false);
            post.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            post.transform.localScale = new Vector3(0.6f, 2.3f, 0.3f);
            post.GetComponent<MeshRenderer>().sharedMaterial = CineKit.Lit(new Color(0.08f, 0.09f, 0.1f), 0.7f, 0.6f);
            CineKit.Box(root, new Vector3(0f, 1.55f, 0.16f), new Vector3(0.5f, 0.7f, 0.02f), CineKit.Glow(color * 0.3f, 1.4f), shadows: false);
            // Long words get a smaller size instead of breaking mid-word ("RESTRICTE / D WING"); the font sizes in whole cm.
            int longest = 1;
            foreach (var w in (title ?? "").Split(' ')) longest = Mathf.Max(longest, w.Length);
            float th = Mathf.Max(0.03f, Mathf.Floor(Mathf.Min(0.07f, 0.48f / (longest * 0.78f)) * 100f) / 100f);
            CineKit.Text3D(root, new Vector3(0f, 1.66f, 0.18f), Vector3.back, title ?? "", th, color, DeviceFonts.Display, 0.48f, TextAnchor.MiddleCenter, 2);
            CineKit.Text3D(root, new Vector3(0f, 1.5f, 0.18f), Vector3.back, (sub ?? "").ToUpperInvariant(), 0.035f, Color.white, DeviceFonts.Display, 0.48f);
            CineKit.Text3D(root, new Vector3(0f, 1.32f, 0.18f), Vector3.back, kicker, 0.03f, kickerColor, DeviceFonts.Display, 0.48f);
            CineKit.Box(root, new Vector3(0f, 2.33f, 0f), new Vector3(0.62f, 0.05f, 0.32f), CineKit.Glow(color, 5f), shadows: false);
            CineKit.Box(root, new Vector3(0f, 18f, 0f), new Vector3(0.12f, 31f, 0.12f), CineKit.Holo(color, 1.2f), shadows: false);   // the beacon
            CineKit.Point(root, new Vector3(0f, 2.2f, 0.8f), color, 2.5f, 6f);
            var go = new GameObject("Use");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, 1.2f, 0.25f);
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(1.1f, 2.2f, 0.7f);
            col.isTrigger = true;
            return go.AddComponent<StoryProp>();
        }

        string DoorPrompt(MissionDef m)
        {
            if (StoryState.Borrowed) return "Go in with " + (StoryMissions.HostName ?? "your crewmate") + ": " + m.title;
            if (!StoryMissions.LevelOk(m)) return Cap(m.doorTitle) + " (level " + m.level + " needed)";
            return m.door switch
            {
                DoorKind.Bar => "Go down to the Rusty Halo",
                DoorKind.Hospital => "Enter the " + Cap(m.doorTitle).ToLowerInvariant(),
                DoorKind.Hotel when m.arena == ArenaKind.Roof => "Take the stairs to the roof",
                DoorKind.Hotel when m.arena == ArenaKind.Penthouse => "Take the penthouse elevator",
                DoorKind.Hotel => "Go into the hotel lobby",
                _ => "Go in: " + m.title,
            };
        }

        void TryEnter(MissionDef m)
        {
            if (StoryGigs.InGig || door == null) return;
            // A door left over from a mission that's over (or not yet yours) does nothing.
            if (m != StoryMissions.Mission || !StoryMissions.Accepted || !DoorCurrent) { DoorNow(); return; }
            // Co-op: a crewmate is already in there on this same mission: go in with them (it counts for you too, and
            // like at a CREW beacon your level doesn't matter: they're the ones running it).
            if (StoryMissions.JoinCrewAt != null)
            {
                try { if (StoryMissions.JoinCrewAt(door.transform.position, m.id)) return; }
                catch (Exception e) { Debug.LogException(e); }
            }
            if (StoryState.Borrowed)
            {
                // A friend's story: lead it in only with them right here (they follow you in, so it moves their story
                // on), and their ending is theirs to start. Their level got them this mission: yours doesn't matter.
                string why = null;
                try { why = StoryMissions.CrewLeadCheck?.Invoke(door.transform.position, m.finale); }
                catch (Exception e) { Debug.LogException(e); }
                if (why != null)
                {
                    HUDMessages.Show(why, HUDTheme.Warn);
                    DeviceSounds.Deny();
                    return;
                }
            }
            else if (!StoryMissions.LevelOk(m))
            {
                HUDMessages.Show("You're not ready for this one: reach level " + m.level + " first.", HUDTheme.Warn);
                DeviceSounds.Deny();
                return;
            }
            Enter(m, door.transform, false);
        }

        /// <summary>Where the bar's street door goes: a sidewalk in the Slums, near the middle of the district.</summary>
        static bool BarSpot(out Vector3 pos, out Vector3 facing)
        {
            pos = Vector3.zero;
            facing = Vector3.forward;
            var points = CityZones.SidewalkPoints(ZoneId.Slums);
            if (points.Count == 0) return false;
            var mid = CityZones.LabelPoint(ZoneId.Slums);
            float best = float.MaxValue;
            foreach (var p in points)
            {
                float d = (p - mid).sqrMagnitude;
                if (d < best) { best = d; pos = p; }
            }
            var block = CityZones.BlockCenter(CityZones.BlockAt(pos));
            facing = Flat(pos - block);
            return true;
        }

        /// <summary>The Rusty Halo's way in: stairs down to a door under the street, a neon halo over it.</summary>
        StoryProp BuildBar(Vector3 pos, Vector3 facing, MissionDef m)
        {
            pos = Ground(pos);
            var orange = new Color(1f, 0.5f, 0.15f);
            var root = new GameObject("Story Door - Rusty Halo").transform;
            root.SetPositionAndRotation(pos, Quaternion.LookRotation(facing, Vector3.up));
            var frame = CineKit.Lit(new Color(0.1f, 0.08f, 0.07f), 0.4f, 0.4f);
            foreach (var x in new[] { -1.05f, 1.05f })
            {
                var postGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                postGo.transform.SetParent(root, false);
                postGo.transform.localPosition = new Vector3(x, 1.3f, 0f);
                postGo.transform.localScale = new Vector3(0.18f, 2.6f, 1.4f);
                postGo.GetComponent<MeshRenderer>().sharedMaterial = frame;
            }
            CineKit.Box(root, new Vector3(0f, 2.68f, 0f), new Vector3(2.3f, 0.16f, 1.5f), frame);
            CineKit.Box(root, new Vector3(0f, 1.15f, -0.55f), new Vector3(1.92f, 2.3f, 0.08f), CineKit.Lit(new Color(0.04f, 0.03f, 0.03f), 0.2f, 0.3f));
            CineKit.Text3D(root, new Vector3(0f, 3.15f, 0.1f), Vector3.back, "THE RUSTY HALO", 0.34f, orange, DeviceFonts.Heavy, 3.4f);
            var halo = new GameObject("Halo").transform;
            halo.SetParent(root, false);
            halo.localPosition = new Vector3(0f, 3.95f, 0.1f);
            halo.localRotation = Quaternion.Euler(-22f, 0f, 0f);
            var neon = CineKit.Glow(orange, 4f);
            const int segs = 28;
            for (int k = 0; k < segs; k++)
            {
                float a = k * Mathf.PI * 2f / segs;
                var rp = new Vector3(Mathf.Cos(a) * 0.75f, 0f, Mathf.Sin(a) * 0.75f);
                var seg = CineKit.Box(halo, rp, new Vector3(0.19f, 0.05f, 0.05f), neon, shadows: false);
                seg.transform.localRotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg + 90f, 0f);
            }
            CineKit.Box(root, new Vector3(0f, 18f, 0f), new Vector3(0.12f, 30f, 0.12f), CineKit.Holo(orange, 1.2f), shadows: false);
            CineKit.Point(root, new Vector3(0f, 2.4f, 1.2f), orange, 3f, 7f);
            CineKit.Text3D(root, new Vector3(0f, 1.9f, -0.5f), Vector3.back, "BAR  //  DOWNSTAIRS", 0.1f, new Color(1f, 0.85f, 0.6f), DeviceFonts.Display, 1.8f);
            var go = new GameObject("Use");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, 1.2f, -0.2f);
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(1.9f, 2.3f, 1f);
            col.isTrigger = true;
            var p = go.AddComponent<StoryProp>();
            p.prompt = () => DoorPrompt(m);
            p.use = () => TryEnter(m);
            var marker = MinimapMarker.Add(root.gameObject, MinimapIcon.Diamond, MissionWaypoint.Red, "!", "Mission: The Rusty Halo", true, 26f, 95);
            marker.category = MapCategory.Quest;
            return p;
        }

        // ================================================================== going in and out

        /// <summary>Into a gig's arena (<see cref="StoryGigs"/>): the same runner, its own rewards.</summary>
        internal bool EnterGig(MissionDef m, Transform doorT)
        {
            if (arena != null || _moving || doorT == null) return false;
            Enter(m, doorT, true);
            return true;
        }

        internal bool InGig => arena != null && _gig;

        void Enter(MissionDef m, Transform doorT, bool gig)
        {
            if (arena != null || _moving || doorT == null) return;
            var pc = LocalPlayer.Controller;
            if (pc == null) return;
            var driver = pc.GetComponent<CityPlayerDriver>();
            if (driver != null && driver.InVehicle) return;
            var d = doorT.parent != null ? doorT.parent : doorT;
            var outside = WayOut(d, pc.gameObject);
            var outRot = Quaternion.LookRotation(Flat(d.forward), Vector3.up);
            Facility f = m.door == DoorKind.Hospital ? Hospital() : m.door == DoorKind.Hotel ? Hotel() : null;
            _moving = true;
            ScreenFade.Run(0.6f, 0.4f, 0.9f, () =>
            {
                try
                {
                    var above = f != null ? f.door : d.position;
                    var outward = f != null ? f.outward : d.forward;
                    arena = StoryArenas.Build(m, above, outward, outside, outRot, f?.name);
                    if (arena == null) return;
                    _m = m;
                    _gig = gig;
                    _follower = false;
                    _sameStory = false;
                    _crewDone = false;
                    _crewEndPending = null;
                    _sentAny = false;
                    _token = NewToken();
                    _spec = new CrewMissionSpec
                    {
                        token = _token, gig = gig, missionId = gig ? "" : m.id, zone = (int)m.zone, seed = m.gigSeed, level = m.level,
                        above = above, outward = outward, exit = outside, exitRot = outRot, facility = f?.name ?? "",
                        doorPos = d.position, doorForward = Flat(d.forward), title = m.title, color = m.color,
                    };
                    BountyHunters.LocalSpace = _token;
                    LocalPlayer.Controller.Teleport(arena.spawn, arena.spawnRot);
                    _prevDeath = PlayerHealth.DeathHandler;
                    PlayerHealth.DeathHandler = OnDeath;
                    Downed.ArenaGiveUp = GiveUp;
                    _finale = false;
                    _allDone = false;
                    _step = 0;
                    _stepStarted = false;
                    WireArena();
                    Debug.Log("[Story] Entered mission " + m.number + " (" + m.id + ", arena " + arena.id + ")");
                    if (arena.interior) HideRain(true);
                    if (m.onEnter != null) StoryMissions.Say(m.onEnter, m.Kicker, m.color);
                    StoryMissions.RaiseOpened(_spec);   // co-op: the crew can follow us in
                }
                catch (Exception e) { Debug.LogException(e); }
            }, m.caption ?? m.title.ToUpperInvariant(), () => _moving = false);
        }

        static int NewToken()
        {
            lock (TokenRng)
            {
                int t;
                do t = TokenRng.Next(1, int.MaxValue); while (t == 0);
                return t;
            }
        }

        // ================================================================== co-op: a crewmate's mission

        /// <summary>Could the local hunter go into a crewmate's arena right now (and if not, why)?</summary>
        internal bool CanJoin(out string why)
        {
            why = null;
            if (arena != null || _moving) { why = "You're already in a mission."; return false; }
            var pc = LocalPlayer.Controller;
            var hp = LocalPlayer.Health;
            if (pc == null || hp == null) { why = "Not in the city."; return false; }
            if (!hp.IsAlive || Downed.IsDown) { why = "You're down."; return false; }
            var driver = pc.GetComponent<CityPlayerDriver>();
            if (driver != null && driver.InVehicle) { why = "Get out of the car first."; return false; }
            if (Tutorial.Running || IntroCinematic.Playing || StoryFinale.Choosing || ScreenFade.Busy || MemoryChooser.IsOpen) { why = "Not right now."; return false; }
            return true;
        }

        /// <summary>Into a crewmate's mission: the same arena, built here, with copies of their enemies in it.</summary>
        internal bool JoinCrew(CrewMissionSpec spec, CrewMissionStatus? status)
        {
            if (spec == null || spec.token == 0) return false;
            if (!CanJoin(out var why))
            {
                if (why != null) HUDMessages.Show("Can't join the crew's mission: " + why, HUDTheme.Warn);
                return false;
            }
            MissionDef m;
            if (spec.gig) m = StoryGigs.Make((ZoneId)spec.zone, spec.seed, spec.level);
            else
            {
                int i = StoryMissionList.IndexOf(spec.missionId);
                m = i >= 0 ? StoryMissionList.Get(i) : null;
            }
            if (m == null) { Debug.LogWarning("[Story] Crew mission " + spec.missionId + " isn't in this build."); return false; }
            _moving = true;
            ScreenFade.Run(0.6f, 0.4f, 0.9f, () =>
            {
                try
                {
                    arena = StoryArenas.Build(m, spec.above, spec.outward, spec.exit, spec.exitRot, string.IsNullOrEmpty(spec.facility) ? null : spec.facility);
                    if (arena == null) return;
                    _m = m;
                    _gig = spec.gig;
                    _follower = true;
                    _spec = spec;
                    _token = spec.token;
                    int index = spec.gig ? -1 : StoryMissionList.IndexOf(m.id);
                    // Your own next story mission (not the finale: that choice is yours to make in your own game).
                    _sameStory = !spec.gig && !m.finale && index >= 0 && index == StoryMissions.Index && StoryState.TutorialDone;
                    _crewDone = false;
                    _crewEndPending = null;
                    _builtStep = -1;
                    _crew = new CrewMissionStatus { token = spec.token, objective = "" };
                    _finale = false;
                    _allDone = false;
                    _step = 0;
                    _stepStarted = false;
                    BountyHunters.LocalSpace = _token;
                    // Beside the door, not on top of whoever came in first.
                    var side = arena.spawnRot * Vector3.right * (TokenRng.Next(2) == 0 ? -1.3f : 1.3f);
                    LocalPlayer.Controller.Teleport(arena.spawn + side, arena.spawnRot);
                    _prevDeath = PlayerHealth.DeathHandler;
                    PlayerHealth.DeathHandler = OnDeath;
                    Downed.ArenaGiveUp = GiveUp;
                    WireArena();
                    Debug.Log("[Story] Joined " + spec.ownerName + "'s " + (spec.gig ? "gig" : "mission " + m.number) + " (" + m.id + ", arena " + arena.id + ")" + (_sameStory ? " (counts for us)" : ""));
                    if (arena.interior) HideRain(true);
                    if (m.onEnter != null) StoryMissions.Say(m.onEnter, Kicker, m.color);
                    HUDMessages.Show(_sameStory ? "Crew mission: it's your mission too, it counts for you." : "Crew " + (spec.gig ? "gig" : "mission") + ": " + m.title + ". Everyone inside gets paid.", m.color);
                    if (status.HasValue) ApplyCrew(status.Value, true);
                }
                catch (Exception e) { Debug.LogException(e); }
            }, "CREW  //  " + (m.caption ?? m.title.ToUpperInvariant()), () => _moving = false);
            return true;
        }

        /// <summary>Follower: the owner's latest progress (<paramref name="catchingUp"/>: the first news after joining, no replayed lines).</summary>
        internal void ApplyCrew(CrewMissionStatus s, bool catchingUp)
        {
            if (!_follower || arena == null || _m == null || s.token != _token) return;
            var prev = _crew;
            _crew = s;
            // Steps the owner finished since the last news.
            for (int i = Mathf.Max(0, prev.step); i < Mathf.Min(s.step, _m.steps.Count); i++)
            {
                var done = _m.steps[i];
                if (_sameStory && done.chips != null) foreach (var c in done.chips) StoryMissions.GiveChip(c);
                if (!catchingUp && done.onDone != null && done.onDone.Length > 0) StoryMissions.Say(done.onDone, Kicker, _m.color);
                if (done.kind == StepKind.Use && arena.reveal != null && _m.arena == ArenaKind.Penthouse) arena.reveal.SetActive(true);
            }
            if (s.step != _step || s.stepStarted != _stepStarted)
            {
                _step = s.step;
                _stepStarted = s.stepStarted;
                if (_stepStarted && _builtStep != _step)
                {
                    _builtStep = _step;
                    var st = Step;
                    if (st != null)
                    {
                        if (!catchingUp && st.onStart != null && st.onStart.Length > 0) StoryMissions.Say(st.onStart, Kicker, _m.color);
                        if (st.kind == StepKind.Use) _useProp = UseProp(st);
                        else if (st.kind == StepKind.Multi) BuildMulti(st);
                        else if (st.kind == StepKind.Wave && !catchingUp) HUDMessages.Show("More of them are coming in.", HUDTheme.Hot);
                    }
                }
            }
            // The props the crew has used.
            for (int i = 0; i < _props.Count && i < 31; i++)
            {
                var p = _props[i];
                if (p == null || (s.used & (1 << i)) == 0 || _used.Contains(p)) continue;
                _used.Add(p);
                StoryProps.MarkUsed(p);
            }
            if (s.allDone && !_crewDone)
            {
                _crewDone = true;
                _allDone = true;
                DeviceSounds.Success();
                HUDMessages.Show("Crew objectives complete. Head for the exit" + (_sameStory ? ": this mission counts for you." : " to get paid."), _m.color);
            }
            if (s.finale && !prev.finale)
                HUDMessages.Show("She stops fighting. It's " + (string.IsNullOrEmpty(_spec?.ownerName) ? "your crewmate" : _spec.ownerName) + "'s choice now.", new Color(1f, 0.55f, 0.8f));
        }

        /// <summary>Follower: the owner closed the arena (finished or left): out we come, paid if the job was done.</summary>
        internal void CrewEnded(int token, bool complete)
        {
            if (!_follower || arena == null || token != _token) return;
            if (_moving) { _crewEndPending = complete; return; }
            HUDMessages.Show(complete || _crewDone ? "The crew's job is done: back to the street." : (string.IsNullOrEmpty(_spec?.ownerName) ? "Your crewmate" : _spec.ownerName) + " left the mission: back to the street.", HUDTheme.Accent);
            ExitArena(complete || _crewDone);
        }

        /// <summary>Owner: a crewmate used one of the mission's props in their copy of the arena.</summary>
        internal void CrewUse(int token, int step, int prop)
        {
            if (_follower || arena == null || token != _token || step != _step || !_stepStarted || _allDone) return;
            var s = Step;
            if (s == null) return;
            if (s.kind == StepKind.Use) _useProp?.Interact();
            else if (s.kind == StepKind.Multi && prop >= 0 && prop < _props.Count) _props[prop]?.Interact();
        }

        /// <summary>Owner: how far the mission has got (what the crew is told).</summary>
        internal CrewMissionStatus OwnStatusNow()
        {
            int used = 0;
            for (int i = 0; i < _props.Count && i < 31; i++) if (_props[i] != null && _used.Contains(_props[i])) used |= 1 << i;
            return new CrewMissionStatus
            {
                token = _token, step = _step, stepStarted = _stepStarted, allDone = _allDone, finale = _finale, used = used,
                objective = ArenaObjective(),
            };
        }

        /// <summary>Owner: tell the crew when the mission moves on.</summary>
        void SendCrewStatus()
        {
            if (_follower || _token == 0) return;
            var s = OwnStatusNow();
            if (_sentAny && s.SameAs(_sent)) return;
            _sent = s;
            _sentAny = true;
            StoryMissions.RaiseProgress(s);
        }

        /// <summary>Hunters in this arena, us included (1 outside co-op).</summary>
        int CrewHere() => StoryMissions.Crew(_token);

        /// <summary>A crew makes the rooms busier: about a third more of them for every extra hunter.</summary>
        static int CrewScaled(int count, int crew) => count + Mathf.RoundToInt(count * 0.35f * (Mathf.Max(1, crew) - 1));

        /// <summary>Crewmates who came in after the fight started (the ones who followed us through the door land a beat
        /// after us): reinforcements for them, so the room is as busy as if they'd been here from the start.</summary>
        void TopUpForCrew(MissionStep s)
        {
            int crew = CrewHere();
            if (crew <= _stepCrew) return;   // (someone leaving and coming back doesn't call in more)
            int extra = CrewScaled(s.count, crew) - CrewScaled(s.count, _stepCrew);
            _stepCrew = crew;
            if (extra <= 0 || AliveCount() == 0) return;   // already cleared: don't start it over
            SpawnGroup(s.faction, extra, arena.waveSpots.Count > 0 ? arena.waveSpots : arena.enemySpots, true);
        }

        /// <summary>Down in an arena with nobody left to pick us up (or we gave up waiting): pulled out to the street.</summary>
        void GiveUp()
        {
            if (arena == null) return;
            HUDMessages.Show(_follower ? "You were dragged out of the crew's mission. They carry on without you." : "Mission failed: you were dragged back out. Try again when you're ready.", HUDTheme.Hot);
            StartCoroutine(PullOut());
        }

        /// <summary>Follower: the enemies of this arena in our game (copies of the owner's).</summary>
        List<BountyTarget> Copies()
        {
            if (Time.time < _nextCopyScan) return _copies;
            _nextCopyScan = Time.time + 0.5f;
            _copies.Clear();
            foreach (var t in FindObjectsByType<BountyTarget>())
                if (t != null && t.IsRemote && t.Space == _token && t.Space != 0) _copies.Add(t);
            return _copies;
        }

        void WireArena()
        {
            if (arena.exitDoor != null)
            {
                arena.exitDoor.prompt = () => _follower ? (_crewDone ? "Leave (job done)" : "Leave the crew (you won't get paid)")
                                                        : _allDone ? "Leave" : "Leave (the mission isn't done)";
                arena.exitDoor.use = () => ExitArena(_follower ? _crewDone : _allDone);
                arena.exitDoor.available = () => !_finale && !(_follower && _crew.finale);
            }
            // A ready-made objective (the hospital terminal, Rook's safe, the component case) is the mission's Use prop.
            if (arena.loot != null)
            {
                arena.loot.available = () => false;
                arena.loot.prompt = () => "";
            }
        }

        /// <summary>Back out to the street. <paramref name="complete"/>: the mission is done (rewards, next mission).</summary>
        internal void ExitArena(bool complete, Action then = null, float healthFraction = -1f)
        {
            if (arena == null || _moving) return;
            _moving = true;
            var a = arena;
            var m = _m;
            bool gig = _gig, follower = _follower, same = _sameStory;
            // Co-op: the crew in here with us comes out too (paid if the job is done).
            if (!follower) StoryMissions.RaiseClosed(_token, complete);
            ScreenFade.Run(0.6f, 0.3f, 0.9f, () =>
            {
                try
                {
                    var hp = LocalPlayer.Health;
                    if (hp != null && !hp.IsAlive) hp.ReviveAt(a.exit, a.exitRot, hp.Max * Mathf.Clamp(healthFraction, 0.2f, 1f));
                    else LocalPlayer.Controller?.Teleport(a.exit, a.exitRot);
                    DropArenaLines(complete);
                    TearDown();
                    if (complete && m != null)
                    {
                        if (follower) CrewReward(m, gig, same);
                        else if (gig) StoryGigs.Completed(m);
                        else Complete(m);
                    }
                    then?.Invoke();
                }
                catch (Exception e) { Debug.LogException(e); }
            }, null, () => _moving = false);
        }

        /// <summary>Follower: the crewmate's mission we fought through is done.</summary>
        void CrewReward(MissionDef m, bool gig, bool sameStory)
        {
            if (gig) { StoryGigs.CrewCompleted(m); return; }
            // Our own next mission (or, in a friend's world, theirs, which we're playing): the full rewards. Complete
            // moves the story on only if it's still the one we're on (the host's news may have moved it already).
            if (sameStory) { Complete(m); return; }
            long xp = m.Xp;
            if (xp > 0) Progression.PlayerProgress.AddXp(xp, "Crew: " + m.title);
            if (m.cash > 0)
            {
                var acct = NetAccounts.Current;
                if (acct != null) { Bank.Deposit(acct, m.cash, "Crew job // " + m.title); HscDebt.WorkPaid(acct, m.cash, DebtSource.Mission, "Crew mission: " + m.title); }   // the work pays the HSC debt too
            }
            HUDFeed.Post("CREW MISSION COMPLETE", m.title + "  //  +" + xp.ToString("N0") + " XP" + (m.cash > 0 ? "  //  $" + m.cash.ToString("N0") : ""), new Color(1f, 0.38f, 0.5f));
            if (GameMenu.GameFlow.InGame) GameMenu.GameFlow.Save(false);
        }

        /// <summary>Removes the arena and everything in it, and gives back rain and the normal death handling.</summary>
        internal void TearDown()
        {
            foreach (var e in _enemies) if (e != null) Destroy(e.gameObject);
            _enemies.Clear();
            if (_boss != null) Destroy(_boss.gameObject);
            _boss = null;
            _props.Clear();
            _used.Clear();
            _useProp = null;
            BountyHUD.Featured = null;
            if (arena != null && arena.root != null) Destroy(arena.root.gameObject);
            arena = null;
            _m = null;
            _gig = false;
            HideRain(false);
            if (PlayerHealth.DeathHandler == (Func<PlayerHealth, bool>)OnDeath) PlayerHealth.DeathHandler = _prevDeath;
            _prevDeath = null;
            _finale = false;
            FinaleGuardAbility.Yielded -= OnYield;
            // Back on the streets (co-op: crewmates' copies of the arena's enemies go too).
            if (BountyHunters.LocalSpace == _token) BountyHunters.LocalSpace = 0;
            if (Downed.ArenaGiveUp == (Action)GiveUp) Downed.ArenaGiveUp = null;
            _token = 0;
            _spec = null;
            _follower = false;
            _sameStory = false;
            _crewDone = false;
            _crewEndPending = null;
            _builtStep = -1;
            _crew = default;
            _sentAny = false;
            _copies.Clear();
        }

        void Complete(MissionDef m)
        {
            long xp = m.Xp;
            if (xp > 0) Progression.PlayerProgress.AddXp(xp, "Story: " + m.title);
            if (m.cash > 0)
            {
                var acct = NetAccounts.Current;
                if (acct != null) { Bank.Deposit(acct, m.cash, PayMemo(m)); HscDebt.WorkPaid(acct, m.cash, DebtSource.Mission, "Mission: " + m.title); }   // the work pays the HSC debt too
            }
            if (m.items != null)
                foreach (var key in m.items)
                {
                    var item = GameMenu.SaveSystem.FindItem(key);
                    if (item != null)
                    {
                        StoryMissions.GiveItem(item, 1);
                        HUDFeed.Post("REWARD", item.DisplayName, m.color);
                    }
                    else Debug.LogWarning("[Story] Reward item " + key + " is missing.");
                }
            HUDFeed.Post("MISSION COMPLETE", m.title + "  //  +" + xp.ToString("N0") + " XP" + (m.cash > 0 ? "  //  $" + m.cash.ToString("N0") : ""), new Color(1f, 0.38f, 0.5f));
            if (m.onComplete != null) StoryMissions.Say(m.onComplete, m.Kicker, m.color);
            // The story moves on: not in a friend's world (their game moves their story on and tells ours), and not if
            // this mission isn't the one we're on any more (a crew mission still running when we left their world).
            if (!StoryState.Borrowed && m == StoryMissions.Mission)
            {
                StoryMissions.SetMission(m.number, false);   // number is 1-based: the next index
                var next = StoryMissions.Mission;
                if (next != null && !StoryMissions.LevelOk(next))
                    HUDMessages.Show("Next mission at level " + next.level + ". Hunt bounties or take HSC gigs to get there.", HUDTheme.Accent);
            }
            if (GameMenu.GameFlow.InGame) GameMenu.GameFlow.Save(false);
        }

        static string PayMemo(MissionDef m) => m.giver switch
        {
            Giver.Collector => "HSC // contract: " + m.title,
            Giver.Kalisky => "HSC Medical // services: " + m.title,
            Giver.Reyes => "Helix PD // bounty: " + m.title,
            Giver.Juno => "Juno // the block chipped in",
            Giver.Unknown => "Untraceable transfer",
            _ => "Found: " + m.title,
        };

        /// <summary>Going down in a mission: you're pulled out to the door, the mission resets.</summary>
        bool OnDeath(PlayerHealth hp)
        {
            if (hp == null || hp.gameObject != CityPlayerSpawner.Player || arena == null)
                return _prevDeath != null && _prevDeath(hp);
            if (_finale) return true;
            // Co-op: someone in here can still get you back up (no EMTs this high up: GiveUp pulls you out instead).
            if (CrewHere() > 1 && Downed.HandleDeath(hp)) return true;
            GiveUp();
            return true;
        }

        IEnumerator PullOut()
        {
            float wait = 0f;
            while (_moving && wait < 5f) { wait += Time.unscaledDeltaTime; yield return null; }
            _moving = false;
            yield return new WaitForSeconds(0.8f);
            ExitArena(false, null, 0.35f);
        }

        void HideRain(bool hide)
        {
            if (hide)
            {
                // A copy: switching rain off takes it out of CityRain.All.
                foreach (var r in new List<CityRain>(CityRain.All))
                    if (r != null && r.gameObject.activeSelf) { r.gameObject.SetActive(false); _hiddenRain.Add(r.gameObject); }
            }
            else
            {
                foreach (var g in _hiddenRain) if (g != null) g.SetActive(true);
                _hiddenRain.Clear();
            }
        }

        // ================================================================== inside: the steps

        MissionStep Step => _m != null && _step < _m.steps.Count ? _m.steps[_step] : null;

        void TickArena()
        {
            var pl = CityPlayerSpawner.Player;
            if (pl != null && !_moving && pl.transform.position.y < arena.floorY - 12f)
                LocalPlayer.Controller?.Teleport(arena.spawn, arena.spawnRot);   // fell off somehow
            if (arena.interior && Time.frameCount % 15 == 0) HideRain(true);
            if (_follower)
            {
                // A crewmate's game runs this one: we follow their news (ApplyCrew) and fight their enemies' copies.
                if (!_moving && _crewEndPending.HasValue) { bool c = _crewEndPending.Value; _crewEndPending = null; CrewEnded(_token, c); }
                return;
            }
            SendCrewStatus();
            if (_moving || _allDone || _finale) return;
            var s = Step;
            if (s == null) { FinishMission(); return; }
            if (!_stepStarted) { StartStep(s); return; }
            switch (s.kind)
            {
                case StepKind.Kill:
                case StepKind.Wave:
                    TopUpForCrew(s);
                    if (AliveCount() == 0) StepDone(s);
                    break;
                case StepKind.Boss:
                    TickBoss(s);
                    break;
                case StepKind.Survive:
                    TickSurvive(s);
                    break;
                case StepKind.Use:
                case StepKind.Multi:
                    break;   // the props move it on
            }
        }

        void StartStep(MissionStep s)
        {
            _stepStarted = true;
            _stepBase = DeadCount();
            _stepTotal = 0;
            _stepCrew = CrewHere();
            // The room is counted for one hunter: a crew's extra enemies and toughness come on top, as with a bounty.
            _room = s.kind == StepKind.Survive ? 4 + Mathf.Min(3, _m.level / 10) : Mathf.Max(0, s.count);
            if (s.onStart != null && s.onStart.Length > 0) StoryMissions.Say(s.onStart, _m.Kicker, _m.color);
            switch (s.kind)
            {
                case StepKind.Kill:
                    SpawnGroup(s.faction, CrewScaled(s.count, _stepCrew), arena.enemySpots.Count > 0 ? arena.enemySpots : arena.waveSpots, false);
                    break;
                case StepKind.Wave:
                    SpawnGroup(s.faction, CrewScaled(s.count, _stepCrew), arena.waveSpots.Count > 0 ? arena.waveSpots : arena.enemySpots, true);
                    HUDMessages.Show("More of them are coming in.", HUDTheme.Hot);
                    break;
                case StepKind.Boss:
                {
                    var def = StoryEnemies.Boss(s.boss, _m.level);
                    var at = arena.bossSpot != Vector3.zero ? arena.bossSpot : (arena.enemySpots.Count > 0 ? arena.enemySpots[0] : arena.spawn + arena.spawnRot * Vector3.forward * 8f);
                    at = StoryArenas.FreeSpot(arena, at, 0.7f);   // (not inside a prop put down since)
                    _boss = BountyTarget.Create(def, at, Quaternion.LookRotation(Flat(arena.spawn - at), Vector3.up), _token, CrewHere);
                    _bossYielded = false;
                    BountyHUD.Featured = _boss;
                    _nextHolo = Time.time + 6f;
                    if (_m.finale || s.yieldMessage != null)
                    {
                        FinaleGuardAbility.Yielded -= OnYield;
                        FinaleGuardAbility.Yielded += OnYield;
                    }
                    if (!_m.finale) HUDMessages.Show(def.subjectName + (string.IsNullOrEmpty(def.alias) ? "" : ", " + def.alias + "."), HUDTheme.Hot);
                    break;
                }
                case StepKind.Use:
                    _useProp = UseProp(s);
                    break;
                case StepKind.Multi:
                    BuildMulti(s);
                    break;
                case StepKind.Survive:
                    _surviveEnd = Time.time + s.seconds;
                    _nextWave = Time.time + 1.5f;
                    break;
            }
        }

        void StepDone(MissionStep s)
        {
            if (s.chips != null) foreach (var c in s.chips) StoryMissions.GiveChip(c);
            if (s.onDone != null && s.onDone.Length > 0) StoryMissions.Say(s.onDone, _m.Kicker, _m.color);
            if (s.kind == StepKind.Boss) BountyHUD.Featured = null;
            _step++;
            _stepStarted = false;
            if (Step == null) FinishMission();
        }

        void FinishMission()
        {
            if (_allDone) return;
            _allDone = true;
            DeviceSounds.Success();
            HUDMessages.Show("Mission objectives complete. Head for the exit.", _m != null ? _m.color : HUDTheme.Accent);
        }

        // ------------------------------------------------------------------ enemies

        void SpawnGroup(Faction f, int count, List<Vector3> spots, bool wave)
        {
            if (spots == null || spots.Count == 0) spots = new List<Vector3> { arena.spawn + arena.spawnRot * Vector3.forward * 8f };
            for (int i = 0; i < count; i++)
            {
                var at = spots[i % spots.Count];
                int ring = i / spots.Count;
                if (ring > 0)
                {
                    float a = (i * 137.5f) * Mathf.Deg2Rad;
                    at += new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (0.9f + 0.5f * ring);
                }
                Spawn(StoryEnemies.Grunt(f, _m.level, _enemies.Count + i, _room), at);
            }
            _stepTotal += count;
            if (wave && spots.Count > 0) BountyFX.Sound(BountyFX.Thud, spots[0], 1f, 2.2f);
        }

        BountyTarget Spawn(BountyDefinition def, Vector3 at)
        {
            // Never inside a wall, a car or a crate (the extra ones in a ring round a spot could be).
            at = StoryArenas.FreeSpot(arena, at, 0.45f);
            var face = Flat((arena != null ? arena.spawn : at) - at);
            var t = BountyTarget.Create(def, at, Quaternion.LookRotation(face, Vector3.up), _token, CrewHere);
            _enemies.Add(t);
            return t;
        }

        int AliveCount()
        {
            int n = 0;
            foreach (var e in _enemies) if (e != null && e.IsAlive) n++;
            return n;
        }

        int DeadCount()
        {
            int n = 0;
            foreach (var e in _enemies) if (e != null && !e.IsAlive) n++;
            return n;
        }

        void TickBoss(MissionStep s)
        {
            if (_boss == null) { StepDone(s); return; }
            if (_boss.IsAlive && !FinaleGuardAbility.HasYielded(_boss))
            {
                // Ronin projects hard-light copies of himself.
                if (s.boss == "ronin" && Time.time >= _nextHolo)
                {
                    _nextHolo = Time.time + 11f;
                    if (CountFaction("storyhologram") < 3)
                        for (int i = 0; i < 2; i++)
                        {
                            var at = _boss.transform.position + Quaternion.Euler(0f, i * 180f + UnityEngine.Random.Range(-40f, 40f), 0f) * Vector3.right * 2.5f;
                            var def = StoryEnemies.Grunt(Faction.Hologram, _m.level, i);
                            def.maxHealth = HologramHealth();
                            Spawn(def, at);
                            BountyFX.Sound(BountyFX.Thud, at, 0.6f, 2.6f);
                        }
                }
                return;
            }
            if (_m.finale) return;   // the finale takes over (OnYield)
            if (!_bossYielded && FinaleGuardAbility.HasYielded(_boss))
            {
                _bossYielded = true;
                _yieldAt = Time.time;
                _boss.Stun(60f);
                if (!string.IsNullOrEmpty(s.yieldMessage)) HUDMessages.Show(s.yieldMessage, new Color(1f, 0.85f, 0.6f));
                // His people stop too.
                foreach (var e in _enemies) if (e != null && e.IsAlive) e.Stun(60f);
            }
            if (_bossYielded && Time.time < _yieldAt + 2.5f) return;
            // Holograms vanish with their source.
            foreach (var e in _enemies) if (e != null && e.IsAlive && e.Definition != null && e.Definition.bountyId == "storyhologram") Destroy(e.gameObject);
            if (_bossYielded && _boss != null) Destroy(_boss.gameObject);
            _boss = null;
            StepDone(s);
        }

        int CountFaction(string id)
        {
            int n = 0;
            foreach (var e in _enemies) if (e != null && e.IsAlive && e.Definition != null && e.Definition.bountyId == id) n++;
            return n;
        }

        /// <summary>Five hits of whatever gun you're holding.</summary>
        static float HologramHealth()
        {
            float hit = 25f;
            var inv = PlayerInventory.Local;
            var w = inv != null && inv.SelectedStack != null ? inv.SelectedStack.Item as WeaponDefinition : null;
            if (w != null) hit = Mathf.Max(5f, w.damage * Mathf.Max(1, w.pellets) * 0.7f);
            return hit * 5f;
        }

        void TickSurvive(MissionStep s)
        {
            if (Time.time < _surviveEnd)
            {
                if (Time.time >= _nextWave)
                {
                    int alive = AliveCount();
                    int crew = CrewHere() - 1;
                    int cap = 4 + Mathf.Min(3, _m.level / 10) + crew * 2;
                    int n = Mathf.Min(2 + _m.level / 12 + crew, cap - alive);
                    if (n > 0) SpawnGroup(s.faction, n, arena.waveSpots.Count > 0 ? arena.waveSpots : arena.enemySpots, true);
                    _nextWave = Time.time + Mathf.Lerp(11f, 8f, Mathf.InverseLerp(1f, 30f, _m.level));
                }
                return;
            }
            if (AliveCount() == 0) StepDone(s);
        }

        // ------------------------------------------------------------------ props

        StoryProp UseProp(MissionStep s)
        {
            StoryProp p = arena.loot;
            if (p == null)
            {
                // Built at its spot, then settled where it fits (in the room, off the furniture): the same in every crewmate's game.
                p = StoryArenas.PlaceProp(arena, s.prop, StoryArenas.UsePose(arena), out _);
            }
            var step = s;
            p.available = () => Step == step && _stepStarted;
            p.prompt = () => step.prompt;
            p.use = () =>
            {
                if (Step != step) return;
                if (_follower) { RequestUse(0, p, false); return; }   // the owner's game uses its own
                DeviceSounds.Success();
                StoryProps.MarkUsed(p);
                if (arena.reveal != null && _m.arena == ArenaKind.Penthouse) arena.reveal.SetActive(true);
                StepDone(step);
            };
            return p;
        }

        void BuildMulti(MissionStep s)
        {
            _props.Clear();
            _used.Clear();
            int n = Mathf.Max(1, s.count);
            var step = s;
            for (int i = 0; i < n; i++)
            {
                var p = StoryArenas.PlaceProp(arena, s.prop, StoryArenas.MultiPose(arena, i), out _);
                int index = i;
                p.available = () => Step == step && _stepStarted && !_used.Contains(p);
                p.prompt = () => step.prompt + " (" + (_used.Count + 1) + " / " + n + ")";
                p.use = () =>
                {
                    if (Step != step || _used.Contains(p)) return;
                    if (_follower) { RequestUse(index, p, true); return; }   // the owner's game uses its own
                    _used.Add(p);
                    StoryProps.MarkUsed(p);
                    DeviceSounds.Click();
                    if (_used.Count >= n) StepDone(step);
                };
                _props.Add(p);
            }
        }

        /// <summary>Follower: we used a prop in our copy of the arena; the owner's game uses the real one.</summary>
        void RequestUse(int index, StoryProp p, bool markNow)
        {
            StoryMissions.RaiseUse(_token, _step, index);
            DeviceSounds.Click();
            if (markNow && p != null && _used.Add(p)) StoryProps.MarkUsed(p);
        }

        // ------------------------------------------------------------------ tracker inside

        string ArenaObjective()
        {
            if (_m == null) return "";
            if (_follower)
            {
                if (_crewDone) return "Leave: back out the way you came" + (_sameStory ? "" : " (you get paid on the way out)");
                return _crew.finale ? "" : _crew.objective ?? "";
            }
            if (_finale) return "";
            if (_allDone) return "Leave: " + (arena.exitDoor != null ? "back out the way you came" : "the mission is done");
            var s = Step;
            if (s == null) return "";
            switch (s.kind)
            {
                case StepKind.Kill:
                case StepKind.Wave:
                {
                    int dead = Mathf.Clamp(DeadCount() - _stepBase, 0, Mathf.Max(1, _stepTotal));
                    return s.text + " (" + dead + " / " + Mathf.Max(_stepTotal, s.count) + ")";
                }
                case StepKind.Boss:
                    return s.text;
                case StepKind.Use:
                    return s.text;
                case StepKind.Multi:
                    return s.text + " (" + _used.Count + " / " + Mathf.Max(1, s.count) + ")";
                case StepKind.Survive:
                {
                    float left = _surviveEnd - Time.time;
                    if (left > 0f) return s.text + " (" + Mathf.FloorToInt(left / 60f) + ":" + Mathf.FloorToInt(left % 60f).ToString("00") + ")";
                    return "Finish off the rest (" + AliveCount() + " left)";
                }
            }
            return s.text;
        }

        Vector3? ArenaTarget()
        {
            if (arena == null || _m == null) return null;
            if (_allDone && arena.exitDoor != null) return arena.exitDoor.transform.position;
            var s = Step;
            if (s != null && s.kind == StepKind.Use && _useProp != null) return _useProp.transform.position;
            if (s != null && s.kind == StepKind.Multi)
            {
                var pl = LocalPlayer.Position;
                StoryProp best = null;
                float bd = float.MaxValue;
                foreach (var p in _props)
                {
                    if (p == null || _used.Contains(p)) continue;
                    float d = (p.transform.position - pl).sqrMagnitude;
                    if (d < bd) { bd = d; best = p; }
                }
                if (best != null) return best.transform.position;
            }
            if (_follower)
            {
                // The crewmate's enemies, as copies in our game: the boss first, then the nearest one.
                var me = LocalPlayer.Position;
                BountyTarget near = null;
                float nd = float.MaxValue;
                foreach (var c in Copies())
                {
                    if (c == null || !c.IsAlive) continue;
                    if (c.Definition != null && c.Definition.threat >= ThreatLevel.High) return c.transform.position;
                    float d = (c.transform.position - me).sqrMagnitude;
                    if (d < nd) { nd = d; near = c; }
                }
                return near != null ? near.transform.position : (Vector3?)null;
            }
            if (_boss != null && _boss.IsAlive) return _boss.transform.position;
            foreach (var e in _enemies) if (e != null && e.IsAlive) return e.transform.position;
            return null;
        }

        /// <summary>Tests: finish the step in progress.</summary>
        internal bool ForceStep()
        {
            var s = Step;
            if (arena == null || s == null || _allDone || !_stepStarted || _follower) return false;
            switch (s.kind)
            {
                case StepKind.Kill:
                case StepKind.Wave:
                    foreach (var e in _enemies) if (e != null && e.IsAlive) e.TakeDamage(1e7f, e.transform.position, Vector3.forward);
                    return true;
                case StepKind.Survive:
                    _surviveEnd = Time.time;
                    foreach (var e in _enemies) if (e != null && e.IsAlive) e.TakeDamage(1e7f, e.transform.position, Vector3.forward);
                    return true;
                case StepKind.Boss:
                    if (_boss != null && _boss.IsAlive) _boss.TakeDamage(_m.finale || s.yieldMessage != null ? _boss.Health * 0.95f : 1e7f, _boss.transform.position, Vector3.forward);
                    foreach (var e in _enemies) if (e != null && e.IsAlive) e.TakeDamage(1e7f, e.transform.position, Vector3.forward);
                    return true;
                case StepKind.Use:
                    _useProp?.Interact();
                    return true;
                case StepKind.Multi:
                    foreach (var p in new List<StoryProp>(_props)) p?.Interact();
                    return true;
            }
            return false;
        }

        // ================================================================== bosses that yield / the finale

        void OnYield(BountyTarget t)
        {
            if (t == null || t != _boss || _finale) return;
            if (_m == null || !_m.finale) return;   // ordinary yields are handled in TickBoss
            _finale = true;
            FinaleGuardAbility.Yielded -= OnYield;
            StartCoroutine(Finale());
        }

        IEnumerator Finale()
        {
            if (_boss != null) _boss.Stun(60f);
            HUDMessages.Show("She stops fighting.", new Color(1f, 0.55f, 0.8f));
            yield return new WaitForSeconds(1.6f);
            // Let go of the trigger, holster: the film takes over.
            var hp = LocalPlayer.Health;
            if (hp != null && !hp.IsAlive) hp.Revive(hp.Max * 0.5f);
            if (_boss != null) Destroy(_boss.gameObject);
            _boss = null;
            BountyHUD.Featured = null;
            StoryRadio.Stop();
            _lines.Clear();
            StoryFinale.Run(arena != null ? arena.root : null, this);
        }

        /// <summary>The finale is over (<see cref="StoryFinale"/> did the rest): out of the arena without the usual fade.</summary>
        internal void EndFinale(bool backOutside)
        {
            var a = arena;
            if (!_follower && a != null) StoryMissions.RaiseClosed(_token, true);   // co-op: the crew comes out, paid
            if (backOutside && a != null) LocalPlayer.Controller?.Teleport(a.exit, a.exitRot);
            TearDown();
        }

        void OnDestroy()
        {
            FinaleGuardAbility.Yielded -= OnYield;
            if (PlayerHealth.DeathHandler == (Func<PlayerHealth, bool>)OnDeath) PlayerHealth.DeathHandler = _prevDeath;
            HideRain(false);
            // Leaving the game from inside an arena: the next one starts on the streets.
            if (_token != 0 && BountyHunters.LocalSpace == _token) BountyHunters.LocalSpace = 0;
            if (Downed.ArenaGiveUp == (Action)GiveUp) Downed.ArenaGiveUp = null;
        }
    }
}
