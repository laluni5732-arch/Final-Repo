using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// The indoor space of an enterable building. Used to switch rain off indoors and to find a room's entrance.
    /// </summary>
    public class CityInteriorVolume : MonoBehaviour
    {
        static readonly List<CityInteriorVolume> Active = new List<CityInteriorVolume>();

        [Tooltip("Room type, e.g. Hideout, NoodleBar, Arcade, Clinic, Club.")]
        public string roomType;
        [Tooltip("World-space bounds of the room.")]
        public Bounds bounds;
        [Tooltip("World position of the doorway (floor level, middle of the wall).")]
        public Vector3 doorPosition;
        [Tooltip("Direction pointing out of the building through the door.")]
        public Vector3 doorOutward;

        void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
        void OnDisable() => Active.Remove(this);

        public static IReadOnlyList<CityInteriorVolume> All => Active;

        /// <summary>The room containing <paramref name="p"/>, or null if outdoors.</summary>
        public static CityInteriorVolume Find(Vector3 p)
        {
            for (int i = 0; i < Active.Count; i++)
                if (Active[i] != null && Active[i].bounds.Contains(p)) return Active[i];
            return null;
        }

        public static bool IsInside(Vector3 p) => Find(p) != null;

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.3f, 0.8f, 0.6f);
            Gizmos.DrawWireCube(bounds.center, bounds.size);
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(doorPosition + Vector3.up, doorPosition + Vector3.up + doorOutward * 2f);
        }
    }
}
