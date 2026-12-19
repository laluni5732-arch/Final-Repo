using UnityEngine;
using UnityEngine.UI;

namespace GameHUD
{
    /// <summary>
    /// Shared state for every interactive slot (hotbar + inventory + backpacks): whether the inventory is open,
    /// which slot is hovered, and the item currently being dragged (with its ghost icon under the cursor).
    /// </summary>
    public sealed class InventoryUIContext
    {
        public readonly PlayerInventory Inventory;
        public readonly RectTransform Screen;

        public bool Open;
        public ItemSlotUI Hovered { get; private set; }
        public ItemSlotUI DragSource { get; private set; }
        public int DragAmount { get; private set; }
        public bool Dragging => DragSource != null;
        public int LastDragEndFrame { get; private set; } = -1;

        /// <summary>Raycast target that means "outside the inventory": dropping here throws the item on the ground.</summary>
        public GameObject DropZone;
        /// <summary>Contents of the backpack currently shown in the inventory (for shift-click).</summary>
        public ItemContainer OpenBackpack;
        public ItemTooltip Tooltip;

        RectTransform _ghost;
        Image _ghostIcon;
        Text _ghostCount;

        public InventoryUIContext(PlayerInventory inventory, RectTransform screen)
        {
            Inventory = inventory;
            Screen = screen;
        }

        public void SetHovered(ItemSlotUI slot) => Hovered = slot;

        public void ClearHover(ItemSlotUI slot)
        {
            if (Hovered == slot) Hovered = null;
        }

        /// <summary>Creates the drag ghost (call after the rest of the UI so it draws on top).</summary>
        public void BuildGhost()
        {
            _ghost = HUDTheme.Rect("Drag Ghost", Screen).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64, 64));
            var cg = _ghost.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;
            _ghostIcon = HUDTheme.Img("Icon", _ghost, null, Color.white);
            _ghostIcon.rectTransform.Fill();
            _ghostIcon.preserveAspect = true;
            _ghostCount = HUDTheme.Label("Count", _ghost, "", 16, HUDTheme.TextMain, TextAnchor.LowerRight, FontStyle.Bold);
            _ghostCount.rectTransform.Fill(2f);
            HUDTheme.AddShadow(_ghostCount);
            _ghost.gameObject.SetActive(false);
        }

        public void BeginDrag(ItemSlotUI source, int amount, Vector2 screenPos)
        {
            var s = source.Stack;
            if (s == null) return;
            DragSource = source;
            DragAmount = amount;
            Tooltip?.Hide();
            if (_ghost != null)
            {
                _ghost.gameObject.SetActive(true);
                _ghost.SetAsLastSibling();
                _ghostIcon.sprite = s.Item.Icon;
                _ghostCount.text = amount > 1 ? amount.ToString() : "";
                MoveGhost(screenPos);
            }
            HUDAudio.Play(HUDAudio.UIClick, 0.6f, 1.2f);
        }

        public void MoveGhost(Vector2 screenPos)
        {
            if (_ghost == null) return;
            if (HUDTheme.ScreenToLocal(Screen, screenPos, out var local))
                _ghost.anchoredPosition = local;
        }

        /// <summary>Dropped onto a slot.</summary>
        public void DropOn(ItemSlotUI target)
        {
            var src = DragSource;
            int amount = DragAmount;
            EndDragInternal();
            if (src == null || target == null || target == src) return;
            var result = ItemContainer.Transfer(src.Container, src.Index, target.Container, target.Index, amount);
            switch (result)
            {
                case ItemContainer.TransferResult.Rejected:
                    var reject = !target.Container.Accepts(src.Stack) ? target.Container.RejectMessage : src.Container.RejectMessage;
                    HUDAudio.Play(HUDAudio.Deny);
                    HUDMessages.Show(reject, HUDTheme.Hot);
                    break;
                case ItemContainer.TransferResult.Nothing:
                    break;
                default:
                    HUDAudio.Play(HUDAudio.UIClick, 0.8f);
                    break;
            }
        }

        /// <summary>Drag ended without landing on a slot.</summary>
        public void EndDrag(ItemSlotUI source, GameObject over)
        {
            if (DragSource != source) return;
            int amount = DragAmount;
            EndDragInternal();
            if (over == null || over == DropZone) Inventory.Drop(source.Container, source.Index, amount);
        }

        public void CancelDrag() => EndDragInternal();

        void EndDragInternal()
        {
            DragSource = null;
            DragAmount = 0;
            LastDragEndFrame = Time.frameCount;
            if (_ghost != null) _ghost.gameObject.SetActive(false);
        }
    }
}
