[Bounty Hunter](../../README.md) / [Star requirements](../DIRECTORY.md) / R06

# Reusable Dialogue or Interaction System

**50 possible points** · [Project contract](../Contract.md) · [Windows build](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/releases/tag/windows-1)

The doctor and police desk supply different choices to the same dialogue panel.

## How it works

```mermaid
flowchart TD
 A[Doctor] --> C[Build option list]
 B[Police officer] --> C
 C --> D{Disabled reason present?}
 D -->|Yes| E[Show reason]
 D -->|No| F[Invoke callback]
 F --> G[Refresh available options]
```

[DialogOption L13](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Districts/DialogOption.cs#L13) holds text, an action and an optional disabled reason. [NpcDialog L92](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Districts/NpcDialog.cs#L92) requests options from the NPC. [NpcDialog L192](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Districts/NpcDialog.cs#L192) shows the reason instead of invoking a disabled action.

- [HospitalDoctor L35](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Districts/HospitalDoctor.cs#L35) offers a heal only when elapsed time exceeds 300 seconds. A living patient receives a heal request for 35% of maximum health.
- [PoliceOfficer L199](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Districts/PoliceOfficer.cs#L199) generates choices from available contracts. [PoliceOfficer L270](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Districts/PoliceOfficer.cs#L270) submits proof and rebuilds the list.

[Two sample content rows](../R10-Automated%20Regression%20Tests/Tests/options.json) demonstrate an extension in the test harness. Add a label and reply pair, then rerun R10. The game constructs options in C# and does not load this sample JSON.

## Code evidence

**Option callbacks, denial and close guards passed.**

A disabled option returns its reason without firing. An enabled one fires once and a closing panel ignores input. The [clinic test](../R10-Automated%20Regression%20Tests/Tests/Scenarios.cs) supplies a simulated clock. The [option rows](../R10-Automated%20Regression%20Tests/Tests/options.json) demonstrate reusable test content outside the production game.

[Executable checks](../R10-Automated%20Regression%20Tests/Tests/Cases.cs) · [Results](../R10-Automated%20Regression%20Tests/Tests/normal.txt) · [Test boundaries](../R10-Automated%20Regression%20Tests/Tests/../README.md#test-boundaries) · [Evidence map](../DIRECTORY.md)
