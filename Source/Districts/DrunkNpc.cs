using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.Rendering;
using Voices;

namespace Districts;

public class DrunkNpc : StaffNpc
{
	private float _phase;

	private float _hicAt;

	private Quaternion _baseRot;

	private Vector3 _basePos;

	private static readonly string[] NewGreetings = new string[3] { "Heyyy... friend. *hic* You got a minute? I got a... a proposition.", "You look like a good person. *hic* Do a good person a favour?", "Shhh. Don't tell nobody. I'm out of beer. *hic* It's a crisis." };

	private static readonly string[] BeerGreetings = new string[2] { "Is that... *hic* ...is that what I think it is? Oh, you beautiful human.", "You came back! And you brought FRIENDS. Twelve of 'em. *hic*" };

	private static readonly string[] WaitingGreetings = new string[3] { "Any luck? *hic* I'm dyin' out here.", "The 24/7! Neon Lager, the twelve-pack. *hic* You can't miss it.", "Still dry. Still waiting. *hic*" };

	private static readonly string[] DoneGreetings = new string[3] { "My hero! *hic* Best beer I ever had.", "There they are. Legend. *hic*", "Pull up a crate. Oh wait, I'm on it. *hic*" };

	private const string WrongLine = "Wrong? Nothin's wrong! *hic* 'Cept I'm dry as a desert and the 24/7 won't serve me no more. Somethin' about singing. Loudly.";

	private const string AcceptLine = "You'd do that? *hic* A case of beer, friend. Neon Lager, any 24/7 store sells it. Bring it here and I'll make it worth your while. Cash or... I know things. Useful things.";

	private static readonly string[] NewFarewells = new string[2] { "Suit yourself. *hic* I'll be here. Obviously.", "Fine, fine. *hic*" };

	private static readonly string PaidLine = "*crack* Ahhh. Worth every cent. *hic* There, " + StaffNpc.Money(2000L) + ", sent it to your account. I'm good for it. Today.";

	private static readonly string RewardLine = StaffNpc.Money(2000L) + ", cash. Or a trick or two from when I hunted bounties myself. *hic* Your pick.";

	private const string TeachLine = "*crack* Okay. Listen close, 'cause I won't remember sayin' it. *hic* Twenty years I hunted bounties in this town. Breathe out before you squeeze. Never stand in a doorway. And never, ever trust a man who drinks alone. ...Except me.";

	private const string WhereLine = "Any 24/7 store, the corner shops. *hic* Case of Neon Lager. I put it on your map. Or... you did. Somebody did.";

	private static readonly string[] WaitingFarewells = new string[2] { "Hurry back. *hic*", "I'll... I'll just wait here." };

	private static readonly string[] HowsTheBeer = new string[3] { "Cold. Perfect. Gone. *hic* In that order.", "I'm savouring it. One can an hour. Okay, two.", "Best thing that happened to me all week. Don't tell my ex. *hic*" };

	private const string DoneFarewell = "Take care, legend. *hic*";

	private static readonly Dictionary<Color, Material> Mats = new Dictionary<Color, Material>();

	protected override StaffRole VoiceRole => StaffRole.Drunk;

	public override string Prompt
	{
		get
		{
			if (DrunkBeerQuest.Stage == 1 && DrunkBeerQuest.HasBeer)
			{
				return "Give the beer to " + FirstName;
			}
			if (DrunkBeerQuest.Stage != 0)
			{
				return "Talk to " + FirstName;
			}
			return "Talk to " + FirstName + "  (side quest)";
		}
	}

	private string FirstName => personName.Split(' ')[0];

