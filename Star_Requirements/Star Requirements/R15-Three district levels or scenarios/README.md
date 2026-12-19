[Bounty Hunter](../../README.md) / [Star requirements](../DIRECTORY.md) / R15

# Three distinct levels or scenarios

**100 possible points** · [Project contract](../Contract.md) · [Windows build](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/releases/tag/windows-1)

Compare three complete activities that use the same hunter and persistent state.

## How it works

```mermaid
flowchart TD
 A[Hunter session] --> B[Hospital]
 A --> C[HSC warrant]
 A --> D[Rooftop]
 B --> E[Health change and cooldown]
 C --> F[Proof and bank deposit]
 D --> G[Ending and identity]
 E --> H[Check resulting state]
 F --> H
 G --> H
```

| Scenario | Input path | Expected behavior |
|---|---|---|
| Hospital consultation | Approach the doctor injured and alive. Request a checkup through [HospitalDoctor L35](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Districts/HospitalDoctor.cs#L35). | Check health, then repeat immediately. The second response should explain the cooldown. |
| Bounty handover | Accept an eligible job through [BountyManager L550](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Bounties/BountyManager.cs#L550), defeat the target, then visit the police officer. | Without proof, payment fails. Deliver the body and check one deposit via [BountyManager L674](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Bounties/BountyManager.cs#L674). |
| Rooftop decision | Reach the finale and choose a branch through [StoryFinale L31](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Story/StoryFinale.cs#L31). | Compare both Epilogue identities and reload each save using [R03](../R03-Branching%20Story%20or%20Mission%20State/). |

The first two share [NpcDialog L92](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Districts/NpcDialog.cs#L92). The latter two interact with the economy or progression. The scenarios exercise recovery, a delivery contract and an irreversible narrative choice.

### District variation

[ZoneDefinition L76](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Districts/ZoneDefinition.cs#L76) defines fallback warrant districts **Subs** (level 1), **Slums** (12) and **Rich** (22). [CityZones L107](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Districts/CityZones.cs#L107) loads authored definitions first. Confirm the actual thresholds in the build before comparing the three. Contract-specific restrictions can still apply.

## Code evidence

**Clinic, warrant and rooftop decisions tested in isolation.**

Clinic treatment requests 35% of maximum health. At 300 seconds a second request is blocked and at 301 it succeeds. TargetDown permits a proof check while Paid blocks a duplicate claim. [Rooftop tests](../R10-Automated%20Regression%20Tests/Tests/Cases.cs) cover both ending routes. [District tests](../R10-Automated%20Regression%20Tests/Tests/Extra.cs) use the shipped fallback definitions to check the levels below and at each threshold. These cover decision logic only, without scene traversal.

[Executable checks](../R10-Automated%20Regression%20Tests/Tests/Scenarios.cs) · [Results](../R10-Automated%20Regression%20Tests/Tests/normal.txt) · [Test boundaries](../R10-Automated%20Regression%20Tests/Tests/../README.md#test-boundaries) · [Evidence map](../DIRECTORY.md)
