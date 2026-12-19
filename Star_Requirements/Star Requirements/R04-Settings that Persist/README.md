[Bounty Hunter](../../README.md) / [Star requirements](../DIRECTORY.md) / R04

# Settings that Persist

**50 possible points** · [Project contract](../Contract.md) · [Windows build](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/releases/tag/windows-1)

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

[OptionsPanel L97](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/GameMenu/OptionsPanel.cs#L97) requests SaveIfDirty. [GameSettings L290](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/GameMenu/GameSettings.cs#L290) only writes changed preferences. [GameSettings L246](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/GameMenu/GameSettings.cs#L246) loads settings.json or creates defaults on a failed read. [GameSettings L298](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/GameMenu/GameSettings.cs#L298) clamps field of view to 50–120 and master volume to 0–100. [GameSettings L436](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/GameMenu/GameSettings.cs#L436) divides master volume by 100 unless focus muting applies.

## Code evidence

**Preference persistence, validation and default recovery passed with adapters.**

The test reloads volume 37 and field of view 80 in a fresh process. Corrupting progress leaves preferences intact. Volume 140 clamps to 100 and field of view 30 to 50. Malformed settings trigger defaults. The fixture uses the recovered audio and field-of-view clamp lines, without the Unity graphics subsystem.

[Executable checks](../R10-Automated%20Regression%20Tests/Tests/Cases.cs) · [Results](../R10-Automated%20Regression%20Tests/Tests/normal.txt) · [Test boundaries](../R10-Automated%20Regression%20Tests/Tests/../README.md#test-boundaries) · [Evidence map](../DIRECTORY.md)
