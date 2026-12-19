using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Devices;

public static class NetAccounts
{
	[Serializable]
	private class Store
	{
		public int version = 1;

		public List<NetAccount> accounts = new List<NetAccount>();
	}

	public static long StartingBalance = 500L;

	private static Store _store;

	public static string SavePathOverride;

	public static Func<string> PlatformId;

	public static Func<string> PlatformName;

	private const string OfflineIdKey = "HSC.OfflineId";

	public static NetAccount Current { get; private set; }

	public static bool LoggedIn => Current != null;

	public static string SavePath
	{
		get
		{
			if (string.IsNullOrEmpty(SavePathOverride))
			{
				return Path.Combine(Application.persistentDataPath, "city_network_accounts.json");
			}
			return SavePathOverride;
		}
	}

	private static Store Data
	{
		get
		{
			if (_store == null)
			{
				Load();
			}
			return _store;
		}
	}

	public static IReadOnlyList<NetAccount> All => Data.accounts;

	public static string MyId
	{
		get
		{
			string text = null;
			try
			{
				text = PlatformId?.Invoke();
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[Devices] Platform ID: " + ex.Message);
			}
			if (!string.IsNullOrEmpty(text) && text != "0")
			{
				return text;
			}
			text = PlayerPrefs.GetString("HSC.OfflineId", "");
			if (string.IsNullOrEmpty(text))
			{
				System.Random random = new System.Random(Guid.NewGuid().GetHashCode());
				text = "OFFLINE-" + random.Next(10000000, 99999999);
				PlayerPrefs.SetString("HSC.OfflineId", text);
				PlayerPrefs.Save();
			}
			return text;
		}
	}

	public static bool IdFromPlatform
	{
		get
		{
			try
			{
				string text = PlatformId?.Invoke();
				return !string.IsNullOrEmpty(text) && text != "0";
			}
			catch
			{
				return false;
			}
		}
	}

	public static event Action SessionChanged;

	public static event Action DataChanged;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Current = null;
		_store = null;
		NetAccounts.SessionChanged = null;
		NetAccounts.DataChanged = null;
	}

	public static NetAccount Find(string username)
	{
		if (string.IsNullOrWhiteSpace(username))
		{
			return null;
		}
		string u = username.Trim();
		return Data.accounts.Find((NetAccount a) => string.Equals(a.username, u, StringComparison.OrdinalIgnoreCase));
	}

	private static string MyName(string id)
	{
		string text = null;
		try
		{
			text = PlatformName?.Invoke();
		}
		catch
		{
		}
		if (!string.IsNullOrWhiteSpace(text))
		{
			return text.Trim();
		}
		return "Hunter " + ((id.Length > 4) ? id.Substring(id.Length - 4) : id);
	}

	public static NetAccount SignIn(string savedUsername = null)
	{
		string myId = MyId;
		NetAccount netAccount = Find(myId);
		NetAccount netAccount2 = (string.IsNullOrEmpty(savedUsername) ? null : Find(savedUsername));
		if (netAccount2 != null && netAccount2 != netAccount)
		{
			if (netAccount != null)
			{
				netAccount.username = myId + "~" + DateTime.Now.Ticks;
			}
			netAccount2.username = myId;
			netAccount = netAccount2;
		}
		if (netAccount == null)
		{
			netAccount = new NetAccount
			{
				username = myId,
				displayName = MyName(myId),
				accountNumber = NewAccountNumber(),
				created = DateTime.Now.Ticks
			};
			Data.accounts.Add(netAccount);
			if (StartingBalance > 0)
			{
				Bank.Deposit(netAccount, StartingBalance, "VaultLine welcome credit", save: false);
			}
		}
		netAccount.displayName = MyName(myId);
		netAccount.salt = null;
		netAccount.passwordHash = null;
		if (string.IsNullOrEmpty(netAccount.accountNumber))
		{
			netAccount.accountNumber = NewAccountNumber();
		}
		if (Current != netAccount)
		{
			SetCurrent(netAccount);
		}
		else
		{
			Save();
		}
		return netAccount;
	}

	public static NetAccount EnsureSignedIn()
	{
		return Current ?? SignIn();
	}

	public static bool ResumeSession(string username)
	{
		return SignIn(username) != null;
	}

	public static void Logout()
	{
		if (Current != null)
		{
			Current = null;
			NetAccounts.SessionChanged?.Invoke();
		}
	}

	private static void SetCurrent(NetAccount acc)
	{
		acc.lastLogin = DateTime.Now.Ticks;
		Current = acc;
		Save();
		NetAccounts.SessionChanged?.Invoke();
	}

	public static void MarkChanged()
	{
		Save();
		NetAccounts.DataChanged?.Invoke();
	}

	public static void Save()
	{
		if (_store == null)
		{
			return;
		}
		try
		{
			File.WriteAllText(SavePath, JsonUtility.ToJson(_store, prettyPrint: true));
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[Devices] Could not save accounts: " + ex.Message);
		}
	}

	private static void Load()
	{
		_store = null;
		try
		{
			if (File.Exists(SavePath))
			{
				_store = JsonUtility.FromJson<Store>(File.ReadAllText(SavePath));
			}
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[Devices] Could not read accounts, starting fresh: " + ex.Message);
		}
		if (_store == null)
		{
			_store = new Store();
		}
		if (_store.accounts == null)
		{
			_store.accounts = new List<NetAccount>();
		}
		foreach (NetAccount account in _store.accounts)
		{
			NetAccount current;
			NetAccount netAccount = (current = account);
			if (current.transactions == null)
			{
				current.transactions = new List<BankTransaction>();
			}
			current = netAccount;
			if (current.contracts == null)
			{
				current.contracts = new List<ContractRecord>();
			}
			current = netAccount;
			if (current.appDataKeys == null)
			{
				current.appDataKeys = new List<string>();
			}
			current = netAccount;
			if (current.appDataValues == null)
			{
				current.appDataValues = new List<string>();
			}
			current = netAccount;
			if (current.hscDebt == null)
			{
				current.hscDebt = new DebtLedger();
			}
			DebtLedger hscDebt = netAccount.hscDebt;
			if (hscDebt.history == null)
			{
				hscDebt.history = new List<DebtEntry>();
			}
			current = netAccount;
			if (current.loan == null)
			{
				current.loan = new LoanRecord();
			}
			current = netAccount;
			if (current.casino == null)
			{
				current.casino = new CasinoWallet();
			}
		}
	}

	public static void DeleteAll()
	{
		Current = null;
		_store = new Store();
		try
		{
			if (File.Exists(SavePath))
			{
				File.Delete(SavePath);
			}
		}
		catch
		{
		}
		NetAccounts.SessionChanged?.Invoke();
	}

	private static string NewAccountNumber()
	{
		System.Random random = new System.Random(Guid.NewGuid().GetHashCode());
		string n;
		do
		{
			n = $"VL-{random.Next(1000, 9999)}-{random.Next(1000, 9999)}";
		}
		while (Data.accounts.Exists((NetAccount a) => a.accountNumber == n));
		return n;
	}
}
