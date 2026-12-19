namespace Devices;

public struct CallLine
{
	public bool player;

	public string text;

	public string spoken;

	public static CallLine Them(string text, string spoken = null)
	{
		return new CallLine
		{
			player = false,
			text = text,
			spoken = spoken
		};
	}

	public static CallLine Me(string text, string spoken = null)
	{
		return new CallLine
		{
			player = true,
			text = text,
			spoken = spoken
		};
	}
}
