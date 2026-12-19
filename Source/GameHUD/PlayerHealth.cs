using System;
using CyberpunkCity;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameHUD;

[DisallowMultipleComponent]
public class PlayerHealth : MonoBehaviour, IDamageable
{
	public float maxHealth = 100f;

	[Range(1f, 8f)]
	[Tooltip("How many segments the bar is split into (4 = quarters).")]
	public int segments = 4;

	[Header("Regeneration")]
	public RegenMode regenMode = RegenMode.WithinSegment;

	[Tooltip("Seconds without damage before regeneration starts.")]
	public float regenDelay = 4f;

	public float regenPerSecond = 6f;

	[Tooltip("Health regained every second all the time, even straight after a hit, up to full (trinkets set this).")]
	public float bonusRegenPerSecond;

	[Header("Fall damage")]
	public bool fallDamage = true;

	[Tooltip("Landing faster than this (m/s) hurts. ~14 m/s is a 4-5 m drop.")]
	public float safeFallSpeed = 14f;

	public float damagePerExtraSpeed = 6f;

	[Header("Death")]
	public float respawnDelay = 4f;

	[Tooltip("Respawn where the player first appeared (otherwise where they died).")]
	public bool respawnAtStart = true;

	[Header("Modifiers (set by the player's character and its abilities)")]
	[Tooltip("Multiplies all damage taken (0.8 = 20% less).")]
	public float damageTakenMultiplier = 1f;

	[Header("Debug")]
	[Tooltip("K = take 15 damage, H = heal 25. Handy for testing the bar.")]
	public bool debugKeys = true;

	public static Func<PlayerHealth, bool> DeathHandler;

	public static Func<PlayerHealth, float, float> DamageFilter;

	private CharacterController _cc;

	private CityPlayerController _pc;

	private Vector3 _spawnPos;

	private Quaternion _spawnRot;

	private float _lastDamage = -999f;

	private float _respawnAt;

	private float _minFallVelocity;

	private bool _wasAirborne;

	public float Current { get; private set; }

	public float Max => maxHealth;

	public float Fraction
	{
		get
		{
			if (!(maxHealth > 0f))
			{
				return 0f;
			}
			return Current / maxHealth;
		}
	}

	public float SegmentSize => maxHealth / (float)Mathf.Max(1, segments);

	public bool IsAlive => Current > 0f;

	public bool IsRegenerating { get; private set; }

	public float RespawnIn
	{
		get
		{
			if (!IsAlive && !Downed)
			{
				return Mathf.Max(0f, _respawnAt - Time.time);
			}
			return 0f;
		}
	}

	public bool Downed { get; private set; }

	public int FilledSegments => SegmentsHolding(Current);

	public event Action<float> Damaged;

	public event Action<float, Vector3, Vector3> Hurt;

	public event Action<float> Healed;

	public event Action<int> SegmentLost;

	public event Action Died;

