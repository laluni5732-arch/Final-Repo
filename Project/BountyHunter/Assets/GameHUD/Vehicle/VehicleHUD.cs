using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace GameHUD
{
    /// <summary>
    /// The dashboard shown while you're in a car (bottom-right, where the ability card normally sits; that card and
    /// the hotbar step aside while you drive). A round speedometer in miles per hour with a sweeping needle and a
    /// red band from the rollover speed up, a tachometer ring with a redline, the automatic gearbox (P / R / N /
    /// D1-D6), warning lamps (headlights, handbrake, rollover), a g-force meter and a trip meter. Passengers see the
    /// same dashboard for the car they're riding in.
    /// Built by <see cref="PlayerHUD"/>.
    /// </summary>
    public class VehicleHUD : MonoBehaviour
    {
        const float GaugeMaxMph = 120f, Sweep = 240f, Dial = 300f;

        CanvasGroup _group;
        RectTransform _root, _needle, _gDot;
        Image _speedFill, _rollZone, _rpmFill, _needleImg, _needleGlow, _hubRing, _warnBg;
        Image _lampLights, _lampBrake, _lampRoll;
        Text _speed, _unit, _gear, _rpmText, _title, _tag, _trip, _rollInfo, _warn;
        Text _lampLightsT, _lampBrakeT, _lampRollT;
        float _alpha, _needleT, _tripMiles, _rpmShown, _warnPulse;
        int _lastRpm = -1;
        int _lastMph = -1, _lastGear = int.MinValue, _lastTripTenth = -1;
        float _lastRollMph = -1f;
        CityVehicle _lastVehicle;
        bool _lastPassenger;
        // Car health (CarDamage): a bar in the info panel and a warning strip over the dial.
        Image _hpFill, _carWarnBg;
        Text _hpText, _carWarn;
        float _hpShown = 1f;
        int _lastHp = -1;

        static readonly Dictionary<int, Sprite> Rings = new Dictionary<int, Sprite>();
        static Sprite _disc;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Rings.Clear(); _disc = null; }

        static Color Accent => HUDTheme.Accent;

        // ================================================================== build

        public static VehicleHUD Build(RectTransform screen)
        {
            var rt = HUDTheme.Rect("Vehicle HUD", screen).Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-26f, 22f), new Vector2(600f, Dial + 40f));
            var hud = rt.gameObject.AddComponent<VehicleHUD>();
            hud._root = rt;
            hud._group = rt.gameObject.AddComponent<CanvasGroup>();
            hud._group.alpha = 0f;
            hud._group.blocksRaycasts = false;
            hud._group.interactable = false;
            hud.BuildDial();
            hud.BuildPanel();
            return hud;
        }

        void BuildDial()
        {
            var dial = HUDTheme.Rect("Speedometer", _root).Place(new Vector2(1f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(Dial, Dial));
            var center = new Vector2(0.5f, 0.5f);

            // Back plate, soft glow, outer bezel.
            var glow = Img("Glow", dial, DeviceUI.Glow, Accent.Alpha(0.10f));
            glow.rectTransform.Place(center, center, Vector2.zero, new Vector2(Dial * 1.25f, Dial * 1.25f));
            Img("Plate", dial, Disc, new Color(0.015f, 0.022f, 0.035f, 0.86f)).rectTransform.Place(center, center, Vector2.zero, new Vector2(Dial, Dial));
            Img("Bezel", dial, Ring(3), Accent.Alpha(0.35f)).rectTransform.Place(center, center, Vector2.zero, new Vector2(Dial, Dial));
            Img("Inner Bezel", dial, Ring(2), Color.white.Alpha(0.08f)).rectTransform.Place(center, center, Vector2.zero, new Vector2(Dial * 0.49f, Dial * 0.49f));

            // Speed arc: track, rollover band, fill.
            float arcSize = Dial - 26f;
            Arc("Speed Track", dial, arcSize, 14, HUDTheme.TrackBg.Alpha(0.95f), 0f, 1f);
            _rollZone = Arc("Rollover Band", dial, Dial - 8f, 6, HUDTheme.Hot.Alpha(0.75f), 0.5f, 1f);
            _speedFill = Arc("Speed", dial, arcSize, 14, Accent, 0f, 0f);

            // Ticks every 5 mph (labels every 20).
            float tickR = arcSize * 0.5f - 22f;
            for (int mph = 0; mph <= (int)GaugeMaxMph; mph += 5)
            {
                float t = mph / GaugeMaxMph;
                bool major = mph % 20 == 0, mid = mph % 10 == 0;
                float len = major ? 14f : mid ? 9f : 5f;
                var tick = Img("Tick " + mph, dial, null, Color.white.Alpha(major ? 0.85f : mid ? 0.5f : 0.28f));
                float ang = Angle(t);
                var dir = Dir(ang);
                tick.rectTransform.Place(center, center, dir * (tickR - len * 0.5f), new Vector2(major ? 3f : 2f, len));
                tick.rectTransform.localRotation = Quaternion.Euler(0f, 0f, ang);
                if (!major) continue;
                var label = Label("Label " + mph, dial, mph.ToString(), DeviceFonts.Display, 15, Color.white.Alpha(0.78f), TextAnchor.MiddleCenter);
                label.rectTransform.Place(center, center, dir * (tickR - 27f), new Vector2(50f, 22f));
            }

            // Tachometer: an inner ring with a redline.
            float rpmSize = Dial * 0.4f + 18f;
            Arc("Rpm Track", dial, rpmSize, 7, HUDTheme.TrackBg.Alpha(0.9f), 0f, 1f);
            Arc("Redline", dial, rpmSize, 7, HUDTheme.Hot.Alpha(0.55f), 0.85f, 1f);
            _rpmFill = Arc("Rpm", dial, rpmSize, 7, Color.white.Alpha(0.85f), 0f, 0f);

            // Needle (a rotating pivot holding its glow, the bar and a coloured tip), then the hub over its root.
            _needle = HUDTheme.Rect("Needle", dial).Place(center, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(4f, tickR - 2f));
            _needleGlow = Img("Glow", _needle, DeviceUI.Glow, Accent.Alpha(0.5f));
            _needleGlow.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -6f), new Vector2(24f, tickR + 8f));
            _needleImg = Img("Bar", _needle, null, Color.white);
            _needleImg.rectTransform.Fill();
            var tip = Img("Tip", _needle, null, Accent);
            tip.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(4f, 26f));
            Img("Hub", dial, Disc, new Color(0.03f, 0.04f, 0.06f, 1f)).rectTransform.Place(center, center, Vector2.zero, new Vector2(Dial * 0.4f, Dial * 0.4f));
            _hubRing = Img("Hub Ring", dial, Ring(3), Accent.Alpha(0.6f));
            _hubRing.rectTransform.Place(center, center, Vector2.zero, new Vector2(Dial * 0.4f, Dial * 0.4f));

            // Readouts in the hub: speed, MPH, gear.
            _speed = Label("Speed", dial, "0", DeviceFonts.Heavy, 44, Color.white, TextAnchor.MiddleCenter);
            _speed.rectTransform.Place(center, center, new Vector2(0f, 12f), new Vector2(130f, 50f));
            DeviceUI.AddGlow(_speed, Accent, 0.6f);
            _unit = Label("Unit", dial, DeviceUI.Track("MPH"), DeviceFonts.Display, 13, Accent, TextAnchor.MiddleCenter);
            _unit.rectTransform.Place(center, center, new Vector2(0f, -18f), new Vector2(110f, 18f));
            _rpmText = Label("Rpm Text", dial, "", DeviceFonts.BodyBold, 15, HUDTheme.TextDim, TextAnchor.MiddleCenter);
            _rpmText.rectTransform.Place(center, center, new Vector2(0f, -36f), new Vector2(110f, 18f));
            _gear = Label("Gear", dial, "P", DeviceFonts.Heavy, 26, Color.white, TextAnchor.MiddleCenter);
            _gear.rectTransform.Place(center, center, new Vector2(0f, -Dial * 0.36f), new Vector2(70f, 34f));
            var gearSub = Label("Gear Label", dial, DeviceUI.Track("GEAR"), DeviceFonts.Display, 9, HUDTheme.TextDim, TextAnchor.MiddleCenter);
            gearSub.rectTransform.Place(center, center, new Vector2(0f, -Dial * 0.36f - 22f), new Vector2(70f, 14f));
        }

        void BuildPanel()
        {
            // Info panel to the left of the dial.
            var panel = HUDTheme.Rect("Info", _root).Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-Dial - 14f, 18f), new Vector2(270f, 236f));
            Img("Bg", panel, DeviceUI.Chamfer, new Color(0.015f, 0.022f, 0.035f, 0.82f)).rectTransform.Fill();
            Img("Frame", panel, DeviceUI.ChamferBorder, Accent.Alpha(0.3f)).rectTransform.Fill();
            var stripe = Img("Stripe", panel, null, Accent.Alpha(0.85f));
            stripe.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -16f), new Vector2(3f, 34f));

            _title = Label("Car", panel, "", DeviceFonts.Display, 19, Color.white, TextAnchor.UpperLeft);
            _title.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -14f), new Vector2(230f, 22f));
            _tag = Label("Seat", panel, "", DeviceFonts.BodyBold, 16, Accent, TextAnchor.UpperLeft);
            _tag.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -37f), new Vector2(230f, 20f));

            // Warning lamps.
            var lamps = HUDTheme.Rect("Lamps", panel).Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -66f), new Vector2(240f, 26f));
            _lampLights = Lamp(lamps, "LIGHTS", 0, out _lampLightsT);
            _lampBrake = Lamp(lamps, "P-BRAKE", 1, out _lampBrakeT);
            _lampRoll = Lamp(lamps, "ROLL", 2, out _lampRollT);

            // Car health (CarDamage): label, percent, bar.
            var hpLabel = Label("Health Label", panel, DeviceUI.Track("CAR HEALTH"), DeviceFonts.Display, 10, HUDTheme.TextDim, TextAnchor.MiddleLeft);
            hpLabel.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -98f), new Vector2(160f, 18f));
            _hpText = Label("Health", panel, "100%", DeviceFonts.Heavy, 18, Color.white, TextAnchor.MiddleRight);
            _hpText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(146f, -96f), new Vector2(110f, 22f));
            var hpTrack = Img("Health Track", panel, null, HUDTheme.TrackBg);
            hpTrack.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -122f), new Vector2(240f, 9f));
            _hpFill = Img("Health Fill", hpTrack.rectTransform, null, HUDTheme.Heal);
            _hpFill.rectTransform.anchorMin = Vector2.zero;
            _hpFill.rectTransform.anchorMax = Vector2.one;
            _hpFill.rectTransform.offsetMin = _hpFill.rectTransform.offsetMax = Vector2.zero;

            // G-force meter.
            var gm = HUDTheme.Rect("G Meter", panel).Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 14f), new Vector2(86f, 86f));
            Img("Plate", gm, Disc, new Color(0f, 0f, 0f, 0.45f)).rectTransform.Fill();
            Img("Ring", gm, Ring(2), Accent.Alpha(0.45f)).rectTransform.Fill();
            Img("Half", gm, Ring(1), Color.white.Alpha(0.15f)).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(43f, 43f));
            Img("H", gm, null, Color.white.Alpha(0.12f)).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(80f, 1f));
            Img("V", gm, null, Color.white.Alpha(0.12f)).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1f, 80f));
            var dot = Img("Dot", gm, Disc, Accent);
            _gDot = dot.rectTransform;
            _gDot.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(11f, 11f));
            var gl = Label("G", gm, "G", DeviceFonts.Display, 9, HUDTheme.TextDim, TextAnchor.UpperRight);
            gl.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, 2f), new Vector2(20f, 12f));

            _trip = Label("Trip", panel, "", DeviceFonts.BodyBold, 18, HUDTheme.TextMain, TextAnchor.LowerLeft);
            _trip.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(116f, 52f), new Vector2(150f, 24f));
            _rollInfo = Label("Roll Info", panel, "", DeviceFonts.BodyBold, 16, HUDTheme.TextDim, TextAnchor.LowerLeft);
            _rollInfo.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(116f, 14f), new Vector2(150f, 40f));
            _rollInfo.lineSpacing = 0.9f;

            // Big rollover warning above the dial.
            var warn = HUDTheme.Rect("Rollover Warning", _root).Place(new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(-Dial * 0.5f, Dial + 6f), new Vector2(250f, 30f));
            _warnBg = Img("Bg", warn, DeviceUI.Chamfer, HUDTheme.Hot.Alpha(0.85f));
            _warnBg.rectTransform.Fill();
            _warn = Label("Text", warn, DeviceUI.Track("ROLLOVER RISK"), DeviceFonts.Display, 13, Color.white, TextAnchor.MiddleCenter);
            _warn.rectTransform.Fill();

            // Engine critical / broken down (CarDamage), above the rollover warning.
            var carWarn = HUDTheme.Rect("Car Warning", _root).Place(new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(-Dial * 0.5f - 60f, Dial + 42f), new Vector2(420f, 32f));
            _carWarnBg = Img("Bg", carWarn, DeviceUI.Chamfer, HUDTheme.Hot.Alpha(0f));
            _carWarnBg.rectTransform.Fill();
            _carWarn = Label("Text", carWarn, "", DeviceFonts.Display, 13, Color.white.Alpha(0f), TextAnchor.MiddleCenter);
            _carWarn.rectTransform.Fill();
        }

        Image Lamp(RectTransform parent, string text, int index, out Text label)
        {
            var rt = HUDTheme.Rect("Lamp " + text, parent).Place(Vector2.zero, Vector2.zero, new Vector2(index * 80f, 0f), new Vector2(74f, 26f));
            var bg = Img("Bg", rt, DeviceUI.Chamfer, HUDTheme.TrackBg);
            bg.rectTransform.Fill();
            label = Label("Text", rt, text, DeviceFonts.BodyBold, 15, HUDTheme.TextDim, TextAnchor.MiddleCenter);
            label.rectTransform.Fill();
            return bg;
        }

        // ================================================================== update

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            var driver = CityPlayerDriver.Local;
            var v = driver != null && driver.InVehicle ? driver.Vehicle : null;
            bool show = v != null && !CityPlayerController.UIWantsCursor && !DeviceScreen.IsOpen;
            _alpha = Mathf.MoveTowards(_alpha, show ? 1f : 0f, dt * 5f);
            _group.alpha = _alpha;
            if (v == null)
            {
                _lastVehicle = null;
                return;
            }

            var phys = v.Physics;
            bool passenger = driver.IsPassenger;
            if (v != _lastVehicle || passenger != _lastPassenger)
            {
                if (v != _lastVehicle) { _tripMiles = 0f; _needleT = 0f; _hpShown = CarDamage.HealthOf(v) / CarDamage.Max; _lastHp = -1; }
                _lastVehicle = v;
                _lastPassenger = passenger;
                _title.text = DeviceUI.Track(KindName(v));
                _tag.text = passenger ? (driver.Armed ? "PASSENGER  //  ARMED" : "PASSENGER") : "DRIVER";
                _lastGear = int.MinValue;
            }
            else if (passenger) _tag.text = driver.Armed ? "PASSENGER  //  ARMED" : "PASSENGER";

            // Speed (miles per hour).
            var fwdVel = Vector3.Dot(v.Velocity, v.transform.forward);
            float ms = phys != null && v.State == CityVehicle.Mode.Local ? Mathf.Abs(phys.ForwardSpeed) : Mathf.Abs(fwdVel);
            float mph = ms * CityCarPhysics.MsToMph;
            _tripMiles += v.Speed * Time.deltaTime / 1609.344f;
            _needleT = Mathf.Lerp(_needleT, Mathf.Clamp01(mph / GaugeMaxMph), 1f - Mathf.Exp(-dt * 12f));
            _needle.localRotation = Quaternion.Euler(0f, 0f, Angle(_needleT));
            SetArc(_speedFill, 0f, _needleT);
            int mphInt = Mathf.RoundToInt(mph);
            if (mphInt != _lastMph) { _lastMph = mphInt; _speed.text = mphInt.ToString(); }

            // Rollover band from the rollover speed up; colours warm up as you get near it.
            float rollMph = phys != null ? phys.RolloverSpeed * CityCarPhysics.MsToMph : CityCarPhysics.RolloverSpeedMph;
            bool never = float.IsInfinity(rollMph) || rollMph >= GaugeMaxMph + 50f;
            if (!Mathf.Approximately(rollMph, _lastRollMph))
            {
                _lastRollMph = rollMph;
                _rollZone.enabled = !never && rollMph < GaugeMaxMph;
                if (_rollZone.enabled) SetArc(_rollZone, Mathf.Clamp01(rollMph / GaugeMaxMph), 1f);
                _rollInfo.text = never ? "ROLL-SAFE\n<size=14>cars can't tip over</size>" : "ROLLS ABOVE\n<size=14>" + Mathf.RoundToInt(rollMph) + " MPH, hard turns</size>";
            }
            float risk = phys != null ? phys.RolloverRisk : 0f;
            bool over = !never && mph > rollMph;
            var speedCol = risk > 0.3f ? HUDTheme.Hot : over ? HUDTheme.Warn : Accent;
            if (!never && !over) speedCol = Color.Lerp(Accent, HUDTheme.Warn, Mathf.InverseLerp(rollMph - 12f, rollMph, mph) * 0.6f);
            _speedFill.color = Color.Lerp(_speedFill.color, speedCol, dt * 8f);
            _needleGlow.color = _speedFill.color.Alpha(0.45f);
            _hubRing.color = _speedFill.color.Alpha(0.6f);
            _unit.color = _speedFill.color;

            // Revs and gear.
            float rpm01 = phys != null && v.State == CityVehicle.Mode.Local ? phys.Rpm01 : Mathf.Repeat(ms / 8f, 1f) * 0.7f + 0.12f;
            _rpmShown = Mathf.Lerp(_rpmShown, rpm01, 1f - Mathf.Exp(-dt * 14f));
            SetArc(_rpmFill, 0f, _rpmShown);
            _rpmFill.color = _rpmShown > 0.85f ? HUDTheme.Hot : Color.white.Alpha(0.85f);
            int gear = phys != null && v.State == CityVehicle.Mode.Local ? phys.Gear : (ms < 0.4f ? 0 : 1 + Mathf.Min(5, (int)(ms / 8f)));
            bool parked = gear == 0 && (phys == null || phys.brake <= 0.01f) && ms < 0.2f && !v.Driven;
            int gearKey = parked ? 99 : gear;
            if (gearKey != _lastGear)
            {
                _lastGear = gearKey;
                _gear.text = parked ? "P" : gear < 0 ? "R" : gear == 0 ? "N" : "D" + gear;
                _gear.color = gear < 0 ? HUDTheme.Warn : Color.white;
            }
            int rpm = Mathf.RoundToInt(Mathf.Lerp(800f, 7200f, _rpmShown) / 50f) * 50;
            if (rpm != _lastRpm) { _lastRpm = rpm; _rpmText.text = rpm + " RPM"; }

            // Lamps.
            SetLamp(_lampLights, _lampLightsT, v.LightsOn, Accent);
            bool hb = phys != null && phys.handbrake;
            SetLamp(_lampBrake, _lampBrakeT, hb, HUDTheme.Warn);
            _warnPulse += dt * (risk > 0.3f ? 9f : 4f);
            bool flash = Mathf.Sin(_warnPulse) > 0f;
            if (risk > 0.3f) SetLamp(_lampRoll, _lampRollT, flash, HUDTheme.Hot);
            else SetLamp(_lampRoll, _lampRollT, over, HUDTheme.Warn);
            float warnA = risk > 0.3f ? (flash ? 1f : 0.55f) : 0f;
            _warnBg.color = HUDTheme.Hot.Alpha(0.85f * warnA);
            _warn.color = Color.white.Alpha(warnA);

            // G-meter: the dot leans like you do (1 g = the outer ring).
            var gv = phys != null && v.State == CityVehicle.Mode.Local ? new Vector2(phys.LateralG, phys.LongitudinalG) : Vector2.zero;
            gv = Vector2.ClampMagnitude(gv, 1.2f);
            _gDot.anchoredPosition = Vector2.Lerp(_gDot.anchoredPosition, new Vector2(-gv.x, -gv.y) * 36f, dt * 10f);

            int tenth = Mathf.FloorToInt(_tripMiles * 100f);
            if (tenth != _lastTripTenth) { _lastTripTenth = tenth; _trip.text = "TRIP  " + (_tripMiles).ToString("0.00") + " mi"; }

            UpdateCarHealth(v, dt);
        }

        /// <summary>Car health (CarDamage): the bar, and the critical / broken-down warning over the dial.</summary>
        void UpdateCarHealth(CityVehicle v, float dt)
        {
            var dmg = CarDamage.Peek(v);
            float hp = dmg != null ? dmg.Health : CarDamage.Max;
            var cond = CarDamage.Classify(hp);
            _hpShown = Mathf.Lerp(_hpShown, hp / CarDamage.Max, 1f - Mathf.Exp(-dt * 8f));
            _hpFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(_hpShown), 1f);
            var col = cond == CarDamage.Condition.Fine ? HUDTheme.Heal : cond == CarDamage.Condition.Damaged ? HUDTheme.Warn : HUDTheme.Hot;
            bool blink = cond >= CarDamage.Condition.Critical && Mathf.Sin(Time.unscaledTime * 8f) > 0f;
            _hpFill.color = blink ? col.Alpha(0.45f) : col;
            int hpInt = Mathf.CeilToInt(hp);
            if (hpInt != _lastHp) { _lastHp = hpInt; _hpText.text = hpInt + "%"; }
            _hpText.color = cond == CarDamage.Condition.Fine ? Color.white : col;

            string msg = null;
            // On its roof or side after a rollover: the flip key comes first (then, if it's wrecked, the tow).
            var phys = v.Physics;
            var driver = CityPlayerDriver.Local;
            bool overturned = phys != null && phys.enabled && v.State == CityVehicle.Mode.Local && phys.CanFlip;
            if (overturned)
                msg = driver != null && driver.IsPassenger
                    ? (phys.Tilt > 120f ? "ON ITS ROOF" : "ON ITS SIDE") + "  //  " + Keybinds.Name(GameAction.ExitVehicle) + ": CLIMB OUT"
                    : (phys.Tilt > 120f ? "ON ITS ROOF" : "ON ITS SIDE") + "  //  " + Keybinds.Name(GameAction.FlipCar) + ": FLIP IT BACK OVER";
            else if (cond == CarDamage.Condition.Broken)
                msg = CarDamage.BrokenStatus != null ? CarDamage.BrokenStatus(v) : "BROKEN DOWN";
            else if (cond == CarDamage.Condition.Critical)
            {
                float left = dmg != null ? dmg.SecondsToBreakdown : 0f;
                int s = float.IsInfinity(left) ? 0 : Mathf.CeilToInt(left);
                msg = "ENGINE CRITICAL  //  GET TO A MECHANIC" + (s > 0 ? "  ~" + (s / 60) + ":" + (s % 60).ToString("00") : "");
            }
            float a = msg == null ? 0f : cond == CarDamage.Condition.Broken || overturned ? 1f : (Mathf.Sin(Time.unscaledTime * 5f) > -0.3f ? 1f : 0.6f);
            if (msg != null && _carWarn.text != msg) _carWarn.text = msg;
            _carWarnBg.color = HUDTheme.Hot.Alpha(0.85f * a);
            _carWarn.color = Color.white.Alpha(a);
        }

        static string KindName(CityVehicle v) => v.Model == null ? "CAR" : v.Model.kind switch
        {
            CityCarFactory.Kind.Suv => "SUV",
            _ => v.Model.kind.ToString().ToUpperInvariant(),
        };

        static void SetLamp(Image bg, Text t, bool on, Color c)
        {
            bg.color = on ? c.Alpha(0.9f) : HUDTheme.TrackBg;
            t.color = on ? new Color(0.02f, 0.03f, 0.05f) : HUDTheme.TextDim.Alpha(0.7f);
        }

        // ================================================================== geometry

        /// <summary>Z rotation (degrees, counter-clockwise from straight up) of gauge position t (0..1).</summary>
        static float Angle(float t) => Sweep * 0.5f - Sweep * Mathf.Clamp01(t);

        static Vector2 Dir(float angle)
        {
            float r = angle * Mathf.Deg2Rad;
            return new Vector2(-Mathf.Sin(r), Mathf.Cos(r));
        }

        /// <summary>A radial-filled ring image showing the gauge from <paramref name="from"/> to <paramref name="to"/>.</summary>
        static Image Arc(string name, RectTransform parent, float size, int thickness, Color color, float from, float to)
        {
            var img = Img(name, parent, Ring(Mathf.RoundToInt(thickness * 256f / size)), color);
            img.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Bottom;
            img.fillClockwise = true;
            SetArc(img, from, to);
            return img;
        }

        static void SetArc(Image img, float from, float to)
        {
            // The gap is at the bottom; the gauge starts at "8 o'clock" and sweeps clockwise.
            from = Mathf.Clamp01(from);
            to = Mathf.Clamp01(Mathf.Max(from, to));
            float startCw = (360f - Sweep) * 0.5f + Sweep * from;
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -startCw);
            img.fillAmount = (to - from) * Sweep / 360f;
        }

        static Image Img(string name, Transform parent, Sprite sprite, Color color)
        {
            var img = HUDTheme.Img(name, parent, sprite, color);
            img.raycastTarget = false;
            return img;
        }

        static Text Label(string name, Transform parent, string text, Font font, int size, Color color, TextAnchor align)
        {
            var t = DeviceUI.Text(parent, text, font, size, color, align, false, name);
            return t;
        }

        /// <summary>Anti-aliased ring, <paramref name="px"/> pixels thick on a 256 px texture.</summary>
        static Sprite Ring(int px)
        {
            px = Mathf.Clamp(px, 1, 120);
            if (Rings.TryGetValue(px, out var s) && s != null) return s;
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "VehicleHUD_Ring" + px, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var c = new Color32[n * n];
            float outer = n * 0.5f - 1f, mid = outer - px * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Abs(new Vector2(x + 0.5f - n * 0.5f, y + 0.5f - n * 0.5f).magnitude - mid) - px * 0.5f;
                    c[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d) * 255f));
                }
            tex.SetPixels32(c);
            tex.Apply(false, true);
            s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            s.hideFlags = HideFlags.DontSave;
            Rings[px] = s;
            return s;
        }

        static Sprite Disc
        {
            get
            {
                if (_disc != null) return _disc;
                const int n = 256;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "VehicleHUD_Disc", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                var c = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float d = new Vector2(x + 0.5f - n * 0.5f, y + 0.5f - n * 0.5f).magnitude - (n * 0.5f - 1f);
                        c[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d) * 255f));
                    }
                tex.SetPixels32(c);
                tex.Apply(false, true);
                _disc = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                _disc.hideFlags = HideFlags.DontSave;
                return _disc;
            }
        }
    }
}
