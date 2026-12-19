using Districts;
using GameHUD;
using UnityEngine;

namespace Story
{
    /// <summary>
    /// Runs the start of the story for the local hunter: the opening cutscene, waking up in the apartment, then the
    /// tutorial. Called by the game once the player has spawned (a new game) or a save has been restored (picks up
    /// wherever that save was: mid-intro saves replay the intro, mid-tutorial saves resume the tutorial).
    /// </summary>
    public static class StoryDirector
    {
        public const string ChestId = "apartment-chest";
        public const string LockerId = "apartment-locker";
        const string TeddyKey = "Trinket_TeddyBear";
        public const string TieKey = "Trinket_BurntTie";
        /// <summary>What waits on the bed when you wake up: her bear (the father), or his burnt tie (the daughter, after the finale).</summary>
        static string KeepsakeKey => StoryState.PlaysDaughter ? TieKey : TeddyKey;

        static ItemPickup _teddy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _teddy = null;

        public static ItemDefinition Teddy => GameMenu.SaveSystem.FindItem(KeepsakeKey);

        /// <summary>Starts whatever part of the opening this game hasn't seen yet.</summary>
        public static void Begin(GameObject player, Characters.CharacterDefinition character)
        {
            if (player == null) return;
            if (character == null) character = Characters.PlayerCharacter.Local != null ? Characters.PlayerCharacter.Local.Definition : null;
            // A fresh story: you wake up with nothing on you. Your guns are in the gun locker and the rest of your kit
            // in the chest; the tutorial has you gear up from them.
            if (!StoryState.TutorialDone && !StoryState.HasFlag(GearStowedFlag)) StowStartingGear(player.GetComponent<PlayerInventory>());
            StoryMissions.Begin();
            var phases = IntroCinematic.Phase.None;
            if (!StoryState.IntroSeen) phases |= IntroCinematic.Phase.Intro;
            if (!StoryState.WokeUp) phases |= IntroCinematic.Phase.WakeUp;
            if (phases != IntroCinematic.Phase.None)
            {
                IntroCinematic.Play(character, phases, () =>
                {
                    if (GameMenu.GameFlow.InGame) GameMenu.GameFlow.Save(false);
                    if (!StoryState.TutorialDone) TutorialOrSkip();
                });
                return;
            }
            if (!StoryState.TutorialDone) TutorialOrSkip();
        }

        /// <summary>
        /// Right after the opening film: asks whether to play the tutorial or skip straight to the missions (once; a
        /// tutorial already under way just carries on).
        /// </summary>
        static void TutorialOrSkip()
        {
            if (StoryState.TutorialStep > 0 || StoryState.HasFlag(TutorialChoice.AskedFlag)) { Tutorial.Begin(); return; }
            TutorialChoice.Ask(play =>
            {
                if (StoryState.TutorialDone) return;
                if (play) Tutorial.Begin();
                else Tutorial.SkipAll();
            });
        }

        // ================================================================== the apartment

        /// <summary>Puts the starter kit in the chest (once per game) and the teddy bear on the bed (if you don't have it).</summary>
        public static void PrepareApartment()
        {
            if (!StoryState.HasFlag("starter-kit"))
            {
                var chest = DistrictState.Storage(ChestId, "Storage Chest", 40);
                Add(chest, "Consumable_MedStim", 3);
                Add(chest, "Consumable_TraumaKit", 1);
                Add(chest, "Ammo_LightRounds", 90);
                Add(chest, "Ammo_HeavyRounds", 40);
                Add(chest, "Ammo_Shells", 16);
                StoryState.SetFlag("starter-kit");
            }
            EnsureTeddy();
        }

        public const string GearStowedFlag = "gear-stowed";
        public static ItemContainer Chest => DistrictState.Storage(ChestId, "Storage Chest", 40);
        public static ItemContainer Locker => DistrictState.Storage(LockerId, "Gun Locker", 30);

