using System;
using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity;

[DisallowMultipleComponent]
public class CarDamage : MonoBehaviour
{
	public enum Condition
	{
		Fine,
		Damaged,
		Critical,
		Broken
	}

	public const float Max = 100f;

	public const float DamagedBelow = 60f;

	public const float CriticalBelow = 25f;

	public static float CriticalDrain = 0.25f;

	public static bool Invulnerable;

	public static Action<CityVehicle, float> NetChanged;

	public static Func<CityVehicle, string> BrokenPrompt;

	public static Action<CityVehicle> BrokenInteract;

	public static Func<CityVehicle, string> BrokenStatus;

	private static readonly List<CarDamage> _all = new List<CarDamage>();

	private float _health = 100f;

	private float _lastSent = 100f;

	private float _sputter;

	private float _nextSputter = 2f;

	private float _brokenT;

	private ParticleSystem _smoke;

	private Condition _shown;

	public static IReadOnlyList<CarDamage> All => _all;

	public CityVehicle Vehicle { get; private set; }

	public float Health => _health;

	public float Health01 => _health / 100f;

	public Condition State => Classify(_health);

	public bool IsBrokenDown => _health <= 0f;

	public bool Sputtering => _sputter > 0f;

	public float LastHit { get; private set; } = -100f;

	public float SecondsToBreakdown
	{
		get
		{
			if (State != Condition.Critical || !(CriticalDrain > 0f))
			{
				return float.PositiveInfinity;
			}
			return _health / CriticalDrain;
		}
	}

	public float PowerFactor
	{
		get
		{
			switch (State)
			{
			case Condition.Broken:
				return 0f;
			case Condition.Critical:
				if (!(_sputter > 0f))
				{
					return 0.55f;
				}
				return 0.15f;
			case Condition.Damaged:
				return 0.88f;
			default:
				return 1f;
			}
		}
	}

	public float TopSpeedFactor => State switch
	{
		Condition.Broken => 0f, 
		Condition.Critical => 0.6f, 
		Condition.Damaged => 0.92f, 
		_ => 1f, 
	};

	public static event Action<CityVehicle, Condition, Condition> ConditionChanged;

