using System.Collections.Generic;
using System.Text;
using Characters;
using UnityEngine;

namespace Voices;

public static class VoiceCast
{
	public static readonly VoiceProfile Narrator = V("narrator", "Narrator", "am_onyx*0.5+bm_george*0.5", 0.9f, female: false, 1f, VoiceFx.None, 1f, -18);

	public static readonly VoiceProfile Stalbert = V("stalbert", "Malik Stalbert", "am_michael*0.6+am_echo*0.4", 0.9f, female: false, 1f, VoiceFx.Hall, 1f, -6);

	public static readonly VoiceProfile HscAnnouncer = V("hsc-announcer", "HSC Announcer", "af_nova*0.6+af_bella*0.4", 1f, female: true, 1f, VoiceFx.Hologram, 1f, 8);

	public static readonly VoiceProfile DrKalisky = V("dr-kalisky", "Dr Kalisky", "bm_fable*0.6+bm_daniel*0.4", 0.96f, female: false, 1f, VoiceFx.None, 1f, 4);

	public static readonly VoiceProfile Nurse = V("nurse", "Nurse", "af_sarah*0.6+af_heart*0.4", 1.04f, female: true, 1f, VoiceFx.None, 1f, 6);

	public static readonly VoiceProfile Collector = V("collector", "The Collector", "bm_lewis*0.7+bm_george*0.3", 0.88f, female: false, 0.97f, VoiceFx.None, 1f, -26);

	public static readonly VoiceProfile System = V("nexus-os", "HSC Neural OS", "af_kore*0.55+af_alloy*0.45", 1f, female: true, 1f, VoiceFx.Robot, 0.9f, 2);

	public static readonly VoiceProfile Daughter = V("daughter", "Daughter", "af_heart*0.55+af_sky*0.45", 1f, female: true, 1f, VoiceFx.Cyborg, 0.95f, 14);

	public static readonly VoiceProfile DaughterChild = V("daughter-child", "Daughter (child)", "af_sky*0.7+af_nova*0.3", 0.82f, female: true, 1.3f, VoiceFx.None, 1f, 30);

	public static readonly VoiceProfile HscDispatch = V("hsc-dispatch", "HSC Dispatch", "bf_emma*0.65+bf_isabella*0.35", 1.05f, female: true, 1f, VoiceFx.Radio, 1f, -4);

	public static readonly VoiceProfile Reyes = V("officer-reyes", "Officer Reyes", "af_aoede*0.6+af_kore*0.4", 1.03f, female: true, 1f, VoiceFx.None, 1f, -4);

	public static readonly VoiceProfile Juno = V("juno", "Juno", "bf_lily*0.6+bf_alice*0.4", 0.98f, female: true, 1f, VoiceFx.None, 1f, 2);

	public static readonly VoiceProfile UnknownCaller = V("unknown-caller", "Unknown Caller", "am_echo*0.6+am_eric*0.4", 0.94f, female: false, 1f, VoiceFx.Robot, 1f, -10);

	public static readonly VoiceProfile Technician = V("hsc-technician", "HSC Technician", "am_eric*0.6+am_liam*0.4", 1.05f, female: false, 1f, VoiceFx.Radio, 1f, 6);

	public static readonly VoiceProfile Newsreader = V("newsreader", "Newsreader", "af_alloy*0.5+af_sarah*0.5", 1.05f, female: true, 1f, VoiceFx.Radio, 1f, 4);

	public static readonly VoiceProfile EmergencyAi = V("emergency-ai", "Emergency AI", "af_alloy*0.7+af_jessica*0.3", 1.08f, female: true, 1f, VoiceFx.Radio | VoiceFx.Robot, 1f, -2);

	public static readonly VoiceProfile Hunter0417 = V("hunter-0417", "Hunter 0417", "am_onyx*0.6+am_michael*0.4", 0.92f, female: false, 1f, VoiceFx.Radio | VoiceFx.Cyborg, 1f, -16);

	public static readonly VoiceProfile WarFrame = V("war-frame-rj7", "War Frame RJ-7", "am_onyx*0.7+am_fenrir*0.3", 0.95f, female: false, 0.86f, VoiceFx.Robot | VoiceFx.Helmet, 1f, -30);

