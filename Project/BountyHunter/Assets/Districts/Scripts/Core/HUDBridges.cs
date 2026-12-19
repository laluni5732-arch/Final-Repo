using Bounties;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;

namespace Districts
{
    /// <summary>
    /// Feeds the HUD's wallet and event feed (<see cref="HUDWallet"/>, <see cref="HUDFeed"/>) from the game: the
    /// bank balance and every payment in or out, people killed, bounty targets down, bounties paid, cars jacked.
    /// </summary>
    static class HUDBridges
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            HUDWallet.Balance = () => NetAccounts.Current != null ? Bank.Balance : (long?)null;
            // Unhook first: statics survive between plays in the editor (domain reload is off).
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

        static void OnMoney(NetAccount account, long amount, string memo)
        {
            if (account != null && account == NetAccounts.Current) HUDWallet.Post(amount, memo);
        }

        static void OnPedestrian(Vector3 at, bool byCar) =>
            HUDFeed.Post(byCar ? "Roadkill" : "Civilian down", Where(at), HUDTheme.Hot);

        static void OnTarget(BountyTarget t)
        {
            var def = t != null ? t.Definition : null;
            if (def == null) return;
            string name = string.IsNullOrEmpty(def.alias) ? def.subjectName : def.subjectName + "  \"" + def.alias + "\"";
            HUDFeed.Post("Target down", name, HUDTheme.Warn);
        }

        static void OnPaid(BountyDefinition def, long amount) =>
            HUDFeed.Post("Bounty paid", (def != null ? def.subjectName + "   " : "") + Bank.FormatSigned(amount), HUDTheme.Heal);

        static void OnCarEntry(CarEntry e)
        {
            if (e == null || !e.Carjack || e.Vehicle == null) return;
            string kind = e.Vehicle.Model != null ? e.Vehicle.Model.kind.ToString().ToUpperInvariant() : "CAR";
            HUDFeed.Post("Car jacked", kind + "   " + Where(e.Vehicle.transform.position), HUDTheme.Warn);
        }

        static string Where(Vector3 at) => CityZones.HasLayout ? CityZones.DefinitionAt(at).UpperName : "";
    }
}
