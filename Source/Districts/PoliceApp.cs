using System;
using System.Collections.Generic;
using System.Text;
using Bounties;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Districts;

public class PoliceApp : DeviceApp
{
	private static readonly Color Blue = DeviceUI.Hex("#4a7dff");

	private static readonly Color Bg = DeviceUI.Hex("#04070f");

	private static readonly Color PanelBg = DeviceUI.Hex("#0a1020");

	private static readonly Color Border = DeviceUI.Hex("#1f2f55");

	private static readonly Color TextMain = DeviceUI.Hex("#dde7ff");

	private static readonly Color TextDim = DeviceUI.Hex("#7586ad");

	private static readonly Color Red = DeviceUI.Hex("#ff4d5e");

	private static readonly Color Amber = DeviceUI.Hex("#ffb648");

	private static readonly Color Green = DeviceUI.Hex("#41e0a0");

	private RectTransform _left;

	private RectTransform _right;

	private RectTransform _status;

	private RectTransform _callRow;

	private Text _where;

	private Text _avail;

	private Text _phase;

	private Text _unit;

	private Text _log;

	private Text _precinctName;

	private Text _precinctInfo;

	private Text _tags;

	private Image _progress;

	private Button _callButton;

	private readonly List<(Text name, Text act, Image hp)> _rows = new List<(Text, Text, Image)>();

	private BackupPhase _shownPhase = (BackupPhase)(-1);

	private int _shownOfficers = -1;

	private int _shownLog = -1;

	private int _shownButton = -1;

	private float _nextRefresh;

	public override string Name => "Police";

	public override string Description => "Call backup, find a precinct";

	public override AppGlyph Glyph => AppGlyph.Shield;

	public override Color AccentColor => Blue;

	public override int Order => 10;

	public override Color BackgroundColor => Bg;

	public override int Badge
	{
		get
		{
			long total;
			return ReadyTags(out total);
		}
	}

