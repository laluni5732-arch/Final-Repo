using System;
using System.Collections.Generic;
using UnityEngine;

namespace Devices
{
    /// <summary>
    /// Someone in the hunter's contacts: they can text you and call you through the armband, and you can call
    /// them back from the Contacts app. Register contacts from code (see <see cref="ContactsBook"/>).
    /// </summary>
    public sealed class Contact
    {
        /// <summary>Stable key (saved): "collector", "hsc-dispatch", "my-mission-giver"...</summary>
        public string id;
        public string name;
        /// <summary>One line under the name: "HSC Debt Recovery".</summary>
        public string role = "";
        /// <summary>Shown on the contact card and when they call.</summary>
        public string number = "";
        public Color accent = new Color(0.35f, 0.85f, 1f);
        /// <summary>Their voice on calls (heard through the armband). Null = a plain voice.</summary>
        public Voices.VoiceProfile voice;
        /// <summary>Optional picture (otherwise their initials).</summary>
        public Sprite portrait;
        /// <summary>In the list from the start of a new game. Others appear when <see cref="ContactsBook.Reveal"/>ed.</summary>
        public bool startsKnown;
        /// <summary>Can't be called back (automated lines, burners). Their messages still arrive.</summary>
        public bool noCalls;
        /// <summary>
        /// You pressed CALL in the Contacts app: return what's said (null or empty = nobody picks up, and you get
        /// <see cref="voicemailGreeting"/>). Use it to hand out missions or answer questions.
        /// </summary>
        public Func<Contact, IEnumerable<CallLine>> onPlayerCall;
        /// <summary>Said when they don't pick up.</summary>
        public string voicemailGreeting = "";

        public string Initials
        {
            get
            {
                var parts = (name ?? "?").Replace("The ", "").Split(new[] { ' ', '-', '.' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) return "?";
                if (parts.Length == 1) return parts[0].Substring(0, Mathf.Min(2, parts[0].Length)).ToUpperInvariant();
                return (parts[0].Substring(0, 1) + parts[parts.Length - 1].Substring(0, 1)).ToUpperInvariant();
            }
        }

        public Voices.VoiceProfile CallVoice => Voices.VoiceCast.OverArmband(voice ?? Voices.VoiceCast.HscDispatch);
    }

    /// <summary>One line of a phone call: said by the contact, or by you.</summary>
    public struct CallLine
    {
        public bool player;
        public string text;
        /// <summary>Read aloud instead of the text (null = the text).</summary>
        public string spoken;

        public static CallLine Them(string text, string spoken = null) => new CallLine { player = false, text = text, spoken = spoken };
        public static CallLine Me(string text, string spoken = null) => new CallLine { player = true, text = text, spoken = spoken };
    }

    [Serializable]
    public class ContactMessage
    {
        public string contact;
        public bool fromPlayer;
        public string text;
        /// <summary>Play time (seconds) when it arrived.</summary>
        public float at;
        public bool read;
        /// <summary>A missed call's message (the call, as text).</summary>
        public bool voicemail;
    }

    [Serializable]
    public class ContactsSaveData
    {
        /// <summary>0 = a save from before contacts existed (JsonUtility fills a missing section with an empty one).</summary>
        public int version;
        public List<string> known = new List<string>();
        public List<ContactMessage> messages = new List<ContactMessage>();
        /// <summary>Free-form story flags (missions use them to remember what's been said).</summary>
        public List<string> flags = new List<string>();
    }

    /// <summary>
    /// The hunter's contacts, texts and calls (Contacts app on the armband / laptop).
    /// <code>
    /// // Once, e.g. from a [RuntimeInitializeOnLoadMethod] or your mission's setup:
    /// ContactsBook.Register(new Contact { id = "rosa", name = "Rosa Vega", role = "Bar owner", voice = VoiceCast.Staff("Rosa Vega", true, StaffRole.Generic) });
    /// ContactsBook.Reveal("rosa");                                  // shows up in the app ("NEW CONTACT")
    /// ContactsBook.Message("rosa", "Meet me at the Rusty Anchor."); // a text (toast + unread badge)
    /// ContactsBook.Call("rosa", new[] { CallLine.Them("You there?"), CallLine.Me("Talk.") }, result => { ... });
    /// </code>
    /// A call rings for a while (press the Armband key, B, to answer); if you miss it, it turns into a voicemail
    /// message. Known contacts, messages and flags are saved with the game.
    /// </summary>
    public static class ContactsBook
    {
        static readonly Dictionary<string, Contact> ById = new Dictionary<string, Contact>(StringComparer.OrdinalIgnoreCase);
        static readonly List<Contact> Order = new List<Contact>();
        static readonly HashSet<string> KnownIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static readonly List<ContactMessage> Messages = new List<ContactMessage>();
        static readonly HashSet<string> Flags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static bool _loaded;

