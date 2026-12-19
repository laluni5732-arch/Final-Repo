using UnityEngine;
using UnityEngine.UI;

namespace GameHUD;

public sealed class InventoryUIContext
{
	public readonly PlayerInventory Inventory;

	public readonly RectTransform Screen;

	public bool Open;

	public GameObject DropZone;

	public ItemContainer OpenBackpack;

	public ItemTooltip Tooltip;

	private RectTransform _ghost;

	private Image _ghostIcon;

	private Text _ghostCount;

	public ItemSlotUI Hovered { get; private set; }

	public ItemSlotUI DragSource { get; private set; }

	public int DragAmount { get; private set; }

	public bool Dragging => DragSource != null;

	public int LastDragEndFrame { get; private set; } = -1;

	public InventoryUIContext(PlayerInventory inventory, RectTransform screen)
	{
		Inventory = inventory;
		Screen = screen;
	}

	public void SetHovered(ItemSlotUI slot)
	{
		Hovered = slot;
	}

	public void ClearHover(ItemSlotUI slot)
	{
		if (Hovered == slot)
		{
			Hovered = null;
		}
	}

	public void BuildGhost()
	{
		_ghost = HUDTheme.Rect("Drag Ghost", Screen).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f));
		CanvasGroup canvasGroup = _ghost.gameObject.AddComponent<CanvasGroup>();
		canvasGroup.blocksRaycasts = false;
		canvasGroup.interactable = false;
		_ghostIcon = HUDTheme.Img("Icon", _ghost, null, Color.white);
		_ghostIcon.rectTransform.Fill();
		_ghostIcon.preserveAspect = true;
		_ghostCount = HUDTheme.Label("Count", _ghost, "", 16, HUDTheme.TextMain, TextAnchor.LowerRight, FontStyle.Bold);
		_ghostCount.rectTransform.Fill(2f);
		HUDTheme.AddShadow(_ghostCount);
		_ghost.gameObject.SetActive(value: false);
	}

	public void BeginDrag(ItemSlotUI source, int amount, Vector2 screenPos)
	{
		ItemStack stack = source.Stack;
		if (stack != null)
		{
			DragSource = source;
			DragAmount = amount;
			Tooltip?.Hide();
			if (_ghost != null)
			{
				_ghost.gameObject.SetActive(value: true);
				_ghost.SetAsLastSibling();
				_ghostIcon.sprite = stack.Item.Icon;
				_ghostCount.text = ((amount > 1) ? amount.ToString() : "");
				MoveGhost(screenPos);
			}
			HUDAudio.Play(HUDAudio.UIClick, 0.6f, 1.2f);
		}
	}

	public void MoveGhost(Vector2 screenPos)
	{
		if (!(_ghost == null) && HUDTheme.ScreenToLocal(Screen, screenPos, out var local))
		{
			_ghost.anchoredPosition = local;
		}
	}

	public void DropOn(ItemSlotUI target)
	{
		ItemSlotUI dragSource = DragSource;
		int dragAmount = DragAmount;
		EndDragInternal();
		if (!(dragSource == null) && !(target == null) && !(target == dragSource))
		{
			switch (ItemContainer.Transfer(dragSource.Container, dragSource.Index, target.Container, target.Index, dragAmount))
			{
			case ItemContainer.TransferResult.Rejected:
			{
				string message = ((!target.Container.Accepts(dragSource.Stack)) ? target.Container.RejectMessage : dragSource.Container.RejectMessage);
				HUDAudio.Play(HUDAudio.Deny);
				HUDMessages.Show(message, HUDTheme.Hot);
				break;
			}
			default:
				HUDAudio.Play(HUDAudio.UIClick, 0.8f);
				break;
			case ItemContainer.TransferResult.Nothing:
				break;
			}
		}
	}

	public void EndDrag(ItemSlotUI source, GameObject over)
	{
		if (!(DragSource != source))
		{
			int dragAmount = DragAmount;
			EndDragInternal();
			if (over == null || over == DropZone)
			{
				Inventory.Drop(source.Container, source.Index, dragAmount);
			}
		}
	}

	public void CancelDrag()
	{
		EndDragInternal();
	}

	private void EndDragInternal()
	{
		DragSource = null;
		DragAmount = 0;
		LastDragEndFrame = Time.frameCount;
		if (_ghost != null)
		{
			_ghost.gameObject.SetActive(value: false);
		}
	}
}
