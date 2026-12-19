using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;

namespace Districts
{
    /// <summary>
    /// The desk sergeant at a police station's front desk: where bounties get paid. Bring the subject's body in (over
    /// your shoulder, then talk to the sergeant or put it down at the desk) and they book the subject and pay the
    /// contract into your bank account, and your crew's on a crew contract. Proof tags from older saves still count.
    /// They also tell you about the district.
    /// </summary>
    public class PoliceOfficer : StaffNpc
    {
        protected override Voices.StaffRole VoiceRole => Voices.StaffRole.Police;

        public override string Prompt
        {
            get
            {
                int n = 0;
                foreach (var d in BountyManager.Catalog) if (Turnable(d)) n++;
                return n > 0 ? $"Turn in bounty ({n}) to {personName}" : "Talk to " + personName;
            }
        }

        static bool Turnable(BountyDefinition d)
        {
            var st = BountyManager.StateOf(d);
            if (st != ContractState.Active && st != ContractState.TargetDown) return false;
            if (BountyManager.ProofCount(d) > 0) return true;   // a tag from an older save
            return BodyHere(d) != null;
        }

        /// <summary>The subject's body, here to hand over: over your shoulder, or lying right by you.</summary>
        static BountyBody BodyHere(BountyDefinition d)
        {
            var b = BountyBody.Find(d);
            if (b == null) return null;
            if (b.CarriedOnFootByLocal) return b;
            if (b.Mode != BodyMode.Ground || b.Animating) return null;
            var me = LocalPlayer.Go;
            if (me == null) return null;
            float r = BountyManager.BodyHandOverRange;
            return (b.Position - me.transform.position).sqrMagnitude <= r * r ? b : null;
        }

        /// <summary>A body of yours waiting out in a car's trunk (a reminder to carry it in).</summary>
        static bool BodyInTrunk()
        {
            foreach (var b in BountyBody.All.Values)
            {
                if (b == null || b.Mode != BodyMode.Trunk) continue;
                var st = BountyManager.StateOf(b.Definition);
                if (st == ContractState.Active || st == ContractState.TargetDown) return true;
            }
            return false;
        }

        // Read aloud for the lines with a subject, a proof, an amount or a count in them (the text keeps those).
        const string OneTagSpoken = "That a tag I see? HSC said you were on it. Put it on the desk and I'll book 'em.";
        const string TagsSpoken = "A stack of tags? Busy night, hunter. Put them on the desk one at a time.";
        const string OneBodySpoken = "Is that who I think it is over your shoulder? HSC said you were on it. Put the body down at the desk and I'll book it.";
        const string BodiesSpoken = "More than one for me? Busy night, hunter. I'll book them one at a time.";
        const string TrunkSpoken = "Got a body in your trunk? Carry it in here. I'm not walking out to the lot.";
        const string AllBookedSpoken = "Subjects booked. The money's in your account. Don't spend it all at the casino.";
        /// <summary>When the bounty system refuses a tag (its reason is shown).</summary>
        const string RefusedSpoken = "No can do, hunter. Get that sorted and come back.";
        static readonly string[] HuntingGreetings =
        {
            "Desk's open, but I can't pay out without a body. Bring them in and you get paid.",
            "No body, no payout. HSC rules, not mine.",
            "Still hunting? Bring the body in and the money's yours.",
        };
        static readonly string[] Greetings =
        {
            "Precinct front desk. You here to turn someone in, or just out of the rain?",
            "Evening. Bounty payouts at this desk, complaints at the next one. Next one's closed.",
            "Hunters. Always walking in like they own the place. What do you need?",
        };
        /// <summary>Said before the payout message; the first names the subject ({0}).</summary>
        static readonly string[] BookedLeads = { "{0}, booked and processed. ", "Prints match. That's our guy. ", "HSC confirms the ID. " };
        static readonly string[] BookedSpoken =
        {
            "Booked and processed. The payout's in your account.",
            "Prints match. That's our guy. The payout's in your account.",
            "HSC confirms the ID. The payout's in your account.",
        };
        const string OpenWarrantsSpoken = "HSC has warrants open at your clearance. Check the bounty app on your phone.";
        const string NoWarrantsLine = "Nothing at your clearance right now.";
        const string NextZoneSpoken = " Level up and they'll let you into the next district.";
        const string AllClearSpoken = " You're cleared for everything in the city, hunter.";
        static readonly string[] Farewells = { "Stay safe out there.", "Don't make me book you next.", "Back to work, hunter." };

