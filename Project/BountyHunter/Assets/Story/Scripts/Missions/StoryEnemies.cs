using System;
using System.Collections.Generic;
using Bounties;
using Districts;
using UnityEngine;

namespace Story
{
    /// <summary>The kinds of people (and machines) the story missions and HSC gigs send you against.</summary>
    public enum Faction
    {
        Droid, Thug, Smuggler, WarCyborg, Security, Cook, Scrapper, Enforcer, Ghoul, Brawler, Crew, Hologram, Rook, Guard,
    }

    /// <summary>
    /// The story missions' enemies, made at runtime (they never go on the HSC bounty board): grunts of each
    /// <see cref="Faction"/> and the named bosses. Everything scales with the mission's level (health +12% a level,
    /// damage +6.5% a level), then <see cref="StoryBalance"/> fits it to the shared level curve (Bounties.CombatCurve), so
    /// a mission boss is as tough as the HSC bounty of the same level (within 10%, never more) and grunts are shares of
    /// it. They pay out nothing; the missions hand out XP, money and memory chips.
    /// </summary>
    public static class StoryEnemies
    {
        public const string DroidId = "storydroid", ThugId = "storythug", RookId = "storyrook", GuardId = "storyguard",
                            MarchettiId = "storymarchetti", DaughterId = "daughter";

        static readonly Color Red = new Color(1f, 0.3f, 0.28f);
        static readonly Color Pink = new Color(1f, 0.4f, 0.78f);

        public static float HealthScale(int level) => 1f + 0.12f * Mathf.Max(0, level - 1);
        public static float DamageScale(int level) => 1f + 0.065f * Mathf.Max(0, level - 1);

        // ================================================================== grunts

        /// <summary>
        /// A rank-and-file enemy of <paramref name="f"/> at <paramref name="level"/> (<paramref name="i"/> varies the look and
        /// weapon), one of <paramref name="room"/> sent in together for one hunter (0: not counted; see <see cref="StoryBalance.FitGrunt"/>).
        /// </summary>
        public static BountyDefinition Grunt(Faction f, int level, int i, int room = 0)
        {
            var d = MakeGrunt(f, level, i);
            StoryBalance.FitGrunt(d, level, d.maxHealth / HealthScale(level), room);
            d.netRecipe = "g|" + (int)f + "|" + level + "|" + i + (room > 0 ? "|" + room : "");
            return d;
        }

