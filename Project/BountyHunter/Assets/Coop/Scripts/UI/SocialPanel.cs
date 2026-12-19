using System;
using System.Collections.Generic;
using System.Globalization;
using Devices;
using GameHUD;
using GameMenu;
using UnityEngine;
using UnityEngine.UI;

namespace Coop
{
    /// <summary>
    /// The Social tab (pause menu ▸ INVITE FRIENDS / SOCIAL):
    /// - FRIENDS: your Steam friends; invite them into your world or join theirs; hunters you've played with
    ///   (remembered on your HSC account, whose ID is your Steam ID).
    /// - YOUR WORLD: who's here, open / close your world, kick, leave.
    /// - DIRECT CONNECT: host / join over your local network or on this PC (testing without Steam).
    /// </summary>
    public class SocialPanel : MonoBehaviour, IMenuPanel
    {
        public enum Tab { Friends, World, Direct }
        static readonly string[] TabNames = { "FRIENDS", "YOUR WORLD", "DIRECT CONNECT" };

        static readonly Color Good = new Color(0.45f, 1f, 0.55f);
        static Color Bad => HUDTheme.Hot;
        static string _joinAddress = "127.0.0.1";

        Action _onClose;
        CanvasGroup _group;
        RectTransform _panel, _content;
        ScrollRect _scroll;
        Text _footer, _steamChip;
        readonly List<(Text label, Image underline)> _tabs = new List<(Text, Image)>();
        Tab _tab;
        bool _dirty;
        float _fade, _nextRefresh;

        /// <summary>Which tab <see cref="Open"/> shows.</summary>
        public Tab StartTab { get; set; }
        public bool IsOpen { get; private set; }

        /// <summary>Adds INVITE FRIENDS and SOCIAL to the pause menu (hooked to <see cref="PauseMenu.Building"/>).</summary>
        public static void AddToPauseMenu(PauseMenu menu)
        {
            var panel = Create(menu.Root, menu.PanelClosed);
            menu.AddPanel(panel);
            menu.AddEntry("INVITE FRIENDS", "Steam friends join your world with their own hunter", () => { panel.StartTab = Tab.Friends; menu.ShowPanel(panel); });
            menu.AddEntry("SOCIAL", "Who's in your world", () => { panel.StartTab = Tab.World; menu.ShowPanel(panel); });
        }

        public static SocialPanel Create(Transform parent, Action onClose)
        {
            var rt = DeviceUI.Rect(parent, "Social").FillParent();
            var p = rt.gameObject.AddComponent<SocialPanel>();
            p._onClose = onClose;
            p.Build();
            rt.gameObject.SetActive(false);
            return p;
        }

        void OnEnable()
        {
            CoopSession.Changed += MarkDirty;
            SteamService.FriendsChanged += MarkDirty;
        }

        void OnDisable()
        {
            CoopSession.Changed -= MarkDirty;
            SteamService.FriendsChanged -= MarkDirty;
        }

        void MarkDirty() => _dirty = true;

        public void Open()
        {
            IsOpen = true;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            _fade = 0f;
            _group.alpha = 0f;
            ShowTab(StartTab);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            gameObject.SetActive(false);
            _onClose?.Invoke();
        }

        void Update()
        {
            _fade = Mathf.MoveTowards(_fade, 1f, Time.unscaledDeltaTime * 8f);
            _group.alpha = _fade;
            _panel.localScale = Vector3.one * Mathf.Lerp(0.975f, 1f, 1f - (1f - _fade) * (1f - _fade));

            // Friends' status changes all the time: refresh now and then, and soon after something happens.
            float now = Time.unscaledTime;
            bool periodic = _tab == Tab.Friends && now >= _nextRefresh;
            if ((_dirty && now >= _nextRefresh - 2.5f) || periodic)
            {
                _dirty = false;
                if (_tab != Tab.Direct) Rebuild();
                else UpdateChrome();
            }
        }

        // ================================================================== layout

        void Build()
        {
            _group = gameObject.AddComponent<CanvasGroup>();
            var dim = DeviceUI.Img(transform, new Color(0f, 0.005f, 0.015f, 0.72f), null, "Dim", raycast: true);
            dim.rectTransform.FillParent();

            _panel = DeviceUI.Panel(transform, MenuTheme.PanelBg, MenuTheme.Accent.Alpha(0.35f), "Panel", DeviceUI.Chamfer).rectTransform;
            _panel.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1180f, 820f));
            _panel.GetComponent<Image>().raycastTarget = true;

