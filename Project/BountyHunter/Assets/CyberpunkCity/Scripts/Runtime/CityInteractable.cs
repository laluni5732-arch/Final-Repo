using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>Anything the player can use by looking at it and pressing E (or clicking).</summary>
    public abstract class CityInteractable : MonoBehaviour
    {
        public abstract string Prompt { get; }
        public abstract void Interact();
    }
}
