using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using Districts;
using GameHUD;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Story
{
    /// <summary>
    /// The first-morning tutorial in the apartment: moving, the teddy bear and trinkets, gearing up (you wake with
    /// nothing on you: guns in the gun locker, ammo, meds and backpacks in the chest), weapons, the bed, the
    /// Collector's call on the armband, taking the first bounty on the HSC terminal, the map, and heading out. Each step waits for you to actually do it. The tracker on the left shows the step and a
    /// marker points at what to use; the strip at the top shows the keys (as currently bound). The HSC Neural OS talks
    /// you through each step out loud (Options ▸ Audio ▸ Tutorial Voice Guide). Progress is saved
    /// (<see cref="StoryState.TutorialStep"/>); hold Backspace to skip it, or skip it all when it's offered after the intro.
    /// </summary>
    public class Tutorial : MonoBehaviour
    {
        public static Tutorial Current { get; private set; }
        public static bool Running => Current != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Current = null;

        public static void Begin()
        {
            if (Current != null || StoryState.TutorialDone) return;
            var go = new GameObject("Tutorial");   // in the game scene: leaving the game ends it
            Current = go.AddComponent<Tutorial>();
        }

        sealed class Step
        {
            public string title;
            public Func<string> objective;
            public Func<string> keys;
            public Func<Vector3?> target;
            public string targetLabel;
            public Action enter;
            public Func<bool> done;
            public string after;
            /// <summary>What the Neural OS says when the step starts (fixed text, so it has a baked voice file).</summary>
            public string voice;
        }

        static readonly Color Accent = new Color(0.3f, 0.88f, 1f);

        Step[] _steps;
        int _index = -1;
        float _stepTime, _between, _skipHeld;
        bool _finished;
        TutorialQuest _quest;
        Vector3 _moveStart;
        int _snapshot;
        bool _slept, _callStarted, _callOver;
        Voices.VoiceLine _narration;
        bool _reminded;

        // ================================================================== steps

        static string K(GameAction a) => "<color=#" + HUDTheme.Hex(Accent) + "><b>[" + Keybinds.Name(a) + "]</b></color>";
        static string K(string key) => "<color=#" + HUDTheme.Hex(Accent) + "><b>[" + key + "]</b></color>";

        /// <summary>A controller is in use: prompts show its buttons (Keybinds.Name already does for actions).</summary>
        static bool Pad => Keybinds.UsingGamepad && Keybinds.GamepadConnected;
        static string ClickKey => Pad ? Keybinds.PadButtonName(PadButton.A) : "CLICK";
        static string DragKey => Pad ? "HOLD " + Keybinds.PadButtonName(PadButton.A) : "DRAG";
        static string SkipHint => Pad ? "HOLD " + Keybinds.PadButtonName(PadButton.View) + " TO SKIP TUTORIAL" : "HOLD BACKSPACE TO SKIP TUTORIAL";
        string _skipShown;

        static PlayerInventory Inv => PlayerInventory.Local;
        static Transform PlayerT => CityPlayerSpawner.Player != null ? CityPlayerSpawner.Player.transform : null;
        static ItemContainer Chest => DistrictState.Storage(StoryDirector.ChestId, "Storage Chest", 40);
        static ItemContainer Locker => DistrictState.Storage(StoryDirector.LockerId, "Gun Locker", 30);

        static int Total(ItemContainer c)
        {
            if (c == null) return 0;
            int n = 0;
            for (int i = 0; i < c.Size; i++) if (c[i] != null) n += Mathf.Max(1, c[i].Count);
            return n;
        }

        const int WeaponGoal = 3;

        static int CountCarried(Func<ItemDefinition, bool> what)
        {
            var inv = Inv;
            if (inv == null) return 0;
            int n = 0;
            foreach (var c in inv.Storage())
                for (int i = 0; i < c.Size; i++)
                    if (c[i] != null && c[i].Item != null && what(c[i].Item)) n += Mathf.Max(1, c[i].Count);
            return n;
        }

        static int WeaponsCarried => CountCarried(d => d is WeaponDefinition);
        static int AmmoCarried => CountCarried(d => d.Category == ItemCategory.Ammo);
        static int WeaponsInLocker
        {
            get
            {
                var l = Locker;
                int n = 0;
                for (int i = 0; i < l.Size; i++) if (l[i] != null && l[i].Item is WeaponDefinition) n++;
                return n;
            }
        }
        static bool StorageOpen => OverlayWindow.Current is StorageWindow;

        static Vector3? At(Component c, float up = 0f) => c != null ? c.transform.position + Vector3.up * up : (Vector3?)null;
        static Vector3? BoxAt(string id) { var b = StorageBox.Find(id); return b != null ? b.transform.position + Vector3.up * 0.4f : (Vector3?)null; }

        static LaptopTerminal HomeLaptop
        {
            get
            {
                var bed = RestBed.Apartment;
                LaptopTerminal best = null;
                float bestD = float.MaxValue;
                foreach (var l in LaptopTerminal.All)
                {
                    if (l == null) continue;
                    float d = bed != null ? (l.transform.position - bed.transform.position).sqrMagnitude : 0f;
                    if (d < bestD) { bestD = d; best = l; }
                }
                return best;
            }
        }

        /// <summary>What the HSC Neural OS says at the start of each step (in step order; baked as voice files).</summary>
        static readonly string[] Guide =
        {
            "Welcome back, hunter. This is your H.S.C. Neural OS, and I will walk you through the basics. First, look around and walk across the apartment.",
            "There is a teddy bear on the bed. Look at it, and press the interact button to pick it up.",
            "The bear went straight into a trinket slot. Open your inventory to see it. Trinkets only work while they sit in a trinket slot.",
            "You woke up with nothing on you. Your guns are in the gun locker. Open it, and take each weapon.",
            "Now the storage chest at the foot of the bed. Take your ammo, your meds and a backpack, then close the chest.",
            "Pick a weapon from your hotbar, reload it, then aim down the sights.",
            "Your bed heals you and saves your game. Lie down and get some rest.",
            "Incoming call. Open your armband to answer it.",
            "Time to work. Use the H.S.C. terminal on the kitchen counter, or the H.S.C. app on your armband, and accept a contract. Check its recommended level first.",
            "Open the city map. Your target, the H.S.C. tower and the shops are all marked on it.",
            "That is everything. Take the elevator down to the lobby. The concierge at the front desk can remind you of your apartment number. Good hunting.",
        };

        const string GuideDone = "Tutorial complete. You are on your own now. Your first mission will call soon.";
        const string GuideSkipped = "Tutorial skipped. Your first mission will call in a moment.";

        void BuildSteps()
        {
            var teddy = StoryDirector.Teddy;
            _steps = new[]
            {
                new Step
                {
                    title = "Find your feet",
                    voice = Guide[0],
                    objective = () => "Look around with " + (Pad ? "the right stick" : "the mouse") + " and walk around the apartment.",
                    keys = () => (Pad ? K(Keybinds.MovePrompt()) : K(GameAction.MoveForward) + K(GameAction.MoveLeft) + K(GameAction.MoveBack) + K(GameAction.MoveRight)) + " Move     " +
                                 K(Keybinds.LookPrompt()) + " Look     " + K(GameAction.Sprint) + " Sprint     " + K(GameAction.Jump) + " Jump     " + K(GameAction.Flashlight) + " Flashlight",
                    enter = () => _moveStart = PlayerT != null ? PlayerT.position : Vector3.zero,
                    done = () =>
                    {
                        if (PlayerT == null) return false;
                        var d = PlayerT.position - _moveStart;
                        d.y = 0f;
                        return d.magnitude > 2.2f && _stepTime > 2f;
                    },
                },
                new Step
                {
                    title = "The teddy bear",
                    voice = Guide[1],
                    objective = () => "Pick up the teddy bear on the bed: look at it and press " + K(GameAction.Interact) + ".",
                    keys = () => K(GameAction.Interact) + " Pick up / use     Look at something to see what you can do with it",
                    target = () => { var p = StoryDirector.EnsureTeddy(); return p != null ? p.transform.position : (Vector3?)null; },
                    targetLabel = "TEDDY BEAR",
                    enter = () => StoryDirector.EnsureTeddy(),
                    done = StoryDirector.HasTeddy,
                    after = "It feels oddly familiar. Holding it calms you.",
                },
                new Step
                {
                    title = "Trinkets",
                    voice = Guide[2],
                    // Picking a trinket up drops it straight into a free trinket slot, so this step is about seeing it there
                    // (or putting it back if it was moved out).
                    objective = () => teddy != null && Inv != null && Inv.Trinkets.CountOf(teddy) > 0
                        ? "The bear went straight into a TRINKET slot. Open your inventory with " + K(GameAction.Inventory) + " to see it."
                        : "Open your inventory with " + K(GameAction.Inventory) + " and drag the Teddy Bear into a TRINKET slot.",
                    keys = () => K(GameAction.Inventory) + " Inventory     " + K(DragKey) + " Move an item" + (Pad ? "     " + K("L STICK") + " Pointer" : "     " + K("SHIFT + CLICK") + " Quick move"),
                    done = () => teddy == null || Inv == null || !StoryDirector.HasTeddy() ||
                                 (Inv.Trinkets.CountOf(teddy) > 0 && (PlayerHUD.Active == null || PlayerHUD.Active.InventoryOpen) && _stepTime > 0.6f),
                    after = "Trinkets only work in a trinket slot. The bear: +10 max health, +1 health every second.",
                },
                new Step
                {
                    title = "Gear up",
                    voice = Guide[3],
                    objective = () => "You woke up with nothing on you. Your guns are in the Gun Locker: open it with " + K(GameAction.Interact) +
                                      (Pad ? " and press " + K(ClickKey) + " on each weapon to take it" : " and click each weapon to take it") + (WeaponsCarried > 0 ? " (" + WeaponsCarried + " / " + Mathf.Min(WeaponGoal, WeaponsCarried + WeaponsInLocker) + ")." : "."),
                    keys = () => K(GameAction.Interact) + " Open     " + K(ClickKey) + " Take / store     " + K(DragKey) + " Place / split     " + K(Keybinds.BackPrompt()) + " Close",
                    target = () => BoxAt(StoryDirector.LockerId),
                    targetLabel = "GUN LOCKER",
                    done = () => WeaponsCarried >= Mathf.Min(WeaponGoal, Mathf.Max(1, WeaponsCarried + WeaponsInLocker)) && !StorageOpen,
                    after = "Weapons go to your hotbar: keys 1-9 (or LB / RB on a controller) pick them.",
                },
                new Step
                {
                    title = "Ammo and supplies",
                    voice = Guide[4],
                    objective = () => AmmoCarried == 0
                        ? "Your ammo, meds and backpacks are in the Storage Chest at the foot of the bed. Open it (" + K(GameAction.Interact) + ") and take them."
                        : "Take the meds and a backpack too (a backpack goes straight into a backpack slot and adds room). Close the chest when you're done.",
                    keys = () => K(GameAction.Interact) + " Open     " + K(ClickKey) + " Take / store     " + (Pad ? "" : K("SHIFT + CLICK") + " Quick move     ") + K(Keybinds.BackPrompt()) + " Close",
                    target = () => BoxAt(StoryDirector.ChestId),
                    targetLabel = "STORAGE CHEST",
                    done = () => AmmoCarried > 0 && !StorageOpen && _stepTime > 1f,
                    after = "Anything you leave in the chest or the locker is kept safe and saved with the game.",
                },
                new Step
                {
                    title = "Weapons",
                    voice = Guide[5],
                    objective = () => "Pick a weapon with " + K(Keybinds.HotbarPrompt()) + (Pad ? "" : " or the mouse wheel") + ", load it with " + K(GameAction.Reload) + ", then aim with " + K(GameAction.Aim) + ".",
                    keys = () => K(Keybinds.HotbarPrompt()) + " Hotbar     " + K(GameAction.Aim) + " Aim     " + K(GameAction.Fire) + " Fire     " + K(GameAction.Reload) + " Reload     " +
                                 K(GameAction.Ability) + " Ability     " + K(GameAction.SwitchAbility) + " Switch ability",
                    done = () =>
                    {
                        var held = Inv != null ? Inv.SelectedStack : null;
                        return held != null && held.Item is WeaponDefinition && (Keybinds.Held(GameAction.Aim) || Keybinds.Down(GameAction.Fire));
                    },
                },
                new Step
                {
                    title = "Rest",
                    voice = Guide[6],
                    objective = () => "Your bed heals you and saves the game. Sleep in it with " + K(GameAction.Interact) + ".",
                    keys = () => K(GameAction.Interact) + " Sleep (heal + save)     " + K(Keybinds.PausePrompt()) + " Pause menu (save, options, controls)",
                    target = () => At(RestBed.Apartment, 0.3f),
                    targetLabel = "BED",
                    enter = () => _slept = false,
                    done = () =>
                    {
                        if (ScreenFade.Busy) _slept = true;
                        return _slept && !ScreenFade.Busy;
                    },
                },
                new Step
                {
                    title = "Incoming call",
                    voice = Guide[7],
                    objective = () => PhoneCall.State == CallState.Ringing
                        ? "Your armband is ringing. Answer it with " + K(GameAction.Armband) + "."
                        : PhoneCall.Busy ? "Listen to the Collector." : "Wait for the call...",
                    keys = () => K(GameAction.Armband) + " Armband (answer calls, apps, contacts, messages)",
                    enter = () => { _callStarted = false; _callOver = false; },
                    done = () =>
                    {
                        if (!_callStarted && _stepTime > 1.2f && !PhoneCall.Busy && NarrationDone) StartCollectorCall();
                        return _callOver;
                    },
                },
                new Step
                {
                    title = "Your first bounty",
                    voice = Guide[8],
                    objective = () => "On the HSC terminal (the laptop on the kitchen counter: " + K(GameAction.Interact) + ") or the HSC app on your armband (" + K(GameAction.Armband) +
                                      "), accept a contract you have the level for. You're signed in with your Steam ID: no account to make.",
                    keys = () => K(GameAction.Interact) + " Use the HSC terminal     " + K(GameAction.Armband) + " Armband apps     " + K(Keybinds.BackPrompt()) + " Close",
                    target = () => At(HomeLaptop, 0.2f),
                    targetLabel = "HSC TERMINAL",
                    done = () => Bounties.BountyManager.ActiveContractCount > 0,
                    after = "Contract accepted. Your target is marked with a waypoint.",
                },
                new Step
                {
                    title = "The map",
                    voice = Guide[9],
                    objective = () => "Open the city map with " + K(GameAction.WorldMap) + ". Your target, the HSC tower and the shops are on it.",
                    keys = () => K(GameAction.WorldMap) + " City map     " + K(GameAction.MapZoomIn) + K(GameAction.MapZoomOut) + " Minimap zoom     " + K(GameAction.SkillsMenu) + " Skills & level",
                    done = () => OverlayWindow.Current is WorldMapScreen,
                },
                new Step
                {
                    title = "Head out",
                    voice = Guide[10],
                    objective = () => "Take the elevator down to the lobby. The kiosk by the entrance sells ammo and meds.",
                    keys = () => K(GameAction.Interact) + " Elevator buttons / doors     " + K(GameAction.Interact) + " Steal or enter cars     " + K(GameAction.ExitVehicle) + " Get out",
                    target = () =>
                    {
                        var bed = RestBed.Apartment;
                        return bed != null ? bed.transform.position + new Vector3(-5.25f, 0.6f, 5.25f) : (Vector3?)null;   // the apartment door
                    },
                    targetLabel = "DOOR",
                    done = () =>
                    {
                        var p = PlayerT;
                        var bed = RestBed.Apartment;
                        if (p == null || bed == null) return true;
                        if (p.position.y < StoryDirector.ApartmentFloor - 3f) return true;
                        var d = p.position - bed.transform.position;
                        d.y = 0f;
                        return d.magnitude > 40f;
                    },
                },
            };
        }

        // ================================================================== the Collector's call

        void StartCollectorCall()
        {
            _callStarted = true;
            var lines = new List<CallLine>
            {
                CallLine.Them("Morning, hunter. Memory partition restored? Good. You won't miss what you lost."),
                CallLine.Me("Who is this?"),
                CallLine.Them("The Collector. You owe HSC one hundred million dollars, and I'm the one who collects it.",
                              "The Collector. You owe H.S.C. one hundred million dollars, and I'm the one who collects it."),
                CallLine.Them("Your first contract is waiting in the HSC app. Use the laptop in your kitchen, or the app on your armband. Don't keep me waiting.",
                              "Your first contract is waiting in the H.S.C. app. Use the laptop in your kitchen, or the app on your armband. Don't keep me waiting."),
            };
            bool ok = ContactsBook.Call(StoryContacts.Collector, lines, result =>
            {
                _callOver = true;
                ContactsBook.SetFlag("collector-first-call");
                if (result != CallResult.Finished)
                    HUDMessages.Show("Missed call: the Collector. Your first contract is in the HSC app.", HUDTheme.Warn);
            }, 30f, true);
            if (!ok) _callStarted = false;   // another call is on: try again in a moment
        }

        [Voices.VoiceScript]
        static IEnumerable<Voices.ScriptedLine> Script()
        {
            var col = Voices.VoiceCast.OverArmband(Voices.VoiceCast.Collector);
            const string w = "Tutorial: the Collector's first call";
            yield return new Voices.ScriptedLine(col, "Morning, hunter. Memory partition restored? Good. You won't miss what you lost.", null, w);
            yield return new Voices.ScriptedLine(Voices.VoiceCast.Player, "Who is this?", null, w);
            yield return new Voices.ScriptedLine(col, "The Collector. You owe HSC one hundred million dollars, and I'm the one who collects it.",
                "The Collector. You owe H.S.C. one hundred million dollars, and I'm the one who collects it.", w);
            yield return new Voices.ScriptedLine(col, "Your first contract is waiting in the HSC app. Use the laptop in your kitchen, or the app on your armband. Don't keep me waiting.",
                "Your first contract is waiting in the H.S.C. app. Use the laptop in your kitchen, or the app on your armband. Don't keep me waiting.", w);
            const string g = "Tutorial: the Neural OS talks you through it";
            foreach (var line in Guide) yield return new Voices.ScriptedLine(Voices.VoiceCast.System, line, null, g);
            yield return new Voices.ScriptedLine(Voices.VoiceCast.System, GuideDone, null, g);
            yield return new Voices.ScriptedLine(Voices.VoiceCast.System, GuideSkipped, null, g);
        }

        // ================================================================== the voice guide

        /// <summary>Options ▸ Audio ▸ Tutorial Voice Guide.</summary>
        static bool GuideOn
        {
            get
            {
                try { return GameMenu.GameSettings.Current.tutorialVoice; }
                catch { return true; }
            }
        }

        bool NarrationDone => _narration == null || _narration.Done;

        /// <summary>The Neural OS says the step's line (replacing whatever it was saying).</summary>
        void Narrate(string line)
        {
            if (_narration != null && !_narration.Done) _narration.Stop();
            _narration = null;
            if (string.IsNullOrEmpty(line) || !GuideOn) return;
            try { _narration = Voices.Voice.Say(Voices.VoiceCast.System, line); }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>Said once at the end of the tutorial, or when it's skipped (also from the choice after the intro).</summary>
        internal static void SayGuide(string line)
        {
            if (!GuideOn || string.IsNullOrEmpty(line)) return;
            try { Voices.Voice.Say(Voices.VoiceCast.System, line); }
            catch (Exception e) { Debug.LogException(e); }
        }

        // ================================================================== running

        void Start()
        {
            BuildSteps();
            BuildUI();
            _quest = new TutorialQuest { owner = this };
            SideQuests.Register(_quest);
            StoryDirector.PrepareApartment();
            Go(Mathf.Clamp(StoryState.TutorialStep, 0, _steps.Length - 1));
        }

        void OnDestroy()
        {
            if (_quest != null) SideQuests.Unregister(_quest);
            if (Current == this) Current = null;
        }

        void Go(int index)
        {
            _index = index;
            _stepTime = 0f;
            StoryState.TutorialStep = index;
            if (index >= _steps.Length) { Complete(false); return; }
            try { _steps[index].enter?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
            _reminded = false;
            Narrate(_steps[index].voice);
            SideQuests.Notify(_quest, "step");
        }

        void Update()
        {
            if (_finished) return;
            float dt = Time.unscaledDeltaTime;
            bool busy = IntroCinematic.Playing || GameMenu.PauseMenu.IsPaused || GameMenu.GameFlow.IsLoading || CityPlayerSpawner.Player == null;
            UpdateUI(busy);
            if (busy) return;

            // Hold Backspace (or View on a controller) to skip the rest.
            var kb = Keyboard.current;
            bool hold = !CityPlayerController.UIWantsKeyboard &&
                        ((kb != null && kb.backspaceKey.isPressed) ||
                         (Keybinds.PadHeld(PadButton.View) && !Keybinds.PadHeld(PadButton.DUp) && !Keybinds.PadHeld(PadButton.DDown) &&
                          !Keybinds.PadHeld(PadButton.DLeft) && !Keybinds.PadHeld(PadButton.DRight)));
            _skipHeld = hold ? _skipHeld + dt : 0f;
            if (_skipHeld > 1.3f) { Complete(true); return; }

            if (_between > 0f)
            {
                _between -= dt;
                if (_between <= 0f) Go(_index + 1);
                return;
            }
            if (_index < 0 || _index >= _steps.Length) return;
            _stepTime += dt;
            var step = _steps[_index];
            // Still on the same step after a while: the guide says it again (once), unless something else is talking.
            if (!_reminded && _stepTime > 45f && NarrationDone && !PhoneCall.Busy && !OverlayWindow.IsOpen && !DeviceScreen.IsOpen)
            {
                _reminded = true;
                Narrate(step.voice);
            }
            bool done;
            try { done = step.done == null || step.done(); }
            catch (Exception e) { Debug.LogException(e); done = true; }
            if (!done) return;
            HUDAudio.Play(HUDAudio.Pickup, 0.55f, 1.1f);
            if (!string.IsNullOrEmpty(step.after)) HUDMessages.Show(step.after, Accent);
            _flash = 1f;
            _between = 1.1f;
        }

        /// <summary>
        /// Skips the whole tutorial without playing it (the choice after the intro): your gear comes back from the
        /// locker and chest, the bear goes in your pocket, and the first story mission calls straight away.
        /// </summary>
        public static void SkipAll()
        {
            if (StoryState.TutorialDone) return;
            if (Current != null) { Current.Complete(true); return; }
            try
            {
                StoryDirector.PrepareApartment();   // the starter kit goes in the chest first, so it comes back with the rest
                var teddy = StoryDirector.Teddy;
                if (teddy != null && !StoryDirector.HasTeddy() && Inv != null)
                {
                    var p = StoryDirector.EnsureTeddy();
                    if (Inv.TryAdd(teddy, 1) && p != null) Destroy(p.gameObject);
                }
                ContactsBook.SetFlag("collector-first-call");
                StoryDirector.ReturnStowedGear(Inv);
            }
            catch (Exception e) { Debug.LogException(e); }
            StoryState.TutorialDone = true;
            StoryState.TutorialStep = Guide.Length;
            HUDMessages.Show("Tutorial skipped. Your first mission will call in a moment.", Accent);
            SayGuide(GuideSkipped);
            StoryMissions.CallSoon(5f);
            if (GameMenu.GameFlow.InGame) GameMenu.GameFlow.Save(false);
        }

        /// <summary>The step being shown (0-based), or -1.</summary>
        public int StepIndex => _finished ? -1 : _index;
        public int StepCount => _steps != null ? _steps.Length : 0;

        /// <summary>Debug / tests: counts the current step as done.</summary>
        public void CompleteStep()
        {
            if (_finished || _between > 0f || _index < 0 || _steps == null || _index >= _steps.Length) return;
            _flash = 1f;
            _between = 0.3f;
        }

        /// <summary>Past the gear-up steps (you took your kit out of storage yourself).</summary>
        bool _gearStepsDone => _steps != null && _index > 4;

        void Complete(bool skipped)
        {
            if (_finished) return;
            _finished = true;
            if (_narration != null && !_narration.Done) _narration.Stop();
            StoryState.TutorialDone = true;
            StoryState.TutorialStep = _steps != null ? _steps.Length : 0;
            if (skipped)
            {
                // Don't lose the story's bits by skipping: the bear goes in your pocket.
                var teddy = StoryDirector.Teddy;
                if (teddy != null && !StoryDirector.HasTeddy() && Inv != null && Inv.TryAdd(teddy, 1))
                {
                    var p = StoryDirector.EnsureTeddy();
                    if (p != null) Destroy(p.gameObject);
                }
                ContactsBook.SetFlag("collector-first-call");
                // Your gear back from the locker and the chest (the steps that hand it out were skipped).
                if (!_gearStepsDone) StoryDirector.ReturnStowedGear(Inv);
                HUDMessages.Show("Tutorial skipped. Your first mission will call in a moment.", HUDTheme.TextDim);
                SayGuide(GuideSkipped);
                StoryMissions.CallSoon(5f);
            }
            else
            {
                HUDMessages.Show("Tutorial complete. Good hunting.", Accent);
                SayGuide(GuideDone);
            }
            SideQuests.Notify(_quest, "done");
            if (GameMenu.GameFlow.InGame) GameMenu.GameFlow.Save(false);
            if (_root != null) _root.gameObject.SetActive(false);
            Destroy(gameObject, 4.5f);
        }

        // ================================================================== the tracker on the left

        sealed class TutorialQuest : SideQuest
        {
            public Tutorial owner;
            Step S => owner != null && owner._steps != null && owner._index >= 0 && owner._index < owner._steps.Length ? owner._steps[owner._index] : null;
            public override string Id => "tutorial";
            public override string Title => S != null ? S.title : "Tutorial";
            public override bool Active => owner != null && !owner._finished && S != null;
            public override bool Done => owner == null || owner._finished;
            public override string Objective => S?.objective?.Invoke() ?? "";
            public override Vector3? Target => S?.target?.Invoke();
            public override Color Accent => Tutorial.Accent;
            public override string Kicker => owner != null && owner._steps != null ? "TUTORIAL  " + Mathf.Min(owner._index + 1, owner._steps.Length) + " / " + owner._steps.Length : "TUTORIAL";
            public override int Priority => 100;
            public override bool Large => true;
        }

        // ================================================================== key strip + marker

        RectTransform _root, _strip, _marker;
        CanvasGroup _stripGroup, _markerGroup;
        Text _kicker, _keys, _skip, _markerLabel;
        Image _skipFill, _flashImg;
        float _flash, _stripShow;

        void BuildUI()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 63;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            GameHUD.UIAccess.MarkHud(scaler);   // HUD Size scales it
            _root = (RectTransform)transform;

            _strip = HUDTheme.Rect("Key Strip", _root);
            _strip.anchorMin = _strip.anchorMax = _strip.pivot = new Vector2(0.5f, 1f);
            _strip.sizeDelta = new Vector2(1240f, 88f);
            _strip.anchoredPosition = new Vector2(0f, -112f);
            _stripGroup = _strip.gameObject.AddComponent<CanvasGroup>();
            _stripGroup.alpha = 0f;
            _stripGroup.blocksRaycasts = false;
            HUDTheme.Img("Bg", _strip, HUDTheme.Panel, HUDTheme.PanelBg.WithAlpha(0.9f)).rectTransform.Fill();
            _flashImg = HUDTheme.Img("Flash", _strip, HUDTheme.Panel, Color.clear);
            _flashImg.rectTransform.Fill();
            var bar = HUDTheme.Img("Bar", _strip, null, Accent);
            bar.rectTransform.anchorMin = new Vector2(0f, 1f);
            bar.rectTransform.anchorMax = new Vector2(1f, 1f);
            bar.rectTransform.pivot = new Vector2(0.5f, 1f);
            bar.rectTransform.sizeDelta = new Vector2(0f, 2f);
            _kicker = DeviceUI.Text(_strip, "", DeviceFonts.Display, 13, Accent, TextAnchor.UpperLeft, false, "Kicker");
            _kicker.rectTransform.FillParent(18f, 9f, 18f, 0f);
            _skip = DeviceUI.Text(_strip, DeviceUI.Track("HOLD BACKSPACE TO SKIP TUTORIAL"), DeviceFonts.Display, 11, HUDTheme.TextDim, TextAnchor.UpperRight, false, "Skip");
            _skip.rectTransform.FillParent(18f, 10f, 18f, 0f);
            _skipFill = HUDTheme.Img("Skip Fill", _strip, null, HUDTheme.Warn);
            _skipFill.rectTransform.anchorMin = _skipFill.rectTransform.anchorMax = _skipFill.rectTransform.pivot = new Vector2(1f, 1f);
            _skipFill.rectTransform.anchoredPosition = new Vector2(-18f, -28f);
            _skipFill.rectTransform.sizeDelta = new Vector2(0f, 2f);
            _keys = DeviceUI.Text(_strip, "", DeviceFonts.BodyBold, 23, HUDTheme.TextMain, TextAnchor.MiddleCenter, false, "Keys");
            _keys.rectTransform.FillParent(18f, 32f, 18f, 8f);
            DeviceUI.Shadow(_keys, 1.5f);

            _marker = HUDTheme.Rect("Marker", _root);
            _marker.anchorMin = _marker.anchorMax = Vector2.zero;
            _marker.sizeDelta = new Vector2(200f, 60f);
            _markerGroup = _marker.gameObject.AddComponent<CanvasGroup>();
            _markerGroup.alpha = 0f;
            _markerGroup.blocksRaycasts = false;
            var diamond = HUDTheme.Img("Diamond", _marker, null, Accent);
            diamond.rectTransform.anchorMin = diamond.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            diamond.rectTransform.sizeDelta = new Vector2(22f, 22f);
            diamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var inner = HUDTheme.Img("Inner", diamond.rectTransform, null, HUDTheme.PanelBg);
            inner.rectTransform.anchorMin = inner.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            inner.rectTransform.sizeDelta = new Vector2(11f, 11f);
            _markerLabel = DeviceUI.Text(_marker, "", DeviceFonts.Display, 14, Color.white, TextAnchor.UpperCenter, false, "Label");
            _markerLabel.rectTransform.FillParent(0f, 40f, 0f, -20f);
            DeviceUI.Shadow(_markerLabel, 1.5f);
        }

        void UpdateUI(bool busy)
        {
            float dt = Time.unscaledDeltaTime;
            var step = _index >= 0 && _steps != null && _index < _steps.Length ? _steps[_index] : null;
            bool show = !busy && !_finished && step != null;
            _stripShow = Mathf.MoveTowards(_stripShow, show ? 1f : 0f, dt * 4f);
            _stripGroup.alpha = _stripShow;
            if (step != null)
            {
                _kicker.text = DeviceUI.Track("TUTORIAL  " + (_index + 1) + " / " + _steps.Length + "   //   " + step.title.ToUpperInvariant());
                try { _keys.text = step.keys != null ? step.keys() : ""; }
                catch (Exception e) { Debug.LogException(e); _keys.text = ""; }
            }
            // Sits higher while a window or the inventory is open (they cover the middle of the screen).
            bool covered = OverlayWindow.IsOpen || (PlayerHUD.Active != null && PlayerHUD.Active.InventoryOpen) || DeviceScreen.IsOpen;
            _strip.anchoredPosition = new Vector2(0f, Mathf.Lerp(_strip.anchoredPosition.y, covered ? -16f : -112f, dt * 10f));
            if (_skipShown != SkipHint) { _skipShown = SkipHint; _skip.text = DeviceUI.Track(SkipHint); }
            _skipFill.rectTransform.sizeDelta = new Vector2(220f * Mathf.Clamp01(_skipHeld / 1.3f), 2f);
            _flash = Mathf.MoveTowards(_flash, 0f, dt * 1.5f);
            _flashImg.color = Accent.WithAlpha(0.3f * _flash * _flash);

            // The marker over what to use.
            Vector3? target = null;
            if (show && _between <= 0f && !covered && step.target != null)
            {
                try { target = step.target(); }
                catch (Exception e) { Debug.LogException(e); }
            }
            var cam = Camera.main;
            bool markerOn = target.HasValue && cam != null;
            if (markerOn)
            {
                var sp = cam.WorldToScreenPoint(target.Value);
                markerOn = sp.z > 0.2f;
                if (markerOn)
                {
                    float scale = _root.lossyScale.x > 0f ? 1f / _root.lossyScale.x : 1f;
                    var pos = new Vector2(sp.x, sp.y) * scale;
                    var size = _root.rect.size;
                    pos.x = Mathf.Clamp(pos.x, 60f, size.x - 60f);
                    pos.y = Mathf.Clamp(pos.y, 60f, size.y - 60f);
                    _marker.anchoredPosition = pos;
                    float dist = Vector3.Distance(cam.transform.position, target.Value);
                    _markerLabel.text = DeviceUI.Track(step.targetLabel ?? "") + "\n<size=13>" + Mathf.RoundToInt(dist) + " M</size>";
                }
            }
            _markerGroup.alpha = Mathf.MoveTowards(_markerGroup.alpha, markerOn ? 1f : 0f, dt * 5f);
        }
    }
}
