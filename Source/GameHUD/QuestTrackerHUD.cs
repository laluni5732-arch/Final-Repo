using CyberpunkCity;
using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace GameHUD;

public class QuestTrackerHUD : MonoBehaviour
{
	private struct Look
	{
		public float w;

		public int kicker;

		public int dist;

		public int title;

		public int obj;

		public float titleY;

		public float objY;
	}

	private static readonly Look Normal = new Look
	{
		w = 380f,
		kicker = 11,
		dist = 12,
		title = 20,
		obj = 16,
		titleY = 26f,
		objY = 54f
	};

	private static readonly Look Big = new Look
	{
		w = 520f,
		kicker = 14,
		dist = 15,
		title = 27,
		obj = 21,
		titleY = 32f,
		objY = 70f
	};

	private const float MinH = 92f;

	private float W = Normal.w;

	private float H = 92f;

	private bool _large;

	private RectTransform _root;

	private CanvasGroup _group;

	private Image _bar;

	private Image _flash;

	private Text _kicker;

	private Text _title;

	private Text _objective;

	private Text _distance;

	private string _shownObjective;

	private string _shownTitle;

	private string _shownKicker;

	private float _flashT;

	private float _show;

	private float _doneT;

	private Color _accent = new Color(1f, 0.78f, 0.25f);

	private int _layoutVersion = -1;

	private string _laidOut;

	public float Alpha { get; set; } = 1f;

	public static QuestTrackerHUD Build(RectTransform screen)
	{
		RectTransform rectTransform = HUDTheme.Rect("Quest Tracker", screen).Place(new Vector2(0f, 0.64f), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(Normal.w, 92f));
		QuestTrackerHUD questTrackerHUD = rectTransform.gameObject.AddComponent<QuestTrackerHUD>();
		questTrackerHUD._root = rectTransform;
		questTrackerHUD._group = rectTransform.gameObject.AddComponent<CanvasGroup>();
		questTrackerHUD._group.blocksRaycasts = false;
		questTrackerHUD._group.interactable = false;
		questTrackerHUD._group.alpha = 0f;
		HUDTheme.Img("Bg", rectTransform, HUDTheme.Panel, HUDTheme.PanelBg.WithAlpha(0.92f)).rectTransform.Fill();
		questTrackerHUD._flash = HUDTheme.Img("Flash", rectTransform, HUDTheme.Panel, Color.clear);
		questTrackerHUD._flash.rectTransform.Fill();
		questTrackerHUD._bar = HUDTheme.Img("Bar", rectTransform, null, questTrackerHUD._accent);
		questTrackerHUD._bar.rectTransform.anchorMin = new Vector2(0f, 0f);
		questTrackerHUD._bar.rectTransform.anchorMax = new Vector2(0f, 1f);
		questTrackerHUD._bar.rectTransform.pivot = new Vector2(0f, 0.5f);
		questTrackerHUD._bar.rectTransform.sizeDelta = new Vector2(4f, 0f);
		questTrackerHUD._bar.rectTransform.anchoredPosition = Vector2.zero;
		questTrackerHUD._kicker = DeviceUI.Text(rectTransform, DeviceUI.Track("SIDE QUEST"), DeviceFonts.Display, 10, questTrackerHUD._accent, TextAnchor.UpperLeft, wrap: false, "Kicker");
		questTrackerHUD._kicker.rectTransform.FillParent(16f, 9f, 12f);
		questTrackerHUD._distance = DeviceUI.Text(rectTransform, "", DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperRight, wrap: false, "Distance");
		questTrackerHUD._distance.rectTransform.FillParent(16f, 9f, 12f);
		questTrackerHUD._title = DeviceUI.Text(rectTransform, "", DeviceFonts.BodyBold, 19, Color.white, TextAnchor.UpperLeft, wrap: false, "Title");
		questTrackerHUD._title.rectTransform.FillParent(16f, 24f, 12f);
		DeviceUI.Shadow(questTrackerHUD._title, 1.5f);
		questTrackerHUD._objective = DeviceUI.Text(rectTransform, "", DeviceFonts.Body, 15, HUDTheme.TextMain, TextAnchor.UpperLeft, wrap: true, "Objective");
		questTrackerHUD._objective.rectTransform.FillParent(16f, 50f, 12f, 4f);
		DeviceUI.Shadow(questTrackerHUD._objective, 1.2f);
		questTrackerHUD.ApplyLook(large: false);
		SideQuests.Changed += questTrackerHUD.OnChanged;
		return questTrackerHUD;
	}

	private void OnDestroy()
	{
		SideQuests.Changed -= OnChanged;
	}