        static BountyDefinition MakeGrunt(Faction f, int level, int i)
        {
            float k = DamageScale(level);
            BountyDefinition d;
            HumanLook look;
            switch (f)
            {
                case Faction.Droid:
                    d = Def(DroidId, "Maintenance Droid", "Rogue Unit", "HSC Medical Droid", level, 1.82f, 150f);
                    d.walkSpeed = 1.4f; d.runSpeed = 4.2f; d.meleeDamage = 9f * k; d.attackInterval = 1.6f;
                    look = new HumanLook
                    {
                        build = HumanBuild.Male, outfit = Outfit.Worker, hairStyle = 2,
                        skin = new Color(0.62f, 0.66f, 0.7f), hair = new Color(0.2f, 0.22f, 0.25f),
                        top = new Color(0.86f, 0.9f, 0.92f), bottom = new Color(0.7f, 0.74f, 0.78f), shoes = new Color(0.2f, 0.22f, 0.25f),
                        accent = new Color(0.3f, 0.9f, 0.95f), glow = new Color(1f, 0.2f, 0.2f),
                    };
                    d.abilities.Add(Blaster("Sedative Darts", 3.2f, 2, 0.25f, 36f, 6f * k, new Color(0.4f, 1f, 0.9f)));
                    break;
                case Faction.Thug:
                case Faction.Crew:
                case Faction.Rook:
                {
                    bool rook = f == Faction.Rook, crew = f == Faction.Crew;
                    d = Def(rook ? ThugId : "storystreet", rook ? "Rook's Crew" : crew ? "Sugar's Crew" : "Street Muscle", "Street Muscle", "Unaugmented Human", level, 1.8f, 170f);
                    d.walkSpeed = 1.6f; d.runSpeed = 5f; d.meleeDamage = 13f * k; d.attackInterval = 1.3f;
                    look = HumanFactory.Staff(i % 2 == 0 ? Outfit.Hoodie : Outfit.Jacket, 40 + i * 7 + (int)f * 101);
                    look.build = i % 4 == 2 ? HumanBuild.Heavy : i % 5 == 3 ? HumanBuild.Female : HumanBuild.Male;
                    look.glow = rook ? new Color(0.9f, 0.4f, 0.1f) : crew ? new Color(0.75f, 0.3f, 1f) : new Color(0.95f, 0.85f, 0.2f);
                    if (crew) look.top = new Color(0.25f, 0.08f, 0.3f);
                    if (i % 2 == 1) d.abilities.Add(Blaster("Pistol", 2.8f, 3, 0.18f, 40f, 6.5f * k, new Color(1f, 0.75f, 0.35f)));
                    else d.abilities.Add(Charge("Shoulder Barge", 7f, 16f * k));
                    break;
                }
                case Faction.Smuggler:
                    d = Def("storysmuggler", "Smuggler", "Cul-de-sac Runner", "Unaugmented Human", level, 1.8f, 180f);
                    d.walkSpeed = 1.6f; d.runSpeed = 5.2f; d.meleeDamage = 12f * k; d.attackInterval = 1.3f;
                    look = HumanFactory.Staff(i % 3 == 0 ? Outfit.Coat : Outfit.Casual, 300 + i * 11);
                    look.top = Color.Lerp(new Color(0.35f, 0.25f, 0.15f), new Color(0.2f, 0.3f, 0.25f), (i % 3) * 0.5f);
                    look.glow = new Color(0.3f, 1f, 0.5f);
                    d.abilities.Add(Blaster("Compact SMG", 2.6f, 4, 0.1f, 42f, 4.5f * k, new Color(0.6f, 1f, 0.6f), spread: 5f));
                    break;
                case Faction.WarCyborg:
                    d = Def("storyrelic", "War Relic", "Decommissioned", "Obsolete Combat Cyborg", level, 1.95f, 260f);
                    d.walkSpeed = 1.3f; d.runSpeed = 4.2f; d.meleeDamage = 18f * k; d.attackInterval = 1.6f;
                    look = HumanFactory.Staff(Outfit.Guard, 500 + i * 17);
                    look.build = HumanBuild.Heavy;
                    look.skin = new Color(0.45f, 0.47f, 0.42f);
                    look.top = new Color(0.27f, 0.3f, 0.2f); look.bottom = new Color(0.22f, 0.24f, 0.17f);
                    look.glow = new Color(1f, 0.55f, 0.15f);
                    if (i % 2 == 0) d.abilities.Add(Blaster("Service Rifle", 3.2f, 3, 0.14f, 46f, 7.5f * k, new Color(1f, 0.6f, 0.2f)));
                    else d.abilities.Add(Slam("Servo Stomp", 9f, 5f, 20f * k, new Color(1f, 0.55f, 0.15f)));
                    break;
                case Faction.Security:
                case Faction.Guard:
                    d = Def(f == Faction.Guard ? GuardId : "storysecurity", f == Faction.Guard ? "Penthouse Security" : "Private Security", "Hired Gun", "Private Security", level, 1.85f, 200f);
                    d.walkSpeed = 1.6f; d.runSpeed = 5f; d.meleeDamage = 14f * k; d.attackInterval = 1.4f;
                    look = HumanFactory.Staff(i % 3 == 2 ? Outfit.Guard : Outfit.Suit, 90 + i * 13);
                    look.top = new Color(0.07f, 0.07f, 0.08f);
                    look.bottom = new Color(0.06f, 0.06f, 0.07f);
                    look.accent = new Color(0.9f, 0.75f, 0.3f);
                    d.abilities.Add(Blaster("Machine Pistol", 2.4f, 4, 0.12f, 44f, 5.5f * k, new Color(1f, 0.85f, 0.4f), spread: 4.5f));
                    break;
                case Faction.Cook:
                    d = Def("storycook", "Cook", "Lab Rat", "Unaugmented Human", level, 1.78f, 160f);
                    d.walkSpeed = 1.5f; d.runSpeed = 4.8f; d.meleeDamage = 11f * k; d.attackInterval = 1.4f;
                    look = HumanFactory.Staff(Outfit.Worker, 700 + i * 5);
                    look.top = new Color(0.75f, 0.7f, 0.2f); look.bottom = new Color(0.65f, 0.6f, 0.18f);
                    look.glow = new Color(0.55f, 1f, 0.2f);
                    d.abilities.Add(Blaster("Chem Sprayer", 3.4f, 6, 0.06f, 30f, 3.2f * k, new Color(0.6f, 1f, 0.25f), spread: 9f));
                    break;
                case Faction.Scrapper:
                    d = Def("storyscrapper", "Scrapper", "Yard Dog", "Augmented Human", level, 1.85f, 210f);
                    d.walkSpeed = 1.6f; d.runSpeed = 5.2f; d.meleeDamage = 16f * k; d.attackInterval = 1.3f;
                    look = HumanFactory.Staff(Outfit.Worker, 800 + i * 9);
                    look.top = new Color(0.45f, 0.22f, 0.1f); look.bottom = new Color(0.2f, 0.18f, 0.15f);
                    look.glow = new Color(1f, 0.45f, 0.1f);
                    look.build = i % 3 == 1 ? HumanBuild.Heavy : HumanBuild.Male;
                    if (i % 2 == 0) d.abilities.Add(Charge("Pipe Rush", 7f, 18f * k));
                    else d.abilities.Add(Blaster("Rivet Gun", 3f, 3, 0.2f, 38f, 7f * k, new Color(1f, 0.6f, 0.25f)));
                    break;
                case Faction.Enforcer:
                    d = Def("storyenforcer", "HSC Enforcer", "Asset Protection", "HSC Security", level, 1.88f, 240f);
                    d.walkSpeed = 1.6f; d.runSpeed = 5.2f; d.meleeDamage = 15f * k; d.attackInterval = 1.35f;
                    look = HumanFactory.Staff(Outfit.Police, 900 + i * 3);
                    look.top = new Color(0.86f, 0.9f, 0.94f); look.bottom = new Color(0.12f, 0.14f, 0.18f);
                    look.accent = new Color(0.3f, 0.85f, 1f); look.glow = new Color(0.3f, 0.85f, 1f);
                    d.abilities.Add(Blaster("Pulse Rifle", 2.6f, 4, 0.11f, 50f, 6f * k, new Color(0.4f, 0.9f, 1f), spread: 3f));
                    if (i % 3 == 0) d.abilities.Add(Armor("Riot Shield", 12f));
                    break;
                case Faction.Ghoul:
                    d = Def("storyghoul", "Chrome Ghoul", "Burnout", "Overclocked Junkie", level, 1.76f, 140f);
                    d.walkSpeed = 2f; d.runSpeed = 6.4f; d.meleeDamage = 13f * k; d.attackInterval = 0.9f;
                    d.hunch = 14f;
                    look = HumanFactory.Staff(Outfit.Prisoner, 1000 + i * 7);
                    look.skin = new Color(0.55f, 0.5f, 0.52f); look.top = new Color(0.2f, 0.18f, 0.2f);
                    look.glow = new Color(0.3f, 1f, 0.7f);
                    d.abilities.Add(Charge("Lunge", 5f, 14f * k));
                    break;
                case Faction.Brawler:
                    d = Def("storybrawler", "Pit Fighter", "Cage Regular", "Augmented Human", level, 1.9f, 240f);
                    d.walkSpeed = 1.7f; d.runSpeed = 5.4f; d.meleeDamage = 19f * k; d.attackInterval = 1.15f;
                    look = HumanFactory.Staff(Outfit.Casual, 1100 + i * 13);
                    look.build = i % 2 == 0 ? HumanBuild.Heavy : HumanBuild.Male;
                    look.top = new Color(0.12f, 0.12f, 0.12f); look.glow = new Color(1f, 0.25f, 0.25f);
                    d.abilities.Add(Charge("Haymaker Rush", 7f, 20f * k));
                    d.abilities.Add(Slam("Body Slam", 11f, 4.5f, 18f * k, Red));
                    break;
                case Faction.Hologram:
                {
                    d = Def("storyhologram", "Ronin (hologram)", "Projection", "Hard-light Decoy", level, 1.9f, 60f);
                    d.walkSpeed = 1.8f; d.runSpeed = 6f; d.meleeDamage = 4f * k; d.attackInterval = 1.2f;
                    d.maxHealth = 1f;   // set by the runner: five hits of the player's gun
                    var src = FindBountyModel("CyborgKatana");
                    if (src != null) { d.model = src.model; d.modelYaw = src.modelYaw; d.animatorController = src.animatorController; d.hunch = src.hunch; look = null; }
                    else look = RoninLook();
                    d.abilities.Add(Blaster("Echo Slash", 3.6f, 1, 0f, 30f, 3f * k, new Color(0.4f, 0.9f, 1f), spread: 1f));
                    break;
                }
                default:
                    return MakeGrunt(Faction.Thug, level, i);
            }
            if (look != null) Look(d, look);
            d.voiceVariant = i;   // a room of them speaks with a few different voices
            // A room of guns shouldn't open up in one volley the moment you walk in: first shots are staggered.
            foreach (var a in d.abilities)
                if (a is BlasterAbility) a.firstUseDelay = 1.6f + (i * 0.37f % 1f) * 2.2f;
            return d;
        }

