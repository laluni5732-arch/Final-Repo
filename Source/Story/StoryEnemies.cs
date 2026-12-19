using System;
using System.Collections.Generic;
using Bounties;
using Characters;
using Districts;
using UnityEngine;

namespace Story;

public static class StoryEnemies
{
	public const string DroidId = "storydroid";

	public const string ThugId = "storythug";

	public const string RookId = "storyrook";

	public const string GuardId = "storyguard";

	public const string MarchettiId = "storymarchetti";

	public const string DaughterId = "daughter";

	private static readonly Color Red = new Color(1f, 0.3f, 0.28f);

	private static readonly Color Pink = new Color(1f, 0.4f, 0.78f);

	private static readonly Dictionary<string, BountyDefinition> Recipes = new Dictionary<string, BountyDefinition>();

	public static float HealthScale(int level)
	{
		return 1f + 0.12f * (float)Mathf.Max(0, level - 1);
	}

	public static float DamageScale(int level)
	{
		return 1f + 0.065f * (float)Mathf.Max(0, level - 1);
	}

	public static BountyDefinition Grunt(Faction f, int level, int i, int room = 0)
	{
		BountyDefinition bountyDefinition = MakeGrunt(f, level, i);
		StoryBalance.FitGrunt(bountyDefinition, level, bountyDefinition.maxHealth / HealthScale(level), room);
		string[] obj = new string[7] { "g|", null, null, null, null, null, null };
		int num = (int)f;
		obj[1] = num.ToString();
		obj[2] = "|";
		obj[3] = level.ToString();
		obj[4] = "|";
		obj[5] = i.ToString();
		obj[6] = ((room > 0) ? ("|" + room) : "");
		bountyDefinition.netRecipe = string.Concat(obj);
		return bountyDefinition;
	}

