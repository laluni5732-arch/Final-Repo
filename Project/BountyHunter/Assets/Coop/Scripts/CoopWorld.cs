using System.Collections.Generic;
using CyberpunkCity;
using GameHUD;
using GameMenu;
using UnityEngine;

namespace Coop
{
    static class SeatArrays
    {
        public static byte[] Fill255(this byte[] a)
        {
            for (int i = 0; i < a.Length; i++) a[i] = 255;
            return a;
        }
    }

    /// <summary>
    /// The shared world in a co-op session. The host's game is the authority for everything in the world, so
    /// everyone sees and uses the same things:
    /// - elevators: a guest's button press goes to the host and everyone rides the host's car (doors, lit buttons,
    ///   floor display included);
    /// - traffic lights run on one shared clock, and the road traffic is the host's (guests run the same simulation
    ///   and are corrected continuously);
    /// - cars: the host decides who gets the wheel and who sits in which passenger seat; whoever drives (or knocked
    ///   a car loose) simulates it and the others see it move, with everyone inside it; cars left alone go back
    ///   into the traffic when nobody is around;
    /// - items dropped into the world are visible to everyone and only one player can pick each one up.
    /// </summary>
    sealed class CoopWorld
    {
        enum VehicleAsk : byte { Enter = 1, Exit = 2, Knock = 3, Ride = 4, Leave = 5 }

        sealed class VehicleRec
        {
            public byte owner;
            public bool driven;
            public byte[] passengers;

            public byte[] Seats(CityVehicle v)
            {
                int n = v != null ? Mathf.Max(0, v.SeatCount - 1) : 0;
                if (passengers == null || passengers.Length != n)
                {
                    var p = new byte[n];
                    for (int i = 0; i < n; i++) p[i] = passengers != null && i < passengers.Length ? passengers[i] : (byte)255;
                    passengers = p;
                }
                return passengers;
            }

            public bool Remove(byte id)
            {
                bool any = false;
                if (passengers != null) for (int i = 0; i < passengers.Length; i++) if (passengers[i] == id) { passengers[i] = 255; any = true; }
                return any;
            }
        }

        VehicleRec Rec(int idx, byte owner, bool driven)
        {
            if (!_vehicles.TryGetValue(idx, out var rec)) _vehicles[idx] = rec = new VehicleRec();
            rec.owner = owner;
            rec.driven = driven;
            return rec;
        }

        readonly CoopSession _s;
        readonly NetWriter _w = new NetWriter();
        readonly Dictionary<int, VehicleRec> _vehicles = new Dictionary<int, VehicleRec>();      // host: cars out of the traffic
        readonly Dictionary<int, ItemPickup> _pickups = new Dictionary<int, ItemPickup>();
        readonly Dictionary<CityVehicle, float> _sentAt = new Dictionary<CityVehicle, float>();
        readonly List<(Msg type, byte[] data)> _pending = new List<(Msg, byte[])>();           // guest: world messages before the city exists
        readonly List<Vector3> _guestPositions = new List<Vector3>();
        bool _active, _host, _needReset;
        int _pickupCounter, _trafficCursor;
        float _clockTimer, _elevTimer, _trafficTimer;

        const float TrafficRange = 320f;
        const int TrafficPerPacket = 56;

        public CoopWorld(CoopSession s) { _s = s; }

        static bool WorldReady => CityTrafficSystem.Instance != null && CityPlayerSpawner.Player != null;

        // ================================================================== session start / end

        public void Begin(bool host)
        {
            End();
            _active = true;
            _host = host;
            CityNet.Role = host ? CityNet.NetRole.Host : CityNet.NetRole.Client;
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
            Vehicles.OwnedCars.Spawned += OnOwnedSpawned;
            Vehicles.OwnedCars.Removed += OnOwnedRemoved;
            Vehicles.OwnedCars.Restyled += OnOwnedRestyled;
            Vehicles.OwnedCars.Reindex();   // our cars' network numbers include our player id
            // Breakable street props + car health (workstream B): share knocked-over props and car health.
            StreetBreakables.NetBroken = OnLocalPropBroken;
            CarDamage.NetChanged = OnLocalCarDamage;
            // Traffic drivers shot at the wheel (protocol 12): everyone sees that car's driver dead.
            Districts.TrafficDrivers.NetKilled = OnLocalDriverKilled;
            // A guest is now in the host's world: its own stolen cars go back to the traffic (the host's count).
            _needReset = !host;
        }

        public void End()
        {
            if (!_active) return;
            bool wasClient = !_host;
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
            if (ItemPickup.NetworkTake == OnTake) ItemPickup.NetworkTake = null;
            Vehicles.OwnedCars.Spawned -= OnOwnedSpawned;
            Vehicles.OwnedCars.Removed -= OnOwnedRemoved;
            Vehicles.OwnedCars.Restyled -= OnOwnedRestyled;
            if (StreetBreakables.NetBroken == OnLocalPropBroken) StreetBreakables.NetBroken = null;   // workstream B
            if (CarDamage.NetChanged == OnLocalCarDamage) CarDamage.NetChanged = null;
            if (Districts.TrafficDrivers.NetKilled == OnLocalDriverKilled) Districts.TrafficDrivers.NetKilled = null;
            if (wasClient) foreach (var e in CityElevator.All) if (e != null) e.TakeOverAuthority();
            // Friends' own cars leave with them; our own are renumbered for playing alone.
            Vehicles.OwnedCars.RemoveMirrors();
            Vehicles.OwnedCars.Reindex();
            // Back on our own: every car the others were driving stays where it is, under our physics now.
            CityVehicles.AdoptRemotes();
            foreach (var v in CityVehicle.All) if (v != null) v.RequestPending = false;
            _vehicles.Clear();
            _pickups.Clear();
            _pending.Clear();
            _sentAt.Clear();
        }