        // ================================================================== named bosses

        /// <summary>A named boss by id (see the mission list) at <paramref name="level"/>.</summary>
        public static BountyDefinition Boss(string id, int level)
        {
            var d = MakeBoss(id, level);
            StoryBalance.FitBoss(d, level);   // as tough as the HSC bounty of this level (within 10%, never more)
            d.netRecipe = "b|" + id + "|" + level;
            // A crew makes it a harder fight: much more health, and it hits harder and more often (like the HSC bosses).
            d.coopHealthPerHunter = 0.75f; d.coopDamagePerHunter = 0.2f; d.coopAggressionPerHunter = 0.15f; d.coopSpeedPerHunter = 0.05f;
            return d;
        }

        /// <summary>
        /// Co-op: the same enemy as a crewmate's game made (<see cref="BountyDefinition.netRecipe"/>), for the copy of it
        /// in your game. Null if the recipe can't be read.
        /// </summary>
        public static BountyDefinition FromRecipe(string recipe)
        {
            if (string.IsNullOrEmpty(recipe)) return null;
            if (Recipes.TryGetValue(recipe, out var known) && known != null) return known;
            BountyDefinition d = null;
            try
            {
                var p = recipe.Split('|');
                if ((p.Length == 4 || p.Length == 5) && p[0] == "g" && int.TryParse(p[1], out int f) && int.TryParse(p[2], out int lv) && int.TryParse(p[3], out int i)
                    && System.Enum.IsDefined(typeof(Faction), f))
                    d = Grunt((Faction)f, lv, i, p.Length == 5 && int.TryParse(p[4], out int room) ? room : 0);
                else if (p.Length == 3 && p[0] == "b" && int.TryParse(p[2], out int blv))
                    d = Boss(p[1], blv);
            }
            catch (System.Exception e) { Debug.LogException(e); }
            if (d != null) Recipes[recipe] = d;
            return d;
        }

        static readonly Dictionary<string, BountyDefinition> Recipes = new Dictionary<string, BountyDefinition>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRecipes() => Recipes.Clear();

