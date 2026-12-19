using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using Progression;
using Shop;
using UnityEngine;
using UnityEngine.Rendering;

namespace Districts
{
    /// <summary>
    /// Side quest "One for the Road": a drunk sitting on a crate on a Downtown sidewalk near your hideout wants a
    /// case of beer. Buy a Case of Beer at any 24/7 store and bring it to him; he pays you
    /// <see cref="CashReward"/> or teaches you a trick (+1 skill point), plus <see cref="XpReward"/> XP either way.
    /// Progress is the saved stat <see cref="StageStat"/> (0 not started, 1 accepted, 2 done).
    /// </summary>
    public sealed class DrunkBeerQuest : SideQuest
    {
        public const string StageStat = "quest_drunk_beer";
        public const string BeerItemName = "Misc_CaseOfBeer";
        public const long CashReward = 2000, XpReward = 400;

        public static readonly DrunkBeerQuest Instance = new DrunkBeerQuest();
        /// <summary>The drunk in this city (null until he's been placed).</summary>
        public static DrunkNpc Npc;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install() { SideQuests.Register(Instance); Npc = null; _beer = null; _beerLooked = false; }

        public static int Stage => (int)PlayerProgress.Stat(StageStat);

        public override string Id => "drunk_beer";
        public override string Title => "One for the Road";
        public override bool Active => Stage == 1;
        public override bool Done => Stage >= 2;
        public override Color Accent => new Color(1f, 0.78f, 0.25f);

        public override string Objective => HasBeer
            ? "Bring the beer to " + NpcFirstName + " on the sidewalk"
            : "Buy a Case of Beer at a 24/7 store";

        public override Vector3? Target
        {
            get
            {
                if (HasBeer) return Npc != null ? Npc.transform.position : (Vector3?)null;
                var store = NearestStore();
                return store != null ? store.transform.position : (Vector3?)null;
            }
        }

        public static string NpcFirstName => Npc != null ? Npc.PersonName.Split(' ')[0] : "the drunk";

        // ------------------------------------------------------------------ the beer

        static ItemDefinition _beer;
        static bool _beerLooked;

        /// <summary>The Case of Beer item (sold at 24/7 stores).</summary>
        public static ItemDefinition Beer
        {
            get
            {
                if (_beer == null && !_beerLooked)
                {
                    _beerLooked = true;
                    var cat = ShopCatalog.Default;
                    if (cat != null)
                        foreach (var e in cat.entries)
                            if (e?.item != null && e.item.name == BeerItemName) { _beer = e.item; break; }
                    if (_beer == null)
                        foreach (var d in Resources.FindObjectsOfTypeAll<ItemDefinition>())
                            if (d != null && d.name == BeerItemName) { _beer = d; break; }
                }
                return _beer;
            }
        }

        public static bool HasBeer
        {
            get
            {
                var inv = PlayerInventory.Local;
                return inv != null && Beer != null && inv.Count(Beer) > 0;
            }
        }

        // ------------------------------------------------------------------ stores

        static Shopkeeper[] _stores;
        static float _storesAt = -99f;

        /// <summary>The nearest 24/7 (General) store's shopkeeper to the player.</summary>
        public static Shopkeeper NearestStore()
        {
            if (_stores == null || Time.unscaledTime - _storesAt > 10f || System.Array.Exists(_stores, s => s == null))
            {
                var list = new List<Shopkeeper>();
                foreach (var s in Shopkeeper.All) if (s != null && s.kind == ShopKind.General) list.Add(s);
                _stores = list.ToArray();
                _storesAt = Time.unscaledTime;
            }
            var pc = CityPlayerController.Active;
            var from = pc != null ? pc.transform.position : Npc != null ? Npc.transform.position : Vector3.zero;
            Shopkeeper best = null;
            float bestD = float.MaxValue;
            foreach (var s in _stores)
            {
                if (s == null) continue;
                float d = (s.transform.position - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = s; }
            }
            return best;
        }

        // ------------------------------------------------------------------ steps

