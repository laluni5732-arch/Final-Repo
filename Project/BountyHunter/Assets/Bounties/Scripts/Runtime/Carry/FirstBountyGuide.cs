using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using Progression;
using UnityEngine;
using UnityEngine.UI;

namespace Bounties
{
    /// <summary>
    /// The first time a hunter's bounty goes down (per save), a big card at the top of the screen walks them through
    /// what to do with the body, step by step, ticking each off as it's done:
    ///   1. pick the body up,
    ///   2. get it to a police station (carry it, put it in a car's trunk, or ride a motorbike with it on your back),
    ///   3. hand it over at the front desk.
    /// Keys follow the device in the player's hands (keyboard or controller) and their bindings. It steps aside while
    /// a window is open and goes away for good once the bounty's paid. The HSC Neural OS reads each step out when the
    /// Tutorial Voice Guide is on (Options ▸ Audio).
    ///
    /// Saved in the player's stats (<see cref="Stat"/>: 0 not yet, 1 showing, 2 done), so a save made in between shows
    /// it again. Starts itself.
    /// </summary>
    public sealed class FirstBountyGuide : MonoBehaviour
    {
        /// <summary>PlayerProgress stat: 0 no bounty down yet, 1 guide showing, 2 done (first bounty paid).</summary>
        public const string Stat = "tip-first-bounty";
        /// <summary>How near a police station counts as "got it there" (metres).</summary>
        const float AtStationRange = 45f;
        const float CardW = 1120f;

        static FirstBountyGuide _instance;
        static BountyDefinition _def;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _instance = null; _def = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => Ensure();

        static void Ensure()
        {
            if (_instance != null) return;
            var go = new GameObject("[First Bounty Guide]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<FirstBountyGuide>();
        }

        /// <summary>A contract's target went down (this hunter's or the crew's): the guide comes up the first time.</summary>
        public static void OnBountyDown(BountyDefinition def)
        {
            if (def == null) return;
            if (PlayerProgress.Stat(Stat) >= 2d) return;
            bool first = PlayerProgress.Stat(Stat) < 1d;
            PlayerProgress.SetStatAtLeast(Stat, 1d);
            _def = def;
            Ensure();
            _instance.Restart(first);
        }

        /// <summary>The card is up (or waiting for a body / a window to close).</summary>
        public static bool Pending
        {
            get { double s = PlayerProgress.Stat(Stat); return s >= 1d && s < 2d; }
        }

        /// <summary>For tests: which steps are ticked (bit 0 picked up, 1 at a station, 2 handed over), and whether it shows.</summary>
        public static int DoneMask => _instance != null ? _instance._done : 0;
        public static bool Showing => _instance != null && _instance._canvas != null && _instance._canvas.enabled && _instance._group.alpha > 0.5f;

        /// <summary>
        /// How far down from the top of the screen (in this card's canvas units) the card reaches while it shows, else 0.
        /// The first-car controls card sits under it instead of on top of it when both are up.
        /// </summary>
        public static float BottomEdge =>
            _instance != null && _instance._canvas != null && _instance._canvas.enabled && _instance._panel != null
                ? (-_instance._panel.anchoredPosition.y + _instance._panel.sizeDelta.y) * _instance._group.alpha
                : 0f;

        // ================================================================== state

        int _done;              // bits: 1 picked up, 2 at the station, 4 handed over
        float _finishedAt = -1f;
        bool _subscribed;
        int _voiced;            // bits of the lines already said

        void OnEnable() => Subscribe();

        void OnDisable()
        {
            BountyManager.Paid -= OnPaid;
            _subscribed = false;
        }

        void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            BountyManager.Paid -= OnPaid;
            BountyManager.Paid += OnPaid;
        }

        void Restart(bool first)
        {
            Subscribe();
            _done = 0;
            _finishedAt = -1f;
            _builtVersion = -1;
            if (first) { _voiced = 0; Say(0, LineDown); }
        }

        void OnPaid(BountyDefinition def, long amount)
        {
            if (!Pending) return;
            _done |= 7;
            _finishedAt = Time.unscaledTime;
            PlayerProgress.SetStatAtLeast(Stat, 2d);
            _builtVersion = -1;
            Say(3, LinePaid);
        }

        /// <summary>The body the guide is about: the one that went down, else whichever is out there.</summary>
        static BountyBody Body()
        {
            var b = BountyBody.Find(_def);
            if (b != null) return b;
            var held = BountyBody.CarriedByLocal;
            if (held != null) return held;
            foreach (var x in BountyBody.All.Values) if (x != null) return x;
            return null;
        }

