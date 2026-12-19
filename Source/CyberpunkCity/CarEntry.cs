using System;
using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity;

public sealed class CarEntry
{
	public struct BodyPose
	{
		public Vector3 position;

		public Quaternion rotation;

		public float sit;

		public float moveSpeed;

		public float lean;

		public float twist;

		public Vector3 rightHand;

		public Vector3 leftHand;

		public float rightW;

		public float leftW;
	}

	public struct VictimState
	{
		public Vector3 position;

		public Quaternion rotation;

		public float sit;

		public float down;

		public float moveSpeed;

		public bool flinch;
	}

	public const float JogSpeed = 3.6f;

	public readonly CityVehicle Vehicle;

	public readonly bool Carjack;

	public readonly float StartTime;

	public readonly float WalkEnd;

	public readonly float OpenEnd;

	public readonly float GrabEnd;

	public readonly float PullEnd;

	public readonly float ClimbEnd;

	public readonly float End;

	public float PlayerHip = 0.95f;

	private readonly Vector3[] _path;

	private readonly float[] _cum;

	private readonly float _hw;

	private readonly float _zF;

	private readonly float _zR;

	private readonly Vector3 _seat;

	private readonly Vector3 _approach;

	private readonly Vector3 _open;

	private readonly Vector3 _grab;

	private readonly Vector3 _grabBack;

	private readonly Vector3 _sill;

	private readonly Vector3 _victimEnd;

	private readonly Vector3 _carPos;

	private readonly Quaternion _carRot;

	public float T => Time.time - StartTime;

	public bool Done => T >= End;

	public float VictimThrowTime => GrabEnd + (PullEnd - GrabEnd) * 0.5f;

	public float VictimUpTime => PullEnd + 1.6f;

	public float VictimRunTime => VictimUpTime + 0.9f;

	public Vector3 ThrowDirection => _carRot * new Vector3(-0.8f, 0f, -0.6f).normalized;

