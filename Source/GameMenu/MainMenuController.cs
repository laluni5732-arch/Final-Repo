using System.Collections.Generic;
using System.Globalization;
using Characters;
using CyberpunkCity;
using Devices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameMenu;

[DisallowMultipleComponent]
public class MainMenuController : MonoBehaviour
{
	[Header("Title")]
	public string title = "CYBERPUNK CITY";

	public string tagline = "HSC  //  BOUNTY NETWORK";

	[Header("Game")]
	[Tooltip("Scene that New Game / Continue load (must be in the Build Profile's scene list).")]
	public string gameScene = "CyberpunkCity";

	[Header("Background slideshow")]
	[Tooltip("Folder inside a Resources folder holding the background images (default: Assets/MainMenu/Resources/MenuBackgrounds).")]
	public string backgroundsFolder = "MenuBackgrounds";

	[Min(1f)]
	[Tooltip("How long each image stays up when there are several.")]
	public float secondsPerImage = 8f;

	[Min(0f)]
	[Tooltip("Cross-fade time between images.")]
	public float fadeSeconds = 1.5f;

	[Tooltip("Random order instead of file-name order.")]
	public bool shuffle;

	[Tooltip("Slow zoom / drift on the images.")]
	public bool slowZoom = true;

	private Canvas _canvas;

	private CanvasGroup _mainGroup;

	private RectTransform _left;

	private MenuBackground _background;

	private MenuList _list;

	private MenuEntry _continue;

	private OptionsPanel _options;

	private CharacterSelectScreen _select;

	private GameObject _confirm;

	private Image _fadeIn;

	private readonly List<Image> _dots = new List<Image>();

	private float _intro;

	public MenuBackground Background => _background;

	public OptionsPanel Options => _options;

	public CharacterSelectScreen CharacterSelect => _select;

	public bool ConfirmOpen
	{
		get
		{
			if (_confirm != null)
			{
				return _confirm.activeSelf;
			}
			return false;
		}
	}

	private void Awake()
	{
		GameFlow.MenuScene = base.gameObject.scene.name;
		if (!string.IsNullOrEmpty(gameScene))
		{
			GameFlow.GameScene = gameScene;
		}
		GameRuntime.Ensure();
		MenuMusic.Ensure();
		MenuMusic.MenuOpened();
		Time.timeScale = 1f;
		AudioListener.pause = false;
		CityPlayerController.UIWantsCursor = false;
		CityPlayerController.UIWantsKeyboard = false;
		Cursor.lockState = CursorLockMode.None;
		Cursor.visible = true;
		BuildCamera();
		MenuTheme.EnsureEventSystem();
		BuildUI();
	}

	private void OnDestroy()
	{
		MenuMusic.MenuClosed();
		if (_background != null)
		{
			_background.SlideChanged -= OnSlide;
		}
	}

	private void BuildCamera()
	{
		if (!(Camera.main != null))
		{
			GameObject obj = new GameObject("Menu Camera");
			obj.tag = "MainCamera";
			obj.transform.SetParent(base.transform, worldPositionStays: false);
			Camera camera = obj.AddComponent<Camera>();
			camera.clearFlags = CameraClearFlags.Color;
			camera.backgroundColor = Color.black;
			camera.cullingMask = 0;
			obj.AddComponent<AudioListener>();
		}
	}

