using System;
using System.Collections.Generic;
using Devices;
using GameMenu;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Characters
{
    /// <summary>
    /// The character select screen shown after NEW GAME: every selectable character (see <see cref="CharacterRoster"/>)
    /// as a card, a live turning 3D preview, the bio, stats and abilities of the one highlighted, and START.
    /// Built in code; it reads everything from the CharacterDefinition assets, so new characters show up by themselves.
    /// </summary>
    public class CharacterSelectScreen : MonoBehaviour
    {
        Action _onBack;
        Action<CharacterDefinition> _onStart;
        CanvasGroup _group;
        RectTransform _list, _details, _previewArea;
        RawImage _previewImage;
        Text _name, _title, _startLabel;
        Image _previewFrame, _nameGlowBar;
        Button _start;
        CharacterStudio.Preview _preview;
        readonly List<Card> _cards = new List<Card>();
        IReadOnlyList<CharacterDefinition> _roster;
        int _index;
        float _fade, _drag, _idleSpin = 1f, _openedAt;
        bool _starting;

        public bool IsOpen { get; private set; }
        public CharacterDefinition Current => _roster != null && _index >= 0 && _index < _roster.Count ? _roster[_index] : null;

        sealed class Card
        {
            public CharacterDefinition def;
            public Image bg, border, bar;
            public Text name, role;
            public RawImage portrait;
        }

        public static CharacterSelectScreen Create(Transform parent, Action onBack, Action<CharacterDefinition> onStart)
        {
            var rt = DeviceUI.Rect(parent, "Character Select").FillParent();
            var s = rt.gameObject.AddComponent<CharacterSelectScreen>();
            s._onBack = onBack;
            s._onStart = onStart;
            s.Build();
            rt.gameObject.SetActive(false);
            return s;
        }

        // ================================================================== open / close

        public void Open(string preselectId = null)
        {
            _roster = CharacterRoster.Selectable;
            IsOpen = true;
            _starting = false;
            _openedAt = Time.unscaledTime;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            _fade = 0f;
            _group.alpha = 0f;
            _group.interactable = true;
            BuildCards();
            _preview?.Dispose();
            _preview = CharacterStudio.BeginPreview();
            _previewImage.texture = _preview != null ? _preview.Texture : null;
            int pre = 0;
            for (int i = 0; i < _roster.Count; i++) if (_roster[i].Id == preselectId) pre = i;
            Select(pre, false);
            // No open whoosh here: the player asked for a silent select screen.
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _preview?.Dispose();
            _preview = null;
            gameObject.SetActive(false);
            // (silent close too)
            _onBack?.Invoke();
        }

        void OnDestroy() => _preview?.Dispose();

        /// <summary>Highlights a character (as if its card was clicked).</summary>
        public void Choose(CharacterDefinition def)
        {
            if (_roster == null) return;
            for (int i = 0; i < _roster.Count; i++) if (_roster[i] == def) { Select(i, false); return; }
        }

        /// <summary>Starts the game as the highlighted character (as if START was pressed).</summary>
        public void Confirm() => StartGame();

        void StartGame()
        {
            var def = Current;
            if (_starting || def == null) return;
            _starting = true;
            _group.interactable = false;
            MenuTheme.ClickSound();
            _onStart?.Invoke(def);
        }

        // ================================================================== layout

        void Build()
        {
            _group = gameObject.AddComponent<CanvasGroup>();
            var dim = DeviceUI.Img(transform, new Color(0.004f, 0.008f, 0.018f, 0.86f), null, "Dim", raycast: true);
            dim.rectTransform.FillParent();
            var root = (RectTransform)transform;

            var kicker = DeviceUI.Text(root, DeviceUI.Track("NEW GAME  //  CHOOSE YOUR HUNTER"), MenuTheme.BodyBold, 18, MenuTheme.Accent, TextAnchor.UpperLeft, false, "Kicker");
            kicker.rectTransform.TopStrip(48f, 26f, 90f, 90f);
            var title = DeviceUI.Text(root, "SELECT CHARACTER", MenuTheme.Title, 54, MenuTheme.Text, TextAnchor.UpperLeft, false, "Title");
            title.rectTransform.TopStrip(74f, 70f, 90f, 90f);
            DeviceUI.AddGlow(title, MenuTheme.Accent, 0.6f);
            DeviceUI.Shadow(title, 3f, 0.7f);
            var note = DeviceUI.Text(root, "Your hunter for this whole playthrough. Each one plays differently.", MenuTheme.Body, 20, MenuTheme.Dim, TextAnchor.UpperRight, false, "Note");
            note.rectTransform.TopStrip(92f, 30f, 90f, 90f);
            var line = DeviceUI.Img(root, MenuTheme.Accent.Alpha(0.25f), null, "Rule");
            line.rectTransform.TopStrip(150f, 1f, 90f, 90f);

            // Left: the roster.
            var scroll = DeviceUI.Scroll(root, out _list, 14f, new RectOffset(0, 10, 4, 4), MenuTheme.Accent.Alpha(0.5f), "Roster");
            ((RectTransform)scroll.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(90f, -172f), new Vector2(430f, 770f));

            // Centre: the live preview.
            _previewArea = DeviceUI.Rect(root, "Preview").Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-70f, -172f), new Vector2(640f, 790f));
            DeviceUI.Img(_previewArea, new Color(0.025f, 0.035f, 0.055f, 1f), DeviceUI.Chamfer, "Bg").rectTransform.FillParent();
            var mask = DeviceUI.Rect(_previewArea, "Mask").FillParent(3f, 3f, 3f, 3f);
            mask.gameObject.AddComponent<RectMask2D>();
            _previewImage = DeviceUI.Rect(mask, "Render").gameObject.AddComponent<RawImage>();
            _previewImage.rectTransform.FillParent();
            var fit = _previewImage.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = 760f / 940f;
            var drag = _previewArea.gameObject.AddComponent<DragArea>();
            drag.dragged = dx => { _drag += dx * 0.35f; _idleSpin = 0f; };
            var shade = DeviceUI.Img(_previewArea, new Color(0f, 0.005f, 0.015f, 0.9f), MenuTheme.FadeUp, "Name Shade");
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = new Vector2(1f, 0f);
            shade.rectTransform.pivot = new Vector2(0.5f, 0f);
            shade.rectTransform.sizeDelta = new Vector2(0f, 220f);
            shade.raycastTarget = false;
            _previewFrame = DeviceUI.Img(_previewArea, Color.white, DeviceUI.ChamferBorder, "Frame");
            _previewFrame.rectTransform.FillParent();
            _name = DeviceUI.Text(_previewArea, "", MenuTheme.Title, 46, Color.white, TextAnchor.LowerCenter, false, "Name");
            _name.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 74f), new Vector2(620f, 64f));
            DeviceUI.Shadow(_name, 3f, 0.8f);
            _title = DeviceUI.Text(_previewArea, "", MenuTheme.BodyBold, 22, MenuTheme.Dim, TextAnchor.LowerCenter, false, "Title");
            _title.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 42f), new Vector2(620f, 30f));
            _nameGlowBar = DeviceUI.Img(_previewArea, Color.white, null, "Bar");
            _nameGlowBar.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(180f, 3f));
            Arrow(_previewArea, "<", -1);
            Arrow(_previewArea, ">", 1);
            var dragHint = DeviceUI.Text(_previewArea, DeviceUI.Track("DRAG TO TURN"), MenuTheme.Display, 10, MenuTheme.Faint, TextAnchor.UpperCenter, false, "Drag Hint");
            dragHint.rectTransform.TopStrip(16f, 20f);

            // Right: bio, stats, abilities.
            var detailScroll = DeviceUI.Scroll(root, out _details, 10f, new RectOffset(0, 16, 4, 12), MenuTheme.Accent.Alpha(0.5f), "Details");
            ((RectTransform)detailScroll.transform).Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-90f, -168f), new Vector2(560f, 736f));

            // Bottom right: BACK / START.
            var buttons = DeviceUI.Rect(root, "Buttons").Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-90f, 106f), new Vector2(560f, 58f));
            DeviceUI.HStack(buttons, 16f, null, TextAnchor.MiddleRight);
            var back = DeviceUI.Button(buttons, DeviceUI.Track("BACK"), ButtonLook.Outline(MenuTheme.Accent, new Color(0.03f, 0.06f, 0.08f)), Close, MenuTheme.Display, 15);
            back.Layout(-1f, 170f);
            _start = DeviceUI.Button(buttons, DeviceUI.Track("START"), ButtonLook.Solid(MenuTheme.Accent, Color.black), StartGame, MenuTheme.Display, 15);
            _start.Layout(-1f, 374f);
            _startLabel = _start.GetComponentInChildren<Text>(true);

            var keys = DeviceUI.Text(root, "ARROWS / A D  SWITCH     DRAG  TURN     ENTER  START     ESC  BACK", MenuTheme.Body, 17, MenuTheme.Faint, TextAnchor.LowerCenter, false, "Keys");
            keys.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(1000f, 24f));
        }

        void Arrow(RectTransform parent, string label, int dir)
        {
            var rt = DeviceUI.Rect(parent, "Arrow " + label).Anchor(new Vector2(dir < 0 ? 0f : 1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(dir * -34f, 0f), new Vector2(54f, 90f));
            var bg = DeviceUI.Img(rt, new Color(0f, 0f, 0f, 0.35f), DeviceUI.Chamfer, "Bg");
            bg.rectTransform.FillParent();
            var t = DeviceUI.Text(rt, label, MenuTheme.Title, 34, MenuTheme.Text, TextAnchor.MiddleCenter);
            t.rectTransform.FillParent();
            DeviceUI.Clickable(rt, () => Step(dir), bg, new Color(0f, 0f, 0f, 0.35f), MenuTheme.Accent.Alpha(0.3f));
        }

        void BuildCards()
        {
            DeviceUI.Clear(_list);
            _cards.Clear();
            for (int i = 0; i < _roster.Count; i++)
            {
                var def = _roster[i];
                int index = i;
                var card = new Card { def = def };
                var rt = DeviceUI.Rect(_list, "Card " + def.displayName);
                rt.Layout(150f);
                card.bg = DeviceUI.Img(rt, MenuTheme.PanelBg, DeviceUI.Chamfer, "Bg");
                card.bg.rectTransform.FillParent();
                card.bar = DeviceUI.Img(rt, def.accent, null, "Accent");
                card.bar.rectTransform.anchorMin = new Vector2(0f, 0f);
                card.bar.rectTransform.anchorMax = new Vector2(0f, 1f);
                card.bar.rectTransform.pivot = new Vector2(0f, 0.5f);
                card.bar.rectTransform.sizeDelta = new Vector2(4f, -24f);

                var pr = DeviceUI.Rect(rt, "Portrait").Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(104f, 130f));
                DeviceUI.Img(pr, Color.black, null, "Portrait Bg").rectTransform.FillParent();
                card.portrait = DeviceUI.Rect(pr, "Image").gameObject.AddComponent<RawImage>();
                card.portrait.rectTransform.FillParent();
                card.portrait.raycastTarget = false;
                card.portrait.texture = CharacterStudio.Portrait(def, Color.Lerp(new Color(0.03f, 0.04f, 0.06f), def.accent, 0.18f));

                card.role = DeviceUI.Text(rt, DeviceUI.Track((def.role ?? "").ToUpperInvariant()), MenuTheme.Display, 11, def.accent, TextAnchor.UpperLeft, false, "Role");
                card.role.rectTransform.FillParent(136f, 22f, 12f, 0f);
                card.name = DeviceUI.Text(rt, def.displayName, MenuTheme.Display, 23, MenuTheme.Text, TextAnchor.UpperLeft, true, "Name");
                card.name.rectTransform.FillParent(136f, 44f, 12f, 0f);
                var sub = DeviceUI.Text(rt, def.title, MenuTheme.Body, 18, MenuTheme.Dim, TextAnchor.UpperLeft, true, "Title");
                sub.rectTransform.FillParent(136f, 104f, 12f, 0f);

                card.border = DeviceUI.Img(rt, Color.white, DeviceUI.ChamferBorder, "Border");
                card.border.rectTransform.FillParent();
                DeviceUI.Clickable(rt, () => Select(index, true));
                var hover = rt.gameObject.AddComponent<PointerEnterCallback>();
                hover.onEnter = () => { if (index != _index) MenuTheme.HoverSound(); };
                _cards.Add(card);
            }
            if (_roster.Count == 0)
            {
                var t = DeviceUI.Text(_list, "No characters found. Add CharacterDefinition assets to a Resources/Characters folder.", MenuTheme.Body, 20, MenuTheme.Dim, TextAnchor.UpperLeft, true);
                t.Layout(80f);
            }
        }

        // ================================================================== selection

        void Step(int dir)
        {
            if (_roster == null || _roster.Count == 0) return;
            Select((_index + dir + _roster.Count) % _roster.Count, true);
        }

        void Select(int index, bool sound)
        {
            if (_roster == null || _roster.Count == 0) { _start.interactable = false; return; }
            _index = Mathf.Clamp(index, 0, _roster.Count - 1);
            var def = Current;
            if (sound) MenuTheme.ClickSound();
            for (int i = 0; i < _cards.Count; i++)
            {
                var c = _cards[i];
                bool on = i == _index;
                c.bg.color = on ? Color.Lerp(MenuTheme.PanelBg, c.def.accent, 0.14f) : MenuTheme.PanelBg;
                c.border.color = on ? c.def.accent : MenuTheme.Accent.Alpha(0.12f);
                c.bar.gameObject.SetActive(on);
                c.name.color = on ? Color.white : MenuTheme.Text;
            }
            _preview?.Show(def);
            _idleSpin = 1f;
            _name.text = def.displayName.ToUpperInvariant();
            _name.color = Color.Lerp(def.accent, Color.white, 0.35f);
            _title.text = def.title;
            _nameGlowBar.color = def.accent;
            _previewFrame.color = def.accent.Alpha(0.55f);
            _start.interactable = true;
            _start.colors = DeviceUI.Tints(def.accent, Color.Lerp(def.accent, Color.white, 0.2f), Color.Lerp(def.accent, Color.black, 0.2f));
            _startLabel.text = DeviceUI.Track("START AS " + def.displayName.ToUpperInvariant());
            _startLabel.color = new Color(0.02f, 0.02f, 0.03f);
            BuildDetails(def);
        }

        void BuildDetails(CharacterDefinition def)
        {
            DeviceUI.Clear(_details);
            var role = DeviceUI.Text(_details, DeviceUI.Track((def.role ?? "").ToUpperInvariant() + "  //  " + def.displayName.ToUpperInvariant()), MenuTheme.Display, 13, def.accent, TextAnchor.UpperLeft);
            role.Layout(22f);
            if (!string.IsNullOrEmpty(def.bio))
            {
                var bio = DeviceUI.Text(_details, def.bio, MenuTheme.Body, 20, MenuTheme.Text, TextAnchor.UpperLeft, true, "Bio");
                bio.lineSpacing = 1.05f;
                bio.Layout(-1f, -1f, 1f);
                bio.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }

            Header("STATS");
            var s = def.PassiveStats;
            StatRow("HEALTH", Mathf.Clamp01(s.maxHealth / 180f), Mathf.RoundToInt(s.maxHealth) + " HP", def.accent);
            StatRow("SPEED", Rel(s.moveSpeed), Pct(s.moveSpeed), def.accent);
            StatRow("JUMP", Rel(s.jumpHeight), Pct(s.jumpHeight), def.accent);
            StatRow("DAMAGE", Rel(s.damage), Pct(s.damage), def.accent);
            StatRow("TOUGHNESS", Rel(1f / Mathf.Max(0.05f, s.damageTaken)), s.damageTaken < 0.995f ? "-" + Mathf.RoundToInt((1f - s.damageTaken) * 100f) + "% DMG TAKEN" : s.damageTaken > 1.005f ? "+" + Mathf.RoundToInt((s.damageTaken - 1f) * 100f) + "% DMG TAKEN" : "NORMAL", def.accent);
            StatRow("STEALTH", Rel(1f / Mathf.Max(0.05f, s.noticeDistance)), s.noticeDistance < 0.995f ? "SPOTTED AT " + Mathf.RoundToInt(s.noticeDistance * 100f) + "% RANGE" : "NORMAL", def.accent);

            Header("ABILITIES");
            if (def.activeAbility != null) AbilityEntry(def.activeAbility, true);
            foreach (var a in def.passiveAbilities) if (a != null) AbilityEntry(a, false);
            if (def.activeAbility == null && def.passiveAbilities.Count == 0)
                DeviceUI.Text(_details, "No special abilities.", MenuTheme.Body, 19, MenuTheme.Dim, TextAnchor.UpperLeft).Layout(26f);
            _details.anchoredPosition = Vector2.zero;
        }

        static float Rel(float multiplier) => Mathf.Clamp01(0.5f + Mathf.Log(Mathf.Max(0.05f, multiplier)) * 0.9f);

        static string Pct(float multiplier)
        {
            int p = Mathf.RoundToInt((multiplier - 1f) * 100f);
            return p == 0 ? "NORMAL" : (p > 0 ? "+" : "") + p + "%";
        }

        void Header(string text)
        {
            var rt = DeviceUI.Rect(_details, text);
            rt.Layout(30f);
            var t = DeviceUI.Text(rt, DeviceUI.Track(text), MenuTheme.Display, 13, MenuTheme.Accent, TextAnchor.LowerLeft);
            t.rectTransform.FillParent(0f, 0f, 0f, 8f);
            var l = DeviceUI.Img(rt, MenuTheme.Accent.Alpha(0.2f), null, "Line");
            l.rectTransform.anchorMin = new Vector2(0f, 0f);
            l.rectTransform.anchorMax = new Vector2(1f, 0f);
            l.rectTransform.sizeDelta = new Vector2(0f, 1f);
        }

        void StatRow(string label, float fraction, string value, Color accent)
        {
            var rt = DeviceUI.Rect(_details, label);
            rt.Layout(20f);
            var l = DeviceUI.Text(rt, DeviceUI.Track(label), MenuTheme.Display, 11, MenuTheme.Dim, TextAnchor.MiddleLeft);
            l.rectTransform.FillParent(0f, 0f, 0f, 0f);
            var track = DeviceUI.Img(rt, MenuTheme.Track, null, "Track");
            track.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            track.rectTransform.offsetMin = new Vector2(150f, -4f);
            track.rectTransform.offsetMax = new Vector2(-190f, 4f);
            var fill = DeviceUI.Img(track.transform, accent, null, "Fill");
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.02f, fraction), 1f);
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            var mid = DeviceUI.Img(track.transform, new Color(1f, 1f, 1f, 0.35f), null, "Normal");
            mid.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            mid.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            mid.rectTransform.sizeDelta = new Vector2(2f, 6f);
            var v = DeviceUI.Text(rt, value, MenuTheme.BodyBold, 17, value == "NORMAL" ? MenuTheme.Faint : MenuTheme.Text, TextAnchor.MiddleRight);
            v.rectTransform.FillParent(0f, 0f, 0f, 0f);
        }

        void AbilityEntry(CharacterAbility a, bool active)
        {
            var box = DeviceUI.Rect(_details, a.abilityName);
            DeviceUI.VStack(box, 2f, new RectOffset(18, 6, 4, 4));
            box.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var bar = DeviceUI.Img(box, a.color, null, "Bar");
            bar.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            bar.rectTransform.anchorMin = new Vector2(0f, 0f);
            bar.rectTransform.anchorMax = new Vector2(0f, 1f);
            bar.rectTransform.pivot = new Vector2(0f, 0.5f);
            bar.rectTransform.sizeDelta = new Vector2(3f, 0f);

            string chip = active ? "ACTIVE  [" + PlayerCharacter.AbilityKeyName + "]" : "PASSIVE";
            var head = DeviceUI.Text(box, "<size=11><color=#" + ColorUtility.ToHtmlStringRGB(active ? a.color : MenuTheme.Dim) + ">" + DeviceUI.Track(chip) + "</color></size>    " + a.abilityName.ToUpperInvariant(),
                                     MenuTheme.Display, 16, Color.Lerp(a.color, Color.white, 0.45f), TextAnchor.UpperLeft, true, "Name");
            head.Layout(22f);
            var desc = DeviceUI.Text(box, a.description, MenuTheme.Body, 18, MenuTheme.Text, TextAnchor.UpperLeft, true, "Description");
            desc.Layout(-1f, -1f, 1f);
            desc.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            string extra = string.Join("  //  ", new[] { a.TimingText, a.Details }).Trim(' ', '/');
            if (!string.IsNullOrEmpty(extra))
            {
                var d = DeviceUI.Text(box, extra, MenuTheme.Body, 15, MenuTheme.Dim, TextAnchor.UpperLeft, true, "Detail");
                d.Layout(-1f, -1f, 1f);
                d.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
        }

        // ================================================================== per frame

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _fade = Mathf.MoveTowards(_fade, 1f, dt * 6f);
            _group.alpha = _fade;
            _idleSpin = Mathf.MoveTowards(_idleSpin, 1f, dt * 0.4f);
            _preview?.Update(14f * _idleSpin, _drag);
            _drag = 0f;
            // Ignore keys for a moment after opening: the Enter that chose NEW GAME mustn't also press START.
            if (!IsOpen || _starting || Time.unscaledTime - _openedAt < 0.3f) return;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) Step(-1);
            if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) Step(1);
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) StartGame();
            if (kb.escapeKey.wasPressedThisFrame) Close();
#endif
        }

        /// <summary>Reports horizontal drags on the preview (turns the model).</summary>
        class DragArea : MonoBehaviour, IDragHandler
        {
            public Action<float> dragged;
            public void OnDrag(PointerEventData e) => dragged?.Invoke(-e.delta.x);
        }
    }
}
