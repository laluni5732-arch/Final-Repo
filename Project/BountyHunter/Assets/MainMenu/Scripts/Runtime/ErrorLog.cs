using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameMenu
{
    /// <summary>
    /// A small rolling log of what went wrong, kept across launches (Unity's Player.log is replaced every launch):
    /// exceptions and errors, co-op connection news (who left and why, refused joins, lost hosts), stuck-player rescues,
    /// low-memory warnings and scene loads, each session under a header with the PC's specs. A session that never
    /// wrote its closing line ended in a crash, a freeze or a forced quit, and the next launch says so.
    /// File: <see cref="FilePath"/> (Windows: %USERPROFILE%\AppData\LocalLow\&lt;company&gt;\&lt;product&gt;\error_log.txt);
    /// the one before it rolls over to error_log.old.txt.
    /// </summary>
    public static class ErrorLog
    {
        public const string FileName = "error_log.txt";
        public const string OldFileName = "error_log.old.txt";
        const long MaxBytes = 256 * 1024;
        const int MaxRepeats = 3;          // the same message, after this: only counted
        const int MaxStackLines = 14;
        const int MaxEntries = 600;        // per session: a flood of different errors mustn't turn into a disk write a frame
        const string CleanEnd = "=== session closed normally";

        /// <summary>Where the log is written (empty until the game has started).</summary>
        public static string FilePath { get; private set; } = "";

        static readonly object Lock = new object();
        static readonly Dictionary<string, int> Seen = new Dictionary<string, int>();
        static bool _hooked, _writing, _broken;
        static int _entries;
        static string _oldPath = "";
        static Runner _runner;

        // Logs and warnings worth keeping (errors and exceptions always are).
        static readonly string[] Tags = { "[Coop]", "[Stuck]", "[Downed]", "[ScreenFade]", "[Crash]" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Install()
        {
            Unhook();
            lock (Lock) { Seen.Clear(); _broken = false; _writing = false; _entries = 0; }
            try
            {
                FilePath = Path.Combine(Application.persistentDataPath, FileName);
                _oldPath = Path.Combine(Application.persistentDataPath, OldFileName);
            }
            catch { FilePath = ""; return; }

            try { WriteRaw(Header(Tail(FilePath, 400))); } catch { }

            Application.logMessageReceivedThreaded += OnLog;
            Application.quitting += OnQuit;
            Application.lowMemory += OnLowMemory;
            AppDomain.CurrentDomain.UnhandledException += OnUnhandled;
            SceneManager.sceneLoaded += OnSceneLoaded;
            _hooked = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void StartRunner()
        {
            if (_runner != null) return;
            var go = new GameObject("Error Log") { hideFlags = HideFlags.HideInHierarchy };
            UnityEngine.Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<Runner>();
        }

        static void Unhook()
        {
            if (!_hooked) return;
            Application.logMessageReceivedThreaded -= OnLog;
            Application.quitting -= OnQuit;
            Application.lowMemory -= OnLowMemory;
            AppDomain.CurrentDomain.UnhandledException -= OnUnhandled;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            _hooked = false;
        }

        /// <summary>Adds a line of context (main thread or not). Use for things worth knowing after a crash report.</summary>
        public static void Note(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            Append(Stamp() + " NOTE  " + message + "\n");
        }

        // ================================================================== capture

        static void OnLog(string condition, string stack, LogType type)
        {
            // Called on any thread: no Unity API in here, and never log from in here.
            try
            {
                bool keep = type == LogType.Exception || type == LogType.Error || type == LogType.Assert;
                if (!keep && condition != null)
                    foreach (var t in Tags)
                        if (condition.StartsWith(t, StringComparison.Ordinal)) { keep = true; break; }
                if (!keep) return;

                string key = type + "|" + (condition ?? "");
                if (key.Length > 300) key = key.Substring(0, 300);
                int count;
                lock (Lock)
                {
                    Seen.TryGetValue(key, out count);
                    count++;
                    if (Seen.Count < 2000 || Seen.ContainsKey(key)) Seen[key] = count;
                }
                if (count > MaxRepeats)
                {
                    // Something failing every frame: a line at 10, 100, 1000... instead of a line a frame.
                    if (IsPowerOfTen(count)) Append(Stamp() + " " + Label(type) + " (x" + count + " so far) " + Trim(condition, 300) + "\n");
                    return;
                }

                int entry;
                lock (Lock) entry = ++_entries;
                if (entry > MaxEntries)
                {
                    if (entry == MaxEntries + 1) Append(Stamp() + " NOTE  " + MaxEntries + " entries this session: the rest are left out (see Player.log).\n");
                    return;
                }

                var sb = new StringBuilder(256);
                sb.Append(Stamp()).Append(' ').Append(Label(type)).Append(' ').Append(Trim(condition, 2000)).Append('\n');
                if ((type == LogType.Exception || type == LogType.Assert || type == LogType.Error) && !string.IsNullOrEmpty(stack))
                {
                    var lines = stack.Split('\n');
                    int n = 0;
                    foreach (var l in lines)
                    {
                        if (string.IsNullOrWhiteSpace(l)) continue;
                        if (n++ >= MaxStackLines) { sb.Append("        ...\n"); break; }
                        sb.Append("        ").Append(l.TrimEnd()).Append('\n');
                    }
                }
                Append(sb.ToString());
            }
            catch { }
        }

        static void OnUnhandled(object sender, UnhandledExceptionEventArgs e)
        {
            try { Append(Stamp() + " FATAL " + Trim(e.ExceptionObject != null ? e.ExceptionObject.ToString() : "unknown", 4000) + "\n"); } catch { }
        }

        static void OnLowMemory()
        {
            try { Append(Stamp() + " MEM   low-memory warning from the OS. " + MemoryLine() + "\n"); } catch { }
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            try { Append(Stamp() + " SCENE " + scene.name + " (" + mode + "). " + MemoryLine() + "\n"); } catch { }
        }

        static void OnQuit()
        {
            try { Append(Stamp() + " " + CleanEnd + " after " + Mathf.RoundToInt(Time.realtimeSinceStartup / 60f) + " min. " + MemoryLine() + "\n\n"); } catch { }
        }

        /// <summary>Every ten minutes: memory, so slow leaks show up as a trend before a crash.</summary>
        sealed class Runner : MonoBehaviour
        {
            float _next = 600f;

            void Update()
            {
                if (Time.realtimeSinceStartup < _next) return;
                _next = Time.realtimeSinceStartup + 600f;
                try { Append(Stamp() + " MEM   " + MemoryLine() + "\n"); } catch { }
            }
        }

        // ================================================================== writing

        static void Append(string text)
        {
            if (string.IsNullOrEmpty(FilePath) || _broken) return;
            lock (Lock)
            {
                if (_writing) return;   // a log raised while writing a log
                _writing = true;
                try
                {
                    var info = new FileInfo(FilePath);
                    if (info.Exists && info.Length > MaxBytes)
                    {
                        try { if (File.Exists(_oldPath)) File.Delete(_oldPath); } catch { }
                        try { File.Move(FilePath, _oldPath); } catch { }
                        File.AppendAllText(FilePath, "=== (continued: older lines are in " + OldFileName + ")\n");
                    }
                    File.AppendAllText(FilePath, text);
                }
                catch { _broken = true; }   // a read-only folder, a full disk: stop trying rather than fail every message
                finally { _writing = false; }
            }
        }

        static void WriteRaw(string text) => Append(text);

        static string Header(string previousTail)
        {
            var sb = new StringBuilder(512);
            if (!string.IsNullOrEmpty(previousTail) && previousTail.IndexOf(CleanEnd, StringComparison.Ordinal) < 0)
                sb.Append(Stamp()).Append(" NOTE  the previous session never closed normally: it crashed, froze, or was ended from outside (Task Manager, a power cut, a forced shutdown).\n\n");
            sb.Append("=== ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append("  ")
              .Append(Application.productName).Append(' ').Append(Application.version)
              .Append(" (Unity ").Append(Application.unityVersion).Append(Application.isEditor ? ", editor" : "").Append(")\n");
            try
            {
                sb.Append("    OS: ").Append(SystemInfo.operatingSystem).Append('\n');
                sb.Append("    CPU: ").Append(SystemInfo.processorType).Append(" x").Append(SystemInfo.processorCount)
                  .Append(", RAM ").Append(SystemInfo.systemMemorySize).Append(" MB\n");
                sb.Append("    GPU: ").Append(SystemInfo.graphicsDeviceName).Append(", ").Append(SystemInfo.graphicsMemorySize).Append(" MB VRAM, ")
                  .Append(SystemInfo.graphicsDeviceType).Append(" (").Append(SystemInfo.graphicsDeviceVersion).Append(")\n");
                sb.Append("    Screen: ").Append(Screen.width).Append('x').Append(Screen.height).Append(", quality level ").Append(QualitySettings.GetQualityLevel()).Append('\n');
            }
            catch { }
            return sb.ToString();
        }

        static string MemoryLine()
        {
            try
            {
                long used = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024);
                long reserved = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() / (1024 * 1024);
                long mono = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / (1024 * 1024);
                long gfx = UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver() / (1024 * 1024);
                return "Memory " + used + "/" + reserved + " MB, managed " + mono + " MB, graphics " + gfx + " MB.";
            }
            catch { return ""; }
        }

        static string Tail(string path, int bytes)
        {
            try
            {
                if (!File.Exists(path)) return "";
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    long start = Math.Max(0, fs.Length - bytes);
                    fs.Seek(start, SeekOrigin.Begin);
                    var buf = new byte[fs.Length - start];
                    int read = fs.Read(buf, 0, buf.Length);
                    return Encoding.UTF8.GetString(buf, 0, read);
                }
            }
            catch { return ""; }
        }

        static string Stamp() => DateTime.Now.ToString("HH:mm:ss");

        static string Label(LogType type)
        {
            switch (type)
            {
                case LogType.Exception: return "EXCEP";
                case LogType.Error: return "ERROR";
                case LogType.Assert: return "ASSRT";
                case LogType.Warning: return "WARN ";
                default: return "INFO ";
            }
        }

        static string Trim(string s, int max) => s == null ? "" : s.Length <= max ? s : s.Substring(0, max) + "...";

        static bool IsPowerOfTen(int n)
        {
            while (n >= 10 && n % 10 == 0) n /= 10;
            return n == 1;
        }
    }
}
