using System;
using System.Collections;
using System.Collections.Generic;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;
using Voices;

namespace Story;

public class StoryRadio : MonoBehaviour
{
	public struct Line
	{
		public VoiceProfile voice;

		public string who;

		public string text;

		public string spoken;

		public Color color;

		public Line(VoiceProfile voice, string who, Color color, string text, string spoken = null)
		{
			this.voice = voice;
			this.who = who;
			this.color = color;
			this.text = text;
			this.spoken = spoken;
		}

		public static Line From(MemoryLine l)
		{
			return new Line(l.Voice, l.Name, l.Color, l.text, l.spoken);
		}
	}

	private static StoryRadio _instance;

	private Coroutine _routine;

	private Action _done;

	private string _header = "";

	private bool _stop;

	private CanvasGroup _group;

	private CanvasGroup _lineGroup;

	private Text _headerText;

	private Text _who;

	private Text _text;

	private Image _plate;

	private Image _dot;

	private float _want;

	private float _lineWant;

	public static bool Playing
	{
		get
		{
			if (_instance != null)
			{
				return _instance._routine != null;
			}
			return false;
		}
	}

	public static string Header
	{
		get
		{
			if (!Playing)
			{
				return "";
			}
			return _instance._header;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_instance = null;
	}

	public static void Play(MemoryRecord rec, Action done = null)
	{
		if (rec == null)
		{
			done?.Invoke();
			return;
		}
		List<Line> list = new List<Line>();
		foreach (MemoryLine line in rec.lines)
		{
			list.Add(Line.From(line));
		}
		Play(list, "MEMORY  //  " + rec.title.ToUpperInvariant(), rec.accent, done);
	}

	public static void Play(IEnumerable<Line> lines, string header = null, Color? accent = null, Action done = null)
	{
		StoryRadio storyRadio = Ensure();
		storyRadio.StopCurrent();
		storyRadio._header = header ?? "";
		storyRadio._done = done;
		storyRadio._headerText.text = DeviceUI.Track(storyRadio._header);
		storyRadio._headerText.color = accent ?? new Color(0.45f, 1f, 0.85f);
		storyRadio._dot.color = accent ?? new Color(0.45f, 1f, 0.85f);
		storyRadio._headerText.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(storyRadio._header));
		storyRadio._routine = storyRadio.StartCoroutine(storyRadio.Run(new List<Line>(lines)));
	}

	public static void Say(VoiceProfile voice, string who, Color color, string text, string spoken = null, Action done = null)
	{
		Play(new Line[1]
		{
			new Line(voice, who, color, text, spoken)
		}, null, null, done);
	}

	public static void Stop()
	{
		if (_instance != null)
		{
			_instance.StopCurrent();
		}
	}

	private static StoryRadio Ensure()
	{
		if (_instance != null)
		{
			return _instance;
		}
		_instance = new GameObject("Story Radio").AddComponent<StoryRadio>();
		_instance.Build();
		return _instance;
	}

	private void StopCurrent()
	{
		if (_routine != null)
		{
			StopCoroutine(_routine);
			_routine = null;
			Voice.StopAll();
		}
		_want = (_lineWant = 0f);
		Action done = _done;
		_done = null;
		try
		{
			done?.Invoke();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	private IEnumerator Run(List<Line> lines)
	{
		_stop = false;
		_want = 1f;
		foreach (Line l in lines)
		{
			if (_stop)
			{
				break;
			}
			while (IntroCinematic.Playing || PhoneCall.State == CallState.Talking)
			{
				_lineWant = 0f;
				yield return null;
			}
			_who.text = DeviceUI.Track((l.who ?? "").ToUpperInvariant());
			_who.color = l.color;
			_text.text = (string.IsNullOrEmpty(l.who) ? ("<i>" + l.text + "</i>") : l.text);
			FitPlate();
			_lineWant = 1f;
			IEnumerator e = VoiceSequence.SayAndWait(l.voice, l.text, null, l.spoken, () => _stop || IntroCinematic.Playing, null, 0f, 9f, 0.3f);
			while (true)
			{
				bool flag;
				try
				{
					flag = e.MoveNext();
				}
				catch (Exception exception)
				{
					Debug.LogException(exception);
					break;
				}
				if (!flag)
				{
					break;
				}
				yield return e.Current;
			}
			_lineWant = 0f;
		}
		_want = 0f;
		_routine = null;
		Action done = _done;
		_done = null;
		try
		{
			done?.Invoke();
		}
		catch (Exception exception2)
		{
			Debug.LogException(exception2);
		}
	}

	private void Update()
	{
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		bool playing = IntroCinematic.Playing;
		_group.alpha = Mathf.MoveTowards(_group.alpha, playing ? 0f : _want, unscaledDeltaTime * 4f);
		_lineGroup.alpha = Mathf.MoveTowards(_lineGroup.alpha, _lineWant, unscaledDeltaTime * 6f);
		Color color = _dot.color;
		color.a = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f));
		_dot.color = color;
	}

