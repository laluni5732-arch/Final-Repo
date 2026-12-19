using System;
using System.Collections;
using System.Collections.Generic;
using CyberpunkCity;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameHUD;

[DisallowMultipleComponent]
public class Minimap : MonoBehaviour
{
	private sealed class MarkerView
	{
		public RectTransform rt;

		public Image icon;

		public Text glyph;

		public MinimapIcon shape;

		public Color color;

		public string text;

		public float size;
	}

	private static class Sprites
	{
		private static Sprite _circle;

		private static Sprite _ring;

		private static Sprite _thinRing;

		private static Sprite _diamond;

		private static Sprite _square;

		private static Sprite _arrow;

		private static Sprite _cone;

		private static Sprite _car;

		private static Sprite _pin;

		public static Sprite Circle
		{
			get
			{
				if (!(_circle != null))
				{
					return _circle = Paint("MM_Circle", 128, (Vector2 p, int n) => SDF.Circle(p, C(n), (float)n * 0.5f - 1.5f));
				}
				return _circle;
			}
		}

		public static Sprite Ring
		{
			get
			{
				if (!(_ring != null))
				{
					return _ring = Paint("MM_Ring", 256, (Vector2 p, int n) => SDF.Ring(p, C(n), (float)n * 0.5f - 4f, 1.8f));
				}
				return _ring;
			}
		}

		public static Sprite ThinRing
		{
			get
			{
				if (!(_thinRing != null))
				{
					return _thinRing = Paint("MM_ThinRing", 128, (Vector2 p, int n) => SDF.Ring(p, C(n), (float)n * 0.5f - 3f, 1.6f));
				}
				return _thinRing;
			}
		}

		public static Sprite Diamond
		{
			get
			{
				if (!(_diamond != null))
				{
					return _diamond = Paint("MM_Diamond", 64, (Vector2 p, int n) => SDF.Box(p, C(n), Vector2.one * n * 0.3f, 45f, 3f));
				}
				return _diamond;
			}
		}

		public static Sprite Square
		{
			get
			{
				if (!(_square != null))
				{
					return _square = Paint("MM_Square", 64, (Vector2 p, int n) => SDF.Box(p, C(n), Vector2.one * ((float)n * 0.5f - 6f), 0f, 9f));
				}
				return _square;
			}
		}

		public static Sprite Arrow
		{
			get
			{
				if (!(_arrow != null))
				{
					return _arrow = Paint("MM_Arrow", 64, (Vector2 p, int n) => Polygon(p, new Vector2[4]
					{
						new Vector2((float)n * 0.5f, (float)n * 0.95f),
						new Vector2((float)n * 0.86f, (float)n * 0.1f),
						new Vector2((float)n * 0.5f, (float)n * 0.3f),
						new Vector2((float)n * 0.14f, (float)n * 0.1f)
					}) - 0.5f);
				}
				return _arrow;
			}
		}

		public static Sprite Cone
		{
			get
			{
				if (!(_cone != null))
				{
					return _cone = Paint("MM_Cone", 128, delegate(Vector2 p, int n)
					{
						Vector2 vector = p - new Vector2((float)n * 0.5f, 0f);
						float num = Mathf.Abs(Mathf.Atan2(vector.x, vector.y)) * 57.29578f;
						float num2 = Mathf.Clamp01((38f - num) / 6f);
						float num3 = Mathf.Pow(Mathf.Clamp01(1f - vector.magnitude / (float)n), 1.4f);
						return 0.5f - num2 * num3;
					});
				}
				return _cone;
			}
		}

