using System.Collections.Generic;
using GameHUD;
using UnityEngine;

namespace Shop
{
    /// <summary>The kinds of staffed shops in the city.</summary>
    public enum ShopKind
    {
        /// <summary>Weapons and ammo.</summary>
        Guns,
        /// <summary>24/7 corner store: ammo, meds and gear (no weapons).</summary>
        General,
        /// <summary>Meds and stims.</summary>
        Pharmacy,
        /// <summary>Back-street clinic: meds and stims, a bit dearer.</summary>
        Clinic,
    }

    /// <summary>
    /// Everything that makes one staffed shop different: its name, the person behind the counter, what they say
    /// and what they sell. A shop is picked by kind and a stable number (the city seed's shop index), so every
    /// player in a co-op game sees the same shops. What each shop sells comes from the default catalog
    /// (Assets/Shop/Resources/Shop/DefaultCatalog), filtered by the shop's kind; prices there apply.
    /// </summary>
    public static class ShopDirectory
    {
        public sealed class Profile
        {
            public ShopKind kind;
            /// <summary>Stock tier: the city zone the shop is in (0 Downtown, 1 Subs, 2 Slums, 3 Rich; -1 = everything).</summary>
            public int tier = -1;
            public string shopName, sign, tagline, keeperName, keeperTitle;
            public Color accent;
            public string[] greetings, pitches, work, farewells, thanks;
            /// <summary>What's read aloud for each of <see cref="pitches"/>: a fixed line without the item and price, so it has a baked voice file.</summary>
            public string[] pitchesSpoken;
            public ShopCatalog catalog;

            /// <summary>A random pitch: the text, and what's read aloud for it (null = the text).</summary>
            public (string text, string spoken) RandomPitch()
            {
                if (pitches == null || pitches.Length == 0) return ("", null);
                int i = Random.Range(0, pitches.Length);
                return (pitches[i], pitchesSpoken != null && i < pitchesSpoken.Length ? pitchesSpoken[i] : null);
            }
        }

        // ------------------------------------------------------------------ names and lines

        static readonly string[] GunShops = { "IRONWORKS ARMS", "HARDLINE GUNS", "BRASS & BARREL", "LAST CALL ARMORY" };
        static readonly string[] Stores = { "NIGHT OWL 24/7", "QUIK-STOP MART", "LUCKY SEVEN MART", "CORNER KING 24/7" };
        static readonly string[] Pharmacies = { "PATCH-UP PHARMACY", "GREEN CROSS MEDS", "NIGHTSHIFT CHEMIST" };
        static readonly string[] Clinics = { "STITCHWORK CLINIC", "BACK ALLEY MEDICAL", "DOC SPARROW'S" };

        static readonly string[] GunKeepers = { "Rook", "Marcus Vane", "Big Lou", "Kestrel", "Dex Halloran" };
        static readonly string[] StoreKeepers = { "Mack", "Benny Cho", "Old Sal", "Pritam", "Tommy Two-Shifts" };
        static readonly string[] PharmKeepers = { "Jun Park", "Ivo Brandt", "Theo", "Nurse Okafor" };
        static readonly string[] ClinicKeepers = { "Doc Sparrow", "Dr. Ilya Varga", "Stitches", "Doc Ambrose" };

        static readonly Dictionary<ShopKind, string[]> Greetings = new Dictionary<ShopKind, string[]>
        {
            [ShopKind.Guns] = new[]
            {
                "Easy with the trigger finger. Browsing or buying?",
                "Welcome in. Everything on the wall is clean and legal. Mostly.",
                "Hunter, right? I can tell by the way you check the exits.",
                "You look like someone with a bounty to collect. Let's get you loaded.",
            },
            [ShopKind.General] = new[]
            {
                "Hey hey, open all night. What do you need?",
                "Welcome to the only honest counter on this block.",
                "Rounds, patches, bags. If it's not here, you don't need it.",
                "Long night? Long night. What can I get you?",
            },
            [ShopKind.Pharmacy] = new[]
            {
                "Hello. Anything bleeding I should know about?",
                "Take a number. Oh, it's just you. What do you need?",
                "Stims are on the left, trauma kits behind me. What'll it be?",
            },
            [ShopKind.Clinic] = new[]
            {
                "Sit, don't sit, I don't care. You buying or bleeding?",
                "Another hunter. You lot keep me in business.",
                "Don't touch the arms, they're calibrated. What do you need?",
            },
        };

        static readonly Dictionary<ShopKind, string[]> Work = new Dictionary<ShopKind, string[]>
        {
            [ShopKind.Guns] = new[] { "Work? Check the HSC network on a laptop. The big contracts pay best if you bring the right gun." },
            [ShopKind.General] = new[] { "I just sell snacks and ammo, friend. The bounty boards are on the HSC network. Your laptop's got it." },
            [ShopKind.Pharmacy] = new[] { "I patch people up, I don't send them out. But I hear the HSC network has plenty of contracts." },
            [ShopKind.Clinic] = new[] { "Half my patients came off an HSC contract. Grab one on your laptop, then come back here after." },
        };

