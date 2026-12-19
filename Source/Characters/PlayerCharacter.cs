using System;
using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using GameHUD;
using Shop;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Characters;

[DisallowMultipleComponent]
public class PlayerCharacter : MonoBehaviour
{
	public delegate void StatsHook(ref CharacterStats stats, PlayerCharacter self);

	private readonly List<CharacterAbility> _extras = new List<CharacterAbility>();

	private readonly List<CharacterAbility> _actives = new List<CharacterAbility>();

	private readonly Dictionary<CharacterAbility, float> _readyAt = new Dictionary<CharacterAbility, float>();

	private int _selected;

	private CharacterAbility _running;

	private float _activeUntil;

	private float _denyCooldown;

	private float _baseRegen;

	private float _baseEye = 1.65f;

	private RegenMode _baseRegenMode;

	private bool _baseFall;

	private bool _hasBase;

	private readonly Dictionary<CharacterAbility, object> _data = new Dictionary<CharacterAbility, object>();

	public static string AbilityKeyName => Keybinds.Name(GameAction.Ability);

	public static string SwitchKeyName => Keybinds.Name(GameAction.SwitchAbility);

	public static PlayerCharacter Local { get; private set; }

	public CharacterDefinition Definition { get; private set; }

	public CharacterStats Stats { get; private set; }

	public CityPlayerController Controller { get; private set; }

	public PlayerHealth Health { get; private set; }

	public HeldItemController Held { get; private set; }

	public Camera Camera
	{
		get
		{
			if (!(Controller != null))
			{
				return null;
			}
			return Controller.playerCamera;
		}
	}

	public IReadOnlyList<CharacterAbility> ActiveAbilities => _actives;

	public CharacterAbility ActiveAbility
	{
		get
		{
			if (_actives.Count <= 0)
			{
				return null;
			}
			return _actives[Mathf.Clamp(_selected, 0, _actives.Count - 1)];
		}
	}

	public int SelectedIndex => Mathf.Clamp(_selected, 0, Mathf.Max(0, _actives.Count - 1));

	public CharacterAbility RunningAbility
	{
		get
		{
			if (!(_running != null) || !(Time.time < _activeUntil))
			{
				return null;
			}
			return _running;
		}
	}

	public bool ActiveRunning => RunningAbility != null;

	public float ActiveTimeLeft
	{
		get
		{
			if (!ActiveRunning)
			{
				return 0f;
			}
			return _activeUntil - Time.time;
		}
	}

	public bool AbilityReady
	{
		get
		{
			if (ActiveAbility != null && !ActiveRunning)
			{
				return Time.time >= ReadyAt(ActiveAbility);
			}
			return false;
		}
	}

	public bool InVehicle
	{
		get
		{
			if (Controller != null)
			{
				return Controller.InVehicle;
			}
			return false;
		}
	}

	public float CooldownLeft
	{
		get
		{
			if (!(ActiveAbility == null) && (!(_running == ActiveAbility) || !ActiveRunning))
			{
				return Mathf.Max(0f, ReadyAt(ActiveAbility) - Time.time);
			}
			return 0f;
		}
	}

	public static event Action<PlayerCharacter> Equipped;

	public static event StatsHook ExtraStats;

	public static event Action<PlayerCharacter, CharacterAbility> AnyAbilityUsed;

	public event Action AbilityUsed;

