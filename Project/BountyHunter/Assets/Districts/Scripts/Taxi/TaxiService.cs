using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Districts
{
    public enum TaxiPhase { None, EnRoute, Waiting, Riding, Arrived, Leaving }

    /// <summary>A place a cab can take you (from the Taxi app).</summary>
    public struct TaxiDestination
    {
        public string name;
        public Vector3 position;
        /// <summary>The free ride: costs nothing, always goes to the Central Taxi Stand.</summary>
        public bool free;
    }

    /// <summary>
    /// AUTOCAB, the city's driverless taxis. Call one from the Taxi app on your armband (or at the Central Taxi Stand):
    /// it drives up the street to you, you get in the back, and it drives you through the city streets to where you
    /// asked, turning at the junctions and slowing for cars and people in its way. Rides are paid from your bank
    /// when you get in (<see cref="BaseFare"/> + <see cref="FarePerKm"/> a kilometre). No money? The free ride
    /// always works, but it only goes to one place: the <see cref="StandName"/> in Downtown.
    /// Skip the ride from the app (fade to the destination), or get out any time with the usual exit key.
    /// </summary>
    public sealed class TaxiService : MonoBehaviour
    {
        public const long BaseFare = 12;
        public const float FarePerKm = 45f;
        public const string StandName = "Central Taxi Stand";
        /// <summary>Cruising speed, m/s (about 34 mph).</summary>
        public const float Cruise = 15f;
        const float Accel = 2.8f, Decel = 3.2f, RightTurnR = 5.5f, LeftTurnR = 10f;
        static readonly Color Yellow = new Color(1f, 0.82f, 0.18f);

        public static TaxiService Instance { get; private set; }
        public static TaxiPhase Phase => Instance != null ? Instance._phase : TaxiPhase.None;
        /// <summary>A cab is on its way, waiting or driving you.</summary>
        public static bool Busy => Phase != TaxiPhase.None && Phase != TaxiPhase.Leaving;
        public static string DestinationName => Instance != null ? Instance._dest.name : "";
        public static bool FreeRide => Instance != null && Instance._dest.free;
        /// <summary>What this ride cost (0 for the free ride; known once you're in).</summary>
        public static long FarePaid => Instance != null ? Instance._fare : 0;
        public static CityVehicle Cab => Instance != null ? Instance._cab : null;
        /// <summary>Where the Central Taxi Stand is (null until it's been built).</summary>
        public static Vector3? Stand => Instance != null && Instance._stand != null ? Instance._standSpot : (Vector3?)null;
        /// <summary>Metres left to drive (to you, or to the destination).</summary>
        public static float RemainingMetres => Instance != null && Instance._path.Count > 0 ? Mathf.Max(0f, Instance._len - Instance._s) : 0f;
        public static float Speed => Instance != null ? Instance._v : 0f;

        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; Changed = null; }

        TaxiPhase _phase;
        TaxiDestination _dest;
        long _fare;
        CityVehicle _cab;
        float _y, _s, _v, _len, _stuckT, _blockedT, _phaseT, _obstacleLimit = 99f, _nextScan, _skipCooldown;
        bool _stopEarly;
        readonly List<Vector3> _path = new List<Vector3>();
        readonly List<float> _dist = new List<float>(), _vmax = new List<float>();
        GameObject _stand;
        Vector3 _standSpot;
        float _nextStand;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        static Transform Player => CityPlayerSpawner.Player != null ? CityPlayerSpawner.Player.transform : null;

        // ================================================================== public API

        /// <summary>A rough fare to <paramref name="to"/> from where you are (the real one is worked out from the route).</summary>
        public static long EstimateFare(Vector3 to)
        {
            var p = Player;
            if (p == null) return BaseFare;
            float metres = (Mathf.Abs(to.x - p.position.x) + Mathf.Abs(to.z - p.position.z)) * 1.08f + 60f;
            return FareFor(metres);
        }

        static long FareFor(float metres) => BaseFare + (long)Mathf.Round(Mathf.Max(0f, metres) / 1000f * FarePerKm);

        /// <summary>Sends a cab to pick you up for <paramref name="dest"/>. False with a reason if it can't.</summary>
        public static bool Call(TaxiDestination dest, out string message)
        {
            message = null;
            var svc = Instance;
            if (svc == null) { message = "No cabs running right now."; return false; }
            if (Busy) { message = "A cab is already on its way."; return false; }
            var p = Player;
            var driver = CityPlayerDriver.Local;
            if (p == null) { message = "No cabs running right now."; return false; }
            if (driver != null && driver.InVehicle) { message = "Get out of the car first."; return false; }
            if (dest.free)
            {
                if (svc._stand == null) svc.EnsureStand();
                if (svc._stand == null) { message = "The taxi stand isn't open."; return false; }
                dest.position = svc._standSpot;
                dest.name = StandName;
            }
            else
            {
                long est = EstimateFare(dest.position);
                var acc = NetAccounts.Current;
                if (acc == null) { message = "Sign in to " + Bank.BankName + " to pay for a ride, or take the free ride to the " + StandName + "."; return false; }
                if (acc.balance < est) { message = "Not enough money (about " + Bank.Format(est) + "). The free ride to the " + StandName + " costs nothing."; return false; }
            }
            var flatTo = dest.position - p.position;
            flatTo.y = 0f;
            if (flatTo.magnitude < 40f) { message = "You're already there."; return false; }

            svc._dest = dest;
            svc._fare = 0;
            if (!svc.StartPickup(p.position))
            {
                message = "No cab can reach you here. Walk to a street and try again.";
                return false;
            }
            message = "AUTOCAB on its way. ETA " + Mathf.CeilToInt(svc._len / Cruise + 4f) + " seconds.";
            HUDFeed.Post("TAXI", "Cab on its way", Yellow);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Sends the cab away (before you get in) or pulls over and lets you out (during the ride).</summary>
        public static void Cancel()
        {
            var svc = Instance;
            if (svc == null) return;
            switch (svc._phase)
            {
                case TaxiPhase.EnRoute:
                case TaxiPhase.Waiting:
                    svc.Leave();
                    HUDMessages.Show("Taxi cancelled.", Yellow);
                    break;
                case TaxiPhase.Riding:
                    svc._stopEarly = true;
                    HUDMessages.Show("Pulling over.", Yellow);
                    break;
            }
            Changed?.Invoke();
        }

        /// <summary>Skips the rest of the ride: a quick fade, and the cab is pulling up at the destination.</summary>
        public static void SkipRide()
        {
            var svc = Instance;
            if (svc == null || svc._phase != TaxiPhase.Riding || ScreenFade.Busy) return;
            svc.Skip();
        }

        public static bool CanSkip => Instance != null && Instance._phase == TaxiPhase.Riding && RemainingMetres > 60f && !ScreenFade.Busy;

        // ================================================================== phases

        bool StartPickup(Vector3 at)
        {
            var route = ResponderRoute.Find(at, "Taxi", 150f, Cruise);
            if (!route.valid) return false;
            var a = route.Point(route.s0);
            var b = route.Point(route.s1);
            _y = GroundY(a);
            a.y = b.y = _y;
            ClearPath();
            AddLine(a, b);
            if (_path.Count < 2) return false;
            FinishPath(0f);
            if (!SpawnCab(a, Quaternion.LookRotation(route.dir, Vector3.up))) return false;
            _s = 0f;
            _v = Cruise * 0.8f;
            SetPhase(TaxiPhase.EnRoute);
            return true;
        }

        bool SpawnCab(Vector3 pos, Quaternion rot)
        {
            var city = FindAnyObjectByType<CyberpunkCityGenerator>();
            var parent = city != null && city.GeneratedRoot != null ? city.GeneratedRoot : null;
            try
            {
                var model = CityCarFactory.Get(CityCarFactory.Kind.Taxi);
                CityRuntimeMaterials.Ensure();
                var paint = CityRuntimeMaterials.TaxiPaint != null ? CityRuntimeMaterials.TaxiPaint : DistrictMaterials.Lit(new Color(0.85f, 0.6f, 0.05f), 0.1f, 0.85f);
                _cab = CityVehicle.Create(model, paint, null, true, parent, "AUTOCAB");
                _cab.scriptedPose = true;
                _cab.transform.SetPositionAndRotation(pos, rot);
                _cab.EnterRemote();
                _cab.Driven = true;
                _cab.OwnerId = 254;   // "the robot": nobody may take the wheel
                _cab.SetLights(true);
                _cab.interactionProxy = _cab.gameObject.AddComponent<TaxiDoor>();
                // Checker stripe down each side, so it reads as a cab from the sidewalk.
                var lower = model.lowerBox;
                float side = lower.size.x * 0.5f + 0.012f;
                var black = DistrictMaterials.Lit(new Color(0.03f, 0.03f, 0.035f), 0.2f, 0.5f);
                var white = DistrictMaterials.Lit(new Color(0.9f, 0.9f, 0.9f), 0.2f, 0.5f);
                for (int s = -1; s <= 1; s += 2)
                    for (int k = 0; k < 10; k++)
                    {
                        float z = lower.center.z - lower.size.z * 0.4f + k * lower.size.z * 0.8f / 9f;
                        for (int row = 0; row < 2; row++)
                            Box(_cab.transform, "Checker", new Vector3(s * side, lower.center.y + lower.size.y * 0.05f + row * 0.055f, z),
                                new Vector3(0.012f, 0.055f, lower.size.z * 0.8f / 10f), (k + row) % 2 == 0 ? black : white);
                    }
                MinimapMarker.Add(_cab.gameObject, MinimapIcon.Car, Yellow, "", "Your taxi", true, 22f, 8);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (_cab != null) Destroy(_cab.gameObject);
                _cab = null;
                return false;
            }
        }

        static void Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>The player gets in (the cab's "Get in" prompt).</summary>
        internal void Board()
        {
            if (_phase != TaxiPhase.Waiting || _cab == null) return;
            var driver = CityPlayerDriver.Local;
            var p = Player;
            if (driver == null || p == null || driver.InVehicle) return;
            if ((p.position - _cab.transform.position).magnitude > 6f) return;

            // Pay (or fall back to the free ride if the money's gone since calling).
            bool planned = false;
            if (!_dest.free)
            {
                planned = PlanRide(_dest.position);
                float metres = _path.Count > 1 ? _len : (Mathf.Abs(_dest.position.x - p.position.x) + Mathf.Abs(_dest.position.z - p.position.z));
                long fare = FareFor(metres);
                var acc = NetAccounts.Current;
                if (acc != null && Bank.TryWithdraw(acc, fare, "AUTOCAB ride to " + _dest.name, out _))
                {
                    _fare = fare;
                    NetAccounts.MarkChanged();
                    DeviceSounds.Cash();
                    HUDMessages.Show("Fare " + Bank.Format(fare) + " paid. Heading to " + _dest.name + ".", Yellow);
                }
                else
                {
                    _dest = new TaxiDestination { name = StandName, position = _standSpot, free = true };
                    HUDMessages.Show("Payment declined: free ride to the " + StandName + ".", HUDTheme.Hot);
                }
            }
            if (_dest.free)
            {
                if (_stand == null) EnsureStand();
                _dest.position = _standSpot;
                planned = PlanRide(_dest.position);
                HUDMessages.Show("Free ride to the " + StandName + ".", Yellow);
            }

            int seat = BackSeat(_cab);
            var ids = new byte[Mathf.Max(0, _cab.SeatCount - 1)];
            for (int i = 0; i < ids.Length; i++) ids[i] = 255;
            if (seat - 1 < ids.Length) ids[seat - 1] = CityNet.LocalId;
            _cab.SetPassengersQuiet(ids);
            driver.EnterAsPassenger(_cab, seat);

            _s = 0f;
            _v = 0f;
            _stopEarly = false;
            SetPhase(TaxiPhase.Riding);
            if (!planned)
            {
                // No street route (no city grid): fade straight there.
                ClearPath();
                FadeTravel();
            }
        }

        /// <summary>The curb-side back seat (or the front passenger seat in a two-seater).</summary>
        static int BackSeat(CityVehicle v)
        {
            var seats = v.Model.seats;
            int best = 1;
            float bestScore = float.MinValue;
            for (int i = 1; i < seats.Length; i++)
            {
                float score = seats[i].x * 2f - seats[i].z;   // right-hand side, towards the back
                if (score > bestScore) { bestScore = score; best = i; }
            }
            return Mathf.Clamp(best, 1, Mathf.Max(1, v.SeatCount - 1));
        }

        void Leave()
        {
            if (_cab == null) { SetPhase(TaxiPhase.None); return; }
            // Drive on along the way it's facing and vanish.
            var fwd = _cab.transform.forward;
            fwd.y = 0f;
            fwd.Normalize();
            var a = _cab.transform.position;
            a.y = _y;
            ClearPath();
            AddLine(a, a + fwd * 120f);
            FinishPath(Cruise);
            _s = 0f;
            _cab.interactionProxy = null;
            _cab.Driven = true;
            SetPhase(TaxiPhase.Leaving);
        }

        void Despawn()
        {
            var driver = CityPlayerDriver.Local;
            if (driver != null && driver.Vehicle == _cab && _cab != null) driver.Exit(false);
            if (_cab != null) Destroy(_cab.gameObject);
            _cab = null;
            ClearPath();
            SetPhase(TaxiPhase.None);
        }

        void SetPhase(TaxiPhase p)
        {
            _phase = p;
            _phaseT = 0f;
            _stuckT = 0f;
            _blockedT = 0f;
            Changed?.Invoke();
        }

        void Skip()
        {
            if (_path.Count < 2) return;
            float to = Mathf.Max(_s, _len - 30f);
            ScreenFade.Run(0.45f, 0.5f, 0.6f, () =>
            {
                if (_cab == null) return;
                _s = to;
                _v = Mathf.Min(_v, 7f);
                var pos = PointAt(_s, out var tan);
                tan = HeadingAt(_s, tan);
                _cab.PushRemoteState(pos, Quaternion.LookRotation(tan, Vector3.up), tan * _v, 0f, false, true, true);
            }, "AUTOCAB  //  " + _dest.name.ToUpperInvariant());
        }

        void FadeTravel()
        {
            var dest = _dest.position;
            ScreenFade.Run(0.6f, 0.8f, 0.7f, () =>
            {
                var driver = CityPlayerDriver.Local;
                if (driver != null && driver.Vehicle == _cab) driver.Exit(false);
                if (_cab != null) Destroy(_cab.gameObject);
                _cab = null;
                var pc = CityPlayerController.Active;
                var spot = dest;
                if (Physics.Raycast(spot + Vector3.up * 50f, Vector3.down, out var hit, 120f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) spot = hit.point + Vector3.up * 0.05f;
                if (pc != null) pc.Teleport(spot, pc.transform.rotation);
                SetPhase(TaxiPhase.None);
            }, "AUTOCAB  //  " + _dest.name.ToUpperInvariant());
        }

        // ================================================================== per frame

        void Update()
        {
            if (Time.unscaledTime >= _nextStand)
            {
                _nextStand = Time.unscaledTime + 1f;
                if (_stand == null) EnsureStand();
            }
            if (_phase == TaxiPhase.None) return;
            if (_cab == null) { ClearPath(); SetPhase(TaxiPhase.None); return; }   // the city was rebuilt / left
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _phaseT += dt;
            _skipCooldown -= dt;
            var p = Player;
            var driver = CityPlayerDriver.Local;
            bool aboard = driver != null && driver.Vehicle == _cab;

            switch (_phase)
            {
                case TaxiPhase.EnRoute:
                    Drive(dt, aboard);
                    if (p != null && (p.position - _cab.transform.position).magnitude < 11f && _v < 0.4f) _blockedT += dt; else _blockedT = 0f;
                    if (_s >= _len - 0.3f || _blockedT > 1.2f)
                    {
                        Stop();
                        SetPhase(TaxiPhase.Waiting);
                        HUDMessages.Show("Your AUTOCAB is here.", Yellow);
                        DeviceSounds.Success();
                    }
                    else if (p != null && (p.position - _cab.transform.position).magnitude > 400f) { Leave(); HUDMessages.Show("You walked away: the cab left.", Yellow); }
                    else if (_stuckT > 15f)
                    {
                        // Boxed in by traffic on the way: hop past it.
                        _stuckT = 0f;
                        _s = Mathf.Max(_s, _len - 14f);
                        var pos = PointAt(_s, out var tan);
                        tan = HeadingAt(_s, tan);
                        _cab.PushRemoteState(pos, Quaternion.LookRotation(tan, Vector3.up), Vector3.zero, 0f, false, true, true);
                    }
                    break;

                case TaxiPhase.Waiting:
                    Stop();
                    if (aboard) break;
                    if (p == null || (p.position - _cab.transform.position).magnitude > 160f || _phaseT > 150f)
                    {
                        Leave();
                        HUDMessages.Show("Your cab couldn't wait any longer.", Yellow);
                    }
                    break;

                case TaxiPhase.Riding:
                    if (!aboard)
                    {
                        // Got out mid-ride.
                        Leave();
                        HUDMessages.Show("Ride ended.", Yellow);
                        break;
                    }
                    if (_path.Count < 2) break;   // fading there
                    Drive(dt, true);
                    if (_stopEarly && _v < 0.3f || _s >= _len - 0.3f)
                    {
                        Stop();
                        SetPhase(TaxiPhase.Arrived);
                        HUDMessages.Show(_stopEarly ? "Here you go." : "You've arrived: " + _dest.name + ".", Yellow);
                        DeviceSounds.Success();
                        Progression.PlayerProgress.AddStat("taxi_rides", 1);
                    }
                    else if (_stuckT > 12f && !ScreenFade.Busy && _skipCooldown <= 0f)
                    {
                        _skipCooldown = 20f;
                        _stuckT = 0f;
                        Skip();   // boxed in: skip ahead rather than sit there
                    }
                    break;

                case TaxiPhase.Arrived:
                    Stop();
                    if (!aboard && _phaseT > 0.5f) Leave();
                    break;

                case TaxiPhase.Leaving:
                    Drive(dt, false);
                    if (_s >= _len - 1f || _phaseT > 14f || p == null || (p.position - _cab.transform.position).magnitude > 160f) Despawn();
                    break;
            }
        }

        void Stop()
        {
            _v = 0f;
            if (_cab == null) return;
            var pos = _cab.transform.position;
            pos.y = _y;
            _cab.PushRemoteState(pos, _cab.transform.rotation, Vector3.zero, 0f, true, true, true);
        }

        void Drive(float dt, bool withPassenger)
        {
            if (_path.Count < 2 || _cab == null) return;
            if (Time.time >= _nextScan)
            {
                _nextScan = Time.time + 0.1f;
                _obstacleLimit = ScanAhead();
            }
            float target = Mathf.Min(_phase == TaxiPhase.Leaving ? Cruise * 1.2f : Cruise, VmaxAt(_s), _obstacleLimit);
            if (_stopEarly) target = 0f;
            float a = target > _v ? Accel * (withPassenger ? 1f : 1.3f) : (_obstacleLimit < _v ? 9f : Decel * 1.6f);
            _v = Mathf.MoveTowards(_v, target, a * dt);
            _s = Mathf.Min(_s + _v * dt, _len);
            _stuckT = _v < 0.4f && target < 0.5f && _s < _len - 1f ? _stuckT + dt : 0f;

            var pos = PointAt(_s, out var seg);
            var tan = HeadingAt(_s, seg);
            var tanAhead = HeadingAt(Mathf.Min(_s + 2.6f, _len), tan);
            float yaw = Vector3.SignedAngle(tan, tanAhead, Vector3.up);
            float steer = Mathf.Clamp(yaw * 1.6f, -35f, 35f);
            bool braking = target < _v - 0.2f || _v < 0.3f;
            // Placed exactly where it is this frame (snap): the cab is driven right here, so it doesn't need the
            // co-op mirror's smoothing, which runs a fraction of a second behind and steps when frames are short.
            _cab.PushRemoteState(pos, Quaternion.LookRotation(tan, Vector3.up), tan * _v, steer, braking, true, true);
        }

        static readonly Collider[] Hits = new Collider[32];

        /// <summary>Speed allowed by what's in the lane ahead (cars, people, you): stops a couple of metres short.</summary>
        float ScanAhead()
        {
            var t = _cab.transform;
            var fwd = t.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) return 99f;
            fwd.Normalize();
            float half = _cab.Model != null ? _cab.Model.HalfLength : 2.3f;
            float look = Mathf.Clamp(4f + _v * 1.6f, 6f, 26f);
            var centre = t.position + fwd * (half + look * 0.5f) + Vector3.up * 1f;
            int mask = Physics.DefaultRaycastLayers;
            int n = Physics.OverlapBoxNonAlloc(centre, new Vector3(1.25f, 0.9f, look * 0.5f), Hits, Quaternion.LookRotation(fwd, Vector3.up), mask, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var c = Hits[i];
                if (c == null || c.transform.IsChildOf(t)) continue;
                bool ped = c.gameObject.layer == CityLayers.Pedestrian;
                bool car = !ped && c.GetComponentInParent<CityVehicle>() != null;
                bool player = !ped && !car && c.GetComponentInParent<CityPlayerController>() != null;
                if (!ped && !car && !player) continue;
                float d = Vector3.Dot(c.ClosestPoint(t.position) - t.position, fwd) - half;
                if (d < nearest) nearest = d;
            }
            if (nearest == float.MaxValue) return 99f;
            return Mathf.Max(0f, (nearest - 2.2f) * 1.2f);
        }

        // ================================================================== path

        void ClearPath()
        {
            _path.Clear();
            _dist.Clear();
            _vmax.Clear();
            _len = 0f;
        }

        void AddLine(Vector3 a, Vector3 b)
        {
            float len = Vector3.Distance(a, b);
            int n = Mathf.Max(1, Mathf.CeilToInt(len / 1f));
            if (_path.Count > 0 && (_path[_path.Count - 1] - a).sqrMagnitude < 0.01f) { } else Push(a, 99f);
            for (int i = 1; i <= n; i++) Push(Vector3.Lerp(a, b, i / (float)n), 99f);
        }

        void AddCurve(Vector3 a, Vector3 c, Vector3 b, float speed)
        {
            const int n = 14;
            for (int i = 1; i <= n; i++)
            {
                float t = i / (float)n;
                var p = (1 - t) * (1 - t) * a + 2 * (1 - t) * t * c + t * t * b;
                Push(p, speed);
            }
        }

        void Push(Vector3 p, float vmax)
        {
            p.y = _y;
            if (_path.Count > 0 && (_path[_path.Count - 1] - p).sqrMagnitude < 0.0004f) return;
            _path.Add(p);
            _vmax.Add(vmax);
        }

        /// <summary>Distances along the path, and the speed limit at each point (slow into turns, stopping at the end).</summary>
        void FinishPath(float endSpeed)
        {
            _dist.Clear();
            float d = 0f;
            for (int i = 0; i < _path.Count; i++)
            {
                if (i > 0) d += Vector3.Distance(_path[i - 1], _path[i]);
                _dist.Add(d);
            }
            _len = d;
            while (_vmax.Count > _path.Count) _vmax.RemoveAt(_vmax.Count - 1);
            while (_vmax.Count < _path.Count) _vmax.Add(99f);
            if (_vmax.Count > 0) _vmax[_vmax.Count - 1] = endSpeed;
            for (int i = _vmax.Count - 2; i >= 0; i--)
            {
                float ds = _dist[i + 1] - _dist[i];
                _vmax[i] = Mathf.Min(_vmax[i], Mathf.Sqrt(_vmax[i + 1] * _vmax[i + 1] + 2f * Decel * ds));
            }
        }

        int IndexAt(float s)
        {
            int lo = 0, hi = _dist.Count - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (_dist[mid] <= s) lo = mid; else hi = mid - 1;
            }
            return Mathf.Clamp(lo, 0, Mathf.Max(0, _path.Count - 2));
        }

        float VmaxAt(float s)
        {
            if (_vmax.Count == 0) return 0f;
            int i = IndexAt(s);
            float seg = _dist[i + 1] - _dist[i];
            float t = seg > 1e-4f ? (s - _dist[i]) / seg : 0f;
            return Mathf.Lerp(_vmax[i], _vmax[i + 1], t);
        }

        Vector3 PointAt(float s, out Vector3 tangent)
        {
            int i = IndexAt(s);
            var a = _path[i];
            var b = _path[i + 1];
            float seg = _dist[i + 1] - _dist[i];
            float t = seg > 1e-4f ? Mathf.Clamp01((s - _dist[i]) / seg) : 0f;
            tangent = b - a;
            tangent.y = 0f;
            tangent = tangent.sqrMagnitude > 1e-6f ? tangent.normalized : (_cab != null ? _cab.transform.forward : Vector3.forward);
            return Vector3.Lerp(a, b, t);
        }

        /// <summary>
        /// Which way the cab faces at <paramref name="s"/>: the chord across a few metres of path, so it turns
        /// smoothly through a corner instead of snapping a few degrees at every point of it.
        /// </summary>
        Vector3 HeadingAt(float s, Vector3 fallback)
        {
            const float w = 1.6f;
            var d = PointAt(Mathf.Min(_len, s + w), out _) - PointAt(Mathf.Max(0f, s - w), out _);
            d.y = 0f;
            return d.sqrMagnitude > 1e-4f ? d.normalized : fallback;
        }

        static float GroundY(Vector3 at)
        {
            var hits = Physics.RaycastAll(at + Vector3.up * 8f, Vector3.down, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            foreach (var h in hits)
            {
                if (h.collider.GetComponentInParent<CityVehicle>() != null) continue;
                if (h.collider.GetComponentInParent<CityPlayerController>() != null) continue;
                if (h.collider.gameObject.layer == CityLayers.Pedestrian) continue;
                if (h.point.y > best && h.point.y < at.y + 3f) best = h.point.y;
            }
            return best == float.MinValue ? at.y : best;
        }

        // ------------------------------------------------------------------ route on the street grid

        static readonly Vector2Int[] Step = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
        static Vector3 Dir3(int d) => new Vector3(Step[d].x, 0f, Step[d].y);
        static int Opposite(int d) => d ^ 1;
        static Vector3 RightOf(Vector3 d) => new Vector3(d.z, 0f, -d.x);
        static float LaneOffset => CityZones.RoadWidth * 0.345f;

        Vector3 Node(int i, int j) => new Vector3(CityZones.Origin.x + i * CityZones.Pitch, _y, CityZones.Origin.y + j * CityZones.Pitch);

        /// <summary>A point on the street grid: the road it's on (along X or Z), which grid line, and where along it.</summary>
        struct RoadSpot
        {
            public bool alongZ;
            public int line;
            public float along, side;
        }

        static RoadSpot Snap(Vector3 p)
        {
            var o = CityZones.Origin;
            float pitch = CityZones.Pitch;
            int kx = Mathf.Clamp(Mathf.RoundToInt((p.x - o.x) / pitch), 0, CityZones.BlocksX);
            int kz = Mathf.Clamp(Mathf.RoundToInt((p.z - o.y) / pitch), 0, CityZones.BlocksZ);
            float cx = o.x + kx * pitch, cz = o.y + kz * pitch;
            var r = new RoadSpot();
            r.alongZ = Mathf.Abs(p.x - cx) <= Mathf.Abs(p.z - cz);
            if (r.alongZ)
            {
                r.line = kx;
                r.along = p.z;
                r.side = p.x >= cx ? 1f : -1f;
            }
            else
            {
                r.line = kz;
                r.along = p.x;
                r.side = p.z >= cz ? 1f : -1f;
            }
            return r;
        }

        /// <summary>
        /// Plans the drive from where the cab is to <paramref name="dest"/> along the streets: shortest way round the
        /// grid without U-turns, few turns, arriving with the curb on the destination's side, right-hand traffic.
        /// </summary>
        bool PlanRide(Vector3 dest)
        {
            ClearPath();
            if (_cab == null || !CityZones.HasLayout || CityZones.Pitch <= 1f) return false;
            int bx = CityZones.BlocksX, bz = CityZones.BlocksZ;
            float pitch = CityZones.Pitch;
            var o = CityZones.Origin;
            float off = LaneOffset;

            // Where the cab is and which way it faces (snapped to the grid's four directions).
            var cp = _cab.transform.position;
            var f = _cab.transform.forward;
            int d0 = Mathf.Abs(f.x) >= Mathf.Abs(f.z) ? (f.x >= 0f ? 0 : 1) : (f.z >= 0f ? 2 : 3);
            bool cabAlongZ = d0 >= 2;
            int line = cabAlongZ ? Mathf.Clamp(Mathf.RoundToInt((cp.x - o.x) / pitch), 0, bx) : Mathf.Clamp(Mathf.RoundToInt((cp.z - o.y) / pitch), 0, bz);
            float along = cabAlongZ ? cp.z : cp.x;
            float t = (along - (cabAlongZ ? o.y : o.x)) / pitch;
            int sign = Step[d0].x + Step[d0].y;
            int next = sign > 0 ? Mathf.FloorToInt(t + 0.2f) + 1 : Mathf.CeilToInt(t - 0.2f) - 1;
            int maxIdx = cabAlongZ ? bz : bx;
            if (next < 0 || next > maxIdx) return false;
            var startNode = cabAlongZ ? new Vector2Int(line, next) : new Vector2Int(next, line);

            // Where to stop: on the destination's road, clear of the junctions.
            var ds = Snap(dest);
            float dMin = ds.alongZ ? o.y : o.x;
            int seg = Mathf.Clamp(Mathf.FloorToInt((ds.along - dMin) / pitch), 0, (ds.alongZ ? bz : bx) - 1);
            float segA = dMin + seg * pitch, segB = segA + pitch;
            float stopAt = Mathf.Clamp(ds.along, segA + 14f, segB - 14f);
            var endA = ds.alongZ ? new Vector2Int(ds.line, seg) : new Vector2Int(seg, ds.line);
            var endB = ds.alongZ ? new Vector2Int(ds.line, seg + 1) : new Vector2Int(seg + 1, ds.line);
            int dirAB = ds.alongZ ? 2 : 0, dirBA = Opposite(dirAB);
            var sideVec = ds.alongZ ? new Vector3(ds.side, 0f, 0f) : new Vector3(0f, 0f, ds.side);

            // Already on that stretch of road, heading towards the stop: straight there.
            var cabCentre = cabAlongZ ? new Vector3(o.x + line * pitch, _y, cp.z) : new Vector3(cp.x, _y, o.y + line * pitch);
            var dir0 = Dir3(d0);
            if (cabAlongZ == ds.alongZ && line == ds.line)
            {
                float ahead = (stopAt - along) * sign;
                float toNode = (sign > 0 ? (cabAlongZ ? o.y : o.x) + next * pitch - along : along - ((cabAlongZ ? o.y : o.x) + next * pitch));
                if (ahead > 12f && ahead < toNode + 0.01f)
                {
                    var stopC = cabAlongZ ? new Vector3(cabCentre.x, _y, stopAt) : new Vector3(stopAt, _y, cabCentre.z);
                    var r = RightOf(dir0) * off;
                    var startLane = new Vector3(cp.x, _y, cp.z);
                    AddLine(startLane, stopC + r);
                    FinishPath(0f);
                    return _path.Count > 1;
                }
            }

            // Dijkstra over (junction, direction of arrival).
            int nx = bx + 1, nz = bz + 1, n = nx * nz * 4;
            var cost = new float[n];
            var prev = new int[n];
            var done = new bool[n];
            for (int i = 0; i < n; i++) { cost[i] = float.MaxValue; prev[i] = -1; }
            int Id(Vector2Int v, int d) => ((v.y * nx) + v.x) * 4 + d;
            const float turnPenalty = 18f, wrongSide = 70f;
            float startCost = Vector3.Distance(cabCentre, Node(startNode.x, startNode.y));
            int startId = Id(startNode, d0);
            cost[startId] = startCost;
            float best = float.MaxValue;
            int bestId = -1, bestFinal = -1;
            for (int iter = 0; iter < n; iter++)
            {
                int u = -1;
                float uc = float.MaxValue;
                for (int i = 0; i < n; i++) if (!done[i] && cost[i] < uc) { uc = cost[i]; u = i; }
                if (u < 0 || uc >= best) break;
                done[u] = true;
                int ud = u % 4, cell = u / 4;
                var un = new Vector2Int(cell % nx, cell / nx);
                // Finish from here?
                for (int e = 0; e < 2; e++)
                {
                    var at = e == 0 ? endA : endB;
                    int dFinal = e == 0 ? dirAB : dirBA;
                    if (un != at || dFinal == Opposite(ud)) continue;
                    float rest = Mathf.Abs(stopAt - (e == 0 ? segA : segB));
                    float c = uc + rest + (dFinal != ud ? turnPenalty : 0f);
                    if (Vector3.Dot(RightOf(Dir3(dFinal)), sideVec) < 0f) c += wrongSide;
                    if (c < best) { best = c; bestId = u; bestFinal = dFinal; }
                }
                for (int d = 0; d < 4; d++)
                {
                    if (d == Opposite(ud)) continue;
                    var vn = un + Step[d];
                    if (vn.x < 0 || vn.y < 0 || vn.x > bx || vn.y > bz) continue;
                    int vid = Id(vn, d);
                    float c = uc + pitch + (d != ud ? turnPenalty : 0f);
                    if (c < cost[vid]) { cost[vid] = c; prev[vid] = u; }
                }
            }
            if (bestId < 0) return false;

            // Junctions in order, then the stop.
            var nodes = new List<(Vector2Int node, int dirIn)>();
            for (int id = bestId; id >= 0; id = prev[id])
            {
                int cell = id / 4;
                nodes.Add((new Vector2Int(cell % nx, cell / nx), id % 4));
            }
            nodes.Reverse();
            var lastNode = nodes[nodes.Count - 1].node;
            var stopCentre = ds.alongZ ? new Vector3(o.x + ds.line * pitch, _y, stopAt) : new Vector3(stopAt, _y, o.y + ds.line * pitch);

            // Centre-line corners → lane path with rounded corners.
            var dirs = new List<int>();
            var pts = new List<Vector3> { cabCentre };
            for (int i = 0; i < nodes.Count; i++)
            {
                pts.Add(Node(nodes[i].node.x, nodes[i].node.y));
                dirs.Add(nodes[i].dirIn);
            }
            dirs.Add(bestFinal);
            pts.Add(stopCentre);
            // dirs[k] is the direction of the segment pts[k] -> pts[k+1].

            var cursor = new Vector3(cp.x, _y, cp.z);
            Push(cursor, 99f);
            for (int k = 1; k < pts.Count - 1; k++)
            {
                int din = dirs[k - 1], dout = dirs[k];
                var a = Dir3(din);
                var b = Dir3(dout);
                var corner = pts[k];
                if (din == dout) continue;   // straight through the junction
                bool right = Vector3.Cross(a, b).y > 0f;
                float R = right ? RightTurnR : LeftTurnR;
                var x = corner + RightOf(a) * off + RightOf(b) * off;
                var start = x - a * R;
                var end = x + b * R;
                AddLine(cursor, start);
                AddCurve(start, x, end, right ? 5.5f : 7f);
                cursor = end;
            }
            var lastDir = Dir3(dirs[dirs.Count - 1]);
            AddLine(cursor, stopCentre + RightOf(lastDir) * off);
            FinishPath(0f);
            return _path.Count > 1;
        }

        // ================================================================== the stand

        /// <summary>The Central Taxi Stand: a sign post on a Downtown sidewalk (where the free rides go).</summary>
        void EnsureStand()
        {
            if (_stand != null || CityPlayerSpawner.Player == null || !CityZones.HasLayout) return;
            var city = FindAnyObjectByType<CyberpunkCityGenerator>();
            if (city == null || city.GeneratedRoot == null) return;
            var blocks = CityZones.BlocksOf(ZoneId.Downtown);
            if (blocks.Count == 0) return;
            var centre = Vector3.zero;
            foreach (var b in blocks) centre += CityZones.BlockCenter(b);
            centre /= blocks.Count;
            blocks.Sort((a, b) => (CityZones.BlockCenter(a) - centre).sqrMagnitude.CompareTo((CityZones.BlockCenter(b) - centre).sqrMagnitude));
            int mask = Physics.DefaultRaycastLayers & ~(1 << CityLayers.Pedestrian) & ~(1 << CityLayers.Corpse);
            var drunk = DrunkBeerQuest.Npc != null ? DrunkBeerQuest.Npc.transform.position : new Vector3(1e6f, 0f, 1e6f);
            foreach (var b in blocks)
            {
                var r = CityZones.BlockRect(b);
                const float inset = 1.1f;   // at the curb
                var inner = Rect.MinMaxRect(r.xMin + inset, r.yMin + inset, r.xMax - inset, r.yMax - inset);
                var spots = new[]
                {
                    (new Vector3(inner.center.x + 9f, 0f, inner.yMin), Vector3.back),
                    (new Vector3(inner.center.x - 9f, 0f, inner.yMax), Vector3.forward),
                    (new Vector3(inner.xMin, 0f, inner.center.y + 9f), Vector3.left),
                    (new Vector3(inner.xMax, 0f, inner.center.y - 9f), Vector3.right),
                };
                foreach (var (p, nrm) in spots)
                {
                    if ((p - drunk).sqrMagnitude < 40f * 40f) continue;
                    if (!Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out var hit, 12f, mask, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.9f) continue;
                    var g = hit.point;
                    if (Physics.CheckCapsule(g + Vector3.up * 0.6f, g + Vector3.up * 2.4f, 0.45f, mask, QueryTriggerInteraction.Ignore)) continue;   // clear of the pavement itself
                    BuildStand(city.GeneratedRoot, g, nrm);
                    return;
                }
            }
        }

        void BuildStand(Transform parent, Vector3 at, Vector3 roadward)
        {
            _standSpot = at;
            var root = new GameObject("Central Taxi Stand");
            root.transform.SetParent(parent, true);
            root.transform.SetPositionAndRotation(at, Quaternion.LookRotation(roadward, Vector3.up));
            _stand = root;
            var metal = DistrictMaterials.Lit(new Color(0.12f, 0.13f, 0.15f), 0.8f, 0.55f);
            var glow = DistrictMaterials.Glow(Yellow, 3.2f);
            var dark = DistrictMaterials.Lit(new Color(0.03f, 0.03f, 0.035f), 0.2f, 0.4f);

            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "Post";
            pole.transform.SetParent(root.transform, false);
            pole.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            pole.transform.localScale = new Vector3(0.09f, 1.5f, 0.09f);
            pole.GetComponent<Renderer>().sharedMaterial = metal;
            Destroy(pole.GetComponent<Collider>());
            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.4f, 0f);
            col.height = 2.8f;
            col.radius = 0.35f;
            root.AddComponent<TaxiStandPost>();

            // The sign faces up and down the street, both sides lit; checker band under it.
            var sign = new GameObject("Sign").transform;
            sign.SetParent(root.transform, false);
            sign.localPosition = new Vector3(0f, 3.05f, 0f);
            sign.localRotation = Quaternion.Euler(0f, 90f, 0f);
            StandBox(sign, new Vector3(0f, 0f, 0f), new Vector3(1.1f, 0.5f, 0.12f), dark);
            StandBox(sign, new Vector3(0f, 0.03f, 0.065f), new Vector3(0.98f, 0.36f, 0.01f), glow);
            StandBox(sign, new Vector3(0f, 0.03f, -0.065f), new Vector3(0.98f, 0.36f, 0.01f), glow);
            for (int k = 0; k < 8; k++)
                StandBox(sign, new Vector3(-0.49f + k * 0.14f, -0.2f, 0f), new Vector3(0.07f, 0.06f, 0.13f), k % 2 == 0 ? dark : glow);
            // Taxi rank: yellow paint along the curb.
            StandBox(root.transform, new Vector3(0f, 0.01f, 0.35f), new Vector3(9f, 0.02f, 0.12f), glow, Quaternion.Euler(0f, 90f, 0f));

            var marker = MinimapMarker.Add(root, MinimapIcon.Square, Yellow, "T", StandName + " (free rides)", false, 20f, 12);
            marker.category = MapCategory.Taxi;
        }

        static void StandBox(Transform parent, Vector3 pos, Vector3 size, Material mat, Quaternion? rot = null)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = rot ?? Quaternion.identity;
            g.transform.localScale = size;
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    /// <summary>The cab's door: "Get in the taxi" while it's waiting for you.</summary>
    public class TaxiDoor : CityInteractable
    {
        public override string Prompt => TaxiService.Phase switch
        {
            TaxiPhase.Waiting => "Get in the taxi" + (TaxiService.FreeRide ? " (free ride to the " + TaxiService.StandName + ")" : " to " + TaxiService.DestinationName),
            TaxiPhase.EnRoute => "Your taxi is pulling up...",
            _ => "AUTOCAB",
        };

        public override void Interact()
        {
            if (TaxiService.Instance != null) TaxiService.Instance.Board();
        }
    }

    /// <summary>The taxi stand's post: opens the Taxi app to call a cab.</summary>
    public class TaxiStandPost : CityInteractable
    {
        public override string Prompt => TaxiService.Busy ? "Taxi stand (your cab is on its way)" : "Call a taxi";

        public override void Interact()
        {
            if (TaxiService.Busy) return;
            Armband.Open("Taxi");
        }
    }

    /// <summary>The taxi panel on the left of the screen while a cab is coming or driving you.</summary>
    public class TaxiHUD : MonoBehaviour
    {
        CanvasGroup _group;
        Text _line1, _line2;
        float _show, _next;

        void Awake()
        {
            var go = new GameObject("Taxi HUD", typeof(RectTransform)) { layer = 5 };
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 8;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            GameHUD.UIAccess.MarkHud(scaler);   // HUD Size scales it
            var root = (RectTransform)go.transform;
            var panel = DeviceUI.Rect(root, "Taxi Panel").Anchor(new Vector2(0f, 0.52f), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(340f, 74f));
            _group = panel.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            HUDTheme.Img("Bg", panel, HUDTheme.Panel, HUDTheme.PanelBg.WithAlpha(0.92f)).rectTransform.Fill();
            var bar = DeviceUI.Img(panel, new Color(1f, 0.82f, 0.18f), null, "Bar");
            bar.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(4f, 74f));
            var kicker = DeviceUI.Text(panel, DeviceUI.Track("AUTOCAB"), DeviceFonts.Display, 10, new Color(1f, 0.82f, 0.18f), TextAnchor.UpperLeft, false, "Kicker");
            kicker.rectTransform.FillParent(16f, 9f, 12f, 0f);
            _line1 = DeviceUI.Text(panel, "", DeviceFonts.BodyBold, 18, Color.white, TextAnchor.UpperLeft, false, "Line 1");
            _line1.rectTransform.FillParent(16f, 24f, 12f, 0f);
            _line2 = DeviceUI.Text(panel, "", DeviceFonts.Body, 15, HUDTheme.TextMain, TextAnchor.UpperLeft, false, "Line 2");
            _line2.rectTransform.FillParent(16f, 48f, 12f, 0f);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            var phase = TaxiService.Phase;
            bool want = phase != TaxiPhase.None && phase != TaxiPhase.Leaving && CityPlayerController.Active != null && !OverlayWindow.IsOpen;
            _show = Mathf.MoveTowards(_show, want ? 1f : 0f, dt * 4f);
            _group.alpha = _show;
            if (!want || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.2f;
            float m = TaxiService.RemainingMetres;
            string dist = m >= 1000f ? (m / 1000f).ToString("0.0") + " km" : Mathf.RoundToInt(m / 10f) * 10 + " m";
            string to = TaxiService.FreeRide ? TaxiService.StandName + "  (free ride)" : TaxiService.DestinationName;
            switch (phase)
            {
                case TaxiPhase.EnRoute:
                    _line1.text = "Cab on its way  ·  " + dist;
                    _line2.text = "To " + to;
                    break;
                case TaxiPhase.Waiting:
                    _line1.text = "Your cab is here";
                    _line2.text = "Get in the back  ·  to " + to;
                    break;
                case TaxiPhase.Riding:
                    float eta = m / Mathf.Max(6f, TaxiService.Cruise * 0.75f);
                    _line1.text = to;
                    _line2.text = dist + "  ·  ETA " + Mathf.FloorToInt(eta / 60f) + ":" + Mathf.FloorToInt(eta % 60f).ToString("00") +
                                  (TaxiService.FarePaid > 0 ? "  ·  paid " + Bank.Format(TaxiService.FarePaid) : "");
                    break;
                case TaxiPhase.Arrived:
                    _line1.text = "Arrived: " + to;
                    _line2.text = "Thanks for riding AUTOCAB";
                    break;
            }
        }
    }
}
