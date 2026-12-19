using System;
using System.Collections.Generic;
using System.IO;
using Bounties;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;

namespace GameMenu
{
    /// <summary>One item in a slot.</summary>
    [Serializable]
    public class SaveItem
    {
        public int slot;
        public string item;
        public int count = 1;
        public int magazine;
    }

    /// <summary>A slot that may hold a backpack, with the items inside that backpack.</summary>
    [Serializable]
    public class SaveSlot : SaveItem
    {
        public List<SaveItem> contents = new List<SaveItem>();
    }

    /// <summary>Everything a saved game remembers. Bank balance and bounty contracts live on the city network
    /// account (Devices.NetAccounts), which the save signs back into.</summary>
    [Serializable]
    public class SaveData
    {
        public int version = SaveSystem.Version;
        public string scene;
        public long savedAt;            // DateTime ticks, local time
        public float playSeconds;

        public Vector3 position;
        public float yaw;
        public float health = -1f;
        public bool flashlight;

        public int selectedSlot;
        public List<SaveSlot> hotbar = new List<SaveSlot>();
        public List<SaveSlot> main = new List<SaveSlot>();
        public List<SaveSlot> backpacks = new List<SaveSlot>();
        /// <summary>Worn trinkets (older saves don't have any).</summary>
        public List<SaveSlot> trinkets = new List<SaveSlot>();

        public string account;
        public string trackedBounty;
        /// <summary>The character this playthrough uses (id of a Characters.CharacterDefinition; empty = the default).</summary>
        public string character;

        /// <summary>Level, XP, skill points, skills, unlocked abilities and feats.</summary>
        public Progression.ProgressData progress;
        /// <summary>Cars the player bought (stored in garages or parked in the city).</summary>
        public List<Vehicles.OwnedCarData> cars = new List<Vehicles.OwnedCarData>();
        /// <summary>Owned houses, hotel room, home, and what's in every storage box (apartment locker and chest...).</summary>
        public Districts.DistrictSaveData districts;
        /// <summary>Contacts in the armband, their texts / voicemails and story flags.</summary>
        public Devices.ContactsSaveData contacts;
        /// <summary>Intro cinematic / apartment tutorial progress.</summary>
        public Story.StorySaveData story;

        public DateTime SavedAt => new DateTime(savedAt);
    }

    /// <summary>
    /// Writes / reads the saved game (<see cref="FilePath"/>), and captures / restores the player from it.
    /// The game flow (<see cref="GameFlow"/>) decides when.
    /// </summary>
    public static class SaveSystem
    {
        public const int Version = 1;
        const string ProofPrefix = "bounty-proof:";

        /// <summary>Optional: save somewhere else (tests, multiple slots).</summary>
        public static string PathOverride;

        public static string FilePath => !string.IsNullOrEmpty(PathOverride) ? PathOverride
            : Path.Combine(Application.persistentDataPath, "savegame.json");

        static SaveData _cache;
        static DateTime _cacheStamp;
        static Dictionary<string, ItemDefinition> _items;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _cache = null;
            _items = null;
            PositionOverride = null;
        }

        // ================================================================== file

        public static bool HasSave => Peek() != null;

