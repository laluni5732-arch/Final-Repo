using System;

namespace Devices;

[Flags]
public enum DeviceKind
{
	Laptop = 1,
	Armband = 2,
	Both = 3
}
