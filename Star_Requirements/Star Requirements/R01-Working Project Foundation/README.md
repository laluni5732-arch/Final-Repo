[Bounty Hunter](../../README.md) / [Star requirements](../DIRECTORY.md) / R01

# Working Project Foundation

**150 possible points** · [Project contract](../Contract.md) · [Windows build](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/releases/tag/windows-1)

Launch the game, pick a hunter and follow one contract through to payment.

## How it works

```mermaid
flowchart TD
 A[Launch] --> B{Valid save?}
 B -->|Yes| C[Continue]
 B -->|No| D[New Game]
 C --> E[Choose an HSC contract]
 D --> E
 E --> F{Eligible?}
 F -->|No| G[Read clearance message]
 F -->|Yes| H[Defeat target and bring proof to police]
 H --> I[Verify deposit]
```

### Run guide

Extract **Bounty-Hunter-Windows.zip** completely. Open **games** and run **My project.exe** beside its data folder. Use the mouse or arrows to select, Enter to confirm and Esc to go back. Use a fresh profile for a new run. Starting over replaces saved progress.

| Player action | Game logic | Expected result |
|---|---|---|
| Open the menu | [MainMenuController L166](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/GameMenu/MainMenuController.cs#L166) checks the save header. | Continue is disabled without a valid record. |
| Start or resume | [GameFlow L97](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/GameMenu/GameFlow.cs#L97) sets the launch mode and loads the scene. | A new hunter starts fresh or the saved session loads. |
| Take a warrant | [BountyManager L550](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Bounties/BountyManager.cs#L550) checks account, contract state, district and level. | A locked job gives a reason. An eligible job becomes active. |
| Return proof | [BountyManager L674](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Bounties/BountyManager.cs#L674) requires a station, an open job and a body at hand or a matching proof item. | A successful deposit changes the job to Paid. A second submission fails the open-job check. |

[Recovered scripts](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/tree/d63c355/Source) support review. The editable Unity scenes and complete project are missing. Authorship cannot be inferred from decompiled files.

## Code evidence

**Build, recovered C# and runnable tests. Original project and authorship unverified.**

The harness checks the SHA-256 of Assembly-CSharp.dll before running. The recovered scripts explain the shipped logic. Individual contributions and a complete editable Unity project cannot be established by these files.

[Executable checks](../R10-Automated%20Regression%20Tests/Tests/Program.cs) · [Results](../R10-Automated%20Regression%20Tests/Tests/normal.txt) · [Test boundaries](../R10-Automated%20Regression%20Tests/Tests/../README.md#test-boundaries) · [Evidence map](../DIRECTORY.md)
