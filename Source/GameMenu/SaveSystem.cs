using System;
using System.Collections.Generic;
using System.IO;
using Bounties;
using Characters;
using CyberpunkCity;
using Devices;
using Districts;
using GameHUD;
using Progression;
using Shop;
using Story;
using UnityEngine;
using Vehicles;

namespace GameMenu;

public static class SaveSystem
{
	public const int Version = 1;

	private const string ProofPrefix = "bounty-proof:";

	public static string PathOverride;

	private static SaveData _cache;

	private static DateTime _cacheStamp;

	private static Dictionary<string, ItemDefinition> _items;

	public static Func<(Vector3 position, float yaw)?> PositionOverride;

	public static string FilePath
	{
		get
		{
			if (string.IsNullOrEmpty(PathOverride))
			{
				return Path.Combine(Application.persistentDataPath, "savegame.json");
			}
			return PathOverride;
		}
	}

	public static bool HasSave => Peek() != null;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_cache = null;
		_items = null;
		PositionOverride = null;
	}

	public static SaveData Peek()
	{
		try
		{
			if (!File.Exists(FilePath))
			{
				_cache = null;
				return null;
			}
			DateTime lastWriteTimeUtc = File.GetLastWriteTimeUtc(FilePath);
			if (_cache != null && lastWriteTimeUtc == _cacheStamp)
			{
				return _cache;
			}
			SaveData saveData = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
			if (saveData == null || saveData.version <= 0)
			{
				return null;
			}
			SaveData saveData2 = saveData;
			if (saveData2.hotbar == null)
			{
				saveData2.hotbar = new List<SaveSlot>();
			}
			saveData2 = saveData;
			if (saveData2.main == null)
			{
				saveData2.main = new List<SaveSlot>();
			}
			saveData2 = saveData;
			if (saveData2.backpacks == null)
			{
				saveData2.backpacks = new List<SaveSlot>();
			}
			saveData2 = saveData;
			if (saveData2.cars == null)
			{
				saveData2.cars = new List<OwnedCarData>();
			}
			_cache = saveData;
			_cacheStamp = lastWriteTimeUtc;
			return saveData;
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[GameMenu] Could not read the saved game: " + ex.Message);
			return null;
		}
	}

	public static bool Write(SaveData data)
	{
		try
		{
			string directoryName = Path.GetDirectoryName(FilePath);
			if (!string.IsNullOrEmpty(directoryName))
			{
				Directory.CreateDirectory(directoryName);
			}
			string text = FilePath + ".tmp";
			File.WriteAllText(text, JsonUtility.ToJson(data, prettyPrint: true));
			if (File.Exists(FilePath))
			{
				try
				{
					File.Replace(text, FilePath, null);
				}
				catch (IOException)
				{
					File.Delete(FilePath);
					File.Move(text, FilePath);
				}
			}
			else
			{
				File.Move(text, FilePath);
			}
			_cache = null;
			return true;
		}
		catch (Exception ex2)
		{
			Debug.LogWarning("[GameMenu] Could not save the game: " + ex2.Message);
			return false;
		}
	}

	public static void Delete()
	{
		_cache = null;
		try
		{
			if (File.Exists(FilePath))
			{
				File.Delete(FilePath);
			}
			if (File.Exists(FilePath + ".tmp"))
			{
				File.Delete(FilePath + ".tmp");
			}
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[GameMenu] Could not delete the saved game: " + ex.Message);
		}
	}

	public static SaveData Capture(GameObject player)
	{
		SaveData saveData = new SaveData
		{
			scene = player.scene.name,
			savedAt = DateTime.Now.Ticks,
			position = player.transform.position,
			yaw = player.transform.eulerAngles.y
		};
		try
		{
			(Vector3, float)? tuple = PositionOverride?.Invoke();
			if (tuple.HasValue)
			{
				saveData.position = tuple.Value.Item1;
				saveData.yaw = tuple.Value.Item2;
			}
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		CityPlayerDriver component = player.GetComponent<CityPlayerDriver>();
		if (component != null && component.InVehicle && component.Vehicle != null)
		{
			Transform transform = component.Vehicle.transform;
			float num = ((component.Vehicle.Model != null) ? component.Vehicle.Model.HalfWidth : 1f);
			Vector3 position = transform.position - transform.right * (num + 0.9f);
			position.y = transform.position.y + 0.05f;
			saveData.position = position;
			saveData.yaw = transform.eulerAngles.y;
		}
		PlayerHealth component2 = player.GetComponent<PlayerHealth>();
		if (component2 != null)
		{
			saveData.health = (component2.IsAlive ? component2.Current : component2.Max);
		}
		CityPlayerController component3 = player.GetComponent<CityPlayerController>();
		saveData.flashlight = component3 != null && component3.flashlight != null && component3.flashlight.enabled;
		PlayerInventory component4 = player.GetComponent<PlayerInventory>();
		if (component4 != null && component4.Hotbar != null)
		{
			saveData.selectedSlot = component4.SelectedIndex;
			WriteContainer(component4.Hotbar, saveData.hotbar);
			WriteContainer(component4.Main, saveData.main);
			WriteContainer(component4.Backpacks, saveData.backpacks);
			WriteContainer(component4.Trinkets, saveData.trinkets);
		}
		PlayerCharacter component5 = player.GetComponent<PlayerCharacter>();
		saveData.character = ((component5 != null && component5.Definition != null) ? component5.Definition.Id : null);
		saveData.progress = PlayerProgress.Capture();
		saveData.cars = OwnedCars.Capture();
		saveData.districts = DistrictState.Capture();
		saveData.contacts = ContactsBook.Capture();
		saveData.story = StoryState.Capture();
		saveData.account = NetAccounts.Current?.username;
		BountyManager bountyManager = UnityEngine.Object.FindAnyObjectByType<BountyManager>();
		saveData.trackedBounty = ((bountyManager != null && bountyManager.Tracked != null) ? bountyManager.Tracked.Id : null);
		return saveData;
	}

	public static void WriteContainer(ItemContainer c, List<SaveSlot> into)
	{
		if (c == null)
		{
			return;
		}
		for (int i = 0; i < c.Size; i++)
		{
			ItemStack itemStack = c[i];
			if (itemStack == null || itemStack.Item == null)
			{
				continue;
			}
			SaveSlot saveSlot = new SaveSlot
			{
				slot = i,
				item = KeyOf(itemStack.Item),
				count = itemStack.Count,
				magazine = itemStack.Magazine
			};
			if (itemStack.Contents != null)
			{
				for (int j = 0; j < itemStack.Contents.Size; j++)
				{
					ItemStack itemStack2 = itemStack.Contents[j];
					if (itemStack2 != null && !(itemStack2.Item == null))
					{
						saveSlot.contents.Add(new SaveItem
						{
							slot = j,
							item = KeyOf(itemStack2.Item),
							count = itemStack2.Count,
							magazine = itemStack2.Magazine
						});
					}
				}
			}
			into.Add(saveSlot);
		}
	}

	public static void RestoreImmediate(GameObject player, SaveData data)
	{
		PlayerProgress.Load(data.progress);
		DistrictState.Load(data.districts);
		ContactsBook.Load(data.contacts);
		StoryState.Load(data.story);
		PlayerInventory component = player.GetComponent<PlayerInventory>();
		if (component != null && component.Hotbar != null)
		{
			BuildItemRegistry();
			ReadContainer(component.Hotbar, data.hotbar);
			ReadContainer(component.Main, data.main);
			ReadContainer(component.Backpacks, data.backpacks);
			ReadContainer(component.Trinkets, data.trinkets);
			if (component.Hotbar.Size > 0)
			{
				component.Select(Mathf.Clamp(data.selectedSlot, 0, component.Hotbar.Size - 1));
			}
		}
		PlayerHealth component2 = player.GetComponent<PlayerHealth>();
		if (component2 != null && data.health > 0f)
		{
			component2.RestoreHealth(data.health);
		}
		CityPlayerController component3 = player.GetComponent<CityPlayerController>();
		if (component3 != null && component3.flashlight != null)
		{
			component3.flashlight.enabled = data.flashlight;
		}
	}

	public static bool RestorePosition(GameObject player, SaveData data)
	{
		Quaternion rotation = Quaternion.Euler(0f, data.yaw, 0f);
		if (!IsSafeSpot(player, data.position))
		{
			Debug.Log("[GameMenu] The saved position is blocked or mid-air; starting at the spawn point instead.");
			return false;
		}
		CityPlayerController component = player.GetComponent<CityPlayerController>();
		if (component != null)
		{
			component.Teleport(data.position, rotation);
		}
		else
		{
			CharacterController component2 = player.GetComponent<CharacterController>();
			if (component2 != null)
			{
				component2.enabled = false;
			}
			player.transform.SetPositionAndRotation(data.position, rotation);
			if (component2 != null)
			{
				component2.enabled = true;
			}
		}
		return true;
	}

	public static void RestoreSession(SaveData data)
	{
		if (NetAccounts.SignIn(data.account) == null || string.IsNullOrEmpty(data.trackedBounty))
		{
			return;
		}
		BountyDefinition bountyDefinition = BountyManager.Find(data.trackedBounty);
		if (!(bountyDefinition == null))
		{
			ContractState contractState = BountyManager.StateOf(bountyDefinition);
			if (contractState == ContractState.Active || contractState == ContractState.TargetDown)
			{
				BountyManager.Instance.Tracked = bountyDefinition;
			}
		}
	}

	private static bool IsSafeSpot(GameObject player, Vector3 pos)
	{
		CharacterController component = player.GetComponent<CharacterController>();
		bool enabled = component != null && component.enabled;
		if (component != null)
		{
			component.enabled = false;
		}
		try
		{
			float num = ((component != null) ? component.radius : 0.35f);
			float num2 = ((component != null) ? component.height : 1.8f);
			Vector3 start = pos + Vector3.up * (num + 0.1f);
			Vector3 end = pos + Vector3.up * Mathf.Max(num + 0.1f, num2 - num);
			if (Physics.CheckCapsule(start, end, num * 0.9f, -5, QueryTriggerInteraction.Ignore))
			{
				return false;
			}
			return Physics.Raycast(pos + Vector3.up * 0.5f, Vector3.down, 4.5f, -5, QueryTriggerInteraction.Ignore);
		}
		finally
		{
			if (component != null)
			{
				component.enabled = enabled;
			}
		}
	}

	public static void ReadContainer(ItemContainer c, List<SaveSlot> from)
	{
		if (c == null)
		{
			return;
		}
		for (int i = 0; i < c.Size; i++)
		{
			c.Set(i, null);
		}
		if (from == null)
		{
			return;
		}
		foreach (SaveSlot item in from)
		{
			if (item == null || item.slot < 0 || item.slot >= c.Size)
			{
				continue;
			}
			ItemStack itemStack = MakeStack(item);
			if (itemStack == null || !c.Accepts(itemStack))
			{
				continue;
			}
			if (itemStack.Contents != null && item.contents != null)
			{
				foreach (SaveItem content in item.contents)
				{
					if (content != null && content.slot >= 0 && content.slot < itemStack.Contents.Size)
					{
						ItemStack itemStack2 = MakeStack(content);
						if (itemStack2 != null && itemStack.Contents.Accepts(itemStack2))
						{
							itemStack.Contents.Set(content.slot, itemStack2);
						}
					}
				}
			}
			c.Set(item.slot, itemStack);
		}
	}

	private static ItemStack MakeStack(SaveItem s)
	{
		if (_items == null)
		{
			BuildItemRegistry();
		}
		ItemDefinition itemDefinition = Resolve(s.item);
		if (itemDefinition == null)
		{
			Debug.LogWarning("[GameMenu] Saved item '" + s.item + "' no longer exists; skipped.");
			return null;
		}
		ItemStack itemStack = new ItemStack(itemDefinition, Mathf.Max(1, s.count));
		if (itemDefinition is WeaponDefinition { UsesMagazine: not false } weaponDefinition)
		{
			itemStack.Magazine = Mathf.Clamp(s.magazine, 0, weaponDefinition.magazineSize);
		}
		return itemStack;
	}

	public static string KeyOf(ItemDefinition item)
	{
		if (!(item is BountyProofItem bountyProofItem))
		{
			return item.name;
		}
		return "bounty-proof:" + bountyProofItem.bountyId;
	}

	public static ItemDefinition FindItem(string key)
	{
		return Resolve(key);
	}

	private static ItemDefinition Resolve(string key)
	{
		if (string.IsNullOrEmpty(key))
		{
			return null;
		}
		if (key.StartsWith("bounty-proof:", StringComparison.Ordinal))
		{
			BountyDefinition bountyDefinition = BountyManager.Find(key.Substring("bounty-proof:".Length));
			if (!(bountyDefinition != null))
			{
				return null;
			}
			return BountyManager.ProofItem(bountyDefinition);
		}
		if (_items == null)
		{
			BuildItemRegistry();
		}
		if (!_items.TryGetValue(key, out var value))
		{
			return null;
		}
		return value;
	}

	private static void BuildItemRegistry()
	{
		_items = new Dictionary<string, ItemDefinition>(StringComparer.Ordinal);
		SaveItemCatalog saveItemCatalog = Resources.Load<SaveItemCatalog>("MainMenu/SaveItemCatalog");
		if (saveItemCatalog != null)
		{
			foreach (ItemDefinition item in saveItemCatalog.items)
			{
				AddItem(item);
			}
		}
		Resources.Load<InventoryLoadout>("GameHUD/DefaultLoadout");
		_ = ShopCatalog.Default;
		ItemDefinition[] array = Resources.FindObjectsOfTypeAll<ItemDefinition>();
		for (int i = 0; i < array.Length; i++)
		{
			AddItem(array[i]);
		}
	}

	private static void AddItem(ItemDefinition item)
	{
		if (!(item == null) && !(item is BountyProofItem) && !_items.ContainsKey(item.name))
		{
			_items[item.name] = item;
		}
	}
}
