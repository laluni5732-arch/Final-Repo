using System.Collections.Generic;
using Devices;
using Districts;
using GameHUD;
using UnityEngine;

namespace Story
{
    /// <summary>
    /// HSC gigs: repeatable side jobs for grinding between story missions (and the only work in Downtown, where no
    /// bounties spawn). After the first mission, amber beacon doors stand in up to three districts you're allowed into,
    /// the highest ones first. A gig is a short generated mission (clear a place out, hold it, recover a crate, plant
    /// charges, take down a lieutenant) at your level (within the district's range), paying XP and cash. Doing one
    /// puts up a new one in that district a minute later. Gigs aren't saved: a fresh set every session.
    /// </summary>
    public static class StoryGigs
    {
        /// <summary>Inside a gig's arena.</summary>
        public static bool InGig => StoryMissions.Runner != null && StoryMissions.Runner.InGig;
        /// <summary>Gigs are handed out once the first story mission is done.</summary>
        public static bool Unlocked => StoryState.TutorialDone && StoryState.MissionIndex >= 1;
        /// <summary>The gig doors standing in the city right now (tests).</summary>
        public static IEnumerable<Transform> Doors => _board != null ? _board.Doors() : new Transform[0];
        /// <summary>Gigs done this session.</summary>
        public static int DoneThisSession { get; private set; }
        /// <summary>Tests: seconds before a done gig's district gets a new one (default 60).</summary>
        public static float Cooldown = 60f;

        static GigBoard _board;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _board = null;
            DoneThisSession = 0;
            Cooldown = 60f;
        }

        public static void Begin()
        {
            if (_board != null) return;
            _board = new GameObject("HSC Gigs").AddComponent<GigBoard>();
        }

        /// <summary>Tests: go into the gig in <paramref name="zone"/> (or the first one standing).</summary>
        public static bool EnterNow(ZoneId? zone = null) => _board != null && _board.EnterNow(zone);

        /// <summary>The district's level range for gigs: what its enemies can be.</summary>
        public static void Range(ZoneId z, out int min, out int max)
        {
            switch (z)
            {
                case ZoneId.Subs: min = 3; max = 14; break;
                case ZoneId.Slums: min = 12; max = 24; break;
                case ZoneId.Rich: min = 22; max = 50; break;
                default: min = 1; max = 7; break;
            }
        }

        internal static void Completed(MissionDef m)
        {
            long xp = m.Xp;
            if (xp > 0) Progression.PlayerProgress.AddXp(xp, "HSC gig");
            if (m.cash > 0)
            {
                var acct = NetAccounts.Current;
                if (acct != null) { Bank.Deposit(acct, m.cash, "HSC // gig: " + m.title); HscDebt.WorkPaid(acct, m.cash, DebtSource.Mission, "Gig: " + m.title); }   // the work pays the HSC debt too
            }
            DoneThisSession++;
            HUDFeed.Post("GIG COMPLETE", m.title + "  //  +" + xp.ToString("N0") + " XP  //  $" + m.cash.ToString("N0"), m.color);
            Progression.PlayerProgress.AddStat("gigs", 1d);
            StoryState.GigsDone++;
            if (_board != null) _board.Done(m);
            if (GameMenu.GameFlow.InGame) GameMenu.GameFlow.Save(false);
        }

        /// <summary>Co-op: a crewmate's gig you fought through with them is done. Same pay; your own gig board stays as it is.</summary>
        internal static void CrewCompleted(MissionDef m)
        {
            long xp = m.Xp;
            if (xp > 0) Progression.PlayerProgress.AddXp(xp, "Crew gig");
            if (m.cash > 0)
            {
                var acct = NetAccounts.Current;
                if (acct != null) { Bank.Deposit(acct, m.cash, "HSC // crew gig: " + m.title); HscDebt.WorkPaid(acct, m.cash, DebtSource.Mission, "Crew gig: " + m.title); }   // the work pays the HSC debt too
            }
            DoneThisSession++;
            HUDFeed.Post("CREW GIG COMPLETE", m.title + "  //  +" + xp.ToString("N0") + " XP  //  $" + m.cash.ToString("N0"), m.color);
            Progression.PlayerProgress.AddStat("gigs", 1d);
            StoryState.GigsDone++;
            if (GameMenu.GameFlow.InGame) GameMenu.GameFlow.Save(false);
        }

        // ================================================================== making a gig

        static readonly Color Amber = new Color(1f, 0.72f, 0.22f);

        static readonly string[] Titles = { "Clear Out", "Hold the Line", "Recovery", "Sabotage", "Lieutenant" };

        /// <summary>The Collector's first word about gigs.</summary>
        internal static readonly RadioLine[] IntroLines =
        {
            new RadioLine(Speaker.Collector, "Between my jobs, you'll take HSC gigs. Amber beacons. Small work, small pay, and it keeps your hardware warm."),
            new RadioLine(Speaker.Collector, "You'll want the levels. The Slums don't let in hunters under level twelve, and Rich wants twenty-two."),
        };

