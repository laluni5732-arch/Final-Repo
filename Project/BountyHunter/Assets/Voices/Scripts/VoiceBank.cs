using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Voices
{
    /// <summary>
    /// Finds the audio for a line. Every line is a file:
    /// <c>Assets/Voices/Resources/VoiceLines/&lt;character folder&gt;/&lt;first words&gt;_&lt;code&gt;.ogg</c>
    /// (the code tells two lines that start alike apart). To change a line, replace its file with your own recording
    /// (same name; .ogg, .wav or .mp3) — Assets/Voices/VoiceLines.csv lists every file with its text.
    ///
    /// Lines with no file yet (new dialogue that hasn't been baked) are spoken on the fly by Windows' voices and cached
    /// in persistentDataPath/VoiceCache, so the game never goes silent; Tools ▸ Voices ▸ Bake Voice Lines makes the files.
    /// </summary>
    public static class VoiceBank
    {
        public const string BakedFolder = "VoiceLines";

        static readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        static readonly Dictionary<string, List<Action<AudioClip>>> _inFlight = new Dictionary<string, List<Action<AudioClip>>>();
        static readonly HashSet<string> _missing = new HashSet<string>();
        static readonly HashSet<string> _reported = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _clips.Clear();
            _inFlight.Clear();
            _missing.Clear();
            _reported.Clear();
        }

        /// <summary>The file of a line, without extension: "&lt;folder&gt;/&lt;first words&gt;_&lt;code&gt;" (under Resources/VoiceLines).</summary>
        public static string KeyOf(VoiceProfile p, string spokenText) => (p != null ? p.Folder : "Other") + "/" + FileOf(spokenText);

        /// <summary>The file name of a line (no folder, no extension).</summary>
        public static string FileOf(string spokenText)
        {
            string s = spokenText ?? "";
            var sb = new StringBuilder();
            int words = 0;
            bool gap = false;
            foreach (char raw in s.ToLowerInvariant())
            {
                char c = raw;
                if (c == '\'' || c == '’' || c == '.') continue;   // "can't" -> "cant", "H.S.C." -> "hsc"
                if (char.IsLetterOrDigit(c) && c < 128)
                {
                    if (gap && sb.Length > 0) { sb.Append('-'); words++; }
                    gap = false;
                    if (words >= 7 || sb.Length >= 44) break;
                    sb.Append(c);
                }
                else gap = true;
            }
            if (sb.Length == 0) sb.Append("line");
            unchecked
            {
                uint h = 2166136261;
                foreach (char c in s) h = (h ^ c) * 16777619;
                return sb.ToString().TrimEnd('-') + "_" + (h & 0xffffff).ToString("x6");
            }
        }

        /// <summary>
        /// What the voice actually says for a line of dialogue: stage directions (*hic*) dropped, acronyms spelt out,
        /// symbols read as words.
        /// </summary>
        public static string Spoken(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string s = Regex.Replace(text, @"<[^>]+>", "");                 // rich-text tags
            s = Regex.Replace(s, @"\*[^*]{1,40}\*", " ");                   // *hic*, *crack*
            // Serials and years, read the way people say them: HSC-MED-0002 -> "H.S.C. Med, zero zero zero two",
            // unit 0417 -> "zero four one seven", RJ-40 -> "R. J. 40", 3026 -> "thirty 26".
            s = Regex.Replace(s, @"\bHSC-MED-(\d{4})\b", m => "H.S.C. Med, " + Digits(m.Groups[1].Value));
            s = Regex.Replace(s, @"\bMED-(\d{4})\b", m => "Med, " + Digits(m.Groups[1].Value));
            s = Regex.Replace(s, @"\b0\d{2,3}\b", m => Digits(m.Value));
            s = Regex.Replace(s, @"\b([A-Z]{1,3})-(\d{1,3})\b", m => string.Join(". ", m.Groups[1].Value.ToCharArray()) + ". " + m.Groups[2].Value);
            s = Regex.Replace(s, @"\b30(\d)(\d)\b", m => "thirty " + (m.Groups[1].Value == "0" ? "oh " + m.Groups[2].Value : m.Groups[1].Value + m.Groups[2].Value));
            s = Regex.Replace(s, @"\bHSC\b", "H.S.C.");
            s = Regex.Replace(s, @"\bEMTs\b", "E.M.T.s");
            s = Regex.Replace(s, @"\bEMT\b", "E.M.T.");
            s = Regex.Replace(s, @"\bAUTOCAB\b", "Auto-cab", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\bLV\.?\s*(\d+)", "level $1");
            s = Regex.Replace(s, @"\b24/7\b", "twenty-four seven");
            s = s.Replace("&", " and ").Replace("//", ", ").Replace("—", ", ").Replace("–", ", ").Replace("...", ", ").Replace("…", ", ");
            s = Regex.Replace(s, @"[\u2000-\u2BFF\uE000-\uF8FF]", " ");   // arrows, icons, private-use glyphs
            s = Regex.Replace(s, @"\s+", " ").Trim();
            return s;
        }

        static readonly string[] DigitWords = { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine" };

        static string Digits(string number)
        {
            var sb = new StringBuilder();
            foreach (char c in number) if (c >= '0' && c <= '9') sb.Append(sb.Length > 0 ? " " : "").Append(DigitWords[c - '0']);
            return sb.ToString();
        }

        /// <summary>A clip that's already loaded (null if it still has to be found or made).</summary>
        public static AudioClip Cached(VoiceProfile p, string spokenText) =>
            _clips.TryGetValue(KeyOf(p, spokenText), out var c) ? c : null;

        /// <summary>Is there an audio file for this line (baked or recorded)?</summary>
        public static bool HasFile(VoiceProfile p, string spokenText) =>
            Resources.Load<AudioClip>(BakedFolder + "/" + KeyOf(p, spokenText)) != null;

        /// <summary>Finds or makes the clip for a line; <paramref name="done"/> gets null if there's no way to voice it.</summary>
        public static void Get(VoiceProfile p, string spokenText, Action<AudioClip> done)
        {
            if (string.IsNullOrWhiteSpace(spokenText)) { done?.Invoke(null); return; }
            string key = KeyOf(p, spokenText);
            if (_clips.TryGetValue(key, out var have) && have != null) { done?.Invoke(have); return; }
            if (_missing.Contains(key)) { done?.Invoke(null); return; }

            var clip = Resources.Load<AudioClip>(BakedFolder + "/" + key);
            if (clip == null)
            {
                ReportMissing(p, spokenText, key);
                string cached = CachePath(key);
                if (File.Exists(cached)) clip = WavUtil.Load(cached, key);
            }
            if (clip != null)
            {
                if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
                _clips[key] = clip;
                done?.Invoke(clip);
                return;
            }

            if (_inFlight.TryGetValue(key, out var waiting)) { waiting.Add(done); return; }
            if (!VoiceSynth.Supported) { _missing.Add(key); done?.Invoke(null); return; }
            _inFlight[key] = new List<Action<AudioClip>> { done };
            string path = CachePath(key);
            try { Directory.CreateDirectory(Path.GetDirectoryName(path)); }
            catch (Exception e) { Debug.LogWarning("[Voices] " + e.Message); }
            VoiceSynth.Generate(p, spokenText, path, ok =>
            {
                AudioClip made = ok && File.Exists(path) ? WavUtil.Load(path, key) : null;
                if (made != null) _clips[key] = made;
                else _missing.Add(key);
                if (!_inFlight.TryGetValue(key, out var list)) return;
                _inFlight.Remove(key);
                foreach (var cb in list)
                {
                    try { cb?.Invoke(made); }
                    catch (Exception e) { Debug.LogException(e); }
                }
            });
        }

        /// <summary>Starts loading a line now so it's ready when it's needed (no callback).</summary>
        public static void Prefetch(VoiceProfile p, string text) => Get(p, Spoken(text), null);

        static string CachePath(string key) => Path.Combine(VoiceSynth.CacheFolder, key.Replace('/', Path.DirectorySeparatorChar) + ".wav");

        // ------------------------------------------------------------------ lines with no file (editor)

        /// <summary>Lines heard in the editor that had no audio file: the baker makes them too (Library/VoiceLinesHeard.tsv).</summary>
        public static string HeardLog => Path.Combine(Application.dataPath, "..", "Library", "VoiceLinesHeard.tsv");

        static void ReportMissing(VoiceProfile p, string spokenText, string key)
        {
            if (!Application.isEditor || p == null || !_reported.Add(key)) return;
            try
            {
                File.AppendAllText(HeardLog, p.Folder + "\t" + spokenText.Replace('\t', ' ').Replace('\n', ' ') + "\n");
            }
            catch { }
            Debug.Log($"[Voices] No audio file yet for {key}.ogg (\"{spokenText}\"): Windows speaks it for now. Tools ▸ Voices ▸ Bake Voice Lines makes it.");
        }
    }
}
