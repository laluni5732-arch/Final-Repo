using System;
using System.Collections.Generic;
using Devices;
using Districts;
using UnityEngine;

namespace Story
{
    /// <summary>Who hands a mission out (rings your armband). None: a personal mission (a memory pulls you there).</summary>
    public enum Giver { None, Collector, Kalisky, Reyes, Juno, Unknown }

    /// <summary>The kind of space a mission is played in (see <see cref="StoryArenas"/>).</summary>
    public enum ArenaKind
    {
        Hospital, Bar, Penthouse, Roof,
        Garage, Warehouse, Lab, Office, House, Yard, Den, ServerRoom, Pawn, Pit, Tunnel, Kitchen, Scrapyard, Club, Mansion, Vault, Lobby,
    }

    /// <summary>Where a mission's street door goes.</summary>
    public enum DoorKind { Sidewalk, Hospital, Hotel, Bar }

    /// <summary>What one step of a mission asks of you.</summary>
    public enum StepKind
    {
        /// <summary>Take out <see cref="MissionStep.count"/> enemies (spawned at the arena's enemy spots).</summary>
        Kill,
        /// <summary>A second wave through the doors (spawned at the arena's wave spots).</summary>
        Wave,
        /// <summary>A named boss.</summary>
        Boss,
        /// <summary>Use the arena's one objective prop (a terminal, a safe, a case...).</summary>
        Use,
        /// <summary>Use <see cref="MissionStep.count"/> props spread over the arena (charges, valves, transmitters...).</summary>
        Multi,
        /// <summary>Hold out for <see cref="MissionStep.seconds"/> while waves keep coming; then finish the rest.</summary>
        Survive,
    }

    /// <summary>The look of a prop you use in a mission.</summary>
    public enum PropKind { Terminal, Safe, Case, Crate, Display, Charge, Valve, Freezer, Transmitter, Pylon, Car, Files, Tape, Locker, Body }

    /// <summary>One line said over the armband / in your head during a mission (subtitled and spoken).</summary>
    public struct RadioLine
    {
        public Speaker who;
        /// <summary>Not None: one of the mission contacts speaks (over the armband), instead of <see cref="who"/>.</summary>
        public Giver contact;
        public string text, spoken;
        public RadioLine(Speaker who, string text, string spoken = null) { this.who = who; this.text = text; this.spoken = spoken; contact = Giver.None; }
        public RadioLine(Giver contact, string text, string spoken = null) { who = Speaker.Narrator; this.contact = contact; this.text = text; this.spoken = spoken; }
    }

    public sealed class MissionStep
    {
        public StepKind kind;
        /// <summary>The tracker line ("Take out Pike's runners"); counts / timers are added automatically.</summary>
        public string text;
        public Faction faction;
        public int count;
        public string boss;
        public PropKind prop;
        /// <summary>The E prompt on the prop(s).</summary>
        public string prompt;
        public float seconds;
        /// <summary>Memory chips handed out when this step is done.</summary>
        public string[] chips;
        /// <summary>Said when the step starts / when it's done.</summary>
        public RadioLine[] onStart, onDone;
        /// <summary>A boss that yields (doesn't die): when it does, this is shown.</summary>
        public string yieldMessage;
    }

