using System.Collections.Generic;
using UnityEngine;

namespace GameHUD
{
    public enum MinimapIcon { Dot, Diamond, Square, Ring, Arrow, Car, Pin }

    /// <summary>What a marker is, for the city map's legend (filters and "find the next one").</summary>
    public enum MapCategory { Other, Home, Shop, Dealership, Garage, MyCars, Bounty, Waypoint, Police, Hospital, Hotel, Casino, Property, Quest, Taxi, Hsc, Mechanic }

    /// <summary>
    /// Shows this object on the <see cref="Minimap"/>. Add it to shops, objectives, NPCs, loot, anything:
    /// pick an icon shape and colour, and optionally a glyph ("$", "H", "!") printed on the icon.
    /// Markers with <see cref="clampToEdge"/> stay pinned to the rim of the minimap when they are out of range,
    /// so the player always knows which way to go.
    /// From code: <c>MinimapMarker.Add(gameObject, MinimapIcon.Dot, Color.yellow, "$")</c>.
    /// </summary>
    [DisallowMultipleComponent]
    public class MinimapMarker : MonoBehaviour
    {
        public MinimapIcon icon = MinimapIcon.Dot;
        public Color color = new Color(1f, 0.74f, 0.22f);
        [Tooltip("Optional letter or symbol drawn on the icon, e.g. \"$\" for a shop.")]
        public string glyph = "";
        [Tooltip("What this is (for your own reference / future map screens).")]
        public string label = "";
        [Range(8f, 48f), Tooltip("Icon size on the minimap, in pixels at 1080p.")]
        public float size = 20f;
        [Tooltip("Keep showing on the rim of the minimap when it is out of range (objectives, tracked targets).")]
        public bool clampToEdge;
        [Tooltip("Turn the icon with this object's heading (vehicles, NPCs).")]
        public bool rotateWithObject;
        [Min(0f), Tooltip("Hide when farther than this from the player, in metres (0 = no limit).")]
        public float maxDistance;
        [Tooltip("Higher draws on top.")]
        public int priority;
        [Tooltip("Which group of the city map's legend it belongs to.")]
        public MapCategory category = MapCategory.Other;
        [Tooltip("Hide it on the small minimap (the full city map still shows it).")]
        public bool mapOnly;

        /// <summary>The palette role this marker's colour follows (changed in Options ▸ Accessibility), or -1.</summary>
        [System.NonSerialized] public int colorRoleIndex = -1;

        /// <summary>Colours the marker with a palette role, and keeps following it when the player changes it.</summary>
        public MinimapMarker WithRole(HudColor role)
        {
            colorRoleIndex = (int)role;
            color = GameColors.Get(role);
            return this;
        }

        public void RefreshRoleColor()
        {
            if (colorRoleIndex >= 0) color = GameColors.Get((HudColor)colorRoleIndex);
        }

        static readonly List<MinimapMarker> _all = new List<MinimapMarker>();

        /// <summary>Every enabled marker.</summary>
        public static IReadOnlyList<MinimapMarker> All => _all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _all.Clear();   // domain reload is off in this project

        void OnEnable() { if (!_all.Contains(this)) _all.Add(this); }
        void OnDisable() => _all.Remove(this);

        /// <summary>Adds (or reconfigures) a marker on <paramref name="go"/>.</summary>
        public static MinimapMarker Add(GameObject go, MinimapIcon icon, Color color, string glyph = "", string label = "",
                                        bool clampToEdge = false, float size = 20f, int priority = 0)
        {
            var m = go.GetComponent<MinimapMarker>();
            if (m == null) m = go.AddComponent<MinimapMarker>();
            m.icon = icon;
            m.color = color;
            m.glyph = glyph ?? "";
            m.label = label ?? "";
            m.clampToEdge = clampToEdge;
            m.size = size;
            m.priority = priority;
            return m;
        }
    }
}
