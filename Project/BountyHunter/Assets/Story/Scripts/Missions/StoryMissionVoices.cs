using System.Collections.Generic;
using Devices;
using Districts;
using Voices;

namespace Story
{
    /// <summary>
    /// Every line of the missions, the gigs and the mission contacts, in the voice that says it, so each one gets an
    /// audio file (Tools ▸ Voices ▸ Bake Voice Lines).
    /// </summary>
    static class StoryMissionVoices
    {
        /// <summary>The names a story hotel can have (the hotel missions' calls name it).</summary>
        static readonly string[] HotelNames = { "Neon Arms Hotel", "Maple Court Motor Inn", "The Rust Bucket Rooms", "The Gilded Spire Hotel", "the hotel" };

        [VoiceScript]
        static IEnumerable<ScriptedLine> Missions()
        {
            foreach (var m in StoryMissionList.All)
            {
                string w = "Mission " + m.number + ": " + m.title;
                foreach (var l in Mission(m, w)) yield return l;
            }
        }

        [VoiceScript]
        static IEnumerable<ScriptedLine> Gigs()
        {
            var seen = new HashSet<string>();
            foreach (ZoneId z in System.Enum.GetValues(typeof(ZoneId)))
                for (int seed = 1; seed < 400; seed += 7)
                {
                    var m = StoryGigs.Make(z, seed);
                    foreach (var l in Mission(m, "HSC gig"))
                        if (seen.Add(l.Key)) yield return l;
                }
            foreach (var l in StoryGigs.IntroLines) yield return Radio(l, "HSC gigs: first call");
        }

        [VoiceScript]
        static IEnumerable<ScriptedLine> Contacts()
        {
            foreach (var c in StoryMissionList.MissionContacts())
            {
                string w = "Contacts: " + c.name;
                var them = c.CallVoice;
                if (c.onPlayerCall != null)
                    foreach (var l in c.onPlayerCall(c)) yield return new ScriptedLine(l.player ? VoiceCast.Player : them, l.text, l.spoken, w);
                yield return new ScriptedLine(them, string.IsNullOrEmpty(c.voicemailGreeting) ? "You've reached " + c.name + ". Leave a message." : c.voicemailGreeting, null, w + " voicemail");
            }
        }

        [VoiceScript]
        static IEnumerable<ScriptedLine> Recall()
        {
            foreach (var t in StoryMissionRunner.RecallLines) yield return new ScriptedLine(MemoryLibrary.HunterVoice, t, null, "The Slums: first walk");
        }

        [VoiceScript]
        static IEnumerable<ScriptedLine> CollectorCalls()
        {
            var col = VoiceCast.OverArmband(VoiceCast.Collector);
            var sets = new List<IEnumerable<CallLine>>
            {
                StoryMissions.CollectorLinesFor(true, true, "spared", null, false, false),
                StoryMissions.CollectorLinesFor(true, false, "ended", null, false, false),
            };
            foreach (var m in StoryMissionList.All)
            {
                sets.Add(StoryMissions.CollectorLinesFor(false, false, "", m, false, false));
                sets.Add(StoryMissions.CollectorLinesFor(false, false, "", m, false, true));
                sets.Add(StoryMissions.CollectorLinesFor(false, false, "", m, true, true));
            }
            foreach (var set in sets)
                if (set != null)
                    foreach (var c in set) yield return new ScriptedLine(c.player ? VoiceCast.Player : col, c.text, c.spoken, "Calling the Collector");
        }

        static IEnumerable<ScriptedLine> Mission(MissionDef m, string w)
        {
            if (m == null) yield break;
            var calls = new List<IEnumerable<CallLine>>();
            if (m.call != null) calls.Add(m.call);
            if (m.callFactory != null) foreach (var h in HotelNames) calls.Add(m.callFactory(h));
            if (calls.Count > 0)
            {
                StoryMissions.ContactLook(m.giver, out var gv, out _, out _);
                var them = VoiceCast.OverArmband(gv);
                foreach (var set in calls)
                    foreach (var c in set) yield return new ScriptedLine(c.player ? VoiceCast.Player : them, c.text, c.spoken, w + " (call)");
            }
            foreach (var l in Each(m.thought)) yield return Radio(l, w);
            foreach (var l in Each(m.onEnter)) yield return Radio(l, w);
            foreach (var step in m.steps)
            {
                foreach (var l in Each(step.onStart)) yield return Radio(l, w);
                foreach (var l in Each(step.onDone)) yield return Radio(l, w);
            }
            foreach (var l in Each(m.onComplete)) yield return Radio(l, w);
        }

        static IEnumerable<RadioLine> Each(RadioLine[] lines)
        {
            if (lines == null) yield break;
            foreach (var l in lines) if (!string.IsNullOrEmpty(l.text)) yield return l;
        }

        static ScriptedLine Radio(RadioLine l, string w)
        {
            var r = StoryMissions.ToRadio(l);
            return new ScriptedLine(r.voice, l.text, l.spoken, w);
        }
    }
}
