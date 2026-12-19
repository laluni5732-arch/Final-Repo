using Bounties;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Characters
{
    /// <summary>
    /// Your own character, seen sitting in the car from the chase cameras: in the driver's seat with its hands on
    /// the (turning) steering wheel, or in a passenger seat with its hands in its lap. Hidden on foot and in the
    /// first-person seat view (the camera is inside the head there). Added by <see cref="PlayerCharacter"/>.
    /// </summary>
    [DefaultExecutionOrder(-100)]   // placed before the body's procedural pose runs
    [DisallowMultipleComponent]
    public class VehicleBody : MonoBehaviour
    {
        CityPlayerDriver _driver;
        PlayerCharacter _character;
        Transform _root;
        BountyRig _rig;
        HeldItemPose _hands;
        CharacterDefinition _built;

        void Awake()
        {
            _driver = GetComponent<CityPlayerDriver>();
            _character = GetComponent<PlayerCharacter>();
        }

        void LateUpdate()
        {
            if (_driver == null) _driver = GetComponent<CityPlayerDriver>();
            var v = _driver != null ? _driver.Vehicle : null;
            var entry = _driver != null ? _driver.Entry : null;
            _entry = entry;
            bool show = v != null && v.Model != null && v.Model.seats != null && (_driver.CameraMode != 2 || entry != null);
            if (!show)
            {
                if (_root != null && _root.gameObject.activeSelf) _root.gameObject.SetActive(false);
                return;
            }
            var def = _character != null ? _character.Definition : null;
            if (def == null || def.model == null) return;
            if (_root == null || def != _built) Build(def);
            if (_root == null) return;
            if (!_root.gameObject.activeSelf) _root.gameObject.SetActive(true);

            if (entry != null)
            {
                // Getting in: walk up, open the door, (drag the driver out,) climb in.
                if (_rig != null) { entry.PlayerHip = _rig.HipHeight; _rig.Straddle = 0f; }
                _pose = entry.PlayerPose(entry.T);
                _root.SetPositionAndRotation(_pose.position, _pose.rotation);
                if (_rig != null)
                {
                    _rig.Sit = _pose.sit;
                    _rig.MoveSpeed = _pose.moveSpeed;
                    _rig.Hunch = 6f + _pose.lean;
                    _rig.HasLookTarget = false;
                }
                return;
            }
            if (_rig != null) _rig.Hunch = 6f;

            int seat = Mathf.Clamp(_driver.Seat, 0, v.Model.seats.Length - 1);
            bool bike = v.Model.twoWheeler;
            var frame = v.RideFrame;   // a motorbike's riders lean with it
            var up = frame.up;
            float hip = _rig != null ? _rig.HipHeight : def.height * 0.5f;
            _root.SetPositionAndRotation(v.SeatPosition(seat) - up * hip, Quaternion.LookRotation(frame.forward, up));
            if (_rig != null) { _rig.Sit = bike ? 0f : 1f; _rig.Straddle = bike ? 1f : 0f; _rig.MoveSpeed = 0f; _rig.HasLookTarget = false; }
            if (_hands != null)
            {
                _hands.Seat = seat == 0 ? HeldItemPose.SeatMode.Driver : HeldItemPose.SeatMode.Passenger;
                _hands.Wheel = v.SteeringWheel;
                _hands.Handlebar = bike;
                _hands.WheelRadius = v.Model.steeringRadius;
                _hands.Tick(Time.deltaTime);
            }
        }

        void Build(CharacterDefinition def)
        {
            Clear();
            _built = def;
            _root = new GameObject("Your Body (in car)").transform;
            var model = new GameObject("Body").transform;
            model.SetParent(_root, false);
            _rig = CharacterModels.Spawn(def, model, 0.6f);
            if (_rig != null && _rig.IsHumanoid)
            {
                // Both are calibrated from the bind pose the model is still in here.
                _armL = HumanArm.Create(_rig.transform, true);
                _armR = HumanArm.Create(_rig.transform, false);
                _hands = new HeldItemPose(_root, _rig.transform, def.height, _rig.Spine, _rig.Chest, _rig.LThigh, _rig.LShin, _rig.RThigh, _rig.RShin);
                if (_hands.Valid) _rig.Posed += OnPosed;
                else _hands = null;
            }
        }

        CarEntry _entry;
        CarEntry.BodyPose _pose;
        HumanArm _armL, _armR;

        void OnPosed()
        {
            if (_entry == null) { _hands?.Apply(); return; }
            // Boarding: twist the upper body, and the hands go where the choreography says (door handle, the
            // driver's collar, the roof edge, the door pull).
            if (_rig.Chest != null && Mathf.Abs(_pose.twist) > 0.01f)
                _rig.Chest.rotation = Quaternion.AngleAxis(_pose.twist, Vector3.up) * _rig.Chest.rotation;
            var car = _entry.Vehicle != null ? _entry.Vehicle.transform : null;
            if (car == null) return;
            var right = _root.right;
            if (_armR != null && _pose.rightW > 0.01f)
            {
                var g = _entry.T < _entry.OpenEnd
                    ? HandGrip.Rod(_pose.rightHand, car.forward, -car.right, 0.85f)               // the door handle
                    : HandGrip.Rod(_pose.rightHand, Vector3.up, -_root.forward + Vector3.up * 0.3f, 0.95f);   // a fistful of collar
                _armR.Hold(g, right * 0.6f + Vector3.down, _pose.rightW);
            }
            if (_armL != null && _pose.leftW > 0.01f)
            {
                HandGrip g;
                if (_entry.T >= _entry.ClimbEnd) g = HandGrip.Rod(_pose.leftHand, Vector3.up, -car.right, 0.9f);            // the door pull
                else if (_entry.T >= _entry.PullEnd) g = HandGrip.Palm(_pose.leftHand, car.right, Vector3.up, 0.45f);  // on the roof edge
                else g = HandGrip.Rod(_pose.leftHand, Vector3.up, -_root.forward + Vector3.up * 0.3f, 0.95f);
                _armL.Hold(g, -right * 0.6f + Vector3.down, _pose.leftW);
            }
        }

        void Clear()
        {
            if (_rig != null) _rig.Posed -= OnPosed;
            _hands?.Destroy();
            _hands = null;
            _armL = _armR = null;
            _rig = null;
            if (_root != null) Destroy(_root.gameObject);
            _root = null;
        }

        void OnDestroy() => Clear();
    }
}
