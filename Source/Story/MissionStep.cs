namespace Story;

public sealed class MissionStep
{
	public StepKind kind;

	public string text;

	public Faction faction;

	public int count;

	public string boss;

	public PropKind prop;

	public string prompt;

	public float seconds;

	public string[] chips;

	public RadioLine[] onStart;

	public RadioLine[] onDone;

	public string yieldMessage;
}
