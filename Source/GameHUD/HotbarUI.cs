using UnityEngine;
using UnityEngine.UI;

namespace GameHUD;

public class HotbarUI : MonoBehaviour
{
	private PlayerInventory _inv;

	private HeldItemController _held;

	private ItemSlotUI[] _slots;

	private CanvasGroup _equipGroup;

	private RectTransform _equip;

	private Text _name;

	private Text _big;

	private Text _small;

	private Text _hint;

	private Image _progressBg;

	private Image _progress;

	private Image _accent;

	private ItemStack _lastStack;

	private float _namePunch;

	private int _shownBig = int.MinValue;

	private int _shownSmall = int.MinValue;

	public float Width { get; private set; }

	public static HotbarUI Build(RectTransform parent, InventoryUIContext ctx, PlayerInventory inv, HeldItemController held, float slot, float gap)
	{
		int size = inv.Hotbar.Size;
		float num = (float)size * slot + (float)(size - 1) * gap;
		RectTransform rectTransform = HUDTheme.Rect("Hotbar", parent).Place(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(num, slot));
		HotbarUI hotbarUI = rectTransform.gameObject.AddComponent<HotbarUI>();
		hotbarUI._inv = inv;
		hotbarUI._held = held;
		hotbarUI.Width = num;
		hotbarUI._slots = new ItemSlotUI[size];
		for (int i = 0; i < size; i++)
		{
			ItemSlotUI itemSlotUI = ItemSlotUI.Create(rectTransform, "Hotbar " + (i + 1), slot, ctx, inv.Hotbar, i, ((i + 1) % 10).ToString());
			((RectTransform)itemSlotUI.transform).Place(Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2((float)i * (slot + gap) + slot * 0.5f, slot * 0.5f), new Vector2(slot, slot));
			itemSlotUI.GrowWhenSelected = true;
			int index = i;
			itemSlotUI.Clicked = delegate
			{
				inv.Select(index);
			};
			hotbarUI._slots[i] = itemSlotUI;
		}
		hotbarUI.BuildEquipPanel(rectTransform, num, slot);
		return hotbarUI;
	}

