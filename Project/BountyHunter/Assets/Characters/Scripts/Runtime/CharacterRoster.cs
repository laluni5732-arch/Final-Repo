using System.Collections.Generic;
using UnityEngine;

namespace Characters
{
    /// <summary>
    /// Every playable character: each <see cref="CharacterDefinition"/> in a <c>Resources/Characters</c> folder, in
    /// <see cref="CharacterDefinition.order"/>. Nothing to register: add an asset and it's on the select screen.
    /// </summary>
    public static class CharacterRoster
    {
        public const string ResourcesFolder = "Characters";
        static List<CharacterDefinition> _all, _selectable;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _all = null; _selectable = null; }

        /// <summary>All characters, including hidden ones.</summary>
        public static IReadOnlyList<CharacterDefinition> All
        {
            get
            {
                if (_all == null)
                {
                    _all = new List<CharacterDefinition>(Resources.LoadAll<CharacterDefinition>(ResourcesFolder));
                    _all.Sort((a, b) => a.order != b.order ? a.order.CompareTo(b.order) : string.CompareOrdinal(a.displayName, b.displayName));
                }
                return _all;
            }
        }

        /// <summary>Characters shown on the select screen.</summary>
        public static IReadOnlyList<CharacterDefinition> Selectable
        {
            get
            {
                if (_selectable == null)
                {
                    _selectable = new List<CharacterDefinition>();
                    foreach (var c in All) if (c.selectable) _selectable.Add(c);
                }
                return _selectable;
            }
        }

        /// <summary>The first selectable character (used when a save has none, e.g. older saves).</summary>
        public static CharacterDefinition Default => Selectable.Count > 0 ? Selectable[0] : All.Count > 0 ? All[0] : null;

        public static CharacterDefinition Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var c in All) if (c.Id == id) return c;
            return null;
        }

        /// <summary>The character with this id, or the default one.</summary>
        public static CharacterDefinition Resolve(string id) => Find(id) ?? Default;
    }
}
