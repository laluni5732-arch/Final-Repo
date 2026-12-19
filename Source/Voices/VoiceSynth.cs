using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;

namespace Voices;

public static class VoiceSynth
{
	private sealed class Pump : MonoBehaviour
	{
		private void Update()
		{
			Poll();
		}

		private void OnApplicationQuit()
		{
			Shutdown();
		}

		private void OnDestroy()
		{
			if (_pump == this)
			{
				_pump = null;
			}
		}
	}

	public static bool Disabled;

	private static Process _proc;

	private static readonly ConcurrentQueue<string> _replies = new ConcurrentQueue<string>();

	private static readonly Dictionary<string, Action<bool>> _pending = new Dictionary<string, Action<bool>>();

	private static readonly Queue<string> _waiting = new Queue<string>();

	private static float _startedAt;

	private static int _nextId;

	private static Pump _pump;

	public static string CacheFolder => Path.Combine(Application.persistentDataPath, "VoiceCache");

	public static string ScriptPath => Path.Combine(Application.streamingAssetsPath, "Voices", "HelixVoice.ps1");

	public static bool Ready { get; private set; }

	public static bool Failed { get; private set; }

	public static string InstalledVoices { get; private set; } = "";

	public static bool Supported
	{
		get
		{
			if (!Disabled && !Failed)
			{
				if (Application.platform != RuntimePlatform.WindowsPlayer)
				{
					return Application.platform == RuntimePlatform.WindowsEditor;
				}
				return true;
			}
			return false;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Shutdown();
		Ready = false;
		Failed = false;
		InstalledVoices = "";
		_pending.Clear();
		_waiting.Clear();
		string result;
		while (_replies.TryDequeue(out result))
		{
		}
	}

	public static void Warm()
	{
		if (Supported)
		{
			EnsureProcess();
		}
	}

	public static void Generate(VoiceProfile profile, string text, string wavPath, Action<bool> done)
	{
		if (!Supported || profile == null || string.IsNullOrWhiteSpace(text))
		{
			done?.Invoke(obj: false);
			return;
		}
		if (!EnsureProcess())
		{
			done?.Invoke(obj: false);
			return;
		}
		int num = ++_nextId;
		string text2 = num.ToString();
		_pending[text2] = done;
		string text3 = ((profile.voice == VoiceBase.Female) ? "female" : "male");
		string text4 = text2 + "\t" + text3 + "\t" + Signed(profile.rate) + "\t" + Signed(profile.pitch) + "\t" + wavPath + "\t" + Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
		if (Ready)
		{
			Send(text4);
		}
		else
		{
			_waiting.Enqueue(text4);
		}
	}

	private static string Signed(int v)
	{
		if (v < 0)
		{
			return v.ToString();
		}
		return "+" + v;
	}

	private static bool EnsureProcess()
	{
		if (_proc != null && !_proc.HasExited)
		{
			return true;
		}
		if (Failed)
		{
			return false;
		}
		if (_proc != null)
		{
			FailAll();
			_proc = null;
			Ready = false;
		}
		string scriptPath = ScriptPath;
		if (!File.Exists(scriptPath))
		{
			Fail("helper script missing: " + scriptPath);
			return false;
		}
		try
		{
			Directory.CreateDirectory(CacheFolder);
			ProcessStartInfo processStartInfo = new ProcessStartInfo
			{
				FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe"),
				Arguments = "-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + scriptPath + "\"",
				UseShellExecute = false,
				CreateNoWindow = true,
				RedirectStandardInput = true,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				StandardOutputEncoding = Encoding.UTF8
			};
			if (!File.Exists(processStartInfo.FileName))
			{
				processStartInfo.FileName = "powershell.exe";
			}
			_proc = new Process
			{
				StartInfo = processStartInfo,
				EnableRaisingEvents = true
			};
			_proc.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
			{
				if (e.Data != null)
				{
					_replies.Enqueue(e.Data);
				}
			};
			_proc.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
			{
				if (!string.IsNullOrEmpty(e.Data))
				{
					_replies.Enqueue("STDERR " + e.Data);
				}
			};
			_proc.Start();
			_proc.BeginOutputReadLine();
			_proc.BeginErrorReadLine();
			_startedAt = Time.realtimeSinceStartup;
			EnsurePump();
			return true;
		}
		catch (Exception ex)
		{
			Fail("couldn't start the speech helper: " + ex.Message);
			return false;
		}
	}

	private static void Send(string line)
	{
		try
		{
			_proc.StandardInput.WriteLine(line);
			_proc.StandardInput.Flush();
		}
		catch (Exception ex)
		{
			Fail("speech helper stopped: " + ex.Message);
		}
	}

	private static void Fail(string why)
	{
		if (!Failed)
		{
			UnityEngine.Debug.LogWarning("[Voices] Runtime speech is off: " + why + ". Baked and recorded lines still play.");
		}
		Failed = true;
		Ready = false;
		FailAll();
		Shutdown();
	}

	private static void FailAll()
	{
		List<Action<bool>> list = new List<Action<bool>>(_pending.Values);
		_pending.Clear();
		_waiting.Clear();
		foreach (Action<bool> item in list)
		{
			try
			{
				item?.Invoke(obj: false);
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogException(exception);
			}
		}
	}

	private static void Poll()
	{
		string result;
		while (_replies.TryDequeue(out result))
		{
			if (result.StartsWith("READY"))
			{
				Ready = true;
				InstalledVoices = ((result.Length > 6) ? result.Substring(6) : "");
				if (string.IsNullOrEmpty(InstalledVoices))
				{
					Fail("Windows has no speech voices installed");
					return;
				}
				while (_waiting.Count > 0)
				{
					Send(_waiting.Dequeue());
				}
				continue;
			}
			if (result.StartsWith("FAIL"))
			{
				Fail(result.Substring(4).Trim());
				return;
			}
			if (result.StartsWith("STDERR"))
			{
				UnityEngine.Debug.LogWarning("[Voices] helper: " + result.Substring(7));
				continue;
			}
			bool flag = result.StartsWith("OK ");
			if (!flag && !result.StartsWith("ERR "))
			{
				continue;
			}
			string text = result.Substring(flag ? 3 : 4);
			int num = text.IndexOf(' ');
			string key = ((num >= 0) ? text.Substring(0, num) : text);
			if (!flag)
			{
				UnityEngine.Debug.LogWarning("[Voices] couldn't speak a line: " + ((num >= 0) ? text.Substring(num + 1) : "?"));
			}
			if (_pending.TryGetValue(key, out var value))
			{
				_pending.Remove(key);
				try
				{
					value?.Invoke(flag);
				}
				catch (Exception exception)
				{
					UnityEngine.Debug.LogException(exception);
				}
			}
		}
		if (_proc != null && !Ready && Time.realtimeSinceStartup - _startedAt > 25f)
		{
			Fail("the speech helper didn't answer");
		}
		if (_proc != null && _proc.HasExited && _pending.Count > 0)
		{
			Fail("the speech helper closed");
		}
	}

	private static void EnsurePump()
	{
		if (!(_pump != null))
		{
			GameObject obj = new GameObject("[Voice Synth]")
			{
				hideFlags = HideFlags.HideAndDontSave
			};
			UnityEngine.Object.DontDestroyOnLoad(obj);
			_pump = obj.AddComponent<Pump>();
		}
	}

	public static void Shutdown()
	{
		Process proc = _proc;
		_proc = null;
		Ready = false;
		if (proc == null)
		{
			return;
		}
		try
		{
			if (!proc.HasExited)
			{
				proc.StandardInput.WriteLine("QUIT");
				proc.StandardInput.Flush();
				if (!proc.WaitForExit(400))
				{
					proc.Kill();
				}
			}
		}
		catch
		{
		}
		try
		{
			proc.Dispose();
		}
		catch
		{
		}
	}
}
