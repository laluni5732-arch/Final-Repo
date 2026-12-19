using Bounties;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;

namespace Districts;

internal static class HUDBridges
{
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Hook()
	{
		HUDWallet.Balance = () => (NetAccounts.Current == null) ? ((long?)null) : new long?(Bank.Balance);
		Bank.Transaction -= OnMoney;
		Bank.Transaction += OnMoney;
		PedestrianSystem.Killed -= OnPedestrian;
		PedestrianSystem.Killed += OnPedestrian;
		BountyTarget.Killed -= OnTarget;
		BountyTarget.Killed += OnTarget;
		BountyTarget.CopyKilled -= OnTarget;
		BountyTarget.CopyKilled += OnTarget;
		BountyManager.Paid -= OnPaid;
		BountyManager.Paid += OnPaid;
		CarEntry.Started -= OnCarEntry;
		CarEntry.Started += OnCarEntry;
	}

	private static void OnMoney(NetAccount account, long amount, string memo)
	{
		if (account != null && account == NetAccounts.Current)
		{
			HUDWallet.Post(amount, memo);
		}
	}

	private static void OnPedestrian(Vector3 at, bool byCar)
	{
		HUDFeed.Post(byCar ? "Roadkill" : "Civilian down", Where(at), HUDTheme.Hot);
	}

	private static void OnTarget(BountyTarget t)
	{
		BountyDefinition bountyDefinition = ((t != null) ? t.Definition : null);
		if (!(bountyDefinition == null))
		{
			string detail = (string.IsNullOrEmpty(bountyDefinition.alias) ? bountyDefinition.subjectName : (bountyDefinition.subjectName + "  \"" + bountyDefinition.alias + "\""));
			HUDFeed.Post("Target down", detail, HUDTheme.Warn);
		}
	}

	private static void OnPaid(BountyDefinition def, long amount)
	{
		HUDFeed.Post("Bounty paid", ((def != null) ? (def.subjectName + "   ") : "") + Bank.FormatSigned(amount), HUDTheme.Heal);
	}

	private static void OnCarEntry(CarEntry e)
	{
		if (e != null && e.Carjack && !(e.Vehicle == null))
		{
			string text = ((e.Vehicle.Model != null) ? e.Vehicle.Model.kind.ToString().ToUpperInvariant() : "CAR");
			HUDFeed.Post("Car jacked", text + "   " + Where(e.Vehicle.transform.position), HUDTheme.Warn);
		}
	}

	private static string Where(Vector3 at)
	{
		if (!CityZones.HasLayout)
		{
			return "";
		}
		return CityZones.DefinitionAt(at).UpperName;
	}
}