		public static Sprite Car
		{
			get
			{
				if (!(_car != null))
				{
					return _car = PaintAlpha("MM_Car", 64, delegate(Vector2 p, int n)
					{
						Vector2 vector = new Vector2((float)n * 0.5f, (float)n * 0.5f);
						float num = SDF.Box(p, vector, new Vector2((float)n * 0.2f, (float)n * 0.44f), 0f, (float)n * 0.11f);
						float num2 = Mathf.Clamp01(0.5f - num);
						float a = SDF.Box(p, vector + new Vector2(0f, (float)n * 0.13f), new Vector2((float)n * 0.15f, (float)n * 0.07f), 0f, (float)n * 0.03f);
						float b = SDF.Box(p, vector - new Vector2(0f, (float)n * 0.2f), new Vector2((float)n * 0.14f, (float)n * 0.045f), 0f, (float)n * 0.02f);
						float num3 = Mathf.Clamp01(0.5f - Mathf.Min(a, b));
						return num2 * (1f - 0.55f * num3);
					});
				}
				return _car;
			}
		}

		public static Sprite Pin
		{
			get
			{
				if (!(_pin != null))
				{
					return _pin = Paint("MM_Pin", 64, delegate(Vector2 p, int n)
					{
						Vector2 vector = new Vector2((float)n * 0.5f, (float)n * 0.64f);
						float a = (p - vector).magnitude - (float)n * 0.29f;
						float b = Polygon(p, new Vector2[3]
						{
							new Vector2((float)n * 0.24f, (float)n * 0.56f),
							new Vector2((float)n * 0.5f, (float)n * 0.04f),
							new Vector2((float)n * 0.76f, (float)n * 0.56f)
						});
						float b2 = (float)n * 0.11f - (p - vector).magnitude;
						return Mathf.Max(Mathf.Min(a, b), b2);
					});
				}
				return _pin;
			}
		}

		private static Vector2 C(int n)
		{
			return new Vector2((float)n * 0.5f, (float)n * 0.5f);
		}

