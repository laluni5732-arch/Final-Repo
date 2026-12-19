using System.Collections.Generic;
using UnityEngine;
using Voices;

namespace Devices
{
    /// <summary>
    /// The contacts every hunter starts with (from the story: the HSC Collector who owns your debt, the HSC contract
    /// desk, and Dr. Kalisky who rebuilt you). Add mission contacts with <see cref="ContactsBook.Register"/>.
    /// </summary>
    public static class StoryContacts
    {
        public const string Collector = "collector";
        public const string Dispatch = "hsc-dispatch";
        public const string Kalisky = "dr-kalisky";

        /// <summary>What you owe HSC for the reconstruction (the story's $100,000,000 bill).</summary>
        public const long MedicalDebt = 100_000_000;

        internal static IEnumerable<Contact> Presets()
        {
            yield return new Contact
            {
                id = Collector,
                name = "The Collector",
                role = "HSC Debt Recovery",
                number = "HSC-0000-REC",
                accent = new Color(1f, 0.32f, 0.38f),
                voice = VoiceCast.Collector,
                startsKnown = true,
                onPlayerCall = c => CollectorCall(),
                voicemailGreeting = "You don't call me. I call you.",
            };
            yield return new Contact
            {
                id = Dispatch,
                name = "HSC Dispatch",
                role = "Bounty contract desk",
                number = "HSC-4472-BTY",
                accent = new Color(0.3f, 0.85f, 1f),
                voice = VoiceCast.HscDispatch,
                startsKnown = true,
                onPlayerCall = c => DispatchCall(),
                voicemailGreeting = "H.S.C. Dispatch. All operators are busy. Contracts can be accepted in the H.S.C. app.",
            };
            yield return new Contact
            {
                id = Kalisky,
                name = "Dr. Kalisky",
                role = "HSC Medical // your surgeon",
                number = "HSC-MED-0001",
                accent = new Color(0.5f, 1f, 0.7f),
                voice = VoiceCast.DrKalisky,
                startsKnown = true,
                onPlayerCall = c => KaliskyCall(),
                voicemailGreeting = "Dr. Kalisky's office. Patients, please keep your weekly maintenance appointment.",
            };
        }

        /// <summary>The story's own lines when you call the Collector mid-mission (null: the usual ones).</summary>
        public static System.Func<IEnumerable<CallLine>> CollectorStory;

        /// <summary>The debt line, said without the exact figure (the subtitle has it).</summary>
        const string DebtSpoken = "Your balance has barely moved. Minus pocket change. Why are you calling me?";
        /// <summary>Once a real dent is made (1% or more paid off).</summary>
        const string DebtMovingSpoken = "Your balance is moving. Not fast enough. Why are you calling me?";
        /// <summary>Debt paid in full.</summary>
        const string DebtClearedSpoken = "Your account is clear. Don't get comfortable. Maintenance isn't free.";

        static IEnumerable<CallLine> CollectorCall()
        {
            try
            {
                var story = CollectorStory?.Invoke();
                if (story != null) return story;
            }
            catch (System.Exception e) { Debug.LogException(e); }
            var lines = new List<CallLine>();
            // The live figure from the hunter's HSC debt ledger (what's left after bounties, missions, the casino...).
            var ledger = HscDebt.Ledger(NetAccounts.Current);
            long owed = ledger != null ? ledger.owed : MedicalDebt;
            string debt = "$" + owed.ToString("N0");
            if (ledger != null && ledger.IsCleared)
            {
                lines.Add(CallLine.Them("Your account is clear. Don't get comfortable. Maintenance isn't free.", DebtClearedSpoken));
                lines.Add(CallLine.Me("Understood."));
                return lines;
            }
            if (!ContactsBook.HasFlag("collector-first-call"))
            {
                lines.Add(CallLine.Them("Calling me already? Cute. You know what you owe."));
                lines.Add(CallLine.Me("A hundred million. For a life I didn't ask to keep."));
                lines.Add(CallLine.Them("For a life we gave back. Bring in bounties and the number goes down. Stop, and we shut you down."));
                return lines;
            }
            int pick = Random.Range(0, 3);
            if (pick == 0)
            {
                if (ledger != null && ledger.Progress >= 0.01f)
                    lines.Add(CallLine.Them("Your balance is down to " + debt + ". Moving, not fast enough. Why are you calling me?", DebtMovingSpoken));
                else
                    lines.Add(CallLine.Them("Your balance is still " + debt + ", minus pocket change. Why are you calling me?", DebtSpoken));
                lines.Add(CallLine.Me("Just checking you're still there."));
                lines.Add(CallLine.Them("Always. Get back to work."));
            }
            else if (pick == 1)
            {
                lines.Add(CallLine.Them("Every minute on this line is a minute you're not hunting."));
                lines.Add(CallLine.Me("I'm on it."));
            }
            else
            {
                lines.Add(CallLine.Them("H.S.C. is here for all your needs. Right now, H.S.C. needs a bounty."));
                lines.Add(CallLine.Me("Understood."));
            }
            return lines;
        }

