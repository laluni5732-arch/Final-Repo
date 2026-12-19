using System.Text;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Bounties;

public class BountyHUD : MonoBehaviour
{
	public static BountyTarget Featured;

	private static readonly Color Red = DeviceUI.Hex("#ff3b4f");

	private static readonly Color Ice = DeviceUI.Hex("#e6f7ff");

	private static readonly Color Cyan = DeviceUI.Hex("#7fd4f5");

	private static readonly Color Amber = DeviceUI.Hex("#ffb547");

	private Canvas _canvas;

	private RectTransform _root;

	private RectTransform _wp;

	private RectTransform _wpArrow;

	private RectTransform _bossFill;

	private RectTransform _bossGhost;

	private Image _wpDiamond;

	private Text _wpName;

	private Text _wpDist;

	private Text _bossCase;

	private Text _bossName;

	private Text _bossStatus;

	private Text _callout;

	private CanvasGroup _bossGroup;

	private CanvasGroup _calloutGroup;

	private BountyManager _mgr;

	private BountyTarget _shown;

	private float _ghost = 1f;

	private float _calloutT;

	private readonly StringBuilder _sb = new StringBuilder();

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetFeatured()
	{
		Featured = null;
	}

	private void Awake()
	{
		_mgr = GetComponent<BountyManager>();
		GameObject gameObject = new GameObject("Bounty HUD", typeof(RectTransform))
		{
			layer = 5
		};
		gameObject.transform.SetParent(base.transform, worldPositionStays: false);
		_canvas = gameObject.AddComponent<Canvas>();
		_canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		_canvas.sortingOrder = 45;
		CanvasScaler canvasScaler = gameObject.AddComponent<CanvasScaler>();
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
		canvasScaler.matchWidthOrHeight = 0.5f;
		UIAccess.MarkHud(canvasScaler);
		_root = (RectTransform)gameObject.transform;
		BuildWaypoint();
		BuildBossBar();
		BountyTarget.Announced += OnAnnounce;
	}

	private void OnDestroy()
	{
		BountyTarget.Announced -= OnAnnounce;
	}

