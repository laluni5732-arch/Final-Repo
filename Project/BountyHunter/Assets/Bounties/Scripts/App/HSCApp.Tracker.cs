using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace Bounties
{
    public partial class HSCApp
    {
        sealed class Blip
        {
            public BountyDefinition def;
            public RectTransform rt;
            public Image dot;
            public Text label, row;
        }

        const float RadarRadius = 250f;
        static float _radarRange = 400f;
        RectTransform _radar, _sweep;
        Text _radarStatus;
        readonly List<Blip> _blips = new List<Blip>();

        void ClearTracker()
        {
            _radar = null;
            _sweep = null;
            _radarStatus = null;
            _blips.Clear();
        }

        void BuildTracker(RectTransform c)
        {
            HSCTheme.PageHeader(c, "HSC TELEMETRY // LIVE TRACKING", "TARGET TRACKER",
                "Live signals from your active contracts. The radar is heading-up: the top is the way you are facing. " +
                "Set a waypoint to put the subject's marker on your HUD.");

            var row = DeviceUI.Rect(c, "Tracker");
            row.Layout(640f);
            var hs = DeviceUI.HStack(row, 18f);
            hs.childForceExpandWidth = false;

            // ---------------- radar
            var rp = DeviceUI.Panel(row, HSCTheme.PanelDark, HSCTheme.Border, "Radar Panel");
            rp.Layout(-1f, 620f);
            var lab = HSCTheme.Label(rp.transform, "RADAR // HEADING UP");
            lab.rectTransform.FillParent(26f, 22f, 26f, 0f);
            _radarStatus = DeviceUI.Text(rp.transform, "", DeviceFonts.Display, 10, HSCTheme.Green, TextAnchor.UpperRight);
            _radarStatus.rectTransform.FillParent(26f, 22f, 26f, 0f);

            _radar = DeviceUI.Rect(rp.transform, "Radar").Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(RadarRadius * 2f, RadarRadius * 2f));
            DeviceUI.Img(_radar, DeviceUI.Hex("#061521"), DeviceUI.Circle, "Disc").rectTransform.FillParent();
            DeviceUI.Img(_radar, HSCTheme.Cyan.Alpha(0.08f), DeviceUI.Glow, "Glow").rectTransform.FillParent();
            for (int i = 1; i <= 4; i++)
            {
                float s = RadarRadius * 2f * i / 4f;
                var ring = DeviceUI.Img(_radar, HSCTheme.Cyan.Alpha(i == 4 ? 0.55f : 0.2f), DeviceUI.Ring, "Ring");
                ring.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(s, s));
            }
            var hx = DeviceUI.Img(_radar, HSCTheme.Cyan.Alpha(0.12f), null, "Cross H");
            hx.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(RadarRadius * 2f, 1f));
            var vy = DeviceUI.Img(_radar, HSCTheme.Cyan.Alpha(0.12f), null, "Cross V");
            vy.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1f, RadarRadius * 2f));

            _sweep = DeviceUI.Rect(_radar, "Sweep").Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4f, 4f));
            for (int k = 0; k < 8; k++)
            {
                var trail = DeviceUI.Img(_sweep, HSCTheme.Cyan.Alpha(0.5f * (1f - k / 8f)), DeviceUI.GradientV, "Sweep");
                trail.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(k == 0 ? 3f : 2f, RadarRadius - 4f));
                trail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, k * 2.2f);
            }

            var fwd = DeviceUI.Text(_radar, DeviceUI.Track("FWD"), DeviceFonts.Display, 10, HSCTheme.Cyan, TextAnchor.LowerCenter);
            fwd.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(100f, 18f));
            var you = DeviceUI.Img(_radar, HSCTheme.Ice, DeviceUI.Border2, "You");
            you.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 12f));
            you.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var arrow = DeviceUI.Img(_radar, HSCTheme.Ice, null, "Heading");
            arrow.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), new Vector2(0f, 9f), new Vector2(2f, 16f));

            var ranges = DeviceUI.Rect(rp.transform, "Ranges").Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(420f, 34f));
            var hr = DeviceUI.HStack(ranges, 10f, null, TextAnchor.MiddleCenter);
            hr.childForceExpandWidth = true;
            foreach (var (r, label) in new[] { (150f, "150 M"), (400f, "400 M"), (1000f, "1 KM") })
            {
                bool on = Mathf.Approximately(_radarRange, r);
                var b = DeviceUI.Button(ranges, DeviceUI.Track(label), on ? HSCTheme.Primary : HSCTheme.Ghost, () => { _radarRange = r; Rebuild(); }, DeviceFonts.Display, 10);
                b.Layout(-1f, -1f, 1f);
            }

            // ---------------- signals list
            var list = HSCTheme.AutoPanel(row, new RectOffset(28, 28, 22, 24), 14f, null, null, "Signals");
            list.Layout(-1f, ContentWidth - 638f, 1f);
            HSCTheme.Label(list, "ACTIVE SIGNALS");
            int n = 0;
            foreach (var def in BountyManager.Catalog)
            {
                var st = BountyManager.StateOf(def);
                if (st != ContractState.Active && st != ContractState.TargetDown) continue;
                n++;
                var blip = new Blip { def = def };
                blip.rt = DeviceUI.Rect(_radar, "Blip " + def.subjectName).Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 18f));
                var halo = DeviceUI.Img(blip.rt, HSCTheme.Red.Alpha(0.35f), DeviceUI.Glow, "Halo");
                halo.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f));
                blip.dot = DeviceUI.Img(blip.rt, HSCTheme.Red, DeviceUI.Circle, "Dot");
                blip.dot.rectTransform.FillParent();
                blip.label = DeviceUI.Text(blip.rt, "", DeviceFonts.Display, 10, HSCTheme.Ice, TextAnchor.LowerCenter);
                blip.label.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(240f, 18f));
                DeviceUI.Shadow(blip.label, 1.5f);

                var entry = HSCTheme.AutoPanel(list, new RectOffset(20, 20, 16, 16), 6f, HSCTheme.PanelDark, st == ContractState.TargetDown ? HSCTheme.Amber : HSCTheme.Border, "Signal " + def.subjectName);
                var title = DeviceUI.Text(entry, def.subjectName + "   <size=12><color=#" + HSCTheme.HexOf(HSCTheme.Cyan) + ">" + def.DisplayAlias.ToUpperInvariant() + "</color></size>",
                                          DeviceFonts.Display, 19, HSCTheme.Ice, TextAnchor.UpperLeft, true);
                title.Layout(28f);
                var state = DeviceUI.Text(entry, DeviceUI.Track(HSCTheme.StateText(st).ToUpperInvariant()), DeviceFonts.Display, 10, HSCTheme.StateColor(st), TextAnchor.UpperLeft);
                state.Layout(18f);
                blip.row = HSCTheme.Body(entry, "", 18, HSCTheme.Text);
                blip.row.Layout(-1f, -1f, -1f, -1f, 24f);
                var buttons = DeviceUI.Rect(entry, "Buttons");
                buttons.Layout(40f);
                var h = DeviceUI.HStack(buttons, 10f);
                h.childForceExpandWidth = false;
                bool tracking = Mgr.Tracked == def;
                var d = def;
                var w = DeviceUI.Button(buttons, DeviceUI.Track(tracking ? "WAYPOINT ON" : "SET WAYPOINT"), tracking ? HSCTheme.Primary : HSCTheme.Ghost,
                    () => Mgr.Tracked = tracking ? null : d, DeviceFonts.Display, 10);
                w.Layout(-1f, 190f);
                if (BountyManager.AwaitingTurnIn(def))
                {
                    var up = DeviceUI.Button(buttons, DeviceUI.Track("ROUTE TO POLICE"), HSCTheme.Solid(HSCTheme.Green), () => RouteToStation(null), DeviceFonts.Display, 10);
                    up.Layout(-1f, 180f);
                }
                var cf = DeviceUI.Button(buttons, DeviceUI.Track("CASE FILE"), HSCTheme.Ghost, () => OpenCase(d), DeviceFonts.Display, 10);
                cf.Layout(-1f, 140f);
                _blips.Add(blip);
            }
            if (n == 0)
            {
                HSCTheme.Body(list, "No active contracts. Accept a warrant on the wanted board and HSC will start tracking the subject.", 19);
                var line = DeviceUI.Rect(list, "Buttons");
                line.Layout(46f);
                DeviceUI.HStack(line);
                var b = DeviceUI.Button(line, DeviceUI.Track("OPEN WANTED BOARD"), HSCTheme.Danger, () => Show(Page.Wanted), DeviceFonts.Display, 12);
                b.Layout(-1f, 280f);
            }
            UpdateTracker();
        }

        void UpdateTracker()
        {
            if (_radar == null) return;
            if (_sweep != null) _sweep.localRotation = Quaternion.Euler(0f, 0f, -Time.unscaledTime * 120f);
            var pc = CityPlayerController.Active;
            var mgr = Mgr;
            if (pc == null || mgr == null)
            {
                if (_radarStatus != null) { _radarStatus.text = DeviceUI.Track("NO SIGNAL"); _radarStatus.color = HSCTheme.RedText; }
                foreach (var b in _blips) b.rt.gameObject.SetActive(false);
                return;
            }
            if (_radarStatus != null)
            {
                _radarStatus.text = DeviceUI.Track(_blips.Count > 0 ? "SIGNAL LOCK" : "SCANNING") + "    " + DeviceUI.Track("RANGE " + (_radarRange >= 1000f ? "1 KM" : _radarRange + " M"));
                _radarStatus.color = _blips.Count > 0 ? HSCTheme.Green : HSCTheme.Cyan;
            }
            var view = pc.playerCamera != null ? pc.playerCamera.transform : pc.transform;
            float yaw = view.eulerAngles.y;
            var toLocal = Quaternion.Euler(0f, -yaw, 0f);
            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 6f);
            foreach (var b in _blips)
            {
                if (!mgr.TrackPosition(b.def, out var pos, out BountyManager.TrackKind kind))
                {
                    b.rt.gameObject.SetActive(false);
                    if (b.row != null) b.row.text = "Signal lost.";
                    continue;
                }
                b.rt.gameObject.SetActive(true);
                var rel = pos - pc.transform.position;
                var local = toLocal * new Vector3(rel.x, 0f, rel.z);
                var ui = new Vector2(local.x, local.z) * (RadarRadius / _radarRange);
                bool edge = ui.magnitude > RadarRadius - 10f;
                if (edge) ui = ui.normalized * (RadarRadius - 10f);
                b.rt.anchoredPosition = ui;
                bool proof = kind != BountyManager.TrackKind.Subject;
                var col = proof ? HSCTheme.Amber : HSCTheme.Red;
                b.dot.color = col.Alpha(edge ? 0.55f : pulse);
                float flat = new Vector2(rel.x, rel.z).magnitude;
                string tag = kind == BountyManager.TrackKind.Station ? "POLICE" : kind == BountyManager.TrackKind.Body ? "BODY" : b.def.subjectName.ToUpperInvariant();
                b.label.text = DeviceUI.Track(tag) + "  " + Mathf.RoundToInt(flat) + " M";
                if (b.row != null)
                {
                    string dir = Compass(Mathf.Atan2(rel.x, rel.z) * Mathf.Rad2Deg);
                    string elev = Mathf.Abs(rel.y) > 4f ? $"   //   elevation {(rel.y > 0 ? "+" : "")}{Mathf.RoundToInt(rel.y)} m" : "";
                    string what = kind == BountyManager.TrackKind.Station ? "You have the body. Nearest police station"
                        : kind == BountyManager.TrackKind.Body ? BodyWhere(b.def) : "Subject";
                    b.row.text = $"{what}: <color=#{HSCTheme.HexOf(HSCTheme.Ice)}>{Mathf.RoundToInt(flat)} m {dir}</color>{elev}";
                }
            }
        }

        /// <summary>Where a downed subject's body is, for the tracker row.</summary>
        static string BodyWhere(BountyDefinition def)
        {
            var body = BountyBody.Find(def);
            if (body == null) return "Body";
            switch (body.Mode)
            {
                case BodyMode.Trunk: return "Body in a car's trunk";
                case BodyMode.Carried:
                case BodyMode.Bike:
                    string who = BountyBody.PlayerName != null ? BountyBody.PlayerName(body.Carrier) : null;
                    return "Body carried by " + (string.IsNullOrEmpty(who) ? "a crewmate" : who);
                default: return "Body on the ground";
            }
        }

        static string Compass(float degrees)
        {
            string[] names = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };
            int i = Mathf.RoundToInt(((degrees % 360f) + 360f) % 360f / 45f) % 8;
            return names[i];
        }
    }
}