        public static void Accept()
        {
            if (Stage >= 1) return;
            PlayerProgress.SetStatAtLeast(StageStat, 1);
            SideQuests.Notify(Instance, "accepted");
            HUDFeed.Post("SIDE QUEST", Instance.Title, Instance.Accent);
            PointToNextStep();
            GameMenu.GameFlow.Save(false);
        }

        /// <summary>Puts the waypoint on where the quest goes next (the nearest 24/7, or the drunk once you have the beer).</summary>
        public static void PointToNextStep()
        {
            if (Stage != 1) return;
            if (HasBeer)
            {
                if (Npc != null) MapWaypoint.Set(Npc.transform.position, "Thirsty " + NpcFirstName);
                return;
            }
            var store = NearestStore();
            if (store != null) MapWaypoint.Set(store.transform.position, store.Profile != null ? store.Profile.shopName : "24/7 store");
        }

        // Why TurnIn fails. The drunk says these back, so they're fixed lines (baked in his voice).
        internal const string NoBeerReason = "You don't have the beer.";
        internal const string NoBankReason = "Sign in to your bank on your armband first so he can transfer it.";

        /// <summary>Hands one case over and pays out. <paramref name="cash"/>: money, otherwise a skill point.</summary>
        public static bool TurnIn(bool cash, out string why)
        {
            why = null;
            var inv = PlayerInventory.Local;
            if (Stage != 1 || inv == null || Beer == null || inv.Count(Beer) <= 0) { why = NoBeerReason; return false; }
            if (cash && NetAccounts.Current == null) { why = NoBankReason; return false; }
            if (inv.Consume(Beer, 1) < 1) { why = NoBeerReason; return false; }
            if (cash)
            {
                Bank.Deposit(NetAccounts.Current, CashReward, "Side quest: " + Instance.Title);
                DeviceSounds.Cash();
            }
            else PlayerProgress.AddSkillPoints(1);
            PlayerProgress.AddXp(XpReward, "Side quest: " + Instance.Title);
            PlayerProgress.SetStatAtLeast(StageStat, 2);
            PlayerProgress.AddStat("side_quests_done", 1);
            if (MapWaypoint.Current != null && Npc != null && (MapWaypoint.Position - Npc.transform.position).sqrMagnitude < 9f) MapWaypoint.Clear();
            HUDFeed.Post("QUEST COMPLETE", cash ? Instance.Title + "  +" + Bank.Format(CashReward) : Instance.Title + "  +1 SKILL POINT", HUDTheme.Heal);
            SideQuests.Notify(Instance, "done");
            GameMenu.GameFlow.Save(false);
            return true;
        }

        // ------------------------------------------------------------------ where he sits

        /// <summary>
        /// A free spot by a building on a Downtown sidewalk, near the hideout but not at its door, facing the road.
        /// </summary>
        public static bool FindSpot(CyberpunkCityGenerator city, out Vector3 floor, out Vector3 facing)
        {
            floor = facing = Vector3.zero;
            if (city == null || !CityZones.HasLayout) return false;
            var home = city.SpawnPoint != null ? city.SpawnPoint.transform.position : city.FallbackSpawnPosition;
            var spots = new List<(Vector3 p, Vector3 n, float d)>();
            foreach (var b in CityZones.BlocksOf(ZoneId.Downtown))
            {
                var r = CityZones.BlockRect(b);
                const float inset = 3.6f;   // from the curb: by the buildings, out of the way of people walking
                var inner = Rect.MinMaxRect(r.xMin + inset, r.yMin + inset, r.xMax - inset, r.yMax - inset);
                foreach (float t in new[] { 0.28f, 0.72f })
                {
                    Add(new Vector3(Mathf.Lerp(inner.xMin, inner.xMax, t), 0f, inner.yMin), Vector3.back);
                    Add(new Vector3(Mathf.Lerp(inner.xMin, inner.xMax, t), 0f, inner.yMax), Vector3.forward);
                    Add(new Vector3(inner.xMin, 0f, Mathf.Lerp(inner.yMin, inner.yMax, t)), Vector3.left);
                    Add(new Vector3(inner.xMax, 0f, Mathf.Lerp(inner.yMin, inner.yMax, t)), Vector3.right);
                }
            }
            void Add(Vector3 p, Vector3 n)
            {
                float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(home.x, home.z));
                if (d >= 22f) spots.Add((p, n, d));
            }
            spots.Sort((a, c) => a.d.CompareTo(c.d));
            int tries = 0;
            // Static things only: a passer-by walking through the spot doesn't count.
            int mask = Physics.DefaultRaycastLayers & ~(1 << CityLayers.Pedestrian) & ~(1 << CityLayers.Corpse);
            foreach (var (p, n, _) in spots)
            {
                if (++tries > 40) break;
                if (!Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out var hit, 12f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y < 0.9f) continue;
                var g = hit.point;
                // Room for him and his crate, nothing in the way (lamp posts, benches, doors).
                // (The capsule starts a little above the pavement, or it would always touch the ground it stands on.)
                if (Physics.CheckCapsule(g + Vector3.up * 0.7f, g + Vector3.up * 1.7f, 0.55f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckBox(g + Vector3.up * 0.4f + n * 0.9f, new Vector3(0.7f, 0.3f, 0.7f), Quaternion.identity, mask, QueryTriggerInteraction.Ignore)) continue;
                floor = g;
                facing = n;
                return true;
            }
            return false;
        }
    }

