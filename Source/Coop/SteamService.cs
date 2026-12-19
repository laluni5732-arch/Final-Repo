using System;
using System.Collections.Generic;
using Steamworks;
using UnityEngine;

namespace Coop;

public static class SteamService
{
	public const uint TestAppId = 480u;

	public static uint AppId = 480u;

	public static bool Disabled;

	private static ulong _pendingJoin;

	private static readonly Dictionary<ulong, Texture2D> Avatars = new Dictionary<ulong, Texture2D>();

	private static Callback<GameLobbyJoinRequested_t> _cbJoinRequested;

	private static Callback<GameRichPresenceJoinRequested_t> _cbRichJoin;

	private static Callback<LobbyEnter_t> _cbLobbyEnter;

	private static Callback<LobbyChatUpdate_t> _cbLobbyChat;

	private static Callback<PersonaStateChange_t> _cbPersona;

	private static Callback<FriendRichPresenceUpdate_t> _cbRich;

	private static Callback<AvatarImageLoaded_t> _cbAvatar;

	private static CallResult<LobbyCreated_t> _crLobbyCreated;

	public static bool Ready { get; private set; }

	public static string Status { get; private set; } = "Steam hasn't started yet.";

	public static ulong MySteamId { get; private set; }

	public static string MyName { get; private set; } = "";

	public static ulong Lobby { get; private set; }

	public static bool OverlayAvailable
	{
		get
		{
			if (Ready)
			{
				return SteamUtils.IsOverlayEnabled();
			}
			return false;
		}
	}

	public static event Action<ulong> LobbyCreated;

	public static event Action<ulong, ulong, bool> LobbyEntered;

	public static event Action<ulong, bool> LobbyMemberChanged;

	public static event Action<ulong> JoinRequested;