    /// <summary>One main-story mission: who gives it, where its door is, the arena, the steps, the rewards.</summary>
    public sealed class MissionDef
    {
        public string id;
        /// <summary>1-based number in the story ("MISSION 17 / 40").</summary>
        public int number;
        public string title;
        /// <summary>The doc's code for the mission (S01, S02, H01, B01...), shown in the kicker.</summary>
        public string code;
        public ZoneId zone;
        public int level;
        public Giver giver;
        public CallLine[] call;
        /// <summary>A personal mission (no giver): what goes through your head when it unlocks.</summary>
        public RadioLine[] thought;
        public ArenaKind arena;
        /// <summary>Picks a variant of the arena's look / layout.</summary>
        public int variant;
        public DoorKind door;
        public string doorTitle, doorSub, caption;
        public Color color = new Color(1f, 0.45f, 0.55f);
        /// <summary>Gloomy rooms: lights at this fraction.</summary>
        public float dim = 1f;
        /// <summary>The arena has hazards (shock floors, laser tripwires).</summary>
        public bool hazards;
        /// <summary>An outdoor arena (a yard, a street): the city's rain keeps falling.</summary>
        public bool interiorless;
        /// <summary>A call that names the story hotel (instead of <see cref="call"/>).</summary>
        public Func<string, IEnumerable<CallLine>> callFactory;
        public readonly List<MissionStep> steps = new List<MissionStep>();
        public long cash;
        /// <summary>Item keys (asset names) handed out when it's done.</summary>
        public string[] items;
        /// <summary>XP is a share of the XP the mission's level needs (see <see cref="Xp"/>).</summary>
        public float xpShare = 0.45f;
        public RadioLine[] onEnter, onComplete;
        /// <summary>The finale: the daughter on the roof and the final choice.</summary>
        public bool finale;
        /// <summary>The first mission in a new district plays its chapter film after the call.</summary>
        public string chapter;
        /// <summary>HSC gigs: the seed they were made from (a crewmate's game makes the same gig from it, see <see cref="StoryGigs.Make"/>).</summary>
        public int gigSeed;

        public long Xp => (long)Mathf.Round(xpShare * Progression.PlayerProgress.XpToNext(Mathf.Max(1, level)) / 10f) * 10L;
        public string Kicker => number <= 0 ? "HSC GIG  //  LEVEL " + level : "MISSION " + number + " / " + StoryMissionList.Count + (string.IsNullOrEmpty(code) ? "" : "  //  " + code);
        public string GiverContact => giver switch
        {
            Giver.Collector => StoryContacts.Collector,
            Giver.Kalisky => StoryContacts.Kalisky,
            Giver.Reyes => StoryMissionList.ReyesId,
            Giver.Juno => StoryMissionList.JunoId,
            Giver.Unknown => StoryMissionList.UnknownId,
            _ => null,
        };

        // ------------------------------------------------------------------ building steps (fluent)

        internal MissionDef Kill(Faction f, int n, string text, params RadioLine[] onStart) { steps.Add(new MissionStep { kind = StepKind.Kill, faction = f, count = n, text = text, onStart = onStart }); return this; }
        internal MissionDef Wave(Faction f, int n, string text, params RadioLine[] onStart) { steps.Add(new MissionStep { kind = StepKind.Wave, faction = f, count = n, text = text, onStart = onStart }); return this; }
        internal MissionDef Boss(string boss, string text, params RadioLine[] onStart) { steps.Add(new MissionStep { kind = StepKind.Boss, boss = boss, text = text, onStart = onStart }); return this; }
        internal MissionDef Use(PropKind p, string prompt, string text, string[] chips = null, params RadioLine[] onDone) { steps.Add(new MissionStep { kind = StepKind.Use, prop = p, prompt = prompt, text = text, chips = chips, onDone = onDone }); return this; }
        internal MissionDef Multi(PropKind p, int n, string prompt, string text, params RadioLine[] onDone) { steps.Add(new MissionStep { kind = StepKind.Multi, prop = p, count = n, prompt = prompt, text = text, onDone = onDone }); return this; }
        internal MissionDef Survive(Faction f, float seconds, string text, params RadioLine[] onStart) { steps.Add(new MissionStep { kind = StepKind.Survive, faction = f, seconds = seconds, text = text, onStart = onStart }); return this; }

        /// <summary>Chips / lines on the last step added.</summary>
        internal MissionDef Then(params RadioLine[] onDone)
        {
            var s = steps[steps.Count - 1];
            s.onDone = onDone;
            return this;
        }

        internal MissionDef Yields(string message)
        {
            steps[steps.Count - 1].yieldMessage = message;
            return this;
        }
    }
}
