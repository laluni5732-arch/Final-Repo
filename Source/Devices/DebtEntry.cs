using System;

namespace Devices;

[Serializable]
public class DebtEntry
{
	public long time;

	public string memo;

	public long amount;

	public int source;

	public long owedAfter;
}
