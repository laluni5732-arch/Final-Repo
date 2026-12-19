using System.Collections.Generic;
using Bounties;
using Characters;
using CyberpunkCity;
using GameHUD;
using Shop;
using UnityEngine;
using Vehicles;

namespace Progression;

[DisallowMultipleComponent]
public class ProgressionRuntime : MonoBehaviour
{
	public float discoverRadius = 20f;

	private CityPlayerController _pc;

	private CityPlayerDriver _driver;

	private HeldItemController _held;

	private PlayerCharacter _character;

	private Vector3 _lastPos;

	private bool _hasLast;

	private float _driveBank;

	private float _footBank;

	private float _damageBank;

	private float _discoverTimer;

	private float _shopXpAt = -10f;

	private string _abilityKey;

	private readonly HashSet<CityVehicle> _driven = new HashSet<CityVehicle>();

	private readonly Dictionary<BountyTarget, float> _hitTargets = new Dictionary<BountyTarget, float>();

	private void Awake()
	{
		_pc = GetComponent<CityPlayerController>();
		_driver = GetComponent<CityPlayerDriver>();
		_held = GetComponent<HeldItemController>();
		if (GetComponent<ProgressionHUD>() == null)
		{
			base.gameObject.AddComponent<ProgressionHUD>();
		}
	}

	private void OnEnable()
	{
		PlayerProgress.Changed += OnProgressChanged;
		BountyManager.Paid += OnBountyPaid;
		BountyTarget.Killed += OnTargetKilled;
		BountyTarget.CopyKilled += OnTargetKilled;
		ShopService.Purchased += OnShopPurchase;
		OwnedCars.Bought += OnCarBought;
		CarDealership.Sold += OnCarSold;
		PublicGarage.CarStored += OnCarStored;
		PlayerCharacter.AnyAbilityUsed += OnAbilityUsed;
		CityPlayerDriver.VehicleChanged += OnVehicleChanged;
		if (_held != null)
		{
			_held.DamageDealt += OnDamageDealt;
		}
		_hasLast = false;
	}

	private void OnDisable()
	{
		PlayerProgress.Changed -= OnProgressChanged;
		BountyManager.Paid -= OnBountyPaid;
		BountyTarget.Killed -= OnTargetKilled;
		BountyTarget.CopyKilled -= OnTargetKilled;
		ShopService.Purchased -= OnShopPurchase;
		OwnedCars.Bought -= OnCarBought;
		CarDealership.Sold -= OnCarSold;
		PublicGarage.CarStored -= OnCarStored;
		PlayerCharacter.AnyAbilityUsed -= OnAbilityUsed;
		CityPlayerDriver.VehicleChanged -= OnVehicleChanged;
		if (_held != null)
		{
			_held.DamageDealt -= OnDamageDealt;
		}
		if (_character != null)
		{
			_character.AbilitySwitched -= OnAbilitySwitched;
		}
	}

	private void Update()
	{
		if (_character == null)
		{
			_character = GetComponent<PlayerCharacter>();
			if (_character != null)
			{
				_character.AbilitySwitched += OnAbilitySwitched;
				_abilityKey = null;
			}
		}
		if (_character != null && _character.Definition != null)
		{
			SyncAbilities();
		}
		TrackDistance();
		if ((_discoverTimer -= Time.deltaTime) <= 0f)
		{
			_discoverTimer = 0.5f;
			Discover();
		}
		if (!OverlayWindow.IsOpen && OverlayWindow.CanOpenFromKey() && Keybinds.Down(GameAction.SkillsMenu, allowMouse: false))
		{
			OverlayWindow.Open<SkillsWindow>();
		}
	}

	private void SyncAbilities()
	{
		CharacterDefinition definition = _character.Definition;
		string text = definition.Id + "|" + string.Join(",", PlayerProgress.UnlockedAbilities);
		if (text == _abilityKey)
		{
			return;
		}
		bool num = _abilityKey == null;
		_abilityKey = text;
		_character.SetExtraAbilities(AbilityCatalog.UnlockedFor(definition));
		if (!num || string.IsNullOrEmpty(PlayerProgress.SelectedAbility))
		{
			return;
		}
		foreach (CharacterAbility activeAbility in _character.ActiveAbilities)
		{
			if (AbilityId(activeAbility) == PlayerProgress.SelectedAbility)
			{
				_character.SelectAbility(activeAbility);
				break;
			}
		}
	}

	private static string AbilityId(CharacterAbility a)
	{
		AbilityUnlock abilityUnlock = AbilityCatalog.ForAbility(a);
		if (abilityUnlock == null)
		{
			if (!(a != null))
			{
				return null;
			}
			return "own:" + a.name;
		}
		return abilityUnlock.id;
	}

	private void OnAbilitySwitched()
	{
		if (_character != null && _character.ActiveAbility != null)
		{
			PlayerProgress.SelectedAbility = AbilityId(_character.ActiveAbility);
		}
	}

	private void OnProgressChanged()
	{
	}

