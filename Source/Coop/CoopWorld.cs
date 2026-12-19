using System;
using System.Collections.Generic;
using CyberpunkCity;
using Districts;
using GameHUD;
using GameMenu;
using UnityEngine;
using Vehicles;

namespace Coop;

internal sealed class CoopWorld
{
	private enum VehicleAsk : byte
	{
		Enter = 1,
		Exit,
		Knock,
		Ride,
		Leave
	}

	private sealed class VehicleRec
	{
		public byte owner;

		public bool driven;

		public byte[] passengers;

		public byte[] Seats(CityVehicle v)
		{
			int num = ((v != null) ? Mathf.Max(0, v.SeatCount - 1) : 0);
			if (passengers == null || passengers.Length != num)
			{
				byte[] array = new byte[num];
				for (int i = 0; i < num; i++)
				{
					array[i] = ((passengers != null && i < passengers.Length) ? passengers[i] : byte.MaxValue);
				}
				passengers = array;
			}
			return passengers;
		}

		public bool Remove(byte id)
		{
			bool result = false;
			if (passengers != null)
			{
				for (int i = 0; i < passengers.Length; i++)
				{
					if (passengers[i] == id)
					{
						passengers[i] = byte.MaxValue;
						result = true;
					}
				}
			}
			return result;
		}
	}

	private readonly CoopSession _s;

	private readonly NetWriter _w = new NetWriter();

	private readonly Dictionary<int, VehicleRec> _vehicles = new Dictionary<int, VehicleRec>();

	private readonly Dictionary<int, ItemPickup> _pickups = new Dictionary<int, ItemPickup>();

	private readonly Dictionary<CityVehicle, float> _sentAt = new Dictionary<CityVehicle, float>();

	private readonly List<(Msg type, byte[] data)> _pending = new List<(Msg, byte[])>();

	private readonly List<Vector3> _guestPositions = new List<Vector3>();

	private bool _active;

	private bool _host;

	private bool _needReset;

	private int _pickupCounter;

	private int _trafficCursor;

	private float _clockTimer;

	private float _elevTimer;

	private float _trafficTimer;

	private const float TrafficRange = 320f;

	private const int TrafficPerPacket = 56;

	private static bool WorldReady
	{
		get
		{
			if (CityTrafficSystem.Instance != null)
			{
				return CityPlayerSpawner.Player != null;
			}
			return false;
		}
	}

	private VehicleRec Rec(int idx, byte owner, bool driven)
	{
		if (!_vehicles.TryGetValue(idx, out var value))
		{
			value = (_vehicles[idx] = new VehicleRec());
		}
		value.owner = owner;
		value.driven = driven;
		return value;
	}

	public CoopWorld(CoopSession s)
	{
		_s = s;
	}

	public void Begin(bool host)
	{
		End();
		_active = true;
		_host = host;
		CityNet.Role = (host ? CityNet.NetRole.Host : CityNet.NetRole.Client);
		CityNet.ElevatorPress = OnLocalElevatorPress;
		CityNet.DriveRequest = OnDriveRequest;
		CityNet.DriveExited = OnDriveExited;
		CityNet.RideRequest = OnRideRequest;
		CityNet.RideExited = OnRideExited;
		CityNet.LocalId = CoopSession.LocalId;
		CityNet.KnockedLoose = OnKnockedLoose;
		CityNet.VehicleRecycled = OnRecycled;
		CityElevator.NetDirty += OnElevatorDirty;
		ItemPickup.Dropped += OnLocalDrop;
		ItemPickup.NetworkTake = OnTake;
		OwnedCars.Spawned += OnOwnedSpawned;
		OwnedCars.Removed += OnOwnedRemoved;
		OwnedCars.Restyled += OnOwnedRestyled;
		OwnedCars.Reindex();
		StreetBreakables.NetBroken = OnLocalPropBroken;
		CarDamage.NetChanged = OnLocalCarDamage;
		TrafficDrivers.NetKilled = OnLocalDriverKilled;
		_needReset = !host;
	}

	public void End()
	{
		if (!_active)
		{
			return;
		}
		bool num = !_host;
		_active = false;
		CityNet.Role = CityNet.NetRole.Offline;
		CityNet.ElevatorPress = null;
		CityNet.DriveRequest = null;
		CityNet.DriveExited = null;
		CityNet.RideRequest = null;
		CityNet.RideExited = null;
		CityNet.LocalId = 0;
		CityNet.KnockedLoose = null;
		CityNet.VehicleRecycled = null;
		CityElevator.NetDirty -= OnElevatorDirty;
		ItemPickup.Dropped -= OnLocalDrop;
		if (ItemPickup.NetworkTake == new Func<ItemPickup, bool>(OnTake))
		{
			ItemPickup.NetworkTake = null;
		}
		OwnedCars.Spawned -= OnOwnedSpawned;
		OwnedCars.Removed -= OnOwnedRemoved;
		OwnedCars.Restyled -= OnOwnedRestyled;
		if (StreetBreakables.NetBroken == new Action<int, Vector3>(OnLocalPropBroken))
		{
			StreetBreakables.NetBroken = null;
		}
		if (CarDamage.NetChanged == new Action<CityVehicle, float>(OnLocalCarDamage))
		{
			CarDamage.NetChanged = null;
		}
		if (TrafficDrivers.NetKilled == new Action<CityVehicle>(OnLocalDriverKilled))
		{
			TrafficDrivers.NetKilled = null;
		}
		if (num)
		{
			foreach (CityElevator item in CityElevator.All)
			{
				if (item != null)
				{
					item.TakeOverAuthority();
				}
			}
		}
		OwnedCars.RemoveMirrors();
		OwnedCars.Reindex();
		CityVehicles.AdoptRemotes();
		foreach (CityVehicle item2 in CityVehicle.All)
		{
			if (item2 != null)
			{
				item2.RequestPending = false;
			}
		}
		_vehicles.Clear();
		_pickups.Clear();
		_pending.Clear();
		_sentAt.Clear();
	}

