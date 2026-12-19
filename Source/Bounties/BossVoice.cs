using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Voices;

namespace Bounties;

public static class BossVoice
{
	private sealed class Lines
	{
		public string[] engage;

		public string[] ability;

		public string[] hurt;

		public string[] kill;

		public string[] death;
	}

	private static readonly Dictionary<string, Lines> ById = new Dictionary<string, Lines>
	{
		["alienblue"] = new Lines
		{
			engage = new string[3] { "You see me. Few do.", "Another one... wandering in the dark.", "Stay still. It is easier." },
			ability = new string[3] { "Sleep.", "Closer...", "Your eyes deceive you." },
			hurt = new string[1] { "This body... is only borrowed." },
			kill = new string[2] { "Quiet now.", "One more for the list." },
			death = new string[2] { "They... will send... more.", "The sky... remembers..." }
		},
		["alienblack"] = new Lines
		{
			engage = new string[3] { "You are the one they sent. Small.", "Into the dark with the others.", "I have taken stronger than you." },
			ability = new string[3] { "Come here.", "Nowhere to run.", "The dark is hungry." },
			hurt = new string[1] { "Pain. Interesting. Do it again." },
			kill = new string[2] { "Taken.", "Another for the ship." },
			death = new string[2] { "The dark... keeps... what it takes...", "Call... the others..." }
		},
		["lowman"] = new Lines
		{
			engage = new string[3] { "H.S.C. sent a hunter? Cute. You'll fetch a good price.", "Nothing personal, kid. Everybody's got a buyer.", "Hold still. Damaged goods sell for less." },
			ability = new string[3] { "Light 'em up!", "Burn, hunter!", "Smoke 'em out!" },
			hurt = new string[2] { "This armour cost more than your life. Don't scratch it.", "Alright. Now I'm charging you extra." },
			kill = new string[2] { "Bag it and tag it.", "Sold." },
			death = new string[2] { "Should've... sold you... cheaper...", "Tell my buyers... the deal's off..." }
		},
		["mutant"] = new Lines
		{
			engage = new string[3] { "Fresh... meat...", "You smell... like fear.", "Hungry. So hungry." },
			ability = new string[3] { "Melt!", "Burn... inside...", "Tear!" },
			hurt = new string[1] { "Hurts... makes me... STRONGER!" },
			kill = new string[2] { "Mine now.", "Still warm..." },
			death = new string[2] { "Lab... never again...", "Just... wanted... out..." }
		},
		["spartan"] = new Lines
		{
			engage = new string[3] { "You walk into my yard? Then you fight like a soldier.", "They built me for war. You're barely a warm-up.", "Shields up. Let's see what H.S.C. is paying for." },
			ability = new string[3] { "Incoming!", "Hold the line!", "Shield wall!" },
			hurt = new string[2] { "Good. Finally, a real fight.", "You've got training. Not enough." },
			kill = new string[2] { "Dismissed.", "Stay down, recruit." },
			death = new string[2] { "Tell command... I didn't run... this time...", "At ease... soldier..." }
		},
		["warrok"] = new Lines
		{
			engage = new string[3] { "H.S.C. made me in a cage. I'll break you in the street.", "Smell that? Containment gear. You're one of THEM.", "URSA program sends its regards." },
			ability = new string[3] { "CRUSH!", "Down you go!", "Feel the iron!" },
			hurt = new string[1] { "You think that hurts? They did worse to me every day." },
			kill = new string[2] { "Back in your cage.", "Weak. Like all of them." },
			death = new string[2] { "No more... cages...", "Free... at last..." }
		},
		["businessman"] = new Lines
		{
			engage = new string[3] { "Do you know what you cost me, hunter? I'll take it out of your hide.", "Let's discuss your termination.", "Everyone in this city has a price. Yours is very low." },
			ability = new string[3] { "Allow me to demonstrate the product.", "This is a hostile takeover.", "Security! Oh, wait. I am the security." },
			hurt = new string[2] { "The suit's coming off. You won't like what's under it.", "Fine. No more negotiations." },
			kill = new string[2] { "Liquidated.", "Write it off." },
			death = new string[2] { "The board... will... replace me...", "Halloway Biotech... thanks you... for your patience..." }
		},
		["cyborgkatana"] = new Lines
		{
			engage = new string[3] { "Eleven before you. You will be twelve.", "Draw your weapon. It won't matter.", "I see your heartbeat, hunter. It's racing." },
			ability = new string[3] { "Too slow.", "Behind you.", "One cut." },
			hurt = new string[2] { "Impressive. Reflex override engaged.", "You bleed me. Few can." },
			kill = new string[2] { "Twelve.", "Clean." },
			death = new string[2] { "A good... death... at last...", "The blade... rests..." }
		},
		["mordred"] = new Lines
		{
			engage = new string[3] { "Target acquired. Pilot says: you're already dead.", "MORDRED online. Weapons free.", "Kneel before the Black Knight." },
			ability = new string[3] { "Barrage incoming.", "Engaging heavy systems.", "Crush them!" },
			hurt = new string[2] { "Hull breach. Diverting all power to weapons.", "Warning. Armour compromised. Pilot is angry." },
			kill = new string[2] { "Threat eliminated.", "Another one for the scrap heap." },
			death = new string[2] { "Critical failure... I... won't... get out...", "System... shutting... down..." }
		}
	};

