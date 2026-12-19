using UnityEngine;
using UnityEngine.UI;

namespace GameHUD
{
    /// <summary>
    /// Live quarter-segmented health bar (bottom-left, above the hotbar). Damage leaves a draining "ghost" trail,
    /// emptied quarters crack, flash and shake the bar, healing shows a green preview, the regenerating quarter
    /// shimmers, and the last quarter pulses red. Also owns the hit vignette and the death screen.
    /// </summary>
    public class HealthBarUI : MonoBehaviour
    {
        const float Skew = 10f, SegmentGap = 6f, BarHeight = 20f, HeaderHeight = 24f;

        PlayerHealth _health;
        RectTransform _root;
        Vector2 _rootPos;

        /// <summary>Where the bar sits in its cluster (moved down into the hotbar's place while driving).</summary>
        public Vector2 BasePosition { get => _rootPos; set => _rootPos = value; }
        SkewedBar[] _bg, _ghost, _fill, _flash, _frame;
        float[] _flashT;
        Text _value, _state;
        Image _plusH, _plusV;
        Image _vignette;
        CanvasGroup _death;
        Text _deathTimer;

        float _display, _trail, _trailHoldUntil, _shake, _hitFlash, _valueFlash, _healFlash;
        int _shownHp = -1, _shownMax = -1;
        string _shownState;

        /// <summary>Full-screen hit / low-health vignette (PlayerHUD puts it behind everything).</summary>
        public RectTransform Vignette => _vignette.rectTransform;
        /// <summary>Death screen (PlayerHUD puts it in front of everything).</summary>
        public RectTransform DeathScreen => (RectTransform)_death.transform;

        public static HealthBarUI Build(RectTransform parent, RectTransform screen, PlayerHealth health, Vector2 position, float width)
        {
            var rt = HUDTheme.Rect("Health Bar", parent).Place(Vector2.zero, Vector2.zero, position, new Vector2(width, HeaderHeight + BarHeight));
            var ui = rt.gameObject.AddComponent<HealthBarUI>();
            ui._health = health;
            ui._root = rt;
            ui._rootPos = position;
            ui.BuildBar(width);
            ui.BuildScreenEffects(screen);
            ui._display = ui._trail = health.Current;
            health.Damaged += ui.OnDamaged;
            health.Healed += ui.OnHealed;
            health.SegmentLost += ui.OnSegmentLost;
            return ui;
        }

        void OnDestroy()
        {
            if (_health == null) return;
            _health.Damaged -= OnDamaged;
            _health.Healed -= OnHealed;
            _health.SegmentLost -= OnSegmentLost;
        }

