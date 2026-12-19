using GameMenu;
using Story;
using Districts;

static class Cases
{
    static void Paths(string root)
    {
        DiskSave.FilePath=Path.Combine(root,"savegame.json");
        Preferences.FilePath=Path.Combine(root,"settings.json");
    }

    public static int Reload(string root)
    {
        Paths(root);
        var record=DiskSave.Peek();
        if(record==null) return 2;
        StoryState.Load(record.story);
        Preferences.Load();
        return StoryState.PlaysDaughter && StoryState.MissionStage==9 &&
            Preferences._current.masterVolume==37 && Preferences._current.fieldOfView==80 ? 0 : 3;
    }

    public static void Run(Action<string,bool> check)
    {
        EndingRoute.Choose("spare");
        check("spare dispatch selects daughter",StoryState.PlaysDaughter);
        EndingRoute.Choose("end");
        check("other choice selects ended",StoryState.Ending=="ended" && !StoryState.PlaysDaughter);
        var panel=new Panel();
        int payments=0;
        panel.Select(new DialogOption("Collect",()=>payments++,"Proof required"));
        check("disabled choice reports reason without calling action",payments==0 && panel.Reply=="Proof required");
        panel.Select(new DialogOption("Collect",()=>payments++));
        check("enabled choice fires once",payments==1);
        panel._closeAt=1;
        panel.Select(new DialogOption("Collect",()=>payments++));
        check("closing panel ignores input",payments==1);

        var root=Directory.CreateTempSubdirectory("hunter-slices-").FullName;
        try
        {
            Paths(root);
            EndingRoute.Choose("spare");
            StoryState.MissionStage=9;
            check("save snapshot to disk",DiskSave.Write(new SaveData { story=StoryState.Capture() }));
            Preferences._current=new SettingsData { masterVolume=37,fieldOfView=80 };
            Preferences.Save();
            var start=new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) {UseShellExecute=false};
            if(Path.GetFileNameWithoutExtension(Environment.ProcessPath)=="dotnet")
                start.ArgumentList.Add(typeof(Cases).Assembly.Location);
            start.ArgumentList.Add("--reload");
            start.ArgumentList.Add(root);
            using var child=System.Diagnostics.Process.Start(start)!;
            child.WaitForExit();
            check("new process reloads save and separate preferences",child.ExitCode==0);
            check("replace existing save",DiskSave.Write(new SaveData { playSeconds=42 }) && DiskSave.Peek()?.playSeconds==42);
            DiskSave.ClearCache();
            File.WriteAllText(DiskSave.FilePath,"{");
            check("malformed save rejected",DiskSave.Peek()==null);
            File.WriteAllText(DiskSave.FilePath,"{\"version\":0}");
            check("version zero file rejected",DiskSave.Peek()==null);
            Preferences.Load();
            check("invalid progress leaves settings intact",Preferences._current.masterVolume==37);
            Preferences._current.masterVolume=140;
            Preferences._current.fieldOfView=30;
            Preferences.Save();
            Preferences.Load();
            check("volume and field of view clamp on load",Preferences._current.masterVolume==100 && Preferences._current.fieldOfView==50);
            File.WriteAllText(Preferences.FilePath,"{");
            Preferences.Load();
            check("malformed preferences restore defaults",Preferences._current.masterVolume==new SettingsData().masterVolume && Debug.Warnings>=2);
        }
        finally { Directory.Delete(root,true); }
    }
}
