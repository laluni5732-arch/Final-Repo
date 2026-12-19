using System;
using System.Collections.Generic;
using UnityEngine;

namespace Story
{
    /// <summary>Where the player is in the story: intro watched, woke up, tutorial progress, misc flags. Saved with the game.</summary>
    [Serializable]
    public class StorySaveData
    {
        /// <summary>0 = a save from before the story existed (JsonUtility fills a missing section with an empty one).</summary>
        public int version;
        public bool introSeen;
        public bool wokeUp;
        public int tutorialStep;
        public bool tutorialDone;
        public List<string> flags = new List<string>();
        /// <summary>Main story mission progress (<see cref="StoryMissions.Stage"/>).</summary>
        public int missionStage;
        /// <summary>How the finale went: "" (not yet), "spared" (the daughter lives, you play as her) or "ended".</summary>
        public string ending = "";
        /// <summary>Memory chips played at least once (ids).</summary>
        public List<string> memories = new List<string>();
        /// <summary>The character played before the finale (the father), when the story moved on to the daughter.</summary>
        public string formerCharacter = "";
        /// <summary>Version 2+: the main story mission you're on (index into <see cref="StoryMissionList.All"/>; = its count when all are done).</summary>
        public int missionIndex;
        /// <summary>Version 2+: that mission's call came in (its door is open).</summary>
        public bool missionActive;
        /// <summary>HSC gigs (repeatable side jobs) completed.</summary>
        public int gigsDone;
    }

    /// <summary>
    /// The story's progress for this game. A new game starts at the intro (<see cref="IntroSeen"/> false); saves carry
    /// it so a game continued mid-tutorial picks the tutorial back up where it was.
    /// </summary>
    public static class StoryState
    {
        public static bool IntroSeen { get; set; }
        public static bool WokeUp { get; set; }
        /// <summary>Index of the current tutorial step (<see cref="Tutorial"/>).</summary>
        public static int TutorialStep { get; set; }
        public static bool TutorialDone { get; set; }
        /// <summary>
        /// Legacy main story progress (<see cref="StoryMissions.Stage"/> as a number), kept in step with
        /// <see cref="MissionIndex"/>: 9 (Epilogue) once every mission is done.
        /// </summary>
        public static int MissionStage { get; set; }
        /// <summary>The main story mission you're on (index into <see cref="StoryMissionList.All"/>).</summary>
        public static int MissionIndex { get; set; }
        /// <summary>The current mission's call came in: its door is open.</summary>
        public static bool MissionActive { get; set; }
        public static int GigsDone { get; set; }
        /// <summary>"" until the finale; then "spared" or "ended".</summary>
        public static string Ending { get; set; } = "";
        /// <summary>The father's character id once you play on as the daughter.</summary>
        public static string FormerCharacter { get; set; } = "";
        public static bool PlaysDaughter => Ending == "spared";

        /// <summary>
        /// Co-op: you're a guest in a friend's world, playing their story (<see cref="StoryMissions.FollowHostStory"/>):
        /// <see cref="MissionIndex"/> / <see cref="MissionActive"/> are theirs. Your own mission progress waits in
        /// <see cref="HomeMissionIndex"/> / <see cref="HomeMissionActive"/>; that's what saves write, and it comes back
        /// when you leave (<see cref="ReturnHome"/>).
        /// </summary>
        public static bool Borrowed { get; private set; }
        public static int HomeMissionIndex { get; private set; }
        public static bool HomeMissionActive { get; private set; }
        static int _homeStage;

        /// <summary>Sets your own mission progress aside (the caller then puts the friend's story in its place).</summary>
        internal static void Borrow()
        {
            if (Borrowed) return;
            Borrowed = true;
            HomeMissionIndex = MissionIndex;
            HomeMissionActive = MissionActive;
            _homeStage = MissionStage;
        }

