using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Districts
{
    /// <summary>
    /// City Police on the armband (and laptop): call for backup (a patrol unit with two armed officers, see
    /// <see cref="PoliceDispatch"/>) and follow it live, read the dispatch radio, find the nearest precinct (sets a map
    /// waypoint) and see which bounties are ready to be turned in at the front desk (bodies you have, old tags).
    /// </summary>
    public class PoliceApp : DeviceApp
    {
        public override string Name => "Police";
        public override string Description => "Call backup, find a precinct";
        public override AppGlyph Glyph => AppGlyph.Shield;
        public override Color AccentColor => Blue;
        public override int Order => 10;
        public override Color BackgroundColor => Bg;
        /// <summary>Bounties you have with you (the body, or an old tag) that a precinct would pay for.</summary>
        public override int Badge => ReadyTags(out _);

        static readonly Color Blue = DeviceUI.Hex("#4a7dff"), Bg = DeviceUI.Hex("#04070f"), PanelBg = DeviceUI.Hex("#0a1020"),
                              Border = DeviceUI.Hex("#1f2f55"), TextMain = DeviceUI.Hex("#dde7ff"), TextDim = DeviceUI.Hex("#7586ad"),
                              Red = DeviceUI.Hex("#ff4d5e"), Amber = DeviceUI.Hex("#ffb648"), Green = DeviceUI.Hex("#41e0a0");

        RectTransform _left, _right, _status, _callRow;
        Text _where, _avail, _phase, _unit, _log, _precinctName, _precinctInfo, _tags;
        Image _progress;
        Button _callButton;
        readonly List<(Text name, Text act, Image hp)> _rows = new List<(Text, Text, Image)>();
        BackupPhase _shownPhase = (BackupPhase)(-1);
        int _shownOfficers = -1, _shownLog = -1, _shownButton = -1;
        float _nextRefresh;

        public override void OnOpen()
        {
            var header = DeviceUI.Img(Root, DeviceUI.Hex("#03060d"), null, "Header");
            header.rectTransform.TopStrip(0f, 92f);
            var badge = DeviceUI.Img(header.transform, Color.white, AppIcons.Get(AppGlyph.Shield, Blue), "Badge");
            badge.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(60f, 60f));
            var logo = DeviceUI.Text(header.transform, "CITY POLICE", DeviceFonts.Heavy, 32, TextMain, TextAnchor.MiddleLeft);
            logo.rectTransform.FillParent(118f, 0f, 0f, 16f);
            DeviceUI.AddGlow(logo, Blue, 0.5f);
            var tag = DeviceUI.Text(header.transform, DeviceUI.Track("EMERGENCY DISPATCH // CITY NETWORK"), DeviceFonts.Display, 10, TextDim, TextAnchor.LowerLeft);
            tag.rectTransform.FillParent(120f, 0f, 0f, 14f);
            _where = DeviceUI.Text(header.transform, "", DeviceFonts.BodyBold, 20, TextMain, TextAnchor.MiddleRight);
            _where.rectTransform.FillParent(0f, 0f, 44f, 0f);
            var line = DeviceUI.Img(header.transform, Blue.Alpha(0.5f), DeviceUI.GradientH, "Line");
            line.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1500f, 1f));

            var body = DeviceUI.Rect(Root, "Body").FillParent(0f, 92f, 0f, 0f);
            _left = DeviceUI.Rect(body, "Left");
            _left.anchorMin = Vector2.zero;
            _left.anchorMax = new Vector2(0.6f, 1f);
            _left.offsetMin = new Vector2(40f, 34f);
            _left.offsetMax = new Vector2(-12f, -26f);
            _right = DeviceUI.Rect(body, "Right");
            _right.anchorMin = new Vector2(0.6f, 0f);
            _right.anchorMax = Vector2.one;
            _right.offsetMin = new Vector2(12f, 34f);
            _right.offsetMax = new Vector2(-40f, -26f);

            BuildEmergency();
            BuildRadio();
            BuildPrecinct();
            BuildTips();
            PoliceDispatch.Changed += MarkDirty;
            Refresh(true);
        }

        public override void OnClose() => PoliceDispatch.Changed -= MarkDirty;

        public override void OnUpdate()
        {
            if (Time.unscaledTime >= _nextRefresh) Refresh(false);
        }

        void MarkDirty() => _nextRefresh = 0f;

        // ================================================================== layout

        RectTransform Card(RectTransform parent, string label, Color labelColor, out Image panel)
        {
            panel = DeviceUI.Panel(parent, PanelBg, Border, label, DeviceUI.Chamfer);
            var l = DeviceUI.Text(panel.transform, DeviceUI.Track(label), DeviceFonts.Display, 11, labelColor, TextAnchor.UpperLeft);
            l.rectTransform.FillParent(30f, 24f, 0f, 0f);
            return panel.rectTransform;
        }

        void BuildEmergency()
        {
            var card = Card(_left, "EMERGENCY", Red, out _);
            card.TopStrip(0f, 456f);
            var title = DeviceUI.Text(card, "Request backup", DeviceFonts.Display, 30, TextMain, TextAnchor.UpperLeft);
            title.rectTransform.FillParent(30f, 48f, 0f, 0f);
            var desc = DeviceUI.Text(card, "A patrol unit with two armed officers drives to you, covers you and opens fire on any bounty subject that's fighting you. Bosses fight back, so don't count on them to finish the job.",
                                     DeviceFonts.Body, 19, TextDim, TextAnchor.UpperLeft, true);
            desc.rectTransform.FillParent(30f, 96f, 30f, 0f);

            _callRow = DeviceUI.Rect(card, "Call");
            _callRow.TopStrip(170f, 62f, 30f, 30f);
            _avail = DeviceUI.Text(_callRow, "", DeviceFonts.Body, 19, TextDim, TextAnchor.MiddleLeft, true);
            _avail.rectTransform.FillParent(392f, 0f, 0f, 0f);

            _status = DeviceUI.Rect(card, "Status");
            _status.FillParent(30f, 254f, 30f, 24f);
        }

        void BuildCallButton(bool active, bool canCall)
        {
            if (_callButton != null) Object.Destroy(_callButton.gameObject);
            Button b;
            if (active)
                b = DeviceUI.Button(_callRow, DeviceUI.Track("CANCEL CALL"), ButtonLook.Outline(Amber, PanelBg), () => { PoliceDispatch.Cancel(); Refresh(true); }, DeviceFonts.Display, 14, "Call Button");
            else
            {
                var look = canCall ? ButtonLook.Solid(DeviceUI.Hex("#c8243a"), Color.white) : ButtonLook.Solid(DeviceUI.Hex("#2a1820"), DeviceUI.Hex("#8a6b74"));
                look.shape = DeviceUI.Chamfer;
                b = DeviceUI.Button(_callRow, DeviceUI.Track("REQUEST BACKUP"), look, Call, DeviceFonts.Display, 15, "Call Button");
            }
            ((RectTransform)b.transform).Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(360f, 62f));
            _callButton = b;
        }

        void Call()
        {
            if (PoliceDispatch.RequestBackup(out var msg))
            {
                DeviceSounds.Success();
                Device?.Toast(msg, Blue);
            }
            else
            {
                DeviceSounds.Deny();
                Device?.Toast(msg, Red);
            }
            Refresh(true);
        }

        void BuildStatus(PoliceBackupCall call)
        {
            DeviceUI.Clear(_status);
            _rows.Clear();
            _phase = DeviceUI.Text(_status, "", DeviceFonts.Display, 12, TextDim, TextAnchor.UpperLeft);
            _phase.rectTransform.TopStrip(0f, 22f);
            _unit = DeviceUI.Text(_status, "", DeviceFonts.BodyBold, 23, TextMain, TextAnchor.UpperLeft);
            _unit.rectTransform.TopStrip(26f, 30f);
            var track = DeviceUI.Img(_status, DeviceUI.Hex("#121b33"), null, "Progress");
            track.rectTransform.TopStrip(64f, 6f);
            _progress = DeviceUI.Img(track.transform, Blue, null, "Fill");
            _progress.rectTransform.anchorMin = Vector2.zero;
            _progress.rectTransform.anchorMax = new Vector2(0f, 1f);
            _progress.rectTransform.offsetMin = _progress.rectTransform.offsetMax = Vector2.zero;
            if (call == null) return;
            for (int i = 0; i < call.Officers.Count; i++)
            {
                float y = 88f + i * 46f;
                var n = DeviceUI.Text(_status, "", DeviceFonts.BodyBold, 19, TextMain, TextAnchor.UpperLeft);
                n.rectTransform.TopStrip(y, 24f, 0f, 0f);
                var a = DeviceUI.Text(_status, "", DeviceFonts.Body, 17, TextDim, TextAnchor.UpperLeft);
                a.rectTransform.TopStrip(y + 22f, 22f, 0f, 190f);
                var hpTrack = DeviceUI.Img(_status, DeviceUI.Hex("#121b33"), null, "Health");
                hpTrack.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -y - 8f), new Vector2(170f, 8f));
                var hp = DeviceUI.Img(hpTrack.transform, Green, null, "Fill");
                hp.rectTransform.anchorMin = Vector2.zero;
                hp.rectTransform.anchorMax = Vector2.one;
                hp.rectTransform.offsetMin = hp.rectTransform.offsetMax = Vector2.zero;
                _rows.Add((n, a, hp));
            }
        }

        void BuildRadio()
        {
            var card = Card(_left, "DISPATCH RADIO", Blue, out _);
            card.FillParent(0f, 474f, 0f, 0f);
            _log = DeviceUI.Text(card, "", DeviceFonts.Body, 18, TextMain, TextAnchor.LowerLeft, true);
            _log.rectTransform.FillParent(30f, 52f, 30f, 22f);
            _log.verticalOverflow = VerticalWrapMode.Truncate;
            _log.lineSpacing = 1.05f;
        }

        void BuildPrecinct()
        {
            var card = Card(_right, "NEAREST PRECINCT", Blue, out _);
            card.TopStrip(0f, 330f);
            _precinctName = DeviceUI.Text(card, "", DeviceFonts.Display, 24, TextMain, TextAnchor.UpperLeft, true);
            _precinctName.rectTransform.TopStrip(50f, 64f, 30f, 30f);
            _precinctInfo = DeviceUI.Text(card, "", DeviceFonts.Body, 19, TextDim, TextAnchor.UpperLeft, true);
            _precinctInfo.rectTransform.TopStrip(116f, 50f, 30f, 30f);
            var b = DeviceUI.Button(card, DeviceUI.Track("SET WAYPOINT"), ButtonLook.Outline(Blue, PanelBg), SetWaypoint, DeviceFonts.Display, 12, "Waypoint");
            ((RectTransform)b.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -176f), new Vector2(240f, 48f));
            _tags = DeviceUI.Text(card, "", DeviceFonts.Body, 19, TextMain, TextAnchor.UpperLeft, true);
            _tags.rectTransform.TopStrip(242f, 70f, 30f, 30f);
        }

        void BuildTips()
        {
            var card = Card(_right, "GOOD TO KNOW", TextDim, out _);
            card.FillParent(0f, 348f, 0f, 0f);
            var t = DeviceUI.Text(card,
                "• Officers only fire on bounty subjects in the fight, never on bystanders.\n" +
                "• Hurt officers go down and get back up when their unit leaves.\n" +
                "• A unit clears out once the area's quiet. Dispatch needs a couple of minutes before it can send another.\n" +
                "• If you go down, the EMTs are called automatically.",
                DeviceFonts.Body, 18, TextDim, TextAnchor.UpperLeft, true);
            t.rectTransform.FillParent(30f, 54f, 30f, 20f);
            t.lineSpacing = 1.1f;
        }

        // ================================================================== live data

        void Refresh(bool force)
        {
            _nextRefresh = Time.unscaledTime + 0.25f;
            var pc = CityPlayerController.Active;
            var pos = pc != null ? pc.transform.position : Vector3.zero;

            // Where am I
            if (pc != null && CityZones.HasLayout)
            {
                var z = CityZones.DefinitionAt(pos);
                _where.text = $"{z.displayName}  <color=#{ColorUtility.ToHtmlStringRGB(TextDim)}>·  clearance lvl {CityZones.LocalLevel}</color>";
            }
            else _where.text = "";

            // Call button
            var call = PoliceDispatch.Call;
            bool canCall = PoliceDispatch.CanRequest(out var why);
            bool active = call != null;
            int button = active ? 2 : canCall ? 1 : 0;
            if (force || button != _shownButton)
            {
                BuildCallButton(active, canCall);
                _shownButton = button;
            }
            _avail.text = active ? "Stay where you are if you can: they're coming to your position."
                : canCall ? "<color=#" + ColorUtility.ToHtmlStringRGB(Green) + ">Units available.</color> Response time under a minute."
                : why;

            // Status block
            var phase = call != null ? call.Phase : BackupPhase.None;
            int officers = call != null ? call.Officers.Count : 0;
            if (force || phase != _shownPhase || officers != _shownOfficers)
            {
                BuildStatus(call);
                _shownPhase = phase;
                _shownOfficers = officers;
            }
            UpdateStatus(call, pos);

            // Radio
            var log = PoliceDispatch.Log;
            if (force || PoliceDispatch.LogVersion != _shownLog)
            {
                _shownLog = PoliceDispatch.LogVersion;
                if (log.Count == 0) _log.text = $"<color=#{ColorUtility.ToHtmlStringRGB(TextDim)}>Channel quiet.</color>";
                else
                {
                    var sb = new System.Text.StringBuilder();
                    for (int i = Mathf.Max(0, log.Count - 7); i < log.Count; i++)
                    {
                        var (at, text, alert) = log[i];
                        if (sb.Length > 0) sb.Append('\n');
                        sb.Append($"<color=#{ColorUtility.ToHtmlStringRGB(TextDim)}>{at:HH:mm}</color>  ");
                        sb.Append(alert ? $"<color=#{ColorUtility.ToHtmlStringRGB(Red)}>{text}</color>" : text);
                    }
                    _log.text = sb.ToString();
                }
            }

            // Precinct and tags
            var f = pc != null ? CityFacilities.Nearest(FacilityKind.Police, pos) : null;
            if (f != null)
            {
                _precinctName.text = f.name;
                float d = Vector3.Distance(new Vector3(pos.x, 0f, pos.z), new Vector3(f.door.x, 0f, f.door.z));
                _precinctInfo.text = $"{f.ZoneName}  ·  {(d >= 1000f ? (d / 1000f).ToString("0.0") + " km" : Mathf.RoundToInt(d) + " m")} away. Bounties are paid at the front desk.";
            }
            else
            {
                _precinctName.text = "No precinct on the network";
                _precinctInfo.text = "Dispatch can't find a station near you.";
            }
            int n = ReadyTags(out long total);
            _tags.text = n > 0
                ? $"<color=#{ColorUtility.ToHtmlStringRGB(Green)}>{n} bount{(n == 1 ? "y" : "ies")} ready to turn in</color>  ·  {Bank.Format(total)}"
                : "No bounties to turn in right now. Bring a downed subject's body to the front desk.";
        }

        void UpdateStatus(PoliceBackupCall call, Vector3 pos)
        {
            if (_phase == null) return;
            if (call == null)
            {
                float cd = PoliceDispatch.CooldownLeft;
                _phase.text = DeviceUI.Track(cd > 0f ? "ALL UNITS BUSY" : "NO UNIT ASSIGNED");
                _phase.color = cd > 0f ? Amber : TextDim;
                _unit.text = cd > 0f ? "Next unit free in " + PoliceDispatch.Clock(cd) : "Dispatch is standing by.";
                _progress.rectTransform.anchorMax = new Vector2(cd > 0f ? 1f - cd / Mathf.Max(1f, PoliceDispatch.Cooldown) : 0f, 1f);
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
                    _phase.text = DeviceUI.Track("EN ROUTE  ·  LIGHTS AND SIREN");
                    _phase.color = Blue;
                    float d = call.Distance;
                    _unit.text = $"{call.Unit}  ·  {(d >= 0f ? Mathf.RoundToInt(d) + " m" : "")}  ·  ETA {Mathf.CeilToInt(call.Eta)}s";
                    _progress.rectTransform.anchorMax = new Vector2(Mathf.Lerp(0.05f, 1f, call.DriveProgress), 1f);
                    break;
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
                var o = call.Officers[i];
                var (name, act, hp) = _rows[i];
                name.text = o.Name;
                act.text = o.Gone ? "In the cruiser" : o.Activity;
                act.color = o.Down ? Red : TextDim;
                float f = Mathf.Clamp01(o.Health / PoliceOfficerUnit.MaxHealth);
                hp.rectTransform.anchorMax = new Vector2(f, 1f);
                hp.color = f > 0.5f ? Green : f > 0.2f ? Amber : Red;
            }
        }

        void SetWaypoint()
        {
            var pc = CityPlayerController.Active;
            var f = pc != null ? CityFacilities.Nearest(FacilityKind.Police, pc.transform.position) : null;
            if (f == null) { DeviceSounds.Deny(); Device?.Toast("No precinct found.", Red); return; }
            MapWaypoint.Set(f.curb.sqrMagnitude > 0.01f ? f.curb : f.door, f.name);
            Device?.Toast("Waypoint set: " + f.name, Blue);
        }

        /// <summary>
        /// Bounties you have with you for contracts a precinct would pay out (and what they're worth): the body (over
        /// your shoulder, on your bike, in the trunk of the car you're in) or an old tag in your bags.
        /// </summary>
        static int ReadyTags(out long total)
        {
            total = 0;
            int n = 0;
            if (NetAccounts.EnsureSignedIn() == null) return 0;
            foreach (var d in BountyManager.Catalog)
            {
                var st = BountyManager.StateOf(d);
                if ((st != ContractState.Active && st != ContractState.TargetDown) || (BountyManager.ProofCount(d) <= 0 && !BountyManager.BodySecured(d))) continue;
                n++;
                var rec = BountyManager.RecordOf(d);
                total += rec != null && rec.reward > 0 ? rec.reward : d.reward;
            }
            return n;
        }
    }
}
