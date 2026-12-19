using System;
using System.Collections.Generic;
using System.IO;
using CyberpunkCity;
using GameHUD;
using UnityEngine;
using Voices;

namespace GameMenu;

public static class GameSettings
{
	public static readonly string[] WindowModeNames = new string[3] { "Fullscreen", "Exclusive Fullscreen", "Windowed" };

	private static readonly FullScreenMode[] WindowModes = new FullScreenMode[3]
	{
		FullScreenMode.FullScreenWindow,
		FullScreenMode.ExclusiveFullScreen,
		FullScreenMode.Windowed
	};

	public static readonly int[] FrameRateLimits = new int[8] { 0, 30, 60, 90, 120, 144, 165, 240 };

	public static readonly string[] AntiAliasingNames = new string[4] { "Off", "FXAA", "SMAA", "TAA" };

	public const float RolloverNever = 130f;

	public const int CurrentVersion = 3;

	public static readonly string[] GraphicsPresetNames = new string[5] { "Low", "Medium", "High", "Ultra", "Custom" };

	public const int PresetCustom = 4;

	public static readonly string[] UpscalerNames = new string[2] { "Bilinear", "FSR 1.0" };

	public static readonly string[] ShadowQualityNames = new string[5] { "Off", "Low", "Medium", "High", "Ultra" };

	public static readonly string[] LightQualityNames = new string[4] { "Low", "Medium", "High", "Ultra" };

	public static readonly string[] ReflectionQualityNames = new string[3] { "Off", "Low", "High" };

	public static readonly string[] DrawDistanceNames = new string[4] { "Near", "Medium", "Far", "Maximum" };

	public static readonly string[] DetailCullingNames = new string[3] { "Off", "Low", "High" };

	public static readonly string[] TextureQualityNames = new string[3] { "Full", "Half", "Quarter" };

	public static readonly string[] AnisotropicNames = new string[3] { "Off", "On", "Forced" };

	public static readonly string[] RainDensityNames = new string[4] { "Off", "Light", "Medium", "Heavy" };

	public static readonly string[] WindowDetailNames = new string[3] { "Flat", "Nearby", "Everywhere" };

	public static readonly string[] CrowdDensityNames = new string[3] { "Low", "Medium", "High" };

	public static readonly float[] DrawDistances = new float[4] { 900f, 1250f, 1700f, 3500f };

	public static readonly int[] LightCounts = new int[4] { 24, 48, 96, 192 };

	public static readonly float[] LightDistances = new float[4] { 60f, 100f, 160f, 260f };

	public static readonly float[] RainDensities = new float[4] { 0f, 0.35f, 0.7f, 1f };

	public static readonly float[] WindowDetailDistances = new float[3] { 0.01f, 220f, 0f };

	public static readonly float[] CrowdDensities = new float[3] { 0.4f, 0.7f, 1f };

	public static readonly float[] DetailCullingPercent = new float[3] { 0f, 0.6f, 1.5f };

	public static string PathOverride;

	private static SettingsData _current;

	private static bool _dirty;

	private static bool _displayPending;

	private static bool _focusMuted;

	private static float _lastChange;

	public static string FilePath
	{
		get
		{
			if (string.IsNullOrEmpty(PathOverride))
			{
				return Path.Combine(Application.persistentDataPath, "settings.json");
			}
			return PathOverride;
		}
	}

	public static int Version { get; private set; }

	public static SettingsData Current
	{
		get
		{
			if (_current == null)
			{
				Load();
			}
			return _current;
		}
	}

	public static int WindowModeIndex
	{
		get
		{
			if (Current.windowMode >= 0)
			{
				return Current.windowMode;
			}
			return Screen.fullScreenMode switch
			{
				FullScreenMode.ExclusiveFullScreen => 1, 
				FullScreenMode.Windowed => 2, 
				_ => 0, 
			};
		}
	}

	public static Vector2Int CurrentResolution
	{
		get
		{
			if (Current.resolutionWidth <= 0)
			{
				return new Vector2Int(Screen.width, Screen.height);
			}
			return new Vector2Int(Current.resolutionWidth, Current.resolutionHeight);
		}
	}

	public static int FrameRateIndex
	{
		get
		{
			int num = Array.IndexOf(FrameRateLimits, Current.frameRateLimit);
			if (num < 0)
			{
				return 0;
			}
			return num;
		}
	}