        void Update()
        {
            bool finishing = _finishedAt >= 0f && Time.unscaledTime - _finishedAt < 4f;
            bool pending = (Pending || finishing) && CityPlayerController.Active != null;
            BountyBody body = null;
            if (pending && !finishing)
            {
                body = Body();
                if (body == null && (_def == null || BountyManager.ProofCount(_def) == 0)) pending = false;   // nothing out there (called off): wait for the next one
                if (body != null) _def = body.Definition;
                Track(body);
            }
            bool show = pending && !CityPlayerController.UIWantsCursor && Time.timeScale > 0f;
            if (show && _canvas == null) Build();
            if (_canvas == null) return;

            _alpha = Mathf.MoveTowards(_alpha, show ? 1f : 0f, Time.unscaledDeltaTime * (show ? 4f : 2f));
            _group.alpha = _alpha;
            bool visible = _alpha > 0.001f;
            if (_canvas.enabled != visible) _canvas.enabled = visible;
            if (!visible) return;

            bool pad = Keybinds.UsingGamepad && Keybinds.GamepadConnected;
            int state = _done | (finishing ? 8 : 0) | (body != null && body.HeldByLocal ? 16 : 0) | (body != null && body.Mode == BodyMode.Trunk ? 32 : 0);
            if (_builtVersion != Keybinds.Version || _builtPad != pad || _builtAccess != UIAccess.Version || _builtState != state) Refresh(pad, state);
            float slide = (1f - Mathf.SmoothStep(0f, 1f, _alpha)) * 18f;
            _panel.anchoredPosition = new Vector2(0f, -104f + slide);
            if (_pulse != null)
            {
                float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f);
                _pulse.color = HUDTheme.Accent.Alpha(0.25f + 0.35f * k);
            }
        }

        /// <summary>Ticks steps off from what's happening.</summary>
        void Track(BountyBody body)
        {
            if (body == null) return;
            bool secured = body.HeldByLocal || BountyManager.BodySecured(body.Definition) ||
                           (body.Mode == BodyMode.Trunk && body.Vehicle != null && Near(body.Vehicle.transform.position, 12f));
            if (secured && (_done & 1) == 0)
            {
                _done |= 1;
                Say(1, LinePicked);
            }
            if ((_done & 1) != 0 && (_done & 2) == 0 && (body.HeldByLocal || BountyManager.BodySecured(body.Definition)))
            {
                var pc = CityPlayerController.Active;
                var st = BountyManager.NearestStation != null && pc != null ? BountyManager.NearestStation(pc.transform.position) : null;
                if (st.HasValue && (st.Value - pc.transform.position).sqrMagnitude < AtStationRange * AtStationRange)
                {
                    _done |= 2;
                    Say(2, LineStation);
                }
            }
        }

        static bool Near(Vector3 p, float r)
        {
            var pc = CityPlayerController.Active;
            return pc != null && (pc.transform.position - p).sqrMagnitude < r * r;
        }

        // ================================================================== voice (HSC Neural OS)

        const string LineDown = "Target down. HSC pays for the body, not the kill. Pick it up and bring it to a police station.";
        const string LinePicked = "Body secured. Carry it, put it in a car's trunk, or ride a motorbike with it on your back. Follow the waypoint to the police station.";
        const string LineStation = "Police station ahead. Carry the body to the front desk and hand it over to the sergeant.";
        const string LinePaid = "Bounty paid. That's the job, hunter.";

        [Voices.VoiceScript]
        static IEnumerable<Voices.ScriptedLine> Script()
        {
            const string w = "First bounty guide: the Neural OS explains turning a body in";
            yield return new Voices.ScriptedLine(Voices.VoiceCast.System, LineDown, null, w);
            yield return new Voices.ScriptedLine(Voices.VoiceCast.System, LinePicked, null, w);
            yield return new Voices.ScriptedLine(Voices.VoiceCast.System, LineStation, null, w);
            yield return new Voices.ScriptedLine(Voices.VoiceCast.System, LinePaid, null, w);
        }

        static bool VoiceOn
        {
            get
            {
                try { return GameMenu.GameSettings.Current.tutorialVoice; }
                catch { return true; }
            }
        }

        Voices.VoiceLine _speaking;