		private static Sprite PaintAlpha(string name, int n, Func<Vector2, int, float> alpha)
		{
			Texture2D texture2D = new Texture2D(n, n, TextureFormat.RGBA32, mipChain: false)
			{
				name = name,
				wrapMode = TextureWrapMode.Clamp,
				filterMode = FilterMode.Bilinear,
				hideFlags = HideFlags.DontSave
			};
			Color32[] array = new Color32[n * n];
			for (int i = 0; i < n; i++)
			{
				for (int j = 0; j < n; j++)
				{
					array[i * n + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(Mathf.Clamp01(alpha(new Vector2((float)j + 0.5f, (float)i + 0.5f), n)) * 255f));
				}
			}
			texture2D.SetPixels32(array);
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			Sprite sprite = Sprite.Create(texture2D, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
			sprite.hideFlags = HideFlags.DontSave;
			return sprite;
		}

		private static Sprite Paint(string name, int n, Func<Vector2, int, float> sdf)
		{
			Texture2D texture2D = new Texture2D(n, n, TextureFormat.RGBA32, mipChain: false)
			{
				name = name,
				wrapMode = TextureWrapMode.Clamp,
				filterMode = FilterMode.Bilinear,
				hideFlags = HideFlags.DontSave
			};
			Color32[] array = new Color32[n * n];
			for (int i = 0; i < n; i++)
			{
				for (int j = 0; j < n; j++)
				{
					float num = Mathf.Clamp01(0.5f - sdf(new Vector2((float)j + 0.5f, (float)i + 0.5f), n));
					array[i * n + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(num * 255f));
				}
			}
			texture2D.SetPixels32(array);
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			Sprite sprite = Sprite.Create(texture2D, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
			sprite.hideFlags = HideFlags.DontSave;
			return sprite;
		}

		private static float Polygon(Vector2 p, Vector2[] v)
		{
			float num = Vector2.Dot(p - v[0], p - v[0]);
			float num2 = 1f;
			int i = 0;
			int num3 = v.Length - 1;
			for (; i < v.Length; i++)
			{
				Vector2 vector = v[num3] - v[i];
				Vector2 vector2 = p - v[i];
				Vector2 vector3 = vector2 - vector * Mathf.Clamp01(Vector2.Dot(vector2, vector) / Vector2.Dot(vector, vector));
				num = Mathf.Min(num, Vector2.Dot(vector3, vector3));
				bool flag = p.y >= v[i].y;
				bool flag2 = p.y < v[num3].y;
				bool flag3 = vector.x * vector2.y > vector.y * vector2.x;
				if ((flag && flag2 && flag3) || (!flag && !flag2 && !flag3))
				{
					num2 = 0f - num2;
				}
				num3 = i;
			}
			return num2 * Mathf.Sqrt(num);
		}
	}

	[Header("Layout (pixels at 1920x1080)")]
	public float diameter = 250f;

	[Tooltip("Distance from the top-right corner of the screen.")]
	public Vector2 margin = new Vector2(28f, 28f);

	public int canvasSortingOrder = 48;

	[Header("View")]
	[Tooltip("Metres from the centre of the minimap to its rim.")]
	public float viewRadius = 120f;

	[Tooltip("On: the map turns so the way you face is always up. Off: north is always up.")]
	public bool rotateWithPlayer = true;

	[Tooltip("- and = keys zoom out / in.")]
	public bool zoomKeys = true;

	public float minViewRadius = 40f;

	public float maxViewRadius = 450f;

	[Header("Map scan")]
	[Tooltip("On: map the generated city (core + one ring of outskirts), or the area around the player in other scenes.")]
	public bool autoBounds = true;

	[Tooltip("Used when Auto Bounds is off: centre (world X, Z) and size of the mapped area, in metres.")]
	public Vector2 boundsCenter;

	public Vector2 boundsSize = new Vector2(1200f, 1200f);

	[Range(0.5f, 4f)]
	[Tooltip("Map resolution. Smaller = sharper map, slower scan, more memory.")]
	public float metersPerPixel = 1.25f;

	[Tooltip("Layers the scan sees (buildings, ground).")]
	public LayerMask layers = -5;

	public static bool HiddenBySettings;

	private static readonly Color Void = new Color(0.02f, 0.027f, 0.04f, 1f);

	private readonly MinimapBaker _baker = new MinimapBaker();

	private Coroutine _bakeRoutine;

	private CyberpunkCityGenerator _city;

	private CityPlayerController _pc;

	private Canvas _canvas;

	private RectTransform _root;

	private RectTransform _maskRt;

	private RectTransform _rotator;

	private RectTransform _markerLayer;

	private RectTransform _north;

	private RectTransform _cone;

	private RectTransform _arrow;

	private RawImage _mapImage;

	private Text _status;

	private Text _heading;

	private Text _zoomLabel;

	private float _zoomShowT;

	private readonly Dictionary<MinimapMarker, MarkerView> _views = new Dictionary<MinimapMarker, MarkerView>();

	private readonly List<MinimapMarker> _stale = new List<MinimapMarker>();

	private static readonly string[] Points = new string[8] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

	public static Minimap Active { get; private set; }

	public MinimapBaker Map => _baker;

	private static Color Accent => HUDTheme.Accent;

	private float Radius => diameter * 0.5f - 5f;

	public static Sprite PlayerArrowSprite => Sprites.Arrow;

	public static Sprite CircleSprite => Sprites.Circle;

	public static Sprite ConeSprite => Sprites.Cone;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Active = null;
	}

	private void Awake()
	{
		_pc = GetComponent<CityPlayerController>();
	}

	private void Start()
	{
		Build();
		_city = UnityEngine.Object.FindAnyObjectByType<CyberpunkCityGenerator>();
		if (_city != null)
		{
			_city.Generated += OnCityGenerated;
		}
		Rebake();
		if (_city != null)
		{
			SatelliteMap.EnsureFor(_city);
		}
	}

