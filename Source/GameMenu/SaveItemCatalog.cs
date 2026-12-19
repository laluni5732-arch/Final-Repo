using System.Collections.Generic;
using GameHUD;
using UnityEngine;

namespace GameMenu;

public class SaveItemCatalog : ScriptableObject
{
	public const string ResourcePath = "MainMenu/SaveItemCatalog";

	public List<ItemDefinition> items = new List<ItemDefinition>();
}
