using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;

namespace Bounties
{
    /// <summary>
    /// The HSC bounty network at runtime: the catalog of bounties (every BountyDefinition in a Resources/Bounties
    /// folder), contracts of the logged-in account, live targets in the city, the bodies of downed targets and payouts.
    ///
    /// Flow: accept a contract in the HSC app → the target spawns on a street some distance away and is tracked
    /// (HUD waypoint, armband radar) → kill it → its body stays where it fell (<see cref="BountyBody"/>) → pick it up
    /// and carry it, put it in a car's trunk or ride a motorbike with it across your back (<see cref="BodyCarrier"/>)
    /// → hand it over at a police station's front desk → the reward is deposited into the account's VaultLine balance.
    /// (Proof tags from older saves are still taken at the desk, but kills don't drop them any more.)
    ///
    /// Co-op (crew contracts): while players share a world, the host's game runs every bounty and every contract is a
    /// crew contract. Whoever accepts it, it lands on every hunter's HSC account; whoever turns the body in, every
    /// hunter in the world is paid the reward into their own bank. See <see cref="Role"/>.
    /// </summary>
    public class BountyManager : MonoBehaviour
    {
        static BountyManager _instance;
        static List<BountyDefinition> _catalog;
        static readonly Dictionary<string, BountyProofItem> Proofs = new Dictionary<string, BountyProofItem>();

        /// <summary>Contracts, targets or tracking changed (apps refresh on this).</summary>
        public static event Action Changed;

        /// <summary>This player was paid for a bounty (their own upload or a crew share): bounty, amount.</summary>
        public static event Action<BountyDefinition, long> Paid;

        static void RaisePaid(BountyDefinition def, long amount)
        {
            try { Paid?.Invoke(def, amount); }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>The running manager (created on first use in play mode).</summary>
        public static BountyManager Instance
        {
            get
            {
                if (_instance == null && Application.isPlaying)
                {
                    var go = new GameObject("HSC Bounty Network");
                    _instance = go.AddComponent<BountyManager>();
                    go.AddComponent<BountyHUD>();
                    go.AddComponent<BountyMinimapTracker>();
                }
                return _instance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _instance = null;
            _catalog = null;
            Proofs.Clear();
            Changed = null;
            Paid = null;
            Role = CrewRole.Solo;
            Crew.Clear();
            CrewBroadcast = null;
            CrewRequest = null;
            HunterName = null;
            PayoutMultiplier = 1f;
        }

        /// <summary>Multiplies every bounty this player is paid (set by the player's character, e.g. a finder's fee).</summary>
        public static float PayoutMultiplier = 1f;

        static long WithBonus(long reward) => (long)Math.Round(reward * (double)Mathf.Max(0f, PayoutMultiplier));

        static string BonusNote(long baseReward, long reward) =>
            reward > baseReward ? $" That includes a {Bank.Format(reward - baseReward)} bonus." : "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            // Logging in from any app (bank, HSC...) brings the manager up so active contracts respawn.
            NetAccounts.SessionChanged += () => { if (NetAccounts.LoggedIn) _ = Instance; };
        }

        // ================================================================== catalog

        /// <summary>All bounties on the board, in board order.</summary>
        public static IReadOnlyList<BountyDefinition> Catalog
        {
            get
            {
                if (_catalog == null)
                {
                    _catalog = new List<BountyDefinition>(Resources.LoadAll<BountyDefinition>("Bounties"));
                    _catalog.Sort((a, b) => a.boardOrder != b.boardOrder ? a.boardOrder.CompareTo(b.boardOrder) : b.reward.CompareTo(a.reward));
                }
                return _catalog;
            }
        }

        public static BountyDefinition Find(string id) => ((List<BountyDefinition>)Catalog).Find(d => d.Id == id);

        /// <summary>
        /// Whether the hunter's level lets them see and take this contract (the zone's required level). Contracts they
        /// already hold, and crew contracts a friend posted, always show.
        /// </summary>
        public static bool Accessible(BountyDefinition def)
        {
            if (def == null) return false;
            if (Districts.CityZones.LocalLevel >= def.RequiredLevel) return true;
            var st = StateOf(def);
            return st == ContractState.Active || st == ContractState.TargetDown || IsCrewOpen(def.Id);
        }

        /// <summary>
        /// The hunter is under the bounty's recommended level, so HSC won't hand them the contract yet (it shows on the
        /// board, locked). Contracts they already hold and crew contracts a friend posted are never locked.
        /// </summary>
        public static bool LevelLocked(BountyDefinition def)
        {
            if (def == null || Districts.CityZones.LocalLevel >= def.RecommendedLevel) return false;
            var st = StateOf(def);
            return st != ContractState.Active && st != ContractState.TargetDown && !IsCrewOpen(def.Id);
        }

        /// <summary>Why <see cref="LevelLocked"/> is true, for the HSC app and messages.</summary>
        public static string LevelLockReason(BountyDefinition def) =>
            def == null ? "" : $"Level {def.RecommendedLevel} contract. You're level {Districts.CityZones.LocalLevel}: hunt lower contracts, play missions or take HSC gigs to level up.";

        /// <summary>The bounties this hunter's level gives access to, in board order.</summary>
        public static List<BountyDefinition> AccessibleCatalog()
        {
            var list = new List<BountyDefinition>();
            foreach (var d in Catalog) if (Accessible(d)) list.Add(d);
            return list;
        }

        /// <summary>
        /// Where bounties are paid: the body has to be handed in at a police station's front desk (see
        /// <c>Districts.PoliceDesk</c>). The HSC app only tracks contracts and routes you to the nearest station.
        /// </summary>
        public static Func<Vector3, Vector3?> NearestStation;

        /// <summary>The proof item for a bounty (one shared definition per bounty, so tags stack).</summary>
        public static BountyProofItem ProofItem(BountyDefinition def)
        {
            if (!Proofs.TryGetValue(def.Id, out var p) || p == null) Proofs[def.Id] = p = BountyProofItem.Create(def);
            return p;
        }

        // ================================================================== contracts (logged-in account)

        public static ContractRecord RecordOf(BountyDefinition def) => NetAccounts.Current?.Contract(def.Id);

        public static ContractState StateOf(BountyDefinition def)
        {
            var r = RecordOf(def);
            return r == null ? ContractState.None : (ContractState)r.state;
        }

        public static bool CanAccept(BountyDefinition def)
        {
            var s = StateOf(def);
            return s == ContractState.None || s == ContractState.Abandoned || (s == ContractState.Paid && def.repeatable);
        }

        /// <summary>Proof tags for this bounty in the player's inventory (only from older saves: kills leave the body now).</summary>
        public static int ProofCount(BountyDefinition def)
        {
            var inv = PlayerInventory.Local;
            return inv != null ? inv.Count(ProofItem(def)) : 0;
        }

        /// <summary>
        /// The bounty's body is with this player, on the way to a station: over their shoulder, on their bike, or in the
        /// trunk of the car they're in.
        /// </summary>
        public static bool BodySecured(BountyDefinition def)
        {
            var b = BountyBody.Find(def);
            if (b == null) return false;
            if (b.HeldByLocal) return true;
            if (b.Mode != BodyMode.Trunk || b.Vehicle == null) return false;
            var drv = CityPlayerDriver.Local;
            return drv != null && drv.InVehicle && drv.Vehicle == b.Vehicle;
        }

        /// <summary>
        /// The player can get paid for this bounty at a police desk right now: they have its body (or an old proof tag).
        /// </summary>
        public static bool ReadyForStation(BountyDefinition def)
        {
            if (def == null) return false;
            var st = StateOf(def);
            if (st != ContractState.Active && st != ContractState.TargetDown && !IsCrewOpen(def.Id)) return false;
            var b = BountyBody.Find(def);
            return (b != null && b.CarriedOnFootByLocal) || ProofCount(def) > 0;
        }

        /// <summary>The bounty is down and its body (or a tag) is out there waiting to be turned in.</summary>
        public static bool AwaitingTurnIn(BountyDefinition def) =>
            def != null && (BountyBody.Find(def) != null || ProofCount(def) > 0);

        public static int ActiveContractCount
        {
            get
            {
                var acc = NetAccounts.Current;
                if (acc == null) return 0;
                int n = 0;
                foreach (var c in acc.contracts)
                    if (c.state == (int)ContractState.Active || c.state == (int)ContractState.TargetDown) n++;
                return n;
            }
        }

        // ================================================================== runtime state

        readonly Dictionary<string, BountyTarget> _live = new Dictionary<string, BountyTarget>();
        readonly Dictionary<string, ItemPickup> _drops = new Dictionary<string, ItemPickup>();
        BountyDefinition _tracked;

        /// <summary>The bounty shown with a HUD waypoint (null = none).</summary>
        public BountyDefinition Tracked
        {
            get => _tracked;
            set { _tracked = value; Changed?.Invoke(); }
        }

        /// <summary>
        /// The bounty the HUD follows right now: the body you're carrying (or have in the trunk of the car you're in)
        /// comes first - it points you at a police station - else <see cref="Tracked"/>.
        /// </summary>
        public BountyDefinition TrackedNow
        {
            get
            {
                var held = BountyBody.CarriedByLocal;
                if (held != null && held.Definition != null) return held.Definition;
                var drv = CityPlayerDriver.Local;
                if (drv != null && drv.InVehicle && drv.Vehicle != null)
                    foreach (var b in BountyBody.All.Values)
                        if (b != null && b.Mode == BodyMode.Trunk && b.Vehicle == drv.Vehicle && b.Definition != null) return b.Definition;
                return _tracked;
            }
        }

        void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            NetAccounts.SessionChanged += OnSession;
            BountyTarget.Killed += OnKilled;
            OnSession();   // respawn the logged-in account's open contracts
        }

