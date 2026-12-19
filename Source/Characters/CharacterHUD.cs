using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Characters;

[RequireComponent(typeof(PlayerCharacter))]
public class CharacterHUD : MonoBehaviour
{
	private PlayerCharacter _pc;

	private Canvas _canvas;

	private RectTransform _card;

	private Image _frame;

	private Image _keyBg;

	private Image _fill;

	private Image _vignette;

	private Image _flash;

	private Text _key;

	private Text _name;

	private Text _state;

	private Text _who;

	private CharacterDefinition _built;

	private float _flashT;

	private float _readyPulse;

	private float _switchT;

	private bool _wasReady = true;

	private CharacterAbility _wasSelected;

	private RectTransform _pips;

	private RectTransform _strip;

	private CanvasGroup _stripGroup;

	private readonly List<Image> _pipImages = new List<Image>();

	private int _stripBuiltFor = -1;

	private void Awake()
	{
		_pc = GetComponent<PlayerCharacter>();
	}

	private void Start()
	{
		Build();
		_pc.AbilityUsed += OnUsed;
		_pc.AbilitySwitched += OnSwitched;
	}

	private void OnDestroy()
	{
		if (_pc != null)
		{
			_pc.AbilityUsed -= OnUsed;
			_pc.AbilitySwitched -= OnSwitched;
		}
		if (_canvas != null)
		{
			Object.Destroy(_canvas.gameObject);
		}
	}

	private void OnEnable()
	{
		if (_canvas != null)
		{
			_canvas.gameObject.SetActive(value: true);
		}
	}

	private void OnDisable()
	{
		if (_canvas != null)
		{
			_canvas.gameObject.SetActive(value: false);
		}
	}

	private void OnUsed()
	{
		_flashT = 1f;
	}

	private void OnSwitched()
	{
		if (!(_canvas == null))
		{
			if (_pc.ActiveAbility != _wasSelected && _wasSelected != null)
			{
				_switchT = 1.8f;
			}
			_wasSelected = _pc.ActiveAbility;
			_stripBuiltFor = -1;
		}
	}

