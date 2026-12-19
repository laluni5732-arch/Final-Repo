using UnityEngine;

namespace CyberpunkCity;

public static class CityFacadeHD
{
	public struct Spec
	{
		public Vector4 rect;

		public Vector4 shape;

		public Vector4 trim;

		public Vector4 mood;
	}

	public const float CellMeters = 3.5f;

	public static Spec ForStyle(int style)
	{
		return style switch
		{
			0 => new Spec
			{
				rect = new Vector4(1f / 7f, 1f / 6f, 0.85714287f, 0.8f),
				shape = new Vector4(1f, 0.2f, 1f, 0.72f),
				trim = new Vector4(0.037142854f, 11f / 175f, 4f / 175f, 1f),
				mood = new Vector4(0.34f, 0.03f, 0f, 0.65f)
			}, 
			1 => new Spec
			{
				rect = new Vector4(0f, 0.25f, 1f, 0.75f),
				shape = new Vector4(1f, 0.12f, 1f, 0f),
				trim = Vector4.zero,
				mood = new Vector4(0.3f, 0.12f, 0f, 0.5f)
			}, 
			2 => new Spec
			{
				rect = new Vector4(0.125f, 0.1f, 0.325f, 0.9f),
				shape = new Vector4(2f, 0.26f, 0f, 0.78f),
				trim = new Vector4(1f / 35f, 0f, 1f / 70f, 1f),
				mood = new Vector4(0.32f, 0.05f, 0f, 0.55f)
			}, 
			_ => new Spec
			{
				rect = new Vector4(0f, 0.1f, 1f, 1f),
				shape = new Vector4(1f, 0.05f, 3f, 0f),
				trim = Vector4.zero,
				mood = new Vector4(0.25f, 0.22f, 0f, 0.35f)
			}, 
		};
	}

	private static float Hash(int x, int y, int seed)
	{
		int num = x * 374761393 + y * 668265263 + seed * 1442695041;
		int num2 = (num ^ (num >>> 13)) * 1274126177;
		return (float)(uint)((num2 ^ (num2 >>> 16)) & 0xFFFFFF) / 16777215f;
	}

	private static float Noise(float u, float v, int period, int seed)
	{
		float num = u * (float)period;
		float num2 = v * (float)period;
		int num3 = Mathf.FloorToInt(num);
		int num4 = Mathf.FloorToInt(num2);
		float num5 = num - (float)num3;
		float num6 = num2 - (float)num4;
		num5 = num5 * num5 * (3f - 2f * num5);
		num6 = num6 * num6 * (3f - 2f * num6);
		float a = Hash(W(num3), W(num4), seed);
		float b = Hash(W(num3 + 1), W(num4), seed);
		float a2 = Hash(W(num3), W(num4 + 1), seed);
		return Mathf.Lerp(b: Mathf.Lerp(a2, Hash(W(num3 + 1), W(num4 + 1), seed), num5), a: Mathf.Lerp(a, b, num5), t: num6);
		int W(int i)
		{
			return (i % period + period) % period;
		}
	}

	private static float Fbm(float u, float v, int period, int seed, int octaves)
	{
		float num = 0f;
		float num2 = 0.5f;
		float num3 = 0f;
		for (int i = 0; i < octaves; i++)
		{
			num += Noise(u, v, period << i, seed + i * 31) * num2;
			num3 += num2;
			num2 *= 0.5f;
		}
		return num / num3;
	}

