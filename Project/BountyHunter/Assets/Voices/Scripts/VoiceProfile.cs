using System;
using System.Collections.Generic;
using UnityEngine;

namespace Voices
{
    /// <summary>The Windows speech voice used when a line has no audio file yet (David = male, Zira = female).</summary>
    public enum VoiceBase { Male, Female }

    /// <summary>What the line sounds like it's coming through (applied when it plays, so the audio files stay clean).</summary>
    [Flags]
    public enum VoiceFx
    {
        None = 0,
        /// <summary>Through the holo armband / a phone: narrow band, a little crunch.</summary>
        Radio = 1,
        /// <summary>A hologram: thin, shimmering (chorus) with a short slap-back.</summary>
        Hologram = 2,
        /// <summary>Machines and AIs: metallic chorus and a touch of distortion.</summary>
        Robot = 4,
        /// <summary>Monsters and brutes: heavy distortion and a low growl.</summary>
        Monster = 8,
        /// <summary>A helmet or mask: muffled, boxy.</summary>
        Helmet = 16,
        /// <summary>A big room (rally hall, lobby): a long echo.</summary>
        Hall = 32,
        /// <summary>A reconstructed cyborg (the hero, the daughter): a faint metallic edge on a human voice.</summary>
        Cyborg = 64,
    }

    /// <summary>
    /// How one character sounds.
    ///
    /// Every line a character says is an audio file in <c>Assets/Voices/Resources/VoiceLines/&lt;folder&gt;/</c>
    /// (see <see cref="VoiceBank"/>): replace a file to change a line. The files are made by Tools ▸ Voices ▸ Bake Voice
    /// Lines from <see cref="neural"/> and <see cref="speed"/>. <see cref="playbackPitch"/>, <see cref="fx"/> and
    /// <see cref="volume"/> are applied when a line plays. <see cref="voice"/>, <see cref="rate"/> and
    /// <see cref="pitch"/> are only for lines that have no file yet (spoken on the fly by Windows).
    /// </summary>
    [Serializable]
    public sealed class VoiceProfile
    {
        /// <summary>Stable id (kebab-case). Also the default folder name.</summary>
        public string id = "voice";
        [Tooltip("Folder under Resources/VoiceLines that holds this character's lines (empty = the id).")]
        public string folder = "";
        [Tooltip("The voice the lines are baked with (Kokoro voices): one (\"am_onyx\") or a blend (\"am_onyx*0.6+bm_george*0.4\").")]
        public string neural = "";
        [Tooltip("How fast the baked lines are spoken (1 = normal).")]
        [Range(0.5f, 2f)] public float speed = 1f;
        [Tooltip("Playback speed/pitch (below 1 = deeper and slower; above 1 = higher and faster).")]
        [Range(0.5f, 1.6f)] public float playbackPitch = 1f;
        public VoiceFx fx = VoiceFx.None;
        [Range(0f, 2f)] public float volume = 1f;

        [Header("Fallback (lines with no audio file, Windows only)")]
        public VoiceBase voice = VoiceBase.Male;
        [Tooltip("Speaking rate in percent (-50 slow .. +50 fast).")]
        [Range(-60, 60)] public int rate;
        [Tooltip("Voice pitch in percent (-50 deep .. +50 high).")]
        [Range(-60, 60)] public int pitch;

        public VoiceProfile() { }

        /// <summary>A character voice: <paramref name="neural"/> is the baked voice; female/rate/pitch only for the fallback.</summary>
        public VoiceProfile(string id, string folder, string neural, float speed, bool female, float playbackPitch = 1f, VoiceFx fx = VoiceFx.None,
                            float volume = 1f, int rate = 0, int pitch = 0)
        {
            this.id = id;
            this.folder = folder;
            this.neural = neural;
            this.speed = speed;
            voice = female ? VoiceBase.Female : VoiceBase.Male;
            this.playbackPitch = playbackPitch;
            this.fx = fx;
            this.volume = volume;
            this.rate = rate != 0 ? rate : Mathf.RoundToInt((speed - 1f) * 100f);
            this.pitch = pitch;
            Register(this);
        }

        /// <summary>The same voice with other effects (e.g. a character heard over the armband). Same files.</summary>
        public VoiceProfile With(VoiceFx extra, float? playback = null)
        {
            var p = (VoiceProfile)MemberwiseClone();
            p.fx |= extra;
            if (playback.HasValue) p.playbackPitch = playback.Value;
            return p;
        }

        /// <summary>The same voice without some effects (the hero before the reconstruction). Same files.</summary>
        public VoiceProfile Without(VoiceFx remove)
        {
            var p = (VoiceProfile)MemberwiseClone();
            p.fx &= ~remove;
            return p;
        }

        /// <summary>The folder its lines live in (under Resources/VoiceLines).</summary>
        public string Folder => string.IsNullOrEmpty(folder) ? (string.IsNullOrEmpty(id) ? "Other" : id) : folder;

        public bool IsFemale => voice == VoiceBase.Female;

        /// <summary>The language the baker reads the text in (British voices read British English).</summary>
        public string Lang => !string.IsNullOrEmpty(neural) && neural.TrimStart().StartsWith("b") ? "en-gb" : "en-us";

        public override string ToString() => $"{id} [{Folder}] ({neural} x{speed:0.##}, playback x{playbackPitch:0.##}, {fx})";

        // ------------------------------------------------------------------ every voice, by folder (for the baker)

        static readonly Dictionary<string, VoiceProfile> _byFolder = new Dictionary<string, VoiceProfile>(StringComparer.OrdinalIgnoreCase);

        static void Register(VoiceProfile p)
        {
            if (p != null && !_byFolder.ContainsKey(p.Folder)) _byFolder[p.Folder] = p;
        }

        /// <summary>Every character voice made so far (the cast registers itself when <see cref="VoiceCast"/> loads).</summary>
        public static IEnumerable<VoiceProfile> All => _byFolder.Values;

        public static VoiceProfile ByFolder(string folder) => folder != null && _byFolder.TryGetValue(folder, out var p) ? p : null;
    }
}
