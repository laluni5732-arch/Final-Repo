using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using UnityEngine;

namespace Coop;

public sealed class DirectTransport : CoopTransport
{
	private sealed class Conn
	{
		public ulong id;

		public TcpClient client;

		public NetworkStream stream;

		public byte[] recv = new byte[8192];

		public int recvLen;
	}

	public const int DefaultPort = 7777;

	private const int MaxFrame = 1048576;

	private readonly bool _host;

	private readonly string _describe;

	private TcpListener _listener;

	private Task _connecting;

	private readonly Dictionary<ulong, Conn> _conns = new Dictionary<ulong, Conn>();

	private readonly List<ulong> _dead = new List<ulong>();

	private ulong _nextId = 1uL;

	private bool _clientConnected;

	private bool _clientFailed;

	private TcpClient _pendingClient;

	private readonly byte[] _header = new byte[4];

	public override bool IsHost => _host;

	public override ulong HostPeer => 0uL;

	public override string Describe => _describe;

	private DirectTransport(bool host, string describe)
	{
		_host = host;
		_describe = describe;
	}

	public static DirectTransport Host(int port, IPAddress bind = null)
	{
		DirectTransport directTransport = new DirectTransport(host: true, "LAN " + LocalAddress() + ":" + port);
		directTransport._listener = new TcpListener(bind ?? IPAddress.Any, port);
		directTransport._listener.Start();
		return directTransport;
	}

	public static DirectTransport Join(string address, int port)
	{
		DirectTransport obj = new DirectTransport(host: false, "LAN " + address + ":" + port)
		{
			_pendingClient = new TcpClient
			{
				NoDelay = true
			}
		};
		obj._connecting = obj._pendingClient.ConnectAsync(address, port);
		return obj;
	}

	public static string LocalAddress()
	{
		try
		{
			IPAddress[] addressList = Dns.GetHostEntry(Dns.GetHostName()).AddressList;
			foreach (IPAddress iPAddress in addressList)
			{
				if (iPAddress.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(iPAddress))
				{
					return iPAddress.ToString();
				}
			}
		}
		catch
		{
		}
		return "127.0.0.1";
	}

	public override void Send(ulong peer, byte[] data, int length, bool reliable)
	{
		if (!_conns.TryGetValue(peer, out var value) || _dead.Contains(peer))
		{
			return;
		}
		try
		{
			_header[0] = (byte)length;
			_header[1] = (byte)(length >> 8);
			_header[2] = (byte)(length >> 16);
			_header[3] = (byte)(length >> 24);
			value.stream.Write(_header, 0, 4);
			value.stream.Write(data, 0, length);
		}
		catch (Exception)
		{
			if (!_dead.Contains(peer))
			{
				_dead.Add(peer);
			}
		}
	}

	public override void Poll(List<Event> into)
	{
		if (_host && _listener != null)
		{
			try
			{
				while (_listener.Pending())
				{
					TcpClient tcpClient = _listener.AcceptTcpClient();
					Tune(tcpClient);
					Conn conn = new Conn
					{
						id = _nextId++,
						client = tcpClient,
						stream = tcpClient.GetStream()
					};
					_conns[conn.id] = conn;
					into.Add(new Event
					{
						type = EventType.Connected,
						peer = conn.id
					});
				}
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[Coop] LAN listener: " + ex.Message);
			}
		}
		else if (!_host && !_clientConnected && !_clientFailed && _connecting != null && _connecting.IsCompleted)
		{
			if (_connecting.IsFaulted || !_pendingClient.Connected)
			{
				_clientFailed = true;
				into.Add(new Event
				{
					type = EventType.Disconnected,
					peer = 0uL,
					reason = "Couldn't reach " + _describe.Substring(4)
				});
			}
			else
			{
				_clientConnected = true;
				Tune(_pendingClient);
				_conns[0uL] = new Conn
				{
					id = 0uL,
					client = _pendingClient,
					stream = _pendingClient.GetStream()
				};
				into.Add(new Event
				{
					type = EventType.Connected,
					peer = 0uL
				});
			}
		}
		foreach (Conn value2 in _conns.Values)
		{
			Read(value2, into);
		}
		foreach (ulong item in _dead)
		{
			if (_conns.TryGetValue(item, out var value))
			{
				Close(value);
				_conns.Remove(item);
				into.Add(new Event
				{
					type = EventType.Disconnected,
					peer = item,
					reason = "Connection lost"
				});
			}
		}
		_dead.Clear();
	}

	private void Read(Conn c, List<Event> into)
	{
		try
		{
			Socket client = c.client.Client;
			if (client == null)
			{
				_dead.Add(c.id);
				return;
			}
			int available = client.Available;
			if (available == 0)
			{
				if (client.Poll(0, SelectMode.SelectRead) && client.Available == 0)
				{
					_dead.Add(c.id);
				}
				return;
			}
			while (available > 0)
			{
				if (c.recvLen + available > c.recv.Length)
				{
					Array.Resize(ref c.recv, Math.Max(c.recv.Length * 2, c.recvLen + available));
				}
				int num = c.stream.Read(c.recv, c.recvLen, available);
				if (num <= 0)
				{
					_dead.Add(c.id);
					return;
				}
				c.recvLen += num;
				available = client.Available;
			}
			int i;
			int num2;
			for (i = 0; c.recvLen - i >= 4; i += 4 + num2)
			{
				num2 = c.recv[i] | (c.recv[i + 1] << 8) | (c.recv[i + 2] << 16) | (c.recv[i + 3] << 24);
				if (num2 < 0 || num2 > 1048576)
				{
					_dead.Add(c.id);
					return;
				}
				if (c.recvLen - i - 4 < num2)
				{
					break;
				}
				byte[] array = new byte[num2];
				Array.Copy(c.recv, i + 4, array, 0, num2);
				into.Add(new Event
				{
					type = EventType.Data,
					peer = c.id,
					data = array
				});
			}
			if (i > 0)
			{
				Array.Copy(c.recv, i, c.recv, 0, c.recvLen - i);
				c.recvLen -= i;
			}
		}
		catch (Exception)
		{
			if (!_dead.Contains(c.id))
			{
				_dead.Add(c.id);
			}
		}
	}

	private static void Tune(TcpClient client)
	{
		try
		{
			client.NoDelay = true;
			client.SendBufferSize = 4194304;
			client.ReceiveBufferSize = 4194304;
			client.SendTimeout = 4000;
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[Coop] LAN socket options: " + ex.Message);
		}
	}

	private static void Close(Conn c)
	{
		try
		{
			c.stream?.Close();
		}
		catch
		{
		}
		try
		{
			c.client?.Close();
		}
		catch
		{
		}
	}

	public override void Disconnect(ulong peer)
	{
		if (_conns.TryGetValue(peer, out var value))
		{
			Close(value);
			_conns.Remove(peer);
		}
	}

	public override void Shutdown()
	{
		foreach (Conn value in _conns.Values)
		{
			Close(value);
		}
		_conns.Clear();
		try
		{
			_listener?.Stop();
		}
		catch
		{
		}
		_listener = null;
		if (!_clientConnected)
		{
			try
			{
				_pendingClient?.Close();
			}
			catch
			{
			}
		}
	}
}
