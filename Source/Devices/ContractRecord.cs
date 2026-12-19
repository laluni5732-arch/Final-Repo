using System;

namespace Devices;

[Serializable]
public class ContractRecord
{
	public string bountyId;

	public int state;

	public long accepted;

	public long updated;

	public long reward;

	public int claims;
}
