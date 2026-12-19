using System;

namespace Voices;

[Flags]
public enum VoiceFx
{
	None = 0,
	Radio = 1,
	Hologram = 2,
	Robot = 4,
	Monster = 8,
	Helmet = 0x10,
	Hall = 0x20,
	Cyborg = 0x40
}
