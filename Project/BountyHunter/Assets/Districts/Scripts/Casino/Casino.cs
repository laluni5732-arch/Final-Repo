using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Districts
{
    public enum CasinoGame { Slots, Roulette, Blackjack }

    /// <summary>A roulette croupier or blackjack dealer: talk to them and "Deal me in" opens the table.</summary>
    public class CasinoCroupier : StaffNpc
    {
        protected override Voices.StaffRole VoiceRole => Voices.StaffRole.Casino;

        public CasinoGame game = CasinoGame.Roulette;

        public override string Prompt => (game == CasinoGame.Blackjack ? "Play blackjack with " : "Play roulette with ") + personName;

        static readonly string[] BlackjackGreetings = { "Blackjack. Dealer stands on all seventeens, blackjack pays three to two.", "Have a seat. Cards don't bite. Usually.", "Place your bet, hunter." };
        static readonly string[] RouletteGreetings = { "Faites vos jeux. Red, black, or feeling lucky on a number?", "The wheel's warm tonight.", "Single zero, European wheel. Best odds on the strip." };
        const string BlackjackRules = "Get closer to 21 than me without going over. Face cards are ten, aces one or eleven. Double down on your first two cards. Blackjack pays 3 to 2; a push gives your bet back.";
        const string RouletteRules = "Pick a bet: red or black, odd or even, high or low pay even money. A dozen pays 2 to 1. A single number pays 35 to 1. Zero is green, and the house's.";
        /// <summary>Why the tables (and the host's slots) won't take you (shared with <see cref="CasinoHost"/>).</summary>
        internal const string NoBankReason = "Sign in to your bank first (phone or laptop).";
        static readonly string[] Farewells = { "Good luck.", "The table will be here.", "Come back when you're feeling lucky." };

        public override string Greeting() => game == CasinoGame.Blackjack ? Pick(BlackjackGreetings) : Pick(RouletteGreetings);

        public override List<DialogOption> Options(NpcDialog d)
        {
            var list = new List<DialogOption>
            {
                new DialogOption("Deal me in.", () =>
                {
                    d.Close();
                    CasinoWindow.Show(game, place, accent);
                }, NetAccounts.Current == null ? NoBankReason : null),
                new DialogOption("How does it work?", () => d.Say(game == CasinoGame.Blackjack ? BlackjackRules : RouletteRules)),
                Leave(d, Farewells),
            };
            return list;
        }

        [Voices.VoiceScript]
        static IEnumerable<Voices.ScriptedLine> VoiceLines()
        {
            var said = new List<string>();
            said.AddRange(BlackjackGreetings);
            said.AddRange(RouletteGreetings);
            said.Add(BlackjackRules);
            said.Add(RouletteRules);
            said.Add(NoBankReason);
            said.AddRange(Farewells);
            return BakeLines(Voices.VoiceCast.CityVoices(null), "City: casino croupier", said);
        }
    }

    /// <summary>
    /// The casino host at the cashier's desk: sells chips (your money or your HSC tab), cashes them out (to your bank
    /// or to HSC against your debt), and explains the games.
    /// </summary>
    public class CasinoHost : StaffNpc
    {
        protected override Voices.StaffRole VoiceRole => Voices.StaffRole.Casino;

        static readonly string[] Greetings =
        {
            "Welcome to the Golden Wyrm. Slots on the walls, roulette and blackjack on the floor. Chips right here at the desk.",
            "Big night? The house is generous. Within reason.",
            "Hunters with Rich-district clearance are always welcome here.",
        };
        const string GamesLine = "Slot machines along both walls: just walk up and pull. Roulette on the left with the croupier, blackjack on the right with the dealer.";
        // The bank's name and the bet limits are constants, so these lines never change and can be baked as they are.
        static readonly string ChipsLine = $"Chips are a dollar each. Pay from your {Bank.BankName} account, or put them on your H.S.C. tab and your debt goes up. Cash out right here: to your bank, or straight to H.S.C.";
        static readonly string LimitsLine = $"Tables take {Bank.Format(CasinoWindow.MinBet)} to {Bank.Format(CasinoWindow.MaxBet)} a hand. Slots the same.";
        // Cashing out: the text has the amounts, these are what's said out loud (baked).
        const string CashOutAsk = "Cashing out? Where should the money go, your bank or H.S.C.?";
        const string NoChipsLine = "You don't have any chips, hunter. Buy some first.";
        const string ToBankLine = "Done. It's in your bank. Pleasure doing business.";
        const string ToDebtLine = "Sent to H.S.C. against your debt. They'll be thrilled.";
        const string TabRuleLine = "Chips from your H.S.C. tab go back to H.S.C. first. House rules.";
        const string AnythingElse = "Anything else tonight?";
        const string DebtClearLine = "Your H.S.C. debt is already clear. Lucky you.";
        static readonly string[] Farewells = { "Enjoy your evening.", "The house thanks you.", "Come back soon." };

        public override string Greeting() => Pick(Greetings);

        public override List<DialogOption> Options(NpcDialog d)
        {
            var acc = NetAccounts.Current;
            long chips = CasinoChips.Chips(acc);
            return new List<DialogOption>
            {
                new DialogOption(chips > 0 ? "Cash out my chips (" + Bank.Format(chips) + ")" : "Cash out my chips", () => CashOut(d),
                    acc == null ? CasinoCroupier.NoBankReason : chips <= 0 ? NoChipsLine : null),
                new DialogOption("Buy chips", () => { d.Close(); CasinoWindow.Show(CasinoGame.Slots, place, accent, true); },
                    acc == null ? CasinoCroupier.NoBankReason : null),
                new DialogOption("Play the slots", () => { d.Close(); CasinoWindow.Show(CasinoGame.Slots, place, accent); },
                    acc == null ? CasinoCroupier.NoBankReason : null),
                new DialogOption("How do chips work?", () => d.Say(ChipsLine)),
                new DialogOption("What can I play?", () => d.Say(GamesLine + " " + LimitsLine, GamesLine)),
                Leave(d, Farewells),
            };
        }

        /// <summary>"Where should the money go?": the bank, HSC, or tab chips to HSC and the rest to the bank.</summary>
        void CashOut(NpcDialog d)
        {
            var acc = NetAccounts.Current;
            long chips = CasinoChips.Chips(acc), tab = CasinoChips.TabHeld(acc), bankable = CasinoChips.Bankable(acc);
            if (acc == null || chips <= 0) { d.Say(NoChipsLine); d.SetOptions(Options(d)); return; }
            long owed = HscDebt.Owed(acc);
            string text = "You hold " + Money(chips) + " in chips." +
                          (tab > 0 ? " " + Money(tab) + " of it came from your H.S.C. tab and goes back to H.S.C. first." : "") +
                          " Where should the money go, your bank or H.S.C.? (debt " + Money(owed) + ")";
            d.Say(text, CashOutAsk);
            var opts = new List<DialogOption>
            {
                new DialogOption("All I can to my bank (" + Money(bankable) + ")", () =>
                {
                    if (!CasinoChips.CashToBank(acc, bankable, place, out var err)) { DeviceSounds.Deny(); d.Say(err, err.Contains("tab") ? TabRuleLine : NoChipsLine); return; }
                    DeviceSounds.Cash();
                    long left = CasinoChips.Chips(acc);
                    d.Say(Money(bankable) + " is in your " + Bank.BankName + " account." + (left > 0 ? " You still hold " + Money(left) + " in tab chips for H.S.C." : " Pleasure doing business."), ToBankLine);
                    d.SetOptions(Options(d));
                }, bankable <= 0 ? TabRuleLine : null),
                new DialogOption("All of it to my HSC debt (" + Money(System.Math.Min(chips, owed)) + ")", () =>
                {
                    if (!CasinoChips.CashToDebt(acc, chips, place, out var err, out long paid)) { DeviceSounds.Deny(); d.Say(err); return; }
                    DeviceSounds.Cash();
                    d.Say(Money(paid) + " sent to H.S.C. against your debt. " + Money(HscDebt.Owed(acc)) + " left. They'll be thrilled.", ToDebtLine);
                    d.SetOptions(Options(d));
                }, owed <= 0 ? DebtClearLine : null),
            };
            if (tab > 0 && bankable > 0)
                opts.Add(new DialogOption("Tab chips to HSC, the rest to my bank", () =>
                {
                    if (!CasinoChips.CashToDebt(acc, tab, place, out var err, out long paid)) { DeviceSounds.Deny(); d.Say(err); return; }
                    long rest = CasinoChips.Bankable(acc);
                    if (rest > 0) CasinoChips.CashToBank(acc, rest, place, out _);
                    DeviceSounds.Cash();
                    d.Say(Money(paid) + " back to H.S.C., " + Money(rest) + " to your bank. Pleasure doing business.", ToBankLine);
                    d.SetOptions(Options(d));
                }));
            opts.Add(new DialogOption("Never mind", () => { d.Say(AnythingElse); d.SetOptions(Options(d)); }));
            d.SetOptions(opts);
        }

        [Voices.VoiceScript]
        static IEnumerable<Voices.ScriptedLine> VoiceLines()
        {
            var said = new List<string>(Greetings) { GamesLine, ChipsLine, CasinoCroupier.NoBankReason, CashOutAsk, NoChipsLine, ToBankLine, ToDebtLine, TabRuleLine, AnythingElse, DebtClearLine };
            said.AddRange(Farewells);
            return BakeLines(Voices.VoiceCast.CityVoices(null), "City: casino host", said);
        }
    }

    /// <summary>A slot machine (the cabinet is part of the casino's mesh): walk up and press Interact to play.</summary>
    public class SlotMachine : CityInteractable
    {
        public string facilityId;
        Text _screen;
        float _next;
        static readonly string[] Idle = { "7  7  7", "BAR BAR BAR", "JACKPOT", "PLAY ME", "$  $  $" };
        static readonly Color Gold = new Color(1f, 0.8f, 0.3f);

        public static SlotMachine Create(Transform parent, Vector3 face, Quaternion facing, string facilityId)
        {
            var go = new GameObject("Slot Machine");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(face, facing);
            var bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.center = new Vector3(0f, 0.95f, 0.05f);
            bc.size = new Vector3(0.85f, 1.7f, 0.25f);
            var s = go.AddComponent<SlotMachine>();
            s.facilityId = facilityId;

            var lgo = new GameObject("Screen", typeof(RectTransform));
            lgo.transform.SetParent(go.transform, false);
            lgo.transform.localPosition = new Vector3(0f, 1.15f, 0.025f);
            lgo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var rt = (RectTransform)lgo.transform;
            rt.sizeDelta = new Vector2(560f, 300f);
            rt.localScale = Vector3.one * 0.001f;
            var canvas = lgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            lgo.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
            s._screen = DeviceUI.Text(rt, Idle[Mathf.Abs(face.GetHashCode()) % Idle.Length], DeviceFonts.Heavy, 64, Gold, TextAnchor.MiddleCenter, false, "Text");
            s._screen.rectTransform.FillParent();
            s._next = Random.Range(1f, 4f);
            return s;
        }

        public override string Prompt => $"Play slots ({Bank.Format(CasinoWindow.MinBet)}+)";

        void Update()
        {
            if (_screen == null || Time.time < _next) return;
            _next = Time.time + Random.Range(2.5f, 6f);
            _screen.text = Idle[Random.Range(0, Idle.Length)];
            _screen.color = Color.HSVToRGB(Random.Range(0f, 1f), 0.55f, 1f);
        }

        public override void Interact()
        {
            if (OverlayWindow.IsOpen || NpcDialog.Busy || Time.frameCount - OverlayWindow.LastClosedFrame <= 1) return;
            if (NetAccounts.Current == null)
            {
                HUDAudio.Play(HUDAudio.Deny);
                HUDMessages.Show("Sign in to your bank (phone or laptop) to play.", HUDTheme.Hot);
                return;
            }
            var f = CityFacilities.Find(facilityId);
            CasinoWindow.Show(CasinoGame.Slots, f != null ? f.name : "Casino", Gold);
        }
    }
}
