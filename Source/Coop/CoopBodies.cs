using System;
using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using UnityEngine;

namespace Coop;

internal sealed class CoopBodies
{
	private struct Known
	{
		public BodyMode mode;

		public byte carrier;

		public int vehicleNet;

		public byte seat;

		public Vector3 point;
	}

	private readonly CoopSession _s;

	private readonly NetWriter _w = new NetWriter();

	private bool _active;

	private float _nextHeal;

	private readonly Dictionary<string, Known> _known = new Dictionary<string, Known>();

	public CoopBodies(CoopSession s)
	{
		_s = s;
	}

	public static bool IsBodyMessage(Msg type)
	{
		if (type != Msg.BodyState)
		{
			return type == Msg.BodyGrab;
		}
		return true;
	}

	public void Begin()
	{
		End();
		_active = true;
		_known.Clear();
		BountyBody.LocalChanged += OnLocalChanged;
		BountyBody.GrabRequest = RequestGrab;
		BountyBody.RemoteAnchor = AnchorOf;
		BountyBody.PlayerName = NameOf;
	}

	public void End()
	{
		if (!_active)
		{
			return;
		}
		_active = false;
		BountyBody.LocalChanged -= OnLocalChanged;
		if (BountyBody.GrabRequest == new Func<BountyBody, bool>(RequestGrab))
		{
			BountyBody.GrabRequest = null;
		}
		if (BountyBody.RemoteAnchor == new Func<byte, Transform>(AnchorOf))
		{
			BountyBody.RemoteAnchor = null;
		}
		if (BountyBody.PlayerName == new Func<byte, string>(NameOf))
		{
			BountyBody.PlayerName = null;
		}
		_known.Clear();
		foreach (BountyBody item in new List<BountyBody>(BountyBody.All.Values))
		{
			if (!(item == null))
			{
				item.GrabPending = false;
				if (!item.HeldByLocal && (item.Mode == BodyMode.Carried || item.Mode == BodyMode.Bike))
				{
					item.DropHere(item.Position, Vector3.zero);
				}
			}
		}
	}

	private bool RequestGrab(BountyBody b)
	{
		if (!_active || b == null || !Shared(b))
		{
			return false;
		}
		if (CoopSession.IsHost)
		{
			return false;
		}
		_w.Reset(Msg.BodyGrab).String(b.Id);
		_s.SendWorld(_w, reliable: true);
		return true;
	}

	private static Transform AnchorOf(byte id)
	{
		CoopPlayer coopPlayer = CoopSession.Find(id);
		if (coopPlayer == null || coopPlayer.isLocal || coopPlayer.avatar == null || !coopPlayer.avatar.isActiveAndEnabled)
		{
			return null;
		}
		return coopPlayer.avatar.transform;
	}

	private static string NameOf(byte id)
	{
		return CoopSession.Find(id)?.profile.DisplayName;
	}

	private static bool Shared(BountyBody b)
	{
		if (b != null && b.Definition != null)
		{
			return BountyManager.IsCrewOpen(b.Definition);
		}
		return false;
	}

	private void OnLocalChanged(BountyBody b)
	{
		if (_active && Shared(b))
		{
			Write(b);
			_s.SendWorld(_w, reliable: true);
			if (!CoopSession.IsHost)
			{
				Vector3 point = ((b.Mode == BodyMode.Trunk && b.Vehicle != null) ? BountyBody.TrunkPoint(b.Vehicle) : b.Position);
				_known[b.Id] = new Known
				{
					mode = b.Mode,
					carrier = b.Carrier,
					vehicleNet = b.VehicleNet,
					seat = (byte)Mathf.Clamp(b.Seat, 0, 255),
					point = point
				};
			}
		}
	}

	private void Write(BountyBody b)
	{
		Vector3 v = ((b.Mode == BodyMode.Ground) ? b.Position : ((b.Mode == BodyMode.Trunk && b.Vehicle != null) ? BountyBody.TrunkPoint(b.Vehicle) : b.Position));
		_w.Reset(Msg.BodyState).String(b.Id).Byte((byte)b.Mode)
			.Byte(b.Carrier)
			.Int(b.VehicleNet)
			.Byte((byte)Mathf.Clamp(b.Seat, 0, 255))
			.Vec3(v);
	}

	public void SendAllTo(ulong peer)
	{
		if (!_active)
		{
			return;
		}
		foreach (BountyBody value in BountyBody.All.Values)
		{
			if (!(value == null) && Shared(value) && value.Mode != BodyMode.Gone)
			{
				Write(value);
				_s.SendTo(peer, _w, reliable: true);
			}
		}
	}

