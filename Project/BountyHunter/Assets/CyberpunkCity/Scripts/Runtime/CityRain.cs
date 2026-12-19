using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>Keeps the rain particle volume centred above the active camera.</summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class CityRain : MonoBehaviour
    {
        public float heightAboveCamera = 30f;
        [Tooltip("Drops per second at full density (Options > Graphics > Rain scales it).")]
        public float baseRate = 6000f;
        Camera _cam;
        ParticleSystemRenderer _renderer;
        ParticleSystem _ps;
        int _graphicsVersion = -1;

        static readonly System.Collections.Generic.List<CityRain> _all = new System.Collections.Generic.List<CityRain>();
        /// <summary>Every rain emitter (the city is generated DontSave, so FindObjectsByType can't see them).</summary>
        public static System.Collections.Generic.IReadOnlyList<CityRain> All => _all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _all.Clear();

        void OnEnable() { if (!_all.Contains(this)) _all.Add(this); }
        void OnDisable() => _all.Remove(this);

        void LateUpdate()
        {
            if (_graphicsVersion != CityGraphics.Version)
            {
                _graphicsVersion = CityGraphics.Version;
                if (_ps == null) _ps = GetComponent<ParticleSystem>();
                var em = _ps.emission;
                em.rateOverTime = baseRate * Mathf.Clamp01(CityGraphics.RainDensity);
                if (CityGraphics.RainDensity <= 0f && _ps.particleCount > 0) _ps.Clear();
            }
            if (_cam == null || !_cam.isActiveAndEnabled) _cam = Camera.main;
            if (_cam == null) return;
            var camPos = _cam.transform.position;
            transform.position = camPos + Vector3.up * heightAboveCamera;
            // No rain falling through the ceiling when the camera is indoors.
            if (_renderer == null) _renderer = GetComponent<ParticleSystemRenderer>();
            bool indoors = CityInteriorVolume.IsInside(camPos);
            if (_renderer.enabled == indoors) _renderer.enabled = !indoors;
        }

        /// <summary>Creates a configured rain emitter (simulated in world space so it streaks correctly).</summary>
        public static GameObject Create(Transform parent, Material material, float intensity)
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.up * 30f; // follows the camera at runtime (LateUpdate)
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.duration = 5f;
            main.startLifetime = 1.4f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(38f, 48f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.05f); // streak width; length comes from velocity
            main.startColor = new Color(0.7f, 0.8f, 1f, 0.5f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 20000;
            main.gravityModifier = 0.4f;

            var emission = ps.emission;
            emission.rateOverTime = 6000f * intensity;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(90f, 90f, 1f);       // thin slab: local Z becomes world Y after the rotation
            shape.rotation = new Vector3(90f, 0f, 0f);     // emit downwards (box emits along its local +Z)

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.03f;
            r.lengthScale = 2f;
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            go.AddComponent<CityRain>().baseRate = 6000f * intensity;
            ps.Play();
            return go;
        }
    }
}
