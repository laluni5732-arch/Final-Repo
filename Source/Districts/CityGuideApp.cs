using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Districts;

public class CityGuideApp : DeviceApp
{
	private static readonly Color Accent = DeviceUI.Hex("#3ee0c4");

	private static readonly Color Bg = DeviceUI.Hex("#030a0b");

	private static readonly Color PanelBg = DeviceUI.Hex("#081314");

	private static readonly Color Border = DeviceUI.Hex("#17363a");

	private static readonly Color TextMain = DeviceUI.Hex("#dcf5f1");

	private static readonly Color TextDim = DeviceUI.Hex("#6f9a96");

	private static readonly (MapCategory cat, string name, Color color)[] Categories = new(MapCategory, string, Color)[12]
	{
		(MapCategory.Hsc, "HSC Headquarters", new Color(0.25f, 0.85f, 1f)),
		(MapCategory.Hospital, "Hospitals", new Color(1f, 0.3f, 0.35f)),
		(MapCategory.Police, "Police", new Color(0.35f, 0.6f, 1f)),
		(MapCategory.Shop, "Shops", new Color(1f, 0.74f, 0.22f)),
		(MapCategory.Garage, "Garages", new Color(0.3f, 0.55f, 1f)),
		(MapCategory.Mechanic, "Mechanics", new Color(1f, 0.55f, 0.2f)),
		(MapCategory.Dealership, "Car dealers", new Color(1f, 0.82f, 0.3f)),
		(MapCategory.MyCars, "Your cars", new Color(0.4f, 1f, 0.75f)),
		(MapCategory.Home, "Home", new Color(0.37f, 0.83f, 1f)),
		(MapCategory.Hotel, "Hotels", new Color(1f, 0.72f, 0.35f)),
		(MapCategory.Casino, "Casino", new Color(1f, 0.8f, 0.3f)),
		(MapCategory.Property, "Houses for sale", new Color(0.6f, 1f, 0.6f))
	};

	private const int MaxRows = 12;

	private int _selected;

	private RectTransform _list;

	private RectTransform _catHost;

	private Text _waypoint;

	private Text _listTitle;

	private Button _clear;

	private readonly List<(Image bg, Text label, Text count)> _cats = new List<(Image, Text, Text)>();

	private readonly List<(MinimapMarker m, Text dist)> _rows = new List<(MinimapMarker, Text)>();

	private readonly List<(MinimapMarker m, float d)> _found = new List<(MinimapMarker, float)>();

	private float _nextRefresh;

	private static int _lastSelected;

	private static readonly string[] Compass = new string[8] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

	public override string Name => "City Guide";

	public override string Description => "Nearest places, set a waypoint";

	public override AppGlyph Glyph => AppGlyph.Map;

	public override Color AccentColor => Accent;

	public override int Order => 30;

	public override Color BackgroundColor => Bg;

