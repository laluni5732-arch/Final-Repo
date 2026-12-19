using System;
using System.Collections.Generic;
using Devices;
using GameMenu;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Characters;

public class CharacterSelectScreen : MonoBehaviour
{
	private sealed class Card
	{
		public CharacterDefinition def;

		public Image bg;

		public Image border;

		public Image bar;

		public Text name;

		public Text role;

		public RawImage portrait;
	}

	private class DragArea : MonoBehaviour, IDragHandler, IEventSystemHandler
	{
		public Action<float> dragged;

		public void OnDrag(PointerEventData e)
		{
			dragged?.Invoke(0f - e.delta.x);
		}
	}

	private Action _onBack;

	private Action<CharacterDefinition> _onStart;

	private CanvasGroup _group;

	private RectTransform _list;

	private RectTransform _details;

	private RectTransform _previewArea;

	private RawImage _previewImage;

	private Text _name;

	private Text _title;

	private Text _startLabel;

	private Image _previewFrame;

	private Image _nameGlowBar;

	private Button _start;

	private CharacterStudio.Preview _preview;

	private readonly List<Card> _cards = new List<Card>();

	private IReadOnlyList<CharacterDefinition> _roster;

	private int _index;

	private float _fade;

	private float _drag;

	private float _idleSpin = 1f;

	private float _openedAt;

	private bool _starting;

	public bool IsOpen { get; private set; }

	public CharacterDefinition Current
	{
		get
		{
			if (_roster == null || _index < 0 || _index >= _roster.Count)
			{
				return null;
			}
			return _roster[_index];
		}
	}

	public static CharacterSelectScreen Create(Transform parent, Action onBack, Action<CharacterDefinition> onStart)
	{
		RectTransform rectTransform = DeviceUI.Rect(parent, "Character Select").FillParent();
		CharacterSelectScreen characterSelectScreen = rectTransform.gameObject.AddComponent<CharacterSelectScreen>();
		characterSelectScreen._onBack = onBack;
		characterSelectScreen._onStart = onStart;
		characterSelectScreen.Build();
		rectTransform.gameObject.SetActive(value: false);
		return characterSelectScreen;
	}

	public void Open(string preselectId = null)
	{
		_roster = CharacterRoster.Selectable;
		IsOpen = true;
		_starting = false;
		_openedAt = Time.unscaledTime;
		base.gameObject.SetActive(value: true);
		base.transform.SetAsLastSibling();
		_fade = 0f;
		_group.alpha = 0f;
		_group.interactable = true;
		BuildCards();
		_preview?.Dispose();
		_preview = CharacterStudio.BeginPreview();
		_previewImage.texture = ((_preview != null) ? _preview.Texture : null);
		int index = 0;
		for (int i = 0; i < _roster.Count; i++)
		{
			if (_roster[i].Id == preselectId)
			{
				index = i;
			}
		}
		Select(index, sound: false);
	}

	public void Close()
	{
		if (IsOpen)
		{
			IsOpen = false;
			_preview?.Dispose();
			_preview = null;
			base.gameObject.SetActive(value: false);
			_onBack?.Invoke();
		}
	}

	private void OnDestroy()
	{
		_preview?.Dispose();
	}

	public void Choose(CharacterDefinition def)
	{
		if (_roster == null)
		{
			return;
		}
		for (int i = 0; i < _roster.Count; i++)
		{
			if (_roster[i] == def)
			{
				Select(i, sound: false);
				break;
			}
		}
	}

	public void Confirm()
	{
		StartGame();
	}

	private void StartGame()
	{
		CharacterDefinition current = Current;
		if (!_starting && !(current == null))
		{
			_starting = true;
			_group.interactable = false;
			MenuTheme.ClickSound();
			_onStart?.Invoke(current);
		}
	}

