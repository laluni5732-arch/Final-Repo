using System.Collections.Generic;
using UnityEngine;

namespace Voices
{
    /// <summary>
    /// Everybody's voice in one place. Each character has their own voice (a Kokoro voice or a blend of two, a speed,
    /// and how it's played back), and their own folder of audio files under Assets/Voices/Resources/VoiceLines.
    ///
    /// To change how a character sounds: edit their line here and run Tools ▸ Voices ▸ Rebake Character Voice (or
    /// replace their audio files by hand: see Assets/Voices/README.md).
    ///
    /// Kokoro voices: af_* American women (heart, bella, nicole, sarah, sky, nova, kore, aoede, alloy, jessica, river),
    /// am_* American men (michael, fenrir, puck, onyx, echo, eric, liam, santa, adam), bf_* British women (emma,
    /// isabella, alice, lily), bm_* British men (george, fable, lewis, daniel). Blend: "am_onyx*0.6+bm_george*0.4".
    /// </summary>
    public static class VoiceCast
    {
        static VoiceProfile V(string id, string folder, string neural, float speed, bool female, float playback = 1f, VoiceFx fx = VoiceFx.None,
                              float volume = 1f, int fallbackPitch = 0) =>
            new VoiceProfile(id, folder, neural, speed, female, playback, fx, volume, 0, fallbackPitch);

        // ------------------------------------------------------------------ story

