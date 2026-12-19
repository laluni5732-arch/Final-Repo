using System;
using System.Collections.Generic;
using System.Net;
using Bounties;
using Characters;
using CyberpunkCity;
using Devices;
using Districts;
using GameHUD;
using GameMenu;
using Progression;
using Story;
using UnityEngine;

namespace Coop;

public class CoopSession : MonoBehaviour
{
	private sealed class TargetRec
	{
		public int id;

		public byte owner;

		public string bountyId;

		public Vector3 pos;

		public float yaw;

		public float speed;

		public float health;

		public float maxHealth;

		public bool dead;

		public bool deadSent;

		public bool engaged;

		public Color glow;

		public int space;

		public BountyTarget local;

		public BountyTarget remote;
	}

	private enum TargetEventKind : byte
	{
		Move = 1,
		Announce,
		Fx
	}

	public const int Protocol = 12;

	public const int MaxPlayers = 4;

	private const float StateRate = 1f / 15f;

	private const float TargetRate = 1f / 15f;

	public static int DirectPort = 7777;

	public static IPAddress DirectBind;

	private static readonly List<CoopPlayer> _players = new List<CoopPlayer>();

	private CoopTransport _transport;

	private CoopWorld _world;

	private CoopMissions _missions;

	private CoopBodies _bodies;

	private readonly List<CoopTransport.Event> _events = new List<CoopTransport.Event>();

	private readonly NetWriter _w = new NetWriter();

	private readonly Dictionary<ulong, float> _pendingHello = new Dictionary<ulong, float>();

	private readonly Dictionary<ulong, float> _closing = new Dictionary<ulong, float>();

	private float _joinStarted;

	private float _stateTimer;

	private float _targetTimer;

	private float _presenceTimer;

	private float _keepAliveTimer;

	private bool _wasLoading;

	private bool _teleportToHost;

	private bool _toldToWait;

	private bool _creatingLobby;

	private ulong _pendingInvite;

	private string _lastHeld;

	private readonly Dictionary<int, TargetRec> _targets = new Dictionary<int, TargetRec>();

	private readonly Dictionary<BountyTarget, TargetRec> _owned = new Dictionary<BountyTarget, TargetRec>();

	private int _targetCounter = 1;

	private readonly List<(Vector3 from, Vector3 to, Color color)> _tracers = new List<(Vector3, Vector3, Color)>();

	private HeldItemController _watchedHeld;

	private const string StoryPrefix = "story:";

	public static CoopSession Instance { get; private set; }

	public static CoopState State { get; private set; }

	public static bool IsHost => State == CoopState.Hosting;

	public static bool IsMultiplayer
	{
		get
		{
			if (State != CoopState.Hosting || Players.Count <= 1)
			{
				return State == CoopState.Connected;
			}
			return true;
		}
	}

	public static byte LocalId { get; private set; }

	public static IReadOnlyList<CoopPlayer> Players => _players;

	public static string TransportName
	{
		get
		{
			if (!(Instance != null) || Instance._transport == null)
			{
				return "";
			}
			return Instance._transport.Describe;
		}
	}

	public static string LastError { get; private set; }

	public static CoopPlayer Host => _players.Find((CoopPlayer p) => p.isHost);

	public static CoopPlayer Local => _players.Find((CoopPlayer p) => p.isLocal);

	public static event Action Changed;

	public static event Action<string, string, Color> ChatReceived;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Instance = null;
		State = CoopState.Offline;
		LocalId = 0;
		LastError = null;
		CoopSession.Changed = null;
		CoopSession.ChatReceived = null;
		_players.Clear();
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Boot()
	{
		if (!(Instance != null))
		{
			GameObject obj = new GameObject("[Coop]");
			UnityEngine.Object.DontDestroyOnLoad(obj);
			obj.AddComponent<CoopSession>();
		}
	}

	private void Awake()
	{
		if (Instance != null && Instance != this)
		{
			UnityEngine.Object.Destroy(base.gameObject);
			return;
		}
		Instance = this;
		_world = new CoopWorld(this);
		_missions = new CoopMissions(this);
		_bodies = new CoopBodies(this);
		SteamService.Init();
		NetAccounts.PlatformId = () => (!SteamService.Ready || SteamService.MySteamId == 0L) ? null : SteamService.MySteamId.ToString();
		NetAccounts.PlatformName = () => (!SteamService.Ready) ? null : SteamService.MyName;
		SteamService.JoinRequested += JoinSteamLobby;
		SteamService.LobbyCreated += OnLobbyCreated;
		SteamService.LobbyEntered += OnLobbyEntered;
		SteamService.LobbyMemberChanged += OnLobbyMemberChanged;
		NetAccounts.SessionChanged += OnAccountChanged;
		GameFlow.LeavingGame += OnLeavingGame;
		BountyTarget.Spawned += OnTargetSpawned;
		BountyTarget.Removed += OnTargetRemoved;
		BountyTarget.RemoteDamage = OnRemoteTargetHit;
		BountyTarget.RemoteStun = OnRemoteTargetStun;
		PlayerCharacter.Equipped += OnCharacterEquipped;
		BountyTarget.Animated += OnTargetAnimated;
		BountyTarget.Announced += OnTargetAnnounced;
		BountyFX.Emitted += OnTargetFx;
		BountyManager.CrewRequest += OnCrewRequest;
		BountyManager.CrewBroadcast += OnCrewBroadcast;
		BountyManager.HunterName = () => CoopProfile.Local().DisplayName;
		HeldItemController.TracerDrawn += OnTracer;
		PlayerProgress.LeveledUp += OnLeveledUp;
		BossLevel.RemoteLevel = LevelOfHunter;
		PauseMenu.Building += SocialPanel.AddToPauseMenu;
		PauseMenu.KeepWorldRunning = () => IsMultiplayer;
		PauseMenu.StatusExtra = PauseStatus;
		Application.quitting += OnQuit;
	}

	private void Start()
	{
		UpdatePresence();
		ulong num = SteamService.TakePendingJoin();
		if (num != 0L)
		{
			JoinSteamLobby(num);
		}
	}

	private void OnDestroy()
	{
		SteamService.JoinRequested -= JoinSteamLobby;
		SteamService.LobbyCreated -= OnLobbyCreated;
		SteamService.LobbyEntered -= OnLobbyEntered;
		SteamService.LobbyMemberChanged -= OnLobbyMemberChanged;
		NetAccounts.SessionChanged -= OnAccountChanged;
		GameFlow.LeavingGame -= OnLeavingGame;
		BountyTarget.Spawned -= OnTargetSpawned;
		BountyTarget.Removed -= OnTargetRemoved;
		BountyTarget.Animated -= OnTargetAnimated;
		BountyTarget.Announced -= OnTargetAnnounced;
		BountyFX.Emitted -= OnTargetFx;
		BountyManager.CrewRequest -= OnCrewRequest;
		BountyManager.CrewBroadcast -= OnCrewBroadcast;
		PlayerCharacter.Equipped -= OnCharacterEquipped;
		HeldItemController.TracerDrawn -= OnTracer;
		PlayerProgress.LeveledUp -= OnLeveledUp;
		if (BossLevel.RemoteLevel == new Func<IBountyHunter, int>(LevelOfHunter))
		{
			BossLevel.RemoteLevel = null;
		}
		PauseMenu.Building -= SocialPanel.AddToPauseMenu;
		Application.quitting -= OnQuit;
		if (Instance == this)
		{
			Instance = null;
		}
	}

	private void OnQuit()
	{
		EndSession(null, resumeOwnBounties: false);
		SteamService.Shutdown();
	}

	public static void HostWithSteam()
	{
		CoopSession instance = Instance;
		if (!(instance == null) && State == CoopState.Offline)
		{
			if (!SteamService.Ready)
			{
				LastError = SteamService.Status;
				CoopSession.Changed?.Invoke();
				return;
			}
			if (CityPlayerSpawner.Player == null)
			{
				LastError = "Start or continue a game first, then invite friends from the pause menu.";
				CoopSession.Changed?.Invoke();
				return;
			}
			LastError = null;
			instance._creatingLobby = true;
			instance.BeginHosting(null);
			SteamService.CreateLobby(4);
		}
	}

	public static bool HostDirect(int port = 0)
	{
		CoopSession instance = Instance;
		if (instance == null || State != CoopState.Offline)
		{
			return false;
		}
		try
		{
			DirectTransport transport = DirectTransport.Host((port > 0) ? port : DirectPort, DirectBind);
			LastError = null;
			instance.BeginHosting(transport);
			return true;
		}
		catch (Exception ex)
		{
			LastError = "Couldn't open port " + ((port > 0) ? port : DirectPort) + ": " + ex.Message;
			CoopSession.Changed?.Invoke();
			return false;
		}
	}

