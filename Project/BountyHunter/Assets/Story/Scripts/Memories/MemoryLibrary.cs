using System.Collections.Generic;
using Devices;
using UnityEngine;
using Voices;

namespace Story
{
    /// <summary>Who speaks a memory line (the name and voice depend on who is playing: the father, or the daughter after the finale).</summary>
    public enum Speaker
    {
        Narrator, Father, FatherCyborg, Child, Daughter, Kalisky, Nurse, Collector, System, Technician, News, Hsc, Emergency,
        /// <summary>Malik "AI" Stalbert (the 3026 rally tape).</summary>
        Stalbert,
        /// <summary>The voice of the free-synth underground (the unknown caller).</summary>
        Unknown,
        /// <summary>Hunter 0417, another debt hunter, in his last log.</summary>
        Hunter,
        /// <summary>RJ-7, a decommissioned war frame (the scrapyard's black box).</summary>
        Relic,
    }

    /// <summary>One line of a recorded memory: shown as a subtitle and spoken, in the film or over gameplay.</summary>
    public sealed class MemoryLine
    {
        public Speaker who;
        public string text;
        /// <summary>How it's pronounced, when that differs from the text ("H.S.C.").</summary>
        public string spoken;

        public MemoryLine(Speaker who, string text, string spoken = null)
        {
            this.who = who;
            this.text = text;
            this.spoken = spoken;
        }

        public VoiceProfile Voice => MemoryLibrary.VoiceOf(who);
        public string Name => MemoryLibrary.NameOf(who);
        public Color Color => MemoryLibrary.ColorOf(who);
    }

    /// <summary>A memory chip's recording: what it's called, the item that holds it, and its lines in order.</summary>
    public sealed class MemoryRecord
    {
        public string id;
        /// <summary>The chip's label ("HSC-MED-0001").</summary>
        public string label;
        public string title;
        /// <summary>One line about what it holds (the chooser window).</summary>
        public string blurb;
        /// <summary>The chip's item asset (Assets/GameHUD/Items).</summary>
        public string itemKey;
        public Color accent = new Color(0.35f, 0.9f, 1f);
        public readonly List<MemoryLine> lines = new List<MemoryLine>();

        MemoryRecord Add(Speaker who, string text, string spoken = null)
        {
            lines.Add(new MemoryLine(who, text, spoken));
            return this;
        }

        internal MemoryRecord L(Speaker who, string text, string spoken = null) => Add(who, text, spoken);
    }

    /// <summary>
    /// Every memory chip in the story and what's on it. The story missions hand the chips out
    /// (<see cref="StoryMissions"/>); using one plays its film (<see cref="IntroCinematic.PlayMemory"/>) or just
    /// its voices (<see cref="StoryRadio"/>).
    /// </summary>
    public static class MemoryLibrary
    {
        public const string Med0001 = "med-0001";
        public const string CrashNight = "crash-night";
        public const string Med0002 = "med-0002";
        public const string TestFacility = "test-facility";
        public const string Her = "her";
        public const string Him = "him";
        // The chips the 40 missions hand out on the way (StoryMissionList).
        public const string WipeLog = "wipe-log";
        public const string Stalbert3026 = "stalbert-3026";
        public const string Birthday = "birthday";
        public const string FreeSynth = "free-synth";
        public const string TheBill = "the-bill";
        public const string Home = "home";
        public const string Decommissioned = "decommissioned";
        public const string Hunter0417 = "hunter-0417";
        public const string TheWatch = "the-watch";
        public const string Trial40 = "trial-40";
        public const string Orchestrated = "orchestrated";

        static Dictionary<string, MemoryRecord> _all;

        public static IEnumerable<MemoryRecord> All { get { Ensure(); return _all.Values; } }

        public static MemoryRecord Get(string id)
        {
            Ensure();
            return id != null && _all.TryGetValue(id, out var r) ? r : null;
        }