        void Say(int bit, string line)
        {
            if ((_voiced & (1 << bit)) != 0) return;
            _voiced |= 1 << bit;
            if (!VoiceOn || string.IsNullOrEmpty(line)) return;
            try
            {
                if (_speaking != null && !_speaking.Done) _speaking.Stop();
                _speaking = Voices.Voice.Say(Voices.VoiceCast.System, line);
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        // ================================================================== content

        Canvas _canvas;
        CanvasGroup _group;
        RectTransform _panel;
        Text _title, _device, _foot;
        readonly Text[] _stepTitle = new Text[3];
        readonly Text[] _stepText = new Text[3];
        readonly Image[] _box = new Image[3], _tick = new Image[3];
        readonly RectTransform[] _row = new RectTransform[3];
        Image _pulse;
        float _alpha;
        int _builtVersion = -1, _builtAccess = -1, _builtState = -1;
        bool _builtPad;

        void Refresh(bool pad, int state)
        {
            _builtAccess = UIAccess.Version;
            _builtVersion = Keybinds.Version;
            _builtPad = pad;
            _builtState = state;
            string k = HUDTheme.Hex(HUDTheme.Accent);
            string Key(string name) => "<color=#" + k + "><b>" + name + "</b></color>";
            string N(GameAction a) => Key(pad ? Keybinds.PadName(a) : Keybinds.KeyName(a));
            bool finished = (state & 8) != 0;
            bool inTrunk = (state & 32) != 0;
            string who = _def != null ? _def.subjectName : "the target";

            _title.text = DeviceUI.Track(finished ? "BOUNTY TURNED IN" : "FIRST BOUNTY DOWN  //  WHAT NOW");
            _device.text = DeviceUI.Track(pad ? "CONTROLLER" : "KEYBOARD & MOUSE");

            string[] titles = { "PICK UP THE BODY", "GET IT TO A POLICE STATION", "HAND IT OVER AT THE FRONT DESK" };
            string[] texts =
            {
                $"Walk up to {who}'s body and press {N(GameAction.Interact)}. Your character crouches and lifts it onto their shoulder.",
                $"Follow the <color=#{HUDTheme.Hex(HUDTheme.Warn)}><b>POLICE STATION</b></color> waypoint. Carry it on foot (slower, no weapons), " +
                $"put it in a car's trunk ({N(GameAction.Interact)} at the back of the car, or just get in), or ride a motorbike with it on your back." +
                (inTrunk ? $" Take it back out of the trunk with {N(GameAction.Interact)} at the back of the car." : ""),
                $"Carry it inside to the desk sergeant and press {N(GameAction.Interact)}, or put it down at the desk ({N(GameAction.DropItem)}). HSC pays straight into your bank.",
            };
            int current = (_done & 1) == 0 ? 0 : (_done & 2) == 0 ? 1 : (_done & 4) == 0 ? 2 : 3;
            if (current == 1 && (state & 16) == 0 && !inTrunk) current = 0;   // put it down on the way: pick it up again
            float y = -52f;
            for (int i = 0; i < 3; i++)
            {
                bool done = (_done & (1 << i)) != 0 && !(i == 0 && current == 0);
                bool now = i == current;
                _stepTitle[i].text = (i + 1) + "  " + DeviceUI.Track(titles[i]) + (done ? "   <color=#" + HUDTheme.Hex(HUDTheme.Heal) + ">DONE</color>" : "");
                _stepTitle[i].color = now ? Color.white : done ? HUDTheme.TextDim : HUDTheme.TextDim.Alpha(0.85f);
                _stepText[i].text = texts[i];
                _stepText[i].color = now ? HUDTheme.TextMain : HUDTheme.TextDim.Alpha(done ? 0.7f : 0.9f);
                _tick[i].enabled = done;
                _box[i].color = (now ? HUDTheme.Accent : HUDTheme.TextDim).Alpha(now ? 0.9f : 0.5f);
                if (now && _pulse != null) _pulse.rectTransform.SetParent(_box[i].rectTransform, false);
                if (_pulse != null && now) _pulse.enabled = true;

                // Wrap the detail line and stack the rows (bigger text in Options ▸ Interface makes more lines).
                var tr = _stepText[i].rectTransform;
                tr.sizeDelta = new Vector2(CardW - 110f, 30f);
                float th = Mathf.Ceil(Mathf.Max(24f, _stepText[i].preferredHeight));
                tr.sizeDelta = new Vector2(CardW - 110f, th);
                float rowH = 32f + th + 10f;
                _row[i].anchoredPosition = new Vector2(0f, y);
                _row[i].sizeDelta = new Vector2(CardW - 40f, rowH);
                y -= rowH + 6f;
            }
            if (_pulse != null && current > 2) _pulse.enabled = false;
            _foot.text = finished
                ? "That's the job. Every bounty works this way: take the body to the police."
                : $"Put the body down any time with {N(GameAction.DropItem)} (or {N(GameAction.Interact)} with nothing in front of you).";
            float footH = Mathf.Ceil(Mathf.Max(22f, _foot.preferredHeight));
            _foot.rectTransform.sizeDelta = new Vector2(CardW - 40f, footH);
            _panel.sizeDelta = new Vector2(CardW, -y + 6f + footH + 16f);
        }

        // ================================================================== build

        void Build()
        {
            var go = new GameObject("First Bounty Guide", typeof(RectTransform)) { layer = 5 };
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 56;   // just above the game HUD (50) and the first-car card, below windows and menus
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            UIAccess.MarkHud(scaler);   // HUD Size scales it
            _group = go.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            var accent = HUDTheme.Accent;
            _panel = HUDTheme.Rect("Card", go.transform).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(CardW, 300f));
            var glow = DeviceUI.Img(_panel, accent.Alpha(0.08f), DeviceUI.Glow, "Glow");
            glow.rectTransform.FillParent(-40f, -30f, -40f, -30f);
            var bg = DeviceUI.Img(_panel, new Color(0.015f, 0.022f, 0.035f, 0.92f), DeviceUI.Chamfer, "Back");
            bg.rectTransform.FillParent();
            var frame = DeviceUI.Img(_panel, accent.Alpha(0.6f), DeviceUI.ChamferBorder, "Frame");
            frame.rectTransform.FillParent();
            var bar = DeviceUI.Img(_panel, HUDTheme.Warn, null, "Accent Bar");
            bar.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -16f), new Vector2(4f, 22f));