	public event Action AbilitySwitched;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Local = null;
		PlayerCharacter.Equipped = null;
		PlayerCharacter.ExtraStats = null;
		PlayerCharacter.AnyAbilityUsed = null;
	}

	private float ReadyAt(CharacterAbility a)
	{
		if (!(a != null) || !_readyAt.TryGetValue(a, out var value))
		{
			return 0f;
		}
		return value;
	}

	public float CooldownLeftFor(CharacterAbility a)
	{
		return Mathf.Max(0f, ReadyAt(a) - Time.time);
	}

	public float CooldownOf(CharacterAbility a)
	{
		if (!(a != null))
		{
			return 0f;
		}
		return a.cooldown * Mathf.Max(0.1f, (Stats.abilityCooldown > 0f) ? Stats.abilityCooldown : 1f);
	}

	public static PlayerCharacter Equip(GameObject player, CharacterDefinition character)
	{
		if (player == null)
		{
			return null;
		}
		PlayerCharacter playerCharacter = player.GetComponent<PlayerCharacter>();
		if (playerCharacter == null)
		{
			playerCharacter = player.AddComponent<PlayerCharacter>();
		}
		playerCharacter.SetCharacter(character);
		return playerCharacter;
	}

	private void Awake()
	{
		Controller = GetComponent<CityPlayerController>();
		Health = GetComponent<PlayerHealth>();
		Held = GetComponent<HeldItemController>();
		if (Held != null)
		{
			Held.DamageDealt += OnWeaponHit;
		}
		if (Controller != null && Controller.playerCamera != null)
		{
			_baseEye = Controller.playerCamera.transform.localPosition.y;
		}
		if (Health != null)
		{
			_baseRegen = Health.regenPerSecond;
			_baseRegenMode = Health.regenMode;
			_baseFall = Health.fallDamage;
			_hasBase = true;
		}
		Stats = CharacterStats.Normal;
		Local = this;
	}

	private void OnDestroy()
	{
		if (Held != null)
		{
			Held.DamageDealt -= OnWeaponHit;
		}
		foreach (CharacterAbility a in AllAbilities())
		{
			Safe(delegate
			{
				a.OnUnequip(this);
			});
		}
		if (Local == this)
		{
			Local = null;
			BountyHunters.LocalNoticeability = 1f;
			BountyHunters.LocalHidden = false;
			BountyManager.PayoutMultiplier = 1f;
			ShopService.PriceMultiplier = 1f;
		}
	}

	public void SetCharacter(CharacterDefinition character)
	{
		foreach (CharacterAbility a in AllAbilities())
		{
			Safe(delegate
			{
				a.OnUnequip(this);
			});
		}
		Definition = character;
		_data.Clear();
		_running = null;
		_activeUntil = 0f;
		_readyAt.Clear();
		RebuildActives();
		if (character == null)
		{
			return;
		}
		if (Controller != null && Controller.playerCamera != null)
		{
			float num = ((character.eyeHeight > 0f) ? character.eyeHeight : _baseEye);
			Transform transform = Controller.playerCamera.transform;
			transform.localPosition = new Vector3(transform.localPosition.x, num, transform.localPosition.z);
			Controller.eyeHeight = num;
		}
		if (Held != null)
		{
			Held.SetArmsModel(character.model, character.height, character.modelYaw);
		}
		foreach (CharacterAbility a2 in AllAbilities())
		{
			Safe(delegate
			{
				a2.OnEquip(this);
			});
		}
		Recompute();
		Apply();
		if (GetComponent<CharacterHUD>() == null)
		{
			base.gameObject.AddComponent<CharacterHUD>();
		}
		if (GetComponent<VehicleBody>() == null)
		{
			base.gameObject.AddComponent<VehicleBody>();
		}
		try
		{
			PlayerCharacter.Equipped?.Invoke(this);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	public void SetExtraAbilities(IEnumerable<CharacterAbility> abilities)
	{
		CharacterAbility activeAbility = ActiveAbility;
		List<CharacterAbility> list = new List<CharacterAbility>();
		if (abilities != null)
		{
			foreach (CharacterAbility ability in abilities)
			{
				if (ability != null && ability.IsActive && !list.Contains(ability) && (Definition == null || ability != Definition.activeAbility))
				{
					list.Add(ability);
				}
			}
		}
		foreach (CharacterAbility extra in _extras)
		{
			if (!list.Contains(extra))
			{
				CharacterAbility gone = extra;
				if (_running == gone)
				{
					EndActive();
				}
				Safe(delegate
				{
					gone.OnUnequip(this);
				});
			}
		}
		foreach (CharacterAbility item in list)
		{
			if (!_extras.Contains(item))
			{
				CharacterAbility added = item;
				Safe(delegate
				{
					added.OnEquip(this);
				});
			}
		}
		_extras.Clear();
		_extras.AddRange(list);
		RebuildActives();
		int num = ((activeAbility != null) ? _actives.IndexOf(activeAbility) : (-1));
		_selected = ((num >= 0) ? num : 0);
		this.AbilitySwitched?.Invoke();
	}

	private void RebuildActives()
	{
		_actives.Clear();
		if (Definition != null && Definition.activeAbility != null)
		{
			_actives.Add(Definition.activeAbility);
		}
		foreach (CharacterAbility extra in _extras)
		{
			if (!_actives.Contains(extra))
			{
				_actives.Add(extra);
			}
		}
		_selected = Mathf.Clamp(_selected, 0, Mathf.Max(0, _actives.Count - 1));
	}

	public bool SelectAbility(CharacterAbility a)
	{
		int num = ((a != null) ? _actives.IndexOf(a) : (-1));
		if (num < 0)
		{
			return false;
		}
		if (num != _selected)
		{
			_selected = num;
			this.AbilitySwitched?.Invoke();
		}
		return true;
	}

	public void CycleAbility(int dir = 1)
	{
		if (_actives.Count < 2)
		{
			if (Time.time >= _denyCooldown)
			{
				HUDMessages.Show((_actives.Count == 0) ? "No active abilities" : ("Unlock more abilities in the skill tree (" + Keybinds.Name(GameAction.SkillsMenu) + ")"), HUDTheme.TextDim);
				HUDAudio.Play(HUDAudio.Deny, 0.5f);
				_denyCooldown = Time.time + 0.8f;
			}
		}
		else
		{
			_selected = (SelectedIndex + dir + _actives.Count) % _actives.Count;
			HUDAudio.Play(HUDAudio.UIClick, 0.7f, 1.2f);
			this.AbilitySwitched?.Invoke();
		}
	}

	public IEnumerable<CharacterAbility> AllAbilities()
	{
		if (Definition != null)
		{
			foreach (CharacterAbility allAbility in Definition.AllAbilities)
			{
				yield return allAbility;
			}
		}
		foreach (CharacterAbility extra in _extras)
		{
			yield return extra;
		}
	}

	public T Data<T>(CharacterAbility ability) where T : class, new()
	{
		T val;
		if (_data.TryGetValue(ability, out var value))
		{
			val = value as T;
			if (val != null)
			{
				goto IL_003c;
			}
		}
		val = new T();
		_data[ability] = val;
		goto IL_003c;
		IL_003c:
		return val;
	}

	public bool TryActivate()
	{
		CharacterAbility a = ActiveAbility;
		if (a == null || Definition == null)
		{
			return false;
		}
		if (Health != null && !Health.IsAlive)
		{
			return false;
		}
		string reason = null;
		bool flag;
		if (InVehicle)
		{
			flag = false;
			reason = "Abilities can't be used in a vehicle";
		}
		else if (ActiveRunning)
		{
			flag = false;
			reason = RunningAbility.abilityName + " is already active";
		}
		else if (Time.time < ReadyAt(a))
		{
			flag = false;
			reason = a.abilityName + " recharging (" + Mathf.CeilToInt(CooldownLeft) + " s)";
		}
		else
		{
			try
			{
				flag = a.CanActivate(this, out reason);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
				flag = false;
			}
		}
		if (!flag)
		{
			if (Time.time >= _denyCooldown && !string.IsNullOrEmpty(reason))
			{
				HUDMessages.Show(reason, HUDTheme.TextDim);
				HUDAudio.Play(HUDAudio.Deny, 0.6f);
				_denyCooldown = Time.time + 0.8f;
			}
			return false;
		}
		if (a.duration > 0f)
		{
			_running = a;
			_activeUntil = Time.time + a.duration;
		}
		else
		{
			_readyAt[a] = Time.time + CooldownOf(a);
		}
		Safe(delegate
		{
			a.Activate(this);
		});
		Recompute();
		Apply();
		HUDMessages.Show(a.abilityName.ToUpperInvariant(), a.color);
		try
		{
			this.AbilityUsed?.Invoke();
			PlayerCharacter.AnyAbilityUsed?.Invoke(this, a);
		}
		catch (Exception exception2)
		{
			Debug.LogException(exception2);
		}
		return true;
	}

	public void EndActive()
	{
		if (!(_running == null))
		{
			_activeUntil = Time.time;
			FinishActive();
		}
	}

	private void FinishActive()
	{
		CharacterAbility a = _running;
		if (!(a == null))
		{
			_running = null;
			_readyAt[a] = Time.time + CooldownOf(a);
			Safe(delegate
			{
				a.OnEnd(this);
			});
			Recompute();
			Apply();
		}
	}

	public bool IsRunning(CharacterAbility ability)
	{
		if (ability != null)
		{
			if (ability.IsActive)
			{
				if (ability == _running)
				{
					return Time.time < _activeUntil;
				}
				return false;
			}
			return true;
		}
		return false;
	}

	private void OnWeaponHit(IDamageable target, float amount, bool killed, bool melee)
	{
		ReportDamage(amount, killed, melee);
	}

	public void ReportDamage(float amount, bool killed, bool melee)
	{
		if (Definition == null || amount <= 0f)
		{
			return;
		}
		foreach (CharacterAbility a in AllAbilities())
		{
			Safe(delegate
			{
				a.OnDamageDealt(this, amount, killed, melee);
			});
		}
	}

	private void Update()
	{
		if (Definition == null)
		{
			return;
		}
		Keyboard current = Keyboard.current;
		bool flag = !CityPlayerController.UIWantsKeyboard && !CityPlayerController.UIWantsCursor && Cursor.lockState == CursorLockMode.Locked;
		if (current != null && flag && Keybinds.Down(GameAction.SwitchAbility))
		{
			CycleAbility();
		}
		if (current != null && flag && Keybinds.Down(GameAction.Ability))
		{
			TryActivate();
		}
		if (_running != null && Time.time >= _activeUntil)
		{
			FinishActive();
		}
		float dt = Time.deltaTime;
		foreach (CharacterAbility a in AllAbilities())
		{
			Safe(delegate
			{
				a.Tick(this, dt);
			});
		}
		Recompute();
		Apply();
	}

	private void Recompute()
	{
		CharacterStats stats = Definition.BaseStats;
		foreach (CharacterAbility item in AllAbilities())
		{
			try
			{
				item.ModifyStats(ref stats, this, IsRunning(item));
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}
		if (PlayerCharacter.ExtraStats != null)
		{
			try
			{
				PlayerCharacter.ExtraStats(ref stats, this);
			}
			catch (Exception exception2)
			{
				Debug.LogException(exception2);
			}
		}
		Stats = stats;
	}

	private void Apply()
	{
		CharacterStats stats = Stats;
		if (Controller != null)
		{
			Controller.speedMultiplier = stats.moveSpeed;
			Controller.jumpMultiplier = stats.jumpHeight;
			Controller.knockbackMultiplier = stats.knockback;
		}
		if (Health != null)
		{
			Health.SetMaxHealth(stats.maxHealth);
			Health.damageTakenMultiplier = stats.damageTaken;
			Health.bonusRegenPerSecond = Mathf.Max(0f, stats.regenTrickle);
			if (_hasBase)
			{
				Health.regenPerSecond = _baseRegen * stats.healthRegen;
				Health.regenMode = (stats.regenToFull ? RegenMode.Full : _baseRegenMode);
				Health.fallDamage = _baseFall && stats.fallDamage;
			}
		}
		if (Held != null)
		{
			Held.damageMultiplier = stats.damage;
			Held.meleeDamageMultiplier = stats.meleeDamage;
			Held.reloadSpeedMultiplier = stats.reloadSpeed;
		}
		if (Local == this)
		{
			BountyHunters.LocalNoticeability = stats.noticeDistance;
			BountyHunters.LocalHidden = stats.hidden && (Health == null || Health.IsAlive);
			BountyManager.PayoutMultiplier = stats.payout;
			ShopService.PriceMultiplier = ((stats.prices > 0f) ? stats.prices : 1f);
		}
	}

	private static void Safe(Action a)
	{
		try
		{
			a();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}
}
