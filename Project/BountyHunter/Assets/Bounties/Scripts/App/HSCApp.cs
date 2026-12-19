using System;
using Devices;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Bounties
{
    /// <summary>
    /// HSC - Human Systems Check: the bounty network app (laptop and armband hologram), styled after the HSC website.
    /// No login: your HSC ID is your Steam ID and you're signed in automatically. Home dashboard, wanted bounty board (portrait → 3D scan, red bounty → case
    /// file), contracts (bodies turned in at police stations) and payouts, the target tracker radar, and customer service.
    /// Pages live in HSCApp.Pages.cs, HSCApp.Tracker.cs and HSCApp.Support.cs.
    /// </summary>
    public partial class HSCApp : DeviceApp
    {
        public override string Name => "HSC";
        public override AppGlyph Glyph => AppGlyph.Target;
        public override Color AccentColor => DeviceUI.Hex("#2b8fc4");
        public override int Order => 0;
        public override Color BackgroundColor => HSCTheme.Bg;

        public enum Page { Home, Wanted, Contracts, Tracker, Support, CaseFile }

        static readonly (Page page, string label)[] Tabs =
        {
            (Page.Home, "HOME"), (Page.Wanted, "WANTED BOARD"), (Page.Contracts, "CONTRACTS"),
            (Page.Tracker, "TRACKER"), (Page.Support, "CUSTOMER SERVICE"),
        };

        Page _page = Page.Home;
        BountyDefinition _case;
        RectTransform _header, _headerRight, _nav, _pageHost, _modal;
        bool _dirty;
        float _areaWidth = 1700f;

        static BountyManager Mgr => BountyManager.Instance;

        // ================================================================== lifecycle

        public override void OnOpen()
        {
            NetAccounts.EnsureSignedIn();   // your Steam ID is your HSC ID: nothing to sign up for
            _ = BountyManager.Instance;
            var size = Device != null ? Device.AppAreaSize : Vector2.zero;
            _areaWidth = size.x > 400f ? size.x : (RunningOn == DeviceKind.Armband ? 1602f : 1736f);
            BuildHeader();
            _pageHost = DeviceUI.Rect(Root, "Page").FillParent(0f, 186f, 0f, 0f);
            NetAccounts.SessionChanged += OnSession;
            NetAccounts.DataChanged += MarkDirty;
            BountyManager.Changed += MarkDirty;
            if (!string.IsNullOrEmpty(LaunchArgument) && Enum.TryParse(LaunchArgument, true, out Page p)) _page = p;
            else if (RunningOn == DeviceKind.Armband && BountyManager.ActiveContractCount > 0) _page = Page.Tracker;
            Rebuild();
        }

        public override void OnClose()
        {
            NetAccounts.SessionChanged -= OnSession;
            NetAccounts.DataChanged -= MarkDirty;
            BountyManager.Changed -= MarkDirty;
            CloseModal();
        }

        public override bool OnBack()
        {
            if (_modal != null) { CloseModal(); return true; }
            if (!NetAccounts.LoggedIn) return false;
            if (_page == Page.CaseFile) { Show(Page.Wanted); return true; }
            if (_page != Page.Home) { Show(Page.Home); return true; }
            return false;
        }

        public override void OnUpdate()
        {
            if (_dirty && _modal == null && !SupportFormBusy) { _dirty = false; Rebuild(); }
            if (_page == Page.Tracker) UpdateTracker();
            UpdateScan();
        }

        void MarkDirty() => _dirty = true;

        void OnSession()
        {
            if (!NetAccounts.LoggedIn) _page = Page.Home;
            CloseModal();
            _dirty = false;
            Rebuild();
        }

        public void Show(Page page)
        {
            _page = page;
            CloseModal();
            _dirty = false;
            Rebuild();
        }

        void OpenCase(BountyDefinition def)
        {
            _case = def;
            Show(Page.CaseFile);
        }

        void Toast(string msg, Color c) => Device?.Toast(msg, c);

        // ================================================================== header & nav

        void BuildHeader()
        {
            _header = DeviceUI.Rect(Root, "Header").TopStrip(0f, 128f);
            var glow = DeviceUI.Img(_header, HSCTheme.Cyan.Alpha(0.045f), DeviceUI.GradientV, "Glow");
            glow.rectTransform.FillParent();
            var left = DeviceUI.Text(_header, DeviceUI.Track("CIVIL PROTECTION // ACTIVE NETWORK"), DeviceFonts.Display, 12, DeviceUI.Hex("#5ea8c9"), TextAnchor.UpperLeft);
            left.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -26f), new Vector2(700f, 20f));
            var logo = DeviceUI.Text(_header, "HSC", DeviceFonts.Heavy, 70, HSCTheme.Title, TextAnchor.UpperCenter);
            logo.rectTransform.TopStrip(6f, 86f);
            DeviceUI.AddGlow(logo, HSCTheme.Cyan, 1.2f);
            var sub = DeviceUI.Text(_header, DeviceUI.Track("HUMAN SYSTEMS CHECK"), DeviceFonts.Display, 16, HSCTheme.Ice, TextAnchor.UpperCenter);
            sub.rectTransform.TopStrip(90f, 24f);
            var line = DeviceUI.Img(_header, HSCTheme.Cyan.Alpha(0.55f), DeviceUI.GradientH, "Line");
            line.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1100f, 1f));
            _headerRight = DeviceUI.Rect(_header, "Right").Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -14f), new Vector2(380f, 100f));
        }

        void RefreshHeaderRight()
        {
            DeviceUI.Clear(_headerRight);
            var acc = NetAccounts.Current;
            if (acc == null) return;
            var id = DeviceUI.Text(_headerRight, DeviceUI.Track("HSC ID") + "   <color=#" + HSCTheme.HexOf(HSCTheme.Ice) + ">" + acc.username + "</color>",
                                   DeviceFonts.Display, 10, HSCTheme.Dim, TextAnchor.UpperRight);
            id.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -18f), new Vector2(380f, 18f));
            var who = DeviceUI.Text(_headerRight, DeviceUI.Track("HUNTER") + "   <color=#" + HSCTheme.HexOf(HSCTheme.Ice) + ">" + acc.displayName.ToUpperInvariant() + "</color>",
                                    DeviceFonts.Display, 10, HSCTheme.Dim, TextAnchor.UpperRight);
            who.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -42f), new Vector2(380f, 18f));
            var bal = DeviceUI.Text(_headerRight, Bank.Format(acc.balance), DeviceFonts.Display, 15, HSCTheme.Green, TextAnchor.UpperRight);
            bal.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -62f), new Vector2(380f, 22f));
        }

        void BuildNav()
        {
            if (_nav != null) { _nav.gameObject.SetActive(false); UnityEngine.Object.Destroy(_nav.gameObject); }
            _nav = DeviceUI.Rect(Root, "Nav").TopStrip(128f, 58f);
            DeviceUI.Img(_nav, HSCTheme.BgDeep, null, "Bg").rectTransform.FillParent();
            var top = DeviceUI.Img(_nav, DeviceUI.Hex("#11283a"), null, "Top");
            top.rectTransform.TopStrip(0f, 1f);
            var bottom = DeviceUI.Img(_nav, DeviceUI.Hex("#11283a"), null, "Bottom");
            bottom.rectTransform.anchorMin = Vector2.zero;
            bottom.rectTransform.anchorMax = new Vector2(1f, 0f);
            bottom.rectTransform.sizeDelta = new Vector2(0f, 1f);
            bottom.rectTransform.pivot = new Vector2(0.5f, 0f);

            float tabW = Mathf.Min(232f, (_areaWidth - 120f) / Tabs.Length - 16f);
            var row = DeviceUI.Rect(_nav, "Tabs").Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                                                         new Vector2(Tabs.Length * (tabW + 16f), 40f));
            var h = DeviceUI.HStack(row, 16f, null, TextAnchor.MiddleCenter);
            h.childForceExpandHeight = true;
            Page active = _page == Page.CaseFile ? Page.Wanted : _page;
            for (int i = 0; i < Tabs.Length; i++)
            {
                var (page, label) = Tabs[i];
                bool on = page == active;
                var tab = DeviceUI.Rect(row, "Tab " + label);
                tab.Layout(-1f, tabW);
                Image hoverTarget;
                if (on)
                {
                    hoverTarget = DeviceUI.Img(tab, DeviceUI.Hex("#0d2a3d"), DeviceUI.Chamfer, "Fill");
                    hoverTarget.rectTransform.FillParent();
                    DeviceUI.Img(tab, HSCTheme.Cyan, DeviceUI.ChamferBorder, "Edge").rectTransform.FillParent();
                }
                else
                {
                    hoverTarget = DeviceUI.Img(tab, HSCTheme.BgDeep, null, "Fill");
                    hoverTarget.rectTransform.FillParent(8f, 0f, 8f, 0f);
                    var t1 = DeviceUI.Img(tab, DeviceUI.Hex("#1f4864"), null, "Line Top");
                    t1.rectTransform.TopStrip(0f, 1f, 8f, 8f);
                    var b1 = DeviceUI.Img(tab, DeviceUI.Hex("#1f4864"), null, "Line Bottom");
                    b1.rectTransform.TopStrip(39f, 1f, 8f, 8f);
                }
                string num = (i + 1).ToString("00").Replace('0', 'Ø');
                var t = DeviceUI.Text(tab, $"<size=11><color=#{HSCTheme.HexOf(on ? HSCTheme.Cyan : HSCTheme.Dim)}>{num}</color></size>   {label}",
                                      DeviceFonts.Display, 14, on ? HSCTheme.Ice : HSCTheme.Text, TextAnchor.MiddleCenter);
                t.rectTransform.FillParent();
                var p = page;
                DeviceUI.Clickable(tab, () => Show(p), hoverTarget, hoverTarget.color, on ? DeviceUI.Hex("#123650") : DeviceUI.Hex("#0b1b28"));
            }
        }

        // ================================================================== pages

        void Rebuild()
        {
            if (Root == null) return;
            // Signed out (by leaving a game): sign straight back in as yourself; the sign-in rebuilds the app.
            if (!NetAccounts.LoggedIn && NetAccounts.EnsureSignedIn() != null && NetAccounts.LoggedIn) { Rebuild(); return; }
            ClearTracker();
            RefreshHeaderRight();
            DeviceUI.Clear(_pageHost);
            _pageHost.FillParent(0f, 186f, 0f, 0f);
            BuildNav();

            float pad = Mathf.Max(44f, (_areaWidth - 1340f) * 0.5f);
            var scroll = DeviceUI.Scroll(_pageHost, out var content, 18f, new RectOffset((int)pad, (int)pad, 26, 46), HSCTheme.CyanDim);
            ((RectTransform)scroll.transform).FillParent();
            ContentWidth = _areaWidth - pad * 2f - 12f;
            switch (_page)
            {
                case Page.Home: BuildHome(content); break;
                case Page.Wanted: BuildWanted(content); break;
                case Page.CaseFile:
                    if (_case == null) BuildWanted(content);
                    else BuildCaseFile(content, _case);
                    break;
                case Page.Contracts: BuildContracts(content); break;
                case Page.Tracker: BuildTracker(content); break;
                case Page.Support: BuildSupport(content); break;
            }
        }

        float ContentWidth { get; set; } = 1300f;

        // ================================================================== 3D scan modal

        BountyStudio.Scan _scan;
        RawImage _scanImage;
        RectTransform _scanLine;
        float _drag;

        void OpenScan(BountyDefinition def)
        {
            CloseModal();
            _modal = DeviceUI.Rect(Root, "Scan Modal").FillParent();
            DeviceUI.Img(_modal, new Color(0.01f, 0.02f, 0.035f, 0.96f), null, "Dim", true).rectTransform.FillParent();
            var panel = DeviceUI.Panel(_modal, HSCTheme.PanelDark, HSCTheme.BorderBright, "Panel");
            panel.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(1240f, 800f));
            var pt = panel.transform;

            // Viewer
            var viewer = DeviceUI.Rect(pt, "Viewer").Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(34f, 0f), new Vector2(580f, 730f));
            DeviceUI.Img(viewer, DeviceUI.Hex("#050d15"), null, "Bg").rectTransform.FillParent();
            var floorGlow = DeviceUI.Img(viewer, HSCTheme.Cyan.Alpha(0.12f), DeviceUI.Glow, "Floor Glow");
            floorGlow.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(520f, 120f));
            for (int i = 1; i < 10; i++)
            {
                var g = DeviceUI.Img(viewer, HSCTheme.Cyan.Alpha(0.05f), null, "Grid");
                g.rectTransform.anchorMin = new Vector2(0f, i / 10f);
                g.rectTransform.anchorMax = new Vector2(1f, i / 10f);
                g.rectTransform.sizeDelta = new Vector2(0f, 1f);
            }
            _scan = BountyStudio.BeginScan(def, 560, 700);
            _scanImage = DeviceUI.Rect(viewer, "Render").gameObject.AddComponent<RawImage>();
            _scanImage.rectTransform.FillParent(10f, 15f, 10f, 15f);
            _scanImage.texture = _scan != null ? _scan.Texture : BountyStudio.Portrait(def);
            _scanImage.raycastTarget = true;
            var drag = _scanImage.gameObject.AddComponent<DragArea>();
            drag.Dragged += dx => _drag += dx * 0.35f;
            _scanLine = DeviceUI.Img(viewer, HSCTheme.Cyan.Alpha(0.7f), DeviceUI.GradientH, "Scan Line").rectTransform;
            _scanLine.anchorMin = new Vector2(0f, 0f);
            _scanLine.anchorMax = new Vector2(1f, 0f);
            _scanLine.sizeDelta = new Vector2(0f, 2f);
            Corners(viewer, HSCTheme.Cyan);
            var tag = DeviceUI.Text(viewer, DeviceUI.Track("BIOMETRIC SCAN // 3D"), DeviceFonts.Display, 11, HSCTheme.Cyan, TextAnchor.UpperLeft);
            tag.rectTransform.FillParent(22f, 18f, 0f, 0f);
            var hint = DeviceUI.Text(viewer, DeviceUI.Track("DRAG TO ROTATE"), DeviceFonts.Display, 10, HSCTheme.Dim, TextAnchor.LowerCenter);
            hint.rectTransform.FillParent(0f, 0f, 0f, 16f);

            // Info
            var info = DeviceUI.Rect(pt, "Info");
            info.FillParent(650f, 40f, 40f, 40f);
            var v = DeviceUI.VStack(info, 10f);
            v.childForceExpandHeight = false;
            HSCTheme.Label(info, "WANTED // CASE " + def.caseNumber, HSCTheme.Red);
            var name = DeviceUI.Text(info, def.subjectName, DeviceFonts.Display, 34, HSCTheme.Ice, TextAnchor.UpperLeft, true);
            name.Layout(48f);
            var alias = DeviceUI.Text(info, "ALIAS: " + def.DisplayAlias, DeviceFonts.Display, 13, HSCTheme.Cyan, TextAnchor.UpperLeft);
            alias.Layout(24f);
            HSCTheme.Divider(info);
            Fact(info, "MATCH CONFIDENCE", (96.5f + (def.Id.GetHashCode() & 31) / 10f).ToString("0.0") + " %");
            Fact(info, "HEIGHT", def.height.ToString("0.00") + " m");
            Fact(info, "CLASSIFICATION", def.classification);
            Fact(info, "THREAT LEVEL", def.threat.ToString().ToUpperInvariant(), BountyDefinition.ThreatColor(def.threat));
            Fact(info, "WANTED BOUNTY", Bank.Format(def.reward), HSCTheme.RedText);
            HSCTheme.Divider(info);
            HSCTheme.Label(info, "KNOWN ABILITIES").Layout(20f);
            foreach (var a in def.abilities)
            {
                if (a == null) continue;
                var t = DeviceUI.Text(info, $"<color=#{HSCTheme.HexOf(a.color)}>{a.abilityName.ToUpperInvariant()}</color>", DeviceFonts.Display, 14, HSCTheme.Ice, TextAnchor.UpperLeft);
                t.Layout(22f);
            }
            var spacer = DeviceUI.Rect(info, "Spacer");
            spacer.Layout(-1f, -1f, -1f, 1f);
            var buttons = DeviceUI.Rect(info, "Buttons");
            buttons.Layout(50f);
            DeviceUI.HStack(buttons, 14f);
            var open = DeviceUI.Button(buttons, DeviceUI.Track("OPEN CASE FILE"), HSCTheme.Danger, () => OpenCase(def), DeviceFonts.Display, 12);
            open.Layout(-1f, 260f);
            var close = DeviceUI.Button(buttons, DeviceUI.Track("CLOSE"), HSCTheme.Ghost, CloseModal, DeviceFonts.Display, 12);
            close.Layout(-1f, 160f);
        }

        static void Fact(Transform parent, string label, string value, Color? color = null)
        {
            var row = DeviceUI.Rect(parent, label);
            row.Layout(26f);
            var l = DeviceUI.Text(row, DeviceUI.Track(label), DeviceFonts.Display, 10, HSCTheme.Dim, TextAnchor.MiddleLeft);
            l.rectTransform.FillParent();
            var v = DeviceUI.Text(row, value, DeviceFonts.BodyBold, 18, color ?? HSCTheme.Ice, TextAnchor.MiddleRight);
            v.rectTransform.FillParent();
        }

        static void Corners(RectTransform rt, Color c)
        {
            for (int i = 0; i < 4; i++)
            {
                var a = new Vector2(i % 2, i / 2);
                var h = DeviceUI.Img(rt, c, null, "Corner H");
                h.rectTransform.Anchor(a, a, Vector2.zero, new Vector2(34f, 2f));
                var v = DeviceUI.Img(rt, c, null, "Corner V");
                v.rectTransform.Anchor(a, a, Vector2.zero, new Vector2(2f, 34f));
            }
        }

        void UpdateScan()
        {
            if (_scan == null) return;
            _scan.Update(24f, _drag);
            _drag = 0f;
            if (_scanLine != null)
            {
                float t = Mathf.PingPong(Time.unscaledTime * 0.35f, 1f);
                _scanLine.anchorMin = new Vector2(0f, t);
                _scanLine.anchorMax = new Vector2(1f, t);
            }
        }

        void CloseModal()
        {
            _scan?.Dispose();
            _scan = null;
            _scanImage = null;
            _scanLine = null;
            if (_modal != null)
            {
                _modal.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(_modal.gameObject);
                _modal = null;
            }
        }
    }

    /// <summary>Reports horizontal mouse drags (used to spin the 3D scan).</summary>
    public class DragArea : MonoBehaviour, IDragHandler, IBeginDragHandler
    {
        public event Action<float> Dragged;
        public void OnBeginDrag(PointerEventData e) { }
        public void OnDrag(PointerEventData e) => Dragged?.Invoke(-e.delta.x);
    }
}
