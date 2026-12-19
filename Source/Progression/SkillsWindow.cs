using System;
using System.Collections.Generic;
using Characters;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Progression;

public class SkillsWindow : OverlayWindow
{
	private enum Tab
	{
		Skills,
		Abilities,
		Feats
	}

	private sealed class AbilityRow
	{
		public CharacterAbility ability;

		public AbilityUnlock unlock;
	}

	private const float W = 1440f;

	private const float H = 860f;

	private const float Pad = 28f;

	private const float HeaderH = 116f;

	private const float TabsY = 124f;

	private const float TabsH = 40f;

	private const float BodyY = 178f;

	private const float FooterH = 44f;

	private static readonly Color Accent = new Color(1f, 0.78f, 0.25f);

	private static readonly Color Ink = new Color(0.03f, 0.035f, 0.05f, 1f);

	private static readonly Color CardBg = new Color(0.045f, 0.058f, 0.085f, 1f);

	private static Tab _tab = Tab.Skills;

	private RectTransform _panel;

	private RectTransform _body;

	private Text _level;

	private Text _title;

	private Text _xp;

	private Text _points;

	private Text _status;

	private RectTransform _xpFill;

	private Button _respec;

	private Text _respecLabel;

	private float _respecArmed;

	private float _statusT;

	private readonly List<(Tab tab, Text label, Image underline)> _tabs = new List<(Tab, Text, Image)>();

	private AbilityRow _selectedAbility;

	private bool _dirty;

	protected override bool PauseWorld => true;

	protected override GameAction? ToggleKey => GameAction.SkillsMenu;

	protected override int SortingOrder => 63;

