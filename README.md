<!-- bounty-hunter-7c00d46 -->
[Play on itch.io](https://laluni5732-arch.itch.io/bounty-hunter)

# Bounty Hunter

Choose a hunter in Helix City, take HSC contracts and deliver wanted targets to the police desk. Bank the reward and spend skill points as you level up.

**[Windows release](https://github.com/laluni5732-arch/Final-Repo/releases/tag/v1.0.0)** · **[Star requirements](Star%20Requirements/DIRECTORY.md)** · [Gameplay guides](Evidence/DIRECTORY.md) · [Original C#](Project/BountyHunter/Assets/) · [Build details](Project/)

## Open the Unity project

**[Download Bounty-Hunter-Unity.zip](https://github.com/laluni5732-arch/Final-Repo/releases/tag/v1.0.0)** and extract it. In Unity Hub, add the **BountyHunter** folder with Unity **6000.6.4f1**. [Editor setup and version notes](Project/)

## Start playing

Extract **Bounty-Hunter-Windows.zip** completely. Open **games** and run **My project.exe** alongside its data folder. Use the mouse or arrow keys to select, Enter to confirm and Esc to go back. Choose **Continue** to keep a saved hunter. Starting a new run replaces prior progress.

## Star requirements

Select a requirement to see the game logic, linked C# and test coverage. The [test suite](Star%20Requirements/R10-Automated%20Regression%20Tests/) uses the Windows assembly and recovered C#. All 45 checks passed. The first 25 exercise assembly-backed cases. The other 20 use isolated recovered code with test adapters.

| ID | Requirement | Possible points | Evidence status |
|---|---|---:|---|
| [R01](Star%20Requirements/R01-Working%20Project%20Foundation/README.md) | Working Project Foundation | 150 | Original Unity source, Windows build, run guide and tests. Individual explanations remain separate. |
| [R02](Star%20Requirements/R02-Save%20and%20Restore%20Progress/README.md) | Save and Restore Progress | 50 | Fresh-process restore, overwrite and invalid-file checks passed with adapters. |
| [R03](Star%20Requirements/R03-Branching%20Story%20or%20Mission%20State/README.md) | Branching Story or Mission State | 75 | Choice routing and persistence passed. Rewards traced in source. |
| [R04](Star%20Requirements/R04-Settings%20that%20Persist/README.md) | Settings that Persist | 50 | Preference persistence, validation and default recovery passed with adapters. |
| [R05](Star%20Requirements/R05-Inventory%20or%20Structured%20Collection/README.md) | Inventory or Structured Collection | 75 | Five inventory checks passed, including overflow and empty removal. |
| [R06](Star%20Requirements/R06-Reusable%20Dialogue%20or%20Interaction%20System/README.md) | Reusable Dialogue or Interaction System | 50 | Option callbacks, denial and close guards passed. |
| [R09](Star%20Requirements/R09-Modular%20Architecture/README.md) | Modular Architecture | 75 | Shared dialogue code exercised with two independent callers. |
| [R10](Star%20Requirements/R10-Automated%20Regression%20Tests/README.md) | Automated Regression Tests | 75 | 45/45 passed. The injected run detected one deliberately lost ending. |
| [R13](Star%20Requirements/R13-External%20Playtest%20and%20Revision/README.md) | External Playtest and Revision | 75 | Team confirmed consent from all three testers. A team member and a tester verified the van fix. |
| [R15](Star%20Requirements/R15-Three%20district%20levels%20or%20scenarios/README.md) | Three distinct levels or scenarios | 100 | Clinic, warrant and rooftop decisions tested in isolation. |

## Follow a contract through the code

[Accept a bounty](Evidence/R03_Mission_State/) → [manage inventory](Evidence/R05_Inventory_Or_Structured_Collection/) → [upgrade your hunter](Evidence/A01_Hunter_Progression/) → [save and resume](Evidence/R02_Save_And_Restore_Progress/).

Use the named ZIP on each release. GitHub’s automatic source archives omit large Unity assets. The Windows player uses co-op protocol 12 and the editable project uses 13. Both players must use matching builds. See [release notes](Release/).


---

# Final-Repo
https://docs.google.com/document/d/1Vf7r-NiWuOBsf131htcsGUWIZeNAoWg5MU1Ih-9pJpc/edit?tab=t.0
https://drive.google.com/drive/folders/1cE0B49nDB3_yhfKz2OS7cNiFldQlIXgr?usp=drive_link

