using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace GameHUD
{
    /// <summary>Hover card for an item: name (rarity colour), category, description and stats.</summary>
    public sealed class ItemTooltip
    {
        const float Width = 290f;
        readonly RectTransform _screen, _root;
        readonly Image _accent;
        readonly Text _name, _meta, _desc, _stats;
        readonly StringBuilder _sb = new StringBuilder();
        ItemStack _shown;
        int _shownKey;

        public ItemTooltip(RectTransform screen)
        {
            _screen = screen;
            _root = HUDTheme.Rect("Tooltip", screen).Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), Vector2.zero, new Vector2(Width, 100));
            var cg = _root.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;

            var bg = _root.gameObject.AddComponent<Image>();
            bg.sprite = HUDTheme.Panel;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.02f, 0.03f, 0.05f, 1f);
            bg.raycastTarget = false;

            var layout = _root.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(14, 14, 12, 12);
            layout.spacing = 4f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = _root.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _accent = HUDTheme.Img("Accent", _root, null, HUDTheme.Accent);
            var le = _accent.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 2f;
            le.minHeight = 2f;

            _name = Line("Name", 19, HUDTheme.TextMain, FontStyle.Bold);
            _meta = Line("Meta", 12, HUDTheme.TextDim, FontStyle.Bold);
            _desc = Line("Description", 14, new Color(0.8f, 0.85f, 0.9f), FontStyle.Normal);
            _stats = Line("Stats", 14, HUDTheme.Accent, FontStyle.Normal);
            _stats.lineSpacing = 1.1f;

            var frame = HUDTheme.Img("Frame", _root, HUDTheme.Frame, HUDTheme.Accent.WithAlpha(0.4f));
            frame.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            frame.rectTransform.Fill();

            _root.gameObject.SetActive(false);
        }

        Text Line(string name, int size, Color color, FontStyle style)
        {
            var t = HUDTheme.Label(name, _root, "", size, color, TextAnchor.UpperLeft, style);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return t;
        }

        public void Show(ItemStack s, Vector2 screenPos)
        {
            if (s == null) { Hide(); return; }
            int key = s.Count * 7919 + s.Magazine * 31 + (s.Contents?.UsedSlots ?? 0);
            if (_shown != s || _shownKey != key || !_root.gameObject.activeSelf)
            {
                _shown = s;
                _shownKey = key;
                var item = s.Item;
                var rarity = HUDTheme.RarityColor(item.rarity);
                _accent.color = rarity;
                _name.text = item.DisplayName + (s.Count > 1 ? $"  <color=#{HUDTheme.Hex(HUDTheme.TextDim)}>x{s.Count}</color>" : "");
                _name.color = rarity;
                _meta.text = $"{item.Category.ToString().ToUpperInvariant()}  ·  {item.rarity.ToString().ToUpperInvariant()}";
                _desc.text = item.description;
                _desc.gameObject.SetActive(!string.IsNullOrEmpty(item.description));

                _sb.Clear();
                if (item is WeaponDefinition w && w.UsesMagazine)
                    _sb.Append("Loaded  ").Append(s.Magazine).Append(" / ").Append(w.magazineSize).Append('\n');
                if (s.Contents != null)
                    _sb.Append("Holding  ").Append(s.Contents.UsedSlots).Append(" / ").Append(s.Contents.Size).Append(" slots\n");
                item.AppendStats(_sb);
                if (item.requiredLevel > 1)
                {
                    // Shops only sell it from this level (what you already own you can always use).
                    bool locked = item.LockedAt(Districts.CityZones.LocalLevel);
                    _sb.Append("<color=#").Append(locked ? "FF5A4A" : HUDTheme.Hex(HUDTheme.TextDim)).Append(">Requires level ")
                       .Append(item.requiredLevel).Append("</color>\n");
                }
                _sb.Append(Hint(s));
                _stats.text = _sb.ToString().TrimEnd('\n');
                _root.gameObject.SetActive(true);
                LayoutRebuilder.ForceRebuildLayoutImmediate(_root);
            }
            Position(screenPos);
        }

        static string Hint(ItemStack s)
        {
            string c = HUDTheme.Hex(HUDTheme.TextDim);
            if (s.Item is BackpackDefinition) return $"\n<color=#{c}>Right-click: equip / unequip</color>";
            if (s.Item.Category == ItemCategory.Weapon || s.Item.Category == ItemCategory.Consumable)
                return $"\n<color=#{c}>Right-click: equip</color>";
            return "";
        }

        void Position(Vector2 screenPos)
        {
            if (!HUDTheme.ScreenToLocal(_screen, screenPos, out var local)) return;
            var half = _screen.rect.size * 0.5f;
            var size = _root.rect.size;
            bool flipX = local.x + 22f + size.x > half.x;
            bool flipY = local.y - 22f - size.y < -half.y;
            _root.pivot = new Vector2(flipX ? 1f : 0f, flipY ? 0f : 1f);
            _root.anchoredPosition = local + new Vector2(flipX ? -22f : 22f, flipY ? 22f : -22f);
            _root.SetAsLastSibling();
        }

        public void Hide()
        {
            if (_root.gameObject.activeSelf) _root.gameObject.SetActive(false);
            _shown = null;
        }
    }
}
