# Bounty Hunter · Unity project

**[Download the editable Unity project](https://github.com/laluni5732-arch/Final-Repo/releases/tag/v1.0.0)** · [Original scripts](BountyHunter/Assets/) · [Star requirements](../Star%20Requirements/DIRECTORY.md)

## Open in Unity Hub

1. Download **Bounty-Hunter-Unity.zip** from the release assets and extract it. The repository tree is for code review and omits large assets. Use the named ZIP for editing.
2. Install [Unity 6000.6.4f1](BountyHunter/ProjectSettings/ProjectVersion.txt) and Git. The [package manifest](BountyHunter/Packages/manifest.json) pulls Steamworks.NET from GitHub, so allow network access during first import.
3. In Unity Hub choose **Add → Add project from disk**. Select the extracted **BountyHunter** folder containing Assets, Packages and ProjectSettings.
4. Open [MainMenu.unity](BountyHunter/Assets/MainMenu/Scenes/MainMenu.unity) and press Play. Open [CyberpunkCity.unity](BountyHunter/Assets/CyberpunkCity/Scenes/CyberpunkCity.unity) to edit the city. Both are enabled in [build settings](BountyHunter/ProjectSettings/EditorBuildSettings.asset).

## Which version should I use?

| Purpose | Files | Co-op protocol |
|---|---|---|
| Edit or review | [Original Unity project](https://github.com/laluni5732-arch/Final-Repo/releases/tag/v1.0.0) | [13](BountyHunter/Assets/Coop/Scripts/CoopSession.cs#L35) |
| Play on Windows | [Windows release](https://github.com/laluni5732-arch/Final-Repo/releases/tag/v1.0.0) and [recovered code](../Source/) | [12](../Source/Coop/CoopSession.cs#L59) |

Use matching builds for multiplayer. The [join check](BountyHunter/Assets/Coop/Scripts/CoopSession.cs#L667) rejects a different protocol. Protocol 13 adds [host story synchronization](BountyHunter/Assets/Coop/Scripts/CoopMissions.cs#L23) and changes how guest contracts and district access work.

## Verification scope

The supplied project has 333 runtime and 27 Editor C# files. An external Roslyn compilation of runtime scripts against the Windows managed dependencies completed with 14 warnings and zero errors. This check excludes Editor scripts, asset import and Unity player builds. The team reported a full playthrough of the game. The published Windows player predates this Unity source.

The [comparison run](runtime-checks.txt) used the locally compiled DLL with a matching test hash. The first 25 tests exercise assembly-backed cases. The remaining 20 still use isolated Windows code excerpts. The [reproducible Windows tests](../Star%20Requirements/R10-Automated%20Regression%20Tests/) retain their original hash and fixtures.

[Unity ZIP checksum](../Release/UNITY-SHA256SUMS) · [Windows ZIP checksum](../Release/SHA256SUMS)
