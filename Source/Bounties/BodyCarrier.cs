using System;
using System.Collections.Generic;
using Characters;
using CyberpunkCity;
using Devices;
using Districts;
using GameHUD;
using UnityEngine;

namespace Bounties;

[DefaultExecutionOrder(-200)]
public sealed class BodyCarrier : MonoBehaviour
{
	private enum Anim
	{
		None,
		Lift,
		PutDown,
		Stow,
		TakeOut
	}

	private static BodyCarrier _instance;

	public const float CarrySpeed = 0.62f;

	public const float LiftTime = 1.05f;

	private CityPlayerController _pc;

	private CityPlayerDriver _driver;

	private HeldItemController _held;

	private PlayerHealth _health;

	private CityInteractor _interactor;

	private BountyBody _body;

	private bool _heldOff;

	private bool _speedOverride;

	private bool _sprintBlocked;

	private float _speedWas = 1f;

	private Anim _anim;

	private float _animT;

	private float _animDur;

	private bool _animFired;

	private BountyBody _animBody;

	private CarTrunk _animTrunk;

	private Vector3 _putPoint;

	private float _pendingSince;

	private BountyBody _pending;

	private bool _toldRoute;

	private float _dip;

	private float _dipPitch;

	private Vector3 _dipApplied;

	private Quaternion _dipRotApplied = Quaternion.identity;

	private Camera _dipCam;

	private static bool _hooked;

	private float _nextTrunkScan;

	private static readonly List<CarTrunk> Trunks = new List<CarTrunk>();

	public static BodyCarrier Local
	{
		get
		{
			if (!(_instance != null) || !(_instance._pc != null))
			{
				return null;
			}
			return _instance;
		}
	}

	public static BountyBody LastPutDown { get; private set; }

	public BountyBody Holding
	{
		get
		{
			if (!(_body != null) || !_body.HeldByLocal)
			{
				return null;
			}
			return _body;
		}
	}

	public bool Busy => _anim != Anim.None;

	public float WalkSway { get; private set; }

	private bool Carrying
	{
		get
		{
			if (_body != null)
			{
				if (_body.Mode != BodyMode.Carried)
				{
					return _anim != Anim.None;
				}
				return true;
			}
			return false;
		}
	}

	public static event Action<BountyBody> PickedUp;

	public static event Action<BountyBody> PutDown;

	public static event Action<BountyBody> Stowed;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_instance = null;
		BodyCarrier.PickedUp = null;
		BodyCarrier.PutDown = null;
		BodyCarrier.Stowed = null;
		LastPutDown = null;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Boot()
	{
		if (!(_instance != null))
		{
			GameObject obj = new GameObject("[Body Carrier]");
			UnityEngine.Object.DontDestroyOnLoad(obj);
			_instance = obj.AddComponent<BodyCarrier>();
		}
	}

	public void CarryFrame(out Vector3 origin, out Quaternion frame)
	{
		Transform transform = ((_pc != null) ? _pc.transform : base.transform);
		Quaternion quaternion = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
		float num = ((_pc != null && _pc.playerCamera != null) ? (_pc.playerCamera.transform.localPosition.y - _dipApplied.y) : 1.65f);
		origin = transform.position + quaternion * new Vector3(0.31f, num - 0.17f, 0.24f);
		frame = quaternion * Quaternion.Euler(0f, 15f, 0f);
	}

	private void Update()
	{
		RemoveDip();
		if (!FindPlayer())
		{
			ReleaseLimits();
			return;
		}
		TickPending();
		TickTrunks();
		if (_body != null && !_body.HeldByLocal && _anim == Anim.None)
		{
			_body = null;
		}
		bool flag = _health == null || _health.IsAlive;
		bool flag2 = Downed.IsDown || PlayerRagdoll.Active;
		if (_body != null && (!flag || flag2))
		{
			BountyBody body = _body;
			_body = null;
			_anim = Anim.None;
			body.DropHere(_pc.transform.position + Vector3.up * 0.4f, Vector3.zero, local: true);
		}
		if (_anim != Anim.None)
		{
			TickAnim();
		}
		else if (_body != null && _body.Mode == BodyMode.Carried && !_pc.InVehicle)
		{
			TickCarryInput();
		}
		ApplyLimits();
		float num = (_pc.InVehicle ? 0f : Vector3.ProjectOnPlane(_pc.MoveVelocity, Vector3.up).magnitude);
		WalkSway = Mathf.MoveTowards(WalkSway, Mathf.Clamp01(num / 3f), Time.deltaTime * 3f);
	}