	public static int QualityIndex
	{
		get
		{
			if (Current.qualityLevel < 0)
			{
				return QualitySettings.GetQualityLevel();
			}
			return Current.qualityLevel;
		}
	}

	public static event Action Changed;

	public static void ApplyGraphicsPreset(SettingsData s, int preset)
	{
		preset = Mathf.Clamp(preset, 0, 3);
		s.graphicsPreset = preset;
		s.antiAliasing = (new int[4] { 1, 2, 3, 3 })[preset];
		s.renderScale = (new float[4] { 0.75f, 0.9f, 1f, 1f })[preset];
		s.upscaler = 1;
		s.shadowQuality = (new int[4] { 1, 2, 3, 4 })[preset];
		s.lightQuality = preset;
		s.reflectionQuality = (new int[4] { 0, 1, 1, 2 })[preset];
		s.ambientOcclusion = preset >= 2;
		s.drawDistance = preset;
		s.detailCulling = (new int[4] { 2, 2, 1, 0 })[preset];
		s.textureQuality = ((preset == 0) ? 1 : 0);
		s.anisotropic = (new int[4] { 0, 1, 1, 2 })[preset];
		s.rainDensity = (new int[4] { 1, 2, 2, 3 })[preset];
		s.windowDetail = (new int[4] { 0, 1, 1, 2 })[preset];
		s.crowdDensity = (new int[4] { 0, 1, 2, 2 })[preset];
	}

	public static int MatchGraphicsPreset(SettingsData s)
	{
		SettingsData settingsData = new SettingsData();
		for (int i = 0; i < 4; i++)
		{
			ApplyGraphicsPreset(settingsData, i);
			if (settingsData.antiAliasing == s.antiAliasing && Mathf.Abs(settingsData.renderScale - s.renderScale) < 0.001f && settingsData.upscaler == s.upscaler && settingsData.shadowQuality == s.shadowQuality && settingsData.lightQuality == s.lightQuality && settingsData.reflectionQuality == s.reflectionQuality && settingsData.ambientOcclusion == s.ambientOcclusion && settingsData.drawDistance == s.drawDistance && settingsData.detailCulling == s.detailCulling && settingsData.textureQuality == s.textureQuality && settingsData.anisotropic == s.anisotropic && settingsData.rainDensity == s.rainDensity && settingsData.windowDetail == s.windowDetail && settingsData.crowdDensity == s.crowdDensity)
			{
				return i;
			}
		}
		return 4;
	}

	public static Color[] HudPalette(SettingsData s)
	{
		Color[] array = GameColors.Preset(0);
		if (s.hudColors == null)
		{
			return array;
		}
		foreach (HudColorEntry hudColor in s.hudColors)
		{
			if (hudColor != null && !string.IsNullOrEmpty(hudColor.role) && Enum.TryParse<HudColor>(hudColor.role, out var result))
			{
				int num = (int)result;
				if (num >= 0 && num < array.Length)
				{
					array[num] = GameColors.FromHex(hudColor.hex, array[num]);
				}
			}
		}
		return array;
	}

	public static void SetHudPalette(SettingsData s, Color[] colors)
	{
		List<HudColorEntry> list = new List<HudColorEntry>();
		Color[] array = GameColors.Preset(0);
		for (int i = 0; i < 10 && i < colors.Length; i++)
		{
			if (!GameColors.Same(colors[i], array[i]))
			{
				HudColorEntry hudColorEntry = new HudColorEntry();
				HudColor hudColor = (HudColor)i;
				hudColorEntry.role = hudColor.ToString();
				hudColorEntry.hex = GameColors.ToHex(colors[i]);
				list.Add(hudColorEntry);
			}
		}
		s.hudColors = list;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_current = null;
		_dirty = (_displayPending = (_focusMuted = false));
		GameSettings.Changed = null;
		Version++;
	}

	public static void Load()
	{
		_current = null;
		try
		{
			if (File.Exists(FilePath))
			{
				_current = JsonUtility.FromJson<SettingsData>(File.ReadAllText(FilePath));
			}
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[GameMenu] Could not read settings, using defaults: " + ex.Message);
		}
		if (_current == null)
		{
			_current = new SettingsData();
		}
		Sanitize(_current);
		Version++;
	}

