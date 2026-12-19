using System.Collections.Generic;
using UnityEngine;

namespace Story;

public sealed class MemoryRecord
{
	public string id;

	public string label;

	public string title;

	public string blurb;

	public string itemKey;

	public Color accent = new Color(0.35f, 0.9f, 1f);

	public readonly List<MemoryLine> lines = new List<MemoryLine>();

	private MemoryRecord Add(Speaker who, string text, string spoken = null)
	{
		lines.Add(new MemoryLine(who, text, spoken));
		return this;
	}

	internal MemoryRecord L(Speaker who, string text, string spoken = null)
	{
		return Add(who, text, spoken);
	}
}
