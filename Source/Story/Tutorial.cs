using System;
using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using Devices;
using Districts;
using GameHUD;
using GameMenu;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Voices;

namespace Story;

public class Tutorial : MonoBehaviour
{
	private sealed class Step
	{
		public string title;

		public Func<string> objective;

		public Func<string> keys;

		public Func<Vector3?> target;

		public string targetLabel;

		public Action enter;

		public Func<bool> done;

		public string after;

		public string voice;
	}

	private sealed class TutorialQuest : SideQuest
	{
		public Tutorial owner;

		private Step S
		{
			get
			{
				if (!(owner != null) || owner._steps == null || owner._index < 0 || owner._index >= owner._steps.Length)
				{
					return null;
				}
				return owner._steps[owner._index];
			}
		}

		public override string Id => "tutorial";

		public override string Title
		{
			get
			{
				if (S == null)
				{
					return "Tutorial";
				}
				return S.title;
			}
		}

		public override bool Active
		{
			get
			{
				if (owner != null && !owner._finished)
				{
					return S != null;
				}
				return false;
			}
		}

		public override bool Done
		{
			get
			{
				if (!(owner == null))
				{
					return owner._finished;
				}
				return true;
			}
		}

		public override string Objective => S?.objective?.Invoke() ?? "";

		public override Vector3? Target => S?.target?.Invoke();

		public override Color Accent => Tutorial.Accent;

		public override string Kicker
		{
			get
			{
				if (!(owner != null) || owner._steps == null)
				{
					return "TUTORIAL";
				}
				return "TUTORIAL  " + Mathf.Min(owner._index + 1, owner._steps.Length) + " / " + owner._steps.Length;
			}
		}

		public override int Priority => 100;

		public override bool Large => true;
	}

	private static readonly Color Accent = new Color(0.3f, 0.88f, 1f);

	private Step[] _steps;

	private int _index = -1;

	private float _stepTime;

	private float _between;

	private float _skipHeld;

	private bool _finished;

	private TutorialQuest _quest;

	private Vector3 _moveStart;

	private int _snapshot;

	private bool _slept;

	private bool _callStarted;

	private bool _callOver;

	private VoiceLine _narration;

	private bool _reminded;

	private string _skipShown;

	private const int WeaponGoal = 3;

	private static readonly string[] Guide = new string[11]
	{
		"Welcome back, hunter. This is your H.S.C. Neural OS, and I will walk you through the basics. First, look around and walk across the apartment.", "There is a teddy bear on the bed. Look at it, and press the interact button to pick it up.", "The bear went straight into a trinket slot. Open your inventory to see it. Trinkets only work while they sit in a trinket slot.", "You woke up with nothing on you. Your guns are in the gun locker. Open it, and take each weapon.", "Now the storage chest at the foot of the bed. Take your ammo, your meds and a backpack, then close the chest.", "Pick a weapon from your hotbar, reload it, then aim down the sights.", "Your bed heals you and saves your game. Lie down and get some rest.", "Incoming call. Open your armband to answer it.", "Time to work. Use the H.S.C. terminal on the kitchen counter, or the H.S.C. app on your armband, and accept a contract. Check its recommended level first.", "Open the city map. Your target, the H.S.C. tower and the shops are all marked on it.",
		"That is everything. Take the elevator down to the lobby. The concierge at the front desk can remind you of your apartment number. Good hunting."
	};

	private const string GuideDone = "Tutorial complete. You are on your own now. Your first mission will call soon.";

	private const string GuideSkipped = "Tutorial skipped. Your first mission will call in a moment.";

	private RectTransform _root;

	private RectTransform _strip;

	private RectTransform _marker;

	private CanvasGroup _stripGroup;

	private CanvasGroup _markerGroup;

	private Text _kicker;

	private Text _keys;

	private Text _skip;

	private Text _markerLabel;

	private Image _skipFill;

	private Image _flashImg;

	private float _flash;

	private float _stripShow;

	public static Tutorial Current { get; private set; }

	public static bool Running => Current != null;

	private static bool Pad
	{
		get
		{
			if (Keybinds.UsingGamepad)
			{
				return Keybinds.GamepadConnected;
			}
			return false;
		}
	}

	private static string ClickKey
	{
		get
		{
			if (!Pad)
			{
				return "CLICK";
			}
			return Keybinds.PadButtonName(PadButton.A);
		}
	}

