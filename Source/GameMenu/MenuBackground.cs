using System;
using System.Collections.Generic;
using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace GameMenu;

public class MenuBackground : MonoBehaviour
{
	public const string DefaultFolder = "MenuBackgrounds";

	public const string FallbackImage = "MainMenu/DefaultBackground";

	[Tooltip("Folder inside any Resources folder that holds the background images.")]
	public string folder = "MenuBackgrounds";

	[Min(1f)]
	public float secondsPerImage = 8f;

	[Min(0f)]
	public float fadeSeconds = 1.5f;

	public bool shuffle;

	[Tooltip("Slow zoom / drift on the images.")]
	public bool slowZoom = true;

	private readonly List<Texture2D> _images = new List<Texture2D>();

	private RawImage _front;

	private RawImage _back;

	private float _frontStart;

	private float _backStart;

	private float _timer;

	private float _fade = 1f;

	private Vector2 _frontDrift;

	private Vector2 _backDrift;

	private readonly System.Random _rng = new System.Random();

	public static Texture CurrentTexture { get; private set; }

	public IReadOnlyList<Texture2D> Images => _images;

	public int Index { get; private set; }

	public event Action<int> SlideChanged;

	public static MenuBackground Create(Transform parent, string folder, float secondsPerImage, float fadeSeconds, bool shuffle, bool slowZoom)
	{
		RectTransform rectTransform = DeviceUI.Rect(parent, "Background").FillParent();
		rectTransform.gameObject.AddComponent<RectMask2D>();
		MenuBackground menuBackground = rectTransform.gameObject.AddComponent<MenuBackground>();
		menuBackground.folder = folder;
		menuBackground.secondsPerImage = secondsPerImage;
		menuBackground.fadeSeconds = fadeSeconds;
		menuBackground.shuffle = shuffle;
		menuBackground.slowZoom = slowZoom;
		menuBackground.Init();
		return menuBackground;
	}

	public static List<Texture2D> LoadImages(string folder)
	{
		List<Texture2D> list = new List<Texture2D>();
		Texture2D[] array = Resources.LoadAll<Texture2D>(string.IsNullOrEmpty(folder) ? "MenuBackgrounds" : folder);
		foreach (Texture2D texture2D in array)
		{
			if (texture2D != null)
			{
				list.Add(texture2D);
			}
		}
		list.Sort((Texture2D a, Texture2D b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
		if (list.Count == 0)
		{
			Texture2D texture2D2 = Resources.Load<Texture2D>("MainMenu/DefaultBackground");
			if (texture2D2 != null)
			{
				list.Add(texture2D2);
			}
		}
		return list;
	}

	private void Init()
	{
		_images.Clear();
		_images.AddRange(LoadImages(folder));
		if (_images.Count == 0)
		{
			_images.Add(MakeGradient());
		}
		if (shuffle)
		{
			Shuffle();
		}
		_back = Layer("Back");
		_front = Layer("Front");
		Index = 0;
		Show(_front, _images[0]);
		_frontStart = Time.unscaledTime;
		_frontDrift = RandomDrift();
		_back.gameObject.SetActive(value: false);
		CurrentTexture = _images[0];
	}

	private RawImage Layer(string name)
	{
		RectTransform rectTransform = DeviceUI.Rect(base.transform, name);
		Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0.5f, 0.5f));
		rectTransform.anchorMin = anchorMin;
		rectTransform.pivot = new Vector2(0.5f, 0.5f);
		RawImage rawImage = rectTransform.gameObject.AddComponent<RawImage>();
		rawImage.raycastTarget = false;
		return rawImage;
	}

	private static void Show(RawImage img, Texture2D tex)
	{
		MenuTheme.Cover(img, tex);
		img.color = Color.white;
	}

	private Vector2 RandomDrift()
	{
		double num = _rng.NextDouble() * Math.PI * 2.0;
		return new Vector2((float)Math.Cos(num), (float)Math.Sin(num)) * 18f;
	}

