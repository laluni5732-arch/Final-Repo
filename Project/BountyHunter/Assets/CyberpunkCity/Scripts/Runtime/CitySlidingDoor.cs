using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>Automatic sci-fi double door: the two panels slide into the wall when anyone (you or a co-op friend) comes close.</summary>
    public class CitySlidingDoor : MonoBehaviour
    {
        public Transform leftPanel;
        public Transform rightPanel;
        [Tooltip("How far each panel slides (metres).")]
        public float slideDistance = 1.1f;
        public float triggerRadius = 3.2f;
        public float speed = 2.5f;
        /// <summary>Locked doors (a house, a hotel room): stays shut unless this says the local player may go in.</summary>
        public System.Func<bool> allowOpen;

        Vector3 _leftClosed, _rightClosed;
        float _t;

        public float OpenAmount => _t;

        void Start()
        {
            if (leftPanel != null) _leftClosed = leftPanel.localPosition;
            if (rightPanel != null) _rightClosed = rightPanel.localPosition;
        }

        void Update()
        {
            bool open = CityNet.AnyoneNear(transform.position, triggerRadius);
            if (!open && CityPlayerController.Active == null && Camera.main != null)
            {
                // Fly-camera overview: open for the camera.
                var d = Camera.main.transform.position - transform.position;
                d.y *= 0.5f;
                open = d.sqrMagnitude < triggerRadius * triggerRadius;
            }
            if (open && allowOpen != null && !allowOpen()) open = false;
            _t = Mathf.MoveTowards(_t, open ? 1f : 0f, Time.deltaTime * speed);
            float e = Mathf.SmoothStep(0f, 1f, _t);
            if (leftPanel != null) leftPanel.localPosition = _leftClosed + Vector3.left * (slideDistance * e);
            if (rightPanel != null) rightPanel.localPosition = _rightClosed + Vector3.right * (slideDistance * e);
        }
    }
}
