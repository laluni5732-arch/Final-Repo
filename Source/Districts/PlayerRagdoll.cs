using System.Collections.Generic;
using Characters;
using CyberpunkCity;
using GameHUD;
using Story;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace Districts;

[DefaultExecutionOrder(10001)]
public class PlayerRagdoll : MonoBehaviour
{
	public float knockdownSpeed = 7f;

	public float knockdownSeconds = 2.2f;

	private RagdollDouble _double;

	private GameObject _player;

	private bool _knocked;

	private bool _wasAlive = true;

	private float _knockSince;

	private float _hitAt = -99f;

	private Vector3 _hitVel;

	private Vector3 _lastPos;

	private Vector3 _vel;

	private bool _hasLast;

	private Camera _cam;

	private Camera _playerCam;

	private readonly List<AudioListener> _listeners = new List<AudioListener>();

	private readonly List<Renderer> _hidden = new List<Renderer>();

	private CityPlayerController _pc;

	private HeldItemController _held;

	private bool _heldWas;

	private float _yaw;

	private float _pitch = 18f;

	private float _dist = 3.4f;

	private float _settledAt = -1f;

	public static PlayerRagdoll Instance { get; private set; }

	public static bool Active
	{
		get
		{
			if (Instance != null && Instance._double != null)
			{
				return Instance._double.Alive;
			}
			return false;
		}
	}

	public static bool KnockedDown
	{
		get
		{
			if (Active)
			{
				return Instance._knocked;
			}
			return false;
		}
	}

	private void Awake()
	{
		Instance = this;
	}

	private void OnEnable()
	{
		CityTrafficSystem.PlayerRunOver += OnRunOver;
	}

	private void OnDisable()
	{
		CityTrafficSystem.PlayerRunOver -= OnRunOver;
		End();
	}

	private void OnDestroy()
	{
		if (Instance == this)
		{
			Instance = null;
		}
	}

	private void OnRunOver(Vector3 throwVel, float speed)
	{
		_hitAt = Time.time;
		_hitVel = throwVel;
		if (!(speed < knockdownSpeed) && _double == null)
		{
			PlayerHealth health = LocalPlayer.Health;
			if (!(health == null) && health.IsAlive && !(CityPlayerDriver.LocalVehicle != null) && !IntroCinematicPlaying())
			{
				Begin(throwVel * 1.15f, knocked: true);
			}
		}
	}

	private static bool IntroCinematicPlaying()
	{
		return IntroCinematic.Playing;
	}

	private void Update()
	{
		GameObject player = CityPlayerSpawner.Player;
		if (player != _player)
		{
			End();
			_player = player;
			_hasLast = false;
			_wasAlive = true;
		}
		if (player == null)
		{
			return;
		}
		PlayerHealth health = LocalPlayer.Health;
		bool flag = health == null || health.IsAlive;
		Vector3 position = player.transform.position;
		if (_hasLast && Time.deltaTime > 0f)
		{
			_vel = Vector3.Lerp(_vel, (position - _lastPos) / Time.deltaTime, 0.5f);
		}
		_lastPos = position;
		_hasLast = true;
		if (!HumanRagdoll.IsFinite(_vel) || _vel.sqrMagnitude > 3600f)
		{
			_vel = Vector3.zero;
		}
		if (!flag && _wasAlive && _double == null && CanRagdoll())
		{
			Vector3 velocity = ((Time.time - _hitAt < 0.5f) ? (_hitVel * 1.15f) : (_vel * 0.8f + Vector3.up * 0.3f));
			Begin(velocity, knocked: false);
		}
		else if (!flag && _knocked && _double != null)
		{
			_knocked = false;
			RestoreHeld();
		}
		_wasAlive = flag;
		if (_double == null)
		{
			return;
		}
		if (!_double.Alive)
		{
			End();
		}
		else if (_knocked)
		{
			_knockSince += Time.deltaTime;
			if (_knockSince >= knockdownSeconds && (_double.Settled || _knockSince > knockdownSeconds + 3f))
			{
				GetUp();
			}
		}
		else if (flag || (Downed.Controller != null && Downed.Controller.Phase == DownPhase.Hospital) || IntroCinematicPlaying())
		{
			End();
		}
		else if (_double.Settled)
		{
			if (_settledAt < 0f)
			{
				_settledAt = Time.time;
			}
			if (Time.time - _settledAt < 0.5f)
			{
				MovePlayerToBody(player);
			}
		}
		else
		{
			_settledAt = -1f;
		}
	}

