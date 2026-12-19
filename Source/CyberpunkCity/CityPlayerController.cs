using GameHUD;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace CyberpunkCity;

[RequireComponent(typeof(CharacterController))]
public class CityPlayerController : MonoBehaviour
{
	public static bool UIWantsCursor;

	public static bool UIWantsKeyboard;

	public static float LookSensitivityScale = 1f;

	public static bool InvertLookY;

	public Camera playerCamera;

	public Light flashlight;

	public float walkSpeed = 4.5f;

	public float sprintSpeed = 8.5f;

	public float jumpHeight = 1.1f;

	public float gravity = -22f;

	public float lookSensitivity = 0.12f;

	public float eyeHeight = 1.65f;

	[Header("Modifiers (set by the player's character and its abilities)")]
	[Tooltip("Multiplies walk and sprint speed.")]
	public float speedMultiplier = 1f;

	[Tooltip("Multiplies jump height.")]
	public float jumpMultiplier = 1f;

	[Tooltip("Multiplies knockback from hits and blasts.")]
	public float knockbackMultiplier = 1f;

	[Header("Aiming (set by the held weapon)")]
	[Tooltip("Multiplies movement speed while aiming down sights.")]
	public float aimMoveMultiplier = 1f;

	[Tooltip("No sprinting (aiming down sights; Shift holds your breath behind a scope instead).")]
	public bool sprintBlocked;

	[Tooltip("Multiplies mouse look so a zoomed-in view turns at the same speed on screen.")]
	public float lookZoomScale = 1f;

	private CharacterController _cc;

	private Vector2 _recoilPending;

	private float _recoilRecover;

	private CityPlayerDriver _driver;

	private float _yaw;

	private float _pitch;

	private Vector3 _velocity;

	private Vector3 _push;

	private CityMovingPlatform _platform;

	private int _airFrames;

	private float _padTurnBoost;

	public static CityPlayerController Active { get; private set; }

	public Vector3 MoveVelocity { get; private set; }

	public bool IsGrounded
	{
		get
		{
			if (_cc != null && _cc.enabled)
			{
				return _cc.isGrounded;
			}
			return false;
		}
	}

	public bool InVehicle
	{
		get
		{
			if (_driver != null)
			{
				return _driver.InVehicle;
			}
			return false;
		}
	}

	public bool IsDriving
	{
		get
		{
			if (_driver != null && _driver.InVehicle)
			{
				return !_driver.IsPassenger;
			}
			return false;
		}
	}