        /// <summary>Anything changed (contacts, messages, read state).</summary>
        public static event Action Changed;
        /// <summary>A text arrived (not raised for your own replies).</summary>
        public static event Action<Contact, ContactMessage> MessageReceived;
        /// <summary>A contact was added to the list.</summary>
        public static event Action<Contact> Revealed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ById.Clear();
            Order.Clear();
            KnownIds.Clear();
            Messages.Clear();
            Flags.Clear();
            _loaded = false;
            Changed = null;
            MessageReceived = null;
            Revealed = null;
        }

        static float Now => MainMenuClock != null ? MainMenuClock() : Time.realtimeSinceStartup;
        /// <summary>Set by the game flow: play time in seconds (stamps messages).</summary>
        public static Func<float> MainMenuClock;

        // ------------------------------------------------------------------ contacts

        /// <summary>Adds (or replaces) a contact. Registering doesn't put them in the list: see <see cref="Contact.startsKnown"/> / <see cref="Reveal"/>.</summary>
        public static Contact Register(Contact c)
        {
            if (c == null || string.IsNullOrEmpty(c.id)) return null;
            EnsurePresets();
            if (ById.TryGetValue(c.id, out var old)) Order.Remove(old);
            ById[c.id] = c;
            Order.Add(c);
            if (c.startsKnown && !_loaded) KnownIds.Add(c.id);
            Raise();
            return c;
        }

        public static Contact Get(string id)
        {
            EnsurePresets();
            return id != null && ById.TryGetValue(id, out var c) ? c : null;
        }

        /// <summary>Every registered contact.</summary>
        public static IReadOnlyList<Contact> All { get { EnsurePresets(); return Order; } }

        public static bool IsKnown(string id) => id != null && KnownIds.Contains(id);

        /// <summary>Contacts in the list, most recent conversation first.</summary>
        public static List<Contact> Known()
        {
            EnsurePresets();
            var list = new List<Contact>();
            foreach (var c in Order) if (KnownIds.Contains(c.id)) list.Add(c);
            list.Sort((a, b) =>
            {
                var la = Last(a.id);
                var lb = Last(b.id);
                float ta = la != null ? la.at : -1f, tb = lb != null ? lb.at : -1f;
                int byTime = tb.CompareTo(ta);
                return byTime != 0 ? byTime : Order.IndexOf(a).CompareTo(Order.IndexOf(b));
            });
            return list;
        }

        /// <summary>Puts a contact in the list (a "NEW CONTACT" toast unless <paramref name="quiet"/>).</summary>
        public static void Reveal(string id, bool quiet = false)
        {
            var c = Get(id);
            if (c == null || !KnownIds.Add(c.id)) return;
            if (!quiet) GameHUD.HUDMessages.Show("NEW CONTACT  //  " + c.name.ToUpperInvariant(), c.accent);
            try { Revealed?.Invoke(c); }
            catch (Exception e) { Debug.LogException(e); }
            Raise();
        }

        public static void Forget(string id)
        {
            if (id != null && KnownIds.Remove(id)) Raise();
        }

        // ------------------------------------------------------------------ messages

        /// <summary>A text from a contact (reveals them if needed). Toast + armband ping unless <paramref name="quiet"/>.</summary>
        public static ContactMessage Message(string id, string text, bool quiet = false)
        {
            var c = Get(id);
            if (c == null || string.IsNullOrEmpty(text)) return null;
            if (!KnownIds.Contains(c.id)) Reveal(c.id, true);
            var m = new ContactMessage { contact = c.id, text = text, at = Now };
            Messages.Add(m);
            if (!quiet)
            {
                GameHUD.HUDMessages.Show("MESSAGE  //  " + c.name.ToUpperInvariant() + ":  " + Short(text, 60), c.accent);
                PhoneCall.Ping();
            }
            try { MessageReceived?.Invoke(c, m); }
            catch (Exception e) { Debug.LogException(e); }
            Raise();
            return m;
        }

        /// <summary>Records something you sent (replies offered by missions).</summary>
        public static ContactMessage Reply(string id, string text)
        {
            var c = Get(id);
            if (c == null || string.IsNullOrEmpty(text)) return null;
            var m = new ContactMessage { contact = c.id, text = text, fromPlayer = true, at = Now, read = true };
            Messages.Add(m);
            Raise();
            return m;
        }