	private bool CanRagdoll()
	{
		if (IntroCinematicPlaying() || ScreenFade.Busy)
		{
			return false;
		}
		if (CityPlayerDriver.LocalVehicle != null)
		{
			return false;
		}
		CityPlayerController controller = LocalPlayer.Controller;
		if (controller != null)
		{
			return controller.playerCamera != null;
		}
		return false;
	}

	private void Begin(Vector3 velocity, bool knocked)
	{
		GameObject player = CityPlayerSpawner.Player;
		if (player == null)
		{
			return;
		}
		CharacterDefinition def = ((PlayerCharacter.Local != null) ? PlayerCharacter.Local.Definition : null);
		_double = RagdollDouble.Spawn(def, player.transform.position, player.transform.rotation, velocity, "Player Ragdoll");
		if (_double == null)
		{
			return;
		}
		_knocked = knocked;
		_knockSince = 0f;
		_settledAt = -1f;
		_pc = player.GetComponent<CityPlayerController>();
		_yaw = player.transform.eulerAngles.y;
		_pitch = 20f;
		_dist = 3.4f;
		if (knocked)
		{
			if (_pc != null)
			{
				_pc.enabled = false;
			}
			_held = player.GetComponent<HeldItemController>();
			_heldWas = _held != null && _held.enabled;
			if (_held != null)
			{
				_held.enabled = false;
			}
		}
		TakeCamera(player);
	}

	private void GetUp()
	{
		GameObject player = _player;
		Transform transform = ((_double != null) ? _double.Hips : null);
		PlayerHealth health = LocalPlayer.Health;
		if (player != null && transform != null && (health == null || health.IsAlive))
		{
			Vector3 near = HumanRagdoll.GroundUnder(transform.position);
			CharacterController component = player.GetComponent<CharacterController>();
			float radius = ((component != null) ? component.radius : 0.35f);
			float height = ((component != null) ? component.height : 1.8f);
			near = ((!SafeSpot.Find(near, radius, height, 4f, player.transform, out var feet)) ? player.transform.position : feet);
			Quaternion rotation = Quaternion.Euler(0f, _yaw, 0f);
			if (_pc != null)
			{
				_pc.enabled = true;
				_pc.Teleport(near, rotation);
			}
		}
		else if (_pc != null && (health == null || health.IsAlive))
		{
			_pc.enabled = true;
		}
		End();
	}

	private void End()
	{
		if (_double != null)
		{
			_double.Destroy();
		}
		_double = null;
		if (_knocked && _pc != null)
		{
			PlayerHealth component = _pc.GetComponent<PlayerHealth>();
			if (component == null || component.IsAlive)
			{
				_pc.enabled = true;
			}
		}
		_knocked = false;
		RestoreHeld();
		GiveCameraBack();
	}

	private void RestoreHeld()
	{
		if (_held != null && _heldWas)
		{
			_held.enabled = true;
		}
		_held = null;
		_heldWas = false;
	}

	private void MovePlayerToBody(GameObject player)
	{
		Transform hips = _double.Hips;
		if (hips == null)
		{
			return;
		}
		Vector3 vector = HumanRagdoll.GroundUnder(hips.position);
		if (!((vector - player.transform.position).sqrMagnitude < 0.25f))
		{
			CharacterController component = player.GetComponent<CharacterController>();
			if (component != null && SafeSpot.Find(vector, component.radius, component.height, 2.5f, player.transform, out var feet))
			{
				vector = feet;
			}
			if (component != null)
			{
				component.enabled = false;
			}
			player.transform.position = vector;
			if (component != null)
			{
				component.enabled = true;
			}
		}
	}

