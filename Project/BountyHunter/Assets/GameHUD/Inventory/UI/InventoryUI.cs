using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GameHUD
{
    /// <summary>
    /// The inventory window (Tab / I). Left: the BACKPACKS section (backpack slots) and the separate storage of
    /// the selected backpack. Right: the TRINKETS slots (with what they're doing for you) and the main inventory. The hotbar at the bottom-left stays live while it is open,
    /// so items can be dragged between all of them. Drag outside the window to drop an item on the ground.
    /// </summary>
    public class InventoryUI : MonoBehaviour
    {
        const float Pad = 26f, ColumnGap = 40f, TitleH = 64f, HeaderH = 26f, BackpackSlotSize = 74f;
        const int BackpackColumns = 4, BackpackRows = 5, MainColumns = 6, MainRows = 5;

        InventoryUIContext _ctx;
        PlayerInventory _inv;
        float _slot, _gap;

        RectTransform _panel, _dim, _bpGridContent;
        CanvasGroup _panelGroup, _dimGroup;
        ItemSlotUI[] _mainSlots, _bpSlots, _trinketSlots;
        Text _trinketCount, _trinketBonus;
        string _trinketKey;
        readonly List<TrinketDefinition> _worn = new List<TrinketDefinition>();
        readonly List<string> _bonusLines = new List<string>();
        readonly List<ItemSlotUI> _bpGridSlots = new List<ItemSlotUI>();
        Text _mainCount, _bpTitle, _bpCount, _bpEmpty;
        Text[] _bpSlotLabels;
        ItemContainer _shownBackpack;
        bool _bpShownOnce;
        int _selectedBackpack;
        float _fade;

        public bool IsOpen { get; private set; }
        public RectTransform Dim => _dim;
        public RectTransform Panel => _panel;

        public static InventoryUI Build(RectTransform screen, InventoryUIContext ctx, PlayerInventory inv, float slot, float gap)
        {
            var go = new GameObject("Inventory UI");
            go.transform.SetParent(screen, false);
            var ui = go.AddComponent<InventoryUI>();
            ui._ctx = ctx;
            ui._inv = inv;
            ui._slot = slot;
            ui._gap = gap;
            ui.BuildWindow(screen);
            ctx.Tooltip = new ItemTooltip(screen);
            ctx.BuildGhost();
            ui.SetOpen(false, true);
            return ui;
        }

        float GridW(int cols) => cols * _slot + (cols - 1) * _gap;
        float GridH(int rows) => rows * _slot + (rows - 1) * _gap;

        void BuildWindow(RectTransform screen)
        {
            // Full-screen dim; it is also the "drop on the ground" zone.
            var dimImg = HUDTheme.Img("Inventory Dim", screen, null, new Color(0.01f, 0.015f, 0.03f, 0.8f), raycast: true);
            _dim = dimImg.rectTransform.Fill();
            _dimGroup = _dim.gameObject.AddComponent<CanvasGroup>();
            _ctx.DropZone = _dim.gameObject;

            float leftW = GridW(BackpackColumns), rightW = GridW(MainColumns);
            float bpSectionH = HeaderH + BackpackSlotSize + 22f + 18f;
            float gridH = GridH(Mathf.Max(BackpackRows, MainRows));
            float w = Pad + leftW + ColumnGap + rightW + Pad;
            float h = TitleH + bpSectionH + HeaderH + gridH + Pad;

            var panelImg = HUDTheme.Img("Inventory Window", screen, HUDTheme.Panel, HUDTheme.PanelBg, raycast: true);
            _panel = panelImg.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(w, h));
            _panelGroup = _panel.gameObject.AddComponent<CanvasGroup>();
            HUDTheme.Img("Frame", _panel, HUDTheme.Frame, HUDTheme.Accent.WithAlpha(0.35f)).rectTransform.Fill();
            HUDTheme.Img("Top Accent", _panel, null, HUDTheme.Accent).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -1f), new Vector2(140f, 3f));

            // Title bar.
            var title = HUDTheme.Label("Title", _panel, "INVENTORY", 28, HUDTheme.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold);
            title.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad, -8f), new Vector2(300f, 46f));
            var close = HUDTheme.Label("Close", _panel, $"<color=#{HUDTheme.Hex(HUDTheme.Accent)}>TAB</color>  CLOSE", 14, HUDTheme.TextDim, TextAnchor.MiddleRight, FontStyle.Bold);
            close.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-Pad, -8f), new Vector2(200f, 46f));
            HUDTheme.Img("Divider", _panel, null, new Color(1f, 1f, 1f, 0.08f)).rectTransform
                .Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -TitleH + 8f), new Vector2(w - Pad * 2f, 1f));

            float x0 = Pad, x1 = Pad + leftW + ColumnGap;
            float y = -TitleH;

            // ---- BACKPACKS section: one slot per equippable backpack.
            Header(_panel, "BACKPACKS", x0, y, leftW, out _);
            _bpSlots = new ItemSlotUI[_inv.Backpacks.Size];
            _bpSlotLabels = new Text[_inv.Backpacks.Size];
            var hint = ItemIcons.Get(ItemIconShape.Backpack, new Color(0.7f, 0.75f, 0.8f));
            for (int i = 0; i < _bpSlots.Length; i++)
            {
                var s = ItemSlotUI.Create(_panel, "Backpack Slot " + (i + 1), BackpackSlotSize, _ctx, _inv.Backpacks, i, null, hint);
                ((RectTransform)s.transform).Place(new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(x0 + i * (BackpackSlotSize + 12f), y - HeaderH - 2f), new Vector2(BackpackSlotSize, BackpackSlotSize));
                int index = i;
                s.Clicked = _ => SelectBackpack(index);
                _bpSlots[i] = s;
                var lbl = HUDTheme.Label("Label", _panel, "PACK " + (i + 1), 11, HUDTheme.TextDim, TextAnchor.MiddleCenter, FontStyle.Bold);
                lbl.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(x0 + i * (BackpackSlotSize + 12f) + BackpackSlotSize * 0.5f, y - HeaderH - BackpackSlotSize - 6f), new Vector2(BackpackSlotSize + 10f, 16f));
                _bpSlotLabels[i] = lbl;
            }

            // ---- TRINKETS section (top right): worn trinkets and what they add up to.
            Header(_panel, "TRINKETS", x1, y, rightW, out _trinketCount);
            int nt = _inv.Trinkets != null ? _inv.Trinkets.Size : 0;
            _trinketSlots = new ItemSlotUI[nt];
            var charm = ItemIcons.Get(ItemIconShape.TeddyBear, new Color(0.7f, 0.75f, 0.8f));
            float tStep = BackpackSlotSize + 10f;
            for (int i = 0; i < nt; i++)
            {
                var s = ItemSlotUI.Create(_panel, "Trinket Slot " + (i + 1), BackpackSlotSize, _ctx, _inv.Trinkets, i, null, charm);
                ((RectTransform)s.transform).Place(new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(x1 + i * tStep, y - HeaderH - 2f), new Vector2(BackpackSlotSize, BackpackSlotSize));
                _trinketSlots[i] = s;
            }
            float bonusX = x1 + nt * tStep + 6f;
            _trinketBonus = HUDTheme.Label("Trinket Bonuses", _panel, "", 13, new Color(0.78f, 0.83f, 0.88f), TextAnchor.UpperLeft);
            _trinketBonus.lineSpacing = 1.15f;
            _trinketBonus.horizontalOverflow = HorizontalWrapMode.Wrap;
            _trinketBonus.verticalOverflow = VerticalWrapMode.Truncate;
            _trinketBonus.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(bonusX, y - HeaderH - 2f),
                new Vector2(Mathf.Max(80f, x1 + rightW - bonusX), BackpackSlotSize + 18f));

            y -= bpSectionH;

            // ---- Selected backpack's own storage.
            Header(_panel, "", x0, y, leftW, out _bpCount);
            _bpTitle = HUDTheme.Label("Backpack Title", _panel, "", 15, HUDTheme.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold);
            _bpTitle.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x0, y), new Vector2(leftW - 60f, HeaderH));
            _bpGridContent = Grid(_panel, "Backpack Storage", x0, y - HeaderH, BackpackColumns, BackpackRows);
            _bpEmpty = HUDTheme.Label("Empty", _panel, "No backpack equipped.\n\nDrag a backpack into a\nPACK slot above to open\nits separate storage.",
                14, HUDTheme.TextDim, TextAnchor.MiddleCenter);
            _bpEmpty.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x0, y - HeaderH), new Vector2(leftW, GridH(BackpackRows)));

            // ---- Main inventory.
            Header(_panel, "MAIN INVENTORY", x1, y, rightW, out _mainCount);
            var mainContent = Grid(_panel, "Main Inventory", x1, y - HeaderH, MainColumns, MainRows);
            _mainSlots = new ItemSlotUI[_inv.Main.Size];
            for (int i = 0; i < _mainSlots.Length; i++)
                _mainSlots[i] = ItemSlotUI.Create(mainContent, "Slot " + (i + 1), _slot, _ctx, _inv.Main, i);
        }

        void Header(RectTransform parent, string text, float x, float y, float width, out Text count)
        {
            var t = HUDTheme.Label("Header " + text, parent, text, 14, HUDTheme.TextDim, TextAnchor.MiddleLeft, FontStyle.Bold);
            t.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(width, HeaderH));
            count = HUDTheme.Label("Count", parent, "", 14, HUDTheme.TextMain, TextAnchor.MiddleRight, FontStyle.Bold);
            count.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(width, HeaderH));
        }

        /// <summary>A scrollable grid area (scrolls if a container has more slots than fit).</summary>
        RectTransform Grid(RectTransform parent, string name, float x, float y, int cols, int rows)
        {
            var viewport = HUDTheme.Img(name, parent, null, new Color(0, 0, 0, 0), raycast: true).rectTransform;
            viewport.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(GridW(cols) + 8f, GridH(rows) + 8f));
            viewport.anchoredPosition -= new Vector2(4f, -4f);
            viewport.gameObject.AddComponent<RectMask2D>();

            var content = HUDTheme.Rect("Content", viewport);
            content.anchorMin = content.anchorMax = new Vector2(0f, 1f);
            content.pivot = new Vector2(0f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(GridW(cols) + 8f, 0f);
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.padding = new RectOffset(4, 4, 4, 4);
            grid.cellSize = new Vector2(_slot, _slot);
            grid.spacing = new Vector2(_gap, _gap);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = cols;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 24f;
            scroll.inertia = false;
            return content;
        }

        // ------------------------------------------------------------------ open / close

        public void SetOpen(bool open, bool instant = false)
        {
            IsOpen = open;
            _ctx.Open = open;
            if (!open)
            {
                _ctx.CancelDrag();
                _ctx.Tooltip?.Hide();
                _ctx.SetHovered(null);
            }
            else
            {
                _dim.gameObject.SetActive(true);
                _panel.gameObject.SetActive(true);
                if (_inv.Backpacks[_selectedBackpack] == null) AutoSelectBackpack();
            }
            if (instant) _fade = open ? 1f : 0f;
            ApplyFade();
        }

        void ApplyFade()
        {
            _dimGroup.alpha = _fade;
            _panelGroup.alpha = _fade;
            _panel.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, _fade);
            bool visible = _fade > 0.001f || IsOpen;
            _dimGroup.blocksRaycasts = _panelGroup.blocksRaycasts = IsOpen;
            if (_dim.gameObject.activeSelf != visible) _dim.gameObject.SetActive(visible);
            if (_panel.gameObject.activeSelf != visible) _panel.gameObject.SetActive(visible);
        }

        void SelectBackpack(int index)
        {
            if (index == _selectedBackpack) return;
            _selectedBackpack = index;
            HUDAudio.Play(HUDAudio.UIClick, 0.7f);
        }

        void AutoSelectBackpack()
        {
            for (int i = 0; i < _inv.Backpacks.Size; i++)
                if (_inv.Backpacks[i] != null) { _selectedBackpack = i; return; }
        }

        // ------------------------------------------------------------------ per frame

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _fade = Mathf.MoveTowards(_fade, IsOpen ? 1f : 0f, dt * 9f);
            ApplyFade();
            if (!_panel.gameObject.activeSelf) return;

            // If the shown backpack slot was emptied, jump to another equipped backpack.
            if (_inv.Backpacks[_selectedBackpack] == null && !_ctx.Dragging) AutoSelectBackpack();
            var bpStack = _inv.Backpacks[_selectedBackpack];
            var contents = bpStack?.Contents;
            if (contents != _shownBackpack || !_bpShownOnce) RebuildBackpackGrid(contents);
            _ctx.OpenBackpack = contents;

            for (int i = 0; i < _bpSlots.Length; i++)
            {
                _bpSlots[i].Selected = i == _selectedBackpack && _inv.Backpacks[i] != null;
                _bpSlots[i].Refresh(dt);
                _bpSlotLabels[i].color = _bpSlots[i].Selected ? HUDTheme.Accent : HUDTheme.TextDim;
            }
            foreach (var s in _mainSlots) s.Refresh(dt);
            if (_trinketSlots != null) foreach (var s in _trinketSlots) s.Refresh(dt);
            RefreshTrinketBonuses();
            foreach (var s in _bpGridSlots) s.Refresh(dt);

            _mainCount.text = $"{_inv.Main.UsedSlots} / {_inv.Main.Size}";
            if (contents != null)
            {
                _bpTitle.text = bpStack.Item.DisplayName.ToUpperInvariant();
                _bpTitle.color = HUDTheme.RarityColor(bpStack.Item.rarity);
                _bpCount.text = $"{contents.UsedSlots} / {contents.Size}";
            }

            UpdateTooltipAndHotkeys();
        }

        /// <summary>"+10 max health / +1 health / second ..." for the trinkets being worn (rebuilt only when they change).</summary>
        void RefreshTrinketBonuses()
        {
            if (_trinketBonus == null || _inv.Trinkets == null) return;
            TrinketDefinition.Equipped(_worn);
            string key = _inv.Trinkets.UsedSlots.ToString();
            foreach (var t in _worn) key += "|" + t.name;
            if (key == _trinketKey) return;
            _trinketKey = key;
            _trinketCount.text = $"{_inv.Trinkets.UsedSlots} / {_inv.Trinkets.Size}";
            if (_worn.Count == 0)
            {
                _trinketBonus.text = "<color=#8a94a0>No trinkets worn.\nBuy them at 24/7 stores.</color>";
                return;
            }
            _bonusLines.Clear();
            foreach (var t in _worn) t.Describe(_bonusLines);
            string k = HUDTheme.Hex(HUDTheme.Accent);
            var sb = new System.Text.StringBuilder();
            foreach (var l in _bonusLines) sb.Append("<color=#").Append(k).Append(">▸</color> ").Append(l).Append('\n');
            _trinketBonus.text = sb.ToString().TrimEnd('\n');
        }

        void RebuildBackpackGrid(ItemContainer contents)
        {
            _bpShownOnce = true;
            _shownBackpack = contents;
            foreach (var s in _bpGridSlots)
            {
                _ctx.ClearHover(s);
                if (_ctx.DragSource == s) _ctx.CancelDrag();
                Destroy(s.gameObject);
            }
            _bpGridSlots.Clear();
            _bpEmpty.gameObject.SetActive(contents == null);
            if (contents == null)
            {
                _bpTitle.text = "NO BACKPACK";
                _bpTitle.color = HUDTheme.TextDim;
                _bpCount.text = "";
                return;
            }
            for (int i = 0; i < contents.Size; i++)
                _bpGridSlots.Add(ItemSlotUI.Create(_bpGridContent, "Slot " + (i + 1), _slot, _ctx, contents, i));
        }

        void UpdateTooltipAndHotkeys()
        {
            var hovered = _ctx.Hovered;
            Vector2 mouse = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null) mouse = Mouse.current.position.ReadValue();