	private void OnEnable()
	{
		Active = this;
		if (_canvas != null)
		{
			_canvas.gameObject.SetActive(value: true);
		}
		if (_canvas != null && !_baker.Done && _bakeRoutine == null)
		{
			Rebake();
		}
	}

	private void OnDisable()
	{
		if (Active == this)
		{
			Active = null;
		}
		if (_canvas != null)
		{
			_canvas.gameObject.SetActive(value: false);
		}
		_bakeRoutine = null;
	}

	private void OnDestroy()
	{
		if (_city != null)
		{
			_city.Generated -= OnCityGenerated;
		}
		_baker.Release();
		if (_canvas != null)
		{
			UnityEngine.Object.Destroy(_canvas.gameObject);
		}
	}

	private void OnCityGenerated(CyberpunkCityGenerator _)
	{
		if (base.isActiveAndEnabled)
		{
			Rebake();
		}
	}

	public void Rebake()
	{
		if (base.isActiveAndEnabled)
		{
			if (_bakeRoutine != null)
			{
				StopCoroutine(_bakeRoutine);
			}
			_bakeRoutine = StartCoroutine(BakeRoutine());
		}
	}

	private IEnumerator BakeRoutine()
	{
		if (_mapImage != null)
		{
			_mapImage.enabled = false;
		}
		yield return null;
		yield return _baker.Bake(MapArea(), metersPerPixel, layers, MinimapBaker.DefaultPalette);
		if (_mapImage != null)
		{
			_mapImage.texture = _baker.Texture;
			_mapImage.enabled = true;
		}
		_bakeRoutine = null;
	}

	private Rect MapArea()
	{
		if (!autoBounds)
		{
			return new Rect(boundsCenter - boundsSize * 0.5f, boundsSize);
		}
		if (_city != null)
		{
			Rect playableBounds = _city.PlayableBounds;
			Vector3 position = _city.transform.position;
			return new Rect(playableBounds.xMin - 6f + position.x, playableBounds.yMin - 6f + position.z, playableBounds.width + 12f, playableBounds.height + 12f);
		}
		Vector3 position2 = base.transform.position;
		return new Rect(new Vector2(position2.x, position2.z) - boundsSize * 0.5f, boundsSize);
	}

