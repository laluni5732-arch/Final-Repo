using System;
using System.Collections.Generic;
using GameMenu;

namespace Districts;

[Serializable]
public class StorageSave
{
	public string id;

	public List<SaveSlot> slots = new List<SaveSlot>();
}
