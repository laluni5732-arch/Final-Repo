using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Districts
{
    /// <summary>A corrections officer at a jail: who's in the cells, how the district works.</summary>
    public class JailGuard : StaffNpc
    {
        protected override Voices.StaffRole VoiceRole => Voices.StaffRole.Guard;

        const string BusyGreeting = "Another hunter. You lot keep us in business.";
        // Read aloud for the lines that name inmates or count them (the text keeps the names).
        const string VisitingSpoken = "Visiting hours are over. Your catch isn't going anywhere, if that's what you're worried about.";
        const string CatchesSpoken = "We've got some of your catches in the block. Quiet ones, mostly.";
        static readonly string[] EmptyGreetings =
        {
            "Cells are empty tonight. Go fill them.",
            "Nobody in holding. Bring us someone and the precinct will send them here.",
            "Detention center. Staff only past the line, hunter.",
        };
        const string NobodyLine = "Nobody right now. Turn in a bounty at any police station and they'll be transferred here.";
        const string BlockSpoken = "Take a look in the block. All brought in by hunters like you.";
        const string HowLine = "You bring a tag to a police station front desk. They pay you and book the subject. Anyone wanted in this district ends up in these cells.";
        const string PrecinctSpoken = "Nearest precinct, front desk. I've put it on your map.";
        const string AnyPrecinctLine = "Any precinct front desk.";
        static readonly string[] Farewells = { "Keep your nose clean.", "Move along.", "See you when you bring the next one." };

        public override string Greeting() => GreetingLine().text;

        public override (string text, string spoken) GreetingLine()
        {
            var names = Inmates();
            if (names.Count > 0)
            {
                switch (PickIndex(3))
                {
                    case 0: return ($"Visiting hours are over. {names[0]}'s not going anywhere, if that's what you're worried about.", VisitingSpoken);
                    case 1: return ($"We've got {names.Count} of your catches in the block. Quiet ones, mostly.", CatchesSpoken);
                    default: return (BusyGreeting, null);
                }
            }
            return (Pick(EmptyGreetings), null);
        }

        List<string> Inmates()
        {
            var list = new List<string>();
            var f = Facility;
            if (f == null) return list;
            foreach (var j in f.root.GetComponentsInChildren<Transform>())
                if (j.name.StartsWith("Inmate - ")) list.Add(j.name.Substring(9));
            return list;
        }

        public override List<DialogOption> Options(NpcDialog d)
        {
            var list = new List<DialogOption>
            {
                new DialogOption("Who's locked up?", () =>
                {
                    var names = Inmates();
                    if (names.Count == 0) d.Say(NobodyLine);
                    else d.Say("In the block: " + string.Join(", ", names) + ". All brought in by hunters like you.", BlockSpoken);
                }),
                new DialogOption("How do prisoners get here?", () => d.Say(HowLine)),
                new DialogOption("Where do I turn in bounties?", () =>
                {
                    var p = CityFacilities.Nearest(FacilityKind.Police, transform.position);
                    if (p != null) MapWaypoint.Set(p.door, "POLICE STATION");
                    if (p != null) d.Say($"{p.name}, front desk. I've put it on your map.", PrecinctSpoken);
                    else d.Say(AnyPrecinctLine);
                }),
                Leave(d, Farewells),
            };
            return list;
        }

        [Voices.VoiceScript]
        static IEnumerable<Voices.ScriptedLine> VoiceLines()
        {
            var said = new List<string> { VisitingSpoken, CatchesSpoken, BusyGreeting };
            said.AddRange(EmptyGreetings);
            said.AddRange(new[] { NobodyLine, BlockSpoken, HowLine, PrecinctSpoken, AnyPrecinctLine });
            said.AddRange(Farewells);
            return BakeLines(Voices.VoiceCast.CityVoices(null), "City: jail guard", said);
        }
    }

    /// <summary>
    /// The hospital's admissions desk: patches you up for a fee (the district's rate) and explains how the
    /// EMTs work.
    /// </summary>
    public class HospitalReceptionist : StaffNpc
    {
        protected override Voices.StaffRole VoiceRole => Voices.StaffRole.Clerk;

        long TreatmentPrice
        {
            get
            {
                var f = Facility;
                long bill = f != null ? CityZones.Get(f.zone).hospitalBill : 1000;
                var hp = LocalPlayer.Health;
                float missing = hp != null ? 1f - hp.Fraction : 0f;
                return System.Math.Max(50, (long)Mathf.Round(bill * 0.5f * missing / 10f) * 10);
            }
        }

        const string BleedingGreeting = "You're bleeding on my desk. Sit down, we'll get you seen.";
        static readonly string[] Greetings =
        {
            "Admissions. Emergency, appointment, or just lost?",
            "Welcome to the ER. Insurance card? No? Card card, then.",
            "Hunters keep us busy. What can I do for you?",
        };
        static readonly string[] PatchedLines = { "All done. Try not to come back tonight.", "Stitched, scanned, sent home. That's the job.", "There. Good as new, or close enough." };
        const string NotHurtReason = "You're not hurt.";
        const string DownLine = "If you go down out there, a crewmate can get you back up. If nobody can, our EMTs come for you in an ambulance and bring you to the hospital in that district. You wake up in one of our beds. The bill comes out of your account.";
        static readonly string[] Farewells = { "Stay in one piece.", "Next!", "Drink some water." };

        /// <summary>The cost of a stay. The bill is fixed per zone, so each zone's version is baked as it is.</summary>
        static string StayLine(long bill, string where) =>
            $"Ambulance, treatment and a bed: {Money(bill)} in {where}. If your account can't cover it, we take what's there.";

        public override string Greeting()
        {
            var hp = LocalPlayer.Health;
            if (hp != null && hp.Fraction < 0.5f) return BleedingGreeting;
            return Pick(Greetings);
        }

        public override List<DialogOption> Options(NpcDialog d)
        {
            var hp = LocalPlayer.Health;
            bool hurt = hp != null && hp.IsAlive && hp.Current < hp.Max - 0.5f;
            long price = TreatmentPrice;
            var list = new List<DialogOption>
            {
                new DialogOption(hurt ? $"Patch me up ({Money(price)})" : "Patch me up", () =>
                {
                    if (!Charge(price, "Hospital treatment: " + place, out var why)) { d.Say(why, PaymentFailedSpoken); return; }
                    hp.Heal(hp.Max);
                    HUDAudio.Play(HUDAudio.HealSound);
                    d.Say(Pick(PatchedLines));
                    d.SetOptions(Options(d));
                }, hurt ? null : NotHurtReason),
                new DialogOption("What happens if I go down?", () => d.Say(DownLine)),
                new DialogOption("How much is a stay here?", () =>
                {
                    var f = Facility;
                    long bill = f != null ? CityZones.Get(f.zone).hospitalBill : 1000;
                    d.Say(StayLine(bill, f != null ? f.ZoneName : "this district"));
                }),
                Leave(d, Farewells),
            };
            return list;
        }

        [Voices.VoiceScript]
        static IEnumerable<Voices.ScriptedLine> VoiceLines()
        {
            var said = new List<string> { BleedingGreeting };
            said.AddRange(Greetings);
            said.Add(PaymentFailedSpoken);
            said.AddRange(PatchedLines);
            said.Add(NotHurtReason);
            said.Add(DownLine);
            foreach (var z in CityZones.All) said.Add(StayLine(z.hospitalBill, z.displayName));
            said.Add(StayLine(1000, "this district"));
            said.AddRange(Farewells);
            return BakeLines(Voices.VoiceCast.CityVoices(null), "City: hospital admissions", said);
        }
    }

    /// <summary>The attending physician: a free quick check-up, and the one by your bed when you wake up after the EMTs.</summary>
    public class HospitalDoctor : StaffNpc
    {
        protected override Voices.StaffRole VoiceRole => Voices.StaffRole.Medical;

        float _lastFreebie = -999f;

        static readonly string[] WokeGreetings =
        {
            "Welcome back. The EMTs said you were flatlining in the street. You're fine now; stitched and scanned.",
            "Easy. You took a beating out there. We patched you up; the billing desk will want a word.",
            "You're awake. Good. Whoever did that to you, I'd stay away for a bit.",
        };
        static readonly string[] Greetings = { "Busy shift. What's wrong?", "Doctor's in. Make it quick, the ER's full.", "Hunter, right? I can tell by the scars." };
        const string FreebieLine = "Quick shot of nano-gel. On the house. For the rest, see admissions.";
        const string AlreadyReason = "Already had a look.";
        static readonly string[] Advice =
        {
            "Bring medkits. The pharmacy sells them. They work faster than I do.",
            "Fight with a crew. A crewmate can get you up before the EMTs have to.",
            "Check the recommended level before you take a warrant. Below it, you'll be seeing me a lot.",
        };
        static readonly string[] Farewells = { "Off you go.", "Don't make me see you again tonight.", "Rest up." };

        public override string Greeting()
        {
            if (Downed.WokeAt(facilityId)) return Pick(WokeGreetings);
            return Pick(Greetings);
        }

        public override List<DialogOption> Options(NpcDialog d)
        {
            var hp = LocalPlayer.Health;
            bool can = Time.time - _lastFreebie > 300f;
            return new List<DialogOption>
            {
                new DialogOption("Can you take a quick look at me?", () =>
                {
                    _lastFreebie = Time.time;
                    if (hp != null && hp.IsAlive) hp.Heal(hp.Max * 0.35f);
                    HUDAudio.Play(HUDAudio.HealSound);
                    d.Say(FreebieLine);
                    d.SetOptions(Options(d));
                }, can ? null : AlreadyReason),
                new DialogOption("Any advice?", () => d.Say(Pick(Advice))),
                Leave(d, Farewells),
            };
        }

        [Voices.VoiceScript]
        static IEnumerable<Voices.ScriptedLine> VoiceLines()
        {
            var said = new List<string>(WokeGreetings);
            said.AddRange(Greetings);
            said.Add(FreebieLine);
            said.Add(AlreadyReason);
            said.AddRange(Advice);
            said.AddRange(Farewells);
            return BakeLines(Voices.VoiceCast.CityVoices(null), "City: hospital doctor", said);
        }
    }
}
