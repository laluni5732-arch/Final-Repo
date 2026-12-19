using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GameMenu;

public class SettingsRuntime : MonoBehaviour
{
	private CityPlayerController _player;

	private int _appliedVersion = -1;

	private Volume _volume;

	private Bloom _bloom;

	private ColorAdjustments _color;

	private ChannelMixer _mixer;

	private Light _sun;

	private float _baseExposure;

	private bool _baseKnown;

	private Canvas _fpsCanvas;

	private Text _fpsText;

	private float _fpsTime;

	private int _fpsFrames;

	private const float BloomClamp = 12f;

	private void Awake()
	{
		Application.runInBackground = true;
		BuildOverrideVolume();
		BuildFpsCounter();
		SceneManager.sceneLoaded += OnSceneLoaded;
	}

	private void OnDestroy()
	{
		SceneManager.sceneLoaded -= OnSceneLoaded;
		if (_volume != null && _volume.sharedProfile != null)
		{
			Object.Destroy(_volume.sharedProfile);
		}
	}

	private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
	{
		_baseKnown = false;
		_appliedVersion = -1;
	}

	private void Update()
	{
		GameSettings.Tick();
		CityPlayerController active = CityPlayerController.Active;
		if (active != _player || _appliedVersion != GameSettings.Version || RenderSettings.sun != _sun)
		{
			_player = active;
			_appliedVersion = GameSettings.Version;
			_sun = RenderSettings.sun;
			ApplyToPlayer(active);
			GraphicsQuality.ApplyMainLight(_sun, GameSettings.Current);
			ApplyPostFx();
		}
		UpdateFps();
	}

	private void OnApplicationFocus(bool focused)
	{
		GameSettings.SetFocusMuted(!focused && GameSettings.Current.muteInBackground);
	}

	private void OnApplicationQuit()
	{
		GameSettings.SaveIfDirty();
	}

	public static void ApplyToNewPlayer(GameObject player)
	{
		if (!(player == null))
		{
			ApplyToPlayer(player.GetComponent<CityPlayerController>());
		}
	}

	private static void ApplyToPlayer(CityPlayerController pc)
	{
		SettingsData current = GameSettings.Current;
		if (pc != null && pc.playerCamera != null)
		{
			pc.playerCamera.fieldOfView = current.fieldOfView;
			ApplyAntiAliasing(pc.playerCamera, current.antiAliasing);
			ApplyDrawDistance(pc.playerCamera, current);
		}
	}

	private static void ApplyDrawDistance(Camera cam, SettingsData s)
	{
		if (!(cam == null))
		{
			float num = (cam.farClipPlane = GameSettings.DrawDistances[s.drawDistance]);
			if (CityGraphics.BaseFogDensity > 0f && RenderSettings.fog)
			{
				RenderSettings.fogDensity = Mathf.Max(CityGraphics.BaseFogDensity, 1.9f / num);
			}
		}
	}

	private static void ApplyAntiAliasing(Camera cam, int mode)
	{
		if (!(cam == null))
		{
			UniversalAdditionalCameraData universalAdditionalCameraData = cam.GetUniversalAdditionalCameraData();
			if (!(universalAdditionalCameraData == null))
			{
				UniversalAdditionalCameraData universalAdditionalCameraData2 = universalAdditionalCameraData;
				universalAdditionalCameraData2.antialiasing = mode switch
				{
					1 => AntialiasingMode.FastApproximateAntialiasing, 
					2 => AntialiasingMode.SubpixelMorphologicalAntiAliasing, 
					3 => AntialiasingMode.TemporalAntiAliasing, 
					_ => AntialiasingMode.None, 
				};
			}
		}
	}

