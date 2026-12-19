using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Districts
{
    /// <summary>
    /// A storage box opened (apartment gun locker / chest, house or hotel stash): its slots on the left, your
    /// hotbar and inventory on the right. Drag items between them, or click one to send it across
    /// (shift-click / right-click work as in the inventory).
    /// </summary>
    public class StorageWindow : OverlayWindow
    {
        public static StorageWindow Show(ItemContainer storage, string title, string subtitle, Color accent)
        {
            var inv = PlayerInventory.Local;
            if (storage == null || inv == null) return null;
            _next = (storage, title, subtitle, accent);
            return Open<StorageWindow>();
        }

        static (ItemContainer storage, string title, string subtitle, Color accent) _next;

        protected override bool InteractCloses => true;

        ItemContainer _storage;
        PlayerInventory _inv;
        InventoryUIContext _ctx;
        readonly List<ItemSlotUI> _slots = new List<ItemSlotUI>();
        Text _count;

        const float Slot = 66f, Gap = 8f;

        protected override void Build(RectTransform screen)
        {
            var (storage, title, subtitle, accent) = _next;
            _next = default;
            _storage = storage;
            _inv = PlayerInventory.Local;
            _ctx = new InventoryUIContext(_inv, screen) { Open = true, OpenBackpack = storage };

            // Full-screen catcher: a drag released anywhere off a slot lands here (never drops the item on the floor).
            var dim = DeviceUI.Img(screen, new Color(0.005f, 0.01f, 0.02f, 0.82f), null, "Dim", raycast: true);
            dim.rectTransform.FillParent();
            _ctx.DropZone = new GameObject("No Drop Zone");
            _ctx.DropZone.transform.SetParent(transform, false);

            int cols = 8, rows = Mathf.CeilToInt(_storage.Size / (float)cols);
            float leftW = cols * Slot + (cols - 1) * Gap + 60f;
            float leftH = rows * Slot + (rows - 1) * Gap + 150f;
            int icols = 10;
            float rightW = icols * Slot + (icols - 1) * Gap + 60f;
            int mainRows = Mathf.CeilToInt(_inv.Main.Size / (float)icols);
            float rightH = (mainRows + 1) * Slot + mainRows * Gap + 200f;
            float total = leftW + rightW + 40f;

            // ---- storage panel
            var left = Panel(screen, "Storage", new Vector2(-total * 0.5f + leftW * 0.5f, 0f), new Vector2(leftW, Mathf.Max(leftH, rightH)), accent);
            var t = DeviceUI.Text(left, title.ToUpperInvariant(), DeviceFonts.Heavy, 26, Color.white, TextAnchor.UpperLeft);
            t.rectTransform.FillParent(30f, 24f, 30f, 0f);
            DeviceUI.AddGlow(t, accent, 0.4f);
            var st = DeviceUI.Text(left, DeviceUI.Track(subtitle.ToUpperInvariant()), DeviceFonts.Display, 10, accent, TextAnchor.UpperLeft);
            st.rectTransform.FillParent(32f, 62f, 30f, 0f);
            _count = DeviceUI.Text(left, "", DeviceFonts.BodyBold, 18, HUDTheme.TextDim, TextAnchor.UpperRight);
            _count.rectTransform.FillParent(30f, 28f, 30f, 0f);
            var grid = DeviceUI.Rect(left, "Grid").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -100f), new Vector2(leftW - 60f, rows * (Slot + Gap)));
            for (int i = 0; i < _storage.Size; i++)
            {
                var s = ItemSlotUI.Create(grid, "Slot " + i, Slot, _ctx, _storage, i);
                ((RectTransform)s.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2((i % cols) * (Slot + Gap), -(i / cols) * (Slot + Gap)), new Vector2(Slot, Slot));
                s.Clicked = OnClick;
                _slots.Add(s);
            }

            // ---- inventory panel
            var right = Panel(screen, "Inventory", new Vector2(total * 0.5f - rightW * 0.5f, 0f), new Vector2(rightW, Mathf.Max(leftH, rightH)), HUDTheme.Accent);
            var rt = DeviceUI.Text(right, "YOUR GEAR", DeviceFonts.Heavy, 26, Color.white, TextAnchor.UpperLeft);
            rt.rectTransform.FillParent(30f, 24f, 30f, 0f);
            var rs = DeviceUI.Text(right, DeviceUI.Track("HOTBAR  //  INVENTORY"), DeviceFonts.Display, 10, HUDTheme.Accent, TextAnchor.UpperLeft);
            rs.rectTransform.FillParent(32f, 62f, 30f, 0f);
            var hot = DeviceUI.Rect(right, "Hotbar").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -100f), new Vector2(rightW - 60f, Slot));
            for (int i = 0; i < _inv.Hotbar.Size; i++)
            {
                var s = ItemSlotUI.Create(hot, "Hotbar " + i, Slot, _ctx, _inv.Hotbar, i, (i + 1).ToString());
                ((RectTransform)s.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(i * (Slot + Gap), 0f), new Vector2(Slot, Slot));
                s.Clicked = OnClick;
                _slots.Add(s);
            }
            var main = DeviceUI.Rect(right, "Main").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -100f - Slot - 26f), new Vector2(rightW - 60f, mainRows * (Slot + Gap)));
            for (int i = 0; i < _inv.Main.Size; i++)
            {
                var s = ItemSlotUI.Create(main, "Main " + i, Slot, _ctx, _inv.Main, i);
                ((RectTransform)s.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2((i % icols) * (Slot + Gap), -(i / icols) * (Slot + Gap)), new Vector2(Slot, Slot));
                s.Clicked = OnClick;
                _slots.Add(s);
            }

            var k = HUDTheme.Hex(accent);
            var hint = DeviceUI.Text(screen,
                $"<color=#{k}>CLICK</color>  move across     <color=#{k}>DRAG</color>  place / split (right-drag = half)     " +
                $"<color=#{k}>{Keybinds.Name(GameAction.Interact)}</color> / <color=#{k}>ESC</color>  close",
                DeviceFonts.Body, 18, HUDTheme.TextDim, TextAnchor.MiddleCenter);
            hint.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1400f, 30f));
            _ctx.BuildGhost();
        }

        RectTransform Panel(RectTransform screen, string name, Vector2 pos, Vector2 size, Color accent)
        {
            var p = HUDTheme.Img(name, screen, HUDTheme.Panel, HUDTheme.PanelBg.WithAlpha(0.96f), raycast: true).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
            HUDTheme.Img("Frame", p, HUDTheme.Frame, accent.WithAlpha(0.5f)).rectTransform.Fill();
            HUDTheme.Img("Accent", p, null, accent).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -1f), new Vector2(160f, 3f));
            return p;
        }

        void OnClick(ItemSlotUI slot)
        {
            var s = slot.Stack;
            if (s == null) return;
            bool fromStorage = slot.Container == _storage;
            slot.Container.Set(slot.Index, null);
            bool moved;
            if (fromStorage) moved = _inv.Main.TryAdd(s) || _inv.Hotbar.TryAdd(s);
            else moved = _storage.TryAdd(s);
            if (!moved)
            {
                slot.Container.Set(slot.Index, s);   // whatever didn't fit goes back
                HUDAudio.Play(HUDAudio.Deny);
                HUDMessages.Show(fromStorage ? "No room in your inventory." : "This storage is full.", HUDTheme.Hot);
                return;
            }
            HUDAudio.Play(HUDAudio.UIClick, 0.8f);
        }

        protected override void Update()
        {
            base.Update();
            if (Closing) return;
            float dt = Time.unscaledDeltaTime;
            foreach (var s in _slots) s.Refresh(dt);
            if (_count != null) _count.text = _storage.UsedSlots + " / " + _storage.Size;
            if (_inv == null || CityPlayerController.Active == null) Close();
        }

        protected override void OnClosing()
        {
            _ctx?.CancelDrag();
        }
    }
}
