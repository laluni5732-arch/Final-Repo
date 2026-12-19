using System;
using System.Collections.Generic;
using GameHUD;
using UnityEngine;

namespace CyberpunkCity;

[DefaultExecutionOrder(-100)]
public class CityElevator : MonoBehaviour
{
	public enum State
	{
		Idle,
		Opening,
		Open,
		Closing,
		Moving
	}

	public struct NetState
	{
		public byte state;

		public byte stop;

		public sbyte direction;

		public float carY;

		public float velocity;

		public float doorT;

		public ulong carCalls;

		public ulong hallUp;

		public ulong hallDown;
	}

	public static readonly List<CityElevator> All = new List<CityElevator>();

	[Header("Stops")]
	public float[] stopHeights;

	public string[] stopNames;

	[Header("Parts")]
	public Transform car;

	public Transform carDoorLeft;

	public Transform carDoorRight;

	public Transform[] landingDoorLeft;

	public Transform[] landingDoorRight;

	public CitySegmentDisplay carDisplay;

	public CitySegmentDisplay[] hallDisplays;

	public List<CityElevatorButton> buttons = new List<CityElevatorButton>();

	public AudioSource humSource;

	public AudioSource chimeSource;

	[Tooltip("World-space box in front of the doors (local to each stop: centre offset from the stop's door sill).")]
	public Vector3 doorSensorSize = new Vector3(1.3f, 2f, 1.2f);

	public Vector3 doorSillLocal;

	[Header("Drive")]
	public float maxSpeed = 2.5f;

	public float maxAcceleration = 1f;

	public float maxJerk = 1.6f;

	[Header("Doors")]
	public float doorPanelTravel = 0.58f;

	public float doorSpeed = 0.55f;

	public float dwellTime = 4f;

	public float startStop;

	private bool[] _carCalls;

	private bool[] _hallUp;

	private bool[] _hallDown;

	private float _carY;

	private float _velocity;

	private float _accel;

	private float _doorT;

	private float _dwell;

	private float _settleT = 10f;

	private int _target = -1;

	private bool _closeRequested;

	private Vector3 _carDoorLClosed;

	private Vector3 _carDoorRClosed;

	private Vector3[] _landLClosed;

	private Vector3[] _landRClosed;

	private CityMovingPlatform _platform;

	private float _flash;

	private NetState _net;

	private float _netTime = -1f;

	private State _lastState;

	private int _lastStop;

	private int _lastDir;

	private readonly List<Vector3> _people = new List<Vector3>(4);

	public int NetIndex => All.IndexOf(this);

	public State CurrentState { get; private set; }

	public int CurrentStop { get; private set; }

	public int Direction { get; private set; }

	public float Velocity => _velocity;

	public int StopCount
	{
		get
		{
			if (stopHeights == null)
			{
				return 0;
			}
			return stopHeights.Length;
		}
	}

	public bool AnyFlash => _flash > 0f;

