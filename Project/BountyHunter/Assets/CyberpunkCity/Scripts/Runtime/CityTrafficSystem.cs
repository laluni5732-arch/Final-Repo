using System;
using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// Moves everything that drives in the city.
    /// <para>Ground traffic follows the rules of the road: cars keep to their lanes, keep a safe distance
    /// (Intelligent Driver Model), stop at red lights, go through on green, decide on yellow whether they can stop,
    /// don't enter an intersection they can't clear, turn right at some green lights, brake for people and parked
    /// cars in their path (and pull round them), and honk when someone blocks the road. Getting hit by one hurts.</para>
    /// <para>Flying cars, monorail trains and ad barges follow simple wrapping paths (<see cref="AddLane"/> /
    /// <see cref="AddVehicle"/>).</para>
    /// In co-op the host's traffic is the real one; guests run the same simulation and are corrected by the host.
    /// </summary>
    public class CityTrafficSystem : MonoBehaviour
    {
        public static CityTrafficSystem Instance { get; private set; }

        // =====================================================================================
        //  Path vehicles (flying cars, trains, barges)
        // =====================================================================================

        [Serializable]
        public class Lane
        {
            public Vector3 start;
            public Vector3 direction;
            public float length;
        }

        [Serializable]
        public class Vehicle
        {
            public Transform transform;
            public int lane;
            public float offset;
            public float speed;
            public float bobAmplitude;
            public float bobPhase;
        }

        public float speedMultiplier = 1f;
        public List<Lane> lanes = new List<Lane>();
        public List<Vehicle> vehicles = new List<Vehicle>();

        public int AddLane(Vector3 start, Vector3 end)
        {
            var d = end - start;
            lanes.Add(new Lane { start = start, direction = d.normalized, length = d.magnitude });
            return lanes.Count - 1;
        }

        public void AddVehicle(Transform t, int lane, float offset, float speed, float bobAmplitude = 0f)
        {
            var v = new Vehicle
            {
                transform = t, lane = lane, offset = offset, speed = speed,
                bobAmplitude = bobAmplitude, bobPhase = UnityEngine.Random.value * 10f
            };
            vehicles.Add(v);
            Place(v, 0f);
        }

        void Place(Vehicle v, float time)
        {
            if (v.transform == null || v.lane < 0 || v.lane >= lanes.Count) return;
            var lane = lanes[v.lane];
            v.offset = Mathf.Repeat(v.offset, lane.length);
            var pos = lane.start + lane.direction * v.offset;
            if (v.bobAmplitude > 0f) pos.y += Mathf.Sin(time * 1.3f + v.bobPhase) * v.bobAmplitude;
            v.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(lane.direction, Vector3.up));
        }

        // =====================================================================================
        //  Ground traffic: data
        // =====================================================================================

        public sealed class StopLine
        {
            public float s;                 // where the front bumper stops
            public float boxStart, boxEnd;  // the intersection along the lane
            public int signal;
            // Right turn into the crossing road (outer lanes only).
            public int turnLane = -1;
            public float turnStartS, turnEndS, arcLen;
            public Vector3 p0, p1, p2;
        }

        public sealed class RoadLane
        {
            public Vector3 start, dir, right;
            public float length;
            public int axis;                // 0 = along Z, 1 = along X (matches the signal phases)
            public bool outer;
            public int sibling = -1;        // the other lane going the same way
            public readonly List<StopLine> stops = new List<StopLine>();
            public readonly List<GroundCar> cars = new List<GroundCar>();   // sorted by s
            public Vector3 Point(float s) => start + dir * s;
        }

        public sealed class GroundCar
        {
            public int index;
            public CityVehicle vehicle;
            public int lane, homeLane, loops;
            public float s, v, homeS, vPref, accel, decel, halfLen, halfWidth;
            public float acc;
            public bool inTraffic = true;
            // turning (while s < turnEndS the car follows the curve)
            public int turnFrom = -1;
            public float turnEndS, turnLen;
            public Vector3 tp0, tp1, tp2;
            // lane change (shift goes 1 → 0)
            public int shiftFrom = -1;
            public float shift;
            // plan for the next stop line
            public int planLane = -1, planStop = -1;
            public bool planTurn;
            public float blocked, honkAt;
            public bool blockedByObstacle;
            public Vector3 pos, fwd;
            // Where the car's transform was last put (writing an unchanged transform still costs a renderer update).
            public Vector3 shownPos, shownFwd;
        }

        public readonly List<RoadLane> roadLanes = new List<RoadLane>();
        public readonly List<GroundCar> cars = new List<GroundCar>();
        public CityTrafficSignals signals;

        [Header("Ground traffic")]
        [Tooltip("Cars only look out for people and parked cars within this distance of a player (the rest of the city just flows).")]
        public float awarenessRange = 220f;
        public float hitDamageMin = 5f, hitDamageMax = 22f;

        const float S0 = 2.2f, Headway = 1.15f, TurnSpeed = 5.2f;

        // =====================================================================================
        //  Building (called by the generator)
        // =====================================================================================

        public int AddRoadLane(Vector3 start, Vector3 end, int axis, bool outer)
        {
            var d = end - start;
            var lane = new RoadLane { start = start, dir = d.normalized, length = d.magnitude, axis = axis, outer = outer };
            lane.right = Vector3.Cross(Vector3.up, lane.dir);
            roadLanes.Add(lane);
            return roadLanes.Count - 1;
        }

        /// <summary>An intersection the lane crosses (box = where it enters / leaves it along the lane).</summary>
        public void AddStop(int lane, float boxStart, float boxEnd, int signal, float stopBack = 4.6f)
        {
            var l = roadLanes[lane];
            l.stops.Add(new StopLine { s = boxStart - stopBack, boxStart = boxStart, boxEnd = boxEnd, signal = signal });
            l.stops.Sort((a, b) => a.s.CompareTo(b.s));
        }

        /// <summary>Links lanes going the same way and works out the right turns. Call once after adding lanes.</summary>
        public void FinishLanes()
        {
            for (int a = 0; a < roadLanes.Count; a++)
            {
                var A = roadLanes[a];
                for (int b = 0; b < roadLanes.Count; b++)
                {
                    if (a == b) continue;
                    var B = roadLanes[b];
                    if (Vector3.Dot(A.dir, B.dir) < 0.99f) continue;
                    float lat = Vector3.Dot(B.start - A.start, A.right);
                    if (Mathf.Abs(lat) > 0.8f && Mathf.Abs(lat) < 5f) { A.sibling = b; break; }
                }
            }
            for (int a = 0; a < roadLanes.Count; a++)
            {
                var A = roadLanes[a];
                if (!A.outer) continue;
                foreach (var st in A.stops)
                {
                    for (int b = 0; b < roadLanes.Count; b++)
                    {
                        var B = roadLanes[b];
                        if (!B.outer || Vector3.Dot(B.dir, A.right) < 0.99f) continue;
                        // Where the two lane lines cross.
                        if (!LineCross(A.start, A.dir, B.start, B.dir, out float sa, out float sb)) continue;
                        if (sa < st.boxStart - 0.5f || sa > st.boxEnd + 0.5f || sb < 8f || sb > B.length - 20f) continue;
                        var p1 = A.Point(sa);
                        st.p1 = p1;
                        st.p0 = p1 - A.dir * 5.5f;
                        st.p2 = p1 + B.dir * 5.5f;
                        st.turnLane = b;
                        st.turnStartS = sa - 5.5f;
                        st.turnEndS = sb + 5.5f;
                        float len = 0f;
                        var prev = st.p0;
                        for (int k = 1; k <= 16; k++)
                        {
                            var p = Bezier(st.p0, st.p1, st.p2, k / 16f);
                            len += Vector3.Distance(prev, p);
                            prev = p;
                        }
                        st.arcLen = len;
                        break;
                    }
                }
            }
        }

        static bool LineCross(Vector3 a, Vector3 da, Vector3 b, Vector3 db, out float sa, out float sb)
        {
            float den = da.x * db.z - da.z * db.x;
            sa = sb = 0f;
            if (Mathf.Abs(den) < 1e-4f) return false;
            var d = b - a;
            sa = (d.x * db.z - d.z * db.x) / den;
            sb = (d.x * da.z - d.z * da.x) / den;
            return true;
        }

        static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
        {
            float u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
        }

        static Vector3 BezierTangent(Vector3 a, Vector3 b, Vector3 c, float t) => 2f * (1f - t) * (b - a) + 2f * t * (c - b);

        public GroundCar AddCar(CityVehicle v, int lane, float s, float vPref, float accel)
        {
            var c = new GroundCar
            {
                index = cars.Count, vehicle = v, lane = lane, homeLane = lane, s = s, homeS = s, v = vPref * 0.8f,
                vPref = vPref, accel = accel, decel = 3f,
                halfLen = v.Model.HalfLength, halfWidth = v.Model.HalfWidth,
            };
            v.NetIndex = c.index;
            v.TrafficCar = c;
            v.Velocity = roadLanes[lane].dir * c.v;
            cars.Add(c);
            roadLanes[lane].cars.Add(c);
            c.shownPos = new Vector3(float.NaN, 0f, 0f);   // always put the model there
            PlaceCar(c, 0f);
            return c;
        }

        // =====================================================================================
        //  Leaving / joining the traffic
        // =====================================================================================

        public void Detach(CityVehicle v)
        {
            var c = v != null ? v.TrafficCar : null;
            if (c == null || !c.inTraffic) return;
            roadLanes[c.lane].cars.Remove(c);
            c.inTraffic = false;
            c.turnFrom = -1;
            c.shiftFrom = -1;
            v.Velocity = c.fwd * c.v;
        }

        public void Attach(CityVehicle v, int lane, float s)
        {
            var c = v != null ? v.TrafficCar : null;
            if (c == null || lane < 0 || lane >= roadLanes.Count) return;
            if (c.inTraffic) roadLanes[c.lane].cars.Remove(c);
            c.lane = lane;
            c.s = Mathf.Repeat(s, roadLanes[lane].length);
            c.v = 0f;
            c.turnFrom = -1;
            c.shiftFrom = -1;
            c.planStop = -1;
            c.blocked = 0f;
            c.inTraffic = true;
            roadLanes[lane].cars.Add(c);
            v.EnterTraffic();
            c.shownPos = new Vector3(float.NaN, 0f, 0f);   // always put the model there
            PlaceCar(c, 0f);
        }

        /// <summary>A lane position that nobody can see right now (for putting a car back into the traffic).</summary>
        public bool FindHiddenSpot(List<Vector3> people, float minDistance, out int lane, out float s)
        {
            lane = -1; s = 0f;
            if (roadLanes.Count == 0) return false;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                int l = UnityEngine.Random.Range(0, roadLanes.Count);
                var L = roadLanes[l];
                float ss = UnityEngine.Random.Range(0f, L.length);
                var p = L.Point(ss);
                bool ok = true;
                foreach (var q in people) if ((q - p).sqrMagnitude < minDistance * minDistance) { ok = false; break; }
                if (!ok) continue;
                foreach (var c in L.cars) if (Mathf.Abs(c.s - ss) < 12f) { ok = false; break; }
                if (!ok) continue;
                lane = l; s = ss;
                return true;
            }
            return false;
        }

        // =====================================================================================
        //  Simulation
        // =====================================================================================

        struct Obstacle { public Vector3 pos, fwd, right, vel; public float halfLen, halfWid; public bool person; }

        readonly List<Vector3> _people = new List<Vector3>();
        readonly List<Obstacle> _obstacles = new List<Obstacle>();
        readonly List<GroundCar> _turning = new List<GroundCar>();
        float _hitCooldown;
        static AudioClip _hornClip;

        void OnEnable() => Instance = this;
        void OnDisable() { if (Instance == this) Instance = null; }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (Instance == this) CityNet.Clock += dt;

            float pdt = dt * speedMultiplier;
            float t = Time.time;
            for (int i = 0; i < vehicles.Count; i++)
            {
                var v = vehicles[i];
                v.offset += v.speed * pdt;
                Place(v, t);
            }

            if (cars.Count == 0) return;
            // Big frame hitches are integrated in steps so queues stay stable.
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / 0.034f), 1, 3);
            GatherObstacles();
            for (int k = 0; k < steps; k++) Step(dt / steps);
            Present(dt);
            CheckHits();
            Recycle(dt);
        }

        float _recycleTimer;

        /// <summary>
        /// Offline / host: cars left standing where nobody is around go back into the traffic (out of sight), so
        /// the streets don't empty out over a long session. Co-op tells the guests (<see cref="CityNet.VehicleRecycled"/>).
        /// </summary>
        void Recycle(float dt)
        {
            if (!CityNet.Authority || (_recycleTimer -= dt) > 0f) return;
            _recycleTimer = 2f;
            foreach (var c in cars)
            {
                var v = c.vehicle;
                if (c.inTraffic || v == null || v.Driven || v.HasPassengers || v.RequestPending) continue;
                bool lost = v.transform.position.y < -40f;
                if (!lost && (v.IdleTime < 30f || NearPeople(v.transform.position, 260f))) continue;
                if (!FindHiddenSpot(_people, 260f, out int lane, out float s)) continue;
                CityVehicles.ReturnToTraffic(v, lane, s);
                CityNet.VehicleRecycled?.Invoke(v, lane, s);
            }
        }

        void GatherObstacles()
        {
            CityNet.PeoplePositions(_people);
            _obstacles.Clear();
            var localDriver = CityPlayerDriver.LocalVehicle;
            var local = CityPlayerController.Active;
            foreach (var p in _people)
            {
                if (localDriver != null && local != null && (p - local.transform.position).sqrMagnitude < 0.01f) continue;
                _obstacles.Add(new Obstacle { pos = p, person = true, halfLen = 0.45f, halfWid = 0.45f });
            }
            foreach (var v in CityVehicle.All)
            {
                if (v == null || v.State == CityVehicle.Mode.Traffic || v.Model == null) continue;
                var tr = v.transform;
                _obstacles.Add(new Obstacle
                {
                    pos = tr.position, fwd = tr.forward, right = tr.right, vel = v.Velocity,
                    halfLen = v.Model.HalfLength, halfWid = v.Model.HalfWidth,
                });
            }
        }

        bool NearPeople(Vector3 p, float range)
        {
            float r2 = range * range;
            foreach (var q in _people) if ((q - p).sqrMagnitude < r2) return true;
            return false;
        }

        void Step(float dt)
        {
            // Keep every lane sorted front-to-back (insertion sort: it's nearly sorted every frame).
            foreach (var L in roadLanes)
            {
                var list = L.cars;
                for (int i = 1; i < list.Count; i++)
                {
                    var c = list[i];
                    int j = i - 1;
                    while (j >= 0 && list[j].s > c.s) { list[j + 1] = list[j]; j--; }
                    list[j + 1] = c;
                }
            }

            // Cars in the middle of a turn still block the lane they're leaving until they've swung out of it.
            _turning.Clear();
            foreach (var c in cars) if (c.inTraffic && c.turnFrom >= 0) _turning.Add(c);

            // Accelerations from the current state.
            foreach (var L in roadLanes)
            {
                int n = L.cars.Count;
                for (int k = 0; k < n; k++)
                {
                    var c = L.cars[k];
                    GroundCar leader = null;
                    float leaderS = 0f;
                    if (k + 1 < n) { leader = L.cars[k + 1]; leaderS = leader.s; }
                    else if (n > 1) { leader = L.cars[0]; leaderS = leader.s + L.length; }
                    c.acc = Accel(c, L, leader, leaderS);
                }
            }

            // Integrate.
            for (int i = 0; i < cars.Count; i++)
            {
                var c = cars[i];
                if (!c.inTraffic) continue;
                c.v = Mathf.Max(0f, c.v + c.acc * dt);
                c.s += c.v * dt;
                var L = roadLanes[c.lane];

                if (c.v < 0.3f && c.blockedByObstacle) c.blocked += dt; else if (c.v > 2f) c.blocked = 0f;
                if (c.shiftFrom >= 0) { c.shift -= dt / 2.6f; if (c.shift <= 0f) { c.shift = 0f; c.shiftFrom = -1; } }
                if (c.turnFrom >= 0 && c.s >= c.turnEndS) c.turnFrom = -1;

                // Start a planned right turn.
                if (c.planTurn && c.planLane == c.lane && c.planStop >= 0 && c.planStop < L.stops.Count && c.turnFrom < 0)
                {
                    var st = L.stops[c.planStop];
                    if (c.s >= st.turnStartS && st.turnLane >= 0)
                    {
                        float over = c.s - st.turnStartS;
                        L.cars.Remove(c);
                        c.turnFrom = c.lane;
                        c.lane = st.turnLane;
                        c.tp0 = st.p0; c.tp1 = st.p1; c.tp2 = st.p2;
                        c.turnLen = st.arcLen;
                        c.turnEndS = st.turnEndS;
                        c.s = st.turnEndS - st.arcLen + over;
                        c.shiftFrom = -1;
                        c.planTurn = false;
                        c.planStop = -1;
                        roadLanes[c.lane].cars.Add(c);
                        L = roadLanes[c.lane];
                    }
                }

                // Pull round something blocking the lane.
                if (c.blocked > 2.6f && c.turnFrom < 0 && c.shiftFrom < 0 && L.sibling >= 0 && SiblingClear(c, roadLanes[L.sibling]))
                {
                    L.cars.Remove(c);
                    c.shiftFrom = c.lane;
                    c.shift = 1f;
                    c.lane = L.sibling;
                    c.blocked = 0f;
                    c.planStop = -1;
                    roadLanes[c.lane].cars.Add(c);
                    L = roadLanes[c.lane];
                }

                if (c.turnFrom < 0 && c.s >= L.length) { c.s -= L.length; c.loops++; c.planStop = -1; }
            }
        }

        bool SiblingClear(GroundCar c, RoadLane other)
        {
            foreach (var o in other.cars)
            {
                float d = o.s - c.s;
                if (d > other.length * 0.5f) d -= other.length; else if (d < -other.length * 0.5f) d += other.length;
                if (d > -14f && d < 10f) return false;
            }
            // Don't swerve into someone standing there either.
            var p = other.Point(c.s);
            foreach (var ob in _obstacles)
            {
                var rel = ob.pos - p;
                if (Mathf.Abs(Vector3.Dot(rel, other.dir)) < 9f && Mathf.Abs(Vector3.Dot(rel, other.right)) < 2.2f) return false;
            }
            return true;
        }

        float Follow(GroundCar c, float gap, float vLead, float vDesired)
        {
            float v = c.v, dv = v - vLead;
            float sStar = S0 + Mathf.Max(0f, v * Headway + v * dv / (2f * Mathf.Sqrt(c.accel * c.decel)));
            gap = Mathf.Max(gap, 0.05f);
            float r = sStar / gap;
            return c.accel * (1f - Mathf.Pow(v / Mathf.Max(0.5f, vDesired), 4f) - r * r);
        }

        float Accel(GroundCar c, RoadLane L, GroundCar leader, float leaderS)
        {
            float front = c.s + c.halfLen;
            // A right turn planned at a stop line we've already crossed (we're in the intersection, heading for the corner).
            bool turnPending = c.planTurn && c.planLane == c.lane && c.planStop >= 0 && c.planStop < L.stops.Count &&
                               c.s < L.stops[c.planStop].turnStartS && front > L.stops[c.planStop].s - 0.3f;
            float vDesired = (c.turnFrom >= 0 && c.s < c.turnEndS) || turnPending ? TurnSpeed : c.vPref;
            float a = c.accel * (1f - Mathf.Pow(c.v / vDesired, 4f));

            if (leader != null)
            {
                float gap = leaderS - leader.halfLen - front;
                a = Mathf.Min(a, Follow(c, gap, leader.v, vDesired));
            }
            for (int i = 0; i < _turning.Count; i++)
            {
                var t = _turning[i];
                if (t == c || roadLanes[t.turnFrom] != L) continue;
                var rel = t.pos - L.start;
                float sd = Vector3.Dot(rel, L.dir);
                if (sd <= c.s || Mathf.Abs(Vector3.Dot(rel, L.right)) > 2.6f) continue;
                a = Mathf.Min(a, Follow(c, sd - t.halfLen - front, Mathf.Max(0f, Vector3.Dot(t.fwd, L.dir)) * t.v, vDesired));
            }

            // Next stop line ahead (the first one the front hasn't crossed).
            int si = -1;
            for (int k = 0; k < L.stops.Count; k++) if (L.stops[k].s > front - 0.3f) { si = k; break; }
            if (si >= 0)
            {
                var st = L.stops[si];
                float dist = st.s - front;
                if (!turnPending && (c.planLane != c.lane || c.planStop != si))
                {
                    c.planLane = c.lane;
                    c.planStop = si;
                    c.planTurn = L.outer && st.turnLane >= 0 && Hash01(c.index, c.lane, si, c.loops) < 0.24f;
                }
                if (dist < 80f)
                {
                    var light = signals != null ? signals.State(st.signal, L.axis) : CityTrafficSignals.Light.Green;
                    bool stop = false;
                    if (light == CityTrafficSignals.Light.Red) stop = true;
                    else if (light == CityTrafficSignals.Light.Yellow) stop = dist > c.v * c.v / (2f * 4.2f) - 0.5f;
                    else if (leader != null)
                    {
                        // Don't block the box: wait at the line if the far side is jammed.
                        float leaderRear = leaderS - leader.halfLen;
                        if (leaderRear > st.s && leaderRear < st.boxEnd + c.halfLen * 2f + 1.5f && leader.v < 2.5f && dist > 0.3f && dist < 30f) stop = true;
                    }
                    if (!stop && c.planTurn && c.planStop == si && c.planLane == c.lane)
                    {
                        // Slow for the corner; skip the turn if the road we turn into is backed up.
                        if (dist < 30f) a = Mathf.Min(a, c.accel * (1f - Mathf.Pow(c.v / TurnSpeed, 4f)));
                        if (dist < 12f && !TurnClear(st)) c.planTurn = false;
                    }
                    // Stop with the bumper just behind the stop bar (the follow gap would otherwise leave S0 metres).
                    if (stop) a = Mathf.Min(a, Follow(c, dist + S0 - 0.6f, 0f, vDesired));
                }
            }

            // People and parked / crashed cars in the way (only where someone could see it).
            c.blockedByObstacle = false;
            if (_obstacles.Count > 0 && NearPeople(c.pos, awarenessRange)) a = Mathf.Min(a, ObstacleAccel(c, vDesired, a));

            return Mathf.Clamp(a, -9f, c.accel);
        }

        bool TurnClear(StopLine st)
        {
            var B = roadLanes[st.turnLane];
            float from = st.turnEndS - st.arcLen - 3f, to = st.turnEndS + 9f;
            foreach (var o in B.cars) if (o.s - o.halfLen < to && o.s + o.halfLen > from) return false;
            return true;
        }

        float ObstacleAccel(GroundCar c, float vDesired, float a)
        {
            var cf = c.fwd;
            if (cf.sqrMagnitude < 0.5f) return a;
            var cr = new Vector3(cf.z, 0f, -cf.x);
            foreach (var o in _obstacles)
            {
                var rel = o.pos - c.pos;
                if (Mathf.Abs(rel.y) > 2.5f) continue;
                rel.y = 0f;
                float along = Vector3.Dot(rel, cf);
                if (along < 0f || along > 34f) continue;
                float lat = Vector3.Dot(rel, cr);
                float across = o.person ? o.halfWid : Mathf.Abs(Vector3.Dot(o.right, cr)) * o.halfWid + Mathf.Abs(Vector3.Dot(o.fwd, cr)) * o.halfLen;
                if (Mathf.Abs(lat) > c.halfWidth + across + 0.35f) continue;
                float ext = o.person ? o.halfLen : Mathf.Abs(Vector3.Dot(o.fwd, cf)) * o.halfLen + Mathf.Abs(Vector3.Dot(o.right, cf)) * o.halfWid;
                float gap = along - c.halfLen - ext - (o.person ? 1.2f : 0.3f);
                float vLead = Mathf.Max(0f, Vector3.Dot(o.vel, cf));
                a = Mathf.Min(a, Follow(c, gap, vLead, vDesired));
                if (gap < 10f && vLead < 0.5f)
                {
                    c.blockedByObstacle = true;
                    if (o.person && c.v < 0.5f && Time.time > c.honkAt && c.blocked > 1.5f) Honk(c);
                }
            }
            return a;
        }

        static float Hash01(int a, int b, int c, int d)
        {
            unchecked
            {
                uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ (uint)(c * 83492791) ^ (uint)(d * 2654435761u);
                h ^= h >> 13; h *= 1274126177u; h ^= h >> 16;
                return (h & 0xFFFF) / 65535f;
            }
        }

        void Honk(GroundCar c)
        {
            c.honkAt = Time.time + UnityEngine.Random.Range(4f, 9f);
            var cam = Camera.main;
            if (cam == null || (cam.transform.position - c.pos).sqrMagnitude > 70f * 70f) return;
            if (_hornClip == null)
            {
                const int rate = 22050;
                int n = rate * 2 / 5;
                var data = new float[n];
                for (int i = 0; i < n; i++)
                {
                    float tt = i / (float)rate;
                    float env = Mathf.Clamp01(tt * 40f) * Mathf.Clamp01((n - i) / (rate * 0.03f));
                    data[i] = Mathf.Clamp((Mathf.Sin(2f * Mathf.PI * 380f * tt) + Mathf.Sin(2f * Mathf.PI * 476f * tt)) * 0.8f, -0.55f, 0.55f) * env;
                }
                _hornClip = AudioClip.Create("Traffic Horn", n, 1, rate, false);
                _hornClip.SetData(data, 0);
            }
            AudioSource.PlayClipAtPoint(_hornClip, c.pos + Vector3.up, 0.6f);
        }

        // =====================================================================================
        //  Presentation
        // =====================================================================================

        /// <summary>Cars farther than this from the camera move their model only every few frames (they're specks).</summary>
        const float FarCarDistance = 240f;
        const float CollideOff = 260f, CollideOn = 230f;
        /// <summary>Traffic far from every player drops its colliders (see <see cref="CityVehicle.SetDistantTraffic"/>).</summary>
        public static bool CullDistantColliders = true;

        float NearestPersonSqr(Vector3 p, Vector3 camPos)
        {
            float best = (p - camPos).sqrMagnitude;
            for (int k = 0; k < _people.Count; k++) best = Mathf.Min(best, (p - _people[k]).sqrMagnitude);
            return best;
        }
        const int FarCarEvery = 3;

        void PlaceCar(GroundCar c, float dt, bool writeTransform = true)
        {
            var L = roadLanes[c.lane];
            Vector3 pos, fwd;
            if (c.turnFrom >= 0 && c.s < c.turnEndS)
            {
                float u = Mathf.Clamp01(1f - (c.turnEndS - c.s) / Mathf.Max(0.1f, c.turnLen));
                pos = Bezier(c.tp0, c.tp1, c.tp2, u);
                fwd = BezierTangent(c.tp0, c.tp1, c.tp2, u).normalized;
            }
            else
            {
                pos = L.Point(Mathf.Repeat(c.s, L.length));
                fwd = L.dir;
            }
            if (c.shiftFrom >= 0)
            {
                var O = roadLanes[c.shiftFrom];
                float lat = Vector3.Dot(O.start - L.start, L.right);
                float e = c.shift * c.shift * (3f - 2f * c.shift);
                pos += L.right * (lat * e);
                float de = 6f * c.shift * (1f - c.shift);                        // d(ease)/d(shift)
                float latVel = -lat * de / 2.6f;
                fwd = (L.dir * Mathf.Max(c.v, 2f) + L.right * latVel).normalized;
            }
            c.pos = pos;
            c.fwd = fwd;
            if (c.vehicle != null)
            {
                c.vehicle.Velocity = fwd * c.v;
                // Stopped cars (at lights, in queues) keep their transform untouched.
                if (writeTransform && (pos != c.shownPos || fwd != c.shownFwd))
                {
                    c.shownPos = pos;
                    c.shownFwd = fwd;
                    c.vehicle.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd, Vector3.up));
                }
            }
        }

        void Present(float dt)
        {
            var cam = Camera.main;
            var camPos = cam != null ? cam.transform.position : Vector3.zero;
            int frame = Time.frameCount;
            // Taking colliders out of the physics scene costs ~0.1 ms a car: after a teleport hundreds go at once, so
            // only a few per frame (cars coming near get theirs back straight away).
            int dropBudget = 6;
            for (int i = 0; i < cars.Count; i++)
            {
                var c = cars[i];
                if (!c.inTraffic) continue;
                bool far = (c.pos - camPos).sqrMagnitude > FarCarDistance * FarCarDistance;
                PlaceCar(c, dt, !far || (i + frame) % FarCarEvery == 0);
                var veh = c.vehicle;
                if (veh == null) continue;
                // Colliders only near a player (with some slack so they don't flip at the edge).
                if (!CullDistantColliders) { if (veh.DistantTraffic) veh.SetDistantTraffic(false); }
                else if (((i + frame) & 7) == 0)
                {
                    float near = NearestPersonSqr(c.pos, camPos);
                    if (veh.DistantTraffic) { if (near < CollideOn * CollideOn) veh.SetDistantTraffic(false); }
                    else if (near > CollideOff * CollideOff && dropBudget > 0) { dropBudget--; veh.SetDistantTraffic(true); }
                }
                veh.SetBraking(c.acc < -1.2f || c.v < 0.4f);
                if ((c.pos - camPos).sqrMagnitude < 90f * 90f)
                {
                    float steer = 0f;
                    if (c.turnFrom >= 0) steer = 24f;
                    else if (c.shiftFrom >= 0) steer = -6f * Mathf.Sign(Vector3.Dot(roadLanes[c.shiftFrom].start - roadLanes[c.lane].start, roadLanes[c.lane].right));
                    veh.AnimateWheels(c.v, steer, dt);
                }
            }
        }

        // =====================================================================================
        //  Getting run over
        // =====================================================================================

        void CheckHits()
        {
            var pc = CityPlayerController.Active;
            if (pc == null || CityPlayerDriver.LocalVehicle != null || Time.time < _hitCooldown) return;
            var health = pc.GetComponent<GameHUD.PlayerHealth>();
            if (health != null && !health.IsAlive) return;
            var pp = pc.transform.position;
            foreach (var c in cars)
            {
                if (!c.inTraffic || (c.pos - pp).sqrMagnitude > 64f) continue;
                if (TryHit(pc, health, pp, c.pos, Quaternion.LookRotation(c.fwd, Vector3.up), c.halfLen, c.halfWidth, c.fwd * c.v))
                {
                    c.v *= 0.5f;
                    return;
                }
            }
            foreach (var v in CityVehicle.All)
            {
                if (v == null || v.State == CityVehicle.Mode.Traffic || v.DrivenLocally || v.Model == null) continue;
                var tr = v.transform;
                if ((tr.position - pp).sqrMagnitude > 64f) continue;
                if (TryHit(pc, health, pp, tr.position, tr.rotation, v.Model.HalfLength, v.Model.HalfWidth, v.Velocity)) return;
            }
        }

        bool TryHit(CityPlayerController pc, GameHUD.PlayerHealth health, Vector3 pp, Vector3 carPos, Quaternion carRot, float halfLen, float halfWid, Vector3 vel)
        {
            var local = Quaternion.Inverse(carRot) * (pp - carPos);
            if (Mathf.Abs(local.x) > halfWid + 0.4f || Mathf.Abs(local.z) > halfLen + 0.4f || local.y < -0.6f || local.y > 1.7f) return false;
            var rel = vel;
            rel.y = 0f;
            float speed = rel.magnitude;
            if (speed < 2.2f) return false;
            // Only the side of the car that's moving into you hurts.
            var toPlayer = (pp - carPos); toPlayer.y = 0f;
            if (Vector3.Dot(rel, toPlayer) < 0f) return false;
            float dmg = Mathf.Clamp(3f + speed * 1.25f, hitDamageMin, hitDamageMax);
            var side = carRot * Vector3.right * (local.x >= 0f ? 1f : -1f);
            var throwVel = rel * 0.7f + side * 3.5f + Vector3.up * (2.5f + speed * 0.15f);
            // Before the damage: a hit that kills already knows it was a car (the body is thrown, not dropped).
            try { PlayerRunOver?.Invoke(throwVel, speed); }
            catch (Exception e) { Debug.LogException(e); }
            if (health != null) health.TakeDamage(dmg, pp + Vector3.up, rel.normalized);
            pc.AddImpulse(throwVel);
            _hitCooldown = Time.time + 0.9f;
            return true;
        }

        /// <summary>
        /// The local player was hit by a car on foot: which way the hit throws them, and the car's speed (m/s).
        /// Hard hits knock them down (Districts' PlayerRagdoll).
        /// </summary>
        public static event Action<Vector3, float> PlayerRunOver;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRunOver() => PlayerRunOver = null;

        // =====================================================================================
        //  Co-op
        // =====================================================================================

        public struct NetCar
        {
            public ushort lane;
            public float s, v;
            public byte flags;      // 1 = turning (aux = lane it turned from), 2 = changing lanes (aux = previous lane, auxT = progress)
            public ushort aux;
            public byte auxT;
        }

        /// <summary>Host: one car's state (false if it isn't in the traffic).</summary>
        public bool ReadNet(int index, out NetCar n)
        {
            n = default;
            if (index < 0 || index >= cars.Count) return false;
            var c = cars[index];
            if (!c.inTraffic) return false;
            n.lane = (ushort)c.lane;
            n.s = c.s;
            n.v = c.v;
            if (c.turnFrom >= 0) { n.flags |= 1; n.aux = (ushort)c.turnFrom; }
            else if (c.shiftFrom >= 0) { n.flags |= 2; n.aux = (ushort)c.shiftFrom; n.auxT = (byte)Mathf.RoundToInt(c.shift * 255f); }
            return true;
        }

        /// <summary>Guest: the host's state for one car, <paramref name="age"/> seconds old.</summary>
        public void ApplyNet(int index, NetCar n, float age)
        {
            if (index < 0 || index >= cars.Count || n.lane >= roadLanes.Count) return;
            var c = cars[index];
            if (!c.inTraffic) return;
            var L = roadLanes[n.lane];
            float target = n.s + n.v * Mathf.Clamp(age, 0f, 0.5f);
            bool turning = (n.flags & 1) != 0, shifting = (n.flags & 2) != 0;
            bool sameShape = c.lane == n.lane && (c.turnFrom >= 0) == turning && (c.shiftFrom >= 0) == shifting;
            if (sameShape && !turning)
            {
                float diff = target - c.s;
                if (diff > L.length * 0.5f) diff -= L.length; else if (diff < -L.length * 0.5f) diff += L.length;
                if (Mathf.Abs(diff) < 7f)
                {
                    c.s += diff * 0.35f;
                    c.v = Mathf.Lerp(c.v, n.v, 0.5f);
                    if (shifting) c.shift = Mathf.Lerp(c.shift, n.auxT / 255f, 0.5f);
                    return;
                }
            }
            if (sameShape && turning && Mathf.Abs(target - c.s) < 5f) { c.s += (target - c.s) * 0.35f; c.v = Mathf.Lerp(c.v, n.v, 0.5f); return; }

            // Different lane / manoeuvre (or too far off): take the host's state as is.
            if (c.lane != n.lane) { roadLanes[c.lane].cars.Remove(c); L.cars.Add(c); }
            c.lane = n.lane;
            c.s = target;
            c.v = n.v;
            c.turnFrom = -1;
            c.shiftFrom = -1;
            c.planStop = -1;
            if (turning && n.aux < roadLanes.Count)
            {
                foreach (var st in roadLanes[n.aux].stops)
                    if (st.turnLane == n.lane && target <= st.turnEndS + 0.5f && target >= st.turnEndS - st.arcLen - 1f)
                    {
                        c.turnFrom = n.aux;
                        c.tp0 = st.p0; c.tp1 = st.p1; c.tp2 = st.p2;
                        c.turnLen = st.arcLen;
                        c.turnEndS = st.turnEndS;
                        break;
                    }
            }
            else if (shifting && n.aux < roadLanes.Count)
            {
                c.shiftFrom = n.aux;
                c.shift = n.auxT / 255f;
            }
            c.shownPos = new Vector3(float.NaN, 0f, 0f);   // always put the model there
            PlaceCar(c, 0f);
        }
    }
}
