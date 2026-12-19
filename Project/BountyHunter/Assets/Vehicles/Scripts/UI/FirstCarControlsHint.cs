using System.Text;
using CyberpunkCity;
using Devices;
using GameHUD;
using Progression;
using UnityEngine;
using UnityEngine.UI;

namespace Vehicles
{
    /// <summary>
    /// After the player's first car (or motorbike) purchase, a driving-controls card sits at the top of the screen
    /// for whatever they're holding: keyboard keys (read from Options ▸ Controls) or controller buttons. It
    /// switches live if they change device, steps aside while a window is open, and fades away for good once
    /// they're at the wheel of a vehicle that's moving. The progress is saved in the player's stats
    /// (<see cref="Stat"/>: 0 no car yet, 1 waiting to drive, 2 done), so a save made in between shows it again.
    /// Starts itself; nothing to set up.
    /// </summary>
    public sealed class FirstCarControlsHint : MonoBehaviour
    {
        /// <summary>PlayerProgress stat: 0 never bought, 1 bought but not driven yet (card showing), 2 done.</summary>
        public const string Stat = "tip-car-controls";
        /// <summary>Speed (m/s) at the wheel that counts as "driving off".</summary>
        const float MovingSpeed = 1.5f;
        const float CardW = 1060f;

        static FirstCarControlsHint _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            OwnedCars.Bought -= OnBought;
            OwnedCars.Bought += OnBought;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => Ensure();