        static readonly string[] Farewells = { "Stay sharp out there.", "Come back alive.", "See you around.", "Don't be a stranger." };
        static readonly string[] Thanks = { "Pleasure doing business.", "Good choice. Use it well.", "Thanks. Come back soon.", "That'll keep you breathing." };
        static readonly string[] NoSale = { "Window shopping's free. Come back when you're ready.", "No rush. I'll be here.", "Maybe next time." };

        public static string NoSaleLine(int n) => NoSale[(n & 0x7fffffff) % NoSale.Length];

        // What's read aloud for each kind of pitch. The text names the item and its price; the voice says a fixed
        // line instead, so every pitch has a baked file.
        const string WeaponPitchSpoken = "This one? Fresh off the bench. Say the word and it's yours.";
        const string AmmoPitchSpoken = "Never leave without spare rounds.";
        const string HealthPitchSpoken = "Patch yourself up with this. Cheaper than a funeral.";
        const string TrinketPitchSpoken = "Keep this one on you. It pays for itself.";
        const string CharmPitchSpoken = "That one's a lucky charm. Can't hurt.";
        const string OtherPitchSpoken = "Grab one of these. You'll thank me later.";
        const string BareShelvesPitch = "Shelves are a bit bare today. Have a look anyway.";

        // ------------------------------------------------------------------ profiles

        static readonly Dictionary<(ShopKind, int, int), Profile> Cache = new Dictionary<(ShopKind, int, int), Profile>();

        /// <summary>
        /// The highest item level a shop in each zone stocks (Downtown, Subs, Slums, Rich): hardware gets heavier
        /// the further out you go, and the best gear is only sold in the Rich district. Locked items still show
        /// (with their level) so there's something to work towards.
        /// </summary>
        public static readonly int[] TierLevelCap = { 12, 18, 25, 99 };

        static readonly string[] GunTaglines =
        {
            "Starter iron and sidearms. Everybody starts somewhere.",
            "Firearms, ammunition, no questions.",
            "Heavy hardware for heavy streets. Cash up front.",
            "Top-shelf arms for elite hunters.",
        };

        /// <summary>The stock tier of a shop standing at <paramref name="position"/> (its city zone).</summary>
        public static int TierAt(Vector3 position) =>
            Districts.CityZones.HasLayout ? Mathf.Clamp((int)Districts.CityZones.ZoneAt(position), 0, TierLevelCap.Length - 1) : -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Cache.Clear();

        /// <summary>The shop of <paramref name="kind"/> number <paramref name="index"/> (stable: same index, same shop).</summary>
        public static Profile Get(ShopKind kind, int index) => Get(kind, index, -1);

        /// <summary>
        /// The shop of <paramref name="kind"/> number <paramref name="index"/> in stock tier <paramref name="tier"/>
        /// (<see cref="TierAt"/>; -1 = stocks everything).
        /// </summary>
        public static Profile Get(ShopKind kind, int index, int tier)
        {
            tier = Mathf.Clamp(tier, -1, TierLevelCap.Length - 1);
            if (Cache.TryGetValue((kind, index, tier), out var p) && p.catalog != null) return p;
            int n = Mathf.Abs(index);
            p = new Profile { kind = kind, tier = tier };
            switch (kind)
            {
                case ShopKind.Guns:
                    p.shopName = GunShops[n % GunShops.Length]; p.sign = "GUNS & AMMO";
                    p.tagline = tier >= 0 ? GunTaglines[tier] : "Firearms, ammunition, no questions.";
                    p.keeperName = GunKeepers[n % GunKeepers.Length]; p.keeperTitle = "Gunsmith";
                    p.accent = new Color(1f, 0.42f, 0.18f);
                    break;
                case ShopKind.General:
                    p.shopName = Stores[n % Stores.Length]; p.sign = "OPEN 24/7";
                    p.tagline = "Ammo, meds and gear. Open all night.";
                    p.keeperName = StoreKeepers[n % StoreKeepers.Length]; p.keeperTitle = "Shopkeeper";
                    p.accent = new Color(0.25f, 0.85f, 1f);
                    break;
                case ShopKind.Pharmacy:
                    p.shopName = Pharmacies[n % Pharmacies.Length]; p.sign = "PHARMACY";
                    p.tagline = "Stims, trauma kits and painkillers.";
                    p.keeperName = PharmKeepers[n % PharmKeepers.Length]; p.keeperTitle = "Pharmacist";
                    p.accent = new Color(0.25f, 1f, 0.55f);
                    break;
                default:
                    p.shopName = Clinics[n % Clinics.Length]; p.sign = "CLINIC";
                    p.tagline = "Patch-ups and supplies, cash up front.";
                    p.keeperName = ClinicKeepers[n % ClinicKeepers.Length]; p.keeperTitle = "Street doctor";
                    p.accent = new Color(0.35f, 0.95f, 0.95f);
                    break;
            }
            p.greetings = Greetings[kind];
            p.work = Work[kind];
            p.farewells = Farewells;
            p.thanks = Thanks;
            p.catalog = BuildCatalog(p);
            BuildPitches(p);
            Cache[(kind, index, tier)] = p;
            return p;
        }

