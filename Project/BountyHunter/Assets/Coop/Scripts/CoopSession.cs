using System;
using System.Collections.Generic;
using System.Net;
using Bounties;
using CyberpunkCity;
using Devices;
using GameHUD;
using GameMenu;
using UnityEngine;

namespace Coop
{
    public enum CoopState { Offline, Hosting, Joining, Connected }

    /// <summary>
    /// Co-op multiplayer: host your world and invite Steam friends, or join a friend's world. Every player brings
    /// their own character (their saved inventory, health, HSC account and money) and keeps saving it to their own
    /// save. The city is identical for everyone (same seed), so only people and bounties need sharing:
    /// - players: position / look / held item / flashlight, shots (tracers and sounds), chat;
    /// - bounties: joining a world puts you in the host's game. The host's game runs every bounty (AI, abilities)
    ///   and they fight every hunter there; the others see copies (moves, call-outs and effects are replayed) and
    ///   their hits go to the host. Contracts are crew contracts (see <see cref="BountyManager.Role"/>): whoever
    ///   accepts one, everyone holds it; whoever turns the body in, everyone is paid into their own bank.
    /// - the story: a guest plays the host's story while they're here (the host's mission, door and calls; see
    ///   <see cref="CoopMissions"/>). The guest's own missions and contracts wait at home and come back exactly as they
    ///   were when they leave; everything they earned or bought here (money, XP, guns, cars, items) is theirs to keep.
    /// - districts: one any hunter here may enter is open to the whole crew (<see cref="Districts.CityZones.CrewLevel"/>).
    /// - difficulty: bosses get tougher with every hunter in the lobby (<see cref="BountyHunters.PartySize"/>).
    ///
    /// The host relays everything (star topology). Steam = <see cref="SteamTransport"/>, LAN / same-PC testing =
    /// <see cref="DirectTransport"/>.
    /// </summary>
    public class CoopSession : MonoBehaviour
    {
        public const int Protocol = 13;   // 10: mission grunt recipes carry the room size, keep-alives; 11: hotel elevators (the elevator list grew), bounty bodies (BodyState / BodyGrab); 12: traffic drivers shot dead (DriverKilled); 13: guests play the host's story (StoryProgress), own contracts wait at home
        public const int MaxPlayers = 4;
        const float StateRate = 1f / 15f, TargetRate = 1f / 15f;

        /// <summary>LAN / direct-connect port.</summary>
        public static int DirectPort = DirectTransport.DefaultPort;
        /// <summary>Address the LAN host listens on (null = every network card). Tests use loopback.</summary>
        public static IPAddress DirectBind;

        public static CoopSession Instance { get; private set; }
        public static CoopState State { get; private set; }
        public static bool IsHost => State == CoopState.Hosting;
        /// <summary>Someone else is in the world with you.</summary>
        public static bool IsMultiplayer => (State == CoopState.Hosting && Players.Count > 1) || State == CoopState.Connected;
        public static byte LocalId { get; private set; }
        public static IReadOnlyList<CoopPlayer> Players => _players;
        /// <summary>"Steam" / "LAN 192.168.1.4:7777" while a session is running.</summary>
        public static string TransportName => Instance != null && Instance._transport != null ? Instance._transport.Describe : "";
        /// <summary>Why the last connection attempt failed (shown on the Social tab).</summary>
        public static string LastError { get; private set; }

        /// <summary>Players, state or profiles changed.</summary>
        public static event Action Changed;
        /// <summary>A chat line: (sender name or null for system messages, text, colour).</summary>
        public static event Action<string, string, Color> ChatReceived;

        static readonly List<CoopPlayer> _players = new List<CoopPlayer>();

        CoopTransport _transport;
        CoopWorld _world;
        CoopMissions _missions;
        CoopBodies _bodies;   // bounty bodies carried to the police (protocol 11)
        readonly List<CoopTransport.Event> _events = new List<CoopTransport.Event>();
        readonly NetWriter _w = new NetWriter();
        readonly Dictionary<ulong, float> _pendingHello = new Dictionary<ulong, float>();
        readonly Dictionary<ulong, float> _closing = new Dictionary<ulong, float>();   // refused: closed once the reason had time to arrive
        float _joinStarted, _stateTimer, _targetTimer, _presenceTimer, _keepAliveTimer;
        bool _wasLoading;
        bool _teleportToHost, _toldToWait, _creatingLobby;
        ulong _pendingInvite;
        string _lastHeld;

        sealed class TargetRec
        {
            public int id;
            public byte owner;
            public string bountyId;
            public Vector3 pos;
            public float yaw, speed, health, maxHealth;
            public bool dead, deadSent, engaged;
            public Color glow;
            /// <summary>0 = on the streets; otherwise the story arena it fights in (only crewmates in there see it).</summary>
            public int space;
            public BountyTarget local;    // ours: the real, simulated bounty
            public BountyTarget remote;   // someone else's: our mirrored copy
        }

        readonly Dictionary<int, TargetRec> _targets = new Dictionary<int, TargetRec>();
        readonly Dictionary<BountyTarget, TargetRec> _owned = new Dictionary<BountyTarget, TargetRec>();
        int _targetCounter = 1;
        readonly List<(Vector3 from, Vector3 to, Color color)> _tracers = new List<(Vector3, Vector3, Color)>();
        HeldItemController _watchedHeld;

        // ================================================================== boot

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            State = CoopState.Offline;
            LocalId = 0;
            LastError = null;
            Changed = null;
            ChatReceived = null;
            _players.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("[Coop]");
            DontDestroyOnLoad(go);
            go.AddComponent<CoopSession>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _world = new CoopWorld(this);
            _missions = new CoopMissions(this);
            _bodies = new CoopBodies(this);   // bounty bodies
            SteamService.Init();
            // The HSC ID is the player's Steam ID: no HSC sign-up or login.
            NetAccounts.PlatformId = () => SteamService.Ready && SteamService.MySteamId != 0 ? SteamService.MySteamId.ToString() : null;
            NetAccounts.PlatformName = () => SteamService.Ready ? SteamService.MyName : null;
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
            Characters.PlayerCharacter.Equipped += OnCharacterEquipped;
            BountyTarget.Animated += OnTargetAnimated;
            BountyTarget.Announced += OnTargetAnnounced;
            BountyFX.Emitted += OnTargetFx;
            BountyManager.CrewRequest += OnCrewRequest;
            BountyManager.CrewBroadcast += OnCrewBroadcast;
            BountyManager.HunterName = () => CoopProfile.Local().DisplayName;
            HeldItemController.TracerDrawn += OnTracer;
            Progression.PlayerProgress.LeveledUp += OnLeveledUp;
            BossLevel.RemoteLevel = LevelOfHunter;
            Districts.CityZones.CrewLevel = CrewAccessLevel;
            PauseMenu.Building += SocialPanel.AddToPauseMenu;
            PauseMenu.KeepWorldRunning = () => IsMultiplayer;
            PauseMenu.StatusExtra = PauseStatus;
            Application.quitting += OnQuit;
        }

        void Start()
        {
            UpdatePresence();
            var join = SteamService.TakePendingJoin();   // started from a Steam invite
            if (join != 0) JoinSteamLobby(join);
        }

