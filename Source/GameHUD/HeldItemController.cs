using System;
using System.Collections.Generic;
using CyberpunkCity;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace GameHUD;

[DisallowMultipleComponent]
public class HeldItemController : MonoBehaviour
{
	private enum Busy
	{
		None,
		Reload,
		Use
	}

	[Tooltip("Aiming camera. Defaults to the CityPlayerController camera, then any child camera, then Camera.main.")]
	public Camera aimCamera;

	public LayerMask hitMask = -1;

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

	public static bool AimToggle;

	public static float AimSensitivity = 1f;

	private GameObject _armsModel;

	private float _armsHeight = 1.7f;

	private float _armsYaw;

	private PlayerInventory _inv;

	private PlayerHealth _health;

	private CityPlayerController _pc;

	private CityPlayerDriver _driver;

	private CityInteractor _interactor;

	private WeaponViewmodel _vm;

	private ItemStack _current;

	private Busy _busy;

	private float _busyStart;

	private float _busyEnd;

	private float _nextFire;

	private float _toastCooldown;

	private float _equipTime;

	private bool _wasLocked;

	private bool _triggerBlocked;

	private bool _aimToggled;

	private float _bloom;

	private float _baseFov = 70f;

	private float _lastSetFov;

	private float _breath = 1f;

	private float _swayT;

	private bool _fovOwned;

	private bool _breathOut;

	private Vector2 _scopeSway;

	private const float EquipDelay = 0.15f;

	private readonly Dictionary<ItemStack, float> _cooldowns = new Dictionary<ItemStack, float>();

	private readonly List<(LineRenderer line, float t)> _tracers = new List<(LineRenderer, float)>();

	private readonly List<(Transform tf, float t)> _sparks = new List<(Transform, float)>();

	private static Material _tracerMat;

	private static Material _sparkMat;

	private bool? _scriptAim;

	private static readonly RaycastHit[] CastBuffer = new RaycastHit[24];

	private const float ShelterDepth = 3.5f;

	private const float PreferredHitboxDepth = 1.5f;

	public WeaponViewmodel Viewmodel => _vm;

	public float ReloadProgress { get; private set; } = -1f;

	public float UseProgress { get; private set; } = -1f;

	public bool HoldingWeapon
	{
		get
		{
			if (_inv != null)
			{
				return _inv.SelectedStack?.Item is WeaponDefinition;
			}
			return false;
		}
	}

	public WeaponDefinition CurrentWeapon
	{
		get
		{
			if (!(_inv != null))
			{
				return null;
			}
			return _inv.SelectedStack?.Item as WeaponDefinition;
		}
	}

	public float AimBlend { get; private set; }

	public bool IsAiming { get; private set; }

	public float CurrentSpread { get; private set; }

	public float Zoom { get; private set; } = 1f;

	public float ScopeAmount { get; private set; }

	public bool HoldingBreath { get; private set; }

	public float Breath => _breath;

	public bool BreathExhausted => _breathOut;

	public SightType CurrentSight
	{
		get
		{
			if (!(_vm != null) || _vm.Item == null)
			{
				if (!(CurrentWeapon != null))
				{
					return SightType.IronSights;
				}
				return CurrentWeapon.sight;
			}
			return _vm.Item.Sight;
		}
	}

	private bool CanAct
	{
		get
		{
			if ((_health == null || _health.IsAlive) && aimCamera != null && _inv != null && _inv.Hotbar != null)
			{
				if (!(_driver == null) && _driver.InVehicle)
				{
					return _driver.IsPassenger;
				}
				return true;
			}
			return false;
		}
	}

	public event Action<IDamageable, float, bool, bool> DamageDealt;

	public event Action<bool> HitConfirmed;

	public event Action Fired;

	public static event Action<Vector3, Vector3, Color> TracerDrawn;

