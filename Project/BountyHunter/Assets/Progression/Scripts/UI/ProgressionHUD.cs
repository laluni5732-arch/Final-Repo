using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Progression
{
    /// <summary>
    /// Top-left HUD: level badge, XP bar and unspent skill points, "+XP" popups, and a banner for level-ups and
    /// feat milestones. Added by <see cref="ProgressionRuntime"/>.
    /// </summary>
    public class ProgressionHUD : MonoBehaviour
    {
        static readonly Color Accent = new Color(1f, 0.78f, 0.25f);
        static readonly Color Xp = new Color(0.45f, 0.9f, 1f);

        Canvas _canvas;
        RectTransform _root, _xpFill, _spChip, _banner, _popups;
        Text _level, _xpText, _title, _spText, _spKey, _bannerTitle, _bannerBig, _bannerSub;
        CanvasGroup _bannerGroup;
        Image _badgeFrame;
        float _shownFrac, _bannerT, _pulse;
        int _lastLevel = -1, _lastSp = -1;

        sealed class Popup { public Text text; public float t; }
        readonly List<Popup> _active = new List<Popup>();
        readonly Queue<(string big, string title, string sub, Color color)> _banners = new Queue<(string, string, string, Color)>();

        void Start()
        {
            Build();
            PlayerProgress.XpGained += OnXp;
            PlayerProgress.LeveledUp += OnLevel;
            PlayerProgress.FeatReached += OnFeat;
            _shownFrac = PlayerProgress.LevelFraction;
        }

        void OnDestroy()
        {
            PlayerProgress.XpGained -= OnXp;
            PlayerProgress.LeveledUp -= OnLevel;
            PlayerProgress.FeatReached -= OnFeat;
            if (_canvas != null) Destroy(_canvas.gameObject);
        }

        void OnEnable() { if (_canvas != null) _canvas.gameObject.SetActive(true); }
        void OnDisable() { if (_canvas != null) _canvas.gameObject.SetActive(false); }

        void Build()
        {
            var go = new GameObject("Progression HUD", typeof(RectTransform)) { layer = 5 };
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 47;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            GameHUD.UIAccess.MarkHud(scaler);   // HUD Size scales it
            var screen = (RectTransform)go.transform;

            _root = DeviceUI.Rect(screen, "Level").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -26f), new Vector2(330f, 64f));
            var badge = DeviceUI.Rect(_root, "Badge").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(58f, 58f));
            DeviceUI.Img(badge, new Color(0.02f, 0.03f, 0.05f, 0.86f), DeviceUI.Chamfer, "Bg").rectTransform.FillParent();
            _badgeFrame = DeviceUI.Img(badge, Accent, DeviceUI.ChamferBorder, "Frame");
            _badgeFrame.rectTransform.FillParent();
            var lv = DeviceUI.Text(badge, "LV", DeviceFonts.Display, 9, Accent, TextAnchor.UpperCenter, false, "LV");
            lv.rectTransform.FillParent(0f, 5f, 0f, 0f);
            _level = DeviceUI.Text(badge, "1", DeviceFonts.Heavy, 26, Color.white, TextAnchor.MiddleCenter, false, "Level");
            _level.rectTransform.FillParent(0f, 12f, 0f, 2f);
            DeviceUI.Shadow(_level, 1.5f);

            _title = DeviceUI.Text(_root, "", DeviceFonts.Display, 11, HUDTheme.TextMain, TextAnchor.UpperLeft, false, "Title");
            _title.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(70f, -4f), new Vector2(260f, 16f));
            DeviceUI.Shadow(_title, 1.5f);
            var track = DeviceUI.Img(_root, HUDTheme.TrackBg, null, "XP Track");
            track.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(70f, -24f), new Vector2(240f, 8f));
            _xpFill = DeviceUI.Img(track.rectTransform, Xp, null, "XP Fill").rectTransform;
            _xpFill.anchorMin = Vector2.zero;
            _xpFill.anchorMax = new Vector2(0f, 1f);
            _xpFill.pivot = new Vector2(0f, 0.5f);
            _xpFill.offsetMin = _xpFill.offsetMax = Vector2.zero;
            _xpText = DeviceUI.Text(_root, "", DeviceFonts.BodyBold, 15, HUDTheme.TextDim, TextAnchor.UpperLeft, false, "XP");
            _xpText.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(70f, -34f), new Vector2(260f, 20f));
            DeviceUI.Shadow(_xpText, 1.5f);

            // Unspent skill points (with the key that opens the skills window).
            _spChip = DeviceUI.Rect(_root, "Skill Points").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -66f), new Vector2(230f, 26f));
            DeviceUI.Img(_spChip, Accent.Alpha(0.18f), DeviceUI.Chamfer, "Bg").rectTransform.FillParent();
            var keyBox = DeviceUI.Rect(_spChip, "Key").Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(3f, 0f), new Vector2(34f, 20f));
            DeviceUI.Img(keyBox, Accent, DeviceUI.Chamfer, "Cap").rectTransform.FillParent();
            _spKey = DeviceUI.Text(keyBox, "K", DeviceFonts.Heavy, 11, new Color(0.04f, 0.05f, 0.08f), TextAnchor.MiddleCenter, false, "Key");
            _spKey.rectTransform.FillParent(2f, 0f, 2f, 0f);
            _spKey.resizeTextForBestFit = true;
            _spKey.resizeTextMinSize = 7;
            _spKey.resizeTextMaxSize = 11;
            _spText = DeviceUI.Text(_spChip, "", DeviceFonts.Display, 11, Accent, TextAnchor.MiddleLeft, false, "Text");
            _spText.rectTransform.FillParent(44f, 0f, 6f, 0f);

            _popups = DeviceUI.Rect(screen, "XP Popups").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(98f, -128f), new Vector2(400f, 140f));

            // Level-up / feat banner (top middle, under the boss bar).
            _banner = DeviceUI.Rect(screen, "Banner").Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -215f), new Vector2(700f, 140f));
            _bannerGroup = _banner.gameObject.AddComponent<CanvasGroup>();
            _bannerGroup.alpha = 0f;
            DeviceUI.Img(_banner, Color.black.Alpha(0.55f), HUDTheme.Glow, "Glow").rectTransform.FillParent(-60f, -20f, -60f, -20f);
            _bannerTitle = DeviceUI.Text(_banner, "", DeviceFonts.Display, 16, Accent, TextAnchor.UpperCenter, false, "Title");
            _bannerTitle.rectTransform.TopStrip(4f, 24f);
            _bannerBig = DeviceUI.Text(_banner, "", DeviceFonts.Heavy, 54, Color.white, TextAnchor.UpperCenter, false, "Big");
            _bannerBig.rectTransform.TopStrip(30f, 64f);
            DeviceUI.AddGlow(_bannerBig, Accent, 0.8f);
            _bannerSub = DeviceUI.Text(_banner, "", DeviceFonts.BodyBold, 22, HUDTheme.TextMain, TextAnchor.UpperCenter, false, "Sub");
            _bannerSub.rectTransform.TopStrip(98f, 30f);
            DeviceUI.Shadow(_bannerSub, 1.5f);
        }

        void OnXp(long amount, string reason)
        {
            if (_popups == null || amount <= 0) return;
            // Small trickles (walking, driving) merge into the newest popup.
            if (string.IsNullOrEmpty(reason) && _active.Count > 0 && _active[_active.Count - 1].t > 1.2f && _active[_active.Count - 1].text.name == "trickle")
            {
                var last = _active[_active.Count - 1];
                long prev = long.TryParse(last.text.text.Split(' ')[0].TrimStart('+').Replace(",", ""), out long p) ? p : 0;
                last.text.text = "+" + (prev + amount).ToString("N0") + " XP";
                last.t = 2.4f;
                return;
            }
            var t = DeviceUI.Text(_popups, "+" + amount.ToString("N0") + " XP" + (string.IsNullOrEmpty(reason) ? "" : "   <color=#" + HUDTheme.Hex(HUDTheme.TextMain) + ">" + reason.ToUpperInvariant() + "</color>"),
                DeviceFonts.Display, 13, Xp, TextAnchor.UpperLeft, false, string.IsNullOrEmpty(reason) ? "trickle" : "popup");
            t.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(400f, 20f));
            DeviceUI.Shadow(t, 1.5f);
            _active.Add(new Popup { text = t, t = 2.4f });
            while (_active.Count > 5) { Destroy(_active[0].text.gameObject); _active.RemoveAt(0); }
        }

        void OnLevel(int level, int points)
        {
            _banners.Enqueue((level.ToString(), "LEVEL UP", "+" + points + " SKILL POINT" + (points == 1 ? "" : "S"), Accent));
            HUDAudio.Play(HUDAudio.HealSound, 1f, 1.5f);
            _pulse = 1f;
        }

        void OnFeat(FeatDef f, int tier, int points)
        {
            _banners.Enqueue((f.title.ToUpperInvariant(), "FEAT  " + Roman(tier), Feats.Goal(f, tier - 1) + "   +" + points + " SKILL POINT" + (points == 1 ? "" : "S"), Xp));
            HUDAudio.Play(HUDAudio.Pickup, 0.9f, 1.2f);
        }

        static string Roman(int n) => n switch { 1 => "I", 2 => "II", 3 => "III", 4 => "IV", 5 => "V", 6 => "VI", 7 => "VII", _ => n.ToString() };

        void LateUpdate()
        {
            if (_canvas == null) return;
            bool show = CityPlayerController.Active != null && !CityPlayerController.UIWantsKeyboard && !DeviceScreen.IsOpen;
            _canvas.enabled = show;
            float dt = Time.unscaledDeltaTime;

            int lvl = PlayerProgress.Level, sp = PlayerProgress.SkillPoints;
            if (lvl != _lastLevel)
            {
                _lastLevel = lvl;
                _level.text = lvl.ToString();
                _title.text = DeviceUI.Track(lvl >= PlayerProgress.MaxLevel ? "MAX LEVEL" : "HUNTER LEVEL " + lvl);
                _shownFrac = 0f;
            }
            float frac = PlayerProgress.LevelFraction;
            _shownFrac = Mathf.MoveTowards(_shownFrac, frac, dt * 0.8f);
            _xpFill.anchorMax = new Vector2(_shownFrac, 1f);
            _xpText.text = lvl >= PlayerProgress.MaxLevel ? "" : PlayerProgress.Xp.ToString("N0") + " / " + PlayerProgress.XpNeeded.ToString("N0") + " XP";
            if (sp != _lastSp)
            {
                _lastSp = sp;
                _spText.text = DeviceUI.Track(sp + " SKILL POINT" + (sp == 1 ? "" : "S"));
            }
            _spChip.gameObject.SetActive(sp > 0);
            _spKey.text = Keybinds.Name(GameAction.SkillsMenu);
            _pulse = Mathf.MoveTowards(_pulse, 0f, dt * 1.2f);
            _badgeFrame.color = Color.Lerp(Accent, Color.white, _pulse);
            if (sp > 0) _spChip.localScale = Vector3.one * (1f + 0.03f * Mathf.Sin(Time.unscaledTime * 4f));

            // Popups float up and fade.
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var p = _active[i];
                p.t -= dt;
                if (p.t <= 0f) { Destroy(p.text.gameObject); _active.RemoveAt(i); continue; }
                var c = p.text.color;
                c.a = Mathf.Clamp01(p.t / 0.6f);
                p.text.color = c;
            }
            for (int i = 0; i < _active.Count; i++)
                _active[i].text.rectTransform.anchoredPosition = Vector2.Lerp(_active[i].text.rectTransform.anchoredPosition, new Vector2(0f, -(_active.Count - 1 - i) * 22f), dt * 12f);

            // Banners, one after another.
            if (_bannerT <= 0f && _banners.Count > 0)
            {
                var (big, title, sub, color) = _banners.Dequeue();
                _bannerBig.text = big;
                _bannerTitle.text = DeviceUI.Track(title);
                _bannerTitle.color = color;
                _bannerSub.text = sub;
                _bannerBig.fontSize = big.Length > 6 ? 40 : 54;
                _bannerT = 3.2f;
            }
            if (_bannerT > 0f)
            {
                _bannerT -= dt;
                float a = _bannerT > 2.9f ? (3.2f - _bannerT) / 0.3f : Mathf.Clamp01(_bannerT / 0.5f);
                _bannerGroup.alpha = a;
                _banner.localScale = Vector3.one * (1f + 0.15f * Mathf.Clamp01((_bannerT - 2.9f) / 0.3f));
            }
            else _bannerGroup.alpha = 0f;
        }
    }
}
