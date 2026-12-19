using System.Collections.Generic;
using GameHUD;
using UnityEngine;

namespace Districts
{
    /// <summary>
    /// The concierge behind the reception desk in your apartment tower's lobby: tells you which apartment is yours and
    /// which floor it's on (handy after a memory wipe), and how to get there. Spawned by the city generator with the
    /// tower's real floor (<see cref="Create"/>).
    /// </summary>
    public class ApartmentClerk : StaffNpc
    {
        protected override Voices.StaffRole VoiceRole => Voices.StaffRole.Clerk;

        /// <summary>The floor the apartment is on (the elevator button you press).</summary>
        public int floor = DefaultFloor;
        /// <summary>The number on the apartment door ("1004").</summary>
        public string unit = UnitFor(DefaultFloor);

        /// <summary>The generator's default apartment floor (the lines for it are baked as voice files).</summary>
        public const int DefaultFloor = 10;
        const int UnitOnFloor = 4;

        /// <summary>The apartment's number: the floor, then its door on that floor (floor 10 → "1004").</summary>
        public static string UnitFor(int floor) => (Mathf.Max(1, floor) * 100 + UnitOnFloor).ToString();

        /// <summary>The tower's clerk (one city, one tower).</summary>
        public static ApartmentClerk Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        /// <summary>Puts the concierge behind the lobby desk at <paramref name="floorPoint"/>, facing <paramref name="facing"/>.</summary>
        public static ApartmentClerk Create(Transform parent, Vector3 floorPoint, Vector3 facing, int apartmentFloor, int seed)
        {
            var c = Spawn<ApartmentClerk>(parent, floorPoint, facing, Outfit.Receptionist, seed, "Concierge", "Your apartment tower", new Color(0.35f, 0.85f, 1f), "");
            c.floor = Mathf.Max(1, apartmentFloor);
            c.unit = UnitFor(c.floor);
            return c;
        }

        protected override void OnSpawned()
        {
            Instance = this;
            // A map pin so "the front desk" is easy to find again.
            var m = MinimapMarker.Add(gameObject, MinimapIcon.Dot, accent, "", "Concierge (your apartment)", false, 14f, 5);
            m.category = MapCategory.Home;
            m.mapOnly = true;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public override string Prompt => "Talk to " + personName + " (front desk)";

        // ------------------------------------------------------------------ lines

        /// <summary>"10" → "tenth" (2-39, the floors a tower can have; anything else just reads the number).</summary>
        internal static string Ordinal(int n)
        {
            string[] ones = { "", "first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth", "ninth" };
            string[] teens = { "tenth", "eleventh", "twelfth", "thirteenth", "fourteenth", "fifteenth", "sixteenth", "seventeenth", "eighteenth", "nineteenth" };
            string[] tens = { "", "", "twenty", "thirty" };
            if (n >= 1 && n <= 9) return ones[n];
            if (n >= 10 && n <= 19) return teens[n - 10];
            if (n >= 20 && n <= 39) return n % 10 == 0 ? tens[n / 10].TrimEnd('y') + "ieth" : tens[n / 10] + " " + ones[n % 10];
            return n + "th";
        }

        /// <summary>"10" → "ten" (1-39).</summary>
        internal static string Words(int n)
        {
            string[] small =
            {
                "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve", "thirteen",
                "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen",
            };
            string[] tens = { "", "", "twenty", "thirty" };
            if (n >= 0 && n < 20) return small[n];
            if (n < 40) return n % 10 == 0 ? tens[n / 10] : tens[n / 10] + "-" + small[n % 10];
            return n.ToString();
        }

        /// <summary>The apartment number read aloud: "ten oh four".</summary>
        static string UnitSpoken(int floor) => Words(floor) + " oh " + Words(UnitOnFloor);

        internal static string Suffix(int n) => (n % 100) is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };

        static string WhereText(int floor) => $"You're in apartment {UnitFor(floor)}, on the {floor}{Suffix(floor)} floor. Take the elevator at the back of the lobby, press {floor}, and it's the door straight down the corridor.";
        static string WhereSpoken(int floor) => $"You're in apartment {UnitSpoken(floor)}, on the {Ordinal(floor)} floor. Take the elevator at the back of the lobby, press {Words(floor)}, and it's the door straight down the corridor.";

        static string GreetText(int i, int floor) => i switch
        {
            0 => $"Welcome home. Apartment {UnitFor(floor)}, {floor}{Suffix(floor)} floor, in case the city wiped it again.",
            1 => $"Evening, resident. You're up in {UnitFor(floor)}. {floor}{Suffix(floor)} floor.",
            _ => $"Front desk. If you've lost track: apartment {UnitFor(floor)}, on the {floor}{Suffix(floor)} floor.",
        };
        static string GreetSpoken(int i, int floor) => i switch
        {
            0 => $"Welcome home. Apartment {UnitSpoken(floor)}, {Ordinal(floor)} floor, in case the city wiped it again.",
            1 => $"Evening, resident. You're up in {UnitSpoken(floor)}. {Ordinal(floor)} floor.",
            _ => $"Front desk. If you've lost track: apartment {UnitSpoken(floor)}, on the {Ordinal(floor)} floor.",
        };

        static string ElevatorText(int floor) => $"Elevator's behind me, at the back of the lobby. Call it, step in and press {floor}. Your door is at the end of the corridor when the doors open.";
        static string ElevatorSpoken(int floor) => $"Elevator's behind me, at the back of the lobby. Call it, step in and press {Words(floor)}. Your door is at the end of the corridor when the doors open.";

        const string KioskLine = "The kiosk by the entrance sells ammo and meds, charged to your bank. The shops outside carry the rest.";
        const string KeyLine = "Your door slides open when you walk up to it. Your number is on the sign above it.";
        static readonly string[] Farewells = { "Have a good night.", "Mind yourself out there.", "Front desk's open all night." };

        public override string Greeting() => GreetingLine().text;

        public override (string text, string spoken) GreetingLine()
        {
            int i = PickIndex(3);
            return (GreetText(i, floor), GreetSpoken(i, floor));
        }

        public override List<DialogOption> Options(NpcDialog d)
        {
            return new List<DialogOption>
            {
                new DialogOption("Which apartment is mine?", () =>
                {
                    d.Say(WhereText(floor), WhereSpoken(floor));
                    HUDMessages.Show("YOUR APARTMENT: " + unit + "  //  FLOOR " + floor, accent);
                }),
                new DialogOption("How do I get up there?", () => d.Say(ElevatorText(floor), ElevatorSpoken(floor))),
                new DialogOption("Can I get into my place?", () => d.Say(KeyLine)),
                new DialogOption("Where do I buy supplies?", () => d.Say(KioskLine)),
                Leave(d, Farewells),
            };
        }

        [Voices.VoiceScript]
        static IEnumerable<Voices.ScriptedLine> VoiceLines()
        {
            // The concierge's voice comes from their name, which comes from the city seed; bake every city voice.
            var said = new List<string>();
            for (int i = 0; i < 3; i++) said.Add(GreetSpoken(i, DefaultFloor));
            said.Add(WhereSpoken(DefaultFloor));
            said.Add(ElevatorSpoken(DefaultFloor));
            said.Add(KioskLine);
            said.Add(KeyLine);
            said.AddRange(Farewells);
            return BakeLines(Voices.VoiceCast.CityVoices(null), "City: apartment concierge", said);
        }
    }
}
