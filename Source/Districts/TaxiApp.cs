using System;
using System.Collections.Generic;
using System.Text;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Districts;

public class TaxiApp : DeviceApp
{
	private struct Row
	{
		public TaxiDestination dest;

		public string title;

		public string blocked;
	}

	private static readonly Color Yellow = DeviceUI.Hex("#ffd02e");

	private static readonly Color Bg = DeviceUI.Hex("#0b0a05");

	private static readonly Color PanelBg = DeviceUI.Hex("#15130a");

	private static readonly Color Border = DeviceUI.Hex("#3d3517");

	private static readonly Color TextMain = DeviceUI.Hex("#fff6d8");

	private static readonly Color TextDim = DeviceUI.Hex("#a39a78");

	private static readonly Color Red = DeviceUI.Hex("#ff5d5d");

	private static readonly Color Green = DeviceUI.Hex("#53e39b");

	private RectTransform _left;

	private RectTransform _right;

	private RectTransform _list;

	private RectTransform _status;

	private RectTransform _buttons;

	private Text _balance;

	private Text _phase;

	private Text _line1;

	private Text _line2;

	private Image _progress;

	private readonly List<(Text detail, Row row)> _rowTexts = new List<(Text, Row)>();

	private string _shownKey;

	private TaxiPhase _shownPhase = (TaxiPhase)(-1);

	private bool _shownSkip;

	private float _nextRefresh;

	private float _pickupLength;

	public override string Name => "Taxi";

	public override string Description => "Call a cab, free ride to the stand";

	public override AppGlyph Glyph => AppGlyph.Car;

	public override Color AccentColor => Yellow;

	public override int Order => 11;

	public override Color BackgroundColor => Bg;

	private static Vector3 PlayerPos
	{
		get
		{
			CityPlayerController active = CityPlayerController.Active;
			if (!(active != null))
			{
				return Vector3.zero;
			}
			return active.transform.position;
		}
	}