        /// <summary>What the district's like: one line per zone (a fixed set, so each is baked as it is).</summary>
        static string DistrictLine(ZoneDefinition def) => def.neutral
            ? $"{def.displayName}'s neutral ground. Hunters sleep here, nobody hunts here: no warrants are ever served in {def.displayName}. Subs is south, Slums west, Rich east."
            : $"{def.displayName}. {def.description} HSC clears hunters from level {def.requiredLevel}; I'd want level {def.recommendedLevel} before I went looking for trouble.";

        public override string Greeting() => GreetingLine().text;

        public override (string text, string spoken) GreetingLine()
        {
            var ready = new List<BountyDefinition>();
            foreach (var d in BountyManager.Catalog) if (Turnable(d)) ready.Add(d);
            int bodies = 0;
            foreach (var d in ready) if (BodyHere(d) != null) bodies++;
            if (bodies > 0)
                return bodies == 1 && ready.Count == 1
                    ? ($"Is that {ready[0].subjectName} over your shoulder? HSC said you were on it. Put the body down at the desk and I'll book it.", OneBodySpoken)
                    : ($"{ready.Count} for me? Busy night, hunter. I'll book them one at a time.", BodiesSpoken);
            if (ready.Count > 0)
                return ready.Count == 1
                    ? ($"That a {ready[0].proofName} I see? {ready[0].subjectName}... HSC said you were on it. Put it on the desk and I'll book 'em.", OneTagSpoken)
                    : ($"{ready.Count} tags? Busy night, hunter. Put them on the desk one at a time.", TagsSpoken);
            if (BodyInTrunk()) return (TrunkSpoken, null);
            if (BountyManager.ActiveContractCount > 0) return (Pick(HuntingGreetings), null);
            return (Pick(Greetings), null);
        }

        public override List<DialogOption> Options(NpcDialog d)
        {
            var list = new List<DialogOption>();
            var ready = new List<BountyDefinition>();
            foreach (var def in BountyManager.Catalog) if (Turnable(def)) ready.Add(def);
            int shown = 0;
            foreach (var def in ready)
            {
                if (shown == 3 && ready.Count > 4) break;
                var target = def;
                var rec = BountyManager.RecordOf(def);
                long reward = rec != null && rec.reward > 0 ? rec.reward : def.reward;
                list.Add(new DialogOption($"Turn in {def.subjectName} ({Money(reward)})", () => TurnIn(d, target)));
                shown++;
            }
            if (ready.Count > shown)
                list.Add(new DialogOption($"Turn them all in ({ready.Count})", () =>
                {
                    long before = Bank.Balance;
                    int n = 0;
                    string last = null;
                    foreach (var def in ready)
                        if (BountyManager.Instance.SubmitProof(def, out var m, atStation: true)) { n++; Booked(def); }
                        else last = m;
                    long got = Bank.Balance - before;
                    if (n > 0) d.Say($"{n} subjects booked. {Money(got)} is in your account. Don't spend it all at the casino.", AllBookedSpoken);
                    else d.Say(last, RefusedSpoken);
                    d.SetOptions(Options(d));
                }));
            list.Add(new DialogOption("What's this district like?", () => d.Say(DistrictLine(CityZones.Get(CityZones.ZoneAt(transform.position))))));
            list.Add(new DialogOption("Any warrants I can take?", () =>
            {
                var w = WarrantLine();
                d.Say(w.text, w.spoken);
            }));
            list.Add(Leave(d, Farewells));
            return list;
        }

        void TurnIn(NpcDialog d, BountyDefinition def)
        {
            var mgr = BountyManager.Instance;
            if (mgr.SubmitProof(def, out var msg, atStation: true))
            {
                Booked(def);
                int i = PickIndex(BookedLeads.Length);
                d.Say(string.Format(BookedLeads[i], def.subjectName) + msg, BookedSpoken[i]);
            }
            else
            {
                Devices.DeviceSounds.Deny();
                d.Say(msg, RefusedSpoken);
            }
            d.SetOptions(Options(d));
        }

        static void Booked(BountyDefinition def)
        {
            Progression.PlayerProgress.AddStat("bounties_turned_in", 1);
            JailBlock.Book(def);
        }

        // ------------------------------------------------------------------ the desk

        protected override void OnSpawned()
        {
            // The desk in front of the sergeant counts as the sergeant: look at the desk (or past a tag on it) and talk.
            // (Only the sergeant's own body could be aimed at, and over the desk that's a narrow target.)
            var desk = new GameObject("Desk (talk)");
            desk.transform.SetParent(transform, false);
            desk.transform.localPosition = new Vector3(0f, 1.2f, 0.85f);
            var bc = desk.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(1.8f, 0.9f, 1.1f);
        }

        static readonly Collider[] DeskHits = new Collider[32];
        readonly HashSet<ItemPickup> _deskSeen = new HashSet<ItemPickup>();
        BountyDefinition _deskWaiting;
        float _deskWaitUntil, _nextDesk;

