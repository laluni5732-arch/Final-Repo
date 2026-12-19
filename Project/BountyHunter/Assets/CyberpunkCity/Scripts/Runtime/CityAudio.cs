using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>Procedurally synthesised sounds (no audio assets needed).</summary>
    public static class CityAudio
    {
        static AudioClip _chime, _hum;
        const int Rate = 44100;

        /// <summary>Two-tone elevator arrival chime.</summary>
        public static AudioClip Chime()
        {
            if (_chime != null) return _chime;
            int n = (int)(Rate * 1.8f);
            var data = new float[n];
            void Tone(float freq, float start, float amp)
            {
                int s0 = (int)(start * Rate);
                for (int i = s0; i < n; i++)
                {
                    float t = (i - s0) / (float)Rate;
                    float env = Mathf.Exp(-t * 3.2f) * Mathf.Clamp01(t * 400f);
                    data[i] += amp * env * (Mathf.Sin(2f * Mathf.PI * freq * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * freq * 2.01f * t) + 0.12f * Mathf.Sin(2f * Mathf.PI * freq * 3.02f * t));
                }
            }
            Tone(1318.5f, 0f, 0.28f);   // E6
            Tone(1046.5f, 0.42f, 0.28f); // C6
            _chime = AudioClip.Create("ElevatorChime", n, 1, Rate, false);
            _chime.SetData(data, 0);
            _chime.hideFlags = HideFlags.DontSave;
            return _chime;
        }

        /// <summary>Seamless 2 s loop of traction-motor hum with a little cable rumble.</summary>
        public static AudioClip Hum()
        {
            if (_hum != null) return _hum;
            int n = Rate * 2;
            var data = new float[n];
            var rng = new System.Random(7);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                lp = Mathf.Lerp(lp, (float)rng.NextDouble() * 2f - 1f, 0.02f);
                data[i] = 0.35f * Mathf.Sin(2f * Mathf.PI * 50f * t) + 0.18f * Mathf.Sin(2f * Mathf.PI * 100f * t) +
                          0.06f * Mathf.Sin(2f * Mathf.PI * 300f * t) + 0.5f * lp;
            }
            // Crossfade the ends so the loop is seamless.
            int fade = Rate / 20;
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                data[i] = Mathf.Lerp(data[n - fade + i], data[i], k);
            }
            _hum = AudioClip.Create("ElevatorHum", n, 1, Rate, false);
            _hum.SetData(data, 0);
            _hum.hideFlags = HideFlags.DontSave;
            return _hum;
        }
    }
}
