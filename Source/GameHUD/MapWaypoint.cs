using System;
using CyberpunkCity;
using UnityEngine;
using UnityEngine.UI;

namespace GameHUD;

public class MapWaypoint : MonoBehaviour
{
	public static float ArriveDistance = 14f;

	private string _label;

	private MinimapMarker _marker;

	private Canvas _canvas;

	private RectTransform _root;

	private RectTransform _icon;

	private RectTransform _arrow;

	private Text _dist;

	private Text _name;

	private float _born;

	private int _palette;

	public static Color Tint => GameColors.Waypoint;

	public static MapWaypoint Current { get; private set; }

	public static bool Active => Current != null;

	public static Vector3 Position
	{
		get
		{
			if (!(Current != null))
			{
				return Vector3.zero;
			}
			return Current.transform.position;
		}
	}

	public static string Label
	{
		get
		{
			if (!(Current != null))
			{
				return "";
			}
			return Current._label;
		}
	}

	public static event Action Changed;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Current = null;
		MapWaypoint.Changed = null;
	}

	public static void Set(Vector3 worldPosition, string label = "")
	{
		if (Physics.Raycast(new Vector3(worldPosition.x, 800f, worldPosition.z), Vector3.down, out var hitInfo, 1600f, -5, QueryTriggerInteraction.Ignore))
		{
			worldPosition.y = hitInfo.point.y;
		}
		if (Current == null)
		{
			Current = new GameObject("Map Waypoint").AddComponent<MapWaypoint>();
		}
		Current.transform.position = worldPosition;
		Current._label = label ?? "";
		Current._born = Time.unscaledTime;
		if (Current._marker != null)
		{
			Current._marker.label = (string.IsNullOrEmpty(label) ? "Waypoint" : label);
		}
		HUDAudio.Play(HUDAudio.UIClick, 0.6f, 1.4f);
		MapWaypoint.Changed?.Invoke();
	}

	public static void Clear()
	{
		if (!(Current == null))
		{
			UnityEngine.Object.Destroy(Current.gameObject);
			Current = null;
			MapWaypoint.Changed?.Invoke();
		}
	}

	private void Awake()
	{
		_marker = MinimapMarker.Add(base.gameObject, MinimapIcon.Pin, Tint, "", "Waypoint", clampToEdge: true, 24f, 90).WithRole(HudColor.Waypoint);
		_marker.category = MapCategory.Waypoint;
		Build();
	}

	private void OnDestroy()
	{
		if (_canvas != null)
		{
			UnityEngine.Object.Destroy(_canvas.gameObject);
		}
		if (Current == this)
		{
			Current = null;
		}
	}

	private void Build()
	{
		GameObject gameObject = new GameObject("Waypoint HUD", typeof(RectTransform))
		{
			layer = 5
		};
		_canvas = gameObject.AddComponent<Canvas>();
		_canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		_canvas.sortingOrder = 46;
		CanvasScaler canvasScaler = gameObject.AddComponent<CanvasScaler>();
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
		canvasScaler.matchWidthOrHeight = 0.5f;
		UIAccess.MarkHud(canvasScaler);
		RectTransform parent = (RectTransform)gameObject.transform;
		_root = HUDTheme.Rect("Waypoint", parent).Place(Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
		_icon = HUDTheme.Img("Pin", _root, Minimap.IconSprite(MinimapIcon.Pin), Tint).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(30f, 30f));
		HUDTheme.AddShadow(_icon.GetComponent<Image>(), 2f, 0.7f);
		_arrow = HUDTheme.Img("Arrow", _root, Minimap.PlayerArrowSprite, Tint).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22f, 22f));
		_dist = HUDTheme.Label("Distance", _root, "", 15, HUDTheme.TextMain, TextAnchor.UpperCenter, FontStyle.Bold);
		_dist.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(200f, 20f));
		HUDTheme.AddShadow(_dist);
		_name = HUDTheme.Label("Label", _root, "", 12, Tint, TextAnchor.UpperCenter, FontStyle.Bold);
		_palette = GameColors.Version;
		_name.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(260f, 18f));
		HUDTheme.AddShadow(_name);
	}

	private void LateUpdate()
	{
		CityPlayerController active = CityPlayerController.Active;
		Camera camera = ((active != null) ? active.playerCamera : Camera.main);
		if (camera == null || _canvas == null)
		{
			return;
		}
		Vector3 position = base.transform.position + Vector3.up * 1.2f;
		Vector3 vector = ((active != null) ? active.transform.position : camera.transform.position);
		float num = Vector2.Distance(new Vector2(vector.x, vector.z), new Vector2(position.x, position.z));
		if (num < ArriveDistance && Time.unscaledTime - _born > 2f)
		{
			HUDMessages.Show("WAYPOINT REACHED", Tint);
			HUDAudio.Play(HUDAudio.Pickup, 0.5f, 1.3f);
			Clear();
			return;
		}
		_canvas.enabled = !CityPlayerController.UIWantsKeyboard && !Minimap.HiddenBySettings;
		if (!_canvas.enabled)
		{
			return;
		}
		if (_palette != GameColors.Version)
		{
			_palette = GameColors.Version;
			_icon.GetComponent<Image>().color = Tint;
			_arrow.GetComponent<Image>().color = Tint;
			_name.color = Tint;
		}
		Vector2 size = ((RectTransform)_canvas.transform).rect.size;
		Vector3 vector2 = camera.WorldToViewportPoint(position);
		bool num2 = vector2.z < 0f;
		Vector2 vector3 = new Vector2(vector2.x, vector2.y);
		if (num2)
		{
			vector3 = new Vector2(1f - vector3.x, 1f - vector3.y);
		}
		bool flag = num2 || vector3.x < 0.05f || vector3.x > 0.95f || vector3.y < 0.05f || vector3.y > 0.95f;
		Vector2 vector4 = vector3 - new Vector2(0.5f, 0.5f);
		if (flag)
		{
			if (vector4.sqrMagnitude < 1E-06f)
			{
				vector4 = Vector2.down;
			}
			float num3 = Mathf.Min(0.45f / Mathf.Max(0.0001f, Mathf.Abs(vector4.x)), 0.45f / Mathf.Max(0.0001f, Mathf.Abs(vector4.y)));
			vector3 = new Vector2(0.5f, 0.5f) + vector4 * num3;
		}
		_root.anchoredPosition = new Vector2(vector3.x * size.x, vector3.y * size.y);
		_arrow.gameObject.SetActive(flag);
		_icon.gameObject.SetActive(!flag);
		if (flag)
		{
			_arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(vector4.y, vector4.x) * 57.29578f - 90f);
		}
		_dist.text = ((num >= 1000f) ? ((num / 1000f).ToString("0.0") + " KM") : (Mathf.RoundToInt(num) + " M"));
		_name.text = (string.IsNullOrEmpty(_label) ? "" : _label.ToUpperInvariant());
	}
}
