using System;
using System.Collections.Generic;

namespace Devices;

[Serializable]
public class ContactsSaveData
{
	public int version;

	public List<string> known = new List<string>();

	public List<ContactMessage> messages = new List<ContactMessage>();

	public List<string> flags = new List<string>();
}
