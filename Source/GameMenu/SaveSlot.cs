using System;
using System.Collections.Generic;

namespace GameMenu;

[Serializable]
public class SaveSlot : SaveItem
{
	public List<SaveItem> contents = new List<SaveItem>();
}