        static IEnumerable<CallLine> DispatchCall()
        {
            var lines = new List<CallLine>();
            var mgr = Bounties.BountyManager.Instance;
            var tracked = mgr != null ? mgr.Tracked : null;
            if (tracked != null)
            {
                var st = Bounties.BountyManager.StateOf(tracked);
                var d = DispatchLines(tracked);
                lines.Add(CallLine.Them(d[0]));
                lines.Add(CallLine.Them(st == Bounties.ContractState.TargetDown ? d[1] : d[2]));
            }
            else
            {
                lines.Add(CallLine.Them("H.S.C. Dispatch. You have no active contract."));
                int lvl = Progression.PlayerProgress.Level;
                if (lvl < Districts.CityZones.Get(Districts.ZoneId.Subs).requiredLevel)
                    lines.Add(CallLine.Them(SubsLine(Districts.CityZones.Get(Districts.ZoneId.Subs).requiredLevel)));
                else
                    lines.Add(CallLine.Them("Open the H.S.C. app on your armband to accept one. Start with the Subs. The targets there won't kill you. Probably."));
            }
            return lines;
        }

        /// <summary>Dispatch on a contract: [0] which one, [1] target down, [2] still out there.</summary>
        static string[] DispatchLines(Bounties.BountyDefinition def) => new[]
        {
            "H.S.C. Dispatch. Your active contract is " + def.subjectName + ", in " + def.ZoneName + ".",
            "Target is down. Pick up the body and bring it to any police front desk to get paid.",
            "Recommended level " + def.RecommendedLevel + ". Follow your waypoint. Don't die, it's bad for business.",
        };

        static string SubsLine(int level) =>
            "Warrants start in the Subs, and the Subs don't let in hunters under level " + level + ". Take H.S.C. gigs downtown until then. Look for the amber beacons.";

        static IEnumerable<CallLine> KaliskyCall()
        {
            return new[]
            {
                CallLine.Them("Ah, my patient. How is the new body treating you?"),
                CallLine.Me("I keep remembering things. A crash. A little girl."),
                CallLine.Them("Phantom memories. Very common after reconstruction. Come in for your weekly maintenance and they'll go away."),
                CallLine.Me("And if I don't want them to go away?"),
                CallLine.Them("Everyone wants them to go away. Eventually."),
            };
        }

        /// <summary>Lines baked ahead of time (the fixed ones).</summary>
        [VoiceScript]
        static IEnumerable<ScriptedLine> Script()
        {
            var col = VoiceCast.OverArmband(VoiceCast.Collector);
            var dis = VoiceCast.OverArmband(VoiceCast.HscDispatch);
            var kal = VoiceCast.OverArmband(VoiceCast.DrKalisky);
            var me = VoiceCast.Player;
            yield return new ScriptedLine(col, "You don't call me. I call you.", null, "Contacts: Collector voicemail");
            yield return new ScriptedLine(col, "Calling me already? Cute. You know what you owe.", null, "Contacts: Collector");
            yield return new ScriptedLine(me, "A hundred million. For a life I didn't ask to keep.", null, "Contacts: Collector");
            yield return new ScriptedLine(col, "For a life we gave back. Bring in bounties and the number goes down. Stop, and we shut you down.", null, "Contacts: Collector");
            yield return new ScriptedLine(col, DebtSpoken, null, "Contacts: Collector");
            yield return new ScriptedLine(col, DebtMovingSpoken, null, "Contacts: Collector");
            yield return new ScriptedLine(col, DebtClearedSpoken, null, "Contacts: Collector");
            yield return new ScriptedLine(me, "Just checking you're still there.", null, "Contacts: Collector");
            yield return new ScriptedLine(col, "Always. Get back to work.", null, "Contacts: Collector");
            yield return new ScriptedLine(col, "Every minute on this line is a minute you're not hunting.", null, "Contacts: Collector");
            yield return new ScriptedLine(me, "I'm on it.", null, "Contacts: Collector");
            yield return new ScriptedLine(col, "H.S.C. is here for all your needs. Right now, H.S.C. needs a bounty.", null, "Contacts: Collector");
            yield return new ScriptedLine(me, "Understood.", null, "Contacts: Collector");
            yield return new ScriptedLine(dis, "H.S.C. Dispatch. All operators are busy. Contracts can be accepted in the H.S.C. app.", null, "Contacts: Dispatch");
            yield return new ScriptedLine(dis, "H.S.C. Dispatch. You have no active contract.", null, "Contacts: Dispatch");
            foreach (var def in Resources.LoadAll<Bounties.BountyDefinition>("Bounties"))
            {
                if (def == null) continue;
                foreach (var l in DispatchLines(def)) yield return new ScriptedLine(dis, l, null, "Contacts: Dispatch (" + def.subjectName + ")");
            }
            yield return new ScriptedLine(dis, SubsLine(Districts.CityZones.Get(Districts.ZoneId.Subs).requiredLevel), null, "Contacts: Dispatch");
            yield return new ScriptedLine(dis, "Open the H.S.C. app on your armband to accept one. Start with the Subs. The targets there won't kill you. Probably.", null, "Contacts: Dispatch");
            yield return new ScriptedLine(kal, "Dr. Kalisky's office. Patients, please keep your weekly maintenance appointment.", null, "Contacts: Kalisky");
            yield return new ScriptedLine(kal, "Ah, my patient. How is the new body treating you?", null, "Contacts: Kalisky");
            yield return new ScriptedLine(me, "I keep remembering things. A crash. A little girl.", null, "Contacts: Kalisky");
            yield return new ScriptedLine(kal, "Phantom memories. Very common after reconstruction. Come in for your weekly maintenance and they'll go away.", null, "Contacts: Kalisky");
            yield return new ScriptedLine(me, "And if I don't want them to go away?", null, "Contacts: Kalisky");
            yield return new ScriptedLine(kal, "Everyone wants them to go away. Eventually.", null, "Contacts: Kalisky");
        }
    }
}