    /// <summary>
    /// The drunk on the sidewalk: sits on a crate with his empties, sways, hiccups and asks you for a case of beer
    /// (<see cref="DrunkBeerQuest"/>).
    /// </summary>
    public class DrunkNpc : StaffNpc
    {
        protected override Voices.StaffRole VoiceRole => Voices.StaffRole.Drunk;

        float _phase, _hicAt;
        Quaternion _baseRot;
        Vector3 _basePos;

        public override string Prompt
        {
            get
            {
                if (DrunkBeerQuest.Stage == 1 && DrunkBeerQuest.HasBeer) return "Give the beer to " + FirstName;
                return DrunkBeerQuest.Stage == 0 ? "Talk to " + FirstName + "  (side quest)" : "Talk to " + FirstName;
            }
        }

        string FirstName => personName.Split(' ')[0];

        protected override void OnSpawned()
        {
            _phase = Random.value * 10f;
            var floor = transform.position;
            // Sitting on a crate: the body comes down so his hips rest on it.
            const float seat = 0.46f;
            float drop = Rig != null ? Mathf.Max(0f, Rig.HipHeight - (seat + 0.06f)) : 0.45f;
            if (Rig != null) { Rig.Sit = 1f; Rig.Hunch = 0f; Rig.ApplyNow(); }
            transform.position = floor - Vector3.up * drop;
            _basePos = transform.position;
            _baseRot = transform.rotation;
            var col = GetComponent<CapsuleCollider>();
            if (col != null)
            {
                col.center = new Vector3(0f, drop + 0.7f, 0.1f);
                col.height = 1.45f;
                col.radius = 0.4f;
            }

            var props = new GameObject("Drunk's Spot").transform;
            props.SetParent(transform.parent, false);
            props.SetPositionAndRotation(floor, transform.rotation);
            var wood = Mat(new Color(0.36f, 0.24f, 0.13f), 0f, 0.15f);
            var glassGreen = Mat(new Color(0.1f, 0.28f, 0.12f), 0f, 0.85f);
            var glassBrown = Mat(new Color(0.3f, 0.15f, 0.05f), 0f, 0.85f);
            var card = Mat(new Color(0.7f, 0.53f, 0.3f), 0f, 0.1f);
            // The crate he sits on, slats on the sides.
            Box(props, "Crate", new Vector3(0f, seat * 0.5f, -0.12f), Quaternion.Euler(0f, 4f, 0f), new Vector3(0.52f, seat, 0.42f), wood, true);
            for (int i = 0; i < 3; i++)
                Box(props, "Slat", new Vector3(0f, 0.08f + i * 0.15f, 0.093f - 0.12f), Quaternion.Euler(0f, 4f, 0f), new Vector3(0.54f, 0.05f, 0.02f), Mat(new Color(0.28f, 0.18f, 0.1f), 0f, 0.1f), false);
            // Empties: two standing, one on its side rolled away, a squashed case.
            Bottle(props, new Vector3(0.42f, 0f, 0.18f), Quaternion.identity, glassGreen);
            Bottle(props, new Vector3(0.5f, 0f, -0.05f), Quaternion.identity, glassBrown);
            Bottle(props, new Vector3(-0.45f, 0.035f, 0.35f), Quaternion.Euler(90f, 0f, 35f), glassBrown);
            Box(props, "Empty Case", new Vector3(-0.5f, 0.06f, -0.15f), Quaternion.Euler(0f, -20f, 0f), new Vector3(0.36f, 0.12f, 0.26f), card, false);

            var m = MinimapMarker.Add(gameObject, MinimapIcon.Diamond, Accent, "!", "Side quest: " + DrunkBeerQuest.Instance.Title, size: 22f, priority: 15);
            m.category = MapCategory.Quest;
            RefreshMarker();
        }

