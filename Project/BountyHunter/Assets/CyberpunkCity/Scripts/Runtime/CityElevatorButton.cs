using GameHUD;
using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// A push button of an elevator: floor buttons in the car, up/down call buttons at each landing, door open/close.
    /// Readable from a normal standing distance (not only when aimed at): a lit button glows bright (HDR, so bloom
    /// haloes it), shows a soft glow disc around itself and washes the panel with a small light; pressing it pushes
    /// it in, beeps in the world and says what happened on the HUD ("Going to floor 12", "Elevator called").
    /// A call stays lit until the car arrives (the elevator's call state drives the light).
    /// </summary>
    public class CityElevatorButton : CityInteractable
    {
        public enum Kind { CarCall, HallUp, HallDown, Open, Close }

        public CityElevator elevator;
        public Kind kind;
        public int stop;
        public string label;
        public Renderer lamp;
        public Material offMaterial, onMaterial;
        /// <summary>Soft additive glow disc in front of the button, shown while it's lit.</summary>
        public Renderer halo;

        /// <summary>How long a press keeps the button lit and pushed in (door buttons, a call to the floor the car is at).</summary>
        public const float PressTime = 0.6f;
        const float PushDepth = 0.012f;

        bool _lit, _moved;
        float _press;
        Vector3 _rest, _restScale;
        Light _wash;
        float _haloT;

        /// <summary>Lit right now (for tests and the HUD).</summary>
        public bool IsLit => _lit;
        /// <summary>The panel light a lit button switches on (null until first lit).</summary>
        public Light Wash => _wash;

        void Awake()
        {
            _rest = transform.localPosition;
            _restScale = transform.localScale;
            if (halo != null) halo.enabled = false;
        }

        public override string Prompt => kind switch
        {
            Kind.CarCall => "Floor " + label,
            Kind.HallUp => "Call elevator (up)",
            Kind.HallDown => "Call elevator (down)",
            Kind.Open => "Open doors",
            _ => "Close doors",
        };

        public override void Interact()
        {
            if (elevator == null) return;
            // What to tell the player is decided from the state before the press (the car may react right away).
            string toast = Toast();
            _press = PressTime;
            // Goes through the elevator so co-op guests' presses reach the host (one shared elevator).
            elevator.Press(kind, stop);
            PlayBeep(transform.position);
            if (!string.IsNullOrEmpty(toast)) HUDMessages.Show(toast, HUDTheme.Accent);
            RefreshLight(elevator);
        }

        /// <summary>"Going to floor 12" / "Elevator called" / "Doors opening" for the press about to happen.</summary>
        string Toast()
        {
            var e = elevator;
            bool here = e.CurrentStop == stop && e.CurrentState != CityElevator.State.Moving;
            switch (kind)
            {
                case Kind.CarCall:
                    if (here) return "Doors opening";
                    return "Going to " + e.FloorPhrase(stop);
                case Kind.HallUp:
                case Kind.HallDown:
                    if (here) return "Elevator's here: doors opening";
                    return "Elevator called (" + (kind == Kind.HallUp ? "going up" : "going down") + "). It's at " + e.FloorPhrase(e.CurrentStop) + " now";
                case Kind.Open: return "Holding the doors open";
                default: return "Closing the doors";
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (_press > 0f) _press -= dt;
            if (_press > 0f || _moved)
            {
                // Pushed in along the button's local -Z (into the panel) for the first part of the press, then back out.
                float k = _press > PressTime - 0.22f ? 1f : Mathf.Clamp01(_press / (PressTime - 0.22f) * 3f);
                transform.localPosition = _rest + transform.localRotation * Vector3.forward * (PushDepth * k);
                // A quick pulse so the press reads from a few metres away.
                float pulse = _press > 0f ? 1f + 0.12f * Mathf.Sin(Mathf.Clamp01(1f - _press / PressTime) * Mathf.PI) : 1f;
                transform.localScale = _restScale * pulse;
                _moved = _press > 0f;
            }
            if (_lit && halo != null)
            {
                // A gentle breathing glow so a waiting call catches the eye.
                _haloT += dt;
                float s = 1f + 0.08f * Mathf.Sin(_haloT * 4f);
                halo.transform.localScale = Vector3.one * s;
            }
        }

        public void RefreshLight(CityElevator e)
        {
            bool lit = kind switch
            {
                Kind.CarCall => e.IsCarCallLit(stop),
                Kind.HallUp => e.IsHallLit(stop, 1),
                Kind.HallDown => e.IsHallLit(stop, -1),
                _ => false,
            } || _press > 0f;
            if (lit == _lit) return;
            _lit = lit;
            if (lamp != null) lamp.sharedMaterial = lit ? onMaterial : offMaterial;
            if (halo != null) { halo.enabled = lit; _haloT = 0f; }
            if (lit && _wash == null) _wash = MakeWash();
            if (_wash != null) _wash.enabled = lit;
        }

        /// <summary>A small warm light just in front of the button: the panel and wall around it light up when it's on.</summary>
        Light MakeWash()
        {
            var go = new GameObject("Button Glow");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, -0.06f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = LitColor;
            l.intensity = 0.9f;
            l.range = 0.75f;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
            return l;
        }

        // ================================================================== shared look

        /// <summary>The lit colour (warm amber).</summary>
        public static readonly Color LitColor = new Color(1f, 0.62f, 0.18f);

        static Material _litMat, _offMat, _haloMat;
        static Mesh _haloMesh;
        static Texture2D _haloTex;
        static AudioClip _beep;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _litMat = _offMat = _haloMat = null; _haloMesh = null; _haloTex = null; _beep = null; }

        /// <summary>Lit button face: bright HDR amber (well above the bloom threshold, so it glows from across a lobby).</summary>
        public static Material LitMaterial
        {
            get
            {
                if (_litMat != null) return _litMat;
                var m = new Material(Shader.Find(CityMaterialLibrary.LitShader)) { name = "Elevator Button (lit)", hideFlags = HideFlags.DontSave };
                m.SetColor("_BaseColor", new Color(1f, 0.85f, 0.6f));
                m.SetFloat("_Smoothness", 0.6f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", LitColor * 9f);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                return _litMat = m;
            }
        }

        /// <summary>Unlit button face: pale frosted plastic with a faint glow, so the buttons are easy to find in a dim car.</summary>
        public static Material OffMaterial
        {
            get
            {
                if (_offMat != null) return _offMat;
                var m = new Material(Shader.Find(CityMaterialLibrary.LitShader)) { name = "Elevator Button (off)", hideFlags = HideFlags.DontSave };
                m.SetColor("_BaseColor", new Color(0.72f, 0.74f, 0.78f));
                m.SetFloat("_Smoothness", 0.55f);
                m.SetFloat("_Metallic", 0.2f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(0.55f, 0.65f, 0.8f) * 0.18f);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                return _offMat = m;
            }
        }

        /// <summary>Additive soft disc (radial falloff), drawn in front of a lit button.</summary>
        public static Material HaloMaterial
        {
            get
            {
                if (_haloMat != null) return _haloMat;
                var shader = Shader.Find(CityMaterialLibrary.ParticleShader) ?? Shader.Find("Universal Render Pipeline/Unlit");
                var m = new Material(shader) { name = "Elevator Button Halo", hideFlags = HideFlags.DontSave };
                m.SetTexture("_BaseMap", HaloTexture);
                m.SetColor("_BaseColor", LitColor * 2.2f);
                CityMaterialLibrary.Transparent(m, true, true);
                return _haloMat = m;
            }
        }

        static Texture2D HaloTexture
        {
            get
            {
                if (_haloTex != null) return _haloTex;
                const int N = 64;
                var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "Button Halo", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(1f - r);
                        a = a * a * (0.6f + 0.4f * a);
                        px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                    }
                t.SetPixels32(px);
                t.Apply(false, true);
                return _haloTex = t;
            }
        }

        /// <summary>A unit quad facing local -Z (out of the panel), centred on the origin.</summary>
        public static Mesh HaloMesh
        {
            get
            {
                if (_haloMesh != null) return _haloMesh;
                var m = new Mesh { name = "Button Halo", hideFlags = HideFlags.DontSave };
                m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
                m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                m.RecalculateNormals();
                m.RecalculateBounds();
                return _haloMesh = m;
            }
        }

        /// <summary>Adds the glow disc to a button (size in metres across).</summary>
        public static Renderer AddHalo(Transform button, float size)
        {
            var go = new GameObject("Halo");
            go.transform.SetParent(button, false);
            go.transform.localPosition = new Vector3(0f, 0f, -0.004f);
            go.transform.localRotation = Quaternion.identity;
            var holder = new GameObject("Disc");
            holder.transform.SetParent(go.transform, false);
            holder.transform.localScale = new Vector3(size, size, 1f);
            holder.AddComponent<MeshFilter>().sharedMesh = HaloMesh;
            var mr = holder.AddComponent<MeshRenderer>();
            mr.sharedMaterial = HaloMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.enabled = false;
            // The renderer the button switches is the disc; it breathes through its parent's scale.
            return mr;
        }

        // ================================================================== sound

        /// <summary>The panel's beep: a short soft two-tone chirp, played in the world at the button.</summary>
        public static void PlayBeep(Vector3 at)
        {
            if (_beep == null) _beep = MakeBeep();
            var go = new GameObject("Elevator Button Beep");
            go.transform.position = at;
            var src = go.AddComponent<AudioSource>();
            src.clip = _beep;
            src.spatialBlend = 0.85f;
            src.minDistance = 1.2f;
            src.maxDistance = 14f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.volume = 0.55f * Mathf.Clamp01(HUDAudio.Volume);   // follows Options > Effects volume
            src.dopplerLevel = 0f;
            src.Play();
            Destroy(go, _beep.length + 0.1f);
        }

        static AudioClip MakeBeep()
        {
            const int rate = 44100;
            float len = 0.16f;
            int n = (int)(rate * len);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                // Mechanical click, then a short soft tone (two notes), like a real car operating panel.
                float click = t < 0.006f ? (1f - t / 0.006f) * Mathf.Sin(t * 2f * Mathf.PI * 2400f) * 0.6f : 0f;
                float f = t < 0.07f ? 1318.5f : 1760f;
                float env = Mathf.Clamp01(t / 0.004f) * Mathf.Exp(-(t < 0.07f ? t : t - 0.07f) * 30f) * (t > 0.012f ? 1f : 0f);
                float tone = (Mathf.Sin(t * 2f * Mathf.PI * f) * 0.75f + Mathf.Sin(t * 2f * Mathf.PI * f * 2f) * 0.12f) * env * 0.45f;
                data[i] = click + tone;
            }
            var clip = AudioClip.Create("Elevator Button Beep", n, 1, rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontSave;
            return clip;
        }
    }
}
