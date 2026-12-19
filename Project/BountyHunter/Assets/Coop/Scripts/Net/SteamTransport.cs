#if (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX) && !DISABLESTEAMWORKS
#define COOP_STEAM
#endif

#if COOP_STEAM
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Steamworks;
using UnityEngine;

namespace Coop
{
    /// <summary>
    /// Peer-to-peer messages through Steam (ISteamNetworkingMessages): works across the internet without port
    /// forwarding, using Steam's relay network. Peers are Steam IDs.
    /// </summary>
    public sealed class SteamTransport : CoopTransport
    {
        // Silence this long = they're gone. Generous: a friend on a slow PC can freeze for a while loading the city
        // (they also ask for extra time first, see Grace), and dropping a player who's still there is worse than
        // noticing a crashed one a little later.
        const float TimeoutSeconds = 45f;

        readonly bool _host;
        readonly ulong _hostId;
        readonly HashSet<ulong> _known = new HashSet<ulong>();
        readonly Dictionary<ulong, float> _lastHeard = new Dictionary<ulong, float>();
        readonly List<ulong> _timedOut = new List<ulong>();
        readonly IntPtr[] _messages = new IntPtr[64];
        readonly List<Event> _pending = new List<Event>();
        Callback<SteamNetworkingMessagesSessionRequest_t> _requestCb;
        Callback<SteamNetworkingMessagesSessionFailed_t> _failedCb;
        IntPtr _sendBuffer;
        int _sendCapacity;
        float _lastPoll = -1f;
        bool _shut;
        readonly List<ulong> _touch = new List<ulong>();
        readonly HashSet<EResult> _reportedSend = new HashSet<EResult>();

        /// <summary>Host only: which Steam users may connect (lobby members). Null = anyone.</summary>
        public Func<ulong, bool> AllowPeer;

        public override bool IsHost => _host;
        public override ulong HostPeer => _hostId;
        public override string Describe => "Steam";

        public SteamTransport(bool host, ulong hostSteamId)
        {
            _host = host;
            _hostId = hostSteamId;
            _requestCb = Callback<SteamNetworkingMessagesSessionRequest_t>.Create(OnSessionRequest);
            _failedCb = Callback<SteamNetworkingMessagesSessionFailed_t>.Create(OnSessionFailed);
            if (!host)
            {
                // A client talks to the host straight away (the first message opens the session).
                _known.Add(hostSteamId);
                _lastHeard[hostSteamId] = Time.unscaledTime;
                _pending.Add(new Event { type = EventType.Connected, peer = hostSteamId });
            }
        }

        static SteamNetworkingIdentity Identity(ulong steamId)
        {
            var id = new SteamNetworkingIdentity();
            id.SetSteamID(new CSteamID(steamId));
            return id;
        }

        void OnSessionRequest(SteamNetworkingMessagesSessionRequest_t req)
        {
            ulong peer = req.m_identityRemote.GetSteamID().m_SteamID;
            bool ok = _host ? (AllowPeer == null || AllowPeer(peer)) : peer == _hostId;
            if (!ok) return;
            var id = req.m_identityRemote;
            SteamNetworkingMessages.AcceptSessionWithUser(ref id);
        }

        void OnSessionFailed(SteamNetworkingMessagesSessionFailed_t f)
        {
            ulong peer = f.m_info.m_identityRemote.GetSteamID().m_SteamID;
            if (!_known.Remove(peer)) return;
            _lastHeard.Remove(peer);
            _pending.Add(new Event { type = EventType.Disconnected, peer = peer, reason = "Steam connection failed" });
        }

        public override void Send(ulong peer, byte[] data, int length, bool reliable)
        {
            if (length <= 0 || _shut || !SteamService.Ready) return;   // never call into Steam after it was shut down
            if (length > _sendCapacity)
            {
                if (_sendBuffer != IntPtr.Zero) Marshal.FreeHGlobal(_sendBuffer);
                _sendCapacity = Mathf.NextPowerOfTwo(length);
                _sendBuffer = Marshal.AllocHGlobal(_sendCapacity);
            }
            Marshal.Copy(data, 0, _sendBuffer, length);
            var id = Identity(peer);
            int flags = (reliable ? Constants.k_nSteamNetworkingSend_Reliable : Constants.k_nSteamNetworkingSend_Unreliable)
                        | Constants.k_nSteamNetworkingSend_AutoRestartBrokenSession;
            var result = SteamNetworkingMessages.SendMessageToUser(ref id, _sendBuffer, (uint)length, flags, 0);
            // Say once per kind of failure (a full send queue would otherwise log 15 times a second).
            if (result != EResult.k_EResultOK && _reportedSend.Add(result))
                Debug.LogWarning("[Coop] Steam couldn't send a " + length + "-byte " + (reliable ? "reliable" : "unreliable") + " message: " + result);
        }