	public override void OnOpen()
	{
		Image image = DeviceUI.Img(base.Root, DeviceUI.Hex("#070602"), null, "Header");
		image.rectTransform.TopStrip(0f, 92f);
		DeviceUI.Img(image.transform, Color.white, AppIcons.Get(AppGlyph.Car, Yellow), "Badge").rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(60f, 60f));
		Text text = DeviceUI.Text(image.transform, "AUTOCAB", DeviceFonts.Heavy, 32, TextMain);
		text.rectTransform.FillParent(118f, 0f, 0f, 16f);
		DeviceUI.AddGlow(text, Yellow, 0.5f);
		DeviceUI.Text(image.transform, DeviceUI.Track("DRIVERLESS TAXIS // CITY NETWORK"), DeviceFonts.Display, 10, TextDim, TextAnchor.LowerLeft).rectTransform.FillParent(120f, 0f, 0f, 14f);
		_balance = DeviceUI.Text(image.transform, "", DeviceFonts.BodyBold, 20, TextMain, TextAnchor.MiddleRight);
		_balance.rectTransform.FillParent(0f, 0f, 44f);
		DeviceUI.Img(image.transform, Yellow.Alpha(0.5f), DeviceUI.GradientH, "Line").rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1500f, 1f));
		RectTransform parent = DeviceUI.Rect(base.Root, "Body").FillParent(0f, 92f);
		_left = DeviceUI.Rect(parent, "Left");
		_left.anchorMin = Vector2.zero;
		_left.anchorMax = new Vector2(0.6f, 1f);
		_left.offsetMin = new Vector2(40f, 34f);
		_left.offsetMax = new Vector2(-12f, -26f);
		_right = DeviceUI.Rect(parent, "Right");
		_right.anchorMin = new Vector2(0.6f, 0f);
		_right.anchorMax = Vector2.one;
		_right.offsetMin = new Vector2(12f, 34f);
		_right.offsetMax = new Vector2(-40f, -26f);
		RectTransform rectTransform = Card(_left, "WHERE TO?", Yellow);
		rectTransform.FillParent();
		_list = DeviceUI.Rect(rectTransform, "Destinations");
		_list.FillParent(30f, 52f, 30f, 20f);
		RectTransform rectTransform2 = Card(_right, "YOUR RIDE", Yellow);
		rectTransform2.TopStrip(0f, 300f);
		_status = DeviceUI.Rect(rectTransform2, "Status");
		_status.FillParent(30f, 52f, 30f, 24f);
		_phase = DeviceUI.Text(_status, "", DeviceFonts.Display, 12, TextDim, TextAnchor.UpperLeft);
		_phase.rectTransform.TopStrip(0f, 22f);
		_line1 = DeviceUI.Text(_status, "", DeviceFonts.BodyBold, 23, TextMain, TextAnchor.UpperLeft, wrap: true);
		_line1.rectTransform.TopStrip(26f, 60f);
		_line2 = DeviceUI.Text(_status, "", DeviceFonts.Body, 18, TextDim, TextAnchor.UpperLeft, wrap: true);
		_line2.rectTransform.TopStrip(90f, 50f);
		Image image2 = DeviceUI.Img(_status, DeviceUI.Hex("#2a2510"), null, "Progress");
		image2.rectTransform.TopStrip(146f, 6f);
		_progress = DeviceUI.Img(image2.transform, Yellow, null, "Fill");
		_progress.rectTransform.anchorMin = Vector2.zero;
		_progress.rectTransform.anchorMax = new Vector2(0f, 1f);
		RectTransform rectTransform3 = _progress.rectTransform;
		Vector2 offsetMin = (_progress.rectTransform.offsetMax = Vector2.zero);
		rectTransform3.offsetMin = offsetMin;
		_buttons = DeviceUI.Rect(_status, "Buttons");
		_buttons.TopStrip(170f, 52f);
		RectTransform rectTransform4 = Card(_right, "GOOD TO KNOW", TextDim);
		rectTransform4.FillParent(0f, 318f);
		Text text2 = DeviceUI.Text(rectTransform4, "• Paid rides come out of your VaultLine account when you get in: " + Bank.Format(12L) + " plus " + Bank.Format(45L) + " a kilometre.\n• Out of money? The free ride always works, but it only goes to the Central Taxi Stand in Downtown.\n• The cab pulls up on the street next to you. Get in the back and enjoy the drive, or skip the ride from here.\n• Get out whenever you like: the cab drives off.", DeviceFonts.Body, 18, TextDim, TextAnchor.UpperLeft, wrap: true);
		text2.rectTransform.FillParent(30f, 54f, 30f, 20f);
		text2.lineSpacing = 1.1f;
		TaxiService.Changed += MarkDirty;
		Refresh(force: true);
	}

	public override void OnClose()
	{
		TaxiService.Changed -= MarkDirty;
	}

	public override void OnUpdate()
	{
		if (Time.unscaledTime >= _nextRefresh)
		{
			Refresh(force: false);
		}
	}

	private void MarkDirty()
	{
		_nextRefresh = 0f;
	}

	private RectTransform Card(RectTransform parent, string label, Color labelColor)
	{
		Image image = DeviceUI.Panel(parent, PanelBg, Border, label, DeviceUI.Chamfer);
		DeviceUI.Text(image.transform, DeviceUI.Track(label), DeviceFonts.Display, 11, labelColor, TextAnchor.UpperLeft).rectTransform.FillParent(30f, 24f);
		return image.rectTransform;
	}

	private static Vector3 Street(Facility f)
	{
		if (!(f.curb.sqrMagnitude > 0.01f))
		{
			return f.door + f.outward * 2f;
		}
		return f.curb;
	}

	private static float FlatDistance(Vector3 a, Vector3 b)
	{
		return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
	}

	private List<Row> Destinations()
	{
		List<Row> rows = new List<Row>();
		Vector3 from = PlayerPos;
		if (MapWaypoint.Active)
		{
			string text = (string.IsNullOrEmpty(MapWaypoint.Label) ? "Map waypoint" : MapWaypoint.Label);
			Paid("Map waypoint: " + text, text, MapWaypoint.Position);
		}
		Facility facility = CityFacilities.Find(DistrictState.Home);
		if (facility != null)
		{
			Paid("Home: " + facility.name, facility.name, Street(facility));
		}
		else
		{
			CyberpunkCityGenerator cyberpunkCityGenerator = UnityEngine.Object.FindAnyObjectByType<CyberpunkCityGenerator>();
			if (cyberpunkCityGenerator != null)
			{
				Paid("Home: your apartment", "your apartment", (cyberpunkCityGenerator.SpawnPoint != null) ? cyberpunkCityGenerator.SpawnPoint.transform.position : cyberpunkCityGenerator.FallbackSpawnPosition);
			}
		}
		Facility facility2 = CityFacilities.Nearest(FacilityKind.Hospital, from);
		if (facility2 != null)
		{
			Paid("Nearest hospital: " + facility2.name, facility2.name, Street(facility2));
		}
		Facility facility3 = CityFacilities.Nearest(FacilityKind.Police, from);
		if (facility3 != null)
		{
			Paid("Nearest precinct: " + facility3.name, facility3.name, Street(facility3));
		}
		Facility facility4 = CityFacilities.Nearest(FacilityKind.Casino, from);
		if (facility4 != null)
		{
			Paid("Casino: " + facility4.name, facility4.name, Street(facility4));
		}
		Row item = new Row
		{
			title = "Free ride: Central Taxi Stand",
			dest = new TaxiDestination
			{
				name = "Central Taxi Stand",
				free = true
			}
		};
		Vector3? stand = TaxiService.Stand;
		if (stand.HasValue)
		{
			Vector3 valueOrDefault = stand.GetValueOrDefault();
			item.dest.position = valueOrDefault;
			if (FlatDistance(from, valueOrDefault) < 40f)
			{
				item.blocked = "You're at the stand.";
			}
		}
		else
		{
			item.blocked = "The stand isn't open yet.";
		}
		rows.Add(item);
		return rows;
		void Paid(string title, string name, Vector3 at)
		{
			Row item2 = new Row
			{
				title = title,
				dest = new TaxiDestination
				{
					name = name,
					position = at
				}
			};
			long num = TaxiService.EstimateFare(at);
			if (FlatDistance(from, at) < 40f)
			{
				item2.blocked = "You're already there.";
			}
			else if (NetAccounts.EnsureSignedIn() == null)
			{
				item2.blocked = "Sign in to VaultLine to pay.";
			}
			else if (Bank.Balance < num)
			{
				item2.blocked = "Not enough money.";
			}
			rows.Add(item2);
		}
	}

	private void BuildList(List<Row> rows)
	{
		DeviceUI.Clear(_list);
		_rowTexts.Clear();
		for (int i = 0; i < rows.Count; i++)
		{
			Row row = rows[i];
			bool free = row.dest.free;
			float y = (float)i * 92f + (free ? 14f : 0f);
			Image image = DeviceUI.Img(_list, free ? Yellow.Alpha(0.07f) : ((i % 2 == 0) ? Color.white.Alpha(0.025f) : Color.clear), null, "Row");
			image.rectTransform.TopStrip(y, 84f);
			if (free)
			{
				DeviceUI.Img(image.transform, Yellow, null, "Bar").rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(4f, 84f));
			}
			Text text = DeviceUI.Text(image.transform, row.title, DeviceFonts.BodyBold, 21, free ? Yellow : TextMain, TextAnchor.UpperLeft);
			text.rectTransform.FillParent(18f, 14f, 250f);
			text.horizontalOverflow = HorizontalWrapMode.Wrap;
			text.verticalOverflow = VerticalWrapMode.Truncate;
			Text text2 = DeviceUI.Text(image.transform, "", DeviceFonts.Body, 17, TextDim, TextAnchor.UpperLeft);
			text2.rectTransform.FillParent(18f, 48f, 250f);
			_rowTexts.Add((text2, row));
			bool flag = row.blocked == null && !TaxiService.Busy;
			ButtonLook look = (flag ? (free ? ButtonLook.Solid(Yellow, DeviceUI.Hex("#1a1400")) : ButtonLook.Outline(Yellow, PanelBg)) : ButtonLook.Solid(DeviceUI.Hex("#221f12"), DeviceUI.Hex("#6f6852")));
			look.shape = DeviceUI.Chamfer;
			TaxiDestination dest = row.dest;
			((RectTransform)DeviceUI.Button(image.transform, DeviceUI.Track(free ? "FREE RIDE" : "CALL CAB"), look, flag ? ((Action)delegate
			{
				Call(dest);
			}) : ((Action)delegate
			{
				Denied(row);
			}), DeviceFonts.Display, 13, "Call").transform).Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(210f, 52f));
		}
	}

	private void Call(TaxiDestination dest)
	{
		if (TaxiService.Call(dest, out var message))
		{
			DeviceSounds.Success();
			HUDMessages.Show(message, Yellow);
			base.Device?.Close();
		}
		else
		{
			DeviceSounds.Deny();
			base.Device?.Toast(message, Red);
			Refresh(force: true);
		}
	}

	private void Denied(Row row)
	{
		DeviceSounds.Deny();
		base.Device?.Toast(TaxiService.Busy ? "You've already got a cab." : (row.blocked ?? "Can't call a cab right now."), Red);
	}

	private void Refresh(bool force)
	{
		_nextRefresh = Time.unscaledTime + 0.25f;
		_balance.text = (NetAccounts.LoggedIn ? (Bank.Format(Bank.Balance) + "  <color=#" + ColorUtility.ToHtmlStringRGB(TextDim) + ">·  VaultLine</color>") : ("<color=#" + ColorUtility.ToHtmlStringRGB(TextDim) + ">Not signed in  ·  free rides only</color>"));
		List<Row> list = Destinations();
		StringBuilder stringBuilder = new StringBuilder(TaxiService.Busy ? "busy|" : "idle|");
		foreach (Row item2 in list)
		{
			stringBuilder.Append(item2.title).Append((item2.blocked == null) ? "+" : "-").Append('|');
		}
		if (force || stringBuilder.ToString() != _shownKey)
		{
			_shownKey = stringBuilder.ToString();
			BuildList(list);
		}
		Vector3 playerPos = PlayerPos;
		for (int i = 0; i < _rowTexts.Count && i < list.Count; i++)
		{
			Text item = _rowTexts[i].detail;
			Row row = list[i];
			string text = Distance(FlatDistance(playerPos, row.dest.position));
			if (row.dest.free)
			{
				item.text = row.blocked ?? (text + "  ·  <color=#" + ColorUtility.ToHtmlStringRGB(Green) + ">no charge</color>");
				continue;
			}
			string text2 = "about " + Bank.Format(TaxiService.EstimateFare(row.dest.position));
			item.text = text + "  ·  " + text2 + ((row.blocked != null) ? ("  ·  <color=#" + ColorUtility.ToHtmlStringRGB(Red) + ">" + row.blocked + "</color>") : "");
		}
		UpdateStatus(force);
	}

	private static string Distance(float m)
	{
		if (!(m >= 1000f))
		{
			return Mathf.RoundToInt(m / 10f) * 10 + " m";
		}
		return (m / 1000f).ToString("0.0") + " km";
	}

	private void UpdateStatus(bool force)
	{
		TaxiPhase phase = TaxiService.Phase;
		bool canSkip = TaxiService.CanSkip;
		float x;
		if (force || phase != _shownPhase || canSkip != _shownSkip)
		{
			if (phase != _shownPhase)
			{
				_pickupLength = TaxiService.RemainingMetres;
			}
			_shownPhase = phase;
			_shownSkip = canSkip;
			DeviceUI.Clear(_buttons);
			x = 0f;
			if (phase == TaxiPhase.EnRoute || phase == TaxiPhase.Waiting)
			{
				Btn("CANCEL", Red, delegate
				{
					TaxiService.Cancel();
					Refresh(force: true);
				});
			}
			if (phase == TaxiPhase.Riding)
			{
				if (canSkip)
				{
					Btn("SKIP RIDE", Yellow, delegate
					{
						TaxiService.SkipRide();
						base.Device?.Close();
					});
				}
				Btn("PULL OVER", Red, delegate
				{
					TaxiService.Cancel();
					Refresh(force: true);
				});
			}
		}
		float remainingMetres = TaxiService.RemainingMetres;
		string text = (TaxiService.FreeRide ? "Central Taxi Stand (free ride)" : TaxiService.DestinationName);
		float x2 = ((_pickupLength > 1f) ? (1f - Mathf.Clamp01(remainingMetres / _pickupLength)) : 0f);
		switch (phase)
		{
		case TaxiPhase.EnRoute:
			_phase.text = DeviceUI.Track("ON ITS WAY");
			_phase.color = Yellow;
			_line1.text = "Your cab is " + Distance(remainingMetres) + " away";
			_line2.text = "Heading for " + text + ". Wait by the street.";
			break;
		case TaxiPhase.Waiting:
			_phase.text = DeviceUI.Track("WAITING FOR YOU");
			_phase.color = Green;
			_line1.text = "Your cab is here";
			_line2.text = "Get in the back. Destination: " + text + ".";
			x2 = 1f;
			break;
		case TaxiPhase.Riding:
			_phase.text = DeviceUI.Track("ON THE ROAD");
			_phase.color = Yellow;
			_line1.text = text;
			_line2.text = Distance(remainingMetres) + " to go" + ((TaxiService.FarePaid > 0) ? ("  ·  fare paid " + Bank.Format(TaxiService.FarePaid)) : "");
			break;
		case TaxiPhase.Arrived:
			_phase.text = DeviceUI.Track("ARRIVED");
			_phase.color = Green;
			_line1.text = text;
			_line2.text = "Thanks for riding AUTOCAB.";
			x2 = 1f;
			break;
		default:
			_phase.text = DeviceUI.Track("NO RIDE BOOKED");
			_phase.color = TextDim;
			_line1.text = "Pick a destination";
			_line2.text = "A cab is usually with you in well under a minute.";
			x2 = 0f;
			break;
		}
		_progress.rectTransform.anchorMax = new Vector2(x2, 1f);
		_progress.color = _phase.color;
		void Btn(string label, Color accent, Action onClick)
		{
			ButtonLook look = ButtonLook.Outline(accent, PanelBg);
			look.shape = DeviceUI.Chamfer;
			((RectTransform)DeviceUI.Button(_buttons, DeviceUI.Track(label), look, onClick, DeviceFonts.Display, 13, label).transform).Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(200f, 52f));
			x += 216f;
		}
	}
}