        /// <summary>Your own mission progress again, as it was before you joined.</summary>
        internal static void ReturnHome()
        {
            if (!Borrowed) return;
            Borrowed = false;
            MissionIndex = HomeMissionIndex;
            MissionActive = HomeMissionActive;
            MissionStage = _homeStage;
        }

        static readonly HashSet<string> Flags = new HashSet<string>();
        static readonly HashSet<string> Memories = new HashSet<string>();

        public static bool HasMemory(string id) => !string.IsNullOrEmpty(id) && Memories.Contains(id);
        public static void AddMemory(string id) { if (!string.IsNullOrEmpty(id)) Memories.Add(id); }
        public static IEnumerable<string> AllMemories => Memories;

        /// <summary>A save was loaded or a new game started.</summary>
        public static event Action Loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            IntroSeen = WokeUp = TutorialDone = false;
            TutorialStep = 0;
            MissionStage = 0;
            MissionIndex = 0;
            MissionActive = false;
            GigsDone = 0;
            Ending = FormerCharacter = "";
            Flags.Clear();
            Memories.Clear();
            Loaded = null;
            Borrowed = false;
            HomeMissionIndex = 0;
            HomeMissionActive = false;
            _homeStage = 0;
        }

        public static bool HasFlag(string flag) => !string.IsNullOrEmpty(flag) && Flags.Contains(flag);

        public static void SetFlag(string flag, bool on = true)
        {
            if (string.IsNullOrEmpty(flag)) return;
            if (on) Flags.Add(flag);
            else Flags.Remove(flag);
        }

        /// <summary>What a save writes. In a friend's world that's your own mission progress, not theirs.</summary>
        public static StorySaveData Capture() => new StorySaveData
        {
            version = 2,
            missionIndex = Borrowed ? HomeMissionIndex : MissionIndex,
            missionActive = Borrowed ? HomeMissionActive : MissionActive,
            gigsDone = GigsDone,
            introSeen = IntroSeen,
            wokeUp = WokeUp,
            tutorialStep = TutorialStep,
            tutorialDone = TutorialDone,
            flags = new List<string>(Flags),
            missionStage = Borrowed ? _homeStage : MissionStage,
            ending = Ending ?? "",
            memories = new List<string>(Memories),
            formerCharacter = FormerCharacter ?? "",
        };

        /// <summary>Restores a save; null starts a new story (intro first). Saves from before the story existed count as done.</summary>
        public static void Load(StorySaveData data, bool newGame = false)
        {
            // A loaded game is your own world (co-op borrows the friend's story again once you're in the city).
            Borrowed = false;
            Flags.Clear();
            Memories.Clear();
            MissionStage = 0;
            MissionIndex = 0;
            MissionActive = false;
            GigsDone = 0;
            Ending = FormerCharacter = "";
            if (data == null || data.version == 0)
            {
                bool fresh = newGame;
                IntroSeen = WokeUp = TutorialDone = !fresh;
                TutorialStep = 0;
            }
            else
            {
                IntroSeen = data.introSeen;
                WokeUp = data.wokeUp;
                TutorialStep = data.tutorialStep;
                TutorialDone = data.tutorialDone;
                if (data.flags != null) foreach (var f in data.flags) if (!string.IsNullOrEmpty(f)) Flags.Add(f);
                MissionStage = Mathf.Max(0, data.missionStage);
                Ending = data.ending ?? "";
                FormerCharacter = data.formerCharacter ?? "";
                if (data.memories != null) foreach (var m in data.memories) if (!string.IsNullOrEmpty(m)) Memories.Add(m);
                GigsDone = Mathf.Max(0, data.gigsDone);
                if (data.version >= 2)
                {
                    MissionIndex = Mathf.Max(0, data.missionIndex);
                    MissionActive = data.missionActive;
                }
                else
                {
                    // A save from the four-mission story: carry on from the matching mission of the forty.
                    StoryMissionList.FromLegacyStage(MissionStage, out int index, out bool active);
                    MissionIndex = index;
                    MissionActive = active;
                }
            }
            Loaded?.Invoke();
        }
    }
}
