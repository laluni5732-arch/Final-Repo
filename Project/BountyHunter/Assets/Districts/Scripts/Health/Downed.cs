using System.Collections.Generic;
using Bounties;
using Coop;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Districts
{
    /// <summary>
    /// Going down instead of dying. Hunters whose health hits zero drop to the ground:
    ///  • in a co-op group with a crewmate still standing, that crewmate can hold Interact next to them to get
    ///    them back up (they have a minute before the EMTs are called anyway);
    ///  • alone, or when the whole group is down, the EMTs come: an ambulance drives up, two paramedics come
    ///    over with a stretcher, and the hunter wakes up in a bed at the hospital in that district, treated,
    ///    with the bill taken from their bank account.
    /// </summary>
    public static class Downed
    {
        internal static DownedController Controller;
        static string _wokeAt = "";
        static float _wokeTime = -999f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Controller = null; _wokeAt = ""; _wokeTime = -999f; ArenaGiveUp = null; }

        /// <summary>
        /// Set while the local hunter is in a story arena: no ambulance gets up there, so when a downed hunter would
        /// call the EMTs (nobody left to revive them, they gave up waiting, or they bled out) this pulls them out instead.
        /// </summary>
        public static System.Action ArenaGiveUp;

        /// <summary>Another hunter is in the same place as us (the streets, or the same arena): only they can get to us.</summary>
        internal static bool SamePlace(CoopPlayer p) => p != null && p.space == Bounties.BountyHunters.LocalSpace;

        /// <summary>The local hunter is down (waiting for help, with the EMTs, or waking up in hospital).</summary>
        public static bool IsDown => Controller != null && Controller.Phase != DownPhase.None;
        /// <summary>The EMTs have the local hunter (a crewmate can no longer revive them).</summary>
        public static bool WithEmts => Controller != null && Controller.Phase >= DownPhase.Emts;

        /// <summary>Did the local hunter just wake up at this hospital (the doctor says so)?</summary>
        public static bool WokeAt(string facilityId) => !string.IsNullOrEmpty(facilityId) && _wokeAt == facilityId && Time.time - _wokeTime < 90f;

        internal static void MarkWoke(string facilityId) { _wokeAt = facilityId ?? ""; _wokeTime = Time.time; }

        /// <summary><see cref="PlayerHealth.DeathHandler"/>: the local hunter goes down instead of respawning.</summary>
        public static bool HandleDeath(PlayerHealth hp)
        {
            if (hp == null || hp.gameObject != CityPlayerSpawner.Player) return false;
            if (!CityZones.HasLayout || Controller == null) return false;   // no districts: the old timed respawn
            Controller.GoDown(hp);
            return true;
        }

        /// <summary>A crewmate (co-op) got the local hunter back up.</summary>
        public static void ReviveFromCrew(string by)
        {
            if (Controller != null) Controller.RevivedBy(string.IsNullOrEmpty(by) ? "Your crewmate" : by);
        }
    }

    public enum DownPhase { None, Waiting, Emts, Hospital }

    /// <summary>Runs the downed state, the EMT call and the hospital wake-up for the local hunter, and reviving crewmates.</summary>
    [DefaultExecutionOrder(10000)]   // the camera pose is set after the player controller's
    public class DownedController : MonoBehaviour
    {
        public const float BleedOut = 60f, ReviveHold = 3f, CallHold = 1.5f, ReviveRange = 2.3f;
        /// <summary>A crewmate further away than this on the streets can't get to you in time: the EMTs are called.</summary>
        const float CrewHelpRange = 250f;

        public DownPhase Phase { get; private set; }

        PlayerHealth _hp;
        Vector3 _downPos;
        float _downAt, _hold, _lowered;
        bool _camSaved, _restoringCam;
        Vector3 _camPos, _riseFromPos;
        Quaternion _camRot, _riseFromRot;
        float _rising;
        EmtCall _call;
        Facility _hospital;
        int _bed;
        float _phaseT, _hospitalAt;
        bool _inBed, _gaveUp;

        // Reviving others.
        CoopPlayer _reviving;
        float _reviveT;
        readonly HashSet<byte> _knownDown = new HashSet<byte>();

        // UI.
        Canvas _canvas;
        CanvasGroup _group;
        Image _vignette, _bar, _barBack;
        Text _title, _status, _hint;
        GUIStyle _style;

        void Awake()
        {
            Downed.Controller = this;
            BuildUI();
        }

        void OnDestroy()
        {
            if (Downed.Controller == this) Downed.Controller = null;
            _call?.Dispose();
            if (_canvas != null) Destroy(_canvas.gameObject);
        }

        // ================================================================== going down

        internal void GoDown(PlayerHealth hp)
        {
            // Downed at the wheel (shot, crashed): out of the car first, so the camera saved below is the one on foot
            // and the body lies beside the car, not in the seat.
            var drv = CityPlayerDriver.Local;
            if (drv != null && drv.InVehicle && drv.gameObject == hp.gameObject) drv.Exit(true);
            _hp = hp;
            _downPos = hp.transform.position;
            _downAt = Time.time;
            _hold = 0f;
            _inBed = false;
            SaveCamera();
            _lowered = 0f;
            _restoringCam = false;
            _rising = 0f;
            _gaveUp = false;
            bool crew = CrewCanHelp();
            Phase = DownPhase.Waiting;
            _phaseT = 0f;
            HUDAudio.Play(HUDAudio.SegmentBreak, 1f, 0.6f);
            if (crew) HUDMessages.Show("You're down!  Hold on: a crewmate can get you back up.", HUDTheme.Hot);
            else if (Downed.ArenaGiveUp == null) HUDMessages.Show("You're down!  Calling the EMTs...", HUDTheme.Hot);
            Progression.PlayerProgress.AddStat("times_downed", 1);
        }

        /// <summary>Is there another hunter in the co-op group still on their feet?</summary>
        static bool CrewCanHelp()
        {
            if (!CoopSession.IsMultiplayer) return false;
            foreach (var p in CoopSession.Players)
                if (!p.isLocal && p.hasState && p.Alive && (p.flags & CoopPlayer.FlagAway) == 0 && Downed.SamePlace(p) &&
                    (p.space != 0 || (p.position - LocalPlayer.Position).sqrMagnitude < CrewHelpRange * CrewHelpRange)) return true;
            return false;
        }

        internal void RevivedBy(string by)
        {
            if (Phase != DownPhase.Waiting && Phase != DownPhase.Emts) return;
            if (ScreenFade.Busy) return;   // already being carried off
            var hp = _hp != null ? _hp : LocalPlayer.Health;
            if (hp == null || hp.IsAlive) return;
            hp.Revive(hp.Max * 0.35f);
            _call?.Dismiss();
            _call = null;
            Phase = DownPhase.None;
            _restoringCam = true;
            HUDAudio.Play(HUDAudio.HealSound);
            HUDMessages.Show(by + " got you back up!", HUDTheme.Heal);
        }

        void CallEmts()
        {
            if (Phase != DownPhase.Waiting) return;
            if (Downed.ArenaGiveUp != null)
            {
                // In a mission arena: out to the street instead (once; the mission's pull-out revives us there).
                if (_gaveUp) return;
                _gaveUp = true;
                try { Downed.ArenaGiveUp(); }
                catch (System.Exception e) { Debug.LogException(e); }
                return;
            }
            Phase = DownPhase.Emts;
            _phaseT = 0f;
            _hospital = CityFacilities.HospitalFor(_downPos);
            _call = new EmtCall(_downPos, LocalPlayer.Go != null ? LocalPlayer.Go.transform : null);
            string where = _hospital != null ? _hospital.name : "the nearest hospital";
            HUDMessages.Show("EMTs dispatched from " + where + ".", HospitalColor);
        }

        static readonly Color HospitalColor = new Color(1f, 0.35f, 0.35f);

        // ================================================================== per frame

        void Update()
        {
            float dt = Time.deltaTime;
            var hp = LocalPlayer.Health;
            if (Phase != DownPhase.None && (hp == null || (hp.IsAlive && Phase != DownPhase.Hospital)))
            {
                // Revived by something else (loading a save, a respawn): stand down.
                _call?.Dismiss();
                _call = null;
                Phase = DownPhase.None;
                _restoringCam = true;
            }

            switch (Phase)
            {
                case DownPhase.Waiting:
                {
                    _phaseT += dt;
                    bool crew = CrewCanHelp();
                    bool held = !CityPlayerController.UIWantsCursor && Keybinds.Held(GameAction.Interact);
                    _hold = held ? _hold + dt : 0f;
                    if (_hold >= CallHold || !crew && _phaseT > 2.5f || Time.time - _downAt > BleedOut) CallEmts();
                    break;
                }
                case DownPhase.Emts:
                    _phaseT += dt;
                    if (_call != null)
                    {
                        _call.Tick(dt);
                        if (_call.ReadyToCarry || _phaseT > 40f) CarryOff();
                    }
                    else if (_phaseT > 4f) CarryOff();
                    break;
                case DownPhase.Hospital:
                    _phaseT += dt;
                    if (_inBed && _phaseT > 3.2f) GetUp();
                    else if (Time.time - _hospitalAt > 25f && !ScreenFade.Busy)
                    {
                        // The trip to the bed never finished (the fade was cut short, the player was rebuilt):
                        // wake up anyway rather than lie down for ever.
                        Debug.LogWarning("[Downed] The hospital wake-up stalled; getting the hunter up.");
                        if (_inBed) GetUp();
                        else
                        {
                            var h = LocalPlayer.Health;
                            if (h != null && !h.IsAlive) h.Revive(h.Max * 0.6f);
                            Phase = DownPhase.None;
                            _restoringCam = true;
                        }
                    }
                    break;
            }

            UpdateReviveOthers(dt);
            UpdateUI();
        }

        // ================================================================== EMTs → hospital

        void CarryOff()
        {
            if (ScreenFade.Busy) return;
            var hosp = _hospital ?? CityFacilities.HospitalFor(_downPos);
            string caption = hosp != null ? $"<size=20>EMTs rush you to</size>\n{hosp.name.ToUpperInvariant()}" : "<size=20>EMTs rush you to hospital</size>";
            Phase = DownPhase.Hospital;
            _hospitalAt = Time.time;
            _phaseT = -100f;   // wait for the fade
            ScreenFade.Run(1.0f, 1.8f, 1.4f, () =>
            {
                _call?.Dispose();
                _call = null;
                PutInBed(hosp);
            }, caption, () => _phaseT = 0f);
        }

        void PutInBed(Facility hosp)
        {
            _hospital = hosp;
            var go = LocalPlayer.Go;
            if (go == null) return;
            if (hosp == null || hosp.beds.Count == 0)
            {
                // No hospital: wake up where the game started.
                _inBed = false;
                var h = LocalPlayer.Health;
                if (h != null) { h.Revive(h.Max * 0.6f); }
                Phase = DownPhase.None;
                _restoringCam = true;
                return;
            }
            _bed = Random.Range(0, hosp.beds.Count);
            var bed = hosp.beds[_bed];
            var stand = _bed < hosp.standSpots.Count ? hosp.standSpots[_bed] : new Pose(bed.position + bed.rotation * Vector3.right * 1.1f - Vector3.up * 0.6f, bed.rotation);
            // Move the (still downed) body next to the bed; the camera lies on the pillow.
            var cc = go.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            go.transform.SetPositionAndRotation(stand.position, Quaternion.Euler(0f, stand.rotation.eulerAngles.y, 0f));
            if (cc != null) cc.enabled = true;
            var cam = Camera();
            if (cam != null)
            {
                var fwd = bed.rotation * Vector3.forward;
                var head = bed.position - fwd * 0.72f + Vector3.up * 0.28f;
                cam.SetPositionAndRotation(head, Quaternion.LookRotation((fwd * 0.9f + Vector3.up).normalized, fwd));
            }
            _inBed = true;
            Downed.MarkWoke(hosp.id);
            Bill(hosp);
        }

        void Bill(Facility hosp)
        {
            long bill = CityZones.Get(hosp.zone).hospitalBill;
            var acc = NetAccounts.Current;
            long paid = 0;
            if (acc != null && bill > 0)
            {
                paid = System.Math.Min(bill, acc.balance);
                if (paid > 0 && Bank.TryWithdraw(acc, paid, "Hospital: EMT transport and treatment, " + hosp.name, out _)) NetAccounts.MarkChanged();
                else paid = 0;
            }
            string msg = paid >= bill ? $"Treated at {hosp.name}.  Bill: {Bank.Format(bill)}"
                : paid > 0 ? $"Treated at {hosp.name}.  Bill {Bank.Format(bill)}: your account covered {Bank.Format(paid)}"
                : $"Treated at {hosp.name}.  (No money in the account: the hospital wrote it off.)";
            HUDMessages.Show(msg, HospitalColor);
            Progression.PlayerProgress.AddStat("hospital_visits", 1);
        }

        void GetUp()
        {
            _inBed = false;
            var hp = LocalPlayer.Health;
            var hosp = _hospital;
            var cam = Camera();
            Vector3 camPos = cam != null ? cam.position : Vector3.zero;
            Quaternion camRot = cam != null ? cam.rotation : Quaternion.identity;
            if (hp != null && !hp.IsAlive)
            {
                var stand = hosp != null && _bed < hosp.standSpots.Count ? hosp.standSpots[_bed] : new Pose(hp.transform.position, hp.transform.rotation);
                hp.ReviveAt(stand.position, Quaternion.Euler(0f, stand.rotation.eulerAngles.y, 0f), hp.Max * 0.75f);
            }
            Phase = DownPhase.None;
            if (cam != null && cam.parent != null)
            {
                // Rise from where the camera lay on the pillow to standing eye height.
                _riseFromPos = cam.parent.InverseTransformPoint(camPos);
                _riseFromRot = Quaternion.Inverse(cam.parent.rotation) * camRot;
                _rising = 1f;
                cam.localPosition = _riseFromPos;
                cam.localRotation = _riseFromRot;
            }
            else _restoringCam = true;
            HUDMessages.Show("You're patched up.  The doctor wants a word.", HUDTheme.TextMain);
        }

        // ================================================================== camera

        Transform Camera()
        {
            var go = LocalPlayer.Go;
            if (go == null) return null;
            var pc = go.GetComponent<CityPlayerController>();
            return pc != null && pc.playerCamera != null ? pc.playerCamera.transform : null;
        }

        void SaveCamera()
        {
            var cam = Camera();
            if (cam == null || _camSaved) return;
            _camPos = cam.localPosition;
            _camRot = cam.localRotation;
            _camSaved = true;
        }

        void LateUpdate() => UpdateCamera(Time.deltaTime);

        void UpdateCamera(float dt)
        {
            var cam = Camera();
            if (cam == null || !_camSaved) return;
            if (Phase == DownPhase.Waiting || Phase == DownPhase.Emts)
            {
                _lowered = Mathf.MoveTowards(_lowered, 1f, dt * 1.4f);
                float e = Mathf.SmoothStep(0f, 1f, _lowered);
                float sway = Mathf.Sin(Time.time * 0.7f) * 2.5f;
                cam.localPosition = Vector3.Lerp(_camPos, new Vector3(0.15f, 0.32f, 0f), e);
                cam.localRotation = Quaternion.Slerp(_camRot, Quaternion.Euler(-28f + sway, 12f, 72f), e);
            }
            else if (_rising > 0f)
            {
                // Sitting up out of the hospital bed.
                _rising = Mathf.Max(0f, _rising - dt / 1.3f);
                float e = Mathf.SmoothStep(0f, 1f, _rising);
                cam.localPosition = Vector3.Lerp(_camPos, _riseFromPos, e);
                cam.localRotation = Quaternion.Slerp(Quaternion.identity, _riseFromRot, e);
                if (_rising <= 0f)
                {
                    cam.localPosition = _camPos;
                    cam.localRotation = Quaternion.identity;
                    _camSaved = false;
                    _restoringCam = false;
                    _lowered = 0f;
                }
            }
            else if (_restoringCam)
            {
                _lowered = Mathf.MoveTowards(_lowered, 0f, dt * 1.6f);
                float e = Mathf.SmoothStep(0f, 1f, _lowered);
                cam.localPosition = Vector3.Lerp(_camPos, new Vector3(0.15f, 0.32f, 0f), e);
                cam.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(-28f, 12f, 72f), e);
                if (_lowered <= 0f)
                {
                    cam.localPosition = _camPos;
                    _restoringCam = false;
                    _camSaved = false;
                }
            }
        }

        // ================================================================== reviving a crewmate

        void UpdateReviveOthers(float dt)
        {
            if (!CoopSession.IsMultiplayer) { _reviving = null; _reviveT = 0f; _knownDown.Clear(); return; }

            // Call-outs when someone goes down.
            foreach (var p in CoopSession.Players)
            {
                if (p.isLocal || !Downed.SamePlace(p)) continue;
                bool down = p.Downed;
                if (down && _knownDown.Add(p.id))
                    HUDMessages.Show($"{Name(p)} is DOWN!  Get to them and hold {Keybinds.Name(GameAction.Interact)} to revive.", HUDTheme.Hot);
                else if (!down) _knownDown.Remove(p.id);
            }

            var me = LocalPlayer.Go;
            var hp = LocalPlayer.Health;
            CoopPlayer best = null;
            if (me != null && hp != null && hp.IsAlive && CityPlayerController.Active != null && !CityPlayerController.UIWantsCursor &&
                CityPlayerDriver.LocalVehicle == null)
            {
                float bestD = ReviveRange;
                foreach (var p in CoopSession.Players)
                {
                    if (p.isLocal || !p.Downed || !p.hasState || !Downed.SamePlace(p)) continue;
                    var d = p.position - me.transform.position;
                    if (Mathf.Abs(d.y) > 1.6f) continue;
                    d.y = 0f;
                    float m = d.magnitude;
                    if (m < bestD) { bestD = m; best = p; }
                }
            }
            if (best != _reviving) { _reviving = best; _reviveT = 0f; }
            if (_reviving == null) return;
            if (Keybinds.Held(GameAction.Interact))
            {
                _reviveT += dt;
                if (_reviveT >= ReviveHold)
                {
                    CoopSession.SendRevive(_reviving.id);
                    HUDAudio.Play(HUDAudio.HealSound);
                    HUDMessages.Show("You got " + Name(_reviving) + " back up!", HUDTheme.Heal);
                    Progression.PlayerProgress.AddStat("crew_revives", 1);
                    _knownDown.Remove(_reviving.id);
                    _reviving.flags2 = 0;   // until their next state arrives
                    _reviving = null;
                    _reviveT = 0f;
                }
            }
            else _reviveT = Mathf.Max(0f, _reviveT - dt * 2f);
        }

        static string Name(CoopPlayer p) => p != null ? p.profile.DisplayName : "Your crewmate";

        // ================================================================== UI

        void BuildUI()
        {
            var go = new GameObject("Downed UI", typeof(RectTransform)) { layer = 5 };
            DontDestroyOnLoad(go);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 40;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _group = go.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;
            var root = (RectTransform)go.transform;
            _vignette = HUDTheme.Img("Vignette", root, HUDTheme.Vignette, new Color(0.6f, 0f, 0.05f, 0.85f));
            _vignette.type = Image.Type.Simple;
            _vignette.rectTransform.Fill();
            var tint = DeviceUI.Img(root, new Color(0.25f, 0f, 0.02f, 0.25f), null, "Tint");
            tint.rectTransform.FillParent();
            _title = DeviceUI.Text(root, "DOWN", DeviceFonts.Heavy, 70, HUDTheme.Hot, TextAnchor.MiddleCenter, false, "Title");
            _title.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 140f), new Vector2(1000f, 100f));
            DeviceUI.AddGlow(_title, HUDTheme.Hot, 0.8f);
            _status = DeviceUI.Text(root, "", DeviceFonts.BodyBold, 28, HUDTheme.TextMain, TextAnchor.MiddleCenter, true, "Status");
            _status.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1100f, 70f));
            _hint = DeviceUI.Text(root, "", DeviceFonts.Body, 22, HUDTheme.TextDim, TextAnchor.MiddleCenter, true, "Hint");
            _hint.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1100f, 40f));
            _barBack = DeviceUI.Img(root, new Color(0f, 0f, 0f, 0.6f), null, "Bar Back");
            _barBack.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(420f, 8f));
            _bar = DeviceUI.Img(_barBack.rectTransform, HUDTheme.Hot, null, "Bar");
            _bar.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 8f));
        }

        void UpdateUI()
        {
            if (_group == null) return;
            bool show = Phase == DownPhase.Waiting || Phase == DownPhase.Emts;
            _group.alpha = Mathf.MoveTowards(_group.alpha, show ? 1f : 0f, Time.unscaledDeltaTime * (show ? 1.2f : 3f));
            if (!show) return;
            string key = Keybinds.Name(GameAction.Interact);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f);
            _vignette.color = new Color(0.6f, 0f, 0.05f, 0.7f + 0.2f * pulse);
            if (Phase == DownPhase.Waiting)
            {
                float left = Mathf.Max(0f, DownedController.BleedOut - (Time.time - _downAt));
                bool crew = CrewCanHelp();
                _title.text = "DOWN";
                if (Downed.ArenaGiveUp != null)
                {
                    // In a mission arena: no EMTs up here, you're dragged out to the street instead.
                    _status.text = crew ? $"Waiting for a crewmate to revive you  //  dragged out in {Mathf.CeilToInt(left)}s" : "You're being dragged out...";
                    _hint.text = crew ? $"Hold <b>{key}</b> to give up" : "";
                }
                else
                {
                    _status.text = crew ? $"Waiting for a crewmate to revive you  //  EMTs in {Mathf.CeilToInt(left)}s" : "Calling the EMTs...";
                    _hint.text = crew ? $"Hold <b>{key}</b> to call the EMTs now" : "";
                }
                SetBar(_hold / CallHold, HUDTheme.Hot);
            }
            else
            {
                _title.text = "EMTs EN ROUTE";
                _status.text = _call != null ? _call.Status : "Help is on the way.";
                _hint.text = CoopSession.IsMultiplayer && CrewCanHelp() ? "A crewmate can still revive you until the EMTs get to you" : "";
                SetBar(_call != null ? _call.Progress : 0f, new Color(1f, 0.35f, 0.35f));
            }
        }

        void SetBar(float k, Color c)
        {
            k = Mathf.Clamp01(k);
            _barBack.enabled = k > 0.001f;
            _bar.enabled = k > 0.001f;
            _bar.color = c;
            _bar.rectTransform.sizeDelta = new Vector2(420f * k, 8f);
        }

        void OnGUI()
        {
            if (!CoopSession.IsMultiplayer) return;
            var cam = UnityEngine.Camera.main;
            if (cam == null) return;
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            var me = LocalPlayer.Position;
            foreach (var p in CoopSession.Players)
            {
                if (p.isLocal || !p.Downed || !p.hasState || !Downed.SamePlace(p)) continue;
                var sp = cam.WorldToScreenPoint(p.position + Vector3.up * 0.8f);
                if (sp.z <= 0f) continue;
                float y = Screen.height - sp.y;
                float dist = Vector3.Distance(me, p.position);
                string text = $"+ {Name(p).ToUpperInvariant()}  DOWN  {dist:0}m";
                var r = new Rect(sp.x - 160f, y - 14f, 320f, 28f);
                GUI.color = Color.black;
                GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), text, _style);
                GUI.color = new Color(1f, 0.3f, 0.35f, 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 5f));
                GUI.Label(r, text, _style);
            }
            if (_reviving != null)
            {
                float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f + 60f;
                string t = $"Hold [{Keybinds.Name(GameAction.Interact)}] to revive {Name(_reviving)}";
                GUI.color = Color.black;
                GUI.Label(new Rect(cx - 249, cy + 1, 500, 26), t, _style);
                GUI.color = HUDTheme.Heal;
                GUI.Label(new Rect(cx - 250, cy, 500, 26), t, _style);
                GUI.color = new Color(0f, 0f, 0f, 0.6f);
                GUI.DrawTexture(new Rect(cx - 150, cy + 30, 300, 8), Texture2D.whiteTexture);
                GUI.color = HUDTheme.Heal;
                GUI.DrawTexture(new Rect(cx - 150, cy + 30, 300 * Mathf.Clamp01(_reviveT / ReviveHold), 8), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;
        }
    }

    /// <summary>
    /// One EMT call: an ambulance (lights and siren) drives down the nearest road and stops by the hunter, two
    /// paramedics walk over with a stretcher and kneel by them. <see cref="ReadyToCarry"/> → the hospital.
    /// </summary>
    internal sealed class EmtCall
    {
        enum Step { Driving, Walking, Treating, Done }

        readonly Vector3 _patient;
        readonly Transform _patientRoot;
        readonly GameObject _root;
        CityVehicle _van;
        Light _beacon;
        Renderer _red, _blue;
        AudioSource _siren;
        readonly List<(Transform t, BountyRig rig)> _medics = new List<(Transform, BountyRig)>();
        Transform _gurney;
        Step _step;
        float _t, _driveT, _treatT;
        Vector3 _laneStart, _laneDir;
        float _s0, _s1;
        bool _hasLane;
        float _dismissAt = -1f;

        public bool ReadyToCarry => _step == Step.Done;
        public float Progress { get; private set; }
        public string Status
        {
            get
            {
                switch (_step)
                {
                    case Step.Driving:
                        float d = _van != null ? Vector3.Distance(_van.transform.position, _patient) : 0f;
                        return $"Ambulance {d:0} m away";
                    case Step.Walking: return "Paramedics on scene";
                    default: return "Paramedics are loading you onto the stretcher";
                }
            }
        }

        public EmtCall(Vector3 patient, Transform patientRoot)
        {
            _patient = patient;
            _patientRoot = patientRoot;
            _root = new GameObject("EMT Call");
            FindLane();
            SpawnVan();
            _step = Step.Driving;
        }

        // ---- the road

        /// <summary>The street right next to the patient (see <see cref="ResponderRoute"/>).</summary>
        void FindLane()
        {
            var r = ResponderRoute.Find(_patient, "EMT");
            if (!r.valid) return;
            _hasLane = true;
            _laneStart = r.start;
            _laneDir = r.dir;
            _s0 = r.s0;
            _s1 = r.s1;
            _driveT = r.driveT;
        }

        Vector3 LanePoint(float s) => _laneStart + _laneDir * s;

        void SpawnVan()
        {
            if (!_hasLane) return;
            try
            {
                var model = CityCarFactory.Get(CityCarFactory.Kind.Van);
                var paint = DistrictMaterials.Lit(new Color(0.93f, 0.94f, 0.95f), 0.2f, 0.7f);
                _van = CityVehicle.Create(model, paint, DistrictMaterials.Lit(new Color(0.85f, 0.1f, 0.12f), 0.2f, 0.6f), false, _root.transform, "Ambulance");
                _van.scriptedPose = true;
                _van.transform.SetPositionAndRotation(LanePoint(_s0), Quaternion.LookRotation(_laneDir, Vector3.up));
                _van.EnterRemote();
                _van.SetLights(true);

                // Light bar, red stripe and a big cross on the sides.
                var cabin = model.cabinBox;
                var lower = model.lowerBox;
                float roof = cabin.center.y + cabin.size.y * 0.5f;
                _red = Box(_van.transform, "Beacon Red", new Vector3(-0.35f, roof + 0.08f, cabin.center.z + cabin.size.z * 0.3f), new Vector3(0.5f, 0.16f, 0.25f), DistrictMaterials.Glow(new Color(1f, 0.1f, 0.1f), 6f));
                _blue = Box(_van.transform, "Beacon Blue", new Vector3(0.35f, roof + 0.08f, cabin.center.z + cabin.size.z * 0.3f), new Vector3(0.5f, 0.16f, 0.25f), DistrictMaterials.Glow(new Color(0.2f, 0.4f, 1f), 6f));
                float side = lower.size.x * 0.5f + 0.01f;
                for (int s = -1; s <= 1; s += 2)
                {
                    Box(_van.transform, "Stripe", new Vector3(s * side, lower.center.y + lower.size.y * 0.15f, lower.center.z), new Vector3(0.02f, 0.16f, lower.size.z * 0.92f), DistrictMaterials.Glow(new Color(0.9f, 0.08f, 0.1f), 1.4f));
                    var c = new Vector3(s * (cabin.size.x * 0.5f + 0.015f), cabin.center.y, cabin.center.z - cabin.size.z * 0.15f);
                    Box(_van.transform, "Cross", c, new Vector3(0.02f, 0.55f, 0.16f), DistrictMaterials.Glow(new Color(0.9f, 0.08f, 0.1f), 1.6f));
                    Box(_van.transform, "Cross", c, new Vector3(0.02f, 0.16f, 0.55f), DistrictMaterials.Glow(new Color(0.9f, 0.08f, 0.1f), 1.6f));
                }
                var lg = new GameObject("Beacon Light");
                lg.transform.SetParent(_van.transform, false);
                lg.transform.localPosition = new Vector3(0f, roof + 0.4f, 0f);
                _beacon = lg.AddComponent<Light>();
                _beacon.type = LightType.Point;
                _beacon.range = 16f;
                _beacon.intensity = 6f;
                _beacon.shadows = LightShadows.None;

                _siren = _van.gameObject.AddComponent<AudioSource>();
                _siren.clip = SirenClip;
                _siren.loop = true;
                _siren.spatialBlend = 1f;
                _siren.minDistance = 10f;
                _siren.maxDistance = 220f;
                _siren.rolloffMode = AudioRolloffMode.Linear;
                _siren.volume = 0.55f * HUDAudio.Volume;
                _siren.dopplerLevel = 0.6f;
                _siren.Play();
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                _van = null;
            }
        }

        static Renderer Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        static AudioClip _sirenClip;
        static AudioClip SirenClip
        {
            get
            {
                if (_sirenClip != null) return _sirenClip;
                const int rate = 22050;
                const float len = 2.6f;
                int n = (int)(rate * len);
                var data = new float[n];
                double phase = 0;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)rate;
                    float f = 720f + 520f * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * t / len));
                    phase += 2.0 * System.Math.PI * f / rate;
                    float s = (float)System.Math.Sin(phase);
                    data[i] = 0.32f * (s + 0.25f * Mathf.Sign(s));
                }
                _sirenClip = AudioClip.Create("Siren", n, 1, rate, false);
                _sirenClip.SetData(data, 0);
                return _sirenClip;
            }
        }

        // ---- the paramedics

        void SpawnMedics(Vector3 from)
        {
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject("Paramedic " + (i + 1));
                go.transform.SetParent(_root.transform, false);
                var side = i == 0 ? Vector3.left : Vector3.right;
                go.transform.position = from + Quaternion.LookRotation(Flat(_patient - from)) * side * 0.7f;
                go.transform.rotation = Quaternion.LookRotation(Flat(_patient - from), Vector3.up);
                var rig = HumanFactory.Create(HumanFactory.Staff(Outfit.Emt, 4242 + i * 17 + Random.Range(0, 1000)), go.transform);
                _medics.Add((go.transform, rig));
            }
            // A stretcher, wheeled by the first paramedic.
            var g = new GameObject("Stretcher");
            g.transform.SetParent(_medics[0].t, false);
            g.transform.localPosition = new Vector3(0.7f, 0f, 1.3f);
            var frame = DistrictMaterials.Lit(new Color(0.75f, 0.77f, 0.8f), 0.8f, 0.6f);
            Box(g.transform, "Mattress", new Vector3(0f, 0.9f, 0f), new Vector3(0.62f, 0.12f, 1.9f), DistrictMaterials.Lit(new Color(0.15f, 0.35f, 0.75f), 0f, 0.3f));
            Box(g.transform, "Frame", new Vector3(0f, 0.8f, 0f), new Vector3(0.66f, 0.06f, 1.95f), frame);
            for (int k = 0; k < 4; k++)
                Box(g.transform, "Leg", new Vector3((k % 2 == 0 ? -0.26f : 0.26f), 0.4f, (k < 2 ? -0.8f : 0.8f)), new Vector3(0.05f, 0.8f, 0.05f), frame);
            _gurney = g.transform;
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
        }

        /// <summary>Where the paramedics start walking from: the back of the ambulance if there's a clear way, else just round a corner near the patient.</summary>
        Vector3 MedicStart()
        {
            if (_van != null)
            {
                var back = _van.transform.position - _van.transform.forward * (_van.Model.lowerBox.size.z * 0.5f + 0.8f);
                back.y = _patient.y;
                var a = back + Vector3.up * 0.9f;
                var b = _patient + Vector3.up * 0.9f;
                var dir = (b - a).normalized;
                b -= dir * 0.9f;   // not the patient's own body
                if ((b - a).magnitude < 45f && !Physics.Linecast(a, b, ~0, QueryTriggerInteraction.Ignore)) return back;
            }
            // Indoors or round a corner: they come in from somewhere close by that has a clear line.
            for (int i = 0; i < 12; i++)
            {
                var dir = Quaternion.Euler(0f, i * 30f + 15f, 0f) * Vector3.forward;
                var o = _patient + Vector3.up * 0.9f;
                if (!Physics.Raycast(o, dir, 6f, ~0, QueryTriggerInteraction.Ignore)) return _patient + dir * 5f;
            }
            return _patient + Vector3.forward * 2f;
        }

        // ---- per frame

        public void Tick(float dt)
        {
            _t += dt;
            if (_dismissAt > 0f)
            {
                if (Time.time > _dismissAt) Dispose();
                return;
            }
            Flash();
            switch (_step)
            {
                case Step.Driving:
                {
                    if (_van == null) { Arrive(); break; }
                    float u = Mathf.Clamp01(_t / _driveT);
                    // Fast, then braking hard to a stop.
                    float e = 1f - (1f - u) * (1f - u);
                    float s = Mathf.Lerp(_s0, _s1, e);
                    float speed = (_s1 - _s0) * 2f * (1f - u) / _driveT;
                    var pos = LanePoint(s);
                    _van.PushRemoteState(pos, Quaternion.LookRotation(_laneDir, Vector3.up), _laneDir * speed, 0f, u > 0.6f, true, false);
                    Progress = u * 0.6f;
                    if (u >= 1f) Arrive();
                    break;
                }
                case Step.Walking:
                {
                    bool all = true;
                    for (int i = 0; i < _medics.Count; i++)
                    {
                        var (t, rig) = _medics[i];
                        var side = Vector3.Cross(Vector3.up, Flat(_patient - t.position)) * (i == 0 ? -0.9f : 0.9f);
                        var goal = _patient + side * 0.6f - Flat(_patient - t.position) * 0.9f;
                        var to = goal - t.position;
                        to.y = 0f;
                        float d = to.magnitude;
                        if (d > 0.15f)
                        {
                            all = false;
                            float step = Mathf.Min(d, 2.4f * dt);
                            t.position += to / d * step;
                            t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(to / d, Vector3.up), dt * 8f);
                            rig.MoveSpeed = 2.4f;
                            SnapToGround(t);
                        }
                        else
                        {
                            rig.MoveSpeed = 0f;
                            var look = Flat(_patient - t.position);
                            t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(look, Vector3.up), dt * 6f);
                        }
                        rig.HasLookTarget = true;
                        rig.LookTarget = _patient + Vector3.up * 0.3f;
                    }
                    Progress = 0.6f + 0.25f * Mathf.Clamp01(_t / 6f);
                    if (all || _t > 18f)
                    {
                        _step = Step.Treating;
                        _treatT = 0f;
                        if (_medics.Count > 0) _medics[0].rig.Play(BountyRig.Move.Crouch, 2.6f, 0f);
                        if (_gurney != null)
                        {
                            _gurney.SetParent(_root.transform, true);
                            _gurney.position = new Vector3(_gurney.position.x, _patient.y, _gurney.position.z);
                        }
                    }
                    break;
                }
                case Step.Treating:
                    _treatT += dt;
                    Progress = 0.85f + 0.15f * Mathf.Clamp01(_treatT / 2.8f);
                    foreach (var (t, rig) in _medics) { rig.MoveSpeed = 0f; rig.HasLookTarget = true; rig.LookTarget = _patient + Vector3.up * 0.2f; }
                    if (_treatT > 2.8f) _step = Step.Done;
                    break;
            }
        }

        void Arrive()
        {
            if (_step != Step.Driving) return;
            if (_van != null) _van.PushRemoteState(_van.transform.position, _van.transform.rotation, Vector3.zero, 0f, true, true, false);
            SpawnMedics(MedicStart());
            _step = Step.Walking;
            _t = 0f;
        }

        static void SnapToGround(Transform t)
        {
            if (Physics.Raycast(t.position + Vector3.up * 1.2f, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(t))
                t.position = new Vector3(t.position.x, hit.point.y, t.position.z);
        }

        void Flash()
        {
            if (_red == null || _blue == null) return;
            bool a = Mathf.Repeat(Time.time * 3f, 1f) < 0.5f;
            _red.enabled = a;
            _blue.enabled = !a;
            if (_beacon != null) _beacon.color = a ? new Color(1f, 0.15f, 0.15f) : new Color(0.25f, 0.45f, 1f);
        }

        /// <summary>The hunter got up on their own (a crewmate revived them): the crew packs up and leaves a moment later.</summary>
        public void Dismiss()
        {
            if (_dismissAt > 0f) return;
            _dismissAt = Time.time + 4f;
            if (_siren != null) _siren.Stop();
            foreach (var (t, rig) in _medics) rig.MoveSpeed = 0f;
            // Keeps ticking on its own until then.
            if (_root != null) _root.AddComponent<EmtCallJanitor>().call = this;
        }

        public void Dispose()
        {
            if (_root != null) Object.Destroy(_root);
            _medics.Clear();
            _van = null;
        }
    }

    /// <summary>Keeps a dismissed EMT call ticking until it removes itself (the controller no longer ticks it).</summary>
    internal sealed class EmtCallJanitor : MonoBehaviour
    {
        public EmtCall call;
        void Update() { if (call != null) call.Tick(Time.deltaTime); }
    }
}
