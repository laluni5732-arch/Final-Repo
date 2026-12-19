using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Devices
{
    /// <summary>One bank transaction (positive = money in).</summary>
    [Serializable]
    public class BankTransaction
    {
        public long time;      // DateTime ticks (local time)
        public string memo;
        public long amount;
        public long balance;   // balance after this transaction
    }

    /// <summary>A bounty contract the account has taken (state values are defined by the Bounties module).</summary>
    [Serializable]
    public class ContractRecord
    {
        public string bountyId;
        public int state;
        public long accepted;
        public long updated;
        public long reward;
        public int claims;     // times this bounty has been paid out to this account
    }

    /// <summary>
    /// A player's account on the city network: their HSC ID, bank balance, contracts and app data. There is one per
    /// player and nobody creates it: <see cref="username"/> is the player's Steam ID (their universal HSC ID).
    /// </summary>
    [Serializable]
    public class NetAccount
    {
        /// <summary>The HSC ID: the player's Steam ID (or an offline ID when Steam isn't running).</summary>
        public string username;
        /// <summary>The hunter handle shown to others: the player's Steam name.</summary>
        public string displayName;
        // Old saves had a password login; kept only so those files still read.
        public string salt;
        public string passwordHash;
        public string accountNumber;
        public long created;
        public long lastLogin;

        public long balance;
        public long totalEarned;
        public int bountiesClaimed;
        public List<BankTransaction> transactions = new List<BankTransaction>();
        public List<ContractRecord> contracts = new List<ContractRecord>();

        /// <summary>
        /// Co-op: true while the player is a guest in a friend's world. Their own contract ledger (and where their own
        /// downed bounties' bodies lie) waits in the <c>home*</c> fields until they leave; <see cref="contracts"/> holds the
        /// friend's world's crew contracts meanwhile. Kept in the file so a crash mid-visit can't lose the player's own
        /// contracts (they're put back at the next sign-in).
        /// </summary>
        public bool awayFromHome;
        public List<ContractRecord> homeContracts = new List<ContractRecord>();
        public string homeTracked = "";
        public List<string> homeBodyKeys = new List<string>();
        public List<string> homeBodyValues = new List<string>();

        /// <summary>The HSC reconstruction debt and how it's been paid (see <see cref="HscDebt"/>).</summary>
        public DebtLedger hscDebt = new DebtLedger();
        /// <summary>The open VaultLine loan, if any (see <see cref="Loans"/>).</summary>
        public LoanRecord loan = new LoanRecord();
        /// <summary>Casino chips held between visits (see <see cref="CasinoChips"/>).</summary>
        public CasinoWallet casino = new CasinoWallet();

        /// <summary>Free-form per-account storage for apps (key/value). Use <see cref="Get"/> / <see cref="Set"/>.</summary>
        public List<string> appDataKeys = new List<string>();
        public List<string> appDataValues = new List<string>();

        public string Get(string key, string fallback = "")
        {
            int i = appDataKeys.IndexOf(key);
            return i >= 0 && i < appDataValues.Count ? appDataValues[i] : fallback;
        }

        public void Set(string key, string value)
        {
            int i = appDataKeys.IndexOf(key);
            if (i >= 0 && i < appDataValues.Count) appDataValues[i] = value;
            else { appDataKeys.Add(key); appDataValues.Add(value); }
        }

        public ContractRecord Contract(string bountyId) => contracts.Find(c => c.bountyId == bountyId);
    }

    /// <summary>
    /// The player's city-network account, shared by every app (HSC bounty network, bank, your own apps). There is no
    /// login or sign-up: the account is the player's Steam ID (<see cref="PlatformId"/>), signed in automatically when
    /// a game starts (<see cref="SignIn"/>), so the HSC ID is the same everywhere they play. Saved as JSON in
    /// <c>Application.persistentDataPath/city_network_accounts.json</c>.
    /// </summary>
    public static class NetAccounts
    {
        [Serializable]
        class Store
        {
            public int version = 1;
            public List<NetAccount> accounts = new List<NetAccount>();
        }

        /// <summary>Money every new account starts with (paid as a welcome credit by the bank).</summary>
        public static long StartingBalance = 500;

        static Store _store;

        /// <summary>The logged-in account (null when logged out).</summary>
        public static NetAccount Current { get; private set; }
        public static bool LoggedIn => Current != null;

        /// <summary>Someone logged in or out.</summary>
        public static event Action SessionChanged;
        /// <summary>Balance, contracts or other account data changed (and was saved).</summary>
        public static event Action DataChanged;

        public static string SavePath => !string.IsNullOrEmpty(SavePathOverride) ? SavePathOverride
            : Path.Combine(Application.persistentDataPath, "city_network_accounts.json");

        /// <summary>Optional: save accounts somewhere else (tests, multiple save slots).</summary>
        public static string SavePathOverride;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            // Domain reload is off in this project: start every play session logged out, with no stale listeners.
            Current = null;
            _store = null;
            SessionChanged = null;
            DataChanged = null;
        }

        static Store Data
        {
            get
            {
                if (_store == null) Load();
                return _store;
            }
        }

        public static IReadOnlyList<NetAccount> All => Data.accounts;

        public static NetAccount Find(string username)
        {
            if (string.IsNullOrWhiteSpace(username)) return null;
            string u = username.Trim();
            return Data.accounts.Find(a => string.Equals(a.username, u, StringComparison.OrdinalIgnoreCase));
        }

        // ------------------------------------------------------------------ identity / sign-in

        /// <summary>The player's universal ID from the platform (their Steam ID), or null/empty when Steam isn't running. Set by the co-op module.</summary>
        public static Func<string> PlatformId;
        /// <summary>The player's name on the platform (their Steam name), or null/empty. Set by the co-op module.</summary>
        public static Func<string> PlatformName;

        const string OfflineIdKey = "HSC.OfflineId";

        /// <summary>The HSC ID this player has: their Steam ID, or (Steam not running) an ID made once for this PC.</summary>
        public static string MyId
        {
            get
            {
                string id = null;
                try { id = PlatformId?.Invoke(); } catch (Exception e) { Debug.LogWarning("[Devices] Platform ID: " + e.Message); }
                if (!string.IsNullOrEmpty(id) && id != "0") return id;
                id = PlayerPrefs.GetString(OfflineIdKey, "");
                if (string.IsNullOrEmpty(id))
                {
                    var r = new System.Random(Guid.NewGuid().GetHashCode());
                    id = "OFFLINE-" + r.Next(10000000, 99999999);
                    PlayerPrefs.SetString(OfflineIdKey, id);
                    PlayerPrefs.Save();
                }
                return id;
            }
        }

        /// <summary>True when <see cref="MyId"/> is a real Steam ID (Steam is running).</summary>
        public static bool IdFromPlatform
        {
            get
            {
                try { var id = PlatformId?.Invoke(); return !string.IsNullOrEmpty(id) && id != "0"; }
                catch { return false; }
            }
        }

        static string MyName(string id)
        {
            string n = null;
            try { n = PlatformName?.Invoke(); } catch { }
            if (!string.IsNullOrWhiteSpace(n)) return n.Trim();
            return "Hunter " + (id.Length > 4 ? id.Substring(id.Length - 4) : id);
        }

        /// <summary>
        /// Signs the player in to their own account (made the first time, with the welcome credit). Called when a game
        /// starts or a save is restored. <paramref name="savedUsername"/> is the account the save was made with: an
        /// older save's hand-made account is moved onto the player's HSC ID so its money and contracts carry over.
        /// </summary>
        public static NetAccount SignIn(string savedUsername = null)
        {
            string id = MyId;
            var acc = Find(id);
            var saved = string.IsNullOrEmpty(savedUsername) ? null : Find(savedUsername);
            if (saved != null && saved != acc)
            {
                // The save's account is this game's account: it takes the HSC ID (any other one under that ID steps aside).
                if (acc != null) acc.username = id + "~" + DateTime.Now.Ticks;
                saved.username = id;
                acc = saved;
            }
            if (acc == null)
            {
                acc = new NetAccount
                {
                    username = id,
                    displayName = MyName(id),
                    accountNumber = NewAccountNumber(),
                    created = DateTime.Now.Ticks,
                };
                Data.accounts.Add(acc);
                if (StartingBalance > 0) Bank.Deposit(acc, StartingBalance, Bank.BankName + " welcome credit", save: false);
            }
            acc.displayName = MyName(id);   // follows the Steam name
            acc.salt = null;
            acc.passwordHash = null;
            if (string.IsNullOrEmpty(acc.accountNumber)) acc.accountNumber = NewAccountNumber();
            if (Current != acc) SetCurrent(acc);
            else Save();
            return acc;
        }

        /// <summary>Signs in if nobody is (a fallback for apps opened before the game signed the player in).</summary>
        public static NetAccount EnsureSignedIn() => Current ?? SignIn();

        /// <summary>Signs the save's account back in (old name kept for callers): same as <see cref="SignIn"/>.</summary>
        public static bool ResumeSession(string username) => SignIn(username) != null;

        public static void Logout()
        {
            if (Current == null) return;
            Current = null;
            SessionChanged?.Invoke();
        }

        static void SetCurrent(NetAccount acc)
        {
            acc.lastLogin = DateTime.Now.Ticks;
            Current = acc;
            Save();
            SessionChanged?.Invoke();
        }

        // ------------------------------------------------------------------ saving

        /// <summary>Saves and tells listeners (apps, HUD) that account data changed. Call after editing an account.</summary>
        public static void MarkChanged()
        {
            Save();
            DataChanged?.Invoke();
        }

        public static void Save()
        {
            if (_store == null) return;
            try
            {
                File.WriteAllText(SavePath, JsonUtility.ToJson(_store, true));
            }
            catch (Exception e) { Debug.LogWarning("[Devices] Could not save accounts: " + e.Message); }
        }

        static void Load()
        {
            _store = null;
            try
            {
                if (File.Exists(SavePath)) _store = JsonUtility.FromJson<Store>(File.ReadAllText(SavePath));
            }
            catch (Exception e) { Debug.LogWarning("[Devices] Could not read accounts, starting fresh: " + e.Message); }
            if (_store == null) _store = new Store();
            if (_store.accounts == null) _store.accounts = new List<NetAccount>();
            foreach (var a in _store.accounts)
            {
                a.transactions ??= new List<BankTransaction>();
                a.contracts ??= new List<ContractRecord>();
                a.homeContracts ??= new List<ContractRecord>();
                a.homeTracked ??= "";
                a.homeBodyKeys ??= new List<string>();
                a.homeBodyValues ??= new List<string>();
                a.appDataKeys ??= new List<string>();
                a.appDataValues ??= new List<string>();
                a.hscDebt ??= new DebtLedger();
                a.hscDebt.history ??= new List<DebtEntry>();
                a.loan ??= new LoanRecord();
                a.casino ??= new CasinoWallet();
            }
        }

        /// <summary>Deletes every saved account (Tools ▸ Devices ▸ Delete Saved Accounts).</summary>
        public static void DeleteAll()
        {
            Current = null;
            _store = new Store();
            try { if (File.Exists(SavePath)) File.Delete(SavePath); } catch { }
            SessionChanged?.Invoke();
        }

        // ------------------------------------------------------------------ helpers

        static string NewAccountNumber()
        {
            var r = new System.Random(Guid.NewGuid().GetHashCode());
            string n;
            do n = $"VL-{r.Next(1000, 9999)}-{r.Next(1000, 9999)}";
            while (Data.accounts.Exists(a => a.accountNumber == n));
            return n;
        }
    }
}