	private void TakeCamera(GameObject player)
	{
		if (_cam != null)
		{
			return;
		}
		_playerCam = ((_pc != null) ? _pc.playerCamera : null);
		if (_playerCam == null)
		{
			return;
		}
		GameObject gameObject = new GameObject("Ragdoll Camera")
		{
			tag = "MainCamera"
		};
		_cam = gameObject.AddComponent<Camera>();
		_cam.nearClipPlane = 0.05f;
		_cam.farClipPlane = _playerCam.farClipPlane;
		_cam.fieldOfView = Mathf.Clamp(_playerCam.fieldOfView, 55f, 80f);
		_cam.cullingMask = _playerCam.cullingMask;
		_cam.allowHDR = _playerCam.allowHDR;
		UniversalAdditionalCameraData universalAdditionalCameraData = gameObject.AddComponent<UniversalAdditionalCameraData>();
		UniversalAdditionalCameraData universalAdditionalCameraData2 = _playerCam.GetUniversalAdditionalCameraData();
		if (universalAdditionalCameraData2 != null)
		{
			universalAdditionalCameraData.renderPostProcessing = universalAdditionalCameraData2.renderPostProcessing;
			universalAdditionalCameraData.antialiasing = universalAdditionalCameraData2.antialiasing;
			universalAdditionalCameraData.antialiasingQuality = universalAdditionalCameraData2.antialiasingQuality;
			universalAdditionalCameraData.volumeLayerMask = universalAdditionalCameraData2.volumeLayerMask;
			universalAdditionalCameraData.renderShadows = universalAdditionalCameraData2.renderShadows;
		}
		gameObject.transform.SetPositionAndRotation(_playerCam.transform.position, _playerCam.transform.rotation);
		AudioListener[] componentsInChildren = player.GetComponentsInChildren<AudioListener>();
		foreach (AudioListener audioListener in componentsInChildren)
		{
			if (audioListener.enabled)
			{
				audioListener.enabled = false;
				_listeners.Add(audioListener);
			}
		}
		gameObject.AddComponent<AudioListener>();
		_playerCam.enabled = false;
		Renderer[] componentsInChildren2 = player.GetComponentsInChildren<Renderer>();
		foreach (Renderer renderer in componentsInChildren2)
		{
			if (renderer.enabled)
			{
				renderer.enabled = false;
				_hidden.Add(renderer);
			}
		}
	}

	private void GiveCameraBack()
	{
		if (_cam != null)
		{
			Object.Destroy(_cam.gameObject);
		}
		_cam = null;
		if (_playerCam != null)
		{
			_playerCam.enabled = true;
		}
		_playerCam = null;
		foreach (AudioListener listener in _listeners)
		{
			if (listener != null)
			{
				listener.enabled = true;
			}
		}
		_listeners.Clear();
		foreach (Renderer item in _hidden)
		{
			if (item != null)
			{
				item.enabled = true;
			}
		}
		_hidden.Clear();
	}

	private void LateUpdate()
	{
		if (_cam == null || _double == null || !_double.Alive)
		{
			return;
		}
		Transform hips = _double.Hips;
		if (hips == null)
		{
			return;
		}
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		Mouse current = Mouse.current;
		bool flag = false;
		if (current != null && Cursor.lockState == CursorLockMode.Locked && !CityPlayerController.UIWantsCursor && Time.timeScale > 0f)
		{
			Vector2 vector = current.delta.ReadValue() * 0.12f * CityPlayerController.LookSensitivityScale;
			if (vector.sqrMagnitude > 0.0001f)
			{
				flag = true;
			}
			_yaw += vector.x;
			_pitch = Mathf.Clamp(_pitch - vector.y * (CityPlayerController.InvertLookY ? (-1f) : 1f), -5f, 70f);
		}
		Gamepad current2 = Gamepad.current;
		if (current2 != null && !CityPlayerController.UIWantsCursor && Time.timeScale > 0f)
		{
			Vector2 vector2 = current2.rightStick.ReadValue();
			if (vector2.sqrMagnitude > 0.04f)
			{
				flag = true;
				_yaw += vector2.x * 120f * unscaledDeltaTime;
				_pitch = Mathf.Clamp(_pitch - vector2.y * 80f * unscaledDeltaTime * (CityPlayerController.InvertLookY ? (-1f) : 1f), -5f, 70f);
			}
		}
		if (!flag)
		{
			_yaw += unscaledDeltaTime * 6f;
		}
		Vector3 vector3 = hips.position + Vector3.up * 0.25f;
		Vector3 vector4 = Quaternion.Euler(_pitch, _yaw, 0f) * Vector3.back;
		float num = _dist;
		int layerMask = -517;
		if (Physics.SphereCast(vector3, 0.2f, vector4, out var hitInfo, num, layerMask, QueryTriggerInteraction.Ignore))
		{
			num = Mathf.Max(0.6f, hitInfo.distance - 0.1f);
		}
		Vector3 b = vector3 + vector4 * num;
		Transform transform = _cam.transform;
		float num2 = 1f - Mathf.Exp((0f - unscaledDeltaTime) * 6f);
		transform.position = Vector3.Lerp(transform.position, b, num2);
		transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(vector3 - transform.position, Vector3.up), num2 * 1.5f);
	}
}
