using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using Districts;
using GameHUD;
using UnityEngine;

namespace Vehicles
{
    public enum TowPhase { None, EnRoute, Hooking, Towing }

    /// <summary>
    /// HSC Roadside: the tow truck for broken-down cars. A car at 0 health won't drive; press the flip key
    /// (R by default) in it, or walk up to it and interact, and a tow truck drives up the street, stops past the car,
    /// winches it up behind (the same car object: whatever's in the trunk stays in the trunk) and takes it to the
    /// nearest mechanic shop. Stay near and you ride along in the truck; the trip ends in a fade at the shop, with the
    /// car parked in the bay and you by the door. Wander off and it's delivered anyway (the map marks the shop).
    ///
    /// Fee: <see cref="BaseFee"/> + <see cref="FeePerKm"/> a kilometre to the shop, taken from the bank when you
    /// call. Short of money (or not signed in)? You pay what you have and HSC Roadside covers the rest: you're never
    /// left stranded and the bank never goes below zero.
    ///
    /// Also warns the driver when their car goes critical (HUD, feed, a map waypoint to the nearest mechanic) and
    /// when it breaks down. Any broken-down car you can get at can be towed, owned or stolen.
    /// </summary>
    public sealed class TowService : MonoBehaviour
    {
        public const long BaseFee = 250;
        public const float FeePerKm = 60f;
        /// <summary>Within this distance of the truck when it's hooked up, you ride along.</summary>
        public const float RideRadius = 30f;
        /// <summary>Waypoint labels the tow service sets start with this (so it only ever clears its own).</summary>
        public const string WaypointPrefix = "Mechanic: ";
        const float Cruise = 14f, DispatchDelay = 2.5f, WinchTime = 2.8f, TowDriveTime = 4.2f;
        public static readonly Color Orange = new Color(1f, 0.56f, 0.12f);

        static TowService _instance;
        public static TowPhase Phase => _instance != null ? _instance._phase : TowPhase.None;
        public static bool Busy => Phase != TowPhase.None;
        public static CityVehicle Truck => _instance != null ? _instance._truck : null;
        public static CityVehicle Car => _instance != null ? _instance._car : null;
        public static MechanicShop Destination => _instance != null ? _instance._shop : null;
        /// <summary>Seconds until the truck arrives (0 once it's there).</summary>
        public static float Eta => _instance != null && _instance._phase == TowPhase.EnRoute ? Mathf.Max(0f, _instance._etaAt - Time.time) : 0f;
        /// <summary>The last tow's fee and what you actually paid of it.</summary>
        public static long LastFee { get; private set; }
        public static long LastPaid { get; private set; }

        public static event Action Changed;
        /// <summary>A towed car was dropped at a mechanic shop.</summary>
        public static event Action<CityVehicle, MechanicShop> Delivered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _instance = null;
            Changed = null;
            Delivered = null;
            LastFee = LastPaid = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            CarDamage.BrokenPrompt = PromptFor;
            CarDamage.BrokenInteract = Request;
            CarDamage.BrokenStatus = StatusFor;
            CarDamage.ConditionChanged -= OnCondition;
            CarDamage.ConditionChanged += OnCondition;
        }

        TowPhase _phase;
        CityVehicle _car, _truck;
        MechanicShop _shop;
        ResponderRoute _route;
        float _stopMin, _stopMax;   // where along the route the truck may pull up (it follows the car if it's pushed)
        float _t, _etaAt, _beaconT, _towV, _towS;
        bool _riding, _faded;
        Renderer _beaconA, _beaconB;
        Light _beacon;
        LineRenderer _cable;
        Transform _boomTip;
        Material _amberOn, _amberOff;
        Vector3 _winchFromPos;
        Quaternion _winchFromRot;

        // ================================================================== public API

        /// <summary>The nearest mechanic shop to <paramref name="p"/> (null if the city has none).</summary>
        public static MechanicShop NearestShop(Vector3 p)
        {
            MechanicShop best = null;
            float bd = float.MaxValue;
            foreach (var s in MechanicShop.All)
            {
                if (s == null) continue;
                float d = (s.BayCenter - p).sqrMagnitude;
                if (d < bd) { bd = d; best = s; }
            }
            return best;
        }

