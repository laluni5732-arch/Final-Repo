using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace GameHUD;

public class AimHUD : MonoBehaviour
{
	private HeldItemController _held;

	private PlayerHealth _health;

	private RectTransform _screen;

	private RectTransform _cross;

	private RectTransform _scope;

	private RectTransform _barL;

	private RectTransform _barR;

	private RectTransform _mask;

	private RectTransform _breathFill;

	private CanvasGroup _crossGroup;

	private CanvasGroup _scopeGroup;

	private readonly RectTransform[] _ticks = new RectTransform[4];

	private Image[] _reticle;

	private Image _breathBg;

	private Image _breathBar;

	private Image _centerDot;

	private Text _zoom;

	private Text _range;

	private Text _breathText;

	private Color _reticleColor;

	private Image[] _crossImgs;

	private int _paletteVersion = -1;

	private float _gap = 12f;

	private float _rangeT;

	private int _lastRange = -2;

	private static Sprite _maskSprite;

	private static Sprite _discSprite;

	public RectTransform ScopeRoot => _scope;

	private static Sprite Mask
	{
		get
		{
			if (_maskSprite != null)
			{
				return _maskSprite;
			}
			Texture2D texture2D = new Texture2D(512, 512, TextureFormat.RGBA32, mipChain: false)
			{
				name = "AimHUD_ScopeMask",
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.DontSave
			};
			Color32[] array = new Color32[262144];
			float num = 235.52f;
			for (int i = 0; i < 512; i++)
			{
				for (int j = 0; j < 512; j++)
				{
					float magnitude = new Vector2((float)j + 0.5f - 256f, (float)i + 0.5f - 256f).magnitude;
					float a = Mathf.Clamp01((magnitude - num) / 1.5f + 0.5f);
					float b = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(num * 0.8f, num, magnitude)) * 0.55f;
					array[i * 512 + j] = new Color32(0, 0, 0, (byte)(Mathf.Clamp01(Mathf.Max(a, b)) * 255f));
				}
			}
			texture2D.SetPixels32(array);
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			_maskSprite = Sprite.Create(texture2D, new Rect(0f, 0f, 512f, 512f), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
			_maskSprite.hideFlags = HideFlags.DontSave;
			return _maskSprite;
		}
	}