        // ================================================================== per frame

        public void Tick()
        {
            if (!_active) return;
            if (!_host)
            {
                if (!WorldReady) return;
                if (_needReset) { _needReset = false; CityVehicles.ResetAll(); AnnounceOwnCars(); }
                if (_pending.Count > 0)
                {
                    var list = new List<(Msg, byte[])>(_pending);
                    _pending.Clear();
                    foreach (var (type, data) in list)
                    {
                        try { HandleWorld(type, new NetReader(data, 1, data.Length - 1), data, 0, 255); }
                        catch (System.Exception e) { Debug.LogWarning("[Coop] Bad world message: " + e.Message); }
                    }
                }
            }
            if (!CoopSession.IsMultiplayer || !WorldReady) return;
            float dt = Time.unscaledDeltaTime;

            if (_host)
            {
                if ((_clockTimer -= dt) <= 0f)
                {
                    _clockTimer = 0.5f;
                    _w.Reset(Msg.WorldClock).Double(CityNet.Clock);
                    _s.SendWorld(_w, false);
                }
                if ((_elevTimer -= dt) <= 0f)
                {
                    _elevTimer = 0.1f;
                    foreach (var e in CityElevator.All) if (e != null) SendElevator(e, false);
                }
                if ((_trafficTimer -= dt) <= 0f)
                {
                    _trafficTimer = 0.05f;
                    SendTraffic();
                }
            }
            SendVehicleStates();
        }

        // ================================================================== message routing

        static bool IsWorldMessage(Msg type) => type >= Msg.WorldClock && type <= Msg.OwnedCarRemove
            || type == Msg.PropBroken || type == Msg.VehicleDamage    // workstream B: street props + car health
            || type == Msg.DriverKilled;                              // traffic drivers shot at the wheel

        /// <summary>Host: a world message from guest <paramref name="from"/>. Returns false if it isn't one.</summary>
        public bool OnHostMessage(CoopPlayer from, Msg type, NetReader r, byte[] raw)
        {
            if (!IsWorldMessage(type)) return false;
            if (!_active || !WorldReady) return true;
            HandleWorld(type, r, raw, from.peer, from.id);
            return true;
        }

        /// <summary>Guest: a world message from the host. Returns false if it isn't one.</summary>
        public bool OnClientMessage(Msg type, NetReader r, byte[] raw)
        {
            if (!IsWorldMessage(type)) return false;
            if (!_active) return true;
            if (!WorldReady || _needReset || _pending.Count > 0)
            {
                // The city isn't loaded yet: keep reliable world news for later (streams are just dropped).
                if (type != Msg.Traffic && type != Msg.VehicleState && type != Msg.WorldClock && type != Msg.ElevatorState && _pending.Count < 2000)
                    _pending.Add((type, (byte[])raw.Clone()));
                return true;
            }
            HandleWorld(type, r, raw, 0, 255);
            return true;
        }

