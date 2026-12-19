using System;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace Coop
{
    /// <summary>Every message type in the co-op protocol (first byte of each message).</summary>
    public enum Msg : byte
    {
        Hello = 1,          // client → host: protocol, profile
        Welcome = 2,        // host → client: your id, everyone in the world, host position, bounty targets
        PlayerJoined = 3,   // host → clients
        PlayerLeft = 4,     // host → clients
        State = 5,          // anyone: position / look / flags (unreliable, ~15 per second)
        Equip = 6,          // anyone: held item changed
        Shot = 7,           // anyone: tracer + sound for other players
        Chat = 8,
        TargetSpawn = 9,    // a player's bounty target appeared
        TargetState = 10,   // owner → everyone (unreliable)
        TargetDamage = 11,  // someone hit another player's bounty target → its owner applies it
        TargetDespawn = 12,
        Kick = 13,          // host → client: you were removed (reason)
        Profile = 14,       // someone signed in / out of the HSC network mid-session
        CrewRequest = 15,   // guest → host: accept / abandon / proof uploaded for a crew contract
        CrewUpdate = 16,    // host → guests: a crew contract was accepted / went down / was paid / called off
        HunterDamage = 17,  // a bounty hit another player (relayed by the host to that player)
        TargetEvent = 18,   // owner → everyone: a bounty's move, ability call-out or effect (replayed on the copies)
        TargetStun = 19,    // someone stunned another player's bounty (e.g. a bomb) → its owner applies it
        // ---- shared world (protocol 4): the host's world is the real one ----
        WorldClock = 20,    // host → guests: world clock (traffic-light timing)
        ElevatorPress = 21, // guest → host: someone pushed an elevator button
        ElevatorState = 22, // host → guests: an elevator's car, doors and lit buttons
        Traffic = 23,       // host → guests: a slice of the road traffic (lane, position, speed)
        VehicleRequest = 24,// guest → host: let me drive that car / I got out / I knocked a car loose
        VehicleOwner = 25,  // host → everyone: who has a car now (and where it is)
        VehicleState = 26,  // a car's owner → everyone (relayed): position, speed, lights
        VehicleReturn = 27, // host → guests: an abandoned car went back into the traffic
        PickupSpawn = 28,   // anyone: an item was dropped into the world
        PickupTake = 29,    // guest → host: I'd like to pick that up
        PickupTaken = 30,   // host → everyone: it's gone (the taker gets it)
        WorldSnapshot = 31, // host → a guest who just joined: clock, elevators, cars out of the traffic, items lying around
        // ---- players' own cars (protocol 6) ----
        OwnedCarSpawn = 32, // a player's bought car appeared in the world: owner, net index, model, paint, plate, name, pose
        OwnedCarRemove = 33,// it went into a garage (or its owner left)
        // ---- districts (protocol 7) ----
        Revive = 34,        // someone got a downed crewmate back up (relayed by the host to them)
        // ---- crew missions (protocol 9): story missions and gigs played together ----
        MissionOpen = 35,   // owner → everyone (relayed): a mission arena is open, how to build it, where its door is
        MissionStatus = 36, // owner → everyone (relayed): step, objective, props used, done
        MissionClose = 37,  // owner → everyone (relayed): the arena closed (finished or left)
        MissionUse = 38,    // a crewmate → the owner (through the host): I used this prop in my copy of the arena
        // ---- connection health (no protocol bump: older builds ignore unknown types) ----
        KeepAlive = 39,     // anyone → the other end, every couple of seconds: still here [byte 1 = about to freeze loading]
        // ---- bounty bodies (protocol 11): kills leave the body, carried to a police station (see CoopBodies) ----
        BodyState = 40,     // whoever moved it → everyone (relayed by the host): [id][mode][carrier][car net index][seat][point]
        BodyGrab = 41,      // guest → host: may I take that body (off the ground / out of a trunk)? [id]
        // ---- traffic drivers (protocol 12): a driver shot dead at the wheel (see Districts.TrafficDrivers) ----
        DriverKilled = 42,  // whoever shot them → everyone (relayed by the host): [car net index]
        // ---- the host's story (protocol 13): guests play the host's story while they're in the host's world ----
        StoryProgress = 43, // host → guests: [mission index][door open][hospital id][hotel id] (see CoopMissions)
        // ---- breakable street props + car health (protocol 11, workstream B; see StreetBreakables / CarDamage) ----
        PropBroken = 45,    // whoever hit it → everyone (relayed by the host): [prop id][knock velocity]
        VehicleDamage = 46, // a car's driver → everyone (relayed by the host): [car net index][health]
    }

    [StructLayout(LayoutKind.Explicit)]
    struct FloatBits
    {
        [FieldOffset(0)] public float f;
        [FieldOffset(0)] public int i;
    }

    /// <summary>Growable byte buffer for building messages.</summary>
    public sealed class NetWriter
    {
        byte[] _buf = new byte[256];
        public int Length { get; private set; }
        public byte[] Buffer => _buf;

        public NetWriter Reset(Msg type)
        {
            Length = 0;
            Byte((byte)type);
            return this;
        }

        void Ensure(int extra)
        {
            if (Length + extra <= _buf.Length) return;
            Array.Resize(ref _buf, Math.Max(_buf.Length * 2, Length + extra));
        }

        public NetWriter Byte(byte v) { Ensure(1); _buf[Length++] = v; return this; }
        public NetWriter Bool(bool v) => Byte(v ? (byte)1 : (byte)0);

        public NetWriter Int(int v)
        {
            Ensure(4);
            _buf[Length++] = (byte)v; _buf[Length++] = (byte)(v >> 8); _buf[Length++] = (byte)(v >> 16); _buf[Length++] = (byte)(v >> 24);
            return this;
        }

        public NetWriter ULong(ulong v) { Int((int)(v & 0xFFFFFFFF)); return Int((int)(v >> 32)); }

        public NetWriter Float(float v) => Int(new FloatBits { f = v }.i);

        public NetWriter UShort(ushort v) { Ensure(2); _buf[Length++] = (byte)v; _buf[Length++] = (byte)(v >> 8); return this; }

        public NetWriter Double(double v) => ULong((ulong)BitConverter.DoubleToInt64Bits(v));

        public NetWriter Quat(Quaternion q) => Float(q.x).Float(q.y).Float(q.z).Float(q.w);

        public NetWriter Vec3(Vector3 v) => Float(v.x).Float(v.y).Float(v.z);

        public NetWriter Color(Color c) => Byte((byte)(Mathf.Clamp01(c.r) * 255f)).Byte((byte)(Mathf.Clamp01(c.g) * 255f)).Byte((byte)(Mathf.Clamp01(c.b) * 255f));

        /// <summary>Full-precision colour (HDR glows, alpha).</summary>
        public NetWriter ColorHdr(Color c) => Float(c.r).Float(c.g).Float(c.b).Float(c.a);

        public NetWriter String(string s)
        {
            s ??= "";
            int n = Encoding.UTF8.GetByteCount(s);
            if (n > 4000) { s = s.Substring(0, 1000); n = Encoding.UTF8.GetByteCount(s); }
            Int(n);
            Ensure(n);
            Encoding.UTF8.GetBytes(s, 0, s.Length, _buf, Length);
            Length += n;
            return this;
        }

        public byte[] ToArray()
        {
            var a = new byte[Length];
            Array.Copy(_buf, a, Length);
            return a;
        }
    }

    /// <summary>Reads a message written by <see cref="NetWriter"/>. Reading past the end throws (the message is dropped).</summary>
    public sealed class NetReader
    {
        readonly byte[] _buf;
        int _pos;
        readonly int _end;

        public NetReader(byte[] data) : this(data, 0, data.Length) { }
        public NetReader(byte[] data, int offset, int count) { _buf = data; _pos = offset; _end = offset + count; }

        public bool AtEnd => _pos >= _end;

        void Need(int n) { if (_pos + n > _end) throw new IndexOutOfRangeException("Message too short"); }

        public byte Byte() { Need(1); return _buf[_pos++]; }
        public bool Bool() => Byte() != 0;

        public int Int()
        {
            Need(4);
            int v = _buf[_pos] | (_buf[_pos + 1] << 8) | (_buf[_pos + 2] << 16) | (_buf[_pos + 3] << 24);
            _pos += 4;
            return v;
        }

        public ulong ULong() { uint lo = (uint)Int(); uint hi = (uint)Int(); return lo | ((ulong)hi << 32); }

        public float Float()
        {
            float f = new FloatBits { i = Int() }.f;
            // A broken value from someone else's game (NaN / infinity) must never reach our transforms and physics.
            return float.IsNaN(f) || float.IsInfinity(f) ? 0f : f;
        }

        public ushort UShort() { Need(2); ushort v = (ushort)(_buf[_pos] | (_buf[_pos + 1] << 8)); _pos += 2; return v; }

        public double Double() => BitConverter.Int64BitsToDouble((long)ULong());

        public Quaternion Quat()
        {
            var q = new Quaternion(Float(), Float(), Float(), Float());
            float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            return m > 1e-4f ? new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m) : Quaternion.identity;
        }

        public Vector3 Vec3() => new Vector3(Float(), Float(), Float());

        public Color Color() => new Color(Byte() / 255f, Byte() / 255f, Byte() / 255f, 1f);

        public Color ColorHdr() => new Color(Float(), Float(), Float(), Float());

        public string String()
        {
            int n = Int();
            if (n < 0 || n > 8000) throw new IndexOutOfRangeException("Bad string length");
            Need(n);
            var s = Encoding.UTF8.GetString(_buf, _pos, n);
            _pos += n;
            return s;
        }
    }
}
