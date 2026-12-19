using System;
using UnityEngine;

namespace GameHUD
{
    /// <summary>Anything can post a short toast ("Inventory full", "+ Med Stim"); the PlayerHUD shows it above the crosshair.</summary>
    public static class HUDMessages
    {
        public static event Action<string, Color> Posted;

        public static void Show(string message) => Show(message, HUDTheme.TextMain);

        public static void Show(string message, Color color) => Posted?.Invoke(message, color);
    }

    /// <summary>Anything that can be shot or hit: the player, your enemies.</summary>
    public interface IDamageable
    {
        bool IsAlive { get; }
        void TakeDamage(float amount, Vector3 point, Vector3 direction);
    }
}
