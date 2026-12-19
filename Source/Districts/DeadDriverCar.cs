using CyberpunkCity;
using UnityEngine;

namespace Districts;

[DisallowMultipleComponent]
public sealed class DeadDriverCar : MonoBehaviour
{
	private CityVehicle _v;

	private float _drift;

	private float _steer;

	internal void Begin(CityVehicle v, float side)
	{
		_v = v;
		_drift = side * Random.Range(0.06f, 0.16f);
		_steer = 0f;
	}

	private void FixedUpdate()
	{
		CityCarPhysics cityCarPhysics = ((_v != null) ? _v.Physics : null);
		if (_v == null || cityCarPhysics == null || _v.Driven || _v.State != CityVehicle.Mode.Local || !cityCarPhysics.enabled)
		{
			if (cityCarPhysics != null && _v != null && !_v.Driven)
			{
				cityCarPhysics.ResetInputs();
			}
			Object.Destroy(this);
		}
		else
		{
			float num = Mathf.Abs(cityCarPhysics.ForwardSpeed);
			_steer = Mathf.MoveTowards(_steer, _drift, Time.fixedDeltaTime * 0.12f);
			cityCarPhysics.throttle = 0f;
			cityCarPhysics.steer = _steer;
			cityCarPhysics.brake = ((num > 2f) ? 0.05f : 0f);
			cityCarPhysics.handbrake = num < 0.8f;
		}
	}
}