        /// <summary>What towing from <paramref name="from"/> to <paramref name="shop"/> costs.</summary>
        public static long FeeFor(Vector3 from, MechanicShop shop)
        {
            if (shop == null) return BaseFee;
            float metres = (Mathf.Abs(shop.BayCenter.x - from.x) + Mathf.Abs(shop.BayCenter.z - from.z)) * 1.08f;
            return BaseFee + (long)Mathf.Round(metres / 1000f * FeePerKm);
        }

        /// <summary>The prompt on a broken-down car.</summary>
        static string PromptFor(CityVehicle v)
        {
            if (v == null) return null;
            if (Busy && Car == v) return Phase == TowPhase.EnRoute ? "Tow truck on its way" : "Being towed";
            if (Busy) return "Broken down (the tow truck is busy)";
            var shop = NearestShop(v.transform.position);
            if (shop == null) return "Broken down";
            return "Call a tow truck (" + Bank.Format(FeeFor(v.transform.position, shop)) + ")";
        }

        /// <summary>The dashboard line in a broken-down car.</summary>
        static string StatusFor(CityVehicle v)
        {
            if (Busy && Car == v)
            {
                if (Phase != TowPhase.EnRoute) return "TOW TRUCK HERE  //  HOOKING UP";
                int s = Mathf.CeilToInt(Eta);
                return "TOW TRUCK ON ITS WAY  //  " + (s / 60) + ":" + (s % 60).ToString("00");
            }
            return "BROKEN DOWN  //  " + Keybinds.Name(GameAction.FlipCar) + ": CALL A TOW TRUCK";
        }

        /// <summary>Flip key in a broken-down car / interact with one: call the tow truck (the HUD says how it went).</summary>
        static void Request(CityVehicle v)
        {
            if (Call(v, out var msg)) HUDMessages.Show(msg, Orange);
            else
            {
                HUDMessages.Show(msg, HUDTheme.Warn);
                DeviceSounds.Deny();
            }
        }

        /// <summary>Sends a tow truck for broken-down car <paramref name="v"/>. False with a reason if it can't.</summary>
        public static bool Call(CityVehicle v, out string message)
        {
            message = null;
            if (v == null) { message = "No car to tow."; return false; }
            if (!CarDamage.IsBroken(v)) { message = "It still runs: drive it to a mechanic."; return false; }
            if (Busy) { message = Car == v ? "The tow truck is already on its way." : "The tow truck is busy with another car."; return false; }
            if (v.State != CityVehicle.Mode.Local || v.scriptedPose) { message = "Someone else has this car."; return false; }
            if (v.Driven && !v.DrivenLocally) { message = "Someone's in it."; return false; }
            var shop = NearestShop(v.transform.position);
            if (shop == null) { message = "No mechanic shop will take it."; return false; }

            long fee = FeeFor(v.transform.position, shop);
            long paid = Charge(fee, shop);
            LastFee = fee;
            LastPaid = paid;
            var svc = Ensure();
            svc.Begin(v, shop);
            float eta = Mathf.Max(0f, svc._etaAt - Time.time);
            string cost = paid >= fee ? Bank.Format(fee) + " paid"
                : paid > 0 ? "you paid " + Bank.Format(paid) + ", HSC Roadside covers the rest"
                : "HSC Roadside covers it";
            message = "Tow truck on its way (ETA " + Mathf.CeilToInt(eta) + " s). " + char.ToUpper(cost[0]) + cost.Substring(1) + ".";
            HUDFeed.Post("TOW", "Tow truck on its way to " + shop.DisplayName, Orange);
            return true;
        }

        /// <summary>Takes the fee, or as much of it as there is (never below zero).</summary>
        static long Charge(long fee, MechanicShop shop)
        {
            var acc = NetAccounts.Current;
            if (acc == null || fee <= 0) return 0;
            long pay = Math.Min(fee, Math.Max(0, acc.balance));
            if (pay <= 0) return 0;
            if (!Bank.TryWithdraw(acc, pay, "HSC Roadside: tow to " + shop.DisplayName, out _)) return 0;
            NetAccounts.MarkChanged();
            DeviceSounds.Cash();
            return pay;
        }

