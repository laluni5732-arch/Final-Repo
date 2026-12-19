using System.Collections.Generic;
using System.Globalization;
using CyberpunkCity;
using Devices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameMenu
{
    /// <summary>
    /// The home screen: Continue / New Game / Options / Quit over a background slideshow. Put it on one object in the
    /// main menu scene (Tools ▸ Main Menu ▸ Rebuild Main Menu Scene does that); everything else is built in code.
    ///
    /// Backgrounds: drop .png files into Assets/MainMenu/Resources/MenuBackgrounds. One file = always that one;
    /// several = they cross-fade in file-name order (or shuffled), <see cref="secondsPerImage"/> each.
    /// </summary>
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
        public string backgroundsFolder = MenuBackground.DefaultFolder;
        [Min(1f), Tooltip("How long each image stays up when there are several.")]
        public float secondsPerImage = 8f;
        [Min(0f), Tooltip("Cross-fade time between images.")]
        public float fadeSeconds = 1.5f;
        [Tooltip("Random order instead of file-name order.")]
        public bool shuffle;
        [Tooltip("Slow zoom / drift on the images.")]
        public bool slowZoom = true;

        Canvas _canvas;
        CanvasGroup _mainGroup;
        RectTransform _left;
        MenuBackground _background;
        MenuList _list;
        MenuEntry _continue;
        OptionsPanel _options;
        Characters.CharacterSelectScreen _select;
        GameObject _confirm;
        Image _fadeIn;
        readonly List<Image> _dots = new List<Image>();
        float _intro;

        public MenuBackground Background => _background;
        public OptionsPanel Options => _options;
        public Characters.CharacterSelectScreen CharacterSelect => _select;
        public bool ConfirmOpen => _confirm != null && _confirm.activeSelf;

        void Awake()
        {
            GameFlow.MenuScene = gameObject.scene.name;
            if (!string.IsNullOrEmpty(gameScene)) GameFlow.GameScene = gameScene;
            GameRuntime.Ensure();
            MenuMusic.Ensure();
            MenuMusic.MenuOpened();   // music plays while this menu is up (fades out when a game loads)

            // Coming back from the game: make sure nothing is left paused or captured.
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

        void OnDestroy()
        {
            MenuMusic.MenuClosed();
            if (_background != null) _background.SlideChanged -= OnSlide;
        }

        void BuildCamera()
        {
            if (Camera.main != null) return;
            var camGo = new GameObject("Menu Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.cullingMask = 0;
            camGo.AddComponent<AudioListener>();   // UI sounds need a listener
        }

        // ================================================================== UI

        void BuildUI()
        {
            _canvas = MenuTheme.MakeCanvas("Main Menu UI", 10, transform);
            var root = (RectTransform)_canvas.transform;

            _background = MenuBackground.Create(root, backgroundsFolder, secondsPerImage, fadeSeconds, shuffle, slowZoom);
            _background.SlideChanged += OnSlide;

            // Readability: dark gradient behind the menu on the left, and along the bottom.
            var left = DeviceUI.Img(root, new Color(0.005f, 0.012f, 0.025f, 0.93f), MenuTheme.FadeRight, "Left Shade");
            left.rectTransform.anchorMin = Vector2.zero;
            left.rectTransform.anchorMax = new Vector2(0f, 1f);
            left.rectTransform.pivot = new Vector2(0f, 0.5f);
            left.rectTransform.sizeDelta = new Vector2(1250f, 0f);
            var bottom = DeviceUI.Img(root, new Color(0f, 0.01f, 0.02f, 0.75f), MenuTheme.FadeUp, "Bottom Shade");
            bottom.rectTransform.anchorMin = Vector2.zero;
            bottom.rectTransform.anchorMax = new Vector2(1f, 0f);
            bottom.rectTransform.pivot = new Vector2(0.5f, 0f);
            bottom.rectTransform.sizeDelta = new Vector2(0f, 300f);

            var main = DeviceUI.Rect(root, "Main").FillParent();
            _mainGroup = main.gameObject.AddComponent<CanvasGroup>();

            _left = DeviceUI.Rect(main, "Left Column");
            _left.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(130f, 0f), new Vector2(900f, 860f));

            var kicker = DeviceUI.Text(_left, DeviceUI.Track(tagline), MenuTheme.BodyBold, 20, MenuTheme.Accent, TextAnchor.UpperLeft, false, "Tagline");
            kicker.rectTransform.TopStrip(40f, 28f);
            DeviceUI.Shadow(kicker, 1.5f, 0.7f);
            var titleText = DeviceUI.Text(_left, title, MenuTheme.Title, 84, MenuTheme.Text, TextAnchor.UpperLeft, true, "Title");
            titleText.rectTransform.TopStrip(74f, 200f);
            titleText.lineSpacing = 0.9f;
            DeviceUI.AddGlow(titleText, MenuTheme.Accent, 0.8f);
            DeviceUI.Shadow(titleText, 3f, 0.7f);
            var line = DeviceUI.Img(_left, MenuTheme.Accent, null, "Line");
            line.rectTransform.TopStrip(292f, 2f, 0f, 700f);
            var lineGlow = DeviceUI.Img(_left, MenuTheme.Hot, null, "Line Tail");
            lineGlow.rectTransform.TopStrip(292f, 2f, 200f, 640f);

            _list = MenuList.Create(_left, "Menu Items");
            var lrt = (RectTransform)_list.transform;
            lrt.anchorMin = lrt.anchorMax = new Vector2(0f, 1f);
            lrt.pivot = new Vector2(0f, 1f);
            lrt.anchoredPosition = new Vector2(-26f, -336f);
            lrt.sizeDelta = new Vector2(640f, 0f);

            var save = SaveSystem.Peek();
            _continue = _list.Add("CONTINUE", ContinueText(save), GameFlow.Continue, 34);
            _continue.Interactable = save != null;
            _list.Add("NEW GAME", null, OnNewGame, 34);
            _list.Add("OPTIONS", null, OpenOptions, 34);
            _list.Add("QUIT", null, GameFlow.Quit, 34);
            _list.Select(save != null ? 0 : 1);

            // Footer: version (left), slideshow position (right).
            var version = DeviceUI.Text(main, "v" + Application.version, MenuTheme.Body, 18, MenuTheme.Faint, TextAnchor.LowerLeft, false, "Version");
            version.rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(132f, 34f), new Vector2(300f, 24f));
            var keys = DeviceUI.Text(main, "ARROWS / MOUSE  SELECT     ENTER  CONFIRM     ESC  BACK", MenuTheme.Body, 17, MenuTheme.Faint, TextAnchor.LowerCenter, false, "Keys");
            keys.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(900f, 24f));
            BuildDots(main);

            BuildConfirm(root);
            _options = OptionsPanel.Create(root, () => _list.InputEnabled = true);
            _select = Characters.CharacterSelectScreen.Create(root, () => _list.InputEnabled = true, def =>
            {
                _list.InputEnabled = false;
                GameFlow.NewGame(def != null ? def.Id : null);
            });

            _fadeIn = DeviceUI.Img(root, Color.black, null, "Fade In");
            _fadeIn.rectTransform.FillParent();
        }

        static string ContinueText(SaveData save)
        {
            if (save == null) return "No saved game yet";
            var when = save.SavedAt.ToString("dd MMM yyyy  HH:mm", CultureInfo.InvariantCulture).ToUpperInvariant();
            string text = when + "   //   " + GameFlow.FormatPlayTime(save.playSeconds) + " played";
            var character = Characters.CharacterRoster.Resolve(save.character);
            if (character != null) text = character.displayName.ToUpperInvariant() + "   //   " + text;
            if (!string.IsNullOrEmpty(save.account))
            {
                var acc = NetAccounts.Find(save.account);
                if (acc != null) text += "   //   HSC ID " + acc.username + "  " + Bank.Format(acc.balance);
            }
            return text;
        }

        void BuildDots(RectTransform parent)
        {
            int n = _background.Images.Count;
            if (n < 2) return;
            var row = DeviceUI.Rect(parent, "Slides");
            row.Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-60f, 42f), new Vector2(Mathf.Min(n, 20) * 30f, 4f));
            DeviceUI.HStack(row, 8f, null, TextAnchor.MiddleRight);
            for (int i = 0; i < Mathf.Min(n, 20); i++)
            {
                var d = DeviceUI.Img(row, MenuTheme.Text.Alpha(0.25f), null, "Dot");
                d.Layout(-1f, 22f);
                _dots.Add(d);
            }
            OnSlide(_background.Index);
        }

        void OnSlide(int index)
        {
            for (int i = 0; i < _dots.Count; i++) _dots[i].color = i == index ? MenuTheme.Accent : MenuTheme.Text.Alpha(0.25f);
        }

        void BuildConfirm(RectTransform root)
        {
            var rt = DeviceUI.Rect(root, "New Game Confirm").FillParent();
            _confirm = rt.gameObject;
            var dim = DeviceUI.Img(rt, new Color(0f, 0.005f, 0.015f, 0.75f), null, "Dim", raycast: true);
            dim.rectTransform.FillParent();
            var panel = DeviceUI.Panel(rt, MenuTheme.PanelBg, MenuTheme.Hot.Alpha(0.55f), "Panel", DeviceUI.Chamfer).rectTransform;
            panel.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780f, 360f));

            var kicker = DeviceUI.Text(panel, DeviceUI.Track("WARNING"), MenuTheme.BodyBold, 16, MenuTheme.Hot, TextAnchor.UpperLeft);
            kicker.rectTransform.TopStrip(34f, 22f, 48f, 48f);
            var title = DeviceUI.Text(panel, "START A NEW GAME?", MenuTheme.Title, 34, MenuTheme.Text, TextAnchor.UpperLeft);
            title.rectTransform.TopStrip(60f, 46f, 48f, 48f);
            string body = (GameFlow.NewGameErasesAccounts
                ? "Starting over erases your saved game, including your city network accounts, bank balance and bounty contracts. It can't be undone."
                : "Starting over erases your saved game. It can't be undone.") + " You'll pick your hunter next; nothing is erased until you press START.";
            var text = DeviceUI.Text(panel, body, MenuTheme.Body, 23, MenuTheme.Dim, TextAnchor.UpperLeft, true);
            text.rectTransform.TopStrip(124f, 110f, 48f, 48f);

            var buttons = DeviceUI.Rect(panel, "Buttons");
            buttons.anchorMin = new Vector2(0f, 0f);
            buttons.anchorMax = new Vector2(1f, 0f);
            buttons.pivot = new Vector2(0.5f, 0f);
            buttons.offsetMin = new Vector2(48f, 40f);
            buttons.offsetMax = new Vector2(-48f, 92f);
            DeviceUI.HStack(buttons, 16f, null, TextAnchor.MiddleRight);
            var spacer = DeviceUI.Rect(buttons, "Spacer");
            spacer.Layout(-1f, -1f, 1f);
            var cancel = DeviceUI.Button(buttons, DeviceUI.Track("CANCEL"), ButtonLook.Outline(MenuTheme.Accent, new Color(0.03f, 0.06f, 0.08f)), CloseConfirm, MenuTheme.Display, 15);
            cancel.Layout(-1f, 220f);
            var start = DeviceUI.Button(buttons, DeviceUI.Track("CHOOSE HUNTER"), ButtonLook.Solid(MenuTheme.Hot, Color.white), () =>
            {
                _confirm.SetActive(false);
                OpenCharacterSelect();
            }, MenuTheme.Display, 15);
            start.Layout(-1f, 300f);
            _confirm.SetActive(false);
        }

        // ================================================================== actions

        void OnNewGame()
        {
            if (GameFlow.HasProgress)
            {
                _list.InputEnabled = false;
                _confirm.SetActive(true);
                _confirm.transform.SetAsLastSibling();
                _fadeIn.transform.SetAsLastSibling();
            }
            else OpenCharacterSelect();
        }

        /// <summary>
        /// Co-op: joining a friend's world without a game of your own yet. You pick your hunter first (and play the intro
        /// and the tutorial in your apartment in their world, then join them), the same as a New Game.
        /// </summary>
        public static bool StartNewGameToJoin()
        {
            var menu = FindAnyObjectByType<MainMenuController>();
            if (menu == null || menu._select == null) return false;
            menu.OnNewGame();
            return true;
        }

        /// <summary>The character select screen; START there erases the old game and starts the new one.</summary>
        public void OpenCharacterSelect()
        {
            _list.InputEnabled = false;
            var save = SaveSystem.Peek();
            _select.Open(save?.character);
            _fadeIn.transform.SetAsLastSibling();
        }

        void CloseConfirm()
        {
            _confirm.SetActive(false);
            _list.InputEnabled = true;
        }

        void OpenOptions()
        {
            _list.InputEnabled = false;
            _options.Open();
            _fadeIn.transform.SetAsLastSibling();
        }

        // ================================================================== per frame

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _intro = Mathf.MoveTowards(_intro, 1f, dt / 1.1f);
            float e = 1f - Mathf.Pow(1f - _intro, 3f);
            _fadeIn.color = new Color(0f, 0f, 0f, 1f - Mathf.Clamp01(_intro * 1.6f));
            _fadeIn.raycastTarget = _intro < 0.6f;
            _left.anchoredPosition = new Vector2(Mathf.Lerp(70f, 130f, e), 0f);
            // The character select screen takes over the whole screen: hide the menu behind it.
            _mainGroup.alpha = _select != null && _select.IsOpen ? 0f : Mathf.Clamp01(_intro * 1.4f - 0.15f);

            if (!Cursor.visible || Cursor.lockState != CursorLockMode.None)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && !Keybinds.CaptureBusy)
            {
                if (ConfirmOpen) CloseConfirm();
                else if (_options.IsOpen) _options.Close();
                // The character select screen handles its own Esc.
            }
        }
    }
}