        protected override void Update()
        {
            base.Update();
            if (Time.time < _nextDesk) return;
            _nextDesk = Time.time + 0.25f;
            try { DeskTurnIn(); }
            catch (System.Exception e) { Debug.LogException(e); }
        }

        /// <summary>
        /// "Put it down at the desk and I'll book it": a body you put down at the desk (or at its foot) is booked as if
        /// handed over. Old proof tags dropped on the desk too, instead of having to be fished back up: ours goes back
        /// into the inventory and straight in; one a co-op crew shares (dropped from an inventory) is taken the
        /// network's way first, then booked when it arrives.
        /// </summary>
        void DeskTurnIn()
        {
            var me = LocalPlayer.Go;
            var mgr = BountyManager.Instance;
            if (me == null || mgr == null) return;
            if ((me.transform.position - transform.position).sqrMagnitude > 12f * 12f) return;
            DeskBodies();
            if (_deskWaiting != null)
            {
                if (BountyManager.ProofCount(_deskWaiting) > 0) { var w = _deskWaiting; _deskWaiting = null; DeskBook(w); }
                else if (Time.time > _deskWaitUntil) _deskWaiting = null;
            }
            _deskSeen.RemoveWhere(x => x == null);
            var desk = transform.position + transform.forward * 0.95f + Vector3.up * 1.1f;
            int n = Physics.OverlapSphereNonAlloc(desk, 2f, DeskHits, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var p = DeskHits[i] != null ? DeskHits[i].GetComponentInParent<ItemPickup>() : null;
                if (p == null || _deskSeen.Contains(p)) continue;
                var proof = p.Stack != null ? p.Stack.Item as BountyProofItem : null;
                if (proof == null) continue;
                _deskSeen.Add(p);   // (once: if it can't be taken, it isn't tried again every quarter second)
                var def = BountyManager.Find(proof.bountyId);
                if (def == null) continue;
                var st = BountyManager.StateOf(def);
                if (st != ContractState.Active && st != ContractState.TargetDown) continue;   // nothing to book it against: leave it be
                if (p.NetId != 0)
                {
                    p.Interact();
                    _deskWaiting = def;
                    _deskWaitUntil = Time.time + 4f;
                    continue;
                }
                if (p.GiveTo(PlayerInventory.Local) > 0) continue;   // inventory full: it stays on the desk
                DeskBook(def);
            }
        }

        /// <summary>How near the desk a body put down counts as handed over (metres, across the floor).</summary>
        const float DeskBodyRange = 2.6f;
        readonly Dictionary<BountyBody, float> _deskBodyTried = new Dictionary<BountyBody, float>();

        /// <summary>
        /// Bodies put down at the desk. Only ones this game's player put down (in co-op every game has a copy of the
        /// body: the hunter who put it there books it, once).
        /// </summary>
        void DeskBodies()
        {
            var desk = transform.position + transform.forward * 0.95f;
            foreach (var b in BountyBody.All.Values)
            {
                if (b == null || b.Mode != BodyMode.Ground || b.Animating || b.Definition == null) continue;
                var p = b.Position;
                var flat = p - desk;
                if (Mathf.Abs(flat.y) > 2.5f) continue;
                flat.y = 0f;
                if (flat.sqrMagnitude > DeskBodyRange * DeskBodyRange) continue;
                if (BodyCarrier.LastPutDown != b && BountyBody.GrabRequest != null) continue;   // a crewmate's: theirs to book
                if (_deskBodyTried.TryGetValue(b, out float t) && Time.time < t) continue;
                _deskBodyTried[b] = Time.time + 6f;   // (a refusal isn't repeated every quarter second)
                var st = BountyManager.StateOf(b.Definition);
                if (st != ContractState.Active && st != ContractState.TargetDown) continue;
                DeskBook(b.Definition, b);
                break;   // the registry changed if it was booked
            }
        }

        void DeskBook(BountyDefinition def, BountyBody body = null)
        {
            if (body == null && !Turnable(def)) return;
            if (BountyManager.Instance.SubmitProof(def, out var msg, atStation: true, handed: body))
            {
                Booked(def);
                Devices.DeviceSounds.Success();
                HUDMessages.Show(personName + ": " + string.Format(BookedLeads[PickIndex(BookedLeads.Length)], def.subjectName) + msg, HUDTheme.Heal);
            }
            else
            {
                Devices.DeviceSounds.Deny();
                HUDMessages.Show(personName + ": " + msg, HUDTheme.Hot);
            }
        }