        float _nextBodyCheck;

        /// <summary>
        /// Every couple of seconds: a downed bounty of this account whose body isn't in the world (a scene load took it
        /// away, e.g. back to the menu and Continue) comes back where it was last seen. The bounty is never lost.
        /// </summary>
        void Update()
        {
            if (Time.unscaledTime < _nextBodyCheck) return;
            _nextBodyCheck = Time.unscaledTime + 2f;
            var acc = NetAccounts.Current;
            if (acc == null || CityPlayerController.Active == null) return;
            foreach (var rec in acc.contracts)
            {
                if (rec.state != (int)ContractState.TargetDown) continue;
                var def = Find(rec.bountyId);
                if (def == null || BountyBody.Find(def) != null) continue;
                if (Role == CrewRole.Guest && IsCrewOpen(def.Id)) continue;   // the host's: the co-op session keeps ours in step
                if (ProofCount(def) > 0 || ProofDrop(def) != null) continue;   // an old tag stands in for it
                var t = LiveTarget(def);
                if (t != null && !t.IsAlive && t.Model != null && t.Model.gameObject.activeSelf)
                {
                    BountyBody.FromCorpse(t);   // its corpse is still lying there
                    continue;
                }
                RestoreBody(def);
            }
        }

        void OnDestroy()
        {
            NetAccounts.SessionChanged -= OnSession;
            BountyTarget.Killed -= OnKilled;
            if (_instance == this) _instance = null;
        }

        /// <summary>The bounty's target in the world (in a friend's world: our copy of the one their game runs).</summary>
        public BountyTarget LiveTarget(BountyDefinition def) =>
            def != null && _live.TryGetValue(def.Id, out var t) && t != null ? t : null;

        public ItemPickup ProofDrop(BountyDefinition def) =>
            def != null && _drops.TryGetValue(def.Id, out var p) && p != null ? p : null;

        /// <summary>What the tracker points at for a bounty.</summary>
        public enum TrackKind
        {
            None,
            /// <summary>The living target.</summary>
            Subject,
            /// <summary>Its body (lying where it fell, in a car's trunk, on a crewmate's shoulder), or an old proof tag.</summary>
            Body,
            /// <summary>You have the body: the nearest police station.</summary>
            Station,
        }

        /// <summary>Where to point the tracker for a bounty: the living target, or the body it left.</summary>
        public bool TrackPosition(BountyDefinition def, out Vector3 position, out bool isProof)
        {
            bool ok = TrackPosition(def, out position, out TrackKind kind);
            isProof = kind == TrackKind.Body || kind == TrackKind.Station;
            return ok;
        }

        /// <summary>
        /// Where to point the tracker for a bounty: the living target; its body; or, once you have the body (on your
        /// shoulder, on your bike, in the trunk of the car you're in), the nearest police station.
        /// </summary>
        public bool TrackPosition(BountyDefinition def, out Vector3 position, out TrackKind kind)
        {
            kind = TrackKind.None;
            position = default;
            if (def == null) return false;
            var t = LiveTarget(def);
            if (t != null && t.IsAlive) { position = t.transform.position + Vector3.up * t.Height; kind = TrackKind.Subject; return true; }
            var body = BountyBody.Find(def);
            bool secured = body != null ? BodySecured(def) : ProofCount(def) > 0;
            if (secured && NearestStation != null)
            {
                var pc = CityPlayerController.Active;
                var st = NearestStation(pc != null ? pc.transform.position : body != null ? body.Position : Vector3.zero);
                if (st.HasValue) { position = st.Value + Vector3.up * 1.2f; kind = TrackKind.Station; return true; }
            }
            if (body != null) { position = body.Position + Vector3.up * 0.6f; kind = TrackKind.Body; return true; }
            var drop = ProofDrop(def);
            if (drop != null) { position = drop.transform.position + Vector3.up * 0.6f; kind = TrackKind.Body; return true; }
            if (t != null) { position = t.transform.position + Vector3.up; kind = TrackKind.Body; return true; }
            return false;
        }

        // ================================================================== actions

