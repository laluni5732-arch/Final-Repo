using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Steamworks;
using UnityEngine;

namespace Coop;

public sealed class SteamTransport : CoopTransport
{
	private const float TimeoutSeconds = 45f;

	private readonly bool _host;

	private readonly ulong _hostId;

	private readonly HashSet<ulong> _known = new HashSet<ulong>();

	private readonly Dictionary<ulong, float> _lastHeard = new Dictionary<ulong, float>();

	private readonly List<ulong> _timedOut = new List<ulong>();

	private readonly IntPtr[] _messages = new IntPtr[64];

	private readonly List<Event> _pending = new List<Event>();

	private Callback<SteamNetworkingMessagesSessionRequest_t> _requestCb;

	private Callback<SteamNetworkingMessagesSessionFailed_t> _failedCb;

	private IntPtr _sendBuffer;

	private int _sendCapacity;

	private float _lastPoll = -1f;

	private bool _shut;

	private readonly List<ulong> _touch = new List<ulong>();

	private readonly HashSet<EResult> _reportedSend = new HashSet<EResult>();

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
			_known.Add(hostSteamId);
			_lastHeard[hostSteamId] = Time.unscaledTime;
			_pending.Add(new Event
			{
				type = EventType.Connected,
				peer = hostSteamId
			});
		}
	}

	private static SteamNetworkingIdentity Identity(ulong steamId)
	{
		SteamNetworkingIdentity result = default(SteamNetworkingIdentity);
		result.SetSteamID(new CSteamID(steamId));
		return result;
	}

	private void OnSessionRequest(SteamNetworkingMessagesSessionRequest_t req)
	{
		ulong steamID = req.m_identityRemote.GetSteamID().m_SteamID;
		bool num;
		if (!_host)
		{
			num = steamID == _hostId;
		}
		else
		{
			if (AllowPeer == null)
			{
				goto IL_003f;
			}
			num = AllowPeer(steamID);
		}
		if (!num)
		{
			return;
		}
		goto IL_003f;
		IL_003f:
		SteamNetworkingIdentity identityRemote = req.m_identityRemote;
		SteamNetworkingMessages.AcceptSessionWithUser(ref identityRemote);
	}

	private void OnSessionFailed(SteamNetworkingMessagesSessionFailed_t f)
	{
		ulong steamID = f.m_info.m_identityRemote.GetSteamID().m_SteamID;
		if (_known.Remove(steamID))
		{
			_lastHeard.Remove(steamID);
			_pending.Add(new Event
			{
				type = EventType.Disconnected,
				peer = steamID,
				reason = "Steam connection failed"
			});
		}
	}

	public override void Send(ulong peer, byte[] data, int length, bool reliable)
	{
		if (length <= 0 || _shut || !SteamService.Ready)
		{
			return;
		}
		if (length > _sendCapacity)
		{
			if (_sendBuffer != IntPtr.Zero)
			{
				Marshal.FreeHGlobal(_sendBuffer);
			}
			_sendCapacity = Mathf.NextPowerOfTwo(length);
			_sendBuffer = Marshal.AllocHGlobal(_sendCapacity);
		}
		Marshal.Copy(data, 0, _sendBuffer, length);
		SteamNetworkingIdentity identityRemote = Identity(peer);
		int nSendFlags = (reliable ? 8 : 0) | 0x20;
		EResult eResult = SteamNetworkingMessages.SendMessageToUser(ref identityRemote, _sendBuffer, (uint)length, nSendFlags, 0);
		if (eResult != EResult.k_EResultOK && _reportedSend.Add(eResult))
		{
			Debug.LogWarning("[Coop] Steam couldn't send a " + length + "-byte " + (reliable ? "reliable" : "unreliable") + " message: " + eResult);
		}
	}

	public override void Poll(List<Event> into)
	{
		if (_pending.Count > 0)
		{
			into.AddRange(_pending);
			_pending.Clear();
		}
		if (_shut || !SteamService.Ready)
		{
			return;
		}
		float unscaledTime = Time.unscaledTime;
		int num;
		do
		{
			num = SteamNetworkingMessages.ReceiveMessagesOnChannel(0, _messages, _messages.Length);
			for (int i = 0; i < num; i++)
			{
				SteamNetworkingMessage_t steamNetworkingMessage_t = Marshal.PtrToStructure<SteamNetworkingMessage_t>(_messages[i]);
				ulong steamID = steamNetworkingMessage_t.m_identityPeer.GetSteamID().m_SteamID;
				byte[] array = new byte[steamNetworkingMessage_t.m_cbSize];
				if (steamNetworkingMessage_t.m_cbSize > 0)
				{
					Marshal.Copy(steamNetworkingMessage_t.m_pData, array, 0, steamNetworkingMessage_t.m_cbSize);
				}
				SteamNetworkingMessage_t.Release(_messages[i]);
				if (!_known.Contains(steamID))
				{
					if ((!_host && steamID != _hostId) || (_host && AllowPeer != null && !AllowPeer(steamID)))
					{
						continue;
					}
					_known.Add(steamID);
					into.Add(new Event
					{
						type = EventType.Connected,
						peer = steamID
					});
				}
				_lastHeard[steamID] = unscaledTime;
				into.Add(new Event
				{
					type = EventType.Data,
					peer = steamID,
					data = array
				});
			}
		}
		while (num == _messages.Length);
		if (_lastPoll >= 0f && unscaledTime - _lastPoll > 2f)
		{
			_touch.Clear();
			_touch.AddRange(_lastHeard.Keys);
			foreach (ulong item in _touch)
			{
				if (_lastHeard[item] < unscaledTime)
				{
					_lastHeard[item] = unscaledTime;
				}
			}
		}
		_lastPoll = unscaledTime;
		_timedOut.Clear();
		foreach (KeyValuePair<ulong, float> item2 in _lastHeard)
		{
			if (unscaledTime - item2.Value > 45f)
			{
				_timedOut.Add(item2.Key);
			}
		}
		foreach (ulong item3 in _timedOut)
		{
			_lastHeard.Remove(item3);
			_known.Remove(item3);
			into.Add(new Event
			{
				type = EventType.Disconnected,
				peer = item3,
				reason = "Timed out (no word for " + Mathf.RoundToInt(45f) + " s)"
			});
		}
	}

	public void Touch(ulong peer)
	{
		if (_lastHeard.ContainsKey(peer))
		{
			_lastHeard[peer] = Mathf.Max(_lastHeard[peer], Time.unscaledTime);
		}
	}

	public override void Grace(ulong peer, float seconds)
	{
		if (_lastHeard.ContainsKey(peer))
		{
			_lastHeard[peer] = Mathf.Max(_lastHeard[peer], Time.unscaledTime + Mathf.Clamp(seconds, 0f, 180f));
		}
	}

	public override void Disconnect(ulong peer)
	{
		_known.Remove(peer);
		_lastHeard.Remove(peer);
		if (!_shut && SteamService.Ready)
		{
			SteamNetworkingIdentity identityRemote = Identity(peer);
			SteamNetworkingMessages.CloseSessionWithUser(ref identityRemote);
		}
	}

	public override void Shutdown()
	{
		if (_shut)
		{
			return;
		}
		foreach (ulong item in new List<ulong>(_known))
		{
			Disconnect(item);
		}
		_shut = true;
		_requestCb?.Dispose();
		_failedCb?.Dispose();
		_requestCb = null;
		_failedCb = null;
		if (_sendBuffer != IntPtr.Zero)
		{
			Marshal.FreeHGlobal(_sendBuffer);
		}
		_sendBuffer = IntPtr.Zero;
		_sendCapacity = 0;
	}
}
