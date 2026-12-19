[Bounty Hunter](../../README.md) / [Star requirements](../DIRECTORY.md) / R03

# Branching Story or Mission State

**75 possible points** · [Project contract](../Contract.md) · [Windows build](https://github.com/laluni5732-arch/Final-Repo/releases/tag/v1.0.0)

The rooftop choice produces two different playable outcomes even though both reach the Epilogue. **Ending spoilers follow.**

## How it works

```mermaid
flowchart TD
 A[Rooftop choice] --> B{Choice equals spare?}
 B -->|Yes| C[Record spared and previous hunter]
 B -->|No| D[Record ended and award XP]
 C --> E[Reset progression and request daughter character]
 D --> F[Deposit if account exists]
 E --> G[Epilogue]
 F --> G
 G --> H[Save and reload ending]
```

[StoryFinale L37](../../Project/BountyHunter/Assets/Story/Scripts/Missions/StoryFinale.cs#L37) routes the choice. The paths differ in both identity and progression.

| Path | State change | Player-facing outcome |
|---|---|---|
| [StoryFinale L55](../../Project/BountyHunter/Assets/Story/Scripts/Missions/StoryFinale.cs#L55) End | Sets `ended`, awards 4,000 XP and deposits 25,000 if an account exists. | The hunter receives the “her” chip and THE STORY GOES ON message. |
| [StoryFinale L70](../../Project/BountyHunter/Assets/Story/Scripts/Missions/StoryFinale.cs#L70) Spare | Sets `spared`, remembers the previous character and resets the level to 1, XP and skill points to 0. | Switches to the daughter if the actor and definition exist. Missing assets leave the father active despite the saved flag. |

[StoryState L59](../../Project/BountyHunter/Assets/Story/Scripts/StoryState.cs#L59) derives PlaysDaughter from the ending. [StoryState L131](../../Project/BountyHunter/Assets/Story/Scripts/StoryState.cs#L131) captures it and [StoryState L173](../../Project/BountyHunter/Assets/Story/Scripts/StoryState.cs#L173) restores it.

## Code evidence

**Choice routing and persistence passed. Rewards traced in source.**

The recovered conditional sends spare to the spared assignment and end to ended. The shipped PlaysDaughter property distinguishes them. [Round-trip tests](../R10-Automated%20Regression%20Tests/Tests/Program.cs) check both flags after reload. Cinematics, payouts and actor replacement are source traces only.

[Executable checks](../R10-Automated%20Regression%20Tests/Tests/Cases.cs) · [Results](../R10-Automated%20Regression%20Tests/Tests/normal.txt) · [Test boundaries](../R10-Automated%20Regression%20Tests/README.md#test-boundaries) · [Evidence map](../DIRECTORY.md)
