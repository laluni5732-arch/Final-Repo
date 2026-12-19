using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using Districts;
using GameHUD;
using UnityEngine;

namespace Vehicles
{
    /// <summary>
    /// A mechanic shop (built by the city generator: an open drive-in bay with a lift): the mechanic you talk to opens
    /// the <see cref="MechanicWindow"/>, where you restyle and upgrade the cars you own. Cars must be here (parked near
    /// the shop) or in storage, which the shop has towed over. Shown on the map.
    /// </summary>
    public class MechanicShop : MonoBehaviour
    {
        public static readonly List<MechanicShop> All = new List<MechanicShop>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        /// <summary>How close one of your cars must be to the shop to work on it (metres).</summary>
        public const float WorkRadius = 35f;

        static readonly (string name, string tagline, string mechanic, bool female, Color accent)[] Profiles =
        {
            ("Torque & Chrome", "Custom work. Fast turnaround.", "Dex Moreno", false, new Color(1f, 0.55f, 0.2f)),
            ("Ghost Lane Kustoms", "We make cars disappear. Into the night.", "Juno Park", true, new Color(0.65f, 0.4f, 1f)),
            ("Ironsong Garage", "Built loud. Built proud.", "Abe Kessler", false, new Color(1f, 0.3f, 0.25f)),
            ("Pit Lane Neon", "Paint, glow, go.", "Marisol Vega", true, new Color(0.3f, 1f, 0.75f)),
        };

        public int index;
        public string DisplayName { get; private set; }
        public string Tagline { get; private set; }
        public string MechanicName { get; private set; }
        public Color Accent { get; private set; }
        public Vector3 Door { get; private set; }
        public Vector3 BayCenter { get; private set; }
        public Quaternion BayRotation { get; private set; }
        public Mechanic Mechanic { get; private set; }

        public static MechanicShop Create(Transform parent, int index, int seed, Vector3 keeperFloor, Vector3 keeperFacing,
                                          Vector3 door, Vector3 outward, float signWidth, Vector3 bayCenter, Quaternion bayRotation)
        {
            var p = Profiles[(index + seed) % Profiles.Length];
            var go = new GameObject("Mechanic Shop (" + p.name + ")");
            go.transform.SetParent(parent, false);
            go.transform.position = door;
            var s = go.AddComponent<MechanicShop>();
            s.index = index;
            s.DisplayName = p.name;
            s.Tagline = p.tagline;
            s.MechanicName = p.mechanic;
            s.Accent = p.accent;
            s.Door = door;
            s.BayCenter = bayCenter;
            s.BayRotation = bayRotation;

            VehicleSigns.Sign(go.transform, door + Vector3.up * 4.35f, outward, signWidth, p.name, "MECHANIC  //  CUSTOM SHOP", p.accent);

            // The mechanic: a body that matches the name.
            int look = 7300 + (index + seed) * 23;
            for (int i = 0; i < 16; i++)
            {
                bool female = HumanFactory.Staff(Outfit.Worker, look).build == HumanBuild.Female;
                if (female == p.female) break;
                look += 101;
            }
            var m = StaffNpc.Spawn<Mechanic>(go.transform, keeperFloor, keeperFacing, Outfit.Worker, look, "Mechanic", p.name, p.accent, "");
            m.personName = p.mechanic;
            m.Shop = s;
            m.name = "Mechanic (" + p.mechanic + ")";
            s.Mechanic = m;

            MinimapMarker.Add(go, MinimapIcon.Square, new Color(1f, 0.55f, 0.2f), "M", p.name, size: 20f, priority: 10).category = MapCategory.Mechanic;
            return s;
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);

        /// <summary>Every mechanic's voice (one per shop profile: the name and gender are fixed), for baking their lines.</summary>
        internal static IEnumerable<Voices.VoiceProfile> MechanicVoices()
        {
            foreach (var p in Profiles) yield return Voices.VoiceCast.Staff(p.mechanic, p.female, Voices.StaffRole.Mechanic);
        }

