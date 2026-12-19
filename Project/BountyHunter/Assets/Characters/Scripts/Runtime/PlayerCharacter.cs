using System;
using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using GameHUD;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Characters
{
    /// <summary>
    /// The character the player is playing this run. Added to the player when they spawn (<see cref="Equip"/>):
    /// works out the stats (base stats + abilities + anything hooked into <see cref="ExtraStats"/>, every frame),
    /// applies them to movement, health, weapons, bounty stealth, payouts and prices, runs the abilities and handles
    /// the ability keys.
    ///
    /// Active abilities: the character's own one plus any extra ones unlocked elsewhere (the skill tree,
    /// <see cref="SetExtraAbilities"/>). One is selected at a time: the ability key (G) uses it, the Switch Ability
    /// key (X) picks the next. Each keeps its own cooldown, and only one effect runs at a time.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerCharacter : MonoBehaviour
    {
        /// <summary>The ability key as shown on the HUD / select screen (Options ▸ Controls ▸ Character Ability).</summary>
        public static string AbilityKeyName => Keybinds.Name(GameAction.Ability);
        public static string SwitchKeyName => Keybinds.Name(GameAction.SwitchAbility);

        /// <summary>The local player's character (null when there's no player).</summary>
        public static PlayerCharacter Local { get; private set; }

        /// <summary>A player became a character (co-op shares it so others see the right model).</summary>
        public static event Action<PlayerCharacter> Equipped;

        /// <summary>Changes the stats after the abilities (skill upgrades and the like).</summary>
        public delegate void StatsHook(ref CharacterStats stats, PlayerCharacter self);
        public static event StatsHook ExtraStats;

        /// <summary>Any player character used an active ability (progression counts these).</summary>
        public static event Action<PlayerCharacter, CharacterAbility> AnyAbilityUsed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Local = null; Equipped = null; ExtraStats = null; AnyAbilityUsed = null; }

        public CharacterDefinition Definition { get; private set; }
        /// <summary>Current stats (base stats with every ability and skill applied).</summary>
        public CharacterStats Stats { get; private set; }

        public CityPlayerController Controller { get; private set; }
        public PlayerHealth Health { get; private set; }
        public HeldItemController Held { get; private set; }
        public Camera Camera => Controller != null ? Controller.playerCamera : null;

        /// <summary>The ability key was used (HUD flash).</summary>
        public event Action AbilityUsed;
        /// <summary>The selected active ability changed (HUD shows the new one).</summary>
        public event Action AbilitySwitched;

        // ------------------------------------------------------------------ active abilities

        readonly List<CharacterAbility> _extras = new List<CharacterAbility>();
        readonly List<CharacterAbility> _actives = new List<CharacterAbility>();
        readonly Dictionary<CharacterAbility, float> _readyAt = new Dictionary<CharacterAbility, float>();
        int _selected;
        CharacterAbility _running;
        float _activeUntil, _denyCooldown;

        /// <summary>Every active ability this player can use: the character's own first, then unlocked ones.</summary>
        public IReadOnlyList<CharacterAbility> ActiveAbilities => _actives;
        /// <summary>The selected active ability (what the ability key uses).</summary>
        public CharacterAbility ActiveAbility => _actives.Count > 0 ? _actives[Mathf.Clamp(_selected, 0, _actives.Count - 1)] : null;
        public int SelectedIndex => Mathf.Clamp(_selected, 0, Mathf.Max(0, _actives.Count - 1));
        /// <summary>The active ability whose effect is on right now (may differ from the selected one), or null.</summary>
        public CharacterAbility RunningAbility => _running != null && Time.time < _activeUntil ? _running : null;
        /// <summary>An active ability's effect is on right now.</summary>
        public bool ActiveRunning => RunningAbility != null;
        public float ActiveTimeLeft => ActiveRunning ? _activeUntil - Time.time : 0f;
        /// <summary>The selected ability can be used now.</summary>
        public bool AbilityReady => ActiveAbility != null && !ActiveRunning && Time.time >= ReadyAt(ActiveAbility);
        /// <summary>In a car (driving or riding along): abilities can't be used.</summary>
        public bool InVehicle => Controller != null && Controller.InVehicle;
        /// <summary>Seconds until the selected ability has recharged.</summary>
        public float CooldownLeft => ActiveAbility == null || _running == ActiveAbility && ActiveRunning ? 0f : Mathf.Max(0f, ReadyAt(ActiveAbility) - Time.time);

        float ReadyAt(CharacterAbility a) => a != null && _readyAt.TryGetValue(a, out float t) ? t : 0f;
        /// <summary>Seconds until <paramref name="a"/> can be used again.</summary>
        public float CooldownLeftFor(CharacterAbility a) => Mathf.Max(0f, ReadyAt(a) - Time.time);
        /// <summary>An ability's cooldown with this player's cooldown stat.</summary>
        public float CooldownOf(CharacterAbility a) => a != null ? a.cooldown * Mathf.Max(0.1f, Stats.abilityCooldown > 0f ? Stats.abilityCooldown : 1f) : 0f;

        float _baseRegen, _baseEye = 1.65f;
        RegenMode _baseRegenMode;
        bool _baseFall, _hasBase;
        readonly Dictionary<CharacterAbility, object> _data = new Dictionary<CharacterAbility, object>();

        // ================================================================== equip

        /// <summary>Makes <paramref name="player"/> play as <paramref name="character"/>.</summary>
        public static PlayerCharacter Equip(GameObject player, CharacterDefinition character)
        {
            if (player == null) return null;
            var pc = player.GetComponent<PlayerCharacter>();
            if (pc == null) pc = player.AddComponent<PlayerCharacter>();
            pc.SetCharacter(character);
            return pc;
        }

        void Awake()
        {
            Controller = GetComponent<CityPlayerController>();
            Health = GetComponent<PlayerHealth>();
            Held = GetComponent<HeldItemController>();
            if (Held != null) Held.DamageDealt += OnWeaponHit;
            if (Controller != null && Controller.playerCamera != null) _baseEye = Controller.playerCamera.transform.localPosition.y;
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

        void OnDestroy()
        {
            if (Held != null) Held.DamageDealt -= OnWeaponHit;
            foreach (var a in AllAbilities()) Safe(() => a.OnUnequip(this));
            if (Local == this)
            {
                Local = null;
                // Nothing of this character should outlive it.
                BountyHunters.LocalNoticeability = 1f;
                BountyHunters.LocalHidden = false;
                BountyManager.PayoutMultiplier = 1f;
                Shop.ShopService.PriceMultiplier = 1f;
            }
        }

        public void SetCharacter(CharacterDefinition character)
        {
            foreach (var a in AllAbilities()) Safe(() => a.OnUnequip(this));
            Definition = character;
            _data.Clear();
            _running = null;
            _activeUntil = 0f;
            _readyAt.Clear();
            RebuildActives();
            if (character == null) return;

            // Small characters see the world from lower down.
            if (Controller != null && Controller.playerCamera != null)
            {
                float eye = character.eyeHeight > 0f ? character.eyeHeight : _baseEye;
                var cam = Controller.playerCamera.transform;
                cam.localPosition = new Vector3(cam.localPosition.x, eye, cam.localPosition.z);
                Controller.eyeHeight = eye;
            }

            // Your own arms in first person.
            if (Held != null) Held.SetArmsModel(character.model, character.height, character.modelYaw);

            foreach (var a in AllAbilities()) Safe(() => a.OnEquip(this));
            Recompute();
            Apply();
            if (GetComponent<CharacterHUD>() == null) gameObject.AddComponent<CharacterHUD>();
            if (GetComponent<VehicleBody>() == null) gameObject.AddComponent<VehicleBody>();   // you, seen sitting in a car
            try { Equipped?.Invoke(this); }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>
        /// Extra active abilities this player has unlocked (on top of the character's own), in loadout order.
        /// Keeps the selection on the same ability when it's still there.
        /// </summary>
        public void SetExtraAbilities(IEnumerable<CharacterAbility> abilities)
        {
            var keep = ActiveAbility;
            var next = new List<CharacterAbility>();
            if (abilities != null)
                foreach (var a in abilities)
                    if (a != null && a.IsActive && !next.Contains(a) && (Definition == null || a != Definition.activeAbility)) next.Add(a);
            foreach (var a in _extras) if (!next.Contains(a)) { var gone = a; if (_running == gone) EndActive(); Safe(() => gone.OnUnequip(this)); }
            foreach (var a in next) if (!_extras.Contains(a)) { var added = a; Safe(() => added.OnEquip(this)); }
            _extras.Clear();
            _extras.AddRange(next);
            RebuildActives();
            int i = keep != null ? _actives.IndexOf(keep) : -1;
            _selected = i >= 0 ? i : 0;
            AbilitySwitched?.Invoke();
        }

        void RebuildActives()
        {
            _actives.Clear();
            if (Definition != null && Definition.activeAbility != null) _actives.Add(Definition.activeAbility);
            foreach (var a in _extras) if (!_actives.Contains(a)) _actives.Add(a);
            _selected = Mathf.Clamp(_selected, 0, Mathf.Max(0, _actives.Count - 1));
        }

        /// <summary>Selects an active ability (it must be one of <see cref="ActiveAbilities"/>).</summary>
        public bool SelectAbility(CharacterAbility a)
        {
            int i = a != null ? _actives.IndexOf(a) : -1;
            if (i < 0) return false;
            if (i != _selected)
            {
                _selected = i;
                AbilitySwitched?.Invoke();
            }
            return true;
        }

        /// <summary>Selects the next (or previous) unlocked active ability.</summary>
        public void CycleAbility(int dir = 1)
        {
            if (_actives.Count < 2)
            {
                if (Time.time >= _denyCooldown)
                {
                    HUDMessages.Show(_actives.Count == 0 ? "No active abilities" : "Unlock more abilities in the skill tree (" + Keybinds.Name(GameAction.SkillsMenu) + ")", HUDTheme.TextDim);
                    HUDAudio.Play(HUDAudio.Deny, 0.5f);
                    _denyCooldown = Time.time + 0.8f;
                }
                return;
            }
            _selected = (SelectedIndex + dir + _actives.Count) % _actives.Count;
            HUDAudio.Play(HUDAudio.UIClick, 0.7f, 1.2f);
            AbilitySwitched?.Invoke();
        }

        /// <summary>The character's abilities (active + passives) and the unlocked extra ones.</summary>
        public IEnumerable<CharacterAbility> AllAbilities()
        {
            if (Definition != null) foreach (var a in Definition.AllAbilities) yield return a;
            foreach (var a in _extras) yield return a;
        }

        /// <summary>Per-player state for an ability (abilities are shared assets, so keep state here).</summary>
        public T Data<T>(CharacterAbility ability) where T : class, new()
        {
            if (!_data.TryGetValue(ability, out var o) || !(o is T t))
            {
                t = new T();
                _data[ability] = t;
            }
            return t;
        }

        // ================================================================== active ability

        /// <summary>Uses the selected active ability if it's ready. Returns false (and says why) if it isn't.</summary>
        public bool TryActivate()
        {
            var a = ActiveAbility;
            if (a == null || Definition == null) return false;
            if (Health != null && !Health.IsAlive) return false;
            string reason = null;
            bool ok;
            if (InVehicle) { ok = false; reason = "Abilities can't be used in a vehicle"; }
            else if (ActiveRunning) { ok = false; reason = RunningAbility.abilityName + " is already active"; }
            else if (Time.time < ReadyAt(a)) { ok = false; reason = a.abilityName + " recharging (" + Mathf.CeilToInt(CooldownLeft) + " s)"; }
            else
            {
                try { ok = a.CanActivate(this, out reason); }
                catch (Exception e) { Debug.LogException(e); ok = false; }
            }
            if (!ok)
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
            else _readyAt[a] = Time.time + CooldownOf(a);
            Safe(() => a.Activate(this));
            Recompute();   // takes effect this frame
            Apply();
            HUDMessages.Show(a.abilityName.ToUpperInvariant(), a.color);
            try { AbilityUsed?.Invoke(); AnyAbilityUsed?.Invoke(this, a); }
            catch (Exception e) { Debug.LogException(e); }
            return true;
        }

        /// <summary>Ends the running ability's effect early (e.g. a stealth ability broken by attacking). Its cooldown starts.</summary>
        public void EndActive()
        {
            if (_running == null) return;
            _activeUntil = Time.time;
            FinishActive();
        }

        void FinishActive()
        {
            var a = _running;
            if (a == null) return;
            _running = null;
            _readyAt[a] = Time.time + CooldownOf(a);
            Safe(() => a.OnEnd(this));
            Recompute();
            Apply();
        }

        /// <summary>Is <paramref name="ability"/>'s effect on? (Passives: always.)</summary>
        public bool IsRunning(CharacterAbility ability) => ability != null && (!ability.IsActive || (ability == _running && Time.time < _activeUntil));

        // ================================================================== damage dealt

        void OnWeaponHit(IDamageable target, float amount, bool killed, bool melee) => ReportDamage(amount, killed, melee);

        /// <summary>Tells the abilities this player dealt damage (weapons report automatically; abilities that hurt things call this).</summary>
        public void ReportDamage(float amount, bool killed, bool melee)
        {
            if (Definition == null || amount <= 0f) return;
            foreach (var a in AllAbilities()) Safe(() => a.OnDamageDealt(this, amount, killed, melee));
        }

        // ================================================================== per frame

        void Update()
        {
            if (Definition == null) return;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            bool canUse = !CityPlayerController.UIWantsKeyboard && !CityPlayerController.UIWantsCursor && Cursor.lockState == CursorLockMode.Locked;
            if (kb != null && canUse && Keybinds.Down(GameAction.SwitchAbility)) CycleAbility(1);
            if (kb != null && canUse && Keybinds.Down(GameAction.Ability)) TryActivate();
#endif
            if (_running != null && Time.time >= _activeUntil) FinishActive();

            float dt = Time.deltaTime;
            foreach (var a in AllAbilities()) Safe(() => a.Tick(this, dt));
            Recompute();
            Apply();
        }

        void Recompute()
        {
            var s = Definition.BaseStats;
            foreach (var a in AllAbilities())
            {
                try { a.ModifyStats(ref s, this, IsRunning(a)); }
                catch (Exception e) { Debug.LogException(e); }
            }
            if (ExtraStats != null)
            {
                try { ExtraStats(ref s, this); }
                catch (Exception e) { Debug.LogException(e); }
            }
            Stats = s;
        }

        void Apply()
        {
            var s = Stats;
            if (Controller != null)
            {
                Controller.speedMultiplier = s.moveSpeed;
                Controller.jumpMultiplier = s.jumpHeight;
                Controller.knockbackMultiplier = s.knockback;
            }
            if (Health != null)
            {
                Health.SetMaxHealth(s.maxHealth);
                Health.damageTakenMultiplier = s.damageTaken;
                Health.bonusRegenPerSecond = Mathf.Max(0f, s.regenTrickle);
                if (_hasBase)
                {
                    Health.regenPerSecond = _baseRegen * s.healthRegen;
                    Health.regenMode = s.regenToFull ? RegenMode.Full : _baseRegenMode;
                    Health.fallDamage = _baseFall && s.fallDamage;
                }
            }
            if (Held != null)
            {
                Held.damageMultiplier = s.damage;
                Held.meleeDamageMultiplier = s.meleeDamage;
                Held.reloadSpeedMultiplier = s.reloadSpeed;
            }
            if (Local == this)
            {
                BountyHunters.LocalNoticeability = s.noticeDistance;
                BountyHunters.LocalHidden = s.hidden && (Health == null || Health.IsAlive);
                BountyManager.PayoutMultiplier = s.payout;
                Shop.ShopService.PriceMultiplier = s.prices > 0f ? s.prices : 1f;
            }
        }

        static void Safe(Action a)
        {
            try { a(); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