        public bool Accept(BountyDefinition def, out string message)
        {
            var acc = NetAccounts.Current;
            if (acc == null) acc = NetAccounts.EnsureSignedIn();
            if (acc == null) { message = "Not connected to the HSC network."; return false; }
            if (!CanAccept(def)) { message = "You already hold this contract."; return false; }
            if (!Accessible(def))
            {
                message = $"HSC clearance denied: {def.subjectName} hides out in {def.ZoneName}. Reach level {def.RequiredLevel} to take this contract.";
                return false;
            }
            if (LevelLocked(def))
            {
                message = $"HSC clearance denied: {def.subjectName} is a level {def.RecommendedLevel} contract. Reach level {def.RecommendedLevel} to take it (you're level {Districts.CityZones.LocalLevel}).";
                return false;
            }
            var rec = acc.Contract(def.Id);
            if (rec == null) { rec = new ContractRecord { bountyId = def.Id }; acc.contracts.Add(rec); }
            rec.state = (int)ContractState.Active;
            rec.accepted = rec.updated = DateTime.Now.Ticks;
            rec.reward = def.reward;
            NetAccounts.MarkChanged();
            _tracked = def;

            if (Role == CrewRole.Guest)
            {
                // The host's game runs the bounty: ask it to post the contract to the whole crew.
                Crew[def.Id] = new CrewEntry { state = ContractState.Active, by = MyName, reward = def.reward };
                CrewRequest?.Invoke(CrewAsk.Accept, def.Id);
                message = $"Crew contract posted. HSC is locating {def.subjectName} - every hunter in this world gets paid when the body is turned in.";
                Changed?.Invoke();
                return true;
            }

            var t = Spawn(def);
            message = t != null
                ? $"Contract accepted. {def.subjectName} located {Mathf.RoundToInt(HorizontalDistance(t.transform.position))} m away - waypoint set."
                : "Contract accepted.";
            if (Role == CrewRole.Host)
            {
                Crew[def.Id] = new CrewEntry { state = ContractState.Active, by = MyName, reward = def.reward };
                Broadcast(CrewEvent.Accepted, def, MyName);
                if (BountyHunters.PartySize > 1) message += " Shared with your crew.";
            }
            HUDMessages.Show("HSC CONTRACT ACCEPTED: " + def.subjectName.ToUpperInvariant() + (BountyHunters.PartySize > 1 ? "  //  CREW CONTRACT" : ""), HUDTheme.Hot);
            Changed?.Invoke();
            return true;
        }

        public void Abandon(BountyDefinition def)
        {
            var rec = RecordOf(def);
            bool crew = IsCrewOpen(def.Id);
            if (rec == null && !crew) return;
            if (rec != null)
            {
                rec.state = (int)ContractState.Abandoned;
                rec.updated = DateTime.Now.Ticks;
                NetAccounts.MarkChanged();
            }
            if (crew)
            {
                // A crew contract is called off for everyone.
                Crew.Remove(def.Id);
                if (Role == CrewRole.Guest) CrewRequest?.Invoke(CrewAsk.Abandon, def.Id);
                else Broadcast(CrewEvent.Abandoned, def, MyName);
                RemoveDrop(def);
            }
            RemoveBody(def);
            Despawn(def);
            if (_tracked == def) _tracked = null;
            Changed?.Invoke();
        }

        /// <summary>The bounty's body leaves the world (paid, or the contract was called off).</summary>
        static void RemoveBody(BountyDefinition def)
        {
            var b = BountyBody.Find(def);
            if (b != null) b.Remove();
            else BountyBody.ClearSave(def);
        }

        /// <summary>How near the hunter a body lying on the floor counts as handed over (talking to the desk sergeant).</summary>
        public const float BodyHandOverRange = 4f;

        /// <summary>
        /// Turns a bounty in: takes its body (over the hunter's shoulder, <paramref name="handed"/> = put down at the desk,
        /// or lying right by the hunter) - or an old proof tag from the inventory - and pays the reward into the bank (the
        /// whole crew on a crew contract). Only a police station's front desk does this (<paramref name="atStation"/>):
        /// HSC doesn't take uploads.
        /// </summary>
        public bool SubmitProof(BountyDefinition def, out string message, bool atStation = false, BountyBody handed = null)
        {
            var acc = NetAccounts.Current;
            if (acc == null) { message = "Log in to HSC first: the desk pays into your linked bank account."; return false; }
            if (!atStation)
            {
                message = $"Bring {def.subjectName}'s body to a police station front desk to turn them in and get paid.";
                return false;
            }
            var rec = acc.Contract(def.Id);
            var state = rec == null ? ContractState.None : (ContractState)rec.state;
            if (state != ContractState.Active && state != ContractState.TargetDown)
            {
                message = "You don't hold an open contract for this subject.";
                return false;
            }
            var body = BountyBody.Find(def);
            bool bodyHere = body != null && BodyAtHand(body, handed);
            var inv = PlayerInventory.Local;
            if (!bodyHere && (inv == null || inv.Consume(ProofItem(def), 1) < 1))
            {
                message = body != null && body.Mode == BodyMode.Trunk
                    ? $"{def.subjectName}'s body is still in the trunk. Carry it in to the desk."
                    : $"No body. Bring {def.subjectName}'s body in: carry it to the desk, or put it down right here.";
                return false;
            }
            if (bodyHere) body.Remove();
            long baseReward = rec.reward > 0 ? rec.reward : def.reward;
            long reward = WithBonus(baseReward);
            Bank.Deposit(acc, reward, $"HSC bounty payout // case {def.caseNumber} // {def.subjectName}", save: false);
            RaisePaid(def, reward);
            rec.state = (int)ContractState.Paid;
            rec.claims++;
            rec.updated = DateTime.Now.Ticks;
            acc.totalEarned += reward;
            acc.bountiesClaimed++;
            NetAccounts.MarkChanged();
            if (_tracked == def) _tracked = null;
            Despawn(def);   // alive (a tag from an old save) or its hidden corpse
            _drops.Remove(def.Id);

            bool crew = IsCrewOpen(def.Id);
            if (crew)
            {
                // Everyone else on the crew contract gets paid too.
                Crew[def.Id] = new CrewEntry { state = ContractState.Paid, by = MyName, reward = baseReward };
                if (Role == CrewRole.Guest) CrewRequest?.Invoke(CrewAsk.ProofUploaded, def.Id);
                else Broadcast(CrewEvent.Paid, def, MyName);
            }
            message = $"{def.subjectName} is booked. {Bank.Format(reward)} deposited to {Bank.BankName} account {acc.accountNumber}." + BonusNote(baseReward, reward) +
                      (crew && BountyHunters.PartySize > 1 ? " Your crew has been paid too." : "");
            HUDMessages.Show($"BOUNTY PAID  +{Bank.Format(reward)}", HUDTheme.Heal);
            DeviceSounds.Cash();
            Changed?.Invoke();
            return true;
        }

        /// <summary>The body is here to hand over: on the hunter's shoulder, put down at the desk, or lying by them.</summary>
        static bool BodyAtHand(BountyBody body, BountyBody handed)
        {
            if (body == null || body.Mode == BodyMode.Gone) return false;
            if (body == handed) return true;
            if (body.CarriedOnFootByLocal) return true;
            if (body.Mode != BodyMode.Ground) return false;
            var pc = CityPlayerController.Active;
            return pc != null && (body.Position - pc.transform.position).sqrMagnitude <= BodyHandOverRange * BodyHandOverRange;
        }