	public static void Save()
	{
		if (_current == null)
		{
			return;
		}
		_dirty = false;
		try
		{
			string directoryName = Path.GetDirectoryName(FilePath);
			if (!string.IsNullOrEmpty(directoryName))
			{
				Directory.CreateDirectory(directoryName);
			}
			File.WriteAllText(FilePath, JsonUtility.ToJson(_current, prettyPrint: true));
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[GameMenu] Could not save settings: " + ex.Message);
		}
	}

	public static void SaveIfDirty()
	{
		if (_dirty)
		{
			Save();
		}
	}

	private static void Sanitize(SettingsData s)
	{
		s.windowMode = Mathf.Clamp(s.windowMode, -1, WindowModes.Length - 1);
		s.antiAliasing = Mathf.Clamp(s.antiAliasing, 0, AntiAliasingNames.Length - 1);
		s.fieldOfView = Mathf.Clamp(s.fieldOfView, 50f, 120f);
		s.brightness = Mathf.Clamp(s.brightness, 0f, 100f);
		s.masterVolume = Mathf.Clamp(s.masterVolume, 0f, 100f);
		s.effectsVolume = Mathf.Clamp(s.effectsVolume, 0f, 100f);
		s.voiceVolume = Mathf.Clamp(s.voiceVolume, 0f, 100f);
		s.musicVolume = Mathf.Clamp(s.musicVolume, 0f, 100f);
		s.mouseSensitivity = Mathf.Clamp(s.mouseSensitivity, 0.05f, 5f);
		s.padLookSensitivity = ((s.padLookSensitivity <= 0f) ? 1f : Mathf.Clamp(s.padLookSensitivity, 0.2f, 3f));
		s.padCursorSpeed = ((s.padCursorSpeed <= 0f) ? 1f : Mathf.Clamp(s.padCursorSpeed, 0.25f, 3f));
		s.rolloverSpeedMph = Mathf.Clamp(s.rolloverSpeedMph, 20f, 130f);
		s.aimSensitivity = Mathf.Clamp(s.aimSensitivity, 0.2f, 2f);
		if (s.version < 2)
		{
			ApplyGraphicsPreset(s, 2);
			s.qualityLevel = -1;
			s.colorFilterStrength = 80f;
		}
		if (s.version < 3 && Mathf.Approximately(s.rolloverSpeedMph, 60f))
		{
			s.rolloverSpeedMph = 45f;
		}
		s.version = 3;
		if (s.qualityLevel >= QualitySettings.names.Length)
		{
			s.qualityLevel = -1;
		}
		s.graphicsPreset = Mathf.Clamp(s.graphicsPreset, 0, 4);
		s.renderScale = Mathf.Clamp(s.renderScale, 0.5f, 1f);
		s.upscaler = Mathf.Clamp(s.upscaler, 0, UpscalerNames.Length - 1);
		s.shadowQuality = Mathf.Clamp(s.shadowQuality, 0, ShadowQualityNames.Length - 1);
		s.lightQuality = Mathf.Clamp(s.lightQuality, 0, LightQualityNames.Length - 1);
		s.reflectionQuality = Mathf.Clamp(s.reflectionQuality, 0, ReflectionQualityNames.Length - 1);
		s.drawDistance = Mathf.Clamp(s.drawDistance, 0, DrawDistanceNames.Length - 1);
		s.detailCulling = Mathf.Clamp(s.detailCulling, 0, DetailCullingNames.Length - 1);
		s.textureQuality = Mathf.Clamp(s.textureQuality, 0, TextureQualityNames.Length - 1);
		s.anisotropic = Mathf.Clamp(s.anisotropic, 0, AnisotropicNames.Length - 1);
		s.rainDensity = Mathf.Clamp(s.rainDensity, 0, RainDensityNames.Length - 1);
		s.windowDetail = Mathf.Clamp(s.windowDetail, 0, WindowDetailNames.Length - 1);
		s.crowdDensity = Mathf.Clamp(s.crowdDensity, 0, CrowdDensityNames.Length - 1);
		s.colorBlindMode = Mathf.Clamp(s.colorBlindMode, 0, GameColors.FilterNames.Length - 1);
		s.colorFilterStrength = Mathf.Clamp(s.colorFilterStrength, 0f, 100f);
		if (s.hudColors == null)
		{
			s.hudColors = new List<HudColorEntry>();
		}
		if (s.frameRateLimit < 0)
		{
			s.frameRateLimit = 0;
		}
		if (s.keyBindings == null)
		{
			s.keyBindings = new List<KeyBindingEntry>();
		}
	}

