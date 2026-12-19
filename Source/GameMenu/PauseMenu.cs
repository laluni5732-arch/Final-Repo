using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameMenu;

public class PauseMenu : MonoBehaviour
{
	public static Func<bool> KeepWorldRunning;

	public static Func<string> StatusExtra;

	private readonly List<IMenuPanel> _panels = new List<IMenuPanel>();

	private Canvas _canvas;

	private CanvasGroup _group;

	private RectTransform _column;

	private MenuList _list;

	private MenuEntry _menuItem;

	private OptionsPanel _options;

	private Text _status;

	private float _fade;

	private float _prevTimeScale = 1f;

	private bool _busyLastFrame;

	private bool _froze;

	private const int EntrySize = 30;

	public static PauseMenu Instance { get; private set; }

	public static bool IsPaused { get; private set; }

	public RectTransform Root { get; private set; }

	public static event Action<PauseMenu> Building;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Instance = null;
		IsPaused = false;
		PauseMenu.Building = null;
		KeepWorldRunning = null;
		StatusExtra = null;
	}

	public static void Ensure()
	{
		if (Instance == null)
		{
			new GameObject("Pause Menu").AddComponent<PauseMenu>();
		}
	}

	public static void ForceResume()
	{
		if (Instance != null && IsPaused)
		{
			Instance.Resume();
		}
		IsPaused = false;
	}

	private void Awake()
	{
		if (Instance != null && Instance != this)
		{
			UnityEngine.Object.Destroy(base.gameObject);
			return;
		}
		Instance = this;
		Build();
		_canvas.gameObject.SetActive(value: false);
		GameFlow.Saved += OnSaved;
	}

	private void OnDestroy()
	{
		GameFlow.Saved -= OnSaved;
		if (Instance == this)
		{
			if (IsPaused)
			{
				Unfreeze();
			}
			Instance = null;
		}
		if (_canvas != null)
		{
			UnityEngine.Object.Destroy(_canvas.gameObject);
		}
	}

	private void Build()
	{
		MenuTheme.EnsureEventSystem();
		_canvas = MenuTheme.MakeCanvas("Pause Menu UI", 90);
		_canvas.transform.SetParent(base.transform, worldPositionStays: false);
		_group = _canvas.gameObject.AddComponent<CanvasGroup>();
		RectTransform parent = (Root = (RectTransform)_canvas.transform);
		DeviceUI.Img(parent, new Color(0f, 0.008f, 0.02f, 0.72f), null, "Dim", raycast: true).rectTransform.FillParent();
		Image image = DeviceUI.Img(parent, new Color(0f, 0.01f, 0.025f, 0.94f), MenuTheme.FadeRight, "Side");
		image.rectTransform.anchorMin = Vector2.zero;
		image.rectTransform.anchorMax = new Vector2(0f, 1f);
		image.rectTransform.pivot = new Vector2(0f, 0.5f);
		image.rectTransform.sizeDelta = new Vector2(1100f, 0f);
		_column = DeviceUI.Rect(parent, "Column");
		_column.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(120f, 40f), new Vector2(640f, 780f));
		DeviceUI.Text(_column, DeviceUI.Track("GAME PAUSED"), MenuTheme.BodyBold, 18, MenuTheme.Accent, TextAnchor.UpperLeft).rectTransform.TopStrip(0f, 24f);
		Text text = DeviceUI.Text(_column, "PAUSED", MenuTheme.Title, 64, MenuTheme.Text, TextAnchor.UpperLeft);
		text.rectTransform.TopStrip(30f, 80f);
		DeviceUI.AddGlow(text, MenuTheme.Accent, 0.6f);
		DeviceUI.Img(_column, MenuTheme.Accent.Alpha(0.6f), null, "Line").rectTransform.TopStrip(124f, 2f, 0f, 520f);
		_list = MenuList.Create(_column, "Pause Items");
		RectTransform obj = (RectTransform)_list.transform;
		obj.anchorMin = new Vector2(0f, 1f);
		obj.anchorMax = new Vector2(0f, 1f);
		obj.pivot = new Vector2(0f, 1f);
		obj.anchoredPosition = new Vector2(-26f, -160f);
		obj.sizeDelta = new Vector2(600f, 0f);
		_list.Add("RESUME", null, Resume, 30);
		_list.Add("SAVE GAME", null, SaveGame, 30);
		try
		{
			PauseMenu.Building?.Invoke(this);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		_list.Add("OPTIONS", null, OpenOptions, 30);
		_menuItem = _list.Add("MAIN MENU", "Saves, then returns to the home screen", delegate
		{
			GameFlow.ReturnToMenu();
		}, 30);
		_list.Add("QUIT GAME", "Saves, then closes the game", GameFlow.Quit, 30);
		_status = DeviceUI.Text(_column, "", MenuTheme.Body, 20, MenuTheme.Dim, TextAnchor.LowerLeft, wrap: false, "Status");
		_status.rectTransform.anchorMin = new Vector2(0f, 0f);
		_status.rectTransform.anchorMax = new Vector2(1f, 0f);
		_status.rectTransform.pivot = new Vector2(0f, 0f);
		_status.rectTransform.offsetMin = new Vector2(0f, 0f);
		_status.rectTransform.offsetMax = new Vector2(0f, 60f);
		DeviceUI.Text(parent, "ESC  RESUME", MenuTheme.Body, 18, MenuTheme.Faint, TextAnchor.LowerRight, wrap: false, "Hint").rectTransform.Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 30f), new Vector2(300f, 24f));
		_options = OptionsPanel.Create(parent, delegate
		{
			_list.InputEnabled = true;
		});
		_panels.Add(_options);
	}

	public MenuEntry AddEntry(string label, string sub, Action onClick)
	{
		return _list.Add(label, sub, onClick, 30);
	}

	public void AddPanel(IMenuPanel panel)
	{
		if (panel != null && !_panels.Contains(panel))
		{
			_panels.Add(panel);
		}
	}

	public void ShowPanel(IMenuPanel panel)
	{
		if (panel != null)
		{
			_list.InputEnabled = false;
			panel.Open();
		}
	}

	public void PanelClosed()
	{
		_list.InputEnabled = true;
	}

	private void OnSaved(bool manual)
	{
		RefreshStatus();
	}

	private void RefreshStatus()
	{
		if (!(_status == null))
		{
			string text = ((GameFlow.LastSaved == DateTime.MinValue) ? "Not saved yet this session" : ("Last saved " + Ago(DateTime.Now - GameFlow.LastSaved)));
			string text2 = ((NetAccounts.Current != null) ? ("   //   HSC ID " + NetAccounts.Current.username) : "");
			_status.text = text + "   //   Play time " + GameFlow.FormatPlayTime(GameFlow.PlaySeconds) + text2;
			string text3 = null;
			try
			{
				text3 = StatusExtra?.Invoke();
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
			if (!string.IsNullOrEmpty(text3))
			{
				Text status = _status;
				status.text = status.text + "\n" + text3;
			}
		}
	}

	private static string Ago(TimeSpan t)
	{
		if (t.TotalSeconds < 10.0)
		{
			return "just now";
		}
		if (t.TotalMinutes < 1.0)
		{
			return (int)t.TotalSeconds + " seconds ago";
		}
		if (t.TotalHours < 1.0)
		{
			return (int)t.TotalMinutes + ((t.TotalMinutes < 2.0) ? " minute ago" : " minutes ago");
		}
		return GameFlow.LastSaved.ToString("HH:mm");
	}

	public void Pause()
	{
		if (!IsPaused)
		{
			IsPaused = true;
			_prevTimeScale = ((Time.timeScale > 0f) ? Time.timeScale : 1f);
			_froze = !WorldMustKeepRunning();
			if (_froze)
			{
				Time.timeScale = 0f;
				AudioListener.pause = true;
			}
			CityPlayerController.UIWantsCursor = true;
			CityPlayerController.UIWantsKeyboard = true;
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
			_menuItem.Interactable = GameFlow.CanLoad(GameFlow.MenuScene);
			_canvas.gameObject.SetActive(value: true);
			_list.InputEnabled = true;
			_list.Select(0);
			_fade = 0f;
			_group.alpha = 0f;
			RefreshStatus();
		}
	}

	public void Resume()
	{
		if (!IsPaused)
		{
			return;
		}
		foreach (IMenuPanel panel in _panels)
		{
			if (panel.IsOpen)
			{
				panel.Close();
			}
		}
		Unfreeze();
		_canvas.gameObject.SetActive(value: false);
		if (CityPlayerController.Active != null)
		{
			Cursor.lockState = CursorLockMode.Locked;
			Cursor.visible = false;
		}
	}

	private void Unfreeze()
	{
		IsPaused = false;
		if (_froze)
		{
			Time.timeScale = _prevTimeScale;
			AudioListener.pause = false;
			_froze = false;
		}
		CityPlayerController.UIWantsCursor = false;
		CityPlayerController.UIWantsKeyboard = false;
	}

	private static bool WorldMustKeepRunning()
	{
		try
		{
			return KeepWorldRunning != null && KeepWorldRunning();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
			return false;
		}
	}

	private void SaveGame()
	{
		if (GameFlow.Save(manual: true))
		{
			SaveIndicator.Flash("GAME SAVED");
			DeviceSounds.Success();
		}
		else
		{
			DeviceSounds.Deny();
		}
		RefreshStatus();
	}

	private void OpenOptions()
	{
		_list.InputEnabled = false;
		_options.Open();
	}

	private void Update()
	{
		Keyboard current = Keyboard.current;
		bool flag = current != null && current.escapeKey.wasPressedThisFrame && !Keybinds.CaptureBusy;
		if (IsPaused)
		{
			CityPlayerController.UIWantsCursor = true;
			CityPlayerController.UIWantsKeyboard = true;
			if (Cursor.lockState != CursorLockMode.None)
			{
				Cursor.lockState = CursorLockMode.None;
				Cursor.visible = true;
			}
			if (_froze && WorldMustKeepRunning())
			{
				Time.timeScale = _prevTimeScale;
				AudioListener.pause = false;
				_froze = false;
			}
			else if (!_froze && !WorldMustKeepRunning() && !GameFlow.IsLoading)
			{
				_prevTimeScale = ((Time.timeScale > 0f) ? Time.timeScale : 1f);
				Time.timeScale = 0f;
				AudioListener.pause = true;
				_froze = true;
			}
			if (flag && !GameFlow.IsLoading)
			{
				IMenuPanel menuPanel = _panels.Find((IMenuPanel p) => p.IsOpen);
				if (menuPanel != null)
				{
					menuPanel.Close();
				}
				else
				{
					Resume();
				}
			}
			_fade = Mathf.MoveTowards(_fade, 1f, Time.unscaledDeltaTime * 7f);
			_group.alpha = _fade;
			float t = 1f - (1f - _fade) * (1f - _fade);
			_column.anchoredPosition = new Vector2(Mathf.Lerp(80f, 120f, t), 40f);
		}
		else if (flag && !_busyLastFrame && !CityPlayerController.UIWantsCursor && !CityPlayerController.UIWantsKeyboard && !GameFlow.IsLoading && CityPlayerSpawner.Player != null)
		{
			Pause();
		}
	}

	private void OnApplicationFocus(bool focused)
	{
		if (!focused && !IsPaused && GameSettings.Current.pauseWhenUnfocused && !GameFlow.IsLoading && !(CityPlayerSpawner.Player == null) && !WorldMustKeepRunning() && !CityPlayerController.UIWantsCursor && !CityPlayerController.UIWantsKeyboard)
		{
			Pause();
		}
	}

	private void LateUpdate()
	{
		_busyLastFrame = !IsPaused && (CityPlayerController.UIWantsCursor || CityPlayerController.UIWantsKeyboard);
	}
}