	public static void InviteFriend(ulong steamId)
	{
		CoopSession instance = Instance;
		if (!(instance == null) && steamId != 0L && State != CoopState.Joining && State != CoopState.Connected)
		{
			if (State == CoopState.Offline)
			{
				instance._pendingInvite = steamId;
				HostWithSteam();
			}
			else if (SteamService.Lobby == 0L)
			{
				instance._pendingInvite = steamId;
			}
			else if (SteamService.Invite(steamId))
			{
				SystemMessage("Invite sent to " + SteamService.NameOf(steamId) + ".");
			}
		}
	}

	public static void JoinSteamLobby(ulong lobby)
	{
		CoopSession instance = Instance;
		if (!(instance == null) && lobby != 0L && (lobby != SteamService.Lobby || State == CoopState.Offline))
		{
			if (State != CoopState.Offline)
			{
				instance.EndSession(null);
			}
			if (!SteamService.Ready)
			{
				LastError = SteamService.Status;
				CoopSession.Changed?.Invoke();
				return;
			}
			LastError = null;
			State = CoopState.Joining;
			instance._joinStarted = Time.unscaledTime;
			SystemMessage("Joining a friend's world...");
			SteamService.JoinLobby(lobby);
			CoopSession.Changed?.Invoke();
		}
	}

	public static void JoinDirect(string address, int port = 0)
	{
		CoopSession instance = Instance;
		if (!(instance == null) && !string.IsNullOrWhiteSpace(address))
		{
			if (State != CoopState.Offline)
			{
				instance.EndSession(null);
			}
			LastError = null;
			State = CoopState.Joining;
			instance._joinStarted = Time.unscaledTime;
			instance._transport = DirectTransport.Join(address.Trim(), (port > 0) ? port : DirectPort);
			CoopSession.Changed?.Invoke();
		}
	}

	public static void Leave()
	{
		if (!(Instance == null) && State != CoopState.Offline)
		{
			bool isHost = IsHost;
			Instance.EndSession(isHost ? "You closed your world." : "You left the world. You're back in your own world.");
		}
	}

	public static void Kick(byte id)
	{
		CoopSession instance = Instance;
		if (!(instance == null) && IsHost)
		{
			CoopPlayer coopPlayer = Find(id);
			if (coopPlayer != null && !coopPlayer.isLocal)
			{
				instance._w.Reset(Msg.Kick).String("The host removed you from their world.");
				instance._transport.Send(coopPlayer.peer, instance._w.Buffer, instance._w.Length, reliable: true);
				instance._transport.Disconnect(coopPlayer.peer);
				instance.RemovePlayer(coopPlayer, "was removed by the host");
			}
		}
	}

	public static void SendChat(string text)
	{
		CoopSession instance = Instance;
		if (instance == null || State == CoopState.Offline || LocalId == byte.MaxValue)
		{
			return;
		}
		text = (text ?? "").Trim();
		if (text.Length != 0)
		{
			if (text.Length > 160)
			{
				text = text.Substring(0, 160);
			}
			instance.ApplyChat(LocalId, text);
			instance._w.Reset(Msg.Chat).Byte(LocalId).String(text);
			instance.SendToOthers(reliable: true);
		}
	}

	public static CoopPlayer Find(byte id)
	{
		return _players.Find((CoopPlayer p) => p.id == id);
	}

	private void BeginHosting(CoopTransport transport)
	{
		_transport = transport;
		State = CoopState.Hosting;
		LocalId = 0;
		_players.Clear();
		_players.Add(new CoopPlayer
		{
			id = 0,
			isLocal = true,
			isHost = true,
			profile = CoopProfile.Local(),
			joinedAt = Time.unscaledTime
		});
		_lastHeld = null;
		BountyManager.BeginHosting();
		_world.Begin(host: true);
		_missions.Begin();
		_bodies.Begin();
		RegisterExistingTargets();
		UpdatePresence();
		CoopSession.Changed?.Invoke();
	}

	private void OnLobbyCreated(ulong lobby)
	{
		if (!_creatingLobby)
		{
			return;
		}
		_creatingLobby = false;
		if (State != CoopState.Hosting)
		{
			SteamService.LeaveLobby();
			return;
		}
		if (lobby == 0L)
		{
			LastError = "Steam couldn't open your world (lobby creation failed). Try again in a moment.";
			EndSession(null);
			return;
		}
		_transport = new SteamTransport(host: true, SteamService.MySteamId);
		SystemMessage("Your world is open to friends.");
		UpdatePresence();
		if (_pendingInvite != 0L)
		{
			ulong pendingInvite = _pendingInvite;
			_pendingInvite = 0uL;
			InviteFriend(pendingInvite);
		}
		CoopSession.Changed?.Invoke();
	}

	private void OnLobbyEntered(ulong lobby, ulong owner, bool ok)
	{
		if (State == CoopState.Joining)
		{
			if (!ok || owner == 0L)
			{
				Fail("Couldn't join that world. It may be full or already closed.");
			}
			else if (owner == SteamService.MySteamId)
			{
				Fail("That's your own world.");
			}
			else
			{
				_transport = new SteamTransport(host: false, owner);
			}
		}
	}

	private void OnLobbyMemberChanged(ulong user, bool joined)
	{
		if (joined)
		{
			return;
		}
		if (State == CoopState.Connected || State == CoopState.Joining)
		{
			CoopPlayer host = Host;
			if (_transport != null && user == _transport.HostPeer)
			{
				EndSession("The host closed their world. You're back in your own world.");
			}
			else if (host != null && host.profile.steamId == user)
			{
				EndSession("The host closed their world. You're back in your own world.");
			}
		}
		else if (IsHost)
		{
			CoopPlayer coopPlayer = _players.Find((CoopPlayer x) => !x.isLocal && x.peer == user);
			if (coopPlayer != null)
			{
				_transport.Disconnect(user);
				RemovePlayer(coopPlayer, "left");
			}
		}
	}

	private void Fail(string reason)
	{
		LastError = reason;
		EndSession(reason);
	}

