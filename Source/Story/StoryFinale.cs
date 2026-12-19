using System;
using Characters;
using Devices;
using Districts;
using GameHUD;
using GameMenu;
using Progression;
using UnityEngine;

namespace Story;

public static class StoryFinale
{
	public static string AutoChoice;

	public static bool Choosing => FinaleChoice.Current != null;

	public static string LastChoice { get; private set; } = "";

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		LastChoice = "";
		AutoChoice = null;
	}

	internal static void Run(Transform roof, StoryMissionRunner runner)
	{
		IntroCinematic.PlayFinale("recognition", roof, delegate
		{
			FinaleChoice.Show(delegate(string choice)
			{
				LastChoice = choice;
				Debug.Log("[Story] Final choice: " + choice);
				IntroCinematic.PlayFinale(choice, roof, delegate
				{
					try
					{
						if (choice == "spare")
						{
							Spare(runner);
						}
						else
						{
							End(runner);
						}
					}
					catch (Exception exception)
					{
						Debug.LogException(exception);
					}
				});
			});
		});
	}

	private static void End(StoryMissionRunner runner)
	{
		StoryState.Ending = "ended";
		if (runner != null)
		{
			runner.EndFinale(backOutside: true);
		}
		StoryMissions.SetStage(StoryMissions.Stage.Epilogue);
		StoryMissions.GiveChip("her");
		PlayerProgress.AddXp(4000L, "Story: Rogue Unit");
		NetAccount current = NetAccounts.Current;
		if (current != null)
		{
			Bank.Deposit(current, 25000L, "HSC // contract HSC-MED-0002 terminated");
		}
		HUDFeed.Post("THE STORY GOES ON", "Bring her back. Bring down HSC.", new Color(1f, 0.55f, 0.8f));
		if (GameFlow.InGame)
		{
			GameFlow.Save(manual: false);
		}
	}

	private static void Spare(StoryMissionRunner runner)
	{
		PlayerCharacter local = PlayerCharacter.Local;
		CharacterDefinition characterDefinition = CharacterRoster.Find("daughter");
		PlayerInventory local2 = PlayerInventory.Local;
		if (runner != null)
		{
			runner.EndFinale(backOutside: false);
		}
		StoryState.FormerCharacter = ((local != null && local.Definition != null) ? local.Definition.Id : "");
		StoryState.Ending = "spared";
		StoryMissions.SetStage(StoryMissions.Stage.Epilogue);
		MoveToApartment(local2);
		if (characterDefinition != null && local != null)
		{
			local.SetCharacter(characterDefinition);
		}
		else
		{
			Debug.LogError("[Story] The Daughter character is missing (Tools > Characters > Build Daughter Character); you keep playing as the father.");
		}
		ProgressData progressData = PlayerProgress.Capture();
		progressData.level = 1;
		progressData.xp = 0L;
		progressData.skillPoints = 0;
		progressData.ranks.Clear();
		progressData.abilities.Clear();
		progressData.selectedAbility = null;
		PlayerProgress.Load(progressData);
		StoryMissions.ApplyIdentity();
		Give(local2, "Weapon_VoltPistol", 1);
		Give(local2, "Ammo_LightRounds", 60);
		Give(local2, "Consumable_MedStim", 2);
		StoryMissions.GiveChip("him");
		PlayerHealth health = LocalPlayer.Health;
		if (health != null)
		{
			if (!health.IsAlive)
			{
				health.Revive(health.Max);
			}
			else
			{
				health.RestoreHealth(health.Max);
			}
		}
		IntroCinematic.Play(characterDefinition, IntroCinematic.Phase.WakeUp, delegate
		{
			HUDFeed.Post("HER STORY", "Bring him back. Bring down HSC.", new Color(1f, 0.55f, 0.8f));
			HUDMessages.Show("You're playing as her now: level 1, but stronger. His gear is in the apartment's chest and gun locker.", new Color(1f, 0.55f, 0.8f));
			if (GameFlow.InGame)
			{
				GameFlow.Save(manual: false);
			}
		});
	}

	private static void MoveToApartment(PlayerInventory inv)
	{
		ItemContainer chest;
		ItemContainer locker;
		if (!(inv == null) && inv.Hotbar != null)
		{
			chest = StoryDirector.Chest;
			locker = StoryDirector.Locker;
			Stow(inv.Hotbar);
			Stow(inv.Main);
			Stow(inv.Trinkets);
			Stow(inv.Backpacks);
		}
		void Stow(ItemContainer from)
		{
			if (from != null)
			{
				for (int i = 0; i < from.Size; i++)
				{
					ItemStack itemStack = from[i];
					if (itemStack != null && !(itemStack.Item == null))
					{
						ItemContainer obj = ((itemStack.Item is WeaponDefinition) ? locker : chest);
						ItemContainer itemContainer = ((obj == locker) ? chest : locker);
						from.Set(i, null);
						if (!obj.TryAdd(itemStack) && itemStack.Count > 0 && !itemContainer.TryAdd(itemStack) && itemStack.Count > 0)
						{
							from.Set(i, itemStack);
						}
					}
				}
				from.MarkChanged();
			}
		}
	}

	private static void Give(PlayerInventory inv, string key, int count)
	{
		ItemDefinition itemDefinition = SaveSystem.FindItem(key);
		if (!(itemDefinition == null) && !(inv == null))
		{
			ItemStack itemStack = new ItemStack(itemDefinition, count);
			if (!inv.TryAdd(itemStack) && itemStack.Count > 0)
			{
				StoryDirector.Chest.TryAdd(itemStack);
			}
		}
	}
}