	protected override void Build(RectTransform screen)
	{
		DeviceUI.Img(screen, new Color(0.01f, 0.015f, 0.03f, 0.86f), null, "Dim", raycast: true).rectTransform.FillParent();
		_panel = HUDTheme.Img("Skills", screen, HUDTheme.Panel, HUDTheme.PanelBg, raycast: true).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1440f, 860f));
		HUDTheme.Img("Frame", _panel, HUDTheme.Frame, Accent.WithAlpha(0.4f)).rectTransform.Fill();
		HUDTheme.Img("Top Accent", _panel, null, Accent).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -1f), new Vector2(180f, 3f));
		BuildHeader();
		BuildTabs();
		_body = DeviceUI.Rect(_panel, "Body").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -178f), new Vector2(1384f, 638f));
		string text = HUDTheme.Hex(Accent);
		DeviceUI.Text(_panel, "Earn XP from bounties, takedowns, driving, exploring, buying and storing cars.  Every level gives a skill point; feats give extra ones.     <color=#" + text + ">" + Keybinds.Name(GameAction.SkillsMenu) + "</color> / <color=#" + text + ">ESC</color>  close", DeviceFonts.Body, 16, HUDTheme.TextDim).rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(28f, 4f), new Vector2(1384f, 36f));
		_status = DeviceUI.Text(_panel, "", DeviceFonts.BodyBold, 17, HUDTheme.Heal, TextAnchor.MiddleRight);
		_status.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -124f), new Vector2(620f, 40f));
		PlayerProgress.Changed += MarkDirty;
		SelectTab(_tab);
		RefreshHeader();
	}

	protected override void OnClosing()
	{
		PlayerProgress.Changed -= MarkDirty;
	}

	private void MarkDirty()
	{
		_dirty = true;
	}

	protected override void Update()
	{
		base.Update();
		if (!base.Closing)
		{
			float unscaledDeltaTime = Time.unscaledDeltaTime;
			_panel.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, base.Fade);
			if (_dirty)
			{
				_dirty = false;
				RefreshHeader();
				Rebuild();
			}
			if (_respecArmed > 0f && (_respecArmed -= unscaledDeltaTime) <= 0f)
			{
				_respecLabel.text = DeviceUI.Track("RESPEC SKILLS");
			}
			if (_statusT > 0f)
			{
				_statusT -= unscaledDeltaTime;
				Color color = _status.color;
				color.a = Mathf.Clamp01(_statusT / 0.6f);
				_status.color = color;
			}
		}
	}

	private void BuildHeader()
	{
		RectTransform parent = DeviceUI.Rect(_panel, "Badge").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -20f), new Vector2(80f, 80f));
		DeviceUI.Img(parent, Accent.Alpha(0.12f), DeviceUI.Chamfer, "Bg").rectTransform.FillParent();
		DeviceUI.Img(parent, Accent, DeviceUI.ChamferBorder, "Frame").rectTransform.FillParent();
		DeviceUI.Text(parent, "LEVEL", DeviceFonts.Display, 10, Accent, TextAnchor.UpperCenter, wrap: false, "Label").rectTransform.FillParent(0f, 8f);
		_level = DeviceUI.Text(parent, "", DeviceFonts.Heavy, 38, Color.white, TextAnchor.MiddleCenter, wrap: false, "Level");
		_level.rectTransform.FillParent(0f, 18f, 0f, 2f);
		DeviceUI.AddGlow(_level, Accent, 0.5f);
		_title = DeviceUI.Text(_panel, "", DeviceFonts.Heavy, 28, HUDTheme.TextMain, TextAnchor.UpperLeft);
		_title.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(128f, -20f), new Vector2(700f, 40f));
		Image image = DeviceUI.Img(_panel, HUDTheme.TrackBg, null, "XP Track");
		image.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(130f, -66f), new Vector2(620f, 10f));
		_xpFill = DeviceUI.Img(image.rectTransform, new Color(0.45f, 0.9f, 1f), null, "Fill").rectTransform;
		_xpFill.anchorMin = Vector2.zero;
		_xpFill.anchorMax = new Vector2(0f, 1f);
		RectTransform xpFill = _xpFill;
		Vector2 offsetMin = (_xpFill.offsetMax = Vector2.zero);
		xpFill.offsetMin = offsetMin;
		_xp = DeviceUI.Text(_panel, "", DeviceFonts.Body, 18, HUDTheme.TextDim, TextAnchor.UpperLeft);
		_xp.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(130f, -80f), new Vector2(700f, 26f));
		_points = DeviceUI.Text(_panel, "", DeviceFonts.Heavy, 30, Accent, TextAnchor.UpperRight);
		_points.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -18f), new Vector2(520f, 40f));
		DeviceUI.AddGlow(_points, Accent, 0.4f);
		DeviceUI.Text(_panel, DeviceUI.Track("SKILL POINTS TO SPEND"), DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperRight).rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -60f), new Vector2(520f, 18f));
		_respec = DeviceUI.Button(_panel, DeviceUI.Track("RESPEC SKILLS"), ButtonLook.Outline(HUDTheme.TextDim, HUDTheme.PanelBg), OnRespec, DeviceFonts.Display, 11);
		((RectTransform)_respec.transform).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -80f), new Vector2(200f, 30f));
		_respecLabel = _respec.GetComponentInChildren<Text>();
		HUDTheme.Img("Divider", _panel, null, new Color(1f, 1f, 1f, 0.08f)).rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -116f), new Vector2(1384f, 1f));
	}

	private void BuildTabs()
	{
		RectTransform rectTransform = DeviceUI.Rect(_panel, "Tabs").TopStrip(124f, 40f, 28f, 28f);
		DeviceUI.HStack(rectTransform, 6f);
		foreach (Tab value in Enum.GetValues(typeof(Tab)))
		{
			RectTransform rectTransform2 = DeviceUI.Rect(rectTransform, "Tab " + value);
			rectTransform2.Layout(-1f, 160f);
			Image image = DeviceUI.Img(rectTransform2, new Color(1f, 1f, 1f, 0f), null, "Bg");
			image.rectTransform.FillParent();
			Text text = DeviceUI.Text(rectTransform2, DeviceUI.Track((value == Tab.Skills) ? "SKILL TREE" : value.ToString().ToUpperInvariant()), DeviceFonts.Display, 13, HUDTheme.TextDim, TextAnchor.MiddleCenter);
			text.rectTransform.FillParent(0f, 0f, 0f, 4f);
			Image image2 = DeviceUI.Img(rectTransform2, Accent, null, "Underline");
			image2.rectTransform.anchorMin = Vector2.zero;
			image2.rectTransform.anchorMax = new Vector2(1f, 0f);
			image2.rectTransform.pivot = new Vector2(0.5f, 0f);
			image2.rectTransform.offsetMin = new Vector2(10f, 0f);
			image2.rectTransform.offsetMax = new Vector2(-10f, 3f);
			Tab tab2 = value;
			DeviceUI.Clickable(rectTransform2, delegate
			{
				SelectTab(tab2);
			}, image, new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0.05f));
			_tabs.Add((value, text, image2));
		}
	}

	private void SelectTab(Tab t)
	{
		_tab = t;
		foreach (var tab in _tabs)
		{
			Tab item = tab.tab;
			Text item2 = tab.label;
			Image item3 = tab.underline;
			item2.color = ((item == t) ? Accent : HUDTheme.TextDim);
			item3.enabled = item == t;
		}
		Rebuild();
	}

	private void RefreshHeader()
	{
		int level = PlayerProgress.Level;
		_level.text = level.ToString();
		PlayerCharacter local = PlayerCharacter.Local;
		string text = ((local != null && local.Definition != null) ? (local.Definition.displayName.ToUpperInvariant() + "  //  ") : "");
		_title.text = text + ((level >= 50) ? "MAX LEVEL" : ("HUNTER LEVEL " + level));
		_xpFill.anchorMax = new Vector2(PlayerProgress.LevelFraction, 1f);
		_xp.text = ((level >= 50) ? (PlayerProgress.TotalXp.ToString("N0") + " XP earned in total") : (PlayerProgress.Xp.ToString("N0") + " / " + PlayerProgress.XpNeeded.ToString("N0") + " XP   ·   " + (PlayerProgress.XpNeeded - PlayerProgress.Xp).ToString("N0") + " to level " + (level + 1)));
		int skillPoints = PlayerProgress.SkillPoints;
		_points.text = skillPoints.ToString();
		_points.color = ((skillPoints > 0) ? Accent : HUDTheme.TextDim);
		_respec.gameObject.SetActive(PlayerProgress.PointsInSkills > 0);
	}

	private void SetStatus(string msg, Color c)
	{
		_status.text = msg;
		_status.color = c;
		_statusT = 4f;
	}

	private void OnRespec()
	{
		if (_respecArmed <= 0f)
		{
			_respecArmed = 3f;
			_respecLabel.text = DeviceUI.Track("CLICK TO CONFIRM");
			return;
		}
		int pointsInSkills = PlayerProgress.PointsInSkills;
		PlayerProgress.Respec();
		_respecArmed = 0f;
		_respecLabel.text = DeviceUI.Track("RESPEC SKILLS");
		SetStatus(pointsInSkills + " skill points refunded.", Accent);
	}

	private void Rebuild()
	{
		DeviceUI.Clear(_body);
		switch (_tab)
		{
		case Tab.Skills:
			BuildSkills();
			break;
		case Tab.Abilities:
			BuildAbilities();
			break;
		default:
			BuildFeats();
			break;
		}
	}

	private void BuildSkills()
	{
		SkillBranch[] array = (SkillBranch[])Enum.GetValues(typeof(SkillBranch));
		float num = 16f;
		float num2 = ((_body.rect.width > 0f) ? _body.rect.width : 1384f);
		num2 = (num2 - num * (float)(array.Length - 1)) / (float)array.Length;
		for (int i = 0; i < array.Length; i++)
		{
			SkillBranch skillBranch = array[i];
			Color color = SkillTree.BranchColor(skillBranch);
			RectTransform rectTransform = DeviceUI.Rect(_body, "Branch " + skillBranch).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2((float)i * (num2 + num), 0f), new Vector2(num2, _body.rect.height));
			DeviceUI.Text(rectTransform, DeviceUI.Track(SkillTree.BranchName(skillBranch)), DeviceFonts.Display, 14, color, TextAnchor.UpperLeft).rectTransform.TopStrip(0f, 20f, 4f);
			HUDTheme.Img("Line", rectTransform, null, color.WithAlpha(0.5f)).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -24f), new Vector2(num2, 2f));
			float num3 = 34f;
			SkillDef[] all = SkillTree.All;
			foreach (SkillDef skillDef in all)
			{
				if (skillDef.branch == skillBranch)
				{
					SkillCard(rectTransform, skillDef, color, num3, num2);
					num3 += 118f;
				}
			}
		}
	}

	private void SkillCard(RectTransform col, SkillDef s, Color color, float y, float w)
	{
		int num = PlayerProgress.RankOf(s);
		bool flag = num >= s.MaxRank;
		bool flag2 = PlayerProgress.CheckUpgrade(s) == null;
		RectTransform parent = HUDTheme.Img("Skill " + s.id, col, HUDTheme.Panel, CardBg).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f - y), new Vector2(w, 110f));
		HUDTheme.Img("Frame", parent, HUDTheme.Frame, (flag2 ? color : Color.white).WithAlpha(flag2 ? 0.65f : 0.07f)).rectTransform.Fill();
		HUDTheme.Img("Stripe", parent, null, color.WithAlpha((num > 0) ? 1f : 0.35f)).rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(3f, 90f));
		DeviceUI.Text(parent, s.name.ToUpperInvariant(), DeviceFonts.Display, 14, (num > 0) ? Color.white : HUDTheme.TextMain, TextAnchor.UpperLeft).rectTransform.FillParent(18f, 10f, 80f);
		for (int i = 0; i < s.MaxRank; i++)
		{
			DeviceUI.Img(parent, (i < num) ? color : new Color(1f, 1f, 1f, 0.14f), DeviceUI.Chamfer, "Pip").rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f - (float)(s.MaxRank - 1 - i) * 13f, -13f), new Vector2(10f, 10f));
		}
		string text = s.perRank + ((s.MaxRank > 1 && !s.perRank.Contains("rank")) ? " per rank" : "");
		DeviceUI.Text(parent, text, DeviceFonts.Body, 16, new Color(0.8f, 0.86f, 0.92f), TextAnchor.UpperLeft, wrap: true).rectTransform.FillParent(18f, 32f, 12f);
		string text2 = ((num > 0) ? ("<color=#" + HUDTheme.Hex(color) + ">Now: " + s.total(num) + "</color>") : ("<color=#" + HUDTheme.Hex(HUDTheme.TextDim) + ">Not learned</color>"));
		DeviceUI.Text(parent, text2, DeviceFonts.BodyBold, 15, Color.white, TextAnchor.UpperLeft, wrap: true).rectTransform.FillParent(18f, 54f, 12f);
		string s2;
		ButtonLook look;
		if (flag)
		{
			s2 = "MAXED";
			look = ButtonLook.Outline(color, CardBg);
		}
		else if (flag2)
		{
			s2 = "UPGRADE  ·  " + s.CostFor(num + 1) + " SP";
			look = ButtonLook.Solid(color, Ink);
		}
		else
		{
			int num2 = s.LevelFor(num + 1);
			s2 = ((PlayerProgress.Level < num2) ? ("LEVEL " + num2 + "  ·  " + s.CostFor(num + 1) + " SP") : (s.CostFor(num + 1) + " SP NEEDED"));
			look = ButtonLook.Outline(new Color(1f, 1f, 1f, 0.25f), CardBg);
		}
		Button button = DeviceUI.Button(parent, DeviceUI.Track(s2), look, flag ? null : ((Action)delegate
		{
			OnUpgrade(s);
		}), DeviceFonts.Display, 12);
		((RectTransform)button.transform).Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 8f), new Vector2(w - 30f, 24f));
		button.interactable = flag2;
	}

	private void OnUpgrade(SkillDef s)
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

	private void BuildAbilities()
	{
		PlayerCharacter local = PlayerCharacter.Local;
		List<AbilityRow> list = new List<AbilityRow>();
		if (local != null && local.Definition != null && local.Definition.activeAbility != null)
		{
			list.Add(new AbilityRow
			{
				ability = local.Definition.activeAbility
			});
		}
		foreach (AbilityUnlock item in AbilityCatalog.All)
		{
			if (!(item.Ability == null) && (!(local != null) || !(local.Definition != null) || !(item.Ability == local.Definition.activeAbility)))
			{
				list.Add(new AbilityRow
				{
					ability = item.Ability,
					unlock = item
				});
			}
		}
		if (_selectedAbility == null || list.Find((AbilityRow r) => r.ability == _selectedAbility.ability) == null)
		{
			_selectedAbility = ((list.Count > 0) ? list[0] : null);
		}
		else
		{
			_selectedAbility = list.Find((AbilityRow r) => r.ability == _selectedAbility.ability);
		}
		float num = 620f;
		float y = ((_body.rect.height > 0f) ? _body.rect.height : 638f);
		((RectTransform)DeviceUI.Scroll(DeviceUI.Rect(_body, "List").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(num, y)), out var content, 8f, new RectOffset(0, 8, 0, 8), Accent.WithAlpha(0.6f)).transform).FillParent();
		foreach (AbilityRow item2 in list)
		{
			AbilityRowView(content, item2, local);
		}
		RectTransform rectTransform = HUDTheme.Img("Detail", _body, HUDTheme.Panel, CardBg).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num + 24f, 0f), new Vector2(((_body.rect.width > 0f) ? _body.rect.width : 1384f) - num - 24f, y));
		HUDTheme.Img("Frame", rectTransform, HUDTheme.Frame, Color.white.WithAlpha(0.07f)).rectTransform.Fill();
		AbilityDetail(rectTransform, _selectedAbility, local);
	}

	private void AbilityRowView(RectTransform content, AbilityRow r, PlayerCharacter pc)
	{
		CharacterAbility ability = r.ability;
		bool num = r.unlock == null;
		bool flag = num || PlayerProgress.HasAbility(r.unlock.id);
		bool flag2 = pc != null && pc.ActiveAbility == ability;
		RectTransform rectTransform = DeviceUI.Rect(content, "Row " + ability.abilityName);
		rectTransform.Layout(78f);
		Image image = HUDTheme.Img("Bg", rectTransform, HUDTheme.Panel, HUDTheme.SlotBg);
		image.rectTransform.Fill();
		HUDTheme.Img("Frame", rectTransform, HUDTheme.Frame, ability.color.WithAlpha((r == _selectedAbility) ? 0.9f : 0f)).rectTransform.Fill();
		HUDTheme.Img("Stripe", rectTransform, null, ability.color.WithAlpha(flag ? 1f : 0.35f)).rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(4f, 52f));
		DeviceUI.Text(rectTransform, ability.abilityName.ToUpperInvariant(), DeviceFonts.Display, 16, flag ? Color.Lerp(ability.color, Color.white, 0.4f) : HUDTheme.TextMain, TextAnchor.UpperLeft).rectTransform.FillParent(26f, 12f, 200f);
		string text = (num ? "Your hunter's signature" : r.unlock.source);
		DeviceUI.Text(rectTransform, text + ((ability.TimingText != null) ? ("   ·   " + ability.TimingText) : ""), DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.UpperLeft).rectTransform.FillParent(26f, 42f, 200f);
		string s;
		Color color;
		if (flag2)
		{
			s = "SELECTED";
			color = HUDTheme.Heal;
		}
		else if (flag)
		{
			s = "UNLOCKED";
			color = HUDTheme.Accent;
		}
		else if (PlayerProgress.Level < r.unlock.level)
		{
			s = "LEVEL " + r.unlock.level;
			color = HUDTheme.TextDim;
		}
		else
		{
			s = r.unlock.cost + " SP";
			color = Accent;
		}
		DeviceUI.Text(rectTransform, DeviceUI.Track(s), DeviceFonts.Display, 12, color, TextAnchor.MiddleRight).rectTransform.FillParent(0f, 0f, 22f);
		DeviceUI.Clickable(rectTransform, delegate
		{
			_selectedAbility = r;
			Rebuild();
		}, image, HUDTheme.SlotBg, HUDTheme.SlotBgHover);
	}

	private void AbilityDetail(RectTransform detail, AbilityRow r, PlayerCharacter pc)
	{
		if (r == null)
		{
			DeviceUI.Text(detail, "No abilities", DeviceFonts.Body, 18, HUDTheme.TextDim, TextAnchor.MiddleCenter).rectTransform.FillParent();
			return;
		}
		CharacterAbility a = r.ability;
		float num = ((detail.rect.width > 0f) ? detail.rect.width : 700f);
		bool flag = r.unlock == null;
		bool flag2 = flag || PlayerProgress.HasAbility(r.unlock.id);
		HUDTheme.Img("Glow", detail, HUDTheme.Glow, a.color.WithAlpha(0.16f)).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(90f, -70f), new Vector2(260f, 200f));
		Text text = DeviceUI.Text(detail, a.abilityName.ToUpperInvariant(), DeviceFonts.Heavy, 30, Color.white, TextAnchor.UpperLeft);
		text.rectTransform.TopStrip(26f, 40f, 28f, 28f);
		DeviceUI.AddGlow(text, a.color, 0.6f);
		DeviceUI.Text(detail, DeviceUI.Track(flag ? "YOUR SIGNATURE ABILITY" : r.unlock.source.ToUpperInvariant()), DeviceFonts.Display, 11, a.color, TextAnchor.UpperLeft).rectTransform.TopStrip(72f, 18f, 28f, 28f);
		DeviceUI.Text(detail, a.description, DeviceFonts.Body, 20, new Color(0.86f, 0.9f, 0.95f), TextAnchor.UpperLeft, wrap: true).rectTransform.TopStrip(104f, 110f, 28f, 28f);
		string text2 = "";
		if (a.TimingText != null)
		{
			text2 += a.TimingText;
		}
		if (!string.IsNullOrEmpty(a.Details))
		{
			text2 = text2 + ((text2.Length > 0) ? "\n" : "") + a.Details;
		}
		if (pc != null && flag2)
		{
			float num2 = pc.CooldownOf(a);
			if (Mathf.Abs(num2 - a.cooldown) > 0.5f)
			{
				text2 = text2 + ((text2.Length > 0) ? "\n" : "") + "Your cooldown: " + Mathf.RoundToInt(num2) + " s (Overclock)";
			}
		}
		DeviceUI.Text(detail, text2, DeviceFonts.Body, 17, new Color(0.62f, 0.72f, 0.8f), TextAnchor.UpperLeft, wrap: true).rectTransform.TopStrip(220f, 90f, 28f, 28f);
		string text3 = HUDTheme.Hex(Accent);
		DeviceUI.Text(detail, "Unlocked abilities share one slot: <color=#" + text3 + ">" + Keybinds.Name(GameAction.Ability) + "</color> uses the selected one, <color=#" + text3 + ">" + Keybinds.Name(GameAction.SwitchAbility) + "</color> switches to the next. Each keeps its own cooldown.", DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.LowerLeft, wrap: true).rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(28f, 96f), new Vector2(num - 56f, 60f));
		bool flag3 = pc != null && pc.ActiveAbility == a;
		Button button;
		if (flag2)
		{
			button = DeviceUI.Button(detail, DeviceUI.Track(flag3 ? "SELECTED" : "SELECT"), flag3 ? ButtonLook.Outline(HUDTheme.Heal, CardBg) : ButtonLook.Solid(a.color, Ink), delegate
			{
				if (pc != null && pc.SelectAbility(a))
				{
					SetStatus(a.abilityName + " selected.", a.color);
					Rebuild();
				}
			}, DeviceFonts.Display);
			button.interactable = !flag3 && pc != null;
		}
		else
		{
			bool flag4 = PlayerProgress.CheckUnlock(r.unlock) == null;
			string s = (flag4 ? ("UNLOCK  ·  " + r.unlock.cost + " SKILL POINTS") : ((PlayerProgress.Level < r.unlock.level) ? ("REACH LEVEL " + r.unlock.level + "  ·  " + r.unlock.cost + " SP") : (r.unlock.cost + " SKILL POINTS NEEDED")));
			button = DeviceUI.Button(detail, DeviceUI.Track(s), flag4 ? ButtonLook.Solid(Accent, Ink) : ButtonLook.Outline(new Color(1f, 1f, 1f, 0.3f), CardBg), delegate
			{
				if (PlayerProgress.UnlockAbility(r.unlock))
				{
					HUDAudio.Play(HUDAudio.HealSound, 0.8f, 1.3f);
					SetStatus(a.abilityName + " unlocked. Switch to it with " + Keybinds.Name(GameAction.SwitchAbility) + ".", a.color);
				}
				else
				{
					HUDAudio.Play(HUDAudio.Deny, 0.6f);
					SetStatus(PlayerProgress.CheckUnlock(r.unlock) ?? "Can't unlock that.", HUDTheme.Hot);
				}
			}, DeviceFonts.Display);
			button.interactable = flag4;
		}
		((RectTransform)button.transform).Place(Vector2.zero, Vector2.zero, new Vector2(28f, 28f), new Vector2(num - 56f, 52f));
	}

	private void BuildFeats()
	{
		int num = 3;
		float num2 = 16f;
		float num3 = ((_body.rect.width > 0f) ? _body.rect.width : 1384f);
		if (_body.rect.height > 0f)
		{
			_ = _body.rect.height;
		}
		float num4 = (num3 - 22f - num2 * (float)(num - 1)) / (float)num;
		float y = 132f;
		((RectTransform)DeviceUI.Scroll(_body, out var content, 0f, new RectOffset(0, 8, 0, 8), Accent.WithAlpha(0.6f)).transform).FillParent();
		LayoutGroup[] components = content.GetComponents<LayoutGroup>();
		for (int i = 0; i < components.Length; i++)
		{
			UnityEngine.Object.DestroyImmediate(components[i]);
		}
		GridLayoutGroup gridLayoutGroup = content.gameObject.AddComponent<GridLayoutGroup>();
		gridLayoutGroup.cellSize = new Vector2(num4 - 4f, y);
		gridLayoutGroup.spacing = new Vector2(num2, num2);
		gridLayoutGroup.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
		gridLayoutGroup.constraintCount = num;
		FeatDef[] all = Feats.All;
		foreach (FeatDef f in all)
		{
			FeatCard(content, f);
		}
	}

	private void FeatCard(RectTransform content, FeatDef f)
	{
		int num = PlayerProgress.FeatTier(f);
		bool flag = num >= f.thresholds.Length;
		double num2 = PlayerProgress.Stat(f.stat);
		double num3 = ((num > 0) ? f.thresholds[num - 1] : 0.0);
		double num4 = (flag ? f.thresholds[f.thresholds.Length - 1] : f.thresholds[num]);
		float x = (flag ? 1f : Mathf.Clamp01((float)((num2 - num3) / Math.Max(1E-06, num4 - num3))));
		Color color = (flag ? HUDTheme.Heal : Accent);
		RectTransform rectTransform = HUDTheme.Img("Feat " + f.id, content, HUDTheme.Panel, CardBg).rectTransform;
		HUDTheme.Img("Frame", rectTransform, HUDTheme.Frame, color.WithAlpha(flag ? 0.5f : 0.12f)).rectTransform.Fill();
		DeviceUI.Text(rectTransform, f.title.ToUpperInvariant(), DeviceFonts.Display, 15, Color.white, TextAnchor.UpperLeft).rectTransform.FillParent(18f, 14f, 90f);
		DeviceUI.Text(rectTransform, DeviceUI.Track(flag ? "COMPLETE" : ("TIER " + num + " / " + f.thresholds.Length)), DeviceFonts.Display, 10, color, TextAnchor.UpperRight).rectTransform.FillParent(0f, 16f, 16f);
		string text = (flag ? Feats.Goal(f, f.thresholds.Length - 1) : Feats.Goal(f, num));
		int num5 = ((!flag) ? f.points[Mathf.Min(num, f.points.Length - 1)] : 0);
		DeviceUI.Text(rectTransform, text + (flag ? "" : ("   <color=#" + HUDTheme.Hex(Accent) + ">+" + num5 + " SKILL POINT" + ((num5 == 1) ? "" : "S") + "</color>")), DeviceFonts.Body, 18, new Color(0.84f, 0.9f, 0.95f), TextAnchor.UpperLeft, wrap: true).rectTransform.FillParent(18f, 40f, 16f);
		Image image = DeviceUI.Img(rectTransform, HUDTheme.TrackBg, null, "Track");
		image.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 36f), new Vector2(0f, 8f));
		image.rectTransform.anchorMax = new Vector2(1f, 0f);
		image.rectTransform.offsetMin = new Vector2(18f, 36f);
		image.rectTransform.offsetMax = new Vector2(-18f, 44f);
		RectTransform rectTransform2 = DeviceUI.Img(image.rectTransform, color, null, "Fill").rectTransform;
		rectTransform2.anchorMin = Vector2.zero;
		rectTransform2.anchorMax = new Vector2(x, 1f);
		Vector2 offsetMin = (rectTransform2.offsetMax = Vector2.zero);
		rectTransform2.offsetMin = offsetMin;
		DeviceUI.Text(rectTransform, f.Format(num2) + " / " + f.Format(num4), DeviceFonts.BodyBold, 15, HUDTheme.TextDim, TextAnchor.LowerLeft).rectTransform.FillParent(18f, 0f, 16f, 10f);
	}
}
