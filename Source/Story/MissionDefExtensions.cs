using System;

namespace Story;

internal static class MissionDefExtensions
{
	internal static MissionDef With(this MissionDef m, Action<MissionDef> set)
	{
		set(m);
		return m;
	}
}