	private void BuildWaypoint()
	{
		_wp = DeviceUI.Rect(_root, "Waypoint").Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
		_wpDiamond = DeviceUI.Img(_wp, Red, DeviceUI.Border2, "Diamond");
		_wpDiamond.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 18f));
		_wpDiamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
		DeviceUI.Img(_wpDiamond.transform, Red, null, "Dot").rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f));
		_wpArrow = DeviceUI.Rect(_wp, "Arrow").Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 60f));
		Image image = DeviceUI.Img(_wpArrow, Red, null, "Tip");
		image.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 12f));
		image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
		_wpName = DeviceUI.Text(_wp, "", DeviceFonts.Display, 12, Ice, TextAnchor.LowerCenter);
		_wpName.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(400f, 20f));
		DeviceUI.Shadow(_wpName, 1.5f);
		_wpDist = DeviceUI.Text(_wp, "", DeviceFonts.Display, 12, Red, TextAnchor.UpperCenter);
		_wpDist.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(300f, 20f));
		DeviceUI.Shadow(_wpDist, 1.5f);
	}

	private void BuildBossBar()
	{
		RectTransform rectTransform = DeviceUI.Rect(_root, "Boss Bar").Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(700f, 130f));
		_bossGroup = rectTransform.gameObject.AddComponent<CanvasGroup>();
		_bossGroup.alpha = 0f;
		_bossCase = DeviceUI.Text(rectTransform, "", DeviceFonts.Display, 11, Red, TextAnchor.UpperCenter);
		_bossCase.rectTransform.TopStrip(0f, 18f);
		DeviceUI.Shadow(_bossCase, 1.5f);
		_bossName = DeviceUI.Text(rectTransform, "", DeviceFonts.Display, 22, Ice, TextAnchor.UpperCenter);
		_bossName.rectTransform.TopStrip(20f, 30f);
		DeviceUI.Shadow(_bossName);
		Image image = DeviceUI.Img(rectTransform, DeviceUI.Hex("#14060a"), null, "Bar");
		image.rectTransform.TopStrip(56f, 14f, 30f, 30f);
		_bossGhost = DeviceUI.Img(image.transform, new Color(1f, 0.85f, 0.85f), null, "Ghost").rectTransform;
		_bossGhost.FillParent(2f, 2f, 2f, 2f);
		_bossFill = DeviceUI.Img(image.transform, Red, null, "Fill").rectTransform;
		_bossFill.FillParent(2f, 2f, 2f, 2f);
		DeviceUI.Img(_bossFill, new Color(1f, 1f, 1f, 0.25f), DeviceUI.GradientV, "Shine").rectTransform.FillParent();
		for (int i = 1; i < 4; i++)
		{
			Image image2 = DeviceUI.Img(image.transform, new Color(0f, 0f, 0f, 0.8f), null, "Tick");
			image2.rectTransform.anchorMin = new Vector2((float)i / 4f, 0f);
			image2.rectTransform.anchorMax = new Vector2((float)i / 4f, 1f);
			image2.rectTransform.sizeDelta = new Vector2(2f, 0f);
		}
		DeviceUI.Img(image.transform, Red.Alpha(0.9f), DeviceUI.Border, "Frame").rectTransform.FillParent();
		_bossStatus = DeviceUI.Text(rectTransform, "", DeviceFonts.Display, 11, Cyan, TextAnchor.UpperCenter);
		_bossStatus.rectTransform.TopStrip(76f, 18f);
		DeviceUI.Shadow(_bossStatus, 1.5f);
		_callout = DeviceUI.Text(rectTransform, "", DeviceFonts.Heavy, 26, Red, TextAnchor.UpperCenter);
		_callout.rectTransform.TopStrip(98f, 34f);
		DeviceUI.AddGlow(_callout, Red, 0.8f);
		_calloutGroup = _callout.gameObject.AddComponent<CanvasGroup>();
		_calloutGroup.alpha = 0f;
	}

	private void OnAnnounce(BountyTarget t, string text)
	{
		if (!(t != _shown) || !(_shown != null))
		{
			_callout.text = DeviceUI.Track(text.ToUpperInvariant());
			_callout.color = Red;
			_calloutT = 1.8f;
		}
	}

	private void LateUpdate()
	{
		CityPlayerController active = CityPlayerController.Active;
		bool flag = DeviceScreen.IsOpen || active == null || active.playerCamera == null || _mgr == null;
		_canvas.enabled = !flag;
		if (!flag)
		{
			float unscaledDeltaTime = Time.unscaledDeltaTime;
			UpdateWaypoint(active);
			UpdateBoss(active, unscaledDeltaTime);
		}
	}

	private void UpdateWaypoint(CityPlayerController pc)
	{
		BountyDefinition trackedNow = _mgr.TrackedNow;
		if (trackedNow == null || !_mgr.TrackPosition(trackedNow, out Vector3 position, out BountyManager.TrackKind kind) || (kind == BountyManager.TrackKind.Station && MapWaypoint.Active && (MapWaypoint.Position - position).sqrMagnitude < 900f))
		{
			_wp.gameObject.SetActive(value: false);
			return;
		}
		bool num = kind != BountyManager.TrackKind.Subject;
		_wp.gameObject.SetActive(value: true);
		Vector3 vector = pc.playerCamera.WorldToScreenPoint(position);
		bool num2 = vector.z < 0f;
		if (num2)
		{
			vector = new Vector3((float)Screen.width - vector.x, (float)Screen.height - vector.y, 0f - vector.z);
		}
		RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, vector, null, out var localPoint);
		Vector2 vector2 = _root.rect.size * 0.5f - new Vector2(60f, 60f);
		if (num2 || Mathf.Abs(localPoint.x) > vector2.x || Mathf.Abs(localPoint.y) > vector2.y)
		{
			Vector2 vector3 = ((localPoint.sqrMagnitude > 1f) ? localPoint.normalized : Vector2.down);
			float num3 = Mathf.Min(vector2.x / Mathf.Max(0.001f, Mathf.Abs(vector3.x)), vector2.y / Mathf.Max(0.001f, Mathf.Abs(vector3.y)));
			localPoint = vector3 * num3;
			_wpArrow.gameObject.SetActive(value: true);
			_wpArrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(vector3.y, vector3.x) * 57.29578f - 90f);
		}
		else
		{
			_wpArrow.gameObject.SetActive(value: false);
		}
		_wp.anchoredPosition = localPoint;
		Color color = (num ? Amber : Red);
		_wpDiamond.color = color;
		_wpDist.color = color;
		float magnitude = (position - pc.transform.position).magnitude;
		string text = trackedNow.subjectName.ToUpperInvariant();
		_wpName.text = DeviceUI.Track(kind switch
		{
			BountyManager.TrackKind.Body => "BODY: " + text, 
			BountyManager.TrackKind.Station => "POLICE STATION  //  TURN IN " + text, 
			_ => text, 
		});
		_wpDist.text = ((magnitude >= 1000f) ? ((magnitude / 1000f).ToString("0.0") + " KM") : (Mathf.RoundToInt(magnitude) + " M"));
	}

	private void UpdateBoss(CityPlayerController pc, float dt)
	{
		BountyTarget bountyTarget = null;
		float num = 60f;
		foreach (BountyDefinition item in BountyManager.Catalog)
		{
			BountyTarget bountyTarget2 = _mgr.LiveTarget(item);
			if (!(bountyTarget2 == null) && bountyTarget2.IsAlive && bountyTarget2.Engaged)
			{
				float num2 = Vector3.Distance(bountyTarget2.transform.position, pc.transform.position);
				if (num2 < num)
				{
					bountyTarget = bountyTarget2;
					num = num2;
				}
			}
		}
		if (Featured != null && Featured.IsAlive && Featured.Engaged)
		{
			bountyTarget = Featured;
		}
		if (bountyTarget != _shown)
		{
			_shown = bountyTarget;
			if (bountyTarget != null)
			{
				_ghost = bountyTarget.HealthFraction;
			}
		}
		_bossGroup.alpha = Mathf.MoveTowards(_bossGroup.alpha, (bountyTarget != null) ? 1f : 0f, dt * 4f);
		_calloutT -= dt;
		_calloutGroup.alpha = Mathf.Clamp01(_calloutT / 0.4f);
		if (bountyTarget == null)
		{
			return;
		}
		BountyDefinition definition = bountyTarget.Definition;
		int scaledForHunters = bountyTarget.ScaledForHunters;
		_bossCase.text = (definition.storyEncounter ? DeviceUI.Track(definition.classification.ToUpperInvariant()) : DeviceUI.Track("WANTED // CASE " + definition.caseNumber + "   " + Bank.Format(definition.reward) + ((scaledForHunters > 1) ? ("   //   CREW OF " + scaledForHunters + "  " + definition.CoopHealthScale(scaledForHunters).ToString("0.##") + "X") : "")));
		BossLevel.Rating r = BossLevel.Rate(definition, BossLevel.LocalLevel);
		_bossName.text = "<size=15><color=#" + ColorUtility.ToHtmlStringRGB(BossLevel.ColorOf(r)) + ">LV " + BossLevel.Of(definition) + " " + BossLevel.Label(r) + "</color></size>   " + definition.subjectName.ToUpperInvariant() + "  <size=15><color=#" + ColorUtility.ToHtmlStringRGB(Cyan) + ">" + definition.DisplayAlias.ToUpperInvariant() + "</color></size>";
		float healthFraction = bountyTarget.HealthFraction;
		_ghost = Mathf.MoveTowards(_ghost, healthFraction, dt * ((_ghost > healthFraction) ? 0.35f : 5f));
		_bossFill.anchorMax = new Vector2(healthFraction, 1f);
		_bossGhost.anchorMax = new Vector2(Mathf.Max(healthFraction, _ghost), 1f);
		_sb.Clear();
		foreach (BountyAbility ability in definition.abilities)
		{
			if (ability == null)
			{
				continue;
			}
			string text = ability.Status(bountyTarget);
			if (!string.IsNullOrEmpty(text))
			{
				if (_sb.Length > 0)
				{
					_sb.Append("     ");
				}
				_sb.Append(DeviceUI.Track(text.ToUpperInvariant()));
			}
		}
		_bossStatus.text = _sb.ToString();
	}
}
