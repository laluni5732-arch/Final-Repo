[Bounty Hunter](../../README.md) / [Star requirements](../DIRECTORY.md) / R03

# Branching Story or Mission State

**75 possible points** · [Project contract](../Contract.md) · [Windows build](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/releases/tag/windows-1)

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

[StoryFinale L31](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Story/StoryFinale.cs#L31) routes the choice. The paths differ in both identity and progression.

| Path | State change | Player-facing outcome |
|---|---|---|
| [StoryFinale L57](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Story/StoryFinale.cs#L57) End | Sets `ended`, awards 4,000 XP and deposits 25,000 if an account exists. | The hunter receives the “her” chip and THE STORY GOES ON message. |
| [StoryFinale L79](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Story/StoryFinale.cs#L79) Spare | Sets `spared`, remembers the previous character and resets the level to 1, XP and skill points to 0. | Switches to the daughter if the actor and definition exist. Missing assets leave the father active despite the saved flag. |

[StoryState L33](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Story/StoryState.cs#L33) derives PlaysDaughter from the ending. [StoryState L97](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Story/StoryState.cs#L97) captures it and [StoryState L149](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Story/StoryState.cs#L149) restores it.

## Code evidence

**Choice routing and persistence passed. Rewards traced in source.**

The recovered conditional sends spare to the spared assignment and end to ended. The shipped PlaysDaughter property distinguishes them. [Round-trip tests](../R10-Automated%20Regression%20Tests/Tests/Program.cs) check both flags after reload. Cinematics, payouts and actor replacement are source traces only.

[Executable checks](../R10-Automated%20Regression%20Tests/Tests/Cases.cs) · [Results](../R10-Automated%20Regression%20Tests/Tests/normal.txt) · [Test boundaries](../R10-Automated%20Regression%20Tests/Tests/../README.md#test-boundaries) · [Evidence map](../DIRECTORY.md)
