using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Voices;

public static class VoiceBank
{
	public const string BakedFolder = "VoiceLines";

	private static readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();

	private static readonly Dictionary<string, List<Action<AudioClip>>> _inFlight = new Dictionary<string, List<Action<AudioClip>>>();

	private static readonly HashSet<string> _missing = new HashSet<string>();

	private static readonly HashSet<string> _reported = new HashSet<string>();

	private static readonly string[] DigitWords = new string[10] { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine" };

	public static string HeardLog => Path.Combine(Application.dataPath, "..", "Library", "VoiceLinesHeard.tsv");

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_clips.Clear();
		_inFlight.Clear();
		_missing.Clear();
		_reported.Clear();
	}

	public static string KeyOf(VoiceProfile p, string spokenText)
	{
		return ((p != null) ? p.Folder : "Other") + "/" + FileOf(spokenText);
	}

	public static string FileOf(string spokenText)
	{
		string text = spokenText ?? "";
		StringBuilder stringBuilder = new StringBuilder();
		int num = 0;
		bool flag = false;
		string text2 = text.ToLowerInvariant();
		foreach (char c in text2)
		{
			if (c == '\'' || c == '’' || c == '.')
			{
				continue;
			}
			if (char.IsLetterOrDigit(c) && c < '\u0080')
			{
				if (flag && stringBuilder.Length > 0)
				{
					stringBuilder.Append('-');
					num++;
				}
				flag = false;
				if (num >= 7 || stringBuilder.Length >= 44)
				{
					break;
				}
				stringBuilder.Append(c);
			}
			else
			{
				flag = true;
			}
		}
		if (stringBuilder.Length == 0)
		{
			stringBuilder.Append("line");
		}
		uint num2 = 2166136261u;
		text2 = text;
		foreach (char c2 in text2)
		{
			num2 = (num2 ^ c2) * 16777619;
		}
		return stringBuilder.ToString().TrimEnd('-') + "_" + (num2 & 0xFFFFFF).ToString("x6");
	}

	public static string Spoken(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		return Regex.Replace(Regex.Replace(Regex.Replace(Regex.Replace(Regex.Replace(Regex.Replace(Regex.Replace(Regex.Replace(Regex.Replace(Regex.Replace(Regex.Replace(Regex.Replace(Regex.Replace(Regex.Replace(Regex.Replace(text, "<[^>]+>", ""), "\\*[^*]{1,40}\\*", " "), "\\bHSC-MED-(\\d{4})\\b", (Match m) => "H.S.C. Med, " + Digits(m.Groups[1].Value)), "\\bMED-(\\d{4})\\b", (Match m) => "Med, " + Digits(m.Groups[1].Value)), "\\b0\\d{2,3}\\b", (Match m) => Digits(m.Value)), "\\b([A-Z]{1,3})-(\\d{1,3})\\b", (Match m) => string.Join(". ", m.Groups[1].Value.ToCharArray()) + ". " + m.Groups[2].Value), "\\b30(\\d)(\\d)\\b", (Match m) => "thirty " + ((m.Groups[1].Value == "0") ? ("oh " + m.Groups[2].Value) : (m.Groups[1].Value + m.Groups[2].Value))), "\\bHSC\\b", "H.S.C."), "\\bEMTs\\b", "E.M.T.s"), "\\bEMT\\b", "E.M.T."), "\\bAUTOCAB\\b", "Auto-cab", RegexOptions.IgnoreCase), "\\bLV\\.?\\s*(\\d+)", "level $1"), "\\b24/7\\b", "twenty-four seven").Replace("&", " and ").Replace("//", ", ")
			.Replace("—", ", ")
			.Replace("–", ", ")
			.Replace("...", ", ")
			.Replace("…", ", "), "[\\u2000-\\u2BFF\\uE000-\\uF8FF]", " "), "\\s+", " ").Trim();
	}

	private static string Digits(string number)
	{
		StringBuilder stringBuilder = new StringBuilder();
		foreach (char c in number)
		{
			if (c >= '0' && c <= '9')
			{
				stringBuilder.Append((stringBuilder.Length > 0) ? " " : "").Append(DigitWords[c - 48]);
			}
		}
		return stringBuilder.ToString();
	}

	public static AudioClip Cached(VoiceProfile p, string spokenText)
	{
		if (!_clips.TryGetValue(KeyOf(p, spokenText), out var value))
		{
			return null;
		}
		return value;
	}

	public static bool HasFile(VoiceProfile p, string spokenText)
	{
		return Resources.Load<AudioClip>("VoiceLines/" + KeyOf(p, spokenText)) != null;
	}

	public static void Get(VoiceProfile p, string spokenText, Action<AudioClip> done)
	{
		if (string.IsNullOrWhiteSpace(spokenText))
		{
			done?.Invoke(null);
			return;
		}
		string key = KeyOf(p, spokenText);
		if (_clips.TryGetValue(key, out var value) && value != null)
		{
			done?.Invoke(value);
			return;
		}
		if (_missing.Contains(key))
		{
			done?.Invoke(null);
			return;
		}
		AudioClip audioClip = Resources.Load<AudioClip>("VoiceLines/" + key);
		if (audioClip == null)
		{
			ReportMissing(p, spokenText, key);
			string path = CachePath(key);
			if (File.Exists(path))
			{
				audioClip = WavUtil.Load(path, key);
			}
		}
		if (audioClip != null)
		{
			if (audioClip.loadState == AudioDataLoadState.Unloaded)
			{
				audioClip.LoadAudioData();
			}
			_clips[key] = audioClip;
			done?.Invoke(audioClip);
			return;
		}
		if (_inFlight.TryGetValue(key, out var value2))
		{
			value2.Add(done);
			return;
		}
		if (!VoiceSynth.Supported)
		{
			_missing.Add(key);
			done?.Invoke(null);
			return;
		}
		_inFlight[key] = new List<Action<AudioClip>> { done };
		string path2 = CachePath(key);
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(path2));
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[Voices] " + ex.Message);
		}
		VoiceSynth.Generate(p, spokenText, path2, delegate(bool ok)
		{
			AudioClip audioClip2 = ((ok && File.Exists(path2)) ? WavUtil.Load(path2, key) : null);
			if (audioClip2 != null)
			{
				_clips[key] = audioClip2;
			}
			else
			{
				_missing.Add(key);
			}
			if (!_inFlight.TryGetValue(key, out var value3))
			{
				return;
			}
			_inFlight.Remove(key);
			foreach (Action<AudioClip> item in value3)
			{
				try
				{
					item?.Invoke(audioClip2);
				}
				catch (Exception exception)
				{
					Debug.LogException(exception);
				}
			}
		});
	}

	public static void Prefetch(VoiceProfile p, string text)
	{
		Get(p, Spoken(text), null);
	}

	private static string CachePath(string key)
	{
		return Path.Combine(VoiceSynth.CacheFolder, key.Replace('/', Path.DirectorySeparatorChar) + ".wav");
	}

	private static void ReportMissing(VoiceProfile p, string spokenText, string key)
	{
		if (Application.isEditor && p != null && _reported.Add(key))
		{
			try
			{
				File.AppendAllText(HeardLog, p.Folder + "\t" + spokenText.Replace('\t', ' ').Replace('\n', ' ') + "\n");
			}
			catch
			{
			}
			Debug.Log("[Voices] No audio file yet for " + key + ".ogg (\"" + spokenText + "\"): Windows speaks it for now. Tools ▸ Voices ▸ Bake Voice Lines makes it.");
		}
	}
}
