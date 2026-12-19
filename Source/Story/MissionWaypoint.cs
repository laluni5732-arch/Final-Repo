using CyberpunkCity;
using Devices;
using GameHUD;
using GameMenu;
using UnityEngine;
using UnityEngine.UI;

namespace Story;

public class MissionWaypoint : MonoBehaviour
{
	public static readonly Color Red = new Color(1f, 0.17f, 0.2f);

	private static MissionWaypoint _instance;

	private Canvas _canvas;

	private CanvasGroup _group;

	private RectTransform _root;

	private RectTransform _icon;

	private RectTransform _arrow;

	private Text _dist;

	private Text _label;

	private float _alpha;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_instance = null;
	}

	public static void Ensure()
	{
		if (!(_instance != null))
		{
			_instance = new GameObject("Mission Waypoint").AddComponent<MissionWaypoint>();
		}
	}

	private void Awake()
	{
		Build();
	}

	private void OnDestroy()
	{
		if (_instance == this)
		{
			_instance = null;
		}
	}

	private void Build()
	{
		base.gameObject.layer = 5;
		_canvas = base.gameObject.AddComponent<Canvas>();
		_canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		_canvas.sortingOrder = 45;
		CanvasScaler canvasScaler = base.gameObject.AddComponent<CanvasScaler>();
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
		canvasScaler.matchWidthOrHeight = 0.5f;
		UIAccess.MarkHud(canvasScaler);
		_group = base.gameObject.AddComponent<CanvasGroup>();
		_group.blocksRaycasts = false;
		_group.interactable = false;
		_group.alpha = 0f;
		RectTransform parent = (RectTransform)base.transform;
		_root = HUDTheme.Rect("Waypoint", parent).Place(Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44f, 44f));
		Image image = HUDTheme.Img("Diamond", _root, null, Red);
		_icon = image.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));
		_icon.localRotation = Quaternion.Euler(0f, 0f, 45f);
		HUDTheme.AddShadow(image, 2f, 0.7f);
		HUDTheme.Img("Inner", _icon, null, new Color(0.12f, 0.01f, 0.02f, 1f)).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 18f));
		HUDTheme.Label("Bang", _root, "!", 20, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(30f, 30f));
		_arrow = HUDTheme.Img("Arrow", _root, Minimap.PlayerArrowSprite, Red).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));
		_dist = HUDTheme.Label("Distance", _root, "", 19, Color.white, TextAnchor.UpperCenter, FontStyle.Bold);
		_dist.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(220f, 26f));
		HUDTheme.AddShadow(_dist);
		_label = HUDTheme.Label("Label", _root, "", 16, Red, TextAnchor.UpperCenter, FontStyle.Bold);
		_label.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(560f, 24f));
		HUDTheme.AddShadow(_label);
	}

	private bool Wanted(out Vector3 target)
	{
		target = default(Vector3);
		if (!GameFlow.InGame || PauseMenu.IsPaused)
		{
			return false;
		}
		if (IntroCinematic.Playing || Tutorial.Running || TutorialChoice.Open)
		{
			return false;
		}
		if (!StoryState.TutorialDone && !StoryMissions.Following)
		{
			return false;
		}
		if (CityPlayerController.UIWantsKeyboard || Minimap.HiddenBySettings)
		{
			return false;
		}
		Vector3? objectiveTarget = StoryMissions.ObjectiveTarget;
		if (!objectiveTarget.HasValue)
		{
			return false;
		}
		target = objectiveTarget.Value;
		return true;
	}

	private void LateUpdate()
	{
		CityPlayerController active = CityPlayerController.Active;
		Camera camera = ((active != null) ? active.playerCamera : Camera.main);
		Vector3 target;
		bool flag = Wanted(out target) && camera != null;
		_alpha = Mathf.MoveTowards(_alpha, flag ? 1f : 0f, Time.unscaledDeltaTime * 5f);
		if (!flag)
		{
			_group.alpha = _alpha;
			return;
		}
		Vector3 position = target + Vector3.up * (StoryMissions.InArena ? 0.6f : 2.6f);
		Vector3 vector = ((active != null) ? active.transform.position : camera.transform.position);
		float num = Vector2.Distance(new Vector2(vector.x, vector.z), new Vector2(position.x, position.z));
		float t = Mathf.InverseLerp(2.5f, 6f, num);
		_group.alpha = _alpha * Mathf.Lerp(0.15f, 1f, t);
		Vector2 size = ((RectTransform)_canvas.transform).rect.size;
		Vector3 vector2 = camera.WorldToViewportPoint(position);
		bool num2 = vector2.z < 0f;
		Vector2 vector3 = new Vector2(vector2.x, vector2.y);
		if (num2)
		{
			vector3 = new Vector2(1f - vector3.x, 1f - vector3.y);
		}
		bool flag2 = num2 || vector3.x < 0.06f || vector3.x > 0.94f || vector3.y < 0.06f || vector3.y > 0.94f;
		Vector2 vector4 = vector3 - new Vector2(0.5f, 0.5f);
		if (flag2)
		{
			if (vector4.sqrMagnitude < 1E-06f)
			{
				vector4 = Vector2.down;
			}
			float num3 = Mathf.Min(0.44f / Mathf.Max(0.0001f, Mathf.Abs(vector4.x)), 0.44f / Mathf.Max(0.0001f, Mathf.Abs(vector4.y)));
			vector3 = new Vector2(0.5f, 0.5f) + vector4 * num3;
		}
		_root.anchoredPosition = new Vector2(vector3.x * size.x, vector3.y * size.y);
		_arrow.gameObject.SetActive(flag2);
		if (flag2)
		{
			_arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(vector4.y, vector4.x) * 57.29578f - 90f);
		}
		_dist.text = ((num >= 1000f) ? ((num / 1000f).ToString("0.0") + " KM") : (Mathf.RoundToInt(num) + " M"));
		string text = ((StoryMissions.Runner != null) ? StoryMissions.Runner.Title : "");
		_label.text = DeviceUI.Track(StoryMissions.InArena ? "OBJECTIVE" : "MISSION") + ((string.IsNullOrEmpty(text) || StoryMissions.InArena) ? "" : ("  //  " + text.ToUpperInvariant()));
		float x = _root.anchoredPosition.x;
		float num4 = Mathf.Min(_label.preferredWidth, _label.rectTransform.rect.width) * 0.5f + 10f;
		bool flag3 = vector3.y < 0.16f;
		_label.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(x, num4, Mathf.Max(num4, size.x - num4)) - x, flag3 ? 76f : (-50f));
		float num5 = _dist.preferredWidth * 0.5f + 10f;
		_dist.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(x, num5, Mathf.Max(num5, size.x - num5)) - x, flag3 ? 50f : (-24f));
	}
}