        void OnDestroy()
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
            Characters.PlayerCharacter.Equipped -= OnCharacterEquipped;
            HeldItemController.TracerDrawn -= OnTracer;
            Progression.PlayerProgress.LeveledUp -= OnLeveledUp;
            if (BossLevel.RemoteLevel == (Func<IBountyHunter, int>)LevelOfHunter) BossLevel.RemoteLevel = null;
            if (Districts.CityZones.CrewLevel == (Func<int>)CrewAccessLevel) Districts.CityZones.CrewLevel = null;
            PauseMenu.Building -= SocialPanel.AddToPauseMenu;
            Application.quitting -= OnQuit;
            if (Instance == this) Instance = null;
        }

        void OnQuit()
        {
            EndSession(null, false);
            SteamService.Shutdown();
        }

        // ================================================================== public API

        /// <summary>Opens your world to Steam friends (a friends-only lobby). Invites follow with <see cref="InviteFriend"/>.</summary>
        public static void HostWithSteam()
        {
            var s = Instance;
            if (s == null || State != CoopState.Offline) return;
            if (!SteamService.Ready) { LastError = SteamService.Status; Changed?.Invoke(); return; }
            if (CityPlayerSpawner.Player == null) { LastError = "Start or continue a game first, then invite friends from the pause menu."; Changed?.Invoke(); return; }
            LastError = null;
            s._creatingLobby = true;
            s.BeginHosting(null);
            SteamService.CreateLobby(MaxPlayers);
        }

        /// <summary>Hosts over the local network / this PC (no Steam needed).</summary>
        public static bool HostDirect(int port = 0)
        {
            var s = Instance;
            if (s == null || State != CoopState.Offline) return false;
            try
            {
                var t = DirectTransport.Host(port > 0 ? port : DirectPort, DirectBind);
                LastError = null;
                s.BeginHosting(t);
                return true;
            }
            catch (Exception e)
            {
                LastError = "Couldn't open port " + (port > 0 ? port : DirectPort) + ": " + e.Message;
                Changed?.Invoke();
                return false;
            }
        }

        /// <summary>Invites a Steam friend (opens your world first if needed).</summary>
        public static void InviteFriend(ulong steamId)
        {
            var s = Instance;
            if (s == null || steamId == 0) return;
            if (State == CoopState.Joining || State == CoopState.Connected) return;   // only the host invites
            if (State == CoopState.Offline)
            {
                s._pendingInvite = steamId;
                HostWithSteam();
                return;
            }
            if (SteamService.Lobby == 0) { s._pendingInvite = steamId; return; }   // lobby still being created
            if (SteamService.Invite(steamId)) SystemMessage("Invite sent to " + SteamService.NameOf(steamId) + ".");
        }

        /// <summary>Joins a Steam friend's world (from an invite, "Join Game" in Steam, or the Social tab).</summary>
        public static void JoinSteamLobby(ulong lobby)
        {
            var s = Instance;
            if (s == null || lobby == 0) return;
            if (lobby == SteamService.Lobby && State != CoopState.Offline) return;
            if (State != CoopState.Offline) s.EndSession(null);
            if (!SteamService.Ready) { LastError = SteamService.Status; Changed?.Invoke(); return; }
            LastError = null;
            State = CoopState.Joining;
            s._joinStarted = Time.unscaledTime;
            SystemMessage("Joining a friend's world...");
            SteamService.JoinLobby(lobby);
            Changed?.Invoke();
        }

        /// <summary>Joins a world over the local network / this PC.</summary>
        public static void JoinDirect(string address, int port = 0)
        {
            var s = Instance;
            if (s == null || string.IsNullOrWhiteSpace(address)) return;
            if (State != CoopState.Offline) s.EndSession(null);
            LastError = null;
            State = CoopState.Joining;
            s._joinStarted = Time.unscaledTime;
            s._transport = DirectTransport.Join(address.Trim(), port > 0 ? port : DirectPort);
            Changed?.Invoke();
        }

        /// <summary>Leaves the world you joined, or closes the one you host (everyone else goes back to their own world).</summary>
        public static void Leave()
        {
            if (Instance == null || State == CoopState.Offline) return;
            bool host = IsHost;
            Instance.EndSession(host ? "You closed your world." : "You left the world. You're back in your own world.");
        }

        /// <summary>Host only: removes a player.</summary>
        public static void Kick(byte id)
        {
            var s = Instance;
            if (s == null || !IsHost) return;
            var p = Find(id);
            if (p == null || p.isLocal) return;
            s._w.Reset(Msg.Kick).String("The host removed you from their world.");
            s._transport.Send(p.peer, s._w.Buffer, s._w.Length, true);
            s._transport.Disconnect(p.peer);
            s.RemovePlayer(p, "was removed by the host");
        }

        public static void SendChat(string text)
        {
            var s = Instance;
            if (s == null || State == CoopState.Offline || LocalId == 255) return;
            text = (text ?? "").Trim();
            if (text.Length == 0) return;
            if (text.Length > 160) text = text.Substring(0, 160);
            s.ApplyChat(LocalId, text);
            s._w.Reset(Msg.Chat).Byte(LocalId).String(text);
            s.SendToOthers(true);
        }

        public static CoopPlayer Find(byte id) => _players.Find(p => p.id == id);
        public static CoopPlayer Host => _players.Find(p => p.isHost);
        public static CoopPlayer Local => _players.Find(p => p.isLocal);

        // ================================================================== session lifetime

        void BeginHosting(CoopTransport transport)
        {
            _transport = transport;
            State = CoopState.Hosting;
            LocalId = 0;
            _players.Clear();
            _players.Add(new CoopPlayer { id = 0, isLocal = true, isHost = true, profile = CoopProfile.Local(), joinedAt = Time.unscaledTime });
            _lastHeld = null;
            BountyManager.BeginHosting();   // your open contracts become crew contracts
            _world.Begin(true);             // your world (elevators, traffic, cars, items) is everyone's
            _missions.Begin();              // your story missions and gigs are crew missions
            _bodies.Begin();                // bounty bodies are shared (one carrier at a time)
            RegisterExistingTargets();
            UpdatePresence();
            Changed?.Invoke();
        }

        void OnLobbyCreated(ulong lobby)
        {
            if (!_creatingLobby) return;
            _creatingLobby = false;
            if (State != CoopState.Hosting) { SteamService.LeaveLobby(); return; }
            if (lobby == 0)
            {
                LastError = "Steam couldn't open your world (lobby creation failed). Try again in a moment.";
                EndSession(null);
                return;
            }
            _transport = new SteamTransport(true, SteamService.MySteamId);
            SystemMessage("Your world is open to friends.");
            UpdatePresence();
            if (_pendingInvite != 0)
            {
                var who = _pendingInvite;
                _pendingInvite = 0;
                InviteFriend(who);
            }
            Changed?.Invoke();
        }

        void OnLobbyEntered(ulong lobby, ulong owner, bool ok)
        {
            if (State != CoopState.Joining) return;   // the host also gets this for its own lobby
            if (!ok || owner == 0)
            {
                Fail("Couldn't join that world. It may be full or already closed.");
                return;
            }
            if (owner == SteamService.MySteamId) { Fail("That's your own world."); return; }
            _transport = new SteamTransport(false, owner);
        }

        void OnLobbyMemberChanged(ulong user, bool joined)
        {
            if (joined) return;
            if (State == CoopState.Connected || State == CoopState.Joining)
            {
                var host = Host;
                if (_transport != null && user == _transport.HostPeer) EndSession("The host closed their world. You're back in your own world.");
                else if (host != null && host.profile.steamId == user) EndSession("The host closed their world. You're back in your own world.");
            }
            else if (IsHost)
            {
                var p = _players.Find(x => !x.isLocal && x.peer == user);
                if (p != null) { _transport.Disconnect(user); RemovePlayer(p, "left"); }
            }
        }

        void Fail(string reason)
        {
            LastError = reason;
            EndSession(reason);
        }

        void EndSession(string message, bool resumeOwnBounties = true)
        {
            if (State == CoopState.Offline && _transport == null) { if (message != null) Toast(message); return; }
            Debug.Log("[Coop] Session ended (" + State + ", " + (_transport != null ? _transport.Describe : "no connection") + "): " + (message ?? "quit"));
            if (IsHost && _transport != null)
            {
                _w.Reset(Msg.Kick).String("The host closed their world. You're back in your own world.");
                foreach (var p in _players) if (!p.isLocal) _transport.Send(p.peer, _w.Buffer, _w.Length, true);
            }
            try { _transport?.Shutdown(); } catch (Exception e) { Debug.LogException(e); }
            _transport = null;
            _creatingLobby = false;
            _pendingInvite = 0;
            SteamService.LeaveLobby();

            foreach (var p in _players) if (p.avatar != null) Destroy(p.avatar.gameObject);
            _players.Clear();
            foreach (var t in _targets.Values) if (t.remote != null) Destroy(t.remote.gameObject);
            _targets.Clear();
            _owned.Clear();
            _pendingHello.Clear();
            _closing.Clear();
            _teleportToHost = false;
            _toldToWait = false;
            bool wasGuest = BountyManager.Role == BountyManager.CrewRole.Guest;
            _missions?.End();   // a guest's own story comes back
            _bodies?.End();
            _world?.End();
            State = CoopState.Offline;
            LocalId = 0;
            BountyHunters.PartySize = 1;
            // Back to playing alone, in your own world: a guest's own contracts are back on the ledger as they were
            // (their targets respawn here); what was earned and bought in the friend's world stays.
            BountyManager.LeaveCrew(resumeOwnBounties);
            UpdatePresence();
            Changed?.Invoke();
            string home = _missions?.TakeHomeNote();
            if (message != null && wasGuest)
            {
                int open = BountyManager.ActiveContractCount;
                if (home != null) message += " " + home;
                if (open > 0) message += " Your " + open + " own contract" + (open == 1 ? " is" : "s are") + " back on.";
            }
            if (message != null) Toast(message);
        }

        void OnLeavingGame()
        {
            if (State != CoopState.Offline) EndSession(null, false);
        }

        void OnAccountChanged()
        {
            if (State == CoopState.Offline || _players.Count == 0) { UpdatePresence(); return; }
            var me = Local;
            if (me == null) return;
            me.profile = CoopProfile.Local();
            _w.Reset(Msg.Profile).Byte(me.id);
            me.profile.Write(_w);
            SendToOthers(true);
            UpdatePresence();
            Changed?.Invoke();
        }

        /// <summary>Our character was chosen (e.g. after joining from the menu): the others need it for our model.</summary>
        void OnCharacterEquipped(Characters.PlayerCharacter pc)
        {
            if (pc == Characters.PlayerCharacter.Local) OnAccountChanged();
        }

        // ================================================================== per frame

        void Update()
        {
            SteamService.Tick();
            float now = Time.unscaledTime;

            if (_transport != null)
            {
                _events.Clear();
                try { _transport.Poll(_events); }
                catch (Exception e) { Debug.LogException(e); }
                foreach (var e in _events)
                {
                    try { Handle(e); }
                    catch (Exception ex) { Debug.LogWarning("[Coop] Bad message from " + e.peer + ": " + ex.Message); }
                    if (_transport == null) break;   // the session ended while handling
                }
            }

            if (State == CoopState.Joining && now - _joinStarted > 25f) Fail("The world didn't answer. Check that your friend is still hosting.");
            if (IsHost && _pendingHello.Count > 0)
            {
                var stale = new List<ulong>();
                foreach (var kv in _pendingHello) if (now - kv.Value > 15f) stale.Add(kv.Key);
                foreach (var peer in stale) { _pendingHello.Remove(peer); _transport?.Disconnect(peer); }
            }
            if (IsHost && _closing.Count > 0)
            {
                var done = new List<ulong>();
                foreach (var kv in _closing) if (now >= kv.Value) done.Add(kv.Key);
                foreach (var peer in done) { _closing.Remove(peer); _transport?.Disconnect(peer); }
            }

            if ((_presenceTimer -= Time.unscaledDeltaTime) <= 0f) { _presenceTimer = 10f; UpdatePresence(); }
            if (State != CoopState.Hosting && State != CoopState.Connected) return;

            // Still here, even with no player to send (menus, character select, loading). Starting a load says so
            // first: the scene switch freezes this game, and the others give us extra time instead of dropping us.
            bool loading = GameFlow.IsLoading;
            if (loading && !_wasLoading) SendKeepAlive(true);
            _wasLoading = loading;
            if ((_keepAliveTimer -= Time.unscaledDeltaTime) <= 0f) { _keepAliveTimer = loading ? 0.5f : 2f; SendKeepAlive(loading); }

            // Bosses scale with everyone in the lobby.
            BountyHunters.PartySize = _players.Count;

            WatchLocalPlayer();
            EnsureWorldObjects();
            _world.Tick();
            _missions.Tick();
            _bodies.Tick();
            if (_teleportToHost) TryTeleportToHost();

            if (IsMultiplayer)
            {
                if ((_stateTimer -= Time.unscaledDeltaTime) <= 0f) { _stateTimer = StateRate; SendLocalState(); }
                if ((_targetTimer -= Time.unscaledDeltaTime) <= 0f) { _targetTimer = TargetRate; SendTargetStates(); }
                FlushTracers();
            }
            else _tracers.Clear();
        }

        // ================================================================== transport events

        void Handle(CoopTransport.Event e)
        {
            switch (e.type)
            {
                case CoopTransport.EventType.Connected:
                    if (IsHost) _pendingHello[e.peer] = Time.unscaledTime;
                    else SendHello();
                    break;

                case CoopTransport.EventType.Disconnected:
                    if (IsHost)
                    {
                        _pendingHello.Remove(e.peer);
                        var p = _players.Find(x => !x.isLocal && x.peer == e.peer);
                        if (p != null) RemovePlayer(p, "left (" + (e.reason ?? "disconnected") + ")");
                    }
                    else if (State == CoopState.Joining) Fail("Couldn't connect: " + (e.reason ?? "no answer") + ".");
                    else EndSession("Lost connection to the host (" + (e.reason ?? "disconnected") + "). You're back in your own world.");
                    break;

                case CoopTransport.EventType.Data:
                    if (e.data == null || e.data.Length == 0) return;
                    if (e.data[0] == (byte)Msg.KeepAlive)
                    {
                        // They're about to freeze loading: don't count the silence against them for a while.
                        if (e.data.Length > 1 && e.data[1] == 1) _transport?.Grace(e.peer, 120f);
                        return;
                    }
                    var r = new NetReader(e.data);
                    var type = (Msg)r.Byte();
                    if (IsHost) HandleOnHost(e.peer, type, r, e.data);
                    else HandleOnClient(type, r, e.data);
                    break;
            }
        }

        void SendHello()
        {
            _w.Reset(Msg.Hello).Int(Protocol).String(Application.version);
            CoopProfile.Local().Write(_w);
            _transport.Send(_transport.HostPeer, _w.Buffer, _w.Length, true);
        }

        // ---------------------------------------------------------------- host

        void HandleOnHost(ulong peer, Msg type, NetReader r, byte[] raw)
        {
            if (type == Msg.Hello) { HandleHello(peer, r); return; }
            var from = _players.Find(p => !p.isLocal && p.peer == peer);
            if (from == null) return;
            if (_world.OnHostMessage(from, type, r, raw)) return;   // elevators, traffic, cars, dropped items
            if (CoopMissions.IsMissionMessage(type)) { _missions.OnHostMessage(from, type, r, raw); return; }   // crew missions
            if (CoopBodies.IsBodyMessage(type)) { _bodies.OnHostMessage(from, type, r, raw); return; }   // bounty bodies
            bool reliable = type != Msg.State && type != Msg.TargetState && type != Msg.Shot;

            switch (type)
            {
                case Msg.State:
                case Msg.Equip:
                case Msg.Shot:
                case Msg.Chat:
                case Msg.Profile:
                    raw[1] = from.id;   // the sender can't speak for anyone else
                    ApplyPlayerMessage(type, new NetReader(raw, 1, raw.Length - 1));
                    Relay(raw, peer, reliable);
                    break;

                case Msg.TargetSpawn:
                case Msg.TargetState:
                case Msg.TargetDespawn:
                case Msg.TargetEvent:
                {
                    int tid = r.Int();
                    if (OwnerOf(tid) != from.id) return;   // only the owner reports its bounties
                    ApplyTargetMessage(type, new NetReader(raw, 1, raw.Length - 1));
                    Relay(raw, peer, reliable);
                    break;
                }

                case Msg.CrewRequest:
                {
                    var ask = (BountyManager.CrewAsk)r.Byte();
                    string bountyId = r.String();
                    BountyManager.HostHandleRequest(ask, bountyId, from.profile.DisplayName, from.hasState ? from.position : (Vector3?)null);
                    break;
                }

                case Msg.Revive:
                {
                    // A guest got a downed crewmate back up: us, or pass it on to them.
                    byte target = r.Byte();
                    if (target == LocalId) Districts.Downed.ReviveFromCrew(r.String());
                    else
                    {
                        var v = Find(target);
                        if (v != null && !v.isLocal && v.peer != peer) _transport.Send(v.peer, raw, raw.Length, true);
                    }
                    break;
                }

                case Msg.HunterDamage:
                {
                    // A (guest-run) bounty hit someone: apply it if it's us, else pass it on.
                    byte victim = r.Byte();
                    if (victim == LocalId) ApplyHunterDamage(r);
                    else
                    {
                        var v = Find(victim);
                        if (v != null && !v.isLocal && v.peer != peer) _transport.Send(v.peer, raw, raw.Length, true);
                    }
                    break;
                }

                case Msg.TargetDamage:
                case Msg.TargetStun:
                {
                    int tid = r.Int();
                    byte owner = OwnerOf(tid);
                    if (owner == LocalId)
                    {
                        var body = new NetReader(raw, 1, raw.Length - 1);
                        if (type == Msg.TargetDamage) ApplyTargetDamage(body);
                        else ApplyTargetStun(body);
                    }
                    else
                    {
                        var o = Find(owner);
                        if (o != null && !o.isLocal) _transport.Send(o.peer, raw, raw.Length, true);
                    }
                    break;
                }
            }
        }

        void HandleHello(ulong peer, NetReader r)
        {
            if (!_pendingHello.Remove(peer) && _players.Exists(p => p.peer == peer && !p.isLocal)) return;
            int protocol = r.Int();
            string version = r.String();
            var profile = CoopProfile.Read(r);

            string refuse = null;
            if (protocol != Protocol) refuse = "Your game version doesn't match the host's. Both players need the same build.";
            else if (_players.Count >= MaxPlayers) refuse = "That world is full (" + MaxPlayers + " hunters).";
            byte id = 0;
            if (refuse == null)
            {
                for (byte i = 1; i < 255; i++) if (Find(i) == null) { id = i; break; }
                if (id == 0) refuse = "That world is full.";
            }
            if (refuse != null)
            {
                _w.Reset(Msg.Kick).String(refuse);
                _transport.Send(peer, _w.Buffer, _w.Length, true);
                // Closing right away can drop the reason on the way; they'd only see "the world didn't answer".
                _closing[peer] = Time.unscaledTime + 3f;
                Debug.LogWarning("[Coop] Refused " + profile.DisplayName + " (protocol " + protocol + ", version " + version + "): " + refuse);
                return;
            }
            if (version != Application.version) Debug.LogWarning($"[Coop] {profile.DisplayName} runs game version {version}, host runs {Application.version}.");

            var player = new CoopPlayer { id = id, peer = peer, profile = profile, joinedAt = Time.unscaledTime };

            // Welcome: your id, the city, everyone here, every bounty in the world.
            _w.Reset(Msg.Welcome).Byte(id).String(CityPlayerSpawner.Player != null ? CityPlayerSpawner.Player.scene.name : GameFlow.GameScene);
            var gen = FindAnyObjectByType<CyberpunkCityGenerator>();
            _w.Int(gen != null ? gen.seed : 0);
            _w.Byte((byte)_players.Count);
            foreach (var p in _players)
            {
                _w.Byte(p.id);
                p.profile.Write(_w);
                _w.Bool(p.hasState).Vec3(p.position).Float(p.yaw).Byte(p.flags).String(p.heldItem).String(p.heldName).Color(p.heldColor).Byte(p.heldKind).Int(p.space);
            }
            _w.Int(_targets.Count);
            foreach (var t in _targets.Values) WriteTargetSpawn(_w, t);
            var crew = BountyManager.CrewSnapshot();
            _w.Int(crew.Count);
            foreach (var u in crew) WriteCrewUpdate(_w, u);
            _transport.Send(peer, _w.Buffer, _w.Length, true);
            // The shared world as it is right now: clock, elevators, cars out of the traffic, items lying around.
            _world.SendSnapshot(peer);
            // The missions running now (they can join them at the door).
            _missions.SendAllTo(peer);
            // Where the bounty bodies are (after the crew snapshot above, which made them in their game).
            _bodies.SendAllTo(peer);

            // Tell everyone else.
            _w.Reset(Msg.PlayerJoined).Byte(id);
            profile.Write(_w);
            foreach (var p in _players) if (!p.isLocal) _transport.Send(p.peer, _w.Buffer, _w.Length, true);

            _players.Add(player);
            OnPlayerAdded(player);
            _lastHeld = null;   // re-announce what we hold
        }

        void Relay(byte[] raw, ulong exceptPeer, bool reliable)
        {
            foreach (var p in _players)
                if (!p.isLocal && p.peer != exceptPeer) _transport.Send(p.peer, raw, raw.Length, reliable);
        }

        void RemovePlayer(CoopPlayer p, string why)
        {
            if (!_players.Remove(p)) return;
            Debug.Log("[Coop] " + p.profile.DisplayName + " " + why);   // DisplayName never empty ("Unknown hunter")
            if (p.avatar != null) Destroy(p.avatar.gameObject);
            DropTargetsOf(p.id);
            if (IsHost) _world.OnPlayerLeft(p.id);
            _missions.OnPlayerLeft(p.id);
            _bodies.OnPlayerLeft(p.id);   // a body they carried drops where they were
            if (IsHost && _transport != null)
            {
                _w.Reset(Msg.PlayerLeft).Byte(p.id).String(why ?? "left");
                foreach (var o in _players) if (!o.isLocal) _transport.Send(o.peer, _w.Buffer, _w.Length, true);
            }
            SystemMessage(p.profile.DisplayName + " " + (why ?? "left") + ".");
            UpdatePresence();
            Changed?.Invoke();
        }

        // ---------------------------------------------------------------- client

        void HandleOnClient(Msg type, NetReader r, byte[] raw)
        {
            if (_world.OnClientMessage(type, r, raw)) return;
            if (CoopMissions.IsMissionMessage(type)) { _missions.OnClientMessage(type, r); return; }
            if (CoopBodies.IsBodyMessage(type)) { _bodies.OnClientMessage(type, r); return; }   // bounty bodies
            switch (type)
            {
                case Msg.Welcome: HandleWelcome(r); break;
                case Msg.PlayerJoined:
                {
                    byte id = r.Byte();
                    var profile = CoopProfile.Read(r);
                    if (Find(id) != null) return;
                    var p = new CoopPlayer { id = id, profile = profile, joinedAt = Time.unscaledTime };
                    _players.Add(p);
                    OnPlayerAdded(p);
                    break;
                }
                case Msg.PlayerLeft:
                {
                    var p = Find(r.Byte());
                    string why = r.String();
                    if (p != null && !p.isLocal) RemovePlayer(p, why);
                    break;
                }
                case Msg.Kick:
                {
                    string reason = r.String();
                    if (State == CoopState.Joining) Fail(reason);
                    else EndSession(reason);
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
                    if (r.Byte() == LocalId) ApplyHunterDamage(r);
                    break;
                case Msg.Revive:
                    if (r.Byte() == LocalId) Districts.Downed.ReviveFromCrew(r.String());
                    break;
            }
        }

        void HandleWelcome(NetReader r)
        {
            if (State != CoopState.Joining) return;
            LocalId = r.Byte();
            string scene = r.String();
            int seed = r.Int();
            int count = r.Byte();
            _players.Clear();
            for (int i = 0; i < count; i++)
            {
                var p = new CoopPlayer { id = r.Byte(), profile = CoopProfile.Read(r), joinedAt = Time.unscaledTime };
                p.isHost = p.id == 0;
                p.hasState = r.Bool();
                p.position = r.Vec3();
                p.yaw = r.Float();
                p.flags = r.Byte();
                p.heldItem = r.String();
                p.heldName = r.String();
                p.heldColor = r.Color();
                p.heldKind = r.Byte();
                p.space = r.Int();
                _players.Add(p);
                RecentHunters.Remember(p.profile);
            }
            _players.Add(new CoopPlayer { id = LocalId, isLocal = true, profile = CoopProfile.Local(), joinedAt = Time.unscaledTime });
            int targets = r.Int();
            for (int i = 0; i < targets; i++) ApplyTargetSpawn(r);
            int crewCount = r.Int();
            var crew = new List<BountyManager.CrewUpdate>(crewCount);
            for (int i = 0; i < crewCount; i++) crew.Add(ReadCrewUpdate(r));

            State = CoopState.Connected;
            _teleportToHost = true;
            _lastHeld = null;
            // You're in the host's game now: their game runs the bounties and their contracts are yours. Your own
            // contracts wait at home (they're back as they were when you leave).
            BountyHunters.PartySize = _players.Count;
            BountyManager.JoinAsGuest(crew);
            _world.Begin(false);   // the host's world is the real one now
            _missions.Begin();     // missions are crew missions now, and their story is the one you play (StoryProgress follows)
            _bodies.Begin();       // bounty bodies are shared (one carrier at a time)
            RegisterExistingTargets();
            var host = Host;
            SystemMessage("You joined " + (host != null ? host.profile.DisplayName + "'s" : "a") + " world: their story missions and contracts are yours while you're here.");
            UpdatePresence();
            Changed?.Invoke();

            var gen = FindAnyObjectByType<CyberpunkCityGenerator>();
            if (gen != null && seed != 0 && gen.seed != seed) Debug.LogWarning($"[Coop] The host's city seed ({seed}) differs from yours ({gen.seed}); the cities won't match.");

            // In the menu (or another scene): load into the city with your own character (your save, if you have one).
            if (CityPlayerSpawner.Player == null || CityPlayerSpawner.Player.scene.name != scene)
            {
                // No game of your own yet: pick your hunter first. The intro and the tutorial run in your apartment in
                // their world, then you join them (loading without a save would skip all of that for good).
                if (CityPlayerSpawner.Player == null && !SaveSystem.HasSave && MainMenuController.StartNewGameToJoin())
                    Toast("Pick your hunter. After the intro and the tutorial you'll join " + (host != null ? host.profile.DisplayName : "your friend") + ".");
                else
                {
                    GameFlow.Launch = LaunchMode.Auto;
                    GameRuntime.Ensure().LoadScene(GameFlow.CanLoad(scene) ? scene : GameFlow.GameScene);
                }
            }
        }

        // ================================================================== shared message handling

        void ApplyPlayerMessage(Msg type, NetReader r)
        {
            var p = Find(r.Byte());
            if (p == null || p.isLocal) return;
            switch (type)
            {
                case Msg.State:
                    p.position = r.Vec3();
                    p.yaw = r.Float();
                    p.pitch = r.Float();
                    p.speed = r.Float();
                    p.flags = r.Byte();
                    p.flags2 = r.Byte();
                    p.space = r.Int();
                    p.hasState = true;
                    if (p.avatar != null) p.avatar.PushState(p.position, p.yaw, p.pitch, p.speed, p.flags);
                    break;
                case Msg.Equip:
                    p.heldItem = r.String();
                    p.heldName = r.String();
                    p.heldColor = r.Color();
                    p.heldKind = r.Byte();
                    if (p.avatar != null) p.avatar.SetHeld(p.heldItem, p.heldKind, p.heldColor);
                    break;
                case Msg.Shot:
                {
                    byte kind = r.Byte();
                    var color = r.Color();
                    int n = r.Byte();
                    var segs = new List<(Vector3, Vector3)>(n);
                    for (int i = 0; i < n; i++) segs.Add((r.Vec3(), r.Vec3()));
                    if (p.avatar != null) p.avatar.PlayShot(kind, color, segs);
                    break;
                }
                case Msg.Chat:
                    ApplyChat(p.id, r.String());
                    break;
                case Msg.Profile:
                    p.profile = CoopProfile.Read(r);
                    if (p.avatar != null) p.avatar.SetProfile(p);
                    RecentHunters.Remember(p.profile);
                    Changed?.Invoke();
                    break;
            }
        }

        void ApplyChat(byte id, string text)
        {
            var p = Find(id);
            ChatReceived?.Invoke(p != null ? p.profile.DisplayName : "?", text, p != null ? p.Color : Color.white);
        }

        void OnPlayerAdded(CoopPlayer p)
        {
            RecentHunters.Remember(p.profile);
            SystemMessage(p.profile.DisplayName + " (" + p.profile.IdLabel + ") joined " + (IsHost ? "your" : "the") + " world.");
            HUDAudio.Play(HUDAudio.Pickup, 0.7f, 0.8f);
            UpdatePresence();
            Changed?.Invoke();
        }

        // ================================================================== local player → network

        void WatchLocalPlayer()
        {
            var player = CityPlayerSpawner.Player;
            var held = player != null ? player.GetComponent<HeldItemController>() : null;
            if (held == _watchedHeld) return;
            if (_watchedHeld != null) _watchedHeld.Fired -= OnLocalFired;
            _watchedHeld = held;
            if (_watchedHeld != null) _watchedHeld.Fired += OnLocalFired;
        }

        void SendLocalState()
        {
            var player = CityPlayerSpawner.Player;
            if (player == null || !GameFlow.InGame) return;
            var pc = player.GetComponent<CityPlayerController>();
            var health = player.GetComponent<PlayerHealth>();
            var cc = player.GetComponent<CharacterController>();
            float pitch = 0f;
            if (pc != null && pc.playerCamera != null)
            {
                pitch = pc.playerCamera.transform.localEulerAngles.x;
                if (pitch > 180f) pitch -= 360f;
            }
            byte flags = 0;
            if (health == null || health.IsAlive) flags |= CoopPlayer.FlagAlive;
            if (pc != null && pc.flashlight != null && pc.flashlight.enabled) flags |= CoopPlayer.FlagFlashlight;
            // Not in the world right now: the player object is off, or watching a film (the controller is off; bosses must not stand over us).
            if (!player.activeInHierarchy || Away()) flags |= CoopPlayer.FlagAway;
            if (PauseMenu.IsPaused) flags |= CoopPlayer.FlagPaused;
            if (BountyHunters.LocalHidden) flags |= CoopPlayer.FlagHidden;   // e.g. Vanish: the host's bounties lose us too
            if (CityPlayerDriver.LocalVehicle != null) flags |= CoopPlayer.FlagDriving;   // in a car (driver or passenger)
            var heldCtl = player.GetComponent<HeldItemController>();
            if (heldCtl != null && heldCtl.ReloadProgress >= 0f) flags |= CoopPlayer.FlagReloading;
            if (heldCtl != null && heldCtl.UseProgress >= 0f) flags |= CoopPlayer.FlagUsing;
            var v = cc != null && cc.enabled ? cc.velocity : Vector3.zero;
            float speed = new Vector2(v.x, v.z).magnitude;

            var me = Local;
            byte flags2 = 0;
            if (health != null && health.Downed) flags2 |= CoopPlayer.Flag2Downed;   // down, waiting for a revive (not yet with the EMTs)
            if (Districts.Downed.WithEmts) flags2 |= CoopPlayer.Flag2Emts;
            int space = BountyHunters.LocalSpace;
            if (me != null) { me.position = player.transform.position; me.yaw = player.transform.eulerAngles.y; me.flags = flags; me.flags2 = flags2; me.space = space; me.hasState = true; }

            _w.Reset(Msg.State).Byte(LocalId).Vec3(player.transform.position).Float(player.transform.eulerAngles.y).Float(pitch).Float(speed).Byte(flags).Byte(flags2).Int(space);
            SendToOthers(false);

            // Held item (only when it changes).
            var inv = player.GetComponent<PlayerInventory>();
            var item = inv != null && inv.Hotbar != null ? inv.SelectedStack?.Item : null;
            string key = item != null ? SaveSystem.KeyOf(item) : "";   // the others build the same item model from it
            if (key != _lastHeld)
            {
                _lastHeld = key;
                byte kind = HeldKind(item);
                var color = item is WeaponDefinition w ? w.muzzleColor : item != null ? item.iconTint : Color.white;
                if (me != null) { me.heldItem = key; me.heldName = item != null ? item.DisplayName : ""; me.heldColor = color; me.heldKind = kind; }
                _w.Reset(Msg.Equip).Byte(LocalId).String(key).String(item != null ? item.DisplayName : "").Color(color).Byte(kind);
                SendToOthers(true);
            }
        }

        /// <summary>0 nothing, 1 gun, 2 shotgun, 3 melee, 4 other item.</summary>
        static byte HeldKind(ItemDefinition item)
        {
            if (item == null) return 0;
            if (item is WeaponDefinition w) return w.melee ? (byte)3 : w.pellets > 1 ? (byte)2 : (byte)1;
            return 4;
        }

        void OnTracer(Vector3 from, Vector3 to, Color color)
        {
            if (IsMultiplayer && _tracers.Count < 16) _tracers.Add((from, to, color));
        }

        void OnLocalFired()
        {
            if (!IsMultiplayer) return;
            var inv = CityPlayerSpawner.Player != null ? CityPlayerSpawner.Player.GetComponent<PlayerInventory>() : null;
            var item = inv != null ? inv.SelectedStack?.Item : null;
            byte kind = HeldKind(item);
            var color = item is WeaponDefinition w ? w.muzzleColor : Color.white;
            _w.Reset(Msg.Shot).Byte(LocalId).Byte(kind).Color(color).Byte((byte)_tracers.Count);
            foreach (var t in _tracers) _w.Vec3(t.from).Vec3(t.to);
            _tracers.Clear();
            SendToOthers(false);
        }

        void FlushTracers() => _tracers.Clear();   // tracers belong to the shot that fired them this frame

        // ---- used by CoopWorld ----

        /// <summary>Host: to every guest. Guest: to the host.</summary>
        internal void SendWorld(NetWriter w, bool reliable)
        {
            if (_transport == null) return;
            if (IsHost) { foreach (var p in _players) if (!p.isLocal) _transport.Send(p.peer, w.Buffer, w.Length, reliable); }
            else if (State == CoopState.Connected) _transport.Send(_transport.HostPeer, w.Buffer, w.Length, reliable);
        }

        internal void SendWorldTo(ulong peer, NetWriter w, bool reliable)
        {
            if (_transport != null && IsHost) _transport.Send(peer, w.Buffer, w.Length, reliable);
        }

        /// <summary>Host: passes a guest's message on to the other guests.</summary>
        internal void RelayWorld(byte[] raw, ulong exceptPeer, bool reliable)
        {
            if (_transport != null && IsHost) Relay(raw, exceptPeer, reliable);
        }

        /// <summary>Host: a message to one guest.</summary>
        internal void SendTo(ulong peer, NetWriter w, bool reliable) => SendWorldTo(peer, w, reliable);

        /// <summary>Host: raw bytes to one guest (passing a message on).</summary>
        internal void SendRawTo(ulong peer, byte[] raw, bool reliable)
        {
            if (_transport != null && IsHost) _transport.Send(peer, raw, raw.Length, reliable);
        }

        /// <summary>Host: passes a guest's message on to the other guests.</summary>
        internal void RelayRaw(byte[] raw, ulong exceptPeer, bool reliable) => RelayWorld(raw, exceptPeer, reliable);

        /// <summary>Host: a message (rewritten from a guest's) to every guest but that one.</summary>
        internal void RelayFrom(ulong exceptPeer, NetWriter w, bool reliable)
        {
            if (_transport == null || !IsHost) return;
            foreach (var p in _players)
                if (!p.isLocal && p.peer != exceptPeer) _transport.Send(p.peer, w.Buffer, w.Length, reliable);
        }

        /// <summary>The local hunter is out of the world for a while: a film (intro, chapter, memory chip, the finale) is playing.</summary>
        static bool Away() => CityPlayerController.Active == null && (Story.IntroCinematic.Playing || Story.StoryFinale.Choosing);

        /// <summary>We levelled up: the others' bosses hit us for our new level.</summary>
        void OnLeveledUp(int level, int points) => OnAccountChanged();

        /// <summary>The highest level among the other hunters here: the districts they may enter are open to us too.</summary>
        static int CrewAccessLevel()
        {
            if (!IsMultiplayer) return 0;
            int best = 0;
            foreach (var p in _players) if (!p.isLocal && p.profile.level > best) best = p.profile.level;
            return best;
        }

        /// <summary>The level of a hunter the bosses our game runs are fighting (theirs, not ours).</summary>
        static int LevelOfHunter(IBountyHunter h)
        {
            if (h is RemotePlayer rp && rp != null && rp.Player != null && rp.Player.profile.level > 0) return rp.Player.profile.level;
            return BossLevel.LocalLevel;
        }

        /// <summary>Host: to every client. Client: to the host (who relays).</summary>
        void SendKeepAlive(bool loading)
        {
            _w.Reset(Msg.KeepAlive).Byte(loading ? (byte)1 : (byte)0);
            SendToOthers(loading);   // the "about to freeze" one must arrive
        }

        void SendToOthers(bool reliable)
        {
            if (_transport == null) return;
            if (IsHost)
            {
                foreach (var p in _players) if (!p.isLocal) _transport.Send(p.peer, _w.Buffer, _w.Length, reliable);
            }
            else if (State == CoopState.Connected) _transport.Send(_transport.HostPeer, _w.Buffer, _w.Length, reliable);
        }

        void TryTeleportToHost()
        {
            if (!GameFlow.InGame) return;
            var host = Host;
            if (host == null || !host.hasState) return;
            var pc = CityPlayerController.Active;
            if (pc == null) return;
            string name = host.profile.DisplayName;
            // The intro and the apartment tutorial come first: they're yours, and they happen at home (your starting
            // gear is in your locker). You join them as soon as it's done.
            if (!Story.StoryState.TutorialDone || Story.Tutorial.Running)
            {
                Wait("Finish the tutorial in your apartment first: then you'll join " + name + ".");
                return;
            }
            // A mission of our own: finished or left first.
            if (Districts.CityZones.OffStreets)
            {
                Wait("You'll join " + name + " when you're out of this mission.");
                return;
            }
            // The host is in a mission: their arena only exists in their game. To its door on the street instead,
            // where the CREW beacon takes us in.
            if (host.space != 0 || host.position.y > Districts.CityZones.OffStreetsHeight)
            {
                var spec = _missions.SpecOf(host.space);
                if (spec == null) { Wait(name + " is in a mission: you'll join them when they're back on the street."); return; }
                var door = Story.StoryMissionRunner.Ground(spec.exit) + Vector3.up * 0.05f;
                Arrive(pc, door, Quaternion.LookRotation(Flat(spec.doorPos - door, spec.doorForward), Vector3.up),
                       name + " is in a mission: walk into the CREW beacon by the door to join them.");
                return;
            }

            var rot = Quaternion.Euler(0f, host.yaw, 0f);
            Vector3 spot = host.position;
            string note = "You're in " + name + "'s world.";
            bool zoneOk = !Districts.CityZones.HasLayout || !Districts.CityZones.IsLocked(Districts.CityZones.ZoneAt(host.position));
            if (!zoneOk || Indoors(host.position))
            {
                // Somewhere we can't follow (their own house or hotel room locks behind them; a district we're not
                // levelled for yet): the nearest street we may stand on.
                if (Districts.CityZones.HasLayout && Districts.CityZones.NearestOpenPoint(host.position, out var street))
                {
                    spot = Story.StoryMissionRunner.Ground(street);
                    note = zoneOk ? name + " is indoors: you're on the street outside." : name + " is in a district you can't enter yet (level " +
                           Districts.CityZones.DefinitionAt(host.position).requiredLevel + "): you're at the nearest street you can.";
                    Arrive(pc, spot + Vector3.up * 0.05f, Quaternion.LookRotation(Flat(host.position - spot, Vector3.forward), Vector3.up), note);
                    return;
                }
            }
            spot = host.position + rot * new Vector3(1.4f * (LocalId % 2 == 0 ? -1f : 1f), 0f, 1.2f);
            // Stand on whatever is below the spot (stairs, kerbs) if nothing is between it and the host; else on the host's spot.
            if (Physics.Raycast(spot + Vector3.up * 1.5f, Vector3.down, out var hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && Mathf.Abs(hit.point.y - host.position.y) < 1.2f
                && !Physics.Linecast(host.position + Vector3.up * 1.2f, hit.point + Vector3.up * 1.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                spot = hit.point;
            else spot = host.position;
            Arrive(pc, spot + Vector3.up * 0.05f, Quaternion.LookRotation(Flat(host.position - spot + rot * Vector3.forward * 0.01f, rot * Vector3.forward), Vector3.up), note);
        }

        void Wait(string message)
        {
            if (_toldToWait) return;
            _toldToWait = true;
            Toast(message);
        }

        void Arrive(CityPlayerController pc, Vector3 at, Quaternion facing, string message)
        {
            _teleportToHost = false;
            _toldToWait = false;
            // Never inside something: the host's car (their position is the car's when they drive), a wall, a prop.
            var cc = pc.GetComponent<CharacterController>();
            float radius = cc != null ? cc.radius : 0.35f, height = cc != null ? cc.height : 1.8f;
            if (SafeSpot.Find(at, radius, height, 5f, pc.transform, out var free)) at = free + Vector3.up * 0.02f;
            pc.Teleport(at, facing);
            Toast(message);
        }

        static Vector3 Flat(Vector3 v, Vector3 fallback)
        {
            v.y = 0f;
            if (v.sqrMagnitude > 0.0001f) return v.normalized;
            fallback.y = 0f;
            return fallback.sqrMagnitude > 0.0001f ? fallback.normalized : Vector3.forward;
        }

        /// <summary>A roof over <paramref name="p"/> (inside a building rather than out on the street).</summary>
        static bool Indoors(Vector3 p) =>
            Physics.Raycast(p + Vector3.up * 1.9f, Vector3.up, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        // ================================================================== bounty targets

        void RegisterExistingTargets()
        {
            foreach (var t in FindObjectsByType<BountyTarget>())
                if (!t.IsRemote && !_owned.ContainsKey(t)) OnTargetSpawned(t);
        }

        void OnTargetSpawned(BountyTarget t)
        {
            if (t == null || t.IsRemote || t.Definition == null) return;
            // Story enemies are made in code: the crewmates in that arena make the same ones from the recipe.
            bool story = t.Definition.storyEncounter;
            if (story && string.IsNullOrEmpty(t.Definition.netRecipe)) return;
            if (State != CoopState.Hosting && State != CoopState.Connected) return;
            var rec = new TargetRec
            {
                id = (LocalId << 24) | (_targetCounter++ & 0xFFFFFF),
                owner = LocalId,
                bountyId = story ? StoryPrefix + t.Definition.netRecipe : t.Definition.Id,
                local = t,
                space = t.Space,
            };
            ReadLocal(rec);
            _targets[rec.id] = rec;
            _owned[t] = rec;
            _w.Reset(Msg.TargetSpawn);
            WriteTargetSpawn(_w, rec);
            SendToOthers(true);
        }

        void OnTargetRemoved(BountyTarget t)
        {
            if (t == null || !_owned.TryGetValue(t, out var rec)) return;
            _owned.Remove(t);
            _targets.Remove(rec.id);
            _w.Reset(Msg.TargetDespawn).Int(rec.id);
            SendToOthers(true);
        }

        static byte OwnerOf(int targetId) => (byte)((uint)targetId >> 24);

        /// <summary>Target ids of story enemies start with this, then their recipe (<see cref="Story.StoryEnemies.FromRecipe"/>).</summary>
        const string StoryPrefix = "story:";

        static void ReadLocal(TargetRec rec)
        {
            var t = rec.local;
            rec.pos = t.transform.position;
            rec.yaw = t.transform.eulerAngles.y;
            rec.speed = t.Rig != null ? t.Rig.MoveSpeed : 0f;
            rec.health = t.Health;
            rec.maxHealth = t.MaxHealth;
            rec.dead = !t.IsAlive;
            rec.engaged = t.Engaged;
            rec.glow = t.NetGlow;
        }

        static void WriteTargetSpawn(NetWriter w, TargetRec rec)
        {
            w.Int(rec.id).Byte(rec.owner).String(rec.bountyId).Vec3(rec.pos).Float(rec.yaw).Float(rec.health).Float(rec.maxHealth).Bool(rec.dead).Int(rec.space);
        }

        void SendTargetStates()
        {
            foreach (var rec in _owned.Values)
            {
                if (rec.local == null) continue;
                ReadLocal(rec);
                bool reliable = rec.dead && !rec.deadSent;   // make sure everyone sees it die
                if (rec.dead && rec.deadSent) continue;
                rec.deadSent |= rec.dead;
                byte flags = (byte)((rec.dead ? 1 : 0) | (rec.engaged ? 2 : 0));
                _w.Reset(Msg.TargetState).Int(rec.id).Vec3(rec.pos).Float(rec.yaw).Float(rec.speed).Float(rec.health).Float(rec.maxHealth)
                  .Byte(flags).Float(rec.glow.r).Float(rec.glow.g).Float(rec.glow.b);
                SendToOthers(reliable);
            }
        }

        void ApplyTargetMessage(Msg type, NetReader r)
        {
            switch (type)
            {
                case Msg.TargetSpawn: ApplyTargetSpawn(r); break;
                case Msg.TargetState:
                {
                    int id = r.Int();
                    if (!_targets.TryGetValue(id, out var rec) || rec.owner == LocalId) return;
                    rec.pos = r.Vec3();
                    rec.yaw = r.Float();
                    rec.speed = r.Float();
                    rec.health = r.Float();
                    rec.maxHealth = r.Float();
                    byte flags = r.Byte();
                    rec.dead = (flags & 1) != 0;
                    rec.engaged = (flags & 2) != 0;
                    rec.glow = new Color(r.Float(), r.Float(), r.Float(), 1f);
                    PushState(rec);
                    break;
                }
                case Msg.TargetDespawn:
                {
                    int id = r.Int();
                    if (!_targets.TryGetValue(id, out var rec) || rec.owner == LocalId) return;
                    if (rec.remote != null) Destroy(rec.remote.gameObject);
                    _targets.Remove(id);
                    break;
                }
                case Msg.TargetEvent:
                {
                    int id = r.Int();
                    if (!_targets.TryGetValue(id, out var rec) || rec.owner == LocalId) return;
                    var kind = (TargetEventKind)r.Byte();
                    switch (kind)
                    {
                        case TargetEventKind.Move:
                        {
                            var move = (BountyRig.Move)r.Byte();
                            float duration = r.Float(), impact = r.Float();
                            if (rec.remote != null) rec.remote.PlayNetworkMove(move, duration, impact);
                            break;
                        }
                        case TargetEventKind.Announce:
                        {
                            string text = r.String();
                            if (rec.remote != null) rec.remote.Announce(text);
                            break;
                        }
                        case TargetEventKind.Fx:
                            BountyFX.Replay(rec.remote, ReadFx(r));
                            break;
                    }
                    break;
                }
            }
        }

        static void PushState(TargetRec rec)
        {
            if (rec.remote != null)
                rec.remote.ApplyNetworkState(rec.pos, rec.yaw, rec.speed, rec.health, rec.maxHealth, rec.dead, rec.engaged, rec.glow);
        }

        enum TargetEventKind : byte { Move = 1, Announce = 2, Fx = 3 }

        bool TryOwned(BountyTarget t, out TargetRec rec)
        {
            rec = null;
            return t != null && !t.IsRemote && IsMultiplayer && _transport != null && _owned.TryGetValue(t, out rec);
        }

        void OnTargetAnimated(BountyTarget t, BountyRig.Move move, float duration, float impact)
        {
            if (!TryOwned(t, out var rec)) return;
            _w.Reset(Msg.TargetEvent).Int(rec.id).Byte((byte)TargetEventKind.Move).Byte((byte)move).Float(duration).Float(impact);
            SendToOthers(true);
        }

        void OnTargetAnnounced(BountyTarget t, string text)
        {
            if (!TryOwned(t, out var rec)) return;
            _w.Reset(Msg.TargetEvent).Int(rec.id).Byte((byte)TargetEventKind.Announce).String(text);
            SendToOthers(true);
        }

        void OnTargetFx(BountyTarget t, FxEvent e)
        {
            if (!TryOwned(t, out var rec)) return;
            _w.Reset(Msg.TargetEvent).Int(rec.id).Byte((byte)TargetEventKind.Fx);
            WriteFx(_w, e);
            SendToOthers(true);
        }

        static void WriteFx(NetWriter w, FxEvent e)
        {
            w.Byte((byte)e.kind).Byte(e.clip).Vec3(e.position).Vec3(e.vector).ColorHdr(e.color)
             .Float(e.a).Float(e.b).Float(e.c).Float(e.d).Float(e.e);
        }

        static FxEvent ReadFx(NetReader r) => new FxEvent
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
            e = r.Float(),
        };

        // ================================================================== crew contracts

        /// <summary>Guest: ask the host to accept / abandon / pay out a crew contract.</summary>
        void OnCrewRequest(BountyManager.CrewAsk ask, string bountyId)
        {
            if (State != CoopState.Connected || _transport == null) return;
            _w.Reset(Msg.CrewRequest).Byte((byte)ask).String(bountyId);
            _transport.Send(_transport.HostPeer, _w.Buffer, _w.Length, true);
        }

        /// <summary>Host: a crew contract changed; tell every guest.</summary>
        void OnCrewBroadcast(BountyManager.CrewUpdate u)
        {
            if (!IsHost || _transport == null) return;
            _w.Reset(Msg.CrewUpdate);
            WriteCrewUpdate(_w, u);
            SendToOthers(true);
        }

        static void WriteCrewUpdate(NetWriter w, BountyManager.CrewUpdate u)
        {
            w.Byte((byte)u.kind).String(u.bountyId).String(u.by).ULong((ulong)u.reward).Vec3(u.point).Bool(u.quiet);
        }

        static BountyManager.CrewUpdate ReadCrewUpdate(NetReader r) => new BountyManager.CrewUpdate
        {
            kind = (BountyManager.CrewEvent)r.Byte(),
            bountyId = r.String(),
            by = r.String(),
            reward = (long)r.ULong(),
            point = r.Vec3(),
            quiet = r.Bool(),
        };

        // ================================================================== bounties hitting other players

        /// <summary>We got downed crewmate <paramref name="playerId"/> back up: tell them.</summary>
        public static void SendRevive(byte playerId)
        {
            var s = Instance;
            if (s == null || s._transport == null || !IsMultiplayer || playerId == LocalId) return;
            var me = Local;
            string name = me != null ? me.profile.DisplayName : "Your crewmate";
            s._w.Reset(Msg.Revive).Byte(playerId).String(name);
            if (IsHost)
            {
                var p = Find(playerId);
                if (p != null && !p.isLocal) s._transport.Send(p.peer, s._w.Buffer, s._w.Length, true);
            }
            else if (State == CoopState.Connected) s._transport.Send(s._transport.HostPeer, s._w.Buffer, s._w.Length, true);
        }

        /// <summary>A bounty this game runs hit another player (<paramref name="playerId"/>): send it to them.</summary>
        public static void SendHunterDamage(byte playerId, float damage, Vector3 point, Vector3 knockback)
        {
            var s = Instance;
            if (s == null || s._transport == null || !IsMultiplayer) return;
            if (playerId == LocalId) { BountyHunters.HitLocal(damage, point, knockback); return; }
            s._w.Reset(Msg.HunterDamage).Byte(playerId).Float(damage).Vec3(point).Vec3(knockback);
            if (IsHost)
            {
                var p = Find(playerId);
                if (p != null && !p.isLocal) s._transport.Send(p.peer, s._w.Buffer, s._w.Length, true);
            }
            else if (State == CoopState.Connected) s._transport.Send(s._transport.HostPeer, s._w.Buffer, s._w.Length, true);
        }

        static void ApplyHunterDamage(NetReader r)
        {
            float damage = r.Float();
            var point = r.Vec3();
            var knockback = r.Vec3();
            BountyHunters.HitLocal(damage, point, knockback);
        }

        void ApplyTargetSpawn(NetReader r)
        {
            var rec = new TargetRec
            {
                id = r.Int(),
                owner = r.Byte(),
                bountyId = r.String(),
                pos = r.Vec3(),
                yaw = r.Float(),
                health = r.Float(),
                maxHealth = r.Float(),
                dead = r.Bool(),
                space = r.Int(),
            };
            rec.owner = OwnerOf(rec.id);   // ownership always comes from the id
            if (rec.owner == LocalId && State == CoopState.Connected) return;
            if (_targets.TryGetValue(rec.id, out var old) && old.remote != null) Destroy(old.remote.gameObject);
            _targets[rec.id] = rec;
        }

        void ApplyTargetDamage(NetReader r)
        {
            int id = r.Int();
            float amount = r.Float();
            var point = r.Vec3();
            var dir = r.Vec3();
            byte attacker = r.Byte();
            if (!_targets.TryGetValue(id, out var rec) || rec.local == null) return;
            // The bounty turns on whoever is shooting it.
            var who = Find(attacker);
            IBountyHunter hunter = who == null ? null : who.isLocal ? BountyHunters.Local : who.avatar;
            rec.local.ApplyNetworkDamage(amount, point, dir, hunter);
        }

        void OnRemoteTargetHit(BountyTarget target, float amount, Vector3 point, Vector3 dir)
        {
            var rec = RecOfCopy(target);
            if (rec == null) return;
            _w.Reset(Msg.TargetDamage).Int(rec.id).Float(amount).Vec3(point).Vec3(dir).Byte(LocalId);
            SendToOwner(rec);
        }

        /// <summary>We stunned a copy of someone else's bounty (e.g. a bomb): its owner stuns the real one.</summary>
        void OnRemoteTargetStun(BountyTarget target, float seconds)
        {
            var rec = RecOfCopy(target);
            if (rec == null) return;
            _w.Reset(Msg.TargetStun).Int(rec.id).Float(seconds);
            SendToOwner(rec);
        }

        void ApplyTargetStun(NetReader r)
        {
            int id = r.Int();
            float seconds = Mathf.Clamp(r.Float(), 0f, 10f);
            if (_targets.TryGetValue(id, out var rec) && rec.local != null) rec.local.Stun(seconds);
        }

        TargetRec RecOfCopy(BountyTarget copy)
        {
            foreach (var rec in _targets.Values) if (rec.remote == copy) return rec;
            return null;
        }

        /// <summary>Sends <see cref="_w"/> to the owner of a bounty (through the host when we're a guest).</summary>
        void SendToOwner(TargetRec rec)
        {
            if (_transport == null) return;
            if (IsHost)
            {
                var owner = Find(rec.owner);
                if (owner != null && !owner.isLocal) _transport.Send(owner.peer, _w.Buffer, _w.Length, true);
            }
            else if (State == CoopState.Connected) _transport.Send(_transport.HostPeer, _w.Buffer, _w.Length, true);
        }

        void DropTargetsOf(byte owner)
        {
            var gone = new List<int>();
            foreach (var t in _targets.Values)
                if (t.owner == owner && t.local == null) { if (t.remote != null) Destroy(t.remote.gameObject); gone.Add(t.id); }
            foreach (var id in gone) _targets.Remove(id);
        }

        /// <summary>Creates avatars and mirrored bounties once we're in the city (they live in the game scene).</summary>
        void EnsureWorldObjects()
        {
            if (CityPlayerSpawner.Player == null) return;
            CoopChat.Ensure();
            foreach (var p in _players)
            {
                if (p.isLocal || p.avatar != null) continue;
                p.avatar = RemotePlayer.Create(p);
            }
            foreach (var rec in _targets.Values)
            {
                if (rec.owner == LocalId) continue;
                // A story arena's enemies only show in the games of the hunters in that arena.
                if (rec.space != BountyHunters.LocalSpace)
                {
                    if (rec.remote != null) { Destroy(rec.remote.gameObject); rec.remote = null; }
                    continue;
                }
                if (rec.remote != null) continue;
                bool story = rec.bountyId != null && rec.bountyId.StartsWith(StoryPrefix, StringComparison.Ordinal);
                var def = story ? Story.StoryEnemies.FromRecipe(rec.bountyId.Substring(StoryPrefix.Length)) : BountyManager.Find(rec.bountyId);
                if (def == null) continue;
                rec.remote = BountyTarget.CreateRemote(def, rec.pos, Quaternion.Euler(0f, rec.yaw, 0f));
                rec.remote.Space = rec.space;
                PushState(rec);
                if (story)
                {
                    // A crewmate's mission boss: its health bar on our screen too.
                    if (def.threat >= ThreatLevel.High && !rec.dead) BountyHUD.Featured = rec.remote;
                }
                // The host's bounties are the crew's: waypoint, tracker and boss bar follow our copy.
                else if (State == CoopState.Connected && rec.owner == 0) BountyManager.LinkCrewTarget(rec.remote);
            }
        }

        // ================================================================== presence, messages

        void UpdatePresence()
        {
            var me = CoopProfile.Local();
            string status;
            switch (State)
            {
                case CoopState.Hosting: status = "Hosting a world (" + _players.Count + "/" + MaxPlayers + ")"; break;
                case CoopState.Connected: status = "In " + (Host != null ? Host.profile.DisplayName : "a friend") + "'s world"; break;
                case CoopState.Joining: status = "Joining a friend"; break;
                default: status = CityPlayerSpawner.Player != null ? "Hunting solo" : "In the main menu"; break;
            }
            SteamService.SetPresence(me.handle, me.hscId, status);
            if (IsHost) SteamService.SetLobbyData("host", me.DisplayName);
        }

        static string PauseStatus()
        {
            if (!IsMultiplayer) return null;
            var host = Host;
            return "CO-OP  //  " + _players.Count + " hunters in " + (IsHost ? "your" : (host != null ? host.profile.DisplayName + "'s" : "this")) +
                   " world  //  " + (IsHost ? "your story and contracts are the crew's" : "their story and contracts while you're here (yours wait at home)") +
                   "  //  shared elevators, traffic and cars  //  bosses scaled for " + _players.Count + "  //  the world keeps running while paused";
        }

        static void SystemMessage(string text)
        {
            Debug.Log("[Coop] " + text);
            ChatReceived?.Invoke(null, text, HUDTheme.Accent);
        }

        static void Toast(string text)
        {
            SystemMessage(text);
            HUDMessages.Show(text, HUDTheme.Accent);
        }
    }
}
