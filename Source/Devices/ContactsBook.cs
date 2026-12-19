using System;
using System.Collections.Generic;
using System.Text;
using GameHUD;
using UnityEngine;

namespace Devices;

public static class ContactsBook
{
	private static readonly Dictionary<string, Contact> ById = new Dictionary<string, Contact>(StringComparer.OrdinalIgnoreCase);

	private static readonly List<Contact> Order = new List<Contact>();

	private static readonly HashSet<string> KnownIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private static readonly List<ContactMessage> Messages = new List<ContactMessage>();

	private static readonly HashSet<string> Flags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private static bool _loaded;

	public static Func<float> MainMenuClock;

	private static bool _presets;

	private static float Now
	{
		get
		{
			if (MainMenuClock == null)
			{
				return Time.realtimeSinceStartup;
			}
			return MainMenuClock();
		}
	}

	public static IReadOnlyList<Contact> All
	{
		get
		{
			EnsurePresets();
			return Order;
		}
	}

	public static int UnreadTotal
	{
		get
		{
			int num = 0;
			foreach (ContactMessage message in Messages)
			{
				if (!message.read && !message.fromPlayer)
				{
					num++;
				}
			}
			return num;
		}
	}

	public static event Action Changed;

	public static event Action<Contact, ContactMessage> MessageReceived;

