using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CyberpunkCity
{
    /// <summary>
    /// Captures a room's reflections once its lights exist: renders a cubemap from the probe position and assigns
    /// it as the probe's custom texture (deterministic and cheap: the room never changes).
    /// </summary>
    [RequireComponent(typeof(ReflectionProbe))]
    public class CityProbeRefresher : MonoBehaviour
    {
        RenderTexture _cube;

        IEnumerator Start()
        {
            yield return null;   // all lights and objects of the city exist now
            Capture();
        }

        public void Capture()
        {
            var probe = GetComponent<ReflectionProbe>();
            if (_cube == null)
            {
                _cube = new RenderTexture(probe.resolution, probe.resolution, 24, RenderTextureFormat.ARGBHalf)
                {
                    dimension = TextureDimension.Cube, useMipMap = true, autoGenerateMips = true, name = name + " Cubemap"
                };
                _cube.Create();
            }
            var go = new GameObject("Probe Capture Camera");
            var cam = go.AddComponent<Camera>();
            cam.enabled = false;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 600f;
            cam.allowHDR = true;
            cam.clearFlags = CameraClearFlags.Skybox;
            go.GetComponent<Camera>().GetUniversalAdditionalCameraData().renderPostProcessing = false;
            go.transform.position = transform.position + probe.center;
            cam.RenderToCubemap(_cube, 63);
            probe.mode = ReflectionProbeMode.Custom;
            probe.customBakedTexture = _cube;
            Destroy(go);
        }

        void OnDestroy()
        {
            if (_cube != null) { _cube.Release(); Destroy(_cube); }
        }
    }
}
