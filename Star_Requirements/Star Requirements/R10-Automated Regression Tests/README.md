[Bounty Hunter](../../README.md) / [Star requirements](../DIRECTORY.md) / R10

# Automated Regression Tests

**75 possible points** · [Project contract](../Contract.md) · [Windows build](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/releases/tag/windows-1)

Run regression checks against the compiled Windows game assembly without launching Unity.

## How it works

```mermaid
flowchart TD
 A[Check assembly hash] --> B[Capture both endings]
 B --> C{Inject loss of spared ending?}
 C -->|No| D[Restore unchanged data]
 C -->|Yes| E[Clear saved ending]
 D --> F[Compare restored state]
 E --> F
 F --> G[Check boundaries and callbacks]
 G --> H[Return nonzero on failure]
```

[Test source](Tests/Program.cs) · [Inventory and district tests](Tests/Extra.cs) · [Restart test](Tests/Restart.cs) · [Project](Tests/Tests.csproj) · [Normal log](Tests/normal.txt) · [Injected failure log](Tests/injected.txt)

| Case | Input | Assertion |
|---|---|---|
| Normal | Two endings at Epilogue | Reload preserves ending, identity flag, stage, memory and story flag. |
| Boundary | Negative counters, duplicate and empty memories | Counters stop at zero. Exactly one valid memory remains. |
| Invalid | Null ending or version zero | No stale daughter state survives. |
| Interaction | Two [sample options](Tests/options.json) | Each callback produces the corresponding reply. |
| Inventory | Eight units in a ten-unit stack, five incoming units | Keep three outside the stack. Refuse overflow and remove only existing units. |
| Districts | Subs, Slums and Rich fallback definitions | Deny below the required level and admit at the exact threshold. |
| Restart | Saved story and independent settings fields | Read both in a fresh helper process. Reject a missing save path. |
| Known fault | Clear the spared ending between capture and load | The spared branch assertion fails. |

The injected fault simulates a lost field in memory. It does not modify a player save or establish a defect in the released game.

## Test boundaries

The first 25 checks use the compiled assembly, managed fixtures and a test serializer. The final 20 exercise selected recovered C# branches with test adapters. [Cases.cs](Tests/Cases.cs) covers ending selection, dialogue guards, disk writes, invalid saves and settings. [Scenarios.cs](Tests/Scenarios.cs) tests the clinic clock and warrant states.

[extract.py](Tests/extract.py) copies line ranges from Source into [Slices.cs](Tests/Slices.cs) using [Adapters.template](Tests/Adapters.template). Run `python extract.py` in Tests and compare the generated file with Git to audit the excerpts. The generated file is included for builds without Python. Temporary paths, System.Text.Json, a simulated clock, test callbacks and a patient stand-in replace engine services. These checks do not run a Unity scene or modify personal saves.

## Verification

**45/45 passed. The injected failure produced 44/45 and exit code 1.**

Install the .NET 8 SDK and extract the linked game ZIP. Open PowerShell in this folder’s Tests directory. Set the first line to the actual extracted path.

```powershell
$managed = (Resolve-Path 'C:\Games\games\My project_Data\Managed').Path
dotnet build "-p:Managed=$managed"
dotnet bin/Debug/net8.0/Tests.dll
dotnet bin/Debug/net8.0/Tests.dll --inject
```

The ordinary run must exit 0. The final command should exit 1 with **FAIL spared restores branch**. The harness calls [StoryState L97](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Story/StoryState.cs#L97) and [StoryState L117](https://github.com/Ohio-Rizz/Bounty-Hunter-Game---Personal-/blob/d63c3554f05b1d44c9647633f69061de3ba4fb23/Source/Story/StoryState.cs#L117) directly. The harness uses its own temporary JSON files. Unity’s save writer, UI and cinematics still require a Windows run.

[Return to the evidence map](../DIRECTORY.md)