        public override void Poll(List<Event> into)
        {
            if (_pending.Count > 0) { into.AddRange(_pending); _pending.Clear(); }
            if (_shut || !SteamService.Ready) return;
            float now = Time.unscaledTime;
            int n;
            do
            {
                n = SteamNetworkingMessages.ReceiveMessagesOnChannel(0, _messages, _messages.Length);
                for (int i = 0; i < n; i++)
                {
                    var msg = Marshal.PtrToStructure<SteamNetworkingMessage_t>(_messages[i]);
                    ulong peer = msg.m_identityPeer.GetSteamID().m_SteamID;
                    var data = new byte[msg.m_cbSize];
                    if (msg.m_cbSize > 0) Marshal.Copy(msg.m_pData, data, 0, msg.m_cbSize);
                    SteamNetworkingMessage_t.Release(_messages[i]);

                    if (!_known.Contains(peer))
                    {
                        if (!_host && peer != _hostId) continue;
                        if (_host && AllowPeer != null && !AllowPeer(peer)) continue;
                        _known.Add(peer);
                        into.Add(new Event { type = EventType.Connected, peer = peer });
                    }
                    _lastHeard[peer] = now;
                    into.Add(new Event { type = EventType.Data, peer = peer, data = data });
                }
            } while (n == _messages.Length);

            // Steam sessions have no "closed" event when a game crashes: everyone sends state ~15x a second,
            // so silence means they're gone.
            // We were the ones frozen (loading, a long hitch): their silence was ours, so it doesn't count.
            if (_lastPoll >= 0f && now - _lastPoll > 2f)
            {
                _touch.Clear();
                _touch.AddRange(_lastHeard.Keys);
                foreach (var peer in _touch) if (_lastHeard[peer] < now) _lastHeard[peer] = now;
            }
            _lastPoll = now;

            _timedOut.Clear();
            foreach (var kv in _lastHeard)
                if (now - kv.Value > TimeoutSeconds) _timedOut.Add(kv.Key);
            foreach (var peer in _timedOut)
            {
                _lastHeard.Remove(peer);
                _known.Remove(peer);
                into.Add(new Event { type = EventType.Disconnected, peer = peer, reason = "Timed out (no word for " + Mathf.RoundToInt(TimeoutSeconds) + " s)" });
            }
        }

        /// <summary>Resets a peer's timeout (e.g. while we were frozen loading the city).</summary>
        public void Touch(ulong peer)
        {
            if (_lastHeard.ContainsKey(peer)) _lastHeard[peer] = Mathf.Max(_lastHeard[peer], Time.unscaledTime);
        }

        /// <summary>The peer said it's about to freeze (loading): its silence starts counting <paramref name="seconds"/> from now.</summary>
        public override void Grace(ulong peer, float seconds)
        {
            if (_lastHeard.ContainsKey(peer)) _lastHeard[peer] = Mathf.Max(_lastHeard[peer], Time.unscaledTime + Mathf.Clamp(seconds, 0f, 180f));
        }

        public override void Disconnect(ulong peer)
        {
            _known.Remove(peer);
            _lastHeard.Remove(peer);
            if (_shut || !SteamService.Ready) return;
            var id = Identity(peer);
            SteamNetworkingMessages.CloseSessionWithUser(ref id);
        }

        public override void Shutdown()
        {
            if (_shut) return;
            foreach (var peer in new List<ulong>(_known)) Disconnect(peer);
            _shut = true;
            _requestCb?.Dispose();
            _failedCb?.Dispose();
            _requestCb = null;
            _failedCb = null;
            if (_sendBuffer != IntPtr.Zero) Marshal.FreeHGlobal(_sendBuffer);
            _sendBuffer = IntPtr.Zero;
            _sendCapacity = 0;
        }
    }
}
#endif