	public override void OnOpen()
	{
		Image image = DeviceUI.Img(base.Root, DeviceUI.Hex("#03060d"), null, "Header");
		image.rectTransform.TopStrip(0f, 92f);
		DeviceUI.Img(image.transform, Color.white, AppIcons.Get(AppGlyph.Shield, Blue), "Badge").rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(60f, 60f));
		Text text = DeviceUI.Text(image.transform, "CITY POLICE", DeviceFonts.Heavy, 32, TextMain);
		text.rectTransform.FillParent(118f, 0f, 0f, 16f);
		DeviceUI.AddGlow(text, Blue, 0.5f);
		DeviceUI.Text(image.transform, DeviceUI.Track("EMERGENCY DISPATCH // CITY NETWORK"), DeviceFonts.Display, 10, TextDim, TextAnchor.LowerLeft).rectTransform.FillParent(120f, 0f, 0f, 14f);
		_where = DeviceUI.Text(image.transform, "", DeviceFonts.BodyBold, 20, TextMain, TextAnchor.MiddleRight);
		_where.rectTransform.FillParent(0f, 0f, 44f);
		DeviceUI.Img(image.transform, Blue.Alpha(0.5f), DeviceUI.GradientH, "Line").rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1500f, 1f));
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
		BuildEmergency();
		BuildRadio();
		BuildPrecinct();
		BuildTips();
		PoliceDispatch.Changed += MarkDirty;
		Refresh(force: true);
	}

	public override void OnClose()
	{
		PoliceDispatch.Changed -= MarkDirty;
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

	private RectTransform Card(RectTransform parent, string label, Color labelColor, out Image panel)
	{
		panel = DeviceUI.Panel(parent, PanelBg, Border, label, DeviceUI.Chamfer);
		DeviceUI.Text(panel.transform, DeviceUI.Track(label), DeviceFonts.Display, 11, labelColor, TextAnchor.UpperLeft).rectTransform.FillParent(30f, 24f);
		return panel.rectTransform;
	}

	private void BuildEmergency()
	{
		Image panel;
		RectTransform rectTransform = Card(_left, "EMERGENCY", Red, out panel);
		rectTransform.TopStrip(0f, 456f);
		DeviceUI.Text(rectTransform, "Request backup", DeviceFonts.Display, 30, TextMain, TextAnchor.UpperLeft).rectTransform.FillParent(30f, 48f);
		DeviceUI.Text(rectTransform, "A patrol unit with two armed officers drives to you, covers you and opens fire on any bounty subject that's fighting you. Bosses fight back, so don't count on them to finish the job.", DeviceFonts.Body, 19, TextDim, TextAnchor.UpperLeft, wrap: true).rectTransform.FillParent(30f, 96f, 30f);
		_callRow = DeviceUI.Rect(rectTransform, "Call");
		_callRow.TopStrip(170f, 62f, 30f, 30f);
		_avail = DeviceUI.Text(_callRow, "", DeviceFonts.Body, 19, TextDim, TextAnchor.MiddleLeft, wrap: true);
		_avail.rectTransform.FillParent(392f);
		_status = DeviceUI.Rect(rectTransform, "Status");
		_status.FillParent(30f, 254f, 30f, 24f);
	}

	private void BuildCallButton(bool active, bool canCall)
	{
		if (_callButton != null)
		{
			UnityEngine.Object.Destroy(_callButton.gameObject);
		}
		Button button;
		if (active)
		{
			button = DeviceUI.Button(_callRow, DeviceUI.Track("CANCEL CALL"), ButtonLook.Outline(Amber, PanelBg), delegate
			{
				PoliceDispatch.Cancel();
				Refresh(force: true);
			}, DeviceFonts.Display, 14, "Call Button");
		}
		else
		{
			ButtonLook look = (canCall ? ButtonLook.Solid(DeviceUI.Hex("#c8243a"), Color.white) : ButtonLook.Solid(DeviceUI.Hex("#2a1820"), DeviceUI.Hex("#8a6b74")));
			look.shape = DeviceUI.Chamfer;
			button = DeviceUI.Button(_callRow, DeviceUI.Track("REQUEST BACKUP"), look, Call, DeviceFonts.Display, 15, "Call Button");
		}
		((RectTransform)button.transform).Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(360f, 62f));
		_callButton = button;
	}

	private void Call()
	{
		if (PoliceDispatch.RequestBackup(out var message))
		{
			DeviceSounds.Success();
			base.Device?.Toast(message, Blue);
		}
		else
		{
			DeviceSounds.Deny();
			base.Device?.Toast(message, Red);
		}
		Refresh(force: true);
	}

	private void BuildStatus(PoliceBackupCall call)
	{
		DeviceUI.Clear(_status);
		_rows.Clear();
		_phase = DeviceUI.Text(_status, "", DeviceFonts.Display, 12, TextDim, TextAnchor.UpperLeft);
		_phase.rectTransform.TopStrip(0f, 22f);
		_unit = DeviceUI.Text(_status, "", DeviceFonts.BodyBold, 23, TextMain, TextAnchor.UpperLeft);
		_unit.rectTransform.TopStrip(26f, 30f);
		Image image = DeviceUI.Img(_status, DeviceUI.Hex("#121b33"), null, "Progress");
		image.rectTransform.TopStrip(64f, 6f);
		_progress = DeviceUI.Img(image.transform, Blue, null, "Fill");
		_progress.rectTransform.anchorMin = Vector2.zero;
		_progress.rectTransform.anchorMax = new Vector2(0f, 1f);
		RectTransform rectTransform = _progress.rectTransform;
		Vector2 offsetMin = (_progress.rectTransform.offsetMax = Vector2.zero);
		rectTransform.offsetMin = offsetMin;
		if (!(call == null))
		{
			for (int i = 0; i < call.Officers.Count; i++)
			{
				float num = 88f + (float)i * 46f;
				Text text = DeviceUI.Text(_status, "", DeviceFonts.BodyBold, 19, TextMain, TextAnchor.UpperLeft);
				text.rectTransform.TopStrip(num, 24f);
				Text text2 = DeviceUI.Text(_status, "", DeviceFonts.Body, 17, TextDim, TextAnchor.UpperLeft);
				text2.rectTransform.TopStrip(num + 22f, 22f, 0f, 190f);
				Image image2 = DeviceUI.Img(_status, DeviceUI.Hex("#121b33"), null, "Health");
				image2.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f - num - 8f), new Vector2(170f, 8f));
				Image image3 = DeviceUI.Img(image2.transform, Green, null, "Fill");
				image3.rectTransform.anchorMin = Vector2.zero;
				image3.rectTransform.anchorMax = Vector2.one;
				RectTransform rectTransform2 = image3.rectTransform;
				offsetMin = (image3.rectTransform.offsetMax = Vector2.zero);
				rectTransform2.offsetMin = offsetMin;
				_rows.Add((text, text2, image3));
			}
		}
	}

	private void BuildRadio()
	{
		Image panel;
		RectTransform rectTransform = Card(_left, "DISPATCH RADIO", Blue, out panel);
		rectTransform.FillParent(0f, 474f);
		_log = DeviceUI.Text(rectTransform, "", DeviceFonts.Body, 18, TextMain, TextAnchor.LowerLeft, wrap: true);
		_log.rectTransform.FillParent(30f, 52f, 30f, 22f);
		_log.verticalOverflow = VerticalWrapMode.Truncate;
		_log.lineSpacing = 1.05f;
	}

	private void BuildPrecinct()
	{
		Image panel;
		RectTransform rectTransform = Card(_right, "NEAREST PRECINCT", Blue, out panel);
		rectTransform.TopStrip(0f, 330f);
		_precinctName = DeviceUI.Text(rectTransform, "", DeviceFonts.Display, 24, TextMain, TextAnchor.UpperLeft, wrap: true);
		_precinctName.rectTransform.TopStrip(50f, 64f, 30f, 30f);
		_precinctInfo = DeviceUI.Text(rectTransform, "", DeviceFonts.Body, 19, TextDim, TextAnchor.UpperLeft, wrap: true);
		_precinctInfo.rectTransform.TopStrip(116f, 50f, 30f, 30f);
		((RectTransform)DeviceUI.Button(rectTransform, DeviceUI.Track("SET WAYPOINT"), ButtonLook.Outline(Blue, PanelBg), SetWaypoint, DeviceFonts.Display, 12, "Waypoint").transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -176f), new Vector2(240f, 48f));
		_tags = DeviceUI.Text(rectTransform, "", DeviceFonts.Body, 19, TextMain, TextAnchor.UpperLeft, wrap: true);
		_tags.rectTransform.TopStrip(242f, 70f, 30f, 30f);
	}

	private void BuildTips()
	{
		Image panel;
		RectTransform rectTransform = Card(_right, "GOOD TO KNOW", TextDim, out panel);
		rectTransform.FillParent(0f, 348f);
		Text text = DeviceUI.Text(rectTransform, "• Officers only fire on bounty subjects in the fight, never on bystanders.\n• Hurt officers go down and get back up when their unit leaves.\n• A unit clears out once the area's quiet. Dispatch needs a couple of minutes before it can send another.\n• If you go down, the EMTs are called automatically.", DeviceFonts.Body, 18, TextDim, TextAnchor.UpperLeft, wrap: true);
		text.rectTransform.FillParent(30f, 54f, 30f, 20f);
		text.lineSpacing = 1.1f;
	}

	private void Refresh(bool force)
	{
		_nextRefresh = Time.unscaledTime + 0.25f;
		CityPlayerController active = CityPlayerController.Active;
		Vector3 vector = ((active != null) ? active.transform.position : Vector3.zero);
		if (active != null && CityZones.HasLayout)
		{
			ZoneDefinition zoneDefinition = CityZones.DefinitionAt(vector);
			_where.text = $"{zoneDefinition.displayName}  <color=#{ColorUtility.ToHtmlStringRGB(TextDim)}>·  clearance lvl {CityZones.LocalLevel}</color>";
		}
		else
		{
			_where.text = "";
		}
		PoliceBackupCall call = PoliceDispatch.Call;
		string why;
		bool flag = PoliceDispatch.CanRequest(out why);
		bool flag2 = call != null;
		int num = (flag2 ? 2 : (flag ? 1 : 0));
		if (force || num != _shownButton)
		{
			BuildCallButton(flag2, flag);
			_shownButton = num;
		}
		_avail.text = (flag2 ? "Stay where you are if you can: they're coming to your position." : (flag ? ("<color=#" + ColorUtility.ToHtmlStringRGB(Green) + ">Units available.</color> Response time under a minute.") : why));
		BackupPhase backupPhase = ((call != null) ? call.Phase : BackupPhase.None);
		int num2 = ((call != null) ? call.Officers.Count : 0);
		if (force || backupPhase != _shownPhase || num2 != _shownOfficers)
		{
			BuildStatus(call);
			_shownPhase = backupPhase;
			_shownOfficers = num2;
		}
		UpdateStatus(call, vector);
		IReadOnlyList<(DateTime, string, bool)> log = PoliceDispatch.Log;
		if (force || PoliceDispatch.LogVersion != _shownLog)
		{
			_shownLog = PoliceDispatch.LogVersion;
			if (log.Count == 0)
			{
				_log.text = "<color=#" + ColorUtility.ToHtmlStringRGB(TextDim) + ">Channel quiet.</color>";
			}
			else
			{
				StringBuilder stringBuilder = new StringBuilder();
				for (int i = Mathf.Max(0, log.Count - 7); i < log.Count; i++)
				{
					var (dateTime, text, flag3) = log[i];
					if (stringBuilder.Length > 0)
					{
						stringBuilder.Append('\n');
					}
					stringBuilder.Append($"<color=#{ColorUtility.ToHtmlStringRGB(TextDim)}>{dateTime:HH:mm}</color>  ");
					stringBuilder.Append(flag3 ? ("<color=#" + ColorUtility.ToHtmlStringRGB(Red) + ">" + text + "</color>") : text);
				}
				_log.text = stringBuilder.ToString();
			}
		}
		Facility facility = ((active != null) ? CityFacilities.Nearest(FacilityKind.Police, vector) : null);
		if (facility != null)
		{
			_precinctName.text = facility.name;
			float num3 = Vector3.Distance(new Vector3(vector.x, 0f, vector.z), new Vector3(facility.door.x, 0f, facility.door.z));
			_precinctInfo.text = facility.ZoneName + "  ·  " + ((num3 >= 1000f) ? ((num3 / 1000f).ToString("0.0") + " km") : (Mathf.RoundToInt(num3) + " m")) + " away. Bounties are paid at the front desk.";
		}
		else
		{
			_precinctName.text = "No precinct on the network";
			_precinctInfo.text = "Dispatch can't find a station near you.";
		}
		long total;
		int num4 = ReadyTags(out total);
		_tags.text = ((num4 > 0) ? string.Format("<color=#{0}>{1} bount{2} ready to turn in</color>  ·  {3}", ColorUtility.ToHtmlStringRGB(Green), num4, (num4 == 1) ? "y" : "ies", Bank.Format(total)) : "No bounties to turn in right now. Bring a downed subject's body to the front desk.");
	}

	private void UpdateStatus(PoliceBackupCall call, Vector3 pos)
	{
		if (_phase == null)
		{
			return;
		}
		if (call == null)
		{
			float cooldownLeft = PoliceDispatch.CooldownLeft;
			_phase.text = DeviceUI.Track((cooldownLeft > 0f) ? "ALL UNITS BUSY" : "NO UNIT ASSIGNED");
			_phase.color = ((cooldownLeft > 0f) ? Amber : TextDim);
			_unit.text = ((cooldownLeft > 0f) ? ("Next unit free in " + PoliceDispatch.Clock(cooldownLeft)) : "Dispatch is standing by.");
			_progress.rectTransform.anchorMax = new Vector2((cooldownLeft > 0f) ? (1f - cooldownLeft / Mathf.Max(1f, PoliceDispatch.Cooldown)) : 0f, 1f);
			_progress.color = Amber;
			return;
		}
		switch (call.Phase)
		{
		case BackupPhase.Dispatching:
			_phase.text = DeviceUI.Track("DISPATCHING");
			_phase.color = Amber;
			_unit.text = call.Unit + " acknowledging...";
			_progress.rectTransform.anchorMax = new Vector2(0.04f, 1f);
			break;
		case BackupPhase.EnRoute:
		{
			_phase.text = DeviceUI.Track("EN ROUTE  ·  LIGHTS AND SIREN");
			_phase.color = Blue;
			float distance = call.Distance;
			_unit.text = string.Format("{0}  ·  {1}  ·  ETA {2}s", call.Unit, (distance >= 0f) ? (Mathf.RoundToInt(distance) + " m") : "", Mathf.CeilToInt(call.Eta));
			_progress.rectTransform.anchorMax = new Vector2(Mathf.Lerp(0.05f, 1f, call.DriveProgress), 1f);
			break;
		}
		case BackupPhase.OnScene:
			_phase.text = DeviceUI.Track("ON SCENE");
			_phase.color = Green;
			_unit.text = $"{call.Unit}  ·  {call.OfficersUp} of {call.Officers.Count} officers up";
			_progress.rectTransform.anchorMax = new Vector2(1f, 1f);
			break;
		default:
			_phase.text = DeviceUI.Track("CLEARING THE SCENE");
			_phase.color = TextDim;
			_unit.text = call.Unit + " is heading out.";
			_progress.rectTransform.anchorMax = new Vector2(1f, 1f);
			break;
		}
		_progress.color = _phase.color;
		for (int i = 0; i < _rows.Count && i < call.Officers.Count; i++)
		{
			PoliceOfficerUnit policeOfficerUnit = call.Officers[i];
			(Text name, Text act, Image hp) tuple = _rows[i];
			Text item = tuple.name;
			Text item2 = tuple.act;
			Image item3 = tuple.hp;
			item.text = policeOfficerUnit.Name;
			item2.text = (policeOfficerUnit.Gone ? "In the cruiser" : policeOfficerUnit.Activity);
			item2.color = (policeOfficerUnit.Down ? Red : TextDim);
			float num = Mathf.Clamp01(policeOfficerUnit.Health / 260f);
			item3.rectTransform.anchorMax = new Vector2(num, 1f);
			item3.color = ((num > 0.5f) ? Green : ((num > 0.2f) ? Amber : Red));
		}
	}

	private void SetWaypoint()
	{
		CityPlayerController active = CityPlayerController.Active;
		Facility facility = ((active != null) ? CityFacilities.Nearest(FacilityKind.Police, active.transform.position) : null);
		if (facility == null)
		{
			DeviceSounds.Deny();
			base.Device?.Toast("No precinct found.", Red);
		}
		else
		{
			MapWaypoint.Set((facility.curb.sqrMagnitude > 0.01f) ? facility.curb : facility.door, facility.name);
			base.Device?.Toast("Waypoint set: " + facility.name, Blue);
		}
	}

	private static int ReadyTags(out long total)
	{
		total = 0L;
		int num = 0;
		if (NetAccounts.EnsureSignedIn() == null)
		{
			return 0;
		}
		foreach (BountyDefinition item in BountyManager.Catalog)
		{
			ContractState contractState = BountyManager.StateOf(item);
			if ((contractState == ContractState.Active || contractState == ContractState.TargetDown) && (BountyManager.ProofCount(item) > 0 || BountyManager.BodySecured(item)))
			{
				num++;
				ContractRecord contractRecord = BountyManager.RecordOf(item);
				total += ((contractRecord != null && contractRecord.reward > 0) ? contractRecord.reward : item.reward);
			}
		}
		return num;
	}
}