        /// <summary>Can this shop work on the car now? (Stored cars are towed over; cars out must be parked here.)</summary>
        public bool CanWorkOn(OwnedCarData c, out string why)
        {
            why = null;
            if (c == null) { why = "Pick a car."; return false; }
            if (c.stored) return true;
            var v = OwnedCars.VehicleOf(c);
            if (v == null) return true;
            if ((v.transform.position - BayCenter).sqrMagnitude > WorkRadius * WorkRadius)
            {
                why = "It's parked across town. Drive it here, or put it in a garage and we'll tow it over.";
                return false;
            }
            if (v.Driven && CityPlayerDriver.Local != null && CityPlayerDriver.Local.Vehicle == v && v.Physics != null && Mathf.Abs(v.Physics.ForwardSpeed) > 1f)
            {
                why = "Bring it to a stop first.";
                return false;
            }
            return true;
        }

        /// <summary>
        /// A damaged car at the shop that isn't one of yours (stolen, or towed here): the mechanic fixes it on the
        /// spot from the dialog. Null if there's none.
        /// </summary>
        public CityVehicle DamagedStrangerInBay()
        {
            CityVehicle best = null;
            float bestD = WorkRadius * WorkRadius;
            foreach (var v in CityVehicle.All)
            {
                if (v == null || v.State != CityVehicle.Mode.Local || v.scriptedPose || OwnedCars.DataOf(v) != null) continue;
                var o = v.GetComponent<OwnedVehicle>();
                if (o != null && o.mirror) continue;   // a friend's car: theirs to fix
                if (CarDamage.HealthOf(v) > CarDamage.Max - 0.5f) continue;
                float d = (v.transform.position - BayCenter).sqrMagnitude;
                if (d < bestD) { bestD = d; best = v; }
            }
            return best;
        }

        /// <summary>What the mechanic charges to fix a car that isn't yours (priced as a $30,000 car).</summary>
        public static long StrangerRepairPrice(CityVehicle v) =>
            Shop.ShopService.Discounted(CarDamage.RepairCost(CarDamage.HealthOf(v), 30000));

        /// <summary>Your car closest to the bay (within the work radius), for the window to start on.</summary>
        public OwnedCarData CarInBay()
        {
            OwnedCarData best = null;
            float bestD = WorkRadius * WorkRadius;
            foreach (var (c, v) in OwnedCars.OutInWorld())
            {
                float d = (v.transform.position - BayCenter).sqrMagnitude;
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }
    }

    /// <summary>The mechanic at a <see cref="MechanicShop"/>: talk to them to customise your cars.</summary>
    public class Mechanic : StaffNpc
    {
        public MechanicShop Shop;

        protected override Voices.StaffRole VoiceRole => Voices.StaffRole.Mechanic;

        static readonly string[] NoCarGreetings =
        {
            "No car? Then I've got nothing to fix. Go see a dealer, then come back and we'll make it yours.",
            "You walked here? Get yourself some wheels first. Then we talk paint.",
        };
        // Read aloud for the greetings that name the car in the bay (the text keeps the model).
        static readonly string[] CarHereSpoken =
        {
            "That your car out front? Nice. Let's make it nicer.",
            "Pull it into the bay. Paint, rims, glow, more go. What'll it be?",
        };
        static readonly string[] Greetings =
        {
            "Welcome in. Paint, rims, tint, underglow, engine work. If it's yours, I can make it better.",
            "Bring your ride in, or tell me which garage it's sitting in. I'll have it towed.",
            "Custom work, fast turnaround. What are we building today?",
        };
        const string NoCarLine = "You don't own a car yet. Buy one at a dealership; they're on your map.";
        const string ServicesLine = "Paint jobs, rims, window tint, underglow. And under the hood: engine, turbo, tyres, brakes, three stages each. Faster off the line, faster flat out, more grip, shorter stops.";
        static readonly string[] Tips =
        {
            "Tyres first. Power's no good if you can't put it down.",
            "Brakes are the cheapest way to go faster. Brake later, brake harder.",
            "Turbo's for the long boulevards downtown. In the Slums you want grip.",
        };
        static readonly string[] Farewells = { "Drive safe. Or don't. Just don't scratch my paint.", "Come back when it's dented.", "Keep it shiny." };