        static TowService Ensure()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("HSC Roadside (Tow Service)");
            _instance = go.AddComponent<TowService>();
            return _instance;
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        // ================================================================== warnings

        static void OnCondition(CityVehicle v, CarDamage.Condition from, CarDamage.Condition to)
        {
            if (v == null) return;
            var driver = CityPlayerDriver.Local;
            bool mine = driver != null && driver.Vehicle == v && !driver.IsPassenger;
            if (to == CarDamage.Condition.Critical && from < CarDamage.Condition.Critical && mine)
            {
                var shop = NearestShop(v.transform.position);
                HUDMessages.Show("ENGINE CRITICAL: GET TO A MECHANIC" + (shop != null ? " (" + shop.DisplayName + ")" : ""), HUDTheme.Hot);
                HUDFeed.Post("CAR", "Engine critical. It won't last long: get it to a mechanic.", HUDTheme.Hot);
                // Waypoint to the nearest shop (unless you've set your own).
                if (shop != null && (!MapWaypoint.Active || MapWaypoint.Label.StartsWith(WaypointPrefix)))
                    MapWaypoint.Set(shop.BayCenter, WaypointPrefix + shop.DisplayName);
            }
            else if (to == CarDamage.Condition.Broken && mine)
            {
                HUDMessages.Show("BROKEN DOWN: " + Keybinds.Name(GameAction.FlipCar) + " TO CALL A TOW TRUCK", HUDTheme.Hot);
                HUDFeed.Post("CAR", "Broken down. Press " + Keybinds.Name(GameAction.FlipCar) + " to call a tow truck.", HUDTheme.Hot);
            }
            else if (to < CarDamage.Condition.Critical && from >= CarDamage.Condition.Critical)
            {
                // Fixed: our waypoint to the mechanic has done its job.
                if (MapWaypoint.Active && MapWaypoint.Label.StartsWith(WaypointPrefix) && (mine || OwnedCars.IsMine(v))) MapWaypoint.Clear();
            }
        }

        // ================================================================== the job

        void Begin(CityVehicle car, MechanicShop shop)
        {
            _car = car;
            _shop = shop;
            _riding = false;
            _faded = false;
            _t = 0f;
            _route = ResponderRoute.Find(car.transform.position, "Tow", 110f, Cruise);
            if (_route.valid)
            {
                // Pull up past the car (its hook end towards it), not into it.
                _stopMin = _route.s0 + 20f;
                _stopMax = _route.s1 + 18f;
                _route.s1 = StopFor(car);
                _route.driveT = Mathf.Max(3.5f, (_route.s1 - _route.s0) / Cruise);
            }
            _etaAt = Time.time + DispatchDelay + (_route.valid ? _route.driveT : 0f);
            SetPhase(TowPhase.EnRoute);
        }