	public event Action Respawned;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		DeathHandler = null;
	}

	private void Awake()
	{
		Current = maxHealth;
		_cc = GetComponent<CharacterController>();
		_pc = GetComponent<CityPlayerController>();
	}

	private void Start()
	{
		SetRespawnPoint(base.transform.position, base.transform.rotation);
	}

	private void OnEnable()
	{
		_wasAirborne = false;
		_minFallVelocity = 0f;
	}

	public void SetRespawnPoint(Vector3 position, Quaternion rotation)
	{
		_spawnPos = position;
		_spawnRot = rotation;
	}

	private int SegmentsHolding(float hp)
	{
		return Mathf.Clamp(Mathf.CeilToInt(hp / SegmentSize - 0.0001f), 0, segments);
	}

	public void TakeDamage(float amount)
	{
		TakeDamage(amount, base.transform.position, Vector3.zero);
	}

	public void TakeDamage(float amount, Vector3 point, Vector3 direction)
	{
		if (!IsAlive || amount <= 0f)
		{
			return;
		}
		amount *= Mathf.Max(0f, damageTakenMultiplier);
		if (DamageFilter != null)
		{
			try
			{
				amount = DamageFilter(this, amount);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}
		if (!(amount <= 0f))
		{
			try
			{
				this.Hurt?.Invoke(amount, point, direction);
			}
			catch (Exception exception2)
			{
				Debug.LogException(exception2);
			}
			ApplyDamage(amount);
		}
	}

	private void ApplyDamage(float amount)
	{
		int num = SegmentsHolding(Current);
		Current = Mathf.Max(0f, Current - amount);
		_lastDamage = Time.time;
		IsRegenerating = false;
		int num2 = SegmentsHolding(Current);
		this.Damaged?.Invoke(amount);
		for (int num3 = num - 1; num3 >= num2; num3--)
		{
			this.SegmentLost?.Invoke(num3);
		}
		if (Current <= 0f)
		{
			Die();
		}
	}

	public float Heal(float amount)
	{
		if (!IsAlive || amount <= 0f)
		{
			return 0f;
		}
		float current = Current;
		Current = Mathf.Min(maxHealth, Current + amount);
		float num = Current - current;
		if (num > 0f)
		{
			this.Healed?.Invoke(num);
		}
		return num;
	}

	public void Kill()
	{
		if (IsAlive)
		{
			ApplyDamage(Current + 1f);
		}
	}

	public void SetMaxHealth(float value)
	{
		value = Mathf.Max(1f, value);
		if (!Mathf.Approximately(value, maxHealth))
		{
			float fraction = Fraction;
			maxHealth = value;
			if (IsAlive)
			{
				Current = Mathf.Clamp(maxHealth * fraction, 1f, maxHealth);
			}
		}
	}

	public void RestoreHealth(float value)
	{
		if (IsAlive)
		{
			Current = Mathf.Clamp(value, 1f, maxHealth);
			_lastDamage = Time.time;
			IsRegenerating = false;
		}
	}

	private void Die()
	{
		if (_pc != null)
		{
			_pc.enabled = false;
		}
		bool flag = false;
		try
		{
			flag = DeathHandler != null && DeathHandler(this);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		Downed = flag;
		_respawnAt = (flag ? float.PositiveInfinity : (Time.time + respawnDelay));
		this.Died?.Invoke();
	}

	public void Revive(float health)
	{
		if (!IsAlive)
		{
			Downed = false;
			if (_pc != null)
			{
				_pc.enabled = true;
			}
			Current = Mathf.Clamp(health, 1f, maxHealth);
			_lastDamage = Time.time;
			IsRegenerating = false;
			_wasAirborne = false;
			_minFallVelocity = 0f;
			this.Respawned?.Invoke();
		}
	}

	public void ReviveAt(Vector3 position, Quaternion rotation, float health)
	{
		if (IsAlive)
		{
			return;
		}
		if (_pc != null)
		{
			_pc.enabled = true;
			_pc.Teleport(position, rotation);
		}
		else
		{
			if (_cc != null)
			{
				_cc.enabled = false;
			}
			base.transform.SetPositionAndRotation(position, rotation);
			if (_cc != null)
			{
				_cc.enabled = true;
			}
		}
		Revive(health);
	}

	public void Respawn()
	{
		if (_pc != null)
		{
			_pc.enabled = true;
			if (respawnAtStart)
			{
				_pc.Teleport(_spawnPos, _spawnRot);
			}
		}
		else if (respawnAtStart)
		{
			if (_cc != null)
			{
				_cc.enabled = false;
			}
			base.transform.SetPositionAndRotation(_spawnPos, _spawnRot);
			if (_cc != null)
			{
				_cc.enabled = true;
			}
		}
		Downed = false;
		Current = maxHealth;
		_lastDamage = -999f;
		_wasAirborne = false;
		_minFallVelocity = 0f;
		this.Respawned?.Invoke();
	}

	private void Update()
	{
		if (!IsAlive)
		{
			if (Time.time >= _respawnAt)
			{
				Respawn();
			}
			return;
		}
		float num = ((regenMode == RegenMode.Full) ? maxHealth : ((float)SegmentsHolding(Current) * SegmentSize));
		IsRegenerating = regenMode != RegenMode.Off && Current < num && Time.time - _lastDamage >= regenDelay;
		if (IsRegenerating)
		{
			Current += regenPerSecond * Time.deltaTime;
			if (Current >= num - 0.001f)
			{
				Current = num;
				IsRegenerating = false;
			}
		}
		if (bonusRegenPerSecond > 0f && !Downed && Current < maxHealth)
		{
			Current = Mathf.Min(maxHealth, Current + bonusRegenPerSecond * Time.deltaTime);
		}
		TrackFall();
		Keyboard current = Keyboard.current;
		if (debugKeys && current != null && !CityPlayerController.UIWantsCursor)
		{
			BindContext context = ((!(CityPlayerController.Active != null) || !CityPlayerController.Active.InVehicle) ? BindContext.OnFoot : (BindContext.Driving | BindContext.Riding));
			if (current.kKey.wasPressedThisFrame && !Keybinds.IsBound(25, context))
			{
				TakeDamage(15f);
			}
			if (current.hKey.wasPressedThisFrame && !Keybinds.IsBound(22, context))
			{
				Heal(25f);
			}
		}
	}

	private void TrackFall()
	{
		if (!fallDamage || _cc == null || !_cc.enabled)
		{
			return;
		}
		bool isGrounded = _cc.isGrounded;
		if (!isGrounded)
		{
			_minFallVelocity = Mathf.Min(_minFallVelocity, _cc.velocity.y);
		}
		else if (_wasAirborne)
		{
			float num = 0f - _minFallVelocity;
			if (num > safeFallSpeed)
			{
				TakeDamage((num - safeFallSpeed) * damagePerExtraSpeed, base.transform.position, Vector3.down);
			}
			_minFallVelocity = 0f;
		}
		_wasAirborne = !isGrounded;
	}
}