	public static readonly VoiceProfile Drunk = V("drunk", "Drunk Old Hunter", "am_santa*0.55+am_michael*0.45", 0.82f, female: false, 0.95f, VoiceFx.None, 1f, -14);

	public static readonly VoiceProfile HeroSoldier = V("hero-soldier", "Hero - Soldier", "am_michael*0.55+am_fenrir*0.45", 0.95f, female: false, 1f, VoiceFx.Cyborg, 1f, -12);

	public static readonly VoiceProfile HeroDoozey = V("hero-doozey", "Hero - Doozey", "am_puck*0.75+am_echo*0.25", 0.98f, female: false, 1.1f, VoiceFx.Cyborg, 1f, 10);

	public static readonly VoiceProfile HeroVampier = V("hero-vampier-a-lush", "Hero - Vampier A Lush", "bm_daniel*0.5+am_onyx*0.5", 0.85f, female: false, 0.9f, VoiceFx.Cyborg, 1f, -24);

	public static readonly VoiceProfile HeroMousey = V("hero-mousey", "Hero - Mousey", "am_liam*0.6+am_puck*0.4", 0.96f, female: false, 1.14f, VoiceFx.Cyborg, 1f, 16);

	public static string BakeHeroId;

	public static readonly string[] HeroIds = new string[5] { "soldier", "doozey", "vampier-a-lush", "mousey", "daughter" };