        void OnKilled(BountyTarget t)
        {
            var def = t.Definition;
            if (def == null || def.storyEncounter) return;   // story missions handle their own
            // In a friend's world their game reports kills of crew bounties (this was a stray local one).
            if (Role == CrewRole.Guest && IsCrewOpen(def.Id)) return;
            var rec = RecordOf(def);
            bool contract = IsCrewOpen(def.Id) ||
                            (rec != null && (rec.state == (int)ContractState.Active || rec.state == (int)ContractState.TargetDown));
            if (!contract) return;   // nobody's paying for this one: it's just a corpse
            // The body stays where it fell: it's what the police pay for now.
            var body = BountyBody.FromCorpse(t);
            if (rec != null && rec.state == (int)ContractState.Active)
            {
                rec.state = (int)ContractState.TargetDown;
                rec.updated = DateTime.Now.Ticks;
                NetAccounts.MarkChanged();
            }
            if (Role == CrewRole.Host && Crew.TryGetValue(def.Id, out var e) && e.state == ContractState.Active)
            {
                e.state = ContractState.TargetDown;
                e.point = body != null ? body.GroundPoint : t.transform.position;
                Crew[def.Id] = e;
                Broadcast(CrewEvent.TargetDown, def, e.by, e.point);
            }
            HUDMessages.Show($"TARGET NEUTRALIZED - pick up {def.subjectName}'s body and take it to a police station", HUDTheme.Warn);
            FirstBountyGuide.OnBountyDown(def);
            Changed?.Invoke();
        }

        void OnSession()
        {
            // New session: clear living targets of the previous account (but never co-op bounties: other hunters
            // are fighting those), then respawn this account's open contracts.
            foreach (var kv in new List<KeyValuePair<string, BountyTarget>>(_live))
            {
                var t = kv.Value;
                if (t != null && (t.IsRemote || IsCrewOpen(kv.Key))) continue;
                if (t != null && t.IsAlive) Destroy(t.gameObject);
                _live.Remove(kv.Key);
            }
            _tracked = null;
            var acc = NetAccounts.Current;
            string homeTracked = null;
            if (acc != null)
            {
                // Co-op: in a friend's world your own contracts wait at home (their world's contracts are on your
                // ledger meanwhile). Signing in at home with them still set aside (the game closed mid-visit): they're back.
                if (Role == CrewRole.Guest) StashHome(acc);
                else if (acc.awayFromHome) homeTracked = RestoreHome(acc);
            }
            // Bodies of contracts this account doesn't hold (another account's) leave the world; they stay on that
            // account's record and come back when it signs in again.
            foreach (var b in new List<BountyBody>(BountyBody.All.Values))
            {
                if (b == null || b.Definition == null || IsCrewOpen(b.Id)) continue;
                var bst = acc != null ? StateOf(b.Definition) : ContractState.None;
                if (bst != ContractState.TargetDown && bst != ContractState.Active) b.Unload();
            }
            if (acc != null)
            {
                bool changed = ApplyCrewTo(acc);
                foreach (var rec in new List<ContractRecord>(acc.contracts))
                {
                    var def = Find(rec.bountyId);
                    if (def == null) continue;
                    var st = (ContractState)rec.state;
                    if (IsCrewOpen(def.Id))
                    {
                        if (_tracked == null && st == ContractState.Active) _tracked = def;
                        continue;
                    }
                    if (st == ContractState.TargetDown && BountyBody.Find(def) == null && ProofCount(def) == 0 && ProofDrop(def) == null)
                    {
                        // The game restarted with the bounty down but not turned in: its body is back where it was last
                        // seen (lying there, behind the car it was in, where it was being carried).
                        if (RestoreBody(def)) { if (_tracked == null) _tracked = def; continue; }
                        // Nothing to go on: the subject has resurfaced.
                        rec.state = (int)ContractState.Active;
                        st = ContractState.Active;
                        changed = true;
                    }
                    if (st == ContractState.TargetDown && _tracked == null) _tracked = def;
                    if (st == ContractState.Active)
                    {
                        OpenOwnContract(def);
                        if (_tracked == null) _tracked = def;
                    }
                }
                if (changed) NetAccounts.MarkChanged();
                var home = Find(homeTracked);
                if (home != null && (StateOf(home) == ContractState.Active || StateOf(home) == ContractState.TargetDown)) _tracked = home;
            }
            Changed?.Invoke();
        }

        // ================================================================== co-op: your own contracts wait at home

        /// <summary>
        /// Co-op guest: your own contract ledger, the bounty you were tracking and where your downed bounties' bodies lie
        /// are set aside (on the account, so it's saved) while you're in a friend's world, and your own open contracts
        /// come off the ledger: there you work their world's contracts. <see cref="RestoreHome"/> puts it all back.
        /// Safe to call again (a later sign-in, the scene loading after joining from the menu).
        /// </summary>
        static void StashHome(NetAccount acc)
        {
            bool changed = false;
            if (!acc.awayFromHome)
            {
                acc.awayFromHome = true;
                acc.homeContracts = new List<ContractRecord>(acc.contracts.Count);
                foreach (var c in acc.contracts) if (c != null) acc.homeContracts.Add(Copy(c));
                acc.homeTracked = _instance != null && _instance._tracked != null ? _instance._tracked.Id : "";
                acc.homeBodyKeys = new List<string>();
                acc.homeBodyValues = new List<string>();
                for (int i = 0; i < acc.appDataKeys.Count && i < acc.appDataValues.Count; i++)
                {
                    var key = acc.appDataKeys[i];
                    if (key == null || !key.StartsWith(BountyBody.SaveKey, StringComparison.Ordinal) || string.IsNullOrEmpty(acc.appDataValues[i])) continue;
                    acc.homeBodyKeys.Add(key);
                    acc.homeBodyValues.Add(acc.appDataValues[i]);
                }
                changed = true;
            }
            // Your own open contracts wait at home (one that's also open in this world stays: it's the crew's now).
            if (acc.contracts.RemoveAll(c => c == null || ((c.state == (int)ContractState.Active || c.state == (int)ContractState.TargetDown) && !IsCrewOpen(c.bountyId))) > 0)
                changed = true;
            if (changed) NetAccounts.MarkChanged();
        }

        /// <summary>
        /// Back in your own world: your contract ledger exactly as you left it (the friend's world's contracts stay
        /// there), and where your downed bounties' bodies lie. The money their contracts paid stays in your bank, and your
        /// totals keep counting it. Returns the id of the bounty you were tracking at home (null if nothing was set aside).
        /// </summary>
        static string RestoreHome(NetAccount acc)
        {
            if (!acc.awayFromHome) return null;
            acc.awayFromHome = false;
            acc.contracts = new List<ContractRecord>();
            if (acc.homeContracts != null) foreach (var c in acc.homeContracts) if (c != null) acc.contracts.Add(Copy(c));
            // Body spots as they were at home (paying a crew contract there may have cleared one of the same bounty).
            for (int i = 0; i < acc.appDataKeys.Count && i < acc.appDataValues.Count; i++)
                if (acc.appDataKeys[i] != null && acc.appDataKeys[i].StartsWith(BountyBody.SaveKey, StringComparison.Ordinal)) acc.appDataValues[i] = "";
            if (acc.homeBodyKeys != null && acc.homeBodyValues != null)
                for (int i = 0; i < acc.homeBodyKeys.Count && i < acc.homeBodyValues.Count; i++) acc.Set(acc.homeBodyKeys[i], acc.homeBodyValues[i]);
            string tracked = acc.homeTracked ?? "";
            acc.homeContracts = new List<ContractRecord>();
            acc.homeTracked = "";
            acc.homeBodyKeys = new List<string>();
            acc.homeBodyValues = new List<string>();
            NetAccounts.MarkChanged();
            return tracked;
        }