	public static event Action<CityVehicle, float, Vector3> Damaged;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_all.Clear();
		CarDamage.ConditionChanged = null;
		CarDamage.Damaged = null;
		NetChanged = null;
		BrokenPrompt = null;
		BrokenInteract = null;
		BrokenStatus = null;
		Invulnerable = false;
		CriticalDrain = 0.25f;
	}

	public static CarDamage Of(CityVehicle v)
	{
		if (v == null)
		{
			return null;
		}
		if (!v.TryGetComponent<CarDamage>(out var component))
		{
			component = v.gameObject.AddComponent<CarDamage>();
			component.Vehicle = v;
		}
		return component;
	}

	public static CarDamage Peek(CityVehicle v)
	{
		if (!(v != null) || !v.TryGetComponent<CarDamage>(out var component))
		{
			return null;
		}
		return component;
	}

	public static float HealthOf(CityVehicle v)
	{
		CarDamage carDamage = Peek(v);
		if (!(carDamage != null))
		{
			return 100f;
		}
		return carDamage._health;
	}

	public static Condition StateOf(CityVehicle v)
	{
		return Classify(HealthOf(v));
	}

	public static bool IsBroken(CityVehicle v)
	{
		return HealthOf(v) <= 0f;
	}

	public static Condition Classify(float health)
	{
		if (!(health <= 0f))
		{
			if (!(health < 25f))
			{
				if (!(health < 60f))
				{
					return Condition.Fine;
				}
				return Condition.Damaged;
			}
			return Condition.Critical;
		}
		return Condition.Broken;
	}

	public static float CrashDamage(float deltaV, bool bike)
	{
		if (deltaV <= 3f)
		{
			return 0f;
		}
		return Mathf.Pow(deltaV - 3f, 1.5f) * 0.55f * (bike ? 1.25f : 1f);
	}

	private void Awake()
	{
		if (Vehicle == null)
		{
			Vehicle = GetComponent<CityVehicle>();
		}
	}

	private void OnEnable()
	{
		if (!_all.Contains(this))
		{
			_all.Add(this);
		}
	}

	private void OnDisable()
	{
		_all.Remove(this);
	}

	public void Hit(float amount, Vector3 point)
	{
		if (!(amount <= 0.05f) && !(Vehicle == null) && !Invulnerable && Vehicle.State == CityVehicle.Mode.Local && !Vehicle.scriptedPose)
		{
			LastHit = Time.time;
			try
			{
				CarDamage.Damaged?.Invoke(Vehicle, amount, point);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
			Change(_health - amount, share: true);
		}
	}

	public void Set(float health)
	{
		Change(health, Vehicle != null && Vehicle.State == CityVehicle.Mode.Local);
	}

	public void Repair()
	{
		Set(100f);
	}

	public void ResetQuiet()
	{
		_lastSent = 100f;
		Change(100f, share: false);
	}

	public void ShowRemote(float health)
	{
		_lastSent = health;
		Change(health, share: false);
	}

	private void Change(float health, bool share)
	{
		health = Mathf.Clamp(health, 0f, 100f);
		if (Mathf.Approximately(health, _health))
		{
			return;
		}
		Condition state = State;
		_health = health;
		Condition state2 = State;
		if (share && Vehicle != null && (Mathf.Abs(_health - _lastSent) >= 4f || state != state2 || _health >= 100f || _health <= 0f))
		{
			_lastSent = _health;
			try
			{
				NetChanged?.Invoke(Vehicle, _health);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}
		if (state == state2)
		{
			return;
		}
		if (state2 == Condition.Broken)
		{
			_brokenT = 0f;
		}
		if (state2 != Condition.Critical)
		{
			_sputter = 0f;
		}
		ApplyLooks();
		try
		{
			CarDamage.ConditionChanged?.Invoke(Vehicle, state, state2);
		}
		catch (Exception exception2)
		{
			Debug.LogException(exception2);
		}
	}

	private void Update()
	{
		if (Vehicle == null)
		{
			return;
		}
		float deltaTime = Time.deltaTime;
		if (deltaTime <= 0f)
		{
			return;
		}
		Condition state = State;
		if (state == Condition.Critical)
		{
			CityCarPhysics physics = Vehicle.Physics;
			if (Vehicle.State == CityVehicle.Mode.Local && Vehicle.Driven && !Vehicle.scriptedPose && physics != null && physics.enabled && Mathf.Abs(physics.ForwardSpeed) > 1f && !Invulnerable)
			{
				Change(_health - CriticalDrain * deltaTime, share: true);
			}
			if (_sputter > 0f)
			{
				_sputter -= deltaTime;
			}
			else if ((_nextSputter -= deltaTime) <= 0f)
			{
				_sputter = UnityEngine.Random.Range(0.25f, 0.6f);
				_nextSputter = UnityEngine.Random.Range(1.6f, 4.5f);
			}
		}
		if (state == Condition.Broken)
		{
			_brokenT += deltaTime;
		}
		if (state != _shown)
		{
			ApplyLooks();
		}
		UpdateSmoke(state);
	}

	private void ApplyLooks()
	{
		_shown = State;
		if (_shown == Condition.Fine)
		{
			if (_smoke != null)
			{
				ParticleSystem.EmissionModule emission = _smoke.emission;
				emission.rateOverTime = 0f;
			}
		}
		else if (_smoke == null && Vehicle != null && Vehicle.Model != null)
		{
			CityCarFactory.Model model = Vehicle.Model;
			Vector3 localPos = (model.twoWheeler ? new Vector3(0f, model.wheelRadius * 1.5f, 0.1f) : new Vector3(0f, model.belt + 0.05f, model.HalfLength - 0.7f));
			_smoke = CityCrashFX.MakeSmoke(Vehicle.transform, localPos);
		}
	}

	private void UpdateSmoke(Condition st)
	{
		if (!(_smoke == null))
		{
			ParticleSystem.EmissionModule emission = _smoke.emission;
			ParticleSystem.MainModule main = _smoke.main;
			switch (st)
			{
			case Condition.Fine:
				emission.rateOverTime = 0f;
				break;
			case Condition.Damaged:
				emission.rateOverTime = 5f;
				main.startColor = new Color(0.72f, 0.72f, 0.74f, 0.35f);
				main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
				break;
			case Condition.Critical:
				emission.rateOverTime = ((_sputter > 0f) ? 40f : 20f);
				main.startColor = new Color(0.16f, 0.16f, 0.17f, 0.7f);
				main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
				break;
			case Condition.Broken:
			{
				float t = Mathf.Clamp01(_brokenT / 25f);
				emission.rateOverTime = Mathf.Lerp(34f, 4f, t);
				main.startColor = new Color(0.07f, 0.07f, 0.075f, Mathf.Lerp(0.85f, 0.45f, t));
				main.startSize = new ParticleSystem.MinMaxCurve(Mathf.Lerp(0.6f, 0.35f, t), Mathf.Lerp(1.3f, 0.7f, t));
				break;
			}
			}
		}
	}

	public static long RepairCost(float health, long carValue)
	{
		float num = Mathf.Clamp01(1f - health / 100f);
		if (num < 0.005f)
		{
			return 0L;
		}
		long val = (long)Mathf.Round(num * Mathf.Max(1000f, carValue) * 0.06f / 10f) * 10;
		return Math.Max(150L, val);
	}
}