        /// <summary>The narrator of the films: a deep, unhurried storyteller.</summary>
        public static readonly VoiceProfile Narrator = V("narrator", "Narrator", "am_onyx*0.5+bm_george*0.5", 0.9f, false, fallbackPitch: -18);
        /// <summary>Malik "AI" Stalbert at the 3026 rally (big hall, measured, warm).</summary>
        public static readonly VoiceProfile Stalbert = V("stalbert", "Malik Stalbert", "am_michael*0.6+am_echo*0.4", 0.9f, false, fx: VoiceFx.Hall, fallbackPitch: -6);
        /// <summary>HSC's corporate announcer (bright, synthetic, cheerful).</summary>
        public static readonly VoiceProfile HscAnnouncer = V("hsc-announcer", "HSC Announcer", "af_nova*0.6+af_bella*0.4", 1f, true, fx: VoiceFx.Hologram, fallbackPitch: 8);
        /// <summary>Dr. Kalisky, the HSC surgeon (precise, cold).</summary>
        public static readonly VoiceProfile DrKalisky = V("dr-kalisky", "Dr Kalisky", "bm_fable*0.6+bm_daniel*0.4", 0.96f, false, fallbackPitch: 4);
        /// <summary>The nurse in the operating theatre.</summary>
        public static readonly VoiceProfile Nurse = V("nurse", "Nurse", "af_sarah*0.6+af_heart*0.4", 1.04f, true, fallbackPitch: 6);
        /// <summary>The Collector: HSC's handler (smooth, slow, threatening). Heard over the armband most of the time.</summary>
        public static readonly VoiceProfile Collector = V("collector", "The Collector", "bm_lewis*0.7+bm_george*0.3", 0.88f, false, 0.97f, fallbackPitch: -26);
        /// <summary>The armband's system voice (boot-up, tutorial prompts).</summary>
        public static readonly VoiceProfile System = V("nexus-os", "HSC Neural OS", "af_kore*0.55+af_alloy*0.45", 1f, true, fx: VoiceFx.Robot, volume: 0.9f, fallbackPitch: 2);
        /// <summary>The daughter: HSC-MED-0002 (a young woman, clear; a faint machine edge since the reconstruction).</summary>
        public static readonly VoiceProfile Daughter = V("daughter", "Daughter", "af_heart*0.55+af_sky*0.45", 1f, true, fx: VoiceFx.Cyborg, volume: 0.95f, fallbackPitch: 14);
        /// <summary>The daughter as a little girl (the memories from before the crash).</summary>
        public static readonly VoiceProfile DaughterChild = V("daughter-child", "Daughter (child)", "af_sky*0.7+af_nova*0.3", 0.82f, true, 1.3f, fallbackPitch: 30);
        /// <summary>HSC dispatch on the armband (contracts, bounty news).</summary>
        public static readonly VoiceProfile HscDispatch = V("hsc-dispatch", "HSC Dispatch", "bf_emma*0.65+bf_isabella*0.35", 1.05f, true, fx: VoiceFx.Radio, fallbackPitch: -4);
        /// <summary>Officer Dana Reyes, Helix PD's HSC liaison (firm, tired).</summary>
        public static readonly VoiceProfile Reyes = V("officer-reyes", "Officer Reyes", "af_aoede*0.6+af_kore*0.4", 1.03f, true, fallbackPitch: -4);
        /// <summary>Juno, who knew the hero before (warm, wary).</summary>
        public static readonly VoiceProfile Juno = V("juno", "Juno", "bf_lily*0.6+bf_alice*0.4", 0.98f, true, fallbackPitch: 2);
        /// <summary>The free-synth underground's caller (no caller ID).</summary>
        public static readonly VoiceProfile UnknownCaller = V("unknown-caller", "Unknown Caller", "am_echo*0.6+am_eric*0.4", 0.94f, false, fx: VoiceFx.Robot, fallbackPitch: -10);
        /// <summary>An HSC technician (memory chips).</summary>
        public static readonly VoiceProfile Technician = V("hsc-technician", "HSC Technician", "am_eric*0.6+am_liam*0.4", 1.05f, false, fx: VoiceFx.Radio, fallbackPitch: 6);
        /// <summary>The newsreader (memory chips, broadcasts).</summary>
        public static readonly VoiceProfile Newsreader = V("newsreader", "Newsreader", "af_alloy*0.5+af_sarah*0.5", 1.05f, true, fx: VoiceFx.Radio, fallbackPitch: 4);
        /// <summary>The emergency services AI.</summary>
        public static readonly VoiceProfile EmergencyAi = V("emergency-ai", "Emergency AI", "af_alloy*0.7+af_jessica*0.3", 1.08f, true, fx: VoiceFx.Robot | VoiceFx.Radio, fallbackPitch: -2);
        /// <summary>Hunter 0417, another debt hunter, in his last log.</summary>
        public static readonly VoiceProfile Hunter0417 = V("hunter-0417", "Hunter 0417", "am_onyx*0.6+am_michael*0.4", 0.92f, false, fx: VoiceFx.Cyborg | VoiceFx.Radio, fallbackPitch: -16);
        /// <summary>RJ-7, a decommissioned war frame (the scrapyard's black box).</summary>
        public static readonly VoiceProfile WarFrame = V("war-frame-rj7", "War Frame RJ-7", "am_onyx*0.7+am_fenrir*0.3", 0.95f, false, 0.86f, VoiceFx.Robot | VoiceFx.Helmet, fallbackPitch: -30);
        /// <summary>The drunk old hunter outside the bar (the beer side quest).</summary>
        public static readonly VoiceProfile Drunk = V("drunk", "Drunk Old Hunter", "am_santa*0.55+am_michael*0.45", 0.82f, false, 0.95f, fallbackPitch: -14);

        // ------------------------------------------------------------------ the hero (whoever was picked)

        /// <summary>The soldier, HSC-MED-0001: the father (gruff, worn; a faint machine edge since the reconstruction).</summary>
        public static readonly VoiceProfile HeroSoldier = V("hero-soldier", "Hero - Soldier", "am_michael*0.55+am_fenrir*0.45", 0.95f, false, fx: VoiceFx.Cyborg, fallbackPitch: -12);
        /// <summary>Doozey, the goblin tinkerer (quick, scrappy, a little nasal).</summary>
        public static readonly VoiceProfile HeroDoozey = V("hero-doozey", "Hero - Doozey", "am_puck*0.75+am_echo*0.25", 0.98f, false, 1.1f, VoiceFx.Cyborg, fallbackPitch: 10);
        /// <summary>Vampier A Lush, the ancient pale enforcer (slow, deep, old-world).</summary>
        public static readonly VoiceProfile HeroVampier = V("hero-vampier-a-lush", "Hero - Vampier A Lush", "bm_daniel*0.5+am_onyx*0.5", 0.85f, false, 0.9f, VoiceFx.Cyborg, fallbackPitch: -24);
        /// <summary>Mousey, the little shadow (light, fast, soft).</summary>
        public static readonly VoiceProfile HeroMousey = V("hero-mousey", "Hero - Mousey", "am_liam*0.6+am_puck*0.4", 0.96f, false, 1.14f, VoiceFx.Cyborg, fallbackPitch: 16);

