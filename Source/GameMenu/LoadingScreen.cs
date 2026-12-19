using System.Collections.Generic;
using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace GameMenu;

public class LoadingScreen : MonoBehaviour
{
	private static LoadingScreen _instance;

	private CanvasGroup _group;

	private Text _title;

	private Text _status;

	private RectTransform _fill;

	private RectTransform _spinner;

	private float _progress;

	private float _shown;

	private float _alpha;

	private bool _hiding;

	public static bool Visible => _instance != null;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_instance = null;
	}

	public static void Show(string title, string status)
	{
		if (_instance == null)
		{
			Canvas canvas = MenuTheme.MakeCanvas("Loading Screen", 500);
			Object.DontDestroyOnLoad(canvas.gameObject);
			_instance = canvas.gameObject.AddComponent<LoadingScreen>();
			_instance.Build();
		}
		_instance._hiding = false;
		_instance._progress = 0f;
		_instance._title.text = title;
		_instance._status.text = status;
	}

	public static void SetProgress(float p)
	{
		if (_instance != null)
		{
			_instance._progress = Mathf.Max(_instance._progress, Mathf.Clamp01(p));
		}
	}

	public static void SetStatus(string status)
	{
		if (_instance != null)
		{
			_instance._status.text = status;
		}
	}

	public static void Hide()
	{
		if (_instance != null)
		{
			_instance._hiding = true;
		}
	}

	private void Build()
	{
		_group = base.gameObject.AddComponent<CanvasGroup>();
		_group.alpha = 0f;
		_group.blocksRaycasts = true;
		RectTransform parent = (RectTransform)base.transform;
		DeviceUI.Img(parent, Color.black, null, "Black", raycast: true).rectTransform.FillParent();
		Texture texture = ((MenuBackground.CurrentTexture != null) ? MenuBackground.CurrentTexture : LoadAny());
		if (texture != null)
		{
			RectTransform rectTransform = DeviceUI.Rect(parent, "Image").FillParent();
			rectTransform.gameObject.AddComponent<RectMask2D>();
			RawImage rawImage = DeviceUI.Rect(rectTransform, "Picture").gameObject.AddComponent<RawImage>();
			rawImage.raycastTarget = false;
			rawImage.color = new Color(0.32f, 0.34f, 0.4f);
			MenuTheme.Cover(rawImage, texture);
			rawImage.rectTransform.localScale = Vector3.one * 1.06f;
		}
		DeviceUI.Img(parent, new Color(0f, 0.01f, 0.02f, 0.92f), MenuTheme.FadeUp, "Shade").rectTransform.FillParent();
		_title = DeviceUI.Text(parent, "LOADING", MenuTheme.Title, 46, MenuTheme.Text, TextAnchor.LowerLeft, wrap: false, "Title");
		_title.rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(120f, 170f), new Vector2(1200f, 60f));
		DeviceUI.AddGlow(_title, MenuTheme.Accent, 0.6f);
		_status = DeviceUI.Text(parent, "", MenuTheme.Body, 22, MenuTheme.Dim, TextAnchor.UpperLeft, wrap: false, "Status");
		_status.rectTransform.Anchor(Vector2.zero, new Vector2(0f, 1f), new Vector2(122f, 160f), new Vector2(1200f, 30f));
		Image image = DeviceUI.Img(parent, new Color(1f, 1f, 1f, 0.08f), null, "Track");
		image.rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(120f, 100f), new Vector2(720f, 3f));
		Image image2 = DeviceUI.Img(image.transform, MenuTheme.Accent, null, "Fill");
		_fill = image2.rectTransform;
		_fill.anchorMin = Vector2.zero;
		_fill.anchorMax = new Vector2(0f, 1f);
		_fill.pivot = new Vector2(0f, 0.5f);
		_fill.sizeDelta = Vector2.zero;
		Image image3 = DeviceUI.Img(parent, MenuTheme.Accent, DeviceUI.Ring, "Spinner");
		image3.type = Image.Type.Filled;
		image3.fillMethod = Image.FillMethod.Radial360;
		image3.fillAmount = 0.28f;
		_spinner = image3.rectTransform;
		_spinner.Anchor(new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-150f, 120f), new Vector2(64f, 64f));
	}

	private static Texture LoadAny()
	{
		List<Texture2D> list = MenuBackground.LoadImages("MenuBackgrounds");
		if (list.Count <= 0)
		{
			return null;
		}
		return list[0];
	}

	private void Update()
	{
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		_shown += unscaledDeltaTime;
		_alpha = Mathf.MoveTowards(_alpha, _hiding ? 0f : 1f, unscaledDeltaTime * (_hiding ? 2.4f : 6f));
		_group.alpha = _alpha;
		_group.blocksRaycasts = !_hiding;
		_fill.anchorMax = new Vector2(Mathf.Lerp(_fill.anchorMax.x, _progress, 1f - Mathf.Exp((0f - unscaledDeltaTime) * 10f)), 1f);
		_spinner.localRotation = Quaternion.Euler(0f, 0f, (0f - _shown) * 300f);
		if (_hiding && _alpha <= 0f)
		{
			if (_instance == this)
			{
				_instance = null;
			}
			Object.Destroy(base.gameObject);
		}
	}
}
