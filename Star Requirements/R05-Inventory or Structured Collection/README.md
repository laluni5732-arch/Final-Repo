[Bounty Hunter](../../README.md) / [Star requirements](../DIRECTORY.md) / R05

# Inventory or Structured Collection

**75 possible points** · [Project contract](../Contract.md) · [Windows build](https://github.com/laluni5732-arch/Final-Repo/releases/tag/v1.0.0)

Follow a pickup from the ground to a slot, inspect its contents and remove units.

## How it works

```mermaid
flowchart TD
 A[Pickup] --> B[Try equipment and merges]
 B --> C{Units left?}
 C -->|No| D[Remove world pickup]
 C -->|Yes| E[Try free slots]
 E --> F{All stored?}
 F -->|Yes| D
 F -->|No| G[Keep remaining units and warn]
```

[PlayerInventory L136](../../Project/BountyHunter/Assets/GameHUD/Inventory/PlayerInventory.cs#L136) routes eligible equipment first. [ItemContainer L71](../../Project/BountyHunter/Assets/GameHUD/Inventory/ItemContainer.cs#L71) transfers the smaller of free stack space and remaining count. [ItemPickup L79](../../Project/BountyHunter/Assets/GameHUD/Inventory/ItemPickup.cs#L79) removes a fully collected pickup or preserves the remainder.

[ItemTooltip L67](../../Project/BountyHunter/Assets/GameHUD/Inventory/UI/ItemTooltip.cs#L67) displays item metadata and count. [ItemContainer L102](../../Project/BountyHunter/Assets/GameHUD/Inventory/ItemContainer.cs#L102) removes matching units from the last slot backward, clearing empty stacks. [BountyManager L460](../../Project/BountyHunter/Assets/Bounties/Scripts/Runtime/BountyManager.cs#L460) can consume one proof item at the desk when a body is unavailable.

## Code evidence

**Five inventory checks passed, including overflow and empty removal.**

A ten-unit stack starts at eight. Adding five fills the stack and leaves three outside it. Retrying preserves the remainder. Removing twelve returns ten, frees the slot and makes the next removal return zero. The test inspects ItemStack text directly.

[Executable checks](../R10-Automated%20Regression%20Tests/Tests/Extra.cs) · [Results](../R10-Automated%20Regression%20Tests/Tests/normal.txt) · [Test boundaries](../R10-Automated%20Regression%20Tests/README.md#test-boundaries) · [Evidence map](../DIRECTORY.md)
