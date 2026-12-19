using System;
using System.Collections.Generic;
using System.Text;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Shop;

public class ShopWindow : MonoBehaviour
{
	private sealed class TabView
	{
		public ShopCatalog.ShopTab tab;

		public Text label;

		public Image underline;
	}

	private sealed class RowView
	{
		public ShopCatalog.Entry entry;

		public Image frame;

		public Image icon;

		public Image lockIcon;

		public Text name;

		public Text sub;

		public Text price;

		public Text lockText;
	}

	private const float W = 1240f;

	private const float H = 740f;

	private const float Pad = 28f;

	private const float HeaderH = 96f;

	private const float TabsY = 106f;

	private const float TabsH = 40f;

	private const float BodyY = 162f;

	private const float FooterH = 50f;

	private const float ListW = 720f;

	private const float Gap = 24f;

	private const float DetailW = 440f;

	private const float BodyH = 528f;

	private const int MaxQuantity = 99;

	private static readonly Vector2 TL = new Vector2(0f, 1f);

	private static readonly Vector2 TR = new Vector2(1f, 1f);

	private static readonly Vector2 BL = Vector2.zero;

	private static readonly Vector2 Mid = new Vector2(0.5f, 0.5f);

	private static readonly Color Ink = new Color(0.03f, 0.035f, 0.05f, 1f);

	private static readonly Color DetailBg = new Color(0.045f, 0.058f, 0.085f, 1f);

	private ShopCatalog _catalog;

	private PlayerInventory _inv;

	private PlayerHealth _health;

	private Color _accent;

	private int _openedFrame;

	private bool _closing;

	private float _fade;

	private float _punch;

	private float _statusT;

	private RectTransform _panel;

	private RectTransform _listContent;

	private RectTransform _detail;

	private CanvasGroup _group;

	private ScrollRect _scroll;

	private Text _account;

	private Text _balance;

	private Text _status;

	private Button _signIn;

	private readonly List<TabView> _tabs = new List<TabView>();

	private readonly List<RowView> _rows = new List<RowView>();

	private ShopCatalog.ShopTab _tab;

	private ShopCatalog.Entry _selected;

	private int _qty = 1;

	private GameObject _detailBody;

	private Text _detailEmpty;

	private Text _dName;

	private Text _dRarity;

	private Text _dOwned;

	private Text _dDesc;

	private Text _dStats;

	private Text _dQty;

	private Text _dUnits;

	private Text _dTotal;

	private Text _buyLabel;

	private Image _dIcon;

	private Image _dGlow;

	private Image _dIconFrame;

	private Image _dLock;

	private static Sprite _lockSprite;

	private Button _buy;

	public static ShopWindow Current { get; private set; }

	public static bool IsOpen => Current != null;

	public static int LastClosedFrame { get; private set; } = -1;

	private static Sprite LockSprite
	{
		get
		{
			if (_lockSprite != null)
			{
				return _lockSprite;
			}
			Color[] array = new Color[1760];
			for (int i = 0; i < 44; i++)
			{
				for (int j = 0; j < 40; j++)
				{
					float num = (float)j + 0.5f;
					float num2 = (float)i + 0.5f;
					float a = 0f;
					float num3 = Mathf.Max(Mathf.Abs(num - 20f) - 13f, 0f);
					float num4 = Mathf.Max(Mathf.Abs(num2 - 13f) - 9f, 0f);
					float num5 = Mathf.Sqrt(num3 * num3 + num4 * num4) - 4f;
					float num6 = Mathf.Min(new Vector2(num - 20f, num2 - 15.5f).magnitude - 3.2f, Mathf.Max(Mathf.Abs(num - 20f) - 1.4f, Mathf.Abs(num2 - 10f) - 4f));
					a = Mathf.Max(a, Mathf.Clamp01(0.5f - num5) * Mathf.Clamp01(num6 + 0.5f));
					float num7 = Mathf.Abs(new Vector2(num - 20f, Mathf.Max(num2 - 29f, 0f)).magnitude - 9f) - 2.6f;
					if (num2 > 20f)
					{
						a = Mathf.Max(a, Mathf.Clamp01(0.5f - num7));
					}
					array[i * 40 + j] = new Color(1f, 1f, 1f, a);
				}
			}
			Texture2D texture2D = new Texture2D(40, 44, TextureFormat.RGBA32, mipChain: false);
			texture2D.name = "Shop Lock";
			texture2D.wrapMode = TextureWrapMode.Clamp;
			texture2D.hideFlags = HideFlags.DontSave;
			texture2D.SetPixels(array);
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			_lockSprite = Sprite.Create(texture2D, new Rect(0f, 0f, 40f, 44f), new Vector2(0.5f, 0.5f), 100f);
			_lockSprite.hideFlags = HideFlags.DontSave;
			return _lockSprite;
		}
	}