        /// <summary><paramref name="fromPeer"/> / <paramref name="fromId"/>: the guest who sent it (host side), 255 on guests.</summary>
        void HandleWorld(Msg type, NetReader r, byte[] raw, ulong fromPeer, byte fromId)
        {
            switch (type)
            {
                case Msg.WorldClock:
                {
                    double host = r.Double() + 0.05;   // ~one-way latency
                    double diff = host - CityNet.Clock;
                    if (System.Math.Abs(diff) > 1.0) CityNet.Clock = host; else CityNet.Clock += diff * 0.25;
                    break;
                }
                case Msg.ElevatorPress:
                {
                    if (!_host) break;
                    int idx = r.Byte();
                    var kind = (CityElevatorButton.Kind)r.Byte();
                    int stop = r.Byte();
                    if (idx < CityElevator.All.Count && CityElevator.All[idx] != null) CityElevator.All[idx].Press(kind, stop);
                    break;
                }
                case Msg.ElevatorState:
                    if (!_host) ReadElevator(r);
                    break;
                case Msg.Traffic:
                    if (!_host) ReadTraffic(r);
                    break;
                case Msg.VehicleRequest:
                    if (_host) HostVehicleRequest(r, fromId);
                    break;
                case Msg.VehicleOwner:
                    if (!_host) ReadVehicleOwner(r);
                    break;
                case Msg.VehicleState:
                    ReadVehicleState(r, raw, fromPeer, fromId);
                    break;
                case Msg.VehicleReturn:
                {
                    if (_host) break;
                    var v = CityVehicles.Find(r.UShort());
                    int lane = r.UShort();
                    float s = r.Float();
                    if (v != null) CityVehicles.ReturnToTraffic(v, lane, s);
                    break;
                }
                case Msg.PickupSpawn:
                    ReadPickupSpawn(r, raw, fromPeer);
                    break;
                case Msg.PickupTake:
                    if (_host) HostPickupTake(r.Int(), fromId);
                    break;
                case Msg.PickupTaken:
                    if (!_host) ApplyPickupTaken(r.Int(), r.Byte());
                    break;
                case Msg.WorldSnapshot:
                    if (!_host) ReadSnapshot(r);
                    break;
                case Msg.OwnedCarSpawn:
                    ReadOwnedSpawn(r, raw, fromPeer, fromId);
                    break;
                case Msg.OwnedCarRemove:
                {
                    byte owner = r.Byte();
                    if (_host) { owner = fromId; raw[1] = fromId; }
                    int idx = r.UShort();
                    if (_host) { _s.RelayWorld(raw, fromPeer, true); _vehicles.Remove(idx); }
                    if (owner != CoopSession.LocalId) Vehicles.OwnedCars.RemoveMirror(idx);
                    break;
                }
                // ---- workstream B: street props knocked over, car health ----
                case Msg.PropBroken:
                {
                    int id = r.Int();
                    var vel = r.Vec3();
                    if (_host) _s.RelayWorld(raw, fromPeer, true);
                    StreetBreakables.ApplyRemote(id, vel);
                    break;
                }
                case Msg.VehicleDamage:
                {
                    int idx = r.UShort();
                    float hp = r.Float();
                    if (_host) _s.RelayWorld(raw, fromPeer, true);
                    var v = CityVehicles.Find(idx);
                    if (v != null && v.State != CityVehicle.Mode.Local) CarDamage.Of(v).ShowRemote(hp);
                    break;
                }
                case Msg.DriverKilled:
                {
                    int idx = r.UShort();
                    if (_host) _s.RelayWorld(raw, fromPeer, true);
                    var v = CityVehicles.Find(idx);
                    if (v != null) Districts.TrafficDrivers.ApplyRemoteKill(v);
                    break;
                }
            }
        }

        /// <summary>Workstream B: our car knocked a street prop over: everyone knocks over the same one.</summary>
        void OnLocalPropBroken(int id, Vector3 vel)
        {
            if (!_active) return;
            _w.Reset(Msg.PropBroken).Int(id).Vec3(vel);
            _s.SendWorld(_w, true);
        }

        /// <summary>We shot a traffic driver dead: everyone's copy of that car gets a dead driver (sent before the car is knocked loose).</summary>
        void OnLocalDriverKilled(CityVehicle v)
        {
            if (!_active || v == null || v.NetIndex < 0 || v.NetIndex > ushort.MaxValue) return;
            _w.Reset(Msg.DriverKilled).UShort((ushort)v.NetIndex);
            _s.SendWorld(_w, true);
        }

        /// <summary>Workstream B: a car we simulate changed health (smoke / breakdown on everyone's copy).</summary>
        void OnLocalCarDamage(CityVehicle v, float hp)
        {
            if (!_active || v == null || v.NetIndex < 0 || v.NetIndex > ushort.MaxValue) return;
            _w.Reset(Msg.VehicleDamage).UShort((ushort)v.NetIndex).Float(hp);
            _s.SendWorld(_w, true);
        }

        // ================================================================== joining

        /// <summary>Host: everything a guest who just joined needs to see the same world.</summary>
        public void SendSnapshot(ulong peer)
        {
            if (!_active || !_host) return;
            // Everyone's own cars first (ours and copies of the other guests'), so the snapshot below can refer to them.
            foreach (var v in CityVehicle.All)
            {
                var o = v != null ? v.GetComponent<Vehicles.OwnedVehicle>() : null;
                if (o == null) continue;
                WriteOwnedSpawn(o.mirror ? o.owner : CoopSession.LocalId, v, o.modelId, o.paintId, o.plate, o.mirror ? o.ownerName : LocalName(), o.style);
                _s.SendWorldTo(peer, _w, true);
            }
            _w.Reset(Msg.WorldSnapshot).Double(CityNet.Clock);
            _w.Byte((byte)Mathf.Min(CityElevator.All.Count, 255));
            for (int i = 0; i < CityElevator.All.Count && i < 255; i++) WriteElevator(_w, CityElevator.All[i]);
            var cars = new List<(int idx, VehicleRec rec, CityVehicle v)>();
            foreach (var kv in _vehicles)
            {
                var v = CityVehicles.Find(kv.Key);
                if (v != null && v.State != CityVehicle.Mode.Traffic) cars.Add((kv.Key, kv.Value, v));
            }
            _w.UShort((ushort)cars.Count);
            foreach (var (idx, rec, v) in cars)
            {
                _w.UShort((ushort)idx).Byte(rec.owner).Bool(rec.driven);
                _w.Vec3(v.transform.position).Quat(v.transform.rotation).Vec3(v.Velocity);
                WriteSeats(_w, rec.Seats(v));
            }
            var items = new List<KeyValuePair<int, ItemPickup>>();
            foreach (var kv in _pickups) if (kv.Value != null && kv.Value.Stack != null) items.Add(kv);
            _w.UShort((ushort)items.Count);
            foreach (var kv in items)
            {
                _w.Int(kv.Key).Vec3(kv.Value.transform.position);
                WriteStack(_w, kv.Value.Stack);
            }
            _s.SendWorldTo(peer, _w, true);
        }

