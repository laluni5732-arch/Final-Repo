using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Characters
{
    /// <summary>
    /// In-game HUD for the player's character (bottom-right): the active ability with its key, cooldown and status,
    /// the character's name, and a screen tint while an active ability is on. Added by <see cref="PlayerCharacter"/>.
    /// </summary>
    [RequireComponent(typeof(PlayerCharacter))]
    public class CharacterHUD : MonoBehaviour
    {
        PlayerCharacter _pc;
        Canvas _canvas;
        RectTransform _card;
        Image _frame, _keyBg, _fill, _vignette, _flash;
        Text _key, _name, _state, _who;
        CharacterDefinition _built;
        float _flashT, _readyPulse, _switchT;
        bool _wasReady = true;
        CharacterAbility _wasSelected;
        RectTransform _pips, _strip;
        CanvasGroup _stripGroup;
        readonly System.Collections.Generic.List<Image> _pipImages = new System.Collections.Generic.List<Image>();
        int _stripBuiltFor = -1;

        void Awake() => _pc = GetComponent<PlayerCharacter>();

        void Start()
        {
            Build();
            _pc.AbilityUsed += OnUsed;
            _pc.AbilitySwitched += OnSwitched;
        }

        void OnDestroy()
        {
            if (_pc != null) { _pc.AbilityUsed -= OnUsed; _pc.AbilitySwitched -= OnSwitched; }
            if (_canvas != null) Destroy(_canvas.gameObject);
        }

        void OnEnable() { if (_canvas != null) _canvas.gameObject.SetActive(true); }
        void OnDisable() { if (_canvas != null) _canvas.gameObject.SetActive(false); }   // the player object was switched off

        void OnUsed() => _flashT = 1f;

        void OnSwitched()
        {
            if (_canvas == null) return;
            if (_pc.ActiveAbility != _wasSelected && _wasSelected != null) _switchT = 1.8f;
            _wasSelected = _pc.ActiveAbility;
            _stripBuiltFor = -1;
        }

        void Build()
        {
            var go = new GameObject("Character HUD", typeof(RectTransform)) { layer = 5 };
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 49;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            GameHUD.UIAccess.MarkHud(scaler);   // HUD Size scales it
            var root = (RectTransform)go.transform;

            // Screen tint while an ability is on.
            _vignette = DeviceUI.Img(root, Color.clear, HUDTheme.Vignette, "Ability Tint");
            _vignette.rectTransform.FillParent();
            _flash = DeviceUI.Img(root, Color.clear, null, "Ability Flash");
            _flash.rectTransform.FillParent();

            // Ability card, bottom-right.
            _card = DeviceUI.Rect(root, "Ability");
            _card.Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 28f), new Vector2(360f, 96f));
            DeviceUI.Img(_card, new Color(0.02f, 0.03f, 0.05f, 0.82f), DeviceUI.Chamfer, "Bg").rectTransform.FillParent();
            _frame = DeviceUI.Img(_card, Color.white, DeviceUI.ChamferBorder, "Frame");
            _frame.rectTransform.FillParent();

            var keyBox = DeviceUI.Rect(_card, "Key").Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 4f), new Vector2(64f, 64f));
            _keyBg = DeviceUI.Img(keyBox, Color.white, DeviceUI.Chamfer, "Key Bg");
            _keyBg.rectTransform.FillParent();
            _fill = DeviceUI.Img(keyBox, new Color(0f, 0f, 0f, 0.65f), null, "Cooldown");
            _fill.rectTransform.anchorMin = Vector2.zero;
            _fill.rectTransform.anchorMax = Vector2.one;
            _fill.rectTransform.pivot = new Vector2(0.5f, 1f);
            _fill.rectTransform.offsetMin = _fill.rectTransform.offsetMax = Vector2.zero;
            _key = DeviceUI.Text(keyBox, PlayerCharacter.AbilityKeyName, DeviceFonts.Heavy, 30, Color.white, TextAnchor.MiddleCenter, false, "Key Label");
            _key.rectTransform.FillParent(4f, 0f, 4f, 0f);
            // Rebound keys can have long names ("L SHIFT", "MOUSE 4"): shrink to fit the key cap.
            _key.horizontalOverflow = HorizontalWrapMode.Wrap;
            _key.resizeTextForBestFit = true;
            _key.resizeTextMinSize = 10;
            _key.resizeTextMaxSize = 30;
            DeviceUI.Shadow(_key, 1.5f);

            _name = DeviceUI.Text(_card, "", DeviceFonts.Display, 17, Color.white, TextAnchor.UpperLeft, false, "Ability Name");
            _name.rectTransform.FillParent(92f, 16f, 10f, 0f);
            DeviceUI.Shadow(_name, 1.5f);
            _state = DeviceUI.Text(_card, "", DeviceFonts.BodyBold, 19, HUDTheme.TextDim, TextAnchor.UpperLeft, false, "State");
            _state.rectTransform.FillParent(92f, 40f, 10f, 0f);
            _who = DeviceUI.Text(_card, "", DeviceFonts.Display, 10, HUDTheme.TextDim, TextAnchor.UpperLeft, false, "Character");
            _who.rectTransform.FillParent(92f, 68f, 10f, 0f);

            // One dot per unlocked active ability (the selected one lit), top-right of the card.
            _pips = DeviceUI.Rect(_card, "Ability Pips").Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-14f, 13f), new Vector2(120f, 10f));

            // Names of all your abilities, shown for a moment when you switch.
            _strip = DeviceUI.Rect(root, "Ability Switch").Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 132f), new Vector2(360f, 30f));
            _stripGroup = _strip.gameObject.AddComponent<CanvasGroup>();
            _stripGroup.alpha = 0f;
        }

        void RebuildPips()
        {
            var list = _pc.ActiveAbilities;
            int n = list.Count;
            _stripBuiltFor = n * 1000 + _pc.SelectedIndex;
            while (_pipImages.Count < n)
                _pipImages.Add(DeviceUI.Img(_pips, Color.white, DeviceUI.Circle, "Pip"));
            for (int i = 0; i < _pipImages.Count; i++)
            {
                var img = _pipImages[i];
                bool on = i < n && n > 1;
                img.gameObject.SetActive(on);
                if (!on) continue;
                float x = -(n - 1 - i) * 14f;
                img.rectTransform.Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(x, 0f), new Vector2(8f, 8f));
                img.color = i == _pc.SelectedIndex ? Color.Lerp(list[i].color, Color.white, 0.3f) : new Color(1f, 1f, 1f, 0.22f);
            }

            // Switch strip: a chip per ability, the selected one bright.
            DeviceUI.Clear(_strip);
            float x0 = 0f;
            for (int i = n - 1; i >= 0; i--)
            {
                var a = list[i];
                bool sel = i == _pc.SelectedIndex;
                string label = DeviceUI.Track(a.abilityName.ToUpperInvariant());
                var chip = DeviceUI.Rect(_strip, "Chip");
                var t = DeviceUI.Text(chip, label, DeviceFonts.Display, sel ? 12 : 10, sel ? Color.white : HUDTheme.TextDim, TextAnchor.MiddleCenter, false, "Name");
                float w = t.preferredWidth + 26f;
                chip.Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-x0, 0f), new Vector2(w, sel ? 30f : 24f));
                var bg = DeviceUI.Img(chip, sel ? a.color.Alpha(0.55f) : new Color(0.02f, 0.03f, 0.05f, 0.8f), DeviceUI.Chamfer, "Bg");
                bg.rectTransform.FillParent();
                bg.transform.SetAsFirstSibling();
                t.rectTransform.FillParent();
                x0 += w + 6f;
            }
        }

        void LateUpdate()
        {
            if (_canvas == null) return;
            var def = _pc.Definition;
            bool show = def != null && !DeviceScreen.IsOpen && CityPlayerController.Active != null;
            _canvas.enabled = show;
            if (!show) return;
            float dt = Time.unscaledDeltaTime;
            var a = _pc.ActiveAbility;
            var accent = def.accent;
            var color = a != null ? a.color : accent;

            if (_built != def)
            {
                _built = def;
                _who.text = DeviceUI.Track(def.displayName.ToUpperInvariant() + (string.IsNullOrEmpty(def.role) ? "" : "  //  " + def.role.ToUpperInvariant()));
                _who.color = Color.Lerp(accent, Color.white, 0.2f).Alpha(0.85f);
            }
            // In a car abilities are off and the dashboard takes this corner.
            _card.gameObject.SetActive(!_pc.InVehicle);
            if (_stripBuiltFor != _pc.ActiveAbilities.Count * 1000 + _pc.SelectedIndex) RebuildPips();
            _switchT = Mathf.MoveTowards(_switchT, 0f, dt);
            _stripGroup.alpha = _pc.InVehicle ? 0f : Mathf.Clamp01(_switchT / 0.4f);

            if (a == null)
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
                _name.text = DeviceUI.Track(a.abilityName.ToUpperInvariant());
                _name.color = Color.Lerp(color, Color.white, 0.35f);
                _key.text = PlayerCharacter.AbilityKeyName;
                var runningOne = _pc.RunningAbility;
                bool running = runningOne == a, ready = _pc.AbilityReady;
                float fill;
                if (running)
                {
                    string status = a.Status(_pc);
                    _state.text = (string.IsNullOrEmpty(status) ? "ACTIVE" : status.ToUpperInvariant()) + "   " + _pc.ActiveTimeLeft.ToString("0.0") + " s";
                    _state.color = Color.Lerp(color, Color.white, 0.5f);
                    fill = a.duration > 0f ? 1f - _pc.ActiveTimeLeft / a.duration : 0f;
                    _keyBg.color = color;
                }
                else if (runningOne != null)
                {
                    // Another of your abilities is still on: this one waits for it.
                    _state.text = runningOne.abilityName.ToUpperInvariant() + " ON   " + _pc.ActiveTimeLeft.ToString("0.0") + " s";
                    _state.color = Color.Lerp(runningOne.color, Color.white, 0.4f);
                    float cd = _pc.CooldownOf(a);
                    fill = cd > 0f ? Mathf.Max(_pc.CooldownLeftFor(a) / cd, 0.6f) : 0.6f;
                    _keyBg.color = HUDTheme.TrackBg;
                }
                else if (ready)
                {
                    _state.text = "READY";
                    _state.color = HUDTheme.Heal;
                    fill = 0f;
                    _keyBg.color = Color.Lerp(color * 0.75f, color, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f));
                }
                else
                {
                    _state.text = "RECHARGING   " + Mathf.CeilToInt(_pc.CooldownLeft) + " s";
                    _state.color = HUDTheme.TextDim;
                    float cd = _pc.CooldownOf(a);
                    fill = cd > 0f ? _pc.CooldownLeft / cd : 0f;
                    _keyBg.color = HUDTheme.TrackBg;
                }
                // Dark overlay drains from the top as it recharges / runs out.
                _fill.rectTransform.anchorMin = new Vector2(0f, 1f - Mathf.Clamp01(fill));
                if (ready && !_wasReady && a == _wasSelected) { _readyPulse = 1f; HUDAudio.Play(HUDAudio.Pickup, 0.35f, 1.4f); }
                _wasReady = ready;
                _wasSelected = a;
                _readyPulse = Mathf.MoveTowards(_readyPulse, 0f, dt * 2f);
                _frame.color = Color.Lerp(accent.Alpha(running ? 0.9f : 0.45f), Color.white, _readyPulse);
            }

            // Tint: on while the ability runs, plus a quick flash when it's used.
            var on = _pc.RunningAbility;
            if (on != null) color = on.color;
            float tint = on != null && !(on is StatBoostAbility sb && !sb.tintScreen) ? 0.42f + 0.08f * Mathf.Sin(Time.unscaledTime * 4f) : 0f;
            var vc = _vignette.color;
            float va = Mathf.MoveTowards(vc.a, tint, dt * 2.5f);
            _vignette.color = new Color(color.r, color.g, color.b, va);
            _flashT = Mathf.MoveTowards(_flashT, 0f, dt * 3f);
            _flash.color = new Color(color.r, color.g, color.b, _flashT * 0.18f);
        }
    }
}
