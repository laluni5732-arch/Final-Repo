using UnityEngine;
using UnityEngine.UI;

namespace GameHUD
{
    /// <summary>
    /// The hotbar (bottom-left, under the health bar): numbered slots for weapons, consumables and anything else,
    /// plus an "equipped" readout to its right (weapon name, magazine / reserve ammo, reload and use progress).
    /// The slots are live inventory slots, so you can drag into and out of them while the inventory is open.
    /// </summary>
    public class HotbarUI : MonoBehaviour
    {
        PlayerInventory _inv;
        HeldItemController _held;
        ItemSlotUI[] _slots;

        CanvasGroup _equipGroup;
        RectTransform _equip;
        Text _name, _big, _small, _hint;
        Image _progressBg, _progress, _accent;
        ItemStack _lastStack;
        float _namePunch;
        int _shownBig = int.MinValue, _shownSmall = int.MinValue;

        public float Width { get; private set; }

        public static HotbarUI Build(RectTransform parent, InventoryUIContext ctx, PlayerInventory inv, HeldItemController held, float slot, float gap)
        {
            int n = inv.Hotbar.Size;
            float width = n * slot + (n - 1) * gap;
            var rt = HUDTheme.Rect("Hotbar", parent).Place(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(width, slot));
            var ui = rt.gameObject.AddComponent<HotbarUI>();
            ui._inv = inv;
            ui._held = held;
            ui.Width = width;

            ui._slots = new ItemSlotUI[n];
            for (int i = 0; i < n; i++)
            {
                var s = ItemSlotUI.Create(rt, "Hotbar " + (i + 1), slot, ctx, inv.Hotbar, i, ((i + 1) % 10).ToString());
                ((RectTransform)s.transform).Place(Vector2.zero, new Vector2(0.5f, 0.5f),
                    new Vector2(i * (slot + gap) + slot * 0.5f, slot * 0.5f), new Vector2(slot, slot));
                s.GrowWhenSelected = true;
                int index = i;
                s.Clicked = _ => inv.Select(index);
                ui._slots[i] = s;
            }
            ui.BuildEquipPanel(rt, width, slot);
            return ui;
        }

        void BuildEquipPanel(RectTransform parent, float hotbarWidth, float slot)
        {
            _equip = HUDTheme.Rect("Equipped", parent).Place(Vector2.zero, Vector2.zero, new Vector2(hotbarWidth + 20f, 0f), new Vector2(250f, slot + 8f));
            _equipGroup = _equip.gameObject.AddComponent<CanvasGroup>();
            _equipGroup.blocksRaycasts = false;
            _accent = HUDTheme.Img("Accent", _equip, null, HUDTheme.Accent);
            _accent.rectTransform.Place(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(3f, slot + 8f));

            _name = HUDTheme.Label("Name", _equip, "", 15, HUDTheme.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold);
            _name.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, 0f), new Vector2(240f, 20f));
            HUDTheme.AddShadow(_name);

