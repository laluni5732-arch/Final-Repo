using System;
using CyberpunkCity;
using UnityEngine;

namespace Story;

public class StoryProp : CityInteractable
{
	public Func<string> prompt;

	public Action use;

	public Func<bool> available;

	public override string Prompt
	{
		get
		{
			if (available == null || available())
			{
				return prompt?.Invoke() ?? "";
			}
			return "";
		}
	}

	public override void Interact()
	{
		if (available != null && !available())
		{
			return;
		}
		try
		{
			use?.Invoke();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}
}
