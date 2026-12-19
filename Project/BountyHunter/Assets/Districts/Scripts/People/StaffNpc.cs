using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using Devices;
using GameHUD;
using Shop;
using UnityEngine;

namespace Districts
{
    /// <summary>
    /// Someone who works at a facility (desk sergeant, hospital receptionist, hotel clerk, casino cashier, jail
    /// guard...). Look at them and press Interact to talk (<see cref="NpcDialog"/>). They glance at you when you
    /// come close. Subclasses say what they say and offer what they offer.
    /// </summary>
    public abstract class StaffNpc : CityInteractable
    {
        public string personName = "Staff";
        public string title = "Staff";
        public string place = "";
        public Color accent = new Color(0.35f, 0.85f, 1f);
        /// <summary>Female body (and voice).</summary>
        public bool female;
        /// <summary>The facility they work at (<see cref="CityFacilities"/> id).</summary>
        public string facilityId = "";
        public BountyRig Rig { get; protected set; }

        public string PersonName => personName;
        public string Title => title;
        public string Place => place;
        public Color Accent => accent;
        public Facility Facility => CityFacilities.Find(facilityId);

        public override string Prompt => "Talk to " + personName;

        /// <summary>How they talk (sets the manner of their voice).</summary>
        protected virtual Voices.StaffRole VoiceRole => Voices.StaffRole.Generic;
        Voices.VoiceProfile _voice;
        /// <summary>Their speaking voice (male / female, job, a little variety from their name).</summary>
        public virtual Voices.VoiceProfile Voice => _voice ??= Voices.VoiceCast.Staff(personName, female, VoiceRole);
        /// <summary>Where their voice comes from.</summary>
        public Transform Mouth => Rig != null && Rig.Head != null ? Rig.Head : transform;

        protected int talks;
        float _lookW;

        /// <summary>What they say when you walk up.</summary>
        public abstract string Greeting();

        /// <summary>
        /// The greeting, with what's read aloud for it (null spoken = the text). Greetings with a changing part (a name,
        /// an amount) override this to give a fixed spoken line, so the voice has a baked file.
        /// </summary>
        public virtual (string text, string spoken) GreetingLine() => (Greeting(), null);

        /// <summary>The replies you can give (up to six).</summary>
        public abstract List<DialogOption> Options(NpcDialog dialog);

        /// <summary>Creates someone of type <typeparamref name="T"/> standing at a spot, facing <paramref name="facing"/>.</summary>
        public static T Spawn<T>(Transform parent, Vector3 floor, Vector3 facing, Outfit outfit, int seed, string title, string place,
                                 Color accent, string facilityId) where T : StaffNpc
        {
            facing.y = 0f;
            if (facing.sqrMagnitude < 1e-4f) facing = Vector3.forward;
            var go = new GameObject(typeof(T).Name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(floor, Quaternion.LookRotation(facing.normalized, Vector3.up));
            var n = go.AddComponent<T>();
            var look = HumanFactory.Staff(outfit, seed);
            n.female = look.build == HumanBuild.Female;
            n.personName = NameFor(outfit, seed, n.female);
            n.title = title;
            n.place = place;
            n.accent = accent;
            n.facilityId = facilityId ?? "";
            go.name = typeof(T).Name + " (" + n.personName + ")";
            n.Rig = HumanFactory.Create(look, go.transform);
            n.Rig.ApplyNow();

            var col = go.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.95f, 0f);
            col.height = 1.9f;
            col.radius = 0.32f;
            n.OnSpawned();
            return n;
        }

        /// <summary>The name <see cref="Spawn{T}"/> gives someone (their voice is picked from it, so baking needs it too).</summary>
        public static string NameFor(Outfit outfit, int seed, bool female) => PersonNames.Full(seed * 31 + (int)outfit, female);

        protected virtual void OnSpawned() { }

        protected virtual void Update()
        {
            if (Rig == null) return;
            var pc = CityPlayerController.Active;
            bool near = false;
            Vector3 target = Vector3.zero;
            if (pc != null && pc.playerCamera != null)
            {
                target = pc.playerCamera.transform.position;
                var to = target - transform.position;
                to.y = 0f;
                near = to.magnitude < 7f && Vector3.Dot(to.normalized, transform.forward) > -0.2f;
            }
            if (NpcDialog.Current != null && NpcDialog.Current.Npc == this) near = true;
            _lookW = Mathf.MoveTowards(_lookW, near ? 1f : 0f, Time.deltaTime * 2f);
            Rig.HasLookTarget = _lookW > 0.05f;
            if (Rig.HasLookTarget)
            {
                var rest = Rig.Head != null ? Rig.Head.position + transform.forward * 2f : transform.position + transform.forward * 2f;
                Rig.LookTarget = Vector3.Lerp(rest, target, _lookW);
            }
        }