	private void BuildEquipPanel(RectTransform parent, float hotbarWidth, float slot)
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
		RectTransform rectTransform = _progress.rectTransform;
		Vector2 offsetMin = (_progress.rectTransform.offsetMax = Vector2.zero);
		rectTransform.offsetMin = offsetMin;
	}

	private void Update()
	{
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		for (int i = 0; i < _slots.Length; i++)
		{
			_slots[i].Selected = i == _inv.SelectedIndex;
			_slots[i].Refresh(unscaledDeltaTime);
		}
		UpdateEquipPanel(unscaledDeltaTime);
	}

	private void UpdateEquipPanel(float dt)
	{
		ItemStack selectedStack = _inv.SelectedStack;
		_equipGroup.alpha = Mathf.MoveTowards(_equipGroup.alpha, (selectedStack != null) ? 1f : 0f, dt * 6f);
		if (selectedStack != _lastStack)
		{
			_lastStack = selectedStack;
			_namePunch = 1f;
			_shownBig = (_shownSmall = int.MinValue);
			if (selectedStack != null)
			{
				_name.text = selectedStack.Item.DisplayName.ToUpperInvariant();
				_name.color = HUDTheme.RarityColor(selectedStack.Item.rarity);
				_accent.color = HUDTheme.RarityColor(selectedStack.Item.rarity);
			}
		}
		_namePunch = Mathf.Max(0f, _namePunch - dt * 4f);
		_name.rectTransform.localScale = Vector3.one * (1f + 0.12f * _namePunch);
		if (selectedStack == null)
		{
			return;
		}
		float num = -1f;
		Color color = HUDTheme.Accent;
		ItemDefinition item = selectedStack.Item;
		string text;
		if (!(item is WeaponDefinition weaponDefinition))
		{
			if (!(item is ConsumableDefinition consumableDefinition))
			{
				if (item is BackpackDefinition)
				{
					int key = -4;
					int num2 = -4;
					SetBig((selectedStack.Contents != null) ? $"{selectedStack.Contents.UsedSlots}/{selectedStack.Contents.Size}" : "", HUDTheme.TextMain, ref key);
					_small.text = "";
					text = "BACKPACK";
				}
				else
				{
					int key = selectedStack.Count;
					int num2 = -5;
					if (key != _shownBig)
					{
						_shownBig = key;
						_big.text = ((selectedStack.Count > 1) ? ("x" + selectedStack.Count) : "");
					}
					_big.color = HUDTheme.TextMain;
					_small.text = "";
					text = selectedStack.Item.Category.ToString().ToUpperInvariant();
				}
			}
			else
			{
				int key = selectedStack.Count;
				int num2 = -3;
				if (key != _shownBig)
				{
					_shownBig = key;
					_big.text = "x" + key;
				}
				_big.color = HUDTheme.TextMain;
				if (_shownSmall != num2)
				{
					_shownSmall = num2;
					_small.text = ((consumableDefinition.healAmount > 0f) ? $"+{consumableDefinition.healAmount:0} HP" : "");
				}
				_small.color = HUDTheme.Heal;
				if (_held != null && _held.UseProgress >= 0f)
				{
					num = _held.UseProgress;
					color = HUDTheme.Heal;
					text = "USING...";
				}
				else
				{
					text = "";
				}
			}
		}
		else if (weaponDefinition.melee)
		{
			int key = -1;
			int num2 = -1;
			SetBig("MELEE", HUDTheme.TextMain, ref key);
			_small.text = "";
			text = "";
		}
		else
		{
			WeaponDefinition weaponDefinition2 = weaponDefinition;
			int key = selectedStack.Magazine;
			int num3 = (weaponDefinition2.UsesAmmoItem ? _inv.Count(weaponDefinition2.ammo) : (-2));
			int num2 = num3;
			if (key != _shownBig)
			{
				_shownBig = key;
				_big.text = (weaponDefinition2.UsesMagazine ? key.ToString() : "∞");
			}
			_big.color = ((selectedStack.Magazine == 0) ? HUDTheme.Hot : (((float)selectedStack.Magazine <= (float)weaponDefinition2.magazineSize * 0.3f) ? HUDTheme.Warn : HUDTheme.TextMain));
			if (num2 != _shownSmall)
			{
				_shownSmall = num2;
				_small.text = ((num3 == -2) ? "/ ∞" : string.Format("/ {0}  {1}", num3, (weaponDefinition2.ammo != null) ? weaponDefinition2.ammo.DisplayName.ToUpperInvariant() : ""));
			}
			_small.color = ((num3 == 0) ? HUDTheme.Hot : HUDTheme.TextDim);
			if (_held != null && _held.ReloadProgress >= 0f)
			{
				num = _held.ReloadProgress;
				color = HUDTheme.Warn;
				text = "RELOADING";
			}
			else
			{
				text = ((selectedStack.Magazine == 0 && num3 == 0) ? "OUT OF AMMO" : ((selectedStack.Magazine == 0 && weaponDefinition2.UsesMagazine) ? "RELOAD" : (weaponDefinition2.automatic ? "FULL AUTO" : "SEMI AUTO")));
			}
		}
		if (_hint.text != text)
		{
			_hint.text = text;
		}
		_hint.color = ((text == "OUT OF AMMO") ? HUDTheme.Hot : ((text == "RELOAD") ? HUDTheme.Warn : HUDTheme.TextDim));
		_small.rectTransform.anchoredPosition = new Vector2(12f + _big.preferredWidth + 8f, 11f);
		bool flag = num >= 0f;
		Image progressBg = _progressBg;
		bool flag2 = (_progress.enabled = flag);
		progressBg.enabled = flag2;
		if (flag)
		{
			_progress.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(num), 1f);
			_progress.color = color;
		}
	}

	private void SetBig(string text, Color color, ref int key)
	{
		if (_big.text != text)
		{
			_big.text = text;
		}
		_big.color = color;
		_shownBig = key;
	}
}
