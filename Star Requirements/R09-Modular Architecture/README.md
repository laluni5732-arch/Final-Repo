[Bounty Hunter](../../README.md) / [Star requirements](../DIRECTORY.md) / R09

# Modular Architecture

**75 possible points** · [Project contract](../Contract.md) · [Windows build](https://github.com/laluni5732-arch/Final-Repo/releases/tag/v1.0.0)

A gameplay feature can change the options it supplies while the shared dialogue panel stays the same.

## How it works

```mermaid
classDiagram
 HospitalDoctor --> DialogOption : builds
 PoliceOfficer --> DialogOption : builds
 NpcDialog --> DialogOption : renders and invokes
 PoliceOfficer --> BountyManager : submits proof
 BountyManager --> Bank : deposits reward
 BountyManager --> PlayerInventory : consumes proof
 GameFlow --> SaveSystem : writes session
 SaveSystem --> StoryState : captures and restores
```

| Responsibility | Code boundary |
|---|---|
| Build choices | [HospitalDoctor L208](../../Project/BountyHunter/Assets/Districts/Scripts/Facilities/FacilityStaff.cs#L208) owns the cooldown. [PoliceOfficer L124](../../Project/BountyHunter/Assets/Districts/Scripts/Facilities/PoliceStation.cs#L124) owns the contract choices. |
| Display choices | [NpcDialog L117](../../Project/BountyHunter/Assets/Districts/Scripts/UI/NpcDialog.cs#L117) renders records without calculating healing or payment. |
| Settle a claim | [BountyManager L460](../../Project/BountyHunter/Assets/Bounties/Scripts/Runtime/BountyManager.cs#L460) checks proof and applies the reward. |
| Persist progress | [GameFlow L129](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/GameFlow.cs#L129) coordinates the save. [SaveSystem L218](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/SaveSystem.cs#L218) requests the story snapshot. |

### Isolated change

The test harness constructs a second choice about payment from [options.json](../R10-Automated%20Regression%20Tests/Tests/options.json) using the existing DialogOption constructor. Both choices use the same callback loop. The game assembly stays byte-for-byte unchanged.

## Code evidence

**Shared dialogue code exercised with two independent callers.**

The clinic fixture adds a time-dependent action without changing the shared panel. Compare its Visit method with the separate Collect callback in [Cases.cs](../R10-Automated%20Regression%20Tests/Tests/Cases.cs). Both call the same recovered Pick method. This change is confined to the harness. A shipped gameplay revision is unverified.

[Executable checks](../R10-Automated%20Regression%20Tests/Tests/Scenarios.cs) · [Results](../R10-Automated%20Regression%20Tests/Tests/normal.txt) · [Test boundaries](../R10-Automated%20Regression%20Tests/README.md#test-boundaries) · [Evidence map](../DIRECTORY.md)
