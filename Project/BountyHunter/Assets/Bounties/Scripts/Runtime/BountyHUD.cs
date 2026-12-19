using System.Text;
using CyberpunkCity;
using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace Bounties
{
    /// <summary>
    /// In-game HUD for bounties: a waypoint marker on the tracked target (its body once it is down, the nearest police station while you have the body), and a
    /// boss health bar with ability call-outs while you fight a target. Added next to the <see cref="BountyManager"/>.
    /// </summary>
    public class BountyHUD : MonoBehaviour
    {
        /// <summary>A story boss (not on the HSC board) whose health bar shows while it's fighting you.</summary>
        public static BountyTarget Featured;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetFeatured() => Featured = null;

        static readonly Color Red = DeviceUI.Hex("#ff3b4f"), Ice = DeviceUI.Hex("#e6f7ff"), Cyan = DeviceUI.Hex("#7fd4f5"), Amber = DeviceUI.Hex("#ffb547");

        Canvas _canvas;
        RectTransform _root, _wp, _wpArrow, _bossFill, _bossGhost;
        Image _wpDiamond;
        Text _wpName, _wpDist, _bossCase, _bossName, _bossStatus, _callout;
        CanvasGroup _bossGroup, _calloutGroup;
        BountyManager _mgr;
        BountyTarget _shown;
        float _ghost = 1f, _calloutT;
        readonly StringBuilder _sb = new StringBuilder();

        void Awake()
        {
            _mgr = GetComponent<BountyManager>();
            var go = new GameObject("Bounty HUD", typeof(RectTransform)) { layer = 5 };
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 45;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            GameHUD.UIAccess.MarkHud(scaler);   // HUD Size scales it
            _root = (RectTransform)go.transform;
            BuildWaypoint();
            BuildBossBar();
            BountyTarget.Announced += OnAnnounce;
        }

        void OnDestroy() => BountyTarget.Announced -= OnAnnounce;

        void BuildWaypoint()
        {
            _wp = DeviceUI.Rect(_root, "Waypoint").Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
            _wpDiamond = DeviceUI.Img(_wp, Red, DeviceUI.Border2, "Diamond");
            _wpDiamond.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 18f));
            _wpDiamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var dot = DeviceUI.Img(_wpDiamond.transform, Red, null, "Dot");
            dot.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f));
            _wpArrow = DeviceUI.Rect(_wp, "Arrow").Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 60f));
            var tip = DeviceUI.Img(_wpArrow, Red, null, "Tip");
            tip.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 12f));
            tip.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            _wpName = DeviceUI.Text(_wp, "", DeviceFonts.Display, 12, Ice, TextAnchor.LowerCenter);
            _wpName.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(400f, 20f));
            DeviceUI.Shadow(_wpName, 1.5f);
            _wpDist = DeviceUI.Text(_wp, "", DeviceFonts.Display, 12, Red, TextAnchor.UpperCenter);
            _wpDist.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(300f, 20f));
            DeviceUI.Shadow(_wpDist, 1.5f);
        }

        void BuildBossBar()
        {
            var boss = DeviceUI.Rect(_root, "Boss Bar").Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(700f, 130f));   // under the compass strip
            _bossGroup = boss.gameObject.AddComponent<CanvasGroup>();
            _bossGroup.alpha = 0f;
            _bossCase = DeviceUI.Text(boss, "", DeviceFonts.Display, 11, Red, TextAnchor.UpperCenter);
            _bossCase.rectTransform.TopStrip(0f, 18f);
            DeviceUI.Shadow(_bossCase, 1.5f);
            _bossName = DeviceUI.Text(boss, "", DeviceFonts.Display, 22, Ice, TextAnchor.UpperCenter);
            _bossName.rectTransform.TopStrip(20f, 30f);
            DeviceUI.Shadow(_bossName, 2f);

            var bar = DeviceUI.Img(boss, DeviceUI.Hex("#14060a"), null, "Bar");
            bar.rectTransform.TopStrip(56f, 14f, 30f, 30f);
            _bossGhost = DeviceUI.Img(bar.transform, new Color(1f, 0.85f, 0.85f), null, "Ghost").rectTransform;
            _bossGhost.FillParent(2f, 2f, 2f, 2f);
            _bossFill = DeviceUI.Img(bar.transform, Red, null, "Fill").rectTransform;
            _bossFill.FillParent(2f, 2f, 2f, 2f);
            var shine = DeviceUI.Img(_bossFill, new Color(1f, 1f, 1f, 0.25f), DeviceUI.GradientV, "Shine");
            shine.rectTransform.FillParent();
            for (int i = 1; i < 4; i++)
            {
                var tick = DeviceUI.Img(bar.transform, new Color(0f, 0f, 0f, 0.8f), null, "Tick");
                tick.rectTransform.anchorMin = new Vector2(i / 4f, 0f);
                tick.rectTransform.anchorMax = new Vector2(i / 4f, 1f);
                tick.rectTransform.sizeDelta = new Vector2(2f, 0f);
            }
            var frame = DeviceUI.Img(bar.transform, Red.Alpha(0.9f), DeviceUI.Border, "Frame");
            frame.rectTransform.FillParent();

            _bossStatus = DeviceUI.Text(boss, "", DeviceFonts.Display, 11, Cyan, TextAnchor.UpperCenter);
            _bossStatus.rectTransform.TopStrip(76f, 18f);
            DeviceUI.Shadow(_bossStatus, 1.5f);
            _callout = DeviceUI.Text(boss, "", DeviceFonts.Heavy, 26, Red, TextAnchor.UpperCenter);
            _callout.rectTransform.TopStrip(98f, 34f);
            DeviceUI.AddGlow(_callout, Red, 0.8f);
            _calloutGroup = _callout.gameObject.AddComponent<CanvasGroup>();
            _calloutGroup.alpha = 0f;
        }

        void OnAnnounce(BountyTarget t, string text)
        {
            if (t != _shown && _shown != null) return;
            _callout.text = DeviceUI.Track(text.ToUpperInvariant());
            _callout.color = Red;
            _calloutT = 1.8f;
        }

        void LateUpdate()
        {
            var pc = CityPlayerController.Active;
            bool hide = DeviceScreen.IsOpen || pc == null || pc.playerCamera == null || _mgr == null;
            _canvas.enabled = !hide;
            if (hide) return;
            float dt = Time.unscaledDeltaTime;
            UpdateWaypoint(pc);
            UpdateBoss(pc, dt);
        }

        void UpdateWaypoint(CityPlayerController pc)
        {
            var def = _mgr.TrackedNow;
            if (def == null || !_mgr.TrackPosition(def, out var pos, out BountyManager.TrackKind kind) ||
                (kind == BountyManager.TrackKind.Station && GameHUD.MapWaypoint.Active && (GameHUD.MapWaypoint.Position - pos).sqrMagnitude < 30f * 30f))
            {
                // (Carrying a body to the station the map waypoint is already on: one marker is enough.)
                _wp.gameObject.SetActive(false);
                return;
            }
            bool proof = kind != BountyManager.TrackKind.Subject;
            _wp.gameObject.SetActive(true);
            var cam = pc.playerCamera;
            var sp = cam.WorldToScreenPoint(pos);
            bool behind = sp.z < 0f;
            if (behind) sp = new Vector3(Screen.width - sp.x, Screen.height - sp.y, -sp.z);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, sp, null, out var local);
            var half = _root.rect.size * 0.5f - new Vector2(60f, 60f);
            bool off = behind || Mathf.Abs(local.x) > half.x || Mathf.Abs(local.y) > half.y;
            if (off)
            {
                var dir = local.sqrMagnitude > 1f ? local.normalized : Vector2.down;
                float k = Mathf.Min(half.x / Mathf.Max(0.001f, Mathf.Abs(dir.x)), half.y / Mathf.Max(0.001f, Mathf.Abs(dir.y)));
                local = dir * k;
                _wpArrow.gameObject.SetActive(true);
                _wpArrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
            }
            else _wpArrow.gameObject.SetActive(false);
            _wp.anchoredPosition = local;

            var color = proof ? Amber : Red;
            _wpDiamond.color = color;
            _wpDist.color = color;
            var flat = pos - pc.transform.position;
            float dist = flat.magnitude;
            string who = def.subjectName.ToUpperInvariant();
            _wpName.text = DeviceUI.Track(kind == BountyManager.TrackKind.Station ? "POLICE STATION  //  TURN IN " + who
                : kind == BountyManager.TrackKind.Body ? "BODY: " + who : who);
            _wpDist.text = dist >= 1000f ? (dist / 1000f).ToString("0.0") + " KM" : Mathf.RoundToInt(dist) + " M";
        }

        void UpdateBoss(CityPlayerController pc, float dt)
        {
            BountyTarget best = null;
            float bestD = 60f;
            foreach (var def in BountyManager.Catalog)
            {
                var t = _mgr.LiveTarget(def);
                if (t == null || !t.IsAlive || !t.Engaged) continue;
                float d = Vector3.Distance(t.transform.position, pc.transform.position);
                if (d < bestD) { best = t; bestD = d; }
            }
            // A story boss (not on the board) shows its bar while it's in the fight.
            if (Featured != null && Featured.IsAlive && Featured.Engaged) best = Featured;
            if (best != _shown)
            {
                _shown = best;
                if (best != null) _ghost = best.HealthFraction;
            }
            _bossGroup.alpha = Mathf.MoveTowards(_bossGroup.alpha, best != null ? 1f : 0f, dt * 4f);
            _calloutT -= dt;
            _calloutGroup.alpha = Mathf.Clamp01(_calloutT / 0.4f);
            if (best == null) return;

            var def2 = best.Definition;
            int crew = best.ScaledForHunters;
            _bossCase.text = def2.storyEncounter ? DeviceUI.Track(def2.classification.ToUpperInvariant())
                : DeviceUI.Track("WANTED // CASE " + def2.caseNumber + "   " + Devices.Bank.Format(def2.reward) +
                                 (crew > 1 ? "   //   CREW OF " + crew + "  " + def2.CoopHealthScale(crew).ToString("0.##") + "X" : ""));
            var rating = BossLevel.Rate(def2, BossLevel.LocalLevel);
            _bossName.text = "<size=15><color=#" + ColorUtility.ToHtmlStringRGB(BossLevel.ColorOf(rating)) + ">LV " + BossLevel.Of(def2) + " " + BossLevel.Label(rating) + "</color></size>   " +
                             def2.subjectName.ToUpperInvariant() + "  <size=15><color=#" + ColorUtility.ToHtmlStringRGB(Cyan) + ">" + def2.DisplayAlias.ToUpperInvariant() + "</color></size>";
            float f = best.HealthFraction;
            _ghost = Mathf.MoveTowards(_ghost, f, dt * (_ghost > f ? 0.35f : 5f));
            _bossFill.anchorMax = new Vector2(f, 1f);
            _bossGhost.anchorMax = new Vector2(Mathf.Max(f, _ghost), 1f);

            _sb.Clear();
            foreach (var a in def2.abilities)
            {
                if (a == null) continue;
                var s = a.Status(best);
                if (string.IsNullOrEmpty(s)) continue;
                if (_sb.Length > 0) _sb.Append("     ");
                _sb.Append(DeviceUI.Track(s.ToUpperInvariant()));
            }
            _bossStatus.text = _sb.ToString();
        }
    }
}