	private void LateUpdate()
	{
		if (!(_pc == null))
		{
			if (_sprintBlocked)
			{
				_pc.sprintBlocked = true;
			}
			ApplyDip();
		}
	}

	private bool FindPlayer()
	{
		CityPlayerController active = CityPlayerController.Active;
		if (active != _pc)
		{
			ReleaseLimits();
			if (_driver != null)
			{
				CityPlayerDriver.VehicleChanged -= OnVehicleChanged;
			}
			_pc = active;
			_driver = ((active != null) ? active.GetComponent<CityPlayerDriver>() : null);
			_held = ((active != null) ? active.GetComponent<HeldItemController>() : null);
			_health = ((active != null) ? active.GetComponent<PlayerHealth>() : null);
			_interactor = ((active != null && active.playerCamera != null) ? active.playerCamera.GetComponent<CityInteractor>() : null);
			if (_driver != null)
			{
				CityPlayerDriver.VehicleChanged -= OnVehicleChanged;
				CityPlayerDriver.VehicleChanged += OnVehicleChanged;
			}
			_body = null;
			_anim = Anim.None;
		}
		return _pc != null;
	}

	private void OnDestroy()
	{
		CityPlayerDriver.VehicleChanged -= OnVehicleChanged;
		if (_instance == this)
		{
			_instance = null;
		}
	}

	private void TickCarryInput()
	{
		if (CityPlayerController.UIWantsCursor || CityPlayerController.UIWantsKeyboard || Time.timeScale <= 0f || Keybinds.CaptureBusy)
		{
			return;
		}
		bool flag = Keybinds.Down(GameAction.DropItem);
		if (!flag && Keybinds.Down(GameAction.Interact))
		{
			if (_interactor == null && _pc.playerCamera != null)
			{
				_interactor = _pc.playerCamera.GetComponent<CityInteractor>();
			}
			flag = _interactor == null || !_interactor.isActiveAndEnabled || _interactor.Hovered == null;
		}
		if (flag)
		{
			BeginPutDown();
		}
	}

	public void TryPickUp(BountyBody body)
	{
		if (!(body == null) && body.Mode == BodyMode.Ground && !(_pc == null))
		{
			string text = CantTake();
			if (text != null)
			{
				HUDMessages.Show(text, HUDTheme.Warn);
				DeviceSounds.Deny();
			}
			else if (BountyBody.GrabRequest != null && BountyBody.GrabRequest(body))
			{
				body.GrabPending = true;
				_pending = body;
				_pendingSince = Time.time;
			}
			else
			{
				StartLift(body);
			}
		}
	}

	private string CantTake()
	{
		if (Busy)
		{
			return "";
		}
		if (Holding != null)
		{
			return "Your hands are full: put the body you're carrying down first.";
		}
		if (_pc.InVehicle)
		{
			return "Get out first.";
		}
		if (_health != null && !_health.IsAlive)
		{
			return "";
		}
		return null;
	}

	public void Granted(BountyBody body)
	{
		if (body == null)
		{
			return;
		}
		if (_pending == body)
		{
			_pending = null;
		}
		body.GrabPending = false;
		if (body.Mode == BodyMode.Trunk)
		{
			CarTrunk carTrunk = CarTrunk.For(body.Vehicle);
			if (carTrunk != null)
			{
				StartTakeOut(body, carTrunk);
				return;
			}
		}
		StartLift(body);
	}

	private void TickPending()
	{
		if (!(_pending == null) && (!_pending.GrabPending || Time.time - _pendingSince > 3f))
		{
			if (_pending.GrabPending)
			{
				_pending.GrabPending = false;
				string text = ((BountyBody.PlayerName != null && _pending.Carrier != byte.MaxValue) ? BountyBody.PlayerName(_pending.Carrier) : null);
				HUDMessages.Show((text != null) ? (text + " has the body.") : "Someone else has the body.", HUDTheme.Warn);
			}
			_pending = null;
		}
	}

	private void StartLift(BountyBody body)
	{
		_anim = Anim.Lift;
		_animT = 0f;
		_animDur = 1.05f;
		_animFired = false;
		_animBody = body;
		_body = body;
		body.SetCarried(Coop2.LocalId, local: true, animate: true);
		BountyFX.Sound(BountyFX.Whoosh, body.Position, 0.45f, 0.7f);
	}

