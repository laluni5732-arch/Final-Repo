[Evidence directory](../DIRECTORY.md) / R04

# Keep options between sessions

```mermaid
flowchart TD
    N0["Change options"]
    N1["Save dirty settings"]
    N0 --> N1
    N2["Relaunch"]
    N1 --> N2
    N3["Restore saved preferences"]
    N2 --> N3
```

## From player action to game state

1. [OptionsPanel · L71](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/OptionsPanel.cs#L71) — The options panel calls SaveIfDirty to avoid unnecessary writes.
2. [GameSettings · L285](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/GameSettings.cs#L285) — Save serializes the current preferences to settings.json separately from gameplay progress.
3. [GameRuntime · L179](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/GameFlow.cs#L179) — Initialization loads settings.
4. [GameSettings · L272](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/GameSettings.cs#L272) — Load reads JSON, creates defaults if no valid settings are available and sanitizes values.
5. [GameSettings · L431](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/GameSettings.cs#L431) — ApplyAudio maps preferences to audio output.

[Code coverage by requirement](../../Star%20Requirements/DIRECTORY.md) · [Executed checks](../../Star%20Requirements/R10-Automated%20Regression%20Tests/Tests/normal.txt)
