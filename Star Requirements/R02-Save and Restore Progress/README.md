[Bounty Hunter](../../README.md) / [Star requirements](../DIRECTORY.md) / R02

# Save and Restore Progress

**50 possible points** · [Project contract](../Contract.md) · [Windows build](https://github.com/laluni5732-arch/Final-Repo/releases/tag/v1.0.0)

Keep meaningful progress across sessions and handle invalid files.

## How it works

```mermaid
flowchart TD
 A[Pause and save] --> B[Capture player and story]
 B --> C{Write succeeds?}
 C -->|No| D[Deny save]
 C -->|Yes| E[Show GAME SAVED]
 E --> F[Restart and read save]
 F --> G{Valid header?}
 G -->|No| H[Disable Continue]
 G -->|Yes| I[Restore state then position]
```

The pause menu calls SaveGame at [PauseMenu L257](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/PauseMenu.cs#L257). [GameFlow L129](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/GameFlow.cs#L129) rejects saves outside gameplay. [SaveSystem L126](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/SaveSystem.cs#L126) writes a temporary JSON file before moving or replacing the destination. A failed write returns false.

[SaveSystem L102](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/SaveSystem.cs#L102) rejects a missing record or nonpositive version. [SaveSystem L252](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/SaveSystem.cs#L252) restores progression, districts, contacts and story. [GameRuntime L282](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/GameFlow.cs#L282) waits a frame before restoring position, session and vehicles.

## Code evidence

**Fresh-process restore, overwrite and invalid-file checks passed with adapters.**

The test writes a spared ending at stage 9, reloads it in another process, overwrites the save and rejects malformed JSON and version zero. It uses recovered Write and Peek with a temporary path and System.Text.Json. The separate [assembly test](../R10-Automated%20Regression%20Tests/Tests/Restart.cs) calls StoryState directly.

[Executable checks](../R10-Automated%20Regression%20Tests/Tests/Cases.cs) · [Results](../R10-Automated%20Regression%20Tests/Tests/normal.txt) · [Test boundaries](../R10-Automated%20Regression%20Tests/README.md#test-boundaries) · [Evidence map](../DIRECTORY.md)