	public static void ResetToDefaults()
	{
		_current = new SettingsData();
		NotifyChanged(display: true);
	}

	public static void NotifyChanged(bool display = false)
	{
		_dirty = true;
		_lastChange = Time.unscaledTime;
		if (display)
		{
			_displayPending = true;
		}
		Version++;
		ApplyRuntime();
		GameSettings.Changed?.Invoke();
	}

	public static void ApplyAll()
	{
		ApplyDisplay();
		ApplyRuntime();
	}

	internal static void Tick()
	{
		float num = Time.unscaledTime - _lastChange;
		if (_displayPending && num > 0.6f)
		{
			_displayPending = false;
			ApplyDisplay();
		}
		if (_dirty && num > 0.4f)
		{
			Save();
		}
	}

	internal static void SetFocusMuted(bool muted)
	{
		if (_focusMuted != muted)
		{
			_focusMuted = muted;
			ApplyAudio();
		}
	}

	private static void ApplyRuntime()
	{
		SettingsData current = Current;
		if (current.qualityLevel >= 0 && current.qualityLevel < QualitySettings.names.Length && QualitySettings.GetQualityLevel() != current.qualityLevel)
		{
			QualitySettings.SetQualityLevel(current.qualityLevel, applyExpensiveChanges: true);
		}
		QualitySettings.vSyncCount = (current.vSync ? 1 : 0);
		Application.targetFrameRate = ((current.vSync || current.frameRateLimit <= 0) ? (-1) : current.frameRateLimit);
		ApplyAudio();
		GraphicsQuality.Apply(current);
		GameColors.Apply(HudPalette(current));
		Keybinds.Load(current.keyBindings);
		CityPlayerController.LookSensitivityScale = current.mouseSensitivity;
		CityPlayerController.InvertLookY = current.invertY;
		Keybinds.PadLookSensitivity = current.padLookSensitivity;
		Keybinds.PadInvertY = current.padInvertY;
		Keybinds.PadVibration = current.padVibration;
		Keybinds.PadAimAssist = current.padAimAssist;
		Keybinds.PadCursorSpeed = current.padCursorSpeed;
		if (!current.padVibration)
		{
			Keybinds.TickRumble(now: true);
		}
		Minimap.HiddenBySettings = !current.showMinimap;
		UIAccess.Apply(current.uiScale, current.textSize, current.readableFont, current.highContrastText);
		CityCarPhysics.RolloverSpeedMph = ((current.rolloverSpeedMph >= 130f) ? float.PositiveInfinity : current.rolloverSpeedMph);
		HeldItemController.AimToggle = current.aimToggle;
		HeldItemController.AimSensitivity = current.aimSensitivity;
	}

	private static void ApplyAudio()
	{
		SettingsData current = Current;
		AudioListener.volume = (_focusMuted ? 0f : (current.masterVolume / 100f));
		HUDAudio.Volume = current.effectsVolume / 100f;
		Voice.Volume = current.voiceVolume / 100f;
		Voice.Muted = !current.voices;
	}

	private static void ApplyDisplay()
	{
		if (!Application.isEditor)
		{
			SettingsData current = Current;
			FullScreenMode fullScreenMode = ((current.windowMode >= 0) ? WindowModes[current.windowMode] : Screen.fullScreenMode);
			int num = ((current.resolutionWidth > 0) ? current.resolutionWidth : Screen.width);
			int num2 = ((current.resolutionHeight > 0) ? current.resolutionHeight : Screen.height);
			if (num != Screen.width || num2 != Screen.height || fullScreenMode != Screen.fullScreenMode)
			{
				Screen.SetResolution(num, num2, fullScreenMode);
			}
		}
	}

	public static List<Vector2Int> Resolutions()
	{
		List<Vector2Int> list = new List<Vector2Int>();
		Resolution[] resolutions = Screen.resolutions;
		for (int i = 0; i < resolutions.Length; i++)
		{
			Resolution resolution = resolutions[i];
			Vector2Int item = new Vector2Int(resolution.width, resolution.height);
			if (!list.Contains(item))
			{
				list.Add(item);
			}
		}
		Vector2Int currentResolution = CurrentResolution;
		if (!list.Contains(currentResolution))
		{
			list.Add(currentResolution);
		}
		list.Sort((Vector2Int a, Vector2Int b) => (a.x == b.x) ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
		return list;
	}
}
