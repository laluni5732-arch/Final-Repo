using System;
using System.Collections.Generic;
using Characters;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Progression
{
    /// <summary>
    /// Skills &amp; Level (K by default): your level and XP, skill points to spend on the skill tree (four branches
    /// of stat upgrades), active abilities to unlock and select, and feats (milestones that pay extra skill points).
    /// Pauses the game when playing alone.
    /// </summary>
    public class SkillsWindow : OverlayWindow
    {
        protected override bool PauseWorld => true;
        protected override GameAction? ToggleKey => GameAction.SkillsMenu;
        protected override int SortingOrder => 63;

        enum Tab { Skills, Abilities, Feats }

        const float W = 1440f, H = 860f, Pad = 28f, HeaderH = 116f, TabsY = 124f, TabsH = 40f, BodyY = 178f, FooterH = 44f;
        static readonly Color Accent = new Color(1f, 0.78f, 0.25f);
        static readonly Color Ink = new Color(0.03f, 0.035f, 0.05f, 1f);
        static readonly Color CardBg = new Color(0.045f, 0.058f, 0.085f, 1f);
        static Tab _tab = Tab.Skills;

        RectTransform _panel, _body;
        Text _level, _title, _xp, _points, _status;
        RectTransform _xpFill;
        Button _respec;
        Text _respecLabel;
        float _respecArmed, _statusT;
        readonly List<(Tab tab, Text label, Image underline)> _tabs = new List<(Tab, Text, Image)>();
        AbilityRow _selectedAbility;
        bool _dirty;

        sealed class AbilityRow
        {
            public CharacterAbility ability;
            public AbilityUnlock unlock;   // null = the character's own
        }

        protected override void Build(RectTransform screen)
        {
            DeviceUI.Img(screen, new Color(0.01f, 0.015f, 0.03f, 0.86f), null, "Dim", raycast: true).rectTransform.FillParent();
            _panel = HUDTheme.Img("Skills", screen, HUDTheme.Panel, HUDTheme.PanelBg, raycast: true).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(W, H));
            HUDTheme.Img("Frame", _panel, HUDTheme.Frame, Accent.WithAlpha(0.4f)).rectTransform.Fill();
            HUDTheme.Img("Top Accent", _panel, null, Accent).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -1f), new Vector2(180f, 3f));
            BuildHeader();
            BuildTabs();
            _body = DeviceUI.Rect(_panel, "Body").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -BodyY), new Vector2(W - Pad * 2f, H - BodyY - FooterH));
            var k = HUDTheme.Hex(Accent);
            var foot = DeviceUI.Text(_panel,
                "Earn XP from bounties, takedowns, driving, exploring, buying and storing cars.  Every level gives a skill point; feats give extra ones.     " +
                $"<color=#{k}>{Keybinds.Name(GameAction.SkillsMenu)}</color> / <color=#{k}>ESC</color>  close",
                DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.MiddleLeft);
            foot.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(Pad, 4f), new Vector2(W - Pad * 2f, FooterH - 8f));
            _status = DeviceUI.Text(_panel, "", DeviceFonts.BodyBold, 17, HUDTheme.Heal, TextAnchor.MiddleRight);
            _status.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-Pad, -TabsY), new Vector2(620f, TabsH));
            PlayerProgress.Changed += MarkDirty;
            SelectTab(_tab);
            RefreshHeader();
        }

        protected override void OnClosing() => PlayerProgress.Changed -= MarkDirty;

        void MarkDirty() => _dirty = true;

        protected override void Update()
        {
            base.Update();
            if (Closing) return;
            float dt = Time.unscaledDeltaTime;
            _panel.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, Fade);
            if (_dirty)
            {
                _dirty = false;
                RefreshHeader();
                Rebuild();
            }
            if (_respecArmed > 0f && (_respecArmed -= dt) <= 0f) _respecLabel.text = DeviceUI.Track("RESPEC SKILLS");
            if (_statusT > 0f)
            {
                _statusT -= dt;
                var c = _status.color;
                c.a = Mathf.Clamp01(_statusT / 0.6f);
                _status.color = c;
            }
        }

        // ================================================================== header & tabs

        void BuildHeader()
        {
            var badge = DeviceUI.Rect(_panel, "Badge").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -20f), new Vector2(80f, 80f));
            DeviceUI.Img(badge, Accent.Alpha(0.12f), DeviceUI.Chamfer, "Bg").rectTransform.FillParent();
            DeviceUI.Img(badge, Accent, DeviceUI.ChamferBorder, "Frame").rectTransform.FillParent();
            DeviceUI.Text(badge, "LEVEL", DeviceFonts.Display, 10, Accent, TextAnchor.UpperCenter, false, "Label").rectTransform.FillParent(0f, 8f, 0f, 0f);
            _level = DeviceUI.Text(badge, "", DeviceFonts.Heavy, 38, Color.white, TextAnchor.MiddleCenter, false, "Level");
            _level.rectTransform.FillParent(0f, 18f, 0f, 2f);
            DeviceUI.AddGlow(_level, Accent, 0.5f);

            _title = DeviceUI.Text(_panel, "", DeviceFonts.Heavy, 28, HUDTheme.TextMain, TextAnchor.UpperLeft);
            _title.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad + 100f, -20f), new Vector2(700f, 40f));
            var track = DeviceUI.Img(_panel, HUDTheme.TrackBg, null, "XP Track");
            track.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad + 102f, -66f), new Vector2(620f, 10f));
            _xpFill = DeviceUI.Img(track.rectTransform, new Color(0.45f, 0.9f, 1f), null, "Fill").rectTransform;
            _xpFill.anchorMin = Vector2.zero;
            _xpFill.anchorMax = new Vector2(0f, 1f);
            _xpFill.offsetMin = _xpFill.offsetMax = Vector2.zero;
            _xp = DeviceUI.Text(_panel, "", DeviceFonts.Body, 18, HUDTheme.TextDim, TextAnchor.UpperLeft);
            _xp.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad + 102f, -80f), new Vector2(700f, 26f));

            _points = DeviceUI.Text(_panel, "", DeviceFonts.Heavy, 30, Accent, TextAnchor.UpperRight);
            _points.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-Pad, -18f), new Vector2(520f, 40f));
            DeviceUI.AddGlow(_points, Accent, 0.4f);
            var pl = DeviceUI.Text(_panel, DeviceUI.Track("SKILL POINTS TO SPEND"), DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperRight);
            pl.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-Pad, -60f), new Vector2(520f, 18f));
            _respec = DeviceUI.Button(_panel, DeviceUI.Track("RESPEC SKILLS"), ButtonLook.Outline(HUDTheme.TextDim, HUDTheme.PanelBg), OnRespec, DeviceFonts.Display, 11);
            ((RectTransform)_respec.transform).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-Pad, -80f), new Vector2(200f, 30f));
            _respecLabel = _respec.GetComponentInChildren<Text>();
            HUDTheme.Img("Divider", _panel, null, new Color(1f, 1f, 1f, 0.08f)).rectTransform
                .Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -HeaderH), new Vector2(W - Pad * 2f, 1f));
        }

        void BuildTabs()
        {
            var row = DeviceUI.Rect(_panel, "Tabs").TopStrip(TabsY, TabsH, Pad, Pad);
            DeviceUI.HStack(row, 6f);
            foreach (Tab t in Enum.GetValues(typeof(Tab)))
            {
                var rt = DeviceUI.Rect(row, "Tab " + t);
                rt.Layout(-1f, 160f);
                var bg = DeviceUI.Img(rt, new Color(1f, 1f, 1f, 0f), null, "Bg");
                bg.rectTransform.FillParent();
                var label = DeviceUI.Text(rt, DeviceUI.Track(t == Tab.Skills ? "SKILL TREE" : t.ToString().ToUpperInvariant()), DeviceFonts.Display, 13, HUDTheme.TextDim, TextAnchor.MiddleCenter);
                label.rectTransform.FillParent(0f, 0f, 0f, 4f);
                var underline = DeviceUI.Img(rt, Accent, null, "Underline");
                underline.rectTransform.anchorMin = Vector2.zero;
                underline.rectTransform.anchorMax = new Vector2(1f, 0f);
                underline.rectTransform.pivot = new Vector2(0.5f, 0f);
                underline.rectTransform.offsetMin = new Vector2(10f, 0f);
                underline.rectTransform.offsetMax = new Vector2(-10f, 3f);
                var tab = t;
                DeviceUI.Clickable(rt, () => SelectTab(tab), bg, new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0.05f));
                _tabs.Add((t, label, underline));
            }
        }

        void SelectTab(Tab t)
        {
            _tab = t;
            foreach (var (tab, label, underline) in _tabs)
            {
                label.color = tab == t ? Accent : HUDTheme.TextDim;
                underline.enabled = tab == t;
            }
            Rebuild();
        }

        void RefreshHeader()
        {
            int lvl = PlayerProgress.Level;
            _level.text = lvl.ToString();
            var pc = PlayerCharacter.Local;
            string who = pc != null && pc.Definition != null ? pc.Definition.displayName.ToUpperInvariant() + "  //  " : "";
            _title.text = who + (lvl >= PlayerProgress.MaxLevel ? "MAX LEVEL" : "HUNTER LEVEL " + lvl);
            _xpFill.anchorMax = new Vector2(PlayerProgress.LevelFraction, 1f);
            _xp.text = lvl >= PlayerProgress.MaxLevel
                ? PlayerProgress.TotalXp.ToString("N0") + " XP earned in total"
                : PlayerProgress.Xp.ToString("N0") + " / " + PlayerProgress.XpNeeded.ToString("N0") + " XP   ·   " + (PlayerProgress.XpNeeded - PlayerProgress.Xp).ToString("N0") + " to level " + (lvl + 1);
            int sp = PlayerProgress.SkillPoints;
            _points.text = sp.ToString();
            _points.color = sp > 0 ? Accent : HUDTheme.TextDim;
            _respec.gameObject.SetActive(PlayerProgress.PointsInSkills > 0);
        }

        void SetStatus(string msg, Color c)
        {
            _status.text = msg;
            _status.color = c;
            _statusT = 4f;
        }

        void OnRespec()
        {
            if (_respecArmed <= 0f)
            {
                _respecArmed = 3f;
                _respecLabel.text = DeviceUI.Track("CLICK TO CONFIRM");
                return;
            }
            int refunded = PlayerProgress.PointsInSkills;
            PlayerProgress.Respec();
            _respecArmed = 0f;
            _respecLabel.text = DeviceUI.Track("RESPEC SKILLS");
            SetStatus(refunded + " skill points refunded.", Accent);
        }

        void Rebuild()
        {
            DeviceUI.Clear(_body);
            switch (_tab)
            {
                case Tab.Skills: BuildSkills(); break;
                case Tab.Abilities: BuildAbilities(); break;
                default: BuildFeats(); break;
            }
        }

        // ================================================================== skill tree

        void BuildSkills()
        {
            var branches = (SkillBranch[])Enum.GetValues(typeof(SkillBranch));
            float gap = 16f, colW = (_body.rect.width > 0f ? _body.rect.width : W - Pad * 2f);
            colW = (colW - gap * (branches.Length - 1)) / branches.Length;
            for (int b = 0; b < branches.Length; b++)
            {
                var branch = branches[b];
                var color = SkillTree.BranchColor(branch);
                var col = DeviceUI.Rect(_body, "Branch " + branch).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(b * (colW + gap), 0f), new Vector2(colW, _body.rect.height));
                var head = DeviceUI.Text(col, DeviceUI.Track(SkillTree.BranchName(branch)), DeviceFonts.Display, 14, color, TextAnchor.UpperLeft);
                head.rectTransform.TopStrip(0f, 20f, 4f, 0f);
                HUDTheme.Img("Line", col, null, color.WithAlpha(0.5f)).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -24f), new Vector2(colW, 2f));
                float y = 34f;
                foreach (var s in SkillTree.All)
                {
                    if (s.branch != branch) continue;
                    SkillCard(col, s, color, y, colW);
                    y += 118f;
                }
            }
        }

        void SkillCard(RectTransform col, SkillDef s, Color color, float y, float w)
        {
            int rank = PlayerProgress.RankOf(s);
            bool maxed = rank >= s.MaxRank;
            string why = PlayerProgress.CheckUpgrade(s);
            bool can = why == null;
            var card = HUDTheme.Img("Skill " + s.id, col, HUDTheme.Panel, CardBg).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -y), new Vector2(w, 110f));
            HUDTheme.Img("Frame", card, HUDTheme.Frame, (can ? color : Color.white).WithAlpha(can ? 0.65f : 0.07f)).rectTransform.Fill();
            HUDTheme.Img("Stripe", card, null, color.WithAlpha(rank > 0 ? 1f : 0.35f)).rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(3f, 90f));

            var name = DeviceUI.Text(card, s.name.ToUpperInvariant(), DeviceFonts.Display, 14, rank > 0 ? Color.white : HUDTheme.TextMain, TextAnchor.UpperLeft);
            name.rectTransform.FillParent(18f, 10f, 80f, 0f);
            // Rank pips.
            for (int i = 0; i < s.MaxRank; i++)
            {
                var pip = DeviceUI.Img(card, i < rank ? color : new Color(1f, 1f, 1f, 0.14f), DeviceUI.Chamfer, "Pip");
                pip.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f - (s.MaxRank - 1 - i) * 13f, -13f), new Vector2(10f, 10f));
            }
            string perText = s.perRank + (s.MaxRank > 1 && !s.perRank.Contains("rank") ? " per rank" : "");
            var per = DeviceUI.Text(card, perText, DeviceFonts.Body, 16, new Color(0.8f, 0.86f, 0.92f), TextAnchor.UpperLeft, wrap: true);
            per.rectTransform.FillParent(18f, 32f, 12f, 0f);
            string now = rank > 0 ? "<color=#" + HUDTheme.Hex(color) + ">Now: " + s.total(rank) + "</color>" : "<color=#" + HUDTheme.Hex(HUDTheme.TextDim) + ">Not learned</color>";
            var nowText = DeviceUI.Text(card, now, DeviceFonts.BodyBold, 15, Color.white, TextAnchor.UpperLeft, wrap: true);
            nowText.rectTransform.FillParent(18f, 54f, 12f, 0f);

            string label;
            ButtonLook look;
            if (maxed) { label = "MAXED"; look = ButtonLook.Outline(color, CardBg); }
            else if (can) { label = "UPGRADE  ·  " + s.CostFor(rank + 1) + " SP"; look = ButtonLook.Solid(color, Ink); }
            else
            {
                int need = s.LevelFor(rank + 1);
                label = PlayerProgress.Level < need ? "LEVEL " + need + "  ·  " + s.CostFor(rank + 1) + " SP" : s.CostFor(rank + 1) + " SP NEEDED";
                look = ButtonLook.Outline(new Color(1f, 1f, 1f, 0.25f), CardBg);
            }
            var btn = DeviceUI.Button(card, DeviceUI.Track(label), look, maxed ? null : (Action)(() => OnUpgrade(s)), DeviceFonts.Display, 12);
            ((RectTransform)btn.transform).Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 8f), new Vector2(w - 30f, 24f));
            btn.interactable = can;
        }

        void OnUpgrade(SkillDef s)
        {
            if (PlayerProgress.Upgrade(s))
            {
                HUDAudio.Play(HUDAudio.Pickup, 0.8f, 1.2f);
                SetStatus(s.name + " rank " + PlayerProgress.RankOf(s) + ": " + s.total(PlayerProgress.RankOf(s)) + ".", SkillTree.BranchColor(s.branch));
            }
            else
            {
                HUDAudio.Play(HUDAudio.Deny, 0.6f);
                SetStatus(PlayerProgress.CheckUpgrade(s) ?? "Can't upgrade that.", HUDTheme.Hot);
            }
        }

        // ================================================================== abilities

        void BuildAbilities()
        {
            var pc = PlayerCharacter.Local;
            var rows = new List<AbilityRow>();
            if (pc != null && pc.Definition != null && pc.Definition.activeAbility != null)
                rows.Add(new AbilityRow { ability = pc.Definition.activeAbility });
            foreach (var u in AbilityCatalog.All)
            {
                if (u.Ability == null || (pc != null && pc.Definition != null && u.Ability == pc.Definition.activeAbility)) continue;
                rows.Add(new AbilityRow { ability = u.Ability, unlock = u });
            }
            if (_selectedAbility == null || rows.Find(r => r.ability == _selectedAbility.ability) == null) _selectedAbility = rows.Count > 0 ? rows[0] : null;
            else _selectedAbility = rows.Find(r => r.ability == _selectedAbility.ability);

            float listW = 620f, h = _body.rect.height > 0f ? _body.rect.height : H - BodyY - FooterH;
            var area = DeviceUI.Rect(_body, "List").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(listW, h));
            var scroll = DeviceUI.Scroll(area, out var content, 8f, new RectOffset(0, 8, 0, 8), Accent.WithAlpha(0.6f));
            ((RectTransform)scroll.transform).FillParent();
            foreach (var r in rows) AbilityRowView(content, r, pc);

            var detail = HUDTheme.Img("Detail", _body, HUDTheme.Panel, CardBg).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(listW + 24f, 0f), new Vector2((_body.rect.width > 0f ? _body.rect.width : W - Pad * 2f) - listW - 24f, h));
            HUDTheme.Img("Frame", detail, HUDTheme.Frame, Color.white.WithAlpha(0.07f)).rectTransform.Fill();
            AbilityDetail(detail, _selectedAbility, pc);
        }

        void AbilityRowView(RectTransform content, AbilityRow r, PlayerCharacter pc)
        {
            var a = r.ability;
            bool own = r.unlock == null, unlocked = own || PlayerProgress.HasAbility(r.unlock.id);
            bool selected = pc != null && pc.ActiveAbility == a;
            var rt = DeviceUI.Rect(content, "Row " + a.abilityName);
            rt.Layout(78f);
            var bg = HUDTheme.Img("Bg", rt, HUDTheme.Panel, HUDTheme.SlotBg);
            bg.rectTransform.Fill();
            var frame = HUDTheme.Img("Frame", rt, HUDTheme.Frame, a.color.WithAlpha(r == _selectedAbility ? 0.9f : 0f));
            frame.rectTransform.Fill();
            HUDTheme.Img("Stripe", rt, null, a.color.WithAlpha(unlocked ? 1f : 0.35f)).rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(4f, 52f));
            var name = DeviceUI.Text(rt, a.abilityName.ToUpperInvariant(), DeviceFonts.Display, 16, unlocked ? Color.Lerp(a.color, Color.white, 0.4f) : HUDTheme.TextMain, TextAnchor.UpperLeft);
            name.rectTransform.FillParent(26f, 12f, 200f, 0f);
            string src = own ? "Your hunter's signature" : r.unlock.source;
            var sub = DeviceUI.Text(rt, src + (a.TimingText != null ? "   ·   " + a.TimingText : ""), DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.UpperLeft);
            sub.rectTransform.FillParent(26f, 42f, 200f, 0f);
            string state;
            Color sc;
            if (selected) { state = "SELECTED"; sc = HUDTheme.Heal; }
            else if (unlocked) { state = "UNLOCKED"; sc = HUDTheme.Accent; }
            else if (PlayerProgress.Level < r.unlock.level) { state = "LEVEL " + r.unlock.level; sc = HUDTheme.TextDim; }
            else { state = r.unlock.cost + " SP"; sc = Accent; }
            var st = DeviceUI.Text(rt, DeviceUI.Track(state), DeviceFonts.Display, 12, sc, TextAnchor.MiddleRight);
            st.rectTransform.FillParent(0f, 0f, 22f, 0f);
            DeviceUI.Clickable(rt, () => { _selectedAbility = r; Rebuild(); }, bg, HUDTheme.SlotBg, HUDTheme.SlotBgHover);
        }

        void AbilityDetail(RectTransform detail, AbilityRow r, PlayerCharacter pc)
        {
            if (r == null)
            {
                DeviceUI.Text(detail, "No abilities", DeviceFonts.Body, 18, HUDTheme.TextDim, TextAnchor.MiddleCenter).rectTransform.FillParent();
                return;
            }
            var a = r.ability;
            float w = detail.rect.width > 0f ? detail.rect.width : 700f;
            bool own = r.unlock == null, unlocked = own || PlayerProgress.HasAbility(r.unlock.id);
            HUDTheme.Img("Glow", detail, HUDTheme.Glow, a.color.WithAlpha(0.16f)).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(90f, -70f), new Vector2(260f, 200f));
            var name = DeviceUI.Text(detail, a.abilityName.ToUpperInvariant(), DeviceFonts.Heavy, 30, Color.white, TextAnchor.UpperLeft);
            name.rectTransform.TopStrip(26f, 40f, 28f, 28f);
            DeviceUI.AddGlow(name, a.color, 0.6f);
            var src = DeviceUI.Text(detail, DeviceUI.Track((own ? "YOUR SIGNATURE ABILITY" : r.unlock.source.ToUpperInvariant())), DeviceFonts.Display, 11, a.color, TextAnchor.UpperLeft);
            src.rectTransform.TopStrip(72f, 18f, 28f, 28f);
            var desc = DeviceUI.Text(detail, a.description, DeviceFonts.Body, 20, new Color(0.86f, 0.9f, 0.95f), TextAnchor.UpperLeft, wrap: true);
            desc.rectTransform.TopStrip(104f, 110f, 28f, 28f);
            string info = "";
            if (a.TimingText != null) info += a.TimingText;
            if (!string.IsNullOrEmpty(a.Details)) info += (info.Length > 0 ? "\n" : "") + a.Details;
            if (pc != null && unlocked)
            {
                float cd = pc.CooldownOf(a);
                if (Mathf.Abs(cd - a.cooldown) > 0.5f) info += (info.Length > 0 ? "\n" : "") + "Your cooldown: " + Mathf.RoundToInt(cd) + " s (Overclock)";
            }
            var stats = DeviceUI.Text(detail, info, DeviceFonts.Body, 17, new Color(0.62f, 0.72f, 0.8f), TextAnchor.UpperLeft, wrap: true);
            stats.rectTransform.TopStrip(220f, 90f, 28f, 28f);

            var k = HUDTheme.Hex(Accent);
            var how = DeviceUI.Text(detail,
                $"Unlocked abilities share one slot: <color=#{k}>{Keybinds.Name(GameAction.Ability)}</color> uses the selected one, <color=#{k}>{Keybinds.Name(GameAction.SwitchAbility)}</color> switches to the next. Each keeps its own cooldown.",
                DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.LowerLeft, wrap: true);
            how.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(28f, 96f), new Vector2(w - 56f, 60f));

            bool selected = pc != null && pc.ActiveAbility == a;
            Button btn;
            if (unlocked)
            {
                btn = DeviceUI.Button(detail, DeviceUI.Track(selected ? "SELECTED" : "SELECT"), selected ? ButtonLook.Outline(HUDTheme.Heal, CardBg) : ButtonLook.Solid(a.color, Ink), () =>
                {
                    if (pc != null && pc.SelectAbility(a)) { SetStatus(a.abilityName + " selected.", a.color); Rebuild(); }
                }, DeviceFonts.Display, 15);
                btn.interactable = !selected && pc != null;
            }
            else
            {
                string why = PlayerProgress.CheckUnlock(r.unlock);
                bool can = why == null;
                string label = can ? "UNLOCK  ·  " + r.unlock.cost + " SKILL POINTS"
                    : PlayerProgress.Level < r.unlock.level ? "REACH LEVEL " + r.unlock.level + "  ·  " + r.unlock.cost + " SP" : r.unlock.cost + " SKILL POINTS NEEDED";
                btn = DeviceUI.Button(detail, DeviceUI.Track(label), can ? ButtonLook.Solid(Accent, Ink) : ButtonLook.Outline(new Color(1f, 1f, 1f, 0.3f), CardBg), () =>
                {
                    if (PlayerProgress.UnlockAbility(r.unlock))
                    {
                        HUDAudio.Play(HUDAudio.HealSound, 0.8f, 1.3f);
                        SetStatus(a.abilityName + " unlocked. Switch to it with " + Keybinds.Name(GameAction.SwitchAbility) + ".", a.color);
                    }
                    else { HUDAudio.Play(HUDAudio.Deny, 0.6f); SetStatus(PlayerProgress.CheckUnlock(r.unlock) ?? "Can't unlock that.", HUDTheme.Hot); }
                }, DeviceFonts.Display, 15);
                btn.interactable = can;
            }
            ((RectTransform)btn.transform).Place(Vector2.zero, Vector2.zero, new Vector2(28f, 28f), new Vector2(w - 56f, 52f));
        }

        // ================================================================== feats

        void BuildFeats()
        {
            int cols = 3;
            float gap = 16f, width = _body.rect.width > 0f ? _body.rect.width : W - Pad * 2f;
            float h = _body.rect.height > 0f ? _body.rect.height : H - BodyY - FooterH;
            float cw = (width - 22f - gap * (cols - 1)) / cols, ch = 132f;
            var scroll = DeviceUI.Scroll(_body, out var content, 0f, new RectOffset(0, 8, 0, 8), Accent.WithAlpha(0.6f));
            ((RectTransform)scroll.transform).FillParent();
            foreach (var lg in content.GetComponents<LayoutGroup>()) DestroyImmediate(lg);
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(cw - 4f, ch);
            grid.spacing = new Vector2(gap, gap);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = cols;
            foreach (var f in Feats.All) FeatCard(content, f);
        }

        void FeatCard(RectTransform content, FeatDef f)
        {
            int tier = PlayerProgress.FeatTier(f);
            bool done = tier >= f.thresholds.Length;
            double v = PlayerProgress.Stat(f.stat);
            double from = tier > 0 ? f.thresholds[tier - 1] : 0d, to = done ? f.thresholds[f.thresholds.Length - 1] : f.thresholds[tier];
            float frac = done ? 1f : Mathf.Clamp01((float)((v - from) / Math.Max(1e-6, to - from)));
            var color = done ? HUDTheme.Heal : Accent;
            var card = HUDTheme.Img("Feat " + f.id, content, HUDTheme.Panel, CardBg).rectTransform;
            HUDTheme.Img("Frame", card, HUDTheme.Frame, color.WithAlpha(done ? 0.5f : 0.12f)).rectTransform.Fill();
            var title = DeviceUI.Text(card, f.title.ToUpperInvariant(), DeviceFonts.Display, 15, Color.white, TextAnchor.UpperLeft);
            title.rectTransform.FillParent(18f, 14f, 90f, 0f);
            var t = DeviceUI.Text(card, DeviceUI.Track(done ? "COMPLETE" : "TIER " + tier + " / " + f.thresholds.Length), DeviceFonts.Display, 10, color, TextAnchor.UpperRight);
            t.rectTransform.FillParent(0f, 16f, 16f, 0f);
            string goal = done ? Feats.Goal(f, f.thresholds.Length - 1) : Feats.Goal(f, tier);
            int pts = done ? 0 : f.points[Mathf.Min(tier, f.points.Length - 1)];
            var g = DeviceUI.Text(card, goal + (done ? "" : "   <color=#" + HUDTheme.Hex(Accent) + ">+" + pts + " SKILL POINT" + (pts == 1 ? "" : "S") + "</color>"), DeviceFonts.Body, 18, new Color(0.84f, 0.9f, 0.95f), TextAnchor.UpperLeft, wrap: true);
            g.rectTransform.FillParent(18f, 40f, 16f, 0f);
            var track = DeviceUI.Img(card, HUDTheme.TrackBg, null, "Track");
            track.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 36f), new Vector2(0f, 8f));
            track.rectTransform.anchorMax = new Vector2(1f, 0f);
            track.rectTransform.offsetMin = new Vector2(18f, 36f);
            track.rectTransform.offsetMax = new Vector2(-18f, 44f);
            var fill = DeviceUI.Img(track.rectTransform, color, null, "Fill").rectTransform;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(frac, 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            var prog = DeviceUI.Text(card, f.Format(v) + " / " + f.Format(to), DeviceFonts.BodyBold, 15, HUDTheme.TextDim, TextAnchor.LowerLeft);
            prog.rectTransform.FillParent(18f, 0f, 16f, 10f);
        }
    }
}