        internal static MissionDef Make(ZoneId zone, int seed)
        {
            Range(zone, out int min, out int max);
            return Make(zone, seed, Mathf.Clamp(Progression.PlayerProgress.Level, min, max));
        }

        /// <summary>The gig <paramref name="seed"/> makes at <paramref name="level"/> (the same one in every hunter's game).</summary>
        internal static MissionDef Make(ZoneId zone, int seed, int level)
        {
            var rng = new System.Random(seed);
            int kind = rng.Next(Titles.Length);
            Faction f = PickFaction(zone, rng);
            var (arena, variant) = PickArena(zone, rng);
            var m = new MissionDef
            {
                id = "gig-" + zone.ToString().ToLowerInvariant() + "-" + seed,
                number = 0,
                title = "HSC Gig: " + Titles[kind],
                zone = zone,
                level = level,
                giver = Giver.Collector,
                arena = arena,
                variant = variant,
                doorTitle = "HSC GIG",
                doorSub = Titles[kind],
                caption = "HSC GIG  //  " + Titles[kind].ToUpperInvariant(),
                color = Amber,
                xpShare = 0.22f,
                cash = 2000 + 1500L * level,
                interiorless = arena == ArenaKind.Yard || arena == ArenaKind.Scrapyard,
                gigSeed = seed,
            };
            int n = 4 + level / 8;
            switch (kind)
            {
                case 0:
                    m.Kill(f, n + 1, "Clear the place out");
                    m.Wave(f, 2 + level / 10, "Deal with their backup");
                    break;
                case 1:
                    m.Kill(f, 3, "Take the place");
                    m.Survive(f, 40f, "Hold it for HSC");
                    break;
                case 2:
                    m.Kill(f, n, "Clear out the squatters");
                    m.Use(PropKind.Crate, "Grab the HSC crate", "Recover the HSC crate");
                    break;
                case 3:
                    m.Kill(f, n - 1, "Take out the guards");
                    m.Multi(PropKind.Charge, 3, "Plant the charge", "Plant the charges");
                    break;
                default:
                    m.Kill(f, n - 1, "Take out the lieutenant's crew");
                    m.Boss("lt:" + f, "Take down the lieutenant");
                    m.xpShare = 0.26f;
                    m.cash += 1000L * level;
                    break;
            }
            m.onEnter = new[] { new RadioLine(Speaker.Collector, GigLine(kind, rng)) };
            return m;
        }

        static string GigLine(int kind, System.Random rng)
        {
            string[][] lines =
            {
                new[] { "HSC wants this building empty. You're the eviction notice.", "Clear it out. Bill us for the ammunition. We won't pay it." },
                new[] { "HSC is moving in. Hold the place until the paperwork clears.", "Hold it. They'll come back for it. Make them regret it." },
                new[] { "Somebody lifted an HSC crate. It's in there. Bring it back sealed.", "One crate, HSC seal. Don't open it. I'll know." },
                new[] { "The owners refused our offer. Make the building... less valuable.", "Three charges. Then it's a demolition, and demolitions are cheap." },
                new[] { "There's a lieutenant in there who owes HSC more than you do. Collect.", "A mid-level nobody with a big mouth. Close it." },
            };
            var set = lines[Mathf.Clamp(kind, 0, lines.Length - 1)];
            return set[rng.Next(set.Length)];
        }

        static Faction PickFaction(ZoneId z, System.Random rng)
        {
            Faction[] pool = z switch
            {
                ZoneId.Subs => new[] { Faction.Smuggler, Faction.Thug, Faction.Security },
                ZoneId.Slums => new[] { Faction.Crew, Faction.Ghoul, Faction.Scrapper, Faction.Cook, Faction.Enforcer },
                ZoneId.Rich => new[] { Faction.Security, Faction.Enforcer, Faction.Security },
                _ => new[] { Faction.Thug, Faction.Security, Faction.Droid },
            };
            return pool[rng.Next(pool.Length)];
        }

        static (ArenaKind, int) PickArena(ZoneId z, System.Random rng)
        {
            (ArenaKind, int)[] pool = z switch
            {
                ZoneId.Subs => new[] { (ArenaKind.House, 0), (ArenaKind.House, 1), (ArenaKind.Garage, 1), (ArenaKind.Yard, 0), (ArenaKind.Warehouse, 0) },
                ZoneId.Slums => new[] { (ArenaKind.Warehouse, 1), (ArenaKind.Tunnel, 0), (ArenaKind.House, 3), (ArenaKind.Yard, 1), (ArenaKind.Lab, 3), (ArenaKind.Scrapyard, 0) },
                ZoneId.Rich => new[] { (ArenaKind.Mansion, 0), (ArenaKind.Office, 2), (ArenaKind.Garage, 2), (ArenaKind.Vault, 0), (ArenaKind.Pawn, 1) },
                _ => new[] { (ArenaKind.Garage, 0), (ArenaKind.Warehouse, 0), (ArenaKind.Office, 0), (ArenaKind.Lab, 1), (ArenaKind.ServerRoom, 0) },
            };
            return pool[rng.Next(pool.Length)];
        }

