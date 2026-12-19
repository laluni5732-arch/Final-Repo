using UnityEngine;

namespace Devices;

public static class HoloArt
{
	private static Sprite _vignette;

	private static Texture2D _scan;

	public static Sprite Vignette
	{
		get
		{
			if (_vignette != null)
			{
				return _vignette;
			}
			Texture2D texture2D = new Texture2D(64, 64, TextureFormat.RGBA32, mipChain: false)
			{
				name = "Holo_Vignette",
				wrapMode = TextureWrapMode.Clamp,
				filterMode = FilterMode.Bilinear,
				hideFlags = HideFlags.DontSave
			};
			Color32[] array = new Color32[4096];
			for (int i = 0; i < 64; i++)
			{
				for (int j = 0; j < 64; j++)
				{
					Vector2 vector = new Vector2(((float)j + 0.5f) / 64f * 2f - 1f, ((float)i + 0.5f) / 64f * 2f - 1f);
					vector.y = vector.y * 1.05f + 0.12f;
					float t = vector.magnitude / 1.41f;
					float num = Mathf.Lerp(0.36f, 0.86f, Mathf.SmoothStep(0.15f, 0.95f, t));
					array[i * 64 + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(num * 255f));
				}
			}
			texture2D.SetPixels32(array);
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			_vignette = Sprite.Create(texture2D, new Rect(0f, 0f, 64f, 64f), new Vector2(0.5f, 0.5f), 100f);
			_vignette.hideFlags = HideFlags.DontSave;
			return _vignette;
		}
	}

	public static Texture2D Scanlines
	{
		get
		{
			if (_scan != null)
			{
				return _scan;
			}
			_scan = new Texture2D(1, 4, TextureFormat.RGBA32, mipChain: false)
			{
				name = "Holo_Scanlines",
				wrapMode = TextureWrapMode.Repeat,
				filterMode = FilterMode.Bilinear,
				hideFlags = HideFlags.DontSave
			};
			_scan.SetPixels32(new Color32[4]
			{
				new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue),
				new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, 140),
				new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, 0),
				new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, 0)
			});
			_scan.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			return _scan;
		}
	}
}
