using System.Collections.Generic;
using UnityEngine;
using Voices;

namespace Bounties
{
    /// <summary>
    /// What bosses shout during a fight: a taunt when they spot you, battle cries with their abilities, a line when
    /// they're down to half health, a jeer when they drop a hunter and last words. Each boss has its own voice
    /// (<see cref="VoiceCast.Boss"/>). Lines are baked by Tools ▸ Voices ▸ Bake Voice Lines.
    /// </summary>
    public static class BossVoice
    {
        sealed class Lines
        {
            public string[] engage, ability, hurt, kill, death;
        }

        static readonly Dictionary<string, Lines> ById = new Dictionary<string, Lines>
        {
            ["alienblue"] = new Lines
            {
                engage = new[] { "You see me. Few do.", "Another one... wandering in the dark.", "Stay still. It is easier." },
                ability = new[] { "Sleep.", "Closer...", "Your eyes deceive you." },
                hurt = new[] { "This body... is only borrowed." },
                kill = new[] { "Quiet now.", "One more for the list." },
                death = new[] { "They... will send... more.", "The sky... remembers..." },
            },
            ["alienblack"] = new Lines
            {
                engage = new[] { "You are the one they sent. Small.", "Into the dark with the others.", "I have taken stronger than you." },
                ability = new[] { "Come here.", "Nowhere to run.", "The dark is hungry." },
                hurt = new[] { "Pain. Interesting. Do it again." },
                kill = new[] { "Taken.", "Another for the ship." },
                death = new[] { "The dark... keeps... what it takes...", "Call... the others..." },
            },
            ["lowman"] = new Lines
            {
                engage = new[] { "H.S.C. sent a hunter? Cute. You'll fetch a good price.", "Nothing personal, kid. Everybody's got a buyer.", "Hold still. Damaged goods sell for less." },
                ability = new[] { "Light 'em up!", "Burn, hunter!", "Smoke 'em out!" },
                hurt = new[] { "This armour cost more than your life. Don't scratch it.", "Alright. Now I'm charging you extra." },
                kill = new[] { "Bag it and tag it.", "Sold." },
                death = new[] { "Should've... sold you... cheaper...", "Tell my buyers... the deal's off..." },
            },
            ["mutant"] = new Lines
            {
                engage = new[] { "Fresh... meat...", "You smell... like fear.", "Hungry. So hungry." },
                ability = new[] { "Melt!", "Burn... inside...", "Tear!" },
                hurt = new[] { "Hurts... makes me... STRONGER!" },
                kill = new[] { "Mine now.", "Still warm..." },
                death = new[] { "Lab... never again...", "Just... wanted... out..." },
            },
            ["spartan"] = new Lines
            {
                engage = new[] { "You walk into my yard? Then you fight like a soldier.", "They built me for war. You're barely a warm-up.", "Shields up. Let's see what H.S.C. is paying for." },
                ability = new[] { "Incoming!", "Hold the line!", "Shield wall!" },
                hurt = new[] { "Good. Finally, a real fight.", "You've got training. Not enough." },
                kill = new[] { "Dismissed.", "Stay down, recruit." },
                death = new[] { "Tell command... I didn't run... this time...", "At ease... soldier..." },
            },
            ["warrok"] = new Lines
            {
                engage = new[] { "H.S.C. made me in a cage. I'll break you in the street.", "Smell that? Containment gear. You're one of THEM.", "URSA program sends its regards." },
                ability = new[] { "CRUSH!", "Down you go!", "Feel the iron!" },
                hurt = new[] { "You think that hurts? They did worse to me every day." },
                kill = new[] { "Back in your cage.", "Weak. Like all of them." },
                death = new[] { "No more... cages...", "Free... at last..." },
            },
            ["businessman"] = new Lines
            {
                engage = new[] { "Do you know what you cost me, hunter? I'll take it out of your hide.", "Let's discuss your termination.", "Everyone in this city has a price. Yours is very low." },
                ability = new[] { "Allow me to demonstrate the product.", "This is a hostile takeover.", "Security! Oh, wait. I am the security." },
                hurt = new[] { "The suit's coming off. You won't like what's under it.", "Fine. No more negotiations." },
                kill = new[] { "Liquidated.", "Write it off." },
                death = new[] { "The board... will... replace me...", "Halloway Biotech... thanks you... for your patience..." },
            },
            ["cyborgkatana"] = new Lines
            {
                engage = new[] { "Eleven before you. You will be twelve.", "Draw your weapon. It won't matter.", "I see your heartbeat, hunter. It's racing." },
                ability = new[] { "Too slow.", "Behind you.", "One cut." },
                hurt = new[] { "Impressive. Reflex override engaged.", "You bleed me. Few can." },
                kill = new[] { "Twelve.", "Clean." },
                death = new[] { "A good... death... at last...", "The blade... rests..." },
            },
            ["mordred"] = new Lines
            {
                engage = new[] { "Target acquired. Pilot says: you're already dead.", "MORDRED online. Weapons free.", "Kneel before the Black Knight." },
                ability = new[] { "Barrage incoming.", "Engaging heavy systems.", "Crush them!" },
                hurt = new[] { "Hull breach. Diverting all power to weapons.", "Warning. Armour compromised. Pilot is angry." },
                kill = new[] { "Threat eliminated.", "Another one for the scrap heap." },
                death = new[] { "Critical failure... I... won't... get out...", "System... shutting... down..." },
            },
        };