	protected override void OnSpawned()
	{
		_phase = Random.value * 10f;
		Vector3 position = base.transform.position;
		float num = ((base.Rig != null) ? Mathf.Max(0f, base.Rig.HipHeight - 0.52f) : 0.45f);
		if (base.Rig != null)
		{
			base.Rig.Sit = 1f;
			base.Rig.Hunch = 0f;
			base.Rig.ApplyNow();
		}
		base.transform.position = position - Vector3.up * num;
		_basePos = base.transform.position;
		_baseRot = base.transform.rotation;
		CapsuleCollider component = GetComponent<CapsuleCollider>();
		if (component != null)
		{
			component.center = new Vector3(0f, num + 0.7f, 0.1f);
			component.height = 1.45f;
			component.radius = 0.4f;
		}
		Transform transform = new GameObject("Drunk's Spot").transform;
		transform.SetParent(base.transform.parent, worldPositionStays: false);
		transform.SetPositionAndRotation(position, base.transform.rotation);
		Material mat = Mat(new Color(0.36f, 0.24f, 0.13f), 0f, 0.15f);
		Material glass = Mat(new Color(0.1f, 0.28f, 0.12f), 0f, 0.85f);
		Material glass2 = Mat(new Color(0.3f, 0.15f, 0.05f), 0f, 0.85f);
		Material mat2 = Mat(new Color(0.7f, 0.53f, 0.3f), 0f, 0.1f);
		Box(transform, "Crate", new Vector3(0f, 0.23f, -0.12f), Quaternion.Euler(0f, 4f, 0f), new Vector3(0.52f, 0.46f, 0.42f), mat, solid: true);
		for (int i = 0; i < 3; i++)
		{
			Box(transform, "Slat", new Vector3(0f, 0.08f + (float)i * 0.15f, -0.026999995f), Quaternion.Euler(0f, 4f, 0f), new Vector3(0.54f, 0.05f, 0.02f), Mat(new Color(0.28f, 0.18f, 0.1f), 0f, 0.1f), solid: false);
		}
		Bottle(transform, new Vector3(0.42f, 0f, 0.18f), Quaternion.identity, glass);
		Bottle(transform, new Vector3(0.5f, 0f, -0.05f), Quaternion.identity, glass2);
		Bottle(transform, new Vector3(-0.45f, 0.035f, 0.35f), Quaternion.Euler(90f, 0f, 35f), glass2);
		Box(transform, "Empty Case", new Vector3(-0.5f, 0.06f, -0.15f), Quaternion.Euler(0f, -20f, 0f), new Vector3(0.36f, 0.12f, 0.26f), mat2, solid: false);
		MinimapMarker.Add(base.gameObject, MinimapIcon.Diamond, base.Accent, "!", "Side quest: " + DrunkBeerQuest.Instance.Title, clampToEdge: false, 22f, 15).category = MapCategory.Quest;
		RefreshMarker();
	}

	private void RefreshMarker()
	{
		MinimapMarker component = GetComponent<MinimapMarker>();
		if (component != null)
		{
			component.enabled = !DrunkBeerQuest.Instance.Done;
		}
	}

	protected override void Update()
	{
		base.Update();
		float num = Time.time + _phase;
		float z = Mathf.Sin(num * 0.9f) * 3.5f + Mathf.Sin(num * 2.3f) * 1.2f;
		float x = Mathf.Max(0f, Mathf.Sin(num * 0.21f) - 0.85f) * 40f;
		base.transform.SetPositionAndRotation(_basePos, _baseRot * Quaternion.Euler(x, 0f, z));
		if (base.Rig != null)
		{
			base.Rig.Sit = 1f;
		}
		CityPlayerController active = CityPlayerController.Active;
		if (active != null && Time.time >= _hicAt && NpcDialog.Current == null)
		{
			if ((active.transform.position - base.transform.position).magnitude < 9f)
			{
				_hicAt = Time.time + Random.Range(5f, 11f);
				if (DrunkBeerQuest.Stage == 0)
				{
					HUDMessages.Show(FirstName + ":  " + StaffNpc.Pick("*hic*", "Hey... hey, you. C'mere a sec. *hic*", "Spare a minute for an old friend? *hic*", "So... thirsty..."), base.Accent);
				}
				else if (DrunkBeerQuest.Stage == 1 && DrunkBeerQuest.HasBeer)
				{
					HUDMessages.Show(FirstName + ":  Is that... is that BEER? *hic*", base.Accent);
				}
			}
			else
			{
				_hicAt = Time.time + 2f;
			}
		}
		if (Time.frameCount % 30 == 0)
		{
			RefreshMarker();
		}
	}

	public override string Greeting()
	{
		switch (DrunkBeerQuest.Stage)
		{
		case 0:
			return StaffNpc.Pick(NewGreetings);
		case 1:
			if (DrunkBeerQuest.HasBeer)
			{
				return StaffNpc.Pick(BeerGreetings);
			}
			return StaffNpc.Pick(WaitingGreetings);
		default:
			return StaffNpc.Pick(DoneGreetings);
		}
	}