	private void Shuffle()
	{
		for (int num = _images.Count - 1; num > 0; num--)
		{
			int num2 = _rng.Next(num + 1);
			List<Texture2D> images = _images;
			int index = num;
			List<Texture2D> images2 = _images;
			int index2 = num2;
			Texture2D value = _images[num2];
			Texture2D value2 = _images[num];
			images[index] = value;
			images2[index2] = value2;
		}
	}

	private void Update()
	{
		float unscaledTime = Time.unscaledTime;
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		if (_images.Count > 1)
		{
			_timer += unscaledDeltaTime;
			if (_timer >= secondsPerImage)
			{
				_timer = 0f;
				Next();
			}
		}
		if (_fade < 1f)
		{
			_fade = ((fadeSeconds <= 0f) ? 1f : Mathf.MoveTowards(_fade, 1f, unscaledDeltaTime / fadeSeconds));
			float a = _fade * _fade * (3f - 2f * _fade);
			_front.color = new Color(1f, 1f, 1f, a);
			if (_fade >= 1f)
			{
				_back.gameObject.SetActive(value: false);
			}
		}
		Animate(_front, unscaledTime - _frontStart, _frontDrift);
		if (_back.gameObject.activeSelf)
		{
			Animate(_back, unscaledTime - _backStart, _backDrift);
		}
	}

	private void Animate(RawImage img, float age, Vector2 drift)
	{
		RectTransform rectTransform = img.rectTransform;
		if (!slowZoom)
		{
			rectTransform.localScale = Vector3.one;
			rectTransform.anchoredPosition = Vector2.zero;
		}
		else
		{
			float num = ((_images.Count <= 1) ? (0.5f - 0.5f * Mathf.Cos(age * 2f * MathF.PI / 50f)) : Mathf.Clamp01(age / (secondsPerImage + fadeSeconds * 2f)));
			rectTransform.localScale = Vector3.one * (1.03f + 0.06f * num);
			rectTransform.anchoredPosition = drift * (num - 0.5f);
		}
	}

	public void Next()
	{
		if (_images.Count < 2)
		{
			return;
		}
		int num = Index + 1;
		if (num >= _images.Count)
		{
			num = 0;
			if (shuffle)
			{
				Texture2D texture2D = _images[Index];
				Shuffle();
				if (_images[0] == texture2D)
				{
					_images[0] = _images[_images.Count - 1];
					_images[_images.Count - 1] = texture2D;
				}
			}
		}
		Index = num;
		RawImage back = _back;
		RawImage front = _front;
		_front = back;
		_back = front;
		float unscaledTime = Time.unscaledTime;
		float frontStart = _frontStart;
		_frontStart = unscaledTime;
		_backStart = frontStart;
		Vector2 frontDrift = RandomDrift();
		Vector2 frontDrift2 = _frontDrift;
		_frontDrift = frontDrift;
		_backDrift = frontDrift2;
		_back.gameObject.SetActive(value: true);
		_back.color = Color.white;
		_front.gameObject.SetActive(value: true);
		Show(_front, _images[Index]);
		_front.transform.SetAsLastSibling();
		_fade = 0f;
		_front.color = new Color(1f, 1f, 1f, 0f);
		CurrentTexture = _images[Index];
		this.SlideChanged?.Invoke(Index);
	}

	private static Texture2D MakeGradient()
	{
		Texture2D texture2D = new Texture2D(4, 256, TextureFormat.RGBA32, mipChain: false)
		{
			name = "Menu_Gradient",
			wrapMode = TextureWrapMode.Clamp,
			hideFlags = HideFlags.DontSave
		};
		Color b = new Color(0.02f, 0.03f, 0.07f);
		Color color = new Color(0.1f, 0.04f, 0.16f);
		Color a = new Color(0.02f, 0.1f, 0.13f);
		Color[] array = new Color[1024];
		for (int i = 0; i < 256; i++)
		{
			float num = (float)i / 255f;
			Color color2 = ((num < 0.5f) ? Color.Lerp(a, color, num * 2f) : Color.Lerp(color, b, (num - 0.5f) * 2f));
			for (int j = 0; j < 4; j++)
			{
				array[i * 4 + j] = color2;
			}
		}
		texture2D.SetPixels(array);
		texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
		return texture2D;
	}
}
