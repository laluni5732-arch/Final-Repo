using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

namespace GameMenu;

public static class ErrorLog
{
	private sealed class Runner : MonoBehaviour
	{
		private float _next = 600f;

		private void Update()
		{
			if (Time.realtimeSinceStartup < _next)
			{
				return;
			}
			_next = Time.realtimeSinceStartup + 600f;
			try
			{
				Append(Stamp() + " MEM   " + MemoryLine() + "\n");
			}
			catch
			{
			}
		}
	}

	public const string FileName = "error_log.txt";

	public const string OldFileName = "error_log.old.txt";

	private const long MaxBytes = 262144L;

	private const int MaxRepeats = 3;

	private const int MaxStackLines = 14;

	private const int MaxEntries = 600;

	private const string CleanEnd = "=== session closed normally";

	private static readonly object Lock = new object();

	private static readonly Dictionary<string, int> Seen = new Dictionary<string, int>();

	private static bool _hooked;

	private static bool _writing;

	private static bool _broken;

	private static int _entries;

	private static string _oldPath = "";

	private static Runner _runner;

	private static readonly string[] Tags = new string[5] { "[Coop]", "[Stuck]", "[Downed]", "[ScreenFade]", "[Crash]" };

	public static string FilePath { get; private set; } = "";

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Install()
	{
		Unhook();
		lock (Lock)
		{
			Seen.Clear();
			_broken = false;
			_writing = false;
			_entries = 0;
		}
		try
		{
			FilePath = Path.Combine(Application.persistentDataPath, "error_log.txt");
			_oldPath = Path.Combine(Application.persistentDataPath, "error_log.old.txt");
		}
		catch
		{
			FilePath = "";
			return;
		}
		try
		{
			WriteRaw(Header(Tail(FilePath, 400)));
		}
		catch
		{
		}
		Application.logMessageReceivedThreaded += OnLog;
		Application.quitting += OnQuit;
		Application.lowMemory += OnLowMemory;
		AppDomain.CurrentDomain.UnhandledException += OnUnhandled;
		SceneManager.sceneLoaded += OnSceneLoaded;
		_hooked = true;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void StartRunner()
	{
		if (!(_runner != null))
		{
			GameObject obj = new GameObject("Error Log")
			{
				hideFlags = HideFlags.HideInHierarchy
			};
			UnityEngine.Object.DontDestroyOnLoad(obj);
			_runner = obj.AddComponent<Runner>();
		}
	}

	private static void Unhook()
	{
		if (_hooked)
		{
			Application.logMessageReceivedThreaded -= OnLog;
			Application.quitting -= OnQuit;
			Application.lowMemory -= OnLowMemory;
			AppDomain.CurrentDomain.UnhandledException -= OnUnhandled;
			SceneManager.sceneLoaded -= OnSceneLoaded;
			_hooked = false;
		}
	}

	public static void Note(string message)
	{
		if (!string.IsNullOrEmpty(message))
		{
			Append(Stamp() + " NOTE  " + message + "\n");
		}
	}

	private static void OnLog(string condition, string stack, LogType type)
	{
		try
		{
			bool flag = type == LogType.Exception || type == LogType.Error || type == LogType.Assert;
			if (!flag && condition != null)
			{
				string[] tags = Tags;
				foreach (string value in tags)
				{
					if (condition.StartsWith(value, StringComparison.Ordinal))
					{
						flag = true;
						break;
					}
				}
			}
			if (!flag)
			{
				return;
			}
			string text = type.ToString() + "|" + condition;
			if (text.Length > 300)
			{
				text = text.Substring(0, 300);
			}
			int value2;
			lock (Lock)
			{
				Seen.TryGetValue(text, out value2);
				value2++;
				if (Seen.Count < 2000 || Seen.ContainsKey(text))
				{
					Seen[text] = value2;
				}
			}
			if (value2 > 3)
			{
				if (IsPowerOfTen(value2))
				{
					Append(Stamp() + " " + Label(type) + " (x" + value2 + " so far) " + Trim(condition, 300) + "\n");
				}
				return;
			}
			int num;
			lock (Lock)
			{
				num = ++_entries;
			}
			if (num > 600)
			{
				if (num == 601)
				{
					Append(Stamp() + " NOTE  " + 600 + " entries this session: the rest are left out (see Player.log).\n");
				}
				return;
			}
			StringBuilder stringBuilder = new StringBuilder(256);
			stringBuilder.Append(Stamp()).Append(' ').Append(Label(type))
				.Append(' ')
				.Append(Trim(condition, 2000))
				.Append('\n');
			if ((type == LogType.Exception || type == LogType.Assert || type == LogType.Error) && !string.IsNullOrEmpty(stack))
			{
				string[] array = stack.Split('\n');
				int num2 = 0;
				string[] tags = array;
				foreach (string text2 in tags)
				{
					if (!string.IsNullOrWhiteSpace(text2))
					{
						if (num2++ >= 14)
						{
							stringBuilder.Append("        ...\n");
							break;
						}
						stringBuilder.Append("        ").Append(text2.TrimEnd()).Append('\n');
					}
				}
			}
			Append(stringBuilder.ToString());
		}
		catch
		{
		}
	}

	private static void OnUnhandled(object sender, UnhandledExceptionEventArgs e)
	{
		try
		{
			Append(Stamp() + " FATAL " + Trim((e.ExceptionObject != null) ? e.ExceptionObject.ToString() : "unknown", 4000) + "\n");
		}
		catch
		{
		}
	}

	private static void OnLowMemory()
	{
		try
		{
			Append(Stamp() + " MEM   low-memory warning from the OS. " + MemoryLine() + "\n");
		}
		catch
		{
		}
	}

	private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
	{
		try
		{
			Append(Stamp() + " SCENE " + scene.name + " (" + mode.ToString() + "). " + MemoryLine() + "\n");
		}
		catch
		{
		}
	}

	private static void OnQuit()
	{
		try
		{
			Append(Stamp() + " === session closed normally after " + Mathf.RoundToInt(Time.realtimeSinceStartup / 60f) + " min. " + MemoryLine() + "\n\n");
		}
		catch
		{
		}
	}

	private static void Append(string text)
	{
		if (string.IsNullOrEmpty(FilePath) || _broken)
		{
			return;
		}
		lock (Lock)
		{
			if (_writing)
			{
				return;
			}
			_writing = true;
			try
			{
				FileInfo fileInfo = new FileInfo(FilePath);
				if (fileInfo.Exists && fileInfo.Length > 262144)
				{
					try
					{
						if (File.Exists(_oldPath))
						{
							File.Delete(_oldPath);
						}
					}
					catch
					{
					}
					try
					{
						File.Move(FilePath, _oldPath);
					}
					catch
					{
					}
					File.AppendAllText(FilePath, "=== (continued: older lines are in error_log.old.txt)\n");
				}
				File.AppendAllText(FilePath, text);
			}
			catch
			{
				_broken = true;
			}
			finally
			{
				_writing = false;
			}
		}
	}

	private static void WriteRaw(string text)
	{
		Append(text);
	}

	private static string Header(string previousTail)
	{
		StringBuilder stringBuilder = new StringBuilder(512);
		if (!string.IsNullOrEmpty(previousTail) && previousTail.IndexOf("=== session closed normally", StringComparison.Ordinal) < 0)
		{
			stringBuilder.Append(Stamp()).Append(" NOTE  the previous session never closed normally: it crashed, froze, or was ended from outside (Task Manager, a power cut, a forced shutdown).\n\n");
		}
		stringBuilder.Append("=== ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append("  ")
			.Append(Application.productName)
			.Append(' ')
			.Append(Application.version)
			.Append(" (Unity ")
			.Append(Application.unityVersion)
			.Append(Application.isEditor ? ", editor" : "")
			.Append(")\n");
		try
		{
			stringBuilder.Append("    OS: ").Append(SystemInfo.operatingSystem).Append('\n');
			stringBuilder.Append("    CPU: ").Append(SystemInfo.processorType).Append(" x")
				.Append(SystemInfo.processorCount)
				.Append(", RAM ")
				.Append(SystemInfo.systemMemorySize)
				.Append(" MB\n");
			stringBuilder.Append("    GPU: ").Append(SystemInfo.graphicsDeviceName).Append(", ")
				.Append(SystemInfo.graphicsMemorySize)
				.Append(" MB VRAM, ")
				.Append(SystemInfo.graphicsDeviceType)
				.Append(" (")
				.Append(SystemInfo.graphicsDeviceVersion)
				.Append(")\n");
			stringBuilder.Append("    Screen: ").Append(Screen.width).Append('x')
				.Append(Screen.height)
				.Append(", quality level ")
				.Append(QualitySettings.GetQualityLevel())
				.Append('\n');
		}
		catch
		{
		}
		return stringBuilder.ToString();
	}

	private static string MemoryLine()
	{
		try
		{
			long num = Profiler.GetTotalAllocatedMemoryLong() / 1048576;
			long num2 = Profiler.GetTotalReservedMemoryLong() / 1048576;
			long num3 = Profiler.GetMonoUsedSizeLong() / 1048576;
			long num4 = Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576;
			return "Memory " + num + "/" + num2 + " MB, managed " + num3 + " MB, graphics " + num4 + " MB.";
		}
		catch
		{
			return "";
		}
	}

	private static string Tail(string path, int bytes)
	{
		try
		{
			if (!File.Exists(path))
			{
				return "";
			}
			using FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
			long num = Math.Max(0L, fileStream.Length - bytes);
			fileStream.Seek(num, SeekOrigin.Begin);
			byte[] array = new byte[fileStream.Length - num];
			int count = fileStream.Read(array, 0, array.Length);
			return Encoding.UTF8.GetString(array, 0, count);
		}
		catch
		{
			return "";
		}
	}

	private static string Stamp()
	{
		return DateTime.Now.ToString("HH:mm:ss");
	}

	private static string Label(LogType type)
	{
		return type switch
		{
			LogType.Exception => "EXCEP", 
			LogType.Error => "ERROR", 
			LogType.Assert => "ASSRT", 
			LogType.Warning => "WARN ", 
			_ => "INFO ", 
		};
	}

	private static string Trim(string s, int max)
	{
		if (s != null)
		{
			if (s.Length > max)
			{
				return s.Substring(0, max) + "...";
			}
			return s;
		}
		return "";
	}

	private static bool IsPowerOfTen(int n)
	{
		while (n >= 10 && n % 10 == 0)
		{
			n /= 10;
		}
		return n == 1;
	}
}