	private void Build()
	{
		Canvas canvas = base.gameObject.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 70;
		CanvasScaler canvasScaler = base.gameObject.AddComponent<CanvasScaler>();
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
		canvasScaler.matchWidthOrHeight = 0.5f;
		UIAccess.MarkHud(canvasScaler);
		RectTransform parent = (RectTransform)base.transform;
		_group = base.gameObject.AddComponent<CanvasGroup>();
		_group.alpha = 0f;
		_group.blocksRaycasts = false;
		_group.interactable = false;
		RectTransform rectTransform = HUDTheme.Rect("Subtitles", parent);
		Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0.5f, 0f));
		rectTransform.anchorMin = anchorMin;
		rectTransform.pivot = new Vector2(0.5f, 0f);
		rectTransform.anchoredPosition = new Vector2(0f, 190f);
		rectTransform.sizeDelta = new Vector2(1300f, 150f);
		RectTransform rectTransform2 = HUDTheme.Rect("Header", rectTransform);
		anchorMin = (rectTransform2.anchorMax = new Vector2(0.5f, 1f));
		rectTransform2.anchorMin = anchorMin;
		rectTransform2.pivot = new Vector2(0.5f, 1f);
		rectTransform2.sizeDelta = new Vector2(900f, 22f);
		_dot = DeviceUI.Img(rectTransform2, Color.white, HUDTheme.Glow, "Dot");
		RectTransform rectTransform3 = _dot.rectTransform;
		anchorMin = (_dot.rectTransform.anchorMax = new Vector2(0.5f, 0.5f));
		rectTransform3.anchorMin = anchorMin;
		_dot.rectTransform.sizeDelta = new Vector2(14f, 14f);
		_dot.rectTransform.anchoredPosition = new Vector2(-300f, 0f);
		_headerText = DeviceUI.Text(rectTransform2, "", DeviceFonts.Display, 13, Color.white, TextAnchor.MiddleCenter, wrap: false, "Label");
		_headerText.rectTransform.FillParent();
		DeviceUI.Shadow(_headerText, 1.5f);
		RectTransform rectTransform4 = HUDTheme.Rect("Line", rectTransform);
		rectTransform4.FillParent(0f, 30f);
		_lineGroup = rectTransform4.gameObject.AddComponent<CanvasGroup>();
		_lineGroup.alpha = 0f;
		_plate = DeviceUI.Img(rectTransform4, new Color(0.01f, 0.02f, 0.04f, 0.62f), null, "Plate");
		RectTransform rectTransform5 = _plate.rectTransform;
		anchorMin = (_plate.rectTransform.anchorMax = new Vector2(0.5f, 1f));
		rectTransform5.anchorMin = anchorMin;
		_plate.rectTransform.pivot = new Vector2(0.5f, 1f);
		_plate.rectTransform.anchoredPosition = new Vector2(0f, 8f);
		_who = DeviceUI.Text(rectTransform4, "", DeviceFonts.Display, 14, Color.white, TextAnchor.UpperCenter, wrap: false, "Speaker");
		_who.rectTransform.FillParent(0f, 0f, 0f, 96f);
		DeviceUI.Shadow(_who, 1.5f);
		_text = DeviceUI.Text(rectTransform4, "", DeviceFonts.Body, 28, new Color(0.95f, 0.97f, 1f), TextAnchor.UpperCenter, wrap: true);
		_text.rectTransform.FillParent(0f, 24f);
		DeviceUI.Shadow(_text);
	}

	private void FitPlate()
	{
		float x = Mathf.Min(1360f, Mathf.Max(_text.preferredWidth, _who.preferredWidth) + 90f);
		float y = 24f + _text.preferredHeight + 22f;
		_plate.rectTransform.sizeDelta = new Vector2(x, y);
	}

	private void OnDestroy()
	{
		if (_instance == this)
		{
			_instance = null;
		}
	}
}