        // ================================================================== who's speaking

        /// <summary>The voice for the hunter's own cyborg lines: the picked character's (the father's, once you play the daughter).</summary>
        public static VoiceProfile HunterVoice =>
            StoryState.PlaysDaughter ? VoiceCast.Hero(StoryState.FormerCharacter)
            : VoiceCast.CurrentHeroId == StoryEnemies.DaughterId ? VoiceCast.HeroSoldier
            : PhoneCall.PlayerVoice?.Invoke() ?? VoiceCast.Player;

        /// <summary>The father before the crash (the picked character without the machine edge).</summary>
        public static VoiceProfile FatherVoice => VoiceCast.HeroHuman(StoryState.PlaysDaughter ? StoryState.FormerCharacter : VoiceCast.CurrentHeroId);

        public static VoiceProfile VoiceOf(Speaker s) => s switch
        {
            Speaker.Narrator => VoiceCast.Narrator,
            Speaker.Father => FatherVoice,
            Speaker.FatherCyborg => HunterVoice,
            Speaker.Child => VoiceCast.DaughterChild,
            Speaker.Daughter => VoiceCast.Daughter,
            Speaker.Kalisky => VoiceCast.DrKalisky,
            Speaker.Nurse => VoiceCast.Nurse,
            Speaker.Collector => VoiceCast.Collector,
            Speaker.System => VoiceCast.System,
            Speaker.Technician => VoiceCast.Technician,
            Speaker.News => VoiceCast.Newsreader,
            Speaker.Hsc => VoiceCast.HscAnnouncer,
            Speaker.Emergency => VoiceCast.EmergencyAi,
            Speaker.Stalbert => VoiceCast.Stalbert,
            Speaker.Unknown => VoiceCast.UnknownCaller,
            Speaker.Hunter => VoiceCast.Hunter0417,
            Speaker.Relic => VoiceCast.WarFrame,
            _ => VoiceCast.Narrator,
        };

        public static string NameOf(Speaker s)
        {
            bool her = StoryState.PlaysDaughter;
            return s switch
            {
                Speaker.Narrator => "",
                Speaker.Father or Speaker.FatherCyborg => her ? "Dad" : "You",
                Speaker.Child => her ? "You" : "Your daughter",
                Speaker.Daughter => her ? "You" : StoryState.Ending != "" || StoryState.MissionStage >= (int)StoryMissions.Stage.Epilogue ? "Your daughter" : "Subject 0002",
                Speaker.Kalisky => "Dr. Kalisky",
                Speaker.Nurse => "Nurse",
                Speaker.Collector => "The Collector",
                Speaker.System => "HSC Neural OS",
                Speaker.Technician => "HSC Technician",
                Speaker.News => "Helix News",
                Speaker.Hsc => "HSC",
                Speaker.Emergency => "Emergency Line",
                Speaker.Stalbert => "Malik \"AI\" Stalbert",
                Speaker.Unknown => "Unknown Caller",
                Speaker.Hunter => "Hunter 0417",
                Speaker.Relic => "RJ-7",
                _ => "",
            };
        }

        public static Color ColorOf(Speaker s) => s switch
        {
            Speaker.Narrator => new Color(0.78f, 0.84f, 0.92f),
            Speaker.Father or Speaker.FatherCyborg => new Color(0.45f, 0.7f, 1f),
            Speaker.Child or Speaker.Daughter => new Color(1f, 0.55f, 0.8f),
            Speaker.Kalisky => new Color(0.5f, 1f, 0.7f),
            Speaker.Nurse => new Color(0.75f, 1f, 0.85f),
            Speaker.Collector => new Color(1f, 0.32f, 0.38f),
            Speaker.System => new Color(0.45f, 1f, 0.85f),
            Speaker.Technician => new Color(1f, 0.75f, 0.35f),
            Speaker.News => new Color(1f, 0.9f, 0.55f),
            Speaker.Hsc => new Color(0.3f, 0.85f, 1f),
            Speaker.Emergency => new Color(1f, 0.45f, 0.35f),
            Speaker.Stalbert => new Color(1f, 0.8f, 0.35f),
            Speaker.Unknown => new Color(0.78f, 0.6f, 1f),
            Speaker.Hunter => new Color(0.85f, 0.82f, 0.62f),
            Speaker.Relic => new Color(0.9f, 0.58f, 0.38f),
            _ => Color.white,
        };

