using System.Runtime.InteropServices;

namespace Coop;

[StructLayout(LayoutKind.Explicit)]
internal struct FloatBits
{
	[FieldOffset(0)]
	public float f;

	[FieldOffset(0)]
	public int i;
}