        public override void Interact()
        {
            if (NpcDialog.Busy) return;
            if (NpcDialog.LastClosedFrame == Time.frameCount || OverlayWindow.LastClosedFrame == Time.frameCount || ShopDialog.LastClosedFrame == Time.frameCount) return;
            NpcDialog.Open(this);
            talks++;
        }

        // ------------------------------------------------------------------ helpers for subclasses

        protected static string Pick(params string[] lines) => lines.Length == 0 ? "" : lines[Random.Range(0, lines.Length)];

        /// <summary>A random index below <paramref name="count"/> (for picking a line together with its spoken version).</summary>
        protected static int PickIndex(int count) => count <= 0 ? 0 : Random.Range(0, count);

        protected static NetAccount Account => NetAccounts.Current;

        /// <summary>Takes money from the logged-in bank account. False (with a reason) if there's no account or not enough.</summary>
        protected static bool Charge(long amount, string memo, out string why)
        {
            why = null;
            if (amount <= 0) return true;
            var acc = NetAccounts.Current;
            if (acc == null) { why = "You'll need to be signed in to your bank (open the bank app on your phone or laptop)."; return false; }
            if (!Bank.TryWithdraw(acc, amount, memo, out var err))
            {
                why = string.IsNullOrEmpty(err) ? "Card declined: not enough in the account." : err;
                return false;
            }
            NetAccounts.MarkChanged();
            DeviceSounds.Cash();
            return true;
        }

        protected static string Money(long amount) => Bank.Format(amount);

        /// <summary>Read aloud when <see cref="Charge"/> fails (its reason can come from the bank, so it's not baked).</summary>
        protected const string PaymentFailedSpoken = "Sorry, the payment didn't go through.";

        /// <summary>Said on the way out when a subclass gives no farewells of its own.</summary>
        protected const string DefaultFarewell = "Take care.";

        /// <summary>A "Never mind" reply that closes the conversation.</summary>
        protected DialogOption Leave(NpcDialog d, params string[] farewells) =>
            new DialogOption("Never mind.", () => d.SayAndClose(farewells.Length > 0 ? Pick(farewells) : DefaultFarewell, 1.1f));

        // ------------------------------------------------------------------ baked voice lines

        /// <summary>
        /// For a [VoiceScript] list: each line, as it's read aloud (the spoken version of a line with a changing part),
        /// in each voice. Tools ▸ Voices ▸ Bake Voice Lines makes the files.
        /// </summary>
        protected static IEnumerable<Voices.ScriptedLine> BakeLines(IEnumerable<Voices.VoiceProfile> voices, string where, IEnumerable<string> said)
        {
            var vs = new List<Voices.VoiceProfile>(voices);
            foreach (var s in said)
            {
                if (string.IsNullOrEmpty(s)) continue;
                foreach (var v in vs) yield return new Voices.ScriptedLine(v, s, null, where);
            }
        }

        [Voices.VoiceScript]
        static IEnumerable<Voices.ScriptedLine> VoiceLines() =>
            BakeLines(Voices.VoiceCast.CityVoices(null), "City: staff (default farewell)", new[] { DefaultFarewell });
    }

    /// <summary>First and last names for staff and passers-by.</summary>
    public static class PersonNames
    {
        static readonly string[] Male =
        {
            "Marcus", "Dante", "Ivan", "Kenji", "Rafael", "Theo", "Malik", "Victor", "Jonah", "Elias", "Hector", "Arjun", "Mateo", "Silas",
            "Rocco", "Desmond", "Luka", "Omar", "Felix", "Corbin", "Andre", "Wes", "Nico", "Booker",
        };
        static readonly string[] Female =
        {
            "Nadia", "Rosa", "Mei", "Vera", "Ingrid", "Talia", "Imani", "Lucia", "Sasha", "Priya", "Noor", "Elena", "Quinn", "Hana",
            "Juno", "Marisol", "Ada", "Tess", "Yara", "Celeste", "Wren", "Dara", "Opal", "Freya",
        };
        static readonly string[] Last =
        {
            "Okafor", "Reyes", "Nakamura", "Kowalski", "Vance", "Moreau", "Haddad", "Lindqvist", "Ferreira", "Osei", "Castellano", "Brandt",
            "Petrov", "Sato", "Mbeki", "Delgado", "Novak", "Hollis", "Aziz", "Quill", "Marsh", "Valdez", "Kaur", "Thorne", "Ibarra", "Wolfe",
        };

        public static string First(int seed, bool female)
        {
            var a = female ? Female : Male;
            return a[Mathf.Abs(seed * 7 + 3) % a.Length];
        }

        public static string Full(int seed, bool female) => First(seed, female) + " " + Last[Mathf.Abs(seed * 13 + 5) % Last.Length];
    }
}
