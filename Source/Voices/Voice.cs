using System;
using System.Collections.Generic;
using UnityEngine;

namespace Voices;

public static class Voice
{
	private sealed class Runner : MonoBehaviour
	{
		private readonly List<(float at, Action act)> _delayed = new List<(float, Action)>();

		public void Delay(float seconds, Action act)
		{
			_delayed.Add((Time.unscaledTime + seconds, act));
		}

		private void Update()
		{
			for (int num = _delayed.Count - 1; num >= 0; num--)
			{
				if (!(Time.unscaledTime < _delayed[num].at))
				{
					Action item = _delayed[num].act;
					_delayed.RemoveAt(num);
					try
					{
						item?.Invoke();
					}
					catch (Exception exception)
					{
						Debug.LogException(exception);
					}
				}
			}
			for (int num2 = _active.Count - 1; num2 >= 0; num2--)
			{
				VoiceLine voiceLine = _active[num2];
				if (voiceLine.Done)
				{
					_active.RemoveAt(num2);
				}
				else if (voiceLine.Playing)
				{
					AudioSource source = voiceLine._source;
					if (source == null || (voiceLine.Speaker == null && source.spatialBlend > 0f) || (!source.isPlaying && !AudioListener.pause && Time.unscaledTime - voiceLine._startedAt > 0.1f))
					{
						Release(voiceLine);
						_active.RemoveAt(num2);
						voiceLine.Finish();
					}
					else
					{
						source.volume = Mathf.Clamp01(Volume * ((voiceLine.Profile != null) ? voiceLine.Profile.volume : 1f));
						source.GetOutputData(_probe, 0);
						float num3 = 0f;
						for (int i = 0; i < _probe.Length; i++)
						{
							num3 += _probe[i] * _probe[i];
						}
						voiceLine.Level = Mathf.Clamp01(Mathf.Sqrt(num3 / (float)_probe.Length) * 6f);
					}
				}
			}
		}
	}

	public static float Volume = 1f;

	public static bool Muted;

	private static readonly List<VoiceLine> _active = new List<VoiceLine>();

	private static readonly Stack<AudioSource> _pool = new Stack<AudioSource>();

	private static Runner _runner;

	private static readonly float[] _probe = new float[256];