	public void Tick()
	{
		if (!_active)
		{
			return;
		}
		if (!_host)
		{
			if (!WorldReady)
			{
				return;
			}
			if (_needReset)
			{
				_needReset = false;
				CityVehicles.ResetAll();
				AnnounceOwnCars();
			}
			if (_pending.Count > 0)
			{
				List<(Msg, byte[])> list = new List<(Msg, byte[])>(_pending);
				_pending.Clear();
				foreach (var (type, array) in list)
				{
					try
					{
						HandleWorld(type, new NetReader(array, 1, array.Length - 1), array, 0uL, byte.MaxValue);
					}
					catch (Exception ex)
					{
						Debug.LogWarning("[Coop] Bad world message: " + ex.Message);
					}
				}
			}
		}
		if (!CoopSession.IsMultiplayer || !WorldReady)
		{
			return;
		}
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		if (_host)
		{
			if ((_clockTimer -= unscaledDeltaTime) <= 0f)
			{
				_clockTimer = 0.5f;
				_w.Reset(Msg.WorldClock).Double(CityNet.Clock);
				_s.SendWorld(_w, reliable: false);
			}
			if ((_elevTimer -= unscaledDeltaTime) <= 0f)
			{
				_elevTimer = 0.1f;
				foreach (CityElevator item in CityElevator.All)
				{
					if (item != null)
					{
						SendElevator(item, reliable: false);
					}
				}
			}
			if ((_trafficTimer -= unscaledDeltaTime) <= 0f)
			{
				_trafficTimer = 0.05f;
				SendTraffic();
			}
		}
		SendVehicleStates();
	}

	private static bool IsWorldMessage(Msg type)
	{
		if (((int)type < 20 || (int)type > 33) && type != Msg.PropBroken && type != Msg.VehicleDamage)
		{
			return type == Msg.DriverKilled;
		}
		return true;
	}

	public bool OnHostMessage(CoopPlayer from, Msg type, NetReader r, byte[] raw)
	{
		if (!IsWorldMessage(type))
		{
			return false;
		}
		if (!_active || !WorldReady)
		{
			return true;
		}
		HandleWorld(type, r, raw, from.peer, from.id);
		return true;
	}

	public bool OnClientMessage(Msg type, NetReader r, byte[] raw)
	{
		if (!IsWorldMessage(type))
		{
			return false;
		}
		if (!_active)
		{
			return true;
		}
		if (!WorldReady || _needReset || _pending.Count > 0)
		{
			if (type != Msg.Traffic && type != Msg.VehicleState && type != Msg.WorldClock && type != Msg.ElevatorState && _pending.Count < 2000)
			{
				_pending.Add((type, (byte[])raw.Clone()));
			}
			return true;
		}
		HandleWorld(type, r, raw, 0uL, byte.MaxValue);
		return true;
	}

	private void HandleWorld(Msg type, NetReader r, byte[] raw, ulong fromPeer, byte fromId)
	{
		switch (type)
		{
		case Msg.WorldClock:
		{
			double num = r.Double() + 0.05;
			double num2 = num - CityNet.Clock;
			if (Math.Abs(num2) > 1.0)
			{
				CityNet.Clock = num;
			}
			else
			{
				CityNet.Clock += num2 * 0.25;
			}
			break;
		}
		case Msg.ElevatorPress:
			if (_host)
			{
				int num4 = r.Byte();
				CityElevatorButton.Kind kind = (CityElevatorButton.Kind)r.Byte();
				int stop = r.Byte();
				if (num4 < CityElevator.All.Count && CityElevator.All[num4] != null)
				{
					CityElevator.All[num4].Press(kind, stop);
				}
			}
			break;
		case Msg.ElevatorState:
			if (!_host)
			{
				ReadElevator(r);
			}
			break;
		case Msg.Traffic:
			if (!_host)
			{
				ReadTraffic(r);
			}
			break;
		case Msg.VehicleRequest:
			if (_host)
			{
				HostVehicleRequest(r, fromId);
			}
			break;
		case Msg.VehicleOwner:
			if (!_host)
			{
				ReadVehicleOwner(r);
			}
			break;
		case Msg.VehicleState:
			ReadVehicleState(r, raw, fromPeer, fromId);
			break;
		case Msg.VehicleReturn:
			if (!_host)
			{
				CityVehicle cityVehicle3 = CityVehicles.Find(r.UShort());
				int lane = r.UShort();
				float s = r.Float();
				if (cityVehicle3 != null)
				{
					CityVehicles.ReturnToTraffic(cityVehicle3, lane, s);
				}
			}
			break;
		case Msg.PickupSpawn:
			ReadPickupSpawn(r, raw, fromPeer);
			break;
		case Msg.PickupTake:
			if (_host)
			{
				HostPickupTake(r.Int(), fromId);
			}
			break;
		case Msg.PickupTaken:
			if (!_host)
			{
				ApplyPickupTaken(r.Int(), r.Byte());
			}
			break;
		case Msg.WorldSnapshot:
			if (!_host)
			{
				ReadSnapshot(r);
			}
			break;
		case Msg.OwnedCarSpawn:
			ReadOwnedSpawn(r, raw, fromPeer, fromId);
			break;
		case Msg.OwnedCarRemove:
		{
			byte b = r.Byte();
			if (_host)
			{
				b = fromId;
				raw[1] = fromId;
			}
			int num3 = r.UShort();
			if (_host)
			{
				_s.RelayWorld(raw, fromPeer, reliable: true);
				_vehicles.Remove(num3);
			}
			if (b != CoopSession.LocalId)
			{
				OwnedCars.RemoveMirror(num3);
			}
			break;
		}
		case Msg.PropBroken:
		{
			int id = r.Int();
			Vector3 velocity = r.Vec3();
			if (_host)
			{
				_s.RelayWorld(raw, fromPeer, reliable: true);
			}
			StreetBreakables.ApplyRemote(id, velocity);
			break;
		}
		case Msg.VehicleDamage:
		{
			ushort netIndex2 = r.UShort();
			float health = r.Float();
			if (_host)
			{
				_s.RelayWorld(raw, fromPeer, reliable: true);
			}
			CityVehicle cityVehicle2 = CityVehicles.Find(netIndex2);
			if (cityVehicle2 != null && cityVehicle2.State != CityVehicle.Mode.Local)
			{
				CarDamage.Of(cityVehicle2).ShowRemote(health);
			}
			break;
		}
		case Msg.DriverKilled:
		{
			ushort netIndex = r.UShort();
			if (_host)
			{
				_s.RelayWorld(raw, fromPeer, reliable: true);
			}
			CityVehicle cityVehicle = CityVehicles.Find(netIndex);
			if (cityVehicle != null)
			{
				TrafficDrivers.ApplyRemoteKill(cityVehicle);
			}
			break;
		}
		case Msg.Revive:
		case Msg.MissionOpen:
		case Msg.MissionStatus:
		case Msg.MissionClose:
		case Msg.MissionUse:
		case Msg.KeepAlive:
		case Msg.BodyState:
		case Msg.BodyGrab:
		case (Msg)43:
		case (Msg)44:
			break;
		}
	}