	public static event Action FriendsChanged;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		SteamService.LobbyCreated = null;
		SteamService.LobbyEntered = null;
		SteamService.LobbyMemberChanged = null;
		SteamService.JoinRequested = null;
		SteamService.FriendsChanged = null;
	}

	public static ulong TakePendingJoin()
	{
		ulong pendingJoin = _pendingJoin;
		_pendingJoin = 0uL;
		return pendingJoin;
	}

	private static void RequestJoin(ulong lobby)
	{
		if (lobby != 0L)
		{
			if (SteamService.JoinRequested != null)
			{
				SteamService.JoinRequested(lobby);
			}
			else
			{
				_pendingJoin = lobby;
			}
		}
	}

	private static ulong ParseConnect(string connect)
	{
		if (string.IsNullOrEmpty(connect))
		{
			return 0uL;
		}
		string[] array = connect.Split(new char[1] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
		for (int i = 0; i < array.Length - 1; i++)
		{
			if (array[i] == "+connect_lobby" && ulong.TryParse(array[i + 1], out var result))
			{
				return result;
			}
		}
		return 0uL;
	}

	public static void Init()
	{
		if (Ready)
		{
			return;
		}
		if (Disabled)
		{
			Status = "Steam is turned off for this session.";
			return;
		}
		try
		{
			if (!Packsize.Test())
			{
				Status = "Steamworks.NET was built for the wrong platform.";
				return;
			}
			if (!DllCheck.Test())
			{
				Status = "The Steam library (steam_api) is the wrong version.";
				return;
			}
			Environment.SetEnvironmentVariable("SteamAppId", AppId.ToString());
			Environment.SetEnvironmentVariable("SteamGameId", AppId.ToString());
			string OutSteamErrMsg;
			ESteamAPIInitResult eSteamAPIInitResult = SteamAPI.InitEx(out OutSteamErrMsg);
			object status;
			switch (eSteamAPIInitResult)
			{
			default:
				status = "Steam couldn't start: " + (string.IsNullOrEmpty(OutSteamErrMsg) ? eSteamAPIInitResult.ToString() : OutSteamErrMsg);
				break;
			case ESteamAPIInitResult.k_ESteamAPIInitResult_NoSteamClient:
				status = "Steam isn't running. Start Steam, sign in, then restart the game.";
				break;
			case ESteamAPIInitResult.k_ESteamAPIInitResult_OK:
				goto end_IL_001b;
			}
			Status = (string)status;
			Debug.Log("[Coop] " + Status);
			return;
			end_IL_001b:;
		}
		catch (DllNotFoundException)
		{
			Status = "The Steam library (steam_api64.dll) is missing.";
			return;
		}
		catch (Exception ex2)
		{
			Status = "Steam couldn't start: " + ex2.Message;
			Debug.LogWarning("[Coop] " + Status);
			return;
		}
		Ready = true;
		MySteamId = SteamUser.GetSteamID().m_SteamID;
		MyName = SteamFriends.GetPersonaName();
		Status = "Connected to Steam as " + MyName + " (App ID " + SteamUtils.GetAppID().ToString() + ").";
		Debug.Log("[Coop] " + Status);
		SteamNetworkingUtils.InitRelayNetworkAccess();
		_cbJoinRequested = Callback<GameLobbyJoinRequested_t>.Create(delegate(GameLobbyJoinRequested_t r)
		{
			RequestJoin(r.m_steamIDLobby.m_SteamID);
		});
		_cbRichJoin = Callback<GameRichPresenceJoinRequested_t>.Create(delegate(GameRichPresenceJoinRequested_t r)
		{
			RequestJoin(ParseConnect(r.m_rgchConnect));
		});
		_cbLobbyEnter = Callback<LobbyEnter_t>.Create(OnLobbyEnter);
		_cbLobbyChat = Callback<LobbyChatUpdate_t>.Create(OnLobbyChat);
		_cbPersona = Callback<PersonaStateChange_t>.Create(delegate
		{
			SteamService.FriendsChanged?.Invoke();
		});
		_cbRich = Callback<FriendRichPresenceUpdate_t>.Create(delegate
		{
			SteamService.FriendsChanged?.Invoke();
		});
		_cbAvatar = Callback<AvatarImageLoaded_t>.Create(delegate(AvatarImageLoaded_t r)
		{
			Avatars.Remove(r.m_steamID.m_SteamID);
			SteamService.FriendsChanged?.Invoke();
		});
		_crLobbyCreated = CallResult<LobbyCreated_t>.Create();
		string[] commandLineArgs = Environment.GetCommandLineArgs();
		_pendingJoin = ParseConnect(string.Join(" ", commandLineArgs));
	}

	public static void Tick()
	{
		if (!Ready)
		{
			return;
		}
		try
		{
			SteamAPI.RunCallbacks();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	public static void Shutdown()
	{
		if (!Ready)
		{
			return;
		}
		LeaveLobby();
		try
		{
			SteamFriends.ClearRichPresence();
		}
		catch
		{
		}
		_cbJoinRequested?.Dispose();
		_cbRichJoin?.Dispose();
		_cbLobbyEnter?.Dispose();
		_cbLobbyChat?.Dispose();
		_cbPersona?.Dispose();
		_cbRich?.Dispose();
		_cbAvatar?.Dispose();
		_crLobbyCreated?.Dispose();
		_cbJoinRequested = null;
		_cbRichJoin = null;
		_cbLobbyEnter = null;
		_cbLobbyChat = null;
		_cbPersona = null;
		_cbRich = null;
		_cbAvatar = null;
		_crLobbyCreated = null;
		foreach (Texture2D value in Avatars.Values)
		{
			if (value != null)
			{
				UnityEngine.Object.Destroy(value);
			}
		}
		Avatars.Clear();
		Ready = false;
		Status = "Steam was shut down.";
		try
		{
			SteamAPI.Shutdown();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	public static void CreateLobby(int maxMembers)
	{
		if (!Ready)
		{
			SteamService.LobbyCreated?.Invoke(0uL);
			return;
		}
		SteamAPICall_t hAPICall = SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, maxMembers);
		_crLobbyCreated.Set(hAPICall, delegate(LobbyCreated_t r, bool ioFailure)
		{
			if (ioFailure || r.m_eResult != EResult.k_EResultOK)
			{
				Debug.LogWarning("[Coop] Couldn't create a Steam lobby: " + (ioFailure ? "IO failure" : r.m_eResult.ToString()));
				SteamService.LobbyCreated?.Invoke(0uL);
			}
			else
			{
				Lobby = r.m_ulSteamIDLobby;
				CSteamID steamIDLobby = new CSteamID(Lobby);
				SteamMatchmaking.SetLobbyData(steamIDLobby, "hsc_world", "1");
				SteamMatchmaking.SetLobbyData(steamIDLobby, "host", MyName);
				SteamMatchmaking.SetLobbyData(steamIDLobby, "protocol", 12.ToString());
				SteamService.LobbyCreated?.Invoke(Lobby);
			}
		});
	}

	public static void JoinLobby(ulong lobby)
	{
		if (!Ready)
		{
			SteamService.LobbyEntered?.Invoke(lobby, 0uL, arg3: false);
		}
		else
		{
			SteamMatchmaking.JoinLobby(new CSteamID(lobby));
		}
	}

	public static void LeaveLobby()
	{
		if (!Ready || Lobby == 0L)
		{
			Lobby = 0uL;
			return;
		}
		SteamMatchmaking.LeaveLobby(new CSteamID(Lobby));
		Lobby = 0uL;
	}

	public static void SetLobbyData(string key, string value)
	{
		if (Ready && Lobby != 0L)
		{
			SteamMatchmaking.SetLobbyData(new CSteamID(Lobby), key, value ?? "");
		}
	}

	public static bool IsLobbyMember(ulong user)
	{
		if (!Ready || Lobby == 0L)
		{
			return false;
		}
		CSteamID steamIDLobby = new CSteamID(Lobby);
		int numLobbyMembers = SteamMatchmaking.GetNumLobbyMembers(steamIDLobby);
		for (int i = 0; i < numLobbyMembers; i++)
		{
			if (SteamMatchmaking.GetLobbyMemberByIndex(steamIDLobby, i).m_SteamID == user)
			{
				return true;
			}
		}
		return false;
	}

	public static bool Invite(ulong friend)
	{
		if (!Ready || Lobby == 0L)
		{
			return false;
		}
		return SteamMatchmaking.InviteUserToLobby(new CSteamID(Lobby), new CSteamID(friend));
	}

	public static void OpenInviteOverlay()
	{
		if (Ready && Lobby != 0L)
		{
			SteamFriends.ActivateGameOverlayInviteDialog(new CSteamID(Lobby));
		}
	}

	private static void OnLobbyEnter(LobbyEnter_t e)
	{
		bool flag = e.m_EChatRoomEnterResponse == 1;
		ulong arg = 0uL;
		if (flag)
		{
			Lobby = e.m_ulSteamIDLobby;
			arg = SteamMatchmaking.GetLobbyOwner(new CSteamID(Lobby)).m_SteamID;
		}
		SteamService.LobbyEntered?.Invoke(e.m_ulSteamIDLobby, arg, flag);
	}

	private static void OnLobbyChat(LobbyChatUpdate_t u)
	{
		if (u.m_ulSteamIDLobby == Lobby)
		{
			bool flag = (u.m_rgfChatMemberStateChange & 1) != 0;
			bool flag2 = (u.m_rgfChatMemberStateChange & 0x1E) != 0;
			if (flag || flag2)
			{
				SteamService.LobbyMemberChanged?.Invoke(u.m_ulSteamIDUserChanged, flag);
			}
		}
	}

	public static void SetPresence(string hscHandle, string hscId, string status)
	{
		if (Ready)
		{
			SteamFriends.SetRichPresence("hsc_world", "1");
			SteamFriends.SetRichPresence("hsc_handle", hscHandle ?? "");
			SteamFriends.SetRichPresence("hsc_id", hscId ?? "");
			SteamFriends.SetRichPresence("status", status ?? "");
			SteamFriends.SetRichPresence("connect", (Lobby != 0L) ? ("+connect_lobby " + Lobby) : "");
		}
	}

	public static List<SteamFriend> Friends()
	{
		List<SteamFriend> list = new List<SteamFriend>();
		if (!Ready)
		{
			return list;
		}
		AppId_t appID = SteamUtils.GetAppID();
		int friendCount = SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate);
		for (int i = 0; i < friendCount; i++)
		{
			CSteamID friendByIndex = SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate);
			EPersonaState friendPersonaState = SteamFriends.GetFriendPersonaState(friendByIndex);
			SteamFriend steamFriend = new SteamFriend
			{
				id = friendByIndex.m_SteamID,
				name = SteamFriends.GetFriendPersonaName(friendByIndex),
				online = (friendPersonaState != EPersonaState.k_EPersonaStateOffline)
			};
			object status;
			switch (friendPersonaState)
			{
			default:
				status = "Online";
				break;
			case EPersonaState.k_EPersonaStateAway:
			case EPersonaState.k_EPersonaStateSnooze:
				status = "Away";
				break;
			case EPersonaState.k_EPersonaStateOffline:
				status = "Offline";
				break;
			}
			steamFriend.status = (string)status;
			SteamFriend item = steamFriend;
			if (SteamFriends.GetFriendGamePlayed(friendByIndex, out var pFriendGameInfo))
			{
				bool flag = pFriendGameInfo.m_gameID.AppID() == appID;
				if (item.inThisGame = flag && SteamFriends.GetFriendRichPresence(friendByIndex, "hsc_world") == "1")
				{
					item.hscHandle = SteamFriends.GetFriendRichPresence(friendByIndex, "hsc_handle");
					item.hscId = SteamFriends.GetFriendRichPresence(friendByIndex, "hsc_id");
					string friendRichPresence = SteamFriends.GetFriendRichPresence(friendByIndex, "status");
					item.status = (string.IsNullOrEmpty(friendRichPresence) ? "In game" : friendRichPresence);
					item.joinLobby = ParseConnect(SteamFriends.GetFriendRichPresence(friendByIndex, "connect"));
					if (item.joinLobby == 0L && pFriendGameInfo.m_steamIDLobby.IsValid())
					{
						item.joinLobby = pFriendGameInfo.m_steamIDLobby.m_SteamID;
					}
				}
				else
				{
					item.status = (flag ? "Playing Spacewar" : "In another game");
				}
			}
			list.Add(item);
		}
		list.Sort(delegate(SteamFriend a, SteamFriend b)
		{
			int num = ((!a.inThisGame) ? (a.online ? 1 : 2) : 0);
			int num2 = ((!b.inThisGame) ? (b.online ? 1 : 2) : 0);
			return (num == num2) ? string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase) : num.CompareTo(num2);
		});
		return list;
	}

	public static string NameOf(ulong steamId)
	{
		if (!Ready || steamId == 0L)
		{
			return "";
		}
		return SteamFriends.GetFriendPersonaName(new CSteamID(steamId));
	}

	public static Texture2D Avatar(ulong steamId)
	{
		if (!Ready || steamId == 0L)
		{
			return null;
		}
		if (Avatars.TryGetValue(steamId, out var value))
		{
			return value;
		}
		int mediumFriendAvatar = SteamFriends.GetMediumFriendAvatar(new CSteamID(steamId));
		if (mediumFriendAvatar <= 0)
		{
			return null;
		}
		if (!SteamUtils.GetImageSize(mediumFriendAvatar, out var pnWidth, out var pnHeight) || pnWidth == 0 || pnHeight == 0)
		{
			return null;
		}
		byte[] array = new byte[pnWidth * pnHeight * 4];
		if (!SteamUtils.GetImageRGBA(mediumFriendAvatar, array, array.Length))
		{
			return null;
		}
		byte[] array2 = new byte[array.Length];
		int num = (int)(pnWidth * 4);
		for (int i = 0; i < pnHeight; i++)
		{
			Array.Copy(array, i * num, array2, ((int)(pnHeight - 1) - i) * num, num);
		}
		Texture2D texture2D = new Texture2D((int)pnWidth, (int)pnHeight, TextureFormat.RGBA32, mipChain: false)
		{
			name = "Avatar_" + steamId,
			hideFlags = HideFlags.DontSave
		};
		texture2D.LoadRawTextureData(array2);
		texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
		Avatars[steamId] = texture2D;
		return texture2D;
	}
}