        static BountyDefinition MakeBoss(string id, int level)
        {
            float k = DamageScale(level);
            BountyDefinition d;
            // A gig's lieutenant: a tougher one of the crew ("lt:Smuggler").
            if (id != null && id.StartsWith("lt:") && System.Enum.TryParse(id.Substring(3), out Faction lf))
            {
                d = Grunt(lf, level, 7);
                d.bountyId = d.name = "storylieutenant";
                d.subjectName = d.subjectName + " Lieutenant";
                d.alias = "Owes HSC";
                d.maxHealth = Mathf.Round(d.maxHealth * 4f);
                d.meleeDamage *= 1.4f;
                d.height *= 1.06f;
                d.threat = ThreatLevel.High;
                d.abilities.Add(Enrage("Cornered", 0.35f));
                return d;
            }
            switch (id)
            {
                case "rook": return Rook(level);
                case "marchetti": return Marchetti(level);
                case "daughter": return Daughter(level);
                case "kade7":
                    d = Def("boss-kade7", "Sergeant Kade-7", "The Last Platoon", "Obsolete Combat Cyborg", level, 2.05f, 900f, ThreatLevel.High);
                    d.meleeDamage = 20f * k; d.walkSpeed = 1.3f; d.runSpeed = 4.4f; d.attackInterval = 1.5f;
                    Look(d, new HumanLook { build = HumanBuild.Heavy, outfit = Outfit.Guard, scale = 1.06f, skin = new Color(0.4f, 0.42f, 0.38f), hair = new Color(0.1f, 0.1f, 0.1f), hairStyle = 2,
                        top = new Color(0.25f, 0.28f, 0.18f), bottom = new Color(0.2f, 0.22f, 0.15f), shoes = new Color(0.05f, 0.05f, 0.05f), accent = new Color(1f, 0.6f, 0.2f), glow = new Color(1f, 0.5f, 0.1f) });
                    d.abilities.Add(Blaster("Squad Automatic", 3.5f, 6, 0.1f, 48f, 6.5f * k, new Color(1f, 0.6f, 0.2f), spread: 4f));
                    d.abilities.Add(Slam("Mortar Fist", 10f, 6f, 26f * k, new Color(1f, 0.5f, 0.15f)));
                    d.abilities.Add(Enrage("Last Stand", 0.35f));
                    return d;
                case "moss":
                    d = Def("boss-moss", "Archivist Moss", "The Data Broker", "Information Dealer", level, 1.85f, 850f, ThreatLevel.High);
                    d.meleeDamage = 14f * k;
                    Look(d, new HumanLook { build = HumanBuild.Male, outfit = Outfit.Suit, skin = new Color(0.85f, 0.7f, 0.6f), hair = new Color(0.75f, 0.75f, 0.75f),
                        top = new Color(0.3f, 0.3f, 0.34f), bottom = new Color(0.25f, 0.25f, 0.28f), shoes = new Color(0.1f, 0.06f, 0.04f), accent = new Color(0.4f, 0.9f, 1f), glow = new Color(0.4f, 0.9f, 1f) });
                    d.abilities.Add(Blaster("Holdout Laser", 2.8f, 3, 0.15f, 52f, 8f * k, new Color(0.4f, 0.9f, 1f)));
                    d.abilities.Add(Armor("Ablative Coat", 13f));
                    d.abilities.Add(Make<BlinkDashAbility>("Smoke Step", 8f, 3f, 3f, 20f, 0.5f, new Color(0.4f, 0.9f, 1f)));
                    return d;
                case "pike":
                    d = Def("boss-pike", "Wendell Pike", "The Cul-de-sac King", "Smuggler", level, 1.92f, 1000f, ThreatLevel.High);
                    d.meleeDamage = 20f * k;
                    Look(d, new HumanLook { build = HumanBuild.Heavy, outfit = Outfit.Coat, skin = new Color(0.72f, 0.55f, 0.42f), hair = new Color(0.3f, 0.2f, 0.1f),
                        top = new Color(0.3f, 0.22f, 0.12f), bottom = new Color(0.15f, 0.15f, 0.15f), shoes = new Color(0.08f, 0.05f, 0.03f), accent = new Color(0.4f, 1f, 0.5f), glow = new Color(0.3f, 1f, 0.5f) });
                    d.abilities.Add(Blaster("Sawn-Off", 3.6f, 2, 0.35f, 34f, 11f * k, new Color(1f, 0.8f, 0.4f), spread: 6f));
                    d.abilities.Add(Charge("Bulldoze", 9f, 26f * k));
                    d.abilities.Add(Enrage("Home Turf", 0.4f));
                    return d;
                case "lacey":
                    d = Def("boss-lacey", "Mr. Lacey", "The Fence", "Fence", level, 1.86f, 1000f, ThreatLevel.High);
                    d.meleeDamage = 16f * k;
                    Look(d, new HumanLook { build = HumanBuild.Male, outfit = Outfit.Suit, skin = new Color(0.9f, 0.75f, 0.65f), hair = new Color(0.85f, 0.7f, 0.35f),
                        top = new Color(0.75f, 0.85f, 0.95f), bottom = new Color(0.9f, 0.9f, 0.88f), shoes = new Color(0.55f, 0.35f, 0.2f), accent = new Color(1f, 0.5f, 0.7f), glow = new Color(1f, 0.5f, 0.7f) });
                    d.abilities.Add(Blaster("Pearl Revolver", 2.6f, 3, 0.25f, 50f, 10f * k, new Color(1f, 0.9f, 0.95f)));
                    d.abilities.Add(Leap("Garden Party Crasher", 11f, 22f * k, new Color(1f, 0.5f, 0.7f)));
                    d.abilities.Add(Armor("Bulletproof Linen", 14f));
                    return d;
                case "impostor":
                {
                    d = Def("boss-impostor", "The Impostor", "\"HSC Hunter\"", "Fraud", level, 1.85f, 1200f, ThreatLevel.High);
                    d.meleeDamage = 18f * k;
                    var me = Characters.PlayerCharacter.Local != null ? Characters.PlayerCharacter.Local.Definition : null;
                    if (me != null && me.model != null) { d.model = me.model; d.modelYaw = me.modelYaw; }
                    else Look(d, HumanFactory.Staff(Outfit.Jacket, 1234));
                    d.abilities.Add(Blaster("Stolen SMG", 2.4f, 5, 0.09f, 46f, 5.5f * k, new Color(0.3f, 0.9f, 1f), spread: 4f));
                    d.abilities.Add(Make<BlinkDashAbility>("Cheap Dash Mod", 7f, 2f, 3f, 22f, 0.6f, new Color(0.3f, 0.9f, 1f)));
                    d.abilities.Add(Enrage("Desperate", 0.35f));
                    return d;
                }
                case "inkjet":
                    d = Def("boss-inkjet", "Inkjet Lu", "The Forger", "Document Forger", level, 1.78f, 1100f, ThreatLevel.High);
                    d.meleeDamage = 15f * k;
                    Look(d, new HumanLook { build = HumanBuild.Female, outfit = Outfit.Casual, hairStyle = 3, skin = new Color(0.86f, 0.72f, 0.58f), hair = new Color(0.1f, 0.6f, 0.9f),
                        top = new Color(0.15f, 0.15f, 0.2f), bottom = new Color(0.1f, 0.1f, 0.12f), shoes = new Color(0.9f, 0.9f, 0.9f), accent = new Color(0.3f, 0.7f, 1f), glow = new Color(0.3f, 0.7f, 1f) });
                    d.abilities.Add(Blaster("Toner Burst", 2.4f, 5, 0.08f, 44f, 5f * k, new Color(0.3f, 0.7f, 1f), spread: 5f));
                    d.abilities.Add(Armor("Laminated Jacket", 12f));
                    d.abilities.Add(Make<BlinkDashAbility>("Paper Trail", 7f, 2f, 3f, 20f, 0.6f, new Color(0.3f, 0.7f, 1f)));
                    return d;
                case "molly":
                    d = Def("boss-molly", "Iron Molly", "Undefeated, 41-0", "Augmented Brawler", level, 2f, 1400f, ThreatLevel.Critical);
                    d.meleeDamage = 26f * k; d.attackInterval = 1.1f; d.runSpeed = 5.8f;
                    Look(d, new HumanLook { build = HumanBuild.Female, outfit = Outfit.Casual, scale = 1.08f, hairStyle = 2, skin = new Color(0.55f, 0.4f, 0.3f), hair = new Color(0.8f, 0.2f, 0.2f),
                        top = new Color(0.1f, 0.1f, 0.1f), bottom = new Color(0.4f, 0.05f, 0.05f), shoes = new Color(0.05f, 0.05f, 0.05f), accent = new Color(1f, 0.3f, 0.25f), glow = new Color(1f, 0.25f, 0.2f) });
                    d.abilities.Add(Charge("Freight Train", 7f, 30f * k));
                    d.abilities.Add(Slam("Iron Elbow", 9f, 6f, 28f * k, Red));
                    d.abilities.Add(Leap("Top Rope", 12f, 26f * k, Red));
                    d.abilities.Add(Enrage("Second Wind", 0.4f));
                    return d;
                case "vex":
                    d = Def("boss-vex", "Vex", "The Hacker", "Netrunner", level, 1.72f, 520f, ThreatLevel.Moderate);
                    d.meleeDamage = 8f * k; d.runSpeed = 5.6f;
                    Look(d, new HumanLook { build = HumanBuild.Male, outfit = Outfit.Hoodie, hairStyle = 1, skin = new Color(0.8f, 0.68f, 0.6f), hair = new Color(0.9f, 0.9f, 0.95f),
                        top = new Color(0.1f, 0.12f, 0.14f), bottom = new Color(0.08f, 0.08f, 0.1f), shoes = new Color(0.6f, 0.1f, 0.2f), accent = new Color(0.3f, 1f, 0.6f), glow = new Color(0.3f, 1f, 0.6f) });
                    d.abilities.Add(Blaster("Spark Pistol", 3f, 2, 0.2f, 44f, 6f * k, new Color(0.3f, 1f, 0.6f)));
                    d.abilities.Add(Make<BlinkDashAbility>("Ghost Protocol", 6f, 1.5f, 2f, 20f, 0.8f, new Color(0.3f, 1f, 0.6f)));
                    return d;
                case "sugar":
                    d = Def("boss-sugar", "Dez \"Sugar\" Malloy", "The Small Crime Lord", "Crime Boss", level, 1.9f, 1500f, ThreatLevel.Critical);
                    d.meleeDamage = 24f * k;
                    Look(d, new HumanLook { build = HumanBuild.Male, outfit = Outfit.Coat, scale = 1.03f, skin = new Color(0.4f, 0.28f, 0.2f), hair = new Color(0.05f, 0.05f, 0.05f),
                        top = new Color(0.35f, 0.1f, 0.45f), bottom = new Color(0.1f, 0.05f, 0.12f), shoes = new Color(0.9f, 0.9f, 0.9f), accent = new Color(1f, 0.85f, 0.3f), glow = new Color(0.8f, 0.3f, 1f) });
                    d.abilities.Add(Blaster("Gold Uzi", 2.6f, 6, 0.08f, 44f, 5f * k, new Color(1f, 0.85f, 0.3f), spread: 5f));
                    d.abilities.Add(Charge("Sugar Rush", 8f, 28f * k));
                    d.abilities.Add(Armor("Dealer's Vest", 13f));
                    d.abilities.Add(Enrage("Cornered", 0.35f));
                    return d;
                case "tomas":
                    d = Def("boss-tomas", "Tomas Vale", "Your Old Neighbour", "Unaugmented Human", level, 1.84f, 1200f, ThreatLevel.High);
                    d.meleeDamage = 18f * k;
                    Look(d, new HumanLook { build = HumanBuild.Male, outfit = Outfit.Jacket, skin = new Color(0.62f, 0.46f, 0.34f), hair = new Color(0.35f, 0.33f, 0.3f), hairStyle = 0,
                        top = new Color(0.25f, 0.3f, 0.38f), bottom = new Color(0.18f, 0.18f, 0.2f), shoes = new Color(0.1f, 0.08f, 0.06f), accent = new Color(0.9f, 0.7f, 0.3f) });
                    d.abilities.Add(Blaster("Old Revolver", 2.8f, 2, 0.4f, 46f, 11f * k, new Color(1f, 0.8f, 0.4f)));
                    d.abilities.Add(Charge("Desperate Rush", 9f, 22f * k));
                    var hold = Make<FinaleGuardAbility>("Yields", 0f, 0f, 0f, 0f, 0f, Red);
                    hold.holdAt = 0.15f;
                    d.abilities.Add(hold);
                    return d;
                case "rustjaw":
                {
                    d = Def("boss-rustjaw", "Rustjaw", "War-Frame RJ-40", "Decommissioned War Frame", level, 2.5f, 1900f, ThreatLevel.Critical);
                    d.meleeDamage = 30f * k; d.walkSpeed = 1.2f; d.runSpeed = 4f; d.attackInterval = 1.7f; d.meleeRange = 3f;
                    var src = FindBountyModel("Mordred");
                    if (src != null) { d.model = src.model; d.modelYaw = src.modelYaw; d.animatorController = src.animatorController; d.hunch = src.hunch; }
                    else Look(d, new HumanLook { build = HumanBuild.Heavy, outfit = Outfit.Worker, scale = 1.1f, skin = new Color(0.35f, 0.3f, 0.25f), top = new Color(0.4f, 0.2f, 0.08f),
                        bottom = new Color(0.3f, 0.15f, 0.06f), glow = new Color(1f, 0.4f, 0.1f) });
                    d.abilities.Add(Slam("Scrap Quake", 9f, 7f, 32f * k, new Color(1f, 0.45f, 0.1f)));
                    d.abilities.Add(Charge("Ram", 10f, 34f * k));
                    d.abilities.Add(Leap("Crane Drop", 14f, 32f * k, new Color(1f, 0.45f, 0.1f)));
                    d.abilities.Add(Armor("Scrap Plating", 12f));
                    d.abilities.Add(Enrage("Overheat", 0.3f));
                    return d;
                }
                case "ronin":
                {
                    d = Def("boss-ronin", "Ronin", "The Rogue Samurai Cyborg", "Skeletal Combat Cyborg", level, 2f, 2100f, ThreatLevel.Critical);
                    d.meleeDamage = 26f * k; d.runSpeed = 6.4f; d.attackInterval = 1f; d.meleeRange = 2.6f;
                    var src = FindBountyModel("CyborgKatana");
                    if (src != null) { d.model = src.model; d.modelYaw = src.modelYaw; d.animatorController = src.animatorController; d.hunch = src.hunch; }
                    else Look(d, RoninLook());
                    var cyan = new Color(0.4f, 0.9f, 1f);
                    d.abilities.Add(Charge("Charge", 7f, 26f * k));
                    var dash = Make<BlinkDashAbility>("Dash", 5f, 1.5f, 2f, 24f, 0.75f, cyan);
                    dash.damage = 18f * k;
                    d.abilities.Add(dash);
                    d.abilities.Add(Armor("Deflect", 10f));
                    d.abilities.Add(Blaster("CyberSlash", 4.5f, 3, 0.12f, 34f, 10f * k, cyan, spread: 12f, announce: true));
                    d.abilities.Add(Enrage("Bushido", 0.3f));
                    return d;
                }
                case "crane":
                    d = Def("boss-crane", "Percival Crane", "Marchetti's Accountant", "Financier", level, 1.84f, 1300f, ThreatLevel.High);
                    d.meleeDamage = 18f * k;
                    Look(d, new HumanLook { build = HumanBuild.Male, outfit = Outfit.Suit, skin = new Color(0.9f, 0.78f, 0.7f), hair = new Color(0.2f, 0.15f, 0.1f),
                        top = new Color(0.12f, 0.12f, 0.3f), bottom = new Color(0.1f, 0.1f, 0.25f), shoes = new Color(0.05f, 0.05f, 0.05f), accent = new Color(1f, 0.8f, 0.35f), glow = new Color(1f, 0.8f, 0.35f) });
                    d.abilities.Add(Blaster("Gold-Plated Pistol", 2.4f, 3, 0.2f, 52f, 10f * k, new Color(1f, 0.85f, 0.4f)));
                    d.abilities.Add(Armor("Kevlar Tux", 12f));
                    d.abilities.Add(Enrage("Margin Call", 0.35f));
                    return d;
                case "sloane":
                    d = Def("boss-sloane", "Sloane", "Stalbert's Fixer", "Political Fixer", level, 1.8f, 1350f, ThreatLevel.High);
                    d.meleeDamage = 18f * k;
                    Look(d, new HumanLook { build = HumanBuild.Female, outfit = Outfit.Suit, hairStyle = 3, skin = new Color(0.7f, 0.52f, 0.4f), hair = new Color(0.08f, 0.06f, 0.05f),
                        top = new Color(0.55f, 0.05f, 0.08f), bottom = new Color(0.1f, 0.1f, 0.1f), shoes = new Color(0.05f, 0.05f, 0.05f), accent = new Color(1f, 0.8f, 0.35f), glow = new Color(1f, 0.75f, 0.3f) });
                    d.abilities.Add(Blaster("Campaign Promise", 2.6f, 4, 0.12f, 50f, 8f * k, new Color(1f, 0.75f, 0.3f)));
                    d.abilities.Add(Leap("Spin Doctor", 11f, 26f * k, new Color(1f, 0.75f, 0.3f)));
                    d.abilities.Add(Make<BlinkDashAbility>("Exit Strategy", 7f, 2f, 3f, 22f, 0.6f, new Color(1f, 0.75f, 0.3f)));
                    return d;
                case "auctioneer":
                    d = Def("boss-auctioneer", "The Auctioneer", "Going, Going...", "Black-Market Broker", level, 1.95f, 1500f, ThreatLevel.Critical);
                    d.meleeDamage = 22f * k;
                    Look(d, new HumanLook { build = HumanBuild.Heavy, outfit = Outfit.Suit, scale = 1.04f, skin = new Color(0.85f, 0.7f, 0.6f), hair = new Color(0.9f, 0.9f, 0.9f),
                        top = new Color(0.08f, 0.08f, 0.08f), bottom = new Color(0.08f, 0.08f, 0.08f), shoes = new Color(0.5f, 0.35f, 0.1f), accent = new Color(1f, 0.85f, 0.3f), glow = new Color(1f, 0.85f, 0.3f) });
                    d.abilities.Add(Blaster("Gavel Cannon", 3f, 4, 0.15f, 48f, 9f * k, new Color(1f, 0.85f, 0.3f), spread: 4f));
                    d.abilities.Add(Slam("Sold!", 10f, 6.5f, 30f * k, new Color(1f, 0.85f, 0.3f)));
                    d.abilities.Add(Armor("Gilded Plating", 12f));
                    d.abilities.Add(Enrage("Final Bid", 0.35f));
                    return d;
                case "hale":
                    d = Def("boss-hale", "Commander Hale", "Marchetti's Shield", "Private Military", level, 1.98f, 1700f, ThreatLevel.Critical);
                    d.meleeDamage = 26f * k;
                    Look(d, new HumanLook { build = HumanBuild.Heavy, outfit = Outfit.Guard, scale = 1.05f, hairStyle = 2, skin = new Color(0.6f, 0.45f, 0.35f), hair = new Color(0.2f, 0.2f, 0.2f),
                        top = new Color(0.08f, 0.08f, 0.09f), bottom = new Color(0.07f, 0.07f, 0.08f), shoes = new Color(0.04f, 0.04f, 0.04f), accent = new Color(1f, 0.8f, 0.35f), glow = new Color(1f, 0.3f, 0.2f) });
                    d.abilities.Add(Blaster("Battle Rifle", 2.6f, 5, 0.1f, 54f, 7.5f * k, new Color(1f, 0.85f, 0.4f), spread: 3f));
                    d.abilities.Add(Slam("Breach Charge", 10f, 6.5f, 30f * k, new Color(1f, 0.5f, 0.2f)));
                    d.abilities.Add(Armor("Riot Plate", 11f));
                    d.abilities.Add(Enrage("No Retreat", 0.35f));
                    return d;
                case "warden":
                    d = Def("boss-warden", "HSC Warden Unit", "W-9 Custodian", "HSC Security Droid", level, 2.15f, 1600f, ThreatLevel.Critical);
                    d.meleeDamage = 26f * k; d.walkSpeed = 1.3f; d.runSpeed = 4.4f;
                    Look(d, new HumanLook { build = HumanBuild.Heavy, outfit = Outfit.Worker, scale = 1.1f, hairStyle = 2, skin = new Color(0.75f, 0.78f, 0.82f), hair = new Color(0.2f, 0.22f, 0.25f),
                        top = new Color(0.9f, 0.92f, 0.95f), bottom = new Color(0.75f, 0.78f, 0.82f), shoes = new Color(0.2f, 0.22f, 0.25f), accent = new Color(0.3f, 0.85f, 1f), glow = new Color(1f, 0.15f, 0.15f) });
                    d.abilities.Add(Blaster("Suppression Array", 3f, 6, 0.08f, 52f, 6f * k, new Color(1f, 0.25f, 0.2f), spread: 6f));
                    d.abilities.Add(Slam("Custodial Pulse", 9f, 7f, 30f * k, new Color(0.3f, 0.85f, 1f)));
                    d.abilities.Add(Armor("Hardened Shell", 10f));
                    return d;
                case "hunterkiller":
                    d = Def("boss-hk", "HSC Hunter-Killer", "Unit HK-1", "HSC Retrieval Cyborg", level, 1.95f, 1900f, ThreatLevel.Critical);
                    d.meleeDamage = 28f * k; d.runSpeed = 6.2f;
                    Look(d, new HumanLook { build = HumanBuild.Male, outfit = Outfit.Police, scale = 1.04f, hairStyle = 2, skin = new Color(0.82f, 0.84f, 0.88f), hair = new Color(0.1f, 0.1f, 0.1f),
                        top = new Color(0.9f, 0.93f, 0.96f), bottom = new Color(0.1f, 0.12f, 0.15f), shoes = new Color(0.05f, 0.05f, 0.05f), accent = new Color(0.3f, 0.85f, 1f), glow = new Color(0.3f, 0.85f, 1f) });
                    d.abilities.Add(Blaster("Retrieval Rifle", 2.4f, 5, 0.1f, 56f, 8f * k, new Color(0.3f, 0.85f, 1f), spread: 2.5f));
                    var hk = Make<BlinkDashAbility>("Pursuit", 5.5f, 1.5f, 2f, 24f, 0.75f, new Color(0.3f, 0.85f, 1f));
                    hk.damage = 20f * k;
                    d.abilities.Add(hk);
                    d.abilities.Add(Leap("Drop Pod", 12f, 30f * k, new Color(0.3f, 0.85f, 1f)));
                    d.abilities.Add(Enrage("Override", 0.35f));
                    return d;
            }
            Debug.LogWarning("[Story] Unknown boss " + id + ", using a heavy thug.");
            d = Grunt(Faction.Brawler, level, 0);
            d.maxHealth *= 5f;
            return d;
        }

