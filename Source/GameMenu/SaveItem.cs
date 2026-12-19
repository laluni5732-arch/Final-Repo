using System;

namespace GameMenu;

[Serializable]
public class SaveItem
{
	public int slot;

	public string item;

	public int count = 1;

	public int magazine;
}
