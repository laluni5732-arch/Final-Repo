using System;
using System.Collections;
using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace Districts;

public class ScreenFade : MonoBehaviour
{
	private static ScreenFade _instance;

	private Image _black;

	private Text _caption;

	private float _alpha;

	private Action _pendingMiddle;

	private Action _pendingDone;

	private static bool _quitting;

	public static bool Busy { get; private set; }

	public static float Alpha
	{
		get
		{
			if (!(_instance != null))
			{
				return 0f;
			}
			return _instance._alpha;
		}
	}

	private static ScreenFade Instance
	{
		get
		{
			if (_instance != null)
			{
				return _instance;
			}
			GameObject obj = new GameObject("Screen Fade");
			UnityEngine.Object.DontDestroyOnLoad(obj);
			Canvas canvas = obj.AddComponent<Canvas>();
			canvas.renderMode = RenderMode.ScreenSpaceOverlay;
			canvas.sortingOrder = 95;
			CanvasScaler canvasScaler = obj.AddComponent<CanvasScaler>();
			canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
			canvasScaler.matchWidthOrHeight = 0.5f;
			_instance = obj.AddComponent<ScreenFade>();
			RectTransform parent = (RectTransform)obj.transform;
			_instance._black = DeviceUI.Img(parent, Color.black, null, "Black");
			_instance._black.rectTransform.FillParent();
			_instance._black.raycastTarget = false;
			_instance._caption = DeviceUI.Text(parent, "", DeviceFonts.Heavy, 34, Color.white, TextAnchor.MiddleCenter, wrap: false, "Caption");
			_instance._caption.rectTransform.FillParent(200f, 0f, 200f);
			_instance._caption.supportRichText = true;
			_instance.Apply(0f);
			return _instance;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_instance = null;
		Busy = false;
	}

	private void Apply(float a)
	{
		_alpha = a;
		_black.color = new Color(0f, 0f, 0f, a);
		_caption.color = new Color(1f, 1f, 1f, Mathf.Clamp01(a * 2f - 1f));
		_black.enabled = a > 0.001f;
		_caption.enabled = a > 0.5f && !string.IsNullOrEmpty(_caption.text);
	}

	public static void Run(float fadeOut, float hold, float fadeIn, Action middle, string caption = null, Action done = null)
	{
		ScreenFade instance = Instance;
		instance.StopAllCoroutines();
		for (int i = 0; i < 4; i++)
		{
			if (instance._pendingMiddle == null && instance._pendingDone == null)
			{
				break;
			}
			instance.Flush();
			instance.StopAllCoroutines();
		}
		instance.StartCoroutine(instance.Sequence(fadeOut, hold, fadeIn, middle, caption, done));
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void HookQuit()
	{
		_quitting = false;
		Application.quitting -= OnQuit;
		Application.quitting += OnQuit;
	}

	private static void OnQuit()
	{
		_quitting = true;
	}

	private void Flush()
	{
		Action pendingMiddle = _pendingMiddle;
		Action pendingDone = _pendingDone;
		_pendingMiddle = null;
		_pendingDone = null;
		Busy = false;
		if (pendingMiddle != null)
		{
			try
			{
				pendingMiddle();
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}
		if (pendingDone != null)
		{
			try
			{
				pendingDone();
			}
			catch (Exception exception2)
			{
				Debug.LogException(exception2);
			}
		}
	}

	private void OnDisable()
	{
		StopAllCoroutines();
		if (_quitting)
		{
			_pendingMiddle = null;
			_pendingDone = null;
			Busy = false;
			return;
		}
		Flush();
		if (_black != null && _caption != null)
		{
			Apply(0f);
		}
	}

	public static void Set(float alpha, string caption = null)
	{
		if (!Busy)
		{
			ScreenFade instance = Instance;
			instance._caption.text = caption ?? "";
			instance.Apply(Mathf.Clamp01(alpha));
		}
	}

	private IEnumerator Sequence(float fadeOut, float hold, float fadeIn, Action middle, string caption, Action done)
	{
		Busy = true;
		_pendingMiddle = middle;
		_pendingDone = done;
		_caption.text = caption ?? "";
		float start = _alpha;
		for (float t = 0f; t < fadeOut; t += Time.unscaledDeltaTime)
		{
			Apply(Mathf.Lerp(start, 1f, t / fadeOut));
			yield return null;
		}
		Apply(1f);
		_pendingMiddle = null;
		try
		{
			middle?.Invoke();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		float until = Time.unscaledTime + hold;
		while (Time.unscaledTime < until)
		{
			yield return null;
		}
		for (float t = 0f; t < fadeIn; t += Time.unscaledDeltaTime)
		{
			Apply(Mathf.Lerp(1f, 0f, t / fadeIn));
			yield return null;
		}
		Apply(0f);
		_caption.text = "";
		Busy = false;
		_pendingDone = null;
		try
		{
			done?.Invoke();
		}
		catch (Exception exception2)
		{
			Debug.LogException(exception2);
		}
	}
}
