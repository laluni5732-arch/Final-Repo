using Characters;
using Districts;
using GameHUD;
using GameMenu;
using UnityEngine;

namespace Story;

public static class StoryDirector
{
	public const string ChestId = "apartment-chest";

	public const string LockerId = "apartment-locker";

	private const string TeddyKey = "Trinket_TeddyBear";

	public const string TieKey = "Trinket_BurntTie";

	private static ItemPickup _teddy;

	public const string GearStowedFlag = "gear-stowed";

	private static string KeepsakeKey
	{
		get
		{
			if (!StoryState.PlaysDaughter)
			{
				return "Trinket_TeddyBear";
			}
			return "Trinket_BurntTie";
		}
	}

	public static ItemDefinition Teddy => SaveSystem.FindItem(KeepsakeKey);

	public static ItemContainer Chest => DistrictState.Storage("apartment-chest", "Storage Chest", 40);

	public static ItemContainer Locker => DistrictState.Storage("apartment-locker", "Gun Locker", 30);

	public static float ApartmentFloor
	{
		get
		{
			if (!(RestBed.Apartment != null))
			{
				return 0f;
			}
			return RestBed.Apartment.transform.position.y - 0.6f;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_teddy = null;
	}

	public static void Begin(GameObject player, CharacterDefinition character)
	{
		if (player == null)
		{
			return;
		}
		if (character == null)
		{
			character = ((PlayerCharacter.Local != null) ? PlayerCharacter.Local.Definition : null);
		}
		if (!StoryState.TutorialDone && !StoryState.HasFlag("gear-stowed"))
		{
			StowStartingGear(player.GetComponent<PlayerInventory>());
		}
		StoryMissions.Begin();
		IntroCinematic.Phase phase = IntroCinematic.Phase.None;
		if (!StoryState.IntroSeen)
		{
			phase |= IntroCinematic.Phase.Intro;
		}
		if (!StoryState.WokeUp)
		{
			phase |= IntroCinematic.Phase.WakeUp;
		}
		if (phase != IntroCinematic.Phase.None)
		{
			IntroCinematic.Play(character, phase, delegate
			{
				if (GameFlow.InGame)
				{
					GameFlow.Save(manual: false);
				}
				if (!StoryState.TutorialDone)
				{
					TutorialOrSkip();
				}
			});
		}
		else if (!StoryState.TutorialDone)
		{
			TutorialOrSkip();
		}
	}

	private static void TutorialOrSkip()
	{
		if (StoryState.TutorialStep > 0 || StoryState.HasFlag("tutorial-choice"))
		{
			Tutorial.Begin();
			return;
		}
		TutorialChoice.Ask(delegate(bool play)
		{
			if (!StoryState.TutorialDone)
			{
				if (play)
				{
					Tutorial.Begin();
				}
				else
				{
					Tutorial.SkipAll();
				}
			}
		});
	}

	public static void PrepareApartment()
	{
		if (!StoryState.HasFlag("starter-kit"))
		{
			ItemContainer c = DistrictState.Storage("apartment-chest", "Storage Chest", 40);
			Add(c, "Consumable_MedStim", 3);
			Add(c, "Consumable_TraumaKit", 1);
			Add(c, "Ammo_LightRounds", 90);
			Add(c, "Ammo_HeavyRounds", 40);
			Add(c, "Ammo_Shells", 16);
			StoryState.SetFlag("starter-kit");
		}
		EnsureTeddy();
	}

	public static void StowStartingGear(PlayerInventory inv)
	{
		ItemContainer chest;
		ItemContainer locker;
		int moved;
		if (!(inv == null) && inv.Hotbar != null)
		{
			chest = Chest;
			locker = Locker;
			moved = 0;
			for (int i = 0; i < inv.Hotbar.Size; i++)
			{
				Stow(inv.Hotbar, i);
			}
			for (int j = 0; j < inv.Main.Size; j++)
			{
				Stow(inv.Main, j);
			}
			for (int k = 0; k < inv.Backpacks.Size; k++)
			{
				Stow(inv.Backpacks, k);
			}
			inv.Hotbar.MarkChanged();
			inv.Main.MarkChanged();
			inv.Backpacks.MarkChanged();
			StoryState.SetFlag("gear-stowed");
			Debug.Log($"[Story] Starting gear stowed in the apartment ({moved} stacks): locker {locker.UsedSlots}, chest {chest.UsedSlots}.");
		}
		void Stow(ItemContainer from, int index)
		{
			ItemStack itemStack = from[index];
			if (itemStack != null && !(itemStack.Item == null))
			{
				ItemContainer itemContainer = ((itemStack.Item is WeaponDefinition) ? locker : chest);
				from.Set(index, null);
				if (!itemContainer.TryAdd(itemStack) && itemStack.Count > 0 && !((itemContainer == locker) ? chest : locker).TryAdd(itemStack) && itemStack.Count > 0)
				{
					from.Set(index, itemStack);
				}
				else
				{
					moved++;
				}
			}
		}
	}

	public static void ReturnStowedGear(PlayerInventory inv)
	{
		if (inv == null || !StoryState.HasFlag("gear-stowed"))
		{
			return;
		}
		ItemContainer[] array = new ItemContainer[2] { Locker, Chest };
		foreach (ItemContainer itemContainer in array)
		{
			for (int j = 0; j < 2; j++)
			{
				for (int k = 0; k < itemContainer.Size; k++)
				{
					ItemStack itemStack = itemContainer[k];
					if (itemStack != null && !(itemStack.Item == null) && j == 0 == itemStack.Item is BackpackDefinition && !(itemStack.Item is TrinketDefinition))
					{
						itemContainer.Set(k, null);
						if (!inv.TryAdd(itemStack) && itemStack.Count > 0)
						{
							itemContainer.Set(k, itemStack);
						}
					}
				}
			}
		}
	}

	private static void Add(ItemContainer c, string key, int count)
	{
		ItemDefinition itemDefinition = SaveSystem.FindItem(key);
		if (itemDefinition != null)
		{
			c?.TryAdd(new ItemStack(itemDefinition, count));
		}
	}

	public static ItemPickup EnsureTeddy()
	{
		if (_teddy != null)
		{
			return _teddy;
		}
		ItemDefinition teddy = Teddy;
		if (teddy == null || HasTeddy())
		{
			return null;
		}
		RestBed apartment = RestBed.Apartment;
		if (apartment == null)
		{
			return null;
		}
		Vector3 vector = TeddyPosition(apartment);
		Vector3 vector2 = StandPosition(apartment) - vector;
		vector2.y = 0f;
		GameObject gameObject = new GameObject("Pickup - " + teddy.DisplayName);
		gameObject.transform.SetPositionAndRotation(vector + Vector3.up * 0.13f, Quaternion.LookRotation((vector2.sqrMagnitude > 0.01f) ? vector2.normalized : (-apartment.transform.forward), Vector3.up));
		ItemPickup itemPickup = gameObject.AddComponent<ItemPickup>();
		itemPickup.item = teddy;
		itemPickup.count = 1;
		_teddy = itemPickup;
		return itemPickup;
	}

	public static bool HasTeddy()
	{
		ItemDefinition teddy = Teddy;
		if (teddy == null)
		{
			return true;
		}
		PlayerInventory local = PlayerInventory.Local;
		if (local != null && (local.Count(teddy) > 0 || local.Trinkets.CountOf(teddy) > 0))
		{
			return true;
		}
		if (DistrictState.Storage("apartment-chest", "Storage Chest", 40).CountOf(teddy) <= 0)
		{
			return DistrictState.Storage("apartment-locker", "Gun Locker", 30).CountOf(teddy) > 0;
		}
		return true;
	}

	public static Vector3 TeddyPosition(RestBed bed)
	{
		Transform transform = bed.transform;
		return transform.position + transform.right * 0.5f - transform.forward * 1.2f + Vector3.up * 0.01f;
	}

	public static Vector3 StandPosition(RestBed bed)
	{
		Transform transform = bed.transform;
		return transform.position + transform.right * 1.15f + transform.forward * 1.15f + Vector3.down * 0.6f;
	}
}