        /// <summary>The saved game on disk (null if there is none or it can't be read). Cached until the file changes.</summary>
        public static SaveData Peek()
        {
            try
            {
                if (!File.Exists(FilePath)) { _cache = null; return null; }
                var stamp = File.GetLastWriteTimeUtc(FilePath);
                if (_cache != null && stamp == _cacheStamp) return _cache;
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
                if (data == null || data.version <= 0) return null;
                data.hotbar ??= new List<SaveSlot>();
                data.main ??= new List<SaveSlot>();
                data.backpacks ??= new List<SaveSlot>();
                data.cars ??= new List<Vehicles.OwnedCarData>();
                _cache = data;
                _cacheStamp = stamp;
                return data;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GameMenu] Could not read the saved game: " + e.Message);
                return null;
            }
        }

        public static bool Write(SaveData data)
        {
            try
            {
                var dir = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                // Write to a temp file first so a crash mid-write can't corrupt the existing save.
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
                if (File.Exists(FilePath))
                {
                    try { File.Replace(tmp, FilePath, null); }
                    catch (IOException) { File.Delete(FilePath); File.Move(tmp, FilePath); }
                }
                else File.Move(tmp, FilePath);
                _cache = null;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GameMenu] Could not save the game: " + e.Message);
                return false;
            }
        }

        public static void Delete()
        {
            _cache = null;
            try
            {
                if (File.Exists(FilePath)) File.Delete(FilePath);
                if (File.Exists(FilePath + ".tmp")) File.Delete(FilePath + ".tmp");
            }
            catch (Exception e) { Debug.LogWarning("[GameMenu] Could not delete the saved game: " + e.Message); }
        }

        // ================================================================== capture

        /// <summary>
        /// Where a save should put the player instead of where they stand (null = where they stand). The story
        /// missions use it: their arenas only exist while you're in them, so a save made inside one comes back at
        /// the arena's door.
        /// </summary>
        public static Func<(Vector3 position, float yaw)?> PositionOverride;

        public static SaveData Capture(GameObject player)
        {
            var data = new SaveData
            {
                scene = player.scene.name,
                savedAt = DateTime.Now.Ticks,
                position = player.transform.position,
                yaw = player.transform.eulerAngles.y,
            };
            try
            {
                var o = PositionOverride?.Invoke();
                if (o.HasValue) { data.position = o.Value.position; data.yaw = o.Value.yaw; }
            }
            catch (Exception e) { Debug.LogException(e); }

            // In a car: come back standing next to it (the car itself is saved with your cars, or goes back to the traffic).
            var driver = player.GetComponent<CityPlayerDriver>();
            if (driver != null && driver.InVehicle && driver.Vehicle != null)
            {
                var v = driver.Vehicle.transform;
                float half = driver.Vehicle.Model != null ? driver.Vehicle.Model.HalfWidth : 1f;
                var beside = v.position - v.right * (half + 0.9f);
                beside.y = v.position.y + 0.05f;
                data.position = beside;
                data.yaw = v.eulerAngles.y;
            }

            var health = player.GetComponent<PlayerHealth>();
            if (health != null) data.health = health.IsAlive ? health.Current : health.Max;

            var pc = player.GetComponent<CityPlayerController>();
            data.flashlight = pc != null && pc.flashlight != null && pc.flashlight.enabled;

            var inv = player.GetComponent<PlayerInventory>();
            if (inv != null && inv.Hotbar != null)
            {
                data.selectedSlot = inv.SelectedIndex;
                WriteContainer(inv.Hotbar, data.hotbar);
                WriteContainer(inv.Main, data.main);
                WriteContainer(inv.Backpacks, data.backpacks);
                WriteContainer(inv.Trinkets, data.trinkets);
            }

            var character = player.GetComponent<Characters.PlayerCharacter>();
            data.character = character != null && character.Definition != null ? character.Definition.Id : null;

            data.progress = Progression.PlayerProgress.Capture();
            data.cars = Vehicles.OwnedCars.Capture();
            data.districts = Districts.DistrictState.Capture();
            data.contacts = Devices.ContactsBook.Capture();
            data.story = Story.StoryState.Capture();

            data.account = NetAccounts.Current?.username;
            var bounties = UnityEngine.Object.FindAnyObjectByType<BountyManager>();
            data.trackedBounty = bounties != null && bounties.Tracked != null ? bounties.Tracked.Id : null;
            return data;
        }

        public static void WriteContainer(ItemContainer c, List<SaveSlot> into)
        {
            if (c == null) return;
            for (int i = 0; i < c.Size; i++)
            {
                var s = c[i];
                if (s == null || s.Item == null) continue;
                var slot = new SaveSlot { slot = i, item = KeyOf(s.Item), count = s.Count, magazine = s.Magazine };
                if (s.Contents != null)
                    for (int j = 0; j < s.Contents.Size; j++)
                    {
                        var inner = s.Contents[j];
                        if (inner == null || inner.Item == null) continue;
                        slot.contents.Add(new SaveItem { slot = j, item = KeyOf(inner.Item), count = inner.Count, magazine = inner.Magazine });
                    }
                into.Add(slot);
            }
        }

        // ================================================================== restore

        /// <summary>Restores inventory and health. Call right after the player is created.</summary>
        public static void RestoreImmediate(GameObject player, SaveData data)
        {
            Progression.PlayerProgress.Load(data.progress);
            Districts.DistrictState.Load(data.districts);
            Devices.ContactsBook.Load(data.contacts);
            Story.StoryState.Load(data.story);

            var inv = player.GetComponent<PlayerInventory>();
            if (inv != null && inv.Hotbar != null)
            {
                BuildItemRegistry();
                ReadContainer(inv.Hotbar, data.hotbar);
                ReadContainer(inv.Main, data.main);
                ReadContainer(inv.Backpacks, data.backpacks);
                ReadContainer(inv.Trinkets, data.trinkets);
                if (inv.Hotbar.Size > 0) inv.Select(Mathf.Clamp(data.selectedSlot, 0, inv.Hotbar.Size - 1));
            }

            var health = player.GetComponent<PlayerHealth>();
            if (health != null && data.health > 0f) health.RestoreHealth(data.health);

            var pc = player.GetComponent<CityPlayerController>();
            if (pc != null && pc.flashlight != null) pc.flashlight.enabled = data.flashlight;
        }

        /// <summary>
        /// Moves the player to where they saved. Call a frame after spawning (once Start has set the respawn point
        /// to the hideout). Returns false, leaving them at the spawn point, if the spot is blocked or mid-air
        /// (e.g. the city layout changed, or they saved inside a moving elevator).
        /// </summary>
        public static bool RestorePosition(GameObject player, SaveData data)
        {
            var rot = Quaternion.Euler(0f, data.yaw, 0f);
            if (!IsSafeSpot(player, data.position))
            {
                Debug.Log("[GameMenu] The saved position is blocked or mid-air; starting at the spawn point instead.");
                return false;
            }
            var pc = player.GetComponent<CityPlayerController>();
            if (pc != null) pc.Teleport(data.position, rot);
            else
            {
                var cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                player.transform.SetPositionAndRotation(data.position, rot);
                if (cc != null) cc.enabled = true;
            }
            return true;
        }

        /// <summary>Signs the player in (their Steam ID is their HSC ID; its open bounty contracts respawn) and re-tracks the bounty.</summary>
        public static void RestoreSession(SaveData data)
        {
            if (NetAccounts.SignIn(data.account) == null) return;
            if (string.IsNullOrEmpty(data.trackedBounty)) return;
            var def = BountyManager.Find(data.trackedBounty);
            if (def == null) return;
            var state = BountyManager.StateOf(def);
            if (state == ContractState.Active || state == ContractState.TargetDown) BountyManager.Instance.Tracked = def;
        }

        static bool IsSafeSpot(GameObject player, Vector3 pos)
        {
            var cc = player.GetComponent<CharacterController>();
            bool wasEnabled = cc != null && cc.enabled;
            if (cc != null) cc.enabled = false;   // don't collide with ourselves
            try
            {
                float r = cc != null ? cc.radius : 0.35f;
                float h = cc != null ? cc.height : 1.8f;
                var bottom = pos + Vector3.up * (r + 0.1f);
                var top = pos + Vector3.up * Mathf.Max(r + 0.1f, h - r);
                if (Physics.CheckCapsule(bottom, top, r * 0.9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
                return Physics.Raycast(pos + Vector3.up * 0.5f, Vector3.down, 4.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            }
            finally
            {
                if (cc != null) cc.enabled = wasEnabled;
            }
        }

        public static void ReadContainer(ItemContainer c, List<SaveSlot> from)
        {
            if (c == null) return;
            for (int i = 0; i < c.Size; i++) c.Set(i, null);
            if (from == null) return;
            foreach (var s in from)
            {
                if (s == null || s.slot < 0 || s.slot >= c.Size) continue;
                var stack = MakeStack(s);
                if (stack == null || !c.Accepts(stack)) continue;
                if (stack.Contents != null && s.contents != null)
                    foreach (var inner in s.contents)
                    {
                        if (inner == null || inner.slot < 0 || inner.slot >= stack.Contents.Size) continue;
                        var innerStack = MakeStack(inner);
                        if (innerStack != null && stack.Contents.Accepts(innerStack)) stack.Contents.Set(inner.slot, innerStack);
                    }
                c.Set(s.slot, stack);
            }
        }

        static ItemStack MakeStack(SaveItem s)
        {
            if (_items == null) BuildItemRegistry();
            var def = Resolve(s.item);
            if (def == null)
            {
                Debug.LogWarning($"[GameMenu] Saved item '{s.item}' no longer exists; skipped.");
                return null;
            }
            var stack = new ItemStack(def, Mathf.Max(1, s.count));
            if (def is WeaponDefinition w && w.UsesMagazine) stack.Magazine = Mathf.Clamp(s.magazine, 0, w.magazineSize);
            return stack;
        }

        // ================================================================== item lookup

        /// <summary>How an item is written in the save: its asset name (bounty proof tags by bounty id).</summary>
        public static string KeyOf(ItemDefinition item) =>
            item is BountyProofItem proof ? ProofPrefix + proof.bountyId : item.name;

        /// <summary>An item by the key <see cref="KeyOf"/> wrote (co-op uses it to share dropped items).</summary>
        public static ItemDefinition FindItem(string key) => Resolve(key);

        static ItemDefinition Resolve(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (key.StartsWith(ProofPrefix, StringComparison.Ordinal))
            {
                var def = BountyManager.Find(key.Substring(ProofPrefix.Length));
                return def != null ? BountyManager.ProofItem(def) : null;
            }
            if (_items == null) BuildItemRegistry();
            return _items.TryGetValue(key, out var item) ? item : null;
        }

        static void BuildItemRegistry()
        {
            _items = new Dictionary<string, ItemDefinition>(StringComparer.Ordinal);
            var catalog = Resources.Load<SaveItemCatalog>(SaveItemCatalog.ResourcePath);
            if (catalog != null)
                foreach (var i in catalog.items) AddItem(i);
            // Fallback for items the catalog doesn't know yet: load the loadout and shop (which reference items),
            // then take every item that's in memory, including ones made in code.
            Resources.Load<InventoryLoadout>("GameHUD/DefaultLoadout");
            _ = Shop.ShopCatalog.Default;
            foreach (var i in Resources.FindObjectsOfTypeAll<ItemDefinition>()) AddItem(i);
        }

        static void AddItem(ItemDefinition item)
        {
            if (item == null || item is BountyProofItem) return;
            if (!_items.ContainsKey(item.name)) _items[item.name] = item;
        }
    }
}
