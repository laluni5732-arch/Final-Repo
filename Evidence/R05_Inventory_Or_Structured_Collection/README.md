[Evidence directory](../DIRECTORY.md) / R05

# Pick up items with limited space

```mermaid
flowchart TD
    N0["Pick up stack"]
    N1["Check equipment and matching stacks"]
    N0 --> N1
    N2["Try empty slots"]
    N1 --> N2
    N3["Show amount collected or inventory warning"]
    N2 --> N3
```

## From player action to game state

1. [PlayerInventory · L136](../../Project/BountyHunter/Assets/GameHUD/Inventory/PlayerInventory.cs#L136) — TryAdd first attempts to equip a backpack or a trinket that is not already equipped.
2. [ItemContainer · L71](../../Project/BountyHunter/Assets/GameHUD/Inventory/ItemContainer.cs#L71) — Merge combines compatible stacks. A partial merge can leave units outstanding.
3. [PlayerInventory · L151](../../Project/BountyHunter/Assets/GameHUD/Inventory/PlayerInventory.cs#L151) — Preferred items get a hotbar attempt. Remaining items try main storage, backpack contents and finally the hotbar.
4. [ItemPickup · L79](../../Project/BountyHunter/Assets/GameHUD/Inventory/ItemPickup.cs#L79) — Full success removes the world object. Partial success updates its remaining count. No transfer shows Inventory full.

[Code coverage by requirement](../../Star%20Requirements/DIRECTORY.md) · [Executed checks](../../Star%20Requirements/R10-Automated%20Regression%20Tests/Tests/normal.txt)
