using UnityEngine;
using Voices;

namespace Story;

public sealed class MemoryLine
{
	public Speaker who;

	public string text;

	public string spoken;

	public VoiceProfile Voice => MemoryLibrary.VoiceOf(who);

	public string Name => MemoryLibrary.NameOf(who);

	public Color Color => MemoryLibrary.ColorOf(who);

	public MemoryLine(Speaker who, string text, string spoken = null)
	{
		this.who = who;
		this.text = text;
		this.spoken = spoken;
	}
}
