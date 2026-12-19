using System;
using System.Collections;
using System.Collections.Generic;
using CyberpunkCity;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Devices
{
    public enum CallState { None, Ringing, Dialing, Talking }
    public enum CallResult { Finished, Missed, Declined, HungUp, NoAnswer }

    /// <summary>
    /// Armband phone calls. Incoming calls ring (a card on the right of the screen, the ring tone) until you press the
    /// Armband key (B) to answer, or they go to voicemail. Outgoing calls come from the Contacts app. While a call
    /// is on, both sides are spoken (the contact through the armband) with subtitles at the bottom of the screen.
    /// Calls that come in while one is on (or while <see cref="Hold"/> is set, e.g. in a cutscene) wait their turn.
    /// </summary>
    public static class PhoneCall
    {
        public static CallState State { get; private set; }
        public static Contact Contact { get; private set; }
        public static bool Busy => State != CallState.None;
        /// <summary>The line being said right now (empty between lines).</summary>
        public static string CurrentLine { get; private set; } = "";
        public static bool CurrentIsPlayer { get; private set; }
        /// <summary>Seconds since the call was picked up.</summary>
        public static float Elapsed { get; private set; }
        /// <summary>Seconds left before a ringing call goes to voicemail.</summary>
        public static float RingLeft { get; private set; }

        /// <summary>Holds incoming calls back (cutscenes): they ring once it's cleared.</summary>
        public static bool Hold;

        /// <summary>The hunter's own voice on calls (null = <see cref="Voices.VoiceCast.Player"/>).</summary>
        public static Func<Voices.VoiceProfile> PlayerVoice;
        /// <summary>The hunter's name in subtitles.</summary>
        public static string PlayerName = "YOU";

        public static event Action<CallState> StateChanged;
        /// <summary>A call ended (contact, how).</summary>
        public static event Action<Contact, CallResult> Ended;

        sealed class Pending
        {
            public Contact contact;
            public List<CallLine> lines;
            public Action<CallResult> done;
            public float ring;
            public bool voicemail;
            public bool outgoing;
        }

        static readonly Queue<Pending> Queue = new Queue<Pending>();
        static Pending _current;
        static Runner _runner;
        static bool _answer, _stop;
        static CallResult _stopAs;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            State = CallState.None;
            Contact = null;
            CurrentLine = "";
            Queue.Clear();
            _current = null;
            _runner = null;
            Hold = false;
            PlayerVoice = null;
            PlayerName = "YOU";
            StateChanged = null;
            Ended = null;
        }

        // ------------------------------------------------------------------ API

        public static bool Incoming(Contact c, IEnumerable<CallLine> lines, Action<CallResult> done = null, float ringSeconds = 16f, bool voicemail = true)
        {
            if (c == null) return false;
            Queue.Enqueue(new Pending { contact = c, lines = lines != null ? new List<CallLine>(lines) : new List<CallLine>(), done = done, ring = Mathf.Max(3f, ringSeconds), voicemail = voicemail });
            Ensure();
            return true;
        }

        /// <summary>Calls a contact (Contacts app). False if a call is already on.</summary>
        public static bool Dial(Contact c)
        {
            if (c == null || Busy) return false;
            Queue.Enqueue(new Pending { contact = c, outgoing = true });
            Ensure();
            _runner.Pump(true);
            return true;
        }

        public static void Answer() { if (State == CallState.Ringing) _answer = true; }

        public static void Decline() { if (State == CallState.Ringing) { _stop = true; _stopAs = CallResult.Declined; } }

        public static void HangUp()
        {
            if (State == CallState.Talking || State == CallState.Dialing) { _stop = true; _stopAs = CallResult.HungUp; }
            else Decline();
        }

        /// <summary>The Armband key was pressed: answers a ringing call (true = handled, don't open the armband).</summary>
        public static bool HandleArmbandKey()
        {
            if (State != CallState.Ringing || _current == null || _current.outgoing) return false;
            Answer();
            return true;
        }

        /// <summary>A short "new message" chirp.</summary>
        public static void Ping() => HUDAudio.Play(Tones.Ping, 0.7f);

        static void Ensure()
        {
            if (_runner != null) return;
            var go = new GameObject("[Phone Calls]");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<Runner>();
        }

        static void SetState(CallState s)
        {
            if (State == s) return;
            State = s;
            try { StateChanged?.Invoke(s); }
            catch (Exception e) { Debug.LogException(e); }
        }

        // ------------------------------------------------------------------ runner

        sealed class Runner : MonoBehaviour
        {
            AudioSource _ring;
            Canvas _canvas;
            CanvasGroup _cardGroup, _subGroup;
            RectTransform _card;
            Image _cardFrame, _avatar;
            Text _initials, _name, _role, _status, _hint, _sub;
            float _cardAlpha, _subAlpha;
            bool _running;

            void Awake()
            {
                _ring = gameObject.AddComponent<AudioSource>();
                _ring.spatialBlend = 0f;
                _ring.playOnAwake = false;
                _ring.loop = true;
                _ring.clip = Tones.Ring;
                BuildHud();
            }

            public void Pump(bool now)
            {
                if (_running || Queue.Count == 0) return;
                if (!now && (Hold || !Ready())) return;
                _running = true;
                StartCoroutine(Run(Queue.Dequeue()));
            }

            /// <summary>The game is paused for this player (in co-op the pause menu doesn't stop time: calls wait anyway).</summary>
            static bool Paused => Time.timeScale <= 0f || GameMenu.PauseMenu.IsPaused;

            static bool Ready()
            {
                var pc = CityPlayerController.Active;
                return pc != null && pc.isActiveAndEnabled && !Paused;
            }

            void Update()
            {
                Pump(false);
                UpdateHud();
            }

            IEnumerator Run(Pending p)
            {
                _current = p;
                Contact = p.contact;
                _answer = _stop = false;
                Elapsed = 0f;
                CurrentLine = "";
                var result = CallResult.Finished;

                if (p.outgoing)
                {
                    SetState(CallState.Dialing);
                    _ring.clip = Tones.Dial;
                    _ring.volume = 0.35f * HUDAudio.Volume;
                    _ring.Play();
                    float wait = UnityEngine.Random.Range(2.2f, 3.4f);
                    for (float t = 0f; t < wait && !_stop; t += Time.unscaledDeltaTime) yield return null;
                    _ring.Stop();
                    if (_stop) { Finish(p, CallResult.HungUp); yield break; }
                    List<CallLine> lines = null;
                    try
                    {
                        if (!p.contact.noCalls && p.contact.onPlayerCall != null)
                        {
                            var got = p.contact.onPlayerCall(p.contact);
                            if (got != null) lines = new List<CallLine>(got);
                        }
                    }
                    catch (Exception e) { Debug.LogException(e); }
                    if (lines == null || lines.Count == 0)
                    {
                        result = CallResult.NoAnswer;
                        string vm = !string.IsNullOrEmpty(p.contact.voicemailGreeting) ? p.contact.voicemailGreeting
                            : "You've reached " + p.contact.name + ". Leave a message.";
                        lines = new List<CallLine> { CallLine.Them(vm) };
                    }
                    p.lines = lines;
                }
                else
                {
                    SetState(CallState.Ringing);
                    _ring.clip = Tones.Ring;
                    _ring.volume = 0.55f * HUDAudio.Volume;
                    _ring.Play();
                    RingLeft = p.ring;
                    while (RingLeft > 0f && !_answer && !_stop)
                    {
                        if (!Paused) RingLeft -= Time.unscaledDeltaTime;
                        yield return null;
                    }
                    _ring.Stop();
                    if (!_answer)
                    {
                        var r = _stop ? _stopAs : CallResult.Missed;
                        if (p.voicemail) ContactsBook.Voicemail(p.contact, p.lines);
                        Finish(p, r);
                        yield break;
                    }
                    HUDAudio.Play(HUDAudio.UIClick, 0.6f, 0.8f);
                }

                SetState(CallState.Talking);
                if (!p.outgoing) yield return Wait(0.35f);
                foreach (var line in p.lines)
                {
                    if (_stop) break;
                    if (string.IsNullOrEmpty(line.text)) continue;
                    CurrentIsPlayer = line.player;
                    CurrentLine = line.text;
                    var voice = line.player ? (PlayerVoice != null ? PlayerVoice() : null) ?? Voices.VoiceCast.Player : p.contact.CallVoice;
                    yield return Voices.VoiceSequence.SayAndWait(voice, line.text, null, line.spoken, () => _stop, null, 0f, 9f, 0.3f);
                }
                CurrentLine = "";
                if (_stop) result = _stopAs;
                HUDAudio.Play(HUDAudio.UIClick, 0.6f, 0.6f);
                Finish(p, result);
            }

            IEnumerator Wait(float s)
            {
                for (float t = 0f; t < s && !_stop; t += Time.unscaledDeltaTime) yield return null;
            }

            void Finish(Pending p, CallResult r)
            {
                _ring.Stop();
                SetState(CallState.None);
                Contact = null;
                CurrentLine = "";
                _current = null;
                _running = false;
                try { p.done?.Invoke(r); }
                catch (Exception e) { Debug.LogException(e); }
                try { Ended?.Invoke(p.contact, r); }
                catch (Exception e) { Debug.LogException(e); }
            }

            // ------------------------------------------------------------------ HUD

            void BuildHud()
            {
                var cgo = new GameObject("Call HUD", typeof(RectTransform));
                cgo.transform.SetParent(transform, false);
                _canvas = cgo.AddComponent<Canvas>();
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _canvas.sortingOrder = 45;
                var scaler = cgo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
                GameHUD.UIAccess.MarkHud(scaler);   // HUD Size scales it
                var root = (RectTransform)cgo.transform;

                // Right side, under the zone / balance chips and the message feed, above the ability panel.
                _card = DeviceUI.Rect(root, "Call Card").Anchor(new Vector2(1f, 0.355f), new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(470f, 148f));
                _cardGroup = _card.gameObject.AddComponent<CanvasGroup>();
                _cardGroup.alpha = 0f;
                _cardGroup.blocksRaycasts = false;
                DeviceUI.Img(_card, HUDTheme.PanelBg, DeviceUI.Chamfer, "Bg").rectTransform.FillParent();
                _cardFrame = DeviceUI.Img(_card, HUDTheme.Accent, DeviceUI.ChamferBorder, "Frame");
                _cardFrame.rectTransform.FillParent();
                _avatar = DeviceUI.Img(_card, HUDTheme.Accent, DeviceUI.Circle, "Avatar");
                _avatar.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -22f), new Vector2(74f, 74f));
                _initials = DeviceUI.Text(_avatar.transform, "", DeviceFonts.Heavy, 26, new Color(0.02f, 0.03f, 0.05f), TextAnchor.MiddleCenter);
                _initials.rectTransform.FillParent();
                _status = DeviceUI.Text(_card, "", DeviceFonts.Display, 11, HUDTheme.Accent, TextAnchor.UpperLeft);
                _status.rectTransform.TopStrip(20f, 18f, 114f, 16f);
                _name = DeviceUI.Text(_card, "", DeviceFonts.Heavy, 24, HUDTheme.TextMain, TextAnchor.UpperLeft);
                _name.rectTransform.TopStrip(40f, 34f, 114f, 16f);
                _role = DeviceUI.Text(_card, "", DeviceFonts.Body, 18, HUDTheme.TextDim, TextAnchor.UpperLeft);
                _role.rectTransform.TopStrip(74f, 24f, 114f, 16f);
                _hint = DeviceUI.Text(_card, "", DeviceFonts.Display, 12, HUDTheme.TextMain, TextAnchor.UpperLeft);
                _hint.rectTransform.TopStrip(112f, 20f, 24f, 16f);

                var sub = DeviceUI.Rect(root, "Call Subtitle").Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 210f), new Vector2(1300f, 90f));
                _subGroup = sub.gameObject.AddComponent<CanvasGroup>();
                _subGroup.alpha = 0f;
                _subGroup.blocksRaycasts = false;
                _sub = DeviceUI.Text(sub, "", DeviceFonts.BodyBold, 28, HUDTheme.TextMain, TextAnchor.LowerCenter, true);
                _sub.rectTransform.FillParent();
                DeviceUI.Shadow(_sub, 2f, 0.9f);
            }

            void UpdateHud()
            {
                float dt = Time.unscaledDeltaTime;
                var c = Contact;
                bool show = c != null && State != CallState.None;
                _cardAlpha = Mathf.MoveTowards(_cardAlpha, show ? 1f : 0f, dt * 5f);
                _cardGroup.alpha = _cardAlpha;
                _canvas.enabled = _cardAlpha > 0f || _subAlpha > 0f;
                if (show)
                {
                    var accent = c.accent;
                    _avatar.color = accent;
                    _initials.text = c.Initials;
                    _name.text = c.name.ToUpperInvariant();
                    _role.text = string.IsNullOrEmpty(c.number) ? c.role : c.role + "   //   " + c.number;
                    float pulse = State == CallState.Ringing ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f)) : 0.85f;
                    _cardFrame.color = accent.WithAlpha(pulse);
                    if (State == CallState.Talking) Elapsed += dt;
                    switch (State)
                    {
                        case CallState.Ringing:
                            _status.text = DeviceUI.Track("INCOMING CALL");
                            _status.color = accent;
                            _hint.text = "<color=#" + HUDTheme.Hex(accent) + ">[" + Keybinds.Name(GameAction.Armband) + "]</color>  ANSWER     <color=#" +
                                         HUDTheme.Hex(HUDTheme.TextDim) + ">voicemail in " + Mathf.CeilToInt(Mathf.Max(0f, RingLeft)) + "s</color>";
                            _card.anchoredPosition = new Vector2(-28f + Mathf.Sin(Time.unscaledTime * 40f) * (Mathf.Repeat(Time.unscaledTime, 1.2f) < 0.4f ? 1.5f : 0f), 0f);
                            break;
                        case CallState.Dialing:
                            _status.text = DeviceUI.Track("CALLING...");
                            _status.color = HUDTheme.TextDim;
                            _hint.text = "<color=#" + HUDTheme.Hex(HUDTheme.TextDim) + ">Hang up in the Contacts app</color>";
                            _card.anchoredPosition = new Vector2(-28f, 0f);
                            break;
                        default:
                            int s = Mathf.FloorToInt(Elapsed);
                            _status.text = DeviceUI.Track("ON CALL  " + (s / 60).ToString("00") + ":" + (s % 60).ToString("00"));
                            _status.color = HUDTheme.Heal;
                            _hint.text = "";
                            _card.anchoredPosition = new Vector2(-28f, 0f);
                            break;
                    }
                }

                bool sub = show && State == CallState.Talking && !string.IsNullOrEmpty(CurrentLine);
                _subAlpha = Mathf.MoveTowards(_subAlpha, sub ? 1f : 0f, dt * 6f);
                _subGroup.alpha = _subAlpha;
                if (sub)
                {
                    var who = CurrentIsPlayer ? PlayerName : c.name;
                    var col = CurrentIsPlayer ? HUDTheme.Accent : c.accent;
                    _sub.text = "<color=#" + HUDTheme.Hex(col) + ">" + who.ToUpperInvariant() + ":</color>  " + CurrentLine;
                }
            }
        }

        // ------------------------------------------------------------------ sounds

        static class Tones
        {
            const int Rate = 44100;
            static AudioClip _ring, _dial, _ping;

            /// <summary>Two trilled bursts, then a pause (loops).</summary>
            public static AudioClip Ring => _ring != null ? _ring : (_ring = Make("Ring", 2.6f, t =>
            {
                bool on = t < 0.42f || (t > 0.6f && t < 1.02f);
                if (!on) return 0f;
                float trill = 0.5f + 0.5f * Mathf.Sign(Mathf.Sin(t * Mathf.PI * 2f * 16f));
                return (Mathf.Sin(t * Mathf.PI * 2f * 880f) * 0.5f + Mathf.Sin(t * Mathf.PI * 2f * 1320f) * 0.25f) * (0.55f + 0.45f * trill) * 0.5f;
            }));

            /// <summary>The far end ringing (outgoing).</summary>
            public static AudioClip Dial => _dial != null ? _dial : (_dial = Make("Dial", 3f, t =>
                t < 1.2f ? (Mathf.Sin(t * Mathf.PI * 2f * 440f) + Mathf.Sin(t * Mathf.PI * 2f * 480f)) * 0.22f : 0f));

            public static AudioClip Ping => _ping != null ? _ping : (_ping = Make("Ping", 0.32f, t =>
            {
                float f = t < 0.12f ? 1046f : 1568f;
                float env = t < 0.12f ? Mathf.Exp(-t * 18f) : Mathf.Exp(-(t - 0.12f) * 12f);
                return Mathf.Sin(t * Mathf.PI * 2f * f) * env * 0.5f;
            }));

            static AudioClip Make(string name, float seconds, Func<float, float> f)
            {
                int n = Mathf.Max(1, (int)(Rate * seconds));
                var data = new float[n];
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    data[i] = Mathf.Clamp(f(t), -1f, 1f);
                }
                // Soften on/off clicks.
                for (int i = 1; i < n; i++) data[i] = Mathf.Lerp(data[i - 1], data[i], 0.6f);
                var clip = AudioClip.Create("Phone_" + name, n, 1, Rate, false);
                clip.SetData(data, 0);
                clip.hideFlags = HideFlags.DontSave;
                return clip;
            }
        }
    }
}
