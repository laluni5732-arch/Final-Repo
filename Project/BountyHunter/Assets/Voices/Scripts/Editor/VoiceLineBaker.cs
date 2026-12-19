using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Voices.EditorTools
{
    /// <summary>
    /// Makes the audio file of every scripted line ([VoiceScript] methods: films, memory chips, the tutorial, calls,
    /// missions, boss taunts, shop talk...) in its character's voice (<see cref="VoiceCast"/>), with Kokoro, an offline
    /// neural voice model. Files go to Assets/Voices/Resources/VoiceLines/&lt;character&gt;/ and are listed in
    /// Assets/Voices/VoiceLines.csv.
    ///
    /// Files you replaced by hand are never overwritten (the baker remembers what it wrote, in
    /// Assets/Voices/Generator~/baked-files.tsv). Lines heard in play mode that had no file are baked too.
    ///
    /// The generator lives outside the project (Tools ▸ Voices ▸ Install Voice Generator puts it in
    /// %LOCALAPPDATA%\HelixVoice). Batch: -executeMethod Voices.EditorTools.VoiceLineBaker.BakeBatch
    /// (VOICE_REBAKE=1 redoes every baked file; HELIX_VOICE_PYTHON / HELIX_VOICE_MODEL_DIR point at another generator).
    /// </summary>
    public static class VoiceLineBaker
    {
        public const string OutFolder = "Assets/Voices/Resources/VoiceLines";
        const string Manifest = "Assets/Voices/VoiceLines.csv";
        const string GeneratorSources = "Assets/Voices/Generator~";
        const string BakedRecord = GeneratorSources + "/baked-files.tsv";
        const string PrefDir = "HelixVoice.GeneratorDir";
        static readonly string[] AudioExt = { ".ogg", ".wav", ".mp3", ".aif", ".aiff", ".flac" };

        // ================================================================== menu

        [MenuItem("Tools/Voices/Bake Voice Lines", priority = 0)]
        static void Menu() => Bake(BakeMode.Missing, null);

        [MenuItem("Tools/Voices/Rebake Character Voice...", priority = 1)]
        static void MenuCharacter()
        {
            var lines = Collect();
            var folders = lines.Values.Select(l => l.voice.Folder).Distinct().OrderBy(f => f).ToList();
            var menu = new GenericMenu();
            foreach (var f in folders)
            {
                string folder = f;
                menu.AddItem(new GUIContent(folder.Replace("/", " ")), false, () => Bake(BakeMode.All, folder));
            }
            menu.ShowAsContext();
        }

        [MenuItem("Tools/Voices/Rebake All Voice Lines", priority = 2)]
        static void MenuAll()
        {
            if (EditorUtility.DisplayDialog("Rebake all voice lines", "Make every baked voice line again (about an hour)? Files you replaced by hand are kept.", "Rebake", "Cancel"))
                Bake(BakeMode.All, null);
        }

        [MenuItem("Tools/Voices/Remove Unused Voice Lines", priority = 3)]
        static void MenuClean() => RemoveUnused(true);

        [MenuItem("Tools/Voices/Install Voice Generator", priority = 20)]
        static void MenuInstall()
        {
            string dir = GeneratorDir;
            if (!EditorUtility.DisplayDialog("Install the voice generator",
                    "Downloads uv, a private Python 3.12, the kokoro-onnx package and the Kokoro voice model (about 700 MB) into\n\n" + dir +
                    "\n\nNothing is installed system-wide. A PowerShell window shows the progress.", "Install", "Cancel")) return;
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoLogo -NoProfile -ExecutionPolicy Bypass -NoExit -File \"" + Path.GetFullPath(GeneratorSources + "/setup_voice_generator.ps1") + "\" -Dest \"" + dir + "\"",
                UseShellExecute = true,
            };
            Process.Start(psi);
        }

        [MenuItem("Tools/Voices/Choose Voice Generator Folder...", priority = 21)]
        static void MenuChooseDir()
        {
            string dir = EditorUtility.OpenFolderPanel("Voice generator folder", GeneratorDir, "");
            if (!string.IsNullOrEmpty(dir)) EditorPrefs.SetString(PrefDir, dir);
        }

        [MenuItem("Tools/Voices/Open Voice Lines Folder", priority = 40)]
        static void MenuOpen()
        {
            Directory.CreateDirectory(OutFolder);
            EditorUtility.RevealInFinder(OutFolder);
        }

        [MenuItem("Tools/Voices/Open Runtime Voice Cache", priority = 41)]
        static void OpenCache()
        {
            Directory.CreateDirectory(VoiceSynth.CacheFolder);
            EditorUtility.RevealInFinder(VoiceSynth.CacheFolder);
        }

        public static void BakeBatch()
        {
            int code;
            try
            {
                string only = Environment.GetEnvironmentVariable("VOICE_ONLY");
                int made = Bake(Environment.GetEnvironmentVariable("VOICE_REBAKE") == "1" ? BakeMode.All : BakeMode.Missing, string.IsNullOrEmpty(only) ? null : only);
                code = made >= 0 ? 0 : 1;
            }
            catch (Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        /// <summary>Batch: deletes baked files no line uses any more.</summary>
        public static void RemoveUnusedBatch()
        {
            int code = 0;
            try { RemoveUnused(false); WriteManifest(Collect().Values); }
            catch (Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        /// <summary>Batch: writes VoiceLines.csv only (no audio).</summary>
        public static void ManifestBatch()
        {
            int code = 0;
            try
            {
                var lines = Collect();
                WriteManifest(lines.Values);
                Debug.Log($"[Voices] {lines.Count} lines in {lines.Values.Select(l => l.voice.Folder).Distinct().Count()} voices");
            }
            catch (Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        // ================================================================== the generator

        static string GeneratorDir
        {
            get
            {
                string d = EditorPrefs.GetString(PrefDir, "");
                return string.IsNullOrEmpty(d) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HelixVoice") : d;
            }
        }

        static bool FindGenerator(out string python, out string modelDir)
        {
            python = Environment.GetEnvironmentVariable("HELIX_VOICE_PYTHON");
            modelDir = Environment.GetEnvironmentVariable("HELIX_VOICE_MODEL_DIR");
            if (string.IsNullOrEmpty(python)) python = Path.Combine(GeneratorDir, "venv", "Scripts", "python.exe");
            if (string.IsNullOrEmpty(modelDir)) modelDir = Path.Combine(GeneratorDir, "model");
            return File.Exists(python) && File.Exists(Path.Combine(modelDir, "kokoro-v1.0.onnx")) && File.Exists(Path.Combine(modelDir, "voices-v1.0.bin"));
        }

        // ================================================================== baking

        enum BakeMode { Missing, All }

        [Serializable] sealed class JobLine { public string o, v, l, t; public float s; }
        [Serializable] sealed class Job { public string model, voices; public int workers; public List<JobLine> lines = new List<JobLine>(); }

        /// <summary>Every line to voice, by file key: the [VoiceScript] lines (hero lines for each playable hero) and lines heard in play.</summary>
        static Dictionary<string, ScriptedLine> Collect()
        {
            var lines = VoiceScripts.AllForHeroes(HeroesToBake());
            foreach (var l in HeardLines())
                if (!lines.ContainsKey(l.Key)) lines[l.Key] = l;
            return lines;
        }

        /// <summary>The selectable characters and the daughter (others are baked once they're made selectable).</summary>
        static IEnumerable<string> HeroesToBake()
        {
            var ids = new List<string>();
            foreach (var c in Characters.CharacterRoster.All)
                if (c != null && (c.selectable || c.Id == "daughter")) ids.Add(c.Id);
            if (ids.Count == 0) ids.Add("soldier");
            return ids;
        }

        static IEnumerable<ScriptedLine> HeardLines()
        {
            var _ = VoiceCast.Narrator;   // the cast registers its voices
            string log = VoiceBank.HeardLog;
            if (!File.Exists(log)) yield break;
            foreach (var row in File.ReadAllLines(log))
            {
                int tab = row.IndexOf('\t');
                if (tab <= 0) continue;
                var p = VoiceProfile.ByFolder(row.Substring(0, tab));
                string spoken = row.Substring(tab + 1).Trim();
                if (p == null || spoken.Length == 0) continue;
                yield return new ScriptedLine(p, spoken, null, "Heard in play mode");
            }
        }

        /// <summary>Returns the number of new files (-1 on failure). <paramref name="onlyFolder"/>: one character's lines.</summary>
        static int Bake(BakeMode mode, string onlyFolder)
        {
            if (!FindGenerator(out string python, out string modelDir))
            {
                string msg = "The voice generator isn't installed. Run Tools ▸ Voices ▸ Install Voice Generator first (or Choose Voice Generator Folder).";
                if (Application.isBatchMode) Debug.LogError("[Voices] " + msg + " Looked in " + GeneratorDir);
                else EditorUtility.DisplayDialog("Voice generator", msg, "OK");
                return -1;
            }

            var lines = Collect();
            WriteManifest(lines.Values);
            var baked = ReadBaked();
            var todo = new List<(ScriptedLine line, string path)>();
            int keptByHand = 0;
            foreach (var l in lines.Values)
            {
                if (onlyFolder != null && !string.Equals(l.voice.Folder, onlyFolder, StringComparison.OrdinalIgnoreCase)) continue;
                string target = OutFolder + "/" + l.Key + ".ogg";
                string existing = ExistingFile(l.Key);
                if (existing != null)
                {
                    if (mode == BakeMode.Missing) continue;
                    if (!IsOurs(existing, baked)) { keptByHand++; continue; }
                }
                todo.Add((l, target));
            }
            Debug.Log($"[Voices] {lines.Count} lines, {todo.Count} to bake" + (keptByHand > 0 ? $", {keptByHand} replaced by hand (kept)" : ""));
            if (todo.Count == 0) { AssetDatabase.Refresh(); return 0; }

            var job = new Job
            {
                model = Path.Combine(modelDir, "kokoro-v1.0.onnx"),
                voices = Path.Combine(modelDir, "voices-v1.0.bin"),
                workers = Mathf.Clamp(SystemInfo.processorCount / 4, 1, 4),
            };
            foreach (var (l, path) in todo)
                job.lines.Add(new JobLine { o = Path.GetFullPath(path), v = l.voice.neural, s = l.voice.speed, l = l.voice.Lang, t = l.SpokenText });
            string jobPath = Path.Combine(Path.GetTempPath(), "helix_voice_job.json");
            File.WriteAllText(jobPath, JsonUtility.ToJson(job), new UTF8Encoding(false));

            int made = 0;
            var errors = new List<string>();
            var psi = new ProcessStartInfo
            {
                FileName = python,
                Arguments = "-I \"" + Path.GetFullPath(GeneratorSources + "/kokoro_bake.py") + "\" \"" + jobPath + "\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
            };
            var started = DateTime.Now;
            using (var p = Process.Start(psi))
            {
                var err = new StringBuilder();
                p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (err) err.AppendLine(e.Data); };
                p.BeginErrorReadLine();
                string row;
                int lastLog = 0;
                while ((row = p.StandardOutput.ReadLine()) != null)
                {
                    if (row.StartsWith("P "))
                    {
                        var parts = row.Split(' ');
                        int done = int.Parse(parts[1]), total = int.Parse(parts[2]);
                        if (Application.isBatchMode)
                        {
                            if (done - lastLog >= 100 || done == total) { lastLog = done; Debug.Log($"[Voices] {done}/{total} ({(DateTime.Now - started).TotalMinutes:0.0} min)"); }
                        }
                        else if (EditorUtility.DisplayCancelableProgressBar("Baking voice lines", $"{done} / {total}", total > 0 ? done / (float)total : 1f))
                        {
                            try { p.Kill(); } catch { }
                            break;
                        }
                    }
                    else if (row.StartsWith("ERR ")) errors.Add(row);
                    else if (row.StartsWith("DONE ")) int.TryParse(row.Substring(5), out made);
                }
                p.WaitForExit();
                EditorUtility.ClearProgressBar();
                if (p.ExitCode != 0 && made == 0) Debug.LogError("[Voices] the generator failed:\n" + err);
            }
            foreach (var e in errors.Take(20)) Debug.LogWarning("[Voices] " + e);

            // Remember what we wrote (so files replaced by hand are never overwritten).
            foreach (var (l, path) in todo)
                if (File.Exists(path)) baked[l.Key] = Md5(path);
            WriteBaked(baked);
            AssetDatabase.Refresh();
            Debug.Log($"[Voices] baked {made} lines into {OutFolder} in {(DateTime.Now - started).TotalMinutes:0.0} min" + (errors.Count > 0 ? $" ({errors.Count} failed)" : ""));
            return made;
        }

        /// <summary>The audio file a line has now (any format), or null.</summary>
        static string ExistingFile(string key)
        {
            foreach (var ext in AudioExt)
            {
                string p = OutFolder + "/" + key + ext;
                if (File.Exists(p)) return p;
            }
            return null;
        }

        static bool IsOurs(string path, Dictionary<string, string> baked)
        {
            if (!path.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase)) return false;
            string key = path.Substring(OutFolder.Length + 1, path.Length - OutFolder.Length - 5);
            return baked.TryGetValue(key, out var md5) && md5 == Md5(path);
        }

        /// <summary>Deletes baked files no line uses any more (old text, removed lines). Files replaced by hand stay.</summary>
        static void RemoveUnused(bool ask)
        {
            var keys = new HashSet<string>(Collect().Keys, StringComparer.OrdinalIgnoreCase);
            var baked = ReadBaked();
            var unused = new List<string>();
            if (Directory.Exists(OutFolder))
                foreach (var f in Directory.GetFiles(OutFolder, "*.ogg", SearchOption.AllDirectories))
                {
                    string path = f.Replace('\\', '/');
                    string key = path.Substring(OutFolder.Length + 1, path.Length - OutFolder.Length - 5);
                    if (!keys.Contains(key) && IsOurs(path, baked)) unused.Add(path);
                }
            if (unused.Count == 0) { if (ask) EditorUtility.DisplayDialog("Voice lines", "No unused voice lines.", "OK"); return; }
            if (ask && !EditorUtility.DisplayDialog("Voice lines", $"Delete {unused.Count} baked voice lines nothing uses any more?", "Delete", "Cancel")) return;
            foreach (var path in unused)
            {
                AssetDatabase.DeleteAsset(path);
                baked.Remove(path.Substring(OutFolder.Length + 1, path.Length - OutFolder.Length - 5));
            }
            WriteBaked(baked);
            Debug.Log($"[Voices] removed {unused.Count} unused voice lines");
        }

        // ================================================================== records

        static Dictionary<string, string> ReadBaked()
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(BakedRecord)) return d;
            foreach (var row in File.ReadAllLines(BakedRecord))
            {
                int tab = row.LastIndexOf('\t');
                if (tab > 0 && !row.StartsWith("#")) d[row.Substring(0, tab)] = row.Substring(tab + 1);
            }
            return d;
        }

        static void WriteBaked(Dictionary<string, string> d)
        {
            var sb = new StringBuilder("# Voice files the baker wrote (file key, md5). A file whose md5 differs was replaced by hand and is kept.\n");
            foreach (var kv in d.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase)) sb.Append(kv.Key).Append('\t').Append(kv.Value).Append('\n');
            File.WriteAllText(BakedRecord, sb.ToString(), new UTF8Encoding(false));
        }

        static string Md5(string path)
        {
            using (var md5 = MD5.Create())
            using (var s = File.OpenRead(path))
                return BitConverter.ToString(md5.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
        }

        static void WriteManifest(IEnumerable<ScriptedLine> lines)
        {
            var sb = new StringBuilder();
            sb.Append("Character,File,Where,Text\n");
            foreach (var l in lines.OrderBy(l => l.voice.Folder, StringComparer.OrdinalIgnoreCase).ThenBy(l => l.where).ThenBy(l => l.Key))
            {
                string existing = ExistingFile(l.Key);
                string file = "Assets/Voices/Resources/VoiceLines/" + l.Key + (existing != null ? Path.GetExtension(existing) : ".ogg");
                sb.Append(Csv(l.voice.Folder)).Append(',').Append(Csv(file)).Append(',').Append(Csv(l.where)).Append(',').Append(Csv((l.text ?? "").Replace("\n", " "))).Append('\n');
            }
            File.WriteAllText(Manifest, sb.ToString(), new UTF8Encoding(true));
        }

        static string Csv(string s)
        {
            s = s ?? "";
            return s.IndexOfAny(new[] { ',', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }
    }

    /// <summary>Voice files (baked or dropped in by hand) import small: mono, compressed, loaded when first played.</summary>
    sealed class VoiceLineImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(VoiceLineBaker.OutFolder + "/", StringComparison.OrdinalIgnoreCase)) return;
            var imp = (AudioImporter)assetImporter;
            imp.forceToMono = true;
            imp.loadInBackground = false;
            var s = imp.defaultSampleSettings;
            s.loadType = AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.6f;
            s.preloadAudioData = false;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            imp.defaultSampleSettings = s;
        }
    }
}
