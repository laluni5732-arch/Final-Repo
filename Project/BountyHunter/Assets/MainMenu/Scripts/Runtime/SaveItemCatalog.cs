using System.Collections.Generic;
using GameHUD;
using UnityEngine;

namespace GameMenu
{
    /// <summary>
    /// Every item asset in the project, so a saved inventory can find its items again by name. Kept up to date
    /// automatically by the editor (whenever an ItemDefinition asset is added, moved or deleted, and before a build);
    /// lives at Resources/MainMenu/SaveItemCatalog. Tools ▸ Main Menu ▸ Refresh Save Item Catalog rebuilds it.
    /// </summary>
    public class SaveItemCatalog : ScriptableObject
    {
        public const string ResourcePath = "MainMenu/SaveItemCatalog";

        public List<ItemDefinition> items = new List<ItemDefinition>();
    }
}