	public bool IsPassenger
	{
		get
		{
			if (_driver != null)
			{
				return _driver.IsPassenger;
			}
			return false;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		UIWantsCursor = false;
		UIWantsKeyboard = false;
	}

	private void OnEnable()
	{
		Active = this;
	}

	private void OnDisable()
	{
		if (Active == this)
		{
			Active = null;
		}
	}

	private void Awake()
	{
		_cc = GetComponent<CharacterController>();
		_driver = GetComponent<CityPlayerDriver>();
		_yaw = base.transform.eulerAngles.y;
	}

	public void AddRecoil(float up, float side)
	{
		if (_driver == null)
		{
			_driver = GetComponent<CityPlayerDriver>();
		}
		if (_driver != null && _driver.InVehicle)
		{
			_driver.AddLookKick(up, side);
		}
		else
		{
			_recoilPending += new Vector2(side, up);
		}
	}

	private void Start()
	{
		SetCursorLocked(locked: true);
	}

	public void Teleport(Vector3 position, Quaternion rotation)
	{
		if (_driver == null)
		{
			_driver = GetComponent<CityPlayerDriver>();
		}
		if (_driver != null && _driver.InVehicle)
		{
			_driver.Exit();
		}
		if (_cc == null)
		{
			_cc = GetComponent<CharacterController>();
		}
		_cc.enabled = false;
		base.transform.position = position;
		_yaw = rotation.eulerAngles.y;
		_pitch = 0f;
		base.transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
		if (playerCamera != null)
		{
			playerCamera.transform.localRotation = Quaternion.identity;
		}
		_velocity = Vector3.zero;
		_push = Vector3.zero;
		_recoilPending = Vector2.zero;
		_recoilRecover = 0f;
		_cc.enabled = true;
	}

	public void AddImpulse(Vector3 velocity)
	{
		velocity *= Mathf.Max(0f, knockbackMultiplier);
		_push += new Vector3(velocity.x, 0f, velocity.z);
		if (velocity.y > 0f)
		{
			_velocity.y = Mathf.Max(_velocity.y, velocity.y);
		}
	}

	private static void SetCursorLocked(bool locked)
	{
		Cursor.lockState = (locked ? CursorLockMode.Locked : CursorLockMode.None);
		Cursor.visible = !locked;
	}

	private void Update()
	{
		if (_driver == null)
		{
			_driver = GetComponent<CityPlayerDriver>();
		}
		if (_driver != null && _driver.InVehicle)
		{
			Keyboard keyboard = (UIWantsKeyboard ? null : Keyboard.current);
			if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
			{
				SetCursorLocked(locked: false);
			}
			Mouse current = Mouse.current;
			if (current != null && current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked && !UIWantsCursor)
			{
				SetCursorLocked(locked: true);
			}
			_yaw = base.transform.eulerAngles.y;
			_pitch = 0f;
			_velocity = Vector3.zero;
			_push = Vector3.zero;
			_platform = null;
			_recoilPending = Vector2.zero;
			_recoilRecover = 0f;
			MoveVelocity = Vector3.zero;
			return;
		}
		Vector2 zero = Vector2.zero;
		Vector2 vector = Vector2.zero;
		bool flag = false;
		bool flag2 = false;
		Keyboard keyboard2 = (UIWantsKeyboard ? null : Keyboard.current);
		Mouse current2 = Mouse.current;
		if (!UIWantsKeyboard)
		{
			if (Keybinds.KeyHeld(GameAction.MoveForward))
			{
				zero.y += 1f;
			}
			if (Keybinds.KeyHeld(GameAction.MoveBack))
			{
				zero.y -= 1f;
			}
			if (Keybinds.KeyHeld(GameAction.MoveRight))
			{
				zero.x += 1f;
			}
			if (Keybinds.KeyHeld(GameAction.MoveLeft))
			{
				zero.x -= 1f;
			}
			zero += Keybinds.PadMove;
			flag = Keybinds.Held(GameAction.Sprint);
			flag2 = Keybinds.Down(GameAction.Jump);
			if (keyboard2 != null && keyboard2.escapeKey.wasPressedThisFrame && !Keybinds.CaptureBusy)
			{
				SetCursorLocked(locked: false);
			}
			if (Keybinds.Down(GameAction.Flashlight) && flashlight != null)
			{
				flashlight.enabled = !flashlight.enabled;
			}
		}
		if (current2 != null)
		{
			if (current2.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked && !UIWantsCursor)
			{
				SetCursorLocked(locked: true);
			}
			if (Cursor.lockState == CursorLockMode.Locked)
			{
				vector = current2.delta.ReadValue();
			}
		}
		float num = lookSensitivity * LookSensitivityScale * Mathf.Max(0.01f, lookZoomScale);
		_yaw += vector.x * num;
		_pitch -= vector.y * num * (InvertLookY ? (-1f) : 1f);
		PadLook(Time.deltaTime);
		ApplyRecoil(Time.deltaTime);
		_pitch = Mathf.Clamp(_pitch, -85f, 85f);
		base.transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
		if (playerCamera != null)
		{
			playerCamera.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
		}
		Vector3 vector2 = base.transform.right * zero.x + base.transform.forward * zero.y;
		if (vector2.sqrMagnitude > 1f)
		{
			vector2.Normalize();
		}
		if (sprintBlocked)
		{
			flag = false;
		}
		float num2 = (flag ? sprintSpeed : walkSpeed) * Mathf.Max(0f, speedMultiplier) * Mathf.Clamp(aimMoveMultiplier, 0f, 1f);
		MoveVelocity = vector2 * num2 + _push;
		if (_platform != null && _platform.Frame == Time.frameCount && _platform.Delta.sqrMagnitude > 0f)
		{
			_cc.Move(_platform.Delta);
		}
		if (_cc.isGrounded && _velocity.y < 0f)
		{
			_velocity.y = -2f;
		}
		if (_cc.isGrounded && flag2)
		{
			_velocity.y = Mathf.Sqrt(jumpHeight * Mathf.Max(0f, jumpMultiplier) * -2f * gravity);
		}
		_velocity.y += gravity * Time.deltaTime;
		_push = Vector3.MoveTowards(_push, Vector3.zero, (_cc.isGrounded ? 22f : 6f) * Time.deltaTime);
		_cc.Move((vector2 * num2 + _push + Vector3.up * _velocity.y) * Time.deltaTime);
		if (_cc.isGrounded)
		{
			_airFrames = 0;
		}
		else if (++_airFrames > 8)
		{
			_platform = null;
		}
	}

	private void PadLook(float dt)
	{
		if (Cursor.lockState != CursorLockMode.Locked || UIWantsCursor)
		{
			_padTurnBoost = 0f;
			return;
		}
		Vector2 padLook = Keybinds.PadLook;
		if (padLook.sqrMagnitude < 1E-06f)
		{
			_padTurnBoost = 0f;
			return;
		}
		_padTurnBoost = ((Mathf.Abs(padLook.x) > 0.92f) ? Mathf.Min(1f, _padTurnBoost + dt * 2.2f) : Mathf.Max(0f, _padTurnBoost - dt * 6f));
		float num = Mathf.Max(0.05f, Keybinds.PadLookSensitivity) * Mathf.Max(0.01f, lookZoomScale) * PadAimSlowdown();
		_yaw += padLook.x * (210f + 150f * _padTurnBoost) * num * dt;
		_pitch -= padLook.y * 145f * num * dt * (Keybinds.PadInvertY ? (-1f) : 1f);
	}

	private float PadAimSlowdown()
	{
		if (!Keybinds.PadAimAssist || playerCamera == null)
		{
			return 1f;
		}
		Transform transform = playerCamera.transform;
		if (!Physics.Raycast(transform.position, transform.forward, out var hitInfo, 150f, -5, QueryTriggerInteraction.Ignore))
		{
			return 1f;
		}
		if (hitInfo.collider.transform.IsChildOf(base.transform))
		{
			return 1f;
		}
		IDamageable componentInParent = hitInfo.collider.GetComponentInParent<IDamageable>();
		if (componentInParent == null || !componentInParent.IsAlive)
		{
			return 1f;
		}
		return 0.55f;
	}

	private void ApplyRecoil(float dt)
	{
		if (_recoilPending.sqrMagnitude > 1E-06f)
		{
			Vector2 vector = _recoilPending * Mathf.Clamp01(dt * 24f);
			_recoilPending -= vector;
			_yaw += vector.x;
			_pitch -= vector.y;
			_recoilRecover += vector.y * 0.55f;
		}
		else if (_recoilRecover > 0f)
		{
			float num = Mathf.Min(_recoilRecover, dt * (1.5f + _recoilRecover * 7f));
			_recoilRecover -= num;
			_pitch += num;
		}
	}

	private void OnControllerColliderHit(ControllerColliderHit hit)
	{
		if (hit.normal.y > 0.6f)
		{
			_platform = hit.collider.GetComponentInParent<CityMovingPlatform>();
		}
	}

	public static CityPlayerController CreateDefault(Vector3 position, Quaternion rotation)
	{
		GameObject gameObject = new GameObject("Player")
		{
			tag = "Player"
		};
		gameObject.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
		CharacterController characterController = gameObject.AddComponent<CharacterController>();
		characterController.height = 1.8f;
		characterController.radius = 0.35f;
		characterController.center = new Vector3(0f, 0.9f, 0f);
		characterController.stepOffset = 0.4f;
		characterController.slopeLimit = 50f;
		characterController.skinWidth = 0.04f;
		GameObject gameObject2 = new GameObject("Player Camera")
		{
			tag = "MainCamera"
		};
		gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
		gameObject2.transform.localPosition = new Vector3(0f, 1.65f, 0f);
		Camera camera = gameObject2.AddComponent<Camera>();
		camera.nearClipPlane = 0.02f;
		camera.farClipPlane = 3500f;
		camera.fieldOfView = 70f;
		camera.allowHDR = true;
		gameObject2.AddComponent<AudioListener>();
		gameObject2.AddComponent<CityInteractor>();
		UniversalAdditionalCameraData universalAdditionalCameraData = camera.GetUniversalAdditionalCameraData();
		universalAdditionalCameraData.renderPostProcessing = true;
		universalAdditionalCameraData.antialiasing = AntialiasingMode.TemporalAntiAliasing;
		GameObject obj = new GameObject("Flashlight");
		obj.transform.SetParent(gameObject2.transform, worldPositionStays: false);
		obj.transform.localPosition = new Vector3(0.25f, -0.2f, 0.1f);
		Light light = obj.AddComponent<Light>();
		light.type = LightType.Spot;
		light.range = 28f;
		light.spotAngle = 55f;
		light.innerSpotAngle = 30f;
		light.intensity = 12f;
		light.color = new Color(0.9f, 0.95f, 1f);
		light.shadows = LightShadows.None;
		light.enabled = false;
		CityPlayerController cityPlayerController = gameObject.AddComponent<CityPlayerController>();
		cityPlayerController.playerCamera = camera;
		cityPlayerController.flashlight = light;
		gameObject.AddComponent<CityPlayerDriver>();
		gameObject.AddComponent<PlayerHUD>();
		gameObject.AddComponent<Minimap>();
		gameObject.AddComponent<WorldMap>();
		return cityPlayerController;
	}
}
