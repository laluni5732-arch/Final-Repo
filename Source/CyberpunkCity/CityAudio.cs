using System;
using UnityEngine;

namespace CyberpunkCity;

public static class CityAudio
{
	private static AudioClip _chime;

	private static AudioClip _hum;

	private const int Rate = 44100;

	public static AudioClip Chime()
	{
		if (_chime != null)
		{
			return _chime;
		}
		int n = 79380;
		float[] data = new float[n];
		Tone(1318.5f, 0f, 0.28f);
		Tone(1046.5f, 0.42f, 0.28f);
		_chime = AudioClip.Create("ElevatorChime", n, 1, 44100, stream: false);
		_chime.SetData(data, 0);
		_chime.hideFlags = HideFlags.DontSave;
		return _chime;
		void Tone(float freq, float start, float amp)
		{
			int num = (int)(start * 44100f);
			for (int i = num; i < n; i++)
			{
				float num2 = (float)(i - num) / 44100f;
				float num3 = Mathf.Exp((0f - num2) * 3.2f) * Mathf.Clamp01(num2 * 400f);
				data[i] += amp * num3 * (Mathf.Sin(MathF.PI * 2f * freq * num2) + 0.35f * Mathf.Sin(MathF.PI * 2f * freq * 2.01f * num2) + 0.12f * Mathf.Sin(MathF.PI * 2f * freq * 3.02f * num2));
			}
		}
	}

	public static AudioClip Hum()
	{
		if (_hum != null)
		{
			return _hum;
		}
		int num = 88200;
		float[] array = new float[num];
		System.Random random = new System.Random(7);
		float num2 = 0f;
		for (int i = 0; i < num; i++)
		{
			float num3 = (float)i / 44100f;
			num2 = Mathf.Lerp(num2, (float)random.NextDouble() * 2f - 1f, 0.02f);
			array[i] = 0.35f * Mathf.Sin(MathF.PI * 100f * num3) + 0.18f * Mathf.Sin(MathF.PI * 200f * num3) + 0.06f * Mathf.Sin(MathF.PI * 600f * num3) + 0.5f * num2;
		}
		int num4 = 2205;
		for (int j = 0; j < num4; j++)
		{
			float t = (float)j / (float)num4;
			array[j] = Mathf.Lerp(array[num - num4 + j], array[j], t);
		}
		_hum = AudioClip.Create("ElevatorHum", num, 1, 44100, stream: false);
		_hum.SetData(array, 0);
		_hum.hideFlags = HideFlags.DontSave;
		return _hum;
	}
}