	private static readonly Dictionary<string, VoiceProfile> Bosses = new Dictionary<string, VoiceProfile>
	{
		["alienblue"] = V("boss-alienblue", "Boss - Alien Blue", "af_sky*0.6+af_nova*0.4", 0.95f, female: true, 1.12f, VoiceFx.Robot, 1f, 24),
		["alienblack"] = V("boss-alienblack", "Boss - Alien Black", "am_puck*0.6+am_echo*0.4", 1.02f, female: false, 1.06f, VoiceFx.Hologram | VoiceFx.Robot, 1f, 18),
		["lowman"] = V("boss-lowman", "Boss - Lowman", "am_liam*0.6+am_eric*0.4", 1.08f, female: false, 1f, VoiceFx.Helmet, 1f, -8),
		["mutant"] = V("boss-mutant", "Boss - Mutant", "am_onyx*0.7+am_fenrir*0.3", 1f, female: false, 0.78f, VoiceFx.Monster, 1f, -30),
		["spartan"] = V("boss-spartan", "Boss - Spartan", "am_fenrir*0.7+am_michael*0.3", 0.92f, female: false, 0.94f, VoiceFx.Helmet, 1f, -20),
		["warrok"] = V("boss-warrok", "Boss - Warrok", "am_fenrir*0.6+am_onyx*0.4", 1.05f, female: false, 0.72f, VoiceFx.Monster, 1f, -36),
		["businessman"] = V("boss-businessman", "Boss - Businessman", "bm_george*0.5+bm_daniel*0.5", 0.95f, female: false, 1f, VoiceFx.None, 1f, -4),
		["cyborgkatana"] = V("boss-cyborgkatana", "Boss - Cyborg Katana", "af_kore*0.6+af_jessica*0.4", 0.97f, female: true, 0.98f, VoiceFx.Robot, 1f, -12),
		["mordred"] = V("boss-mordred", "Boss - Mordred", "bm_lewis*0.6+am_onyx*0.4", 1.05f, female: false, 0.7f, VoiceFx.Robot | VoiceFx.Monster, 1f, -40),
		["storydroid"] = V("boss-storydroid", "Enemy - Med Droid", "af_alloy*0.6+af_nova*0.4", 1f, female: true, 1f, VoiceFx.Robot, 1f, 10),
		["storyrook"] = V("boss-storyrook", "Boss - Rook", "am_onyx*0.5+am_michael*0.5", 0.9f, female: false, 0.95f, VoiceFx.None, 1f, -24),
		["storymarchetti"] = V("boss-storymarchetti", "Boss - Silvio Marchetti", "bm_daniel*0.6+bm_fable*0.4", 0.94f, female: false, 1f, VoiceFx.Hall, 1f, -6),
		["bosskade7"] = V("boss-kade7", "Boss - Sergeant Kade-7", "am_fenrir*0.6+am_michael*0.4", 0.92f, female: false, 0.96f, VoiceFx.Helmet | VoiceFx.Cyborg, 1f, -18),
		["bossmoss"] = V("boss-moss", "Boss - Archivist Moss", "bm_fable*0.5+bm_george*0.5", 0.95f, female: false, 1f, VoiceFx.None, 1f, -2),
		["bosspike"] = V("boss-pike", "Boss - Wendell Pike", "am_onyx*0.6+am_eric*0.4", 0.95f, female: false, 0.97f, VoiceFx.None, 1f, -16),
		["bosslacey"] = V("boss-lacey", "Boss - Mr Lacey", "bm_daniel*0.7+bm_lewis*0.3", 1f, female: false),
		["bossimpostor"] = V("boss-impostor", "Boss - The Impostor", "am_michael*0.4+am_puck*0.6", 0.98f, female: false, 1f, VoiceFx.Cyborg, 1f, -10),
		["bossinkjet"] = V("boss-inkjet", "Boss - Inkjet Lu", "af_jessica*0.6+af_sky*0.4", 1.06f, female: true, 1f, VoiceFx.None, 1f, 8),
		["bossmolly"] = V("boss-molly", "Boss - Iron Molly", "af_jessica*0.5+af_river*0.5", 0.98f, female: true, 0.94f, VoiceFx.None, 1f, -8),
		["bossvex"] = V("boss-vex", "Boss - Vex", "am_puck*0.5+am_liam*0.5", 1.12f, female: false, 1f, VoiceFx.None, 1f, 8),
		["bosssugar"] = V("boss-sugar", "Boss - Sugar Malloy", "am_santa*0.4+am_onyx*0.6", 0.95f, female: false, 1f, VoiceFx.None, 1f, -14),
		["bosstomas"] = V("boss-tomas", "Boss - Tomas Vale", "am_eric*0.5+am_michael*0.5", 0.98f, female: false, 1f, VoiceFx.None, 1f, -4),
		["bossrustjaw"] = V("boss-rustjaw", "Boss - Rustjaw", "am_onyx*0.8+am_fenrir*0.2", 1f, female: false, 0.8f, VoiceFx.Robot | VoiceFx.Monster, 1f, -36),
		["bossronin"] = V("boss-ronin", "Boss - Ronin", "am_fenrir*0.6+bm_george*0.4", 0.9f, female: false, 0.96f, VoiceFx.Robot, 1f, -14),
		["bosscrane"] = V("boss-crane", "Boss - Percival Crane", "bm_fable*0.6+am_echo*0.4", 1.04f, female: false, 1f, VoiceFx.None, 1f, 4),
		["bosssloane"] = V("boss-sloane", "Boss - Sloane", "af_nicole*0.5+bf_isabella*0.5", 0.98f, female: true, 1f, VoiceFx.None, 1f, -2),
		["bossauctioneer"] = V("boss-auctioneer", "Boss - The Auctioneer", "am_eric*0.7+am_puck*0.3", 1.12f, female: false, 1f, VoiceFx.Hall, 1f, 2),
		["bosshale"] = V("boss-hale", "Boss - Commander Hale", "am_michael*0.5+am_onyx*0.5", 0.95f, female: false, 1f, VoiceFx.Helmet, 1f, -16),
		["bosswarden"] = V("boss-warden", "Boss - HSC Warden Unit", "am_echo*0.7+af_alloy*0.3", 0.95f, female: false, 1f, VoiceFx.Robot, 1f, -10),
		["bosshk"] = V("boss-hunterkiller", "Boss - HSC Hunter-Killer", "am_fenrir*0.7+am_echo*0.3", 0.88f, female: false, 0.92f, VoiceFx.Robot, 1f, -22)
	};