	private void OnLocalPropBroken(int id, Vector3 vel)
	{
		if (_active)
		{
			_w.Reset(Msg.PropBroken).Int(id).Vec3(vel);
			_s.SendWorld(_w, reliable: true);
		}
	}

	private void OnLocalDriverKilled(CityVehicle v)
	{
		if (_active && !(v == null) && v.NetIndex >= 0 && v.NetIndex <= 65535)
		{
			_w.Reset(Msg.DriverKilled).UShort((ushort)v.NetIndex);
			_s.SendWorld(_w, reliable: true);
		}
	}

	private void OnLocalCarDamage(CityVehicle v, float hp)
	{
		if (_active && !(v == null) && v.NetIndex >= 0 && v.NetIndex <= 65535)
		{
			_w.Reset(Msg.VehicleDamage).UShort((ushort)v.NetIndex).Float(hp);
			_s.SendWorld(_w, reliable: true);
		}
	}

	public void SendSnapshot(ulong peer)
	{
		if (!_active || !_host)
		{
			return;
		}
		foreach (CityVehicle item in CityVehicle.All)
		{
			OwnedVehicle ownedVehicle = ((item != null) ? item.GetComponent<OwnedVehicle>() : null);
			if (!(ownedVehicle == null))
			{
				WriteOwnedSpawn(ownedVehicle.mirror ? ownedVehicle.owner : CoopSession.LocalId, item, ownedVehicle.modelId, ownedVehicle.paintId, ownedVehicle.plate, ownedVehicle.mirror ? ownedVehicle.ownerName : LocalName(), ownedVehicle.style);
				_s.SendWorldTo(peer, _w, reliable: true);
			}
		}
		_w.Reset(Msg.WorldSnapshot).Double(CityNet.Clock);
		_w.Byte((byte)Mathf.Min(CityElevator.All.Count, 255));
		for (int i = 0; i < CityElevator.All.Count && i < 255; i++)
		{
			WriteElevator(_w, CityElevator.All[i]);
		}
		List<(int, VehicleRec, CityVehicle)> list = new List<(int, VehicleRec, CityVehicle)>();
		foreach (KeyValuePair<int, VehicleRec> vehicle in _vehicles)
		{
			CityVehicle cityVehicle = CityVehicles.Find(vehicle.Key);
			if (cityVehicle != null && cityVehicle.State != CityVehicle.Mode.Traffic)
			{
				list.Add((vehicle.Key, vehicle.Value, cityVehicle));
			}
		}
		_w.UShort((ushort)list.Count);
		foreach (var (num, vehicleRec, cityVehicle2) in list)
		{
			_w.UShort((ushort)num).Byte(vehicleRec.owner).Bool(vehicleRec.driven);
			_w.Vec3(cityVehicle2.transform.position).Quat(cityVehicle2.transform.rotation).Vec3(cityVehicle2.Velocity);
			WriteSeats(_w, vehicleRec.Seats(cityVehicle2));
		}
		List<KeyValuePair<int, ItemPickup>> list2 = new List<KeyValuePair<int, ItemPickup>>();
		foreach (KeyValuePair<int, ItemPickup> pickup in _pickups)
		{
			if (pickup.Value != null && pickup.Value.Stack != null)
			{
				list2.Add(pickup);
			}
		}
		_w.UShort((ushort)list2.Count);
		foreach (KeyValuePair<int, ItemPickup> item2 in list2)
		{
			_w.Int(item2.Key).Vec3(item2.Value.transform.position);
			WriteStack(_w, item2.Value.Stack);
		}
		_s.SendWorldTo(peer, _w, reliable: true);
	}

