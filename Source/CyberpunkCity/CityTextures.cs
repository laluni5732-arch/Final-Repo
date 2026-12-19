using System;
using UnityEngine;

namespace CyberpunkCity;

public static class CityTextures
{
	public const int FacadeCells = 8;

	public const int GlyphCells = 16;

	public const int AdCells = 4;

	private static readonly Color[] WindowPalette = new Color[8]
	{
		new Color(1f, 0.7f, 0.42f),
		new Color(1f, 0.8f, 0.58f),
		new Color(1f, 0.88f, 0.72f),
		new Color(0.82f, 0.88f, 1f),
		new Color(0.92f, 0.95f, 1f),
		new Color(0.45f, 0.62f, 1f),
		new Color(1f, 0.35f, 0.75f),
		new Color(0.35f, 0.95f, 1f)
	};

	private static readonly float[] WindowWeights = new float[8] { 0.24f, 0.22f, 0.14f, 0.18f, 0.12f, 0.05f, 0.025f, 0.025f };

	public static readonly Color[] NeonColors = new Color[8]
	{
		new Color(1f, 0.1f, 0.55f),
		new Color(0.05f, 0.9f, 1f),
		new Color(0.65f, 0.2f, 1f),
		new Color(1f, 0.85f, 0.1f),
		new Color(0.2f, 1f, 0.4f),
		new Color(1f, 0.35f, 0.05f),
		new Color(1f, 0.08f, 0.15f),
		new Color(0.15f, 0.35f, 1f)
	};