        /// <summary>Set while baking: whose hero lines to collect (null = the played character).</summary>
        public static string BakeHeroId;

        /// <summary>The played character's id (null before anyone is picked).</summary>
        public static string CurrentHeroId
        {
            get
            {
                if (!string.IsNullOrEmpty(BakeHeroId)) return BakeHeroId;
                var pc = Characters.PlayerCharacter.Local;
                return pc != null && pc.Definition != null ? pc.Definition.Id : null;
            }
        }

        /// <summary>A playable character's voice by character id (the soldier for anyone unknown).</summary>
        public static VoiceProfile Hero(string characterId)
        {
            switch (characterId)
            {
                case "doozey": return HeroDoozey;
                case "vampier-a-lush": return HeroVampier;
                case "mousey": return HeroMousey;
                case "daughter": return Daughter;
                default: return HeroSoldier;
            }
        }

        /// <summary>The hero's voice before the crash (no machine edge). The daughter's father is the soldier.</summary>
        public static VoiceProfile HeroHuman(string characterId) =>
            (characterId == "daughter" ? HeroSoldier : Hero(characterId)).Without(VoiceFx.Cyborg);

        /// <summary>The player's own voice (the lines they say in cutscenes and calls): the picked character's.</summary>
        public static VoiceProfile Player => Hero(CurrentHeroId);

        /// <summary>The father before the crash: the picked character without the machine edge.</summary>
        public static VoiceProfile FatherHuman => HeroHuman(CurrentHeroId);

        /// <summary>Every playable character's voice, by character id (the baker makes the hero lines for each).</summary>
        public static readonly string[] HeroIds = { "soldier", "doozey", "vampier-a-lush", "mousey", "daughter" };

        // ------------------------------------------------------------------ bosses and story enemies

