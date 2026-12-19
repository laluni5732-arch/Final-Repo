using System;
using System.Collections.Generic;
using UnityEngine;

namespace Voices;

[Serializable]
public sealed class VoiceProfile
{
	public string id = "voice";

	[Tooltip("Folder under Resources/VoiceLines that holds this character's lines (empty = the id).")]
	public string folder = "";

	[Tooltip("The voice the lines are baked with (Kokoro voices): one (\"am_onyx\") or a blend (\"am_onyx*0.6+bm_george*0.4\").")]
	public string neural = "";

	[Tooltip("How fast the baked lines are spoken (1 = normal).")]
	[Range(0.5f, 2f)]
	public float speed = 1f;

	[Tooltip("Playback speed/pitch (below 1 = deeper and slower; above 1 = higher and faster).")]
	[Range(0.5f, 1.6f)]
	public float playbackPitch = 1f;

	public VoiceFx fx;

	[Range(0f, 2f)]
	public float volume = 1f;

	[Header("Fallback (lines with no audio file, Windows only)")]
	public VoiceBase voice;

	[Tooltip("Speaking rate in percent (-50 slow .. +50 fast).")]
	[Range(-60f, 60f)]
	public int rate;

	[Tooltip("Voice pitch in percent (-50 deep .. +50 high).")]
	[Range(-60f, 60f)]
	public int pitch;

	private static readonly Dictionary<string, VoiceProfile> _byFolder = new Dictionary<string, VoiceProfile>(StringComparer.OrdinalIgnoreCase);

	public string Folder
	{
		get
		{
			if (!string.IsNullOrEmpty(folder))
			{
				return folder;
			}
			if (!string.IsNullOrEmpty(id))
			{
				return id;
			}
			return "Other";
		}
	}

	public bool IsFemale => voice == VoiceBase.Female;

	public string Lang
	{
		get
		{
			if (string.IsNullOrEmpty(neural) || !neural.TrimStart().StartsWith("b"))
			{
				return "en-us";
			}
			return "en-gb";
		}
	}

	public static IEnumerable<VoiceProfile> All => _byFolder.Values;

	public VoiceProfile()
	{
	}

	public VoiceProfile(string id, string folder, string neural, float speed, bool female, float playbackPitch = 1f, VoiceFx fx = VoiceFx.None, float volume = 1f, int rate = 0, int pitch = 0)
	{
		this.id = id;
		this.folder = folder;
		this.neural = neural;
		this.speed = speed;
		voice = (female ? VoiceBase.Female : VoiceBase.Male);
		this.playbackPitch = playbackPitch;
		this.fx = fx;
		this.volume = volume;
		this.rate = ((rate != 0) ? rate : Mathf.RoundToInt((speed - 1f) * 100f));
		this.pitch = pitch;
		Register(this);
	}

	public VoiceProfile With(VoiceFx extra, float? playback = null)
	{
		VoiceProfile voiceProfile = (VoiceProfile)MemberwiseClone();
		voiceProfile.fx |= extra;
		if (playback.HasValue)
		{
			voiceProfile.playbackPitch = playback.Value;
		}
		return voiceProfile;
	}

	public VoiceProfile Without(VoiceFx remove)
	{
		VoiceProfile obj = (VoiceProfile)MemberwiseClone();
		obj.fx &= ~remove;
		return obj;
	}

	public override string ToString()
	{
		return $"{id} [{Folder}] ({neural} x{speed:0.##}, playback x{playbackPitch:0.##}, {fx})";
	}

	private static void Register(VoiceProfile p)
	{
		if (p != null && !_byFolder.ContainsKey(p.Folder))
		{
			_byFolder[p.Folder] = p;
		}
	}

	public static VoiceProfile ByFolder(string folder)
	{
		if (folder == null || !_byFolder.TryGetValue(folder, out var value))
		{
			return null;
		}
		return value;
	}
}
