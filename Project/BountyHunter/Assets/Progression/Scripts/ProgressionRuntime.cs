using System.Collections.Generic;
using Bounties;
using Characters;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Progression
{
    /// <summary>
    /// Runs progression for the local player: hands out XP and counts feat stats for what they do (bounties,
    /// takedowns, damage, driving, walking, stealing / buying / storing cars, shopping, abilities, discovering places),
    /// keeps the unlocked abilities in the character's loadout, and opens the Skills &amp; Level window
    /// (K by default). Added to the player when they spawn.
    /// </summary>
    [DisallowMultipleComponent]
    public class ProgressionRuntime : MonoBehaviour
    {
        /// <summary>Metres from a place (shop, dealership, garage, home) that count as finding it.</summary>
        public float discoverRadius = 20f;

        CityPlayerController _pc;
        CityPlayerDriver _driver;
        HeldItemController _held;
        PlayerCharacter _character;
        Vector3 _lastPos;
        bool _hasLast;
        float _driveBank, _footBank, _damageBank, _discoverTimer, _shopXpAt = -10f;
        string _abilityKey;
        readonly HashSet<CityVehicle> _driven = new HashSet<CityVehicle>();
        readonly Dictionary<BountyTarget, float> _hitTargets = new Dictionary<BountyTarget, float>();

        void Awake()
        {
            _pc = GetComponent<CityPlayerController>();
            _driver = GetComponent<CityPlayerDriver>();
            _held = GetComponent<HeldItemController>();
            if (GetComponent<ProgressionHUD>() == null) gameObject.AddComponent<ProgressionHUD>();
        }

        void OnEnable()
        {
            PlayerProgress.Changed += OnProgressChanged;
            BountyManager.Paid += OnBountyPaid;
            BountyTarget.Killed += OnTargetKilled;
            BountyTarget.CopyKilled += OnTargetKilled;   // co-op: a crewmate's bounty you helped take down
            Shop.ShopService.Purchased += OnShopPurchase;
            Vehicles.OwnedCars.Bought += OnCarBought;
            Vehicles.CarDealership.Sold += OnCarSold;
            Vehicles.PublicGarage.CarStored += OnCarStored;
            PlayerCharacter.AnyAbilityUsed += OnAbilityUsed;
            CityPlayerDriver.VehicleChanged += OnVehicleChanged;
            if (_held != null) _held.DamageDealt += OnDamageDealt;
            _hasLast = false;
        }

        void OnDisable()
        {
            PlayerProgress.Changed -= OnProgressChanged;
            BountyManager.Paid -= OnBountyPaid;
            BountyTarget.Killed -= OnTargetKilled;
            BountyTarget.CopyKilled -= OnTargetKilled;
            Shop.ShopService.Purchased -= OnShopPurchase;
            Vehicles.OwnedCars.Bought -= OnCarBought;
            Vehicles.CarDealership.Sold -= OnCarSold;
            Vehicles.PublicGarage.CarStored -= OnCarStored;
            PlayerCharacter.AnyAbilityUsed -= OnAbilityUsed;
            CityPlayerDriver.VehicleChanged -= OnVehicleChanged;
            if (_held != null) _held.DamageDealt -= OnDamageDealt;
            if (_character != null) _character.AbilitySwitched -= OnAbilitySwitched;
        }

        // ================================================================== per frame

        void Update()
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
            if (_character != null && _character.Definition != null) SyncAbilities();

            TrackDistance();
            if ((_discoverTimer -= Time.deltaTime) <= 0f)
            {
                _discoverTimer = 0.5f;
                Discover();
            }

            if (!OverlayWindow.IsOpen && OverlayWindow.CanOpenFromKey() && Keybinds.Down(GameAction.SkillsMenu, allowMouse: false))
                OverlayWindow.Open<SkillsWindow>();
        }

        /// <summary>Puts the unlocked abilities in the character's loadout (when they or the character change).</summary>
        void SyncAbilities()
        {
            var def = _character.Definition;
            string key = def.Id + "|" + string.Join(",", PlayerProgress.UnlockedAbilities);
            if (key == _abilityKey) return;
            bool first = _abilityKey == null;
            _abilityKey = key;
            _character.SetExtraAbilities(AbilityCatalog.UnlockedFor(def));
            if (first && !string.IsNullOrEmpty(PlayerProgress.SelectedAbility))
            {
                // Restore the ability that was selected when the game was saved.
                foreach (var a in _character.ActiveAbilities)
                    if (AbilityId(a) == PlayerProgress.SelectedAbility) { _character.SelectAbility(a); break; }
            }
        }

        static string AbilityId(CharacterAbility a)
        {
            var u = AbilityCatalog.ForAbility(a);
            return u != null ? u.id : a != null ? "own:" + a.name : null;
        }

        void OnAbilitySwitched()
        {
            if (_character != null && _character.ActiveAbility != null) PlayerProgress.SelectedAbility = AbilityId(_character.ActiveAbility);
        }

        void OnProgressChanged() { /* abilities resync next frame through the key check */ }

        void TrackDistance()
        {
            var pos = transform.position;
            bool driving = _driver != null && _driver.InVehicle && !_driver.IsPassenger;
            var cc = GetComponent<CharacterController>();
            bool walking = _driver == null || !_driver.InVehicle;
            if (walking && (cc == null || !cc.enabled)) { _hasLast = false; return; }   // teleporting / switched off
            if (driving && _driver.Vehicle != null) pos = _driver.Vehicle.transform.position;
            if (!_hasLast) { _lastPos = pos; _hasLast = true; return; }
            var d = pos - _lastPos;
            d.y = 0f;
            float m = d.magnitude;
            _lastPos = pos;
            if (m <= 0.001f || m > 30f) return;   // standing still / a teleport
            if (driving)
            {
                PlayerProgress.AddStat(Feats.DriveStat, m);
                _driveBank += m;
                if (_driveBank >= 250f) { _driveBank -= 250f; PlayerProgress.AddXp(XpRewards.DrivePer250m, null); }
            }
            else if (walking)
            {
                PlayerProgress.AddStat(Feats.FootStat, m);
                _footBank += m;
                if (_footBank >= 250f) { _footBank -= 250f; PlayerProgress.AddXp(XpRewards.FootPer250m, null); }
            }
        }

        void Discover()
        {
            var me = transform.position;
            foreach (var m in MinimapMarker.All)
            {
                if (m == null) continue;
                var cat = m.category;
                if (cat != MapCategory.Shop && cat != MapCategory.Dealership && cat != MapCategory.Garage && cat != MapCategory.Home) continue;
                var p = m.transform.position;
                if (Mathf.Abs(p.y - me.y) > 8f) continue;
                float dx = p.x - me.x, dz = p.z - me.z;
                if (dx * dx + dz * dz > discoverRadius * discoverRadius) continue;
                string key = cat + ":" + Mathf.RoundToInt(p.x) + "," + Mathf.RoundToInt(p.z);
                if (!PlayerProgress.Discover(key)) continue;
                string name = string.IsNullOrEmpty(m.label) ? cat.ToString() : m.label;
                PlayerProgress.AddXp(XpRewards.DiscoverPlace, "Discovered " + name);
            }
        }

        // ================================================================== events

        void OnBountyPaid(BountyDefinition def, long amount)
        {
            int t = def != null ? Mathf.Clamp((int)def.threat, 0, XpRewards.BountyPaid.Length - 1) : 0;
            PlayerProgress.AddStat(Feats.BountiesStat, 1d);
            PlayerProgress.AddXp(XpRewards.BountyPaid[t], "Bounty paid");
        }

        void OnTargetKilled(BountyTarget t)
        {
            if (t == null) return;
            // Count it if you hurt it recently or were close by (helping a co-op crew).
            bool hit = _hitTargets.TryGetValue(t, out float at) && Time.time - at < 90f;
            bool near = Vector3.Distance(t.transform.position, transform.position) < 60f;
            _hitTargets.Remove(t);
            if (!hit && !near) return;
            var sd = t.Definition;
            if (sd != null && sd.storyEncounter)
            {
                // Story missions and gigs pay XP for the job itself: the people in them are worth a little each.
                if (sd.bountyId == "storyhologram") return;
                int sl = Mathf.Max(1, sd.recommendedLevel);
                bool boss = sd.threat >= ThreatLevel.High;
                PlayerProgress.AddStat(Feats.TakedownsStat, 1d);
                PlayerProgress.AddXp(boss ? XpRewards.StoryBossBase + XpRewards.StoryBossPerLevel * sl : XpRewards.StoryKillBase + XpRewards.StoryKillPerLevel * sl, boss ? "Boss down" : null);
                return;
            }
            int lvl = t.Definition != null ? Mathf.Clamp((int)t.Definition.threat, 0, XpRewards.TargetDown.Length - 1) : 0;
            PlayerProgress.AddStat(Feats.TakedownsStat, 1d);
            PlayerProgress.AddXp(XpRewards.TargetDown[lvl], "Target down");
        }

        void OnDamageDealt(IDamageable target, float amount, bool killed, bool melee)
        {
            if (amount <= 0f) return;
            PlayerProgress.AddStat(Feats.DamageStat, amount);
            if (target is BountyTarget b)
            {
                _hitTargets[b] = Time.time;
                _damageBank += amount * (b.Definition != null && b.Definition.storyEncounter ? XpRewards.StoryDamageFactor : 1f);
                long xp = (long)(_damageBank / XpRewards.DamagePerXp);
                if (xp > 0)
                {
                    _damageBank -= xp * XpRewards.DamagePerXp;
                    PlayerProgress.AddXp(xp, null);
                }
            }
        }

        void OnShopPurchase(Shop.ShopCatalog catalog, Shop.ShopCatalog.Entry entry, int qty, long total)
        {
            PlayerProgress.AddStat(Feats.SpentStat, total);
            if (Time.time - _shopXpAt < 4f) return;   // no farming XP by clicking buy
            _shopXpAt = Time.time;
            PlayerProgress.AddXp(XpRewards.ShopPurchase, null);
        }

        void OnCarBought(Vehicles.OwnedCarData c)
        {
            PlayerProgress.AddStat(Feats.BoughtStat, 1d);
            PlayerProgress.AddXp(XpRewards.BuyCar, "New car");
        }

        void OnCarSold(Vehicles.OwnedCarData c, long paid) => PlayerProgress.AddStat(Feats.SpentStat, paid);

        void OnCarStored(Vehicles.OwnedCarData c)
        {
            PlayerProgress.AddStat(Feats.GarageStat, 1d);
            PlayerProgress.AddXp(XpRewards.GarageStore, null);
        }

        void OnAbilityUsed(PlayerCharacter pc, CharacterAbility a)
        {
            if (pc == null || pc.gameObject != gameObject) return;
            PlayerProgress.AddStat(Feats.AbilitiesStat, 1d);
            PlayerProgress.AddXp(XpRewards.AbilityUse, null);
        }

        void OnVehicleChanged(CityVehicle v)
        {
            if (v == null || _driver == null || _driver.IsPassenger) return;
            if (Vehicles.OwnedCars.IsMine(v) || v.GetComponent<Vehicles.OwnedVehicle>() != null) return;
            // The first time you take the wheel of a car that isn't yours, you stole it.
            if (!_driven.Add(v)) return;
            PlayerProgress.AddStat(Feats.StolenStat, 1d);
            PlayerProgress.AddXp(XpRewards.StealCar, "Car stolen");
        }
    }
}