        internal static void Voicemail(Contact c, IEnumerable<CallLine> lines)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var l in lines)
            {
                if (l.player || string.IsNullOrEmpty(l.text)) continue;
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(l.text);
            }
            if (sb.Length == 0) return;
            if (!KnownIds.Contains(c.id)) Reveal(c.id, true);
            Messages.Add(new ContactMessage { contact = c.id, text = sb.ToString(), at = Now, voicemail = true });
            GameHUD.HUDMessages.Show("MISSED CALL  //  " + c.name.ToUpperInvariant() + "  (voicemail in Contacts)", c.accent);
            Raise();
        }

        /// <summary>The conversation with a contact, oldest first.</summary>
        public static List<ContactMessage> Thread(string id)
        {
            var list = new List<ContactMessage>();
            foreach (var m in Messages) if (string.Equals(m.contact, id, StringComparison.OrdinalIgnoreCase)) list.Add(m);
            return list;
        }

        public static ContactMessage Last(string id)
        {
            for (int i = Messages.Count - 1; i >= 0; i--)
                if (string.Equals(Messages[i].contact, id, StringComparison.OrdinalIgnoreCase)) return Messages[i];
            return null;
        }

        public static int Unread(string id)
        {
            int n = 0;
            foreach (var m in Messages) if (!m.read && !m.fromPlayer && string.Equals(m.contact, id, StringComparison.OrdinalIgnoreCase)) n++;
            return n;
        }

        public static int UnreadTotal
        {
            get
            {
                int n = 0;
                foreach (var m in Messages) if (!m.read && !m.fromPlayer) n++;
                return n;
            }
        }

        public static void MarkRead(string id)
        {
            bool any = false;
            foreach (var m in Messages)
                if (!m.read && string.Equals(m.contact, id, StringComparison.OrdinalIgnoreCase)) { m.read = true; any = true; }
            if (any) Raise();
        }

        // ------------------------------------------------------------------ calls

        /// <summary>
        /// Rings the hunter's armband. Answer with the Armband key (B); <paramref name="done"/> says how it went.
        /// A missed call leaves the contact's lines as a voicemail message (unless <paramref name="voicemail"/> is off).
        /// </summary>
        public static bool Call(string id, IEnumerable<CallLine> lines, Action<CallResult> done = null, float ringSeconds = 16f, bool voicemail = true)
        {
            var c = Get(id);
            if (c == null) return false;
            return PhoneCall.Incoming(c, lines, done, ringSeconds, voicemail);
        }

        // ------------------------------------------------------------------ flags

        public static bool HasFlag(string flag) => !string.IsNullOrEmpty(flag) && Flags.Contains(flag);

        public static void SetFlag(string flag, bool on = true)
        {
            if (string.IsNullOrEmpty(flag)) return;
            if (on ? Flags.Add(flag) : Flags.Remove(flag)) Raise();
        }

        // ------------------------------------------------------------------ save

        public static ContactsSaveData Capture()
        {
            var d = new ContactsSaveData { version = 1 };
            d.known.AddRange(KnownIds);
            foreach (var m in Messages)
                d.messages.Add(new ContactMessage { contact = m.contact, fromPlayer = m.fromPlayer, text = m.text, at = m.at, read = m.read, voicemail = m.voicemail });
            d.flags.AddRange(Flags);
            return d;
        }

        /// <summary>Restores from a save (null = a new game: only the starting contacts, no messages).</summary>
        public static void Load(ContactsSaveData d)
        {
            EnsurePresets();
            KnownIds.Clear();
            Messages.Clear();
            Flags.Clear();
            if (d == null || d.version == 0)
            {
                foreach (var c in Order) if (c.startsKnown) KnownIds.Add(c.id);
            }
            else
            {
                if (d.known != null) foreach (var k in d.known) if (!string.IsNullOrEmpty(k)) KnownIds.Add(k);
                if (d.messages != null) foreach (var m in d.messages) if (m != null && !string.IsNullOrEmpty(m.contact)) Messages.Add(m);
                if (d.flags != null) foreach (var f in d.flags) if (!string.IsNullOrEmpty(f)) Flags.Add(f);
            }
            _loaded = true;
            Raise();
        }

        // ------------------------------------------------------------------ helpers

        static void Raise()
        {
            try { Changed?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
        }

        public static string Short(string s, int max) => string.IsNullOrEmpty(s) || s.Length <= max ? s : s.Substring(0, max - 3) + "...";

        static bool _presets;

        static void EnsurePresets()
        {
            if (_presets) return;
            _presets = true;
            foreach (var c in StoryContacts.Presets())
            {
                ById[c.id] = c;
                Order.Add(c);
                if (c.startsKnown) KnownIds.Add(c.id);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPresets() => _presets = false;
    }
}