	public static event Action<CarEntry> Started;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		CarEntry.Started = null;
	}

	public CarEntry(CityVehicle vehicle, Vector3 playerWorld, bool carjack)
	{
		Vehicle = vehicle;
		Carjack = carjack;
		StartTime = Time.time;
		_carPos = vehicle.transform.position;
		_carRot = vehicle.transform.rotation;
		CityCarFactory.Model model = vehicle.Model;
		_hw = model.HalfWidth;
		_zF = model.doorHinge.z;
		_zR = model.doorHinge.z - model.doorLength;
		_seat = ((model.seats != null && model.seats.Length != 0) ? model.seats[0] : (model.driverEye - new Vector3(0f, 0.55f, 0f)));
		_approach = new Vector3(0f - _hw - 0.42f, 0f, _zR - 0.34f);
		_open = new Vector3(0f - _hw - 0.62f, 0f, _zR - 0.46f);
		_grab = new Vector3(0f - _hw - 0.3f, 0f, _seat.z + 0.1f);
		_grabBack = new Vector3(0f - _hw - 0.62f, 0f, _seat.z - 0.22f);
		_sill = new Vector3(0f - _hw + 0.05f, 0f, _seat.z + 0.08f);
		_victimEnd = new Vector3(0f - _hw - 0.95f, 0f, _seat.z - 1.05f);
		Vector3 item = vehicle.transform.InverseTransformPoint(playerWorld);
		item.y = 0f;
		float num = model.HalfLength + 0.6f;
		float num2 = _hw + 0.6f;
		List<Vector3> list = new List<Vector3> { item };
		if (item.x > 0f - _hw - 0.15f)
		{
			float z = ((Mathf.Abs(item.z - num) + Mathf.Abs(_approach.z - num) < Mathf.Abs(item.z + num) + Mathf.Abs(_approach.z + num)) ? num : (0f - num));
			if (item.x > _hw * 0.4f && Mathf.Abs(item.z) < num)
			{
				list.Add(new Vector3(num2, 0f, z));
			}
			list.Add(new Vector3(0f - num2, 0f, z));
		}
		list.Add(_approach);
		_path = list.ToArray();
		_cum = new float[_path.Length];
		for (int i = 1; i < _path.Length; i++)
		{
			_cum[i] = _cum[i - 1] + Vector3.Distance(_path[i - 1], _path[i]);
		}
		float walkEnd = Mathf.Clamp(_cum[_cum.Length - 1] / 3.6f, 0.15f, 3.2f);
		WalkEnd = walkEnd;
		OpenEnd = WalkEnd + 0.5f;
		GrabEnd = OpenEnd + (carjack ? 0.32f : 0f);
		PullEnd = GrabEnd + (carjack ? 0.62f : 0f);
		ClimbEnd = PullEnd + 0.8f;
		End = ClimbEnd + 0.42f;
	}

	public void Announce()
	{
		try
		{
			CarEntry.Started?.Invoke(this);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	private static float S(float a, float b, float t)
	{
		return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));
	}

	private static float Lin(float a, float b, float t)
	{
		return Mathf.Clamp01(Mathf.InverseLerp(a, b, t));
	}

	private static Quaternion Yaw(float deg)
	{
		return Quaternion.Euler(0f, deg, 0f);
	}

	private static float YawOf(Vector3 d)
	{
		return Mathf.Atan2(d.x, d.z) * 57.29578f;
	}

	private Vector3 PathAt(float dist, out Vector3 dir)
	{
		dir = Vector3.forward;
		for (int i = 1; i < _path.Length; i++)
		{
			if (dist <= _cum[i] || i == _path.Length - 1)
			{
				float num = Mathf.Max(0.0001f, _cum[i] - _cum[i - 1]);
				Vector3 vector = _path[i] - _path[i - 1];
				if (vector.sqrMagnitude > 0.0001f)
				{
					dir = vector.normalized;
				}
				return Vector3.Lerp(_path[i - 1], _path[i], Mathf.Clamp01((dist - _cum[i - 1]) / num));
			}
		}
		return _path[_path.Length - 1];
	}

	private Vector3 L2W(Vector3 local)
	{
		return Vehicle.transform.TransformPoint(local);
	}

	private Quaternion R2W(float yawLocal)
	{
		return Vehicle.transform.rotation * Yaw(yawLocal);
	}

	private Vector3 Fixed(Vector3 local)
	{
		return _carPos + _carRot * local;
	}

	public float DoorOpen(float t)
	{
		float num = S(WalkEnd + 0.1f, OpenEnd + 0.05f, t);
		float num2 = Mathf.Sin(Mathf.Clamp01((t - (OpenEnd - 0.05f)) / 0.3f) * MathF.PI) * 0.05f;
		float num3 = Mathf.Pow(Lin(ClimbEnd + 0.06f, End - 0.02f, t), 1.8f);
		return Mathf.Max(0f, (num + num2) * (1f - num3));
	}

	public BodyPose PlayerPose(float t)
	{
		BodyPose result = default(BodyPose);
		float num = YawOf(new Vector3(1f, 0f, 0.35f));
		Vector3 local;
		float a;
		if (t < WalkEnd)
		{
			float dist = Mathf.Lerp(0f, _cum[_cum.Length - 1], S(0f, WalkEnd, t) * 0.15f + Lin(0f, WalkEnd, t) * 0.85f);
			local = PathAt(dist, out var dir);
			a = YawOf(dir);
			float num2 = S(WalkEnd - 0.2f, WalkEnd, t);
			a = Mathf.LerpAngle(a, num, num2);
			result.moveSpeed = 3.6f * (1f - num2 * 0.7f);
		}
		else if (t < OpenEnd)
		{
			float num3 = S(WalkEnd, OpenEnd, t);
			local = Vector3.Lerp(_approach, _open, num3);
			a = Mathf.LerpAngle(num, YawOf(new Vector3(1f, 0f, 0.7f)), num3);
			result.moveSpeed = 0.6f * Mathf.Sin(num3 * MathF.PI);
			result.lean = -6f * Mathf.Sin(num3 * MathF.PI);
			result.rightHand = Vehicle.DoorHandleAt(DoorOpen(t));
			result.rightW = S(WalkEnd - 0.05f, WalkEnd + 0.12f, t) * (1f - S(OpenEnd - 0.2f, OpenEnd - 0.05f, t));
		}
		else if (Carjack && t < GrabEnd)
		{
			float num4 = S(OpenEnd, GrabEnd, t);
			local = Vector3.Lerp(_open, _grab, num4);
			a = Mathf.LerpAngle(YawOf(new Vector3(1f, 0f, 0.7f)), 90f, num4);
			result.moveSpeed = 1.4f * Mathf.Sin(num4 * MathF.PI);
			result.lean = 22f * num4;
			Vector3 vector = VictimChest(t);
			result.rightHand = vector + Vehicle.transform.right * 0.02f + Vehicle.transform.forward * 0.12f;
			result.leftHand = vector + Vehicle.transform.forward * -0.1f;
			result.rightW = (result.leftW = S(OpenEnd + 0.05f, GrabEnd, t));
		}
		else if (Carjack && t < PullEnd)
		{
			float num5 = S(GrabEnd, PullEnd, t);
			local = Vector3.Lerp(_grab, _grabBack, num5);
			a = Mathf.LerpAngle(90f, 150f, num5);
			result.lean = Mathf.Lerp(22f, -16f, S(GrabEnd, GrabEnd + 0.25f, t));
			result.twist = -25f * Mathf.Sin(num5 * MathF.PI);
			Vector3 vector2 = VictimChest(t);
			result.rightHand = vector2 + Vehicle.transform.forward * 0.1f;
			result.leftHand = vector2 - Vehicle.transform.forward * 0.1f;
			result.rightW = (result.leftW = 1f - S(GrabEnd + (PullEnd - GrabEnd) * 0.45f, GrabEnd + (PullEnd - GrabEnd) * 0.7f, t));
		}
		else if (t < ClimbEnd)
		{
			float t2 = Lin(PullEnd, ClimbEnd, t);
			Vector3 a2 = (Carjack ? _grabBack : _open);
			float a3 = (Carjack ? 150f : YawOf(new Vector3(1f, 0f, 0.7f)));
			Vector3 b = new Vector3(_seat.x, 0f, _seat.z);
			float num6 = S(0f, 0.45f, t2);
			float num7 = S(0.3f, 1f, t2);
			local = Vector3.Lerp(Vector3.Lerp(a2, _sill + new Vector3(-0.32f, 0f, 0f), num6), b, num7);
			a = Mathf.LerpAngle(a3, 0f, S(0.1f, 0.65f, t2));
			result.sit = S(0.3f, 0.95f, t2);
			result.moveSpeed = 1.6f * (1f - num6) * num6 * 4f * (1f - num7);
			result.lean = 18f * Mathf.Sin(num7 * MathF.PI);
			result.leftHand = L2W(new Vector3(0f - _hw + 0.08f, Vehicle.Model.height - 0.08f, _seat.z + 0.32f));
			result.leftW = Mathf.Sin(S(0.15f, 0.85f, t2) * MathF.PI) * 0.9f;
		}
		else
		{
			local = new Vector3(_seat.x, 0f, _seat.z);
			a = 0f;
			result.sit = 1f;
			float num8 = S(ClimbEnd - 0.05f, ClimbEnd + 0.1f, t) * (1f - S(End - 0.1f, End, t));
			result.leftHand = Vehicle.transform.TransformPoint(Vehicle.DoorPointAt(Vehicle.Model.doorHinge + new Vector3(0.1f, 0.25f, (0f - Vehicle.Model.doorLength) * 0.72f), DoorOpen(t)));
			result.leftW = num8;
			result.twist = 12f * num8;
		}
		if (result.sit > 0f)
		{
			local = Vector3.Lerp(new Vector3(local.x, PlayerHip, local.z), _seat, result.sit) - Vector3.up * PlayerHip;
		}
		result.position = L2W(local);
		result.rotation = R2W(a);
		return result;
	}

	public VictimState VictimPose(float t, float hip)
	{
		VictimState result = default(VictimState);
		Vector3 vector = _seat - Vector3.up * hip;
		Vector3 vector2 = new Vector3(0f - _hw - 0.45f, 0.08f, _seat.z - 0.15f);
		Vector3 local;
		float deg;
		if (t < GrabEnd)
		{
			local = vector;
			deg = Mathf.LerpAngle(0f, -35f, S(OpenEnd - 0.2f, OpenEnd, t));
			result.sit = 1f;
			result.flinch = t >= OpenEnd - 0.25f;
		}
		else if (t < PullEnd)
		{
			float num = Lin(GrabEnd, PullEnd, t);
			if (num < 0.45f)
			{
				float num2 = S(0f, 0.45f, num);
				local = Vector3.Lerp(vector, vector2, num2) + Vector3.up * (0.18f * Mathf.Sin(num2 * MathF.PI));
				deg = Mathf.LerpAngle(-35f, 95f, num2);
			}
			else
			{
				float num3 = S(0.45f, 1f, num);
				local = Vector3.Lerp(vector2, _victimEnd, num3) + Vector3.up * (0.12f * Mathf.Sin(num3 * MathF.PI));
				deg = Mathf.LerpAngle(95f, 70f, num3);
			}
			result.sit = 1f - S(0f, 0.4f, num);
			result.down = S(0.5f, 1f, num);
			result.moveSpeed = ((num < 0.45f) ? 1.2f : 0.4f);
		}
		else if (t < VictimUpTime)
		{
			local = _victimEnd;
			deg = 70f;
			result.down = 1f;
		}
		else
		{
			local = _victimEnd;
			float num4 = S(VictimUpTime, VictimRunTime, t);
			deg = Mathf.LerpAngle(70f, -120f, num4);
			result.down = 1f - num4;
			result.moveSpeed = num4 * 2.5f;
		}
		result.position = Fixed(local);
		result.rotation = _carRot * Yaw(deg);
		return result;
	}

	public Vector3 VictimChest(float t)
	{
		VictimState victimState = VictimPose(t, 0.9f);
		float num = Mathf.Lerp(Mathf.Lerp(1.35f, 1.3499999f, victimState.sit), 0.35f, victimState.down);
		return victimState.position + Vector3.up * num;
	}

	public void Camera(out Vector3 position, out Vector3 lookAt)
	{
		Vector3 vector = L2W(new Vector3(0f - _hw + 0.15f, 0.95f, _seat.z + 0.25f));
		Vector3 vector2 = L2W(new Vector3(0f - _hw - 2.9f, 1.7f, _seat.z - 2.5f)) - vector;
		float magnitude = vector2.magnitude;
		float num = magnitude;
		int layerMask = -517;
		RaycastHit[] array = Physics.SphereCastAll(vector, 0.22f, vector2 / magnitude, magnitude, layerMask, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < array.Length; i++)
		{
			RaycastHit raycastHit = array[i];
			if (!(raycastHit.collider == null) && !(raycastHit.rigidbody == Vehicle.Body) && !(raycastHit.distance <= 0f) && (!(CityPlayerDriver.Local != null) || !raycastHit.collider.transform.IsChildOf(CityPlayerDriver.Local.transform)))
			{
				num = Mathf.Min(num, raycastHit.distance - 0.1f);
			}
		}
		position = vector + vector2 / magnitude * Mathf.Max(0.6f, num);
		lookAt = vector;
	}
}