	private static Sprite Disc
	{
		get
		{
			if (_discSprite != null)
			{
				return _discSprite;
			}
			Texture2D texture2D = new Texture2D(128, 128, TextureFormat.RGBA32, mipChain: false)
			{
				name = "AimHUD_Disc",
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.DontSave
			};
			Color32[] array = new Color32[16384];
			for (int i = 0; i < 128; i++)
			{
				for (int j = 0; j < 128; j++)
				{
					float num = new Vector2((float)j + 0.5f - 64f, (float)i + 0.5f - 64f).magnitude - 63f;
					array[i * 128 + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(Mathf.Clamp01(0.5f - num) * 255f));
				}
			}
			texture2D.SetPixels32(array);
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			_discSprite = Sprite.Create(texture2D, new Rect(0f, 0f, 128f, 128f), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
			_discSprite.hideFlags = HideFlags.DontSave;
			return _discSprite;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_maskSprite = null;
		_discSprite = null;
	}

	public static AimHUD Build(RectTransform screen, HeldItemController held, PlayerHealth health)
	{
		RectTransform rectTransform = HUDTheme.Rect("Aim HUD", screen).Fill();
		AimHUD aimHUD = rectTransform.gameObject.AddComponent<AimHUD>();
		aimHUD._screen = screen;
		aimHUD._held = held;
		aimHUD._health = health;
		aimHUD.BuildCrosshair(rectTransform);
		aimHUD.BuildScope(screen);
		return aimHUD;
	}

	private void BuildCrosshair(RectTransform parent)
	{
		_cross = HUDTheme.Rect("Crosshair", parent).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));
		_crossGroup = _cross.gameObject.AddComponent<CanvasGroup>();
		_crossGroup.blocksRaycasts = false;
		_crossGroup.alpha = 0f;
		_crossImgs = new Image[5];
		for (int i = 0; i < 4; i++)
		{
			Image image = HUDTheme.Img("Tick", _cross, null, Color.white.WithAlpha(0.92f));
			_crossImgs[i] = image;
			HUDTheme.AddShadow(image, 1f, 0.7f);
			_ticks[i] = image.rectTransform;
			bool flag = i % 2 == 1;
			_ticks[i].sizeDelta = (flag ? new Vector2(2f, 9f) : new Vector2(9f, 2f));
		}
		Image image2 = HUDTheme.Img("Dot", _cross, null, Color.white.WithAlpha(0.95f));
		_crossImgs[4] = image2;
		image2.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 2f));
		HUDTheme.AddShadow(image2, 1f, 0.7f);
	}

	private void BuildScope(RectTransform screen)
	{
		_scope = HUDTheme.Rect("Scope View", screen).Fill();
		_scopeGroup = _scope.gameObject.AddComponent<CanvasGroup>();
		_scopeGroup.blocksRaycasts = false;
		_scopeGroup.alpha = 0f;
		_mask = HUDTheme.Rect("Lens", _scope).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1080f, 1080f));
		HUDTheme.Img("Tint", _mask, Disc, new Color(0.08f, 0.22f, 0.26f, 0.07f)).rectTransform.Fill(43.2f);
		HUDTheme.Img("Mask", _mask, Mask, Color.black).rectTransform.Fill();
		HUDTheme.Img("Edge", _mask, DeviceUI.Ring, HUDTheme.Accent.WithAlpha(0.22f)).rectTransform.Fill(37.8f);
		_barL = HUDTheme.Img("Left", _scope, null, Color.black).rectTransform;
		_barR = HUDTheme.Img("Right", _scope, null, Color.black).rectTransform;
		RectTransform[] array = new RectTransform[2] { _barL, _barR };
		foreach (RectTransform obj in array)
		{
			obj.anchorMin = new Vector2(0f, 0f);
			obj.anchorMax = new Vector2(0f, 1f);
			obj.pivot = new Vector2(0f, 0.5f);
		}
		RectTransform ret = HUDTheme.Rect("Reticle", _mask).Fill();
		List<Image> parts = new List<Image>();
		Bar("H", Vector2.zero, new Vector2(300f, 2f));
		Bar("V", Vector2.zero, new Vector2(2f, 300f));
		float num = 346.80002f;
		Bar("Post L", new Vector2(0f - (150f + num * 0.5f), 0f), new Vector2(num, 8f));
		Bar("Post R", new Vector2(150f + num * 0.5f, 0f), new Vector2(num, 8f));
		Bar("Post B", new Vector2(0f, 0f - (150f + num * 0.5f)), new Vector2(8f, num));
		Bar("Post T", new Vector2(0f, 150f + num * 0.5f), new Vector2(8f, num));
		for (int j = 1; j <= 4; j++)
		{
			float num2 = (float)j * 30f;
			float num3 = ((j % 2 == 0) ? 12f : 7f);
			Bar("Mil", new Vector2(num2, 0f), new Vector2(1.6f, num3));
			Bar("Mil", new Vector2(0f - num2, 0f), new Vector2(1.6f, num3));
			Bar("Mil", new Vector2(0f, 0f - num2), new Vector2(num3, 1.6f));
		}
		_centerDot = HUDTheme.Img("Centre", ret, Disc, Color.white);
		_centerDot.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(5f, 5f));
		parts.Add(_centerDot);
		_reticle = parts.ToArray();
		_zoom = DeviceUI.Text(_mask, "", DeviceFonts.Display, 15, HUDTheme.TextMain, TextAnchor.MiddleLeft, wrap: false, "Zoom");
		_zoom.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(208.656f, -79.488f), new Vector2(160f, 22f));
		_range = DeviceUI.Text(_mask, "", DeviceFonts.Display, 15, HUDTheme.TextMain, TextAnchor.MiddleLeft, wrap: false, "Range");
		_range.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(208.656f, -103.488f), new Vector2(200f, 22f));
		Text[] array2 = new Text[2] { _zoom, _range };
		for (int i = 0; i < array2.Length; i++)
		{
			DeviceUI.Shadow(array2[i], 1.5f);
		}
		RectTransform parent = HUDTheme.Rect("Breath", _mask).Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(208.656f, -141.488f), new Vector2(220f, 30f));
		_breathText = DeviceUI.Text(parent, "", DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperLeft, wrap: false, "Label");
		_breathText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(220f, 16f));
		DeviceUI.Shadow(_breathText, 1.5f);
		_breathBg = HUDTheme.Img("Track", parent, null, HUDTheme.TrackBg);
		_breathBg.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(170f, 4f));
		_breathBar = HUDTheme.Img("Fill", _breathBg.rectTransform, null, HUDTheme.Accent);
		_breathFill = _breathBar.rectTransform;
		_breathFill.anchorMin = Vector2.zero;
		_breathFill.anchorMax = new Vector2(1f, 1f);
		RectTransform breathFill = _breathFill;
		Vector2 offsetMin = (_breathFill.offsetMax = Vector2.zero);
		breathFill.offsetMin = offsetMin;
		Image Bar(string n, Vector2 pos, Vector2 size)
		{
			Image image = HUDTheme.Img(n, ret, null, Color.white);
			image.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
			parts.Add(image);
			return image;
		}
	}

	private void LateUpdate()
	{
		if (_held == null)
		{
			return;
		}
		if (_paletteVersion != GameColors.Version)
		{
			_paletteVersion = GameColors.Version;
			Color crosshair = GameColors.Crosshair;
			for (int i = 0; i < _crossImgs.Length; i++)
			{
				_crossImgs[i].color = crosshair.WithAlpha((i < 4) ? 0.92f : 0.95f);
			}
			_reticleColor = new Color(-1f, -1f, -1f);
		}
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		WeaponDefinition currentWeapon = _held.CurrentWeapon;
		Camera aimCamera = _held.aimCamera;
		CityPlayerController active = CityPlayerController.Active;
		bool flag = _health == null || _health.IsAlive;
		bool flag2 = active != null && active.IsDriving;
		bool uIWantsCursor = CityPlayerController.UIWantsCursor;
		float num = Mathf.SmoothStep(0f, 1f, _held.AimBlend);
		float target = ((currentWeapon != null && !currentWeapon.melee && flag && !flag2 && !uIWantsCursor && aimCamera != null) ? Mathf.Clamp01(1f - num * 2.2f) : 0f);
		_crossGroup.alpha = Mathf.MoveTowards(_crossGroup.alpha, target, unscaledDeltaTime * 10f);
		if (_crossGroup.alpha > 0f && aimCamera != null)
		{
			float height = _screen.rect.height;
			float b = Mathf.Tan(aimCamera.fieldOfView * 0.5f * (MathF.PI / 180f));
			float value = Mathf.Tan(Mathf.Max(0f, _held.CurrentSpread) * (MathF.PI / 180f)) / Mathf.Max(0.0001f, b) * height * 0.5f;
			_gap = Mathf.Lerp(_gap, Mathf.Clamp(value, 5f, 160f) + 4f, unscaledDeltaTime * 18f);
			_ticks[0].anchoredPosition = new Vector2(0f - _gap - 4.5f, 0f);
			_ticks[1].anchoredPosition = new Vector2(0f, 0f - _gap - 4.5f);
			_ticks[2].anchoredPosition = new Vector2(_gap + 4.5f, 0f);
			_ticks[3].anchoredPosition = new Vector2(0f, _gap + 4.5f);
		}
		float num2 = ((flag && !uIWantsCursor) ? _held.ScopeAmount : 0f);
		_scopeGroup.alpha = num2;
		if (num2 <= 0.001f)
		{
			_lastRange = -2;
			return;
		}
		float height2 = _screen.rect.height;
		float width = _screen.rect.width;
		_mask.sizeDelta = new Vector2(height2, height2);
		float x = Mathf.Max(0f, (width - height2) * 0.5f) + 2f;
		_barL.sizeDelta = new Vector2(x, 0f);
		_barL.anchoredPosition = Vector2.zero;
		_barR.anchorMin = new Vector2(1f, 0f);
		_barR.anchorMax = new Vector2(1f, 1f);
		_barR.pivot = new Vector2(1f, 0.5f);
		_barR.sizeDelta = new Vector2(x, 0f);
		_barR.anchoredPosition = Vector2.zero;
		Color color = GameColors.Reticle((currentWeapon != null) ? currentWeapon.reticleColor : new Color(1f, 0.12f, 0.08f));
		if (color != _reticleColor)
		{
			_reticleColor = color;
			Color color2 = Color.Lerp(color, Color.black, 0.35f).WithAlpha(0.9f);
			Image[] reticle = _reticle;
			for (int j = 0; j < reticle.Length; j++)
			{
				reticle[j].color = color2;
			}
			_centerDot.color = Color.Lerp(color, Color.white, 0.25f);
		}
		_zoom.text = DeviceUI.Track(_held.Zoom.ToString("0.0") + "X");
		_rangeT -= unscaledDeltaTime;
		if (_rangeT <= 0f && aimCamera != null)
		{
			_rangeT = 0.1f;
			int num3 = -1;
			RaycastHit[] array = Physics.RaycastAll(aimCamera.transform.position, aimCamera.transform.forward, 900f, -5, QueryTriggerInteraction.Ignore);
			float num4 = float.MaxValue;
			Transform root = aimCamera.transform.root;
			RaycastHit[] array2 = array;
			for (int j = 0; j < array2.Length; j++)
			{
				RaycastHit raycastHit = array2[j];
				if (raycastHit.collider != null && !raycastHit.collider.transform.IsChildOf(root) && raycastHit.distance < num4)
				{
					num4 = raycastHit.distance;
				}
			}
			if (num4 < float.MaxValue)
			{
				num3 = Mathf.RoundToInt(num4);
			}
			if (num3 != _lastRange)
			{
				_lastRange = num3;
				_range.text = DeviceUI.Track("RNG " + ((num3 < 0) ? "---" : (num3 + " M")));
			}
		}
		float breath = _held.Breath;
		_breathFill.anchorMax = new Vector2(breath, 1f);
		_breathBar.color = (_held.BreathExhausted ? HUDTheme.Hot : (_held.HoldingBreath ? Color.white : HUDTheme.Accent));
		_breathText.text = DeviceUI.Track(_held.BreathExhausted ? "OUT OF BREATH" : (_held.HoldingBreath ? "HOLDING BREATH" : "SHIFT  HOLD BREATH"));
		_breathText.color = (_held.BreathExhausted ? HUDTheme.Hot : HUDTheme.TextDim);
	}
}