        static HumanLook RoninLook() => new HumanLook
        {
            build = HumanBuild.Male, outfit = Outfit.Worker, scale = 1.05f, hairStyle = 1,
            skin = new Color(0.85f, 0.86f, 0.88f), hair = new Color(0.05f, 0.05f, 0.05f),
            top = new Color(0.08f, 0.08f, 0.1f), bottom = new Color(0.1f, 0.1f, 0.12f), shoes = new Color(0.05f, 0.05f, 0.05f),
            accent = new Color(0.4f, 0.9f, 1f), glow = new Color(0.4f, 0.9f, 1f),
        };

        // ================================================================== the classic story cast (kept for their old ids)

        public static BountyDefinition Droid() => Grunt(Faction.Droid, 1, 0);
        public static BountyDefinition Thug(int i) => Grunt(Faction.Rook, 12, i);
        public static BountyDefinition Guard(int i) => Grunt(Faction.Guard, 31, i);

        public static BountyDefinition Rook(int level = 12)
        {
            float k = DamageScale(level);
            var d = Def(RookId, "Rook", "The Landlord of Low Street", "Crime Boss", level, 1.95f, 1250f, ThreatLevel.High);
            d.walkSpeed = 1.7f; d.runSpeed = 5.4f; d.meleeDamage = 22f * k; d.meleeRange = 2.4f; d.attackInterval = 1.25f;
            Look(d, new HumanLook
            {
                build = HumanBuild.Heavy, outfit = Outfit.Coat, scale = 1.05f, hairStyle = 2,
                skin = new Color(0.45f, 0.32f, 0.24f), hair = new Color(0.05f, 0.04f, 0.04f),
                top = new Color(0.35f, 0.08f, 0.08f), bottom = new Color(0.06f, 0.06f, 0.07f), shoes = new Color(0.03f, 0.03f, 0.03f),
                accent = new Color(0.95f, 0.75f, 0.25f), glow = new Color(1f, 0.45f, 0.1f),
            });
            d.abilities.Add(Charge("Bull Rush", 9f, 26f * k));
            d.abilities.Add(Slam("Bottle Smash", 10f, 6f, 26f * k, new Color(1f, 0.55f, 0.2f)));
            d.abilities.Add(Blaster("Sawn-Off", 4f, 2, 0.35f, 34f, 10f * k, new Color(1f, 0.7f, 0.3f), spread: 6f));
            d.abilities.Add(Enrage("Last Call", 0.4f));
            return d;
        }