        static readonly Dictionary<string, VoiceProfile> Bosses = new Dictionary<string, VoiceProfile>
        {
            // HSC bounty board
            ["alienblue"] = V("boss-alienblue", "Boss - Alien Blue", "af_sky*0.6+af_nova*0.4", 0.95f, true, 1.12f, VoiceFx.Robot, fallbackPitch: 24),
            ["alienblack"] = V("boss-alienblack", "Boss - Alien Black", "am_puck*0.6+am_echo*0.4", 1.02f, false, 1.06f, VoiceFx.Robot | VoiceFx.Hologram, fallbackPitch: 18),
            ["lowman"] = V("boss-lowman", "Boss - Lowman", "am_liam*0.6+am_eric*0.4", 1.08f, false, fx: VoiceFx.Helmet, fallbackPitch: -8),
            ["mutant"] = V("boss-mutant", "Boss - Mutant", "am_onyx*0.7+am_fenrir*0.3", 1f, false, 0.78f, VoiceFx.Monster, fallbackPitch: -30),
            ["spartan"] = V("boss-spartan", "Boss - Spartan", "am_fenrir*0.7+am_michael*0.3", 0.92f, false, 0.94f, VoiceFx.Helmet, fallbackPitch: -20),
            ["warrok"] = V("boss-warrok", "Boss - Warrok", "am_fenrir*0.6+am_onyx*0.4", 1.05f, false, 0.72f, VoiceFx.Monster, fallbackPitch: -36),
            ["businessman"] = V("boss-businessman", "Boss - Businessman", "bm_george*0.5+bm_daniel*0.5", 0.95f, false, fallbackPitch: -4),
            ["cyborgkatana"] = V("boss-cyborgkatana", "Boss - Cyborg Katana", "af_kore*0.6+af_jessica*0.4", 0.97f, true, 0.98f, VoiceFx.Robot, fallbackPitch: -12),
            ["mordred"] = V("boss-mordred", "Boss - Mordred", "bm_lewis*0.6+am_onyx*0.4", 1.05f, false, 0.7f, VoiceFx.Robot | VoiceFx.Monster, fallbackPitch: -40),
            // story bosses
            ["storydroid"] = V("boss-storydroid", "Enemy - Med Droid", "af_alloy*0.6+af_nova*0.4", 1f, true, fx: VoiceFx.Robot, fallbackPitch: 10),
            ["storyrook"] = V("boss-storyrook", "Boss - Rook", "am_onyx*0.5+am_michael*0.5", 0.9f, false, 0.95f, fallbackPitch: -24),
            ["storymarchetti"] = V("boss-storymarchetti", "Boss - Silvio Marchetti", "bm_daniel*0.6+bm_fable*0.4", 0.94f, false, fx: VoiceFx.Hall, fallbackPitch: -6),
            ["bosskade7"] = V("boss-kade7", "Boss - Sergeant Kade-7", "am_fenrir*0.6+am_michael*0.4", 0.92f, false, 0.96f, VoiceFx.Cyborg | VoiceFx.Helmet, fallbackPitch: -18),
            ["bossmoss"] = V("boss-moss", "Boss - Archivist Moss", "bm_fable*0.5+bm_george*0.5", 0.95f, false, fallbackPitch: -2),
            ["bosspike"] = V("boss-pike", "Boss - Wendell Pike", "am_onyx*0.6+am_eric*0.4", 0.95f, false, 0.97f, fallbackPitch: -16),
            ["bosslacey"] = V("boss-lacey", "Boss - Mr Lacey", "bm_daniel*0.7+bm_lewis*0.3", 1f, false, fallbackPitch: 0),
            ["bossimpostor"] = V("boss-impostor", "Boss - The Impostor", "am_michael*0.4+am_puck*0.6", 0.98f, false, fx: VoiceFx.Cyborg, fallbackPitch: -10),
            ["bossinkjet"] = V("boss-inkjet", "Boss - Inkjet Lu", "af_jessica*0.6+af_sky*0.4", 1.06f, true, fallbackPitch: 8),
            ["bossmolly"] = V("boss-molly", "Boss - Iron Molly", "af_jessica*0.5+af_river*0.5", 0.98f, true, 0.94f, fallbackPitch: -8),
            ["bossvex"] = V("boss-vex", "Boss - Vex", "am_puck*0.5+am_liam*0.5", 1.12f, false, fallbackPitch: 8),
            ["bosssugar"] = V("boss-sugar", "Boss - Sugar Malloy", "am_santa*0.4+am_onyx*0.6", 0.95f, false, fallbackPitch: -14),
            ["bosstomas"] = V("boss-tomas", "Boss - Tomas Vale", "am_eric*0.5+am_michael*0.5", 0.98f, false, fallbackPitch: -4),
            ["bossrustjaw"] = V("boss-rustjaw", "Boss - Rustjaw", "am_onyx*0.8+am_fenrir*0.2", 1f, false, 0.8f, VoiceFx.Robot | VoiceFx.Monster, fallbackPitch: -36),
            ["bossronin"] = V("boss-ronin", "Boss - Ronin", "am_fenrir*0.6+bm_george*0.4", 0.9f, false, 0.96f, VoiceFx.Robot, fallbackPitch: -14),
            ["bosscrane"] = V("boss-crane", "Boss - Percival Crane", "bm_fable*0.6+am_echo*0.4", 1.04f, false, fallbackPitch: 4),
            ["bosssloane"] = V("boss-sloane", "Boss - Sloane", "af_nicole*0.5+bf_isabella*0.5", 0.98f, true, fallbackPitch: -2),
            ["bossauctioneer"] = V("boss-auctioneer", "Boss - The Auctioneer", "am_eric*0.7+am_puck*0.3", 1.12f, false, fx: VoiceFx.Hall, fallbackPitch: 2),
            ["bosshale"] = V("boss-hale", "Boss - Commander Hale", "am_michael*0.5+am_onyx*0.5", 0.95f, false, fx: VoiceFx.Helmet, fallbackPitch: -16),
            ["bosswarden"] = V("boss-warden", "Boss - HSC Warden Unit", "am_echo*0.7+af_alloy*0.3", 0.95f, false, fx: VoiceFx.Robot, fallbackPitch: -10),
            ["bosshk"] = V("boss-hunterkiller", "Boss - HSC Hunter-Killer", "am_fenrir*0.7+am_echo*0.3", 0.88f, false, 0.92f, VoiceFx.Robot, fallbackPitch: -22),
        };