#endif
            if (IsOpen && hovered != null && !_ctx.Dragging && hovered.Stack != null) _ctx.Tooltip.Show(hovered.Stack, mouse);
            else _ctx.Tooltip.Hide();

#if ENABLE_INPUT_SYSTEM
            // Number keys over an item: put it into that hotbar slot.
            var kb = Keyboard.current;
            if (!IsOpen || hovered == null || kb == null || _ctx.Dragging || hovered.Stack == null) return;
            for (int i = 0; i < _inv.Hotbar.Size; i++)
            {
                var key = i == 9 ? Key.Digit0 : Key.Digit1 + i;
                if (!kb[key].wasPressedThisFrame) continue;
                if (hovered.Container == _inv.Hotbar && hovered.Index == i) return;
                var r = ItemContainer.Transfer(hovered.Container, hovered.Index, _inv.Hotbar, i, hovered.Stack.Count);
                if (r == ItemContainer.TransferResult.Rejected)
                {
                    HUDAudio.Play(HUDAudio.Deny);
                    HUDMessages.Show(hovered.Container.RejectMessage, HUDTheme.Hot);
                }
                else if (r != ItemContainer.TransferResult.Nothing) HUDAudio.Play(HUDAudio.UIClick);
                return;
            }
#endif
        }
    }
}
