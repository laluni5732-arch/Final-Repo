using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// Kinematic platform (e.g. an elevator car). Whoever moves it calls <see cref="MoveTo"/>; the player controller
    /// reads <see cref="Delta"/> in the same frame and moves along, so riders stay on board.
    /// </summary>
    public class CityMovingPlatform : MonoBehaviour
    {
        public Vector3 Delta { get; private set; }
        public int Frame { get; private set; } = -1;

        public void MoveTo(Vector3 position)
        {
            Delta = position - transform.position;
            Frame = Time.frameCount;
            if (Delta.sqrMagnitude > 0f)
            {
                transform.position = position;
                Physics.SyncTransforms();   // colliders follow immediately (CharacterController.Move this frame)
            }
        }

        public void ResetTracking() { Delta = Vector3.zero; Frame = -1; }
    }
}
