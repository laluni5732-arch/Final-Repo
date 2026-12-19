using System;
using System.Collections.Generic;
using System.Globalization;
using Devices;
using GameHUD;
using GameMenu;
using UnityEngine;
using UnityEngine.UI;

namespace Coop;

public class SocialPanel : MonoBehaviour, IMenuPanel
{
	public enum Tab
	{
		Friends,
		World,
		Direct
	}

	private static readonly string[] TabNames = new string[3] { "FRIENDS", "YOUR WORLD", "DIRECT CONNECT" };

	private static readonly Color Good = new Color(0.45f, 1f, 0.55f);

	private static string _joinAddress = "127.0.0.1";

	private Action _onClose;

	private CanvasGroup _group;

	private RectTransform _panel;

	private RectTransform _content;

	private ScrollRect _scroll;

	private Text _footer;

	private Text _steamChip;

	private readonly List<(Text label, Image underline)> _tabs = new List<(Text, Image)>();

	private Tab _tab;

	private bool _dirty;

	private float _fade;

	private float _nextRefresh;

	private static Color Bad => HUDTheme.Hot;

	public Tab StartTab { get; set; }

	public bool IsOpen { get; private set; }

	public static void AddToPauseMenu(PauseMenu menu)
	{
		SocialPanel panel = Create(menu.Root, menu.PanelClosed);
		menu.AddPanel(panel);
		menu.AddEntry("INVITE FRIENDS", "Steam friends join your world with their own hunter", delegate
		{
			panel.StartTab = Tab.Friends;
			menu.ShowPanel(panel);
		});
		menu.AddEntry("SOCIAL", "Who's in your world", delegate
		{
			panel.StartTab = Tab.World;
			menu.ShowPanel(panel);
		});
	}

	public static SocialPanel Create(Transform parent, Action onClose)
	{
		RectTransform rectTransform = DeviceUI.Rect(parent, "Social").FillParent();
		SocialPanel socialPanel = rectTransform.gameObject.AddComponent<SocialPanel>();
		socialPanel._onClose = onClose;
		socialPanel.Build();
		rectTransform.gameObject.SetActive(value: false);
		return socialPanel;
	}

	private void OnEnable()
	{
		CoopSession.Changed += MarkDirty;
		SteamService.FriendsChanged += MarkDirty;
	}

	private void OnDisable()
	{
		CoopSession.Changed -= MarkDirty;
		SteamService.FriendsChanged -= MarkDirty;
	}

	private void MarkDirty()
	{
		_dirty = true;
	}

	public void Open()
	{
		IsOpen = true;
		base.gameObject.SetActive(value: true);
		base.transform.SetAsLastSibling();
		_fade = 0f;
		_group.alpha = 0f;
		ShowTab(StartTab);
	}

	public void Close()
	{
		if (IsOpen)
		{
			IsOpen = false;
			base.gameObject.SetActive(value: false);
			_onClose?.Invoke();
		}
	}

	private void Update()
	{
		_fade = Mathf.MoveTowards(_fade, 1f, Time.unscaledDeltaTime * 8f);
		_group.alpha = _fade;
		_panel.localScale = Vector3.one * Mathf.Lerp(0.975f, 1f, 1f - (1f - _fade) * (1f - _fade));
		float unscaledTime = Time.unscaledTime;
		bool flag = _tab == Tab.Friends && unscaledTime >= _nextRefresh;
		if ((_dirty && unscaledTime >= _nextRefresh - 2.5f) || flag)
		{
			_dirty = false;
			if (_tab != Tab.Direct)
			{
				Rebuild();
			}
			else
			{
				UpdateChrome();
			}
		}
	}

