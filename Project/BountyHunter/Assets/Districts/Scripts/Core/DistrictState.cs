using System;
using System.Collections.Generic;
using GameHUD;
using GameMenu;
using UnityEngine;

namespace Districts
{
    /// <summary>One storage box's contents in the saved game.</summary>
    [Serializable]
    public class StorageSave
    {
        public string id;
        public List<SaveSlot> slots = new List<SaveSlot>();
    }

    /// <summary>What the save remembers about the hunter's places: houses, hotel stay, home, and every storage box.</summary>
    [Serializable]
    public class DistrictSaveData
    {
        /// <summary>Ids of the houses this hunter owns.</summary>
        public List<string> houses = new List<string>();
        /// <summary>Hotel the hunter has a room at ("" = none).</summary>
        public string hotel = "";
        /// <summary>The room number at that hotel (1003 = floor 10, third door; 0 = none / an older save).</summary>
        public int hotelRoom;
        /// <summary>Where they sleep / come back after loading: "" = the apartment, else a house or hotel id.</summary>
        public string home = "";
        public List<StorageSave> storages = new List<StorageSave>();
    }

    /// <summary>
    /// The hunter's places: owned houses, the hotel room, where home is, and the contents of every storage box
    /// (apartment locker and chest, house and hotel stashes). Saved with the game.
    /// </summary>
    public static class DistrictState
    {
        static readonly HashSet<string> _houses = new HashSet<string>();
        static readonly Dictionary<string, ItemContainer> _storages = new Dictionary<string, ItemContainer>();
        static DistrictSaveData _pending;
        static string _hotel = "", _home = "";
        static int _hotelRoom;

        /// <summary>Something changed (bought a house, booked a room...).</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _houses.Clear();
            _storages.Clear();
            _pending = null;
            _hotel = _home = "";
            _hotelRoom = 0;
            Changed = null;
        }

        public static IReadOnlyCollection<string> Houses => _houses;
        public static string Hotel => _hotel;
        /// <summary>The booked room's number (see <see cref="HotelTower"/>), 0 when none.</summary>
        public static int HotelRoom => _hotelRoom;
        public static string Home => _home;

        public static bool OwnsHouse(string id) => !string.IsNullOrEmpty(id) && _houses.Contains(id);
        public static bool HasHotelRoom(string hotelId) => !string.IsNullOrEmpty(hotelId) && _hotel == hotelId;

        public static void AddHouse(string id)
        {
            if (string.IsNullOrEmpty(id) || !_houses.Add(id)) return;
            Changed?.Invoke();
        }

        /// <param name="room">The room the clerk gave out (0: the hotel picks one).</param>
        public static void BookHotel(string id, int room = 0)
        {
            _hotel = id ?? "";
            _hotelRoom = string.IsNullOrEmpty(_hotel) ? 0 : room;
            Changed?.Invoke();
        }

        /// <summary>Gives the current booking a room number (an older save booked before hotels had floors).</summary>
        public static void SetHotelRoom(int room)
        {
            if (string.IsNullOrEmpty(_hotel) || room == _hotelRoom) return;
            _hotelRoom = room;
            Changed?.Invoke();
        }

        public static void CheckOut()
        {
            if (_home == _hotel) _home = "";
            _hotel = "";
            _hotelRoom = 0;
            Changed?.Invoke();
        }

        public static void SetHome(string id)
        {
            _home = id ?? "";
            Changed?.Invoke();
        }

        // ================================================================== storage

        /// <summary>The container of a storage box (created empty, or from the save, the first time it's asked for).</summary>
        public static ItemContainer Storage(string id, string displayName, int size)
        {
            if (_storages.TryGetValue(id, out var c) && c != null) return c;
            c = new ItemContainer(displayName, size);
            _storages[id] = c;
            if (_pending != null)
            {
                var saved = _pending.storages.Find(s => s.id == id);
                if (saved != null) SaveSystem.ReadContainer(c, saved.slots);
            }
            return c;
        }

        // ================================================================== save / load

        public static DistrictSaveData Capture()
        {
            var d = new DistrictSaveData { hotel = _hotel, hotelRoom = _hotelRoom, home = _home };
            d.houses.AddRange(_houses);
            var written = new HashSet<string>();
            foreach (var kv in _storages)
            {
                if (kv.Value == null) continue;
                var s = new StorageSave { id = kv.Key };
                SaveSystem.WriteContainer(kv.Value, s.slots);
                d.storages.Add(s);
                written.Add(kv.Key);
            }
            // Boxes nobody opened this session keep what the save had.
            if (_pending != null)
                foreach (var s in _pending.storages)
                    if (s != null && !written.Contains(s.id)) d.storages.Add(s);
            return d;
        }

        /// <summary>Loads a save (null = a new game: no houses, empty boxes).</summary>
        public static void Load(DistrictSaveData data)
        {
            _houses.Clear();
            _storages.Clear();
            _pending = data ?? new DistrictSaveData();
            _pending.houses ??= new List<string>();
            _pending.storages ??= new List<StorageSave>();
            foreach (var h in _pending.houses) if (!string.IsNullOrEmpty(h)) _houses.Add(h);
            _hotel = _pending.hotel ?? "";
            _hotelRoom = string.IsNullOrEmpty(_hotel) ? 0 : _pending.hotelRoom;
            _home = _pending.home ?? "";
            Changed?.Invoke();
        }
    }
}