	public static IReadOnlyList<VoiceLine> Active => _active;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_active.Clear();
		_pool.Clear();
		_runner = null;
		Muted = false;
	}

	public static VoiceLine Say(VoiceProfile profile, string text, Transform speaker = null, string spokenOverride = null, float delay = 0f)
	{
		VoiceLine line = new VoiceLine
		{
			Profile = (profile ?? VoiceCast.Narrator),
			Text = (text ?? ""),
			Speaker = speaker
		};
		string text2 = VoiceBank.Spoken(string.IsNullOrEmpty(spokenOverride) ? text : spokenOverride);
		if (Muted || string.IsNullOrWhiteSpace(text2))
		{
			line.Silent = true;
			line.Finish();
			return line;
		}
		EnsureRunner();
		_active.Add(line);
		VoiceBank.Get(line.Profile, text2, delegate(AudioClip clip)
		{
			if (!line.Done)
			{
				if (clip == null)
				{
					line.Silent = true;
					_active.Remove(line);
					line.Finish();
				}
				else if (delay > 0f)
				{
					_runner.Delay(delay, delegate
					{
						Play(line, clip);
					});
				}
				else
				{
					Play(line, clip);
				}
			}
		});
		return line;
	}

	public static void Stop(VoiceLine line)
	{
		if (line != null && !line.Done)
		{
			Release(line);
			_active.Remove(line);
			line.Finish();
		}
	}

	public static void StopSpeaker(Transform speaker)
	{
		if (speaker == null)
		{
			return;
		}
		for (int num = _active.Count - 1; num >= 0; num--)
		{
			if (_active[num].Speaker == speaker)
			{
				Stop(_active[num]);
			}
		}
	}

	public static void StopAll()
	{
		for (int num = _active.Count - 1; num >= 0; num--)
		{
			Stop(_active[num]);
		}
	}

	public static bool IsTalking(Transform speaker = null)
	{
		foreach (VoiceLine item in _active)
		{
			if (!item.Done && (speaker == null || item.Speaker == speaker))
			{
				return true;
			}
		}
		return false;
	}

	private static void Play(VoiceLine line, AudioClip clip)
	{
		if (!line.Done)
		{
			AudioSource audioSource = (line._source = Take());
			VoiceProfile profile = line.Profile;
			GameObject gameObject = audioSource.gameObject;
			if (line.Speaker != null)
			{
				gameObject.transform.SetParent(line.Speaker, worldPositionStays: false);
				gameObject.transform.localPosition = Vector3.zero;
				audioSource.spatialBlend = 0.8f;
				audioSource.rolloffMode = AudioRolloffMode.Linear;
				audioSource.minDistance = 3f;
				audioSource.maxDistance = 34f;
				audioSource.dopplerLevel = 0f;
			}
			else
			{
				gameObject.transform.SetParent(_runner.transform, worldPositionStays: false);
				audioSource.spatialBlend = 0f;
			}
			Configure(gameObject, profile.fx);
			audioSource.clip = clip;
			audioSource.pitch = Mathf.Clamp(profile.playbackPitch, 0.4f, 2f);
			audioSource.volume = Mathf.Clamp01(Volume * profile.volume);
			audioSource.Play();
			line.Loading = false;
			line.Playing = true;
			line.Length = clip.length / Mathf.Max(0.01f, audioSource.pitch);
			line._startedAt = Time.unscaledTime;
		}
	}

	private static void Configure(GameObject go, VoiceFx fx)
	{
		AudioHighPassFilter component = go.GetComponent<AudioHighPassFilter>();
		AudioLowPassFilter component2 = go.GetComponent<AudioLowPassFilter>();
		AudioDistortionFilter component3 = go.GetComponent<AudioDistortionFilter>();
		AudioChorusFilter component4 = go.GetComponent<AudioChorusFilter>();
		AudioEchoFilter component5 = go.GetComponent<AudioEchoFilter>();
		AudioReverbFilter component6 = go.GetComponent<AudioReverbFilter>();
		bool flag = (component6.enabled = false);
		bool flag3 = (component5.enabled = flag);
		bool flag5 = (component4.enabled = flag3);
		bool flag7 = (component3.enabled = flag5);
		bool enabled = (component2.enabled = flag7);
		component.enabled = enabled;
		component.cutoffFrequency = 10f;
		component2.cutoffFrequency = 22000f;
		component3.distortionLevel = 0f;
		if ((fx & VoiceFx.Radio) != VoiceFx.None)
		{
			component.enabled = true;
			component.cutoffFrequency = Mathf.Max(component.cutoffFrequency, 380f);
			component.highpassResonanceQ = 1.4f;
			component2.enabled = true;
			component2.cutoffFrequency = Mathf.Min(component2.cutoffFrequency, 3400f);
			component2.lowpassResonanceQ = 1.6f;
			component3.enabled = true;
			component3.distortionLevel = Mathf.Max(component3.distortionLevel, 0.16f);
		}
		if ((fx & VoiceFx.Hologram) != VoiceFx.None)
		{
			component.enabled = true;
			component.cutoffFrequency = Mathf.Max(component.cutoffFrequency, 180f);
			component4.enabled = true;
			component4.dryMix = 0.7f;
			component4.wetMix1 = 0.35f;
			component4.wetMix2 = 0.25f;
			component4.wetMix3 = 0f;
			component4.delay = 14f;
			component4.rate = 1.6f;
			component4.depth = 0.08f;
			component5.enabled = true;
			component5.delay = 48f;
			component5.decayRatio = 0.18f;
			component5.dryMix = 1f;
			component5.wetMix = 0.22f;
		}
		if ((fx & VoiceFx.Robot) != VoiceFx.None)
		{
			component4.enabled = true;
			component4.dryMix = 0.65f;
			component4.wetMix1 = 0.45f;
			component4.wetMix2 = 0.45f;
			component4.wetMix3 = 0.2f;
			component4.delay = 7f;
			component4.rate = 0.35f;
			component4.depth = 0.04f;
			component5.enabled = true;
			component5.delay = 11f;
			component5.decayRatio = 0.42f;
			component5.dryMix = 1f;
			component5.wetMix = 0.38f;
			component3.enabled = true;
			component3.distortionLevel = Mathf.Max(component3.distortionLevel, 0.12f);
		}
		if ((fx & VoiceFx.Cyborg) != VoiceFx.None && (fx & VoiceFx.Robot) == 0)
		{
			component4.enabled = true;
			component4.dryMix = 0.85f;
			component4.wetMix1 = 0.22f;
			component4.wetMix2 = 0.14f;
			component4.wetMix3 = 0f;
			component4.delay = 6f;
			component4.rate = 0.25f;
			component4.depth = 0.025f;
			component5.enabled = true;
			component5.delay = 8f;
			component5.decayRatio = 0.25f;
			component5.dryMix = 1f;
			component5.wetMix = 0.16f;
		}
		if ((fx & VoiceFx.Monster) != VoiceFx.None)
		{
			component3.enabled = true;
			component3.distortionLevel = Mathf.Max(component3.distortionLevel, 0.42f);
			component2.enabled = true;
			component2.cutoffFrequency = Mathf.Min(component2.cutoffFrequency, 3000f);
		}
		if ((fx & VoiceFx.Helmet) != VoiceFx.None)
		{
			component2.enabled = true;
			component2.cutoffFrequency = Mathf.Min(component2.cutoffFrequency, 2100f);
			component2.lowpassResonanceQ = 2f;
			component5.enabled = true;
			component5.delay = 9f;
			component5.decayRatio = 0.3f;
			component5.dryMix = 1f;
			component5.wetMix = 0.3f;
		}
		if ((fx & VoiceFx.Hall) != VoiceFx.None)
		{
			component6.enabled = true;
			component6.reverbPreset = AudioReverbPreset.Auditorium;
		}
	}

	private static AudioSource Take()
	{
		while (_pool.Count > 0)
		{
			AudioSource audioSource = _pool.Pop();
			if (audioSource != null)
			{
				audioSource.gameObject.SetActive(value: true);
				return audioSource;
			}
		}
		GameObject gameObject = new GameObject("Voice");
		AudioSource audioSource2 = gameObject.AddComponent<AudioSource>();
		audioSource2.playOnAwake = false;
		audioSource2.ignoreListenerPause = false;
		gameObject.AddComponent<AudioHighPassFilter>();
		gameObject.AddComponent<AudioLowPassFilter>();
		gameObject.AddComponent<AudioDistortionFilter>();
		gameObject.AddComponent<AudioChorusFilter>();
		gameObject.AddComponent<AudioEchoFilter>();
		gameObject.AddComponent<AudioReverbFilter>();
		return audioSource2;
	}

	private static void Release(VoiceLine line)
	{
		AudioSource source = line._source;
		line._source = null;
		if (!(source == null))
		{
			source.Stop();
			source.clip = null;
			if (_runner != null)
			{
				source.transform.SetParent(_runner.transform, worldPositionStays: false);
				source.gameObject.SetActive(value: false);
				_pool.Push(source);
			}
			else
			{
				UnityEngine.Object.Destroy(source.gameObject);
			}
		}
	}

	private static void EnsureRunner()
	{
		if (!(_runner != null))
		{
			GameObject gameObject = new GameObject("[Voices]");
			UnityEngine.Object.DontDestroyOnLoad(gameObject);
			_runner = gameObject.AddComponent<Runner>();
		}
	}
}
