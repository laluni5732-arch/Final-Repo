using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Districts
{
    /// <summary>
    /// Passers-by on the sidewalks around the local player. They walk round the blocks, wait at the corners for
    /// the walk signal and cross on the crosswalks, step aside for you, and scatter when guns go off. Each
    /// district dresses its own (suburbanites in the Subs, scavengers in the Slums, suits in Rich). They live only
    /// on this machine (co-op players each see their own crowd).
    /// </summary>
    public class PedestrianSystem : MonoBehaviour
    {
        public static PedestrianSystem Instance { get; private set; }

        public float spawnRadius = 85f, despawnRadius = 115f, minSpawnDistance = 22f;
        public float walkSpeed = 1.35f, crossSpeed = 1.8f, runSpeed = 4.6f;

        enum Act { Walk, Wait, Cross, Flee }

        /// <summary>Health of a passer-by: two or three pistol shots, one to the head, any car faster than a walk.</summary>
        public float pedestrianHealth = 60f;
        /// <summary>Below this speed (m/s) a car just shoves people aside; above it, it runs them down.</summary>
        public float runOverSpeed = 2.5f;

        sealed class Ped : IDamageable
        {
            public PedestrianSystem sys;
            public GameObject go;
            public Transform t;
            public BountyRig rig;
            public ZoneId zone;
            public Vector2Int block;
            public int corner, dir;          // heading for corner (0..3 of the block), dir = +1 / -1 round the block
            public float inset, speed, pace, side, sideGoal;
            public Act act;
            public float timer;
            public Vector3 crossTo;
            public Vector2Int crossBlock;
            public int crossCorner, crossSignal, crossAxis;
            public float health;
            public bool dead;
            public bool IsAlive => go != null && !dead;
            public void TakeDamage(float amount, Vector3 point, Vector3 direction) => sys.Damage(this, amount, point, direction);
        }

        /// <summary>Raised when a pedestrian dies (where, and whether a car did it).</summary>
        public static event System.Action<Vector3, bool> Killed;

        /// <summary>Someone else in the street died (a driver shot at the wheel, a thrown carjack victim): same news as a passer-by.</summary>
        internal static void RaiseKilled(Vector3 at, bool byCar)
        {
            try { Killed?.Invoke(at, byCar); }
            catch (System.Exception e) { Debug.LogException(e); }
        }

        readonly List<Ped> _peds = new List<Ped>();
        readonly Dictionary<Vector2Int, int> _signalAt = new Dictionary<Vector2Int, int>();
        CityTrafficSignals _signals;
        System.Random _rng = new System.Random(1234);
        HeldItemController _watched;
        float _nextSpawn, _nextAvoid, _layoutStamp = -1f;
        Transform _root;

        static readonly Dictionary<ZoneId, int> Density = new Dictionary<ZoneId, int>
        {
            { ZoneId.Downtown, 30 }, { ZoneId.Rich, 26 }, { ZoneId.Slums, 22 }, { ZoneId.Subs, 14 },
        };

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_watched != null) _watched.Fired -= OnLocalFired;
            Clear();
        }

        void OnEnable() => CityZones.LayoutChanged += Clear;
        void OnDisable() => CityZones.LayoutChanged -= Clear;

        void Clear()
        {
            foreach (var p in _peds) if (p.go != null) Destroy(p.go);
            _peds.Clear();
            foreach (var c in Corpse.All.ToArray()) if (c != null) Destroy(c.gameObject);
            _signalAt.Clear();
            _signals = null;
        }

        // ================================================================== alarms

        /// <summary>Something scary happened at <paramref name="at"/> (a shot, an explosion): everyone near runs.</summary>
        public static void Alarm(Vector3 at, float radius = 35f)
        {
            var s = Instance;
            if (s == null) return;
            float r2 = radius * radius;
            foreach (var p in s._peds)
                if (p.go != null && !p.dead && (p.t.position - at).sqrMagnitude < r2) s.Flee(p, at);
        }

        void OnLocalFired()
        {
            var me = CityPlayerSpawner.Player;
            if (me != null) Alarm(me.transform.position, 40f);
        }

        void Flee(Ped p, Vector3 from)
        {
            if (p.act == Act.Cross) { p.timer = 8f; p.speed = runSpeed; return; }   // finish crossing first, fast
            p.act = Act.Flee;
            p.timer = Random.Range(6f, 10f);
            // Run round the block the way that takes them away.
            var a = CornerPoint(p.block, p.corner, p.inset);
            var b = CornerPoint(p.block, (p.corner + 2) % 4, p.inset);
            if ((a - from).sqrMagnitude < (b - from).sqrMagnitude)
            {
                p.dir = -p.dir;
                p.corner = Mod4(p.corner + p.dir);
            }
            p.speed = runSpeed;
        }

        // ================================================================== getting hurt

        /// <summary>A bullet, blade or blast: blood where it hit; they run, or drop dead.</summary>
        void Damage(Ped p, float amount, Vector3 point, Vector3 dir)
        {
            if (p.go == null || p.dead) return;
            // Head shots kill outright.
            float above = point.y - p.t.position.y;
            if (above > 1.42f * p.rig.transform.lossyScale.y) amount *= 3f;
            p.health -= Mathf.Max(0f, amount);
            BloodFX.Spray(point, dir, Mathf.Clamp01(amount / 45f));
            // The wound keeps bleeding: drips as they run, or the body bleeds out.
            Bleeder.For(p.go, p.rig)?.AddWound(point, dir, Mathf.Clamp(amount / 40f, 0.3f, 1f));
            if (p.health > 0f)
            {
                p.rig.Hit();
                if (p.act == Act.Wait || p.act == Act.Walk) { p.act = Act.Walk; p.speed = p.pace; }
                Flee(p, point - dir * 6f);
                Alarm(point, 40f);
                return;
            }
            var push = dir.sqrMagnitude > 0.0001f ? dir.normalized : -p.t.forward;
            Kill(p, push * Mathf.Clamp(1.2f + amount * 0.04f, 1.2f, 6f) + Vector3.up * 0.4f, point, false);
        }

        /// <summary>Turns the person into a ragdoll moving at <paramref name="velocity"/>; the crowd scatters.</summary>
        List<Rigidbody> Kill(Ped p, Vector3 velocity, Vector3 point, bool byCar)
        {
            if (p.go == null || p.dead) return null;
            p.dead = true;
            p.health = 0f;
            _peds.Remove(p);
            var go = p.go;
            go.name = "Dead Pedestrian";
            // The living body's collider and kinematic body go; the limbs take over.
            var cap = go.GetComponent<CapsuleCollider>();
            if (cap != null) { cap.enabled = false; Destroy(cap); }
            var rootBody = go.GetComponent<Rigidbody>();
            if (rootBody != null) Destroy(rootBody);
            List<Rigidbody> bodies = null;
            try { bodies = HumanRagdoll.Make(p.rig, velocity); }
            catch (System.Exception e) { Debug.LogException(e); }
            if (bodies == null)
            {
                // No skeleton to simulate: just lay them down.
                p.rig.Die();
            }
            var corpse = go.AddComponent<Corpse>();
            corpse.bodies = bodies;
            corpse.hips = p.rig.Hips != null ? p.rig.Hips : go.transform;
            var bleeder = Bleeder.For(go, p.rig);
            if (bleeder != null)
            {
                if (byCar) bleeder.AddCarWounds();
                bleeder.Die(corpse);
            }
            Alarm(point, 45f);
            try { Killed?.Invoke(point, byCar); }
            catch (System.Exception e) { Debug.LogException(e); }
            return bodies;
        }

        /// <summary>
        /// Cars don't physically collide with people (<see cref="CityLayers.Pedestrian"/>): every frame, anyone in the
        /// path of a moving car (driven, rolling, or a co-op player's) is hit here instead — knocked flying and
        /// killed, while the car carries on.
        /// </summary>
        void CheckVehicles(float dt)
        {
            if (_peds.Count == 0) return;
            var all = CityVehicle.All;
            for (int vi = 0; vi < all.Count; vi++)
            {
                var v = all[vi];
                if (v == null || v.Model == null || v.State == CityVehicle.Mode.Traffic) continue;
                var vel = v.Velocity;
                vel.y = 0f;
                float sp = vel.magnitude;
                if (sp < 0.8f) continue;
                var tr = v.transform;
                var pos = tr.position;
                float ex = v.Model.HalfWidth + 0.32f, ez = v.Model.HalfLength + 0.32f;
                float ahead = sp * Mathf.Max(dt, 0.016f) * 1.6f;
                float reach = ez + ahead + 1f;
                var inv = Quaternion.Inverse(tr.rotation);
                var lv = inv * vel;
                for (int i = _peds.Count - 1; i >= 0; i--)
                {
                    if (i >= _peds.Count) continue;
                    var p = _peds[i];
                    if (p.go == null || p.dead) continue;
                    var d = p.t.position - pos;
                    if (d.x * d.x + d.z * d.z > reach * reach) continue;
                    var local = inv * d;
                    if (local.y < -1.4f || local.y > 2.2f || Mathf.Abs(local.x) > ex) continue;
                    float front = ez + (lv.z > 0f ? ahead : 0f), back = -ez - (lv.z < 0f ? ahead : 0f);
                    if (local.z > front || local.z < back) continue;
                    if (sp < runOverSpeed)
                    {
                        // Barely rolling: they jump out of the way.
                        float side = local.x >= 0f ? 1f : -1f;
                        var aside = tr.TransformPoint(new Vector3(side * (ex + 0.25f), local.y, local.z));
                        aside.y = Ground(aside);
                        p.t.position = aside;
                        if (p.act != Act.Cross) Flee(p, pos);
                        continue;
                    }
                    RunOver(p, v, vel, sp);
                }
            }
        }

        void RunOver(Ped p, CityVehicle v, Vector3 vel, float sp)
        {
            var tr = v.transform;
            var hitAt = p.t.position + Vector3.up * 0.9f;
            float lift = Mathf.Clamp(1.4f + sp * 0.3f, 1.6f, 9f);
            var sideways = tr.right * (Random.Range(-1f, 1f) * sp * 0.12f);
            var throwVel = vel * Random.Range(1.05f, 1.25f) + Vector3.up * lift + sideways;
            var rig = p.rig;
            // Car health (workstream B hook): a person dents the car a little.
            if (v.State == CityVehicle.Mode.Local) CarDamage.Of(v).Hit(1.5f + sp * 0.12f, hitAt);
            var bodies = Kill(p, throwVel, hitAt, true);
            if (bodies != null && bodies.Count > 0)
            {
                // The bumper takes the legs out from under them: the lower body goes faster and the body tumbles.
                foreach (var rb in bodies)
                {
                    var b = rb.transform;
                    if (b == rig.LShin || b == rig.RShin) rb.linearVelocity += vel * 0.45f;
                    else if (b == rig.LThigh || b == rig.RThigh) rb.linearVelocity += vel * 0.25f;
                    else if (b == rig.Head) rb.linearVelocity -= vel * 0.1f;
                }
                bodies[0].angularVelocity = tr.right * (sp * 0.7f) * (Vector3.Dot(vel, tr.forward) >= 0f ? 1f : -1f) + Random.insideUnitSphere * 2f;
                HumanRagdoll.Ignore(bodies, v.Colliders);
            }
            BloodFX.Impact(hitAt, vel, Mathf.Clamp01(sp / 16f));
            BloodFX.Thud(hitAt, Mathf.Clamp01(sp / 20f));
            // A person barely slows a car down; enough to feel it.
            if (v.Body != null && !v.Body.isKinematic) v.Body.linearVelocity *= Mathf.Lerp(0.9f, 0.97f, Mathf.Clamp01(sp / 25f));
        }

        // ================================================================== geometry

        static int Mod4(int k) => ((k % 4) + 4) % 4;

        /// <summary>Corner k of a block (0 = -x-z, 1 = +x-z, 2 = +x+z, 3 = -x+z), <paramref name="inset"/> in from the road.</summary>
        static Vector3 CornerPoint(Vector2Int b, int k, float inset)
        {
            var r = CityZones.BlockRect(b);
            float x = k == 1 || k == 2 ? r.xMax - inset : r.xMin + inset;
            float z = k >= 2 ? r.yMax - inset : r.yMin + inset;
            return new Vector3(x, 0.2f, z);
        }

        static int CornerOf(int sx, int sz) => sx < 0 ? (sz < 0 ? 0 : 3) : (sz < 0 ? 1 : 2);

        /// <summary>Ground height: on a block (sidewalk) or on the road.</summary>
        static float Ground(Vector3 p)
        {
            var b = CityZones.BlockAt(p);
            var r = CityZones.BlockRect(b);
            return r.Contains(new Vector2(p.x, p.z)) ? 0.2f : 0f;
        }

        void IndexSignals()
        {
            _signalAt.Clear();
            var sys = CityTrafficSystem.Instance;
            _signals = sys != null ? sys.signals : null;
            if (_signals == null || CityZones.Pitch <= 0f) return;
            var o = CityZones.Origin;
            for (int k = 0; k < _signals.signals.Count; k++)
            {
                var c = _signals.signals[k].center;
                _signalAt[new Vector2Int(Mathf.RoundToInt((c.x - o.x) / CityZones.Pitch), Mathf.RoundToInt((c.z - o.y) / CityZones.Pitch))] = k;
            }
        }

        // ================================================================== spawning

        void Update()
        {
            var player = CityPlayerSpawner.Player;
            if (player == null || !CityZones.HasLayout) return;
            if (_signals == null || _signalAt.Count == 0) IndexSignals();

            var held = player.GetComponent<HeldItemController>();
            if (held != _watched)
            {
                if (_watched != null) _watched.Fired -= OnLocalFired;
                _watched = held;
                if (_watched != null) _watched.Fired += OnLocalFired;
            }

            var cam = Camera.main;
            var center = cam != null ? cam.transform.position : player.transform.position;
            float dt = Time.deltaTime;

            // Despawn far ones.
            for (int i = _peds.Count - 1; i >= 0; i--)
            {
                var p = _peds[i];
                if (p.go == null) { _peds.RemoveAt(i); continue; }
                var d = p.t.position - center;
                d.y = 0f;
                if (d.sqrMagnitude > despawnRadius * despawnRadius) { Destroy(p.go); _peds.RemoveAt(i); }
            }

            // Keep the crowd topped up (one new person every few frames, never in plain sight close by).
            int want = Density.TryGetValue(CityZones.ZoneAt(center), out var n) ? n : 20;
            want = Mathf.RoundToInt(want * Mathf.Clamp01(CityGraphics.CrowdDensity));   // Options > Graphics > Crowds
            if (_peds.Count < want && Time.time >= _nextSpawn)
            {
                _nextSpawn = Time.time + 0.12f;
                TrySpawn(center, cam);
            }

            bool avoid = Time.time >= _nextAvoid;
            if (avoid) _nextAvoid = Time.time + 0.2f;
            foreach (var p in _peds) Step(p, dt, avoid, player.transform.position);
            CheckVehicles(dt);
        }

        void TrySpawn(Vector3 center, Camera cam)
        {
            var cb = CityZones.BlockAt(center);
            int reach = Mathf.CeilToInt(spawnRadius / Mathf.Max(1f, CityZones.Pitch));
            for (int attempt = 0; attempt < 6; attempt++)
            {
                var b = new Vector2Int(cb.x + _rng.Next(-reach, reach + 1), cb.y + _rng.Next(-reach, reach + 1));
                if (!CityZones.InGrid(b)) continue;
                float inset = 2.4f + (float)_rng.NextDouble() * 0.9f;
                int k = _rng.Next(4);
                int dir = _rng.Next(2) == 0 ? 1 : -1;
                var a = CornerPoint(b, k, inset);
                var c = CornerPoint(b, Mod4(k + dir), inset);
                var pos = Vector3.Lerp(a, c, (float)_rng.NextDouble());
                var d = pos - center;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist > spawnRadius || dist < minSpawnDistance) continue;
                if (cam != null && dist < 55f)
                {
                    var vp = cam.WorldToViewportPoint(pos + Vector3.up);
                    if (vp.z > 0f && vp.x > -0.1f && vp.x < 1.1f && vp.y > -0.1f && vp.y < 1.1f) continue;   // would pop in on screen
                }
                Spawn(b, Mod4(k + dir), dir, inset, pos);
                return;
            }
        }

        Ped Spawn(Vector2Int block, int corner, int dir, float inset, Vector3 pos, BountyRig body = null)
        {
            if (_root == null)
            {
                _root = new GameObject("Pedestrians").transform;
                _root.SetParent(transform, false);
            }
            var zone = CityZones.ZoneOfBlock(block);
            var go = new GameObject("Pedestrian") { layer = CityLayers.Pedestrian };
            go.transform.SetParent(_root, false);
            go.transform.position = pos;
            BountyRig rig;
            if (body != null)
            {
                // Someone who already exists (a driver thrown out of their car) joins the crowd as they are.
                rig = body;
                rig.transform.SetParent(go.transform, false);
                rig.Root = go.transform;
                rig.Sit = rig.Down = 0f;
            }
            else
            {
                try { rig = HumanFactory.Create(HumanFactory.RandomLook(_rng, zone), go.transform); }
                catch (System.Exception e) { Debug.LogException(e); Destroy(go); return null; }
            }
            var col = go.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.9f, 0f);
            col.height = 1.8f;
            col.radius = 0.28f;
            var kinematic = go.AddComponent<Rigidbody>();   // moved by script: kinematic; bullets hit them, cars run them over (CheckVehicles)
            kinematic.isKinematic = true;
            kinematic.useGravity = false;
            var p = new Ped
            {
                sys = this, go = go, t = go.transform, rig = rig, zone = zone, block = block, corner = corner, dir = dir, inset = inset,
                pace = walkSpeed * (0.82f + (float)_rng.NextDouble() * 0.36f), act = Act.Walk, health = pedestrianHealth,
            };
            p.speed = p.pace;
            go.AddComponent<PedestrianTag>().ped = p;
            var to = CornerPoint(block, corner, inset) - pos;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) go.transform.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
            _peds.Add(p);
            return p;
        }

        /// <summary>A driver bailing out of a car someone just took: they run off down the sidewalk.</summary>
        public static void SpawnFleeing(Vector3 at, Vector3 awayFrom) => Fleeing(at, awayFrom, null);

        /// <summary>
        /// A driver who's just been dragged out of their car and got back up: the same person joins the crowd and
        /// runs. False if there's nowhere for them to go (then the caller removes the body).
        /// </summary>
        public static bool AdoptFleeing(BountyRig body, Vector3 awayFrom)
        {
            if (body == null) return false;
            var root = body.Root != null ? body.Root : body.transform;
            var rot = root.rotation;
            var p = Fleeing(root.position, awayFrom, body);
            if (p == null) return false;
            p.t.rotation = rot;
            return true;
        }

        static Ped Fleeing(Vector3 at, Vector3 awayFrom, BountyRig body)
        {
            var s = Instance;
            if (s == null || !CityZones.HasLayout) return null;
            var b = CityZones.BlockAt(at);
            if (!CityZones.InGrid(b)) return null;
            // Nearest block corner edge to stand on.
            int best = 0;
            float bd = float.MaxValue;
            for (int k = 0; k < 4; k++)
            {
                float d = (CornerPoint(b, k, 2.6f) - at).sqrMagnitude;
                if (d < bd) { bd = d; best = k; }
            }
            var p = s.Spawn(b, best, 1, 2.6f, at, body);
            if (p != null) s.Flee(p, awayFrom);
            return p;
        }

        // ================================================================== walking

        void Step(Ped p, float dt, bool avoid, Vector3 playerPos)
        {
            if (p.go == null) return;
            var pos = p.t.position;
            Vector3 target;
            switch (p.act)
            {
                case Act.Wait:
                {
                    p.rig.MoveSpeed = 0f;
                    p.timer -= dt;
                    var face = p.crossTo - pos;
                    face.y = 0f;
                    if (face.sqrMagnitude > 0.01f) p.t.rotation = Quaternion.Slerp(p.t.rotation, Quaternion.LookRotation(face.normalized, Vector3.up), dt * 4f);
                    if (CanCross(p.crossSignal, p.crossAxis)) { p.act = Act.Cross; p.speed = crossSpeed; }
                    else if (p.timer <= 0f) { p.act = Act.Walk; p.speed = p.pace; }   // gave up waiting
                    return;
                }
                case Act.Cross:
                    target = p.crossTo;
                    break;
                default:
                    target = CornerPoint(p.block, p.corner, p.inset);
                    if (p.act == Act.Flee)
                    {
                        p.timer -= dt;
                        if (p.timer <= 0f) { p.act = Act.Walk; p.speed = p.pace; }
                    }
                    break;
            }

            var to = target - pos;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist < 0.25f)
            {
                Arrive(p);
                return;
            }
            var fwd = to / dist;
            var right = new Vector3(fwd.z, 0f, -fwd.x);

            // Step aside for the player and for people coming the other way.
            if (avoid)
            {
                p.sideGoal = 0f;
                var pp = playerPos - pos;
                pp.y = 0f;
                float ahead = Vector3.Dot(pp, fwd);
                if (ahead > 0f && ahead < 2.2f && Mathf.Abs(Vector3.Dot(pp, right)) < 0.9f) p.sideGoal = Vector3.Dot(pp, right) > 0f ? -0.8f : 0.8f;
                else
                    foreach (var o in _peds)
                    {
                        if (o == p || o.go == null) continue;
                        var d = o.t.position - pos;
                        d.y = 0f;
                        float ah = Vector3.Dot(d, fwd);
                        if (ah > 0f && ah < 1.8f && Mathf.Abs(Vector3.Dot(d, right)) < 0.6f) { p.sideGoal = 0.6f; break; }
                    }
            }
            float oldSide = p.side;
            p.side = Mathf.MoveTowards(p.side, p.sideGoal, dt * 1.2f);

            float step = Mathf.Min(dist, p.speed * dt);
            var next = pos + fwd * step + right * (p.side - oldSide);
            next.y = Ground(next);
            p.t.position = next;
            p.t.rotation = Quaternion.Slerp(p.t.rotation, Quaternion.LookRotation(fwd, Vector3.up), dt * 7f);
            p.rig.MoveSpeed = p.speed;
            p.rig.Down = Mathf.MoveTowards(p.rig.Down, 0f, dt * 2f);
        }

        bool CanCross(int signal, int axis)
        {
            if (_signals == null || signal < 0) return false;
            return _signals.GreenLeft(signal, axis) >= 6f;
        }

        void Arrive(Ped p)
        {
            if (p.act == Act.Cross)
            {
                p.block = p.crossBlock;
                p.corner = Mod4(p.crossCorner + p.dir);
                p.act = Act.Walk;
                p.speed = p.pace;
                p.zone = CityZones.ZoneOfBlock(p.block);
                return;
            }
            int here = p.corner;
            if (p.act == Act.Walk && _rng.NextDouble() < 0.38 && TryCross(p, here)) return;
            if (p.act == Act.Walk && _rng.NextDouble() < 0.05) p.dir = -p.dir;   // changed their mind
            p.corner = Mod4(here + p.dir);
        }

        /// <summary>At a corner: head over a crosswalk to the next block (waiting for the walk signal).</summary>
        bool TryCross(Ped p, int k)
        {
            int sx = k == 1 || k == 2 ? 1 : -1, sz = k >= 2 ? 1 : -1;
            bool alongX = _rng.Next(2) == 0;
            for (int pass = 0; pass < 2; pass++, alongX = !alongX)
            {
                var nb = alongX ? new Vector2Int(p.block.x + sx, p.block.y) : new Vector2Int(p.block.x, p.block.y + sz);
                if (!CityZones.InGrid(nb)) continue;
                // Mostly they stay in their own district.
                if (CityZones.ZoneOfBlock(nb) != p.zone && _rng.NextDouble() < 0.8) continue;
                var inter = new Vector2Int(p.block.x + (sx > 0 ? 1 : 0), p.block.y + (sz > 0 ? 1 : 0));
                if (!_signalAt.TryGetValue(inter, out int sig)) continue;
                int landing = alongX ? CornerOf(-sx, sz) : CornerOf(sx, -sz);
                p.crossBlock = nb;
                p.crossCorner = landing;
                p.crossTo = CornerPoint(nb, landing, p.inset);
                p.crossSignal = sig;
                p.crossAxis = alongX ? 1 : 0;   // walking along X = with the X-axis traffic's green
                // Keep going round the next block the same way they were heading.
                if (CanCross(sig, p.crossAxis)) { p.act = Act.Cross; p.speed = crossSpeed; }
                else { p.act = Act.Wait; p.timer = 45f; }
                return true;
            }
            return false;
        }
    }

    /// <summary>Marks a pedestrian's body (bullets find the person through it; cars are handled by the system).</summary>
    public class PedestrianTag : MonoBehaviour, IDamageable
    {
        internal object ped;
        public bool IsAlive => ped is IDamageable d && d.IsAlive;
        public void TakeDamage(float amount, Vector3 point, Vector3 direction)
        {
            if (ped is IDamageable d && d.IsAlive) d.TakeDamage(amount, point, direction);
            else if (amount > 0f) BloodFX.Spray(point, direction, 0.35f);   // shooting a body
        }
    }
}