        void ReadSnapshot(NetReader r)
        {
            CityNet.Clock = r.Double();
            int elevators = r.Byte();
            for (int i = 0; i < elevators; i++) ReadElevatorBody(r, i);
            int cars = r.UShort();
            for (int i = 0; i < cars; i++)
            {
                int idx = r.UShort();
                byte owner = r.Byte();
                bool driven = r.Bool();
                var pos = r.Vec3(); var rot = r.Quat(); var vel = r.Vec3();
                var seats = ReadSeats(r);
                var v = CityVehicles.Find(idx);
                if (v == null) continue;
                CityVehicles.SetOwner(v, owner, driven, CoopSession.LocalId, pos, rot, vel);
                CityVehicles.SetPassengers(v, seats);
            }
            int items = r.UShort();
            for (int i = 0; i < items; i++)
            {
                int id = r.Int();
                var pos = r.Vec3();
                var stack = ReadStack(r);
                if (stack != null && !_pickups.ContainsKey(id)) _pickups[id] = ItemPickup.SpawnNetworked(stack, pos, Vector3.zero, id);
            }
        }

        // ================================================================== elevators

        void OnLocalElevatorPress(int index, int kind, int stop)
        {
            if (!_active || _host || index < 0) return;
            _w.Reset(Msg.ElevatorPress).Byte((byte)index).Byte((byte)kind).Byte((byte)Mathf.Clamp(stop, 0, 255));
            _s.SendWorld(_w, true);
        }

        void OnElevatorDirty(CityElevator e)
        {
            if (_active && _host && CoopSession.IsMultiplayer && e != null) SendElevator(e, true);
        }

        void SendElevator(CityElevator e, bool reliable)
        {
            int idx = e.NetIndex;
            if (idx < 0 || idx > 255) return;
            _w.Reset(Msg.ElevatorState).Byte((byte)idx);
            WriteElevatorState(_w, e.CaptureNetState());
            _s.SendWorld(_w, reliable);
        }

        static void WriteElevator(NetWriter w, CityElevator e) => WriteElevatorState(w, e != null ? e.CaptureNetState() : default);

        static void WriteElevatorState(NetWriter w, CityElevator.NetState s)
        {
            w.Byte(s.state).Byte(s.stop).Byte((byte)s.direction).Float(s.carY).Float(s.velocity).Float(s.doorT)
             .ULong(s.carCalls).ULong(s.hallUp).ULong(s.hallDown);
        }

        void ReadElevator(NetReader r) => ReadElevatorBody(r, r.Byte());

        static void ReadElevatorBody(NetReader r, int idx)
        {
            var s = new CityElevator.NetState
            {
                state = r.Byte(), stop = r.Byte(), direction = (sbyte)r.Byte(),
                carY = r.Float(), velocity = r.Float(), doorT = r.Float(),
                carCalls = r.ULong(), hallUp = r.ULong(), hallDown = r.ULong(),
            };
            if (idx < CityElevator.All.Count && CityElevator.All[idx] != null) CityElevator.All[idx].ApplyNetState(s, 0.05f);
        }

        // ================================================================== traffic

        void SendTraffic()
        {
            var sys = CityTrafficSystem.Instance;
            if (sys == null || sys.cars.Count == 0) return;
            _guestPositions.Clear();
            foreach (var p in CoopSession.Players) if (!p.isLocal && p.hasState) _guestPositions.Add(p.position);
            if (_guestPositions.Count == 0) return;

            _w.Reset(Msg.Traffic);
            int countPos = _w.Length;
            _w.UShort(0);
            int n = 0, scanned = 0, total = sys.cars.Count;
            float r2 = TrafficRange * TrafficRange;
            while (n < TrafficPerPacket && scanned < total)
            {
                int i = _trafficCursor;
                _trafficCursor = (_trafficCursor + 1) % total;
                scanned++;
                var c = sys.cars[i];
                if (!c.inTraffic) continue;
                bool near = false;
                foreach (var g in _guestPositions) if ((g - c.pos).sqrMagnitude < r2) { near = true; break; }
                if (!near || !sys.ReadNet(i, out var nc)) continue;
                _w.UShort((ushort)i).UShort(nc.lane).Float(nc.s).UShort((ushort)Mathf.Clamp(Mathf.RoundToInt(nc.v * 100f), 0, 65535)).Byte(nc.flags);
                if (nc.flags != 0) _w.UShort(nc.aux).Byte(nc.auxT);
                n++;
            }
            if (n == 0) return;
            var buf = _w.Buffer;
            buf[countPos] = (byte)n;
            buf[countPos + 1] = (byte)(n >> 8);
            _s.SendWorld(_w, false);
        }

        void ReadTraffic(NetReader r)
        {
            var sys = CityTrafficSystem.Instance;
            int n = r.UShort();
            for (int k = 0; k < n; k++)
            {
                int i = r.UShort();
                var nc = new CityTrafficSystem.NetCar { lane = r.UShort(), s = r.Float() };
                nc.v = r.UShort() / 100f;
                nc.flags = r.Byte();
                if (nc.flags != 0) { nc.aux = r.UShort(); nc.auxT = r.Byte(); }
                sys?.ApplyNet(i, nc, 0.06f);
            }
        }