        // The story missions' enemies (StoryMissions builds them at runtime).
        static readonly Dictionary<string, Lines> Story = new Dictionary<string, Lines>
        {
            ["storydroid"] = new Lines
            {
                engage = new[] { "Unauthorized patient. Sedation required.", "Please remain calm. You are being treated.", "Patient non-compliant." },
                ability = new[] { "Administering treatment.", "Hold still." },
                hurt = new[] { "Malfunction. Malfunction." },
                kill = new[] { "Patient stabilized." },
                death = new[] { "Shutting... down...", "Error... error..." },
            },
            ["storythug"] = new Lines
            {
                engage = new[] { "Hey! Who let the tin can in?", "Boss said nobody comes down here.", "You lost, cyborg?" },
                ability = new[] { "Eat this!", "Light him up!" },
                hurt = new[] { "Ah! He's tough!" },
                kill = new[] { "Scrap metal." },
                death = new[] { "Ugh...", "Not worth... the pay..." },
            },
            ["storyrook"] = new Lines
            {
                engage = new[] { "H.S.C. sends its dogs into my bar now? Sit. Stay. Die.", "You know whose bar this is, tin man?", "The Collector wants my corner? Tell him to come himself." },
                ability = new[] { "Get over here!", "Feel that?", "Down you go!" },
                hurt = new[] { "You'll pay for every bottle you broke!" },
                kill = new[] { "Mop that up." },
                death = new[] { "The chip... it was never mine... it was always theirs...", "Tell the Collector... he's next..." },
            },
            ["storyguard"] = new Lines
            {
                engage = new[] { "Intruder on the penthouse level.", "Mr. Marchetti isn't seeing visitors.", "Hostile in the lobby. Engaging." },
                ability = new[] { "Suppressing!", "Contact!" },
                hurt = new[] { "I'm hit!" },
                kill = new[] { "Hostile down." },
                death = new[] { "Man down...", "Ugh..." },
            },
            ["storymarchetti"] = new Lines
            {
                engage = new[] { "So H.S.C. finally sent someone. I hoped they'd send someone smarter.", "Welcome to the Neon Arms. Checkout is now.", "You want the component? It's the only thing keeping you alive." },
                ability = new[] { "Room service!", "Do not disturb!", "Your stay is over." },
                hurt = new[] { "Do you know what they'll do with it? Do you?" },
                kill = new[] { "Another H.S.C. puppet with its strings cut." },
                death = new[] { "Look at the chip... look what they did to her...", "You're... their weapon... just like her..." },
            },
            ["daughter"] = new Lines
            {
                engage = new[] { "Rogue unit detected. Target: you.", "They told me you'd come. They told me to stop you.", "Stay back! I can't... I can't control it!" },
                ability = new[] { "Get away from me!", "I'm sorry!", "Make it stop!" },
                hurt = new[] { "Why do I know your face?", "Stop... I remember... something..." },
                kill = new[] { "Target... neutralized. Why does that hurt?" },
                death = new[] { "Dad...?" },
            },
        };

        static readonly Lines Generic = new Lines
        {
            engage = new[] { "You picked the wrong fight, hunter." },
            ability = new[] { "Take this!" },
            hurt = new[] { "That all you got?" },
            kill = new[] { "Stay down." },
            death = new[] { "Not... like this..." },
        };