	private void BeginPutDown()
	{
		if (!(_body == null))
		{
			_anim = Anim.PutDown;
			_animT = 0f;
			_animDur = 0.6f;
			_animFired = false;
			_animBody = _body;
			Transform transform = _pc.transform;
			_putPoint = transform.position + transform.forward * 0.9f;
		}
	}

	public void UseTrunk(CarTrunk trunk)
	{
		if (trunk == null || trunk.Car == null || Busy)
		{
			return;
		}
		BountyBody body = trunk.Body;
		if (_body != null && _body.CarriedOnFootByLocal)
		{
			if (body != null)
			{
				HUDMessages.Show("There's already a body in this trunk.", HUDTheme.Warn);
				return;
			}
			_anim = Anim.Stow;
			_animT = 0f;
			_animDur = 1.25f;
			_animFired = false;
			_animBody = _body;
			_animTrunk = trunk;
			trunk.Open();
		}
		else
		{
			if (body == null)
			{
				return;
			}
			string text = CantTake();
			if (text != null)
			{
				if (text.Length > 0)
				{
					HUDMessages.Show(text, HUDTheme.Warn);
				}
			}
			else if (BountyBody.GrabRequest != null && BountyBody.GrabRequest(body))
			{
				body.GrabPending = true;
				_pending = body;
				_pendingSince = Time.time;
			}
			else
			{
				StartTakeOut(body, trunk);
			}
		}
	}

	private void StartTakeOut(BountyBody body, CarTrunk trunk)
	{
		_anim = Anim.TakeOut;
		_animT = 0f;
		_animDur = 1.2f;
		_animFired = false;
		_animBody = body;
		_animTrunk = trunk;
		_body = body;
		trunk.Open();
	}