        // ================================================================== the recordings

        static void Ensure()
        {
            if (_all != null) return;
            _all = new Dictionary<string, MemoryRecord>();
            void Add(MemoryRecord r) => _all[r.id] = r;

            // S02, the hacker's den in the Slums (mission 18). The doc's Memory Chip 1.
            Add(new MemoryRecord
            {
                id = Med0001, label = "HSC-MED-0001", title = "The Reconstruction", itemKey = "Chip_HSC_MED_0001",
                blurb = "Dr. Kalisky's surgical record of an unknown crash victim. Your record.",
                accent = new Color(0.35f, 0.9f, 1f),
            }
            .L(Speaker.System, "HSC Medical archive. Record HSC-MED-0001. Attending physician: Doctor Kalisky.", "H.S.C. Medical archive. Record, H.S.C. Med, zero zero zero one. Attending physician: Doctor Kalisky.")
            .L(Speaker.Kalisky, "The patient has sustained substantial damage from the crash. The entire front half is burned. Fractured cranium. Multiple broken bones.")
            .L(Speaker.Kalisky, "Unresponsive. The patient cannot hear, see, smell or feel. The retinas are seared and will have to be removed.")
            .L(Speaker.Nurse, "Massive internal bleeding, doctor. We're losing them.")
            .L(Speaker.Father, "...where's my girl... where is she...")
            .L(Speaker.Kalisky, "Sedate him. The brain seems intact, and that's all we need. I am calling for the experimental surgery: emergency cybernetic reconstruction.")
            .L(Speaker.Nurse, "We can't even tell who they are. Every document they had burned up in the crash.")
            .L(Speaker.Kalisky, "Then no one will come looking. Compatibility is partial. It will have to do. Begin.")
            .L(Speaker.System, "Compatibility: partial. Patient status: critical. End of record."));

            // S01: Rook kept it in the safe behind his bar, the Rusty Halo (mission 17).
            Add(new MemoryRecord
            {
                id = CrashNight, label = "SLUMS // STREET CAM 14", title = "The Night of the Crash", itemKey = "Chip_CrashNight",
                blurb = "A street camera's recording from the Slums, years ago. A family car on the way home.",
                accent = new Color(1f, 0.62f, 0.3f),
            }
            .L(Speaker.Child, "Daddy, your tie's all crooked.")
            .L(Speaker.Father, "Then you'd better fix it for me, bug. There. How do I look?")
            .L(Speaker.Child, "Handsome. Teddy says handsome too.")
            .L(Speaker.Father, "Teddy has excellent taste. Buckle up, we're going home.")
            .L(Speaker.Child, "Daddy... why isn't that truck stopping?")
            .L(Speaker.Father, "Hold on to Teddy. Hold on!")
            .L(Speaker.Emergency, "Medical card not found. Emergency services require an active HSC medical plan. Goodbye.", "Medical card not found. Emergency services require an active H.S.C. medical plan. Goodbye.")
            .L(Speaker.Father, "Please! My daughter isn't breathing right! Please!")
            .L(Speaker.Technician, "Test vehicle on target. No driver recovered, as planned. Two subjects acquired.")
            .L(Speaker.Technician, "Take the girl. Take him too. Begin the compatibility trial."));

            // S02 again: the den's second chip (mission 18). The doc's Memory Chip 2.
            Add(new MemoryRecord
            {
                id = Med0002, label = "HSC-MED-0002", title = "Perfect Compatibility", itemKey = "Chip_HSC_MED_0002",
                blurb = "A second surgical record. Female. Age redacted. Signed off under TOHRA.",
                accent = new Color(1f, 0.55f, 0.8f),
            }
            .L(Speaker.System, "HSC Medical archive. Record HSC-MED-0002. Patient: redacted. Sex: female. Age: redacted.", "H.S.C. Medical archive. Record, H.S.C. Med, zero zero zero two. Patient: redacted. Sex: female. Age: redacted.")
            .L(Speaker.Kalisky, "Injuries from the crash: broken legs, broken ribs, a fractured wrist, a dislocated shoulder. She's conscious.")
            .L(Speaker.Child, "Where's my dad? I want my dad.")
            .L(Speaker.Nurse, "She can't remember her name, doctor. Nothing from before the crash.")
            .L(Speaker.Kalisky, "Amnesia. Convenient. We've tested her. She's a one hundred percent match for the reconstruction.")
            .L(Speaker.Nurse, "She's a child. We need a guardian's consent.")
            .L(Speaker.Kalisky, "Under TOHRA, the Termination Of Human Rights Act, HSC needs no one's consent. Begin.", "Under TOHRA, the Termination Of Human Rights Act, H.S.C. needs no one's consent. Begin.")
            .L(Speaker.Child, "He had a tie on. A blue one. Is he okay?")
            .L(Speaker.Kalisky, "Sleep now.")
            .L(Speaker.System, "Compatibility: perfect. Subject reclassified as HSC property. End of record.", "Compatibility: perfect. Subject reclassified as H.S.C. property. End of record."));

            // H01: in Marchetti's case in the hotel penthouse, the "missing component" (mission 38).
            Add(new MemoryRecord
            {
                id = TestFacility, label = "HSC TEST FACILITY 9", title = "The Incident", itemKey = "Chip_TestFacility",
                blurb = "A recovered recording from an HSC testing facility, and a newspaper clipping folded around it.",
                accent = new Color(1f, 0.35f, 0.3f),
            }
            .L(Speaker.Technician, "HSC Testing Facility Nine. Subject zero zero zero two, combat trial forty-one.", "H.S.C. Testing Facility Nine. Subject zero zero zero two, combat trial forty-one.")
            .L(Speaker.Technician, "Power output climbing. Two hundred percent. Three hundred.")
            .L(Speaker.Daughter, "Make it stop! I can't control it! Where's my dad? Where is he?")
            .L(Speaker.Technician, "She's remembering. The suppression isn't holding. Shut her down. Shut her down!")
            .L(Speaker.News, "Breaking news from Helix City. An explosion at an HSC testing facility has left no survivors.", "Breaking news from Helix City. An explosion at an H.S.C. testing facility has left no survivors.")
            .L(Speaker.News, "HSC says a rogue cyborg is responsible, and urges citizens to stay indoors.", "H.S.C. says a rogue cyborg is responsible, and urges citizens to stay indoors.")
            .L(Speaker.Kalisky, "Double the emotional suppression. Wipe her memory every week, the same as his. And find her before anyone else does."));

            // The END route: from her wrist, after the rooftop.
            Add(new MemoryRecord
            {
                id = Her, label = "HSC-MED-0002 // BACKUP", title = "Her", itemKey = "Chip_Her",
                blurb = "Her personality backup, still warm. Forty-one percent intact. Restoration is possible.",
                accent = new Color(1f, 0.55f, 0.8f),
            }
            .L(Speaker.Child, "Daddy, what's his name?")
            .L(Speaker.Father, "That's up to you. He's yours now.")
            .L(Speaker.Child, "Then he's Teddy. Teddy the bear.")
            .L(Speaker.Father, "Every night I come home to you. Every single night. That's a promise.")
            .L(Speaker.Daughter, "If you're hearing this, they took everything else. I hid this part. I hid you.")
            .L(Speaker.Daughter, "Dad... find a way to bring me back.")
            .L(Speaker.System, "Personality backup HSC-MED-0002. Integrity forty-one percent. Restoration possible.", "Personality backup, H.S.C. Med, zero zero zero two. Integrity forty-one percent. Restoration possible."));

            // The SPARE route: from his wrist, after HSC shut him down.
            Add(new MemoryRecord
            {
                id = Him, label = "HSC-MED-0001 // BACKUP", title = "Him", itemKey = "Chip_Him",
                blurb = "Your father's personality backup. Thirty-eight percent intact. Restoration is possible.",
                accent = new Color(0.45f, 0.7f, 1f),
            }
            .L(Speaker.Child, "Your tie's crooked again, Daddy.")
            .L(Speaker.Father, "It's always crooked. That's why I need you.")
            .L(Speaker.Father, "Whatever happens, you hold on to Teddy, okay? He keeps you brave when I can't.")
            .L(Speaker.FatherCyborg, "If you're hearing this... I'm sorry. They made me forget you. Every week, a little more.")
            .L(Speaker.FatherCyborg, "But I found you. I found you, bug. Now find a way to bring me back.")
            .L(Speaker.System, "Personality backup HSC-MED-0001. Integrity thirty-eight percent. Restoration possible.", "Personality backup, H.S.C. Med, zero zero zero one. Integrity thirty-eight percent. Restoration possible."));

            // ---------------- the chips on the way through Downtown, the Subs, the Slums and the Rich district

            // Mission 1, the emergency at HSC Medical: the maintenance log on the ward terminal.
            Add(new MemoryRecord
            {
                id = WipeLog, label = "HSC MEDICAL // MAINTENANCE LOG", title = "Weekly Maintenance", itemKey = "Chip_WipeLog",
                blurb = "The hospital's log of the weekly \"maintenance\": two hundred and eight sessions, and the same dream every time.",
                accent = new Color(0.4f, 0.95f, 0.9f),
            }
            .L(Speaker.System, "Neural maintenance log. Subject HSC-MED-0001. Session two hundred and eight.", "Neural maintenance log. Subject, H.S.C. Med, zero zero zero one. Session two hundred and eight.")
            .L(Speaker.Nurse, "He's awake, doctor. He keeps asking about a girl. Someone he calls bug.")
            .L(Speaker.FatherCyborg, "She was in the car with me. Where is she? Somebody tell me where she is!")
            .L(Speaker.Kalisky, "The same dream as last week. And the week before. Wipe it.")
            .L(Speaker.Nurse, "And the bear? He holds on to it in his sleep.")
            .L(Speaker.Kalisky, "Leave it by the bed. Something familiar keeps them calm, and calm units work harder.")
            .L(Speaker.System, "Memory wipe complete. Next session in seven days."));

            // Mission 5, the rally tape: the unknown caller wants it out of HSC's archive.
            Add(new MemoryRecord
            {
                id = Stalbert3026, label = "BROADCAST ARCHIVE // NOV 3026", title = "The Rally Tape", itemKey = "Chip_Stalbert3026",
                blurb = "The full broadcast of Stalbert's rally, November 3026. Every other copy is missing its last minute.",
                accent = new Color(1f, 0.8f, 0.35f),
            }
            .L(Speaker.News, "Live from Helix Square, November 3026. The crowd tonight is the largest this city has ever seen.", "Live from Helix Square, November, thirty twenty-six. The crowd tonight is the largest this city has ever seen.")
            .L(Speaker.Stalbert, "They will tell you a Synth is only a machine. That a cyborg is a weapon that outlived its war.")
            .L(Speaker.Stalbert, "Regardless of whether we were born, built, augmented, or assembled, we deserve the right to determine who we are and how we exist.")
            .L(Speaker.Stalbert, "No company will ever own a mind. Not a Synth's, not a soldier's, not a child's. Not while I stand here.")
            .L(Speaker.Hsc, "This broadcast was brought to you by HSC. Here for all your needs.", "This broadcast was brought to you by H.S.C. Here for all your needs.")
            .L(Speaker.Unknown, "Fourteen years later, HSC owns the hospitals, the debts and the minds. They cut his last line from every copy. Not this one.", "Fourteen years later, H.S.C. owns the hospitals, the debts and the minds. They cut his last line from every copy. Not this one."));

            // Mission 10, the pawn shop in the Subs: a home video in the case with the old bear.
            Add(new MemoryRecord
            {
                id = Birthday, label = "HOME VIDEO // HER 7TH BIRTHDAY", title = "Buttons for Eyes", itemKey = "Chip_Birthday",
                blurb = "A home video. A birthday cake, a sewing kit, and a teddy bear that lost its eyes.",
                accent = new Color(1f, 0.7f, 0.4f),
            }
            .L(Speaker.Child, "Daddy, Teddy lost his eyes. Now he can't see me.")
            .L(Speaker.Father, "Then we'll give him new ones. Pass me those two buttons. Hold still, Teddy.")
            .L(Speaker.Child, "Buttons for eyes! He looks so silly.")
            .L(Speaker.Father, "He looks brave. And now he can see you even better. Happy birthday, bug. Seven whole years.")
            .L(Speaker.Child, "Will you be home for my next birthday too?")
            .L(Speaker.Father, "Every single one. Now make a wish."));

            // Mission 13, Signal Fire: what the transmitters were sending before you burned them.
            Add(new MemoryRecord
            {
                id = FreeSynth, label = "PIRATE SIGNAL // 77.7", title = "Free Synth Signal", itemKey = "Chip_FreeSynth",
                blurb = "A recording of the pirate broadcast from the transmitters you destroyed in the Subs.",
                accent = new Color(0.78f, 0.6f, 1f),
            }
            .L(Speaker.Unknown, "This is the Free Synth Signal. If you can hear this, you are not property, whatever they told you.")
            .L(Speaker.Unknown, "HSC decommissions the cyborgs who fought its wars, strips them for parts, and sells the parts back to its hospitals.", "H.S.C. decommissions the cyborgs who fought its wars, strips them for parts, and sells the parts back to its hospitals.")
            .L(Speaker.Unknown, "To the hunters on their leash: we know they wipe you every week. Ask yourself who you were before the debt.")
            .L(Speaker.Hsc, "This frequency is unlicensed. Citizens who receive it should report to their nearest HSC office.", "This frequency is unlicensed. Citizens who receive it should report to their nearest H.S.C. office.")
            .L(Speaker.Unknown, "They burn our towers. We build more. And one day, we bring theirs down.")
            .L(Speaker.System, "Signal lost."));

            // Mission 14, the medical-card forger's files: your own invoice, next to what a card would have cost.
            Add(new MemoryRecord
            {
                id = TheBill, label = "HSC BILLING // INVOICE 0001", title = "The Bill", itemKey = "Chip_TheBill",
                blurb = "Your itemised invoice from HSC Medical Billing, filed beside a forged medical card worth two hundred credits.",
                accent = new Color(1f, 0.3f, 0.35f),
            }
            .L(Speaker.System, "HSC Medical Billing. Patient HSC-MED-0001. Itemised invoice.", "H.S.C. Medical Billing. Patient, H.S.C. Med, zero zero zero one. Itemised invoice.")
            .L(Speaker.System, "Cybernetic reconstruction, sixty-one million. Neural lattice, twenty-two million. Ocular implants, nine million. Weekly maintenance, eight million.")
            .L(Speaker.Collector, "One hundred million. And the interest compounds weekly. Just like your memory.")
            .L(Speaker.FatherCyborg, "I never signed anything. I was dying on the road.")
            .L(Speaker.Collector, "No medical card, no consent required. You belong to the company until the balance reads zero.")
            .L(Speaker.Narrator, "A medical card costs two hundred credits. There wasn't one in the car."));

            // Mission 23, the old flat above the laundromat in the Slums.
            Add(new MemoryRecord
            {
                id = Home, label = "HOME CAM // FLAT 4B", title = "Above the Laundromat", itemKey = "Chip_Home",
                blurb = "The home camera of a small flat above a Slums laundromat. Rain, the washing machines, and the two of you.",
                accent = new Color(1f, 0.75f, 0.45f),
            }
            .L(Speaker.Child, "Daddy, the washing machines are singing again.")
            .L(Speaker.Father, "That's the laundromat downstairs, bug. I grew up listening to that song. It means everybody has clean clothes tomorrow.")
            .L(Speaker.Child, "Are we going to live here forever?")
            .L(Speaker.Father, "Not forever. One day I'll get us out of the Slums. Somewhere with a window that looks at the sky.")
            .L(Speaker.Child, "I like this window. It has us in it.")
            .L(Speaker.Father, "Yeah. Me too.")
            .L(Speaker.System, "Residence 4B. Lease terminated. Tenants: deceased. Belongings: claimed by HSC.", "Residence four B. Lease terminated. Tenants: deceased. Belongings: claimed by H.S.C."));

            // Mission 25, the scrapyard: Rustjaw's black box.
            Add(new MemoryRecord
            {
                id = Decommissioned, label = "WAR FRAME RJ-7 // BLACK BOX", title = "Decommissioned", itemKey = "Chip_Decommissioned",
                blurb = "The black box of the war frame the scrappers call Rustjaw: the day HSC decommissioned him.",
                accent = new Color(0.95f, 0.55f, 0.3f),
            }
            .L(Speaker.Technician, "War frame RJ-7. Eleven years of frontline service. Status: obsolete. Begin decommissioning.", "War frame, R J seven. Eleven years of frontline service. Status: obsolete. Begin decommissioning.")
            .L(Speaker.Relic, "I held the river crossing for nine days. Nine. I don't need much. Give me a job. Give me a reason.")
            .L(Speaker.Technician, "There's no war left, soldier. Strip the arms and the optics for hospital stock.")
            .L(Speaker.Relic, "Who gets them? Who gets my arms?")
            .L(Speaker.Technician, "Some crash victim with no card. HSC reconditions everything.", "Some crash victim with no card. H.S.C. reconditions everything.")
            .L(Speaker.System, "Part RJ-7, left arm. Reconditioned. Current owner: HSC-MED-0001.", "Part, R J seven, left arm. Reconditioned. Current owner: H.S.C. Med, zero zero zero one."));

            // Mission 27, the back-room clinic: the last log of a hunter like you.
            Add(new MemoryRecord
            {
                id = Hunter0417, label = "HUNTER 0417 // PERSONAL LOG", title = "Hunter 0417", itemKey = "Chip_Hunter0417",
                blurb = "The personal log of another HSC debt hunter, pulled from what the ghouls left of him.",
                accent = new Color(0.85f, 0.82f, 0.62f),
            }
            .L(Speaker.Hunter, "Hunter zero four one seven, personal log. Week three hundred and twelve.")
            .L(Speaker.Hunter, "There's a photo in my boot. A boy, maybe six. I don't know him. I think I'm supposed to.")
            .L(Speaker.Hunter, "I wrote his name on my arm before maintenance. When I woke up, they'd sanded it off.")
            .L(Speaker.Hunter, "Six years of bounties, and the balance went up. It only ever goes up.")
            .L(Speaker.Collector, "Hunter 0417, your contract has been terminated. Please remain still.", "Hunter zero four one seven, your contract has been terminated. Please remain still.")
            .L(Speaker.System, "Unit 0417 deactivated. Outstanding balance transferred to next of kin.", "Unit zero four one seven deactivated. Outstanding balance transferred to next of kin."));

            // Mission 30, the watchmaker in the Rich district: the family's gold watch.
            Add(new MemoryRecord
            {
                id = TheWatch, label = "WATCHMAKER // CASE 0001-7", title = "The Watch", itemKey = "Chip_TheWatch",
                blurb = "A family's only gold watch, a promise, and the receipt for what HSC sold it for.",
                accent = new Color(1f, 0.82f, 0.4f),
            }
            .L(Speaker.Child, "It's ticking, Daddy. Like it has a heart.")
            .L(Speaker.Father, "It was your grandpa's. The only gold anyone in our family ever owned.")
            .L(Speaker.Father, "He wound it every morning, even when there was no work to go to. He said time is the one thing they can't repossess.")
            .L(Speaker.Child, "Can I have it when I'm big?")
            .L(Speaker.Father, "When you're big. Until then I'll keep it wound for you. Every morning.")
            .L(Speaker.System, "Patient effects, HSC-MED-0001, item seven: one gold watch. Sold. Credited to the patient's balance: four hundred credits.", "Patient effects, H.S.C. Med, zero zero zero one, item seven: one gold watch. Sold. Credited to the patient's balance: four hundred credits."));

            // Mission 33, the Glass Tower lab: the trial before the one that went wrong.
            Add(new MemoryRecord
            {
                id = Trial40, label = "HSC TEST FACILITY 9 // TRIAL 40", title = "Trial Forty", itemKey = "Chip_Trial40",
                blurb = "Combat trial forty: subject 0002 against three decommissioned frames, one week before the incident.",
                accent = new Color(1f, 0.45f, 0.75f),
            }
            .L(Speaker.Technician, "Combat trial forty. Subject zero zero zero two against three decommissioned frames.")
            .L(Speaker.Kalisky, "Watch her. No hesitation. No fear. That is what perfect compatibility looks like.")
            .L(Speaker.Daughter, "Are they people? They look scared.")
            .L(Speaker.Kalisky, "They're property. As are you. Proceed.")
            .L(Speaker.Daughter, "I don't want to. Please. I want to go home.")
            .L(Speaker.System, "Emotional suppression increased. Compliance: one hundred percent.")
            .L(Speaker.Kalisky, "Good. Next week, we try her against something that fights back."));

            // Mission 37, Kalisky's office: his private notes. The crash was never an accident.
            Add(new MemoryRecord
            {
                id = Orchestrated, label = "DR. KALISKY // PRIVATE NOTES", title = "Orchestrated", itemKey = "Chip_Orchestrated",
                blurb = "Dr. Kalisky's private dictation on Project Helix. The crash was planned.",
                accent = new Color(0.5f, 1f, 0.7f),
            }
            .L(Speaker.Kalisky, "Private notes, Project Helix compatibility trials. We need a parent and a child. Bonded. No medical plan. No one to ask questions.")
            .L(Speaker.Technician, "Candidates in the Slums. A father and one daughter, in the flat above the laundromat. No cards on file.")
            .L(Speaker.Kalisky, "Route an autonomous freight truck along their drive home. Wipe its driver profile. It must look like an accident.")
            .L(Speaker.Technician, "And if neither of them survives the crash?")
            .L(Speaker.Kalisky, "Then we find another family. There is always another family.")
            .L(Speaker.Kalisky, "File it under accident. File everything under accident.")
            .L(Speaker.System, "Document reclassified: accident."));
        }

        /// <summary>Every memory line, for baking (Tools ▸ Voices ▸ Bake Voice Lines).</summary>
        [VoiceScript]
        static IEnumerable<ScriptedLine> Script()
        {
            foreach (var r in All)
                foreach (var l in r.lines)
                    yield return new ScriptedLine(l.who == Speaker.FatherCyborg ? VoiceCast.Player : VoiceOf(l.who), l.text, l.spoken, "Memory chip: " + r.title);
        }
    }
}
