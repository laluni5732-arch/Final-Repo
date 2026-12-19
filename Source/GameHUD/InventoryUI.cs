using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameHUD;

public class InventoryUI : MonoBehaviour
{
	private const float Pad = 26f;

	private const float ColumnGap = 40f;

	private const float TitleH = 64f;

	private const float HeaderH = 26f;

	private const float BackpackSlotSize = 74f;

	private const int BackpackColumns = 4;

	private const int BackpackRows = 5;

	private const int MainColumns = 6;

	private const int MainRows = 5;

	private InventoryUIContext _ctx;

	private PlayerInventory _inv;

	private float _slot;

	private float _gap;

	private RectTransform _panel;

	private RectTransform _dim;

	private RectTransform _bpGridContent;

	private CanvasGroup _panelGroup;

	private CanvasGroup _dimGroup;

	private ItemSlotUI[] _mainSlots;

	private ItemSlotUI[] _bpSlots;

	private ItemSlotUI[] _trinketSlots;

	private Text _trinketCount;

	private Text _trinketBonus;

	private string _trinketKey;

	private readonly List<TrinketDefinition> _worn = new List<TrinketDefinition>();

	private readonly List<string> _bonusLines = new List<string>();

	private readonly List<ItemSlotUI> _bpGridSlots = new List<ItemSlotUI>();

	private Text _mainCount;

	private Text _bpTitle;

	private Text _bpCount;

	private Text _bpEmpty;

	private Text[] _bpSlotLabels;

	private ItemContainer _shownBackpack;

	private bool _bpShownOnce;

	private int _selectedBackpack;

	private float _fade;

	public bool IsOpen { get; private set; }

	public RectTransform Dim => _dim;

	public RectTransform Panel => _panel;

	public static InventoryUI Build(RectTransform screen, InventoryUIContext ctx, PlayerInventory inv, float slot, float gap)
	{
		GameObject obj = new GameObject("Inventory UI");
		obj.transform.SetParent(screen, worldPositionStays: false);
		InventoryUI inventoryUI = obj.AddComponent<InventoryUI>();
		inventoryUI._ctx = ctx;
		inventoryUI._inv = inv;
		inventoryUI._slot = slot;
		inventoryUI._gap = gap;
		inventoryUI.BuildWindow(screen);
		ctx.Tooltip = new ItemTooltip(screen);
		ctx.BuildGhost();
		inventoryUI.SetOpen(open: false, instant: true);
		return inventoryUI;
	}

	private float GridW(int cols)
	{
		return (float)cols * _slot + (float)(cols - 1) * _gap;
	}

	private float GridH(int rows)
	{
		return (float)rows * _slot + (float)(rows - 1) * _gap;
	}

