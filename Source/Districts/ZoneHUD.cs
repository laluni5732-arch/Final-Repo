using CyberpunkCity;
using Devices;
using GameHUD;
using GameMenu;
using UnityEngine;
using UnityEngine.UI;

namespace Districts;

public class ZoneHUD : MonoBehaviour
{
	private Canvas _canvas;

	private CanvasGroup _chipGroup;

	private CanvasGroup _bannerGroup;

	private Text _chipName;

	private Text _chipLevel;

	private Text _bannerName;

	private Text _bannerLine;

	private Text _bannerWarn;

	private Image _chipBar;

	private Image _bannerBar;

	private ZoneId _current;

	private bool _known;

	private float _bannerT = -99f;

	private float _next;

	private void Awake()
	{
		GameObject gameObject = new GameObject("Zone HUD", typeof(RectTransform))
		{
			layer = 5
		};
		Object.DontDestroyOnLoad(gameObject);
		_canvas = gameObject.AddComponent<Canvas>();
		_canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		_canvas.sortingOrder = 8;
		CanvasScaler canvasScaler = gameObject.AddComponent<CanvasScaler>();
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
		canvasScaler.matchWidthOrHeight = 0.5f;
		UIAccess.MarkHud(canvasScaler);
		RectTransform parent = (RectTransform)gameObject.transform;
		RectTransform rectTransform = DeviceUI.Rect(parent, "Zone Chip").Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -338f), new Vector2(250f, 46f));
		_chipGroup = rectTransform.gameObject.AddComponent<CanvasGroup>();
		_chipGroup.alpha = 0f;
		_chipGroup.blocksRaycasts = false;
		HUDTheme.Img("Bg", rectTransform, HUDTheme.Panel, HUDTheme.PanelBg.WithAlpha(0.92f)).rectTransform.Fill();
		_chipBar = DeviceUI.Img(rectTransform, HUDTheme.Accent, null, "Bar");
		_chipBar.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(4f, 46f));
		_chipName = DeviceUI.Text(rectTransform, "", DeviceFonts.Heavy, 18, Color.white, TextAnchor.UpperLeft, wrap: false, "Name");
		_chipName.rectTransform.FillParent(14f, 4f, 8f);
		_chipName.rectTransform.anchorMin = new Vector2(0f, 0.45f);
		_chipLevel = DeviceUI.Text(rectTransform, "", DeviceFonts.BodyBold, 15, HUDTheme.TextDim, TextAnchor.LowerLeft, wrap: false, "Level");
		_chipLevel.rectTransform.FillParent(14f, 0f, 8f, 4f);
		_chipLevel.rectTransform.anchorMax = new Vector2(1f, 0.45f);
		_chipLevel.supportRichText = true;
		RectTransform rectTransform2 = DeviceUI.Rect(parent, "Zone Banner").Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -205f), new Vector2(1000f, 150f));
		_bannerGroup = rectTransform2.gameObject.AddComponent<CanvasGroup>();
		_bannerGroup.alpha = 0f;
		_bannerGroup.blocksRaycasts = false;
		_bannerName = DeviceUI.Text(rectTransform2, "", DeviceFonts.Heavy, 56, Color.white, TextAnchor.UpperCenter, wrap: false, "Name");
		_bannerName.rectTransform.FillParent(0f, 0f, 0f, 70f);
		DeviceUI.Shadow(_bannerName, 3f);
		_bannerBar = DeviceUI.Img(rectTransform2, Color.white, null, "Bar");
		_bannerBar.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -76f), new Vector2(360f, 3f));
		_bannerLine = DeviceUI.Text(rectTransform2, "", DeviceFonts.BodyBold, 24, HUDTheme.TextMain, TextAnchor.UpperCenter, wrap: false, "Line");
		_bannerLine.rectTransform.FillParent(0f, 86f, 0f, 30f);
		DeviceUI.Shadow(_bannerLine);
		_bannerWarn = DeviceUI.Text(rectTransform2, "", DeviceFonts.BodyBold, 20, HUDTheme.Warn, TextAnchor.UpperCenter, wrap: false, "Warn");
		_bannerWarn.rectTransform.FillParent(0f, 118f);
		DeviceUI.Shadow(_bannerWarn);
	}

	private void OnDestroy()
	{
		if (_canvas != null)
		{
			Object.Destroy(_canvas.gameObject);
		}
	}

	private void Update()
	{
		GameObject player = CityPlayerSpawner.Player;
		bool flag = player != null && CityZones.HasLayout && GameFlow.InGame;
		_chipGroup.alpha = Mathf.MoveTowards(_chipGroup.alpha, (flag && !OverlayWindow.IsOpen) ? 1f : 0f, Time.unscaledDeltaTime * 3f);
		float num = Time.unscaledTime - _bannerT;
		_bannerGroup.alpha = (flag ? Mathf.Clamp01(Mathf.Min(num * 3f, (4.2f - num) * 1.5f)) : 0f);
		if (!flag)
		{
			_known = false;
		}
		else
		{
			if (Time.unscaledTime < _next)
			{
				return;
			}
			_next = Time.unscaledTime + 0.25f;
			if (_known && CityZones.OffStreets)
			{
				return;
			}
			ZoneId zoneId = CityZones.ZoneAt(player.transform.position);
			ZoneDefinition zoneDefinition = CityZones.Get(zoneId);
			int localLevel = CityZones.LocalLevel;
			_chipName.text = zoneDefinition.UpperName;
			_chipName.color = Color.Lerp(zoneDefinition.color, Color.white, 0.25f);
			_chipBar.color = zoneDefinition.color;
			if (zoneDefinition.neutral)
			{
				_chipLevel.text = "Neutral ground  //  no warrants";
			}
			else
			{
				string arg = ((localLevel >= zoneDefinition.recommendedLevel) ? $"rec. {zoneDefinition.recommendedLevel}" : $"<color=#{HUDTheme.Hex(HUDTheme.Warn)}>rec. {zoneDefinition.recommendedLevel}</color>");
				_chipLevel.text = $"Level {zoneDefinition.requiredLevel}+  //  {arg}  //  you: {localLevel}";
			}
			if (!_known || zoneId != _current)
			{
				bool num2 = !_known;
				_known = true;
				_current = zoneId;
				if (!num2 || !(Time.timeSinceLevelLoad < 3f))
				{
					_bannerT = Time.unscaledTime;
					_bannerName.text = zoneDefinition.UpperName;
					_bannerName.color = Color.Lerp(zoneDefinition.color, Color.white, 0.3f);
					_bannerBar.color = zoneDefinition.color;
					_bannerLine.text = zoneDefinition.tagline;
					_bannerWarn.text = (zoneDefinition.neutral ? "Neutral zone: no bounties here" : ((localLevel < zoneDefinition.recommendedLevel) ? $"Recommended level {zoneDefinition.recommendedLevel}  //  you're level {localLevel}: watch yourself" : $"Bounty zone  //  level {zoneDefinition.requiredLevel}+"));
					_bannerWarn.color = (zoneDefinition.neutral ? HUDTheme.Accent : ((localLevel < zoneDefinition.recommendedLevel) ? HUDTheme.Warn : HUDTheme.TextDim));
				}
			}
		}
	}
}