        void RefreshMarker()
        {
            var m = GetComponent<MinimapMarker>();
            if (m != null) m.enabled = !DrunkBeerQuest.Instance.Done;
        }

        protected override void Update()
        {
            base.Update();
            float t = Time.time + _phase;
            // Swaying where he sits, now and then nodding off and catching himself.
            float sway = Mathf.Sin(t * 0.9f) * 3.5f + Mathf.Sin(t * 2.3f) * 1.2f;
            float nod = Mathf.Max(0f, Mathf.Sin(t * 0.21f) - 0.85f) * 40f;
            transform.SetPositionAndRotation(_basePos, _baseRot * Quaternion.Euler(nod, 0f, sway));
            if (Rig != null) Rig.Sit = 1f;

            // Hiccups (and a line now and then) when you're close.
            var pc = CityPlayerController.Active;
            if (pc != null && Time.time >= _hicAt && NpcDialog.Current == null)
            {
                float d = (pc.transform.position - transform.position).magnitude;
                if (d < 9f)
                {
                    _hicAt = Time.time + Random.Range(5f, 11f);
                    if (DrunkBeerQuest.Stage == 0) HUDMessages.Show(FirstName + ":  " + Pick("*hic*", "Hey... hey, you. C'mere a sec. *hic*", "Spare a minute for an old friend? *hic*", "So... thirsty..."), Accent);
                    else if (DrunkBeerQuest.Stage == 1 && DrunkBeerQuest.HasBeer) HUDMessages.Show(FirstName + ":  Is that... is that BEER? *hic*", Accent);
                }
                else _hicAt = Time.time + 2f;
            }
            if (Time.frameCount % 30 == 0) RefreshMarker();
        }