	public override void OnOpen()
	{
		_selected = Mathf.Clamp(_lastSelected, 0, Categories.Length - 1);
		Image image = DeviceUI.Img(base.Root, DeviceUI.Hex("#020707"), null, "Header");
		image.rectTransform.TopStrip(0f, 92f);
		DeviceUI.Img(image.transform, Color.white, AppIcons.Get(AppGlyph.Map, Accent), "Icon").rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(60f, 60f));
		Text text = DeviceUI.Text(image.transform, "CITY GUIDE", DeviceFonts.Heavy, 32, TextMain);
		text.rectTransform.FillParent(118f, 0f, 0f, 16f);
		DeviceUI.AddGlow(text, Accent, 0.5f);
		DeviceUI.Text(image.transform, DeviceUI.Track("NEAREST PLACES // LIVE"), DeviceFonts.Display, 10, TextDim, TextAnchor.LowerLeft).rectTransform.FillParent(120f, 0f, 0f, 14f);
		_waypoint = DeviceUI.Text(image.transform, "", DeviceFonts.Body, 19, TextDim, TextAnchor.MiddleRight);
		_waypoint.rectTransform.FillParent(0f, 0f, 236f);
		_clear = DeviceUI.Button(image.transform, DeviceUI.Track("CLEAR"), ButtonLook.Outline(TextDim, PanelBg), delegate
		{
			MapWaypoint.Clear();
			Refresh(rebuild: true);
		}, DeviceFonts.Display, 11, "Clear Waypoint");
		((RectTransform)_clear.transform).Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-40f, 0f), new Vector2(170f, 44f));
		DeviceUI.Img(image.transform, Accent.Alpha(0.5f), DeviceUI.GradientH, "Line").rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1500f, 1f));
		RectTransform parent = DeviceUI.Rect(base.Root, "Body").FillParent(0f, 92f);
		_catHost = DeviceUI.Rect(parent, "Categories");
		_catHost.anchorMin = Vector2.zero;
		_catHost.anchorMax = new Vector2(0f, 1f);
		_catHost.pivot = new Vector2(0f, 1f);
		_catHost.offsetMin = new Vector2(40f, 30f);
		_catHost.offsetMax = new Vector2(400f, -26f);
		DeviceUI.VStack(_catHost, 6f);
		for (int num = 0; num < Categories.Length; num++)
		{
			int index = num;
			RectTransform rectTransform = DeviceUI.Rect(_catHost, "Category " + Categories[num].name);
			rectTransform.Layout(52f);
			Image image2 = DeviceUI.Img(rectTransform, PanelBg, DeviceUI.Chamfer, "Bg");
			image2.rectTransform.FillParent();
			image2.type = Image.Type.Sliced;
			DeviceUI.Img(rectTransform, Categories[num].color, DeviceUI.Circle, "Dot").rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(12f, 12f));
			Text text2 = DeviceUI.Text(rectTransform, Categories[num].name, DeviceFonts.BodyBold, 21, TextMain);
			text2.rectTransform.FillParent(48f, 0f, 60f);
			Text text3 = DeviceUI.Text(rectTransform, "", DeviceFonts.Display, 14, TextDim, TextAnchor.MiddleRight);
			text3.rectTransform.FillParent(0f, 0f, 22f);
			DeviceUI.Clickable(rectTransform, delegate
			{
				Select(index);
			});
			_cats.Add((image2, text2, text3));
		}
		Image image3 = DeviceUI.Panel(parent, PanelBg, Border, "Places", DeviceUI.Chamfer);
		image3.rectTransform.FillParent(424f, 30f, 40f, 26f);
		_listTitle = DeviceUI.Text(image3.transform, "", DeviceFonts.Display, 11, Accent, TextAnchor.UpperLeft);
		_listTitle.rectTransform.FillParent(30f, 24f);
		_list = DeviceUI.Rect(image3.transform, "List").FillParent(18f, 58f, 18f, 18f);
		MapWaypoint.Changed += MarkDirty;
		Select(_selected);
	}

	public override void OnClose()
	{
		MapWaypoint.Changed -= MarkDirty;
	}

	public override void OnUpdate()
	{
		if (Time.unscaledTime >= _nextRefresh)
		{
			Refresh(rebuild: false);
		}
	}

	private void MarkDirty()
	{
		_nextRefresh = 0f;
	}

	private void Select(int index)
	{
		_selected = (_lastSelected = index);
		for (int i = 0; i < _cats.Count; i++)
		{
			bool flag = i == index;
			_cats[i].bg.color = (flag ? Color.Lerp(PanelBg, Categories[i].color, 0.22f) : PanelBg);
			_cats[i].label.color = (flag ? Color.white : TextMain);
		}
		Refresh(rebuild: true);
	}

	private static Vector3 PlayerPos(out bool ok)
	{
		CityPlayerController active = CityPlayerController.Active;
		ok = active != null;
		if (!ok)
		{
			return Vector3.zero;
		}
		return active.transform.position;
	}

	private static float Flat(Vector3 a, Vector3 b)
	{
		float num = a.x - b.x;
		float num2 = a.z - b.z;
		return Mathf.Sqrt(num * num + num2 * num2);
	}

	private static void Collect(MapCategory cat, Vector3 from, List<(MinimapMarker m, float d)> into)
	{
		into.Clear();
		foreach (MinimapMarker item in MinimapMarker.All)
		{
			if (!(item == null) && item.category == cat)
			{
				into.Add((item, Flat(item.transform.position, from)));
			}
		}
		into.Sort(((MinimapMarker m, float d) a, (MinimapMarker m, float d) b) => a.d.CompareTo(b.d));
	}

	private void Refresh(bool rebuild)
	{
		_nextRefresh = Time.unscaledTime + 0.5f;
		bool ok;
		Vector3 vector = PlayerPos(out ok);
		if (MapWaypoint.Active)
		{
			string text = (string.IsNullOrEmpty(MapWaypoint.Label) ? "Waypoint" : MapWaypoint.Label);
			_waypoint.text = (ok ? (text + "  <color=#" + ColorUtility.ToHtmlStringRGB(Accent) + ">" + Distance(Flat(MapWaypoint.Position, vector)) + " " + Bearing(vector, MapWaypoint.Position) + "</color>") : text);
		}
		else
		{
			_waypoint.text = "No waypoint set";
		}
		_clear.gameObject.SetActive(MapWaypoint.Active);
		List<(MinimapMarker, float)> list = new List<(MinimapMarker, float)>();
		for (int i = 0; i < Categories.Length; i++)
		{
			Collect(Categories[i].cat, vector, list);
			_cats[i].count.text = ((list.Count > 0) ? list.Count.ToString() : "-");
		}
		(MapCategory, string, Color) tuple = Categories[_selected];
		Collect(tuple.Item1, vector, _found);
		_listTitle.text = DeviceUI.Track(tuple.Item2.ToUpperInvariant() + (ok ? "  ·  NEAREST FIRST" : ""));
		int num = Mathf.Min(12, _found.Count);
		if (!rebuild && num == _rows.Count)
		{
			for (int j = 0; j < num; j++)
			{
				if (_rows[j].m != _found[j].m)
				{
					rebuild = true;
					break;
				}
			}
		}
		if (rebuild)
		{
			BuildRows(tuple.Item3, num);
		}
		for (int k = 0; k < _rows.Count && k < _found.Count; k++)
		{
			MinimapMarker item = _found[k].m;
			if (!(item == null))
			{
				_rows[k].dist.text = (ok ? (Distance(_found[k].d) + "  <color=#" + ColorUtility.ToHtmlStringRGB(TextDim) + ">" + Bearing(vector, item.transform.position) + "</color>") : "");
			}
		}
	}

	private void BuildRows(Color color, int shown)
	{
		DeviceUI.Clear(_list);
		_rows.Clear();
		if (shown == 0)
		{
			DeviceUI.Text(_list, "Nothing like that on the network yet.\nExplore the city: places you find show up here and on the map (" + Keybinds.Name(GameAction.WorldMap) + ").", DeviceFonts.Body, 20, TextDim, TextAnchor.UpperLeft, wrap: true).rectTransform.FillParent(12f, 6f, 12f);
			return;
		}
		float num = Mathf.Min(64f, ((_list.rect.height > 1f) ? _list.rect.height : 640f) / (float)Mathf.Max(6, shown) - 4f);
		for (int i = 0; i < shown; i++)
		{
			MinimapMarker item = _found[i].m;
			RectTransform rectTransform = DeviceUI.Rect(_list, "Place " + i);
			rectTransform.TopStrip((float)i * (num + 4f), num);
			DeviceUI.Img(rectTransform, (i % 2 == 0) ? Color.white.Alpha(0.025f) : Color.clear, null, "Bg").rectTransform.FillParent();
			DeviceUI.Img(rectTransform, color, DeviceUI.Circle, "Dot").rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(10f, 10f));
			string name = (string.IsNullOrEmpty(item.label) ? Categories[_selected].name : item.label);
			Vector3 position = item.transform.position;
			string text = (CityZones.HasLayout ? CityZones.DefinitionAt(position).displayName : "");
			Text text2 = DeviceUI.Text(rectTransform, name + "  <color=#" + ColorUtility.ToHtmlStringRGB(TextDim) + ">" + text + "</color>", DeviceFonts.BodyBold, 20, TextMain);
			text2.rectTransform.FillParent(38f, 0f, 420f);
			text2.horizontalOverflow = HorizontalWrapMode.Wrap;
			text2.verticalOverflow = VerticalWrapMode.Truncate;
			Text text3 = DeviceUI.Text(rectTransform, "", DeviceFonts.Body, 19, TextMain, TextAnchor.MiddleRight);
			text3.rectTransform.FillParent(0f, 0f, 200f);
			MinimapMarker marker = item;
			((RectTransform)DeviceUI.Button(rectTransform, DeviceUI.Track("WAYPOINT"), ButtonLook.Outline(Accent, PanelBg), delegate
			{
				SetWaypoint(marker, name);
			}, DeviceFonts.Display, 11, "Waypoint").transform).Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-8f, 0f), new Vector2(176f, Mathf.Min(44f, num - 8f)));
			_rows.Add((item, text3));
		}
	}

	private void SetWaypoint(MinimapMarker m, string name)
	{
		if (m == null)
		{
			DeviceSounds.Deny();
			return;
		}
		MapWaypoint.Set(m.transform.position, name);
		DeviceSounds.Success();
		base.Device?.Toast("Waypoint set: " + name, Accent);
		Refresh(rebuild: false);
	}

	private static string Distance(float d)
	{
		if (!(d >= 1000f))
		{
			return Mathf.RoundToInt(d) + " m";
		}
		return (d / 1000f).ToString("0.0") + " km";
	}

	private static string Bearing(Vector3 from, Vector3 to)
	{
		float num = to.x - from.x;
		float num2 = to.z - from.z;
		if (num * num + num2 * num2 < 4f)
		{
			return "here";
		}
		float num3 = Mathf.Atan2(num, num2) * 57.29578f;
		if (num3 < 0f)
		{
			num3 += 360f;
		}
		return Compass[Mathf.RoundToInt(num3 / 45f) % 8];
	}
}
