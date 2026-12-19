using System;

namespace Districts;

public sealed class DialogOption
{
	public string text;

	public Action act;

	public string disabledReason;

	public DialogOption(string text, Action act, string disabledReason = null)
	{
		this.text = text;
		this.act = act;
		this.disabledReason = disabledReason;
	}
}
