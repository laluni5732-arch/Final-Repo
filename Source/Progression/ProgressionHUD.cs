using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Progression;

public class ProgressionHUD : MonoBehaviour
{
	private sealed class Popup
	{
		public Text text;

		public float t;
	}

	private static readonly Color Accent = new Color(1f, 0.78f, 0.25f);

	private static readonly Color Xp = new Color(0.45f, 0.9f, 1f);

	private Canvas _canvas;

	private RectTransform _root;

	private RectTransform _xpFill;

	private RectTransform _spChip;

	private RectTransform _banner;

	private RectTransform _popups;

	private Text _level;

	private Text _xpText;

	private Text _title;

	private Text _spText;

	private Text _spKey;

	private Text _bannerTitle;

	private Text _bannerBig;

	private Text _bannerSub;

	private CanvasGroup _bannerGroup;

	private Image _badgeFrame;

	private float _shownFrac;

	private float _bannerT;

	private float _pulse;

	private int _lastLevel = -1;

	private int _lastSp = -1;

	private readonly List<Popup> _active = new List<Popup>();

	private readonly Queue<(string big, string title, string sub, Color color)> _banners = new Queue<(string, string, string, Color)>();

	private void Start()
	{
		Build();
		PlayerProgress.XpGained += OnXp;
		PlayerProgress.LeveledUp += OnLevel;
		PlayerProgress.FeatReached += OnFeat;
		_shownFrac = PlayerProgress.LevelFraction;
	}

	private void OnDestroy()
	{
		PlayerProgress.XpGained -= OnXp;
		PlayerProgress.LeveledUp -= OnLevel;
		PlayerProgress.FeatReached -= OnFeat;
		if (_canvas != null)
		{
			Object.Destroy(_canvas.gameObject);
		}
	}

	private void OnEnable()
	{
		if (_canvas != null)
		{
			_canvas.gameObject.SetActive(value: true);
		}
	}

	private void OnDisable()
	{
		if (_canvas != null)
		{
			_canvas.gameObject.SetActive(value: false);
		}
	}

