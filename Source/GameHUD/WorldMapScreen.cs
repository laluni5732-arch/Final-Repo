using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using Districts;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameHUD;

public class WorldMapScreen : OverlayWindow
{
	private sealed class View
	{
		public RectTransform rt;

		public Image icon;

		public Text glyph;

		public MinimapIcon shape = (MinimapIcon)(-1);

		public string text;
	}

	private sealed class LegendRow
	{
		public MapCategory cat;

		public RectTransform rt;

		public Image icon;

		public Image eye;

		public Text name;

		public Text count;

		public Text eyeLabel;

		public int cycle;
	}

	private const float SideW = 370f;

	private const float Margin = 36f;

	private const float TopY = 104f;

	private const float BottomY = 64f;

	private static float _savedZoom = 1.4f;

	private static readonly HashSet<MapCategory> Hidden = new HashSet<MapCategory>();

	private static bool _streetView;

	private Text _viewLabel;

	private int _shown = -1;

	private readonly List<(Image img, Color color, bool locked)> _zoneTints = new List<(Image, Color, bool)>();

	private RectTransform _viewport;

	private RectTransform _content;

	private RectTransform _markerLayer;

	private RectTransform _player;

	private RectTransform _cone;

	private RectTransform _tooltip;

	private RectTransform _focusRing;

	private RectTransform _scaleBar;

	private RawImage _map;

	private Text _status;

	private Text _tooltipText;

	private Text _coords;

	private Text _waypointText;

	private Text _scaleLabel;

	private Button _clearWaypoint;

	private Vector2 _center;

	private float _zoom = 1.4f;

	private Rect _world;

	private bool _hasWorld;

	private bool _dragging;

	private Vector2 _dragFrom;

	private Vector2 _dragCenter;

	private Vector2 _pressAt;

	private float _lastClick = -10f;

	private float _focusT;

	private Vector3 _focusAt;

	private readonly Dictionary<MinimapMarker, View> _views = new Dictionary<MinimapMarker, View>();

	private readonly List<MinimapMarker> _stale = new List<MinimapMarker>();

	private readonly List<View> _friends = new List<View>();

	private readonly List<LegendRow> _legend = new List<LegendRow>();

	private static readonly (MapCategory cat, string name, MinimapIcon icon, Color color)[] Categories = new(MapCategory, string, MinimapIcon, Color)[16]
	{
		(MapCategory.Home, "HOME", MinimapIcon.Square, new Color(0.37f, 0.83f, 1f)),
		(MapCategory.Hsc, "HSC HEADQUARTERS", MinimapIcon.Diamond, new Color(0.25f, 0.85f, 1f)),
		(MapCategory.Shop, "SHOPS", MinimapIcon.Dot, new Color(1f, 0.74f, 0.22f)),
		(MapCategory.Dealership, "CAR DEALERSHIPS", MinimapIcon.Car, new Color(1f, 0.82f, 0.3f)),
		(MapCategory.Garage, "PUBLIC GARAGES", MinimapIcon.Square, new Color(0.3f, 0.55f, 1f)),
		(MapCategory.Mechanic, "MECHANIC SHOPS", MinimapIcon.Square, new Color(1f, 0.55f, 0.2f)),
		(MapCategory.MyCars, "YOUR CARS", MinimapIcon.Car, new Color(0.4f, 1f, 0.75f)),
		(MapCategory.Bounty, "TRACKED BOUNTY", MinimapIcon.Diamond, new Color(1f, 0.25f, 0.3f)),
		(MapCategory.Police, "POLICE STATIONS", MinimapIcon.Square, new Color(0.35f, 0.6f, 1f)),
		(MapCategory.Hospital, "HOSPITALS", MinimapIcon.Square, new Color(1f, 0.3f, 0.35f)),
		(MapCategory.Hotel, "HOTELS", MinimapIcon.Square, new Color(1f, 0.72f, 0.35f)),
		(MapCategory.Casino, "CASINO", MinimapIcon.Diamond, new Color(1f, 0.8f, 0.3f)),
		(MapCategory.Property, "HOUSES FOR SALE", MinimapIcon.Square, new Color(0.6f, 1f, 0.6f)),
		(MapCategory.Quest, "SIDE QUESTS", MinimapIcon.Diamond, new Color(1f, 0.78f, 0.25f)),
		(MapCategory.Taxi, "TAXI STANDS", MinimapIcon.Square, new Color(1f, 0.86f, 0.2f)),
		(MapCategory.Waypoint, "WAYPOINT", MinimapIcon.Pin, MapWaypoint.Tint)
	};

	private const float MaxZoom = 5f;

	private RectTransform _zoneLayer;

	private readonly List<(Rect world, RectTransform rt)> _zoneRects = new List<(Rect, RectTransform)>();

	private readonly List<(Vector3 world, RectTransform rt)> _zoneLabels = new List<(Vector3, RectTransform)>();

	protected override bool PauseWorld => true;