	private void Build()
	{
		GameObject gameObject = new GameObject("Minimap HUD", typeof(RectTransform))
		{
			layer = 5
		};
		_canvas = gameObject.AddComponent<Canvas>();
		_canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		_canvas.sortingOrder = canvasSortingOrder;
		_canvas.enabled = !HiddenBySettings;
		CanvasScaler canvasScaler = gameObject.AddComponent<CanvasScaler>();
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
		canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
		canvasScaler.matchWidthOrHeight = 0.5f;
		UIAccess.MarkHud(canvasScaler);
		RectTransform parent = (RectTransform)gameObject.transform;
		_root = HUDTheme.Rect("Minimap", parent).Place(Vector2.one, Vector2.one, -margin, new Vector2(diameter, diameter));
		Vector2 vector = new Vector2(0.5f, 0.5f);
		HUDTheme.Img("Glow", _root, HUDTheme.Glow, Accent.WithAlpha(0.12f)).rectTransform.Place(vector, vector, Vector2.zero, Vector2.one * diameter * 1.3f);
		HUDTheme.Img("Backplate", _root, Sprites.Circle, HUDTheme.PanelBg).rectTransform.Fill();
		Image image = HUDTheme.Img("Mask", _root, Sprites.Circle, Void);
		_maskRt = image.rectTransform.Fill(4f);
		image.gameObject.AddComponent<Mask>().showMaskGraphic = true;
		_rotator = HUDTheme.Rect("Map Rotator", _maskRt).Place(vector, vector, Vector2.zero, Vector2.zero);
		_mapImage = HUDTheme.Rect("Map", _rotator).gameObject.AddComponent<RawImage>();
		_mapImage.raycastTarget = false;
		_mapImage.enabled = false;
		_mapImage.rectTransform.Place(vector, Vector2.zero, Vector2.zero, Vector2.one);
		HUDTheme.Img("Range Ring", _maskRt, Sprites.ThinRing, Color.white.WithAlpha(0.07f)).rectTransform.Place(vector, vector, Vector2.zero, Vector2.one * Radius);
		HUDTheme.Img("Cross H", _maskRt, null, Color.white.WithAlpha(0.04f)).rectTransform.Place(vector, vector, Vector2.zero, new Vector2(Radius * 2f, 1f));
		HUDTheme.Img("Cross V", _maskRt, null, Color.white.WithAlpha(0.04f)).rectTransform.Place(vector, vector, Vector2.zero, new Vector2(1f, Radius * 2f));
		_cone = HUDTheme.Img("View Cone", _maskRt, Sprites.Cone, Accent.WithAlpha(0.22f)).rectTransform.Place(vector, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(Radius * 1.15f, Radius * 0.8f));
		_markerLayer = HUDTheme.Rect("Markers", _maskRt).Place(vector, vector, Vector2.zero, Vector2.zero);
		_arrow = HUDTheme.Rect("Player", _maskRt).Place(vector, vector, Vector2.zero, new Vector2(24f, 24f));
		HUDTheme.Img("Outline", _arrow, Sprites.Arrow, new Color(0f, 0f, 0f, 0.85f)).rectTransform.Fill(-3f);
		HUDTheme.Img("Fill", _arrow, Sprites.Arrow, Color.white).rectTransform.Fill();
		_status = HUDTheme.Label("Status", _maskRt, "", 13, Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
		_status.rectTransform.Place(vector, vector, new Vector2(0f, -34f), new Vector2(diameter, 20f));
		HUDTheme.AddShadow(_status);
		HUDTheme.Img("Rim", _root, Sprites.Ring, Accent.WithAlpha(0.75f)).rectTransform.Fill();
		_north = HUDTheme.Rect("North", _root).Place(vector, vector, Vector2.zero, new Vector2(24f, 24f));
		HUDTheme.Img("Disc", _north, Sprites.Circle, HUDTheme.PanelBg).rectTransform.Fill();
		HUDTheme.Img("Edge", _north, Sprites.ThinRing, Accent.WithAlpha(0.9f)).rectTransform.Fill();
		HUDTheme.Label("N", _north, "N", 13, Accent, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform.Fill();
		_heading = HUDTheme.Label("Heading", _root, "", 14, HUDTheme.TextMain, TextAnchor.UpperCenter, FontStyle.Bold);
		_heading.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(diameter, 20f));
		HUDTheme.AddShadow(_heading);
		_zoomLabel = HUDTheme.Label("Zoom", _root, "", 12, HUDTheme.TextDim, TextAnchor.UpperCenter, FontStyle.Bold);
		_zoomLabel.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(diameter, 18f));
		HUDTheme.AddShadow(_zoomLabel);
	}