        static ContractRecord Copy(ContractRecord c) => new ContractRecord
        {
            bountyId = c.bountyId, state = c.state, accepted = c.accepted, updated = c.updated, reward = c.reward, claims = c.claims,
        };

        /// <summary>Open contracts of your own waiting at home while you're in a friend's world (0 when you're home).</summary>
        public static int HomeOpenCount
        {
            get
            {
                var acc = NetAccounts.Current;
                if (acc == null || !acc.awayFromHome || acc.homeContracts == null) return 0;
                int n = 0;
                foreach (var c in acc.homeContracts)
                    if (c != null && (c.state == (int)ContractState.Active || c.state == (int)ContractState.TargetDown)) n++;
                return n;
            }
        }

        /// <summary>Puts a downed bounty's body back where the account last saw it. False: no record of it.</summary>
        static bool RestoreBody(BountyDefinition def)
        {
            if (!BountyBody.Saved(def, out var mode, out var point) || mode == BodyMode.Gone) return false;
            if (float.IsNaN(point.x) || float.IsNaN(point.y) || float.IsNaN(point.z)) return false;
            return BountyBody.Lying(def, point) != null;
        }

        // ================================================================== spawning

        BountyTarget Spawn(BountyDefinition def, Vector3? near = null)
        {
            Despawn(def);
            var pos = FindSpawnPoint(def, near);
            var face = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            var t = BountyTarget.Create(def, pos, face);
            _live[def.Id] = t;
            return t;
        }

        void Despawn(BountyDefinition def)
        {
            // Co-op copies of the host's bounties belong to the co-op session: just let go of them.
            if (_live.TryGetValue(def.Id, out var t) && t != null && !t.IsRemote) Destroy(t.gameObject);
            _live.Remove(def.Id);
        }

