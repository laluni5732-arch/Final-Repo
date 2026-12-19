using System.Diagnostics;
using System.Text.Json;
using Story;
using GameMenu;

static class Restart
{
    // Isolate process state and avoid touching any Unity player saves.
    static readonly JsonSerializerOptions Json = new() { IncludeFields = true };
    public static int Read(string folder)
    {
        var data = JsonSerializer.Deserialize<StorySaveData>(File.ReadAllText(Path.Combine(folder,"story.json")),Json);
        StoryState.Load(data);
        if (!StoryState.PlaysDaughter || StoryState.MissionStage != 9 || !StoryState.HasMemory("case")) return 2;
        var settings = JsonSerializer.Deserialize<SettingsData>(File.ReadAllText(Path.Combine(folder,"settings.json")), Json);
        return settings.masterVolume == 37 && settings.fieldOfView == 80 ? 0 : 3;
    }

    public static void Run(Action<string,bool> check)
    {
        var folder = Directory.CreateTempSubdirectory("hunter-test-").FullName;
        try
        {
            SaveSystem.PathOverride = Path.Combine(folder,"missing.json");
            check("missing save returns no record", SaveSystem.Peek()==null);
            StoryState.Load(null,true);
            StoryState.Ending = "spared";
            StoryState.MissionStage = 9;
            StoryState.AddMemory("case");
            File.WriteAllText(Path.Combine(folder,"story.json"),JsonSerializer.Serialize(StoryState.Capture(),Json));
            var settings = new SettingsData { masterVolume=37, fieldOfView=80 };
            File.WriteAllText(Path.Combine(folder,"settings.json"),JsonSerializer.Serialize(settings,Json));
            var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute=false };
            if (Path.GetFileNameWithoutExtension(Environment.ProcessPath)=="dotnet")
                start.ArgumentList.Add(typeof(Restart).Assembly.Location);
            start.ArgumentList.Add("--read-snapshot");
            start.ArgumentList.Add(folder);
            using var child = Process.Start(start)!;
            child.WaitForExit();
            check("fresh process restores story and independent settings fields via test JSON",child.ExitCode==0);
        }
        finally
        {
            SaveSystem.PathOverride=null;
            Directory.Delete(folder,true);
        }
    }
}
