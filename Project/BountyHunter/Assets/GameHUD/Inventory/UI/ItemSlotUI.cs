using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GameHUD
{
    /// <summary>
    /// One item slot (hotbar, main inventory, backpack slot or backpack storage). Shows the icon, stack count,
    /// rarity frame, ammo / capacity bar, and handles drag &amp; drop, shift-click and right-click while the
    /// inventory is open.
    /// </summary>
    public class ItemSlotUI : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
    {
        InventoryUIContext _ctx;
        ItemContainer _container;
        int _index;
        RectTransform _rt;
        Image _glow, _bg, _frame, _icon, _barBg, _bar;
        Text _count, _key;
        Sprite _emptyHint;

        ItemDefinition _shownItem;
        int _shownCountKey = int.MinValue;
        float _scale = 1f;

        public ItemContainer Container => _container;
        public int Index => _index;
        public ItemStack Stack => _container[_index];
        public bool Selected { get; set; }
        /// <summary>Grow slightly when selected (hotbar).</summary>
        public bool GrowWhenSelected { get; set; }
        /// <summary>Plain left click (no modifiers) while the inventory is open.</summary>
        public Action<ItemSlotUI> Clicked;

        public static ItemSlotUI Create(Transform parent, string name, float size, InventoryUIContext ctx,
                                        ItemContainer container, int index, string keyLabel = null, Sprite emptyHint = null)
        {
            var rt = HUDTheme.Rect(name, parent);
            rt.sizeDelta = new Vector2(size, size);
            var slot = rt.gameObject.AddComponent<ItemSlotUI>();
            slot._rt = rt;
            slot._ctx = ctx;
            slot._container = container;
            slot._index = index;
            slot._emptyHint = emptyHint;

            slot._glow = HUDTheme.Img("Glow", rt, HUDTheme.Glow, Color.clear);
            slot._glow.type = Image.Type.Simple;
            slot._glow.rectTransform.Fill(-size * 0.35f);
            slot._bg = HUDTheme.Img("Background", rt, HUDTheme.Panel, HUDTheme.SlotBg, raycast: true);
            slot._bg.rectTransform.Fill();
            slot._icon = HUDTheme.Img("Icon", rt, null, Color.white);
            slot._icon.rectTransform.Fill(size * 0.13f);
            slot._icon.preserveAspect = true;
            slot._barBg = HUDTheme.Img("BarBg", rt, null, new Color(0f, 0f, 0f, 0.6f));
            slot._barBg.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 5), new Vector2(size - 14, 3));
            slot._bar = HUDTheme.Img("Bar", slot._barBg.rectTransform, null, HUDTheme.Accent);
            slot._bar.rectTransform.anchorMin = Vector2.zero;
            slot._bar.rectTransform.anchorMax = new Vector2(1f, 1f);
            slot._bar.rectTransform.pivot = new Vector2(0f, 0.5f);
            slot._bar.rectTransform.offsetMin = slot._bar.rectTransform.offsetMax = Vector2.zero;
            slot._frame = HUDTheme.Img("Frame", rt, HUDTheme.Frame, Color.white);
            slot._frame.rectTransform.Fill();
            slot._count = HUDTheme.Label("Count", rt, "", Mathf.RoundToInt(size * 0.25f), HUDTheme.TextMain, TextAnchor.LowerRight, FontStyle.Bold);
            slot._count.rectTransform.Fill(5f);
            HUDTheme.AddShadow(slot._count);
            if (!string.IsNullOrEmpty(keyLabel))
            {
                slot._key = HUDTheme.Label("Key", rt, keyLabel, Mathf.RoundToInt(size * 0.2f), HUDTheme.TextDim, TextAnchor.UpperLeft, FontStyle.Bold);
                slot._key.rectTransform.Fill(5f);
            }
            slot.Refresh(0f);
            return slot;
        }

        /// <summary>Updates visuals from the slot's current contents (cheap; called every frame).</summary>
        public void Refresh(float dt)
        {
            var s = _container[_index];
            var item = s?.Item;
            if (item != _shownItem)
            {
                _shownItem = item;
                _icon.sprite = item != null ? item.Icon : _emptyHint;
                _shownCountKey = int.MinValue;
            }
            _icon.enabled = _icon.sprite != null;

            bool hovered = _ctx.Open && _ctx.Hovered == this;
            bool draggingFrom = _ctx.DragSource == this && s != null && _ctx.DragAmount >= s.Count;
            _icon.color = new Color(1f, 1f, 1f, item == null ? 0.13f : draggingFrom ? 0.3f : 1f);

            // Count text / bar: backpacks show used capacity, guns show their magazine, stacks show a count.
            int key; float bar = -1f; Color barCol = HUDTheme.Accent;
            if (s == null) key = -1;
            else if (s.Contents != null)
            {
                int used = s.Contents.UsedSlots;
                key = 1_000_000 + used;
                bar = used / (float)Mathf.Max(1, s.Contents.Size);
                barCol = bar >= 1f ? HUDTheme.Hot : HUDTheme.Warn;
            }
            else if (item is WeaponDefinition w && w.UsesMagazine)
            {
                key = 2_000_000 + s.Magazine;
                bar = s.Magazine / (float)Mathf.Max(1, w.magazineSize);
                barCol = s.Magazine == 0 ? HUDTheme.Hot : bar < 0.3f ? HUDTheme.Warn : HUDTheme.Accent;
            }
            else key = s.Count;

            if (key != _shownCountKey)
            {
                _shownCountKey = key;
                if (s == null) _count.text = "";
                else if (s.Contents != null) _count.text = $"{s.Contents.UsedSlots}/{s.Contents.Size}";
                else if (item is WeaponDefinition) _count.text = "";
                else _count.text = s.Count > 1 ? s.Count.ToString() : "";
            }
            _barBg.enabled = _bar.enabled = bar >= 0f;
            if (bar >= 0f)
            {
                _bar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(bar), 1f);
                _bar.color = barCol;
            }

            // Frame / glow / background.
            Color frame = Selected ? HUDTheme.Accent
                        : item != null ? HUDTheme.RarityColor(item.rarity).WithAlpha(0.55f)
                        : new Color(1f, 1f, 1f, 0.12f);
            if (hovered) frame = Color.Lerp(frame, Color.white, 0.5f).WithAlpha(0.95f);
            _frame.color = frame;
            _glow.color = Selected ? HUDTheme.Accent.WithAlpha(0.28f) : Color.clear;
            _bg.color = hovered ? HUDTheme.SlotBgHover : Selected ? new Color(0.08f, 0.15f, 0.17f, 0.94f) : HUDTheme.SlotBg;

            float targetScale = GrowWhenSelected && Selected ? 1.08f : 1f;
            _scale = dt > 0f ? Mathf.MoveTowards(_scale, targetScale, dt * 1.2f) : targetScale;
            _rt.localScale = new Vector3(_scale, _scale, 1f);
        }

        // ------------------------------------------------------------------ pointer events

        public void OnPointerEnter(PointerEventData e)
        {
            if (_ctx.Open) _ctx.SetHovered(this);
        }

        public void OnPointerExit(PointerEventData e) => _ctx.ClearHover(this);

        public void OnBeginDrag(PointerEventData e)
        {
            if (!_ctx.Open || _ctx.Dragging || e.button == PointerEventData.InputButton.Middle) return;
            var s = Stack;
            if (s == null) return;
            int amount = e.button == PointerEventData.InputButton.Right && s.Count > 1 ? (s.Count + 1) / 2 : s.Count;
            _ctx.BeginDrag(this, amount, e.position);
        }

        public void OnDrag(PointerEventData e)
        {
            if (_ctx.DragSource == this) _ctx.MoveGhost(e.position);
        }

        public void OnDrop(PointerEventData e)
        {
            if (_ctx.Dragging) _ctx.DropOn(this);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (_ctx.DragSource == this) _ctx.EndDrag(this, e.pointerCurrentRaycast.gameObject);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (!_ctx.Open || e.dragging || _ctx.Dragging || Time.frameCount == _ctx.LastDragEndFrame) return;
            bool shift = false;
#if ENABLE_INPUT_SYSTEM
            shift = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
#endif
            if (e.button == PointerEventData.InputButton.Left && shift)
            {
                if (_ctx.Inventory.QuickMove(_container, _index, _ctx.OpenBackpack)) HUDAudio.Play(HUDAudio.UIClick);
            }
            else if (e.button == PointerEventData.InputButton.Right) _ctx.Inventory.TryEquip(_container, _index);
            else if (e.button == PointerEventData.InputButton.Left) Clicked?.Invoke(this);
        }

        void OnDisable() => _ctx?.ClearHover(this);
    }
}