        // ================================================================== cars

        /// <summary>The local player pressed E on a car.</summary>
        bool OnDriveRequest(CityVehicle v)
        {
            if (!_active || v == null || v.NetIndex < 0) return false;
            if (_host)
            {
                if (_vehicles.TryGetValue(v.NetIndex, out var rec) && rec.driven && rec.owner != CoopSession.LocalId) return true;   // taken
                var mine = Rec(v.NetIndex, CoopSession.LocalId, true);
                mine.Remove(CoopSession.LocalId);
                v.SetPassengersQuiet(mine.Seats(v));
                BroadcastOwner(v.NetIndex, CoopSession.LocalId, true, v);
                return false;   // take it right away
            }
            _w.Reset(Msg.VehicleRequest).Byte((byte)VehicleAsk.Enter).UShort((ushort)v.NetIndex);
            _s.SendWorld(_w, true);
            return true;        // wait for the host
        }

        void OnDriveExited(CityVehicle v)
        {
            if (!_active || v == null || v.NetIndex < 0) return;
            if (_host)
            {
                Rec(v.NetIndex, CoopSession.LocalId, false);
                BroadcastOwner(v.NetIndex, CoopSession.LocalId, false, v);
                return;
            }
            _w.Reset(Msg.VehicleRequest).Byte((byte)VehicleAsk.Exit).UShort((ushort)v.NetIndex);
            _s.SendWorld(_w, true);
        }

        void OnKnockedLoose(CityVehicle v)
        {
            if (!_active || v == null || v.NetIndex < 0) return;
            v.OwnerId = CoopSession.LocalId;
            if (_host)
            {
                Rec(v.NetIndex, CoopSession.LocalId, false);
                BroadcastOwner(v.NetIndex, CoopSession.LocalId, false, v);
                return;
            }
            _w.Reset(Msg.VehicleRequest).Byte((byte)VehicleAsk.Knock).UShort((ushort)v.NetIndex)
              .Vec3(v.transform.position).Quat(v.transform.rotation).Vec3(v.Body != null ? v.Body.linearVelocity : v.Velocity);
            _s.SendWorld(_w, true);
        }

        void OnRecycled(CityVehicle v, int lane, float s)
        {
            if (!_active || !_host || v == null) return;
            _vehicles.Remove(v.NetIndex);
            _w.Reset(Msg.VehicleReturn).UShort((ushort)v.NetIndex).UShort((ushort)lane).Float(s);
            _s.SendWorld(_w, true);
        }

        // ---- passengers ----

        /// <summary>The local player pressed E on a car someone else drives.</summary>
        bool OnRideRequest(CityVehicle v)
        {
            if (!_active || v == null || v.NetIndex < 0) return false;
            if (_host)
            {
                HostRide(v.NetIndex, CoopSession.LocalId, v);
                return false;
            }
            _w.Reset(Msg.VehicleRequest).Byte((byte)VehicleAsk.Ride).UShort((ushort)v.NetIndex);
            _s.SendWorld(_w, true);
            return true;
        }

        void OnRideExited(CityVehicle v)
        {
            if (!_active || v == null || v.NetIndex < 0) return;
            if (_host)
            {
                if (_vehicles.TryGetValue(v.NetIndex, out var rec) && rec.Remove(CoopSession.LocalId))
                {
                    v.SetPassengersQuiet(rec.Seats(v));
                    BroadcastOwner(v.NetIndex, rec.owner, rec.driven, v);
                }
                return;
            }
            v.SetPassengersQuiet(Without(v.PassengerIds(), CoopSession.LocalId));
            _w.Reset(Msg.VehicleRequest).Byte((byte)VehicleAsk.Leave).UShort((ushort)v.NetIndex);
            _s.SendWorld(_w, true);
        }

        static byte[] Without(byte[] seats, byte id)
        {
            for (int i = 0; i < seats.Length; i++) if (seats[i] == id) seats[i] = 255;
            return seats;
        }

        /// <summary>Host: give player <paramref name="id"/> a free passenger seat (if there is one) and tell everyone.</summary>
        void HostRide(int idx, byte id, CityVehicle v)
        {
            if (!_vehicles.TryGetValue(idx, out var rec) || !rec.driven || rec.owner == id)
            {
                // Nobody to ride with (or it's your own car): just resend how things stand.
                if (rec != null) BroadcastOwner(idx, rec.owner, rec.driven, v);
                else if (id == CoopSession.LocalId) v.RequestPending = false;
                return;
            }
            var seats = rec.Seats(v);
            int have = -1;
            for (int i = 0; i < seats.Length; i++) if (seats[i] == id) have = i;
            if (have < 0)
                for (int i = 0; i < seats.Length; i++) if (seats[i] == 255) { seats[i] = id; have = i; break; }
            // Nobody may sit in two cars.
            if (have >= 0)
                foreach (var kv in _vehicles)
                    if (kv.Key != idx && kv.Value.Remove(id))
                    {
                        var other = CityVehicles.Find(kv.Key);
                        if (other != null) { other.SetPassengersQuiet(kv.Value.Seats(other)); BroadcastOwner(kv.Key, kv.Value.owner, kv.Value.driven, other); }
                    }
            BroadcastOwner(idx, rec.owner, rec.driven, v);
            CityVehicles.SetPassengers(v, seats);
            if (have < 0 && id == CoopSession.LocalId) HUDMessages.Show("No free seats.", HUDTheme.Warn);
        }