	public static Texture2D Weathering(int style, int seed, int size = 1024)
	{
		Spec spec = ForStyle(style);
		int num = 8;
		float num2 = (float)size / (float)num;
		float[] dark = new float[size * size];
		float num3 = style switch
		{
			1 => 0.7f, 
			3 => 0.35f, 
			_ => 1f, 
		};
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num; j++)
			{
				int num4 = i * num + j;
				float yTop = ((float)i + spec.rect.y) * num2;
				int num5 = ((!(spec.shape.x > 1.5f)) ? 1 : 2);
				for (int k = 0; k < num5; k++)
				{
					float num6 = spec.rect.x;
					float num7 = spec.rect.z;
					if (k == 1)
					{
						num6 = 1f - spec.rect.z;
						num7 = 1f - spec.rect.x;
					}
					float num8 = ((float)j + num6) * num2;
					float num9 = ((float)j + num7) * num2;
					if (num7 - num6 > 0.9f)
					{
						for (int l = 0; l < 3; l++)
						{
							if (!(Hash(num4, l, seed + 21) > 0.6f))
							{
								Streak(Mathf.Lerp(num8, num9, Hash(num4, l, seed + 22)), yTop, num2 * (0.3f + 0.6f * Hash(num4, l, seed + 23)), num2 * 0.03f, 0.22f * num3, num4 * 7 + l);
							}
						}
						continue;
					}
					float num10 = num2 * (0.35f + 0.75f * Hash(num4, k, seed + 1));
					float num11 = (0.12f + 0.2f * Hash(num4, k, seed + 2)) * num3;
					Streak(num8 + num2 * 0.02f, yTop, num10, num2 * 0.022f, num11, num4 * 3 + k);
					Streak(num9 - num2 * 0.02f, yTop, num10 * (0.7f + 0.5f * Hash(num4, k, seed + 3)), num2 * 0.022f, num11, num4 * 3 + k + 1);
					if (Hash(num4, k, seed + 4) < 0.4f)
					{
						Streak((num8 + num9) * 0.5f, yTop, num10 * 0.6f, (num9 - num8) * 0.18f, num11 * 0.45f, num4 * 3 + k + 2);
					}
				}
			}
		}
		Texture2D texture2D = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true, linear: false)
		{
			name = $"FacadeWeathering{style}",
			wrapMode = TextureWrapMode.Repeat,
			filterMode = FilterMode.Trilinear,
			anisoLevel = 4
		};
		Color32[] array = new Color32[size * size];
		for (int m = 0; m < size; m++)
		{
			for (int n = 0; n < size; n++)
			{
				float u = (float)n / (float)size;
				float v = (float)m / (float)size;
				float num12 = Fbm(u, v, 4, seed + 11, 4);
				float num13 = Fbm(u, v, 32, seed + 13, 3);
				float num14 = 0.8f + 0.2f * num12 + 0.06f * (num13 - 0.5f);
				num14 *= 1f - Mathf.Min(0.42f, dark[m * size + n]);
				float num15 = (Fbm(u, v, 8, seed + 17, 2) - 0.5f) * 0.05f;
				Color color = new Color(Mathf.Clamp01(num14 * (1f + num15)), Mathf.Clamp01(num14), Mathf.Clamp01(num14 * (1f - num15 * 0.8f)), 1f);
				array[m * size + n] = color;
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true);
		return texture2D;
		void Streak(float x, float num19, float len, float width, float strength, int s)
		{
			int num16 = Mathf.FloorToInt(x - width * 3f);
			int num17 = Mathf.CeilToInt(x + width * 3f);
			int num18 = Mathf.FloorToInt(num19);
			for (int num20 = Mathf.FloorToInt(num19 - len); num20 <= num18; num20++)
			{
				float num21 = (num19 - (float)num20) / len;
				float num22 = Mathf.Pow(1f - num21, 1.4f);
				float num23 = (Noise((float)num20 / (float)size, (float)s * 0.013f, 64, seed + 5) - 0.5f) * width * 1.5f;
				float num24 = width * (1f + num21 * 0.8f);
				for (int num25 = num16; num25 <= num17; num25++)
				{
					float num26 = ((float)num25 - x - num23) / num24;
					float num27 = strength * Mathf.Exp((0f - num26) * num26) * num22;
					if (!(num27 < 0.002f))
					{
						int num28 = (num25 % size + size) % size;
						int num29 = (num20 % size + size) % size;
						dark[num29 * size + num28] += num27 * (0.75f + 0.5f * Noise((float)num25 / (float)size, (float)num20 / (float)size, 128, seed + 9));
					}
				}
			}
		}
	}
}
