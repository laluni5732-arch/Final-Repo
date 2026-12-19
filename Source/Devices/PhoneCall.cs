using System;
using System.Collections;
using System.Collections.Generic;
using CyberpunkCity;
using GameHUD;
using GameMenu;
using UnityEngine;
using UnityEngine.UI;
using Voices;

namespace Devices;

public static class PhoneCall
{
	private sealed class Pending
	{
		public Contact contact;

		public List<CallLine> lines;

		public Action<CallResult> done;

		public float ring;

		public bool voicemail;

		public bool outgoing;
	}

	private sealed class Runner : MonoBehaviour
	{
		private AudioSource _ring;

		private Canvas _canvas;

		private CanvasGroup _cardGroup;

		private CanvasGroup _subGroup;

		private RectTransform _card;

		private Image _cardFrame;

		private Image _avatar;

		private Text _initials;

		private Text _name;

		private Text _role;

		private Text _status;

		private Text _hint;

		private Text _sub;

		private float _cardAlpha;

		private float _subAlpha;

		private bool _running;

		private static bool Paused
		{
			get
			{
				if (!(Time.timeScale <= 0f))
				{
					return PauseMenu.IsPaused;
				}
				return true;
			}
		}

		private void Awake()
		{
			_ring = base.gameObject.AddComponent<AudioSource>();
			_ring.spatialBlend = 0f;
			_ring.playOnAwake = false;
			_ring.loop = true;
			_ring.clip = Tones.Ring;
			BuildHud();
		}

		public void Pump(bool now)
		{
			if (!_running && Queue.Count != 0 && (now || (!Hold && Ready())))
			{
				_running = true;
				StartCoroutine(Run(Queue.Dequeue()));
			}
		}

		private static bool Ready()
		{
			CityPlayerController active = CityPlayerController.Active;
			if (active != null && active.isActiveAndEnabled)
			{
				return !Paused;
			}
			return false;
		}

		private void Update()
		{
			Pump(now: false);
			UpdateHud();
		}

		private IEnumerator Run(Pending p)
		{
			_current = p;
			Contact = p.contact;
			_stop = false;
			_answer = false;
			Elapsed = 0f;
			CurrentLine = "";
			CallResult result = CallResult.Finished;
			if (p.outgoing)
			{
				SetState(CallState.Dialing);
				_ring.clip = Tones.Dial;
				_ring.volume = 0.35f * HUDAudio.Volume;
				_ring.Play();
				float wait = UnityEngine.Random.Range(2.2f, 3.4f);
				for (float t = 0f; t < wait; t += Time.unscaledDeltaTime)
				{
					if (_stop)
					{
						break;
					}
					yield return null;
				}
				_ring.Stop();
				if (_stop)
				{
					Finish(p, CallResult.HungUp);
					yield break;
				}
				List<CallLine> list = null;
				try
				{
					if (!p.contact.noCalls && p.contact.onPlayerCall != null)
					{
						IEnumerable<CallLine> enumerable = p.contact.onPlayerCall(p.contact);
						if (enumerable != null)
						{
							list = new List<CallLine>(enumerable);
						}
					}
				}
				catch (Exception exception)
				{
					Debug.LogException(exception);
				}
				if (list == null || list.Count == 0)
				{
					result = CallResult.NoAnswer;
					string text = ((!string.IsNullOrEmpty(p.contact.voicemailGreeting)) ? p.contact.voicemailGreeting : ("You've reached " + p.contact.name + ". Leave a message."));
					list = new List<CallLine> { CallLine.Them(text) };
				}
				p.lines = list;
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
					if (!Paused)
					{
						RingLeft -= Time.unscaledDeltaTime;
					}
					yield return null;
				}
				_ring.Stop();
				if (!_answer)
				{
					CallResult r = ((!_stop) ? CallResult.Missed : _stopAs);
					if (p.voicemail)
					{
						ContactsBook.Voicemail(p.contact, p.lines);
					}
					Finish(p, r);
					yield break;
				}
				HUDAudio.Play(HUDAudio.UIClick, 0.6f, 0.8f);
			}
			SetState(CallState.Talking);
			if (!p.outgoing)
			{
				yield return Wait(0.35f);
			}
			foreach (CallLine line in p.lines)
			{
				if (_stop)
				{
					break;
				}
				if (!string.IsNullOrEmpty(line.text))
				{
					CurrentIsPlayer = line.player;
					CurrentLine = line.text;
					VoiceProfile profile = ((!line.player) ? p.contact.CallVoice : (((PlayerVoice != null) ? PlayerVoice() : null) ?? VoiceCast.Player));
					yield return VoiceSequence.SayAndWait(profile, line.text, null, line.spoken, () => _stop, null, 0f, 9f, 0.3f);
				}
			}
			CurrentLine = "";
			if (_stop)
			{
				result = _stopAs;
			}
			HUDAudio.Play(HUDAudio.UIClick, 0.6f, 0.6f);
			Finish(p, result);
		}

