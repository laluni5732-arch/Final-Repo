using UnityEngine;

namespace GameHUD
{
    /// <summary>
    /// Third-person holding for a humanoid character (other players in co-op, your own body in a car): the item's
    /// model sits in the character's hands, the arms reach for its grips with IK and the fingers close round them,
    /// the upper body aims where the player looks, and shots (recoil, slide / pump), blade swings, magazine
    /// changes, stims and med cases are animated. Seated, the hands go on the steering wheel (driver) or the lap.
    /// Call <see cref="Tick"/> every frame and <see cref="Apply"/> right after the character's body pose is set.
    /// </summary>
    public sealed class HeldItemPose
    {
        public enum SeatMode { None, Driver, Passenger }

        readonly Transform _root, _model, _spine, _chest;
        readonly Transform _lThigh, _lShin, _rThigh, _rShin;
        readonly HumanArm _l, _r;
        readonly int _layer;
        readonly float _height;
        ItemInstance _item;

        /// <summary>Look pitch in degrees (positive = looking down), like the camera's X angle.</summary>
        public float Pitch;
        public bool Reloading, Using, Alive = true;
        /// <summary>Hide the item (e.g. the body is hidden or in a car).</summary>
        public bool HideItem;
        public SeatMode Seat;
        /// <summary>Steering wheel (its Z axis points away from the driver, along the column) and rim radius.</summary>
        public Transform Wheel;
        public float WheelRadius = 0.18f;
        /// <summary>
        /// <see cref="Wheel"/> is a motorbike's handlebars: the hands hold the grips at ±<see cref="WheelRadius"/>
        /// along its X axis (fists round the bar, knuckles up) instead of the rim of a steering wheel.
        /// </summary>
        public bool Handlebar;

        float _kick, _swing = 1f, _slideT, _pumpT = 1f, _reloadT, _useT, _aim, _seatW;

        public bool Valid => _l != null && _r != null;
        /// <summary>How far each wrist is from its grip after the last <see cref="Apply"/> (metres, for checks).</summary>
        public float RightError => _r != null ? _r.LastError : 0f;
        public float LeftError => _l != null ? _l.LastError : 0f;
        public Transform RightHand => _r?.Hand;
        public Transform LeftHand => _l?.Hand;
        public ItemDefinition Item => _item != null ? _item.Item : null;
        public Vector3 MuzzlePosition => _item != null && _item.Root.gameObject.activeInHierarchy ? _item.MuzzlePosition : _root.position + Vector3.up * _height * 0.75f;

        public HeldItemPose(Transform root, Transform modelRoot, float height, Transform spine, Transform chest,
                            Transform lThigh, Transform lShin, Transform rThigh, Transform rShin)
        {
            _root = root;
            _model = modelRoot;
            _height = Mathf.Max(0.5f, height);
            _spine = spine;
            _chest = chest;
            _lThigh = lThigh; _lShin = lShin; _rThigh = rThigh; _rShin = rShin;
            _layer = modelRoot != null ? modelRoot.gameObject.layer : 0;
            if (modelRoot != null)
            {
                // Must be in the bind (T) pose here: the arms calibrate from it.
                _r = HumanArm.Create(modelRoot, false);
                _l = HumanArm.Create(modelRoot, true);
            }
        }

        public void SetItem(ItemDefinition item)
        {
            if (_item != null && _item.Item == item) return;
            _item?.Destroy();
            _item = null;
            _reloadT = _useT = 0f;
            _swing = 1f;
            if (item == null || _model == null) return;
            _item = ItemInstance.Create(item, _root, _layer, true, "Held: " + item.DisplayName);
            _item.Root.localScale = Vector3.one * ItemScale;
        }

        float ItemScale => Mathf.Clamp(_height / 1.75f, 0.72f, 1.12f);

        public void Fired()
        {
            _kick = 1f;
            _slideT = 1f;
            if (_item != null && _item.Model.pumpAction) _pumpT = -0.1f;
        }

        public void Swung() => _swing = 0f;