        public static BountyDefinition Marchetti(int level = 31)
        {
            float k = DamageScale(level);
            var d = Def(MarchettiId, "Silvio Marchetti", "The Host", "Crime Boss", level, 1.9f, 1500f, ThreatLevel.Critical);
            d.walkSpeed = 1.5f; d.runSpeed = 5.2f; d.meleeDamage = 24f * k; d.meleeRange = 2.3f; d.attackInterval = 1.2f;
            // The business-suit model from the HSC board (Victor Halloway's), in a different suit.
            var suit = FindBountyModel("BusinessMan");
            if (suit != null) { d.model = suit.model; d.modelYaw = suit.modelYaw; d.animatorController = suit.animatorController; d.hunch = suit.hunch; }
            else Look(d, new HumanLook
            {
                build = HumanBuild.Male, outfit = Outfit.Suit, scale = 1.04f,
                skin = new Color(0.8f, 0.62f, 0.5f), hair = new Color(0.55f, 0.55f, 0.56f),
                top = new Color(0.85f, 0.82f, 0.75f), bottom = new Color(0.8f, 0.78f, 0.7f), shoes = new Color(0.25f, 0.15f, 0.1f),
                accent = new Color(0.9f, 0.75f, 0.3f),
            });
            d.abilities.Add(Blaster("Room Service", 3f, 5, 0.12f, 46f, 7f * k, new Color(1f, 0.85f, 0.35f), spread: 3f));
            d.abilities.Add(Leap("Do Not Disturb", 11f, 26f * k, new Color(1f, 0.8f, 0.3f)));
            d.abilities.Add(Armor("Bulletproof Lining", 14f));
            d.abilities.Add(Enrage("Checkout Time", 0.35f));
            return d;
        }

