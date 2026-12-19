using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CyberpunkCity.EditorTools
{
    /// <summary>
    /// Renders preview shots of the city from a few vantage points.
    /// Also usable headless:  Unity -batchmode -projectPath . -executeMethod CyberpunkCity.EditorTools.CyberpunkCityCapture.BuildSceneAndCapture -quit
    /// </summary>
    public static class CyberpunkCityCapture
    {
        const string DefaultFolder = "Screenshots";

        [MenuItem("Tools/Cyberpunk City/Capture Preview Shots", priority = 40)]
        static void CaptureMenu()
        {
            string dir = CaptureViews(DefaultFolder);
            if (dir != null) EditorUtility.RevealInFinder(dir);
        }

        /// <summary>Batch-mode entry point: builds the demo scene, then captures shots.</summary>
        public static void BuildSceneAndCapture()
        {
            var t = System.Diagnostics.Stopwatch.StartNew();
            CyberpunkCityMenu.CreateCityScene();
            Debug.Log($"[CyberpunkCity] Scene built in {t.ElapsedMilliseconds} ms");

            string dir = Environment.GetEnvironmentVariable("CITY_SHOT_DIR");
            CaptureViews(string.IsNullOrEmpty(dir) ? DefaultFolder : dir);
        }

        /// <summary>Batch-mode entry point: opens the existing city scene (without saving it), then captures shots.</summary>
        public static void OpenSceneAndCapture()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(CyberpunkCityMenu.ScenePath);
            var gen = UnityEngine.Object.FindAnyObjectByType<CyberpunkCityGenerator>();
            if (gen != null)
            {
                gen.library = CyberpunkCityMenu.EnsureLibrary(gen.seed);
                gen.Generate();
            }
            string dir = Environment.GetEnvironmentVariable("CITY_SHOT_DIR");
            CaptureViews(string.IsNullOrEmpty(dir) ? DefaultFolder : dir);
        }

        public static string CaptureViews(string dir)
        {
            var gen = UnityEngine.Object.FindAnyObjectByType<CyberpunkCityGenerator>();
            var cam = Camera.main;
            if (gen == null || cam == null)
            {
                Debug.LogError("[CyberpunkCity] Need a CyberpunkCityGenerator and a Main Camera in the open scene.");
                return null;
            }
            Directory.CreateDirectory(dir);
            var root = gen.GeneratedRoot;
            if (root != null)
            {
                foreach (var ps in root.GetComponentsInChildren<ParticleSystem>()) ps.Simulate(2f, true, true);
                Debug.Log($"[CyberpunkCity] buildings={root.Find("Buildings")?.childCount} vehicles={root.Find("Traffic")?.childCount} lights={root.Find("Lights")?.childCount} " +
                          $"interiors={root.GetComponentsInChildren<CityInteriorVolume>(true).Length} spawn={(gen.SpawnPoint != null ? gen.SpawnPoint.transform.position.ToString() : "none")}");
            }

            float pitch = gen.blockSize + 2f * gen.sidewalkWidth + gen.roadWidth;
            float r = gen.CityHalfExtent;
            float H = gen.maxHeight;
            var views = new (string name, Vector3 pos, Vector3 target)[]
            {
                ("1_aerial", new Vector3(r * 0.8f, H * 0.6f, -r * 0.8f), new Vector3(0, H * 0.25f, 0)),
                ("2_street", new Vector3(pitch + 3f, 1.8f, -r * 0.55f), new Vector3(pitch + 1f, 9f, 0f)),
                ("3_canyon", new Vector3(-6f, 42f, -r * 0.85f), new Vector3(4f, 28f, r * 0.2f)),
                ("4_overview", new Vector3(-r * 0.3f, H * 2.0f, -r * 1.45f), new Vector3(0, 0, -r * 0.1f)),
                ("5_crossing", new Vector3(-pitch * 2f + 10f, 6f, pitch * 0.5f + 18f), new Vector3(-pitch * 2f - 30f, 16f, -pitch * 0.5f)),
            };

            // Interior shots: the apartment tower (spawn, elevator, lobby) and one view into each kind of shop.
            var interiorViews = new System.Collections.Generic.List<(string name, Vector3 pos, Vector3 target)>();
            if (gen.SpawnPoint != null)
            {
                var sp = gen.SpawnPoint.transform;
                var eye = sp.position + Vector3.up * 1.65f;
                interiorViews.Add(("6_apartment_window", eye - sp.forward * 0.3f, eye + sp.forward * 6f + Vector3.down * 0.4f));
                interiorViews.Add(("7_apartment_room", eye + sp.forward * 2.2f + sp.right * 1.5f, eye - sp.forward * 4f - sp.right * 3.5f + Vector3.down * 0.9f));
            }
            var elev = gen.Elevator;
            if (elev != null)
            {
                var car = elev.car.position;
                int apt = Mathf.Clamp(gen.apartmentFloor - 1, 0, elev.StopCount - 1);
                float ay = elev.stopHeights[apt] + 1.65f;
                interiorViews.Add(("8_landing", new Vector3(car.x - 0.9f, ay, car.z - 4.6f), new Vector3(car.x + 0.2f, ay - 0.2f, car.z - 1.5f)));
                interiorViews.Add(("8_elevator_car", car + new Vector3(-0.7f, 1.6f, 0.7f), car + new Vector3(1.1f, 1.2f, -0.6f)));
                float ly = elev.stopHeights[0] + 1.7f;
                interiorViews.Add(("8_lobby", new Vector3(car.x + 3.5f, ly, car.z - 14.2f), new Vector3(car.x - 1f, ly + 0.5f, car.z - 2f)));
                interiorViews.Add(("8_tower_street", new Vector3(car.x + 14f, elev.stopHeights[0] + 1.8f, car.z - 34f), new Vector3(car.x, elev.stopHeights[0] + 22f, car.z - 12f)));
            }
            if (root != null)
            {
                var seen = new System.Collections.Generic.HashSet<string>();
                foreach (var vol in root.GetComponentsInChildren<CityInteriorVolume>(true))
                {
                    string kind = vol.roomType;
                    if (kind != "NoodleBar" && kind != "Arcade" && kind != "Club" && kind != "Clinic") continue;
                    if (seen.Add(kind))
                        interiorViews.Add(("9_" + kind.ToLowerInvariant(), vol.doorPosition - vol.doorOutward * 0.6f + Vector3.up * 1.7f,
                            vol.bounds.center + Vector3.down * 1.2f));
                }
            }

            var oldPos = cam.transform.position;
            var oldRot = cam.transform.rotation;
            float oldFov = cam.fieldOfView, oldNear = cam.nearClipPlane;
            bool oldAsync = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            try
            {
                foreach (var v in views)
                {
                    cam.transform.position = v.pos;
                    cam.transform.LookAt(v.target);
                    string path = Path.Combine(dir, v.name + ".png");
                    Render(cam, 1600, 900, path);
                    Debug.Log("[CyberpunkCity] Saved " + Path.GetFullPath(path));
                }
                cam.fieldOfView = 75f;
                cam.nearClipPlane = 0.08f;
                foreach (var v in interiorViews)
                {
                    cam.transform.position = v.pos;
                    cam.transform.LookAt(v.target);
                    string path = Path.Combine(dir, v.name + ".png");
                    Render(cam, 1600, 900, path);
                    Debug.Log("[CyberpunkCity] Saved " + Path.GetFullPath(path));
                }
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = oldAsync;
                cam.transform.SetPositionAndRotation(oldPos, oldRot);
                cam.fieldOfView = oldFov;
                cam.nearClipPlane = oldNear;
            }
            return dir;
        }

        static void Render(Camera cam, int w, int h, string path)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            // Render through the pipeline's standard request so the full URP frame (incl. post-processing) is produced.
            var request = new UnityEngine.Rendering.RenderPipeline.StandardRequest();
            if (UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(cam, request))
            {
                request.destination = rt;
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(cam, request); // warm-up (shaders, volumes)
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(cam, request);
            }
            else
            {
                cam.targetTexture = rt;
                cam.Render();
                cam.Render();
            }
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }
    }
}
