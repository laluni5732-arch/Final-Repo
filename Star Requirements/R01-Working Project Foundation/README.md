[Bounty Hunter](../../README.md) / [Star requirements](../DIRECTORY.md) / R01

# Working Project Foundation

**150 possible points** · [Project contract](../Contract.md) · [Windows build](https://github.com/laluni5732-arch/Final-Repo/releases/tag/v1.0.0)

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
| Open the menu | [MainMenuController L146](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/MainMenuController.cs#L146) checks the save header. | Continue is disabled without a valid record. |
| Start or resume | [GameFlow L84](../../Project/BountyHunter/Assets/MainMenu/Scripts/Runtime/GameFlow.cs#L84) sets the launch mode and loads the scene. | A new hunter starts fresh or the saved session loads. |
| Take a warrant | [BountyManager L352](../../Project/BountyHunter/Assets/Bounties/Scripts/Runtime/BountyManager.cs#L352) checks account, contract state, district and level. | A locked job gives a reason. An eligible job becomes active. |
| Return proof | [BountyManager L443](../../Project/BountyHunter/Assets/Bounties/Scripts/Runtime/BountyManager.cs#L443) requires a station, an open job and a body at hand or a matching proof item. | A successful deposit changes the job to Paid. A second submission fails the open-job check. |

[Full editable Unity project](https://github.com/laluni5732-arch/Final-Repo/releases/tag/v1.0.0) · [Original C#](../../Project/BountyHunter/Assets/) · [Editor setup](../../Project/)

The project uses co-op protocol 13. The separately published Windows player uses protocol 12. Use the same build on each computer for co-op.

## Code evidence

**Original Unity source, Windows build, run guide and tests. Individual explanations remain separate.**

The Windows test harness checks the assembly hash before running. The original project includes 333 runtime scripts and 27 Editor scripts. The team reported a full playthrough. Individual contributions require each author’s own explanation.

[Executable checks](../R10-Automated%20Regression%20Tests/Tests/Program.cs) · [Results](../R10-Automated%20Regression%20Tests/Tests/normal.txt) · [Test boundaries](../R10-Automated%20Regression%20Tests/README.md#test-boundaries) · [Evidence map](../DIRECTORY.md)