	private void BuildOverrideVolume()
	{
		GameObject gameObject = new GameObject("Settings Post FX");
		gameObject.transform.SetParent(base.transform, worldPositionStays: false);
		_volume = gameObject.AddComponent<Volume>();
		_volume.isGlobal = true;
		_volume.priority = 1000f;
		VolumeProfile volumeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
		volumeProfile.name = "Settings Overrides";
		volumeProfile.hideFlags = HideFlags.DontSave;
		_bloom = volumeProfile.Add<Bloom>();
		_bloom.intensity.Override(0f);
		_bloom.clamp.Override(12f);
		_color = volumeProfile.Add<ColorAdjustments>();
		_color.postExposure.Override(0f);
		_mixer = volumeProfile.Add<ChannelMixer>();
		_mixer.active = false;
		_volume.sharedProfile = volumeProfile;
		ApplyPostFx();
	}

	private void ApplyPostFx()
	{
		if (!(_volume == null))
		{
			SettingsData current = GameSettings.Current;
			_bloom.active = true;
			_bloom.intensity.overrideState = !current.bloom;
			float num = (current.brightness - 50f) / 50f * 1.25f;
			_color.active = Mathf.Abs(num) > 0.001f;
			_color.postExposure.value = BaseExposure() + num;
			bool flag = current.colorBlindMode > 0 && current.colorFilterStrength > 0.5f;
			_mixer.active = flag;
			if (flag)
			{
				float[] array = GameColors.CorrectionMatrix(current.colorBlindMode, current.colorFilterStrength / 100f);
				_mixer.redOutRedIn.Override(array[0] * 100f);
				_mixer.redOutGreenIn.Override(array[1] * 100f);
				_mixer.redOutBlueIn.Override(array[2] * 100f);
				_mixer.greenOutRedIn.Override(array[3] * 100f);
				_mixer.greenOutGreenIn.Override(array[4] * 100f);
				_mixer.greenOutBlueIn.Override(array[5] * 100f);
				_mixer.blueOutRedIn.Override(array[6] * 100f);
				_mixer.blueOutGreenIn.Override(array[7] * 100f);
				_mixer.blueOutBlueIn.Override(array[8] * 100f);
			}
		}
	}

	private float BaseExposure()
	{
		if (_baseKnown)
		{
			return _baseExposure;
		}
		_baseKnown = true;
		_baseExposure = 0f;
		float num = float.MinValue;
		Volume[] array = Object.FindObjectsByType<Volume>();
		foreach (Volume volume in array)
		{
			if (!(volume == _volume) && volume.isGlobal && volume.isActiveAndEnabled && !(volume.sharedProfile == null) && volume.sharedProfile.TryGet<ColorAdjustments>(out var component) && component.active && component.postExposure.overrideState && volume.priority > num)
			{
				num = volume.priority;
				_baseExposure = component.postExposure.value;
			}
		}
		return _baseExposure;
	}

	private void BuildFpsCounter()
	{
		_fpsCanvas = MenuTheme.MakeCanvas("FPS Counter", 95, base.transform);
		_fpsText = DeviceUI.Text(_fpsCanvas.transform, "", DeviceFonts.BodyBold, 18, MenuTheme.Accent, TextAnchor.UpperRight, wrap: false, "FPS");
		_fpsText.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -6f), new Vector2(160f, 24f));
		DeviceUI.Shadow(_fpsText, 1.5f, 0.9f);
		_fpsCanvas.gameObject.SetActive(value: false);
	}

	private void UpdateFps()
	{
		bool showFps = GameSettings.Current.showFps;
		if (_fpsCanvas.gameObject.activeSelf != showFps)
		{
			_fpsCanvas.gameObject.SetActive(showFps);
		}
		if (showFps)
		{
			_fpsFrames++;
			_fpsTime += Time.unscaledDeltaTime;
			if (!(_fpsTime < 0.5f))
			{
				int num = Mathf.RoundToInt((float)_fpsFrames / _fpsTime);
				_fpsText.text = num + " FPS";
				_fpsText.color = ((num >= 50) ? MenuTheme.Accent : ((num >= 30) ? HUDTheme.Warn : HUDTheme.Hot));
				_fpsFrames = 0;
				_fpsTime = 0f;
			}
		}
	}
}