	private static BountyDefinition MakeGrunt(Faction f, int level, int i)
	{
		float num = DamageScale(level);
		BountyDefinition bountyDefinition;
		HumanLook humanLook;
		object id;
		switch (f)
		{
		case Faction.Droid:
			bountyDefinition = Def("storydroid", "Maintenance Droid", "Rogue Unit", "HSC Medical Droid", level, 1.82f, 150f);
			bountyDefinition.walkSpeed = 1.4f;
			bountyDefinition.runSpeed = 4.2f;
			bountyDefinition.meleeDamage = 9f * num;
			bountyDefinition.attackInterval = 1.6f;
			humanLook = new HumanLook
			{
				build = HumanBuild.Male,
				outfit = Outfit.Worker,
				hairStyle = 2,
				skin = new Color(0.62f, 0.66f, 0.7f),
				hair = new Color(0.2f, 0.22f, 0.25f),
				top = new Color(0.86f, 0.9f, 0.92f),
				bottom = new Color(0.7f, 0.74f, 0.78f),
				shoes = new Color(0.2f, 0.22f, 0.25f),
				accent = new Color(0.3f, 0.9f, 0.95f),
				glow = new Color(1f, 0.2f, 0.2f)
			};
			bountyDefinition.abilities.Add(Blaster("Sedative Darts", 3.2f, 2, 0.25f, 36f, 6f * num, new Color(0.4f, 1f, 0.9f)));
			break;
		case Faction.Thug:
		case Faction.Crew:
		case Faction.Rook:
		{
			bool flag = f == Faction.Rook;
			bool flag2 = f == Faction.Crew;
			bountyDefinition = Def(flag ? "storythug" : "storystreet", flag ? "Rook's Crew" : (flag2 ? "Sugar's Crew" : "Street Muscle"), "Street Muscle", "Unaugmented Human", level, 1.8f, 170f);
			bountyDefinition.walkSpeed = 1.6f;
			bountyDefinition.runSpeed = 5f;
			bountyDefinition.meleeDamage = 13f * num;
			bountyDefinition.attackInterval = 1.3f;
			humanLook = HumanFactory.Staff((i % 2 != 0) ? Outfit.Jacket : Outfit.Hoodie, 40 + i * 7 + (int)f * 101);
			humanLook.build = ((i % 4 == 2) ? HumanBuild.Heavy : ((i % 5 == 3) ? HumanBuild.Female : HumanBuild.Male));
			humanLook.glow = (flag ? new Color(0.9f, 0.4f, 0.1f) : (flag2 ? new Color(0.75f, 0.3f, 1f) : new Color(0.95f, 0.85f, 0.2f)));
			if (flag2)
			{
				humanLook.top = new Color(0.25f, 0.08f, 0.3f);
			}
			if (i % 2 == 1)
			{
				bountyDefinition.abilities.Add(Blaster("Pistol", 2.8f, 3, 0.18f, 40f, 6.5f * num, new Color(1f, 0.75f, 0.35f)));
			}
			else
			{
				bountyDefinition.abilities.Add(Charge("Shoulder Barge", 7f, 16f * num));
			}
			break;
		}
		case Faction.Smuggler:
			bountyDefinition = Def("storysmuggler", "Smuggler", "Cul-de-sac Runner", "Unaugmented Human", level, 1.8f, 180f);
			bountyDefinition.walkSpeed = 1.6f;
			bountyDefinition.runSpeed = 5.2f;
			bountyDefinition.meleeDamage = 12f * num;
			bountyDefinition.attackInterval = 1.3f;
			humanLook = HumanFactory.Staff((i % 3 == 0) ? Outfit.Coat : Outfit.Casual, 300 + i * 11);
			humanLook.top = Color.Lerp(new Color(0.35f, 0.25f, 0.15f), new Color(0.2f, 0.3f, 0.25f), (float)(i % 3) * 0.5f);
			humanLook.glow = new Color(0.3f, 1f, 0.5f);
			bountyDefinition.abilities.Add(Blaster("Compact SMG", 2.6f, 4, 0.1f, 42f, 4.5f * num, new Color(0.6f, 1f, 0.6f), 5f));
			break;
		case Faction.WarCyborg:
			bountyDefinition = Def("storyrelic", "War Relic", "Decommissioned", "Obsolete Combat Cyborg", level, 1.95f, 260f);
			bountyDefinition.walkSpeed = 1.3f;
			bountyDefinition.runSpeed = 4.2f;
			bountyDefinition.meleeDamage = 18f * num;
			bountyDefinition.attackInterval = 1.6f;
			humanLook = HumanFactory.Staff(Outfit.Guard, 500 + i * 17);
			humanLook.build = HumanBuild.Heavy;
			humanLook.skin = new Color(0.45f, 0.47f, 0.42f);
			humanLook.top = new Color(0.27f, 0.3f, 0.2f);
			humanLook.bottom = new Color(0.22f, 0.24f, 0.17f);
			humanLook.glow = new Color(1f, 0.55f, 0.15f);
			if (i % 2 == 0)
			{
				bountyDefinition.abilities.Add(Blaster("Service Rifle", 3.2f, 3, 0.14f, 46f, 7.5f * num, new Color(1f, 0.6f, 0.2f)));
			}
			else
			{
				bountyDefinition.abilities.Add(Slam("Servo Stomp", 9f, 5f, 20f * num, new Color(1f, 0.55f, 0.15f)));
			}
			break;
		case Faction.Security:
			id = "storysecurity";
			goto IL_05d4;
		case Faction.Guard:
			id = "storyguard";
			goto IL_05d4;
		case Faction.Cook:
			bountyDefinition = Def("storycook", "Cook", "Lab Rat", "Unaugmented Human", level, 1.78f, 160f);
			bountyDefinition.walkSpeed = 1.5f;
			bountyDefinition.runSpeed = 4.8f;
			bountyDefinition.meleeDamage = 11f * num;
			bountyDefinition.attackInterval = 1.4f;
			humanLook = HumanFactory.Staff(Outfit.Worker, 700 + i * 5);
			humanLook.top = new Color(0.75f, 0.7f, 0.2f);
			humanLook.bottom = new Color(0.65f, 0.6f, 0.18f);
			humanLook.glow = new Color(0.55f, 1f, 0.2f);
			bountyDefinition.abilities.Add(Blaster("Chem Sprayer", 3.4f, 6, 0.06f, 30f, 3.2f * num, new Color(0.6f, 1f, 0.25f), 9f));
			break;
		case Faction.Scrapper:
			bountyDefinition = Def("storyscrapper", "Scrapper", "Yard Dog", "Augmented Human", level, 1.85f, 210f);
			bountyDefinition.walkSpeed = 1.6f;
			bountyDefinition.runSpeed = 5.2f;
			bountyDefinition.meleeDamage = 16f * num;
			bountyDefinition.attackInterval = 1.3f;
			humanLook = HumanFactory.Staff(Outfit.Worker, 800 + i * 9);
			humanLook.top = new Color(0.45f, 0.22f, 0.1f);
			humanLook.bottom = new Color(0.2f, 0.18f, 0.15f);
			humanLook.glow = new Color(1f, 0.45f, 0.1f);
			humanLook.build = ((i % 3 == 1) ? HumanBuild.Heavy : HumanBuild.Male);
			if (i % 2 == 0)
			{
				bountyDefinition.abilities.Add(Charge("Pipe Rush", 7f, 18f * num));
			}
			else
			{
				bountyDefinition.abilities.Add(Blaster("Rivet Gun", 3f, 3, 0.2f, 38f, 7f * num, new Color(1f, 0.6f, 0.25f)));
			}
			break;
		case Faction.Enforcer:
			bountyDefinition = Def("storyenforcer", "HSC Enforcer", "Asset Protection", "HSC Security", level, 1.88f, 240f);
			bountyDefinition.walkSpeed = 1.6f;
			bountyDefinition.runSpeed = 5.2f;
			bountyDefinition.meleeDamage = 15f * num;
			bountyDefinition.attackInterval = 1.35f;
			humanLook = HumanFactory.Staff(Outfit.Police, 900 + i * 3);
			humanLook.top = new Color(0.86f, 0.9f, 0.94f);
			humanLook.bottom = new Color(0.12f, 0.14f, 0.18f);
			humanLook.accent = new Color(0.3f, 0.85f, 1f);
			humanLook.glow = new Color(0.3f, 0.85f, 1f);
			bountyDefinition.abilities.Add(Blaster("Pulse Rifle", 2.6f, 4, 0.11f, 50f, 6f * num, new Color(0.4f, 0.9f, 1f), 3f));
			if (i % 3 == 0)
			{
				bountyDefinition.abilities.Add(Armor("Riot Shield", 12f));
			}
			break;
		case Faction.Ghoul:
			bountyDefinition = Def("storyghoul", "Chrome Ghoul", "Burnout", "Overclocked Junkie", level, 1.76f, 140f);
			bountyDefinition.walkSpeed = 2f;
			bountyDefinition.runSpeed = 6.4f;
			bountyDefinition.meleeDamage = 13f * num;
			bountyDefinition.attackInterval = 0.9f;
			bountyDefinition.hunch = 14f;
			humanLook = HumanFactory.Staff(Outfit.Prisoner, 1000 + i * 7);
			humanLook.skin = new Color(0.55f, 0.5f, 0.52f);
			humanLook.top = new Color(0.2f, 0.18f, 0.2f);
			humanLook.glow = new Color(0.3f, 1f, 0.7f);
			bountyDefinition.abilities.Add(Charge("Lunge", 5f, 14f * num));
			break;
		case Faction.Brawler:
			bountyDefinition = Def("storybrawler", "Pit Fighter", "Cage Regular", "Augmented Human", level, 1.9f, 240f);
			bountyDefinition.walkSpeed = 1.7f;
			bountyDefinition.runSpeed = 5.4f;
			bountyDefinition.meleeDamage = 19f * num;
			bountyDefinition.attackInterval = 1.15f;
			humanLook = HumanFactory.Staff(Outfit.Casual, 1100 + i * 13);
			humanLook.build = ((i % 2 == 0) ? HumanBuild.Heavy : HumanBuild.Male);
			humanLook.top = new Color(0.12f, 0.12f, 0.12f);
			humanLook.glow = new Color(1f, 0.25f, 0.25f);
			bountyDefinition.abilities.Add(Charge("Haymaker Rush", 7f, 20f * num));
			bountyDefinition.abilities.Add(Slam("Body Slam", 11f, 4.5f, 18f * num, Red));
			break;
		case Faction.Hologram:
		{
			bountyDefinition = Def("storyhologram", "Ronin (hologram)", "Projection", "Hard-light Decoy", level, 1.9f, 60f);
			bountyDefinition.walkSpeed = 1.8f;
			bountyDefinition.runSpeed = 6f;
			bountyDefinition.meleeDamage = 4f * num;
			bountyDefinition.attackInterval = 1.2f;
			bountyDefinition.maxHealth = 1f;
			BountyDefinition bountyDefinition2 = FindBountyModel("CyborgKatana");
			if (bountyDefinition2 != null)
			{
				bountyDefinition.model = bountyDefinition2.model;
				bountyDefinition.modelYaw = bountyDefinition2.modelYaw;
				bountyDefinition.animatorController = bountyDefinition2.animatorController;
				bountyDefinition.hunch = bountyDefinition2.hunch;
				humanLook = null;
			}
			else
			{
				humanLook = RoninLook();
			}
			bountyDefinition.abilities.Add(Blaster("Echo Slash", 3.6f, 1, 0f, 30f, 3f * num, new Color(0.4f, 0.9f, 1f), 1f));
			break;
		}
		default:
			{
				return MakeGrunt(Faction.Thug, level, i);
			}
			IL_05d4:
			bountyDefinition = Def((string)id, (f == Faction.Guard) ? "Penthouse Security" : "Private Security", "Hired Gun", "Private Security", level, 1.85f, 200f);
			bountyDefinition.walkSpeed = 1.6f;
			bountyDefinition.runSpeed = 5f;
			bountyDefinition.meleeDamage = 14f * num;
			bountyDefinition.attackInterval = 1.4f;
			humanLook = HumanFactory.Staff((i % 3 == 2) ? Outfit.Guard : Outfit.Suit, 90 + i * 13);
			humanLook.top = new Color(0.07f, 0.07f, 0.08f);
			humanLook.bottom = new Color(0.06f, 0.06f, 0.07f);
			humanLook.accent = new Color(0.9f, 0.75f, 0.3f);
			bountyDefinition.abilities.Add(Blaster("Machine Pistol", 2.4f, 4, 0.12f, 44f, 5.5f * num, new Color(1f, 0.85f, 0.4f), 4.5f));
			break;
		}
		if (humanLook != null)
		{
			Look(bountyDefinition, humanLook);
		}
		bountyDefinition.voiceVariant = i;
		foreach (BountyAbility ability in bountyDefinition.abilities)
		{
			if (ability is BlasterAbility)
			{
				ability.firstUseDelay = 1.6f + (float)i * 0.37f % 1f * 2.2f;
			}
		}
		return bountyDefinition;
	}

