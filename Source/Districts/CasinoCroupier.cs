using System.Collections.Generic;
using Devices;
using Voices;

namespace Districts;

public class CasinoCroupier : StaffNpc
{
	public CasinoGame game = CasinoGame.Roulette;

	private static readonly string[] BlackjackGreetings = new string[3] { "Blackjack. Dealer stands on all seventeens, blackjack pays three to two.", "Have a seat. Cards don't bite. Usually.", "Place your bet, hunter." };

	private static readonly string[] RouletteGreetings = new string[3] { "Faites vos jeux. Red, black, or feeling lucky on a number?", "The wheel's warm tonight.", "Single zero, European wheel. Best odds on the strip." };

	private const string BlackjackRules = "Get closer to 21 than me without going over. Face cards are ten, aces one or eleven. Double down on your first two cards. Blackjack pays 3 to 2; a push gives your bet back.";

	private const string RouletteRules = "Pick a bet: red or black, odd or even, high or low pay even money. A dozen pays 2 to 1. A single number pays 35 to 1. Zero is green, and the house's.";

	internal const string NoBankReason = "Sign in to your bank first (phone or laptop).";

	private static readonly string[] Farewells = new string[3] { "Good luck.", "The table will be here.", "Come back when you're feeling lucky." };

	protected override StaffRole VoiceRole => StaffRole.Casino;

	public override string Prompt => ((game == CasinoGame.Blackjack) ? "Play blackjack with " : "Play roulette with ") + personName;

	public override string Greeting()
	{
		if (game != CasinoGame.Blackjack)
		{
			return StaffNpc.Pick(RouletteGreetings);
		}
		return StaffNpc.Pick(BlackjackGreetings);
	}

	public override List<DialogOption> Options(NpcDialog d)
	{
		return new List<DialogOption>
		{
			new DialogOption("Deal me in.", delegate
			{
				d.Close();
				CasinoWindow.Show(game, place, accent);
			}, (NetAccounts.Current == null) ? "Sign in to your bank first (phone or laptop)." : null),
			new DialogOption("How does it work?", delegate
			{
				d.Say((game == CasinoGame.Blackjack) ? "Get closer to 21 than me without going over. Face cards are ten, aces one or eleven. Double down on your first two cards. Blackjack pays 3 to 2; a push gives your bet back." : "Pick a bet: red or black, odd or even, high or low pay even money. A dozen pays 2 to 1. A single number pays 35 to 1. Zero is green, and the house's.");
			}),
			Leave(d, Farewells)
		};
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> VoiceLines()
	{
		List<string> list = new List<string>();
		list.AddRange(BlackjackGreetings);
		list.AddRange(RouletteGreetings);
		list.Add("Get closer to 21 than me without going over. Face cards are ten, aces one or eleven. Double down on your first two cards. Blackjack pays 3 to 2; a push gives your bet back.");
		list.Add("Pick a bet: red or black, odd or even, high or low pay even money. A dozen pays 2 to 1. A single number pays 35 to 1. Zero is green, and the house's.");
		list.Add("Sign in to your bank first (phone or laptop).");
		list.AddRange(Farewells);
		return StaffNpc.BakeLines(VoiceCast.CityVoices(), "City: casino croupier", list);
	}
}
