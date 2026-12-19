using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using Devices;
using GameHUD;
using Shop;
using UnityEngine;
using Voices;

namespace Districts;

public abstract class StaffNpc : CityInteractable
{
	public string personName = "Staff";

	public string title = "Staff";

	public string place = "";

	public Color accent = new Color(0.35f, 0.85f, 1f);

	public bool female;

	public string facilityId = "";

	private VoiceProfile _voice;

	protected int talks;

	private float _lookW;

	protected const string PaymentFailedSpoken = "Sorry, the payment didn't go through.";

	protected const string DefaultFarewell = "Take care.";

	public BountyRig Rig { get; protected set; }

	public string PersonName => personName;

	public string Title => title;

	public string Place => place;

	public Color Accent => accent;

	public Facility Facility => CityFacilities.Find(facilityId);

	public override string Prompt => "Talk to " + personName;

	protected virtual StaffRole VoiceRole => StaffRole.Generic;

	public virtual VoiceProfile Voice => _voice ?? (_voice = VoiceCast.Staff(personName, female, VoiceRole));

	public Transform Mouth
	{
		get
		{
			if (!(Rig != null) || !(Rig.Head != null))
			{
				return base.transform;
			}
			return Rig.Head;
		}
	}

	protected static NetAccount Account => NetAccounts.Current;

	public abstract string Greeting();

	public virtual (string text, string spoken) GreetingLine()
	{
		return (text: Greeting(), spoken: null);
	}

	public abstract List<DialogOption> Options(NpcDialog dialog);

	public static T Spawn<T>(Transform parent, Vector3 floor, Vector3 facing, Outfit outfit, int seed, string title, string place, Color accent, string facilityId) where T : StaffNpc
	{
		facing.y = 0f;
		if (facing.sqrMagnitude < 0.0001f)
		{
			facing = Vector3.forward;
		}
		GameObject gameObject = new GameObject(typeof(T).Name);
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.SetPositionAndRotation(floor, Quaternion.LookRotation(facing.normalized, Vector3.up));
		T val = gameObject.AddComponent<T>();
		HumanLook humanLook = HumanFactory.Staff(outfit, seed);
		val.female = humanLook.build == HumanBuild.Female;
		val.personName = NameFor(outfit, seed, val.female);
		val.title = title;
		val.place = place;
		val.accent = accent;
		val.facilityId = facilityId ?? "";
		gameObject.name = typeof(T).Name + " (" + val.personName + ")";
		val.Rig = HumanFactory.Create(humanLook, gameObject.transform);
		val.Rig.ApplyNow();
		CapsuleCollider capsuleCollider = gameObject.AddComponent<CapsuleCollider>();
		capsuleCollider.center = new Vector3(0f, 0.95f, 0f);
		capsuleCollider.height = 1.9f;
		capsuleCollider.radius = 0.32f;
		val.OnSpawned();
		return val;
	}

	public static string NameFor(Outfit outfit, int seed, bool female)
	{
		return PersonNames.Full((int)(seed * 31 + outfit), female);
	}

	protected virtual void OnSpawned()
	{
	}

	protected virtual void Update()
	{
		if (!(Rig == null))
		{
			CityPlayerController active = CityPlayerController.Active;
			bool flag = false;
			Vector3 vector = Vector3.zero;
			if (active != null && active.playerCamera != null)
			{
				vector = active.playerCamera.transform.position;
				Vector3 vector2 = vector - base.transform.position;
				vector2.y = 0f;
				flag = vector2.magnitude < 7f && Vector3.Dot(vector2.normalized, base.transform.forward) > -0.2f;
			}
			if (NpcDialog.Current != null && NpcDialog.Current.Npc == this)
			{
				flag = true;
			}
			_lookW = Mathf.MoveTowards(_lookW, flag ? 1f : 0f, Time.deltaTime * 2f);
			Rig.HasLookTarget = _lookW > 0.05f;
			if (Rig.HasLookTarget)
			{
				Vector3 a = ((Rig.Head != null) ? (Rig.Head.position + base.transform.forward * 2f) : (base.transform.position + base.transform.forward * 2f));
				Rig.LookTarget = Vector3.Lerp(a, vector, _lookW);
			}
		}
	}

	public override void Interact()
	{
		if (!NpcDialog.Busy && NpcDialog.LastClosedFrame != Time.frameCount && OverlayWindow.LastClosedFrame != Time.frameCount && ShopDialog.LastClosedFrame != Time.frameCount)
		{
			NpcDialog.Open(this);
			talks++;
		}
	}

	protected static string Pick(params string[] lines)
	{
		if (lines.Length != 0)
		{
			return lines[Random.Range(0, lines.Length)];
		}
		return "";
	}

	protected static int PickIndex(int count)
	{
		if (count > 0)
		{
			return Random.Range(0, count);
		}
		return 0;
	}

	protected static bool Charge(long amount, string memo, out string why)
	{
		why = null;
		if (amount <= 0)
		{
			return true;
		}
		NetAccount current = NetAccounts.Current;
		if (current == null)
		{
			why = "You'll need to be signed in to your bank (open the bank app on your phone or laptop).";
			return false;
		}
		if (!Bank.TryWithdraw(current, amount, memo, out var error))
		{
			why = (string.IsNullOrEmpty(error) ? "Card declined: not enough in the account." : error);
			return false;
		}
		NetAccounts.MarkChanged();
		DeviceSounds.Cash();
		return true;
	}

	protected static string Money(long amount)
	{
		return Bank.Format(amount);
	}

	protected DialogOption Leave(NpcDialog d, params string[] farewells)
	{
		return new DialogOption("Never mind.", delegate
		{
			d.SayAndClose((farewells.Length != 0) ? Pick(farewells) : "Take care.", 1.1f);
		});
	}

	protected static IEnumerable<ScriptedLine> BakeLines(IEnumerable<VoiceProfile> voices, string where, IEnumerable<string> said)
	{
		List<VoiceProfile> vs = new List<VoiceProfile>(voices);
		foreach (string s in said)
		{
			if (string.IsNullOrEmpty(s))
			{
				continue;
			}
			foreach (VoiceProfile item in vs)
			{
				yield return new ScriptedLine(item, s, null, where);
			}
		}
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> VoiceLines()
	{
		return BakeLines(VoiceCast.CityVoices(), "City: staff (default farewell)", new string[1] { "Take care." });
	}
}