	private static string DragKey
	{
		get
		{
			if (!Pad)
			{
				return "DRAG";
			}
			return "HOLD " + Keybinds.PadButtonName(PadButton.A);
		}
	}

	private static string SkipHint
	{
		get
		{
			if (!Pad)
			{
				return "HOLD BACKSPACE TO SKIP TUTORIAL";
			}
			return "HOLD " + Keybinds.PadButtonName(PadButton.View) + " TO SKIP TUTORIAL";
		}
	}

	private static PlayerInventory Inv => PlayerInventory.Local;

	private static Transform PlayerT
	{
		get
		{
			if (!(CityPlayerSpawner.Player != null))
			{
				return null;
			}
			return CityPlayerSpawner.Player.transform;
		}
	}

	private static ItemContainer Chest => DistrictState.Storage("apartment-chest", "Storage Chest", 40);

	private static ItemContainer Locker => DistrictState.Storage("apartment-locker", "Gun Locker", 30);

	private static int WeaponsCarried => CountCarried((ItemDefinition d) => d is WeaponDefinition);

	private static int AmmoCarried => CountCarried((ItemDefinition d) => d.Category == ItemCategory.Ammo);

	private static int WeaponsInLocker
	{
		get
		{
			ItemContainer locker = Locker;
			int num = 0;
			for (int i = 0; i < locker.Size; i++)
			{
				if (locker[i] != null && locker[i].Item is WeaponDefinition)
				{
					num++;
				}
			}
			return num;
		}
	}

	private static bool StorageOpen => OverlayWindow.Current is StorageWindow;

	private static LaptopTerminal HomeLaptop
	{
		get
		{
			RestBed apartment = RestBed.Apartment;
			LaptopTerminal result = null;
			float num = float.MaxValue;
			foreach (LaptopTerminal item in LaptopTerminal.All)
			{
				if (!(item == null))
				{
					float num2 = ((apartment != null) ? (item.transform.position - apartment.transform.position).sqrMagnitude : 0f);
					if (num2 < num)
					{
						num = num2;
						result = item;
					}
				}
			}
			return result;
		}
	}

	private static bool GuideOn
	{
		get
		{
			try
			{
				return GameSettings.Current.tutorialVoice;
			}
			catch
			{
				return true;
			}
		}
	}

	private bool NarrationDone
	{
		get
		{
			if (_narration != null)
			{
				return _narration.Done;
			}
			return true;
		}
	}

	public int StepIndex
	{
		get
		{
			if (!_finished)
			{
				return _index;
			}
			return -1;
		}
	}

	public int StepCount
	{
		get
		{
			if (_steps == null)
			{
				return 0;
			}
			return _steps.Length;
		}
	}