        /// <summary>Faceless enemies: a few men and women so a room of them doesn't sound like one person.</summary>
        static readonly VoiceProfile[] GruntMen =
        {
            V("grunt-man-1", "Enemy - Man 1", "am_eric*0.7+am_liam*0.3", 1.05f, false, fallbackPitch: -6),
            V("grunt-man-2", "Enemy - Man 2", "am_onyx*0.5+am_puck*0.5", 1f, false, fallbackPitch: -14),
            V("grunt-man-3", "Enemy - Man 3", "bm_daniel*0.5+am_echo*0.5", 1.02f, false, fallbackPitch: -2),
        };
        static readonly VoiceProfile[] GruntWomen =
        {
            V("grunt-woman-1", "Enemy - Woman 1", "af_jessica*0.7+af_kore*0.3", 1.05f, true, fallbackPitch: -2),
            V("grunt-woman-2", "Enemy - Woman 2", "af_river*0.6+af_nova*0.4", 1.03f, true, fallbackPitch: 4),
        };
        static readonly VoiceProfile GruntMachine = V("grunt-machine", "Enemy - War Relic", "am_echo*0.6+am_onyx*0.4", 0.9f, false, 0.92f, VoiceFx.Robot | VoiceFx.Helmet, fallbackPitch: -20);
        static readonly VoiceProfile Brute = V("boss-generic", "Boss - Generic Brute", "am_fenrir*0.6+am_onyx*0.4", 1f, false, 0.9f, VoiceFx.Monster, fallbackPitch: -22);

        /// <summary>
        /// A bounty target's / story enemy's voice by its id. Named ones have their own; faceless story enemies get one of
        /// the enemy voices for their gender (<paramref name="variant"/> picks which, so a room has a few).
        /// </summary>
        public static VoiceProfile Boss(string bountyId, bool female = false, int variant = 0)
        {
            string s = Slug(bountyId);
            if (s == "daughter") return Daughter;
            if (Bosses.TryGetValue(s, out var p)) return p;
            switch (s)
            {
                case "storyrelic": return GruntMachine;
                case "storyhologram": return Bosses["bossronin"].With(VoiceFx.Hologram);
                case "storyguard": return Grunt(female, variant).With(VoiceFx.Helmet);
            }
            if (s.StartsWith("story")) return Grunt(female, variant);
            return Brute;
        }

        static VoiceProfile Grunt(bool female, int variant)
        {
            var set = female ? GruntWomen : GruntMen;
            return set[Mathf.Abs(variant) % set.Length];
        }

        /// <summary>The men and women of faceless crews (for baking).</summary>
        public static IEnumerable<VoiceProfile> CrewVoices
        {
            get { foreach (var v in GruntMen) yield return v; foreach (var v in GruntWomen) yield return v; }
        }

        /// <summary>Every enemy voice that speaks the shared enemy lines (for baking).</summary>
        public static IEnumerable<VoiceProfile> FacelessEnemyVoices
        {
            get
            {
                foreach (var v in GruntMen) yield return v;
                foreach (var v in GruntWomen) yield return v;
                yield return GruntMachine;
                yield return Bosses["bossronin"];
                yield return Brute;
            }
        }