	private static readonly VoiceProfile[] GruntMen = new VoiceProfile[3]
	{
		V("grunt-man-1", "Enemy - Man 1", "am_eric*0.7+am_liam*0.3", 1.05f, female: false, 1f, VoiceFx.None, 1f, -6),
		V("grunt-man-2", "Enemy - Man 2", "am_onyx*0.5+am_puck*0.5", 1f, female: false, 1f, VoiceFx.None, 1f, -14),
		V("grunt-man-3", "Enemy - Man 3", "bm_daniel*0.5+am_echo*0.5", 1.02f, female: false, 1f, VoiceFx.None, 1f, -2)
	};

	private static readonly VoiceProfile[] GruntWomen = new VoiceProfile[2]
	{
		V("grunt-woman-1", "Enemy - Woman 1", "af_jessica*0.7+af_kore*0.3", 1.05f, female: true, 1f, VoiceFx.None, 1f, -2),
		V("grunt-woman-2", "Enemy - Woman 2", "af_river*0.6+af_nova*0.4", 1.03f, female: true, 1f, VoiceFx.None, 1f, 4)
	};

	private static readonly VoiceProfile GruntMachine = V("grunt-machine", "Enemy - War Relic", "am_echo*0.6+am_onyx*0.4", 0.9f, female: false, 0.92f, VoiceFx.Robot | VoiceFx.Helmet, 1f, -20);

	private static readonly VoiceProfile Brute = V("boss-generic", "Boss - Generic Brute", "am_fenrir*0.6+am_onyx*0.4", 1f, female: false, 0.9f, VoiceFx.Monster, 1f, -22);

	private static readonly VoiceProfile[] CityMen = new VoiceProfile[4]
	{
		V("city-man-1", "City - Man 1", "am_michael*0.8+am_eric*0.2", 1f, female: false, 1f, VoiceFx.None, 1f, -4),
		V("city-man-2", "City - Man 2", "am_liam*0.6+am_puck*0.4", 1.04f, female: false, 1f, VoiceFx.None, 1f, 4),
		V("city-man-3", "City - Man 3", "bm_george*0.7+bm_daniel*0.3", 0.98f, female: false, 1f, VoiceFx.None, 1f, -8),
		V("city-man-4", "City - Man 4", "am_eric*0.6+am_fenrir*0.4", 1f, female: false, 1f, VoiceFx.None, 1f, -12)
	};

	private static readonly VoiceProfile[] CityWomen = new VoiceProfile[4]
	{
		V("city-woman-1", "City - Woman 1", "af_heart*0.7+af_sarah*0.3", 1.02f, female: true, 1f, VoiceFx.None, 1f, 4),
		V("city-woman-2", "City - Woman 2", "af_bella*0.7+af_nova*0.3", 1f, female: true, 1f, VoiceFx.None, 1f, 2),
		V("city-woman-3", "City - Woman 3", "bf_emma*0.5+bf_lily*0.5", 1f, female: true),
		V("city-woman-4", "City - Woman 4", "af_aoede*0.5+af_river*0.5", 1.04f, female: true, 1f, VoiceFx.None, 1f, -4)
	};

	public static string CurrentHeroId
	{
		get
		{
			if (!string.IsNullOrEmpty(BakeHeroId))
			{
				return BakeHeroId;
			}
			PlayerCharacter local = PlayerCharacter.Local;
			if (!(local != null) || !(local.Definition != null))
			{
				return null;
			}
			return local.Definition.Id;
		}
	}

	public static VoiceProfile Player => Hero(CurrentHeroId);

	public static VoiceProfile FatherHuman => HeroHuman(CurrentHeroId);

	public static IEnumerable<VoiceProfile> CrewVoices
	{
		get
		{
			VoiceProfile[] gruntMen = GruntMen;
			for (int i = 0; i < gruntMen.Length; i++)
			{
				yield return gruntMen[i];
			}
			gruntMen = GruntWomen;
			for (int i = 0; i < gruntMen.Length; i++)
			{
				yield return gruntMen[i];
			}
		}
	}

