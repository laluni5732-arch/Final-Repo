using System;
using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Districts
{
    public enum BackupPhase { None, Dispatching, EnRoute, OnScene, Leaving }

    /// <summary>
    /// The city police dispatcher, reached from the Police app on the armband. <see cref="RequestBackup"/> sends a
    /// patrol unit: a cruiser (lights and siren) drives up the street next to the hunter, two armed officers get out,
    /// cover the hunter and open fire on any bounty subject that's fighting nearby. Bosses fight back (officers are
    /// hunters to them, see <see cref="IBountyHunter"/>) and can put an officer down. The unit leaves once the area has
    /// been quiet for a while (or after a couple of minutes, or when you cancel), and dispatch needs a little time
    /// before it can send another one.
    ///
    /// The unit exists in the caller's game only (co-op crewmates don't see it), but its hits on a crewmate's bounty
    /// are passed on to that bounty's owner like any other hit.
    /// </summary>
    public static class PoliceDispatch
    {
        /// <summary>Seconds after a unit leaves before another can be sent.</summary>
        public static float Cooldown = 120f;
        /// <summary>Damage per hit from an officer's sidearm (before the bounty's own resistances).</summary>
        public static float OfficerDamage = 8f;
        public static readonly Color Blue = new Color(0.38f, 0.58f, 1f);

        static PoliceBackupCall _call;
        static float _readyAt;
        static int _unitSerial;
        static readonly List<(DateTime at, string text, bool alert)> _log = new List<(DateTime, string, bool)>();

        /// <summary>Anything about the call changed (phase, a radio message): refresh UI.</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _call = null;
            _readyAt = 0f;
            _unitSerial = 0;
            _log.Clear();
            LogVersion = 0;
            Changed = null;
        }

        public static BackupPhase Phase => _call != null ? _call.Phase : BackupPhase.None;
        public static bool Active => _call != null;
        /// <summary>The unit on its way / on scene (null when none).</summary>
        public static PoliceBackupCall Call => _call;
        public static float CooldownLeft => Mathf.Max(0f, _readyAt - Time.time);
        /// <summary>Radio log, oldest first.</summary>
        public static IReadOnlyList<(DateTime at, string text, bool alert)> Log => _log;
        /// <summary>Goes up by one with every radio message (the log is capped, so its count stops changing).</summary>
        public static int LogVersion { get; private set; }

        /// <summary>Can a unit be sent right now? <paramref name="why"/> says why not.</summary>
        public static bool CanRequest(out string why)
        {
            var pc = CityPlayerController.Active;
            if (pc == null) { why = "No signal. Dispatch can't locate you."; return false; }
            var hp = pc.GetComponent<PlayerHealth>();
            if (hp != null && !hp.IsAlive) { why = "You're down. The EMTs are on their way."; return false; }
            if (_call != null) { why = _call.Unit + " is already assigned to you."; return false; }
            if (CooldownLeft > 0f) { why = $"All units are busy. Try again in {Clock(CooldownLeft)}."; return false; }
            why = "";
            return true;
        }

        /// <summary>Sends a patrol unit to the hunter. False (with the reason) if dispatch can't right now.</summary>
        public static bool RequestBackup(out string message)
        {
            if (!CanRequest(out message)) return false;
            var pc = CityPlayerController.Active;
            _unitSerial++;
            int number = 2 + (_unitSerial * 7 + UnityEngine.Random.Range(0, 5)) % 46;
            string unit = "Unit " + number;
            var where = CityZones.HasLayout ? CityZones.DefinitionAt(pc.transform.position).displayName : "your location";
            _call = PoliceBackupCall.Begin(unit, pc.transform.position);
            Radio($"Dispatch: hunter requesting backup in {where}. {unit}, respond code 3.");
            message = unit + " is responding.";
            return true;
        }

        /// <summary>Calls the unit off (it leaves; dispatch is ready again sooner if it never arrived).</summary>
        public static void Cancel()
        {
            if (_call != null) _call.Dismiss("Call cancelled by the hunter.");
        }

        internal static void Radio(string text, bool alert = false, bool hud = true)
        {
            _log.Add((DateTime.Now, text, alert));
            while (_log.Count > 40) _log.RemoveAt(0);
            LogVersion++;
            if (hud) HUDMessages.Show(text, alert ? HUDTheme.Hot : Blue);
            Changed?.Invoke();
        }

        internal static void Notify() => Changed?.Invoke();

        internal static void Ended(PoliceBackupCall c, bool arrived)
        {
            if (_call != c) return;
            _call = null;
            _readyAt = Time.time + (arrived ? Cooldown : Mathf.Min(Cooldown, 20f));
            Changed?.Invoke();
        }

        public static string Clock(float seconds)
        {
            int s = Mathf.CeilToInt(seconds);
            return s >= 60 ? $"{s / 60}:{s % 60:00}" : s + "s";
        }
    }

    /// <summary>One backup call: the cruiser, its two officers and what they're doing (see <see cref="PoliceDispatch"/>).</summary>
    public sealed class PoliceBackupCall : MonoBehaviour
    {
        public BackupPhase Phase { get; private set; }
        public string Unit { get; private set; }
        public IReadOnlyList<PoliceOfficerUnit> Officers => _officers;
        /// <summary>Seconds until the cruiser pulls up (0 once it's there).</summary>
        public float Eta
        {
            get
            {
                if (Phase == BackupPhase.Dispatching) return Mathf.Max(0f, _dispatchDelay - _t) + _route.driveT;
                if (Phase == BackupPhase.EnRoute) return Mathf.Max(0f, _route.driveT - _t);
                return 0f;
            }
        }
        /// <summary>How far the cruiser is from the hunter (metres), or -1.</summary>
        public float Distance => _car != null && Player != null ? Vector3.Distance(_car.transform.position, Player.position) : -1f;
        /// <summary>0..1 through the drive in.</summary>
        public float DriveProgress => Phase == BackupPhase.EnRoute ? Mathf.Clamp01(_t / Mathf.Max(0.1f, _route.driveT)) : Phase >= BackupPhase.OnScene ? 1f : 0f;
        /// <summary>Seconds on scene.</summary>
        public float OnSceneTime => _onScene;
        public int OfficersUp { get { int n = 0; foreach (var o in _officers) if (!o.Down && !o.Gone) n++; return n; } }

        static Transform Player => CityPlayerController.Active != null ? CityPlayerController.Active.transform : null;

        ResponderRoute _route;
        Vector3 _scene, _awayFromCar = Vector3.forward;
        CityVehicle _car;
        Renderer _red, _blue;
        Light _beacon;
        AudioSource _siren;
        readonly List<PoliceOfficerUnit> _officers = new List<PoliceOfficerUnit>();
        readonly List<BountyTarget> _hostiles = new List<BountyTarget>();
        float _t, _dispatchDelay, _onScene, _calm, _far, _allDown, _nextScan, _nextAlarm, _sirenOff = -1f, _leaveT, _driveOff;
        bool _arrived, _anyEngaged, _ended;
        string _leaveReason;

        // ================================================================== start / end

        internal static PoliceBackupCall Begin(string unit, Vector3 at)
        {
            var go = new GameObject("Police Backup - " + unit);
            var c = go.AddComponent<PoliceBackupCall>();
            c.Unit = unit;
            c._scene = at;
            c._dispatchDelay = UnityEngine.Random.Range(2.5f, 4.5f);
            c._route = ResponderRoute.Find(at, "Police", 120f, 15f);
            c.Phase = BackupPhase.Dispatching;
            BountyTarget.Killed += c.OnKilled;
            return c;
        }

        void OnDestroy()
        {
            BountyTarget.Killed -= OnKilled;
            foreach (var o in _officers) o.Dispose();
            _officers.Clear();
            if (!_ended) { _ended = true; PoliceDispatch.Ended(this, _arrived); }
        }

        /// <summary>Wrap up: the officers go back to the cruiser and it drives off.</summary>
        public void Dismiss(string reason)
        {
            switch (Phase)
            {
                case BackupPhase.Dispatching:
                    PoliceDispatch.Radio($"{Unit}: {reason} Disregarding.");
                    Destroy(gameObject);
                    break;
                case BackupPhase.EnRoute:
                    PoliceDispatch.Radio($"{Unit}: {reason} Disregarding.");
                    StartLeaving(reason, silent: true);
                    break;
                case BackupPhase.OnScene:
                    StartLeaving(reason, silent: false);
                    break;
            }
        }

        // ================================================================== per frame

        void Update()
        {
            float dt = Time.deltaTime;
            _t += dt;
            Flash();
            if (_sirenOff > 0f && Time.time > _sirenOff && _siren != null) { _siren.Stop(); _sirenOff = -1f; }
            switch (Phase)
            {
                case BackupPhase.Dispatching:
                    if (_t >= _dispatchDelay) SendCar();
                    break;
                case BackupPhase.EnRoute:
                    Drive();
                    break;
                case BackupPhase.OnScene:
                    OnSceneTick(dt);
                    break;
                case BackupPhase.Leaving:
                    LeavingTick(dt);
                    break;
            }
        }

        void SendCar()
        {
            _t = 0f;
            var p = Player;
            if (p != null)
            {
                // Head for where the hunter is now.
                _scene = p.position;
                _route = ResponderRoute.Find(_scene, "Police", 120f, 15f);
            }
            if (!_route.valid || !SpawnCar())
            {
                Arrive();   // no road: they come on foot
                return;
            }
            Phase = BackupPhase.EnRoute;
            PoliceDispatch.Radio($"{Unit} en route, ETA {Mathf.CeilToInt(_route.driveT)} seconds.", hud: false);
        }

        void Drive()
        {
            if (_car == null) { Arrive(); return; }
            float u = Mathf.Clamp01(_t / _route.driveT);
            float e = 1f - (1f - u) * (1f - u);   // fast, then braking hard
            float s = Mathf.Lerp(_route.s0, _route.s1, e);
            float speed = (_route.s1 - _route.s0) * 2f * (1f - u) / _route.driveT;
            _car.PushRemoteState(_route.Point(s), Quaternion.LookRotation(_route.dir, Vector3.up), _route.dir * speed, 0f, u > 0.6f, true, false);
            if (u >= 1f) Arrive();
            PoliceDispatch.Notify();
        }

        void Arrive()
        {
            _arrived = true;
            Phase = BackupPhase.OnScene;
            _t = 0f;
            _onScene = 0f;
            if (_car != null)
            {
                _car.PushRemoteState(_car.transform.position, _car.transform.rotation, Vector3.zero, 0f, true, true, false);
                _sirenOff = Time.time + 1.2f;
            }
            SpawnOfficers();
            PoliceDispatch.Radio($"{Unit} on scene. Two officers with you, hunter.");
        }

        void OnSceneTick(float dt)
        {
            _onScene += dt;
            var p = Player;
            var player = p != null ? p.position : _scene;
            if (Time.time >= _nextScan) { _nextScan = Time.time + 0.4f; ScanHostiles(player); }

            bool threat = false;
            foreach (var h in _hostiles)
                if (h != null && h.IsAlive && (h.Engaged || Flat(h.transform.position - player).magnitude < 26f)) { threat = true; break; }
            _calm = threat ? 0f : _calm + dt;

            bool shooting = false;
            for (int i = 0; i < _officers.Count; i++)
            {
                _officers[i].Tick(dt, _hostiles, player, _awayFromCar);
                if (_officers[i].Firing) shooting = true;
            }
            if (shooting)
            {
                _anyEngaged = true;
                if (Time.time >= _nextAlarm) { _nextAlarm = Time.time + 1.5f; PedestrianSystem.Alarm(player, 40f); }
            }

            _far = p != null && Flat(player - _scene).magnitude > 170f ? _far + dt : 0f;
            _allDown = OfficersUp == 0 ? _allDown + dt : 0f;

            if (_allDown > 6f) StartLeaving("Officers down, we're pulling back. You're on your own, hunter.", false, alert: true);
            else if (_far > 8f) StartLeaving("Lost contact with the hunter.", false);
            else if (_onScene > 150f) StartLeaving("We've been here long enough.", false);
            else if (_calm > (_anyEngaged ? 15f : 22f) && _onScene > 20f) StartLeaving(_anyEngaged ? "Area secure." : "No threat found, area's quiet.", false);
        }

        void StartLeaving(string reason, bool silent, bool alert = false)
        {
            if (Phase == BackupPhase.Leaving) return;
            _leaveReason = reason;
            Phase = BackupPhase.Leaving;
            _leaveT = 0f;
            _driveOff = -1f;
            foreach (var o in _officers) o.ReturnTo(DoorPoint(o.Index));
            if (_siren != null) _siren.Stop();
            if (!silent) PoliceDispatch.Radio($"{Unit}: {reason} Clearing the scene.", alert);
            PoliceDispatch.Notify();
        }

        void LeavingTick(float dt)
        {
            _leaveT += dt;
            if (_driveOff < 0f)
            {
                bool all = true;
                var p = Player;
                foreach (var o in _officers)
                {
                    o.Tick(dt, null, p != null ? p.position : _scene, _awayFromCar);
                    if (!o.Gone) all = false;
                }
                if (all || _leaveT > 16f)
                {
                    foreach (var o in _officers) o.GetIn();
                    _driveOff = 0f;
                    if (_car == null) { Finish(); return; }
                }
                return;
            }
            // Pull away down the road and go.
            _driveOff += dt;
            if (_car != null)
            {
                float v = Mathf.Min(16f, 2f + _driveOff * 5f);
                var pos = _car.transform.position + _route.dir * v * dt;
                _car.PushRemoteState(pos, Quaternion.LookRotation(_route.dir, Vector3.up), _route.dir * v, 0f, false, true, false);
            }
            if (_driveOff > 7f || _car == null) Finish();
        }

        void Finish()
        {
            _ended = true;
            PoliceDispatch.Ended(this, _arrived);
            Destroy(gameObject);
        }

        void OnKilled(BountyTarget t)
        {
            if (Phase != BackupPhase.OnScene || t == null) return;
            var p = Player;
            if (p != null && Flat(t.transform.position - p.position).magnitude > 70f) return;
            string who = t.Definition != null ? t.Definition.subjectName : "Suspect";
            PoliceDispatch.Radio($"{Unit}: {who} is down. Nice work, hunter.");
        }

        void ScanHostiles(Vector3 around)
        {
            _hostiles.Clear();
            foreach (var t in FindObjectsByType<BountyTarget>(FindObjectsSortMode.None))
                if (t != null && t.IsAlive && Flat(t.transform.position - around).magnitude < 60f) _hostiles.Add(t);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        // ================================================================== the cruiser

        bool SpawnCar()
        {
            try
            {
                var model = CityCarFactory.Get(CityCarFactory.Kind.Sedan);
                var paint = DistrictMaterials.Lit(new Color(0.03f, 0.035f, 0.05f), 0.55f, 0.75f);
                var roof = DistrictMaterials.Lit(new Color(0.92f, 0.93f, 0.95f), 0.2f, 0.7f);
                _car = CityVehicle.Create(model, paint, roof, true, transform, "Police Cruiser - " + Unit);
                _car.scriptedPose = true;
                _car.transform.SetPositionAndRotation(_route.Point(_route.s0), Quaternion.LookRotation(_route.dir, Vector3.up));
                _car.EnterRemote();
                _car.SetLights(true);

                var cabin = model.cabinBox;
                var lower = model.lowerBox;
                float roofY = cabin.center.y + cabin.size.y * 0.5f;
                float rz = cabin.center.z + cabin.size.z * 0.1f;
                // Light bar: red / blue heads either side of a dark housing.
                Box(_car.transform, "Light Bar", new Vector3(0f, roofY + 0.05f, rz), new Vector3(1.15f, 0.08f, 0.26f), DistrictMaterials.Lit(new Color(0.05f, 0.05f, 0.06f), 0.3f, 0.6f));
                _red = Box(_car.transform, "Beacon Red", new Vector3(-0.32f, roofY + 0.13f, rz), new Vector3(0.46f, 0.1f, 0.22f), DistrictMaterials.Glow(new Color(1f, 0.08f, 0.1f), 7f));
                _blue = Box(_car.transform, "Beacon Blue", new Vector3(0.32f, roofY + 0.13f, rz), new Vector3(0.46f, 0.1f, 0.22f), DistrictMaterials.Glow(new Color(0.15f, 0.35f, 1f), 7f));
                // White doors with a blue stripe, and a push bar.
                float side = lower.size.x * 0.5f + 0.012f;
                var white = DistrictMaterials.Lit(new Color(0.9f, 0.91f, 0.93f), 0.2f, 0.65f);
                for (int s = -1; s <= 1; s += 2)
                {
                    Box(_car.transform, "Door Panel", new Vector3(s * side, lower.center.y + lower.size.y * 0.1f, lower.center.z + lower.size.z * 0.05f), new Vector3(0.02f, lower.size.y * 0.62f, lower.size.z * 0.42f), white);
                    Box(_car.transform, "Stripe", new Vector3(s * (side + 0.006f), lower.center.y + lower.size.y * 0.02f, lower.center.z), new Vector3(0.012f, 0.07f, lower.size.z * 0.94f), DistrictMaterials.Glow(PoliceDispatch.Blue, 1.6f));
                }
                Box(_car.transform, "Push Bar", new Vector3(0f, lower.center.y - lower.size.y * 0.05f, lower.center.z + lower.size.z * 0.5f + 0.09f), new Vector3(lower.size.x * 0.55f, lower.size.y * 0.5f, 0.06f), DistrictMaterials.Lit(new Color(0.04f, 0.04f, 0.045f), 0.5f, 0.4f));

                var lg = new GameObject("Beacon Light");
                lg.transform.SetParent(_car.transform, false);
                lg.transform.localPosition = new Vector3(0f, roofY + 0.45f, rz);
                _beacon = lg.AddComponent<Light>();
                _beacon.type = LightType.Point;
                _beacon.range = 18f;
                _beacon.intensity = 6f;
                _beacon.shadows = LightShadows.None;

                _siren = _car.gameObject.AddComponent<AudioSource>();
                _siren.clip = SirenClip;
                _siren.loop = true;
                _siren.spatialBlend = 1f;
                _siren.minDistance = 10f;
                _siren.maxDistance = 240f;
                _siren.rolloffMode = AudioRolloffMode.Linear;
                _siren.volume = 0.5f * HUDAudio.Volume;
                _siren.dopplerLevel = 0.6f;
                _siren.Play();

                MinimapMarker.Add(_car.gameObject, MinimapIcon.Car, PoliceDispatch.Blue, "", "Police - " + Unit, true, 22f, 6);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (_car != null) Destroy(_car.gameObject);
                _car = null;
                return false;
            }
        }

        void Flash()
        {
            if (_red == null || _blue == null) return;
            // Double flash: red red, blue blue.
            float c = Mathf.Repeat(Time.time * 2.2f, 1f);
            bool redOn = (c < 0.12f) || (c > 0.2f && c < 0.32f);
            bool blueOn = (c > 0.5f && c < 0.62f) || (c > 0.7f && c < 0.82f);
            _red.enabled = redOn;
            _blue.enabled = blueOn;
            if (_beacon != null)
            {
                _beacon.enabled = redOn || blueOn;
                _beacon.color = redOn ? new Color(1f, 0.12f, 0.15f) : new Color(0.2f, 0.4f, 1f);
            }
        }

        Vector3 DoorPoint(int index)
        {
            if (_car == null) return _scene + Vector3.right * (index == 0 ? -12f : 12f);
            var t = _car.transform;
            float side = _car.Model.lowerBox.size.x * 0.5f + 0.55f;
            var p = t.position + t.right * (index == 0 ? -side : side) + t.forward * 0.3f;
            p.y = t.position.y;
            return p;
        }

        void SpawnOfficers()
        {
            var p = Player;
            var player = p != null ? p.position : _scene;
            bool walkUp = false;
            if (_car != null)
            {
                _awayFromCar = Flat(player - _car.transform.position);
                _awayFromCar = _awayFromCar.sqrMagnitude > 0.01f ? _awayFromCar.normalized : _car.transform.forward;
                // Out of the doors if they can see the hunter from the car, else they come round a corner nearby.
                var a = _car.transform.position + Vector3.up * 1.3f;
                var b = player + Vector3.up * 1.3f;
                walkUp = (b - a).magnitude < 60f && !Blocked(a, b);
            }
            string[] names = { "Officer Reyes", "Officer Novak", "Officer Okafor", "Officer Brandt", "Sgt. Morales", "Officer Lindqvist", "Officer Haddad", "Officer Tanaka", "Officer Kowalski", "Sgt. Duarte" };
            int n0 = UnityEngine.Random.Range(0, names.Length);
            for (int i = 0; i < 2; i++)
            {
                var start = walkUp ? DoorPoint(i) : Nearby(player, i);
                var o = PoliceOfficerUnit.Create(this, i, names[(n0 + i * 3) % names.Length], start, Quaternion.LookRotation(Flat(player - start).sqrMagnitude > 0.01f ? Flat(player - start) : Vector3.forward));
                _officers.Add(o);
            }
        }

        /// <summary>Somewhere a few metres from the hunter with a clear line to them (indoors, round a corner).</summary>
        static Vector3 Nearby(Vector3 player, int i)
        {
            for (int k = 0; k < 12; k++)
            {
                var dir = Quaternion.Euler(0f, k * 30f + 15f + i * 90f, 0f) * Vector3.forward;
                var o = player + Vector3.up * 0.9f;
                if (!Physics.Raycast(o, dir, 6f, ~0, QueryTriggerInteraction.Ignore)) return player + dir * 4.5f;
            }
            return player + Vector3.right * (i == 0 ? 1.5f : -1.5f);
        }

        static bool Blocked(Vector3 a, Vector3 b)
        {
            if (!Physics.Linecast(a, b, out var hit, ~(1 << BountyStudio.Layer), QueryTriggerInteraction.Ignore)) return false;
            var p = Player;
            return p == null || !hit.collider.transform.IsChildOf(p);
        }

        static Renderer Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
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
            return r;
        }

        static AudioClip _sirenClip;
        /// <summary>A rising and falling police wail (synthesised, no audio files).</summary>
        static AudioClip SirenClip
        {
            get
            {
                if (_sirenClip != null) return _sirenClip;
                const int rate = 22050;
                const float len = 3.2f;
                int n = (int)(rate * len);
                var data = new float[n];
                double phase = 0;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)rate;
                    float sweep = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * t / len);
                    float f = 620f + 780f * sweep * sweep;
                    phase += 2.0 * Math.PI * f / rate;
                    float s = (float)Math.Sin(phase);
                    data[i] = 0.3f * (s + 0.3f * (float)Math.Sin(phase * 2.0));
                }
                _sirenClip = AudioClip.Create("Police Siren", n, 1, rate, false);
                _sirenClip.SetData(data, 0);
                return _sirenClip;
            }
        }
    }
}
