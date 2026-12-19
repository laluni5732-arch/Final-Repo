using UnityEngine;

namespace GameHUD
{
    /// <summary>Procedurally synthesised UI / weapon sounds (no audio assets needed), played through one 2D source.</summary>
    public static class HUDAudio
    {
        const int Rate = 44100;
        static AudioSource _source;
        static AudioClip _shot, _shotgun, _swing, _dry, _reload, _pickup, _heal, _hurt, _crack, _click, _deny;

        public static float Volume = 0.8f;

        /// <summary>Every sound played through here (debugging / play tests: e.g. "did a menu make a sound?").</summary>
        public static event System.Action<AudioClip> Played;

        public static void Play(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (clip == null) return;
            Played?.Invoke(clip);
            if (_source == null)
            {
                var go = new GameObject("HUD Audio") { hideFlags = HideFlags.HideAndDontSave };
                Object.DontDestroyOnLoad(go);
                _source = go.AddComponent<AudioSource>();
                _source.spatialBlend = 0f;
                _source.playOnAwake = false;
                _source.ignoreListenerPause = true;   // menu clicks still play while the game is paused
            }
            _source.pitch = pitch;
            _source.PlayOneShot(clip, volume * Volume);
        }

        public static AudioClip Shot => _shot != null ? _shot : (_shot = Make("Shot", 0.32f, (t, n) =>
            n * Mathf.Exp(-t * 26f) * 0.7f + Mathf.Sin(2f * Mathf.PI * 95f * t) * Mathf.Exp(-t * 16f) * 0.6f, 0.35f));

        public static AudioClip Shotgun => _shotgun != null ? _shotgun : (_shotgun = Make("Shotgun", 0.5f, (t, n) =>
            n * Mathf.Exp(-t * 11f) * 0.8f + Mathf.Sin(2f * Mathf.PI * 62f * t) * Mathf.Exp(-t * 9f) * 0.7f, 0.22f));

        public static AudioClip Swing => _swing != null ? _swing : (_swing = Make("Swing", 0.26f, (t, n) =>
            n * Mathf.Pow(Mathf.Sin(Mathf.PI * t / 0.26f), 2f) * 0.45f, 0.08f));

        public static AudioClip DryFire => _dry != null ? _dry : (_dry = Make("Dry", 0.06f, (t, n) =>
            Mathf.Sin(2f * Mathf.PI * 2600f * t) * Mathf.Exp(-t * 160f) * 0.5f + n * Mathf.Exp(-t * 300f) * 0.3f, 1f));

        public static AudioClip Reload => _reload != null ? _reload : (_reload = Make("Reload", 0.32f, (t, n) =>
        {
            float a = Click(t, 0f, 1900f), b = Click(t, 0.17f, 1300f);
            return (a + b) * 0.5f + n * (Mathf.Exp(-t * 90f) + Mathf.Exp(-Mathf.Abs(t - 0.17f) * 90f)) * 0.15f;
        }, 1f));

        public static AudioClip Pickup => _pickup != null ? _pickup : (_pickup = Make("Pickup", 0.2f, (t, n) =>
            Mathf.Sin(2f * Mathf.PI * (t < 0.08f ? 880f : 1320f) * t) * Mathf.Exp(-(t % 0.08f) * 30f) * 0.35f, 1f));

        public static AudioClip HealSound => _heal != null ? _heal : (_heal = Make("Heal", 0.45f, (t, n) =>
            Mathf.Sin(2f * Mathf.PI * (380f + 900f * t) * t) * Mathf.Sin(Mathf.PI * t / 0.45f) * 0.3f, 1f));

        public static AudioClip Hurt => _hurt != null ? _hurt : (_hurt = Make("Hurt", 0.3f, (t, n) =>
            Mathf.Sin(2f * Mathf.PI * 70f * t) * Mathf.Exp(-t * 14f) * 0.8f + n * Mathf.Exp(-t * 40f) * 0.3f, 0.3f));

        public static AudioClip SegmentBreak => _crack != null ? _crack : (_crack = Make("Crack", 0.4f, (t, n) =>
            n * Mathf.Exp(-t * 18f) * 0.45f + Mathf.Sin(2f * Mathf.PI * 2100f * t) * Mathf.Exp(-t * 22f) * 0.25f
            + Mathf.Sin(2f * Mathf.PI * 140f * t) * Mathf.Exp(-t * 10f) * 0.4f, 0.6f));

        public static AudioClip UIClick => _click != null ? _click : (_click = Make("Click", 0.05f, (t, n) =>
            Mathf.Sin(2f * Mathf.PI * 1500f * t) * Mathf.Exp(-t * 120f) * 0.35f, 1f));

        public static AudioClip Deny => _deny != null ? _deny : (_deny = Make("Deny", 0.18f, (t, n) =>
            Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 160f * t)) * Mathf.Exp(-t * 14f) * 0.18f, 1f));

        static float Click(float t, float at, float freq)
        {
            float u = t - at;
            return u < 0f ? 0f : Mathf.Sin(2f * Mathf.PI * freq * u) * Mathf.Exp(-u * 90f);
        }

        /// <summary>Renders <paramref name="f"/>(time, noise) into a clip. <paramref name="noiseSmooth"/> low-passes the noise (1 = raw).</summary>
        static AudioClip Make(string name, float seconds, System.Func<float, float, float> f, float noiseSmooth)
        {
            int n = Mathf.Max(1, (int)(Rate * seconds));
            var data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                lp = Mathf.Lerp(lp, (float)rng.NextDouble() * 2f - 1f, noiseSmooth);
                float t = i / (float)Rate;
                float fadeOut = Mathf.Clamp01((n - i) / (Rate * 0.01f));
                data[i] = Mathf.Clamp(f(t, lp) * fadeOut, -1f, 1f);
            }
            var clip = AudioClip.Create("HUD_" + name, n, 1, Rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontSave;
            return clip;
        }
    }
}
