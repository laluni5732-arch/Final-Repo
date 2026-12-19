using System;

namespace Progression;

public sealed class FeatDef
{
	public string id;

	public string title;

	public string stat;

	public string description;

	public string first;

	public double[] thresholds;

	public int[] points;

	public long xpPerTier;

	public bool kilometres;

	public bool money;

	public string Format(double v)
	{
		if (!kilometres)
		{
			if (!money)
			{
				return Math.Floor(v).ToString("N0");
			}
			return "$" + Math.Floor(v).ToString("N0");
		}
		return (v / 1000.0).ToString((v < 10000.0) ? "0.0" : "0") + " km";
	}
}