	private void TickAnim()
	{
		_animT += Time.deltaTime;
		float animT = _animT;
		switch (_anim)
		{
		case Anim.Lift:
		{
			float num2 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(animT / 0.38f));
			float num3 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((animT - 0.42f) / 0.5f));
			_dip = 0.55f * num2 * (1f - num3) + 0.05f * Mathf.Sin(Mathf.Clamp01((animT - 0.85f) / 0.2f) * MathF.PI);
			_dipPitch = 24f * num2 * (1f - num3);
			if (!_animFired && animT > 0.5f)
			{
				_animFired = true;
				BountyFX.Sound(BountyFX.Thud, _pc.transform.position + Vector3.up, 0.35f, 1.3f);
			}
			if (animT >= _animDur)
			{
				FinishLift();
			}
			break;
		}
		case Anim.PutDown:
		{
			float num5 = Mathf.Sin(Mathf.Clamp01(animT / _animDur) * MathF.PI);
			_dip = 0.42f * num5;
			_dipPitch = 18f * num5;
			if (!_animFired && animT > 0.22f)
			{
				_animFired = true;
				BountyBody animBody3 = _animBody;
				_body = null;
				if (animBody3 != null)
				{
					Vector3 forward = _pc.transform.forward;
					animBody3.DropHere(_putPoint, forward * 1.4f + Vector3.up * 0.2f + _pc.MoveVelocity * 0.5f, local: true);
					LastPutDown = animBody3;
					BodyCarrier.PutDown?.Invoke(animBody3);
				}
			}
			if (animT > 0.5f && animT - Time.deltaTime <= 0.5f)
			{
				BountyFX.Sound(BountyFX.Thud, _putPoint, 0.7f, 0.8f);
			}
			if (animT >= _animDur)
			{
				EndAnim();
			}
			break;
		}
		case Anim.Stow:
		{
			float num4 = Mathf.Sin(Mathf.Clamp01(animT / _animDur) * MathF.PI);
			_dip = 0.22f * num4;
			_dipPitch = 14f * num4;
			if (!_animFired && animT > 0.3f)
			{
				_animFired = true;
				BountyBody animBody2 = _animBody;
				_body = null;
				if (animBody2 != null && _animTrunk != null && _animTrunk.Car != null)
				{
					animBody2.SetInTrunk(_animTrunk.Car, local: true, animate: true);
					BodyCarrier.Stowed?.Invoke(animBody2);
				}
				else if (animBody2 != null)
				{
					animBody2.DropHere(_pc.transform.position + _pc.transform.forward * 0.8f, Vector3.zero, local: true);
				}
			}
			if (animT > 1.05f && _animTrunk != null && _animTrunk.IsOpen)
			{
				_animTrunk.Close();
				BountyFX.Sound(BountyFX.Thud, _animTrunk.transform.position, 0.8f, 1.15f);
			}
			if (animT >= _animDur)
			{
				EndAnim();
			}
			break;
		}
		case Anim.TakeOut:
		{
			float num = Mathf.Sin(Mathf.Clamp01(animT / _animDur) * MathF.PI);
			_dip = 0.3f * num;
			_dipPitch = 16f * num;
			if (!_animFired && animT > 0.3f)
			{
				_animFired = true;
				BountyBody animBody = _animBody;
				if (animBody != null)
				{
					animBody.SetCarried(Coop2.LocalId, local: true, animate: true, 0.75f);
				}
			}
			if (animT > 1f && _animTrunk != null && _animTrunk.IsOpen)
			{
				_animTrunk.Close();
				BountyFX.Sound(BountyFX.Thud, _animTrunk.transform.position, 0.8f, 1.15f);
			}
			if (animT >= _animDur)
			{
				EndAnim();
				if (_body != null)
				{
					BodyCarrier.PickedUp?.Invoke(_body);
					TellRoute();
				}
			}
			break;
		}
		}
	}

	private void FinishLift()
	{
		EndAnim();
		if (!(_body == null))
		{
			BodyCarrier.PickedUp?.Invoke(_body);
			TellRoute();
		}
	}

	private void TellRoute()
	{
		if (!(_body == null))
		{
			Vector3? vector = ((BountyManager.NearestStation != null) ? BountyManager.NearestStation(_pc.transform.position) : ((Vector3?)null));
			string text = ((_body.Definition != null) ? _body.Definition.subjectName : "the subject");
			if (vector.HasValue && (!MapWaypoint.Active || !_toldRoute))
			{
				MapWaypoint.Set(vector.Value, "POLICE STATION");
				_toldRoute = true;
			}
			HUDMessages.Show("CARRYING " + text.ToUpperInvariant() + "  //  take the body to a police station front desk", HUDTheme.Warn);
		}
	}

	private void EndAnim()
	{
		_anim = Anim.None;
		_animBody = null;
		_animTrunk = null;
		_dip = 0f;
		_dipPitch = 0f;
	}

	private void OnVehicleChanged(CityVehicle v)
	{
		if (_pc == null)
		{
			return;
		}
		if (v != null)
		{
			BountyBody body = _body;
			if (body == null || !body.HeldByLocal)
			{
				return;
			}
			if (_anim != Anim.None)
			{
				EndAnim();
			}
			if (v.Model != null && v.Model.twoWheeler)
			{
				int seat = ((_driver != null) ? _driver.Seat : 0);
				body.SetOnBike(v, seat, local: true);
				HUDMessages.Show(body.Definition.subjectName + "'s body is strapped across your back.", HUDTheme.Accent);
				return;
			}
			_body = null;
			CarTrunk carTrunk = CarTrunk.Ensure(v);
			if (carTrunk != null)
			{
				carTrunk.Open();
				carTrunk.CloseSoon(0.9f);
			}
			body.SetInTrunk(v, local: true, animate: true);
			BodyCarrier.Stowed?.Invoke(body);
			HUDMessages.Show(body.Definition.subjectName + "'s body is in the trunk.", HUDTheme.Accent);
		}
		else if (_body != null && _body.Mode == BodyMode.Bike && _body.HeldByLocal)
		{
			_body.SetCarried(Coop2.LocalId, local: true, animate: false);
		}
	}

	private void ApplyLimits()
	{
		bool flag = Carrying || _anim != Anim.None;
		if (flag && _held != null && _held.enabled)
		{
			_held.enabled = false;
			_heldOff = true;
			if (_held.Viewmodel != null)
			{
				_held.Viewmodel.Show(null);
			}
		}
		else if (!flag && _heldOff)
		{
			_heldOff = false;
			if (_held != null)
			{
				_held.enabled = true;
			}
		}
		if (flag && _held != null && _held.Viewmodel != null && !_held.enabled)
		{
			_held.Viewmodel.Show(null);
		}
		if (flag && !_pc.InVehicle)
		{
			_sprintBlocked = true;
			_pc.sprintBlocked = true;
		}
		else if (_sprintBlocked)
		{
			_sprintBlocked = false;
			_pc.sprintBlocked = false;
		}
		HookStats();
		if (!(PlayerCharacter.Local != null) && flag)
		{
			if (!_speedOverride)
			{
				_speedOverride = true;
				_speedWas = _pc.speedMultiplier;
			}
			_pc.speedMultiplier = _speedWas * ((_anim != Anim.None) ? 0f : 0.62f);
		}
		else if (_speedOverride)
		{
			_speedOverride = false;
			_pc.speedMultiplier = _speedWas;
		}
	}

	private void ReleaseLimits()
	{
		if (_heldOff && _held != null)
		{
			_held.enabled = true;
		}
		_heldOff = false;
		if (_sprintBlocked && _pc != null)
		{
			_pc.sprintBlocked = false;
		}
		_sprintBlocked = false;
		if (_speedOverride && _pc != null)
		{
			_pc.speedMultiplier = _speedWas;
		}
		_speedOverride = false;
	}

	private static void HookStats()
	{
		if (!_hooked)
		{
			_hooked = true;
			PlayerCharacter.ExtraStats += CarryStats;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetHook()
	{
		_hooked = false;
	}

	private static void CarryStats(ref CharacterStats s, PlayerCharacter pc)
	{
		BodyCarrier instance = _instance;
		if (!(instance == null) && instance.Carrying && !(instance._pc == null) && !instance._pc.InVehicle)
		{
			bool flag = instance._anim != Anim.None;
			s.moveSpeed *= (flag ? 0f : 0.62f);
			s.jumpHeight *= (flag ? 0f : 0.35f);
		}
	}

	private void RemoveDip()
	{
		if (_dipCam == null)
		{
			_dipApplied = Vector3.zero;
			_dipRotApplied = Quaternion.identity;
		}
		else
		{
			_dipCam.transform.localPosition -= _dipApplied;
			_dipApplied = Vector3.zero;
			_dipRotApplied = Quaternion.identity;
		}
	}

	private void ApplyDip()
	{
		Camera playerCamera = _pc.playerCamera;
		if (playerCamera == null || _pc.InVehicle || (_dip < 0.001f && _dipPitch < 0.01f))
		{
			_dipCam = playerCamera;
			return;
		}
		_dipCam = playerCamera;
		Vector3 vector = new Vector3(0f, 0f - _dip, 0f);
		playerCamera.transform.localPosition += vector;
		_dipApplied = vector;
		Quaternion quaternion = Quaternion.Euler(_dipPitch, 0f, 0f);
		playerCamera.transform.localRotation *= quaternion;
		_dipRotApplied = quaternion;
	}

	private void TickTrunks()
	{
		if (Time.time < _nextTrunkScan)
		{
			return;
		}
		_nextTrunkScan = Time.time + 0.25f;
		Vector3 position = _pc.transform.position;
		bool flag = _body != null && _body.CarriedOnFootByLocal;
		bool flag2 = false;
		foreach (BountyBody value in BountyBody.All.Values)
		{
			if (value != null && value.Mode == BodyMode.Trunk)
			{
				flag2 = true;
				break;
			}
		}
		if (flag || flag2)
		{
			foreach (CityVehicle item in CityVehicle.All)
			{
				if (!(item == null) && item.Model != null && !item.Model.twoWheeler && !item.DistantTraffic && !((item.transform.position - position).sqrMagnitude > 100f) && (flag || HasBody(item)))
				{
					CarTrunk.Ensure(item);
				}
			}
		}
		CarTrunk.Collect(Trunks);
		foreach (CarTrunk trunk in Trunks)
		{
			if (!(trunk == null))
			{
				if (trunk.Car == null)
				{
					UnityEngine.Object.Destroy(trunk.gameObject);
				}
				else if (trunk.IsIdle && (!((trunk.Car.transform.position - position).sqrMagnitude < 196f) || (!flag && !HasBody(trunk.Car))))
				{
					trunk.Remove();
				}
			}
		}
	}

	private static bool HasBody(CityVehicle v)
	{
		foreach (BountyBody value in BountyBody.All.Values)
		{
			if (value != null && value.Mode == BodyMode.Trunk && value.Vehicle == v)
			{
				return true;
			}
		}
		return false;
	}
}