	private void Build()
	{
		GameObject gameObject = new GameObject("Character HUD", typeof(RectTransform))
		{
			layer = 5
		};
		_canvas = gameObject.AddComponent<Canvas>();
		_canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		_canvas.sortingOrder = 49;
		CanvasScaler canvasScaler = gameObject.AddComponent<CanvasScaler>();
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
		canvasScaler.matchWidthOrHeight = 0.5f;
		UIAccess.MarkHud(canvasScaler);
		RectTransform parent = (RectTransform)gameObject.transform;
		_vignette = DeviceUI.Img(parent, Color.clear, HUDTheme.Vignette, "Ability Tint");
		_vignette.rectTransform.FillParent();
		_flash = DeviceUI.Img(parent, Color.clear, null, "Ability Flash");
		_flash.rectTransform.FillParent();
		_card = DeviceUI.Rect(parent, "Ability");
		_card.Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 28f), new Vector2(360f, 96f));
		DeviceUI.Img(_card, new Color(0.02f, 0.03f, 0.05f, 0.82f), DeviceUI.Chamfer, "Bg").rectTransform.FillParent();
		_frame = DeviceUI.Img(_card, Color.white, DeviceUI.ChamferBorder, "Frame");
		_frame.rectTransform.FillParent();
		RectTransform parent2 = DeviceUI.Rect(_card, "Key").Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 4f), new Vector2(64f, 64f));
		_keyBg = DeviceUI.Img(parent2, Color.white, DeviceUI.Chamfer, "Key Bg");
		_keyBg.rectTransform.FillParent();
		_fill = DeviceUI.Img(parent2, new Color(0f, 0f, 0f, 0.65f), null, "Cooldown");
		_fill.rectTransform.anchorMin = Vector2.zero;
		_fill.rectTransform.anchorMax = Vector2.one;
		_fill.rectTransform.pivot = new Vector2(0.5f, 1f);
		RectTransform rectTransform = _fill.rectTransform;
		Vector2 offsetMin = (_fill.rectTransform.offsetMax = Vector2.zero);
		rectTransform.offsetMin = offsetMin;
		_key = DeviceUI.Text(parent2, PlayerCharacter.AbilityKeyName, DeviceFonts.Heavy, 30, Color.white, TextAnchor.MiddleCenter, wrap: false, "Key Label");
		_key.rectTransform.FillParent(4f, 0f, 4f);
		_key.horizontalOverflow = HorizontalWrapMode.Wrap;
		_key.resizeTextForBestFit = true;
		_key.resizeTextMinSize = 10;
		_key.resizeTextMaxSize = 30;
		DeviceUI.Shadow(_key, 1.5f);
		_name = DeviceUI.Text(_card, "", DeviceFonts.Display, 17, Color.white, TextAnchor.UpperLeft, wrap: false, "Ability Name");
		_name.rectTransform.FillParent(92f, 16f, 10f);
		DeviceUI.Shadow(_name, 1.5f);
		_state = DeviceUI.Text(_card, "", DeviceFonts.BodyBold, 19, HUDTheme.TextDim, TextAnchor.UpperLeft, wrap: false, "State");
		_state.rectTransform.FillParent(92f, 40f, 10f);
		_who = DeviceUI.Text(_card, "", DeviceFonts.Display, 10, HUDTheme.TextDim, TextAnchor.UpperLeft, wrap: false, "Character");
		_who.rectTransform.FillParent(92f, 68f, 10f);
		_pips = DeviceUI.Rect(_card, "Ability Pips").Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-14f, 13f), new Vector2(120f, 10f));
		_strip = DeviceUI.Rect(parent, "Ability Switch").Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 132f), new Vector2(360f, 30f));
		_stripGroup = _strip.gameObject.AddComponent<CanvasGroup>();
		_stripGroup.alpha = 0f;
	}

	private void RebuildPips()
	{
		IReadOnlyList<CharacterAbility> activeAbilities = _pc.ActiveAbilities;
		int count = activeAbilities.Count;
		_stripBuiltFor = count * 1000 + _pc.SelectedIndex;
		while (_pipImages.Count < count)
		{
			_pipImages.Add(DeviceUI.Img(_pips, Color.white, DeviceUI.Circle, "Pip"));
		}
		for (int i = 0; i < _pipImages.Count; i++)
		{
			Image image = _pipImages[i];
			bool flag = i < count && count > 1;
			image.gameObject.SetActive(flag);
			if (flag)
			{
				float x = (float)(-(count - 1 - i)) * 14f;
				image.rectTransform.Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(x, 0f), new Vector2(8f, 8f));
				image.color = ((i == _pc.SelectedIndex) ? Color.Lerp(activeAbilities[i].color, Color.white, 0.3f) : new Color(1f, 1f, 1f, 0.22f));
			}
		}
		DeviceUI.Clear(_strip);
		float num = 0f;
		for (int num2 = count - 1; num2 >= 0; num2--)
		{
			CharacterAbility characterAbility = activeAbilities[num2];
			bool flag2 = num2 == _pc.SelectedIndex;
			string text = DeviceUI.Track(characterAbility.abilityName.ToUpperInvariant());
			RectTransform rectTransform = DeviceUI.Rect(_strip, "Chip");
			Text text2 = DeviceUI.Text(rectTransform, text, DeviceFonts.Display, flag2 ? 12 : 10, flag2 ? Color.white : HUDTheme.TextDim, TextAnchor.MiddleCenter, wrap: false, "Name");
			float num3 = text2.preferredWidth + 26f;
			rectTransform.Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f - num, 0f), new Vector2(num3, flag2 ? 30f : 24f));
			Image image2 = DeviceUI.Img(rectTransform, flag2 ? characterAbility.color.Alpha(0.55f) : new Color(0.02f, 0.03f, 0.05f, 0.8f), DeviceUI.Chamfer, "Bg");
			image2.rectTransform.FillParent();
			image2.transform.SetAsFirstSibling();
			text2.rectTransform.FillParent();
			num += num3 + 6f;
		}
	}

	private void LateUpdate()
	{
		if (_canvas == null)
		{
			return;
		}
		CharacterDefinition definition = _pc.Definition;
		bool flag = definition != null && !DeviceScreen.IsOpen && CityPlayerController.Active != null;
		_canvas.enabled = flag;
		if (!flag)
		{
			return;
		}
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		CharacterAbility activeAbility = _pc.ActiveAbility;
		Color accent = definition.accent;
		Color color = ((activeAbility != null) ? activeAbility.color : accent);
		if (_built != definition)
		{
			_built = definition;
			_who.text = DeviceUI.Track(definition.displayName.ToUpperInvariant() + (string.IsNullOrEmpty(definition.role) ? "" : ("  //  " + definition.role.ToUpperInvariant())));
			_who.color = Color.Lerp(accent, Color.white, 0.2f).Alpha(0.85f);
		}
		_card.gameObject.SetActive(!_pc.InVehicle);
		if (_stripBuiltFor != _pc.ActiveAbilities.Count * 1000 + _pc.SelectedIndex)
		{
			RebuildPips();
		}
		_switchT = Mathf.MoveTowards(_switchT, 0f, unscaledDeltaTime);
		_stripGroup.alpha = (_pc.InVehicle ? 0f : Mathf.Clamp01(_switchT / 0.4f));
		if (activeAbility == null)
		{
			_name.text = DeviceUI.Track("NO ACTIVE ABILITY");
			_state.text = "";
			_key.text = "-";
			_fill.rectTransform.anchorMin = new Vector2(0f, 0f);
			_keyBg.color = HUDTheme.TrackBg;
			_frame.color = accent.Alpha(0.35f);
		}
		else
		{
			_name.text = DeviceUI.Track(activeAbility.abilityName.ToUpperInvariant());
			_name.color = Color.Lerp(color, Color.white, 0.35f);
			_key.text = PlayerCharacter.AbilityKeyName;
			CharacterAbility runningAbility = _pc.RunningAbility;
			bool flag2 = runningAbility == activeAbility;
			bool abilityReady = _pc.AbilityReady;
			float value;
			if (flag2)
			{
				string text = activeAbility.Status(_pc);
				_state.text = (string.IsNullOrEmpty(text) ? "ACTIVE" : text.ToUpperInvariant()) + "   " + _pc.ActiveTimeLeft.ToString("0.0") + " s";
				_state.color = Color.Lerp(color, Color.white, 0.5f);
				value = ((activeAbility.duration > 0f) ? (1f - _pc.ActiveTimeLeft / activeAbility.duration) : 0f);
				_keyBg.color = color;
			}
			else if (runningAbility != null)
			{
				_state.text = runningAbility.abilityName.ToUpperInvariant() + " ON   " + _pc.ActiveTimeLeft.ToString("0.0") + " s";
				_state.color = Color.Lerp(runningAbility.color, Color.white, 0.4f);
				float num = _pc.CooldownOf(activeAbility);
				value = ((num > 0f) ? Mathf.Max(_pc.CooldownLeftFor(activeAbility) / num, 0.6f) : 0.6f);
				_keyBg.color = HUDTheme.TrackBg;
			}
			else if (abilityReady)
			{
				_state.text = "READY";
				_state.color = HUDTheme.Heal;
				value = 0f;
				_keyBg.color = Color.Lerp(color * 0.75f, color, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f));
			}
			else
			{
				_state.text = "RECHARGING   " + Mathf.CeilToInt(_pc.CooldownLeft) + " s";
				_state.color = HUDTheme.TextDim;
				float num2 = _pc.CooldownOf(activeAbility);
				value = ((num2 > 0f) ? (_pc.CooldownLeft / num2) : 0f);
				_keyBg.color = HUDTheme.TrackBg;
			}
			_fill.rectTransform.anchorMin = new Vector2(0f, 1f - Mathf.Clamp01(value));
			if (abilityReady && !_wasReady && activeAbility == _wasSelected)
			{
				_readyPulse = 1f;
				HUDAudio.Play(HUDAudio.Pickup, 0.35f, 1.4f);
			}
			_wasReady = abilityReady;
			_wasSelected = activeAbility;
			_readyPulse = Mathf.MoveTowards(_readyPulse, 0f, unscaledDeltaTime * 2f);
			_frame.color = Color.Lerp(accent.Alpha(flag2 ? 0.9f : 0.45f), Color.white, _readyPulse);
		}
		CharacterAbility runningAbility2 = _pc.RunningAbility;
		if (runningAbility2 != null)
		{
			color = runningAbility2.color;
		}
		float target = ((runningAbility2 != null && !(runningAbility2 is StatBoostAbility { tintScreen: false })) ? (0.42f + 0.08f * Mathf.Sin(Time.unscaledTime * 4f)) : 0f);
		float a = Mathf.MoveTowards(_vignette.color.a, target, unscaledDeltaTime * 2.5f);
		_vignette.color = new Color(color.r, color.g, color.b, a);
		_flashT = Mathf.MoveTowards(_flashT, 0f, unscaledDeltaTime * 3f);
		_flash.color = new Color(color.r, color.g, color.b, _flashT * 0.18f);
	}
}
