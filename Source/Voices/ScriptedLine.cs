namespace Voices;

public readonly struct ScriptedLine
{
	public readonly VoiceProfile voice;

	public readonly string text;

	public readonly string spoken;

	public readonly string where;

	public string SpokenText => VoiceBank.Spoken(string.IsNullOrEmpty(spoken) ? text : spoken);

	public string Key => VoiceBank.KeyOf(voice, SpokenText);

	public ScriptedLine(VoiceProfile voice, string text, string spoken = null, string where = "")
	{
		this.voice = voice;
		this.text = text;
		this.spoken = spoken;
		this.where = where;
	}
}