	private static Texture2D NewTex(string name, int w, int h, bool linear = false, TextureWrapMode wrap = TextureWrapMode.Repeat)
	{
		return new Texture2D(w, h, TextureFormat.RGBA32, mipChain: true, linear)
		{
			name = name,
			wrapMode = wrap,
			filterMode = FilterMode.Trilinear,
			anisoLevel = 4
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
		float a = Hash(Wrap(num3), Wrap(num4), seed);
		float b = Hash(Wrap(num3 + 1), Wrap(num4), seed);
		float a2 = Hash(Wrap(num3), Wrap(num4 + 1), seed);
		return Mathf.Lerp(b: Mathf.Lerp(a2, Hash(Wrap(num3 + 1), Wrap(num4 + 1), seed), num5), a: Mathf.Lerp(a, b, num5), t: num6);
		int Wrap(int i)
		{
			return (i % period + period) % period;
		}
	}

	private static float Fbm(float u, float v, int period, int seed, int octaves = 4)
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

	private static Color PickWindowColor(System.Random r)
	{
		double num = r.NextDouble();
		double num2 = 0.0;
		for (int i = 0; i < WindowWeights.Length; i++)
		{
			num2 += (double)WindowWeights[i];
			if (num <= num2)
			{
				return WindowPalette[i];
			}
		}
		return WindowPalette[0];
	}

	private static void Fill(Color32[] px, int w, int x0, int y0, int x1, int y1, Color32 c)
	{
		for (int i = y0; i < y1; i++)
		{
			for (int j = x0; j < x1; j++)
			{
				px[i * w + j] = c;
			}
		}
	}

	public static void Facade(int style, Color wall, int seed, out Texture2D albedo, out Texture2D emission, int size = 512)
	{
		albedo = NewTex($"Facade{style}_Albedo", size, size);
		emission = NewTex($"Facade{style}_Emission", size, size);
		Color32[] array = new Color32[size * size];
		Color32[] array2 = new Color32[size * size];
		System.Random random = new System.Random(seed);
		int num = size / 8;
		Color color = new Color(0.035f, 0.045f, 0.065f);
		for (int i = 0; i < size; i++)
		{
			for (int j = 0; j < size; j++)
			{
				float num2 = Fbm((float)j / (float)size, (float)i / (float)size, 8, seed);
				float num3 = Noise((float)j / (float)size, (float)i / (float)size * 0.15f, 32, seed + 7);
				Color color2 = wall * (0.75f + 0.45f * num2) * (0.85f + 0.15f * num3);
				color2.a = 0.25f + 0.2f * num2;
				array[i * size + j] = color2;
				array2[i * size + j] = new Color32(0, 0, 0, byte.MaxValue);
			}
		}
		float num4 = ((style == 3) ? 0.3f : 0.38f);
		for (int k = 0; k < 8; k++)
		{
			float num5 = (float)random.NextDouble();
			Color color3 = PickWindowColor(random);
			int num6 = 0;
			Color color4 = Color.black;
			float num7 = 0f;
			for (int l = 0; l < 8; l++)
			{
				int num8 = l * num;
				int num9 = k * num;
				RectInt[] array3;
				switch (style)
				{
				case 0:
					array3 = new RectInt[1]
					{
						new RectInt(num8 + num / 7, num9 + num / 6, num - 2 * (num / 7), num - num / 6 - num / 5)
					};
					break;
				case 1:
					array3 = new RectInt[1]
					{
						new RectInt(num8, num9 + num / 4, num, num / 2)
					};
					break;
				case 2:
				{
					int num10 = num / 5;
					array3 = new RectInt[2]
					{
						new RectInt(num8 + num / 8, num9 + num / 10, num10, num - num / 5),
						new RectInt(num8 + num - num / 8 - num10, num9 + num / 10, num10, num - num / 5)
					};
					break;
				}
				default:
					array3 = new RectInt[1]
					{
						new RectInt(num8, num9 + num / 10, num, num - num / 10)
					};
					break;
				}
				bool flag;
				Color color5;
				float num11;
				if (num5 < 0.12f)
				{
					flag = random.NextDouble() < 0.9;
					color5 = color3;
					num11 = 0.85f;
				}
				else if (num5 < 0.22f)
				{
					flag = random.NextDouble() < 0.05;
					color5 = PickWindowColor(random);
					num11 = 0.6f;
				}
				else if (style == 1)
				{
					if (num6 <= 0)
					{
						num6 = 1 + random.Next(4);
						color4 = PickWindowColor(random);
						num7 = ((random.NextDouble() < (double)num4) ? (0.5f + (float)random.NextDouble() * 0.5f) : 0f);
					}
					num6--;
					flag = num7 > 0f;
					color5 = color4;
					num11 = num7;
				}
				else
				{
					flag = random.NextDouble() < (double)num4;
					color5 = PickWindowColor(random);
					num11 = 0.45f + (float)random.NextDouble() * 0.55f;
				}
				bool flag2 = style != 3 && random.NextDouble() < 0.3;
				bool flag3 = style != 3 && random.NextDouble() < 0.4;
				RectInt[] array4 = array3;
				for (int m = 0; m < array4.Length; m++)
				{
					RectInt rectInt = array4[m];
					for (int n = rectInt.yMin; n < rectInt.yMax; n++)
					{
						for (int num12 = rectInt.xMin; num12 < rectInt.xMax; num12++)
						{
							bool flag4 = style == 3 && (num12 % (num / 4) == 0 || n % (num / 2) == 0);
							bool num13 = num12 == rectInt.xMin || num12 == rectInt.xMax - 1 || n == rectInt.yMin || n == rectInt.yMax - 1 || flag4;
							int num14 = n * size + num12;
							if (num13)
							{
								array[num14] = new Color(0.08f, 0.08f, 0.1f, 0.5f);
								continue;
							}
							float num15 = 0.8f + 0.2f * Hash(num12 / 6, n / 40, seed);
							Color color6 = color * num15;
							color6.a = 0.92f;
							array[num14] = color6;
							if (flag)
							{
								float num16 = num11;
								float t = (float)(n - rectInt.yMin) / (float)Mathf.Max(1, rectInt.height);
								if (flag3)
								{
									num16 *= Mathf.Lerp(1.15f, 0.55f, t);
								}
								if (flag2 && (n - rectInt.yMin) / 3 % 2 == 0)
								{
									num16 *= 0.45f;
								}
								if (style == 3)
								{
									int x = num12 / (num / 4);
									int y = n / (num / 2);
									num16 = ((Hash(x, y, seed + 3) < 0.45f) ? 0.06f : (num11 * (0.75f + 0.25f * Hash(x, y, seed + 9))));
								}
								array2[num14] = color5 * num16;
							}
						}
					}
				}
			}
		}
		albedo.SetPixels32(array);
		albedo.Apply(updateMipmaps: true);
		emission.SetPixels32(array2);
		emission.Apply(updateMipmaps: true);
	}

	private static RectInt[] WindowRects(int style, int x0, int y0, int cell)
	{
		switch (style)
		{
		case 0:
			return new RectInt[1]
			{
				new RectInt(x0 + cell / 7, y0 + cell / 6, cell - 2 * (cell / 7), cell - cell / 6 - cell / 5)
			};
		case 1:
			return new RectInt[1]
			{
				new RectInt(x0, y0 + cell / 4, cell, cell / 2)
			};
		case 2:
		{
			int num = cell / 5;
			return new RectInt[2]
			{
				new RectInt(x0 + cell / 8, y0 + cell / 10, num, cell - cell / 5),
				new RectInt(x0 + cell - cell / 8 - num, y0 + cell / 10, num, cell - cell / 5)
			};
		}
		default:
			return new RectInt[1]
			{
				new RectInt(x0, y0 + cell / 10, cell, cell - cell / 10)
			};
		}
	}

	public static void FacadeRelief(int style, int size, out Texture2D normal, out Texture2D mask)
	{
		int num = size / 8;
		int num2 = Mathf.Max(2, size / 256);
		float[] array = new float[size * size];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = 1f;
		}
		for (int j = 0; j < size; j++)
		{
			if (style != 3 && j % num < num2 * 2)
			{
				for (int k = 0; k < size; k++)
				{
					array[j * size + k] = 1.06f;
				}
			}
		}
		for (int l = 0; l < 8; l++)
		{
			for (int m = 0; m < 8; m++)
			{
				RectInt[] array2 = WindowRects(style, m * num, l * num, num);
				for (int n = 0; n < array2.Length; n++)
				{
					RectInt rectInt = array2[n];
					for (int num3 = rectInt.yMin; num3 < rectInt.yMax; num3++)
					{
						for (int num4 = rectInt.xMin; num4 < rectInt.xMax; num4++)
						{
							bool flag = num4 - rectInt.xMin < num2 || rectInt.xMax - 1 - num4 < num2 || num3 - rectInt.yMin < num2 || rectInt.yMax - 1 - num3 < num2;
							bool flag2 = style == 3 && (num4 % (num / 4) < num2 || num3 % (num / 2) < num2);
							array[num3 * size + num4] = (flag ? 0.86f : (flag2 ? 0.8f : 0.62f));
						}
					}
				}
			}
		}
		normal = NewTex($"Facade{style}_Normal", size, size, linear: true);
		mask = NewTex($"Facade{style}_DetailMask", size, size, linear: true);
		Color32[] array3 = new Color32[size * size];
		Color32[] array4 = new Color32[size * size];
		for (int num5 = 0; num5 < size; num5++)
		{
			for (int num6 = 0; num6 < size; num6++)
			{
				int num7 = (num6 + size - 1) % size;
				int num8 = (num6 + 1) % size;
				int num9 = (num5 + size - 1) % size;
				int num10 = (num5 + 1) % size;
				float num11 = (array[num5 * size + num8] - array[num5 * size + num7]) * 9f;
				float num12 = (array[num10 * size + num6] - array[num9 * size + num6]) * 9f;
				Vector3 normalized = new Vector3(0f - num11, 0f - num12, 1f).normalized;
				array3[num5 * size + num6] = new Color(normalized.x * 0.5f + 0.5f, normalized.y * 0.5f + 0.5f, normalized.z * 0.5f + 0.5f, 1f);
				byte a = (byte)((array[num5 * size + num6] >= 0.99f) ? 255u : 0u);
				array4[num5 * size + num6] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, a);
			}
		}
		normal.SetPixels32(array3);
		normal.Apply(updateMipmaps: true);
		mask.SetPixels32(array4);
		mask.Apply(updateMipmaps: true);
	}

	private static Color32 Asphalt(float u, float v, int seed, int period)
	{
		float num = Fbm(u, v, period, seed);
		float num2 = Hash((int)(u * 1024f), (int)(v * 1024f), seed);
		float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.68f, Fbm(u, v, 3, seed + 99, 3)));
		float num3 = 0.055f + 0.035f * num + 0.02f * num2;
		num3 *= Mathf.Lerp(1f, 0.6f, t);
		return new Color(num3, num3, num3 * 1.1f, Mathf.Lerp(0.55f, 0.97f, t));
	}

	public static Texture2D Road(int seed)
	{
		int num = 256;
		int num2 = 512;
		Texture2D texture2D = NewTex("Road", num, num2);
		Color32[] array = new Color32[num * num2];
		for (int i = 0; i < num2; i++)
		{
			for (int j = 0; j < num; j++)
			{
				float num3 = (float)j / (float)num;
				float num4 = (float)i / (float)num2;
				Color color = Asphalt(num3, num4, seed, 4);
				float num5 = 0f;
				Color color2 = new Color(0.8f, 0.8f, 0.8f);
				if (Mathf.Abs(num3 - 0.04f) < 0.008f || Mathf.Abs(num3 - 0.96f) < 0.008f)
				{
					num5 = 1f;
				}
				if (Mathf.Abs(num3 - 0.488f) < 0.006f || Mathf.Abs(num3 - 0.512f) < 0.006f)
				{
					num5 = 1f;
					color2 = new Color(0.95f, 0.65f, 0.1f);
				}
				if ((Mathf.Abs(num3 - 0.27f) < 0.006f || Mathf.Abs(num3 - 0.73f) < 0.006f) && num4 * 4f % 1f < 0.5f)
				{
					num5 = 1f;
				}
				if (num5 > 0f)
				{
					float t = Noise(num3 * 4f, num4 * 8f, 16, seed + 5);
					color = Color.Lerp(color, color2 * 0.7f, 0.85f * Mathf.SmoothStep(0.15f, 0.5f, t));
					color.a = 0.6f;
				}
				array[i * num + j] = color;
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true);
		return texture2D;
	}

	public static Texture2D AsphaltPlain(int seed)
	{
		int num = 256;
		Texture2D texture2D = NewTex("Asphalt", num, num);
		Color32[] array = new Color32[num * num];
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num; j++)
			{
				array[i * num + j] = Asphalt((float)j / (float)num, (float)i / (float)num, seed, 4);
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true);
		return texture2D;
	}

	public static Texture2D Sidewalk(int seed)
	{
		int num = 256;
		Texture2D texture2D = NewTex("Sidewalk", num, num);
		Color32[] array = new Color32[num * num];
		int num2 = num / 4;
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num; j++)
			{
				float num3 = Fbm((float)j / (float)num, (float)i / (float)num, 8, seed);
				float num4 = 0.9f + 0.2f * Hash(j / num2, i / num2, seed);
				float num5 = (0.11f + 0.06f * num3) * num4;
				bool flag = j % num2 < 2 || i % num2 < 2;
				if (flag)
				{
					num5 *= 0.45f;
				}
				float t = Mathf.InverseLerp(0.45f, 0.7f, Fbm((float)j / (float)num, (float)i / (float)num, 2, seed + 4, 3));
				array[i * num + j] = new Color(num5 * 0.95f, num5, num5 * 1.1f, flag ? 0.85f : Mathf.Lerp(0.4f, 0.9f, t));
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true);
		return texture2D;
	}

	public static Texture2D Roof(int seed)
	{
		int num = 256;
		Texture2D texture2D = NewTex("Roof", num, num);
		Color32[] array = new Color32[num * num];
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num; j++)
			{
				float num2 = Fbm((float)j / (float)num, (float)i / (float)num, 8, seed);
				float num3 = 0.07f + 0.06f * num2 + 0.03f * Hash(j, i, seed);
				if (j % 64 < 2)
				{
					num3 *= 0.6f;
				}
				array[i * num + j] = new Color(num3, num3 * 0.98f, num3 * 1.05f, 0.3f);
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true);
		return texture2D;
	}

	public static Texture2D Panels(int seed)
	{
		int num = 256;
		Texture2D texture2D = NewTex("Panels", num, num);
		Color32[] array = new Color32[num * num];
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num; j++)
			{
				float num2 = Fbm((float)j / (float)num, (float)i / (float)num * 0.2f, 16, seed, 3);
				float num3 = 0.6f + 0.4f * num2;
				bool flag = j % 128 < 2 || i % 64 < 2;
				if (flag)
				{
					num3 *= 0.5f;
				}
				byte b = (byte)(Mathf.Clamp01(num3) * 255f);
				array[i * num + j] = new Color32(b, b, b, (byte)(flag ? 80u : 170u));
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true);
		return texture2D;
	}

	public static Texture2D InteriorFloor(int seed)
	{
		int num = 256;
		int num2 = num / 4;
		Texture2D texture2D = NewTex("InteriorFloor", num, num);
		Color32[] array = new Color32[num * num];
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num; j++)
			{
				int num3 = j / num2;
				int num4 = i / num2;
				float num5 = Fbm((float)j / (float)num, (float)i / (float)num, 8, seed);
				float num6 = (((num3 + num4) % 2 == 0) ? 0.09f : 0.14f) * (0.85f + 0.3f * num5) * (0.9f + 0.2f * Hash(num3, num4, seed));
				bool flag = j % num2 < 2 || i % num2 < 2;
				if (flag)
				{
					num6 = 0.03f;
				}
				float t = Fbm((float)j / (float)num, (float)i / (float)num, 3, seed + 5, 3);
				array[i * num + j] = new Color(num6, num6 * 0.97f, num6 * 1.05f, flag ? 0.25f : Mathf.Lerp(0.85f, 0.45f, t));
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true);
		return texture2D;
	}

	public static Texture2D InteriorWall(int seed)
	{
		int num = 256;
		Texture2D texture2D = NewTex("InteriorWall", num, num);
		Color32[] array = new Color32[num * num];
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num; j++)
			{
				float u = (float)j / (float)num;
				float num2 = (float)i / (float)num;
				float num3 = Fbm(u, num2, 8, seed);
				float num4 = Noise(u, num2 * 0.1f, 32, seed + 3);
				Color color = new Color(0.25f, 0.24f, 0.29f) * (0.8f + 0.35f * num3) * (0.9f + 0.1f * num4);
				if (num2 < 0.22f)
				{
					color = new Color(0.1f, 0.1f, 0.13f) * (0.85f + 0.3f * num3);
				}
				if (Mathf.Abs(num2 - 0.22f) < 0.008f)
				{
					color = new Color(0.05f, 0.05f, 0.06f);
				}
				color *= Mathf.Lerp(0.75f, 1f, Mathf.Clamp01(num2 * 4f));
				color.a = ((num2 < 0.22f) ? 0.55f : 0.3f);
				array[i * num + j] = color;
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true);
		return texture2D;
	}

	public static Texture2D InteriorCeiling(int seed)
	{
		int num = 256;
		int num2 = num / 4;
		Texture2D texture2D = NewTex("InteriorCeiling", num, num);
		Color32[] array = new Color32[num * num];
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num; j++)
			{
				float num3 = Fbm((float)j / (float)num, (float)i / (float)num, 8, seed);
				float num4 = (0.16f + 0.05f * num3) * (0.9f + 0.2f * Hash(j / num2, i / num2, seed));
				if (j % num2 < 3 || i % num2 < 3)
				{
					num4 = 0.06f;
				}
				array[i * num + j] = new Color(num4, num4, num4 * 1.05f, 0.2f);
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true);
		return texture2D;
	}

	private static void Stroke(Color32[] px, int w, int x0, int y0, int x1, int y1, int thick)
	{
		int num = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));
		for (int i = 0; i <= num; i++)
		{
			float t = ((num == 0) ? 0f : ((float)i / (float)num));
			int num2 = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t));
			int num3 = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
			for (int j = -thick / 2; j <= thick / 2; j++)
			{
				for (int k = -thick / 2; k <= thick / 2; k++)
				{
					int num4 = num2 + k;
					int num5 = num3 + j;
					if (num4 >= 0 && num5 >= 0 && num4 < w && num5 < w)
					{
						px[num5 * w + num4] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue);
					}
				}
			}
		}
	}

	public static Texture2D Glyphs(int seed, int size = 512)
	{
		Texture2D texture2D = NewTex("NeonGlyphs", size, size);
		Color32[] array = new Color32[size * size];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = new Color32(0, 0, 0, byte.MaxValue);
		}
		System.Random random = new System.Random(seed);
		int num = size / 16;
		int num2 = num / 6;
		int grid = 4;
		for (int j = 0; j < 16; j++)
		{
			for (int k = 0; k < 16; k++)
			{
				int ox = k * num + num2;
				int oy = j * num + num2;
				int span = num - 2 * num2;
				int num3 = 2 + random.Next(3);
				for (int l = 0; l < num3; l++)
				{
					int num4 = random.Next(grid + 1);
					int num5 = random.Next(grid + 1);
					int num6 = random.Next(5);
					int n = num4;
					int n2 = num5;
					if (num6 <= 1)
					{
						n = random.Next(grid + 1);
					}
					else if (num6 <= 3)
					{
						n2 = random.Next(grid + 1);
					}
					else
					{
						n = Mathf.Clamp(num4 + (random.Next(2) * 2 - 1) * 2, 0, grid);
						n2 = Mathf.Clamp(num5 + 2, 0, grid);
					}
					Stroke(array, size, NodeX(num4), NodeY(num5), NodeX(n), NodeY(n2), 3);
				}
				int NodeX(int num7)
				{
					return ox + num7 * span / grid;
				}
				int NodeY(int num7)
				{
					return oy + num7 * span / grid;
				}
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true);
		return texture2D;
	}

	public static Texture2D Ads(int seed, Texture2D glyphs, int size = 1024)
	{
		Texture2D texture2D = NewTex("BillboardAds", size, size, linear: false, TextureWrapMode.Clamp);
		Color32[] array = new Color32[size * size];
		System.Random random = new System.Random(seed);
		int num = size / 4;
		Color[] neonColors = NeonColors;
		Color32[] pixels = glyphs.GetPixels32();
		int width = glyphs.width;
		int num2 = width / 16;
		for (int i = 0; i < 4; i++)
		{
			for (int j = 0; j < 4; j++)
			{
				Color color = neonColors[random.Next(neonColors.Length)];
				Color color2 = neonColors[random.Next(neonColors.Length)];
				int num3 = random.Next(4);
				float x = 0.3f + (float)random.NextDouble() * 0.4f;
				float y = 0.35f + (float)random.NextDouble() * 0.3f;
				int num4 = random.Next(16);
				int num5 = random.Next(10);
				for (int k = 0; k < num; k++)
				{
					for (int l = 0; l < num; l++)
					{
						float num6 = (float)l / (float)num;
						float num7 = (float)k / (float)num;
						Color color3 = Color.Lerp(color, color2, num7) * 0.18f;
						switch (num3)
						{
						case 0:
						{
							float num9 = Vector2.Distance(new Vector2(num6, num7), new Vector2(x, y));
							if (Mathf.Abs(num9 - 0.22f) < 0.035f)
							{
								color3 = color;
							}
							else if (num9 < 0.12f)
							{
								color3 = color2 * 0.9f;
							}
							break;
						}
						case 1:
							if ((num6 + num7) * 6f % 1f < 0.45f)
							{
								color3 = Color.Lerp(color, color2, num6) * 0.75f;
							}
							break;
						case 2:
						{
							float num10 = Vector2.Distance(new Vector2(num6, num7), new Vector2(0.5f, 0.62f));
							bool flag = num7 < 0.42f && Mathf.Abs(num6 - 0.5f) < 0.32f - (0.42f - num7) * -0.2f;
							if (num10 < 0.17f || flag)
							{
								color3 = Color.Lerp(color2, color, num7) * 0.85f;
							}
							if (num10 < 0.17f && Mathf.Abs(num7 - 0.64f) < 0.015f)
							{
								color3 = Color.white;
							}
							break;
						}
						default:
						{
							int x2 = (int)(num6 * 12f);
							float num8 = 0.2f + 0.7f * Hash(x2, j + i * 7, seed);
							if (num7 < num8 && num6 * 12f % 1f < 0.7f)
							{
								color3 = Color.Lerp(color, color2, num7 / num8);
							}
							break;
						}
						}
						if (num7 < 0.2f && num7 > 0.04f && num6 > 0.05f && num6 < 0.95f)
						{
							float num11 = (num6 - 0.05f) / 0.9f * 6f;
							float num12 = (num7 - 0.04f) / 0.16f;
							int value = (num5 + (int)num11) * num2 + (int)(num11 % 1f * (float)num2);
							int value2 = num4 * num2 + (int)(num12 * (float)num2);
							if (pixels[Mathf.Clamp(value2, 0, width - 1) * width + Mathf.Clamp(value, 0, width - 1)].r > 128)
							{
								color3 = Color.white * 0.95f;
							}
						}
						if (k % 4 == 0)
						{
							color3 *= 0.75f;
						}
						if (l < 4 || k < 4 || l >= num - 4 || k >= num - 4)
						{
							color3 = color;
						}
						color3.a = 1f;
						array[(i * num + k) * size + j * num + l] = color3;
					}
				}
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true);
		return texture2D;
	}

	public static Texture2D Hologram()
	{
		int num = 128;
		Texture2D texture2D = NewTex("Hologram", num, num);
		Color32[] array = new Color32[num * num];
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num; j++)
			{
				float num2 = ((i % 8 < 3) ? 1f : 0.35f);
				float num3 = ((j % 32 == 0) ? 1.4f : 1f);
				byte b = (byte)(Mathf.Clamp01(num2 * num3 * 0.8f) * 255f);
				array[i * num + j] = new Color32(b, b, b, b);
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true);
		return texture2D;
	}

	public static Texture2D BeamGradient()
	{
		int num = 4;
		int num2 = 256;
		Texture2D texture2D = NewTex("BeamGradient", num, num2, linear: false, TextureWrapMode.Clamp);
		Color32[] array = new Color32[num * num2];
		for (int i = 0; i < num2; i++)
		{
			float num3 = (float)i / (float)(num2 - 1);
			byte b = (byte)(Mathf.Pow(1f - num3, 2.2f) * 255f);
			for (int j = 0; j < num; j++)
			{
				array[i * num + j] = new Color32(b, b, b, b);
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true);
		return texture2D;
	}

	public static Texture2D RainStreak()
	{
		int num = 8;
		int num2 = 64;
		Texture2D texture2D = NewTex("RainStreak", num, num2, linear: false, TextureWrapMode.Clamp);
		Color32[] array = new Color32[num * num2];
		for (int i = 0; i < num2; i++)
		{
			for (int j = 0; j < num; j++)
			{
				float num3 = Mathf.Abs((float)j - (float)(num - 1) * 0.5f) / ((float)num * 0.5f);
				float num4 = (float)i / (float)(num2 - 1);
				byte a = (byte)(Mathf.Clamp01(1f - num3 * 1.3f) * Mathf.Sin(num4 * MathF.PI) * 255f);
				array[i * num + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, a);
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true);
		return texture2D;
	}

	public static Cubemap ReflectionCubemap(Color horizon, Color zenith, Color glow, int seed, int size = 64, bool realistic = false)
	{
		Cubemap cubemap = new Cubemap(size, TextureFormat.RGBAHalf, mipChain: true)
		{
			name = "CityReflection",
			filterMode = FilterMode.Trilinear
		};
		System.Random random = new System.Random(seed);
		int num = 40;
		Vector3[] array = new Vector3[num];
		Color[] array2 = new Color[num];
		float[] array3 = new float[num];
		for (int i = 0; i < num; i++)
		{
			float f = (float)random.NextDouble() * MathF.PI * 2f;
			float f2 = Mathf.Lerp(-0.05f, 0.35f, (float)random.NextDouble());
			array[i] = new Vector3(Mathf.Cos(f) * Mathf.Cos(f2), Mathf.Sin(f2), Mathf.Sin(f) * Mathf.Cos(f2));
			array2[i] = (realistic ? ((random.NextDouble() < 0.55) ? new Color(1f, 0.55f, 0.25f) : ((random.NextDouble() < 0.7) ? new Color(0.9f, 0.92f, 1f) : NeonColors[random.Next(NeonColors.Length)])) : NeonColors[random.Next(NeonColors.Length)]).linear * Mathf.Lerp(0.4f, realistic ? 1.2f : 2.2f, (float)random.NextDouble());
			array3[i] = Mathf.Lerp(0.02f, 0.12f, (float)random.NextDouble());
		}
		Color linear = horizon.linear;
		Color linear2 = zenith.linear;
		Color linear3 = glow.linear;
		Color[] array4 = new Color[size * size];
		for (int j = 0; j < 6; j++)
		{
			CubemapFace cubemapFace = (CubemapFace)j;
			for (int k = 0; k < size; k++)
			{
				for (int l = 0; l < size; l++)
				{
					float num2 = ((float)l + 0.5f) / (float)size * 2f - 1f;
					float num3 = ((float)k + 0.5f) / (float)size * 2f - 1f;
					Vector3 lhs = cubemapFace switch
					{
						CubemapFace.PositiveX => new Vector3(1f, 0f - num3, 0f - num2), 
						CubemapFace.NegativeX => new Vector3(-1f, 0f - num3, num2), 
						CubemapFace.PositiveY => new Vector3(num2, 1f, num3), 
						CubemapFace.NegativeY => new Vector3(num2, -1f, 0f - num3), 
						CubemapFace.PositiveZ => new Vector3(num2, 0f - num3, 1f), 
						_ => new Vector3(0f - num2, 0f - num3, -1f), 
					};
					lhs.Normalize();
					float num4 = Mathf.Clamp01(lhs.y);
					Color color = Color.Lerp(linear, linear2, Mathf.Pow(num4, 0.45f));
					color += linear3 * (num4 * 10f) * Mathf.Exp((0f - num4) * 10f) * 1.5f;
					if (lhs.y < 0f)
					{
						color = linear * Mathf.Lerp(1f, 0.35f, Mathf.Clamp01((0f - lhs.y) * 3f));
					}
					for (int m = 0; m < num; m++)
					{
						float num5 = Mathf.Acos(Mathf.Clamp(Vector3.Dot(lhs, array[m]), -1f, 1f));
						color += array2[m] * Mathf.Exp((0f - num5 * num5) / (array3[m] * array3[m]));
					}
					color.a = 1f;
					array4[k * size + l] = color;
				}
			}
			cubemap.SetPixels(array4, cubemapFace);
		}
		cubemap.Apply(updateMipmaps: true);
		return cubemap;
	}

	public static Texture2D Sky(Color horizon, Color zenith, Color glow)
	{
		int num = 8;
		int num2 = 256;
		Texture2D texture2D = NewTex("SkyGradient", num, num2, linear: false, TextureWrapMode.Clamp);
		texture2D.wrapModeU = TextureWrapMode.Repeat;
		Color32[] array = new Color32[num * num2];
		for (int i = 0; i < num2; i++)
		{
			float num3 = (float)i / (float)(num2 - 1);
			float num4 = Mathf.Clamp01((num3 - 0.5f) * 2f);
			Color color = Color.Lerp(horizon, zenith, Mathf.Pow(num4, 0.45f));
			color += glow * (num4 * 10f) * Mathf.Exp((0f - num4) * 10f) * 1.5f;
			if (num3 < 0.5f)
			{
				color = horizon;
			}
			color.a = 1f;
			for (int j = 0; j < num; j++)
			{
				array[i * num + j] = color;
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true);
		return texture2D;
	}
}
