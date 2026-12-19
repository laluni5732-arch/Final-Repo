using System.Text;
using Districts;
using UnityEngine;
using UnityEngine.UI;

namespace GameHUD;

public sealed class ItemTooltip
{
	private const float Width = 290f;

	private readonly RectTransform _screen;

	private readonly RectTransform _root;

	private readonly Image _accent;

	private readonly Text _name;

	private readonly Text _meta;

	private readonly Text _desc;

	private readonly Text _stats;

	private readonly StringBuilder _sb = new StringBuilder();

	private ItemStack _shown;

	private int _shownKey;

	public ItemTooltip(RectTransform screen)
	{
		_screen = screen;
		_root = HUDTheme.Rect("Tooltip", screen).Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), Vector2.zero, new Vector2(290f, 100f));
		CanvasGroup canvasGroup = _root.gameObject.AddComponent<CanvasGroup>();
		canvasGroup.blocksRaycasts = false;
		canvasGroup.interactable = false;
		Image image = _root.gameObject.AddComponent<Image>();
		image.sprite = HUDTheme.Panel;
		image.type = Image.Type.Sliced;
		image.color = new Color(0.02f, 0.03f, 0.05f, 1f);
		image.raycastTarget = false;
		VerticalLayoutGroup verticalLayoutGroup = _root.gameObject.AddComponent<VerticalLayoutGroup>();
		verticalLayoutGroup.padding = new RectOffset(14, 14, 12, 12);
		verticalLayoutGroup.spacing = 4f;
		verticalLayoutGroup.childControlWidth = true;
		verticalLayoutGroup.childControlHeight = true;
		verticalLayoutGroup.childForceExpandWidth = true;
		verticalLayoutGroup.childForceExpandHeight = false;
		_root.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
		_accent = HUDTheme.Img("Accent", _root, null, HUDTheme.Accent);
		LayoutElement layoutElement = _accent.gameObject.AddComponent<LayoutElement>();
		layoutElement.preferredHeight = 2f;
		layoutElement.minHeight = 2f;
		_name = Line("Name", 19, HUDTheme.TextMain, FontStyle.Bold);
		_meta = Line("Meta", 12, HUDTheme.TextDim, FontStyle.Bold);
		_desc = Line("Description", 14, new Color(0.8f, 0.85f, 0.9f), FontStyle.Normal);
		_stats = Line("Stats", 14, HUDTheme.Accent, FontStyle.Normal);
		_stats.lineSpacing = 1.1f;
		Image image2 = HUDTheme.Img("Frame", _root, HUDTheme.Frame, HUDTheme.Accent.WithAlpha(0.4f));
		image2.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
		image2.rectTransform.Fill();
		_root.gameObject.SetActive(value: false);
	}

	private Text Line(string name, int size, Color color, FontStyle style)
	{
		Text text = HUDTheme.Label(name, _root, "", size, color, TextAnchor.UpperLeft, style);
		text.horizontalOverflow = HorizontalWrapMode.Wrap;
		return text;
	}

	public void Show(ItemStack s, Vector2 screenPos)
	{
		if (s == null)
		{
			Hide();
			return;
		}
		int num = s.Count * 7919 + s.Magazine * 31 + (s.Contents?.UsedSlots ?? 0);
		if (_shown != s || _shownKey != num || !_root.gameObject.activeSelf)
		{
			_shown = s;
			_shownKey = num;
			ItemDefinition item = s.Item;
			Color color = HUDTheme.RarityColor(item.rarity);
			_accent.color = color;
			_name.text = item.DisplayName + ((s.Count > 1) ? $"  <color=#{HUDTheme.Hex(HUDTheme.TextDim)}>x{s.Count}</color>" : "");
			_name.color = color;
			_meta.text = item.Category.ToString().ToUpperInvariant() + "  ·  " + item.rarity.ToString().ToUpperInvariant();
			_desc.text = item.description;
			_desc.gameObject.SetActive(!string.IsNullOrEmpty(item.description));
			_sb.Clear();
			if (item is WeaponDefinition { UsesMagazine: not false } weaponDefinition)
			{
				_sb.Append("Loaded  ").Append(s.Magazine).Append(" / ")
					.Append(weaponDefinition.magazineSize)
					.Append('\n');
			}
			if (s.Contents != null)
			{
				_sb.Append("Holding  ").Append(s.Contents.UsedSlots).Append(" / ")
					.Append(s.Contents.Size)
					.Append(" slots\n");
			}
			item.AppendStats(_sb);
			if (item.requiredLevel > 1)
			{
				bool flag = item.LockedAt(CityZones.LocalLevel);
				_sb.Append("<color=#").Append(flag ? "FF5A4A" : HUDTheme.Hex(HUDTheme.TextDim)).Append(">Requires level ")
					.Append(item.requiredLevel)
					.Append("</color>\n");
			}
			_sb.Append(Hint(s));
			_stats.text = _sb.ToString().TrimEnd('\n');
			_root.gameObject.SetActive(value: true);
			LayoutRebuilder.ForceRebuildLayoutImmediate(_root);
		}
		Position(screenPos);
	}

	private static string Hint(ItemStack s)
	{
		string text = HUDTheme.Hex(HUDTheme.TextDim);
		if (s.Item is BackpackDefinition)
		{
			return "\n<color=#" + text + ">Right-click: equip / unequip</color>";
		}
		if (s.Item.Category == ItemCategory.Weapon || s.Item.Category == ItemCategory.Consumable)
		{
			return "\n<color=#" + text + ">Right-click: equip</color>";
		}
		return "";
	}

	private void Position(Vector2 screenPos)
	{
		if (HUDTheme.ScreenToLocal(_screen, screenPos, out var local))
		{
			Vector2 vector = _screen.rect.size * 0.5f;
			Vector2 size = _root.rect.size;
			bool flag = local.x + 22f + size.x > vector.x;
			bool flag2 = local.y - 22f - size.y < 0f - vector.y;
			_root.pivot = new Vector2(flag ? 1f : 0f, flag2 ? 0f : 1f);
			_root.anchoredPosition = local + new Vector2(flag ? (-22f) : 22f, flag2 ? 22f : (-22f));
			_root.SetAsLastSibling();
		}
	}

	public void Hide()
	{
		if (_root.gameObject.activeSelf)
		{
			_root.gameObject.SetActive(value: false);
		}
		_shown = null;
	}
}
