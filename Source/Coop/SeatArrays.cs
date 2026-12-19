namespace Coop;

internal static class SeatArrays
{
	public static byte[] Fill255(this byte[] a)
	{
		for (int i = 0; i < a.Length; i++)
		{
			a[i] = byte.MaxValue;
		}
		return a;
	}
}