	public static IEnumerable<VoiceProfile> FacelessEnemyVoices
	{
		get
		{
			VoiceProfile[] gruntMen = GruntMen;
			for (int i = 0; i < gruntMen.Length; i++)
			{
				yield return gruntMen[i];
			}
			gruntMen = GruntWomen;
			for (int i = 0; i < gruntMen.Length; i++)
			{
				yield return gruntMen[i];
			}
			yield return GruntMachine;
			yield return Bosses["bossronin"];
			yield return Brute;
		}
	}

	public static IEnumerable<VoiceProfile> NamedStoryBossVoices
	{
		get
		{
			foreach (KeyValuePair<string, VoiceProfile> boss in Bosses)
			{
				if (boss.Key.StartsWith("boss"))
				{
					yield return boss.Value;
				}
			}
		}
	}

	private static VoiceProfile V(string id, string folder, string neural, float speed, bool female, float playback = 1f, VoiceFx fx = VoiceFx.None, float volume = 1f, int fallbackPitch = 0)
	{
		return new VoiceProfile(id, folder, neural, speed, female, playback, fx, volume, 0, fallbackPitch);
	}

	public static VoiceProfile Hero(string characterId)
	{
		return characterId switch
		{
			"doozey" => HeroDoozey, 
			"vampier-a-lush" => HeroVampier, 
			"mousey" => HeroMousey, 
			"daughter" => Daughter, 
			_ => HeroSoldier, 
		};
	}

	public static VoiceProfile HeroHuman(string characterId)
	{
		return ((characterId == "daughter") ? HeroSoldier : Hero(characterId)).Without(VoiceFx.Cyborg);
	}

	public static VoiceProfile Boss(string bountyId, bool female = false, int variant = 0)
	{
		string text = Slug(bountyId);
		if (text == "daughter")
		{
			return Daughter;
		}
		if (Bosses.TryGetValue(text, out var value))
		{
			return value;
		}
		switch (text)
		{
		case "storyrelic":
			return GruntMachine;
		case "storyhologram":
			return Bosses["bossronin"].With(VoiceFx.Hologram);
		case "storyguard":
			return Grunt(female, variant).With(VoiceFx.Helmet);
		default:
			if (text.StartsWith("story"))
			{
				return Grunt(female, variant);
			}
			return Brute;
		}
	}

	private static VoiceProfile Grunt(bool female, int variant)
	{
		VoiceProfile[] array = (female ? GruntWomen : GruntMen);
		return array[Mathf.Abs(variant) % array.Length];
	}

	public static IEnumerable<VoiceProfile> CityVoices(bool? female = null)
	{
		if (female != true)
		{
			VoiceProfile[] cityMen = CityMen;
			for (int i = 0; i < cityMen.Length; i++)
			{
				yield return cityMen[i];
			}
		}
		if (female != false)
		{
			VoiceProfile[] cityMen = CityWomen;
			for (int i = 0; i < cityMen.Length; i++)
			{
				yield return cityMen[i];
			}
		}
	}

	private static VoiceProfile City(string name, bool female)
	{
		VoiceProfile[] array = (female ? CityWomen : CityMen);
		return array[Hash(name) % array.Length];
	}

	public static VoiceProfile Staff(string name, bool female, StaffRole role)
	{
		if (role == StaffRole.Drunk)
		{
			return Drunk;
		}
		VoiceProfile voiceProfile = City(name, female);
		return role switch
		{
			StaffRole.Guard => voiceProfile.With(VoiceFx.None, 0.97f), 
			StaffRole.Corporate => voiceProfile.With(VoiceFx.Hall), 
			_ => voiceProfile, 
		};
	}

	public static VoiceProfile Shopkeeper(string name, string title)
	{
		return City(name, female: false).With(VoiceFx.Hologram);
	}

	public static VoiceProfile OverArmband(VoiceProfile p)
	{
		return p?.With(VoiceFx.Radio);
	}

	public static int Hash(string s)
	{
		uint num = 2166136261u;
		string text = s ?? "";
		foreach (char c in text)
		{
			num = (num ^ c) * 16777619;
		}
		return (int)(num & 0x7FFFFFFF);
	}

	private static string Slug(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return "x";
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
		if (stringBuilder.Length <= 0)
		{
			return "x";
		}
		return stringBuilder.ToString();
	}
}
