using System.Collections.Generic;

namespace Coop;

public abstract class CoopTransport
{
	public enum EventType
	{
		Connected,
		Data,
		Disconnected
	}

	public struct Event
	{
		public EventType type;

		public ulong peer;

		public byte[] data;

		public string reason;
	}

	public abstract bool IsHost { get; }

	public abstract ulong HostPeer { get; }

	public abstract string Describe { get; }

	public abstract void Send(ulong peer, byte[] data, int length, bool reliable);

	public abstract void Poll(List<Event> into);

	public abstract void Disconnect(ulong peer);

	public abstract void Shutdown();

	public virtual void Grace(ulong peer, float seconds)
	{
	}
}
