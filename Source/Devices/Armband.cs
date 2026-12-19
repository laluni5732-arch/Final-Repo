using System;
using System.Collections.Generic;
using CyberpunkCity;
using GameHUD;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Devices;

[DefaultExecutionOrder(-40)]
public sealed class Armband : MonoBehaviour
{
	public const float Along = 0.8f;

	private static Armband _instance;

	private WeaponViewmodel _vm;

	private ArmbandModel _fp;

	private int _fpVersion = -1;

	private int _openedFrame = -10;

	private Camera _cam;

	public static bool IsOpen
	{
		get
		{
			DeviceScreen current = DeviceScreen.Current;
			if (current != null && current.IsHologram)
			{
				return !current.IsClosing;
			}
			return false;
		}
	}

	public static bool CanOpen
	{
		get
		{
			CityPlayerController active = CityPlayerController.Active;
			if (active == null || !active.isActiveAndEnabled || Time.timeScale <= 0f)
			{
				return false;
			}
			if (CityPlayerController.UIWantsKeyboard || CityPlayerController.UIWantsCursor || DeviceScreen.IsOpen)
			{
				return false;
			}
			if (Keybinds.CaptureBusy)
			{
				return false;
			}
			PlayerHealth component = active.GetComponent<PlayerHealth>();
			if (!(component == null))
			{
				return component.IsAlive;
			}
			return true;
		}
	}

	public static ArmbandModel FirstPersonModel
	{
		get
		{
			if (!(_instance != null))
			{
				return null;
			}
			return _instance._fp;
		}
	}

	public static DeviceScreen Open(string app = null, string argument = null)
	{
		return DeviceScreen.Open(DeviceKind.Armband, app, argument);
	}

	public static void Close()
	{
		if (IsOpen)
		{
			DeviceScreen.CloseCurrent();
		}
	}

	public static bool TryGetEmitterScreen(out Vector2 screen, out float raised)
	{
		screen = default(Vector2);
		raised = 0f;
		Armband instance = _instance;
		if (instance == null || instance._fp == null || instance._vm == null || !instance._vm.ArmsShown)
		{
			return false;
		}
		raised = instance._vm.WristBlend;
		if (raised <= 0.001f)
		{
			return false;
		}
		if (instance._cam == null)
		{
			return false;
		}
		Vector3 vector = instance._cam.WorldToScreenPoint(instance._fp.Emitter.position);
		if (vector.z <= 0.01f)
		{
			return false;
		}
		screen = vector;
		return true;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_instance = null;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Boot()
	{
		if (!(_instance != null))
		{
			GameObject obj = new GameObject("Holo Armband");
			UnityEngine.Object.DontDestroyOnLoad(obj);
			_instance = obj.AddComponent<Armband>();
		}
	}

	private void OnDestroy()
	{
		if (_instance == this)
		{
			_instance = null;
		}
		Detach();
		WeaponViewmodel.WristUp = false;
	}

	private void Update()
	{
		CityPlayerController active = CityPlayerController.Active;
		if (active != null && !Keybinds.CaptureBusy)
		{
			if (IsOpen)
			{
				if (Time.frameCount != _openedFrame && Keybinds.Down(GameAction.Armband, allowMouse: false) && !Typing() && !PhoneCall.HandleArmbandKey())
				{
					Close();
				}
			}
			else if ((!Keybinds.Down(GameAction.Armband) || !PhoneCall.HandleArmbandKey()) && Keybinds.Down(GameAction.Armband) && CanOpen)
			{
				Open();
				_openedFrame = Time.frameCount;
			}
		}
		WeaponViewmodel.WristUp = IsOpen;
		Track(active);
	}

	private static bool Typing()
	{
		EventSystem current = EventSystem.current;
		GameObject gameObject = ((current != null) ? current.currentSelectedGameObject : null);
		if (gameObject == null)
		{
			return false;
		}
		InputField component = gameObject.GetComponent<InputField>();
		if (component != null)
		{
			return component.isFocused;
		}
		return false;
	}

	private void Track(CityPlayerController pc)
	{
		WeaponViewmodel weaponViewmodel = null;
		if (pc != null)
		{
			HeldItemController component = pc.GetComponent<HeldItemController>();
			if (component != null)
			{
				weaponViewmodel = component.Viewmodel;
			}
			_cam = ((pc.playerCamera != null) ? pc.playerCamera : Camera.main);
		}
		if (!(weaponViewmodel == _vm))
		{
			Detach();
			_vm = weaponViewmodel;
			if (_vm != null)
			{
				_vm.Posed += OnPosed;
			}
		}
	}

	private void Detach()
	{
		if (_vm != null)
		{
			_vm.Posed -= OnPosed;
		}
		_vm = null;
		_fp?.Destroy();
		_fp = null;
		_fpVersion = -1;
	}

	private void OnPosed()
	{
		if (_vm == null)
		{
			return;
		}
		HumanArm leftArm = _vm.LeftArm;
		if (leftArm == null || !_vm.ArmsShown)
		{
			_fp?.SetVisible(on: false);
			return;
		}
		if (_fp == null || _fpVersion != _vm.ArmsVersion)
		{
			_fp?.Destroy();
			_fpVersion = _vm.ArmsVersion;
			_fp = ArmbandModel.Create(_vm.transform, _vm.gameObject.layer, FitRadius(leftArm, _vm.ArmRenderers), castShadows: false, "Holo Armband (first person)");
		}
		_fp.SetVisible(on: true);
		_fp.Place(leftArm.Lower.position, leftArm.Hand.position, leftArm.HandFrame * Vector3.up, 0.8f);
		_fp.SetActivity(Mathf.Max(IsOpen ? _vm.WristBlend : 0f, _vm.ChipGlow));
	}

	private static float FitRadius(HumanArm arm, IReadOnlyList<Renderer> renderers)
	{
		float num = ((arm.PalmLength > 0.01f) ? arm.PalmLength : 0.084f);
		float num2 = ArmbandModel.MeasureForearm(renderers, arm.Lower.position, arm.Hand.position, 0.8f);
		if (num2 < num * 0.22f || num2 > num * 0.85f)
		{
			num2 = num * 0.42f;
		}
		return num2;
	}

	public static ArmbandModel AttachTo(Transform modelRoot, Transform forearm, Transform hand)
	{
		if (modelRoot == null || forearm == null || hand == null)
		{
			return null;
		}
		try
		{
			float num = Vector3.Distance(forearm.position, hand.position);
			if (num < 0.02f)
			{
				return null;
			}
			float num2 = ArmbandModel.MeasureForearm(modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(), forearm.position, hand.position, 0.8f);
			if (num2 < num * 0.05f || num2 > num * 0.3f)
			{
				num2 = num * 0.12f;
			}
			ArmbandModel armbandModel = ArmbandModel.Create(forearm, forearm.gameObject.layer, num2, castShadows: true);
			float x = forearm.lossyScale.x;
			if (Mathf.Abs(x) > 1E-05f)
			{
				armbandModel.Root.localScale = Vector3.one / x;
			}
			armbandModel.Place(forearm.position, hand.position, modelRoot.up, 0.8f);
			return armbandModel;
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[Devices] Couldn't fit an armband on " + modelRoot.name + ": " + ex.Message);
			return null;
		}
	}
}