        /// <summary>The named story bosses that share the generic boss lines (for baking).</summary>
        public static IEnumerable<VoiceProfile> NamedStoryBossVoices
        {
            get { foreach (var kv in Bosses) if (kv.Key.StartsWith("boss")) yield return kv.Value; }
        }

        // ------------------------------------------------------------------ city people

        /// <summary>The city's voices for staff, shopkeepers and salespeople: each person gets one for their gender.</summary>
        static readonly VoiceProfile[] CityMen =
        {
            V("city-man-1", "City - Man 1", "am_michael*0.8+am_eric*0.2", 1f, false, fallbackPitch: -4),
            V("city-man-2", "City - Man 2", "am_liam*0.6+am_puck*0.4", 1.04f, false, fallbackPitch: 4),
            V("city-man-3", "City - Man 3", "bm_george*0.7+bm_daniel*0.3", 0.98f, false, fallbackPitch: -8),
            V("city-man-4", "City - Man 4", "am_eric*0.6+am_fenrir*0.4", 1f, false, fallbackPitch: -12),
        };
        static readonly VoiceProfile[] CityWomen =
        {
            V("city-woman-1", "City - Woman 1", "af_heart*0.7+af_sarah*0.3", 1.02f, true, fallbackPitch: 4),
            V("city-woman-2", "City - Woman 2", "af_bella*0.7+af_nova*0.3", 1f, true, fallbackPitch: 2),
            V("city-woman-3", "City - Woman 3", "bf_emma*0.5+bf_lily*0.5", 1f, true, fallbackPitch: 0),
            V("city-woman-4", "City - Woman 4", "af_aoede*0.5+af_river*0.5", 1.04f, true, fallbackPitch: -4),
        };

        /// <summary>The city voices of one gender (null = both), for baking.</summary>
        public static IEnumerable<VoiceProfile> CityVoices(bool? female = null)
        {
            if (female != true) foreach (var v in CityMen) yield return v;
            if (female != false) foreach (var v in CityWomen) yield return v;
        }

        static VoiceProfile City(string name, bool female)
        {
            var set = female ? CityWomen : CityMen;
            return set[Hash(name) % set.Length];
        }

        /// <summary>A member of staff: police, hospital, hotel, casino, jail... <paramref name="role"/> sets the manner.</summary>
        public static VoiceProfile Staff(string name, bool female, StaffRole role)
        {
            if (role == StaffRole.Drunk) return Drunk;
            var p = City(name, female);
            switch (role)
            {
                case StaffRole.Guard: return p.With(VoiceFx.None, 0.97f);
                case StaffRole.Corporate: return p.With(VoiceFx.Hall);
                default: return p;
            }
        }

        /// <summary>A shopkeeper. They're holograms beamed in from elsewhere, so the voice shimmers a little.</summary>
        public static VoiceProfile Shopkeeper(string name, string title) => City(name, false).With(VoiceFx.Hologram);

        /// <summary>The armband version of a voice (everything said over a call).</summary>
        public static VoiceProfile OverArmband(VoiceProfile p) => p == null ? null : p.With(VoiceFx.Radio);

        // ------------------------------------------------------------------ helpers

        public static int Hash(string s)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (char c in s ?? "") h = (h ^ c) * 16777619;
                return (int)(h & 0x7fffffff);
            }
        }

        static string Slug(string s)
        {
            if (string.IsNullOrEmpty(s)) return "x";
            var sb = new System.Text.StringBuilder();
            foreach (char c in s.ToLowerInvariant()) if (char.IsLetterOrDigit(c)) sb.Append(c);
            return sb.Length > 0 ? sb.ToString() : "x";
        }
    }

    /// <summary>The kind of job a member of staff does (how they talk).</summary>
    public enum StaffRole { Generic, Police, Guard, Medical, Clerk, Casino, Drunk, Mechanic, Sales, Corporate }
}