		private IEnumerator Wait(float s)
		{
			for (float t = 0f; t < s; t += Time.unscaledDeltaTime)
			{
				if (_stop)
				{
					break;
				}
				yield return null;
			}
		}

		private void Finish(Pending p, CallResult r)
		{
			_ring.Stop();
			SetState(CallState.None);
			Contact = null;
			CurrentLine = "";
			_current = null;
			_running = false;
			try
			{
				p.done?.Invoke(r);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
			try
			{
				PhoneCall.Ended?.Invoke(p.contact, r);
			}
			catch (Exception exception2)
			{
				Debug.LogException(exception2);
			}
		}

		private void BuildHud()
		{
			GameObject gameObject = new GameObject("Call HUD", typeof(RectTransform));
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			_canvas = gameObject.AddComponent<Canvas>();
			_canvas.renderMode = RenderMode.ScreenSpaceOverlay;
			_canvas.sortingOrder = 45;
			CanvasScaler canvasScaler = gameObject.AddComponent<CanvasScaler>();
			canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
			canvasScaler.matchWidthOrHeight = 0.5f;
			UIAccess.MarkHud(canvasScaler);
			RectTransform parent = (RectTransform)gameObject.transform;
			_card = DeviceUI.Rect(parent, "Call Card").Anchor(new Vector2(1f, 0.355f), new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(470f, 148f));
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
			RectTransform rectTransform = DeviceUI.Rect(parent, "Call Subtitle").Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 210f), new Vector2(1300f, 90f));
			_subGroup = rectTransform.gameObject.AddComponent<CanvasGroup>();
			_subGroup.alpha = 0f;
			_subGroup.blocksRaycasts = false;
			_sub = DeviceUI.Text(rectTransform, "", DeviceFonts.BodyBold, 28, HUDTheme.TextMain, TextAnchor.LowerCenter, wrap: true);
			_sub.rectTransform.FillParent();
			DeviceUI.Shadow(_sub, 2f, 0.9f);
		}

		private void UpdateHud()
		{
			float unscaledDeltaTime = Time.unscaledDeltaTime;
			Contact contact = Contact;
			bool flag = contact != null && State != CallState.None;
			_cardAlpha = Mathf.MoveTowards(_cardAlpha, flag ? 1f : 0f, unscaledDeltaTime * 5f);
			_cardGroup.alpha = _cardAlpha;
			_canvas.enabled = _cardAlpha > 0f || _subAlpha > 0f;
			if (flag)
			{
				Color accent = contact.accent;
				_avatar.color = accent;
				_initials.text = contact.Initials;
				_name.text = contact.name.ToUpperInvariant();
				_role.text = (string.IsNullOrEmpty(contact.number) ? contact.role : (contact.role + "   //   " + contact.number));
				float a = ((State == CallState.Ringing) ? (0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f))) : 0.85f);
				_cardFrame.color = accent.WithAlpha(a);
				if (State == CallState.Talking)
				{
					Elapsed += unscaledDeltaTime;
				}
				switch (State)
				{
				case CallState.Ringing:
					_status.text = DeviceUI.Track("INCOMING CALL");
					_status.color = accent;
					_hint.text = "<color=#" + HUDTheme.Hex(accent) + ">[" + Keybinds.Name(GameAction.Armband) + "]</color>  ANSWER     <color=#" + HUDTheme.Hex(HUDTheme.TextDim) + ">voicemail in " + Mathf.CeilToInt(Mathf.Max(0f, RingLeft)) + "s</color>";
					_card.anchoredPosition = new Vector2(-28f + Mathf.Sin(Time.unscaledTime * 40f) * ((Mathf.Repeat(Time.unscaledTime, 1.2f) < 0.4f) ? 1.5f : 0f), 0f);
					break;
				case CallState.Dialing:
					_status.text = DeviceUI.Track("CALLING...");
					_status.color = HUDTheme.TextDim;
					_hint.text = "<color=#" + HUDTheme.Hex(HUDTheme.TextDim) + ">Hang up in the Contacts app</color>";
					_card.anchoredPosition = new Vector2(-28f, 0f);
					break;
				default:
				{
					int num = Mathf.FloorToInt(Elapsed);
					_status.text = DeviceUI.Track("ON CALL  " + (num / 60).ToString("00") + ":" + (num % 60).ToString("00"));
					_status.color = HUDTheme.Heal;
					_hint.text = "";
					_card.anchoredPosition = new Vector2(-28f, 0f);
					break;
				}
				}
			}
			bool flag2 = flag && State == CallState.Talking && !string.IsNullOrEmpty(CurrentLine);
			_subAlpha = Mathf.MoveTowards(_subAlpha, flag2 ? 1f : 0f, unscaledDeltaTime * 6f);
			_subGroup.alpha = _subAlpha;
			if (flag2)
			{
				string text = (CurrentIsPlayer ? PlayerName : contact.name);
				Color c = (CurrentIsPlayer ? HUDTheme.Accent : contact.accent);
				_sub.text = "<color=#" + HUDTheme.Hex(c) + ">" + text.ToUpperInvariant() + ":</color>  " + CurrentLine;
			}
		}
	}

	private static class Tones
	{
		private const int Rate = 44100;

		private static AudioClip _ring;

		private static AudioClip _dial;

		private static AudioClip _ping;

		public static AudioClip Ring
		{
			get
			{
				if (!(_ring != null))
				{
					return _ring = Make("Ring", 2.6f, delegate(float t)
					{
						if (!(t < 0.42f) && (!(t > 0.6f) || !(t < 1.02f)))
						{
							return 0f;
						}
						float num = 0.5f + 0.5f * Mathf.Sign(Mathf.Sin(t * MathF.PI * 2f * 16f));
						return (Mathf.Sin(t * MathF.PI * 2f * 880f) * 0.5f + Mathf.Sin(t * MathF.PI * 2f * 1320f) * 0.25f) * (0.55f + 0.45f * num) * 0.5f;
					});
				}
				return _ring;
			}
		}

		public static AudioClip Dial
		{
			get
			{
				if (!(_dial != null))
				{
					return _dial = Make("Dial", 3f, (float t) => (!(t < 1.2f)) ? 0f : ((Mathf.Sin(t * MathF.PI * 2f * 440f) + Mathf.Sin(t * MathF.PI * 2f * 480f)) * 0.22f));
				}
				return _dial;
			}
		}

		public static AudioClip Ping
		{
			get
			{
				if (!(_ping != null))
				{
					return _ping = Make("Ping", 0.32f, delegate(float t)
					{
						float num = ((t < 0.12f) ? 1046f : 1568f);
						float num2 = ((t < 0.12f) ? Mathf.Exp((0f - t) * 18f) : Mathf.Exp((0f - (t - 0.12f)) * 12f));
						return Mathf.Sin(t * MathF.PI * 2f * num) * num2 * 0.5f;
					});
				}
				return _ping;
			}
		}

		private static AudioClip Make(string name, float seconds, Func<float, float> f)
		{
			int num = Mathf.Max(1, (int)(44100f * seconds));
			float[] array = new float[num];
			for (int i = 0; i < num; i++)
			{
				float arg = (float)i / 44100f;
				array[i] = Mathf.Clamp(f(arg), -1f, 1f);
			}
			for (int j = 1; j < num; j++)
			{
				array[j] = Mathf.Lerp(array[j - 1], array[j], 0.6f);
			}
			AudioClip audioClip = AudioClip.Create("Phone_" + name, num, 1, 44100, stream: false);
			audioClip.SetData(array, 0);
			audioClip.hideFlags = HideFlags.DontSave;
			return audioClip;
		}
	}

	public static bool Hold;

	public static Func<VoiceProfile> PlayerVoice;

	public static string PlayerName = "YOU";

	private static readonly Queue<Pending> Queue = new Queue<Pending>();

	private static Pending _current;

	private static Runner _runner;

	private static bool _answer;

	private static bool _stop;

	private static CallResult _stopAs;

	public static CallState State { get; private set; }

	public static Contact Contact { get; private set; }

	public static bool Busy => State != CallState.None;

	public static string CurrentLine { get; private set; } = "";

	public static bool CurrentIsPlayer { get; private set; }

	public static float Elapsed { get; private set; }

	public static float RingLeft { get; private set; }

	public static event Action<CallState> StateChanged;

	public static event Action<Contact, CallResult> Ended;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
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
		PhoneCall.StateChanged = null;
		PhoneCall.Ended = null;
	}

	public static bool Incoming(Contact c, IEnumerable<CallLine> lines, Action<CallResult> done = null, float ringSeconds = 16f, bool voicemail = true)
	{
		if (c == null)
		{
			return false;
		}
		Queue.Enqueue(new Pending
		{
			contact = c,
			lines = ((lines != null) ? new List<CallLine>(lines) : new List<CallLine>()),
			done = done,
			ring = Mathf.Max(3f, ringSeconds),
			voicemail = voicemail
		});
		Ensure();
		return true;
	}

	public static bool Dial(Contact c)
	{
		if (c == null || Busy)
		{
			return false;
		}
		Queue.Enqueue(new Pending
		{
			contact = c,
			outgoing = true
		});
		Ensure();
		_runner.Pump(now: true);
		return true;
	}

	public static void Answer()
	{
		if (State == CallState.Ringing)
		{
			_answer = true;
		}
	}

	public static void Decline()
	{
		if (State == CallState.Ringing)
		{
			_stop = true;
			_stopAs = CallResult.Declined;
		}
	}

	public static void HangUp()
	{
		if (State == CallState.Talking || State == CallState.Dialing)
		{
			_stop = true;
			_stopAs = CallResult.HungUp;
		}
		else
		{
			Decline();
		}
	}

	public static bool HandleArmbandKey()
	{
		if (State != CallState.Ringing || _current == null || _current.outgoing)
		{
			return false;
		}
		Answer();
		return true;
	}

	public static void Ping()
	{
		HUDAudio.Play(Tones.Ping, 0.7f);
	}

	private static void Ensure()
	{
		if (!(_runner != null))
		{
			GameObject gameObject = new GameObject("[Phone Calls]");
			UnityEngine.Object.DontDestroyOnLoad(gameObject);
			_runner = gameObject.AddComponent<Runner>();
		}
	}

	private static void SetState(CallState s)
	{
		if (State == s)
		{
			return;
		}
		State = s;
		try
		{
			PhoneCall.StateChanged?.Invoke(s);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}
}
