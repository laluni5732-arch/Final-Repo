[Bounty Hunter](../../README.md) / [Star requirements](../DIRECTORY.md) / R09

# Modular Architecture

**75 possible points** · [Project contract](../Contract.md) · [Windows build](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/releases/tag/windows-1)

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
| Build choices | [HospitalDoctor L35](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Districts/HospitalDoctor.cs#L35) owns the cooldown. [PoliceOfficer L199](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Districts/PoliceOfficer.cs#L199) owns the contract choices. |
| Display choices | [NpcDialog L146](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Districts/NpcDialog.cs#L146) renders records without calculating healing or payment. |
| Settle a claim | [BountyManager L695](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Bounties/BountyManager.cs#L695) checks proof and applies the reward. |
| Persist progress | [GameFlow L148](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/GameMenu/GameFlow.cs#L148) coordinates the save. [SaveSystem L213](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/GameMenu/SaveSystem.cs#L213) requests the story snapshot. |

### Isolated change

The test harness constructs a second choice about payment from [options.json](../R10-Automated%20Regression%20Tests/Tests/options.json) using the existing DialogOption constructor. Both choices use the same callback loop. The game assembly stays byte-for-byte unchanged.

## Code evidence

**Shared dialogue code exercised with two independent callers.**

The clinic fixture adds a time-dependent action without changing the shared panel. Compare its Visit method with the separate Collect callback in [Cases.cs](../R10-Automated%20Regression%20Tests/Tests/Cases.cs). Both call the same recovered Pick method. This change is confined to the harness. A shipped gameplay revision is unverified.

[Executable checks](../R10-Automated%20Regression%20Tests/Tests/Scenarios.cs) · [Results](../R10-Automated%20Regression%20Tests/Tests/normal.txt) · [Test boundaries](../R10-Automated%20Regression%20Tests/Tests/../README.md#test-boundaries) · [Evidence map](../DIRECTORY.md)
