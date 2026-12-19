using System;
using System.Collections.Generic;
using UnityEngine;

namespace Voices
{
    /// <summary>One spoken line: loading, then playing, then done (or stopped).</summary>
    public sealed class VoiceLine
    {
        public VoiceProfile Profile { get; internal set; }
        public string Text { get; internal set; }
        public Transform Speaker { get; internal set; }
        /// <summary>Still being found / generated.</summary>
        public bool Loading { get; internal set; } = true;
        public bool Playing { get; internal set; }
        /// <summary>Over: played to the end, stopped, or there was no audio for it.</summary>
        public bool Done { get; internal set; }
        /// <summary>No audio could be found or made (the text still shows).</summary>
        public bool Silent { get; internal set; }
        /// <summary>Seconds of audio (0 until it's loaded).</summary>
        public float Length { get; internal set; }
        /// <summary>Seconds played so far.</summary>
        public float Time => _source != null && Playing ? _source.time / Mathf.Max(0.01f, Profile != null ? Profile.playbackPitch : 1f) : 0f;
        /// <summary>Loudness right now (0..1), for mouths and hologram flicker.</summary>
        public float Level { get; internal set; }

        /// <summary>Called once when the line is over (also when stopped or silent).</summary>
        public event Action Ended;

        internal AudioSource _source;
        internal float _startedAt;

        public void Stop() => Voice.Stop(this);

        internal void Finish()
        {
            if (Done) return;
            Done = true;
            Playing = false;
            Loading = false;
            try { Ended?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
            Ended = null;
        }
    }

    /// <summary>
    /// Makes characters talk:
    /// <code>
    /// var line = Voice.Say(VoiceCast.Collector, "You work for us now.", npcHead);   // 3D, from the NPC
    /// Voice.Say(VoiceCast.Narrator, "Helix City. 3040.");                           // 2D (narration, calls)
    /// line.Ended += () => ...;   line.Stop();
    /// </code>
    /// Lines come from <see cref="VoiceBank"/> (each character's audio files, or Windows speech for lines with no file yet). The voice
    /// volume is <see cref="Volume"/> (Options ▸ Audio ▸ Voices).
    /// </summary>
    public static class Voice
    {
        /// <summary>Voice volume 0..1 (multiplied with the master volume).</summary>
        public static float Volume = 1f;
        /// <summary>Turns every voice off (Options; tests). Text still shows everywhere.</summary>
        public static bool Muted;

        static readonly List<VoiceLine> _active = new List<VoiceLine>();
        static readonly Stack<AudioSource> _pool = new Stack<AudioSource>();
        static Runner _runner;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _active.Clear();
            _pool.Clear();
            _runner = null;
            Muted = false;
        }

        /// <summary>Lines playing or loading right now.</summary>
        public static IReadOnlyList<VoiceLine> Active => _active;

        /// <summary>
        /// Says <paramref name="text"/> in <paramref name="profile"/>'s voice. With a <paramref name="speaker"/> the
        /// sound comes from there (and follows it); without one it's heard everywhere (narration, armband calls).
        /// <paramref name="spokenOverride"/> is read aloud instead of the text (e.g. "thirty twenty-six" for "3026").
        /// </summary>
        public static VoiceLine Say(VoiceProfile profile, string text, Transform speaker = null, string spokenOverride = null, float delay = 0f)
        {
            var line = new VoiceLine { Profile = profile ?? VoiceCast.Narrator, Text = text ?? "", Speaker = speaker };
            string spoken = VoiceBank.Spoken(string.IsNullOrEmpty(spokenOverride) ? text : spokenOverride);
            if (Muted || string.IsNullOrWhiteSpace(spoken))
            {
                line.Silent = true;
                line.Finish();
                return line;
            }
            EnsureRunner();
            _active.Add(line);
            VoiceBank.Get(line.Profile, spoken, clip =>
            {
                if (line.Done) return;   // stopped while loading
                if (clip == null)
                {
                    line.Silent = true;
                    _active.Remove(line);
                    line.Finish();
                    return;
                }
                if (delay > 0f) _runner.Delay(delay, () => Play(line, clip));
                else Play(line, clip);
            });
            return line;
        }

        /// <summary>Stops a line (its Ended still fires).</summary>
        public static void Stop(VoiceLine line)
        {
            if (line == null || line.Done) return;
            Release(line);
            _active.Remove(line);
            line.Finish();
        }

