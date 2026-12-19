using System;
using System.Collections.Generic;

namespace Story;

[Serializable]
public class StorySaveData
{
	public int version;

	public bool introSeen;

	public bool wokeUp;

	public int tutorialStep;

	public bool tutorialDone;

	public List<string> flags = new List<string>();

	public int missionStage;

	public string ending = "";

	public List<string> memories = new List<string>();

	public string formerCharacter = "";

	public int missionIndex;

	public bool missionActive;

	public int gigsDone;
}
