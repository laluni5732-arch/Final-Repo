[Bounty Hunter](../../README.md) / [Star requirements](../DIRECTORY.md) / R05

# Inventory or Structured Collection

**75 possible points** · [Project contract](../Contract.md) · [Windows build](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/releases/tag/windows-1)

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

[PlayerInventory L201](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/GameHUD/PlayerInventory.cs#L201) routes eligible equipment first. [ItemContainer L111](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/GameHUD/ItemContainer.cs#L111) transfers the smaller of free stack space and remaining count. [ItemPickup L94](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/GameHUD/ItemPickup.cs#L94) removes a fully collected pickup or preserves the remainder.

[ItemTooltip L74](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/GameHUD/ItemTooltip.cs#L74) displays item metadata and count. [ItemContainer L168](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/GameHUD/ItemContainer.cs#L168) removes matching units from the last slot backward, clearing empty stacks. [BountyManager L695](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Bounties/BountyManager.cs#L695) can consume one proof item at the desk when a body is unavailable.

## Code evidence

**Five inventory checks passed, including overflow and empty removal.**

A ten-unit stack starts at eight. Adding five fills the stack and leaves three outside it. Retrying preserves the remainder. Removing twelve returns ten, frees the slot and makes the next removal return zero. The test inspects ItemStack text directly.

[Executable checks](../R10-Automated%20Regression%20Tests/Tests/Extra.cs) · [Results](../R10-Automated%20Regression%20Tests/Tests/normal.txt) · [Test boundaries](../R10-Automated%20Regression%20Tests/Tests/../README.md#test-boundaries) · [Evidence map](../DIRECTORY.md)