	private void ReadSnapshot(NetReader r)
	{
		CityNet.Clock = r.Double();
		int num = r.Byte();
		for (int i = 0; i < num; i++)
		{
			ReadElevatorBody(r, i);
		}
		int num2 = r.UShort();
		for (int j = 0; j < num2; j++)
		{
			ushort netIndex = r.UShort();
			byte owner = r.Byte();
			bool driven = r.Bool();
			Vector3 pos = r.Vec3();
			Quaternion rot = r.Quat();
			Vector3 vel = r.Vec3();
			byte[] ids = ReadSeats(r);
			CityVehicle cityVehicle = CityVehicles.Find(netIndex);
			if (!(cityVehicle == null))
			{
				CityVehicles.SetOwner(cityVehicle, owner, driven, CoopSession.LocalId, pos, rot, vel);
				CityVehicles.SetPassengers(cityVehicle, ids);
			}
		}
		int num3 = r.UShort();
		for (int k = 0; k < num3; k++)
		{
			int num4 = r.Int();
			Vector3 position = r.Vec3();
			ItemStack itemStack = ReadStack(r);
			if (itemStack != null && !_pickups.ContainsKey(num4))
			{
				_pickups[num4] = ItemPickup.SpawnNetworked(itemStack, position, Vector3.zero, num4);
			}
		}
	}

	private void OnLocalElevatorPress(int index, int kind, int stop)
	{
		if (_active && !_host && index >= 0)
		{
			_w.Reset(Msg.ElevatorPress).Byte((byte)index).Byte((byte)kind)
				.Byte((byte)Mathf.Clamp(stop, 0, 255));
			_s.SendWorld(_w, reliable: true);
		}
	}

	private void OnElevatorDirty(CityElevator e)
	{
		if (_active && _host && CoopSession.IsMultiplayer && e != null)
		{
			SendElevator(e, reliable: true);
		}
	}

	private void SendElevator(CityElevator e, bool reliable)
	{
		int netIndex = e.NetIndex;
		if (netIndex >= 0 && netIndex <= 255)
		{
			_w.Reset(Msg.ElevatorState).Byte((byte)netIndex);
			WriteElevatorState(_w, e.CaptureNetState());
			_s.SendWorld(_w, reliable);
		}
	}

	private static void WriteElevator(NetWriter w, CityElevator e)
	{
		WriteElevatorState(w, (e != null) ? e.CaptureNetState() : default(CityElevator.NetState));
	}

	private static void WriteElevatorState(NetWriter w, CityElevator.NetState s)
	{
		w.Byte(s.state).Byte(s.stop).Byte((byte)s.direction)
			.Float(s.carY)
			.Float(s.velocity)
			.Float(s.doorT)
			.ULong(s.carCalls)
			.ULong(s.hallUp)
			.ULong(s.hallDown);
	}

	private void ReadElevator(NetReader r)
	{
		ReadElevatorBody(r, r.Byte());
	}

	private static void ReadElevatorBody(NetReader r, int idx)
	{
		CityElevator.NetState s = new CityElevator.NetState
		{
			state = r.Byte(),
			stop = r.Byte(),
			direction = (sbyte)r.Byte(),
			carY = r.Float(),
			velocity = r.Float(),
			doorT = r.Float(),
			carCalls = r.ULong(),
			hallUp = r.ULong(),
			hallDown = r.ULong()
		};
		if (idx < CityElevator.All.Count && CityElevator.All[idx] != null)
		{
			CityElevator.All[idx].ApplyNetState(s, 0.05f);
		}
	}

	private void SendTraffic()
	{
		CityTrafficSystem instance = CityTrafficSystem.Instance;
		if (instance == null || instance.cars.Count == 0)
		{
			return;
		}
		_guestPositions.Clear();
		foreach (CoopPlayer player in CoopSession.Players)
		{
			if (!player.isLocal && player.hasState)
			{
				_guestPositions.Add(player.position);
			}
		}
		if (_guestPositions.Count == 0)
		{
			return;
		}
		_w.Reset(Msg.Traffic);
		int length = _w.Length;
		_w.UShort(0);
		int num = 0;
		int num2 = 0;
		int count = instance.cars.Count;
		float num3 = 102400f;
		while (num < 56 && num2 < count)
		{
			int trafficCursor = _trafficCursor;
			_trafficCursor = (_trafficCursor + 1) % count;
			num2++;
			CityTrafficSystem.GroundCar groundCar = instance.cars[trafficCursor];
			if (!groundCar.inTraffic)
			{
				continue;
			}
			bool flag = false;
			foreach (Vector3 guestPosition in _guestPositions)
			{
				if ((guestPosition - groundCar.pos).sqrMagnitude < num3)
				{
					flag = true;
					break;
				}
			}
			if (flag && instance.ReadNet(trafficCursor, out var n))
			{
				_w.UShort((ushort)trafficCursor).UShort(n.lane).Float(n.s)
					.UShort((ushort)Mathf.Clamp(Mathf.RoundToInt(n.v * 100f), 0, 65535))
					.Byte(n.flags);
				if (n.flags != 0)
				{
					_w.UShort(n.aux).Byte(n.auxT);
				}
				num++;
			}
		}
		if (num != 0)
		{
			byte[] buffer = _w.Buffer;
			buffer[length] = (byte)num;
			buffer[length + 1] = (byte)(num >> 8);
			_s.SendWorld(_w, reliable: false);
		}
	}

	private void ReadTraffic(NetReader r)
	{
		CityTrafficSystem instance = CityTrafficSystem.Instance;
		int num = r.UShort();
		for (int i = 0; i < num; i++)
		{
			int index = r.UShort();
			CityTrafficSystem.NetCar n = new CityTrafficSystem.NetCar
			{
				lane = r.UShort(),
				s = r.Float()
			};
			n.v = (float)(int)r.UShort() / 100f;
			n.flags = r.Byte();
			if (n.flags != 0)
			{
				n.aux = r.UShort();
				n.auxT = r.Byte();
			}
			instance?.ApplyNet(index, n, 0.06f);
		}
	}

