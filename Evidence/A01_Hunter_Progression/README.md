[Evidence directory](../DIRECTORY.md) / A01

# Earn and spend skill points

```mermaid
flowchart TD
    N0["Gain XP"]
    N1["Cross level threshold"]
    N0 --> N1
    N2["Earn skill point"]
    N1 --> N2
    N3["Check cost and level"]
    N2 --> N3
    N4["Increase skill rank"]
    N3 --> N4
```

## From player action to game state

1. [PlayerProgress · L105](../../Project/BountyHunter/Assets/Progression/Scripts/PlayerProgress.cs#L105) — AddXp ignores nonpositive awards. Below level 50 it repeatedly deducts each threshold and grants one point per level, carrying excess XP forward.
2. [SkillsWindow · L281](../../Project/BountyHunter/Assets/Progression/Scripts/UI/SkillsWindow.cs#L281) — OnUpgrade requests a rank increase and displays the reason when it fails.
3. [PlayerProgress · L138](../../Project/BountyHunter/Assets/Progression/Scripts/PlayerProgress.cs#L138) — CheckUpgrade checks the rank cap, required level and available points in order.
4. [PlayerProgress · L148](../../Project/BountyHunter/Assets/Progression/Scripts/PlayerProgress.cs#L148) — Upgrade deducts the next rank cost, increments the rank and signals a change only after validation.

[Code coverage by requirement](../../Star%20Requirements/DIRECTORY.md) · [Executed checks](../../Star%20Requirements/R10-Automated%20Regression%20Tests/Tests/normal.txt)
