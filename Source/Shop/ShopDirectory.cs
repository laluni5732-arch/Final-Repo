using System;
using System.Collections.Generic;
using Districts;
using GameHUD;
using UnityEngine;
using Voices;

namespace Shop;

public static class ShopDirectory
{
	public sealed class Profile
	{
		public ShopKind kind;

		public int tier = -1;

		public string shopName;

		public string sign;

		public string tagline;

		public string keeperName;

		public string keeperTitle;

		public Color accent;

		public string[] greetings;

		public string[] pitches;

		public string[] work;

		public string[] farewells;

		public string[] thanks;

		public string[] pitchesSpoken;

		public ShopCatalog catalog;

		public (string text, string spoken) RandomPitch()
		{
			if (pitches == null || pitches.Length == 0)
			{
				return (text: "", spoken: null);
			}
			int num = UnityEngine.Random.Range(0, pitches.Length);
			return (text: pitches[num], spoken: (pitchesSpoken != null && num < pitchesSpoken.Length) ? pitchesSpoken[num] : null);
		}
	}

	private static readonly string[] GunShops = new string[4] { "IRONWORKS ARMS", "HARDLINE GUNS", "BRASS & BARREL", "LAST CALL ARMORY" };

	private static readonly string[] Stores = new string[4] { "NIGHT OWL 24/7", "QUIK-STOP MART", "LUCKY SEVEN MART", "CORNER KING 24/7" };

	private static readonly string[] Pharmacies = new string[3] { "PATCH-UP PHARMACY", "GREEN CROSS MEDS", "NIGHTSHIFT CHEMIST" };

	private static readonly string[] Clinics = new string[3] { "STITCHWORK CLINIC", "BACK ALLEY MEDICAL", "DOC SPARROW'S" };

	private static readonly string[] GunKeepers = new string[5] { "Rook", "Marcus Vane", "Big Lou", "Kestrel", "Dex Halloran" };

	private static readonly string[] StoreKeepers = new string[5] { "Mack", "Benny Cho", "Old Sal", "Pritam", "Tommy Two-Shifts" };

	private static readonly string[] PharmKeepers = new string[4] { "Jun Park", "Ivo Brandt", "Theo", "Nurse Okafor" };

	private static readonly string[] ClinicKeepers = new string[4] { "Doc Sparrow", "Dr. Ilya Varga", "Stitches", "Doc Ambrose" };

	private static readonly Dictionary<ShopKind, string[]> Greetings = new Dictionary<ShopKind, string[]>
	{
		[ShopKind.Guns] = new string[4] { "Easy with the trigger finger. Browsing or buying?", "Welcome in. Everything on the wall is clean and legal. Mostly.", "Hunter, right? I can tell by the way you check the exits.", "You look like someone with a bounty to collect. Let's get you loaded." },
		[ShopKind.General] = new string[4] { "Hey hey, open all night. What do you need?", "Welcome to the only honest counter on this block.", "Rounds, patches, bags. If it's not here, you don't need it.", "Long night? Long night. What can I get you?" },
		[ShopKind.Pharmacy] = new string[3] { "Hello. Anything bleeding I should know about?", "Take a number. Oh, it's just you. What do you need?", "Stims are on the left, trauma kits behind me. What'll it be?" },
		[ShopKind.Clinic] = new string[3] { "Sit, don't sit, I don't care. You buying or bleeding?", "Another hunter. You lot keep me in business.", "Don't touch the arms, they're calibrated. What do you need?" }
	};

	private static readonly Dictionary<ShopKind, string[]> Work = new Dictionary<ShopKind, string[]>
	{
		[ShopKind.Guns] = new string[1] { "Work? Check the HSC network on a laptop. The big contracts pay best if you bring the right gun." },
		[ShopKind.General] = new string[1] { "I just sell snacks and ammo, friend. The bounty boards are on the HSC network. Your laptop's got it." },
		[ShopKind.Pharmacy] = new string[1] { "I patch people up, I don't send them out. But I hear the HSC network has plenty of contracts." },
		[ShopKind.Clinic] = new string[1] { "Half my patients came off an HSC contract. Grab one on your laptop, then come back here after." }
	};

	private static readonly string[] Farewells = new string[4] { "Stay sharp out there.", "Come back alive.", "See you around.", "Don't be a stranger." };

	private static readonly string[] Thanks = new string[4] { "Pleasure doing business.", "Good choice. Use it well.", "Thanks. Come back soon.", "That'll keep you breathing." };

	private static readonly string[] NoSale = new string[3] { "Window shopping's free. Come back when you're ready.", "No rush. I'll be here.", "Maybe next time." };

	private const string WeaponPitchSpoken = "This one? Fresh off the bench. Say the word and it's yours.";

