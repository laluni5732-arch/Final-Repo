using System;
using System.Collections;
using System.Collections.Generic;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;
using Voices;

namespace Story
{
    /// <summary>
    /// Voices with subtitles over gameplay (you keep playing): a memory chip played with LISTEN, an intercom in a
    /// mission, your own thoughts. One thing at a time: playing something new stops what was playing.
    /// </summary>
    public class StoryRadio : MonoBehaviour
    {
        public struct Line
        {
            public VoiceProfile voice;
            public string who, text, spoken;
            public Color color;

            public Line(VoiceProfile voice, string who, Color color, string text, string spoken = null)
            {
                this.voice = voice;
                this.who = who;
                this.color = color;
                this.text = text;
                this.spoken = spoken;
            }

            public static Line From(MemoryLine l) => new Line(l.Voice, l.Name, l.Color, l.text, l.spoken);
        }

        static StoryRadio _instance;
        public static bool Playing => _instance != null && _instance._routine != null;
        /// <summary>The header of what's playing ("MEMORY // THE RECONSTRUCTION"), empty when nothing is.</summary>
        public static string Header => Playing ? _instance._header : "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _instance = null;

        Coroutine _routine;
        Action _done;
        string _header = "";
        bool _stop;
        CanvasGroup _group, _lineGroup;
        Text _headerText, _who, _text;
        Image _plate;
        Image _dot;
        float _want, _lineWant;

        /// <summary>Plays a memory chip's voices over gameplay.</summary>
        public static void Play(MemoryRecord rec, Action done = null)
        {
            if (rec == null) { done?.Invoke(); return; }
            var lines = new List<Line>();
            foreach (var l in rec.lines) lines.Add(Line.From(l));
            Play(lines, "MEMORY  //  " + rec.title.ToUpperInvariant(), rec.accent, done);
        }

        public static void Play(IEnumerable<Line> lines, string header = null, Color? accent = null, Action done = null)
        {
            var r = Ensure();
            r.StopCurrent();
            r._header = header ?? "";
            r._done = done;
            r._headerText.text = DeviceUI.Track(r._header);
            r._headerText.color = accent ?? new Color(0.45f, 1f, 0.85f);
            r._dot.color = accent ?? new Color(0.45f, 1f, 0.85f);
            r._headerText.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(r._header));
            r._routine = r.StartCoroutine(r.Run(new List<Line>(lines)));
        }

        /// <summary>A single line (an intercom, a thought).</summary>
        public static void Say(VoiceProfile voice, string who, Color color, string text, string spoken = null, Action done = null) =>
            Play(new[] { new Line(voice, who, color, text, spoken) }, null, null, done);

        public static void Stop()
        {
            if (_instance != null) _instance.StopCurrent();
        }

        static StoryRadio Ensure()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("Story Radio");
            _instance = go.AddComponent<StoryRadio>();
            _instance.Build();
            return _instance;
        }

        void StopCurrent()
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
                Voice.StopAll();
            }
            _want = _lineWant = 0f;
            var d = _done;
            _done = null;
            try { d?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
        }

        IEnumerator Run(List<Line> lines)
        {
            _stop = false;
            _want = 1f;
            foreach (var l in lines)
            {
                if (_stop) break;
                // A film or a phone call takes the stage: wait for it.
                while (IntroCinematic.Playing || PhoneCall.State == CallState.Talking) { _lineWant = 0f; yield return null; }
                _who.text = DeviceUI.Track((l.who ?? "").ToUpperInvariant());
                _who.color = l.color;
                _text.text = string.IsNullOrEmpty(l.who) ? "<i>" + l.text + "</i>" : l.text;
                FitPlate();
                _lineWant = 1f;
                var e = VoiceSequence.SayAndWait(l.voice, l.text, null, l.spoken, () => _stop || IntroCinematic.Playing, null, 0f, 9f, 0.3f);
                while (true)
                {
                    bool more;
                    try { more = e.MoveNext(); }
                    catch (Exception ex) { Debug.LogException(ex); break; }
                    if (!more) break;
                    yield return e.Current;
                }
                _lineWant = 0f;
            }
            _want = 0f;
            _routine = null;
            var d = _done;
            _done = null;
            try { d?.Invoke(); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool hidden = IntroCinematic.Playing;
            _group.alpha = Mathf.MoveTowards(_group.alpha, hidden ? 0f : _want, dt * 4f);
            _lineGroup.alpha = Mathf.MoveTowards(_lineGroup.alpha, _lineWant, dt * 6f);
            var c = _dot.color;
            c.a = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f));
            _dot.color = c;
        }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 70;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            GameHUD.UIAccess.MarkHud(scaler);   // HUD Size scales it
            var root = (RectTransform)transform;
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            var box = HUDTheme.Rect("Subtitles", root);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0f);
            box.pivot = new Vector2(0.5f, 0f);
            box.anchoredPosition = new Vector2(0f, 190f);
            box.sizeDelta = new Vector2(1300f, 150f);

            var head = HUDTheme.Rect("Header", box);
            head.anchorMin = head.anchorMax = new Vector2(0.5f, 1f);
            head.pivot = new Vector2(0.5f, 1f);
            head.sizeDelta = new Vector2(900f, 22f);
            _dot = DeviceUI.Img(head, Color.white, HUDTheme.Glow, "Dot");
            _dot.rectTransform.anchorMin = _dot.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _dot.rectTransform.sizeDelta = new Vector2(14f, 14f);
            _dot.rectTransform.anchoredPosition = new Vector2(-300f, 0f);
            _headerText = DeviceUI.Text(head, "", DeviceFonts.Display, 13, Color.white, TextAnchor.MiddleCenter, false, "Label");
            _headerText.rectTransform.FillParent();
            DeviceUI.Shadow(_headerText, 1.5f);

            var line = HUDTheme.Rect("Line", box);
            line.FillParent(0f, 30f, 0f, 0f);
            _lineGroup = line.gameObject.AddComponent<CanvasGroup>();
            _lineGroup.alpha = 0f;
            // A dark plate behind the line, so it reads over a bright street.
            _plate = DeviceUI.Img(line, new Color(0.01f, 0.02f, 0.04f, 0.62f), null, "Plate");
            _plate.rectTransform.anchorMin = _plate.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _plate.rectTransform.pivot = new Vector2(0.5f, 1f);
            _plate.rectTransform.anchoredPosition = new Vector2(0f, 8f);
            _who = DeviceUI.Text(line, "", DeviceFonts.Display, 14, Color.white, TextAnchor.UpperCenter, false, "Speaker");
            _who.rectTransform.FillParent(0f, 0f, 0f, 96f);
            DeviceUI.Shadow(_who, 1.5f);
            _text = DeviceUI.Text(line, "", DeviceFonts.Body, 28, new Color(0.95f, 0.97f, 1f), TextAnchor.UpperCenter, true, "Text");
            _text.rectTransform.FillParent(0f, 24f, 0f, 0f);
            DeviceUI.Shadow(_text, 2f);
        }

        /// <summary>Sizes the plate to the speaker and the line (wrapped at the subtitle width).</summary>
        void FitPlate()
        {
            float w = Mathf.Min(1360f, Mathf.Max(_text.preferredWidth, _who.preferredWidth) + 90f);
            float h = 24f + _text.preferredHeight + 22f;
            _plate.rectTransform.sizeDelta = new Vector2(w, h);
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}
