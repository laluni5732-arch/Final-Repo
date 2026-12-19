using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Devices
{
    /// <summary>
    /// Contacts on the armband (and laptop): everyone who can reach you, their texts and voicemails, and a Call
    /// button. While a call is on, the open contact shows Answer / Decline / Hang up. Contacts, texts and calls come
    /// from <see cref="ContactsBook"/> and <see cref="PhoneCall"/>.
    /// </summary>
    public class ContactsApp : DeviceApp
    {
        public override string Name => "Contacts";
        public override string Description => "Calls and messages";
        public override AppGlyph Glyph => AppGlyph.Phone;
        public override Color AccentColor => Accent;
        public override int Order => 4;
        public override int Badge => ContactsBook.UnreadTotal;
        public override Color BackgroundColor => Bg;

        static readonly Color Accent = DeviceUI.Hex("#3fe0b0"), Bg = DeviceUI.Hex("#05100d"), PanelBg = DeviceUI.Hex("#0a1915"),
                              Border = DeviceUI.Hex("#1d4a3e"), TextMain = DeviceUI.Hex("#e6fff6"), TextDim = DeviceUI.Hex("#7fa89a"),
                              Bubble = DeviceUI.Hex("#10241e"), MyBubble = DeviceUI.Hex("#0f2a3a"), Red = DeviceUI.Hex("#ff5d6c");

        RectTransform _list, _thread, _buttons;
        Text _name, _role, _status, _count;
        Image _avatar;
        Text _initials;
        ScrollRect _scroll;
        string _selected;
        bool _dirty = true;
        CallState _shownState = (CallState)(-1);
        string _shownCallContact;

        public override void OnOpen()
        {
            var header = DeviceUI.Img(Root, DeviceUI.Hex("#030a08"), null, "Header");
            header.rectTransform.TopStrip(0f, 92f);
            var badge = DeviceUI.Img(header.transform, Color.white, AppIcons.Get(AppGlyph.Phone, Accent), "Badge");
            badge.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(60f, 60f));
            var logo = DeviceUI.Text(header.transform, "CONTACTS", DeviceFonts.Heavy, 32, TextMain, TextAnchor.MiddleLeft);
            logo.rectTransform.FillParent(118f, 0f, 0f, 16f);
            DeviceUI.AddGlow(logo, Accent, 0.5f);
            var tag = DeviceUI.Text(header.transform, DeviceUI.Track("SECURE LINE // HSC NETWORK"), DeviceFonts.Display, 10, TextDim, TextAnchor.LowerLeft);
            tag.rectTransform.FillParent(120f, 0f, 0f, 14f);
            _count = DeviceUI.Text(header.transform, "", DeviceFonts.BodyBold, 20, TextMain, TextAnchor.MiddleRight);
            _count.rectTransform.FillParent(0f, 0f, 44f, 0f);
            var line = DeviceUI.Img(header.transform, Accent.Alpha(0.5f), DeviceUI.GradientH, "Line");
            line.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1500f, 1f));

            var body = DeviceUI.Rect(Root, "Body").FillParent(0f, 92f, 0f, 0f);
            var left = DeviceUI.Rect(body, "Left");
            left.anchorMin = Vector2.zero;
            left.anchorMax = new Vector2(0.36f, 1f);
            left.offsetMin = new Vector2(40f, 34f);
            left.offsetMax = new Vector2(-10f, -26f);
            var right = DeviceUI.Rect(body, "Right");
            right.anchorMin = new Vector2(0.36f, 0f);
            right.anchorMax = Vector2.one;
            right.offsetMin = new Vector2(10f, 34f);
            right.offsetMax = new Vector2(-40f, -26f);

            var people = Card(left, "PEOPLE");
            people.FillParent();
            DeviceUI.Scroll(people, out _list, 8f, new RectOffset(0, 8, 0, 0), Accent.Alpha(0.6f)).GetComponent<RectTransform>().FillParent(22f, 50f, 14f, 18f);

            var convo = Card(right, "");
            convo.FillParent();
            _avatar = DeviceUI.Img(convo, Accent, DeviceUI.Circle, "Avatar");
            _avatar.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(70f, 70f));
            _initials = DeviceUI.Text(_avatar.transform, "", DeviceFonts.Heavy, 24, Bg, TextAnchor.MiddleCenter);
            _initials.rectTransform.FillParent();
            _name = DeviceUI.Text(convo, "", DeviceFonts.Heavy, 26, TextMain, TextAnchor.UpperLeft);
            _name.rectTransform.TopStrip(26f, 34f, 116f, 300f);
            _role = DeviceUI.Text(convo, "", DeviceFonts.Body, 18, TextDim, TextAnchor.UpperLeft);
            _role.rectTransform.TopStrip(62f, 24f, 116f, 300f);
            _status = DeviceUI.Text(convo, "", DeviceFonts.Display, 11, Accent, TextAnchor.UpperLeft);
            _status.rectTransform.TopStrip(90f, 18f, 116f, 300f);
            _buttons = DeviceUI.Rect(convo, "Buttons");
            _buttons.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-26f, -30f), new Vector2(300f, 46f));
            DeviceUI.HStack(_buttons, 10f, null, TextAnchor.MiddleRight);
            var div = DeviceUI.Img(convo, Border, null, "Divider");
            div.rectTransform.TopStrip(122f, 1f, 24f, 24f);
            _scroll = DeviceUI.Scroll(convo, out _thread, 12f, new RectOffset(4, 14, 6, 6), Accent.Alpha(0.6f));
            _scroll.GetComponent<RectTransform>().FillParent(24f, 134f, 14f, 18f);

            var known = ContactsBook.Known();
            if (!string.IsNullOrEmpty(LaunchArgument) && ContactsBook.IsKnown(LaunchArgument)) _selected = LaunchArgument;
            else if (PhoneCall.Contact != null) _selected = PhoneCall.Contact.id;
            else if (known.Count > 0)
            {
                _selected = known[0].id;
                foreach (var c in known) if (ContactsBook.Unread(c.id) > 0) { _selected = c.id; break; }
            }
            ContactsBook.Changed += MarkDirty;
            PhoneCall.StateChanged += OnCallState;
            Refresh();
        }

        public override void OnClose()
        {
            ContactsBook.Changed -= MarkDirty;
            PhoneCall.StateChanged -= OnCallState;
        }

        void MarkDirty() => _dirty = true;
        void OnCallState(CallState s) => _dirty = true;

        public override void OnUpdate()
        {
            if (_dirty) Refresh();
            if (PhoneCall.Busy && PhoneCall.Contact != null && PhoneCall.Contact.id == _selected) UpdateStatus();
        }

        RectTransform Card(RectTransform parent, string label)
        {
            var panel = DeviceUI.Panel(parent, PanelBg, Border, label, DeviceUI.Chamfer);
            if (!string.IsNullOrEmpty(label))
            {
                var l = DeviceUI.Text(panel.transform, DeviceUI.Track(label), DeviceFonts.Display, 11, Accent, TextAnchor.UpperLeft);
                l.rectTransform.FillParent(26f, 22f, 0f, 0f);
            }
            return panel.rectTransform;
        }

        // ------------------------------------------------------------------ list

        void Refresh()
        {
            _dirty = false;
            var known = ContactsBook.Known();
            if (_selected != null && !ContactsBook.IsKnown(_selected)) _selected = known.Count > 0 ? known[0].id : null;
            var sel = ContactsBook.Get(_selected);
            var thread = sel != null ? ContactsBook.Thread(sel.id) : new List<ContactMessage>();
            var fresh = new HashSet<ContactMessage>();
            foreach (var m in thread) if (!m.read && !m.fromPlayer) fresh.Add(m);
            if (sel != null) ContactsBook.MarkRead(sel.id);   // opening the conversation reads it

            int unread = ContactsBook.UnreadTotal;
            _count.text = unread > 0 ? "<color=#" + ColorUtility.ToHtmlStringRGB(Accent) + ">" + unread + " unread</color>" : known.Count + " contacts";

            DeviceUI.Clear(_list);
            foreach (var c in known) BuildRow(c);
            if (known.Count == 0)
            {
                var none = DeviceUI.Text(_list, "No contacts yet.", DeviceFonts.Body, 18, TextDim, TextAnchor.UpperLeft, true);
                none.Layout(40f);
            }
            ShowContact(sel, thread, fresh);
            _dirty = false;
        }

        void BuildRow(Contact c)
        {
            bool sel = c.id == _selected;
            var row = DeviceUI.Img(_list, sel ? Color.Lerp(PanelBg, c.accent, 0.16f) : Bubble, DeviceUI.Chamfer, "Row " + c.id);
            row.Layout(84f);
            if (sel) DeviceUI.Img(row.transform, c.accent.Alpha(0.8f), DeviceUI.ChamferBorder, "Sel").rectTransform.FillParent();
            var av = DeviceUI.Img(row.transform, c.accent, DeviceUI.Circle, "Avatar");
            av.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(52f, 52f));
            if (c.portrait != null) { av.sprite = c.portrait; av.color = Color.white; }
            else DeviceUI.Text(av.transform, c.Initials, DeviceFonts.Heavy, 17, Bg, TextAnchor.MiddleCenter).rectTransform.FillParent();
            var n = DeviceUI.Text(row.transform, c.name, DeviceFonts.BodyBold, 21, TextMain, TextAnchor.UpperLeft);
            n.rectTransform.FillParent(80f, 12f, 40f, 0f);
            var last = ContactsBook.Last(c.id);
            string preview = last == null ? c.role : (last.fromPlayer ? "You: " : last.voicemail ? "Voicemail: " : "") + ContactsBook.Short(last.text, 40);
            var p = DeviceUI.Text(row.transform, preview, DeviceFonts.Body, 16, TextDim, TextAnchor.UpperLeft);
            p.rectTransform.FillParent(80f, 42f, 40f, 0f);
            int u = ContactsBook.Unread(c.id);
            if (u > 0)
            {
                var dot = DeviceUI.Img(row.transform, c.accent, DeviceUI.Circle, "Unread");
                dot.rectTransform.Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(26f, 26f));
                DeviceUI.Text(dot.transform, u.ToString(), DeviceFonts.Heavy, 13, Bg, TextAnchor.MiddleCenter).rectTransform.FillParent();
            }
            if (PhoneCall.Busy && PhoneCall.Contact == c)
            {
                var on = DeviceUI.Text(row.transform, PhoneCall.State == CallState.Ringing ? "RINGING" : "ON CALL", DeviceFonts.Display, 10, c.accent, TextAnchor.UpperRight);
                on.rectTransform.FillParent(0f, 12f, 14f, 0f);
            }
            DeviceUI.Clickable(row.rectTransform, () => { _selected = c.id; _dirty = true; });
        }

        // ------------------------------------------------------------------ conversation

        void ShowContact(Contact c, List<ContactMessage> thread, HashSet<ContactMessage> fresh)
        {
            DeviceUI.Clear(_thread);
            DeviceUI.Clear(_buttons);
            _shownCallContact = null;
            if (c == null)
            {
                _name.text = "";
                _role.text = "";
                _status.text = "";
                _avatar.enabled = false;
                _initials.text = "";
                return;
            }
            _avatar.enabled = true;
            _avatar.color = c.portrait != null ? Color.white : c.accent;
            _avatar.sprite = c.portrait != null ? c.portrait : DeviceUI.Circle;
            _initials.text = c.portrait != null ? "" : c.Initials;
            _name.text = c.name.ToUpperInvariant();
            _role.text = string.IsNullOrEmpty(c.number) ? c.role : c.role + "   //   " + c.number;
            BuildButtons(c);
            UpdateStatus();

            if (thread.Count == 0)
            {
                var none = DeviceUI.Text(_thread, "No messages yet.", DeviceFonts.Body, 18, TextDim, TextAnchor.UpperLeft, true);
                none.Layout(40f);
            }
            foreach (var m in thread) BuildBubble(c, m, fresh.Contains(m));
            Canvas.ForceUpdateCanvases();
            _scroll.verticalNormalizedPosition = 0f;   // newest at the bottom
        }

        void BuildBubble(Contact c, ContactMessage m, bool isNew)
        {
            var wrap = DeviceUI.Rect(_thread, "Message");
            var h = DeviceUI.HStack(wrap, 0f, null, m.fromPlayer ? TextAnchor.UpperRight : TextAnchor.UpperLeft);
            h.childForceExpandHeight = false;
            var bubble = DeviceUI.Img(wrap, m.fromPlayer ? MyBubble : Bubble, DeviceUI.Chamfer, "Bubble");
            var v = DeviceUI.VStack(bubble, 4f, new RectOffset(18, 18, 12, 12));
            bubble.Layout(-1f, 640f);
            if (isNew) DeviceUI.Img(bubble.transform, c.accent.Alpha(0.7f), DeviceUI.ChamferBorder, "New").gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            string head = m.fromPlayer ? "YOU" : m.voicemail ? c.name.ToUpperInvariant() + "  //  VOICEMAIL" : c.name.ToUpperInvariant();
            var who = DeviceUI.Text(bubble.transform, DeviceUI.Track(head), DeviceFonts.Display, 10, m.fromPlayer ? DeviceUI.Hex("#6fc3ff") : c.accent, TextAnchor.UpperLeft);
            who.Layout(16f);
            var t = DeviceUI.Text(bubble.transform, m.text, DeviceFonts.Body, 20, TextMain, TextAnchor.UpperLeft, true);
            t.Layout(-1f);
        }

        void BuildButtons(Contact c)
        {
            DeviceUI.Clear(_buttons);
            bool thisCall = PhoneCall.Busy && PhoneCall.Contact == c;
            _shownState = PhoneCall.State;
            _shownCallContact = PhoneCall.Contact != null ? PhoneCall.Contact.id : null;
            if (thisCall && PhoneCall.State == CallState.Ringing)
            {
                Btn("ANSWER", ButtonLook.Solid(Accent, Bg), PhoneCall.Answer);
                Btn("DECLINE", ButtonLook.Outline(Red, PanelBg), PhoneCall.Decline);
            }
            else if (thisCall)
            {
                Btn("HANG UP", ButtonLook.Solid(Red, Bg), PhoneCall.HangUp);
            }
            else if (!c.noCalls)
            {
                var b = Btn("CALL", ButtonLook.Outline(c.accent, PanelBg), () => { if (!PhoneCall.Dial(c)) DeviceSounds.Deny(); });
                b.interactable = !PhoneCall.Busy;
            }
        }

        Button Btn(string label, ButtonLook look, System.Action onClick)
        {
            var b = DeviceUI.Button(_buttons, DeviceUI.Track(label), look, onClick, DeviceFonts.Display, 13, label);
            b.Layout(46f, 140f);
            return b;
        }

        void UpdateStatus()
        {
            var c = ContactsBook.Get(_selected);
            if (c == null) return;
            bool thisCall = PhoneCall.Busy && PhoneCall.Contact == c;
            if (PhoneCall.State != _shownState || (PhoneCall.Contact != null ? PhoneCall.Contact.id : null) != _shownCallContact) BuildButtons(c);
            if (!thisCall) { _status.text = DeviceUI.Track(c.noCalls ? "MESSAGES ONLY" : "AVAILABLE"); _status.color = TextDim; return; }
            switch (PhoneCall.State)
            {
                case CallState.Ringing: _status.text = DeviceUI.Track("INCOMING CALL"); _status.color = c.accent; break;
                case CallState.Dialing: _status.text = DeviceUI.Track("CALLING..."); _status.color = TextDim; break;
                default:
                    int s = Mathf.FloorToInt(PhoneCall.Elapsed);
                    _status.text = DeviceUI.Track("ON CALL  " + (s / 60).ToString("00") + ":" + (s % 60).ToString("00"));
                    _status.color = DeviceUI.Hex("#53e39b");
                    break;
            }
        }

        public override bool OnBack() => false;
    }
}
