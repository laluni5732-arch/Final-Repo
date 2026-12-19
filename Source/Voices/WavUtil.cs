using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Voices;

public static class WavUtil
{
	public static AudioClip Load(string path, string clipName = null, bool trim = true)
	{
		try
		{
			return FromBytes(File.ReadAllBytes(path), clipName ?? Path.GetFileNameWithoutExtension(path), trim);
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[Voices] Couldn't read " + path + ": " + ex.Message);
			return null;
		}
	}

	public static AudioClip FromBytes(byte[] b, string clipName, bool trim = true)
	{
		if (b == null || b.Length < 44 || b[0] != 82 || b[1] != 73 || b[2] != 70 || b[3] != 70)
		{
			return null;
		}
		int num = 1;
		int num2 = 22050;
		int num3 = 16;
		int num4 = -1;
		int num5 = 0;
		int num6 = 12;
		while (num6 + 8 <= b.Length)
		{
			string text = Encoding.ASCII.GetString(b, num6, 4);
			int num7 = BitConverter.ToInt32(b, num6 + 4);
			int num8 = num6 + 8;
			if (text == "fmt ")
			{
				int num9 = BitConverter.ToInt16(b, num8);
				if (num9 != 1 && num9 != -2)
				{
					return null;
				}
				num = BitConverter.ToInt16(b, num8 + 2);
				num2 = BitConverter.ToInt32(b, num8 + 4);
				num3 = BitConverter.ToInt16(b, num8 + 14);
			}
			else if (text == "data")
			{
				num4 = num8;
				num5 = Mathf.Min(num7, b.Length - num8);
				break;
			}
			num6 = num8 + num7 + (num7 & 1);
		}
		if (num4 < 0 || num < 1 || (num3 != 16 && num3 != 8))
		{
			return null;
		}
		int num10 = num3 / 8;
		int num11 = num5 / (num10 * num);
		if (num11 <= 0)
		{
			return null;
		}
		float[] array = new float[num11 * num];
		if (num3 == 16)
		{
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = (float)BitConverter.ToInt16(b, num4 + i * 2) / 32768f;
			}
		}
		else
		{
			for (int j = 0; j < array.Length; j++)
			{
				array[j] = (float)(b[num4 + j] - 128) / 128f;
			}
		}
		int k = 0;
		int num12 = num11 - 1;
		if (trim)
		{
			for (; k < num12 && Peak(array, k, num) < 0.004f; k++)
			{
			}
			while (num12 > k && Peak(array, num12, num) < 0.004f)
			{
				num12--;
			}
			k = Mathf.Max(0, k - num2 / 50);
			num12 = Mathf.Min(num11 - 1, num12 + num2 / 10);
		}
		int num13 = num12 - k + 1;
		if (num13 <= 0)
		{
			return null;
		}
		AudioClip audioClip = AudioClip.Create(clipName, num13, num, num2, stream: false);
		if (k == 0 && num13 == num11)
		{
			audioClip.SetData(array, 0);
		}
		else
		{
			float[] array2 = new float[num13 * num];
			Array.Copy(array, k * num, array2, 0, array2.Length);
			audioClip.SetData(array2, 0);
		}
		return audioClip;
	}

	private static float Peak(float[] s, int frame, int ch)
	{
		float num = 0f;
		for (int i = 0; i < ch; i++)
		{
			num = Mathf.Max(num, Mathf.Abs(s[frame * ch + i]));
		}
		return num;
	}

	public static void Write(string path, float[] samples, int channels, int rate)
	{
		using FileStream output = new FileStream(path, FileMode.Create, FileAccess.Write);
		using BinaryWriter binaryWriter = new BinaryWriter(output);
		int num = samples.Length * 2;
		binaryWriter.Write(new byte[4] { 82, 73, 70, 70 });
		binaryWriter.Write(36 + num);
		binaryWriter.Write(new byte[4] { 87, 65, 86, 69 });
		binaryWriter.Write(new byte[4] { 102, 109, 116, 32 });
		binaryWriter.Write(16);
		binaryWriter.Write((short)1);
		binaryWriter.Write((short)channels);
		binaryWriter.Write(rate);
		binaryWriter.Write(rate * channels * 2);
		binaryWriter.Write((short)(channels * 2));
		binaryWriter.Write((short)16);
		binaryWriter.Write(new byte[4] { 100, 97, 116, 97 });
		binaryWriter.Write(num);
		foreach (float num2 in samples)
		{
			binaryWriter.Write((short)Mathf.Clamp(Mathf.RoundToInt(num2 * 32767f), -32768, 32767));
		}
	}
}