	private void Build()
	{
		GameObject gameObject = new GameObject("Progression HUD", typeof(RectTransform))
		{
			layer = 5
		};
		_canvas = gameObject.AddComponent<Canvas>();
		_canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		_canvas.sortingOrder = 47;
		CanvasScaler canvasScaler = gameObject.AddComponent<CanvasScaler>();
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
		canvasScaler.matchWidthOrHeight = 0.5f;
		UIAccess.MarkHud(canvasScaler);
		RectTransform parent = (RectTransform)gameObject.transform;
		_root = DeviceUI.Rect(parent, "Level").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -26f), new Vector2(330f, 64f));
		RectTransform parent2 = DeviceUI.Rect(_root, "Badge").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(58f, 58f));
		DeviceUI.Img(parent2, new Color(0.02f, 0.03f, 0.05f, 0.86f), DeviceUI.Chamfer, "Bg").rectTransform.FillParent();
		_badgeFrame = DeviceUI.Img(parent2, Accent, DeviceUI.ChamferBorder, "Frame");
		_badgeFrame.rectTransform.FillParent();
		DeviceUI.Text(parent2, "LV", DeviceFonts.Display, 9, Accent, TextAnchor.UpperCenter, wrap: false, "LV").rectTransform.FillParent(0f, 5f);
		_level = DeviceUI.Text(parent2, "1", DeviceFonts.Heavy, 26, Color.white, TextAnchor.MiddleCenter, wrap: false, "Level");
		_level.rectTransform.FillParent(0f, 12f, 0f, 2f);
		DeviceUI.Shadow(_level, 1.5f);
		_title = DeviceUI.Text(_root, "", DeviceFonts.Display, 11, HUDTheme.TextMain, TextAnchor.UpperLeft, wrap: false, "Title");
		_title.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(70f, -4f), new Vector2(260f, 16f));
		DeviceUI.Shadow(_title, 1.5f);
		Image image = DeviceUI.Img(_root, HUDTheme.TrackBg, null, "XP Track");
		image.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(70f, -24f), new Vector2(240f, 8f));
		_xpFill = DeviceUI.Img(image.rectTransform, Xp, null, "XP Fill").rectTransform;
		_xpFill.anchorMin = Vector2.zero;
		_xpFill.anchorMax = new Vector2(0f, 1f);
		_xpFill.pivot = new Vector2(0f, 0.5f);
		RectTransform xpFill = _xpFill;
		Vector2 offsetMin = (_xpFill.offsetMax = Vector2.zero);
		xpFill.offsetMin = offsetMin;
		_xpText = DeviceUI.Text(_root, "", DeviceFonts.BodyBold, 15, HUDTheme.TextDim, TextAnchor.UpperLeft, wrap: false, "XP");
		_xpText.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(70f, -34f), new Vector2(260f, 20f));
		DeviceUI.Shadow(_xpText, 1.5f);
		_spChip = DeviceUI.Rect(_root, "Skill Points").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -66f), new Vector2(230f, 26f));
		DeviceUI.Img(_spChip, Accent.Alpha(0.18f), DeviceUI.Chamfer, "Bg").rectTransform.FillParent();
		RectTransform parent3 = DeviceUI.Rect(_spChip, "Key").Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(3f, 0f), new Vector2(34f, 20f));
		DeviceUI.Img(parent3, Accent, DeviceUI.Chamfer, "Cap").rectTransform.FillParent();
		_spKey = DeviceUI.Text(parent3, "K", DeviceFonts.Heavy, 11, new Color(0.04f, 0.05f, 0.08f), TextAnchor.MiddleCenter, wrap: false, "Key");
		_spKey.rectTransform.FillParent(2f, 0f, 2f);
		_spKey.resizeTextForBestFit = true;
		_spKey.resizeTextMinSize = 7;
		_spKey.resizeTextMaxSize = 11;
		_spText = DeviceUI.Text(_spChip, "", DeviceFonts.Display, 11, Accent);
		_spText.rectTransform.FillParent(44f, 0f, 6f);
		_popups = DeviceUI.Rect(parent, "XP Popups").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(98f, -128f), new Vector2(400f, 140f));
		_banner = DeviceUI.Rect(parent, "Banner").Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -215f), new Vector2(700f, 140f));
		_bannerGroup = _banner.gameObject.AddComponent<CanvasGroup>();
		_bannerGroup.alpha = 0f;
		DeviceUI.Img(_banner, Color.black.Alpha(0.55f), HUDTheme.Glow, "Glow").rectTransform.FillParent(-60f, -20f, -60f, -20f);
		_bannerTitle = DeviceUI.Text(_banner, "", DeviceFonts.Display, 16, Accent, TextAnchor.UpperCenter, wrap: false, "Title");
		_bannerTitle.rectTransform.TopStrip(4f, 24f);
		_bannerBig = DeviceUI.Text(_banner, "", DeviceFonts.Heavy, 54, Color.white, TextAnchor.UpperCenter, wrap: false, "Big");
		_bannerBig.rectTransform.TopStrip(30f, 64f);
		DeviceUI.AddGlow(_bannerBig, Accent, 0.8f);
		_bannerSub = DeviceUI.Text(_banner, "", DeviceFonts.BodyBold, 22, HUDTheme.TextMain, TextAnchor.UpperCenter, wrap: false, "Sub");
		_bannerSub.rectTransform.TopStrip(98f, 30f);
		DeviceUI.Shadow(_bannerSub, 1.5f);
	}

	private void OnXp(long amount, string reason)
	{
		if (_popups == null || amount <= 0)
		{
			return;
		}
		if (string.IsNullOrEmpty(reason) && _active.Count > 0 && _active[_active.Count - 1].t > 1.2f && _active[_active.Count - 1].text.name == "trickle")
		{
			Popup popup = _active[_active.Count - 1];
			long result;
			long num = (long.TryParse(popup.text.text.Split(' ')[0].TrimStart('+').Replace(",", ""), out result) ? result : 0);
			popup.text.text = "+" + (num + amount).ToString("N0") + " XP";
			popup.t = 2.4f;
			return;
		}
		Text text = DeviceUI.Text(_popups, "+" + amount.ToString("N0") + " XP" + (string.IsNullOrEmpty(reason) ? "" : ("   <color=#" + HUDTheme.Hex(HUDTheme.TextMain) + ">" + reason.ToUpperInvariant() + "</color>")), DeviceFonts.Display, 13, Xp, TextAnchor.UpperLeft, wrap: false, string.IsNullOrEmpty(reason) ? "trickle" : "popup");
		text.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(400f, 20f));
		DeviceUI.Shadow(text, 1.5f);
		_active.Add(new Popup
		{
			text = text,
			t = 2.4f
		});
		while (_active.Count > 5)
		{
			Object.Destroy(_active[0].text.gameObject);
			_active.RemoveAt(0);
		}
	}

	private void OnLevel(int level, int points)
	{
		_banners.Enqueue((level.ToString(), "LEVEL UP", "+" + points + " SKILL POINT" + ((points == 1) ? "" : "S"), Accent));
		HUDAudio.Play(HUDAudio.HealSound, 1f, 1.5f);
		_pulse = 1f;
	}

	private void OnFeat(FeatDef f, int tier, int points)
	{
		_banners.Enqueue((f.title.ToUpperInvariant(), "FEAT  " + Roman(tier), Feats.Goal(f, tier - 1) + "   +" + points + " SKILL POINT" + ((points == 1) ? "" : "S"), Xp));
		HUDAudio.Play(HUDAudio.Pickup, 0.9f, 1.2f);
	}

	private static string Roman(int n)
	{
		return n switch
		{
			1 => "I", 
			2 => "II", 
			3 => "III", 
			4 => "IV", 
			5 => "V", 
			6 => "VI", 
			7 => "VII", 
			_ => n.ToString(), 
		};
	}

	private void LateUpdate()
	{
		if (_canvas == null)
		{
			return;
		}
		bool flag = CityPlayerController.Active != null && !CityPlayerController.UIWantsKeyboard && !DeviceScreen.IsOpen;
		_canvas.enabled = flag;
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		int level = PlayerProgress.Level;
		int skillPoints = PlayerProgress.SkillPoints;
		if (level != _lastLevel)
		{
			_lastLevel = level;
			_level.text = level.ToString();
			_title.text = DeviceUI.Track((level >= 50) ? "MAX LEVEL" : ("HUNTER LEVEL " + level));
			_shownFrac = 0f;
		}
		float levelFraction = PlayerProgress.LevelFraction;
		_shownFrac = Mathf.MoveTowards(_shownFrac, levelFraction, unscaledDeltaTime * 0.8f);
		_xpFill.anchorMax = new Vector2(_shownFrac, 1f);
		_xpText.text = ((level >= 50) ? "" : (PlayerProgress.Xp.ToString("N0") + " / " + PlayerProgress.XpNeeded.ToString("N0") + " XP"));
		if (skillPoints != _lastSp)
		{
			_lastSp = skillPoints;
			_spText.text = DeviceUI.Track(skillPoints + " SKILL POINT" + ((skillPoints == 1) ? "" : "S"));
		}
		_spChip.gameObject.SetActive(skillPoints > 0);
		_spKey.text = Keybinds.Name(GameAction.SkillsMenu);
		_pulse = Mathf.MoveTowards(_pulse, 0f, unscaledDeltaTime * 1.2f);
		_badgeFrame.color = Color.Lerp(Accent, Color.white, _pulse);
		if (skillPoints > 0)
		{
			_spChip.localScale = Vector3.one * (1f + 0.03f * Mathf.Sin(Time.unscaledTime * 4f));
		}
		for (int num = _active.Count - 1; num >= 0; num--)
		{
			Popup popup = _active[num];
			popup.t -= unscaledDeltaTime;
			if (popup.t <= 0f)
			{
				Object.Destroy(popup.text.gameObject);
				_active.RemoveAt(num);
			}
			else
			{
				Color color = popup.text.color;
				color.a = Mathf.Clamp01(popup.t / 0.6f);
				popup.text.color = color;
			}
		}
		for (int i = 0; i < _active.Count; i++)
		{
			_active[i].text.rectTransform.anchoredPosition = Vector2.Lerp(_active[i].text.rectTransform.anchoredPosition, new Vector2(0f, (float)(-(_active.Count - 1 - i)) * 22f), unscaledDeltaTime * 12f);
		}
		if (_bannerT <= 0f && _banners.Count > 0)
		{
			var (text, s, text2, color2) = _banners.Dequeue();
			_bannerBig.text = text;
			_bannerTitle.text = DeviceUI.Track(s);
			_bannerTitle.color = color2;
			_bannerSub.text = text2;
			_bannerBig.fontSize = ((text.Length > 6) ? 40 : 54);
			_bannerT = 3.2f;
		}
		if (_bannerT > 0f)
		{
			_bannerT -= unscaledDeltaTime;
			float alpha = ((_bannerT > 2.9f) ? ((3.2f - _bannerT) / 0.3f) : Mathf.Clamp01(_bannerT / 0.5f));
			_bannerGroup.alpha = alpha;
			_banner.localScale = Vector3.one * (1f + 0.15f * Mathf.Clamp01((_bannerT - 2.9f) / 0.3f));
		}
		else
		{
			_bannerGroup.alpha = 0f;
		}
	}
}
