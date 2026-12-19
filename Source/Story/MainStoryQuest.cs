using GameHUD;
using UnityEngine;

namespace Story;

internal sealed class MainStoryQuest : SideQuest
{
	public override string Id => "main_story";

	public override string Title
	{
		get
		{
			if (!(StoryMissions.Runner != null))
			{
				return "Main Story";
			}
			return StoryMissions.Runner.Title;
		}
	}

	public override bool Active
	{
		get
		{
			if (StoryState.TutorialDone || StoryMissions.Following)
			{
				return !string.IsNullOrEmpty(StoryMissions.Objective);
			}
			return false;
		}
	}

	public override bool Done => false;

	public override string Objective => StoryMissions.Objective;

	public override Vector3? Target => StoryMissions.ObjectiveTarget;

	public override Color Accent => new Color(1f, 0.38f, 0.5f);

	public override string Kicker
	{
		get
		{
			if (!(StoryMissions.Runner != null))
			{
				return "MAIN STORY";
			}
			return StoryMissions.Runner.Kicker;
		}
	}

	public override int Priority
	{
		get
		{
			if (!StoryMissions.Finished)
			{
				return 50;
			}
			return -1;
		}
	}
}