	public static event Action<Contact> Revealed;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		ById.Clear();
		Order.Clear();
		KnownIds.Clear();
		Messages.Clear();
		Flags.Clear();
		_loaded = false;
		ContactsBook.Changed = null;
		ContactsBook.MessageReceived = null;
		ContactsBook.Revealed = null;
	}

	public static Contact Register(Contact c)
	{
		if (c == null || string.IsNullOrEmpty(c.id))
		{
			return null;
		}
		EnsurePresets();
		if (ById.TryGetValue(c.id, out var value))
		{
			Order.Remove(value);
		}
		ById[c.id] = c;
		Order.Add(c);
		if (c.startsKnown && !_loaded)
		{
			KnownIds.Add(c.id);
		}
		Raise();
		return c;
	}

	public static Contact Get(string id)
	{
		EnsurePresets();
		if (id == null || !ById.TryGetValue(id, out var value))
		{
			return null;
		}
		return value;
	}

	public static bool IsKnown(string id)
	{
		if (id != null)
		{
			return KnownIds.Contains(id);
		}
		return false;
	}

	public static List<Contact> Known()
	{
		EnsurePresets();
		List<Contact> list = new List<Contact>();
		foreach (Contact item in Order)
		{
			if (KnownIds.Contains(item.id))
			{
				list.Add(item);
			}
		}
		list.Sort(delegate(Contact a, Contact b)
		{
			ContactMessage contactMessage = Last(a.id);
			ContactMessage contactMessage2 = Last(b.id);
			float value = contactMessage?.at ?? (-1f);
			int num = (contactMessage2?.at ?? (-1f)).CompareTo(value);
			return (num == 0) ? Order.IndexOf(a).CompareTo(Order.IndexOf(b)) : num;
		});
		return list;
	}

	public static void Reveal(string id, bool quiet = false)
	{
		Contact contact = Get(id);
		if (contact != null && KnownIds.Add(contact.id))
		{
			if (!quiet)
			{
				HUDMessages.Show("NEW CONTACT  //  " + contact.name.ToUpperInvariant(), contact.accent);
			}
			try
			{
				ContactsBook.Revealed?.Invoke(contact);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
			Raise();
		}
	}

	public static void Forget(string id)
	{
		if (id != null && KnownIds.Remove(id))
		{
			Raise();
		}
	}

	public static ContactMessage Message(string id, string text, bool quiet = false)
	{
		Contact contact = Get(id);
		if (contact == null || string.IsNullOrEmpty(text))
		{
			return null;
		}
		if (!KnownIds.Contains(contact.id))
		{
			Reveal(contact.id, quiet: true);
		}
		ContactMessage contactMessage = new ContactMessage
		{
			contact = contact.id,
			text = text,
			at = Now
		};
		Messages.Add(contactMessage);
		if (!quiet)
		{
			HUDMessages.Show("MESSAGE  //  " + contact.name.ToUpperInvariant() + ":  " + Short(text, 60), contact.accent);
			PhoneCall.Ping();
		}
		try
		{
			ContactsBook.MessageReceived?.Invoke(contact, contactMessage);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		Raise();
		return contactMessage;
	}

	public static ContactMessage Reply(string id, string text)
	{
		Contact contact = Get(id);
		if (contact == null || string.IsNullOrEmpty(text))
		{
			return null;
		}
		ContactMessage contactMessage = new ContactMessage
		{
			contact = contact.id,
			text = text,
			fromPlayer = true,
			at = Now,
			read = true
		};
		Messages.Add(contactMessage);
		Raise();
		return contactMessage;
	}

	internal static void Voicemail(Contact c, IEnumerable<CallLine> lines)
	{
		StringBuilder stringBuilder = new StringBuilder();
		foreach (CallLine line in lines)
		{
			if (!line.player && !string.IsNullOrEmpty(line.text))
			{
				if (stringBuilder.Length > 0)
				{
					stringBuilder.Append(' ');
				}
				stringBuilder.Append(line.text);
			}
		}
		if (stringBuilder.Length != 0)
		{
			if (!KnownIds.Contains(c.id))
			{
				Reveal(c.id, quiet: true);
			}
			Messages.Add(new ContactMessage
			{
				contact = c.id,
				text = stringBuilder.ToString(),
				at = Now,
				voicemail = true
			});
			HUDMessages.Show("MISSED CALL  //  " + c.name.ToUpperInvariant() + "  (voicemail in Contacts)", c.accent);
			Raise();
		}
	}

	public static List<ContactMessage> Thread(string id)
	{
		List<ContactMessage> list = new List<ContactMessage>();
		foreach (ContactMessage message in Messages)
		{
			if (string.Equals(message.contact, id, StringComparison.OrdinalIgnoreCase))
			{
				list.Add(message);
			}
		}
		return list;
	}

	public static ContactMessage Last(string id)
	{
		for (int num = Messages.Count - 1; num >= 0; num--)
		{
			if (string.Equals(Messages[num].contact, id, StringComparison.OrdinalIgnoreCase))
			{
				return Messages[num];
			}
		}
		return null;
	}

	public static int Unread(string id)
	{
		int num = 0;
		foreach (ContactMessage message in Messages)
		{
			if (!message.read && !message.fromPlayer && string.Equals(message.contact, id, StringComparison.OrdinalIgnoreCase))
			{
				num++;
			}
		}
		return num;
	}

	public static void MarkRead(string id)
	{
		bool flag = false;
		foreach (ContactMessage message in Messages)
		{
			if (!message.read && string.Equals(message.contact, id, StringComparison.OrdinalIgnoreCase))
			{
				message.read = true;
				flag = true;
			}
		}
		if (flag)
		{
			Raise();
		}
	}

	public static bool Call(string id, IEnumerable<CallLine> lines, Action<CallResult> done = null, float ringSeconds = 16f, bool voicemail = true)
	{
		Contact contact = Get(id);
		if (contact == null)
		{
			return false;
		}
		return PhoneCall.Incoming(contact, lines, done, ringSeconds, voicemail);
	}

	public static bool HasFlag(string flag)
	{
		if (!string.IsNullOrEmpty(flag))
		{
			return Flags.Contains(flag);
		}
		return false;
	}

	public static void SetFlag(string flag, bool on = true)
	{
		if (!string.IsNullOrEmpty(flag) && (on ? Flags.Add(flag) : Flags.Remove(flag)))
		{
			Raise();
		}
	}

	public static ContactsSaveData Capture()
	{
		ContactsSaveData contactsSaveData = new ContactsSaveData
		{
			version = 1
		};
		contactsSaveData.known.AddRange(KnownIds);
		foreach (ContactMessage message in Messages)
		{
			contactsSaveData.messages.Add(new ContactMessage
			{
				contact = message.contact,
				fromPlayer = message.fromPlayer,
				text = message.text,
				at = message.at,
				read = message.read,
				voicemail = message.voicemail
			});
		}
		contactsSaveData.flags.AddRange(Flags);
		return contactsSaveData;
	}

	public static void Load(ContactsSaveData d)
	{
		EnsurePresets();
		KnownIds.Clear();
		Messages.Clear();
		Flags.Clear();
		if (d == null || d.version == 0)
		{
			foreach (Contact item in Order)
			{
				if (item.startsKnown)
				{
					KnownIds.Add(item.id);
				}
			}
		}
		else
		{
			if (d.known != null)
			{
				foreach (string item2 in d.known)
				{
					if (!string.IsNullOrEmpty(item2))
					{
						KnownIds.Add(item2);
					}
				}
			}
			if (d.messages != null)
			{
				foreach (ContactMessage message in d.messages)
				{
					if (message != null && !string.IsNullOrEmpty(message.contact))
					{
						Messages.Add(message);
					}
				}
			}
			if (d.flags != null)
			{
				foreach (string flag in d.flags)
				{
					if (!string.IsNullOrEmpty(flag))
					{
						Flags.Add(flag);
					}
				}
			}
		}
		_loaded = true;
		Raise();
	}

	private static void Raise()
	{
		try
		{
			ContactsBook.Changed?.Invoke();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	public static string Short(string s, int max)
	{
		if (!string.IsNullOrEmpty(s) && s.Length > max)
		{
			return s.Substring(0, max - 3) + "...";
		}
		return s;
	}

	private static void EnsurePresets()
	{
		if (_presets)
		{
			return;
		}
		_presets = true;
		foreach (Contact item in StoryContacts.Presets())
		{
			ById[item.id] = item;
			Order.Add(item);
			if (item.startsKnown)
			{
				KnownIds.Add(item.id);
			}
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetPresets()
	{
		_presets = false;
	}
}
