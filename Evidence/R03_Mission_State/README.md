[Evidence directory](../DIRECTORY.md) / R03

# Accept a bounty and collect payment

```mermaid
flowchart TD
    N0["Choose HSC contract"]
    N1["Check eligibility"]
    N0 --> N1
    N2["Activate contract"]
    N1 --> N2
    N3["Present proof at station"]
    N2 --> N3
    N4["Deposit payout and mark Paid"]
    N3 --> N4
```

## From player action to game state

1. [HSCApp · L454](../../Project/BountyHunter/Assets/Bounties/Scripts/App/HSCApp.Pages.cs#L454) — The HSC interface calls Accept for the selected subject.
2. [BountyManager · L165](../../Project/BountyHunter/Assets/Bounties/Scripts/Runtime/BountyManager.cs#L165) — CanAccept allows new and abandoned contracts. A paid job must be repeatable to reopen.
3. [BountyManager · L352](../../Project/BountyHunter/Assets/Bounties/Scripts/Runtime/BountyManager.cs#L352) — Accept checks the account, current state, district access and level. A failed check returns a reason before activating the record.
4. [ContractState · L9](../../Project/BountyHunter/Assets/Bounties/Scripts/Data/BountyDefinition.cs#L9) — The record distinguishes None, Active, TargetDown, Paid and Abandoned.
5. [PoliceOfficer · L290](../../Project/BountyHunter/Assets/Districts/Scripts/Facilities/PoliceStation.cs#L290) — The desk supplies the body and sets atStation to true.
6. [BountyManager · L453](../../Project/BountyHunter/Assets/Bounties/Scripts/Runtime/BountyManager.cs#L453) — Only Active and TargetDown qualify. The game checks for a body at hand or consumes one proof item. A body left in the trunk can trigger a reminder.
7. [BountyManager · L472](../../Project/BountyHunter/Assets/Bounties/Scripts/Runtime/BountyManager.cs#L472) — The bank receives the adjusted reward. The record changes to Paid and the claim count rises. Paid fails the open-contract check on a second submission.

[Code coverage by requirement](../../Star%20Requirements/DIRECTORY.md) · [Executed checks](../../Star%20Requirements/R10-Automated%20Regression%20Tests/Tests/normal.txt)