	private bool _gearStepsDone
	{
		get
		{
			if (_steps != null)
			{
				return _index > 4;
			}
			return false;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Current = null;
	}

	public static void Begin()
	{
		if (!(Current != null) && !StoryState.TutorialDone)
		{
			Current = new GameObject("Tutorial").AddComponent<Tutorial>();
		}
	}

	private static string K(GameAction a)
	{
		return "<color=#" + HUDTheme.Hex(Accent) + "><b>[" + Keybinds.Name(a) + "]</b></color>";
	}

	private static string K(string key)
	{
		return "<color=#" + HUDTheme.Hex(Accent) + "><b>[" + key + "]</b></color>";
	}

	private static int Total(ItemContainer c)
	{
		if (c == null)
		{
			return 0;
		}
		int num = 0;
		for (int i = 0; i < c.Size; i++)
		{
			if (c[i] != null)
			{
				num += Mathf.Max(1, c[i].Count);
			}
		}
		return num;
	}

	private static int CountCarried(Func<ItemDefinition, bool> what)
	{
		PlayerInventory inv = Inv;
		if (inv == null)
		{
			return 0;
		}
		int num = 0;
		foreach (ItemContainer item in inv.Storage())
		{
			for (int i = 0; i < item.Size; i++)
			{
				if (item[i] != null && item[i].Item != null && what(item[i].Item))
				{
					num += Mathf.Max(1, item[i].Count);
				}
			}
		}
		return num;
	}

	private static Vector3? At(Component c, float up = 0f)
	{
		if (!(c != null))
		{
			return null;
		}
		return c.transform.position + Vector3.up * up;
	}

	private static Vector3? BoxAt(string id)
	{
		StorageBox storageBox = StorageBox.Find(id);
		if (!(storageBox != null))
		{
			return null;
		}
		return storageBox.transform.position + Vector3.up * 0.4f;
	}

	private void BuildSteps()
	{
		ItemDefinition teddy = StoryDirector.Teddy;
		_steps = new Step[11]
		{
			new Step
			{
				title = "Find your feet",
				voice = Guide[0],
				objective = () => "Look around with " + (Pad ? "the right stick" : "the mouse") + " and walk around the apartment.",
				keys = () => (Pad ? K(Keybinds.MovePrompt()) : (K(GameAction.MoveForward) + K(GameAction.MoveLeft) + K(GameAction.MoveBack) + K(GameAction.MoveRight))) + " Move     " + K(Keybinds.LookPrompt()) + " Look     " + K(GameAction.Sprint) + " Sprint     " + K(GameAction.Jump) + " Jump     " + K(GameAction.Flashlight) + " Flashlight",
				enter = delegate
				{
					_moveStart = ((PlayerT != null) ? PlayerT.position : Vector3.zero);
				},
				done = delegate
				{
					if (PlayerT == null)
					{
						return false;
					}
					Vector3 vector = PlayerT.position - _moveStart;
					vector.y = 0f;
					return vector.magnitude > 2.2f && _stepTime > 2f;
				}
			},
			new Step
			{
				title = "The teddy bear",
				voice = Guide[1],
				objective = () => "Pick up the teddy bear on the bed: look at it and press " + K(GameAction.Interact) + ".",
				keys = () => K(GameAction.Interact) + " Pick up / use     Look at something to see what you can do with it",
				target = delegate
				{
					ItemPickup itemPickup = StoryDirector.EnsureTeddy();
					return (!(itemPickup != null)) ? ((Vector3?)null) : new Vector3?(itemPickup.transform.position);
				},
				targetLabel = "TEDDY BEAR",
				enter = delegate
				{
					StoryDirector.EnsureTeddy();
				},
				done = StoryDirector.HasTeddy,
				after = "It feels oddly familiar. Holding it calms you."
			},
			new Step
			{
				title = "Trinkets",
				voice = Guide[2],
				objective = () => (!(teddy != null) || !(Inv != null) || Inv.Trinkets.CountOf(teddy) <= 0) ? ("Open your inventory with " + K(GameAction.Inventory) + " and drag the Teddy Bear into a TRINKET slot.") : ("The bear went straight into a TRINKET slot. Open your inventory with " + K(GameAction.Inventory) + " to see it."),
				keys = () => K(GameAction.Inventory) + " Inventory     " + K(DragKey) + " Move an item" + (Pad ? ("     " + K("L STICK") + " Pointer") : ("     " + K("SHIFT + CLICK") + " Quick move")),
				done = () => teddy == null || Inv == null || !StoryDirector.HasTeddy() || (Inv.Trinkets.CountOf(teddy) > 0 && (PlayerHUD.Active == null || PlayerHUD.Active.InventoryOpen) && _stepTime > 0.6f),
				after = "Trinkets only work in a trinket slot. The bear: +10 max health, +1 health every second."
			},
			new Step
			{
				title = "Gear up",
				voice = Guide[3],
				objective = () => "You woke up with nothing on you. Your guns are in the Gun Locker: open it with " + K(GameAction.Interact) + (Pad ? (" and press " + K(ClickKey) + " on each weapon to take it") : " and click each weapon to take it") + ((WeaponsCarried > 0) ? (" (" + WeaponsCarried + " / " + Mathf.Min(3, WeaponsCarried + WeaponsInLocker) + ").") : "."),
				keys = () => K(GameAction.Interact) + " Open     " + K(ClickKey) + " Take / store     " + K(DragKey) + " Place / split     " + K(Keybinds.BackPrompt()) + " Close",
				target = () => BoxAt("apartment-locker"),
				targetLabel = "GUN LOCKER",
				done = () => WeaponsCarried >= Mathf.Min(3, Mathf.Max(1, WeaponsCarried + WeaponsInLocker)) && !StorageOpen,
				after = "Weapons go to your hotbar: keys 1-9 (or LB / RB on a controller) pick them."
			},
			new Step
			{
				title = "Ammo and supplies",
				voice = Guide[4],
				objective = () => (AmmoCarried != 0) ? "Take the meds and a backpack too (a backpack goes straight into a backpack slot and adds room). Close the chest when you're done." : ("Your ammo, meds and backpacks are in the Storage Chest at the foot of the bed. Open it (" + K(GameAction.Interact) + ") and take them."),
				keys = () => K(GameAction.Interact) + " Open     " + K(ClickKey) + " Take / store     " + (Pad ? "" : (K("SHIFT + CLICK") + " Quick move     ")) + K(Keybinds.BackPrompt()) + " Close",
				target = () => BoxAt("apartment-chest"),
				targetLabel = "STORAGE CHEST",
				done = () => AmmoCarried > 0 && !StorageOpen && _stepTime > 1f,
				after = "Anything you leave in the chest or the locker is kept safe and saved with the game."
			},
			new Step
			{
				title = "Weapons",
				voice = Guide[5],
				objective = () => "Pick a weapon with " + K(Keybinds.HotbarPrompt()) + (Pad ? "" : " or the mouse wheel") + ", load it with " + K(GameAction.Reload) + ", then aim with " + K(GameAction.Aim) + ".",
				keys = () => K(Keybinds.HotbarPrompt()) + " Hotbar     " + K(GameAction.Aim) + " Aim     " + K(GameAction.Fire) + " Fire     " + K(GameAction.Reload) + " Reload     " + K(GameAction.Ability) + " Ability     " + K(GameAction.SwitchAbility) + " Switch ability",
				done = delegate
				{
					ItemStack itemStack = ((Inv != null) ? Inv.SelectedStack : null);
					return itemStack != null && itemStack.Item is WeaponDefinition && (Keybinds.Held(GameAction.Aim) || Keybinds.Down(GameAction.Fire));
				}
			},
			new Step
			{
				title = "Rest",
				voice = Guide[6],
				objective = () => "Your bed heals you and saves the game. Sleep in it with " + K(GameAction.Interact) + ".",
				keys = () => K(GameAction.Interact) + " Sleep (heal + save)     " + K(Keybinds.PausePrompt()) + " Pause menu (save, options, controls)",
				target = () => At(RestBed.Apartment, 0.3f),
				targetLabel = "BED",
				enter = delegate
				{
					_slept = false;
				},
				done = delegate
				{
					if (ScreenFade.Busy)
					{
						_slept = true;
					}
					return _slept && !ScreenFade.Busy;
				}
			},
			new Step
			{
				title = "Incoming call",
				voice = Guide[7],
				objective = () => (PhoneCall.State != CallState.Ringing) ? ((!PhoneCall.Busy) ? "Wait for the call..." : "Listen to the Collector.") : ("Your armband is ringing. Answer it with " + K(GameAction.Armband) + "."),
				keys = () => K(GameAction.Armband) + " Armband (answer calls, apps, contacts, messages)",
				enter = delegate
				{
					_callStarted = false;
					_callOver = false;
				},
				done = delegate
				{
					if (!_callStarted && _stepTime > 1.2f && !PhoneCall.Busy && NarrationDone)
					{
						StartCollectorCall();
					}
					return _callOver;
				}
			},
			new Step
			{
				title = "Your first bounty",
				voice = Guide[8],
				objective = () => "On the HSC terminal (the laptop on the kitchen counter: " + K(GameAction.Interact) + ") or the HSC app on your armband (" + K(GameAction.Armband) + "), accept a contract you have the level for. You're signed in with your Steam ID: no account to make.",
				keys = () => K(GameAction.Interact) + " Use the HSC terminal     " + K(GameAction.Armband) + " Armband apps     " + K(Keybinds.BackPrompt()) + " Close",
				target = () => At(HomeLaptop, 0.2f),
				targetLabel = "HSC TERMINAL",
				done = () => BountyManager.ActiveContractCount > 0,
				after = "Contract accepted. Your target is marked with a waypoint."
			},
			new Step
			{
				title = "The map",
				voice = Guide[9],
				objective = () => "Open the city map with " + K(GameAction.WorldMap) + ". Your target, the HSC tower and the shops are on it.",
				keys = () => K(GameAction.WorldMap) + " City map     " + K(GameAction.MapZoomIn) + K(GameAction.MapZoomOut) + " Minimap zoom     " + K(GameAction.SkillsMenu) + " Skills & level",
				done = () => OverlayWindow.Current is WorldMapScreen
			},
			new Step
			{
				title = "Head out",
				voice = Guide[10],
				objective = () => "Take the elevator down to the lobby. The kiosk by the entrance sells ammo and meds.",
				keys = () => K(GameAction.Interact) + " Elevator buttons / doors     " + K(GameAction.Interact) + " Steal or enter cars     " + K(GameAction.ExitVehicle) + " Get out",
				target = delegate
				{
					RestBed apartment = RestBed.Apartment;
					return (!(apartment != null)) ? ((Vector3?)null) : new Vector3?(apartment.transform.position + new Vector3(-5.25f, 0.6f, 5.25f));
				},
				targetLabel = "DOOR",
				done = delegate
				{
					Transform playerT = PlayerT;
					RestBed apartment = RestBed.Apartment;
					if (playerT == null || apartment == null)
					{
						return true;
					}
					if (playerT.position.y < StoryDirector.ApartmentFloor - 3f)
					{
						return true;
					}
					Vector3 vector = playerT.position - apartment.transform.position;
					vector.y = 0f;
					return vector.magnitude > 40f;
				}
			}
		};
	}

	private void StartCollectorCall()
	{
		_callStarted = true;
		List<CallLine> lines = new List<CallLine>
		{
			CallLine.Them("Morning, hunter. Memory partition restored? Good. You won't miss what you lost."),
			CallLine.Me("Who is this?"),
			CallLine.Them("The Collector. You owe HSC one hundred million dollars, and I'm the one who collects it.", "The Collector. You owe H.S.C. one hundred million dollars, and I'm the one who collects it."),
			CallLine.Them("Your first contract is waiting in the HSC app. Use the laptop in your kitchen, or the app on your armband. Don't keep me waiting.", "Your first contract is waiting in the H.S.C. app. Use the laptop in your kitchen, or the app on your armband. Don't keep me waiting.")
		};
		if (!ContactsBook.Call("collector", lines, delegate(CallResult result)
		{
			_callOver = true;
			ContactsBook.SetFlag("collector-first-call");
			if (result != CallResult.Finished)
			{
				HUDMessages.Show("Missed call: the Collector. Your first contract is in the HSC app.", HUDTheme.Warn);
			}
		}, 30f))
		{
			_callStarted = false;
		}
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> Script()
	{
		VoiceProfile col = VoiceCast.OverArmband(VoiceCast.Collector);
		yield return new ScriptedLine(col, "Morning, hunter. Memory partition restored? Good. You won't miss what you lost.", null, "Tutorial: the Collector's first call");
		yield return new ScriptedLine(VoiceCast.Player, "Who is this?", null, "Tutorial: the Collector's first call");
		yield return new ScriptedLine(col, "The Collector. You owe HSC one hundred million dollars, and I'm the one who collects it.", "The Collector. You owe H.S.C. one hundred million dollars, and I'm the one who collects it.", "Tutorial: the Collector's first call");
		yield return new ScriptedLine(col, "Your first contract is waiting in the HSC app. Use the laptop in your kitchen, or the app on your armband. Don't keep me waiting.", "Your first contract is waiting in the H.S.C. app. Use the laptop in your kitchen, or the app on your armband. Don't keep me waiting.", "Tutorial: the Collector's first call");
		string[] guide = Guide;
		foreach (string text in guide)
		{
			yield return new ScriptedLine(VoiceCast.System, text, null, "Tutorial: the Neural OS talks you through it");
		}
		yield return new ScriptedLine(VoiceCast.System, "Tutorial complete. You are on your own now. Your first mission will call soon.", null, "Tutorial: the Neural OS talks you through it");
		yield return new ScriptedLine(VoiceCast.System, "Tutorial skipped. Your first mission will call in a moment.", null, "Tutorial: the Neural OS talks you through it");
	}

	private void Narrate(string line)
	{
		if (_narration != null && !_narration.Done)
		{
			_narration.Stop();
		}
		_narration = null;
		if (string.IsNullOrEmpty(line) || !GuideOn)
		{
			return;
		}
		try
		{
			_narration = Voice.Say(VoiceCast.System, line);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	internal static void SayGuide(string line)
	{
		if (!GuideOn || string.IsNullOrEmpty(line))
		{
			return;
		}
		try
		{
			Voice.Say(VoiceCast.System, line);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	private void Start()
	{
		BuildSteps();
		BuildUI();
		_quest = new TutorialQuest
		{
			owner = this
		};
		SideQuests.Register(_quest);
		StoryDirector.PrepareApartment();
		Go(Mathf.Clamp(StoryState.TutorialStep, 0, _steps.Length - 1));
	}

	private void OnDestroy()
	{
		if (_quest != null)
		{
			SideQuests.Unregister(_quest);
		}
		if (Current == this)
		{
			Current = null;
		}
	}

	private void Go(int index)
	{
		_index = index;
		_stepTime = 0f;
		StoryState.TutorialStep = index;
		if (index >= _steps.Length)
		{
			Complete(skipped: false);
			return;
		}
		try
		{
			_steps[index].enter?.Invoke();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		_reminded = false;
		Narrate(_steps[index].voice);
		SideQuests.Notify(_quest, "step");
	}

	private void Update()
	{
		if (_finished)
		{
			return;
		}
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		bool flag = IntroCinematic.Playing || PauseMenu.IsPaused || GameFlow.IsLoading || CityPlayerSpawner.Player == null;
		UpdateUI(flag);
		if (flag)
		{
			return;
		}
		Keyboard current = Keyboard.current;
		bool flag2 = !CityPlayerController.UIWantsKeyboard && ((current != null && current.backspaceKey.isPressed) || (Keybinds.PadHeld(PadButton.View) && !Keybinds.PadHeld(PadButton.DUp) && !Keybinds.PadHeld(PadButton.DDown) && !Keybinds.PadHeld(PadButton.DLeft) && !Keybinds.PadHeld(PadButton.DRight)));
		_skipHeld = (flag2 ? (_skipHeld + unscaledDeltaTime) : 0f);
		if (_skipHeld > 1.3f)
		{
			Complete(skipped: true);
		}
		else if (_between > 0f)
		{
			_between -= unscaledDeltaTime;
			if (_between <= 0f)
			{
				Go(_index + 1);
			}
		}
		else
		{
			if (_index < 0 || _index >= _steps.Length)
			{
				return;
			}
			_stepTime += unscaledDeltaTime;
			Step step = _steps[_index];
			if (!_reminded && _stepTime > 45f && NarrationDone && !PhoneCall.Busy && !OverlayWindow.IsOpen && !DeviceScreen.IsOpen)
			{
				_reminded = true;
				Narrate(step.voice);
			}
			bool flag3;
			try
			{
				flag3 = step.done == null || step.done();
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
				flag3 = true;
			}
			if (flag3)
			{
				HUDAudio.Play(HUDAudio.Pickup, 0.55f, 1.1f);
				if (!string.IsNullOrEmpty(step.after))
				{
					HUDMessages.Show(step.after, Accent);
				}
				_flash = 1f;
				_between = 1.1f;
			}
		}
	}

	public static void SkipAll()
	{
		if (StoryState.TutorialDone)
		{
			return;
		}
		if (Current != null)
		{
			Current.Complete(skipped: true);
			return;
		}
		try
		{
			StoryDirector.PrepareApartment();
			ItemDefinition teddy = StoryDirector.Teddy;
			if (teddy != null && !StoryDirector.HasTeddy() && Inv != null)
			{
				ItemPickup itemPickup = StoryDirector.EnsureTeddy();
				if (Inv.TryAdd(teddy) && itemPickup != null)
				{
					UnityEngine.Object.Destroy(itemPickup.gameObject);
				}
			}
			ContactsBook.SetFlag("collector-first-call");
			StoryDirector.ReturnStowedGear(Inv);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		StoryState.TutorialDone = true;
		StoryState.TutorialStep = Guide.Length;
		HUDMessages.Show("Tutorial skipped. Your first mission will call in a moment.", Accent);
		SayGuide("Tutorial skipped. Your first mission will call in a moment.");
		StoryMissions.CallSoon(5f);
		if (GameFlow.InGame)
		{
			GameFlow.Save(manual: false);
		}
	}

	public void CompleteStep()
	{
		if (!_finished && !(_between > 0f) && _index >= 0 && _steps != null && _index < _steps.Length)
		{
			_flash = 1f;
			_between = 0.3f;
		}
	}

	private void Complete(bool skipped)
	{
		if (_finished)
		{
			return;
		}
		_finished = true;
		if (_narration != null && !_narration.Done)
		{
			_narration.Stop();
		}
		StoryState.TutorialDone = true;
		StoryState.TutorialStep = ((_steps != null) ? _steps.Length : 0);
		if (skipped)
		{
			ItemDefinition teddy = StoryDirector.Teddy;
			if (teddy != null && !StoryDirector.HasTeddy() && Inv != null && Inv.TryAdd(teddy))
			{
				ItemPickup itemPickup = StoryDirector.EnsureTeddy();
				if (itemPickup != null)
				{
					UnityEngine.Object.Destroy(itemPickup.gameObject);
				}
			}
			ContactsBook.SetFlag("collector-first-call");
			if (!_gearStepsDone)
			{
				StoryDirector.ReturnStowedGear(Inv);
			}
			HUDMessages.Show("Tutorial skipped. Your first mission will call in a moment.", HUDTheme.TextDim);
			SayGuide("Tutorial skipped. Your first mission will call in a moment.");
			StoryMissions.CallSoon(5f);
		}
		else
		{
			HUDMessages.Show("Tutorial complete. Good hunting.", Accent);
			SayGuide("Tutorial complete. You are on your own now. Your first mission will call soon.");
		}
		SideQuests.Notify(_quest, "done");
		if (GameFlow.InGame)
		{
			GameFlow.Save(manual: false);
		}
		if (_root != null)
		{
			_root.gameObject.SetActive(value: false);
		}
		UnityEngine.Object.Destroy(base.gameObject, 4.5f);
	}

	private void BuildUI()
	{
		Canvas canvas = base.gameObject.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 63;
		CanvasScaler canvasScaler = base.gameObject.AddComponent<CanvasScaler>();
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
		canvasScaler.matchWidthOrHeight = 0.5f;
		UIAccess.MarkHud(canvasScaler);
		_root = (RectTransform)base.transform;
		_strip = HUDTheme.Rect("Key Strip", _root);
		RectTransform strip = _strip;
		RectTransform strip2 = _strip;
		Vector2 vector = (_strip.pivot = new Vector2(0.5f, 1f));
		Vector2 anchorMin = (strip2.anchorMax = vector);
		strip.anchorMin = anchorMin;
		_strip.sizeDelta = new Vector2(1240f, 88f);
		_strip.anchoredPosition = new Vector2(0f, -112f);
		_stripGroup = _strip.gameObject.AddComponent<CanvasGroup>();
		_stripGroup.alpha = 0f;
		_stripGroup.blocksRaycasts = false;
		HUDTheme.Img("Bg", _strip, HUDTheme.Panel, HUDTheme.PanelBg.WithAlpha(0.9f)).rectTransform.Fill();
		_flashImg = HUDTheme.Img("Flash", _strip, HUDTheme.Panel, Color.clear);
		_flashImg.rectTransform.Fill();
		Image image = HUDTheme.Img("Bar", _strip, null, Accent);
		image.rectTransform.anchorMin = new Vector2(0f, 1f);
		image.rectTransform.anchorMax = new Vector2(1f, 1f);
		image.rectTransform.pivot = new Vector2(0.5f, 1f);
		image.rectTransform.sizeDelta = new Vector2(0f, 2f);
		_kicker = DeviceUI.Text(_strip, "", DeviceFonts.Display, 13, Accent, TextAnchor.UpperLeft, wrap: false, "Kicker");
		_kicker.rectTransform.FillParent(18f, 9f, 18f);
		_skip = DeviceUI.Text(_strip, DeviceUI.Track("HOLD BACKSPACE TO SKIP TUTORIAL"), DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperRight, wrap: false, "Skip");
		_skip.rectTransform.FillParent(18f, 10f, 18f);
		_skipFill = HUDTheme.Img("Skip Fill", _strip, null, HUDTheme.Warn);
		RectTransform rectTransform = _skipFill.rectTransform;
		RectTransform rectTransform2 = _skipFill.rectTransform;
		vector = (_skipFill.rectTransform.pivot = new Vector2(1f, 1f));
		anchorMin = (rectTransform2.anchorMax = vector);
		rectTransform.anchorMin = anchorMin;
		_skipFill.rectTransform.anchoredPosition = new Vector2(-18f, -28f);
		_skipFill.rectTransform.sizeDelta = new Vector2(0f, 2f);
		_keys = DeviceUI.Text(_strip, "", DeviceFonts.BodyBold, 23, HUDTheme.TextMain, TextAnchor.MiddleCenter, wrap: false, "Keys");
		_keys.rectTransform.FillParent(18f, 32f, 18f, 8f);
		DeviceUI.Shadow(_keys, 1.5f);
		_marker = HUDTheme.Rect("Marker", _root);
		RectTransform marker = _marker;
		anchorMin = (_marker.anchorMax = Vector2.zero);
		marker.anchorMin = anchorMin;
		_marker.sizeDelta = new Vector2(200f, 60f);
		_markerGroup = _marker.gameObject.AddComponent<CanvasGroup>();
		_markerGroup.alpha = 0f;
		_markerGroup.blocksRaycasts = false;
		Image image2 = HUDTheme.Img("Diamond", _marker, null, Accent);
		RectTransform rectTransform3 = image2.rectTransform;
		anchorMin = (image2.rectTransform.anchorMax = new Vector2(0.5f, 0.5f));
		rectTransform3.anchorMin = anchorMin;
		image2.rectTransform.sizeDelta = new Vector2(22f, 22f);
		image2.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
		Image image3 = HUDTheme.Img("Inner", image2.rectTransform, null, HUDTheme.PanelBg);
		RectTransform rectTransform4 = image3.rectTransform;
		anchorMin = (image3.rectTransform.anchorMax = new Vector2(0.5f, 0.5f));
		rectTransform4.anchorMin = anchorMin;
		image3.rectTransform.sizeDelta = new Vector2(11f, 11f);
		_markerLabel = DeviceUI.Text(_marker, "", DeviceFonts.Display, 14, Color.white, TextAnchor.UpperCenter, wrap: false, "Label");
		_markerLabel.rectTransform.FillParent(0f, 40f, 0f, -20f);
		DeviceUI.Shadow(_markerLabel, 1.5f);
	}

	private void UpdateUI(bool busy)
	{
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		Step step = ((_index >= 0 && _steps != null && _index < _steps.Length) ? _steps[_index] : null);
		bool flag = !busy && !_finished && step != null;
		_stripShow = Mathf.MoveTowards(_stripShow, flag ? 1f : 0f, unscaledDeltaTime * 4f);
		_stripGroup.alpha = _stripShow;
		if (step != null)
		{
			_kicker.text = DeviceUI.Track("TUTORIAL  " + (_index + 1) + " / " + _steps.Length + "   //   " + step.title.ToUpperInvariant());
			try
			{
				_keys.text = ((step.keys != null) ? step.keys() : "");
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
				_keys.text = "";
			}
		}
		bool flag2 = OverlayWindow.IsOpen || (PlayerHUD.Active != null && PlayerHUD.Active.InventoryOpen) || DeviceScreen.IsOpen;
		_strip.anchoredPosition = new Vector2(0f, Mathf.Lerp(_strip.anchoredPosition.y, flag2 ? (-16f) : (-112f), unscaledDeltaTime * 10f));
		if (_skipShown != SkipHint)
		{
			_skipShown = SkipHint;
			_skip.text = DeviceUI.Track(SkipHint);
		}
		_skipFill.rectTransform.sizeDelta = new Vector2(220f * Mathf.Clamp01(_skipHeld / 1.3f), 2f);
		_flash = Mathf.MoveTowards(_flash, 0f, unscaledDeltaTime * 1.5f);
		_flashImg.color = Accent.WithAlpha(0.3f * _flash * _flash);
		Vector3? vector = null;
		if (flag && _between <= 0f && !flag2 && step.target != null)
		{
			try
			{
				vector = step.target();
			}
			catch (Exception exception2)
			{
				Debug.LogException(exception2);
			}
		}
		Camera main = Camera.main;
		bool flag3 = vector.HasValue && main != null;
		if (flag3)
		{
			Vector3 vector2 = main.WorldToScreenPoint(vector.Value);
			flag3 = vector2.z > 0.2f;
			if (flag3)
			{
				float num = ((_root.lossyScale.x > 0f) ? (1f / _root.lossyScale.x) : 1f);
				Vector2 anchoredPosition = new Vector2(vector2.x, vector2.y) * num;
				Vector2 size = _root.rect.size;
				anchoredPosition.x = Mathf.Clamp(anchoredPosition.x, 60f, size.x - 60f);
				anchoredPosition.y = Mathf.Clamp(anchoredPosition.y, 60f, size.y - 60f);
				_marker.anchoredPosition = anchoredPosition;
				float f = Vector3.Distance(main.transform.position, vector.Value);
				_markerLabel.text = DeviceUI.Track(step.targetLabel ?? "") + "\n<size=13>" + Mathf.RoundToInt(f) + " M</size>";
			}
		}
		_markerGroup.alpha = Mathf.MoveTowards(_markerGroup.alpha, flag3 ? 1f : 0f, unscaledDeltaTime * 5f);
	}
}
