using UnityEngine;
using UnityEngine.UI;

namespace GameHUD;

public class HealthBarUI : MonoBehaviour
{
	private const float Skew = 10f;

	private const float SegmentGap = 6f;

	private const float BarHeight = 20f;

	private const float HeaderHeight = 24f;

	private PlayerHealth _health;

	private RectTransform _root;

	private Vector2 _rootPos;

	private SkewedBar[] _bg;

	private SkewedBar[] _ghost;

	private SkewedBar[] _fill;

	private SkewedBar[] _flash;

	private SkewedBar[] _frame;

	private float[] _flashT;

	private Text _value;

	private Text _state;

	private Image _plusH;

	private Image _plusV;

	private Image _vignette;

	private CanvasGroup _death;

	private Text _deathTimer;

	private float _display;

	private float _trail;

	private float _trailHoldUntil;

	private float _shake;

	private float _hitFlash;

	private float _valueFlash;

	private float _healFlash;

	private int _shownHp = -1;

	private int _shownMax = -1;

	private string _shownState;

	public Vector2 BasePosition
	{
		get
		{
			return _rootPos;
		}
		set
		{
			_rootPos = value;
		}
	}

	public RectTransform Vignette => _vignette.rectTransform;

	public RectTransform DeathScreen => (RectTransform)_death.transform;

	public static HealthBarUI Build(RectTransform parent, RectTransform screen, PlayerHealth health, Vector2 position, float width)
	{
		RectTransform rectTransform = HUDTheme.Rect("Health Bar", parent).Place(Vector2.zero, Vector2.zero, position, new Vector2(width, 44f));
		HealthBarUI healthBarUI = rectTransform.gameObject.AddComponent<HealthBarUI>();
		healthBarUI._health = health;
		healthBarUI._root = rectTransform;
		healthBarUI._rootPos = position;
		healthBarUI.BuildBar(width);
		healthBarUI.BuildScreenEffects(screen);
		healthBarUI._display = (healthBarUI._trail = health.Current);
		health.Damaged += healthBarUI.OnDamaged;
		health.Healed += healthBarUI.OnHealed;
		health.SegmentLost += healthBarUI.OnSegmentLost;
		return healthBarUI;
	}

	private void OnDestroy()
	{
		if (!(_health == null))
		{
			_health.Damaged -= OnDamaged;
			_health.Healed -= OnHealed;
			_health.SegmentLost -= OnSegmentLost;
		}
	}