            var kicker = DeviceUI.Text(_panel, DeviceUI.Track("HSC // CREW LINK"), MenuTheme.BodyBold, 16, MenuTheme.Accent, TextAnchor.UpperLeft);
            kicker.rectTransform.TopStrip(34f, 22f, 56f, 56f);
            var title = DeviceUI.Text(_panel, "SOCIAL", MenuTheme.Title, 40, MenuTheme.Text, TextAnchor.UpperLeft);
            title.rectTransform.TopStrip(56f, 50f, 56f, 56f);
            DeviceUI.AddGlow(title, MenuTheme.Accent, 0.5f);
            _steamChip = DeviceUI.Text(_panel, "", MenuTheme.BodyBold, 19, MenuTheme.Dim, TextAnchor.UpperRight);
            _steamChip.rectTransform.TopStrip(74f, 26f, 56f, 56f);

            var tabRow = DeviceUI.Rect(_panel, "Tabs").TopStrip(126f, 46f, 56f, 56f);
            DeviceUI.HStack(tabRow, 8f);
            for (int i = 0; i < TabNames.Length; i++)
            {
                var t = (Tab)i;
                var tab = DeviceUI.Rect(tabRow, "Tab " + TabNames[i]);
                tab.Layout(-1f, -1f, 1f);
                var bg = DeviceUI.Img(tab, MenuTheme.Accent.Alpha(0f), null, "Hover");
                bg.rectTransform.FillParent();
                var label = DeviceUI.Text(tab, DeviceUI.Track(TabNames[i]), MenuTheme.Display, 15, MenuTheme.Dim, TextAnchor.MiddleCenter);
                label.rectTransform.FillParent();
                var underline = DeviceUI.Img(tab, MenuTheme.Accent, null, "Underline");
                underline.rectTransform.anchorMin = new Vector2(0f, 0f);
                underline.rectTransform.anchorMax = new Vector2(1f, 0f);
                underline.rectTransform.pivot = new Vector2(0.5f, 0f);
                underline.rectTransform.sizeDelta = new Vector2(0f, 3f);
                DeviceUI.Clickable(tab, () => ShowTab(t), bg, MenuTheme.Accent.Alpha(0f), MenuTheme.Accent.Alpha(0.08f));
                _tabs.Add((label, underline));
            }
            var tabLine = DeviceUI.Img(_panel, MenuTheme.Accent.Alpha(0.18f), null, "Tab Line");
            tabLine.rectTransform.TopStrip(172f, 1f, 56f, 56f);

            _scroll = DeviceUI.Scroll(_panel, out _content, 8f, new RectOffset(0, 8, 16, 16), MenuTheme.Accent.Alpha(0.6f), "Body");
            _scroll.GetComponent<RectTransform>().FillParent(56f, 178f, 44f, 104f);

            var line = DeviceUI.Img(_panel, MenuTheme.Accent.Alpha(0.18f), null, "Footer Line");
            line.rectTransform.anchorMin = new Vector2(0f, 0f);
            line.rectTransform.anchorMax = new Vector2(1f, 0f);
            line.rectTransform.offsetMin = new Vector2(56f, 96f);
            line.rectTransform.offsetMax = new Vector2(-56f, 97f);

            _footer = DeviceUI.Text(_panel, "", MenuTheme.Body, 19, MenuTheme.Dim, TextAnchor.MiddleLeft, true, "Footer");
            _footer.rectTransform.anchorMin = new Vector2(0f, 0f);
            _footer.rectTransform.anchorMax = new Vector2(1f, 0f);
            _footer.rectTransform.offsetMin = new Vector2(56f, 30f);
            _footer.rectTransform.offsetMax = new Vector2(-300f, 80f);