	private void BuildUI()
	{
		_canvas = MenuTheme.MakeCanvas("Main Menu UI", 10, base.transform);
		RectTransform rectTransform = (RectTransform)_canvas.transform;
		_background = MenuBackground.Create(rectTransform, backgroundsFolder, secondsPerImage, fadeSeconds, shuffle, slowZoom);
		_background.SlideChanged += OnSlide;
		Image image = DeviceUI.Img(rectTransform, new Color(0.005f, 0.012f, 0.025f, 0.93f), MenuTheme.FadeRight, "Left Shade");
		image.rectTransform.anchorMin = Vector2.zero;
		image.rectTransform.anchorMax = new Vector2(0f, 1f);
		image.rectTransform.pivot = new Vector2(0f, 0.5f);
		image.rectTransform.sizeDelta = new Vector2(1250f, 0f);
		Image image2 = DeviceUI.Img(rectTransform, new Color(0f, 0.01f, 0.02f, 0.75f), MenuTheme.FadeUp, "Bottom Shade");
		image2.rectTransform.anchorMin = Vector2.zero;
		image2.rectTransform.anchorMax = new Vector2(1f, 0f);
		image2.rectTransform.pivot = new Vector2(0.5f, 0f);
		image2.rectTransform.sizeDelta = new Vector2(0f, 300f);
		RectTransform rectTransform2 = DeviceUI.Rect(rectTransform, "Main").FillParent();
		_mainGroup = rectTransform2.gameObject.AddComponent<CanvasGroup>();
		_left = DeviceUI.Rect(rectTransform2, "Left Column");
		_left.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(130f, 0f), new Vector2(900f, 860f));
		Text text = DeviceUI.Text(_left, DeviceUI.Track(tagline), MenuTheme.BodyBold, 20, MenuTheme.Accent, TextAnchor.UpperLeft, wrap: false, "Tagline");
		text.rectTransform.TopStrip(40f, 28f);
		DeviceUI.Shadow(text, 1.5f, 0.7f);
		Text text2 = DeviceUI.Text(_left, title, MenuTheme.Title, 84, MenuTheme.Text, TextAnchor.UpperLeft, wrap: true, "Title");
		text2.rectTransform.TopStrip(74f, 200f);
		text2.lineSpacing = 0.9f;
		DeviceUI.AddGlow(text2, MenuTheme.Accent, 0.8f);
		DeviceUI.Shadow(text2, 3f, 0.7f);
		DeviceUI.Img(_left, MenuTheme.Accent, null, "Line").rectTransform.TopStrip(292f, 2f, 0f, 700f);
		DeviceUI.Img(_left, MenuTheme.Hot, null, "Line Tail").rectTransform.TopStrip(292f, 2f, 200f, 640f);
		_list = MenuList.Create(_left, "Menu Items");
		RectTransform obj = (RectTransform)_list.transform;
		Vector2 anchorMin = (obj.anchorMax = new Vector2(0f, 1f));
		obj.anchorMin = anchorMin;
		obj.pivot = new Vector2(0f, 1f);
		obj.anchoredPosition = new Vector2(-26f, -336f);
		obj.sizeDelta = new Vector2(640f, 0f);
		SaveData saveData = SaveSystem.Peek();
		_continue = _list.Add("CONTINUE", ContinueText(saveData), GameFlow.Continue, 34);
		_continue.Interactable = saveData != null;
		_list.Add("NEW GAME", null, OnNewGame, 34);
		_list.Add("OPTIONS", null, OpenOptions, 34);
		_list.Add("QUIT", null, GameFlow.Quit, 34);
		_list.Select((saveData == null) ? 1 : 0);
		DeviceUI.Text(rectTransform2, "v" + Application.version, MenuTheme.Body, 18, MenuTheme.Faint, TextAnchor.LowerLeft, wrap: false, "Version").rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(132f, 34f), new Vector2(300f, 24f));
		DeviceUI.Text(rectTransform2, "ARROWS / MOUSE  SELECT     ENTER  CONFIRM     ESC  BACK", MenuTheme.Body, 17, MenuTheme.Faint, TextAnchor.LowerCenter, wrap: false, "Keys").rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(900f, 24f));
		BuildDots(rectTransform2);
		BuildConfirm(rectTransform);
		_options = OptionsPanel.Create(rectTransform, delegate
		{
			_list.InputEnabled = true;
		});
		_select = CharacterSelectScreen.Create(rectTransform, delegate
		{
			_list.InputEnabled = true;
		}, delegate(CharacterDefinition def)
		{
			_list.InputEnabled = false;
			GameFlow.NewGame((def != null) ? def.Id : null);
		});
		_fadeIn = DeviceUI.Img(rectTransform, Color.black, null, "Fade In");
		_fadeIn.rectTransform.FillParent();
	}

	private static string ContinueText(SaveData save)
	{
		if (save == null)
		{
			return "No saved game yet";
		}
		string text = save.SavedAt.ToString("dd MMM yyyy  HH:mm", CultureInfo.InvariantCulture).ToUpperInvariant() + "   //   " + GameFlow.FormatPlayTime(save.playSeconds) + " played";
		CharacterDefinition characterDefinition = CharacterRoster.Resolve(save.character);
		if (characterDefinition != null)
		{
			text = characterDefinition.displayName.ToUpperInvariant() + "   //   " + text;
		}
		if (!string.IsNullOrEmpty(save.account))
		{
			NetAccount netAccount = NetAccounts.Find(save.account);
			if (netAccount != null)
			{
				text = text + "   //   HSC ID " + netAccount.username + "  " + Bank.Format(netAccount.balance);
			}
		}
		return text;
	}

	private void BuildDots(RectTransform parent)
	{
		int count = _background.Images.Count;
		if (count >= 2)
		{
			RectTransform rectTransform = DeviceUI.Rect(parent, "Slides");
			rectTransform.Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-60f, 42f), new Vector2((float)Mathf.Min(count, 20) * 30f, 4f));
			DeviceUI.HStack(rectTransform, 8f, null, TextAnchor.MiddleRight);
			for (int i = 0; i < Mathf.Min(count, 20); i++)
			{
				Image image = DeviceUI.Img(rectTransform, MenuTheme.Text.Alpha(0.25f), null, "Dot");
				image.Layout(-1f, 22f);
				_dots.Add(image);
			}
			OnSlide(_background.Index);
		}
	}

	private void OnSlide(int index)
	{
		for (int i = 0; i < _dots.Count; i++)
		{
			_dots[i].color = ((i == index) ? MenuTheme.Accent : MenuTheme.Text.Alpha(0.25f));
		}
	}

	private void BuildConfirm(RectTransform root)
	{
		RectTransform rectTransform = DeviceUI.Rect(root, "New Game Confirm").FillParent();
		_confirm = rectTransform.gameObject;
		DeviceUI.Img(rectTransform, new Color(0f, 0.005f, 0.015f, 0.75f), null, "Dim", raycast: true).rectTransform.FillParent();
		RectTransform rectTransform2 = DeviceUI.Panel(rectTransform, MenuTheme.PanelBg, MenuTheme.Hot.Alpha(0.55f), "Panel", DeviceUI.Chamfer).rectTransform;
		rectTransform2.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780f, 360f));
		DeviceUI.Text(rectTransform2, DeviceUI.Track("WARNING"), MenuTheme.BodyBold, 16, MenuTheme.Hot, TextAnchor.UpperLeft).rectTransform.TopStrip(34f, 22f, 48f, 48f);
		DeviceUI.Text(rectTransform2, "START A NEW GAME?", MenuTheme.Title, 34, MenuTheme.Text, TextAnchor.UpperLeft).rectTransform.TopStrip(60f, 46f, 48f, 48f);
		string text = (GameFlow.NewGameErasesAccounts ? "Starting over erases your saved game, including your city network accounts, bank balance and bounty contracts. It can't be undone." : "Starting over erases your saved game. It can't be undone.") + " You'll pick your hunter next; nothing is erased until you press START.";
		DeviceUI.Text(rectTransform2, text, MenuTheme.Body, 23, MenuTheme.Dim, TextAnchor.UpperLeft, wrap: true).rectTransform.TopStrip(124f, 110f, 48f, 48f);
		RectTransform rectTransform3 = DeviceUI.Rect(rectTransform2, "Buttons");
		rectTransform3.anchorMin = new Vector2(0f, 0f);
		rectTransform3.anchorMax = new Vector2(1f, 0f);
		rectTransform3.pivot = new Vector2(0.5f, 0f);
		rectTransform3.offsetMin = new Vector2(48f, 40f);
		rectTransform3.offsetMax = new Vector2(-48f, 92f);
		DeviceUI.HStack(rectTransform3, 16f, null, TextAnchor.MiddleRight);
		DeviceUI.Rect(rectTransform3, "Spacer").Layout(-1f, -1f, 1f);
		DeviceUI.Button(rectTransform3, DeviceUI.Track("CANCEL"), ButtonLook.Outline(MenuTheme.Accent, new Color(0.03f, 0.06f, 0.08f)), CloseConfirm, MenuTheme.Display).Layout(-1f, 220f);
		DeviceUI.Button(rectTransform3, DeviceUI.Track("CHOOSE HUNTER"), ButtonLook.Solid(MenuTheme.Hot, Color.white), delegate
		{
			_confirm.SetActive(value: false);
			OpenCharacterSelect();
		}, MenuTheme.Display).Layout(-1f, 300f);
		_confirm.SetActive(value: false);
	}

	private void OnNewGame()
	{
		if (GameFlow.HasProgress)
		{
			_list.InputEnabled = false;
			_confirm.SetActive(value: true);
			_confirm.transform.SetAsLastSibling();
			_fadeIn.transform.SetAsLastSibling();
		}
		else
		{
			OpenCharacterSelect();
		}
	}

	public static bool StartNewGameToJoin()
	{
		MainMenuController mainMenuController = Object.FindAnyObjectByType<MainMenuController>();
		if (mainMenuController == null || mainMenuController._select == null)
		{
			return false;
		}
		mainMenuController.OnNewGame();
		return true;
	}

	public void OpenCharacterSelect()
	{
		_list.InputEnabled = false;
		SaveData saveData = SaveSystem.Peek();
		_select.Open(saveData?.character);
		_fadeIn.transform.SetAsLastSibling();
	}

	private void CloseConfirm()
	{
		_confirm.SetActive(value: false);
		_list.InputEnabled = true;
	}

	private void OpenOptions()
	{
		_list.InputEnabled = false;
		_options.Open();
		_fadeIn.transform.SetAsLastSibling();
	}

	private void Update()
	{
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		_intro = Mathf.MoveTowards(_intro, 1f, unscaledDeltaTime / 1.1f);
		float t = 1f - Mathf.Pow(1f - _intro, 3f);
		_fadeIn.color = new Color(0f, 0f, 0f, 1f - Mathf.Clamp01(_intro * 1.6f));
		_fadeIn.raycastTarget = _intro < 0.6f;
		_left.anchoredPosition = new Vector2(Mathf.Lerp(70f, 130f, t), 0f);
		_mainGroup.alpha = ((_select != null && _select.IsOpen) ? 0f : Mathf.Clamp01(_intro * 1.4f - 0.15f));
		if (!Cursor.visible || Cursor.lockState != CursorLockMode.None)
		{
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
		}
		Keyboard current = Keyboard.current;
		if (current != null && current.escapeKey.wasPressedThisFrame && !Keybinds.CaptureBusy)
		{
			if (ConfirmOpen)
			{
				CloseConfirm();
			}
			else if (_options.IsOpen)
			{
				_options.Close();
			}
		}
	}
}
