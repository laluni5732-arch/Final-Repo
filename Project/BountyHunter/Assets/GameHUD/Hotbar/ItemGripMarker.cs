using UnityEngine;

namespace GameHUD
{
    /// <summary>
    /// Optional, on a hand marker of a custom item model ("RightHand", "LeftHand", "MagGrip"): how that hand holds
    /// it. Without it the built-in grip of the item's icon shape is used for the finger curl and grip type.
    /// Rod: the fist closes round a handle (the marker's green Y arrow runs along the handle towards the thumb).
    /// Palm: the palm lies flat on a surface (green Y arrow = wrist → fingers). The blue Z arrow points the way the
    /// back of the hand faces.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ItemGripMarker : MonoBehaviour
    {
        public GripKind kind = GripKind.Rod;
        [Range(0f, 1f), Tooltip("Finger curl: 0 open, 1 fist.")] public float fingers = 0.92f;
        [Range(-1f, 1f), Tooltip("Index (trigger) finger curl; -1 = same as the fingers.")] public float index = -1f;
        [Range(0f, 1f), Tooltip("Thumb wrap.")] public float thumb = 0.8f;
    }
}
