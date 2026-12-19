using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// Marks where the player appears when Play starts. The city generator places one inside the player's
    /// hideout; you can also drop this component on any object and assign it as the generator's custom spawn point.
    /// </summary>
    public class CitySpawnPoint : MonoBehaviour
    {
        public string label = "Player Spawn";

        void OnDrawGizmos()
        {
            var p = transform.position;
            Gizmos.color = new Color(0.2f, 1f, 0.6f, 0.9f);
            Gizmos.DrawWireCube(p + Vector3.up * 0.9f, new Vector3(0.7f, 1.8f, 0.7f));
            Gizmos.DrawLine(p + Vector3.up * 1.6f, p + Vector3.up * 1.6f + transform.forward * 1.2f);
            Gizmos.DrawWireSphere(p + Vector3.up * 1.6f + transform.forward * 1.2f, 0.1f);
        }
    }
}