	private static readonly Dictionary<string, Lines> Story = new Dictionary<string, Lines>
	{
		["storydroid"] = new Lines
		{
			engage = new string[3] { "Unauthorized patient. Sedation required.", "Please remain calm. You are being treated.", "Patient non-compliant." },
			ability = new string[2] { "Administering treatment.", "Hold still." },
			hurt = new string[1] { "Malfunction. Malfunction." },
			kill = new string[1] { "Patient stabilized." },
			death = new string[2] { "Shutting... down...", "Error... error..." }
		},
		["storythug"] = new Lines
		{
			engage = new string[3] { "Hey! Who let the tin can in?", "Boss said nobody comes down here.", "You lost, cyborg?" },
			ability = new string[2] { "Eat this!", "Light him up!" },
			hurt = new string[1] { "Ah! He's tough!" },
			kill = new string[1] { "Scrap metal." },
			death = new string[2] { "Ugh...", "Not worth... the pay..." }
		},
		["storyrook"] = new Lines
		{
			engage = new string[3] { "H.S.C. sends its dogs into my bar now? Sit. Stay. Die.", "You know whose bar this is, tin man?", "The Collector wants my corner? Tell him to come himself." },
			ability = new string[3] { "Get over here!", "Feel that?", "Down you go!" },
			hurt = new string[1] { "You'll pay for every bottle you broke!" },
			kill = new string[1] { "Mop that up." },
			death = new string[2] { "The chip... it was never mine... it was always theirs...", "Tell the Collector... he's next..." }
		},
		["storyguard"] = new Lines
		{
			engage = new string[3] { "Intruder on the penthouse level.", "Mr. Marchetti isn't seeing visitors.", "Hostile in the lobby. Engaging." },
			ability = new string[2] { "Suppressing!", "Contact!" },
			hurt = new string[1] { "I'm hit!" },
			kill = new string[1] { "Hostile down." },
			death = new string[2] { "Man down...", "Ugh..." }
		},
		["storymarchetti"] = new Lines
		{
			engage = new string[3] { "So H.S.C. finally sent someone. I hoped they'd send someone smarter.", "Welcome to the Neon Arms. Checkout is now.", "You want the component? It's the only thing keeping you alive." },
			ability = new string[3] { "Room service!", "Do not disturb!", "Your stay is over." },
			hurt = new string[1] { "Do you know what they'll do with it? Do you?" },
			kill = new string[1] { "Another H.S.C. puppet with its strings cut." },
			death = new string[2] { "Look at the chip... look what they did to her...", "You're... their weapon... just like her..." }
		},
		["daughter"] = new Lines
		{
			engage = new string[3] { "Rogue unit detected. Target: you.", "They told me you'd come. They told me to stop you.", "Stay back! I can't... I can't control it!" },
			ability = new string[3] { "Get away from me!", "I'm sorry!", "Make it stop!" },
			hurt = new string[2] { "Why do I know your face?", "Stop... I remember... something..." },
			kill = new string[1] { "Target... neutralized. Why does that hurt?" },
			death = new string[1] { "Dad...?" }
		}
	};

	private static readonly Lines Generic = new Lines
	{
		engage = new string[1] { "You picked the wrong fight, hunter." },
		ability = new string[1] { "Take this!" },
		hurt = new string[1] { "That all you got?" },
		kill = new string[1] { "Stay down." },
		death = new string[1] { "Not... like this..." }
	};

