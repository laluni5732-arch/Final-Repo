using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>Rotates (spin) or sweeps (searchlight) a transform.</summary>
    public class CitySpinner : MonoBehaviour
    {
        public enum Mode { Spin, Sweep }
        public Mode mode = Mode.Spin;
        [Tooltip("Spin: degrees per second around the local axis.")]
        public Vector3 spinAxis = Vector3.up;
        public float spinSpeed = 20f;
        [Tooltip("Sweep: yaw range in degrees, pitch range in degrees, speed.")]
        public float sweepYaw = 60f;
        public float sweepPitch = 15f;
        public float sweepSpeed = 0.3f;
        public float phase;

        Quaternion _baseRotation;

        void Start() => _baseRotation = transform.localRotation;

        void Update()
        {
            if (mode == Mode.Spin)
            {
                transform.Rotate(spinAxis, spinSpeed * Time.deltaTime, Space.Self);
                return;
            }
            float t = Time.time * sweepSpeed + phase;
            float yaw = Mathf.Sin(t) * sweepYaw;
            float pitch = Mathf.Sin(t * 0.73f + 1.3f) * sweepPitch;
            transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * _baseRotation * Quaternion.Euler(pitch, 0f, 0f);
        }
    }
}