	public override List<DialogOption> Options(NpcDialog d)
	{
		List<DialogOption> list = new List<DialogOption>();
		switch (DrunkBeerQuest.Stage)
		{
		case 0:
			list.Add(new DialogOption("What's wrong?", delegate
			{
				d.Say("Wrong? Nothin's wrong! *hic* 'Cept I'm dry as a desert and the 24/7 won't serve me no more. Somethin' about singing. Loudly.");
			}));
			list.Add(new DialogOption("Want me to get you something?", delegate
			{
				DrunkBeerQuest.Accept();
				d.Say("You'd do that? *hic* A case of beer, friend. Neon Lager, any 24/7 store sells it. Bring it here and I'll make it worth your while. Cash or... I know things. Useful things.");
				d.SetOptions(Options(d));
			}));
			list.Add(Leave(d, NewFarewells));
			return list;
		case 1:
			if (DrunkBeerQuest.HasBeer)
			{
				string disabledReason = ((NetAccounts.Current == null) ? "Sign in to your bank on your armband first so he can transfer it." : null);
				list.Add(new DialogOption("Here's your beer. Pay me (" + StaffNpc.Money(2000L) + ")", delegate
				{
					if (!DrunkBeerQuest.TurnIn(cash: true, out var why))
					{
						d.Say(why);
					}
					else
					{
						d.Say(PaidLine);
						d.SetOptions(Options(d));
					}
				}, disabledReason));
				list.Add(new DialogOption("Here's your beer. Teach me something instead (+1 skill point)", delegate
				{
					if (!DrunkBeerQuest.TurnIn(cash: false, out var why))
					{
						d.Say(why);
					}
					else
					{
						d.Say("*crack* Okay. Listen close, 'cause I won't remember sayin' it. *hic* Twenty years I hunted bounties in this town. Breathe out before you squeeze. Never stand in a doorway. And never, ever trust a man who drinks alone. ...Except me.");
						d.SetOptions(Options(d));
					}
				}));
			}
			else
			{
				list.Add(new DialogOption("Where do I get it?", delegate
				{
					DrunkBeerQuest.PointToNextStep();
					d.Say("Any 24/7 store, the corner shops. *hic* Case of Neon Lager. I put it on your map. Or... you did. Somebody did.");
				}));
				list.Add(new DialogOption("What's in it for me?", delegate
				{
					d.Say(RewardLine);
				}));
			}
			list.Add(Leave(d, WaitingFarewells));
			return list;
		default:
			list.Add(new DialogOption("How's the beer?", delegate
			{
				d.Say(StaffNpc.Pick(HowsTheBeer));
			}));
			list.Add(Leave(d, "Take care, legend. *hic*"));
			return list;
		}
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> VoiceLines()
	{
		List<string> list = new List<string>();
		string[][] array = new string[7][] { NewGreetings, BeerGreetings, WaitingGreetings, DoneGreetings, NewFarewells, WaitingFarewells, HowsTheBeer };
		foreach (string[] collection in array)
		{
			list.AddRange(collection);
		}
		list.AddRange(new string[7] { "Wrong? Nothin's wrong! *hic* 'Cept I'm dry as a desert and the 24/7 won't serve me no more. Somethin' about singing. Loudly.", "You'd do that? *hic* A case of beer, friend. Neon Lager, any 24/7 store sells it. Bring it here and I'll make it worth your while. Cash or... I know things. Useful things.", PaidLine, RewardLine, "*crack* Okay. Listen close, 'cause I won't remember sayin' it. *hic* Twenty years I hunted bounties in this town. Breathe out before you squeeze. Never stand in a doorway. And never, ever trust a man who drinks alone. ...Except me.", "Any 24/7 store, the corner shops. *hic* Case of Neon Lager. I put it on your map. Or... you did. Somebody did.", "Take care, legend. *hic*" });
		list.Add("You don't have the beer.");
		list.Add("Sign in to your bank on your armband first so he can transfer it.");
		return StaffNpc.BakeLines(new VoiceProfile[1] { VoiceCast.Drunk }, "City: drunk (beer side quest)", list);
	}

	private static Material Mat(Color c, float metallic, float smooth)
	{
		if (Mats.TryGetValue(c, out var value) && value != null)
		{
			return value;
		}
		Shader shader = Shader.Find("Universal Render Pipeline/Lit");
		value = new Material((shader != null) ? shader : Shader.Find("Standard"))
		{
			name = "Drunk Prop",
			hideFlags = HideFlags.DontSave
		};
		value.SetColor("_BaseColor", c);
		value.color = c;
		value.SetFloat("_Metallic", metallic);
		value.SetFloat("_Smoothness", smooth);
		Mats[c] = value;
		return value;
	}

	private static void Box(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 size, Material mat, bool solid)
	{
		GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
		gameObject.name = name;
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.SetLocalPositionAndRotation(pos, rot);
		gameObject.transform.localScale = size;
		gameObject.GetComponent<Renderer>().sharedMaterial = mat;
		if (!solid)
		{
			Object.Destroy(gameObject.GetComponent<Collider>());
		}
	}

	private static void Bottle(Transform parent, Vector3 pos, Quaternion rot, Material glass)
	{
		Transform transform = new GameObject("Bottle").transform;
		transform.SetParent(parent, worldPositionStays: false);
		transform.SetLocalPositionAndRotation(pos, rot);
		GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
		obj.transform.SetParent(transform, worldPositionStays: false);
		obj.transform.localPosition = new Vector3(0f, 0.09f, 0f);
		obj.transform.localScale = new Vector3(0.07f, 0.09f, 0.07f);
		obj.GetComponent<Renderer>().sharedMaterial = glass;
		Object.Destroy(obj.GetComponent<Collider>());
		GameObject obj2 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
		obj2.transform.SetParent(transform, worldPositionStays: false);
		obj2.transform.localPosition = new Vector3(0f, 0.22f, 0f);
		obj2.transform.localScale = new Vector3(0.028f, 0.05f, 0.028f);
		obj2.GetComponent<Renderer>().sharedMaterial = glass;
		Object.Destroy(obj2.GetComponent<Collider>());
		Renderer[] componentsInChildren = transform.GetComponentsInChildren<Renderer>();
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].shadowCastingMode = ShadowCastingMode.Off;
		}
	}
}