        static void Ensure()
        {
            if (_instance != null) return;
            var go = new GameObject("[First Car Controls]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<FirstCarControlsHint>();
        }

        static void OnBought(OwnedCarData car)
        {
            if (PlayerProgress.Stat(Stat) >= 1d) return;
            // Only the very first vehicle: a save that already had cars when this arrived skips the card.
            PlayerProgress.SetStatAtLeast(Stat, OwnedCars.Count <= 1 ? 1d : 2d);
            Ensure();
        }

        /// <summary>The card is up (or waiting for a window to close).</summary>
        public static bool Pending
        {
            get { double s = PlayerProgress.Stat(Stat); return s >= 1d && s < 2d; }
        }

        /// <summary>For tests: put the card up as if the first car had just been bought (fresh progress only).</summary>
        public static void ShowForTest()
        {
            PlayerProgress.SetStatAtLeast(Stat, 1d);
            Ensure();
        }

        Canvas _canvas;
        CanvasGroup _group;
        RectTransform _panel;
        Text _title, _device, _rows, _foot;
        float _alpha;
        int _builtVersion = -1;
        int _builtAccess = -1;
        bool _builtPad;

        void Update()
        {
            bool pending = Pending && CityPlayerController.Active != null;
            if (pending)
            {
                var drv = CityPlayerDriver.Local;
                if (drv != null && drv.InVehicle && !drv.IsPassenger && drv.Vehicle != null && drv.Vehicle.Speed > MovingSpeed)
                {
                    PlayerProgress.SetStatAtLeast(Stat, 2d);   // driving off: never again
                    pending = false;
                }
            }
            bool show = pending && !CityPlayerController.UIWantsCursor && Time.timeScale > 0f;
            if (show && _canvas == null) Build();
            if (_canvas == null) return;

            _alpha = Mathf.MoveTowards(_alpha, show ? 1f : 0f, Time.unscaledDeltaTime * (show ? 4f : 2.5f));
            _group.alpha = _alpha;
            bool visible = _alpha > 0.001f;
            if (_canvas.enabled != visible) _canvas.enabled = visible;
            if (!visible) return;

            bool pad = Keybinds.UsingGamepad && Keybinds.GamepadConnected;
            if (_builtVersion != Keybinds.Version || _builtPad != pad || _builtAccess != UIAccess.Version) Refresh(pad);
            float slide = (1f - Mathf.SmoothStep(0f, 1f, _alpha)) * 18f;
            // The first-bounty guide uses the same spot: when it's up, sit just under it instead of on top of it.
            float top = Mathf.Max(104f, Bounties.FirstBountyGuide.BottomEdge + 12f);
            _panel.anchoredPosition = new Vector2(0f, -top + slide);
        }

        // ================================================================== content

        void Refresh(bool pad)
        {
            _builtAccess = UIAccess.Version;
            _builtVersion = Keybinds.Version;
            _builtPad = pad;
            string k = HUDTheme.Hex(HUDTheme.Accent);
            string Key(string name) => "<color=#" + k + "><b>" + name + "</b></color>";
            string N(GameAction a) => Key(Keybinds.Name(a));

            _device.text = DeviceUI.Track(pad ? "CONTROLLER" : "KEYBOARD & MOUSE");
            var sb = new StringBuilder(256);
            sb.Append(N(GameAction.Accelerate)).Append(" Throttle     ")
              .Append(N(GameAction.BrakeReverse)).Append(" Brake / Reverse     ")
              .Append(Key(Keybinds.SteerPrompt())).Append(" Steer     ")
              .Append(N(GameAction.Handbrake)).Append(" Handbrake\n")
              .Append(N(GameAction.ExitVehicle)).Append(" Get out     ")
              .Append(N(GameAction.CarCamera)).Append(" Camera     ")
              .Append(N(GameAction.Headlights)).Append(" Lights     ")
              .Append(N(GameAction.Horn)).Append(" Horn     ")
              .Append(N(GameAction.FlipCar)).Append(" Flip over     ")
              .Append(Key(Keybinds.LookPrompt())).Append(" Look around");
            _rows.text = sb.ToString();
            _foot.text = "Walk up to your new ride and press " + N(GameAction.Interact) + " to get in. This card goes away once you drive off.";

            // Wrap to the card and grow it to fit (bigger text in Options ▸ Interface makes more lines).
            float rowsH = Mathf.Ceil(Mathf.Max(30f, _rows.preferredHeight));
            float footH = Mathf.Ceil(Mathf.Max(22f, _foot.preferredHeight));
            _rows.rectTransform.sizeDelta = new Vector2(CardW - 40f, rowsH);
            _foot.rectTransform.sizeDelta = new Vector2(CardW - 40f, footH);
            _panel.sizeDelta = new Vector2(CardW, 48f + rowsH + 12f + footH + 14f);
        }

        // ================================================================== build

        void Build()
        {
            var go = new GameObject("First Car Controls", typeof(RectTransform)) { layer = 5 };
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 55;   // just above the game HUD (50), below windows and menus
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            GameHUD.UIAccess.MarkHud(scaler);   // HUD Size scales it
            _group = go.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            var accent = HUDTheme.Accent;
            _panel = HUDTheme.Rect("Card", go.transform).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(CardW, 150f));
            var glow = DeviceUI.Img(_panel, accent.Alpha(0.08f), DeviceUI.Glow, "Glow");
            glow.rectTransform.FillParent(-40f, -30f, -40f, -30f);
            var bg = DeviceUI.Img(_panel, new Color(0.015f, 0.022f, 0.035f, 0.9f), DeviceUI.Chamfer, "Back");
            bg.rectTransform.FillParent();
            var frame = DeviceUI.Img(_panel, accent.Alpha(0.55f), DeviceUI.ChamferBorder, "Frame");
            frame.rectTransform.FillParent();
            var bar = DeviceUI.Img(_panel, accent, null, "Accent Bar");
            bar.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -16f), new Vector2(4f, 22f));

            _title = DeviceUI.Text(_panel, DeviceUI.Track("DRIVING CONTROLS"), DeviceFonts.Display, 16, Color.white, TextAnchor.MiddleLeft, false, "Title");
            _title.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -12f), new Vector2(520f, 30f));
            _device = DeviceUI.Text(_panel, "", DeviceFonts.Display, 13, accent, TextAnchor.MiddleRight, false, "Device");
            _device.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-26f, -12f), new Vector2(400f, 30f));

            _rows = DeviceUI.Text(_panel, "", DeviceFonts.BodyBold, 22, Color.white, TextAnchor.MiddleCenter, true, "Controls");
            _rows.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -48f), new Vector2(CardW - 40f, 60f));
            _rows.lineSpacing = 1.15f;
            HUDTheme.AddShadow(_rows, 1.5f, 0.9f);

            _foot = DeviceUI.Text(_panel, "", DeviceFonts.Body, 17, HUDTheme.TextDim, TextAnchor.MiddleCenter, true, "Hint");
            _foot.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(CardW - 40f, 24f));

            _canvas.enabled = false;
            _alpha = 0f;
            _builtVersion = -1;
        }
    }
}