        static readonly string[] NewGreetings =
        {
            "Heyyy... friend. *hic* You got a minute? I got a... a proposition.",
            "You look like a good person. *hic* Do a good person a favour?",
            "Shhh. Don't tell nobody. I'm out of beer. *hic* It's a crisis.",
        };
        static readonly string[] BeerGreetings = { "Is that... *hic* ...is that what I think it is? Oh, you beautiful human.", "You came back! And you brought FRIENDS. Twelve of 'em. *hic*" };
        static readonly string[] WaitingGreetings = { "Any luck? *hic* I'm dyin' out here.", "The 24/7! Neon Lager, the twelve-pack. *hic* You can't miss it.", "Still dry. Still waiting. *hic*" };
        static readonly string[] DoneGreetings = { "My hero! *hic* Best beer I ever had.", "There they are. Legend. *hic*", "Pull up a crate. Oh wait, I'm on it. *hic*" };
        const string WrongLine = "Wrong? Nothin's wrong! *hic* 'Cept I'm dry as a desert and the 24/7 won't serve me no more. Somethin' about singing. Loudly.";
        const string AcceptLine = "You'd do that? *hic* A case of beer, friend. Neon Lager, any 24/7 store sells it. Bring it here and I'll make it worth your while. Cash or... I know things. Useful things.";
        static readonly string[] NewFarewells = { "Suit yourself. *hic* I'll be here. Obviously.", "Fine, fine. *hic*" };
        // The reward is a constant, so these two never change and are baked as they are.
        static readonly string PaidLine = $"*crack* Ahhh. Worth every cent. *hic* There, {Money(DrunkBeerQuest.CashReward)}, sent it to your account. I'm good for it. Today.";
        static readonly string RewardLine = $"{Money(DrunkBeerQuest.CashReward)}, cash. Or a trick or two from when I hunted bounties myself. *hic* Your pick.";
        const string TeachLine = "*crack* Okay. Listen close, 'cause I won't remember sayin' it. *hic* Twenty years I hunted bounties in this town. " +
                                 "Breathe out before you squeeze. Never stand in a doorway. And never, ever trust a man who drinks alone. ...Except me.";
        const string WhereLine = "Any 24/7 store, the corner shops. *hic* Case of Neon Lager. I put it on your map. Or... you did. Somebody did.";
        static readonly string[] WaitingFarewells = { "Hurry back. *hic*", "I'll... I'll just wait here." };
        static readonly string[] HowsTheBeer =
        {
            "Cold. Perfect. Gone. *hic* In that order.",
            "I'm savouring it. One can an hour. Okay, two.",
            "Best thing that happened to me all week. Don't tell my ex. *hic*",
        };
        const string DoneFarewell = "Take care, legend. *hic*";

        public override string Greeting()
        {
            switch (DrunkBeerQuest.Stage)
            {
                case 0:
                    return Pick(NewGreetings);
                case 1:
                    if (DrunkBeerQuest.HasBeer) return Pick(BeerGreetings);
                    return Pick(WaitingGreetings);
                default:
                    return Pick(DoneGreetings);
            }
        }

        public override List<DialogOption> Options(NpcDialog d)
        {
            var list = new List<DialogOption>();
            int stage = DrunkBeerQuest.Stage;
            if (stage == 0)
            {
                list.Add(new DialogOption("What's wrong?", () => d.Say(WrongLine)));
                list.Add(new DialogOption("Want me to get you something?", () =>
                {
                    DrunkBeerQuest.Accept();
                    d.Say(AcceptLine);
                    d.SetOptions(Options(d));
                }));
                list.Add(Leave(d, NewFarewells));
                return list;
            }
            if (stage == 1)
            {
                if (DrunkBeerQuest.HasBeer)
                {
                    string noBank = NetAccounts.Current == null ? DrunkBeerQuest.NoBankReason : null;
                    list.Add(new DialogOption($"Here's your beer. Pay me ({Money(DrunkBeerQuest.CashReward)})", () =>
                    {
                        if (!DrunkBeerQuest.TurnIn(true, out var why)) { d.Say(why); return; }
                        d.Say(PaidLine);
                        d.SetOptions(Options(d));
                    }, noBank));
                    list.Add(new DialogOption("Here's your beer. Teach me something instead (+1 skill point)", () =>
                    {
                        if (!DrunkBeerQuest.TurnIn(false, out var why)) { d.Say(why); return; }
                        d.Say(TeachLine);
                        d.SetOptions(Options(d));
                    }));
                }
                else
                {
                    list.Add(new DialogOption("Where do I get it?", () =>
                    {
                        DrunkBeerQuest.PointToNextStep();
                        d.Say(WhereLine);
                    }));
                    list.Add(new DialogOption("What's in it for me?", () => d.Say(RewardLine)));
                }
                list.Add(Leave(d, WaitingFarewells));
                return list;
            }
            list.Add(new DialogOption("How's the beer?", () => d.Say(Pick(HowsTheBeer))));
            list.Add(Leave(d, DoneFarewell));
            return list;
        }

