using UnityEngine;

namespace GameHUD;

public abstract class SideQuest
{
	public abstract string Id { get; }

	public abstract string Title { get; }

	public abstract bool Active { get; }

	public abstract bool Done { get; }

	public abstract string Objective { get; }

	public virtual Vector3? Target => null;

	public virtual Color Accent => new Color(1f, 0.78f, 0.25f);

	public virtual string Kicker => "SIDE QUEST";

	public virtual int Priority => 0;

	public virtual bool Large => false;
}