        static void WriteSeats(NetWriter w, byte[] seats)
        {
            w.Byte((byte)seats.Length);
            foreach (var b in seats) w.Byte(b);
        }

        static byte[] ReadSeats(NetReader r)
        {
            int n = r.Byte();
            var seats = new byte[n];
            for (int i = 0; i < n; i++) seats[i] = r.Byte();
            return seats;
        }

        void HostVehicleRequest(NetReader r, byte from)
        {
            var ask = (VehicleAsk)r.Byte();
            int idx = r.UShort();
            var v = CityVehicles.Find(idx);
            if (v == null) return;
            _vehicles.TryGetValue(idx, out var rec);
            switch (ask)
            {
                case VehicleAsk.Enter:
                    if (rec != null && rec.driven && rec.owner != from) { BroadcastOwner(idx, rec.owner, true, v); return; }   // someone beat them to it
                    rec = Rec(idx, from, true);
                    rec.Remove(from);   // sliding over from a passenger seat
                    v.SetPassengersQuiet(rec.Seats(v));
                    BroadcastOwner(idx, from, true, v);
                    CityVehicles.SetOwner(v, from, true, CoopSession.LocalId, v.transform.position, v.transform.rotation, v.Velocity);
                    CityVehicles.SetPassengers(v, rec.Seats(v));
                    break;
                case VehicleAsk.Ride:
                    HostRide(idx, from, v);
                    break;
                case VehicleAsk.Leave:
                    if (rec != null && rec.Remove(from))
                    {
                        BroadcastOwner(idx, rec.owner, rec.driven, v);
                        CityVehicles.SetPassengers(v, rec.Seats(v));
                    }
                    break;
                case VehicleAsk.Exit:
                    if (rec == null || rec.owner != from) return;
                    rec.driven = false;
                    BroadcastOwner(idx, from, false, v);
                    v.Driven = false;
                    break;
                case VehicleAsk.Knock:
                {
                    var pos = r.Vec3(); var rot = r.Quat(); var vel = r.Vec3();
                    if (rec != null || v.State != CityVehicle.Mode.Traffic)
                    {
                        // Already out of the traffic: tell everyone (and them) who really has it.
                        var owner = rec != null ? rec.owner : CoopSession.LocalId;
                        BroadcastOwner(idx, owner, rec != null && rec.driven, v);
                        return;
                    }
                    var knocked = Rec(idx, from, false);
                    CityVehicles.SetOwner(v, from, false, CoopSession.LocalId, pos, rot, vel);
                    WriteOwner(idx, from, false, pos, rot, vel, knocked.Seats(v));
                    _s.SendWorld(_w, true);
                    break;
                }
            }
        }

        void BroadcastOwner(int idx, byte owner, bool driven, CityVehicle v)
        {
            var vel = v.State == CityVehicle.Mode.Local && v.Body != null && !v.Body.isKinematic ? v.Body.linearVelocity : v.Velocity;
            var seats = _vehicles.TryGetValue(idx, out var rec) ? rec.Seats(v) : new byte[Mathf.Max(0, v.SeatCount - 1)].Fill255();
            WriteOwner(idx, owner, driven, v.transform.position, v.transform.rotation, vel, seats);
            _s.SendWorld(_w, true);
        }

        void WriteOwner(int idx, byte owner, bool driven, Vector3 pos, Quaternion rot, Vector3 vel, byte[] seats)
        {
            _w.Reset(Msg.VehicleOwner).UShort((ushort)idx).Byte(owner).Bool(driven).Vec3(pos).Quat(rot).Vec3(vel);
            WriteSeats(_w, seats);
        }

        void ReadVehicleOwner(NetReader r)
        {
            int idx = r.UShort();
            byte owner = r.Byte();
            bool driven = r.Bool();
            var pos = r.Vec3(); var rot = r.Quat(); var vel = r.Vec3();
            var seats = ReadSeats(r);
            var v = CityVehicles.Find(idx);
            if (v == null) return;
            bool wanted = v.RequestPending;
            bool wasPassenger = CityPlayerDriver.Local != null && CityPlayerDriver.Local.Vehicle == v && CityPlayerDriver.Local.IsPassenger;
            CityVehicles.SetOwner(v, owner, driven, CoopSession.LocalId, pos, rot, vel);
            CityVehicles.SetPassengers(v, seats);
            bool seated = System.Array.IndexOf(seats, CoopSession.LocalId) >= 0;
            if (wanted && owner != CoopSession.LocalId && !seated && !wasPassenger)
                HUDMessages.Show(driven ? "No free seats." : "Someone else got that car.", HUDTheme.Warn);
        }

