using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity
{
    /// <summary>
    /// A realtime reflection probe that follows the active camera and re-renders (time-sliced) when the camera has
    /// moved, so wet streets, glass and polished floors reflect their real surroundings.
    /// Each re-render draws the city six times (once per cube face), so its quality follows Options ▸ Graphics ▸
    /// Reflections (<see cref="CityGraphics.Reflections"/>): off (the fixed night-sky reflection), low (small, near,
    /// rarely refreshed) or high.
    /// </summary>
    [RequireComponent(typeof(ReflectionProbe))]
    public class CityReflectionFollower : MonoBehaviour
    {
        public float moveThreshold = 3f;
        public float minInterval = 0.75f;
        public float maxInterval = 4f;

        /// <summary>Above this camera speed (m/s, driving) the probe waits: a re-render is a burst of draws over a few
        /// frames, and while driving one fell due every couple of seconds, a steady stutter.</summary>
        public float maxRenderSpeed = 9f;

        ReflectionProbe _probe;
        Vector3 _lastPos = new Vector3(1e6f, 0, 0);
        Vector3 _prevFramePos;
        float _speed;
        float _lastTime = -100f;
        int _renderId = -1;
        int _quality = -1;

        void Awake()
        {
            _probe = GetComponent<ReflectionProbe>();
            _probe.mode = ReflectionProbeMode.Realtime;
            _probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            _probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            _probe.resolution = 128;
            _probe.hdr = true;
            _probe.size = new Vector3(180f, 90f, 180f);
            _probe.boxProjection = false;
            _probe.importance = 1;
            // The probe sits in the camera, so anything nearer than this is you: your gun, your hands, the flashlight
            // shining on them from a few centimetres away. Rendered into the cubemap, those blew every reflection in
            // view up into a white flash. Nothing within arm's reach belongs in a reflection of the street.
            _probe.nearClipPlane = 1.2f;
            _probe.farClipPlane = 450f;
            _probe.intensity = 1f;
            _probe.blendDistance = 2f;
        }

        void ApplyQuality()
        {
            _quality = Mathf.Clamp(CityGraphics.Reflections, 0, 2);
            _probe.enabled = _quality > 0;
            if (_quality == 1)
            {
                _probe.resolution = 64;
                _probe.farClipPlane = 160f;
                moveThreshold = 14f; minInterval = 3f; maxInterval = 20f;
            }
            else if (_quality == 2)
            {
                _probe.resolution = 128;
                _probe.farClipPlane = 320f;
                moveThreshold = 6f; minInterval = 1.5f; maxInterval = 8f;
            }
            _lastTime = -100f;   // re-render soon with the new settings
        }

        void LateUpdate()
        {
            if (_quality != Mathf.Clamp(CityGraphics.Reflections, 0, 2)) ApplyQuality();
            if (_quality == 0) return;
            var cam = Camera.main;
            if (cam == null) return;
            var p = cam.transform.position;
            float dt = Mathf.Max(Time.unscaledDeltaTime, 1e-4f);
            _speed = Mathf.Lerp(_speed, Mathf.Min((p - _prevFramePos).magnitude / dt, 200f), Mathf.Clamp01(dt * 4f));
            _prevFramePos = p;
            bool finished = _renderId < 0 || _probe.IsFinishedRendering(_renderId);
            // The probe stays where it was rendered while it renders (moving it mid-render mixed faces from two places).
            if (finished) transform.position = p;
            float since = Time.unscaledTime - _lastTime;
            bool moved = (p - _lastPos).sqrMagnitude > moveThreshold * moveThreshold;
            bool first = _renderId < 0;
            if (finished && since > minInterval && (moved || since > maxInterval) && (first || _speed < maxRenderSpeed))
            {
                _renderId = _probe.RenderProbe();
                _lastPos = p;
                _lastTime = Time.unscaledTime;
            }
        }
    }
}
