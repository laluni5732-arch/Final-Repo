using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Districts;

public class StorageWindow : OverlayWindow
{
	private static (ItemContainer storage, string title, string subtitle, Color accent) _next;

	private ItemContainer _storage;

	private PlayerInventory _inv;

	private InventoryUIContext _ctx;

	private readonly List<ItemSlotUI> _slots = new List<ItemSlotUI>();

	private Text _count;

	private const float Slot = 66f;

	private const float Gap = 8f;

	protected override bool InteractCloses => true;

	public static StorageWindow Show(ItemContainer storage, string title, string subtitle, Color accent)
	{
		PlayerInventory local = PlayerInventory.Local;
		if (storage == null || local == null)
		{
			return null;
		}
		_next = (storage: storage, title: title, subtitle: subtitle, accent: accent);
		return OverlayWindow.Open<StorageWindow>();
	}

	protected override void Build(RectTransform screen)
	{
		(ItemContainer storage, string title, string subtitle, Color accent) next = _next;
		ItemContainer item = next.storage;
		string item2 = next.title;
		string item3 = next.subtitle;
		Color item4 = next.accent;
		_next = default((ItemContainer, string, string, Color));
		_storage = item;
		_inv = PlayerInventory.Local;
		_ctx = new InventoryUIContext(_inv, screen)
		{
			Open = true,
			OpenBackpack = item
		};
		DeviceUI.Img(screen, new Color(0.005f, 0.01f, 0.02f, 0.82f), null, "Dim", raycast: true).rectTransform.FillParent();
		_ctx.DropZone = new GameObject("No Drop Zone");
		_ctx.DropZone.transform.SetParent(base.transform, worldPositionStays: false);
		int num = 8;
		int num2 = Mathf.CeilToInt((float)_storage.Size / (float)num);
		float num3 = (float)num * 66f + (float)(num - 1) * 8f + 60f;
		float a = (float)num2 * 66f + (float)(num2 - 1) * 8f + 150f;
		int num4 = 10;
		float num5 = (float)num4 * 66f + (float)(num4 - 1) * 8f + 60f;
		int num6 = Mathf.CeilToInt((float)_inv.Main.Size / (float)num4);
		float b = (float)(num6 + 1) * 66f + (float)num6 * 8f + 200f;
		float num7 = num3 + num5 + 40f;
		RectTransform parent = Panel(screen, "Storage", new Vector2((0f - num7) * 0.5f + num3 * 0.5f, 0f), new Vector2(num3, Mathf.Max(a, b)), item4);
		Text text = DeviceUI.Text(parent, item2.ToUpperInvariant(), DeviceFonts.Heavy, 26, Color.white, TextAnchor.UpperLeft);
		text.rectTransform.FillParent(30f, 24f, 30f);
		DeviceUI.AddGlow(text, item4, 0.4f);
		DeviceUI.Text(parent, DeviceUI.Track(item3.ToUpperInvariant()), DeviceFonts.Display, 10, item4, TextAnchor.UpperLeft).rectTransform.FillParent(32f, 62f, 30f);
		_count = DeviceUI.Text(parent, "", DeviceFonts.BodyBold, 18, HUDTheme.TextDim, TextAnchor.UpperRight);
		_count.rectTransform.FillParent(30f, 28f, 30f);
		RectTransform parent2 = DeviceUI.Rect(parent, "Grid").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -100f), new Vector2(num3 - 60f, (float)num2 * 74f));
		for (int i = 0; i < _storage.Size; i++)
		{
			ItemSlotUI itemSlotUI = ItemSlotUI.Create(parent2, "Slot " + i, 66f, _ctx, _storage, i);
			((RectTransform)itemSlotUI.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2((float)(i % num) * 74f, (float)(-(i / num)) * 74f), new Vector2(66f, 66f));
			itemSlotUI.Clicked = OnClick;
			_slots.Add(itemSlotUI);
		}
		RectTransform parent3 = Panel(screen, "Inventory", new Vector2(num7 * 0.5f - num5 * 0.5f, 0f), new Vector2(num5, Mathf.Max(a, b)), HUDTheme.Accent);
		DeviceUI.Text(parent3, "YOUR GEAR", DeviceFonts.Heavy, 26, Color.white, TextAnchor.UpperLeft).rectTransform.FillParent(30f, 24f, 30f);
		DeviceUI.Text(parent3, DeviceUI.Track("HOTBAR  //  INVENTORY"), DeviceFonts.Display, 10, HUDTheme.Accent, TextAnchor.UpperLeft).rectTransform.FillParent(32f, 62f, 30f);
		RectTransform parent4 = DeviceUI.Rect(parent3, "Hotbar").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -100f), new Vector2(num5 - 60f, 66f));
		for (int j = 0; j < _inv.Hotbar.Size; j++)
		{
			ItemSlotUI itemSlotUI2 = ItemSlotUI.Create(parent4, "Hotbar " + j, 66f, _ctx, _inv.Hotbar, j, (j + 1).ToString());
			((RectTransform)itemSlotUI2.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2((float)j * 74f, 0f), new Vector2(66f, 66f));
			itemSlotUI2.Clicked = OnClick;
			_slots.Add(itemSlotUI2);
		}
		RectTransform parent5 = DeviceUI.Rect(parent3, "Main").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -192f), new Vector2(num5 - 60f, (float)num6 * 74f));
		for (int k = 0; k < _inv.Main.Size; k++)
		{
			ItemSlotUI itemSlotUI3 = ItemSlotUI.Create(parent5, "Main " + k, 66f, _ctx, _inv.Main, k);
			((RectTransform)itemSlotUI3.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2((float)(k % num4) * 74f, (float)(-(k / num4)) * 74f), new Vector2(66f, 66f));
			itemSlotUI3.Clicked = OnClick;
			_slots.Add(itemSlotUI3);
		}
		string text2 = HUDTheme.Hex(item4);
		DeviceUI.Text(screen, "<color=#" + text2 + ">CLICK</color>  move across     <color=#" + text2 + ">DRAG</color>  place / split (right-drag = half)     <color=#" + text2 + ">" + Keybinds.Name(GameAction.Interact) + "</color> / <color=#" + text2 + ">ESC</color>  close", DeviceFonts.Body, 18, HUDTheme.TextDim, TextAnchor.MiddleCenter).rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1400f, 30f));
		_ctx.BuildGhost();
	}

	private RectTransform Panel(RectTransform screen, string name, Vector2 pos, Vector2 size, Color accent)
	{
		RectTransform rectTransform = HUDTheme.Img(name, screen, HUDTheme.Panel, HUDTheme.PanelBg.WithAlpha(0.96f), raycast: true).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
		HUDTheme.Img("Frame", rectTransform, HUDTheme.Frame, accent.WithAlpha(0.5f)).rectTransform.Fill();
		HUDTheme.Img("Accent", rectTransform, null, accent).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -1f), new Vector2(160f, 3f));
		return rectTransform;
	}

	private void OnClick(ItemSlotUI slot)
	{
		ItemStack stack = slot.Stack;
		if (stack != null)
		{
			bool flag = slot.Container == _storage;
			slot.Container.Set(slot.Index, null);
			if (!((!flag) ? _storage.TryAdd(stack) : (_inv.Main.TryAdd(stack) || _inv.Hotbar.TryAdd(stack))))
			{
				slot.Container.Set(slot.Index, stack);
				HUDAudio.Play(HUDAudio.Deny);
				HUDMessages.Show(flag ? "No room in your inventory." : "This storage is full.", HUDTheme.Hot);
			}
			else
			{
				HUDAudio.Play(HUDAudio.UIClick, 0.8f);
			}
		}
	}

	protected override void Update()
	{
		base.Update();
		if (base.Closing)
		{
			return;
		}
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		foreach (ItemSlotUI slot in _slots)
		{
			slot.Refresh(unscaledDeltaTime);
		}
		if (_count != null)
		{
			_count.text = _storage.UsedSlots + " / " + _storage.Size;
		}
		if (_inv == null || CityPlayerController.Active == null)
		{
			Close();
		}
	}

	protected override void OnClosing()
	{
		_ctx?.CancelDrag();
	}
}