            _big = HUDTheme.Label("Big", _equip, "", 34, HUDTheme.TextMain, TextAnchor.LowerLeft, FontStyle.Bold);
            _big.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(12f, 6f), new Vector2(120f, 40f));
            HUDTheme.AddShadow(_big, 2f);
            _small = HUDTheme.Label("Small", _equip, "", 16, HUDTheme.TextDim, TextAnchor.LowerLeft, FontStyle.Bold);
            _small.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(70f, 11f), new Vector2(170f, 24f));
            _hint = HUDTheme.Label("Hint", _equip, "", 12, HUDTheme.TextDim, TextAnchor.LowerLeft);
            _hint.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(12f, -14f), new Vector2(260f, 16f));

            _progressBg = HUDTheme.Img("ProgressBg", _equip, null, new Color(0f, 0f, 0f, 0.6f));
            _progressBg.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(12f, 2f), new Vector2(200f, 3f));
            _progress = HUDTheme.Img("Progress", _progressBg.rectTransform, null, HUDTheme.Accent);
            _progress.rectTransform.anchorMin = Vector2.zero;
            _progress.rectTransform.anchorMax = new Vector2(0f, 1f);
            _progress.rectTransform.offsetMin = _progress.rectTransform.offsetMax = Vector2.zero;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i].Selected = i == _inv.SelectedIndex;
                _slots[i].Refresh(dt);
            }
            UpdateEquipPanel(dt);
        }

        void UpdateEquipPanel(float dt)
        {
            var s = _inv.SelectedStack;
            _equipGroup.alpha = Mathf.MoveTowards(_equipGroup.alpha, s != null ? 1f : 0f, dt * 6f);
            if (s != _lastStack)
            {
                _lastStack = s;
                _namePunch = 1f;
                _shownBig = _shownSmall = int.MinValue;
                if (s != null)
                {
                    _name.text = s.Item.DisplayName.ToUpperInvariant();
                    _name.color = HUDTheme.RarityColor(s.Item.rarity);
                    _accent.color = HUDTheme.RarityColor(s.Item.rarity);
                }
            }
            _namePunch = Mathf.Max(0f, _namePunch - dt * 4f);
            _name.rectTransform.localScale = Vector3.one * (1f + 0.12f * _namePunch);
            if (s == null) return;

            float progress = -1f;
            Color progressCol = HUDTheme.Accent;
            string hint;
            int big, small;
            switch (s.Item)
            {
                case WeaponDefinition w when w.melee:
                    big = -1; small = -1;
                    SetBig("MELEE", HUDTheme.TextMain, ref big);
                    _small.text = "";
                    hint = "";
                    break;

                case WeaponDefinition w:
                    big = s.Magazine;
                    int reserve = w.UsesAmmoItem ? _inv.Count(w.ammo) : -2;
                    small = reserve;
                    if (big != _shownBig)
                    {
                        _shownBig = big;
                        _big.text = w.UsesMagazine ? big.ToString() : "∞";
                    }
                    _big.color = s.Magazine == 0 ? HUDTheme.Hot : s.Magazine <= w.magazineSize * 0.3f ? HUDTheme.Warn : HUDTheme.TextMain;
                    if (small != _shownSmall)
                    {
                        _shownSmall = small;
                        _small.text = reserve == -2 ? "/ ∞" : $"/ {reserve}  {(w.ammo != null ? w.ammo.DisplayName.ToUpperInvariant() : "")}";
                    }
                    _small.color = reserve == 0 ? HUDTheme.Hot : HUDTheme.TextDim;
                    if (_held != null && _held.ReloadProgress >= 0f) { progress = _held.ReloadProgress; progressCol = HUDTheme.Warn; hint = "RELOADING"; }
                    else hint = s.Magazine == 0 && reserve == 0 ? "OUT OF AMMO" : s.Magazine == 0 && w.UsesMagazine ? "RELOAD" : w.automatic ? "FULL AUTO" : "SEMI AUTO";
                    break;

                case ConsumableDefinition c:
                    big = s.Count; small = -3;
                    if (big != _shownBig) { _shownBig = big; _big.text = "x" + big; }
                    _big.color = HUDTheme.TextMain;
                    if (_shownSmall != small) { _shownSmall = small; _small.text = c.healAmount > 0 ? $"+{c.healAmount:0} HP" : ""; }
                    _small.color = HUDTheme.Heal;
                    if (_held != null && _held.UseProgress >= 0f) { progress = _held.UseProgress; progressCol = HUDTheme.Heal; hint = "USING..."; }
                    else hint = "";
                    break;

                case BackpackDefinition:
                    big = -4; small = -4;
                    SetBig(s.Contents != null ? $"{s.Contents.UsedSlots}/{s.Contents.Size}" : "", HUDTheme.TextMain, ref big);
                    _small.text = "";
                    hint = "BACKPACK";
                    break;

                default:
                    big = s.Count; small = -5;
                    if (big != _shownBig) { _shownBig = big; _big.text = s.Count > 1 ? "x" + s.Count : ""; }
                    _big.color = HUDTheme.TextMain;
                    _small.text = "";
                    hint = s.Item.Category.ToString().ToUpperInvariant();
                    break;
            }
            if (_hint.text != hint) _hint.text = hint;
            _hint.color = hint == "OUT OF AMMO" ? HUDTheme.Hot : hint == "RELOAD" ? HUDTheme.Warn : HUDTheme.TextDim;
            _small.rectTransform.anchoredPosition = new Vector2(12f + _big.preferredWidth + 8f, 11f);

            bool showProgress = progress >= 0f;
            _progressBg.enabled = _progress.enabled = showProgress;
            if (showProgress)
            {
                _progress.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
                _progress.color = progressCol;
            }
        }

        void SetBig(string text, Color color, ref int key)
        {
            if (_big.text != text) _big.text = text;
            _big.color = color;
            _shownBig = key;
        }
    }
}