        /// <summary>The daughter, HSC-MED-0002: the scan model, arc bolts, blinks, an overload pulse. Can't be killed (the finale takes over).</summary>
        public static BountyDefinition Daughter(int level = 30)
        {
            float k = DamageScale(level);
            var d = Def(DaughterId, "HSC-MED-0002", "The Rogue Cyborg", "Perfectly Compatible Cyborg", level, 1.7f, 2300f, ThreatLevel.Critical);
            d.walkSpeed = 1.8f; d.runSpeed = 6.2f; d.meleeDamage = 20f * k; d.meleeRange = 2.1f; d.attackInterval = 1.1f;
            d.aggroRange = 60f;
            d.hunch = 3f;
            var def = Characters.CharacterRoster.Find("daughter");
            if (def != null && def.model != null) { d.model = def.model; d.modelYaw = def.modelYaw; }
            else Look(d, new HumanLook
            {
                build = HumanBuild.Female, outfit = Outfit.Dress, hairStyle = 1,
                skin = new Color(0.78f, 0.58f, 0.45f), hair = new Color(0.22f, 0.13f, 0.07f),
                top = new Color(0.85f, 0.85f, 0.9f), bottom = new Color(0.8f, 0.8f, 0.85f), shoes = new Color(0.9f, 0.9f, 0.92f),
                accent = Pink, glow = Pink,
            });
            d.abilities.Add(Blaster("Arc Bolts", 2.6f, 4, 0.15f, 48f, 8f * k, Pink, spread: 2.5f, announce: true));
            var blink = Make<BlinkDashAbility>("Blink", 6.5f, 1.5f, 3f, 26f, 0.75f, Pink);
            blink.damage = 16f * k;
            d.abilities.Add(blink);
            d.abilities.Add(Slam("Overload Pulse", 11f, 7.5f, 26f * k, Pink));
            d.abilities.Add(Leap("Arc Leap", 13f, 24f * k, Pink));
            d.abilities.Add(Enrage("Overclock", 0.45f));
            d.abilities.Add(Make<FinaleGuardAbility>("Finale", 0f, 0f, 0f, 0f, 0f, Pink));
            return d;
        }

