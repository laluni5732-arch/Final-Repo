static void Verify(bool ok,string label)
{
    if (!ok) throw new Exception(label);
    Console.WriteLine("PASS " + label);
}
var original = new Baseline();
original.Send("Move");
original.Send("Interact");
Verify(original.Voice.Interruptions==1,"baseline reproduces one interrupted prompt");
var revised = new Queued();
revised.Send("Move");
revised.Send("Interact");
revised.Send("Inventory");
revised.Tick();
Verify(revised.Audio.Started.SequenceEqual(new[]{"Move"}),"rapid inputs wait behind the current prompt");
revised.Audio.Current.Done=true;
revised.Tick();
revised.Audio.Current.Done=true;
revised.Tick();
Verify(revised.Audio.Started.SequenceEqual(new[]{"Move","Interact","Inventory"}) && revised.Audio.Interruptions==0,"all three prompts start in order without interruption");
revised.Send("Drive");
revised.Cancel();
revised.Tick();
Verify(revised.Audio.Started.Count==3 && revised.Audio.Interruptions==1,"explicit skip stops speech and discards waiting prompts");

class Line(Audio audio)
{
    public bool Done;
    public void Stop() { if(!Done) audio.Interruptions++; Done=true; }
}
class Audio
{
    public int Interruptions;
    public List<string> Started = new();
    public Line Current;
    public Line Say(int speaker,string line)
    {
        Started.Add(line);
        return Current=new Line(this);
    }
}
class Baseline
{
    public Audio Voice = new();
    Line _narration;
    bool GuideOn=true;
    static class VoiceCast { public const int System=0; }
    static class Debug { public static void LogException(Exception e) => throw e; }
    public void Send(string text) => Narrate(text);
    // Unmodified recovered method, Tutorial.cs lines 667–686, with fake audio.
	private void Narrate(string line)
	{
		if (_narration != null && !_narration.Done)
		{
			_narration.Stop();
		}
		_narration = null;
		if (string.IsNullOrEmpty(line) || !GuideOn)
		{
			return;
		}
		try
		{
			_narration = Voice.Say(VoiceCast.System, line);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}
}
