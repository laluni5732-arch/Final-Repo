#if (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX) && !DISABLESTEAMWORKS
#define COOP_STEAM
#endif

using System;
using System.Collections.Generic;
using UnityEngine;
#if COOP_STEAM
using Steamworks;
#endif

namespace Coop
{
    /// <summary>A Steam friend, as shown on the Social tab.</summary>
    public struct SteamFriend
    {
        public ulong id;
        public string name;
        public bool online;
        /// <summary>Running this game right now.</summary>
        public bool inThisGame;
        /// <summary>Their HSC hunter handle / ID (from Steam rich presence, while they play and are signed in).</summary>
        public string hscHandle, hscId;
        /// <summary>A world you can join (their lobby), or 0.</summary>
        public ulong joinLobby;
        public string status;
    }

    /// <summary>
    /// Everything Steam: start-up with the test App ID, friends, lobbies (a hosted world is a friends-only lobby),
    /// invites, "join game" requests, rich presence (shares your HSC ID with friends) and avatars.
    ///
    /// Testing uses Steam's shared developer App ID 480 ("Spacewar"): friends see you playing "Spacewar".
    /// When the game has its own App ID, change <see cref="AppId"/> and steam_appid.txt.
    /// </summary>
    public static class SteamService
    {
        /// <summary>Steam's free test app (Spacewar) that every developer can use before buying an App ID.</summary>
        public const uint TestAppId = 480;
        public static uint AppId = TestAppId;

        /// <summary>Set true to never start Steam (LAN-only testing, automated tests).</summary>
        public static bool Disabled;

        public static bool Ready { get; private set; }
        /// <summary>Why Steam isn't available (shown on the Social tab).</summary>
        public static string Status { get; private set; } = "Steam hasn't started yet.";
        public static ulong MySteamId { get; private set; }
        public static string MyName { get; private set; } = "";

        /// <summary>The lobby (hosted or joined world) we're in, or 0.</summary>
        public static ulong Lobby { get; private set; }

        /// <summary>We created a lobby (0 = failed).</summary>
        public static event Action<ulong> LobbyCreated;
        /// <summary>We entered a lobby: (lobby, owner, success).</summary>
        public static event Action<ulong, ulong, bool> LobbyEntered;
        /// <summary>Someone joined (true) or left (false) our lobby.</summary>
        public static event Action<ulong, bool> LobbyMemberChanged;
        /// <summary>The player accepted an invite / clicked "Join Game" in Steam: join this lobby.</summary>
        public static event Action<ulong> JoinRequested;
        /// <summary>Friends' status, rich presence or avatars changed.</summary>
        public static event Action FriendsChanged;

        static ulong _pendingJoin;
        static readonly Dictionary<ulong, Texture2D> Avatars = new Dictionary<ulong, Texture2D>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            LobbyCreated = null;
            LobbyEntered = null;
            LobbyMemberChanged = null;
            JoinRequested = null;
            FriendsChanged = null;
        }

        /// <summary>A join request that arrived before anyone was listening (e.g. "+connect_lobby" on the command line).</summary>
        public static ulong TakePendingJoin()
        {
            ulong l = _pendingJoin;
            _pendingJoin = 0;
            return l;
        }

        static void RequestJoin(ulong lobby)
        {
            if (lobby == 0) return;
            if (JoinRequested != null) JoinRequested(lobby);
            else _pendingJoin = lobby;
        }

        static ulong ParseConnect(string connect)
        {
            if (string.IsNullOrEmpty(connect)) return 0;
            var parts = connect.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length - 1; i++)
                if (parts[i] == "+connect_lobby" && ulong.TryParse(parts[i + 1], out var id)) return id;
            return 0;
        }

