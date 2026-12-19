using CyberpunkCity;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Vehicles
{
    /// <summary>
    /// A live render of one car slowly turning in a small hidden studio (far below the city on its own layer).
    /// The dealership window shows it; dispose when done.
    /// </summary>
    public sealed class CarPreview : System.IDisposable
    {
        public const int Layer = 29;
        static readonly Vector3 Origin = new Vector3(0f, -8000f, 0f);

        public RenderTexture Texture { get; private set; }
        public float Yaw = 215f;

        readonly GameObject _root;
        readonly Camera _cam;
        GameObject _car;
        CityCarFactory.Kind _kind;
        Material _paint, _rim, _glass;
        GlowKit _glow;
        Material _floorMat;

        public CarPreview(int width, int height)
        {
            _root = new GameObject("Car Preview Studio") { hideFlags = HideFlags.DontSave };
            _root.transform.position = Origin;
            Texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Car Preview", hideFlags = HideFlags.DontSave };
            Texture.Create();

            var camGo = new GameObject("Preview Camera");
            camGo.transform.SetParent(_root.transform, false);
            _cam = camGo.AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.02f, 0.03f, 0.05f, 1f);
            _cam.cullingMask = 1 << Layer;
            _cam.nearClipPlane = 0.1f;
            _cam.farClipPlane = 60f;
            _cam.fieldOfView = 26f;
            _cam.allowHDR = false;
            _cam.allowMSAA = true;
            _cam.targetTexture = Texture;
            _cam.aspect = width / (float)height;
            var data = _cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            data.renderShadows = false;
            camGo.transform.localPosition = new Vector3(0f, 1.9f, -11f);
            camGo.transform.LookAt(Origin + new Vector3(0f, 0.6f, 0f));

            Light(new Vector3(3.5f, 4f, -4f), new Color(1f, 0.97f, 0.92f), 30f, 16f);    // key
            Light(new Vector3(-4f, 3f, -2f), new Color(0.45f, 0.8f, 1f), 18f, 14f);      // cyan fill
            Light(new Vector3(0.5f, 3.5f, 4.5f), new Color(1f, 0.35f, 0.6f), 22f, 14f);  // magenta rim
            Light(new Vector3(0f, 6f, 0f), new Color(0.9f, 0.92f, 1f), 14f, 12f);        // top

            // A glossy round floor under the car.
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "Floor";
            Object.Destroy(floor.GetComponent<Collider>());
            floor.transform.SetParent(_root.transform, false);
            floor.transform.localPosition = new Vector3(0f, -0.02f, 0f);
            floor.transform.localScale = new Vector3(7f, 0.02f, 7f);
            var lit = Shader.Find(CityMaterialLibrary.LitShader);
            _floorMat = new Material(lit) { hideFlags = HideFlags.DontSave };
            _floorMat.SetColor("_BaseColor", new Color(0.018f, 0.02f, 0.026f));
            _floorMat.SetFloat("_Metallic", 0.2f);
            _floorMat.SetFloat("_Smoothness", 0.6f);
            floor.GetComponent<Renderer>().sharedMaterial = _floorMat;
            floor.layer = Layer;

            // Nothing else should see the studio.
            foreach (var c in Camera.allCameras) if (c != _cam) c.cullingMask &= ~(1 << Layer);
        }

        void Light(Vector3 local, Color c, float intensity, float range)
        {
            var go = new GameObject("Studio Light");
            go.transform.SetParent(_root.transform, false);
            go.transform.localPosition = local;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            l.cullingMask = 1 << Layer;
        }

        /// <summary>Shows a car model in a paint.</summary>
        public void Show(CityCarFactory.Kind kind, Material paint) => Show(kind, paint, null, null, null);

        /// <summary>Shows a car with mechanic work: rims, window glass, underglow (nulls = factory).</summary>
        public void Show(CityCarFactory.Kind kind, Material paint, Material rim, Material glass, GlowKit glow)
        {
            if (_car != null && kind == _kind && paint == _paint && rim == _rim && glass == _glass && glow == _glow) return;
            _kind = kind;
            _paint = paint;
            _rim = rim;
            _glass = glass;
            _glow = glow;
            if (_car != null) Object.Destroy(_car);
            _car = CarDisplay.Build(_root.transform, kind, paint, false, "Preview Car", rim, glass);
            CarDisplay.SetLayer(_car, Layer);
            CarUnderglow.Set(_car, CityCarFactory.Get(kind), glow, Layer);
            foreach (var r in _car.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Frame the car: longer cars sit a little further away.
            var m = CityCarFactory.Get(kind);
            float len = m != null ? m.length : 4.6f;
            _cam.transform.localPosition = new Vector3(0f, 1.45f + len * 0.06f, -(len * 1.45f + 1.0f));
            _cam.transform.LookAt(_root.transform.position + new Vector3(0f, (m != null ? m.height : 1.5f) * 0.4f, 0f));
            Update(0f, 0f);
        }

        public void Update(float spin, float drag)
        {
            Yaw += spin * Time.unscaledDeltaTime + drag;
            if (_car != null) _car.transform.localRotation = Quaternion.Euler(0f, Yaw, 0f);
        }

        public void Dispose()
        {
            if (_cam != null) _cam.targetTexture = null;
            if (_root != null) Object.Destroy(_root);
            if (_floorMat != null) Object.Destroy(_floorMat);
            if (Texture != null) { Texture.Release(); Object.Destroy(Texture); }
            Texture = null;
        }
    }
}