        // ================================================================== building blocks

        static BountyDefinition Def(string id, string name, string alias, string classification, int level, float height, float baseHealth, ThreatLevel threat = ThreatLevel.Moderate)
        {
            var d = ScriptableObject.CreateInstance<BountyDefinition>();
            d.name = id;
            d.hideFlags = HideFlags.DontSave;
            d.bountyId = id;
            d.subjectName = name;
            d.alias = alias;
            d.classification = classification;
            d.caseNumber = "STORY";
            d.status = "Story";
            d.reward = 0;
            d.zone = ZoneId.Downtown;
            d.recommendedLevel = Mathf.Max(1, level);
            d.height = height;
            d.maxHealth = Mathf.Round(baseHealth * HealthScale(level));
            d.aggroRange = 45f;
            d.leashRange = 200f;
            d.repeatable = false;
            // A crew in the arena makes every one of them tougher (bosses more so, see Boss).
            d.coopHealthPerHunter = 0.5f; d.coopDamagePerHunter = 0.12f; d.coopAggressionPerHunter = 0.1f; d.coopSpeedPerHunter = 0.03f;
            d.storyEncounter = true;
            d.threat = threat;
            d.hunch = 4f;
            return d;
        }

        static void Look(BountyDefinition d, HumanLook look)
        {
            d.female = look.build == HumanBuild.Female;   // speaks with a woman's voice (VoiceCast.Boss)
            d.buildModel = p => Human(p, look);
        }

        static BountyDefinition FindBountyModel(string id)
        {
            foreach (var b in Resources.LoadAll<BountyDefinition>("Bounties"))
                if (b != null && (b.name == id || b.bountyId == id) && b.model != null) return b;
            return null;
        }

        /// <summary>A person built in code, with tight bounds (the shared body's bounds are loose) and no rig of its own.</summary>
        static GameObject Human(Transform parent, HumanLook look)
        {
            var rig = HumanFactory.Create(look, parent, "Model");
            if (rig == null) return null;
            var go = rig.gameObject;
            UnityEngine.Object.DestroyImmediate(rig);   // the bounty adds its own
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr.sharedMesh == null || smr.rootBone == null) continue;
                var baked = new Mesh();
                smr.BakeMesh(baked, false);
                var b = baked.bounds;   // in the renderer's space
                var c = smr.rootBone.InverseTransformPoint(smr.transform.TransformPoint(b.center));
                smr.localBounds = new Bounds(c, b.size + Vector3.one * 0.05f);
                UnityEngine.Object.Destroy(baked);
            }
            return go;
        }

        static T Make<T>(string name, float cooldown, float first, float min, float max, float chance, Color color) where T : BountyAbility
        {
            var a = ScriptableObject.CreateInstance<T>();
            a.name = name;
            a.hideFlags = HideFlags.DontSave;
            a.abilityName = name;
            a.cooldown = cooldown;
            a.firstUseDelay = first;
            a.minRange = min;
            a.maxRange = max;
            a.chance = chance;
            a.color = color;
            return a;
        }

        static BlasterAbility Blaster(string name, float cooldown, int shots, float interval, float speed, float damage, Color color, float spread = 3.5f, bool announce = false)
        {
            var a = Make<BlasterAbility>(name, cooldown, 1f, 2.5f, 34f, 0.85f, color);
            a.shots = shots;
            a.interval = interval;
            a.boltSpeed = speed;
            a.damage = damage;
            a.spread = spread;
            a.announce = announce;
            a.windUp = 0.35f;
            return a;
        }

        static ChargeAbility Charge(string name, float cooldown, float damage)
        {
            var a = Make<ChargeAbility>(name, cooldown, 2f, 5f, 18f, 0.6f, Red);
            a.damage = damage;
            a.speed = 13f;
            a.knockback = 11f;
            return a;
        }

        static GroundSlamAbility Slam(string name, float cooldown, float radius, float damage, Color color)
        {
            var a = Make<GroundSlamAbility>(name, cooldown, 2f, 0f, radius * 0.8f, 0.7f, color);
            a.radius = radius;
            a.damage = damage;
            a.windUp = 0.85f;
            return a;
        }

        static LeapStrikeAbility Leap(string name, float cooldown, float damage, Color color)
        {
            var a = Make<LeapStrikeAbility>(name, cooldown, 3f, 6f, 20f, 0.5f, color);
            a.damage = damage;
            return a;
        }

        static EnrageAbility Enrage(string name, float below)
        {
            var a = Make<EnrageAbility>(name, 999f, 0f, 0f, 999f, 1f, Red);
            a.healthThreshold = below;
            return a;
        }

        static ArmorPlatingAbility Armor(string name, float cooldown)
        {
            var a = Make<ArmorPlatingAbility>(name, cooldown, 4f, 0f, 999f, 0.5f, new Color(0.9f, 0.8f, 0.4f));
            a.duration = 4f;
            return a;
        }
    }
}
