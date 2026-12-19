namespace Story;

public struct RadioLine
{
	public Speaker who;

	public Giver contact;

	public string text;

	public string spoken;

	public RadioLine(Speaker who, string text, string spoken = null)
	{
		this.who = who;
		this.text = text;
		this.spoken = spoken;
		contact = Giver.None;
	}

	public RadioLine(Giver contact, string text, string spoken = null)
	{
		who = Speaker.Narrator;
		this.contact = contact;
		this.text = text;
		this.spoken = spoken;
	}
}
