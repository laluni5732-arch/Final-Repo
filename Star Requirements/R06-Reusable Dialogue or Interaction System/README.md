[Bounty Hunter](../../README.md) / [Star requirements](../DIRECTORY.md) / R06

# Reusable Dialogue or Interaction System

**50 possible points** · [Project contract](../Contract.md) · [Windows build](https://github.com/laluni5732-arch/Final-Repo/releases/tag/v1.0.0)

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

[DialogOption L24](../../Project/BountyHunter/Assets/Districts/Scripts/UI/NpcDialog.cs#L24) holds text, an action and an optional disabled reason. [NpcDialog L71](../../Project/BountyHunter/Assets/Districts/Scripts/UI/NpcDialog.cs#L71) requests options from the NPC. [NpcDialog L144](../../Project/BountyHunter/Assets/Districts/Scripts/UI/NpcDialog.cs#L144) shows the reason instead of invoking a disabled action.

- [HospitalDoctor L208](../../Project/BountyHunter/Assets/Districts/Scripts/Facilities/FacilityStaff.cs#L208) offers a heal only when elapsed time exceeds 300 seconds. A living patient receives a heal request for 35% of maximum health.
- [PoliceOfficer L124](../../Project/BountyHunter/Assets/Districts/Scripts/Facilities/PoliceStation.cs#L124) generates choices from available contracts. [PoliceOfficer L163](../../Project/BountyHunter/Assets/Districts/Scripts/Facilities/PoliceStation.cs#L163) submits proof and rebuilds the list.

[Two sample content rows](../R10-Automated%20Regression%20Tests/Tests/options.json) demonstrate an extension in the test harness. Add a label and reply pair, then rerun R10. The game constructs options in C# and does not load this sample JSON.

## Code evidence

**Option callbacks, denial and close guards passed.**

A disabled option returns its reason without firing. An enabled one fires once and a closing panel ignores input. The [clinic test](../R10-Automated%20Regression%20Tests/Tests/Scenarios.cs) supplies a simulated clock. The [option rows](../R10-Automated%20Regression%20Tests/Tests/options.json) demonstrate reusable test content outside the production game.

[Executable checks](../R10-Automated%20Regression%20Tests/Tests/Cases.cs) · [Results](../R10-Automated%20Regression%20Tests/Tests/normal.txt) · [Test boundaries](../R10-Automated%20Regression%20Tests/README.md#test-boundaries) · [Evidence map](../DIRECTORY.md)
