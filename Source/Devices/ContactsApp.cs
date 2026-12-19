using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Devices;

public class ContactsApp : DeviceApp
{
	private static readonly Color Accent = DeviceUI.Hex("#3fe0b0");

	private static readonly Color Bg = DeviceUI.Hex("#05100d");

	private static readonly Color PanelBg = DeviceUI.Hex("#0a1915");

	private static readonly Color Border = DeviceUI.Hex("#1d4a3e");

	private static readonly Color TextMain = DeviceUI.Hex("#e6fff6");

	private static readonly Color TextDim = DeviceUI.Hex("#7fa89a");

	private static readonly Color Bubble = DeviceUI.Hex("#10241e");

	private static readonly Color MyBubble = DeviceUI.Hex("#0f2a3a");

	private static readonly Color Red = DeviceUI.Hex("#ff5d6c");

	private RectTransform _list;

	private RectTransform _thread;

	private RectTransform _buttons;

	private Text _name;

	private Text _role;

	private Text _status;

	private Text _count;

	private Image _avatar;

	private Text _initials;

	private ScrollRect _scroll;

	private string _selected;

	private bool _dirty = true;

	private CallState _shownState = (CallState)(-1);

	private string _shownCallContact;

	public override string Name => "Contacts";

	public override string Description => "Calls and messages";

	public override AppGlyph Glyph => AppGlyph.Phone;

	public override Color AccentColor => Accent;

	public override int Order => 4;

	public override int Badge => ContactsBook.UnreadTotal;

	public override Color BackgroundColor => Bg;