        /// <summary>Streams the cars this game simulates (fast while moving, slowly while parked).</summary>
        void SendVehicleStates()
        {
            float now = Time.unscaledTime;
            foreach (var v in CityVehicle.All)
            {
                if (v == null || v.State != CityVehicle.Mode.Local || v.NetIndex < 0) continue;
                bool moving = v.Driven || v.Speed > 0.15f;
                float interval = moving ? 1f / 15f : 1f;
                if (_sentAt.TryGetValue(v, out float last) && now - last < interval) continue;
                _sentAt[v] = now;
                byte flags = (byte)((v.Braking ? 1 : 0) | (v.LightsOn ? 2 : 0) | (v.Driven ? 4 : 0));
                _w.Reset(Msg.VehicleState).Byte(CoopSession.LocalId).UShort((ushort)v.NetIndex)
                  .Vec3(v.transform.position).Quat(v.transform.rotation).Vec3(v.Velocity).Float(v.Steer).Byte(flags);
                _s.SendWorld(_w, false);
            }
        }

        void ReadVehicleState(NetReader r, byte[] raw, ulong fromPeer, byte fromId)
        {
            byte sender = r.Byte();
            if (_host)
            {
                // Only a car's owner reports it; pass it on to the others.
                sender = fromId;
                raw[1] = fromId;
                _s.RelayWorld(raw, fromPeer, false);
            }
            int idx = r.UShort();
            var pos = r.Vec3(); var rot = r.Quat(); var vel = r.Vec3();
            float steer = r.Float();
            byte flags = r.Byte();
            var v = CityVehicles.Find(idx);
            if (v == null || v.State != CityVehicle.Mode.Remote || v.OwnerId != sender) return;
            v.PushRemoteState(pos, rot, vel, steer, (flags & 1) != 0, (flags & 2) != 0, false);
        }

        /// <summary>Host: a guest left; their cars are ours now (parked where they are).</summary>
        public void OnPlayerLeft(byte id)
        {
            if (!_active || !_host) return;
            // Their own cars go with them.
            var gone = new List<int>();
            foreach (var v in CityVehicle.All)
            {
                var o = v != null ? v.GetComponent<Vehicles.OwnedVehicle>() : null;
                if (o != null && o.mirror && o.owner == id) gone.Add(v.NetIndex);
            }
            foreach (int idx in gone)
            {
                _vehicles.Remove(idx);
                Vehicles.OwnedCars.RemoveMirror(idx);
                _w.Reset(Msg.OwnedCarRemove).Byte(id).UShort((ushort)idx);
                _s.SendWorld(_w, true);
            }
            var mine = new List<int>();
            foreach (var kv in _vehicles) if (kv.Value.owner == id || kv.Value.Remove(id)) mine.Add(kv.Key);
            foreach (int idx in mine)
            {
                var v = CityVehicles.Find(idx);
                var rec = _vehicles[idx];
                rec.Remove(id);
                if (rec.owner == id) { rec.owner = CoopSession.LocalId; rec.driven = false; }
                if (v == null) continue;
                if (v.State != CityVehicle.Mode.Local || v.OwnerId != rec.owner)
                    CityVehicles.SetOwner(v, rec.owner, rec.driven, CoopSession.LocalId, v.transform.position, v.transform.rotation, v.Velocity);
                CityVehicles.SetPassengers(v, rec.Seats(v));
                BroadcastOwner(idx, rec.owner, rec.driven, v);
            }
        }

        // ================================================================== players' own cars

        static string LocalName() => CoopProfile.Local().DisplayName;

        void WriteOwnedSpawn(byte owner, CityVehicle v, string model, string paint, string plate, string ownerName, string style)
        {
            _w.Reset(Msg.OwnedCarSpawn).Byte(owner).UShort((ushort)v.NetIndex).String(model ?? "").String(paint ?? "").String(plate ?? "").String(ownerName ?? "")
              .Vec3(v.transform.position).Quat(v.transform.rotation).String(style ?? "");
        }

        /// <summary>One of our cars out in the world was restyled at a mechanic: friends' copies change too.</summary>
        void OnOwnedRestyled(CityVehicle v, Vehicles.OwnedCarData c)
        {
            if (!_active || v == null || c == null || !CoopSession.IsMultiplayer) return;
            WriteOwnedSpawn(CoopSession.LocalId, v, c.model, c.paint, c.plate, LocalName(), Vehicles.CarMods.StyleOf(c));
            _s.SendWorld(_w, true);
        }

        /// <summary>One of our cars appeared (bought, taken out of a garage, loaded): everyone gets a copy.</summary>
        void OnOwnedSpawned(CityVehicle v, Vehicles.OwnedCarData c)
        {
            if (!_active || v == null || c == null) return;
            if (_host) Rec(v.NetIndex, CoopSession.LocalId, false);
            if (!CoopSession.IsMultiplayer || (!_host && (_needReset || !WorldReady))) return;
            WriteOwnedSpawn(CoopSession.LocalId, v, c.model, c.paint, c.plate, LocalName(), Vehicles.CarMods.StyleOf(c));
            _s.SendWorld(_w, true);
        }

        void OnOwnedRemoved(CityVehicle v, Vehicles.OwnedCarData c)
        {
            if (!_active || v == null) return;
            if (_host) _vehicles.Remove(v.NetIndex);
            if (!CoopSession.IsMultiplayer) return;
            _w.Reset(Msg.OwnedCarRemove).Byte(CoopSession.LocalId).UShort((ushort)v.NetIndex);
            _s.SendWorld(_w, true);
        }