        // ================================================================== the doors

        sealed class GigBoard : MonoBehaviour
        {
            sealed class Slot
            {
                public ZoneId zone;
                public MissionDef gig;
                public StoryProp door;
                public float readyAt;
                public int level;
            }

            readonly Dictionary<ZoneId, Slot> _slots = new Dictionary<ZoneId, Slot>();
            float _next;
            int _seed = System.Environment.TickCount & 0xffff;
            bool _announced;

            internal IEnumerable<Transform> Doors()
            {
                foreach (var s in _slots.Values) if (s.door != null) yield return s.door.transform;
            }

            void Update()
            {
                if (Time.time < _next) return;
                _next = Time.time + 2f;
                try { Refresh(); }
                catch (System.Exception e) { Debug.LogException(e); }
            }

            void Refresh()
            {
                if (!GameMenu.GameFlow.InGame || !CityZones.HasLayout) return;
                var wanted = new List<ZoneId>();
                if (Unlocked)
                    for (int z = (int)ZoneId.Rich; z >= (int)ZoneId.Downtown && wanted.Count < 3; z--)
                        if (!CityZones.OwnLocked((ZoneId)z)) wanted.Add((ZoneId)z);   // your own level (a crewmate's open districts aren't your gigs)
                foreach (ZoneId z in System.Enum.GetValues(typeof(ZoneId)))
                {
                    _slots.TryGetValue(z, out var s);
                    bool want = wanted.Contains(z);
                    if (!want)
                    {
                        if (s != null && s.door != null && !InGig) Remove(s);
                        continue;
                    }
                    if (s == null) _slots[z] = s = new Slot { zone = z };
                    if (InGig) continue;
                    // A gig made at a much lower level than you are now: swap it for a fresh one.
                    Range(z, out int min, out int max);
                    int lvl = Mathf.Clamp(Progression.PlayerProgress.Level, min, max);
                    if (s.door != null && lvl - s.level >= 3) Remove(s);
                    if (s.door == null && Time.time >= s.readyAt) Put(s, lvl);
                }
                if (Unlocked && !_announced && wanted.Count > 0)
                {
                    _announced = true;
                    if (!StoryState.HasFlag("gigs-intro"))
                    {
                        StoryState.SetFlag("gigs-intro");
                        StoryMissions.Say(IntroLines, "HSC GIGS", Amber);
                    }
                }
            }

            void Put(Slot s, int lvl)
            {
                _seed = (_seed * 1103515245 + 12345) & 0x7fffffff;
                var m = Make(s.zone, _seed);
                if (!StoryMissionRunner.SidewalkSpot(s.zone, m.id, out var pos, out var facing)) return;
                // Not on top of the story's own door.
                var story = StoryMissions.Door;
                if (story != null && (story.position - pos).sqrMagnitude < 25f * 25f)
                    if (!StoryMissionRunner.SidewalkSpot(s.zone, m.id + "b", out pos, out facing)) return;
                var p = StoryMissionRunner.BuildPost(pos, facing, "HSC GIG", m.doorSub, "LEVEL " + m.level + "  //  $" + m.cash.ToString("N0"), Amber, new Color(0.3f, 0.85f, 1f), out var root);
                var gig = m;
                p.prompt = () => "Take the HSC gig: " + gig.doorSub + " (level " + gig.level + ")";
                p.use = () =>
                {
                    var r = StoryMissions.Runner;
                    if (r == null || StoryMissions.InArena) return;
                    r.EnterGig(gig, p.transform);
                };
                var marker = MinimapMarker.Add(root.gameObject, MinimapIcon.Diamond, Amber, "$", "HSC Gig", true, 24f, 20);
                marker.category = MapCategory.Hsc;
                s.gig = m;
                s.door = p;
                s.level = m.level;
            }

            void Remove(Slot s)
            {
                if (s.door != null)
                {
                    var old = s.door.transform.root.gameObject;
                    old.SetActive(false);   // gone at once, not at the end of the frame (a new door may take its spot)
                    Destroy(old);
                }
                s.door = null;
                s.gig = null;
            }

            internal void Done(MissionDef m)
            {
                foreach (var s in _slots.Values)
                {
                    if (s.gig != m) continue;
                    Remove(s);
                    s.readyAt = Time.time + Cooldown;
                }
            }

            internal bool EnterNow(ZoneId? zone)
            {
                foreach (var s in _slots.Values)
                {
                    if (s.door == null || (zone.HasValue && s.zone != zone.Value)) continue;
                    s.door.Interact();
                    return true;
                }
                return false;
            }
        }
    }
}
