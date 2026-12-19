using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// A traction elevator: jerk-limited (S-curve) motion between stops, automatic car + landing doors with an
    /// obstruction sensor, collective-selective dispatching (car calls and up/down hall calls), floor indicators,
    /// lit buttons, a motor hum and an arrival chime. The car is a moving platform the player rides on.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class CityElevator : MonoBehaviour
    {
        public enum State { Idle, Opening, Open, Closing, Moving }

        /// <summary>Every elevator in the world, in creation order (the same on every machine: co-op addresses them by index).</summary>
        public static readonly List<CityElevator> All = new List<CityElevator>();
        public int NetIndex => All.IndexOf(this);

        /// <summary>Host: something everyone must see changed (calls, doors, arrival). Co-op sends the state right away.</summary>
        public static event System.Action<CityElevator> NetDirty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { All.Clear(); NetDirty = null; }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);

        [Header("Stops")]
        public float[] stopHeights;          // world Y of the car floor at each stop
        public string[] stopNames;           // "L", "2", ... "R"

        [Header("Parts")]
        public Transform car;
        public Transform carDoorLeft, carDoorRight;
        public Transform[] landingDoorLeft, landingDoorRight;
        public CitySegmentDisplay carDisplay;
        public CitySegmentDisplay[] hallDisplays;
        public List<CityElevatorButton> buttons = new List<CityElevatorButton>();
        public AudioSource humSource, chimeSource;
        [Tooltip("World-space box in front of the doors (local to each stop: centre offset from the stop's door sill).")]
        public Vector3 doorSensorSize = new Vector3(1.3f, 2.0f, 1.2f);
        public Vector3 doorSillLocal;        // door centre relative to the car origin (local)

        [Header("Drive")]
        public float maxSpeed = 2.5f;        // m/s
        public float maxAcceleration = 1.0f; // m/s^2
        public float maxJerk = 1.6f;         // m/s^3
        [Header("Doors")]
        public float doorPanelTravel = 0.58f;
        public float doorSpeed = 0.55f;      // m/s per panel
        public float dwellTime = 4f;
        public float startStop = 0;

        // ---- runtime state ----
        public State CurrentState { get; private set; } = State.Idle;
        public int CurrentStop { get; private set; }
        public int Direction { get; private set; }   // +1 up, -1 down, 0 none
        public float Velocity => _velocity;
        public int StopCount => stopHeights != null ? stopHeights.Length : 0;

        bool[] _carCalls, _hallUp, _hallDown;
        float _carY, _velocity, _accel, _doorT, _dwell, _settleT = 10f;
        int _target = -1;
        bool _closeRequested;
        Vector3 _carDoorLClosed, _carDoorRClosed;
        Vector3[] _landLClosed, _landRClosed;
        CityMovingPlatform _platform;
        float _flash;

        void Awake()
        {
            int n = StopCount;
            _carCalls = new bool[n]; _hallUp = new bool[n]; _hallDown = new bool[n];
            CurrentStop = Mathf.Clamp(Mathf.RoundToInt(startStop), 0, Mathf.Max(0, n - 1));
            _carY = n > 0 ? stopHeights[CurrentStop] : car.position.y;
            _platform = car.GetComponent<CityMovingPlatform>();
            if (_platform == null) _platform = car.gameObject.AddComponent<CityMovingPlatform>();
            if (carDoorLeft != null) _carDoorLClosed = carDoorLeft.localPosition;
            if (carDoorRight != null) _carDoorRClosed = carDoorRight.localPosition;
            _landLClosed = new Vector3[n]; _landRClosed = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                if (landingDoorLeft != null && i < landingDoorLeft.Length && landingDoorLeft[i] != null) _landLClosed[i] = landingDoorLeft[i].localPosition;
                if (landingDoorRight != null && i < landingDoorRight.Length && landingDoorRight[i] != null) _landRClosed[i] = landingDoorRight[i].localPosition;
            }
            PlaceCar(0f);
            _platform.ResetTracking();
        }

        // =====================================================================================
        //  Requests (called by buttons)
        // =====================================================================================

        /// <summary>
        /// A button was pushed (by anyone). In a co-op guest's game the press goes to the host, whose elevator
        /// everyone rides; offline / on the host it acts right away.
        /// </summary>
        public void Press(CityElevatorButton.Kind kind, int stop)
        {
            if (CityNet.IsClient && CityNet.ElevatorPress != null)
            {
                CityNet.ElevatorPress(NetIndex, (int)kind, stop);
                return;
            }
            switch (kind)
            {
                case CityElevatorButton.Kind.CarCall: PressCarButton(stop); break;
                case CityElevatorButton.Kind.HallUp: PressHallButton(stop, 1); break;
                case CityElevatorButton.Kind.HallDown: PressHallButton(stop, -1); break;
                case CityElevatorButton.Kind.Open: RequestOpen(); break;
                case CityElevatorButton.Kind.Close: RequestClose(); break;
            }
            NetDirty?.Invoke(this);
        }

        public void PressCarButton(int stop)
        {
            if (stop < 0 || stop >= StopCount) return;
            if (stop == CurrentStop && CurrentState != State.Moving) { RequestOpen(); return; }
            _carCalls[stop] = true;
        }

        public void PressHallButton(int stop, int dir)
        {
            if (stop < 0 || stop >= StopCount) return;
            if (stop == CurrentStop && CurrentState != State.Moving) { RequestOpen(); return; }
            if (dir > 0) _hallUp[stop] = true; else _hallDown[stop] = true;
        }

        public void RequestOpen()
        {
            if (CurrentState == State.Moving) return;
            _closeRequested = false;
            if (CurrentState == State.Closing || CurrentState == State.Idle) CurrentState = State.Opening;
            else if (CurrentState == State.Open) _dwell = Mathf.Max(_dwell, dwellTime);
        }

        public void RequestClose()
        {
            if (CurrentState == State.Open) _closeRequested = true;
        }

        // =====================================================================================
        //  Co-op: the host's elevator is the real one
        // =====================================================================================

        public struct NetState
        {
            public byte state, stop;
            public sbyte direction;
            public float carY, velocity, doorT;
            public ulong carCalls, hallUp, hallDown;
        }

        static ulong Mask(bool[] a)
        {
            ulong m = 0;
            for (int i = 0; i < a.Length && i < 64; i++) if (a[i]) m |= 1UL << i;
            return m;
        }

        static void Unmask(ulong m, bool[] a)
        {
            for (int i = 0; i < a.Length && i < 64; i++) a[i] = (m & (1UL << i)) != 0;
        }

        public NetState CaptureNetState() => new NetState
        {
            state = (byte)CurrentState, stop = (byte)CurrentStop, direction = (sbyte)Direction,
            carY = _carY, velocity = _velocity, doorT = _doorT,
            carCalls = Mask(_carCalls), hallUp = Mask(_hallUp), hallDown = Mask(_hallDown),
        };

        NetState _net;
        float _netTime = -1f;

        /// <summary>Guest: the host's elevator state (<paramref name="age"/> seconds old).</summary>
        public void ApplyNetState(NetState s, float age)
        {
            if (_carCalls == null) return;
            var prevState = CurrentState;
            _net = s;
            _netTime = Time.unscaledTime - Mathf.Clamp(age, 0f, 0.5f);
            CurrentState = (State)s.state;
            CurrentStop = Mathf.Clamp(s.stop, 0, Mathf.Max(0, StopCount - 1));
            Direction = s.direction;
            Unmask(s.carCalls, _carCalls);
            Unmask(s.hallUp, _hallUp);
            Unmask(s.hallDown, _hallDown);
            if (prevState == State.Moving && CurrentState != State.Moving)
            {
                _settleT = 0f;
                if (chimeSource != null && chimeSource.clip != null) chimeSource.Play();
                AnnounceArrival();
            }
            // Big disagreement (just joined): jump straight there.
            if (Mathf.Abs(s.carY - _carY) > 3f) { _carY = s.carY; _velocity = s.velocity; }
            if (Mathf.Abs(s.doorT - _doorT) > 0.5f) _doorT = s.doorT;
        }

        /// <summary>Guest frame: follow the host's car smoothly (riders move with it) and its doors.</summary>
        void UpdateRemote(float dt)
        {
            if (_netTime < 0f) return;
            float since = Time.unscaledTime - _netTime;
            float targetY = _net.state == (byte)State.Moving ? _net.carY + _net.velocity * Mathf.Min(since, 0.4f) : _net.carY;
            if (_net.state == (byte)State.Moving && StopCount > 0)
            {
                // Never overshoot past the stop range.
                targetY = Mathf.Clamp(targetY, stopHeights[0], stopHeights[StopCount - 1]);
            }
            float k = 1f - Mathf.Exp(-dt * 10f);
            float newY = Mathf.Lerp(_carY, targetY, k);
            _velocity = dt > 0f ? (newY - _carY) / dt : 0f;
            _carY = newY;
            // Doors run at the host's speed, so animating towards the host's phase keeps them in step.
            var st = (State)_net.state;
            bool opening = st == State.Opening || st == State.Open;
            _doorT = Mathf.MoveTowards(_doorT, opening ? 1f : 0f, dt * doorSpeed / doorPanelTravel);
        }

        public void FlashButton() => _flash = 0.35f;

        /// <summary>The name on the button for a stop ("L", "12", "R").</summary>
        public string StopName(int stop) =>
            stopNames != null && stop >= 0 && stop < stopNames.Length ? stopNames[stop] : (stop + 1).ToString();

        /// <summary>"the lobby", "the roof" or "floor 12" (for the HUD).</summary>
        public string FloorPhrase(int stop)
        {
            string n = StopName(stop);
            return n == "L" ? "the lobby" : n == "R" ? "the roof" : "floor " + n;
        }

        /// <summary>Is the local player standing in the car?</summary>
        public bool LocalRiderInside()
        {
            var pc = CityPlayerController.Active;
            if (pc == null || car == null) return false;
            var l = car.InverseTransformPoint(pc.transform.position);
            return Mathf.Abs(l.x) < 1.2f && Mathf.Abs(l.z) < 1.2f && l.y > -0.5f && l.y < 2.6f;
        }

        /// <summary>Riding the car: the HUD names the floor it just stopped at.</summary>
        void AnnounceArrival()
        {
            if (!LocalRiderInside()) return;
            GameHUD.HUDMessages.Show(char.ToUpperInvariant(FloorPhrase(CurrentStop)[0]) + FloorPhrase(CurrentStop).Substring(1) + ": doors opening", GameHUD.HUDTheme.Accent);
        }

        public bool IsCarCallLit(int stop) => stop >= 0 && stop < StopCount && _carCalls[stop];
        public bool IsHallLit(int stop, int dir) => stop >= 0 && stop < StopCount && (dir > 0 ? _hallUp[stop] : _hallDown[stop]);
        public bool AnyFlash => _flash > 0f;

        // =====================================================================================
        //  Main loop (runs before the player so the platform delta is ready)
        // =====================================================================================

        State _lastState;
        int _lastStop, _lastDir;

        void Update()
        {
            float dt = Time.deltaTime;
            if (_flash > 0f) _flash -= dt;
            if (CityNet.IsClient && _netTime >= 0f)
            {
                // A guest's elevator shows the host's (everyone rides the same car).
                UpdateRemote(dt);
                _settleT += dt;
                PlaceCar(SettleOffset());
                ApplyDoors();
                UpdateIndicators();
                UpdateAudio();
                return;
            }
            switch (CurrentState)
            {
                case State.Idle: UpdateIdle(); break;
                case State.Opening:
                    _doorT = Mathf.MoveTowards(_doorT, 1f, dt * doorSpeed / doorPanelTravel);
                    if (_doorT >= 1f) { CurrentState = State.Open; _dwell = dwellTime; _closeRequested = false; }
                    break;
                case State.Open:
                    ClearCallsAt(CurrentStop, false);
                    _dwell -= dt;
                    bool blocked = DoorwayBlocked();
                    if (blocked) _dwell = Mathf.Max(_dwell, 1.2f);
                    else if (_closeRequested) _dwell = 0f;
                    if (_dwell <= 0f) CurrentState = State.Closing;
                    break;
                case State.Closing:
                    if (DoorwayBlocked() || _carCalls[CurrentStop]) { _carCalls[CurrentStop] = false; CurrentState = State.Opening; break; }
                    _doorT = Mathf.MoveTowards(_doorT, 0f, dt * doorSpeed / doorPanelTravel);
                    if (_doorT <= 0f) CurrentState = State.Idle;
                    break;
                case State.Moving: UpdateMoving(dt); break;
            }
            _settleT += dt;
            PlaceCar(SettleOffset());
            ApplyDoors();
            UpdateIndicators();
            UpdateAudio();
            if (CurrentState != _lastState || CurrentStop != _lastStop || Direction != _lastDir)
            {
                _lastState = CurrentState; _lastStop = CurrentStop; _lastDir = Direction;
                NetDirty?.Invoke(this);
            }
        }

        /// <summary>Leaving a co-op world as a guest: carry on from where the host's elevator was, with no calls.</summary>
        public void TakeOverAuthority()
        {
            _netTime = -1f;
            if (_carCalls == null) return;
            for (int i = 0; i < StopCount; i++) { _carCalls[i] = _hallUp[i] = _hallDown[i] = false; }
            if (CurrentState == State.Moving)
            {
                _target = NearestStop(_carY);
                _carCalls[_target] = true;
            }
        }

        void UpdateIdle()
        {
            if (_carCalls[CurrentStop] || _hallUp[CurrentStop] || _hallDown[CurrentStop])
            {
                ClearCallsAt(CurrentStop, false);
                CurrentState = State.Opening;
                return;
            }
            int next = NextTarget();
            if (next < 0) { Direction = 0; return; }
            _target = next;
            Direction = stopHeights[next] > _carY ? 1 : -1;
            _velocity = 0f; _accel = 0f;
            CurrentState = State.Moving;
        }

        /// <summary>Collective selective control: keep going in the current direction while there is work ahead.</summary>
        int NextTarget()
        {
            int n = StopCount;
            int dir = Direction != 0 ? Direction : 0;
            if (dir != 0)
            {
                int ahead = ScanAhead(dir);
                if (ahead >= 0) return ahead;
                int behind = ScanAhead(-dir);
                if (behind >= 0) { Direction = -dir; return behind; }
                return -1;
            }
            int best = -1; float bestD = float.MaxValue;
            for (int i = 0; i < n; i++)
                if (_carCalls[i] || _hallUp[i] || _hallDown[i])
                {
                    float d = Mathf.Abs(stopHeights[i] - _carY);
                    if (d < bestD) { bestD = d; best = i; }
                }
            return best;
        }

        int ScanAhead(int dir)
        {
            int n = StopCount;
            // Nearest car call or same-direction hall call ahead.
            for (int i = CurrentStop + dir; i >= 0 && i < n; i += dir)
                if (_carCalls[i] || (dir > 0 ? _hallUp[i] : _hallDown[i])) return i;
            // Otherwise the farthest opposite-direction hall call ahead (pick it up, then reverse).
            int start = dir > 0 ? n - 1 : 0;
            for (int i = start; dir > 0 ? i > CurrentStop : i < CurrentStop; i -= dir)
                if (_hallUp[i] || _hallDown[i]) return i;
            return -1;
        }

        void UpdateMoving(float dt)
        {
            // Re-target to a closer stop ahead if someone called it and we can still stop comfortably.
            for (int i = 0; i < StopCount; i++)
            {
                bool wanted = _carCalls[i] || (Direction > 0 ? _hallUp[i] : _hallDown[i]);
                if (!wanted || i == _target) continue;
                float di = (stopHeights[i] - _carY) * Direction;
                float dt0 = (stopHeights[_target] - _carY) * Direction;
                if (di > StoppingDistance() + 0.05f && di < dt0) _target = i;
            }

            float target = stopHeights[_target];
            float remaining = (target - _carY) * Direction;            // >0 while approaching
            // Velocity we may have at this distance and still stop (with jerk margin), capped at max speed.
            float vAllowed = Mathf.Min(maxSpeed, Mathf.Sqrt(2f * maxAcceleration * Mathf.Max(0f, remaining - 0.004f)) * 0.92f);
            if (remaining < 0.35f) vAllowed = Mathf.Max(vAllowed, 0.08f * Mathf.Clamp01(remaining / 0.05f)); // leveling crawl
            float vWanted = vAllowed * Direction;
            float aWanted = Mathf.Clamp((vWanted - _velocity) / Mathf.Max(dt, 1e-4f), -maxAcceleration, maxAcceleration);
            _accel = Mathf.MoveTowards(_accel, aWanted, maxJerk * dt);
            _velocity += _accel * dt;
            if (_velocity * Direction < 0f) _velocity = 0f;
            if (Mathf.Abs(_velocity) > maxSpeed) { _velocity = Mathf.Sign(_velocity) * maxSpeed; _accel = 0f; }
            float step = _velocity * dt;

            if (Mathf.Abs(step) >= Mathf.Abs(target - _carY) || remaining <= 0.002f)
            {
                _carY = target;
                Arrive();
                return;
            }
            _carY += step;
            CurrentStop = NearestStop(_carY);
        }

        float StoppingDistance() => _velocity * _velocity / (2f * maxAcceleration) + Mathf.Abs(_velocity) * (maxAcceleration / maxJerk);

        void Arrive()
        {
            _velocity = 0f; _accel = 0f;
            CurrentStop = _target;
            _target = -1;
            // Keep the direction only if there is more work that way (for hall lantern & call clearing).
            bool moreAhead = Direction != 0 && ScanAheadStrict(Direction);
            ClearCallsAt(CurrentStop, moreAhead);
            if (!moreAhead) Direction = ScanAheadStrict(-Direction) ? -Direction : 0;
            _settleT = 0f;
            if (chimeSource != null && chimeSource.clip != null) chimeSource.Play();
            CurrentState = State.Opening;
            AnnounceArrival();
        }

        bool ScanAheadStrict(int dir)
        {
            if (dir == 0) return false;
            for (int i = CurrentStop + dir; i >= 0 && i < StopCount; i += dir)
                if (_carCalls[i] || _hallUp[i] || _hallDown[i]) return true;
            return false;
        }

        void ClearCallsAt(int stop, bool onlyDirection)
        {
            _carCalls[stop] = false;
            if (!onlyDirection || Direction == 0) { _hallUp[stop] = false; _hallDown[stop] = false; }
            else if (Direction > 0) _hallUp[stop] = false;
            else _hallDown[stop] = false;
        }

        int NearestStop(float y)
        {
            int best = 0; float bestD = float.MaxValue;
            for (int i = 0; i < StopCount; i++)
            {
                float d = Mathf.Abs(stopHeights[i] - y);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        /// <summary>Small damped bounce of the rope suspension after the car stops.</summary>
        float SettleOffset() => _settleT < 2f ? -0.012f * Mathf.Exp(-_settleT * 5f) * Mathf.Cos(_settleT * 22f) : 0f;

        void PlaceCar(float offset)
        {
            var p = car.position;
            p.y = _carY + offset;
            _platform.MoveTo(p);
        }

        readonly List<Vector3> _people = new List<Vector3>(4);

        /// <summary>Someone (the local player or another player in co-op) is standing in the doorway.</summary>
        bool DoorwayBlocked()
        {
            var sill = car.TransformPoint(doorSillLocal);
            var inv = Quaternion.Inverse(car.rotation);
            foreach (var p in CityNet.PeoplePositions(_people))
            {
                var local = inv * (p + Vector3.up * 0.9f - sill);
                if (Mathf.Abs(local.x) < doorSensorSize.x * 0.5f && Mathf.Abs(local.y - 0.9f) < doorSensorSize.y * 0.5f &&
                    Mathf.Abs(local.z) < doorSensorSize.z * 0.5f) return true;
            }
            return false;
        }

        void ApplyDoors()
        {
            float e = Mathf.SmoothStep(0f, 1f, _doorT);
            float travel = doorPanelTravel * e;
            if (carDoorLeft != null) carDoorLeft.localPosition = _carDoorLClosed + Vector3.left * travel;
            if (carDoorRight != null) carDoorRight.localPosition = _carDoorRClosed + Vector3.right * travel;
            for (int i = 0; i < StopCount; i++)
            {
                float t = (i == CurrentStop && CurrentState != State.Moving) ? travel : 0f;
                if (landingDoorLeft != null && i < landingDoorLeft.Length && landingDoorLeft[i] != null)
                    landingDoorLeft[i].localPosition = _landLClosed[i] + Vector3.left * t;
                if (landingDoorRight != null && i < landingDoorRight.Length && landingDoorRight[i] != null)
                    landingDoorRight[i].localPosition = _landRClosed[i] + Vector3.right * t;
            }
        }

        void UpdateIndicators()
        {
            string arrow = Direction > 0 ? "^" : Direction < 0 ? "v" : " ";
            string text = (stopNames != null && CurrentStop < stopNames.Length ? stopNames[CurrentStop] : (CurrentStop + 1).ToString()) + arrow;
            if (carDisplay != null) carDisplay.SetText(text);
            if (hallDisplays != null)
                foreach (var d in hallDisplays) if (d != null) d.SetText(text);
            foreach (var b in buttons) if (b != null) b.RefreshLight(this);
        }

        void UpdateAudio()
        {
            if (humSource == null) return;
            float k = Mathf.Abs(_velocity) / Mathf.Max(0.01f, maxSpeed);
            humSource.volume = Mathf.Lerp(humSource.volume, 0.05f + 0.35f * k, 0.1f);
            humSource.pitch = 0.8f + 0.4f * k;
        }

        void OnDrawGizmosSelected()
        {
            if (stopHeights == null || car == null) return;
            Gizmos.color = Color.yellow;
            foreach (var y in stopHeights) Gizmos.DrawWireCube(new Vector3(car.position.x, y + 1.3f, car.position.z), new Vector3(2.2f, 2.6f, 2.2f));
        }
    }
}
