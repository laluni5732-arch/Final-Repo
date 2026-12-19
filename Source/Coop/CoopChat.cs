using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using GameMenu;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Coop;

public class CoopChat : MonoBehaviour
{
	private const int MaxLines = 8;

	private const float LineSeconds = 14f;

	private static CoopChat _instance;

	private static readonly List<(string name, string text, Color color, float time)> History = new List<(string, string, Color, float)>();

	private Canvas _canvas;

	private RectTransform _feed;

	private GameObject _inputRoot;

	private InputField _input;

	private Text _hint;

	private readonly List<(Text text, float time)> _lines = new List<(Text, float)>();

	private bool _open;

	private int _openedFrame;

	public static bool IsOpen
	{
		get
		{
			if (_instance != null)
			{
				return _instance._open;
			}
			return false;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_instance = null;
		History.Clear();
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Hook()
	{
		CoopSession.ChatReceived += delegate(string n, string t, Color c)
		{
			History.Add((n, t, c, Time.unscaledTime));
			if (History.Count > 16)
			{
				History.RemoveAt(0);
			}
			if (_instance != null)
			{
				_instance.AddLine(n, t, c, Time.unscaledTime);
			}
		};
	}

	public static void Ensure()
	{
		if (_instance == null)
		{
			new GameObject("Co-op Chat").AddComponent<CoopChat>();
		}
	}

	private void Awake()
	{
		_instance = this;
		MenuTheme.EnsureEventSystem();
		_canvas = MenuTheme.MakeCanvas("Co-op Chat UI", 52, base.transform);
		RectTransform parent = (RectTransform)_canvas.transform;
		_feed = DeviceUI.Rect(parent, "Feed");
		_feed.Anchor(Vector2.zero, Vector2.zero, new Vector2(28f, 262f), new Vector2(620f, 300f));
		DeviceUI.VStack(_feed, 3f, null, TextAnchor.LowerLeft).childForceExpandWidth = true;
		_hint = DeviceUI.Text(parent, "ENTER  CHAT", MenuTheme.BodyBold, 16, MenuTheme.Faint, TextAnchor.LowerLeft, wrap: false, "Hint");
		_hint.rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(30f, 236f), new Vector2(300f, 22f));
		DeviceUI.Shadow(_hint, 1.5f);
		_inputRoot = DeviceUI.Rect(parent, "Input").gameObject;
		RectTransform rectTransform = (RectTransform)_inputRoot.transform;
		rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(28f, 226f), new Vector2(620f, 36f));
		_input = DeviceUI.Input(rectTransform, "Say something to your crew...", InputLook.Default(MenuTheme.Accent), password: false, 20, 160);
		((RectTransform)_input.transform).FillParent();
		_inputRoot.SetActive(value: false);
		_ = Time.unscaledTime;
		foreach (var item in History)
		{
			AddLine(item.name, item.text, item.color, item.time);
		}
	}

	private void OnDestroy()
	{
		if (_open)
		{
			Release();
		}
		if (_instance == this)
		{
			_instance = null;
		}
	}

	private void AddLine(string name, string text, Color color, float time)
	{
		string text2 = ((name == null) ? ("<color=#" + HUDTheme.Hex(color) + "><i>" + Escape(text) + "</i></color>") : ("<color=#" + HUDTheme.Hex(color) + "><b>" + Escape(name) + "</b></color>  " + Escape(text)));
		Text text3 = DeviceUI.Text(_feed, text2, MenuTheme.BodyBold, 21, MenuTheme.Text, TextAnchor.LowerLeft, wrap: true, "Line");
		text3.Layout(-1f, 620f);
		DeviceUI.Shadow(text3, 1.5f, 0.9f);
		_lines.Add((text3, time));
		while (_lines.Count > 8)
		{
			if (_lines[0].text != null)
			{
				Object.Destroy(_lines[0].text.gameObject);
			}
			_lines.RemoveAt(0);
		}
	}

	private static string Escape(string s)
	{
		return (s ?? "").Replace("<", "‹").Replace(">", "›");
	}

	private void Update()
	{
		bool flag = CoopSession.State == CoopState.Hosting || CoopSession.State == CoopState.Connected;
		Keyboard current = Keyboard.current;
		float unscaledTime = Time.unscaledTime;
		if (!_open)
		{
			bool flag2 = !CityPlayerController.UIWantsKeyboard && !CityPlayerController.UIWantsCursor && !PauseMenu.IsPaused;
			if (flag && CoopSession.IsMultiplayer && flag2 && current != null && (current.enterKey.wasPressedThisFrame || current.numpadEnterKey.wasPressedThisFrame))
			{
				Open();
			}
		}
		else
		{
			CityPlayerController.UIWantsKeyboard = true;
			CityPlayerController.UIWantsCursor = true;
			if (!flag || PauseMenu.IsPaused)
			{
				Close();
			}
			else if (current != null && Time.frameCount != _openedFrame)
			{
				if (current.escapeKey.wasPressedThisFrame)
				{
					Close();
				}
				else if (current.enterKey.wasPressedThisFrame || current.numpadEnterKey.wasPressedThisFrame)
				{
					CoopSession.SendChat(_input.text);
					Close();
				}
				else if (!_input.isFocused)
				{
					DeviceUI.Focus(_input);
				}
			}
		}
		_hint.enabled = flag && CoopSession.IsMultiplayer && !_open;
		for (int i = 0; i < _lines.Count; i++)
		{
			var (text, num) = _lines[i];
			if (!(text == null))
			{
				float a = (_open ? 1f : Mathf.Clamp01((14f - (unscaledTime - num)) / 2f));
				Color color = text.color;
				color.a = a;
				text.color = color;
			}
		}
	}

	private void Open()
	{
		_open = true;
		_openedFrame = Time.frameCount;
		_inputRoot.SetActive(value: true);
		_input.text = "";
		DeviceUI.Focus(_input);
		CityPlayerController.UIWantsKeyboard = true;
		CityPlayerController.UIWantsCursor = true;
	}

	private void Close()
	{
		_open = false;
		_input.DeactivateInputField();
		_inputRoot.SetActive(value: false);
		Release();
	}

	private static void Release()
	{
		if (!PauseMenu.IsPaused)
		{
			CityPlayerController.UIWantsKeyboard = false;
			CityPlayerController.UIWantsCursor = false;
		}
	}
}
