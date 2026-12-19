using System.Collections.Generic;
using System.Text;
using Bounties;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Districts
{
    /// <summary>
    /// HSC headquarters: the tallest tower downtown (Human Systems Check, "Here for all your needs"). The city
    /// generator builds the tower and its ground-floor lobby; this puts the people and screens in it: the contracts
    /// clerk at the front desk (talk to take contracts, ask about HSC and your debt), a live contracts board, the
    /// slogan banner, and the map marker. <see cref="Exists"/> / <see cref="Entrance"/> are for the story and tutorial.
    /// </summary>
    public static class HscHeadquarters
    {
        public static readonly Color Cyan = new Color(0.25f, 0.85f, 1f);
        public const string Slogan = "HSC  //  HERE FOR ALL YOUR NEEDS";
        /// <summary>The contracts clerk's seed: always the same person, so only their voice needs baking.</summary>
        public const int ClerkSeed = 9041;
        public const Outfit ClerkOutfit = Outfit.Suit;

        public static bool Exists { get; private set; }
        /// <summary>Street side of the lobby doors (on the sidewalk).</summary>
        public static Vector3 Entrance { get; private set; }
        public static Vector3 LobbyCenter { get; private set; }
        /// <summary>The tower's footprint centre (ground).</summary>
        public static Vector3 Position { get; private set; }
        /// <summary>Height of the tower's top (for cutscene cameras).</summary>
        public static float Top { get; private set; }
        /// <summary>The way out of the lobby (outward normal of the entrance face).</summary>
        public static Vector3 Outward { get; private set; }
        public static HscClerk Clerk { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Exists = false;
            Clerk = null;
        }

        /// <summary>Called by the city generator once the tower's lobby is built (all positions on the lobby floor).</summary>
        public static void Furnish(Transform parent, Vector3 towerBase, float top, Vector3 door, Vector3 outward, Vector3 right,
                                   float lobbyWidth, float lobbyDepth, float lobbyHeight, Vector3 clerkSpot, Vector3 backWall, Vector3 sideWall)
        {
            Exists = true;
            Position = towerBase;
            Top = top;
            Outward = outward;
            Entrance = door + outward * 2.2f;
            LobbyCenter = door - outward * (lobbyDepth * 0.5f);

            var root = new GameObject("HSC Headquarters").transform;
            root.SetParent(parent, true);
            root.position = door;

            // The contracts clerk behind the desk, facing the doors.
            Clerk = StaffNpc.Spawn<HscClerk>(root, clerkSpot, outward, ClerkOutfit, ClerkSeed, "Contracts Desk", "HSC Headquarters", Cyan, "hsc-hq");

            // Map / minimap marker at the doors.
            var mk = new GameObject("HSC Marker");
            mk.transform.SetParent(root, false);
            mk.transform.position = door + outward;
            var m = MinimapMarker.Add(mk, MinimapIcon.Diamond, Cyan, "H", "HSC Headquarters", false, 24f, 5);
            m.category = MapCategory.Hsc;

            // Outside: the name and slogan over the doors.
            Banner(root, door + Vector3.up * (lobbyHeight + 2f) + outward * 0.3f, outward, Mathf.Min(lobbyWidth + 2f, 30f), 2.6f,
                   "HSC", "HERE FOR ALL YOUR NEEDS");
            // Inside: the division name under the letters on the back wall, and the contracts board on the side wall.
            Banner(root, backWall + Vector3.up * 3.3f, outward, Mathf.Min(9f, lobbyWidth * 0.45f), 1.3f,
                   "HUMAN SYSTEMS CHECK", "HEADQUARTERS  //  BOUNTY DIVISION");
            var board = Banner(root, sideWall + Vector3.up * 3.2f, -right, Mathf.Clamp(lobbyDepth - 6f, 5f, 10f), 4.2f, "OPEN CONTRACTS", "");
            board.AddComponent<HscBoardScreen>();
        }

        /// <summary>A lit world-space panel: big title and a tracked line under it.</summary>
        public static GameObject Banner(Transform parent, Vector3 center, Vector3 outward, float width, float height, string title, string line)
        {
            outward.y = 0f;
            outward.Normalize();
            var go = new GameObject("Banner (" + title + ")", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center + outward * 0.08f, Quaternion.LookRotation(-outward, Vector3.up));
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(width * 100f, height * 100f);
            rt.localScale = Vector3.one * 0.01f;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            DeviceUI.Img(rt, new Color(0.01f, 0.02f, 0.035f, 0.97f), null, "Back").rectTransform.FillParent();
            DeviceUI.Img(rt, Cyan, DeviceUI.Border2, "Frame").rectTransform.FillParent();
            float titleH = string.IsNullOrEmpty(line) ? height * 100f - 20f : height * 100f * 0.62f;
            var t = DeviceUI.Text(rt, title, DeviceFonts.Heavy, Mathf.RoundToInt(titleH * 0.8f), Color.Lerp(Cyan, Color.white, 0.6f), TextAnchor.MiddleCenter, false, "Title");
            if (title == "OPEN CONTRACTS") { t.alignment = TextAnchor.UpperCenter; t.fontSize = 44; t.rectTransform.FillParent(16f, 10f, 16f, 0f); }
            else t.rectTransform.FillParent(12f, 6f, 12f, height * 100f - titleH);
            t.resizeTextForBestFit = title != "OPEN CONTRACTS";
            t.resizeTextMinSize = 12;
            t.resizeTextMaxSize = Mathf.RoundToInt(titleH * 0.8f);
            DeviceUI.AddGlow(t, Cyan, 1f);
            if (!string.IsNullOrEmpty(line))
            {
                var sub = DeviceUI.Text(rt, DeviceUI.Track(line), DeviceFonts.Display, Mathf.RoundToInt(height * 100f * 0.2f), Cyan, TextAnchor.MiddleCenter, false, "Line");
                sub.rectTransform.FillParent(10f, titleH, 10f, 6f);
                sub.resizeTextForBestFit = true;
                sub.resizeTextMinSize = 8;
                sub.resizeTextMaxSize = Mathf.RoundToInt(height * 100f * 0.2f);
            }
            var l = new GameObject("Banner Light").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.position = center + outward * 1.2f;
            l.type = LightType.Point;
            l.color = Cyan;
            l.intensity = 2.2f;
            l.range = Mathf.Max(5f, width * 0.6f);
            l.shadows = LightShadows.None;
            return go;
        }
    }

    /// <summary>The contracts board in the HSC lobby: every warrant with its level and how the fight looks for you.</summary>
    public class HscBoardScreen : MonoBehaviour
    {
        Text _list;
        float _next;
        readonly StringBuilder _sb = new StringBuilder();

        void Start()
        {
            var rt = (RectTransform)transform;
            _list = DeviceUI.Text(rt, "", DeviceFonts.BodyBold, 24, Color.white, TextAnchor.UpperLeft, true, "List");
            _list.rectTransform.FillParent(26f, 66f, 26f, 14f);
            _list.lineSpacing = 1.05f;
        }

        void Update()
        {
            if (Time.unscaledTime < _next || _list == null) return;
            _next = Time.unscaledTime + 3f;
            _sb.Clear();
            int lvl = BossLevel.LocalLevel;
            int n = 0;
            foreach (var def in BountyManager.Catalog)
            {
                if (def == null) continue;
                var r = BossLevel.Rate(def, lvl);
                string col = ColorUtility.ToHtmlStringRGB(BossLevel.ColorOf(r));
                var st = BountyManager.StateOf(def);
                string state = st == ContractState.Active ? "  <color=#53e39b>ACTIVE</color>" : st == ContractState.TargetDown ? "  <color=#53e39b>DOWN</color>" : "";
                _sb.Append("<color=#").Append(col).Append(">LV ").Append(BossLevel.Of(def)).Append("</color>  ")
                   .Append(def.subjectName).Append("  <color=#7fb7c9>").Append(def.ZoneName.ToUpperInvariant()).Append("  ")
                   .Append(Bank.Format(def.reward)).Append("</color>").Append(state).Append('\n');
                if (++n >= 9) break;
            }
            if (n == 0) _sb.Append("No open warrants.");
            _list.text = _sb.ToString();
        }
    }

    /// <summary>The clerk at the HSC front desk: contracts, what HSC is, and your debt.</summary>
    public class HscClerk : StaffNpc
    {
        protected override Voices.StaffRole VoiceRole => Voices.StaffRole.Corporate;

        static readonly string[] BusyGreetings =
        {
            "Welcome back to H.S.C. Your contract is still open. Our clients are patient. We are not.",
            "H.S.C. Headquarters. You already have a contract, hunter. Finish it and the board refreshes.",
        };
        static readonly string[] Greetings =
        {
            "Welcome to Human Systems Check. Here for all your needs. How can H.S.C. serve you today?",
            "H.S.C. Bounty Division. The board is open. Pick a warrant and we'll locate the subject for you.",
            "Good evening. Every contract you close takes a little off your balance. Shall we begin?",
        };
        const string NoTargetLine = "Nothing on the board you're cleared for yet. Level up in the Subs.";
        // Read aloud for the advice that names a subject, a zone and levels (the text keeps them).
        const string TargetSpoken = "At your level? I have just the subject for you. Anyone can take any warrant in their district, but above your level your weapons barely scratch them, and they hit hard.";
        static readonly string[] AboutHsc =
        {
            "Human Systems Check. Biotechnology, human augmentation, and since the wars, public safety. We rebuilt half this city's citizens. Including you.",
            "We were here before the wars and we'll be here after the next one. Synths, cyborgs, reconstructions: if it's human, or was, H.S.C. checks it.",
        };
        // The debt lines without the figures (the text and the tracker show them).
        const string DebtSpoken = "Here's your reconstruction account. Every bounty and every mission you complete comes off it. You can pay toward it here too.";
        const string DebtClearedSpoken = "Your reconstruction account is paid in full. H.S.C. thanks you for your service. Try not to need us again.";
        static readonly string[] Farewells = { "H.S.C. thanks you for your service.", "Here for all your needs.", "Don't keep the Collector waiting." };

        public override string Greeting()
        {
            if (BountyManager.ActiveContractCount > 0) return Pick(BusyGreetings);
            return Pick(Greetings);
        }

        public override List<DialogOption> Options(NpcDialog d)
        {
            var list = new List<DialogOption>
            {
                new DialogOption("Show me the open contracts", () =>
                {
                    d.Close();
                    Armband.Open("HSC");
                }),
                new DialogOption("Which target is right for me?", () =>
                {
                    int lvl = BossLevel.LocalLevel;
                    BountyDefinition best = null;
                    foreach (var def in BountyManager.Catalog)
                    {
                        if (def == null || CityZones.LocalLevel < def.RequiredLevel) continue;
                        if (best == null || Mathf.Abs(BossLevel.Gap(def, lvl)) < Mathf.Abs(BossLevel.Gap(best, lvl))) best = def;
                    }
                    if (best == null) d.Say(NoTargetLine);
                    else d.Say($"At level {lvl}? {best.subjectName}, in {best.ZoneName}. Recommended level {BossLevel.Of(best)}. Anyone can take any warrant in their district, but above your level your weapons barely scratch them, and they hit hard.",
                               TargetSpoken);
                }),
                new DialogOption("What is HSC?", () => d.Say(Pick(AboutHsc))),
                Leave(d, Farewells),
            };
            // The debt tracker: how much is left and how much you've paid off (second, right under the contracts).
            list.Insert(1, new DialogOption("How much of my debt have I paid off?", () => ShowDebt(d)));
            return list;
        }

        /// <summary>Reads the debt out (live figures in the text) and opens the tracker; the line keeps playing.</summary>
        static void ShowDebt(NpcDialog d)
        {
            var acc = NetAccounts.EnsureSignedIn();
            var l = HscDebt.Ledger(acc);
            if (l == null) { d.Say(DebtSpoken); return; }
            if (l.IsCleared) d.Say(DebtClearedSpoken);
            else d.Say($"Your reconstruction account shows {Bank.Format(l.owed)} outstanding. You've paid off {Bank.Format(l.PaidTotal)} so far, {HscDebt.Percent(l.Progress)}. Every bounty and every mission you complete comes off it.",
                       DebtSpoken);
            HscDebtWindow.Show();
        }

        [Voices.VoiceScript]
        static IEnumerable<Voices.ScriptedLine> VoiceLines()
        {
            // Same body and name as HscHeadquarters.Furnish spawns, so just that one voice.
            bool female = HumanFactory.Staff(HscHeadquarters.ClerkOutfit, HscHeadquarters.ClerkSeed).build == HumanBuild.Female;
            var voice = Voices.VoiceCast.Staff(NameFor(HscHeadquarters.ClerkOutfit, HscHeadquarters.ClerkSeed, female), female, Voices.StaffRole.Corporate);
            var said = new List<string>(BusyGreetings);
            said.AddRange(Greetings);
            said.AddRange(new[] { NoTargetLine, TargetSpoken });
            said.AddRange(AboutHsc);
            said.Add(DebtSpoken);
            said.Add(DebtClearedSpoken);
            said.AddRange(Farewells);
            return BakeLines(new[] { voice }, "City: HSC contracts clerk", said);
        }
    }
}