        /// <summary>
        /// Moves everything you'd start with (the loadout) off you and into the apartment: weapons into the gun
        /// locker, ammo, meds and backpacks (with what's in them) into the chest. Trinkets you're wearing stay on.
        /// </summary>
        public static void StowStartingGear(PlayerInventory inv)
        {
            if (inv == null || inv.Hotbar == null) return;
            var chest = Chest;
            var locker = Locker;
            int moved = 0;
            void Stow(ItemContainer from, int i)
            {
                var s = from[i];
                if (s == null || s.Item == null) return;
                var to = s.Item is WeaponDefinition ? locker : chest;
                from.Set(i, null);
                if (!to.TryAdd(s) && s.Count > 0 && !(to == locker ? chest : locker).TryAdd(s) && s.Count > 0)
                {
                    from.Set(i, s);   // nowhere to put it: keep it on you
                    return;
                }
                moved++;
            }
            for (int i = 0; i < inv.Hotbar.Size; i++) Stow(inv.Hotbar, i);
            for (int i = 0; i < inv.Main.Size; i++) Stow(inv.Main, i);
            for (int i = 0; i < inv.Backpacks.Size; i++) Stow(inv.Backpacks, i);
            inv.Hotbar.MarkChanged();
            inv.Main.MarkChanged();
            inv.Backpacks.MarkChanged();
            StoryState.SetFlag(GearStowedFlag);
            Debug.Log($"[Story] Starting gear stowed in the apartment ({moved} stacks): locker {locker.UsedSlots}, chest {chest.UsedSlots}.");
        }

        /// <summary>Skipping the tutorial: hands your gear back (guns from the locker, then the chest), as far as it fits.</summary>
        public static void ReturnStowedGear(PlayerInventory inv)
        {
            if (inv == null || !StoryState.HasFlag(GearStowedFlag)) return;
            foreach (var box in new[] { Locker, Chest })
            {
                // Backpacks first: they add room for the rest.
                for (int pass = 0; pass < 2; pass++)
                    for (int i = 0; i < box.Size; i++)
                    {
                        var s = box[i];
                        if (s == null || s.Item == null || (pass == 0) != (s.Item is BackpackDefinition)) continue;
                        if (s.Item is TrinketDefinition) continue;
                        box.Set(i, null);
                        if (!inv.TryAdd(s) && s.Count > 0) box.Set(i, s);
                    }
            }
        }

        static void Add(ItemContainer c, string key, int count)
        {
            var item = GameMenu.SaveSystem.FindItem(key);
            if (item != null && c != null) c.TryAdd(new ItemStack(item, count));
        }

        /// <summary>The teddy bear lying on the bed, if you don't have it yet (it's spawned when missing). Null when you have it.</summary>
        public static ItemPickup EnsureTeddy()
        {
            if (_teddy != null) return _teddy;
            var item = Teddy;
            if (item == null || HasTeddy()) return null;
            var bed = RestBed.Apartment;
            if (bed == null) return null;
            var pos = TeddyPosition(bed);
            var look = StandPosition(bed) - pos;
            look.y = 0f;
            var go = new GameObject("Pickup - " + item.DisplayName);
            go.transform.SetPositionAndRotation(pos + Vector3.up * 0.13f, Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look.normalized : -bed.transform.forward, Vector3.up));
            var p = go.AddComponent<ItemPickup>();
            p.item = item;
            p.count = 1;
            _teddy = p;
            return p;
        }

        /// <summary>You have the bear: carried, in a trinket slot, or put away in the apartment.</summary>
        public static bool HasTeddy()
        {
            var item = Teddy;
            if (item == null) return true;
            var inv = PlayerInventory.Local;
            if (inv != null && (inv.Count(item) > 0 || inv.Trinkets.CountOf(item) > 0)) return true;
            return DistrictState.Storage(ChestId, "Storage Chest", 40).CountOf(item) > 0 ||
                   DistrictState.Storage(LockerId, "Gun Locker", 30).CountOf(item) > 0;
        }

        /// <summary>On the bed beside the pillows, on the side you get up from.</summary>
        public static Vector3 TeddyPosition(RestBed bed)
        {
            var t = bed.transform;
            return t.position + t.right * 0.5f - t.forward * 1.2f + Vector3.up * 0.01f;
        }

        /// <summary>Where you stand after getting up: beside the foot of the bed (the bed's position is the mattress).</summary>
        public static Vector3 StandPosition(RestBed bed)
        {
            var t = bed.transform;
            return t.position + t.right * 1.15f + t.forward * 1.15f + Vector3.down * 0.6f;
        }

        /// <summary>The apartment's floor height (the bed's mattress is 0.6 m above it).</summary>
        public static float ApartmentFloor => RestBed.Apartment != null ? RestBed.Apartment.transform.position.y - 0.6f : 0f;
    }
}