	private void EndSession(string message, bool resumeOwnBounties = true)
	{
		if (State == CoopState.Offline && _transport == null)
		{
			if (message != null)
			{
				Toast(message);
			}
			return;
		}
		Debug.Log("[Coop] Session ended (" + State.ToString() + ", " + ((_transport != null) ? _transport.Describe : "no connection") + "): " + (message ?? "quit"));
		if (IsHost && _transport != null)
		{
			_w.Reset(Msg.Kick).String("The host closed their world. You're back in your own world.");
			foreach (CoopPlayer player in _players)
			{
				if (!player.isLocal)
				{
					_transport.Send(player.peer, _w.Buffer, _w.Length, reliable: true);
				}
			}
		}
		try
		{
			_transport?.Shutdown();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		_transport = null;
		_creatingLobby = false;
		_pendingInvite = 0uL;
		SteamService.LeaveLobby();
		foreach (CoopPlayer player2 in _players)
		{
			if (player2.avatar != null)
			{
				UnityEngine.Object.Destroy(player2.avatar.gameObject);
			}
		}
		_players.Clear();
		foreach (TargetRec value in _targets.Values)
		{
			if (value.remote != null)
			{
				UnityEngine.Object.Destroy(value.remote.gameObject);
			}
		}
		_targets.Clear();
		_owned.Clear();
		_pendingHello.Clear();
		_closing.Clear();
		_teleportToHost = false;
		_toldToWait = false;
		_missions?.End();
		_bodies?.End();
		_world?.End();
		State = CoopState.Offline;
		LocalId = 0;
		BountyHunters.PartySize = 1;
		BountyManager.LeaveCrew(resumeOwnBounties);
		UpdatePresence();
		CoopSession.Changed?.Invoke();
		if (message != null)
		{
			Toast(message);
		}
	}

	private void OnLeavingGame()
	{
		if (State != CoopState.Offline)
		{
			EndSession(null, resumeOwnBounties: false);
		}
	}

	private void OnAccountChanged()
	{
		if (State == CoopState.Offline || _players.Count == 0)
		{
			UpdatePresence();
			return;
		}
		CoopPlayer local = Local;
		if (local != null)
		{
			local.profile = CoopProfile.Local();
			_w.Reset(Msg.Profile).Byte(local.id);
			local.profile.Write(_w);
			SendToOthers(reliable: true);
			UpdatePresence();
			CoopSession.Changed?.Invoke();
		}
	}

	private void OnCharacterEquipped(PlayerCharacter pc)
	{
		if (pc == PlayerCharacter.Local)
		{
			OnAccountChanged();
		}
	}

	private void Update()
	{
		SteamService.Tick();
		float unscaledTime = Time.unscaledTime;
		if (_transport != null)
		{
			_events.Clear();
			try
			{
				_transport.Poll(_events);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
			foreach (CoopTransport.Event @event in _events)
			{
				try
				{
					Handle(@event);
				}
				catch (Exception ex)
				{
					Debug.LogWarning("[Coop] Bad message from " + @event.peer + ": " + ex.Message);
				}
				if (_transport == null)
				{
					break;
				}
			}
		}
		if (State == CoopState.Joining && unscaledTime - _joinStarted > 25f)
		{
			Fail("The world didn't answer. Check that your friend is still hosting.");
		}
		if (IsHost && _pendingHello.Count > 0)
		{
			List<ulong> list = new List<ulong>();
			foreach (KeyValuePair<ulong, float> item in _pendingHello)
			{
				if (unscaledTime - item.Value > 15f)
				{
					list.Add(item.Key);
				}
			}
			foreach (ulong item2 in list)
			{
				_pendingHello.Remove(item2);
				_transport?.Disconnect(item2);
			}
		}
		if (IsHost && _closing.Count > 0)
		{
			List<ulong> list2 = new List<ulong>();
			foreach (KeyValuePair<ulong, float> item3 in _closing)
			{
				if (unscaledTime >= item3.Value)
				{
					list2.Add(item3.Key);
				}
			}
			foreach (ulong item4 in list2)
			{
				_closing.Remove(item4);
				_transport?.Disconnect(item4);
			}
		}
		if ((_presenceTimer -= Time.unscaledDeltaTime) <= 0f)
		{
			_presenceTimer = 10f;
			UpdatePresence();
		}
		if (State != CoopState.Hosting && State != CoopState.Connected)
		{
			return;
		}
		bool isLoading = GameFlow.IsLoading;
		if (isLoading && !_wasLoading)
		{
			SendKeepAlive(loading: true);
		}
		_wasLoading = isLoading;
		if ((_keepAliveTimer -= Time.unscaledDeltaTime) <= 0f)
		{
			_keepAliveTimer = (isLoading ? 0.5f : 2f);
			SendKeepAlive(isLoading);
		}
		BountyHunters.PartySize = _players.Count;
		WatchLocalPlayer();
		EnsureWorldObjects();
		_world.Tick();
		_missions.Tick();
		_bodies.Tick();
		if (_teleportToHost)
		{
			TryTeleportToHost();
		}
		if (IsMultiplayer)
		{
			if ((_stateTimer -= Time.unscaledDeltaTime) <= 0f)
			{
				_stateTimer = 1f / 15f;
				SendLocalState();
			}
			if ((_targetTimer -= Time.unscaledDeltaTime) <= 0f)
			{
				_targetTimer = 1f / 15f;
				SendTargetStates();
			}
			FlushTracers();
		}
		else
		{
			_tracers.Clear();
		}
	}

	private void Handle(CoopTransport.Event e)
	{
		switch (e.type)
		{
		case CoopTransport.EventType.Connected:
			if (IsHost)
			{
				_pendingHello[e.peer] = Time.unscaledTime;
			}
			else
			{
				SendHello();
			}
			break;
		case CoopTransport.EventType.Disconnected:
			if (IsHost)
			{
				_pendingHello.Remove(e.peer);
				CoopPlayer coopPlayer = _players.Find((CoopPlayer x) => !x.isLocal && x.peer == e.peer);
				if (coopPlayer != null)
				{
					RemovePlayer(coopPlayer, "left (" + (e.reason ?? "disconnected") + ")");
				}
			}
			else if (State == CoopState.Joining)
			{
				Fail("Couldn't connect: " + (e.reason ?? "no answer") + ".");
			}
			else
			{
				EndSession("Lost connection to the host (" + (e.reason ?? "disconnected") + "). You're back in your own world.");
			}
			break;
		case CoopTransport.EventType.Data:
		{
			if (e.data == null || e.data.Length == 0)
			{
				break;
			}
			if (e.data[0] == 39)
			{
				if (e.data.Length > 1 && e.data[1] == 1)
				{
					_transport?.Grace(e.peer, 120f);
				}
				break;
			}
			NetReader netReader = new NetReader(e.data);
			Msg type = (Msg)netReader.Byte();
			if (IsHost)
			{
				HandleOnHost(e.peer, type, netReader, e.data);
			}
			else
			{
				HandleOnClient(type, netReader, e.data);
			}
			break;
		}
		}
	}

	private void SendHello()
	{
		_w.Reset(Msg.Hello).Int(12).String(Application.version);
		CoopProfile.Local().Write(_w);
		_transport.Send(_transport.HostPeer, _w.Buffer, _w.Length, reliable: true);
	}

	private void HandleOnHost(ulong peer, Msg type, NetReader r, byte[] raw)
	{
		if (type == Msg.Hello)
		{
			HandleHello(peer, r);
			return;
		}
		CoopPlayer coopPlayer = _players.Find((CoopPlayer p) => !p.isLocal && p.peer == peer);
		if (coopPlayer == null || _world.OnHostMessage(coopPlayer, type, r, raw))
		{
			return;
		}
		if (CoopMissions.IsMissionMessage(type))
		{
			_missions.OnHostMessage(coopPlayer, type, r, raw);
			return;
		}
		if (CoopBodies.IsBodyMessage(type))
		{
			_bodies.OnHostMessage(coopPlayer, type, r, raw);
			return;
		}
		bool reliable = type != Msg.State && type != Msg.TargetState && type != Msg.Shot;
		switch (type)
		{
		case Msg.State:
		case Msg.Equip:
		case Msg.Shot:
		case Msg.Chat:
		case Msg.Profile:
			raw[1] = coopPlayer.id;
			ApplyPlayerMessage(type, new NetReader(raw, 1, raw.Length - 1));
			Relay(raw, peer, reliable);
			break;
		case Msg.TargetSpawn:
		case Msg.TargetState:
		case Msg.TargetDespawn:
		case Msg.TargetEvent:
			if (OwnerOf(r.Int()) == coopPlayer.id)
			{
				ApplyTargetMessage(type, new NetReader(raw, 1, raw.Length - 1));
				Relay(raw, peer, reliable);
			}
			break;
		case Msg.CrewRequest:
		{
			byte ask = r.Byte();
			string bountyId = r.String();
			BountyManager.HostHandleRequest((BountyManager.CrewAsk)ask, bountyId, coopPlayer.profile.DisplayName, coopPlayer.hasState ? new Vector3?(coopPlayer.position) : ((Vector3?)null));
			break;
		}
		case Msg.Revive:
		{
			byte b2 = r.Byte();
			if (b2 == LocalId)
			{
				Downed.ReviveFromCrew(r.String());
				break;
			}
			CoopPlayer coopPlayer3 = Find(b2);
			if (coopPlayer3 != null && !coopPlayer3.isLocal && coopPlayer3.peer != peer)
			{
				_transport.Send(coopPlayer3.peer, raw, raw.Length, reliable: true);
			}
			break;
		}
		case Msg.HunterDamage:
		{
			byte b3 = r.Byte();
			if (b3 == LocalId)
			{
				ApplyHunterDamage(r);
				break;
			}
			CoopPlayer coopPlayer4 = Find(b3);
			if (coopPlayer4 != null && !coopPlayer4.isLocal && coopPlayer4.peer != peer)
			{
				_transport.Send(coopPlayer4.peer, raw, raw.Length, reliable: true);
			}
			break;
		}
		case Msg.TargetDamage:
		case Msg.TargetStun:
		{
			byte b = OwnerOf(r.Int());
			if (b == LocalId)
			{
				NetReader r2 = new NetReader(raw, 1, raw.Length - 1);
				if (type == Msg.TargetDamage)
				{
					ApplyTargetDamage(r2);
				}
				else
				{
					ApplyTargetStun(r2);
				}
			}
			else
			{
				CoopPlayer coopPlayer2 = Find(b);
				if (coopPlayer2 != null && !coopPlayer2.isLocal)
				{
					_transport.Send(coopPlayer2.peer, raw, raw.Length, reliable: true);
				}
			}
			break;
		}
		}
	}

	private void HandleHello(ulong peer, NetReader r)
	{
		if (!_pendingHello.Remove(peer) && _players.Exists((CoopPlayer p) => p.peer == peer && !p.isLocal))
		{
			return;
		}
		int num = r.Int();
		string text = r.String();
		CoopProfile profile = CoopProfile.Read(r);
		string text2 = null;
		if (num != 12)
		{
			text2 = "Your game version doesn't match the host's. Both players need the same build.";
		}
		else if (_players.Count >= 4)
		{
			text2 = "That world is full (" + 4 + " hunters).";
		}
		byte b = 0;
		if (text2 == null)
		{
			for (byte b2 = 1; b2 < byte.MaxValue; b2++)
			{
				if (Find(b2) == null)
				{
					b = b2;
					break;
				}
			}
			if (b == 0)
			{
				text2 = "That world is full.";
			}
		}
		if (text2 != null)
		{
			_w.Reset(Msg.Kick).String(text2);
			_transport.Send(peer, _w.Buffer, _w.Length, reliable: true);
			_closing[peer] = Time.unscaledTime + 3f;
			Debug.LogWarning("[Coop] Refused " + profile.DisplayName + " (protocol " + num + ", version " + text + "): " + text2);
			return;
		}
		if (text != Application.version)
		{
			Debug.LogWarning("[Coop] " + profile.DisplayName + " runs game version " + text + ", host runs " + Application.version + ".");
		}
		CoopPlayer coopPlayer = new CoopPlayer
		{
			id = b,
			peer = peer,
			profile = profile,
			joinedAt = Time.unscaledTime
		};
		_w.Reset(Msg.Welcome).Byte(b).String((CityPlayerSpawner.Player != null) ? CityPlayerSpawner.Player.scene.name : GameFlow.GameScene);
		CyberpunkCityGenerator cyberpunkCityGenerator = UnityEngine.Object.FindAnyObjectByType<CyberpunkCityGenerator>();
		_w.Int((cyberpunkCityGenerator != null) ? cyberpunkCityGenerator.seed : 0);
		_w.Byte((byte)_players.Count);
		foreach (CoopPlayer player in _players)
		{
			_w.Byte(player.id);
			player.profile.Write(_w);
			_w.Bool(player.hasState).Vec3(player.position).Float(player.yaw)
				.Byte(player.flags)
				.String(player.heldItem)
				.String(player.heldName)
				.Color(player.heldColor)
				.Byte(player.heldKind)
				.Int(player.space);
		}
		_w.Int(_targets.Count);
		foreach (TargetRec value in _targets.Values)
		{
			WriteTargetSpawn(_w, value);
		}
		List<BountyManager.CrewUpdate> list = BountyManager.CrewSnapshot();
		_w.Int(list.Count);
		foreach (BountyManager.CrewUpdate item in list)
		{
			WriteCrewUpdate(_w, item);
		}
		_transport.Send(peer, _w.Buffer, _w.Length, reliable: true);
		_world.SendSnapshot(peer);
		_missions.SendAllTo(peer);
		_bodies.SendAllTo(peer);
		_w.Reset(Msg.PlayerJoined).Byte(b);
		profile.Write(_w);
		foreach (CoopPlayer player2 in _players)
		{
			if (!player2.isLocal)
			{
				_transport.Send(player2.peer, _w.Buffer, _w.Length, reliable: true);
			}
		}
		_players.Add(coopPlayer);
		OnPlayerAdded(coopPlayer);
		_lastHeld = null;
	}

	private void Relay(byte[] raw, ulong exceptPeer, bool reliable)
	{
		foreach (CoopPlayer player in _players)
		{
			if (!player.isLocal && player.peer != exceptPeer)
			{
				_transport.Send(player.peer, raw, raw.Length, reliable);
			}
		}
	}

	private void RemovePlayer(CoopPlayer p, string why)
	{
		if (!_players.Remove(p))
		{
			return;
		}
		Debug.Log("[Coop] " + p.profile.DisplayName + " " + why);
		if (p.avatar != null)
		{
			UnityEngine.Object.Destroy(p.avatar.gameObject);
		}
		DropTargetsOf(p.id);
		if (IsHost)
		{
			_world.OnPlayerLeft(p.id);
		}
		_missions.OnPlayerLeft(p.id);
		_bodies.OnPlayerLeft(p.id);
		if (IsHost && _transport != null)
		{
			_w.Reset(Msg.PlayerLeft).Byte(p.id).String(why ?? "left");
			foreach (CoopPlayer player in _players)
			{
				if (!player.isLocal)
				{
					_transport.Send(player.peer, _w.Buffer, _w.Length, reliable: true);
				}
			}
		}
		SystemMessage(p.profile.DisplayName + " " + (why ?? "left") + ".");
		UpdatePresence();
		CoopSession.Changed?.Invoke();
	}

	private void HandleOnClient(Msg type, NetReader r, byte[] raw)
	{
		if (_world.OnClientMessage(type, r, raw))
		{
			return;
		}
		if (CoopMissions.IsMissionMessage(type))
		{
			_missions.OnClientMessage(type, r);
			return;
		}
		if (CoopBodies.IsBodyMessage(type))
		{
			_bodies.OnClientMessage(type, r);
			return;
		}
		switch (type)
		{
		case Msg.Welcome:
			HandleWelcome(r);
			break;
		case Msg.PlayerJoined:
		{
			byte id = r.Byte();
			CoopProfile profile = CoopProfile.Read(r);
			if (Find(id) == null)
			{
				CoopPlayer coopPlayer2 = new CoopPlayer
				{
					id = id,
					profile = profile,
					joinedAt = Time.unscaledTime
				};
				_players.Add(coopPlayer2);
				OnPlayerAdded(coopPlayer2);
			}
			break;
		}
		case Msg.PlayerLeft:
		{
			CoopPlayer coopPlayer = Find(r.Byte());
			string why = r.String();
			if (coopPlayer != null && !coopPlayer.isLocal)
			{
				RemovePlayer(coopPlayer, why);
			}
			break;
		}
		case Msg.Kick:
		{
			string text = r.String();
			if (State == CoopState.Joining)
			{
				Fail(text);
			}
			else
			{
				EndSession(text);
			}
			break;
		}
		case Msg.State:
		case Msg.Equip:
		case Msg.Shot:
		case Msg.Chat:
		case Msg.Profile:
			ApplyPlayerMessage(type, r);
			break;
		case Msg.TargetSpawn:
		case Msg.TargetState:
		case Msg.TargetDespawn:
		case Msg.TargetEvent:
			ApplyTargetMessage(type, r);
			break;
		case Msg.TargetDamage:
			ApplyTargetDamage(r);
			break;
		case Msg.TargetStun:
			ApplyTargetStun(r);
			break;
		case Msg.CrewUpdate:
			BountyManager.GuestApply(ReadCrewUpdate(r));
			break;
		case Msg.HunterDamage:
			if (r.Byte() == LocalId)
			{
				ApplyHunterDamage(r);
			}
			break;
		case Msg.Revive:
			if (r.Byte() == LocalId)
			{
				Downed.ReviveFromCrew(r.String());
			}
			break;
		case Msg.CrewRequest:
		case Msg.WorldClock:
		case Msg.ElevatorPress:
		case Msg.ElevatorState:
		case Msg.Traffic:
		case Msg.VehicleRequest:
		case Msg.VehicleOwner:
		case Msg.VehicleState:
		case Msg.VehicleReturn:
		case Msg.PickupSpawn:
		case Msg.PickupTake:
		case Msg.PickupTaken:
		case Msg.WorldSnapshot:
		case Msg.OwnedCarSpawn:
		case Msg.OwnedCarRemove:
			break;
		}
	}

	private void HandleWelcome(NetReader r)
	{
		if (State != CoopState.Joining)
		{
			return;
		}
		LocalId = r.Byte();
		string text = r.String();
		int num = r.Int();
		int num2 = r.Byte();
		_players.Clear();
		for (int i = 0; i < num2; i++)
		{
			CoopPlayer coopPlayer = new CoopPlayer
			{
				id = r.Byte(),
				profile = CoopProfile.Read(r),
				joinedAt = Time.unscaledTime
			};
			coopPlayer.isHost = coopPlayer.id == 0;
			coopPlayer.hasState = r.Bool();
			coopPlayer.position = r.Vec3();
			coopPlayer.yaw = r.Float();
			coopPlayer.flags = r.Byte();
			coopPlayer.heldItem = r.String();
			coopPlayer.heldName = r.String();
			coopPlayer.heldColor = r.Color();
			coopPlayer.heldKind = r.Byte();
			coopPlayer.space = r.Int();
			_players.Add(coopPlayer);
			RecentHunters.Remember(coopPlayer.profile);
		}
		_players.Add(new CoopPlayer
		{
			id = LocalId,
			isLocal = true,
			profile = CoopProfile.Local(),
			joinedAt = Time.unscaledTime
		});
		int num3 = r.Int();
		for (int j = 0; j < num3; j++)
		{
			ApplyTargetSpawn(r);
		}
		int num4 = r.Int();
		List<BountyManager.CrewUpdate> list = new List<BountyManager.CrewUpdate>(num4);
		for (int k = 0; k < num4; k++)
		{
			list.Add(ReadCrewUpdate(r));
		}
		State = CoopState.Connected;
		_teleportToHost = true;
		_lastHeld = null;
		BountyHunters.PartySize = _players.Count;
		BountyManager.JoinAsGuest(list);
		_world.Begin(host: false);
		_missions.Begin();
		_bodies.Begin();
		RegisterExistingTargets();
		CoopPlayer host = Host;
		SystemMessage("You joined " + ((host != null) ? (host.profile.DisplayName + "'s") : "a") + " world.");
		UpdatePresence();
		CoopSession.Changed?.Invoke();
		CyberpunkCityGenerator cyberpunkCityGenerator = UnityEngine.Object.FindAnyObjectByType<CyberpunkCityGenerator>();
		if (cyberpunkCityGenerator != null && num != 0 && cyberpunkCityGenerator.seed != num)
		{
			Debug.LogWarning($"[Coop] The host's city seed ({num}) differs from yours ({cyberpunkCityGenerator.seed}); the cities won't match.");
		}
		if (CityPlayerSpawner.Player == null || CityPlayerSpawner.Player.scene.name != text)
		{
			if (CityPlayerSpawner.Player == null && !SaveSystem.HasSave && MainMenuController.StartNewGameToJoin())
			{
				Toast("Pick your hunter. After the intro and the tutorial you'll join " + ((host != null) ? host.profile.DisplayName : "your friend") + ".");
				return;
			}
			GameFlow.Launch = LaunchMode.Auto;
			GameRuntime.Ensure().LoadScene(GameFlow.CanLoad(text) ? text : GameFlow.GameScene);
		}
	}

	private void ApplyPlayerMessage(Msg type, NetReader r)
	{
		CoopPlayer coopPlayer = Find(r.Byte());
		if (coopPlayer == null || coopPlayer.isLocal)
		{
			return;
		}
		switch (type)
		{
		case Msg.State:
			coopPlayer.position = r.Vec3();
			coopPlayer.yaw = r.Float();
			coopPlayer.pitch = r.Float();
			coopPlayer.speed = r.Float();
			coopPlayer.flags = r.Byte();
			coopPlayer.flags2 = r.Byte();
			coopPlayer.space = r.Int();
			coopPlayer.hasState = true;
			if (coopPlayer.avatar != null)
			{
				coopPlayer.avatar.PushState(coopPlayer.position, coopPlayer.yaw, coopPlayer.pitch, coopPlayer.speed, coopPlayer.flags);
			}
			break;
		case Msg.Equip:
			coopPlayer.heldItem = r.String();
			coopPlayer.heldName = r.String();
			coopPlayer.heldColor = r.Color();
			coopPlayer.heldKind = r.Byte();
			if (coopPlayer.avatar != null)
			{
				coopPlayer.avatar.SetHeld(coopPlayer.heldItem, coopPlayer.heldKind, coopPlayer.heldColor);
			}
			break;
		case Msg.Shot:
		{
			byte kind = r.Byte();
			Color color = r.Color();
			int num = r.Byte();
			List<(Vector3, Vector3)> list = new List<(Vector3, Vector3)>(num);
			for (int i = 0; i < num; i++)
			{
				list.Add((r.Vec3(), r.Vec3()));
			}
			if (coopPlayer.avatar != null)
			{
				coopPlayer.avatar.PlayShot(kind, color, list);
			}
			break;
		}
		case Msg.Chat:
			ApplyChat(coopPlayer.id, r.String());
			break;
		case Msg.Profile:
			coopPlayer.profile = CoopProfile.Read(r);
			if (coopPlayer.avatar != null)
			{
				coopPlayer.avatar.SetProfile(coopPlayer);
			}
			RecentHunters.Remember(coopPlayer.profile);
			CoopSession.Changed?.Invoke();
			break;
		}
	}

	private void ApplyChat(byte id, string text)
	{
		CoopPlayer coopPlayer = Find(id);
		CoopSession.ChatReceived?.Invoke((coopPlayer != null) ? coopPlayer.profile.DisplayName : "?", text, coopPlayer?.Color ?? Color.white);
	}

	private void OnPlayerAdded(CoopPlayer p)
	{
		RecentHunters.Remember(p.profile);
		SystemMessage(p.profile.DisplayName + " (" + p.profile.IdLabel + ") joined " + (IsHost ? "your" : "the") + " world.");
		HUDAudio.Play(HUDAudio.Pickup, 0.7f, 0.8f);
		UpdatePresence();
		CoopSession.Changed?.Invoke();
	}

	private void WatchLocalPlayer()
	{
		GameObject player = CityPlayerSpawner.Player;
		HeldItemController heldItemController = ((player != null) ? player.GetComponent<HeldItemController>() : null);
		if (!(heldItemController == _watchedHeld))
		{
			if (_watchedHeld != null)
			{
				_watchedHeld.Fired -= OnLocalFired;
			}
			_watchedHeld = heldItemController;
			if (_watchedHeld != null)
			{
				_watchedHeld.Fired += OnLocalFired;
			}
		}
	}

	private void SendLocalState()
	{
		GameObject player = CityPlayerSpawner.Player;
		if (player == null || !GameFlow.InGame)
		{
			return;
		}
		CityPlayerController component = player.GetComponent<CityPlayerController>();
		PlayerHealth component2 = player.GetComponent<PlayerHealth>();
		CharacterController component3 = player.GetComponent<CharacterController>();
		float num = 0f;
		if (component != null && component.playerCamera != null)
		{
			num = component.playerCamera.transform.localEulerAngles.x;
			if (num > 180f)
			{
				num -= 360f;
			}
		}
		byte b = 0;
		if (component2 == null || component2.IsAlive)
		{
			b |= 1;
		}
		if (component != null && component.flashlight != null && component.flashlight.enabled)
		{
			b |= 2;
		}
		if (!player.activeInHierarchy || Away())
		{
			b |= 4;
		}
		if (PauseMenu.IsPaused)
		{
			b |= 8;
		}
		if (BountyHunters.LocalHidden)
		{
			b |= 0x10;
		}
		if (CityPlayerDriver.LocalVehicle != null)
		{
			b |= 0x20;
		}
		HeldItemController component4 = player.GetComponent<HeldItemController>();
		if (component4 != null && component4.ReloadProgress >= 0f)
		{
			b |= 0x40;
		}
		if (component4 != null && component4.UseProgress >= 0f)
		{
			b |= 0x80;
		}
		Vector3 vector = ((component3 != null && component3.enabled) ? component3.velocity : Vector3.zero);
		float magnitude = new Vector2(vector.x, vector.z).magnitude;
		CoopPlayer local = Local;
		byte b2 = 0;
		if (component2 != null && component2.Downed)
		{
			b2 |= 1;
		}
		if (Downed.WithEmts)
		{
			b2 |= 2;
		}
		int localSpace = BountyHunters.LocalSpace;
		if (local != null)
		{
			local.position = player.transform.position;
			local.yaw = player.transform.eulerAngles.y;
			local.flags = b;
			local.flags2 = b2;
			local.space = localSpace;
			local.hasState = true;
		}
		_w.Reset(Msg.State).Byte(LocalId).Vec3(player.transform.position)
			.Float(player.transform.eulerAngles.y)
			.Float(num)
			.Float(magnitude)
			.Byte(b)
			.Byte(b2)
			.Int(localSpace);
		SendToOthers(reliable: false);
		PlayerInventory component5 = player.GetComponent<PlayerInventory>();
		ItemDefinition itemDefinition = ((!(component5 != null) || component5.Hotbar == null) ? null : component5.SelectedStack?.Item);
		string text = ((itemDefinition != null) ? SaveSystem.KeyOf(itemDefinition) : "");
		if (text != _lastHeld)
		{
			_lastHeld = text;
			byte b3 = HeldKind(itemDefinition);
			Color color = ((itemDefinition is WeaponDefinition weaponDefinition) ? weaponDefinition.muzzleColor : ((itemDefinition != null) ? itemDefinition.iconTint : Color.white));
			if (local != null)
			{
				local.heldItem = text;
				local.heldName = ((itemDefinition != null) ? itemDefinition.DisplayName : "");
				local.heldColor = color;
				local.heldKind = b3;
			}
			_w.Reset(Msg.Equip).Byte(LocalId).String(text)
				.String((itemDefinition != null) ? itemDefinition.DisplayName : "")
				.Color(color)
				.Byte(b3);
			SendToOthers(reliable: true);
		}
	}

	private static byte HeldKind(ItemDefinition item)
	{
		if (item == null)
		{
			return 0;
		}
		if (item is WeaponDefinition weaponDefinition)
		{
			if (!weaponDefinition.melee)
			{
				if (weaponDefinition.pellets <= 1)
				{
					return 1;
				}
				return 2;
			}
			return 3;
		}
		return 4;
	}

	private void OnTracer(Vector3 from, Vector3 to, Color color)
	{
		if (IsMultiplayer && _tracers.Count < 16)
		{
			_tracers.Add((from, to, color));
		}
	}

	private void OnLocalFired()
	{
		if (!IsMultiplayer)
		{
			return;
		}
		PlayerInventory playerInventory = ((CityPlayerSpawner.Player != null) ? CityPlayerSpawner.Player.GetComponent<PlayerInventory>() : null);
		ItemDefinition obj = ((!(playerInventory != null)) ? null : playerInventory.SelectedStack?.Item);
		byte v = HeldKind(obj);
		Color c = ((obj is WeaponDefinition weaponDefinition) ? weaponDefinition.muzzleColor : Color.white);
		_w.Reset(Msg.Shot).Byte(LocalId).Byte(v)
			.Color(c)
			.Byte((byte)_tracers.Count);
		foreach (var tracer in _tracers)
		{
			_w.Vec3(tracer.from).Vec3(tracer.to);
		}
		_tracers.Clear();
		SendToOthers(reliable: false);
	}

	private void FlushTracers()
	{
		_tracers.Clear();
	}

	internal void SendWorld(NetWriter w, bool reliable)
	{
		if (_transport == null)
		{
			return;
		}
		if (IsHost)
		{
			foreach (CoopPlayer player in _players)
			{
				if (!player.isLocal)
				{
					_transport.Send(player.peer, w.Buffer, w.Length, reliable);
				}
			}
			return;
		}
		if (State == CoopState.Connected)
		{
			_transport.Send(_transport.HostPeer, w.Buffer, w.Length, reliable);
		}
	}

	internal void SendWorldTo(ulong peer, NetWriter w, bool reliable)
	{
		if (_transport != null && IsHost)
		{
			_transport.Send(peer, w.Buffer, w.Length, reliable);
		}
	}

	internal void RelayWorld(byte[] raw, ulong exceptPeer, bool reliable)
	{
		if (_transport != null && IsHost)
		{
			Relay(raw, exceptPeer, reliable);
		}
	}

	internal void SendTo(ulong peer, NetWriter w, bool reliable)
	{
		SendWorldTo(peer, w, reliable);
	}

	internal void SendRawTo(ulong peer, byte[] raw, bool reliable)
	{
		if (_transport != null && IsHost)
		{
			_transport.Send(peer, raw, raw.Length, reliable);
		}
	}

	internal void RelayRaw(byte[] raw, ulong exceptPeer, bool reliable)
	{
		RelayWorld(raw, exceptPeer, reliable);
	}

	internal void RelayFrom(ulong exceptPeer, NetWriter w, bool reliable)
	{
		if (_transport == null || !IsHost)
		{
			return;
		}
		foreach (CoopPlayer player in _players)
		{
			if (!player.isLocal && player.peer != exceptPeer)
			{
				_transport.Send(player.peer, w.Buffer, w.Length, reliable);
			}
		}
	}

	private static bool Away()
	{
		if (CityPlayerController.Active == null)
		{
			if (!IntroCinematic.Playing)
			{
				return StoryFinale.Choosing;
			}
			return true;
		}
		return false;
	}

	private void OnLeveledUp(int level, int points)
	{
		OnAccountChanged();
	}

	private static int LevelOfHunter(IBountyHunter h)
	{
		if (h is RemotePlayer remotePlayer && remotePlayer != null && remotePlayer.Player != null && remotePlayer.Player.profile.level > 0)
		{
			return remotePlayer.Player.profile.level;
		}
		return BossLevel.LocalLevel;
	}

	private void SendKeepAlive(bool loading)
	{
		_w.Reset(Msg.KeepAlive).Byte(loading ? ((byte)1) : ((byte)0));
		SendToOthers(loading);
	}

	private void SendToOthers(bool reliable)
	{
		if (_transport == null)
		{
			return;
		}
		if (IsHost)
		{
			foreach (CoopPlayer player in _players)
			{
				if (!player.isLocal)
				{
					_transport.Send(player.peer, _w.Buffer, _w.Length, reliable);
				}
			}
			return;
		}
		if (State == CoopState.Connected)
		{
			_transport.Send(_transport.HostPeer, _w.Buffer, _w.Length, reliable);
		}
	}

	private void TryTeleportToHost()
	{
		if (!GameFlow.InGame)
		{
			return;
		}
		CoopPlayer host = Host;
		if (host == null || !host.hasState)
		{
			return;
		}
		CityPlayerController active = CityPlayerController.Active;
		if (active == null)
		{
			return;
		}
		string displayName = host.profile.DisplayName;
		if (!StoryState.TutorialDone || Tutorial.Running)
		{
			Wait("Finish the tutorial in your apartment first: then you'll join " + displayName + ".");
			return;
		}
		if (CityZones.OffStreets)
		{
			Wait("You'll join " + displayName + " when you're out of this mission.");
			return;
		}
		if (host.space != 0 || host.position.y > 1000f)
		{
			CrewMissionSpec crewMissionSpec = _missions.SpecOf(host.space);
			if (crewMissionSpec == null)
			{
				Wait(displayName + " is in a mission: you'll join them when they're back on the street.");
				return;
			}
			Vector3 vector = StoryMissionRunner.Ground(crewMissionSpec.exit) + Vector3.up * 0.05f;
			Arrive(active, vector, Quaternion.LookRotation(Flat(crewMissionSpec.doorPos - vector, crewMissionSpec.doorForward), Vector3.up), displayName + " is in a mission: walk into the CREW beacon by the door to join them.");
			return;
		}
		Quaternion quaternion = Quaternion.Euler(0f, host.yaw, 0f);
		Vector3 position = host.position;
		string message = "You're in " + displayName + "'s world.";
		bool flag = !CityZones.HasLayout || !CityZones.IsLocked(CityZones.ZoneAt(host.position));
		if ((!flag || Indoors(host.position)) && CityZones.HasLayout && CityZones.NearestOpenPoint(host.position, out var point))
		{
			position = StoryMissionRunner.Ground(point);
			message = (flag ? (displayName + " is indoors: you're on the street outside.") : (displayName + " is in a district you can't enter yet (level " + CityZones.DefinitionAt(host.position).requiredLevel + "): you're at the nearest street you can."));
			Arrive(active, position + Vector3.up * 0.05f, Quaternion.LookRotation(Flat(host.position - position, Vector3.forward), Vector3.up), message);
		}
		else
		{
			position = host.position + quaternion * new Vector3(1.4f * ((LocalId % 2 == 0) ? (-1f) : 1f), 0f, 1.2f);
			position = ((!Physics.Raycast(position + Vector3.up * 1.5f, Vector3.down, out var hitInfo, 4f, -5, QueryTriggerInteraction.Ignore) || !(Mathf.Abs(hitInfo.point.y - host.position.y) < 1.2f) || Physics.Linecast(host.position + Vector3.up * 1.2f, hitInfo.point + Vector3.up * 1.2f, -5, QueryTriggerInteraction.Ignore)) ? host.position : hitInfo.point);
			Arrive(active, position + Vector3.up * 0.05f, Quaternion.LookRotation(Flat(host.position - position + quaternion * Vector3.forward * 0.01f, quaternion * Vector3.forward), Vector3.up), message);
		}
	}

	private void Wait(string message)
	{
		if (!_toldToWait)
		{
			_toldToWait = true;
			Toast(message);
		}
	}

	private void Arrive(CityPlayerController pc, Vector3 at, Quaternion facing, string message)
	{
		_teleportToHost = false;
		_toldToWait = false;
		CharacterController component = pc.GetComponent<CharacterController>();
		float radius = ((component != null) ? component.radius : 0.35f);
		float height = ((component != null) ? component.height : 1.8f);
		if (SafeSpot.Find(at, radius, height, 5f, pc.transform, out var feet))
		{
			at = feet + Vector3.up * 0.02f;
		}
		pc.Teleport(at, facing);
		Toast(message);
	}

	private static Vector3 Flat(Vector3 v, Vector3 fallback)
	{
		v.y = 0f;
		if (v.sqrMagnitude > 0.0001f)
		{
			return v.normalized;
		}
		fallback.y = 0f;
		if (!(fallback.sqrMagnitude > 0.0001f))
		{
			return Vector3.forward;
		}
		return fallback.normalized;
	}

	private static bool Indoors(Vector3 p)
	{
		return Physics.Raycast(p + Vector3.up * 1.9f, Vector3.up, 40f, -5, QueryTriggerInteraction.Ignore);
	}

	private void RegisterExistingTargets()
	{
		BountyTarget[] array = UnityEngine.Object.FindObjectsByType<BountyTarget>();
		foreach (BountyTarget bountyTarget in array)
		{
			if (!bountyTarget.IsRemote && !_owned.ContainsKey(bountyTarget))
			{
				OnTargetSpawned(bountyTarget);
			}
		}
	}

	private void OnTargetSpawned(BountyTarget t)
	{
		if (!(t == null) && !t.IsRemote && !(t.Definition == null))
		{
			bool storyEncounter = t.Definition.storyEncounter;
			if ((!storyEncounter || !string.IsNullOrEmpty(t.Definition.netRecipe)) && (State == CoopState.Hosting || State == CoopState.Connected))
			{
				TargetRec targetRec = new TargetRec
				{
					id = ((LocalId << 24) | (_targetCounter++ & 0xFFFFFF)),
					owner = LocalId,
					bountyId = (storyEncounter ? ("story:" + t.Definition.netRecipe) : t.Definition.Id),
					local = t,
					space = t.Space
				};
				ReadLocal(targetRec);
				_targets[targetRec.id] = targetRec;
				_owned[t] = targetRec;
				_w.Reset(Msg.TargetSpawn);
				WriteTargetSpawn(_w, targetRec);
				SendToOthers(reliable: true);
			}
		}
	}

	private void OnTargetRemoved(BountyTarget t)
	{
		if (!(t == null) && _owned.TryGetValue(t, out var value))
		{
			_owned.Remove(t);
			_targets.Remove(value.id);
			_w.Reset(Msg.TargetDespawn).Int(value.id);
			SendToOthers(reliable: true);
		}
	}

	private static byte OwnerOf(int targetId)
	{
		return (byte)((uint)targetId >> 24);
	}

	private static void ReadLocal(TargetRec rec)
	{
		BountyTarget local = rec.local;
		rec.pos = local.transform.position;
		rec.yaw = local.transform.eulerAngles.y;
		rec.speed = ((local.Rig != null) ? local.Rig.MoveSpeed : 0f);
		rec.health = local.Health;
		rec.maxHealth = local.MaxHealth;
		rec.dead = !local.IsAlive;
		rec.engaged = local.Engaged;
		rec.glow = local.NetGlow;
	}

	private static void WriteTargetSpawn(NetWriter w, TargetRec rec)
	{
		w.Int(rec.id).Byte(rec.owner).String(rec.bountyId)
			.Vec3(rec.pos)
			.Float(rec.yaw)
			.Float(rec.health)
			.Float(rec.maxHealth)
			.Bool(rec.dead)
			.Int(rec.space);
	}

	private void SendTargetStates()
	{
		foreach (TargetRec value in _owned.Values)
		{
			if (!(value.local == null))
			{
				ReadLocal(value);
				bool reliable = value.dead && !value.deadSent;
				if (!value.dead || !value.deadSent)
				{
					value.deadSent |= value.dead;
					byte v = (byte)((value.dead ? 1u : 0u) | (uint)(value.engaged ? 2 : 0));
					_w.Reset(Msg.TargetState).Int(value.id).Vec3(value.pos)
						.Float(value.yaw)
						.Float(value.speed)
						.Float(value.health)
						.Float(value.maxHealth)
						.Byte(v)
						.Float(value.glow.r)
						.Float(value.glow.g)
						.Float(value.glow.b);
					SendToOthers(reliable);
				}
			}
		}
	}

	private void ApplyTargetMessage(Msg type, NetReader r)
	{
		switch (type)
		{
		case Msg.TargetSpawn:
			ApplyTargetSpawn(r);
			break;
		case Msg.TargetState:
		{
			int key2 = r.Int();
			if (_targets.TryGetValue(key2, out var value2) && value2.owner != LocalId)
			{
				value2.pos = r.Vec3();
				value2.yaw = r.Float();
				value2.speed = r.Float();
				value2.health = r.Float();
				value2.maxHealth = r.Float();
				byte b = r.Byte();
				value2.dead = (b & 1) != 0;
				value2.engaged = (b & 2) != 0;
				value2.glow = new Color(r.Float(), r.Float(), r.Float(), 1f);
				PushState(value2);
			}
			break;
		}
		case Msg.TargetDespawn:
		{
			int key3 = r.Int();
			if (_targets.TryGetValue(key3, out var value3) && value3.owner != LocalId)
			{
				if (value3.remote != null)
				{
					UnityEngine.Object.Destroy(value3.remote.gameObject);
				}
				_targets.Remove(key3);
			}
			break;
		}
		case Msg.TargetEvent:
		{
			int key = r.Int();
			if (!_targets.TryGetValue(key, out var value) || value.owner == LocalId)
			{
				break;
			}
			switch ((TargetEventKind)r.Byte())
			{
			case TargetEventKind.Move:
			{
				BountyRig.Move move = (BountyRig.Move)r.Byte();
				float duration = r.Float();
				float impact = r.Float();
				if (value.remote != null)
				{
					value.remote.PlayNetworkMove(move, duration, impact);
				}
				break;
			}
			case TargetEventKind.Announce:
			{
				string text = r.String();
				if (value.remote != null)
				{
					value.remote.Announce(text);
				}
				break;
			}
			case TargetEventKind.Fx:
				BountyFX.Replay(value.remote, ReadFx(r));
				break;
			}
			break;
		}
		}
	}

	private static void PushState(TargetRec rec)
	{
		if (rec.remote != null)
		{
			rec.remote.ApplyNetworkState(rec.pos, rec.yaw, rec.speed, rec.health, rec.maxHealth, rec.dead, rec.engaged, rec.glow);
		}
	}

	private bool TryOwned(BountyTarget t, out TargetRec rec)
	{
		rec = null;
		if (t != null && !t.IsRemote && IsMultiplayer && _transport != null)
		{
			return _owned.TryGetValue(t, out rec);
		}
		return false;
	}

	private void OnTargetAnimated(BountyTarget t, BountyRig.Move move, float duration, float impact)
	{
		if (TryOwned(t, out var rec))
		{
			_w.Reset(Msg.TargetEvent).Int(rec.id).Byte(1)
				.Byte((byte)move)
				.Float(duration)
				.Float(impact);
			SendToOthers(reliable: true);
		}
	}

	private void OnTargetAnnounced(BountyTarget t, string text)
	{
		if (TryOwned(t, out var rec))
		{
			_w.Reset(Msg.TargetEvent).Int(rec.id).Byte(2)
				.String(text);
			SendToOthers(reliable: true);
		}
	}

	private void OnTargetFx(BountyTarget t, FxEvent e)
	{
		if (TryOwned(t, out var rec))
		{
			_w.Reset(Msg.TargetEvent).Int(rec.id).Byte(3);
			WriteFx(_w, e);
			SendToOthers(reliable: true);
		}
	}

	private static void WriteFx(NetWriter w, FxEvent e)
	{
		w.Byte((byte)e.kind).Byte(e.clip).Vec3(e.position)
			.Vec3(e.vector)
			.ColorHdr(e.color)
			.Float(e.a)
			.Float(e.b)
			.Float(e.c)
			.Float(e.d)
			.Float(e.e);
	}

	private static FxEvent ReadFx(NetReader r)
	{
		return new FxEvent
		{
			kind = (FxKind)r.Byte(),
			clip = r.Byte(),
			position = r.Vec3(),
			vector = r.Vec3(),
			color = r.ColorHdr(),
			a = r.Float(),
			b = r.Float(),
			c = r.Float(),
			d = r.Float(),
			e = r.Float()
		};
	}

	private void OnCrewRequest(BountyManager.CrewAsk ask, string bountyId)
	{
		if (State == CoopState.Connected && _transport != null)
		{
			_w.Reset(Msg.CrewRequest).Byte((byte)ask).String(bountyId);
			_transport.Send(_transport.HostPeer, _w.Buffer, _w.Length, reliable: true);
		}
	}

	private void OnCrewBroadcast(BountyManager.CrewUpdate u)
	{
		if (IsHost && _transport != null)
		{
			_w.Reset(Msg.CrewUpdate);
			WriteCrewUpdate(_w, u);
			SendToOthers(reliable: true);
		}
	}

	private static void WriteCrewUpdate(NetWriter w, BountyManager.CrewUpdate u)
	{
		w.Byte((byte)u.kind).String(u.bountyId).String(u.by)
			.ULong((ulong)u.reward)
			.Vec3(u.point)
			.Bool(u.quiet);
	}

	private static BountyManager.CrewUpdate ReadCrewUpdate(NetReader r)
	{
		return new BountyManager.CrewUpdate
		{
			kind = (BountyManager.CrewEvent)r.Byte(),
			bountyId = r.String(),
			by = r.String(),
			reward = (long)r.ULong(),
			point = r.Vec3(),
			quiet = r.Bool()
		};
	}

	public static void SendRevive(byte playerId)
	{
		CoopSession instance = Instance;
		if (instance == null || instance._transport == null || !IsMultiplayer || playerId == LocalId)
		{
			return;
		}
		CoopPlayer local = Local;
		string s = ((local != null) ? local.profile.DisplayName : "Your crewmate");
		instance._w.Reset(Msg.Revive).Byte(playerId).String(s);
		if (IsHost)
		{
			CoopPlayer coopPlayer = Find(playerId);
			if (coopPlayer != null && !coopPlayer.isLocal)
			{
				instance._transport.Send(coopPlayer.peer, instance._w.Buffer, instance._w.Length, reliable: true);
			}
		}
		else if (State == CoopState.Connected)
		{
			instance._transport.Send(instance._transport.HostPeer, instance._w.Buffer, instance._w.Length, reliable: true);
		}
	}

	public static void SendHunterDamage(byte playerId, float damage, Vector3 point, Vector3 knockback)
	{
		CoopSession instance = Instance;
		if (instance == null || instance._transport == null || !IsMultiplayer)
		{
			return;
		}
		if (playerId == LocalId)
		{
			BountyHunters.HitLocal(damage, point, knockback);
			return;
		}
		instance._w.Reset(Msg.HunterDamage).Byte(playerId).Float(damage)
			.Vec3(point)
			.Vec3(knockback);
		if (IsHost)
		{
			CoopPlayer coopPlayer = Find(playerId);
			if (coopPlayer != null && !coopPlayer.isLocal)
			{
				instance._transport.Send(coopPlayer.peer, instance._w.Buffer, instance._w.Length, reliable: true);
			}
		}
		else if (State == CoopState.Connected)
		{
			instance._transport.Send(instance._transport.HostPeer, instance._w.Buffer, instance._w.Length, reliable: true);
		}
	}

	private static void ApplyHunterDamage(NetReader r)
	{
		float damage = r.Float();
		Vector3 point = r.Vec3();
		Vector3 knockback = r.Vec3();
		BountyHunters.HitLocal(damage, point, knockback);
	}

	private void ApplyTargetSpawn(NetReader r)
	{
		TargetRec targetRec = new TargetRec
		{
			id = r.Int(),
			owner = r.Byte(),
			bountyId = r.String(),
			pos = r.Vec3(),
			yaw = r.Float(),
			health = r.Float(),
			maxHealth = r.Float(),
			dead = r.Bool(),
			space = r.Int()
		};
		targetRec.owner = OwnerOf(targetRec.id);
		if (targetRec.owner != LocalId || State != CoopState.Connected)
		{
			if (_targets.TryGetValue(targetRec.id, out var value) && value.remote != null)
			{
				UnityEngine.Object.Destroy(value.remote.gameObject);
			}
			_targets[targetRec.id] = targetRec;
		}
	}

	private void ApplyTargetDamage(NetReader r)
	{
		int key = r.Int();
		float amount = r.Float();
		Vector3 point = r.Vec3();
		Vector3 direction = r.Vec3();
		byte id = r.Byte();
		if (!_targets.TryGetValue(key, out var value) || value.local == null)
		{
			return;
		}
		CoopPlayer coopPlayer = Find(id);
		object obj;
		if (coopPlayer != null)
		{
			if (!coopPlayer.isLocal)
			{
				IBountyHunter avatar = coopPlayer.avatar;
				obj = avatar;
			}
			else
			{
				obj = BountyHunters.Local;
			}
		}
		else
		{
			obj = null;
		}
		IBountyHunter attacker = (IBountyHunter)obj;
		value.local.ApplyNetworkDamage(amount, point, direction, attacker);
	}

	private void OnRemoteTargetHit(BountyTarget target, float amount, Vector3 point, Vector3 dir)
	{
		TargetRec targetRec = RecOfCopy(target);
		if (targetRec != null)
		{
			_w.Reset(Msg.TargetDamage).Int(targetRec.id).Float(amount)
				.Vec3(point)
				.Vec3(dir)
				.Byte(LocalId);
			SendToOwner(targetRec);
		}
	}

	private void OnRemoteTargetStun(BountyTarget target, float seconds)
	{
		TargetRec targetRec = RecOfCopy(target);
		if (targetRec != null)
		{
			_w.Reset(Msg.TargetStun).Int(targetRec.id).Float(seconds);
			SendToOwner(targetRec);
		}
	}

	private void ApplyTargetStun(NetReader r)
	{
		int key = r.Int();
		float seconds = Mathf.Clamp(r.Float(), 0f, 10f);
		if (_targets.TryGetValue(key, out var value) && value.local != null)
		{
			value.local.Stun(seconds);
		}
	}

	private TargetRec RecOfCopy(BountyTarget copy)
	{
		foreach (TargetRec value in _targets.Values)
		{
			if (value.remote == copy)
			{
				return value;
			}
		}
		return null;
	}

	private void SendToOwner(TargetRec rec)
	{
		if (_transport == null)
		{
			return;
		}
		if (IsHost)
		{
			CoopPlayer coopPlayer = Find(rec.owner);
			if (coopPlayer != null && !coopPlayer.isLocal)
			{
				_transport.Send(coopPlayer.peer, _w.Buffer, _w.Length, reliable: true);
			}
		}
		else if (State == CoopState.Connected)
		{
			_transport.Send(_transport.HostPeer, _w.Buffer, _w.Length, reliable: true);
		}
	}

	private void DropTargetsOf(byte owner)
	{
		List<int> list = new List<int>();
		foreach (TargetRec value in _targets.Values)
		{
			if (value.owner == owner && value.local == null)
			{
				if (value.remote != null)
				{
					UnityEngine.Object.Destroy(value.remote.gameObject);
				}
				list.Add(value.id);
			}
		}
		foreach (int item in list)
		{
			_targets.Remove(item);
		}
	}

	private void EnsureWorldObjects()
	{
		if (CityPlayerSpawner.Player == null)
		{
			return;
		}
		CoopChat.Ensure();
		foreach (CoopPlayer player in _players)
		{
			if (!player.isLocal && !(player.avatar != null))
			{
				player.avatar = RemotePlayer.Create(player);
			}
		}
		foreach (TargetRec value in _targets.Values)
		{
			if (value.owner == LocalId)
			{
				continue;
			}
			if (value.space != BountyHunters.LocalSpace)
			{
				if (value.remote != null)
				{
					UnityEngine.Object.Destroy(value.remote.gameObject);
					value.remote = null;
				}
			}
			else
			{
				if (value.remote != null)
				{
					continue;
				}
				bool flag = value.bountyId != null && value.bountyId.StartsWith("story:", StringComparison.Ordinal);
				BountyDefinition bountyDefinition = (flag ? StoryEnemies.FromRecipe(value.bountyId.Substring("story:".Length)) : BountyManager.Find(value.bountyId));
				if (bountyDefinition == null)
				{
					continue;
				}
				value.remote = BountyTarget.CreateRemote(bountyDefinition, value.pos, Quaternion.Euler(0f, value.yaw, 0f));
				value.remote.Space = value.space;
				PushState(value);
				if (flag)
				{
					if (bountyDefinition.threat >= ThreatLevel.High && !value.dead)
					{
						BountyHUD.Featured = value.remote;
					}
				}
				else if (State == CoopState.Connected && value.owner == 0)
				{
					BountyManager.LinkCrewTarget(value.remote);
				}
			}
		}
	}

	private void UpdatePresence()
	{
		CoopProfile coopProfile = CoopProfile.Local();
		SteamService.SetPresence(status: State switch
		{
			CoopState.Hosting => "Hosting a world (" + _players.Count + "/" + 4 + ")", 
			CoopState.Connected => "In " + ((Host != null) ? Host.profile.DisplayName : "a friend") + "'s world", 
			CoopState.Joining => "Joining a friend", 
			_ => (CityPlayerSpawner.Player != null) ? "Hunting solo" : "In the main menu", 
		}, hscHandle: coopProfile.handle, hscId: coopProfile.hscId);
		if (IsHost)
		{
			SteamService.SetLobbyData("host", coopProfile.DisplayName);
		}
	}

	private static string PauseStatus()
	{
		if (!IsMultiplayer)
		{
			return null;
		}
		CoopPlayer host = Host;
		return "CO-OP  //  " + _players.Count + " hunters in " + (IsHost ? "your" : ((host != null) ? (host.profile.DisplayName + "'s") : "this")) + " world  //  shared contracts, elevators, traffic and cars  //  bosses scaled for " + _players.Count + "  //  the world keeps running while paused";
	}

	private static void SystemMessage(string text)
	{
		Debug.Log("[Coop] " + text);
		CoopSession.ChatReceived?.Invoke(null, text, HUDTheme.Accent);
	}

	private static void Toast(string text)
	{
		SystemMessage(text);
		HUDMessages.Show(text, HUDTheme.Accent);
	}
}
