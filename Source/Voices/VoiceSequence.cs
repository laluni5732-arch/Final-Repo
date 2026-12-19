using System;
using System.Collections;
using UnityEngine;

namespace Voices;

public static class VoiceSequence
{
	public static float ReadTime(string text)
	{
		return Mathf.Clamp(1.1f + (float)(text ?? "").Length * 0.055f, 1.6f, 9f);
	}

	public static IEnumerator SayAndWait(VoiceProfile profile, string text, Transform speaker = null, string spoken = null, Func<bool> skip = null, Action<VoiceLine> started = null, float minTime = 0f, float maxLoad = 9f, float tail = 0.25f)
	{
		VoiceLine line = Voice.Say(profile, text, speaker, spoken);
		try
		{
			started?.Invoke(line);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		float t = 0f;
		float read = ReadTime(text);
		bool gaveUp = false;
		while (true)
		{
			yield return null;
			t += Time.unscaledDeltaTime;
			if (skip != null && skip())
			{
				line.Stop();
				yield break;
			}
			if (line.Loading && !line.Done && t > maxLoad)
			{
				gaveUp = true;
				line.Stop();
			}
			if (line.Done)
			{
				float num = ((line.Silent || gaveUp) ? read : minTime);
				if (t >= num)
				{
					break;
				}
			}
		}
		for (float w = 0f; w < tail; w += Time.unscaledDeltaTime)
		{
			if (skip != null && skip())
			{
				break;
			}
			yield return null;
		}
	}
}