	public static BountyDefinition Boss(string id, int level)
	{
		BountyDefinition bountyDefinition = MakeBoss(id, level);
		StoryBalance.FitBoss(bountyDefinition, level);
		bountyDefinition.netRecipe = "b|" + id + "|" + level;
		bountyDefinition.coopHealthPerHunter = 0.75f;
		bountyDefinition.coopDamagePerHunter = 0.2f;
		bountyDefinition.coopAggressionPerHunter = 0.15f;
		bountyDefinition.coopSpeedPerHunter = 0.05f;
		return bountyDefinition;
	}

	public static BountyDefinition FromRecipe(string recipe)
	{
		if (string.IsNullOrEmpty(recipe))
		{
			return null;
		}
		if (Recipes.TryGetValue(recipe, out var value) && value != null)
		{
			return value;
		}
		BountyDefinition bountyDefinition = null;
		try
		{
			string[] array = recipe.Split('|');
			int result5;
			if ((array.Length == 4 || array.Length == 5) && array[0] == "g" && int.TryParse(array[1], out var result) && int.TryParse(array[2], out var result2) && int.TryParse(array[3], out var result3) && Enum.IsDefined(typeof(Faction), result))
			{
				bountyDefinition = Grunt((Faction)result, result2, result3, (array.Length == 5 && int.TryParse(array[4], out var result4)) ? result4 : 0);
			}
			else if (array.Length == 3 && array[0] == "b" && int.TryParse(array[2], out result5))
			{
				bountyDefinition = Boss(array[1], result5);
			}
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		if (bountyDefinition != null)
		{
			Recipes[recipe] = bountyDefinition;
		}
		return bountyDefinition;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetRecipes()
	{
		Recipes.Clear();
	}

	private static BountyDefinition MakeBoss(string id, int level)
	{
		float num = DamageScale(level);
		if (id != null && id.StartsWith("lt:") && Enum.TryParse<Faction>(id.Substring(3), out var result))
		{
			BountyDefinition bountyDefinition = Grunt(result, level, 7);
			BountyDefinition bountyDefinition2 = bountyDefinition;
			string bountyId = (bountyDefinition.name = "storylieutenant");
			bountyDefinition2.bountyId = bountyId;
			bountyDefinition.subjectName += " Lieutenant";
			bountyDefinition.alias = "Owes HSC";
			bountyDefinition.maxHealth = Mathf.Round(bountyDefinition.maxHealth * 4f);
			bountyDefinition.meleeDamage *= 1.4f;
			bountyDefinition.height *= 1.06f;
			bountyDefinition.threat = ThreatLevel.High;
			bountyDefinition.abilities.Add(Enrage("Cornered", 0.35f));
			return bountyDefinition;
		}
		switch (id)
		{
		case "rook":
			return Rook(level);
		case "marchetti":
			return Marchetti(level);
		case "daughter":
			return Daughter(level);
		case "kade7":
		{
			BountyDefinition bountyDefinition = Def("boss-kade7", "Sergeant Kade-7", "The Last Platoon", "Obsolete Combat Cyborg", level, 2.05f, 900f, ThreatLevel.High);
			bountyDefinition.meleeDamage = 20f * num;
			bountyDefinition.walkSpeed = 1.3f;
			bountyDefinition.runSpeed = 4.4f;
			bountyDefinition.attackInterval = 1.5f;
			Look(bountyDefinition, new HumanLook
			{
				build = HumanBuild.Heavy,
				outfit = Outfit.Guard,
				scale = 1.06f,
				skin = new Color(0.4f, 0.42f, 0.38f),
				hair = new Color(0.1f, 0.1f, 0.1f),
				hairStyle = 2,
				top = new Color(0.25f, 0.28f, 0.18f),
				bottom = new Color(0.2f, 0.22f, 0.15f),
				shoes = new Color(0.05f, 0.05f, 0.05f),
				accent = new Color(1f, 0.6f, 0.2f),
				glow = new Color(1f, 0.5f, 0.1f)
			});
			bountyDefinition.abilities.Add(Blaster("Squad Automatic", 3.5f, 6, 0.1f, 48f, 6.5f * num, new Color(1f, 0.6f, 0.2f), 4f));
			bountyDefinition.abilities.Add(Slam("Mortar Fist", 10f, 6f, 26f * num, new Color(1f, 0.5f, 0.15f)));
			bountyDefinition.abilities.Add(Enrage("Last Stand", 0.35f));
			return bountyDefinition;
		}
		case "moss":
		{
			BountyDefinition bountyDefinition = Def("boss-moss", "Archivist Moss", "The Data Broker", "Information Dealer", level, 1.85f, 850f, ThreatLevel.High);
			bountyDefinition.meleeDamage = 14f * num;
			Look(bountyDefinition, new HumanLook
			{
				build = HumanBuild.Male,
				outfit = Outfit.Suit,
				skin = new Color(0.85f, 0.7f, 0.6f),
				hair = new Color(0.75f, 0.75f, 0.75f),
				top = new Color(0.3f, 0.3f, 0.34f),
				bottom = new Color(0.25f, 0.25f, 0.28f),
				shoes = new Color(0.1f, 0.06f, 0.04f),
				accent = new Color(0.4f, 0.9f, 1f),
				glow = new Color(0.4f, 0.9f, 1f)
			});
			bountyDefinition.abilities.Add(Blaster("Holdout Laser", 2.8f, 3, 0.15f, 52f, 8f * num, new Color(0.4f, 0.9f, 1f)));
			bountyDefinition.abilities.Add(Armor("Ablative Coat", 13f));
			bountyDefinition.abilities.Add(Make<BlinkDashAbility>("Smoke Step", 8f, 3f, 3f, 20f, 0.5f, new Color(0.4f, 0.9f, 1f)));
			return bountyDefinition;
		}
		case "pike":
		{
			BountyDefinition bountyDefinition = Def("boss-pike", "Wendell Pike", "The Cul-de-sac King", "Smuggler", level, 1.92f, 1000f, ThreatLevel.High);
			bountyDefinition.meleeDamage = 20f * num;
			Look(bountyDefinition, new HumanLook
			{
				build = HumanBuild.Heavy,
				outfit = Outfit.Coat,
				skin = new Color(0.72f, 0.55f, 0.42f),
				hair = new Color(0.3f, 0.2f, 0.1f),
				top = new Color(0.3f, 0.22f, 0.12f),
				bottom = new Color(0.15f, 0.15f, 0.15f),
				shoes = new Color(0.08f, 0.05f, 0.03f),
				accent = new Color(0.4f, 1f, 0.5f),
				glow = new Color(0.3f, 1f, 0.5f)
			});
			bountyDefinition.abilities.Add(Blaster("Sawn-Off", 3.6f, 2, 0.35f, 34f, 11f * num, new Color(1f, 0.8f, 0.4f), 6f));
			bountyDefinition.abilities.Add(Charge("Bulldoze", 9f, 26f * num));
			bountyDefinition.abilities.Add(Enrage("Home Turf", 0.4f));
			return bountyDefinition;
		}
		case "lacey":
		{
			BountyDefinition bountyDefinition = Def("boss-lacey", "Mr. Lacey", "The Fence", "Fence", level, 1.86f, 1000f, ThreatLevel.High);
			bountyDefinition.meleeDamage = 16f * num;
			Look(bountyDefinition, new HumanLook
			{
				build = HumanBuild.Male,
				outfit = Outfit.Suit,
				skin = new Color(0.9f, 0.75f, 0.65f),
				hair = new Color(0.85f, 0.7f, 0.35f),
				top = new Color(0.75f, 0.85f, 0.95f),
				bottom = new Color(0.9f, 0.9f, 0.88f),
				shoes = new Color(0.55f, 0.35f, 0.2f),
				accent = new Color(1f, 0.5f, 0.7f),
				glow = new Color(1f, 0.5f, 0.7f)
			});
			bountyDefinition.abilities.Add(Blaster("Pearl Revolver", 2.6f, 3, 0.25f, 50f, 10f * num, new Color(1f, 0.9f, 0.95f)));
			bountyDefinition.abilities.Add(Leap("Garden Party Crasher", 11f, 22f * num, new Color(1f, 0.5f, 0.7f)));
			bountyDefinition.abilities.Add(Armor("Bulletproof Linen", 14f));
			return bountyDefinition;
		}
		case "impostor":
		{
			BountyDefinition bountyDefinition = Def("boss-impostor", "The Impostor", "\"HSC Hunter\"", "Fraud", level, 1.85f, 1200f, ThreatLevel.High);
			bountyDefinition.meleeDamage = 18f * num;
			CharacterDefinition characterDefinition = ((PlayerCharacter.Local != null) ? PlayerCharacter.Local.Definition : null);
			if (characterDefinition != null && characterDefinition.model != null)
			{
				bountyDefinition.model = characterDefinition.model;
				bountyDefinition.modelYaw = characterDefinition.modelYaw;
			}
			else
			{
				Look(bountyDefinition, HumanFactory.Staff(Outfit.Jacket, 1234));
			}
			bountyDefinition.abilities.Add(Blaster("Stolen SMG", 2.4f, 5, 0.09f, 46f, 5.5f * num, new Color(0.3f, 0.9f, 1f), 4f));
			bountyDefinition.abilities.Add(Make<BlinkDashAbility>("Cheap Dash Mod", 7f, 2f, 3f, 22f, 0.6f, new Color(0.3f, 0.9f, 1f)));
			bountyDefinition.abilities.Add(Enrage("Desperate", 0.35f));
			return bountyDefinition;
		}
		case "inkjet":
		{
			BountyDefinition bountyDefinition = Def("boss-inkjet", "Inkjet Lu", "The Forger", "Document Forger", level, 1.78f, 1100f, ThreatLevel.High);
			bountyDefinition.meleeDamage = 15f * num;
			Look(bountyDefinition, new HumanLook
			{
				build = HumanBuild.Female,
				outfit = Outfit.Casual,
				hairStyle = 3,
				skin = new Color(0.86f, 0.72f, 0.58f),
				hair = new Color(0.1f, 0.6f, 0.9f),
				top = new Color(0.15f, 0.15f, 0.2f),
				bottom = new Color(0.1f, 0.1f, 0.12f),
				shoes = new Color(0.9f, 0.9f, 0.9f),
				accent = new Color(0.3f, 0.7f, 1f),
				glow = new Color(0.3f, 0.7f, 1f)
			});
			bountyDefinition.abilities.Add(Blaster("Toner Burst", 2.4f, 5, 0.08f, 44f, 5f * num, new Color(0.3f, 0.7f, 1f), 5f));
			bountyDefinition.abilities.Add(Armor("Laminated Jacket", 12f));
			bountyDefinition.abilities.Add(Make<BlinkDashAbility>("Paper Trail", 7f, 2f, 3f, 20f, 0.6f, new Color(0.3f, 0.7f, 1f)));
			return bountyDefinition;
		}
		case "molly":
		{
			BountyDefinition bountyDefinition = Def("boss-molly", "Iron Molly", "Undefeated, 41-0", "Augmented Brawler", level, 2f, 1400f, ThreatLevel.Critical);
			bountyDefinition.meleeDamage = 26f * num;
			bountyDefinition.attackInterval = 1.1f;
			bountyDefinition.runSpeed = 5.8f;
			Look(bountyDefinition, new HumanLook
			{
				build = HumanBuild.Female,
				outfit = Outfit.Casual,
				scale = 1.08f,
				hairStyle = 2,
				skin = new Color(0.55f, 0.4f, 0.3f),
				hair = new Color(0.8f, 0.2f, 0.2f),
				top = new Color(0.1f, 0.1f, 0.1f),
				bottom = new Color(0.4f, 0.05f, 0.05f),
				shoes = new Color(0.05f, 0.05f, 0.05f),
				accent = new Color(1f, 0.3f, 0.25f),
				glow = new Color(1f, 0.25f, 0.2f)
			});
			bountyDefinition.abilities.Add(Charge("Freight Train", 7f, 30f * num));
			bountyDefinition.abilities.Add(Slam("Iron Elbow", 9f, 6f, 28f * num, Red));
			bountyDefinition.abilities.Add(Leap("Top Rope", 12f, 26f * num, Red));
			bountyDefinition.abilities.Add(Enrage("Second Wind", 0.4f));
			return bountyDefinition;
		}
		case "vex":
		{
			BountyDefinition bountyDefinition = Def("boss-vex", "Vex", "The Hacker", "Netrunner", level, 1.72f, 520f);
			bountyDefinition.meleeDamage = 8f * num;
			bountyDefinition.runSpeed = 5.6f;
			Look(bountyDefinition, new HumanLook
			{
				build = HumanBuild.Male,
				outfit = Outfit.Hoodie,
				hairStyle = 1,
				skin = new Color(0.8f, 0.68f, 0.6f),
				hair = new Color(0.9f, 0.9f, 0.95f),
				top = new Color(0.1f, 0.12f, 0.14f),
				bottom = new Color(0.08f, 0.08f, 0.1f),
				shoes = new Color(0.6f, 0.1f, 0.2f),
				accent = new Color(0.3f, 1f, 0.6f),
				glow = new Color(0.3f, 1f, 0.6f)
			});
			bountyDefinition.abilities.Add(Blaster("Spark Pistol", 3f, 2, 0.2f, 44f, 6f * num, new Color(0.3f, 1f, 0.6f)));
			bountyDefinition.abilities.Add(Make<BlinkDashAbility>("Ghost Protocol", 6f, 1.5f, 2f, 20f, 0.8f, new Color(0.3f, 1f, 0.6f)));
			return bountyDefinition;
		}
		case "sugar":
		{
			BountyDefinition bountyDefinition = Def("boss-sugar", "Dez \"Sugar\" Malloy", "The Small Crime Lord", "Crime Boss", level, 1.9f, 1500f, ThreatLevel.Critical);
			bountyDefinition.meleeDamage = 24f * num;
			Look(bountyDefinition, new HumanLook
			{
				build = HumanBuild.Male,
				outfit = Outfit.Coat,
				scale = 1.03f,
				skin = new Color(0.4f, 0.28f, 0.2f),
				hair = new Color(0.05f, 0.05f, 0.05f),
				top = new Color(0.35f, 0.1f, 0.45f),
				bottom = new Color(0.1f, 0.05f, 0.12f),
				shoes = new Color(0.9f, 0.9f, 0.9f),
				accent = new Color(1f, 0.85f, 0.3f),
				glow = new Color(0.8f, 0.3f, 1f)
			});
			bountyDefinition.abilities.Add(Blaster("Gold Uzi", 2.6f, 6, 0.08f, 44f, 5f * num, new Color(1f, 0.85f, 0.3f), 5f));
			bountyDefinition.abilities.Add(Charge("Sugar Rush", 8f, 28f * num));
			bountyDefinition.abilities.Add(Armor("Dealer's Vest", 13f));
			bountyDefinition.abilities.Add(Enrage("Cornered", 0.35f));
			return bountyDefinition;
		}
		case "tomas":
		{
			BountyDefinition bountyDefinition = Def("boss-tomas", "Tomas Vale", "Your Old Neighbour", "Unaugmented Human", level, 1.84f, 1200f, ThreatLevel.High);
			bountyDefinition.meleeDamage = 18f * num;
			Look(bountyDefinition, new HumanLook
			{
				build = HumanBuild.Male,
				outfit = Outfit.Jacket,
				skin = new Color(0.62f, 0.46f, 0.34f),
				hair = new Color(0.35f, 0.33f, 0.3f),
				hairStyle = 0,
				top = new Color(0.25f, 0.3f, 0.38f),
				bottom = new Color(0.18f, 0.18f, 0.2f),
				shoes = new Color(0.1f, 0.08f, 0.06f),
				accent = new Color(0.9f, 0.7f, 0.3f)
			});
			bountyDefinition.abilities.Add(Blaster("Old Revolver", 2.8f, 2, 0.4f, 46f, 11f * num, new Color(1f, 0.8f, 0.4f)));
			bountyDefinition.abilities.Add(Charge("Desperate Rush", 9f, 22f * num));
			FinaleGuardAbility finaleGuardAbility = Make<FinaleGuardAbility>("Yields", 0f, 0f, 0f, 0f, 0f, Red);
			finaleGuardAbility.holdAt = 0.15f;
			bountyDefinition.abilities.Add(finaleGuardAbility);
			return bountyDefinition;
		}
		case "rustjaw":
		{
			BountyDefinition bountyDefinition = Def("boss-rustjaw", "Rustjaw", "War-Frame RJ-40", "Decommissioned War Frame", level, 2.5f, 1900f, ThreatLevel.Critical);
			bountyDefinition.meleeDamage = 30f * num;
			bountyDefinition.walkSpeed = 1.2f;
			bountyDefinition.runSpeed = 4f;
			bountyDefinition.attackInterval = 1.7f;
			bountyDefinition.meleeRange = 3f;
			BountyDefinition bountyDefinition4 = FindBountyModel("Mordred");
			if (bountyDefinition4 != null)
			{
				bountyDefinition.model = bountyDefinition4.model;
				bountyDefinition.modelYaw = bountyDefinition4.modelYaw;
				bountyDefinition.animatorController = bountyDefinition4.animatorController;
				bountyDefinition.hunch = bountyDefinition4.hunch;
			}
			else
			{
				Look(bountyDefinition, new HumanLook
				{
					build = HumanBuild.Heavy,
					outfit = Outfit.Worker,
					scale = 1.1f,
					skin = new Color(0.35f, 0.3f, 0.25f),
					top = new Color(0.4f, 0.2f, 0.08f),
					bottom = new Color(0.3f, 0.15f, 0.06f),
					glow = new Color(1f, 0.4f, 0.1f)
				});
			}
			bountyDefinition.abilities.Add(Slam("Scrap Quake", 9f, 7f, 32f * num, new Color(1f, 0.45f, 0.1f)));
			bountyDefinition.abilities.Add(Charge("Ram", 10f, 34f * num));
			bountyDefinition.abilities.Add(Leap("Crane Drop", 14f, 32f * num, new Color(1f, 0.45f, 0.1f)));
			bountyDefinition.abilities.Add(Armor("Scrap Plating", 12f));
			bountyDefinition.abilities.Add(Enrage("Overheat", 0.3f));
			return bountyDefinition;
		}
		case "ronin":
		{
			BountyDefinition bountyDefinition = Def("boss-ronin", "Ronin", "The Rogue Samurai Cyborg", "Skeletal Combat Cyborg", level, 2f, 2100f, ThreatLevel.Critical);
			bountyDefinition.meleeDamage = 26f * num;
			bountyDefinition.runSpeed = 6.4f;
			bountyDefinition.attackInterval = 1f;
			bountyDefinition.meleeRange = 2.6f;
			BountyDefinition bountyDefinition3 = FindBountyModel("CyborgKatana");
			if (bountyDefinition3 != null)
			{
				bountyDefinition.model = bountyDefinition3.model;
				bountyDefinition.modelYaw = bountyDefinition3.modelYaw;
				bountyDefinition.animatorController = bountyDefinition3.animatorController;
				bountyDefinition.hunch = bountyDefinition3.hunch;
			}
			else
			{
				Look(bountyDefinition, RoninLook());
			}
			Color color = new Color(0.4f, 0.9f, 1f);
			bountyDefinition.abilities.Add(Charge("Charge", 7f, 26f * num));
			BlinkDashAbility blinkDashAbility2 = Make<BlinkDashAbility>("Dash", 5f, 1.5f, 2f, 24f, 0.75f, color);
			blinkDashAbility2.damage = 18f * num;
			bountyDefinition.abilities.Add(blinkDashAbility2);
			bountyDefinition.abilities.Add(Armor("Deflect", 10f));
			bountyDefinition.abilities.Add(Blaster("CyberSlash", 4.5f, 3, 0.12f, 34f, 10f * num, color, 12f, announce: true));
			bountyDefinition.abilities.Add(Enrage("Bushido", 0.3f));
			return bountyDefinition;
		}
		case "crane":
		{
			BountyDefinition bountyDefinition = Def("boss-crane", "Percival Crane", "Marchetti's Accountant", "Financier", level, 1.84f, 1300f, ThreatLevel.High);
			bountyDefinition.meleeDamage = 18f * num;
			Look(bountyDefinition, new HumanLook
			{
				build = HumanBuild.Male,
				outfit = Outfit.Suit,
				skin = new Color(0.9f, 0.78f, 0.7f),
				hair = new Color(0.2f, 0.15f, 0.1f),
				top = new Color(0.12f, 0.12f, 0.3f),
				bottom = new Color(0.1f, 0.1f, 0.25f),
				shoes = new Color(0.05f, 0.05f, 0.05f),
				accent = new Color(1f, 0.8f, 0.35f),
				glow = new Color(1f, 0.8f, 0.35f)
			});
			bountyDefinition.abilities.Add(Blaster("Gold-Plated Pistol", 2.4f, 3, 0.2f, 52f, 10f * num, new Color(1f, 0.85f, 0.4f)));
			bountyDefinition.abilities.Add(Armor("Kevlar Tux", 12f));
			bountyDefinition.abilities.Add(Enrage("Margin Call", 0.35f));
			return bountyDefinition;
		}
		case "sloane":
		{
			BountyDefinition bountyDefinition = Def("boss-sloane", "Sloane", "Stalbert's Fixer", "Political Fixer", level, 1.8f, 1350f, ThreatLevel.High);
			bountyDefinition.meleeDamage = 18f * num;
			Look(bountyDefinition, new HumanLook
			{
				build = HumanBuild.Female,
				outfit = Outfit.Suit,
				hairStyle = 3,
				skin = new Color(0.7f, 0.52f, 0.4f),
				hair = new Color(0.08f, 0.06f, 0.05f),
				top = new Color(0.55f, 0.05f, 0.08f),
				bottom = new Color(0.1f, 0.1f, 0.1f),
				shoes = new Color(0.05f, 0.05f, 0.05f),
				accent = new Color(1f, 0.8f, 0.35f),
				glow = new Color(1f, 0.75f, 0.3f)
			});
			bountyDefinition.abilities.Add(Blaster("Campaign Promise", 2.6f, 4, 0.12f, 50f, 8f * num, new Color(1f, 0.75f, 0.3f)));
			bountyDefinition.abilities.Add(Leap("Spin Doctor", 11f, 26f * num, new Color(1f, 0.75f, 0.3f)));
			bountyDefinition.abilities.Add(Make<BlinkDashAbility>("Exit Strategy", 7f, 2f, 3f, 22f, 0.6f, new Color(1f, 0.75f, 0.3f)));
			return bountyDefinition;
		}
		case "auctioneer":
		{
			BountyDefinition bountyDefinition = Def("boss-auctioneer", "The Auctioneer", "Going, Going...", "Black-Market Broker", level, 1.95f, 1500f, ThreatLevel.Critical);
			bountyDefinition.meleeDamage = 22f * num;
			Look(bountyDefinition, new HumanLook
			{
				build = HumanBuild.Heavy,
				outfit = Outfit.Suit,
				scale = 1.04f,
				skin = new Color(0.85f, 0.7f, 0.6f),
				hair = new Color(0.9f, 0.9f, 0.9f),
				top = new Color(0.08f, 0.08f, 0.08f),
				bottom = new Color(0.08f, 0.08f, 0.08f),
				shoes = new Color(0.5f, 0.35f, 0.1f),
				accent = new Color(1f, 0.85f, 0.3f),
				glow = new Color(1f, 0.85f, 0.3f)
			});
			bountyDefinition.abilities.Add(Blaster("Gavel Cannon", 3f, 4, 0.15f, 48f, 9f * num, new Color(1f, 0.85f, 0.3f), 4f));
			bountyDefinition.abilities.Add(Slam("Sold!", 10f, 6.5f, 30f * num, new Color(1f, 0.85f, 0.3f)));
			bountyDefinition.abilities.Add(Armor("Gilded Plating", 12f));
			bountyDefinition.abilities.Add(Enrage("Final Bid", 0.35f));
			return bountyDefinition;
		}
		case "hale":
		{
			BountyDefinition bountyDefinition = Def("boss-hale", "Commander Hale", "Marchetti's Shield", "Private Military", level, 1.98f, 1700f, ThreatLevel.Critical);
			bountyDefinition.meleeDamage = 26f * num;
			Look(bountyDefinition, new HumanLook
			{
				build = HumanBuild.Heavy,
				outfit = Outfit.Guard,
				scale = 1.05f,
				hairStyle = 2,
				skin = new Color(0.6f, 0.45f, 0.35f),
				hair = new Color(0.2f, 0.2f, 0.2f),
				top = new Color(0.08f, 0.08f, 0.09f),
				bottom = new Color(0.07f, 0.07f, 0.08f),
				shoes = new Color(0.04f, 0.04f, 0.04f),
				accent = new Color(1f, 0.8f, 0.35f),
				glow = new Color(1f, 0.3f, 0.2f)
			});
			bountyDefinition.abilities.Add(Blaster("Battle Rifle", 2.6f, 5, 0.1f, 54f, 7.5f * num, new Color(1f, 0.85f, 0.4f), 3f));
			bountyDefinition.abilities.Add(Slam("Breach Charge", 10f, 6.5f, 30f * num, new Color(1f, 0.5f, 0.2f)));
			bountyDefinition.abilities.Add(Armor("Riot Plate", 11f));
			bountyDefinition.abilities.Add(Enrage("No Retreat", 0.35f));
			return bountyDefinition;
		}
		case "warden":
		{
			BountyDefinition bountyDefinition = Def("boss-warden", "HSC Warden Unit", "W-9 Custodian", "HSC Security Droid", level, 2.15f, 1600f, ThreatLevel.Critical);
			bountyDefinition.meleeDamage = 26f * num;
			bountyDefinition.walkSpeed = 1.3f;
			bountyDefinition.runSpeed = 4.4f;
			Look(bountyDefinition, new HumanLook
			{
				build = HumanBuild.Heavy,
				outfit = Outfit.Worker,
				scale = 1.1f,
				hairStyle = 2,
				skin = new Color(0.75f, 0.78f, 0.82f),
				hair = new Color(0.2f, 0.22f, 0.25f),
				top = new Color(0.9f, 0.92f, 0.95f),
				bottom = new Color(0.75f, 0.78f, 0.82f),
				shoes = new Color(0.2f, 0.22f, 0.25f),
				accent = new Color(0.3f, 0.85f, 1f),
				glow = new Color(1f, 0.15f, 0.15f)
			});
			bountyDefinition.abilities.Add(Blaster("Suppression Array", 3f, 6, 0.08f, 52f, 6f * num, new Color(1f, 0.25f, 0.2f), 6f));
			bountyDefinition.abilities.Add(Slam("Custodial Pulse", 9f, 7f, 30f * num, new Color(0.3f, 0.85f, 1f)));
			bountyDefinition.abilities.Add(Armor("Hardened Shell", 10f));
			return bountyDefinition;
		}
		case "hunterkiller":
		{
			BountyDefinition bountyDefinition = Def("boss-hk", "HSC Hunter-Killer", "Unit HK-1", "HSC Retrieval Cyborg", level, 1.95f, 1900f, ThreatLevel.Critical);
			bountyDefinition.meleeDamage = 28f * num;
			bountyDefinition.runSpeed = 6.2f;
			Look(bountyDefinition, new HumanLook
			{
				build = HumanBuild.Male,
				outfit = Outfit.Police,
				scale = 1.04f,
				hairStyle = 2,
				skin = new Color(0.82f, 0.84f, 0.88f),
				hair = new Color(0.1f, 0.1f, 0.1f),
				top = new Color(0.9f, 0.93f, 0.96f),
				bottom = new Color(0.1f, 0.12f, 0.15f),
				shoes = new Color(0.05f, 0.05f, 0.05f),
				accent = new Color(0.3f, 0.85f, 1f),
				glow = new Color(0.3f, 0.85f, 1f)
			});
			bountyDefinition.abilities.Add(Blaster("Retrieval Rifle", 2.4f, 5, 0.1f, 56f, 8f * num, new Color(0.3f, 0.85f, 1f), 2.5f));
			BlinkDashAbility blinkDashAbility = Make<BlinkDashAbility>("Pursuit", 5.5f, 1.5f, 2f, 24f, 0.75f, new Color(0.3f, 0.85f, 1f));
			blinkDashAbility.damage = 20f * num;
			bountyDefinition.abilities.Add(blinkDashAbility);
			bountyDefinition.abilities.Add(Leap("Drop Pod", 12f, 30f * num, new Color(0.3f, 0.85f, 1f)));
			bountyDefinition.abilities.Add(Enrage("Override", 0.35f));
			return bountyDefinition;
		}
		default:
		{
			Debug.LogWarning("[Story] Unknown boss " + id + ", using a heavy thug.");
			BountyDefinition bountyDefinition = Grunt(Faction.Brawler, level, 0);
			bountyDefinition.maxHealth *= 5f;
			return bountyDefinition;
		}
		}
	}

	private static HumanLook RoninLook()
	{
		return new HumanLook
		{
			build = HumanBuild.Male,
			outfit = Outfit.Worker,
			scale = 1.05f,
			hairStyle = 1,
			skin = new Color(0.85f, 0.86f, 0.88f),
			hair = new Color(0.05f, 0.05f, 0.05f),
			top = new Color(0.08f, 0.08f, 0.1f),
			bottom = new Color(0.1f, 0.1f, 0.12f),
			shoes = new Color(0.05f, 0.05f, 0.05f),
			accent = new Color(0.4f, 0.9f, 1f),
			glow = new Color(0.4f, 0.9f, 1f)
		};
	}

	public static BountyDefinition Droid()
	{
		return Grunt(Faction.Droid, 1, 0);
	}

	public static BountyDefinition Thug(int i)
	{
		return Grunt(Faction.Rook, 12, i);
	}

	public static BountyDefinition Guard(int i)
	{
		return Grunt(Faction.Guard, 31, i);
	}

	public static BountyDefinition Rook(int level = 12)
	{
		float num = DamageScale(level);
		BountyDefinition bountyDefinition = Def("storyrook", "Rook", "The Landlord of Low Street", "Crime Boss", level, 1.95f, 1250f, ThreatLevel.High);
		bountyDefinition.walkSpeed = 1.7f;
		bountyDefinition.runSpeed = 5.4f;
		bountyDefinition.meleeDamage = 22f * num;
		bountyDefinition.meleeRange = 2.4f;
		bountyDefinition.attackInterval = 1.25f;
		Look(bountyDefinition, new HumanLook
		{
			build = HumanBuild.Heavy,
			outfit = Outfit.Coat,
			scale = 1.05f,
			hairStyle = 2,
			skin = new Color(0.45f, 0.32f, 0.24f),
			hair = new Color(0.05f, 0.04f, 0.04f),
			top = new Color(0.35f, 0.08f, 0.08f),
			bottom = new Color(0.06f, 0.06f, 0.07f),
			shoes = new Color(0.03f, 0.03f, 0.03f),
			accent = new Color(0.95f, 0.75f, 0.25f),
			glow = new Color(1f, 0.45f, 0.1f)
		});
		bountyDefinition.abilities.Add(Charge("Bull Rush", 9f, 26f * num));
		bountyDefinition.abilities.Add(Slam("Bottle Smash", 10f, 6f, 26f * num, new Color(1f, 0.55f, 0.2f)));
		bountyDefinition.abilities.Add(Blaster("Sawn-Off", 4f, 2, 0.35f, 34f, 10f * num, new Color(1f, 0.7f, 0.3f), 6f));
		bountyDefinition.abilities.Add(Enrage("Last Call", 0.4f));
		return bountyDefinition;
	}

	public static BountyDefinition Marchetti(int level = 31)
	{
		float num = DamageScale(level);
		BountyDefinition bountyDefinition = Def("storymarchetti", "Silvio Marchetti", "The Host", "Crime Boss", level, 1.9f, 1500f, ThreatLevel.Critical);
		bountyDefinition.walkSpeed = 1.5f;
		bountyDefinition.runSpeed = 5.2f;
		bountyDefinition.meleeDamage = 24f * num;
		bountyDefinition.meleeRange = 2.3f;
		bountyDefinition.attackInterval = 1.2f;
		BountyDefinition bountyDefinition2 = FindBountyModel("BusinessMan");
		if (bountyDefinition2 != null)
		{
			bountyDefinition.model = bountyDefinition2.model;
			bountyDefinition.modelYaw = bountyDefinition2.modelYaw;
			bountyDefinition.animatorController = bountyDefinition2.animatorController;
			bountyDefinition.hunch = bountyDefinition2.hunch;
		}
		else
		{
			Look(bountyDefinition, new HumanLook
			{
				build = HumanBuild.Male,
				outfit = Outfit.Suit,
				scale = 1.04f,
				skin = new Color(0.8f, 0.62f, 0.5f),
				hair = new Color(0.55f, 0.55f, 0.56f),
				top = new Color(0.85f, 0.82f, 0.75f),
				bottom = new Color(0.8f, 0.78f, 0.7f),
				shoes = new Color(0.25f, 0.15f, 0.1f),
				accent = new Color(0.9f, 0.75f, 0.3f)
			});
		}
		bountyDefinition.abilities.Add(Blaster("Room Service", 3f, 5, 0.12f, 46f, 7f * num, new Color(1f, 0.85f, 0.35f), 3f));
		bountyDefinition.abilities.Add(Leap("Do Not Disturb", 11f, 26f * num, new Color(1f, 0.8f, 0.3f)));
		bountyDefinition.abilities.Add(Armor("Bulletproof Lining", 14f));
		bountyDefinition.abilities.Add(Enrage("Checkout Time", 0.35f));
		return bountyDefinition;
	}

	public static BountyDefinition Daughter(int level = 30)
	{
		float num = DamageScale(level);
		BountyDefinition bountyDefinition = Def("daughter", "HSC-MED-0002", "The Rogue Cyborg", "Perfectly Compatible Cyborg", level, 1.7f, 2300f, ThreatLevel.Critical);
		bountyDefinition.walkSpeed = 1.8f;
		bountyDefinition.runSpeed = 6.2f;
		bountyDefinition.meleeDamage = 20f * num;
		bountyDefinition.meleeRange = 2.1f;
		bountyDefinition.attackInterval = 1.1f;
		bountyDefinition.aggroRange = 60f;
		bountyDefinition.hunch = 3f;
		CharacterDefinition characterDefinition = CharacterRoster.Find("daughter");
		if (characterDefinition != null && characterDefinition.model != null)
		{
			bountyDefinition.model = characterDefinition.model;
			bountyDefinition.modelYaw = characterDefinition.modelYaw;
		}
		else
		{
			Look(bountyDefinition, new HumanLook
			{
				build = HumanBuild.Female,
				outfit = Outfit.Dress,
				hairStyle = 1,
				skin = new Color(0.78f, 0.58f, 0.45f),
				hair = new Color(0.22f, 0.13f, 0.07f),
				top = new Color(0.85f, 0.85f, 0.9f),
				bottom = new Color(0.8f, 0.8f, 0.85f),
				shoes = new Color(0.9f, 0.9f, 0.92f),
				accent = Pink,
				glow = Pink
			});
		}
		bountyDefinition.abilities.Add(Blaster("Arc Bolts", 2.6f, 4, 0.15f, 48f, 8f * num, Pink, 2.5f, announce: true));
		BlinkDashAbility blinkDashAbility = Make<BlinkDashAbility>("Blink", 6.5f, 1.5f, 3f, 26f, 0.75f, Pink);
		blinkDashAbility.damage = 16f * num;
		bountyDefinition.abilities.Add(blinkDashAbility);
		bountyDefinition.abilities.Add(Slam("Overload Pulse", 11f, 7.5f, 26f * num, Pink));
		bountyDefinition.abilities.Add(Leap("Arc Leap", 13f, 24f * num, Pink));
		bountyDefinition.abilities.Add(Enrage("Overclock", 0.45f));
		bountyDefinition.abilities.Add(Make<FinaleGuardAbility>("Finale", 0f, 0f, 0f, 0f, 0f, Pink));
		return bountyDefinition;
	}

	private static BountyDefinition Def(string id, string name, string alias, string classification, int level, float height, float baseHealth, ThreatLevel threat = ThreatLevel.Moderate)
	{
		BountyDefinition bountyDefinition = ScriptableObject.CreateInstance<BountyDefinition>();
		bountyDefinition.name = id;
		bountyDefinition.hideFlags = HideFlags.DontSave;
		bountyDefinition.bountyId = id;
		bountyDefinition.subjectName = name;
		bountyDefinition.alias = alias;
		bountyDefinition.classification = classification;
		bountyDefinition.caseNumber = "STORY";
		bountyDefinition.status = "Story";
		bountyDefinition.reward = 0L;
		bountyDefinition.zone = ZoneId.Downtown;
		bountyDefinition.recommendedLevel = Mathf.Max(1, level);
		bountyDefinition.height = height;
		bountyDefinition.maxHealth = Mathf.Round(baseHealth * HealthScale(level));
		bountyDefinition.aggroRange = 45f;
		bountyDefinition.leashRange = 200f;
		bountyDefinition.repeatable = false;
		bountyDefinition.coopHealthPerHunter = 0.5f;
		bountyDefinition.coopDamagePerHunter = 0.12f;
		bountyDefinition.coopAggressionPerHunter = 0.1f;
		bountyDefinition.coopSpeedPerHunter = 0.03f;
		bountyDefinition.storyEncounter = true;
		bountyDefinition.threat = threat;
		bountyDefinition.hunch = 4f;
		return bountyDefinition;
	}

	private static void Look(BountyDefinition d, HumanLook look)
	{
		d.female = look.build == HumanBuild.Female;
		d.buildModel = (Transform p) => Human(p, look);
	}

	private static BountyDefinition FindBountyModel(string id)
	{
		BountyDefinition[] array = Resources.LoadAll<BountyDefinition>("Bounties");
		foreach (BountyDefinition bountyDefinition in array)
		{
			if (bountyDefinition != null && (bountyDefinition.name == id || bountyDefinition.bountyId == id) && bountyDefinition.model != null)
			{
				return bountyDefinition;
			}
		}
		return null;
	}

	private static GameObject Human(Transform parent, HumanLook look)
	{
		BountyRig bountyRig = HumanFactory.Create(look, parent, "Model");
		if (bountyRig == null)
		{
			return null;
		}
		GameObject gameObject = bountyRig.gameObject;
		UnityEngine.Object.DestroyImmediate(bountyRig);
		SkinnedMeshRenderer[] componentsInChildren = gameObject.GetComponentsInChildren<SkinnedMeshRenderer>();
		foreach (SkinnedMeshRenderer skinnedMeshRenderer in componentsInChildren)
		{
			if (!(skinnedMeshRenderer.sharedMesh == null) && !(skinnedMeshRenderer.rootBone == null))
			{
				Mesh mesh = new Mesh();
				skinnedMeshRenderer.BakeMesh(mesh, useScale: false);
				Bounds bounds = mesh.bounds;
				Vector3 center = skinnedMeshRenderer.rootBone.InverseTransformPoint(skinnedMeshRenderer.transform.TransformPoint(bounds.center));
				skinnedMeshRenderer.localBounds = new Bounds(center, bounds.size + Vector3.one * 0.05f);
				UnityEngine.Object.Destroy(mesh);
			}
		}
		return gameObject;
	}

	private static T Make<T>(string name, float cooldown, float first, float min, float max, float chance, Color color) where T : BountyAbility
	{
		T val = ScriptableObject.CreateInstance<T>();
		val.name = name;
		val.hideFlags = HideFlags.DontSave;
		val.abilityName = name;
		val.cooldown = cooldown;
		val.firstUseDelay = first;
		val.minRange = min;
		val.maxRange = max;
		val.chance = chance;
		val.color = color;
		return val;
	}

	private static BlasterAbility Blaster(string name, float cooldown, int shots, float interval, float speed, float damage, Color color, float spread = 3.5f, bool announce = false)
	{
		BlasterAbility blasterAbility = Make<BlasterAbility>(name, cooldown, 1f, 2.5f, 34f, 0.85f, color);
		blasterAbility.shots = shots;
		blasterAbility.interval = interval;
		blasterAbility.boltSpeed = speed;
		blasterAbility.damage = damage;
		blasterAbility.spread = spread;
		blasterAbility.announce = announce;
		blasterAbility.windUp = 0.35f;
		return blasterAbility;
	}

	private static ChargeAbility Charge(string name, float cooldown, float damage)
	{
		ChargeAbility chargeAbility = Make<ChargeAbility>(name, cooldown, 2f, 5f, 18f, 0.6f, Red);
		chargeAbility.damage = damage;
		chargeAbility.speed = 13f;
		chargeAbility.knockback = 11f;
		return chargeAbility;
	}

	private static GroundSlamAbility Slam(string name, float cooldown, float radius, float damage, Color color)
	{
		GroundSlamAbility groundSlamAbility = Make<GroundSlamAbility>(name, cooldown, 2f, 0f, radius * 0.8f, 0.7f, color);
		groundSlamAbility.radius = radius;
		groundSlamAbility.damage = damage;
		groundSlamAbility.windUp = 0.85f;
		return groundSlamAbility;
	}

	private static LeapStrikeAbility Leap(string name, float cooldown, float damage, Color color)
	{
		LeapStrikeAbility leapStrikeAbility = Make<LeapStrikeAbility>(name, cooldown, 3f, 6f, 20f, 0.5f, color);
		leapStrikeAbility.damage = damage;
		return leapStrikeAbility;
	}

	private static EnrageAbility Enrage(string name, float below)
	{
		EnrageAbility enrageAbility = Make<EnrageAbility>(name, 999f, 0f, 0f, 999f, 1f, Red);
		enrageAbility.healthThreshold = below;
		return enrageAbility;
	}

	private static ArmorPlatingAbility Armor(string name, float cooldown)
	{
		ArmorPlatingAbility armorPlatingAbility = Make<ArmorPlatingAbility>(name, cooldown, 4f, 0f, 999f, 0.5f, new Color(0.9f, 0.8f, 0.4f));
		armorPlatingAbility.duration = 4f;
		return armorPlatingAbility;
	}
}