	private void LateUpdate()
	{
		if (!(_canvas == null))
		{
			_canvas.enabled = !CityPlayerController.UIWantsKeyboard && !HiddenBySettings;
			float unscaledDeltaTime = Time.unscaledDeltaTime;
			HandleZoom(unscaledDeltaTime);
			Camera camera = ((_pc != null && _pc.playerCamera != null) ? _pc.playerCamera : Camera.main);
			float num = ((camera != null) ? camera.transform.eulerAngles.y : base.transform.eulerAngles.y);
			float num2 = (rotateWithPlayer ? num : 0f);
			Vector3 position = base.transform.position;
			Vector2 vector = new Vector2(position.x, position.z);
			float radius = Radius;
			float num3 = radius / Mathf.Max(1f, viewRadius);
			if (_baker.Done && _mapImage.enabled)
			{
				Rect worldRect = _baker.WorldRect;
				RectTransform rectTransform = _mapImage.rectTransform;
				rectTransform.sizeDelta = worldRect.size * num3;
				rectTransform.anchoredPosition = -(vector - worldRect.min) * num3;
			}
			_rotator.localRotation = Quaternion.Euler(0f, 0f, num2);
			_status.text = (_baker.Done ? "" : ("SCANNING CITY  " + Mathf.RoundToInt(_baker.Progress * 100f) + "%"));
			Quaternion localRotation = Quaternion.Euler(0f, 0f, rotateWithPlayer ? 0f : (0f - num));
			_arrow.localRotation = localRotation;
			_cone.localRotation = localRotation;
			_north.anchoredPosition = Rotate(Vector2.up, num2) * (diameter * 0.5f - 2f);
			float num4 = (num % 360f + 360f) % 360f;
			_heading.text = Compass(num4) + "  " + Mathf.RoundToInt(num4).ToString("000") + "°";
			_zoomShowT -= unscaledDeltaTime;
			Color color = _zoomLabel.color;
			color.a = Mathf.Clamp01(_zoomShowT / 0.4f);
			_zoomLabel.color = color;
			UpdateMarkers(vector, num2, num, radius, num3);
		}
	}

	private void HandleZoom(float dt)
	{
		if (zoomKeys && !CityPlayerController.UIWantsKeyboard && Keyboard.current != null)
		{
			float num = 0f;
			if (Keybinds.Held(GameAction.MapZoomOut))
			{
				num += 1f;
			}
			if (Keybinds.Held(GameAction.MapZoomIn))
			{
				num -= 1f;
			}
			if (num != 0f)
			{
				viewRadius = Mathf.Clamp(viewRadius * Mathf.Pow(2.2f, num * dt), minViewRadius, Mathf.Max(minViewRadius, maxViewRadius));
				_zoomLabel.text = "RANGE  " + Mathf.RoundToInt(viewRadius) + " M";
				_zoomShowT = 1.6f;
			}
		}
	}

