using System.Collections.Generic;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Districts
{
    /// <summary>
    /// The hotel front desk: book a room (one stay, any length: the room is yours until you check out or book
    /// somewhere else). The clerk gives you a numbered room on one of the guest floors and tells you where it is:
    /// "Room 1003, 10th floor, the elevator's right behind me". Its door upstairs is lit green and only opens for you;
    /// inside are a bed that saves, a stash and a wardrobe (<see cref="HotelTower"/>).
    /// </summary>
    public class HotelClerk : StaffNpc
    {
        protected override Voices.StaffRole VoiceRole => Voices.StaffRole.Clerk;

        long Price
        {
            get
            {
                var f = Facility;
                return f != null && f.price > 0 ? f.price : f != null ? CityZones.Get(f.zone).hotelPrice : 400;
            }
        }

        HotelTower Tower => HotelTower.For(facilityId);

        /// <summary>The local player's room here (0 = not a guest).</summary>
        int MyRoom
        {
            get
            {
                var t = Tower;
                return t != null ? t.MyRoom : 0;
            }
        }

        public override string Prompt
        {
            get
            {
                if (!DistrictState.HasHotelRoom(facilityId)) return $"Book a room ({Money(Price)}) with {personName}";
                int room = MyRoom;
                return room != 0
                    ? $"Talk to {personName} (you're in room {room}, floor {HotelTower.FloorOf(room)})"
                    : "Talk to " + personName + " (you're a guest)";
            }
        }

        static readonly string[] GuestGreetings = { "Welcome back. Your room's ready. The elevator's right behind me.", "Evening. Your key card still works.", "Need anything for your room?" };
        static readonly string[] NewGreetings = { "Looking for a room? Bed, a safe for your gear, and nobody asks where you've been.", "Checking in?" };
        // Read aloud for the welcome that names the hotel and its price (the text keeps both).
        const string WelcomeSpoken = "Welcome in. Rooms are one price a stay, as long as you like.";
        const string CheckedOutLine = "All checked out. Anything in your room's stash stays in our safe; book again to get it back.";
        const string HouseSpoken = "There's a house for sale you're cleared to live in. Comes with a garage. I've put it on your map.";
        const string NoHouseLine = "Nothing for sale that you're cleared to live in. Keep levelling up.";
        const string UpstairsLine = "Your room's upstairs. Take the elevator behind me.";
        static readonly string[] Farewells = { "Enjoy your stay.", "Have a good night.", "Come again." };

        // ------------------------------------------------------------------ where your room is

        /// <summary>"1003" read aloud: "ten oh three".</summary>
        static string RoomWords(int room) => ApartmentClerk.Words(room / 100) + " oh " + ApartmentClerk.Words(room % 100);

        static string WhereText(int room)
        {
            int floor = HotelTower.FloorOf(room);
            return $"You're in room {room}, on the {floor}{ApartmentClerk.Suffix(floor)} floor. The elevator's right behind me: press {floor}, and look for the door lit green.";
        }

        /// <summary>One line per room (floors 2-10, doors 1-4), baked for every city voice.</summary>
        static string WhereSpoken(int room)
        {
            int floor = HotelTower.FloorOf(room);
            return $"You're in room {RoomWords(room)}, on the {ApartmentClerk.Ordinal(floor)} floor. The elevator's right behind me. Press {ApartmentClerk.Words(floor)}, and look for the door lit green.";
        }

        /// <summary>Says where the room is (and puts it on the HUD so it can't be missed).</summary>
        void TellRoom(NpcDialog d, int room, string before = "", string after = "")
        {
            if (room == 0) { d.Say(before + UpstairsLine + after, string.IsNullOrEmpty(before) && string.IsNullOrEmpty(after) ? null : UpstairsLine); return; }
            d.Say(before + WhereText(room) + after, WhereSpoken(room));
            HUDMessages.Show($"ROOM {room}  //  FLOOR {HotelTower.FloorOf(room)}  //  ELEVATOR BEHIND THE FRONT DESK", accent);
        }

        // ------------------------------------------------------------------ talk

        /// <summary>What's around: one line per zone (a fixed set, so each is baked as it is).</summary>
        static string AroundLine(ZoneDefinition zone) => zone.neutral
            ? "Downtown: neutral ground, no warrants served. Police, hospital, shops; all close by."
            : $"{zone.displayName}. {zone.tagline} Hunters need level {zone.requiredLevel} to work here; {zone.recommendedLevel} if you want to sleep well.";

        public override string Greeting() => GreetingLine().text;

        public override (string text, string spoken) GreetingLine()
        {
            if (DistrictState.HasHotelRoom(facilityId)) return (Pick(GuestGreetings), null);
            int i = PickIndex(NewGreetings.Length + 1);
            if (i == NewGreetings.Length) return ($"Welcome to {place}. Rooms are {Money(Price)} a stay.", WelcomeSpoken);
            return (NewGreetings[i], null);
        }

        public override List<DialogOption> Options(NpcDialog d)
        {
            var list = new List<DialogOption>();
            bool guest = DistrictState.HasHotelRoom(facilityId);
            if (!guest)
                list.Add(new DialogOption($"Book a room ({Money(Price)})", () =>
                {
                    var old = CityFacilities.Find(DistrictState.Hotel);
                    if (!Charge(Price, "Hotel room: " + place, out var why)) { d.Say(why, PaymentFailedSpoken); return; }
                    var tower = Tower;
                    int room = tower != null ? tower.RandomRoom() : 0;
                    DistrictState.BookHotel(facilityId, room);
                    if (string.IsNullOrEmpty(DistrictState.Home) || old != null && DistrictState.Home == old.id) DistrictState.SetHome(facilityId);
                    Progression.PlayerProgress.AddStat("hotel_stays", 1);
                    GameMenu.GameFlow.Save(false);
                    room = MyRoom;   // (what the hotel settled on)
                    string before = old != null
                        ? $"Here's your key card. I'll let {old.name} know you've moved out; your things there stay in their safe. "
                        : "Here's your key card. ";
                    TellRoom(d, room, before, " Bed, wardrobe and a stash for your gear.");
                    d.SetOptions(Options(d));
                }));
            else
            {
                list.Add(new DialogOption("Where's my room?", () => TellRoom(d, MyRoom)));
                list.Add(new DialogOption("Check out", () =>
                {
                    DistrictState.CheckOut();
                    GameMenu.GameFlow.Save(false);
                    d.Say(CheckedOutLine);
                    d.SetOptions(Options(d));
                }));
            }
            list.Add(new DialogOption("What's around here?", () => d.Say(AroundLine(CityZones.Get(CityZones.ZoneAt(transform.position))))));
            list.Add(new DialogOption("Rather own a place?", () =>
            {
                Facility best = null;
                foreach (var h in CityFacilities.OfKind(FacilityKind.House))
                    if (!DistrictState.OwnsHouse(h.id) && !CityZones.IsLocked(h.zone) && (best == null || h.price < best.price)) best = h;
                if (best != null) MapWaypoint.Set(best.door, best.name.ToUpperInvariant());
                if (best != null) d.Say($"There's a house for sale at {best.name} for {Money(best.price)}. Comes with a garage. I've put it on your map.", HouseSpoken);
                else d.Say(NoHouseLine);
            }));
            list.Add(Leave(d, Farewells));
            return list;
        }

        [Voices.VoiceScript]
        static IEnumerable<Voices.ScriptedLine> VoiceLines()
        {
            // The clerk's voice comes from their name (the city seed): bake every city voice.
            var said = new List<string>(GuestGreetings);
            said.AddRange(NewGreetings);
            said.AddRange(new[] { WelcomeSpoken, PaymentFailedSpoken, CheckedOutLine, HouseSpoken, NoHouseLine, UpstairsLine });
            foreach (var z in CityZones.All) said.Add(AroundLine(z));
            said.AddRange(Farewells);
            // Every room a hotel can hand out: floors 2..10, doors 1..4.
            for (int fi = 0; fi < CyberpunkCityGenerator.HotelMaxFloors; fi++)
                for (int s = 0; s < 4; s++)
                    said.Add(WhereSpoken(HotelTower.RoomNumber(fi, s)));
            return BakeLines(Voices.VoiceCast.CityVoices(null), "City: hotel clerk", said);
        }
    }
}