	private const string AmmoPitchSpoken = "Never leave without spare rounds.";

	private const string HealthPitchSpoken = "Patch yourself up with this. Cheaper than a funeral.";

	private const string TrinketPitchSpoken = "Keep this one on you. It pays for itself.";

	private const string CharmPitchSpoken = "That one's a lucky charm. Can't hurt.";

	private const string OtherPitchSpoken = "Grab one of these. You'll thank me later.";

	private const string BareShelvesPitch = "Shelves are a bit bare today. Have a look anyway.";

	private static readonly Dictionary<(ShopKind, int, int), Profile> Cache = new Dictionary<(ShopKind, int, int), Profile>();

	public static readonly int[] TierLevelCap = new int[4] { 12, 18, 25, 99 };

	private static readonly string[] GunTaglines = new string[4] { "Starter iron and sidearms. Everybody starts somewhere.", "Firearms, ammunition, no questions.", "Heavy hardware for heavy streets. Cash up front.", "Top-shelf arms for elite hunters." };

	public static string NoSaleLine(int n)
	{
		return NoSale[(n & 0x7FFFFFFF) % NoSale.Length];
	}

	public static int TierAt(Vector3 position)
	{
		if (!CityZones.HasLayout)
		{
			return -1;
		}
		return Mathf.Clamp((int)CityZones.ZoneAt(position), 0, TierLevelCap.Length - 1);
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Cache.Clear();
	}

	public static Profile Get(ShopKind kind, int index)
	{
		return Get(kind, index, -1);
	}

	public static Profile Get(ShopKind kind, int index, int tier)
	{
		tier = Mathf.Clamp(tier, -1, TierLevelCap.Length - 1);
		if (Cache.TryGetValue((kind, index, tier), out var value) && value.catalog != null)
		{
			return value;
		}
		int num = Mathf.Abs(index);
		value = new Profile
		{
			kind = kind,
			tier = tier
		};
		switch (kind)
		{
		case ShopKind.Guns:
			value.shopName = GunShops[num % GunShops.Length];
			value.sign = "GUNS & AMMO";
			value.tagline = ((tier >= 0) ? GunTaglines[tier] : "Firearms, ammunition, no questions.");
			value.keeperName = GunKeepers[num % GunKeepers.Length];
			value.keeperTitle = "Gunsmith";
			value.accent = new Color(1f, 0.42f, 0.18f);
			break;
		case ShopKind.General:
			value.shopName = Stores[num % Stores.Length];
			value.sign = "OPEN 24/7";
			value.tagline = "Ammo, meds and gear. Open all night.";
			value.keeperName = StoreKeepers[num % StoreKeepers.Length];
			value.keeperTitle = "Shopkeeper";
			value.accent = new Color(0.25f, 0.85f, 1f);
			break;
		case ShopKind.Pharmacy:
			value.shopName = Pharmacies[num % Pharmacies.Length];
			value.sign = "PHARMACY";
			value.tagline = "Stims, trauma kits and painkillers.";
			value.keeperName = PharmKeepers[num % PharmKeepers.Length];
			value.keeperTitle = "Pharmacist";
			value.accent = new Color(0.25f, 1f, 0.55f);
			break;
		default:
			value.shopName = Clinics[num % Clinics.Length];
			value.sign = "CLINIC";
			value.tagline = "Patch-ups and supplies, cash up front.";
			value.keeperName = ClinicKeepers[num % ClinicKeepers.Length];
			value.keeperTitle = "Street doctor";
			value.accent = new Color(0.35f, 0.95f, 0.95f);
			break;
		}
		value.greetings = Greetings[kind];
		value.work = Work[kind];
		value.farewells = Farewells;
		value.thanks = Thanks;
		value.catalog = BuildCatalog(value);
		BuildPitches(value);
		Cache[(kind, index, tier)] = value;
		return value;
	}

	public static bool Sells(ShopKind kind, ItemDefinition item)
	{
		ShopCatalog.ShopTab shopTab = ShopCatalog.Tab(item);
		switch (kind)
		{
		case ShopKind.Guns:
			if (shopTab != ShopCatalog.ShopTab.Weapons)
			{
				return shopTab == ShopCatalog.ShopTab.Ammo;
			}
			return true;
		case ShopKind.General:
			if (shopTab != ShopCatalog.ShopTab.Ammo && shopTab != ShopCatalog.ShopTab.Health && shopTab != ShopCatalog.ShopTab.Gear && shopTab != ShopCatalog.ShopTab.Trinkets)
			{
				return shopTab == ShopCatalog.ShopTab.Other;
			}
			return true;
		default:
			return shopTab == ShopCatalog.ShopTab.Health;
		}
	}

