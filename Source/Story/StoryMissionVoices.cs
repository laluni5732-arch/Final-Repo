using System;
using System.Collections.Generic;
using Devices;
using Districts;
using Voices;

namespace Story;

internal static class StoryMissionVoices
{
	private static readonly string[] HotelNames = new string[5] { "Neon Arms Hotel", "Maple Court Motor Inn", "The Rust Bucket Rooms", "The Gilded Spire Hotel", "the hotel" };

	[VoiceScript]
	private static IEnumerable<ScriptedLine> Missions()
	{
		foreach (MissionDef item in StoryMissionList.All)
		{
			string w = "Mission " + item.number + ": " + item.title;
			foreach (ScriptedLine item2 in Mission(item, w))
			{
				yield return item2;
			}
		}
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> Gigs()
	{
		HashSet<string> seen = new HashSet<string>();
		foreach (ZoneId z in Enum.GetValues(typeof(ZoneId)))
		{
			for (int seed = 1; seed < 400; seed += 7)
			{
				MissionDef m = StoryGigs.Make(z, seed);
				foreach (ScriptedLine item in Mission(m, "HSC gig"))
				{
					if (seen.Add(item.Key))
					{
						yield return item;
					}
				}
			}
		}
		RadioLine[] introLines = StoryGigs.IntroLines;
		foreach (RadioLine l in introLines)
		{
			yield return Radio(l, "HSC gigs: first call");
		}
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> Contacts()
	{
		foreach (Contact c in StoryMissionList.MissionContacts())
		{
			string w = "Contacts: " + c.name;
			VoiceProfile them = c.CallVoice;
			if (c.onPlayerCall != null)
			{
				foreach (CallLine item in c.onPlayerCall(c))
				{
					yield return new ScriptedLine(item.player ? VoiceCast.Player : them, item.text, item.spoken, w);
				}
			}
			yield return new ScriptedLine(them, string.IsNullOrEmpty(c.voicemailGreeting) ? ("You've reached " + c.name + ". Leave a message.") : c.voicemailGreeting, null, w + " voicemail");
		}
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> Recall()
	{
		string[] recallLines = StoryMissionRunner.RecallLines;
		foreach (string text in recallLines)
		{
			yield return new ScriptedLine(MemoryLibrary.HunterVoice, text, null, "The Slums: first walk");
		}
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> CollectorCalls()
	{
		VoiceProfile col = VoiceCast.OverArmband(VoiceCast.Collector);
		List<IEnumerable<CallLine>> list = new List<IEnumerable<CallLine>>
		{
			StoryMissions.CollectorLinesFor(finished: true, daughter: true, "spared", null, accepted: false, levelOk: false),
			StoryMissions.CollectorLinesFor(finished: true, daughter: false, "ended", null, accepted: false, levelOk: false)
		};
		foreach (MissionDef item in StoryMissionList.All)
		{
			list.Add(StoryMissions.CollectorLinesFor(finished: false, daughter: false, "", item, accepted: false, levelOk: false));
			list.Add(StoryMissions.CollectorLinesFor(finished: false, daughter: false, "", item, accepted: false, levelOk: true));
			list.Add(StoryMissions.CollectorLinesFor(finished: false, daughter: false, "", item, accepted: true, levelOk: true));
		}
		foreach (IEnumerable<CallLine> item2 in list)
		{
			if (item2 == null)
			{
				continue;
			}
			foreach (CallLine item3 in item2)
			{
				yield return new ScriptedLine(item3.player ? VoiceCast.Player : col, item3.text, item3.spoken, "Calling the Collector");
			}
		}
	}

	private static IEnumerable<ScriptedLine> Mission(MissionDef m, string w)
	{
		if (m == null)
		{
			yield break;
		}
		List<IEnumerable<CallLine>> list = new List<IEnumerable<CallLine>>();
		if (m.call != null)
		{
			list.Add(m.call);
		}
		if (m.callFactory != null)
		{
			string[] hotelNames = HotelNames;
			foreach (string arg in hotelNames)
			{
				list.Add(m.callFactory(arg));
			}
		}
		if (list.Count > 0)
		{
			StoryMissions.ContactLook(m.giver, out var voice, out var _, out var _);
			VoiceProfile them = VoiceCast.OverArmband(voice);
			foreach (IEnumerable<CallLine> item in list)
			{
				foreach (CallLine item2 in item)
				{
					yield return new ScriptedLine(item2.player ? VoiceCast.Player : them, item2.text, item2.spoken, w + " (call)");
				}
			}
		}
		foreach (RadioLine item3 in Each(m.thought))
		{
			yield return Radio(item3, w);
		}
		foreach (RadioLine item4 in Each(m.onEnter))
		{
			yield return Radio(item4, w);
		}
		foreach (MissionStep step in m.steps)
		{
			foreach (RadioLine item5 in Each(step.onStart))
			{
				yield return Radio(item5, w);
			}
			foreach (RadioLine item6 in Each(step.onDone))
			{
				yield return Radio(item6, w);
			}
		}
		foreach (RadioLine item7 in Each(m.onComplete))
		{
			yield return Radio(item7, w);
		}
	}

	private static IEnumerable<RadioLine> Each(RadioLine[] lines)
	{
		if (lines == null)
		{
			yield break;
		}
		for (int i = 0; i < lines.Length; i++)
		{
			RadioLine radioLine = lines[i];
			if (!string.IsNullOrEmpty(radioLine.text))
			{
				yield return radioLine;
			}
		}
	}

	private static ScriptedLine Radio(RadioLine l, string w)
	{
		return new ScriptedLine(StoryMissions.ToRadio(l).voice, l.text, l.spoken, w);
	}
}