#if COOP_STEAM
        static Callback<GameLobbyJoinRequested_t> _cbJoinRequested;
        static Callback<GameRichPresenceJoinRequested_t> _cbRichJoin;
        static Callback<LobbyEnter_t> _cbLobbyEnter;
        static Callback<LobbyChatUpdate_t> _cbLobbyChat;
        static Callback<PersonaStateChange_t> _cbPersona;
        static Callback<FriendRichPresenceUpdate_t> _cbRich;
        static Callback<AvatarImageLoaded_t> _cbAvatar;
        static CallResult<LobbyCreated_t> _crLobbyCreated;

        /// <summary>Starts Steam (called once by the co-op runtime). Safe to call when Steam isn't running.</summary>
        public static void Init()
        {
            if (Ready) return;
            if (Disabled) { Status = "Steam is turned off for this session."; return; }
            try
            {
                if (!Packsize.Test()) { Status = "Steamworks.NET was built for the wrong platform."; return; }
                if (!DllCheck.Test()) { Status = "The Steam library (steam_api) is the wrong version."; return; }
                // Lets Steam know which app this is without needing to be started from the Steam library.
                Environment.SetEnvironmentVariable("SteamAppId", AppId.ToString());
                Environment.SetEnvironmentVariable("SteamGameId", AppId.ToString());
                var result = SteamAPI.InitEx(out string error);
                if (result != ESteamAPIInitResult.k_ESteamAPIInitResult_OK)
                {
                    Status = result == ESteamAPIInitResult.k_ESteamAPIInitResult_NoSteamClient
                        ? "Steam isn't running. Start Steam, sign in, then restart the game."
                        : "Steam couldn't start: " + (string.IsNullOrEmpty(error) ? result.ToString() : error);
                    Debug.Log("[Coop] " + Status);
                    return;
                }
            }
            catch (DllNotFoundException) { Status = "The Steam library (steam_api64.dll) is missing."; return; }
            catch (Exception e) { Status = "Steam couldn't start: " + e.Message; Debug.LogWarning("[Coop] " + Status); return; }

            Ready = true;
            MySteamId = SteamUser.GetSteamID().m_SteamID;
            MyName = SteamFriends.GetPersonaName();
            Status = "Connected to Steam as " + MyName + " (App ID " + SteamUtils.GetAppID() + ").";
            Debug.Log("[Coop] " + Status);
            SteamNetworkingUtils.InitRelayNetworkAccess();

            _cbJoinRequested = Callback<GameLobbyJoinRequested_t>.Create(r => RequestJoin(r.m_steamIDLobby.m_SteamID));
            _cbRichJoin = Callback<GameRichPresenceJoinRequested_t>.Create(r => RequestJoin(ParseConnect(r.m_rgchConnect)));
            _cbLobbyEnter = Callback<LobbyEnter_t>.Create(OnLobbyEnter);
            _cbLobbyChat = Callback<LobbyChatUpdate_t>.Create(OnLobbyChat);
            _cbPersona = Callback<PersonaStateChange_t>.Create(_ => FriendsChanged?.Invoke());
            _cbRich = Callback<FriendRichPresenceUpdate_t>.Create(_ => FriendsChanged?.Invoke());
            _cbAvatar = Callback<AvatarImageLoaded_t>.Create(r => { Avatars.Remove(r.m_steamID.m_SteamID); FriendsChanged?.Invoke(); });
            _crLobbyCreated = CallResult<LobbyCreated_t>.Create();

            // Started by accepting an invite while the game wasn't running: "+connect_lobby <id>".
            var args = Environment.GetCommandLineArgs();
            _pendingJoin = ParseConnect(string.Join(" ", args));
        }

        /// <summary>Pumps Steam callbacks (every frame).</summary>
        public static void Tick()
        {
            if (!Ready) return;
            try { SteamAPI.RunCallbacks(); }
            catch (Exception e) { Debug.LogException(e); }
        }

        public static void Shutdown()
        {
            if (!Ready) return;
            LeaveLobby();
            try { SteamFriends.ClearRichPresence(); } catch { }
            _cbJoinRequested?.Dispose(); _cbRichJoin?.Dispose(); _cbLobbyEnter?.Dispose(); _cbLobbyChat?.Dispose();
            _cbPersona?.Dispose(); _cbRich?.Dispose(); _cbAvatar?.Dispose(); _crLobbyCreated?.Dispose();
            _cbJoinRequested = null; _cbRichJoin = null; _cbLobbyEnter = null; _cbLobbyChat = null;
            _cbPersona = null; _cbRich = null; _cbAvatar = null; _crLobbyCreated = null;
            foreach (var t in Avatars.Values) if (t != null) UnityEngine.Object.Destroy(t);
            Avatars.Clear();
            Ready = false;
            Status = "Steam was shut down.";
            try { SteamAPI.Shutdown(); } catch (Exception e) { Debug.LogException(e); }
        }

        // ================================================================== lobbies (a hosted world)

        public static void CreateLobby(int maxMembers)
        {
            if (!Ready) { LobbyCreated?.Invoke(0); return; }
            var call = SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, maxMembers);
            _crLobbyCreated.Set(call, (r, ioFailure) =>
            {
                if (ioFailure || r.m_eResult != EResult.k_EResultOK)
                {
                    Debug.LogWarning("[Coop] Couldn't create a Steam lobby: " + (ioFailure ? "IO failure" : r.m_eResult.ToString()));
                    LobbyCreated?.Invoke(0);
                    return;
                }
                Lobby = r.m_ulSteamIDLobby;
                var lobby = new CSteamID(Lobby);
                SteamMatchmaking.SetLobbyData(lobby, "hsc_world", "1");
                SteamMatchmaking.SetLobbyData(lobby, "host", MyName);
                SteamMatchmaking.SetLobbyData(lobby, "protocol", CoopSession.Protocol.ToString());
                LobbyCreated?.Invoke(Lobby);
            });
        }

        public static void JoinLobby(ulong lobby)
        {
            if (!Ready) { LobbyEntered?.Invoke(lobby, 0, false); return; }
            SteamMatchmaking.JoinLobby(new CSteamID(lobby));
        }

        public static void LeaveLobby()
        {
            if (!Ready || Lobby == 0) { Lobby = 0; return; }
            SteamMatchmaking.LeaveLobby(new CSteamID(Lobby));
            Lobby = 0;
        }

        public static void SetLobbyData(string key, string value)
        {
            if (Ready && Lobby != 0) SteamMatchmaking.SetLobbyData(new CSteamID(Lobby), key, value ?? "");
        }

        public static bool IsLobbyMember(ulong user)
        {
            if (!Ready || Lobby == 0) return false;
            var lobby = new CSteamID(Lobby);
            int n = SteamMatchmaking.GetNumLobbyMembers(lobby);
            for (int i = 0; i < n; i++)
                if (SteamMatchmaking.GetLobbyMemberByIndex(lobby, i).m_SteamID == user) return true;
            return false;
        }

        public static bool Invite(ulong friend)
        {
            if (!Ready || Lobby == 0) return false;
            return SteamMatchmaking.InviteUserToLobby(new CSteamID(Lobby), new CSteamID(friend));
        }

        /// <summary>Steam's own invite window (only works when the Steam overlay is available: not in the Unity editor).</summary>
        public static bool OverlayAvailable => Ready && SteamUtils.IsOverlayEnabled();

        public static void OpenInviteOverlay()
        {
            if (Ready && Lobby != 0) SteamFriends.ActivateGameOverlayInviteDialog(new CSteamID(Lobby));
        }

        static void OnLobbyEnter(LobbyEnter_t e)
        {
            bool ok = e.m_EChatRoomEnterResponse == (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess;
            ulong owner = 0;
            if (ok)
            {
                Lobby = e.m_ulSteamIDLobby;
                owner = SteamMatchmaking.GetLobbyOwner(new CSteamID(Lobby)).m_SteamID;
            }
            LobbyEntered?.Invoke(e.m_ulSteamIDLobby, owner, ok);
        }

        static void OnLobbyChat(LobbyChatUpdate_t u)
        {
            if (u.m_ulSteamIDLobby != Lobby) return;
            const uint gone = (uint)(EChatMemberStateChange.k_EChatMemberStateChangeLeft | EChatMemberStateChange.k_EChatMemberStateChangeDisconnected
                                     | EChatMemberStateChange.k_EChatMemberStateChangeKicked | EChatMemberStateChange.k_EChatMemberStateChangeBanned);
            bool joined = (u.m_rgfChatMemberStateChange & (uint)EChatMemberStateChange.k_EChatMemberStateChangeEntered) != 0;
            bool left = (u.m_rgfChatMemberStateChange & gone) != 0;
            if (joined || left) LobbyMemberChanged?.Invoke(u.m_ulSteamIDUserChanged, joined);
        }

        // ================================================================== presence & friends

        /// <summary>What friends see: your HSC ID / handle, what you're doing, and how to join you.</summary>
        public static void SetPresence(string hscHandle, string hscId, string status)
        {
            if (!Ready) return;
            SteamFriends.SetRichPresence("hsc_world", "1");
            SteamFriends.SetRichPresence("hsc_handle", hscHandle ?? "");
            SteamFriends.SetRichPresence("hsc_id", hscId ?? "");
            SteamFriends.SetRichPresence("status", status ?? "");
            SteamFriends.SetRichPresence("connect", Lobby != 0 ? "+connect_lobby " + Lobby : "");
        }

        /// <summary>Your Steam friends: people in this game first, then online, then offline.</summary>
        public static List<SteamFriend> Friends()
        {
            var list = new List<SteamFriend>();
            if (!Ready) return list;
            var app = SteamUtils.GetAppID();
            int n = SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate);
            for (int i = 0; i < n; i++)
            {
                var id = SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate);
                var state = SteamFriends.GetFriendPersonaState(id);
                var f = new SteamFriend
                {
                    id = id.m_SteamID,
                    name = SteamFriends.GetFriendPersonaName(id),
                    online = state != EPersonaState.k_EPersonaStateOffline,
                    status = state == EPersonaState.k_EPersonaStateOffline ? "Offline" : state == EPersonaState.k_EPersonaStateAway || state == EPersonaState.k_EPersonaStateSnooze ? "Away" : "Online",
                };
                if (SteamFriends.GetFriendGamePlayed(id, out var game))
                {
                    bool sameApp = game.m_gameID.AppID() == app;
                    bool ours = sameApp && SteamFriends.GetFriendRichPresence(id, "hsc_world") == "1";
                    f.inThisGame = ours;
                    if (ours)
                    {
                        f.hscHandle = SteamFriends.GetFriendRichPresence(id, "hsc_handle");
                        f.hscId = SteamFriends.GetFriendRichPresence(id, "hsc_id");
                        var st = SteamFriends.GetFriendRichPresence(id, "status");
                        f.status = string.IsNullOrEmpty(st) ? "In game" : st;
                        f.joinLobby = ParseConnect(SteamFriends.GetFriendRichPresence(id, "connect"));
                        if (f.joinLobby == 0 && game.m_steamIDLobby.IsValid()) f.joinLobby = game.m_steamIDLobby.m_SteamID;
                    }
                    else f.status = sameApp ? "Playing Spacewar" : "In another game";
                }
                list.Add(f);
            }
            list.Sort((a, b) =>
            {
                int ra = a.inThisGame ? 0 : a.online ? 1 : 2, rb = b.inThisGame ? 0 : b.online ? 1 : 2;
                return ra != rb ? ra.CompareTo(rb) : string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        public static string NameOf(ulong steamId) => Ready && steamId != 0 ? SteamFriends.GetFriendPersonaName(new CSteamID(steamId)) : "";

        /// <summary>A friend's Steam avatar (null while Steam is still downloading it).</summary>
        public static Texture2D Avatar(ulong steamId)
        {
            if (!Ready || steamId == 0) return null;
            if (Avatars.TryGetValue(steamId, out var cached)) return cached;
            int image = SteamFriends.GetMediumFriendAvatar(new CSteamID(steamId));
            if (image <= 0) return null;   // -1 = loading (AvatarImageLoaded_t follows), 0 = none
            if (!SteamUtils.GetImageSize(image, out uint w, out uint h) || w == 0 || h == 0) return null;
            var rgba = new byte[w * h * 4];
            if (!SteamUtils.GetImageRGBA(image, rgba, rgba.Length)) return null;
            // Steam rows go top to bottom; textures bottom to top.
            var flipped = new byte[rgba.Length];
            int row = (int)w * 4;
            for (int y = 0; y < h; y++) Array.Copy(rgba, y * row, flipped, ((int)h - 1 - y) * row, row);
            var tex = new Texture2D((int)w, (int)h, TextureFormat.RGBA32, false) { name = "Avatar_" + steamId, hideFlags = HideFlags.DontSave };
            tex.LoadRawTextureData(flipped);
            tex.Apply(false, true);
            Avatars[steamId] = tex;
            return tex;
        }
#else
        public static void Init() { Status = "Steam isn't supported on this platform."; }
        public static void Tick() { }
        public static void Shutdown() { }
        public static void CreateLobby(int maxMembers) => LobbyCreated?.Invoke(0);
        public static void JoinLobby(ulong lobby) => LobbyEntered?.Invoke(lobby, 0, false);
        public static void LeaveLobby() { Lobby = 0; }
        public static void SetLobbyData(string key, string value) { }
        public static bool IsLobbyMember(ulong user) => false;
        public static bool Invite(ulong friend) => false;
        public static bool OverlayAvailable => false;
        public static void OpenInviteOverlay() { }
        public static void SetPresence(string hscHandle, string hscId, string status) { }
        public static List<SteamFriend> Friends() => new List<SteamFriend>();
        public static string NameOf(ulong steamId) => "";
        public static Texture2D Avatar(ulong steamId) => null;
        static void Unused() { RequestJoin(0); LobbyMemberChanged?.Invoke(0, false); FriendsChanged?.Invoke(); }
#endif
    }
}