        [Voices.VoiceScript]
        static IEnumerable<Voices.ScriptedLine> VoiceLines()
        {
            var said = new List<string>();
            foreach (var set in new[] { NewGreetings, BeerGreetings, WaitingGreetings, DoneGreetings, NewFarewells, WaitingFarewells, HowsTheBeer })
                said.AddRange(set);
            said.AddRange(new[] { WrongLine, AcceptLine, PaidLine, RewardLine, TeachLine, WhereLine, DoneFarewell });
            // TurnIn's reasons (only ever its own two fixed lines) and the no-bank reply.
            said.Add(DrunkBeerQuest.NoBeerReason);
            said.Add(DrunkBeerQuest.NoBankReason);
            return BakeLines(new[] { Voices.VoiceCast.Drunk }, "City: drunk (beer side quest)", said);
        }

        // ------------------------------------------------------------------ props

        static readonly Dictionary<Color, Material> Mats = new Dictionary<Color, Material>();

        static Material Mat(Color c, float metallic, float smooth)
        {
            if (Mats.TryGetValue(c, out var m) && m != null) return m;
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            m = new Material(sh != null ? sh : Shader.Find("Standard")) { name = "Drunk Prop", hideFlags = HideFlags.DontSave };
            m.SetColor("_BaseColor", c);
            m.color = c;
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smooth);
            Mats[c] = m;
            return m;
        }

        static void Box(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 size, Material mat, bool solid)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(pos, rot);
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!solid) Destroy(go.GetComponent<Collider>());
        }

        static void Bottle(Transform parent, Vector3 pos, Quaternion rot, Material glass)
        {
            var b = new GameObject("Bottle").transform;
            b.SetParent(parent, false);
            b.SetLocalPositionAndRotation(pos, rot);
            var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.transform.SetParent(b, false);
            body.transform.localPosition = new Vector3(0f, 0.09f, 0f);
            body.transform.localScale = new Vector3(0.07f, 0.09f, 0.07f);
            body.GetComponent<Renderer>().sharedMaterial = glass;
            Destroy(body.GetComponent<Collider>());
            var neck = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            neck.transform.SetParent(b, false);
            neck.transform.localPosition = new Vector3(0f, 0.22f, 0f);
            neck.transform.localScale = new Vector3(0.028f, 0.05f, 0.028f);
            neck.GetComponent<Renderer>().sharedMaterial = glass;
            Destroy(neck.GetComponent<Collider>());
            foreach (var r in b.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    /// <summary>
    /// Runs the side quests in the city: puts the drunk on his sidewalk once the city and the player exist, and
    /// moves the quest (and its waypoint) on when you pick up or lose the beer.
    /// </summary>
    public class SideQuestRunner : MonoBehaviour
    {
        float _next;
        bool _hadBeer, _known;

        void Update()
        {
            if (Time.unscaledTime >= _next)
            {
                _next = Time.unscaledTime + 1f;
                EnsureDrunk();
            }

            var q = DrunkBeerQuest.Instance;
            if (!q.Active || PlayerInventory.Local == null) { _known = false; return; }
            bool has = DrunkBeerQuest.HasBeer;
            if (!_known) { _known = true; _hadBeer = has; return; }
            if (has == _hadBeer) return;
            _hadBeer = has;
            SideQuests.Notify(q, "step");
            if (has)
            {
                HUDMessages.Show("Got the beer. Take it to " + DrunkBeerQuest.NpcFirstName + ".", q.Accent);
                DrunkBeerQuest.PointToNextStep();
            }
        }

        static void EnsureDrunk()
        {
            if (DrunkBeerQuest.Npc != null) return;
            if (CityPlayerSpawner.Player == null || !CityZones.HasLayout) return;
            var city = FindAnyObjectByType<CyberpunkCityGenerator>();
            if (city == null || city.GeneratedRoot == null) return;
            if (!DrunkBeerQuest.FindSpot(city, out var floor, out var facing)) return;
            DrunkBeerQuest.Npc = StaffNpc.Spawn<DrunkNpc>(city.GeneratedRoot, floor, facing, Outfit.Coat, 4207, "Thirsty Local", "Downtown",
                new Color(1f, 0.78f, 0.25f), "");
        }
    }
}