	public void SetArmsModel(GameObject characterModel, float height, float modelYaw = 0f)
	{
		_armsModel = characterModel;
		_armsHeight = height;
		_armsYaw = modelYaw;
		if (_vm != null)
		{
			_vm.SetArms(_armsModel, _armsHeight, _armsYaw);
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		HeldItemController.TracerDrawn = null;
	}

	private void Awake()
	{
		_inv = GetComponent<PlayerInventory>();
		_health = GetComponent<PlayerHealth>();
		_pc = GetComponent<CityPlayerController>();
		_driver = GetComponent<CityPlayerDriver>();
	}

	private void Start()
	{
		ResolveCamera();
	}

	private void OnDisable()
	{
		CancelBusy();
		foreach (var tracer in _tracers)
		{
			LineRenderer item = tracer.line;
			if (item != null)
			{
				item.enabled = false;
			}
		}
		foreach (var spark in _sparks)
		{
			Transform item2 = spark.tf;
			if (item2 != null)
			{
				item2.gameObject.SetActive(value: false);
			}
		}
		ResetAim();
	}

	private void ResolveCamera()
	{
		if (aimCamera == null)
		{
			if (_pc == null)
			{
				_pc = GetComponent<CityPlayerController>();
			}
			if (_pc != null && _pc.playerCamera != null)
			{
				aimCamera = _pc.playerCamera;
			}
			else
			{
				aimCamera = GetComponentInChildren<Camera>();
			}
			if (aimCamera == null)
			{
				aimCamera = Camera.main;
			}
		}
		if (!(aimCamera == null))
		{
			_interactor = aimCamera.GetComponent<CityInteractor>();
			if (showViewmodel && _vm == null)
			{
				GameObject gameObject = new GameObject("Viewmodel");
				gameObject.transform.SetParent(aimCamera.transform, worldPositionStays: false);
				_vm = gameObject.AddComponent<WeaponViewmodel>();
				_vm.SetArms(_armsModel, _armsHeight, _armsYaw);
			}
		}
	}

	private void Update()
	{
		if (_inv == null || _inv.Hotbar == null)
		{
			return;
		}
		if (aimCamera == null)
		{
			ResolveCamera();
		}
		if (_pc == null)
		{
			_pc = GetComponent<CityPlayerController>();
		}
		if (_driver == null)
		{
			_driver = GetComponent<CityPlayerDriver>();
		}
		ItemStack selectedStack = _inv.SelectedStack;
		if (selectedStack != _current)
		{
			if (_current != null && _nextFire > Time.time)
			{
				_cooldowns[_current] = _nextFire;
			}
			CancelBusy();
			_current = selectedStack;
			float value;
			float b = ((selectedStack != null && _cooldowns.TryGetValue(selectedStack, out value)) ? value : 0f);
			_nextFire = Mathf.Max(Time.time + 0.15f, b);
			_equipTime = Time.time;
			_aimToggled = false;
			AimBlend = 0f;
			_bloom = 0f;
			if (_cooldowns.Count > 16)
			{
				_cooldowns.Clear();
			}
		}
		bool flag = _health == null || _health.IsAlive;
		bool flag2 = _driver != null && _driver.InVehicle && !_driver.IsPassenger;
		bool flag3 = _driver != null && _driver.InVehicle;
		if (!flag || flag2)
		{
			CancelBusy();
		}
		if (_vm != null)
		{
			_vm.Show((!flag || flag2) ? null : selectedStack?.Item);
			_vm.IgnoreRoot = (flag3 ? _driver.Vehicle.transform : null);
			_vm.BobSpeed = (flag3 ? 0f : ((_pc != null) ? Vector3.ProjectOnPlane(_pc.MoveVelocity, Vector3.up).magnitude : (-1f)));
		}
		TickBusy(selectedStack);
		TickEffects();
		bool flag4 = Cursor.lockState == CursorLockMode.Locked && !CityPlayerController.UIWantsCursor;
		bool num = flag && !flag2 && flag4 && _wasLocked && aimCamera != null;
		_wasLocked = flag4;
		if (_vm != null)
		{
			_vm.ReloadBlend = ((ReloadProgress >= 0f) ? Mathf.Sin(ReloadProgress * MathF.PI) : 0f);
			_vm.UseBlend = ((UseProgress >= 0f) ? Mathf.Clamp01(UseProgress * 3f) : 0f);
			_vm.ReloadProgress = ReloadProgress;
			_vm.UseProgress = UseProgress;
		}
		bool held = false;
		bool pressed = false;
		bool shift = false;
		Keyboard current = Keyboard.current;
		Mouse current2 = Mouse.current;
		if (num && current2 != null)
		{
			held = Keybinds.Held(GameAction.Aim);
			pressed = Keybinds.Down(GameAction.Aim);
		}
		if (num && current != null && !CityPlayerController.UIWantsKeyboard)
		{
			shift = Keybinds.Held(GameAction.Sprint);
		}
		TickAim(canAct: num || (_scriptAim.HasValue && flag && !flag2 && aimCamera != null), w: selectedStack?.Item as WeaponDefinition, held: held, pressed: pressed, shift: shift, inCar: flag3);
		if (!num || current == null || current2 == null)
		{
			return;
		}
		if (Keybinds.Down(GameAction.DropItem) && !flag3)
		{
			DropSelected(current.ctrlKey.isPressed);
			return;
		}
		if (Keybinds.Down(GameAction.Reload))
		{
			Reload();
		}
		bool flag5 = Keybinds.Down(GameAction.Fire);
		bool flag6 = Keybinds.Held(GameAction.Fire);
		if (flag5)
		{
			_triggerBlocked = AimBlend < 0.5f && _interactor != null && _interactor.isActiveAndEnabled && _interactor.Hovered != null && Keybinds.Down(GameAction.Interact);
		}
		if (!flag6)
		{
			_triggerBlocked = false;
		}
		if (!_triggerBlocked)
		{
			UsePrimary(flag5, flag6);
		}
	}

	private void LateUpdate()
	{
		if (aimCamera != null && ScopeAmount > 0.01f && (_driver == null || !_driver.InVehicle))
		{
			aimCamera.transform.localRotation *= Quaternion.Euler(_scopeSway.y * ScopeAmount, _scopeSway.x * ScopeAmount, 0f);
		}
	}

	public void SetAiming(bool? on)
	{
		_scriptAim = on;
	}

	private void TickAim(WeaponDefinition w, bool canAct, bool held, bool pressed, bool shift, bool inCar)
	{
		float deltaTime = Time.deltaTime;
		bool num = w != null && w.Aimable && canAct;
		if (AimToggle)
		{
			if (pressed)
			{
				_aimToggled = !_aimToggled;
			}
		}
		else
		{
			_aimToggled = false;
		}
		bool flag = _scriptAim ?? (AimToggle ? _aimToggled : held);
		bool flag2 = num && _busy == Busy.None && Time.time - _equipTime > 0.25f && (_vm == null || _vm.WallBlend < 0.45f);
		if (!num || _busy != Busy.None)
		{
			_aimToggled = false;
		}
		IsAiming = flag && flag2;
		float num2 = ((w != null) ? Mathf.Max(0.05f, w.aimTime) : 0.2f);
		AimBlend = Mathf.MoveTowards(AimBlend, IsAiming ? 1f : 0f, deltaTime / num2 * (IsAiming ? 1f : 1.5f));
		float num3 = Mathf.SmoothStep(0f, 1f, AimBlend);
		bool flag3 = w != null && w.Aimable && CurrentSight == SightType.Scope;
		float b = ((w != null && w.Aimable) ? EffectiveZoom(w) : 1f);
		float t = (flag3 ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 0.95f, AimBlend)) : num3);
		Zoom = Mathf.Lerp(1f, b, t);
		ScopeAmount = (flag3 ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 0.96f, AimBlend)) : 0f);
		ApplyFov();
		if (_vm != null)
		{
			_vm.Aim = AimBlend;
			_vm.ScopeView = ScopeAmount > 0.55f;
		}
		if (_pc != null)
		{
			_pc.aimMoveMultiplier = ((w != null && w.Aimable) ? Mathf.Lerp(1f, w.aimMoveSpeed, num3) : 1f);
			_pc.sprintBlocked = AimBlend > 0.05f || IsAiming;
			_pc.lookZoomScale = ((Zoom > 1.001f) ? (Mathf.Lerp(1f, AimSensitivity, t) / Zoom) : 1f);
		}
		HoldingBreath = ScopeAmount > 0.5f && shift && !_breathOut && _breath > 0f;
		if (HoldingBreath)
		{
			_breath = Mathf.Max(0f, _breath - deltaTime / Mathf.Max(0.5f, breathHoldTime));
		}
		else
		{
			_breath = Mathf.Min(1f, _breath + deltaTime / 3.5f);
		}
		if (_breath <= 0f)
		{
			_breathOut = true;
		}
		else if (_breathOut && _breath > 0.4f)
		{
			_breathOut = false;
		}
		if (ScopeAmount > 0.01f)
		{
			float num4 = ((_pc != null) ? Mathf.Clamp01(Vector3.ProjectOnPlane(_pc.MoveVelocity, Vector3.up).magnitude / 3f) : 0f);
			float num5 = (HoldingBreath ? 0.12f : (_breathOut ? 2.6f : 1f)) * scopeSway * (1f + num4 * 2.5f);
			_swayT += deltaTime * (_breathOut ? 1.5f : 1f);
			_scopeSway = Vector2.Lerp(b: new Vector2(Mathf.Sin(_swayT * 0.83f) * num5, Mathf.Sin(_swayT * 1.66f + 0.6f) * num5 * 0.55f), a: _scopeSway, t: deltaTime * 6f);
		}
		else
		{
			_scopeSway = Vector2.zero;
		}
		_bloom = Mathf.MoveTowards(_bloom, 0f, deltaTime * ((w != null) ? (w.spread * 2.2f + 1.5f) : 4f));
		if (w != null && !w.melee)
		{
			float num6 = 1f;
			if (_pc != null && !inCar)
			{
				num6 += Mathf.Clamp01(Vector3.ProjectOnPlane(_pc.MoveVelocity, Vector3.up).magnitude / 6f) * 1.2f;
				if (!_pc.IsGrounded)
				{
					num6 += 1.5f;
				}
			}
			else if (inCar && _driver.Vehicle != null)
			{
				num6 += Mathf.Clamp01(_driver.Vehicle.Speed / 25f) * 0.9f;
			}
			float a = w.spread * num6 + _bloom;
			float b2 = w.spread * (w.Aimable ? w.aimSpread : 1f) * (1f + (num6 - 1f) * 0.35f) + _bloom * 0.35f;
			CurrentSpread = Mathf.Lerp(a, b2, num3);
		}
		else
		{
			CurrentSpread = 0f;
		}
		CityInteractor.HideDot = (w != null && !w.melee) || AimBlend > 0.05f;
	}

	private float EffectiveZoom(WeaponDefinition w)
	{
		if (w.aimZoom > 0.01f)
		{
			return Mathf.Max(1f, w.aimZoom);
		}
		return WeaponDefinition.DefaultZoom(CurrentSight);
	}

	private void ApplyFov()
	{
		Camera camera = aimCamera;
		if (camera == null)
		{
			return;
		}
		if (!_fovOwned)
		{
			_baseFov = camera.fieldOfView;
		}
		else if (Mathf.Abs(camera.fieldOfView - _lastSetFov) > 0.01f)
		{
			_baseFov = camera.fieldOfView;
		}
		if (Zoom <= 1.0001f)
		{
			if (_fovOwned)
			{
				camera.fieldOfView = _baseFov;
				_fovOwned = false;
			}
		}
		else
		{
			float num = Mathf.Atan(Mathf.Tan(_baseFov * 0.5f * (MathF.PI / 180f)) / Zoom) * 57.29578f;
			float lastSetFov = (camera.fieldOfView = Mathf.Clamp(num * 2f, 1f, 179f));
			_lastSetFov = lastSetFov;
			_fovOwned = true;
		}
	}

	private void ResetAim()
	{
		AimBlend = 0f;
		IsAiming = false;
		_aimToggled = false;
		Zoom = 1f;
		ScopeAmount = 0f;
		_scopeSway = Vector2.zero;
		ApplyFov();
		if (_vm != null)
		{
			_vm.Aim = 0f;
			_vm.ScopeView = false;
		}
		if (_pc != null)
		{
			_pc.aimMoveMultiplier = 1f;
			_pc.sprintBlocked = false;
			_pc.lookZoomScale = 1f;
		}
		CityInteractor.HideDot = false;
	}

	public void UsePrimary(bool pressedThisFrame, bool held)
	{
		if (!CanAct)
		{
			return;
		}
		ItemStack selectedStack = _inv.SelectedStack;
		if (selectedStack == null)
		{
			return;
		}
		ItemDefinition item = selectedStack.Item;
		if (!(item is WeaponDefinition weaponDefinition))
		{
			if (!(item is ConsumableDefinition c))
			{
				if (!(item is BackpackDefinition))
				{
					if (!(item is UsableItemDefinition usableItemDefinition) || !pressedThisFrame || _busy != Busy.None)
					{
						return;
					}
					if (!usableItemDefinition.CanUse(_inv, out var reason))
					{
						if (!string.IsNullOrEmpty(reason) && Time.time > _toastCooldown)
						{
							HUDMessages.Show(reason, HUDTheme.TextDim);
							_toastCooldown = Time.time + 1f;
						}
					}
					else if (usableItemDefinition.UseTime > 0f)
					{
						_busy = Busy.Use;
						_busyStart = Time.time;
						_busyEnd = Time.time + usableItemDefinition.UseTime;
					}
					else
					{
						usableItemDefinition.Use(_inv, selectedStack);
					}
				}
				else if (pressedThisFrame)
				{
					_inv.TryEquip(_inv.Hotbar, _inv.SelectedIndex);
				}
			}
			else if (pressedThisFrame && _busy == Busy.None)
			{
				StartUse(c);
			}
		}
		else if ((weaponDefinition.automatic ? held : pressedThisFrame) && _busy == Busy.None && Time.time >= _nextFire)
		{
			Fire(selectedStack, weaponDefinition);
		}
	}

	public bool Reload()
	{
		if (!CanAct)
		{
			return false;
		}
		ItemStack selectedStack = _inv.SelectedStack;
		if (selectedStack?.Item is WeaponDefinition w)
		{
			return TryReload(selectedStack, w, manual: true);
		}
		return false;
	}

	public void DropSelected(bool wholeStack)
	{
		if (CanAct && (!(_driver != null) || !_driver.InVehicle))
		{
			ItemStack selectedStack = _inv.SelectedStack;
			if (selectedStack != null)
			{
				CancelBusy();
				_inv.Drop(_inv.Hotbar, _inv.SelectedIndex, (!wholeStack) ? 1 : selectedStack.Count);
			}
		}
	}

	private void Fire(ItemStack s, WeaponDefinition w)
	{
		_nextFire = Time.time + 1f / Mathf.Max(0.05f, w.fireRate);
		Transform transform = aimCamera.transform;
		if (w.melee)
		{
			HUDAudio.Play(HUDAudio.Swing, 0.9f, UnityEngine.Random.Range(0.9f, 1.1f));
			if (_vm != null)
			{
				_vm.Swing();
			}
			if (CastIgnoringSelf(transform.position, transform.forward, 0.25f, w.range, out var hit))
			{
				ApplyHit(hit, transform.forward, w.damage * damageMultiplier * meleeDamageMultiplier, w.impactForce, w.muzzleColor, notify: true, melee: true);
			}
			this.Fired?.Invoke();
			return;
		}
		if (w.UsesMagazine && s.Magazine <= 0)
		{
			HUDAudio.Play(HUDAudio.DryFire);
			if (!TryReload(s, w, manual: false) && Time.time > _toastCooldown)
			{
				HUDMessages.Show("Out of ammo", HUDTheme.Hot);
				_toastCooldown = Time.time + 1.5f;
			}
			_nextFire = Time.time + 0.25f;
			return;
		}
		if (w.UsesMagazine)
		{
			s.Magazine--;
			_inv.Hotbar.MarkChanged();
		}
		HUDAudio.Play((w.pellets > 1) ? HUDAudio.Shotgun : HUDAudio.Shot, 0.55f, UnityEngine.Random.Range(0.94f, 1.06f) * ((w.pellets > 1) ? 1f : 1.1f));
		float t = Mathf.SmoothStep(0f, 1f, AimBlend);
		if (_vm != null)
		{
			_vm.Kick(((w.pellets > 1) ? 1.6f : 1f) * Mathf.Lerp(1f, 0.7f, t), w.muzzleColor);
		}
		Vector3 vector = ((_vm != null && ScopeAmount < 0.5f) ? _vm.MuzzlePosition : (transform.position + transform.forward * 0.5f - transform.up * 0.15f));
		float currentSpread = CurrentSpread;
		bool flag = false;
		bool flag2 = false;
		for (int i = 0; i < w.pellets; i++)
		{
			Vector3 vector2 = Spread(transform, currentSpread);
			Vector3 to;
			if (CastIgnoringSelf(transform.position, vector2, 0f, w.range, out var hit2))
			{
				to = hit2.point;
				(bool, bool) tuple = ApplyHit(hit2, vector2, w.damage * w.DamageAt(hit2.distance) * damageMultiplier, w.impactForce / (float)w.pellets, w.muzzleColor, notify: false);
				flag |= tuple.Item1;
				flag2 |= tuple.Item2;
			}
			else
			{
				to = transform.position + vector2 * w.range;
			}
			Tracer(vector, to, w.muzzleColor);
		}
		if (flag)
		{
			this.HitConfirmed?.Invoke(flag2);
		}
		this.Fired?.Invoke();
		float num = w.recoil * Mathf.Lerp(1f, w.Aimable ? w.aimRecoil : 1f, t);
		if (_pc != null && num > 0f)
		{
			_pc.AddRecoil(num, UnityEngine.Random.Range(-0.4f, 0.4f) * num);
		}
		_bloom = Mathf.Min(_bloom + w.spread * 0.45f + 0.12f, w.spread * 2.5f + 1.5f);
		if (w.UsesMagazine && s.Magazine == 0)
		{
			TryReload(s, w, manual: false);
		}
	}

	private bool CastIgnoringSelf(Vector3 origin, Vector3 dir, float radius, float range, out RaycastHit hit)
	{
		int num = ((radius > 0f) ? Physics.SphereCastNonAlloc(origin, radius, dir, CastBuffer, range, hitMask, QueryTriggerInteraction.Ignore) : Physics.RaycastNonAlloc(origin, dir, CastBuffer, range, hitMask, QueryTriggerInteraction.Ignore));
		Transform transform = ((_driver != null && _driver.InVehicle && _driver.Vehicle != null) ? _driver.Vehicle.transform : null);
		hit = default(RaycastHit);
		float num2 = float.MaxValue;
		bool flag = false;
		for (int i = 0; i < num; i++)
		{
			RaycastHit raycastHit = CastBuffer[i];
			if (!(raycastHit.collider == null) && !raycastHit.collider.transform.IsChildOf(base.transform) && (!(transform != null) || !raycastHit.collider.transform.IsChildOf(transform)) && (!(radius > 0f) || !(raycastHit.distance <= 0f)) && raycastHit.distance < num2)
			{
				num2 = raycastHit.distance;
				hit = raycastHit;
				flag = true;
			}
		}
		if (flag)
		{
			PreferHitbox(num, num2, ref hit);
			if (radius <= 0f)
			{
				PreferSheltered(num, ref hit);
			}
		}
		return flag;
	}

	private void PreferSheltered(int n, ref RaycastHit hit)
	{
		Collider collider = hit.collider;
		if (collider == null || collider.GetComponent<IShelteredHitbox>() != null)
		{
			return;
		}
		float num = hit.distance + 3.5f;
		float num2 = float.MaxValue;
		int num3 = -1;
		for (int i = 0; i < n; i++)
		{
			RaycastHit raycastHit = CastBuffer[i];
			if (!(raycastHit.collider == null) && !(raycastHit.distance < hit.distance) && !(raycastHit.distance > num) && !(raycastHit.distance >= num2))
			{
				Transform transform = raycastHit.collider.GetComponent<IShelteredHitbox>()?.Shelter;
				if (!(transform == null) && collider.transform.IsChildOf(transform))
				{
					num2 = raycastHit.distance;
					num3 = i;
				}
			}
		}
		if (num3 >= 0)
		{
			hit = CastBuffer[num3];
		}
	}

	private void PreferHitbox(int n, float best, ref RaycastHit hit)
	{
		if (hit.collider.GetComponent<IPreferredHitbox>() != null)
		{
			return;
		}
		IDamageable componentInParent = hit.collider.GetComponentInParent<IDamageable>();
		if (componentInParent == null)
		{
			return;
		}
		float num = float.MaxValue;
		for (int i = 0; i < n; i++)
		{
			RaycastHit raycastHit = CastBuffer[i];
			if (!(raycastHit.collider == null) && !(raycastHit.distance <= 0f) && !(raycastHit.distance > best + 1.5f) && !(raycastHit.distance >= num) && raycastHit.collider.GetComponent<IPreferredHitbox>() != null && raycastHit.collider.GetComponentInParent<IDamageable>() == componentInParent)
			{
				num = raycastHit.distance;
				hit = raycastHit;
			}
		}
	}

	private static Vector3 Spread(Transform cam, float degrees)
	{
		if (degrees <= 0f)
		{
			return cam.forward;
		}
		Vector2 vector = UnityEngine.Random.insideUnitCircle * Mathf.Tan(degrees * (MathF.PI / 180f));
		return (cam.forward + cam.right * vector.x + cam.up * vector.y).normalized;
	}

	private (bool hit, bool killed) ApplyHit(RaycastHit hit, Vector3 dir, float damage, float force, Color color, bool notify = true, bool melee = false)
	{
		Spark(hit.point + hit.normal * 0.02f, color);
		if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
		{
			hit.rigidbody.AddForceAtPosition(dir * force, hit.point, ForceMode.Impulse);
		}
		IDamageable componentInParent = hit.collider.GetComponentInParent<IDamageable>();
		if (componentInParent == null || !componentInParent.IsAlive || componentInParent == _health)
		{
			return (hit: false, killed: false);
		}
		componentInParent.TakeDamage(damage, hit.point, dir);
		bool flag = !componentInParent.IsAlive;
		if (notify)
		{
			this.HitConfirmed?.Invoke(flag);
		}
		try
		{
			this.DamageDealt?.Invoke(componentInParent, damage, flag, melee);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		return (hit: true, killed: flag);
	}

	private bool TryReload(ItemStack s, WeaponDefinition w, bool manual)
	{
		if (!w.UsesMagazine || _busy == Busy.Reload || s.Magazine >= w.magazineSize)
		{
			return false;
		}
		if (w.UsesAmmoItem && _inv.Count(w.ammo) <= 0)
		{
			if (manual)
			{
				HUDAudio.Play(HUDAudio.Deny);
				HUDMessages.Show("No " + w.ammo.DisplayName, HUDTheme.Hot);
			}
			return false;
		}
		_busy = Busy.Reload;
		_busyStart = Time.time;
		_busyEnd = Time.time + Mathf.Max(0.05f, w.reloadTime / Mathf.Max(0.1f, reloadSpeedMultiplier));
		HUDAudio.Play(HUDAudio.Reload, 0.8f);
		return true;
	}

	private void StartUse(ConsumableDefinition c)
	{
		if (_health != null && c.healAmount > 0f && _health.Current >= _health.Max - 0.01f)
		{
			if (Time.time > _toastCooldown)
			{
				HUDMessages.Show("Health is full", HUDTheme.TextDim);
				_toastCooldown = Time.time + 1f;
			}
		}
		else
		{
			_busy = Busy.Use;
			_busyStart = Time.time;
			_busyEnd = Time.time + c.useTime;
		}
	}

	private void TickBusy(ItemStack s)
	{
		float reloadProgress = (UseProgress = -1f);
		ReloadProgress = reloadProgress;
		if (_busy == Busy.None)
		{
			return;
		}
		if (s == null || s != _current)
		{
			CancelBusy();
			return;
		}
		float num2 = Mathf.Clamp01((Time.time - _busyStart) / Mathf.Max(0.0001f, _busyEnd - _busyStart));
		if (_busy == Busy.Reload)
		{
			ReloadProgress = num2;
		}
		else
		{
			UseProgress = num2;
		}
		if (Time.time < _busyEnd)
		{
			return;
		}
		Busy busy = _busy;
		_busy = Busy.None;
		reloadProgress = (UseProgress = -1f);
		ReloadProgress = reloadProgress;
		if (busy == Busy.Reload && s.Item is WeaponDefinition weaponDefinition)
		{
			int num4 = weaponDefinition.magazineSize - s.Magazine;
			int num5 = (weaponDefinition.UsesAmmoItem ? _inv.Consume(weaponDefinition.ammo, num4) : num4);
			s.Magazine += num5;
			_inv.Hotbar.MarkChanged();
			HUDAudio.Play(HUDAudio.UIClick, 0.8f, 0.7f);
		}
		else if (busy == Busy.Use && s.Item is ConsumableDefinition consumableDefinition)
		{
			float num6 = ((_health != null) ? _health.Heal(consumableDefinition.healAmount) : 0f);
			HUDAudio.Play(HUDAudio.HealSound);
			HUDMessages.Show($"+{num6:0} HP", HUDTheme.Heal);
			s.Count--;
			if (s.Count <= 0)
			{
				_inv.Hotbar.Set(_inv.SelectedIndex, null);
			}
			else
			{
				_inv.Hotbar.MarkChanged();
			}
		}
		else if (busy == Busy.Use && s.Item is UsableItemDefinition usableItemDefinition)
		{
			try
			{
				usableItemDefinition.Use(_inv, s);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}
	}

	private void CancelBusy()
	{
		_busy = Busy.None;
		float reloadProgress = (UseProgress = -1f);
		ReloadProgress = reloadProgress;
	}

	private void Tracer(Vector3 from, Vector3 to, Color color)
	{
		HeldItemController.TracerDrawn?.Invoke(from, to, color);
		LineRenderer lineRenderer = null;
		for (int i = 0; i < _tracers.Count; i++)
		{
			if (!_tracers[i].line.enabled)
			{
				lineRenderer = _tracers[i].line;
				_tracers.RemoveAt(i);
				break;
			}
		}
		if (lineRenderer == null)
		{
			if (_tracerMat == null)
			{
				_tracerMat = new Material(Shader.Find("Sprites/Default"))
				{
					hideFlags = HideFlags.DontSave
				};
			}
			lineRenderer = new GameObject("Tracer")
			{
				hideFlags = HideFlags.DontSave
			}.AddComponent<LineRenderer>();
			lineRenderer.sharedMaterial = _tracerMat;
			lineRenderer.positionCount = 2;
			lineRenderer.useWorldSpace = true;
			lineRenderer.numCapVertices = 2;
			lineRenderer.shadowCastingMode = ShadowCastingMode.Off;
			lineRenderer.receiveShadows = false;
		}
		lineRenderer.SetPosition(0, from);
		lineRenderer.SetPosition(1, to);
		lineRenderer.startWidth = 0.025f;
		lineRenderer.endWidth = 0.008f;
		lineRenderer.startColor = Color.white.WithAlpha(0.9f);
		lineRenderer.endColor = color.WithAlpha(0.6f);
		lineRenderer.enabled = true;
		_tracers.Add((lineRenderer, 0f));
	}

	private void Spark(Vector3 at, Color color)
	{
		Transform transform = null;
		for (int i = 0; i < _sparks.Count; i++)
		{
			if (!_sparks[i].tf.gameObject.activeSelf)
			{
				transform = _sparks[i].tf;
				_sparks.RemoveAt(i);
				break;
			}
		}
		if (transform == null)
		{
			if (_sparkMat == null)
			{
				_sparkMat = ItemPickup.MakeMat(Color.white, new Color(6f, 5f, 4f), 0f, 0f);
			}
			GameObject obj = new GameObject("Impact");
			obj.hideFlags = HideFlags.DontSave;
			obj.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
			MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
			meshRenderer.sharedMaterial = _sparkMat;
			meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
			transform = obj.transform;
		}
		transform.position = at;
		transform.localScale = Vector3.one * 0.09f;
		transform.gameObject.SetActive(value: true);
		_sparks.Add((transform, 0f));
	}

	private void TickEffects()
	{
		float deltaTime = Time.deltaTime;
		for (int i = 0; i < _tracers.Count; i++)
		{
			LineRenderer lineRenderer;
			float num;
			(lineRenderer, num) = _tracers[i];
			if (!(lineRenderer == null) && lineRenderer.enabled)
			{
				num += deltaTime;
				float num2 = 1f - num / 0.07f;
				if (num2 <= 0f)
				{
					lineRenderer.enabled = false;
					continue;
				}
				lineRenderer.startColor = lineRenderer.startColor.WithAlpha(0.9f * num2);
				lineRenderer.endColor = lineRenderer.endColor.WithAlpha(0.6f * num2);
				_tracers[i] = (lineRenderer, num);
			}
		}
		for (int j = 0; j < _sparks.Count; j++)
		{
			Transform transform;
			float num3;
			(transform, num3) = _sparks[j];
			if (!(transform == null) && transform.gameObject.activeSelf)
			{
				num3 += deltaTime;
				float num4 = 1f - num3 / 0.14f;
				if (num4 <= 0f)
				{
					transform.gameObject.SetActive(value: false);
					continue;
				}
				transform.localScale = Vector3.one * 0.09f * num4;
				_sparks[j] = (transform, num3);
			}
		}
	}

	private void OnDestroy()
	{
		foreach (var tracer in _tracers)
		{
			LineRenderer item = tracer.line;
			if (item != null)
			{
				UnityEngine.Object.Destroy(item.gameObject);
			}
		}
		foreach (var spark in _sparks)
		{
			Transform item2 = spark.tf;
			if (item2 != null)
			{
				UnityEngine.Object.Destroy(item2.gameObject);
			}
		}
	}
}
