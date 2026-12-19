using System;
using System.Collections.Generic;
using Devices;
using Voices;

namespace Districts;

public class CasinoHost : StaffNpc
{
	private static readonly string[] Greetings = new string[3] { "Welcome to the Golden Wyrm. Slots on the walls, roulette and blackjack on the floor. Chips right here at the desk.", "Big night? The house is generous. Within reason.", "Hunters with Rich-district clearance are always welcome here." };

	private const string GamesLine = "Slot machines along both walls: just walk up and pull. Roulette on the left with the croupier, blackjack on the right with the dealer.";

	private static readonly string ChipsLine = "Chips are a dollar each. Pay from your VaultLine account, or put them on your H.S.C. tab and your debt goes up. Cash out right here: to your bank, or straight to H.S.C.";

	private static readonly string LimitsLine = "Tables take " + Bank.Format(100L) + " to " + Bank.Format(250000L) + " a hand. Slots the same.";

	private const string CashOutAsk = "Cashing out? Where should the money go, your bank or H.S.C.?";

	private const string NoChipsLine = "You don't have any chips, hunter. Buy some first.";

	private const string ToBankLine = "Done. It's in your bank. Pleasure doing business.";

	private const string ToDebtLine = "Sent to H.S.C. against your debt. They'll be thrilled.";

	private const string TabRuleLine = "Chips from your H.S.C. tab go back to H.S.C. first. House rules.";

	private const string AnythingElse = "Anything else tonight?";

	private const string DebtClearLine = "Your H.S.C. debt is already clear. Lucky you.";

	private static readonly string[] Farewells = new string[3] { "Enjoy your evening.", "The house thanks you.", "Come back soon." };

	protected override StaffRole VoiceRole => StaffRole.Casino;

	public override string Greeting()
	{
		return StaffNpc.Pick(Greetings);
	}

	public override List<DialogOption> Options(NpcDialog d)
	{
		NetAccount current = NetAccounts.Current;
		long num = CasinoChips.Chips(current);
		return new List<DialogOption>
		{
			new DialogOption((num > 0) ? ("Cash out my chips (" + Bank.Format(num) + ")") : "Cash out my chips", delegate
			{
				CashOut(d);
			}, (current == null) ? "Sign in to your bank first (phone or laptop)." : ((num <= 0) ? "You don't have any chips, hunter. Buy some first." : null)),
			new DialogOption("Buy chips", delegate
			{
				d.Close();
				CasinoWindow.Show(CasinoGame.Slots, place, accent, buyChips: true);
			}, (current == null) ? "Sign in to your bank first (phone or laptop)." : null),
			new DialogOption("Play the slots", delegate
			{
				d.Close();
				CasinoWindow.Show(CasinoGame.Slots, place, accent);
			}, (current == null) ? "Sign in to your bank first (phone or laptop)." : null),
			new DialogOption("How do chips work?", delegate
			{
				d.Say(ChipsLine);
			}),
			new DialogOption("What can I play?", delegate
			{
				d.Say("Slot machines along both walls: just walk up and pull. Roulette on the left with the croupier, blackjack on the right with the dealer. " + LimitsLine, "Slot machines along both walls: just walk up and pull. Roulette on the left with the croupier, blackjack on the right with the dealer.");
			}),
			Leave(d, Farewells)
		};
	}

