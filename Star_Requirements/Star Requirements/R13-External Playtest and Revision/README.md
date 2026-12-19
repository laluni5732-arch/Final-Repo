[Bounty Hunter](../../README.md) / [Star requirements](../DIRECTORY.md) / R13

# External Playtest and Revision

**75 possible points** · [Project contract](../Contract.md) · [Windows build](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/releases/tag/windows-1)

## Code review targets

| System | Code to inspect | What the code can establish |
|---|---|---|
| Encounter difficulty | [CombatCurve](../../Source/Bounties/CombatCurve.cs#L35) | How level affects boss health. |
| Tutorial timing | [Tutorial.Narrate](../../Source/Story/Tutorial.cs#L667) | When the tutorial starts a voice line. |
| Elevator controls | [CityElevatorButton](../../Source/CyberpunkCity/CityElevatorButton.cs#L8) | How a button references a stop. Scene visibility is outside this class. |
| Handling | [CityCarPhysics](../../Source/CyberpunkCity/CityCarPhysics.cs#L42) | Steering and grip parameters. |

**Evidence boundary.** Code can identify the affected systems. It cannot verify three independent playtesters, their consent, how they experienced a revision or whether they retested it. No playtest completion is claimed.

[Return to the evidence map](../DIRECTORY.md)
