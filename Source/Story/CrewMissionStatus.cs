namespace Story;

public struct CrewMissionStatus
{
	public int token;

	public int step;

	public bool stepStarted;

	public bool allDone;

	public bool finale;

	public int used;

	public string objective;

	public bool SameAs(CrewMissionStatus o)
	{
		if (token == o.token && step == o.step && stepStarted == o.stepStarted && allDone == o.allDone && finale == o.finale && used == o.used)
		{
			return objective == o.objective;
		}
		return false;
	}
}
