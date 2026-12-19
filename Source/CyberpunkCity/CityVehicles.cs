using System;
using UnityEngine;

namespace CyberpunkCity;

public static class CityVehicles
{
	public static event Action<CityVehicle> Changed;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		CityVehicles.Changed = null;
	}

	public static CityVehicle Find(int netIndex)
	{
		CityTrafficSystem instance = CityTrafficSystem.Instance;
		if (instance != null && netIndex >= 0 && netIndex < instance.cars.Count)
		{
			return instance.cars[netIndex].vehicle;
		}
		foreach (CityVehicle item in CityVehicle.All)
		{
			if (item != null && item.NetIndex == netIndex)
			{
				return item;
			}
		}
		return null;
	}

	public static void RequestDrive(CityVehicle v)
	{
		CityPlayerDriver local = CityPlayerDriver.Local;
		if (!(v == null) && !(local == null) && !local.InVehicle)
		{
			if (CityNet.DriveRequest != null && CityNet.DriveRequest(v))
			{
				v.RequestPending = true;
			}
			else
			{
				TakeLocal(v, drive: true);
			}
		}
	}

	public static void RequestWheel(CityVehicle v)
	{
		CityPlayerDriver local = CityPlayerDriver.Local;
		if (!(v == null) && !(local == null) && !(local.Vehicle != v) && local.IsPassenger && !v.Driven)
		{
			if (CityNet.DriveRequest != null && CityNet.DriveRequest(v))
			{
				v.RequestPending = true;
			}
			else
			{
				TakeLocal(v, drive: true);
			}
		}
	}

	public static void RequestRide(CityVehicle v)
	{
		CityPlayerDriver local = CityPlayerDriver.Local;
		if (!(v == null) && !(local == null) && !local.InVehicle && CityNet.RideRequest != null && CityNet.RideRequest(v))
		{
			v.RequestPending = true;
		}
	}

	public static void SetPassengers(CityVehicle v, byte[] ids)
	{
		if (v == null)
		{
			return;
		}
		v.SetPassengers(ids);
		CityPlayerDriver local = CityPlayerDriver.Local;
		if (local == null)
		{
			CityVehicles.Changed?.Invoke(v);
			return;
		}
		int num = -1;
		int num2 = 0;
		while (ids != null && num2 < ids.Length)
		{
			if (ids[num2] == CityNet.LocalId)
			{
				num = num2 + 1;
				break;
			}
			num2++;
		}
		if (num > 0)
		{
			v.RequestPending = false;
			if (!local.InVehicle)
			{
				local.EnterAsPassenger(v, num);
			}
			else if (local.Vehicle == v && local.Seat != num && local.IsPassenger)
			{
				local.MoveToSeat(num);
			}
		}
		else if (local.Vehicle == v && local.IsPassenger)
		{
			local.Exit(notify: false);
		}
		CityVehicles.Changed?.Invoke(v);
	}

	public static bool SeatOf(byte id, out CityVehicle vehicle, out int seat)
	{
		foreach (CityVehicle item in CityVehicle.All)
		{
			if (!(item == null) && (item.Driven || item.HasPassengers))
			{
				int num = item.SeatOf(id);
				if (num >= 0)
				{
					vehicle = item;
					seat = num;
					return true;
				}
			}
		}
		vehicle = null;
		seat = -1;
		return false;
	}

	public static void TakeLocal(CityVehicle v, bool drive)
	{
		if (v == null)
		{
			return;
		}
		v.RequestPending = false;
		Vector3 velocity = v.Velocity;
		if (v.State == CityVehicle.Mode.Traffic)
		{
			CityTrafficSystem.Instance?.Detach(v);
		}
		v.EnterLocal(drive ? Vector3.zero : velocity);
		v.Driven = drive;
		CityPlayerDriver local = CityPlayerDriver.Local;
		if (drive && local != null)
		{
			if (local.Vehicle == v && local.IsPassenger)
			{
				local.TakeWheel();
			}
			else
			{
				local.Enter(v);
			}
		}
		CityVehicles.Changed?.Invoke(v);
	}

	public static void SetRemote(CityVehicle v, byte owner, bool driven)
	{
		if (!(v == null))
		{
			v.RequestPending = false;
			if (v.DrivenLocally)
			{
				CityPlayerDriver.Local.Exit(notify: false);
			}
			if (v.State == CityVehicle.Mode.Traffic)
			{
				CityTrafficSystem.Instance?.Detach(v);
			}
			if (v.State != CityVehicle.Mode.Remote)
			{
				v.EnterRemote();
			}
			v.OwnerId = owner;
			v.Driven = driven;
			CityVehicles.Changed?.Invoke(v);
		}
	}

	public static void SetOwner(CityVehicle v, byte owner, bool driven, byte localId, Vector3 pos, Quaternion rot, Vector3 vel)
	{
		if (v == null)
		{
			return;
		}
		bool flag = v.State == CityVehicle.Mode.Traffic;
		if (owner == localId)
		{
			bool flag2 = driven && !v.DrivenLocally;
			if (v.State != CityVehicle.Mode.Local)
			{
				if (flag)
				{
					CityTrafficSystem.Instance?.Detach(v);
				}
				v.transform.SetPositionAndRotation(pos, rot);
				v.Body.position = pos;
				v.Body.rotation = rot;
				v.EnterLocal(flag2 ? Vector3.zero : vel);
			}
			v.OwnerId = owner;
			v.RequestPending = false;
			v.Driven = driven;
			CityPlayerDriver local = CityPlayerDriver.Local;
			if (flag2)
			{
				if (local != null && local.Vehicle == v && local.IsPassenger)
				{
					local.TakeWheel();
				}
				else if (local != null && !local.InVehicle)
				{
					local.Enter(v);
				}
				else
				{
					v.Driven = false;
					CityNet.DriveExited?.Invoke(v);
				}
			}
			else if (!driven && v.DrivenLocally)
			{
				local.Exit(notify: false);
			}
			CityVehicles.Changed?.Invoke(v);
		}
		else
		{
			bool num = v.State == CityVehicle.Mode.Remote && v.OwnerId == owner;
			SetRemote(v, owner, driven);
			if (!num)
			{
				v.PushRemoteState(pos, rot, vel, 0f, braking: false, lights: true, snap: true);
			}
		}
	}

	public static void KnockLoose(CityVehicle v, Vector3 push)
	{
		if (!(v == null) && v.State == CityVehicle.Mode.Traffic)
		{
			Vector3 velocity = v.Velocity;
			CityTrafficSystem.Instance?.Detach(v);
			v.EnterLocal(velocity + push);
			v.Driven = false;
			v.SetBraking(on: false);
			CityNet.KnockedLoose?.Invoke(v);
			CityVehicles.Changed?.Invoke(v);
		}
	}

	public static void ReturnToTraffic(CityVehicle v, int lane, float s)
	{
		if (!(v == null))
		{
			if (CityPlayerDriver.Local != null && CityPlayerDriver.Local.Vehicle == v)
			{
				CityPlayerDriver.Local.Exit(notify: false);
			}
			CityTrafficSystem.Instance?.Attach(v, lane, s);
			CityVehicles.Changed?.Invoke(v);
		}
	}

	public static void ResetAll()
	{
		CityTrafficSystem instance = CityTrafficSystem.Instance;
		if (CityPlayerDriver.Local != null && CityPlayerDriver.Local.InVehicle)
		{
			CityPlayerDriver.Local.Exit(notify: false);
		}
		if (instance == null)
		{
			return;
		}
		foreach (CityTrafficSystem.GroundCar car in instance.cars)
		{
			if (car.vehicle != null && car.vehicle.State != CityVehicle.Mode.Traffic)
			{
				instance.Attach(car.vehicle, car.homeLane, car.homeS);
			}
		}
	}

	public static void AdoptRemotes()
	{
		foreach (CityVehicle item in CityVehicle.All)
		{
			if (!(item == null) && (!item.scriptedPose || item.NetIndex >= 0))
			{
				item.SetPassengers(null);
				if (item.State == CityVehicle.Mode.Remote)
				{
					item.EnterLocal(Vector3.zero);
					item.OwnerId = byte.MaxValue;
					item.Driven = false;
				}
			}
		}
	}

	internal static void RaiseChanged(CityVehicle v)
	{
		CityVehicles.Changed?.Invoke(v);
	}
}