	public static event Action<CityElevator> NetDirty;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		All.Clear();
		CityElevator.NetDirty = null;
	}

	private void OnEnable()
	{
		if (!All.Contains(this))
		{
			All.Add(this);
		}
	}

	private void OnDisable()
	{
		All.Remove(this);
	}

	private void Awake()
	{
		int stopCount = StopCount;
		_carCalls = new bool[stopCount];
		_hallUp = new bool[stopCount];
		_hallDown = new bool[stopCount];
		CurrentStop = Mathf.Clamp(Mathf.RoundToInt(startStop), 0, Mathf.Max(0, stopCount - 1));
		_carY = ((stopCount > 0) ? stopHeights[CurrentStop] : car.position.y);
		_platform = car.GetComponent<CityMovingPlatform>();
		if (_platform == null)
		{
			_platform = car.gameObject.AddComponent<CityMovingPlatform>();
		}
		if (carDoorLeft != null)
		{
			_carDoorLClosed = carDoorLeft.localPosition;
		}
		if (carDoorRight != null)
		{
			_carDoorRClosed = carDoorRight.localPosition;
		}
		_landLClosed = new Vector3[stopCount];
		_landRClosed = new Vector3[stopCount];
		for (int i = 0; i < stopCount; i++)
		{
			if (landingDoorLeft != null && i < landingDoorLeft.Length && landingDoorLeft[i] != null)
			{
				_landLClosed[i] = landingDoorLeft[i].localPosition;
			}
			if (landingDoorRight != null && i < landingDoorRight.Length && landingDoorRight[i] != null)
			{
				_landRClosed[i] = landingDoorRight[i].localPosition;
			}
		}
		PlaceCar(0f);
		_platform.ResetTracking();
	}

	public void Press(CityElevatorButton.Kind kind, int stop)
	{
		if (CityNet.IsClient && CityNet.ElevatorPress != null)
		{
			CityNet.ElevatorPress(NetIndex, (int)kind, stop);
			return;
		}
		switch (kind)
		{
		case CityElevatorButton.Kind.CarCall:
			PressCarButton(stop);
			break;
		case CityElevatorButton.Kind.HallUp:
			PressHallButton(stop, 1);
			break;
		case CityElevatorButton.Kind.HallDown:
			PressHallButton(stop, -1);
			break;
		case CityElevatorButton.Kind.Open:
			RequestOpen();
			break;
		case CityElevatorButton.Kind.Close:
			RequestClose();
			break;
		}
		CityElevator.NetDirty?.Invoke(this);
	}

	public void PressCarButton(int stop)
	{
		if (stop >= 0 && stop < StopCount)
		{
			if (stop == CurrentStop && CurrentState != State.Moving)
			{
				RequestOpen();
			}
			else
			{
				_carCalls[stop] = true;
			}
		}
	}

	public void PressHallButton(int stop, int dir)
	{
		if (stop >= 0 && stop < StopCount)
		{
			if (stop == CurrentStop && CurrentState != State.Moving)
			{
				RequestOpen();
			}
			else if (dir > 0)
			{
				_hallUp[stop] = true;
			}
			else
			{
				_hallDown[stop] = true;
			}
		}
	}

	public void RequestOpen()
	{
		if (CurrentState != State.Moving)
		{
			_closeRequested = false;
			if (CurrentState == State.Closing || CurrentState == State.Idle)
			{
				CurrentState = State.Opening;
			}
			else if (CurrentState == State.Open)
			{
				_dwell = Mathf.Max(_dwell, dwellTime);
			}
		}
	}

	public void RequestClose()
	{
		if (CurrentState == State.Open)
		{
			_closeRequested = true;
		}
	}

	private static ulong Mask(bool[] a)
	{
		ulong num = 0uL;
		for (int i = 0; i < a.Length && i < 64; i++)
		{
			if (a[i])
			{
				num |= (ulong)(1L << i);
			}
		}
		return num;
	}

	private static void Unmask(ulong m, bool[] a)
	{
		for (int i = 0; i < a.Length && i < 64; i++)
		{
			a[i] = (m & (ulong)(1L << i)) != 0;
		}
	}

	public NetState CaptureNetState()
	{
		return new NetState
		{
			state = (byte)CurrentState,
			stop = (byte)CurrentStop,
			direction = (sbyte)Direction,
			carY = _carY,
			velocity = _velocity,
			doorT = _doorT,
			carCalls = Mask(_carCalls),
			hallUp = Mask(_hallUp),
			hallDown = Mask(_hallDown)
		};
	}

	public void ApplyNetState(NetState s, float age)
	{
		if (_carCalls == null)
		{
			return;
		}
		State currentState = CurrentState;
		_net = s;
		_netTime = Time.unscaledTime - Mathf.Clamp(age, 0f, 0.5f);
		CurrentState = (State)s.state;
		CurrentStop = Mathf.Clamp(s.stop, 0, Mathf.Max(0, StopCount - 1));
		Direction = s.direction;
		Unmask(s.carCalls, _carCalls);
		Unmask(s.hallUp, _hallUp);
		Unmask(s.hallDown, _hallDown);
		if (currentState == State.Moving && CurrentState != State.Moving)
		{
			_settleT = 0f;
			if (chimeSource != null && chimeSource.clip != null)
			{
				chimeSource.Play();
			}
			AnnounceArrival();
		}
		if (Mathf.Abs(s.carY - _carY) > 3f)
		{
			_carY = s.carY;
			_velocity = s.velocity;
		}
		if (Mathf.Abs(s.doorT - _doorT) > 0.5f)
		{
			_doorT = s.doorT;
		}
	}

	private void UpdateRemote(float dt)
	{
		if (!(_netTime < 0f))
		{
			float a = Time.unscaledTime - _netTime;
			float num = ((_net.state == 4) ? (_net.carY + _net.velocity * Mathf.Min(a, 0.4f)) : _net.carY);
			if (_net.state == 4 && StopCount > 0)
			{
				num = Mathf.Clamp(num, stopHeights[0], stopHeights[StopCount - 1]);
			}
			float t = 1f - Mathf.Exp((0f - dt) * 10f);
			float num2 = Mathf.Lerp(_carY, num, t);
			_velocity = ((dt > 0f) ? ((num2 - _carY) / dt) : 0f);
			_carY = num2;
			State state = (State)_net.state;
			bool flag = state == State.Opening || state == State.Open;
			_doorT = Mathf.MoveTowards(_doorT, flag ? 1f : 0f, dt * doorSpeed / doorPanelTravel);
		}
	}

	public void FlashButton()
	{
		_flash = 0.35f;
	}

	public string StopName(int stop)
	{
		if (stopNames == null || stop < 0 || stop >= stopNames.Length)
		{
			return (stop + 1).ToString();
		}
		return stopNames[stop];
	}

	public string FloorPhrase(int stop)
	{
		string text = StopName(stop);
		if (!(text == "L"))
		{
			if (!(text == "R"))
			{
				return "floor " + text;
			}
			return "the roof";
		}
		return "the lobby";
	}

	public bool LocalRiderInside()
	{
		CityPlayerController active = CityPlayerController.Active;
		if (active == null || car == null)
		{
			return false;
		}
		Vector3 vector = car.InverseTransformPoint(active.transform.position);
		if (Mathf.Abs(vector.x) < 1.2f && Mathf.Abs(vector.z) < 1.2f && vector.y > -0.5f)
		{
			return vector.y < 2.6f;
		}
		return false;
	}

	private void AnnounceArrival()
	{
		if (LocalRiderInside())
		{
			HUDMessages.Show(char.ToUpperInvariant(FloorPhrase(CurrentStop)[0]) + FloorPhrase(CurrentStop).Substring(1) + ": doors opening", HUDTheme.Accent);
		}
	}

	public bool IsCarCallLit(int stop)
	{
		if (stop >= 0 && stop < StopCount)
		{
			return _carCalls[stop];
		}
		return false;
	}

	public bool IsHallLit(int stop, int dir)
	{
		if (stop >= 0 && stop < StopCount)
		{
			if (dir <= 0)
			{
				return _hallDown[stop];
			}
			return _hallUp[stop];
		}
		return false;
	}

	private void Update()
	{
		float deltaTime = Time.deltaTime;
		if (_flash > 0f)
		{
			_flash -= deltaTime;
		}
		if (CityNet.IsClient && _netTime >= 0f)
		{
			UpdateRemote(deltaTime);
			_settleT += deltaTime;
			PlaceCar(SettleOffset());
			ApplyDoors();
			UpdateIndicators();
			UpdateAudio();
			return;
		}
		switch (CurrentState)
		{
		case State.Idle:
			UpdateIdle();
			break;
		case State.Opening:
			_doorT = Mathf.MoveTowards(_doorT, 1f, deltaTime * doorSpeed / doorPanelTravel);
			if (_doorT >= 1f)
			{
				CurrentState = State.Open;
				_dwell = dwellTime;
				_closeRequested = false;
			}
			break;
		case State.Open:
			ClearCallsAt(CurrentStop, onlyDirection: false);
			_dwell -= deltaTime;
			if (DoorwayBlocked())
			{
				_dwell = Mathf.Max(_dwell, 1.2f);
			}
			else if (_closeRequested)
			{
				_dwell = 0f;
			}
			if (_dwell <= 0f)
			{
				CurrentState = State.Closing;
			}
			break;
		case State.Closing:
			if (DoorwayBlocked() || _carCalls[CurrentStop])
			{
				_carCalls[CurrentStop] = false;
				CurrentState = State.Opening;
				break;
			}
			_doorT = Mathf.MoveTowards(_doorT, 0f, deltaTime * doorSpeed / doorPanelTravel);
			if (_doorT <= 0f)
			{
				CurrentState = State.Idle;
			}
			break;
		case State.Moving:
			UpdateMoving(deltaTime);
			break;
		}
		_settleT += deltaTime;
		PlaceCar(SettleOffset());
		ApplyDoors();
		UpdateIndicators();
		UpdateAudio();
		if (CurrentState != _lastState || CurrentStop != _lastStop || Direction != _lastDir)
		{
			_lastState = CurrentState;
			_lastStop = CurrentStop;
			_lastDir = Direction;
			CityElevator.NetDirty?.Invoke(this);
		}
	}

	public void TakeOverAuthority()
	{
		_netTime = -1f;
		if (_carCalls != null)
		{
			for (int i = 0; i < StopCount; i++)
			{
				bool[] carCalls = _carCalls;
				int num = i;
				bool flag;
				_hallUp[i] = (flag = (_hallDown[i] = false));
				carCalls[num] = flag;
			}
			if (CurrentState == State.Moving)
			{
				_target = NearestStop(_carY);
				_carCalls[_target] = true;
			}
		}
	}

	private void UpdateIdle()
	{
		if (_carCalls[CurrentStop] || _hallUp[CurrentStop] || _hallDown[CurrentStop])
		{
			ClearCallsAt(CurrentStop, onlyDirection: false);
			CurrentState = State.Opening;
			return;
		}
		int num = NextTarget();
		if (num < 0)
		{
			Direction = 0;
			return;
		}
		_target = num;
		Direction = ((stopHeights[num] > _carY) ? 1 : (-1));
		_velocity = 0f;
		_accel = 0f;
		CurrentState = State.Moving;
	}

	private int NextTarget()
	{
		int stopCount = StopCount;
		int num = ((Direction != 0) ? Direction : 0);
		if (num != 0)
		{
			int num2 = ScanAhead(num);
			if (num2 >= 0)
			{
				return num2;
			}
			int num3 = ScanAhead(-num);
			if (num3 >= 0)
			{
				Direction = -num;
				return num3;
			}
			return -1;
		}
		int result = -1;
		float num4 = float.MaxValue;
		for (int i = 0; i < stopCount; i++)
		{
			if (_carCalls[i] || _hallUp[i] || _hallDown[i])
			{
				float num5 = Mathf.Abs(stopHeights[i] - _carY);
				if (num5 < num4)
				{
					num4 = num5;
					result = i;
				}
			}
		}
		return result;
	}

	private int ScanAhead(int dir)
	{
		int stopCount = StopCount;
		for (int i = CurrentStop + dir; i >= 0 && i < stopCount; i += dir)
		{
			if (_carCalls[i] || ((dir > 0) ? _hallUp[i] : _hallDown[i]))
			{
				return i;
			}
		}
		int num = ((dir > 0) ? (stopCount - 1) : 0);
		while ((dir > 0) ? (num > CurrentStop) : (num < CurrentStop))
		{
			if (_hallUp[num] || _hallDown[num])
			{
				return num;
			}
			num -= dir;
		}
		return -1;
	}

	private void UpdateMoving(float dt)
	{
		for (int i = 0; i < StopCount; i++)
		{
			if ((_carCalls[i] || ((Direction > 0) ? _hallUp[i] : _hallDown[i])) && i != _target)
			{
				float num = (stopHeights[i] - _carY) * (float)Direction;
				float num2 = (stopHeights[_target] - _carY) * (float)Direction;
				if (num > StoppingDistance() + 0.05f && num < num2)
				{
					_target = i;
				}
			}
		}
		float num3 = stopHeights[_target];
		float num4 = (num3 - _carY) * (float)Direction;
		float num5 = Mathf.Min(maxSpeed, Mathf.Sqrt(2f * maxAcceleration * Mathf.Max(0f, num4 - 0.004f)) * 0.92f);
		if (num4 < 0.35f)
		{
			num5 = Mathf.Max(num5, 0.08f * Mathf.Clamp01(num4 / 0.05f));
		}
		float target = Mathf.Clamp((num5 * (float)Direction - _velocity) / Mathf.Max(dt, 0.0001f), 0f - maxAcceleration, maxAcceleration);
		_accel = Mathf.MoveTowards(_accel, target, maxJerk * dt);
		_velocity += _accel * dt;
		if (_velocity * (float)Direction < 0f)
		{
			_velocity = 0f;
		}
		if (Mathf.Abs(_velocity) > maxSpeed)
		{
			_velocity = Mathf.Sign(_velocity) * maxSpeed;
			_accel = 0f;
		}
		float num6 = _velocity * dt;
		if (Mathf.Abs(num6) >= Mathf.Abs(num3 - _carY) || num4 <= 0.002f)
		{
			_carY = num3;
			Arrive();
		}
		else
		{
			_carY += num6;
			CurrentStop = NearestStop(_carY);
		}
	}

	private float StoppingDistance()
	{
		return _velocity * _velocity / (2f * maxAcceleration) + Mathf.Abs(_velocity) * (maxAcceleration / maxJerk);
	}

	private void Arrive()
	{
		_velocity = 0f;
		_accel = 0f;
		CurrentStop = _target;
		_target = -1;
		bool flag = Direction != 0 && ScanAheadStrict(Direction);
		ClearCallsAt(CurrentStop, flag);
		if (!flag)
		{
			Direction = (ScanAheadStrict(-Direction) ? (-Direction) : 0);
		}
		_settleT = 0f;
		if (chimeSource != null && chimeSource.clip != null)
		{
			chimeSource.Play();
		}
		CurrentState = State.Opening;
		AnnounceArrival();
	}

	private bool ScanAheadStrict(int dir)
	{
		if (dir == 0)
		{
			return false;
		}
		for (int i = CurrentStop + dir; i >= 0 && i < StopCount; i += dir)
		{
			if (_carCalls[i] || _hallUp[i] || _hallDown[i])
			{
				return true;
			}
		}
		return false;
	}

	private void ClearCallsAt(int stop, bool onlyDirection)
	{
		_carCalls[stop] = false;
		if (!onlyDirection || Direction == 0)
		{
			_hallUp[stop] = false;
			_hallDown[stop] = false;
		}
		else if (Direction > 0)
		{
			_hallUp[stop] = false;
		}
		else
		{
			_hallDown[stop] = false;
		}
	}

	private int NearestStop(float y)
	{
		int result = 0;
		float num = float.MaxValue;
		for (int i = 0; i < StopCount; i++)
		{
			float num2 = Mathf.Abs(stopHeights[i] - y);
			if (num2 < num)
			{
				num = num2;
				result = i;
			}
		}
		return result;
	}

	private float SettleOffset()
	{
		if (!(_settleT < 2f))
		{
			return 0f;
		}
		return -0.012f * Mathf.Exp((0f - _settleT) * 5f) * Mathf.Cos(_settleT * 22f);
	}

	private void PlaceCar(float offset)
	{
		Vector3 position = car.position;
		position.y = _carY + offset;
		_platform.MoveTo(position);
	}

	private bool DoorwayBlocked()
	{
		Vector3 vector = car.TransformPoint(doorSillLocal);
		Quaternion quaternion = Quaternion.Inverse(car.rotation);
		foreach (Vector3 item in CityNet.PeoplePositions(_people))
		{
			Vector3 vector2 = quaternion * (item + Vector3.up * 0.9f - vector);
			if (Mathf.Abs(vector2.x) < doorSensorSize.x * 0.5f && Mathf.Abs(vector2.y - 0.9f) < doorSensorSize.y * 0.5f && Mathf.Abs(vector2.z) < doorSensorSize.z * 0.5f)
			{
				return true;
			}
		}
		return false;
	}

	private void ApplyDoors()
	{
		float num = Mathf.SmoothStep(0f, 1f, _doorT);
		float num2 = doorPanelTravel * num;
		if (carDoorLeft != null)
		{
			carDoorLeft.localPosition = _carDoorLClosed + Vector3.left * num2;
		}
		if (carDoorRight != null)
		{
			carDoorRight.localPosition = _carDoorRClosed + Vector3.right * num2;
		}
		for (int i = 0; i < StopCount; i++)
		{
			float num3 = ((i == CurrentStop && CurrentState != State.Moving) ? num2 : 0f);
			if (landingDoorLeft != null && i < landingDoorLeft.Length && landingDoorLeft[i] != null)
			{
				landingDoorLeft[i].localPosition = _landLClosed[i] + Vector3.left * num3;
			}
			if (landingDoorRight != null && i < landingDoorRight.Length && landingDoorRight[i] != null)
			{
				landingDoorRight[i].localPosition = _landRClosed[i] + Vector3.right * num3;
			}
		}
	}

	private void UpdateIndicators()
	{
		string text = ((Direction > 0) ? "^" : ((Direction < 0) ? "v" : " "));
		string text2 = ((stopNames != null && CurrentStop < stopNames.Length) ? stopNames[CurrentStop] : (CurrentStop + 1).ToString()) + text;
		if (carDisplay != null)
		{
			carDisplay.SetText(text2);
		}
		if (hallDisplays != null)
		{
			CitySegmentDisplay[] array = hallDisplays;
			foreach (CitySegmentDisplay citySegmentDisplay in array)
			{
				if (citySegmentDisplay != null)
				{
					citySegmentDisplay.SetText(text2);
				}
			}
		}
		foreach (CityElevatorButton button in buttons)
		{
			if (button != null)
			{
				button.RefreshLight(this);
			}
		}
	}

	private void UpdateAudio()
	{
		if (!(humSource == null))
		{
			float num = Mathf.Abs(_velocity) / Mathf.Max(0.01f, maxSpeed);
			humSource.volume = Mathf.Lerp(humSource.volume, 0.05f + 0.35f * num, 0.1f);
			humSource.pitch = 0.8f + 0.4f * num;
		}
	}

	private void OnDrawGizmosSelected()
	{
		if (stopHeights != null && !(car == null))
		{
			Gizmos.color = Color.yellow;
			float[] array = stopHeights;
			foreach (float num in array)
			{
				Gizmos.DrawWireCube(new Vector3(car.position.x, num + 1.3f, car.position.z), new Vector3(2.2f, 2.6f, 2.2f));
			}
		}
	}
}