	private bool OnDriveRequest(CityVehicle v)
	{
		if (!_active || v == null || v.NetIndex < 0)
		{
			return false;
		}
		if (_host)
		{
			if (_vehicles.TryGetValue(v.NetIndex, out var value) && value.driven && value.owner != CoopSession.LocalId)
			{
				return true;
			}
			VehicleRec vehicleRec = Rec(v.NetIndex, CoopSession.LocalId, driven: true);
			vehicleRec.Remove(CoopSession.LocalId);
			v.SetPassengersQuiet(vehicleRec.Seats(v));
			BroadcastOwner(v.NetIndex, CoopSession.LocalId, driven: true, v);
			return false;
		}
		_w.Reset(Msg.VehicleRequest).Byte(1).UShort((ushort)v.NetIndex);
		_s.SendWorld(_w, reliable: true);
		return true;
	}

	private void OnDriveExited(CityVehicle v)
	{
		if (_active && !(v == null) && v.NetIndex >= 0)
		{
			if (_host)
			{
				Rec(v.NetIndex, CoopSession.LocalId, driven: false);
				BroadcastOwner(v.NetIndex, CoopSession.LocalId, driven: false, v);
			}
			else
			{
				_w.Reset(Msg.VehicleRequest).Byte(2).UShort((ushort)v.NetIndex);
				_s.SendWorld(_w, reliable: true);
			}
		}
	}

	private void OnKnockedLoose(CityVehicle v)
	{
		if (_active && !(v == null) && v.NetIndex >= 0)
		{
			v.OwnerId = CoopSession.LocalId;
			if (_host)
			{
				Rec(v.NetIndex, CoopSession.LocalId, driven: false);
				BroadcastOwner(v.NetIndex, CoopSession.LocalId, driven: false, v);
			}
			else
			{
				_w.Reset(Msg.VehicleRequest).Byte(3).UShort((ushort)v.NetIndex)
					.Vec3(v.transform.position)
					.Quat(v.transform.rotation)
					.Vec3((v.Body != null) ? v.Body.linearVelocity : v.Velocity);
				_s.SendWorld(_w, reliable: true);
			}
		}
	}

	private void OnRecycled(CityVehicle v, int lane, float s)
	{
		if (_active && _host && !(v == null))
		{
			_vehicles.Remove(v.NetIndex);
			_w.Reset(Msg.VehicleReturn).UShort((ushort)v.NetIndex).UShort((ushort)lane)
				.Float(s);
			_s.SendWorld(_w, reliable: true);
		}
	}

	private bool OnRideRequest(CityVehicle v)
	{
		if (!_active || v == null || v.NetIndex < 0)
		{
			return false;
		}
		if (_host)
		{
			HostRide(v.NetIndex, CoopSession.LocalId, v);
			return false;
		}
		_w.Reset(Msg.VehicleRequest).Byte(4).UShort((ushort)v.NetIndex);
		_s.SendWorld(_w, reliable: true);
		return true;
	}

	private void OnRideExited(CityVehicle v)
	{
		if (!_active || v == null || v.NetIndex < 0)
		{
			return;
		}
		if (_host)
		{
			if (_vehicles.TryGetValue(v.NetIndex, out var value) && value.Remove(CoopSession.LocalId))
			{
				v.SetPassengersQuiet(value.Seats(v));
				BroadcastOwner(v.NetIndex, value.owner, value.driven, v);
			}
		}
		else
		{
			v.SetPassengersQuiet(Without(v.PassengerIds(), CoopSession.LocalId));
			_w.Reset(Msg.VehicleRequest).Byte(5).UShort((ushort)v.NetIndex);
			_s.SendWorld(_w, reliable: true);
		}
	}

	private static byte[] Without(byte[] seats, byte id)
	{
		for (int i = 0; i < seats.Length; i++)
		{
			if (seats[i] == id)
			{
				seats[i] = byte.MaxValue;
			}
		}
		return seats;
	}