	private static void SetSize(Text t, int size)
	{
		AccessibleText component = t.GetComponent<AccessibleText>();
		if (component != null)
		{
			component.baseSize = size;
			component.Apply();
		}
		else
		{
			t.fontSize = UIAccess.Size(size);
		}
	}

	private void ApplyLook(bool large)
	{
		_large = large;
		Look look = (large ? Big : Normal);
		W = look.w;
		SetSize(_kicker, look.kicker);
		SetSize(_distance, look.dist);
		SetSize(_title, look.title);
		SetSize(_objective, look.obj);
		_title.rectTransform.FillParent(16f, look.titleY - 2f, 12f);
		_objective.rectTransform.FillParent(16f, look.objY - 4f, 14f, 4f);
		_layoutVersion = -1;
	}

	private void FitHeight()
	{
		if (!(_laidOut == _objective.text) || _layoutVersion != UIAccess.Version)
		{
			_laidOut = _objective.text;
			_layoutVersion = UIAccess.Version;
			Look look = (_large ? Big : Normal);
			_root.sizeDelta = new Vector2(W, 92f);
			TextGenerationSettings generationSettings = _objective.GetGenerationSettings(new Vector2(W - 30f, 0f));
			float num = _objective.cachedTextGeneratorForLayout.GetPreferredHeight(_objective.text, generationSettings) / Mathf.Max(0.01f, _objective.pixelsPerUnit);
			H = Mathf.Max(92f, look.objY + num + 14f);
			_root.sizeDelta = new Vector2(W, H);
		}
	}

	private void OnChanged(SideQuest q, string what)
	{
		if (q != null)
		{
			_accent = q.Accent;
			_flashT = 1f;
			if (what == "done")
			{
				_doneT = 4f;
				_title.text = q.Title.ToUpperInvariant();
				_objective.text = "<color=#" + HUDTheme.Hex(HUDTheme.Heal) + ">✔</color> Quest complete";
				_distance.text = "";
				HUDAudio.Play(HUDAudio.Pickup, 0.7f, 1.1f);
			}
			else
			{
				HUDAudio.Play(HUDAudio.UIClick, 0.8f, 1.25f);
			}
		}
	}

	private void Update()
	{
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		SideQuest tracked = SideQuests.Tracked;
		_doneT = Mathf.Max(0f, _doneT - unscaledDeltaTime);
		bool flag = (tracked != null || _doneT > 0f) && CityPlayerController.Active != null;
		_show = Mathf.MoveTowards(_show, flag ? 1f : 0f, unscaledDeltaTime * 4f);
		_group.alpha = _show * Alpha;
		_root.anchoredPosition = new Vector2(Mathf.Lerp((0f - W) * 0.4f, 28f, Mathf.SmoothStep(0f, 1f, _show)), 0f);
		if (tracked != null && _doneT <= 0f)
		{
			if (tracked.Large != _large)
			{
				ApplyLook(tracked.Large);
			}
			_accent = tracked.Accent;
			if (tracked.Title != _shownTitle)
			{
				_shownTitle = tracked.Title;
				_title.text = tracked.Title.ToUpperInvariant();
			}
			string text = tracked.Kicker ?? "";
			if (text != _shownKicker)
			{
				_shownKicker = text;
				_kicker.text = DeviceUI.Track(text);
			}
			string objective = tracked.Objective;
			if (objective != _shownObjective)
			{
				if (_shownObjective != null)
				{
					_flashT = 1f;
				}
				_shownObjective = objective;
				_objective.text = "<color=#" + HUDTheme.Hex(_accent) + ">▸</color> " + objective;
			}
			Vector3? target = tracked.Target;
			CityPlayerController active = CityPlayerController.Active;
			if (target.HasValue && active != null)
			{
				Vector3 vector = target.Value - active.transform.position;
				vector.y = 0f;
				float magnitude = vector.magnitude;
				_distance.text = ((magnitude < 15f) ? "HERE" : ((magnitude >= 1000f) ? ((magnitude / 1000f).ToString("0.0") + " KM") : (Mathf.RoundToInt(magnitude / 5f) * 5 + " M")));
			}
			else
			{
				_distance.text = "";
			}
		}
		else if (tracked == null && _doneT <= 0f)
		{
			_shownObjective = null;
			_shownTitle = null;
		}
		FitHeight();
		_kicker.color = _accent;
		_bar.color = _accent;
		_flashT = Mathf.MoveTowards(_flashT, 0f, unscaledDeltaTime * 1.6f);
		_flash.color = _accent.WithAlpha(0.28f * _flashT * _flashT);
	}
}