	protected override GameAction? ToggleKey => GameAction.WorldMap;

	protected override int SortingOrder => 64;

	private static Color Accent => HUDTheme.Accent;

	private static Color FriendColor => GameColors.Ally;

	private float MinZoom
	{
		get
		{
			Vector2 size = _viewport.rect.size;
			if (_world.width < 1f || _world.height < 1f)
			{
				return 0.2f;
			}
			return Mathf.Min(size.x / _world.width, size.y / _world.height) * 0.92f;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetMapStatics()
	{
		_savedZoom = 1.4f;
		Hidden.Clear();
		_streetView = false;
	}

	protected override void Build(RectTransform screen)
	{
		DeviceUI.Img(screen, new Color(0.008f, 0.012f, 0.022f, 0.985f), null, "Dim", raycast: true).rectTransform.FillParent();
		Text text = DeviceUI.Text(screen, "CITY MAP", DeviceFonts.Heavy, 34, HUDTheme.TextMain, TextAnchor.UpperLeft);
		text.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -28f), new Vector2(600f, 44f));
		DeviceUI.AddGlow(text, Accent, 0.45f);
		DeviceUI.Text(screen, DeviceUI.Track("DISTRICTS  //  POLICE  //  HOSPITALS  //  HOTELS  //  SHOPS  //  GARAGES  //  YOUR CARS"), DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperLeft).rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(38f, -72f), new Vector2(900f, 20f));
		RectTransform rectTransform = HUDTheme.Img("Map Frame", screen, HUDTheme.Panel, new Color(0.02f, 0.027f, 0.04f, 1f)).rectTransform;
		rectTransform.anchorMin = Vector2.zero;
		rectTransform.anchorMax = Vector2.one;
		rectTransform.offsetMin = new Vector2(36f, 64f);
		rectTransform.offsetMax = new Vector2(-442f, -104f);
		_viewport = HUDTheme.Rect("Viewport", rectTransform).Fill(3f);
		_viewport.gameObject.AddComponent<RectMask2D>();
		_content = HUDTheme.Rect("Content", _viewport).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
		_map = HUDTheme.Rect("Map", _content).gameObject.AddComponent<RawImage>();
		_map.raycastTarget = false;
		_map.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one);
		_zoneLayer = HUDTheme.Rect("Districts", _content).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
		BuildZones();
		_markerLayer = HUDTheme.Rect("Markers", _content).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
		_focusRing = HUDTheme.Img("Focus", _content, Minimap.CircleSprite, Color.white.WithAlpha(0f)).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 60f));
		_cone = HUDTheme.Img("View Cone", _content, Minimap.ConeSprite, Accent.WithAlpha(0.28f)).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(80f, 60f));
		_player = HUDTheme.Rect("Player", _content).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f));
		HUDTheme.Img("Outline", _player, Minimap.PlayerArrowSprite, new Color(0f, 0f, 0f, 0.9f)).rectTransform.Fill(-3f);
		HUDTheme.Img("Fill", _player, Minimap.PlayerArrowSprite, Color.white).rectTransform.Fill();
		HUDTheme.Img("Frame", rectTransform, HUDTheme.Frame, Accent.WithAlpha(0.45f)).rectTransform.Fill();
		_status = DeviceUI.Text(_viewport, "", DeviceFonts.Display, 16, Accent, TextAnchor.MiddleCenter);
		_status.rectTransform.FillParent();
		Text text2 = DeviceUI.Text(rectTransform, "N\n▲", DeviceFonts.Display, 14, Accent, TextAnchor.UpperCenter);
		text2.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -12f), new Vector2(30f, 44f));
		DeviceUI.Shadow(text2, 1.5f);
		_scaleBar = HUDTheme.Img("Scale", rectTransform, null, HUDTheme.TextMain.WithAlpha(0.8f)).rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(18f, 20f), new Vector2(100f, 3f));
		_scaleLabel = DeviceUI.Text(rectTransform, "", DeviceFonts.Display, 11, HUDTheme.TextMain, TextAnchor.LowerLeft);
		_scaleLabel.rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(18f, 27f), new Vector2(200f, 18f));
		DeviceUI.Shadow(_scaleLabel, 1.5f);
		_tooltip = HUDTheme.Img("Tooltip", _viewport, HUDTheme.Panel, new Color(0.02f, 0.03f, 0.05f, 0.94f)).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), Vector2.zero, new Vector2(280f, 34f));
		HUDTheme.Img("Frame", _tooltip, HUDTheme.Frame, Accent.WithAlpha(0.6f)).rectTransform.Fill();
		_tooltipText = DeviceUI.Text(_tooltip, "", DeviceFonts.BodyBold, 17, HUDTheme.TextMain);
		_tooltipText.rectTransform.FillParent(12f, 0f, 10f);
		_tooltip.gameObject.SetActive(value: false);
		BuildSide(screen);
		string text3 = HUDTheme.Hex(Accent);
		DeviceUI.Text(screen, "<color=#" + text3 + ">SCROLL</color>  zoom     <color=#" + text3 + ">DRAG</color>  pan     <color=#" + text3 + ">RIGHT-CLICK</color>  set / clear waypoint     <color=#" + text3 + ">CLICK A LEGEND ROW</color>  find the next one     <color=#" + text3 + ">" + Keybinds.Name(GameAction.WorldMap) + "</color> / <color=#" + text3 + ">ESC</color>  close", DeviceFonts.Body, 17, HUDTheme.TextDim).rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(36f, 14f), new Vector2(1500f, 36f));
		Vector3 vector = PlayerWorld();
		_center = new Vector2(vector.x, vector.z);
		_zoom = _savedZoom;
	}

	private void BuildSide(RectTransform screen)
	{
		RectTransform rectTransform = HUDTheme.Img("Side", screen, HUDTheme.Panel, HUDTheme.PanelBg).rectTransform;
		rectTransform.anchorMin = new Vector2(1f, 0f);
		rectTransform.anchorMax = new Vector2(1f, 1f);
		rectTransform.pivot = new Vector2(1f, 0.5f);
		rectTransform.offsetMin = new Vector2(-406f, 64f);
		rectTransform.offsetMax = new Vector2(-36f, -104f);
		HUDTheme.Img("Frame", rectTransform, HUDTheme.Frame, Accent.WithAlpha(0.3f)).rectTransform.Fill();
		DeviceUI.Text(rectTransform, DeviceUI.Track("YOU ARE HERE"), DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperLeft).rectTransform.TopStrip(18f, 18f, 20f, 20f);
		_coords = DeviceUI.Text(rectTransform, "", DeviceFonts.BodyBold, 19, HUDTheme.TextMain, TextAnchor.UpperLeft);
		_coords.rectTransform.TopStrip(38f, 26f, 20f, 20f);
		((RectTransform)DeviceUI.Button(rectTransform, DeviceUI.Track("CENTER ON ME"), ButtonLook.Outline(Accent, HUDTheme.PanelBg), CenterOnPlayer, DeviceFonts.Display, 11).transform).TopStrip(72f, 34f, 20f, 189f);
		Button button = DeviceUI.Button(rectTransform, "", ButtonLook.Outline(Accent, HUDTheme.PanelBg), delegate
		{
			_streetView = !_streetView;
		}, DeviceFonts.Display, 11);
		((RectTransform)button.transform).TopStrip(72f, 34f, 189f, 20f);
		_viewLabel = button.GetComponentInChildren<Text>();
		DeviceUI.Text(rectTransform, DeviceUI.Track("LEGEND"), DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperLeft).rectTransform.TopStrip(128f, 18f, 20f, 20f);
		float num = 152f;
		(MapCategory, string, MinimapIcon, Color)[] categories = Categories;
		for (int num2 = 0; num2 < categories.Length; num2++)
		{
			(MapCategory, string, MinimapIcon, Color) tuple = categories[num2];
			MapCategory item = tuple.Item1;
			string item2 = tuple.Item2;
			MinimapIcon item3 = tuple.Item3;
			Color item4 = tuple.Item4;
			Color color = item switch
			{
				MapCategory.Waypoint => GameColors.Waypoint, 
				MapCategory.Bounty => GameColors.Enemy, 
				_ => item4, 
			};
			LegendRow legendRow = new LegendRow
			{
				cat = item
			};
			legendRow.rt = DeviceUI.Rect(rectTransform, "Legend " + item).TopStrip(num, 36f, 14f, 14f);
			Image image = DeviceUI.Img(legendRow.rt, new Color(1f, 1f, 1f, 0f), null, "Bg");
			image.rectTransform.FillParent();
			legendRow.icon = HUDTheme.Img("Icon", legendRow.rt, Minimap.IconSprite(item3), color);
			legendRow.icon.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(22f, 0f), new Vector2(24f, 24f));
			legendRow.name = DeviceUI.Text(legendRow.rt, item2, DeviceFonts.BodyBold, 18, HUDTheme.TextMain);
			legendRow.name.rectTransform.FillParent(46f, 0f, 120f);
			legendRow.count = DeviceUI.Text(legendRow.rt, "", DeviceFonts.Display, 13, HUDTheme.TextDim, TextAnchor.MiddleRight);
			legendRow.count.rectTransform.FillParent(0f, 0f, 76f);
			LegendRow c = legendRow;
			DeviceUI.Clickable(legendRow.rt, delegate
			{
				FocusNext(c);
			}, image, new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0.06f));
			RectTransform rectTransform2 = DeviceUI.Rect(legendRow.rt, "Toggle").Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-6f, 0f), new Vector2(58f, 26f));
			legendRow.eye = DeviceUI.Img(rectTransform2, Accent.WithAlpha(0.15f), DeviceUI.Chamfer, "Bg");
			legendRow.eye.rectTransform.FillParent();
			legendRow.eyeLabel = DeviceUI.Text(rectTransform2, "ON", DeviceFonts.Display, 11, Accent, TextAnchor.MiddleCenter);
			legendRow.eyeLabel.rectTransform.FillParent();
			DeviceUI.Clickable(rectTransform2, delegate
			{
				ToggleCategory(c);
			});
			_legend.Add(legendRow);
			num += 38f;
		}
		DeviceUI.Text(rectTransform, DeviceUI.Track("WAYPOINT"), DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperLeft).rectTransform.TopStrip(num + 18f, 18f, 20f, 20f);
		_waypointText = DeviceUI.Text(rectTransform, "", DeviceFonts.Body, 18, HUDTheme.TextMain, TextAnchor.UpperLeft, wrap: true);
		_waypointText.rectTransform.TopStrip(num + 40f, 50f, 20f, 20f);
		_clearWaypoint = DeviceUI.Button(rectTransform, DeviceUI.Track("CLEAR WAYPOINT"), ButtonLook.Outline(MapWaypoint.Tint, HUDTheme.PanelBg), MapWaypoint.Clear, DeviceFonts.Display, 11);
		((RectTransform)_clearWaypoint.transform).TopStrip(num + 96f, 34f, 20f, 20f);
		RefreshLegendToggles();
	}

	protected override void Update()
	{
		base.Update();
		if (!base.Closing)
		{
			float unscaledDeltaTime = Time.unscaledDeltaTime;
			UpdateWorld();
			HandleInput(unscaledDeltaTime);
			ClampView();
			Layout();
			UpdateMarkers();
			UpdateSide();
			_focusT = Mathf.MoveTowards(_focusT, 0f, unscaledDeltaTime * 0.7f);
		}
	}

	private void UpdateWorld()
	{
		Minimap active = Minimap.Active;
		MinimapBaker minimapBaker = ((active != null) ? active.Map : null);
		bool num = !_streetView && SatelliteMap.Ready;
		if (_viewLabel != null)
		{
			_viewLabel.text = DeviceUI.Track(_streetView ? "SATELLITE VIEW" : (SatelliteMap.Busy ? ("SATELLITE " + Mathf.RoundToInt(SatelliteMap.Progress * 100f) + "%") : (SatelliteMap.Ready ? "STREET PLAN" : "SATELLITE N/A")));
		}
		if (num)
		{
			if (_map.texture != SatelliteMap.Texture)
			{
				_map.texture = SatelliteMap.Texture;
			}
			_world = SatelliteMap.WorldRect;
			_hasWorld = true;
			_map.enabled = true;
			_status.text = "";
			ShowZoneTints(satellite: true);
		}
		else if (minimapBaker != null && minimapBaker.Done && minimapBaker.Texture != null)
		{
			ShowZoneTints(satellite: false);
			if (_map.texture != minimapBaker.Texture)
			{
				_map.texture = minimapBaker.Texture;
			}
			_world = minimapBaker.WorldRect;
			_hasWorld = true;
			_map.enabled = true;
			_status.text = "";
		}
		else
		{
			_map.enabled = false;
			_status.text = ((minimapBaker != null) ? ("SCANNING CITY  " + Mathf.RoundToInt(minimapBaker.Progress * 100f) + "%") : "NO MAP DATA");
			if (!_hasWorld)
			{
				Vector3 vector = PlayerWorld();
				_world = new Rect(vector.x - 800f, vector.z - 800f, 1600f, 1600f);
			}
		}
	}

	private void HandleInput(float dt)
	{
		Mouse current = Mouse.current;
		Keyboard current2 = Keyboard.current;
		if (current != null)
		{
			Vector2 vector = current.position.ReadValue();
			bool flag = RectTransformUtility.RectangleContainsScreenPoint(_viewport, vector, null);
			HUDTheme.ScreenToLocal(_viewport, vector, out var local);
			local -= _viewport.rect.center;
			float y = current.scroll.ReadValue().y;
			if (flag && Mathf.Abs(y) > 0.01f)
			{
				ZoomAt(local, Mathf.Pow(1.18f, Mathf.Sign(y)));
			}
			if (current.leftButton.wasPressedThisFrame && flag)
			{
				_dragging = true;
				_dragFrom = local;
				_pressAt = local;
				_dragCenter = _center;
			}
			if (_dragging && current.leftButton.isPressed)
			{
				_center = _dragCenter - (local - _dragFrom) / _zoom;
			}
			if (_dragging && current.leftButton.wasReleasedThisFrame)
			{
				_dragging = false;
				if ((local - _pressAt).sqrMagnitude < 25f)
				{
					if (Time.unscaledTime - _lastClick < 0.32f)
					{
						WaypointAt(local);
						_lastClick = -10f;
					}
					else
					{
						_lastClick = Time.unscaledTime;
					}
				}
			}
			if (flag && current.rightButton.wasPressedThisFrame)
			{
				WaypointAt(local);
			}
			Hover(flag, local);
		}
		if (current2 != null)
		{
			Vector2 zero = Vector2.zero;
			if (current2.wKey.isPressed || current2.upArrowKey.isPressed)
			{
				zero.y += 1f;
			}
			if (current2.sKey.isPressed || current2.downArrowKey.isPressed)
			{
				zero.y -= 1f;
			}
			if (current2.aKey.isPressed || current2.leftArrowKey.isPressed)
			{
				zero.x -= 1f;
			}
			if (current2.dKey.isPressed || current2.rightArrowKey.isPressed)
			{
				zero.x += 1f;
			}
			if (zero != Vector2.zero)
			{
				_center += zero.normalized * (700f / _zoom) * dt;
			}
			float num = 0f;
			if (Keybinds.Held(GameAction.MapZoomIn, allowMouse: false))
			{
				num += 1f;
			}
			if (Keybinds.Held(GameAction.MapZoomOut, allowMouse: false))
			{
				num -= 1f;
			}
			if (num != 0f)
			{
				ZoomAt(Vector2.zero, Mathf.Pow(2.4f, num * dt));
			}
		}
	}

	private void ZoomAt(Vector2 local, float factor)
	{
		Vector2 vector = _center + local / _zoom;
		_zoom = Mathf.Clamp(_zoom * factor, MinZoom, 5f);
		_center = vector - local / _zoom;
		_savedZoom = _zoom;
	}

	private void ClampView()
	{
		_zoom = Mathf.Clamp(_zoom, MinZoom, 5f);
		Vector2 vector = _viewport.rect.size * 0.5f / _zoom;
		float num = _world.xMin + vector.x;
		float num2 = _world.xMax - vector.x;
		float num3 = _world.yMin + vector.y;
		float num4 = _world.yMax - vector.y;
		_center.x = ((num > num2) ? _world.center.x : Mathf.Clamp(_center.x, num, num2));
		_center.y = ((num3 > num4) ? _world.center.y : Mathf.Clamp(_center.y, num3, num4));
	}

	private Vector2 ToLocal(Vector3 world)
	{
		return (new Vector2(world.x, world.z) - _center) * _zoom;
	}

	private void BuildZones()
	{
		if (!CityZones.HasLayout)
		{
			return;
		}
		_ = CityZones.LocalLevel;
		foreach (var region in CityZones.Regions)
		{
			ZoneId item = region.zone;
			Rect item2 = region.rect;
			ZoneDefinition zoneDefinition = CityZones.Get(item);
			bool flag = CityZones.IsLocked(item);
			Image image = HUDTheme.Img("District " + item, _zoneLayer, null, zoneDefinition.color.WithAlpha(flag ? 0.2f : 0.09f));
			image.raycastTarget = false;
			_zoneTints.Add((image, zoneDefinition.color, flag));
			_zoneRects.Add((item2, image.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero)));
		}
		foreach (ZoneDefinition item3 in CityZones.All)
		{
			bool flag2 = false;
			foreach (var region2 in CityZones.Regions)
			{
				if (region2.zone == item3.id)
				{
					flag2 = true;
					break;
				}
			}
			if (flag2)
			{
				bool flag3 = CityZones.IsLocked(item3.id);
				RectTransform rectTransform = HUDTheme.Rect("Label " + item3.id, _zoneLayer).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420f, 90f));
				Text text = DeviceUI.Text(rectTransform, item3.UpperName, DeviceFonts.Heavy, 40, Color.Lerp(item3.color, Color.white, 0.35f).WithAlpha(0.9f), TextAnchor.UpperCenter);
				text.rectTransform.FillParent();
				DeviceUI.Shadow(text, 3f, 0.9f);
				string text2 = (item3.neutral ? "NEUTRAL  //  NO BOUNTIES" : (flag3 ? $"LOCKED  //  LEVEL {item3.requiredLevel} REQUIRED" : $"LEVEL {item3.requiredLevel}+  //  RECOMMENDED {item3.recommendedLevel}"));
				Text text3 = DeviceUI.Text(rectTransform, text2, DeviceFonts.Display, 14, flag3 ? HUDTheme.Hot : HUDTheme.TextMain.WithAlpha(0.85f), TextAnchor.LowerCenter);
				text3.rectTransform.FillParent(0f, 0f, 0f, 14f);
				DeviceUI.Shadow(text3, 2f, 0.9f);
				_zoneLabels.Add((CityZones.LabelPoint(item3.id), rectTransform));
			}
		}
	}

	private void ShowZoneTints(bool satellite)
	{
		int num = (satellite ? 1 : 0);
		if (_shown == num)
		{
			return;
		}
		_shown = num;
		foreach (var (image, c, flag) in _zoneTints)
		{
			if (image != null)
			{
				image.color = c.WithAlpha((!satellite) ? (flag ? 0.2f : 0.09f) : (flag ? 0.16f : 0.045f));
			}
		}
	}

	private void LayoutZones()
	{
		foreach (var zoneRect in _zoneRects)
		{
			Rect item = zoneRect.world;
			RectTransform item2 = zoneRect.rt;
			item2.anchoredPosition = ToLocal(new Vector3(item.center.x, 0f, item.center.y));
			item2.sizeDelta = item.size * _zoom;
		}
		float num = Mathf.Clamp(_zoom * 1.6f, 0.55f, 1.15f);
		foreach (var zoneLabel in _zoneLabels)
		{
			Vector3 item3 = zoneLabel.world;
			RectTransform item4 = zoneLabel.rt;
			item4.anchoredPosition = ToLocal(item3);
			item4.localScale = Vector3.one * num;
		}
	}

	private void Layout()
	{
		_content.anchoredPosition = _viewport.rect.center;
		LayoutZones();
		RectTransform rectTransform = _map.rectTransform;
		rectTransform.sizeDelta = _world.size * _zoom;
		rectTransform.anchoredPosition = (_world.center - _center) * _zoom;
		CityPlayerController active = CityPlayerController.Active;
		Camera camera = ((active != null && active.playerCamera != null) ? active.playerCamera : Camera.main);
		float num = ((camera != null) ? camera.transform.eulerAngles.y : 0f);
		Vector3 world = PlayerWorld();
		_player.anchoredPosition = ToLocal(world);
		_player.localRotation = Quaternion.Euler(0f, 0f, 0f - num);
		_player.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(Time.unscaledTime * 4f));
		_cone.anchoredPosition = _player.anchoredPosition;
		_cone.localRotation = _player.localRotation;
		_cone.sizeDelta = new Vector2(70f, 52f) * Mathf.Clamp(_zoom, 0.8f, 2f);
		if (_focusT > 0f)
		{
			_focusRing.anchoredPosition = ToLocal(_focusAt);
			float num2 = 1f - Mathf.Repeat(_focusT * 2.4f, 1f);
			_focusRing.sizeDelta = Vector2.one * Mathf.Lerp(26f, 90f, num2);
			_focusRing.GetComponent<Image>().color = Color.white.WithAlpha((1f - num2) * 0.5f * Mathf.Clamp01(_focusT * 3f));
		}
		else
		{
			_focusRing.GetComponent<Image>().color = Color.clear;
		}
		float num3 = 140f / _zoom;
		float[] obj = new float[9] { 10f, 20f, 50f, 100f, 200f, 250f, 500f, 1000f, 2000f };
		float num4 = obj[^1];
		float[] array = obj;
		foreach (float num5 in array)
		{
			if (num5 >= num3 * 0.7f)
			{
				num4 = num5;
				break;
			}
		}
		_scaleBar.sizeDelta = new Vector2(num4 * _zoom, 3f);
		_scaleLabel.text = ((num4 >= 1000f) ? (num4 / 1000f + " KM") : (num4 + " M"));
	}

	private void UpdateMarkers()
	{
		Vector2 vector = _viewport.rect.size * 0.5f + Vector2.one * 40f;
		IReadOnlyList<MinimapMarker> all = MinimapMarker.All;
		for (int i = 0; i < all.Count; i++)
		{
			MinimapMarker minimapMarker = all[i];
			if (!(minimapMarker == null))
			{
				if (!_views.TryGetValue(minimapMarker, out var value))
				{
					value = (_views[minimapMarker] = NewView(_markerLayer));
				}
				Vector2 anchoredPosition = ToLocal(minimapMarker.transform.position);
				bool flag = !Hidden.Contains(minimapMarker.category) && Mathf.Abs(anchoredPosition.x) < vector.x && Mathf.Abs(anchoredPosition.y) < vector.y;
				if (value.rt.gameObject.activeSelf != flag)
				{
					value.rt.gameObject.SetActive(flag);
				}
				if (flag)
				{
					Style(value, minimapMarker);
					value.rt.anchoredPosition = anchoredPosition;
					float num = Mathf.Max(18f, minimapMarker.size * 1.2f);
					value.rt.sizeDelta = new Vector2(num, num);
					value.rt.localRotation = (minimapMarker.rotateWithObject ? Quaternion.Euler(0f, 0f, 0f - minimapMarker.transform.eulerAngles.y) : Quaternion.identity);
					value.icon.color = minimapMarker.color;
				}
			}
		}
		_stale.Clear();
		foreach (KeyValuePair<MinimapMarker, View> view3 in _views)
		{
			if (view3.Key == null || !view3.Key.isActiveAndEnabled)
			{
				_stale.Add(view3.Key);
			}
		}
		foreach (MinimapMarker item in _stale)
		{
			if (_views[item].rt != null)
			{
				Object.Destroy(_views[item].rt.gameObject);
			}
			_views.Remove(item);
		}
		List<KeyValuePair<MinimapMarker, View>> list = new List<KeyValuePair<MinimapMarker, View>>(_views);
		list.Sort((KeyValuePair<MinimapMarker, View> a, KeyValuePair<MinimapMarker, View> b) => a.Key.priority.CompareTo(b.Key.priority));
		foreach (KeyValuePair<MinimapMarker, View> item2 in list)
		{
			item2.Value.rt.SetAsLastSibling();
		}
		List<Transform> otherPlayers = CityNet.OtherPlayers;
		while (_friends.Count < otherPlayers.Count)
		{
			View view2 = NewView(_markerLayer);
			view2.icon.sprite = Minimap.CircleSprite;
			view2.icon.color = FriendColor;
			view2.rt.sizeDelta = new Vector2(16f, 16f);
			_friends.Add(view2);
		}
		for (int num2 = 0; num2 < _friends.Count; num2++)
		{
			bool flag2 = num2 < otherPlayers.Count && otherPlayers[num2] != null;
			_friends[num2].rt.gameObject.SetActive(flag2);
			if (flag2)
			{
				_friends[num2].rt.anchoredPosition = ToLocal(otherPlayers[num2].position);
				_friends[num2].rt.SetAsLastSibling();
			}
		}
	}

	private static View NewView(RectTransform parent)
	{
		RectTransform rectTransform = HUDTheme.Rect("Marker", parent).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22f, 22f));
		HUDTheme.Img("Shadow", rectTransform, Minimap.CircleSprite, new Color(0f, 0f, 0f, 0.5f)).rectTransform.Fill(-3f);
		Image image = HUDTheme.Img("Icon", rectTransform, Minimap.CircleSprite, Color.white);
		image.rectTransform.Fill();
		Text text = HUDTheme.Label("Glyph", rectTransform, "", 13, new Color(0.04f, 0.05f, 0.08f), TextAnchor.MiddleCenter, FontStyle.Bold);
		text.rectTransform.Fill();
		return new View
		{
			rt = rectTransform,
			icon = image,
			glyph = text
		};
	}

	private static void Style(View v, MinimapMarker m)
	{
		if (v.shape != m.icon)
		{
			v.shape = m.icon;
			v.icon.sprite = Minimap.IconSprite(m.icon);
			v.glyph.color = (Minimap.HollowIcon(m.icon) ? m.color : new Color(0.04f, 0.05f, 0.08f));
		}
		if (v.text != m.glyph)
		{
			v.text = m.glyph;
			v.glyph.text = m.glyph;
			v.glyph.fontSize = Mathf.Max(9, Mathf.RoundToInt(m.size * 0.7f));
		}
	}

	private void Hover(bool inside, Vector2 local)
	{
		MinimapMarker minimapMarker = null;
		float num = 484f;
		if (inside && !_dragging)
		{
			foreach (KeyValuePair<MinimapMarker, View> view in _views)
			{
				if (!(view.Key == null) && view.Value.rt.gameObject.activeSelf)
				{
					float sqrMagnitude = (view.Value.rt.anchoredPosition - local).sqrMagnitude;
					if (sqrMagnitude < num)
					{
						num = sqrMagnitude;
						minimapMarker = view.Key;
					}
				}
			}
		}
		_tooltip.gameObject.SetActive(minimapMarker != null);
		if (!(minimapMarker == null))
		{
			Vector3 vector = PlayerWorld();
			Vector3 position = minimapMarker.transform.position;
			float m = Vector2.Distance(new Vector2(vector.x, vector.z), new Vector2(position.x, position.z));
			string text = (string.IsNullOrEmpty(minimapMarker.label) ? minimapMarker.category.ToString() : minimapMarker.label);
			_tooltipText.text = text.ToUpperInvariant() + "   <color=#" + HUDTheme.Hex(HUDTheme.TextDim) + ">" + FormatDistance(m) + "</color>";
			_tooltip.sizeDelta = new Vector2(Mathf.Min(520f, _tooltipText.preferredWidth + 26f), 34f);
			Vector2 vector2 = local + _viewport.rect.center + new Vector2(16f, 12f);
			Rect rect = _viewport.rect;
			vector2.x = Mathf.Min(vector2.x, rect.xMax - _tooltip.sizeDelta.x - 6f);
			vector2.y = Mathf.Min(vector2.y, rect.yMax - 40f);
			RectTransform tooltip = _tooltip;
			Vector2 anchorMin = (_tooltip.anchorMax = new Vector2(0.5f, 0.5f));
			tooltip.anchorMin = anchorMin;
			_tooltip.anchoredPosition = vector2 - rect.center;
		}
	}

	private void WaypointAt(Vector2 local)
	{
		foreach (KeyValuePair<MinimapMarker, View> view in _views)
		{
			if (!(view.Key == null) && view.Value.rt.gameObject.activeSelf && !((view.Value.rt.anchoredPosition - local).sqrMagnitude > 400f))
			{
				if (view.Key.category == MapCategory.Waypoint)
				{
					MapWaypoint.Clear();
				}
				else
				{
					MapWaypoint.Set(view.Key.transform.position, view.Key.label);
				}
				return;
			}
		}
		Vector2 vector = _center + local / _zoom;
		MapWaypoint.Set(new Vector3(vector.x, 0f, vector.y));
	}

	private void FocusNext(LegendRow row)
	{
		List<MinimapMarker> list = new List<MinimapMarker>();
		foreach (MinimapMarker item in MinimapMarker.All)
		{
			if (item != null && item.category == row.cat)
			{
				list.Add(item);
			}
		}
		if (list.Count == 0)
		{
			HUDAudio.Play(HUDAudio.Deny, 0.5f);
			return;
		}
		Vector3 me = PlayerWorld();
		list.Sort((MinimapMarker a, MinimapMarker b) => (a.transform.position - me).sqrMagnitude.CompareTo((b.transform.position - me).sqrMagnitude));
		MinimapMarker minimapMarker = list[row.cycle % list.Count];
		row.cycle++;
		if (Hidden.Remove(row.cat))
		{
			RefreshLegendToggles();
		}
		_focusAt = minimapMarker.transform.position;
		_center = new Vector2(_focusAt.x, _focusAt.z);
		_zoom = Mathf.Max(_zoom, 1.3f);
		_focusT = 1f;
	}

	private void ToggleCategory(LegendRow row)
	{
		if (!Hidden.Remove(row.cat))
		{
			Hidden.Add(row.cat);
		}
		RefreshLegendToggles();
	}

	private void RefreshLegendToggles()
	{
		foreach (LegendRow item in _legend)
		{
			bool flag = !Hidden.Contains(item.cat);
			item.eyeLabel.text = (flag ? "ON" : "OFF");
			item.eyeLabel.color = (flag ? Accent : HUDTheme.TextDim);
			item.eye.color = (flag ? Accent.WithAlpha(0.15f) : new Color(1f, 1f, 1f, 0.04f));
			item.name.color = (flag ? HUDTheme.TextMain : HUDTheme.TextDim);
		}
	}

	private void CenterOnPlayer()
	{
		Vector3 focusAt = PlayerWorld();
		_center = new Vector2(focusAt.x, focusAt.z);
		_focusAt = focusAt;
		_focusT = 1f;
	}

	private void UpdateSide()
	{
		Vector3 vector = PlayerWorld();
		int num = Mathf.Clamp(Mathf.FloorToInt((vector.x - _world.xMin) / 100f), 0, 25);
		int num2 = Mathf.Max(0, Mathf.FloorToInt((_world.yMax - vector.z) / 100f)) + 1;
		Camera camera = ((CityPlayerController.Active != null) ? CityPlayerController.Active.playerCamera : Camera.main);
		float num3 = ((camera != null) ? ((camera.transform.eulerAngles.y % 360f + 360f) % 360f) : 0f);
		string[] array = new string[8] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
		_coords.text = $"GRID {(char)(65 + num)}{num2}   ·   FACING {array[Mathf.RoundToInt(num3 / 45f) % 8]}";
		Dictionary<MapCategory, int> dictionary = new Dictionary<MapCategory, int>();
		foreach (MinimapMarker item in MinimapMarker.All)
		{
			if (item != null)
			{
				dictionary.TryGetValue(item.category, out var value);
				dictionary[item.category] = value + 1;
			}
		}
		foreach (LegendRow item2 in _legend)
		{
			dictionary.TryGetValue(item2.cat, out var value2);
			item2.count.text = value2.ToString();
			item2.count.color = ((value2 > 0) ? HUDTheme.TextMain : HUDTheme.TextDim.WithAlpha(0.6f));
		}
		if (MapWaypoint.Active)
		{
			Vector3 position = MapWaypoint.Position;
			float m = Vector2.Distance(new Vector2(vector.x, vector.z), new Vector2(position.x, position.z));
			string text = (string.IsNullOrEmpty(MapWaypoint.Label) ? "Marked spot" : MapWaypoint.Label);
			_waypointText.text = text + "\n<color=#" + HUDTheme.Hex(MapWaypoint.Tint) + ">" + FormatDistance(m) + " away</color>";
			_clearWaypoint.gameObject.SetActive(value: true);
		}
		else
		{
			_waypointText.text = "<color=#" + HUDTheme.Hex(HUDTheme.TextDim) + ">Right-click the map to set one.</color>";
			_clearWaypoint.gameObject.SetActive(value: false);
		}
	}

	private static Vector3 PlayerWorld()
	{
		CityPlayerController active = CityPlayerController.Active;
		if (active != null)
		{
			return active.transform.position;
		}
		if (!(Camera.main != null))
		{
			return Vector3.zero;
		}
		return Camera.main.transform.position;
	}

	private static string FormatDistance(float m)
	{
		if (!(m >= 1000f))
		{
			return Mathf.RoundToInt(m) + " M";
		}
		return (m / 1000f).ToString("0.0") + " KM";
	}
}