        public void Destroy()
        {
            _item?.Destroy();
            _item = null;
        }

        /// <summary>Timers (call from Update).</summary>
        public void Tick(float dt)
        {
            _kick = Mathf.MoveTowards(_kick, 0f, dt * 6f);
            _swing = Mathf.MoveTowards(_swing, 1f, dt * 2.4f);
            _slideT = Mathf.MoveTowards(_slideT, 0f, dt * 12f);
            _pumpT = Mathf.MoveTowards(_pumpT, 1f, dt * 2.2f);
            _reloadT = Reloading ? Mathf.Repeat(_reloadT + dt / 1.7f, 1f) : 0f;
            _useT = Using ? Mathf.Min(1f, _useT + dt / 1.4f) : 0f;
            _aim = Mathf.MoveTowards(_aim, _item != null && Seat == SeatMode.None ? 1f : 0f, dt * 5f);
            _seatW = Mathf.MoveTowards(_seatW, Seat != SeatMode.None ? 1f : 0f, dt * 4f);
            if (_item != null)
            {
                bool show = !HideItem && Alive && Seat == SeatMode.None;
                if (_item.Root.gameObject.activeSelf != show) _item.Root.gameObject.SetActive(show);
            }
        }

        static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));
        static float Window(float a, float b, float c, float d, float x) => Smooth(a, b, x) * (1f - Smooth(c, d, x));

        /// <summary>Poses the arms (and the held item). Call after the body's procedural pose each frame.</summary>
        public void Apply()
        {
            if (!Valid || !Alive || _model == null || !_model.gameObject.activeInHierarchy) return;
            if (Seat != SeatMode.None) { ApplySeat(); return; }
            if (_item == null || HideItem || _aim <= 0.001f) return;

            var R = Quaternion.Euler(0f, _root.eulerAngles.y, 0f);
            var right = R * Vector3.right;
            float pitch = Mathf.Clamp(Pitch, -65f, 70f);
            var style = _item.Model.style;
            float hs = _height / 1.8f;
            float s = ItemScale;

            // Upper body leans into the aim; long guns turn the left shoulder forward.
            bool longGun = style == HoldStyle.Rifle || style == HoldStyle.Shotgun;
            bool aims = longGun || style == HoldStyle.Pistol;
            float bodyPitch = aims ? pitch * 0.55f : pitch * 0.2f;
            float twist = longGun ? -24f : style == HoldStyle.Pistol ? -6f : 0f;
            if (_spine != null) _spine.rotation = Quaternion.AngleAxis(twist * 0.4f * _aim, Vector3.up) * Quaternion.AngleAxis(bodyPitch * 0.4f * _aim, right) * _spine.rotation;
            if (_chest != null && _chest != _spine) _chest.rotation = Quaternion.AngleAxis(twist * 0.6f * _aim, Vector3.up) * Quaternion.AngleAxis(bodyPitch * 0.6f * _aim, right) * _chest.rotation;

            var A = R * Quaternion.Euler(pitch, 0f, 0f);
            var fwd = A * Vector3.forward;
            var up = A * Vector3.up;
            var shR = _r.Upper.position;
            var shL = _l.Upper.position;
            var mid = (shR + shL) * 0.5f;
            float reach = _r.Reach;
            var m = _item.Model;

            Quaternion rot;
            Vector3 pivotWorld, pivotLocal = m.right.point;
            switch (style)
            {
                case HoldStyle.Rifle:
                case HoldStyle.Shotgun:
                    rot = A * Quaternion.Euler(0f, -2f, 0f);
                    pivotLocal = m.stock;
                    pivotWorld = shR - (A * Vector3.right) * (0.05f * hs) + fwd * (0.03f * hs) + up * (0.015f * hs);
                    break;
                case HoldStyle.Pistol:
                    rot = A;
                    pivotWorld = mid + fwd * (reach * 0.8f) - up * (0.06f * hs) + (A * Vector3.right) * (0.02f * hs);
                    break;
                case HoldStyle.Blade:
                    rot = R * Quaternion.Euler(-48f + pitch * 0.4f, -8f, 0f);
                    pivotWorld = mid + R * new Vector3(0.06f, -0.2f, 0.36f) * hs;
                    break;
                case HoldStyle.Injector:
                    rot = R * Quaternion.Euler(75f, -10f, 0f);
                    pivotWorld = shR + R * new Vector3(-0.15f, -0.8f, 0.6f).normalized * (_r.GripReach * 0.85f);
                    break;
                case HoldStyle.Case:
                    rot = R * Quaternion.Euler(10f, 0f, 0f);
                    pivotLocal = Vector3.zero;
                    pivotWorld = mid + R * new Vector3(0f, -0.62f, 0.78f).normalized * (_r.GripReach * 0.82f);
                    break;
                case HoldStyle.Tablet:
                    rot = R * Quaternion.Euler(55f, 0f, 0f);   // screen (-Z) tilted up towards the face
                    pivotLocal = Vector3.zero;
                    pivotWorld = mid + R * new Vector3(0f, -0.6f, 0.8f).normalized * (_r.GripReach * 0.8f);
                    break;
                case HoldStyle.Bag:
                    rot = R;
                    pivotWorld = shR + R * new Vector3(0.12f, -1f, 0.1f).normalized * (_r.GripReach * 0.93f);
                    break;
                default:
                    rot = R * Quaternion.Euler(-15f, -25f, 0f);
                    pivotWorld = shR + R * new Vector3(-0.15f, -0.75f, 0.6f).normalized * (_r.GripReach * 0.85f);
                    break;
            }

            // Actions.
            if (_kick > 0f && aims)
            {
                pivotWorld -= fwd * (0.04f * _kick * hs);
                rot = Quaternion.AngleAxis(-9f * _kick, A * Vector3.right) * rot;
            }
            if (_swing < 1f && style == HoldStyle.Blade)
            {
                float w = Smooth(0f, 0.22f, _swing) * (1f - Smooth(0.22f, 0.42f, _swing));
                float c = Smooth(0.2f, 0.45f, _swing) * (1f - Smooth(0.55f, 1f, _swing));
                pivotWorld += (R * new Vector3(0.12f, 0.22f, -0.08f) * w + R * new Vector3(-0.3f, -0.12f, 0.2f) * c) * hs;
                rot = R * Quaternion.Euler(-30f * w + 60f * c, 25f * w - 55f * c, 25f * w - 40f * c) * Quaternion.Inverse(R) * rot;
            }
            else if (_swing < 1f)
            {
                pivotWorld += fwd * (Mathf.Sin(_swing * Mathf.PI) * 0.2f * hs);
            }
            bool shotgunLoad = Reloading && m.pumpAction;
            if (Reloading)
            {
                float tilt = Window(0f, 0.12f, 0.88f, 1f, _reloadT);
                rot = rot * Quaternion.Euler(-12f * tilt, 0f, (shotgunLoad ? 30f : -30f) * tilt);
                pivotWorld += (-up * 0.05f) * tilt * hs;
            }
            if (Using && style == HoldStyle.Case)
            {
                float w = Window(0f, 0.15f, 0.85f, 1f, _useT);
                pivotWorld += (R * new Vector3(0f, 0.06f, -0.08f) + Vector3.up * Mathf.Sin(_useT * 40f) * 0.006f) * w * hs;
            }

            _item.Root.localScale = Vector3.one * s;
            _item.Root.rotation = rot;
            _item.Root.position = pivotWorld - rot * (pivotLocal * s);
            if (longGun && m.TwoHanded)
            {
                // Short arms: slide the gun back (stock past the shoulder) and in until the support hand reaches it.
                var side = A * Vector3.right;
                float slid = 0f;
                for (int it = 0; it < 4; it++)
                {
                    float need = Vector3.Distance(_item.LeftGrip.point, shL) - _l.GripReach * 0.97f;
                    if (need <= 0.002f || slid > 0.4f * hs) break;
                    float step = Mathf.Min(need, 0.4f * hs - slid);
                    slid += step;
                    _item.Root.position += -fwd * step * 0.85f - side * step * 0.3f;
                }
            }

            // Moving parts.
            if (m.pumpAction)
            {
                float pump = _pumpT < 0f ? 0f : Mathf.Sin(Mathf.Clamp01(_pumpT) * Mathf.PI);
                if (shotgunLoad) pump = Mathf.Max(pump, Mathf.Sin(Mathf.Clamp01((_reloadT - 0.86f) / 0.12f) * Mathf.PI));
                _item.SetSlide(pump);
            }
            else _item.SetSlide(_slideT);
            float magOut = 0f;
            if (Reloading && !shotgunLoad && _item.Mag != null)
                magOut = 0.25f * Smooth(0.15f, 0.38f, _reloadT) * (1f - Smooth(0.6f, 0.8f, _reloadT));
            _item.SetMag(magOut, magOut * 25f);

            // Arms.
            var poleR = R * new Vector3(0.7f, -1f, -0.35f);
            var poleL = R * new Vector3(-0.7f, -1f, -0.2f);
            var rg = _item.RightGrip;
            _r.Hold(rg, poleR, _aim);

            HandGrip left = m.TwoHanded ? _item.LeftGrip : default;
            float leftW = left.valid ? _aim : 0f;
            if (Reloading && !shotgunLoad && m.mag != null)
            {
                float on = Window(0.08f, 0.16f, 0.82f, 0.92f, _reloadT);
                if (on > 0.5f) { left = _item.MagGrip; leftW = _aim * on; }
            }
            else if (shotgunLoad)
            {
                float p = Mathf.InverseLerp(0.1f, 0.84f, _reloadT);
                float push = p >= 1f ? 0f : Mathf.Sin(Mathf.Repeat(p * 3f, 1f) * Mathf.PI);
                var port = _item.Root.TransformPoint(m.loadPort);
                var below = port + _item.Root.TransformDirection(new Vector3(-0.03f, -0.14f, -0.02f));
                float on = Window(0.06f, 0.12f, 0.84f, 0.9f, _reloadT);
                if (on > 0.5f)
                {
                    left = HandGrip.Palm(Vector3.Lerp(below, port, push), _item.Root.TransformDirection(new Vector3(0f, 0.6f, 1f)), _item.Root.TransformDirection(new Vector3(-0.3f, -1f, 0f)), 0.55f, 0.6f);
                    leftW = _aim;
                }
            }
            if (Using && style == HoldStyle.Injector)
            {
                // Left forearm across the body; the injector goes into it.
                float raise = Window(0f, 0.18f, 0.85f, 1f, _useT);
                var armPose = HandGrip.Palm(mid + R * new Vector3(0.12f, -0.3f, 0.28f) * hs, R * new Vector3(0.9f, 0.1f, 0.3f), Vector3.up, 0.35f, 0.3f);
                _l.Hold(armPose, poleL, raise);
                float jab = Window(0.25f, 0.42f, 0.7f, 0.85f, _useT) * raise;
                if (jab > 0.001f)
                {
                    var forearm = Vector3.Lerp(_l.Lower.position, _l.Hand.position, 0.55f) + Vector3.up * 0.04f * hs;
                    var aim = Quaternion.FromToRotation(_item.Root.forward, (forearm - _item.MuzzlePosition).normalized) * _item.Root.rotation;
                    _item.Root.rotation = Quaternion.Slerp(_item.Root.rotation, aim, jab);
                    var tip = _item.MuzzlePosition;
                    _item.Root.position += (Vector3.Lerp(forearm + Vector3.up * 0.08f * hs, forearm, jab) - tip) * jab;
                    _r.Hold(_item.RightGrip, poleR, _aim);
                }
                left.valid = false;
            }
            if (left.valid && leftW > 0.001f) _l.Hold(left, poleL, leftW);
        }

        /// <summary>Short drivers (and riders over low bars) lean in until their hands reach the grips.</summary>
        void LeanToReach(HandGrip gR, HandGrip gL, Quaternion R)
        {
            float need = Mathf.Max(Vector3.Distance(gR.point, _r.Upper.position) - _r.GripReach * 0.96f,
                                   Vector3.Distance(gL.point, _l.Upper.position) - _l.GripReach * 0.96f);
            if (need <= 0f || _spine == null) return;
            float torso = Mathf.Max(0.2f, Vector3.Distance(_spine.position, _r.Upper.position));
            float ang = Mathf.Clamp(need / torso * Mathf.Rad2Deg * 1.15f, 0f, Handlebar ? 40f : 30f) * _seatW;
            var axis = R * Vector3.right;
            _spine.rotation = Quaternion.AngleAxis(ang * 0.5f, axis) * _spine.rotation;
            if (_chest != null && _chest != _spine) _chest.rotation = Quaternion.AngleAxis(ang * 0.5f, axis) * _chest.rotation;
        }

        void ApplySeat()
        {
            var R = Quaternion.Euler(0f, _root.eulerAngles.y, 0f);
            float hs = _height / 1.8f;
            if (Seat == SeatMode.Driver && Wheel != null && Handlebar)
            {
                var c = Wheel.position;
                var wr = Wheel.right;
                var knuckles = Vector3.Cross(wr, -Wheel.forward).normalized;   // up and a little forward, off the bars
                if (Vector3.Dot(knuckles, Vector3.up) < 0f) knuckles = -knuckles;
                var gR = HandGrip.Rod(c + wr * WheelRadius, -wr, (knuckles + R * Vector3.forward * 0.35f).normalized, 0.95f, -1f, 0.85f);
                var gL = HandGrip.Rod(c - wr * WheelRadius, wr, (knuckles + R * Vector3.forward * 0.35f).normalized, 0.95f, -1f, 0.85f);
                LeanToReach(gR, gL, R);
                _r.Hold(gR, R * new Vector3(0.9f, -0.6f, -0.2f), _seatW);
                _l.Hold(gL, R * new Vector3(-0.9f, -0.6f, -0.2f), _seatW);
                return;
            }
            if (Seat == SeatMode.Driver && Wheel != null)
            {
                // Hands at ten to two, turning with the wheel.
                var c = Wheel.position;
                var wr = Wheel.right;
                var wu = Wheel.up;
                var toDriver = -Wheel.forward;
                float r = WheelRadius;
                HandGrip Rim(float deg, bool isLeft)
                {
                    float a = deg * Mathf.Deg2Rad;
                    var radial = wr * Mathf.Cos(a) + wu * Mathf.Sin(a);
                    var tangent = -wr * Mathf.Sin(a) + wu * Mathf.Cos(a);   // towards the top for the right hand
                    var thumb = isLeft ? -tangent : tangent;
                    return HandGrip.Rod(c + radial * r, thumb, (radial * 0.55f + toDriver * 0.8f).normalized, 0.9f, -1f, 0.8f);
                }
                var gR = Rim(18f, false);
                var gL = Rim(162f, true);
                LeanToReach(gR, gL, R);
                _r.Hold(gR, R * new Vector3(0.8f, -1f, -0.3f), _seatW);
                _l.Hold(gL, R * new Vector3(-0.8f, -1f, -0.3f), _seatW);
                return;
            }
            // Hands resting on the thighs.
            if (_rThigh != null && _rShin != null)
                _r.Hold(HandGrip.Palm(Vector3.Lerp(_rThigh.position, _rShin.position, 0.62f) + Vector3.up * 0.07f * hs, R * new Vector3(0.05f, -0.15f, 1f), Vector3.up, 0.35f, 0.3f),
                        R * new Vector3(0.6f, -0.4f, -1f), _seatW);
            if (_lThigh != null && _lShin != null)
                _l.Hold(HandGrip.Palm(Vector3.Lerp(_lThigh.position, _lShin.position, 0.62f) + Vector3.up * 0.07f * hs, R * new Vector3(-0.05f, -0.15f, 1f), Vector3.up, 0.35f, 0.3f),
                        R * new Vector3(-0.6f, -0.4f, -1f), _seatW);
        }
    }
}
