using System;

namespace Devices;

[Serializable]
public class BankTransaction
{
	public long time;

	public string memo;

	public long amount;

	public long balance;
}
