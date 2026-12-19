using System;

namespace Devices;

[Serializable]
public class ContactMessage
{
	public string contact;

	public bool fromPlayer;

	public string text;

	public float at;

	public bool read;

	public bool voicemail;
}
