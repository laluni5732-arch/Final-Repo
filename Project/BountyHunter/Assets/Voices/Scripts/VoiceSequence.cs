using System;
using System.Collections;
using UnityEngine;

namespace Voices
{
    /// <summary>Helpers for scripted conversations: say a line, then wait until it's over (or skipped).</summary>
    public static class VoiceSequence
    {
        /// <summary>How long a line stays up when it has no audio (muted, or no voice on this machine).</summary>
        public static float ReadTime(string text) => Mathf.Clamp(1.1f + (text ?? "").Length * 0.055f, 1.6f, 9f);

        /// <summary>
        /// Says a line and waits until it has finished (in real time, so it works while paused). Silent lines wait
        /// <see cref="ReadTime"/> so the subtitle can be read. <paramref name="skip"/> ends it early; lines whose audio
        /// takes more than <paramref name="maxLoad"/> seconds to make are shown without it.
        /// </summary>
        public static IEnumerator SayAndWait(VoiceProfile profile, string text, Transform speaker = null, string spoken = null,
                                             Func<bool> skip = null, Action<VoiceLine> started = null, float minTime = 0f, float maxLoad = 9f,
                                             float tail = 0.25f)
        {
            var line = Voice.Say(profile, text, speaker, spoken);
            try { started?.Invoke(line); }
            catch (Exception e) { Debug.LogException(e); }
            float t = 0f, read = ReadTime(text);
            bool gaveUp = false;
            while (true)
            {
                yield return null;
                t += Time.unscaledDeltaTime;
                if (skip != null && skip()) { line.Stop(); yield break; }
                if (line.Loading && !line.Done && t > maxLoad) { gaveUp = true; line.Stop(); }
                if (!line.Done) continue;
                float need = line.Silent || gaveUp ? read : minTime;
                if (t >= need) break;
            }
            for (float w = 0f; w < tail; w += Time.unscaledDeltaTime)
            {
                if (skip != null && skip()) yield break;
                yield return null;
            }
        }
    }
}