	private static ShopCatalog BuildCatalog(Profile p)
	{
		ShopCatalog shopCatalog = ShopCatalog.Default;
		ShopCatalog shopCatalog2 = ScriptableObject.CreateInstance<ShopCatalog>();
		shopCatalog2.name = p.shopName;
		shopCatalog2.hideFlags = HideFlags.DontSave;
		shopCatalog2.shopName = p.shopName;
		shopCatalog2.tagline = p.tagline + "  Served by " + p.keeperName + ".";
		shopCatalog2.accent = p.accent;
		float num = ((p.kind == ShopKind.Clinic) ? 1.2f : ((p.kind == ShopKind.General) ? 1.1f : 1f));
		int num2 = ((p.tier >= 0) ? TierLevelCap[p.tier] : int.MaxValue);
		if (shopCatalog != null)
		{
			foreach (ShopCatalog.Entry entry in shopCatalog.entries)
			{
				if (!(entry?.item == null) && Sells(p.kind, entry.item) && entry.RequiredLevel <= num2)
				{
					shopCatalog2.entries.Add(new ShopCatalog.Entry
					{
						item = entry.item,
						amount = entry.amount,
						price = (long)Mathf.Round((float)entry.price * num),
						requiredLevel = entry.requiredLevel
					});
				}
			}
		}
		return shopCatalog2;
	}

	private static void BuildPitches(Profile p)
	{
		List<string> list = new List<string>();
		List<string> spoken = new List<string>();
		foreach (ShopCatalog.Entry entry in p.catalog.entries)
		{
			if (entry?.item == null)
			{
				continue;
			}
			string title = entry.Title;
			switch (ShopCatalog.Tab(entry.item))
			{
			case ShopCatalog.ShopTab.Weapons:
				Add($"The {entry.item.DisplayName}? Fresh off the bench. ${entry.price:N0} and it's yours.", "This one? Fresh off the bench. Say the word and it's yours.");
				continue;
			case ShopCatalog.ShopTab.Ammo:
				Add($"Never leave without spare rounds. {title}, ${entry.price:N0}.", "Never leave without spare rounds.");
				continue;
			case ShopCatalog.ShopTab.Health:
				Add($"{title}. ${entry.price:N0}. Cheaper than a funeral.", "Patch yourself up with this. Cheaper than a funeral.");
				continue;
			case ShopCatalog.ShopTab.Trinkets:
				if (entry.item is TrinketDefinition trinketDefinition)
				{
					List<string> list2 = new List<string>();
					trinketDefinition.Describe(list2);
					if (list2.Count > 0)
					{
						Add($"The {entry.item.DisplayName}. Keep it on you: {list2[0]}. ${entry.price:N0}.", "Keep this one on you. It pays for itself.");
					}
					else
					{
						Add($"The {entry.item.DisplayName}, ${entry.price:N0}. Lucky charm.", "That one's a lucky charm. Can't hurt.");
					}
					continue;
				}
				break;
			}
			Add($"{title} for ${entry.price:N0}. You'll thank me later.", "Grab one of these. You'll thank me later.");
		}
		if (list.Count == 0)
		{
			Add("Shelves are a bit bare today. Have a look anyway.", null);
		}
		p.pitches = list.ToArray();
		p.pitchesSpoken = spoken.ToArray();
		void Add(string text, string said)
		{
			list.Add(text);
			spoken.Add(said);
		}
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> VoiceLines()
	{
		List<string> shared = new List<string>(Farewells);
		shared.AddRange(Thanks);
		shared.AddRange(NoSale);
		shared.AddRange(new string[7] { "This one? Fresh off the bench. Say the word and it's yours.", "Never leave without spare rounds.", "Patch yourself up with this. Cheaper than a funeral.", "Keep this one on you. It pays for itself.", "That one's a lucky charm. Can't hurt.", "Grab one of these. You'll thank me later.", "Shelves are a bit bare today. Have a look anyway." });
		List<VoiceProfile> all = new List<VoiceProfile>(VoiceCast.CityVoices(false));
		foreach (ShopKind kind in Enum.GetValues(typeof(ShopKind)))
		{
			string where = "City: shopkeeper (" + kind.ToString() + ")";
			foreach (VoiceProfile v in all)
			{
				string[] array = Greetings[kind];
				foreach (string text in array)
				{
					yield return new ScriptedLine(v, text, null, where);
				}
				array = Work[kind];
				foreach (string text2 in array)
				{
					yield return new ScriptedLine(v, text2, null, where);
				}
			}
		}
		foreach (VoiceProfile v in all)
		{
			foreach (string item in shared)
			{
				yield return new ScriptedLine(v, item, null, "City: shopkeeper");
			}
		}
	}
}
