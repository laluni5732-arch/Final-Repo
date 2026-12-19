using System;
using System.Collections.Generic;
using CyberpunkCity;
using UnityEngine;

namespace GameMenu;

[Serializable]
public class SettingsData
{
	public int version = 3;

	[Header("Display")]
	[Tooltip("Index into GameSettings.WindowModeNames. -1 = leave the window as it is.")]
	public int windowMode = -1;

	[Tooltip("0 = leave the resolution as it is.")]
	public int resolutionWidth;

	public int resolutionHeight;

	public bool vSync = true;

	[Tooltip("Frames per second when V-Sync is off. 0 = unlimited.")]
	public int frameRateLimit;

	[Header("Graphics")]
	[Tooltip("Legacy: index into the project's Quality levels. -1 = the project default (the graphics options below replace it).")]
	public int qualityLevel = -1;

	[Tooltip("Index into GameSettings.GraphicsPresetNames (Low, Medium, High, Ultra, Custom).")]
	public int graphicsPreset = 2;

	[Tooltip("0 Off, 1 FXAA, 2 SMAA, 3 TAA")]
	public int antiAliasing = 3;

	[Tooltip("3D resolution as a fraction of the screen's (0.5 - 1). The interface stays sharp.")]
	public float renderScale = 1f;

	[Tooltip("How a reduced Render Scale is stretched back up: 0 Bilinear, 1 FSR 1.0 (sharper).")]
	public int upscaler = 1;

	[Tooltip("0 Off, 1 Low, 2 Medium, 3 High, 4 Ultra")]
	public int shadowQuality = 3;

	[Tooltip("City lights on at once: 0 Low, 1 Medium, 2 High, 3 Ultra")]
	public int lightQuality = 2;

	[Tooltip("Live reflections: 0 Off, 1 Low, 2 High")]
	public int reflectionQuality = 1;

	public bool ambientOcclusion = true;

	[Tooltip("0 Near, 1 Medium, 2 Far, 3 Maximum")]
	public int drawDistance = 2;

	[Tooltip("Tiny far-away details skipped: 0 Off, 1 Low, 2 High")]
	public int detailCulling = 1;

	[Tooltip("0 Full, 1 Half, 2 Quarter")]
	public int textureQuality;

	[Tooltip("0 Off, 1 On, 2 Forced")]
	public int anisotropic = 1;

	[Tooltip("0 Off, 1 Light, 2 Medium, 3 Heavy")]
	public int rainDensity = 2;

	[Tooltip("Rooms behind building windows: 0 Flat, 1 Near, 2 Everywhere")]
	public int windowDetail = 1;

	[Tooltip("0 Low, 1 Medium, 2 High")]
	public int crowdDensity = 2;

	public float fieldOfView = 70f;

	[Tooltip("0-100, 50 = the scene's own exposure.")]
	public float brightness = 50f;

	public bool bloom = true;

	[Header("Accessibility")]
	[Tooltip("Colour blindness the screen filter corrects for: 0 Off, 1 Protanopia, 2 Deuteranopia, 3 Tritanopia.")]
	public int colorBlindMode;

	[Tooltip("Strength of the colour-blind screen filter, 0-100.")]
	public float colorFilterStrength = 80f;

	[Tooltip("Interface colours by role (Options > Colors). Empty = the default palette; missing roles keep theirs.")]
	public List<HudColorEntry> hudColors = new List<HudColorEntry>();

	[Header("Audio (0-100)")]
	public float masterVolume = 100f;

	public float effectsVolume = 80f;

	[Tooltip("Main menu background music (the track is Assets/MainMenu/Resources/Music/MainMenuMusic).")]
	public float musicVolume = 70f;

	[Tooltip("Characters talking: NPCs, calls on the armband, the narrator.")]
	public float voiceVolume = 90f;

	[Tooltip("Characters speak their lines out loud (off = text only).")]
	public bool voices = true;

	[Tooltip("The HSC Neural OS talks you through each tutorial step out loud.")]
	public bool tutorialVoice = true;

	public bool muteInBackground = true;

	[Header("Controls")]
	public float mouseSensitivity = 1f;

	public bool invertY;

	[Tooltip("Rebound keys (Options ▸ Controls). Empty = the defaults; actions missing from the list keep theirs.")]
	public List<KeyBindingEntry> keyBindings = new List<KeyBindingEntry>();

	[Tooltip("Controller: right stick camera speed (1 = default).")]
	public float padLookSensitivity = 1f;

	[Tooltip("Controller: right stick up looks down.")]
	public bool padInvertY;

	[Tooltip("Controller rumble on shots and hits.")]
	public bool padVibration = true;

	[Tooltip("Controller: the camera slows a little while the crosshair is on an enemy.")]
	public bool padAimAssist = true;

	[Tooltip("Controller: speed of the menu pointer the left stick moves (1 = default).")]
	public float padCursorSpeed = 1f;

	[Header("Interface")]
	public bool showMinimap = true;

	public bool showFps;

	[Tooltip("Size of every on-screen interface (HUD, menus, windows), 0.8-1.25.")]
	public float uiScale = 1f;

	[Tooltip("Text size: 0 Normal, 1 Large, 2 Extra Large (small labels grow the most).")]
	public int textSize;

	[Tooltip("Plain, easier-to-read letters instead of the wide techno font on labels and headings.")]
	public bool readableFont;

	[Tooltip("Text gets a dark outline and panels behind text are more solid.")]
	public bool highContrastText;

	[Header("Gameplay")]
	[Tooltip("Cars can roll over above this speed (mph): turning too hard, or sliding sideways into a kerb. 130 or more = never.")]
	public float rolloverSpeedMph = 45f;

	[Tooltip("Right mouse toggles aiming down sights instead of holding it.")]
	public bool aimToggle;

	[Tooltip("Mouse speed while zoomed in (1 = matches the hip-fire speed on screen).")]
	public float aimSensitivity = 1f;

	[Tooltip("Opens the pause menu when you switch to another window (solo only: a co-op world keeps going). Off = the game keeps running and stays on screen.")]
	public bool pauseWhenUnfocused;
}
