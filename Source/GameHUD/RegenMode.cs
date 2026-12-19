using UnityEngine;

namespace GameHUD;

public enum RegenMode
{
	[Tooltip("No passive regeneration.")]
	Off,
	[Tooltip("Regenerates only up to the top of the current quarter. Lost quarters need healing items.")]
	WithinSegment,
	[Tooltip("Regenerates all the way to full.")]
	Full
}