	private static readonly Dictionary<BountyTarget, float> NextLine = new Dictionary<BountyTarget, float>();

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		NextLine.Clear();
	}

	private static string Slug(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return "";
		}
		StringBuilder stringBuilder = new StringBuilder();
		string text = s.ToLowerInvariant();
		foreach (char c in text)
		{
			if (char.IsLetterOrDigit(c))
			{
				stringBuilder.Append(c);
			}
		}
		return stringBuilder.ToString();
	}

	private static Lines For(BountyDefinition def)
	{
		if (!(def != null) || (!ById.TryGetValue(Slug(def.Id), out var value) && !Story.TryGetValue(Slug(def.Id), out value)))
		{
			return Generic;
		}
		return value;
	}

	public static VoiceProfile VoiceOf(BountyDefinition def)
	{
		if (!(def != null))
		{
			return VoiceCast.Boss("");
		}
		return VoiceCast.Boss(def.Id, def.female, def.voiceVariant);
	}

	private static VoiceLine Speak(BountyTarget t, string[] pool, float cooldown, bool interrupt = false, float delay = 0f)
	{
		if (t == null || pool == null || pool.Length == 0)
		{
			return null;
		}
		if (!interrupt && NextLine.TryGetValue(t, out var value) && Time.time < value)
		{
			return null;
		}
		Transform speaker = ((t.Rig != null && t.Rig.Head != null) ? t.Rig.Head : t.transform);
		if (interrupt)
		{
			Voice.StopSpeaker(speaker);
		}
		else if (Voice.IsTalking(speaker))
		{
			return null;
		}
		NextLine[t] = Time.time + cooldown;
		return Voice.Say(VoiceOf(t.Definition), pool[Random.Range(0, pool.Length)], speaker, null, delay);
	}

	public static VoiceLine Engage(BountyTarget t)
	{
		return Speak(t, For(t?.Definition).engage, 6f, interrupt: false, 0.25f);
	}

	public static VoiceLine Ability(BountyTarget t)
	{
		if (!(Random.value < 0.55f))
		{
			return null;
		}
		return Speak(t, For(t?.Definition).ability, 7f);
	}

	public static VoiceLine Hurt(BountyTarget t)
	{
		return Speak(t, For(t?.Definition).hurt, 6f, interrupt: true);
	}

	public static VoiceLine Kill(BountyTarget t)
	{
		return Speak(t, For(t?.Definition).kill, 5f, interrupt: true, 0.4f);
	}

	public static VoiceLine Death(BountyTarget t)
	{
		VoiceLine result = Speak(t, For(t?.Definition).death, 0f, interrupt: true, 0.15f);
		if (t != null)
		{
			NextLine.Remove(t);
		}
		return result;
	}

	public static void Forget(BountyTarget t)
	{
		if (t != null)
		{
			NextLine.Remove(t);
		}
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> Script()
	{
		BountyDefinition[] array = Resources.LoadAll<BountyDefinition>("Bounties");
		HashSet<string> seen = new HashSet<string>();
		BountyDefinition[] array2 = array;
		foreach (BountyDefinition def in array2)
		{
			if (def == null)
			{
				continue;
			}
			VoiceProfile v = VoiceOf(def);
			Lines lines = For(def);
			seen.Add(Slug(def.Id));
			string[][] array3 = new string[5][] { lines.engage, lines.ability, lines.hurt, lines.kill, lines.death };
			foreach (string[] array4 in array3)
			{
				string[] array5 = array4;
				foreach (string text in array5)
				{
					yield return new ScriptedLine(v, text, null, "Boss " + def.subjectName);
				}
			}
		}
		foreach (KeyValuePair<string, Lines> kv in Story)
		{
			List<VoiceProfile> list = ((kv.Key == "storythug" || kv.Key == "storyguard") ? new List<VoiceProfile>(VoiceCast.CrewVoices) : new List<VoiceProfile> { VoiceCast.Boss(kv.Key) });
			foreach (VoiceProfile v in list)
			{
				string[][] array3 = new string[5][]
				{
					kv.Value.engage,
					kv.Value.ability,
					kv.Value.hurt,
					kv.Value.kill,
					kv.Value.death
				};
				foreach (string[] array6 in array3)
				{
					if (array6 != null)
					{
						string[] array5 = array6;
						foreach (string text2 in array5)
						{
							yield return new ScriptedLine(v, text2, null, "Story enemy " + kv.Key);
						}
					}
				}
			}
		}
		List<VoiceProfile> list2 = new List<VoiceProfile>(VoiceCast.FacelessEnemyVoices);
		list2.AddRange(VoiceCast.NamedStoryBossVoices);
		foreach (VoiceProfile v in list2)
		{
			string[][] array3 = new string[5][] { Generic.engage, Generic.ability, Generic.hurt, Generic.kill, Generic.death };
			foreach (string[] array7 in array3)
			{
				string[] array5 = array7;
				foreach (string text3 in array5)
				{
					yield return new ScriptedLine(v, text3, null, "Enemy (generic lines)");
				}
			}
		}
	}
}
