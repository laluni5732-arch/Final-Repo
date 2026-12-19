using System;
using UnityEngine;

namespace GameHUD
{
    /// <summary>
    /// The event feed down the right of the screen (under the wallet): kills, targets down, bounties paid, cars
    /// taken. Post from anywhere: <c>HUDFeed.Post("TARGET DOWN", "Subject M-13", HUDTheme.Hot)</c>.
    /// </summary>
    public static class HUDFeed
    {
        public static event Action<string, string, Color> Posted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Posted = null;

        public static void Post(string title, string detail, Color color) => Posted?.Invoke(title, detail, color);
    }

    /// <summary>
    /// The money readout (top right, under the zone chip). The game's economy plugs in here: set
    /// <see cref="Balance"/> to read the current balance (null hides the readout) and call <see cref="Post"/>
    /// whenever money moves, with the amount (+ in / - out) and a short memo.
    /// </summary>
    public static class HUDWallet
    {
        /// <summary>The balance to show, or null when there's no account to show.</summary>
        public static Func<long?> Balance;
        public static event Action<long, string> Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Changed = null; }

        public static void Post(long delta, string memo) => Changed?.Invoke(delta, memo);

        /// <summary>"$1,250" / "-$20".</summary>
        public static string Format(long amount) =>
            (amount < 0 ? "-$" : "$") + Math.Abs(amount).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
    }
}
