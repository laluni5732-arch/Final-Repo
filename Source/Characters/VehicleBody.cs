using Bounties;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Characters;

[DefaultExecutionOrder(-100)]
[DisallowMultipleComponent]
public class VehicleBody : MonoBehaviour
{
	private CityPlayerDriver _driver;

	private PlayerCharacter _character;

	private Transform _root;

	private BountyRig _rig;

	private HeldItemPose _hands;

	private CharacterDefinition _built;

	private CarEntry _entry;

	private CarEntry.BodyPose _pose;

	private HumanArm _armL;

	private HumanArm _armR;

	private void Awake()
	{
		_driver = GetComponent<CityPlayerDriver>();
		_character = GetComponent<PlayerCharacter>();
	}

	private void LateUpdate()
	{
		if (_driver == null)
		{
			_driver = GetComponent<CityPlayerDriver>();
		}
		CityVehicle cityVehicle = ((_driver != null) ? _driver.Vehicle : null);
		CarEntry carEntry = (_entry = ((_driver != null) ? _driver.Entry : null));
		if (!(cityVehicle != null) || cityVehicle.Model == null || cityVehicle.Model.seats == null || (_driver.CameraMode == 2 && carEntry == null))
		{
			if (_root != null && _root.gameObject.activeSelf)
			{
				_root.gameObject.SetActive(value: false);
			}
			return;
		}
		CharacterDefinition characterDefinition = ((_character != null) ? _character.Definition : null);
		if (characterDefinition == null || characterDefinition.model == null)
		{
			return;
		}
		if (_root == null || characterDefinition != _built)
		{
			Build(characterDefinition);
		}
		if (_root == null)
		{
			return;
		}
		if (!_root.gameObject.activeSelf)
		{
			_root.gameObject.SetActive(value: true);
		}
		if (carEntry != null)
		{
			if (_rig != null)
			{
				carEntry.PlayerHip = _rig.HipHeight;
				_rig.Straddle = 0f;
			}
			_pose = carEntry.PlayerPose(carEntry.T);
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
		if (_rig != null)
		{
			_rig.Hunch = 6f;
		}
		int num = Mathf.Clamp(_driver.Seat, 0, cityVehicle.Model.seats.Length - 1);
		bool twoWheeler = cityVehicle.Model.twoWheeler;
		Transform rideFrame = cityVehicle.RideFrame;
		Vector3 up = rideFrame.up;
		float num2 = ((_rig != null) ? _rig.HipHeight : (characterDefinition.height * 0.5f));
		_root.SetPositionAndRotation(cityVehicle.SeatPosition(num) - up * num2, Quaternion.LookRotation(rideFrame.forward, up));
		if (_rig != null)
		{
			_rig.Sit = (twoWheeler ? 0f : 1f);
			_rig.Straddle = (twoWheeler ? 1f : 0f);
			_rig.MoveSpeed = 0f;
			_rig.HasLookTarget = false;
		}
		if (_hands != null)
		{
			_hands.Seat = ((num == 0) ? HeldItemPose.SeatMode.Driver : HeldItemPose.SeatMode.Passenger);
			_hands.Wheel = cityVehicle.SteeringWheel;
			_hands.Handlebar = twoWheeler;
			_hands.WheelRadius = cityVehicle.Model.steeringRadius;
			_hands.Tick(Time.deltaTime);
		}
	}

	private void Build(CharacterDefinition def)
	{
		Clear();
		_built = def;
		_root = new GameObject("Your Body (in car)").transform;
		Transform transform = new GameObject("Body").transform;
		transform.SetParent(_root, worldPositionStays: false);
		_rig = CharacterModels.Spawn(def, transform);
		if (_rig != null && _rig.IsHumanoid)
		{
			_armL = HumanArm.Create(_rig.transform, left: true);
			_armR = HumanArm.Create(_rig.transform, left: false);
			_hands = new HeldItemPose(_root, _rig.transform, def.height, _rig.Spine, _rig.Chest, _rig.LThigh, _rig.LShin, _rig.RThigh, _rig.RShin);
			if (_hands.Valid)
			{
				_rig.Posed += OnPosed;
			}
			else
			{
				_hands = null;
			}
		}
	}

	private void OnPosed()
	{
		if (_entry == null)
		{
			_hands?.Apply();
			return;
		}
		if (_rig.Chest != null && Mathf.Abs(_pose.twist) > 0.01f)
		{
			_rig.Chest.rotation = Quaternion.AngleAxis(_pose.twist, Vector3.up) * _rig.Chest.rotation;
		}
		Transform transform = ((_entry.Vehicle != null) ? _entry.Vehicle.transform : null);
		if (!(transform == null))
		{
			Vector3 right = _root.right;
			if (_armR != null && _pose.rightW > 0.01f)
			{
				HandGrip g = ((_entry.T < _entry.OpenEnd) ? HandGrip.Rod(_pose.rightHand, transform.forward, -transform.right, 0.85f) : HandGrip.Rod(_pose.rightHand, Vector3.up, -_root.forward + Vector3.up * 0.3f, 0.95f));
				_armR.Hold(in g, right * 0.6f + Vector3.down, _pose.rightW);
			}
			if (_armL != null && _pose.leftW > 0.01f)
			{
				HandGrip g2 = ((_entry.T >= _entry.ClimbEnd) ? HandGrip.Rod(_pose.leftHand, Vector3.up, -transform.right, 0.9f) : ((!(_entry.T >= _entry.PullEnd)) ? HandGrip.Rod(_pose.leftHand, Vector3.up, -_root.forward + Vector3.up * 0.3f, 0.95f) : HandGrip.Palm(_pose.leftHand, transform.right, Vector3.up, 0.45f)));
				_armL.Hold(in g2, -right * 0.6f + Vector3.down, _pose.leftW);
			}
		}
	}

	private void Clear()
	{
		if (_rig != null)
		{
			_rig.Posed -= OnPosed;
		}
		_hands?.Destroy();
		_hands = null;
		_armL = (_armR = null);
		_rig = null;
		if (_root != null)
		{
			Object.Destroy(_root.gameObject);
		}
		_root = null;
	}

	private void OnDestroy()
	{
		Clear();
	}
}
