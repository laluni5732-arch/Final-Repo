using System;
using UnityEngine;

namespace Voices;

public sealed class VoiceLine
{
	internal AudioSource _source;

	internal float _startedAt;

	public VoiceProfile Profile { get; internal set; }

	public string Text { get; internal set; }

	public Transform Speaker { get; internal set; }

	public bool Loading { get; internal set; } = true;

	public bool Playing { get; internal set; }

	public bool Done { get; internal set; }

	public bool Silent { get; internal set; }

	public float Length { get; internal set; }

	public float Time
	{
		get
		{
			if (!(_source != null) || !Playing)
			{
				return 0f;
			}
			return _source.time / Mathf.Max(0.01f, (Profile != null) ? Profile.playbackPitch : 1f);
		}
	}

	public float Level { get; internal set; }

	public event Action Ended;

	public void Stop()
	{
		Voice.Stop(this);
	}

	internal void Finish()
	{
		if (!Done)
		{
			Done = true;
			Playing = false;
			Loading = false;
			try
			{
				this.Ended?.Invoke();
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
			this.Ended = null;
		}
	}
}
