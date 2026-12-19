using System;
using System.IO;
using UnityEngine;

namespace Voices
{
    /// <summary>Reads / writes plain PCM .wav files (what the speech helper writes) into AudioClips.</summary>
    public static class WavUtil
    {
        /// <summary>Loads a 16-bit (or 8-bit) PCM .wav into a new clip, trimming silence at both ends. Null if it isn't one.</summary>
        public static AudioClip Load(string path, string clipName = null, bool trim = true)
        {
            try
            {
                return FromBytes(File.ReadAllBytes(path), clipName ?? Path.GetFileNameWithoutExtension(path), trim);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Voices] Couldn't read " + path + ": " + e.Message);
                return null;
            }
        }

        public static AudioClip FromBytes(byte[] b, string clipName, bool trim = true)
        {
            if (b == null || b.Length < 44 || b[0] != 'R' || b[1] != 'I' || b[2] != 'F' || b[3] != 'F') return null;
            int channels = 1, rate = 22050, bits = 16, dataStart = -1, dataLen = 0;
            int pos = 12;
            while (pos + 8 <= b.Length)
            {
                string id = System.Text.Encoding.ASCII.GetString(b, pos, 4);
                int len = BitConverter.ToInt32(b, pos + 4);
                int body = pos + 8;
                if (id == "fmt ")
                {
                    int format = BitConverter.ToInt16(b, body);
                    if (format != 1 && format != -2) return null;   // PCM (or WAVE_FORMAT_EXTENSIBLE)
                    channels = BitConverter.ToInt16(b, body + 2);
                    rate = BitConverter.ToInt32(b, body + 4);
                    bits = BitConverter.ToInt16(b, body + 14);
                }
                else if (id == "data")
                {
                    dataStart = body;
                    dataLen = Mathf.Min(len, b.Length - body);
                    break;
                }
                pos = body + len + (len & 1);
            }
            if (dataStart < 0 || channels < 1 || (bits != 16 && bits != 8)) return null;
            int bytesPer = bits / 8;
            int frames = dataLen / (bytesPer * channels);
            if (frames <= 0) return null;
            var samples = new float[frames * channels];
            if (bits == 16)
                for (int i = 0; i < samples.Length; i++) samples[i] = BitConverter.ToInt16(b, dataStart + i * 2) / 32768f;
            else
                for (int i = 0; i < samples.Length; i++) samples[i] = (b[dataStart + i] - 128) / 128f;

            int first = 0, last = frames - 1;
            if (trim)
            {
                const float Gate = 0.004f;
                while (first < last && Peak(samples, first, channels) < Gate) first++;
                while (last > first && Peak(samples, last, channels) < Gate) last--;
                first = Mathf.Max(0, first - rate / 50);          // keep 20 ms before the first sound
                last = Mathf.Min(frames - 1, last + rate / 10);   // and 100 ms after the last
            }
            int n = last - first + 1;
            if (n <= 0) return null;
            var clip = AudioClip.Create(clipName, n, channels, rate, false);
            if (first == 0 && n == frames) clip.SetData(samples, 0);
            else
            {
                var cut = new float[n * channels];
                Array.Copy(samples, first * channels, cut, 0, cut.Length);
                clip.SetData(cut, 0);
            }
            return clip;
        }

        static float Peak(float[] s, int frame, int ch)
        {
            float m = 0f;
            for (int c = 0; c < ch; c++) m = Mathf.Max(m, Mathf.Abs(s[frame * ch + c]));
            return m;
        }

        /// <summary>Writes 16-bit PCM samples (interleaved) as a .wav file.</summary>
        public static void Write(string path, float[] samples, int channels, int rate)
        {
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var w = new BinaryWriter(fs))
            {
                int dataLen = samples.Length * 2;
                w.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' });
                w.Write(36 + dataLen);
                w.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E' });
                w.Write(new[] { (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
                w.Write(16);
                w.Write((short)1);
                w.Write((short)channels);
                w.Write(rate);
                w.Write(rate * channels * 2);
                w.Write((short)(channels * 2));
                w.Write((short)16);
                w.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' });
                w.Write(dataLen);
                foreach (var f in samples) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(f * 32767f), -32768, 32767));
            }
        }
    }
}
