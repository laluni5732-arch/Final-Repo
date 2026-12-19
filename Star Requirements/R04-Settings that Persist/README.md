[Bounty Hunter](../../README.md) / [Star requirements](../DIRECTORY.md) / R04

# Settings that Persist

**50 possible points** · [Project contract](../Contract.md) · [Windows build](https://github.com/laluni5732-arch/Final-Repo/releases/tag/v1.0.0)

Keep display and audio preferences separate from mission progress.

## How it works

```mermaid
flowchart LR
 A[Edit options] --> B{Dirty?}
 B -->|No| C[Skip write]
 B -->|Yes| D[Save settings.json]
 D --> E[Reload and sanitize]
 E --> F[Apply preferences]
```

[OptionsPanel L71](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/OptionsPanel.cs#L71) requests SaveIfDirty. [GameSettings L298](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/GameSettings.cs#L298) only writes changed preferences. [GameSettings L272](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/GameSettings.cs#L272) loads settings.json or creates defaults on a failed read. [GameSettings L303](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/GameSettings.cs#L303) clamps field of view to 50–120 and master volume to 0–100. [GameSettings L431](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/GameSettings.cs#L431) divides master volume by 100 unless focus muting applies.

## Code evidence

**Preference persistence, validation and default recovery passed with adapters.**

The test reloads volume 37 and field of view 80 in a fresh process. Corrupting progress leaves preferences intact. Volume 140 clamps to 100 and field of view 30 to 50. Malformed settings trigger defaults. The fixture uses the recovered audio and field-of-view clamp lines, without the Unity graphics subsystem.

[Executable checks](../R10-Automated%20Regression%20Tests/Tests/Cases.cs) · [Results](../R10-Automated%20Regression%20Tests/Tests/normal.txt) · [Test boundaries](../R10-Automated%20Regression%20Tests/README.md#test-boundaries) · [Evidence map](../DIRECTORY.md)
