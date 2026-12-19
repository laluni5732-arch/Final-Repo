using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using UnityEngine;

namespace Coop
{
    /// <summary>
    /// Moves messages between this game and the other players. Two implementations: <see cref="SteamTransport"/>
    /// (Steam friends, peer-to-peer through Steam's relays) and <see cref="DirectTransport"/> (TCP over your local
    /// network or the same PC: for testing without Steam).
    /// </summary>
    public abstract class CoopTransport
    {
        public enum EventType { Connected, Data, Disconnected }

        public struct Event
        {
            public EventType type;
            public ulong peer;
            public byte[] data;
            public string reason;
        }

        public abstract bool IsHost { get; }
        /// <summary>Peer id of the host (only meaningful on a client).</summary>
        public abstract ulong HostPeer { get; }
        /// <summary>"Steam" / "LAN 192.168.1.4:7777".</summary>
        public abstract string Describe { get; }

        public abstract void Send(ulong peer, byte[] data, int length, bool reliable);
        /// <summary>Collects connects / messages / disconnects since the last call.</summary>
        public abstract void Poll(List<Event> into);
        public abstract void Disconnect(ulong peer);
        public abstract void Shutdown();
        /// <summary>
        /// Gives a peer <paramref name="seconds"/> before its silence counts as a time-out (it told us it's about to
        /// freeze, e.g. loading the city). Transports without their own time-out ignore it.
        /// </summary>
        public virtual void Grace(ulong peer, float seconds) { }
    }

    /// <summary>
    /// TCP connection (LAN or the same PC). Lets you test co-op with two copies of the game on one computer,
    /// which Steam can't do (it won't connect an account to itself). Messages are length-prefixed frames.
    /// </summary>
    public sealed class DirectTransport : CoopTransport
    {
        public const int DefaultPort = 7777;
        const int MaxFrame = 1 << 20;

        sealed class Conn
        {
            public ulong id;
            public TcpClient client;
            public NetworkStream stream;
            public byte[] recv = new byte[8192];
            public int recvLen;
        }

        readonly bool _host;
        readonly string _describe;
        TcpListener _listener;
        Task _connecting;
        readonly Dictionary<ulong, Conn> _conns = new Dictionary<ulong, Conn>();
        readonly List<ulong> _dead = new List<ulong>();
        ulong _nextId = 1;
        bool _clientConnected, _clientFailed;
        TcpClient _pendingClient;
        readonly byte[] _header = new byte[4];

        public override bool IsHost => _host;
        public override ulong HostPeer => 0;
        public override string Describe => _describe;

        DirectTransport(bool host, string describe) { _host = host; _describe = describe; }

        /// <summary>Listens for players on <paramref name="port"/>. <paramref name="bind"/> = null listens on every network card (LAN).</summary>
        public static DirectTransport Host(int port, IPAddress bind = null)
        {
            var t = new DirectTransport(true, "LAN " + LocalAddress() + ":" + port);
            t._listener = new TcpListener(bind ?? IPAddress.Any, port);
            t._listener.Start();
            return t;
        }

        public static DirectTransport Join(string address, int port)
        {
            var t = new DirectTransport(false, "LAN " + address + ":" + port);
            t._pendingClient = new TcpClient { NoDelay = true };
            t._connecting = t._pendingClient.ConnectAsync(address, port);
            return t;
        }

        /// <summary>This PC's address on the local network (what friends on the same Wi-Fi type in).</summary>
        public static string LocalAddress()
        {
            try
            {
                foreach (var ip in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                    if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip)) return ip.ToString();
            }
            catch { }
            return "127.0.0.1";
        }

        public override void Send(ulong peer, byte[] data, int length, bool reliable)
        {
            if (!_conns.TryGetValue(peer, out var c)) return;
            // Already lost: don't block on its socket again before the next poll closes it.
            if (_dead.Contains(peer)) return;
            try
            {
                _header[0] = (byte)length; _header[1] = (byte)(length >> 8); _header[2] = (byte)(length >> 16); _header[3] = (byte)(length >> 24);
                c.stream.Write(_header, 0, 4);
                c.stream.Write(data, 0, length);
            }
            catch (Exception) { if (!_dead.Contains(peer)) _dead.Add(peer); }
        }