	public void OnHostMessage(CoopPlayer from, Msg type, NetReader r, byte[] raw)
	{
		if (!_active)
		{
			return;
		}
		switch (type)
		{
		case Msg.BodyGrab:
		{
			BountyBody bountyBody2 = BountyBody.Find(r.String());
			if (!(bountyBody2 == null) && Shared(bountyBody2))
			{
				if ((bountyBody2.Mode == BodyMode.Ground || bountyBody2.Mode == BodyMode.Trunk) && !bountyBody2.Animating)
				{
					bountyBody2.ApplyNetwork(BodyMode.Carried, from.id, -1, 0, bountyBody2.Position, carrierIsLocal: false);
				}
				Write(bountyBody2);
				if (bountyBody2.Carrier == from.id)
				{
					_s.SendWorld(_w, reliable: true);
				}
				else
				{
					_s.SendTo(from.peer, _w, reliable: true);
				}
			}
			break;
		}
		case Msg.BodyState:
		{
			string bountyId;
			Known st = Read(r, out bountyId);
			BountyBody bountyBody = BountyBody.Find(bountyId);
			if (bountyBody == null)
			{
				bountyBody = Make(bountyId, st.point);
				if (bountyBody == null)
				{
					break;
				}
			}
			if (bountyBody.Carrier != from.id)
			{
				Write(bountyBody);
				_s.SendTo(from.peer, _w, reliable: true);
			}
			else
			{
				Apply(bountyBody, st);
				_s.RelayRaw(raw, from.peer, reliable: true);
			}
			break;
		}
		}
	}

	public void OnClientMessage(Msg type, NetReader r)
	{
		if (!_active || type != Msg.BodyState)
		{
			return;
		}
		string bountyId;
		Known known = Read(r, out bountyId);
		_known[bountyId] = known;
		BountyBody bountyBody = BountyBody.Find(bountyId) ?? Make(bountyId, known.point);
		if (!(bountyBody == null))
		{
			if (known.mode == BodyMode.Carried && known.carrier == CoopSession.LocalId && bountyBody.HeldByLocal)
			{
				bountyBody.GrabPending = false;
			}
			else
			{
				Apply(bountyBody, known);
			}
		}
	}

	private static Known Read(NetReader r, out string bountyId)
	{
		bountyId = r.String();
		return new Known
		{
			mode = (BodyMode)r.Byte(),
			carrier = r.Byte(),
			vehicleNet = r.Int(),
			seat = r.Byte(),
			point = r.Vec3()
		};
	}

	private static BountyBody Make(string bountyId, Vector3 point)
	{
		BountyDefinition bountyDefinition = BountyManager.Find(bountyId);
		if (bountyDefinition == null || !BountyManager.IsCrewOpen(bountyDefinition))
		{
			return null;
		}
		return BountyBody.Lying(bountyDefinition, point);
	}

	private static void Apply(BountyBody b, Known st)
	{
		if (st.mode == BodyMode.Gone)
		{
			b.Remove();
		}
		else
		{
			b.ApplyNetwork(st.mode, st.carrier, st.vehicleNet, st.seat, st.point, st.carrier == CoopSession.LocalId && st.carrier != byte.MaxValue);
		}
	}

	public void OnPlayerLeft(byte id)
	{
		if (!_active)
		{
			return;
		}
		foreach (BountyBody item in new List<BountyBody>(BountyBody.All.Values))
		{
			if (!(item == null) && item.Carrier == id && (item.Mode == BodyMode.Carried || item.Mode == BodyMode.Bike))
			{
				item.DropHere(item.Position, Vector3.zero);
				if (CoopSession.IsHost && Shared(item))
				{
					Write(item);
					_s.SendWorld(_w, reliable: true);
				}
			}
		}
	}

	public void Tick()
	{
		if (!_active || CoopSession.IsHost || Time.unscaledTime < _nextHeal)
		{
			return;
		}
		_nextHeal = Time.unscaledTime + 1f;
		if (CityPlayerController.Active == null || _known.Count == 0)
		{
			return;
		}
		foreach (KeyValuePair<string, Known> item in _known)
		{
			if (item.Value.mode != BodyMode.Gone && !(BountyBody.Find(item.Key) != null))
			{
				BountyBody bountyBody = Make(item.Key, item.Value.point);
				if (bountyBody != null)
				{
					Apply(bountyBody, item.Value);
				}
			}
		}
	}
}