            var back = DeviceUI.Button(_panel, DeviceUI.Track("BACK"), ButtonLook.Solid(MenuTheme.Accent, new Color(0.02f, 0.05f, 0.06f)), Close, MenuTheme.Display, 15);
            ((RectTransform)back.transform).Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-56f, 32f), new Vector2(220f, 48f));
        }

        public void ShowTab(Tab tab)
        {
            _tab = tab;
            for (int i = 0; i < _tabs.Count; i++)
            {
                bool on = i == (int)tab;
                _tabs[i].label.color = on ? MenuTheme.Accent : MenuTheme.Dim;
                _tabs[i].underline.enabled = on;
            }
            Rebuild();
            _scroll.verticalNormalizedPosition = 1f;
        }

        void Rebuild()
        {
            _nextRefresh = Time.unscaledTime + 3f;
            DeviceUI.Clear(_content);
            switch (_tab)
            {
                case Tab.Friends: BuildFriends(); break;
                case Tab.World: BuildWorld(); break;
                default: BuildDirect(); break;
            }
            UpdateChrome();
        }

        void UpdateChrome()
        {
            _steamChip.text = SteamService.Ready ? "STEAM  " + SteamService.MyName : "STEAM OFFLINE";
            _steamChip.color = SteamService.Ready ? Good : Bad;
            string state = CoopSession.State switch
            {
                CoopState.Hosting => "Hosting your world (" + CoopSession.TransportName + ")  //  " + CoopSession.Players.Count + "/" + CoopSession.MaxPlayers + " hunters",
                CoopState.Connected => "In " + (CoopSession.Host != null ? CoopSession.Host.profile.DisplayName : "a friend") + "'s world (" + CoopSession.TransportName + ")",
                CoopState.Joining => "Joining...",
                _ => "Playing solo. Invite a friend to open your world.",
            };
            _footer.text = state + (string.IsNullOrEmpty(CoopSession.LastError) ? "" : "\n<color=#" + HUDTheme.Hex(Bad) + ">" + CoopSession.LastError + "</color>");
        }

        // ================================================================== tabs

        void BuildFriends()
        {
            var state = CoopSession.State;
            bool canInvite = SteamService.Ready && state != CoopState.Connected && state != CoopState.Joining;

            if (!SteamService.Ready)
            {
                Card("STEAM ISN'T CONNECTED", SteamService.Status +
                     "\nInvites and joining friends use Steam. You can still play together over your home network in DIRECT CONNECT.", Bad,
                     ("DIRECT CONNECT", () => ShowTab(Tab.Direct), false));
            }
            else if (state == CoopState.Connected)
                Card("YOU'RE IN A FRIEND'S WORLD", "Only the host can invite more hunters. You can still join other friends below (you'll leave this world).", MenuTheme.Accent);
            else
            {
                string text = state == CoopState.Hosting
                    ? "Your world is open (" + CoopSession.Players.Count + "/" + CoopSession.MaxPlayers + " hunters). Invite friends below: they get a Steam invite and join with their own hunter."
                    : "Invite a friend below and your world opens to them. They bring their own hunter (inventory, money, contracts) from their save.";
                var buttons = new List<(string, Action, bool)>();
                if (state == CoopState.Hosting && SteamService.OverlayAvailable && SteamService.Lobby != 0)
                    buttons.Add(("STEAM INVITE WINDOW", SteamService.OpenInviteOverlay, false));
                if (state == CoopState.Offline)
                    buttons.Add(("OPEN MY WORLD", CoopSession.HostWithSteam, false));
                Card("INVITE FRIENDS TO YOUR WORLD", text, MenuTheme.Accent, buttons.ToArray());
            }

            if (SteamService.Ready)
            {
                var friends = SteamService.Friends();
                var inGame = friends.FindAll(f => f.inThisGame);
                var online = friends.FindAll(f => !f.inThisGame && f.online);
                var offline = friends.FindAll(f => !f.online);

                Header("IN THIS GAME  (" + inGame.Count + ")");
                if (inGame.Count == 0) Note("None of your friends are playing right now.");
                foreach (var f in inGame) FriendRow(f, canInvite);

                Header("ONLINE  (" + online.Count + ")");
                if (online.Count == 0) Note("Nobody else is online.");
                foreach (var f in online) FriendRow(f, canInvite);

                Header("OFFLINE  (" + offline.Count + ")");
                int shown = 0;
                foreach (var f in offline)
                {
                    if (shown++ >= 25) { Note("...and " + (offline.Count - 25) + " more."); break; }
                    FriendRow(f, false);
                }
            }

            var recent = RecentHunters.Load();
            Header("RECENT HUNTERS  //  saved on your HSC account");
            if (NetAccounts.Current == null) Note("Hunters you play with show up here once you're in the city.");
            else if (recent.Count == 0) Note("Hunters you play with show up here.");
            foreach (var h in recent)
            {
                string when = new DateTime(h.lastSeen).ToString("dd MMM yyyy", CultureInfo.InvariantCulture);
                Row(h.steamId, h.handle, "Steam: " + (string.IsNullOrEmpty(h.steamName) ? "-" : h.steamName) + "   //   last played " + when,
                    MenuTheme.Dim, canInvite && h.steamId != 0 ? new[] { ("INVITE", (Action)(() => CoopSession.InviteFriend(h.steamId)), false) } : null);
            }
        }

        void FriendRow(SteamFriend f, bool canInvite)
        {
            var buttons = new List<(string, Action, bool)>();
            bool alreadyHere = IsInSession(f.id);
            if (!alreadyHere && f.inThisGame && f.joinLobby != 0 && f.joinLobby != SteamService.Lobby)
                buttons.Add(("JOIN", () => CoopSession.JoinSteamLobby(f.joinLobby), true));
            if (!alreadyHere && canInvite && f.online)
                buttons.Add(("INVITE", () => CoopSession.InviteFriend(f.id), false));
            string sub = f.status;
            if (alreadyHere) sub += "   //   in this world";
            Row(f.id, f.name, sub, f.inThisGame ? Good : f.online ? MenuTheme.Accent : MenuTheme.Faint, buttons.ToArray());
        }

        static bool IsInSession(ulong steamId)
        {
            foreach (var p in CoopSession.Players) if (!p.isLocal && p.profile.steamId == steamId && steamId != 0) return true;
            return false;
        }

        void BuildWorld()
        {
            var state = CoopSession.State;
            switch (state)
            {
                case CoopState.Offline:
                    Card("YOUR WORLD IS CLOSED", "You're playing solo. Open your world so Steam friends can join (they can also use \"Join Game\" on your name in Steam), or host on your home network.",
                         MenuTheme.Accent, ("OPEN TO STEAM FRIENDS", CoopSession.HostWithSteam, true), ("HOST ON LAN", () => ShowTab(Tab.Direct), false));
                    break;
                case CoopState.Hosting:
                    Card("YOUR WORLD IS OPEN", "Hunters who join play in your game and on your story: your next mission is theirs too, and it moves on when you do it together. " +
                         "Contracts are crew contracts: whoever accepts one, everyone here holds it, " +
                         "and when anyone turns the body in at a police station every hunter is paid the full reward. Bosses get tougher with every hunter who joins. " +
                         "Everyone keeps their own character and money, saved to their own game.",
                         Good, ("INVITE FRIENDS", () => ShowTab(Tab.Friends), true), ("CLOSE MY WORLD", CoopSession.Leave, false));
                    break;
                case CoopState.Connected:
                    Card("YOU'RE IN " + (CoopSession.Host != null ? CoopSession.Host.profile.DisplayName.ToUpperInvariant() + "'S" : "A FRIEND'S") + " WORLD",
                         "You're playing in their game, on their story: their mission is yours while you're here, and every contract accepted here is on your ledger too " +
                         "(you get paid when anyone turns the body in at a police station). Districts they can enter are open to you. " +
                         "Your own missions and contracts wait at home, exactly as you left them. Everything you earn or buy here (money, XP, guns, cars) is yours to keep. " +
                         "Leave any time to go back to your own world.",
                         Good, ("LEAVE WORLD", CoopSession.Leave, false));
                    break;
                default:
                    Card("JOINING...", "Connecting to your friend's world.", MenuTheme.Accent, ("CANCEL", CoopSession.Leave, false));
                    break;
            }

            if (state == CoopState.Hosting || state == CoopState.Connected)
            {
                int n = CoopSession.Players.Count;
                Header("HUNTERS IN THIS WORLD  (" + n + "/" + CoopSession.MaxPlayers + ")" +
                       (n > 1 ? "  //  BOSSES SCALED FOR " + n + " HUNTERS" : "  //  BOSSES AT NORMAL STRENGTH"));
                foreach (var p in CoopSession.Players)
                {
                    string role = (p.isHost ? "HOST" : "GUEST") + (p.isLocal ? "  //  YOU" : "");
                    string sub = "Steam: " + (string.IsNullOrEmpty(p.profile.steamName) ? "-" : p.profile.steamName) + "   //   " + role;
                    var buttons = CoopSession.IsHost && !p.isLocal ? new[] { ("KICK", (Action)(() => CoopSession.Kick(p.id)), false) } : null;
                    Row(p.profile.steamId, p.profile.DisplayName, sub, p.Color, buttons);
                }
            }
        }

        void BuildDirect()
        {
            Card("PLAY ON YOUR HOME NETWORK", "Host and join without Steam: over the same Wi-Fi / LAN, or with two copies of the game on this PC " +
                 "(Steam can't connect a PC to itself, so this is the way to test co-op alone). Your PC's firewall may ask to allow the game the first time you host.",
                 MenuTheme.Accent);

            Header("HOST");
            if (CoopSession.State == CoopState.Hosting)
                Note("Hosting on " + CoopSession.TransportName + ". Friends join with that address.");
            else
            {
                Note("Your address on this network: " + DirectTransport.LocalAddress() + "   //   port " + CoopSession.DirectPort);
                ButtonRow(("HOST ON LAN", () => { if (CoopSession.State != CoopState.Offline) CoopSession.Leave(); CoopSession.HostDirect(); Rebuild(); }, true));
            }

            Header("JOIN");
            Note("Address of the host (\"127.0.0.1\" = a copy of the game on this PC). Add :port if it isn't " + DirectTransport.DefaultPort + ".");
            var row = DeviceUI.Rect(_content, "Join Row");
            row.Layout(52f);
            DeviceUI.HStack(row, 16f);
            var input = DeviceUI.Input(row, "127.0.0.1", InputLook.Default(MenuTheme.Accent), false, 22, 64);
            input.text = _joinAddress;
            input.onValueChanged.AddListener(v => _joinAddress = v);
            input.Layout(-1f, 520f);
            var join = DeviceUI.Button(row, DeviceUI.Track("JOIN"), ButtonLook.Solid(MenuTheme.Accent, new Color(0.02f, 0.05f, 0.06f)), () =>
            {
                ParseAddress(_joinAddress, out var host, out int port);
                CoopSession.JoinDirect(host, port);
                ShowTab(Tab.World);
            }, MenuTheme.Display, 15);
            join.Layout(-1f, 200f);
        }

        static void ParseAddress(string text, out string host, out int port)
        {
            host = (text ?? "").Trim();
            port = 0;
            int colon = host.LastIndexOf(':');
            if (colon > 0 && int.TryParse(host.Substring(colon + 1), out int p)) { port = p; host = host.Substring(0, colon); }
            if (host.Length == 0) host = "127.0.0.1";
        }

        // ================================================================== building blocks

        void Header(string text)
        {
            var rt = DeviceUI.Rect(_content, "Header");
            rt.Layout(48f);
            var t = DeviceUI.Text(rt, DeviceUI.Track(text), MenuTheme.Display, 13, MenuTheme.Accent, TextAnchor.LowerLeft);
            t.rectTransform.FillParent(8f, 0f, 8f, 8f);
        }

        void Note(string text)
        {
            var t = DeviceUI.Text(_content, text, MenuTheme.Body, 20, MenuTheme.Dim, TextAnchor.UpperLeft, true, "Note");
            t.Layout(-1f);
            var fitter = t.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        void Card(string title, string body, Color accent, params (string label, Action action, bool primary)[] buttons)
        {
            var card = DeviceUI.Panel(_content, new Color(0.03f, 0.05f, 0.07f, 1f), accent.Alpha(0.45f), "Card");
            var v = DeviceUI.VStack(card, 8f, new RectOffset(28, 28, 20, 22));
            v.childForceExpandWidth = true;
            DeviceUI.FitHeight(card);
            var t = DeviceUI.Text(card.transform, title, MenuTheme.Display, 22, accent, TextAnchor.UpperLeft, true, "Title");
            t.Layout(-1f);
            var b = DeviceUI.Text(card.transform, body, MenuTheme.Body, 21, MenuTheme.Text, TextAnchor.UpperLeft, true, "Body");
            b.Layout(-1f);
            if (buttons != null && buttons.Length > 0)
            {
                var row = DeviceUI.Rect(card.transform, "Buttons");
                row.Layout(50f);
                DeviceUI.HStack(row, 12f);
                foreach (var (label, action, primary) in buttons) MakeButton(row, label, action, primary, accent);
            }
        }

        void ButtonRow(params (string label, Action action, bool primary)[] buttons)
        {
            var row = DeviceUI.Rect(_content, "Buttons");
            row.Layout(52f);
            DeviceUI.HStack(row, 12f);
            foreach (var (label, action, primary) in buttons) MakeButton(row, label, action, primary, MenuTheme.Accent);
        }

        void MakeButton(RectTransform row, string label, Action action, bool primary, Color accent)
        {
            var look = primary ? ButtonLook.Solid(accent, new Color(0.02f, 0.05f, 0.06f)) : ButtonLook.Outline(accent, new Color(0.03f, 0.06f, 0.08f));
            var b = DeviceUI.Button(row, DeviceUI.Track(label), look, () => { action?.Invoke(); _dirty = true; }, MenuTheme.Display, 13);
            b.Layout(-1f, Mathf.Max(150f, label.Length * 17f + 60f));
        }

        /// <summary>Person row: avatar (Steam picture or coloured initial), name, details, buttons.</summary>
        void Row(ulong steamId, string title, string sub, Color accent, (string label, Action action, bool primary)[] buttons)
        {
            var row = DeviceUI.Rect(_content, "Row " + title);
            row.Layout(76f);
            var bg = DeviceUI.Img(row, MenuTheme.RowBg, null, "Bg", raycast: true);
            bg.rectTransform.FillParent();
            var bar = DeviceUI.Img(row, accent, null, "Bar");
            bar.rectTransform.anchorMin = new Vector2(0f, 0.15f);
            bar.rectTransform.anchorMax = new Vector2(0f, 0.85f);
            bar.rectTransform.pivot = new Vector2(0f, 0.5f);
            bar.rectTransform.sizeDelta = new Vector2(3f, 0f);

            var avatarRt = DeviceUI.Rect(row, "Avatar");
            avatarRt.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(52f, 52f));
            var tex = SteamService.Avatar(steamId);
            if (tex != null)
            {
                var raw = avatarRt.gameObject.AddComponent<RawImage>();
                raw.texture = tex;
                raw.raycastTarget = false;
            }
            else
            {
                var circle = DeviceUI.Img(avatarRt, accent.Alpha(0.25f), DeviceUI.Circle, "Circle");
                circle.rectTransform.FillParent();
                var initial = DeviceUI.Text(avatarRt, string.IsNullOrEmpty(title) ? "?" : title.Substring(0, 1).ToUpperInvariant(), MenuTheme.Display, 24, accent, TextAnchor.MiddleCenter);
                initial.rectTransform.FillParent();
            }

            float right = 0f;
            var buttonRow = DeviceUI.Rect(row, "Buttons");
            buttonRow.anchorMin = new Vector2(1f, 0.5f);
            buttonRow.anchorMax = new Vector2(1f, 0.5f);
            buttonRow.pivot = new Vector2(1f, 0.5f);
            buttonRow.anchoredPosition = new Vector2(-16f, 0f);
            var h = DeviceUI.HStack(buttonRow, 10f, null, TextAnchor.MiddleRight);
            h.childForceExpandHeight = true;
            if (buttons != null)
                foreach (var (label, action, primary) in buttons)
                {
                    MakeButton(buttonRow, label, action, primary, primary ? Good : MenuTheme.Accent);
                    right += Mathf.Max(150f, label.Length * 17f + 60f) + 10f;
                }
            buttonRow.sizeDelta = new Vector2(right, 44f);

            var name = DeviceUI.Text(row, title, MenuTheme.BodyBold, 25, MenuTheme.Text, TextAnchor.LowerLeft, false, "Name");
            name.rectTransform.FillParent(86f, 8f, right + 24f, 38f);
            var details = DeviceUI.Text(row, sub, MenuTheme.Body, 18, MenuTheme.Dim, TextAnchor.UpperLeft, false, "Details");
            details.rectTransform.FillParent(87f, 40f, right + 24f, 6f);
        }
    }
}