	private void UpdateMarkers(Vector2 me, float mapAngle, float yaw, float R, float ppm)
	{
		IReadOnlyList<MinimapMarker> all = MinimapMarker.All;
		bool flag = false;
		for (int i = 0; i < all.Count; i++)
		{
			MinimapMarker minimapMarker = all[i];
			if (minimapMarker == null || minimapMarker.mapOnly)
			{
				continue;
			}
			if (!_views.TryGetValue(minimapMarker, out var value))
			{
				value = NewView();
				_views.Add(minimapMarker, value);
				flag = true;
			}
			Vector3 position = minimapMarker.transform.position;
			Vector2 vector = new Vector2(position.x, position.z) - me;
			float magnitude = vector.magnitude;
			bool flag2 = minimapMarker.maxDistance <= 0f || magnitude <= minimapMarker.maxDistance;
			Vector2 anchoredPosition = Rotate(vector * ppm, mapAngle);
			float num = R - minimapMarker.size * 0.5f - 2f;
			bool flag3 = false;
			if (flag2 && anchoredPosition.magnitude > num)
			{
				if (minimapMarker.clampToEdge)
				{
					anchoredPosition = anchoredPosition.normalized * num;
					flag3 = true;
				}
				else if (anchoredPosition.magnitude > R + minimapMarker.size)
				{
					flag2 = false;
				}
			}
			if (value.rt.gameObject.activeSelf != flag2)
			{
				value.rt.gameObject.SetActive(flag2);
			}
			if (flag2)
			{
				Style(value, minimapMarker);
				value.rt.anchoredPosition = anchoredPosition;
				float num2 = (flag3 ? (minimapMarker.size * 0.8f) : minimapMarker.size);
				value.rt.sizeDelta = new Vector2(num2, num2);
				value.rt.localRotation = (minimapMarker.rotateWithObject ? Quaternion.Euler(0f, 0f, mapAngle - minimapMarker.transform.eulerAngles.y) : Quaternion.identity);
				Color color = minimapMarker.color;
				if (flag3)
				{
					color.a *= 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f));
				}
				value.icon.color = color;
			}
		}
		_stale.Clear();
		foreach (KeyValuePair<MinimapMarker, MarkerView> view in _views)
		{
			if (view.Key == null || !view.Key.isActiveAndEnabled || view.Key.mapOnly)
			{
				_stale.Add(view.Key);
			}
		}
		foreach (MinimapMarker item in _stale)
		{
			if (_views[item].rt != null)
			{
				UnityEngine.Object.Destroy(_views[item].rt.gameObject);
			}
			_views.Remove(item);
		}
		if (!flag)
		{
			return;
		}
		List<KeyValuePair<MinimapMarker, MarkerView>> list = new List<KeyValuePair<MinimapMarker, MarkerView>>(_views);
		list.Sort((KeyValuePair<MinimapMarker, MarkerView> a, KeyValuePair<MinimapMarker, MarkerView> b) => a.Key.priority.CompareTo(b.Key.priority));
		foreach (KeyValuePair<MinimapMarker, MarkerView> item2 in list)
		{
			item2.Value.rt.SetAsLastSibling();
		}
	}

	private MarkerView NewView()
	{
		RectTransform rectTransform = HUDTheme.Rect("Marker", _markerLayer);
		rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(20f, 20f));
		HUDTheme.Img("Shadow", rectTransform, Sprites.Circle, new Color(0f, 0f, 0f, 0.45f)).rectTransform.Fill(-3f);
		Image image = HUDTheme.Img("Icon", rectTransform, Sprites.Circle, Color.white);
		image.rectTransform.Fill();
		Text text = HUDTheme.Label("Glyph", rectTransform, "", 12, new Color(0.04f, 0.05f, 0.08f), TextAnchor.MiddleCenter, FontStyle.Bold);
		text.rectTransform.Fill();
		return new MarkerView
		{
			rt = rectTransform,
			icon = image,
			glyph = text,
			shape = (MinimapIcon)(-1)
		};
	}

	private static void Style(MarkerView v, MinimapMarker m)
	{
		if (v.shape != m.icon)
		{
			v.shape = m.icon;
			v.icon.sprite = IconSprite(m.icon);
			v.color = default(Color);
		}
		if (v.text != m.glyph)
		{
			v.text = m.glyph;
			v.glyph.text = m.glyph;
		}
		if (v.size != m.size)
		{
			v.size = m.size;
			v.glyph.fontSize = Mathf.Max(8, Mathf.RoundToInt(m.size * 0.62f));
		}
		if (v.color != m.color)
		{
			v.color = m.color;
			v.glyph.color = ((m.icon == MinimapIcon.Ring) ? m.color : new Color(0.04f, 0.05f, 0.08f));
		}
	}

	public static Sprite IconSprite(MinimapIcon icon)
	{
		return icon switch
		{
			MinimapIcon.Diamond => Sprites.Diamond, 
			MinimapIcon.Square => Sprites.Square, 
			MinimapIcon.Ring => Sprites.Ring, 
			MinimapIcon.Arrow => Sprites.Arrow, 
			MinimapIcon.Car => Sprites.Car, 
			MinimapIcon.Pin => Sprites.Pin, 
			_ => Sprites.Circle, 
		};
	}

	public static bool HollowIcon(MinimapIcon icon)
	{
		return icon == MinimapIcon.Ring;
	}

	private static Vector2 Rotate(Vector2 v, float degrees)
	{
		float f = degrees * (MathF.PI / 180f);
		float num = Mathf.Cos(f);
		float num2 = Mathf.Sin(f);
		return new Vector2(v.x * num - v.y * num2, v.x * num2 + v.y * num);
	}

	private static string Compass(float deg)
	{
		return Points[Mathf.RoundToInt(deg / 45f) % 8];
	}
}