        void SetPhase(TowPhase p)
        {
            _phase = p;
            _t = 0f;
            try { Changed?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
        }

        void Update()
        {
            if (_phase == TowPhase.None) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _t += dt;
            if (_car == null) { Abort("The car's gone: tow cancelled."); return; }
            Flash(dt);
            switch (_phase)
            {
                case TowPhase.EnRoute:
                    if (!CarDamage.IsBroken(_car)) { Abort("It runs again: tow cancelled."); return; }
                    if (_car.Driven && !_car.DrivenLocally || _car.State != CityVehicle.Mode.Local) { Abort("Someone took the car: tow cancelled."); return; }
                    if (_t < DispatchDelay) return;
                    if (!_route.valid) { StartHook(); return; }
                    if (_truck == null && !SpawnTruck()) { StartHook(); return; }
                    {
                        float u = Mathf.Clamp01((_t - DispatchDelay) / _route.driveT);
                        // The car may get shoved (traffic): pull up behind where it is now, not where it was.
                        if (u < 0.8f) _route.s1 = Mathf.MoveTowards(_route.s1, StopFor(_car), dt * 10f);
                        float e = 1f - (1f - u) * (1f - u);   // quick, then braking
                        float s = Mathf.Lerp(_route.s0, _route.s1, e);
                        float speed = (_route.s1 - _route.s0) * 2f * (1f - u) / _route.driveT;
                        _truck.PushRemoteState(_route.Point(s), Quaternion.LookRotation(_route.dir, Vector3.up), _route.dir * speed, 0f, u > 0.6f, true, true);
                        if (u >= 1f) StartHook();
                    }
                    break;

                case TowPhase.Hooking:
                    if (_t >= WinchTime + 0.6f) StartTow();
                    break;

                case TowPhase.Towing:
                    if (_truck != null)
                    {
                        _towV = Mathf.MoveTowards(_towV, 9f, dt * 2.6f);
                        _towS += _towV * dt;
                        var pos = _route.Point(_route.s1 + _towS);
                        _truck.PushRemoteState(pos, Quaternion.LookRotation(_route.dir, Vector3.up), _route.dir * _towV, 0f, false, true, true);
                    }
                    var driver = CityPlayerDriver.Local;
                    if (_riding && (driver == null || driver.Vehicle != _truck)) _riding = false;   // got out on the way
                    if (!_faded && _t >= (_riding ? TowDriveTime - 0.8f : 9f))
                    {
                        _faded = true;
                        // Riding along: a fade to the shop. Watching from the street: it just drives off.
                        if (_riding) ScreenFade.Run(0.8f, 0.7f, 0.8f, Deliver, "HSC ROADSIDE  //  " + _shop.DisplayName.ToUpperInvariant());
                        else Deliver();
                    }
                    break;
            }
        }

        void LateUpdate()
        {
            if (_car == null || _truck == null) return;
            if (_phase == TowPhase.Hooking)
            {
                // Winching the car up behind the truck.
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_t - 0.5f) / WinchTime));
                HitchPose(out var hp, out var hr);
                Hold(_car, Vector3.Lerp(_winchFromPos, hp, k), Quaternion.Slerp(_winchFromRot, hr, k));
                UpdateCable(true);
            }
            else if (_phase == TowPhase.Towing)
            {
                HitchPose(out var hp, out var hr);
                Hold(_car, hp, hr);
                UpdateCable(true);
            }
            else UpdateCable(false);
        }

        void StartHook()
        {
            // Out of the car (it's going on the hook).
            var driver = CityPlayerDriver.Local;
            if (driver != null && driver.Vehicle == _car) driver.Exit(true);
            Freeze(_car);
            if (_truck != null)
            {
                _truck.PushRemoteState(_truck.transform.position, _truck.transform.rotation, Vector3.zero, 0f, true, true, true);
                foreach (var a in _truck.Colliders)
                foreach (var b in _car.Colliders)
                    if (a != null && b != null) Physics.IgnoreCollision(a, b, true);
            }
            _winchFromPos = _car.transform.position;
            _winchFromRot = _car.transform.rotation;
            SetPhase(TowPhase.Hooking);
            if (_truck == null) { StartTow(); return; }
            HUDMessages.Show("Tow truck's here. Hooking your car up.", Orange);
            DeviceSounds.Success();
        }

        void StartTow()
        {
            _towV = 0f;
            _towS = 0f;
            // Close enough: hop in the cab and ride along.
            var driver = CityPlayerDriver.Local;
            var p = CityPlayerController.Active;
            if (_truck != null && driver != null && !driver.InVehicle && p != null && (p.transform.position - _truck.transform.position).magnitude < RideRadius)
            {
                var ids = new byte[Mathf.Max(0, _truck.SeatCount - 1)];
                for (int i = 0; i < ids.Length; i++) ids[i] = 255;
                if (ids.Length > 0) ids[0] = CityNet.LocalId;
                _truck.SetPassengersQuiet(ids);
                driver.EnterAsPassenger(_truck, 1);
                _riding = driver.Vehicle == _truck;
            }
            SetPhase(TowPhase.Towing);
            if (_truck == null)
            {
                // No street to drive up (no city grid): the car is simply taken away.
                _faded = true;
                Deliver();
            }
        }

        /// <summary>At the shop (in the fade): the car in the bay, you by the door, the truck gone.</summary>
        void Deliver()
        {
            var car = _car;
            var shop = _shop;
            bool riding = _riding;
            var driver = CityPlayerDriver.Local;
            if (driver != null && driver.Vehicle == _truck && _truck != null) driver.Exit(false);
            if (_truck != null) Destroy(_truck.gameObject);
            _truck = null;
            if (_cable != null) Destroy(_cable.gameObject);
            _cable = null;
            if (car != null && shop != null)
            {
                var rot = shop.BayRotation;
                var pos = ClearSpot(car, shop.BayCenter, rot);
                pos = Ground(pos, car);
                Hold(car, pos, rot);
                Release(car);
            }
            if (shop != null)
            {
                if (riding)
                {
                    var pc = CityPlayerController.Active;
                    var spot = Ground(shop.Door + (shop.BayCenter - shop.Door).normalized * 1.5f, null);
                    var face = Flat(shop.BayCenter - spot);
                    if (pc != null) pc.Teleport(spot, face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face, Vector3.up) : pc.transform.rotation);
                }
                else MapWaypoint.Set(shop.BayCenter, WaypointPrefix + shop.DisplayName);
                string where = car != null ? "Your " + CarName(car) + " is at " + shop.DisplayName : "Delivered to " + shop.DisplayName;
                HUDMessages.Show(where + ". Talk to " + shop.MechanicName + " to fix it.", Orange);
                HUDFeed.Post("TOW", where + ".", Orange);
            }
            SetPhase(TowPhase.None);
            try { if (car != null) Delivered?.Invoke(car, shop); } catch (Exception e) { Debug.LogException(e); }
            _car = null;
            _shop = null;
            _riding = false;
        }

        void Abort(string why)
        {
            var driver = CityPlayerDriver.Local;
            if (driver != null && _truck != null && driver.Vehicle == _truck) driver.Exit(false);
            if (_truck != null) Destroy(_truck.gameObject);
            _truck = null;
            if (_cable != null) Destroy(_cable.gameObject);
            _cable = null;
            if (_car != null && _car.scriptedPose) Release(_car);
            _car = null;
            _shop = null;
            _riding = false;
            HUDMessages.Show(why, HUDTheme.Warn);
            SetPhase(TowPhase.None);
        }

        static string CarName(CityVehicle v)
        {
            var data = OwnedCars.DataOf(v);
            return data != null ? data.DisplayName : "car";
        }

        // ================================================================== the truck

        bool SpawnTruck()
        {
            try
            {
                var model = CityCarFactory.Get(CityCarFactory.Kind.Pickup);
                if (model == null) return false;
                var paint = DistrictMaterials.Lit(new Color(0.95f, 0.42f, 0.07f), 0.3f, 0.6f);
                var roof = DistrictMaterials.Lit(new Color(0.9f, 0.9f, 0.88f), 0.2f, 0.6f);
                _truck = CityVehicle.Create(model, paint, roof, true, transform, "Tow Truck (HSC Roadside)");
                _truck.scriptedPose = true;
                _truck.transform.SetPositionAndRotation(_route.Point(_route.s0), Quaternion.LookRotation(_route.dir, Vector3.up));
                _truck.EnterRemote();
                _truck.Driven = true;
                _truck.SetLights(true);
                Dress(_truck, model);
                MinimapMarker.Add(_truck.gameObject, MinimapIcon.Car, Orange, "", "Tow truck", clampToEdge: true, size: 22f, priority: 30).rotateWithObject = true;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (_truck != null) Destroy(_truck.gameObject);
                _truck = null;
                return false;
            }
        }

        /// <summary>Boom, wheel lift and an amber light bar, from boxes.</summary>
        void Dress(CityVehicle truck, CityCarFactory.Model m)
        {
            var t = truck.transform;
            var steel = DistrictMaterials.Lit(new Color(0.12f, 0.12f, 0.13f), 0.7f, 0.45f);
            var yellow = DistrictMaterials.Lit(new Color(0.95f, 0.75f, 0.1f), 0.2f, 0.5f);
            _amberOn = DistrictMaterials.Glow(new Color(1f, 0.55f, 0.05f), 8f);
            _amberOff = DistrictMaterials.Lit(new Color(0.35f, 0.2f, 0.05f), 0.1f, 0.7f);
            var cabin = m.cabinBox;
            float roofY = cabin.center.y + cabin.size.y * 0.5f;
            float rz = cabin.center.z;
            float back = -m.HalfLength;
            Box(t, "Light Bar", new Vector3(0f, roofY + 0.05f, rz), new Vector3(1.2f, 0.08f, 0.24f), steel);
            _beaconA = Box(t, "Beacon L", new Vector3(-0.33f, roofY + 0.13f, rz), new Vector3(0.44f, 0.1f, 0.2f), _amberOn);
            _beaconB = Box(t, "Beacon R", new Vector3(0.33f, roofY + 0.13f, rz), new Vector3(0.44f, 0.1f, 0.2f), _amberOff);
            // The boom: a frame on the bed leaning back over the tailgate.
            float bedY = m.belt + 0.1f;
            Box(t, "Boom Base", new Vector3(0f, bedY + 0.2f, back + 1.4f), new Vector3(0.9f, 0.4f, 0.5f), yellow);
            var boom = Box(t, "Boom", Vector3.zero, new Vector3(0.22f, 0.22f, 2.3f), yellow).transform;
            boom.localRotation = Quaternion.Euler(-24f, 0f, 0f);
            boom.localPosition = new Vector3(0f, bedY + 0.75f, back + 0.55f);
            _boomTip = new GameObject("Boom Tip").transform;
            _boomTip.SetParent(t, false);
            _boomTip.localPosition = new Vector3(0f, bedY + 1.2f, back - 0.4f);
            // Wheel lift under the back bumper.
            Box(t, "Wheel Lift", new Vector3(0f, 0.32f, back - 0.45f), new Vector3(1.35f, 0.12f, 0.3f), steel);
            Box(t, "Lift Arm", new Vector3(0f, 0.36f, back - 0.1f), new Vector3(0.18f, 0.14f, 0.8f), steel);
            // Stripes.
            float side = m.lowerBox.size.x * 0.5f + 0.012f;
            for (int s = -1; s <= 1; s += 2)
                Box(t, "Stripe", new Vector3(s * side, m.lowerBox.center.y, m.lowerBox.center.z), new Vector3(0.012f, 0.1f, m.lowerBox.size.z * 0.9f), yellow);

            var lg = new GameObject("Beacon Light");
            lg.transform.SetParent(t, false);
            lg.transform.localPosition = new Vector3(0f, roofY + 0.5f, rz);
            _beacon = lg.AddComponent<Light>();
            _beacon.type = LightType.Point;
            _beacon.color = Orange;
            _beacon.range = 16f;
            _beacon.intensity = 5f;
            _beacon.shadows = LightShadows.None;
        }

        static Renderer Box(Transform parent, string name, Vector3 local, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        void Flash(float dt)
        {
            if (_truck == null || _beaconA == null) return;
            _beaconT += dt;
            bool a = Mathf.Repeat(_beaconT, 0.7f) < 0.35f;
            _beaconA.sharedMaterial = a ? _amberOn : _amberOff;
            _beaconB.sharedMaterial = a ? _amberOff : _amberOn;
            if (_beacon != null) _beacon.intensity = 3f + 3f * Mathf.Abs(Mathf.Sin(_beaconT * 9f));
        }

        void UpdateCable(bool on)
        {
            if (!on || _boomTip == null || _car == null)
            {
                if (_cable != null) _cable.enabled = false;
                return;
            }
            if (_cable == null)
            {
                var go = new GameObject("Tow Cable");
                go.transform.SetParent(transform, false);
                _cable = go.AddComponent<LineRenderer>();
                _cable.positionCount = 2;
                _cable.widthMultiplier = 0.03f;
                _cable.useWorldSpace = true;
                _cable.sharedMaterial = DistrictMaterials.Lit(new Color(0.08f, 0.08f, 0.08f), 0.6f, 0.3f);
                _cable.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            _cable.enabled = true;
            var m = _car.Model;
            var hook = _car.transform.TransformPoint(new Vector3(0f, m != null ? m.belt * 0.6f : 0.5f, m != null ? m.HalfLength : 2f));
            _cable.SetPosition(0, _boomTip.position);
            _cable.SetPosition(1, hook);
        }

        /// <summary>Where the car hangs: front wheels up on the lift behind the truck, rear wheels on the road.</summary>
        /// <summary>Where along the route the truck stops: its wheel lift just past the car's nose.</summary>
        float StopFor(CityVehicle car)
        {
            var tm = CityCarFactory.Get(CityCarFactory.Kind.Pickup);
            float sCar = Vector3.Dot(Flat(car.transform.position - _route.start), _route.dir);
            float want = sCar + (tm != null ? tm.HalfLength : 2.8f) + (car.Model != null ? car.Model.HalfLength : 2.3f) + 2f;
            return Mathf.Clamp(want, _stopMin, Mathf.Max(_stopMin, _stopMax));
        }

        void HitchPose(out Vector3 pos, out Quaternion rot)
        {
            var t = _truck.transform;
            var tm = _truck.Model;
            var cm = _car.Model;
            float truckBack = tm != null ? tm.HalfLength : 2.8f;
            float carHalf = cm != null ? cm.HalfLength : 2.3f;
            float wb = cm != null ? Mathf.Max(1.2f, cm.wheelBase) : 2.7f;
            float lift = cm != null && cm.twoWheeler ? 0.3f : 0.45f;
            float pitch = Mathf.Atan2(lift, wb) * Mathf.Rad2Deg;
            rot = t.rotation * Quaternion.Euler(-pitch, 0f, 0f);
            // The car's nose just behind the lift.
            pos = t.TransformPoint(new Vector3(0f, 0f, -(truckBack + 0.55f))) - rot * new Vector3(0f, 0f, carHalf);
            // Rear wheels on the road.
            float rearZ = cm != null ? cm.rearAxleZ : -carHalf * 0.6f;
            var rear = pos + rot * new Vector3(0f, 0f, rearZ);
            pos.y += t.position.y - rear.y;
        }

        static void Freeze(CityVehicle v)
        {
            v.scriptedPose = true;
            if (v.Body == null) return;
            if (!v.Body.isKinematic) { v.Body.linearVelocity = Vector3.zero; v.Body.angularVelocity = Vector3.zero; }
            v.Body.isKinematic = true;
            v.Body.interpolation = RigidbodyInterpolation.None;
        }

        static void Release(CityVehicle v)
        {
            if (v == null) return;
            v.scriptedPose = false;
            if (v.Body == null) return;
            v.Body.isKinematic = false;
            v.Body.interpolation = RigidbodyInterpolation.Interpolate;
            v.Body.linearVelocity = Vector3.zero;
            v.Body.angularVelocity = Vector3.zero;
            v.Body.WakeUp();
            v.Velocity = Vector3.zero;
        }

        static void Hold(CityVehicle v, Vector3 pos, Quaternion rot)
        {
            if (v == null) return;
            v.transform.SetPositionAndRotation(pos, rot);
            if (v.Body != null) { v.Body.position = pos; v.Body.rotation = rot; }
        }

        /// <summary>The bay, or the first clear spot next to it (another car may be in it).</summary>
        static Vector3 ClearSpot(CityVehicle car, Vector3 bay, Quaternion rot)
        {
            var m = car.Model;
            var fwd = rot * Vector3.forward;
            var right = rot * Vector3.right;
            var tries = new[] { bay, bay - fwd * 7f, bay + right * 3.6f, bay - right * 3.6f, bay - fwd * 13f };
            foreach (var p in tries)
                if (IsClear(car, p, rot)) return p;
            return bay;
        }

        static bool IsClear(CityVehicle car, Vector3 p, Quaternion rot)
        {
            var m = car.Model;
            var half = new Vector3((m != null ? m.HalfWidth : 1f) + 0.15f, 0.6f, (m != null ? m.HalfLength : 2.3f) + 0.2f);
            foreach (var c in Physics.OverlapBox(p + Vector3.up * (half.y + 0.35f), half, rot, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c == null) continue;
                var cv = c.GetComponentInParent<CityVehicle>();
                if (cv == car) continue;
                if (cv != null || c.GetComponentInParent<CharacterController>() != null) return false;
                if (c.bounds.max.y > p.y + 0.6f) return false;
            }
            return true;
        }

        static Vector3 Ground(Vector3 p, CityVehicle ignore)
        {
            var hits = Physics.RaycastAll(p + Vector3.up * 3f, Vector3.down, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            var at = p;
            foreach (var h in hits)
            {
                if (ignore != null && h.collider.GetComponentInParent<CityVehicle>() == ignore) continue;
                if (h.distance < best) { best = h.distance; at = h.point; }
            }
            return at + Vector3.up * 0.05f;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }
}
