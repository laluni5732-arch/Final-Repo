using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// Getting into a car on foot, choreographed: jog to the driver's door (round the car if you're on the wrong
    /// side), pull it open, and if someone is at the wheel, grab them, drag them out and throw them down (a
    /// carjack), then climb in and slam the door. One object holds the timeline. The player's body
    /// (<c>Characters.VehicleBody</c>), the evicted driver (<c>Districts.TrafficDrivers</c>), the door and the
    /// camera (<see cref="CityPlayerDriver"/>) all take their poses from it, so they stay in step at any frame rate.
    /// Positions are in the car's local space (y = 0 is the ground under it).
    /// </summary>
    public sealed class CarEntry
    {
        /// <summary>A carjack started (the vehicle's driver should play <see cref="VictimPose"/>).</summary>
        public static event System.Action<CarEntry> Started;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Started = null;

        public const float JogSpeed = 3.6f;

        public readonly CityVehicle Vehicle;
        public readonly bool Carjack;
        public readonly float StartTime;
        /// <summary>Phase ends, in seconds from the start. Without a carjack Grab and Pull take no time.</summary>
        public readonly float WalkEnd, OpenEnd, GrabEnd, PullEnd, ClimbEnd, End;
        /// <summary>Hip height of the player's body (the seat holds the hips).</summary>
        public float PlayerHip = 0.95f;

        readonly Vector3[] _path;
        readonly float[] _cum;
        readonly float _hw, _zF, _zR;
        readonly Vector3 _seat, _approach, _open, _grab, _grabBack, _sill, _victimEnd;
        // Where the car stood when it started: the thrown-out driver stays on the road when the car drives off.
        readonly Vector3 _carPos;
        readonly Quaternion _carRot;

        public float T => Time.time - StartTime;
        public bool Done => T >= End;
        /// <summary>
        /// The moment the player flings the driver away from the door (seconds from the start): they've just cleared
        /// the door frame and the player's hands let go. From here on the driver is a ragdoll (Districts.CarjackVictim).
        /// </summary>
        public float VictimThrowTime => GrabEnd + (PullEnd - GrabEnd) * 0.5f;
        /// <summary>
        /// Earliest moment a thrown driver can be back on their feet (seconds from the start). The ragdoll decides
        /// when they really get up (once it has stopped tumbling), then they run.
        /// </summary>
        public float VictimUpTime => PullEnd + 1.6f;
        public float VictimRunTime => VictimUpTime + 0.9f;

        /// <summary>Which way the driver is flung (world, flat): out from the car and back past the player, as the pull swings them.</summary>
        public Vector3 ThrowDirection => _carRot * new Vector3(-0.8f, 0f, -0.6f).normalized;

        public CarEntry(CityVehicle vehicle, Vector3 playerWorld, bool carjack)
        {
            Vehicle = vehicle;
            Carjack = carjack;
            StartTime = Time.time;
            _carPos = vehicle.transform.position;
            _carRot = vehicle.transform.rotation;
            var m = vehicle.Model;
            _hw = m.HalfWidth;
            _zF = m.doorHinge.z;
            _zR = m.doorHinge.z - m.doorLength;
            _seat = m.seats != null && m.seats.Length > 0 ? m.seats[0] : m.driverEye - new Vector3(0f, 0.55f, 0f);
            _approach = new Vector3(-_hw - 0.42f, 0f, _zR - 0.34f);
            _open = new Vector3(-_hw - 0.62f, 0f, _zR - 0.46f);
            _grab = new Vector3(-_hw - 0.3f, 0f, _seat.z + 0.1f);
            _grabBack = new Vector3(-_hw - 0.62f, 0f, _seat.z - 0.22f);
            _sill = new Vector3(-_hw + 0.05f, 0f, _seat.z + 0.08f);
            _victimEnd = new Vector3(-_hw - 0.95f, 0f, _seat.z - 1.05f);

            // The way to the door: straight there, or round the nose / tail first.
            var s = vehicle.transform.InverseTransformPoint(playerWorld);
            s.y = 0f;
            float hl = m.HalfLength + 0.6f, side = _hw + 0.6f;
            var pts = new System.Collections.Generic.List<Vector3> { s };
            if (s.x > -_hw - 0.15f)
            {
                float zEnd = Mathf.Abs(s.z - hl) + Mathf.Abs(_approach.z - hl) < Mathf.Abs(s.z + hl) + Mathf.Abs(_approach.z + hl) ? hl : -hl;
                if (s.x > _hw * 0.4f && Mathf.Abs(s.z) < hl) pts.Add(new Vector3(side, 0f, zEnd));
                pts.Add(new Vector3(-side, 0f, zEnd));
            }
            pts.Add(_approach);
            _path = pts.ToArray();
            _cum = new float[_path.Length];
            for (int i = 1; i < _path.Length; i++) _cum[i] = _cum[i - 1] + Vector3.Distance(_path[i - 1], _path[i]);
            float walk = Mathf.Clamp(_cum[_cum.Length - 1] / JogSpeed, 0.15f, 3.2f);

            WalkEnd = walk;
            OpenEnd = WalkEnd + 0.5f;
            GrabEnd = OpenEnd + (carjack ? 0.32f : 0f);
            PullEnd = GrabEnd + (carjack ? 0.62f : 0f);
            ClimbEnd = PullEnd + 0.8f;
            End = ClimbEnd + 0.42f;
        }

        public void Announce()
        {
            try { Started?.Invoke(this); }
            catch (System.Exception e) { Debug.LogException(e); }
        }

        // ================================================================== helpers

        static float S(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));
        static float Lin(float a, float b, float t) => Mathf.Clamp01(Mathf.InverseLerp(a, b, t));
        static Quaternion Yaw(float deg) => Quaternion.Euler(0f, deg, 0f);
        static float YawOf(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;

        Vector3 PathAt(float dist, out Vector3 dir)
        {
            dir = Vector3.forward;
            for (int i = 1; i < _path.Length; i++)
            {
                if (dist <= _cum[i] || i == _path.Length - 1)
                {
                    float seg = Mathf.Max(0.0001f, _cum[i] - _cum[i - 1]);
                    var d = _path[i] - _path[i - 1];
                    if (d.sqrMagnitude > 1e-4f) dir = d.normalized;
                    return Vector3.Lerp(_path[i - 1], _path[i], Mathf.Clamp01((dist - _cum[i - 1]) / seg));
                }
            }
            return _path[_path.Length - 1];
        }

        Vector3 L2W(Vector3 local) => Vehicle.transform.TransformPoint(local);
        Quaternion R2W(float yawLocal) => Vehicle.transform.rotation * Yaw(yawLocal);
        Vector3 Fixed(Vector3 local) => _carPos + _carRot * local;

        // ================================================================== door

        /// <summary>How far open the driver's door is (0..~1.05).</summary>
        public float DoorOpen(float t)
        {
            float open = S(WalkEnd + 0.1f, OpenEnd + 0.05f, t);
            float overshoot = Mathf.Sin(Mathf.Clamp01((t - (OpenEnd - 0.05f)) / 0.3f) * Mathf.PI) * 0.05f;
            float close = Mathf.Pow(Lin(ClimbEnd + 0.06f, End - 0.02f, t), 1.8f);   // speeds up: a slam
            return Mathf.Max(0f, (open + overshoot) * (1f - close));
        }

        // ================================================================== player

        public struct BodyPose
        {
            public Vector3 position;     // feet (world)
            public Quaternion rotation;
            public float sit, moveSpeed, lean, twist;
            /// <summary>Hand targets (world) and how much each hand follows them.</summary>
            public Vector3 rightHand, leftHand;
            public float rightW, leftW;
        }

        /// <summary>The player's body at time <paramref name="t"/> (seconds from the start).</summary>
        public BodyPose PlayerPose(float t)
        {
            var p = new BodyPose();
            Vector3 pos;
            float yaw;
            var faceDoor = YawOf(new Vector3(1f, 0f, 0.35f));
            if (t < WalkEnd)
            {
                float d = Mathf.Lerp(0f, _cum[_cum.Length - 1], S(0f, WalkEnd, t) * 0.15f + Lin(0f, WalkEnd, t) * 0.85f);
                pos = PathAt(d, out var dir);
                yaw = YawOf(dir);
                float turn = S(WalkEnd - 0.2f, WalkEnd, t);
                yaw = Mathf.LerpAngle(yaw, faceDoor, turn);
                p.moveSpeed = JogSpeed * (1f - turn * 0.7f);
            }
            else if (t < OpenEnd)
            {
                float k = S(WalkEnd, OpenEnd, t);
                pos = Vector3.Lerp(_approach, _open, k);
                yaw = Mathf.LerpAngle(faceDoor, YawOf(new Vector3(1f, 0f, 0.7f)), k);
                p.moveSpeed = 0.6f * Mathf.Sin(k * Mathf.PI);
                p.lean = -6f * Mathf.Sin(k * Mathf.PI);
                // Right hand on the handle while the door swings out, then lets it go.
                p.rightHand = Vehicle.DoorHandleAt(DoorOpen(t));
                p.rightW = S(WalkEnd - 0.05f, WalkEnd + 0.12f, t) * (1f - S(OpenEnd - 0.2f, OpenEnd - 0.05f, t));
            }
            else if (Carjack && t < GrabEnd)
            {
                float k = S(OpenEnd, GrabEnd, t);
                pos = Vector3.Lerp(_open, _grab, k);
                yaw = Mathf.LerpAngle(YawOf(new Vector3(1f, 0f, 0.7f)), 90f, k);
                p.moveSpeed = 1.4f * Mathf.Sin(k * Mathf.PI);
                p.lean = 22f * k;
                var chest = VictimChest(t);
                p.rightHand = chest + Vehicle.transform.right * 0.02f + Vehicle.transform.forward * 0.12f;
                p.leftHand = chest + Vehicle.transform.forward * -0.1f;
                p.rightW = p.leftW = S(OpenEnd + 0.05f, GrabEnd, t);
            }
            else if (Carjack && t < PullEnd)
            {
                float k = S(GrabEnd, PullEnd, t);
                pos = Vector3.Lerp(_grab, _grabBack, k);
                yaw = Mathf.LerpAngle(90f, 150f, k);
                p.lean = Mathf.Lerp(22f, -16f, S(GrabEnd, GrabEnd + 0.25f, t));
                p.twist = -25f * Mathf.Sin(k * Mathf.PI);
                var chest = VictimChest(t);
                p.rightHand = chest + Vehicle.transform.forward * 0.1f;
                p.leftHand = chest - Vehicle.transform.forward * 0.1f;
                p.rightW = p.leftW = 1f - S(GrabEnd + (PullEnd - GrabEnd) * 0.45f, GrabEnd + (PullEnd - GrabEnd) * 0.7f, t);
            }
            else if (t < ClimbEnd)
            {
                float k = Lin(PullEnd, ClimbEnd, t);
                var from = Carjack ? _grabBack : _open;
                float fromYaw = Carjack ? 150f : YawOf(new Vector3(1f, 0f, 0.7f));
                var feetInSeat = new Vector3(_seat.x, 0f, _seat.z);
                // Step to the sill, turning to face forward, then drop into the seat.
                float a = S(0f, 0.45f, k), b = S(0.3f, 1f, k);
                pos = Vector3.Lerp(Vector3.Lerp(from, _sill + new Vector3(-0.32f, 0f, 0f), a), feetInSeat, b);
                yaw = Mathf.LerpAngle(fromYaw, 0f, S(0.1f, 0.65f, k));
                p.sit = S(0.3f, 0.95f, k);
                p.moveSpeed = 1.6f * (1f - a) * a * 4f * (1f - b);
                p.lean = 18f * Mathf.Sin(b * Mathf.PI);
                // Left hand on the roof edge to duck in.
                p.leftHand = L2W(new Vector3(-_hw + 0.08f, Vehicle.Model.height - 0.08f, _seat.z + 0.32f));
                p.leftW = Mathf.Sin(S(0.15f, 0.85f, k) * Mathf.PI) * 0.9f;
            }
            else
            {
                pos = new Vector3(_seat.x, 0f, _seat.z);
                yaw = 0f;
                p.sit = 1f;
                // Reach out for the door's pull and slam it.
                float reach = S(ClimbEnd - 0.05f, ClimbEnd + 0.1f, t) * (1f - S(End - 0.1f, End, t));
                p.leftHand = Vehicle.transform.TransformPoint(Vehicle.DoorPointAt(Vehicle.Model.doorHinge + new Vector3(0.1f, 0.25f, -Vehicle.Model.doorLength * 0.72f), DoorOpen(t)));
                p.leftW = reach;
                p.twist = 12f * reach;
            }
            if (p.sit > 0f)
            {
                // Sitting: the hips go into the seat.
                var hips = Vector3.Lerp(new Vector3(pos.x, PlayerHip, pos.z), _seat, p.sit);
                pos = hips - Vector3.up * PlayerHip;
            }
            p.position = L2W(pos);
            p.rotation = R2W(yaw);
            return p;
        }

        // ================================================================== the driver who gets thrown out

        public struct VictimState
        {
            public Vector3 position;     // root (world): in the seat, it's the seat hip point minus the hip height
            public Quaternion rotation;
            public float sit, down, moveSpeed;
            public bool flinch;          // the moment the door flies open
        }

        /// <summary>Where the evicted driver is at time <paramref name="t"/>. <paramref name="hip"/>: their hip height.</summary>
        public VictimState VictimPose(float t, float hip)
        {
            var v = new VictimState();
            var seated = _seat - Vector3.up * hip;
            var outDoor = new Vector3(-_hw - 0.45f, 0.08f, _seat.z - 0.15f);
            Vector3 pos;
            float yaw;
            if (t < GrabEnd)
            {
                pos = seated;
                yaw = Mathf.LerpAngle(0f, -35f, S(OpenEnd - 0.2f, OpenEnd, t));   // turns to see who's opened the door
                v.sit = 1f;
                v.flinch = t >= OpenEnd - 0.25f;
            }
            else if (t < PullEnd)
            {
                float k = Lin(GrabEnd, PullEnd, t);
                // Out through the door (quadratic curve), then down onto the road.
                if (k < 0.45f)
                {
                    float a = S(0f, 0.45f, k);
                    pos = Vector3.Lerp(seated, outDoor, a) + Vector3.up * (0.18f * Mathf.Sin(a * Mathf.PI));
                    yaw = Mathf.LerpAngle(-35f, 95f, a);
                }
                else
                {
                    float a = S(0.45f, 1f, k);
                    pos = Vector3.Lerp(outDoor, _victimEnd, a) + Vector3.up * (0.12f * Mathf.Sin(a * Mathf.PI));
                    yaw = Mathf.LerpAngle(95f, 70f, a);
                }
                v.sit = 1f - S(0f, 0.4f, k);
                v.down = S(0.5f, 1f, k);
                v.moveSpeed = k < 0.45f ? 1.2f : 0.4f;
            }
            else if (t < VictimUpTime)
            {
                pos = _victimEnd;
                yaw = 70f;
                v.down = 1f;
            }
            else
            {
                pos = _victimEnd;
                float k = S(VictimUpTime, VictimRunTime, t);
                yaw = Mathf.LerpAngle(70f, -120f, k);   // gets up and turns away to run
                v.down = 1f - k;
                v.moveSpeed = k * 2.5f;
            }
            v.position = Fixed(pos);
            v.rotation = _carRot * Yaw(yaw);
            return v;
        }

        /// <summary>The evicted driver's chest (world), where the player's hands grab them.</summary>
        public Vector3 VictimChest(float t)
        {
            var s = VictimPose(t, 0.9f);
            float up = Mathf.Lerp(Mathf.Lerp(1.35f, 0.9f + 0.45f, s.sit), 0.35f, s.down);
            return s.position + Vector3.up * up;
        }

        // ================================================================== camera

        /// <summary>The cinematic camera over the player's shoulder, looking at the door (world).</summary>
        public void Camera(out Vector3 position, out Vector3 lookAt)
        {
            var look = L2W(new Vector3(-_hw + 0.15f, 0.95f, _seat.z + 0.25f));
            var want = L2W(new Vector3(-_hw - 2.9f, 1.7f, _seat.z - 2.5f));
            // Don't put the camera inside a wall.
            var dir = want - look;
            float dist = dir.magnitude, allowed = dist;
            int mask = Physics.DefaultRaycastLayers & ~(1 << CityLayers.Pedestrian) & ~(1 << CityLayers.Corpse);
            foreach (var hit in Physics.SphereCastAll(look, 0.22f, dir / dist, dist, mask, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider == null || hit.rigidbody == Vehicle.Body || hit.distance <= 0f) continue;
                if (CityPlayerDriver.Local != null && hit.collider.transform.IsChildOf(CityPlayerDriver.Local.transform)) continue;
                allowed = Mathf.Min(allowed, hit.distance - 0.1f);
            }
            position = look + dir / dist * Mathf.Max(0.6f, allowed);
            lookAt = look;
        }
    }
}
