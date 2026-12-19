[Evidence directory](../DIRECTORY.md) / R02

# Save and restore progress

```mermaid
flowchart TD
    N0["Pause and save"]
    N1["Capture player and world"]
    N0 --> N1
    N2["Write savegame.json"]
    N1 --> N2
    N3["Continue"]
    N2 --> N3
    N4["Restore progression and position"]
    N3 --> N4
```

## From player action to game state

1. [PauseMenu · L257](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/PauseMenu.cs#L257) — SaveGame flashes GAME SAVED on success and plays a denial sound on failure.
2. [GameFlow · L129](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/GameFlow.cs#L129) — Save rejects calls outside gameplay. It captures the player, adds play time and publishes the Saved event only after a successful write.
3. [SaveSystem · L218](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/SaveSystem.cs#L218) — The snapshot includes progression, cars, districts, contacts and story.
4. [SaveSystem · L126](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/SaveSystem.cs#L126) — Write stages JSON in a temporary file before replacing the save.
5. [GameRuntime · L257](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/GameFlow.cs#L257) — The runtime calls RestoreImmediate after loading.
6. [SaveSystem · L252](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/SaveSystem.cs#L252) — RestoreImmediate sends saved data back to the progression, district, contacts and story systems.
7. [GameRuntime · L289](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/GameFlow.cs#L289) — The runtime restores position separately.

[Code coverage by requirement](../../Star%20Requirements/DIRECTORY.md) · [Executed checks](../../Star%20Requirements/R10-Automated%20Regression%20Tests/Tests/normal.txt)