        public override string Greeting() => GreetingLine().text;

        public override (string text, string spoken) GreetingLine()
        {
            if (OwnedCars.Count == 0) return (Pick(NoCarGreetings), null);
            var here = Shop != null ? Shop.CarInBay() : null;
            if (here != null)
                return PickIndex(2) == 0
                    ? ($"That your {here.DisplayName} out front? Nice. Let's make it nicer.", CarHereSpoken[0])
                    : ($"Pull the {here.DisplayName} into the bay. Paint, rims, glow, more go. What'll it be?", CarHereSpoken[1]);
            return (Pick(Greetings), null);
        }

        // Repairs (car health): fixing a car that isn't one of yours, straight from the dialog.
        const string FixedLine = "All fixed. Runs like new. Try to keep it off the lamp posts.";
        const string CantAffordLine = "Parts and labour aren't free. Come back when you've got the money.";
        const string RepairServiceLine = "Dents, smoke, a dead engine: I fix it all. Your own cars are in the shop window. Anything else you drive in, I'll fix on the spot.";

        public override List<DialogOption> Options(NpcDialog d)
        {
            var list = new List<DialogOption>
            {
                new DialogOption("Let's work on my car", () =>
                {
                    if (OwnedCars.Count == 0) { d.Say(NoCarLine); return; }
                    d.Close();
                    MechanicWindow.Open(Shop);
                }),
                new DialogOption("What can you do?", () => d.Say(ServicesLine)),
                new DialogOption("Any driving tips?", () => d.Say(Pick(Tips))),
                Leave(d, Farewells),
            };
            // A beaten-up car out front that isn't yours (stolen, or the tow truck brought it): fix it here.
            var wreck = Shop != null ? Shop.DamagedStrangerInBay() : null;
            if (wreck != null)
            {
                long price = MechanicShop.StrangerRepairPrice(wreck);
                var acc = NetAccounts.Current;
                list.Insert(1, new DialogOption("Fix the car out front (" + Devices.Bank.Format(price) + ")", () => RepairStranger(d, wreck, price),
                    acc != null && acc.balance < price ? "Not enough money" : null));
            }
            else list.Insert(2, new DialogOption("Do you do repairs?", () => d.Say(RepairServiceLine)));
            return list;
        }

        void RepairStranger(NpcDialog d, CityVehicle v, long price)
        {
            if (v == null) return;
            var acc = NetAccounts.EnsureSignedIn();
            if (acc == null || acc.balance < price || !Devices.Bank.TryWithdraw(acc, price, (Shop != null ? Shop.DisplayName : "Mechanic") + ": repair", out _))
            {
                Devices.DeviceSounds.Deny();
                d.Say(CantAffordLine);
                return;
            }
            NetAccounts.MarkChanged();
            Devices.DeviceSounds.Cash();
            CarDamage.Of(v).Repair();
            HUDMessages.Show("CAR REPAIRED", HUDTheme.Heal);
            d.Say(FixedLine);
        }

        [Voices.VoiceScript]
        static IEnumerable<Voices.ScriptedLine> VoiceLines()
        {
            var said = new List<string>(NoCarGreetings);
            said.AddRange(CarHereSpoken);
            said.AddRange(Greetings);
            said.Add(NoCarLine);
            said.Add(ServicesLine);
            said.AddRange(Tips);
            said.AddRange(Farewells);
            said.Add(FixedLine);
            said.Add(CantAffordLine);
            said.Add(RepairServiceLine);
            return BakeLines(MechanicShop.MechanicVoices(), "City: mechanic", said);
        }
    }
}