        /// <summary>Stops everything this speaker is saying.</summary>
        public static void StopSpeaker(Transform speaker)
        {
            if (speaker == null) return;
            for (int i = _active.Count - 1; i >= 0; i--)
                if (_active[i].Speaker == speaker) Stop(_active[i]);
        }

        public static void StopAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--) Stop(_active[i]);
        }

        /// <summary>Is anyone (or this speaker) talking?</summary>
        public static bool IsTalking(Transform speaker = null)
        {
            foreach (var l in _active) if (!l.Done && (speaker == null || l.Speaker == speaker)) return true;
            return false;
        }

        // ================================================================== playback

        static void Play(VoiceLine line, AudioClip clip)
        {
            if (line.Done) return;
            var src = Take();
            line._source = src;
            var p = line.Profile;
            var go = src.gameObject;
            if (line.Speaker != null)
            {
                go.transform.SetParent(line.Speaker, false);
                go.transform.localPosition = Vector3.zero;
                src.spatialBlend = 0.8f;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 3f;
                src.maxDistance = 34f;
                src.dopplerLevel = 0f;
            }
            else
            {
                go.transform.SetParent(_runner.transform, false);
                src.spatialBlend = 0f;
            }
            Configure(go, p.fx);
            src.clip = clip;
            src.pitch = Mathf.Clamp(p.playbackPitch, 0.4f, 2f);
            src.volume = Mathf.Clamp01(Volume * p.volume);
            src.Play();
            line.Loading = false;
            line.Playing = true;
            line.Length = clip.length / Mathf.Max(0.01f, src.pitch);
            line._startedAt = UnityEngine.Time.unscaledTime;
        }

        static void Configure(GameObject go, VoiceFx fx)
        {
            var hp = go.GetComponent<AudioHighPassFilter>();
            var lp = go.GetComponent<AudioLowPassFilter>();
            var dist = go.GetComponent<AudioDistortionFilter>();
            var chorus = go.GetComponent<AudioChorusFilter>();
            var echo = go.GetComponent<AudioEchoFilter>();
            var reverb = go.GetComponent<AudioReverbFilter>();
            hp.enabled = lp.enabled = dist.enabled = chorus.enabled = echo.enabled = reverb.enabled = false;
            hp.cutoffFrequency = 10f;
            lp.cutoffFrequency = 22000f;
            dist.distortionLevel = 0f;

            if ((fx & VoiceFx.Radio) != 0)
            {
                hp.enabled = true; hp.cutoffFrequency = Mathf.Max(hp.cutoffFrequency, 380f); hp.highpassResonanceQ = 1.4f;
                lp.enabled = true; lp.cutoffFrequency = Mathf.Min(lp.cutoffFrequency, 3400f); lp.lowpassResonanceQ = 1.6f;
                dist.enabled = true; dist.distortionLevel = Mathf.Max(dist.distortionLevel, 0.16f);
            }
            if ((fx & VoiceFx.Hologram) != 0)
            {
                hp.enabled = true; hp.cutoffFrequency = Mathf.Max(hp.cutoffFrequency, 180f);
                chorus.enabled = true; chorus.dryMix = 0.7f; chorus.wetMix1 = 0.35f; chorus.wetMix2 = 0.25f; chorus.wetMix3 = 0f;
                chorus.delay = 14f; chorus.rate = 1.6f; chorus.depth = 0.08f;
                echo.enabled = true; echo.delay = 48f; echo.decayRatio = 0.18f; echo.dryMix = 1f; echo.wetMix = 0.22f;
            }
            if ((fx & VoiceFx.Robot) != 0)
            {
                chorus.enabled = true; chorus.dryMix = 0.65f; chorus.wetMix1 = 0.45f; chorus.wetMix2 = 0.45f; chorus.wetMix3 = 0.2f;
                chorus.delay = 7f; chorus.rate = 0.35f; chorus.depth = 0.04f;
                echo.enabled = true; echo.delay = 11f; echo.decayRatio = 0.42f; echo.dryMix = 1f; echo.wetMix = 0.38f;
                dist.enabled = true; dist.distortionLevel = Mathf.Max(dist.distortionLevel, 0.12f);
            }
            if ((fx & VoiceFx.Cyborg) != 0 && (fx & VoiceFx.Robot) == 0)
            {
                // A human voice with a faint machine edge: light chorus and a very short metallic slap.
                chorus.enabled = true; chorus.dryMix = 0.85f; chorus.wetMix1 = 0.22f; chorus.wetMix2 = 0.14f; chorus.wetMix3 = 0f;
                chorus.delay = 6f; chorus.rate = 0.25f; chorus.depth = 0.025f;
                echo.enabled = true; echo.delay = 8f; echo.decayRatio = 0.25f; echo.dryMix = 1f; echo.wetMix = 0.16f;
            }
            if ((fx & VoiceFx.Monster) != 0)
            {
                dist.enabled = true; dist.distortionLevel = Mathf.Max(dist.distortionLevel, 0.42f);
                lp.enabled = true; lp.cutoffFrequency = Mathf.Min(lp.cutoffFrequency, 3000f);
            }
            if ((fx & VoiceFx.Helmet) != 0)
            {
                lp.enabled = true; lp.cutoffFrequency = Mathf.Min(lp.cutoffFrequency, 2100f); lp.lowpassResonanceQ = 2f;
                echo.enabled = true; echo.delay = 9f; echo.decayRatio = 0.3f; echo.dryMix = 1f; echo.wetMix = 0.3f;
            }
            if ((fx & VoiceFx.Hall) != 0)
            {
                reverb.enabled = true;
                reverb.reverbPreset = AudioReverbPreset.Auditorium;
            }
        }

        static AudioSource Take()
        {
            while (_pool.Count > 0)
            {
                var s = _pool.Pop();
                if (s != null) { s.gameObject.SetActive(true); return s; }
            }
            var go = new GameObject("Voice");
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.ignoreListenerPause = false;
            go.AddComponent<AudioHighPassFilter>();
            go.AddComponent<AudioLowPassFilter>();
            go.AddComponent<AudioDistortionFilter>();
            go.AddComponent<AudioChorusFilter>();
            go.AddComponent<AudioEchoFilter>();
            go.AddComponent<AudioReverbFilter>();
            return src;
        }

        static void Release(VoiceLine line)
        {
            var src = line._source;
            line._source = null;
            if (src == null) return;
            src.Stop();
            src.clip = null;
            if (_runner != null)
            {
                src.transform.SetParent(_runner.transform, false);
                src.gameObject.SetActive(false);
                _pool.Push(src);
            }
            else UnityEngine.Object.Destroy(src.gameObject);
        }

        static void EnsureRunner()
        {
            if (_runner != null) return;
            var go = new GameObject("[Voices]");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<Runner>();
        }

        static readonly float[] _probe = new float[256];

        sealed class Runner : MonoBehaviour
        {
            readonly List<(float at, Action act)> _delayed = new List<(float, Action)>();

            public void Delay(float seconds, Action act) => _delayed.Add((UnityEngine.Time.unscaledTime + seconds, act));

            void Update()
            {
                for (int i = _delayed.Count - 1; i >= 0; i--)
                {
                    if (UnityEngine.Time.unscaledTime < _delayed[i].at) continue;
                    var a = _delayed[i].act;
                    _delayed.RemoveAt(i);
                    try { a?.Invoke(); }
                    catch (Exception e) { Debug.LogException(e); }
                }
                for (int i = _active.Count - 1; i >= 0; i--)
                {
                    var l = _active[i];
                    if (l.Done) { _active.RemoveAt(i); continue; }
                    if (!l.Playing) continue;
                    var src = l._source;
                    // A speaker that was destroyed takes its voice with it.
                    bool lost = src == null || (l.Speaker == null && src.spatialBlend > 0f);
                    bool ended = lost || (!src.isPlaying && !AudioListener.pause && UnityEngine.Time.unscaledTime - l._startedAt > 0.1f);
                    if (ended)
                    {
                        Release(l);
                        _active.RemoveAt(i);
                        l.Finish();
                        continue;
                    }
                    src.volume = Mathf.Clamp01(Volume * (l.Profile != null ? l.Profile.volume : 1f));
                    src.GetOutputData(_probe, 0);
                    float sum = 0f;
                    for (int k = 0; k < _probe.Length; k++) sum += _probe[k] * _probe[k];
                    l.Level = Mathf.Clamp01(Mathf.Sqrt(sum / _probe.Length) * 6f);
                }
            }
        }
    }
}
