using Story;
using Districts;
using System.Security.Cryptography;
using System.Text.Json;

if (args.Length==2 && args[0]=="--reload") return Cases.Reload(args[1]);
if (args.Length==2 && args[0]=="--read-snapshot") return Restart.Read(args[1]);
var digest = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(StoryState).Assembly.Location)));
Console.WriteLine("Assembly-CSharp SHA256 " + digest);
if (digest != "562E81875C82B78DC39EFD24DAC932DEA52DA0747C4F0A0A3805DB145A675D0F")
    throw new InvalidOperationException("Unexpected build. Review the new DLL before changing the pinned hash.");
int failures = 0, checks = 0;
void Check(string name, bool result)
{
    checks++;
    if (!result) failures++;
    Console.WriteLine((result ? "PASS " : "FAIL ") + name);
}
foreach (string ending in new[] { "ended", "spared" })
{
    StoryState.Load(null, true);
    StoryState.Ending = ending;
    StoryState.MissionStage = 9;
    StoryState.SetFlag("roof");
    StoryState.AddMemory("case");
    var saved = StoryState.Capture();
    StoryState.Load(null, true);
    Check(ending + " clears live state", !StoryState.HasFlag("roof") && !StoryState.HasMemory("case") && StoryState.Ending == "");
    if (args.Contains("--inject") && ending == "spared") saved.ending = "";
    StoryState.Load(saved);
    Check(ending + " restores branch", StoryState.Ending == ending && StoryState.PlaysDaughter == (ending == "spared"));
    Check(ending + " restores stage and collections", StoryState.MissionStage == 9 && StoryState.HasFlag("roof") && StoryState.HasMemory("case"));
}
StoryState.Load(new StorySaveData { version=2, missionStage=-1, missionIndex=-3, gigsDone=-1, ending=null });
Check("negative counters clamp to zero", StoryState.MissionStage==0 && StoryState.MissionIndex==0 && StoryState.GigsDone==0);
Check("null ending defaults safely", StoryState.Ending=="" && !StoryState.PlaysDaughter);
StoryState.Load(new StorySaveData { version=0, ending="spared", missionStage=9 }, true);
Check("version zero rejects stale story data", !StoryState.PlaysDaughter && StoryState.MissionStage==0 && !StoryState.TutorialDone);
StoryState.AddMemory("case");
StoryState.AddMemory("case");
StoryState.AddMemory("");
Check("duplicate and empty memories ignored", StoryState.AllMemories.Count()==1);

// A content-only extension exercises the same option class used by the hospital and police.
string reply = "";
foreach (var row in JsonSerializer.Deserialize<string[][]>(File.ReadAllText("options.json")))
{
    var option = new DialogOption(row[0], () => reply = row[1]);
    option.act();
    Check("dialogue callback for " + option.text, reply == row[1] && option.disabledReason == null);
}
Restart.Run(Check);
Extra.Run(Check);
Cases.Run(Check);
Scenarios.Run(Check);
Console.WriteLine($"{checks-failures}/{checks} passed");
return failures == 0 ? 0 : 1;
