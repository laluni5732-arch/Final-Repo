using System;
using System.Collections.Generic;

namespace Devices;

[Serializable]
public class NetAccount
{
	public string username;

	public string displayName;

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

	public DebtLedger hscDebt = new DebtLedger();

	public LoanRecord loan = new LoanRecord();

	public CasinoWallet casino = new CasinoWallet();

	public List<string> appDataKeys = new List<string>();

	public List<string> appDataValues = new List<string>();

	public string Get(string key, string fallback = "")
	{
		int num = appDataKeys.IndexOf(key);
		if (num < 0 || num >= appDataValues.Count)
		{
			return fallback;
		}
		return appDataValues[num];
	}

	public void Set(string key, string value)
	{
		int num = appDataKeys.IndexOf(key);
		if (num >= 0 && num < appDataValues.Count)
		{
			appDataValues[num] = value;
			return;
		}
		appDataKeys.Add(key);
		appDataValues.Add(value);
	}

	public ContractRecord Contract(string bountyId)
	{
		return contracts.Find((ContractRecord c) => c.bountyId == bountyId);
	}
}