	private void Build()
	{
		_group = base.gameObject.AddComponent<CanvasGroup>();
		DeviceUI.Img(base.transform, new Color(0f, 0.005f, 0.015f, 0.72f), null, "Dim", raycast: true).rectTransform.FillParent();
		_panel = DeviceUI.Panel(base.transform, MenuTheme.PanelBg, MenuTheme.Accent.Alpha(0.35f), "Panel", DeviceUI.Chamfer).rectTransform;
		_panel.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1180f, 820f));
		_panel.GetComponent<Image>().raycastTarget = true;
		DeviceUI.Text(_panel, DeviceUI.Track("HSC // CREW LINK"), MenuTheme.BodyBold, 16, MenuTheme.Accent, TextAnchor.UpperLeft).rectTransform.TopStrip(34f, 22f, 56f, 56f);
		Text text = DeviceUI.Text(_panel, "SOCIAL", MenuTheme.Title, 40, MenuTheme.Text, TextAnchor.UpperLeft);
		text.rectTransform.TopStrip(56f, 50f, 56f, 56f);
		DeviceUI.AddGlow(text, MenuTheme.Accent, 0.5f);
		_steamChip = DeviceUI.Text(_panel, "", MenuTheme.BodyBold, 19, MenuTheme.Dim, TextAnchor.UpperRight);
		_steamChip.rectTransform.TopStrip(74f, 26f, 56f, 56f);
		RectTransform rectTransform = DeviceUI.Rect(_panel, "Tabs").TopStrip(126f, 46f, 56f, 56f);
		DeviceUI.HStack(rectTransform, 8f);
		for (int i = 0; i < TabNames.Length; i++)
		{
			Tab t = (Tab)i;
			RectTransform rectTransform2 = DeviceUI.Rect(rectTransform, "Tab " + TabNames[i]);
			rectTransform2.Layout(-1f, -1f, 1f);
			Image image = DeviceUI.Img(rectTransform2, MenuTheme.Accent.Alpha(0f), null, "Hover");
			image.rectTransform.FillParent();
			Text text2 = DeviceUI.Text(rectTransform2, DeviceUI.Track(TabNames[i]), MenuTheme.Display, 15, MenuTheme.Dim, TextAnchor.MiddleCenter);
			text2.rectTransform.FillParent();
			Image image2 = DeviceUI.Img(rectTransform2, MenuTheme.Accent, null, "Underline");
			image2.rectTransform.anchorMin = new Vector2(0f, 0f);
			image2.rectTransform.anchorMax = new Vector2(1f, 0f);
			image2.rectTransform.pivot = new Vector2(0.5f, 0f);
			image2.rectTransform.sizeDelta = new Vector2(0f, 3f);
			DeviceUI.Clickable(rectTransform2, delegate
			{
				ShowTab(t);
			}, image, MenuTheme.Accent.Alpha(0f), MenuTheme.Accent.Alpha(0.08f));
			_tabs.Add((text2, image2));
		}
		DeviceUI.Img(_panel, MenuTheme.Accent.Alpha(0.18f), null, "Tab Line").rectTransform.TopStrip(172f, 1f, 56f, 56f);
		_scroll = DeviceUI.Scroll(_panel, out _content, 8f, new RectOffset(0, 8, 16, 16), MenuTheme.Accent.Alpha(0.6f), "Body");
		_scroll.GetComponent<RectTransform>().FillParent(56f, 178f, 44f, 104f);
		Image image3 = DeviceUI.Img(_panel, MenuTheme.Accent.Alpha(0.18f), null, "Footer Line");
		image3.rectTransform.anchorMin = new Vector2(0f, 0f);
		image3.rectTransform.anchorMax = new Vector2(1f, 0f);
		image3.rectTransform.offsetMin = new Vector2(56f, 96f);
		image3.rectTransform.offsetMax = new Vector2(-56f, 97f);
		_footer = DeviceUI.Text(_panel, "", MenuTheme.Body, 19, MenuTheme.Dim, TextAnchor.MiddleLeft, wrap: true, "Footer");
		_footer.rectTransform.anchorMin = new Vector2(0f, 0f);
		_footer.rectTransform.anchorMax = new Vector2(1f, 0f);
		_footer.rectTransform.offsetMin = new Vector2(56f, 30f);
		_footer.rectTransform.offsetMax = new Vector2(-300f, 80f);
		((RectTransform)DeviceUI.Button(_panel, DeviceUI.Track("BACK"), ButtonLook.Solid(MenuTheme.Accent, new Color(0.02f, 0.05f, 0.06f)), Close, MenuTheme.Display).transform).Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-56f, 32f), new Vector2(220f, 48f));
	}

	public void ShowTab(Tab tab)
	{
		_tab = tab;
		for (int i = 0; i < _tabs.Count; i++)
		{
			bool flag = i == (int)tab;
			_tabs[i].label.color = (flag ? MenuTheme.Accent : MenuTheme.Dim);
			_tabs[i].underline.enabled = flag;
		}
		Rebuild();
		_scroll.verticalNormalizedPosition = 1f;
	}

	private void Rebuild()
	{
		_nextRefresh = Time.unscaledTime + 3f;
		DeviceUI.Clear(_content);
		switch (_tab)
		{
		case Tab.Friends:
			BuildFriends();
			break;
		case Tab.World:
			BuildWorld();
			break;
		default:
			BuildDirect();
			break;
		}
		UpdateChrome();
	}

	private void UpdateChrome()
	{
		_steamChip.text = (SteamService.Ready ? ("STEAM  " + SteamService.MyName) : "STEAM OFFLINE");
		_steamChip.color = (SteamService.Ready ? Good : Bad);
		string text = CoopSession.State switch
		{
			CoopState.Hosting => "Hosting your world (" + CoopSession.TransportName + ")  //  " + CoopSession.Players.Count + "/" + 4 + " hunters", 
			CoopState.Connected => "In " + ((CoopSession.Host != null) ? CoopSession.Host.profile.DisplayName : "a friend") + "'s world (" + CoopSession.TransportName + ")", 
			CoopState.Joining => "Joining...", 
			_ => "Playing solo. Invite a friend to open your world.", 
		};
		_footer.text = text + (string.IsNullOrEmpty(CoopSession.LastError) ? "" : ("\n<color=#" + HUDTheme.Hex(Bad) + ">" + CoopSession.LastError + "</color>"));
	}

	private void BuildFriends()
	{
		CoopState state = CoopSession.State;
		bool flag = SteamService.Ready && state != CoopState.Connected && state != CoopState.Joining;
		if (!SteamService.Ready)
		{
			Card("STEAM ISN'T CONNECTED", SteamService.Status + "\nInvites and joining friends use Steam. You can still play together over your home network in DIRECT CONNECT.", Bad, ("DIRECT CONNECT", delegate
			{
				ShowTab(Tab.Direct);
			}, false));
		}
		else if (state == CoopState.Connected)
		{
			Card("YOU'RE IN A FRIEND'S WORLD", "Only the host can invite more hunters. You can still join other friends below (you'll leave this world).", MenuTheme.Accent);
		}
		else
		{
			string body = ((state == CoopState.Hosting) ? ("Your world is open (" + CoopSession.Players.Count + "/" + 4 + " hunters). Invite friends below: they get a Steam invite and join with their own hunter.") : "Invite a friend below and your world opens to them. They bring their own hunter (inventory, money, contracts) from their save.");
			List<(string, Action, bool)> list = new List<(string, Action, bool)>();
			if (state == CoopState.Hosting && SteamService.OverlayAvailable && SteamService.Lobby != 0L)
			{
				list.Add(("STEAM INVITE WINDOW", SteamService.OpenInviteOverlay, false));
			}
			if (state == CoopState.Offline)
			{
				list.Add(("OPEN MY WORLD", CoopSession.HostWithSteam, false));
			}
			Card("INVITE FRIENDS TO YOUR WORLD", body, MenuTheme.Accent, list.ToArray());
		}
		if (SteamService.Ready)
		{
			List<SteamFriend> list2 = SteamService.Friends();
			List<SteamFriend> list3 = list2.FindAll((SteamFriend f) => f.inThisGame);
			List<SteamFriend> list4 = list2.FindAll((SteamFriend f) => !f.inThisGame && f.online);
			List<SteamFriend> list5 = list2.FindAll((SteamFriend f) => !f.online);
			Header("IN THIS GAME  (" + list3.Count + ")");
			if (list3.Count == 0)
			{
				Note("None of your friends are playing right now.");
			}
			foreach (SteamFriend item in list3)
			{
				FriendRow(item, flag);
			}
			Header("ONLINE  (" + list4.Count + ")");
			if (list4.Count == 0)
			{
				Note("Nobody else is online.");
			}
			foreach (SteamFriend item2 in list4)
			{
				FriendRow(item2, flag);
			}
			Header("OFFLINE  (" + list5.Count + ")");
			int num = 0;
			foreach (SteamFriend item3 in list5)
			{
				if (num++ >= 25)
				{
					Note("...and " + (list5.Count - 25) + " more.");
					break;
				}
				FriendRow(item3, canInvite: false);
			}
		}
		List<RecentHunter> list6 = RecentHunters.Load();
		Header("RECENT HUNTERS  //  saved on your HSC account");
		if (NetAccounts.Current == null)
		{
			Note("Hunters you play with show up here once you're in the city.");
		}
		else if (list6.Count == 0)
		{
			Note("Hunters you play with show up here.");
		}
		foreach (RecentHunter h in list6)
		{
			string text = new DateTime(h.lastSeen).ToString("dd MMM yyyy", CultureInfo.InvariantCulture);
			Row(h.steamId, h.handle, "Steam: " + (string.IsNullOrEmpty(h.steamName) ? "-" : h.steamName) + "   //   last played " + text, MenuTheme.Dim, (flag && h.steamId != 0L) ? new(string, Action, bool)[1] { ("INVITE", delegate
			{
				CoopSession.InviteFriend(h.steamId);
			}, false) } : null);
		}
	}

	private void FriendRow(SteamFriend f, bool canInvite)
	{
		List<(string, Action, bool)> list = new List<(string, Action, bool)>();
		bool num = IsInSession(f.id);
		if (!num && f.inThisGame && f.joinLobby != 0L && f.joinLobby != SteamService.Lobby)
		{
			list.Add(("JOIN", delegate
			{
				CoopSession.JoinSteamLobby(f.joinLobby);
			}, true));
		}
		if (!num && canInvite && f.online)
		{
			list.Add(("INVITE", delegate
			{
				CoopSession.InviteFriend(f.id);
			}, false));
		}
		string text = f.status;
		if (num)
		{
			text += "   //   in this world";
		}
		Row(f.id, f.name, text, f.inThisGame ? Good : (f.online ? MenuTheme.Accent : MenuTheme.Faint), list.ToArray());
	}

	private static bool IsInSession(ulong steamId)
	{
		foreach (CoopPlayer player in CoopSession.Players)
		{
			if (!player.isLocal && player.profile.steamId == steamId && steamId != 0L)
			{
				return true;
			}
		}
		return false;
	}

	private void BuildWorld()
	{
		CoopState state = CoopSession.State;
		switch (state)
		{
		case CoopState.Offline:
			Card("YOUR WORLD IS CLOSED", "You're playing solo. Open your world so Steam friends can join (they can also use \"Join Game\" on your name in Steam), or host on your home network.", MenuTheme.Accent, ("OPEN TO STEAM FRIENDS", CoopSession.HostWithSteam, true), ("HOST ON LAN", delegate
			{
				ShowTab(Tab.Direct);
			}, false));
			break;
		case CoopState.Hosting:
			Card("YOUR WORLD IS OPEN", "Hunters who join play in your game. Contracts are crew contracts: whoever accepts one, everyone here holds it, and when anyone turns the body in at a police station every hunter is paid the full reward. Bosses get tougher with every hunter who joins. Everyone keeps their own character and money, saved to their own game.", Good, ("INVITE FRIENDS", delegate
			{
				ShowTab(Tab.Friends);
			}, true), ("CLOSE MY WORLD", CoopSession.Leave, false));
			break;
		case CoopState.Connected:
			Card("YOU'RE IN " + ((CoopSession.Host != null) ? (CoopSession.Host.profile.DisplayName.ToUpperInvariant() + "'S") : "A FRIEND'S") + " WORLD", "You're playing in their game: every contract accepted here is on your ledger too, and you get paid when anyone turns the body in at a police station. Your own open contracts were posted to the crew. Your hunter, inventory and money stay yours. Leave any time to go back to your own world.", Good, ("LEAVE WORLD", CoopSession.Leave, false));
			break;
		default:
			Card("JOINING...", "Connecting to your friend's world.", MenuTheme.Accent, ("CANCEL", CoopSession.Leave, false));
			break;
		}
		if (state != CoopState.Hosting && state != CoopState.Connected)
		{
			return;
		}
		int count = CoopSession.Players.Count;
		Header("HUNTERS IN THIS WORLD  (" + count + "/" + 4 + ")" + ((count > 1) ? ("  //  BOSSES SCALED FOR " + count + " HUNTERS") : "  //  BOSSES AT NORMAL STRENGTH"));
		foreach (CoopPlayer p in CoopSession.Players)
		{
			string text = (p.isHost ? "HOST" : "GUEST") + (p.isLocal ? "  //  YOU" : "");
			string sub = "Steam: " + (string.IsNullOrEmpty(p.profile.steamName) ? "-" : p.profile.steamName) + "   //   " + text;
			(string, Action, bool)[] buttons = ((CoopSession.IsHost && !p.isLocal) ? new(string, Action, bool)[1] { ("KICK", delegate
			{
				CoopSession.Kick(p.id);
			}, false) } : null);
			Row(p.profile.steamId, p.profile.DisplayName, sub, p.Color, buttons);
		}
	}

	private void BuildDirect()
	{
		Card("PLAY ON YOUR HOME NETWORK", "Host and join without Steam: over the same Wi-Fi / LAN, or with two copies of the game on this PC (Steam can't connect a PC to itself, so this is the way to test co-op alone). Your PC's firewall may ask to allow the game the first time you host.", MenuTheme.Accent);
		Header("HOST");
		if (CoopSession.State == CoopState.Hosting)
		{
			Note("Hosting on " + CoopSession.TransportName + ". Friends join with that address.");
		}
		else
		{
			Note("Your address on this network: " + DirectTransport.LocalAddress() + "   //   port " + CoopSession.DirectPort);
			ButtonRow(("HOST ON LAN", delegate
			{
				if (CoopSession.State != CoopState.Offline)
				{
					CoopSession.Leave();
				}
				CoopSession.HostDirect();
				Rebuild();
			}, true));
		}
		Header("JOIN");
		Note("Address of the host (\"127.0.0.1\" = a copy of the game on this PC). Add :port if it isn't " + 7777 + ".");
		RectTransform rectTransform = DeviceUI.Rect(_content, "Join Row");
		rectTransform.Layout(52f);
		DeviceUI.HStack(rectTransform, 16f);
		InputField inputField = DeviceUI.Input(rectTransform, "127.0.0.1", InputLook.Default(MenuTheme.Accent), password: false, 22, 64);
		inputField.text = _joinAddress;
		inputField.onValueChanged.AddListener(delegate(string v)
		{
			_joinAddress = v;
		});
		inputField.Layout(-1f, 520f);
		DeviceUI.Button(rectTransform, DeviceUI.Track("JOIN"), ButtonLook.Solid(MenuTheme.Accent, new Color(0.02f, 0.05f, 0.06f)), delegate
		{
			ParseAddress(_joinAddress, out var host, out var port);
			CoopSession.JoinDirect(host, port);
			ShowTab(Tab.World);
		}, MenuTheme.Display).Layout(-1f, 200f);
	}

	private static void ParseAddress(string text, out string host, out int port)
	{
		host = (text ?? "").Trim();
		port = 0;
		int num = host.LastIndexOf(':');
		if (num > 0 && int.TryParse(host.Substring(num + 1), out var result))
		{
			port = result;
			host = host.Substring(0, num);
		}
		if (host.Length == 0)
		{
			host = "127.0.0.1";
		}
	}

	private void Header(string text)
	{
		RectTransform rectTransform = DeviceUI.Rect(_content, "Header");
		rectTransform.Layout(48f);
		DeviceUI.Text(rectTransform, DeviceUI.Track(text), MenuTheme.Display, 13, MenuTheme.Accent, TextAnchor.LowerLeft).rectTransform.FillParent(8f, 0f, 8f, 8f);
	}

	private void Note(string text)
	{
		Text text2 = DeviceUI.Text(_content, text, MenuTheme.Body, 20, MenuTheme.Dim, TextAnchor.UpperLeft, wrap: true, "Note");
		text2.Layout();
		text2.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
	}

	private void Card(string title, string body, Color accent, params (string label, Action action, bool primary)[] buttons)
	{
		Image image = DeviceUI.Panel(_content, new Color(0.03f, 0.05f, 0.07f, 1f), accent.Alpha(0.45f), "Card");
		DeviceUI.VStack(image, 8f, new RectOffset(28, 28, 20, 22)).childForceExpandWidth = true;
		DeviceUI.FitHeight(image);
		DeviceUI.Text(image.transform, title, MenuTheme.Display, 22, accent, TextAnchor.UpperLeft, wrap: true, "Title").Layout();
		DeviceUI.Text(image.transform, body, MenuTheme.Body, 21, MenuTheme.Text, TextAnchor.UpperLeft, wrap: true, "Body").Layout();
		if (buttons != null && buttons.Length != 0)
		{
			RectTransform rectTransform = DeviceUI.Rect(image.transform, "Buttons");
			rectTransform.Layout(50f);
			DeviceUI.HStack(rectTransform, 12f);
			for (int i = 0; i < buttons.Length; i++)
			{
				var (label, action, primary) = buttons[i];
				MakeButton(rectTransform, label, action, primary, accent);
			}
		}
	}

	private void ButtonRow(params (string label, Action action, bool primary)[] buttons)
	{
		RectTransform rectTransform = DeviceUI.Rect(_content, "Buttons");
		rectTransform.Layout(52f);
		DeviceUI.HStack(rectTransform, 12f);
		for (int i = 0; i < buttons.Length; i++)
		{
			var (label, action, primary) = buttons[i];
			MakeButton(rectTransform, label, action, primary, MenuTheme.Accent);
		}
	}

	private void MakeButton(RectTransform row, string label, Action action, bool primary, Color accent)
	{
		ButtonLook look = (primary ? ButtonLook.Solid(accent, new Color(0.02f, 0.05f, 0.06f)) : ButtonLook.Outline(accent, new Color(0.03f, 0.06f, 0.08f)));
		DeviceUI.Button(row, DeviceUI.Track(label), look, delegate
		{
			action?.Invoke();
			_dirty = true;
		}, MenuTheme.Display, 13).Layout(-1f, Mathf.Max(150f, (float)label.Length * 17f + 60f));
	}

	private void Row(ulong steamId, string title, string sub, Color accent, (string label, Action action, bool primary)[] buttons)
	{
		RectTransform rectTransform = DeviceUI.Rect(_content, "Row " + title);
		rectTransform.Layout(76f);
		DeviceUI.Img(rectTransform, MenuTheme.RowBg, null, "Bg", raycast: true).rectTransform.FillParent();
		Image image = DeviceUI.Img(rectTransform, accent, null, "Bar");
		image.rectTransform.anchorMin = new Vector2(0f, 0.15f);
		image.rectTransform.anchorMax = new Vector2(0f, 0.85f);
		image.rectTransform.pivot = new Vector2(0f, 0.5f);
		image.rectTransform.sizeDelta = new Vector2(3f, 0f);
		RectTransform rectTransform2 = DeviceUI.Rect(rectTransform, "Avatar");
		rectTransform2.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(52f, 52f));
		Texture2D texture2D = SteamService.Avatar(steamId);
		if (texture2D != null)
		{
			RawImage rawImage = rectTransform2.gameObject.AddComponent<RawImage>();
			rawImage.texture = texture2D;
			rawImage.raycastTarget = false;
		}
		else
		{
			DeviceUI.Img(rectTransform2, accent.Alpha(0.25f), DeviceUI.Circle, "Circle").rectTransform.FillParent();
			DeviceUI.Text(rectTransform2, string.IsNullOrEmpty(title) ? "?" : title.Substring(0, 1).ToUpperInvariant(), MenuTheme.Display, 24, accent, TextAnchor.MiddleCenter).rectTransform.FillParent();
		}
		float num = 0f;
		RectTransform rectTransform3 = DeviceUI.Rect(rectTransform, "Buttons");
		rectTransform3.anchorMin = new Vector2(1f, 0.5f);
		rectTransform3.anchorMax = new Vector2(1f, 0.5f);
		rectTransform3.pivot = new Vector2(1f, 0.5f);
		rectTransform3.anchoredPosition = new Vector2(-16f, 0f);
		DeviceUI.HStack(rectTransform3, 10f, null, TextAnchor.MiddleRight).childForceExpandHeight = true;
		if (buttons != null)
		{
			for (int i = 0; i < buttons.Length; i++)
			{
				var (text, action, flag) = buttons[i];
				MakeButton(rectTransform3, text, action, flag, flag ? Good : MenuTheme.Accent);
				num += Mathf.Max(150f, (float)text.Length * 17f + 60f) + 10f;
			}
		}
		rectTransform3.sizeDelta = new Vector2(num, 44f);
		DeviceUI.Text(rectTransform, title, MenuTheme.BodyBold, 25, MenuTheme.Text, TextAnchor.LowerLeft, wrap: false, "Name").rectTransform.FillParent(86f, 8f, num + 24f, 38f);
		DeviceUI.Text(rectTransform, sub, MenuTheme.Body, 18, MenuTheme.Dim, TextAnchor.UpperLeft, wrap: false, "Details").rectTransform.FillParent(87f, 40f, num + 24f, 6f);
	}
}