            _title = DeviceUI.Text(_panel, "", DeviceFonts.Display, 18, Color.white, TextAnchor.MiddleLeft, false, "Title");
            _title.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -12f), new Vector2(700f, 30f));
            _device = DeviceUI.Text(_panel, "", DeviceFonts.Display, 13, accent, TextAnchor.MiddleRight, false, "Device");
            _device.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-26f, -12f), new Vector2(360f, 30f));

            for (int i = 0; i < 3; i++)
            {
                var row = HUDTheme.Rect("Step " + (i + 1), _panel).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -52f - i * 80f), new Vector2(CardW - 40f, 74f));
                _row[i] = row;
                _box[i] = DeviceUI.Img(row, accent, DeviceUI.ChamferBorder, "Box");
                _box[i].rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -4f), new Vector2(26f, 26f));
                _tick[i] = DeviceUI.Img(_box[i].rectTransform, HUDTheme.Heal, DeviceUI.Chamfer, "Tick");
                _tick[i].rectTransform.FillParent(5f, 5f, 5f, 5f);
                _tick[i].enabled = false;

                _stepTitle[i] = DeviceUI.Text(row, "", DeviceFonts.BodyBold, 22, Color.white, TextAnchor.MiddleLeft, false, "Title");
                _stepTitle[i].rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(54f, -2f), new Vector2(CardW - 110f, 30f));
                HUDTheme.AddShadow(_stepTitle[i], 1.5f, 0.9f);
                _stepText[i] = DeviceUI.Text(row, "", DeviceFonts.Body, 19, HUDTheme.TextMain, TextAnchor.UpperLeft, true, "Text");
                _stepText[i].rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(54f, -34f), new Vector2(CardW - 110f, 30f));
                _stepText[i].lineSpacing = 1.1f;
                HUDTheme.AddShadow(_stepText[i], 1.2f, 0.8f);
            }
            _pulse = DeviceUI.Img(_box[0].rectTransform, accent.Alpha(0.4f), DeviceUI.Glow, "Pulse");
            _pulse.rectTransform.FillParent(-10f, -10f, -10f, -10f);

            _foot = DeviceUI.Text(_panel, "", DeviceFonts.Body, 17, HUDTheme.TextDim, TextAnchor.MiddleCenter, true, "Hint");
            _foot.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(CardW - 40f, 24f));

            _canvas.enabled = false;
            _alpha = 0f;
            _builtVersion = -1;
        }

        // ================================================================== for tests

        /// <summary>For tests: puts the guide up for <paramref name="def"/> as if it had just gone down (fresh progress only).</summary>
        public static void ShowForTest(BountyDefinition def) => OnBountyDown(def);
    }
}