        /// <summary>For testing: spawns a bounty in front of the player without a contract.</summary>
        public BountyTarget SpawnNearPlayer(BountyDefinition def, float distance = 12f)
        {
            var pc = CityPlayerController.Active;
            var origin = pc != null ? pc.transform.position : Vector3.zero;
            var fwd = pc != null ? pc.transform.forward : Vector3.forward;
            var p = origin + fwd * distance;
            if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var hit, 10f, ~0, QueryTriggerInteraction.Ignore)) p = hit.point;
            Despawn(def);
            var t = BountyTarget.Create(def, p, Quaternion.LookRotation(-fwd, Vector3.up));
            _live[def.Id] = t;
            Changed?.Invoke();
            return t;
        }

        static float HorizontalDistance(Vector3 p)
        {
            var pc = CityPlayerController.Active;
            if (pc == null) return 0f;
            var d = p - pc.transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        Vector3 FindSpawnPoint(BountyDefinition def, Vector3? near = null)
        {
            var pc = CityPlayerController.Active;
            var origin = near ?? (pc != null ? pc.transform.position : Vector3.zero);
            float r = Mathf.Clamp(def.height * 0.17f, 0.3f, 0.75f);

            var gen = FindAnyObjectByType<CyberpunkCityGenerator>();
            List<Vector3> points;
            if (Districts.CityZones.HasLayout)
            {
                // Only in the subject's own zone; never in the neutral zone around the apartment.
                var zone = def.zone == Districts.ZoneId.Downtown ? Districts.ZoneId.Subs : def.zone;
                points = new List<Vector3>(Districts.CityZones.SidewalkPoints(zone));
                if (near == null && pc != null && Districts.CityZones.ZoneAt(origin) != zone && points.Count > 0)
                {
                    // Outside the zone: measure the distance band from the zone's nearest point instead.
                    origin = Nearest(points, origin);
                }
            }
            else points = gen != null ? gen.GetSidewalkPoints() : new List<Vector3>();
            // Shuffle so every contract lands somewhere different.
            for (int i = points.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (points[i], points[j]) = (points[j], points[i]);
            }
            Vector3? fallback = null;
            float fallbackScore = float.MaxValue;
            foreach (var p0 in points)
            {
                var d = p0 - origin;
                d.y = 0f;
                float dist = d.magnitude;
                bool inBand = dist >= def.minSpawnDistance && dist <= def.maxSpawnDistance;
                float score = inBand ? 0f : Mathf.Min(Mathf.Abs(dist - def.minSpawnDistance), Mathf.Abs(dist - def.maxSpawnDistance));
                if (!inBand && score >= fallbackScore) continue;
                if (!TryClear(p0, def.height, r, out var p)) continue;
                if (inBand) return p;
                fallback = p;
                fallbackScore = score;
            }
            if (fallback.HasValue) return fallback.Value;

            // No city: try random points around the player at ground level.
            for (int i = 0; i < 40; i++)
            {
                var dir = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward;
                var p = origin + dir * UnityEngine.Random.Range(def.minSpawnDistance, def.maxSpawnDistance);
                if (Physics.Raycast(p + Vector3.up * 200f, Vector3.down, out var hit, 400f, ~0, QueryTriggerInteraction.Ignore) &&
                    TryClear(hit.point, def.height, r, out var q)) return q;
            }
            return origin + Vector3.forward * 10f;
        }

        static Vector3 Nearest(List<Vector3> points, Vector3 from)
        {
            Vector3 best = from;
            float bd = float.MaxValue;
            foreach (var q in points)
            {
                float d = (q - from).sqrMagnitude;
                if (d < bd) { bd = d; best = q; }
            }
            return best;
        }

        static bool TryClear(Vector3 p, float height, float radius, out Vector3 result)
        {
            result = p;
            for (int k = 0; k < 5; k++)
            {
                var q = p + (k == 0 ? Vector3.zero : Quaternion.Euler(0f, k * 72f, 0f) * Vector3.forward * 1.6f);
                if (!Physics.Raycast(q + Vector3.up * 1.5f, Vector3.down, out var ground, 4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                var feet = ground.point;
                var a = feet + Vector3.up * (radius + 0.12f);
                var b = feet + Vector3.up * Mathf.Max(radius + 0.13f, height - radius);
                if (Physics.CheckCapsule(a, b, radius, ~0, QueryTriggerInteraction.Ignore)) continue;
                result = feet + Vector3.up * 0.02f;
                return true;
            }
            return false;
        }

        // ================================================================== co-op crew contracts

        /// <summary>How this game takes part in a shared (co-op) world.</summary>
        public enum CrewRole
        {
            /// <summary>Playing alone: contracts are yours only.</summary>
            Solo,
            /// <summary>Your world is open: your game runs every bounty for the whole crew.</summary>
            Host,
            /// <summary>You're in a friend's world: their game runs the bounties, contracts go through them.</summary>
            Guest,
        }

        /// <summary>A crew contract changed (host → every guest).</summary>
        public enum CrewEvent : byte { Accepted = 1, TargetDown = 2, Paid = 3, Abandoned = 4 }

        /// <summary>A guest asks the host to act on a crew contract.</summary>
        public enum CrewAsk : byte { Accept = 1, Abandon = 2, ProofUploaded = 3 }

        public struct CrewUpdate
        {
            public CrewEvent kind;
            public string bountyId;
            /// <summary>The hunter who took / finished / called it off.</summary>
            public string by;
            public long reward;
            /// <summary>TargetDown: where the body lies.</summary>
            public Vector3 point;
            /// <summary>Catch-up sync (joining a world): no HUD messages.</summary>
            public bool quiet;
        }

        struct CrewEntry
        {
            public ContractState state;
            public string by;
            public long reward;
            public Vector3 point;
        }

        static readonly Dictionary<string, CrewEntry> Crew = new Dictionary<string, CrewEntry>();

        public static CrewRole Role { get; private set; }

        /// <summary>Host: a crew contract changed. The co-op session sends it to every guest.</summary>
        public static event Action<CrewUpdate> CrewBroadcast;
        /// <summary>Guest: ask the host to accept / abandon / pay out a crew contract. The co-op session sends it.</summary>
        public static event Action<CrewAsk, string> CrewRequest;
        /// <summary>Co-op: this hunter's name as the others see it (the HSC handle by default).</summary>
        public static Func<string> HunterName;

        static string MyName
        {
            get
            {
                var n = HunterName?.Invoke();
                if (!string.IsNullOrEmpty(n)) return n;
                var acc = NetAccounts.Current;
                return acc != null && !string.IsNullOrEmpty(acc.displayName) ? acc.displayName : "A hunter";
            }
        }

        static string Who(string by) => string.IsNullOrEmpty(by) ? "a hunter" : by == MyName ? "you" : by;

        /// <summary>True if the bounty is an open (active / target down) crew contract in the shared world.</summary>
        public static bool IsCrewOpen(string bountyId) =>
            Role != CrewRole.Solo && bountyId != null && Crew.TryGetValue(bountyId, out var e) &&
            (e.state == ContractState.Active || e.state == ContractState.TargetDown);

        public static bool IsCrewOpen(BountyDefinition def) => def != null && IsCrewOpen(def.Id);

        /// <summary>A line for the HSC app explaining crew contracts and the current boss scaling (null when solo).</summary>
        public static string CrewNote(BountyDefinition def)
        {
            if (Role == CrewRole.Solo) return null;
            int n = BountyHunters.PartySize;
            string s = "CREW CONTRACT: whoever takes it, it's on every hunter's ledger in this world, and when anyone turns the body in at a police station everyone gets the full payout.";
            if (n > 1 && def != null)
                s += $" Threat scaled for {n} hunters: {def.CoopHealthScale(n):0.##}x health, +{Mathf.RoundToInt((def.CoopDamageScale(n) - 1f) * 100f)}% damage, faster attacks.";
            return s;
        }

        static void Broadcast(CrewEvent kind, BountyDefinition def, string by, Vector3 point = default, bool quiet = false)
        {
            if (Role != CrewRole.Host) return;
            long reward = Crew.TryGetValue(def.Id, out var e) && e.reward > 0 ? e.reward : def.reward;
            CrewBroadcast?.Invoke(new CrewUpdate { kind = kind, bountyId = def.Id, by = by, reward = reward, point = point, quiet = quiet });
        }

        /// <summary>Co-op: your world opened. Your open contracts become crew contracts.</summary>
        public static void BeginHosting()
        {
            Role = CrewRole.Host;
            Crew.Clear();
            var acc = NetAccounts.Current;
            if (acc == null) return;
            foreach (var rec in acc.contracts)
            {
                var st = (ContractState)rec.state;
                if (st != ContractState.Active && st != ContractState.TargetDown) continue;
                var def = Find(rec.bountyId);
                if (def == null) continue;
                var body = BountyBody.Find(def);
                Crew[def.Id] = new CrewEntry { state = st, by = MyName, reward = rec.reward > 0 ? rec.reward : def.reward, point = body != null ? body.GroundPoint : default };
            }
            Changed?.Invoke();
        }

        /// <summary>
        /// Host: the crew contracts a joining hunter picks up (every open one; a downed one says where its body is -
        /// where it's being carried or driven, the co-op session's body sync says right after).
        /// </summary>
        public static List<CrewUpdate> CrewSnapshot()
        {
            var list = new List<CrewUpdate>();
            if (Role != CrewRole.Host) return list;
            foreach (var kv in Crew)
            {
                if (kv.Value.state == ContractState.Active)
                    list.Add(new CrewUpdate { kind = CrewEvent.Accepted, bountyId = kv.Key, by = kv.Value.by, reward = kv.Value.reward, quiet = true });
                else if (kv.Value.state == ContractState.TargetDown)
                {
                    var body = BountyBody.Find(kv.Key);
                    var at = body != null ? (body.Mode == BodyMode.Ground ? body.GroundPoint : body.Position) : kv.Value.point;
                    list.Add(new CrewUpdate { kind = CrewEvent.TargetDown, bountyId = kv.Key, by = kv.Value.by, reward = kv.Value.reward, point = at, quiet = true });
                }
            }
            return list;
        }

        /// <summary>
        /// Co-op: you joined a friend's world. You play their world's bounties now: the host's game runs them, and the
        /// host's open contracts land on your ledger. Your own contracts wait at home (<see cref="StashHome"/>): their
        /// targets and bodies leave this game, and <see cref="LeaveCrew"/> puts them back as they were.
        /// </summary>
        public static void JoinAsGuest(List<CrewUpdate> hostContracts)
        {
            Role = CrewRole.Guest;
            Crew.Clear();
            int n = 0;
            foreach (var u in hostContracts)
            {
                if (Find(u.bountyId) == null) continue;
                bool down = u.kind == CrewEvent.TargetDown;
                Crew[u.bountyId] = new CrewEntry { state = down ? ContractState.TargetDown : ContractState.Active, by = u.by, reward = u.reward, point = u.point };
                n++;
            }
            // Before our own targets go (it remembers the bounty we were tracking).
            var me = NetAccounts.Current;
            if (me != null) StashHome(me);
            if (_instance != null) _instance.RemoveOwnTargets();
            // Our copies of the bodies of crew bounties already down (the body sync moves them where they really are).
            foreach (var u in hostContracts)
            {
                var def = Find(u.bountyId);
                if (def == null || u.kind != CrewEvent.TargetDown) continue;
                var mine = BountyBody.Find(def);
                if (mine != null) mine.Unload();   // ours from before joining: the host's is the real one now
                BountyBody.Lying(def, u.point);
            }
            // Re-sync with the account: crew contracts onto the ledger (our own wait at home).
            if (_instance != null) _instance.OnSession();
            else
            {
                var acc = NetAccounts.Current;
                if (acc != null && ApplyCrewTo(acc)) NetAccounts.MarkChanged();
            }
            if (n > 0) HUDMessages.Show($"CREW CONTRACTS: {n} active in this world - you're on all of them", HUDTheme.Accent);
            Changed?.Invoke();
        }

        /// <summary>
        /// Co-op: the shared world ended for you (left a friend's world, or closed yours). A guest gets their own
        /// contract ledger back as it was before joining (<see cref="RestoreHome"/>); the money earned there stays.
        /// <paramref name="resumeOwnBounties"/>: back in your own world, your open contracts' targets respawn here.
        /// </summary>
        public static void LeaveCrew(bool resumeOwnBounties = true)
        {
            var was = Role;
            Role = CrewRole.Solo;
            Crew.Clear();
            string homeTracked = null;
            var acc = NetAccounts.Current;
            if (was == CrewRole.Guest && acc != null) homeTracked = RestoreHome(acc);
            if (_instance != null) _instance.AfterCrew(was, resumeOwnBounties, homeTracked);
            Changed?.Invoke();
        }

        /// <summary>Guest: the co-op session made our copy of one of the host's bounties.</summary>
        public static void LinkCrewTarget(BountyTarget copy)
        {
            if (Role != CrewRole.Guest || copy == null || copy.Definition == null) return;
            var m = Instance;
            if (m == null) return;
            m._live[copy.Definition.Id] = copy;
            Changed?.Invoke();
        }

        /// <summary>Host: a guest asked for something.</summary>
        public static void HostHandleRequest(CrewAsk ask, string bountyId, string from, Vector3? near)
        {
            if (Role != CrewRole.Host) return;
            var def = Find(bountyId);
            var m = Instance;
            if (def == null || m == null) return;
            switch (ask)
            {
                case CrewAsk.Accept: m.HostAccept(def, from, near); break;
                case CrewAsk.Abandon:
                    if (!IsCrewOpen(def.Id)) return;
                    m.EndCrewContract(def, from);
                    Broadcast(CrewEvent.Abandoned, def, from);
                    break;
                case CrewAsk.ProofUploaded:
                    if (!IsCrewOpen(def.Id)) return;
                    m.PayCrewShare(def, from);
                    Broadcast(CrewEvent.Paid, def, from);
                    break;
            }
        }

        /// <summary>Guest: the host reports a crew contract change.</summary>
        public static void GuestApply(CrewUpdate u)
        {
            if (Role != CrewRole.Guest) return;
            var def = Find(u.bountyId);
            if (def == null) return;
            var m = _instance;
            Crew.TryGetValue(def.Id, out var e);
            bool known = Crew.ContainsKey(def.Id);
            switch (u.kind)
            {
                case CrewEvent.Accepted:
                {
                    Crew[def.Id] = new CrewEntry { state = ContractState.Active, by = u.by, reward = u.reward };
                    var acc = NetAccounts.Current;
                    if (acc != null && SetRecord(acc, def, ContractState.Active, u.reward)) NetAccounts.MarkChanged();
                    if (m != null && m._tracked == null) m._tracked = def;
                    if (!u.quiet)
                        HUDMessages.Show(u.by == MyName
                            ? "HSC CONTRACT ACCEPTED: " + def.subjectName.ToUpperInvariant() + "  //  CREW CONTRACT"
                            : "CREW CONTRACT: " + def.subjectName.ToUpperInvariant() + "  //  taken by " + Who(u.by), HUDTheme.Hot);
                    break;
                }
                case CrewEvent.TargetDown:
                {
                    if (known && e.state != ContractState.Active) return;
                    Crew[def.Id] = new CrewEntry { state = ContractState.TargetDown, by = u.by, reward = u.reward, point = u.point };
                    var acc = NetAccounts.Current;
                    if (acc != null && SetRecord(acc, def, ContractState.TargetDown, u.reward)) NetAccounts.MarkChanged();
                    // Our copy of the body: our copy of the target falls and becomes it, or it lies where the host says.
                    if (BountyBody.Find(def) == null)
                    {
                        var copy = m != null ? m.LiveTarget(def) : null;
                        if (copy != null) BountyBody.FromCorpse(copy);
                        else BountyBody.Lying(def, u.point);
                    }
                    if (!u.quiet)
                    {
                        HUDMessages.Show($"TARGET NEUTRALIZED - pick up {def.subjectName}'s body and take it to a police station", HUDTheme.Warn);
                        FirstBountyGuide.OnBountyDown(def);
                    }
                    break;
                }
                case CrewEvent.Paid:
                {
                    if (!known || e.state == ContractState.Paid || e.state == ContractState.Abandoned) return;   // we uploaded it ourselves
                    if (m != null) m.PayCrewShare(def, u.by);
                    else Crew[def.Id] = new CrewEntry { state = ContractState.Paid, by = u.by, reward = u.reward };
                    break;
                }
                case CrewEvent.Abandoned:
                {
                    if (!known) return;
                    if (m != null) m.EndCrewContract(def, u.by);
                    else Crew.Remove(def.Id);
                    break;
                }
            }
            Changed?.Invoke();
        }

        /// <summary>Puts the crew's open contracts on <paramref name="acc"/>'s ledger. True if anything changed.</summary>
        static bool ApplyCrewTo(NetAccount acc)
        {
            if (Role == CrewRole.Solo) return false;
            bool changed = false;
            foreach (var kv in Crew)
            {
                if (kv.Value.state != ContractState.Active && kv.Value.state != ContractState.TargetDown) continue;
                var def = Find(kv.Key);
                if (def != null && SetRecord(acc, def, kv.Value.state, kv.Value.reward)) changed = true;
            }
            return changed;
        }

        static bool SetRecord(NetAccount acc, BountyDefinition def, ContractState state, long reward)
        {
            var rec = acc.Contract(def.Id);
            if (rec != null && rec.state == (int)state) return false;
            if (rec == null) { rec = new ContractRecord { bountyId = def.Id }; acc.contracts.Add(rec); }
            if (state == ContractState.Active) rec.accepted = DateTime.Now.Ticks;
            rec.state = (int)state;
            rec.updated = DateTime.Now.Ticks;
            rec.reward = reward > 0 ? reward : def.reward;
            return true;
        }

        /// <summary>An open contract of the logged-in account that isn't on the crew yet.</summary>
        void OpenOwnContract(BountyDefinition def)
        {
            switch (Role)
            {
                case CrewRole.Solo:
                    Spawn(def);
                    break;
                case CrewRole.Host:
                {
                    var t = LiveTarget(def);
                    if (t == null || !t.IsAlive) Spawn(def);
                    var rec = RecordOf(def);
                    Crew[def.Id] = new CrewEntry { state = ContractState.Active, by = MyName, reward = rec != null && rec.reward > 0 ? rec.reward : def.reward };
                    Broadcast(CrewEvent.Accepted, def, MyName);
                    break;
                }
                case CrewRole.Guest:
                    // Never in a friend's world: your own contracts wait at home (StashHome took them off the ledger).
                    break;
            }
        }

        void HostAccept(BountyDefinition def, string from, Vector3? near)
        {
            if (Crew.TryGetValue(def.Id, out var e) && (e.state == ContractState.Active || e.state == ContractState.TargetDown))
            {
                // Already on: make sure the asker's game agrees.
                if (e.state == ContractState.Active) Broadcast(CrewEvent.Accepted, def, e.by, default, true);
                else Broadcast(CrewEvent.TargetDown, def, e.by, e.point);
                return;
            }
            var acc = NetAccounts.Current;
            if (acc != null && SetRecord(acc, def, ContractState.Active, def.reward)) NetAccounts.MarkChanged();
            var t = LiveTarget(def);
            if (t == null || !t.IsAlive) Spawn(def, near);
            Crew[def.Id] = new CrewEntry { state = ContractState.Active, by = from, reward = def.reward };
            if (_tracked == null) _tracked = def;
            HUDMessages.Show("CREW CONTRACT: " + def.subjectName.ToUpperInvariant() + "  //  taken by " + Who(from), HUDTheme.Hot);
            Broadcast(CrewEvent.Accepted, def, from);
            Changed?.Invoke();
        }

        /// <summary>Someone else turned the body in at a police station: pay this hunter's share.</summary>
        void PayCrewShare(BountyDefinition def, string by)
        {
            Crew.TryGetValue(def.Id, out var e);
            Crew[def.Id] = new CrewEntry { state = ContractState.Paid, by = by, reward = e.reward };
            // The body's been booked: this game's copy of it goes (off our shoulder too, if we had it).
            RemoveBody(def);
            // An old tag is spent too: take back this hunter's copy (still on the ground, or picked up).
            if (_drops.TryGetValue(def.Id, out var drop))
            {
                var inv = PlayerInventory.Local;
                if (drop != null) Destroy(drop.gameObject);
                else if (inv != null) inv.Consume(ProofItem(def), 1);
                _drops.Remove(def.Id);
            }
            if (_tracked == def) _tracked = null;
            Despawn(def);

            var acc = NetAccounts.Current;
            if (acc == null)
            {
                HUDMessages.Show($"CREW BOUNTY PAID by {Who(by)} - sign in to the HSC network to get your share next time", HUDTheme.Warn);
                return;
            }
            var rec = acc.Contract(def.Id);
            if (rec == null || (rec.state != (int)ContractState.Active && rec.state != (int)ContractState.TargetDown)) return;
            long reward = WithBonus(rec.reward > 0 ? rec.reward : e.reward > 0 ? e.reward : def.reward);
            Bank.Deposit(acc, reward, $"HSC crew bounty payout // case {def.caseNumber} // {def.subjectName} // turned in by {by}", save: false);
            RaisePaid(def, reward);
            rec.state = (int)ContractState.Paid;
            rec.claims++;
            rec.updated = DateTime.Now.Ticks;
            acc.totalEarned += reward;
            acc.bountiesClaimed++;
            NetAccounts.MarkChanged();
            HUDMessages.Show($"CREW BOUNTY PAID  +{Bank.Format(reward)}  //  turned in by {Who(by)}", HUDTheme.Heal);
            DeviceSounds.Cash();
            Changed?.Invoke();
        }

        /// <summary>A crew contract was called off (by <paramref name="by"/>).</summary>
        void EndCrewContract(BountyDefinition def, string by)
        {
            Crew.Remove(def.Id);
            var rec = RecordOf(def);
            if (rec != null && (rec.state == (int)ContractState.Active || rec.state == (int)ContractState.TargetDown))
            {
                rec.state = (int)ContractState.Abandoned;
                rec.updated = DateTime.Now.Ticks;
                NetAccounts.MarkChanged();
            }
            RemoveDrop(def);
            RemoveBody(def);
            Despawn(def);
            if (_tracked == def) _tracked = null;
            HUDMessages.Show($"CREW CONTRACT CALLED OFF: {def.subjectName.ToUpperInvariant()}  //  by {Who(by)}", HUDTheme.Warn);
            Changed?.Invoke();
        }

        void RemoveDrop(BountyDefinition def)
        {
            var drop = ProofDrop(def);
            if (drop != null) Destroy(drop.gameObject);
            _drops.Remove(def.Id);
        }

        /// <summary>Guest: this game's own bounties leave the world (the host's game runs the bounties now).</summary>
        void RemoveOwnTargets()
        {
            foreach (var kv in new List<KeyValuePair<string, BountyTarget>>(_live))
            {
                var t = kv.Value;
                if (t != null && !t.IsRemote)
                {
                    t.gameObject.SetActive(false);   // gone right away (Destroy waits for the end of the frame)
                    Destroy(t.gameObject);
                }
                _live.Remove(kv.Key);
            }
            _tracked = null;
        }

        void AfterCrew(CrewRole was, bool resumeOwnBounties, string homeTracked)
        {
            // Let go of copies of the host's bounties (the co-op session removes them).
            foreach (var kv in new List<KeyValuePair<string, BountyTarget>>(_live))
                if (kv.Value == null || kv.Value.IsRemote) _live.Remove(kv.Key);

            var acc = NetAccounts.Current;
            if (was == CrewRole.Guest)
            {
                // The friend's world's bounties stay in their world: the bodies lying (or carried) here were theirs, and
                // so were old proof tags dropped for their contracts. Ours were set aside when we joined and come back below.
                _tracked = null;
                foreach (var b in new List<BountyBody>(BountyBody.All.Values)) if (b != null) b.Unload();
                foreach (var kv in new List<KeyValuePair<string, ItemPickup>>(_drops))
                {
                    var d = Find(kv.Key);
                    var st = d != null && acc != null ? StateOf(d) : ContractState.None;
                    if (st == ContractState.Active || st == ContractState.TargetDown) continue;
                    if (kv.Value != null) Destroy(kv.Value.gameObject);
                    _drops.Remove(kv.Key);
                }
            }
            if (was == CrewRole.Guest && resumeOwnBounties && acc != null)
            {
                // Back in your own world: your own open contracts carry on here, where you left them.
                bool changed = false;
                foreach (var rec in acc.contracts)
                {
                    var def = Find(rec.bountyId);
                    if (def == null) continue;
                    if (rec.state == (int)ContractState.TargetDown && BountyBody.Find(def) == null && ProofCount(def) == 0 && !RestoreBody(def))
                    {
                        // No record of where its body lies: the subject resurfaces.
                        rec.state = (int)ContractState.Active;
                        changed = true;
                    }
                    if (rec.state == (int)ContractState.TargetDown && _tracked == null) _tracked = def;
                    if (rec.state != (int)ContractState.Active || LiveTarget(def) != null) continue;
                    Spawn(def);
                    if (_tracked == null) _tracked = def;
                }
                if (changed) NetAccounts.MarkChanged();
                var home = Find(homeTracked);
                if (home != null && (StateOf(home) == ContractState.Active || StateOf(home) == ContractState.TargetDown)) _tracked = home;
            }
            else if (was == CrewRole.Host)
            {
                // Bounties guests took while you weren't signed in have no contract of yours: they go.
                foreach (var kv in new List<KeyValuePair<string, BountyTarget>>(_live))
                {
                    var def = Find(kv.Key);
                    var st = def != null ? StateOf(def) : ContractState.None;
                    if (st == ContractState.Active || st == ContractState.TargetDown) continue;
                    if (kv.Value != null && kv.Value.IsAlive) Destroy(kv.Value.gameObject);
                    _live.Remove(kv.Key);
                    if (_tracked == def) _tracked = null;
                }
            }
        }
    }
}