	private void CashOut(NpcDialog d)
	{
		NetAccount acc = NetAccounts.Current;
		long chips = CasinoChips.Chips(acc);
		long tab = CasinoChips.TabHeld(acc);
		long bankable = CasinoChips.Bankable(acc);
		if (acc == null || chips <= 0)
		{
			d.Say("You don't have any chips, hunter. Buy some first.");
			d.SetOptions(Options(d));
			return;
		}
		long num = HscDebt.Owed(acc);
		string line = "You hold " + StaffNpc.Money(chips) + " in chips." + ((tab > 0) ? (" " + StaffNpc.Money(tab) + " of it came from your H.S.C. tab and goes back to H.S.C. first.") : "") + " Where should the money go, your bank or H.S.C.? (debt " + StaffNpc.Money(num) + ")";
		d.Say(line, "Cashing out? Where should the money go, your bank or H.S.C.?");
		List<DialogOption> list = new List<DialogOption>
		{
			new DialogOption("All I can to my bank (" + StaffNpc.Money(bankable) + ")", delegate
			{
				if (!CasinoChips.CashToBank(acc, bankable, place, out var error))
				{
					DeviceSounds.Deny();
					d.Say(error, error.Contains("tab") ? "Chips from your H.S.C. tab go back to H.S.C. first. House rules." : "You don't have any chips, hunter. Buy some first.");
				}
				else
				{
					DeviceSounds.Cash();
					long num2 = CasinoChips.Chips(acc);
					d.Say(StaffNpc.Money(bankable) + " is in your VaultLine account." + ((num2 > 0) ? (" You still hold " + StaffNpc.Money(num2) + " in tab chips for H.S.C.") : " Pleasure doing business."), "Done. It's in your bank. Pleasure doing business.");
					d.SetOptions(Options(d));
				}
			}, (bankable <= 0) ? "Chips from your H.S.C. tab go back to H.S.C. first. House rules." : null),
			new DialogOption("All of it to my HSC debt (" + StaffNpc.Money(Math.Min(chips, num)) + ")", delegate
			{
				if (!CasinoChips.CashToDebt(acc, chips, place, out var error, out var credited))
				{
					DeviceSounds.Deny();
					d.Say(error);
				}
				else
				{
					DeviceSounds.Cash();
					d.Say(StaffNpc.Money(credited) + " sent to H.S.C. against your debt. " + StaffNpc.Money(HscDebt.Owed(acc)) + " left. They'll be thrilled.", "Sent to H.S.C. against your debt. They'll be thrilled.");
					d.SetOptions(Options(d));
				}
			}, (num <= 0) ? "Your H.S.C. debt is already clear. Lucky you." : null)
		};
		if (tab > 0 && bankable > 0)
		{
			list.Add(new DialogOption("Tab chips to HSC, the rest to my bank", delegate
			{
				if (!CasinoChips.CashToDebt(acc, tab, place, out var error, out var credited))
				{
					DeviceSounds.Deny();
					d.Say(error);
				}
				else
				{
					long num2 = CasinoChips.Bankable(acc);
					if (num2 > 0)
					{
						CasinoChips.CashToBank(acc, num2, place, out var _);
					}
					DeviceSounds.Cash();
					d.Say(StaffNpc.Money(credited) + " back to H.S.C., " + StaffNpc.Money(num2) + " to your bank. Pleasure doing business.", "Done. It's in your bank. Pleasure doing business.");
					d.SetOptions(Options(d));
				}
			}));
		}
		list.Add(new DialogOption("Never mind", delegate
		{
			d.Say("Anything else tonight?");
			d.SetOptions(Options(d));
		}));
		d.SetOptions(list);
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> VoiceLines()
	{
		List<string> list = new List<string>(Greetings) { "Slot machines along both walls: just walk up and pull. Roulette on the left with the croupier, blackjack on the right with the dealer.", ChipsLine, "Sign in to your bank first (phone or laptop).", "Cashing out? Where should the money go, your bank or H.S.C.?", "You don't have any chips, hunter. Buy some first.", "Done. It's in your bank. Pleasure doing business.", "Sent to H.S.C. against your debt. They'll be thrilled.", "Chips from your H.S.C. tab go back to H.S.C. first. House rules.", "Anything else tonight?", "Your H.S.C. debt is already clear. Lucky you." };
		list.AddRange(Farewells);
		return StaffNpc.BakeLines(VoiceCast.CityVoices(), "City: casino host", list);
	}
}