	private void TrackDistance()
	{
		Vector3 position = base.transform.position;
		bool flag = _driver != null && _driver.InVehicle && !_driver.IsPassenger;
		CharacterController component = GetComponent<CharacterController>();
		bool flag2 = _driver == null || !_driver.InVehicle;
		if (flag2 && (component == null || !component.enabled))
		{
			_hasLast = false;
			return;
		}
		if (flag && _driver.Vehicle != null)
		{
			position = _driver.Vehicle.transform.position;
		}
		if (!_hasLast)
		{
			_lastPos = position;
			_hasLast = true;
			return;
		}
		Vector3 vector = position - _lastPos;
		vector.y = 0f;
		float magnitude = vector.magnitude;
		_lastPos = position;
		if (magnitude <= 0.001f || magnitude > 30f)
		{
			return;
		}
		if (flag)
		{
			PlayerProgress.AddStat("drive-m", magnitude);
			_driveBank += magnitude;
			if (_driveBank >= 250f)
			{
				_driveBank -= 250f;
				PlayerProgress.AddXp(12L);
			}
		}
		else if (flag2)
		{
			PlayerProgress.AddStat("foot-m", magnitude);
			_footBank += magnitude;
			if (_footBank >= 250f)
			{
				_footBank -= 250f;
				PlayerProgress.AddXp(8L);
			}
		}
	}

	private void Discover()
	{
		Vector3 position = base.transform.position;
		foreach (MinimapMarker item in MinimapMarker.All)
		{
			if (item == null)
			{
				continue;
			}
			MapCategory category = item.category;
			if (category != MapCategory.Shop && category != MapCategory.Dealership && category != MapCategory.Garage && category != MapCategory.Home)
			{
				continue;
			}
			Vector3 position2 = item.transform.position;
			if (!(Mathf.Abs(position2.y - position.y) > 8f))
			{
				float num = position2.x - position.x;
				float num2 = position2.z - position.z;
				if (!(num * num + num2 * num2 > discoverRadius * discoverRadius) && PlayerProgress.Discover(category.ToString() + ":" + Mathf.RoundToInt(position2.x) + "," + Mathf.RoundToInt(position2.z)))
				{
					string text = (string.IsNullOrEmpty(item.label) ? category.ToString() : item.label);
					PlayerProgress.AddXp(100L, "Discovered " + text);
				}
			}
		}
	}

	private void OnBountyPaid(BountyDefinition def, long amount)
	{
		int num = ((def != null) ? Mathf.Clamp((int)def.threat, 0, XpRewards.BountyPaid.Length - 1) : 0);
		PlayerProgress.AddStat("bounties", 1.0);
		PlayerProgress.AddXp(XpRewards.BountyPaid[num], "Bounty paid");
	}

	private void OnTargetKilled(BountyTarget t)
	{
		if (t == null)
		{
			return;
		}
		float value;
		bool num = _hitTargets.TryGetValue(t, out value) && Time.time - value < 90f;
		bool flag = Vector3.Distance(t.transform.position, base.transform.position) < 60f;
		_hitTargets.Remove(t);
		if (!num && !flag)
		{
			return;
		}
		BountyDefinition definition = t.Definition;
		if (definition != null && definition.storyEncounter)
		{
			if (!(definition.bountyId == "storyhologram"))
			{
				int num2 = Mathf.Max(1, definition.recommendedLevel);
				bool flag2 = definition.threat >= ThreatLevel.High;
				PlayerProgress.AddStat("takedowns", 1.0);
				PlayerProgress.AddXp(flag2 ? (250 + 10L * (long)num2) : (15 + 2L * (long)num2), flag2 ? "Boss down" : null);
			}
		}
		else
		{
			int num3 = ((t.Definition != null) ? Mathf.Clamp((int)t.Definition.threat, 0, XpRewards.TargetDown.Length - 1) : 0);
			PlayerProgress.AddStat("takedowns", 1.0);
			PlayerProgress.AddXp(XpRewards.TargetDown[num3], "Target down");
		}
	}

	private void OnDamageDealt(IDamageable target, float amount, bool killed, bool melee)
	{
		if (amount <= 0f)
		{
			return;
		}
		PlayerProgress.AddStat("damage", amount);
		if (target is BountyTarget bountyTarget)
		{
			_hitTargets[bountyTarget] = Time.time;
			_damageBank += amount * ((bountyTarget.Definition != null && bountyTarget.Definition.storyEncounter) ? 0.25f : 1f);
			long num = (long)(_damageBank / 8f);
			if (num > 0)
			{
				_damageBank -= (float)num * 8f;
				PlayerProgress.AddXp(num);
			}
		}
	}

	private void OnShopPurchase(ShopCatalog catalog, ShopCatalog.Entry entry, int qty, long total)
	{
		PlayerProgress.AddStat("money-spent", total);
		if (!(Time.time - _shopXpAt < 4f))
		{
			_shopXpAt = Time.time;
			PlayerProgress.AddXp(15L);
		}
	}

	private void OnCarBought(OwnedCarData c)
	{
		PlayerProgress.AddStat("cars-bought", 1.0);
		PlayerProgress.AddXp(300L, "New car");
	}

	private void OnCarSold(OwnedCarData c, long paid)
	{
		PlayerProgress.AddStat("money-spent", paid);
	}

	private void OnCarStored(OwnedCarData c)
	{
		PlayerProgress.AddStat("garage-stores", 1.0);
		PlayerProgress.AddXp(15L);
	}

	private void OnAbilityUsed(PlayerCharacter pc, CharacterAbility a)
	{
		if (!(pc == null) && !(pc.gameObject != base.gameObject))
		{
			PlayerProgress.AddStat("abilities-used", 1.0);
			PlayerProgress.AddXp(20L);
		}
	}

	private void OnVehicleChanged(CityVehicle v)
	{
		if (!(v == null) && !(_driver == null) && !_driver.IsPassenger && !OwnedCars.IsMine(v) && !(v.GetComponent<OwnedVehicle>() != null) && _driven.Add(v))
		{
			PlayerProgress.AddStat("cars-stolen", 1.0);
			PlayerProgress.AddXp(40L, "Car stolen");
		}
	}
}
