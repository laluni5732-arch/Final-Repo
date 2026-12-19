using CyberpunkCity;
using Devices;
using GameHUD;
using GameMenu;
using Progression;
using UnityEngine;
using UnityEngine.UI;

namespace Districts;

public class PropertyWindow : OverlayWindow
{
	private static Facility _pending;

	private Facility _house;

	private Color _accent;

	private Text _balance;

	private Text _account;

	private Text _status;

	private Text _buyLabel;

	private Text _price;

	private Button _buy;

	private Button _home;

	private bool _confirm;

	private float _confirmT;

	private float _statusT;

	private const float W = 980f;

	private const float H = 600f;

	private const float Pad = 30f;

	protected override bool InteractCloses => true;

	public static void Show(Facility house)
	{
		if (house != null)
		{
			_pending = house;
			OverlayWindow.Open<PropertyWindow>();
		}
	}

	protected override void Build(RectTransform screen)
	{
		_house = _pending;
		_pending = null;
		ZoneDefinition zoneDefinition = CityZones.Get(_house.zone);
		_accent = zoneDefinition.color;
		DeviceUI.Img(screen, new Color(0.01f, 0.015f, 0.03f, 0.84f), null, "Dim", raycast: true).rectTransform.FillParent();
		RectTransform parent = HUDTheme.Img("Listing", screen, HUDTheme.Panel, HUDTheme.PanelBg, raycast: true).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980f, 600f));
		HUDTheme.Img("Frame", parent, HUDTheme.Frame, _accent.WithAlpha(0.45f)).rectTransform.Fill();
		HUDTheme.Img("Accent", parent, null, _accent).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -1f), new Vector2(180f, 3f));
		DeviceUI.Text(parent, DeviceUI.Track("REAL ESTATE  //  " + zoneDefinition.UpperName + "  //  LEVEL " + zoneDefinition.requiredLevel + "+"), DeviceFonts.Display, 11, _accent, TextAnchor.UpperLeft).rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -22f), new Vector2(600f, 18f));
		Text text = DeviceUI.Text(parent, _house.name.ToUpperInvariant(), DeviceFonts.Heavy, 34, HUDTheme.TextMain, TextAnchor.UpperLeft);
		text.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -44f), new Vector2(620f, 44f));
		DeviceUI.AddGlow(text, _accent, 0.4f);
		_account = DeviceUI.Text(parent, "", DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperRight);
		_account.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -22f), new Vector2(320f, 18f));
		_balance = DeviceUI.Text(parent, "", DeviceFonts.Heavy, 28, _accent, TextAnchor.UpperRight);
		_balance.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -44f), new Vector2(320f, 36f));
		DeviceUI.Text(parent, Description(_house, zoneDefinition), DeviceFonts.Body, 19, HUDTheme.TextDim, TextAnchor.UpperLeft, wrap: true).rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -110f), new Vector2(920f, 70f));
		string[,] array = new string[4, 2]
		{
			{ "PRIVATE GARAGE", "Car lift for your own cars. Only you can open the door or use the terminal." },
			{ "GUN LOCKER", "24 slots for weapons and ammo, saved with your game." },
			{ "STORAGE CHEST", "40 slots for anything else." },
			{ "BED", "Sleep to heal fully and save. Makes the house your home." }
		};
		for (int i = 0; i < array.GetLength(0); i++)
		{
			float y = -196f - (float)i * 58f;
			RectTransform parent2 = HUDTheme.Img("Feature", parent, HUDTheme.Panel, new Color(0.06f, 0.075f, 0.1f, 1f)).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, y), new Vector2(568.39996f, 50f));
			HUDTheme.Img("Bar", parent2, null, _accent).rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(3f, 34f));
			DeviceUI.Text(parent2, array[i, 0], DeviceFonts.Display, 13, HUDTheme.TextMain, TextAnchor.UpperLeft).rectTransform.FillParent(16f, 6f, 10f);
			DeviceUI.Text(parent2, array[i, 1], DeviceFonts.Body, 15, HUDTheme.TextDim, TextAnchor.LowerLeft).rectTransform.FillParent(16f, 0f, 10f, 6f);
		}
		float num = 628.39996f;
		float x = 980f - num - 30f;
		DeviceUI.Text(parent, DeviceUI.Track("ASKING PRICE"), DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperLeft).rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num, -200f), new Vector2(x, 18f));
		_price = DeviceUI.Text(parent, Bank.Format(_house.price), DeviceFonts.Heavy, 44, HUDTheme.TextMain, TextAnchor.UpperLeft);
		_price.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num, -222f), new Vector2(x, 56f));
		_buy = DeviceUI.Button(parent, "", ButtonLook.Solid(_accent, HUDTheme.PanelBg), OnBuy, DeviceFonts.Heavy, 20);
		((RectTransform)_buy.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num, -296f), new Vector2(x, 58f));
		_buyLabel = _buy.GetComponentInChildren<Text>();
		_home = DeviceUI.Button(parent, DeviceUI.Track("MAKE IT HOME"), ButtonLook.Outline(_accent, HUDTheme.PanelBg), delegate
		{
			DistrictState.SetHome(_house.id);
			Status("Home set: " + _house.name + ". Sleep in the bed to save there.", HUDTheme.Heal);
			Refresh();
		}, DeviceFonts.Display, 14);
		((RectTransform)_home.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num, -366f), new Vector2(x, 44f));
		((RectTransform)DeviceUI.Button(parent, DeviceUI.Track("SET WAYPOINT"), ButtonLook.Outline(HUDTheme.TextDim, HUDTheme.PanelBg), delegate
		{
			MapWaypoint.Set(_house.door, _house.name.ToUpperInvariant());
			Status("Waypoint set on your map.", HUDTheme.Accent);
		}, DeviceFonts.Display, 14).transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num, -418f), new Vector2(x, 44f));
		_status = DeviceUI.Text(parent, "", DeviceFonts.BodyBold, 17, HUDTheme.TextMain, TextAnchor.UpperLeft, wrap: true);
		_status.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(num, -472f), new Vector2(x, 70f));
		string text2 = HUDTheme.Hex(_accent);
		DeviceUI.Text(parent, "Paid from your VaultLine account  ·  <color=#" + text2 + ">" + Keybinds.Name(GameAction.Interact) + "</color> / <color=#" + text2 + ">ESC</color>  close", DeviceFonts.Body, 16, HUDTheme.TextDim).rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(30f, 10f), new Vector2(920f, 30f));
		NetAccounts.DataChanged += Refresh;
		NetAccounts.SessionChanged += Refresh;
		DistrictState.Changed += Refresh;
		Refresh();
	}

	private static string Description(Facility f, ZoneDefinition zone)
	{
		return f.zone switch
		{
			ZoneId.Subs => "A quiet suburban place in the Subs: picket fence, a lawn somebody else mows, and neighbours who swear they saw lights in the sky. Cheap, safe and close to the starter warrants.", 
			ZoneId.Slums => "A fortified Slums townhouse: steel shutters, a garage that locks like a vault, and a view of the burn barrels. Nobody asks questions here, which is the point.", 
			ZoneId.Rich => "A Rich district residence: marble, gold trim and private security on the corner. The garage holds your best car; the neighbours hold grudges.", 
			_ => zone.description, 
		};
	}

	private void OnBuy()
	{
		if (DistrictState.OwnsHouse(_house.id))
		{
			Close();
			return;
		}
		NetAccount current = NetAccounts.Current;
		if (current == null)
		{
			Close();
			Armband.Open("Bank");
			return;
		}
		if (current.balance < _house.price)
		{
			DeviceSounds.Deny();
			Status("Not enough in your account: you need " + Bank.Format(_house.price - current.balance) + " more.", HUDTheme.Hot);
			return;
		}
		if (!_confirm)
		{
			_confirm = true;
			_confirmT = Time.unscaledTime + 4f;
			Refresh();
			return;
		}
		if (!Bank.TryWithdraw(current, _house.price, "House purchase: " + _house.name, out var error))
		{
			DeviceSounds.Deny();
			Status(string.IsNullOrEmpty(error) ? "The bank declined the payment." : error, HUDTheme.Hot);
			return;
		}
		NetAccounts.MarkChanged();
		DeviceSounds.Cash();
		DistrictState.AddHouse(_house.id);
		if (string.IsNullOrEmpty(DistrictState.Home))
		{
			DistrictState.SetHome(_house.id);
		}
		PlayerProgress.AddStat("houses_bought", 1.0);
		GameFlow.Save(manual: false);
		_confirm = false;
		Status("SOLD. The keys are yours: the front door, the garage and the storage now open for you.", HUDTheme.Heal);
		HUDMessages.Show("You bought " + _house.name + "!", HUDTheme.Heal);
		Refresh();
	}

	private void Status(string text, Color c)
	{
		if (!(_status == null))
		{
			_status.text = text;
			_status.color = c;
			_statusT = Time.unscaledTime + 6f;
		}
	}

	private void Refresh()
	{
		if (!base.Closing && _house != null)
		{
			NetAccount current = NetAccounts.Current;
			_account.text = ((current != null) ? DeviceUI.Track("VaultLine".ToUpperInvariant() + "  //  " + current.username.ToUpperInvariant()) : DeviceUI.Track("NOT SIGNED IN"));
			_balance.text = ((current != null) ? Bank.Format(current.balance) : "—");
			bool flag = DistrictState.OwnsHouse(_house.id);
			_price.text = (flag ? "OWNED" : Bank.Format(_house.price));
			_price.color = (flag ? HUDTheme.Heal : HUDTheme.TextMain);
			if (_buyLabel != null)
			{
				_buyLabel.text = (flag ? DeviceUI.Track("CLOSE") : ((current == null) ? DeviceUI.Track("SIGN IN TO BUY") : (_confirm ? DeviceUI.Track("CONFIRM: " + Bank.Format(_house.price)) : DeviceUI.Track("BUY HOUSE"))));
			}
			_home.gameObject.SetActive(flag);
			_home.interactable = DistrictState.Home != _house.id;
			Text componentInChildren = _home.GetComponentInChildren<Text>();
			if (componentInChildren != null)
			{
				componentInChildren.text = ((DistrictState.Home == _house.id) ? DeviceUI.Track("THIS IS HOME") : DeviceUI.Track("MAKE IT HOME"));
			}
		}
	}

	protected override void Update()
	{
		base.Update();
		if (!base.Closing)
		{
			if (_confirm && Time.unscaledTime > _confirmT)
			{
				_confirm = false;
				Refresh();
			}
			if (_statusT > 0f && Time.unscaledTime > _statusT)
			{
				_statusT = 0f;
				_status.text = "";
			}
		}
	}

	protected override void OnClosing()
	{
		NetAccounts.DataChanged -= Refresh;
		NetAccounts.SessionChanged -= Refresh;
		DistrictState.Changed -= Refresh;
	}
}