	private void Build()
	{
		_group = base.gameObject.AddComponent<CanvasGroup>();
		DeviceUI.Img(base.transform, new Color(0.004f, 0.008f, 0.018f, 0.86f), null, "Dim", raycast: true).rectTransform.FillParent();
		RectTransform parent = (RectTransform)base.transform;
		DeviceUI.Text(parent, DeviceUI.Track("NEW GAME  //  CHOOSE YOUR HUNTER"), MenuTheme.BodyBold, 18, MenuTheme.Accent, TextAnchor.UpperLeft, wrap: false, "Kicker").rectTransform.TopStrip(48f, 26f, 90f, 90f);
		Text text = DeviceUI.Text(parent, "SELECT CHARACTER", MenuTheme.Title, 54, MenuTheme.Text, TextAnchor.UpperLeft, wrap: false, "Title");
		text.rectTransform.TopStrip(74f, 70f, 90f, 90f);
		DeviceUI.AddGlow(text, MenuTheme.Accent, 0.6f);
		DeviceUI.Shadow(text, 3f, 0.7f);
		DeviceUI.Text(parent, "Your hunter for this whole playthrough. Each one plays differently.", MenuTheme.Body, 20, MenuTheme.Dim, TextAnchor.UpperRight, wrap: false, "Note").rectTransform.TopStrip(92f, 30f, 90f, 90f);
		DeviceUI.Img(parent, MenuTheme.Accent.Alpha(0.25f), null, "Rule").rectTransform.TopStrip(150f, 1f, 90f, 90f);
		((RectTransform)DeviceUI.Scroll(parent, out _list, 14f, new RectOffset(0, 10, 4, 4), MenuTheme.Accent.Alpha(0.5f), "Roster").transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(90f, -172f), new Vector2(430f, 770f));
		_previewArea = DeviceUI.Rect(parent, "Preview").Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-70f, -172f), new Vector2(640f, 790f));
		DeviceUI.Img(_previewArea, new Color(0.025f, 0.035f, 0.055f, 1f), DeviceUI.Chamfer, "Bg").rectTransform.FillParent();
		RectTransform rectTransform = DeviceUI.Rect(_previewArea, "Mask").FillParent(3f, 3f, 3f, 3f);
		rectTransform.gameObject.AddComponent<RectMask2D>();
		_previewImage = DeviceUI.Rect(rectTransform, "Render").gameObject.AddComponent<RawImage>();
		_previewImage.rectTransform.FillParent();
		AspectRatioFitter aspectRatioFitter = _previewImage.gameObject.AddComponent<AspectRatioFitter>();
		aspectRatioFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
		aspectRatioFitter.aspectRatio = 0.80851066f;
		_previewArea.gameObject.AddComponent<DragArea>().dragged = delegate(float dx)
		{
			_drag += dx * 0.35f;
			_idleSpin = 0f;
		};
		Image image = DeviceUI.Img(_previewArea, new Color(0f, 0.005f, 0.015f, 0.9f), MenuTheme.FadeUp, "Name Shade");
		image.rectTransform.anchorMin = Vector2.zero;
		image.rectTransform.anchorMax = new Vector2(1f, 0f);
		image.rectTransform.pivot = new Vector2(0.5f, 0f);
		image.rectTransform.sizeDelta = new Vector2(0f, 220f);
		image.raycastTarget = false;
		_previewFrame = DeviceUI.Img(_previewArea, Color.white, DeviceUI.ChamferBorder, "Frame");
		_previewFrame.rectTransform.FillParent();
		_name = DeviceUI.Text(_previewArea, "", MenuTheme.Title, 46, Color.white, TextAnchor.LowerCenter, wrap: false, "Name");
		_name.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 74f), new Vector2(620f, 64f));
		DeviceUI.Shadow(_name, 3f);
		_title = DeviceUI.Text(_previewArea, "", MenuTheme.BodyBold, 22, MenuTheme.Dim, TextAnchor.LowerCenter, wrap: false, "Title");
		_title.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 42f), new Vector2(620f, 30f));
		_nameGlowBar = DeviceUI.Img(_previewArea, Color.white, null, "Bar");
		_nameGlowBar.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(180f, 3f));
		Arrow(_previewArea, "<", -1);
		Arrow(_previewArea, ">", 1);
		DeviceUI.Text(_previewArea, DeviceUI.Track("DRAG TO TURN"), MenuTheme.Display, 10, MenuTheme.Faint, TextAnchor.UpperCenter, wrap: false, "Drag Hint").rectTransform.TopStrip(16f, 20f);
		((RectTransform)DeviceUI.Scroll(parent, out _details, 10f, new RectOffset(0, 16, 4, 12), MenuTheme.Accent.Alpha(0.5f), "Details").transform).Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-90f, -168f), new Vector2(560f, 736f));
		RectTransform rectTransform2 = DeviceUI.Rect(parent, "Buttons").Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-90f, 106f), new Vector2(560f, 58f));
		DeviceUI.HStack(rectTransform2, 16f, null, TextAnchor.MiddleRight);
		DeviceUI.Button(rectTransform2, DeviceUI.Track("BACK"), ButtonLook.Outline(MenuTheme.Accent, new Color(0.03f, 0.06f, 0.08f)), Close, MenuTheme.Display).Layout(-1f, 170f);
		_start = DeviceUI.Button(rectTransform2, DeviceUI.Track("START"), ButtonLook.Solid(MenuTheme.Accent, Color.black), StartGame, MenuTheme.Display);
		_start.Layout(-1f, 374f);
		_startLabel = _start.GetComponentInChildren<Text>(includeInactive: true);
		DeviceUI.Text(parent, "ARROWS / A D  SWITCH     DRAG  TURN     ENTER  START     ESC  BACK", MenuTheme.Body, 17, MenuTheme.Faint, TextAnchor.LowerCenter, wrap: false, "Keys").rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(1000f, 24f));
	}

	private void Arrow(RectTransform parent, string label, int dir)
	{
		RectTransform rectTransform = DeviceUI.Rect(parent, "Arrow " + label).Anchor(new Vector2((dir < 0) ? 0f : 1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((float)dir * -34f, 0f), new Vector2(54f, 90f));
		Image image = DeviceUI.Img(rectTransform, new Color(0f, 0f, 0f, 0.35f), DeviceUI.Chamfer, "Bg");
		image.rectTransform.FillParent();
		DeviceUI.Text(rectTransform, label, MenuTheme.Title, 34, MenuTheme.Text, TextAnchor.MiddleCenter).rectTransform.FillParent();
		DeviceUI.Clickable(rectTransform, delegate
		{
			Step(dir);
		}, image, new Color(0f, 0f, 0f, 0.35f), MenuTheme.Accent.Alpha(0.3f));
	}

	private void BuildCards()
	{
		DeviceUI.Clear(_list);
		_cards.Clear();
		for (int i = 0; i < _roster.Count; i++)
		{
			CharacterDefinition characterDefinition = _roster[i];
			int index = i;
			Card card = new Card
			{
				def = characterDefinition
			};
			RectTransform rectTransform = DeviceUI.Rect(_list, "Card " + characterDefinition.displayName);
			rectTransform.Layout(150f);
			card.bg = DeviceUI.Img(rectTransform, MenuTheme.PanelBg, DeviceUI.Chamfer, "Bg");
			card.bg.rectTransform.FillParent();
			card.bar = DeviceUI.Img(rectTransform, characterDefinition.accent, null, "Accent");
			card.bar.rectTransform.anchorMin = new Vector2(0f, 0f);
			card.bar.rectTransform.anchorMax = new Vector2(0f, 1f);
			card.bar.rectTransform.pivot = new Vector2(0f, 0.5f);
			card.bar.rectTransform.sizeDelta = new Vector2(4f, -24f);
			RectTransform parent = DeviceUI.Rect(rectTransform, "Portrait").Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(104f, 130f));
			DeviceUI.Img(parent, Color.black, null, "Portrait Bg").rectTransform.FillParent();
			card.portrait = DeviceUI.Rect(parent, "Image").gameObject.AddComponent<RawImage>();
			card.portrait.rectTransform.FillParent();
			card.portrait.raycastTarget = false;
			card.portrait.texture = CharacterStudio.Portrait(characterDefinition, Color.Lerp(new Color(0.03f, 0.04f, 0.06f), characterDefinition.accent, 0.18f));
			card.role = DeviceUI.Text(rectTransform, DeviceUI.Track((characterDefinition.role ?? "").ToUpperInvariant()), MenuTheme.Display, 11, characterDefinition.accent, TextAnchor.UpperLeft, wrap: false, "Role");
			card.role.rectTransform.FillParent(136f, 22f, 12f);
			card.name = DeviceUI.Text(rectTransform, characterDefinition.displayName, MenuTheme.Display, 23, MenuTheme.Text, TextAnchor.UpperLeft, wrap: true, "Name");
			card.name.rectTransform.FillParent(136f, 44f, 12f);
			DeviceUI.Text(rectTransform, characterDefinition.title, MenuTheme.Body, 18, MenuTheme.Dim, TextAnchor.UpperLeft, wrap: true, "Title").rectTransform.FillParent(136f, 104f, 12f);
			card.border = DeviceUI.Img(rectTransform, Color.white, DeviceUI.ChamferBorder, "Border");
			card.border.rectTransform.FillParent();
			DeviceUI.Clickable(rectTransform, delegate
			{
				Select(index, sound: true);
			});
			rectTransform.gameObject.AddComponent<PointerEnterCallback>().onEnter = delegate
			{
				if (index != _index)
				{
					MenuTheme.HoverSound();
				}
			};
			_cards.Add(card);
		}
		if (_roster.Count == 0)
		{
			DeviceUI.Text(_list, "No characters found. Add CharacterDefinition assets to a Resources/Characters folder.", MenuTheme.Body, 20, MenuTheme.Dim, TextAnchor.UpperLeft, wrap: true).Layout(80f);
		}
	}

	private void Step(int dir)
	{
		if (_roster != null && _roster.Count != 0)
		{
			Select((_index + dir + _roster.Count) % _roster.Count, sound: true);
		}
	}

	private void Select(int index, bool sound)
	{
		if (_roster == null || _roster.Count == 0)
		{
			_start.interactable = false;
			return;
		}
		_index = Mathf.Clamp(index, 0, _roster.Count - 1);
		CharacterDefinition current = Current;
		if (sound)
		{
			MenuTheme.ClickSound();
		}
		for (int i = 0; i < _cards.Count; i++)
		{
			Card card = _cards[i];
			bool flag = i == _index;
			card.bg.color = (flag ? Color.Lerp(MenuTheme.PanelBg, card.def.accent, 0.14f) : MenuTheme.PanelBg);
			card.border.color = (flag ? card.def.accent : MenuTheme.Accent.Alpha(0.12f));
			card.bar.gameObject.SetActive(flag);
			card.name.color = (flag ? Color.white : MenuTheme.Text);
		}
		_preview?.Show(current);
		_idleSpin = 1f;
		_name.text = current.displayName.ToUpperInvariant();
		_name.color = Color.Lerp(current.accent, Color.white, 0.35f);
		_title.text = current.title;
		_nameGlowBar.color = current.accent;
		_previewFrame.color = current.accent.Alpha(0.55f);
		_start.interactable = true;
		_start.colors = DeviceUI.Tints(current.accent, Color.Lerp(current.accent, Color.white, 0.2f), Color.Lerp(current.accent, Color.black, 0.2f));
		_startLabel.text = DeviceUI.Track("START AS " + current.displayName.ToUpperInvariant());
		_startLabel.color = new Color(0.02f, 0.02f, 0.03f);
		BuildDetails(current);
	}

	private void BuildDetails(CharacterDefinition def)
	{
		DeviceUI.Clear(_details);
		DeviceUI.Text(_details, DeviceUI.Track((def.role ?? "").ToUpperInvariant() + "  //  " + def.displayName.ToUpperInvariant()), MenuTheme.Display, 13, def.accent, TextAnchor.UpperLeft).Layout(22f);
		if (!string.IsNullOrEmpty(def.bio))
		{
			Text text = DeviceUI.Text(_details, def.bio, MenuTheme.Body, 20, MenuTheme.Text, TextAnchor.UpperLeft, wrap: true, "Bio");
			text.lineSpacing = 1.05f;
			text.Layout(-1f, -1f, 1f);
			text.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
		}
		Header("STATS");
		CharacterStats passiveStats = def.PassiveStats;
		StatRow("HEALTH", Mathf.Clamp01(passiveStats.maxHealth / 180f), Mathf.RoundToInt(passiveStats.maxHealth) + " HP", def.accent);
		StatRow("SPEED", Rel(passiveStats.moveSpeed), Pct(passiveStats.moveSpeed), def.accent);
		StatRow("JUMP", Rel(passiveStats.jumpHeight), Pct(passiveStats.jumpHeight), def.accent);
		StatRow("DAMAGE", Rel(passiveStats.damage), Pct(passiveStats.damage), def.accent);
		StatRow("TOUGHNESS", Rel(1f / Mathf.Max(0.05f, passiveStats.damageTaken)), (passiveStats.damageTaken < 0.995f) ? ("-" + Mathf.RoundToInt((1f - passiveStats.damageTaken) * 100f) + "% DMG TAKEN") : ((passiveStats.damageTaken > 1.005f) ? ("+" + Mathf.RoundToInt((passiveStats.damageTaken - 1f) * 100f) + "% DMG TAKEN") : "NORMAL"), def.accent);
		StatRow("STEALTH", Rel(1f / Mathf.Max(0.05f, passiveStats.noticeDistance)), (passiveStats.noticeDistance < 0.995f) ? ("SPOTTED AT " + Mathf.RoundToInt(passiveStats.noticeDistance * 100f) + "% RANGE") : "NORMAL", def.accent);
		Header("ABILITIES");
		if (def.activeAbility != null)
		{
			AbilityEntry(def.activeAbility, active: true);
		}
		foreach (CharacterAbility passiveAbility in def.passiveAbilities)
		{
			if (passiveAbility != null)
			{
				AbilityEntry(passiveAbility, active: false);
			}
		}
		if (def.activeAbility == null && def.passiveAbilities.Count == 0)
		{
			DeviceUI.Text(_details, "No special abilities.", MenuTheme.Body, 19, MenuTheme.Dim, TextAnchor.UpperLeft).Layout(26f);
		}
		_details.anchoredPosition = Vector2.zero;
	}

	private static float Rel(float multiplier)
	{
		return Mathf.Clamp01(0.5f + Mathf.Log(Mathf.Max(0.05f, multiplier)) * 0.9f);
	}

	private static string Pct(float multiplier)
	{
		int num = Mathf.RoundToInt((multiplier - 1f) * 100f);
		if (num != 0)
		{
			return ((num > 0) ? "+" : "") + num + "%";
		}
		return "NORMAL";
	}

	private void Header(string text)
	{
		RectTransform rectTransform = DeviceUI.Rect(_details, text);
		rectTransform.Layout(30f);
		DeviceUI.Text(rectTransform, DeviceUI.Track(text), MenuTheme.Display, 13, MenuTheme.Accent, TextAnchor.LowerLeft).rectTransform.FillParent(0f, 0f, 0f, 8f);
		Image image = DeviceUI.Img(rectTransform, MenuTheme.Accent.Alpha(0.2f), null, "Line");
		image.rectTransform.anchorMin = new Vector2(0f, 0f);
		image.rectTransform.anchorMax = new Vector2(1f, 0f);
		image.rectTransform.sizeDelta = new Vector2(0f, 1f);
	}

	private void StatRow(string label, float fraction, string value, Color accent)
	{
		RectTransform rectTransform = DeviceUI.Rect(_details, label);
		rectTransform.Layout(20f);
		DeviceUI.Text(rectTransform, DeviceUI.Track(label), MenuTheme.Display, 11, MenuTheme.Dim).rectTransform.FillParent();
		Image image = DeviceUI.Img(rectTransform, MenuTheme.Track, null, "Track");
		image.rectTransform.anchorMin = new Vector2(0f, 0.5f);
		image.rectTransform.anchorMax = new Vector2(1f, 0.5f);
		image.rectTransform.offsetMin = new Vector2(150f, -4f);
		image.rectTransform.offsetMax = new Vector2(-190f, 4f);
		Image image2 = DeviceUI.Img(image.transform, accent, null, "Fill");
		image2.rectTransform.anchorMin = Vector2.zero;
		image2.rectTransform.anchorMax = new Vector2(Mathf.Max(0.02f, fraction), 1f);
		RectTransform rectTransform2 = image2.rectTransform;
		Vector2 offsetMin = (image2.rectTransform.offsetMax = Vector2.zero);
		rectTransform2.offsetMin = offsetMin;
		Image image3 = DeviceUI.Img(image.transform, new Color(1f, 1f, 1f, 0.35f), null, "Normal");
		image3.rectTransform.anchorMin = new Vector2(0.5f, 0f);
		image3.rectTransform.anchorMax = new Vector2(0.5f, 1f);
		image3.rectTransform.sizeDelta = new Vector2(2f, 6f);
		DeviceUI.Text(rectTransform, value, MenuTheme.BodyBold, 17, (value == "NORMAL") ? MenuTheme.Faint : MenuTheme.Text, TextAnchor.MiddleRight).rectTransform.FillParent();
	}

	private void AbilityEntry(CharacterAbility a, bool active)
	{
		RectTransform rectTransform = DeviceUI.Rect(_details, a.abilityName);
		DeviceUI.VStack(rectTransform, 2f, new RectOffset(18, 6, 4, 4));
		rectTransform.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
		Image image = DeviceUI.Img(rectTransform, a.color, null, "Bar");
		image.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
		image.rectTransform.anchorMin = new Vector2(0f, 0f);
		image.rectTransform.anchorMax = new Vector2(0f, 1f);
		image.rectTransform.pivot = new Vector2(0f, 0.5f);
		image.rectTransform.sizeDelta = new Vector2(3f, 0f);
		string s = (active ? ("ACTIVE  [" + PlayerCharacter.AbilityKeyName + "]") : "PASSIVE");
		DeviceUI.Text(rectTransform, "<size=11><color=#" + ColorUtility.ToHtmlStringRGB(active ? a.color : MenuTheme.Dim) + ">" + DeviceUI.Track(s) + "</color></size>    " + a.abilityName.ToUpperInvariant(), MenuTheme.Display, 16, Color.Lerp(a.color, Color.white, 0.45f), TextAnchor.UpperLeft, wrap: true, "Name").Layout(22f);
		Text text = DeviceUI.Text(rectTransform, a.description, MenuTheme.Body, 18, MenuTheme.Text, TextAnchor.UpperLeft, wrap: true, "Description");
		text.Layout(-1f, -1f, 1f);
		text.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
		string text2 = string.Join("  //  ", a.TimingText, a.Details).Trim(' ', '/');
		if (!string.IsNullOrEmpty(text2))
		{
			Text text3 = DeviceUI.Text(rectTransform, text2, MenuTheme.Body, 15, MenuTheme.Dim, TextAnchor.UpperLeft, wrap: true, "Detail");
			text3.Layout(-1f, -1f, 1f);
			text3.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
		}
	}

	private void Update()
	{
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		_fade = Mathf.MoveTowards(_fade, 1f, unscaledDeltaTime * 6f);
		_group.alpha = _fade;
		_idleSpin = Mathf.MoveTowards(_idleSpin, 1f, unscaledDeltaTime * 0.4f);
		_preview?.Update(14f * _idleSpin, _drag);
		_drag = 0f;
		if (!IsOpen || _starting || Time.unscaledTime - _openedAt < 0.3f)
		{
			return;
		}
		Keyboard current = Keyboard.current;
		if (current != null)
		{
			if (current.leftArrowKey.wasPressedThisFrame || current.aKey.wasPressedThisFrame || current.upArrowKey.wasPressedThisFrame)
			{
				Step(-1);
			}
			if (current.rightArrowKey.wasPressedThisFrame || current.dKey.wasPressedThisFrame || current.downArrowKey.wasPressedThisFrame)
			{
				Step(1);
			}
			if (current.enterKey.wasPressedThisFrame || current.numpadEnterKey.wasPressedThisFrame)
			{
				StartGame();
			}
			if (current.escapeKey.wasPressedThisFrame)
			{
				Close();
			}
		}
	}
}
