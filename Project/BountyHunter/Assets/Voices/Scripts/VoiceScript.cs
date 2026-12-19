using System;
using System.Collections.Generic;

namespace Voices
{
    /// <summary>A line known ahead of time (so it gets an audio file from Tools ▸ Voices ▸ Bake Voice Lines).</summary>
    public readonly struct ScriptedLine
    {
        public readonly VoiceProfile voice;
        public readonly string text;
        /// <summary>Read aloud instead of <see cref="text"/> (null = the text).</summary>
        public readonly string spoken;
        /// <summary>Where it's used (shown in VoiceLines.csv).</summary>
        public readonly string where;

        public ScriptedLine(VoiceProfile voice, string text, string spoken = null, string where = "")
        {
            this.voice = voice;
            this.text = text;
            this.spoken = spoken;
            this.where = where;
        }

        public string SpokenText => VoiceBank.Spoken(string.IsNullOrEmpty(spoken) ? text : spoken);
        /// <summary>The line's file under Resources/VoiceLines, without extension ("Narrator/helix-city-3040_ab12cd").</summary>
        public string Key => VoiceBank.KeyOf(voice, SpokenText);
    }

    /// <summary>
    /// Put this on a static method returning <c>IEnumerable&lt;ScriptedLine&gt;</c> to give its lines audio files
    /// (cutscenes, the tutorial, phone calls, missions, boss taunts, shop talk...). Lines without a file are still
    /// spoken at runtime on Windows; baking gives them the character's real voice.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class VoiceScriptAttribute : Attribute { }

    public static class VoiceScripts
    {
        /// <summary>Every line from every [VoiceScript] method in the project (hero lines in the played hero's voice).</summary>
        public static List<ScriptedLine> All()
        {
            var list = new List<ScriptedLine>();
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                string n = asm.GetName().Name;
                if (n.StartsWith("Unity") || n.StartsWith("System") || n.StartsWith("mscorlib") || n.StartsWith("Mono.")) continue;
                Type[] types;
                try { types = asm.GetTypes(); }
                catch { continue; }
                foreach (var t in types)
                    foreach (var m in t.GetMethods(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
                    {
                        if (m.GetCustomAttributes(typeof(VoiceScriptAttribute), false).Length == 0) continue;
                        if (m.GetParameters().Length != 0) continue;
                        try
                        {
                            if (m.Invoke(null, null) is IEnumerable<ScriptedLine> lines)
                                foreach (var l in lines) list.Add(l);
                        }
                        catch (Exception e) { UnityEngine.Debug.LogException(e); }
                    }
            }
            return list;
        }

        /// <summary>
        /// Every line, once, with the hero's lines in each of <paramref name="heroIds"/>' voices (the hero speaks in
        /// whoever was picked). Keyed by file.
        /// </summary>
        public static Dictionary<string, ScriptedLine> AllForHeroes(IEnumerable<string> heroIds)
        {
            var unique = new Dictionary<string, ScriptedLine>();
            string before = VoiceCast.BakeHeroId;
            try
            {
                foreach (var id in heroIds)
                {
                    VoiceCast.BakeHeroId = id;
                    foreach (var l in All())
                        if (l.voice != null && !string.IsNullOrWhiteSpace(l.SpokenText) && !unique.ContainsKey(l.Key)) unique[l.Key] = l;
                }
            }
            finally { VoiceCast.BakeHeroId = before; }
            return unique;
        }
    }
}