        /// <summary>The warrants you can take: the text has the counts and levels, the spoken line doesn't.</summary>
        static (string text, string spoken) WarrantLine()
        {
            int lvl = CityZones.LocalLevel;
            int open = 0, locked = 0, next = int.MaxValue;
            string nextZone = "";
            foreach (var def in BountyManager.Catalog)
            {
                if (BountyManager.Accessible(def)) { open++; continue; }
                locked++;
                if (def.RequiredLevel < next) { next = def.RequiredLevel; nextZone = def.ZoneName; }
            }
            string a = open > 0 ? $"HSC has {open} warrant{(open == 1 ? "" : "s")} open at your clearance. Check the bounty app on your phone." : NoWarrantsLine;
            string aSpoken = open > 0 ? OpenWarrantsSpoken : NoWarrantsLine;
            return locked > 0
                ? (a + $" Get to level {next} and they'll let you into {nextZone} work.", aSpoken + NextZoneSpoken)
                : (a + " You're cleared for everything in the city, hunter. Lvl " + lvl + ".", aSpoken + AllClearSpoken);
        }

        [Voices.VoiceScript]
        static IEnumerable<Voices.ScriptedLine> VoiceLines()
        {
            var said = new List<string> { OneTagSpoken, TagsSpoken, OneBodySpoken, BodiesSpoken, TrunkSpoken };
            said.AddRange(HuntingGreetings);
            said.AddRange(Greetings);
            said.AddRange(BookedSpoken);
            said.Add(AllBookedSpoken);
            said.Add(RefusedSpoken);
            foreach (var z in CityZones.All) said.Add(DistrictLine(z));
            foreach (var w in new[] { OpenWarrantsSpoken, NoWarrantsLine })
            {
                said.Add(w + NextZoneSpoken);
                said.Add(w + AllClearSpoken);
            }
            said.AddRange(Farewells);
            return BakeLines(Voices.VoiceCast.CityVoices(null), "City: police desk sergeant", said);
        }
    }

    /// <summary>
    /// A jail's holding cells: subjects turned in at any police station end up in the cells of their district's
    /// jail (the latest few). Built by the city generator; prisoners are the bounty models, standing behind bars.
    /// </summary>
    public class JailBlock : MonoBehaviour
    {
        public string facilityId;
        public ZoneId zone;
        static readonly List<JailBlock> All = new List<JailBlock>();
        static readonly List<string> _booked = new List<string>();   // bounty ids, latest last (this session)

        readonly List<GameObject> _inmates = new List<GameObject>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { All.Clear(); _booked.Clear(); }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); Refresh(); }
        void OnDisable() => All.Remove(this);

        /// <summary>A subject was turned in: they show up in their district's jail.</summary>
        public static void Book(BountyDefinition def)
        {
            if (def == null) return;
            _booked.Remove(def.Id);
            _booked.Add(def.Id);
            foreach (var j in All) if (j != null) j.Refresh();
        }

        /// <summary>After loading: subjects this hunter was paid for are already behind bars.</summary>
        static void SeedFromAccount()
        {
            if (_booked.Count > 0) return;
            var acc = Devices.NetAccounts.Current;
            if (acc == null) return;
            var recs = new List<Devices.ContractRecord>(acc.contracts);
            recs.Sort((a, b) => a.updated.CompareTo(b.updated));
            foreach (var r in recs)
                if (r.state == (int)ContractState.Paid && !_booked.Contains(r.bountyId)) _booked.Add(r.bountyId);
        }

        void Refresh()
        {
            SeedFromAccount();
            foreach (var g in _inmates) if (g != null) Destroy(g);
            _inmates.Clear();
            var f = CityFacilities.Find(facilityId);
            if (f == null || f.cells.Count == 0) return;
            int cell = 0;
            for (int i = _booked.Count - 1; i >= 0 && cell < f.cells.Count; i--)
            {
                var def = BountyManager.Find(_booked[i]);
                if (def == null) continue;
                bool mine = f.kind == FacilityKind.Jail ? def.zone == zone : true;
                if (!mine) continue;
                _inmates.Add(SpawnInmate(def, f.cells[cell++]));
            }
        }

        GameObject SpawnInmate(BountyDefinition def, Pose cell)
        {
            var go = new GameObject("Inmate - " + def.subjectName);
            go.transform.SetParent(transform, true);
            go.transform.SetPositionAndRotation(cell.position, cell.rotation);
            // Giants are squeezed into the cell.
            float fit = Mathf.Min(1f, 2.7f / Mathf.Max(0.5f, def.height));
            go.transform.localScale = Vector3.one * fit;
            try
            {
                var model = BountyTarget.SpawnModel(def, go.transform);
                var rig = model.gameObject.AddComponent<BountyRig>();
                rig.Hunch = def.hunch + 6f;
                rig.Init(go.transform, def.animatorController);
            }
            catch (System.Exception e) { Debug.LogException(e); }
            return go;
        }
    }
}