	private void BuildWindow(RectTransform screen)
	{
		Image image = HUDTheme.Img("Inventory Dim", screen, null, new Color(0.01f, 0.015f, 0.03f, 0.8f), raycast: true);
		_dim = image.rectTransform.Fill();
		_dimGroup = _dim.gameObject.AddComponent<CanvasGroup>();
		_ctx.DropZone = _dim.gameObject;
		float num = GridW(4);
		float num2 = GridW(6);
		float num3 = 140f;
		float num4 = GridH(Mathf.Max(5, 5));
		float num5 = 26f + num + 40f + num2 + 26f;
		float y = 64f + num3 + 26f + num4 + 26f;
		Image image2 = HUDTheme.Img("Inventory Window", screen, HUDTheme.Panel, HUDTheme.PanelBg, raycast: true);
		_panel = image2.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(num5, y));
		_panelGroup = _panel.gameObject.AddComponent<CanvasGroup>();
		HUDTheme.Img("Frame", _panel, HUDTheme.Frame, HUDTheme.Accent.WithAlpha(0.35f)).rectTransform.Fill();
		HUDTheme.Img("Top Accent", _panel, null, HUDTheme.Accent).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -1f), new Vector2(140f, 3f));
		HUDTheme.Label("Title", _panel, "INVENTORY", 28, HUDTheme.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -8f), new Vector2(300f, 46f));
		HUDTheme.Label("Close", _panel, "<color=#" + HUDTheme.Hex(HUDTheme.Accent) + ">TAB</color>  CLOSE", 14, HUDTheme.TextDim, TextAnchor.MiddleRight, FontStyle.Bold).rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-26f, -8f), new Vector2(200f, 46f));
		HUDTheme.Img("Divider", _panel, null, new Color(1f, 1f, 1f, 0.08f)).rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(num5 - 52f, 1f));
		float num6 = 26f;
		float num7 = 26f + num + 40f;
		float num8 = -64f;
		Header(_panel, "BACKPACKS", num6, num8, num, out var _);
		_bpSlots = new ItemSlotUI[_inv.Backpacks.Size];
		_bpSlotLabels = new Text[_inv.Backpacks.Size];
		Sprite emptyHint = ItemIcons.Get(ItemIconShape.Backpack, new Color(0.7f, 0.75f, 0.8f));
		for (int i = 0; i < _bpSlots.Length; i++)
		{
			ItemSlotUI itemSlotUI = ItemSlotUI.Create(_panel, "Backpack Slot " + (i + 1), 74f, _ctx, _inv.Backpacks, i, null, emptyHint);
			((RectTransform)itemSlotUI.transform).Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num6 + (float)i * 86f, num8 - 26f - 2f), new Vector2(74f, 74f));
			int index = i;
			itemSlotUI.Clicked = delegate
			{
				SelectBackpack(index);
			};
			_bpSlots[i] = itemSlotUI;
			Text text = HUDTheme.Label("Label", _panel, "PACK " + (i + 1), 11, HUDTheme.TextDim, TextAnchor.MiddleCenter, FontStyle.Bold);
			text.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(num6 + (float)i * 86f + 37f, num8 - 26f - 74f - 6f), new Vector2(84f, 16f));
			_bpSlotLabels[i] = text;
		}
		Header(_panel, "TRINKETS", num7, num8, num2, out _trinketCount);
		int num9 = ((_inv.Trinkets != null) ? _inv.Trinkets.Size : 0);
		_trinketSlots = new ItemSlotUI[num9];
		Sprite emptyHint2 = ItemIcons.Get(ItemIconShape.TeddyBear, new Color(0.7f, 0.75f, 0.8f));
		float num10 = 84f;
		for (int num11 = 0; num11 < num9; num11++)
		{
			ItemSlotUI itemSlotUI2 = ItemSlotUI.Create(_panel, "Trinket Slot " + (num11 + 1), 74f, _ctx, _inv.Trinkets, num11, null, emptyHint2);
			((RectTransform)itemSlotUI2.transform).Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num7 + (float)num11 * num10, num8 - 26f - 2f), new Vector2(74f, 74f));
			_trinketSlots[num11] = itemSlotUI2;
		}
		float num12 = num7 + (float)num9 * num10 + 6f;
		_trinketBonus = HUDTheme.Label("Trinket Bonuses", _panel, "", 13, new Color(0.78f, 0.83f, 0.88f), TextAnchor.UpperLeft);
		_trinketBonus.lineSpacing = 1.15f;
		_trinketBonus.horizontalOverflow = HorizontalWrapMode.Wrap;
		_trinketBonus.verticalOverflow = VerticalWrapMode.Truncate;
		_trinketBonus.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num12, num8 - 26f - 2f), new Vector2(Mathf.Max(80f, num7 + num2 - num12), 92f));
		num8 -= num3;
		Header(_panel, "", num6, num8, num, out _bpCount);
		_bpTitle = HUDTheme.Label("Backpack Title", _panel, "", 15, HUDTheme.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold);
		_bpTitle.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num6, num8), new Vector2(num - 60f, 26f));
		_bpGridContent = Grid(_panel, "Backpack Storage", num6, num8 - 26f, 4, 5);
		_bpEmpty = HUDTheme.Label("Empty", _panel, "No backpack equipped.\n\nDrag a backpack into a\nPACK slot above to open\nits separate storage.", 14, HUDTheme.TextDim, TextAnchor.MiddleCenter);
		_bpEmpty.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num6, num8 - 26f), new Vector2(num, GridH(5)));
		Header(_panel, "MAIN INVENTORY", num7, num8, num2, out _mainCount);
		RectTransform parent = Grid(_panel, "Main Inventory", num7, num8 - 26f, 6, 5);
		_mainSlots = new ItemSlotUI[_inv.Main.Size];
		for (int num13 = 0; num13 < _mainSlots.Length; num13++)
		{
			_mainSlots[num13] = ItemSlotUI.Create(parent, "Slot " + (num13 + 1), _slot, _ctx, _inv.Main, num13);
		}
	}

	private void Header(RectTransform parent, string text, float x, float y, float width, out Text count)
	{
		HUDTheme.Label("Header " + text, parent, text, 14, HUDTheme.TextDim, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(width, 26f));
		count = HUDTheme.Label("Count", parent, "", 14, HUDTheme.TextMain, TextAnchor.MiddleRight, FontStyle.Bold);
		count.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(width, 26f));
	}

	private RectTransform Grid(RectTransform parent, string name, float x, float y, int cols, int rows)
	{
		RectTransform rectTransform = HUDTheme.Img(name, parent, null, new Color(0f, 0f, 0f, 0f), raycast: true).rectTransform;
		rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(GridW(cols) + 8f, GridH(rows) + 8f));
		rectTransform.anchoredPosition -= new Vector2(4f, -4f);
		rectTransform.gameObject.AddComponent<RectMask2D>();
		RectTransform rectTransform2 = HUDTheme.Rect("Content", rectTransform);
		Vector2 anchorMin = (rectTransform2.anchorMax = new Vector2(0f, 1f));
		rectTransform2.anchorMin = anchorMin;
		rectTransform2.pivot = new Vector2(0f, 1f);
		rectTransform2.anchoredPosition = Vector2.zero;
		rectTransform2.sizeDelta = new Vector2(GridW(cols) + 8f, 0f);
		GridLayoutGroup gridLayoutGroup = rectTransform2.gameObject.AddComponent<GridLayoutGroup>();
		gridLayoutGroup.padding = new RectOffset(4, 4, 4, 4);
		gridLayoutGroup.cellSize = new Vector2(_slot, _slot);
		gridLayoutGroup.spacing = new Vector2(_gap, _gap);
		gridLayoutGroup.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
		gridLayoutGroup.constraintCount = cols;
		rectTransform2.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
		ScrollRect scrollRect = rectTransform.gameObject.AddComponent<ScrollRect>();
		scrollRect.content = rectTransform2;
		scrollRect.viewport = rectTransform;
		scrollRect.horizontal = false;
		scrollRect.vertical = true;
		scrollRect.movementType = ScrollRect.MovementType.Clamped;
		scrollRect.scrollSensitivity = 24f;
		scrollRect.inertia = false;
		return rectTransform2;
	}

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
			_dim.gameObject.SetActive(value: true);
			_panel.gameObject.SetActive(value: true);
			if (_inv.Backpacks[_selectedBackpack] == null)
			{
				AutoSelectBackpack();
			}
		}
		if (instant)
		{
			_fade = (open ? 1f : 0f);
		}
		ApplyFade();
	}

	private void ApplyFade()
	{
		_dimGroup.alpha = _fade;
		_panelGroup.alpha = _fade;
		_panel.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, _fade);
		bool flag = _fade > 0.001f || IsOpen;
		CanvasGroup dimGroup = _dimGroup;
		bool blocksRaycasts = (_panelGroup.blocksRaycasts = IsOpen);
		dimGroup.blocksRaycasts = blocksRaycasts;
		if (_dim.gameObject.activeSelf != flag)
		{
			_dim.gameObject.SetActive(flag);
		}
		if (_panel.gameObject.activeSelf != flag)
		{
			_panel.gameObject.SetActive(flag);
		}
	}

	private void SelectBackpack(int index)
	{
		if (index != _selectedBackpack)
		{
			_selectedBackpack = index;
			HUDAudio.Play(HUDAudio.UIClick, 0.7f);
		}
	}

	private void AutoSelectBackpack()
	{
		for (int i = 0; i < _inv.Backpacks.Size; i++)
		{
			if (_inv.Backpacks[i] != null)
			{
				_selectedBackpack = i;
				break;
			}
		}
	}

	private void Update()
	{
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		_fade = Mathf.MoveTowards(_fade, IsOpen ? 1f : 0f, unscaledDeltaTime * 9f);
		ApplyFade();
		if (!_panel.gameObject.activeSelf)
		{
			return;
		}
		if (_inv.Backpacks[_selectedBackpack] == null && !_ctx.Dragging)
		{
			AutoSelectBackpack();
		}
		ItemStack itemStack = _inv.Backpacks[_selectedBackpack];
		ItemContainer itemContainer = itemStack?.Contents;
		if (itemContainer != _shownBackpack || !_bpShownOnce)
		{
			RebuildBackpackGrid(itemContainer);
		}
		_ctx.OpenBackpack = itemContainer;
		for (int i = 0; i < _bpSlots.Length; i++)
		{
			_bpSlots[i].Selected = i == _selectedBackpack && _inv.Backpacks[i] != null;
			_bpSlots[i].Refresh(unscaledDeltaTime);
			_bpSlotLabels[i].color = (_bpSlots[i].Selected ? HUDTheme.Accent : HUDTheme.TextDim);
		}
		ItemSlotUI[] mainSlots = _mainSlots;
		for (int j = 0; j < mainSlots.Length; j++)
		{
			mainSlots[j].Refresh(unscaledDeltaTime);
		}
		if (_trinketSlots != null)
		{
			mainSlots = _trinketSlots;
			for (int j = 0; j < mainSlots.Length; j++)
			{
				mainSlots[j].Refresh(unscaledDeltaTime);
			}
		}
		RefreshTrinketBonuses();
		foreach (ItemSlotUI bpGridSlot in _bpGridSlots)
		{
			bpGridSlot.Refresh(unscaledDeltaTime);
		}
		_mainCount.text = $"{_inv.Main.UsedSlots} / {_inv.Main.Size}";
		if (itemContainer != null)
		{
			_bpTitle.text = itemStack.Item.DisplayName.ToUpperInvariant();
			_bpTitle.color = HUDTheme.RarityColor(itemStack.Item.rarity);
			_bpCount.text = $"{itemContainer.UsedSlots} / {itemContainer.Size}";
		}
		UpdateTooltipAndHotkeys();
	}

	private void RefreshTrinketBonuses()
	{
		if (_trinketBonus == null || _inv.Trinkets == null)
		{
			return;
		}
		TrinketDefinition.Equipped(_worn);
		string text = _inv.Trinkets.UsedSlots.ToString();
		foreach (TrinketDefinition item in _worn)
		{
			text = text + "|" + item.name;
		}
		if (text == _trinketKey)
		{
			return;
		}
		_trinketKey = text;
		_trinketCount.text = $"{_inv.Trinkets.UsedSlots} / {_inv.Trinkets.Size}";
		if (_worn.Count == 0)
		{
			_trinketBonus.text = "<color=#8a94a0>No trinkets worn.\nBuy them at 24/7 stores.</color>";
			return;
		}
		_bonusLines.Clear();
		foreach (TrinketDefinition item2 in _worn)
		{
			item2.Describe(_bonusLines);
		}
		string value = HUDTheme.Hex(HUDTheme.Accent);
		StringBuilder stringBuilder = new StringBuilder();
		foreach (string bonusLine in _bonusLines)
		{
			stringBuilder.Append("<color=#").Append(value).Append(">▸</color> ")
				.Append(bonusLine)
				.Append('\n');
		}
		_trinketBonus.text = stringBuilder.ToString().TrimEnd('\n');
	}

	private void RebuildBackpackGrid(ItemContainer contents)
	{
		_bpShownOnce = true;
		_shownBackpack = contents;
		foreach (ItemSlotUI bpGridSlot in _bpGridSlots)
		{
			_ctx.ClearHover(bpGridSlot);
			if (_ctx.DragSource == bpGridSlot)
			{
				_ctx.CancelDrag();
			}
			Object.Destroy(bpGridSlot.gameObject);
		}
		_bpGridSlots.Clear();
		_bpEmpty.gameObject.SetActive(contents == null);
		if (contents == null)
		{
			_bpTitle.text = "NO BACKPACK";
			_bpTitle.color = HUDTheme.TextDim;
			_bpCount.text = "";
		}
		else
		{
			for (int i = 0; i < contents.Size; i++)
			{
				_bpGridSlots.Add(ItemSlotUI.Create(_bpGridContent, "Slot " + (i + 1), _slot, _ctx, contents, i));
			}
		}
	}

	private void UpdateTooltipAndHotkeys()
	{
		ItemSlotUI hovered = _ctx.Hovered;
		Vector2 screenPos = Vector2.zero;
		if (Mouse.current != null)
		{
			screenPos = Mouse.current.position.ReadValue();
		}
		if (IsOpen && hovered != null && !_ctx.Dragging && hovered.Stack != null)
		{
			_ctx.Tooltip.Show(hovered.Stack, screenPos);
		}
		else
		{
			_ctx.Tooltip.Hide();
		}
		Keyboard current = Keyboard.current;
		if (!IsOpen || hovered == null || current == null || _ctx.Dragging || hovered.Stack == null)
		{
			return;
		}
		for (int i = 0; i < _inv.Hotbar.Size; i++)
		{
			Key key = ((i == 9) ? Key.Digit0 : ((Key)(41 + i)));
			if (!current[key].wasPressedThisFrame)
			{
				continue;
			}
			if (hovered.Container != _inv.Hotbar || hovered.Index != i)
			{
				switch (ItemContainer.Transfer(hovered.Container, hovered.Index, _inv.Hotbar, i, hovered.Stack.Count))
				{
				case ItemContainer.TransferResult.Rejected:
					HUDAudio.Play(HUDAudio.Deny);
					HUDMessages.Show(hovered.Container.RejectMessage, HUDTheme.Hot);
					break;
				default:
					HUDAudio.Play(HUDAudio.UIClick);
					break;
				case ItemContainer.TransferResult.Nothing:
					break;
				}
			}
			break;
		}
	}
}