        public override void Poll(List<Event> into)
        {
            if (_host && _listener != null)
            {
                try
                {
                    while (_listener.Pending())
                    {
                        var client = _listener.AcceptTcpClient();
                        Tune(client);
                        var c = new Conn { id = _nextId++, client = client, stream = client.GetStream() };
                        _conns[c.id] = c;
                        into.Add(new Event { type = EventType.Connected, peer = c.id });
                    }
                }
                catch (Exception e) { Debug.LogWarning("[Coop] LAN listener: " + e.Message); }
            }
            else if (!_host && !_clientConnected && !_clientFailed && _connecting != null && _connecting.IsCompleted)
            {
                if (_connecting.IsFaulted || !_pendingClient.Connected)
                {
                    _clientFailed = true;
                    into.Add(new Event { type = EventType.Disconnected, peer = 0, reason = "Couldn't reach " + _describe.Substring(4) });
                }
                else
                {
                    _clientConnected = true;
                    Tune(_pendingClient);
                    _conns[0] = new Conn { id = 0, client = _pendingClient, stream = _pendingClient.GetStream() };
                    into.Add(new Event { type = EventType.Connected, peer = 0 });
                }
            }

            foreach (var c in _conns.Values) Read(c, into);

            foreach (var id in _dead)
            {
                if (!_conns.TryGetValue(id, out var c)) continue;
                Close(c);
                _conns.Remove(id);
                into.Add(new Event { type = EventType.Disconnected, peer = id, reason = "Connection lost" });
            }
            _dead.Clear();
        }

        void Read(Conn c, List<Event> into)
        {
            try
            {
                var sock = c.client.Client;
                if (sock == null) { _dead.Add(c.id); return; }
                int avail = sock.Available;
                if (avail == 0)
                {
                    // Readable with nothing to read = the other side closed the connection.
                    if (sock.Poll(0, SelectMode.SelectRead) && sock.Available == 0) _dead.Add(c.id);
                    return;
                }
                while (avail > 0)
                {
                    if (c.recvLen + avail > c.recv.Length) Array.Resize(ref c.recv, Math.Max(c.recv.Length * 2, c.recvLen + avail));
                    int n = c.stream.Read(c.recv, c.recvLen, avail);
                    if (n <= 0) { _dead.Add(c.id); return; }
                    c.recvLen += n;
                    avail = sock.Available;
                }
                int pos = 0;
                while (c.recvLen - pos >= 4)
                {
                    int len = c.recv[pos] | (c.recv[pos + 1] << 8) | (c.recv[pos + 2] << 16) | (c.recv[pos + 3] << 24);
                    if (len < 0 || len > MaxFrame) { _dead.Add(c.id); return; }
                    if (c.recvLen - pos - 4 < len) break;
                    var data = new byte[len];
                    Array.Copy(c.recv, pos + 4, data, 0, len);
                    into.Add(new Event { type = EventType.Data, peer = c.id, data = data });
                    pos += 4 + len;
                }
                if (pos > 0)
                {
                    Array.Copy(c.recv, pos, c.recv, 0, c.recvLen - pos);
                    c.recvLen -= pos;
                }
            }
            catch (Exception) { if (!_dead.Contains(c.id)) _dead.Add(c.id); }
        }

        /// <summary>
        /// A friend whose game is frozen (loading the city) stops reading: with the default small buffers our blocking
        /// writes would then freeze this game too. A big send buffer rides out a long load; a write that still can't
        /// get through in a few seconds drops that player instead of hanging everyone.
        /// </summary>
        static void Tune(TcpClient client)
        {
            try
            {
                client.NoDelay = true;
                client.SendBufferSize = 4 << 20;
                client.ReceiveBufferSize = 4 << 20;
                client.SendTimeout = 4000;
            }
            catch (Exception e) { Debug.LogWarning("[Coop] LAN socket options: " + e.Message); }
        }

        static void Close(Conn c)
        {
            try { c.stream?.Close(); } catch { }
            try { c.client?.Close(); } catch { }
        }

        public override void Disconnect(ulong peer)
        {
            if (!_conns.TryGetValue(peer, out var c)) return;
            Close(c);
            _conns.Remove(peer);
        }

        public override void Shutdown()
        {
            foreach (var c in _conns.Values) Close(c);
            _conns.Clear();
            try { _listener?.Stop(); } catch { }
            _listener = null;
            if (!_clientConnected) try { _pendingClient?.Close(); } catch { }
        }
    }
}
