using System;
using System.Collections.Generic;
using CyberpunkCity;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GameHUD
{
    /// <summary>
    /// Uses whatever is in the selected hotbar slot: fires guns (hitscan, spread, pellets, magazines, R to reload
    /// from inventory ammo), swings melee weapons, uses consumables (heal after a use time), equips backpacks.
    /// Right mouse aims guns down their sights (iron sights, red dot, holo or a zoomed scope with breath control on
    /// Shift); aiming tightens spread and recoil and slows you down. Melee weapons don't aim.
    /// Q drops the selected item (Ctrl+Q drops the whole stack). Shows the item in your character's hands in first person (<see cref="WeaponViewmodel"/>).
    /// At the wheel of a car your hands are busy; riding as a passenger you can shoot.
    /// </summary>
    [DisallowMultipleComponent]
    public class HeldItemController : MonoBehaviour
    {
        [Tooltip("Aiming camera. Defaults to the CityPlayerController camera, then any child camera, then Camera.main.")]
        public Camera aimCamera;
        public LayerMask hitMask = ~0;
        public bool showViewmodel = true;

        [Header("Modifiers (set by the player's character and its abilities)")]
        [Tooltip("Multiplies the damage of every weapon.")]
        public float damageMultiplier = 1f;
        [Tooltip("Extra multiplier for melee weapons.")]
        public float meleeDamageMultiplier = 1f;
        [Tooltip("Reload speed (1.4 = 40% faster).")]
        public float reloadSpeedMultiplier = 1f;

        [Header("Scope")]
        [Tooltip("Seconds you can hold your breath (Shift) behind a scope.")]
        public float breathHoldTime = 4f;
        [Tooltip("Scope sway, degrees, while breathing normally.")]
        public float scopeSway = 0.22f;

        /// <summary>Options ▸ Gameplay: right mouse toggles aiming instead of holding it.</summary>
        public static bool AimToggle;
        /// <summary>Options ▸ Gameplay: mouse speed while zoomed in (1 = same speed on screen as from the hip).</summary>
        public static float AimSensitivity = 1f;

        /// <summary>A shot or swing landed: (what it hit, damage dealt, it died, melee). Characters use it for life steal etc.</summary>
        public event Action<IDamageable, float, bool, bool> DamageDealt;

        /// <summary>The first-person model of the held item (in your character's hands). Null until the camera is found.</summary>
        public WeaponViewmodel Viewmodel => _vm;

        GameObject _armsModel;
        float _armsHeight = 1.7f, _armsYaw;

        /// <summary>
        /// Whose arms you see in first person: a character model (Humanoid, e.g. Mixamo) scaled to
        /// <paramref name="height"/>. Null = plain gloved arms.
        /// </summary>
        public void SetArmsModel(GameObject characterModel, float height, float modelYaw = 0f)
        {
            _armsModel = characterModel;
            _armsHeight = height;
            _armsYaw = modelYaw;
            if (_vm != null) _vm.SetArms(_armsModel, _armsHeight, _armsYaw);
        }

        /// <summary>0..1 while reloading, otherwise -1.</summary>
        public float ReloadProgress { get; private set; } = -1f;
        /// <summary>0..1 while using a consumable, otherwise -1.</summary>
        public float UseProgress { get; private set; } = -1f;

        // ------------------------------------------------------------------ aiming state (HUD reads these)

        /// <summary>The selected item is a weapon (gun or melee).</summary>
        public bool HoldingWeapon => _inv != null && _inv.SelectedStack?.Item is WeaponDefinition;
        /// <summary>The selected weapon, or null.</summary>
        public WeaponDefinition CurrentWeapon => _inv != null ? _inv.SelectedStack?.Item as WeaponDefinition : null;
        /// <summary>0 (hip) .. 1 (fully down the sights).</summary>
        public float AimBlend { get; private set; }
        /// <summary>The player is trying to aim right now (button held / toggled on and allowed).</summary>
        public bool IsAiming { get; private set; }
        /// <summary>Cone half-angle (degrees) the next shot will go into.</summary>
        public float CurrentSpread { get; private set; }
        /// <summary>Current zoom factor (1 = none).</summary>
        public float Zoom { get; private set; } = 1f;
        /// <summary>0..1: how far the full-screen scope view is up.</summary>
        public float ScopeAmount { get; private set; }
        /// <summary>Holding your breath behind a scope (Shift).</summary>
        public bool HoldingBreath { get; private set; }
        /// <summary>Breath left for steadying the scope, 0..1.</summary>
        public float Breath => _breath;
        /// <summary>Out of breath: the scope sways more until you recover.</summary>
        public bool BreathExhausted => _breathOut;
        /// <summary>The sight in use for the selected weapon (from its model: guns without a rail use irons).</summary>
        public SightType CurrentSight => _vm != null && _vm.Item != null ? _vm.Item.Sight : CurrentWeapon != null ? CurrentWeapon.sight : SightType.IronSights;

        /// <summary>A shot or swing hit something damageable (true = it died).</summary>
        public event Action<bool> HitConfirmed;
        public event Action Fired;

        /// <summary>Every bullet tracer drawn by a local player (from, to, colour). Co-op shows them to the other players.</summary>
        public static event Action<Vector3, Vector3, Color> TracerDrawn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => TracerDrawn = null;

        enum Busy { None, Reload, Use }

        PlayerInventory _inv;
        PlayerHealth _health;
        CityPlayerController _pc;
        CityPlayerDriver _driver;
        CityInteractor _interactor;
        WeaponViewmodel _vm;
        ItemStack _current;
        Busy _busy;
        float _busyStart, _busyEnd, _nextFire, _toastCooldown, _equipTime;
        bool _wasLocked, _triggerBlocked, _aimToggled;

        // aiming
        float _bloom, _baseFov = 70f, _lastSetFov, _breath = 1f, _swayT;
        bool _fovOwned, _breathOut;
        Vector2 _scopeSway;

        const float EquipDelay = 0.15f;
        readonly Dictionary<ItemStack, float> _cooldowns = new Dictionary<ItemStack, float>();
        readonly List<(LineRenderer line, float t)> _tracers = new List<(LineRenderer, float)>();
        readonly List<(Transform tf, float t)> _sparks = new List<(Transform, float)>();
        static Material _tracerMat, _sparkMat;

        void Awake()
        {
            _inv = GetComponent<PlayerInventory>();
            _health = GetComponent<PlayerHealth>();
            _pc = GetComponent<CityPlayerController>();
            _driver = GetComponent<CityPlayerDriver>();
        }

        void Start() => ResolveCamera();

        void OnDisable()
        {
            CancelBusy();
            foreach (var (line, _) in _tracers) if (line != null) line.enabled = false;
            foreach (var (tf, _) in _sparks) if (tf != null) tf.gameObject.SetActive(false);
            ResetAim();
        }

        void ResolveCamera()
        {
            if (aimCamera == null)
            {
                if (_pc == null) _pc = GetComponent<CityPlayerController>();
                if (_pc != null && _pc.playerCamera != null) aimCamera = _pc.playerCamera;
                else aimCamera = GetComponentInChildren<Camera>();
                if (aimCamera == null) aimCamera = Camera.main;
            }
            if (aimCamera == null) return;
            _interactor = aimCamera.GetComponent<CityInteractor>();
            if (showViewmodel && _vm == null)
            {
                var go = new GameObject("Viewmodel");
                go.transform.SetParent(aimCamera.transform, false);
                _vm = go.AddComponent<WeaponViewmodel>();
                _vm.SetArms(_armsModel, _armsHeight, _armsYaw);
            }
        }

        // ------------------------------------------------------------------ per frame

        void Update()
        {
            if (_inv == null || _inv.Hotbar == null) return;
            if (aimCamera == null) ResolveCamera();
            if (_pc == null) _pc = GetComponent<CityPlayerController>();
            if (_driver == null) _driver = GetComponent<CityPlayerDriver>();
            var stack = _inv.SelectedStack;
            if (stack != _current)
            {
                // Each item keeps its own fire cooldown, so swapping can't skip a shotgun pump
                // and a slow weapon's cooldown doesn't carry over to the next one.
                if (_current != null && _nextFire > Time.time) _cooldowns[_current] = _nextFire;
                CancelBusy();
                _current = stack;
                float own = stack != null && _cooldowns.TryGetValue(stack, out var t) ? t : 0f;
                _nextFire = Mathf.Max(Time.time + EquipDelay, own);
                _equipTime = Time.time;
                _aimToggled = false;
                AimBlend = 0f;
                _bloom = 0f;
                if (_cooldowns.Count > 16) _cooldowns.Clear();
            }

            bool alive = _health == null || _health.IsAlive;
            bool driving = _driver != null && _driver.InVehicle && !_driver.IsPassenger;   // hands on the wheel
            bool inCar = _driver != null && _driver.InVehicle;
            if (!alive || driving) CancelBusy();
            if (_vm != null)
            {
                _vm.Show(alive && !driving ? stack?.Item : null);
                _vm.IgnoreRoot = inCar ? _driver.Vehicle.transform : null;
                _vm.BobSpeed = inCar ? 0f : _pc != null ? Vector3.ProjectOnPlane(_pc.MoveVelocity, Vector3.up).magnitude : -1f;
            }

            TickBusy(stack);
            TickEffects();

            bool locked = Cursor.lockState == CursorLockMode.Locked && !CityPlayerController.UIWantsCursor;
            bool canAct = alive && !driving && locked && _wasLocked && aimCamera != null;
            _wasLocked = locked;
            if (_vm != null)
            {
                _vm.ReloadBlend = ReloadProgress >= 0f ? Mathf.Sin(ReloadProgress * Mathf.PI) : 0f;
                _vm.UseBlend = UseProgress >= 0f ? Mathf.Clamp01(UseProgress * 3f) : 0f;
                _vm.ReloadProgress = ReloadProgress;
                _vm.UseProgress = UseProgress;
            }

            bool aimHeld = false, aimPressed = false, shift = false;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (canAct && mouse != null)
            {
                aimHeld = Keybinds.Held(GameAction.Aim);
                aimPressed = Keybinds.Down(GameAction.Aim);
            }
            if (canAct && kb != null && !CityPlayerController.UIWantsKeyboard) shift = Keybinds.Held(GameAction.Sprint);
#endif
            // Scripted aiming (gamepads, tests) works without a captured mouse cursor.
            bool canAim = canAct || (_scriptAim.HasValue && alive && !driving && aimCamera != null);
            TickAim(stack?.Item as WeaponDefinition, canAim, aimHeld, aimPressed, shift, inCar);
            if (!canAct) return;

#if ENABLE_INPUT_SYSTEM
            // Keyboard + mouse. For a gamepad / touch buttons, call UsePrimary / Reload / DropSelected / SetAiming yourself.
            if (kb == null || mouse == null) return;

            if (Keybinds.Down(GameAction.DropItem) && !inCar) { DropSelected(kb.ctrlKey.isPressed); return; }
            if (Keybinds.Down(GameAction.Reload)) Reload();

            bool pressed = Keybinds.Down(GameAction.Fire), fireHeld = Keybinds.Held(GameAction.Fire);
            // A click that's also the Interact key is for the door / button / pickup under the crosshair (not while aiming down sights).
            if (pressed) _triggerBlocked = AimBlend < 0.5f && _interactor != null && _interactor.isActiveAndEnabled && _interactor.Hovered != null && Keybinds.Down(GameAction.Interact);
            if (!fireHeld) _triggerBlocked = false;
            if (!_triggerBlocked) UsePrimary(pressed, fireHeld);
#endif
        }

        void LateUpdate()
        {
            // Scope sway: the whole view drifts a little (breathing); the reticle stays in the middle of the screen.
            if (aimCamera != null && ScopeAmount > 0.01f && (_driver == null || !_driver.InVehicle))
                aimCamera.transform.localRotation *= Quaternion.Euler(_scopeSway.y * ScopeAmount, _scopeSway.x * ScopeAmount, 0f);
        }

        // ------------------------------------------------------------------ aiming

        /// <summary>
        /// For other input devices / scripts: aim (true) or don't (false); null hands aiming back to the right mouse
        /// button.
        /// </summary>
        public void SetAiming(bool? on) => _scriptAim = on;
        bool? _scriptAim;

        void TickAim(WeaponDefinition w, bool canAct, bool held, bool pressed, bool shift, bool inCar)
        {
            float dt = Time.deltaTime;
            bool aimable = w != null && w.Aimable && canAct;
            if (AimToggle) { if (pressed) _aimToggled = !_aimToggled; }
            else _aimToggled = false;
            bool want = _scriptAim ?? (AimToggle ? _aimToggled : held);
            // No aiming while reloading / using something, right after switching, or with the muzzle up against a wall.
            bool allowed = aimable && _busy == Busy.None && Time.time - _equipTime > EquipDelay + 0.1f && (_vm == null || _vm.WallBlend < 0.45f);
            if (!aimable || _busy != Busy.None) _aimToggled = false;
            IsAiming = want && allowed;

            float aimTime = w != null ? Mathf.Max(0.05f, w.aimTime) : 0.2f;
            AimBlend = Mathf.MoveTowards(AimBlend, IsAiming ? 1f : 0f, dt / aimTime * (IsAiming ? 1f : 1.5f));
            float eased = Mathf.SmoothStep(0f, 1f, AimBlend);
            bool scoped = w != null && w.Aimable && CurrentSight == SightType.Scope;

            // Zoom (true magnification: the tangent of the half-angle shrinks) and the scope view.
            float zoomTo = w != null && w.Aimable ? EffectiveZoom(w) : 1f;
            float zoomBlend = scoped ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 0.95f, AimBlend)) : eased;
            Zoom = Mathf.Lerp(1f, zoomTo, zoomBlend);
            ScopeAmount = scoped ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 0.96f, AimBlend)) : 0f;
            ApplyFov();
            if (_vm != null)
            {
                _vm.Aim = AimBlend;
                _vm.ScopeView = ScopeAmount > 0.55f;
            }

            // Movement while aiming; Shift holds your breath behind a scope instead of sprinting.
            if (_pc != null)
            {
                _pc.aimMoveMultiplier = w != null && w.Aimable ? Mathf.Lerp(1f, w.aimMoveSpeed, eased) : 1f;
                _pc.sprintBlocked = AimBlend > 0.05f || IsAiming;
                _pc.lookZoomScale = Zoom > 1.001f ? Mathf.Lerp(1f, AimSensitivity, zoomBlend) / Zoom : 1f;
            }

            // Breath: hold for a few seconds to steady the scope, then you need to recover.
            HoldingBreath = ScopeAmount > 0.5f && shift && !_breathOut && _breath > 0f;
            if (HoldingBreath) _breath = Mathf.Max(0f, _breath - dt / Mathf.Max(0.5f, breathHoldTime));
            else _breath = Mathf.Min(1f, _breath + dt / 3.5f);
            if (_breath <= 0f) _breathOut = true;
            else if (_breathOut && _breath > 0.4f) _breathOut = false;
            if (ScopeAmount > 0.01f)
            {
                float moving = _pc != null ? Mathf.Clamp01(Vector3.ProjectOnPlane(_pc.MoveVelocity, Vector3.up).magnitude / 3f) : 0f;
                float amp = (HoldingBreath ? 0.12f : _breathOut ? 2.6f : 1f) * scopeSway * (1f + moving * 2.5f);
                _swayT += dt * (_breathOut ? 1.5f : 1f);
                var target = new Vector2(Mathf.Sin(_swayT * 0.83f) * amp, Mathf.Sin(_swayT * 1.66f + 0.6f) * amp * 0.55f);
                _scopeSway = Vector2.Lerp(_scopeSway, target, dt * 6f);
            }
            else _scopeSway = Vector2.zero;

            // Spread: moving / jumping opens it, sustained fire blooms it, aiming tightens it.
            _bloom = Mathf.MoveTowards(_bloom, 0f, dt * (w != null ? w.spread * 2.2f + 1.5f : 4f));
            if (w != null && !w.melee)
            {
                float move = 1f;
                if (_pc != null && !inCar)
                {
                    move += Mathf.Clamp01(Vector3.ProjectOnPlane(_pc.MoveVelocity, Vector3.up).magnitude / 6f) * 1.2f;
                    if (!_pc.IsGrounded) move += 1.5f;
                }
                else if (inCar && _driver.Vehicle != null) move += Mathf.Clamp01(_driver.Vehicle.Speed / 25f) * 0.9f;
                float hip = w.spread * move + _bloom;
                float ads = w.spread * (w.Aimable ? w.aimSpread : 1f) * (1f + (move - 1f) * 0.35f) + _bloom * 0.35f;
                CurrentSpread = Mathf.Lerp(hip, ads, eased);
            }
            else CurrentSpread = 0f;

            // The HUD's weapon crosshair (or the sights) replace the interaction dot.
            CityInteractor.HideDot = (w != null && !w.melee) || AimBlend > 0.05f;
        }

        float EffectiveZoom(WeaponDefinition w)
        {
            // A gun without a rail can't take the optic, so it zooms like iron sights.
            if (w.aimZoom > 0.01f) return Mathf.Max(1f, w.aimZoom);
            return WeaponDefinition.DefaultZoom(CurrentSight);
        }

        void ApplyFov()
        {
            var cam = aimCamera;
            if (cam == null) return;
            if (!_fovOwned) _baseFov = cam.fieldOfView;
            else if (Mathf.Abs(cam.fieldOfView - _lastSetFov) > 0.01f) _baseFov = cam.fieldOfView;   // Options changed it meanwhile
            if (Zoom <= 1.0001f)
            {
                if (_fovOwned) { cam.fieldOfView = _baseFov; _fovOwned = false; }
                return;
            }
            float half = Mathf.Atan(Mathf.Tan(_baseFov * 0.5f * Mathf.Deg2Rad) / Zoom) * Mathf.Rad2Deg;
            _lastSetFov = cam.fieldOfView = Mathf.Clamp(half * 2f, 1f, 179f);
            _fovOwned = true;
        }

        void ResetAim()
        {
            AimBlend = 0f;
            IsAiming = false;
            _aimToggled = false;
            Zoom = 1f;
            ScopeAmount = 0f;
            _scopeSway = Vector2.zero;
            ApplyFov();
            if (_vm != null) { _vm.Aim = 0f; _vm.ScopeView = false; }
            if (_pc != null)
            {
                _pc.aimMoveMultiplier = 1f;
                _pc.sprintBlocked = false;
                _pc.lookZoomScale = 1f;
            }
            CityInteractor.HideDot = false;
        }

        // ------------------------------------------------------------------ public actions (input-agnostic)

        bool CanAct => (_health == null || _health.IsAlive) && aimCamera != null && _inv != null && _inv.Hotbar != null
                       && (_driver == null || !_driver.InVehicle || _driver.IsPassenger);

        /// <summary>
        /// Primary action for the selected hotbar item: fire / swing a weapon, start using a consumable, equip a
        /// backpack. Call every frame with the button state (automatic weapons fire while <paramref name="held"/>).
        /// </summary>
        public void UsePrimary(bool pressedThisFrame, bool held)
        {
            if (!CanAct) return;
            var stack = _inv.SelectedStack;
            if (stack == null) return;
            switch (stack.Item)
            {
                case WeaponDefinition w:
                    bool trigger = w.automatic ? held : pressedThisFrame;
                    if (trigger && _busy == Busy.None && Time.time >= _nextFire) Fire(stack, w);
                    break;
                case ConsumableDefinition c:
                    if (pressedThisFrame && _busy == Busy.None) StartUse(c);
                    break;
                case BackpackDefinition:
                    if (pressedThisFrame) _inv.TryEquip(_inv.Hotbar, _inv.SelectedIndex);
                    break;
                case UsableItemDefinition u:
                    if (pressedThisFrame && _busy == Busy.None)
                    {
                        if (!u.CanUse(_inv, out string why))
                        {
                            if (!string.IsNullOrEmpty(why) && Time.time > _toastCooldown) { HUDMessages.Show(why, HUDTheme.TextDim); _toastCooldown = Time.time + 1f; }
                        }
                        else if (u.UseTime > 0f)
                        {
                            _busy = Busy.Use;
                            _busyStart = Time.time;
                            _busyEnd = Time.time + u.UseTime;
                        }
                        else u.Use(_inv, stack);
                    }
                    break;
            }
        }

        /// <summary>Reloads the selected weapon from ammo anywhere in the inventory (backpacks included).</summary>
        public bool Reload()
        {
            if (!CanAct) return false;
            var s = _inv.SelectedStack;
            return s?.Item is WeaponDefinition w && TryReload(s, w, true);
        }

        /// <summary>Throws the selected hotbar item (one, or the whole stack) on the ground.</summary>
        public void DropSelected(bool wholeStack)
        {
            if (!CanAct || (_driver != null && _driver.InVehicle)) return;
            var s = _inv.SelectedStack;
            if (s == null) return;
            CancelBusy();
            _inv.Drop(_inv.Hotbar, _inv.SelectedIndex, wholeStack ? s.Count : 1);
        }

        // ------------------------------------------------------------------ weapons

        void Fire(ItemStack s, WeaponDefinition w)
        {
            _nextFire = Time.time + 1f / Mathf.Max(0.05f, w.fireRate);
            var cam = aimCamera.transform;

            if (w.melee)
            {
                HUDAudio.Play(HUDAudio.Swing, 0.9f, UnityEngine.Random.Range(0.9f, 1.1f));
                if (_vm != null) _vm.Swing();
                if (CastIgnoringSelf(cam.position, cam.forward, 0.25f, w.range, out var hit))
                    ApplyHit(hit, cam.forward, w.damage * damageMultiplier * meleeDamageMultiplier, w.impactForce, w.muzzleColor, melee: true);
                Fired?.Invoke();
                return;
            }

            if (w.UsesMagazine && s.Magazine <= 0)
            {
                HUDAudio.Play(HUDAudio.DryFire);
                if (!TryReload(s, w, false) && Time.time > _toastCooldown)
                {
                    HUDMessages.Show("Out of ammo", HUDTheme.Hot);
                    _toastCooldown = Time.time + 1.5f;
                }
                _nextFire = Time.time + 0.25f;
                return;
            }

            if (w.UsesMagazine) { s.Magazine--; _inv.Hotbar.MarkChanged(); }
            HUDAudio.Play(w.pellets > 1 ? HUDAudio.Shotgun : HUDAudio.Shot, 0.55f, UnityEngine.Random.Range(0.94f, 1.06f) * (w.pellets > 1 ? 1f : 1.1f));
            float aim = Mathf.SmoothStep(0f, 1f, AimBlend);
            if (_vm != null) _vm.Kick((w.pellets > 1 ? 1.6f : 1f) * Mathf.Lerp(1f, 0.7f, aim), w.muzzleColor);
            var muzzle = _vm != null && ScopeAmount < 0.5f ? _vm.MuzzlePosition : cam.position + cam.forward * 0.5f - cam.up * 0.15f;

            float spread = CurrentSpread;
            bool anyHit = false, anyKill = false;
            for (int p = 0; p < w.pellets; p++)
            {
                var dir = Spread(cam, spread);
                Vector3 end;
                if (CastIgnoringSelf(cam.position, dir, 0f, w.range, out var hit))
                {
                    end = hit.point;
                    // Range falloff: shotgun pellets and SMG rounds lose damage with distance (rifles barely, snipers not at all).
                    var r = ApplyHit(hit, dir, w.damage * w.DamageAt(hit.distance) * damageMultiplier, w.impactForce / w.pellets, w.muzzleColor, notify: false);
                    anyHit |= r.hit;
                    anyKill |= r.killed;
                }
                else end = cam.position + dir * w.range;
                Tracer(muzzle, end, w.muzzleColor);
            }
            if (anyHit) HitConfirmed?.Invoke(anyKill);
            Fired?.Invoke();

            // Recoil (less down the sights), and spread bloom for sustained fire.
            float kick = w.recoil * Mathf.Lerp(1f, w.Aimable ? w.aimRecoil : 1f, aim);
            if (_pc != null && kick > 0f) _pc.AddRecoil(kick, UnityEngine.Random.Range(-0.4f, 0.4f) * kick);
            _bloom = Mathf.Min(_bloom + w.spread * 0.45f + 0.12f, w.spread * 2.5f + 1.5f);

            if (w.UsesMagazine && s.Magazine == 0) TryReload(s, w, false);   // auto-reload when empty
        }

        static readonly RaycastHit[] CastBuffer = new RaycastHit[24];

        /// <summary>
        /// Nearest hit along a ray (radius 0) or sphere sweep that isn't the player: aiming steeply down, the camera ray
        /// can clip the player's own CharacterController, which would swallow the shot. Riding in a car, its own body
        /// doesn't stop your shots either.
        /// </summary>
        bool CastIgnoringSelf(Vector3 origin, Vector3 dir, float radius, float range, out RaycastHit hit)
        {
            int n = radius > 0f
                ? Physics.SphereCastNonAlloc(origin, radius, dir, CastBuffer, range, hitMask, QueryTriggerInteraction.Ignore)
                : Physics.RaycastNonAlloc(origin, dir, CastBuffer, range, hitMask, QueryTriggerInteraction.Ignore);
            var car = _driver != null && _driver.InVehicle && _driver.Vehicle != null ? _driver.Vehicle.transform : null;
            hit = default;
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                var h = CastBuffer[i];
                if (h.collider == null || h.collider.transform.IsChildOf(transform)) continue;
                if (car != null && h.collider.transform.IsChildOf(car)) continue;
                if (radius > 0f && h.distance <= 0f) continue;   // starts overlapping (a single SphereCast ignores these too)
                if (h.distance < best) { best = h.distance; hit = h; found = true; }
            }
            if (found)
            {
                PreferHitbox(n, best, ref hit);
                if (radius <= 0f) PreferSheltered(n, ref hit);   // bullets only: a punch doesn't go through a car window
            }
            return found;
        }

        /// <summary>How far past a shelter's surface (a car's window or door) a zone inside it can still take the shot.</summary>
        const float ShelterDepth = 3.5f;

        /// <summary>
        /// The ray hit a car (or anything else that shelters <see cref="IShelteredHitbox"/> zones) and goes on through a
        /// zone inside it, a driver at the wheel: the shot counts there.
        /// </summary>
        void PreferSheltered(int n, ref RaycastHit hit)
        {
            var first = hit.collider;
            if (first == null || first.GetComponent<IShelteredHitbox>() != null) return;
            float limit = hit.distance + ShelterDepth, bestZone = float.MaxValue;
            int pick = -1;
            for (int i = 0; i < n; i++)
            {
                var h = CastBuffer[i];
                if (h.collider == null || h.distance < hit.distance || h.distance > limit || h.distance >= bestZone) continue;
                var zone = h.collider.GetComponent<IShelteredHitbox>();
                var shelter = zone != null ? zone.Shelter : null;
                if (shelter == null || !first.transform.IsChildOf(shelter)) continue;
                bestZone = h.distance;
                pick = i;
            }
            if (pick >= 0) hit = CastBuffer[pick];
        }

        /// <summary>Range behind the first hit a preferred zone of the same target (a head inside a body capsule) still wins.</summary>
        const float PreferredHitboxDepth = 1.5f;

        /// <summary>
        /// The ray hit a target's body first but goes on through a preferred zone of the same target (its head, see
        /// <see cref="IPreferredHitbox"/>): the shot counts there.
        /// </summary>
        void PreferHitbox(int n, float best, ref RaycastHit hit)
        {
            if (hit.collider.GetComponent<IPreferredHitbox>() != null) return;
            var owner = hit.collider.GetComponentInParent<IDamageable>();
            if (owner == null) return;
            float bestZone = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = CastBuffer[i];
                if (h.collider == null || h.distance <= 0f || h.distance > best + PreferredHitboxDepth || h.distance >= bestZone) continue;
                if (h.collider.GetComponent<IPreferredHitbox>() == null) continue;
                if (!ReferenceEquals(h.collider.GetComponentInParent<IDamageable>(), owner)) continue;
                bestZone = h.distance;
                hit = h;
            }
        }

        static Vector3 Spread(Transform cam, float degrees)
        {
            if (degrees <= 0f) return cam.forward;
            var r = UnityEngine.Random.insideUnitCircle * Mathf.Tan(degrees * Mathf.Deg2Rad);
            return (cam.forward + cam.right * r.x + cam.up * r.y).normalized;
        }

        (bool hit, bool killed) ApplyHit(RaycastHit hit, Vector3 dir, float damage, float force, Color color, bool notify = true, bool melee = false)
        {
            Spark(hit.point + hit.normal * 0.02f, color);
            if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
                hit.rigidbody.AddForceAtPosition(dir * force, hit.point, ForceMode.Impulse);
            var target = hit.collider.GetComponentInParent<IDamageable>();
            if (target == null || !target.IsAlive || ReferenceEquals(target, _health)) return (false, false);
            target.TakeDamage(damage, hit.point, dir);
            bool killed = !target.IsAlive;
            if (notify) HitConfirmed?.Invoke(killed);
            try { DamageDealt?.Invoke(target, damage, killed, melee); }
            catch (Exception e) { Debug.LogException(e); }
            return (true, killed);
        }

        bool TryReload(ItemStack s, WeaponDefinition w, bool manual)
        {
            if (!w.UsesMagazine || _busy == Busy.Reload || s.Magazine >= w.magazineSize) return false;
            if (w.UsesAmmoItem && _inv.Count(w.ammo) <= 0)
            {
                if (manual) { HUDAudio.Play(HUDAudio.Deny); HUDMessages.Show("No " + w.ammo.DisplayName, HUDTheme.Hot); }
                return false;
            }
            _busy = Busy.Reload;
            _busyStart = Time.time;
            _busyEnd = Time.time + Mathf.Max(0.05f, w.reloadTime / Mathf.Max(0.1f, reloadSpeedMultiplier));
            HUDAudio.Play(HUDAudio.Reload, 0.8f);
            return true;
        }

        // ------------------------------------------------------------------ consumables

        void StartUse(ConsumableDefinition c)
        {
            if (_health != null && c.healAmount > 0f && _health.Current >= _health.Max - 0.01f)
            {
                if (Time.time > _toastCooldown) { HUDMessages.Show("Health is full", HUDTheme.TextDim); _toastCooldown = Time.time + 1f; }
                return;
            }
            _busy = Busy.Use;
            _busyStart = Time.time;
            _busyEnd = Time.time + c.useTime;
        }

        void TickBusy(ItemStack s)
        {
            ReloadProgress = UseProgress = -1f;
            if (_busy == Busy.None) return;
            if (s == null || s != _current) { CancelBusy(); return; }
            float p = Mathf.Clamp01((Time.time - _busyStart) / Mathf.Max(0.0001f, _busyEnd - _busyStart));
            if (_busy == Busy.Reload) ReloadProgress = p; else UseProgress = p;
            if (Time.time < _busyEnd) return;

            var busy = _busy;
            _busy = Busy.None;
            ReloadProgress = UseProgress = -1f;
            if (busy == Busy.Reload && s.Item is WeaponDefinition w)
            {
                int need = w.magazineSize - s.Magazine;
                int got = w.UsesAmmoItem ? _inv.Consume(w.ammo, need) : need;
                s.Magazine += got;
                _inv.Hotbar.MarkChanged();
                HUDAudio.Play(HUDAudio.UIClick, 0.8f, 0.7f);
            }
            else if (busy == Busy.Use && s.Item is ConsumableDefinition c)
            {
                float healed = _health != null ? _health.Heal(c.healAmount) : 0f;
                HUDAudio.Play(HUDAudio.HealSound);
                HUDMessages.Show($"+{healed:0} HP", HUDTheme.Heal);
                s.Count--;
                if (s.Count <= 0) _inv.Hotbar.Set(_inv.SelectedIndex, null);
                else _inv.Hotbar.MarkChanged();
            }
            else if (busy == Busy.Use && s.Item is UsableItemDefinition u)
            {
                try { u.Use(_inv, s); }
                catch (System.Exception e) { Debug.LogException(e); }
            }
        }

        void CancelBusy()
        {
            _busy = Busy.None;
            ReloadProgress = UseProgress = -1f;
        }

        // ------------------------------------------------------------------ effects

        void Tracer(Vector3 from, Vector3 to, Color color)
        {
            TracerDrawn?.Invoke(from, to, color);
            LineRenderer line = null;
            for (int i = 0; i < _tracers.Count; i++)
                if (!_tracers[i].line.enabled) { line = _tracers[i].line; _tracers.RemoveAt(i); break; }
            if (line == null)
            {
                if (_tracerMat == null) _tracerMat = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave };
                var go = new GameObject("Tracer") { hideFlags = HideFlags.DontSave };
                line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = _tracerMat;
                line.positionCount = 2;
                line.useWorldSpace = true;
                line.numCapVertices = 2;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
            }
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.startWidth = 0.025f;
            line.endWidth = 0.008f;
            line.startColor = Color.white.WithAlpha(0.9f);
            line.endColor = color.WithAlpha(0.6f);
            line.enabled = true;
            _tracers.Add((line, 0f));
        }

        void Spark(Vector3 at, Color color)
        {
            Transform tf = null;
            for (int i = 0; i < _sparks.Count; i++)
                if (!_sparks[i].tf.gameObject.activeSelf) { tf = _sparks[i].tf; _sparks.RemoveAt(i); break; }
            if (tf == null)
            {
                if (_sparkMat == null) _sparkMat = ItemPickup.MakeMat(Color.white, new Color(6f, 5f, 4f), 0f, 0f);
                var go = new GameObject("Impact") { hideFlags = HideFlags.DontSave };
                go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _sparkMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tf = go.transform;
            }
            tf.position = at;
            tf.localScale = Vector3.one * 0.09f;
            tf.gameObject.SetActive(true);
            _sparks.Add((tf, 0f));
        }

        void TickEffects()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < _tracers.Count; i++)
            {
                var (line, t) = _tracers[i];
                if (line == null || !line.enabled) continue;
                t += dt;
                float a = 1f - t / 0.07f;
                if (a <= 0f) { line.enabled = false; continue; }
                line.startColor = line.startColor.WithAlpha(0.9f * a);
                line.endColor = line.endColor.WithAlpha(0.6f * a);
                _tracers[i] = (line, t);
            }
            for (int i = 0; i < _sparks.Count; i++)
            {
                var (tf, t) = _sparks[i];
                if (tf == null || !tf.gameObject.activeSelf) continue;
                t += dt;
                float k = 1f - t / 0.14f;
                if (k <= 0f) { tf.gameObject.SetActive(false); continue; }
                tf.localScale = Vector3.one * 0.09f * k;
                _sparks[i] = (tf, t);
            }
        }

        void OnDestroy()
        {
            foreach (var (line, _) in _tracers) if (line != null) Destroy(line.gameObject);
            foreach (var (tf, _) in _sparks) if (tf != null) Destroy(tf.gameObject);
        }
    }
}
