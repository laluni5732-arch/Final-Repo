using UnityEngine;

namespace GameHUD
{
    /// <summary>
    /// Optional settings on the root of a custom item model (<see cref="ItemDefinition.model"/>). The hands and key
    /// points come from marker children: "RightHand", "LeftHand", "MagGrip" (add <see cref="ItemGripMarker"/> to tune
    /// a hand), "Muzzle", "Stock" (the butt against the shoulder), "Sight" (a point on the sight line) or
    /// "OpticMount" (where the weapon's red dot / holo / scope goes).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ItemModelInfo : MonoBehaviour
    {
        [Tooltip("Aiming down sights: distance from the eye to the \"Sight\" marker (metres).")]
        public float sightRelief = 0.2f;
    }
}