        /// <summary>Guest, now in the host's world: tell everyone about our cars that are out.</summary>
        void AnnounceOwnCars()
        {
            foreach (var (v, c) in Vehicles.OwnedCars.SpawnedCars())
            {
                if (v == null || c == null) continue;
                WriteOwnedSpawn(CoopSession.LocalId, v, c.model, c.paint, c.plate, LocalName(), Vehicles.CarMods.StyleOf(c));
                _s.SendWorld(_w, true);
            }
        }

        void ReadOwnedSpawn(NetReader r, byte[] raw, ulong fromPeer, byte fromId)
        {
            byte owner = r.Byte();
            if (_host) { owner = fromId; raw[1] = fromId; }
            int idx = r.UShort();
            string model = r.String(), paint = r.String(), plate = r.String(), name = r.String();
            var pos = r.Vec3();
            var rot = r.Quat();
            string style = r.String();
            if (_host) _s.RelayWorld(raw, fromPeer, true);
            if (owner == CoopSession.LocalId) return;   // one of ours
            var v = Vehicles.OwnedCars.SpawnMirror(owner, idx, model, paint, plate, name, pos, rot, style);
            if (_host && v != null && !_vehicles.ContainsKey(idx)) Rec(idx, owner, false);
        }

        // ================================================================== dropped items

        void OnLocalDrop(ItemPickup p)
        {
            if (!_active || p == null || p.Stack == null || !CoopSession.IsMultiplayer) return;
            int id = (CoopSession.LocalId << 24) | (++_pickupCounter & 0xFFFFFF);
            if (id == 0) id = ++_pickupCounter;
            p.NetId = id;
            _pickups[id] = p;
            var rb = p.GetComponent<Rigidbody>();
            _w.Reset(Msg.PickupSpawn).Int(id).Vec3(p.transform.position).Vec3(rb != null ? rb.linearVelocity : Vector3.zero);
            WriteStack(_w, p.Stack);
            _s.SendWorld(_w, true);
        }

        void ReadPickupSpawn(NetReader r, byte[] raw, ulong fromPeer)
        {
            int id = r.Int();
            var pos = r.Vec3();
            var vel = r.Vec3();
            var stack = ReadStack(r);
            if (_host) _s.RelayWorld(raw, fromPeer, true);
            if (stack == null || _pickups.ContainsKey(id)) return;
            _pickups[id] = ItemPickup.SpawnNetworked(stack, pos, vel, id);
        }

        /// <summary>The local player pressed E on an item: the host decides who gets it.</summary>
        bool OnTake(ItemPickup p)
        {
            if (!_active || p == null || p.NetId == 0 || !CoopSession.IsMultiplayer) return false;
            if (_host)
            {
                HostPickupTake(p.NetId, CoopSession.LocalId);
                return true;
            }
            _w.Reset(Msg.PickupTake).Int(p.NetId);
            _s.SendWorld(_w, true);
            return true;
        }

        void HostPickupTake(int id, byte taker)
        {
            if (!_pickups.TryGetValue(id, out var p) || p == null) { _pickups.Remove(id); return; }   // someone was quicker
            _w.Reset(Msg.PickupTaken).Int(id).Byte(taker);
            _s.SendWorld(_w, true);
            ApplyPickupTaken(id, taker);
        }

        void ApplyPickupTaken(int id, byte taker)
        {
            if (!_pickups.TryGetValue(id, out var p)) return;
            _pickups.Remove(id);
            if (p == null) return;
            if (taker != CoopSession.LocalId) { Object.Destroy(p.gameObject); return; }
            int left = p.GiveTo(PlayerInventory.Local);
            if (left <= 0 || p.Stack == null) return;
            // Our bag was too full for all of it: drop the rest again for everyone.
            var rest = p.Stack;
            var pos = p.transform.position;
            Object.Destroy(p.gameObject);
            ItemPickup.Spawn(rest, pos, Vector3.zero);
        }

        static void WriteStack(NetWriter w, ItemStack s)
        {
            w.String(SaveSystem.KeyOf(s.Item)).Int(s.Count).Int(s.Magazine);
            var c = s.Contents;
            if (c == null) { w.UShort(0); return; }
            var items = new List<ItemStack>();
            for (int i = 0; i < c.Size; i++) if (c[i] != null) items.Add(c[i]);
            w.UShort((ushort)items.Count);
            foreach (var it in items) w.String(SaveSystem.KeyOf(it.Item)).Int(it.Count).Int(it.Magazine);
        }

        static ItemStack ReadStack(NetReader r)
        {
            var item = SaveSystem.FindItem(r.String());
            int count = r.Int(), mag = r.Int();
            int inner = r.UShort();
            var stack = item != null ? new ItemStack(item, count) { Magazine = mag } : null;
            for (int i = 0; i < inner; i++)
            {
                var it = SaveSystem.FindItem(r.String());
                int ic = r.Int(), im = r.Int();
                if (it != null && stack?.Contents != null) stack.Contents.TryAdd(new ItemStack(it, ic) { Magazine = im });
            }
            return stack;
        }
    }
}
