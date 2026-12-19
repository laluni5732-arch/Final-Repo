using System;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Districts
{
    /// <summary>
    /// A storage box you open with Interact: the apartment's gun locker and chest, house and hotel stashes.
    /// Its contents are saved with the game (<see cref="DistrictState"/>). Houses and hotel rooms only open for
    /// their owner / guest (<see cref="facility"/>).
    /// </summary>
    public class StorageBox : CityInteractable
    {
        public string storageId;
        public string displayName = "Storage";
        public string subtitle = "";
        public int size = 40;
        public Color accent = new Color(0.35f, 0.85f, 1f);
        /// <summary>A house or hotel this box belongs to ("" = always open, e.g. the apartment).</summary>
        public string facility = "";

        /// <summary>Every StorageBox in the world (the city is DontSave, so FindObjectsByType can't see them).</summary>
        public static readonly System.Collections.Generic.List<StorageBox> All = new System.Collections.Generic.List<StorageBox>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRegistry() => All.Clear();

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);

        /// <summary>The box with this storage id (e.g. "apartment-locker"), or null.</summary>
        public static StorageBox Find(string id)
        {
            foreach (var b in All) if (b != null && b.storageId == id) return b;
            return null;
        }

        public static StorageBox Create(Transform parent, Vector3 center, Vector3 size, Quaternion rotation, string id, string name,
                                        string subtitle, int slots, Color accent, string facility = "")
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center, rotation);
            var bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = size + Vector3.one * 0.08f;
            var b = go.AddComponent<StorageBox>();
            b.storageId = id;
            b.displayName = name;
            b.subtitle = subtitle;
            b.size = slots;
            b.accent = accent;
            b.facility = facility ?? "";
            return b;
        }

        string Denied
        {
            get
            {
                if (string.IsNullOrEmpty(facility)) return null;
                var f = CityFacilities.Find(facility);
                if (f == null) return null;
                if (f.kind == FacilityKind.House) return DistrictState.OwnsHouse(facility) ? null : "Locked (not your house)";
                if (f.kind == FacilityKind.Hotel) return DistrictState.HasHotelRoom(facility) ? null : "Locked (book a room at the desk)";
                return null;
            }
        }

        public override string Prompt => Denied ?? "Open " + displayName;

        public override void Interact()
        {
            if (OverlayWindow.IsOpen || Time.frameCount - OverlayWindow.LastClosedFrame <= 1) return;
            var why = Denied;
            if (why != null) { HUDAudio.Play(HUDAudio.Deny); HUDMessages.Show(why, HUDTheme.Hot); return; }
            var c = DistrictState.Storage(storageId, displayName, size);
            StorageWindow.Show(c, displayName, subtitle, accent);
        }
    }
}