	private void BuildBar(float width)
	{
		HUDTheme.Img("Plate", _root, HUDTheme.Panel, new Color(0f, 0f, 0f, 0.6f)).rectTransform.Fill(-8f);
		RectTransform parent = HUDTheme.Rect("Header", _root).Place(new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(width, 24f));
		_plusH = HUDTheme.Img("PlusH", parent, null, HUDTheme.Accent);
		_plusH.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(8f, 0f), new Vector2(12f, 4f));
		_plusV = HUDTheme.Img("PlusV", parent, null, HUDTheme.Accent);
		_plusV.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(8f, 0f), new Vector2(4f, 12f));
		HUDTheme.Label("Label", parent, "VITALS", 14, HUDTheme.TextDim, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(80f, 24f));
		_state = HUDTheme.Label("State", parent, "", 12, HUDTheme.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
		_state.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(86f, 0f), new Vector2(200f, 24f));
		_value = HUDTheme.Label("Value", parent, "", 22, HUDTheme.TextMain, TextAnchor.MiddleRight, FontStyle.Bold);
		_value.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-2f, 1f), new Vector2(200f, 24f));
		HUDTheme.AddShadow(_value);
		int num = Mathf.Max(1, _health.segments);
		float num2 = (width - 6f * (float)(num - 1)) / (float)num;
		_bg = new SkewedBar[num];
		_ghost = new SkewedBar[num];
		_fill = new SkewedBar[num];
		_flash = new SkewedBar[num];
		_frame = new SkewedBar[num];
		_flashT = new float[num];
		for (int i = 0; i < num; i++)
		{
			RectTransform parent2 = HUDTheme.Rect("Segment " + (i + 1), _root).Place(Vector2.zero, Vector2.zero, new Vector2((float)i * (num2 + 6f), 0f), new Vector2(num2, 20f));
			_bg[i] = Bar("Track", parent2, HUDTheme.TrackBg, 0f);
			_ghost[i] = Bar("Ghost", parent2, Color.clear, 0f);
			_fill[i] = Bar("Fill", parent2, HUDTheme.Accent, 0f);
			_fill[i].TopBrightness = 1.45f;
			_flash[i] = Bar("Flash", parent2, Color.clear, 0f);
			_frame[i] = Bar("Frame", parent2, HUDTheme.Accent.WithAlpha(0.35f), 1.4f);
		}
	}

	private static SkewedBar Bar(string name, Transform parent, Color color, float outline)
	{
		SkewedBar skewedBar = HUDTheme.Rect(name, parent).Fill().gameObject.AddComponent<SkewedBar>();
		skewedBar.Skew = 10f;
		skewedBar.Outline = outline;
		skewedBar.color = color;
		skewedBar.raycastTarget = false;
		return skewedBar;
	}

	private void BuildScreenEffects(RectTransform screen)
	{
		_vignette = HUDTheme.Img("Hit Vignette", screen, HUDTheme.Vignette, Color.clear);
		_vignette.type = Image.Type.Simple;
		_vignette.rectTransform.Fill();
		RectTransform rectTransform = HUDTheme.Rect("Death Screen", screen).Fill();
		_death = rectTransform.gameObject.AddComponent<CanvasGroup>();
		_death.alpha = 0f;
		_death.blocksRaycasts = false;
		_death.interactable = false;
		HUDTheme.Img("Dim", rectTransform, null, new Color(0.12f, 0f, 0.03f, 0.88f)).rectTransform.Fill();
		Text text = HUDTheme.Label("Title", rectTransform, "FLATLINED", 72, HUDTheme.Hot, TextAnchor.MiddleCenter, FontStyle.Bold);
		text.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(900f, 100f));
		HUDTheme.AddShadow(text, 3f);
		_deathTimer = HUDTheme.Label("Timer", rectTransform, "", 22, HUDTheme.TextMain, TextAnchor.MiddleCenter);
		_deathTimer.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(900f, 40f));
	}

	private void OnDamaged(float amount)
	{
		float num = Mathf.Clamp01(amount / Mathf.Max(1f, _health.Max));
		_trailHoldUntil = Time.unscaledTime + 0.45f;
		_hitFlash = Mathf.Max(_hitFlash, 0.35f + num * 2.5f);
		_valueFlash = 1f;
		_shake = Mathf.Max(_shake, 0.25f + num * 2f);
		HUDAudio.Play(HUDAudio.Hurt, 0.5f + num);
	}

	private void OnHealed(float amount)
	{
		_healFlash = 1f;
	}

	private void OnSegmentLost(int index)
	{
		if (index >= 0 && index < _flashT.Length)
		{
			_flashT[index] = 1f;
		}
		_shake = 1.2f;
		HUDAudio.Play(HUDAudio.SegmentBreak, 0.8f);
	}

	private void Update()
	{
		if (_health == null)
		{
			return;
		}
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		float unscaledTime = Time.unscaledTime;
		float num = Mathf.Max(1f, _health.Max);
		float current = _health.Current;
		int num2 = _fill.Length;
		float num3 = num / (float)num2;
		_display = ((current < _display) ? Mathf.MoveTowards(_display, current, num * 2.5f * unscaledDeltaTime) : Mathf.MoveTowards(_display, current, num * 0.7f * unscaledDeltaTime));
		if (_trail < _display)
		{
			_trail = _display;
		}
		else if (unscaledTime > _trailHoldUntil)
		{
			_trail = Mathf.MoveTowards(_trail, _display, num * 0.45f * unscaledDeltaTime);
		}
		float num4 = current / num;
		bool flag = _health.IsAlive && num4 <= 1f / (float)num2 + 0.0001f;
		float num5 = 0.5f + 0.5f * Mathf.Sin(unscaledTime * 9f);
		Color color = ((num4 > 0.5f) ? GameColors.Health : ((num4 > 1f / (float)num2 + 0.0001f) ? HUDTheme.Warn : HUDTheme.Hot));
		if (flag)
		{
			color = Color.Lerp(color, Color.white, num5 * 0.35f);
		}
		int num6 = (_health.IsRegenerating ? Mathf.Min(num2 - 1, Mathf.FloorToInt(current / num3)) : (-1));
		for (int i = 0; i < num2; i++)
		{
			float num7 = (float)i * num3;
			float num8 = Mathf.Clamp01((_display - num7) / num3);
			float num9 = Mathf.Clamp01((_trail - num7) / num3);
			float num10 = Mathf.Clamp01((current - num7) / num3);
			Color color2 = color;
			if (i == num6)
			{
				color2 = Color.Lerp(color2, Color.white, 0.25f + 0.25f * Mathf.Sin(unscaledTime * 6f));
			}
			_fill[i].color = color2;
			_fill[i].SetRange(0f, num8);
			if (num10 > num8 + 0.002f)
			{
				_ghost[i].SetRange(num8, num10);
				_ghost[i].color = HUDTheme.Heal.WithAlpha(0.55f);
			}
			else if (num9 > num8 + 0.002f)
			{
				_ghost[i].SetRange(num8, num9);
				_ghost[i].color = Color.Lerp(HUDTheme.Hot, Color.white, 0.55f).WithAlpha(0.9f);
			}
			else
			{
				_ghost[i].SetRange(0f, 0f);
			}
			bool flag2 = num10 <= 0.0001f && num9 <= 0.0001f;
			_frame[i].color = (flag2 ? HUDTheme.Hot.WithAlpha(0.3f + (flag ? (0.25f * num5) : 0f)) : ((i == num6) ? HUDTheme.Accent.WithAlpha(0.7f) : color.WithAlpha(0.4f)));
			_bg[i].color = (flag2 ? new Color(0.13f, 0.03f, 0.06f, 0.9f) : HUDTheme.TrackBg);
			_flashT[i] = Mathf.Max(0f, _flashT[i] - unscaledDeltaTime * 2.8f);
			_flash[i].color = Color.white.WithAlpha(_flashT[i] * 0.9f);
		}
		_shake = Mathf.Max(0f, _shake - unscaledDeltaTime * 4f);
		_root.anchoredPosition = _rootPos + ((_shake > 0f) ? (Random.insideUnitCircle * 6f * _shake) : Vector2.zero);
		int num11 = Mathf.CeilToInt(current);
		int num12 = Mathf.RoundToInt(num);
		if (num11 != _shownHp || num12 != _shownMax)
		{
			_shownHp = num11;
			_shownMax = num12;
			_value.text = $"{num11}<size=14><color=#{HUDTheme.Hex(HUDTheme.TextDim)}> / {num12}</color></size>";
		}
		_valueFlash = Mathf.Max(0f, _valueFlash - unscaledDeltaTime * 3f);
		_healFlash = Mathf.Max(0f, _healFlash - unscaledDeltaTime * 2f);
		_value.color = Color.Lerp(Color.Lerp(HUDTheme.TextMain, HUDTheme.Heal, _healFlash), HUDTheme.Hot, _valueFlash);
		Color color3 = (flag ? Color.Lerp(HUDTheme.Hot, Color.white, num5 * 0.5f) : color);
		Image plusH = _plusH;
		Color color4 = (_plusV.color = color3);
		plusH.color = color4;
		string text = ((!_health.IsAlive) ? "" : (flag ? "CRITICAL" : (_health.IsRegenerating ? "REGENERATING" : "")));
		TrinketShield.Tick();
		if (_health.IsAlive && TrinketShield.Capacity > 0f && !flag)
		{
			text = ((TrinketShield.Points > 0.5f) ? ("SHIELD " + Mathf.CeilToInt(TrinketShield.Points)) : "SHIELD RECHARGING") + ((text.Length > 0) ? ("  //  " + text) : "");
		}
		if (text != _shownState)
		{
			_shownState = text;
			_state.text = text;
		}
		_state.color = (flag ? HUDTheme.Hot : HUDTheme.Accent).WithAlpha(0.6f + 0.4f * num5);
		_hitFlash = Mathf.Max(0f, _hitFlash - unscaledDeltaTime * 2.2f);
		float b = (flag ? (0.22f + 0.18f * num5) : 0f);
		float a = Mathf.Clamp01(Mathf.Max(_hitFlash * 0.6f, b));
		_vignette.color = HUDTheme.Hot.WithAlpha(a);
		float num13 = ((_health.IsAlive || _health.Downed) ? 0f : 1f);
		_death.alpha = Mathf.MoveTowards(_death.alpha, num13, unscaledDeltaTime * ((num13 > 0f) ? 1.5f : 3f));
		if (!_health.IsAlive && !_health.Downed)
		{
			_deathTimer.text = $"Rebooting in {_health.RespawnIn:0.0}s";
		}
	}
}
