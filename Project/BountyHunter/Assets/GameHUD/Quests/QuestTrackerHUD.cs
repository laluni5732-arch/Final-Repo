using CyberpunkCity;
using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace GameHUD
{
    /// <summary>
    /// The side-quest tracker on the left of the screen: the quest's name, what to do next and how far away that
    /// is. Flashes when the quest moves on, says "QUEST COMPLETE" when it's done, and is hidden when there's
    /// nothing to track. Built by <see cref="PlayerHUD"/>.
    /// </summary>
    public class QuestTrackerHUD : MonoBehaviour
    {
        // Normal and large (the tutorial) layouts: width, kicker / distance / title / objective sizes, where the title and objective start.
        struct Look { public float w; public int kicker, dist, title, obj; public float titleY, objY; }
        static readonly Look Normal = new Look { w = 380f, kicker = 11, dist = 12, title = 20, obj = 16, titleY = 26f, objY = 54f };
        static readonly Look Big = new Look { w = 520f, kicker = 14, dist = 15, title = 27, obj = 21, titleY = 32f, objY = 70f };
        const float MinH = 92f;
        float W = Normal.w, H = MinH;
        bool _large;

        RectTransform _root;
        CanvasGroup _group;
        Image _bar, _flash;
        Text _kicker, _title, _objective, _distance;
        string _shownObjective, _shownTitle, _shownKicker;
        float _flashT, _show, _doneT;
        Color _accent = new Color(1f, 0.78f, 0.25f);

        /// <summary>Faded with the rest of the HUD (windows, the inventory, the death screen).</summary>
        public float Alpha { get; set; } = 1f;

        public static QuestTrackerHUD Build(RectTransform screen)
        {
            var rt = HUDTheme.Rect("Quest Tracker", screen).Place(new Vector2(0f, 0.64f), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(Normal.w, MinH));
            var hud = rt.gameObject.AddComponent<QuestTrackerHUD>();
            hud._root = rt;
            hud._group = rt.gameObject.AddComponent<CanvasGroup>();
            hud._group.blocksRaycasts = false;
            hud._group.interactable = false;
            hud._group.alpha = 0f;

            // Near-opaque: in linear colour space a see-through dark panel washes out over bright signs.
            HUDTheme.Img("Bg", rt, HUDTheme.Panel, HUDTheme.PanelBg.WithAlpha(0.92f)).rectTransform.Fill();
            hud._flash = HUDTheme.Img("Flash", rt, HUDTheme.Panel, Color.clear);
            hud._flash.rectTransform.Fill();
            hud._bar = HUDTheme.Img("Bar", rt, null, hud._accent);
            hud._bar.rectTransform.anchorMin = new Vector2(0f, 0f);
            hud._bar.rectTransform.anchorMax = new Vector2(0f, 1f);
            hud._bar.rectTransform.pivot = new Vector2(0f, 0.5f);
            hud._bar.rectTransform.sizeDelta = new Vector2(4f, 0f);
            hud._bar.rectTransform.anchoredPosition = Vector2.zero;

            hud._kicker = DeviceUI.Text(rt, DeviceUI.Track("SIDE QUEST"), DeviceFonts.Display, 10, hud._accent, TextAnchor.UpperLeft, false, "Kicker");
            hud._kicker.rectTransform.FillParent(16f, 9f, 12f, 0f);
            hud._distance = DeviceUI.Text(rt, "", DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperRight, false, "Distance");
            hud._distance.rectTransform.FillParent(16f, 9f, 12f, 0f);
            hud._title = DeviceUI.Text(rt, "", DeviceFonts.BodyBold, 19, Color.white, TextAnchor.UpperLeft, false, "Title");
            hud._title.rectTransform.FillParent(16f, 24f, 12f, 0f);
            DeviceUI.Shadow(hud._title, 1.5f);
            hud._objective = DeviceUI.Text(rt, "", DeviceFonts.Body, 15, HUDTheme.TextMain, TextAnchor.UpperLeft, true, "Objective");
            hud._objective.rectTransform.FillParent(16f, 50f, 12f, 4f);
            DeviceUI.Shadow(hud._objective, 1.2f);
            hud.ApplyLook(false);

            SideQuests.Changed += hud.OnChanged;
            return hud;
        }

        void OnDestroy() => SideQuests.Changed -= OnChanged;

        static void SetSize(Text t, int size)
        {
            var a = t.GetComponent<AccessibleText>();
            if (a != null) { a.baseSize = size; a.Apply(); }
            else t.fontSize = UIAccess.Size(size);
        }

        /// <summary>Switches between the normal and the big (tutorial) layout.</summary>
        void ApplyLook(bool large)
        {
            _large = large;
            var l = large ? Big : Normal;
            W = l.w;
            SetSize(_kicker, l.kicker);
            SetSize(_distance, l.dist);
            SetSize(_title, l.title);
            SetSize(_objective, l.obj);
            _title.rectTransform.FillParent(16f, l.titleY - 2f, 12f, 0f);
            _objective.rectTransform.FillParent(16f, l.objY - 4f, 14f, 4f);
            _layoutVersion = -1;
        }

        int _layoutVersion = -1;
        string _laidOut;

        /// <summary>Grows the box to fit the objective (long objectives used to run out of the bottom).</summary>
        void FitHeight()
        {
            if (_laidOut == _objective.text && _layoutVersion == UIAccess.Version) return;
            _laidOut = _objective.text;
            _layoutVersion = UIAccess.Version;
            var l = _large ? Big : Normal;
            _root.sizeDelta = new Vector2(W, MinH);
            var settings = _objective.GetGenerationSettings(new Vector2(W - 30f, 0f));
            float textH = _objective.cachedTextGeneratorForLayout.GetPreferredHeight(_objective.text, settings) / Mathf.Max(0.01f, _objective.pixelsPerUnit);
            H = Mathf.Max(MinH, l.objY + textH + 14f);
            _root.sizeDelta = new Vector2(W, H);
        }

        void OnChanged(SideQuest q, string what)
        {
            if (q == null) return;
            _accent = q.Accent;
            _flashT = 1f;
            if (what == "done")
            {
                _doneT = 4f;
                _title.text = q.Title.ToUpperInvariant();
                _objective.text = "<color=#" + HUDTheme.Hex(HUDTheme.Heal) + ">✔</color> Quest complete";
                _distance.text = "";
                HUDAudio.Play(HUDAudio.Pickup, 0.7f, 1.1f);
            }
            else HUDAudio.Play(HUDAudio.UIClick, 0.8f, 1.25f);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            var q = SideQuests.Tracked;
            _doneT = Mathf.Max(0f, _doneT - dt);
            bool want = (q != null || _doneT > 0f) && CityPlayerController.Active != null;
            _show = Mathf.MoveTowards(_show, want ? 1f : 0f, dt * 4f);
            _group.alpha = _show * Alpha;
            _root.anchoredPosition = new Vector2(Mathf.Lerp(-W * 0.4f, 28f, Mathf.SmoothStep(0f, 1f, _show)), 0f);

            if (q != null && _doneT <= 0f)
            {
                if (q.Large != _large) ApplyLook(q.Large);
                _accent = q.Accent;
                if (q.Title != _shownTitle) { _shownTitle = q.Title; _title.text = q.Title.ToUpperInvariant(); }
                string kicker = q.Kicker ?? "";
                if (kicker != _shownKicker) { _shownKicker = kicker; _kicker.text = DeviceUI.Track(kicker); }
                string obj = q.Objective;
                if (obj != _shownObjective)
                {
                    if (_shownObjective != null) _flashT = 1f;
                    _shownObjective = obj;
                    _objective.text = "<color=#" + HUDTheme.Hex(_accent) + ">▸</color> " + obj;
                }
                var target = q.Target;
                var pc = CityPlayerController.Active;
                if (target.HasValue && pc != null)
                {
                    var d = target.Value - pc.transform.position;
                    d.y = 0f;
                    float m = d.magnitude;
                    _distance.text = m < 15f ? "HERE" : m >= 1000f ? (m / 1000f).ToString("0.0") + " KM" : Mathf.RoundToInt(m / 5f) * 5 + " M";
                }
                else _distance.text = "";
            }
            else if (q == null && _doneT <= 0f) { _shownObjective = null; _shownTitle = null; }

            FitHeight();
            _kicker.color = _accent;
            _bar.color = _accent;
            _flashT = Mathf.MoveTowards(_flashT, 0f, dt * 1.6f);
            _flash.color = _accent.WithAlpha(0.28f * _flashT * _flashT);
        }
    }
}