	public static event Action<ShopCatalog> Closed;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Current = null;
		LastClosedFrame = -1;
		ShopWindow.Closed = null;
	}

	public static ShopWindow Open(ShopCatalog catalog = null, PlayerInventory inventory = null)
	{
		if (catalog == null)
		{
			catalog = ShopCatalog.Default;
		}
		if (inventory == null)
		{
			inventory = PlayerInventory.Local;
		}
		if (catalog == null || inventory == null)
		{
			return null;
		}
		if (DeviceScreen.IsOpen)
		{
			DeviceScreen.CloseCurrent();
		}
		if (Current != null)
		{
			Current.Close();
		}
		ShopWindow shopWindow = new GameObject("Shop Window", typeof(RectTransform))
		{
			layer = 5
		}.AddComponent<ShopWindow>();
		shopWindow._catalog = catalog;
		shopWindow._inv = inventory;
		shopWindow._health = inventory.GetComponent<PlayerHealth>();
		shopWindow._accent = catalog.accent.WithAlpha(1f);
		shopWindow._openedFrame = Time.frameCount;
		Current = shopWindow;
		shopWindow.Build();
		shopWindow.CaptureInput(on: true);
		NetAccounts.DataChanged += shopWindow.OnAccountChanged;
		NetAccounts.SessionChanged += shopWindow.OnAccountChanged;
		DeviceScreen.Opened += shopWindow.OnDeviceOpened;
		if (shopWindow._health != null)
		{
			shopWindow._health.Died += shopWindow.Close;
		}
		return shopWindow;
	}

	public static void CloseCurrent()
	{
		if (Current != null)
		{
			Current.Close();
		}
	}

	public void Close()
	{
		if (!_closing)
		{
			_closing = true;
			Cleanup();
			LastClosedFrame = Time.frameCount;
			UnityEngine.Object.Destroy(base.gameObject);
			ShopWindow.Closed?.Invoke(_catalog);
		}
	}

	private void OnDestroy()
	{
		if (!_closing)
		{
			_closing = true;
			Cleanup();
		}
	}

	private void Cleanup()
	{
		NetAccounts.DataChanged -= OnAccountChanged;
		NetAccounts.SessionChanged -= OnAccountChanged;
		DeviceScreen.Opened -= OnDeviceOpened;
		if (_health != null)
		{
			_health.Died -= Close;
		}
		CaptureInput(on: false);
		if (Current == this)
		{
			Current = null;
		}
	}

	private void CaptureInput(bool on)
	{
		if (on)
		{
			PlayerHUD active = PlayerHUD.Active;
			if (active != null && active.InventoryOpen)
			{
				active.SetInventoryOpen(open: false, relockCursor: false);
			}
			CityPlayerController.UIWantsCursor = true;
			CityPlayerController.UIWantsKeyboard = true;
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
		}
		else if (!DeviceScreen.IsOpen)
		{
			CityPlayerController.UIWantsCursor = false;
			CityPlayerController.UIWantsKeyboard = false;
			if (EventSystem.current != null)
			{
				EventSystem.current.SetSelectedGameObject(null);
			}
			if (CityPlayerController.Active != null)
			{
				Cursor.lockState = CursorLockMode.Locked;
				Cursor.visible = false;
			}
		}
	}

	private void OnDeviceOpened(DeviceScreen _)
	{
		Close();
	}

	private void OnAccountChanged()
	{
		if (!_closing)
		{
			RefreshHeader();
			RefreshRows();
			RefreshDetail();
		}
	}

	private void OpenBankApp()
	{
		Close();
		Armband.Open("Bank");
	}

	private void Update()
	{
		if (_closing)
		{
			return;
		}
		if (_inv == null || (_health != null && !_health.IsAlive))
		{
			Close();
			return;
		}
		Keyboard current = Keyboard.current;
		if (current != null && Time.frameCount != _openedFrame && (current.escapeKey.wasPressedThisFrame || Keybinds.Down(GameAction.Interact, allowMouse: false)))
		{
			Close();
			return;
		}
		if (Cursor.lockState == CursorLockMode.Locked)
		{
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
		}
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		_fade = Mathf.MoveTowards(_fade, 1f, unscaledDeltaTime * 8f);
		_group.alpha = _fade;
		_panel.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, _fade);
		_punch = Mathf.MoveTowards(_punch, 0f, unscaledDeltaTime * 4f);
		_balance.rectTransform.localScale = Vector3.one * (1f + 0.12f * _punch);
		if (_statusT > 0f)
		{
			_statusT -= unscaledDeltaTime;
			Color color = _status.color;
			color.a = Mathf.Clamp01(_statusT / 0.6f);
			_status.color = color;
		}
	}

	private void Build()
	{
		EnsureEventSystem();
		Canvas canvas = base.gameObject.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 60;
		CanvasScaler canvasScaler = base.gameObject.AddComponent<CanvasScaler>();
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
		canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
		canvasScaler.matchWidthOrHeight = 0.5f;
		base.gameObject.AddComponent<GraphicRaycaster>();
		RectTransform parent = (RectTransform)base.transform;
		DeviceUI.Img(parent, new Color(0.01f, 0.015f, 0.03f, 0.82f), null, "Dim", raycast: true).rectTransform.FillParent();
		_panel = HUDTheme.Img("Shop Window", parent, HUDTheme.Panel, HUDTheme.PanelBg, raycast: true).rectTransform.Place(Mid, Mid, new Vector2(0f, 20f), new Vector2(1240f, 740f));
		_group = _panel.gameObject.AddComponent<CanvasGroup>();
		_group.alpha = 0f;
		HUDTheme.Img("Frame", _panel, HUDTheme.Frame, _accent.WithAlpha(0.4f)).rectTransform.Fill();
		HUDTheme.Img("Top Accent", _panel, null, _accent).rectTransform.Place(TL, TL, new Vector2(28f, -1f), new Vector2(160f, 3f));
		BuildHeader();
		BuildTabs();
		BuildList();
		BuildDetail();
		BuildFooter();
		SelectTab(ShopCatalog.ShopTab.All);
		RefreshHeader();
	}

	private static void EnsureEventSystem()
	{
		if (!(EventSystem.current != null) && !(UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null))
		{
			new GameObject("EventSystem", typeof(EventSystem)).AddComponent<InputSystemUIInputModule>();
		}
	}

	private void BuildHeader()
	{
		Image image = HUDTheme.Img("Badge", _panel, HUDTheme.Panel, _accent.WithAlpha(0.14f));
		image.rectTransform.Place(TL, TL, new Vector2(28f, -20f), new Vector2(58f, 58f));
		HUDTheme.Img("Badge Frame", image.transform, HUDTheme.Frame, _accent.WithAlpha(0.85f)).rectTransform.Fill();
		DeviceUI.Text(image.transform, "$", DeviceFonts.Heavy, 30, _accent, TextAnchor.MiddleCenter).rectTransform.FillParent();
		Text text = DeviceUI.Text(_panel, (_catalog.shopName ?? "SHOP").ToUpperInvariant(), DeviceFonts.Heavy, 30, HUDTheme.TextMain, TextAnchor.UpperLeft);
		text.rectTransform.Place(TL, TL, new Vector2(104f, -18f), new Vector2(720f, 40f));
		DeviceUI.AddGlow(text, _accent, 0.45f);
		DeviceUI.Text(_panel, _catalog.tagline, DeviceFonts.Body, 18, HUDTheme.TextDim, TextAnchor.UpperLeft).rectTransform.Place(TL, TL, new Vector2(106f, -58f), new Vector2(720f, 26f));
		_account = DeviceUI.Text(_panel, "", DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperRight);
		_account.rectTransform.Place(TR, TR, new Vector2(-28f, -22f), new Vector2(440f, 18f));
		_balance = DeviceUI.Text(_panel, "", DeviceFonts.Heavy, 30, _accent, TextAnchor.UpperRight);
		_balance.rectTransform.Place(TR, new Vector2(1f, 0.5f), new Vector2(-28f, -62f), new Vector2(440f, 40f));
		_signIn = DeviceUI.Button(_panel, DeviceUI.Track("SIGN IN"), ButtonLook.Outline(_accent, HUDTheme.PanelBg), OpenBankApp, DeviceFonts.Display, 12);
		((RectTransform)_signIn.transform).Place(TR, TR, new Vector2(-28f, -46f), new Vector2(150f, 34f));
		HUDTheme.Img("Divider", _panel, null, new Color(1f, 1f, 1f, 0.08f)).rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(1184f, 1f));
	}

	private void BuildTabs()
	{
		RectTransform rectTransform = DeviceUI.Rect(_panel, "Tabs").TopStrip(106f, 40f, 28f, 28f);
		DeviceUI.HStack(rectTransform, 6f);
		foreach (ShopCatalog.ShopTab value in Enum.GetValues(typeof(ShopCatalog.ShopTab)))
		{
			if (_catalog.HasTab(value))
			{
				RectTransform rectTransform2 = DeviceUI.Rect(rectTransform, "Tab " + value);
				rectTransform2.Layout(-1f, 128f);
				Image image = DeviceUI.Img(rectTransform2, new Color(1f, 1f, 1f, 0f), null, "Bg");
				image.rectTransform.FillParent();
				Text text = DeviceUI.Text(rectTransform2, DeviceUI.Track(value.ToString().ToUpperInvariant()), DeviceFonts.Display, 13, HUDTheme.TextDim, TextAnchor.MiddleCenter);
				text.rectTransform.FillParent(0f, 0f, 0f, 4f);
				Image image2 = DeviceUI.Img(rectTransform2, _accent, null, "Underline");
				image2.rectTransform.anchorMin = Vector2.zero;
				image2.rectTransform.anchorMax = new Vector2(1f, 0f);
				image2.rectTransform.pivot = new Vector2(0.5f, 0f);
				image2.rectTransform.offsetMin = new Vector2(10f, 0f);
				image2.rectTransform.offsetMax = new Vector2(-10f, 3f);
				ShopCatalog.ShopTab tab = value;
				DeviceUI.Clickable(rectTransform2, delegate
				{
					SelectTab(tab);
				}, image, new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0.05f));
				_tabs.Add(new TabView
				{
					tab = value,
					label = text,
					underline = image2
				});
			}
		}
	}

	private void BuildList()
	{
		RectTransform parent = DeviceUI.Rect(_panel, "Item List").Anchor(TL, TL, new Vector2(28f, -162f), new Vector2(720f, 528f));
		_scroll = DeviceUI.Scroll(parent, out _listContent, 8f, new RectOffset(0, 6, 0, 8), _accent.WithAlpha(0.6f));
		((RectTransform)_scroll.transform).FillParent();
		_scroll.scrollSensitivity = 28f;
	}

	private RowView MakeRow(ShopCatalog.Entry e)
	{
		RectTransform rectTransform = DeviceUI.Rect(_listContent, "Row " + e.Title);
		rectTransform.Layout(76f);
		Image image = HUDTheme.Img("Bg", rectTransform, HUDTheme.Panel, HUDTheme.SlotBg);
		image.rectTransform.Fill();
		Image image2 = HUDTheme.Img("Selected", rectTransform, HUDTheme.Frame, _accent);
		image2.rectTransform.Fill();
		image2.enabled = false;
		HUDTheme.Img("Rarity", rectTransform, null, HUDTheme.RarityColor(e.item.rarity)).rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(7f, 0f), new Vector2(3f, 46f));
		Image image3 = HUDTheme.Img("Icon Box", rectTransform, HUDTheme.Panel, new Color(0.035f, 0.045f, 0.068f));
		image3.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(58f, 58f));
		Image image4 = HUDTheme.Img("Icon", image3.transform, e.item.Icon, Color.white);
		image4.preserveAspect = true;
		image4.rectTransform.Fill(6f);
		Text text = DeviceUI.Text(rectTransform, e.Title, DeviceFonts.BodyBold, 22, HUDTheme.TextMain, TextAnchor.UpperLeft);
		text.rectTransform.FillParent(92f, 9f, 170f, 36f);
		Text text2 = DeviceUI.Text(rectTransform, "", DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.UpperLeft);
		text2.rectTransform.FillParent(92f, 41f, 170f, 4f);
		Text text3 = DeviceUI.Text(rectTransform, Bank.Format(ShopService.PriceOf(e)), DeviceFonts.Display, 18, _accent, TextAnchor.MiddleRight);
		text3.rectTransform.FillParent(0f, 0f, 22f);
		Text text4 = DeviceUI.Text(rectTransform, "", DeviceFonts.Display, 12, HUDTheme.TextDim, TextAnchor.UpperRight);
		text4.rectTransform.FillParent(0f, 8f, 22f, 44f);
		Image image5 = HUDTheme.Img("Lock", image3.transform, LockSprite, Color.white);
		image5.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-3f, 3f), new Vector2(20f, 22f));
		image5.raycastTarget = false;
		RowView view = new RowView
		{
			entry = e,
			frame = image2,
			icon = image4,
			lockIcon = image5,
			name = text,
			sub = text2,
			price = text3,
			lockText = text4
		};
		DeviceUI.Clickable(rectTransform, delegate
		{
			OnRowClicked(view);
		}, image, HUDTheme.SlotBg, HUDTheme.SlotBgHover);
		return view;
	}

	private void BuildDetail()
	{
		_detail = HUDTheme.Img("Details", _panel, HUDTheme.Panel, DetailBg).rectTransform.Place(TL, TL, new Vector2(772f, -162f), new Vector2(440f, 528f));
		HUDTheme.Img("Frame", _detail, HUDTheme.Frame, Color.white.WithAlpha(0.07f)).rectTransform.Fill();
		_detailEmpty = DeviceUI.Text(_detail, "Select an item", DeviceFonts.Body, 18, HUDTheme.TextDim, TextAnchor.MiddleCenter);
		_detailEmpty.rectTransform.FillParent();
		_detailBody = DeviceUI.Rect(_detail, "Body").FillParent().gameObject;
		Transform parent = _detailBody.transform;
		float num = 142f;
		float x = 440f - num - 20f;
		_dGlow = HUDTheme.Img("Glow", parent, HUDTheme.Glow, Color.white.WithAlpha(0.18f));
		_dGlow.rectTransform.Place(TL, Mid, new Vector2(72f, -72f), new Vector2(180f, 180f));
		Image image = HUDTheme.Img("Icon Box", parent, HUDTheme.Panel, new Color(0.03f, 0.04f, 0.06f));
		image.rectTransform.Place(TL, TL, new Vector2(20f, -20f), new Vector2(104f, 104f));
		_dIconFrame = HUDTheme.Img("Icon Frame", image.transform, HUDTheme.Frame, Color.white);
		_dIconFrame.rectTransform.Fill();
		_dIcon = HUDTheme.Img("Icon", image.transform, null, Color.white);
		_dIcon.preserveAspect = true;
		_dIcon.rectTransform.Fill(10f);
		_dLock = HUDTheme.Img("Lock", image.transform, LockSprite, HUDTheme.Hot);
		_dLock.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-6f, 6f), new Vector2(30f, 33f));
		_dLock.raycastTarget = false;
		_dName = DeviceUI.Text(parent, "", DeviceFonts.Display, 19, HUDTheme.TextMain, TextAnchor.UpperLeft, wrap: true);
		_dName.rectTransform.Place(TL, TL, new Vector2(num, -22f), new Vector2(x, 52f));
		_dRarity = DeviceUI.Text(parent, "", DeviceFonts.Display, 11, Color.white, TextAnchor.UpperLeft);
		_dRarity.rectTransform.Place(TL, TL, new Vector2(num, -80f), new Vector2(x, 18f));
		_dOwned = DeviceUI.Text(parent, "", DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.UpperLeft, wrap: true);
		_dOwned.rectTransform.Place(TL, TL, new Vector2(num, -100f), new Vector2(x, 40f));
		_dDesc = DeviceUI.Text(parent, "", DeviceFonts.Body, 18, new Color(0.84f, 0.89f, 0.94f), TextAnchor.UpperLeft, wrap: true);
		_dDesc.rectTransform.Place(TL, TL, new Vector2(20f, -144f), new Vector2(400f, 60f));
		_dStats = DeviceUI.Text(parent, "", DeviceFonts.Body, 16, new Color(0.62f, 0.72f, 0.8f), TextAnchor.UpperLeft, wrap: true);
		_dStats.lineSpacing = 1.05f;
		_dStats.rectTransform.Place(TL, TL, new Vector2(20f, -206f), new Vector2(400f, 110f));
		ButtonLook look = ButtonLook.Outline(_accent, DetailBg);
		DeviceUI.Text(parent, DeviceUI.Track("QUANTITY"), DeviceFonts.Display, 11, HUDTheme.TextDim).rectTransform.Place(BL, BL, new Vector2(20f, 170f), new Vector2(140f, 40f));
		((RectTransform)DeviceUI.Button(parent, "-", look, delegate
		{
			ChangeQty(-1);
		}, DeviceFonts.Display, 20, "Minus").transform).Place(BL, BL, new Vector2(150f, 170f), new Vector2(40f, 40f));
		_dQty = DeviceUI.Text(parent, "1", DeviceFonts.Display, 20, HUDTheme.TextMain, TextAnchor.MiddleCenter);
		_dQty.rectTransform.Place(BL, BL, new Vector2(192f, 170f), new Vector2(56f, 40f));
		((RectTransform)DeviceUI.Button(parent, "+", look, delegate
		{
			ChangeQty(1);
		}, DeviceFonts.Display, 20, "Plus").transform).Place(BL, BL, new Vector2(250f, 170f), new Vector2(40f, 40f));
		_dUnits = DeviceUI.Text(parent, "", DeviceFonts.Body, 16, HUDTheme.TextDim, TextAnchor.MiddleRight);
		_dUnits.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 170f), new Vector2(130f, 40f));
		HUDTheme.Img("Divider", parent, null, new Color(1f, 1f, 1f, 0.07f)).rectTransform.Place(BL, BL, new Vector2(20f, 160f), new Vector2(400f, 1f));
		DeviceUI.Text(parent, DeviceUI.Track("TOTAL"), DeviceFonts.Display, 12, HUDTheme.TextDim).rectTransform.Place(BL, BL, new Vector2(20f, 118f), new Vector2(140f, 38f));
		_dTotal = DeviceUI.Text(parent, "", DeviceFonts.Heavy, 26, _accent, TextAnchor.MiddleRight);
		_dTotal.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 118f), new Vector2(280f, 38f));
		_buy = DeviceUI.Button(parent, "", ButtonLook.Solid(_accent, Ink), OnBuyClicked, DeviceFonts.Display, 16, "Buy");
		((RectTransform)_buy.transform).Place(BL, BL, new Vector2(20f, 58f), new Vector2(400f, 52f));
		_buyLabel = _buy.GetComponentInChildren<Text>();
		_status = DeviceUI.Text(parent, "", DeviceFonts.Body, 16, HUDTheme.Heal, TextAnchor.MiddleCenter, wrap: true);
		_status.rectTransform.Place(BL, BL, new Vector2(20f, 6f), new Vector2(400f, 48f));
	}

	private void BuildFooter()
	{
		string text = HUDTheme.Hex(_accent);
		DeviceUI.Text(_panel, "<color=#" + text + ">CLICK</color>  select     <color=#" + text + ">SHIFT + CLICK</color>  quick buy     <color=#" + text + ">E</color> / <color=#" + text + ">ESC</color>  close", DeviceFonts.Body, 17, HUDTheme.TextDim).rectTransform.Place(BL, BL, new Vector2(28f, 6f), new Vector2(700f, 40f));
		DeviceUI.Text(_panel, "Paid from your VaultLine account  ·  items go straight to your inventory", DeviceFonts.Body, 16, HUDTheme.TextDim.WithAlpha(0.8f), TextAnchor.MiddleRight).rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 6f), new Vector2(520f, 40f));
	}

	private void SelectTab(ShopCatalog.ShopTab t)
	{
		_tab = t;
		foreach (TabView tab in _tabs)
		{
			bool flag = tab.tab == t;
			tab.label.color = (flag ? _accent : HUDTheme.TextDim);
			tab.underline.enabled = flag;
		}
		RebuildList();
	}

	private void RebuildList()
	{
		DeviceUI.Clear(_listContent);
		_rows.Clear();
		ShopCatalog.Entry entry = null;
		bool flag = false;
		foreach (ShopCatalog.Entry entry2 in _catalog.entries)
		{
			if (entry2 != null && !(entry2.item == null) && (_tab == ShopCatalog.ShopTab.All || ShopCatalog.Tab(entry2.item) == _tab))
			{
				_rows.Add(MakeRow(entry2));
				if (entry == null)
				{
					entry = entry2;
				}
				if (entry2 == _selected)
				{
					flag = true;
				}
			}
		}
		if (!flag)
		{
			Select(entry);
		}
		else
		{
			RefreshRows();
		}
		_scroll.verticalNormalizedPosition = 1f;
	}

	private void OnRowClicked(RowView row)
	{
		if (_selected != row.entry)
		{
			Select(row.entry);
		}
		if (ShiftHeld())
		{
			Buy(row.entry, 1);
		}
	}

	private void Select(ShopCatalog.Entry e)
	{
		if (e != _selected)
		{
			_status.text = "";
			_statusT = 0f;
		}
		_selected = e;
		_qty = 1;
		RefreshRows();
		RefreshDetail();
	}

	private void ChangeQty(int dir)
	{
		if (_selected != null)
		{
			_qty = Mathf.Clamp(_qty + dir * ((!ShiftHeld()) ? 1 : 10), 1, 99);
			RefreshDetail();
		}
	}

	private void OnBuyClicked()
	{
		if (_selected != null)
		{
			if (NetAccounts.EnsureSignedIn() == null)
			{
				OpenBankApp();
			}
			else
			{
				Buy(_selected, _qty);
			}
		}
	}

	private void Buy(ShopCatalog.Entry e, int qty)
	{
		if (NetAccounts.EnsureSignedIn() == null)
		{
			SetStatus("Sign in to VaultLine to pay (SIGN IN, top right).", HUDTheme.Hot);
			DeviceSounds.Deny();
			return;
		}
		if (ShopService.TryBuy(_inv, _catalog, e, qty, out var message))
		{
			SetStatus(message, HUDTheme.Heal);
			DeviceSounds.Cash();
			HUDAudio.Play(HUDAudio.Pickup, 0.6f, 1.15f);
			_punch = 1f;
		}
		else
		{
			SetStatus(message, HUDTheme.Hot);
			DeviceSounds.Deny();
		}
		RefreshHeader();
		RefreshRows();
		RefreshDetail();
	}

	private void SetStatus(string msg, Color color)
	{
		_status.text = msg;
		_status.color = color;
		_statusT = 5f;
	}

	private static bool ShiftHeld()
	{
		return Keyboard.current?.shiftKey.isPressed ?? false;
	}

	private void RefreshHeader()
	{
		NetAccount netAccount = NetAccounts.EnsureSignedIn();
		bool flag = netAccount != null;
		_account.text = DeviceUI.Track("VaultLine".ToUpperInvariant() + (flag ? ("  //  HSC ID " + netAccount.username.ToUpperInvariant()) : "  //  CONNECTING..."));
		_account.color = (flag ? HUDTheme.TextDim : HUDTheme.Hot);
		_balance.gameObject.SetActive(flag);
		_signIn.gameObject.SetActive(!flag);
		if (flag)
		{
			_balance.text = Bank.Format(netAccount.balance);
		}
	}

	private void RefreshRows()
	{
		NetAccount current = NetAccounts.Current;
		foreach (RowView row in _rows)
		{
			ShopCatalog.Entry entry = row.entry;
			int num = _inv.Count(entry.item);
			string arg = ((entry.amount > 1) ? (entry.amount + " per purchase") : "Single");
			int requiredLevel = entry.RequiredLevel;
			bool flag = ShopService.Locked(entry);
			row.sub.text = (flag ? $"Reach level {requiredLevel} to buy  ·  {arg}  ·  You have {num:N0}" : $"{TabName(entry.item)}  ·  {arg}  ·  You have {num:N0}");
			row.price.color = (flag ? HUDTheme.TextDim : ((current != null && current.balance < ShopService.PriceOf(entry)) ? HUDTheme.Hot : _accent));
			row.name.color = (flag ? HUDTheme.TextDim : HUDTheme.TextMain);
			row.icon.color = (flag ? new Color(1f, 1f, 1f, 0.38f) : Color.white);
			row.lockIcon.enabled = flag;
			row.lockIcon.color = HUDTheme.Hot;
			row.lockText.text = ((requiredLevel > 1) ? DeviceUI.Track((flag ? "LOCKED  LV " : "LV ") + requiredLevel) : "");
			row.lockText.color = (flag ? HUDTheme.Hot : HUDTheme.TextDim);
			row.frame.enabled = entry == _selected;
		}
	}

	private void RefreshDetail()
	{
		ShopCatalog.Entry selected = _selected;
		bool flag = selected != null && selected.item != null;
		_detailBody.SetActive(flag);
		_detailEmpty.gameObject.SetActive(!flag);
		if (flag)
		{
			ItemDefinition item = selected.item;
			Color color = HUDTheme.RarityColor(item.rarity);
			_dIcon.sprite = item.Icon;
			_dIconFrame.color = color.WithAlpha(0.8f);
			_dGlow.color = color.WithAlpha(0.22f);
			_dName.text = selected.Title.ToUpperInvariant();
			_dRarity.text = DeviceUI.Track(item.rarity.ToString().ToUpperInvariant() + "  " + TabName(item).ToUpperInvariant());
			_dRarity.color = color;
			int num = _inv.Count(item);
			int num2 = ShopService.SpaceFor(_inv, item);
			int requiredLevel = selected.RequiredLevel;
			bool flag2 = ShopService.Locked(selected);
			_dOwned.text = $"You have {num:N0}  ·  room for {num2:N0} more";
			if (requiredLevel > 1)
			{
				_dOwned.text += (flag2 ? $"\n<color=#{HUDTheme.Hex(HUDTheme.Hot)}>Locked: reach level {requiredLevel} (you're {ShopService.PlayerLevel})</color>" : $"\nUnlocked at level {requiredLevel}");
			}
			_dIcon.color = (flag2 ? new Color(1f, 1f, 1f, 0.38f) : Color.white);
			_dLock.enabled = flag2;
			_dDesc.text = (string.IsNullOrEmpty(item.description) ? "" : item.description);
			float num3 = (string.IsNullOrEmpty(_dDesc.text) ? 0f : (_dDesc.preferredHeight + 10f));
			StringBuilder stringBuilder = new StringBuilder();
			item.AppendStats(stringBuilder);
			_dStats.text = stringBuilder.ToString().TrimEnd();
			_dStats.rectTransform.anchoredPosition = new Vector2(20f, -144f - num3);
			int num4 = selected.amount * _qty;
			long num5 = ShopService.PriceOf(selected) * _qty;
			_dQty.text = _qty.ToString();
			_dUnits.text = ((selected.amount > 1 || _qty > 1) ? ("= " + num4.ToString("N0") + " items") : "");
			_dTotal.text = Bank.Format(num5);
			bool flag3 = (NetAccounts.LoggedIn ? ShopService.CheckBuy(_inv, selected, _qty) : null) == null;
			_dTotal.color = (flag3 ? _accent : HUDTheme.Hot);
			if (NetAccounts.EnsureSignedIn() == null)
			{
				_buyLabel.text = DeviceUI.Track("SIGN IN TO BUY");
			}
			else if (flag2)
			{
				_buyLabel.text = DeviceUI.Track("LOCKED  -  REACH LEVEL " + requiredLevel);
			}
			else if (!flag3)
			{
				_buyLabel.text = DeviceUI.Track((num5 > (NetAccounts.Current?.balance ?? 0)) ? "CAN'T AFFORD" : "NO ROOM");
			}
			else
			{
				_buyLabel.text = DeviceUI.Track("BUY") + "   " + Bank.Format(num5);
			}
			ButtonLook buttonLook = ((flag3 || NetAccounts.EnsureSignedIn() == null) ? ButtonLook.Solid(_accent, Ink) : ButtonLook.Outline(HUDTheme.Hot, DetailBg));
			_buy.colors = DeviceUI.Tints(buttonLook.bg, buttonLook.bgHover, buttonLook.bgPressed);
			_buyLabel.color = buttonLook.text;
		}
	}

	private static string TabName(ItemDefinition d)
	{
		return ShopCatalog.Tab(d) switch
		{
			ShopCatalog.ShopTab.Ammo => "Ammo", 
			ShopCatalog.ShopTab.Health => "Health", 
			ShopCatalog.ShopTab.Weapons => "Weapon", 
			ShopCatalog.ShopTab.Gear => "Gear", 
			ShopCatalog.ShopTab.Trinkets => "Trinket", 
			_ => "Item", 
		};
	}
}