        /// <summary>What a kind of shop stocks: entries of the default catalog, by tab.</summary>
        public static bool Sells(ShopKind kind, ItemDefinition item)
        {
            var tab = ShopCatalog.Tab(item);
            switch (kind)
            {
                case ShopKind.Guns: return tab == ShopCatalog.ShopTab.Weapons || tab == ShopCatalog.ShopTab.Ammo;
                case ShopKind.General:
                    return tab == ShopCatalog.ShopTab.Ammo || tab == ShopCatalog.ShopTab.Health || tab == ShopCatalog.ShopTab.Gear ||
                           tab == ShopCatalog.ShopTab.Trinkets || tab == ShopCatalog.ShopTab.Other;   // trinkets, beer...
                default: return tab == ShopCatalog.ShopTab.Health;
            }
        }

        static ShopCatalog BuildCatalog(Profile p)
        {
            var src = ShopCatalog.Default;
            var c = ScriptableObject.CreateInstance<ShopCatalog>();
            c.name = p.shopName;
            c.hideFlags = HideFlags.DontSave;
            c.shopName = p.shopName;
            c.tagline = p.tagline + "  Served by " + p.keeperName + ".";
            c.accent = p.accent;
            float markup = p.kind == ShopKind.Clinic ? 1.2f : p.kind == ShopKind.General ? 1.1f : 1f;
            int cap = p.tier >= 0 ? TierLevelCap[p.tier] : int.MaxValue;
            if (src != null)
                foreach (var e in src.entries)
                {
                    if (e?.item == null || !Sells(p.kind, e.item)) continue;
                    if (e.RequiredLevel > cap) continue;   // this zone's shops don't carry it
                    c.entries.Add(new ShopCatalog.Entry { item = e.item, amount = e.amount, price = (long)Mathf.Round(e.price * markup), requiredLevel = e.requiredLevel });
                }
            return c;
        }

        /// <summary>Fills <see cref="Profile.pitches"/> and, line for line, <see cref="Profile.pitchesSpoken"/>.</summary>
        static void BuildPitches(Profile p)
        {
            var list = new List<string>();
            var spoken = new List<string>();
            void Add(string text, string said) { list.Add(text); spoken.Add(said); }
            foreach (var e in p.catalog.entries)
            {
                if (e?.item == null) continue;
                string name = e.Title;
                switch (ShopCatalog.Tab(e.item))
                {
                    case ShopCatalog.ShopTab.Weapons: Add($"The {e.item.DisplayName}? Fresh off the bench. ${e.price:N0} and it's yours.", WeaponPitchSpoken); break;
                    case ShopCatalog.ShopTab.Ammo: Add($"Never leave without spare rounds. {name}, ${e.price:N0}.", AmmoPitchSpoken); break;
                    case ShopCatalog.ShopTab.Health: Add($"{name}. ${e.price:N0}. Cheaper than a funeral.", HealthPitchSpoken); break;
                    case ShopCatalog.ShopTab.Trinkets when e.item is TrinketDefinition t:
                        var perks = new List<string>();
                        t.Describe(perks);
                        if (perks.Count > 0) Add($"The {e.item.DisplayName}. Keep it on you: {perks[0]}. ${e.price:N0}.", TrinketPitchSpoken);
                        else Add($"The {e.item.DisplayName}, ${e.price:N0}. Lucky charm.", CharmPitchSpoken);
                        break;
                    default: Add($"{name} for ${e.price:N0}. You'll thank me later.", OtherPitchSpoken); break;
                }
            }
            if (list.Count == 0) Add(BareShelvesPitch, null);
            p.pitches = list.ToArray();
            p.pitchesSpoken = spoken.ToArray();
        }

        // ------------------------------------------------------------------ baked voice lines

        /// <summary>
        /// Every shopkeeper line in each of the city's men's voices (a keeper's voice is one of them, picked from their
        /// name). Tools ▸ Voices ▸ Bake Voice Lines makes the files.
        /// </summary>
        [Voices.VoiceScript]
        static IEnumerable<Voices.ScriptedLine> VoiceLines()
        {
            var shared = new List<string>(Farewells);
            shared.AddRange(Thanks);
            shared.AddRange(NoSale);
            shared.AddRange(new[] { WeaponPitchSpoken, AmmoPitchSpoken, HealthPitchSpoken, TrinketPitchSpoken, CharmPitchSpoken, OtherPitchSpoken, BareShelvesPitch });
            var all = new List<Voices.VoiceProfile>(Voices.VoiceCast.CityVoices(false));
            foreach (ShopKind kind in System.Enum.GetValues(typeof(ShopKind)))
            {
                string where = "City: shopkeeper (" + kind + ")";
                foreach (var v in all)
                {
                    foreach (var l in Greetings[kind]) yield return new Voices.ScriptedLine(v, l, null, where);
                    foreach (var l in Work[kind]) yield return new Voices.ScriptedLine(v, l, null, where);
                }
            }
            foreach (var v in all)
                foreach (var l in shared) yield return new Voices.ScriptedLine(v, l, null, "City: shopkeeper");
        }
    }
}
