using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Voices
{
    /// <summary>
    /// Turns text into speech at runtime with the voices built into Windows, through a small helper script
    /// (StreamingAssets/Voices/HelixVoice.ps1) that the game starts once, hidden, and talks to over stdin / stdout.
    /// Everything is offline. Results go to a cache folder, so each line is only ever generated once per voice.
    ///
    /// Not available on other platforms (or if Windows has no speech voices): then lines simply aren't spoken
    /// unless they were baked in advance (Tools ▸ Voices ▸ Bake Voice Lines) or recorded.
    /// </summary>
    public static class VoiceSynth
    {
        /// <summary>Off switch (tests, or a build that ships only baked / recorded lines).</summary>
        public static bool Disabled;

        public static string CacheFolder => Path.Combine(Application.persistentDataPath, "VoiceCache");
        public static string ScriptPath => Path.Combine(Application.streamingAssetsPath, "Voices", "HelixVoice.ps1");

        /// <summary>The helper is running and answered (voices: <see cref="InstalledVoices"/>).</summary>
        public static bool Ready { get; private set; }
        /// <summary>The helper couldn't start or died: no runtime speech this session.</summary>
        public static bool Failed { get; private set; }
        public static string InstalledVoices { get; private set; } = "";

        public static bool Supported =>
            !Disabled && !Failed &&
            (Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor);

        static Process _proc;
        static readonly ConcurrentQueue<string> _replies = new ConcurrentQueue<string>();
        static readonly Dictionary<string, Action<bool>> _pending = new Dictionary<string, Action<bool>>();
        static readonly Queue<string> _waiting = new Queue<string>();   // requests written before READY
        static float _startedAt;
        static int _nextId;
        static Pump _pump;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Shutdown();
            Ready = false;
            Failed = false;
            InstalledVoices = "";
            _pending.Clear();
            _waiting.Clear();
            while (_replies.TryDequeue(out _)) { }
        }

        /// <summary>Starts the helper ahead of time (it takes a second to boot), so the first line isn't late.</summary>
        public static void Warm()
        {
            if (Supported) EnsureProcess();
        }

        /// <summary>
        /// Generates <paramref name="text"/> in <paramref name="profile"/>'s voice into <paramref name="wavPath"/>.
        /// <paramref name="done"/> is called on the main thread (true = the file is there).
        /// </summary>
        public static void Generate(VoiceProfile profile, string text, string wavPath, Action<bool> done)
        {
            if (!Supported || profile == null || string.IsNullOrWhiteSpace(text)) { done?.Invoke(false); return; }
            if (!EnsureProcess()) { done?.Invoke(false); return; }
            string id = (++_nextId).ToString();
            _pending[id] = done;
            string voice = profile.voice == VoiceBase.Female ? "female" : "male";
            string req = id + "\t" + voice + "\t" + Signed(profile.rate) + "\t" + Signed(profile.pitch) + "\t" + wavPath + "\t" +
                         Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
            if (Ready) Send(req);
            else _waiting.Enqueue(req);
        }

        static string Signed(int v) => v >= 0 ? "+" + v : v.ToString();

        static bool EnsureProcess()
        {
            if (_proc != null && !_proc.HasExited) return true;
            if (Failed) return false;
            if (_proc != null)
            {
                // It died: fail whatever was waiting, try once more.
                FailAll();
                _proc = null;
                Ready = false;
            }
            string script = ScriptPath;
            if (!File.Exists(script)) { Fail("helper script missing: " + script); return false; }
            try
            {
                Directory.CreateDirectory(CacheFolder);
                var psi = new ProcessStartInfo
                {
                    FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe"),
                    Arguments = "-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + script + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                };
                if (!File.Exists(psi.FileName)) psi.FileName = "powershell.exe";
                _proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
                _proc.OutputDataReceived += (s, e) => { if (e.Data != null) _replies.Enqueue(e.Data); };
                _proc.ErrorDataReceived += (s, e) => { if (!string.IsNullOrEmpty(e.Data)) _replies.Enqueue("STDERR " + e.Data); };
                _proc.Start();
                _proc.BeginOutputReadLine();
                _proc.BeginErrorReadLine();
                _startedAt = Time.realtimeSinceStartup;
                EnsurePump();
                return true;
            }
            catch (Exception e)
            {
                Fail("couldn't start the speech helper: " + e.Message);
                return false;
            }
        }

        static void Send(string line)
        {
            try
            {
                _proc.StandardInput.WriteLine(line);
                _proc.StandardInput.Flush();
            }
            catch (Exception e)
            {
                Fail("speech helper stopped: " + e.Message);
            }
        }

        static void Fail(string why)
        {
            if (!Failed) Debug.LogWarning("[Voices] Runtime speech is off: " + why + ". Baked and recorded lines still play.");
            Failed = true;
            Ready = false;
            FailAll();
            Shutdown();
        }

        static void FailAll()
        {
            var list = new List<Action<bool>>(_pending.Values);
            _pending.Clear();
            _waiting.Clear();
            foreach (var a in list)
            {
                try { a?.Invoke(false); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        /// <summary>Main thread: hand finished lines back.</summary>
        static void Poll()
        {
            while (_replies.TryDequeue(out var line))
            {
                if (line.StartsWith("READY"))
                {
                    Ready = true;
                    InstalledVoices = line.Length > 6 ? line.Substring(6) : "";
                    if (string.IsNullOrEmpty(InstalledVoices)) { Fail("Windows has no speech voices installed"); return; }
                    while (_waiting.Count > 0) Send(_waiting.Dequeue());
                    continue;
                }
                if (line.StartsWith("FAIL")) { Fail(line.Substring(4).Trim()); return; }
                if (line.StartsWith("STDERR")) { Debug.LogWarning("[Voices] helper: " + line.Substring(7)); continue; }
                bool ok = line.StartsWith("OK ");
                if (!ok && !line.StartsWith("ERR ")) continue;
                string rest = line.Substring(ok ? 3 : 4);
                int sp = rest.IndexOf(' ');
                string id = sp >= 0 ? rest.Substring(0, sp) : rest;
                if (!ok) Debug.LogWarning("[Voices] couldn't speak a line: " + (sp >= 0 ? rest.Substring(sp + 1) : "?"));
                if (_pending.TryGetValue(id, out var cb))
                {
                    _pending.Remove(id);
                    try { cb?.Invoke(ok); }
                    catch (Exception e) { Debug.LogException(e); }
                }
            }
            if (_proc != null && !Ready && Time.realtimeSinceStartup - _startedAt > 25f) Fail("the speech helper didn't answer");
            if (_proc != null && _proc.HasExited && _pending.Count > 0) Fail("the speech helper closed");
        }

        static void EnsurePump()
        {
            if (_pump != null) return;
            var go = new GameObject("[Voice Synth]") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(go);
            _pump = go.AddComponent<Pump>();
        }

        public static void Shutdown()
        {
            var p = _proc;
            _proc = null;
            Ready = false;
            if (p == null) return;
            try
            {
                if (!p.HasExited)
                {
                    p.StandardInput.WriteLine("QUIT");
                    p.StandardInput.Flush();
                    if (!p.WaitForExit(400)) p.Kill();
                }
            }
            catch { }
            try { p.Dispose(); } catch { }
        }

        sealed class Pump : MonoBehaviour
        {
            void Update() => Poll();
            void OnApplicationQuit() => Shutdown();
            void OnDestroy() { if (_pump == this) _pump = null; }
        }
    }
}