	public override void OnOpen()
	{
		Image image = DeviceUI.Img(base.Root, DeviceUI.Hex("#030a08"), null, "Header");
		image.rectTransform.TopStrip(0f, 92f);
		DeviceUI.Img(image.transform, Color.white, AppIcons.Get(AppGlyph.Phone, Accent), "Badge").rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(60f, 60f));
		Text text = DeviceUI.Text(image.transform, "CONTACTS", DeviceFonts.Heavy, 32, TextMain);
		text.rectTransform.FillParent(118f, 0f, 0f, 16f);
		DeviceUI.AddGlow(text, Accent, 0.5f);
		DeviceUI.Text(image.transform, DeviceUI.Track("SECURE LINE // HSC NETWORK"), DeviceFonts.Display, 10, TextDim, TextAnchor.LowerLeft).rectTransform.FillParent(120f, 0f, 0f, 14f);
		_count = DeviceUI.Text(image.transform, "", DeviceFonts.BodyBold, 20, TextMain, TextAnchor.MiddleRight);
		_count.rectTransform.FillParent(0f, 0f, 44f);
		DeviceUI.Img(image.transform, Accent.Alpha(0.5f), DeviceUI.GradientH, "Line").rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1500f, 1f));
		RectTransform parent = DeviceUI.Rect(base.Root, "Body").FillParent(0f, 92f);
		RectTransform rectTransform = DeviceUI.Rect(parent, "Left");
		rectTransform.anchorMin = Vector2.zero;
		rectTransform.anchorMax = new Vector2(0.36f, 1f);
		rectTransform.offsetMin = new Vector2(40f, 34f);
		rectTransform.offsetMax = new Vector2(-10f, -26f);
		RectTransform rectTransform2 = DeviceUI.Rect(parent, "Right");
		rectTransform2.anchorMin = new Vector2(0.36f, 0f);
		rectTransform2.anchorMax = Vector2.one;
		rectTransform2.offsetMin = new Vector2(10f, 34f);
		rectTransform2.offsetMax = new Vector2(-40f, -26f);
		RectTransform rectTransform3 = Card(rectTransform, "PEOPLE");
		rectTransform3.FillParent();
		DeviceUI.Scroll(rectTransform3, out _list, 8f, new RectOffset(0, 8, 0, 0), Accent.Alpha(0.6f)).GetComponent<RectTransform>().FillParent(22f, 50f, 14f, 18f);
		RectTransform rectTransform4 = Card(rectTransform2, "");
		rectTransform4.FillParent();
		_avatar = DeviceUI.Img(rectTransform4, Accent, DeviceUI.Circle, "Avatar");
		_avatar.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(70f, 70f));
		_initials = DeviceUI.Text(_avatar.transform, "", DeviceFonts.Heavy, 24, Bg, TextAnchor.MiddleCenter);
		_initials.rectTransform.FillParent();
		_name = DeviceUI.Text(rectTransform4, "", DeviceFonts.Heavy, 26, TextMain, TextAnchor.UpperLeft);
		_name.rectTransform.TopStrip(26f, 34f, 116f, 300f);
		_role = DeviceUI.Text(rectTransform4, "", DeviceFonts.Body, 18, TextDim, TextAnchor.UpperLeft);
		_role.rectTransform.TopStrip(62f, 24f, 116f, 300f);
		_status = DeviceUI.Text(rectTransform4, "", DeviceFonts.Display, 11, Accent, TextAnchor.UpperLeft);
		_status.rectTransform.TopStrip(90f, 18f, 116f, 300f);
		_buttons = DeviceUI.Rect(rectTransform4, "Buttons");
		_buttons.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-26f, -30f), new Vector2(300f, 46f));
		DeviceUI.HStack(_buttons, 10f, null, TextAnchor.MiddleRight);
		DeviceUI.Img(rectTransform4, Border, null, "Divider").rectTransform.TopStrip(122f, 1f, 24f, 24f);
		_scroll = DeviceUI.Scroll(rectTransform4, out _thread, 12f, new RectOffset(4, 14, 6, 6), Accent.Alpha(0.6f));
		_scroll.GetComponent<RectTransform>().FillParent(24f, 134f, 14f, 18f);
		List<Contact> list = ContactsBook.Known();
		if (!string.IsNullOrEmpty(base.LaunchArgument) && ContactsBook.IsKnown(base.LaunchArgument))
		{
			_selected = base.LaunchArgument;
		}
		else if (PhoneCall.Contact != null)
		{
			_selected = PhoneCall.Contact.id;
		}
		else if (list.Count > 0)
		{
			_selected = list[0].id;
			foreach (Contact item in list)
			{
				if (ContactsBook.Unread(item.id) > 0)
				{
					_selected = item.id;
					break;
				}
			}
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

	private void MarkDirty()
	{
		_dirty = true;
	}

	private void OnCallState(CallState s)
	{
		_dirty = true;
	}

	public override void OnUpdate()
	{
		if (_dirty)
		{
			Refresh();
		}
		if (PhoneCall.Busy && PhoneCall.Contact != null && PhoneCall.Contact.id == _selected)
		{
			UpdateStatus();
		}
	}

	private RectTransform Card(RectTransform parent, string label)
	{
		Image image = DeviceUI.Panel(parent, PanelBg, Border, label, DeviceUI.Chamfer);
		if (!string.IsNullOrEmpty(label))
		{
			DeviceUI.Text(image.transform, DeviceUI.Track(label), DeviceFonts.Display, 11, Accent, TextAnchor.UpperLeft).rectTransform.FillParent(26f, 22f);
		}
		return image.rectTransform;
	}

	private void Refresh()
	{
		_dirty = false;
		List<Contact> list = ContactsBook.Known();
		if (_selected != null && !ContactsBook.IsKnown(_selected))
		{
			_selected = ((list.Count > 0) ? list[0].id : null);
		}
		Contact contact = ContactsBook.Get(_selected);
		List<ContactMessage> list2 = ((contact != null) ? ContactsBook.Thread(contact.id) : new List<ContactMessage>());
		HashSet<ContactMessage> hashSet = new HashSet<ContactMessage>();
		foreach (ContactMessage item in list2)
		{
			if (!item.read && !item.fromPlayer)
			{
				hashSet.Add(item);
			}
		}
		if (contact != null)
		{
			ContactsBook.MarkRead(contact.id);
		}
		int unreadTotal = ContactsBook.UnreadTotal;
		_count.text = ((unreadTotal > 0) ? ("<color=#" + ColorUtility.ToHtmlStringRGB(Accent) + ">" + unreadTotal + " unread</color>") : (list.Count + " contacts"));
		DeviceUI.Clear(_list);
		foreach (Contact item2 in list)
		{
			BuildRow(item2);
		}
		if (list.Count == 0)
		{
			DeviceUI.Text(_list, "No contacts yet.", DeviceFonts.Body, 18, TextDim, TextAnchor.UpperLeft, wrap: true).Layout(40f);
		}
		ShowContact(contact, list2, hashSet);
		_dirty = false;
	}

	private void BuildRow(Contact c)
	{
		bool flag = c.id == _selected;
		Image image = DeviceUI.Img(_list, flag ? Color.Lerp(PanelBg, c.accent, 0.16f) : Bubble, DeviceUI.Chamfer, "Row " + c.id);
		image.Layout(84f);
		if (flag)
		{
			DeviceUI.Img(image.transform, c.accent.Alpha(0.8f), DeviceUI.ChamferBorder, "Sel").rectTransform.FillParent();
		}
		Image image2 = DeviceUI.Img(image.transform, c.accent, DeviceUI.Circle, "Avatar");
		image2.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(52f, 52f));
		if (c.portrait != null)
		{
			image2.sprite = c.portrait;
			image2.color = Color.white;
		}
		else
		{
			DeviceUI.Text(image2.transform, c.Initials, DeviceFonts.Heavy, 17, Bg, TextAnchor.MiddleCenter).rectTransform.FillParent();
		}
		DeviceUI.Text(image.transform, c.name, DeviceFonts.BodyBold, 21, TextMain, TextAnchor.UpperLeft).rectTransform.FillParent(80f, 12f, 40f);
		ContactMessage contactMessage = ContactsBook.Last(c.id);
		string text = ((contactMessage == null) ? c.role : ((contactMessage.fromPlayer ? "You: " : (contactMessage.voicemail ? "Voicemail: " : "")) + ContactsBook.Short(contactMessage.text, 40)));
		DeviceUI.Text(image.transform, text, DeviceFonts.Body, 16, TextDim, TextAnchor.UpperLeft).rectTransform.FillParent(80f, 42f, 40f);
		int num = ContactsBook.Unread(c.id);
		if (num > 0)
		{
			Image image3 = DeviceUI.Img(image.transform, c.accent, DeviceUI.Circle, "Unread");
			image3.rectTransform.Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(26f, 26f));
			DeviceUI.Text(image3.transform, num.ToString(), DeviceFonts.Heavy, 13, Bg, TextAnchor.MiddleCenter).rectTransform.FillParent();
		}
		if (PhoneCall.Busy && PhoneCall.Contact == c)
		{
			DeviceUI.Text(image.transform, (PhoneCall.State == CallState.Ringing) ? "RINGING" : "ON CALL", DeviceFonts.Display, 10, c.accent, TextAnchor.UpperRight).rectTransform.FillParent(0f, 12f, 14f);
		}
		DeviceUI.Clickable(image.rectTransform, delegate
		{
			_selected = c.id;
			_dirty = true;
		});
	}

	private void ShowContact(Contact c, List<ContactMessage> thread, HashSet<ContactMessage> fresh)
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
		_avatar.color = ((c.portrait != null) ? Color.white : c.accent);
		_avatar.sprite = ((c.portrait != null) ? c.portrait : DeviceUI.Circle);
		_initials.text = ((c.portrait != null) ? "" : c.Initials);
		_name.text = c.name.ToUpperInvariant();
		_role.text = (string.IsNullOrEmpty(c.number) ? c.role : (c.role + "   //   " + c.number));
		BuildButtons(c);
		UpdateStatus();
		if (thread.Count == 0)
		{
			DeviceUI.Text(_thread, "No messages yet.", DeviceFonts.Body, 18, TextDim, TextAnchor.UpperLeft, wrap: true).Layout(40f);
		}
		foreach (ContactMessage item in thread)
		{
			BuildBubble(c, item, fresh.Contains(item));
		}
		Canvas.ForceUpdateCanvases();
		_scroll.verticalNormalizedPosition = 0f;
	}

	private void BuildBubble(Contact c, ContactMessage m, bool isNew)
	{
		RectTransform rectTransform = DeviceUI.Rect(_thread, "Message");
		DeviceUI.HStack(rectTransform, 0f, null, m.fromPlayer ? TextAnchor.UpperRight : TextAnchor.UpperLeft).childForceExpandHeight = false;
		Image image = DeviceUI.Img(rectTransform, m.fromPlayer ? MyBubble : Bubble, DeviceUI.Chamfer, "Bubble");
		DeviceUI.VStack(image, 4f, new RectOffset(18, 18, 12, 12));
		image.Layout(-1f, 640f);
		if (isNew)
		{
			DeviceUI.Img(image.transform, c.accent.Alpha(0.7f), DeviceUI.ChamferBorder, "New").gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
		}
		string s = (m.fromPlayer ? "YOU" : (m.voicemail ? (c.name.ToUpperInvariant() + "  //  VOICEMAIL") : c.name.ToUpperInvariant()));
		DeviceUI.Text(image.transform, DeviceUI.Track(s), DeviceFonts.Display, 10, m.fromPlayer ? DeviceUI.Hex("#6fc3ff") : c.accent, TextAnchor.UpperLeft).Layout(16f);
		DeviceUI.Text(image.transform, m.text, DeviceFonts.Body, 20, TextMain, TextAnchor.UpperLeft, wrap: true).Layout();
	}

	private void BuildButtons(Contact c)
	{
		DeviceUI.Clear(_buttons);
		bool flag = PhoneCall.Busy && PhoneCall.Contact == c;
		_shownState = PhoneCall.State;
		_shownCallContact = ((PhoneCall.Contact != null) ? PhoneCall.Contact.id : null);
		if (flag && PhoneCall.State == CallState.Ringing)
		{
			Btn("ANSWER", ButtonLook.Solid(Accent, Bg), PhoneCall.Answer);
			Btn("DECLINE", ButtonLook.Outline(Red, PanelBg), PhoneCall.Decline);
		}
		else if (flag)
		{
			Btn("HANG UP", ButtonLook.Solid(Red, Bg), PhoneCall.HangUp);
		}
		else
		{
			if (c.noCalls)
			{
				return;
			}
			Btn("CALL", ButtonLook.Outline(c.accent, PanelBg), delegate
			{
				if (!PhoneCall.Dial(c))
				{
					DeviceSounds.Deny();
				}
			}).interactable = !PhoneCall.Busy;
		}
	}

	private Button Btn(string label, ButtonLook look, Action onClick)
	{
		Button button = DeviceUI.Button(_buttons, DeviceUI.Track(label), look, onClick, DeviceFonts.Display, 13, label);
		button.Layout(46f, 140f);
		return button;
	}

	private void UpdateStatus()
	{
		Contact contact = ContactsBook.Get(_selected);
		if (contact == null)
		{
			return;
		}
		bool num = PhoneCall.Busy && PhoneCall.Contact == contact;
		if (PhoneCall.State != _shownState || ((PhoneCall.Contact != null) ? PhoneCall.Contact.id : null) != _shownCallContact)
		{
			BuildButtons(contact);
		}
		if (!num)
		{
			_status.text = DeviceUI.Track(contact.noCalls ? "MESSAGES ONLY" : "AVAILABLE");
			_status.color = TextDim;
			return;
		}
		switch (PhoneCall.State)
		{
		case CallState.Ringing:
			_status.text = DeviceUI.Track("INCOMING CALL");
			_status.color = contact.accent;
			break;
		case CallState.Dialing:
			_status.text = DeviceUI.Track("CALLING...");
			_status.color = TextDim;
			break;
		default:
		{
			int num2 = Mathf.FloorToInt(PhoneCall.Elapsed);
			_status.text = DeviceUI.Track("ON CALL  " + (num2 / 60).ToString("00") + ":" + (num2 % 60).ToString("00"));
			_status.color = DeviceUI.Hex("#53e39b");
			break;
		}
		}
	}

	public override bool OnBack()
	{
		return false;
	}
}
