using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameHUD;

public class ItemSlotUI : MonoBehaviour, IPointerEnterHandler, IEventSystemHandler, IPointerExitHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
{
	private InventoryUIContext _ctx;

	private ItemContainer _container;

	private int _index;

	private RectTransform _rt;

	private Image _glow;

	private Image _bg;

	private Image _frame;

	private Image _icon;

	private Image _barBg;

	private Image _bar;

	private Text _count;

	private Text _key;

	private Sprite _emptyHint;

	private ItemDefinition _shownItem;

	private int _shownCountKey = int.MinValue;

	private float _scale = 1f;

	public Action<ItemSlotUI> Clicked;

	public ItemContainer Container => _container;

	public int Index => _index;

	public ItemStack Stack => _container[_index];

	public bool Selected { get; set; }

	public bool GrowWhenSelected { get; set; }

	public static ItemSlotUI Create(Transform parent, string name, float size, InventoryUIContext ctx, ItemContainer container, int index, string keyLabel = null, Sprite emptyHint = null)
	{
		RectTransform rectTransform = HUDTheme.Rect(name, parent);
		rectTransform.sizeDelta = new Vector2(size, size);
		ItemSlotUI itemSlotUI = rectTransform.gameObject.AddComponent<ItemSlotUI>();
		itemSlotUI._rt = rectTransform;
		itemSlotUI._ctx = ctx;
		itemSlotUI._container = container;
		itemSlotUI._index = index;
		itemSlotUI._emptyHint = emptyHint;
		itemSlotUI._glow = HUDTheme.Img("Glow", rectTransform, HUDTheme.Glow, Color.clear);
		itemSlotUI._glow.type = Image.Type.Simple;
		itemSlotUI._glow.rectTransform.Fill((0f - size) * 0.35f);
		itemSlotUI._bg = HUDTheme.Img("Background", rectTransform, HUDTheme.Panel, HUDTheme.SlotBg, raycast: true);
		itemSlotUI._bg.rectTransform.Fill();
		itemSlotUI._icon = HUDTheme.Img("Icon", rectTransform, null, Color.white);
		itemSlotUI._icon.rectTransform.Fill(size * 0.13f);
		itemSlotUI._icon.preserveAspect = true;
		itemSlotUI._barBg = HUDTheme.Img("BarBg", rectTransform, null, new Color(0f, 0f, 0f, 0.6f));
		itemSlotUI._barBg.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 5f), new Vector2(size - 14f, 3f));
		itemSlotUI._bar = HUDTheme.Img("Bar", itemSlotUI._barBg.rectTransform, null, HUDTheme.Accent);
		itemSlotUI._bar.rectTransform.anchorMin = Vector2.zero;
		itemSlotUI._bar.rectTransform.anchorMax = new Vector2(1f, 1f);
		itemSlotUI._bar.rectTransform.pivot = new Vector2(0f, 0.5f);
		RectTransform rectTransform2 = itemSlotUI._bar.rectTransform;
		Vector2 offsetMin = (itemSlotUI._bar.rectTransform.offsetMax = Vector2.zero);
		rectTransform2.offsetMin = offsetMin;
		itemSlotUI._frame = HUDTheme.Img("Frame", rectTransform, HUDTheme.Frame, Color.white);
		itemSlotUI._frame.rectTransform.Fill();
		itemSlotUI._count = HUDTheme.Label("Count", rectTransform, "", Mathf.RoundToInt(size * 0.25f), HUDTheme.TextMain, TextAnchor.LowerRight, FontStyle.Bold);
		itemSlotUI._count.rectTransform.Fill(5f);
		HUDTheme.AddShadow(itemSlotUI._count);
		if (!string.IsNullOrEmpty(keyLabel))
		{
			itemSlotUI._key = HUDTheme.Label("Key", rectTransform, keyLabel, Mathf.RoundToInt(size * 0.2f), HUDTheme.TextDim, TextAnchor.UpperLeft, FontStyle.Bold);
			itemSlotUI._key.rectTransform.Fill(5f);
		}
		itemSlotUI.Refresh(0f);
		return itemSlotUI;
	}

	public void Refresh(float dt)
	{
		ItemStack itemStack = _container[_index];
		ItemDefinition itemDefinition = itemStack?.Item;
		if (itemDefinition != _shownItem)
		{
			_shownItem = itemDefinition;
			_icon.sprite = ((itemDefinition != null) ? itemDefinition.Icon : _emptyHint);
			_shownCountKey = int.MinValue;
		}
		_icon.enabled = _icon.sprite != null;
		bool flag = _ctx.Open && _ctx.Hovered == this;
		bool flag2 = _ctx.DragSource == this && itemStack != null && _ctx.DragAmount >= itemStack.Count;
		_icon.color = new Color(1f, 1f, 1f, (itemDefinition == null) ? 0.13f : (flag2 ? 0.3f : 1f));
		float num = -1f;
		Color color = HUDTheme.Accent;
		int num2;
		if (itemStack == null)
		{
			num2 = -1;
		}
		else if (itemStack.Contents != null)
		{
			int usedSlots = itemStack.Contents.UsedSlots;
			num2 = 1000000 + usedSlots;
			num = (float)usedSlots / (float)Mathf.Max(1, itemStack.Contents.Size);
			color = ((num >= 1f) ? HUDTheme.Hot : HUDTheme.Warn);
		}
		else if (itemDefinition is WeaponDefinition { UsesMagazine: not false } weaponDefinition)
		{
			num2 = 2000000 + itemStack.Magazine;
			num = (float)itemStack.Magazine / (float)Mathf.Max(1, weaponDefinition.magazineSize);
			color = ((itemStack.Magazine == 0) ? HUDTheme.Hot : ((num < 0.3f) ? HUDTheme.Warn : HUDTheme.Accent));
		}
		else
		{
			num2 = itemStack.Count;
		}
		if (num2 != _shownCountKey)
		{
			_shownCountKey = num2;
			if (itemStack == null)
			{
				_count.text = "";
			}
			else if (itemStack.Contents != null)
			{
				_count.text = $"{itemStack.Contents.UsedSlots}/{itemStack.Contents.Size}";
			}
			else if (itemDefinition is WeaponDefinition)
			{
				_count.text = "";
			}
			else
			{
				_count.text = ((itemStack.Count > 1) ? itemStack.Count.ToString() : "");
			}
		}
		Image barBg = _barBg;
		bool flag3 = (_bar.enabled = num >= 0f);
		barBg.enabled = flag3;
		if (num >= 0f)
		{
			_bar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(num), 1f);
			_bar.color = color;
		}
		Color color2 = (Selected ? HUDTheme.Accent : ((itemDefinition != null) ? HUDTheme.RarityColor(itemDefinition.rarity).WithAlpha(0.55f) : new Color(1f, 1f, 1f, 0.12f)));
		if (flag)
		{
			color2 = Color.Lerp(color2, Color.white, 0.5f).WithAlpha(0.95f);
		}
		_frame.color = color2;
		_glow.color = (Selected ? HUDTheme.Accent.WithAlpha(0.28f) : Color.clear);
		_bg.color = (flag ? HUDTheme.SlotBgHover : (Selected ? new Color(0.08f, 0.15f, 0.17f, 0.94f) : HUDTheme.SlotBg));
		float num3 = ((GrowWhenSelected && Selected) ? 1.08f : 1f);
		_scale = ((dt > 0f) ? Mathf.MoveTowards(_scale, num3, dt * 1.2f) : num3);
		_rt.localScale = new Vector3(_scale, _scale, 1f);
	}

	public void OnPointerEnter(PointerEventData e)
	{
		if (_ctx.Open)
		{
			_ctx.SetHovered(this);
		}
	}

	public void OnPointerExit(PointerEventData e)
	{
		_ctx.ClearHover(this);
	}

	public void OnBeginDrag(PointerEventData e)
	{
		if (_ctx.Open && !_ctx.Dragging && e.button != PointerEventData.InputButton.Middle)
		{
			ItemStack stack = Stack;
			if (stack != null)
			{
				int amount = ((e.button == PointerEventData.InputButton.Right && stack.Count > 1) ? ((stack.Count + 1) / 2) : stack.Count);
				_ctx.BeginDrag(this, amount, e.position);
			}
		}
	}

	public void OnDrag(PointerEventData e)
	{
		if (_ctx.DragSource == this)
		{
			_ctx.MoveGhost(e.position);
		}
	}

	public void OnDrop(PointerEventData e)
	{
		if (_ctx.Dragging)
		{
			_ctx.DropOn(this);
		}
	}

	public void OnEndDrag(PointerEventData e)
	{
		if (_ctx.DragSource == this)
		{
			_ctx.EndDrag(this, e.pointerCurrentRaycast.gameObject);
		}
	}

	public void OnPointerClick(PointerEventData e)
	{
		if (!_ctx.Open || e.dragging || _ctx.Dragging || Time.frameCount == _ctx.LastDragEndFrame)
		{
			return;
		}
		bool flag = false;
		flag = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
		if (e.button == PointerEventData.InputButton.Left && flag)
		{
			if (_ctx.Inventory.QuickMove(_container, _index, _ctx.OpenBackpack))
			{
				HUDAudio.Play(HUDAudio.UIClick);
			}
		}
		else if (e.button == PointerEventData.InputButton.Right)
		{
			_ctx.Inventory.TryEquip(_container, _index);
		}
		else if (e.button == PointerEventData.InputButton.Left)
		{
			Clicked?.Invoke(this);
		}
	}

	private void OnDisable()
	{
		_ctx?.ClearHover(this);
	}
}
