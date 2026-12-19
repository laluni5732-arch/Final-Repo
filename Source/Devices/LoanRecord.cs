using System;

namespace Devices;

[Serializable]
public class LoanRecord
{
	public long principal;

	public long fee;

	public long owed;

	public long repaid;

	public long taken;

	public int loansTaken;

	public long lifetimeBorrowed;

	public bool notified;

	public bool Active => owed > 0;

	public long Total => principal + fee;
}
