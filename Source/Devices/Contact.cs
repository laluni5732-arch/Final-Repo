using System;
using System.Collections.Generic;
using UnityEngine;
using Voices;

namespace Devices;

public sealed class Contact
{
	public string id;

	public string name;

	public string role = "";

	public string number = "";

	public Color accent = new Color(0.35f, 0.85f, 1f);

	public VoiceProfile voice;

	public Sprite portrait;

	public bool startsKnown;

	public bool noCalls;

	public Func<Contact, IEnumerable<CallLine>> onPlayerCall;

	public string voicemailGreeting = "";

	public string Initials
	{
		get
		{
			string[] array = (name ?? "?").Replace("The ", "").Split(new char[3] { ' ', '-', '.' }, StringSplitOptions.RemoveEmptyEntries);
			if (array.Length == 0)
			{
				return "?";
			}
			if (array.Length == 1)
			{
				return array[0].Substring(0, Mathf.Min(2, array[0].Length)).ToUpperInvariant();
			}
			return (array[0].Substring(0, 1) + array[^1].Substring(0, 1)).ToUpperInvariant();
		}
	}

	public VoiceProfile CallVoice => VoiceCast.OverArmband(voice ?? VoiceCast.HscDispatch);
}
