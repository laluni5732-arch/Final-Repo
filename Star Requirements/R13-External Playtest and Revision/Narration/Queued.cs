// Isolated candidate. Tick on active tutorial frames, Cancel on skip or guide disable.
class Queued
{
    public readonly Audio Audio = new();
    readonly Queue<string> waiting = new();

    public void Send(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return;
        waiting.Enqueue(line);
        Tick();
    }

    public void Tick()
    {
        if (Audio.Current is { Done:false }) return;
        if (waiting.TryDequeue(out var next)) Audio.Say(0,next);
    }

    public void Cancel()
    {
        waiting.Clear();
        if (Audio.Current is { Done:false }) Audio.Current.Stop();
    }
}
