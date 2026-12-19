using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace GameHUD;

public sealed class MinimapBaker
{
	public struct Palette
	{
		public Color32 empty;

		public Color32 road;

		public Color32 sidewalk;

		public Color32 buildingLow;

		public Color32 buildingHigh;

		public Color32 outline;

		public Color32 stepLine;
	}

	public float buildingHeight = 2.5f;

	public float tallHeight = 180f;

	public float rayTop = 3000f;

	public float rayBottom = -500f;

	public static Palette DefaultPalette => new Palette
	{
		empty = new Color32(5, 7, 11, byte.MaxValue),
		road = new Color32(15, 19, 26, byte.MaxValue),
		sidewalk = new Color32(30, 37, 47, byte.MaxValue),
		buildingLow = new Color32(36, 48, 62, byte.MaxValue),
		buildingHigh = new Color32(82, 104, 128, byte.MaxValue),
		outline = new Color32(52, 196, 206, byte.MaxValue),
		stepLine = new Color32(104, 132, 156, byte.MaxValue)
	};

	public Texture2D Texture { get; private set; }

	public Rect WorldRect { get; private set; }

	public float Progress { get; private set; }

	public bool Done { get; private set; }

	public void Release()
	{
		if (Texture != null)
		{
			Object.Destroy(Texture);
		}
		Texture = null;
		Done = false;
		Progress = 0f;
	}

	public IEnumerator Bake(Rect area, float metersPerPixel, int layerMask, Palette pal, int raysPerFrame = 40000)
	{
		Release();
		metersPerPixel = Mathf.Max(0.25f, metersPerPixel);
		int w = Mathf.Clamp(Mathf.CeilToInt(area.width / metersPerPixel), 16, 4096);
		int h = Mathf.Clamp(Mathf.CeilToInt(area.height / metersPerPixel), 16, 4096);
		float mpp = Mathf.Max(area.width / (float)w, area.height / (float)h);
		Vector2 vector = new Vector2((float)w * mpp, (float)h * mpp);
		area = new Rect(area.center - vector * 0.5f, vector);
		WorldRect = area;
		float[] heights = new float[w * h];
		QueryParameters query = new QueryParameters(layerMask, hitMultipleFaces: false, QueryTriggerInteraction.Ignore);
		float dist = rayTop - rayBottom;
		int rowsPerSlice = Mathf.Max(1, raysPerFrame / w);
		Physics.SyncTransforms();
		for (int y0 = 0; y0 < h; y0 += rowsPerSlice)
		{
			int num = Mathf.Min(rowsPerSlice, h - y0);
			int num2 = num * w;
			NativeArray<RaycastCommand> commands = new NativeArray<RaycastCommand>(num2, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
			NativeArray<RaycastHit> results = new NativeArray<RaycastHit>(num2, Allocator.TempJob);
			try
			{
				for (int i = 0; i < num; i++)
				{
					float z = area.yMin + ((float)(y0 + i) + 0.5f) * mpp;
					for (int j = 0; j < w; j++)
					{
						commands[i * w + j] = new RaycastCommand(new Vector3(area.xMin + ((float)j + 0.5f) * mpp, rayTop, z), Vector3.down, query, dist);
					}
				}
				RaycastCommand.ScheduleBatch(commands, results, 256, 1).Complete();
				for (int k = 0; k < num2; k++)
				{
					float distance = results[k].distance;
					heights[y0 * w + k] = ((distance > 0f) ? (rayTop - distance) : float.NaN);
				}
			}
			finally
			{
				commands.Dispose();
				results.Dispose();
			}
			Progress = (float)(y0 + num) / (float)h;
			yield return null;
		}
		Texture = Paint(heights, w, h, pal);
		Progress = 1f;
		Done = true;
	}

	private Texture2D Paint(float[] hgt, int w, int h, Palette pal)
	{
		float num = GroundLevel(hgt);
		float[] array = new float[hgt.Length];
		for (int i = 0; i < hgt.Length; i++)
		{
			array[i] = (float.IsNaN(hgt[i]) ? float.NaN : (hgt[i] - num));
		}
		Color32[] array2 = new Color32[w * h];
		for (int j = 0; j < h; j++)
		{
			for (int k = 0; k < w; k++)
			{
				int num2 = j * w + k;
				float num3 = array[num2];
				Color32 color;
				if (float.IsNaN(num3))
				{
					color = pal.empty;
				}
				else if (num3 < 0.1f)
				{
					color = pal.road;
				}
				else if (num3 < buildingHeight)
				{
					color = pal.sidewalk;
				}
				else
				{
					float t = Mathf.Sqrt(Mathf.Clamp01(num3 / tallHeight));
					color = Color32.Lerp(pal.buildingLow, pal.buildingHigh, t);
					bool flag = false;
					bool flag2 = false;
					for (int l = 0; l < 4; l++)
					{
						if (flag)
						{
							break;
						}
						int num4 = k + l switch
						{
							1 => -1, 
							0 => 1, 
							_ => 0, 
						};
						int num5 = j + l switch
						{
							3 => -1, 
							2 => 1, 
							_ => 0, 
						};
						if (num4 >= 0 && num5 >= 0 && num4 < w && num5 < h)
						{
							float num6 = array[num5 * w + num4];
							if (float.IsNaN(num6) || num6 < buildingHeight)
							{
								flag = true;
							}
							else if (num6 - num3 > 4f)
							{
								flag2 = true;
							}
						}
					}
					if (flag)
					{
						color = pal.outline;
					}
					else if (flag2)
					{
						color = Color32.Lerp(color, pal.stepLine, 0.7f);
					}
				}
				array2[num2] = color;
			}
		}
		Texture2D texture2D = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: true);
		texture2D.name = "Minimap";
		texture2D.wrapMode = TextureWrapMode.Clamp;
		texture2D.filterMode = FilterMode.Trilinear;
		texture2D.anisoLevel = 2;
		texture2D.hideFlags = HideFlags.DontSave;
		texture2D.SetPixels32(array2);
		texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
		return texture2D;
	}

	private static float GroundLevel(float[] hgt)
	{
		List<float> list = new List<float>(hgt.Length / 7 + 1);
		for (int i = 0; i < hgt.Length; i += 7)
		{
			if (!float.IsNaN(hgt[i]))
			{
				list.Add(hgt[i]);
			}
		}
		if (list.Count == 0)
		{
			return 0f;
		}
		list.Sort();
		return list[Mathf.Clamp(list.Count / 10, 0, list.Count - 1)];
	}
}