	private void HostRide(int idx, byte id, CityVehicle v)
	{
		if (!_vehicles.TryGetValue(idx, out var value) || !value.driven || value.owner == id)
		{
			if (value != null)
			{
				BroadcastOwner(idx, value.owner, value.driven, v);
			}
			else if (id == CoopSession.LocalId)
			{
				v.RequestPending = false;
			}
			return;
		}
		byte[] array = value.Seats(v);
		int num = -1;
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i] == id)
			{
				num = i;
			}
		}
		if (num < 0)
		{
			for (int j = 0; j < array.Length; j++)
			{
				if (array[j] == byte.MaxValue)
				{
					array[j] = id;
					num = j;
					break;
				}
			}
		}
		if (num >= 0)
		{
			foreach (KeyValuePair<int, VehicleRec> vehicle in _vehicles)
			{
				if (vehicle.Key != idx && vehicle.Value.Remove(id))
				{
					CityVehicle cityVehicle = CityVehicles.Find(vehicle.Key);
					if (cityVehicle != null)
					{
						cityVehicle.SetPassengersQuiet(vehicle.Value.Seats(cityVehicle));
						BroadcastOwner(vehicle.Key, vehicle.Value.owner, vehicle.Value.driven, cityVehicle);
					}
				}
			}
		}
		BroadcastOwner(idx, value.owner, value.driven, v);
		CityVehicles.SetPassengers(v, array);
		if (num < 0 && id == CoopSession.LocalId)
		{
			HUDMessages.Show("No free seats.", HUDTheme.Warn);
		}
	}

	private static void WriteSeats(NetWriter w, byte[] seats)
	{
		w.Byte((byte)seats.Length);
		foreach (byte v in seats)
		{
			w.Byte(v);
		}
	}

	private static byte[] ReadSeats(NetReader r)
	{
		int num = r.Byte();
		byte[] array = new byte[num];
		for (int i = 0; i < num; i++)
		{
			array[i] = r.Byte();
		}
		return array;
	}

	private void HostVehicleRequest(NetReader r, byte from)
	{
		VehicleAsk vehicleAsk = (VehicleAsk)r.Byte();
		int num = r.UShort();
		CityVehicle cityVehicle = CityVehicles.Find(num);
		if (cityVehicle == null)
		{
			return;
		}
		_vehicles.TryGetValue(num, out var value);
		switch (vehicleAsk)
		{
		case VehicleAsk.Enter:
			if (value != null && value.driven && value.owner != from)
			{
				BroadcastOwner(num, value.owner, driven: true, cityVehicle);
				break;
			}
			value = Rec(num, from, driven: true);
			value.Remove(from);
			cityVehicle.SetPassengersQuiet(value.Seats(cityVehicle));
			BroadcastOwner(num, from, driven: true, cityVehicle);
			CityVehicles.SetOwner(cityVehicle, from, driven: true, CoopSession.LocalId, cityVehicle.transform.position, cityVehicle.transform.rotation, cityVehicle.Velocity);
			CityVehicles.SetPassengers(cityVehicle, value.Seats(cityVehicle));
			break;
		case VehicleAsk.Ride:
			HostRide(num, from, cityVehicle);
			break;
		case VehicleAsk.Leave:
			if (value != null && value.Remove(from))
			{
				BroadcastOwner(num, value.owner, value.driven, cityVehicle);
				CityVehicles.SetPassengers(cityVehicle, value.Seats(cityVehicle));
			}
			break;
		case VehicleAsk.Exit:
			if (value != null && value.owner == from)
			{
				value.driven = false;
				BroadcastOwner(num, from, driven: false, cityVehicle);
				cityVehicle.Driven = false;
			}
			break;
		case VehicleAsk.Knock:
		{
			Vector3 pos = r.Vec3();
			Quaternion rot = r.Quat();
			Vector3 vel = r.Vec3();
			if (value != null || cityVehicle.State != CityVehicle.Mode.Traffic)
			{
				byte owner = value?.owner ?? CoopSession.LocalId;
				BroadcastOwner(num, owner, value?.driven ?? false, cityVehicle);
				break;
			}
			VehicleRec vehicleRec = Rec(num, from, driven: false);
			CityVehicles.SetOwner(cityVehicle, from, driven: false, CoopSession.LocalId, pos, rot, vel);
			WriteOwner(num, from, driven: false, pos, rot, vel, vehicleRec.Seats(cityVehicle));
			_s.SendWorld(_w, reliable: true);
			break;
		}
		}
	}

	private void BroadcastOwner(int idx, byte owner, bool driven, CityVehicle v)
	{
		Vector3 vel = ((v.State == CityVehicle.Mode.Local && v.Body != null && !v.Body.isKinematic) ? v.Body.linearVelocity : v.Velocity);
		VehicleRec value;
		byte[] seats = (_vehicles.TryGetValue(idx, out value) ? value.Seats(v) : new byte[Mathf.Max(0, v.SeatCount - 1)].Fill255());
		WriteOwner(idx, owner, driven, v.transform.position, v.transform.rotation, vel, seats);
		_s.SendWorld(_w, reliable: true);
	}

	private void WriteOwner(int idx, byte owner, bool driven, Vector3 pos, Quaternion rot, Vector3 vel, byte[] seats)
	{
		_w.Reset(Msg.VehicleOwner).UShort((ushort)idx).Byte(owner)
			.Bool(driven)
			.Vec3(pos)
			.Quat(rot)
			.Vec3(vel);
		WriteSeats(_w, seats);
	}

	private void ReadVehicleOwner(NetReader r)
	{
		ushort netIndex = r.UShort();
		byte b = r.Byte();
		bool flag = r.Bool();
		Vector3 pos = r.Vec3();
		Quaternion rot = r.Quat();
		Vector3 vel = r.Vec3();
		byte[] array = ReadSeats(r);
		CityVehicle cityVehicle = CityVehicles.Find(netIndex);
		if (!(cityVehicle == null))
		{
			bool requestPending = cityVehicle.RequestPending;
			bool flag2 = CityPlayerDriver.Local != null && CityPlayerDriver.Local.Vehicle == cityVehicle && CityPlayerDriver.Local.IsPassenger;
			CityVehicles.SetOwner(cityVehicle, b, flag, CoopSession.LocalId, pos, rot, vel);
			CityVehicles.SetPassengers(cityVehicle, array);
			bool flag3 = Array.IndexOf(array, CoopSession.LocalId) >= 0;
			if (requestPending && b != CoopSession.LocalId && !flag3 && !flag2)
			{
				HUDMessages.Show(flag ? "No free seats." : "Someone else got that car.", HUDTheme.Warn);
			}
		}
	}

	private void SendVehicleStates()
	{
		float unscaledTime = Time.unscaledTime;
		foreach (CityVehicle item in CityVehicle.All)
		{
			if (!(item == null) && item.State == CityVehicle.Mode.Local && item.NetIndex >= 0)
			{
				float num = ((item.Driven || item.Speed > 0.15f) ? (1f / 15f) : 1f);
				if (!_sentAt.TryGetValue(item, out var value) || !(unscaledTime - value < num))
				{
					_sentAt[item] = unscaledTime;
					byte v = (byte)((item.Braking ? 1u : 0u) | (uint)(item.LightsOn ? 2 : 0) | (uint)(item.Driven ? 4 : 0));
					_w.Reset(Msg.VehicleState).Byte(CoopSession.LocalId).UShort((ushort)item.NetIndex)
						.Vec3(item.transform.position)
						.Quat(item.transform.rotation)
						.Vec3(item.Velocity)
						.Float(item.Steer)
						.Byte(v);
					_s.SendWorld(_w, reliable: false);
				}
			}
		}
	}

	private void ReadVehicleState(NetReader r, byte[] raw, ulong fromPeer, byte fromId)
	{
		byte b = r.Byte();
		if (_host)
		{
			b = fromId;
			raw[1] = fromId;
			_s.RelayWorld(raw, fromPeer, reliable: false);
		}
		ushort netIndex = r.UShort();
		Vector3 pos = r.Vec3();
		Quaternion rot = r.Quat();
		Vector3 vel = r.Vec3();
		float steer = r.Float();
		byte b2 = r.Byte();
		CityVehicle cityVehicle = CityVehicles.Find(netIndex);
		if (!(cityVehicle == null) && cityVehicle.State == CityVehicle.Mode.Remote && cityVehicle.OwnerId == b)
		{
			cityVehicle.PushRemoteState(pos, rot, vel, steer, (b2 & 1) != 0, (b2 & 2) != 0, snap: false);
		}
	}

	public void OnPlayerLeft(byte id)
	{
		if (!_active || !_host)
		{
			return;
		}
		List<int> list = new List<int>();
		foreach (CityVehicle item in CityVehicle.All)
		{
			OwnedVehicle ownedVehicle = ((item != null) ? item.GetComponent<OwnedVehicle>() : null);
			if (ownedVehicle != null && ownedVehicle.mirror && ownedVehicle.owner == id)
			{
				list.Add(item.NetIndex);
			}
		}
		foreach (int item2 in list)
		{
			_vehicles.Remove(item2);
			OwnedCars.RemoveMirror(item2);
			_w.Reset(Msg.OwnedCarRemove).Byte(id).UShort((ushort)item2);
			_s.SendWorld(_w, reliable: true);
		}
		List<int> list2 = new List<int>();
		foreach (KeyValuePair<int, VehicleRec> vehicle in _vehicles)
		{
			if (vehicle.Value.owner == id || vehicle.Value.Remove(id))
			{
				list2.Add(vehicle.Key);
			}
		}
		foreach (int item3 in list2)
		{
			CityVehicle cityVehicle = CityVehicles.Find(item3);
			VehicleRec vehicleRec = _vehicles[item3];
			vehicleRec.Remove(id);
			if (vehicleRec.owner == id)
			{
				vehicleRec.owner = CoopSession.LocalId;
				vehicleRec.driven = false;
			}
			if (!(cityVehicle == null))
			{
				if (cityVehicle.State != CityVehicle.Mode.Local || cityVehicle.OwnerId != vehicleRec.owner)
				{
					CityVehicles.SetOwner(cityVehicle, vehicleRec.owner, vehicleRec.driven, CoopSession.LocalId, cityVehicle.transform.position, cityVehicle.transform.rotation, cityVehicle.Velocity);
				}
				CityVehicles.SetPassengers(cityVehicle, vehicleRec.Seats(cityVehicle));
				BroadcastOwner(item3, vehicleRec.owner, vehicleRec.driven, cityVehicle);
			}
		}
	}

	private static string LocalName()
	{
		return CoopProfile.Local().DisplayName;
	}

	private void WriteOwnedSpawn(byte owner, CityVehicle v, string model, string paint, string plate, string ownerName, string style)
	{
		_w.Reset(Msg.OwnedCarSpawn).Byte(owner).UShort((ushort)v.NetIndex)
			.String(model ?? "")
			.String(paint ?? "")
			.String(plate ?? "")
			.String(ownerName ?? "")
			.Vec3(v.transform.position)
			.Quat(v.transform.rotation)
			.String(style ?? "");
	}

	private void OnOwnedRestyled(CityVehicle v, OwnedCarData c)
	{
		if (_active && !(v == null) && c != null && CoopSession.IsMultiplayer)
		{
			WriteOwnedSpawn(CoopSession.LocalId, v, c.model, c.paint, c.plate, LocalName(), CarMods.StyleOf(c));
			_s.SendWorld(_w, reliable: true);
		}
	}

	private void OnOwnedSpawned(CityVehicle v, OwnedCarData c)
	{
		if (_active && !(v == null) && c != null)
		{
			if (_host)
			{
				Rec(v.NetIndex, CoopSession.LocalId, driven: false);
			}
			if (CoopSession.IsMultiplayer && (_host || (!_needReset && WorldReady)))
			{
				WriteOwnedSpawn(CoopSession.LocalId, v, c.model, c.paint, c.plate, LocalName(), CarMods.StyleOf(c));
				_s.SendWorld(_w, reliable: true);
			}
		}
	}

	private void OnOwnedRemoved(CityVehicle v, OwnedCarData c)
	{
		if (_active && !(v == null))
		{
			if (_host)
			{
				_vehicles.Remove(v.NetIndex);
			}
			if (CoopSession.IsMultiplayer)
			{
				_w.Reset(Msg.OwnedCarRemove).Byte(CoopSession.LocalId).UShort((ushort)v.NetIndex);
				_s.SendWorld(_w, reliable: true);
			}
		}
	}

	private void AnnounceOwnCars()
	{
		foreach (var (cityVehicle, ownedCarData) in OwnedCars.SpawnedCars())
		{
			if (!(cityVehicle == null) && ownedCarData != null)
			{
				WriteOwnedSpawn(CoopSession.LocalId, cityVehicle, ownedCarData.model, ownedCarData.paint, ownedCarData.plate, LocalName(), CarMods.StyleOf(ownedCarData));
				_s.SendWorld(_w, reliable: true);
			}
		}
	}

	private void ReadOwnedSpawn(NetReader r, byte[] raw, ulong fromPeer, byte fromId)
	{
		byte b = r.Byte();
		if (_host)
		{
			b = fromId;
			raw[1] = fromId;
		}
		int num = r.UShort();
		string modelId = r.String();
		string paintId = r.String();
		string plate = r.String();
		string ownerName = r.String();
		Vector3 position = r.Vec3();
		Quaternion rotation = r.Quat();
		string style = r.String();
		if (_host)
		{
			_s.RelayWorld(raw, fromPeer, reliable: true);
		}
		if (b != CoopSession.LocalId)
		{
			CityVehicle cityVehicle = OwnedCars.SpawnMirror(b, num, modelId, paintId, plate, ownerName, position, rotation, style);
			if (_host && cityVehicle != null && !_vehicles.ContainsKey(num))
			{
				Rec(num, b, driven: false);
			}
		}
	}

	private void OnLocalDrop(ItemPickup p)
	{
		if (_active && !(p == null) && p.Stack != null && CoopSession.IsMultiplayer)
		{
			int num = (CoopSession.LocalId << 24) | (++_pickupCounter & 0xFFFFFF);
			if (num == 0)
			{
				num = ++_pickupCounter;
			}
			p.NetId = num;
			_pickups[num] = p;
			Rigidbody component = p.GetComponent<Rigidbody>();
			_w.Reset(Msg.PickupSpawn).Int(num).Vec3(p.transform.position)
				.Vec3((component != null) ? component.linearVelocity : Vector3.zero);
			WriteStack(_w, p.Stack);
			_s.SendWorld(_w, reliable: true);
		}
	}

	private void ReadPickupSpawn(NetReader r, byte[] raw, ulong fromPeer)
	{
		int num = r.Int();
		Vector3 position = r.Vec3();
		Vector3 velocity = r.Vec3();
		ItemStack itemStack = ReadStack(r);
		if (_host)
		{
			_s.RelayWorld(raw, fromPeer, reliable: true);
		}
		if (itemStack != null && !_pickups.ContainsKey(num))
		{
			_pickups[num] = ItemPickup.SpawnNetworked(itemStack, position, velocity, num);
		}
	}

	private bool OnTake(ItemPickup p)
	{
		if (!_active || p == null || p.NetId == 0 || !CoopSession.IsMultiplayer)
		{
			return false;
		}
		if (_host)
		{
			HostPickupTake(p.NetId, CoopSession.LocalId);
			return true;
		}
		_w.Reset(Msg.PickupTake).Int(p.NetId);
		_s.SendWorld(_w, reliable: true);
		return true;
	}

	private void HostPickupTake(int id, byte taker)
	{
		if (!_pickups.TryGetValue(id, out var value) || value == null)
		{
			_pickups.Remove(id);
			return;
		}
		_w.Reset(Msg.PickupTaken).Int(id).Byte(taker);
		_s.SendWorld(_w, reliable: true);
		ApplyPickupTaken(id, taker);
	}

	private void ApplyPickupTaken(int id, byte taker)
	{
		if (!_pickups.TryGetValue(id, out var value))
		{
			return;
		}
		_pickups.Remove(id);
		if (!(value == null))
		{
			if (taker != CoopSession.LocalId)
			{
				UnityEngine.Object.Destroy(value.gameObject);
			}
			else if (value.GiveTo(PlayerInventory.Local) > 0 && value.Stack != null)
			{
				ItemStack stack = value.Stack;
				Vector3 position = value.transform.position;
				UnityEngine.Object.Destroy(value.gameObject);
				ItemPickup.Spawn(stack, position, Vector3.zero);
			}
		}
	}

	private static void WriteStack(NetWriter w, ItemStack s)
	{
		w.String(SaveSystem.KeyOf(s.Item)).Int(s.Count).Int(s.Magazine);
		ItemContainer contents = s.Contents;
		if (contents == null)
		{
			w.UShort(0);
			return;
		}
		List<ItemStack> list = new List<ItemStack>();
		for (int i = 0; i < contents.Size; i++)
		{
			if (contents[i] != null)
			{
				list.Add(contents[i]);
			}
		}
		w.UShort((ushort)list.Count);
		foreach (ItemStack item in list)
		{
			w.String(SaveSystem.KeyOf(item.Item)).Int(item.Count).Int(item.Magazine);
		}
	}

	private static ItemStack ReadStack(NetReader r)
	{
		ItemDefinition itemDefinition = SaveSystem.FindItem(r.String());
		int count = r.Int();
		int magazine = r.Int();
		int num = r.UShort();
		ItemStack itemStack = ((itemDefinition != null) ? new ItemStack(itemDefinition, count)
		{
			Magazine = magazine
		} : null);
		for (int i = 0; i < num; i++)
		{
			ItemDefinition itemDefinition2 = SaveSystem.FindItem(r.String());
			int count2 = r.Int();
			int magazine2 = r.Int();
			if (itemDefinition2 != null && itemStack?.Contents != null)
			{
				itemStack.Contents.TryAdd(new ItemStack(itemDefinition2, count2)
				{
					Magazine = magazine2
				});
			}
		}
		return itemStack;
	}
}