        void BuildBar(float width)
        {
            // Soft backing plate so the bar reads on bright neon backgrounds.
            var plate = HUDTheme.Img("Plate", _root, HUDTheme.Panel, new Color(0f, 0f, 0f, 0.6f));
            plate.rectTransform.Fill(-8f);

            // Header: [+] VITALS · state ............ 75 / 100
            var header = HUDTheme.Rect("Header", _root).Place(new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(width, HeaderHeight));
            _plusH = HUDTheme.Img("PlusH", header, null, HUDTheme.Accent);
            _plusH.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(8, 0), new Vector2(12, 4));
            _plusV = HUDTheme.Img("PlusV", header, null, HUDTheme.Accent);
            _plusV.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(8, 0), new Vector2(4, 12));
            var label = HUDTheme.Label("Label", header, "VITALS", 14, HUDTheme.TextDim, TextAnchor.MiddleLeft, FontStyle.Bold);
            label.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(80, HeaderHeight));
            _state = HUDTheme.Label("State", header, "", 12, HUDTheme.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            _state.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(86, 0), new Vector2(200, HeaderHeight));
            _value = HUDTheme.Label("Value", header, "", 22, HUDTheme.TextMain, TextAnchor.MiddleRight, FontStyle.Bold);
            _value.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-2, 1), new Vector2(200, HeaderHeight));
            HUDTheme.AddShadow(_value);

            // Segments.
            int n = Mathf.Max(1, _health.segments);
            float segW = (width - SegmentGap * (n - 1)) / n;
            _bg = new SkewedBar[n]; _ghost = new SkewedBar[n]; _fill = new SkewedBar[n];
            _flash = new SkewedBar[n]; _frame = new SkewedBar[n]; _flashT = new float[n];
            for (int i = 0; i < n; i++)
            {
                var seg = HUDTheme.Rect("Segment " + (i + 1), _root)
                    .Place(Vector2.zero, Vector2.zero, new Vector2(i * (segW + SegmentGap), 0f), new Vector2(segW, BarHeight));
                _bg[i] = Bar("Track", seg, HUDTheme.TrackBg, 0f);
                _ghost[i] = Bar("Ghost", seg, Color.clear, 0f);
                _fill[i] = Bar("Fill", seg, HUDTheme.Accent, 0f);
                _fill[i].TopBrightness = 1.45f;
                _flash[i] = Bar("Flash", seg, Color.clear, 0f);
                _frame[i] = Bar("Frame", seg, HUDTheme.Accent.WithAlpha(0.35f), 1.4f);
            }
        }

        static SkewedBar Bar(string name, Transform parent, Color color, float outline)
        {
            var rt = HUDTheme.Rect(name, parent).Fill();
            var b = rt.gameObject.AddComponent<SkewedBar>();
            b.Skew = Skew;
            b.Outline = outline;
            b.color = color;
            b.raycastTarget = false;
            return b;
        }

        void BuildScreenEffects(RectTransform screen)
        {
            _vignette = HUDTheme.Img("Hit Vignette", screen, HUDTheme.Vignette, Color.clear);
            _vignette.type = Image.Type.Simple;
            _vignette.rectTransform.Fill();

            var deathRt = HUDTheme.Rect("Death Screen", screen).Fill();
            _death = deathRt.gameObject.AddComponent<CanvasGroup>();
            _death.alpha = 0f;
            _death.blocksRaycasts = false;
            _death.interactable = false;
            var dim = HUDTheme.Img("Dim", deathRt, null, new Color(0.12f, 0f, 0.03f, 0.88f));
            dim.rectTransform.Fill();
            var title = HUDTheme.Label("Title", deathRt, "FLATLINED", 72, HUDTheme.Hot, TextAnchor.MiddleCenter, FontStyle.Bold);
            title.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(900, 100));
            HUDTheme.AddShadow(title, 3f);
            _deathTimer = HUDTheme.Label("Timer", deathRt, "", 22, HUDTheme.TextMain, TextAnchor.MiddleCenter);
            _deathTimer.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(900, 40));
        }

        // ------------------------------------------------------------------ events

        void OnDamaged(float amount)
        {
            float k = Mathf.Clamp01(amount / Mathf.Max(1f, _health.Max));
            _trailHoldUntil = Time.unscaledTime + 0.45f;
            _hitFlash = Mathf.Max(_hitFlash, 0.35f + k * 2.5f);
            _valueFlash = 1f;
            _shake = Mathf.Max(_shake, 0.25f + k * 2f);
            HUDAudio.Play(HUDAudio.Hurt, 0.5f + k);
        }

        void OnHealed(float amount)
        {
            _healFlash = 1f;
        }

        void OnSegmentLost(int index)
        {
            if (index >= 0 && index < _flashT.Length) _flashT[index] = 1f;
            _shake = 1.2f;
            HUDAudio.Play(HUDAudio.SegmentBreak, 0.8f);
        }

        // ------------------------------------------------------------------ animation

        void Update()
        {
            if (_health == null) return;
            float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;
            float max = Mathf.Max(1f, _health.Max), cur = _health.Current;
            int n = _fill.Length;
            float seg = max / n;

            // The fill snaps down quickly on damage and climbs smoothly when healed.
            _display = cur < _display ? Mathf.MoveTowards(_display, cur, max * 2.5f * dt)
                                      : Mathf.MoveTowards(_display, cur, max * 0.7f * dt);
            // The ghost trail holds briefly, then drains down to the fill.
            if (_trail < _display) _trail = _display;
            else if (now > _trailHoldUntil) _trail = Mathf.MoveTowards(_trail, _display, max * 0.45f * dt);

            float frac = cur / max;
            bool critical = _health.IsAlive && frac <= 1f / n + 0.0001f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * 9f);
            Color baseCol = frac > 0.5f ? GameColors.Health : frac > 1f / n + 0.0001f ? HUDTheme.Warn : HUDTheme.Hot;
            if (critical) baseCol = Color.Lerp(baseCol, Color.white, pulse * 0.35f);
            int regenSeg = _health.IsRegenerating ? Mathf.Min(n - 1, Mathf.FloorToInt(cur / seg)) : -1;

            for (int i = 0; i < n; i++)
            {
                float lo = i * seg;
                float f = Mathf.Clamp01((_display - lo) / seg);
                float t = Mathf.Clamp01((_trail - lo) / seg);
                float target = Mathf.Clamp01((cur - lo) / seg);

                var c = baseCol;
                if (i == regenSeg) c = Color.Lerp(c, Color.white, 0.25f + 0.25f * Mathf.Sin(now * 6f));
                _fill[i].color = c;
                _fill[i].SetRange(0f, f);

                if (target > f + 0.002f)
                {
                    _ghost[i].SetRange(f, target);                       // heal preview
                    _ghost[i].color = HUDTheme.Heal.WithAlpha(0.55f);
                }
                else if (t > f + 0.002f)
                {
                    _ghost[i].SetRange(f, t);                            // damage trail
                    _ghost[i].color = Color.Lerp(HUDTheme.Hot, Color.white, 0.55f).WithAlpha(0.9f);
                }
                else _ghost[i].SetRange(0f, 0f);

                bool empty = target <= 0.0001f && t <= 0.0001f;
                _frame[i].color = empty ? HUDTheme.Hot.WithAlpha(0.3f + (critical ? 0.25f * pulse : 0f))
                                        : (i == regenSeg ? HUDTheme.Accent.WithAlpha(0.7f) : baseCol.WithAlpha(0.4f));
                _bg[i].color = empty ? new Color(0.13f, 0.03f, 0.06f, 0.9f) : HUDTheme.TrackBg;

                _flashT[i] = Mathf.Max(0f, _flashT[i] - dt * 2.8f);
                _flash[i].color = Color.white.WithAlpha(_flashT[i] * 0.9f);
            }

            // Shake when hit / a quarter breaks.
            _shake = Mathf.Max(0f, _shake - dt * 4f);
            _root.anchoredPosition = _rootPos + (_shake > 0f ? Random.insideUnitCircle * 6f * _shake : Vector2.zero);

            // Header readout.
            int hp = Mathf.CeilToInt(cur), mx = Mathf.RoundToInt(max);
            if (hp != _shownHp || mx != _shownMax)
            {
                _shownHp = hp; _shownMax = mx;
                _value.text = $"{hp}<size=14><color=#{HUDTheme.Hex(HUDTheme.TextDim)}> / {mx}</color></size>";
            }
            _valueFlash = Mathf.Max(0f, _valueFlash - dt * 3f);
            _healFlash = Mathf.Max(0f, _healFlash - dt * 2f);
            _value.color = Color.Lerp(Color.Lerp(HUDTheme.TextMain, HUDTheme.Heal, _healFlash), HUDTheme.Hot, _valueFlash);
            var plus = critical ? Color.Lerp(HUDTheme.Hot, Color.white, pulse * 0.5f) : baseCol;
            _plusH.color = _plusV.color = plus;

            string state = !_health.IsAlive ? "" : critical ? "CRITICAL" : _health.IsRegenerating ? "REGENERATING" : "";
            TrinketShield.Tick();
            if (_health.IsAlive && TrinketShield.Capacity > 0f && !critical)
                state = (TrinketShield.Points > 0.5f ? "SHIELD " + Mathf.CeilToInt(TrinketShield.Points) : "SHIELD RECHARGING") + (state.Length > 0 ? "  //  " + state : "");
            if (state != _shownState) { _shownState = state; _state.text = state; }
            _state.color = (critical ? HUDTheme.Hot : HUDTheme.Accent).WithAlpha(0.6f + 0.4f * pulse);

            // Screen effects.
            _hitFlash = Mathf.Max(0f, _hitFlash - dt * 2.2f);
            float low = critical ? 0.22f + 0.18f * pulse : 0f;
            float a = Mathf.Clamp01(Mathf.Max(_hitFlash * 0.6f, low));
            _vignette.color = HUDTheme.Hot.WithAlpha(a);

            float deathTarget = _health.IsAlive || _health.Downed ? 0f : 1f;   // down: the downed screen shows instead
            _death.alpha = Mathf.MoveTowards(_death.alpha, deathTarget, dt * (deathTarget > 0f ? 1.5f : 3f));
            if (!_health.IsAlive && !_health.Downed) _deathTimer.text = $"Rebooting in {_health.RespawnIn:0.0}s";
        }
    }
}