        static readonly Dictionary<BountyTarget, float> NextLine = new Dictionary<BountyTarget, float>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => NextLine.Clear();

        static string Slug(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new System.Text.StringBuilder();
            foreach (char c in s.ToLowerInvariant()) if (char.IsLetterOrDigit(c)) sb.Append(c);
            return sb.ToString();
        }

        static Lines For(BountyDefinition def) =>
            def != null && (ById.TryGetValue(Slug(def.Id), out var l) || Story.TryGetValue(Slug(def.Id), out l)) ? l : Generic;

        public static VoiceProfile VoiceOf(BountyDefinition def) => def != null ? VoiceCast.Boss(def.Id, def.female, def.voiceVariant) : VoiceCast.Boss("");

        static VoiceLine Speak(BountyTarget t, string[] pool, float cooldown, bool interrupt = false, float delay = 0f)
        {
            if (t == null || pool == null || pool.Length == 0) return null;
            if (!interrupt && NextLine.TryGetValue(t, out float next) && Time.time < next) return null;
            var mouth = t.Rig != null && t.Rig.Head != null ? t.Rig.Head : t.transform;
            if (interrupt) Voice.StopSpeaker(mouth);
            else if (Voice.IsTalking(mouth)) return null;
            NextLine[t] = Time.time + cooldown;
            return Voice.Say(VoiceOf(t.Definition), pool[Random.Range(0, pool.Length)], mouth, null, delay);
        }

        /// <summary>First time it spots a hunter.</summary>
        public static VoiceLine Engage(BountyTarget t) => Speak(t, For(t?.Definition).engage, 6f, false, 0.25f);
        /// <summary>Using an ability (not every time).</summary>
        public static VoiceLine Ability(BountyTarget t) => Random.value < 0.55f ? Speak(t, For(t?.Definition).ability, 7f) : null;
        /// <summary>Dropped to half health.</summary>
        public static VoiceLine Hurt(BountyTarget t) => Speak(t, For(t?.Definition).hurt, 6f, true);
        /// <summary>Downed a hunter.</summary>
        public static VoiceLine Kill(BountyTarget t) => Speak(t, For(t?.Definition).kill, 5f, true, 0.4f);
        /// <summary>Last words.</summary>
        public static VoiceLine Death(BountyTarget t)
        {
            var l = Speak(t, For(t?.Definition).death, 0f, true, 0.15f);
            if (t != null) NextLine.Remove(t);
            return l;
        }

        public static void Forget(BountyTarget t) { if (t != null) NextLine.Remove(t); }

        [VoiceScript]
        static IEnumerable<ScriptedLine> Script()
        {
            var defs = Resources.LoadAll<BountyDefinition>("Bounties");
            var seen = new HashSet<string>();
            foreach (var def in defs)
            {
                if (def == null) continue;
                var v = VoiceOf(def);
                var l = For(def);
                seen.Add(Slug(def.Id));
                foreach (var pool in new[] { l.engage, l.ability, l.hurt, l.kill, l.death })
                    foreach (var s in pool) yield return new ScriptedLine(v, s, null, "Boss " + def.subjectName);
            }
            foreach (var kv in Story)
            {
                // Faceless crews (thugs, guards) speak with the shared enemy voices; the rest have their own.
                bool crew = kv.Key == "storythug" || kv.Key == "storyguard";
                var voices = crew ? new List<VoiceProfile>(VoiceCast.CrewVoices) : new List<VoiceProfile> { VoiceCast.Boss(kv.Key) };
                foreach (var v in voices)
                {
                    foreach (var pool in new[] { kv.Value.engage, kv.Value.ability, kv.Value.hurt, kv.Value.kill, kv.Value.death })
                        if (pool != null) foreach (var s in pool) yield return new ScriptedLine(v, s, null, "Story enemy " + kv.Key);
                }
            }
            // Everyone else (story grunts, named mission bosses, unknown bounties) shares the generic lines.
            var generic = new List<VoiceProfile>(VoiceCast.FacelessEnemyVoices);
            generic.AddRange(VoiceCast.NamedStoryBossVoices);
            foreach (var v in generic)
                foreach (var pool in new[] { Generic.engage, Generic.ability, Generic.hurt, Generic.kill, Generic.death })
                    foreach (var s in pool) yield return new ScriptedLine(v, s, null, "Enemy (generic lines)");
        }
    }
}
